# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_client_panel_contract.py
# 캐릭터 앱이 관리 패널을 찾고 읽는 계약(스펙 docs/superpowers/specs/2026-10-16-character-app-ui-design.md §8-4·§13)이 서버 원문과 같은지 — 캐릭터 앱
# Intro/Model/ControlPanelState.cs의 창 제목·주소·포트 대역·확인 시간·상태 경로·아는 overall 낱말을 서버 openmascotai.py(WINDOW_TITLE·WINDOW_TITLE_EN·
# MANAGER_HOST·MANAGER_PORT_START·MANAGER_PORT_COUNT·PANEL_PROBE_TIMEOUT·verify_manager)·Core/runtime/origin_guard.py(PANEL_PORTS)·감독자
# Core/manager/supervisor*.py(overall 값)와 대조한다. 서버 쪽을 바꾸면 이 테스트가 캐릭터 앱도 보게 한다(서버 파일은 읽기만 한다).
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q -p no:cacheprovider
# EN: Cross-checks the character app's control-panel finder contract against the server sources (read-only).
# ──────────────────────────────────────────────────────────────────────────────
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CLIENT = ROOT / "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Intro/Model/ControlPanelState.cs"
LAUNCHER = ROOT / "OpenMascotAI_Server/openmascotai.py"
ORIGIN_GUARD = ROOT / "OpenMascotAI_Server/Core/runtime/origin_guard.py"
SUPERVISOR_DIR = ROOT / "OpenMascotAI_Server/Core/manager"


def _cs_const(src: str, name: str) -> str:
    m = re.search(r"\bconst\s+(?:string|int)\s+" + name + r"\s*=\s*(\"[^\"]*\"|\d+)\s*;", src)
    assert m, name + " 상수를 ControlPanelState.cs에서 찾지 못했다"
    return m.group(1).strip('"')


def _py_const(src: str, name: str) -> str:
    m = re.search(r"(?m)^" + name + r"\s*=\s*(\"[^\"]*\"|[\d.]+)", src)
    assert m, name + " 상수를 openmascotai.py에서 찾지 못했다"
    return m.group(1).strip('"')


def test_window_titles_address_ports_and_timeout_match_the_launcher():
    cs = CLIENT.read_text(encoding="utf-8")
    py = LAUNCHER.read_text(encoding="utf-8")
    assert _cs_const(cs, "WindowTitleKo") == _py_const(py, "WINDOW_TITLE")
    assert _cs_const(cs, "WindowTitleEn") == _py_const(py, "WINDOW_TITLE_EN")
    assert _cs_const(cs, "Host") == _py_const(py, "MANAGER_HOST")
    assert int(_cs_const(cs, "PortStart")) == int(_py_const(py, "MANAGER_PORT_START"))
    assert int(_cs_const(cs, "PortCount")) == int(_py_const(py, "MANAGER_PORT_COUNT"))
    assert float(_cs_const(cs, "ProbeTimeoutSec")) == float(_py_const(py, "PANEL_PROBE_TIMEOUT"))
    # 관리 패널 계약(verify_manager) — /api/state 200 + 최상위 status·downloads
    assert _cs_const(cs, "StatePath") == "/api/state" and 'f"{url}/api/state"' in py
    assert re.search(r'\{"status",\s*"downloads"\}\s*<=\s*set\(r\.json\(\)\)', py), \
        "verify_manager의 계약 칸이 바뀌었다 — ControlPanelState.TryParse도 본다"


def test_port_range_matches_the_origin_guard():
    cs = CLIENT.read_text(encoding="utf-8")
    start, count = int(_cs_const(cs, "PortStart")), int(_cs_const(cs, "PortCount"))
    m = re.search(r"(?m)^PANEL_PORTS\s*=\s*range\((\d+),\s*(\d+)\)", ORIGIN_GUARD.read_text(encoding="utf-8"))
    assert m, "origin_guard.PANEL_PORTS 정의를 찾지 못했다"
    assert (int(m.group(1)), int(m.group(2))) == (start, start + count)


def test_known_overall_words_cover_every_supervisor_overall():
    cs = CLIENT.read_text(encoding="utf-8")
    block = re.search(r"KnownOverall\s*=\s*\{([^}]*)\}", cs)
    assert block, "KnownOverall 표를 찾지 못했다"
    words = set(re.findall(r'"([^"]+)"', block.group(1)))
    if "FailedOverall" in block.group(1):
        words.add(_cs_const(cs, "FailedOverall"))
    emitted = set()
    for path in SUPERVISOR_DIR.glob("supervisor*.py"):
        emitted |= set(re.findall(r'_set_overall(?:_quiet)?\((?:ui_str\()?"([^"]+)"', path.read_text(encoding="utf-8")))
    assert emitted, "감독자 소스에서 overall 값을 찾지 못했다"
    assert emitted <= words, ("캐릭터 앱이 모르는 overall 낱말 — ControlPanelState.KnownOverall·Classify를 본다: "
                              + ", ".join(sorted(emitted - words)))
