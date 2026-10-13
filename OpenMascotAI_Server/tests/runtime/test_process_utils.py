import socket
import subprocess

from Core.runtime.process_utils import is_port_free, sanitize_process_output


def test_is_port_free_detects_bound_port():
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        s.bind(("127.0.0.1", 0))
        s.listen(1)
        port = s.getsockname()[1]
        assert is_port_free("127.0.0.1", port) is False
    assert is_port_free("127.0.0.1", port) is True


def test_sanitize_strips_ansi_color_codes():
    """ANSI 색상 코드(ESC[0;93m 등)는 로그창에서 해석되지 않고 '←[0;93m'처럼
    그대로 보이므로 제거한다. 종료 시퀀스 ESC[m(파라미터 생략형)도 포함."""
    raw = b"\x1b[0;93m2026-08-03 warning text\x1b[m"
    assert sanitize_process_output(raw) == "2026-08-03 warning text"


def test_sanitize_removes_nul_bytes_from_utf16_mixed_output():
    """onnxruntime(Windows)가 UTF-16 문자열을 섞어 내보내면 UTF-8 디코딩 후
    NUL이 끼어 'w a r n i n g'처럼 글자가 벌어져 보인다 — NUL을 제거한다."""
    raw = "warning".encode("utf-16-le")
    assert sanitize_process_output(raw) == "warning"


def test_sanitize_passes_plain_utf8_through():
    raw = "한글 로그 [main] INFO: 정상 줄".encode("utf-8")
    assert sanitize_process_output(raw) == "한글 로그 [main] INFO: 정상 줄"


def test_sanitize_handles_utf16_ansi_combined():
    """실측 증상 재현: ORT가 색상 코드 포함 UTF-16을 내보내면 NUL이 낀 ANSI가
    된다. NUL 제거가 ANSI 제거보다 먼저여야 쪼개진 ESC가 재조립돼 매칭된다 —
    순서를 뒤집는 리팩터링을 이 테스트가 막는다."""
    raw = "\x1b[0;93m[W:onnxruntime] Some nodes were not assigned\x1b[m".encode("utf-16-le")
    assert sanitize_process_output(raw) == "[W:onnxruntime] Some nodes were not assigned"


# ── 포트 정리는 "우리 것"만 종료한다 (보고서 D1) ─────────────────────────────
# force_free_port는 포트에서 듣는 프로세스가 서버 폴더의 것(이전 실행의 고아)일 때만 끝내고, 남의 프로그램은
# 그대로 둔 채 이름·PID를 남긴다. 실제 psutil 대신 아래 대역을 꽂아 실포트·실프로세스를 건드리지 않는다.
import contextlib
import logging
import os
import types

import pytest

import Core.runtime.process_utils as process_utils
from Core.runtime.process_utils import (describe_holders, force_free_port, is_our_process,
                                        pids_listening_on, port_conflict, terminate_tree)

SERVER = process_utils.SERVER_DIR
PORT = 65011          # 가짜 psutil만 보는 번호 — 실포트와 무관
OUTSIDE_PY = os.path.join(os.path.dirname(SERVER), "_elsewhere", "python.exe")
FOREIGN_EXE = os.path.join(os.path.dirname(SERVER), "_other_app", "foo.exe")


class FakePsutil:
    """process_utils가 쓰는 psutil 표면 대역 — 듣는 소켓 목록·프로세스 정보(거부 항목 포함)·종료 기록."""
    CONN_LISTEN = "LISTEN"

    def __init__(self):
        self.Error = type("Error", (Exception,), {})
        self.NoSuchProcess = type("NoSuchProcess", (self.Error,), {})
        self.ZombieProcess = type("ZombieProcess", (self.NoSuchProcess,), {})
        self.AccessDenied = type("AccessDenied", (self.Error,), {})
        self.TimeoutExpired = type("TimeoutExpired", (self.Error,), {})
        self.procs: dict[int, dict] = {}
        self.listening: dict[int, set] = {}
        self.terminated: list[int] = []
        self.killed: list[int] = []
        self.net_error = None

    def add(self, pid, port, *, exe="", cmdline=(), name="", deny=()):
        self.procs[pid] = {"exe": exe, "cmdline": list(cmdline), "name": name, "deny": set(deny)}
        self.listening.setdefault(port, set()).add(pid)

    def net_connections(self, kind="inet"):
        if self.net_error is not None:
            raise self.net_error
        return [types.SimpleNamespace(laddr=types.SimpleNamespace(port=port), status=self.CONN_LISTEN, pid=pid)
                for port, pids in self.listening.items() for pid in sorted(pids)]

    def Process(self, pid):
        if pid not in self.procs:
            raise self.NoSuchProcess(pid)
        return _FakeProc(self, pid)

    def wait_procs(self, procs, timeout=None):
        gone = [p for p in procs if p.pid in self.terminated or p.pid in self.killed]
        return gone, [p for p in procs if p not in gone]

    def drop(self, pid):
        for pids in self.listening.values():
            pids.discard(pid)


class _FakeProc:
    def __init__(self, fake, pid):
        self._fake, self.pid = fake, pid

    def _info(self, what):
        info = self._fake.procs[self.pid]
        if what in info["deny"]:
            raise self._fake.AccessDenied(self.pid)
        return info[what]

    def exe(self):
        return self._info("exe")

    def cmdline(self):
        return self._info("cmdline")

    def name(self):
        return self._info("name")

    def children(self, recursive=False):
        if "children" in self._fake.procs[self.pid]["deny"]:
            raise self._fake.AccessDenied(self.pid)
        return []

    def terminate(self):
        if "terminate" in self._fake.procs[self.pid]["deny"]:
            raise self._fake.AccessDenied(self.pid)
        self._fake.terminated.append(self.pid)
        self._fake.drop(self.pid)

    def kill(self):
        if "kill" in self._fake.procs[self.pid]["deny"]:
            raise self._fake.AccessDenied(self.pid)
        self._fake.killed.append(self.pid)
        self._fake.drop(self.pid)


@pytest.fixture
def fake_ps(monkeypatch):
    """process_utils.psutil을 대역으로 바꾸고 재시도 대기를 없앤다. 끝나면 기록된 포트 충돌을 비운다."""
    fake = FakePsutil()
    monkeypatch.setattr(process_utils, "psutil", fake)
    monkeypatch.setattr(process_utils, "PORT_RETRY_WAIT_S", 0.0)
    yield fake
    process_utils.clear_port_conflicts()


@contextlib.contextmanager
def _capture_log():
    """system.process_utils 로거에 핸들러를 직접 붙인다 — 관리 앱 테스트가 "system" 전파를 꺼도 메시지를 모은다."""
    records = []
    handler = logging.Handler(level=logging.DEBUG)
    handler.emit = records.append
    lg = logging.getLogger("system.process_utils")
    prev = lg.level
    lg.addHandler(handler)
    lg.setLevel(logging.DEBUG)
    try:
        yield records
    finally:
        lg.removeHandler(handler)
        lg.setLevel(prev)


def test_foreign_listener_is_not_killed_and_is_reported(fake_ps):
    """남의 프로그램이 포트를 쓰면 끄지 않는다 — 이름·PID를 경고로 남기고 False(기동은 진단으로 멈춘다)."""
    fake_ps.add(4321, PORT, exe=FOREIGN_EXE, cmdline=["foo.exe", "--port", str(PORT)], name="foo.exe")
    with _capture_log() as records:
        assert force_free_port(PORT, 2) is False
    assert fake_ps.terminated == [] and fake_ps.killed == []
    assert [(h.pid, h.name, h.ours) for h in port_conflict(PORT)] == [(4321, "foo.exe", False)]
    warned = [r.getMessage() for r in records if r.levelno >= logging.WARNING]
    assert any("foo.exe" in m and "4321" in m for m in warned)


def test_our_orphan_under_server_folder_is_killed(fake_ps):
    """서버 폴더의 llama-server(이전 실행·컨셉 생성의 고아)는 계속 회수한다."""
    exe = os.path.join(SERVER, "Lib", "LlamaCpp", "bin", "win-vulkan-b1", "llama-server.exe")
    fake_ps.add(777, PORT, exe=exe, cmdline=[exe, "--port", str(PORT)], name="llama-server.exe")
    assert force_free_port(PORT, 2) is True
    assert fake_ps.terminated == [777]
    assert port_conflict(PORT) == []


@pytest.mark.parametrize("cmdline", [
    [OUTSIDE_PY, "-m", "uvicorn", "Core.server.app:app", "--host", "0.0.0.0", "--port", "3545"],
    [OUTSIDE_PY, os.path.join(SERVER, "Core", "speech", "tts_launcher.py"), "-a", "127.0.0.1", "-p", "4595"],
    [OUTSIDE_PY, "api_v2.py", "-a", "127.0.0.1", "-p", "4595"],
    [OUTSIDE_PY, "-m", "Core.speech.tts_launcher"],
])
def test_our_python_orphans_are_recognized_by_command_line(fake_ps, cmdline):
    """파이썬 자식(메인 uvicorn·TTS 런처·옛 api_v2 직접 실행)은 실행 파일이 conda라 명령줄로 알아본다."""
    fake_ps.add(55, PORT, exe=OUTSIDE_PY, cmdline=cmdline, name="python.exe")
    assert force_free_port(PORT, 2) is True
    assert fake_ps.terminated == [55]


@pytest.mark.parametrize("exe,cmdline", [
    (OUTSIDE_PY, [OUTSIDE_PY, "-m", "http.server", "3545"]),
    (OUTSIDE_PY, [OUTSIDE_PY, "my_api_v2.py"]),
    (OUTSIDE_PY, [OUTSIDE_PY, "-m", "uvicorn", "Core.server.application:app"]),
    (os.path.join(SERVER + "_old", "Lib", "llama-server.exe"),
     [os.path.join(SERVER + "_old", "Lib", "llama-server.exe"), "--port", "3982"]),
    (FOREIGN_EXE, ["foo.exe", "server.js"]),
])
def test_lookalike_processes_are_not_ours(exe, cmdline):
    """이름이 비슷하거나 옆 폴더(…_old)에 있는 프로그램은 우리 것이 아니다."""
    fake = FakePsutil()
    fake.add(9, PORT, exe=exe, cmdline=cmdline, name=os.path.basename(exe))
    assert is_our_process(fake.Process(9)) is False


@pytest.mark.skipif(os.name != "nt", reason="윈도우 경로 대소문자·구분자 정규화")
def test_our_exe_matches_regardless_of_case_and_slashes():
    exe = (SERVER.upper() + "/lib/llamacpp/llama-server.exe").replace(os.sep, "/")
    fake = FakePsutil()
    fake.add(9, PORT, exe=exe, cmdline=[exe], name="llama-server.exe")
    assert is_our_process(fake.Process(9)) is True


def test_unreadable_listener_is_treated_as_foreign_without_raising(fake_ps):
    """권한이 없어 실행 파일·명령줄·이름을 못 읽는 프로세스(다른 계정·관리자)는 남의 것으로 보고 끄지 않는다."""
    fake_ps.add(4, PORT, exe="x", cmdline=["x"], name="x", deny={"exe", "cmdline", "name"})
    assert force_free_port(PORT, 2) is False
    assert fake_ps.terminated == []
    holders = port_conflict(PORT)
    # 이름 대신 자리표시 이름(공개 상수 — failure_diagnosis.port_held가 이것으로 '이름 모름'을 가른다)
    assert [h.pid for h in holders] == [4] and holders[0].name == process_utils.UNKNOWN_PROCESS_NAME


def test_access_denied_while_killing_our_orphan_does_not_raise(fake_ps):
    """우리 고아라도 종료가 거부되면(AccessDenied) 예외 없이 False — 정지 경로가 중간에 끊기지 않는다."""
    exe = os.path.join(SERVER, "Lib", "LlamaCpp", "llama-server.exe")
    fake_ps.add(31, PORT, exe=exe, cmdline=[exe], name="llama-server.exe", deny={"terminate", "kill"})
    assert force_free_port(PORT, 2) is False
    assert port_conflict(PORT) == []          # 남의 프로그램 충돌이 아니다


def test_listener_scan_errors_are_swallowed(fake_ps):
    fake_ps.net_error = fake_ps.AccessDenied(0)
    assert pids_listening_on(PORT) == set()
    assert force_free_port(PORT, 2) is True


def test_terminate_tree_swallows_any_psutil_error(fake_ps):
    fake_ps.add(12, PORT, exe="x", cmdline=["x"], name="x", deny={"children"})
    terminate_tree(12)                          # AccessDenied — 예외 없이 돌아온다
    terminate_tree(99999)                       # 없는 프로세스 — 예외 없이 돌아온다


def test_never_kills_its_own_process(fake_ps):
    """자기 자신(관리 패널)이 그 포트에서 듣고 있어도 끄지 않는다."""
    exe = os.path.join(SERVER, "Lib", "self.exe")
    fake_ps.add(os.getpid(), PORT, exe=exe, cmdline=[exe], name="python.exe")
    assert force_free_port(PORT, 2) is False
    assert fake_ps.terminated == []


def test_mixed_listeners_kill_only_ours(fake_ps):
    """같은 포트에 우리 고아와 남의 프로그램이 함께 있으면 우리 것만 끄고 남의 것을 보고한다."""
    ours = os.path.join(SERVER, "Lib", "LlamaCpp", "llama-server.exe")
    fake_ps.add(70, PORT, exe=ours, cmdline=[ours], name="llama-server.exe")
    fake_ps.add(71, PORT, exe=FOREIGN_EXE, cmdline=["other.exe"], name="other.exe")
    assert force_free_port(PORT, 2) is False
    assert fake_ps.terminated == [70]
    assert [h.pid for h in port_conflict(PORT)] == [71]


def test_port_conflict_is_reset_by_the_next_call(fake_ps):
    fake_ps.add(4321, PORT, exe=FOREIGN_EXE, cmdline=["foo.exe"], name="foo.exe")
    assert force_free_port(PORT, 2) is False and port_conflict(PORT)
    fake_ps.drop(4321)
    assert force_free_port(PORT, 2) is True
    assert port_conflict(PORT) == []


def test_describe_holders_lists_name_and_pid():
    holders = [process_utils.PortHolder(1, "a.exe", False), process_utils.PortHolder(22, "b.exe", False)]
    assert describe_holders(holders) == "a.exe(PID 1), b.exe(PID 22)"


def test_terminate_tree_still_kills_when_the_parent_refuses_terminate(fake_ps):
    """부모 terminate가 거부돼도(AccessDenied) 대기·강제 종료 단계는 이어 간다 — 예전엔 거기서 끊겨 kill을 시도하지 않았다."""
    fake_ps.add(41, PORT, exe="x", cmdline=["x"], name="x", deny={"terminate"})
    terminate_tree(41)
    assert fake_ps.killed == [41]


def test_broken_psutil_install_degrades_instead_of_failing_the_import(tmp_path):
    """pip 단계에서 끊겨 psutil이 반쯤 깔려 ImportError가 아닌 예외를 내도 process_utils import는 살아남는다 — 진입 파일이 업데이트
    복원 전에 이 모듈을 불러오므로, 여기서 죽으면 복원 안내까지 못 간다. 깨끗한 인터프리터에서 가짜 psutil로 확인한다."""
    import subprocess
    import sys
    (tmp_path / "psutil.py").write_text("raise OSError('half-installed psutil')\n", encoding="utf-8")
    code = ("import sys; sys.path.insert(0, sys.argv[1]); "
            "import Core.runtime.process_utils as pu; print(pu.psutil is None, pu.force_free_port(65013, 1))")
    out = subprocess.run([sys.executable, "-c", code, str(tmp_path)], cwd=process_utils.SERVER_DIR,
                         capture_output=True, text=True, timeout=120)
    assert out.returncode == 0, out.stderr
    assert out.stdout.strip() == "True False"


def test_port_conflicts_returns_a_copy_of_every_recorded_conflict(monkeypatch):
    """관리 패널 상태가 포트 충돌 전부를 읽는다(S4a 후속, 웹 [진단] 줄) — 사본이라 바꿔도 기록은 그대로."""
    process_utils.clear_port_conflicts()
    holder = process_utils.PortHolder(4321, "foo.exe", False)
    monkeypatch.setitem(process_utils._port_conflicts, 3545, [holder])
    try:
        got = process_utils.port_conflicts()
        assert got == {3545: [holder]}
        got[3545].append(holder)
        assert process_utils.port_conflict(3545) == [holder]
    finally:
        process_utils.clear_port_conflicts()
    assert process_utils.port_conflicts() == {}


def test_port_conflicts_copy_survives_concurrent_updates(monkeypatch):
    """감독자 스레드가 충돌 기록을 고치는 중에 상태 라우트가 사본을 떠도 'dictionary changed size during iteration'이
    나지 않는다(W2 검토 후속) — 스레드 전환을 아주 잦게 해 경합을 일부러 만든다."""
    import sys
    import threading
    table = {port: [] for port in range(20000, 22000)}
    monkeypatch.setattr(process_utils, "_port_conflicts", table)
    stop = threading.Event()

    def churn():
        n = 0
        while not stop.is_set():
            table[30000 + n % 50] = []
            table.pop(30000 + (n + 25) % 50, None)
            n += 1

    old_interval = sys.getswitchinterval()
    sys.setswitchinterval(1e-6)
    worker = threading.Thread(target=churn, daemon=True)
    worker.start()
    try:
        for _ in range(300):
            process_utils.port_conflicts()
    finally:
        stop.set()
        worker.join()
        sys.setswitchinterval(old_interval)


# ── 콘솔 없는 부모의 자식(묶음 S11 사용자 결정 — 로그인 시 실행은 pythonw) ─────────────────────────────────────

def test_console_child_flags_hide_the_window_only_when_this_process_has_no_console(monkeypatch):
    """콘솔 창이 없는 프로세스(pythonw로 뜬 패널)는 콘솔 자식을 CREATE_NO_WINDOW로 — 그냥 띄우면 자식마다 검은 창이 뜬다
    (2026-10-02 실측). 콘솔 창이 있으면(명령 창에서 실행) 0 — 자식이 지금처럼 그 콘솔을 함께 쓴다."""
    assert isinstance(process_utils._has_console_window(), bool)
    monkeypatch.setattr(process_utils, "_has_console_window", lambda: True)
    assert process_utils.console_child_flags() == 0
    monkeypatch.setattr(process_utils, "_has_console_window", lambda: False)
    assert process_utils.console_child_flags() == (subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)


def test_console_interpreter_swaps_pythonw_for_the_python_beside_it(tmp_path):
    """자식 파이썬(메인·TTS)은 콘솔 파이썬으로 — pythonw.exe면 같은 폴더의 python.exe(있을 때). 그 밖은 손대지 않는다."""
    pyw, py = tmp_path / "pythonw.exe", tmp_path / "python.exe"
    pyw.write_bytes(b"")
    assert process_utils.console_interpreter(str(pyw)) == str(pyw)              # python.exe가 없으면 그대로
    py.write_bytes(b"")
    assert process_utils.console_interpreter(str(pyw)) == str(py)
    assert process_utils.console_interpreter(str(tmp_path / "PYTHONW.EXE")) == str(py)
    assert process_utils.console_interpreter(str(py)) == str(py)
    other = str(tmp_path / "venv" / "python3.exe")
    assert process_utils.console_interpreter(other) == other


# ── 잠금 파일 pid 재사용 판정(적용기 잠금 — 업데이트 서비스·진입점 공용 헬퍼) ─────────────────────────────

def test_pid_started_after_compares_process_start_with_a_timestamp():
    """재부팅 뒤 잠금 파일의 pid를 다른 프로세스가 받았는지 — 그 프로세스가 잠금보다 늦게 시작했으면 True."""
    import psutil
    started = psutil.Process().create_time()
    assert process_utils.pid_started_after(os.getpid(), started - 3600) is True
    assert process_utils.pid_started_after(os.getpid(), started + 3600) is False
    # 파일 시각 해상도·쓰기 지연 여유 — 시작 직후(여유 안)에 쓴 잠금은 주인의 것으로 본다
    assert process_utils.pid_started_after(os.getpid(), started - process_utils.PID_REUSE_SLACK_S / 2) is False


def test_pid_started_after_is_false_when_unknown(monkeypatch):
    """확인할 수 없으면(사라짐·권한 거부·psutil 없음) False — 기존 판정(살아 있음)을 그대로 둔다."""
    assert process_utils.pid_started_after(2 ** 30, 0) is False
    monkeypatch.setattr(process_utils, "psutil", None)
    assert process_utils.pid_started_after(os.getpid(), 0) is False
