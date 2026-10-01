# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_panel_window.py
# 이미 떠 있는 관리 패널 창 찾기·앞으로 가져오기(Core/runtime/panel_window.py, 보고서 D11) — user32는 대역으로만 본다.
# 진입점(openmascotai.focus_panel_window)이 한·영 창 제목을 넘겨 부른다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.runtime import panel_window

TITLES = ("OpenMascotAI — 관리 패널", "OpenMascotAI — Control Panel")


class _FakeUser32:
    """FindWindowW·IsIconic·ShowWindow·SetForegroundWindow 대역 — 제목 → 창 핸들."""

    def __init__(self, windows: dict, iconic=False):
        self.windows, self.iconic, self.calls = windows, iconic, []

    def FindWindowW(self, cls, title):
        return self.windows.get(title, 0)

    def IsIconic(self, hwnd):
        return self.iconic

    def ShowWindow(self, hwnd, cmd):
        self.calls.append(("show", hwnd, cmd))
        return 1

    def SetForegroundWindow(self, hwnd):
        self.calls.append(("front", hwnd))
        return 1


def test_focus_window_finds_either_title_and_restores_it():
    user32 = _FakeUser32({TITLES[1]: 77}, iconic=True)
    assert panel_window.focus_window(TITLES, user32=user32) is True
    assert ("front", 77) in user32.calls
    assert ("show", 77, 9) in user32.calls             # 최소화돼 있으면 SW_RESTORE


def test_focus_window_false_when_no_window():
    assert panel_window.focus_window(TITLES, user32=_FakeUser32({})) is False


def test_focus_window_never_raises():
    """창 API가 터져도 False — 호출자는 기본 브라우저로 연다."""
    class Broken:
        def FindWindowW(self, *a):
            raise OSError("user32 exploded")

    assert panel_window.focus_window(TITLES, user32=Broken()) is False
