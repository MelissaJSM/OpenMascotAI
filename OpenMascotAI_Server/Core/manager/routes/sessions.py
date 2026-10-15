# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/sessions.py
# 대화 세션 API(스펙 2026-10-08 chat-sessions §5-2) — 목록·새 대화·전환·이름·삭제. 웹 기억 탭 "대화 목록" 카드가 부른다.
# 규칙은 Core/memory/session_service(메인 서버 WS op session_*와 같은 함수), 라우트는 배선만. 기존 POST /api/memory/new-conversation은
# routes/memory.py에 별칭으로 남아 같은 new_session을 부른다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트.
# EN: /api/sessions — list, create, switch, rename and delete conversation sessions. Pure pass-through to
#     Core/memory/session_service, which owns validation and returns {ok, error, ...} dicts.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter

from Core.manager.context import ManagerContext
from Core.memory import session_service


def build_router(ctx: ManagerContext) -> APIRouter:
    """대화 세션 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/sessions")
    async def sessions_list():
        """세션 목록(updated_at 내림차순)과 현재 세션 id."""
        return await asyncio.to_thread(session_service.list_sessions)

    @router.post("/api/sessions")
    async def sessions_new():
        """새 대화 시작 — 현재 세션이 비어 있으면 재사용(created false). {ok, error, session_id, created, boundary_log_id}."""
        return await asyncio.to_thread(session_service.new_session)

    @router.post("/api/sessions/{session_id}/switch")
    async def sessions_switch(session_id: int):
        """현재 세션 전환 — 메인 서버는 다음 턴부터 그 세션을 읽는다."""
        return await asyncio.to_thread(session_service.switch_session, session_id)

    @router.put("/api/sessions/{session_id}")
    async def sessions_rename(session_id: int, body: dict):
        """제목 변경 — body {"title"}(1~40자, 정제는 서비스가)."""
        return await asyncio.to_thread(session_service.rename_session, session_id, body.get("title"))

    @router.delete("/api/sessions/{session_id}")
    async def sessions_delete(session_id: int):
        """세션과 그 로그·추출 기억 삭제(시작 전 자동 백업 1회)."""
        return await asyncio.to_thread(session_service.delete_session, session_id)

    return router
