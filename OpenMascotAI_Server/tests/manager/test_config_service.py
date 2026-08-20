from Core.manager import config_service
from Core.manager.config_service import validate_gpu_config


def test_config_file_helpers_are_removed():
    """설정 단일화(S2): config.json 입출력 헬퍼는 소멸했다 — 저장은 save_command,
    로드는 server_config가 DB에서 한다."""
    for name in ("load_config", "save_config", "CONFIG_KEYS", "CONFIG_PATH"):
        assert not hasattr(config_service, name), f"{name} 잔존"


def test_db_row_normalization_is_removed():
    """설정 단일화(S3): DB fetch 라우트 소멸로 정규화 계층도 함께 소멸했다 —
    DB 컬럼→키 매핑의 진본은 server_config.DB_TO_APPLY 하나다."""
    for name in ("normalize_db_row", "DB_TO_CONFIG", "_UI_KEYS"):
        assert not hasattr(config_service, name), f"{name} 잔존"


def test_validate_gpu_config_matches():
    saved = [{"index": 0, "name": "RTX", "total_mb": 8192}]
    current = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_total": 8192}]
    assert validate_gpu_config(saved, current) is True
    assert validate_gpu_config(saved, []) is False
    assert validate_gpu_config([], current) is False
    changed = [{"gpu_id": 0, "gpu_name": "다른카드", "gpu_total": 8192}]
    assert validate_gpu_config(saved, changed) is False
