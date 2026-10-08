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
