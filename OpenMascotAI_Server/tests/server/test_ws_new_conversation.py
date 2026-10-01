# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_new_conversation.py
# 새 대화 시작(보고서 F3) — WS op new_conversation → new_conversation_result{request_id, ok, boundary_log_id}.
# 연결별 큐를 거쳐 진행 중인 턴이 끝난 뒤에 처리되고(그 턴의 로그까지 맥락에서 빠진다), 기록·사실은 그대로다.
# 로그 조회 응답의 window_start_log_id(추가 필드)로 클라가 구분선을 그린다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
from types import SimpleNamespace

import pytest
from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.db.sql import DatabaseManager
from Core.server.handlers import conversation, logs as logs_handler


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


class ScriptedWebSocket(FakeWebSocket):
    """receive_text가 스크립트된 메시지를 차례로 돌려준다. 'WAIT'은 gate가 세워질 때까지 멈춘다."""

    def __init__(self, incoming):
        super().__init__()
        self.incoming = list(incoming)
        self.gate = asyncio.Event()

    async def receive_text(self):
        while self.incoming:
            item = self.incoming.pop(0)
            if item == "WAIT":
                await self.gate.wait()
                self.gate.clear()
                continue
            return json.dumps(item)
        raise WebSocketDisconnect()


@pytest.fixture
def quiet_manager(monkeypatch):
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)


def _insert(n):
    for i in range(n):
        assert DatabaseManager().insert_log(f"질문{i}", f"답{i}", "neutral") is not None


def test_handler_moves_the_boundary_and_replies(quiet_manager):
    _insert(2)
    ws = FakeWebSocket()
    asyncio.run(conversation.handle_new_conversation(ws, {"request_id": "n1"}))
    assert ws.sent == [{"op": "new_conversation_result", "request_id": "n1", "ok": True, "boundary_log_id": 2}]
    assert DatabaseManager().fetch_memory_state() == {"window_start_log_id": 2, "last_fact_log_id": 0}
    assert len(DatabaseManager().query_logs()) == 2


def test_handler_reports_failure_without_request_id(quiet_manager, monkeypatch):
    monkeypatch.setattr(DatabaseManager, "start_new_conversation", lambda self: None)
    ws = FakeWebSocket()
    asyncio.run(conversation.handle_new_conversation(ws, {}))
    assert ws.sent == [{"op": "new_conversation_result", "request_id": "", "ok": False, "boundary_log_id": None}]


def test_op_is_wired_in_the_dispatch_table():
    assert "new_conversation" in ws_loop.HANDLERS


def test_op_waits_for_the_running_turn_and_covers_its_log(quiet_manager, monkeypatch):
    """연결별 큐 — 진행 중인 chat 턴이 끝나 로그를 남긴 뒤에 경계를 옮긴다(새 대화가 그 턴까지 비운다)."""
    order = []

    async def chat(ws, conn, data):
        ws.gate.set()
        await asyncio.sleep(0.05)
        DatabaseManager().insert_log(data["text"], "답", "neutral")
        order.append("chat")

    real = ws_loop.HANDLERS["new_conversation"]

    async def new_conversation(ws, conn, data):
        order.append("new_conversation")
        await real(ws, conn, data)
        ws.gate.set()                   # 처리가 끝난 뒤에야 소켓이 닫힌다(닫히면 큐에 남은 op는 버려진다)

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", chat)
    monkeypatch.setitem(ws_loop.HANDLERS, "new_conversation", new_conversation)
    ws = ScriptedWebSocket([{"op": "chat", "data": {"text": "a"}}, "WAIT",
                            {"op": "new_conversation", "data": {"request_id": "n2"}}, "WAIT"])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert order == ["chat", "new_conversation"]
    results = [m for m in ws.sent if m.get("op") == "new_conversation_result"]
    assert results == [{"op": "new_conversation_result", "request_id": "n2", "ok": True, "boundary_log_id": 1}]


def test_log_query_carries_the_current_boundary(quiet_manager):
    """로그 조회 응답은 지금 경계(window_start_log_id)를 싣는다 — 클라가 '여기부터 캐릭터가 기억하는 대화' 구분선을 그린다."""
    _insert(3)
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "q"}))
    assert ws.sent[0]["window_start_log_id"] == 0
    asyncio.run(conversation.handle_new_conversation(FakeWebSocket(), {}))
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "q"}))
    res = ws.sent[0]
    assert res["window_start_log_id"] == 3 and len(res["logs"]) == 3
    assert set(res) == {"op", "request_id", "logs", "truncated", "window_start_log_id"}
