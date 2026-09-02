# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/web_tools.py
# 자비스 '서버 실행' 도구 2종의 알맹이 — web_search / read_webpage.
#
# 나머지 도구는 클라이언트(Unity)가 실행하지만 이 둘은 서버가 직접 돌린다.
# 실행기는 기존 RAG 모듈(Core/ai/rag_search.py)의 ddgs 코드를 그대로 재사용하고,
# 여기서는 '도구 출력 포맷'과 '비용 상한·오류 코드'만 책임진다.
#
# ⚠️ 출력 포맷·오류 코드는 재학습 데이터셋과 글자 단위로 일치해야 한다.
#    (모델이 이 모양을 보고 답을 쓰도록 학습됐다 — 바꾸려면 LoRA를 다시 학습해야 한다)
#      web_search   : "1. {title} — {url}\n   {snippet}\n2. ..."
#      read_webpage : "title: {title}\nurl: {url}\n---\n{text}"
#      error        : "timeout" | "no_results" | "fetch_failed"
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import logging
import os
import re
from concurrent.futures import ThreadPoolExecutor, TimeoutError as FutureTimeout
from typing import Any, Dict, List, Optional, Tuple
from urllib.parse import urlparse

from Core.ai.jarvis_tools import MAX_OUTPUT_CHARS
from Core.ai.rag_search import RAG_SEARCH_TIMEOUT_SEC, fetch_full_content, run_ddgs_search

logger = logging.getLogger("llm.web_tools")

# 오류 코드(도구 결과 payload의 error 값)
ERR_TIMEOUT = "timeout"
ERR_NO_RESULTS = "no_results"
ERR_FETCH_FAILED = "fetch_failed"

DEFAULT_MAX_RESULTS = 5     # 카탈로그 스키마의 max_results 기본값과 같아야 한다
MAX_RESULTS_RANGE = (1, 8)  # 카탈로그 스키마의 minimum/maximum과 같아야 한다

# 비용 상한 — 검색은 자동 RAG 경로와 같은 예산(6s), 본문 추출도 같은 크기로 맞춘다.
SEARCH_TIMEOUT_SEC = RAG_SEARCH_TIMEOUT_SEC
EXTRACT_TIMEOUT_SEC = RAG_SEARCH_TIMEOUT_SEC

_SCHEME_RE = re.compile(r"^[a-zA-Z][a-zA-Z0-9+.\-]*://")
_WS_RE = re.compile(r"\s+")
_MD_HEADING_RE = re.compile(r"^#{1,6}\s+(.*\S)\s*$")


# ──────────────────────────────────────────────────────────────────────────────
# 자동 RAG 경로 토글 — 자비스 턴·일반 채팅 턴 모두의 자동 검색 주입(KoELECTRA 라우터)을 켜고 끈다.
#
# 기본값 off. E2E 실측(2026-08-25, 실모델·실네트워크 21턴, 요청 단위 LoRA 해제 = 출하 기본):
# 자동 RAG가 문서를 얻은 11턴에서 모델은 web_search를 **0번** 불렀고(프롬프트에 이미
# [실시간 네트워크 참고 정보]가 있으니 "이미 검색됐다"고 보고 그대로 답한다) 그중 5턴은
# "정확한 수치가 없다"며 물러났다. 같은 질문을 off로 돌리면 6/6이 구체적 수치를 근거와 함께
# 답했고, 한 턴은 스스로 web_search → read_webpage 2단계까지 갔다. 대가는 검색 턴당 +4~5s.
# 2026-09-02: 일반 채팅도 같은 도구 경로를 쓰게 되어 토글 이름을 AUTOSEARCH로 일반화했다.
# JARVIS_AUTOSEARCH는 하위 호환 별칭. on이면 예전 동작(자동 주입)이 도구 경로와 병행된다.
# 스펙: 2026-09-02-llm-autonomous-web-search-design.md §2-3, 자비스 스펙 부록 B.
# ──────────────────────────────────────────────────────────────────────────────
_ON_VALUES = {"1", "on", "true", "yes"}
_AUTOSEARCH_KEYS = ("AUTOSEARCH", "JARVIS_AUTOSEARCH")


def _env_on(key: str, default: str) -> bool:
    # 빈 문자열(예: CHAT_WEB_TOOLS=)은 "명시적으로 뭔가 설정함"이 아니라 "값 없음"으로 본다 —
    # 안 그러면 CI/도커 컴포즈가 흔히 하는 빈 값 주입이 기본값(on)을 off로 뒤집어 버린다.
    raw = os.environ.get(key, "").strip() or default
    return raw.strip().lower() in _ON_VALUES


def autosearch_enabled() -> bool:
    """자동 RAG 주입(KoELECTRA 라우터 → 검색 → 프롬프트 주입)을 쓸지 — 기본 꺼짐.
    매 호출 환경변수를 읽는다(테스트·재시작 없는 토글). 별칭 중 하나라도 on이면 on."""
    return any(_env_on(key, "off") for key in _AUTOSEARCH_KEYS)


def chat_web_tools_enabled() -> bool:
    """일반 채팅(자비스 OFF) 턴에 web_search·read_webpage 2개를 실어 모델이 스스로 검색하게 할지 —
    기본 켜짐. off면 도구 없는 예전 순수 대화 경로로 간다(라우터 삭제 커밋에서 UI 토글로 대체 예정)."""
    return _env_on("CHAT_WEB_TOOLS", "on")


def normalize_query(query: str) -> str:
    """턴 캐시 키 — 대소문자·앞뒤·중복 공백 차이를 무시한다.

    주의(실측): 자동 RAG 경로가 넣는 키는 '사용자 발화 원문'인데 모델은 도구를 부를 때
    검색어를 늘 새로 쓴다(E2E 6/6 재작성: "요즘 뜨는 뉴스 뭐 있어?" → "2026년 8월 25일 최신 주요 뉴스").
    그래서 두 경로가 캐시에서 만나는 일은 사실상 없다(실측 0/21). 자비스 턴에서 자동 경로가
    기본으로 꺼진 지금은 큰 의미가 없는 한계고, 캐시의 실효는 '같은 턴에서 같은 검색어를
    두 번 부를 때' 네트워크를 한 번으로 줄이는 쪽이다(실측 1965ms → 0ms).
    """
    return _WS_RE.sub(" ", str(query or "")).strip().lower()


def _run_with_budget(fn, args: tuple, budget: float):
    """동기 함수를 별도 스레드에서 돌리고 budget 초를 넘기면 FutureTimeout을 올린다.

    preprocess_webrag와 같은 방식 — with 블록(shutdown wait=True)을 쓰면 타임아웃이
    무력화되므로 wait=False로 닫는다. 남은 스레드는 ddgs 내부 타임아웃이 끝낸다(유계).
    """
    pool = ThreadPoolExecutor(max_workers=1, thread_name_prefix="web-tool")
    try:
        return pool.submit(fn, *args).result(timeout=budget)
    finally:
        pool.shutdown(wait=False)


def _clamp_max_results(value: Any) -> int:
    low, high = MAX_RESULTS_RANGE
    try:
        n = int(value)
    except (TypeError, ValueError):
        return DEFAULT_MAX_RESULTS
    return max(low, min(high, n))


def _cap(text: str) -> str:
    return text[:MAX_OUTPUT_CHARS]


# ──────────────────────────────────────────────────────────────────────────────
# web_search
# ──────────────────────────────────────────────────────────────────────────────

def format_search_output(docs: List[Dict[str, Any]], max_results: int) -> str:
    r""""1. {title} — {url}\n   {snippet}" 블록을 번호순으로 이어 붙인다(스니펫은 공백 3칸 들여쓰기)."""
    lines = []
    for i, d in enumerate(docs[:max_results], 1):
        title = _WS_RE.sub(" ", str(d.get("title") or "")).strip()
        url = str(d.get("url") or "").strip()
        snippet = _WS_RE.sub(" ", str(d.get("snippet") or "")).strip()
        lines.append(f"{i}. {title} — {url}\n   {snippet}")
    return _cap("\n".join(lines))


def search(query: str, max_results: int = DEFAULT_MAX_RESULTS, *,
           cache: Optional[dict] = None) -> Tuple[bool, str]:
    """웹 검색 1회. 성공하면 (True, 포맷된 결과), 실패하면 (False, 오류코드).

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
            logger.warning(f"❌ [web_search] 실패: {e}")
            return False, ERR_FETCH_FAILED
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
