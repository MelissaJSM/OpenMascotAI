# ──────────────────────────────────────────────────────────────────────────────
# tests/test_sql_filter.py
# DatabaseManager(SQLite) 설정 조회/저장 + 메모리/로그 메서드 테스트.
# mock cursor 대신 실DB(tmp_path 파일)로 왕복 확인한다 — 검증력 상승.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager

FILTER_COLUMNS = ("filter_use_gpu", "filter_gpu_index")
REMOVED_FILTER_COLUMNS = (
    "emotion_location", "emotion_model_file",
    "router_location", "router_model_file", "gpu_filter",
)


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _settings_row(db) -> dict:
    """serverSettings id=1 행 — 설정 조회 메서드(fetch_llm_settings 등)는 운영 코드에서
    쓰이지 않아 삭제됐으므로 테스트는 raw sqlite로 같은 행을 읽는다."""
    db.connect()
    db.close()
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute("SELECT * FROM serverSettings WHERE id = 1").fetchone()
        return dict(row) if row else {}
    finally:
        conn.close()


# ── 연결/스키마 자동 등록 ────────────────────────────────────────

def test_connect_creates_db_file_and_schema(db):
    assert db.connect() is True
    db.close()
    raw = sqlite3.connect(server_config.DB_PATH)
    tables = {r[0] for r in raw.execute(
        "SELECT name FROM sqlite_master WHERE type='table'")}
    assert {"logs", "memoryState", "serverSettings"} <= tables


def test_connect_enables_wal_mode(db):
    """관리 서버·메인 서버가 별도 프로세스로 동시 접근하므로 WAL이 필수다."""
    assert db.connect() is True
    mode = db.connection.execute("PRAGMA journal_mode").fetchone()[0]
    assert mode == "wal"
    db.close()


def test_ensure_schema_runs_once_per_db_path(tmp_path, monkeypatch):
    """스키마 보장은 프로세스 수명 동안 DB 경로별 1회만 — 재연결(모든 공개
    메서드가 connect→close 패턴)마다 시드 쓰기 락을 잡지 않는다."""
    import Core.db.sql as sql_module

    calls = []
    real = sql_module.ensure_schema

    def counting(conn):
        calls.append(1)
        return real(conn)

    monkeypatch.setattr(sql_module, "ensure_schema", counting)

    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "a.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    assert db.connect() is True  # 같은 경로 재연결 — 다시 돌지 않는다
    db.close()
    assert len(calls) == 1

    # 경로가 바뀌면 새 경로에서 다시 1회 보장된다
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "b.db"))
    assert db.connect() is True
    db.close()
    assert len(calls) == 2


def test_two_managers_can_write_concurrently(db, tmp_path, monkeypatch):
    """WAL + busy_timeout: 두 연결(별 프로세스 흉내)이 같은 파일에 써도 성공한다."""
    other = DatabaseManager()
    id1 = db.insert_log("u1", "a1", "neutral")
    id2 = other.insert_log("u2", "a2", "joy")
    assert id1 == 1 and id2 == 2
    assert len(db.fetch_logs_after(0)) == 2


# ── 설정 행 스키마(raw sqlite 조회) ──────────────────────────────

def test_settings_row_has_no_removed_filter_columns(db):
    row = _settings_row(db)
    assert set(FILTER_COLUMNS) <= set(row)
    for col in REMOVED_FILTER_COLUMNS:
        assert col not in row, f"제거된 컬럼 {col}이 여전히 존재합니다"


def test_fetch_server_settings_returns_memory_flag(db):
    result = db.fetch_server_settings()
    assert result == {"memory_enable": 1}  # 스키마 기본값


def test_settings_row_excludes_removed_llm_columns(db):
    row = _settings_row(db)
    assert "llm_tensor_parallel" not in row
    assert "llm_model_type" not in row
    assert row["context_length"] == 13312  # 스키마 기본값


# ── 설정 저장 (save_command) ─────────────────────────────────────

def test_auto_schema_fix_is_removed():
    """보안 결정(2026-07-17): 앱이 런타임에 임의 DDL(_fix_schema)을 실행하지 않는다.
    (스키마 보장은 ensure_schema의 명세 기반 CREATE/ADD COLUMN만 허용)"""
    assert not hasattr(DatabaseManager, "_fix_schema")


def test_save_command_roundtrips_settings(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MTP_PATH", "C:/mtp.gguf")
    monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", True)
    monkeypatch.setattr(server_config.LLM, "SWA_FULL", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)
    monkeypatch.setattr(server_config.FILTER, "FILTER_GPU_INDEX", 1)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 2)
    monkeypatch.setattr(server_config.LLM, "BACKEND", "cuda", raising=False)
    monkeypatch.setattr(server_config.LLM, "SPLIT_MODE", "row", raising=False)

    assert db.save_command() is True

    row = _settings_row(db)
    assert row["llm_mtp_path"] == "C:/mtp.gguf"
    assert row["llm_mtp_enabled"] == 1
    assert row["llm_swa_full"] == 1
    assert "llm_stock_mode" not in row.keys()
    assert row["character_name"] == "루시아"
    assert row["filter_use_gpu"] == 1 and row["filter_gpu_index"] == 1
    assert row["tts_enable"] == 2
    assert row["llm_backend"] == "cuda" and row["llm_split_mode"] == "row"


def test_settings_row_defaults_backend_and_split_mode(db):
    """신규 DB 시드 행은 llm_backend='auto'·llm_split_mode='layer' (DDL DEFAULT)."""
    row = _settings_row(db)
    assert row["llm_backend"] == "auto"
    assert row["llm_split_mode"] == "layer"


def test_save_command_persists_unification_columns(db, monkeypatch):
    """설정 단일화(2026-08-07): config.json에만 있던 값(GPU 검증 목록·포트 8종·
    관찰 파라미터)도 save_command가 serverSettings에 저장해야 한다."""
    devices = [{"index": 0, "name": "TestGPU", "total_mb": 8192}]
    monkeypatch.setattr(server_config.LLM, "GPU_DEVICES", devices, raising=False)
    monkeypatch.setattr(server_config.PORTS, "LLAMA_HOST", "127.0.0.9")
    monkeypatch.setattr(server_config.PORTS, "LLAMA_PORT", 5001)
    monkeypatch.setattr(server_config.PORTS, "TTS_HOST", "127.0.0.8")
    monkeypatch.setattr(server_config.PORTS, "TTS_PORT", 5002)
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_HOST", "127.0.0.7")
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_PORT", 5003)
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "127.0.0.6")
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_PORT", 5004)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 5)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_TEMPERATURE", 0.15)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_SPEAK_COOLDOWN_SEC", 60, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_SPEAK_MAX_PER_HOUR", 20, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_DYNAMIC_PASS_COUNT", 5, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_DYNAMIC_COOLDOWN_SEC", 30, raising=False)

    assert db.save_command() is True

    row = _settings_row(db)
    assert json.loads(row["gpu_devices"]) == devices
    assert row["llama_host"] == "127.0.0.9" and row["llama_port"] == 5001
    assert row["tts_host"] == "127.0.0.8" and row["tts_port"] == 5002
    assert row["audio_server_host"] == "127.0.0.7" and row["audio_server_port"] == 5003
    assert row["main_server_host"] == "127.0.0.6" and row["main_server_port"] == 5004
    assert row["observe_hash_threshold"] == 5
    assert row["observe_temperature"] == 0.15
    assert row["observe_speak_cooldown_sec"] == 60
    assert row["observe_speak_max_per_hour"] == 20
    assert row["observe_dynamic_pass_count"] == 5
    assert row["observe_dynamic_cooldown_sec"] == 30


def test_save_command_columns_match_db_to_apply_keys():
    """(S2 리뷰 Minor) 3중 목록(스키마·SAVE_COLUMNS·DB_TO_APPLY) 드리프트 가드 —
    save_command가 upsert하는 컬럼 집합은 server_config.DB_TO_APPLY 키 집합과
    정확히 일치해야 한다. 컬럼을 새로 추가할 때 한쪽만 고치면 여기서 잡힌다.
    (id는 단일 행 PK라 양쪽 모두에서 제외 — SQL이 상수 1로 직접 넣는다)"""
    from Core.db.sql_settings import SAVE_COLUMNS

    assert "id" not in SAVE_COLUMNS
    assert len(SAVE_COLUMNS) == len(set(SAVE_COLUMNS)), "SAVE_COLUMNS에 중복 컬럼"
    assert set(SAVE_COLUMNS) == set(server_config.DB_TO_APPLY), (
        f"SAVE_COLUMNS에만: {sorted(set(SAVE_COLUMNS) - set(server_config.DB_TO_APPLY))} / "
        f"DB_TO_APPLY에만: {sorted(set(server_config.DB_TO_APPLY) - set(SAVE_COLUMNS))}")


def test_save_command_upserts_single_row(db, monkeypatch):
    """두 번 저장해도 행은 1개(id=1)이고 마지막 값이 남는다 (ON CONFLICT upsert)."""
    monkeypatch.setattr(server_config.LLM, "CPU_THREADS", 4)
    assert db.save_command() is True
    monkeypatch.setattr(server_config.LLM, "CPU_THREADS", 8)
    assert db.save_command() is True

    raw = sqlite3.connect(server_config.DB_PATH)
    assert raw.execute("SELECT COUNT(*) FROM serverSettings").fetchone()[0] == 1
    assert raw.execute("SELECT cpu_threads FROM serverSettings WHERE id=1").fetchone()[0] == 8


def test_save_command_reports_failure_without_raising(db, tmp_path, monkeypatch):
    """DB 오류(잘못된 경로 등)는 예외가 아니라 None 보고로 끝나야 한다."""
    blocker = tmp_path / "blocker"
    blocker.write_text("")  # 파일이 있는 자리를 폴더로 쓰려 하면 OSError가 난다
    monkeypatch.setattr(server_config, "DB_PATH", str(blocker / "sub" / "lucia.db"))
    assert db.save_command() is None


# ── 메모리/로그 메서드 (실DB 왕복) ───────────────────────────────

def test_memory_state_roundtrip(db):
    assert db.fetch_memory_state() == {"current_session_id": 1, "window_start_log_id": 0, "last_fact_log_id": 0}
    db.update_memory_window_start(7)
    db.advance_fact_watermark(5)
    assert db.fetch_memory_state() == {"current_session_id": 1, "window_start_log_id": 7, "last_fact_log_id": 5}
    for name in ("update_memory_summary", "fetch_logs_between"):
        assert not hasattr(db, name), f"{name} 잔존"


def test_memory_updates_write_local_updated_at(db):
    """updated_at은 DB 기본값(UTC)이 아니라 파이썬 로컬 시간 문자열로 기록한다."""
    db.update_memory_window_start(1)
    raw = sqlite3.connect(server_config.DB_PATH)
    ts = raw.execute("SELECT updated_at FROM memoryState WHERE id=1").fetchone()[0]
    assert ts and len(ts) == 19 and ts[4] == "-" and ts[13] == ":"


def test_insert_log_returns_rowid_and_defaults(db):
    log_id = db.insert_log("안녕", "반가워요", "joy")
    assert log_id == 1
    rows = db.fetch_logs_after(0)
    assert rows == [{"id": 1, "user": "안녕", "assistant": "반가워요", "toolTurn": None}]
    row = db.query_logs()[0]
    assert row["user"] == "안녕" and row["assistant"] == "반가워요"
    assert row["userTime"] and row["assistantTime"]  # None이면 now()로 채운다


def test_insert_log_stores_tool_turn_and_fetch_logs_after_returns_it(db):
    """자비스 턴의 도구 왕복 JSON은 로그 행에 함께 남고 히스토리 조회에 실려 온다(스펙 2026-09-24 §3).
    로그 창 계약(get_log·query_logs의 7키 — session_id는 대화 세션 2026-10-08)은 그대로다."""
    turn = '{"v": 1, "messages": [], "final": "켰어요"}'
    log_id = db.insert_log("메모장 켜줘", "켰어요!\n[도구] launch_app(name_or_path=notepad) ok", "joy",
                           tool_turn=turn)
    assert db.fetch_logs_after(0) == [{"id": log_id, "user": "메모장 켜줘",
                                       "assistant": "켰어요!\n[도구] launch_app(name_or_path=notepad) ok",
                                       "toolTurn": turn}]
    assert set(db.get_log(log_id)) == {"id", "user", "assistant", "emotion", "userTime", "assistantTime", "session_id"}
    assert set(db.query_logs()[0]) == {"id", "user", "assistant", "emotion", "userTime", "assistantTime", "session_id"}


def test_insert_log_uses_explicit_times_when_given(db):
    db.insert_log("u", "a", "neutral",
                  user_time="2026-08-05 22:43:42", assistant_time="2026-08-05 22:43:55")
    row = db.query_logs()[0]
    assert row["userTime"] == "2026-08-05 22:43:42"
    assert row["assistantTime"] == "2026-08-05 22:43:55"


def test_fetch_logs_after_skips_empty_assistant(db):
    for i in range(1, 6):
        db.insert_log(f"u{i}", f"a{i}", "neutral")
    raw = sqlite3.connect(server_config.DB_PATH)
    raw.execute("UPDATE logs SET assistant='' WHERE id=3")
    raw.commit()
    raw.close()

    after = db.fetch_logs_after(1)
    assert [r["id"] for r in after] == [2, 4, 5]


def test_query_logs_orders_and_paginates(db):
    db.insert_log("u1", "a1", "neutral", user_time="2026-08-01 10:00:00")
    db.insert_log("u2", "a2", "neutral", user_time="2026-08-03 10:00:00")
    db.insert_log("u3", "a3", "neutral", user_time="2026-08-02 10:00:00")

    all_rows = db.query_logs()
    assert [r["user"] for r in all_rows] == ["u2", "u3", "u1"]  # userTime DESC
    assert set(all_rows[0]) == {"id", "user", "assistant", "emotion", "userTime",
                                "assistantTime", "session_id"}

    page = db.query_logs(limit=1, offset=1)
    assert [r["user"] for r in page] == ["u3"]


# ── 로그 검색 q(K7 로그창 검색 칸) — 부분 일치, user·assistant 둘 다, 대소문자 무시, %·_ 이스케이프 ──────────

def test_query_logs_search_matches_either_side_ignoring_case(db):
    db.insert_log("Hello 루시아", "안녕하세요", "n", user_time="2026-08-01 10:00:00")
    db.insert_log("날씨 어때", "맑아요 HELLO", "n", user_time="2026-08-02 10:00:00")
    db.insert_log("기타", "무관", "n", user_time="2026-08-03 10:00:00")
    assert [r["id"] for r in db.query_logs(q="hello")] == [2, 1]          # 정렬은 그대로(최신순)
    assert [r["id"] for r in db.query_logs(q="루시아")] == [1]
    assert set(db.query_logs(q="hello")[0]) == {"id", "user", "assistant", "emotion", "userTime", "assistantTime",
                                                "session_id"}


def test_query_logs_search_treats_wildcards_literally(db):
    db.insert_log("100% 확신", "a_b", "n")
    db.insert_log("1000 확신", "axb", "n")
    db.insert_log("back\\slash", "x", "n")
    assert [r["id"] for r in db.query_logs(q="100%")] == [1]
    assert [r["id"] for r in db.query_logs(q="a_b")] == [1]
    assert [r["id"] for r in db.query_logs(q="k\\s")] == [3]
    assert [r["id"] for r in db.query_logs(q="%")] == [1]                # '%'도 글자 그대로 — 전부 맞지 않는다


@pytest.mark.parametrize("q", [None, "", "   "])
def test_query_logs_without_search_is_unfiltered(db, q):
    db.insert_log("u1", "a1", "n")
    db.insert_log("u2", "a2", "n")
    assert len(db.query_logs(q=q)) == 2


def test_query_logs_search_pages_and_can_skip_a_marker_user(db):
    """관찰·알림 행의 user 칸(표식 문자열)은 검색에서 뺄 수 있다 — 그 행의 캐릭터 말(assistant)은 그대로 찾는다."""
    for i in range(5):
        db.insert_log(f"커피 {i}", "응", "n", user_time=f"2026-08-0{i + 1} 10:00:00")
    assert [r["user"] for r in db.query_logs(limit=2, offset=1, q="커피")] == ["커피 3", "커피 2"]
    db.insert_log("System:BackgroundEvent", "화면 보니 코딩 중이시네요", "n")
    assert db.query_logs(q="System", skip_user="System:BackgroundEvent") == []
    assert [r["assistant"] for r in db.query_logs(q="코딩", skip_user="System:BackgroundEvent")] == \
        ["화면 보니 코딩 중이시네요"]


def test_reset_settings_restores_ddl_defaults_and_keeps_logs(db):
    """설정 초기화: serverSettings만 DDL 기본값으로 — logs·memoryState 무손상."""
    import Core.runtime.server_config as server_config
    # 커스텀 값 저장 + 로그·메모리 상태를 만들어 둔다
    orig = server_config.LLM.CPU_THREADS
    server_config.LLM.CPU_THREADS = 8
    try:
        assert db.save_command() is True
    finally:
        server_config.LLM.CPU_THREADS = orig
    db.insert_log("u", "a", "neutral")
    db.advance_fact_watermark(1)

    assert db.reset_settings() is True

    row = _settings_row(db)
    assert row["cpu_threads"] == 1          # DDL DEFAULT
    assert row["context_length"] == 13312   # DDL DEFAULT
    assert len(db.fetch_logs_after(0)) == 1              # logs 무손상
    assert db.fetch_memory_state()["last_fact_log_id"] == 1  # memoryState 무손상


def test_reset_settings_failure_rolls_back(db, monkeypatch):
    """재시드 실패 시 DELETE도 롤백 — 기존 설정 행이 그대로 남아야 한다."""
    import Core.runtime.server_config as server_config
    orig = server_config.LLM.CPU_THREADS
    server_config.LLM.CPU_THREADS = 7
    try:
        assert db.save_command() is True
    finally:
        server_config.LLM.CPU_THREADS = orig

    real_cursor = type(db)._cursor

    class FaultyCursor:
        """재시드 INSERT에서만 실패하는 커서 프록시 (sqlite3.Cursor는 속성 패치 불가)."""

        def __init__(self, real):
            self._real = real

        def execute(self, sql, *a):
            if sql.strip().upper().startswith("INSERT INTO SERVERSETTINGS"):
                raise sqlite3.OperationalError("주입된 재시드 실패")
            return self._real.execute(sql, *a)

        def __getattr__(self, name):
            return getattr(self._real, name)

    def faulty_cursor(self):
        cur = real_cursor(self)
        return None if cur is None else FaultyCursor(cur)

    # 주의: monkeypatch.undo()는 픽스처의 DB_PATH 패치까지 되돌려 실DB를 읽게 되므로
    # 커서 패치만 직접 원복한다.
    monkeypatch.setattr(type(db), "_cursor", faulty_cursor)
    assert db.reset_settings() is False
    monkeypatch.setattr(type(db), "_cursor", real_cursor)

    assert _settings_row(db)["cpu_threads"] == 7  # 롤백으로 보존


def test_delete_log(db):
    log_id = db.insert_log("u", "a", "neutral")
    assert db.delete_log(log_id) is True
    assert db.delete_log(log_id) is False  # 이미 없음
    assert db.query_logs() == []


def test_delete_all_logs_resets_memory_state(db):
    db.insert_log("u1", "a1", "neutral")
    db.insert_log("u2", "a2", "neutral")
    db.advance_fact_watermark(2)
    db.update_memory_window_start(2)

    assert db.delete_all_logs() is True
    assert db.query_logs() == []
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}


# ── 스냅샷(snapshot_to) / 스키마 캐시 무효화 ─────────────────────

def test_snapshot_to_includes_wal_content(db, tmp_path):
    """WAL에만 있는 최신 커밋도 스냅샷에 포함돼야 한다 (backup API 사용 근거)."""
    db.insert_log("u", "a", "neutral")
    dest = tmp_path / "snap.db"
    assert db.snapshot_to(str(dest)) is True
    rows = sqlite3.connect(dest).execute("SELECT user FROM logs").fetchall()
    assert rows == [("u",)]


def test_snapshot_to_overwrites_existing_destination(db, tmp_path):
    """대상 파일이 이미 있어도(이전 스냅샷 등) 새 내용으로 덮어쓴다."""
    dest = tmp_path / "snap.db"
    old = sqlite3.connect(dest)
    old.execute("CREATE TABLE stale (x INTEGER)")
    old.commit()
    old.close()

    db.insert_log("u", "a", "neutral")
    assert db.snapshot_to(str(dest)) is True
    raw = sqlite3.connect(dest)
    tables = {r[0] for r in raw.execute(
        "SELECT name FROM sqlite_master WHERE type='table'")}
    assert "stale" not in tables and "logs" in tables


def test_snapshot_to_failure_returns_false(db, tmp_path):
    """대상 경로를 만들 수 없으면 예외 대신 False + 연결 정리로 끝난다."""
    db.insert_log("u", "a", "neutral")
    missing_dir = tmp_path / "no_such_dir" / "snap.db"
    assert db.snapshot_to(str(missing_dir)) is False
    assert db.connection is None  # 실패 경로에서도 연결은 닫힌다


def test_snapshot_to_records_why_the_snapshot_itself_failed(db, tmp_path):
    """연결한 뒤 스냅샷 도중 실패하면 그 사유("예외 이름: 메시지")를 last_snapshot_error()에 남긴다 — 예외 이름까지 남아 내보내기가
    손상(DatabaseError 그 자체)을 가른다. 다음 스냅샷이 성공하면 지운다. 연결부터 실패하면 그 사유는 last_connect_error 몫이다."""
    import Core.db.sql as sql

    db.insert_log("u", "a", "neutral")
    garbage = tmp_path / "garbage.db"
    garbage.write_bytes(b"not a database at all" * 64)        # 데이터베이스가 아닌 대상 — backup API가 DatabaseError를 낸다
    assert db.snapshot_to(str(garbage)) is False
    assert sql.last_snapshot_error() == "DatabaseError: file is not a database"
    assert sql.last_connect_error() is None                    # 연결은 됐다
    assert db.snapshot_to(str(tmp_path / "no_such_dir" / "snap.db")) is False
    assert sql.last_snapshot_error().startswith("OperationalError: ")
    assert db.snapshot_to(str(tmp_path / "snap.db")) is True
    assert sql.last_snapshot_error() is None


def test_invalidate_schema_cache_forces_reensure(tmp_path, monkeypatch):
    """파일 교체(가져오기) 후 캐시를 비우면 다음 connect가 스키마를 다시 보장한다."""
    import Core.db.sql as sql_module

    calls = []
    real = sql_module.ensure_schema

    def counting(conn):
        calls.append(1)
        return real(conn)

    monkeypatch.setattr(sql_module, "ensure_schema", counting)

    path = str(tmp_path / "c.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    assert db.connect() is True  # 같은 경로 재연결 — 캐시로 건너뛴다
    db.close()
    assert len(calls) == 1

    sql_module.invalidate_schema_cache(path)
    assert db.connect() is True
    db.close()
    assert len(calls) == 2


def test_invalidate_schema_cache_none_clears_all(tmp_path, monkeypatch):
    """경로 없이 부르면 전체 캐시가 비워진다."""
    import Core.db.sql as sql_module

    calls = []
    real = sql_module.ensure_schema

    def counting(conn):
        calls.append(1)
        return real(conn)

    monkeypatch.setattr(sql_module, "ensure_schema", counting)

    db = DatabaseManager()
    for name in ("d1.db", "d2.db"):
        monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / name))
        assert db.connect() is True
        db.close()
    assert len(calls) == 2

    sql_module.invalidate_schema_cache()
    for name in ("d1.db", "d2.db"):
        monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / name))
        assert db.connect() is True
        db.close()
    assert len(calls) == 4


def test_save_command_persists_tts_ref_audio_json(db, monkeypatch):
    """감정별 참조 음성 덮어쓰기는 tts_ref_audio 컬럼에 JSON 문자열로 저장된다."""
    monkeypatch.setattr(server_config.TTS, "REF_AUDIO_OVERRIDES",
                        {"happy": {"path": "C:/v/h.wav", "text": "기뻐", "lang": "ko"}})
    assert db.save_command() is True
    raw = sqlite3.connect(server_config.DB_PATH)
    row = raw.execute("SELECT tts_ref_audio FROM serverSettings WHERE id = 1").fetchone()
    raw.close()
    assert json.loads(row[0]) == {"happy": {"path": "C:/v/h.wav", "text": "기뻐", "lang": "ko"}}


def test_save_command_persists_user_profile_columns(db, monkeypatch):
    """user_*·character_profile 4종 — 인접 동일 타입(TEXT)이라 위치 전치는 셋 가드가
    못 잡는다. tts_ref_audio 선례대로 컬럼명 기준 raw SELECT로 자리까지 고정한다."""
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "철수")
    monkeypatch.setattr(server_config.LLM, "USER_GENDER", "남성")
    monkeypatch.setattr(server_config.LLM, "USER_BIRTH", "1993-06-02")
    monkeypatch.setattr(server_config.LLM, "CHARACTER_PROFILE", {"traits": "밝음"})
    assert db.save_command() is True
    raw = sqlite3.connect(server_config.DB_PATH)
    row = raw.execute(
        "SELECT user_name, user_gender, user_birth, character_profile "
        "FROM serverSettings WHERE id = 1").fetchone()
    raw.close()
    assert row[:3] == ("철수", "남성", "1993-06-02")
    assert json.loads(row[3]) == {"traits": "밝음"}


def test_schema_seeds_tts_ref_audio_as_empty_object(db):
    """신규 설치 시드 행의 DDL 기본값 '{}' = 전부 내장 기본 음성 (코드 기본값 {}와 일치)."""
    assert db.connect() is True
    db.close()
    raw = sqlite3.connect(server_config.DB_PATH)
    row = raw.execute("SELECT tts_ref_audio FROM serverSettings WHERE id = 1").fetchone()
    raw.close()
    assert row[0] == "{}"


def test_settings_row_defaults_provider_mode_local(db):
    """API 모드 컬럼 5종의 DDL DEFAULT = 코드 기본값(local/openai/''/''/32000)."""
    row = _settings_row(db)
    assert row["llm_provider_mode"] == "local"
    assert row["api_preset"] == "openai"
    assert row["api_base_url"] == ""
    assert row["api_model"] == ""
    assert row["api_context_tokens"] == 32000


def test_save_command_persists_api_mode_columns(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api", raising=False)
    monkeypatch.setattr(server_config.API, "PRESET", "xai", raising=False)
    monkeypatch.setattr(server_config.API, "BASE_URL", "http://g/v1", raising=False)
    monkeypatch.setattr(server_config.API, "MODEL", "llama-x", raising=False)
    monkeypatch.setattr(server_config.API, "CONTEXT_TOKENS", 8192, raising=False)
    assert db.save_command() is True
    row = _settings_row(db)
    assert row["llm_provider_mode"] == "api"
    assert row["api_preset"] == "xai"
    assert row["api_base_url"] == "http://g/v1"
    assert row["api_model"] == "llama-x"
    assert row["api_context_tokens"] == 8192


def test_api_usage_table_and_unique_index(db):
    cur = db._cursor()
    cols = {r[1] for r in cur.execute("PRAGMA table_info(apiUsage)")}
    assert cols == {"date", "preset", "model", "purpose", "prompt_tokens", "completion_tokens", "cache_read_tokens",
                    "cache_write_tokens", "calls", "updated_at"}
    idx = [r[1] for r in cur.execute("PRAGMA index_list(apiUsage)")]
    assert "idx_apiUsage_key" in idx
    cur.close(); db.close()


def test_old_api_usage_table_gains_cache_write_column_and_keeps_rows(tmp_path):
    """캐시 쓰기 열(보고서 D9) 이전의 DB — ensure_schema가 열만 덧붙이고(기본 0) 기존 행 값은 그대로 둔다."""
    import sqlite3
    from Core.db.sql_schema import ensure_schema
    path = str(tmp_path / "old.db")
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE apiUsage (date TEXT NOT NULL, preset TEXT NOT NULL, model TEXT NOT NULL, purpose TEXT NOT NULL, "
                 "prompt_tokens INTEGER NOT NULL DEFAULT 0, completion_tokens INTEGER NOT NULL DEFAULT 0, "
                 "cache_read_tokens INTEGER NOT NULL DEFAULT 0, calls INTEGER NOT NULL DEFAULT 0, updated_at TEXT)")
    conn.execute("INSERT INTO apiUsage VALUES ('2026-09-01','anthropic','m','chat',100,20,900,3,'')")
    conn.commit()
    report = ensure_schema(conn)
    assert "cache_write_tokens" in report["added"].get("apiUsage", [])
    row = conn.execute("SELECT prompt_tokens, completion_tokens, cache_read_tokens, cache_write_tokens, calls "
                       "FROM apiUsage").fetchone()
    conn.close()
    assert row == (100, 20, 900, 0, 3)


def test_settings_row_phase3_defaults(db):
    row = _settings_row(db)
    assert row["api_price_input"] == 0 and row["api_price_output"] == 0 and row["api_price_cache"] == 0
    assert row["api_daily_token_budget"] == 0 and row["observe_api_calls_per_hour"] == 20
