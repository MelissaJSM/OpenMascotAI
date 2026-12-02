# ──────────────────────────────────────────────────────────────────────────────
# tests/test_server_config.py
# server_config: SQLite(serverSettings) 로드 + _apply 해석 규칙 검증.
#
# 설정 단일화(2026-08-07): config.json 파일 로드가 사라지고 reload()는 DB를
# 재독한다. 테스트는 반드시 DB_PATH를 tmp로 monkeypatch한 뒤 reload()를 불러
# 실제 사용자 DB(data/lucia.db)를 건드리지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import contextlib
import json
import logging
import os
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql_schema import ensure_schema


def _seed_db(tmp_path, monkeypatch, **cols) -> str:
    """tmp에 스키마+시드 행(id=1)을 가진 DB를 만들고 DB_PATH를 그리로 돌린다.

    cols가 있으면 시드 행에 UPDATE로 값을 심는다 (컬럼명 = DB 컬럼명).
    """
    db_path = str(tmp_path / "lucia.db")
    conn = sqlite3.connect(db_path)
    ensure_schema(conn)
    if cols:
        assignments = ", ".join(f"{k} = ?" for k in cols)
        conn.execute(f"UPDATE serverSettings SET {assignments} WHERE id = 1",
                     tuple(cols.values()))
        conn.commit()
    conn.close()
    monkeypatch.setattr(server_config, "DB_PATH", db_path)
    return db_path


# restore_config_after 픽스처는 tests/conftest.py로 승격 — 여러 설정 테스트
# 파일(test_asr_config.py 등)이 공유한다.


# ── DB 로드 (reload) ─────────────────────────────────────────────────────────

def test_reload_returns_false_when_db_missing(tmp_path, monkeypatch,
                                              restore_config_after):
    """DB 파일이 없으면(신규 설치 첫 import) 예외 없이 False — 코드 기본값 유지."""
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "none.db"))
    assert server_config.reload() is False


def test_reload_returns_false_when_table_missing(tmp_path, monkeypatch,
                                                 restore_config_after):
    """DB 파일은 있는데 serverSettings 테이블이 없어도 조용히 False."""
    db_path = str(tmp_path / "empty.db")
    sqlite3.connect(db_path).close()  # 빈 DB 파일만 생성
    monkeypatch.setattr(server_config, "DB_PATH", db_path)
    assert server_config.reload() is False


def test_reload_survives_corrupt_db_file(tmp_path, monkeypatch,
                                         restore_config_after):
    """SQLite 파일이 아닌 쓰레기 파일이어도 예외가 전파되지 않는다."""
    bad = tmp_path / "corrupt.db"
    bad.write_bytes(b"this is not a sqlite database at all")
    monkeypatch.setattr(server_config, "DB_PATH", str(bad))
    assert server_config.reload() is False


def test_reload_seed_row_yields_code_defaults(tmp_path, monkeypatch,
                                              restore_config_after):
    """신규 시드 행(DDL DEFAULT)만 있으면 로드 결과가 코드 기본값과 같아야 한다."""
    _seed_db(tmp_path, monkeypatch)
    assert server_config.reload() is True
    assert server_config.LLM.GPU_LAYERS == -1
    assert server_config.LLM.CONTEXT == 13312
    assert server_config.LLM.CPU_THREADS == 1
    assert server_config.TTS.TTS_MODE == 0
    assert server_config.TTS.TTS_LANGUAGE == "ko"
    assert server_config.LLM.MEMORY_ENABLE is True
    assert server_config.LLM.GPU_DEVICES == []
    assert server_config.PORTS.LLAMA_HOST == "127.0.0.1"
    assert server_config.PORTS.LLAMA_PORT == 3982
    assert server_config.PORTS.TTS_PORT == 4595
    # 새 설치의 메인·음성 파일 서버는 이 컴퓨터에서만 받는다(보안 S2 2단계, 계획 G4)
    assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"
    assert server_config.PORTS.AUDIO_SERVER_PORT == 3546
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
    assert server_config.PORTS.MAIN_SERVER_PORT == 3545
    assert server_config.LLM.OBSERVE_HASH_THRESHOLD == 10
    assert server_config.LLM.OBSERVE_TEMPERATURE == 0.3
    assert server_config.ASR.ASR_ENABLED is False
    assert server_config.ASR.ASR_MODEL == "0.6b"
    assert server_config.ASR.ASR_GPU_INDEX == -1
    assert server_config.PORTS.ASR_PORT == 3983


@pytest.fixture
def keep_config():
    """전역 설정을 스냅샷으로 떠 두었다가 되돌린다 — 실 DB를 다시 읽지 않는 복원(restore_config_after 대신)."""
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def test_existing_wildcard_bind_survives_schema_check_and_reload(tmp_path, monkeypatch, keep_config):
    """보안 S2 2단계(a): 기본값은 새 DB에만 — 이미 저장된 0.0.0.0(기존 설치·글래스 앱 접속)은 기동마다 스키마 점검을
    다시 돌려도 그대로 읽힌다(값 마이그레이션 없음)."""
    db_path = _seed_db(tmp_path, monkeypatch, main_server_host="0.0.0.0", audio_server_host="0.0.0.0")
    conn = sqlite3.connect(db_path)
    ensure_schema(conn)
    conn.close()
    assert server_config.reload() is True
    assert server_config.PORTS.MAIN_SERVER_HOST == "0.0.0.0"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "0.0.0.0"


def test_apply_without_host_keys_binds_loopback(keep_config):
    """DB에 값이 없을 때의 코드 기본값도 DDL 기본값과 같은 127.0.0.1(신규 설치 시드 행 = 코드 기본값)."""
    server_config._apply({})
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"


def test_reload_loads_values_from_db(tmp_path, monkeypatch,
                                     restore_config_after):
    _seed_db(tmp_path, monkeypatch,
             llm_gpu_layers=20, context_length=8192, cpu_threads=4,
             character_name="루시아",
             memory_enable=0, tts_enable=2, tts_language="ja",
             llm_gpu_index="1,2", llm_gpu_split="60,40",
             filter_use_gpu=1, filter_gpu_index=1, tts_gpu_index=2)
    assert server_config.reload() is True
    assert server_config.LLM.GPU_LAYERS == 20
    assert server_config.LLM.CONTEXT == 8192
    assert server_config.LLM.CPU_THREADS == 4
    assert server_config.LLM.LLM_CHARACTER_NAME == "루시아"
    assert not hasattr(server_config.LLM, "STOCK_MODE")   # 순정 모드는 LoRA 없음으로 흡수(2026-09-02)
    assert server_config.LLM.MEMORY_ENABLE is False
    assert server_config.TTS.TTS_MODE == 2
    assert server_config.TTS.TTS_LANGUAGE == "ja"
    assert server_config.LLM.GPU_INDEX == "1,2"
    assert server_config.LLM.GPU_SPLIT == "60,40"
    assert server_config.FILTER.FILTER_USE_GPU is True
    assert server_config.FILTER.FILTER_GPU_INDEX == 1
    assert server_config.TTS.TTS_GPU_INDEX == 2


def test_reload_loads_unification_columns(tmp_path, monkeypatch,
                                          restore_config_after):
    """신규 컬럼(gpu_devices·포트 8종·관찰 2종)이 전역에 배선돼야 한다."""
    devices = [{"index": 0, "name": "TestGPU", "total_mb": 8192}]
    _seed_db(tmp_path, monkeypatch,
             gpu_devices=json.dumps(devices),
             llama_host="127.0.0.9", llama_port=5001,
             tts_host="127.0.0.8", tts_port=5002,
             audio_server_host="127.0.0.7", audio_server_port=5003,
             main_server_host="127.0.0.6", main_server_port=5004,
             observe_hash_threshold=5, observe_temperature=0.15,
             observe_speak_cooldown_sec=60, observe_speak_max_per_hour=20,
             observe_dynamic_pass_count=5, observe_dynamic_cooldown_sec=30)
    assert server_config.reload() is True
    assert server_config.LLM.GPU_DEVICES == devices
    assert server_config.PORTS.LLAMA_HOST == "127.0.0.9"
    assert server_config.PORTS.LLAMA_PORT == 5001
    assert server_config.PORTS.TTS_HOST == "127.0.0.8"
    assert server_config.PORTS.TTS_PORT == 5002
    assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.7"
    assert server_config.PORTS.AUDIO_SERVER_PORT == 5003
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.6"
    assert server_config.PORTS.MAIN_SERVER_PORT == 5004
    assert server_config.LLM.OBSERVE_HASH_THRESHOLD == 5
    assert server_config.LLM.OBSERVE_TEMPERATURE == 0.15
    assert server_config.LLM.OBSERVE_SPEAK_COOLDOWN_SEC == 60
    assert server_config.LLM.OBSERVE_SPEAK_MAX_PER_HOUR == 20
    assert server_config.LLM.OBSERVE_DYNAMIC_PASS_COUNT == 5
    assert server_config.LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC == 30


def test_reload_null_columns_keep_defaults(tmp_path, monkeypatch,
                                           restore_config_after):
    """NULL 컬럼은 '값 없음'으로 취급 — 기본값이 유지돼야 한다 (부분 컬럼). 캐릭터 이름·설명의 기본값은 히요리(스펙 2026-12-02 §3-0)."""
    _seed_db(tmp_path, monkeypatch, cpu_threads=4)  # character_name 등은 NULL
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 4
    assert server_config.LLM.LLM_CHARACTER_NAME == "히요리"
    assert server_config.LLM.LLM_CHAT_FORMAT == server_config.DEFAULT_CHARACTER_CONCEPT


def test_reload_tolerates_legacy_schema_without_new_columns(tmp_path, monkeypatch,
                                                            restore_config_after):
    """구버전 DB(신규 컬럼 없음)도 있는 컬럼만 읽고 나머지는 기본값이어야 한다."""
    db_path = str(tmp_path / "old.db")
    conn = sqlite3.connect(db_path)
    conn.execute("CREATE TABLE serverSettings (id INTEGER PRIMARY KEY, "
                 "cpu_threads INTEGER)")
    conn.execute("INSERT INTO serverSettings (id, cpu_threads) VALUES (1, 6)")
    conn.commit()
    conn.close()
    monkeypatch.setattr(server_config, "DB_PATH", db_path)
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 6
    assert server_config.PORTS.LLAMA_PORT == 3982  # 컬럼 부재 → 기본값


def test_reload_rereads_db(tmp_path, monkeypatch, restore_config_after):
    """reload()는 호출 시점의 DB 내용을 재독해야 한다."""
    db_path = _seed_db(tmp_path, monkeypatch, cpu_threads=4)
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 4

    conn = sqlite3.connect(db_path)
    conn.execute("UPDATE serverSettings SET cpu_threads = 8 WHERE id = 1")
    conn.commit()
    conn.close()
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 8


def test_reload_ignores_path_argument(tmp_path, monkeypatch,
                                      restore_config_after):
    """path 인자는 deprecated — 무시되고 항상 DB_PATH를 읽는다."""
    _seed_db(tmp_path, monkeypatch, llm_gpu_layers=7)
    assert server_config.reload(str(tmp_path / "no_such_config.json")) is True
    assert server_config.LLM.GPU_LAYERS == 7


def test_no_config_json_file_load_remains():
    """config.json 파일 로드 잔재(DEFAULT_CFG 참조 로드)는 reload에 없어야 한다.
    DEFAULT_CFG 상수 자체는 S2 이관 훅·config_service가 쓰므로 아직 존치."""
    import inspect
    src = inspect.getsource(server_config.reload)
    assert "json.load" not in src
    assert "DEFAULT_CFG" not in src


# ── snapshot() — 현 전역을 UI 키 체계 dict로 (S2: GET/PUT 머지·이관 훅) ──────

def test_snapshot_returns_ui_keys_with_current_values(restore_config_after):
    server_config._apply({"LOCATION": "C:/m", "CPU_THREADS": 5, "TTS_MODE": 2,
                          "LLAMA_PORT": 5001, "OBSERVE_TEMPERATURE": 0.15,
                          "CHARACTER_NAME": "루시아", "STOCK_MODE": True})  # 구버전 키는 무시된다
    snap = server_config.snapshot()
    assert snap["LOCATION"] == "C:/m"
    assert snap["CPU_THREADS"] == 5
    assert snap["TTS_MODE"] == 2
    assert snap["LLAMA_PORT"] == 5001
    assert snap["OBSERVE_TEMPERATURE"] == 0.15
    assert snap["CHARACTER_NAME"] == "루시아"
    assert "STOCK_MODE" not in snap


def test_snapshot_keeps_gpu_devices_as_list(restore_config_after):
    """GPU_DEVICES는 list 그대로 — json.dumps는 save_command의 몫이다."""
    devices = [{"index": 0, "name": "G", "total_mb": 8192}]
    server_config._apply({"GPU_DEVICES": devices})
    assert server_config.snapshot()["GPU_DEVICES"] == devices


# _apply의 캐스트 규칙에 맞는 센티널 (기본값과 전부 다른 값들)
_BOOL_SENTINELS = {"MTP_ENABLED": True, "SWA_FULL": True,
                   "MEMORY_ENABLE": False, "FILTER_USE_GPU": True,
                   "ASR_ENABLED": True, "CHAT_WEB_TOOLS": False}
_TYPED_SENTINELS = {
    "TTS_MODE": 2,                    # 허용값 0/1/2 중 비기본값
    "OBSERVE_TEMPERATURE": 0.77,      # float 캐스트 대상
    "GPU_DEVICES": [{"index": 9, "name": "SentinelGPU", "total_mb": 777}],
    "ASR_MODEL": "1.7b",              # 허용값 "0.6b"/"1.7b" 중 비기본값
    # 감정별 참조 음성 덮어쓰기 — parse가 화이트리스트 키·dict 항목만 남기므로 그 형태로
    "TTS_REF_AUDIO_OVERRIDES": {"happy": {"path": "C:/s/h.wav", "text": "센티널", "lang": "ko"}},
    # CHARACTER_PROFILE은 dict 캐스트 대상 (GPU_DEVICES와 같은 정규화) — 문자열이면 JSON 파싱 실패로 {}가 된다
    "CHARACTER_PROFILE": {"traits": "센티널 특성", "speech": "존댓말"},
    "BACKEND": "cuda",       # 허용값 auto/vulkan/cuda 중 비기본값 — normalize_backend 통과
    "SPLIT_MODE": "tensor",  # 허용값 layer/tensor 중 비기본값 — normalize_split_mode 통과
    "API_PRESET": "gemini",  # 허용값 API_PRESETS 중 비기본값 — normalize_api_preset 통과
    "LLM_PROVIDER_MODE": "api",  # 허용값 local/api 중 비기본값 — normalize_provider_mode 통과
    # 3차 단가 — float 캐스트 대상(음수·비수치는 0으로 정규화되므로 양수 센티널)
    "API_PRICE_INPUT": 3.5, "API_PRICE_OUTPUT": 17.25, "API_PRICE_CACHE": 0.35,
    # 말 속도(보고서 F24) — 0.8~1.3 안의 비기본값(범위 밖·비수치는 정규화된다)
    "TTS_SPEED": 1.15,
}
_INT_KEYS = frozenset({
    "CONTEXT", "CPU_THREADS", "GPU_LAYERS", "TTS_GPU_INDEX", "FILTER_GPU_INDEX",
    "LLAMA_PORT", "TTS_PORT", "AUDIO_SERVER_PORT", "MAIN_SERVER_PORT",
    "OBSERVE_HASH_THRESHOLD", "ASR_GPU_INDEX", "ASR_PORT",
    "OBSERVE_SPEAK_COOLDOWN_SEC", "OBSERVE_SPEAK_MAX_PER_HOUR",
    "OBSERVE_DYNAMIC_PASS_COUNT", "OBSERVE_DYNAMIC_COOLDOWN_SEC",
    "API_CONTEXT_TOKENS",
    # 3차 — 0 이상 정수(음수·비수치는 0으로 정규화되므로 양수 센티널)
    "API_DAILY_TOKEN_BUDGET", "OBSERVE_API_CALLS_PER_HOUR",
})


def _sentinel_config() -> dict:
    """DB_TO_APPLY 값(설정 키) 전체에 서로 다른 센티널을 배정한다."""
    data = {}
    for i, key in enumerate(sorted(set(server_config.DB_TO_APPLY.values()))):
        if key in _BOOL_SENTINELS:
            data[key] = _BOOL_SENTINELS[key]
        elif key in _TYPED_SENTINELS:
            data[key] = _TYPED_SENTINELS[key]
        elif key in _INT_KEYS:
            data[key] = 1000 + i                 # 키마다 다른 정수
        else:
            data[key] = f"sentinel-{key}"        # 키마다 다른 문자열
    return data


def test_snapshot_apply_roundtrip_covers_every_db_key(restore_config_after):
    """(S2 리뷰 Minor 보강) _apply(snapshot()) 라운드트립 — 스팟체크가 아니라
    DB_TO_APPLY 값 전체에 서로 다른 센티널을 심어 전량 일치를 검증한다.
    한 키라도 snapshot이 빠뜨리거나 _apply가 잘못 배선하면 여기서 잡힌다."""
    sentinels = _sentinel_config()
    server_config._apply(sentinels)
    first = server_config.snapshot()
    for key, want in sentinels.items():
        assert first[key] == want, (
            f"{key}: _apply→snapshot 왕복 소실 ({first.get(key)!r} != {want!r})")
    server_config._apply(first)
    assert server_config.snapshot() == first     # 라운드트립 안정 (PUT 머지의 전제)


def test_snapshot_covers_all_db_mapped_keys():
    """snapshot 키 집합은 DB_TO_APPLY 값 집합을 전부 포함해야 한다 —
    DB 컬럼으로 저장되는 모든 설정이 GET/머지 경로에 노출된다."""
    snap = server_config.snapshot()
    missing = set(server_config.DB_TO_APPLY.values()) - set(snap)
    assert not missing, f"snapshot에 빠진 키: {sorted(missing)}"


def test_db_to_apply_is_public_contract():
    """(S2 리뷰 Minor) DB 컬럼→키 매핑 표는 모듈 간 공개 계약 — 공개 이름
    DB_TO_APPLY로 노출되고 구 비공개 이름(_DB_TO_APPLY)은 남지 않는다."""
    assert isinstance(server_config.DB_TO_APPLY, dict)
    assert server_config.DB_TO_APPLY
    assert not hasattr(server_config, "_DB_TO_APPLY")


# ── _apply 해석 규칙 (키 체계는 기존 config 키 그대로 — 매핑 후 호출) ────────

def test_apply_parses_memory_enable(restore_config_after):
    server_config._apply({"MEMORY_ENABLE": False})
    assert server_config.LLM.MEMORY_ENABLE is False

    server_config._apply({"MEMORY_ENABLE": True})
    assert server_config.LLM.MEMORY_ENABLE is True


def test_apply_parses_swa_full(restore_config_after):
    server_config._apply({"SWA_FULL": 1})
    assert server_config.LLM.SWA_FULL is True
    server_config._apply({})
    assert server_config.LLM.SWA_FULL is False


def test_apply_normalizes_backend_and_split_mode(restore_config_after):
    server_config._apply({"BACKEND": "CUDA", "SPLIT_MODE": "Tensor"})
    assert server_config.LLM.BACKEND == "cuda" and server_config.LLM.SPLIT_MODE == "tensor"
    server_config._apply({"BACKEND": "rocm", "SPLIT_MODE": "none"})
    assert server_config.LLM.BACKEND == "auto" and server_config.LLM.SPLIT_MODE == "layer"
    server_config._apply({"SPLIT_MODE": "row"})      # 옛 행 분할 저장값은 텐서 병렬로 읽는다(2026-10-10)
    assert server_config.LLM.SPLIT_MODE == "tensor"
    server_config._apply({})
    assert server_config.LLM.BACKEND == "auto" and server_config.LLM.SPLIT_MODE == "layer"
    assert server_config.DB_TO_APPLY["llm_backend"] == "BACKEND"
    assert server_config.DB_TO_APPLY["llm_split_mode"] == "SPLIT_MODE"


def test_apply_defaults_memory_enable_to_true(restore_config_after):
    """키가 없으면 장기기억은 기본 켜짐이어야 한다."""
    server_config._apply({})
    assert server_config.LLM.MEMORY_ENABLE is True


def test_memory_constants_exist():
    """히스토리 예산 비율과 사실 기억 상수는 코드 상수로 존재해야 한다 (UI 미노출)."""
    assert server_config.LLM.HISTORY_BUDGET_RATIO == 0.7
    assert not hasattr(server_config.LLM, "SUMMARY_MAX_TOKENS")
    assert server_config.LLM.MEMORY_EXTRACT_MAX_PAIRS == 10
    assert server_config.LLM.MEMORY_FACT_MAX_CHARS == 120
    assert server_config.LLM.MEMORY_FACTS_MAX_COUNT == 80
    assert server_config.LLM.MEMORY_PROMPT_MAX_TOKENS == 1500
    assert server_config.LLM.MEMORY_EXTRACT_MAX_TOKENS == 1024
    assert server_config.LLM.MEMORY_BATCH_MAX_FAILURES == 3
    assert server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS == 2000


def test_gpu_layers_defaults_when_key_missing(restore_config_after):
    server_config._apply({})
    assert server_config.LLM.GPU_LAYERS == -1


def test_observe_settings_defaults(restore_config_after):
    server_config._apply({})
    assert server_config.LLM.OBSERVE_HASH_THRESHOLD == 10
    assert server_config.LLM.OBSERVE_TEMPERATURE == 0.3


def test_observe_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "OBSERVE_HASH_THRESHOLD": 5,
        "OBSERVE_TEMPERATURE": 0.15,
    })
    assert server_config.LLM.OBSERVE_HASH_THRESHOLD == 5
    assert server_config.LLM.OBSERVE_TEMPERATURE == 0.15


def test_gpu_devices_defaults_to_empty_list(restore_config_after):
    server_config._apply({})
    assert server_config.LLM.GPU_DEVICES == []


def test_gpu_devices_parses_json_string(restore_config_after):
    """DB의 gpu_devices는 JSON 문자열 — _apply가 파싱해 리스트로 반영한다."""
    devices = [{"index": 0, "name": "G", "total_mb": 8192}]
    server_config._apply({"GPU_DEVICES": json.dumps(devices)})
    assert server_config.LLM.GPU_DEVICES == devices


def test_gpu_devices_accepts_list_passthrough(restore_config_after):
    devices = [{"index": 1, "name": "H", "total_mb": 4096}]
    server_config._apply({"GPU_DEVICES": devices})
    assert server_config.LLM.GPU_DEVICES == devices


def test_gpu_devices_invalid_json_falls_back_to_empty(restore_config_after):
    for bad in ("{corrupt", "", "42", '"str"'):
        server_config._apply({"GPU_DEVICES": bad})
        assert server_config.LLM.GPU_DEVICES == [], f"입력 {bad!r}"


def test_filter_settings_defaults(restore_config_after):
    """필터 설정: 모델 경로는 Lib/ 하위 고정, GPU는 기본 CPU 모드."""
    server_config._apply({})
    assert server_config.EMOTION.LOCATION_EMOTION == os.path.join(server_config.LIB_DIR, "Emotion")
    assert not hasattr(server_config.FILTER, "LOCATION_ROUTER")   # 검색분류 라우터 퇴역(2026-09-02)
    assert server_config.FILTER.FILTER_USE_GPU is False


def test_filter_gpu_flag_loaded_from_config(restore_config_after):
    server_config._apply({"FILTER_USE_GPU": True})
    assert server_config.FILTER.FILTER_USE_GPU is True


def test_filter_model_paths_are_fixed(restore_config_after):
    """구버전 설정에 경로 키가 남아 있어도 고정 경로가 유지되어야 한다."""
    server_config._apply({
        "LOCATION_ROUTER": "D:/legacy/router", "ROUTER_NAME": "m.safetensors",
        "LOCATION_EMOTION": "D:/legacy/emotion", "EMOTION_NAME": "e.safetensors",
        "GPU_FILTER": 3,
    })
    assert "legacy" not in server_config.EMOTION.LOCATION_EMOTION
    assert server_config.EMOTION.LOCATION_EMOTION == os.path.join(server_config.LIB_DIR, "Emotion")
    assert not hasattr(server_config.FILTER, "LOCATION_ROUTER")
    assert not hasattr(server_config.FILTER, "GPU_FILTER")
    assert not hasattr(server_config.FILTER, "ROUTER_NAME")
    assert not hasattr(server_config.EMOTION, "EMOTION_NAME")


def test_tts_settings_fields(restore_config_after):
    """TTS 설정은 모드/언어/문장분할 3개. 모드 기본 0(끄기), 언어 기본 ko."""
    server_config._apply({})
    assert server_config.TTS.TTS_MODE == 0
    assert server_config.TTS.TTS_LANGUAGE == "ko"
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut5"
    assert not hasattr(server_config.TTS, "TTS_ENABLE"), "TTS_ENABLE은 TTS_MODE로 대체됨"


def test_tts_mode_loaded_from_config(restore_config_after):
    for mode in (0, 1, 2):
        server_config._apply({"TTS_MODE": mode})
        assert server_config.TTS.TTS_MODE == mode


def test_tts_mode_legacy_enable_fallback(restore_config_after):
    """구버전 설정의 TTS_ENABLE(bool)을 1/0으로 해석한다."""
    server_config._apply({"TTS_ENABLE": True})
    assert server_config.TTS.TTS_MODE == 1
    server_config._apply({"TTS_ENABLE": False})
    assert server_config.TTS.TTS_MODE == 0


def test_tts_mode_takes_precedence_over_legacy(restore_config_after):
    server_config._apply({"TTS_MODE": 2, "TTS_ENABLE": False})
    assert server_config.TTS.TTS_MODE == 2


def test_tts_mode_invalid_value_falls_back_to_off(restore_config_after):
    """범위 밖 모드 값은 조용히 GPU가 되지 않고 끄기(0)로 강제된다."""
    for bad in (3, -1, 99):
        server_config._apply({"TTS_MODE": bad})
        assert server_config.TTS.TTS_MODE == 0


def test_tts_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "TTS_MODE": 1, "TTS_LANGUAGE": "ja", "TEXT_SPLIT_METHOD": "cut3",
    })
    assert server_config.TTS.TTS_MODE == 1
    assert server_config.TTS.TTS_LANGUAGE == "ja"
    # 음절 커팅은 cut5 코드 상수 — config 키가 있어도 무시된다
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut5"


# 순정 모드(STOCK_MODE) 전용 테스트는 2026-09-02 제거 — LoRA 제외는
# LORA_PATH가 빈 것으로 표현하므로 별도 플래그 테스트가 필요 없다.


def test_mtp_defaults(restore_config_after):
    """MTP 키가 없으면 기본 꺼짐 + 경로 없음(통합형 간주)이어야 한다."""
    server_config._apply({})
    assert server_config.LLM.MTP_PATH == ""
    assert server_config.LLM.MTP_ENABLED is False


def test_mtp_loaded_from_config(restore_config_after):
    server_config._apply({"MTP_PATH": "D:/m/model.mtp.gguf", "MTP_ENABLED": True})
    assert server_config.LLM.MTP_PATH == "D:/m/model.mtp.gguf"
    assert server_config.LLM.MTP_ENABLED is True


def test_aux_gpu_index_loaded_from_config(restore_config_after):
    server_config._apply({"TTS_GPU_INDEX": 2, "FILTER_GPU_INDEX": 1})
    assert server_config.TTS.TTS_GPU_INDEX == 2
    assert server_config.FILTER.FILTER_GPU_INDEX == 1


def test_aux_gpu_index_defaults_to_auto(restore_config_after):
    server_config._apply({})
    assert server_config.TTS.TTS_GPU_INDEX == -1
    assert server_config.FILTER.FILTER_GPU_INDEX == -1


def test_lib_dir_points_to_project_root_lib():
    """LIB_DIR은 프로젝트 루트의 Lib 폴더를 가리키는 절대경로 상수여야 한다."""
    expected = os.path.abspath(
        os.path.join(os.path.dirname(server_config.__file__), "..", "..", "Lib"))
    assert server_config.LIB_DIR == expected


# ── TTS 감정별 참조 음성 덮어쓰기 (2026-08-20) ───────────────────────────────

def test_parse_ref_audio_overrides_accepts_dict_and_json_string():
    raw = {"happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "KO"}}
    assert server_config.parse_ref_audio_overrides(raw) == {
        "happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "ko"}}
    assert server_config.parse_ref_audio_overrides(json.dumps(raw)) == {
        "happy": {"path": "C:/v/h.wav", "text": "안녕", "lang": "ko"}}


def test_parse_ref_audio_overrides_drops_garbage():
    """빈 문자열·깨진 JSON·비dict·미지 감정·비dict 항목은 전부 버린다 (GPU_DEVICES와 같은 방어)."""
    assert server_config.parse_ref_audio_overrides("") == {}
    assert server_config.parse_ref_audio_overrides("{not json") == {}
    assert server_config.parse_ref_audio_overrides(["happy"]) == {}
    assert server_config.parse_ref_audio_overrides(None) == {}
    assert server_config.parse_ref_audio_overrides(
        {"joy": {"path": "x"}, "sad": "oops", "angry": {"path": "C:/a.wav"}}
    ) == {"angry": {"path": "C:/a.wav", "text": "", "lang": "ko"}}


def test_apply_and_snapshot_roundtrip_ref_audio_overrides(restore_config_after):
    snap = server_config.snapshot()
    snap["TTS_REF_AUDIO_OVERRIDES"] = json.dumps(
        {"sad": {"path": "C:/v/s.wav", "text": "슬퍼", "lang": "ko"}})
    server_config._apply(snap)
    assert server_config.TTS.REF_AUDIO_OVERRIDES == {
        "sad": {"path": "C:/v/s.wav", "text": "슬퍼", "lang": "ko"}}
    again = server_config.snapshot()
    assert again["TTS_REF_AUDIO_OVERRIDES"] == {
        "sad": {"path": "C:/v/s.wav", "text": "슬퍼", "lang": "ko"}}
    server_config._apply(again)            # 라운드트립 불변
    assert server_config.snapshot()["TTS_REF_AUDIO_OVERRIDES"] == again["TTS_REF_AUDIO_OVERRIDES"]


def test_apply_without_key_resets_overrides_to_empty(restore_config_after):
    server_config._apply({**server_config.snapshot(),
                          "TTS_REF_AUDIO_OVERRIDES": {"happy": {"path": "C:/h.wav"}}})
    data = server_config.snapshot()
    data.pop("TTS_REF_AUDIO_OVERRIDES")
    server_config._apply(data)
    assert server_config.TTS.REF_AUDIO_OVERRIDES == {}


def test_db_to_apply_maps_tts_ref_audio_column():
    assert server_config.DB_TO_APPLY["tts_ref_audio"] == "TTS_REF_AUDIO_OVERRIDES"


def test_reload_reads_tts_ref_audio_json_column(tmp_path, monkeypatch, restore_config_after):
    _seed_db(tmp_path, monkeypatch,
             tts_ref_audio=json.dumps({"angry": {"path": "C:/a.wav", "text": "화", "lang": "ko"}}))
    assert server_config.reload() is True
    assert server_config.TTS.REF_AUDIO_OVERRIDES == {
        "angry": {"path": "C:/a.wav", "text": "화", "lang": "ko"}}


def test_history_budget_at_the_shipped_slot_context():
    """자비스 턴의 히스토리 예산 = (CONTEXT − tools 추정) × HISTORY_BUDGET_RATIO.

    실측(스펙 부록 C.3): Qwen3.8은 자비스 프롬프트가 슬롯 10,240의 78%를 먹어 히스토리가
    1,851토큰(대화 6~10턴)까지 쪼그라들었다. 12,288 상향의 목적이 이 예산 회복이므로
    수치를 가드한다 — CONTEXT나 카탈로그 크기가 움직이면 여기서 먼저 걸린다."""
    import Core.jarvis as jt
    import Core.db.sql_schema as sql_schema

    def budget(context):
        tools_tokens = jt.estimate_tools_tokens(jt.build_tools({}), None)
        return int(max(512, context - tools_tokens) * server_config.LLM.HISTORY_BUDGET_RATIO)

    assert server_config.LLM.HISTORY_BUDGET_RATIO == 0.7
    before, after = budget(10240), budget(sql_schema.DEFAULT_SLOT_CONTEXT)
    assert before < 2000, "구 기본값에서 예산이 얇았다는 전제"
    # 2026-09-11: 자비스 도구가 89→93개로 늘어 12,288에서는 예산이 2,8xx로 떨어졌다. 가드를 내리는 대신
    # 슬롯 컨텍스트를 13,312로 올려(사용자 결정) 3,000 이상을 다시 확보한다 — 도구를 더 얹으면 여기서 먼저 걸린다.
    assert after >= 3000, "상향 뒤에는 3,000토큰 이상 확보돼야 한다"
    # +3072토큰(10,240 → 13,312) × 0.7 (int() 절사로 ±1 오차)
    assert abs((after - before) - 3072 * server_config.LLM.HISTORY_BUDGET_RATIO) <= 1


# ── 유저 프로필·캐릭터 특성 (2026-08-27) ─────────────────────────────────────

def test_user_profile_and_character_profile_roundtrip(restore_config_after):
    """유저 프로필 이관(2026-08-27) — USER_*·CHARACTER_PROFILE이 _apply/snapshot을 왕복한다."""
    import Core.runtime.server_config as sc
    data = sc.snapshot()
    data.update({"USER_NAME": "멜리사", "USER_GENDER": "여성", "USER_BIRTH": "1993-06-02",
                 "CHARACTER_PROFILE": {"traits": "다정하고 장난기 많음", "speech": "반말"}})
    sc._apply(data)
    snap = sc.snapshot()
    assert snap["USER_NAME"] == "멜리사"
    assert snap["USER_GENDER"] == "여성"
    assert snap["USER_BIRTH"] == "1993-06-02"
    assert snap["CHARACTER_PROFILE"] == {"traits": "다정하고 장난기 많음", "speech": "반말"}
    assert sc.LLM.LLM_USER_NAME == "멜리사"          # 프롬프트 소비 지점과 동기
    sc._apply(snap)
    assert sc.snapshot() == snap                     # 라운드트립 안정


def test_character_profile_parses_db_json_string(restore_config_after):
    """DB에는 JSON 문자열로 저장된다 — 문자열/깨진 JSON/비객체는 {}로 정규화."""
    import Core.runtime.server_config as sc
    base = sc.snapshot()
    base["CHARACTER_PROFILE"] = '{"traits": "츤데레"}'
    sc._apply(base)
    assert sc.snapshot()["CHARACTER_PROFILE"] == {"traits": "츤데레"}
    base["CHARACTER_PROFILE"] = "깨진 json"
    sc._apply(base)
    assert sc.snapshot()["CHARACTER_PROFILE"] == {}
    base["CHARACTER_PROFILE"] = "[1, 2]"    # JSON이지만 비객체 → {}
    sc._apply(base)
    assert sc.snapshot()["CHARACTER_PROFILE"] == {}
    base["CHARACTER_PROFILE"] = ""          # 빈 문자열 → {}
    sc._apply(base)
    assert sc.snapshot()["CHARACTER_PROFILE"] == {}


def test_chat_web_tools_flag_round_trip(restore_config_after):
    """'웹 검색 사용'(DB chat_web_tools) — 기본 켜짐, SQLite 0/1·UI bool·문자열 모두 정규화, 스냅샷에 노출."""
    server_config._apply({})
    assert server_config.LLM.CHAT_WEB_TOOLS is True
    for off in (0, False, "0", "false", "off"):
        server_config._apply({"CHAT_WEB_TOOLS": off})
        assert server_config.LLM.CHAT_WEB_TOOLS is False, f"입력 {off!r}"
    for on in (1, True, "1", "true"):
        server_config._apply({"CHAT_WEB_TOOLS": on})
        assert server_config.LLM.CHAT_WEB_TOOLS is True, f"입력 {on!r}"
    assert server_config.snapshot()["CHAT_WEB_TOOLS"] is True
    assert "COMMAND_SEARCH" not in server_config.snapshot()
    assert "command_search" not in server_config.DB_TO_APPLY
    assert server_config.DB_TO_APPLY["chat_web_tools"] == "CHAT_WEB_TOOLS"


def test_observe_budget_settings_reject_non_positive(restore_config_after):
    """0 이하·비정수는 기본값으로 — speak_max_per_hour=0은 영구 침묵이라 허용하지 않는다(스펙 §4-1)."""
    server_config._apply({"OBSERVE_SPEAK_COOLDOWN_SEC": 0, "OBSERVE_SPEAK_MAX_PER_HOUR": -3,
                          "OBSERVE_DYNAMIC_PASS_COUNT": "abc", "OBSERVE_DYNAMIC_COOLDOWN_SEC": None})
    assert server_config.LLM.OBSERVE_SPEAK_COOLDOWN_SEC == 180
    assert server_config.LLM.OBSERVE_SPEAK_MAX_PER_HOUR == 8
    assert server_config.LLM.OBSERVE_DYNAMIC_PASS_COUNT == 3
    assert server_config.LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC == 120


# ── 설정 한 칸이 깨져도 기동은 계속된다 (보고서 D5) ────────────────────────────
# reload()는 이 모듈 import 때 실행된다 — 적용 단계의 int('')가 ValueError를 올리면 import 자체가 실패해
# 관리 패널과 메인 서버가 둘 다 뜨지 않았다. 숫자로 못 읽는 값은 코드 기본값 + 경고로 바뀐다.

# _apply가 숫자로 읽는 키 전부(형변환 헬퍼 _as_int/_as_float + 정규화 헬퍼 _positive_int 등) —
# _apply({})의 값이 코드 기본값이다. CONTEXT는 변환 없이 그대로 담으므로 여기 없다.
_NUMERIC_KEYS = (
    "LLAMA_PORT", "TTS_PORT", "AUDIO_SERVER_PORT", "MAIN_SERVER_PORT", "GPU_LAYERS", "CPU_THREADS",
    "OBSERVE_HASH_THRESHOLD", "OBSERVE_TEMPERATURE", "FILTER_GPU_INDEX", "TTS_MODE", "TTS_GPU_INDEX",
    "ASR_ENABLED", "ASR_GPU_INDEX", "ASR_PORT",
    "API_CONTEXT_TOKENS", "API_PRICE_INPUT", "API_PRICE_OUTPUT", "API_PRICE_CACHE",
    "API_DAILY_TOKEN_BUDGET", "OBSERVE_API_CALLS_PER_HOUR", "OBSERVE_SPEAK_COOLDOWN_SEC",
    "OBSERVE_SPEAK_MAX_PER_HOUR", "OBSERVE_DYNAMIC_PASS_COUNT", "OBSERVE_DYNAMIC_COOLDOWN_SEC",
)


@contextlib.contextmanager
def _config_warnings():
    """system.server_config 로거에 핸들러를 직접 붙여 경고 메시지를 모은다(다른 테스트의 로거 설정과 무관하게)."""
    lg = logging.getLogger("system.server_config")
    records: list[logging.LogRecord] = []

    class _Catch(logging.Handler):
        def emit(self, record):
            records.append(record)

    handler = _Catch(level=logging.WARNING)
    lg.addHandler(handler)
    try:
        yield records
    finally:
        lg.removeHandler(handler)


@pytest.mark.parametrize("bad", ["", "abc", None])
def test_apply_unreadable_cpu_threads_falls_back_to_code_default(bad, restore_config_after):
    """실측 재현값 — _apply_llm_sampling({'CPU_THREADS': ''})가 ValueError를 올렸다. 이제 예외 없이 기본값 1."""
    server_config._apply({"CPU_THREADS": 7})
    server_config._apply({"CPU_THREADS": bad})
    assert server_config.LLM.CPU_THREADS == 1


@pytest.mark.parametrize("bad", ["", "abc"])
def test_apply_warns_about_the_unreadable_key(bad, restore_config_after):
    """값이 있는데 숫자로 못 읽으면 어떤 키·값을 기본값으로 바꿨는지 경고로 남긴다(None은 값 없음 — 조용히 기본값)."""
    with _config_warnings() as records:
        server_config._apply({"CPU_THREADS": bad})
    msgs = [r.getMessage() for r in records]
    assert any("CPU_THREADS" in m and repr(bad) in m for m in msgs), msgs

    with _config_warnings() as records:
        server_config._apply({"CPU_THREADS": None})
    assert records == []


def test_apply_survives_garbage_in_every_numeric_key(restore_config_after):
    """숫자 키 전부에 숫자가 아닌 값(문자열·리스트·inf·NaN)이 와도 예외 없이 각자 코드 기본값을 쓴다.
    inf는 실제로 들어올 수 있다 — SQLite는 숫자 칸의 '1e999'를 REAL inf로 담는다."""
    server_config._apply({})
    defaults = server_config.snapshot()
    for garbage in ("", "abc", [1], float("inf"), float("nan")):
        server_config._apply({key: garbage for key in _NUMERIC_KEYS})
        snap = server_config.snapshot()
        for key in _NUMERIC_KEYS:
            assert snap[key] == defaults[key], f"{key}={garbage!r} → {snap[key]!r}"


@pytest.mark.parametrize("bad", ["", "abc", None])
def test_reload_survives_non_numeric_cells_and_keeps_good_ones(tmp_path, monkeypatch,
                                                              restore_config_after, bad):
    """DB 한 칸이 깨져도 reload()는 True — 그 칸만 코드 기본값, 멀쩡한 칸은 DB 값 그대로."""
    _seed_db(tmp_path, monkeypatch, cpu_threads=bad, llm_gpu_layers=20, tts_port=bad,
             observe_temperature=bad, context_length=8192)
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 1
    assert server_config.PORTS.TTS_PORT == 4595
    assert server_config.LLM.OBSERVE_TEMPERATURE == 0.3
    assert server_config.LLM.GPU_LAYERS == 20
    assert server_config.LLM.CONTEXT == 8192


def test_reload_never_raises_and_keeps_previous_globals_on_unexpected_error(tmp_path, monkeypatch,
                                                                           restore_config_after):
    """적용 중 예상 밖 예외도 reload() 밖으로 새지 않는다 — False를 돌려주고, 반쯤 적용된 값을 남기지 않는다."""
    server_config._apply({"CPU_THREADS": 3, "GPU_LAYERS": 5})
    before = server_config.snapshot()
    _seed_db(tmp_path, monkeypatch, cpu_threads=9, llm_gpu_layers=20)

    def boom(data):
        raise RuntimeError("예상 밖 오류")

    # restore_config_after(실DB 재적용)가 대역을 보지 않게 대역은 이 블록 안에서만 건다
    with monkeypatch.context() as m:
        m.setattr(server_config, "_apply_tts", boom)
        assert server_config.reload() is False
    assert server_config.snapshot() == before
