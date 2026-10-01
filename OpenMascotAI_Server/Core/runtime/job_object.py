# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/job_object.py
# 자식 프로세스 묶음 종료(조사 A2 #15) — 감독자가 띄운 자식(메인·LLM·TTS·ASR, 컨셉 생성용 임시 llama-server)을
# Windows Job Object 하나에 넣고 JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE를 건다. 잡 핸들은 관리 패널 프로세스만 쥐고 있으므로
# 패널이 어떻게 끝나든(작업 관리자 강제 종료·크래시 포함) 핸들이 닫히는 순간 OS가 잡에 든 자식과 그 자손을 모두 끝낸다
# — VRAM을 쥔 고아가 남지 않는다. 패널 자신은 잡에 넣지 않는다(업데이트 적용기·브라우저·탐색기는 패널이 끝나도 살아야 한다).
# 이미 다른 잡에 든 자식(패널을 잡 안에서 띄운 경우)도 Windows 8+는 중첩 잡으로 넣을 수 있다. 넣지 못하면(비Windows·권한·
# 중첩을 막는 잡) 경고를 한 번만 남기고 넘어간다 — 기동을 막지 않는다.
# 부르는 곳: Core/manager/managed_process.ManagedProcess.spawn·Core/manager/concept_gen._spawn_llama(자식을 띄운 직후 assign_child).
# EN: Kill-on-close Windows Job Object for supervisor children (main/LLM/TTS/ASR and the concept-generation llama-server).
#     The panel process holds the only job handle, so when it dies for any reason the OS terminates every child and
#     descendant. Nested jobs (Windows 8+) are allowed; any failure (non-Windows, access denied) logs one warning and
#     never blocks startup. The panel process itself is not put in the job.
# ──────────────────────────────────────────────────────────────────────────────
import ctypes
import logging
import sys
import threading

logger = logging.getLogger("system.job_object")

JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000
_INFO_CLASS_EXTENDED_LIMIT = 9                     # JOBOBJECTINFOCLASS.JobObjectExtendedLimitInformation(정보 종류 번호)
PROCESS_SET_QUOTA = 0x0100                         # AssignProcessToJobObject가 요구하는 권한
PROCESS_TERMINATE = 0x0001
PROCESS_QUERY_LIMITED_INFORMATION = 0x1000         # 넣기가 거부됐을 때 이미 끝난 자식인지 보는 데 쓴다
ERROR_ACCESS_DENIED = 5
STILL_ACTIVE = 259                                 # GetExitCodeProcess — 아직 실행 중


class _IoCounters(ctypes.Structure):
    """IO_COUNTERS — 확장 제한 정보 구조체의 한 부분(값은 쓰지 않는다)."""
    _fields_ = [(name, ctypes.c_ulonglong) for name in (
        "ReadOperationCount", "WriteOperationCount", "OtherOperationCount",
        "ReadTransferCount", "WriteTransferCount", "OtherTransferCount")]


class _BasicLimitInformation(ctypes.Structure):
    """JOBOBJECT_BASIC_LIMIT_INFORMATION — LimitFlags만 채운다."""
    _fields_ = [
        ("PerProcessUserTimeLimit", ctypes.c_int64),
        ("PerJobUserTimeLimit", ctypes.c_int64),
        ("LimitFlags", ctypes.c_uint32),
        ("MinimumWorkingSetSize", ctypes.c_size_t),
        ("MaximumWorkingSetSize", ctypes.c_size_t),
        ("ActiveProcessLimit", ctypes.c_uint32),
        ("Affinity", ctypes.c_size_t),
        ("PriorityClass", ctypes.c_uint32),
        ("SchedulingClass", ctypes.c_uint32),
    ]


class _ExtendedLimitInformation(ctypes.Structure):
    """JOBOBJECT_EXTENDED_LIMIT_INFORMATION — KILL_ON_JOB_CLOSE는 이 확장 구조체로만 걸 수 있다."""
    _fields_ = [
        ("BasicLimitInformation", _BasicLimitInformation),
        ("IoInfo", _IoCounters),
        ("ProcessMemoryLimit", ctypes.c_size_t),
        ("JobMemoryLimit", ctypes.c_size_t),
        ("PeakProcessMemoryUsed", ctypes.c_size_t),
        ("PeakJobMemoryUsed", ctypes.c_size_t),
    ]


def _load_kernel32():
    """이 모듈 전용 kernel32 핸들 — 인자·반환 형을 여기서만 지정한다(다른 모듈의 ctypes.windll 설정과 섞이지 않게)."""
    from ctypes import wintypes
    k32 = ctypes.WinDLL("kernel32", use_last_error=True)
    k32.CreateJobObjectW.argtypes = (ctypes.c_void_p, wintypes.LPCWSTR)
    k32.CreateJobObjectW.restype = wintypes.HANDLE
    k32.SetInformationJobObject.argtypes = (wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD)
    k32.SetInformationJobObject.restype = wintypes.BOOL
    k32.OpenProcess.argtypes = (wintypes.DWORD, wintypes.BOOL, wintypes.DWORD)
    k32.OpenProcess.restype = wintypes.HANDLE
    k32.AssignProcessToJobObject.argtypes = (wintypes.HANDLE, wintypes.HANDLE)
    k32.AssignProcessToJobObject.restype = wintypes.BOOL
    k32.GetExitCodeProcess.argtypes = (wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD))
    k32.GetExitCodeProcess.restype = wintypes.BOOL
    k32.CloseHandle.argtypes = (wintypes.HANDLE,)
    k32.CloseHandle.restype = wintypes.BOOL
    return k32


class ChildJob:
    """KILL_ON_JOB_CLOSE 잡 하나 — assign(pid)로 자식을 넣고, close()(또는 이 프로세스의 종료)로 남은 자식을 모두 끝낸다.

    잡은 처음 넣을 때 만든다. 만들기·설정에 실패하면 다시 시도하지 않는다. 경고는 인스턴스마다 한 번만 남긴다.
    kernel32·last_error는 테스트 대역용(기본은 실제 kernel32와 ctypes.get_last_error).
    """

    def __init__(self, kernel32=None, last_error=None):
        """잡 핸들은 아직 만들지 않는다 — 첫 assign이 만든다(자식을 하나도 안 띄우는 패널은 잡도 없다)."""
        self._k32 = kernel32
        self._last_error = last_error or ctypes.get_last_error
        self._handle = None
        self._broken = False         # 잡을 못 만들었다 — 이후 assign은 바로 False
        self._warned = False
        self._lock = threading.Lock()

    def assign(self, pid) -> bool:
        """pid 프로세스를 이 잡에 넣는다. 넣었으면 True, 못 넣었으면(어떤 사유든) 경고 후 False — 예외를 내지 않는다."""
        if not isinstance(pid, int) or isinstance(pid, bool) or pid <= 0:
            return False
        with self._lock:
            try:
                return self._assign_locked(pid)
            except Exception as e:           # ctypes 로드 실패 등 — 기동을 막지 않는다
                self._warn(f"{type(e).__name__}: {e}")
                return False

    def _assign_locked(self, pid: int) -> bool:
        """assign 본문(락 보유) — 잡 준비 → 프로세스 열기 → 넣기 → 프로세스 핸들 닫기.

        이미 끝난 자식(띄우자마자 죽은 크래시)은 넣기가 같은 WinError 5로 거부된다 — 넣을 것이 없으니 경고하지 않는다
        (한 번뿐인 경고를 진짜 실패에 남긴다).
        """
        if not self._ensure_job():
            return False
        k32 = self._k32
        proc = k32.OpenProcess(PROCESS_SET_QUOTA | PROCESS_TERMINATE | PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
        if not proc:
            self._warn(f"PID {pid} 열기 실패, WinError {self._last_error()}")   # loc-ignore — 로그
            return False
        try:
            if not k32.AssignProcessToJobObject(self._handle, proc):
                err = self._last_error()
                if self._already_exited(proc):
                    logger.debug(f"PID {pid}는 이미 끝나 작업 묶음에 넣지 않습니다")
                    return False
                hint = (" — 중첩을 허용하지 않는 다른 작업 묶음에 이미 들어 있을 수 있습니다"   # loc-ignore — 로그
                        if err == ERROR_ACCESS_DENIED else "")
                self._warn(f"PID {pid} 넣기 실패, WinError {err}{hint}")   # loc-ignore — 로그
                return False
        finally:
            k32.CloseHandle(proc)
        return True

    def _already_exited(self, proc) -> bool:
        """열어 둔 프로세스 핸들의 자식이 이미 끝났는지(GetExitCodeProcess가 STILL_ACTIVE가 아님). 알 수 없으면 False."""
        from ctypes import wintypes
        code = wintypes.DWORD(STILL_ACTIVE)
        if not self._k32.GetExitCodeProcess(proc, ctypes.byref(code)):
            return False
        return code.value != STILL_ACTIVE

    def _ensure_job(self) -> bool:
        """잡 핸들을 준비한다(처음 한 번 만들고 KILL_ON_JOB_CLOSE를 건다). 실패하면 경고 후 False — 다시 만들지 않는다."""
        if self._handle:
            return True
        if self._broken:
            return False
        if self._k32 is None:
            self._k32 = _load_kernel32()
        k32 = self._k32
        handle = k32.CreateJobObjectW(None, None)
        if not handle:
            self._broken = True
            self._warn(f"작업 묶음 만들기 실패, WinError {self._last_error()}")   # loc-ignore — 로그
            return False
        info = _ExtendedLimitInformation()
        info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if not k32.SetInformationJobObject(handle, _INFO_CLASS_EXTENDED_LIMIT,
                                           ctypes.byref(info), ctypes.sizeof(info)):
            err = self._last_error()
            k32.CloseHandle(handle)
            self._broken = True
            self._warn(f"작업 묶음 설정 실패, WinError {err}")   # loc-ignore — 로그
            return False
        self._handle = handle
        return True

    def close(self) -> None:
        """잡 핸들을 닫는다 — 아직 잡에 든 자식은 OS가 모두 끝낸다. 두 번 불러도 무해하다."""
        with self._lock:
            handle, self._handle = self._handle, None
        if handle and self._k32 is not None:
            self._k32.CloseHandle(handle)

    def _warn(self, detail: str) -> None:
        """넣기 실패 경고 — 인스턴스마다 처음 한 번만 WARNING, 이후는 DEBUG(자식마다 같은 경고가 쌓이지 않게)."""
        if self._warned:
            logger.debug(f"작업 묶음에 넣지 못함 ({detail})")
            return
        self._warned = True
        logger.warning(f"자식 프로세스를 작업 묶음(Job Object)에 넣지 못했습니다 — 관리 패널이 강제 종료되면 "
                       f"자식 프로세스가 남을 수 있습니다 ({detail})")


# 관리 패널 프로세스 하나에 잡 하나 — 핸들은 프로세스가 끝날 때까지 쥐고 있는다(닫히는 순간 자식이 모두 끝난다).
_shared: ChildJob | None = None
_shared_lock = threading.Lock()


def _is_windows() -> bool:
    """Job Object를 쓸 수 있는 플랫폼인지(테스트가 바꾼다)."""
    return sys.platform == "win32"


def assign_child(pid) -> bool:
    """감독자가 띄운 자식 pid를 패널 수명 잡에 넣는다. 넣었으면 True — Windows가 아니거나 실패하면 False(예외 없음)."""
    global _shared
    if not _is_windows():
        return False
    with _shared_lock:
        if _shared is None:
            _shared = ChildJob()
        job = _shared
    return job.assign(pid)
