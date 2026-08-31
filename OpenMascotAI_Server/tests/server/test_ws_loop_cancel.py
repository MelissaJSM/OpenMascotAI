# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_loop_cancel.py
# 리더의 스트리밍 취소 — chat_cancel 즉시 처리(큐에 안 들어감), 새 chat의 스트림 선점.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json

import pytest
from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.server.stream_session import stream_sessions
from Core.server.tool_waiter import ToolTurnPreempted, tool_waiter


class FakeWS:
    def __init__(self, frames):
        self._frames = list(frames)
        self.sent = []

    async def receive_text(self):
        if not self._frames:
            raise WebSocketDisconnect(1000)
        return self._frames.pop(0)

    async def send_json(self, obj):
        self.sent.append(obj)


def _drain(q):
    items = []
    while not q.empty():
        items.append(q.get_nowait())
    return items


def test_chat_cancel_sets_event_without_queueing():
    conn = ws_loop.ConnInfo("cid", "cid:t1")
    _, ev = stream_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "any"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert ev.is_set()
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat_cancel" not in ops     # 큐에는 들어가지 않는다 (즉답 op)


def test_new_chat_preempts_stream():
    conn = ws_loop.ConnInfo("cid", "cid:t2")
    _, ev = stream_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "새 질문"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert ev.is_set()                  # 진행 중 스트림 선점됨
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat" in ops                # 새 chat 자체는 정상 큐잉


def test_chat_cancel_without_active_stream_is_noop():
    """활성 스트리밍 턴이 없을 때 chat_cancel — 예외 없이 조용히 지나간다."""
    conn = ws_loop.ConnInfo("cid", "cid:t3")
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "ghost"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))       # 예외 없이 완료되면 통과
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat_cancel" not in ops


def test_chat_cancel_does_not_touch_jarvis_tool_wait():
    """게이트 스펙 §2(2026-08-31)에서 chat_cancel이 도구 대기도 선점하도록 계약이 바뀌었다 —
    이 테스트는 그 반전을 검증한다(원래 이름은 '건드리지 않는다'였으나 지금은 선점됨을 확인).

    주의: tool_waiter.preempt()는 대기 future를 취소 표시만 하고 즉시 제거하지 않는다 —
    실제 pending 항목 제거는 wait()가 CancelledError로 깨어나며 finally에서 수행한다
    (Core/server/tool_waiter.py 문서화된 계약). 따라서 pending_count가 실제로 0으로
    떨어지는 것을 확인하려면 register()만으로는 부족하고, 실제 자비스 루프처럼 wait()로
    대기 중인 컨슈머 태스크가 있어야 한다.
    """
    conn = ws_loop.ConnInfo("cid", "cid:t4")

    async def _run():
        tool_waiter.register(conn.waiter_key, "call-1")   # register()는 실행 중인 루프가 필요하다

        async def waiter():
            with pytest.raises(ToolTurnPreempted):
                await tool_waiter.wait(conn.waiter_key, "call-1", timeout=5)

        waiter_task = asyncio.create_task(waiter())
        await asyncio.sleep(0)      # waiter가 wait() 내부에 진입할 시간을 준다

        ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {}})])
        q = asyncio.Queue()
        await ws_loop._reader(ws, conn, q)
        await waiter_task            # 선점 확인 + finally의 discard()가 여기서 수행된다
        assert tool_waiter.pending_count(conn.waiter_key) == 0   # 자비스 대기도 선점됨

    try:
        asyncio.run(_run())
    finally:
        tool_waiter.cancel_all(conn.waiter_key)


def test_chat_cancel_preempts_jarvis_tool_wait():
    """게이트 스펙 §2: chat_cancel은 스트리밍 취소와 함께 자비스 도구 대기도 선점한다."""
    conn = ws_loop.ConnInfo("cid", "cid:t5")

    async def _run():
        tool_waiter.register(conn.waiter_key, "call-9")
        _, ev = stream_sessions.begin(conn.waiter_key)

        async def waiter():
            with pytest.raises(ToolTurnPreempted):
                await tool_waiter.wait(conn.waiter_key, "call-9", timeout=5)

        waiter_task = asyncio.create_task(waiter())
        await asyncio.sleep(0)

        ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "x"}})])
        q = asyncio.Queue()
        await ws_loop._reader(ws, conn, q)
        assert ev.is_set()
        await waiter_task
        assert tool_waiter.pending_count(conn.waiter_key) == 0    # 도구 대기 선점됨

    try:
        asyncio.run(_run())
    finally:
        tool_waiter.cancel_all(conn.waiter_key)
