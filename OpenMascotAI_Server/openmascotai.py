# openmascotai.py
# ──────────────────────────────────────────────────────────────────────────────
# OpenMascotAI 관리 UI 진입점 (ui_main.py 대체).
# 관리용 FastAPI 서버를 스레드로 띄우고, pywebview 창(실패 시 기본 브라우저)으로 연다.
#
# 실행 흐름(`python openmascotai.py` → use_server_folder() → run()):
#   0. 콘솔 없이(pythonw — 로그인 시 실행) 떠 비어 있는 표준 출력·오류를 os.devnull로 채운다(ensure_std_streams, 맨 먼저).
#      import 전에 Lib/ffmpeg를 PATH 앞에 끼운다(윈도우, 아래 최상단 블록). 직접 실행하면 작업 폴더를 서버 폴더로 옮긴다
#      (use_server_folder — Windows 로그인 시 실행(HKCU Run, 보고서 F11)은 작업 폴더가 System32다).
#   1. silence_proactor_connection_lost() — 종료 시 무해한 asyncio 트레이스백 억제.
#   2. set_taskbar_identity() — 작업표시줄에서 파이썬이 아닌 독립 앱으로 표시.
#   2-1. find_running_panel() — 3990~4009에 이미 떠 있는 관리 패널이 있으면 그 창을 앞으로(없으면 기본 브라우저로)
#      보여 주고 새 프로세스는 아무것도 만들지 않고 끝낸다(보고서 D11 — 두 패널이 같은 DB·서버 포트를 나눠 쓰며 한쪽
#      정지가 다른 쪽 서버를 죽이고, 두 번째 패널의 create_app이 첫 패널의 진행 중인 업데이트(_update/)를 정리하던 문제).
#   2-2. recover_interrupted_update() — 결과 표식 없이 끊긴 업데이트 적용을 관리 앱을 불러오기 전에 백업에서 되돌린다
#      (보고서 D10 — 신·구 파일이 섞이면 Core.manager.app import부터 실패해 cleanup_leftovers의 복원이 돌 기회가 없다).
#      파일을 되돌렸으면 되돌려진 진입 파일로 다시 띄운다(restart_after_recovery — 메모리의 새 코드가 옛 트리 위에서 돌지
#      않게). 적용기가 아직 돌고 있으면(apply.lock pid 생존) 안내만 하고 끝낸다 — 적용기가 끝나면 패널을 스스로 다시 띄운다.
#      복원이 실패해도 기동은 이어 간다(결과 표식이 없어 cleanup_leftovers가 다시 시도한다).
#   3. pick_port() — 3990~4009 중 빈 포트 하나를 관리 서버용으로 고른다.
#   4. load_create_app()으로 Core.manager.app을 불러와 관리 FastAPI 앱을 만들고 uvicorn을 데몬 스레드로 띄운다.
#      (메인 서버·llama-server·TTS 등 자식 프로세스 기동은 관리 서버 안의 supervisor가 맡는다.)
#   5. wait_ready()(uvicorn 바인딩 확인) + verify_manager()(/api/state 계약 확인) — 실패면 exit(1).
#   6. try_native_window() — pywebview 창을 띄우고 닫힐 때까지 블로킹(메인 스레드).
#      창을 만들기 전에 WebView2 런타임을 확인한다(webview2_available) — 없으면 pywebview가 IE(mshtml)로 떨어져
#      ES 모듈 웹 UI가 빈 패널이 되므로 처음부터 기본 브라우저로 연다(조사 A8 #15).
#      창 X는 서버 실행 중·다운로드 중·미적용 변경·저장하지 않은 입력이 있으면 먼저 묻는다(make_close_guard, closing 이벤트).
#      합친 모델을 만드는 중·컨셉을 만드는 중이어도 묻는다(점검 2026-11-17 S-14).
#      창을 못 띄우면 webbrowser.open()으로 폴백하고 종료 버튼(/api/shutdown)을 기다린다.
#   7. finish() — POST /api/shutdown으로 자식 프로세스까지 정리하고 uvicorn을 내린다.
#      (atexit에도 등록해 예외 경로에서도 한 번은 시도; finished 이벤트로 멱등)
# 기동 실패(포트를 못 잡음·관리 서버가 안 뜸·run()에서 새어 나온 예외)는 data/logs/panel-launch.log에도 남긴다(note_launch_failure —
# 콘솔 없이 뜬 로그인 시 실행은 print·트레이스백이 os.devnull로 간다, 점검 2026-11-17 S-13).
# 업데이트 복원 전에 불러오는 서버 모듈은 잎 모듈 process_utils뿐이다 — 이 진입 파일도 업데이트 대상이라(복원이 옛 파일로
# 되돌려 놓을 수도 있다) 그 밖의 Core 모듈(panel_window·webview2·관리 앱)은 쓰는 자리에서 늦게, 실패를 감싸서 불러온다.
# 서드파티도 같다 — uvicorn은 run()이 쓰기 직전에 불러온다(pip 단계에서 끊겨 깨졌어도 복원 안내까지는 간다). httpx·webview는
# 원래 함수 안에서 불러오고, process_utils의 psutil은 불러오지 못하면(반쯤 깔린 경우 포함) None으로 대신한다.
# EN: Entry point of the OpenMascotAI control panel. Starts the manager FastAPI app (Core/manager/app.py)
#     on a daemon uvicorn thread, verifies it is really ours, then opens a pywebview window (fallback:
#     default browser) and shuts child processes down via /api/shutdown when the window closes.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys


def ensure_std_streams() -> None:
    """콘솔 없이 뜨면(pythonw — 로그인 시 실행, 묶음 S11 사용자 결정) sys.stdout·sys.stderr가 None이다. print는 조용히 넘어가지만
    sys.stdout.flush()(_launch_again)와 uvicorn 로그 설정(sys.stdout.isatty())은 AttributeError로 기동을 깨뜨린다(2026-10-02
    실측 — uvicorn.Config가 ValueError). 빈 쪽만 os.devnull로 채운다 — 콘솔이 있으면 그대로 둔다. 패널 로그는 원래부터 System
    로그창(log_bus)과 진단 로그 파일(diag_log, 켰을 때)로 남는다."""
    for name in ("stdout", "stderr"):
        if getattr(sys, name) is None:
            setattr(sys, name, open(os.devnull, "w", encoding="utf-8"))


ensure_std_streams()   # 아래 어떤 코드(FFmpeg 경고 print·uvicorn)보다 먼저

# [중요] FFmpeg DLL 경로 강제 인식 — 다른 import보다 먼저 (ui_main.py 줄 4~16 이식)
if os.name == "nt":
    base_dir = os.path.dirname(os.path.abspath(__file__))
    ffmpeg_bin_path = os.path.join(base_dir, "Lib", "ffmpeg")
    if os.path.exists(ffmpeg_bin_path):
        os.environ["PATH"] = ffmpeg_bin_path + os.pathsep + os.environ.get("PATH", "")
    else:
        print(f"[경고] 윈도우 환경: FFmpeg 내장 폴더를 찾을 수 없습니다: {ffmpeg_bin_path}")

import atexit
import importlib.util
import logging
import subprocess
import threading
import time
import types
import webbrowser

# 잎 모듈(표준 라이브러리·psutil)이라 업데이트 복원 전에 불러도 안전하다. 관리 앱(Core.manager.app)은 복원 뒤에 load_create_app이.
from Core.runtime.process_utils import is_port_free

logger = logging.getLogger("system")   # create_app 뒤에는 관리 패널 로그창으로 흐른다(log_bus)

MANAGER_HOST = "127.0.0.1"
MANAGER_PORT_START = 3990   # 메인(3545)/오디오(3546)/LLM(3982)/TTS(4595)와 겹치지 않는 대역
MANAGER_PORT_COUNT = 20     # 3990~4009
# 기존 패널 확인 한 건의 시한(초) — /api/state는 GPU 열거·빌드 검사를 하므로 추론 중인 패널도 넉넉히 기다리되,
# 대역 안의 응답 없는 남의 서버가 기동을 오래 붙잡지 않게 기본(10초)보다 짧게 둔다.
PANEL_PROBE_TIMEOUT = 5.0
WINDOW_TITLE = "OpenMascotAI — 관리 패널"
WINDOW_TITLE_EN = "OpenMascotAI — Control Panel"

# 서버 자체 업데이트의 작업 폴더·적용기 잠금 — Core/manager/update(service.UPDATE_DIR·applier.LOCK_NAME)와 같은 이름.
# 복원 전에는 그 패키지(관리 앱 쪽)를 불러오지 않으려고 이름만 여기 둔다.
UPDATE_DIR_NAME = "_update"
APPLY_LOCK_NAME = "apply.lock"
_STAGE_PACKAGE = "_openmascotai_stage_update"   # stage의 journal·manifest를 불러 둘 사설 패키지 이름(Core.* 와 섞이지 않게)
_MISSING = object()
# 복원 뒤 다시 띄운 프로세스 표시 — 그 프로세스가 또 재기동하지 않게 한 번 더 막는다(결과 표식 restored가 이미 막는다).
RESTART_ENV = "OPENMASCOTAI_RESTARTED_AFTER_RESTORE"
# 기동 실패 기록(data/logs/panel-launch.log) — 콘솔 없이 뜬 실행(로그인 시 실행)의 실패 흔적(note_launch_failure, 점검 S-13)
LAUNCH_LOG_NAME = "panel-launch.log"
LAUNCH_LOG_MAX_BYTES = 256 * 1024


def window_title() -> str:
    """관리 패널 창 제목 — 웹 UI 언어(data/ui_prefs.json)가 영어면 영어(스펙 2026-09-15 ui-i18n §5-2). 미정·읽기 실패는 한국어.

    패널과 같은 유효 언어(effective_language)를 쓴다 — 기존 설치는 저장값이 없어도 한국어다(스펙 §9).
    """
    return WINDOW_TITLE_EN if panel_language() == "en" else WINDOW_TITLE


def panel_language() -> str:
    """관리 패널의 유효 언어 — "en"이면 영어, 그 밖(미정·읽기 실패 포함)은 한국어. 네이티브 창 문구가 따른다."""
    try:
        from Core.runtime import ui_prefs
        return "en" if ui_prefs.effective_language() == "en" else "ko"
    except Exception:
        return "ko"


# ── 창 닫기(X) 확인 — 보고서 U2 ────────────────────────────────────────────
# 네이티브 대화상자라 웹 번역(i18n.js)을 거치지 않는다 — 창 제목과 같이 한·영 문구를 여기 둔다.
# 웹 [프로그램 종료] 창(main.js exitReasons — 패널 안 창의 본문 목록이라 줄 앞 "· " 없이)과 같은 문장을 쓴다.
CLOSE_TEXTS = {
    "ko": {
        "head": "창을 닫으면 프로그램이 종료됩니다.",
        "server": "· 서버가 켜져 있습니다 — 종료하면 서버도 멈추고 진행 중인 대화·음성이 끊깁니다.",
        "downloads": "· 다운로드가 진행 중입니다 — 여기서 멈추지만 받던 조각은 남아, 다음에 다시 받을 때 이어받습니다.",
        "merge": "· 합친 모델을 만드는 중입니다 — 종료하면 여기서 멈추고, 다음에 처음부터 다시 만들어야 합니다.",
        "concept": "· 컨셉을 만드는 중입니다 — 종료하면 만들던 컨셉이 사라집니다.",
        "dirty": "· 적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다.",
        "unsaved": "· 저장하지 않은 입력이 있습니다 — 종료하면 사라집니다.",
        "tail": "종료할까요?",
    },
    "en": {
        "head": "Closing this window quits the program.",
        "server": "· The server is running - quitting stops it and cuts off conversations and speech in progress.",
        "downloads": "· A download is in progress - it stops here, but its part is kept and resumes the next time you download it.",
        "merge": "· A merged model is being built - quitting stops it, and it has to be built again from the start.",
        "concept": "· A concept is being made - quitting discards it.",
        "dirty": "· You have settings changes that are not applied - they will be lost.",
        "unsaved": "· You have input that is not saved - it will be lost when you quit.",
        "tail": "Quit now?",
    },
}
# 실행 중이 아닌 전체 상태 — 오류로 멈춘 서버는 닫아도 끊길 것이 없다(Supervisor overall 값).
_SERVER_IDLE_STATES = ("stopped", "오류 발생")


def concept_generating() -> bool:
    """컨셉 만들기가 도는 중인가(Core/manager/concept_gen.is_running) — 창 닫기 확인용. 관리 앱 쪽 모듈이라 부를 때 늦게,
    감싸서 불러온다(이 진입 파일은 업데이트 복원 전에 관리 앱을 불러오지 않는다) — 못 불러오면 False."""
    try:
        from Core.manager import concept_gen
        return bool(concept_gen.is_running())
    except Exception:
        return False


def close_reasons(state) -> list[str]:
    """창을 닫기 전에 물어볼 사유 목록 — "server"(실행·기동·재시작 중)·"downloads"(진행 중)·"merge"(합친 모델 만드는 중)·
    "concept"(컨셉 만드는 중)·"dirty"(미적용 변경)·"unsaved"(저장하지 않은 입력).

    state는 관리 앱의 app.state(supervisor·downloads·lora_merge·panel_dirty·panel_unsaved). 미적용 변경과 저장하지 않은 입력은
    파이썬이 알 수 없으므로 웹 패널이 POST /api/ui/dirty로 알려 둔 값을 본다. 창의 UI 스레드에서 불리므로 읽기만 한다.
    합친 모델 만들기(캐릭터 말투(LoRA) 합치기)·컨셉 만들기는 종료하면 그 자리에서 버려진다 — 몇 분짜리 작업이 물음 없이
    사라지지 않게 함께 묻는다(점검 2026-11-17 S-14).
    """
    reasons = []
    snap = state.supervisor.snapshot()
    if snap.get("running") or snap.get("overall") not in _SERVER_IDLE_STATES:
        reasons.append("server")
    if any(getattr(job, "running", False) for job in state.downloads.jobs.values()):
        reasons.append("downloads")
    if getattr(getattr(state, "lora_merge", None), "running", False):
        reasons.append("merge")
    if concept_generating():
        reasons.append("concept")
    if state.panel_dirty.is_set():
        reasons.append("dirty")
    if state.panel_unsaved.is_set():
        reasons.append("unsaved")
    return reasons


def close_confirm_text(reasons: list[str], lang: str) -> str:
    """사유 목록 → 확인창 본문(패널 언어). 사유가 없으면 "" — 묻지 않고 닫는다."""
    if not reasons:
        return ""
    texts = CLOSE_TEXTS["en" if lang == "en" else "ko"]
    return "\n".join([texts["head"], *(texts[r] for r in reasons), texts["tail"]])


def make_close_guard(state):
    """try_native_window의 close_guard — 부를 때마다 지금 상태·언어로 확인창 본문을 만든다(물을 게 없으면 "")."""
    return lambda: close_confirm_text(close_reasons(state), panel_language())


APP_USER_MODEL_ID = "openmascotai.server.1.0"   # 작업표시줄 아이콘 분리용 고유 ID

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
# 창 아이콘 — docs/brand/generate.py가 만든 멀티사이즈(16~256) 서버 아이콘
WINDOW_ICON = os.path.join(BASE_DIR, "Ui", "web", "img", "openmascotai_server.ico")
ICO_MAGIC = b"\x00\x00\x01\x00"   # ICONDIR 헤더 (reserved=0, type=1)


def window_icon_path():
    """창/작업표시줄 아이콘으로 쓸 .ico 경로 (사용 불가하면 None).

    pywebview(winforms)는 start(icon=...) 경로를 System.Drawing.Icon에 그대로 넘긴다
    — .ico 컨테이너만 받으므로 PNG를 주면 Icon 생성자가 던지고, 그 예외가 창 생성
    자체를 무너뜨린다. 그래서 확장자만 믿지 않고 ICONDIR 헤더까지 확인한 뒤에만
    경로를 돌려준다. 아이콘은 장식이므로 어떤 실패도 기동을 막지 않는다.
    """
    try:
        with open(WINDOW_ICON, "rb") as f:
            if f.read(4) != ICO_MAGIC:
                return None
    except OSError:
        return None
    return WINDOW_ICON


def silence_proactor_connection_lost():
    """윈도우 종료 시점의 무해한 asyncio 트레이스백을 억제한다.

    Proactor 루프가 닫히는 중에 각 연결의 _call_connection_lost가
    sock.shutdown()을 호출하는데, WebView2/브라우저 쪽이 먼저 리셋한 소켓이면
    ConnectionResetError가 나며 "Exception in callback ..." 트레이스백이 매 종료마다
    찍힌다 (알려진 CPython/uvicorn 윈도우 이슈 — 실제 정리는 전부 정상 완료됨).
    해당 콜백의 그 예외만 삼키고, 다른 예외·다른 경로는 그대로 전파한다.
    """
    if os.name != "nt":
        return
    try:
        from asyncio.proactor_events import _ProactorBasePipeTransport
    except ImportError:
        return
    original = _ProactorBasePipeTransport._call_connection_lost

    def _quiet_call_connection_lost(self, exc):
        """원본 _call_connection_lost를 감싸 ConnectionResetError만 삼키는 몽키패치."""
        try:
            original(self, exc)
        except ConnectionResetError:
            pass  # 이미 상대가 리셋한 소켓 정리 실패 — 종료 소음일 뿐이다

    _ProactorBasePipeTransport._call_connection_lost = _quiet_call_connection_lost


def set_taskbar_identity():
    """윈도우 작업표시줄에서 파이썬이 아닌 독립 앱으로 묶이게 한다 (ui_main.py 이식).

    이 호출이 없으면 작업표시줄에 기본 파이썬 로고로 뜬다. 윈도우 전용이며
    다른 OS/실패는 조용히 무시한다.
    """
    if os.name != "nt":
        return
    try:
        import ctypes
        ctypes.windll.shell32.SetCurrentProcessExplicitAppUserModelID(APP_USER_MODEL_ID)
    except Exception:
        pass


def launch_log_path() -> str:
    """기동 실패 기록 파일 — <서버 폴더>/data/logs/panel-launch.log(진단 로그 server.log와 같은 폴더). 관리 앱을 불러오기 전에도
    써야 해서 경로를 여기서 직접 만든다(BASE_DIR 기준 — 테스트가 BASE_DIR을 바꾸면 따라간다)."""
    return os.path.join(BASE_DIR, "data", "logs", LAUNCH_LOG_NAME)


def note_launch_failure(message: str, exc: BaseException | None = None) -> None:
    """기동 실패를 콘솔과 기동 실패 기록 파일(launch_log_path)에 남긴다(점검 2026-11-17 S-13).

    콘솔 없이 뜨면(pythonw — Windows 로그인 시 실행) print와 트레이스백이 os.devnull로 가(ensure_std_streams) 실패가 흔적 없이
    끝났다 — 포트를 못 잡았는지, 관리 서버가 안 떴는지 알 길이 없었다. 시각·한 줄 사유·(있으면) 트레이스백을 덧붙여 쓴다.
    파일이 LAUNCH_LOG_MAX_BYTES를 넘으면 새로 시작한다(실패가 되풀이돼도 끝없이 자라지 않게). 기록 자체의 실패는 삼킨다.
    """
    print(message)
    try:
        path = launch_log_path()
        os.makedirs(os.path.dirname(path), exist_ok=True)
        fresh = not os.path.isfile(path) or os.path.getsize(path) > LAUNCH_LOG_MAX_BYTES
        with open(path, "w" if fresh else "a", encoding="utf-8") as f:
            f.write(f"[{time.strftime('%Y-%m-%d %H:%M:%S')}] {message}\n")
            if exc is not None:
                import traceback
                traceback.print_exception(type(exc), exc, exc.__traceback__, file=f)
    except Exception:
        pass


def pick_port() -> int:
    """관리 서버가 쓸 빈 포트를 3990부터 20개 범위에서 고른다.

    반환: 바인딩 가능한 첫 포트. 전부 점유면 RuntimeError(기동 불가).
    주의: 여기서 "빈 포트"로 판정한 뒤 실제 uvicorn 바인딩까지 틈이 있다(TOCTOU) —
    그래서 run()은 wait_ready()로 우리 서버가 정말 그 포트를 잡았는지 다시 본다.
    """
    for port in range(MANAGER_PORT_START, MANAGER_PORT_START + MANAGER_PORT_COUNT):
        if is_port_free(MANAGER_HOST, port):
            return port
    raise RuntimeError("관리 서버 포트를 확보할 수 없습니다 (3990~4009 모두 점유)")


def bound_ports(server: "uvicorn.Server") -> set[int]:
    """uvicorn이 실제로 바인딩한 포트 집합 (아직 없으면 빈 집합)."""
    ports = set()
    for srv in getattr(server, "servers", None) or ():
        for sock in getattr(srv, "sockets", None) or ():
            try:
                ports.add(sock.getsockname()[1])
            except OSError:
                pass
    return ports


def wait_ready(server: "uvicorn.Server", port: int, timeout: float = 15.0) -> bool:
    """관리 서버 자신이 그 포트를 잡았는지 확인한다.

    소켓 연결만으로 판정하면 pick_port와 실제 바인딩 사이의 틈에 다른 프로그램이
    같은 포트를 선점했을 때 "남의 서버"를 우리 것으로 오보한다 (TOCTOU).
    uvicorn Server 객체의 started 플래그와 바인딩된 소켓을 직접 보면 그 틈이 없다.
    """
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if server.started and port in bound_ports(server):
            return True
        time.sleep(0.05)
    return False


def verify_manager(url: str, timeout: float = 10.0) -> bool:
    """열려 있는 서버가 정말 우리 관리 서버인지 응답 형태로 한 번 더 확인한다.

    wait_ready가 uvicorn 내부 구조에 의존하므로(버전에 따라 비어 있을 수 있다)
    최종 확인은 계약(/api/state 200 + 관리 서버 필드)으로 못 박는다.
    """
    try:
        import httpx
        r = httpx.get(f"{url}/api/state", timeout=timeout)
        return r.status_code == 200 and {"status", "downloads"} <= set(r.json())
    except Exception:
        return False


def find_running_panel(timeout: float = PANEL_PROBE_TIMEOUT) -> str | None:
    """3990~4009에서 이미 떠 있는 관리 패널을 찾아 그 주소를 돌려준다(없으면 None) — 보고서 D11.

    사용 중인 포트만 관리 패널 계약(verify_manager: /api/state 200 + status·downloads)으로 확인한다 — 비어 있는 포트는
    묻지 않고, 남의 서버는 계약에서 떨어진다. 설치본은 가리지 않는다: 다른 폴더의 패널이라도 서버 포트(3545 등)를
    함께 쓰므로 둘을 동시에 띄우지 않는다.
    """
    for port in range(MANAGER_PORT_START, MANAGER_PORT_START + MANAGER_PORT_COUNT):
        if is_port_free(MANAGER_HOST, port):
            continue
        url = f"http://{MANAGER_HOST}:{port}"
        if verify_manager(url, timeout=timeout):
            return url
    return None


def focus_panel_window() -> bool:
    """이미 떠 있는 관리 패널의 네이티브 창(한·영 제목 중 하나)을 앞으로 가져온다 — Core/runtime/panel_window.focus_window.

    D11 검사는 업데이트 복원 전에 돌므로 그 모듈을 늦게, 감싸서 불러온다 — 못 불러오면 False(기본 브라우저로 연다).
    """
    try:
        from Core.runtime import panel_window
    except Exception:
        return False
    return panel_window.focus_window((WINDOW_TITLE, WINDOW_TITLE_EN))


def open_existing_panel(url: str) -> None:
    """이미 떠 있는 패널을 보여 준다 — 네이티브 창이 있으면 앞으로, 없으면(브라우저 폴백 중인 패널 등) 기본 브라우저로 연다."""
    if focus_panel_window():
        print(f"관리 패널이 이미 실행 중입니다 — 열려 있는 창을 앞으로 가져왔습니다 ({url})")
        return
    print(f"관리 패널이 이미 실행 중입니다 — 기본 브라우저로 엽니다: {url}")
    webbrowser.open(url)


def webview2_available() -> bool:
    """pywebview가 WebView2로 창을 그릴지 — Core/runtime/webview2.webview2_available(조사 A8 #15). 아니면 기본 브라우저로 연다.

    판정 모듈을 못 불러오면 True — 예전처럼 창을 시도하고, 창 생성 실패 시의 브라우저 폴백(try_native_window)이 받친다.
    """
    try:
        from Core.runtime import webview2
    except Exception:
        return True
    return webview2.webview2_available()


# ── 끊긴 업데이트 복원 — 관리 앱 import 전에 (보고서 D10) ─────────────────────────
def update_applier_running(root: str) -> bool:
    """<root>/_update/apply.lock의 pid가 살아 있으면 True — 적용기가 아직 파일을 쓰는 중이라 복원하지 않는다.

    UpdateService.applier_running과 같은 규칙(파일 없음·손상·죽은 pid는 False, 잠금 파일보다 늦게 시작한 프로세스는 재부팅 뒤
    pid를 물려받은 남이라 False — process_utils.pid_started_after). 관리 앱 쪽 모듈 없이 psutil로만 본다 — 판정 자체가
    실패하면 적용기를 방해하지 않도록 살아 있는 것으로 본다. 헬퍼는 함수 안에서 불러온다 — 이 진입 파일이 먼저 덮이고 끊긴
    설치본의 옛 process_utils에는 없을 수 있다(그때는 예전처럼 생존만 본다).
    """
    lock = os.path.join(root, UPDATE_DIR_NAME, APPLY_LOCK_NAME)
    try:
        with open(lock, encoding="utf-8") as f:
            pid = int(f.read().strip())
        since = os.path.getmtime(lock)
    except (OSError, ValueError):
        return False
    if pid <= 0 or pid == os.getpid():
        return False
    try:
        import psutil
        if not psutil.pid_exists(pid):
            return False
    except Exception:
        return True
    try:
        from Core.runtime.process_utils import pid_started_after
    except Exception:
        return True
    return not pid_started_after(pid, since)


def _module_from_file(name: str, path: str):
    """파일 하나를 name 모듈로 불러온다 — 실행 전에 sys.modules에 올린다(dataclass가 자기 모듈을 sys.modules에서 찾는다)."""
    spec = importlib.util.spec_from_file_location(name, path)
    if spec is None or spec.loader is None:
        raise ImportError(f"모듈을 불러올 수 없습니다: {path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    try:
        spec.loader.exec_module(module)
    except BaseException:
        sys.modules.pop(name, None)
        raise
    return module


def _load_stage_journal(update_dir: str):
    """_update/stage의 새 버전 journal(과 그것이 쓰는 manifest)을 사설 패키지 이름으로 불러온다(둘 다 표준 라이브러리만).

    stage journal.py의 "from Core.manager.update import manifest as mf"가 설치본이 아니라 stage manifest를 받도록 그 동안만
    sys.modules와 패키지 속성을 바꿔 끼우고 되돌린다. sys.path에 stage를 넣지 않는다 — 넣으면 뒤이은 Core.manager.app
    import까지 stage(새 버전)에서 풀린다.
    """
    base = os.path.join(update_dir, "stage", "Core", "manager", "update")
    package = types.ModuleType(_STAGE_PACKAGE)
    package.__path__ = [base]
    sys.modules[_STAGE_PACKAGE] = package
    manifest = _module_from_file(f"{_STAGE_PACKAGE}.manifest", os.path.join(base, "manifest.py"))
    name = "Core.manager.update.manifest"
    parent = sys.modules.get("Core.manager.update")
    saved_module = sys.modules.get(name, _MISSING)
    saved_attr = getattr(parent, "manifest", _MISSING) if parent is not None else _MISSING
    sys.modules[name] = manifest
    if parent is not None:
        parent.manifest = manifest
    try:
        return _module_from_file(f"{_STAGE_PACKAGE}.journal", os.path.join(base, "journal.py"))
    finally:
        if saved_module is _MISSING:
            sys.modules.pop(name, None)
        else:
            sys.modules[name] = saved_module
        if parent is not None:
            if saved_attr is _MISSING:
                parent.__dict__.pop("manifest", None)
            else:
                parent.manifest = saved_attr


def load_update_journal(update_dir: str):
    """업데이트 저널 모듈(진입점용 recover(root)) — 설치본 Core.manager.update.journal을 먼저 쓴다.

    없거나 import가 실패하면(신·구 파일이 섞여 manifest와 맞지 않는 등) _update/stage의 새 버전 journal로 대신한다.
    stage에도 없으면 처음 오류를 그대로 올린다.
    """
    try:
        from Core.manager.update import journal
        return journal
    except Exception:
        if not os.path.isfile(os.path.join(update_dir, "stage", "Core", "manager", "update", "journal.py")):
            raise
    return _load_stage_journal(update_dir)


def recover_interrupted_update(root: str) -> tuple[str, str]:
    """결과 표식 없이 끊긴 업데이트 적용을 관리 앱을 불러오기 전에 백업에서 되돌린다(보고서 D10) — (결과, 사람 말 한 줄).

    결과: "none"(할 일 없음 — 끊긴 적용이었어도 아직 바뀐 파일이 없었으면 여기에 든다)·"busy"(적용기가 아직 실행 중 — 건드리지
    않음)·"restored"(파일을 되돌렸다 — 호출자가 재기동한다)·"failed". 예외를 내지 않는다.
    되돌리면 journal이 결과 표식(restored)을 남기고, 관리 앱의 cleanup_leftovers가 그 표식을 보고 패널 로그창에 같은 안내를
    남긴 뒤 _update를 정리한다. 실패하면 표식이 없으므로 _update(백업)는 지워지지 않고 cleanup_leftovers가 다시 시도한다.
    """
    update_dir = os.path.join(root, UPDATE_DIR_NAME)
    if not os.path.isdir(update_dir):
        return "none", ""
    if update_applier_running(root):
        return "busy", "업데이트 적용 중입니다 — 끝난 뒤 다시 실행하세요(보통은 적용이 끝나면 관리 패널이 저절로 다시 열립니다)"
    try:
        rec = load_update_journal(update_dir).recover(root)
    except Exception as e:
        return "failed", (f"끊긴 업데이트 적용을 되돌리지 못했습니다({type(e).__name__}: {e}) — "
                          f"_update(백업)는 그대로 두고 기동을 계속합니다")
    if rec is None:
        return "none", ""
    if rec.failed:
        return "failed", (f"지난 업데이트 적용이 중간에 끊겨 이전 버전으로 되돌리려 했지만 {len(rec.failed)}개 파일을 되돌리지 "
                          f"못했습니다 — 백업(_update/backup)은 남겨 두고 다시 시도합니다: {'; '.join(rec.failed[:3])}")
    if rec.restored + rec.removed == 0:
        return "none", ""          # 첫 파일을 쓰기 전에 끊겼다 — 바뀐 것이 없다(표식만 남았고 cleanup_leftovers가 알린다)
    note = (f"지난 업데이트 적용이 중간에 끊겨(적용기 창 닫힘·전원 꺼짐 등) 관리 패널을 띄우기 전에 이전 버전 파일로 "
            f"되돌렸습니다({rec.restored}개 복원·{rec.removed}개 정리) — 업데이트를 다시 시도하세요")
    if getattr(rec, "stage", "") == "pip":
        note += " (의존성(pip) 설치 도중이었으니, 서버가 안 뜨면 python -m pip install -r requirements.txt를 다시 실행하세요)"
    return "restored", note


def _reexec_command() -> list:
    """지금 진입 파일을 다시 띄우는 명령줄 — runtime_control.reexec_command(-m 실행 형태 복원)가 있으면 쓰고, 없으면
    [python] + argv. 복원 뒤라 그 모듈은 되돌려진 옛 파일이다 — 없거나 깨져도 기본 형태로 띄운다."""
    spec = getattr(sys.modules.get("__main__"), "__spec__", None)
    try:
        from Core.runtime.runtime_control import reexec_command
        return list(reexec_command(sys.executable, sys.argv, getattr(spec, "name", None)))
    except Exception:
        return [sys.executable, *sys.argv]


def _launch_again(cmd: list, env: dict, windows: bool | None = None) -> None:
    """cmd로 이 프로그램을 다시 띄우고 이 프로세스를 끝낸다 — 돌아오지 않는다.

    Windows의 os.execv는 인자를 따옴표 없이 이어 붙여 공백이 든 경로(사용자 폴더 등)가 갈라진다(2026-10-01 실측) —
    Windows는 subprocess로 새 프로세스를 띄우고(같은 콘솔) 이 프로세스를 끝낸다. 다른 OS는 os.execve로 그 자리에서 바꾼다.
    windows는 테스트 대역용(기본은 지금 OS).
    """
    sys.stdout.flush()
    if (os.name == "nt") if windows is None else windows:
        subprocess.Popen(cmd, env=env)
        sys.exit(0)
    os.execve(cmd[0], cmd, env)


def restart_after_recovery() -> None:
    """복원으로 되돌려진 진입 파일로 관리 패널을 다시 띄운다 — 돌아오지 않는다.

    복원 전에 이미 읽은 새 진입 코드·process_utils가 옛 트리 위에서 계속 돌면, 나중에 부르는 새 모듈(webview2·panel_window 등
    복원이 지운 파일)을 못 불러오거나 옛 모듈과 어긋날 수 있다. 다시 뜬 프로세스는 결과 표식(restored)이 있어 recover가
    아무것도 하지 않으므로 되풀이되지 않는다(RESTART_ENV로 한 번 더 막는다).
    """
    print("[업데이트] 되돌린 버전으로 관리 패널을 다시 시작합니다")
    _launch_again(_reexec_command(), {**os.environ, RESTART_ENV: "1"})


def load_create_app():
    """관리 앱 팩토리(Core.manager.app.create_app)를 불러온다 — 끊긴 업데이트 복원(recover_interrupted_update) 뒤에만 부른다."""
    from Core.manager.app import create_app
    return create_app


def try_native_window(url: str, shutdown_event, icon=None, webview_module=None, close_guard=None) -> bool:
    """pywebview 네이티브 창을 시도한다. True = 창을 띄워 정상 종료까지 마쳤다.

    False = 창을 띄울 수 없었다 — 호출 쪽에서 기본 브라우저로 폴백한다.
    주의: GTK/QT 백엔드 부재는 import/create_window가 아니라 webview.start()
    시점에 WebViewException으로 드러난다 (리눅스 실사례) — 그래서 start()까지
    감싼다. finish() 같은 정리 로직은 이 함수 밖에 있으므로, 정리 중 예외가
    "pywebview 사용 불가"로 오진될 일은 없다.
    close_guard: 창 X를 눌렀을 때 부르는 함수 — 물어볼 본문(없으면 "")을 돌려준다(make_close_guard).
    """
    try:
        webview = webview_module
        if webview is None:
            import webview  # pywebview
        # ALLOW_DOWNLOADS 기본값은 False — 켜지 않으면 관리 UI의 DB 백업(내보내기)
        # 다운로드가 저장 대화상자 없이 조용히 무시된다 (실사례). 창 생성 전에 설정.
        webview.settings["ALLOW_DOWNLOADS"] = True
        window = webview.create_window(window_title(), url, width=1280, height=860)
    except Exception as e:
        print(f"pywebview 사용 불가({type(e).__name__}: {e}) — 기본 브라우저로 엽니다: {url}")
        return False

    # 종료 버튼(POST /api/shutdown) → shutdown_event → 창 닫기
    def watch_shutdown():
        """데몬 스레드: shutdown_event가 서면 창을 닫아 webview.start()의 블로킹을 푼다."""
        shutdown_event.wait()
        try:
            window.destroy()
        except Exception:
            pass
    threading.Thread(target=watch_shutdown, daemon=True).start()

    # 창 X 확인(보고서 U2) — 서버 실행 중·다운로드 중·미적용 변경·저장하지 않은 입력이 있으면 묻는다. create_window(confirm_close=True)는
    # 쓰지 않는다: 같은 on_closing이 프로그램적 destroy()(종료 버튼·업데이트 적용)에도 확인창을 띄워, 거기서 취소하면
    # 서버는 내려갔는데 창만 남는다. closing 이벤트 핸들러는 UI 스레드에서 동기로 불리고 False를 돌려주면 닫기가 취소된다.
    if close_guard is not None:
        def on_closing():
            """closing 핸들러 — 종료 중이면 통과, 물을 게 있으면 확인창(취소 → False). 판정이 터지면 닫기를 막지 않는다."""
            if shutdown_event.is_set():
                return True        # 종료 버튼·업데이트 적용이 창을 닫는 중 — 묻지 않는다
            try:
                message = close_guard()
            except Exception as e:
                print(f"창 닫기 확인 판정 실패({type(e).__name__}: {e}) — 확인 없이 닫습니다")
                return True
            if not message:
                return True
            answer = window.create_confirmation_dialog(window_title(), message)
            return answer is not False   # None(창을 못 찾음 등)은 닫기를 막지 않는다
        window.events.closing += on_closing

    # 아이콘은 create_window가 아니라 start(icon=...)로 넘어간다 — pywebview가
    # 창(WinForms Form)을 만드는 시점에 _state['icon']을 읽어 Form.Icon으로 세운다.
    start_kwargs = {"icon": icon} if icon else {}
    try:
        webview.start(**start_kwargs)   # 창이 닫힐 때까지 블로킹 (GUI는 메인 스레드 필수)
        return True
    except Exception as e:
        print(f"pywebview 창 기동 실패({type(e).__name__}: {e}) — 기본 브라우저로 엽니다: {url}")
        return False


def run():
    """관리 패널 기동의 메인 흐름(파일 헤더의 1~7단계). 메인 스레드에서 부르며 창이 닫힐 때까지 돌아오지 않는다.

    관리 서버 기동 확인에 실패하면 sys.exit(1). 정상 경로·예외 경로 모두 finish()로
    자식 프로세스 정리를 한 번은 시도한다(atexit 안전망 + finished 멱등 가드).
    """
    silence_proactor_connection_lost()
    set_taskbar_identity()
    # 이미 떠 있는 패널이 있으면 그 패널을 보여 주고 끝낸다(보고서 D11) — create_app보다 먼저 본다: create_app은 DB 이관과
    # 직전 업데이트 잔여물(_update/) 정리를 하므로, 두 번째 패널이 첫 패널의 진행 중인 업데이트를 건드리면 안 된다.
    existing = find_running_panel()
    if existing:
        open_existing_panel(existing)
        return
    # 업데이트 적용이 중간에 끊겨 신·구 파일이 섞였으면 관리 앱 import부터 실패해 cleanup_leftovers의 복원이 돌 기회가
    # 없다 — 관리 앱을 불러오기 전에 먼저 되돌린다(보고서 D10). 적용기가 아직 돌면 건드리지 않고, 실패해도 기동은 계속한다.
    # 결과는 콘솔에 바로 남긴다 — 관리 패널 로그창 안내는 create_app의 cleanup_leftovers가 결과 표식(restored)이나 남은
    # 백업을 보고 남긴다(누가 되돌렸든 같은 안내 한 번).
    restarted = os.environ.pop(RESTART_ENV, None) == "1"   # 복원 뒤 다시 띄운 프로세스인가(자식 env로는 넘기지 않는다)
    status, note = recover_interrupted_update(BASE_DIR)
    if note:
        print(f"[업데이트] {note}")
    if status == "busy":
        # 적용 중에 띄우면 파일이 섞인 채 뜬다. 끝날 때까지 기다리지 않고 끝내는 이유: 적용기는 끝나면(성공·되돌림 모두)
        # 패널을 스스로 다시 띄우므로, 기다렸다 뜨면 그 재기동과 겹친다.
        return
    if status == "restored" and not restarted:
        restart_after_recovery()
        return                       # 실제로는 돌아오지 않는다(테스트 대역용)
    create_app = load_create_app()
    port = pick_port()
    app = create_app()
    import uvicorn                   # 쓰기 직전에 — pip 단계에서 끊겨 깨졌어도 위 복원·안내까지는 간다
    config = uvicorn.Config(app, host=MANAGER_HOST, port=port, log_level="warning")
    server = uvicorn.Server(config)
    threading.Thread(target=server.run, daemon=True, name="manager-uvicorn").start()

    url = f"http://{MANAGER_HOST}:{port}"
    if not wait_ready(server, port) or not verify_manager(url):
        # 콘솔이 없으면(로그인 시 실행) print가 버려진다 — 기동 실패 기록 파일에도 남긴다(점검 2026-11-17 S-13)
        note_launch_failure(f"관리 서버 기동 실패 — 관리 패널의 서버({url})가 시간 안에 뜨지 않았습니다. "
                            f"다른 프로그램이 그 포트를 쓰는지, 백신이 막는지 확인하세요")
        server.should_exit = True
        sys.exit(1)

    shutdown_event = app.state.shutdown_event
    finished = threading.Event()      # finish() 멱등 가드 (창 종료 + atexit 이중 호출)

    def finish():
        """창이 닫히거나 종료 버튼이 눌리면 자식 프로세스까지 정리하고 내린다."""
        if finished.is_set():
            return
        finished.set()
        try:
            import httpx
            httpx.post(f"{url}/api/shutdown", timeout=10)
        except Exception:
            pass
        server.should_exit = True

    # 안전망 (ui_main.py 줄 218 이식): webview.start() 중의 예외나 다른 경로의
    # 종료로 아래 finally를 못 타더라도, 인터프리터가 정상적으로 내려가는 한
    # 자식 프로세스(llama-server/TTS) 정리를 한 번은 시도한다. 위 멱등 가드 덕분에
    # 정상 종료 경로와 겹쳐도 요청이 두 번 나가지 않는다.
    atexit.register(finish)

    # 네이티브 창 실패(모듈 부재·리눅스 GUI 백엔드 부재 등)는 기본 브라우저로 폴백.
    # WebView2 런타임이 없으면 창을 만들지 않는다 — pywebview가 IE(mshtml)로 떨어져 ES 모듈 웹 UI가 빈 패널이 된다.
    # 정리(finish)는 여기서만 수행한다 — atexit 안전망이 나머지 경로를 받친다.
    if webview2_available():
        native = try_native_window(url, shutdown_event, icon=window_icon_path(),
                                   close_guard=make_close_guard(app.state))
    else:
        native = False
        print(f"WebView2 런타임이 없어 관리 패널을 기본 브라우저로 엽니다: {url}")
        logger.warning("WebView2 런타임이 없어 관리 패널을 기본 브라우저로 열었습니다 — 전용 창을 쓰려면 "
                       "Microsoft Edge WebView2 런타임을 설치한 뒤 다시 실행하세요")
    if native:
        finish()   # 창을 정상적으로 닫았다 — 자식 프로세스 정리
    else:
        webbrowser.open(url)
        try:
            # 브라우저 폴백: 종료 버튼(/api/shutdown)으로만 종료한다 (스펙 결정)
            shutdown_event.wait()
        finally:
            finish()


def use_server_folder() -> None:
    """작업 폴더를 서버 폴더(이 파일의 폴더)로 옮긴다 — Windows 로그인 시 실행(HKCU Run, 보고서 F11)으로 뜨면 작업 폴더가
    System32라, os.getcwd()로 Lib/를 찾는 모듈(컨셉 생성의 임시 llama-server 등)이 엉뚱한 곳을 본다. 직접 실행해도 무해하다.
    옮기기 전에 실행한 스크립트 경로(sys.argv[0])를 절대 경로로 굳힌다 — 복원 뒤 다시 띄울 때(_reexec_command) 상대 경로가
    옮긴 작업 폴더 기준으로 틀어지지 않게."""
    if sys.argv and sys.argv[0] and os.path.exists(sys.argv[0]):
        sys.argv[0] = os.path.abspath(sys.argv[0])
    os.chdir(BASE_DIR)


def main() -> None:
    """진입점 — use_server_folder()로 작업 폴더를 서버 폴더로 옮긴 뒤 run()을 돌린다. 거기서 새어 나온 예외(포트를 하나도 못 잡음·
    관리 앱을 못 불러옴 등)는 기동 실패 기록 파일에 남긴 뒤 그대로 올린다 — 콘솔 없이 뜨면(로그인 시 실행) 트레이스백이 os.devnull로 가
    흔적 없이 끝났다(점검 2026-11-17 S-13). 콘솔이 있으면 예전처럼 트레이스백이 그대로 보인다."""
    use_server_folder()
    try:
        run()
    except Exception as e:
        note_launch_failure(f"관리 패널이 오류로 끝났습니다 — {type(e).__name__}: {e}", e)
        raise


if __name__ == "__main__":
    main()
