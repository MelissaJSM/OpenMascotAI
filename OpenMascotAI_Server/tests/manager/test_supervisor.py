import asyncio
import contextlib
import logging
import os
import sys
import time

import pytest

import Core.runtime.server_config as server_config
from Core.LlamaCpp.binaries import ServerBinary
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor


def _bus_with_loop():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return bus


def _no_port_cleanup(monkeypatch):
    """실포트 정리를 막는다 — 개발 PC에서 돌고 있는 무관한 프로세스를 죽이지 않게.

    force_free_port는 분할된 세 모듈(수퍼바이저 정지/프로세스 stop/기동 전 검사)이
    각자 import하므로 세 경로 모두 막아야 원래(단일 모듈 시절)와 같은 커버리지다."""
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: True)


def _set_tts_mode(monkeypatch, mode: int):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", mode)


SLEEPER = ["-c", "import time; time.sleep(60)"]


def test_managed_process_captures_output_and_exit():
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["main"]
        code = [sys.executable, "-c", "print('hello-out'); print('tail-no-nl', end='')"]
        await mp.spawn(code[0], code[1:], cwd=".", env=None)
        rc = await asyncio.wait_for(mp.wait(), timeout=15)
        assert rc == 0
        joined = "\n".join(mp.pipeline.recent)
        assert "hello-out" in joined and "tail-no-nl" in joined  # flush 동작 확인
    asyncio.run(run())


def test_managed_process_stop_terminates():
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        await mp.spawn(sys.executable, ["-c", "import time; time.sleep(60)"], cwd=".", env=None)
        assert mp.alive
        await asyncio.wait_for(mp.stop(port=0), timeout=15)   # port=0 → 포트 정리 생략
        assert not mp.alive
    asyncio.run(run())


def test_snapshot_initial_state():
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        snap = sup.snapshot()
        assert snap == {"overall": "stopped", "in": "stopped", "out": "stopped",
                        "llm": "stopped", "tts": "stopped", "asr": "stopped",
                        "audio": "stopped", "error_hint": False, "running": False,
                        "provider_mode": "local",
                        "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None}}
    asyncio.run(run())


def test_status_change_publishes_event():
    async def run():
        bus = _bus_with_loop()
        q = bus.subscribe()
        sup = Supervisor(bus, workdir=".")
        sup._set_overall("running(process)")
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev["type"] == "status" and ev["payload"]["overall"] == "running(process)"
    asyncio.run(run())


@pytest.mark.parametrize("tts_mode,tts_state", [(0, "disabled"), (1, "error")])
def test_unexpected_llm_exit_keeps_error_state(monkeypatch, tts_mode, tts_state):
    """LLM 비정상 종료 후 실제 stop()이 돌아도 오류 상태가 보존된다 (I1 계약)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        _set_tts_mode(monkeypatch, tts_mode)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)  # 끔 → disabled 표시
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        await mp.spawn(sys.executable, ["-c", "import sys; sys.exit(3)"], cwd=".", env=None)
        await asyncio.wait_for(mp.wait(), timeout=15)
        await asyncio.wait_for(sup._on_finished("llm", 3, attempt=sup._llm_attempt), timeout=20)
        assert sup.snapshot() == {
            "overall": "오류 발생", "in": "stopped", "out": "stopped",
            "llm": "error", "tts": tts_state, "asr": "disabled", "audio": "error",
            "error_hint": True, "running": False,
            "provider_mode": "local",
            "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None},
        }
    asyncio.run(run())


def test_drain_reentry_does_not_leak_cancel():
    """취소된 드레인이 끊어둔 리더를 뒤이은 stop()이 회수할 때 가짜 CancelledError 금지 (C1)."""
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        await mp.spawn(sys.executable, ["-c", "import time; time.sleep(60)"], cwd=".", env=None)

        # 드레인 A: EOF가 오지 않아 asyncio.wait에서 대기 중일 때 호출자가 취소된다.
        drain = asyncio.create_task(mp._drain_reader(timeout=5))
        await asyncio.sleep(0.2)
        drain.cancel()
        with pytest.raises(asyncio.CancelledError):
            await drain

        # 드레인 B(stop 경로)는 "이전 드레인이 끊어둔 태스크"의 취소를 삼켜야 한다.
        await asyncio.wait_for(mp.stop(port=0), timeout=15)
        assert not mp.alive
        assert mp._reader is None
    asyncio.run(run())


def test_stop_returns_when_reader_never_eofs():
    """손자 프로세스가 파이프를 물고 있어 EOF가 안 오는 리더도 상한 내 정리된다."""
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["tts"]
        await mp.spawn(sys.executable, ["-c", "import time; time.sleep(60)"], cwd=".", env=None)

        # 실제 리더를 EOF가 영원히 안 오는 태스크로 교체해 상황을 모사한다.
        mp._reader.cancel()
        await asyncio.sleep(0)
        started = asyncio.Event()

        async def never_eof():
            started.set()
            await asyncio.sleep(3600)

        mp._reader = asyncio.create_task(never_eof())
        await started.wait()

        t0 = time.monotonic()
        await asyncio.wait_for(mp.stop(port=0), timeout=15)
        assert time.monotonic() - t0 < 10
        assert not mp.alive
        assert mp._reader is None
    asyncio.run(run())


def test_spawn_failure_tears_down_siblings(monkeypatch):
    """기동 실패 시 이미 뜬 형제가 정리되고 오류 상태가 남는다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)   # 켬 → error 표시
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)
        assert sup.procs["llm"].alive

        ok = await asyncio.wait_for(
            sup._spawn("main", "___no_such_program___", [], ".", None), timeout=20)
        assert ok is False
        assert not sup.procs["llm"].alive
        assert sup.snapshot() == {
            "overall": "오류 발생", "in": "stopped", "out": "stopped",
            "llm": "error", "tts": "error", "asr": "error", "audio": "error",
            "error_hint": True, "running": False,
            "provider_mode": "local",
            "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None},
        }
    asyncio.run(run())


def test_respawn_ring_buffer_isolated():
    """같은 ManagedProcess를 재스폰해도 이전 세션 출력이 섞이지 않는다."""
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["main"]
        await mp.spawn(sys.executable, ["-c", "print('SESSION-ONE')"], cwd=".", env=None)
        await asyncio.wait_for(mp.wait(), timeout=15)
        assert any("SESSION-ONE" in line for line in mp.pipeline.recent)

        mp.pipeline.reset()
        await mp.spawn(sys.executable, ["-c", "print('SESSION-TWO')"], cwd=".", env=None)
        await asyncio.wait_for(mp.wait(), timeout=15)
        await asyncio.sleep(0.2)          # 남은 stale flush가 있다면 여기서 들어온다
        joined = "\n".join(mp.pipeline.recent)
        assert "SESSION-TWO" in joined and "SESSION-ONE" not in joined
    asyncio.run(run())


def test_orphan_watcher_does_not_teardown_new_session(monkeypatch):
    """Main만 크래시해 남은 구세대 감시자가 새 세션을 무너뜨리지 않는다 (재검토 3-1 시나리오 D).

    1세대에서 Main만 즉사하면 LLM 프로세스와 그 감시자가 고아로 남는다. 이어지는
    Start의 포트 정리가 고아 LLM을 죽이면 살아 있던 _watch("llm")가 발화하고,
    _handle_unexpected_exit가 락을 기다렸다가 방금 뜬 새 세션을 teardown했다.
    """
    async def run():
        _no_port_cleanup(monkeypatch)
        # 이 테스트의 관심사는 고아 감시자뿐이다 — ASR은 기동 대상에서 뺀다
        # (켜져 있으면 LLM 대역이 백엔드 결정을 남기지 않아 ASR 기동이 막힌다).
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        # ── 1세대: LLM은 오래 살고 Main만 즉사한다 ──
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)
        sup._set_overall("running(process)")
        assert await sup._spawn("main", sys.executable, ["-c", "import sys; sys.exit(1)"],
                                ".", None)
        for _ in range(200):
            if not sup.procs["main"].alive and sup.snapshot()["overall"] == "stopped":
                break
            await asyncio.sleep(0.05)
        assert sup.snapshot()["overall"] == "stopped"
        assert not sup.procs["main"].alive
        assert sup.procs["llm"].alive          # 고아 LLM과 그 감시자가 남았다

        # ── 2세대 기동: 실제 서버 대신 더미 프로세스를 띄운다 ──
        async def fake_llm(env, env_llm):
            return await sup._spawn("llm", sys.executable, SLEEPER, ".", None)

        async def fake_tts(env_tts, pyexe):
            sup._set_service("tts", "disabled")
            return True

        async def fake_main(env, pyexe):
            sup._set_overall("running(process)")
            return await sup._spawn("main", sys.executable, SLEEPER, ".", None)

        def fake_ports():
            # 기동 전 포트 정리가 고아 LLM을 죽이는 상황을 모사한다.
            orphan = sup.procs["llm"].proc
            if orphan is not None and orphan.returncode is None:
                orphan.kill()
            return True

        monkeypatch.setattr(sup, "_start_llm", fake_llm)
        monkeypatch.setattr(sup, "_start_tts", fake_tts)
        monkeypatch.setattr(sup, "_start_main", fake_main)
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", fake_ports)

        await asyncio.wait_for(sup.start(), timeout=30)
        assert sup.snapshot()["overall"].startswith("running")

        # 구세대 감시자가 뒤늦게 발화해 새 세션을 무너뜨리면 안 된다.
        await asyncio.sleep(1.0)
        assert sup.snapshot()["overall"].startswith("running")
        assert sup.procs["main"].alive
        assert sup.procs["llm"].alive

        await asyncio.wait_for(sup.stop(), timeout=30)
    asyncio.run(run())


def test_stale_generation_event_is_ignored(monkeypatch):
    """세대가 다른 종료 이벤트는 아무 상태도 건드리지 않는다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        sup._generation = 7
        sup._set_overall("running(process)")
        before = sup.snapshot()

        await asyncio.wait_for(
            sup._on_finished("llm", 9, generation=6, attempt=sup._llm_attempt), timeout=10)
        assert sup.snapshot() == before
    asyncio.run(run())


def test_concurrent_start_stop_serialized(monkeypatch):
    """start/stop이 락으로 직렬화된다 — 겹쳐 들어와도 서로 끼어들지 않는다 (C2)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        order = []

        async def slow_start():
            order.append("start-in")
            await asyncio.sleep(0.3)
            order.append("start-out")

        monkeypatch.setattr(sup, "_start_locked", slow_start)

        t1 = asyncio.create_task(sup.start())
        await asyncio.sleep(0.05)
        t2 = asyncio.create_task(sup.stop())
        await asyncio.wait_for(asyncio.gather(t1, t2), timeout=20)
        # stop이 start 도중에 끼어들지 않았다
        assert order == ["start-in", "start-out"]
        assert sup.snapshot()["overall"] == "stopped"
    asyncio.run(run())


# ──────────────────────────────────────────────────────────────────────────────
# Ui/server_control 폐기에 따른 이식분 — 기동 전 포트 검사·TTS/LLM 기동 인자·
# [진단] 로깅·종료 시 포트 정리. (원본: tests/test_server_control.py)
# ──────────────────────────────────────────────────────────────────────────────

class _LogCatcher(logging.Handler):
    def __init__(self):
        super().__init__(level=logging.DEBUG)
        self.records: list[logging.LogRecord] = []

    def emit(self, record: logging.LogRecord):
        self.records.append(record)


@contextlib.contextmanager
def _capture_system_log():
    """system.server_control 로거에 핸들러를 직접 붙여 메시지를 모은다.

    caplog은 루트 핸들러로 올라온 레코드만 보는데, setup_manager_loggers가
    "system" 로거의 propagate를 끄므로 같은 세션에서 그 테스트가 먼저 돌면
    레코드가 루트까지 오지 않는다 — 로거에 직접 붙여 실행 순서 의존을 없앤다.
    """
    lg = logging.getLogger("system.server_control")
    handler = _LogCatcher()
    prev_level = lg.level
    lg.addHandler(handler)
    lg.setLevel(logging.DEBUG)
    try:
        yield handler.records
    finally:
        lg.removeHandler(handler)
        lg.setLevel(prev_level)


def _messages(records) -> list[str]:
    return [r.getMessage() for r in records]


def _port_stubs(monkeypatch, *, free: bool, can_free: bool = True):
    """is_port_free/force_free_port를 스텁하고 (검사된 포트, 해제 시도된 포트)를 준다.

    실포트를 만지지 않으므로 개발 PC의 무관한 프로세스를 죽이지 않는다."""
    checked: list[int] = []
    freed: list[int] = []

    def fake_is_port_free(host, port):
        checked.append(port)
        return free

    def fake_force_free_port(port, retries=2):
        freed.append(port)
        return can_free

    monkeypatch.setattr("Core.manager.supervisor_launch.is_port_free", fake_is_port_free)
    # force_free_port는 분할된 세 모듈이 각자 import한다 — 전부 같은 스텁으로 막는다.
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", fake_force_free_port)
    return checked, freed


def _capture_spawn(sup, monkeypatch):
    """_spawn을 가로채 (name, program, args, cwd, env)를 기록한다 — 실제 자식 없음."""
    calls: list[dict] = []

    async def fake_spawn(name, program, args, cwd, env):
        calls.append({"name": name, "program": program, "args": list(args),
                      "cwd": cwd, "env": env})
        return True

    monkeypatch.setattr(sup, "_spawn", fake_spawn)
    return calls


def _stub_llm_resolvers(monkeypatch, lora_path: str = "") -> list[dict]:
    """llama-server 아카이브/모델 파일이 실제 디스크에 없어도 _start_llm이 돌게 한다.

    resolve_model_files 호출 인자를 순서대로 기록한 리스트를 돌려준다 —
    "무엇을 검증에 넘겼는가"(순정모드/MTP 게이트)를 단언하는 데 쓴다.
    """
    calls: list[dict] = []

    def fake_resolve(model_dir, mmproj_override, lora_override, stock_mode, mtp_path=""):
        calls.append({"model_dir": model_dir, "mmproj_override": mmproj_override,
                      "lora_override": lora_override, "stock_mode": stock_mode,
                      "mtp_path": mtp_path})
        return "mmproj.gguf", lora_path, mtp_path

    def fake_resolve_bin(base_dir, system=None, *, backend):
        if backend.name == "cuda":
            raise FileNotFoundError("CUDA 미설치")       # 결정이 늘 Vulkan이 되도록
        return ServerBinary(exe_path="X:/bin/llama-server.exe", bin_dir="X:/bin", env={},
                            backend=backend)

    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_server_binary", fake_resolve_bin)
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: [])
    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_model_files", fake_resolve)
    return calls


def test_startup_port_check_covers_llm_and_tts_ports(monkeypatch):
    """기동 전 포트 검사가 Main/Audio/LLM에 더해 TTS 포트까지 본다 (TTS 켬).

    회귀 재현: 메인/오디오 포트만 검사하면 이전 실행에서 죽지 않고 남은
    LLM/TTS 프로세스가 포트를 계속 붙잡은 채 새 프로세스가 바인딩에 실패한다.
    """
    async def run():
        _set_tts_mode(monkeypatch, 1)
        checked, freed = _port_stubs(monkeypatch, free=False, can_free=True)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        assert sup._check_and_free_startup_ports() is True
        assert sup.port in checked
        assert server_config.PORTS.AUDIO_SERVER_PORT in checked
        assert server_config.PORTS.LLAMA_PORT in checked, "LLAMA_PORT가 검사 대상에서 빠졌습니다"
        assert server_config.PORTS.TTS_PORT in checked, "TTS_PORT가 검사 대상에서 빠졌습니다"
        assert server_config.PORTS.LLAMA_PORT in freed
    asyncio.run(run())


def test_startup_port_check_skips_tts_port_when_tts_disabled(monkeypatch):
    """TTS 끔이면 TTS 포트를 검사하지 않는다 — 쓰지도 않을 포트를 점유한
    무관한 프로세스를 강제 종료해서는 안 된다."""
    async def run():
        _set_tts_mode(monkeypatch, 0)
        # 모든 포트가 점유 중이라고 응답 → 검사된 포트는 전부 해제 시도를 받는다.
        checked, freed = _port_stubs(monkeypatch, free=False, can_free=True)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        assert sup._check_and_free_startup_ports() is True
        assert server_config.PORTS.LLAMA_PORT in checked
        assert server_config.PORTS.TTS_PORT not in checked
        assert server_config.PORTS.TTS_PORT not in freed, "TTS 끔인데 TTS 포트 점유 프로세스를 죽였습니다"
    asyncio.run(run())


def test_startup_port_check_fails_when_port_cannot_be_freed(monkeypatch):
    """포트를 끝내 확보하지 못하면 False를 돌려 기동을 중단시킨다."""
    async def run():
        _set_tts_mode(monkeypatch, 1)
        _port_stubs(monkeypatch, free=False, can_free=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        assert sup._check_and_free_startup_ports() is False
    asyncio.run(run())


def test_start_tts_skips_process_when_tts_disabled(monkeypatch):
    """TTS 끔이면 GPT-SoVITS 프로세스를 아예 띄우지 않고 상태를 'disabled'로 둔다.

    회귀 재현: TTS를 꺼도 무거운 TTS 서버가 항상 떠 VRAM/부팅시간을 낭비하고,
    그 프로세스가 죽으면 쓰지도 않는 TTS 때문에 전체 서버가 내려간다.
    """
    async def run():
        _set_tts_mode(monkeypatch, 0)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_tts({}, sys.executable) is True
        assert calls == [], "TTS 비활성화 상태에서 TTS 프로세스가 기동되었습니다"
        assert sup.snapshot()["tts"] == "disabled"
    asyncio.run(run())


def test_start_tts_launches_process_when_tts_enabled(monkeypatch):
    """TTS 켬이면 api_v2.py를 파이썬으로 띄운다."""
    async def run():
        _set_tts_mode(monkeypatch, 1)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_tts({}, sys.executable) is True
        assert len(calls) == 1
        assert calls[0]["name"] == "tts"
        assert calls[0]["program"] == sys.executable
        assert calls[0]["args"][0].endswith("api_v2.py")
    asyncio.run(run())


@pytest.mark.parametrize("tts_mode,device", [(1, "auto"), (2, "cpu")])
def test_start_tts_passes_device_arg(monkeypatch, tts_mode, device):
    """GPU 모드(1)는 '-d auto', CPU 모드(2)는 '-d cpu'를 기동 인자로 넘긴다."""
    async def run():
        _set_tts_mode(monkeypatch, tts_mode)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_tts({}, sys.executable) is True
        args = calls[0]["args"]
        assert args[args.index("-d") + 1] == device
    asyncio.run(run())


def test_start_tts_injects_gpu_pin_env(monkeypatch):
    """TTS_MODE=1(GPU) + TTS_GPU_INDEX가 현재 GPU 목록의 gpu_id를 가리키면
    TTS_GPU_LUID/NAME/VENDOR_ID/DEVICE_ID가 TTS 프로세스 env로 주입된다."""
    async def run():
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", 1, raising=False)
        monkeypatch.setattr(
            "Core.manager.supervisor_launch.gpu_info.get_all_vram_info",
            lambda: [{"gpu_id": 1, "gpu_name": "RX 7900", "gpu_luid": 777,
                      "gpu_vendor_id": 0x1002, "gpu_device_id": 0x744C}])
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _capture_spawn(sup, monkeypatch)
        env_tts: dict = {}

        assert await sup._start_tts(env_tts, sys.executable) is True
        assert env_tts["TTS_GPU_LUID"] == "777"
        assert env_tts["TTS_GPU_NAME"] == "RX 7900"
        assert env_tts["TTS_GPU_VENDOR_ID"] == str(0x1002)
        assert env_tts["TTS_GPU_DEVICE_ID"] == str(0x744C)
    asyncio.run(run())


@pytest.mark.parametrize("tts_mode,gpu_index", [(1, -1), (2, 1)])
def test_start_tts_no_gpu_env_when_auto_or_cpu(monkeypatch, tts_mode, gpu_index):
    """자동 선택(-1)이거나 CPU 모드면 TTS_GPU_* env를 하나도 넣지 않는다."""
    async def run():
        _set_tts_mode(monkeypatch, tts_mode)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", gpu_index, raising=False)
        monkeypatch.setattr(
            "Core.manager.supervisor_launch.gpu_info.get_all_vram_info",
            lambda: [{"gpu_id": 1, "gpu_name": "RX 7900", "gpu_luid": 777,
                      "gpu_vendor_id": 0x1002, "gpu_device_id": 0x744C}])
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _capture_spawn(sup, monkeypatch)
        env_tts: dict = {}

        assert await sup._start_tts(env_tts, sys.executable) is True
        assert not [k for k in env_tts if k.startswith("TTS_GPU_")]
    asyncio.run(run())


def test_start_llm_generates_random_api_key_and_shares_with_main_server(monkeypatch):
    """기동마다 랜덤 API 키를 만들어 llama-server에는 --api-key 인자로,
    메인 서버(llm_handler가 도는 프로세스)에는 LLAMA_API_KEY env로 넘긴다.
    키는 어떤 파일에도 저장되지 않으며(리포에 비밀 없음) 기동마다 달라야 한다."""
    async def run():
        _stub_llm_resolvers(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        env, env_llm = {}, {}
        assert await sup._start_llm(env, env_llm) is True
        args = calls[0]["args"]
        key = args[args.index("--api-key") + 1]
        assert len(key) == 64, "secrets.token_hex(32)는 64자 hex 문자열이어야 한다"
        assert env["LLAMA_API_KEY"] == key, "메인 서버 env에 같은 키가 실려야 한다"
        # 서브 프로세스 env에는 키가 새지 않는다 (llama-server는 인자로만 받는다)
        assert "LLAMA_API_KEY" not in env_llm

        env2, env_llm2 = {}, {}
        assert await sup._start_llm(env2, env_llm2) is True
        args2 = calls[1]["args"]
        key2 = args2[args2.index("--api-key") + 1]
        assert key2 != key, "API 키는 기동마다 새로 생성되어야 한다"
        assert env2["LLAMA_API_KEY"] == key2
    asyncio.run(run())


def test_start_llm_masks_api_key_in_log(monkeypatch):
    """기동 인자 로그에 원문 키가 남으면 안 된다 — '****'로 마스킹한다."""
    async def run():
        _stub_llm_resolvers(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        env: dict = {}
        with _capture_system_log() as records:
            assert await sup._start_llm(env, {}) is True
        key = env["LLAMA_API_KEY"]

        # 백엔드 라벨이 붙는다: "LLM 시작 [Vulkan · 자동]: ..."
        started = [m for m in _messages(records) if m.startswith("LLM 시작")]
        assert len(started) == 1
        assert key not in started[0], "로그에 API 키 원문이 남았습니다"
        assert "****" in started[0]
        assert key in calls[0]["args"], "실제 기동 인자에는 원문 키가 그대로 가야 한다"
    asyncio.run(run())


@pytest.mark.parametrize("enabled, saved, expected", [
    # 끔: 잔존 경로(파일이 이미 지워졌을 수 있다)를 검증 대상에서 뺀다
    (False, "X:/gone/deleted.mtp.gguf", ""),
    # 켬: 저장된 경로를 그대로 넘겨 검증받는다
    (True, "X:/m/model.mtp.gguf", "X:/m/model.mtp.gguf"),
])
def test_start_llm_mtp_path_gate(monkeypatch, enabled, saved, expected):
    """MTP 끔이면 resolve_model_files에 MTP 경로를 빈 문자열로 넘긴다.

    회귀 재현: 꺼진 기능의 잔존 경로를 그대로 넘기면 파일이 사라졌을 때
    ValueError로 기동 자체가 막힌다 (LoRA 순정모드 선례와 동일한 게이트).
    """
    async def run():
        resolved = _stub_llm_resolvers(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", enabled, raising=False)
        monkeypatch.setattr(server_config.LLM, "MTP_PATH", saved, raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        spawned = _capture_spawn(sup, monkeypatch)

        assert await sup._start_llm({}, {}) is True
        assert resolved[0]["mtp_path"] == expected
        assert spawned, "MTP 게이트 때문에 기동이 막히면 안 된다"
    asyncio.run(run())


@pytest.mark.parametrize("lora_path", ["X:/lora/a.gguf", ""])
def test_start_llm_resolves_with_stock_mode_off(monkeypatch, lora_path):
    """순정 모드 플래그는 사라졌다 — LoRA 제외 여부는 LORA_PATH가 비었는지로만 정해지므로
    resolve_model_files에는 항상 stock_mode=False와 설정 LORA_PATH가 그대로 간다."""
    async def run():
        resolved = _stub_llm_resolvers(monkeypatch, lora_path=lora_path)
        monkeypatch.setattr(server_config.LLM, "LORA_PATH", lora_path, raising=False)
        monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", False, raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _capture_spawn(sup, monkeypatch)

        assert await sup._start_llm({}, {}) is True
        assert resolved[0]["stock_mode"] is False
        assert resolved[0]["lora_override"] == lora_path
    asyncio.run(run())


def test_failure_diagnosis_logged_on_abnormal_exit():
    """비정상 종료 시 링버퍼 내용으로 [진단] 원인/해결/근거 블록이 ERROR로 남는다."""
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        mp.pipeline.recent.extend([
            "llama_model_loader: loaded meta data",
            "ggml_vulkan: failed to allocate device memory",
        ])

        with _capture_system_log() as records:
            sup._log_failure_diagnosis("LLM", mp, 1)

        msgs = [m for r, m in zip(records, _messages(records))
                if r.levelno >= logging.ERROR]
        assert any("[진단] 원인:" in m and "메모리 부족" in m for m in msgs)
        assert any("[진단] 해결:" in m for m in msgs)
        assert any("[진단] 근거:" in m and "failed to allocate" in m for m in msgs)
    asyncio.run(run())


def test_failure_diagnosis_swallows_internal_errors(monkeypatch):
    """진단 자체가 죽어도 예외가 전파되지 않는다 (기동/종료 무방해 계약)."""
    async def run():
        def _boom(name, code, lines):
            raise RuntimeError("diagnosis exploded")

        monkeypatch.setattr("Core.manager.supervisor.diagnose", _boom)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        with _capture_system_log() as records:
            sup._log_failure_diagnosis("LLM", sup.procs["llm"], 1)   # 예외 없이 반환

        assert any("원인 분석 실패" in m for m in _messages(records))
    asyncio.run(run())


def test_stop_process_frees_port_even_if_process_already_exited(monkeypatch):
    """stop() 호출 전에 이미 죽은 프로세스여도 포트 정리는 반드시 시도한다.

    죽은 프로세스의 잔여 소켓이나 좀비 손자 프로세스가 포트를 계속 붙잡고
    있으면 다음 기동이 바인딩에 실패한다."""
    async def run():
        freed: list[int] = []
        monkeypatch.setattr("Core.manager.managed_process.force_free_port",
                            lambda port, retries=2: freed.append(port) or True)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        await mp.spawn(sys.executable, ["-c", "import sys; sys.exit(1)"], cwd=".", env=None)
        await asyncio.wait_for(mp.wait(), timeout=15)
        assert not mp.alive          # 이미 비정상 종료된 상태

        await asyncio.wait_for(mp.stop(port=server_config.PORTS.LLAMA_PORT), timeout=15)

        assert server_config.PORTS.LLAMA_PORT in freed
    asyncio.run(run())


def test_start_llm_sets_cwd_to_lora_folder_and_passes_bare_filename(monkeypatch):
    r"""실측: 프리빌드 llama-server는 --lora-scaled에 FNAME:SCALE 콜론 결합 형식만
    받고 파서가 첫 콜론에서 잘라내므로 Windows 절대경로(C:\...)를 그대로 넘기면
    드라이브 문자에서 깨진다. LoRA가 있으면 cwd를 LoRA 폴더로 옮기고 파일명만 넘긴다."""
    async def run():
        _stub_llm_resolvers(monkeypatch, lora_path="X:/models/persona/x.lora.gguf")
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_llm({}, {}) is True

        assert calls[0]["cwd"] == os.path.dirname("X:/models/persona/x.lora.gguf")
        args = calls[0]["args"]
        value = args[args.index("--lora-scaled") + 1]
        assert value == "x.lora.gguf:8.0", "LoRA는 경로 없이 파일명만 넘겨야 한다"
        assert ":/" not in value and "\\" not in value, "절대경로가 새면 파서가 깨진다"
    asyncio.run(run())


def test_start_llm_sets_cwd_to_bin_dir_when_no_lora(monkeypatch):
    """LoRA 미사용(순정모드 포함) 시에는 llama-server 바이너리 폴더가 cwd여야 한다
    (윈도우는 exe 폴더 기준으로 DLL을 찾는다)."""
    async def run():
        _stub_llm_resolvers(monkeypatch, lora_path="")
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_llm({}, {}) is True

        assert calls[0]["cwd"] == "X:/bin"
        assert "--lora-scaled" not in calls[0]["args"]
    asyncio.run(run())


def test_start_llm_binary_resolve_failure_aborts_with_diagnosis(monkeypatch):
    """resolve_server_binary가 실패하면(아카이브 미존재 등) [진단] 블록을 남기고
    LLM/TTS/Main 어느 것도 기동하지 않은 채 '오류 발생'으로 끝나야 한다."""
    async def run():
        def boom(base_dir, system=None, *, backend):
            raise FileNotFoundError("아카이브가 없습니다")

        monkeypatch.setattr("Core.manager.supervisor_launch.resolve_server_binary", boom)
        _set_tts_mode(monkeypatch, 1)
        _port_stubs(monkeypatch, free=True)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        with _capture_system_log() as records:
            await sup.start()

        assert calls == [], "바이너리 준비 실패 시 어떤 프로세스도 기동되어서는 안 된다"
        msgs = _messages(records)
        assert any("[진단] 원인: llama-server 바이너리 준비 실패" in m for m in msgs)
        assert any("[진단] 해결:" in m and "다시 다운로드" in m for m in msgs)
        snap = sup.snapshot()
        assert snap["overall"] == "오류 발생"
        assert snap["llm"] == "error" and snap["error_hint"] is True
    asyncio.run(run())


# ── CUDA 백엔드 결정·폴백 (스펙 2026-09-07 §4-4) ──────────────────────────────
from Core.LlamaCpp.backends import VULKAN

NV = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE,
       "gpu_uuid": "aaaaaaaa-0000-0000-0000-000000000000", "gpu_driver_raw": 581 << 22}]


def _stub_both_backends(monkeypatch, lora_path: str = ""):
    """Vulkan·CUDA 둘 다 설치된 것처럼 스텁한다 (NVIDIA 1장, GPU_INDEX 0)."""
    def fake_resolve_bin(base_dir, system=None, *, backend):
        return ServerBinary(exe_path=f"X:/{backend.name}/llama-server.exe",
                            bin_dir=f"X:/{backend.name}", env={}, backend=backend)

    def fake_resolve(model_dir, mmproj_override, lora_override, stock_mode, mtp_path=""):
        return "mmproj.gguf", lora_path, mtp_path

    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_server_binary", fake_resolve_bin)
    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_model_files", fake_resolve)
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: NV)
    monkeypatch.setattr("Core.manager.supervisor_launch.platform.system", lambda: "Windows")
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "100")
    monkeypatch.setattr(server_config.LLM, "LOCATION", "D:/m")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "model.gguf")


async def _start_llm_only(sup):
    """_start_llm만 돌린다 (TTS/ASR/Main 생략)."""
    return await sup._start_llm({}, {})


def test_auto_picks_cuda_and_passes_uuid_visibility(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        async def survived(grace_s):
            return None
        monkeypatch.setattr(sup, "_llm_exited_early", survived)

        assert await _start_llm_only(sup) is True
        assert len(calls) == 1
        assert calls[0]["program"] == "X:/cuda/llama-server.exe"
        assert calls[0]["env"]["CUDA_VISIBLE_DEVICES"] == "GPU-aaaaaaaa-0000-0000-0000-000000000000"
        assert "GGML_VK_VISIBLE_DEVICES" not in calls[0]["env"]
        snap = sup.snapshot()["llm_backend"]
        assert snap["active"] == "cuda" and snap["reason"] == "자동"
        assert snap["label"].startswith("CUDA")     # 릴리즈 버전은 바뀔 수 있다
    asyncio.run(run())


def test_auto_falls_back_to_vulkan_once_when_cuda_dies_early(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        outcomes = iter(["cudart64_13.dll을 찾을 수 없습니다", None])

        async def exited(grace_s):
            return next(outcomes)
        monkeypatch.setattr(sup, "_llm_exited_early", exited)

        with _capture_system_log() as records:
            assert await _start_llm_only(sup) is True
        assert [c["program"] for c in calls] == ["X:/cuda/llama-server.exe", "X:/vulkan/llama-server.exe"]
        assert "CUDA_VISIBLE_DEVICES" not in calls[1]["env"]
        assert calls[1]["env"]["GGML_VK_VISIBLE_DEVICES"] == "0"
        snap = sup.snapshot()["llm_backend"]
        assert snap["active"] == "vulkan" and snap["reason"].startswith("CUDA 실패로 폴백: cudart64_13.dll")
        assert any("Vulkan으로 재시도" in m for m in _messages(records))
        assert sup._llm_fallback_pending is False
    asyncio.run(run())


def test_forced_cuda_does_not_fall_back(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "cuda", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        async def never(grace_s):
            raise AssertionError("강제 CUDA는 조기 종료 판정을 하지 않는다")
        monkeypatch.setattr(sup, "_llm_exited_early", never)

        assert await _start_llm_only(sup) is True
        assert len(calls) == 1 and calls[0]["program"] == "X:/cuda/llama-server.exe"
        assert sup.snapshot()["llm_backend"]["reason"] == "설정"
    asyncio.run(run())


def test_forced_cuda_with_mixed_gpus_fails_with_diagnosis(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        mixed = NV + [{"gpu_id": 1, "gpu_name": "RX", "gpu_vendor_id": 0x1002, "gpu_uuid": None}]
        monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: mixed)
        monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0,1")
        monkeypatch.setattr(server_config.LLM, "BACKEND", "cuda", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        with _capture_system_log() as records:
            assert await _start_llm_only(sup) is False
        assert calls == []
        msgs = _messages(records)
        assert any("[진단] 원인: llama-server 바이너리 준비 실패 — CUDA는 NVIDIA GPU만" in m for m in msgs)
        assert sup.snapshot()["overall"] == "오류 발생"
    asyncio.run(run())


def test_on_finished_ignores_llm_exit_while_fallback_pending(monkeypatch):
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        sup._llm_fallback_pending = True
        before = sup.snapshot()
        await sup._on_finished("llm", 3, sup._generation, attempt=sup._llm_attempt)
        assert sup.snapshot() == before        # 상태 불변 — 폴백 절차가 처리한다
    asyncio.run(run())


def test_fallback_env_drops_stale_cuda_key(monkeypatch):
    """env_llm에 이미 CUDA_VISIBLE_DEVICES가 있어도(상속) Vulkan 재시도 env에는 없어야 한다."""
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "vulkan", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        assert await sup._start_llm({}, {"CUDA_VISIBLE_DEVICES": "GPU-stale"}) is True
        assert "CUDA_VISIBLE_DEVICES" not in calls[0]["env"]
        assert calls[0]["env"]["GGML_VK_VISIBLE_DEVICES"] == "0"
    asyncio.run(run())


def test_asr_reuses_llm_backend_decision(monkeypatch, tmp_path):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", 0)
        monkeypatch.setattr(server_config.ASR, "ASR_MODEL", "0.6b")
        model = tmp_path / "a.gguf"
        mmproj = tmp_path / "b.gguf"
        model.write_text("m")
        mmproj.write_text("p")
        monkeypatch.setattr("Core.speech.asr.model_paths", lambda m: (str(model), str(mmproj)))
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        async def survived(grace_s):
            return None
        monkeypatch.setattr(sup, "_llm_exited_early", survived)

        assert await _start_llm_only(sup) is True
        assert await sup._start_asr({}) is True
        asr = [c for c in calls if c["name"] == "asr"][0]
        assert asr["program"] == "X:/cuda/llama-server.exe"
        assert asr["env"]["CUDA_VISIBLE_DEVICES"].startswith("GPU-")
    asyncio.run(run())


def test_llm_exited_early_returns_none_when_process_survives_grace(monkeypatch):
    """유예 시간 동안 살아 있으면 None — 모델 로드가 길어도 폴백하지 않는다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)

        assert await asyncio.wait_for(sup._llm_exited_early(0.6), timeout=15) is None
        assert sup.procs["llm"].alive
        await asyncio.wait_for(sup.stop(), timeout=30)
    asyncio.run(run())


def test_llm_exited_early_ends_early_when_port_opens(monkeypatch):
    """LLM 포트가 열리면 남은 유예를 기다리지 않는다 — 정상 기동에 추가 지연 0."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)

        async def open_port(host, port):
            return True
        monkeypatch.setattr(sup, "_can_connect", open_port)

        loop = asyncio.get_running_loop()
        t0 = loop.time()
        assert await asyncio.wait_for(sup._llm_exited_early(5.0), timeout=15) is None
        assert loop.time() - t0 < 1.0        # 5초 유예를 다 쓰지 않았다
        assert sup.procs["llm"].alive
        await asyncio.wait_for(sup.stop(), timeout=30)
    asyncio.run(run())


def test_llm_exited_early_returns_cause_when_it_dies(monkeypatch):
    """유예 시간 안에 죽으면 원인 한 줄(마지막 출력 또는 종료 코드)을 돌려준다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        code = ["-c", "print('cudart64_13.dll not found'); import sys; sys.exit(3)"]
        assert await sup._spawn("llm", sys.executable, code, ".", None)

        cause = await asyncio.wait_for(sup._llm_exited_early(5.0), timeout=20)
        assert cause is not None
        assert "cudart64_13.dll" in cause or "exit code" in cause
        await asyncio.wait_for(sup.stop(), timeout=30)
    asyncio.run(run())


def test_fallback_survives_watcher_of_instantly_dead_cuda_process(monkeypatch):
    """CUDA 자식이 로더 단계에서 즉사해도 Vulkan 재시도가 살아남는다 (시도 토큰 계약).

    회귀 재현: 즉사하면 _llm_exited_early의 첫 검사에서 이미 죽어 있어 감시 태스크가
    한 번도 돌지 못한 채 판정 창이 닫힌다. 그 뒤 처음 실행된 구 감시자가
    _handle_unexpected_exit를 태워 방금 뜬 건강한 Vulkan 재시도를 무너뜨렸다.
    """
    async def run():
        _no_port_cleanup(monkeypatch)
        _port_stubs(monkeypatch, free=True)
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        monkeypatch.setattr("Core.manager.supervisor_launch.CUDA_FALLBACK_GRACE_S", 8.0)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        # 실제 프로세스를 띄운다 — CUDA 시도는 즉사, Vulkan 시도는 오래 산다.
        def fake_invocation(**kw):
            if kw.get("backend_name") == "cuda":
                return ["-c", "import sys; sys.exit(3)"], "."
            return list(SLEEPER), "."
        monkeypatch.setattr(sup, "_build_llm_invocation", fake_invocation)

        def fake_bin(base_dir, system=None, *, backend):
            return ServerBinary(exe_path=sys.executable, bin_dir=".", env={}, backend=backend)
        monkeypatch.setattr("Core.manager.supervisor_launch.resolve_server_binary", fake_bin)

        assert await asyncio.wait_for(sup._start_llm({}, {}), timeout=30) is True
        await asyncio.sleep(0.5)      # 구 감시자가 뒤늦게 발화한다면 이 사이에 터진다

        assert sup.procs["llm"].alive, "구 CUDA 감시자가 Vulkan 재시도를 죽였습니다"
        assert sup.snapshot()["overall"] != "오류 발생"
        assert sup.snapshot()["llm_backend"]["active"] == "vulkan"
        await asyncio.wait_for(sup.stop(), timeout=30)
    asyncio.run(run())


def test_on_finished_ignores_exit_of_previous_llm_attempt(monkeypatch):
    """지난 LLM 시도의 감시자가 판정 창이 닫힌 뒤 발화해도 새 시도를 무너뜨리지 않는다.

    회귀 재현: CUDA 자식이 즉사하면 _llm_exited_early가 한 번도 양보하지 않고 돌아올 수
    있어, 구 감시자는 _llm_fallback_pending이 이미 False가 된 뒤에야 처음 실행된다.
    시도 토큰이 없으면 그 종료 이벤트가 방금 뜬 건강한 Vulkan 재시도를 teardown한다.
    """
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        sup._llm_attempt = 2                 # Vulkan 재시도(2번째)가 이미 떴다
        sup._llm_fallback_pending = False    # 판정 창은 닫혔다
        sup._set_overall("running(process)")
        before = sup.snapshot()

        await asyncio.wait_for(
            sup._on_finished("llm", 3, sup._generation, attempt=1), timeout=20)
        assert sup.snapshot() == before      # 상태 불변 — 지난 시도의 이벤트다
    asyncio.run(run())


def test_concurrent_drain_reader_calls_do_not_raise(monkeypatch):
    """드레인이 동시에 두 번 들어와도 진 쪽이 가짜 CancelledError를 올리지 않는다.

    회귀 재현: wait()는 감시 태스크와 LLM 조기 종료 판정 양쪽에서 불린다. 직렬화가
    없으면 둘이 같은 리더를 각자 취소하고, 진 쪽은 "우리가 끊은 게 아닌" 취소로 보고
    CancelledError를 다시 던져 _start_llm(→ start())을 조용히 끊는다.
    """
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]

        # EOF가 영원히 오지 않는 리더 — 두 드레인이 모두 취소 경로로 들어간다.
        started = asyncio.Event()

        async def never_eof():
            started.set()
            await asyncio.sleep(3600)

        mp._reader = asyncio.create_task(never_eof())
        await started.wait()

        results = await asyncio.wait_for(
            asyncio.gather(mp._drain_reader(0.2), mp._drain_reader(0.2),
                           return_exceptions=True), timeout=15)
        assert results == [None, None], f"드레인 동시 호출에서 예외가 났습니다: {results}"
        assert mp._reader is None
    asyncio.run(run())


def test_fallback_pending_cleared_when_grace_check_is_cancelled(monkeypatch):
    """조기 종료 판정이 취소/예외로 끊겨도 판정 창 플래그는 반드시 닫힌다.

    열린 채 남으면 다음 세션의 LLM 비정상 종료까지 조용히 무시된다.
    """
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _capture_spawn(sup, monkeypatch)

        async def boom(grace_s):
            raise asyncio.CancelledError()
        monkeypatch.setattr(sup, "_llm_exited_early", boom)

        with pytest.raises(asyncio.CancelledError):
            await sup._start_llm({}, {})
        assert sup._llm_fallback_pending is False
    asyncio.run(run())


def _asr_ready(monkeypatch, tmp_path):
    """ASR 켬 + 모델 파일 존재 상태를 만든다 (GPU 인덱스는 호출자가 정한다)."""
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr(server_config.ASR, "ASR_MODEL", "0.6b")
    model = tmp_path / "a.gguf"
    mmproj = tmp_path / "b.gguf"
    model.write_text("m")
    mmproj.write_text("p")
    monkeypatch.setattr("Core.speech.asr.model_paths", lambda m: (str(model), str(mmproj)))


def _cuda_decision(sup, gpus):
    """CUDA 결정을 심는다 (LLM 기동을 거치지 않고 _start_asr만 보기 위해)."""
    from Core.LlamaCpp import backends
    from Core.LlamaCpp.backend_select import BackendDecision
    from Core.LlamaCpp.binaries import ServerBinary
    cuda = backends.newest_cuda()
    binary = ServerBinary(exe_path="X:/cuda/llama-server.exe", bin_dir="X:/cuda",
                          env={}, backend=cuda)
    sup.llm_backend_decision = BackendDecision(cuda, binary, "설정", gpus=tuple(gpus))
    sup._llm_gpus = list(gpus)


def test_asr_skips_visibility_when_selected_gpu_is_not_nvidia(monkeypatch, tmp_path):
    """CUDA 결정인데 ASR 지정 GPU가 비NVIDIA면 가시성을 걸지 않고 경고만 남긴다."""
    async def run():
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", 1)
        amd = {"gpu_id": 1, "gpu_name": "RX", "gpu_vendor_id": 0x1002,
               "gpu_uuid": "bbbbbbbb-0000-0000-0000-000000000000"}
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _cuda_decision(sup, NV + [amd])
        calls = _capture_spawn(sup, monkeypatch)

        with _capture_system_log() as records:
            assert await sup._start_asr({}) is True
        assert "CUDA_VISIBLE_DEVICES" not in calls[0]["env"]
        assert "GGML_VK_VISIBLE_DEVICES" not in calls[0]["env"]
        assert any("NVIDIA가 아니라 CUDA에서" in m for m in _messages(records))
    asyncio.run(run())


def test_asr_warns_when_selected_gpu_missing_from_list(monkeypatch, tmp_path):
    """지정 gpu_id가 현재 목록에 없으면(뽑기 실패) 경고 후 기본 GPU로 기동한다."""
    async def run():
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", 7)   # 없는 인덱스
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _cuda_decision(sup, NV)
        calls = _capture_spawn(sup, monkeypatch)

        with _capture_system_log() as records:
            assert await sup._start_asr({}) is True
        assert "CUDA_VISIBLE_DEVICES" not in calls[0]["env"]
        assert any("목록에 없어 기본 GPU로" in m for m in _messages(records))
    asyncio.run(run())
