# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/panel_window.py
# 이미 떠 있는 관리 패널 창을 앞으로 가져오기(보고서 D11) — 제목으로 네이티브 창(pywebview WinForms)을 찾아 최소화를 풀고
# 전면으로 올린다. 진입점(openmascotai.focus_panel_window)이 한·영 창 제목을 넘겨 부르고, 못 찾으면 기본 브라우저로 연다.
# Windows 전용(user32, ctypes) — 다른 OS나 어떤 실패에서도 예외 없이 False.
# EN: Brings an already running control-panel window to the front by title (FindWindowW / ShowWindow / SetForegroundWindow).
#     Called by openmascotai.focus_panel_window with both window titles; Windows only, never raises.
# ──────────────────────────────────────────────────────────────────────────────
import os

SW_RESTORE = 9              # ShowWindow — 최소화된 창을 원래 크기로


def _load_user32():
    """창 찾기·앞으로 가져오기에 쓰는 user32 — 인자·반환 형을 이 모듈 안에서만 지정한다."""
    import ctypes
    from ctypes import wintypes
    user32 = ctypes.WinDLL("user32", use_last_error=True)
    user32.FindWindowW.argtypes = (wintypes.LPCWSTR, wintypes.LPCWSTR)
    user32.FindWindowW.restype = wintypes.HWND
    user32.IsIconic.argtypes = (wintypes.HWND,)
    user32.IsIconic.restype = wintypes.BOOL
    user32.ShowWindow.argtypes = (wintypes.HWND, ctypes.c_int)
    user32.ShowWindow.restype = wintypes.BOOL
    user32.SetForegroundWindow.argtypes = (wintypes.HWND,)
    user32.SetForegroundWindow.restype = wintypes.BOOL
    return user32


def focus_window(titles, user32=None) -> bool:
    """제목이 titles 중 하나인 네이티브 창을 찾아 앞으로 가져온다. 찾았으면 True(Windows 전용).

    최소화돼 있으면 원래 크기로 되돌린다. Windows가 전면 전환을 막으면 작업표시줄 단추만 깜박이지만 창은 있으므로 True —
    브라우저를 겹쳐 열지 않는다. user32는 테스트 대역용(기본은 실제 user32).
    """
    try:
        if user32 is None:
            if os.name != "nt":
                return False
            user32 = _load_user32()
        for title in titles:
            hwnd = user32.FindWindowW(None, title)
            if not hwnd:
                continue
            if user32.IsIconic(hwnd):
                user32.ShowWindow(hwnd, SW_RESTORE)
            user32.SetForegroundWindow(hwnd)
            return True
    except Exception:
        pass
    return False
