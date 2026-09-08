# ──────────────────────────────────────────────────────────────────────────────
# Core/server/observe_lookup.py
# 관찰 lookup(스펙 2026-09-08 observe-lookup §3-2): 관찰 모델이 낸 검색어를 걸러 한 번 웹 검색하고
# 한 문장으로 요약해 구간 메모로 돌려준다. 검색은 채팅과 같은 web_tools.search, 요약은 중립 LLM.
# 실패는 예외 없이 ""(캐시에도 ""로 남겨 같은 검색어를 반복하지 않는다).
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import re
from collections import OrderedDict
from typing import Callable, Optional

from Core.ai import web_tools
from Core.ai.llm_handler import generate_llm_response, InputTypeValue

logger = logging.getLogger("server.handlers")

STOPWORDS = {"youtube", "chrome", "google", "windows", "code", "visual studio", "explorer", "edge",
             "firefox", "discord", "kakaotalk", "notepad", "excel", "word", "powerpoint", "unity", "terminal"}
_MAX_QUERY = 60
_MAX_NOTE = 120


def accept_query(raw) -> str:
    """서버 필터: 공백 접기·strip, 2~60자, 숫자만 아님, 소문자가 STOPWORDS와 같지 않음. 통과 못 하면 ''."""
    if not isinstance(raw, str):
        return ""
    q = re.sub(r"\s+", " ", raw).strip()
    if len(q) < 2 or len(q) > _MAX_QUERY or q.isdigit() or q.lower() in STOPWORDS:
        return ""
    return q


class LookupCache:
    """검색어 → 메모(실패는 ''). 서버 프로세스 수명, LRU 200."""
    MAX_ITEMS = 200

    def __init__(self):
        self._items: "OrderedDict[str, str]" = OrderedDict()

    def get(self, query: str) -> Optional[str]:
        if query not in self._items:
            return None
        self._items.move_to_end(query)
        return self._items[query]

    def put(self, query: str, note: str) -> None:
        self._items[query] = note
        self._items.move_to_end(query)
        while len(self._items) > self.MAX_ITEMS:
            self._items.popitem(last=False)

    def clear(self) -> None:
        self._items.clear()


lookup_cache = LookupCache()


def _first_snippet(results_text: str) -> str:
    """web_tools 출력("1. 제목 — url\n   요약\n2. ...")에서 첫 요약 줄."""
    lines = results_text.split("\n")
    for i, line in enumerate(lines):
        if line.startswith("1. ") and i + 1 < len(lines):
            return lines[i + 1].strip()
    return ""


def _clean_note(text) -> str:
    if not isinstance(text, str):
        return ""
    return re.sub(r"\s+", " ", text).strip()[:_MAX_NOTE]


def default_summarize(query: str, results_text: str):
    """중립 LLM 한 문장 요약(스펙 §3-2). 반환은 JSON 문자열(호출자가 파싱)."""
    return generate_llm_response(user_input=results_text, recent_conversation=[],
                                 inputType=InputTypeValue.OBSERVE_LOOKUP, emotion="", lookup_query=query)


def lookup(query: str, *, cache: Optional[LookupCache] = None,
           search_fn: Callable = web_tools.search, summarize_fn: Optional[Callable] = None) -> str:
    """검색 → 요약 → 메모(≤120자). 캐시 적중이면 네트워크·LLM 없이 반환. 실패는 ''."""
    cache = lookup_cache if cache is None else cache
    summarize_fn = default_summarize if summarize_fn is None else summarize_fn
    hit = cache.get(query)
    if hit is not None:
        return hit
    try:
        ok, text = search_fn(query, 3)
    except Exception as e:
        logger.warning(f"⚠️ Observe lookup: 검색 예외 ({e}) — {query[:40]}")
        ok, text = False, ""
    if not ok:
        cache.put(query, "")
        return ""
    note = ""
    try:
        raw = summarize_fn(query, text)
        parsed = json.loads(raw) if isinstance(raw, str) else None
        if isinstance(parsed, dict):
            note = _clean_note(parsed.get("note"))
    except Exception as e:
        logger.warning(f"⚠️ Observe lookup: 요약 실패 ({e}) — 첫 결과 요약문으로 대체")
    if not note:
        note = _clean_note(_first_snippet(text))
    cache.put(query, note)
    return note
