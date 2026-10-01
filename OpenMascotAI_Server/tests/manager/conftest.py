# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/conftest.py
# 관리 서버 테스트 공용 픽스처 — secrets.json 격리와 실 레지스트리 쓰기 차단(로그인 시 실행 HKCU Run, 보고서 F11).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

from Core.runtime import secrets

# 테스트가 부르면 안 되는 winreg 쓰기 함수 — 읽기(OpenKey·QueryValueEx)는 그대로 둔다
_REGISTRY_WRITERS = ("SetValueEx", "SetValue", "DeleteValue", "DeleteKey", "DeleteKeyEx", "CreateKey", "CreateKeyEx")


@pytest.fixture(autouse=True)
def _block_registry_writes(monkeypatch):
    """모든 관리 서버 테스트에서 진짜 winreg의 쓰기 함수를 막는다 — 가짜 winreg(test_autostart의 reg 픽스처)를 빠뜨린 테스트가
    실 HKCU(시작 프로그램 등)를 바꾸지 못하게, 부르는 즉시 AssertionError로 실패시킨다(검토 W3 #6). Windows가 아니면 할 일 없음."""
    try:
        import winreg
    except ImportError:
        return

    def refuse(*args, **kwargs):
        raise AssertionError("테스트가 실 레지스트리에 쓰려 했습니다 — winreg를 가짜로 바꿔 끼우세요")

    for name in _REGISTRY_WRITERS:
        if hasattr(winreg, name):
            monkeypatch.setattr(winreg, name, refuse)


@pytest.fixture(autouse=True)
def _isolate_secrets(tmp_path, monkeypatch):
    """모든 관리 서버 테스트의 secrets.json을 tmp로 강제 — 실 data/secrets.json 오염·의존 방지.

    GET /api/config가 키 힌트를 읽고, 라우트/슈퍼바이저 테스트가 키를 저장한다.
    경로만 바꾸면 모듈 캐시(mtime 기준)가 옛 파일 내용을 물고 있을 수 있어 앞뒤로 캐시를 비운다."""
    monkeypatch.setattr(secrets, "SECRETS_PATH", str(tmp_path / "secrets.json"))
    secrets.reset_cache()
    yield
    secrets.reset_cache()
