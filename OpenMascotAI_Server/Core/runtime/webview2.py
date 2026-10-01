# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/webview2.py
# WebView2 런타임 판정(조사 A8 #15) — pywebview 6.2.1(winforms)은 WebView2가 없으면 IE(mshtml)로 떨어지는데 관리 패널 웹 UI는
# ES 모듈이라 빈 패널이 된다. 진입점(openmascotai.webview2_available)이 창을 만들기 전에 이 판정으로 기본 브라우저를 고른다.
# 판정 기준은 pywebview의 winforms._is_chromium과 같다(.NET 4.6.2 이상 + EdgeUpdate 키 pv 주 버전 86 이상) — 실제 렌더러
# 선택과 어긋나지 않게. 표준 라이브러리(winreg)만 쓴다.
# EN: WebView2 runtime detection mirroring pywebview 6.2.1's winforms._is_chromium (.NET 4.6.2+ and an EdgeUpdate client
#     key with pv major >= 86). openmascotai.py opens the panel in the default browser instead of a native window when
#     pywebview would fall back to MSHTML, which cannot run the ES-module web UI. Stdlib only.
# ──────────────────────────────────────────────────────────────────────────────
import os
import platform

# WebView2 판정 — pywebview 6.2.1(webview/platforms/winforms.py _is_chromium)과 같은 기준이어야 실제 렌더러 선택과 맞는다:
# .NET 4.6.2(Release 394802) 이상이고, 아래 키(런타임·베타·개발·카나리) 중 하나의 pv 주 버전이 86 이상.
WEBVIEW2_CLIENT_KEYS = (
    "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",   # WebView2 런타임
    "{2CD8A007-E189-409D-A2C8-9AF4EF3C72AA}",   # 베타
    "{0D50BFEC-CD6A-4F9A-964C-C7416E3ACB10}",   # 개발
    "{65C35B14-6C1D-4122-AC46-7148CC9D6497}",   # 카나리
)
WEBVIEW2_MIN_MAJOR = 86
DOTNET_462_RELEASE = 394802
DOTNET_KEY = r"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"


def _read_reg_value(reg, hive, path: str, name: str):
    """레지스트리 값 하나(문자열) — 키나 값이 없으면 None. 그 밖의 오류는 호출자에게 올린다."""
    try:
        key = reg.OpenKey(hive, path)
    except OSError:
        return None
    try:
        value, _type = reg.QueryValueEx(key, name)
        return str(value)
    except OSError:
        return None
    finally:
        reg.CloseKey(key)


def _edge_update_paths(reg, key: str, x86: bool):
    """WebView2 버전(pv)이 적히는 위치 — pywebview와 같은 순서(사용자 → 시스템)·같은 경로(64비트 시스템은 WOW6432Node)."""
    yield reg.HKEY_CURRENT_USER, rf"SOFTWARE\Microsoft\EdgeUpdate\Clients\{key}"
    machine_path = (rf"SOFTWARE\Microsoft\EdgeUpdate\Clients\{key}" if x86
                    else rf"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{key}")
    yield reg.HKEY_LOCAL_MACHINE, machine_path


def webview2_available(winreg_module=None, machine: str | None = None, environ=None) -> bool:
    """pywebview가 이 PC에서 WebView2(Edge Chromium)로 창을 그릴지 — 아니면 IE(mshtml)로 떨어진다(조사 A8 #15).

    판정 기준은 pywebview 6.2.1 winforms._is_chromium과 같다(.NET 4.6.2 이상 + EdgeUpdate 키 pv 주 버전 86 이상).
    PYWEBVIEW_GUI=mshtml이면 False, cef·qt면 mshtml을 쓰지 않으므로 True. Windows가 아니면 True(다른 렌더러).
    pv를 숫자로 못 읽으면 pywebview도 mshtml로 떨어지므로 False. 판정 자체가 예상 밖 오류로 터지면 True — 예전처럼 창을
    시도하고, 창 생성 실패 시의 브라우저 폴백(openmascotai.try_native_window)이 그대로 받친다.
    winreg_module·machine·environ은 테스트 대역용.
    """
    env = os.environ if environ is None else environ
    forced = str(env.get("PYWEBVIEW_GUI", "")).lower()
    if forced == "mshtml":
        return False
    if forced in ("cef", "qt"):
        return True
    if winreg_module is None and os.name != "nt":
        return True
    try:
        reg = winreg_module
        if reg is None:
            import winreg as reg
        release = _read_reg_value(reg, reg.HKEY_LOCAL_MACHINE, DOTNET_KEY, "Release")
        if release is None or int(release) < DOTNET_462_RELEASE:
            return False
        x86 = (machine if machine is not None else platform.machine()) == "x86"
        for key in WEBVIEW2_CLIENT_KEYS:
            for hive, path in _edge_update_paths(reg, key, x86):
                build = _read_reg_value(reg, hive, path, "pv") or "0"
                if int(build.split(".")[0]) >= WEBVIEW2_MIN_MAJOR:   # pywebview처럼 주 버전만 본다
                    return True
        return False
    except ValueError:
        return False
    except Exception:
        return True
