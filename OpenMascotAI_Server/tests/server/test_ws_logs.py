# ──────────────────────────────────────────────────────────────────────────────
# tests/test_ws_logs.py
# 클라이언트용 로그 WS op 3종(log_query / log_delete / log_delete_all) 테스트.
#
# 2단계 Unity 클라이언트가 이 계약에 맞춰 구현되므로 형태를 정확히 고정한다:
#   log_query      요청 {op, data:{request_id, limit, offset}}
#                  응답 {op:"log_query_result", request_id, logs:[...]}
#   log_delete     요청 {op, data:{request_id, log_id}}
#                  응답 {op:"log_delete_result", request_id, ok}
#   log_delete_all 요청 {op, data:{request_id}}
#                  응답 {op:"log_delete_all_result", request_id, ok}
# request_id는 문자열 에코(없으면 빈 문자열), 응답의 request_id는 최상위 필드.
# DB 실패 시에도 클라이언트가 항상 응답을 받아야 한다 (fire-and-forget 방지).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sqlite3
from types import SimpleNamespace

import pytest

import Core.server.handlers.logs as logs_handler
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def db_env(tmp_path, monkeypatch):
    """테스트 전용 SQLite 파일 DB. 스키마를 미리 보장한다."""
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()


def _insert(user, assistant, user_time):
    log_id = DatabaseManager().insert_log(user, assistant, "Neutral",
                                          user_time=user_time)
    assert log_id is not None
    return log_id


def _fetch_logs():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT * FROM logs ORDER BY id")]
    finally:
        conn.close()


def _fetch_memory_state():
    """(현재 세션의 경계, 워터마크) — 경계는 sessions 표에 있다(스펙 2026-10-08 §3)."""
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        return conn.execute(
            "SELECT s.window_start_log_id, m.last_fact_log_id FROM memoryState m "
            "JOIN sessions s ON s.id = m.current_session_id WHERE m.id = 1").fetchone()
    finally:
        conn.close()


# ── log_query ────────────────────────────────────────────────────

def test_log_query_returns_logs_with_request_id(db_env):
    _insert("첫 질문", "첫 응답", "2026-01-01 10:00:00")
    _insert("둘째 질문", "둘째 응답", "2026-01-01 11:00:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(
        ws, {"request_id": "r1", "limit": 0, "offset": 0}))

    assert len(ws.sent) == 1
    res = ws.sent[0]
    assert res["op"] == "log_query_result"
    assert res["request_id"] == "r1"          # 최상위 필드로 에코
    assert len(res["logs"]) == 2
    # userTime DESC — 최신이 먼저
    assert res["logs"][0]["user"] == "둘째 질문"
    assert res["logs"][1]["user"] == "첫 질문"
    # 계약 키 7종 정확히 (피드백 필드 3종은 기능 제거로 소멸, session_id는 대화 세션 2026-10-08)
    assert set(res["logs"][0]) == {
        "id", "user", "assistant", "emotion", "userTime", "assistantTime", "session_id",
    }


def test_log_query_missing_request_id_echoes_empty_string(db_env):
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {}))

    res = ws.sent[0]
    assert res["op"] == "log_query_result"
    assert res["request_id"] == ""
    assert res["logs"] == []


def test_log_query_nonstring_request_id_echoed_as_string(db_env):
    """비문자열 request_id(int 등)는 str() 변환 에코 — 클라이언트 직렬화 편차 방어."""
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": 123}))

    res = ws.sent[0]
    assert res["op"] == "log_query_result"
    assert res["request_id"] == "123"


def test_log_query_pagination(db_env):
    _insert("q1", "a1", "2026-01-01 10:00:00")
    _insert("q2", "a2", "2026-01-01 11:00:00")
    _insert("q3", "a3", "2026-01-01 12:00:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(
        ws, {"request_id": "r2", "limit": 1, "offset": 1}))

    res = ws.sent[0]
    assert len(res["logs"]) == 1
    assert res["logs"][0]["user"] == "q2"     # 최신순 2번째


def test_log_query_invalid_limit_offset_treated_as_zero(db_env):
    _insert("q1", "a1", "2026-01-01 10:00:00")
    _insert("q2", "a2", "2026-01-01 11:00:00")

    ws = FakeWebSocket()
    # 비정상 limit("abc")·음수 offset → 0 취급 = 전체 조회
    asyncio.run(logs_handler.handle_log_query(
        ws, {"request_id": "r3", "limit": "abc", "offset": -5}))

    assert len(ws.sent[0]["logs"]) == 2


def test_log_query_caps_at_max_rows(db_env):
    """limit 0(전체 요청)이어도 LOG_QUERY_MAX_ROWS(2000)행으로 잘려야 한다 — 최신순 그대로.
    실제 행(2100)이 상한을 넘으므로 truncated=true여야 한다."""
    total = logs_handler.LOG_QUERY_MAX_ROWS + 100
    for i in range(total):
        day = 1 + i // 1440
        hh, mm = (i % 1440) // 60, i % 60
        _insert(f"q{i}", f"a{i}", f"2026-01-{day:02d} {hh:02d}:{mm:02d}:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(
        ws, {"request_id": "cap1", "limit": 0, "offset": 0}))

    res = ws.sent[0]
    assert len(res["logs"]) == logs_handler.LOG_QUERY_MAX_ROWS
    assert res["truncated"] is True
    # 최신순 유지 — 가장 나중에 넣은 q(total-1)이 맨 앞
    assert res["logs"][0]["user"] == f"q{total - 1}"
    assert res["logs"][-1]["user"] == f"q{total - logs_handler.LOG_QUERY_MAX_ROWS}"


def test_log_query_over_cap_limit_clamped_to_max(db_env):
    """limit이 상한보다 크게 와도 상한으로 잘린다. 실제 행(5)이 상한보다 적으면 truncated=false."""
    for i in range(5):
        _insert(f"q{i}", f"a{i}", f"2026-01-01 10:0{i}:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(
        ws, {"request_id": "cap2", "limit": logs_handler.LOG_QUERY_MAX_ROWS + 500, "offset": 0}))

    res = ws.sent[0]
    assert len(res["logs"]) == 5   # 실제 행이 상한보다 적으면 그대로
    assert res["truncated"] is False


def test_log_query_not_truncated_when_rows_under_limit(db_env):
    """행 100개(<2000)면 truncated=false."""
    for i in range(100):
        day = 1 + i // 24
        hh, mm = (i % 24), i % 60
        _insert(f"q{i}", f"a{i}", f"2026-01-{day:02d} {hh:02d}:{mm:02d}:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(
        ws, {"request_id": "r100", "limit": 0, "offset": 0}))

    res = ws.sent[0]
    assert len(res["logs"]) == 100
    assert res["truncated"] is False


# ── log_query 검색 q(K7 로그창 검색 칸) — 응답 계약 불변, q가 없거나 비면 기존 동작 ───────────────────────────

def test_log_query_with_q_filters_both_sides(db_env):
    _insert("커피 마셨어", "좋네요", "2026-01-01 10:00:00")
    _insert("점심 뭐 먹지", "커피는 별로예요", "2026-01-01 11:00:00")
    _insert("저녁", "밥", "2026-01-01 12:00:00")
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "s1", "q": "커피"}))
    res = ws.sent[0]
    assert res["request_id"] == "s1" and res["truncated"] is False
    assert [r["user"] for r in res["logs"]] == ["점심 뭐 먹지", "커피 마셨어"]
    assert set(res) == {"op", "request_id", "logs", "truncated", "window_start_log_id", "session_id"}


@pytest.mark.parametrize("q", ["", "   ", 123, None, ["커피"]])
def test_log_query_blank_or_non_string_q_is_ignored(db_env, q):
    _insert("커피", "a", "2026-01-01 10:00:00")
    _insert("차", "b", "2026-01-01 11:00:00")
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "s2", "q": q}))
    assert len(ws.sent[0]["logs"]) == 2


def test_log_query_search_skips_the_background_marker(db_env):
    """먼저 건넨 말의 user 칸 표식(System:BackgroundEvent)은 검색 대상이 아니다 — 캐릭터 말은 찾는다."""
    _insert("System:BackgroundEvent", "화면 보니 코딩 중이시네요", "2026-01-01 10:00:00")
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"q": "Background"}))
    assert ws.sent[0]["logs"] == []
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"q": "코딩"}))
    assert len(ws.sent[0]["logs"]) == 1


def test_log_query_search_term_is_capped(db_env):
    """검색어는 앞 LOG_QUERY_Q_MAX_CHARS자까지만 쓴다(과도한 입력 방어) — 오류 없이 응답한다."""
    _insert("a" * 10, "b", "2026-01-01 10:00:00")
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"q": "a" * (logs_handler.LOG_QUERY_Q_MAX_CHARS + 50)}))
    assert ws.sent[0]["op"] == "log_query_result" and ws.sent[0]["logs"] == []


def test_log_query_db_failure_still_replies_empty_logs(db_env, monkeypatch):
    def boom(self, *args, **kwargs):
        raise RuntimeError("DB 죽음")

    monkeypatch.setattr(logs_handler.DatabaseManager, "query_logs", boom)

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "r4"}))

    # window_start_log_id(보고서 F3 — 추가 필드)와 session_id(대화 세션 2026-10-08)는 로그 조회가 실패해도 따로 읽어 싣는다
    assert ws.sent[0] == {"op": "log_query_result", "request_id": "r4",
                          "logs": [], "truncated": False, "window_start_log_id": 0, "session_id": 1}


# ── log_delete ───────────────────────────────────────────────────

def test_log_delete_removes_row(db_env):
    keep_id = _insert("남길 질문", "남길 응답", "2026-01-01 10:00:00")
    target_id = _insert("지울 질문", "지울 응답", "2026-01-01 11:00:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete(
        ws, {"request_id": "d1", "log_id": target_id}))

    assert ws.sent[0] == {"op": "log_delete_result", "request_id": "d1",
                          "ok": True}
    rows = _fetch_logs()
    assert [r["id"] for r in rows] == [keep_id]


def test_log_delete_missing_id_ok_false(db_env):
    _insert("q", "a", "2026-01-01 10:00:00")

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete(
        ws, {"request_id": "d2", "log_id": 99999}))

    assert ws.sent[0] == {"op": "log_delete_result", "request_id": "d2",
                          "ok": False}
    assert len(_fetch_logs()) == 1


def test_log_delete_invalid_id_ok_false(db_env):
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete(
        ws, {"request_id": "d3", "log_id": None}))

    assert ws.sent[0] == {"op": "log_delete_result", "request_id": "d3",
                          "ok": False}


def test_log_delete_db_failure_still_replies_ok_false(db_env, monkeypatch):
    def boom(self, *args, **kwargs):
        raise RuntimeError("DB 죽음")

    monkeypatch.setattr(logs_handler.DatabaseManager, "delete_log", boom)

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete(
        ws, {"request_id": "d4", "log_id": 1}))

    assert ws.sent[0] == {"op": "log_delete_result", "request_id": "d4",
                          "ok": False}


# ── log_delete_all ───────────────────────────────────────────────

def test_log_delete_all_resets_memory_state(db_env):
    _insert("q1", "a1", "2026-01-01 10:00:00")
    _insert("q2", "a2", "2026-01-01 11:00:00")
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.execute("UPDATE sessions SET window_start_log_id = 7")
    conn.execute("UPDATE memoryState SET last_fact_log_id = 5 WHERE id = 1")
    conn.commit()
    conn.close()

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete_all(ws, {"request_id": "da1"}))

    assert ws.sent[0] == {"op": "log_delete_all_result", "request_id": "da1",
                          "ok": True}
    assert _fetch_logs() == []
    assert _fetch_memory_state() == (0, 0)
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1      # 빈 세션 하나만 남는다
    finally:
        conn.close()


def test_log_delete_all_partial_failure_is_atomic(db_env, monkeypatch):
    """memoryState UPDATE 단계에서 결함 주입 — logs 삭제까지 원상 복구돼야 하고
    (한 트랜잭션), 클라이언트는 ok=false 응답을 받아야 한다."""
    _insert("q1", "a1", "2026-01-01 10:00:00")

    class FaultyCursor:
        def __init__(self, real):
            self._real = real

        def execute(self, sql, *args):
            if sql.strip().upper().startswith("UPDATE MEMORYSTATE"):
                raise sqlite3.OperationalError("주입된 결함")
            return self._real.execute(sql, *args)

        def __getattr__(self, name):
            return getattr(self._real, name)

    orig_cursor = DatabaseManager._cursor

    def faulty_cursor(self):
        real = orig_cursor(self)
        return FaultyCursor(real) if real is not None else None

    monkeypatch.setattr(logs_handler.DatabaseManager, "_cursor", faulty_cursor)

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete_all(ws, {"request_id": "da2"}))

    assert ws.sent[0] == {"op": "log_delete_all_result", "request_id": "da2",
                          "ok": False}
    assert len(_fetch_logs()) == 1            # DELETE도 롤백됨


def test_log_delete_all_db_failure_still_replies_ok_false(db_env, monkeypatch):
    def boom(self, *args, **kwargs):
        raise RuntimeError("DB 죽음")

    monkeypatch.setattr(logs_handler.DatabaseManager, "delete_all_logs", boom)

    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_delete_all(ws, {"request_id": "da3"}))

    assert ws.sent[0] == {"op": "log_delete_all_result", "request_id": "da3",
                          "ok": False}


# ── 디스패처 배선 가드 ───────────────────────────────────────────
# Task 7(ws_loop 분리) 이후 op 분기는 app.py 인라인이 아니라
# Core/server/ws_loop.py의 HANDLERS 딕셔너리에 있다.

def test_dispatcher_wires_log_ops(monkeypatch):
    """ws_loop.HANDLERS에 로그 op 3종이 각 handlers 함수로 배선돼 있어야 한다."""
    import Core.server.ws_loop as ws_loop

    for op, fn in (("log_query", "handle_log_query"),
                   ("log_delete", "handle_log_delete"),
                   ("log_delete_all", "handle_log_delete_all")):
        assert op in ws_loop.HANDLERS, f"{op} 분기가 ws_loop.HANDLERS에 없음"

    ws = FakeWebSocket()
    conn = SimpleNamespace(client_id="c1", waiter_key="c1:x")
    for op, fn in (("log_query", "handle_log_query"),
                   ("log_delete", "handle_log_delete"),
                   ("log_delete_all", "handle_log_delete_all")):
        calls = []

        async def spy(websocket, data, _calls=calls):
            _calls.append((websocket, data))

        assert getattr(ws_loop, fn) is getattr(logs_handler, fn)
        monkeypatch.setattr(ws_loop, fn, spy)
        asyncio.run(ws_loop.HANDLERS[op](ws, conn, {"request_id": "r1"}))
        assert calls == [(ws, {"request_id": "r1"})], \
            f"{op} 분기가 {fn}(websocket, data)로 호출되지 않음"
