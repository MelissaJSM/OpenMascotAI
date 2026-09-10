# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/character.py
# 캐릭터 컨셉 자동 생성 API — 로컬 모드는 서버 정지 상태 전용(임시 llama-server 1회 기동),
# API 모드는 활성 프로바이더 1회 호출(서버 실행 중에도 가능). 모드 분기는 concept_gen.generate가 한다.
# ──────────────────────────────────────────────────────────────────────────────
from fastapi import APIRouter, HTTPException

from Core.manager import concept_gen
from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.post("/api/character/generate")
    async def character_generate(data: dict):
        """현재 폼 값(캐릭터 이름·유저 이름·profile)으로 컨셉을 생성해 돌려준다.

        요청 본문: {"character_name": str, "user_name": str, "profile": {...}}
        저장은 하지 않는다 — 결과는 UI가 컨셉 칸에 채우고 사용자가 검토 후 저장한다.
        """
        try:
            result = await concept_gen.generate(data or {}, ctx.supervisor, ctx.bus)
        except concept_gen.ConceptGenBusy as e:
            raise HTTPException(409, str(e))
        except concept_gen.ConceptGenError as e:
            raise HTTPException(400, str(e))
        return {"ok": True, **result}

    return router
