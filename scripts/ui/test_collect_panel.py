# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_collect_panel.py
# 관리 패널 기본 화면 글 수집기의 순수 함수 테스트 — 주소·항목 만들기, 수집·접기 스크립트 계약, 읽기 전용 지킴이(쓰기 답·소켓 글),
# 가짜 상태 표(탭·덧씌우기·서버 원문과 같은 문장·그 상태가 그려졌다는 표시와 웹 코드 id), 하위 화면 표, 자리 이름, 명령줄(종료 코드·--state·
# 요약 줄·쓰고 있는 패널 자리 경고), playwright 대역으로 본 브라우저 쪽 배선(요청 답·소켓 중계와 그 글 수·기본 창·탭 도는 순서·표시 확인).
# 실제 크로미움 테스트 셋은 playwright가 있을 때만 돈다.
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
# EN: Pure-function tests for the control-panel simple-view collector (URL, items, collect/fold script contracts, read-only
#     guard, fake-state table and its markers, sub-view table, spot names, CLI exit codes, --state, the summary line and the
#     live-port warning) plus the browser-side wiring against playwright stand-ins (socket frame count, marker check). The
#     three real-browser tests run only where playwright is installed.
# ──────────────────────────────────────────────────────────────────────────────
import copy
import json
import re
from pathlib import Path
from types import SimpleNamespace

import pytest

import check_simple_view as c
import collect_panel as cp

ROOT = Path(__file__).resolve().parents[2]      # 저장소 루트


def read(rel: str) -> str:
    """저장소 루트 기준 파일 글(UTF-8)."""
    return (ROOT / rel).read_text(encoding="utf-8")


# ── 주소·항목 ────────────────────────────────────────────────────────────────
def test_page_url_adds_view_and_lang():
    assert cp.page_url("http://127.0.0.1:3990/", "en") == "http://127.0.0.1:3990/?view=simple&lang=en"
    assert cp.page_url("http://127.0.0.1:3990", "ko", "advanced") == "http://127.0.0.1:3990/?view=advanced&lang=ko"


@pytest.mark.parametrize("lang, view", [("jp", "simple"), ("ko", "expert")])
def test_page_url_rejects_unknown(lang, view):
    with pytest.raises(ValueError):
        cp.page_url("http://127.0.0.1:3990", lang, view)


def test_to_items_dedupes_and_drops_blank():
    items = cp.to_items("tab/monitoring", "ko", ["준비됨", "  ", "준비됨", "시작", None])
    assert items == [{"lang": "ko", "where": "tab/monitoring", "text": "준비됨"},
                     {"lang": "ko", "where": "tab/monitoring", "text": "시작"}]


def test_items_feed_the_checker():
    items = cp.to_items("tab/llm", "ko", ["컨텍스트 13312", "대화 모델"])
    got = [(v.where, v.rule_id) for v in c.check_items(items, c.load_terms())]
    assert got == [("tab/llm", "context-ko")]


def test_gathered_rejects_empty():
    with pytest.raises(cp.CollectError):
        cp._gathered("tab/llm", "ko", ["  ", None])
    assert cp._gathered("tab/llm", "ko", ["대화 모델"]) == [{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}]


# ── 브라우저에서 도는 스크립트의 계약 ────────────────────────────────────────
def test_visible_text_script_contract():
    # 사용자 데이터·'▸ 자세히'·글 상자는 빼고, 안내 글과 보이는 select의 숨지 않은 선택지 글은 모두 넣고, 숨은 요소는 뺀다는 계약
    js = cp.VISIBLE_TEXTS_JS
    for needle in ("[data-user-text]", "[data-detail]", "textarea", "select", "placeholder", "el.options", "opt.hidden",
                   "checkVisibility"):
        assert needle in js, needle
    assert "selectedIndex" not in js      # 고른 것 하나가 아니라 선택지 전부(펼쳐야 보이는 목록도 기본 화면 글이다)


def test_open_folds_script_contract():
    # 보이는 닫힌 <details>만, '▸ 자세히'(data-detail)·사용자 데이터 안은 펼치지 않고, 누르지 않고 open을 켠다는 계약
    js = cp.OPEN_FOLDS_JS
    for needle in ("details:not([open])", "[data-detail]", "[data-user-text]", "checkVisibility", ".open = true"):
        assert needle in js, needle
    assert "click" not in js


# ── 읽기 전용 지킴이 ─────────────────────────────────────────────────────────
@pytest.mark.parametrize("method, url, expected", [
    ("POST", "http://127.0.0.1:3986/api/ui/dirty", {"ok": True}),
    ("PUT", "http://127.0.0.1:3986/api/config?defer_restart=1", {"ok": True}),
    ("DELETE", "http://127.0.0.1:3986/api/llm/api-key?preset=openai", {"ok": True}),
    ("post", "http://127.0.0.1:3986/api/server/start", {"ok": True}),
    ("GET", "http://127.0.0.1:3986/api/state", None),
    ("GET", "http://127.0.0.1:3986/api/usage?range=today", None),
    ("POST", "http://127.0.0.1:3986/js/main.js", None),
    ("GET", "http://127.0.0.1:3986/i18n/en.json", None),
])
def test_write_answer_answers_only_non_get_api_requests(method, url, expected):
    assert cp.write_answer(method, url) == expected


def test_write_answer_estimate_and_copies():
    answer = cp.write_answer("POST", "http://127.0.0.1:3986/api/llm/vram-estimate")
    assert answer == cp.VRAM_ESTIMATE and answer["gpus"] and answer["gpus"][0]["level"] == "ok"
    answer["gpus"].clear()                                   # 답을 고쳐도 표는 그대로
    cp.write_answer("POST", "http://127.0.0.1:3986/api/ui/dirty")["ok"] = False
    assert cp.VRAM_ESTIMATE["gpus"] and cp.OK_ANSWER == {"ok": True}


def test_api_path():
    assert cp.api_path("http://127.0.0.1:3986/api/usage?range=month") == "/api/usage"
    assert cp.api_path("http://127.0.0.1:3986/js/api.js") == ""
    assert cp.api_path("http://127.0.0.1:3986/") == ""


def test_ws_frame_merges_status_only_for_states_that_fake_it():
    frame = json.dumps({"type": "status", "payload": {"running": True, "overall": "running(ready)", "in": "running(ready)",
                                                      "provider_mode": "local", "diagnosis": None}})
    got = json.loads(cp.ws_frame("problem", frame))
    assert got["type"] == "status"
    assert got["payload"]["running"] is False and got["payload"]["overall"] == "오류 발생" and got["payload"]["in"] == "stopped"
    assert got["payload"]["diagnosis"]["seq"] == 1 and got["payload"]["provider_mode"] == "local"   # 상태에 없는 칸은 진짜 그대로
    api = json.loads(cp.ws_frame("external", frame))["payload"]
    assert api["provider_mode"] == "api" and api["llm_backend"]["active"] == "api" and api["running"] is True
    other = json.dumps({"type": "gpu", "payload": {"list": []}})
    for state, message in (("problem", other), ("normal", frame), ("downloading", frame), ("problem", "not json"),
                           ("problem", bytes([0]) + b"binary")):
        assert cp.ws_frame(state, message) == message, state
    assert cp.STATES["problem"]["status"]["diagnosis"]["seq"] == 1      # 표는 그대로


# ── 덧씌우기 ─────────────────────────────────────────────────────────────────
def test_deep_merge_merges_nested_dicts_without_touching_inputs():
    base = {"a": {"x": 1, "y": [1, 2]}, "b": None, "keep": "real"}
    patch = {"a": {"y": [3], "z": {"q": 1}}, "b": {"c": 2}}
    before = copy.deepcopy((base, patch))
    out = cp.deep_merge(base, patch)
    assert out == {"a": {"x": 1, "y": [3], "z": {"q": 1}}, "b": {"c": 2}, "keep": "real"}
    assert (base, patch) == before
    out["a"]["z"]["q"] = 9
    out["a"]["x"] = 0
    assert patch["a"]["z"]["q"] == 1 and base["a"]["x"] == 1      # 결과가 입력을 나눠 갖지 않는다
    assert cp.deep_merge({"a": 1}, None) is None and cp.deep_merge(None, {"a": 1}) == {"a": 1}


# ── 상태 표 ──────────────────────────────────────────────────────────────────
def test_state_table_covers_five_states_with_tabs():
    assert cp.STATE_NAMES == ("normal", "first_run", "problem", "external", "downloading")
    assert set(cp.STATES) == set(cp.STATE_NAMES)
    normal = cp.STATES["normal"]
    assert normal["tabs"] is None and normal["sidebar"] is True        # 평소는 사이드바와 보이는 탭 전부
    assert normal["status"] is None and normal["get"] == {}             # 평소는 아무것도 덧씌우지 않는다
    # 기본 화면 사이드바 탭(고급 전용 data-level="advanced" 버튼 빼고) — Ui/web/index.html
    index = read("OpenMascotAI_Server/Ui/web/index.html")
    basic = [m.group(2) for m in re.finditer(r'<button class="nav-btn( active)?" data-tab="(\w+)">', index)]
    assert "monitoring" in basic and "logs" not in basic
    expected = {"first_run": ("monitoring", "llm", "library", "character"), "problem": ("monitoring",),
                "external": ("monitoring", "llm"), "downloading": ("library", "monitoring")}
    for name, tabs in expected.items():
        spec = cp.STATES[name]
        assert spec["tabs"] == tabs and set(tabs) <= set(basic), name
        assert spec["sidebar"] is False and (spec["get"] or spec["status"]), name


def test_normal_state_fakes_nothing():
    real = {"status": {"running": True}, "downloads": {}}
    for path in ("/api/state", "/api/config", "/api/setup-check", "/api/usage"):
        assert not cp.fakes("normal", path)
        assert cp.get_patch("normal", path, real) is None
    assert cp.fake_json("normal", "/api/state", real) == real


def test_first_run_state_fakes():
    real = {"status": {"running": True, "overall": "running(ready)", "tts": "running", "diagnosis": {"seq": 4}},
            "downloads": {"LlamaCpp": {"key": "LlamaCpp", "installed": True, "done": True, "available": True, "size_bytes": 7,
                                       "status_text": "상태: 이미 설치됨"},
                          "Lora_lucia_31b": {"key": "Lora_lucia_31b", "installed": True}},
            "gpu": {"list": [1]}}
    before = copy.deepcopy(real)
    got = cp.fake_json("first_run", "/api/state", real)
    assert got["status"]["running"] is False and got["status"]["overall"] == "stopped" and got["status"]["tts"] == "stopped"
    assert got["status"]["diagnosis"] is None and got["status"]["provider_mode"] == "local"
    rows = got["downloads"]
    assert set(cp.ESSENTIAL_KEYS + cp.MODEL_KEYS) | {"Lora_lucia_31b"} == set(rows)
    assert all(row["installed"] is False and row["running"] is False and row["status_text"] == "상태: 대기" for row in rows.values())
    assert rows["LlamaCpp"]["size_bytes"] == 7 and rows["LlamaCpp"]["available"] is True     # 크기·받을 수 있는지는 진짜 그대로
    assert got["gpu"] == {"list": [1]} and real == before
    setup = cp.fake_json("first_run", "/api/setup-check", {"essentials": {"ok": 7, "total": 7, "missing": []}, "ready": True})
    assert setup["ready"] is False and setup["essentials"]["ok"] == 0 and setup["essentials"]["missing"]
    assert setup["model"]["ok"] is False and setup["character"] == {"ok": False, "name": False, "concept": False}
    config = cp.fake_json("first_run", "/api/config", {"config": {"CHARACTER_NAME": "루시아", "TTS_MODE": 1}, "defaults": {}})
    assert config["config"]["CHARACTER_NAME"] == "" and config["config"]["CHARACTER_CONCEPT"] == ""
    assert config["config"]["TTS_MODE"] == 1 and config["defaults"] == {}
    runtime = cp.fake_json("first_run", "/api/server/runtime", {"running": True, "clients": 2, "client_list": [{"name": "pc"}],
                                                                "port_conflicts": []})
    assert runtime["running"] is False and runtime["client_list"] == [] and runtime["port_conflicts"] == []


def test_problem_state_fakes():
    got = cp.fake_json("problem", "/api/state", {"status": {"running": True, "overall": "running(ready)", "diagnosis": None},
                                                 "downloads": {"Emotion": {"installed": True}}})
    status = got["status"]
    assert status["running"] is False and status["error_hint"] is True and status["llm"] == "error"
    assert status["overall"] == "오류 발생"
    d = status["diagnosis"]
    assert d["code"] == "unknown" and d["seq"] == 1 and d["action"] == {"kind": "tab", "target": "logs", "key": ""}
    for name in ("summary", "advice", "detail"):
        assert d[f"{name}_i18n"] == {"tpl": d[name], "args": []}
    assert got["downloads"] == {"Emotion": {"installed": True}}        # 상태 틀만 바꾼다
    assert not cp.fakes("problem", "/api/config") and cp.fakes("problem", "/api/server/runtime")


def test_external_state_fakes():
    config = cp.fake_json("external", "/api/config", {"config": {"LLM_PROVIDER_MODE": "local", "API_BASE_URL": "", "CONTEXT": 13312,
                                                                 "API_KEY_HINTS": {"openai": "", "anthropic": ""}},
                                                      "panel_only_keys": ["API_KEY"]})
    assert config["config"]["LLM_PROVIDER_MODE"] == "api" and config["config"]["API_KEY_SET"] is True
    assert config["config"]["API_KEY_HINT"].endswith("abcd") and config["config"]["API_MODEL"] == cp.API_MODEL
    # 키 칸은 서비스별 힌트 표를 먼저 본다(계획 8) — 고른 서비스 칸만 덧씌우고 다른 서비스는 진짜 그대로
    assert config["config"]["API_KEY_HINTS"] == {cp.API_PRESET: cp.API_KEY_HINT, "anthropic": ""}
    assert config["config"]["CONTEXT"] == 13312 and config["panel_only_keys"] == ["API_KEY"]
    state = cp.fake_json("external", "/api/state", {"status": {"running": False, "provider_mode": "local", "llm_backend": None}})
    assert state["status"]["provider_mode"] == "api" and state["status"]["llm_backend"]["active"] == "api"
    assert state["status"]["running"] is False                           # 서버 켜짐 여부는 진짜 그대로
    usage = cp.fake_json("external", "/api/usage", {"range": "today", "rows": [], "totals": {"calls": 0}, "cost": {"estimated_usd": None}})
    assert usage["cost"]["estimated_usd"] > 0.01 and usage["totals"]["calls"] > 0 and usage["range"] == "today"
    setup = cp.fake_json("external", "/api/setup-check", {"model": {"ok": False, "mode": "local"}, "ready": False})
    assert setup["model"]["mode"] == "api" and setup["model"]["ok"] is True


def test_downloading_state_fakes():
    got = cp.fake_json("downloading", "/api/state", {"status": {"running": True},
                                                     "downloads": {"Emotion": {"key": "Emotion", "installed": True, "available": True},
                                                                   "Asr": {"key": "Asr", "installed": True}}})
    row = got["downloads"][cp.DOWNLOADING_KEY]
    assert row["running"] is True and 0 < row["pct"] < 100 and row["received"] < row["total"]
    assert row["status_text_i18n"]["tpl"].format(*row["status_text_i18n"]["args"]) == row["status_text"]
    assert row["available"] is True and got["downloads"]["Asr"] == {"key": "Asr", "installed": True}
    assert got["status"] == {"running": True}                            # 상태 틀은 그대로
    setup = cp.fake_json("downloading", "/api/setup-check", {"essentials": {"ok": 6, "total": 6, "missing": []}, "ready": True})
    assert setup["essentials"] == {"ok": 5, "total": 6, "missing": [cp.DOWNLOADING_KEY]} and setup["ready"] is False
    again = cp.fake_json("downloading", "/api/setup-check", {"essentials": {"ok": 4, "total": 6, "missing": ["Asr", "Emotion"]}})
    assert again["essentials"] == {"ok": 4, "total": 6, "missing": ["Asr", "Emotion"]}


def test_fake_rows_use_the_library_tab_keys():
    src = read("OpenMascotAI_Server/Ui/web/js/tabs/library.js")
    keys = lambda name: re.findall(r'"(\w+)"', re.search(rf"const {name} = \[(.*?)\];", src).group(1))  # noqa: E731
    assert list(cp.ESSENTIAL_KEYS) == keys("ESSENTIAL_KEYS")
    assert list(cp.MODEL_KEYS) == keys("QWEN_KEYS")
    assert cp.DOWNLOADING_KEY in cp.ESSENTIAL_KEYS
    assert set(cp.FIRST_RUN_SETUP["essentials"]["missing"]) <= set(cp.ESSENTIAL_KEYS)


def test_fake_texts_are_the_servers_own_sentences():
    # 가짜 상태의 문장은 서버 원문 그대로여야 한다 — 바뀌면 화면이 옛 문장을 보이고 영어 번역도 빗나간다
    diagnosis = read("OpenMascotAI_Server/Core/runtime/failure_diagnosis.py")
    for name in ("summary", "advice", "detail"):
        assert f'ui_text("{cp.PROBLEM_DIAGNOSIS[name]}")' in diagnosis, name
    assert '"unknown", ()' in diagnosis and 'tab_action("logs"))' in diagnosis
    supervisor = read("OpenMascotAI_Server/Core/manager/supervisor.py")
    assert 'ui_str("오류 발생")' in supervisor and f'"{cp.API_STATUS["llm_backend"]["label_i18n"]["tpl"]}"' in supervisor
    assert f'ui_str("{cp.FIRST_RUN_SETUP["model"]["problem"]}")' in read("OpenMascotAI_Server/Core/manager/readiness.py")
    jobs = read("OpenMascotAI_Server/Core/manager/download_jobs.py")
    assert f'"{cp.DOWNLOADING_ROW["status_text_i18n"]["tpl"]}"' in jobs and f'"{cp.IDLE_ROW["status_text"]}"' in jobs


# ── 하위 화면·자리 이름 ──────────────────────────────────────────────────────
def test_sub_views_exist_in_library_js():
    src = read("OpenMascotAI_Server/Ui/web/js/tabs/library.js")
    assert cp.SUB_VIEWS == {"library": (("qwen", "#lib-subtab-qwen"), ("lora", "#lib-subtab-lora"))}
    assert set(cp.SUB_VIEW_HOME) == set(cp.SUB_VIEWS)
    for tab, subs in cp.SUB_VIEWS.items():
        for _name, selector in subs + (("home", cp.SUB_VIEW_HOME[tab]),):
            assert selector.startswith("#") and f'id="{selector[1:]}"' in src, selector


@pytest.mark.parametrize("state, tab, sub, expected", [
    ("normal", None, None, "sidebar"),
    ("normal", "llm", None, "tab/llm"),
    ("normal", "library", "qwen", "tab/library/qwen"),
    ("first_run", "monitoring", None, "first_run/tab/monitoring"),
    ("downloading", "library", "lora", "downloading/tab/library/lora"),
    ("problem", None, None, "problem/sidebar"),
])
def test_where_name(state, tab, sub, expected):
    assert cp.where_name(state, tab, sub) == expected


def test_summary_line_reports_writes_and_dialogs():
    got = cp.Collected(items=[{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}],
                       writes=["POST /api/ui/dirty", "POST /api/llm/vram-estimate", "POST /api/ui/dirty"], dialogs=[])
    line = cp.summary_line(got, "c.json")
    assert line.startswith("모은 글 1개 → c.json")
    assert "쓰기 요청 3건(POST /api/ui/dirty 2 · POST /api/llm/vram-estimate 1)" in line and line.endswith("브라우저 기본 창 0개")
    assert cp.write_kinds([]) == ""


# ── 명령줄 ───────────────────────────────────────────────────────────────────
def fake_collect(items, writes=(), dialogs=()):
    """collect 대역 — 받은 인자를 calls에 남기고 정한 결과를 돌려준다."""
    calls = []

    def collect(base_url, langs, states):
        calls.append((base_url, langs, states))
        return cp.Collected(items=list(items), writes=list(writes), dialogs=list(dialogs))
    return collect, calls


def test_main_exit_codes(tmp_path, monkeypatch, capsys):
    out = tmp_path / "c.json"
    fake, _ = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]), writes=["POST /api/ui/dirty"] * 2)
    monkeypatch.setattr(cp, "collect", fake)
    assert cp.main(["--out", str(out)]) == 0
    assert json.loads(out.read_text(encoding="utf-8")) == [{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}]
    first = capsys.readouterr().out.splitlines()[0]
    assert "쓰기 요청 2건" in first and "브라우저 기본 창 0개" in first
    fake, _ = fake_collect(cp.to_items("tab/llm", "ko", ["컨텍스트 13312"]))
    monkeypatch.setattr(cp, "collect", fake)
    assert cp.main(["--out", str(out)]) == 1
    assert cp.main(["--out", str(out), "--no-check"]) == 0


def test_main_returns_2_when_collect_fails(tmp_path, monkeypatch):
    def boom(base_url, langs, states):
        raise cp.CollectError("[ko] tab/llm: 0")
    monkeypatch.setattr(cp, "collect", boom)
    out = tmp_path / "c.json"
    assert cp.main(["--out", str(out)]) == 2
    assert not out.exists()


def test_main_returns_2_when_native_dialogs_appeared(tmp_path, monkeypatch, capsys):
    fake, _ = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]), writes=["POST /api/ui/dirty"],
                           dialogs=["confirm: 정말 지울까요?"])
    monkeypatch.setattr(cp, "collect", fake)
    out = tmp_path / "c.json"
    assert cp.main(["--out", str(out), "--no-check"]) == 2
    assert not out.exists()
    said = capsys.readouterr().out
    assert "기본 창 1개" in said and "confirm: 정말 지울까요?" in said and "쓰기 요청 1건" in said


def test_main_state_and_lang_options(tmp_path, monkeypatch):
    fake, calls = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]))
    monkeypatch.setattr(cp, "collect", fake)
    out = str(tmp_path / "c.json")
    assert cp.main(["--out", out, "--no-check"]) == 0
    # 기본은 확인용 서버(3986 — 쓰고 있는 관리 패널 3990이 아니다)·두 언어·다섯 상태
    assert cp.DEFAULT_BASE_URL == "http://127.0.0.1:3986"
    assert calls[-1] == (cp.DEFAULT_BASE_URL, ("ko", "en"), cp.STATE_NAMES)
    assert cp.main(["--out", out, "--no-check", "--state", "problem", "--state", "external", "--state", "problem",
                    "--lang", "en", "--base-url", "http://127.0.0.1:3991"]) == 0
    assert calls[-1] == ("http://127.0.0.1:3991", ("en",), ("problem", "external"))
    with pytest.raises(SystemExit):
        cp.main(["--out", out, "--state", "broken"])


def test_collect_rejects_unknown_state():
    with pytest.raises(ValueError):
        cp.collect("http://127.0.0.1:3990", ("ko",), ("normal", "broken"))     # playwright를 부르기 전에 막는다


# ── 브라우저 쪽 배선(playwright 대역 — 실제 브라우저 없이 순서·답·덧씌우기를 본다) ─────────────────────────────
class FakeResponse:
    """route.fetch() 대역 — body가 글이면 JSON이 아닌 응답."""
    def __init__(self, status, body):
        self.status, self.body = status, body

    def json(self):
        if isinstance(self.body, str):
            raise ValueError("not json")
        return self.body


class FakeRoute:
    """page.route 처리기가 받는 route 대역 — 마지막 처리(fulfill·continue·abort)를 done에 남긴다."""
    def __init__(self, method, url, response=None):
        self.request = SimpleNamespace(method=method, url=url)
        self.response, self.done = response, None

    def fetch(self):
        if self.response is None:
            raise RuntimeError("connection refused")
        return self.response

    def fulfill(self, **kw):
        self.done = ("fulfill", kw)

    def continue_(self):
        self.done = ("continue",)

    def abort(self):
        self.done = ("abort",)


def test_answer_route_guard_and_fakes():
    got = cp.Collected()
    write = FakeRoute("POST", "http://127.0.0.1:3986/api/ui/dirty")
    cp._answer(write, "normal", got)
    assert write.done[0] == "fulfill" and json.loads(write.done[1]["body"]) == {"ok": True} and write.done[1]["status"] == 200
    assert got.writes == ["POST /api/ui/dirty"]
    real = FakeRoute("GET", "http://127.0.0.1:3986/api/state")
    cp._answer(real, "normal", got)
    assert real.done == ("continue",)                                   # 평소는 진짜 서버 그대로
    faked = FakeRoute("GET", "http://127.0.0.1:3986/api/state", FakeResponse(200, {"status": {"running": True}, "gpu": {}}))
    cp._answer(faked, "problem", got)
    body = json.loads(faked.done[1]["body"])
    assert body["status"]["overall"] == "오류 발생" and body["gpu"] == {}
    for response in (FakeResponse(500, {"detail": "x"}), FakeResponse(200, "<html>")):
        route = FakeRoute("GET", "http://127.0.0.1:3986/api/state", response)
        cp._answer(route, "problem", got)
        assert route.done == ("fulfill", {"response": response})        # 실패·JSON 아닌 응답은 덧씌우지 않는다
    down = FakeRoute("GET", "http://127.0.0.1:3986/api/setup-check")
    cp._answer(down, "first_run", got)
    assert down.done == ("abort",)
    assert got.writes == ["POST /api/ui/dirty"]                          # GET은 쓰기로 세지 않는다


class FakeSocket:
    """route_web_socket 처리기가 받는 소켓 대역 — 보낸 글(sent)과 받는 처리기(handler)."""
    def __init__(self):
        self.sent, self.handler, self.server = [], None, None

    def connect_to_server(self):
        self.server = FakeSocket()
        return self.server

    def on_message(self, fn):
        self.handler = fn

    def send(self, message):
        self.sent.append(message)


def test_relay_rewrites_status_and_drops_page_messages():
    got = cp.Collected()
    ws = FakeSocket()
    cp._relay(ws, "first_run", got)
    ws.server.handler(json.dumps({"type": "status", "payload": {"running": True, "overall": "running(ready)"}}))
    log = json.dumps({"type": "log_added", "payload": {"message": "x"}})
    ws.server.handler(log)
    assert json.loads(ws.sent[0])["payload"]["running"] is False and ws.sent[1] == log
    assert got.frames == 2                                               # 서버 → 페이지 글을 센다(부팅 뒤 0이면 수집 실패)
    ws.handler("hello")                                                  # 페이지 → 서버 글은 넘기지 않는다
    assert ws.server.sent == [] and got.writes == ["WS /ws"] == [cp.WS_WRITE]


def test_relay_hands_page_messages_to_the_caller_when_asked():
    """동작 검사(check_panel_behavior.py)는 같은 중계를 쓰되 페이지 → 서버 글을 자기 기록으로 받는다 — 그래도 서버로는 넘기지 않는다."""
    got, seen = cp.Collected(), []
    ws = FakeSocket()
    cp._relay(ws, "normal", got, on_page=seen.append)
    frame = json.dumps({"type": "status", "payload": {"running": True}})
    ws.server.handler(frame)
    assert ws.sent == [frame] and got.frames == 1                       # 평소 상태는 덧씌우지 않는다
    ws.handler("from page")
    assert seen == ["from page"] and ws.server.sent == [] and got.writes == []


def test_on_dialog_counts_and_closes():
    got = cp.Collected()
    seen = []
    for kind in ("confirm", "beforeunload"):
        dialog = SimpleNamespace(type=kind, message="정말요?", accept=lambda k=kind: seen.append(("accept", k)),
                                 dismiss=lambda k=kind: seen.append(("dismiss", k)))
        cp._on_dialog(dialog, got)
    assert got.dialogs == ["confirm: 정말요?", "beforeunload: 정말요?"]
    assert seen == [("dismiss", "confirm"), ("accept", "beforeunload")]


class FakePage:
    """page 대역 — 보이는 사이드바 탭(tabs)을 정하고, 누른 것·펼친 접기·모은 구역·표시 확인을 calls에 차례로 남긴다. 열면(goto) 소켓 처리기에
    소켓을 하나 이어 서버가 접속 직후 보내는 상태 틀 하나를 흘린다(frames=False면 흘리지 않는다). marker_ok=False면 표시가 보이지 않는다."""
    def __init__(self, tabs, frames=True, marker_ok=True):
        self.tabs, self.calls = tabs, []
        self.frames, self.marker_ok, self.socket_handler = frames, marker_ok, None

    def on(self, event, fn):
        pass

    def route(self, pattern, fn):
        self.calls.append(("route", pattern))

    def route_web_socket(self, pattern, fn):
        self.calls.append(("ws", pattern))
        self.socket_handler = fn

    def goto(self, url, wait_until=None):
        self.calls.append(("goto", url))
        ws = FakeSocket()
        self.socket_handler(ws)
        if self.frames:
            ws.server.handler(json.dumps({"type": "status", "payload": {"running": True}}))

    def wait_for_function(self, js, arg=None, timeout=None):
        if js == cp.BOOTED_JS:
            return True
        assert js == cp.MARKER_JS and timeout == cp.MARKER_WAIT_MS
        self.calls.append(("marker", [tuple(c) for c in arg]))
        if not self.marker_ok:
            raise RuntimeError("Timeout 5000ms exceeded")     # playwright TimeoutError 대역
        return True

    def wait_for_timeout(self, ms):
        pass

    def click(self, selector):
        self.calls.append(("click", selector))

    def evaluate(self, js, arg=None):
        if js == cp.VISIBLE_TABS_JS:
            return list(self.tabs)
        if js == cp.OPEN_FOLDS_JS:
            self.calls.append(("folds", arg))
            return 0
        assert js == cp.VISIBLE_TEXTS_JS
        self.calls.append(("texts", arg))
        return [f"글 {arg}"]


class FakeBrowser:
    """browser 대역 — 문맥 하나(닫혔는지 본다)."""
    def __init__(self, page):
        self.page, self.closed = page, False

    def new_context(self, **kw):
        return self

    def new_page(self):
        return self.page

    def close(self):
        self.closed = True


def test_collect_spot_visits_tabs_sub_views_and_folds():
    page = FakePage(["monitoring", "library", "about"])
    browser = FakeBrowser(page)
    items = cp._collect_spot(browser, "http://127.0.0.1:3986", "normal", "ko", 0, cp.Collected())
    assert [i["where"] for i in items] == ["sidebar", "tab/monitoring", "tab/library", "tab/library/qwen", "tab/library/lora",
                                           "tab/about"]
    assert [c[1] for c in page.calls if c[0] == "click"] == [
        '#sidebar .nav-btn[data-tab="monitoring"]', '#sidebar .nav-btn[data-tab="library"]', "#lib-subtab-qwen",
        "#lib-subtab-lora", "#lib-subtab-essential", '#sidebar .nav-btn[data-tab="about"]']
    assert page.calls[:3] == [("route", "**/api/**"), ("ws", "**/ws"), ("goto", "http://127.0.0.1:3986/?view=simple&lang=ko")]
    texts = [i for i, c in enumerate(page.calls) if c[0] == "texts" and c[1] != "#sidebar"]
    assert all(page.calls[i - 1][0] == "folds" and page.calls[i - 1][1] == page.calls[i][1] for i in texts)  # 펼친 뒤 모은다
    assert browser.closed


def test_collect_spot_fake_state_visits_only_its_tabs():
    page = FakePage(["monitoring", "character", "llm", "about"])
    items = cp._collect_spot(FakeBrowser(page), "http://127.0.0.1:3986", "external", "en", 0, cp.Collected())
    assert [(i["where"], i["lang"]) for i in items] == [("external/tab/monitoring", "en"), ("external/tab/llm", "en")]
    browser = FakeBrowser(FakePage(["monitoring", "llm"]))                    # 다운로드 탭이 보이지 않는다
    with pytest.raises(cp.CollectError):
        cp._collect_spot(browser, "http://127.0.0.1:3986", "first_run", "ko", 0, cp.Collected())
    assert browser.closed


def test_collect_spot_checks_the_fake_state_marker_on_its_tab_before_gathering():
    """가짜 상태는 표시 탭을 연 뒤 모으기 전에 그 상태가 그려졌는지 본다 — 보이지 않으면 CollectError(덧씌우기가 빗나간 조용한 통과 방지, 8단계
    검토). 평소 상태에는 표시가 없다."""
    page = FakePage(["library", "monitoring"])
    got = cp.Collected()
    cp._collect_spot(FakeBrowser(page), "http://127.0.0.1:3986", "downloading", "ko", 0, got)
    marker = page.calls.index(("marker", [(f"#lib-bar-{cp.DOWNLOADING_KEY}", None)]))
    assert page.calls[marker - 1] == ("click", '#sidebar .nav-btn[data-tab="library"]')
    assert page.calls[marker + 1] == ("folds", "#tab-library")             # 표시를 본 뒤에 모은다
    assert sum(1 for c in page.calls if c[0] == "marker") == 1 and got.frames == 1
    plain = FakePage(["monitoring"])
    cp._collect_spot(FakeBrowser(plain), "http://127.0.0.1:3986", "normal", "ko", 0, cp.Collected())
    assert not [c for c in plain.calls if c[0] == "marker"]
    for state in ("first_run", "problem", "external", "downloading"):
        browser = FakeBrowser(FakePage(["monitoring", "llm", "library", "character"], marker_ok=False))
        with pytest.raises(cp.CollectError, match=f"{state}: 가짜 상태가 화면에 그려지지 않았습니다"):
            cp._collect_spot(browser, "http://127.0.0.1:3986", state, "en", 0, cp.Collected())
        assert browser.closed, state


def test_collect_spot_requires_a_socket_frame_after_boot():
    """부팅 뒤 서버 → 페이지 소켓 글이 하나도 오지 않으면 CollectError — 상태 틀 덧씌우기가 소켓을 거치고, 끊긴 화면을 모으지 않게(8단계 검토)."""
    browser = FakeBrowser(FakePage(["monitoring"], frames=False))
    with pytest.raises(cp.CollectError, match="소켓 글이 0개"):
        cp._collect_spot(browser, "http://127.0.0.1:3986", "problem", "ko", 0, cp.Collected())
    assert browser.closed
    got = cp.Collected(frames=7)                                             # 앞 자리의 글은 세지 않는다 — 이 자리에서 새로 와야 한다
    with pytest.raises(cp.CollectError):
        cp._collect_spot(FakeBrowser(FakePage(["monitoring"], frames=False)), "http://127.0.0.1:3986", "normal", "ko", 0, got)


# ── 가짜 상태 표시(8단계 검토) ────────────────────────────────────────────────
def test_every_fake_state_has_a_marker_on_one_of_its_tabs():
    assert cp.STATES["normal"]["marker"] is None
    for name in cp.STATE_NAMES[1:]:
        marker = cp.STATES[name]["marker"]
        assert marker and marker[0] in cp.STATES[name]["tabs"], name
        assert marker[1] and all(sel.startswith("#") and (absent is None or isinstance(absent, str)) for sel, absent in marker[1]), name
    assert cp.STATES["first_run"]["marker"][1] == (("#mon-setup", None), ("#mon-step-files", "done"))


def test_marker_selectors_are_the_web_code_ids():
    """표시 선택자는 웹 코드의 id다 — 바뀌면 표시가 늘 안 보여 수집이 늘 실패한다(그래서 여기서 먼저 잡는다)."""
    web = "OpenMascotAI_Server/Ui/web/js/"
    problem = read(web + "tabs/monitoring/problem_card.js")
    assert 'id="mon-problem"' in problem and "card.hidden = !d || d.seq === dismissedSeq;" in problem
    setup = read(web + "tabs/monitoring/setup_card.js")
    assert 'id="mon-setup"' in setup and 'id="mon-step-${s.id}"' in setup and '{ id: "files",' in setup
    assert 'row.classList.toggle("done", step.done);' in setup and "files: { done: !missing.length," in setup
    resources = read(web + "tabs/monitoring/resources.js")
    assert 'id="mon-api-cost-row"' in resources and "if (row) row.hidden = !nowApi;" in resources
    rows = read(web + "tabs/library/rows.js")
    assert 'id="lib-bar-${key}"' in rows and "bar.hidden = !running;" in rows
    assert cp.DOWNLOADING_ROW["running"] is True and cp.PROBLEM_STATUS["diagnosis"] and cp.API_STATUS["provider_mode"] == "api"


def test_marker_script_contract():
    js = cp.MARKER_JS
    for needle in ("conditions.every(", "document.querySelector(selector)", "checkVisibility", "classList.contains(absent)"):
        assert needle in js, needle


def test_marker_script_on_fixture_page():
    """보이는 요소만 표시로 친다 — 숨김·없는 요소·없어야 할 클래스가 붙은 요소는 아니다."""
    pw = pytest.importorskip("playwright.sync_api")
    html = """<div id="shown">a</div><div id="hidden" hidden>b</div><div id="done" class="done">c</div>
<div style="display:none"><div id="inside">d</div></div>"""
    cases = [([["#shown", None]], True), ([["#hidden", None]], False), ([["#missing", None]], False),
             ([["#inside", None]], False), ([["#done", None]], True), ([["#done", "done"]], False),
             ([["#shown", "done"], ["#done", None]], True), ([["#shown", None], ["#hidden", None]], False)]
    with pw.sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page()
            page.set_content(html)
            got = [page.evaluate(cp.MARKER_JS, conditions) for conditions, _ in cases]
        finally:
            browser.close()
    assert got == [want for _, want in cases]


@pytest.mark.parametrize("url, warns", [("http://127.0.0.1:3990", True), ("http://127.0.0.1:4009/", True),
                                        ("http://127.0.0.1:3986", False), ("http://127.0.0.1:3980", False),
                                        ("http://127.0.0.1:4010", False), ("http://127.0.0.1", False), ("not a url", False)])
def test_live_port_warning(url, warns):
    line = cp.live_port_warning(url)
    assert bool(line) is warns
    if warns:
        assert line.startswith("경고:") and "3986" in line


def test_main_warns_when_pointed_at_the_live_panel(tmp_path, monkeypatch, capsys):
    fake, calls = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]))
    monkeypatch.setattr(cp, "collect", fake)
    assert cp.main(["--out", str(tmp_path / "c.json"), "--no-check", "--base-url", "http://127.0.0.1:3990"]) == 0
    first = capsys.readouterr().out.splitlines()[0]
    assert first.startswith("경고: 3990번은") and calls[-1][0] == "http://127.0.0.1:3990"
    assert cp.main(["--out", str(tmp_path / "c.json"), "--no-check"]) == 0
    assert "경고" not in capsys.readouterr().out


# ── 실제 크로미움(playwright가 있을 때만 — uv run --with playwright --with pytest, conda 환경에서는 건너뛴다) ─────────
def test_visible_text_script_on_fixture_page():
    """접힌 details 안·숨김·글 상자·사용자 데이터·자세히·숨은 선택지는 빼고, 안내 글·보이는 select의 선택지는 모두 넣고, 공백은 접는다."""
    pw = pytest.importorskip("playwright.sync_api")
    html = """<div id="root">
  <p>보임</p>
  <details><summary>접힘 제목</summary><p>접힌 내용</p></details>
  <details open><summary>펼침 제목</summary><p>펼친 내용</p></details>
  <div style="visibility:hidden">숨김</div>
  <div hidden>hidden 속성</div>
  <div style="display:none">display none</div>
  <select><option>고르지 않음</option><option selected>고른 것</option><option hidden>숨은 선택지</option></select>
  <select data-user-text><option selected>사용자 선택</option></select>
  <select style="display:none"><option>숨은 상자 선택지</option></select>
  <input placeholder="안내 글">
  <textarea>글 상자 내용</textarea>
  <div data-user-text><span>사용자 글</span></div>
  <div data-detail><span>자세히 글</span><select><option>자세히 선택지</option></select></div>
  <p>여러   칸
     공백</p>
</div>"""
    with pw.sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page()
            page.set_content(html)
            got = page.evaluate(cp.VISIBLE_TEXTS_JS, "#root")
        finally:
            browser.close()
    assert got == ["보임", "접힘 제목", "펼침 제목", "펼친 내용", "여러 칸 공백", "안내 글", "고르지 않음", "고른 것"]


def test_open_folds_script_on_fixture_page():
    """보이는 기본 접기는 안쪽 접기까지 펼치고, '▸ 자세히'·사용자 데이터 안·숨은 접기는 그대로 둔다 — 펼친 뒤에는 안의 글도 모인다."""
    pw = pytest.importorskip("playwright.sync_api")
    html = """<div id="root">
  <details class="fold" id="a"><summary>바깥 접기</summary><p>바깥 내용</p>
    <details class="fold" id="b"><summary>안쪽 접기</summary><p>안쪽 내용</p></details></details>
  <details class="more" id="c" data-detail><summary>자세히</summary><p>자세히 내용</p></details>
  <div data-user-text><details id="d"><summary>사용자 접기</summary><p>사용자 내용</p></details></div>
  <div hidden><details id="e"><summary>숨은 접기</summary><p>숨은 내용</p></details></div>
</div>"""
    with pw.sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page()
            page.set_content(html)
            opened = page.evaluate(cp.OPEN_FOLDS_JS, "#root")
            state = page.evaluate("() => ['a', 'b', 'c', 'd', 'e'].map((id) => document.getElementById(id).open)")
            got = page.evaluate(cp.VISIBLE_TEXTS_JS, "#root")
        finally:
            browser.close()
    assert opened == 2
    assert state == [True, True, False, False, False]
    assert got == ["바깥 접기", "바깥 내용", "안쪽 접기", "안쪽 내용"]
