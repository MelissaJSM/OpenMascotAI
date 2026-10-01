# openmascotai.py
# ──────────────────────────────────────────────────────────────────────────────
# OpenMascotAI 관리 UI 진입점 (ui_main.py 대체).
# 관리용 FastAPI 서버를 스레드로 띄우고, pywebview 창(실패 시 기본 브라우저)으로 연다.
#
# 실행 흐름(`python openmascotai.py` → run()):
#   0. import 전에 Lib/ffmpeg를 PATH 앞에 끼운다(윈도우, 아래 최상단 블록).
#   1. silence_proactor_connection_lost() — 종료 시 무해한 asyncio 트레이스백 억제.
#   2. set_taskbar_identity() — 작업표시줄에서 파이썬이 아닌 독립 앱으로 표시.
#   3. pick_port() — 3990~4009 중 빈 포트 하나를 관리 서버용으로 고른다.
#   4. Core.manager.app.create_app()으로 관리 FastAPI 앱을 만들고 uvicorn을 데몬 스레드로 띄운다.
#      (메인 서버·llama-server·TTS 등 자식 프로세스 기동은 관리 서버 안의 supervisor가 맡는다.)
#   5. wait_ready()(uvicorn 바인딩 확인) + verify_manager()(/api/state 계약 확인) — 실패면 exit(1).
#   6. try_native_window() — pywebview 창을 띄우고 닫힐 때까지 블로킹(메인 스레드).
#      창 X는 서버 실행 중·다운로드 중·미적용 변경이면 먼저 묻는다(make_close_guard, closing 이벤트).
#      창을 못 띄우면 webbrowser.open()으로 폴백하고 종료 버튼(/api/shutdown)을 기다린다.
#   7. finish() — POST /api/shutdown으로 자식 프로세스까지 정리하고 uvicorn을 내린다.
#      (atexit에도 등록해 예외 경로에서도 한 번은 시도; finished 이벤트로 멱등)
# EN: Entry point of the OpenMascotAI control panel. Starts the manager FastAPI app (Core/manager/app.py)
#     on a daemon uvicorn thread, verifies it is really ours, then opens a pywebview window (fallback:
#     default browser) and shuts child processes down via /api/shutdown when the window closes.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys

# [중요] FFmpeg DLL 경로 강제 인식 — 다른 import보다 먼저 (ui_main.py 줄 4~16 이식)
if os.name == "nt":
    base_dir = os.path.dirname(os.path.abspath(__file__))
    ffmpeg_bin_path = os.path.join(base_dir, "Lib", "ffmpeg")
    if os.path.exists(ffmpeg_bin_path):
        os.environ["PATH"] = ffmpeg_bin_path + os.pathsep + os.environ.get("PATH", "")
    else:
        print(f"[경고] 윈도우 환경: FFmpeg 내장 폴더를 찾을 수 없습니다: {ffmpeg_bin_path}")

import atexit
import threading
import time
import webbrowser

import uvicorn

from Core.manager.app import create_app
from Core.runtime.process_utils import is_port_free

MANAGER_HOST = "127.0.0.1"
MANAGER_PORT_START = 3990   # 메인(3545)/오디오(3546)/LLM(3982)/TTS(4595)와 겹치지 않는 대역
WINDOW_TITLE = "OpenMascotAI — 관리 패널"
WINDOW_TITLE_EN = "OpenMascotAI — Control Panel"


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
# 웹 [프로그램 종료] 확인창(main.js exitConfirmText)과 같은 문장을 쓴다.
CLOSE_TEXTS = {
    "ko": {
        "head": "창을 닫으면 프로그램이 종료됩니다.",
        "server": "· 메인 서버가 실행 중입니다 — 진행 중인 대화·음성이 끊깁니다.",
        "downloads": "· 다운로드가 진행 중입니다 — 받던 파일은 지워질 수 있습니다.",
        "dirty": "· 적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다.",
        "tail": "종료할까요?",
    },
    "en": {
        "head": "Closing this window quits the program.",
        "server": "· The main server is running - conversations and speech in progress will stop.",
        "downloads": "· A download is in progress - partly downloaded files may be deleted.",
        "dirty": "· You have settings changes that are not applied - they will be lost.",
        "tail": "Quit now?",
    },
}
# 실행 중이 아닌 전체 상태 — 오류로 멈춘 서버는 닫아도 끊길 것이 없다(Supervisor overall 값).
_SERVER_IDLE_STATES = ("stopped", "오류 발생")


def close_reasons(state) -> list[str]:
    """창을 닫기 전에 물어볼 사유 목록 — "server"(실행·기동·재시작 중)·"downloads"(진행 중)·"dirty"(미적용 변경).

    state는 관리 앱의 app.state(supervisor·downloads·panel_dirty). 미적용 변경은 파이썬이 알 수 없으므로 웹 패널이
    POST /api/ui/dirty로 알려 둔 값을 본다. 창의 UI 스레드에서 불리므로 읽기만 한다.
    """
    reasons = []
    snap = state.supervisor.snapshot()
    if snap.get("running") or snap.get("overall") not in _SERVER_IDLE_STATES:
        reasons.append("server")
    if any(getattr(job, "running", False) for job in state.downloads.jobs.values()):
        reasons.append("downloads")
    if state.panel_dirty.is_set():
        reasons.append("dirty")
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


def pick_port() -> int:
    """관리 서버가 쓸 빈 포트를 3990부터 20개 범위에서 고른다.

    반환: 바인딩 가능한 첫 포트. 전부 점유면 RuntimeError(기동 불가).
    주의: 여기서 "빈 포트"로 판정한 뒤 실제 uvicorn 바인딩까지 틈이 있다(TOCTOU) —
    그래서 run()은 wait_ready()로 우리 서버가 정말 그 포트를 잡았는지 다시 본다.
    """
    for port in range(MANAGER_PORT_START, MANAGER_PORT_START + 20):
        if is_port_free(MANAGER_HOST, port):
            return port
    raise RuntimeError("관리 서버 포트를 확보할 수 없습니다 (3990~4009 모두 점유)")


def bound_ports(server: uvicorn.Server) -> set[int]:
    """uvicorn이 실제로 바인딩한 포트 집합 (아직 없으면 빈 집합)."""
    ports = set()
    for srv in getattr(server, "servers", None) or ():
        for sock in getattr(srv, "sockets", None) or ():
            try:
                ports.add(sock.getsockname()[1])
            except OSError:
                pass
    return ports


def wait_ready(server: uvicorn.Server, port: int, timeout: float = 15.0) -> bool:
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

    # 창 X 확인(보고서 U2) — 서버 실행 중·다운로드 중·미적용 변경이 있으면 묻는다. create_window(confirm_close=True)는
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
    port = pick_port()
    app = create_app()
    config = uvicorn.Config(app, host=MANAGER_HOST, port=port, log_level="warning")
    server = uvicorn.Server(config)
    threading.Thread(target=server.run, daemon=True, name="manager-uvicorn").start()

    url = f"http://{MANAGER_HOST}:{port}"
    if not wait_ready(server, port) or not verify_manager(url):
        print("관리 서버 기동 실패 — 로그를 확인하세요")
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
    # 정리(finish)는 여기서만 수행한다 — atexit 안전망이 나머지 경로를 받친다.
    if try_native_window(url, shutdown_event, icon=window_icon_path(), close_guard=make_close_guard(app.state)):
        finish()   # 창을 정상적으로 닫았다 — 자식 프로세스 정리
    else:
        webbrowser.open(url)
        try:
            # 브라우저 폴백: 종료 버튼(/api/shutdown)으로만 종료한다 (스펙 결정)
            shutdown_event.wait()
        finally:
            finish()


if __name__ == "__main__":
    run()
