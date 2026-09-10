# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/conftest.py
# 관리 서버 테스트 공용 픽스처.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

from Core.runtime import secrets


@pytest.fixture(autouse=True)
def _isolate_secrets(tmp_path, monkeypatch):
    """모든 관리 서버 테스트의 secrets.json을 tmp로 강제 — 실 data/secrets.json 오염·의존 방지.

    GET /api/config가 키 힌트를 읽고, 라우트/슈퍼바이저 테스트가 키를 저장한다.
    경로만 바꾸면 모듈 캐시(mtime 기준)가 옛 파일 내용을 물고 있을 수 있어 앞뒤로 캐시를 비운다."""
    monkeypatch.setattr(secrets, "SECRETS_PATH", str(tmp_path / "secrets.json"))
    secrets.reset_cache()
    yield
    secrets.reset_cache()
