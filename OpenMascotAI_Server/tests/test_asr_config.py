# ──────────────────────────────────────────────────────────────────────────────
# tests/test_asr_config.py
# ASR(Qwen3-ASR, llama-server Vulkan 상시 인스턴스) 설정 4종 검증.
#
# _apply()가 모듈 전역(server_config.ASR/PORTS)을 바꾸므로 restore_config_after
# 픽스처(tests/conftest.py 공용)로 테스트 후 실 DB 기준 복원한다 —
# tests/test_server_config.py의 관례와 동일.
# ──────────────────────────────────────────────────────────────────────────────
import Core.runtime.server_config as server_config


def test_asr_defaults(restore_config_after):
    server_config._apply({})
    assert server_config.ASR.ASR_ENABLED is False
    assert server_config.ASR.ASR_MODEL == "0.6b"
    assert server_config.ASR.ASR_GPU_INDEX == -1
    assert server_config.PORTS.ASR_PORT == 3983


def test_asr_apply_from_db_row(restore_config_after):
    server_config._apply({
        "ASR_ENABLED": 1, "ASR_MODEL": "1.7b",
        "ASR_GPU_INDEX": "2", "ASR_PORT": "4001",
    })
    assert server_config.ASR.ASR_ENABLED is True
    assert server_config.ASR.ASR_MODEL == "1.7b"
    assert server_config.ASR.ASR_GPU_INDEX == 2
    assert server_config.PORTS.ASR_PORT == 4001


def test_asr_model_invalid_value_falls_back_to_default(restore_config_after):
    """화이트리스트 밖 모델명은 조용히 기본값(0.6b)으로 강제된다.
    (test_tts_mode_invalid_value_falls_back_to_off와 동일 패턴)"""
    server_config._apply({"ASR_MODEL": "3B"})
    assert server_config.ASR.ASR_MODEL == "0.6b"


def test_asr_columns_registered():
    from Core.db.sql_settings import SAVE_COLUMNS
    for col in ("asr_enabled", "asr_model", "asr_gpu_index", "asr_port"):
        assert col in server_config.DB_TO_APPLY
        assert col in SAVE_COLUMNS
