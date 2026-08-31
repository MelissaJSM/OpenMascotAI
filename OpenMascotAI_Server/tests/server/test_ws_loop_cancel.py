# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_loop_cancel.py
# 리더의 스트리밍 취소 — chat_cancel 즉시 처리(큐에 안 들어감), 새 chat의 스트림 선점.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json

from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.server.stream_session import stream_sessions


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
