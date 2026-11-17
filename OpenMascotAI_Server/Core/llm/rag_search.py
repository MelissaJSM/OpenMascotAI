# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/rag_search.py
# 웹 검색 실행기(ddgs) — web_search/read_webpage 서버 도구(Core/llm/web_tools.py)의 알맹이.
#
# 검색 여부·검색어는 모델이 도구 호출로 결정한다. 여기서는 받은 category·query로
# ddgs를 돌려 표준 doc 목록을 돌려줄 뿐이다. 관리 UI의 RAG 진단(/api/rag/test)도 이 함수를 쓴다.
# 비용 상한: 검색 결과 본문 추가 fetch 없음(스니펫만), ddgs 개별 요청 타임아웃.
# 본문 추출(fetch_full_content)은 공개 인터넷 주소만 읽는다 — 리다이렉트를 직접 따라가며 단계마다 url_guard로 검사하고
# 본문 변환은 ddgs extract와 같은 primp 마크다운을 쓴다(보안 부록 S7).
# 호출처: web_tools.search/read_page(도구 예산 안에서 워커 스레드로 실행)·Core/manager/routes/config.py의 RAG 진단.
# 검색 지역: 글 검색은 나라-언어 kr-ko(위키백과 한국어판), DuckDuckGo 엔진만 자기 지역 코드 kr-kr로 바꿔 보낸다(TEXT_REGION 주석).
# 글 검색 엔진: 백과사전 엔진(wikipedia·grokipedia)은 묻지 않고 나머지를 섞어서 묻는다. 일반 엔진이 돌려준 위키백과 문서는 다른 결과
# 뒤로 보낸다(ENCYCLOPEDIA_ENGINES 주석).
# EN: ddgs-backed search executor behind the web_search/read_webpage server tools — returns a normalized doc
#     list (index/title/snippet/url/source/full_content). Also used by the admin RAG diagnostic route.
#     Page extraction only reaches public internet addresses, checking every redirect hop itself.
#     Text search skips ddgs's encyclopedia engines and moves Wikipedia pages behind the other results.
# ──────────────────────────────────────────────────────────────────────────────
import os
import random
import re
import sys
import logging
from typing import List, Dict, Any
from urllib.parse import urljoin

import primp            # ddgs의 HTTP 클라이언트 — 본문 추출만 직접 쓴다(requirements.txt에 primp==2.0.0으로 함께 고정)
from ddgs import DDGS
from ddgs.engines import ENGINES          # 글 엔진 등록부 — _text_backends가 백과사전 엔진을 뺀 목록을 만든다(ddgs 9.16)
from ddgs.engines.duckduckgo import Duckduckgo
from ddgs.exceptions import DDGSException, TimeoutException as DDGSTimeout

from Core.llm import url_guard
from Core.runtime.ui_text import ui_text

# ──────────────────────────────────────────────────────────────────────────────
# 로거 설정
# ──────────────────────────────────────────────────────────────────────────────
logger = logging.getLogger("llm.rag_search")
logger.setLevel(logging.INFO)

if not logger.handlers:
    console_handler = logging.StreamHandler(sys.stdout)
    console_handler.setFormatter(logging.Formatter("[%(asctime)s] %(levelname)s: %(message)s"))
    logger.addHandler(console_handler)

# run_ddgs_search가 받는 category 값. extract만 검색이 아니라 '질의 속 URL 본문 추출'이고, 그 외는 ddgs 엔드포인트 이름.
VALID_CATEGORIES = ("text", "news", "images", "videos", "books", "extract")

# extract 카테고리에서 질의 문자열 안의 첫 http(s) URL을 찾는다
_URL_RE = re.compile(r"https?://[^\s<>\"']+")

# 비용 상한 (실측 2026-08-21: DDGS 1.9~2.0s)
DDGS_TIMEOUT_SEC = 5          # ddgs 개별 요청 타임아웃(라이브러리 기본값과 같지만 명시·테스트로 고정)
RAG_SEARCH_TIMEOUT_SEC = 6.0  # 검색 1회 전체 상한 — web_tools가 도구 예산(timeout 오류)으로 쓴다

# 본문 추출이 따라가는 리다이렉트 상한과 리다이렉트로 보는 응답 코드
MAX_REDIRECTS = 5
_REDIRECT_STATUSES = frozenset({301, 302, 303, 307, 308})

# 검색 지역(검토 S10 후속) — ddgs는 지역값 하나를 모든 엔진에 그대로 넘긴다. 위키백과·구글·Mojeek·Startpage는 그 값을 나라-언어
# (ISO, 예 us-en)로 읽어 언어 부분을 쓰고(위키백과 하위 도메인, 구글 hl·lr), DuckDuckGo는 자기 지역 코드(한국은 kr-kr)를 그대로
# 보낸다. 예전 값 kr-kr은 언어 부분이 kr이라 위키백과가 kr.wikipedia(카누리어)로 갔다. 그래서 글 검색은 ISO 형식 kr-ko를 쓰고,
# DuckDuckGo 글 엔진만 그 값을 자기 코드로 바꿔 보내는 엔진(_KoreaDuckduckgo)을 DDGS에 끼운다(_new_ddgs). 뉴스·그림·동영상은
# DuckDuckGo 엔진뿐이라 DuckDuckGo 코드를 그대로 쓴다.
TEXT_REGION = "kr-ko"
DDG_REGION = "kr-kr"
_DDG_REGION_OF = {TEXT_REGION: DDG_REGION}

# 글 검색에서 묻지 않는 백과사전 엔진(2026-10-07 실측). web_search는 최신 정보·시세·날씨·뉴스용인데, ddgs 'auto'는 이 둘을 늘
# 먼저 묻고 위키백과 엔진은 어떤 질의에도 글자가 비슷한 문서 1건을 돌려준다("오늘 달러 환율"→"오일 달러 환류", "서울 날씨"→
# "서울 강씨"). 거기에 ddgs 재정렬기(SimpleFilterRanker)가 wikipedia.org 결과를 무조건 1위로 올려 그 문서가 1번으로 LLM에
# 들어갔고, 일반 엔진이 모두 막힌 날(brave 429·google 403·duckduckgo 202 챌린지)엔 그 1건만 남았다. 관련 있는 위키백과 문서는
# 일반 엔진 결과에 그대로 섞여 오므로 전용 엔진은 빼고, 섞여 온 위키백과 문서는 다른 결과 뒤로 보낸다(_demote_wikipedia).
ENCYCLOPEDIA_ENGINES = frozenset({"wikipedia", "grokipedia"})
_WIKIPEDIA_HOST = "wikipedia.org"


class _KoreaDuckduckgo(Duckduckgo):
    """ddgs의 DuckDuckGo 글 엔진 — ISO 지역값(kr-ko)을 DuckDuckGo 지역 코드(kr-kr)로 바꿔 보낸다(위 TEXT_REGION 주석)."""

    def build_payload(self, query, region, safesearch, timelimit, page=1, **kwargs):
        """지역값만 DuckDuckGo 코드로 바꾸고 나머지는 원래 엔진 그대로 만든다."""
        return super().build_payload(query=query, region=_DDG_REGION_OF.get(region, region), safesearch=safesearch,
                                     timelimit=timelimit, page=page, **kwargs)


class SearchUnavailable(RuntimeError):
    """검색 엔진에 닿지 못했다(인터넷 끊김·이름 풀이 실패·시간 초과) — '결과 없음'과 다르다(점검 2026-11-17 S-6).

    run_ddgs_search가 던진다. web_tools.search는 fetch_failed(timed_out이면 timeout) 오류 코드로 바꿔 모델에게 주고,
    관찰 lookup은 그 코드를 캐시하지 않아 다음 구간에서 다시 찾는다. 메시지는 관리 패널 검색 진단에 보이는 안내(ui_text)."""

    def __init__(self, message, timed_out: bool = False):
        """message는 화면에 보일 안내(ui_text), timed_out은 시간 초과로 끊겼는지."""
        super().__init__(message)
        self.timed_out = timed_out


def _unreachable(exc: BaseException) -> bool:
    """ddgs 검색이 낸 예외가 '검색 엔진에 닿지 못함'인가 — 아니면 그냥 결과 없음이다.

    ddgs(9.16 _search)는 결과가 하나도 없으면 늘 예외를 낸다: 엔진이 모두 빈 결과면 DDGSException("No results found.")(인자가
    글), 어느 엔진이 통신에 실패했으면 DDGSException(그 엔진의 예외)(인자가 예외), 시간 초과면 TimeoutException. 인자가
    글뿐인 DDGSException만 결과 없음으로 보고, 그 밖(엔진 예외를 감싼 것·시간 초과·ddgs 밖의 예외)은 닿지 못한 것으로 본다."""
    if isinstance(exc, DDGSTimeout) or not isinstance(exc, DDGSException):
        return True
    return bool(exc.args) and isinstance(exc.args[0], BaseException)


def _text_backends() -> str:
    """글 검색에 물을 엔진 목록(ddgs backend 인자, 쉼표 구분) — 설치된 ddgs의 글 엔진에서 백과사전 엔진을 뺀 나머지를 호출마다
    섞어서 돌려준다(ddgs auto처럼 한 엔진에 요청이 몰려 429·챌린지로 막히는 일을 줄인다). 등록부를 못 읽는 판이면 "auto"."""
    try:
        keys = [k for k in ENGINES["text"] if k not in ENCYCLOPEDIA_ENGINES]
    except Exception:
        keys = []
    if not keys:
        return "auto"
    random.shuffle(keys)
    return ",".join(keys)


def _demote_wikipedia(docs: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """위키백과 문서를 다른 결과 뒤로 보내고 번호를 다시 매긴다 — 그 외 결과끼리의 순서는 그대로. 버리지는 않는다."""
    others = [d for d in docs if _WIKIPEDIA_HOST not in str(d.get("url") or "")]
    wiki = [d for d in docs if _WIKIPEDIA_HOST in str(d.get("url") or "")]
    ordered = others + wiki
    for i, d in enumerate(ordered, 1):
        d["index"] = i
    return ordered


def _new_ddgs():
    """검색 1회용 DDGS — DuckDuckGo 글 엔진 자리에 _KoreaDuckduckgo를 미리 넣는다.

    DDGS는 엔진 클래스를 키로 인스턴스 캐시(_engines_cache)를 먼저 본다(ddgs 9.16 _get_engines — requirements.txt 고정판).
    캐시가 없는 대역(시험)이나 다른 판이면 끼우지 않고 그대로 쓴다 — 그때는 DuckDuckGo도 kr-ko를 받는다(시험이 판 변경을 잡는다).
    프록시는 DDGS와 같은 DDGS_PROXY 환경 변수다."""
    ddgs = DDGS(timeout=DDGS_TIMEOUT_SEC)
    cache = getattr(ddgs, "_engines_cache", None)
    if isinstance(cache, dict):
        cache[Duckduckgo] = _KoreaDuckduckgo(proxy=os.environ.get("DDGS_PROXY"), timeout=DDGS_TIMEOUT_SEC)
    return ddgs


def _page_client():
    """본문 추출용 HTTP 클라이언트 — ddgs extract와 같은 설정(브라우저 흉내·타임아웃·DDGS_PROXY)이되, 리다이렉트는
    fetch_full_content가 단계마다 주소를 검사하며 직접 따라가도록 자동 추적을 끈다."""
    return primp.Client(proxy=os.environ.get("DDGS_PROXY"), timeout=DDGS_TIMEOUT_SEC,
                        impersonate="random", impersonate_os="random", follow_redirects=False)


def _location(resp) -> str:
    """응답의 Location 헤더(대소문자 무시). 없으면 빈 문자열."""
    for name, value in (getattr(resp, "headers", None) or {}).items():
        if str(name).lower() == "location":
            return str(value or "")
    return ""


def fetch_full_content(url: str) -> str:
    """URL 본문을 마크다운 텍스트로 가져온다(ddgs extract와 같은 변환). 실패하면 예외 없이 빈 문자열 —
    호출자(web_tools.read_page·extract 카테고리)는 빈 문자열을 추출 실패(fetch_failed)로 취급한다.

    공개 인터넷 주소만 읽는다 — url_guard.safe_fetch_url이 해석 결과로 다시 조립해 준 URL로만 요청하므로(판정한 호스트와
    접속 호스트가 같다) 첫 주소와 리다이렉트로 옮겨 가는 주소마다 그 검사를 통과해야 하고, 하나라도 걸리면 요청하지 않고
    끝낸다. 리다이렉트는 조립한 URL을 기준으로 이어 붙여 다시 검사한다(MAX_REDIRECTS번까지).
    타임아웃은 여기 없다 — web_tools가 _run_with_budget으로 바깥에서 자른다."""
    try:
        logger.info(f"📄 [Extract] 본문 추출 중: {url}")
        client = _page_client()
        target = url
        for _hop in range(MAX_REDIRECTS + 1):
            safe = url_guard.safe_fetch_url(target)
            if safe is None:
                logger.warning(f"⚠️ [Extract] 공개 인터넷 주소가 아니라 읽지 않습니다: {target}")
                return ""
            resp = client.get(safe)
            if resp.status_code in _REDIRECT_STATUSES:
                location = _location(resp)
                if not location:
                    logger.warning(f"⚠️ [Extract] 리다이렉트에 Location이 없습니다 ({safe})")
                    return ""
                target = urljoin(safe, location)
                continue
            if resp.status_code != 200:
                logger.warning(f"⚠️ [Extract] 추출 실패 ({target}): HTTP {resp.status_code}")
                return ""
            return resp.text_markdown or ""
        logger.warning(f"⚠️ [Extract] 리다이렉트가 {MAX_REDIRECTS}번을 넘어 그만둡니다 ({url})")
        return ""
    except Exception as e:
        logger.warning(f"⚠️ [Extract] 추출 실패 ({url}): {e}")
        return ""


def run_ddgs_search(query: str, category: str, max_results: int) -> List[Dict[str, Any]]:
    """category에 해당하는 ddgs 검색을 실행해 표준 doc 목록으로 변환한다.

    결과가 없으면 빈 목록, 검색 엔진에 닿지 못했으면(인터넷 끊김·시간 초과) SearchUnavailable을 올린다 — 둘을 섞지 않는다."""
    if category not in VALID_CATEGORIES:
        logger.warning(f"⚠️ [DDGS Search] 알 수 없는 카테고리 '{category}' → text로 폴백")
        category = "text"

    # extract: 메시지 속 URL의 본문을 직접 가져온다. URL이 없으면 text 검색으로 폴백.
    if category == "extract":
        m = _URL_RE.search(query)
        if m:
            url = m.group(0)
            content = fetch_full_content(url)
            if not content:
                return []
            return [{
                "index": 1,
                "title": "URL 본문",
                "snippet": content[:200],
                "url": url,
                "source": "DDGS Extract",
                "full_content": content[:2000],
            }]
        logger.info("⚠️ [Extract] 메시지에 URL 없음 → text 검색으로 폴백")
        category = "text"

    docs: List[Dict[str, Any]] = []
    ddgs = _new_ddgs()
    logger.info(f"🚀 [DDGS Search] 카테고리: {category} | 검색어: {query}")

    try:
        if category == "images":
            results = ddgs.images(query, region=DDG_REGION, safesearch="moderate", max_results=max_results)
        elif category == "videos":
            results = ddgs.videos(query, region=DDG_REGION, safesearch="moderate", max_results=max_results)
        elif category == "news":
            results = ddgs.news(query, region=DDG_REGION, safesearch="moderate", max_results=max_results)
        elif category == "books":
            results = ddgs.books(query, max_results=max_results)
        else:
            results = ddgs.text(query, region=TEXT_REGION, safesearch="moderate", max_results=max_results,
                                backend=_text_backends())

        if not results:
            return docs

        for i, r in enumerate(results, 1):
            if category == "images":
                url = r.get("image") or r.get("url", "")
                title = r.get("title", "이미지")
                snippet = f"이미지 출처: {r.get('source', '알 수 없음')} | 썸네일: {r.get('thumbnail', '')}"
            elif category == "videos":
                url = r.get("content") or r.get("embed_url", "")
                title = r.get("title", "동영상")
                snippet = r.get("description", "설명 없음")
            else:
                url = r.get("href") or r.get("url", "")
                title = r.get("title", "제목 없음")
                snippet = r.get("body") or r.get("description") or r.get("info", "")

            doc = {
                "index": i,
                "title": title,
                "snippet": snippet,
                "url": url,
                "source": f"DDGS {category.capitalize()}",
                "full_content": ""
            }
            docs.append(doc)

        if category == "text":
            docs = _demote_wikipedia(docs)

    except Exception as e:
        logger.error(f"❌ [DDGS Search] 검색 실패 ({category}): {e}")
        if _unreachable(e):
            # 인터넷이 끊겼는데 빈 목록을 돌려주면 "검색 결과 없음"으로 답하고, 관찰 lookup은 그 검색어를 '찾아봤는데 없음'으로
            # 서버가 꺼질 때까지 기억한다(점검 2026-11-17 S-6) — 결과 없음과 구분되게 올린다.
            raise SearchUnavailable(
                ui_text("검색 엔진에 연결하지 못했습니다 — 인터넷 연결이나 방화벽을 확인하세요"),
                timed_out=isinstance(e, DDGSTimeout) or "timed out" in str(e).lower()) from e

    return docs
