# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_openmascotai.py
# 진입점(openmascotai.py)의 pywebview 폴백 판정 테스트.
# 핵심: GUI 백엔드(GTK/QT) 부재는 import/create_window가 아니라 webview.start()
# 시점에 WebViewException으로 드러난다 — start() 실패도 브라우저 폴백돼야 한다.
# ──────────────────────────────────────────────────────────────────────────────
import threading
import types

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


def _panel_state(overall="stopped", running=False, jobs=None, dirty=False):
    """close_reasons가 읽는 app.state 대역 — supervisor.snapshot()·downloads.jobs·panel_dirty."""
    snap = {"overall": overall, "running": running}
    flag = threading.Event()
    if dirty:
        flag.set()
    return types.SimpleNamespace(
        supervisor=types.SimpleNamespace(snapshot=lambda: dict(snap)),
        downloads=types.SimpleNamespace(jobs=jobs or {}),
        panel_dirty=flag)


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
    assert "메인 서버가 실행 중" in ko and "적용하지 않은 설정 변경" in ko and "다운로드" not in ko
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
    assert "메인 서버" in guard()
    assert openmascotai.make_close_guard(_panel_state())() == ""
