# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_sessions.py
# 대화 세션(스펙 2026-10-08 chat-sessions §3·§4-1) — sessions 표·logs.sessionId·현재 세션 포인터·이관·SessionsMixin·
# 세션화된 로그 메서드(실SQLite 왕복).
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.db import sql_schema
from Core.db.sql import DatabaseManager
from Core.db.sql_schema import ensure_schema
from Core.memory import session_service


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
    """세션 이전 DB: 로그 전부 → 세션 1(제목 = 첫 사용자 말), 전역 경계(2) → 세션 1의 경계, 옛 컬럼 DROP, 현재 세션 = 1,
    워터마크 그대로."""
    conn = _legacy_db(tmp_path / "old.db", logs=3, window_start=2)
    report = ensure_schema(conn)
    assert report["dropped"]["memoryState"] == ["window_start_log_id"]
    assert any("대화 세션 이관" in m and "3건" in m for m in report["migrated"])
    assert conn.execute("SELECT id, title, window_start_log_id, created_at, updated_at FROM sessions").fetchall() == [
        (1, "u1", 2, "2026-10-01 10:00:00", "2026-10-03 10:00:05")]
    assert conn.execute("SELECT COUNT(*) FROM logs WHERE sessionId = 1").fetchone()[0] == 3
    assert conn.execute("SELECT current_session_id, last_fact_log_id FROM memoryState WHERE id = 1").fetchone() == (1, 1)
    # 다시 돌려도 아무것도 바뀌지 않는다
    again = ensure_schema(conn)
    assert again["migrated"] == [] and again["dropped"] == {}
    assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1


def test_migration_titles_the_legacy_session_from_its_first_user_line(tmp_path):
    """이관 세션 제목 = 가장 오래된 관찰 아닌 사용자 말을 자동 제목 규칙(제어 문자 제거·공백 정규화·24자)으로 자른 것 —
    비워 두면 업그레이드 뒤 처음 보내는 말이 옛 기록 전체의 제목이 된다(스펙 2026-10-08 §3-3). 로그가 없으면 ''."""
    assert sql_schema._BACKGROUND_EVENT_USER == memory.BACKGROUND_EVENT_USER     # db 층이 복제한 관찰 표식
    conn = _legacy_db(tmp_path / "old.db", logs=0)
    line = "  옛날 대화의\n첫  질문\x07인데 제목으로 쓰기엔 꽤 긴 문장이에요"   # 앞 공백 — 복제본의 strip 드리프트도 잡는다
    for user in (memory.BACKGROUND_EVENT_USER, "   ", line, "나중 말"):         # 관찰 행·공백뿐인 행이 먼저 — 제목 후보가 아니다
        conn.execute("INSERT INTO logs (user, assistant, emotion) VALUES (?, '응', 'neutral')", (user,))
    conn.commit()
    ensure_schema(conn)
    title = conn.execute("SELECT title FROM sessions").fetchone()[0]
    assert title == "옛날 대화의 첫 질문인데 제목으로 쓰기엔 꽤" == session_service.auto_title(line)   # 24자
    empty = _legacy_db(tmp_path / "empty.db", logs=0)
    ensure_schema(empty)
    assert empty.execute("SELECT title FROM sessions").fetchall() == [("",)]


def test_migration_fills_only_null_session_rows(tmp_path):
    """세션이 이미 있는 DB에 sessionId가 NULL인 행이 생겼어도(수동 편집 등) 가장 최근 세션으로 채운다. 세션을 더 만들지 않는다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("INSERT INTO logs (user, assistant, emotion) VALUES ('u', 'a', 'neutral')")   # sessionId NULL
    conn.commit()
    ensure_schema(conn)
    assert conn.execute("SELECT sessionId FROM logs").fetchall() == [(1,)]
    assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1


def test_migration_repairs_rows_pointing_at_a_missing_session(tmp_path):
    """DB 브라우저로 sessionId를 없는 값으로 고친 행도 ensure_schema가 가장 최근 세션으로 되돌린다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("INSERT INTO logs (user, assistant, emotion, sessionId) VALUES ('u', 'a', 'neutral', 999)")
    conn.commit()
    ensure_schema(conn)
    assert conn.execute("SELECT sessionId FROM logs").fetchall() == [(1,)]


def test_migration_report_names_the_session_the_logs_moved_into(tmp_path):
    """이관 보고 줄의 세션 번호는 실제로 만든 세션 id다(고정 1이 아니다) — 세션 행만 지워진 DB는 AUTOINCREMENT라 다음 id가 2다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("INSERT INTO logs (user, assistant, emotion, sessionId) VALUES ('u', 'a', 'neutral', 1)")
    conn.execute("DELETE FROM sessions")
    conn.commit()
    report = ensure_schema(conn)
    assert report["migrated"] == ["대화 세션 이관: 로그 1건 → 세션 2"]
    assert conn.execute("SELECT sessionId FROM logs").fetchall() == [(2,)]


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
    log_id = db.insert_log("안녕", "반가워", "neutral", user_time="2025-01-01 10:00:00",
                           assistant_time="2025-01-01 10:00:05")
    row = db.get_log(log_id)
    assert row["session_id"] == 1
    assert set(row) == {"id", "user", "assistant", "emotion", "userTime", "assistantTime", "session_id"}
    raw = _raw()
    assert raw.execute("SELECT sessionId FROM logs WHERE id = ?", (log_id,)).fetchone()[0] == 1
    updated = raw.execute("SELECT updated_at FROM sessions WHERE id = 1").fetchone()[0]
    assert updated and len(updated) == 19 and updated != "2025-01-01 10:00:05"    # 기록 시각(지금)이지 클라 시각이 아니다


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


# ── 새 대화 시작·목록·전환·이름·삭제(스펙 §4-1) ─────────────────────────────

def _add_fact(db, content, sources):
    db.apply_fact_patch({"add": [{"content": content, "category": "event"}], "update": [], "delete": []},
                        source_log_ids=list(sources), watermark=db.fetch_memory_state()["last_fact_log_id"])


@pytest.fixture
def ticking_clock(monkeypatch):
    """insert_log·start_new_conversation의 기록 시각을 1초씩 올린다 — 같은 초에 묶이면 updated_at 정렬이 id 순으로 떨어져
    '마지막에 기록한 세션이 맨 위' 시험이 흔들린다."""
    from datetime import datetime, timedelta
    import Core.db.sql as sql_mod
    base = datetime(2026, 10, 8, 10, 0, 0)
    ticks = iter(range(1, 100_000))
    monkeypatch.setattr(sql_mod, "_now_str",
                        lambda: (base + timedelta(seconds=next(ticks))).strftime("%Y-%m-%d %H:%M:%S"))


def test_new_conversation_reuses_an_empty_session_and_otherwise_creates_one(db):
    assert db.start_new_conversation() == {"session_id": 1, "created": False, "boundary_log_id": 0}
    db.insert_log("u1", "a1", "neutral")
    db.insert_log("u2", "a2", "neutral")
    db.update_memory_window_start(1)
    out = db.start_new_conversation()
    assert out == {"session_id": 2, "created": True, "boundary_log_id": 2}
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert db.query_logs() == [] and len(db.query_logs(session_id=1)) == 2
    raw = _raw()
    assert raw.execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 1   # 옛 세션 경계 그대로
    assert db.start_new_conversation() == {"session_id": 2, "created": False, "boundary_log_id": 2}   # 빈 세션 재사용


def test_list_switch_rename(db, ticking_clock):
    db.insert_log("u1", "a1", "neutral", title_hint="첫 대화")
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral", title_hint="둘째 대화")
    db.insert_log("System:BackgroundEvent", "선톡", "neutral")
    out = db.list_sessions()
    assert out["current_session_id"] == 2
    assert [(s["id"], s["title"], s["count"]) for s in out["sessions"]] == [(2, "둘째 대화", 2), (1, "첫 대화", 1)]
    assert set(out["sessions"][0]) == {"id", "title", "created_at", "updated_at", "count"}
    assert db.switch_session(1) is True and db.fetch_memory_state()["current_session_id"] == 1
    assert db.switch_session(999) is False and db.fetch_memory_state()["current_session_id"] == 1
    assert db.rename_session(2, "바꾼 제목") is True and db.rename_session(999, "x") is False
    assert db.list_sessions()["sessions"][0]["title"] == "바꾼 제목"
    db.insert_log("u3", "a3", "neutral")                          # 현재(1)에 기록 → 1이 맨 위로
    assert [s["id"] for s in db.list_sessions()["sessions"]] == [1, 2]


def test_delete_session_removes_its_logs_and_extracted_facts_and_moves_the_pointer(db, monkeypatch):
    backups = []
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: backups.append(reason))
    db.insert_log("u1", "a1", "neutral")                          # 세션 1 — log 1
    _add_fact(db, "세션 1의 사실", [1])
    db.start_new_conversation()                                   # 세션 2
    db.insert_log("u2", "a2", "neutral")                          # log 2
    db.insert_log("u3", "a3", "neutral")                          # log 3
    _add_fact(db, "세션 2의 사실", [2])
    _add_fact(db, "두 세션에 걸친 사실", [1, 3])
    keep = db.insert_fact("직접 작성", "other")
    out = db.delete_session(2)
    assert out == {"ok": True, "current_session_id": 1, "deleted_logs": 2, "deleted_facts": 2}
    assert backups == ["delete-session"]
    assert [f["content"] for f in db.fetch_facts()] == ["세션 1의 사실", "직접 작성"]
    assert db.fetch_facts()[1]["id"] == keep
    assert db.query_logs(session_id=2) == [] and len(db.query_logs(session_id=1)) == 1
    assert _raw().execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 1
    assert db.delete_session(2) == {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
    assert db.delete_session("x")["ok"] is False
    assert backups == ["delete-session"]                          # 없는 id엔 백업도 없다


def test_deleting_a_non_current_session_keeps_the_pointer(db, monkeypatch):
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db.insert_log("u1", "a1", "neutral")                          # 세션 1
    db.start_new_conversation()                                   # 세션 2 = 현재
    db.insert_log("u2", "a2", "neutral")
    out = db.delete_session(1)
    assert out["ok"] is True and out["current_session_id"] == 2 and out["deleted_logs"] == 1
    assert db.fetch_memory_state()["current_session_id"] == 2
    assert [s["id"] for s in db.list_sessions()["sessions"]] == [2]


def test_deleting_the_last_session_leaves_an_empty_current_one(db):
    db.insert_log("u1", "a1", "neutral")
    out = db.delete_session(1)
    assert out["ok"] is True and out["current_session_id"] == 2
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert db.list_sessions()["sessions"][0]["count"] == 0


def test_delete_all_logs_wipes_every_session_and_leaves_one_empty(db):
    db.insert_log("u1", "a1", "neutral")
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral")
    _add_fact(db, "추출", [2])
    db.insert_fact("직접", "other")
    db.advance_fact_watermark(2)
    assert db.delete_all_logs() is True
    assert db.query_logs() == [] and db.fetch_logs_for_export(0, 10) == []
    assert [f["origin"] for f in db.fetch_facts()] == ["user"]
    assert db.fetch_memory_state() == {"current_session_id": 3, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert _raw().execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1


def test_pointer_repair_prefers_the_most_recently_used_session(db, ticking_clock, monkeypatch):
    """현재 세션을 지우면 id가 큰 세션이 아니라 마지막에 기록한 세션으로 간다(updated_at DESC, id DESC)."""
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db.insert_log("u1", "a1", "neutral")                          # 세션 1
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral")                          # 세션 2
    db.start_new_conversation()
    db.insert_log("u3", "a3", "neutral")                          # 세션 3 = 현재
    assert db.switch_session(1) is True
    db.insert_log("u4", "a4", "neutral")                          # 세션 1이 가장 최근에 쓰였다
    assert db.switch_session(3) is True
    out = db.delete_session(3)
    assert out["ok"] is True and out["current_session_id"] == 1    # 2(id가 더 큼)가 아니라 1
    assert db.fetch_memory_state()["current_session_id"] == 1
