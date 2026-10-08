# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/conversation.py
# WebSocket op "new_conversation" — 새 대화 시작(스펙 2026-10-08 chat-sessions §4-1). 기록·기억·추출 워터마크는 두고, 현재 세션에
# 로그가 있으면 빈 세션을 새로 만들어 현재로 둔다(로그가 없으면 그 세션을 그대로 쓴다). 답은
# {op:"new_conversation_result", request_id, ok, boundary_log_id, session_id, created} — boundary_log_id는 호환용(그 시점 마지막
# 로그 id), created는 새로 만들었는지. ws_loop.HANDLERS가 배선하고, 연결별 큐를 거치므로 진행 중인 턴이 끝난 뒤에 처리된다(그 턴의
# 로그까지 옛 세션에 남아 맥락에서 빠진다). 본체는 Core/memory/service의 start_new_conversation(관리 패널 기억 탭 API와 같은 함수).
# 실패면 int 필드는 0(스펙 §5-1).
# EN: Handler for the "new_conversation" WS op — opens a new empty session (or keeps the current one when it has no logs
#     yet; records, facts and the extraction watermark stay) and replies new_conversation_result with session_id/created.
#     Queued per connection, so it runs after the turn in progress. Shares Core/memory/service.start_new_conversation
#     with the panel API.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import WebSocket

from Core.memory import service as memory_service
from Core.server.handlers.common import echo_request_id

logger = logging.getLogger("server.handlers")


async def handle_new_conversation(websocket: WebSocket, data: dict):
    """new_conversation — 새 세션을 열고(현재 세션이 비어 있으면 재사용) 결과 한 건을 보낸다. 실패해도
    ok=false·boundary_log_id=0·session_id=0·created=false로 반드시 답한다(클라 대기 방지 — JsonUtility가 null을 못 가른다).
    request_id는 로그 op들과 같은 규칙으로 에코한다(common.echo_request_id, 없으면 빈 문자열)."""
    request_id = echo_request_id(data)
    try:
        result = await asyncio.to_thread(memory_service.start_new_conversation)
    except Exception as e:      # noqa: BLE001 — 서비스는 예외를 내지 않지만 응답은 반드시 보낸다
        logger.warning(f"⚠️ 새 대화 시작 실패 (ok=false로 응답): {e}")
        result = {"ok": False, "boundary_log_id": 0}
    ok = bool(result.get("ok"))
    try:
        await websocket.send_json({"op": "new_conversation_result", "request_id": request_id, "ok": ok,
                                   "boundary_log_id": result.get("boundary_log_id") if ok else 0,
                                   "session_id": result.get("session_id") if ok else 0,
                                   "created": bool(result.get("created")) if ok else False})
    except Exception as e:      # noqa: BLE001 — 소켓이 닫혔어도 새 세션은 이미 만들어졌다
        logger.debug(f"new_conversation_result 전송 실패(연결 종료 등): {e}")
