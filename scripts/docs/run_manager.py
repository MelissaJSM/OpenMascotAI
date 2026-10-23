# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/run_manager.py
# 문서 촬영용 관리 서버 기동 — pywebview 창 없이 HTTP만 띄운다. 이 파일이 든 폴더(스크래치 복사본)의 OpenMascotAI_Server/data를 쓴다.
# 기동 점검(필수 파일 기록·서버 자동 시작·업데이트 확인)과 하루 한 번 자동 백업·임시 파일 정리는 돌리지 않는다(run_startup_checks=False)
# — 촬영은 화면만 본다: 서버를 켜지 않고(자동 시작을 켠 데이터여도), 네트워크에 묻지 않고, data/에 백업을 더하지 않는다.
# --problem 이름: '문제가 생겼습니다' 카드 장면용(shoot_server.py SCENES) — 서버를 켜지 않고, 그 이름의 기록 줄(seed_shots.PROBLEMS)을
# 서버의 진단 규칙(Core/runtime/failure_diagnosis.diagnose)에 넘겨 만든 진단 하나를 기동 실패처럼 상태에 싣는다(감독자가 실패 때 하는
# 세 걸음 — 진단 보고·부품 오류 표시·전체 상태 '오류 발생'). 실제로 켜서 실패시키지 않는 까닭: [시작]의 포트 정리는 서버 포트를 쥔 우리
# 프로그램을 이전 실행의 잔여물로 보고 끈다(Core/runtime/process_utils.is_our_process — 명령줄의 Core.server.app으로 안다). 이 PC에서
# 실제 서버가 돌고 있으면 그것을 끈다 — 그래서 촬영하는 관리 패널에서는 [시작]을 누르지 않는다.
# conda ProjectLucia 환경에서 복사본의 이 파일로 실행할 것:
#   python <복사본>/scripts/docs/run_manager.py [--port 3973] [--problem out_of_memory]
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import os
import sys
import threading
import time

# FFmpeg DLL 경로 — openmascotai.py와 같은 이유로 다른 import보다 먼저.
_REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
_SERVER_DIR = os.path.join(_REPO_ROOT, "OpenMascotAI_Server")
if os.name == "nt":
    _ffmpeg = os.path.join(_SERVER_DIR, "Lib", "ffmpeg")
    if os.path.exists(_ffmpeg):
        os.environ["PATH"] = _ffmpeg + os.pathsep + os.environ.get("PATH", "")

os.chdir(_SERVER_DIR)
sys.path.insert(0, _SERVER_DIR)

import uvicorn  # noqa: E402

from Core.manager.app import create_app  # noqa: E402
from seed_shots import PROBLEMS  # noqa: E402  — 같은 폴더(scripts/docs)의 촬영 상태 표

DOCS_PORT = 3973   # 문서 촬영 포트 — 실제 관리 패널(3990~4009)·서버 포트와 겹치지 않는다(shoot_server.DEFAULT_BASE_URL과 같다)


def inject_problem(app, name: str) -> None:
    """이벤트 루프가 뜨면 PROBLEMS[name]의 진단 하나를 기동 실패처럼 싣는다 — 감독자의 실패 처리(supervisor_launch._fail_llm_binary)와
    같은 세 걸음. 프로세스는 띄우지 않는다. 진단은 메모리에만 있다(관리 서버를 다시 띄우면 사라진다)."""
    from Core.runtime.failure_diagnosis import diagnose
    from Core.runtime.ui_text import ui_str

    server, code, lines = PROBLEMS[name]
    bus, sup = app.state.bus, app.state.supervisor

    def fire() -> None:
        sup._report_diagnosis(diagnose(server, code, list(lines)))
        sup._mark_error_hint()
        sup._set_overall(ui_str("오류 발생"))

    def wait_for_loop() -> None:
        for _ in range(600):               # 60초 — 루프는 uvicorn이 lifespan을 돌릴 때 묶인다(bus.bind_loop)
            loop = bus.loop
            if loop is not None:
                loop.call_soon_threadsafe(fire)
                return
            time.sleep(0.1)
        print("[문제 카드] 관리 서버의 이벤트 루프가 뜨지 않아 진단을 싣지 못했다", file=sys.stderr)

    threading.Thread(target=wait_for_loop, daemon=True, name="docs-problem").start()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=DOCS_PORT)
    parser.add_argument("--problem", choices=sorted(PROBLEMS),
                        help="'문제가 생겼습니다' 카드에 실을 진단(서버는 켜지 않는다)")
    args = parser.parse_args()
    app = create_app(run_startup_checks=False)
    if args.problem:
        inject_problem(app, args.problem)
    uvicorn.run(app, host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
