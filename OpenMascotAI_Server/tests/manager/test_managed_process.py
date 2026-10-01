# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_managed_process.py
# 자식 프로세스 래퍼(Core/manager/managed_process.ManagedProcess)의 묶음 종료 배선과 정지 견고성.
#  - spawn이 띄운 자식을 패널 수명 잡(Core/runtime/job_object)에 넣는다(조사 A2 #15).
#  - stop은 terminate 권한 오류·포트에서 듣는 남의 프로세스의 AccessDenied에도 예외 없이 끝까지 간다(보고서 D1).
#  - 콘솔 창이 없는 패널(pythonw — 묶음 S11 사용자 결정)은 자식을 CREATE_NO_WINDOW로 띄운다(검은 창 없이).
# 실포트·실프로세스 종료는 대역으로 막는다 — 띄우는 자식은 이 테스트가 만든 파이썬 sleeper뿐이다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
import subprocess
import sys
import types

import pytest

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


def test_spawn_passes_no_window_flags_only_when_the_panel_has_no_console(monkeypatch):
    """로그인으로 뜬 패널(pythonw)은 콘솔 창이 없어 자식을 CREATE_NO_WINDOW로 띄운다 — 그냥 띄우면 자식마다 검은 창이 뜨고
    그 창을 닫으면 그 서비스가 꺼진다. 콘솔이 있으면(명령 창에서 실행) creationflags를 아예 넘기지 않는다(지금과 같다)."""
    seen = []

    class _EmptyStream:
        async def read(self, n):
            return b""

    async def fake_exec(program, *args, **kw):
        seen.append(kw.get("creationflags", "없음"))
        return types.SimpleNamespace(pid=7, returncode=0, stdout=_EmptyStream())

    monkeypatch.setattr(asyncio, "create_subprocess_exec", fake_exec)
    monkeypatch.setattr("Core.manager.managed_process.assign_child", lambda pid: True)

    async def run(flags):
        monkeypatch.setattr("Core.manager.managed_process.console_child_flags", lambda: flags)
        mp = ManagedProcess("LLM", "[llm-proc]")
        await mp.spawn("llama-server.exe", ["--port", "1"], cwd=".", env=None)
        await mp._drain_reader()

    asyncio.run(run(0x08000000))
    asyncio.run(run(0))
    assert seen == [0x08000000, "없음"]


@pytest.mark.skipif(os.name != "nt", reason="콘솔 창은 Windows만")
def test_a_flagged_child_really_starts_without_a_console_window(monkeypatch):
    """CREATE_NO_WINDOW가 실제 자식까지 닿는다 — 자식이 보는 콘솔 창 핸들이 0(창 없는 콘솔)."""
    monkeypatch.setattr("Core.manager.managed_process.assign_child", lambda pid: True)
    monkeypatch.setattr("Core.manager.managed_process.console_child_flags", lambda: subprocess.CREATE_NO_WINDOW)

    async def run():
        mp = ManagedProcess("Main", "[main]")
        probe = "import ctypes; print('hwnd=%d;' % ctypes.windll.kernel32.GetConsoleWindow())"
        await mp.spawn(sys.executable, ["-c", probe], cwd=".", env=None)
        rc = await asyncio.wait_for(mp.wait(), timeout=15)
        return rc, "\n".join(mp.pipeline.recent)

    rc, out = asyncio.run(run())
    assert rc == 0 and "hwnd=0;" in out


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
