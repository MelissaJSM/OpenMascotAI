# ──────────────────────────────────────────────────────────────────────────────
# tests/conftest.py
# 테스트 스위트 공용 픽스처.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config

# 실제 사용자 DB 경로 — 어떤 테스트 픽스처도 돌기 전(conftest import 시점)에
# 캡처한다. 아래 autouse 격리 픽스처가 DB_PATH를 바꾸므로 이후에 읽으면 tmp.
REAL_DB_PATH = server_config.DB_PATH


@pytest.fixture(autouse=True)
def _isolate_db_path(tmp_path, monkeypatch):
    """모든 테스트의 DB_PATH를 tmp로 강제 — 실 DB(data/lucia.db) 오염 방지.

    배경(2026-08-21): 서버가 observe/chat 응답 시점에 logs 테이블을 직접
    기록하게 된 뒤, DB_PATH를 격리하지 않은 핸들러 테스트가 실행마다 가짜 LLM
    문장을 실 DB에 남겼다. 개별 테스트가 자체적으로 DB_PATH를 패치하면 그쪽이
    이 값을 덮어쓰므로 기존 픽스처(db_env 등)와 충돌하지 않는다.
    파일은 만들지 않는다 — 첫 DatabaseManager.connect()가 스키마와 함께 만든다.
    """
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "isolated-lucia.db"))


@pytest.fixture(autouse=True)
def _isolate_provider_mode(monkeypatch):
    """모든 테스트를 로컬 프로바이더 모드 기본값에서 시작 — 개발 PC의 실 DB가 API 모드로 저장돼 있어도
    (2026-09-10: gpt-6-astra로 저장된 상태에서 44개가 깨짐) 로컬을 전제한 테스트가 흔들리지 않게 한다.
    API 모드가 필요한 테스트는 자기 안에서 _apply({"LLM_PROVIDER_MODE": "api", ...})를 부른다."""
    from Core.llm.providers import registry
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local", raising=False)
    monkeypatch.setattr(server_config.API, "PRESET", "openai", raising=False)
    monkeypatch.setattr(server_config.API, "BASE_URL", "", raising=False)
    monkeypatch.setattr(server_config.API, "MODEL", "", raising=False)
    monkeypatch.setattr(server_config.API, "CONTEXT_TOKENS", 32000, raising=False)
    registry.reset()
    yield
    registry.reset()


@pytest.fixture(autouse=True)
def _isolate_tts_speed(monkeypatch):
    """모든 테스트를 말 속도 기본값(1.0)에서 시작 — 개발 PC의 실 DB에 다른 말 속도가 저장돼 있어도(import 때 읽힌다)
    합성 결과를 그대로 비교하는 TTS 테스트가 ffmpeg 후처리(보고서 F24)에 흔들리지 않게 한다."""
    monkeypatch.setattr(server_config.TTS, "TTS_SPEED", 1.0, raising=False)


@pytest.fixture(autouse=True)
def _reset_turn_activity():
    """채팅 활동 카운터(Core/server/turn_activity)는 프로세스 전역이다 — 리더만 돌리고 디스패처 없이 끝나는
    테스트가 남긴 값이 기억 추출·TTS 워밍업 테스트로 새지 않게 매 테스트를 0에서 시작한다."""
    from Core.server import turn_activity
    turn_activity.reset_for_tests()
    yield
    turn_activity.reset_for_tests()


@pytest.fixture(autouse=True)
def _isolate_secrets_and_access(tmp_path, monkeypatch):
    """모든 테스트의 secrets.json을 tmp로 강제하고 접속 토큰 실패 기록을 비운다(보안 S2 2단계).

    메인 서버 앱의 접속 토큰 검사는 루프백이 아닌 요청(TestClient의 기본 주소 "testclient" 포함)마다 secrets.json을
    본다 — 경로를 바꾸지 않으면 실 data/secrets.json을 읽는다. 관리 서버 테스트의 같은 픽스처(tests/manager/conftest)는
    이 위에 다시 덮어도 무해하다. 주소별 실패 횟수는 프로세스 전역이라 테스트 사이에 새지 않게 앞뒤로 비운다."""
    from Core.runtime import access_guard, secrets
    monkeypatch.setattr(secrets, "SECRETS_PATH", str(tmp_path / "isolated-secrets.json"))
    secrets.reset_cache()
    access_guard.reset_for_tests()
    yield
    secrets.reset_cache()
    access_guard.reset_for_tests()


@pytest.fixture
def real_db_path() -> str:
    """실 DB 절대 경로 (격리 검증용). 테스트는 이 경로를 읽기 전용으로만 써야 한다."""
    return REAL_DB_PATH


@pytest.fixture
def restore_config_after():
    """_apply()/reload()가 모듈 전역 상태를 바꾸므로 테스트 후 실 DB 기준으로 복원한다.

    autouse 격리 픽스처 때문에 셋업 시점의 DB_PATH는 이미 tmp다 — 그래서 모듈
    import 때 캡처한 REAL_DB_PATH로 직접 되돌린 뒤 reload()해야 실값 복원이 된다
    (reload는 읽기만 한다). 이후 monkeypatch의 undo가 같은 원값을 한 번 더
    세팅하는 것은 무해.
    """
    yield
    server_config.DB_PATH = REAL_DB_PATH
    server_config.reload()
