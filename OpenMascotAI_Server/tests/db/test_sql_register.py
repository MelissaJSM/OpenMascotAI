# ──────────────────────────────────────────────────────────────────────────────
# tests/test_sql_register.py
# SQLite 스키마 자동 등록(ensure_schema) 테스트 — 실DB(tmp_path 파일)로 검증.
#
# 목적: 서버가 첫 연결 시 필요한 모든 테이블(logs/memoryState/serverSettings)과
# 컬럼을 스스로 보장한다(멱등). MySQL 시절의 'SQL 테이블 등록' 버튼 개념은
# 소멸했다 — 스키마 등록은 DatabaseManager.connect()가 자동 수행한다.
# ──────────────────────────────────────────────────────────────────────────────
import inspect
import sqlite3
import threading
import time

import pytest

import Core.db.sql_schema as sql_schema
from Core.db.sql_schema import EXPECTED_SCHEMA, ensure_schema


def _cols(conn, table):
    return {r[1] for r in conn.execute(f"PRAGMA table_info({table})")}


def _full_columns(table):
    """기대 스키마상 해당 테이블의 전체 컬럼 목록(id 포함)."""
    return set(EXPECTED_SCHEMA[table]["columns"])


# ── ensure_schema: 생성/멱등/보강/시드 ───────────────────────────────────────

def test_ensure_schema_creates_all_tables(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    report = ensure_schema(conn)
    assert set(report["created"]) == {"logs", "memoryState", "serverSettings", "speakerProfile",
                                      "memoryFacts", "memoryFactSources", "apiUsage", "characterProfiles",
                                      "sessions"}
    for table in EXPECTED_SCHEMA:
        assert _cols(conn, table) == set(EXPECTED_SCHEMA[table]["columns"])


def test_ensure_schema_idempotent(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    report = ensure_schema(conn)
    assert report["created"] == [] and report["added"] == {}


def test_ensure_schema_adds_missing_column(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE logs RENAME TO logs_old")
    conn.execute(
        "CREATE TABLE logs (id INTEGER PRIMARY KEY AUTOINCREMENT, "
        "user TEXT NOT NULL, assistant TEXT NOT NULL)"
    )
    report = ensure_schema(conn)
    assert "emotion" in report["added"]["logs"]
    # 보강 후 전체 컬럼이 기대 스키마와 일치해야 한다
    assert _cols(conn, "logs") == _full_columns("logs")


def test_ensure_schema_adds_backend_columns_with_defaults(tmp_path):
    """CUDA 백엔드 이전의 구형 DB — llm_backend/llm_split_mode가 기본값으로 채워져야 한다.

    NOT NULL DEFAULT로 추가되므로 기존 id=1 행도 auto/layer를 읽어야 하고,
    그래야 업그레이드 직후 첫 기동이 기존과 같은 Vulkan·레이어 동작을 유지한다.
    """
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE serverSettings RENAME TO serverSettings_old")
    conn.execute("CREATE TABLE serverSettings (id INTEGER PRIMARY KEY CHECK (id = 1))")
    conn.execute("INSERT INTO serverSettings (id) VALUES (1)")

    report = ensure_schema(conn)

    assert "llm_backend" in report["added"]["serverSettings"]
    assert "llm_split_mode" in report["added"]["serverSettings"]
    row = conn.execute("SELECT llm_backend, llm_split_mode FROM serverSettings "
                       "WHERE id = 1").fetchone()
    assert row == ("auto", "layer")
    assert _cols(conn, "serverSettings") == _full_columns("serverSettings")


def test_ensure_schema_drops_removed_columns(tmp_path):
    """소멸 컬럼(REMOVED_COLUMNS)은 기존 DB에서 DROP COLUMN으로 정리된다(멱등)."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    # 피드백 기능 시절의 컬럼을 가진 구버전 DB를 흉내낸다
    conn.execute("ALTER TABLE logs ADD COLUMN isFeedback INTEGER NOT NULL DEFAULT 0")
    conn.execute("ALTER TABLE logs ADD COLUMN feedbackData TEXT")
    conn.execute("ALTER TABLE serverSettings ADD COLUMN command_feedback TEXT")
    conn.execute("ALTER TABLE serverSettings ADD COLUMN command_search TEXT")   # 검색분류 라우터 시절
    conn.execute("ALTER TABLE serverSettings ADD COLUMN llm_stock_mode INTEGER DEFAULT 0")
    report = ensure_schema(conn)
    assert set(report["dropped"]["logs"]) == {"isFeedback", "feedbackData"}
    assert set(report["dropped"]["serverSettings"]) == {"command_feedback", "command_search", "llm_stock_mode"}
    assert _cols(conn, "logs") == _full_columns("logs")
    assert _cols(conn, "serverSettings") == _full_columns("serverSettings")
    # 재실행 시 더 떨어질 것이 없어야 한다
    assert ensure_schema(conn)["dropped"] == {}


def test_stock_mode_on_clears_lora_path_before_column_drop(tmp_path):
    """순정=1이던 구버전 DB는 컬럼을 떨어뜨리기 전에 LoRA 경로부터 비워야
    업그레이드 뒤 뜻이 보존된다(안 그러면 순정 사용자가 LoRA를 다시 물게 된다)."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE serverSettings ADD COLUMN llm_stock_mode INTEGER DEFAULT 0")
    conn.execute("UPDATE serverSettings SET llm_stock_mode = 1, "
                 "llm_lora_path = 'C:/m/lucia.lora.gguf' WHERE id = 1")
    report = ensure_schema(conn)
    row = conn.execute("SELECT llm_lora_path FROM serverSettings WHERE id = 1").fetchone()
    assert row[0] == ""
    assert "llm_stock_mode" not in _cols(conn, "serverSettings")
    assert "순정 모드 → LoRA 경로 비움" in report["migrated"]     # DB 탭 결과에 보고된다


def test_stock_mode_off_preserves_lora_path_on_column_drop(tmp_path):
    """순정=0이던 DB는 LoRA 경로가 그대로 보존돼야 한다(꺼짐이므로 값을 건드릴 이유가 없다)."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE serverSettings ADD COLUMN llm_stock_mode INTEGER DEFAULT 0")
    conn.execute("UPDATE serverSettings SET llm_stock_mode = 0, "
                 "llm_lora_path = 'C:/m/lucia.lora.gguf' WHERE id = 1")
    ensure_schema(conn)
    row = conn.execute("SELECT llm_lora_path FROM serverSettings WHERE id = 1").fetchone()
    assert row[0] == "C:/m/lucia.lora.gguf"
    assert "llm_stock_mode" not in _cols(conn, "serverSettings")


def test_ensure_schema_seeds_default_rows(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    assert conn.execute("SELECT COUNT(*) FROM serverSettings WHERE id=1").fetchone()[0] == 1
    assert conn.execute("SELECT COUNT(*) FROM memoryState WHERE id=1").fetchone()[0] == 1
    assert conn.execute("SELECT COUNT(*) FROM speakerProfile WHERE id=1").fetchone()[0] == 1


def test_ensure_schema_seed_does_not_duplicate_or_overwrite(tmp_path):
    """기본 행 시드는 INSERT OR IGNORE — 재실행해도 기존 값이 보존돼야 한다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("UPDATE memoryState SET last_fact_log_id=3 WHERE id=1")
    conn.commit()
    ensure_schema(conn)
    assert conn.execute("SELECT COUNT(*) FROM memoryState").fetchone()[0] == 1
    assert conn.execute("SELECT last_fact_log_id FROM memoryState WHERE id=1").fetchone()[0] == 3


# ── 기대 스키마 명세 가드 (EXPECTED_SCHEMA 딕셔너리 직접 검사) ────────────────

def test_expected_schema_covers_all_code_columns():
    """save_command/fetch가 쓰는 serverSettings 컬럼이 기대 스키마에 빠짐없이 있어야 한다."""
    expected = _full_columns("serverSettings")
    required = {
        "id", "memory_enable", "character_concept", "character_name",
        "chat_web_tools", "llm_location", "llm_model_file",
        "context_length", "tts_enable", "cpu_threads",
        "llm_cache_quant", "llm_gpu_index", "llm_gpu_split",
        "llm_mmproj_path", "llm_lora_path",
        "llm_mtp_path", "llm_mtp_enabled", "llm_swa_full",
        "llm_backend", "llm_split_mode",
        "llm_gpu_layers", "llm_temperature", "llm_top_k", "llm_top_p", "llm_min_p",
        "llm_repetition_penalty", "llm_presence_penalty", "llm_frequency_penalty",
        "tts_language",
        "filter_use_gpu", "tts_gpu_index", "filter_gpu_index",
        # 설정 SQLite 단일화(2026-08-07): config.json에만 있던 값들
        "gpu_devices",
        "llama_host", "llama_port", "tts_host", "tts_port",
        "audio_server_host", "audio_server_port",
        "main_server_host", "main_server_port",
        "observe_hash_threshold", "observe_temperature",
        "observe_speak_cooldown_sec", "observe_speak_max_per_hour",
        "observe_dynamic_pass_count", "observe_dynamic_cooldown_sec",
        # 유저 프로필 이관 + 컨셉 생성 재료 (2026-08-27)
        "user_name", "user_gender", "user_birth", "character_profile",
    }
    assert required <= expected, f"누락: {required - expected}"
    # 제거된 컬럼이 신규 DB에 다시 생기지 않아야 한다
    # (ONNX 전환 + llm_tensor_parallel: Vulkan은 row 분할 미지원이라 기능 자체 제거)
    removed = {
        "llm_tensor_parallel",
        "gpu_tts", "tts_batch_size", "tts_parallel_infer", "tts_split_bucket",
        "tts_seed", "tts_top_k", "tts_top_p", "tts_temperature",
        "tts_repetition_penalty", "tts_speed_factor", "gpu_filter",
        "emotion_location", "emotion_model_file", "router_location", "router_model_file",
        "tts_text_split_method",
        # 피드백 기능 제거(2026-08-27)
        "command_feedback",
        # 검색분류 라우터 퇴역(2026-09-02) — 자동 RAG 검색 지시어
        "command_search",
        # 순정 모드 제거(2026-09-02) — LoRA 드롭다운 "(없음)"으로 흡수
        "llm_stock_mode",
    }
    assert not (removed & expected), f"제거 대상 컬럼이 스키마에 남아있음: {removed & expected}"

    # logs: 서버가 읽고 쓰는 컬럼 전부 (피드백 컬럼 4종은 기능 제거로 소멸)
    #       + toolTurn(자비스 턴의 도구 왕복 JSON, 스펙 2026-09-24 jarvis-history-replay §3)
    #       + sessionId(대화 세션, 스펙 2026-10-08 chat-sessions §3)
    assert _full_columns("logs") == {
        "id", "user", "assistant", "emotion", "userTime", "assistantTime", "toolTurn", "sessionId",
    }

    # memoryState: 사실 추출 워터마크(2026-09-03, 롤링 요약 컬럼은 소멸)
    #              + 사용자가 직접 남긴 기억 user_note(스펙 2026-09-03 user-note)
    #              + 현재 세션 포인터(스펙 2026-10-08 chat-sessions §3 — 윈도우 경계는 sessions 표로 옮겨 소멸)
    assert _full_columns("memoryState") == {
        "id", "last_fact_log_id", "user_note", "updated_at", "current_session_id",
    }


def test_expected_schema_uses_sqlite_types():
    """MySQL 방언(VARCHAR/TINYINT/FLOAT/AUTO_INCREMENT)이 남아있으면 안 된다."""
    for table, spec in EXPECTED_SCHEMA.items():
        for name, ddl in spec["columns"].items():
            up = ddl.upper()
            for banned in ("VARCHAR", "TINYINT", "FLOAT", "AUTO_INCREMENT", "ON UPDATE"):
                assert banned not in up, f"{table}.{name}: SQLite 비호환 DDL — {ddl}"


def test_expected_schema_has_mtp_columns():
    """MTP 설정 영속화 컬럼 — LoRA 컬럼(llm_lora_path)과 동일 패턴."""
    cols = EXPECTED_SCHEMA["serverSettings"]["columns"]
    assert cols["llm_mtp_path"] == "TEXT DEFAULT ''"
    assert cols["llm_mtp_enabled"] == "INTEGER DEFAULT 0"


def test_expected_schema_has_swa_full_column():
    """--swa-full 토글 영속화 컬럼 — llm_mtp_enabled와 동일 패턴(INTEGER 0/1, 기본 꺼짐)."""
    assert EXPECTED_SCHEMA["serverSettings"]["columns"]["llm_swa_full"] == "INTEGER DEFAULT 0"


def test_expected_schema_has_backend_columns():
    """CUDA 백엔드 스펙(2026-09-07): llm_backend(auto/vulkan/cuda)·llm_split_mode(layer/row) 영속화 컬럼."""
    cols = EXPECTED_SCHEMA["serverSettings"]["columns"]
    assert cols["llm_backend"] == "TEXT NOT NULL DEFAULT 'auto'"
    assert cols["llm_split_mode"] == "TEXT NOT NULL DEFAULT 'layer'"


def test_expected_schema_settings_unification_column_defaults():
    """설정 단일화 신규 컬럼의 DDL DEFAULT는 코드 기본값과 일치해야 한다
    (신규 설치 시드 행이 곧 코드 기본값이 되도록 — server_config._apply 기본값 참조)."""
    cols = EXPECTED_SCHEMA["serverSettings"]["columns"]
    assert cols["gpu_devices"] == "TEXT DEFAULT ''"
    assert cols["llama_host"] == "TEXT DEFAULT '127.0.0.1'"
    assert cols["llama_port"] == "INTEGER DEFAULT 3982"
    assert cols["tts_host"] == "TEXT DEFAULT '127.0.0.1'"
    assert cols["tts_port"] == "INTEGER DEFAULT 4595"
    # 보안 S2 2단계(a): 새 DB는 이 컴퓨터에서만 받는다 — 기존 DB 행의 값은 그대로다
    assert cols["audio_server_host"] == "TEXT DEFAULT '127.0.0.1'"
    assert cols["audio_server_port"] == "INTEGER DEFAULT 3546"
    assert cols["main_server_host"] == "TEXT DEFAULT '127.0.0.1'"
    assert cols["main_server_port"] == "INTEGER DEFAULT 3545"
    assert cols["observe_hash_threshold"] == "INTEGER DEFAULT 10"
    assert cols["observe_temperature"] == "REAL DEFAULT 0.3"
    assert cols["observe_speak_cooldown_sec"] == "INTEGER DEFAULT 180"
    assert cols["observe_speak_max_per_hour"] == "INTEGER DEFAULT 8"
    assert cols["observe_dynamic_pass_count"] == "INTEGER DEFAULT 3"
    assert cols["observe_dynamic_cooldown_sec"] == "INTEGER DEFAULT 120"


def test_register_schema_and_insert_default_sql_are_removed():
    """MySQL 전용 경로(원격 접속형 register_schema, 기본값 INSERT 상수)는 삭제됐다."""
    import Core.db.sql_schema as sql_schema
    assert not hasattr(sql_schema, "register_schema")
    assert not hasattr(sql_schema, "INSERT_DEFAULT_SERVER_SETTINGS_SQL")


# ── 값 마이그레이션 (PRAGMA user_version) ────────────────────────────────────

def test_slot_context_default_is_in_sync_with_code_default(restore_config_after):
    """DDL DEFAULT = server_config 코드 기본값 = 마이그레이션 목표값 (세 곳이 어긋나면 안 된다).

    _apply({})는 DB에 값이 없을 때의 코드 기본값 경로다 — 실 DB의 사용자 값과 무관하게
    "신규 설치 시드 행 = 코드 기본값" 계약만 본다."""
    import Core.db.sql_schema as sql_schema
    import Core.runtime.server_config as server_config
    assert sql_schema.DEFAULT_SLOT_CONTEXT == 13312
    assert (EXPECTED_SCHEMA["serverSettings"]["columns"]["context_length"]
            == f"INTEGER DEFAULT {sql_schema.DEFAULT_SLOT_CONTEXT}")
    server_config._apply({})
    assert server_config.LLM.CONTEXT == sql_schema.DEFAULT_SLOT_CONTEXT


def _user_version(conn) -> int:
    return int(conn.execute("PRAGMA user_version").fetchone()[0])


def _context(conn) -> int:
    return conn.execute("SELECT context_length FROM serverSettings WHERE id = 1").fetchone()[0]


def test_new_db_gets_the_new_context_default_and_current_version(tmp_path):
    import Core.db.sql_schema as sql_schema
    conn = sqlite3.connect(tmp_path / "t.db")
    report = ensure_schema(conn)
    assert _context(conn) == sql_schema.DEFAULT_SLOT_CONTEXT
    assert _user_version(conn) == sql_schema.SCHEMA_VERSION
    assert report["migrated"] == []      # 새 DB에서는 잡을 행이 없다(WHERE 불일치)


def test_existing_install_is_migrated_from_the_legacy_slot_context(tmp_path):
    """기존 사용자가 웹 UI를 손대지 않아도 새 기본값을 받아야 한다 (10240 → 12288 → 13312, 한 번의 ensure_schema에서 연쇄)."""
    import Core.db.sql_schema as sql_schema
    path = tmp_path / "t.db"
    conn = sqlite3.connect(path)
    ensure_schema(conn)
    # 마이그레이션 이전 상태 재현 — 구 값 + user_version 0
    conn.execute("UPDATE serverSettings SET context_length = ? WHERE id = 1",
                 (sql_schema.LEGACY_SLOT_CONTEXT,))
    conn.execute("PRAGMA user_version = 0")
    conn.commit()

    report = ensure_schema(conn)
    assert _context(conn) == sql_schema.DEFAULT_SLOT_CONTEXT
    assert _user_version(conn) == sql_schema.SCHEMA_VERSION
    assert len(report["migrated"]) == 2, "10240 사용자는 1(→12288)·2(→13312) 둘 다 적용"
    conn.close()


def test_previous_default_user_is_migrated_to_13312(tmp_path):
    """2026-08-27~09-11 사이에 설치해 12,288을 받은 사용자 — 마이그레이션 2만 적용."""
    import Core.db.sql_schema as sql_schema
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET context_length = ? WHERE id = 1",
                 (sql_schema.PREV_SLOT_CONTEXT,))
    conn.execute("PRAGMA user_version = 1")
    conn.commit()

    report = ensure_schema(conn)
    assert _context(conn) == sql_schema.DEFAULT_SLOT_CONTEXT == 13312
    assert _user_version(conn) == sql_schema.SCHEMA_VERSION == 2
    assert len(report["migrated"]) == 1
    conn.close()


def test_value_migration_runs_exactly_once(tmp_path):
    """사용자가 나중에 UI에서 구 값으로 되돌리면 그 선택을 존중한다 (재기동에 다시 안 덮는다)."""
    import Core.db.sql_schema as sql_schema
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET context_length = ? WHERE id = 1",
                 (sql_schema.LEGACY_SLOT_CONTEXT,))
    conn.commit()

    report = ensure_schema(conn)
    assert report["migrated"] == []
    assert _context(conn) == sql_schema.LEGACY_SLOT_CONTEXT


def test_value_migration_leaves_other_custom_values_alone(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET context_length = 4096 WHERE id = 1")
    conn.execute("PRAGMA user_version = 0")
    conn.commit()

    ensure_schema(conn)
    assert _context(conn) == 4096, "직접 고른 값은 건드리지 않는다"


def test_value_migrations_are_versioned_in_order():
    import Core.db.sql_schema as sql_schema
    versions = [m[0] for m in sql_schema.VALUE_MIGRATIONS]
    assert versions == sorted(versions) == list(range(1, len(versions) + 1))
    assert sql_schema.SCHEMA_VERSION == versions[-1]


def test_memory_summary_enable_is_copied_to_memory_enable_before_drop(tmp_path):
    """구버전 컬럼 memory_summary_enable의 값(0)은 새 컬럼 memory_enable로 옮겨진 뒤 떨어져야 한다.

    실제 업그레이드 순서를 흉내낸다: memory_enable이 아직 없는(=구버전) DB에
    memory_summary_enable만 있는 상태 → ensure_schema가 ADD COLUMN memory_enable
    한 뒤에야 값을 옮길 수 있다(순서가 바뀌면 UPDATE가 대상 컬럼을 못 찾아 실패한다).
    """
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE serverSettings DROP COLUMN memory_enable")
    conn.execute("ALTER TABLE serverSettings ADD COLUMN memory_summary_enable INTEGER DEFAULT 1")
    conn.execute("UPDATE serverSettings SET memory_summary_enable = 0 WHERE id = 1")
    report = ensure_schema(conn)
    row = conn.execute("SELECT memory_enable FROM serverSettings WHERE id = 1").fetchone()
    assert row[0] == 0
    assert "memory_summary_enable" not in _cols(conn, "serverSettings")
    assert "memory_summary_enable → memory_enable" in report["migrated"]
    # ADD COLUMN(memory_enable)이 UPDATE보다 먼저 실행돼야만 값 이전이 성립한다
    assert report["added"]["serverSettings"] == ["memory_enable"]


def test_memory_summary_enable_null_defaults_memory_enable_to_on(tmp_path):
    """구버전 컬럼 값이 NULL이면(비정상 DB) memory_enable은 기본값 켜짐(1)이 된다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE serverSettings DROP COLUMN memory_enable")
    conn.execute("ALTER TABLE serverSettings ADD COLUMN memory_summary_enable INTEGER DEFAULT 1")
    conn.execute("UPDATE serverSettings SET memory_summary_enable = NULL WHERE id = 1")
    report = ensure_schema(conn)
    row = conn.execute("SELECT memory_enable FROM serverSettings WHERE id = 1").fetchone()
    assert row[0] == 1
    assert "memory_summary_enable" not in _cols(conn, "serverSettings")
    assert "memory_summary_enable → memory_enable" in report["migrated"]


# ── 기억 개편(2026-09-03): 구버전 롤링 요약 → memoryFacts 이관 ─────────────────

def test_legacy_summary_bullets_are_moved_to_facts_before_column_drop(tmp_path):
    """구버전 memoryState.summary의 불릿은 사실(출처 없음·extracted)로 옮긴 뒤 컬럼을 떨어뜨린다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    conn.execute("ALTER TABLE memoryState ADD COLUMN last_summary_log_id INTEGER DEFAULT 0")
    conn.execute("UPDATE memoryState SET summary = '- 사용자는 서울에 산다\n잡담 줄\n- 생일은 6월\n-  ' WHERE id = 1")
    report = ensure_schema(conn)
    rows = conn.execute("SELECT content, category, origin FROM memoryFacts ORDER BY id").fetchall()
    assert rows == [("사용자는 서울에 산다", "other", "extracted"), ("생일은 6월", "other", "extracted")]
    assert conn.execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 0
    cols = _cols(conn, "memoryState")
    assert "summary" not in cols and "last_summary_log_id" not in cols
    assert "롤링 요약 2건 → 기억 항목" in report["migrated"]
    assert ensure_schema(conn)["migrated"] == []       # 1회만


def test_empty_legacy_summary_migrates_nothing(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    report = ensure_schema(conn)
    assert conn.execute("SELECT COUNT(*) FROM memoryFacts").fetchone()[0] == 0
    assert report["migrated"] == []


def test_legacy_summary_accepts_crlf_and_indented_bullets(tmp_path):
    """CRLF 줄바꿈과 들여쓴 불릿도 줄 단위 strip으로 그대로 받는다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    conn.execute("UPDATE memoryState SET summary = ? WHERE id = 1", ("- a\r\n  - c\r\n- b",))
    report = ensure_schema(conn)
    rows = [r[0] for r in conn.execute("SELECT content FROM memoryFacts ORDER BY id")]
    assert rows == ["a", "c", "b"]
    assert "롤링 요약 3건 → 기억 항목" in report["migrated"]


def test_legacy_summary_bullet_is_capped_at_fact_max_chars(tmp_path):
    """긴 불릿은 _LEGACY_BULLET_MAX_CHARS(=MEMORY_FACT_MAX_CHARS 120)로 잘린다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    conn.execute("UPDATE memoryState SET summary = ? WHERE id = 1", ("- " + "가" * 200,))
    ensure_schema(conn)
    content = conn.execute("SELECT content FROM memoryFacts").fetchone()[0]
    assert sql_schema._LEGACY_BULLET_MAX_CHARS == 120
    assert content == "가" * 120


def test_legacy_summary_without_state_row_migrates_nothing(tmp_path):
    """id=1 행이 없는 memoryState(summary 컬럼만 있음) — 이관 0건·예외 없음, 시드가 행을 되살린다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    conn.execute("DELETE FROM memoryState")
    conn.commit()
    report = ensure_schema(conn)
    assert conn.execute("SELECT COUNT(*) FROM memoryFacts").fetchone()[0] == 0
    assert report["migrated"] == []
    assert "summary" not in _cols(conn, "memoryState")
    assert conn.execute("SELECT COUNT(*) FROM memoryState WHERE id = 1").fetchone()[0] == 1


def test_ensure_schema_is_atomic_summary_survives_failed_migration(tmp_path, monkeypatch):
    """이관 중 예외가 나면 summary DROP까지 한 트랜잭션으로 되돌아가야 한다(요약 소실 방지).

    호출자(DatabaseManager.connect)는 예외 시 연결을 버리므로 여기서는 rollback을 직접 수행한다.
    """
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    conn.execute("UPDATE memoryState SET summary = '- 사용자는 서울에 산다' WHERE id = 1")
    conn.commit()

    def boom(conn, summary):
        raise RuntimeError("이관 실패")

    monkeypatch.setattr(sql_schema, "_migrate_summary_bullets", boom)
    with pytest.raises(RuntimeError):
        ensure_schema(conn)
    conn.rollback()

    assert "summary" in _cols(conn, "memoryState")
    assert conn.execute("SELECT summary FROM memoryState WHERE id = 1").fetchone()[0] == "- 사용자는 서울에 산다"
    assert conn.execute("SELECT COUNT(*) FROM memoryFacts").fetchone()[0] == 0
    # 되돌린 뒤 정상 실행하면 이관·DROP이 그대로 이루어진다
    monkeypatch.undo()
    report = ensure_schema(conn)
    assert "롤링 요약 1건 → 기억 항목" in report["migrated"]
    assert "summary" not in _cols(conn, "memoryState")


def test_ensure_schema_user_version_is_written_inside_transaction(tmp_path):
    """PRAGMA user_version은 BEGIN 이후에도 동작해 commit 시 함께 굳는다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    assert not conn.in_transaction
    assert conn.execute("PRAGMA user_version").fetchone()[0] == sql_schema.SCHEMA_VERSION


def test_ensure_schema_opens_transaction_with_begin_immediate():
    """DEFERRED는 WAL에서 읽기→쓰기 승급 시 BUSY_SNAPSHOT 즉시 실패 — 소스가 IMMEDIATE를 써야 한다."""
    src = inspect.getsource(sql_schema.ensure_schema)
    assert 'conn.execute("BEGIN IMMEDIATE")' in src
    assert 'conn.execute("BEGIN")' not in src


def test_ensure_schema_waits_for_other_writer_instead_of_failing(tmp_path):
    """WAL에서 다른 연결이 쓰기 잠금을 쥔 동안 ensure_schema는 busy_timeout으로 기다렸다가 성공해야 한다.

    (DEFERRED BEGIN이었다면 시드 INSERT 시점에 'database is locked'로 즉시 실패하는 회귀 케이스)
    """
    path = tmp_path / "t.db"
    setup = sqlite3.connect(path)
    setup.execute("PRAGMA journal_mode=WAL")
    ensure_schema(setup)
    setup.close()

    writer = sqlite3.connect(path, timeout=5.0, check_same_thread=False)
    writer.execute("PRAGMA journal_mode=WAL")
    writer.execute("BEGIN IMMEDIATE")
    writer.execute("UPDATE memoryState SET last_fact_log_id = 42 WHERE id = 1")

    def release_later():
        time.sleep(0.5)
        writer.commit()

    t = threading.Thread(target=release_later, daemon=True)
    t.start()

    conn = sqlite3.connect(path, timeout=5.0)
    conn.execute("PRAGMA journal_mode=WAL")
    started = time.monotonic()
    report = ensure_schema(conn)          # 예외 없이 대기 후 성공
    elapsed = time.monotonic() - started
    t.join()

    assert elapsed >= 0.3                  # 실제로 잠금을 기다렸다
    assert not conn.in_transaction
    assert report["created"] == [] and report["added"] == {}
    assert conn.execute("SELECT last_fact_log_id FROM memoryState WHERE id = 1").fetchone()[0] == 42
    assert ensure_schema(conn)["migrated"] == []   # 멱등
    writer.close()
    conn.close()
