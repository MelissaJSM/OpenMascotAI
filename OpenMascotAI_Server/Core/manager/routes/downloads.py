# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/downloads.py
# 모델·런타임 다운로드 시작/취소·필수 파일 일괄 다운로드 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import APIRouter, HTTPException

from Core.manager.context import ManagerContext

logger = logging.getLogger("system")


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()
    downloads = ctx.downloads

    # ── 다운로드 ────────────────────────────────────────────────
    # 잡 단일 기동은 BaseJob.run()의 락 가드가 보장한다 — 아래 running 검사는
    # 불필요한 스레드 생성을 줄이려는 것일 뿐 경합 방어가 아니다.
    @router.post("/api/downloads/{key}/start")
    async def download_start(key: str):
        job = _require_job(key)
        if not job.running:
            ctx.fire(asyncio.to_thread(job.run), f"다운로드 '{key}'")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    @router.post("/api/downloads/{key}/cancel")
    async def download_cancel(key: str):
        _require_job(key)
        downloads.cancel(key)
        return {"ok": True}

    @router.post("/api/downloads/essentials")
    async def download_essentials():
        async def run_all():
            for key in downloads.essential_keys():   # 순차 — 기존 일괄 버튼과 동일
                job = downloads.get(key)
                if job and not job.running:
                    logger.info(f"[다운로드] 일괄: '{key}' 시작")
                    await asyncio.to_thread(job.run)
        ctx.fire(run_all(), "필수 파일 일괄 다운로드")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    def _require_job(key: str):
        job = downloads.get(key)
        if job is None:
            raise HTTPException(404, f"unknown download key: {key}")
        return job

    return router
