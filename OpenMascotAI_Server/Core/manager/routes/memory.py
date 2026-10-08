# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/memory.py
# 사실 기억 API(기억 탭) — 목록·추가·수정·삭제·범위별 초기화(scope=extracted|user)·사용자 메모(GET/PUT)·새 대화 시작(POST,
# 보고서 F3 — 웹 버튼은 W3 몫). 규칙은 memory_service, 라우트는 배선만.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 기억 탭(memory.js). 입력값은 원형 그대로
# 서비스(Core/memory/service.py)에 넘긴다 — 타입·범위 검증을 서비스 한 곳에 모으기 위해서다.
# EN: /api/memory/* — CRUD for extracted memory facts, scoped clearing, the user's free-text note and
#     "start a new conversation". Pure pass-through to Core/memory/service.py, which owns validation.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter

from Core.memory import service as memory_service
from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    """기억 탭 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/memory/facts")
    async def memory_list():
        """사실 기억 전체 목록(추출·직접 작성 모두)."""
        return await asyncio.to_thread(memory_service.list_facts)

    @router.post("/api/memory/facts")
    async def memory_add(body: dict):
        """사실 기억 1건 추가 — body {"content", "category"}."""
        # 원값 그대로 넘긴다 — str() 강제 변환을 하면 정제기의 비문자열 거부가 무력화된다
        return await asyncio.to_thread(memory_service.add_fact, body.get("content"), body.get("category"))

    @router.put("/api/memory/facts/{fact_id}")
    async def memory_update(fact_id: int, body: dict):
        """사실 기억 1건 수정 — body {"content", "category"}. 추출된 기억의 읽기 전용 규칙은 서비스가 판정."""
        return await asyncio.to_thread(
            memory_service.update_fact, fact_id, body.get("content"), body.get("category"))

    @router.delete("/api/memory/facts/{fact_id}")
    async def memory_delete(fact_id: int):
        """사실 기억 1건 삭제."""
        return await asyncio.to_thread(memory_service.delete_fact, fact_id)

    @router.post("/api/memory/clear")
    async def memory_clear(body: dict):
        """범위별 초기화 — body {"scope": "extracted" | "user"}. 전체 삭제는 없다(범위를 반드시 지정)."""
        # scope는 원값 그대로 — 검증은 서비스가 한다
        return await asyncio.to_thread(memory_service.clear_facts, body.get("scope"))

    @router.get("/api/memory/note")
    async def memory_note_get():
        """사용자가 직접 남기는 메모(자유 텍스트) 조회."""
        return await asyncio.to_thread(memory_service.get_user_note)

    @router.put("/api/memory/note")
    async def memory_note_put(body: dict):
        """사용자 메모 저장 — body {"note": str}. 길이 상한 등 검증은 서비스가 한다."""
        return await asyncio.to_thread(memory_service.save_user_note, body.get("note"))

    @router.post("/api/memory/new-conversation")
    async def memory_new_conversation():
        """새 대화 시작(보고서 F3) — 기록·기억은 두고 현재 세션이 비어 있으면 재사용, 아니면 새 세션을 현재로
        (스펙 2026-10-08 §4-1). {ok, error, session_id, created, boundary_log_id}.
        POST /api/sessions의 별칭(스펙 2026-10-08 §5-2) — 같은 new_session을 부른다.
        메인 서버 재시작 없이 다음 턴부터 반영된다(메인 서버가 턴마다 현재 세션 포인터를 읽는다)."""
        return await asyncio.to_thread(memory_service.start_new_conversation)

    return router
