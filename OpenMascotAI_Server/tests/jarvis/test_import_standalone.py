# ──────────────────────────────────────────────────────────────────────────────
# tests/jarvis/test_import_standalone.py
# Core.jarvis.turn이 Core.server.handlers를 거치지 않고도 단독으로 import돼야 한다 —
# chat.py 분할(chat_support·jarvis/turn) 순환 import 회귀 가드(2026-09-17 Task 8).
# ──────────────────────────────────────────────────────────────────────────────
import subprocess
import sys
from pathlib import Path

SRV = Path(__file__).resolve().parents[2]


def _import_ok(module: str) -> bool:
    r = subprocess.run([sys.executable, "-c", f"import {module}"], cwd=SRV, capture_output=True, text=True)
    return r.returncode == 0, r.stderr


def test_jarvis_turn_imports_standalone():
    """Core.jarvis.turn은 Core.server.handlers.chat을 먼저 import하지 않아도 단독으로 import돼야 한다."""
    ok, err = _import_ok("Core.jarvis.turn")
    assert ok, err


def test_jarvis_turn_does_not_pull_in_chat():
    """Core.jarvis.turn을 import해도 Core.server.handlers.chat이 딸려 들어오면 안 된다 —
    handlers/__init__.py가 handle_chat을 재수출하면 turn → handlers(__init__) → chat →
    turn으로 순환이 생긴다(2026-09-17 코드 리뷰 후속). sys.modules를 직접 검사해
    부분초기화된 모듈이 남아있지 않은지까지 확인한다."""
    code = ("import sys, Core.jarvis.turn\n"
           "m = sys.modules.get('Core.server.handlers.chat')\n"
           "print('chat loaded via cycle' if m else 'no chat import')")
    r = subprocess.run([sys.executable, "-c", code], cwd=SRV, capture_output=True, text=True)
    assert r.returncode == 0, r.stderr
    assert r.stdout.strip() == "no chat import", r.stdout
