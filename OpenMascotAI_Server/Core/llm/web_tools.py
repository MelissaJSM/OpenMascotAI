# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/web_tools.py
# 자비스 '서버 실행' 도구 2종의 알맹이 — web_search / read_webpage.
#
# 나머지 도구는 클라이언트(Unity)가 실행하지만 이 둘은 서버가 직접 돌린다.
# 실행기는 기존 RAG 모듈(Core/llm/rag_search.py)의 ddgs 코드를 그대로 재사용하고,
# 여기서는 '도구 출력 포맷'과 '비용 상한·오류 코드'만 책임진다.
#
# ⚠️ 출력 포맷·오류 코드는 재학습 데이터셋과 글자 단위로 일치해야 한다.
#    (모델이 이 모양을 보고 답을 쓰도록 학습됐다 — 바꾸려면 LoRA를 다시 학습해야 한다)
#      web_search   : "1. {title} — {url}\n   {snippet}\n2. ..."
#      read_webpage : "title: {title}\nurl: {url}\n---\n{text}"
#      error        : "timeout" | "no_results" | "fetch_failed"
# 호출처: Core/jarvis/turn.py(서버 실행 도구 분기 — search/read_page)·Core/observe/lookup.py(관찰 lookup 검색)·
#         Core/server/handlers/chat.py(chat_web_tools_enabled로 일반 채팅에 도구를 실을지 결정).
# EN: Server-executed Jarvis tools web_search / read_webpage — wraps rag_search's ddgs calls in a time budget
#     and emits the dataset-locked output format and error codes (timeout | no_results | fetch_failed).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import logging
import re
from concurrent.futures import ThreadPoolExecutor, TimeoutError as FutureTimeout
from typing import Any, Dict, List, Optional, Tuple
from urllib.parse import urlparse

from Core.jarvis import MAX_OUTPUT_CHARS
from Core.llm.rag_search import RAG_SEARCH_TIMEOUT_SEC, fetch_full_content, run_ddgs_search
import Core.runtime.server_config as server_config

logger = logging.getLogger("llm.web_tools")

# 오류 코드(도구 결과 payload의 error 값)
ERR_TIMEOUT = "timeout"
ERR_NO_RESULTS = "no_results"
ERR_FETCH_FAILED = "fetch_failed"

DEFAULT_MAX_RESULTS = 5     # 카탈로그 스키마의 max_results 기본값과 같아야 한다
MAX_RESULTS_RANGE = (1, 8)  # 카탈로그 스키마의 minimum/maximum과 같아야 한다

# 결과 한 건의 제목·스니펫 상한(2026-10-07 실측) — yahoo 엔진이 동영상 묶음 카드의 제목 여러 개를 한 제목으로 붙여 내는 일이 있어
# (제목 223자) 한 건이 전체 상한(MAX_OUTPUT_CHARS)을 독차지하지 않게 한다. 보통 제목(≤70자)·스니펫(≤300자)은 건드리지 않는 값.
MAX_TITLE_CHARS = 120
MAX_SNIPPET_CHARS = 400

# 비용 상한 — 검색 6s(rag_search 상한과 같은 값), 본문 추출도 같은 크기로 맞춘다.
SEARCH_TIMEOUT_SEC = RAG_SEARCH_TIMEOUT_SEC
EXTRACT_TIMEOUT_SEC = RAG_SEARCH_TIMEOUT_SEC

_SCHEME_RE = re.compile(r"^[a-zA-Z][a-zA-Z0-9+.\-]*://")   # URL에 스킴이 있는지(없으면 https:// 보충)
_WS_RE = re.compile(r"\s+")                                  # 연속 공백을 한 칸으로(제목·스니펫·캐시 키 정규화)
_MD_HEADING_RE = re.compile(r"^#{1,6}\s+(.*\S)\s*$")         # ddgs extract 마크다운의 첫 헤딩 → 페이지 제목


# ──────────────────────────────────────────────────────────────────────────────
# 일반 채팅(자비스 OFF) 웹 도구 스위치 — DB 설정(serverSettings.chat_web_tools, 기본 켜짐).
# 관리 패널 대화 모델 탭 '대화 기능' 카드의 "웹 검색 사용"(tabs/llm/web_search.js)이 바꾸고, [설정 적용] 때 메인 서버가 다시 시작되며 반영된다.
# off면 도구 없는 예전 순수 대화 경로. 자비스 ON 턴은 이 값과 무관하게 카탈로그 전체를 싣는다.
# (환경변수 CHAT_WEB_TOOLS·AUTOSEARCH는 라우터 삭제 커밋에서 제거 — 스펙 2026-09-02 §2-1·§8)
# ──────────────────────────────────────────────────────────────────────────────


def chat_web_tools_enabled() -> bool:
    """일반 채팅(자비스 OFF) 턴에 web_search·read_webpage 2개를 실어 모델이 스스로 검색하게 할지."""
    return bool(server_config.LLM.CHAT_WEB_TOOLS)


def normalize_query(query: str) -> str:
    """턴 캐시 키 — 대소문자·앞뒤·중복 공백 차이를 무시한다.

    캐시의 실효는 '같은 턴에서 같은 검색어를 두 번 부를 때' 네트워크를 한 번으로 줄이는 것이다
    (실측 1965ms → 0ms). 턴이 끝나면 사라진다(전역 캐시가 아니다 — 최신성 유지).
    """
    return _WS_RE.sub(" ", str(query or "")).strip().lower()


def _run_with_budget(fn, args: tuple, budget: float):
    """동기 함수를 별도 스레드에서 돌리고 budget 초를 넘기면 FutureTimeout을 올린다.

    with 블록(shutdown wait=True)을 쓰면 타임아웃이 무력화되므로 wait=False로 닫는다. 남은 스레드는 ddgs 내부 타임아웃이 끝낸다(유계).
    """
    pool = ThreadPoolExecutor(max_workers=1, thread_name_prefix="web-tool")
    try:
        return pool.submit(fn, *args).result(timeout=budget)
    finally:
        pool.shutdown(wait=False)


def _clamp_max_results(value: Any) -> int:
    """모델이 넘긴 max_results를 MAX_RESULTS_RANGE 안으로 자른다. 정수로 못 읽으면 DEFAULT_MAX_RESULTS."""
    low, high = MAX_RESULTS_RANGE
    try:
        n = int(value)
    except (TypeError, ValueError):
        return DEFAULT_MAX_RESULTS
    return max(low, min(high, n))


def _cap(text: str) -> str:
    """도구 출력을 자비스 공통 상한(MAX_OUTPUT_CHARS)으로 자른다 — 프롬프트 예산 보호."""
    return text[:MAX_OUTPUT_CHARS]


# ──────────────────────────────────────────────────────────────────────────────
# web_search
# ──────────────────────────────────────────────────────────────────────────────

def format_search_output(docs: List[Dict[str, Any]], max_results: int) -> str:
    r""""1. {title} — {url}\n   {snippet}" 블록을 번호순으로 이어 붙인다(스니펫은 공백 3칸 들여쓰기). 제목·스니펫은 건별 상한으로 자른다."""
    lines = []
    for i, d in enumerate(docs[:max_results], 1):
        title = _WS_RE.sub(" ", str(d.get("title") or "")).strip()[:MAX_TITLE_CHARS]
        url = str(d.get("url") or "").strip()
        snippet = _WS_RE.sub(" ", str(d.get("snippet") or "")).strip()[:MAX_SNIPPET_CHARS]
        lines.append(f"{i}. {title} — {url}\n   {snippet}")
    return _cap("\n".join(lines))


def search(query: str, max_results: int = DEFAULT_MAX_RESULTS, *,
           cache: Optional[dict] = None) -> Tuple[bool, str]:
    """웹 검색 1회. 성공하면 (True, 포맷된 결과), 실패하면 (False, 오류코드).
    오류코드: 검색은 됐는데 결과가 없으면 no_results, 검색 엔진에 닿지 못했으면 fetch_failed, 시간 초과면 timeout.

    cache는 '이번 턴' 캐시(dict) — 자동 RAG 경로가 이미 같은 질의를 검색했거나
    같은 턴에서 web_search가 두 번 불리면 네트워크를 다시 타지 않는다.
    """
    n = _clamp_max_results(max_results)
    key = normalize_query(query)
    docs = cache.get(key) if isinstance(cache, dict) else None

    if docs is not None:
        logger.info(f"🔁 [web_search] 턴 캐시 재사용 ({len(docs)}건): {key[:40]}")
    else:
        try:
            docs = _run_with_budget(run_ddgs_search, (query, "text", n), SEARCH_TIMEOUT_SEC)
        except FutureTimeout:
            logger.warning(f"⏱️ [web_search] {SEARCH_TIMEOUT_SEC:.0f}s 초과: {key[:40]}")
            return False, ERR_TIMEOUT
        except Exception as e:
            # 검색 엔진에 닿지 못했다(rag_search.SearchUnavailable — 인터넷 끊김 등)도 여기로 온다 — "결과 없음"이 아니라
            # 가져오지 못했다고 알린다(시간 초과로 끊겼으면 timeout). 턴 캐시에도 남기지 않는다(점검 2026-11-17 S-6).
            logger.warning(f"❌ [web_search] 실패: {e}")
            return False, ERR_TIMEOUT if getattr(e, "timed_out", False) else ERR_FETCH_FAILED
        docs = docs or []
        logger.info(f"🌐 [web_search] 네트워크 검색 ({len(docs)}건): {key[:40]}")
        if isinstance(cache, dict):
            # 결과 없음(빈 목록)도 캐시한다 — 같은 턴에서 같은 질의를 두 번 타지 않도록.
            cache[key] = docs

    if not docs:
        return False, ERR_NO_RESULTS
    return True, format_search_output(docs, n)


# ──────────────────────────────────────────────────────────────────────────────
# read_webpage
# ──────────────────────────────────────────────────────────────────────────────

def _normalize_url(url: str) -> str:
    """모델이 넘긴 URL 인자를 정리한다 — 앞뒤 공백·따옴표 제거, 스킴이 없으면 https://를 붙인다. 빈 입력은 빈 문자열."""
    u = str(url or "").strip().strip('"').strip("'")
    if u and not _SCHEME_RE.match(u):
        u = "https://" + u
    return u


def _derive_title(text: str, url: str) -> str:
    """ddgs extract는 제목을 주지 않는다 — 본문 첫 제목(마크다운 헤딩)이나 첫 줄, 없으면 호스트명."""
    for line in text.splitlines():
        line = line.strip()
        if not line:
            continue
        m = _MD_HEADING_RE.match(line)
        return (m.group(1) if m else line)[:120]
    host = urlparse(url).netloc
    return host or url


def format_page_output(title: str, url: str, text: str) -> str:
    """read_webpage 출력 포맷("title: …\\nurl: …\\n---\\n본문") — 데이터셋과 글자 단위로 같아야 한다. 상한으로 자른다."""
    return _cap(f"title: {title}\nurl: {url}\n---\n{text}")


def read_page(url: str) -> Tuple[bool, str]:
    """URL 본문을 읽어 (True, 포맷된 본문) 또는 (False, 오류코드)."""
    target = _normalize_url(url)
    if not target:
        return False, ERR_FETCH_FAILED
    try:
        content = _run_with_budget(fetch_full_content, (target,), EXTRACT_TIMEOUT_SEC)
    except FutureTimeout:
        logger.warning(f"⏱️ [read_webpage] {EXTRACT_TIMEOUT_SEC:.0f}s 초과: {target[:60]}")
        return False, ERR_TIMEOUT
    except Exception as e:
        logger.warning(f"❌ [read_webpage] 실패: {e}")
        return False, ERR_FETCH_FAILED

    text = (content or "").strip()
    if not text:
        # fetch_full_content는 예외를 삼키고 빈 문자열을 돌려준다 — 추출 실패와 같은 취급.
        return False, ERR_FETCH_FAILED
    logger.info(f"📄 [read_webpage] 본문 {len(text)}자: {target[:60]}")
    return True, format_page_output(_derive_title(text, target), target, text)
