# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/rag_search.py
# 웹 검색 실행기(ddgs) — web_search/read_webpage 서버 도구(Core/llm/web_tools.py)의 알맹이.
#
# 검색 여부·검색어는 모델이 도구 호출로 결정한다. 여기서는 받은 category·query로
# ddgs를 돌려 표준 doc 목록을 돌려줄 뿐이다. 관리 UI의 RAG 진단(/api/rag/test)도 이 함수를 쓴다.
# 비용 상한: 검색 결과 본문 추가 fetch 없음(스니펫만), ddgs 개별 요청 타임아웃.
# 호출처: web_tools.search/read_page(도구 예산 안에서 워커 스레드로 실행)·Core/manager/routes/config.py의 RAG 진단.
# EN: ddgs-backed search executor behind the web_search/read_webpage server tools — returns a normalized doc
#     list (index/title/snippet/url/source/full_content). Also used by the admin RAG diagnostic route.
# ──────────────────────────────────────────────────────────────────────────────
import re
import sys
import logging
from typing import List, Dict, Any

from ddgs import DDGS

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


def fetch_full_content(url: str) -> str:
    """URL 본문을 ddgs extract로 마크다운 텍스트로 가져온다. 실패하면 예외 없이 빈 문자열 —
    호출자(web_tools.read_page·extract 카테고리)는 빈 문자열을 추출 실패로 취급한다.
    타임아웃은 여기 없다 — web_tools가 _run_with_budget으로 바깥에서 자른다."""
    try:
        logger.info(f"📄 [Extract] 본문 추출 중: {url}")
        result = DDGS().extract(url, fmt="text_markdown")
        return result.get("content", "")
    except Exception as e:
        logger.warning(f"⚠️ [Extract] 추출 실패 ({url}): {e}")
        return ""


def run_ddgs_search(query: str, category: str, max_results: int) -> List[Dict[str, Any]]:
    """category에 해당하는 ddgs 검색을 실행해 표준 doc 목록으로 변환한다."""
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
    ddgs = DDGS(timeout=DDGS_TIMEOUT_SEC)
    logger.info(f"🚀 [DDGS Search] 카테고리: {category} | 검색어: {query}")

    try:
        if category == "images":
            results = ddgs.images(query, region="kr-kr", safesearch="moderate", max_results=max_results)
        elif category == "videos":
            results = ddgs.videos(query, region="kr-kr", safesearch="moderate", max_results=max_results)
        elif category == "news":
            results = ddgs.news(query, region="kr-kr", safesearch="moderate", max_results=max_results)
        elif category == "books":
            results = ddgs.books(query, max_results=max_results)
        else:
            results = ddgs.text(query, region="kr-kr", safesearch="moderate", max_results=max_results)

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

    except Exception as e:
        logger.error(f"❌ [DDGS Search] 검색 실패 ({category}): {e}")

    return docs
