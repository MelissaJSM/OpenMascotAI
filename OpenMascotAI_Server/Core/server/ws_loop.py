# ──────────────────────────────────────────────────────────────────────────────
# Core/server/ws_loop.py
# WS 연결 1개의 수신/처리 루프 — 리더 태스크(항상 수신: 하트비트·tool_result 즉시 라우팅·선점)와
# 디스패처 태스크(큐에서 op를 꺼내 기존과 같은 순서로 순차 처리)로 분리한다.
# 배경: 기존 app.py는 핸들러를 수신 루프 안에서 await해 처리 중엔 소켓을 읽지 않았다 —
# 자비스 턴이 tool_result를 기다리면 데드락, 60s 하트비트도 못 읽는다(스펙 §10 충돌 #1).
# 대기표(tool_waiter) 키는 연결별 토큰(client_id:uuid) — client_id는 재접속에도 같아 겹친다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
import json
import logging
import time
import uuid
from collections import namedtuple

from fastapi import WebSocket, WebSocketDisconnect

from Core.hardware.gpu_info import get_all_vram_info
from Core.server.connection import manager
from Core.server.handlers import (
    handle_chat, handle_feedback, handle_log_delete, handle_log_delete_all,
    handle_log_query, handle_notification, handle_observe,
)
from Core.server.tool_waiter import tool_waiter

logger = logging.getLogger("server.ws_loop")

ConnInfo = namedtuple("ConnInfo", "client_id waiter_key")

# op → async handler(websocket, conn, data). 기존 시그니처 차이는 람다로 흡수한다.
HANDLERS = {
    "observe": lambda ws, conn, data: handle_observe(ws, conn.client_id, data),
    "notification": lambda ws, conn, data: handle_notification(ws, conn.client_id, data),
    "chat": lambda ws, conn, data: handle_chat(ws, data),
    "feedback": lambda ws, conn, data: handle_feedback(ws, data),
    "log_query": lambda ws, conn, data: handle_log_query(ws, data),
    "log_delete": lambda ws, conn, data: handle_log_delete(ws, data),
    "log_delete_all": lambda ws, conn, data: handle_log_delete_all(ws, data),
}

_STOP = object()


async def _reader(websocket: WebSocket, conn: ConnInfo, queue: asyncio.Queue) -> None:
    """소켓을 끊길 때까지 읽는다. 즉답 op는 여기서 처리하고, tool_result는 대기표로, 나머지는 큐로."""
    try:
        while True:
            try:
                data_str = await websocket.receive_text()
            except WebSocketDisconnect:
                break
            except Exception:
                break

            manager.mark_seen(conn.client_id)

            try:
                obj = json.loads(data_str)
            except Exception:
                continue
            if not isinstance(obj, dict):
                continue

            op = obj.get("op", "")
            data = obj.get("data", {}) or {}

            if op == "client_pong":
                continue
            if op == "ping":
                await websocket.send_json({"op": "pong", "ts": time.time()})
                continue
            if op == "monitoring":
                await websocket.send_json({"op": "monitoring", "gpus": get_all_vram_info()})
                continue
            if op == "tool_result":
                call_id = str(data.get("call_id", ""))
                if not tool_waiter.resolve(conn.waiter_key, call_id, data):
                    logger.info(f"[JARVIS] 대기 중이 아닌 tool_result 무시 (conn={conn.waiter_key}, call_id={call_id})")
                continue
            if op == "chat" and tool_waiter.pending_count(conn.waiter_key) > 0:
                # 자비스 턴이 도구 결과를 기다리는 중 새 채팅 — 현재 턴 선점(취소) 후 새 채팅을 큐로
                logger.info(f"[JARVIS] 새 chat 도착 — 진행 중 자비스 턴 선점 (conn={conn.waiter_key})")
                tool_waiter.preempt(conn.waiter_key)
            if op in HANDLERS:
                await queue.put((op, data))
            # 그 외 op는 무시(기존 동작과 동일)
    finally:
        await queue.put(_STOP)


async def _dispatcher(websocket: WebSocket, conn: ConnInfo, queue: asyncio.Queue) -> None:
    """큐의 op를 기존과 같은 순서로 하나씩 처리한다(핸들러 내부 동시성 가정 불변)."""
    while True:
        item = await queue.get()
        if item is _STOP:
            return
        op, data = item
        handler = HANDLERS.get(op)
        if handler is None:
            continue
        try:
            await handler(websocket, conn, data)
        except Exception as e:
            logger.warning(f"[WS] handler '{op}' failed: {e}")


async def run_connection(websocket: WebSocket, client_id: str) -> None:
    """accept 이후 연결 1개의 전체 수명. 종료 시 대기표·ConnectionManager 정리."""
    conn = ConnInfo(client_id, f"{client_id}:{uuid.uuid4().hex[:8]}")
    queue: asyncio.Queue = asyncio.Queue()
    reader = asyncio.create_task(_reader(websocket, conn, queue))
    dispatcher = asyncio.create_task(_dispatcher(websocket, conn, queue))
    try:
        await reader
        # 리더가 끝났으면(_STOP 투입) 디스패처가 큐를 비우고 끝나길 기다리되, 도구 대기로 영원히 멈추지 않게 취소
        tool_waiter.cancel_all(conn.waiter_key)
        try:
            await asyncio.wait_for(dispatcher, timeout=5)
        except (asyncio.TimeoutError, asyncio.CancelledError):
            dispatcher.cancel()
    finally:
        tool_waiter.cancel_all(conn.waiter_key)
        if not dispatcher.done():
            dispatcher.cancel()
        manager.disconnect(client_id)
