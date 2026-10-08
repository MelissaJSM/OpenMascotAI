# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/sessions.py
# WebSocket op "session_list"/"session_switch"/"session_rename"/"session_delete" — 클라 로그 창 왼쪽 목록(스펙 2026-10-08
# chat-sessions §5-1). 로그 op와 같은 규칙: request_id는 common.echo_request_id로 에코, DB 실패여도 반드시 응답(ok=false),
# 본체는 Core/memory/session_service(관리 패널 /api/sessions/*와 같은 함수). ws_loop.HANDLERS가 로그 op처럼 배선한다(연결 큐).
#   session_list   {request_id}                     → {op:"session_list_result", request_id, ok, current_session_id, sessions:[{id, title, created_at, updated_at, count}], error}
#   session_switch {request_id, session_id}         → {op:"session_switch_result", request_id, ok, session_id, error}
#   session_rename {request_id, session_id, title}  → {op:"session_rename_result", request_id, ok, title, error}
#   session_delete {request_id, session_id}         → {op:"session_delete_result", request_id, ok, current_session_id, error}
# error는 실패 사유(ok면 null) — 클라는 쓰지 않아도 되는 추가 필드.
# 실패면 int 필드는 0, 문자열 필드는 ""(클라 JsonUtility가 null을 못 가른다).
# EN: WS handlers for the client's conversation-session list: list / switch / rename / delete. Thin wrappers over
#     Core/memory/session_service that always reply (ok=false on failure) with the request_id echoed.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import WebSocket

from Core.memory import session_service
from Core.server.handlers.common import echo_request_id

logger = logging.getLogger("server.handlers")


def _field(data, name):
    """요청 페이로드의 필드(dict가 아니면 None)."""
    return data.get(name) if isinstance(data, dict) else None


async def _call(fn, *args, **fallback):
    """서비스를 스레드에서 부른다 — 예외는 ok=false 응답 재료로 바꾼다(클라 대기 방지)."""
    try:
        return await asyncio.to_thread(fn, *args)
    except Exception as e:      # noqa: BLE001 — 서비스는 예외를 내지 않지만 응답은 반드시 보낸다
        # 이름은 getattr로 — except 안에서 또 터지면 응답이 안 나가 클라가 기다린다(대역 객체 대비)
        logger.warning(f"⚠️ 세션 op {getattr(fn, '__name__', repr(fn))} 실패 (ok=false로 응답): {e}")   # loc-ignore
        return {"ok": False, "error": str(e), **fallback}


async def _reply(websocket: WebSocket, op: str, request_id: str, body: dict):
    """결과 한 건 전송 — 소켓이 닫혔어도 조용히 넘긴다(DB 쪽 일은 이미 끝났다)."""
    try:
        await websocket.send_json({"op": op, "request_id": request_id, **body})
    except Exception as e:      # noqa: BLE001
        logger.debug(f"{op} 전송 실패(연결 종료 등): {e}")   # loc-ignore


async def handle_session_list(websocket: WebSocket, data: dict):
    """session_list — 현재 세션 id와 목록(updated_at 내림차순)."""
    out = await _call(session_service.list_sessions, current_session_id=0, sessions=[])
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_list_result", echo_request_id(data),
                 {"ok": ok, "current_session_id": int(out.get("current_session_id") or 0),
                  "sessions": list(out.get("sessions") or []), "error": None if ok else out.get("error")})


async def handle_session_switch(websocket: WebSocket, data: dict):
    """session_switch — 현재 세션을 session_id로. 다음 턴부터 그 세션의 히스토리를 읽는다."""
    out = await _call(session_service.switch_session, _field(data, "session_id"), session_id=None)
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_switch_result", echo_request_id(data),
                 {"ok": ok, "session_id": out.get("session_id") if ok else 0, "error": None if ok else out.get("error")})


async def handle_session_rename(websocket: WebSocket, data: dict):
    """session_rename — 제목 변경(1~40자, 정제는 서비스가)."""
    out = await _call(session_service.rename_session, _field(data, "session_id"), _field(data, "title"), title=None)
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_rename_result", echo_request_id(data),
                 {"ok": ok, "title": out.get("title") if ok else "", "error": None if ok else out.get("error")})


async def handle_session_delete(websocket: WebSocket, data: dict):
    """session_delete — 세션과 그 로그·추출 기억 삭제. 현재였으면 응답의 current_session_id가 새 현재 세션."""
    out = await _call(session_service.delete_session, _field(data, "session_id"), current_session_id=None)
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_delete_result", echo_request_id(data),
                 {"ok": ok, "current_session_id": out.get("current_session_id") if ok else 0,
                  "error": None if ok else out.get("error")})
