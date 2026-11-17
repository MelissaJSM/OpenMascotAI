# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_lookup.py
# 관찰 lookup — 검색어 필터·캐시·검색+요약 (스펙 2026-09-08 observe-lookup §3-2).
# ──────────────────────────────────────────────────────────────────────────────
import json

from Core.observe import lookup as observe_lookup
from Core.observe.lookup import LookupCache, accept_query, lookup


# ── 필터 ──────────────────────────────────────────────────────────────────────

def test_accept_query_normalizes_and_keeps_proper_nouns():
    assert accept_query("  ONIMUSHA  ") == "ONIMUSHA"
    assert accept_query("Prince\nMaker 4") == "Prince Maker 4"


def test_accept_query_rejects_short_numeric_long_and_stopwords():
    assert accept_query("") == "" and accept_query("a") == "" and accept_query("12345") == ""
    assert accept_query("x" * 61) == ""
    for w in ("YouTube", "chrome", "Visual Studio", "WINDOWS", "Google", "Unity"):
        assert accept_query(w) == ""
    assert accept_query("YouTube Shorts") == "YouTube Shorts"     # 흔한 단어 + 다른 단어는 통과


def test_accept_query_strips_quotes_and_rejects_all_stopword_tokens():
    assert accept_query('"ONIMUSHA"') == "ONIMUSHA"
    assert accept_query("YouTube - Chrome") == ""                 # 토큰 전부 STOPWORDS면 거절
    assert accept_query("메모장") == "" and accept_query("Steam") == ""
    assert accept_query("YouTube Shorts") == "YouTube Shorts"


# ── 캐시 ──────────────────────────────────────────────────────────────────────

def test_cache_is_lru_200_and_stores_failures():
    c = LookupCache()
    for i in range(200):
        c.put(f"q{i}", f"n{i}")
    c.get("q0")
    c.put("q200", "")                       # 실패("")도 저장
    assert c.get("q0") == "n0" and c.get("q1") is None and c.get("q200") == ""


# ── lookup ────────────────────────────────────────────────────────────────────

def _search_ok(query, max_results=5, **kw):
    return True, "1. Onimusha — https://x\n   캡콤의 액션 게임 시리즈. 전국시대 배경.\n2. 다른 결과 — https://y\n   무관"


def test_lookup_searches_then_summarizes_and_caches(monkeypatch):
    cache = LookupCache()
    calls = {"search": 0, "sum": 0}
    def search_fn(q, *a, **k):
        calls["search"] += 1
        return _search_ok(q)
    def summarize_fn(query, results_text):
        calls["sum"] += 1
        assert query == "ONIMUSHA" and "캡콤" in results_text
        return json.dumps({"note": "캡콤의 액션 게임 시리즈"})
    note = lookup("ONIMUSHA", cache=cache, search_fn=search_fn, summarize_fn=summarize_fn)
    assert note == "캡콤의 액션 게임 시리즈"
    assert lookup("ONIMUSHA", cache=cache, search_fn=search_fn, summarize_fn=summarize_fn) == note
    assert calls == {"search": 1, "sum": 1}                  # 캐시 적중 — 네트워크·LLM 없음


def test_lookup_falls_back_to_first_snippet_when_summary_fails():
    for bad in ("JSON 아님", json.dumps({"note": ""}), None):
        note = lookup("ONIMUSHA", cache=LookupCache(), search_fn=_search_ok,
                      summarize_fn=lambda q, t, _b=bad: (_ for _ in ()).throw(RuntimeError("x")) if _b is None else _b)
        assert note == "캡콤의 액션 게임 시리즈. 전국시대 배경."


def test_lookup_returns_empty_and_caches_on_search_failure():
    cache = LookupCache()
    calls = []
    def search_fail(q, *a, **k):
        calls.append(q)
        return False, "no_results"
    assert lookup("ONIMUSHA", cache=cache, search_fn=search_fail, summarize_fn=lambda q, t: "x") == ""
    assert lookup("ONIMUSHA", cache=cache, search_fn=search_fail, summarize_fn=lambda q, t: "x") == ""
    assert calls == ["ONIMUSHA"] and cache.get("ONIMUSHA") == ""


def test_lookup_swallows_search_exception():
    def boom(q, *a, **k):
        raise OSError("net")
    assert lookup("ONIMUSHA", cache=LookupCache(), search_fn=boom, summarize_fn=lambda q, t: "x") == ""


def test_lookup_transient_failure_is_not_cached():
    cache = LookupCache()
    calls = []
    def search_timeout(q, *a, **k):
        calls.append(q)
        return False, "timeout"
    assert lookup("ONIMUSHA", cache=cache, search_fn=search_timeout, summarize_fn=lambda q, t: "x") == ""
    assert lookup("ONIMUSHA", cache=cache, search_fn=search_timeout, summarize_fn=lambda q, t: "x") == ""
    assert calls == ["ONIMUSHA", "ONIMUSHA"] and cache.get("ONIMUSHA") is None    # 캐시 안 됨 — 다시 검색


def test_lookup_offline_search_is_retried_once_the_network_is_back(monkeypatch):
    """인터넷이 끊긴 동안의 검색 실패를 '찾아봤는데 없음'으로 기억하지 않는다(점검 2026-11-17 S-6) — 실제 web_tools.search를
    거쳐서 확인한다. 예전엔 ddgs 실패가 no_results로 바뀌어 서버가 꺼질 때까지 그 검색어를 다시 찾지 않았다."""
    from ddgs.exceptions import DDGSException
    from Core.llm import rag_search, web_tools

    state = {"online": False, "calls": 0}

    class FlakyDDGS:
        def __init__(self, **kwargs): pass

        def text(self, query, **kwargs):
            state["calls"] += 1
            if not state["online"]:
                raise DDGSException(DDGSException("ConnectError: no route to host"))
            return [{"title": "ONIMUSHA", "href": "https://example.com/o", "body": "캡콤의 액션 게임"}]

    monkeypatch.setattr(rag_search, "DDGS", FlakyDDGS)
    cache = LookupCache()
    summarize = lambda q, t: json.dumps({"note": "캡콤의 액션 게임"})   # noqa: E731

    assert lookup("ONIMUSHA", cache=cache, search_fn=web_tools.search, summarize_fn=summarize) == ""
    assert cache.get("ONIMUSHA") is None                       # 실패는 캐시에 없다
    state["online"] = True
    assert lookup("ONIMUSHA", cache=cache, search_fn=web_tools.search, summarize_fn=summarize) == "캡콤의 액션 게임"
    assert state["calls"] == 2


def test_note_is_capped_at_120_and_whitespace_folded():
    note = lookup("Q", cache=LookupCache(), search_fn=_search_ok,
                  summarize_fn=lambda q, t: json.dumps({"note": "가\n나  " + "다" * 300}))
    assert note.startswith("가 나 다") and len(note) == 120


def test_module_default_cache_and_summarizer_exist():
    assert isinstance(observe_lookup.lookup_cache, LookupCache)
    assert callable(observe_lookup.default_summarize)


def test_no_info_summary_becomes_empty_note_without_snippet_fallback():
    """요약기가 "정보가 없다"는 문장을 내면 빈 메모 — 스니펫 폴백도 하지 않고, 캐시도 하지 않는다(요약 품질
    문제를 서버 수명 내내 굳히지 않게 — 최종 리뷰 반영)."""
    cache = LookupCache()
    note = lookup("Walkmill BBS", cache=cache, search_fn=_search_ok,
                  summarize_fn=lambda q, t: json.dumps({"note": "검색 결과에는 'Walkmill BBS'에 대한 정보가 없으며 다른 의미만 언급되어 있습니다."}))
    assert note == "" and cache.get("Walkmill BBS") is None


def test_no_info_check_looks_at_sentence_tail_only():
    """앞 절에 '알 수 없'이 있어도 뒤에서 설명하면 정상 메모(제목에 '알 수 없는'이 든 작품 포함)."""
    from Core.observe.lookup import _is_no_info
    assert not _is_no_info("정확한 개발사는 알 수 없으나 2015년 출시된 인디 게임이다.")
    assert not _is_no_info("알 수 없는 사용자는 2013년 한국 영화다.")
    assert _is_no_info("검색 결과로는 무엇인지 확인할 수 없습니다.")
    assert _is_no_info("'Walkmill BBS'에 대한 정보가 없음")


def test_snippet_fallback_rejects_no_info_and_empty_without_caching():
    """스니펫 폴백도 '정보 없음' 문장이나 빈 스니펫이면 빈 메모, 캐시 안 함."""
    cache = LookupCache()
    bad_summary = lambda q, t: "JSON 아님"   # noqa: E731
    text = "1. x — https://x\n   해당 페이지에 대한 정보를 찾을 수 없습니다.\n"
    assert lookup("Q1 Game", cache=cache, search_fn=lambda q, n: (True, text), summarize_fn=bad_summary) == ""
    assert lookup("Q2 Game", cache=cache, search_fn=lambda q, n: (True, "1. x — https://x\n"),
                  summarize_fn=bad_summary) == ""
    assert cache.get("Q1 Game") is None and cache.get("Q2 Game") is None


def test_cancel_after_search_skips_summary_and_caching():
    """검색 뒤 사용자 chat 선점(cancel)이 세팅돼 있으면 요약 LLM을 부르지 않고 캐시도 하지 않는다."""
    import threading
    ev = threading.Event()
    ev.set()
    called = []
    cache = LookupCache()
    note = lookup("ONIMUSHA", cache=cache, search_fn=_search_ok,
                  summarize_fn=lambda q, t: called.append(q) or json.dumps({"note": "x"}), cancel=ev)
    assert note == "" and called == [] and cache.get("ONIMUSHA") is None


def test_search_query_adds_activity_hint_once():
    """동음이의어 대비: game/video/coding엔 힌트를 붙이고, 이미 있거나 다른 활동이면 그대로(실측 2026-09-09)."""
    from Core.observe.lookup import search_query, summary_context
    assert search_query("Eternal Return", "game") == "Eternal Return 게임"
    assert search_query("Eternal Return 게임", "game") == "Eternal Return 게임"
    assert search_query("Zustand", "coding") == "Zustand 프로그래밍"
    assert search_query("Eternal Return", "browsing") == "Eternal Return"
    assert search_query("Eternal Return", "") == "Eternal Return"
    assert summary_context("game") == "게임" and summary_context("unknown") == "" and summary_context("") == ""


def test_lookup_uses_hinted_query_for_search_and_cache_key():
    cache = LookupCache()
    seen = []
    def search_fn(q, *a, **k):
        seen.append(q)
        return _search_ok(q)
    note = lookup("Eternal Return", activity="game", cache=cache, search_fn=search_fn,
                  summarize_fn=lambda q, t: json.dumps({"note": "님블뉴런의 배틀로얄 게임"}))
    assert note == "님블뉴런의 배틀로얄 게임" and seen == ["Eternal Return 게임"]
    assert cache.get("Eternal Return 게임") == note and cache.get("Eternal Return") is None
    # 같은 이름을 다른 활동에서 보면 다른 키 — 게임 메모가 잘못 재사용되지 않는다
    assert lookup("Eternal Return", activity="browsing", cache=cache, search_fn=search_fn,
                  summarize_fn=lambda q, t: json.dumps({"note": "철학 개념"})) == "철학 개념"


def test_default_summarize_passes_activity_context(monkeypatch):
    from Core.observe import lookup as ol
    seen = {}
    monkeypatch.setattr(ol, "generate_llm_response", lambda **kw: seen.update(kw) or '{"note": "n"}')
    assert lookup("Eternal Return", activity="game", cache=LookupCache(), search_fn=_search_ok) == "n"
    assert seen["lookup_context"] == "게임" and seen["lookup_query"] == "Eternal Return"


def test_default_summarize_passes_cancel(monkeypatch):
    """summarize_fn을 안 주면 기본 요약기가 cancel을 generate_llm_response까지 전달한다."""
    import threading
    from Core.observe import lookup as ol
    seen = {}
    monkeypatch.setattr(ol, "generate_llm_response", lambda **kw: seen.update(kw) or '{"note": "n"}')
    ev = threading.Event()
    assert lookup("ONIMUSHA", cache=LookupCache(), search_fn=_search_ok, cancel=ev) == "n"
    assert seen["cancel"] is ev and seen["lookup_query"] == "ONIMUSHA"
