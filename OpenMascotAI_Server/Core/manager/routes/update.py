# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/update.py
# 서버 자체 업데이트 확인·적용·마지막 로그 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException

from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()
    update_service = ctx.update_service

    # ── 서버 자체 업데이트 ───────────────────────────────────────
    @router.post("/api/update/check")
    async def update_check():
        return await asyncio.to_thread(update_service.check)

    @router.post("/api/update/apply")
    async def update_apply():
        ok, reason = await asyncio.to_thread(update_service.start_apply)
        if not ok:
            raise HTTPException(409, reason)
        ctx.fire(asyncio.to_thread(update_service.run_job), "서버 업데이트 다운로드")
        return {"ok": True}

    @router.get("/api/update/last-log")
    async def update_last_log():
        return {"text": update_service.read_last_log()}

    return router
