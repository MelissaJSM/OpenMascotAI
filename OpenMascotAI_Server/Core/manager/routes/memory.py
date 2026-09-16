# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/memory.py
# 사실 기억 API(기억 탭) — 목록·추가·수정·삭제·범위별 초기화(scope=extracted|user)·사용자 메모(GET/PUT). 규칙은 memory_service, 라우트는 배선만.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter

from Core.memory import service as memory_service
from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/memory/facts")
    async def memory_list():
        return await asyncio.to_thread(memory_service.list_facts)

    @router.post("/api/memory/facts")
    async def memory_add(body: dict):
        # 원값 그대로 넘긴다 — str() 강제 변환을 하면 정제기의 비문자열 거부가 무력화된다
        return await asyncio.to_thread(memory_service.add_fact, body.get("content"), body.get("category"))

    @router.put("/api/memory/facts/{fact_id}")
    async def memory_update(fact_id: int, body: dict):
        return await asyncio.to_thread(
            memory_service.update_fact, fact_id, body.get("content"), body.get("category"))

    @router.delete("/api/memory/facts/{fact_id}")
    async def memory_delete(fact_id: int):
        return await asyncio.to_thread(memory_service.delete_fact, fact_id)

    @router.post("/api/memory/clear")
    async def memory_clear(body: dict):
        # scope는 원값 그대로 — 검증은 서비스가 한다
        return await asyncio.to_thread(memory_service.clear_facts, body.get("scope"))

    @router.get("/api/memory/note")
    async def memory_note_get():
        return await asyncio.to_thread(memory_service.get_user_note)

    @router.put("/api/memory/note")
    async def memory_note_put(body: dict):
        return await asyncio.to_thread(memory_service.save_user_note, body.get("note"))

    return router
