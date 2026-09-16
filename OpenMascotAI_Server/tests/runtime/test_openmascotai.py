# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_openmascotai.py
# 진입점(openmascotai.py)의 pywebview 폴백 판정 테스트.
# 핵심: GUI 백엔드(GTK/QT) 부재는 import/create_window가 아니라 webview.start()
# 시점에 WebViewException으로 드러난다 — start() 실패도 브라우저 폴백돼야 한다.
# ──────────────────────────────────────────────────────────────────────────────
import threading
import types

import openmascotai


def _fake_webview(create_raises=None, start_raises=None):
    """pywebview 대역 — create_window/start의 성공·실패를 주입한다."""
    calls = {}

    def create_window(*a, **kw):
        if create_raises:
            raise create_raises
        return types.SimpleNamespace(
            destroy=lambda: calls.__setitem__("destroyed", True))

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
