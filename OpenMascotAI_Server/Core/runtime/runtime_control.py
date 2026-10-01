# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/runtime_control.py
# 서버 프로세스의 재시작을 제어하는 모듈입니다.
# 실행 환경(Supervisor, Docker, 단독 실행 등)에 따라 적절한 재시작 방식을 선택합니다.
# 부르는 곳: Core/server/app.py의 재시작 엔드포인트가 응답을 보낸 뒤 BackgroundTask로 restart_auto()를 부른다.
# 관리 패널의 supervisor(Core/manager/supervisor.py)는 메인 env에 RUN_UNDER_SUPERVISOR=1을 넣어 띄운다 — 그 아래에서는
# RESTART_EXIT_CODE로 끝나고 감독자가 전체(LLM·TTS·ASR·메인)를 다시 띄운다(보고서 R6). 자기 재실행은 단독 실행 전용이다 —
# Windows는 새 프로세스를 띄우고 끝내며(execv는 공백 경로 인자를 가른다), 다른 OS는 execv.
# EN: Restart control for the main server process — under the management panel's supervisor
#     (RUN_UNDER_SUPERVISOR=1) it exits with RESTART_EXIT_CODE so the supervisor restarts every service;
#     under other managers (gunicorn env hints) it SIGTERMs itself so the parent respawns; standalone it
#     relaunches the same command line (Windows: spawn + exit, since execv splits paths with spaces; elsewhere
#     execv), restoring the `-m module` form so sys.path is not hijacked.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys
import time
import signal
import logging
import subprocess

# 로거 설정
logger = logging.getLogger("system.runtime_control")

# 관리 패널 감독자가 메인 서버 env에 넣는 표시(Core/manager/supervisor_launch._start_main).
SUPERVISOR_ENV = "RUN_UNDER_SUPERVISOR"
# 감독자 아래 /restart의 종료 코드 — 75는 sysexits의 EX_TEMPFAIL("잠시 뒤 다시")이다. 감독자는 이 코드를
# 비정상 종료가 아니라 재시작 요청으로 읽고 전체를 다시 띄운다(Core/manager/supervisor._on_finished).
RESTART_EXIT_CODE = 75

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
            under_manager_supervisor()
    )


def under_manager_supervisor() -> bool:
    """관리 패널 감독자(Core/manager/supervisor.py)가 띄운 메인 서버인지 — 감독자가 env에 SUPERVISOR_ENV=1을 넣는다."""
    return os.environ.get(SUPERVISOR_ENV) == "1"


def exit_for_supervisor_restart():
    """관리 패널 감독자 아래의 재시작 — RESTART_EXIT_CODE로 프로세스를 끝내 감독자가 전체를 다시 띄우게 한다.

    execv로 자신을 바꿔 띄우면 감독자는 원래 프로세스의 종료만 보고 "정지"로 표시하는데, 부모 없는 새 메인
    서버가 3545에서 계속 돈다(보고서 R6 실측). 이 함수는 BackgroundTask의 워커 스레드에서 불리므로 sys.exit
    (그 스레드만 끝난다) 대신 os._exit을 쓴다 — 그 전에 표준 출력 버퍼를 비워 마지막 줄이 파이프에 남게 한다.
    """
    logger.info(f"🔄 관리 패널 감독자 감지: 종료 코드 {RESTART_EXIT_CODE}로 끝내 전체 재시작을 요청합니다.")   # loc-ignore — 로그
    time.sleep(0.5)  # 응답 전송 및 로그 플러시를 위한 여유 시간
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.flush()
        except Exception:
            pass     # 닫힌 파이프 등 — 종료를 막지 않는다
    os._exit(RESTART_EXIT_CODE)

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


def reexec_self(windows=None):
    """
    단독 실행 환경(python main.py, uvicorn 직행 등)에서 자기 자신을 같은 명령줄로 다시 띄웁니다.

    Windows의 os.execv는 인자를 따옴표 없이 이어 붙여 공백이 든 경로(사용자 폴더·Program Files)가 갈라진다 —
    관리 패널 진입점의 재기동(openmascotai._launch_again, S4a)과 같이 Windows는 인자 목록 그대로 새 프로세스를 띄우고
    이 프로세스를 끝낸다. BackgroundTask의 워커 스레드에서 불리므로 sys.exit(그 스레드만 끝난다) 대신 os._exit.
    다른 OS는 지금처럼 os.execv로 그 자리에서 바꾼다. windows는 테스트 대역용(기본은 지금 OS).
    """
    logger.info("🔄 단독 실행 환경 감지: 같은 명령줄로 프로세스를 다시 띄웁니다.")
    time.sleep(0.5) # 로그 플러시 대기

    main = sys.modules.get("__main__")
    spec = getattr(main, "__spec__", None)
    cmd = reexec_command(sys.executable, sys.argv, getattr(spec, "name", None))
    logger.info("재실행 명령: " + " ".join(cmd))
    if (os.name == "nt") if windows is None else windows:
        for stream in (sys.stdout, sys.stderr):
            try:
                stream.flush()
            except Exception:
                pass     # 닫힌 파이프 등 — 재시작을 막지 않는다
        subprocess.Popen(cmd)
        os._exit(0)
    os.execv(cmd[0], cmd)

def restart_auto():
    """
    실행 환경을 자동으로 감지하여 최적의 재시작 방식을 수행합니다.
    - 관리 패널 감독자(RUN_UNDER_SUPERVISOR=1): RESTART_EXIT_CODE로 종료 -> 감독자가 전체 재기동
    - 외부 관리자(Gunicorn 등): 워커 종료(SIGTERM) -> 자동 재생성 유도
    - 단독 실행 환경: 같은 명령줄로 다시 띄움(Windows는 새 프로세스 + 종료, 다른 OS는 os.execv 교체)
    """
    if under_manager_supervisor():
        exit_for_supervisor_restart()
    elif under_supervisor():
        restart_worker()
    else:
        reexec_self()
