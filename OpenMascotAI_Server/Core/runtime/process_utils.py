# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/process_utils.py
# 포트 점유 확인·프로세스 트리 종료·자식 프로세스 출력 정화 유틸. Qt 의존 없음.
# 부르는 곳: openmascotai.py(is_port_free)·Core/manager/supervisor*·managed_process(포트 확보·트리 종료)·
# Core/manager/output_pipeline.py(sanitize_process_output)·Core/server/app.py.
# psutil이 없으면 프로세스 관련 함수는 조용히 "못 함"(빈 집합/False)으로 답한다.
# EN: Port/process helpers with no Qt dependency — free-port probe, listener PID lookup, process-tree
#     termination (psutil, degrades gracefully when absent) and child-output sanitizing (NUL/ANSI strip).
#     Used by the entry point, the manager supervisor and the output pipeline.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re
import socket
import time
from typing import Set

try:
    import psutil
except ImportError:
    psutil = None

logger = logging.getLogger("system.process_utils")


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
    """그 포트에서 LISTEN 중인 프로세스 pid 집합. psutil 부재·권한 거부면 빈 집합(예외 없음)."""
    if not psutil: return set()
    pids: Set[int] = set()
    try:
        for c in psutil.net_connections(kind='inet'):
            if c.laddr and c.laddr.port == port and c.status == psutil.CONN_LISTEN and c.pid:
                pids.add(c.pid)
    except psutil.AccessDenied:
        pass
    return pids


def terminate_tree(pid: int, timeout: float = 2.0):
    """psutil을 사용하여 프로세스 트리 전체를 종료합니다."""
    if not psutil:
        logger.warning("psutil 미설치: 프로세스 트리 종료 불가")
        return
    try:
        proc = psutil.Process(pid)
        children = proc.children(recursive=True)
        for p in children:
            try: p.terminate()
            except psutil.NoSuchProcess: pass

        proc.terminate()
        _, alive = psutil.wait_procs(children + [proc], timeout=timeout)

        for p in alive:
            try: p.kill()
            except psutil.NoSuchProcess: pass
        logger.info(f"PID {pid} 프로세스 트리 종료 완료")

    except psutil.NoSuchProcess:
        pass


def force_free_port(port: int, retries: int = 2) -> bool:
    """포트를 점유한 프로세스 트리를 종료해 포트를 비운다(이전 실행의 좀비 llama-server/TTS 정리용).

    retries 회 동안 점유 pid를 찾아 terminate_tree 하고 1초씩 기다린다.
    반환: 끝에 포트가 비었으면 True. psutil이 없으면 아무것도 하지 않고 False.
    주의: 포트를 잡은 것이 무엇이든 죽이므로 우리 서버 포트(3545/3546/3982/4595/3983 등)에만 쓴다.
    """
    if not psutil: return False
    for i in range(retries):
        pids = pids_listening_on(port)
        if not pids: return True
        logger.info(f"포트 {port} 점유 PID 종료 시도 ({i+1}/{retries}): {pids}")
        for pid in pids:
            terminate_tree(pid)
        time.sleep(1.0)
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
