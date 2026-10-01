# tests/server/test_ws_loop.py
import asyncio
import json
from types import SimpleNamespace

import pytest
from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.jarvis.tool_waiter import tool_waiter


class ScriptedWebSocket:
    """receive_text가 스크립트된 메시지를 차례로 돌려주고, 다 쓰면 WebSocketDisconnect.
    incoming에 'WAIT'를 넣으면 gate가 set될 때까지 멈춘다(핸들러 진행 중 수신 시나리오)."""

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
            return json.dumps(item) if not isinstance(item, str) else item
        raise WebSocketDisconnect()

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def loop_env(monkeypatch):
    calls = []
    seen = []
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: seen.append(cid))
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)
    monkeypatch.setattr(ws_loop, "gpu_report", lambda: {"gpus": [{"gpu": 0}], "auto_roles": []})

    async def fake_chat(ws, conn, data):
        calls.append(("chat", data.get("text")))
        if data.get("slow"):
            # 진행 중 tool_result 수신 시나리오 — 대기표에 등록하고 리더가 resolve해 주길 기다린다
            tool_waiter.register(conn.waiter_key, "cid1")
            ws.gate.set()
            res = await tool_waiter.wait(conn.waiter_key, "cid1", timeout=1)
            calls.append(("tool_result", res["output"]))

    async def fake_observe(ws, conn, data):
        calls.append(("observe", data.get("image_id"), conn.client_id))

    monkeypatch.setattr(ws_loop, "HANDLERS", {"chat": fake_chat, "observe": fake_observe})
    return SimpleNamespace(calls=calls, seen=seen)


def test_ops_are_dispatched_sequentially_in_order(loop_env, monkeypatch):
    """S1'(스펙 2026-09-02 §4-1) 도입 후: 큐에서 대기 중이던 chat은 더 새 chat이 도착하면 선점되어
    핸들러를 타지 않는다. 스크립트 소켓은 프레임을 즉시 다 읽으므로 예전처럼 chat 2건을 연달아 넣으면
    앞 chat이 선점된다(선점 자체는 test_ws_loop_cancel.py에서 검증) — 여기서는 각 chat이 디스패치된
    뒤에 다음 프레임이 오도록 게이트로 직렬화해 '순서' 자체만 본다."""
    async def chat(ws, conn, data):
        loop_env.calls.append(("chat", data.get("text")))
        ws.gate.set()                       # 이 chat이 처리된 뒤에야 다음 프레임을 읽는다

    async def observe(ws, conn, data):
        loop_env.calls.append(("observe", data.get("image_id"), conn.client_id))
        ws.gate.set()                       # 관찰도 뒤에 chat이 오면 시작 전에 선점되므로 같은 게이트로 직렬화

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", chat)
    monkeypatch.setitem(ws_loop.HANDLERS, "observe", observe)
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "a"}},
        "WAIT",
        {"op": "observe", "data": {"image_id": "f1"}},
        "WAIT",
        {"op": "chat", "data": {"text": "b"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert loop_env.calls == [("chat", "a"), ("observe", "f1", "c1"), ("chat", "b")]
    assert loop_env.seen.count("c1") >= 3


def test_ping_monitoring_and_client_pong_answered_by_reader(loop_env):
    ws = ScriptedWebSocket([
        {"op": "client_pong"},
        {"op": "ping"},
        {"op": "monitoring"},
        "not json at all",
        {"op": "what", "data": {}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    ops = [m["op"] for m in ws.sent]
    assert ops == ["pong", "monitoring"]
    mon = next(m for m in ws.sent if m["op"] == "monitoring")
    assert mon["gpus"] == [{"gpu": 0}] and mon["auto_roles"] == []
    assert loop_env.calls == []


def test_tool_result_routed_while_chat_handler_is_running(loop_env):
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "slow", "slow": True}},
        "WAIT",
        {"op": "tool_result", "data": {"call_id": "cid1", "ok": True, "output": "notepad opened"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert ("tool_result", "notepad opened") in loop_env.calls


def test_new_chat_preempts_waiting_tool_turn(loop_env, monkeypatch):
    preempted = []
    real_preempt = tool_waiter.preempt
    monkeypatch.setattr(tool_waiter, "preempt", lambda key: preempted.append(key) or real_preempt(key))
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "slow", "slow": True}},
        "WAIT",
        {"op": "chat", "data": {"text": "second"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert len(preempted) == 1 and preempted[0].startswith("c1:")
    assert ("chat", "second") in loop_env.calls


def test_disconnect_cancels_pending_and_calls_manager_disconnect(loop_env, monkeypatch):
    disconnected = []
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: disconnected.append(cid))
    ws = ScriptedWebSocket([{"op": "chat", "data": {"text": "x"}}])
    asyncio.run(ws_loop.run_connection(ws, "c9"))
    assert disconnected == ["c9"]


def test_waiter_key_is_per_connection(loop_env, monkeypatch):
    keys = []

    async def fake_chat(ws, conn, data):
        keys.append(conn.waiter_key)

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    asyncio.run(ws_loop.run_connection(ScriptedWebSocket([{"op": "chat", "data": {}}]), "c1"))
    asyncio.run(ws_loop.run_connection(ScriptedWebSocket([{"op": "chat", "data": {}}]), "c1"))
    assert len(keys) == 2 and keys[0] != keys[1] and all(k.startswith("c1:") for k in keys)


def test_chat_handler_receives_conn_key_and_client_id(monkeypatch):
    """HANDLERS['chat']가 conn.waiter_key를 conn_key로 넘겨야 자비스 턴이 대기표를 공유하고,
    client_id도 넘겨야 [최근 화면 활동] 블록을 찾을 수 있다(스펙 quiet-observe §3-3)."""
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)
    got = []

    async def spy(ws, data, conn_key=None, client_id=""):
        got.append((conn_key, client_id))

    monkeypatch.setattr(ws_loop, "handle_chat", spy)
    asyncio.run(ws_loop.run_connection(ScriptedWebSocket([{"op": "chat", "data": {"text": "a"}}]), "c1"))
    assert len(got) == 1 and got[0][0] and got[0][0].startswith("c1:")
    assert got[0][1] == "c1"


def test_handler_exception_does_not_kill_dispatcher(loop_env, monkeypatch):
    async def boom(ws, conn, data):
        raise RuntimeError("boom")

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", boom)
    ws = ScriptedWebSocket([
        {"op": "observe", "data": {"image_id": "f1"}},
        {"op": "chat", "data": {"text": "after"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert ("chat", "after") in loop_env.calls


def test_run_connection_external_cancel_propagates(loop_env, monkeypatch):
    async def busy(ws, conn, data):
        await asyncio.sleep(3)          # 리더는 끝나고 디스패처만 남은 상태를 만든다
    monkeypatch.setitem(ws_loop.HANDLERS, "chat", busy)

    async def run():
        ws = ScriptedWebSocket([{"op": "chat", "data": {"text": "a"}}])
        task = asyncio.create_task(ws_loop.run_connection(ws, "c1"))
        await asyncio.sleep(0.05)       # run_connection이 asyncio.wait(dispatcher)에 들어간 뒤 취소
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task
        assert task.cancelled()
    asyncio.run(run())


def test_dispatcher_still_exits_when_a_handler_swallows_cancellation(loop_env, monkeypatch):
    """연결 정리(finally)가 큐를 비운 뒤 _STOP을 다시 넣는다(리더 종료 뒤 경로와 같은 규칙) — 밖에서 취소된 사이
    핸들러가 취소를 삼키고 돌아와도 디스패처가 빈 큐 앞에서 영영 기다리지 않는다."""
    started = asyncio.Event()

    async def stubborn(ws, conn, data):
        started.set()
        try:
            await asyncio.sleep(10)
        except asyncio.CancelledError:
            pass                            # 취소를 삼키고 정상 반환 — 디스패처 루프가 다음 op를 기다린다

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", stubborn)

    async def run():
        ws = ScriptedWebSocket([{"op": "chat", "data": {"text": "a"}}])    # 리더는 곧 끝나고 디스패처만 남는다
        task = asyncio.create_task(ws_loop.run_connection(ws, "c1"))
        await started.wait()
        await asyncio.sleep(0.05)           # run_connection이 디스패처를 기다리는(asyncio.wait) 중
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task
        await asyncio.sleep(0.05)
        left = [t for t in asyncio.all_tasks() if t is not asyncio.current_task() and not t.done()]
        assert left == []                   # 디스패처가 _STOP을 받고 끝났다
    asyncio.run(run())


def test_pending_tool_wait_is_cancelled_when_socket_dies(loop_env):
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "slow", "slow": True}},   # 핸들러가 tool_result를 기다리는 동안
        "WAIT",
        {"op": "observe", "data": {"image_id": "f1"}},            # 백로그에 쌓인 뒤
        {"op": "observe", "data": {"image_id": "f2"}},            # 소켓이 끊긴다(스크립트 끝)
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert not any(c[0] == "observe" for c in loop_env.calls)


def test_backlog_is_dropped_when_socket_dies(loop_env, monkeypatch):
    async def slow(ws, conn, data):
        loop_env.calls.append(("chat", data.get("text")))
        ws.gate.set()
        await asyncio.sleep(0.05)       # 리더가 백로그를 쌓고 끊길 시간을 준다
    monkeypatch.setitem(ws_loop.HANDLERS, "chat", slow)
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "a"}},
        "WAIT",
        {"op": "observe", "data": {"image_id": "f1"}},
        {"op": "observe", "data": {"image_id": "f2"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert not any(c[0] == "observe" for c in loop_env.calls)


def test_unknown_tool_result_is_ignored(loop_env):
    ws = ScriptedWebSocket([{"op": "tool_result", "data": {"call_id": "zzz", "ok": True}}])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert ws.sent == [] and loop_env.calls == []
