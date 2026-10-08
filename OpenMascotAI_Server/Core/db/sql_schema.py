# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_schema.py
# 서버가 요구하는 SQLite 테이블/컬럼 명세와 자동 등록(ensure_schema) 로직.
# DatabaseManager.connect()가 첫 연결 시 자동 호출한다 — 멱등이어야 한다.
# (MySQL 시절의 'SQL 테이블 등록' 버튼/원격 접속형 register_schema는 소멸)
# EN: Source of truth for the SQLite schema (EXPECTED_SCHEMA) plus ensure_schema(), which creates
#     missing tables/columns, drops retired columns, seeds singleton rows and runs one-shot value
#     migrations; it also runs the session migration (_migrate_sessions). Called once per DB path by DatabaseManager.connect().
# ──────────────────────────────────────────────────────────────────────────────
import re
from datetime import datetime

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
            # 자비스 턴의 도구 왕복(assistant tool_calls·tool 결과·마무리 본문) JSON — 다음 자비스 턴 히스토리에
            # 학습 데이터와 같은 구조로 되살린다(Core/memory/tool_turn.py, 스펙 2026-09-24 jarvis-history-replay).
            # 도구를 부르지 않은 턴·관찰·알림 행은 NULL. 로그 창 계약(get_log·query_logs)에는 싣지 않는다.
            "toolTurn": "TEXT",
            # 대화 세션(스펙 2026-10-08 chat-sessions §3) — 모든 행이 세션 하나에 속한다(이관 뒤 NULL 없음). 기록 시점의 현재
            # 세션 또는 턴이 시작 때 받은 세션(record_log session_id).
            "sessionId": "INTEGER",
        },
    },
    "memoryState": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "last_fact_log_id": "INTEGER DEFAULT 0",   # 사실 추출 워터마크 — 이 id까지 추출 검토 완료(2026-09-03)
            "user_note": "TEXT DEFAULT ''",   # 사용자가 직접 남긴 기억(스펙 2026-09-03 user-note) — 로그·사실 삭제와 무관
            "updated_at": "TEXT",
            # 지금 열려 있는 대화 세션(스펙 2026-10-08 chat-sessions §3-2) — 서버 전역 하나(기기 한 번에 하나 전제).
            # 대화 맥락 경계(window_start_log_id)는 세션마다 하나씩 sessions 표로 옮겼다.
            "current_session_id": "INTEGER DEFAULT 0",
        },
    },
    # 대화 세션(스펙 2026-10-08 chat-sessions §3-1) — 로그 창 왼쪽 목록의 한 줄. title은 비어 있으면 첫 사용자 말로 자동
    # (insert_log title_hint), updated_at은 마지막 로그 기록 때(목록 정렬 기준), window_start_log_id는 그 세션의 대화 맥락 경계.
    "sessions": {
        "columns": {
            "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
            "title": "TEXT NOT NULL DEFAULT ''",
            "created_at": "TEXT",
            "updated_at": "TEXT",
            "window_start_log_id": "INTEGER NOT NULL DEFAULT 0",
        },
    },
    "serverSettings": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "character_concept": "TEXT",
            "context_length": "INTEGER DEFAULT 13312",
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
            "memory_enable": "INTEGER DEFAULT 1",
            # 일반 채팅 웹 도구(web_search·read_webpage) 사용 — 라우터 삭제 커밋(2026-09-02)에서
            # 환경변수 CHAT_WEB_TOOLS를 대체. 1=모델이 스스로 검색, 0=도구 없는 순수 대화.
            "chat_web_tools": "INTEGER DEFAULT 1",
            # LLM API 모드(2026-09-10 스펙 §3-1). 기본 local — API는 보조 모드. 키는 DB에 두지 않는다.
            "llm_provider_mode": "TEXT NOT NULL DEFAULT 'local'",
            "api_preset": "TEXT NOT NULL DEFAULT 'openai'",
            "api_base_url": "TEXT NOT NULL DEFAULT ''",
            "api_model": "TEXT NOT NULL DEFAULT ''",
            "api_context_tokens": "INTEGER NOT NULL DEFAULT 32000",
            # LLM API 모드 3차(2026-09-10 스펙 §2-3·§3-1): 단가(1M 토큰당 USD, 0=미설정)·하루 토큰 예산(0=무제한)·
            # 관찰 호출 상한(시간당, 0=무제한).
            "api_price_input": "REAL NOT NULL DEFAULT 0",
            "api_price_output": "REAL NOT NULL DEFAULT 0",
            "api_price_cache": "REAL NOT NULL DEFAULT 0",
            "api_daily_token_budget": "INTEGER NOT NULL DEFAULT 0",
            "observe_api_calls_per_hour": "INTEGER NOT NULL DEFAULT 20",
            "llm_location": "TEXT DEFAULT ''",
            "llm_model_file": "TEXT DEFAULT ''",
            "llm_mmproj_path": "TEXT DEFAULT ''",
            "llm_lora_path": "TEXT DEFAULT ''",
            "llm_mtp_path": "TEXT DEFAULT ''",
            "llm_mtp_enabled": "INTEGER DEFAULT 0",
            "llm_swa_full": "INTEGER DEFAULT 0",
            # CUDA 백엔드 스펙(2026-09-07): 실행 백엔드·다중 GPU 분할 방식 — 값은
            # Core.LlamaCpp.gpu_config.normalize_backend/normalize_split_mode가 검증한다.
            "llm_backend": "TEXT NOT NULL DEFAULT 'auto'",
            "llm_split_mode": "TEXT NOT NULL DEFAULT 'layer'",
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
            # 메인(3545)·음성 파일(3546) 서버 바인드 — 새 DB는 이 컴퓨터에서만 받는다(보안 S2 2단계, 계획 G4).
            # 이미 저장된 행(예전 기본값 0.0.0.0)은 바꾸지 않는다 — 다른 기기 접속은 관리 패널의 접속 허용으로 켠다.
            "audio_server_host": "TEXT DEFAULT '127.0.0.1'",
            "audio_server_port": "INTEGER DEFAULT 3546",
            "main_server_host": "TEXT DEFAULT '127.0.0.1'",
            "main_server_port": "INTEGER DEFAULT 3545",
            "observe_hash_threshold": "INTEGER DEFAULT 10",
            "observe_temperature": "REAL DEFAULT 0.3",
            # 관찰 발화 예산·동적 창 게이트 (2026-09-02 스펙 §4-1). DEFAULT = server_config 기본값
            "observe_speak_cooldown_sec": "INTEGER DEFAULT 180",
            "observe_speak_max_per_hour": "INTEGER DEFAULT 8",
            "observe_dynamic_pass_count": "INTEGER DEFAULT 3",
            "observe_dynamic_cooldown_sec": "INTEGER DEFAULT 120",
            # ASR(음성인식, Qwen3-ASR llama-server Vulkan 상시 인스턴스) 설정
            "asr_enabled": "INTEGER NOT NULL DEFAULT 0",
            "asr_model": "TEXT NOT NULL DEFAULT '0.6b'",
            "asr_gpu_index": "INTEGER NOT NULL DEFAULT -1",
            "asr_port": "INTEGER NOT NULL DEFAULT 3983",
            # TTS 감정별 참조 음성 덮어쓰기 (JSON 객체 문자열, 2026-08-20) — '{}' = 전부 기본값
            "tts_ref_audio": "TEXT DEFAULT '{}'",
            # TTS 말 속도 배율(보고서 F24) — 0.8~1.3, 1.0 = 그대로(server_config.TTS.TTS_SPEED 기본값과 같다).
            # 기존 DB에는 ADD COLUMN이 기본값 1.0으로 붙는다 — 이미 저장된 다른 값은 그대로.
            "tts_speed": "REAL DEFAULT 1.0",
            # 유저 프로필 이관 + 컨셉 생성 재료 (2026-08-27) — 기존 값은 재입력 정책
            "user_name": "TEXT DEFAULT ''",
            "user_gender": "TEXT DEFAULT ''",
            "user_birth": "TEXT DEFAULT ''",
            "character_profile": "TEXT DEFAULT '{}'",
        },
    },
    # 화자 검증 등록 프로필(2026-09-02) — id=1 단일 행, profile은 JSON 문자열('{}' = 미등록).
    # serverSettings 컬럼이 아니라 별도 테이블인 이유: 임베딩(float 192개)이 설정 스냅샷·
    # /api/config·3중 목록 가드에 끌려 들어가지 않게 한다. 백업 필수 테이블(db_backup)에는 넣지 않는다.
    "speakerProfile": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "profile": "TEXT NOT NULL DEFAULT '{}'",
            "updated_at": "TEXT",
        },
    },
    # 항목별 사실 기억(2026-09-03 스펙 §3). content 한 줄·category 6종·origin extracted|user.
    "memoryFacts": {
        "columns": {
            "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
            "content": "TEXT NOT NULL",
            "category": "TEXT NOT NULL DEFAULT 'other'",
            "origin": "TEXT NOT NULL DEFAULT 'extracted'",
            "created_at": "TEXT",
            "updated_at": "TEXT",
        },
    },
    # 사실 ↔ 출처 로그. (fact_id, log_id) 유일 — 복합 PK는 컬럼 딕셔너리로 못 만들어 _INDEX_SQL이 보장한다.
    # 외래키는 쓰지 않는다(연결마다 PRAGMA 필요) — 정리는 삭제 메서드가 명시적으로 한다.
    "memoryFactSources": {
        "columns": {
            "fact_id": "INTEGER NOT NULL",
            "log_id": "INTEGER NOT NULL",
        },
    },
    # API 모드 사용량 원장(3차 스펙 §2-1) — (date, preset, model, purpose)별 누적. 재생성 가능하므로 백업 필수 아님.
    "apiUsage": {
        "columns": {
            "date": "TEXT NOT NULL",
            "preset": "TEXT NOT NULL",
            "model": "TEXT NOT NULL",
            "purpose": "TEXT NOT NULL",
            "prompt_tokens": "INTEGER NOT NULL DEFAULT 0",
            "completion_tokens": "INTEGER NOT NULL DEFAULT 0",
            "cache_read_tokens": "INTEGER NOT NULL DEFAULT 0",
            # Anthropic 캐시 쓰기 토큰(보고서 D9) — prompt_tokens(캐시 안 된 나머지)에 들지 않아 따로 둔다.
            # 기존 DB에는 ensure_schema가 ADD COLUMN(기본 0)으로 덧붙인다 — 이미 쌓인 행 값은 그대로.
            "cache_write_tokens": "INTEGER NOT NULL DEFAULT 0",
            "calls": "INTEGER NOT NULL DEFAULT 0",
            "updated_at": "TEXT",
        },
    },
    # 캐릭터 프로필(보고서 F16 1단계) — 캐릭터 탭에서 "현재 설정을 이름으로 저장"한 묶음. 값 칸 이름은 serverSettings와 같다
    # (Core/db/sql_profiles.PROFILE_FIELDS). 참조 음성은 경로·대사·언어만(JSON) — 파일은 복사하지 않는다. 이름 유일성은
    # _INDEX_SQL. 백업 필수 테이블(db_backup)에는 넣지 않는다 — 옛 백업을 복원해도 ensure_schema가 빈 표를 만든다.
    "characterProfiles": {
        "columns": {
            "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
            "name": "TEXT NOT NULL",
            "character_name": "TEXT NOT NULL DEFAULT ''",
            "character_concept": "TEXT NOT NULL DEFAULT ''",
            "character_profile": "TEXT NOT NULL DEFAULT '{}'",   # 컨셉 생성 재료(JSON)
            "user_name": "TEXT NOT NULL DEFAULT ''",             # 캐릭터가 부르는 사용자 호칭
            "tts_ref_audio": "TEXT NOT NULL DEFAULT '{}'",       # 감정별 참조 음성 {감정: {path, text, lang}}(JSON)
            "llm_lora_path": "TEXT NOT NULL DEFAULT ''",         # LoRA GGUF 경로(빈 값 = LoRA 없음)
            "saved_at": "TEXT",
        },
    },
}

# 기능 제거로 소멸한 컬럼 — 기존 DB에서 발견되면 DROP COLUMN으로 떨어뜨린다(멱등).
# 피드백 기능 제거(2026-08-27): 로그 우클릭 피드백의 저장 컬럼 4종 + 피드백 지시어 설정.
# 검색분류 라우터 퇴역(2026-09-02): 자동 RAG 주입에만 쓰던 검색 지시어(command_search).
# 순정 모드 제거(2026-09-02): LoRA 드롭다운 "(없음)"으로 흡수 — llm_stock_mode.
# 기억 개편(2026-09-03): 롤링 요약 → 사실 기억. memory_summary_enable은 memory_enable로 값 복사 후 DROP.
REMOVED_COLUMNS = {
    "logs": ("isFeedback", "isLearning", "feedbackData", "feedbackHint"),
    # 기억 개편(2026-09-03): 롤링 요약 소멸 — 불릿은 memoryFacts로 이관 후 DROP
    # 대화 세션(2026-10-08): 전역 경계 window_start_log_id는 sessions.window_start_log_id로 옮긴 뒤 DROP(_migrate_sessions)
    "memoryState": ("summary", "last_summary_log_id", "window_start_log_id"),
    "serverSettings": ("command_feedback", "command_search", "llm_stock_mode", "memory_summary_enable"),
}

# 기본 행(id=1) 시드 — 멱등(INSERT OR IGNORE). ensure_schema()가 매번 실행한다.
_SEED_SQL = (
    "INSERT OR IGNORE INTO serverSettings (id) VALUES (1)",
    "INSERT OR IGNORE INTO memoryState (id, last_fact_log_id, current_session_id) VALUES (1, 0, 0)",
    "INSERT OR IGNORE INTO speakerProfile (id, profile) VALUES (1, '{}')",
)

# 컬럼 딕셔너리로 표현할 수 없는 제약 — 테이블 생성 뒤 멱등으로 보장한다.
_INDEX_SQL = (
    "CREATE UNIQUE INDEX IF NOT EXISTS idx_memoryFactSources ON memoryFactSources(fact_id, log_id)",
    # 사용량 원장 upsert(ON CONFLICT)의 충돌 대상 — 유니크 인덱스가 없으면 upsert가 실패한다.
    "CREATE UNIQUE INDEX IF NOT EXISTS idx_apiUsage_key ON apiUsage(date, preset, model, purpose)",
    # query_logs의 ORDER BY userTime DESC, id DESC와 정확히 맞춰 정렬용 임시 B-TREE를 없앤다.
    "CREATE INDEX IF NOT EXISTS idx_logs_userTime ON logs(userTime DESC, id DESC)",
    # 세션 안 최신순 조회(query_logs: WHERE sessionId = ? ORDER BY userTime DESC, id DESC)를 한 인덱스로 — 세션 필터와 정렬을
    # 같이 받아 임시 B-TREE가 없다(스펙 2026-10-08 §3-2).
    "CREATE INDEX IF NOT EXISTS idx_logs_session ON logs(sessionId, userTime DESC, id DESC)",
    # 캐릭터 프로필 이름은 유일하다(보고서 F16) — 같은 이름 저장은 덮어쓰기 확인을 거친다(Core/db/sql_profiles).
    "CREATE UNIQUE INDEX IF NOT EXISTS idx_characterProfiles_name ON characterProfiles(name)",
)


# ──────────────────────────────────────────────────────────────────────────────
# 값 마이그레이션 — 스키마(테이블·컬럼)가 아니라 **이미 저장된 설정 값**을 새 기본값으로
# 옮겨야 할 때 쓴다. 기존 사용자가 웹 UI를 손으로 고치지 않아도 새 기본값을 받는다.
#
# 적용 기록은 SQLite 내장 `PRAGMA user_version`(DB 헤더의 정수 1개)에 남긴다 — 별도
# 테이블을 만들지 않으므로 DB 브라우저·백업 필수 테이블 목록(db_backup._REQUIRED_TABLES)에
# 영향이 없고, 파일 복사/backup API로 뜬 백업에도 그대로 따라간다.
# 각 항목은 DB당 정확히 1회만 돈다 — 사용자가 나중에 UI에서 되돌린 값을 매 기동마다
# 다시 덮어쓰지 않는다. 새 DB(user_version=0)에서도 한 번 돌지만, 시드 행은 이미 DDL
# 기본값이라 WHERE 절이 아무것도 잡지 않는다(무해).
#
# (version, 설명, SQL) — version은 1부터 오름차순. 새 항목은 뒤에 덧붙이기만 한다.
# ──────────────────────────────────────────────────────────────────────────────
LEGACY_SLOT_CONTEXT = 10240     # 2026-08-27 이전의 슬롯당 컨텍스트
PREV_SLOT_CONTEXT = 12288       # 2026-08-27 ~ 2026-09-11의 기본값
DEFAULT_SLOT_CONTEXT = 13312    # serverSettings.context_length DDL DEFAULT와 같아야 한다 (256의 배수)

# 마이그레이션은 순서대로 연쇄 적용된다 — 10,240 사용자는 1이 12,288로 올린 뒤 2가 13,312로 올린다.
# 2026-09-11 상향 이유: 자비스 도구 카탈로그가 92→93개로 늘어 히스토리 예산(3,000토큰 가드)을 지키려면
# 슬롯당 +1,024가 필요했다(-np 2 기준 KV 캐시 총 +2,048토큰 ≈ +0.4GB, 사용자 확인).
VALUE_MIGRATIONS = (
    (
        1,
        f"슬롯당 컨텍스트 {LEGACY_SLOT_CONTEXT} → {PREV_SLOT_CONTEXT}",
        "UPDATE serverSettings SET context_length = ? "
        "WHERE id = 1 AND context_length = ?",
        (PREV_SLOT_CONTEXT, LEGACY_SLOT_CONTEXT),
    ),
    (
        2,
        f"슬롯당 컨텍스트 {PREV_SLOT_CONTEXT} → {DEFAULT_SLOT_CONTEXT}",
        "UPDATE serverSettings SET context_length = ? "
        "WHERE id = 1 AND context_length = ?",
        (DEFAULT_SLOT_CONTEXT, PREV_SLOT_CONTEXT),
    ),
)
SCHEMA_VERSION = max(m[0] for m in VALUE_MIGRATIONS)


# 이관 불릿 한 줄 최대 글자 — server_config.LLM.MEMORY_FACT_MAX_CHARS와 같은 값
# (sql_schema는 Core.ai를 임포트하지 않는다).
_LEGACY_BULLET_MAX_CHARS = 120

# 이관 세션 제목(스펙 2026-10-08 chat-sessions §3-3) — db 층은 Core.memory를 임포트하지 않으므로 관찰 표식과 자동 제목 규칙
# (Core/memory/session_service.auto_title, §4-3)을 여기 복제한다.
_BACKGROUND_EVENT_USER = "System:BackgroundEvent"   # Core/memory/facts.BACKGROUND_EVENT_USER와 글자 단위로 같아야 한다(테스트가 비교)
_TITLE_AUTO_CHARS = 24                              # session_service.TITLE_AUTO_CHARS와 같은 값
_TITLE_CONTROL = re.compile(r"[\x00-\x08\x0e-\x1f\x7f]")   # 제어 문자(C0·DEL) — 탭·줄바꿈 계열은 아래 _TITLE_WS가 접는다
_TITLE_WS = re.compile(r"\s+")


def _auto_title(text) -> str:
    """사용자 말 → 자동 제목(session_service.auto_title과 같은 규칙): 제어 문자 제거 → 줄바꿈·연속 공백을 공백 하나로 →
    앞뒤 공백 제거 → 앞 _TITLE_AUTO_CHARS자. 비문자열이면 ""."""
    if not isinstance(text, str):
        return ""
    return _TITLE_WS.sub(" ", _TITLE_CONTROL.sub("", text)).strip()[:_TITLE_AUTO_CHARS]


def _migrate_summary_bullets(conn, summary: str) -> int:
    """구버전 롤링 요약의 '- ' 불릿을 memoryFacts(other·extracted·출처 없음)로 옮긴다. 옮긴 건수 반환.

    줄 단위로 strip하므로 CRLF·들여쓴 불릿도 받는다. 내용은 _LEGACY_BULLET_MAX_CHARS로 자른다.
    """
    now = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    moved = 0
    for line in (summary or "").splitlines():
        body = line.strip()
        if not body.startswith("- "):
            continue
        content = body[2:].strip()[:_LEGACY_BULLET_MAX_CHARS]
        if not content:
            continue
        conn.execute("INSERT INTO memoryFacts (content, category, origin, created_at, updated_at) "
                     "VALUES (?, 'other', 'extracted', ?, ?)", (content, now, now))
        moved += 1
    return moved


def _migrate_sessions(conn, legacy_window_start) -> tuple:
    """대화 세션 이관(스펙 2026-10-08 chat-sessions §3-3) — 멱등.

    sessions가 비어 있으면 세션 하나를 만든다(제목 = 가장 오래된 관찰 아닌 사용자 말을 자동 제목 규칙(_auto_title)으로 자른 것,
    없으면 빈 제목; created_at = 가장 오래된 로그 시각, updated_at = 가장 최근 답 시각, 경계 = 옛 전역 경계 legacy_window_start).
    그다음 sessionId가 NULL인 로그(없는 세션을 가리키는 행도 함께)를 전부 가장 최근 세션에 넣고, 현재 세션 포인터가
    비어 있으면(0/NULL) 그 세션으로 둔다. 새 DB에서도 돈다 — 현재 세션은 항상 존재한다.
    반환 (세션을 만들었는가, 옮긴 로그 수, 가장 최근 세션 id).
    """
    now = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    row = conn.execute("SELECT id FROM sessions ORDER BY updated_at DESC, id DESC LIMIT 1").fetchone()
    created = row is None
    if created:
        first, last = conn.execute("SELECT MIN(userTime), MAX(assistantTime) FROM logs").fetchone()
        # 제목 = 가장 오래된 관찰 아닌 사용자 말 — 비워 두면 업그레이드 뒤 처음 보내는 말이 옛 기록 전체의 제목이 된다
        first_user = conn.execute("SELECT user FROM logs WHERE user != ? AND TRIM(user) != '' ORDER BY id ASC LIMIT 1",
                                  (_BACKGROUND_EVENT_USER,)).fetchone()
        title = _auto_title(first_user[0]) if first_user else ""
        cur = conn.execute(
            "INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) VALUES (?, ?, ?, ?)",
            (title, first or now, last or now, int(legacy_window_start or 0)))
        session_id = int(cur.lastrowid)
    else:
        session_id = int(row[0])
    moved = conn.execute(
        "UPDATE logs SET sessionId = ? WHERE sessionId IS NULL OR sessionId NOT IN (SELECT id FROM sessions)",
        (session_id,)).rowcount
    conn.execute("UPDATE memoryState SET current_session_id = ? WHERE id = 1 AND COALESCE(current_session_id, 0) = 0",
                 (session_id,))
    return created, moved, session_id


def apply_value_migrations(conn) -> list:
    """PRAGMA user_version보다 뒤에 추가된 값 마이그레이션만 실행하고 버전을 올린다.

    commit은 호출자(ensure_schema)가 한다. 반환값은 이번에 적용한 설명 목록.
    """
    current = int(conn.execute("PRAGMA user_version").fetchone()[0] or 0)
    if current >= SCHEMA_VERSION:
        return []
    applied = []
    for version, label, sql, params in VALUE_MIGRATIONS:
        if version <= current:
            continue
        # 실제로 행을 바꾼 항목만 보고한다 — 새 DB에서는 WHERE가 아무것도 잡지 않는다.
        if conn.execute(sql, params).rowcount:
            applied.append(label)
    # PRAGMA는 바인딩 파라미터를 받지 않는다 — 값은 코드 상수(정수)라 삽입이 안전하다.
    conn.execute(f"PRAGMA user_version = {int(SCHEMA_VERSION)}")
    return applied


def ensure_schema(conn) -> dict:
    """열린 sqlite3 연결에 기대 스키마를 보장한다 (멱등).

    - 없는 테이블은 CREATE TABLE (컬럼 정의는 EXPECTED_SCHEMA에서 생성)
    - 있는 테이블은 PRAGMA table_info로 실제 컬럼을 조회해 빠진 컬럼만 ADD COLUMN,
      소멸 컬럼(REMOVED_COLUMNS)은 DROP COLUMN으로 정리
    - 컬럼 정의로 못 만드는 제약(유일 인덱스, _INDEX_SQL)은 IF NOT EXISTS로 보장
    - 기본 행(id=1)은 INSERT OR IGNORE로 시드
    - 대화 세션 이관(_migrate_sessions) — 세션이 없으면 하나 만들고 sessionId가 NULL이거나 없는 세션을 가리키는 로그를 넣는다
    - 마지막으로 값 마이그레이션(apply_value_migrations)을 DB당 1회 적용
    전체를 한 트랜잭션으로 묶어 마지막에 commit한다 — 예외로 빠져나가면 호출자가 연결을 버리거나
    rollback해 스키마·값 변경이 통째로 되돌아간다.

    Returns:
        dict: {"created": [테이블...], "added": {테이블: [컬럼...]},
               "dropped": {테이블: [컬럼...]}, "migrated": [설명...]}
    """
    # 파이썬 sqlite3 레거시 모드에서 DDL(ALTER TABLE … DROP COLUMN 등)은 열린 트랜잭션이 없으면 즉시
    # autocommit된다 — memoryState의 summary DROP은 굳고 불릿 INSERT는 루프 끝 commit까지 미완이라,
    # 그 사이 예외·종료 시 요약이 사라진다. SQLite는 DDL도 롤백 가능하므로 BEGIN으로 CREATE/ADD/DROP/
    # 이관/시드/값 마이그레이션(PRAGMA user_version 포함) 전체를 아래 commit까지 한 트랜잭션으로 묶는다.
    # DEFERRED는 WAL에서 읽기(sqlite_master 조회)→쓰기 승급 시 다른 프로세스가 먼저 commit했으면
    # BUSY_SNAPSHOT으로 busy_timeout 대기 없이 즉시 실패한다 — IMMEDIATE로 쓰기 잠금을 먼저 잡는다
    # (경합 시 busy_timeout을 정상 대기, WAL이라 다른 연결의 읽기는 막지 않음; ensure_schema는
    # 프로세스당 DB당 1회, 수 ms).
    if not conn.in_transaction:
        conn.execute("BEGIN IMMEDIATE")

    report = {"created": [], "added": {}, "dropped": {}, "migrated": []}

    legacy_summary = ""          # 구버전 memoryState.summary — DROP 전에 읽어 두고 루프 뒤에 이관
    legacy_window_start = 0          # 구버전 memoryState.window_start_log_id — DROP 전에 읽어 세션 1의 경계로 옮긴다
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

            # 순정 모드 제거(2026-09-02): 순정=1이던 DB는 LoRA 경로를 비워야 뜻이 보존된다.
            # 컬럼을 떨어뜨리기 전에 값부터 옮긴다(소멸 컬럼이라 VALUE_MIGRATIONS에는 둘 수 없다).
            if table == "serverSettings" and "llm_stock_mode" in existing:
                cleared = conn.execute(
                    "UPDATE serverSettings SET llm_lora_path = '' WHERE llm_stock_mode = 1").rowcount
                if cleared:
                    report["migrated"].append("순정 모드 → LoRA 경로 비움")

            # 기억 개편(2026-09-03): 롤링 요약 토글의 값을 새 이름(memory_enable)으로 옮긴 뒤 떨어뜨린다.
            # 구 컬럼이 NULL이면(비정상 DB) 기본값 켜짐(1)으로 채운다.
            if table == "serverSettings" and "memory_summary_enable" in existing:
                moved = conn.execute(
                    "UPDATE serverSettings SET memory_enable = COALESCE(memory_summary_enable, 1) "
                    "WHERE id = 1").rowcount
                if moved:
                    report["migrated"].append("memory_summary_enable → memory_enable")

            # 기억 개편(2026-09-03): 롤링 요약 텍스트는 컬럼을 떨어뜨리기 전에 읽어 둔다(이관은 루프 뒤 —
            # memoryFacts가 이 시점엔 아직 없을 수 있다).
            if table == "memoryState" and "summary" in existing:
                row = conn.execute("SELECT summary FROM memoryState WHERE id = 1").fetchone()
                legacy_summary = (row[0] if row and row[0] else "") or ""

            # 대화 세션(2026-10-08): 전역 경계는 컬럼을 떨어뜨리기 전에 읽어 둔다(이관은 루프 뒤 — sessions가 이 시점엔 없을 수 있다).
            if table == "memoryState" and "window_start_log_id" in existing:
                row = conn.execute("SELECT window_start_log_id FROM memoryState WHERE id = 1").fetchone()
                legacy_window_start = int(row[0] or 0) if row else 0

            # 소멸 컬럼 정리 — 새 DB에는 애초에 없고, 기존 DB에서만 1회 떨어진다.
            # (DROP COLUMN은 SQLite 3.35+ — 파이썬 3.11 내장 sqlite면 항상 지원)
            stale = [c for c in REMOVED_COLUMNS.get(table, ()) if c in existing]
            for name in stale:
                conn.execute(f"ALTER TABLE {table} DROP COLUMN {name}")
            if stale:
                report["dropped"][table] = stale

    for ddl in _INDEX_SQL:
        conn.execute(ddl)

    for seed in _SEED_SQL:
        conn.execute(seed)

    moved = _migrate_summary_bullets(conn, legacy_summary)
    if moved:
        report["migrated"].append(f"롤링 요약 {moved}건 → 기억 항목")

    created, moved_logs, session_id = _migrate_sessions(conn, legacy_window_start)
    if created and moved_logs:
        report["migrated"].append(f"대화 세션 이관: 로그 {moved_logs}건 → 세션 {session_id}")

    report["migrated"] += apply_value_migrations(conn)

    conn.commit()
    return report
