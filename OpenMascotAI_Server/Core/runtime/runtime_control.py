# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/runtime_control.py
# 서버 프로세스의 재시작을 제어하는 모듈입니다.
# 실행 환경(Supervisor, Docker, 단독 실행 등)에 따라 적절한 재시작 방식을 선택합니다.
# 부르는 곳: Core/server/app.py의 재시작 엔드포인트가 응답을 보낸 뒤 BackgroundTask로 restart_auto()를 부른다.
# 관리 패널의 supervisor가 메인 서버를 `-m uvicorn`으로 띄우므로 실제로는 reexec_self() 경로가 주로 쓰인다.
# EN: Restart control for the main server process — under a supervisor (gunicorn/systemd env hints)
#     it SIGTERMs itself so the parent respawns; standalone it execv()s the same command line,
#     restoring the `-m module` form so sys.path is not hijacked. Called from Core/server/app.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys
import time
import signal
import logging

# 로거 설정
logger = logging.getLogger("system.runtime_control")

def under_supervisor() -> bool:
    """
    현재 프로세스가 외부 관리자(Gunicorn, systemd, Docker, Supervisor 등)에 의해
    관리되고 있는지 확인합니다.
    
    Returns:
        bool: 외부 관리자 하에서 실행 중이면 True, 아니면 False
    """
    # 환경 변수를 통해 Supervisor 실행 여부 힌트 확인
    return (
            "GUNICORN_CMD_ARGS" in os.environ or
            "GUNICORN_WORKER_TMP_DIR" in os.environ or
            os.environ.get("RUN_UNDER_SUPERVISOR") == "1"
    )

def restart_worker():
    """
    워커 프로세스를 정상 종료(SIGTERM)합니다.
    외부 관리자가 프로세스 종료를 감지하고 자동으로 새 워커를 생성하도록 유도합니다.
    """
    logger.info("🔄 Supervisor 환경 감지: 워커 프로세스를 종료하여 재시작을 유도합니다.")
    time.sleep(0.5)  # 응답 전송 및 로그 플러시를 위한 여유 시간
    
    try:
        # 현재 프로세스에 종료 시그널 전송
        os.kill(os.getpid(), signal.SIGTERM)
    except Exception as e:
        logger.warning(f"⚠️ SIGTERM 전송 실패 ({e}), 강제 종료(os._exit)를 시도합니다.")
        # SIGTERM이 실패하면 강제 종료
        os._exit(0)

def reexec_command(executable: str, argv: list, main_spec_name):
    """현재 프로세스를 그대로 다시 띄우는 명령줄을 만듭니다.

    `python -m pkg` 로 실행된 프로세스는 sys.argv[0]이 **모듈 파일의 절대 경로**다
    (runpy가 그렇게 채운다). 그걸 그대로 execv에 넘기면 "스크립트를 경로로 실행"이
    되어 sys.path[0]이 그 파일의 폴더로 바뀐다 — 감독자가 쓰는 `-m uvicorn`에서는
    site-packages/uvicorn 이 되고, 그 안의 logging.py가 표준 라이브러리를 가려
    `logging.Formatter`에서 죽는다(2026-08-26 실측). 그래서 `-m` 형태를 복원한다.

    Args:
        executable: 파이썬 인터프리터 경로 (sys.executable)
        argv: 실행 인자 (sys.argv)
        main_spec_name: __main__ 모듈의 spec 이름. `-m pkg`면 "pkg.__main__",
            `-m pkg.mod`면 "pkg.mod", 스크립트 직행이면 None.

    Returns:
        list: execv에 넘길 명령줄
    """
    name = main_spec_name or ""
    if name.endswith(".__main__"):
        name = name[: -len(".__main__")]
    # 되살릴 모듈명이 없으면(스크립트 직행) argv가 이미 올바른 명령줄이다.
    if not name or name == "__main__":
        return [executable] + list(argv)
    return [executable, "-m", name] + list(argv[1:])


def reexec_self():
    """
    단독 실행 환경(python main.py, uvicorn 직행 등)에서 자기 자신을 재실행(execv)합니다.
    현재 프로세스를 새로운 프로세스로 교체합니다.
    """
    logger.info("🔄 단독 실행 환경 감지: os.execv를 사용하여 프로세스를 재실행합니다.")
    time.sleep(0.5) # 로그 플러시 대기

    main = sys.modules.get("__main__")
    spec = getattr(main, "__spec__", None)
    cmd = reexec_command(sys.executable, sys.argv, getattr(spec, "name", None))
    logger.info("재실행 명령: " + " ".join(cmd))
    os.execv(cmd[0], cmd)

def restart_auto():
    """
    실행 환경을 자동으로 감지하여 최적의 재시작 방식을 수행합니다.
    - Supervisor/Gunicorn 환경: 워커 종료 -> 자동 재생성 유도
    - 단독 실행 환경: os.execv로 프로세스 교체
    """
    if under_supervisor():
        restart_worker()
    else:
        reexec_self()
