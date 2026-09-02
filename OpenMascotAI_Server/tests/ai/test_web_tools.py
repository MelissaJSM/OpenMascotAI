# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_web_tools.py
# 서버 실행 도구(web_search·read_webpage) — 출력 포맷(글자 단위)·오류 코드·상한·턴 캐시.
# 실제 네트워크는 타지 않는다(ddgs 계층은 전부 대역으로 교체).
# ──────────────────────────────────────────────────────────────────────────────
import time

import pytest

import Core.ai.jarvis_tools as jt
import Core.ai.web_tools as web_tools


def _docs(n=2):
    return [{"index": i, "title": f"제목{i}", "snippet": f"스니펫 {i}",
             "url": f"https://example.com/{i}", "source": "DDGS Text", "full_content": ""}
            for i in range(1, n + 1)]


@pytest.fixture
def fake_search(monkeypatch):
    """run_ddgs_search 대역 — 호출 인자를 기록하고 미리 정한 결과를 돌려준다."""
    state = {"calls": [], "docs": _docs(2), "raise": None, "sleep": 0.0}

    def fake(query, category, max_results):
        state["calls"].append((query, category, max_results))
        if state["sleep"]:
            time.sleep(state["sleep"])
        if state["raise"]:
            raise state["raise"]
        return state["docs"]

    monkeypatch.setattr(web_tools, "run_ddgs_search", fake)
    return state


# ── 포맷 ─────────────────────────────────────────────────────────

def test_search_output_format_is_byte_exact(fake_search):
    ok, out = web_tools.search("파이썬")
    assert ok is True
    assert out == ("1. 제목1 — https://example.com/1\n"
                   "   스니펫 1\n"
                   "2. 제목2 — https://example.com/2\n"
                   "   스니펫 2")
    assert fake_search["calls"] == [("파이썬", "text", 5)]


def test_search_respects_max_results_and_clamps(fake_search):
    fake_search["docs"] = _docs(8)
    ok, out = web_tools.search("q", 3)
    assert ok and out.count("\n") == 5 and out.startswith("1. ") and "4. " not in out
    web_tools.search("q2", 99)
    web_tools.search("q3", "x")
    assert [c[2] for c in fake_search["calls"]] == [3, 8, 5]


def test_read_page_output_format_is_byte_exact(monkeypatch):
    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: "# 문서 제목\n\n본문 내용")
    ok, out = web_tools.read_page("https://example.com/a")
    assert ok is True
    assert out == "title: 문서 제목\nurl: https://example.com/a\n---\n# 문서 제목\n\n본문 내용"


def test_read_page_title_falls_back_to_first_line_then_host(monkeypatch):
    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: "그냥 첫 줄\n둘째 줄")
    ok, out = web_tools.read_page("https://example.com/a")
    assert ok and out.startswith("title: 그냥 첫 줄\n")

    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: "   \n\n  x")
    ok, out = web_tools.read_page("example.com/b")     # 스킴 없으면 https:// 를 붙인다
    assert ok and out.startswith("title: x\nurl: https://example.com/b\n")


# ── 길이 상한 ────────────────────────────────────────────────────

def test_search_output_capped_at_max_output_chars(fake_search):
    fake_search["docs"] = [{"title": "T", "snippet": "s" * 5000, "url": "https://x"}]
    ok, out = web_tools.search("q")
    assert ok and len(out) == jt.MAX_OUTPUT_CHARS


def test_read_page_output_capped_at_max_output_chars(monkeypatch):
    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: "본" * 5000)
    ok, out = web_tools.read_page("https://x")
    assert ok and len(out) == jt.MAX_OUTPUT_CHARS


# ── 오류 코드 ────────────────────────────────────────────────────

def test_search_no_results(fake_search):
    fake_search["docs"] = []
    assert web_tools.search("없는것") == (False, "no_results")


def test_search_exception_is_fetch_failed(fake_search):
    fake_search["raise"] = RuntimeError("boom")
    assert web_tools.search("q") == (False, "fetch_failed")


def test_search_timeout(monkeypatch, fake_search):
    monkeypatch.setattr(web_tools, "SEARCH_TIMEOUT_SEC", 0.05)
    fake_search["sleep"] = 1.0
    assert web_tools.search("q") == (False, "timeout")


def test_read_page_empty_and_exception_and_timeout(monkeypatch):
    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: "")
    assert web_tools.read_page("https://x") == (False, "fetch_failed")

    def boom(url):
        raise RuntimeError("boom")

    monkeypatch.setattr(web_tools, "fetch_full_content", boom)
    assert web_tools.read_page("https://x") == (False, "fetch_failed")

    monkeypatch.setattr(web_tools, "EXTRACT_TIMEOUT_SEC", 0.05)
    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: time.sleep(1.0) or "x")
    assert web_tools.read_page("https://x") == (False, "timeout")

    assert web_tools.read_page("  ") == (False, "fetch_failed")


# ── 턴 캐시 ──────────────────────────────────────────────────────

def test_turn_cache_reuses_docs_without_second_search(fake_search):
    cache = {}
    ok1, out1 = web_tools.search("파이썬 3.13", cache=cache)
    ok2, out2 = web_tools.search("  파이썬   3.13 ", cache=cache)   # 정규화되어 같은 키
    assert ok1 and ok2 and out1 == out2
    assert len(fake_search["calls"]) == 1
    assert list(cache) == ["파이썬 3.13"]


def test_turn_cache_caches_empty_result_too(fake_search):
    fake_search["docs"] = []
    cache = {}
    assert web_tools.search("q", cache=cache) == (False, "no_results")
    assert web_tools.search("q", cache=cache) == (False, "no_results")
    assert len(fake_search["calls"]) == 1


def test_prefilled_cache_from_auto_rag_path_skips_network(fake_search):
    cache = {"내일 날씨": _docs(1)}
    ok, out = web_tools.search("내일 날씨", cache=cache)
    assert ok and out == "1. 제목1 — https://example.com/1\n   스니펫 1"
    assert fake_search["calls"] == []


def test_normalize_query():
    assert web_tools.normalize_query("  A  B\nC ") == "a b c"
    assert web_tools.normalize_query(None) == ""


# ── AUTOSEARCH (기본 off — 2026-08-25 E2E 실측으로 뒤집었고, 2026-09-02 일반 채팅까지 확장) ─

@pytest.mark.parametrize("value,expected", [
    (None, False), ("", False), ("off", False), ("0", False), ("no", False),
    ("on", True), ("1", True), ("true", True), ("YES", True), (" On ", True),
])
def test_autosearch_enabled_env(monkeypatch, value, expected):
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.delenv("JARVIS_AUTOSEARCH", raising=False)
    if value is not None:
        monkeypatch.setenv("AUTOSEARCH", value)
    assert web_tools.autosearch_enabled() is expected


def test_autosearch_legacy_alias_still_works(monkeypatch):
    """JARVIS_AUTOSEARCH는 하위 호환 별칭 — 둘 중 하나라도 on이면 on."""
    monkeypatch.delenv("AUTOSEARCH", raising=False)
    monkeypatch.setenv("JARVIS_AUTOSEARCH", "on")
    assert web_tools.autosearch_enabled() is True
    monkeypatch.setenv("AUTOSEARCH", "off")
    assert web_tools.autosearch_enabled() is True


@pytest.mark.parametrize("value,expected", [
    (None, True), ("", True), ("on", True), ("1", True), ("off", False), ("0", False), ("no", False),
])
def test_chat_web_tools_enabled_env(monkeypatch, value, expected):
    """일반 채팅에 웹 도구 2개를 실을지 — 기본 on. off면 예전 순수 대화 경로.
    빈 문자열(CHAT_WEB_TOOLS=)은 "값 없음"으로 흡수되어 기본값(on)을 따른다."""
    monkeypatch.delenv("CHAT_WEB_TOOLS", raising=False)
    if value is not None:
        monkeypatch.setenv("CHAT_WEB_TOOLS", value)
    assert web_tools.chat_web_tools_enabled() is expected


# ── 카탈로그 계약 ────────────────────────────────────────────────

def test_server_tools_set_and_catalog_entries():
    assert jt.SERVER_TOOLS == {"web_search", "read_webpage"}
    assert len(jt.CATALOG) == 89
    assert len([s for s in jt.CATALOG if not s.server_side]) == 87, "클라이언트 구현 도구 수"
    for name in jt.SERVER_TOOLS:
        spec = jt.get_tool(name)
        assert spec.category == "web" and spec.server_side is True
        assert spec.risk_group is None and spec.dynamic_risk is None


def test_server_tool_descriptions_match_training_data():
    assert jt.get_tool("web_search").description == (
        "Search the web and return top results (title, url, snippet). Use for current events, "
        "facts you are unsure of, prices, weather, news, or anything that needs up-to-date information")
    assert jt.get_tool("read_webpage").description == (
        "Fetch a web page and return its main text (max 2000 chars) so you can read or summarize it")


def test_server_tools_are_offered_to_the_model_and_gated_by_allow_web():
    names = [t["function"]["name"] for t in jt.build_tools({})]
    assert "web_search" in names and "read_webpage" in names
    off = [t["function"]["name"] for t in jt.build_tools({"allow_web": False})]
    assert "web_search" not in off and "read_webpage" not in off
    assert jt.category_allowed("web_search", {}) is True
    assert jt.category_allowed("web_search", {"allow_web": False}) is False
    assert jt.category_allowed("nope", {}) is False


def test_server_tools_are_read_only_safe():
    assert jt.risk_for("web_search", {"query": "x"}, {}) == "safe"
    assert jt.risk_for("read_webpage", {"url": "https://x"}, {"confirm_master": True}) == "safe"


def test_validate_args_for_server_tools():
    assert jt.validate_args("web_search", {"query": "x"}) is None
    assert jt.validate_args("web_search", {"query": "x", "max_results": 8}) is None
    assert jt.validate_args("web_search", {}) == "missing required argument: query"
    assert jt.validate_args("web_search", {"query": "x", "max_results": 9}) == \
        "argument 'max_results' above maximum 8"
    assert jt.validate_args("web_search", {"query": "x", "max_results": 0}) == \
        "argument 'max_results' below minimum 1"
    assert jt.validate_args("read_webpage", {}) == "missing required argument: url"
    assert jt.validate_args("read_webpage", {"url": 3}) == \
        "argument 'url' has wrong type (expected string)"
