# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/rag_search.py
# 통합 검색 모듈 (ddgs 실행기)
#
# 검색 여부·카테고리 판단은 여기서 하지 않는다. 호출자(llm_handler의 KoELECTRA
# 라우터 판정)가 결정한 category와 query를 받아 실행만 담당한다.
# ──────────────────────────────────────────────────────────────────────────────
import re
import sys
import time
import logging
from typing import List, Dict, Any, Optional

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

VALID_CATEGORIES = ("text", "news", "images", "videos", "books", "extract")

_URL_RE = re.compile(r"https?://[^\s<>\"']+")


def now_utc_iso() -> str:
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())


def fetch_full_content(url: str) -> str:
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
    ddgs = DDGS()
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

            if category in ("text", "news") and i <= 2 and url:
                full_text = fetch_full_content(url)
                if full_text:
                    doc["full_content"] = full_text[:800]

            docs.append(doc)

    except Exception as e:
        logger.error(f"❌ [DDGS Search] 검색 실패 ({category}): {e}")

    return docs


def preprocess_webrag(
        question: str,
        search_query: Optional[str] = None,
        category: str = "text",
        *,
        max_results_search: int = 3,
        **kwargs
) -> Dict[str, Any]:
    """검색을 실행하고 LLM 프롬프트에 넣을 컨텍스트 텍스트를 만든다.

    검색 필요 여부는 여기서 판단하지 않는다 — 이 함수가 불렸다는 것 자체가
    호출자(라우터)가 이미 '검색 필요'라고 판단했다는 뜻이다.
    """
    q_for_search = (search_query or question).strip()

    docs = run_ddgs_search(q_for_search, category, max_results_search)
    used_engine = "DDGS" if docs else "None"

    formatted_texts = []
    if docs:
        for d in docs:
            content = d['full_content'] if d['full_content'] else d['snippet']
            formatted_texts.append(
                f"### [문서 {d['index']} | {d['source']}]\n"
                f"- 제목: {d['title']}\n"
                f"- 링크: {d['url']}\n"
                f"- 내용: {content}\n"
            )
        final_context = "\n".join(formatted_texts)
    else:
        final_context = "검색 결과를 찾지 못했습니다."

    logger.info("=" * 40)
    logger.info(f"🔎 [RAG Status] Engine: {used_engine} | Category: {category} | Docs: {len(docs)}")
    if docs:
        logger.info(f"📄 [Preview] Top 1: {docs[0]['title']}")
    else:
        logger.warning("❌ [Result] No documents found.")
    logger.info("=" * 40)

    return {
        "query": question,
        "search_query": q_for_search,
        "generated_at": now_utc_iso(),
        "docs": docs,
        "best_text": final_context,
        "debug_info": {
            "engine_used": used_engine,
            "category": category,
            "doc_count": len(docs)
        }
    }
