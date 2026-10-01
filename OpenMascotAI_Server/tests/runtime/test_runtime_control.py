"""Core/runtime/runtime_control.py 커버: 자기 재실행 명령줄 재구성 + 실행 환경별 재시작 분기.

실패 사례(2026-08-26): 단독 실행(execv 경로)의 메인 서버가 `python -m uvicorn ...`으로 떠 있으면
`-m` 실행에서는 runpy가 sys.argv[0]을 **모듈 파일의 절대 경로**로 채운다
(.../site-packages/uvicorn/__main__.py). 그걸 그대로 execv에 넘기면 스크립트를
경로로 실행하게 되어 sys.path[0]이 uvicorn 패키지 폴더가 되고, 그 안의
logging.py가 표준 라이브러리를 가려 `logging.Formatter`에서 죽었다.

재시작 분기(보고서 R6, 2026-09-29): 관리 패널 감독자 아래(RUN_UNDER_SUPERVISOR=1)에서는 execv 대신
RESTART_EXIT_CODE로 끝나 감독자가 전체를 다시 띄운다. 감독자가 이 변수를 넣지 않던 시절에는 항상 execv라
패널은 "정지"로 표시되는데 부모 없는 새 메인 서버가 포트를 계속 잡았다.
"""
import os
import types

import pytest

import Core.runtime.runtime_control as runtime_control
from Core.runtime.runtime_control import reexec_command

UVICORN_MAIN = r"C:\envs\projectLucia\Lib\site-packages\uvicorn\__main__.py"
PY = r"C:\envs\projectLucia\python.exe"


def test_module_launch_is_rebuilt_as_dash_m():
    """`python -m uvicorn ...`는 다시 `-m uvicorn ...`으로 띄워야 한다."""
    argv = [UVICORN_MAIN, "Core.server.app:app", "--host", "127.0.0.1", "--port", "8000"]

    cmd = reexec_command(PY, argv, "uvicorn.__main__")

    assert cmd == [PY, "-m", "uvicorn",
                   "Core.server.app:app", "--host", "127.0.0.1", "--port", "8000"]


def test_module_launch_never_reruns_the_package_file_as_a_script():
    """회귀 방어 — 명령줄에 패키지 내부 .py 경로가 남으면 sys.path[0]이 그 폴더가 된다."""
    argv = [UVICORN_MAIN, "Core.server.app:app"]

    cmd = reexec_command(PY, argv, "uvicorn.__main__")

    assert UVICORN_MAIN not in cmd
    assert not any(str(a).endswith("__main__.py") for a in cmd)


def test_plain_module_launch_keeps_full_dotted_name():
    """`python -m pkg.mod`는 spec 이름이 그대로다(.__main__이 붙지 않는다)."""
    argv = [r"C:\py\Lib\http\server.py", "8080"]

    assert reexec_command(PY, argv, "http.server") == [PY, "-m", "http.server", "8080"]


def test_script_launch_is_unchanged():
    """`python openmascotai.py ...` 처럼 스크립트 직행이면 argv를 그대로 쓴다."""
    argv = ["openmascotai.py", "--verbose"]

    assert reexec_command(PY, argv, None) == [PY, "openmascotai.py", "--verbose"]


def test_bare_main_spec_falls_back_to_argv():
    """spec 이름이 '__main__'뿐이면 되살릴 모듈명이 없다 — argv 그대로가 최선이다."""
    argv = ["something.py"]

    assert reexec_command(PY, argv, "__main__") == [PY, "something.py"]


def test_empty_argv_does_not_crash():
    """방어 — argv가 비어도 인터프리터만이라도 돌려준다."""
    assert reexec_command(PY, [], None) == [PY]


# ── 실행 환경별 재시작 분기 (보고서 R6) ───────────────────────────────────────

_GUNICORN_KEYS = ("GUNICORN_CMD_ARGS", "GUNICORN_WORKER_TMP_DIR")


def _standalone_env(monkeypatch):
    """외부 관리자·감독자 힌트를 모두 뺀 단독 실행 env로 만든다."""
    for key in (*_GUNICORN_KEYS, "RUN_UNDER_SUPERVISOR"):
        monkeypatch.delenv(key, raising=False)


class _Exited(Exception):
    """os._exit 대역이 던진다 — 테스트 프로세스를 끝내지 않고 호출 지점에서 멈춘다."""


def _trap_process_exits(monkeypatch) -> list:
    """os._exit·execv·kill(SIGTERM)·sleep을 가로채 호출 순서를 기록한다."""
    calls = []

    def fake_exit(code):
        calls.append(("_exit", code))
        raise _Exited(code)

    monkeypatch.setattr(runtime_control.os, "_exit", fake_exit)
    monkeypatch.setattr(runtime_control.os, "execv", lambda *a: calls.append(("execv", a)))
    monkeypatch.setattr(runtime_control.os, "kill", lambda *a: calls.append(("kill", a)))
    monkeypatch.setattr(runtime_control.time, "sleep", lambda s: calls.append(("sleep", s)))
    monkeypatch.setattr(runtime_control.subprocess, "Popen", lambda cmd, **kw: calls.append(("popen", list(cmd))))
    return calls


def test_under_supervisor_reads_run_under_supervisor_env(monkeypatch):
    """감독 여부는 환경 변수로 판정한다 — 관리 패널 감독자가 메인 env에 RUN_UNDER_SUPERVISOR=1을 넣는다."""
    _standalone_env(monkeypatch)
    assert runtime_control.under_supervisor() is False
    assert runtime_control.under_manager_supervisor() is False

    monkeypatch.setenv("RUN_UNDER_SUPERVISOR", "1")
    assert runtime_control.under_supervisor() is True
    assert runtime_control.under_manager_supervisor() is True

    monkeypatch.setenv("RUN_UNDER_SUPERVISOR", "0")
    assert runtime_control.under_manager_supervisor() is False
    assert runtime_control.SUPERVISOR_ENV == "RUN_UNDER_SUPERVISOR"


def test_restart_auto_under_manager_supervisor_exits_with_restart_code(monkeypatch):
    """감독자 아래 — 응답 여유(0.5초) 뒤 os._exit(75)로 끝난다. execv·SIGTERM은 쓰지 않는다."""
    _standalone_env(monkeypatch)
    monkeypatch.setenv("RUN_UNDER_SUPERVISOR", "1")
    calls = _trap_process_exits(monkeypatch)

    with pytest.raises(_Exited):
        runtime_control.restart_auto()

    assert runtime_control.RESTART_EXIT_CODE == 75
    assert calls == [("sleep", 0.5), ("_exit", 75)]


def test_restart_auto_standalone_still_reexecs(monkeypatch):
    """감독자 밖(단독 실행)은 자신을 다시 띄운다 — Windows는 새 프로세스 + 종료, 다른 OS는 execv 교체."""
    _standalone_env(monkeypatch)
    calls = _trap_process_exits(monkeypatch)

    try:
        runtime_control.restart_auto()
    except _Exited:
        pass

    expected = ["popen", "_exit"] if os.name == "nt" else ["execv"]
    assert [name for name, _ in calls if name != "sleep"] == expected


def test_reexec_self_on_windows_spawns_a_new_process_then_exits(monkeypatch):
    """Windows의 os.execv는 인자를 따옴표 없이 이어 붙여 공백이 든 경로(사용자 폴더 등)가 갈라진다 — 진입점 재기동(S4a)과
    같이 새 프로세스를 띄우고(인자 목록 그대로) 이 프로세스를 끝낸다. 워커 스레드에서 불리므로 sys.exit 대신 os._exit."""
    calls = _trap_process_exits(monkeypatch)
    monkeypatch.setattr(runtime_control.sys, "argv", ["C:/Program Files/OpenMascotAI/server.py", "--port", "3545"])
    monkeypatch.setattr(runtime_control.sys, "executable", "C:/Users/My Name/python.exe")
    monkeypatch.setitem(runtime_control.sys.modules, "__main__", types.SimpleNamespace(__spec__=None))

    with pytest.raises(_Exited):
        runtime_control.reexec_self(windows=True)

    names = [c for c in calls if c[0] != "sleep"]
    assert names == [("popen", ["C:/Users/My Name/python.exe", "C:/Program Files/OpenMascotAI/server.py",
                                "--port", "3545"]), ("_exit", 0)]


def test_reexec_self_elsewhere_replaces_the_process_with_execv(monkeypatch):
    calls = _trap_process_exits(monkeypatch)
    monkeypatch.setitem(runtime_control.sys.modules, "__main__", types.SimpleNamespace(__spec__=None))
    runtime_control.reexec_self(windows=False)
    assert [name for name, _ in calls if name != "sleep"] == ["execv"]


def test_restart_auto_under_gunicorn_keeps_sigterm_path(monkeypatch):
    """gunicorn 같은 외부 관리자 아래는 기존 SIGTERM 경로(restart_worker) 그대로다."""
    _standalone_env(monkeypatch)
    monkeypatch.setenv("GUNICORN_CMD_ARGS", "--workers 1")
    calls = _trap_process_exits(monkeypatch)

    runtime_control.restart_auto()

    assert [name for name, _ in calls if name != "sleep"] == ["kill"]
