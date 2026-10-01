# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_webview2.py
# WebView2 런타임 판정(Core/runtime/webview2.py, 조사 A8 #15) — pywebview 6.2.1(winforms._is_chromium)과 같은 기준인지.
# pywebview는 WebView2가 없으면 mshtml(IE)로 떨어지는데 웹 UI는 ES 모듈이라 빈 패널이 된다 — 진입점(openmascotai.py)은
# 이 판정으로 창 대신 기본 브라우저를 고른다. 레지스트리는 대역(_FakeWinreg)으로만 본다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

from Core.runtime import webview2


class _FakeWinreg:
    """winreg 대역 — {(hive, 경로): {값 이름: 값}}. 없는 키는 OSError(FileNotFoundError)."""
    HKEY_CURRENT_USER = "HKCU"
    HKEY_LOCAL_MACHINE = "HKLM"

    def __init__(self, keys: dict):
        self.keys = keys

    def OpenKey(self, hive, path):
        if (hive, path) not in self.keys:
            raise FileNotFoundError(path)
        return (hive, path)

    def QueryValueEx(self, key, name):
        values = self.keys[key]
        if name not in values:
            raise FileNotFoundError(name)
        return values[name], 1

    def CloseKey(self, key):
        pass


NET_KEY = ("HKLM", r"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")
RUNTIME = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"


def _reg(**extra):
    keys = {NET_KEY: {"Release": 533320}}
    keys.update(extra)
    return _FakeWinreg(keys)


@pytest.mark.parametrize("hive,path", [
    ("HKLM", rf"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{RUNTIME}"),
    ("HKCU", rf"SOFTWARE\Microsoft\EdgeUpdate\Clients\{RUNTIME}"),
])
def test_webview2_found_in_registry(hive, path):
    reg = _FakeWinreg({NET_KEY: {"Release": 533320}, (hive, path): {"pv": "128.0.2739.79"}})
    assert webview2.webview2_available(winreg_module=reg, machine="AMD64", environ={}) is True


@pytest.mark.parametrize("pv", ["0.0.0.0", "85.0.1.0"])
def test_webview2_missing_or_too_old_is_not_available(pv):
    """설치 흔적만 남은 값(0.0.0.0)이나 86 미만은 pywebview가 mshtml로 떨어진다."""
    reg = _FakeWinreg({NET_KEY: {"Release": 533320},
                       ("HKLM", rf"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{RUNTIME}"): {"pv": pv}})
    assert webview2.webview2_available(winreg_module=reg, machine="AMD64", environ={}) is False


def test_webview2_absent_without_any_key():
    assert webview2.webview2_available(winreg_module=_reg(), machine="AMD64", environ={}) is False


def test_webview2_requires_dotnet_462_like_pywebview():
    """pywebview는 .NET 4.6.2 미만이면 WebView2가 있어도 mshtml을 쓴다 — 같은 기준을 따른다."""
    reg = _FakeWinreg({NET_KEY: {"Release": 394000},
                       ("HKCU", rf"SOFTWARE\Microsoft\EdgeUpdate\Clients\{RUNTIME}"): {"pv": "128.0.1.1"}})
    assert webview2.webview2_available(winreg_module=reg, machine="AMD64", environ={}) is False


def test_webview2_x86_reads_the_plain_machine_path():
    reg = _FakeWinreg({NET_KEY: {"Release": 533320},
                       ("HKLM", rf"SOFTWARE\Microsoft\EdgeUpdate\Clients\{RUNTIME}"): {"pv": "120.0.0.1"}})
    assert webview2.webview2_available(winreg_module=reg, machine="x86", environ={}) is True


def test_webview2_forced_gui_env_is_respected():
    """PYWEBVIEW_GUI=mshtml이면 IE 엔진으로 강제되므로 없음으로, cef·qt는 mshtml을 쓰지 않으므로 있음으로 본다."""
    reg = _reg()
    assert webview2.webview2_available(winreg_module=reg, machine="AMD64",
                                       environ={"PYWEBVIEW_GUI": "mshtml"}) is False
    assert webview2.webview2_available(winreg_module=reg, machine="AMD64",
                                       environ={"PYWEBVIEW_GUI": "cef"}) is True


def test_webview2_check_failure_keeps_trying_the_native_window():
    """판정 자체가 터지면(레지스트리 모듈 이상) 예전처럼 창을 시도한다 — 창 생성 실패 폴백은 그대로 남아 있다."""
    class Broken:
        HKEY_CURRENT_USER = HKEY_LOCAL_MACHINE = None

        def OpenKey(self, *a):
            raise RuntimeError("registry exploded")

    assert webview2.webview2_available(winreg_module=Broken(), machine="AMD64", environ={}) is True
