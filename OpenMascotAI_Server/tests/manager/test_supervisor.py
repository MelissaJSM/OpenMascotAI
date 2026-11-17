import asyncio
import contextlib
import gc
import logging
import os
import subprocess
import sys
import threading
import time
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
from Core.LlamaCpp.binaries import ServerBinary
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor
from Core.runtime.runtime_control import RESTART_EXIT_CODE, SUPERVISOR_ENV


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


@pytest.fixture
def llm_port_closed(monkeypatch):
    """LLM 포트가 닫힌 것으로 고정한다 — 실제 LLAMA_PORT(실DB에서 import 시 읽음)를 보지 않게.

    개발 PC에서 메인 서버가 떠 있으면 llama-server가 그 포트를 열고 있어, _llm_exited_early가
    첫 바퀴에 "포트 열림 = 백엔드 초기화 통과"로 판정을 끝내 버린다(보고서 D13).
    자식이 죽는 것을 봐야 하는 테스트만 이 픽스처를 쓴다 — 포트 열림 경로를 보는 테스트는 인스턴스 패치를 쓴다.
    """
    async def closed(self):
        return False
    monkeypatch.setattr(Supervisor, "_llm_port_open", closed)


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
                        "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None},
                        "diagnosis": None}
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
        snap = sup.snapshot()
        assert snap.pop("diagnosis")["code"] == "unknown"     # 출력 없이 코드 3 — 원인을 못 찾은 진단이 남는다
        assert snap == {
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
        snap = sup.snapshot()
        assert snap.pop("diagnosis")["code"] == "spawn_failed"
        assert snap == {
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
    """Main만 끝나 남은 구세대 감시자가 새 세션을 무너뜨리지 않는다 (재검토 3-1 시나리오 D).

    1세대에서 Main만 끝나면 LLM 프로세스와 그 감시자가 고아로 남는다. 이어지는
    Start의 포트 정리가 고아 LLM을 죽이면 살아 있던 _watch("llm")가 발화하고,
    _handle_unexpected_exit가 락을 기다렸다가 방금 뜬 새 세션을 teardown했다.
    (메인의 비-0 종료는 이제 형제까지 정리하므로(조사 A2 #15) 고아는 메인이 0으로 스스로 끝날 때 남는다.)
    """
    async def run():
        _no_port_cleanup(monkeypatch)
        # 이 테스트의 관심사는 고아 감시자뿐이다 — ASR은 기동 대상에서 뺀다
        # (켜져 있으면 LLM 대역이 백엔드 결정을 남기지 않아 ASR 기동이 막힌다).
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")

        # ── 1세대: LLM은 오래 살고 Main만 0으로 끝난다 ──
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)
        sup._set_overall("running(process)")
        assert await sup._spawn("main", sys.executable, ["-c", "import sys; sys.exit(0)"],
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
    """TTS 켬이면 api_v2를 감싸는 런처(Core/speech/tts_launcher.py)를 파이썬으로 띄운다 — 작업 폴더는 원래대로 Lib/GptSoVits."""
    async def run():
        _set_tts_mode(monkeypatch, 1)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        assert await sup._start_tts({}, sys.executable) is True
        assert len(calls) == 1
        assert calls[0]["name"] == "tts"
        assert calls[0]["program"] == sys.executable
        assert calls[0]["args"][0] == os.path.join(sup.workdir, "Core", "speech", "tts_launcher.py")
        assert os.path.isfile(calls[0]["args"][0])
        assert calls[0]["cwd"] == os.path.join(sup.workdir, "Lib", "GptSoVits")
        assert calls[0]["args"][1:5] == ["-a", server_config.PORTS.TTS_HOST, "-p", str(server_config.PORTS.TTS_PORT)]
    asyncio.run(run())


def test_start_tts_gives_a_fresh_key_by_env_only(monkeypatch):
    """TTS 키는 기동마다 새로 만들어 TTS env(TTS_API_KEY)로만 준다 — 기동 인자·로그에는 없다."""
    async def run():
        _set_tts_mode(monkeypatch, 1)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        env1, env2 = {}, {}
        with _capture_system_log() as records:
            assert await sup._start_tts(env1, sys.executable) is True
            assert await sup._start_tts(env2, sys.executable) is True
        key1, key2 = env1["TTS_API_KEY"], env2["TTS_API_KEY"]
        assert len(key1) == 64 and int(key1, 16) >= 0
        assert key1 != key2, "기동마다 다른 키"
        assert all(key1 not in a for a in calls[0]["args"])
        assert not any(key1 in m or key2 in m for m in _messages(records))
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
        assert any("[진단] 원인:" in m and "그래픽카드 메모리" in m for m in msgs)
        assert any("[진단] 해결:" in m for m in msgs)
        assert any("[진단] 자세히:" in m and "Q4_K_M" in m for m in msgs)
        assert any("[진단] 근거:" in m and "failed to allocate" in m for m in msgs)
        assert sup.snapshot()["diagnosis"]["code"] == "out_of_memory"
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
        assert any("[진단] 자세히: llama-server 바이너리 준비 실패" in m for m in msgs)
        assert any("[진단] 해결:" in m and "다운로드 탭" in m for m in msgs)
        snap = sup.snapshot()
        assert snap["overall"] == "오류 발생"
        assert snap["llm"] == "error" and snap["error_hint"] is True
        assert snap["diagnosis"]["code"] == "engine_unavailable"
        assert snap["diagnosis"]["action"] == {"kind": "tab", "target": "library", "key": ""}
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
        assert any("[진단] 자세히: llama-server 바이너리 준비 실패 — CUDA는 NVIDIA GPU만" in m for m in msgs)
        assert sup.snapshot()["diagnosis"]["code"] == "engine_unavailable"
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


def test_llm_exited_early_returns_cause_when_it_dies(monkeypatch, llm_port_closed):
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


def test_fallback_survives_watcher_of_instantly_dead_cuda_process(monkeypatch, llm_port_closed):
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


# ── 자식 프로세스 UTF-8 출력 (보고서 R1) ───────────────────────────────────────
# 개발 PC만 사용자 환경 변수 PYTHONUTF8=1이 있어 가려져 있었다. 변수가 없는 PC에서 자식 stdout이 파이프면
# 시스템 코드 페이지(한국어 윈도우 = cp949)가 되어 요청 경로의 이모지 print가 UnicodeEncodeError를 던진다.

def _drop_utf8_env(monkeypatch):
    """부모(테스트 프로세스) env에서 UTF-8 변수를 뺀다 — 변수가 없는 사용자 PC를 흉내 낸다."""
    monkeypatch.delenv("PYTHONUTF8", raising=False)
    monkeypatch.delenv("PYTHONIOENCODING", raising=False)


def test_prepare_environment_overrides_parent_encoding_vars(monkeypatch):
    """부모에 다른 값이 있어도 자식 env는 UTF-8 출력으로 덮는다."""
    monkeypatch.setenv("PYTHONUTF8", "0")
    monkeypatch.setenv("PYTHONIOENCODING", "cp949")

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        env = sup._prepare_environment()
        assert env["PYTHONUTF8"] == "1"
        assert env["PYTHONIOENCODING"] == "utf-8"
    asyncio.run(run())


def _spawn_envs_of_full_start(monkeypatch, tmp_path) -> dict:
    """실제 _start_locked으로 네 자식(LLM·TTS·ASR·메인)을 모두 "띄우고"(spawn 대역) 이름 → 기동 env를 돌려준다.

    바이너리·모델·포트·폴링은 대역이고 env 조립 경로(_prepare_environment → 사본 → 시도 env)는 실제 코드다."""
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "vulkan", raising=False)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", -1, raising=False)
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        monkeypatch.setattr("Core.manager.supervisor_launch.init_server_settings", lambda: None)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_poll_health_ready", lambda interval=1.0: None)
        calls = _capture_spawn(sup, monkeypatch)
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        return {c["name"]: c["env"] for c in calls}
    return asyncio.run(run())


def _spawn_calls_of_full_start(monkeypatch, tmp_path) -> dict:
    """_spawn_envs_of_full_start와 같은 전체 기동 — 이름 → (기동 인자, env)."""
    calls_out = {}

    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "vulkan", raising=False)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", -1, raising=False)
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        monkeypatch.setattr("Core.manager.supervisor_launch.init_server_settings", lambda: None)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_poll_health_ready", lambda interval=1.0: None)
        calls = _capture_spawn(sup, monkeypatch)
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        calls_out.update({c["name"]: (c["args"], c["env"]) for c in calls})
    asyncio.run(run())
    return calls_out


def test_tts_and_asr_keys_reach_only_their_server_and_the_main_server(monkeypatch, tmp_path):
    """보조 서버 키(보안 부록 S9): TTS 키는 TTS env와 메인 env에, ASR 키는 ASR 기동 인자(--api-key)와 메인 env에만 —
    다른 자식 env에는 새지 않는다. 메인 서버의 tts_client·asr이 이 키를 헤더로 보낸다."""
    monkeypatch.delenv("TTS_API_KEY", raising=False)
    monkeypatch.delenv("ASR_API_KEY", raising=False)
    calls = _spawn_calls_of_full_start(monkeypatch, tmp_path)
    tts_args, tts_env = calls["tts"]
    asr_args, asr_env = calls["asr"]
    _main_args, main_env = calls["main"]
    _llm_args, llm_env = calls["llm"]

    tts_key = tts_env["TTS_API_KEY"]
    asr_key = asr_args[asr_args.index("--api-key") + 1]
    assert len(tts_key) == 64 and len(asr_key) == 64 and tts_key != asr_key
    assert main_env["TTS_API_KEY"] == tts_key
    assert main_env["ASR_API_KEY"] == asr_key
    assert "TTS_API_KEY" not in llm_env and "ASR_API_KEY" not in llm_env
    assert "ASR_API_KEY" not in asr_env and "TTS_API_KEY" not in asr_env
    assert "ASR_API_KEY" not in tts_env


def test_keys_of_a_previous_start_do_not_carry_over(monkeypatch, tmp_path):
    """같은 감독자로 다시 기동하면 키를 새로 만들고, 그사이 끈 서비스의 키는 메인 env에 남지 않는다."""
    monkeypatch.delenv("TTS_API_KEY", raising=False)
    monkeypatch.delenv("ASR_API_KEY", raising=False)

    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "vulkan", raising=False)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", -1, raising=False)
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        monkeypatch.setattr("Core.manager.supervisor_launch.init_server_settings", lambda: None)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_poll_health_ready", lambda interval=1.0: None)
        spawned = _capture_spawn(sup, monkeypatch)
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        first = spawned[-1]["env"]
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        second = spawned[-1]["env"]
        _set_tts_mode(monkeypatch, 0)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        third = spawned[-1]["env"]
        assert [c["name"] for c in spawned].count("main") == 3
        return first, second, third

    first, second, third = asyncio.run(run())
    assert first["TTS_API_KEY"] != second["TTS_API_KEY"] and first["ASR_API_KEY"] != second["ASR_API_KEY"]
    assert "TTS_API_KEY" not in third and "ASR_API_KEY" not in third


def test_every_spawned_child_env_carries_utf8_output(monkeypatch, tmp_path):
    """_start_locked이 띄우는 자식 전부(LLM 시도·TTS·ASR·메인)의 env에 두 변수가 있다 —
    LLAMA_API_KEY를 넣기 전에 뜬 사본(env_llm/env_tts/env_asr)과 그 위에 가시성 키를 얹은 시도 env까지."""
    _drop_utf8_env(monkeypatch)
    envs = _spawn_envs_of_full_start(monkeypatch, tmp_path)

    assert set(envs) == {"llm", "tts", "asr", "main"}
    for name, env in envs.items():
        assert env.get("PYTHONUTF8") == "1", f"{name} env에 PYTHONUTF8=1이 없다"
        assert env.get("PYTHONIOENCODING") == "utf-8", f"{name} env에 PYTHONIOENCODING=utf-8이 없다"


def test_python_child_prints_emoji_through_pipe_with_prepared_env(monkeypatch):
    """부모에 두 변수가 없어도 준비된 env로 띄운 파이썬 자식은 stdout 파이프로 이모지를 print하고 0으로 끝난다."""
    _drop_utf8_env(monkeypatch)

    async def prepare():
        return Supervisor(_bus_with_loop(), workdir=".")._prepare_environment()
    env = asyncio.run(prepare())

    out = subprocess.run([sys.executable, "-c", "print('\\U0001F916 준비 완료')"], env=env,
                         stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=60)
    assert out.returncode == 0, out.stderr.decode("utf-8", "replace")
    assert "🤖 준비 완료" in out.stdout.decode("utf-8")


# ── 메인 서버 /restart를 감독자 아래에서 처리 (보고서 R6) ──────────────────────
# 메인은 감독자 표시(RUN_UNDER_SUPERVISOR=1)가 있으면 /restart에서 RESTART_EXIT_CODE로 끝난다(runtime_control).
# 감독자는 그 코드를 오류가 아닌 재시작 요청으로 읽고 restart()와 같은 경로로 전체를 다시 띄운다.
# (RESTART_EXIT_CODE·SUPERVISOR_ENV는 파일 머리에서 import한다.)


def _record_restart_cycle(sup, monkeypatch) -> list:
    """재시작 경로의 정지·기동 순서를 기록한다 — 정지는 실제 _stop_locked(띄운 프로세스 없음), 기동만 대역이다."""
    order: list[str] = []
    real_stop = sup._stop_locked

    async def stop_locked(*args, **kwargs):
        order.append("stop")
        await real_stop(*args, **kwargs)

    async def start_locked():
        order.append("start")

    monkeypatch.setattr(sup, "_stop_locked", stop_locked)
    monkeypatch.setattr(sup, "_start_locked", start_locked)
    return order


def test_only_main_env_is_marked_supervised(monkeypatch, tmp_path):
    """RUN_UNDER_SUPERVISOR=1은 메인 env에만 실린다 — 메인의 /restart가 execv로 감독 밖에 새 서버를 띄우지 않게."""
    monkeypatch.delenv(SUPERVISOR_ENV, raising=False)
    envs = _spawn_envs_of_full_start(monkeypatch, tmp_path)

    assert envs["main"].get(SUPERVISOR_ENV) == "1"
    for name in ("llm", "tts", "asr"):
        assert SUPERVISOR_ENV not in envs[name], f"{name} env에 감독자 표시가 샜다"


def test_main_restart_exit_code_schedules_full_restart_without_error(monkeypatch):
    """메인이 75로 끝나면 비정상 종료로 기록하지 않고(오류 표시·[진단] 없음) restart()와 같은 경로(정지 → 기동)로
    전체를 다시 띄운다 — /restart 뒤 패널은 "정지"인데 부모 없는 새 서버가 돌던 결함."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)
        sup._set_overall("running(process)")

        with _capture_system_log() as records:
            await sup._on_finished("main", RESTART_EXIT_CODE, sup._generation, attempt=-1)
            task = sup._restart_task
            assert task is not None, "재시작이 예약되지 않았다"
            assert sup.snapshot()["overall"] == "restarting"
            await asyncio.wait_for(task, timeout=15)

        assert order == ["stop", "start"]
        snap = sup.snapshot()
        assert snap["error_hint"] is False
        assert snap["overall"] != "오류 발생"
        msgs = _messages(records)
        assert not any("비정상 종료" in m or "[진단]" in m for m in msgs)
        assert any("서버 재시작 요청됨" in m for m in msgs)     # restart()와 같은 본문을 탔다
    asyncio.run(run())


def test_main_abnormal_exit_code_does_not_schedule_a_restart(monkeypatch):
    """75가 아닌 비-0 코드는 재시작 요청이 아니다 — 재시작을 예약하지 않고 오류 정리(정지 → 기동 없음)만 한다.
    형제 정리까지의 자세한 계약은 test_main_abnormal_exit_tears_down_the_other_services."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)
        sup._set_overall("running(process)")

        with _capture_system_log() as records:
            await sup._on_finished("main", 1, sup._generation, attempt=-1)

        assert sup._restart_task is None and order == ["stop"]
        assert sup.snapshot()["overall"] == "오류 발생"
        msgs = _messages(records)
        assert any("Main 서버 비정상 종료 (exit code=1)" in m for m in msgs)
        assert any("[진단] 원인:" in m for m in msgs)
    asyncio.run(run())


def test_main_restart_exit_is_ignored_during_intentional_stop(monkeypatch):
    """의도적 정지 중에 75가 와도 다시 띄우지 않는다 — 정상 종료 처리(정지 표시)만 한다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)
        sup._intentional_stop = True

        await sup._on_finished("main", RESTART_EXIT_CODE, sup._generation, attempt=-1)

        assert sup._restart_task is None and order == []
        assert sup.snapshot()["overall"] == "stopped"
    asyncio.run(run())


def test_restart_request_is_dropped_when_stopped_before_it_runs(monkeypatch):
    """예약된 재시작이 락을 기다리는 사이 [정지]가 먼저 돌면 다시 띄우지 않는다(사용자 결정 존중).

    순서는 명시적으로 고정한다 — 테스트가 감독자 락을 먼저 쥔 채 예약을 만들고 정지 본문을 돌린다. 예약 태스크는
    그동안 락에서 기다리다가 풀린 뒤에야 들어온다(예전엔 asyncio.wait_for가 코루틴을 현재 태스크에서 바로 돌린다는
    3.12+ 동작에 순서를 맡겼다 — 3.11 이하처럼 새 태스크로 감싸면 예약이 먼저 락을 잡아 다시 띄웠다)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)
        sup._set_overall("running(process)")

        async with sup._lock:                       # [정지]가 먼저 락을 잡은 상태
            await sup._on_finished("main", RESTART_EXIT_CODE, sup._generation, attempt=-1)
            task = sup._restart_task
            await asyncio.sleep(0)                  # 예약 태스크가 한 번 돌아 락 앞에 줄을 서게 한다
            assert not task.done()
            await sup._stop_locked()                # stop()과 같은 본문 — 락은 위에서 쥐고 있다
        await asyncio.wait_for(task, timeout=15)

        assert "start" not in order
        assert sup.snapshot()["overall"] == "stopped"
    asyncio.run(run())


def test_main_restart_exit_paints_lamps_and_publishes_restarting_once(monkeypatch):
    """메인이 75로 끝나면 메인이 맡던 in/out/audio 램프를 곧바로 '재시작 중'으로 바꾸고(정지 전 옛 램프가 잠깐 보이던
    문제), 'restarting'은 예약 때 한 번만 발행한다 — _restart_locked가 같은 값을 다시 발행하지 않는다(S1 검토 후속)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)
        for k in ("in", "out", "audio"):
            sup._service[k] = "running(ready)"
        sup._set_overall("running(process)")
        published = []
        monkeypatch.setattr(sup, "_publish", lambda: published.append(sup.snapshot()))

        await sup._on_finished("main", RESTART_EXIT_CODE, sup._generation, attempt=-1)
        first = published[0]
        assert first["overall"] == "restarting"
        assert (first["in"], first["out"], first["audio"]) == ("restarting", "restarting", "restarting")
        await asyncio.wait_for(sup._restart_task, timeout=15)

        assert order == ["stop", "start"]
        assert [s["overall"] for s in published].count("restarting") == 1
    asyncio.run(run())


def test_manual_restart_still_publishes_restarting(monkeypatch):
    """패널의 [재시작](restart())은 그대로 'restarting'을 한 번 발행한다 — 중복 발행만 막았다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        _record_restart_cycle(sup, monkeypatch)
        sup._set_overall("running(process)")
        published = []
        monkeypatch.setattr(sup, "_publish", lambda: published.append(sup.snapshot()["overall"]))
        await sup.restart(delay=0)
        assert published.count("restarting") == 1
    asyncio.run(run())


def test_lifecycle_busy_covers_the_restart_gap(monkeypatch):
    """lifecycle_busy는 수명 잠금을 쥔 동안 참이다 — 다시 시작의 정지 뒤·기동 전(프로세스가 하나도 없는 틈)도 참이라, 컨셉 만들기(로컬)가 그 틈에
    같은 LLAMA_PORT로 임시 대화 엔진을 띄우지 않는다(concept_gen.generate, 5c Task 2 보강 재검토). 끝나면 풀린다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        seen = []
        real_stop = sup._stop_locked

        async def stop_locked(*args, **kwargs):
            await real_stop(*args, **kwargs)
            seen.append(("stopped", sup.lifecycle_busy, any(mp.alive for mp in sup.procs.values())))

        async def start_locked():
            seen.append(("start", sup.lifecycle_busy))

        monkeypatch.setattr(sup, "_stop_locked", stop_locked)
        monkeypatch.setattr(sup, "_start_locked", start_locked)
        assert sup.lifecycle_busy is False
        await sup.restart(delay=0)
        assert seen == [("stopped", True, False), ("start", True)], "정지와 기동 사이 — 프로세스는 없지만 수명 잠금은 쥐어져 있다"
        assert sup.lifecycle_busy is False
    asyncio.run(run())


def test_restart_request_does_not_tear_down_a_newer_session(monkeypatch):
    """예약 뒤 새 세션이 먼저 떴다면(세대 변경) 구세대 요청은 아무것도 하지 않는다 — 세대 토큰 규칙."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)

        await sup._on_finished("main", RESTART_EXIT_CODE, sup._generation, attempt=-1)
        task = sup._restart_task
        sup._generation += 1          # 예약이 락을 잡기 전에 새 세션이 떴다
        await asyncio.wait_for(task, timeout=15)

        assert order == []
    asyncio.run(run())


def test_stale_generation_restart_exit_is_ignored(monkeypatch):
    """구세대 메인의 75 종료 이벤트는 재시작을 예약하지 않는다(_on_finished 세대 가드)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        order = _record_restart_cycle(sup, monkeypatch)
        sup._generation = 5
        sup._set_overall("running(process)")

        await sup._on_finished("main", RESTART_EXIT_CODE, 4, attempt=-1)

        assert sup._restart_task is None and order == []
        assert sup.snapshot()["overall"] == "running(process)"
    asyncio.run(run())


# ── 정지 경로의 포트 정리 (보고서 D1) ────────────────────────────────────────────
# 정지 때 포트 정리는 기동 검사와 같은 규칙을 따른다 — 꺼진 TTS·ASR(그리고 API 모드의 LLM) 포트는 남의 것일 수 있어
# 건드리지 않는다. 서비스 하나의 정지가 터져도(권한 거부 등) 나머지 정지와 상태 정리는 끝까지 간다.

def _record_freed(monkeypatch) -> list:
    """세 모듈의 force_free_port를 기록 대역으로 바꾼다 — 실포트는 건드리지 않는다."""
    freed: list[int] = []
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: freed.append(port) or True)
    return freed


def test_stop_skips_ports_of_disabled_tts_and_asr(monkeypatch):
    """꺼진 TTS·ASR의 포트는 정지 때도 정리하지 않는다 — 한 번도 안 켠 서비스 포트를 쓰는 남의 프로그램을 건드리지 않게."""
    freed = _record_freed(monkeypatch)
    _set_tts_mode(monkeypatch, 0)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        await sup._stop_locked()
        return sup

    sup = asyncio.run(run())
    assert server_config.PORTS.TTS_PORT not in freed
    assert server_config.PORTS.ASR_PORT not in freed
    assert {sup.port, server_config.PORTS.AUDIO_SERVER_PORT, server_config.PORTS.LLAMA_PORT} <= set(freed)


def test_stop_frees_ports_of_enabled_tts_and_asr(monkeypatch):
    freed = _record_freed(monkeypatch)
    _set_tts_mode(monkeypatch, 1)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)

    async def run():
        await Supervisor(_bus_with_loop(), workdir=".")._stop_locked()

    asyncio.run(run())
    assert server_config.PORTS.TTS_PORT in freed and server_config.PORTS.ASR_PORT in freed


def test_stop_frees_port_of_a_disabled_service_whose_process_still_runs(monkeypatch):
    """켠 채 띄운 TTS를 설정에서 끄고 [설정 적용]으로 재시작하는 순간처럼, 우리 프로세스가 아직 떠 있으면 그 포트는 우리 것이다."""
    freed = _record_freed(monkeypatch)
    _set_tts_mode(monkeypatch, 0)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        await sup.procs["tts"].spawn(sys.executable, SLEEPER, cwd=".", env=None)
        await asyncio.wait_for(sup._stop_locked(), timeout=30)
        return sup

    sup = asyncio.run(run())
    assert not sup.procs["tts"].alive
    assert server_config.PORTS.TTS_PORT in freed


def test_stop_keeps_going_when_one_service_fails_to_stop(monkeypatch):
    """서비스 하나의 정지가 예외로 끝나도 나머지 정지·상태 정리는 끝까지 간다 — 예전엔 중간에 끊겨 정지 표시가 남지 않았다."""
    freed = _record_freed(monkeypatch)
    _set_tts_mode(monkeypatch, 1)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")

        async def boom(port, timeout=2.0):
            raise RuntimeError("AccessDenied")

        monkeypatch.setattr(sup.procs["llm"], "stop", boom)
        sup._set_overall("running(process)")
        with _capture_system_log() as records:
            await asyncio.wait_for(sup._stop_locked(), timeout=30)
        return sup, records

    sup, records = asyncio.run(run())
    assert server_config.PORTS.TTS_PORT in freed and server_config.PORTS.ASR_PORT in freed
    assert sup.snapshot()["overall"] == "stopped"
    assert any("정지 중 오류" in m for m in _messages(records))


def _denying_psutil(ports):
    """모든 포트를 다른 계정·관리자 프로세스(pid 4)가 쥐고, 이름·실행 파일·명령줄·종료가 모두 거부되는 psutil 대역."""
    import types as _types
    error = type("Error", (Exception,), {})
    denied = type("AccessDenied", (error,), {})
    no_such = type("NoSuchProcess", (error,), {})
    touched: list[int] = []

    class Proc:
        def __init__(self, pid):
            self.pid = pid

        def _deny(self, *a, **kw):
            raise denied(self.pid)

        exe = cmdline = name = children = terminate = kill = _deny

    def net_connections(kind="inet"):
        return [_types.SimpleNamespace(laddr=_types.SimpleNamespace(port=p), status="LISTEN", pid=4) for p in ports]

    fake = _types.SimpleNamespace(Error=error, AccessDenied=denied, NoSuchProcess=no_such, CONN_LISTEN="LISTEN",
                                  net_connections=net_connections, Process=Proc,
                                  wait_procs=lambda procs, timeout=None: ([], list(procs)))
    return fake, touched


def test_stop_reaches_every_port_when_listeners_deny_access(monkeypatch):
    """다섯 포트를 모두 권한 밖 프로세스가 쥐어 조회·종료가 거부돼도 정지는 끝까지 간다 — 그 프로세스들은 그대로 둔다."""
    import Core.runtime.process_utils as process_utils
    _set_tts_mode(monkeypatch, 1)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    ports = [server_config.PORTS.MAIN_SERVER_PORT, server_config.PORTS.AUDIO_SERVER_PORT,
             server_config.PORTS.LLAMA_PORT, server_config.PORTS.TTS_PORT, server_config.PORTS.ASR_PORT]
    fake, _ = _denying_psutil(ports)
    monkeypatch.setattr(process_utils, "psutil", fake)
    monkeypatch.setattr(process_utils, "PORT_RETRY_WAIT_S", 0.0)

    lg = logging.getLogger("system.process_utils")
    handler = _LogCatcher()
    lg.addHandler(handler)
    prev = lg.level
    lg.setLevel(logging.DEBUG)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._set_overall("running(process)")
        await asyncio.wait_for(sup._stop_locked(), timeout=30)
        return sup

    try:
        sup = asyncio.run(run())
    finally:
        lg.removeHandler(handler)
        lg.setLevel(prev)
        process_utils.clear_port_conflicts()
    assert sup.snapshot()["overall"] == "stopped"
    warned = [r.getMessage() for r in handler.records if r.levelno >= logging.WARNING]
    for port in ports:
        assert any(f"포트 {port}" in m for m in warned), f"포트 {port} 정리를 건너뛰었다"


def test_startup_port_conflict_diagnosis_names_the_program(monkeypatch):
    """기동 전 검사가 남의 프로그램 때문에 멈추면 [진단]에 그 프로그램 이름·PID·포트가 실린다 — 강제로 끄지 않는다."""
    from Core.runtime.process_utils import PortHolder
    _port_stubs(monkeypatch, free=False, can_free=False)
    monkeypatch.setattr("Core.manager.supervisor_launch.port_conflict",
                        lambda port: [PortHolder(4321, "foo.exe", False)])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        with _capture_system_log() as records:
            await asyncio.wait_for(sup._start_locked(), timeout=30)
        return sup, records

    sup, records = asyncio.run(run())
    msgs = _messages(records)
    assert any("[진단] 원인:" in m and "foo.exe" in m and "PID" not in m for m in msgs)
    assert any("[진단] 자세히:" in m and "foo.exe(PID 4321)" in m and str(sup.port) in m for m in msgs)
    assert any("[진단] 해결:" in m and "대신 끄지 않" in m for m in msgs)
    snap = sup.snapshot()
    assert snap["overall"] == "오류 발생" and snap["diagnosis"]["code"] == "port_held"


def test_startup_port_failure_without_known_program_keeps_generic_diagnosis(monkeypatch):
    """누가 쥐었는지 모르면(우리 고아를 끝내 못 끈 경우 등) '통로(포트)를 비우지 못했다'는 진단(port_stuck)을 남긴다."""
    _port_stubs(monkeypatch, free=False, can_free=False)
    monkeypatch.setattr("Core.manager.supervisor_launch.port_conflict", lambda port: [])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        with _capture_system_log() as records:
            await asyncio.wait_for(sup._start_locked(), timeout=30)
        return sup, records

    sup, records = asyncio.run(run())
    msgs = _messages(records)
    assert any("[진단] 원인:" in m and "비우지 못했습니다" in m for m in msgs)
    assert any("[진단] 자세히:" in m and str(sup.port) in m for m in msgs)
    assert sup.snapshot()["diagnosis"]["code"] == "port_stuck"


def test_diagnosis_rides_on_the_status_snapshot_and_clears_on_user_stop(monkeypatch):
    """진단은 상태 스냅샷(status 이벤트·/api/state.status)의 diagnosis로 나간다 — 웹 홈 '문제' 카드가 로그 줄 대신 이것을
    그린다(스펙 2026-10-13 control-panel-ui §6-1). 사용자가 [중지]하면 오류 표시와 함께 지운다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        q = bus.subscribe()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        mp.pipeline.recent.extend(["ggml_vulkan: failed to allocate device memory"])
        sup._log_failure_diagnosis("LLM", mp, 1)
        diag = sup.snapshot()["diagnosis"]
        assert diag["code"] == "out_of_memory"
        assert diag["action"] == {"kind": "tab", "target": "llm", "key": ""}
        assert diag["summary_i18n"]["tpl"] == diag["summary"] and "Q4_K_M" in diag["detail"]
        assert diag["evidence"] == ["ggml_vulkan: failed to allocate device memory"]
        while True:                                    # 진단을 실은 status 이벤트가 나간다
            ev = await asyncio.wait_for(q.get(), timeout=1)
            if ev["type"] == "status":
                break
        assert ev["payload"]["diagnosis"]["code"] == "out_of_memory"
        await asyncio.wait_for(sup.stop(), timeout=30)
        assert sup.snapshot()["diagnosis"] is None
    asyncio.run(run())


def test_new_start_clears_the_previous_diagnosis(monkeypatch):
    """[시작]을 다시 누르면 지난 진단부터 지우고 바로 알린다 — 기동 단계가 처음 상태를 내보낼 때까지 지난 문제 카드가 남지
    않게(검토 보강). 이번 기동이 새 진단을 남기지 않으면 문제 카드가 사라진다."""
    from Core.runtime import failure_diagnosis as fd

    async def run():
        bus = _bus_with_loop()
        q = bus.subscribe()
        sup = Supervisor(bus, workdir=".")
        sup._report_diagnosis(fd.port_stuck(3545))
        assert sup.snapshot()["diagnosis"]["code"] == "port_stuck"
        order = []                                     # 기동 중 발행(status의 진단 code)과 환경 준비의 순서 — 동기 기록
        real_publish = bus.publish

        def recording_publish(type_, payload):
            if type_ == "status":
                order.append(payload["diagnosis"] and payload["diagnosis"]["code"])
            real_publish(type_, payload)
        monkeypatch.setattr(bus, "publish", recording_publish)
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_prepare_environment", lambda: order.append("env") or {})

        async def no_llm(env, env_llm):
            return False
        monkeypatch.setattr(sup, "_start_llm", no_llm)
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        assert order == [None, "env"]                  # 기동 첫머리 — 기동 단계가 상태를 바꾸기 전에 '진단 없음'을 알렸다
        while True:                                    # 구독자는 실패 때의 진단 뒤에 '진단 없음' status 이벤트를 받는다
            ev = await asyncio.wait_for(q.get(), timeout=1)
            if ev["type"] == "status" and ev["payload"]["diagnosis"] is None:
                break
        return sup

    assert asyncio.run(run()).snapshot()["diagnosis"] is None


def test_each_report_gets_its_own_seq():
    """보고마다 번호(seq)가 바뀐다 — 같은 실패가 두 번 나도 웹이 '닫은 그 진단'과 '새로 난 진단'을 가른다(검토 보강)."""
    from Core.runtime import failure_diagnosis as fd

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._report_diagnosis(fd.port_stuck(3545))
        first = sup.snapshot()["diagnosis"]
        sup._report_diagnosis(fd.port_stuck(3545))
        second = sup.snapshot()["diagnosis"]
        assert isinstance(first["seq"], int) and isinstance(second["seq"], int) and second["seq"] != first["seq"]
        assert {k: v for k, v in first.items() if k != "seq"} == {k: v for k, v in second.items() if k != "seq"}
    asyncio.run(run())


def test_a_failing_report_never_blocks_the_error_path(monkeypatch):
    """진단 보고 자체가 터져도 예외를 밖으로 내지 않는다 — 실행 실패 처리(_spawn) 안에서 불리므로, 터지면 오류 표시·형제 정리를
    건너뛴다(검토 보강). 못 만든 진단은 싣지 않는다 — 뒤의 발행(상태 스냅샷)이 그 진단 때문에 터지지 않게."""
    class _Broken:
        summary = advice = detail = "broken"
        evidence = []

        def to_payload(self):
            raise RuntimeError("payload exploded")

    async def run():
        _no_port_cleanup(monkeypatch)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr("Core.runtime.failure_diagnosis.spawn_failed", lambda name, error: _Broken())
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)
        with _capture_system_log() as records:
            ok = await asyncio.wait_for(sup._spawn("main", "___no_such_program___", [], ".", None), timeout=20)
        assert ok is False
        assert not sup.procs["llm"].alive                     # 형제 정리까지 갔다
        snap = sup.snapshot()
        assert snap["overall"] == "오류 발생" and snap["error_hint"] is True and snap["diagnosis"] is None
        assert any("[진단] 보고 실패" in m for m in _messages(records))
    asyncio.run(run())


# ── TTS 기동 크래시 1회 재시도 (보고서 D4) ─────────────────────────────────────
# 실측 10회 기동 중 1회 TTS가 시작 4.5초 뒤 0xC0000005로 죽었다(원인 미확정). 준비(포트 열림) 전의 비정상 종료면
# 같은 기동 인자·같은 키로 한 번만 다시 띄운다. 두 번째도 죽거나 준비 뒤에 죽으면 예전처럼 전체 정리.
ACCESS_VIOLATION = 0xC0000005


def _tts_retry_sup(monkeypatch, delay: float = 0.01):
    """TTS 켬 + 실제 _start_tts(기동은 대역 기록) — 재시도가 쓸 기동 인자·키를 만든다. (sup, spawn 기록)을 준다."""
    _no_port_cleanup(monkeypatch)
    _set_tts_mode(monkeypatch, 1)
    monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", -1, raising=False)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    monkeypatch.setattr("Core.manager.supervisor.TTS_BOOT_RETRY_DELAY_S", delay)
    sup = Supervisor(_bus_with_loop(), workdir=".")
    calls = _capture_spawn(sup, monkeypatch)
    return sup, calls


def _tts_calls(calls):
    return [c for c in calls if c["name"] == "tts"]


def test_tts_crash_before_ready_is_retried_once_with_the_same_key(monkeypatch):
    """준비 전 크래시 → 3초(테스트는 짧게) 뒤 같은 인자·같은 키로 한 번 다시 띄운다 — 오류 표시·[진단] 없음.
    키는 메인 서버 env에 이미 실려 있으므로 새로 만들면 메인이 TTS에 못 붙는다(S3 보조 서버 키)."""
    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        sup._set_overall("running(process)")
        with _capture_system_log() as records:
            await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
            task = sup._tts_retry_task
            assert task is not None, "재시도가 예약되지 않았다"
            await asyncio.wait_for(task, timeout=10)
        return sup, calls, records

    sup, calls, records = asyncio.run(run())
    first, second = _tts_calls(calls)
    assert (second["program"], second["args"], second["cwd"]) == (first["program"], first["args"], first["cwd"])
    assert second["env"]["TTS_API_KEY"] == first["env"]["TTS_API_KEY"] == sup._child_api_keys["TTS_API_KEY"]
    msgs = _messages(records)
    assert sum("TTS 기동 실패 — 한 번 다시 시도합니다" in m for m in msgs) == 1
    assert not any("[진단]" in m for m in msgs)
    snap = sup.snapshot()
    assert snap["overall"] == "running(process)" and snap["error_hint"] is False and snap["tts"] == "booting"


def test_second_tts_crash_before_ready_tears_everything_down(monkeypatch):
    """다시 띄운 TTS도 준비 전에 죽으면 예전처럼 [진단]을 남기고 전체를 정리한다 — 세 번째 기동은 없다."""
    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        sup._set_overall("running(process)")
        with _capture_system_log() as records:
            await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
            await asyncio.wait_for(sup._tts_retry_task, timeout=10)
            await asyncio.wait_for(
                sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1), timeout=30)
        return sup, calls, records

    sup, calls, records = asyncio.run(run())
    assert len(_tts_calls(calls)) == 2
    snap = sup.snapshot()
    assert snap["overall"] == "오류 발생" and snap["error_hint"] is True and snap["tts"] == "error"
    msgs = _messages(records)
    assert sum("한 번 다시 시도합니다" in m for m in msgs) == 1
    assert any("TTS 서버 비정상 종료" in m for m in msgs) and any("[진단] 원인:" in m for m in msgs)
    assert sup._tts_retry_task is None


def test_tts_crash_after_ready_restarts_only_tts_and_keeps_the_server(monkeypatch):
    """준비(포트 열림) 뒤 실행 중에 죽은 TTS는 서버 전체를 내리지 않고 그 프로세스만 같은 인자·같은 키로 다시 띄운다
    (점검 2026-11-17 S-12 — 예전에는 대화 모델까지 내리고 다시 켜지 않았다). 조용히 되살리지 않는다 — 경고 줄과 '준비 중' 램프.
    준비 뒤 램프가 잠깐 booting으로 흔들려 있었어도 '준비 전 크래시'(D4 한 번 재시도)가 아니라 이 길로 간다."""
    monkeypatch.setattr("Core.manager.supervisor.AUX_RESTART_DELAY_S", 0.01)

    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        sup._set_overall("running(process)")
        sup._set_service_quiet("llm", "running")
        sup._set_service_quiet("tts", "running")       # 헬스 폴러가 포트 열림을 본 것과 같다
        sup._set_service_quiet("tts", "booting")       # 이후 프로브 흔들림
        with _capture_system_log() as records:
            await asyncio.wait_for(
                sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1), timeout=30)
            task = sup._aux_restart_tasks.get("tts")
            assert task is not None, "다시 띄우기가 예약되지 않았다"
            await asyncio.wait_for(task, timeout=10)
        return sup, calls, records

    sup, calls, records = asyncio.run(run())
    first, second = _tts_calls(calls)
    assert (second["program"], second["args"], second["cwd"]) == (first["program"], first["args"], first["cwd"])
    assert second["env"]["TTS_API_KEY"] == first["env"]["TTS_API_KEY"] == sup._child_api_keys["TTS_API_KEY"]
    snap = sup.snapshot()
    assert snap["overall"] == "running(process)" and snap["error_hint"] is False and snap["diagnosis"] is None
    assert snap["tts"] == "booting" and snap["llm"] == "running"            # 대화 모델은 그대로
    msgs = _messages(records)
    assert sum("실행 중에 종료됨" in m and "(1/2)" in m and "목소리가 잠시 멈춥니다" in m for m in msgs) == 1
    assert any("[TTS] 프로세스를 다시 띄웠습니다" in m for m in msgs) and not any("[진단]" in m for m in msgs)
    assert sup._tts_retry_task is None and sup._aux_restart_tasks == {}


def test_aux_runtime_restarts_are_capped_then_everything_is_torn_down(monkeypatch):
    """실행 중 크래시의 다시 띄우기는 기동 한 번에 AUX_RESTART_MAX번까지 — 그 뒤에도 죽으면 예전처럼 [진단]과 전체 정리
    (되풀이해 죽는 원인을 끝없이 되살리지 않는다). 다음 기동(_start_tts)은 다시 0부터."""
    from Core.manager.supervisor import AUX_RESTART_MAX
    monkeypatch.setattr("Core.manager.supervisor.AUX_RESTART_DELAY_S", 0.01)

    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        sup._set_overall("running(process)")
        sup._set_service_quiet("tts", "running")
        with _capture_system_log() as records:
            for _ in range(AUX_RESTART_MAX):
                await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
                await asyncio.wait_for(sup._aux_restart_tasks["tts"], timeout=10)
            assert sup.snapshot()["overall"] == "running(process)"
            await asyncio.wait_for(
                sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1), timeout=30)
        torn = sup.snapshot()
        count = len(_tts_calls(calls))
        assert await sup._start_tts({}, sys.executable)                     # 다음 기동
        return sup, torn, count, records

    sup, torn, count, records = asyncio.run(run())
    assert count == 1 + AUX_RESTART_MAX
    assert torn["overall"] == "오류 발생" and torn["error_hint"] is True and torn["tts"] == "error"
    msgs = _messages(records)
    assert any("TTS 서버 비정상 종료" in m for m in msgs) and any("[진단] 원인:" in m for m in msgs)
    assert sup._aux_restarts["tts"] == 0


def test_asr_crash_after_ready_restarts_only_asr_with_the_same_key(monkeypatch, tmp_path):
    """음성 인식(ASR) 프로세스도 같다 — 준비(/health 200)를 본 뒤 죽으면 그 프로세스만 같은 인자(같은 키)로 다시 띄운다.
    준비 전에 죽은 ASR은 예전처럼 전체 정리(기동 실패는 원인을 보여 줘야 한다)."""
    monkeypatch.setattr("Core.manager.supervisor.AUX_RESTART_DELAY_S", 0.01)

    async def run(ready: bool):
        _no_port_cleanup(monkeypatch)
        _set_tts_mode(monkeypatch, 0)
        _asr_ready(monkeypatch, tmp_path)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        _cuda_decision(sup, [])
        assert await sup._start_asr({})
        sup._set_overall("running(process)")
        if ready:
            sup._set_service_quiet("asr", "running")
        await asyncio.wait_for(sup._on_finished("asr", 3, sup._generation, attempt=-1), timeout=30)
        task = sup._aux_restart_tasks.get("asr")
        if task is not None:
            await asyncio.wait_for(task, timeout=10)
        return sup, [c for c in calls if c["name"] == "asr"]

    sup, asr_calls = asyncio.run(run(ready=True))
    first, second = asr_calls
    assert (second["program"], second["args"], second["cwd"]) == (first["program"], first["args"], first["cwd"])
    assert sup._child_api_keys["ASR_API_KEY"] in second["args"]              # 메인 서버가 든 키 그대로
    assert sup.snapshot()["overall"] == "running(process)" and sup.snapshot()["asr"] == "booting"

    sup, asr_calls = asyncio.run(run(ready=False))
    assert len(asr_calls) == 1 and sup.snapshot()["overall"] == "오류 발생"


def test_aux_restart_is_dropped_when_stopped_during_the_delay(monkeypatch):
    """다시 띄우기를 기다리는 사이 [정지]가 들어오면 다시 띄우지 않는다(사용자 결정 존중) — 예약 태스크는 정지가 거둔다."""
    monkeypatch.setattr("Core.manager.supervisor.AUX_RESTART_DELAY_S", 0.3)

    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        sup._set_service_quiet("tts", "running")
        await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
        await asyncio.wait_for(sup.stop(), timeout=30)
        await asyncio.sleep(0.6)
        return sup, calls

    sup, calls = asyncio.run(run())
    assert len(_tts_calls(calls)) == 1 and sup._aux_restart_tasks == {}
    assert sup.snapshot()["overall"] == "stopped"


def test_aux_restart_is_dropped_for_a_newer_session(monkeypatch):
    """다시 띄우기가 락을 잡기 전에 새 세션이 떴으면(세대 변경) 구세대 예약은 아무것도 하지 않는다 — 세대 토큰 규칙."""
    monkeypatch.setattr("Core.manager.supervisor.AUX_RESTART_DELAY_S", 0.05)

    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        sup._set_service_quiet("tts", "running")
        await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
        task = sup._aux_restart_tasks["tts"]
        sup._generation += 1
        await asyncio.wait_for(task, timeout=10)
        return calls

    assert len(_tts_calls(asyncio.run(run()))) == 1


def test_tts_retry_is_dropped_when_stopped_during_the_delay(monkeypatch):
    """재시도를 기다리는 사이 [정지]가 들어오면 다시 띄우지 않는다(사용자 결정 존중)."""
    async def run():
        sup, calls = _tts_retry_sup(monkeypatch, delay=0.3)
        assert await sup._start_tts({}, sys.executable)
        await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
        await asyncio.wait_for(sup.stop(), timeout=30)
        await asyncio.sleep(0.6)
        return sup, calls

    sup, calls = asyncio.run(run())
    assert len(_tts_calls(calls)) == 1
    assert sup.snapshot()["overall"] == "stopped"


def test_tts_retry_is_dropped_for_a_newer_session(monkeypatch):
    """재시도가 락을 잡기 전에 새 세션이 떴으면(세대 변경) 구세대 재시도는 아무것도 하지 않는다 — 세대 토큰 규칙."""
    async def run():
        sup, calls = _tts_retry_sup(monkeypatch, delay=0.05)
        assert await sup._start_tts({}, sys.executable)
        await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
        task = sup._tts_retry_task
        sup._generation += 1
        await asyncio.wait_for(task, timeout=10)
        return calls

    assert len(_tts_calls(asyncio.run(run()))) == 1


def test_tts_retry_state_resets_on_the_next_start(monkeypatch):
    """재시도 기회는 기동마다 한 번 — 다음 기동(_start_tts)은 다시 한 번의 기회를 갖는다(지난 세션 상태를 끌고 가지 않는다)."""
    async def run():
        sup, calls = _tts_retry_sup(monkeypatch)
        assert await sup._start_tts({}, sys.executable)
        await sup._on_finished("tts", ACCESS_VIOLATION, sup._generation, attempt=-1)
        await asyncio.wait_for(sup._tts_retry_task, timeout=10)
        assert sup._tts_retry_used is True
        assert await sup._start_tts({}, sys.executable)
        return sup

    sup = asyncio.run(run())
    assert sup._tts_retry_used is False and sup._tts_ready_seen is False


def test_tts_boot_crash_retry_with_real_children(monkeypatch):
    """실제 감시 태스크 경로: 준비 전에 죽는 자식 → 한 번 다시 띄움 → 또 죽음 → 전체 정리(오류 표시)."""
    _no_port_cleanup(monkeypatch)
    _set_tts_mode(monkeypatch, 1)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    monkeypatch.setattr("Core.manager.supervisor.TTS_BOOT_RETRY_DELAY_S", 0.05)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        spawned = []
        real_spawn = sup.procs["tts"].spawn

        async def counting_spawn(*a, **kw):
            spawned.append(a)
            await real_spawn(*a, **kw)

        monkeypatch.setattr(sup.procs["tts"], "spawn", counting_spawn)
        sup._tts_launch = (sys.executable, ["-c", "import sys; sys.exit(3)"], ".", None)
        sup._set_overall("running(process)")
        with _capture_system_log() as records:
            assert await sup._spawn("tts", *sup._tts_launch)
            for _ in range(300):
                if sup.snapshot()["overall"] == "오류 발생" and not sup._waiters:
                    break
                await asyncio.sleep(0.05)
        return sup, spawned, records

    sup, spawned, records = asyncio.run(run())
    assert len(spawned) == 2
    assert sup.snapshot()["overall"] == "오류 발생"
    assert sum("한 번 다시 시도합니다" in m for m in _messages(records)) == 1


# ── 로그인으로 뜬 패널(pythonw)의 자식 파이썬 (묶음 S11 사용자 결정) ───────────────────────
def test_child_python_is_the_console_interpreter_when_the_panel_runs_on_pythonw(monkeypatch, tmp_path):
    """로그인으로 뜬 패널은 pythonw.exe다 — 메인·TTS는 같은 폴더의 python.exe로 띄워 창 없는 콘솔(console_child_flags)을
    물려받게 한다(pythonw 자식은 콘솔이 아예 없어 그 자식이 띄우는 콘솔 프로그램마다 창이 뜬다). 명시한 python_exe는
    그대로."""
    pyw, py = tmp_path / "pythonw.exe", tmp_path / "python.exe"
    pyw.write_bytes(b"")
    py.write_bytes(b"")
    monkeypatch.setattr(sys, "executable", str(pyw))

    async def run():
        plain = Supervisor(_bus_with_loop(), workdir=".")._pick_python_exe()
        pinned = Supervisor(_bus_with_loop(), workdir=".", python_exe=str(pyw))._pick_python_exe()
        return plain, pinned

    assert asyncio.run(run()) == (str(py), str(pyw))


# ── 메인 비정상 종료도 형제까지 정리 (조사 A2 #15) ─────────────────────────────

def test_main_abnormal_exit_tears_down_the_other_services(monkeypatch):
    """75가 아닌 비-0 코드로 메인이 죽으면 다른 서비스와 같은 오류 정리 — LLM·TTS가 VRAM을 쥔 채 남지 않는다.
    (예전엔 표시만 stopped로 바꿔 LLM이 고아처럼 계속 돌았다.)"""
    async def run():
        _no_port_cleanup(monkeypatch)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)
        sup._set_overall("running(process)")
        with _capture_system_log() as records:
            await asyncio.wait_for(sup._on_finished("main", 1, sup._generation, attempt=-1), timeout=30)
        return sup, records

    sup, records = asyncio.run(run())
    assert not sup.procs["llm"].alive
    assert sup._restart_task is None
    snap = sup.snapshot()
    assert snap["overall"] == "오류 발생" and snap["error_hint"] is True
    assert (snap["in"], snap["out"]) == ("stopped", "stopped")
    msgs = _messages(records)
    assert any("Main 서버 비정상 종료 (exit code=1)" in m for m in msgs)
    assert any("[진단] 원인:" in m for m in msgs)


def test_main_clean_exit_outside_stop_only_marks_stopped(monkeypatch):
    """메인이 스스로 0으로 끝나면(콘솔 Ctrl+C 등) 예전 그대로 표시만 정지 — 오류 정리는 비-0 코드에만 건다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert await sup._spawn("llm", sys.executable, SLEEPER, ".", None)
        sup._set_overall("running(process)")
        await sup._on_finished("main", 0, sup._generation, attempt=-1)
        alive = sup.procs["llm"].alive
        await asyncio.wait_for(sup.stop(), timeout=30)
        return sup, alive

    sup, llm_alive_after_exit = asyncio.run(run())
    assert llm_alive_after_exit is True
    assert sup.snapshot()["error_hint"] is False


def test_start_llm_refused_launch_logs_diagnosis_and_returns_false(monkeypatch):
    """기동 인자 조립이 LlmLaunchRefused(텐서 병렬 + LoRA인데 합친 모델 없음 등)를 던지면 — 프로세스를 띄우지 않고
    [진단] 줄(원인·해결·자세히)·상태의 diagnosis와 오류 상태로 끝난다(모델 파일 검증 실패와 같은 모양, 자동 폴백 없음)."""
    async def run():
        from Core.manager.supervisor_launch import LlmLaunchRefused
        from Core.runtime.failure_diagnosis import Diagnosis
        _stub_llm_resolvers(monkeypatch, lora_path="D:/m/l.lora.gguf")
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        def refuse(**kw):
            raise LlmLaunchRefused(Diagnosis(summary="원인X", advice="해결Y", detail="자세히Z", code="merged_model_needed"))

        monkeypatch.setattr(sup, "_build_llm_invocation", refuse)
        with _capture_system_log() as records:
            assert await sup._start_llm({}, {}) is False
        msgs = _messages(records)
        assert "❌ LLM 서버 시작 실패" in msgs
        assert "[진단] 원인: 원인X" in msgs and "[진단] 해결: 해결Y" in msgs and "[진단] 자세히: 자세히Z" in msgs
        assert calls == [], "거부되면 llama-server를 띄우지 않는다"
        snap = sup.snapshot()
        assert snap["error_hint"] is True and snap["overall"] == "오류 발생"
        assert snap["diagnosis"]["code"] == "merged_model_needed"
    asyncio.run(run())


def test_model_file_check_failure_reports_a_model_diagnosis(tmp_path, monkeypatch):
    """고른 모델 폴더에 필요한 파일(mmproj 등)이 없으면 대화 모델 탭으로 가는 진단(model_files_invalid) — 사유 원문은 자세히."""
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(server_config.LLM, "MMPROJ_PATH", "", raising=False)
    monkeypatch.setattr(server_config.LLM, "LORA_PATH", "", raising=False)
    monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", False, raising=False)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        with _capture_system_log() as records:
            assert sup._resolve_llm_models() is None
        return sup, _messages(records)

    sup, msgs = asyncio.run(run())
    diag = sup.snapshot()["diagnosis"]
    assert diag["code"] == "model_files_invalid"
    assert diag["action"] == {"kind": "tab", "target": "llm", "key": ""}
    assert diag["detail_i18n"]["tpl"] == "모델 파일 검증 실패 — {0}"
    assert any(m.startswith("[진단] 자세히: 모델 파일 검증 실패 — ") for m in msgs)


def test_asr_backend_failure_reports_a_speech_engine_diagnosis(monkeypatch):
    """대화가 외부 서비스라 음성 인식이 백엔드를 따로 고르다 실패하면 — 음성 인식 엔진 진단(예외 원문은 자세히)."""
    def boom(*a, **kw):
        raise FileNotFoundError("no llama")
    monkeypatch.setattr("Core.manager.supervisor_launch.backend_select.decide", boom)
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: [])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert await sup._decide_asr_backend() is None
        return sup

    diag = asyncio.run(run()).snapshot()["diagnosis"]
    assert diag["code"] == "asr_engine_unavailable" and "FileNotFoundError: no llama" in diag["detail"]


@pytest.mark.parametrize("with_error", [False, True], ids=["no_binary", "decision_error"])
def test_asr_backend_decision_without_binary_reports_its_reason_nested(monkeypatch, with_error):
    """음성 인식이 백엔드를 따로 고른 결정이 바이너리 없이 오면 — 음성 인식 엔진 진단의 자세히에 결정의 오류(decision.error)를,
    오류가 비었으면 'llama-server 바이너리 없음'을 중첩 문구로 싣는다(웹이 원문 대신 번역한다)."""
    from Core.LlamaCpp.backend_select import BackendDecision
    from Core.runtime.ui_text import ui_text
    error = ui_text("Vulkan 바이너리 준비 실패 — {0}", "boom") if with_error else ""
    monkeypatch.setattr("Core.manager.supervisor_launch.backend_select.decide",
                        lambda *a, **kw: BackendDecision(VULKAN, None, ui_text("설정"), error=error))
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: [])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert await sup._decide_asr_backend() is None
        return sup

    diag = asyncio.run(run()).snapshot()["diagnosis"]
    reason = ({"tpl": "Vulkan 바이너리 준비 실패 — {0}", "args": ["boom"]} if with_error
              else {"tpl": "llama-server 바이너리 없음", "args": []})
    assert diag["code"] == "asr_engine_unavailable"
    assert diag["detail_i18n"] == {"tpl": "음성인식용 llama-server 준비 실패 — {0}", "args": [reason]}


# ── 수명 잠금 안의 블로킹 작업(run_while_idle — 데이터 되돌리기) ──────────────────────────
def test_run_while_idle_runs_after_an_error_shutdown_when_nothing_is_alive():
    """오류로 멈춘 뒤(overall "오류 발생", 자식은 모두 내려감)에도 돈다 — overall 글자가 아니라 떠 있는 자식으로 가른다."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._overall = "오류 발생"
        assert await sup.run_while_idle(lambda a, b: a + b, 2, 3) == (True, 5)
        assert not sup._lock.locked()
    asyncio.run(run())


def test_run_while_idle_refuses_while_any_child_is_alive():
    """자식이 하나라도 떠 있으면(메인이 아니어도 — 기동 중인 목소리 서버 등) 작업을 돌리지 않고 (False, None)."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup.procs["tts"].proc = SimpleNamespace(returncode=None)       # 떠 있는 자식(대역)
        called = []
        assert await sup.run_while_idle(called.append, "x") == (False, None)
        assert called == [] and not sup._lock.locked()
    asyncio.run(run())


def test_start_waits_until_run_while_idle_finishes():
    """되돌리기(스레드)가 도는 동안 [시작]은 수명 잠금에서 기다린다 — 기동이 같은 DB 파일을 함께 열지 않게."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        started, release, order = threading.Event(), threading.Event(), []

        def work():
            started.set()
            release.wait(10)
            order.append("restore")
            return "done"

        async def fake_start_locked():
            order.append("start")

        sup._start_locked = fake_start_locked
        job = asyncio.create_task(sup.run_while_idle(work))
        assert await asyncio.to_thread(started.wait, 10)
        start = asyncio.create_task(sup.start())
        await asyncio.sleep(0.05)
        assert order == [] and not start.done()            # 되돌리기가 끝나기 전에는 기동하지 않는다
        release.set()
        assert await asyncio.wait_for(job, 10) == (True, "done")
        await asyncio.wait_for(start, 10)
        assert order == ["restore", "start"]
    asyncio.run(run())


def test_run_while_idle_keeps_the_lock_until_the_thread_ends_even_if_cancelled():
    """기다리던 요청이 취소돼도 스레드는 멈추지 않는다 — 끝날 때까지 잠금을 쥔 채 기다린 뒤 취소를 올린다(그 사이 기동 금지)."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        started, release = threading.Event(), threading.Event()

        def work():
            started.set()
            release.wait(10)

        job = asyncio.create_task(sup.run_while_idle(work))
        assert await asyncio.to_thread(started.wait, 10)
        job.cancel()
        await asyncio.sleep(0.05)
        assert sup._lock.locked() and not job.done()
        release.set()
        done, _ = await asyncio.wait({job}, timeout=10)
        assert job in done and job.cancelled()
        assert not sup._lock.locked()
    asyncio.run(run())


def test_run_while_idle_keeps_the_lock_even_if_cancelled_again_while_waiting():
    """취소가 거듭돼도(첫 취소 뒤 스레드를 기다리는 자리에 또 취소가 닿아도) 잠금을 놓지 않는다 — 스레드가 끝나야 잠금을 놓고
    취소를 올린다(그 사이 [시작]이 같은 데이터 파일을 열지 않게)."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        started, release = threading.Event(), threading.Event()

        def work():
            started.set()
            release.wait(10)

        job = asyncio.create_task(sup.run_while_idle(work))
        assert await asyncio.to_thread(started.wait, 10)
        for _ in range(3):              # 첫 취소는 shield를 기다리던 자리, 나머지는 스레드를 기다리는 자리에 닿는다
            job.cancel()
            await asyncio.sleep(0.05)
            assert sup._lock.locked() and not job.done()
        release.set()
        done, _ = await asyncio.wait({job}, timeout=10)
        assert job in done and job.cancelled()
        assert not sup._lock.locked()
    asyncio.run(run())


def test_run_while_idle_marks_a_failed_job_as_read_after_a_cancel():
    """취소된 뒤 스레드가 예외로 끝나도 그 예외를 읽었다고 표시한다 — 'Task exception was never retrieved' 경고가 남지 않는다."""
    async def run():
        reported = []
        asyncio.get_running_loop().set_exception_handler(lambda loop, context: reported.append(context.get("message")))
        sup = Supervisor(_bus_with_loop(), workdir=".")
        started, release = threading.Event(), threading.Event()

        def work():
            started.set()
            release.wait(10)
            raise OSError("restore failed")

        job = asyncio.create_task(sup.run_while_idle(work))
        assert await asyncio.to_thread(started.wait, 10)
        job.cancel()
        await asyncio.sleep(0.05)
        release.set()
        done, _ = await asyncio.wait({job}, timeout=10)
        assert job in done and job.cancelled() and not sup._lock.locked()
        del job, done                   # 스레드 작업(Task)을 붙든 마지막 참조(취소 예외의 traceback)까지 놓는다
        gc.collect()
        assert not [m for m in reported if "never retrieved" in str(m)]
    asyncio.run(run())


# ── 다시 시작 사이의 '꺼짐' 깜빡임(관리 패널 홈 최종 검토·5c 후속 — 계획 8) ──────────────────────────────────────────────
def test_restart_keeps_restarting_through_the_stop_and_the_pause(monkeypatch):
    """다시 시작은 멈추는 동안·쉬는 동안 "restarting"만 발행한다 — 예전에는 정지 끝에 "stopped"를 내 홈이 0.4초쯤 '서버가 꺼져 있습니다'로,
    캐릭터 탭이 '서버가 꺼져 있다'로 깜빡였다. 기동이 상태를 바꾸지 못하고 끝나면 "stopped"로 내린다(홈 버튼이 잠긴 채 남지 않게)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._set_overall("running(process)")
        published = []
        monkeypatch.setattr(sup, "_publish", lambda: published.append(sup.snapshot()["overall"]))

        async def start_locked():
            published.append("<start>")

        monkeypatch.setattr(sup, "_start_locked", start_locked)
        await sup.restart(delay=0)
        before = published[:published.index("<start>")]
        assert before and set(before) == {"restarting"}, published
        assert published[-1] == "stopped" and sup.snapshot()["overall"] == "stopped", published
    asyncio.run(run())


def test_start_after_a_restart_leaves_restarting_with_the_first_part(monkeypatch, tmp_path):
    """다시 시작의 기동은 첫 부품 램프(켜는 중)가 나가는 프레임에서 "restarting"을 함께 내린다 — 그 프레임부터는 처음 켤 때와 같은
    '켜는 중'(웹 launching)이라 대화 모델을 불러오는 동안 홈의 [중지]를 누를 수 있다. 그 앞 프레임(지난 오류 지우기)은 아직 "restarting"."""
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "vulkan", raising=False)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", -1, raising=False)
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        monkeypatch.setattr("Core.manager.supervisor_launch.init_server_settings", lambda: None)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_poll_health_ready", lambda interval=1.0: None)
        _capture_spawn(sup, monkeypatch)
        sup._set_overall_quiet("restarting")
        frames = []
        monkeypatch.setattr(sup, "_publish", lambda: frames.append((sup.snapshot()["overall"], sup.snapshot()["llm"])))
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        first = next(i for i, (_overall, llm) in enumerate(frames) if llm == "booting")
        assert first > 0 and all(overall == "restarting" for overall, _llm in frames[:first]), frames
        assert frames[first][0] == "stopped", frames
        assert sup._restart_lamp_pending is False
    asyncio.run(run())


def test_restart_lowers_restarting_when_the_start_raises_or_the_pause_is_cancelled(monkeypatch):
    """8단계 검토 — 쉼·기동이 예외나 취소로 끊겨도 "restarting"에 멈춰 있지 않는다(홈의 버튼이 잠긴 채 남지 않게): 끝에서 "stopped"로 내리고
    예외·취소는 그대로 올린다."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        stopped = asyncio.Event()

        async def stop_locked(timeout=2.0, reset_status=True, keep_restarting=False):
            stopped.set()

        async def start_locked():
            raise RuntimeError("start failed")

        monkeypatch.setattr(sup, "_stop_locked", stop_locked)
        monkeypatch.setattr(sup, "_start_locked", start_locked)
        sup._set_overall("running(process)")
        with pytest.raises(RuntimeError, match="start failed"):
            await sup.restart(delay=0)
        assert sup.snapshot()["overall"] == "stopped" and not sup._lock.locked()
        # 쉬는 동안 취소돼도(관리 패널 종료 등)
        sup._set_overall("running(process)")
        stopped.clear()
        task = asyncio.create_task(sup.restart(delay=30))
        await asyncio.wait_for(stopped.wait(), 5)
        await asyncio.sleep(0.05)                 # 쉼(asyncio.sleep(delay))에 들어간다
        assert sup.snapshot()["overall"] == "restarting"
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task
        assert sup.snapshot()["overall"] == "stopped" and not sup._lock.locked()
    asyncio.run(run())


def test_a_booting_lamp_outside_a_restart_start_keeps_restarting(monkeypatch):
    """'켜는 중' 램프가 "restarting"을 내리는 것은 다시 시작의 기동 안에서만이다(_start_locked가 세운 _restart_lamp_pending) — 다시 시작을
    예약한 직후 준비 전 목소리 엔진을 다시 띄우는 램프(_schedule_tts_retry의 booting)가 정지 전에 나가도 "restarting"은 그대로다."""
    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._set_overall("restarting")
        sup._set_service("tts", "booting")
        assert sup.snapshot()["overall"] == "restarting"
        sup._restart_lamp_pending = True             # 다시 시작의 기동 — 첫 '켜는 중' 램프와 함께 내린다
        sup._set_service("asr", "booting")
        assert sup.snapshot()["overall"] == "stopped" and sup._restart_lamp_pending is False
        sup._restart_lamp_pending = True
        sup._set_overall("running(process)")        # 메인 직전 값으로 바뀌면 내릴 차례도 끝난다
        assert sup._restart_lamp_pending is False
    asyncio.run(run())
