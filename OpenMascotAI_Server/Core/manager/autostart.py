# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/autostart.py
# 서버 자동 시작·로그인 시 관리 패널 실행(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐).
#   · 서버 자동 시작: 관리 패널을 켤 때 메인 서버도 시작한다. 설정은 data/ui_prefs.json(auto_start_server — 재시작 없음).
#     app.py의 기동 점검 스레드가 필수 파일 점검 뒤 maybe_auto_start를 부른다 — 이미 실행 중·컨셉 생성 중·준비가 덜 됨
#     (readiness.setup_check — 필수 파일·대화 모델)이면 시작하지 않고 System 로그에 까닭을 남긴다(아무도 확인창에 답할 수 없다).
#   · 로그인 시 패널 실행: Windows 사용자 시작 프로그램(HKCU\...\Run)에 값 하나를 둔다. 따로 저장하지 않고 레지스트리가 곧
#     상태다(DB 복원·설정 초기화와 어긋나지 않게). 값은 따옴표로 감싼 파이썬 + 진입 스크립트 경로다. 파이썬은 같은 폴더의
#     pythonw.exe(콘솔 창이 없는 파이썬)가 있으면 그것이다(묶음 S11 사용자 결정 — python.exe면 검은 명령 창이 같이 뜨고 그 창을
#     닫으면 패널도 꺼졌다). 포터블 설치를 옮기거나 예전 등록(python.exe)이면 지금 명령과 달라 login_status의 stale로 알리고,
#     다시 켜면(set_login(True)) 지금 명령으로 고친다.
#     로그인으로 뜬 패널은 작업 폴더가 System32라 진입 파일(openmascotai.py)이 서버 폴더로 옮긴 뒤 띄운다. pythonw라 표준
#     출력·오류가 없어 진입 파일이 os.devnull로 채우고(ensure_std_streams), 콘솔 자식(llama-server·python.exe)은 창 없이
#     띄운다(process_utils.console_child_flags·console_interpreter).
# winreg는 쓰는 자리에서 불러온다(_winreg) — 테스트가 가짜로 바꿔 끼워 실 레지스트리를 건드리지 않는다.
# 부르는 곳: Core/manager/app.py(기동 점검 뒤 maybe_auto_start)·routes/maintenance.py(GET/PUT /api/autostart).
# EN: Start the main server together with the panel (ui_prefs flag, skipped when already running, busy or not ready)
#     and launch the panel at Windows sign-in through one HKCU Run value whose presence is the state (stale when the
#     portable install moved or an old python.exe entry remains). The entry uses pythonw.exe from the same folder when
#     present, so no console window opens. winreg is resolved lazily so tests can swap in a fake.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import sys

from Core.manager import concept_gen, readiness
from Core.runtime import ui_prefs

logger = logging.getLogger("system.manager.autostart")

RUN_KEY_PATH = r"Software\Microsoft\Windows\CurrentVersion\Run"
RUN_VALUE_NAME = "OpenMascotAI Server"          # HKCU Run 값 이름 — 클라이언트 앱의 시작 프로그램과 겹치지 않게
SERVER_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ENTRY_SCRIPT = os.path.join(SERVER_DIR, "openmascotai.py")


def supported() -> bool:
    """로그인 시 실행을 설정할 수 있는 OS인가(Windows만) — 테스트가 바꿔 끼운다."""
    return os.name == "nt"


def _winreg():
    """winreg 모듈(Windows 표준 라이브러리) — 테스트가 가짜로 바꿔 끼운다."""
    import winreg
    return winreg


def windowless_interpreter(executable: str) -> str:
    """로그인 시 실행에 쓸 파이썬 — 같은 폴더에 pythonw.exe(콘솔 창이 없는 파이썬)가 있으면 그것, 없으면 받은 그대로.
    python.exe로 띄우면 검은 명령 창이 같이 뜨고 그 창을 닫으면 패널도 꺼졌다(묶음 S11 사용자 결정). 이미 pythonw.exe면 그대로다."""
    folder = os.path.dirname(executable)
    candidate = os.path.join(folder, "pythonw.exe") if folder else ""
    return candidate if candidate and os.path.isfile(candidate) else executable


def launch_command(executable: str | None = None, frozen: bool | None = None) -> str:
    """HKCU Run에 넣을 명령 — 따옴표로 감싼 파이썬과 진입 스크립트(경로의 공백 대비). 파이썬은 같은 폴더의 pythonw.exe가 있으면
    그것(windowless_interpreter — 명령 창 없이 패널 창만 뜬다). 얼린 실행 파일(배포 exe)은 그 파일만."""
    exe = executable or sys.executable
    is_frozen = getattr(sys, "frozen", False) if frozen is None else frozen
    return f'"{exe}"' if is_frozen else f'"{windowless_interpreter(exe)}" "{ENTRY_SCRIPT}"'


def registered_command() -> str | None:
    """HKCU Run에 등록된 우리 값(없으면 None). 지원하지 않는 OS거나 Run 키를 읽지 못하면(권한 등) None — 상태 읽기는 곁가지라
    화면을 깨지 않고 '등록 안 됨'으로 본다(쓰기 실패는 set_login이 그대로 올린다)."""
    if not supported():
        return None
    winreg = _winreg()
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY_PATH, 0, winreg.KEY_QUERY_VALUE) as key:
            value, _kind = winreg.QueryValueEx(key, RUN_VALUE_NAME)
    except OSError:          # FileNotFoundError(값·키 없음) 포함
        return None
    return str(value)


def _same_command(a: str, b: str) -> bool:
    """두 명령이 같은 파일을 가리키는가 — Windows 경로는 대소문자·구분자를 가리지 않는다."""
    return os.path.normcase(a.strip()) == os.path.normcase(b.strip())


def login_status() -> dict:
    """{"supported", "registered", "stale"} — stale은 등록된 명령이 지금 명령(launch_command)과 다를 때(설치를 옮김, 예전
    python.exe 등록 — 명령 창이 같이 뜨던 것). 화면은 [다시 등록]을 권한다."""
    if not supported():
        return {"supported": False, "registered": False, "stale": False}
    current = registered_command()
    return {"supported": True, "registered": current is not None,
            "stale": current is not None and not _same_command(current, launch_command())}


def set_login(enabled: bool) -> None:
    """로그인 시 관리 패널 실행을 켠다(지금 명령으로 등록·덮어쓰기 — 옮긴 설치도 고친다) 또는 끈다(값 삭제, 없으면 그대로).
    지원하지 않는 OS면 RuntimeError, 레지스트리 쓰기 실패는 OSError 그대로(라우트가 사람 말로 알린다)."""
    if not supported():
        raise RuntimeError("login launch is supported on Windows only")
    winreg = _winreg()
    with winreg.CreateKeyEx(winreg.HKEY_CURRENT_USER, RUN_KEY_PATH, 0,
                            winreg.KEY_SET_VALUE | winreg.KEY_QUERY_VALUE) as key:
        if enabled:
            winreg.SetValueEx(key, RUN_VALUE_NAME, 0, winreg.REG_SZ, launch_command())
            return
        try:
            winreg.DeleteValue(key, RUN_VALUE_NAME)
        except FileNotFoundError:
            pass


def maybe_auto_start(supervisor, downloads, schedule, ready=None) -> str:
    """기동 점검 뒤(워커 스레드) 서버 자동 시작 — 켜져 있고 시작할 수 있으면 schedule(supervisor.start)로 시작을 맡긴다.

    schedule은 코루틴 함수를 받아 이벤트 루프에서 돌리는 함수(app.py가 call_soon_threadsafe로 감싼다). ready는 준비 점검
    함수(기본 readiness.setup_check(downloads) — 테스트가 바꿔 끼운다). 결과: "off"(꺼짐)·"running"(이미 실행 중)·
    "busy"(컨셉 생성 중)·"not_ready"(필수 파일·대화 모델이 덜 됨)·"started"(시작을 맡김). 사람이 볼 까닭은 System 로그에 남긴다.
    """
    if not ui_prefs.auto_start_server():
        return "off"
    if supervisor.procs["main"].alive:
        logger.info("[자동 시작] 메인 서버가 이미 실행 중입니다")
        return "running"
    if concept_gen.is_running():
        logger.warning("[자동 시작] 컨셉 생성이 진행 중이라 서버를 자동으로 시작하지 않았습니다 — 끝난 뒤 [시작]을 누르세요")
        return "busy"
    check = ready() if ready is not None else readiness.setup_check(downloads)
    if not check.get("ready"):
        logger.warning("[자동 시작] 필수 파일이나 대화 모델이 준비되지 않아 서버를 자동으로 시작하지 않았습니다 — "
                       "모니터링 탭 시작하기 카드를 확인하세요")
        return "not_ready"
    logger.info("[자동 시작] 관리 패널과 함께 메인 서버를 시작합니다")
    schedule(supervisor.start)
    return "started"
