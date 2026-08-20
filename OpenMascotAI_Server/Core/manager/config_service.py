# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/config_service.py
# GPU 구성 검증 (GET /api/config의 gpu_valid 판정).
# 설정 단일화(2026-08-07): config.json 입출력(load_config/save_config)은 S2에서,
# DB 행 정규화(normalize_db_row·DB_TO_CONFIG)는 fetch 라우트와 함께 S3에서 소멸 —
# 저장은 sql_settings.save_command, 로드는 server_config가 DB에서 직접 한다
# (DB 컬럼→키 매핑의 진본은 server_config.DB_TO_APPLY 하나).
# ──────────────────────────────────────────────────────────────────────────────
import logging

logger = logging.getLogger("system.manager.config")


def validate_gpu_config(saved_gpus: list, current_gpus: list) -> bool:
    """저장된 GPU 구성과 현재 시스템이 일치하는지 (Ui/config_binding.py 줄 79~91 이식)."""
    if not saved_gpus or len(saved_gpus) != len(current_gpus):
        return False
    for i, saved in enumerate(saved_gpus):
        current = current_gpus[i]
        if (saved.get("name") != current["gpu_name"]
                or saved.get("total_mb") != current["gpu_total"]
                or saved.get("index") != current["gpu_id"]):
            logger.warning(f"GPU 변경 감지: 저장됨={saved.get('name')}, 현재={current['gpu_name']}")
            return False
    return True
