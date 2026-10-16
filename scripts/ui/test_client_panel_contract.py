# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_client_panel_contract.py
# 캐릭터 앱이 관리 패널을 찾고 읽는 계약(스펙 docs/superpowers/specs/2026-10-16-character-app-ui-design.md §8-4·§13)이 서버 원문과 같은지 — 캐릭터 앱
# Intro/Model/ControlPanelState.cs의 창 제목·주소·포트 대역·확인 시간·상태 경로·아는 overall 낱말을 서버 openmascotai.py(WINDOW_TITLE·WINDOW_TITLE_EN·
# MANAGER_HOST·MANAGER_PORT_START·MANAGER_PORT_COUNT·PANEL_PROBE_TIMEOUT·verify_manager)·Core/runtime/origin_guard.py(PANEL_PORTS)·감독자
# Core/manager/supervisor*.py(overall 값)와 대조한다. 판정이 읽는 status 칸(overall·in·llm·tts·asr·running·error_hint·diagnosis)이 감독자 스냅샷(snapshot())에
# 있는지, 판정이 견주는 램프 낱말(running(ready)·booting·error)을 감독자가 내는지도 본다(C3 검토 후속 M7). 서버 쪽을 바꾸면 이 테스트가 캐릭터 앱도 보게 한다
# (서버 파일은 읽기만 한다).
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


def _client_status_keys(cs: str) -> set:
    """ControlPanelState.TryParse가 status(감독자 스냅샷)에서 읽는 칸 이름."""
    body = re.search(r"public static bool TryParse\(.*?\n        \}", cs, re.S)
    assert body, "ControlPanelState.TryParse를 찾지 못했다"
    keys = set(re.findall(r'(?:StringOf|BoolOf)\(s,\s*"([^"]+)"\)', body.group(0)))
    keys |= set(re.findall(r's\.TryGetValue\("([^"]+)"', body.group(0)))
    return keys


def test_status_keys_the_client_reads_are_in_the_supervisor_snapshot():
    keys = _client_status_keys(CLIENT.read_text(encoding="utf-8"))
    assert {"overall", "in", "llm", "tts", "asr", "running", "error_hint", "diagnosis"} <= keys, keys
    src = (SUPERVISOR_DIR / "supervisor.py").read_text(encoding="utf-8")
    snap = re.search(r"def snapshot\(self\)[^\n]*\n(.*?)\n    def ", src, re.S)
    assert snap, "감독자 snapshot()을 찾지 못했다"
    emitted = set(re.findall(r'"([a-z_]+)":', snap.group(1)))
    if "**self._service" in snap.group(1):   # 서비스별 램프 칸은 _service 사전째 펼친다
        service = re.search(r"self\._service\s*=\s*\{([^}]*)\}", src)
        assert service, "감독자 _service 초기값을 찾지 못했다"
        emitted |= set(re.findall(r'"([a-z_]+)":', service.group(1)))
    assert keys <= emitted, "캐릭터 앱이 읽는 status 칸이 감독자 스냅샷에 없다: " + ", ".join(sorted(keys - emitted))


def test_lamp_words_the_client_compares_are_emitted_by_the_supervisor():
    cs = CLIENT.read_text(encoding="utf-8")
    rules = cs.split("// ── 작은 JSON 읽기")[0]   # 판정(Classify·Launching·IsProblem) — JSON 읽기의 "true"·"null"은 빼고
    overall = set(re.findall(r'"([^"]+)"', re.search(r"KnownOverall\s*=\s*\{([^}]*)\}", rules).group(1)))
    compared = set(re.findall(r'==\s*"([^"]+)"', rules)) - overall   # in·llm·tts·asr 램프 낱말(overall 낱말은 위 테스트가 본다)
    assert {"running(ready)", "booting", "error"} <= compared, compared
    emitted = set()
    for path in SUPERVISOR_DIR.glob("supervisor*.py"):
        text = path.read_text(encoding="utf-8")
        emitted |= set(re.findall(r'_set_service(?:_quiet)?\(\s*"\w+"\s*,\s*"([^"]+)"', text))
        emitted |= set(re.findall(r'self\._service\["\w+"\]\s*=\s*\(?"([^"]+)"', text))
    assert compared <= emitted, "캐릭터 앱이 견주는 램프 낱말을 감독자가 내지 않는다: " + ", ".join(sorted(compared - emitted))
