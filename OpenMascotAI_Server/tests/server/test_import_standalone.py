# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_import_standalone.py
# Core.server.handlers.chat이 Core.jarvis.turn을 거치지 않고도 단독으로 import돼야 한다 —
# chat.py 분할(chat_support·jarvis/turn) 순환 import 회귀 가드(2026-09-17 Task 8).
# ──────────────────────────────────────────────────────────────────────────────
import subprocess
import sys
from pathlib import Path

SRV = Path(__file__).resolve().parents[2]


def _import_ok(module: str) -> bool:
    r = subprocess.run([sys.executable, "-c", f"import {module}"], cwd=SRV, capture_output=True, text=True)
    return r.returncode == 0, r.stderr


def test_chat_handler_imports_standalone():
    """Core.server.handlers.chat은 단독으로 import돼도 순환 없이 끝나야 한다."""
    ok, err = _import_ok("Core.server.handlers.chat")
    assert ok, err
