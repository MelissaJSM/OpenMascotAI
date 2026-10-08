# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_log_added.py
# 로그 기록 즉시 푸시(log_added) — 클라 로그창 실시간 갱신(2026-09-11).
#
# record_log(..., ws=websocket)가 DB insert 직후 저장된 행 그대로를
#   {op:"log_added", log:{id, user, assistant, emotion, userTime, assistantTime, session_id}}
# 로 그 연결에 보낸다. log 필드는 log_query_result.logs[] 원소와 같은 모양(클라 LogData).
# ws 미지정(None)이면 기존처럼 기록만 한다. 푸시 실패·DB 실패는 기록·응답을 막지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sqlite3
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.server.handlers.common import record_log


class FakeWebSocket:
    def __init__(self, fail=False):
        self.sent = []
        self.fail = fail
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        if self.fail:
            raise RuntimeError("socket closed")
        self.sent.append(obj)


@pytest.fixture
def db_env(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()


def _rows():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT * FROM logs ORDER BY id")]
    finally:
        conn.close()


# ── DatabaseManager.get_log ──────────────────────────────────────

def test_get_log_returns_client_row_shape(db_env):
    log_id = DatabaseManager().insert_log("질문", "응답", "Happy",
                                          user_time="2026-01-01 10:00:00",
                                          assistant_time="2026-01-01 10:00:05")
    row = DatabaseManager().get_log(log_id)
    assert row == {
        "id": log_id, "user": "질문", "assistant": "응답", "emotion": "Happy",
        "userTime": "2026-01-01 10:00:00", "assistantTime": "2026-01-01 10:00:05", "session_id": 1,
    }


def test_get_log_missing_returns_none(db_env):
    assert DatabaseManager().get_log(9999) is None


# ── record_log → log_added ───────────────────────────────────────

def test_record_log_pushes_saved_row_as_log_added(db_env):
    ws = FakeWebSocket()
    asyncio.run(record_log("안녕", "반가워", "Happy",
                           user_time="2026-01-01 10:00:00", ws=ws))

    rows = _rows()
    assert len(rows) == 1
    assert ws.sent == [{
        "op": "log_added",
        "log": {
            "id": rows[0]["id"], "user": "안녕", "assistant": "반가워", "emotion": "Happy",
            "userTime": "2026-01-01 10:00:00", "assistantTime": rows[0]["assistantTime"], "session_id": 1,
        },
    }]
    assert ws.sent[0]["log"]["assistantTime"]   # 서버가 채운 시각이 그대로 실려 온다


def test_record_log_without_ws_only_records(db_env):
    asyncio.run(record_log("안녕", "반가워", "Neutral"))
    assert len(_rows()) == 1


def test_record_log_push_failure_keeps_row_and_does_not_raise(db_env):
    ws = FakeWebSocket(fail=True)
    asyncio.run(record_log("안녕", "반가워", "Neutral", ws=ws))
    assert len(_rows()) == 1
    assert ws.sent == []


def test_record_log_db_failure_pushes_nothing(db_env, monkeypatch):
    monkeypatch.setattr(DatabaseManager, "insert_log", lambda self, *a, **k: None)
    ws = FakeWebSocket()
    asyncio.run(record_log("안녕", "반가워", "Neutral", ws=ws))
    assert ws.sent == []
    assert _rows() == []
