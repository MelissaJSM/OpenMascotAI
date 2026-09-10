# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/vram.py
# POST /api/llm/vram-estimate — 폼 config(collectConfig() 결과)를 받아 GPU별 예상 VRAM을 돌려준다(스펙 4차 §3-3).
# 파일 stat·GGUF 헤더 읽기라 스레드로 뺀다. 실패해도 500 대신 notes에 사유를 실어 UI가 줄을 지우게 한다.
# 본문이 JSON 객체가 아니면 400 — 그 외에는 항상 estimate_per_gpu와 같은 형태({"gpus","llm","notes"}).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException, Request

from Core.hardware import vram_estimate
from Core.manager.context import ManagerContext


def _gpu_list() -> list:
    from Core.hardware import gpu_info          # 지연 import — 테스트가 바꿔 끼운다
    return gpu_info.get_all_vram_info()


def _compute(cfg: dict) -> dict:
    return vram_estimate.estimate_per_gpu(cfg, _gpu_list())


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
            return await asyncio.to_thread(_compute, body)
        except Exception as e:      # noqa: BLE001 — 추정은 곁가지, 실패로 UI를 깨지 않는다
            return {"gpus": [], "llm": None, "notes": [f"추정 실패: {type(e).__name__}: {e}"]}

    return router
