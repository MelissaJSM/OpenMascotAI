# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/logs.py
# WebSocket op "log_query"/"log_delete"/"log_delete_all" — 클라이언트용 대화 로그 조회·삭제 (응답 계약 불변, 필드 추가만).
# log_query는 선택 검색어 q(부분 일치, K7 로그창 검색)를 받고, 응답에 대화 맥락 경계 window_start_log_id(보고서 F3)와
# 조회한 세션 session_id(스펙 2026-10-08 chat-sessions §5-1 — 조회는 현재 세션 안에서만)를 싣는다.
# ws_loop.HANDLERS가 배선한다. DB 호출은 전부 스레드로 보내 이벤트 루프를 막지 않는다.
# EN: Handlers for the client log window ops (query with paging/truncation and an optional search term q, delete one,
#     delete all). log_query is scoped to the current session; log_query_result carries window_start_log_id and that
#     session_id. Always reply, even on DB failure, so the client never waits forever. Wired in ws_loop.HANDLERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import WebSocket

import Core.memory.facts as memory
from Core.db.sql import DatabaseManager
from Core.server.handlers.common import echo_request_id

logger = logging.getLogger("server.handlers")

LOG_QUERY_MAX_ROWS = 2000   # log_query 한 번에 돌려주는 최대 행 수 — limit 0(전체)·과대 limit 모두 이 상한으로 클램프
LOG_QUERY_Q_MAX_CHARS = 200  # 검색어(q)는 앞에서 이만큼만 쓴다 — 과도한 입력 방어(로그창 검색 칸은 짧다)


# ─────────────────────────────────────────────────────────────────
# 클라이언트용 로그 op 3종 (log_query / log_delete / log_delete_all)
# 2단계 Unity 클라이언트가 이 계약에 맞춰 구현된다 — 응답 형태를 바꾸지 말 것(필드 추가만):
#   log_query      요청 {request_id, limit, offset, q?}
#                  → {op:"log_query_result", request_id, logs:[...], truncated, window_start_log_id, session_id}
#                  (q·window_start_log_id는 S7 추가 — q가 없거나 비면 전체, window_start_log_id는 지금 대화 맥락 경계 id;
#                  session_id는 2026-10-08 추가 — 조회는 항상 현재 세션만이고 응답의 session_id가 그 세션, 경계도 그 세션의 것)
#   log_delete     → {op:"log_delete_result", request_id, ok}
#   log_delete_all → {op:"log_delete_all_result", request_id, ok}
# request_id는 요청-응답 짝짓기용 문자열 에코(없으면 빈 문자열), 최상위 필드.
# 푸시(요청 없음, 2026-09-11): 로그 1행 기록 직후 그 연결에
#   log_added      → {op:"log_added", log:{id,user,assistant,emotion,userTime,assistantTime}}
#   (common.record_log — log는 log_query_result.logs[] 원소와 같은 모양)
# DB 실패 시에도 반드시 응답을 보낸다 (클라이언트 대기 방지) — query는 logs:[],
# delete류는 ok:false + 경고 로그.
# ─────────────────────────────────────────────────────────────────

# request_id 에코 규칙은 common.echo_request_id 하나다(새 대화 시작 op도 같은 규칙).

def _to_page_int(value) -> int:
    """limit/offset용 int 강제 변환 — 음수·비정상 값은 0 취급
    (limit 0/과대 = 최신 LOG_QUERY_MAX_ROWS행, offset 0 = 처음부터)."""
    try:
        n = int(value)
    except (TypeError, ValueError):
        return 0
    return n if n > 0 else 0


def _session_state() -> tuple:
    """(현재 세션 id, 그 세션의 대화 맥락 경계) — 읽지 못하면 (0, 0)(전부 맥락 안·세션 모름)."""
    state = DatabaseManager().fetch_memory_state()
    return int(state.get("current_session_id") or 0), int(state.get("window_start_log_id") or 0)


def _search_term(value):
    """log_query의 q — 문자열이면 앞 LOG_QUERY_Q_MAX_CHARS자, 아니면 None(검색 안 함). 공백뿐인 값은 DB 층이 검색 없음으로 본다."""
    return value[:LOG_QUERY_Q_MAX_CHARS] if isinstance(value, str) else None


async def handle_log_query(websocket: WebSocket, data: dict):
    """log_query — 최신순 로그를 limit/offset으로 돌려준다(상한 LOG_QUERY_MAX_ROWS, 더 남았으면 truncated=true).
    q(선택, K7 로그창 검색): user·assistant 부분 일치(대소문자 무시, %·_는 글자 그대로)로 거른 뒤 같은 규칙으로 쪽을 나눈다 —
    없거나 비면 기존 동작. 관찰·알림 행의 user 표식(memory.BACKGROUND_EVENT_USER)은 검색 대상이 아니다.
    응답에 지금 대화 맥락 경계(window_start_log_id, 보고서 F3 — 추가 필드)를 싣는다: id가 이 값 이하인 행은 캐릭터가 지금
    대화 맥락으로 보지 않는다(자동 트리밍·이관된 옛 경계) — 클라가 그 자리에 구분선을 그린다.
    조회는 현재 세션 안에서만(스펙 2026-10-08 §5-1), 응답의 session_id(추가 필드)가 그 세션이다 — 경계도 그 세션의 것.
    세션·경계를 먼저 읽고 그 세션의 행을 조회해 응답의 session_id와 행이 늘 같은 세션이다."""
    request_id = echo_request_id(data)
    limit = _to_page_int(data.get("limit", 0))
    offset = _to_page_int(data.get("offset", 0))
    if limit <= 0 or limit > LOG_QUERY_MAX_ROWS:
        limit = LOG_QUERY_MAX_ROWS
    q = _search_term(data.get("q"))
    truncated = False
    # 세션·경계를 먼저 한 번 읽고 그 세션 id로 행을 조회한다 — 읽는 사이 다른 쪽(관리 패널·다른 연결)이 현재 세션을 바꿔도 응답의
    # session_id·경계·행이 같은 세션의 것이다. 못 읽으면 (0, 0)이고 query_logs는 session_id=None이라 현재 세션으로 폴백한다.
    try:
        session_id, window_start = await asyncio.to_thread(_session_state)
    except Exception as e:
        logger.warning(f"⚠️ 대화 세션·경계 조회 실패 (0으로 응답): {e}")   # loc-ignore
        session_id, window_start = 0, 0
    try:
        # limit+1행을 당겨 실제로 더 남았는지 값싸게 판정한다(COUNT(*) 쿼리 없이) — 넘치면 잘라내고 truncated=true.
        logs = await asyncio.to_thread(DatabaseManager().query_logs, limit + 1, offset, q,
                                       memory.BACKGROUND_EVENT_USER, session_id=session_id or None)
    except Exception as e:
        logger.warning(f"⚠️ 로그 조회 실패 (빈 목록으로 응답): {e}")
        logs = []
    if len(logs) > limit:
        logs = logs[:limit]
        truncated = True
    await websocket.send_json(
        {"op": "log_query_result", "request_id": request_id, "logs": logs, "truncated": truncated,
         "window_start_log_id": window_start, "session_id": session_id})


async def handle_log_delete(websocket: WebSocket, data: dict):
    """log_delete — log_id 1행 삭제(그 로그에서 추출된 사실도 함께). 결과는 ok 불리언 하나."""
    request_id = echo_request_id(data)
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
    request_id = echo_request_id(data)
    try:
        ok = bool(await asyncio.to_thread(DatabaseManager().delete_all_logs))
    except Exception as e:
        logger.warning(f"⚠️ 로그 전체 삭제 실패 (ok=false로 응답): {e}")
        ok = False
    await websocket.send_json(
        {"op": "log_delete_all_result", "request_id": request_id, "ok": ok})
