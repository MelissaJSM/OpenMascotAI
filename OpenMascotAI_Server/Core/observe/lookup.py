# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/lookup.py
# 관찰 lookup(스펙 2026-09-08 observe-lookup §3-2): 관찰 모델이 낸 검색어를 걸러 한 번 웹 검색하고
# 한 문장으로 요약해 구간 메모로 돌려준다. 검색은 채팅과 같은 web_tools.search, 요약은 중립 LLM.
# 실패는 예외 없이 ""(결과 없음만 캐시에 ""로 남긴다 — 타임아웃·네트워크 오류 같은 일시 장애는
# 캐시하지 않고 다음 구간에서 다시 시도한다. §5).
# handler.py의 _stage_lookup이 accept_query → lookup()을 스레드에서 부른다(타임아웃 14초).
# EN: One-shot web lookup for an unfamiliar subject seen on screen — filters the model's query, runs
#     web_tools.search once, summarizes with a neutral LLM into a ≤120-char note for the timeline segment.
#     Process-lifetime LRU cache; called from observe/handler.py (_stage_lookup) in a worker thread.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import re
import threading
from collections import OrderedDict
from typing import Callable, Optional, Tuple

from Core.llm import web_tools
from Core.llm.handler import generate_llm_response, InputTypeValue
from Core.observe.timeline import _MAX_NOTE, ACTIVITY_KO   # 메모 상한은 타임라인 쪽이 정의(한 곳)

logger = logging.getLogger("server.handlers")

STOPWORDS = {"youtube", "chrome", "google", "windows", "code", "visual studio", "explorer", "edge",
             "firefox", "discord", "kakaotalk", "notepad", "excel", "word", "powerpoint", "unity", "terminal",
             "메모장", "탐색기", "설정", "steam", "naver", "네이버", "whale", "제어판"}
_MAX_QUERY = 60
# 검색어에 붙이는 화면 맥락 힌트(실측 2026-09-09: 'Eternal Return'만 검색하면 게임이 아니라 니체의 영원회귀가
# 나온다). 동음이의어가 흔한 활동만 — 나머지는 힌트가 오히려 결과를 흐린다. 캐시 키도 힌트가 붙은 검색어.
SEARCH_HINTS = {"game": "게임", "video": "영상", "coding": "프로그래밍"}
# 요약기에 주는 맥락(어떤 화면에서 본 이름인지) — 판단 불가 활동은 맥락 없음.
_NO_CONTEXT_ACTIVITIES = {"unknown", "idle"}
# 개행·탭 등 공백성 제어문자는 뒤이은 공백 접기가 처리하므로 여기서는 따옴표와
# 비공백 제어문자만 없앤다(순서를 바꾸면 "Prince\nMaker" 같은 개행이 그냥 사라져 버린다).
_QUOTE_CTRL_RE = re.compile(r"[\"'`\x00-\x08\x0b\x0c\x0e-\x1f\x7f]")
_TOKEN_SPLIT_RE = re.compile(r"[^\w]+", re.UNICODE)


def accept_query(raw) -> str:
    """서버 필터: 따옴표·제어문자 제거 후 공백 접기·strip, 2~60자, 숫자만 아님. 정규화된 전체 문자열이나
    (구두점으로 나눈) 모든 토큰이 STOPWORDS와 같으면 거절. 통과 못 하면 ''."""
    if not isinstance(raw, str):
        return ""
    q = _QUOTE_CTRL_RE.sub("", raw)
    q = re.sub(r"\s+", " ", q).strip()
    if len(q) < 2 or len(q) > _MAX_QUERY or q.isdigit():
        return ""
    tokens = [t.lower() for t in _TOKEN_SPLIT_RE.split(q) if t]
    if q.lower() in STOPWORDS or (tokens and all(t in STOPWORDS for t in tokens)):
        return ""
    return q


class LookupCache:
    """검색어 → 메모(실패는 ''). 서버 프로세스 수명, LRU 200. 스레드 안전(threading.Lock)."""
    MAX_ITEMS = 200

    def __init__(self):
        """빈 캐시. 항목 순서가 LRU 순서다(OrderedDict)."""
        self._items: "OrderedDict[str, str]" = OrderedDict()
        self._lock = threading.Lock()

    def get(self, query: str) -> Optional[str]:
        """캐시 조회 — 적중이면 LRU 최신으로 올리고 메모(빈 문자열 = 결과 없음 캐시)를, 없으면 None을 돌려준다."""
        with self._lock:
            if query not in self._items:
                return None
            self._items.move_to_end(query)
            return self._items[query]

    def put(self, query: str, note: str) -> None:
        """메모를 저장하고 LRU 최신으로. MAX_ITEMS를 넘으면 가장 오래된 항목부터 버린다."""
        with self._lock:
            self._items[query] = note
            self._items.move_to_end(query)
            while len(self._items) > self.MAX_ITEMS:
                self._items.popitem(last=False)

    def clear(self) -> None:
        """캐시를 비운다(테스트·수동 초기화용)."""
        with self._lock:
            self._items.clear()


lookup_cache = LookupCache()


def search_query(query: str, activity: str = "") -> str:
    """실제로 내보내는 검색어 = 검색어 + 활동 힌트(있을 때). 힌트가 이미 들어 있으면 붙이지 않는다."""
    hint = SEARCH_HINTS.get(activity, "")
    if not hint or hint in query:
        return query
    return f"{query} {hint}"


def summary_context(activity: str = "") -> str:
    """요약기에 줄 화면 맥락 낱말(예: '게임'). 모르는/자리 비움 활동이면 빈 문자열."""
    if not activity or activity in _NO_CONTEXT_ACTIVITIES:
        return ""
    return ACTIVITY_KO.get(activity, "")


def _first_snippet(results_text) -> str:
    """web_tools 출력("1. 제목 — url\n   요약\n2. ...")에서 첫 요약 줄. 문자열이 아니면 ''(예외 없이)."""
    if not isinstance(results_text, str):
        return ""
    lines = results_text.split("\n")
    for i, line in enumerate(lines):
        if line.startswith("1. ") and i + 1 < len(lines):
            return lines[i + 1].strip()
    return ""


# 요약기가 빈 문자열 대신 "정보가 없다"는 문장을 내는 경우(실서버 스모크 2026-09-08: 'Walkmill BBS') —
# 그런 문장은 메모가 아니므로 버린다(캐릭터가 "검색 결과에 정보가 없으며…"를 읽지 않게).
# '정보가 없다/찾을 수 없다'는 어디 있든 결과가 무관하다는 뜻이라 거절하고, '알 수 없'처럼 한 절에도 흔한 말은
# 문장 끝(서술어) 근처에서만 본다 — "개발사는 알 수 없으나 2015년 출시된 인디 게임이다"나 제목이
# '알 수 없는 …'인 작품은 정상 메모(최종 리뷰 반영). 이 판정은 요약 품질 문제라 캐시하지 않는다.
_NO_INFO_STRONG = ("정보가 없", "정보는 없", "정보를 찾을 수 없", "찾을 수 없")
_NO_INFO_TAIL = ("알 수 없", "확인할 수 없", "언급되지 않", "언급되어 있지 않", "관련 없", "관련이 없", "나타나지 않",
                 "포함되어 있지 않")
_NO_INFO_TAIL_LEN = 16


def _clean_note(text) -> str:
    """메모 정규화 — 문자열이 아니면 '', 공백 접기·strip 뒤 _MAX_NOTE(120자)로 자른다."""
    if not isinstance(text, str):
        return ""
    return re.sub(r"\s+", " ", text).strip()[:_MAX_NOTE]


def _is_no_info(note: str) -> bool:
    """요약(또는 스니펫)이 '모른다'는 설명문으로 끝나면 True — 빈 메모로 취급."""
    if any(m in note for m in _NO_INFO_STRONG):
        return True
    tail = note.rstrip(" .!?。")[-_NO_INFO_TAIL_LEN:]
    return any(m in tail for m in _NO_INFO_TAIL)


def default_summarize(query: str, results_text: str, cancel: Optional[threading.Event] = None,
                      context: str = "") -> str:
    """중립 LLM 한 문장 요약(스펙 §3-2). 반환은 JSON 문자열(호출자가 파싱). cancel은 사용자 chat 선점
    이벤트 — 세팅돼 있으면 model_lock을 잡기 전에 LLMCancelled로 빠져나온다. context는 화면 맥락 낱말."""
    return generate_llm_response(user_input=results_text, recent_conversation=[],
                                 inputType=InputTypeValue.OBSERVE_LOOKUP, emotion="", lookup_query=query,
                                 lookup_context=context, cancel=cancel)


def lookup(query: str, *, activity: str = "", cache: Optional[LookupCache] = None,
           search_fn: Callable[[str, int], Tuple[bool, str]] = web_tools.search,
           summarize_fn: Optional[Callable[[str, str], str]] = None,
           cancel: Optional[threading.Event] = None) -> str:
    """검색 → 요약 → 메모(≤120자). query는 accept_query를 통과한 정규화 검색어여야 한다.
    activity(관찰 activity)는 검색어 힌트(search_query)와 요약 맥락(summary_context)이 된다.
    캐시 적중이면 네트워크·LLM 없이 반환(키 = 힌트 붙은 검색어). 실패는 ''(예외 없이). 결과 없음(no_results)과
    성공한 메모만 캐시하고, 타임아웃·네트워크 오류 같은 일시 장애·요약 품질 문제('정보가 없다'·빈 스니펫)·취소는
    캐시하지 않는다(다음 구간에서 재시도, lookup_tried가 구간당 1회를 보장). cancel(사용자 chat 선점)이
    검색 뒤에 세팅돼 있으면 요약 LLM을 부르지 않는다."""
    if not query:
        return ""
    cache = lookup_cache if cache is None else cache
    if summarize_fn is None:
        context = summary_context(activity)
        summarize_fn = lambda q, t: default_summarize(q, t, cancel=cancel, context=context)   # noqa: E731
    sq = search_query(query, activity)
    hit = cache.get(sq)
    if hit is not None:
        return hit
    try:
        ok, text = search_fn(sq, 3)
    except Exception as e:
        logger.warning(f"⚠️ Observe lookup: 검색 예외 ({e}) — {query[:40]}")
        ok, text = False, ""
    if not ok:
        if text == web_tools.ERR_NO_RESULTS:
            cache.put(sq, "")
        return ""
    if cancel is not None and cancel.is_set():
        return ""                                 # 사용자 chat이 왔다 — 요약 LLM으로 model_lock을 잡지 않는다
    note = ""
    try:
        raw = summarize_fn(query, text)
        parsed = json.loads(raw) if isinstance(raw, str) else None
        if isinstance(parsed, dict):
            note = _clean_note(parsed.get("note"))
            if _is_no_info(note):
                return ""                         # 스니펫 폴백도 하지 않는다 — 결과 자체가 무관하다는 뜻
    except Exception as e:
        logger.warning(f"⚠️ Observe lookup: 요약 실패 ({e}) — 첫 결과 요약문으로 대체")
    if not note:
        note = _clean_note(_first_snippet(text))
        if not note or _is_no_info(note):
            return ""                             # 스니펫도 쓸모없음 — 캐시하지 않는다(요약 품질 문제일 수 있음)
    cache.put(sq, note)
    return note
