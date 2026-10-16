# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/vram.py
# POST /api/llm/vram-estimate — 폼 config(collectConfig() 결과)를 받아 GPU별 예상 VRAM을 돌려준다(스펙 4차 §3-3).
# 파일 stat·GGUF 헤더 읽기라 스레드로 뺀다. 실패해도 500 대신 notes에 쉬운 문장 하나를 실어 UI가 줄을 지우게 하고, 예외 원문은
# tech(+tech_i18n — 웹 tabs/llm/estimate.js가 실패 한 줄 아래 '▸ 자세히'에 넣는다)로 따로 싣는다(스펙 2026-10-13 control-panel-ui §6-2).
# 본문이 JSON 객체가 아니면 400 — 그 외에는 항상 estimate_per_gpu와 같은 형태({"gpus","llm","notes"}, 실패면 tech가 더해진다).
# GPU 목록은 관리 서버 GPU 루프의 스냅샷(ctx.latest_gpus)만 쓴다 — gpu_info는 프로세스당 단일 스레드 계약이라
# 라우트가 직접 열거하면 1초 루프와 겹친다. 스냅샷은 기동 시 1회 열거로 늘 채워지고(비면 GPU 0개),
# 조회 실패 틱에는 이전 값이 유지된다(app._update_gpu_snapshot).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 대화 모델 탭의 그래픽카드 메모리 예상(tabs/llm/estimate.js·
# tabs/llm.js, 폼 변경마다).
# EN: POST /api/llm/vram-estimate — per-GPU VRAM estimate for the form's config, computed off-thread by
#     Core/hardware/vram_estimate using the manager's cached GPU snapshot. Never 500s on estimate failure.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException, Request

from Core.hardware import vram_estimate
from Core.manager.context import ManagerContext
from Core.runtime.ui_text import tech_value, ui_str, ui_text


def _compute(ctx: ManagerContext, cfg: dict) -> dict:
    """워커 스레드에서 추정 실행 — GPU 목록은 ctx.latest_gpus() 스냅샷(직접 열거 금지, 헤더 참조). 테스트가 바꿔 끼운다."""
    return vram_estimate.estimate_per_gpu(cfg, ctx.latest_gpus())


def build_router(ctx: ManagerContext) -> APIRouter:
    """VRAM 추정 라우터를 만든다. ctx.latest_gpus(GPU 스냅샷)를 쓴다."""
    router = APIRouter()

    @router.post("/api/llm/vram-estimate")
    async def vram_estimate_route(request: Request):
        """폼 config(JSON 객체)를 받아 {"gpus", "llm", "notes"}를 돌려준다. 객체가 아니면 400, 추정 실패는 notes에 쉬운 문장
        (기본 화면 비고 줄)과 tech·tech_i18n에 예외 원문."""
        try:
            body = await request.json()
        except Exception:      # noqa: BLE001 — 깨진 JSON도 400
            body = None
        if not isinstance(body, dict):
            raise HTTPException(400, ui_str("본문은 설정 객체여야 합니다"))
        try:
            return await asyncio.to_thread(_compute, ctx, body)
        except Exception as e:      # noqa: BLE001 — 추정은 곁가지, 실패로 UI를 깨지 않는다
            return {"gpus": [], "llm": None,
                    **vram_estimate.notes_payload([ui_text("그래픽카드 메모리 예상을 계산하지 못했습니다")]),
                    **tech_value(e)}

    return router
