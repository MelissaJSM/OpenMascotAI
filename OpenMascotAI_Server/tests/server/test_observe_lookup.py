# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_lookup.py
# 관찰 lookup — 검색어 필터·캐시·검색+요약 (스펙 2026-09-08 observe-lookup §3-2).
# ──────────────────────────────────────────────────────────────────────────────
import json

from Core.server import observe_lookup
from Core.server.observe_lookup import LookupCache, accept_query, lookup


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


def test_note_is_capped_at_120_and_whitespace_folded():
    note = lookup("Q", cache=LookupCache(), search_fn=_search_ok,
                  summarize_fn=lambda q, t: json.dumps({"note": "가\n나  " + "다" * 300}))
    assert note.startswith("가 나 다") and len(note) == 120


def test_module_default_cache_and_summarizer_exist():
    assert isinstance(observe_lookup.lookup_cache, LookupCache)
    assert callable(observe_lookup.default_summarize)


def test_no_info_summary_becomes_empty_note_without_snippet_fallback():
    """요약기가 "정보가 없다"는 문장을 내면 빈 메모(캐시 '')로 — 스니펫 폴백도 하지 않는다(실서버 스모크 반영)."""
    cache = LookupCache()
    note = lookup("Walkmill BBS", cache=cache, search_fn=_search_ok,
                  summarize_fn=lambda q, t: json.dumps({"note": "검색 결과에는 'Walkmill BBS'에 대한 정보가 없으며 다른 의미만 언급되어 있습니다."}))
    assert note == "" and cache.get("Walkmill BBS") == ""
