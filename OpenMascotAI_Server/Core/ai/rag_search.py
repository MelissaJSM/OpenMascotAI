# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/rag_search.py
# 통합 검색 모듈 (ddgs 실행기)
#
# 검색 여부·카테고리 판단은 여기서 하지 않는다. 호출자(llm_handler의 KoELECTRA
# 라우터 판정)가 결정한 category와 query를 받아 실행만 담당한다.
# 비용 상한: 검색 결과 본문 추가 fetch 없음(스니펫만), 전체 타임아웃·컨텍스트 길이 상한.
# ──────────────────────────────────────────────────────────────────────────────
import re
import sys
import time
import logging
from concurrent.futures import ThreadPoolExecutor, TimeoutError as FutureTimeout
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

# 비용 상한 (실측 2026-08-21: DDGS 1.9~2.0s + 검색문 1,983자 주입 시 pp +3.9s)
DDGS_TIMEOUT_SEC = 5          # ddgs 개별 요청 타임아웃(라이브러리 기본값과 같지만 명시·테스트로 고정)
NO_RESULT_TEXT = "검색 결과를 찾지 못했습니다."   # 결과 없음/타임아웃 폴백 문구 — llm_prompts가 같은 상수로 판별
RAG_SEARCH_TIMEOUT_SEC = 6.0  # 검색 전체 상한 — 초과 시 '결과 없음'으로 폴백, 채팅은 계속 진행
RAG_MAX_CONTEXT_CHARS = 1200  # 프롬프트에 주입하는 검색 컨텍스트 최대 길이(문서 단위로 채움)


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

    # 검색 전체 타임아웃 — 초과 시 결과 없음으로 폴백하고 채팅은 계속 진행한다.
    # with 블록(shutdown wait=True)을 쓰면 타임아웃이 무력화되므로 wait=False로 닫는다;
    # 남은 스레드는 ddgs 내부 배치 타임아웃(DDGS_TIMEOUT_SEC × 엔진 배치 수, 최악 ~15s)이 끝낸다 — 유계.
    pool = ThreadPoolExecutor(max_workers=1, thread_name_prefix="rag-search")
    try:
        fut = pool.submit(run_ddgs_search, q_for_search, category, max_results_search)
        try:
            docs = fut.result(timeout=RAG_SEARCH_TIMEOUT_SEC)
        except FutureTimeout:
            logger.warning(f"⏱️ [RAG] 검색 {RAG_SEARCH_TIMEOUT_SEC:.0f}s 초과 — 결과 없음으로 진행 ({q_for_search[:40]})")
            docs = []
            fut.cancel()
        except Exception as e:  # run_ddgs_search는 예외를 삼키지만 만약을 대비
            logger.error(f"❌ [RAG] 검색 실패: {e}")
            docs = []
    finally:
        pool.shutdown(wait=False)
    used_engine = "DDGS" if docs else "None"

    # 컨텍스트 조립 — 문서 단위로 채우다 상한 초과 시 중단 (프롬프트 주입 토큰 상한)
    formatted_texts: List[str] = []
    used = 0
    for d in docs:
        content = d['full_content'] if d['full_content'] else d['snippet']
        block = (
            f"### [문서 {d['index']} | {d['source']}]\n"
            f"- 제목: {d['title']}\n"
            f"- 링크: {d['url']}\n"
            f"- 내용: {content}\n"
        )
        if used + len(block) > RAG_MAX_CONTEXT_CHARS and formatted_texts:
            break
        formatted_texts.append(block[:RAG_MAX_CONTEXT_CHARS])  # 첫 문서가 혼자 초과해도 상한 내로
        used += len(formatted_texts[-1])
    if formatted_texts:
        final_context = "\n".join(formatted_texts)[:RAG_MAX_CONTEXT_CHARS]
    else:
        final_context = NO_RESULT_TEXT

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
