# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_web_tools.py
# 서버 실행 도구(web_search·read_webpage) — 출력 포맷(글자 단위)·오류 코드·상한·턴 캐시.
# 실제 네트워크는 타지 않는다(ddgs 계층은 전부 대역으로 교체).
# ──────────────────────────────────────────────────────────────────────────────
import time

import pytest

from types import SimpleNamespace

import Core.jarvis as jt
import Core.llm.rag_search as rag_search
import Core.llm.web_tools as web_tools
import Core.runtime.server_config as server_config
from Core.llm import url_guard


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
    """건별 상한 안의 결과라도 여러 건이 모이면 전체 상한(MAX_OUTPUT_CHARS)에서 잘린다."""
    fake_search["docs"] = [{"title": "T", "snippet": "s" * web_tools.MAX_SNIPPET_CHARS, "url": "https://x"}] * 8
    ok, out = web_tools.search("q", 8)
    assert ok and len(out) == jt.MAX_OUTPUT_CHARS


def test_read_page_output_capped_at_max_output_chars(monkeypatch):
    monkeypatch.setattr(web_tools, "fetch_full_content", lambda url: "본" * 5000)
    ok, out = web_tools.read_page("https://x")
    assert ok and len(out) == jt.MAX_OUTPUT_CHARS


def test_search_caps_each_title_and_snippet(fake_search):
    """결과 한 건의 제목·스니펫에도 상한이 있다 — yahoo 엔진이 동영상 묶음 카드의 제목 여러 개를 한 제목으로 붙여 내는 일이
    있어(2026-10-07 실측, 제목 223자) 한 건이 전체 상한(MAX_OUTPUT_CHARS)을 독차지해 뒤 결과를 밀어내지 않게 한다."""
    fake_search["docs"] = [{"title": "T" * 500, "snippet": "s" * 3000, "url": "https://x"},
                           {"title": "둘째", "snippet": "둘째 스니펫", "url": "https://y"}]
    ok, out = web_tools.search("q")
    first, second = out.split("\n2. ")
    title, snippet = first[len("1. "):].split(" — https://x\n   ")
    assert len(title) == web_tools.MAX_TITLE_CHARS
    assert len(snippet) == web_tools.MAX_SNIPPET_CHARS
    assert second == "둘째 — https://y\n   둘째 스니펫"


def test_search_leaves_ordinary_titles_and_snippets_alone(fake_search):
    """보통 길이의 제목·스니펫은 한 글자도 잘리지 않는다(데이터셋과 글자 단위로 같은 포맷 유지)."""
    fake_search["docs"] = [{"title": "미국 달러 → 대한민국 원 환율. USD/KRW 환전 - Wise", "snippet": "스니펫 " * 40, "url": "https://x"}]
    ok, out = web_tools.search("q")
    assert out == "1. 미국 달러 → 대한민국 원 환율. USD/KRW 환전 - Wise — https://x\n   " + ("스니펫 " * 40).strip()


# ── 오류 코드 ────────────────────────────────────────────────────

def test_search_no_results(fake_search):
    fake_search["docs"] = []
    assert web_tools.search("없는것") == (False, "no_results")


def test_search_exception_is_fetch_failed(fake_search):
    fake_search["raise"] = RuntimeError("boom")
    assert web_tools.search("q") == (False, "fetch_failed")


def test_search_unreachable_is_not_reported_as_no_results(fake_search):
    """인터넷이 끊겨 검색 엔진에 닿지 못하면 no_results가 아니라 fetch_failed(시간 초과로 끊겼으면 timeout)로 알리고,
    턴 캐시에 '결과 없음'으로 남기지 않는다(점검 2026-11-17 S-6 — 예전엔 "검색 결과 없음"으로 답했다)."""
    from Core.llm.rag_search import SearchUnavailable
    cache = {}
    fake_search["raise"] = SearchUnavailable("검색 엔진에 연결하지 못했습니다")
    assert web_tools.search("오늘 날씨", cache=cache) == (False, "fetch_failed")
    fake_search["raise"] = SearchUnavailable("검색 엔진에 연결하지 못했습니다", timed_out=True)
    assert web_tools.search("오늘 날씨", cache=cache) == (False, "timeout")
    assert cache == {} and len(fake_search["calls"]) == 2      # 실패는 캐시하지 않는다 — 다시 부르면 다시 찾는다


def test_search_reports_unreachable_ddgs_end_to_end(monkeypatch):
    """rag_search까지 이어서 — ddgs가 통신 예외를 내면 web_search 결과는 fetch_failed다(no_results가 아니다)."""
    from ddgs.exceptions import DDGSException
    from Core.llm import rag_search

    class Offline:
        def __init__(self, **kwargs): pass
        def text(self, query, **kwargs): raise DDGSException(DDGSException("ConnectError: no route to host"))

    monkeypatch.setattr(rag_search, "DDGS", Offline)
    assert web_tools.search("오늘 날씨") == (False, "fetch_failed")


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

# ── 읽는 주소 검사(보안 부록 S7) — fetch_full_content는 그대로 두고 이름 풀이·HTTP만 대역으로 바꾼다 ─────

class _Resp:
    def __init__(self, status=200, location=None, markdown="# 제목\n\n본문"):
        self.status_code = status
        self.headers = {"location": location} if location else {}
        self.text_markdown = markdown


@pytest.fixture
def web(monkeypatch):
    names = {"localhost": ["127.0.0.1"], "router.example": ["192.168.0.1"], "news.example": ["93.184.216.34"]}
    state = SimpleNamespace(pages={}, requested=[])

    class Client:
        def get(self, url):
            state.requested.append(url)
            return state.pages[url]

    def fake_resolve(host, port):
        if host not in names:
            raise OSError("name not found")
        return list(names[host])

    monkeypatch.setattr(url_guard, "resolve_host", fake_resolve)
    monkeypatch.setattr(rag_search, "_page_client", lambda: Client())
    return state


@pytest.mark.parametrize("url", ["http://127.0.0.1:3990/private-path", "localhost:3545/private-path",
                                 "http://router.example/private-path", "http://[::1]:3982/private-path", "10.0.0.1",
                                 "http://news.example\\@127.0.0.1/p", "http://user@news.example/p"])
def test_read_page_refuses_unsafe_or_private_targets_as_fetch_failed(web, url):
    assert web_tools.read_page(url) == (False, "fetch_failed")
    assert web.requested == []


def test_read_page_refuses_redirect_into_private_network(web):
    web.pages["https://news.example/a"] = _Resp(302, "http://router.example/private-path")
    assert web_tools.read_page("https://news.example/a") == (False, "fetch_failed")
    assert web.requested == ["https://news.example/a"]


def test_read_page_public_target_still_reads(web):
    web.pages["https://news.example/a"] = _Resp(markdown="# 오늘 소식\n\n본문")
    assert web_tools.read_page("news.example/a") == (
        True, "title: 오늘 소식\nurl: https://news.example/a\n---\n# 오늘 소식\n\n본문")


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


# ── 일반 채팅 웹 도구 스위치 (DB 설정 chat_web_tools — 라우터 삭제 커밋에서 env CHAT_WEB_TOOLS 대체) ─

@pytest.mark.parametrize("value,expected", [
    (True, True), (1, True), (False, False), (0, False),
])
def test_chat_web_tools_enabled_follows_db_setting(monkeypatch, value, expected):
    """일반 채팅에 웹 도구 2개를 실을지 — server_config.LLM.CHAT_WEB_TOOLS(기본 켜짐)를 그대로 따른다.
    off면 도구 없는 예전 순수 대화 경로."""
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", value)
    assert web_tools.chat_web_tools_enabled() is expected


def test_chat_web_tools_default_is_on_and_ignores_env(monkeypatch):
    """환경변수 스위치는 사라졌다 — CHAT_WEB_TOOLS/AUTOSEARCH env를 줘도 아무 영향이 없다."""
    monkeypatch.setenv("CHAT_WEB_TOOLS", "off")
    monkeypatch.setenv("AUTOSEARCH", "on")
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    assert web_tools.chat_web_tools_enabled() is True
    assert not hasattr(web_tools, "autosearch_enabled")


# ── 카탈로그 계약 ────────────────────────────────────────────────

def test_server_tools_set_and_catalog_entries():
    # S9: 기억 도구 2개(remember_fact·forget_fact)가 서버 실행 도구로 더해졌다 — 웹 도구 2개는 그대로 web 카테고리.
    # 점검 2026-11-17: 계산 도구(calculate — 서버 실행)와 마이크 음소거(set_mic_mute — 클라)가 더해졌다.
    assert jt.SERVER_TOOLS == {"web_search", "read_webpage", "remember_fact", "forget_fact", "calculate"}
    assert len(jt.CATALOG) == 98
    assert len([s for s in jt.CATALOG if not s.server_side]) == 93, "클라이언트 구현 도구 수"
    for name in jt.SERVER_TOOLS:
        spec = jt.get_tool(name)
        assert spec.server_side is True
        assert spec.risk_group is None and spec.dynamic_risk is None
    for name in jt.WEB_TOOL_NAMES:
        assert jt.get_tool(name).category == "web"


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


def test_recurring_and_undo_tools_contract():
    """2026-09-11 1차 보강 — repeat 인자·포모도로·되돌리기. 전부 클라 실행·risk 없음(safe)."""
    for name in ("set_alarm", "add_reminder"):
        spec = jt.get_tool(name)
        # 점검 2026-11-17 T3: 요일 목록(mon,wed,fri)·weekends를 받으려고 enum을 풀었다 — 값 검사는 클라 TimerStore가 한다
        assert "enum" not in spec.parameters["repeat"]
        assert "mon,tue,wed,thu,fri,sat,sun" in spec.parameters["repeat"]["description"]   # 예시 하나만 적으면 모델이 그대로 베낀다
        assert jt.validate_args(name, {"time": "07:00", "datetime": "2026-11-18 07:00", "text": "운동",
                                       "repeat": "mon,wed,fri"}) is None
        assert "repeat" not in spec.required
    pomo = jt.get_tool("start_pomodoro")
    assert pomo.category == "timer" and pomo.server_side is False
    assert pomo.risk_group is None and pomo.dynamic_risk is None and pomo.required == ()
    assert pomo.parameters["work_min"]["maximum"] == 180
    assert pomo.parameters["break_min"]["maximum"] == 60
    assert pomo.parameters["cycles"]["maximum"] == 12
    for name in ("undo_last", "list_undo"):
        spec = jt.get_tool(name)
        assert spec.category == "self" and spec.server_side is False
        assert spec.risk_group is None and spec.dynamic_risk is None
    assert jt.get_tool("undo_last").parameters["steps"]["maximum"] == 5
    assert jt.get_tool("list_undo").parameters == {}


def test_batch3_tools_contract():
    """2026-09-11 3차 — 브라우저 URL 읽기(web)·출력 장치 전환(system). 둘 다 safe·클라 실행."""
    b = jt.get_tool("get_browser_url")
    assert b.category == "web" and b.server_side is False and b.parameters == {} and b.risk_group is None
    a = jt.get_tool("set_audio_output")
    assert a.category == "system" and a.server_side is False and a.risk_group is None and a.dynamic_risk is None
    assert "device" in a.parameters and a.required == ()


def test_saved_routine_names_are_appended_to_routine_description():
    """배터리 실측(2026-09-11): 모델이 루틴 이름을 모르면 "작업 세트 켜줘"를 관찰 모드 토글로 오해했다 —
    클라가 보낸 이름을 설명 끝에 붙인다. 문자열만·공백 정리·중복 제거·10개/200자 상한. 없으면 설명 그대로."""
    base = jt.get_tool("routine").description
    tools = {t["function"]["name"]: t for t in jt.build_tools({"routines": [" 출근 모드 ", "작업 세트", "작업 세트", 3, ""]})}
    assert tools["routine"]["function"]["description"] == base + ". Saved: 출근 모드, 작업 세트"
    plain = {t["function"]["name"]: t for t in jt.build_tools({})}
    assert plain["routine"]["function"]["description"] == base
    assert jt.saved_routine_names({"routines": "not a list"}) == []
    many = jt.saved_routine_names({"routines": [f"r{i}" for i in range(30)]})
    assert len(many) == jt.ROUTINE_NAMES_MAX
    long = jt.saved_routine_names({"routines": ["x" * 150, "y" * 100, "z"]})
    assert long == ["x" * 150], "200자를 넘기는 이름부터 끊는다"


def test_user_alias_names_are_appended_to_launch_app_and_open_site():
    """4차 스펙 §4 — 사용자 별칭(앱/사이트)도 같은 방식으로 설명 끝에 'Known: …'."""
    tools = {t["function"]["name"]: t for t in jt.build_tools({"app_aliases": ["회사 메신저"], "site_aliases": ["우리 위키", "사내 포털"]})}
    assert tools["launch_app"]["function"]["description"].endswith(". Known: 회사 메신저")
    assert tools["open_site"]["function"]["description"].endswith(". Known: 우리 위키, 사내 포털")
    assert tools["routine"]["function"]["description"] == jt.get_tool("routine").description


def test_close_browser_tab_contract():
    spec = jt.get_tool("close_browser_tab")
    assert spec.category == "window" and spec.server_side is False and spec.risk_group is None and spec.required == ()
    assert "title" in spec.parameters


def test_routine_tool_contract():
    """2026-09-11 2차 보강 — 단일 도구 routine(action). save/delete만 alias_register 확인, run은 클라 러너가 판정."""
    spec = jt.get_tool("routine")
    assert spec.category == "self" and spec.server_side is False and spec.required == ("action",)
    assert spec.parameters["action"]["enum"] == ["save", "run", "list", "delete"]
    assert spec.parameters["steps"]["type"] == "array"
    assert spec.parameters["last_n"]["maximum"] == jt.ROUTINE_MAX_STEPS == 10
    assert spec.risk_group is None
    assert spec.dynamic_risk({"action": "save"}) == "alias_register"
    assert spec.dynamic_risk({"action": "Delete "}) == "alias_register"
    assert spec.dynamic_risk({"action": "run"}) is None
    assert spec.dynamic_risk({"action": "list"}) is None
    assert spec.dynamic_risk({}) is None
