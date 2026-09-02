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
    handle_chat, handle_log_delete, handle_log_delete_all,
    handle_log_query, handle_notification, handle_observe,
)
from Core.server.stream_session import stream_sessions
from Core.server.tool_waiter import ToolTurnPreempted, tool_waiter

logger = logging.getLogger("server.ws_loop")

ConnInfo = namedtuple("ConnInfo", "client_id waiter_key")

# op → async handler(websocket, conn, data). 기존 시그니처 차이는 람다로 흡수한다.
HANDLERS = {
    "observe": lambda ws, conn, data: handle_observe(ws, conn.client_id, data),
    "notification": lambda ws, conn, data: handle_notification(ws, conn.client_id, data),
    # 자비스 턴은 conn.waiter_key로 대기표를 잡는다 — 리더의 resolve/preempt와 같은 키여야 한다.
    "chat": lambda ws, conn, data: handle_chat(ws, data, conn_key=conn.waiter_key),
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
                # 리더와 디스패처가 같은 소켓에 동시에 send_json할 수 있다 — ASGI 텍스트 메시지는
                # 프레임 단위로 원자적이고(uvicorn/websockets write_frame_sync) 하트비트 루프도
                # 이미 같은 패턴이라 락을 두지 않는다.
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
            if op == "chat_cancel":
                # 진행 중 스트리밍 턴 중단(클라 재생 중단 조작) — 즉답 op, 큐에 넣지 않는다.
                # turn_id는 검증하지 않는다: 연결당 활성 턴이 최대 1개(stream_session 불변식)라
                # "현재 턴 취소"로 충분하다 — 값은 디버깅용으로만 로그에 남긴다.
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] chat_cancel — 진행 중 스트리밍 턴 취소 "
                                f"(conn={conn.waiter_key}, client_turn_id={data.get('turn_id', '')})")
                # 자비스 도구 대기도 함께 선점한다 (게이트 스펙 §2 — 사용자 중단 = 도구 왕복도 중단.
                # 이미 실행 중인 클라 도구는 완료되지만 결과는 무시된다).
                n = tool_waiter.preempt(conn.waiter_key)
                if n:
                    logger.info(f"[JARVIS] chat_cancel — 대기 중 도구 호출 {n}건 선점 (conn={conn.waiter_key})")
                continue
            if op == "chat":
                # 새 채팅은 진행 중 스트리밍 턴을 선점한다 (자비스 선점과 같은 계층).
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] 새 chat 도착 — 진행 중 스트리밍 턴 선점 (conn={conn.waiter_key})")
                if tool_waiter.pending_count(conn.waiter_key) > 0:
                    # 자비스 턴이 도구 결과를 기다리는 중 새 채팅 — 현재 턴 선점(취소) 후 새 채팅을 큐로
                    n = tool_waiter.preempt(conn.waiter_key)
                    if n:
                        logger.info(f"[JARVIS] 새 chat 도착 — 진행 중 자비스 턴 {n}건 선점 (conn={conn.waiter_key})")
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
        except ToolTurnPreempted:
            # 방어적 코드 — chat.py의 _run_jarvis_chat이 이미 이 예외를 자체적으로
            # 잡아 조용히 끝내므로 실제로는 여기까지 올라오지 않는다. 앞으로 다른
            # 핸들러가 tool_waiter.wait을 쓰면서 이 처리를 빠뜨리는 경우를 대비해 남긴다.
            logger.info(f"[JARVIS] '{op}' 턴 선점으로 중단")
        except Exception:
            logger.warning(f"[WS] handler '{op}' failed", exc_info=True)


async def run_connection(websocket: WebSocket, client_id: str) -> None:
    """accept 이후 연결 1개의 전체 수명. 종료 시 대기표·ConnectionManager 정리."""
    conn = ConnInfo(client_id, f"{client_id}:{uuid.uuid4().hex[:8]}")
    queue: asyncio.Queue = asyncio.Queue()
    reader = asyncio.create_task(_reader(websocket, conn, queue))
    dispatcher = asyncio.create_task(_dispatcher(websocket, conn, queue))
    try:
        await reader
        # 리더가 끝났다(소켓이 죽었다) — 큐에 쌓인 백로그는 실행하지 않는다.
        # 리더의 finally가 이미 _STOP을 넣어뒀지만, 그 앞에 쌓인 op들까지 모두
        # 비우고 새 _STOP 하나만 남긴다.
        while not queue.empty():
            queue.get_nowait()
        queue.put_nowait(_STOP)
        stream_sessions.cancel(conn.waiter_key)   # 리더가 죽었다 — 진행 중 스트림도 즉시 취소 (finally는 안전망)
        tool_waiter.cancel_all(conn.waiter_key)
        # asyncio.wait는 대상 태스크의 예외/취소를 awaiter로 올리지 않는다 —
        # run_connection 자신이 밖에서 취소된 경우에만 CancelledError가 나고, 그건 전파해야 한다.
        await asyncio.wait({dispatcher}, timeout=5)
        if not dispatcher.done():
            dispatcher.cancel()
    finally:
        stream_sessions.cancel(conn.waiter_key)     # WS 종료 — 진행 중 스트림 자동 취소
        tool_waiter.cancel_all(conn.waiter_key)
        if not dispatcher.done():
            dispatcher.cancel()
        manager.disconnect(client_id)
