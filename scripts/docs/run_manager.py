# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/run_manager.py
# 문서 촬영용 관리 서버 기동 — pywebview 창 없이 HTTP만 띄운다.
# conda ProjectLucia 환경에서 실행할 것:
#   python scripts/docs/run_manager.py --port 3990
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import os
import sys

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


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=3990)
    args = parser.parse_args()
    uvicorn.run(create_app(), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
