# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_openmascotai.py
# 진입점(openmascotai.py)의 pywebview 폴백 판정 테스트.
# 핵심: GUI 백엔드(GTK/QT) 부재는 import/create_window가 아니라 webview.start()
# 시점에 WebViewException으로 드러난다 — start() 실패도 브라우저 폴백돼야 한다.
# 관리 패널 중복 실행 방지(보고서 D11), WebView2 없는 PC의 브라우저 폴백(조사 A8 #15), 관리 앱 import 전의 끊긴 업데이트
# 복원(보고서 D10)도 여기서 본다. 레지스트리·창 API 저수준 판정은 test_webview2.py·test_panel_window.py.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import subprocess
import sys
import threading
import types

import pytest

import openmascotai


class _FakeEvent:
    """pywebview Event 대역 — `+=`로 핸들러를 모으고 fire()가 차례로 불러 반환값 목록을 준다(False가 있으면 닫기 취소)."""

    def __init__(self):
        self.handlers = []

    def __iadd__(self, fn):
        self.handlers.append(fn)
        return self

    def fire(self):
        return [fn() for fn in self.handlers]


def _fake_webview(create_raises=None, start_raises=None, confirm_answer=True):
    """pywebview 대역 — create_window/start의 성공·실패, 창 closing 이벤트·확인창 답을 주입한다."""
    calls = {"confirm": []}

    def create_window(*a, **kw):
        if create_raises:
            raise create_raises
        calls["create_kwargs"] = kw

        def confirm(title, message):
            calls["confirm"].append((title, message))
            return confirm_answer

        window = types.SimpleNamespace(
            destroy=lambda: calls.__setitem__("destroyed", True),
            events=types.SimpleNamespace(closing=_FakeEvent()),
            create_confirmation_dialog=confirm)
        calls["window"] = window
        return window

    def start(**kw):
        calls["start_kwargs"] = kw
        if start_raises:
            raise start_raises

    return types.SimpleNamespace(create_window=create_window, start=start,
                                 settings={"ALLOW_DOWNLOADS": False}), calls


def test_native_window_enables_downloads():
    """pywebview는 ALLOW_DOWNLOADS 기본값이 False라 DB 백업 다운로드가 조용히
    무시된다 (실사례) — 창을 띄우기 전에 반드시 켜야 한다."""
    fake, _ = _fake_webview()
    openmascotai.try_native_window(
        "http://x", threading.Event(), webview_module=fake)
    assert fake.settings["ALLOW_DOWNLOADS"] is True


def test_native_window_success_returns_true():
    fake, _ = _fake_webview()
    ok = openmascotai.try_native_window(
        "http://x", threading.Event(), webview_module=fake)
    assert ok is True


def test_create_window_failure_falls_back(capsys):
    fake, _ = _fake_webview(create_raises=RuntimeError("no gui"))
    ok = openmascotai.try_native_window(
        "http://x", threading.Event(), webview_module=fake)
    assert ok is False
    assert "기본 브라우저" in capsys.readouterr().out


def test_start_failure_falls_back(capsys):
    """실사례: 우분투 GTK/QT 부재 시 start()가 WebViewException으로 죽던 버그 가드."""
    fake, _ = _fake_webview(
        start_raises=Exception("You must have either QT or GTK"))
    ok = openmascotai.try_native_window(
        "http://x", threading.Event(), webview_module=fake)
    assert ok is False
    assert "기본 브라우저" in capsys.readouterr().out


def test_icon_passed_to_start_only_when_present():
    """아이콘이 있으면 start(icon=...)로, 없으면 인자 없이 — 기존 동작 유지."""
    fake, calls = _fake_webview()
    openmascotai.try_native_window(
        "http://x", threading.Event(), icon="a.ico", webview_module=fake)
    assert calls["start_kwargs"] == {"icon": "a.ico"}

    fake2, calls2 = _fake_webview()
    openmascotai.try_native_window(
        "http://x", threading.Event(), webview_module=fake2)
    assert calls2["start_kwargs"] == {}


def test_window_title_follows_ui_language():
    """관리 패널 창 제목은 웹 UI 언어를 따른다 — 미정·한국어는 한국어(스펙 2026-09-15 ui-i18n §5-2)."""
    from Core.runtime import ui_prefs
    assert openmascotai.window_title() == openmascotai.WINDOW_TITLE
    ui_prefs.set_language("en")
    assert openmascotai.window_title() == openmascotai.WINDOW_TITLE_EN
    ui_prefs.set_language("ko")
    assert openmascotai.window_title() == openmascotai.WINDOW_TITLE


# ── 창 닫기(X) 확인 — 보고서 U2 ─────────────────────────────────────────────
def test_native_window_asks_through_closing_event_not_confirm_close():
    """confirm_close=True는 프로그램적 destroy()(종료 버튼·업데이트 적용)에도 확인창을 띄워, 거기서 취소하면
    서버는 내려갔는데 창만 남는다 — 대신 closing 이벤트 핸들러에서 조건부로 묻는다."""
    fake, calls = _fake_webview()
    openmascotai.try_native_window("http://x", threading.Event(), webview_module=fake, close_guard=lambda: "")
    assert not calls["create_kwargs"].get("confirm_close")
    assert len(calls["window"].events.closing.handlers) == 1


def test_closing_asks_only_when_guard_reports_reasons():
    fake, calls = _fake_webview(confirm_answer=False)
    message = {"text": ""}
    openmascotai.try_native_window("http://x", threading.Event(), webview_module=fake,
                                   close_guard=lambda: message["text"])
    closing = calls["window"].events.closing
    assert closing.fire() == [True] and calls["confirm"] == []      # 물을 것 없음 → 그냥 닫는다
    message["text"] = "메인 서버가 실행 중입니다"
    assert closing.fire() == [False]                                # 묻고, 취소하면 닫기 취소
    assert calls["confirm"][-1][1] == "메인 서버가 실행 중입니다"


def test_closing_proceeds_when_user_confirms():
    fake, calls = _fake_webview(confirm_answer=True)
    openmascotai.try_native_window("http://x", threading.Event(), webview_module=fake, close_guard=lambda: "사유")
    assert calls["window"].events.closing.fire() == [True] and len(calls["confirm"]) == 1


def test_closing_passes_without_asking_while_shutting_down():
    """종료 버튼·업데이트 적용이 shutdown_event를 세우고 창을 닫는 중이면 묻지 않는다(취소하면 창만 남는다)."""
    fake, calls = _fake_webview(confirm_answer=False)
    ev = threading.Event()
    asked = []
    openmascotai.try_native_window("http://x", ev, webview_module=fake, close_guard=lambda: asked.append(1) or "사유")
    ev.set()
    assert calls["window"].events.closing.fire() == [True]
    assert asked == [] and calls["confirm"] == []


def test_closing_fails_open_when_guard_or_dialog_breaks():
    """판정이 터지거나 확인창이 답을 못 주면(None) 닫기를 막지 않는다 — 사용자를 창에 가두지 않는다."""
    fake, calls = _fake_webview()

    def boom():
        raise RuntimeError("state unavailable")

    openmascotai.try_native_window("http://x", threading.Event(), webview_module=fake, close_guard=boom)
    assert calls["window"].events.closing.fire() == [True]
    fake2, calls2 = _fake_webview(confirm_answer=None)
    openmascotai.try_native_window("http://x", threading.Event(), webview_module=fake2, close_guard=lambda: "사유")
    assert calls2["window"].events.closing.fire() == [True]


def _panel_state(overall="stopped", running=False, jobs=None, dirty=False, unsaved=False):
    """close_reasons가 읽는 app.state 대역 — supervisor.snapshot()·downloads.jobs·panel_dirty·panel_unsaved(계획 7)."""
    snap = {"overall": overall, "running": running}
    flag, typed = threading.Event(), threading.Event()
    if dirty:
        flag.set()
    if unsaved:
        typed.set()
    return types.SimpleNamespace(
        supervisor=types.SimpleNamespace(snapshot=lambda: dict(snap)),
        downloads=types.SimpleNamespace(jobs=jobs or {}),
        panel_dirty=flag, panel_unsaved=typed)


def test_close_reasons_reads_server_downloads_and_panel_dirty():
    idle = types.SimpleNamespace(running=False)
    busy = types.SimpleNamespace(running=True)
    assert openmascotai.close_reasons(_panel_state(jobs={"a": idle})) == []
    state = _panel_state(overall="running(ready)", running=True, jobs={"a": idle, "b": busy}, dirty=True)
    assert openmascotai.close_reasons(state) == ["server", "downloads", "dirty"]
    # 기동 중(메인 전)도 실행 중으로 본다 — 닫으면 올리던 모델이 내려간다
    assert openmascotai.close_reasons(_panel_state(overall="running(booting)")) == ["server"]
    # 오류로 멈춘 서버는 실행 중이 아니다
    assert openmascotai.close_reasons(_panel_state(overall="오류 발생")) == []


def test_close_confirm_text_lists_reasons_in_panel_language():
    ko = openmascotai.close_confirm_text(["server", "dirty"], "ko")
    assert "서버가 켜져 있습니다" in ko and "메인 서버" not in ko and "적용하지 않은 설정 변경" in ko and "다운로드" not in ko
    en = openmascotai.close_confirm_text(["downloads"], "en")
    assert "download" in en.lower() and not any("가" <= ch <= "힣" for ch in en)
    assert openmascotai.close_confirm_text([], "ko") == ""
    assert openmascotai.close_confirm_text(["server"], "") == openmascotai.close_confirm_text(["server"], "ko")


def test_make_close_guard_follows_ui_language():
    from Core.runtime import ui_prefs
    guard = openmascotai.make_close_guard(_panel_state(overall="running(ready)", running=True))
    ui_prefs.set_language("en")
    assert "server" in guard().lower()
    ui_prefs.set_language("ko")
    assert "서버가 켜져 있습니다" in guard()
    assert openmascotai.make_close_guard(_panel_state())() == ""


# ── 관리 패널 중복 실행 방지 (보고서 D11) ───────────────────────────────────────
# 3990~4009에서 이미 떠 있는 패널(verify_manager 계약으로 확인)을 찾으면 그 창을 앞으로(없으면 기본 브라우저) 가져오고
# 새 프로세스는 서버를 만들지 않고 끝낸다 — 두 패널이 같은 DB·포트를 나눠 쓰다 한쪽 정지가 다른 쪽 서버를 죽이던 문제.

def _ports(occupied: set):
    """is_port_free 대역 — occupied에 든 포트만 사용 중으로 답한다."""
    return lambda host, port: port not in occupied


def test_find_running_panel_returns_the_first_verified_panel(monkeypatch):
    """사용 중인 포트만 관리 패널 계약(/api/state)으로 확인한다 — 남의 서버(3991)는 건너뛰고 패널(3992)을 고른다."""
    checked = []
    monkeypatch.setattr(openmascotai, "is_port_free", _ports({3991, 3992}))

    def verify(url, timeout=10.0):
        checked.append(url)
        return url.endswith(":3992")

    monkeypatch.setattr(openmascotai, "verify_manager", verify)
    assert openmascotai.find_running_panel() == "http://127.0.0.1:3992"
    assert checked == ["http://127.0.0.1:3991", "http://127.0.0.1:3992"]


def test_find_running_panel_none_when_no_panel_answers(monkeypatch):
    monkeypatch.setattr(openmascotai, "is_port_free", _ports({3990}))
    monkeypatch.setattr(openmascotai, "verify_manager", lambda url, timeout=10.0: False)
    assert openmascotai.find_running_panel() is None


def test_find_running_panel_uses_a_short_probe_timeout(monkeypatch):
    """응답 없는 남의 서버가 대역에 있어도 기동이 오래 멈추지 않게 짧은 시한으로 묻는다."""
    seen = []
    monkeypatch.setattr(openmascotai, "is_port_free", _ports({4000}))
    monkeypatch.setattr(openmascotai, "verify_manager", lambda url, timeout=10.0: seen.append(timeout) or False)
    openmascotai.find_running_panel()
    assert seen and all(t <= 5.0 for t in seen)


def test_run_opens_the_existing_panel_instead_of_starting_a_second_one(monkeypatch):
    """이미 패널이 있으면 업데이트 복원도, 관리 앱 import도, 서버 기동도 하지 않는다 — 진행 중인 쪽이 상태를 가진다."""
    opened = []
    monkeypatch.setattr(openmascotai, "find_running_panel", lambda: "http://127.0.0.1:3990")
    monkeypatch.setattr(openmascotai, "open_existing_panel", opened.append)

    def must_not_run(*a, **kw):
        raise AssertionError("두 번째 패널이 기동을 이어 갔다")

    for name in ("recover_interrupted_update", "load_create_app", "pick_port"):
        monkeypatch.setattr(openmascotai, name, must_not_run)
    monkeypatch.setattr(openmascotai, "set_taskbar_identity", lambda: None)
    monkeypatch.setattr(openmascotai, "silence_proactor_connection_lost", lambda: None)
    assert openmascotai.run() is None
    assert opened == ["http://127.0.0.1:3990"]


def test_open_existing_panel_brings_the_native_window_forward(monkeypatch):
    browsed = []
    monkeypatch.setattr(openmascotai, "focus_panel_window", lambda: True)
    monkeypatch.setattr(openmascotai.webbrowser, "open", browsed.append)
    openmascotai.open_existing_panel("http://127.0.0.1:3990")
    assert browsed == []


def test_open_existing_panel_falls_back_to_the_browser(monkeypatch):
    """창을 못 찾으면(기존 패널이 브라우저 폴백 모드 등) 기본 브라우저로 그 주소를 연다."""
    browsed = []
    monkeypatch.setattr(openmascotai, "focus_panel_window", lambda: False)
    monkeypatch.setattr(openmascotai.webbrowser, "open", browsed.append)
    openmascotai.open_existing_panel("http://127.0.0.1:3991")
    assert browsed == ["http://127.0.0.1:3991"]


def _hide_module(monkeypatch, package: str, name: str):
    """package.name을 못 불러오게 한다 — sys.modules의 None과 함께 패키지에 이미 붙은 속성도 뗀다."""
    import importlib
    monkeypatch.delattr(importlib.import_module(package), name, raising=False)
    monkeypatch.setitem(sys.modules, f"{package}.{name}", None)


def test_focus_panel_window_looks_for_both_language_titles(monkeypatch):
    """창 찾기 저수준 코드는 Core/runtime/panel_window로 옮겼다 — 진입점은 한·영 제목을 넘기기만 한다."""
    from Core.runtime import panel_window
    seen = []
    monkeypatch.setattr(panel_window, "focus_window", lambda titles, user32=None: seen.append(titles) or True)
    assert openmascotai.focus_panel_window() is True
    assert seen == [(openmascotai.WINDOW_TITLE, openmascotai.WINDOW_TITLE_EN)]


def test_focus_panel_window_falls_back_when_the_module_is_missing(monkeypatch):
    """업데이트가 끊겨 모듈이 없어도 기동을 막지 않는다 — 창을 못 찾은 것으로 보고 브라우저로 연다."""
    _hide_module(monkeypatch, "Core.runtime", "panel_window")
    assert openmascotai.focus_panel_window() is False


# ── WebView2 없는 PC (조사 A8 #15) ─────────────────────────────────────────────
# 판정 저수준 코드(레지스트리)는 Core/runtime/webview2.py로 옮겼다(tests/runtime/test_webview2.py). 진입점은 그 판정으로
# 창 대신 기본 브라우저를 고르기만 한다.

def test_webview2_wrapper_delegates_to_the_runtime_module(monkeypatch):
    from Core.runtime import webview2
    monkeypatch.setattr(webview2, "webview2_available", lambda: False)
    assert openmascotai.webview2_available() is False
    monkeypatch.setattr(webview2, "webview2_available", lambda: True)
    assert openmascotai.webview2_available() is True


def test_webview2_wrapper_keeps_trying_the_native_window_when_the_module_is_missing(monkeypatch):
    """판정 모듈을 못 불러오면 예전처럼 창을 시도한다 — 창 생성 실패 시의 브라우저 폴백은 그대로 남아 있다."""
    _hide_module(monkeypatch, "Core.runtime", "webview2")
    assert openmascotai.webview2_available() is True


def _stub_run(monkeypatch, root, *, webview2: bool = True, load_app=None):
    """run()의 관리 서버·창 부분을 대역으로 — 기록(native·browsed·created·restarts·imports)을 든 객체를 준다.

    BASE_DIR은 root(tmp)로 바꿔 업데이트 복원이 실제 설치본이 아니라 root를 본다. load_app이 주어지면 관리 앱 import
    대역(load_create_app)으로 쓴다 — 복원이 그보다 먼저 끝났는지 들여다볼 때. 복원 뒤 재기동은 기록만 하고 돌아온다."""
    import uvicorn
    ev = threading.Event()
    ev.set()                                           # 브라우저 폴백의 종료 대기를 바로 통과
    app = types.SimpleNamespace(state=types.SimpleNamespace(shutdown_event=ev))
    created = []

    class FakeServer:
        def __init__(self, config):
            self.should_exit = False

        def run(self):
            pass

    imports, restarts = [], []

    def default_load_app():
        imports.append(True)
        return lambda: created.append(True) or app

    native, browsed = [], []
    monkeypatch.setattr(openmascotai, "BASE_DIR", str(root))
    monkeypatch.setattr(openmascotai, "silence_proactor_connection_lost", lambda: None)
    monkeypatch.setattr(openmascotai, "set_taskbar_identity", lambda: None)
    monkeypatch.setattr(openmascotai, "find_running_panel", lambda: None)
    monkeypatch.setattr(openmascotai, "pick_port", lambda: 3999)
    monkeypatch.setattr(openmascotai, "load_create_app", load_app or default_load_app)
    monkeypatch.setattr(uvicorn, "Config", lambda app, **kw: types.SimpleNamespace(app=app, **kw))
    monkeypatch.setattr(uvicorn, "Server", FakeServer)
    monkeypatch.setattr(openmascotai, "restart_after_recovery", lambda: restarts.append(True))
    monkeypatch.delenv(openmascotai.RESTART_ENV, raising=False)
    monkeypatch.setattr(openmascotai, "wait_ready", lambda server, port: True)
    monkeypatch.setattr(openmascotai, "verify_manager", lambda url, timeout=10.0: True)
    monkeypatch.setattr(openmascotai, "make_close_guard", lambda state: (lambda: ""))
    monkeypatch.setattr(openmascotai, "webview2_available", lambda: webview2)
    monkeypatch.setattr(openmascotai, "try_native_window",
                        lambda url, event, **kw: native.append(url) or True)
    monkeypatch.setattr(openmascotai.webbrowser, "open", browsed.append)
    monkeypatch.setattr(openmascotai.atexit, "register", lambda fn: None)
    monkeypatch.setattr("httpx.post", lambda *a, **kw: None)
    return types.SimpleNamespace(native=native, browsed=browsed, created=created, restarts=restarts, imports=imports)


def test_run_uses_the_browser_when_webview2_is_missing(monkeypatch, tmp_path):
    stub = _stub_run(monkeypatch, tmp_path, webview2=False)
    openmascotai.run()
    assert stub.native == []
    assert stub.browsed == ["http://127.0.0.1:3999"]


def test_run_uses_the_native_window_when_webview2_is_present(monkeypatch, tmp_path):
    stub = _stub_run(monkeypatch, tmp_path, webview2=True)
    openmascotai.run()
    assert stub.native == ["http://127.0.0.1:3999"] and stub.browsed == []


# ── 끊긴 업데이트 복원은 관리 앱 import 전에 (보고서 D10) ──────────────────────────
# 적용이 중간에 끊겨 신·구 파일이 섞이면 Core.manager.app import부터 실패해 cleanup_leftovers의 복원이 돌 기회가 없다 —
# 진입점이 관리 앱을 불러오기 전에 저널(Core/manager/update/journal.recover)로 먼저 되돌린다. 적용기가 아직 돌면 건드리지
# 않고, 실패해도 기동은 이어 간다(결과 표식이 없으니 _update는 지워지지 않고 cleanup_leftovers가 다시 시도한다).

def _interrupted_update(root):
    """root에 '결과 표식 없이 끊긴 적용'을 만든다 — Core/x.py는 새 내용(백업에 옛 내용), Core/new.py는 새로 생긴 파일."""
    (root / "Core").mkdir(parents=True, exist_ok=True)
    (root / "Core" / "x.py").write_text("NEW", encoding="utf-8")
    (root / "Core" / "new.py").write_text("ADDED", encoding="utf-8")
    update = root / "_update"
    (update / "backup" / "Core").mkdir(parents=True)
    (update / "backup" / "Core" / "x.py").write_text("OLD", encoding="utf-8")
    journal = {"version": "9.9.9", "stage": "files",
               "targets": [{"path": "Core/x.py", "op": "write", "existed": True},
                           {"path": "Core/new.py", "op": "write", "existed": False}]}
    (update / "journal.json").write_text(json.dumps(journal), encoding="utf-8")
    return update


def test_interrupted_update_is_restored_then_the_panel_restarts_before_any_app_import(monkeypatch, tmp_path, capsys):
    """저널이 있고 결과 표식이 없으면 관리 앱 import(load_create_app) 전에 백업에서 되돌리고, 되돌린 파일이 있으면 이 프로세스에서
    이어 가지 않고 되돌려진 진입 파일로 다시 띄운다 — 메모리의 새 진입 코드가 옛 트리 위에서 돌지 않게. 설치본 journal 실제 경로.
    결과는 콘솔에 바로 남긴다(관리 패널 로그창 안내는 다시 뜬 패널의 cleanup_leftovers가 결과 표식 restored를 보고 남긴다)."""
    _interrupted_update(tmp_path)
    stub = _stub_run(monkeypatch, tmp_path)
    seen_at_restart = []
    monkeypatch.setattr(openmascotai, "restart_after_recovery",
                        lambda: seen_at_restart.append((tmp_path / "Core" / "x.py").read_text(encoding="utf-8")))
    openmascotai.run()
    assert seen_at_restart == ["OLD"], "재기동 전에 복원이 끝나지 않았다"
    assert stub.imports == [] and stub.created == [], "복원한 프로세스가 관리 앱을 불러왔다"
    assert "되돌렸습니다" in capsys.readouterr().out
    assert not (tmp_path / "Core" / "new.py").exists()
    assert json.loads((tmp_path / "_update" / "result.json").read_text(encoding="utf-8"))["result"] == "restored"


def test_importing_the_entry_script_does_not_import_the_manager_app():
    """진입 파일을 불러오는 것만으로는 관리 앱(Core.manager.app)과 그 아래 모듈도, uvicorn·httpx·webview도 불러오지 않는다 —
    복원 전에 섞인 파일이나 pip 단계에서 깨진 패키지를 import하면 그 자리에서 실패해 복원이 돌 기회가 없다. 깨끗한 인터프리터."""
    server_dir = os.path.dirname(os.path.abspath(openmascotai.__file__))
    code = ("import sys, openmascotai; "
            "print(sorted(m for m in sys.modules if m.startswith('Core.') and m != 'Core.runtime.process_utils'"
            " and m != 'Core.runtime')); "
            "print(sorted(m for m in ('uvicorn', 'httpx', 'webview', 'fastapi') if m in sys.modules))")
    out = subprocess.run([sys.executable, "-c", code], cwd=server_dir, capture_output=True, text=True,
                         encoding="utf-8", timeout=120, env={**os.environ, "PYTHONUTF8": "1"})
    assert out.returncode == 0, out.stderr
    assert out.stdout.strip().splitlines()[-2:] == ["[]", "[]"]


def test_restarted_panel_goes_on_to_the_app_without_restarting_again(monkeypatch, tmp_path):
    """다시 뜬 패널은 결과 표식(restored)이 있어 복원할 것이 없다 — 재기동을 되풀이하지 않고 관리 앱으로 간다."""
    _interrupted_update(tmp_path)
    stub = _stub_run(monkeypatch, tmp_path)
    openmascotai.run()                          # 첫 실행: 복원 → 재기동(기록)
    openmascotai.run()                          # 다시 뜬 프로세스에 해당
    assert stub.restarts == [True]
    assert stub.imports == [True] and stub.created == [True]


def test_restart_marker_blocks_a_second_restart(monkeypatch, tmp_path):
    """재기동해 뜬 프로세스는(RESTART_ENV) 혹시 또 restored가 와도 다시 재기동하지 않는다 — 표시는 자식 env로 넘기지 않게 지운다."""
    stub = _stub_run(monkeypatch, tmp_path)
    monkeypatch.setattr(openmascotai, "recover_interrupted_update", lambda root: ("restored", "되돌렸습니다"))
    monkeypatch.setenv(openmascotai.RESTART_ENV, "1")
    openmascotai.run()
    assert stub.restarts == [] and stub.created == [True]
    assert openmascotai.RESTART_ENV not in os.environ


def test_restore_that_changed_nothing_does_not_restart(monkeypatch, tmp_path):
    """첫 파일을 쓰기 전에 끊긴 적용(되돌린 파일·지운 파일 0개)은 다시 띄울 이유가 없다 — 그대로 관리 앱으로 간다."""
    update = tmp_path / "_update"
    update.mkdir()
    (tmp_path / "Core").mkdir()
    (tmp_path / "Core" / "x.py").write_text("SAME", encoding="utf-8")
    journal = {"version": "9.9.9", "stage": "files", "targets": [{"path": "Core/x.py", "op": "write", "existed": True}]}
    (update / "journal.json").write_text(json.dumps(journal), encoding="utf-8")
    assert openmascotai.recover_interrupted_update(str(tmp_path)) == ("none", "")
    stub = _stub_run(monkeypatch, tmp_path)
    openmascotai.run()
    assert stub.restarts == [] and stub.created == [True]


def test_running_applier_ends_the_panel_without_importing_the_app(monkeypatch, tmp_path, capsys):
    """적용기가 아직 돌면(apply.lock pid 생존) 안내만 하고 끝낸다 — 섞인 파일로 관리 앱을 불러오지 않는다."""
    update = _interrupted_update(tmp_path)
    stub = _stub_run(monkeypatch, tmp_path)
    applier = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(30)"])
    try:
        (update / "apply.lock").write_text(str(applier.pid), encoding="utf-8")
        assert openmascotai.run() is None
    finally:
        applier.kill()
        applier.wait(timeout=10)
    assert stub.imports == [] and stub.created == [] and stub.restarts == []
    assert "업데이트 적용 중입니다" in capsys.readouterr().out
    assert (tmp_path / "Core" / "x.py").read_text(encoding="utf-8") == "NEW"


@pytest.mark.parametrize("spec_name,expected_tail", [
    (None, ["openmascotai.py", "--flag"]),
    ("openmascotai", ["-m", "openmascotai", "--flag"]),
])
def test_reexec_command_reruns_the_entry_script(monkeypatch, spec_name, expected_tail):
    """다시 띄울 명령줄 — 스크립트 실행은 [python, 스크립트, …], python -m 실행은 -m 형태로(runtime_control.reexec_command)."""
    monkeypatch.setattr(sys, "argv", ["openmascotai.py", "--flag"])
    spec = types.SimpleNamespace(name=spec_name) if spec_name else None
    monkeypatch.setitem(sys.modules, "__main__", types.SimpleNamespace(__spec__=spec))
    assert openmascotai._reexec_command() == [sys.executable, *expected_tail]


def test_reexec_command_without_runtime_control_uses_plain_argv(monkeypatch):
    """되돌려진 옛 트리에 runtime_control.reexec_command가 없어도 [python] + argv로 띄운다."""
    monkeypatch.setattr(sys, "argv", ["openmascotai.py"])
    _hide_module(monkeypatch, "Core.runtime", "runtime_control")
    assert openmascotai._reexec_command() == [sys.executable, "openmascotai.py"]


def test_missing_std_streams_are_filled_so_a_pythonw_start_does_not_break(monkeypatch):
    """로그인 시 실행(pythonw — 묶음 S11 사용자 결정)은 콘솔이 없어 sys.stdout·sys.stderr가 None이다 — 그대로면 uvicorn 로그 포맷터
    (sys.stdout.isatty())가 uvicorn.Config를 ValueError로, _launch_again의 sys.stdout.flush()가 AttributeError로 깨뜨린다
    (2026-10-02 실측). 빈 쪽만 os.devnull로 채운다."""
    from uvicorn.logging import DefaultFormatter
    monkeypatch.setattr(sys, "stdout", None)
    monkeypatch.setattr(sys, "stderr", None)
    with pytest.raises(AttributeError):
        DefaultFormatter("%(levelprefix)s %(message)s")                      # 채우기 전 — 실제 기동 실패 지점
    openmascotai.ensure_std_streams()
    filled = (sys.stdout, sys.stderr)
    try:
        # Windows NUL은 isatty가 True다 — 부르기만 되면 된다(uvicorn 포맷터가 부르는 자리)
        assert all(s is not None and isinstance(s.isatty(), bool) for s in filled)
        print("버려지는 줄")
        sys.stdout.flush()
        DefaultFormatter("%(levelprefix)s %(message)s")
    finally:
        for s in filled:
            s.close()


def test_existing_std_streams_are_left_alone_and_filled_before_anything_else(monkeypatch):
    """콘솔이 있으면(명령 창에서 실행) 표준 출력·오류를 바꾸지 않는다. 채우는 호출은 진입 파일 맨 앞 — FFmpeg 경고 print·
    서버 모듈 import보다 먼저다."""
    out, err = sys.stdout, sys.stderr
    openmascotai.ensure_std_streams()
    assert (sys.stdout, sys.stderr) == (out, err)
    src = open(openmascotai.__file__, encoding="utf-8").read()
    call = src.index("\nensure_std_streams()")
    assert call < src.index("ffmpeg_bin_path = ") and call < src.index("from Core.runtime.process_utils import")


def test_launch_again_on_windows_spawns_a_quoted_process_and_exits(monkeypatch):
    """Windows는 os.execv가 공백 든 인자를 따옴표 없이 넘겨 갈라진다(실측) — subprocess로 띄우고 이 프로세스는 끝낸다."""
    spawned = []
    monkeypatch.setattr(openmascotai.subprocess, "Popen", lambda cmd, env=None: spawned.append((cmd, env)))
    with pytest.raises(SystemExit) as exited:
        openmascotai._launch_again(["py", "C:/Users/A B/openmascotai.py"], {"K": "1"}, windows=True)
    assert exited.value.code == 0
    assert spawned == [(["py", "C:/Users/A B/openmascotai.py"], {"K": "1"})]


def test_launch_again_elsewhere_replaces_the_process(monkeypatch):
    replaced = []
    monkeypatch.setattr(openmascotai.os, "execve", lambda path, args, env: replaced.append((path, args, env)))
    openmascotai._launch_again(["/usr/bin/python3", "openmascotai.py"], {"K": "1"}, windows=False)
    assert replaced == [("/usr/bin/python3", ["/usr/bin/python3", "openmascotai.py"], {"K": "1"})]


def test_restart_after_recovery_marks_the_new_process(monkeypatch):
    launched = []
    monkeypatch.setattr(openmascotai, "_reexec_command", lambda: ["py", "openmascotai.py"])
    monkeypatch.setattr(openmascotai, "_launch_again", lambda cmd, env: launched.append((cmd, env.get(openmascotai.RESTART_ENV))))
    openmascotai.restart_after_recovery()
    assert launched == [(["py", "openmascotai.py"], "1")]


def test_recover_reports_restored_with_a_human_note(tmp_path):
    _interrupted_update(tmp_path)
    status, note = openmascotai.recover_interrupted_update(str(tmp_path))
    assert status == "restored" and "되돌렸습니다" in note
    assert (tmp_path / "Core" / "x.py").read_text(encoding="utf-8") == "OLD"


@pytest.mark.parametrize("prepare", ["no_update_dir", "finished_apply"])
def test_recover_has_nothing_to_do(tmp_path, prepare):
    """_update가 없거나 적용이 끝까지 간(결과 표식 ok) 경우는 손대지 않는다."""
    if prepare == "finished_apply":
        update = _interrupted_update(tmp_path)
        (update / "result.json").write_text(json.dumps({"result": "ok"}), encoding="utf-8")
    assert openmascotai.recover_interrupted_update(str(tmp_path)) == ("none", "")
    if prepare == "finished_apply":
        assert (tmp_path / "Core" / "x.py").read_text(encoding="utf-8") == "NEW"


def test_recover_leaves_files_alone_while_the_applier_runs(tmp_path):
    """적용기가 아직 살아 있으면(apply.lock pid 생존) 파일을 쓰는 중이다 — 복원하지 않는다."""
    update = _interrupted_update(tmp_path)
    applier = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(30)"])
    try:
        (update / "apply.lock").write_text(str(applier.pid), encoding="utf-8")
        status, note = openmascotai.recover_interrupted_update(str(tmp_path))
    finally:
        applier.kill()
        applier.wait(timeout=10)
    assert status == "busy" and "업데이트 적용 중입니다" in note
    assert (tmp_path / "Core" / "x.py").read_text(encoding="utf-8") == "NEW"


def test_recover_ignores_a_lock_whose_pid_was_reused(tmp_path):
    """재부팅 뒤 같은 pid를 다른 프로그램이 쓰면 '적용 중'으로 오판해 복원을 영영 못 했다 — 그 프로세스가 잠금 파일보다
    늦게 시작했으면 적용기가 아니다(시작 시각 vs 잠금 파일 수정 시각, 업데이트 서비스와 같은 헬퍼)."""
    import psutil
    update = _interrupted_update(tmp_path)
    other = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(30)"])
    try:
        lock = update / "apply.lock"
        lock.write_text(str(other.pid), encoding="utf-8")
        started = psutil.Process(other.pid).create_time()
        os.utime(lock, (started - 3600, started - 3600))       # 잠금은 재부팅 전에 쓰였다
        status, _ = openmascotai.recover_interrupted_update(str(tmp_path))
    finally:
        other.kill()
        other.wait(timeout=10)
    assert status == "restored"


def test_recover_ignores_a_stale_lock_of_a_dead_applier(tmp_path):
    update = _interrupted_update(tmp_path)
    gone = subprocess.Popen([sys.executable, "-c", "pass"])
    gone.wait(timeout=30)
    (update / "apply.lock").write_text(str(gone.pid), encoding="utf-8")
    assert openmascotai.recover_interrupted_update(str(tmp_path))[0] == "restored"


def test_stage_journal_is_used_when_the_installed_one_cannot_be_imported(monkeypatch, tmp_path):
    """설치본 journal을 못 불러오면 _update/stage의 새 버전 journal·manifest를 사설 이름으로 불러 같은 recover를 부른다.
    stage journal은 stage manifest를 쓰고, 바꿔 끼운 Core.manager.update.manifest는 끝나면 되돌린다."""
    update = _interrupted_update(tmp_path)
    stage = update / "stage" / "Core" / "manager" / "update"
    stage.mkdir(parents=True)
    installed = os.path.join(os.path.dirname(os.path.abspath(openmascotai.__file__)), "Core", "manager", "update")
    for name in ("journal.py", "manifest.py"):
        with open(os.path.join(installed, name), encoding="utf-8") as f:
            (stage / name).write_text(f.read() + "\nSTAGE_COPY = True\n", encoding="utf-8")
    before = sys.modules.get("Core.manager.update.manifest")
    _hide_module(monkeypatch, "Core.manager.update", "journal")
    try:
        status, _note = openmascotai.recover_interrupted_update(str(tmp_path))
        journal = sys.modules["_openmascotai_stage_update.journal"]
        assert status == "restored"
        assert journal.STAGE_COPY is True and journal.mf.STAGE_COPY is True
        assert sys.modules.get("Core.manager.update.manifest") is before
        assert (tmp_path / "Core" / "x.py").read_text(encoding="utf-8") == "OLD"
    finally:
        for name in ("_openmascotai_stage_update.journal", "_openmascotai_stage_update.manifest",
                     "_openmascotai_stage_update"):
            sys.modules.pop(name, None)


def test_recovery_failure_does_not_stop_the_panel(monkeypatch, tmp_path):
    """복원 자체가 터져도 기동은 이어 간다 — 결과 표식이 없으니 _update(백업)는 남고 관리 앱의 정리가 다시 시도한다."""
    update = _interrupted_update(tmp_path)

    def boom(update_dir):
        raise RuntimeError("journal exploded")

    monkeypatch.setattr(openmascotai, "load_update_journal", boom)
    stub = _stub_run(monkeypatch, tmp_path)
    status, note = openmascotai.recover_interrupted_update(str(tmp_path))
    assert status == "failed" and "journal exploded" in note
    openmascotai.run()
    assert stub.created == [True] and stub.restarts == []          # 되돌린 것이 없으니 재기동하지 않는다
    assert (update / "backup" / "Core" / "x.py").is_file() and not (update / "result.json").exists()


def test_close_reasons_name_unsaved_input():
    """계획 7 — 웹 패널이 알려 둔 '저장하지 않은 입력 있음'(panel_unsaved)도 닫기 전에 묻는다(웹 [프로그램 종료] 창과 같은 문장)."""
    assert openmascotai.close_reasons(_panel_state(unsaved=True)) == ["unsaved"]
    state = _panel_state(overall="running(ready)", running=True, dirty=True, unsaved=True)
    assert openmascotai.close_reasons(state) == ["server", "dirty", "unsaved"]
    ko = openmascotai.close_confirm_text(["unsaved"], "ko")
    assert "저장하지 않은 입력이 있습니다" in ko and ko.endswith("종료할까요?")
    en = openmascotai.close_confirm_text(["unsaved"], "en")
    assert "not saved" in en and not any("가" <= ch <= "힣" for ch in en)


# ── 창 닫기 확인: 합친 모델 만들기·컨셉 만들기 (점검 2026-11-17 S-14) ─────────────────
def test_close_reasons_name_a_running_merge_and_concept(monkeypatch):
    """합친 모델을 만드는 중(캐릭터 말투(LoRA) 합치기)이거나 컨셉을 만드는 중이면 창을 닫기 전에 묻는다 — 종료하면 그 작업이
    그 자리에서 버려진다. 예전에는 서버·다운로드·입력만 봐서 몇 분짜리 합치기가 물음 없이 사라졌다."""
    state = _panel_state()
    state.lora_merge = types.SimpleNamespace(running=True)
    assert openmascotai.close_reasons(state) == ["merge"]
    state.lora_merge.running = False
    assert openmascotai.close_reasons(state) == []

    monkeypatch.setattr(openmascotai, "concept_generating", lambda: True)
    assert openmascotai.close_reasons(state) == ["concept"]
    state.lora_merge.running = True
    busy = _panel_state(overall="running(ready)", running=True, dirty=True)
    busy.lora_merge = state.lora_merge
    assert openmascotai.close_reasons(busy) == ["server", "merge", "concept", "dirty"]


def test_close_confirm_text_has_merge_and_concept_lines_in_both_languages():
    ko = openmascotai.close_confirm_text(["merge", "concept"], "ko")
    assert "합친 모델을 만드는 중입니다" in ko and "컨셉을 만드는 중입니다" in ko and ko.endswith("종료할까요?")
    en = openmascotai.close_confirm_text(["merge", "concept"], "en")
    assert "merged model" in en and "concept" in en.lower() and not any("가" <= ch <= "힣" for ch in en)
    assert set(openmascotai.CLOSE_TEXTS["ko"]) == set(openmascotai.CLOSE_TEXTS["en"])


def test_concept_generating_follows_the_concept_job_and_survives_a_missing_module(monkeypatch):
    from Core.manager import concept_gen
    monkeypatch.setattr(concept_gen, "is_running", lambda: True)
    assert openmascotai.concept_generating() is True
    monkeypatch.setattr(concept_gen, "is_running", lambda: False)
    assert openmascotai.concept_generating() is False
    _hide_module(monkeypatch, "Core.manager", "concept_gen")
    assert openmascotai.concept_generating() is False


# ── 기동 실패 기록 (점검 2026-11-17 S-13) ─────────────────────────────────────────
# 콘솔 없이 뜨면(pythonw — 로그인 시 실행) print·트레이스백이 os.devnull로 가 실패가 흔적 없이 끝났다 — 파일에도 남긴다.

def test_launch_failure_is_written_to_the_launch_log(monkeypatch, tmp_path, capsys):
    monkeypatch.setattr(openmascotai, "BASE_DIR", str(tmp_path))
    try:
        raise RuntimeError("포트 없음")
    except RuntimeError as e:
        openmascotai.note_launch_failure("관리 패널이 오류로 끝났습니다", e)
    openmascotai.note_launch_failure("두 번째 줄")
    path = tmp_path / "data" / "logs" / "panel-launch.log"
    text = path.read_text(encoding="utf-8")
    assert openmascotai.launch_log_path() == str(path)
    assert "관리 패널이 오류로 끝났습니다" in text and "RuntimeError: 포트 없음" in text and "Traceback" in text
    assert text.rstrip().endswith("두 번째 줄") and text.count("[20") == 2          # 시각이 붙은 두 건, 덧붙여 쓴다
    assert "관리 패널이 오류로 끝났습니다" in capsys.readouterr().out               # 콘솔이 있으면 거기에도


def test_launch_log_starts_over_when_it_grows_too_big_and_never_raises(monkeypatch, tmp_path):
    monkeypatch.setattr(openmascotai, "BASE_DIR", str(tmp_path))
    path = tmp_path / "data" / "logs" / "panel-launch.log"
    path.parent.mkdir(parents=True)
    path.write_text("x" * (openmascotai.LAUNCH_LOG_MAX_BYTES + 1), encoding="utf-8")
    openmascotai.note_launch_failure("새로 시작")
    assert path.stat().st_size < 200 and "새로 시작" in path.read_text(encoding="utf-8")

    blocker = tmp_path / "blocked"
    blocker.write_text("폴더가 아니라 파일", encoding="utf-8")
    monkeypatch.setattr(openmascotai, "BASE_DIR", str(blocker))                    # 폴더를 만들 수 없는 자리
    openmascotai.note_launch_failure("기록 실패는 삼킨다")                          # 예외 없이 지나간다


def test_run_records_a_manager_start_failure_before_exiting(monkeypatch, tmp_path):
    """관리 서버가 시간 안에 뜨지 않으면 기동 실패 기록에 남기고 exit(1) — 예전에는 print 한 줄뿐이라 콘솔이 없으면 사라졌다."""
    _stub_run(monkeypatch, tmp_path)
    monkeypatch.setattr(openmascotai, "wait_ready", lambda server, port: False)
    with pytest.raises(SystemExit) as stop:
        openmascotai.run()
    assert stop.value.code == 1
    text = (tmp_path / "data" / "logs" / "panel-launch.log").read_text(encoding="utf-8")
    assert "관리 서버 기동 실패" in text and "http://127.0.0.1:3999" in text


def test_main_records_an_uncaught_start_error_and_reraises(monkeypatch, tmp_path):
    """run()에서 새어 나온 예외(포트를 하나도 못 잡음 등)는 기동 실패 기록에 트레이스백과 함께 남기고 그대로 올린다."""
    monkeypatch.setattr(openmascotai, "BASE_DIR", str(tmp_path))
    monkeypatch.setattr(openmascotai, "use_server_folder", lambda: None)

    def no_port():
        raise RuntimeError("관리 서버 포트를 확보할 수 없습니다 (3990~4009 모두 점유)")
    monkeypatch.setattr(openmascotai, "run", no_port)
    with pytest.raises(RuntimeError):
        openmascotai.main()
    text = (tmp_path / "data" / "logs" / "panel-launch.log").read_text(encoding="utf-8")
    assert "관리 패널이 오류로 끝났습니다" in text and "3990~4009 모두 점유" in text and "Traceback" in text
    src = open(openmascotai.__file__, encoding="utf-8").read()
    assert src.rstrip().endswith('if __name__ == "__main__":\n    main()')
