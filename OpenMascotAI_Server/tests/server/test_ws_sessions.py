# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_sessions.py
# 대화 세션(스펙 2026-10-08 chat-sessions §4-2·§5-1) — record_log의 세션·자동 제목, 턴이 시작 때 읽은 세션으로 기록,
# WS op session_list/switch/rename/delete, log_query_result의 session_id.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sqlite3
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat_handler
from Core.db.sql import DatabaseManager
from Core.memory.facts import BACKGROUND_EVENT_USER
from Core.server.handlers.common import record_log


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def db_env(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    return db


def _rows():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT id, user, sessionId FROM logs ORDER BY id")]
    finally:
        conn.close()


def _titles(db):
    return {s["id"]: s["title"] for s in db.list_sessions()["sessions"]}


# ── record_log(스펙 §4-2·§4-3) ────────────────────────────────────────────────

def test_record_log_uses_the_given_session_and_fills_its_title(db_env):
    db = db_env
    db.insert_log("먼저", "응", "neutral")                       # 세션 1(제목 없음 — 힌트 없이 넣었다)
    db.start_new_conversation()                                  # 세션 2가 현재
    ws = FakeWebSocket()
    asyncio.run(record_log("옛 대화 이어서\n둘째  줄", "응", "Neutral", ws=ws, session_id=1))
    assert ws.sent[0]["log"]["session_id"] == 1
    assert _titles(db)[1] == "옛 대화 이어서 둘째 줄"              # 세션 1 제목 자동(24자 안)
    asyncio.run(record_log("새 세션 말", "응", "Neutral", ws=ws))    # 미지정 → 현재(2)
    assert ws.sent[1]["log"]["session_id"] == 2 and _titles(db)[2] == "새 세션 말"


def test_record_log_background_rows_do_not_title_the_session(db_env):
    asyncio.run(record_log(BACKGROUND_EVENT_USER, "먼저 말 걸기", "Neutral"))
    assert _titles(db_env) == {1: ""}
    asyncio.run(record_log("진짜 사용자 말", "응", "Neutral"))
    assert _titles(db_env) == {1: "진짜 사용자 말"}


# ── 턴은 시작 때 읽은 세션에 기록한다(스펙 §4-2) ──────────────────────────────

@pytest.fixture
def chat_env(db_env, monkeypatch):
    """순수 대화 경로 대역(tests/server/test_server_logging.chat_env와 같다) — fetch_chat_context 대역이 view_info에 세션 1을 적는다."""
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False, raising=False)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(chat_handler.analyzer, "analyze_emotion", lambda text: "Joy")

    def fake_fetch(db, tokenizer, ctx, **kw):
        kw["view_info"]["session_id"] = 1          # 턴 시작 때 읽은 세션 = 1
        return [], ""

    monkeypatch.setattr(chat_handler.memory, "fetch_chat_context", fake_fetch)
    monkeypatch.setattr(chat_handler.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat_handler, "generate_llm_response", lambda **kw: "답이에요")
    return db_env


def test_plain_chat_records_into_the_session_read_at_turn_start(chat_env):
    db = chat_env
    db.insert_log("먼저", "응", "neutral")
    db.start_new_conversation()                                  # 답하는 사이 세션이 2로 바뀌었다고 치자
    asyncio.run(chat_handler.handle_chat(FakeWebSocket(), {"text": "옛 대화 이어서"}))
    rows = _rows()
    assert rows[-1]["user"] == "옛 대화 이어서" and rows[-1]["sessionId"] == 1
