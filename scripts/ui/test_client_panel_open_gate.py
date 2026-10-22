# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_client_panel_open_gate.py
# 캐릭터 앱의 [관리 패널 열기]와 배경 찾기의 갈림(C3 검토 후속 I1)을 캐릭터 앱 원문에서 지킨다(C4a 검토 후속 — 그 고침을 지키는 테스트가 없었다):
#  ① 열기를 시작하는 곳은 시작 화면(Intro/IntroFlowController.OnCauseAction)과 설정 창 도우미(GUI/SettingsUi/RuntimeRows.OpenPanel — 서버 연결 탭·캐릭터 탭
#    줄이 부른다) 둘뿐이고 둘 다 열기 중 표시(ControlPanelFinder.Opening)만 보고 막는다. 찾는 중 표시(ControlPanelFinder.Busy)는 배경 찾기(Locate)를 띄우는
#    줄에서만 쓴다 — 배경 찾기 중에 누른 것을 버리지 않는다.
#  ② ControlPanelFinder.Open은 시작하자마자 열기 표시를 잡고(HoldOpen) 끝나는 모든 길(done을 부르기 전·yield break 전·메서드 끝)에서 놓는다(s_open.Release) —
#    줄 차례로 '잡음 → 놓음'을 따라간다(가지가 늘어 이 읽기가 맞지 않게 되면 이 테스트가 먼저 깨진다 — 그때 판정을 다시 본다).
#  ③ 찾기(LocateCore)는 done을 부르기 전에 찾는 중 표시를 놓고, 중간에 빠져나가지 않는다(yield break 없음).
# 캐릭터 앱 원문은 읽기만 한다. 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q -p no:cacheprovider
# EN: Source checks that keep the control-panel open/busy split — open buttons wait only for Opening, background lookups use Busy,
#     every exit of ControlPanelFinder.Open releases the open lease and LocateCore releases Busy before reporting.
# ──────────────────────────────────────────────────────────────────────────────
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI"
FINDER = SCRIPTS / "Server/ControlPanelFinder.cs"
STRING = re.compile(r'"(?:[^"\\]|\\.)*"')


def _code(line: str) -> str:
    """글 리터럴을 비우고 // 주석을 뗀 코드 부분."""
    return STRING.sub('""', line).split("//")[0]


def _method(src: str, signature: str) -> list[str]:
    """signature가 든 줄부터 그 메서드의 닫는 중괄호까지(코드 부분의 중괄호 짝으로) — 코드 부분 줄 목록."""
    lines = [_code(ln) for ln in src.split("\n")]
    start = next((i for i, ln in enumerate(lines) if signature in ln), None)
    assert start is not None, signature + " 를 찾지 못했다"
    depth, opened, body = 0, False, []
    for ln in lines[start:]:
        body.append(ln)
        depth += ln.count("{") - ln.count("}")
        opened = opened or "{" in ln
        if opened and depth == 0:
            return body
    raise AssertionError(signature + " 의 끝을 찾지 못했다")


def test_open_buttons_wait_only_for_an_open_in_progress():
    starters = set()
    for path in SCRIPTS.rglob("*.cs"):
        lines = [_code(ln) for ln in path.read_text(encoding="utf-8-sig").split("\n")]
        rel = path.relative_to(SCRIPTS).as_posix()
        for i, ln in enumerate(lines):
            if "ControlPanelFinder.Open(" in ln:
                starters.add(rel)
            if "ControlPanelFinder.Busy" in ln:
                ahead = "\n".join(lines[i:i + 4])
                assert "ControlPanelFinder.Locate(" in ahead, f"{rel}:{i + 1} — Busy는 배경 찾기에만 쓴다(열기 버튼은 Opening만 본다)"
    assert starters == {"GUI/SettingsUi/RuntimeRows.cs", "Intro/IntroFlowController.cs"}, \
        f"[관리 패널 열기]를 시작하는 곳이 바뀌었다: {sorted(starters)} — 새 곳도 Opening만 보고 막는지 본 뒤 이 목록을 고친다"
    gates = {
        "Intro/IntroFlowController.cs": ("private void OnCauseAction()", "OpenPanelFromIntro"),
        "GUI/SettingsUi/RuntimeRows.cs": ("public static bool OpenPanel(", "ControlPanelFinder.Open("),
    }
    for rel, (signature, starts) in gates.items():
        body = "\n".join(_method((SCRIPTS / rel).read_text(encoding="utf-8-sig"), signature))
        assert "ControlPanelFinder.Opening" in body and starts in body, rel + " — 열기 버튼은 열기 중 표시(Opening)를 보고 막는다"
        assert "ControlPanelFinder.Busy" not in body, rel + " — 열기 버튼은 배경 찾기(Busy) 때문에 막지 않는다(C3 검토 후속 I1)"


def test_every_exit_of_open_releases_the_open_lease():
    body = _method(FINDER.read_text(encoding="utf-8-sig"), "public static IEnumerator Open(")
    held, exits = False, 0
    for n, ln in enumerate(body[1:], 2):
        if "HoldOpen()" in ln or ("LocateCore(" in ln and "forOpen: true" in ln):
            held = True
        if "s_open.Release()" in ln:
            held = False
        if "done?.Invoke(" in ln or "yield break" in ln:
            assert not held, f"Open의 {n}번째 줄 — 열기 표시를 놓기 전에 끝난다: {ln.strip()}"
            exits += 1
    assert not held, "Open이 열기 표시를 잡은 채 끝난다"
    assert exits >= 5, "창을 찾음·브라우저로 엶·꺼져 있음 — 세 길의 끝을 모두 읽지 못했다"


def test_lookup_releases_its_busy_flag_before_reporting():
    body = _method(FINDER.read_text(encoding="utf-8-sig"), "static IEnumerator LocateCore(")
    release = next((i for i, ln in enumerate(body) if "s_lookup.Release()" in ln), None)
    done = next((i for i, ln in enumerate(body) if "done?.Invoke(" in ln), None)
    assert release is not None and done is not None and release < done, "찾기는 done을 부르기 전에 찾는 중 표시를 놓는다"
    assert not any("yield break" in ln for ln in body), "찾기가 중간에 빠져나가면 찾는 중 표시가 남는다"
