# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/logs.py
# WebSocket op "log_query"/"log_delete"/"log_delete_all" — 클라이언트용 대화 로그 조회·삭제 (응답 계약 불변).
# ws_loop.HANDLERS가 배선한다. DB 호출은 전부 스레드로 보내 이벤트 루프를 막지 않는다.
# EN: Handlers for the client log window ops (query with paging/truncation, delete one, delete all).
#     Always reply, even on DB failure, so the client never waits forever. Wired in ws_loop.HANDLERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import WebSocket

from Core.db.sql import DatabaseManager

logger = logging.getLogger("server.handlers")

LOG_QUERY_MAX_ROWS = 2000   # log_query 한 번에 돌려주는 최대 행 수 — limit 0(전체)·과대 limit 모두 이 상한으로 클램프


# ─────────────────────────────────────────────────────────────────
# 클라이언트용 로그 op 3종 (log_query / log_delete / log_delete_all)
# 2단계 Unity 클라이언트가 이 계약에 맞춰 구현된다 — 응답 형태를 바꾸지 말 것:
#   log_query      → {op:"log_query_result", request_id, logs:[...]}
#   log_delete     → {op:"log_delete_result", request_id, ok}
#   log_delete_all → {op:"log_delete_all_result", request_id, ok}
# request_id는 요청-응답 짝짓기용 문자열 에코(없으면 빈 문자열), 최상위 필드.
# 푸시(요청 없음, 2026-09-11): 로그 1행 기록 직후 그 연결에
#   log_added      → {op:"log_added", log:{id,user,assistant,emotion,userTime,assistantTime}}
#   (common.record_log — log는 log_query_result.logs[] 원소와 같은 모양)
# DB 실패 시에도 반드시 응답을 보낸다 (클라이언트 대기 방지) — query는 logs:[],
# delete류는 ok:false + 경고 로그.
# ─────────────────────────────────────────────────────────────────

def _echo_request_id(data: dict) -> str:
    """request_id를 문자열로 에코한다. 없으면(None 포함) 빈 문자열."""
    rid = data.get("request_id")
    if isinstance(rid, str):
        return rid
    return "" if rid is None else str(rid)


def _to_page_int(value) -> int:
    """limit/offset용 int 강제 변환 — 음수·비정상 값은 0 취급
    (limit 0/과대 = 최신 LOG_QUERY_MAX_ROWS행, offset 0 = 처음부터)."""
    try:
        n = int(value)
    except (TypeError, ValueError):
        return 0
    return n if n > 0 else 0


async def handle_log_query(websocket: WebSocket, data: dict):
    """log_query — 최신순 로그를 limit/offset으로 돌려준다(상한 LOG_QUERY_MAX_ROWS, 더 남았으면 truncated=true)."""
    request_id = _echo_request_id(data)
    limit = _to_page_int(data.get("limit", 0))
    offset = _to_page_int(data.get("offset", 0))
    if limit <= 0 or limit > LOG_QUERY_MAX_ROWS:
        limit = LOG_QUERY_MAX_ROWS
    truncated = False
    try:
        # limit+1행을 당겨 실제로 더 남았는지 값싸게 판정한다(COUNT(*) 쿼리 없이) — 넘치면 잘라내고 truncated=true.
        logs = await asyncio.to_thread(DatabaseManager().query_logs, limit + 1, offset)
    except Exception as e:
        logger.warning(f"⚠️ 로그 조회 실패 (빈 목록으로 응답): {e}")
        logs = []
    if len(logs) > limit:
        logs = logs[:limit]
        truncated = True
    await websocket.send_json(
        {"op": "log_query_result", "request_id": request_id, "logs": logs, "truncated": truncated})


async def handle_log_delete(websocket: WebSocket, data: dict):
    """log_delete — log_id 1행 삭제(그 로그에서 추출된 사실도 함께). 결과는 ok 불리언 하나."""
    request_id = _echo_request_id(data)
    try:
        ok = bool(await asyncio.to_thread(
            DatabaseManager().delete_log, data.get("log_id")))
    except Exception as e:
        logger.warning(f"⚠️ 로그 삭제 실패 (ok=false로 응답): {e}")
        ok = False
    await websocket.send_json(
        {"op": "log_delete_result", "request_id": request_id, "ok": ok})


async def handle_log_delete_all(websocket: WebSocket, data: dict):
    """log_delete_all — 로그 전체 + 추출된 사실 삭제, memoryState 리셋(직접 작성 사실은 남는다)."""
    request_id = _echo_request_id(data)
    try:
        ok = bool(await asyncio.to_thread(DatabaseManager().delete_all_logs))
    except Exception as e:
        logger.warning(f"⚠️ 로그 전체 삭제 실패 (ok=false로 응답): {e}")
        ok = False
    await websocket.send_json(
        {"op": "log_delete_all_result", "request_id": request_id, "ok": ok})
