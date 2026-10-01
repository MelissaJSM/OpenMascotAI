# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_managed_process.py
# 자식 프로세스 래퍼(Core/manager/managed_process.ManagedProcess)의 묶음 종료 배선과 정지 견고성.
#  - spawn이 띄운 자식을 패널 수명 잡(Core/runtime/job_object)에 넣는다(조사 A2 #15).
#  - stop은 terminate 권한 오류·포트에서 듣는 남의 프로세스의 AccessDenied에도 예외 없이 끝까지 간다(보고서 D1).
# 실포트·실프로세스 종료는 대역으로 막는다 — 띄우는 자식은 이 테스트가 만든 파이썬 sleeper뿐이다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sys
import types

import Core.runtime.process_utils as process_utils
from Core.manager.managed_process import ManagedProcess

SLEEPER = ["-c", "import time; time.sleep(60)"]


def test_spawn_puts_the_child_into_the_panel_job(monkeypatch):
    """띄운 직후 그 pid를 잡에 넣는다 — 패널이 강제 종료돼도 OS가 자식을 함께 끝내게."""
    assigned = []
    monkeypatch.setattr("Core.manager.managed_process.assign_child", lambda pid: assigned.append(pid) or True)

    async def run():
        mp = ManagedProcess("TTS", "[tts-proc]")
        await mp.spawn(sys.executable, ["-c", "print('ok')"], cwd=".", env=None)
        rc = await asyncio.wait_for(mp.wait(), timeout=15)
        return rc, mp.proc.pid

    rc, pid = asyncio.run(run())
    assert rc == 0
    assert assigned == [pid]


def test_spawn_survives_job_assignment_failure(monkeypatch):
    """잡에 못 넣어도(비Windows·권한) 기동은 그대로 이어진다 — 경고는 job_object가 남긴다."""
    monkeypatch.setattr("Core.manager.managed_process.assign_child", lambda pid: False)

    async def run():
        mp = ManagedProcess("Main", "[main]")
        await mp.spawn(sys.executable, ["-c", "print('still-ok')"], cwd=".", env=None)
        rc = await asyncio.wait_for(mp.wait(), timeout=15)
        return rc, "\n".join(mp.pipeline.recent)

    rc, out = asyncio.run(run())
    assert rc == 0 and "still-ok" in out


def test_stop_finishes_when_terminate_is_refused(monkeypatch):
    """terminate가 권한 오류(PermissionError)를 내도 kill 단계로 넘어가 자식을 끝내고 돌아온다."""
    monkeypatch.setattr("Core.manager.managed_process.terminate_tree", lambda pid: None)
    monkeypatch.setattr("Core.manager.managed_process.force_free_port", lambda port, retries=2: True)

    async def run():
        mp = ManagedProcess("LLM", "[llm-proc]")
        await mp.spawn(sys.executable, SLEEPER, cwd=".", env=None)

        def refuse():
            raise PermissionError(5, "Access is denied")

        mp.proc.terminate = refuse
        await asyncio.wait_for(mp.stop(port=0, timeout=0.5), timeout=15)
        return mp.alive

    assert asyncio.run(run()) is False


def test_stop_completes_when_port_listener_denies_access(monkeypatch):
    """포트를 다른 계정·관리자 프로세스가 쥐어 정보 조회가 모두 거부돼도 stop은 예외 없이 끝난다(그 프로세스는 두고)."""
    error = type("Error", (Exception,), {})
    denied = type("AccessDenied", (error,), {})
    no_such = type("NoSuchProcess", (error,), {})
    terminated = []

    class Proc:
        def __init__(self, pid):
            self.pid = pid

        def _deny(self, *a, **kw):
            raise denied(self.pid)

        exe = cmdline = name = children = _deny

        def terminate(self):
            terminated.append(self.pid)

    fake = types.SimpleNamespace(
        Error=error, AccessDenied=denied, NoSuchProcess=no_such, CONN_LISTEN="LISTEN",
        net_connections=lambda kind="inet": [types.SimpleNamespace(
            laddr=types.SimpleNamespace(port=65012), status="LISTEN", pid=4)],
        Process=Proc, wait_procs=lambda procs, timeout=None: ([], list(procs)))
    monkeypatch.setattr(process_utils, "psutil", fake)
    monkeypatch.setattr(process_utils, "PORT_RETRY_WAIT_S", 0.0)

    async def run():
        mp = ManagedProcess("ASR", "[asr-proc]")
        await asyncio.wait_for(mp.stop(port=65012, timeout=0.5), timeout=15)

    try:
        asyncio.run(run())
    finally:
        process_utils.clear_port_conflicts()
    assert terminated == []
