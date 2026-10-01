# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_loop_bg.py
# 연결 루프의 하루 첫 인사(op greeting, 보고서 F22)와 외부 트리거(서버가 넣는 op notify, F23).
#   · 둘 다 선톡처럼 큐에서 기다리다 사용자 chat이 오면 시작 전에 걸러지고(인사는 greeting_result superseded, 알림은 프레임 없음),
#     채팅처럼 채팅 활동(turn_activity)으로 세어 기동 프리픽스 워밍업·기억 추출이 양보한다.
#   · notify는 클라가 보내면 무시하고, enqueue_server_op로만 연결별 큐에 들어간다(살아 있는 연결 수를 돌려준다).
#   · notify 발화는 그 연결이 마지막으로 보낸 tts(조용한 모드) 값을 따른다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
from types import SimpleNamespace

import pytest
from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.server import prefix_warmup, turn_activity


class ScriptedWebSocket:
    """receive_text가 스크립트된 메시지를 차례로 돌려주고, 다 쓰면 WebSocketDisconnect. 'WAIT'은 gate를 기다린다."""

    def __init__(self, incoming):
        self.incoming = list(incoming)
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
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

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def quiet_manager(monkeypatch):
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)


def _run(ws, client_id="c1"):
    """연결 하나를 끝까지 돌린다 — 게이트를 아무도 안 세우는 결함이면 매달리지 않고 5초 안에 실패한다."""
    asyncio.run(asyncio.wait_for(ws_loop.run_connection(ws, client_id), 5))


def test_greeting_and_notify_are_wired():
    assert {"greeting", "notify"} <= set(ws_loop.HANDLERS)


def test_greeting_counts_as_chat_activity_while_it_runs(quiet_manager, monkeypatch):
    seen = []

    async def greeting(ws, conn, data):
        seen.append((turn_activity.count(), prefix_warmup._YieldToChat().is_set()))
        ws.gate.set()                       # 처리가 끝난 뒤에야 소켓이 닫힌다

    monkeypatch.setitem(ws_loop.HANDLERS, "greeting", greeting)
    _run(ScriptedWebSocket([{"op": "greeting", "data": {}}, "WAIT"]))
    # 인사가 도는 동안 채팅 활동 1 — 기동 프리픽스 워밍업이 취소 신호를 보고 모델을 내준다(기억 추출도 양보)
    assert seen == [(1, True)]
    assert turn_activity.count() == 0


@pytest.fixture
def resumes(monkeypatch):
    """끝난 인사·외부 트리거 뒤의 워밍업 다시 데우기 요청을 기록만 한다(채팅 활동 수와 함께)."""
    calls = []
    monkeypatch.setattr(ws_loop.prefix_warmup, "resume_if_cut", lambda: calls.append(turn_activity.count()))
    return calls


def test_finished_greeting_asks_the_cut_warmup_to_resume(quiet_manager, monkeypatch, resumes):
    """인사(슬롯 1)가 워밍업을 끊었어도 끝난 뒤 다시 데우게 한다 — 채팅 활동이 0일 때 한 번."""
    async def greeting(ws, conn, data):
        ws.gate.set()

    monkeypatch.setitem(ws_loop.HANDLERS, "greeting", greeting)
    _run(ScriptedWebSocket([{"op": "greeting", "data": {}}, "WAIT"]))
    assert resumes == [0]


def test_finished_chat_does_not_ask_for_a_rewarm(quiet_manager, monkeypatch, resumes):
    """채팅 턴은 자기 프리픽스를 직접 평가한다 — 다시 데울 일이 없다."""
    async def chat(ws, conn, data):
        ws.gate.set()

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", chat)
    _run(ScriptedWebSocket([{"op": "chat", "data": {"text": "안녕"}}, "WAIT"]))
    assert resumes == []


def test_chat_supersedes_a_queued_greeting(quiet_manager, monkeypatch, resumes):
    calls = []

    async def observe(ws, conn, data):
        calls.append("observe")
        ws.gate.set()
        await asyncio.sleep(0.1)            # 그사이 리더가 greeting·chat을 큐에 넣는다

    async def greeting(ws, conn, data):
        calls.append("greeting")

    async def chat(ws, conn, data):
        calls.append("chat")
        ws.gate.set()

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", observe)
    monkeypatch.setitem(ws_loop.HANDLERS, "greeting", greeting)
    monkeypatch.setitem(ws_loop.HANDLERS, "chat", chat)
    ws = ScriptedWebSocket([{"op": "observe", "data": {}}, "WAIT",
                            {"op": "greeting", "data": {}}, {"op": "chat", "data": {"text": "안녕"}}, "WAIT"])
    _run(ws)
    assert calls == ["observe", "chat"]
    results = [m for m in ws.sent if m.get("op") == "greeting_result"]
    assert len(results) == 1 and results[0]["spoken"] is False and results[0]["reason"] == "superseded"
    assert turn_activity.count() == 0
    assert resumes == []            # 걸러진 인사가 끝날 때는 chat이 아직 기다린다 — 그 chat이 프리픽스를 채운다


def test_client_sent_notify_is_ignored(quiet_manager, monkeypatch):
    calls = []

    async def notify(ws, conn, data):
        calls.append(data)

    monkeypatch.setitem(ws_loop.HANDLERS, "notify", notify)
    _run(ScriptedWebSocket([{"op": "notify", "data": {"content": "x"}}]))
    assert calls == [] and turn_activity.count() == 0


def test_server_queued_notify_uses_the_connection_quiet_mode(quiet_manager, monkeypatch, resumes):
    """서버가 넣은 notify는 그 연결이 마지막으로 보낸 tts 값을 따르고 source="notify"로 알림 경로를 탄다.
    끝나면 인사처럼 워밍업 다시 데우기를 한 번 요청한다."""
    queued, seen = [], []

    async def observe(ws, conn, data):
        queued.append(ws_loop.enqueue_server_op("notify", {"app_name": "외부 알림", "content": "빌드 끝"}))
        queued.append(turn_activity.count())

    async def fake_notification(ws, client_id, data, conn_key="", source="notification"):
        seen.append((client_id, data, source))
        ws.gate.set()

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", observe)
    monkeypatch.setattr(ws_loop, "handle_notification", fake_notification)
    ws = ScriptedWebSocket([{"op": "observe", "data": {"image_id": "f.jpg", "tts": False}}, "WAIT"])
    _run(ws)
    assert queued == [1, 1]                                      # 살아 있는 연결 1개, 채팅 활동으로 센다
    assert seen == [("c1", {"app_name": "외부 알림", "content": "빌드 끝", "tts": False}, "notify")]
    assert turn_activity.count() == 0
    assert resumes == [0]


def test_enqueue_without_live_connections_returns_zero(quiet_manager):
    _run(ScriptedWebSocket([]))    # 끝난 연결은 명부에서 빠진다
    assert ws_loop.enqueue_server_op("notify", {"content": "x"}) == 0
    assert turn_activity.count() == 0


def test_dropped_backlog_gives_back_activity_for_greeting_and_notify():
    queue = asyncio.Queue()
    for op in ("greeting", "notify", "chat"):
        turn_activity.begin()
        queue.put_nowait((op, {}, 0))
    ws_loop._drop_backlog(queue)
    assert turn_activity.count() == 0 and queue.empty()
