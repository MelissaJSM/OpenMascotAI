# ──────────────────────────────────────────────────────────────────────────────
# tests/test_asr_launch.py
# supervisor의 ASR llama-server 상시 인스턴스 기동 — build_asr_args 순수 함수와
# _start_asr(끄기 생략/모델 검증/GPU env), 기동 전 포트 검사의 ASR 포트 포함 여부.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
import sys

import Core.runtime.server_config as server_config
from Core.LlamaCpp import backends
from Core.LlamaCpp.backend_select import BackendDecision
from Core.LlamaCpp.binaries import ServerBinary
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor
from Core.manager.supervisor_launch import build_asr_args


def test_build_asr_args(monkeypatch):
    monkeypatch.setattr(server_config.PORTS, "ASR_PORT", 3983)
    args = build_asr_args(
        model_path="C:/m/Qwen3-ASR-0.6B-Q8_0.gguf",
        mmproj_path="C:/m/mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")
    assert args == [
        "-m", "C:/m/Qwen3-ASR-0.6B-Q8_0.gguf",
        "--mmproj", "C:/m/mmproj-Qwen3-ASR-0.6B-Q8_0.gguf",
        "--host", "127.0.0.1", "--port", "3983",
        "-c", "2048", "-np", "1",
    ]


def test_build_asr_args_appends_the_api_key_when_given(monkeypatch):
    """ASR llama-server도 LLM처럼 기동마다 만든 키를 --api-key로 받는다(보안 부록 S9)."""
    monkeypatch.setattr(server_config.PORTS, "ASR_PORT", 3983)
    args = build_asr_args(model_path="m.gguf", mmproj_path="mm.gguf", api_key="abc")
    assert args[-2:] == ["--api-key", "abc"]
    assert args[:-2] == build_asr_args(model_path="m.gguf", mmproj_path="mm.gguf")


def test_asr_key_env_name_is_the_same_for_supervisor_and_client():
    import Core.speech.asr as asr_core
    from Core.manager import supervisor_launch
    assert supervisor_launch.ASR_KEY_ENV == asr_core.KEY_ENV == "ASR_API_KEY"


# ── _start_asr 헬퍼 ──────────────────────────────────────────────


def _make_sup():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return Supervisor(bus, workdir=".")


def _no_port_cleanup(monkeypatch):
    """실포트 정리를 막는다 — 개발 PC에서 돌고 있는 무관한 프로세스를 죽이지 않게."""
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: True)


def _capture_spawn(sup, monkeypatch):
    """_spawn을 가로채 (name, program, args, cwd, env)를 기록한다 — 실제 자식 없음."""
    calls: list[dict] = []

    async def fake_spawn(name, program, args, cwd, env):
        calls.append({"name": name, "program": program, "args": list(args),
                      "cwd": cwd, "env": env})
        return True

    monkeypatch.setattr(sup, "_spawn", fake_spawn)
    return calls


def _stub_decision(sup, env=None):
    """LLM 기동이 남긴 백엔드 결정을 대신 심는다 — ASR은 이 결정의 바이너리·가시성 규칙을
    그대로 재사용한다(스펙 2026-09-07 §4-4). 여기서는 Vulkan 결정으로 고정한다."""
    binary = ServerBinary(exe_path="X:/bin/llama-server.exe", bin_dir="X:/bin",
                          env=dict(env or {}), backend=backends.VULKAN)
    sup.llm_backend_decision = BackendDecision(backends.VULKAN, binary, "설정")
    sup._llm_gpus = []
    return binary


def _make_asr_models(tmp_path, monkeypatch, model="0.6b"):
    """DOWNLOAD_DIR를 tmp로 돌리고 ASR 모델/mmproj 파일을 실제로 만들어 둔다."""
    import Core.speech.asr as asr_core
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", str(tmp_path))
    model_path, mmproj_path = asr_core.model_paths(model)
    os.makedirs(os.path.dirname(model_path), exist_ok=True)
    for p in (model_path, mmproj_path):
        with open(p, "wb") as f:
            f.write(b"gguf")
    return model_path, mmproj_path


def test_start_asr_skips_process_when_disabled(monkeypatch):
    """ASR 끔이면 프로세스를 아예 띄우지 않고 상태를 'disabled'로 둔다 (TTS와 대칭)."""
    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
        sup = _make_sup()
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_asr({}) is True
        assert calls == [], "ASR 비활성화 상태에서 ASR 프로세스가 기동되었습니다"
        assert sup.snapshot()["asr"] == "disabled"
    asyncio.run(run())


def test_start_asr_spawns_llama_server_with_smoke_args(tmp_path, monkeypatch):
    """ASR 켬이면 LLM과 같은 프리빌드 llama-server를 스모크 실측 인자 조합으로 띄운다."""
    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        model_path, mmproj_path = _make_asr_models(tmp_path, monkeypatch)
        sup = _make_sup()
        _stub_decision(sup)
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_asr({}) is True
        assert len(calls) == 1
        assert calls[0]["name"] == "asr"
        assert calls[0]["program"] == "X:/bin/llama-server.exe"
        assert calls[0]["cwd"] == "X:/bin"
        args = calls[0]["args"]
        key = args[args.index("--api-key") + 1]
        assert len(key) == 64, "기동마다 secrets.token_hex(32)로 만든 키"
        assert args == build_asr_args(model_path=model_path, mmproj_path=mmproj_path, api_key=key)
        assert "ASR_API_KEY" not in calls[0]["env"], "ASR 서버는 키를 인자로만 받는다"
        assert sup.snapshot()["asr"] == "booting"
    asyncio.run(run())


def test_start_asr_makes_a_new_key_each_start_and_masks_it_in_the_log(tmp_path, monkeypatch):
    import logging

    class _Catcher(logging.Handler):
        def __init__(self):
            super().__init__(level=logging.DEBUG)
            self.msgs: list[str] = []

        def emit(self, record):
            self.msgs.append(record.getMessage())

    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        _make_asr_models(tmp_path, monkeypatch)
        sup = _make_sup()
        _stub_decision(sup)
        calls = _capture_spawn(sup, monkeypatch)
        lg = logging.getLogger("system.server_control.launch")
        handler = _Catcher()
        prev_level = lg.level
        lg.addHandler(handler)
        lg.setLevel(logging.DEBUG)          # INFO 기동 줄까지 받는다(다른 테스트가 로거 수준을 올려 둘 수 있다)
        try:
            assert await sup._start_asr({}) is True
            assert await sup._start_asr({}) is True
        finally:
            lg.removeHandler(handler)
            lg.setLevel(prev_level)
        keys = [c["args"][c["args"].index("--api-key") + 1] for c in calls]
        assert keys[0] != keys[1]
        started = [m for m in handler.msgs if m.startswith("ASR 시작")]
        assert len(started) == 2 and all("****" in m for m in started)
        assert not any(k in m for k in keys for m in handler.msgs), "로그에 ASR 키 원문이 남았다"
    asyncio.run(run())


def test_start_asr_gpu_env_isolated_from_base(tmp_path, monkeypatch):
    """GPU 지정 시 GGML_VK_VISIBLE_DEVICES는 ASR 자식 env 사본에만 들어가고
    호출자가 넘긴 기본 env는 오염되지 않는다 (LLM env 재사용 금지 계약)."""
    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", 1)
        _make_asr_models(tmp_path, monkeypatch)
        sup = _make_sup()
        _stub_decision(sup, env={"LD_LIBRARY_PATH": "X:/bin"})
        calls = _capture_spawn(sup, monkeypatch)

        env_base: dict = {}
        assert await sup._start_asr(env_base) is True
        assert calls[0]["env"]["GGML_VK_VISIBLE_DEVICES"] == "1"
        assert calls[0]["env"]["LD_LIBRARY_PATH"].startswith("X:/bin")
        assert env_base == {}, "호출자의 기본 env가 오염되었습니다"
    asyncio.run(run())


def test_start_asr_no_gpu_env_when_auto(tmp_path, monkeypatch):
    """자동 선택(-1)이면 GGML_VK_VISIBLE_DEVICES를 넣지 않는다."""
    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        _make_asr_models(tmp_path, monkeypatch)
        sup = _make_sup()
        _stub_decision(sup)
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_asr({}) is True
        assert "GGML_VK_VISIBLE_DEVICES" not in calls[0]["env"]
    asyncio.run(run())


def test_start_asr_missing_model_aborts_with_diagnosis(tmp_path, monkeypatch):
    """모델 파일이 없으면 [진단] 블록을 남기고 기동 없이 '오류 발생'으로 끝난다."""
    import logging

    class _Catcher(logging.Handler):
        def __init__(self):
            super().__init__(level=logging.DEBUG)
            self.msgs: list[str] = []

        def emit(self, record):
            self.msgs.append(record.getMessage())

    async def run():
        _no_port_cleanup(monkeypatch)     # 실패 시 teardown이 돌므로 실포트 정리를 막는다
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config, "DOWNLOAD_DIR", str(tmp_path))  # 빈 폴더
        sup = _make_sup()
        _stub_decision(sup)
        calls = _capture_spawn(sup, monkeypatch)

        lg = logging.getLogger("system.server_control")     # 진단 줄은 감독자 코어 로거 — 기동 로거(.launch)의 부모
        handler = _Catcher()
        lg.addHandler(handler)
        try:
            assert await sup._start_asr({}) is False
        finally:
            lg.removeHandler(handler)

        assert calls == [], "모델 없음인데 ASR 프로세스가 기동되었습니다"
        assert any("[진단] 자세히: 음성인식 모델 파일 없음" in m for m in handler.msgs)
        assert any("[진단] 해결:" in m and "다운로드" in m for m in handler.msgs)
        assert sup.snapshot()["diagnosis"]["code"] == "asr_model_missing"
        snap = sup.snapshot()
        assert snap["overall"] == "오류 발생"
        assert snap["asr"] == "error" and snap["error_hint"] is True
    asyncio.run(run())


def test_start_asr_missing_mmproj_names_the_missing_file(tmp_path, monkeypatch):
    """모델 GGUF는 있고 mmproj만 없으면 — 진단의 자세히에 빠진 그 파일(mmproj) 경로를 싣는다(있는 모델 파일이 아니라)."""
    async def run():
        _no_port_cleanup(monkeypatch)     # 실패 시 teardown이 돌므로 실포트 정리를 막는다
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_MODEL", "0.6b")
        model_path, mmproj_path = _make_asr_models(tmp_path, monkeypatch)
        os.remove(mmproj_path)
        sup = _make_sup()
        _stub_decision(sup)
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_asr({}) is False
        assert calls == [], "mmproj 없음인데 ASR 프로세스가 기동되었습니다"
        return sup.snapshot()["diagnosis"], model_path, mmproj_path

    diag, model_path, mmproj_path = asyncio.run(run())
    assert diag["code"] == "asr_model_missing"
    assert mmproj_path in diag["detail"] and model_path not in diag["detail"]


def test_start_asr_model_failure_tears_down_siblings(tmp_path, monkeypatch):
    """ASR 검증 실패(모델 없음)가 이미 떠 있는 형제(LLM 등)를 고아로 남기지 않는다.

    ASR은 LLM/TTS가 이미 산 뒤에 검증 실패가 날 수 있는 첫 서비스다 — _start_locked의
    "하나라도 실패하면 그 안에서 정리까지 끝내고 중단" 계약이 여기서도 지켜져야 한다.
    """
    async def run():
        _no_port_cleanup(monkeypatch)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config, "DOWNLOAD_DIR", str(tmp_path))  # 빈 폴더
        sup = _make_sup()
        _stub_decision(sup)
        assert await sup._spawn("llm", sys.executable,
                                ["-c", "import time; time.sleep(60)"], ".", None)
        assert sup.procs["llm"].alive

        assert await asyncio.wait_for(sup._start_asr({}), timeout=20) is False
        assert not sup.procs["llm"].alive, "ASR 검증 실패가 형제 LLM을 고아로 남겼습니다"
        assert sup.snapshot()["overall"] == "오류 발생"
    asyncio.run(run())


# ── 기동 전 포트 검사 ────────────────────────────────────────────


def _port_stubs(monkeypatch, *, free: bool, can_free: bool = True):
    checked: list[int] = []
    freed: list[int] = []

    def fake_is_port_free(host, port):
        checked.append(port)
        return free

    def fake_force_free_port(port, retries=2):
        freed.append(port)
        return can_free

    monkeypatch.setattr("Core.manager.supervisor_launch.is_port_free", fake_is_port_free)
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", fake_force_free_port)
    return checked, freed


def test_startup_port_check_includes_asr_port_when_enabled(monkeypatch):
    """ASR 켬이면 ASR 포트도 기동 전 검사·확보 대상이다."""
    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        checked, freed = _port_stubs(monkeypatch, free=False, can_free=True)
        sup = _make_sup()

        assert sup._check_and_free_startup_ports() is True
        assert server_config.PORTS.ASR_PORT in checked, "ASR_PORT가 검사 대상에서 빠졌습니다"
        assert server_config.PORTS.ASR_PORT in freed
    asyncio.run(run())


def test_startup_port_check_skips_asr_port_when_disabled(monkeypatch):
    """ASR 끔이면 ASR 포트를 검사하지 않는다 — 쓰지도 않을 포트를 점유한
    무관한 프로세스를 강제 종료해서는 안 된다 (TTS와 같은 이유)."""
    async def run():
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
        checked, freed = _port_stubs(monkeypatch, free=False, can_free=True)
        sup = _make_sup()

        assert sup._check_and_free_startup_ports() is True
        assert server_config.PORTS.ASR_PORT not in checked
        assert server_config.PORTS.ASR_PORT not in freed, "ASR 끔인데 ASR 포트 점유 프로세스를 죽였습니다"
    asyncio.run(run())
