# ──────────────────────────────────────────────────────────────────────────────
# Core/server/ws_loop.py
# WS 연결 1개의 수신/처리 루프 — 리더 태스크(항상 수신: 하트비트·tool_result 즉시 라우팅·선점)와
# 디스패처 태스크(큐에서 op를 꺼내 기존과 같은 순서로 순차 처리)로 분리한다.
# 배경: 기존 app.py는 핸들러를 수신 루프 안에서 await해 처리 중엔 소켓을 읽지 않았다 —
# 자비스 턴이 tool_result를 기다리면 데드락, 60s 하트비트도 못 읽는다(스펙 §10 충돌 #1).
# 대기표(tool_waiter) 키는 연결별 토큰(client_id:uuid) — client_id는 재접속에도 같아 겹친다.
# chat 도착은 진행 중 관찰/알림 턴(bg_sessions)도 취소하고 사실 기억 추출을 양보시키며, 세대 번호(chat_gen)로
# 큐에서 대기 중이던 옛 chat을 디스패처가 시작 전에 superseded로 걸러낸다(스펙 2026-09-02 §4-1).
# chat_cancel(사용자 중단)도 스트리밍 턴·자비스 도구 대기와 함께 관찰/알림 턴을 끊는다(2026-09-10, 스펙 §3-3).
# 리더가 chat을 큐에 넣을 때부터 디스패처가 그 chat을 끝낼 때까지 채팅 활동(turn_activity)으로 센다 — 기억 추출·
# TTS 감정 워밍업이 그동안 모델·TTS를 잡지 않는다(보고서 D8·P8).
# 시작도 못 하고 걸러지거나(세대 선점) 버려진(연결 종료) chat·관찰·알림의 첨부 이미지는 그 자리에서 지운다(보고서 A1 #14).
# 진입점: app.websocket_endpoint가 manager.connect 뒤 run_connection(websocket, client_id)을 await한다.
# EN: Per-connection WebSocket loop. A reader task always drains the socket (heartbeat, tool_result
#     routing, chat/chat_cancel preemption) while a dispatcher task runs queued ops one at a time.
#     Queued chats count as chat activity until the dispatcher finishes or drops them.
#     Entered from app.websocket_endpoint via run_connection().
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
import json
import logging
import time
import uuid

from fastapi import WebSocket, WebSocketDisconnect

import Core.speech.audio_store as audio_store
from Core.server import turn_activity
from Core.server.gpu_report import gpu_report
from Core.server.connection import manager
from Core.observe.handler import handle_observe
from Core.observe.notification import handle_notification
from Core.server.handlers import chat_support
from Core.server.handlers.chat import handle_chat
from Core.server.handlers.logs import (
    handle_log_delete, handle_log_delete_all, handle_log_query,
)
from Core.server.handlers.common import cleanup_temp_images, send_bg_superseded, send_chat_superseded
import Core.memory.worker as memory_worker
from Core.server.stream_session import bg_sessions, stream_sessions
from Core.jarvis.tool_waiter import ToolTurnPreempted, tool_waiter

logger = logging.getLogger("server.ws_loop")


class ConnInfo:
    """연결 1개의 식별자 묶음. chat_gen은 리더가 chat마다 올리는 세대 번호 — 디스패처가 큐에서 꺼낸
    chat의 세대가 최신이 아니면(뒤에 더 새 chat이 도착) 시작하지 않고 superseded로 종결한다(스펙 2026-09-02 §4-1)."""
    __slots__ = ("client_id", "waiter_key", "chat_gen")

    def __init__(self, client_id: str, waiter_key: str):
        """client_id는 클라가 준 안정 식별자, waiter_key는 이 연결만의 토큰(client_id:uuid8). 세대는 0에서 시작."""
        self.client_id = client_id
        self.waiter_key = waiter_key
        self.chat_gen = 0


# op → async handler(websocket, conn, data). 기존 시그니처 차이는 람다로 흡수한다.
HANDLERS = {
    "observe": lambda ws, conn, data: handle_observe(ws, conn.client_id, data, conn_key=conn.waiter_key),
    "notification": lambda ws, conn, data: handle_notification(ws, conn.client_id, data, conn_key=conn.waiter_key),
    # 자비스 턴은 conn.waiter_key로 대기표를 잡는다 — 리더의 resolve/preempt와 같은 키여야 한다.
    # client_id는 [최근 화면 활동] 블록(관찰 타임라인) 조회용 — 재접속을 넘겨 같은 키다(스펙 quiet-observe §3-3).
    "chat": lambda ws, conn, data: handle_chat(ws, data, conn_key=conn.waiter_key,
                                               client_id=conn.client_id),
    "log_query": lambda ws, conn, data: handle_log_query(ws, data),
    "log_delete": lambda ws, conn, data: handle_log_delete(ws, data),
    "log_delete_all": lambda ws, conn, data: handle_log_delete_all(ws, data),
}

# 큐 종료 센티널 — 리더가 소켓 종료 시 넣고, 디스패처는 이것을 꺼내면 반환한다.
_STOP = object()

# 사용자 chat에 양보하는 백그라운드 발화 op — 큐 대기 중에도 세대 번호로 선점된다(스펙 2026-09-02 §4-1).
_BG_OPS = ("observe", "notification")


def _discard_bg_frame(data) -> None:
    """시작도 못 하고 걸러진 관찰·알림 op의 첨부 프레임을 지운다 — 핸들러가 돌았다면 틱 끝에 지웠을 파일이다
    (예전엔 temp_images 2시간 TTL까지 남았다, 보고서 A1 #14). 핸들러와 같은 검증(audio_store.resolve_temp_image)을
    거친 임시 폴더 안의 파일만 지우고, 폴더 밖은 건드리지 않는다."""
    image_id = data.get("image_id") if isinstance(data, dict) else None
    path = audio_store.resolve_temp_image(image_id)
    if path:
        cleanup_temp_images([path])


def _discard_chat_images(data) -> None:
    """시작도 못 하고 걸러진 chat(세대 번호로 선점·연결 종료로 버림)의 첨부 이미지를 지운다 — 핸들러가 돌았다면 턴 끝에
    지웠을 파일이다(보고서 A1 #14 후속). 고르는 규칙은 핸들러와 같은 함수(chat_support._existing_image_paths — image_ids가
    목록일 때만, 임시 폴더 안의 실제 파일만)를 쓴다. 클라는 chat마다 새로 올린 이미지 id를 보내므로 다른 chat의 첨부와 겹치지 않는다."""
    ids = data.get("image_ids") if isinstance(data, dict) else None
    paths = chat_support._existing_image_paths(ids)
    if paths:
        cleanup_temp_images(paths)


def _drop_backlog(queue: asyncio.Queue) -> None:
    """큐에 쌓인 op를 실행하지 않고 버린다(연결 종료) — chat은 채팅 활동을 내리고 첨부 이미지를, 관찰·알림은 첨부 프레임을
    지운다. _STOP 센티널도 함께 빠지므로 디스패처를 계속 돌릴 호출자는 새 _STOP을 넣는다."""
    while not queue.empty():
        item = queue.get_nowait()
        if item is _STOP:
            continue
        op, data, _gen = item
        if op == "chat":
            turn_activity.end()
            _discard_chat_images(data)
        elif op in _BG_OPS:
            _discard_bg_frame(data)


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
                # NVML/PDH 조회는 수 ms라도 이벤트 루프 밖에서 — 같은 루프의 다른 연결·디스패처를 멈추지 않게
                # (gpu_info가 _LOCK으로 직렬화하므로 스레드에서 불러도 안전, 보고서 A1 #14).
                report = await asyncio.to_thread(gpu_report)
                await websocket.send_json({"op": "monitoring", **report})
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
                # 선톡(관찰·알림) 스트리밍 턴도 끊는다 — 사용자 중단 = 재생 중인 것이 무엇이든 멈춤(스펙 2026-09-10 §3-3)
                if bg_sessions.cancel(conn.waiter_key):
                    logger.info(f"[BG] chat_cancel — 진행 중 선톡 턴 취소 (conn={conn.waiter_key})")
                # 자비스 도구 대기도 함께 선점한다 (게이트 스펙 §2 — 사용자 중단 = 도구 왕복도 중단.
                # 이미 실행 중인 클라 도구는 완료되지만 결과는 무시된다).
                n = tool_waiter.preempt(conn.waiter_key)
                if n:
                    logger.info(f"[JARVIS] chat_cancel — 대기 중 도구 호출 {n}건 선점 (conn={conn.waiter_key})")
                continue
            if op == "chat":
                # 새 채팅은 진행 중인 모든 것을 선점한다(사용자 우선, 스펙 2026-09-02 §4-1):
                # 스트리밍 턴 · 자비스 도구 대기 · 관찰/알림 턴 · 사실 기억 추출(양보).
                # 큐에서 기다리는 옛 chat은 세대 번호로 디스패처가 걸러낸다.
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] 새 chat 도착 — 진행 중 스트리밍 턴 선점 (conn={conn.waiter_key})")
                if tool_waiter.pending_count(conn.waiter_key) > 0:
                    # 자비스 턴이 도구 결과를 기다리는 중 새 채팅 — 현재 턴 선점(취소) 후 새 채팅을 큐로
                    n = tool_waiter.preempt(conn.waiter_key)
                    if n:
                        logger.info(f"[JARVIS] 새 chat 도착 — 진행 중 자비스 턴 {n}건 선점 (conn={conn.waiter_key})")
                if bg_sessions.cancel(conn.waiter_key):
                    logger.info(f"[BG] 새 chat 도착 — 진행 중 관찰/알림 턴 취소 (conn={conn.waiter_key})")
                # 채팅 활동은 양보보다 먼저 올린다 — 끊긴 이전 턴의 마무리가 schedule()로 양보 표시를 지워도
                # 이 chat이 끝날 때까지 기억 추출이 시작하지 않는다(보고서 D8). 짝(end)은 디스패처가 맞춘다.
                turn_activity.begin()
                memory_worker.yield_to_chat()
                conn.chat_gen += 1
                await queue.put((op, data, conn.chat_gen))
                continue
            if op in HANDLERS:
                # 관찰·알림도 큐잉 시점의 세대를 기록한다 — 이 뒤에 chat이 도착하면 디스패처가 시작 전에 걸러낸다
                # (아직 begin 전이라 bg_sessions.cancel이 닿지 않는 대기 항목, 리뷰 2026-09-02).
                await queue.put((op, data, conn.chat_gen if op in _BG_OPS else 0))
            # 그 외 op는 무시(기존 동작과 동일)
    finally:
        await queue.put(_STOP)


async def _dispatch_one(websocket: WebSocket, conn: ConnInfo, op: str, data, gen: int) -> None:
    """큐에서 꺼낸 op 하나 — 세대가 낡았으면 시작하지 않고 superseded 프레임으로 끝내고, 아니면 핸들러를 돌린다.
    핸들러 예외는 여기서 로그로 삼킨다(디스패처가 죽지 않게). 취소(CancelledError)는 그대로 올린다."""
    handler = HANDLERS.get(op)
    if handler is None:
        return
    if op == "chat" and gen != conn.chat_gen:
        # 큐에서 기다리는 동안 더 새 chat이 도착했다 — 시작도 않고 무방출 종결(스펙 §4-1, S1').
        # 첨부 이미지도 그 자리에서 지운다(핸들러가 돌았다면 턴 끝에 지웠을 파일, 보고서 A1 #14 후속).
        logger.info(f"[STREAM] 대기 중이던 chat 세대 {gen} 선점됨 (최신 {conn.chat_gen}, conn={conn.waiter_key})")
        _discard_chat_images(data)
        await send_chat_superseded(websocket, str((data or {}).get("req_id") or ""))
        return
    if op in _BG_OPS and gen != conn.chat_gen:
        # 대기 중이던 관찰/알림 뒤에 사용자 chat이 도착했다 — 시작하지 않고 superseded 결과로 클라 락만 푼다.
        # 첨부 프레임도 그 자리에서 지운다(핸들러가 돌았다면 틱 끝에 지웠을 파일).
        logger.info(f"[BG] 대기 중이던 {op} 선점됨 (conn={conn.waiter_key})")
        _discard_bg_frame(data)
        await send_bg_superseded(websocket, f"{op}_result")
        return
    try:
        await handler(websocket, conn, data)
    except ToolTurnPreempted:
        # 방어적 코드 — Core/jarvis/turn.py의 _run_jarvis_chat이 이미 이 예외를 자체적으로
        # 잡아 조용히 끝내므로 실제로는 여기까지 올라오지 않는다. 앞으로 다른
        # 핸들러가 tool_waiter.wait을 쓰면서 이 처리를 빠뜨리는 경우를 대비해 남긴다.
        logger.info(f"[JARVIS] '{op}' 턴 선점으로 중단")
    except Exception:
        logger.warning(f"[WS] handler '{op}' failed", exc_info=True)


async def _dispatcher(websocket: WebSocket, conn: ConnInfo, queue: asyncio.Queue) -> None:
    """큐의 op를 기존과 같은 순서로 하나씩 처리한다(핸들러 내부 동시성 가정 불변).
    chat은 처리·선점·실패·태스크 취소 어느 길로 끝나든 리더가 올린 채팅 활동을 내린다(turn_activity, 보고서 D8)."""
    while True:
        item = await queue.get()
        if item is _STOP:
            return
        op, data, gen = item
        try:
            await _dispatch_one(websocket, conn, op, data, gen)
        finally:
            if op == "chat":
                turn_activity.end()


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
        # 비우고(chat 몫의 채팅 활동·관찰 프레임 정리 포함) 새 _STOP 하나만 남긴다.
        _drop_backlog(queue)
        queue.put_nowait(_STOP)
        stream_sessions.cancel(conn.waiter_key)   # 리더가 죽었다 — 진행 중 스트림도 즉시 취소 (finally는 안전망)
        bg_sessions.cancel(conn.waiter_key)
        tool_waiter.cancel_all(conn.waiter_key)
        # asyncio.wait는 대상 태스크의 예외/취소를 awaiter로 올리지 않는다 —
        # run_connection 자신이 밖에서 취소된 경우에만 CancelledError가 나고, 그건 전파해야 한다.
        await asyncio.wait({dispatcher}, timeout=5)
        if not dispatcher.done():
            dispatcher.cancel()
    finally:
        stream_sessions.cancel(conn.waiter_key)     # WS 종료 — 진행 중 스트림 자동 취소
        bg_sessions.cancel(conn.waiter_key)
        tool_waiter.cancel_all(conn.waiter_key)
        if not dispatcher.done():
            dispatcher.cancel()
        # 밖에서 취소돼 위 정리를 건너뛴 경우에도 남은 chat 몫의 채팅 활동이 새지 않게 비운다
        # (디스패처가 쥐고 있던 op는 그쪽 finally가 내린다 — 큐에 남은 것만 여기서).
        # 비우면서 _STOP도 빠지므로 리더 종료 뒤 경로처럼 다시 넣는다 — 핸들러가 취소를 삼키고 돌아와도
        # 디스패처가 빈 큐 앞에서 영영 기다리지 않게.
        _drop_backlog(queue)
        queue.put_nowait(_STOP)
        manager.disconnect(client_id, websocket)   # 재접속 레이스 방어 — 이 소켓이 현재 등록분일 때만
