# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_panel_behavior.py
# 관리 패널 동작 검사의 순수 함수 테스트 — 검사 표, 요청 답하기(GET이 아닌 /api/는 가짜·GET은 그대로·/api 밖은 그대로), 종료 코드,
# --check 고르기, main(가짜 실행기로 JSON 쓰기·쓰고 있는 패널 자리 경고), 주소, 요청·소켓·기본 창 처리(가짜 route·socket·dialog — 소켓은 수집기의
# 중계), 부팅 뒤 소켓 글 기다리기·조건 기다리기, 검사 함수의 계약(저장 요청 전부를 센다·확인 앞은 조건 기다리기·누르고 있는 키), 검사가 기대는 웹
# 코드의 id·함수·화면 글(웹 파일을 저장소에서 직접 읽는다), playwright 지연 import, 끼워 넣는 JS의 괄호 짝.
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
# EN: Pure tests for the control-panel behaviour checks (check table, request answering, exit codes, --check selection, main with a
#     fake runner and the live-port warning, page URL, route/socket/dialog handling with stub objects, the frame and condition
#     waits, the check contracts — every write counted, condition waits before assertions, held-key rounds —, the web
#     ids/functions/strings the checks rely on, the lazy playwright import and bracket balance of the injected JS). No playwright needed.
# ──────────────────────────────────────────────────────────────────────────────
import ast
import inspect
import json
import re
from pathlib import Path

import pytest

import check_panel_behavior as cpb

REPO = Path(__file__).resolve().parents[2]
WEB = REPO / "OpenMascotAI_Server" / "Ui" / "web"
BASE = "http://127.0.0.1:3986"
SEVEN = ["dialog_double_click", "dialog_esc_over_modal", "dialog_opening_enter", "dialog_reverse_stacking",
         "filepicker_double_click_and_held_enter", "apply_blocked_when_nothing_changed", "leave_tab_asks_for_unsaved_input"]


def web(rel: str) -> str:
    return (WEB / rel).read_text(encoding="utf-8")


# ── 검사 표 ──────────────────────────────────────────────────────────────────
def test_check_table_has_the_seven_checks_in_order():
    assert list(cpb.CHECKS) == SEVEN
    for name, fn in cpb.CHECKS.items():
        assert callable(fn), name
        assert fn.__doc__ and fn.__doc__.strip(), f"{name}: 설명(docstring) 없음"


# ── 요청 답하기(decide) ───────────────────────────────────────────────────────
@pytest.mark.parametrize("method", ["POST", "PUT", "DELETE", "PATCH", "post"])
def test_non_get_api_requests_are_answered_in_the_browser(method):
    action, key, status, body = cpb.decide(method, f"{BASE}/api/ui/dirty?x=1")
    assert (action, key, status, body) == ("answer", f"{method.upper()} /api/ui/dirty", 200, {"ok": True})
    body["ok"] = False                      # 돌려준 몸체를 고쳐도 기본 답은 그대로
    assert cpb.DEFAULT_ANSWER == {"ok": True}


def test_check_fakes_answer_their_paths():
    fakes = {"PUT /api/config": {"ok": True, "restarted": False},
             "POST /api/server/restart": (503, {"detail": "busy"}),
             "GET /api/setup-check": lambda q: {"seen": q}}
    assert cpb.decide("PUT", f"{BASE}/api/config?defer_restart=1", fakes) == \
        ("answer", "PUT /api/config", 200, {"ok": True, "restarted": False})
    assert cpb.decide("POST", f"{BASE}/api/server/restart", fakes) == ("answer", "POST /api/server/restart", 503, {"detail": "busy"})
    assert cpb.decide("GET", f"{BASE}/api/setup-check?a=1&b=", fakes) == \
        ("answer", "GET /api/setup-check", 200, {"seen": {"a": "1", "b": ""}})


def test_gets_pass_through_unless_faked():
    assert cpb.decide("GET", f"{BASE}/api/state") == ("pass", "GET /api/state", None, None)
    assert cpb.decide("GET", f"{BASE}/api/config")[0] == "pass"
    assert cpb.decide("GET", f"{BASE}/api/config", {"GET /api/config": {"config": {}}})[0] == "answer"


def test_the_file_browser_listing_is_always_fake():
    # 사용자 디스크를 나열하지 않는다 — 검사가 가짜 답을 주지 않아도 GET /api/browse는 서버로 가지 않는다
    for url in (f"{BASE}/api/browse", f"{BASE}/api/browse?dir=C%3A%5C", f"{BASE}/api/browse?dir=D%3A%5CMusic&exts=.wav"):
        assert cpb.decide("GET", url)[0] == "answer", url
    assert cpb.decide("GET", f"{BASE}/api/browse?dir=D%3A%5CMusic")[2] == 404


@pytest.mark.parametrize("method, path", [("GET", "/"), ("GET", "/?view=simple&lang=ko"), ("GET", "/js/main.js"),
                                          ("GET", "/i18n/en.json"), ("POST", "/ws"), ("POST", "/apix/save")])
def test_requests_outside_api_pass_through(method, path):
    assert cpb.decide(method, BASE + path)[0] == "pass"


def test_fake_browse_tree():
    sep = chr(92)
    assert cpb.FAKE_HOME == "C:" + sep + "Fake"
    assert cpb.FAKE_FOLDER == cpb.FAKE_HOME + sep + "alpha"
    assert cpb.FAKE_FILE == cpb.FAKE_HOME + sep + "voice.wav"
    top = cpb.fake_browse({})
    assert top["home"] == cpb.FAKE_HOME and top["roots"] == ["C:" + sep] and top["sep"] == sep
    home = cpb.fake_browse({"dir": cpb.FAKE_HOME, "exts": ".wav"})
    assert [d["name"] for d in home["dirs"]] == ["alpha"]
    assert [f["name"] for f in home["files"]][0] == "voice.wav"
    assert home["path"] + sep + home["dirs"][0]["name"] == cpb.FAKE_FOLDER
    assert [f["name"] for f in cpb.fake_browse({"dir": cpb.FAKE_FOLDER})["files"]] == ["inner.wav"]
    status, body = cpb.fake_browse({"dir": "D:" + sep})
    assert status == 404 and body["detail"]


# ── 종료 코드·검사 고르기 ──────────────────────────────────────────────────────
def result(checks, failures=()):
    out = cpb.new_result()
    out["checks"] = dict(checks)
    out["failures"] = list(failures)
    return out


def test_exit_codes():
    assert cpb.exit_code(result({"a": "ok", "b": "ok"})) == 0
    assert cpb.exit_code(result({"a": "ok"}, ["a: 저장하지 않는다 — 'PUT'"])) == 1
    assert cpb.exit_code(result({"a": "ok", "b": "error: TimeoutError: …"})) == 2
    assert cpb.exit_code(result({"b": "error: TimeoutError: …"}, ["a: x"])) == 2     # 못 한 검사가 있으면 통과·실패를 말할 수 없다
    assert cpb.exit_code(result({})) == 2                                              # 돈 검사가 없다


def test_select_checks():
    assert cpb.select_checks(None) == SEVEN
    assert cpb.select_checks([]) == SEVEN
    assert cpb.select_checks(["leave_tab_asks_for_unsaved_input", "dialog_double_click", "dialog_double_click"]) == \
        ["dialog_double_click", "leave_tab_asks_for_unsaved_input"]                    # 표 순서, 겹치면 한 번
    with pytest.raises(ValueError, match="no_such_check"):
        cpb.select_checks(["dialog_double_click", "no_such_check"])


# ── main ─────────────────────────────────────────────────────────────────────
def test_main_rejects_unknown_check_names_with_2(tmp_path, monkeypatch):
    def runner(base_url, names):
        raise AssertionError("모르는 이름이면 돌리지 않는다")
    monkeypatch.setattr(cpb, "run_checks", runner)
    out = tmp_path / "r.json"
    assert cpb.main(["--out", str(out), "--check", "dialog_double_click", "--check", "nope"]) == 2
    assert not out.exists()


@pytest.mark.parametrize("statuses, failures, code", [({"apply_blocked_when_nothing_changed": "ok"}, [], 0),
                                                      ({"apply_blocked_when_nothing_changed": "ok"}, ["x: 실패"], 1),
                                                      ({"apply_blocked_when_nothing_changed": "error: TimeoutError: t"}, [], 2)])
def test_main_writes_the_result_json_and_returns_the_code(tmp_path, monkeypatch, statuses, failures, code):
    calls = []

    def runner(base_url, names):
        calls.append((base_url, list(names)))
        out = result(statuses, failures)
        out["answered"] = ["apply_blocked_when_nothing_changed: POST /api/ui/dirty"]
        return out
    monkeypatch.setattr(cpb, "run_checks", runner)
    out = tmp_path / "audit" / "after-8-behavior.json"
    argv = ["--base-url", "http://127.0.0.1:3999", "--out", str(out), "--check", "apply_blocked_when_nothing_changed"]
    assert cpb.main(argv) == code
    assert calls == [("http://127.0.0.1:3999", ["apply_blocked_when_nothing_changed"])]
    data = json.loads(out.read_text(encoding="utf-8"))
    assert set(data) == {"checks", "passes", "failures", "answered", "native", "page_errors"}
    assert data["checks"] == statuses and data["failures"] == failures


def test_main_runs_every_check_by_default(tmp_path, monkeypatch):
    calls = []
    monkeypatch.setattr(cpb, "run_checks", lambda base_url, names: calls.append((base_url, list(names))) or result({n: "ok" for n in names}))
    assert cpb.main(["--out", str(tmp_path / "r.json")]) == 0
    assert calls == [(cpb.DEFAULT_BASE_URL, SEVEN)]


def test_main_returns_2_without_writing_when_the_browser_cannot_start(tmp_path, monkeypatch):
    def runner(base_url, names):
        raise RuntimeError("Executable doesn't exist" + chr(10) + "둘째 줄")
    monkeypatch.setattr(cpb, "run_checks", runner)
    out = tmp_path / "r.json"
    assert cpb.main(["--out", str(out)]) == 2
    assert not out.exists()


def test_page_url_is_the_simple_view_with_a_language():
    assert cpb.page_url("http://127.0.0.1:3986/", "ko") == "http://127.0.0.1:3986/?view=simple&lang=ko"
    assert cpb.page_url("http://127.0.0.1:3986", "en") == "http://127.0.0.1:3986/?view=simple&lang=en"
    assert cpb.page_url(BASE) == BASE + "/?view=simple&lang=ko"
    with pytest.raises(ValueError):
        cpb.page_url(BASE, "jp")


# ── 요청·기본 창 처리(Session — 가짜 route·dialog) ─────────────────────────────
class StubRequest:
    def __init__(self, method, url):
        self.method, self.url = method, url


class StubRoute:
    def __init__(self, method, url):
        self.request = StubRequest(method, url)
        self.calls = []

    def continue_(self):
        self.calls.append(("continue",))

    def fulfill(self, status, content_type, body):
        self.calls.append(("fulfill", status, content_type, json.loads(body)))

    def abort(self):
        self.calls.append(("abort",))


class StubDialog:
    def __init__(self, kind, message=""):
        self.type, self.message, self.calls = kind, message, []

    def accept(self):
        self.calls.append("accept")

    def dismiss(self):
        self.calls.append("dismiss")


def test_session_answers_writes_and_lets_gets_through():
    s = cpb.Session(BASE + "/")
    s.check = "apply_blocked_when_nothing_changed"
    s.fakes = {"PUT /api/config": (500, {"detail": "boom"})}
    routes = [StubRoute("PUT", f"{BASE}/api/config?defer_restart=1"), StubRoute("POST", f"{BASE}/api/ui/dirty"),
              StubRoute("GET", f"{BASE}/api/state"), StubRoute("GET", f"{BASE}/api/browse?dir=D%3A%5C")]
    for route in routes:
        s.handle_route(route)
    assert routes[0].calls == [("fulfill", 500, "application/json", {"detail": "boom"})]
    assert routes[1].calls == [("fulfill", 200, "application/json", {"ok": True})]
    assert routes[2].calls == [("continue",)]
    assert routes[3].calls[0][:2] == ("fulfill", 404)
    assert s.answered == ["PUT /api/config", "POST /api/ui/dirty"]
    assert s.result["answered"] == ["apply_blocked_when_nothing_changed: PUT /api/config",
                                    "apply_blocked_when_nothing_changed: POST /api/ui/dirty"]
    assert s.writes_since(0) == ["PUT /api/config"] and s.since(1) == ["POST /api/ui/dirty"]
    assert [(m, p) for m, p, _ in s.seen] == [("PUT", "/api/config"), ("POST", "/api/ui/dirty"), ("GET", "/api/state"),
                                              ("GET", "/api/browse")]
    assert s.seen[3][2] == {"dir": "D:" + chr(92)}


class StubSocket:
    """route_web_socket 처리기가 받는 소켓 대역 — 보낸 글(sent)과 받는 처리기(handler), 이은 서버 쪽(server)."""
    def __init__(self):
        self.sent, self.handler, self.server = [], None, None

    def connect_to_server(self):
        self.server = StubSocket()
        return self.server

    def on_message(self, fn):
        self.handler = fn

    def send(self, message):
        self.sent.append(message)


def test_session_socket_goes_through_the_collector_relay():
    """소켓은 수집기와 같은 중계 — 서버 → 페이지 글은 그대로 넘기며 세고(relay.frames), 페이지 → 서버 글은 넘기지 않고 쓰기로 남긴다(answered —
    저장 요청이 없어야 하는 확인이 함께 센다). '서버에 닿지 않는다'가 서버가 받은 글을 읽지 않는 데 기대지 않게(8단계 검토)."""
    s = cpb.Session(BASE)
    s.check = "apply_blocked_when_nothing_changed"
    ws = StubSocket()
    s.handle_socket(ws)
    frame = json.dumps({"type": "status", "payload": {"running": True, "overall": "running(ready)"}})
    ws.server.handler(frame)
    assert ws.sent == [frame] and s.relay.frames == 1                    # 평소 상태 — 덧씌우지 않는다
    mark = len(s.answered)
    ws.handler(json.dumps({"type": "anything"}))
    assert ws.server.sent == []                                           # 서버로 넘기지 않는다
    assert s.answered == ["WS /ws"] and s.result["answered"] == ["apply_blocked_when_nothing_changed: WS /ws"]
    assert s.writes_since(mark) == ["WS /ws"], "페이지 → 서버 소켓 글은 저장 요청으로 센다"


class StubPage:
    """wait_frames·wait_js 대역 — wait_for_timeout마다 tick()을 부르고, wait_for_function은 ok면 통과·아니면 시간 초과처럼 던진다."""
    def __init__(self, tick=lambda: None, ok=True):
        self.tick, self.ok, self.waited, self.asked = tick, ok, 0, []

    def wait_for_timeout(self, ms):
        self.waited += ms
        self.tick()

    def wait_for_function(self, js, arg=None, timeout=None):
        self.asked.append((js, arg, timeout))
        if not self.ok:
            raise RuntimeError("Timeout exceeded")


def test_wait_frames_needs_a_socket_frame_after_boot():
    """부팅 뒤 서버 → 페이지 소켓 글이 FRAME_TIMEOUT_MS 안에 하나도 없으면 RuntimeError — 그 검사는 못 한 것(2)이다(연결이 끊긴 화면)."""
    s = cpb.Session(BASE)
    s.page = StubPage()
    with pytest.raises(RuntimeError, match="소켓 글이 오지 않았습니다"):
        cpb.wait_frames(s, 0)
    assert s.page.waited >= cpb.FRAME_TIMEOUT_MS
    s = cpb.Session(BASE)
    s.relay.frames = 5

    def arrive():
        s.relay.frames += 1
    s.page = StubPage(tick=arrive)
    cpb.wait_frames(s, 5)                                                 # 앞 부팅의 글은 세지 않는다 — 새 글 하나가 오면 끝
    assert s.relay.frames == 6 and s.page.waited == 50


def test_wait_js_reports_whether_the_condition_came():
    s = cpb.Session(BASE)
    s.page = StubPage(ok=True)
    assert cpb.wait_js(s, cpb.NO_DIALOG_JS) is True and s.page.asked == [(cpb.NO_DIALOG_JS, None, cpb.WAIT_MS)]
    s.page = StubPage(ok=False)
    assert cpb.wait_js(s, cpb.ANSWERS_AT_LEAST_JS, 2, timeout=10) is False and s.page.asked == [(cpb.ANSWERS_AT_LEAST_JS, 2, 10)]


def test_session_aborts_when_a_fake_answer_breaks():
    s = cpb.Session(BASE)
    s.check = "dialog_double_click"
    s.fakes = {"POST /api/broken": lambda q: 1 / 0}
    route = StubRoute("POST", f"{BASE}/api/broken")
    s.handle_route(route)
    assert route.calls == [("abort",)]                   # 서버로 보내지 않는다
    assert len(s.result["failures"]) == 1 and s.answered == []


def test_session_native_dialogs():
    s = cpb.Session(BASE)
    s.check = "leave_tab_asks_for_unsaved_input"
    leave, alert = StubDialog("beforeunload"), StubDialog("alert", "저장했습니다")
    s.on_dialog(leave)
    s.on_dialog(alert)
    assert leave.calls == ["accept"] and alert.calls == ["dismiss"]
    assert s.result["native"] == ["leave_tab_asks_for_unsaved_input: beforeunload: ",
                                  "leave_tab_asks_for_unsaved_input: alert: 저장했습니다"]
    assert len(s.result["failures"]) == 1 and "alert" in s.result["failures"][0]


def test_session_run_marks_ok_and_errors(monkeypatch):
    def fine(sess):
        sess.expect("맞다", True)
        sess.expect("틀렸다", False, {"got": 1})

    def broken(sess):
        raise RuntimeError("화면에 없습니다" + chr(10) + "둘째 줄")
    monkeypatch.setitem(cpb.CHECKS, "pb_fine", fine)
    monkeypatch.setitem(cpb.CHECKS, "pb_broken", broken)
    s = cpb.Session(BASE)
    s.run("pb_fine")
    s.run("pb_broken")
    assert s.result["checks"] == {"pb_fine": "ok", "pb_broken": "error: RuntimeError: 화면에 없습니다"}
    assert s.result["passes"] == ["pb_fine: 맞다"]
    assert s.result["failures"] == ["pb_fine: 틀렸다 — {'got': 1}"]
    assert s.check == "" and s.fakes == {}
    assert cpb.exit_code(s.result) == 2


# ── 검사가 기대는 웹 코드(id·함수·화면 글) ─────────────────────────────────────
@pytest.mark.parametrize("rel, needles", [
    ("index.html", [f'id="{cpb.APPLY_ID}"', 'id="dialog-root"', 'id="modal-root"', 'id="content"', 'id="sidebar"', 'class="tab',
                    'data-tab="monitoring"', 'data-tab="character"', 'data-tab="sql"', 'class="nav-btn']),
    ("js/dialog.js", ["export function confirmDialog", 'id="dialog-title"', 'id="dialog-body"', 'class="dialog-cancel"',
                      'class="dialog-confirm"', '"dialog-sr"', "spec.followUp", "e.detail > 1", "e.repeat"]),
    ("js/modal.js", ["export function openModal", 'class="modal"', 'e.key === "Escape"', "dialogIsOpen()",
                     'if (e.repeat && (e.key === "Enter" || e.key === "Escape")) {']),
    ("js/filepicker.js", ["export function pickFile", 'id="fp-path"', 'id="fp-list"', '"fp-dir"', '"fp-file"', "/api/browse",
                          'addEventListener("dblclick"', "e.repeat", 'class="modal"', "if (!e.repeat) done(null);"]),
    ("js/ws.js", ["new WebSocket(`ws://${location.host}/ws`)"]),
    ("js/panel_window.js", ["export function focusBack", "export function freshPress"]),
    ("js/tabs/character/profiles.js", [f'id="{cpb.PROFILE_NAME_ID}"', 'unsaved.register("character"']),
    ("js/unsaved.js", ["export function register", "export function names"]),
    ("js/main.js", ['classList.toggle("unsaved"', "setBlocked(btn, !busy && !isDirty)", '"/api/config"', '"/api/ui/dirty"',
                    "async function leaveTabTo"]),
    ("js/busy.js", ['setAttribute("aria-disabled", "true")']),
])
def test_web_code_has_what_the_checks_use(rel, needles):
    text = web(rel)
    missing = [n for n in needles if n not in text]
    assert missing == [], f"{rel}: {missing}"


def test_injected_scripts_import_existing_panel_modules():
    js = "".join(getattr(cpb, name) for name in dir(cpb) if name.endswith("_JS"))
    paths = sorted(set(re.findall(r"import\('(/js/[a-z_/]+\.js)'\)", js)))
    assert paths == ["/js/dialog.js", "/js/filepicker.js", "/js/modal.js"]
    for path in paths:
        assert (WEB / path.lstrip("/")).is_file(), path


def test_korean_texts_are_the_panel_strings():
    main_js, profiles_js = web("js/main.js"), web("js/tabs/character/profiles.js")
    ko = cpb.TEXTS["ko"]
    for text in (ko["leave_title"], ko["leave_stay"], ko["leave_go"], *ko["apply_clean"]):
        assert f't("{text}")' in main_js, text
    assert 't("저장하지 않은 것: {0}", inputs)' in main_js
    assert 't("캐릭터 탭에 적던 프로필 이름")' in profiles_js
    assert ko["leave_item"] == "저장하지 않은 것: {0}".format("캐릭터 탭에 적던 프로필 이름")


def test_english_texts_are_the_en_json_translations():
    entries = json.loads(web("i18n/en.json"))["entries"]
    en = {e["ko"]: e["en"] for e in entries if not e.get("ctx")}
    ko, eng = cpb.TEXTS["ko"], cpb.TEXTS["en"]
    for key in ("leave_title", "leave_stay", "leave_go"):
        assert en[ko[key]] == eng[key], key
    assert tuple(en[text] for text in ko["apply_clean"]) == eng["apply_clean"]
    assert en["저장하지 않은 것: {0}"].replace("{0}", en["캐릭터 탭에 적던 프로필 이름"]) == eng["leave_item"]
    assert set(cpb.TEXTS) == set(cpb.LANGS)


# ── 검사 함수의 계약(8단계 검토 — 거짓 통과·정해진 기다림) ──────────────────────────────────────
def check_source(name: str) -> str:
    return inspect.getsource(cpb.CHECKS[name])


def test_apply_check_counts_every_write_not_just_the_config_save():
    """[설정 적용] 검사는 저장(PUT /api/config)만이 아니라 저장·동작 요청 전부를 본다(writes_since — 관리 서버에 알리기·메모리 예상만 뺀다) —
    바뀐 것이 없을 때 다시 시작을 부르는 회귀도 잡는다."""
    src = check_source("apply_blocked_when_nothing_changed")
    assert src.count("s.writes_since(mark) == []") == 2
    assert '"PUT /api/config" not in' not in src
    assert cpb.READ_LIKE == ("POST /api/ui/dirty", "POST /api/llm/vram-estimate")


def test_runner_relays_the_socket_and_boot_waits_for_a_frame():
    runner = inspect.getsource(cpb.run_checks)
    assert 's.page.route_web_socket("**/ws", s.handle_socket)' in runner and 's.page.route("**/api/**", s.handle_route)' in runner
    boot = inspect.getsource(cpb.boot)
    assert boot.index("frames = s.relay.frames") < boot.index("s.page.goto(") < boot.index("wait_frames(s, frames)")
    assert "collect_panel._relay(ws, \"normal\", self.relay, on_page=" in inspect.getsource(cpb.Session.handle_socket)


def test_checks_wait_for_conditions_before_asserting():
    """확인 앞의 기다림은 조건 기다리기다(wait_js·wait_title·wait_any_dialog·wait_for_selector) — 정해진 시간만 기다리는 곳은 일어나지 않아야
    하는 것을 보는 틈(QUIET_MS), 누르고 있는 키의 반복 간격(80), 창이 뜬 조건 바로 뒤 나타나는 효과의 틈(DIALOG_SETTLE_MS), 묻지 않고 떠난 뒤의
    되돌리기(300)뿐이다(8단계 검토 — 예전 400·350·250·600ms는 느린 컴퓨터에서 이르게 보고, 빠른 컴퓨터에서 헛되이 기다렸다)."""
    allowed = {"QUIET_MS", "80", "DIALOG_SETTLE_MS", "300"}
    for name in cpb.CHECKS:
        src = check_source(name)
        waits = re.findall(r"wait_for_timeout\(([^)]*)\)", src)
        assert set(waits) <= allowed, (name, waits)
        assert "wait_js(" in src or "wait_title(" in src, name
        for m in re.finditer(r"wait_for_timeout\(DIALOG_SETTLE_MS\)", src):
            before = src[:src.rfind("\n", 0, m.start())].splitlines()[-1]       # 그 줄 바로 앞 줄
            assert "wait_for_selector(" in before, (name, "나타나는 효과의 틈은 창이 뜬 조건 바로 뒤에만", before)
    assert "wait_for_timeout(300)" in check_source("leave_tab_asks_for_unsaved_input")


@pytest.mark.parametrize("name, needles", [
    ("dialog_double_click", ['s.page.keyboard.down("Enter")', "for _ in range(REPEATS):", "누르고 있는 Enter"]),
    ("dialog_reverse_stacking", ['s.page.keyboard.down("Enter")', "for _ in range(REPEATS):", "MODAL_OPEN_JS"]),
    ("dialog_esc_over_modal", ['s.page.keyboard.down("Escape")', "for _ in range(REPEATS):", "MODAL_THEN_DIALOG_JS",
                               "PICKER_THEN_DIALOG_JS"]),
    ("filepicker_double_click_and_held_enter", ['s.page.keyboard.down("Enter")', "for _ in range(REPEATS):"]),
])
def test_held_key_rounds(name, needles):
    """누르고 있는 키(반복 — keyboard.down을 거듭하면 repeat: true): 두 번 묻는 창·창을 연 버튼(Enter — 반복이 창 버튼을 누르지 않는다),
    미리보기·파일 고르기 창 위의 확인 창(Esc — 반복이 아래 창을 닫지 않는다), 파일 줄(Enter)."""
    src = check_source(name)
    missing = [n for n in needles if n not in src]
    assert missing == [], (name, missing)
    assert cpb.REPEATS >= 2


def test_main_warns_when_pointed_at_the_live_panel(tmp_path, monkeypatch, capsys):
    monkeypatch.setattr(cpb, "run_checks", lambda base_url, names: result({n: "ok" for n in names}))
    assert cpb.main(["--out", str(tmp_path / "r.json"), "--base-url", "http://127.0.0.1:3990"]) == 0
    assert capsys.readouterr().out.splitlines()[0].startswith("경고: 3990번은")
    assert cpb.main(["--out", str(tmp_path / "r.json")]) == 0
    assert "경고" not in capsys.readouterr().out


# ── 소스 계약 ────────────────────────────────────────────────────────────────
def test_playwright_is_imported_only_inside_the_runner():
    tree = ast.parse(Path(cpb.__file__).read_text(encoding="utf-8"))
    top = [n for n in tree.body if isinstance(n, (ast.Import, ast.ImportFrom))]
    names = [a.name for n in top for a in n.names] + [n.module or "" for n in top if isinstance(n, ast.ImportFrom)]
    assert not any("playwright" in name for name in names)
    runner = next(n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name == "run_checks")
    assert any(isinstance(n, ast.ImportFrom) and n.module == "playwright.sync_api" for n in ast.walk(runner))


def test_sources_have_no_control_characters():
    # Write 도구가 이스케이프를 풀어 제어 문자를 심은 사고를 막는다(경로의 역슬래시·JS 글)
    for path in (Path(cpb.__file__), Path(__file__)):
        text = path.read_text(encoding="utf-8")
        bad = sorted({hex(ord(ch)) for ch in text if ord(ch) < 32 and ord(ch) not in (9, 10, 13)})
        assert bad == [], path.name


def unbalanced(js: str):
    """JS 글의 괄호 짝 — 따옴표 안은 건너뛴다(끼워 넣는 JS는 정규식·템플릿 글을 쓰지 않는다). 짝이 맞으면 None."""
    closing = {")": "(", "]": "[", "}": "{"}
    stack, quote, i = [], None, 0
    while i < len(js):
        ch = js[i]
        if quote:
            if ch == chr(92):
                i += 2
                continue
            if ch == quote:
                quote = None
        elif ch in "'\"`":
            quote = ch
        elif ch in "([{":
            stack.append(ch)
        elif ch in ")]}":
            if not stack or stack.pop() != closing[ch]:
                return f"{ch} @ {i}"
        i += 1
    return f"닫히지 않음 {''.join(stack)}{quote or ''}" if stack or quote else None


def test_injected_and_reading_scripts_are_balanced():
    assert unbalanced("() => { f('(}', [1]); }") is None          # 따옴표 안의 괄호는 세지 않는다
    assert unbalanced("() => { f(1; }") is not None
    assert unbalanced("() => { f('x) }") is not None
    names = sorted(name for name in dir(cpb) if name.endswith("_JS"))
    assert len(names) >= 13
    for name in names:
        js = getattr(cpb, name)
        assert js.lstrip().startswith(("(", "async (")), name
        assert unbalanced(js) is None, (name, unbalanced(js))
