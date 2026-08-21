# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_schema.py
# 서버가 요구하는 SQLite 테이블/컬럼 명세와 자동 등록(ensure_schema) 로직.
# DatabaseManager.connect()가 첫 연결 시 자동 호출한다 — 멱등이어야 한다.
# (MySQL 시절의 'SQL 테이블 등록' 버튼/원격 접속형 register_schema는 소멸)
# ──────────────────────────────────────────────────────────────────────────────

# ──────────────────────────────────────────────────────────────────────────────
# 기대 스키마 (소스 오브 트루스)
# 각 테이블의 CREATE TABLE 컬럼 정의는 이 columns 딕셔너리에서 그대로 생성한다
# (별도 DDL 문자열을 두지 않아 명세와 생성문이 어긋날 수 없다).
# 타임스탬프 컬럼은 전부 TEXT — SQLite CURRENT_TIMESTAMP는 UTC라 DB 기본값에
# 의존하지 않고 파이썬에서 로컬 시간 문자열(YYYY-MM-DD HH:MM:SS)을 명시 기록한다.
# ──────────────────────────────────────────────────────────────────────────────
EXPECTED_SCHEMA = {
    "logs": {
        "columns": {
            "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
            "user": "TEXT NOT NULL",
            "assistant": "TEXT NOT NULL",
            "emotion": "TEXT",
            "userTime": "TEXT",
            "assistantTime": "TEXT",
            "isFeedback": "INTEGER NOT NULL DEFAULT 0",
            "isLearning": "INTEGER NOT NULL DEFAULT 0",
            "feedbackData": "TEXT",
            "feedbackHint": "TEXT",
        },
    },
    "memoryState": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "window_start_log_id": "INTEGER DEFAULT 0",
            "summary": "TEXT",
            "last_summary_log_id": "INTEGER DEFAULT 0",
            "updated_at": "TEXT",
        },
    },
    "serverSettings": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "character_concept": "TEXT",
            "command_feedback": "TEXT",
            "command_search": "TEXT",
            "context_length": "INTEGER DEFAULT 1024",
            "cpu_threads": "INTEGER DEFAULT 1",
            "llm_cache_quant": "TEXT DEFAULT ''",
            "llm_gpu_index": "TEXT DEFAULT '0'",
            "llm_gpu_split": "TEXT DEFAULT ''",
            "llm_temperature": "REAL DEFAULT 0.8",
            "llm_top_k": "INTEGER DEFAULT 40",
            "llm_top_p": "REAL DEFAULT 0.9",
            "llm_min_p": "REAL DEFAULT 0.05",
            "llm_repetition_penalty": "REAL DEFAULT 1.05",
            "llm_presence_penalty": "REAL DEFAULT 0",
            "llm_frequency_penalty": "REAL DEFAULT 0",
            "tts_enable": "INTEGER DEFAULT 0",  # 0=끄기, 1=GPU 모드, 2=CPU 모드
            "tts_language": "TEXT DEFAULT 'ko'",
            "character_name": "TEXT",
            "llm_gpu_layers": "INTEGER DEFAULT -1",
            "memory_summary_enable": "INTEGER DEFAULT 1",
            "llm_location": "TEXT DEFAULT ''",
            "llm_model_file": "TEXT DEFAULT ''",
            "llm_mmproj_path": "TEXT DEFAULT ''",
            "llm_lora_path": "TEXT DEFAULT ''",
            "llm_stock_mode": "INTEGER DEFAULT 0",
            "llm_mtp_path": "TEXT DEFAULT ''",
            "llm_mtp_enabled": "INTEGER DEFAULT 0",
            "llm_swa_full": "INTEGER DEFAULT 0",
            "filter_use_gpu": "INTEGER DEFAULT 0",
            "tts_gpu_index": "INTEGER DEFAULT -1",
            "filter_gpu_index": "INTEGER DEFAULT -1",
            # 설정 SQLite 단일화(2026-08-07): config.json에만 있던 값들.
            # DDL DEFAULT는 server_config의 코드 기본값과 일치해야 한다
            # (신규 설치 시드 행 = 코드 기본값).
            "gpu_devices": "TEXT DEFAULT ''",  # GPU 검증용 목록 (JSON 배열 문자열)
            "llama_host": "TEXT DEFAULT '127.0.0.1'",
            "llama_port": "INTEGER DEFAULT 3982",
            "tts_host": "TEXT DEFAULT '127.0.0.1'",
            "tts_port": "INTEGER DEFAULT 4595",
            "audio_server_host": "TEXT DEFAULT '0.0.0.0'",
            "audio_server_port": "INTEGER DEFAULT 3546",
            "main_server_host": "TEXT DEFAULT '0.0.0.0'",
            "main_server_port": "INTEGER DEFAULT 3545",
            "observe_hash_threshold": "INTEGER DEFAULT 10",
            "observe_temperature": "REAL DEFAULT 0.3",
            # ASR(음성인식, Qwen3-ASR llama-server Vulkan 상시 인스턴스) 설정
            "asr_enabled": "INTEGER NOT NULL DEFAULT 0",
            "asr_model": "TEXT NOT NULL DEFAULT '0.6b'",
            "asr_gpu_index": "INTEGER NOT NULL DEFAULT -1",
            "asr_port": "INTEGER NOT NULL DEFAULT 3983",
            # TTS 감정별 참조 음성 덮어쓰기 (JSON 객체 문자열, 2026-08-20) — '{}' = 전부 기본값
            "tts_ref_audio": "TEXT DEFAULT '{}'",
        },
    },
}

# 기본 행(id=1) 시드 — 멱등(INSERT OR IGNORE). ensure_schema()가 매번 실행한다.
_SEED_SQL = (
    "INSERT OR IGNORE INTO serverSettings (id) VALUES (1)",
    "INSERT OR IGNORE INTO memoryState "
    "(id, window_start_log_id, summary, last_summary_log_id) VALUES (1, 0, '', 0)",
)


def ensure_schema(conn) -> dict:
    """열린 sqlite3 연결에 기대 스키마를 보장한다 (멱등).

    - 없는 테이블은 CREATE TABLE (컬럼 정의는 EXPECTED_SCHEMA에서 생성)
    - 있는 테이블은 PRAGMA table_info로 실제 컬럼을 조회해 빠진 컬럼만 ADD COLUMN
    - 기본 행(id=1)은 INSERT OR IGNORE로 시드
    마지막에 commit까지 수행한다.

    Returns:
        dict: {"created": [테이블...], "added": {테이블: [컬럼...]}}
    """
    report = {"created": [], "added": {}}

    for table, spec in EXPECTED_SCHEMA.items():
        exists = conn.execute(
            "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = ?",
            (table,),
        ).fetchone()

        if exists is None:
            col_defs = [f"{name} {ddl}" for name, ddl in spec["columns"].items()]
            conn.execute(f"CREATE TABLE {table} (\n  " + ",\n  ".join(col_defs) + "\n)")
            report["created"].append(table)
        else:
            existing = {row[1] for row in conn.execute(f"PRAGMA table_info({table})")}
            missing = [name for name in spec["columns"] if name not in existing]
            for name in missing:
                conn.execute(f"ALTER TABLE {table} ADD COLUMN {name} {spec['columns'][name]}")
            if missing:
                report["added"][table] = missing

    for seed in _SEED_SQL:
        conn.execute(seed)

    conn.commit()
    return report
