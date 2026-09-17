# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/downloads.py
# 모델·런타임 다운로드 시작/취소·필수 파일 일괄 다운로드 (Core/manager/app.py에서 분리).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 라이브러리 탭(tabs/library.js).
# 잡 객체·키 목록은 ctx.downloads(Core/manager/downloads.py), 진행률은 WS download_progress로 흐른다.
# EN: /api/downloads/* — start/cancel one download job by key, or run all "essential" jobs sequentially
#     in the background. Jobs live in ctx.downloads; progress is pushed over the WS bus.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import APIRouter, HTTPException

from Core.manager.context import ManagerContext

logger = logging.getLogger("system")


def build_router(ctx: ManagerContext) -> APIRouter:
    """다운로드 라우터를 만든다. ctx.downloads(잡 레지스트리)와 ctx.fire(백그라운드 실행)를 쓴다."""
    router = APIRouter()
    downloads = ctx.downloads

    # ── 다운로드 ────────────────────────────────────────────────
    # 잡 단일 기동은 BaseJob.run()의 락 가드가 보장한다 — 아래 running 검사는
    # 불필요한 스레드 생성을 줄이려는 것일 뿐 경합 방어가 아니다.
    @router.post("/api/downloads/{key}/start")
    async def download_start(key: str):
        """키의 다운로드 잡을 백그라운드 스레드로 시작한다(이미 실행 중이면 아무것도 안 함). 모르는 키는 404."""
        job = _require_job(key)
        if not job.running:
            ctx.fire(asyncio.to_thread(job.run), f"다운로드 '{key}'")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    @router.post("/api/downloads/{key}/cancel")
    async def download_cancel(key: str):
        """키의 다운로드 잡에 취소를 요청한다(실제 중단은 잡 스레드가 다음 청크에서). 모르는 키는 404."""
        _require_job(key)
        downloads.cancel(key)
        return {"ok": True}

    @router.post("/api/downloads/essentials")
    async def download_essentials():
        """필수 파일(essential_keys) 잡을 순서대로 하나씩 백그라운드에서 돌린다. 응답은 즉시 {"ok": True}."""
        async def run_all():
            """잡을 하나씩 스레드에 넘겨 완료를 기다린다 — 동시 다운로드로 대역폭·디스크를 나누지 않는다."""
            for key in downloads.essential_keys():   # 순차 — 기존 일괄 버튼과 동일
                job = downloads.get(key)
                if job and not job.running:
                    logger.info(f"[다운로드] 일괄: '{key}' 시작")
                    await asyncio.to_thread(job.run)
        ctx.fire(run_all(), "필수 파일 일괄 다운로드")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    def _require_job(key: str):
        """키에 해당하는 잡을 돌려주고, 없으면 HTTPException(404)을 던진다."""
        job = downloads.get(key)
        if job is None:
            raise HTTPException(404, f"unknown download key: {key}")
        return job

    return router
