# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_sessions.py
# 대화 세션(스펙 2026-10-08 chat-sessions §3·§4-1) — sessions 표·logs.sessionId·현재 세션 포인터·이관·SessionsMixin·
# 세션화된 로그 메서드(실SQLite 왕복).
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db import sql_schema
from Core.db.sql import DatabaseManager
from Core.db.sql_schema import ensure_schema


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _raw():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn


def _legacy_db(path, logs=3, window_start=2):
    """세션 이전(2026-10-07까지) 모양의 DB — memoryState.window_start_log_id가 있고 sessions·sessionId가 없다."""
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE logs (id INTEGER PRIMARY KEY AUTOINCREMENT, user TEXT NOT NULL, assistant TEXT NOT NULL, "
                 "emotion TEXT, userTime TEXT, assistantTime TEXT, toolTurn TEXT)")
    conn.execute("CREATE TABLE memoryState (id INTEGER PRIMARY KEY, window_start_log_id INTEGER DEFAULT 0, "
                 "last_fact_log_id INTEGER DEFAULT 0, user_note TEXT DEFAULT '', updated_at TEXT)")
    conn.execute("INSERT INTO memoryState (id, window_start_log_id, last_fact_log_id) VALUES (1, ?, 1)", (window_start,))
    for i in range(1, logs + 1):
        conn.execute("INSERT INTO logs (user, assistant, emotion, userTime, assistantTime) VALUES (?, ?, 'neutral', ?, ?)",
                     (f"u{i}", f"a{i}", f"2026-10-0{i} 10:00:00", f"2026-10-0{i} 10:00:05"))
    conn.commit()
    return conn


# ── 스키마 ───────────────────────────────────────────────────────────────────

def test_schema_has_sessions_table_session_column_and_pointer(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    report = ensure_schema(conn)
    assert "sessions" in report["created"]
    assert {r[1] for r in conn.execute("PRAGMA table_info(sessions)")} == {
        "id", "title", "created_at", "updated_at", "window_start_log_id"}
    assert "sessionId" in {r[1] for r in conn.execute("PRAGMA table_info(logs)")}
    cols = {r[1] for r in conn.execute("PRAGMA table_info(memoryState)")}
    assert "current_session_id" in cols and "window_start_log_id" not in cols
    names = {r[0] for r in conn.execute("SELECT name FROM sqlite_master WHERE type='index'")}
    assert "idx_logs_session" in names
    assert ensure_schema(conn)["created"] == []          # 멱등


def test_new_db_starts_with_one_empty_current_session(tmp_path):
    """새 DB에도 현재 세션은 항상 있다 — 세션 1, 로그 0건, 경계 0."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    assert conn.execute("SELECT id, title, window_start_log_id FROM sessions").fetchall() == [(1, "", 0)]
    assert conn.execute("SELECT current_session_id FROM memoryState WHERE id = 1").fetchone()[0] == 1


def test_legacy_db_is_migrated_into_one_session_keeping_the_boundary(tmp_path):
    """세션 이전 DB: 로그 전부 → 세션 1, 전역 경계(2) → 세션 1의 경계, 옛 컬럼 DROP, 현재 세션 = 1, 워터마크 그대로."""
    conn = _legacy_db(tmp_path / "old.db", logs=3, window_start=2)
    report = ensure_schema(conn)
    assert report["dropped"]["memoryState"] == ["window_start_log_id"]
    assert any("대화 세션 이관" in m and "3건" in m for m in report["migrated"])
    assert conn.execute("SELECT id, window_start_log_id, created_at, updated_at FROM sessions").fetchall() == [
        (1, 2, "2026-10-01 10:00:00", "2026-10-03 10:00:05")]
    assert conn.execute("SELECT COUNT(*) FROM logs WHERE sessionId = 1").fetchone()[0] == 3
    assert conn.execute("SELECT current_session_id, last_fact_log_id FROM memoryState WHERE id = 1").fetchone() == (1, 1)
    # 다시 돌려도 아무것도 바뀌지 않는다
    again = ensure_schema(conn)
    assert again["migrated"] == [] and again["dropped"] == {}
    assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1


def test_migration_fills_only_null_session_rows(tmp_path):
    """세션이 이미 있는 DB에 sessionId가 NULL인 행이 생겼어도(수동 편집 등) 가장 최근 세션으로 채운다. 세션을 더 만들지 않는다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("INSERT INTO logs (user, assistant, emotion) VALUES ('u', 'a', 'neutral')")   # sessionId NULL
    conn.commit()
    ensure_schema(conn)
    assert conn.execute("SELECT sessionId FROM logs").fetchall() == [(1,)]
    assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1


def _make_session(db):
    """세션 하나를 더 만들어 현재로 둔다(SessionsMixin을 거치지 않는 원시 SQL — 로그 메서드만 시험한다). 새 세션 id 반환.
    updated_at은 먼 미래로 둬 '가장 최근 세션' 판정에서 항상 이긴다(복구 시험)."""
    db.connect(); db.close()
    raw = _raw()
    now = "2099-01-01 00:00:00"
    cur = raw.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) VALUES ('', ?, ?, 0)",
                      (now, now))
    raw.execute("UPDATE memoryState SET current_session_id = ? WHERE id = 1", (cur.lastrowid,))
    raw.commit()
    raw.close()
    return cur.lastrowid


# ── 현재 세션·상태(스펙 §3-4·§4-1) ───────────────────────────────────────────

def test_memory_state_reports_the_current_session_and_its_boundary(db):
    assert db.fetch_memory_state() == {"current_session_id": 1, "window_start_log_id": 0, "last_fact_log_id": 0}
    db.update_memory_window_start(7)                 # 세션 미지정 = 현재 세션
    db.advance_fact_watermark(5)
    assert db.fetch_memory_state() == {"current_session_id": 1, "window_start_log_id": 7, "last_fact_log_id": 5}
    assert _raw().execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 7


def test_window_start_moves_only_forward_and_follows_the_given_session(db):
    second = _make_session(db)
    db.update_memory_window_start(7, session_id=1)
    db.update_memory_window_start(5, session_id=1)
    raw = _raw()
    assert raw.execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 7
    assert raw.execute("SELECT window_start_log_id FROM sessions WHERE id = ?", (second,)).fetchone()[0] == 0
    db.update_memory_window_start(9, session_id=999)          # 없는 세션 — 아무것도 바꾸지 않는다
    assert db.fetch_memory_state() == {"current_session_id": second, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert _raw().execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 7


def test_broken_current_pointer_is_repaired(db):
    """DB 브라우저로 세션 행이 지워진 경우 — 포인터가 가리키는 세션이 없으면 가장 최근 세션으로, 하나도 없으면 빈 세션을 만든다."""
    db.insert_log("u", "a", "neutral")
    raw = _raw()
    raw.execute("DELETE FROM sessions")
    raw.commit()
    raw.close()
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert _raw().execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1
    _make_session(db)                                          # 세션 3이 현재
    raw = _raw()
    raw.execute("UPDATE memoryState SET current_session_id = 777 WHERE id = 1")
    raw.commit()
    raw.close()
    assert db.fetch_memory_state()["current_session_id"] == 3    # 가장 최근 세션으로


def test_session_exists_and_logs_exist(db):
    assert db.session_exists(1) is True and db.session_exists(2) is False and db.session_exists("x") is False
    a = db.insert_log("u", "a", "neutral")
    b = db.insert_log("u", "a", "neutral")
    assert db.logs_exist([a, b]) is True and db.logs_exist([]) is True
    assert db.delete_log(b) is True
    assert db.logs_exist([a, b]) is False


# ── 로그 기록·조회의 세션화(스펙 §4-1) ──────────────────────────────────────

def test_insert_log_binds_the_current_session_and_bumps_updated_at(db):
    log_id = db.insert_log("안녕", "반가워", "neutral", user_time="2026-10-08 10:00:00",
                           assistant_time="2026-10-08 10:00:05")
    row = db.get_log(log_id)
    assert row["session_id"] == 1
    assert set(row) == {"id", "user", "assistant", "emotion", "userTime", "assistantTime", "session_id"}
    raw = _raw()
    assert raw.execute("SELECT sessionId FROM logs WHERE id = ?", (log_id,)).fetchone()[0] == 1
    updated = raw.execute("SELECT updated_at FROM sessions WHERE id = 1").fetchone()[0]
    assert updated and len(updated) == 19 and updated != "2026-10-08 10:00:05"    # 기록 시각(지금)이지 클라 시각이 아니다


def test_insert_log_with_explicit_session_and_fallback_for_a_missing_one(db):
    db.insert_log("u", "a", "neutral")                       # 세션 1
    second = _make_session(db)                               # 현재 = 2
    old = db.insert_log("옛 대화 이어서", "응", "neutral", session_id=1)
    assert db.get_log(old)["session_id"] == 1
    orphan = db.insert_log("없는 세션", "응", "neutral", session_id=999)
    assert db.get_log(orphan)["session_id"] == second         # 없는 세션은 현재 세션으로(고아 행 방지)


def test_title_hint_fills_only_an_empty_title(db):
    db.insert_log("u", "a", "neutral", title_hint="")
    assert _raw().execute("SELECT title FROM sessions WHERE id = 1").fetchone()[0] == ""
    db.insert_log("u", "a", "neutral", title_hint="첫 말")
    db.insert_log("u", "a", "neutral", title_hint="둘째 말")
    assert _raw().execute("SELECT title FROM sessions WHERE id = 1").fetchone()[0] == "첫 말"


def test_fetch_logs_after_and_query_logs_are_scoped_to_a_session(db):
    db.insert_log("u1", "a1", "neutral", user_time="2026-10-08 10:00:00")
    db.insert_log("u2", "a2", "neutral", user_time="2026-10-08 10:01:00")
    second = _make_session(db)
    db.insert_log("u3", "a3", "neutral", user_time="2026-10-08 10:02:00")
    assert [p["user"] for p in db.fetch_logs_after(0)] == ["u3"]                     # 현재(세션 2)
    assert [p["user"] for p in db.fetch_logs_after(0, session_id=1)] == ["u1", "u2"]
    assert set(db.fetch_logs_after(0)[0]) == {"id", "user", "assistant", "toolTurn"}
    assert [r["user"] for r in db.query_logs()] == ["u3"]
    assert [r["user"] for r in db.query_logs(session_id=1)] == ["u2", "u1"]          # 최신순
    assert all(r["session_id"] == 1 for r in db.query_logs(session_id=1))
    assert db.query_logs(q="u1", session_id=second) == []                             # 검색도 세션 안에서만
    assert db.query_logs(q="u1", session_id=1)[0]["user"] == "u1"
    assert db.fetch_logs_after(0, session_id=999) == [] and db.query_logs(session_id=999) == []


def test_export_rows_can_be_filtered_by_session(db):
    db.insert_log("u1", "a1", "neutral")
    _make_session(db)
    db.insert_log("u2", "a2", "neutral")
    assert [r["user"] for r in db.fetch_logs_for_export(0, 10)] == ["u1", "u2"]            # None = 전체(내보내기만)
    assert [r["user"] for r in db.fetch_logs_for_export(0, 10, session_id=2)] == ["u2"]
    assert db.fetch_logs_for_export(0, 10)[0]["session_id"] == 1


def test_query_logs_session_filter_uses_the_session_index(db):
    db.insert_log("u", "a", "neutral")
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        plan = conn.execute(
            "EXPLAIN QUERY PLAN SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id "
            "FROM logs WHERE sessionId = ? ORDER BY userTime DESC, id DESC LIMIT ? OFFSET ?", (1, 10, 0)).fetchall()
    finally:
        conn.close()
    detail = " | ".join(row[-1] for row in plan)
    assert "idx_logs_session" in detail and "TEMP B-TREE" not in detail.upper()
