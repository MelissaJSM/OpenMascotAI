# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_job_object.py
# 자식 프로세스 묶음 종료(Core/runtime/job_object.py, 조사 A2 #15) — Windows Job Object(KILL_ON_JOB_CLOSE).
#  - 실제 잡: 잡에 넣은 자식은 잡 핸들이 닫히면(패널이 어떻게 끝나든) OS가 끝낸다. 이미 다른 잡에 든 자식도 넣을 수
#    있다(Windows 8+ 중첩 잡). 이 테스트가 띄운 파이썬 sleeper만 대상이다.
#  - 실패 경로(대역 kernel32): 잡을 못 만들거나 못 넣으면 예외 없이 False, 경고는 한 번만.
#  - 배선: 컨셉 생성용 임시 llama-server도 같은 잡에 들어간다(Core/manager/concept_gen._spawn_llama).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import contextlib
import logging
import subprocess
import sys
import time
import types

import pytest

from Core.runtime import job_object

SLEEPER = [sys.executable, "-c", "import time; time.sleep(60)"]
windows_only = pytest.mark.skipif(sys.platform != "win32", reason="Windows Job Object")


def _wait_exit(proc: subprocess.Popen, timeout: float = 10.0):
    """자식이 끝날 때까지 기다려 종료 코드를 준다(시한 안에 안 끝나면 None)."""
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        rc = proc.poll()
        if rc is not None:
            return rc
        time.sleep(0.05)
    return None


@contextlib.contextmanager
def _sleeper():
    """테스트용 파이썬 sleeper — 끝에 반드시 거둔다(잡이 못 끝냈을 때 고아로 남지 않게)."""
    proc = subprocess.Popen(SLEEPER)
    try:
        yield proc
    finally:
        if proc.poll() is None:
            proc.kill()
            proc.wait(timeout=10)


@contextlib.contextmanager
def _capture_log():
    records = []
    handler = logging.Handler(level=logging.DEBUG)
    handler.emit = records.append
    lg = logging.getLogger("system.job_object")
    prev = lg.level
    lg.addHandler(handler)
    lg.setLevel(logging.DEBUG)
    try:
        yield records
    finally:
        lg.removeHandler(handler)
        lg.setLevel(prev)


@windows_only
def test_closing_the_job_ends_the_child():
    """잡 핸들이 닫히면 잡에 든 자식이 끝난다 — 패널 프로세스가 강제 종료될 때 OS가 하는 일과 같다."""
    job = job_object.ChildJob()
    with _sleeper() as proc:
        assert job.assign(proc.pid) is True
        assert proc.poll() is None                 # 넣기만 해서는 끝나지 않는다
        job.close()
        assert _wait_exit(proc) is not None, "잡을 닫았는데 자식이 살아 있다"


@windows_only
def test_child_already_in_another_job_can_be_nested():
    """이미 다른 잡에 든 자식도 우리 잡에 넣을 수 있다(Windows 8+ 중첩 잡) — 우리 잡을 닫으면 끝난다."""
    outer, inner = job_object.ChildJob(), job_object.ChildJob()
    try:
        with _sleeper() as proc:
            assert outer.assign(proc.pid) is True
            assert inner.assign(proc.pid) is True
            inner.close()
            assert _wait_exit(proc) is not None
    finally:
        outer.close()
        inner.close()


@windows_only
def test_job_without_children_closes_quietly():
    job = job_object.ChildJob()
    job.close()
    job.close()                                  # 두 번 닫아도 무해


class _FailingKernel32:
    """잡 생성부터 실패하는 kernel32 대역 — 호출 기록을 남긴다. exit_code는 GetExitCodeProcess가 줄 값(259 = 아직 실행 중)."""

    def __init__(self, create_ok=False, assign_ok=False, exit_code=259):
        self.calls = []
        self.create_ok, self.assign_ok, self.exit_code = create_ok, assign_ok, exit_code

    def CreateJobObjectW(self, attrs, name):
        self.calls.append("create")
        return 1234 if self.create_ok else 0

    def SetInformationJobObject(self, handle, cls, info, size):
        self.calls.append("set")
        return 1

    def OpenProcess(self, access, inherit, pid):
        self.calls.append("open")
        return 77

    def AssignProcessToJobObject(self, job, proc):
        self.calls.append("assign")
        return 1 if self.assign_ok else 0

    def GetExitCodeProcess(self, handle, code_ref):
        self.calls.append("exitcode")
        code_ref._obj.value = self.exit_code          # byref(DWORD)가 가리키는 값을 채운다
        return 1

    def CloseHandle(self, handle):
        self.calls.append(f"close:{handle}")
        return 1


def test_job_creation_failure_returns_false_and_warns_once():
    """잡을 못 만들면 예외 없이 False — 경고는 처음 한 번만, 다시 만들려 하지 않는다."""
    k32 = _FailingKernel32(create_ok=False)
    job = job_object.ChildJob(kernel32=k32, last_error=lambda: 5)
    with _capture_log() as records:
        assert job.assign(1000) is False
        assert job.assign(1001) is False
    assert k32.calls.count("create") == 1
    assert len([r for r in records if r.levelno >= logging.WARNING]) == 1


def test_assignment_refused_returns_false_and_closes_process_handle():
    """다른 잡이 중첩을 막아 넣기가 거부되면 False — 연 프로세스 핸들은 닫고, 경고에 사유(WinError)를 남긴다."""
    k32 = _FailingKernel32(create_ok=True, assign_ok=False)
    job = job_object.ChildJob(kernel32=k32, last_error=lambda: 5)
    with _capture_log() as records:
        assert job.assign(1000) is False
    assert "close:77" in k32.calls
    warned = [r.getMessage() for r in records if r.levelno >= logging.WARNING]
    assert len(warned) == 1 and "5" in warned[0]


def test_child_that_already_exited_is_skipped_quietly():
    """이미 끝난 자식(즉사한 크래시)은 넣기가 거부돼도(같은 WinError 5) 경고하지 않는다 — 한 번뿐인 경고를 진짜 실패에 남긴다."""
    k32 = _FailingKernel32(create_ok=True, assign_ok=False, exit_code=3)
    job = job_object.ChildJob(kernel32=k32, last_error=lambda: 5)
    with _capture_log() as records:
        assert job.assign(1000) is False
        assert not [r for r in records if r.levelno >= logging.WARNING]
        k32.exit_code = 259                          # 이번엔 살아 있는 자식이 거부됐다 — 경고가 남아야 한다
        assert job.assign(1001) is False
    assert len([r for r in records if r.levelno >= logging.WARNING]) == 1


@windows_only
def test_real_child_that_already_exited_is_skipped_quietly():
    job = job_object.ChildJob()
    try:
        proc = subprocess.Popen([sys.executable, "-c", "pass"])
        proc.wait(timeout=30)
        with _capture_log() as records:
            assert job.assign(proc.pid) is False
        assert not [r for r in records if r.levelno >= logging.WARNING]
    finally:
        job.close()


@pytest.mark.parametrize("pid", [None, 0, -1, "12"])
def test_invalid_pid_is_ignored(pid):
    k32 = _FailingKernel32(create_ok=True, assign_ok=True)
    assert job_object.ChildJob(kernel32=k32).assign(pid) is False
    assert k32.calls == []


def test_assign_child_is_a_no_op_off_windows(monkeypatch):
    """Windows가 아니면 잡을 만들지 않고 False — ctypes를 건드리지 않는다."""
    monkeypatch.setattr(job_object, "_is_windows", lambda: False)
    monkeypatch.setattr(job_object, "_shared", None)
    assert job_object.assign_child(1234) is False
    assert job_object._shared is None


def test_assign_child_reuses_one_job_for_the_process(monkeypatch):
    """패널 프로세스 하나에 잡 하나 — 감독자 자식 전부가 같은 잡에 들어간다."""
    made = []

    class FakeJob:
        def __init__(self):
            made.append(self)
            self.pids = []

        def assign(self, pid):
            self.pids.append(pid)
            return True

    monkeypatch.setattr(job_object, "_is_windows", lambda: True)
    monkeypatch.setattr(job_object, "_shared", None)
    monkeypatch.setattr(job_object, "ChildJob", FakeJob)
    assert job_object.assign_child(11) is True
    assert job_object.assign_child(12) is True
    assert len(made) == 1 and made[0].pids == [11, 12]


def test_concept_gen_temporary_llama_server_joins_the_job(monkeypatch, tmp_path):
    """컨셉 생성용 임시 llama-server도 같은 잡에 넣는다 — 생성 중 패널이 강제 종료돼도 VRAM을 쥔 고아가 남지 않게."""
    import Core.hardware.gpu_info as gpu_info
    import Core.LlamaCpp.binaries as binaries
    import Core.LlamaCpp.server_args as server_args
    import Core.runtime.process_utils as process_utils
    import Core.runtime.server_config as sc
    from Core.LlamaCpp.backends import VULKAN
    from Core.manager import concept_gen

    monkeypatch.setattr(sc.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(sc.LLM, "LOCATION_MODEL", "model.gguf")

    def fake_resolve(base, system=None, *, backend):
        if backend.name == "cuda":
            raise FileNotFoundError("cuda")
        return types.SimpleNamespace(exe_path="llama-server.exe", bin_dir=str(tmp_path), env={}, backend=VULKAN)

    monkeypatch.setattr(binaries, "resolve_server_binary", fake_resolve)
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(server_args, "resolve_model_files", lambda *a, **kw: ("mmproj.gguf", "", ""))
    monkeypatch.setattr(process_utils, "is_port_free", lambda host, port: True)

    async def fake_exec(exe, *args, **kw):
        return types.SimpleNamespace(returncode=None, pid=4242)

    monkeypatch.setattr(asyncio, "create_subprocess_exec", fake_exec)
    assigned = []
    monkeypatch.setattr(job_object, "assign_child", lambda pid: assigned.append(pid) or True)

    asyncio.run(concept_gen._spawn_llama("test-key"))
    assert assigned == [4242]


@windows_only
def test_extended_limit_structure_matches_the_windows_layout():
    """JOBOBJECT_EXTENDED_LIMIT_INFORMATION 크기 — 틀리면 SetInformationJobObject가 길이 오류로 거부한다."""
    import ctypes
    expected = 144 if ctypes.sizeof(ctypes.c_void_p) == 8 else 112
    assert ctypes.sizeof(job_object._ExtendedLimitInformation) == expected


def _in_job(pid: int, job_handle) -> bool:
    """pid 프로세스가 그 잡에 들어 있는지(IsProcessInJob)."""
    import ctypes
    from ctypes import wintypes
    k32 = ctypes.WinDLL("kernel32", use_last_error=True)
    k32.OpenProcess.restype = wintypes.HANDLE
    k32.OpenProcess.argtypes = (wintypes.DWORD, wintypes.BOOL, wintypes.DWORD)
    k32.IsProcessInJob.argtypes = (wintypes.HANDLE, wintypes.HANDLE, ctypes.POINTER(wintypes.BOOL))
    k32.CloseHandle.argtypes = (wintypes.HANDLE,)
    handle = k32.OpenProcess(0x1000, False, pid)          # PROCESS_QUERY_LIMITED_INFORMATION
    assert handle, f"OpenProcess 실패 {ctypes.get_last_error()}"
    try:
        result = wintypes.BOOL(False)
        assert k32.IsProcessInJob(handle, job_handle, ctypes.byref(result))
        return bool(result.value)
    finally:
        k32.CloseHandle(handle)


@windows_only
def test_supervisor_child_lands_in_the_shared_panel_job():
    """ManagedProcess.spawn이 띄운 자식은 실제로 패널 수명 잡(프로세스 전역 1개)에 들어 있다."""
    from Core.manager.managed_process import ManagedProcess

    async def run():
        mp = ManagedProcess("LLM", "[llm-proc]")
        await mp.spawn(sys.executable, ["-c", "import time; time.sleep(30)"], cwd=".", env=None)
        try:
            return _in_job(mp.proc.pid, job_object._shared._handle)
        finally:
            await asyncio.wait_for(mp.stop(port=0, timeout=2.0), timeout=15)

    assert asyncio.run(run()) is True
