"""Core/runtime/runtime_control.py 커버: 자기 재실행 명령줄 재구성.

실패 사례(2026-08-26): 감독자는 메인 서버를 `python -m uvicorn ...`로 띄우는데,
`-m` 실행에서는 runpy가 sys.argv[0]을 **모듈 파일의 절대 경로**로 채운다
(.../site-packages/uvicorn/__main__.py). 그걸 그대로 execv에 넘기면 스크립트를
경로로 실행하게 되어 sys.path[0]이 uvicorn 패키지 폴더가 되고, 그 안의
logging.py가 표준 라이브러리를 가려 `logging.Formatter`에서 죽었다.
"""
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
