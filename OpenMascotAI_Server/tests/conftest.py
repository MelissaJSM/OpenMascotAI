# ──────────────────────────────────────────────────────────────────────────────
# tests/conftest.py
# 테스트 스위트 공용 픽스처.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.server_config as server_config


@pytest.fixture
def restore_config_after():
    """_apply()/reload()가 모듈 전역 상태를 바꾸므로 테스트 후 실 DB 기준으로 복원한다.

    monkeypatch(DB_PATH)와의 teardown LIFO 순서상 이 픽스처가 먼저 풀리므로,
    여기서 그냥 reload()만 부르면 아직 tmp DB를 읽어버린다 — 셋업 시점의
    원 DB_PATH를 캡처해 직접 되돌린 뒤 reload해야 실값 복원이 된다.
    (이후 monkeypatch의 undo가 같은 원값을 한 번 더 세팅하는 것은 무해.)
    """
    original_db_path = server_config.DB_PATH
    yield
    server_config.DB_PATH = original_db_path
    server_config.reload()
