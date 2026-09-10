# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/vram.py
# POST /api/llm/vram-estimate — 폼 config(collectConfig() 결과)를 받아 GPU별 예상 VRAM을 돌려준다(스펙 4차 §3-3).
# 파일 stat·GGUF 헤더 읽기라 스레드로 뺀다. 실패해도 500 대신 notes에 사유를 실어 UI가 줄을 지우게 한다.
# 본문이 JSON 객체가 아니면 400 — 그 외에는 항상 estimate_per_gpu와 같은 형태({"gpus","llm","notes"}).
# GPU 목록은 관리 서버 GPU 루프의 스냅샷(ctx.latest_gpus)을 쓴다 — gpu_info는 프로세스당 단일 스레드 계약이라
# 요청마다 직접 열거하면 1초 루프와 겹친다. 스냅샷이 비어 있을 때만(기동 직후·GPU 없음) 직접 열거로 폴백.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException, Request

from Core.hardware import gpu_info, vram_estimate
from Core.manager.context import ManagerContext


def _gpu_list(ctx: ManagerContext) -> list:
    gpus = ctx.latest_gpus()
    return gpus if gpus else gpu_info.get_all_vram_info()      # 호출 시 속성 조회 — 테스트가 바꿔 끼운다


def _compute(ctx: ManagerContext, cfg: dict) -> dict:
    return vram_estimate.estimate_per_gpu(cfg, _gpu_list(ctx))


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.post("/api/llm/vram-estimate")
    async def vram_estimate_route(request: Request):
        try:
            body = await request.json()
        except Exception:      # noqa: BLE001 — 깨진 JSON도 400
            body = None
        if not isinstance(body, dict):
            raise HTTPException(400, "본문은 설정 객체여야 합니다")
        try:
            return await asyncio.to_thread(_compute, ctx, body)
        except Exception as e:      # noqa: BLE001 — 추정은 곁가지, 실패로 UI를 깨지 않는다
            return {"gpus": [], "llm": None, "notes": [f"추정 실패: {type(e).__name__}: {e}"]}

    return router
