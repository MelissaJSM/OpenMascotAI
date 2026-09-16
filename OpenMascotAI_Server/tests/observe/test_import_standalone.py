# ──────────────────────────────────────────────────────────────────────────────
# tests/observe/test_import_standalone.py
# Core.observe.handler/notification이 Core.server.handlers를 거치지 않고도 단독으로
# import돼야 한다 — 재수출 순환 import 회귀 가드(2026-09-17 리뷰 후속).
# ──────────────────────────────────────────────────────────────────────────────
import subprocess
import sys
from pathlib import Path

SRV = Path(__file__).resolve().parents[2]


def _import_ok(module: str) -> bool:
    r = subprocess.run([sys.executable, "-c", f"import {module}"], cwd=SRV, capture_output=True, text=True)
    return r.returncode == 0, r.stderr


def test_observe_handler_imports_standalone():
    """observe 패키지는 server.handlers를 먼저 import하지 않아도 단독으로 import돼야 한다(순환 import 회귀 가드)."""
    ok, err = _import_ok("Core.observe.handler")
    assert ok, err


def test_notification_imports_standalone():
    ok, err = _import_ok("Core.observe.notification")
    assert ok, err
