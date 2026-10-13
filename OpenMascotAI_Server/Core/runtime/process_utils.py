# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/process_utils.py
# 포트 점유 확인·프로세스 트리 종료·자식 프로세스 출력 정화·콘솔 없는 부모의 자식 띄우기(창 숨김) 유틸. Qt 의존 없음.
# 부르는 곳: openmascotai.py(is_port_free)·Core/manager/supervisor*·managed_process(포트 확보·트리 종료)·
# Core/manager/concept_gen.py(임시 llama-server 포트)·Core/manager/output_pipeline.py(sanitize_process_output)·Core/server/app.py.
# managed_process·concept_gen·supervisor_launch는 console_child_flags·console_interpreter로 자식을 띄운다(묶음 S11 사용자 결정).
# 포트 정리(force_free_port)는 그 포트에서 듣는 프로세스가 "우리 것"(서버 폴더의 실행 파일이거나 명령줄이 우리 서버)일
# 때만 끝낸다 — 남의 프로그램은 두고 이름·PID를 남긴다(보고서 D1). 포트 기준 정리는 패널 강제 종료·옛 /restart·컨셉
# 생성이 남긴 우리 고아를 거두는 수단이기도 해서, 우리 것은 계속 끝낸다. 남긴 충돌은 port_conflicts()로 관리 패널
# 상태에도 실린다(웹 모니터링 [진단] 줄·진단 정보).
# psutil이 없으면 프로세스 관련 함수는 조용히 "못 함"(빈 집합/False)으로 답하고, psutil 오류는 밖으로 내보내지 않는다.
# EN: Port/process helpers with no Qt dependency — free-port probe, listener lookup, process-tree termination
#     (psutil, degrades gracefully when absent), child-output sanitizing (NUL/ANSI strip) and the creation flags /
#     interpreter for console children of a console-less (pythonw) panel. force_free_port only
#     kills listeners that belong to this server folder (our orphans) and reports foreign ones by name/PID instead.
#     Used by the entry point, the manager supervisor and the output pipeline.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import socket
import subprocess
import time
from dataclasses import dataclass
from typing import Dict, Iterable, List, Set

try:
    import psutil
except Exception:      # 없음(ImportError)뿐 아니라 pip 단계에서 끊겨 반쯤 깔린 패키지의 다른 예외도 — "못 함"으로 낮춘다
    psutil = None      # (진입 파일 openmascotai.py가 업데이트 복원 전에 이 모듈을 불러온다 — 여기서 죽으면 복원 안내까지 못 간다)

logger = logging.getLogger("system.process_utils")

# 서버 폴더(OpenMascotAI_Server) — 이 아래의 실행 파일·명령줄만 "우리 것"이다.
SERVER_DIR = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
# 우리 자식의 명령줄 표지 — 메인(uvicorn 모듈 지정), TTS 런처(모듈·스크립트), 옛 TTS 직접 실행(api_v2.py).
_OUR_MODULES = ("core.server.app", "core.speech.tts_launcher")
_OUR_SCRIPTS = ("api_v2.py", "tts_launcher.py")
# 우리 고아를 끈 뒤 포트가 풀리기를 기다리는 간격(초) — 테스트가 0으로 바꾼다.
PORT_RETRY_WAIT_S = 1.0
# 이름을 못 읽은 프로세스의 자리표시 이름(PortHolder.name) — 공개 상수: failure_diagnosis.port_held가 이것으로 '이름 모름'을 가른다.
UNKNOWN_PROCESS_NAME = "알 수 없는 프로그램"   # loc-key — 로그·[진단]과 관리 패널 포트 충돌 줄(이름 자리 — 웹이 번역)


@dataclass(frozen=True)
class PortHolder:
    """포트에서 듣는 프로세스 하나 — pid·프로세스 이름·우리 것(서버 폴더의 자식·고아)인지."""
    pid: int
    name: str
    ours: bool


# 마지막 force_free_port(port)가 끄지 않고 남겨 둔 남의 프로세스 — 감독자가 [진단]에 이름을 싣는다(port_conflict).
_port_conflicts: dict = {}


# ── 콘솔 없는 부모의 자식(묶음 S11 사용자 결정 — 로그인 시 실행은 pythonw) ───────────────────────────────────────
# 콘솔 창이 없는 부모(pythonw.exe)가 콘솔 프로그램(llama-server·python.exe)을 그냥 띄우면 출력을 파이프로 받아도 자식마다 새
# 검은 창이 뜨고, 그 창을 닫으면 그 서비스가 꺼진다(2026-10-02 실측). CREATE_NO_WINDOW로 띄우면 창 없는 콘솔이 생기고, 그
# 자식이 다시 띄우는 콘솔 프로그램(ffmpeg 등)도 그 콘솔을 함께 써 창이 뜨지 않는다. 콘솔 창이 있는 부모(명령 창에서 실행)는
# 지금처럼 자식이 그 콘솔을 함께 쓴다.

def _has_console_window() -> bool:
    """이 프로세스에 콘솔 창이 있는가(Windows GetConsoleWindow) — 테스트가 바꿔 끼운다. 알 수 없으면 True(지금처럼 띄운다)."""
    try:
        import ctypes
        return bool(ctypes.windll.kernel32.GetConsoleWindow())
    except Exception:
        return True


def console_child_flags() -> int:
    """콘솔 프로그램을 자식으로 띄울 때의 creationflags — Windows에서 이 프로세스에 콘솔 창이 없으면(pythonw로 뜬 패널)
    CREATE_NO_WINDOW, 그 밖(명령 창에서 실행·다른 OS)은 0. 호출자는 0이면 creationflags를 넘기지 않는다(지금과 같게)."""
    if os.name != "nt" or _has_console_window():
        return 0
    return subprocess.CREATE_NO_WINDOW


def console_interpreter(executable: str) -> str:
    """자식 파이썬(메인 서버·TTS)에 쓸 인터프리터 — pythonw.exe면 같은 폴더의 python.exe(있을 때), 그 밖은 받은 그대로.
    pythonw 자식은 콘솔이 아예 없어 그 자식이 띄우는 콘솔 프로그램마다 창이 뜬다 — python.exe를 console_child_flags로 띄우면
    창 없는 콘솔을 물려받는다. 메인 서버·TTS도 명령 창에서 띄울 때와 같은 인터프리터로 돈다."""
    if os.path.basename(executable).lower() != "pythonw.exe":
        return executable
    candidate = os.path.join(os.path.dirname(executable), "python.exe")
    return candidate if os.path.isfile(candidate) else executable


def probe_host(host: str) -> str:
    """바인딩용 호스트를 접속(프로브)용 호스트로 변환합니다.

    0.0.0.0/:: 같은 와일드카드 주소는 바인딩에만 쓸 수 있고 연결 대상이 될 수
    없으므로(특히 Windows에서 connect 실패) 루프백으로 바꾼다.
    """
    return host if host not in ("0.0.0.0", "::", "") else "127.0.0.1"


def is_port_free(host: str, port: int) -> bool:
    """host:port에 실제로 bind해 보아 비어 있는지 판정한다(IPv4 TCP만).

    판정 직후 소켓을 닫으므로 호출자가 바인딩할 때까지 다른 프로세스가 선점할 수 있다(TOCTOU).
    """
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        try:
            s.bind((host, port))
            return True
        except OSError:
            return False


def pids_listening_on(port: int) -> Set[int]:
    """그 포트에서 LISTEN 중인 프로세스 pid 집합. psutil 부재·권한 거부·조회 오류면 빈 집합(예외 없음)."""
    if not psutil: return set()
    pids: Set[int] = set()
    try:
        for c in psutil.net_connections(kind='inet'):
            if c.laddr and c.laddr.port == port and c.status == psutil.CONN_LISTEN and c.pid:
                pids.add(c.pid)
    except (psutil.Error, OSError):
        pass
    return pids


def terminate_tree(pid: int, timeout: float = 2.0):
    """psutil을 사용하여 프로세스 트리 전체를 종료합니다.

    어떤 psutil 오류(없음·권한 거부·시간 초과)도 밖으로 내보내지 않는다 — 정지 경로가 프로세스 하나 때문에
    중간에 끊기지 않게(보고서 D1). 자식 목록·부모 terminate가 거부돼도 대기·강제 종료 단계는 이어 간다.
    끝내지 못한 사유는 경고로 남긴다.
    """
    if not psutil:
        logger.warning("psutil 미설치: 프로세스 트리 종료 불가")
        return
    try:
        proc = psutil.Process(pid)
        try:
            children = proc.children(recursive=True)
        except psutil.NoSuchProcess:
            raise
        except psutil.Error:
            children = []          # 자식 목록을 못 읽어도 부모는 끝낸다
        for p in children:
            try: p.terminate()
            except psutil.Error: pass

        try:
            proc.terminate()
        except psutil.Error:
            pass                   # 거부되거나 그새 끝나도 아래 대기·kill 단계는 이어 간다(이미 신호를 보낸 자식 포함)
        _, alive = psutil.wait_procs(children + [proc], timeout=timeout)

        for p in alive:
            try: p.kill()
            except psutil.Error: pass
        logger.info(f"PID {pid} 프로세스 트리 종료 완료")

    except psutil.NoSuchProcess:
        pass
    except (psutil.Error, OSError) as e:
        logger.warning(f"PID {pid} 프로세스 트리를 끝내지 못했습니다 ({type(e).__name__}: {e})")


def _server_roots(server_dir: str | None = None) -> List[str]:
    """우리 것 판정에 쓰는 서버 폴더 경로들(정규화) — 적힌 경로·실제 경로, Lib가 다른 곳을 가리키는 연결이면 그 대상도."""
    base = server_dir or SERVER_DIR
    candidates = {os.path.abspath(base), os.path.realpath(base), os.path.realpath(os.path.join(base, "Lib"))}
    return sorted({os.path.normcase(c).rstrip("\\/") for c in candidates if c})


def _path_under(path: str, roots: Iterable[str]) -> bool:
    """path(실행 파일)가 roots 중 하나의 아래에 있는지 — 적힌 경로와 실제 경로(연결 풀기) 둘 다 본다."""
    try:
        forms = {os.path.normcase(os.path.abspath(path)), os.path.normcase(os.path.realpath(path))}
    except (OSError, ValueError):
        return False
    return any(f == r or f.startswith(r + os.sep) for f in forms for r in roots)


def _arg_is_ours(arg, roots: Iterable[str]) -> bool:
    """명령줄 인자 하나가 우리 서버를 가리키는지 — 서버 폴더 경로가 들었거나, 우리 모듈 지정·스크립트 이름이다."""
    text = str(arg)
    norm = os.path.normcase(text)
    if any(r + os.sep in norm or norm == r or norm.endswith(r) for r in roots):
        return True
    low = text.strip().strip('"').lower()
    if low.split(":", 1)[0] in _OUR_MODULES:              # "Core.server.app:app" · "Core.speech.tts_launcher"
        return True
    base = low.replace("\\", "/").rsplit("/", 1)[-1]
    return base in _OUR_SCRIPTS


def _safe_call(fn, default):
    """psutil 조회 하나 — 권한 거부·사라짐 등 어떤 오류든 default로 바꾼다."""
    try:
        return fn()
    except Exception:       # psutil.Error(권한 거부·사라짐)·OSError 등 — 판정은 "모름"으로 둔다
        return default


def is_our_process(proc, server_dir: str | None = None) -> bool:
    """proc(psutil.Process)이 우리 서버의 프로세스인지 판정한다(보고서 D1).

    우리 것: 실행 파일이 서버 폴더 아래(llama-server 등)이거나, 명령줄에 서버 폴더 경로·Core.server.app·
    Core.speech.tts_launcher·tts_launcher.py·api_v2.py가 있다. 실행 파일·명령줄을 읽을 수 없으면(권한) 남의 것으로 본다.
    """
    roots = _server_roots(server_dir)
    exe = _safe_call(proc.exe, "") or ""
    if exe and _path_under(exe, roots):
        return True
    return any(_arg_is_ours(a, roots) for a in (_safe_call(proc.cmdline, []) or []))


def _holder(pid: int, server_dir: str | None) -> PortHolder | None:
    """듣는 pid 하나 → PortHolder. 그새 사라진 프로세스는 None(포트도 같이 풀렸다). 자기 자신은 우리 것으로 치지 않는다."""
    try:
        proc = psutil.Process(pid)
    except psutil.NoSuchProcess:
        return None
    except (psutil.Error, OSError):
        return PortHolder(pid, UNKNOWN_PROCESS_NAME, False)
    name = _safe_call(proc.name, "") or UNKNOWN_PROCESS_NAME
    ours = pid != os.getpid() and is_our_process(proc, server_dir)
    return PortHolder(pid, name, ours)


def port_holders(port: int, server_dir: str | None = None) -> List[PortHolder]:
    """그 포트에서 듣는 프로세스 목록(pid 순). psutil이 없거나 조회에 실패하면 빈 목록."""
    if not psutil:
        return []
    holders = (_holder(pid, server_dir) for pid in sorted(pids_listening_on(port)))
    return [h for h in holders if h is not None]


# 잠금 파일 pid 재사용 판정의 시각 여유(초) — 파일 시스템 시각 해상도·쓰기 지연 때문에 잠금을 쓴 주인이 파일 시각보다
# 아주 조금 늦게 시작한 것처럼 보일 수 있다.
PID_REUSE_SLACK_S = 2.0


def pid_started_after(pid: int, since: float, slack: float = PID_REUSE_SLACK_S) -> bool:
    """pid의 지금 프로세스가 since(에포크 초 — 보통 잠금 파일 수정 시각)보다 늦게 시작했는가.

    그렇다면 since에 그 pid를 적은 프로세스는 이미 끝났고 번호만 다른 프로그램이 물려받은 것이다(재부팅 뒤 pid 재사용) —
    업데이트 적용기 잠금(apply.lock)을 "실행 중"으로 오판하지 않게 진입점(openmascotai.update_applier_running)과
    업데이트 서비스(applier_running)가 함께 쓴다. 확인할 수 없으면(psutil 없음·권한 거부·사라짐) False — 기존 판정을 그대로 둔다.
    """
    if not psutil:
        return False
    try:
        return psutil.Process(pid).create_time() > since + slack
    except (psutil.Error, OSError, ValueError, OverflowError):
        return False


def describe_holders(holders: Iterable[PortHolder]) -> str:
    """포트를 쥔 프로세스 목록 → "foo.exe(PID 1234), bar.exe(PID 99)" (로그·[진단]용)."""
    return ", ".join(f"{h.name}(PID {h.pid})" for h in holders)


def port_conflict(port: int) -> List[PortHolder]:
    """마지막 force_free_port(port)가 끄지 않고 남겨 둔 남의 프로세스 목록(없으면 빈 목록) — 감독자 [진단]용."""
    return list(_port_conflicts.get(port, ()))


def port_conflicts() -> Dict[int, List[PortHolder]]:
    """기록된 포트 충돌 전부의 사본 {포트: [남의 프로세스, …]} — 관리 패널 상태(/api/state·/api/server/runtime)가 웹 모니터링
    [진단] 줄과 진단 정보에 싣는다(S4a 후속). 그 포트의 다음 force_free_port가 지우거나 새로 쓴다."""
    # list(items())는 C에서 한 번에 떠서 GIL 아래 원자적 — 감독자 스레드가 기록을 고치는 중에 순회해도
    # "dictionary changed size during iteration"이 나지 않는다(W2 검토 후속)
    return {port: list(holders) for port, holders in list(_port_conflicts.items())}


def clear_port_conflicts() -> None:
    """기록해 둔 포트 충돌을 모두 지운다(테스트 정리용)."""
    _port_conflicts.clear()


def force_free_port(port: int, retries: int = 2) -> bool:
    """포트를 점유한 우리 프로세스(이전 실행의 고아 llama-server/TTS/메인)를 종료해 포트를 비운다.

    retries 회 동안 포트에서 듣는 프로세스를 찾아, 우리 것(is_our_process)만 terminate_tree 하고 PORT_RETRY_WAIT_S씩
    기다린다. 남의 프로그램은 끄지 않는다 — 이름·PID를 경고로 남기고 port_conflict(port)에 기록한 뒤 False(보고서 D1).
    반환: 끝에 포트가 비었으면 True. psutil이 없으면 아무것도 하지 않고 False. 어떤 psutil 오류도 밖으로 내보내지 않는다.
    """
    _port_conflicts.pop(port, None)
    if not psutil: return False
    for i in range(retries):
        holders = port_holders(port)
        if not holders: return True
        ours = [h for h in holders if h.ours]
        foreign = [h for h in holders if not h.ours]
        if ours:
            logger.info(f"포트 {port}를 잡고 있는 이전 실행의 잔여 프로세스를 종료합니다 ({i+1}/{retries}): "
                        f"{describe_holders(ours)}")
            for h in ours:
                terminate_tree(h.pid)
        if foreign:
            _port_conflicts[port] = foreign
            logger.warning(f"포트 {port}를 다른 프로그램이 쓰고 있어 종료하지 않습니다: {describe_holders(foreign)}")
            return False
        time.sleep(PORT_RETRY_WAIT_S)
    return not pids_listening_on(port)


# ANSI CSI 시퀀스 (ESC [ 파라미터 중간바이트 최종바이트) — 색상 코드 등
_ANSI_CSI_RE = re.compile(r"\x1b\[[0-?]*[ -/]*[@-~]")


def sanitize_process_output(raw: bytes) -> str:
    """자식 프로세스 출력 바이트를 로그 표시용 텍스트로 정화한다.

    - NUL 제거: 일부 자식 프로세스(Windows의 onnxruntime 등)가 UTF-16 문자열을
      섞어 내보내면 UTF-8 디코딩 후 NUL이 끼어 글자가 벌어져 보인다.
    - ANSI CSI 제거: 색상 코드(ESC[0;93m 등)는 로그창에서 해석되지 않고
      '←[0;93m'처럼 그대로 보이며, 진단 정규식 매칭에도 방해가 된다.
    """
    text = raw.replace(b"\x00", b"").decode("utf-8", errors="ignore")
    return _ANSI_CSI_RE.sub("", text)
