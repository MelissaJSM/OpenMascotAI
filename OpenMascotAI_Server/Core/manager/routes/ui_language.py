# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/ui_language.py
# GET/PUT /api/ui-language — 관리 패널 UI 언어(스펙 2026-09-15 ui-i18n §5-4). 설정 적용 흐름과 무관 — 재시작 없음.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException

from Core.manager.context import ManagerContext
from Core.runtime import ui_prefs


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/ui-language")
    async def get_ui_language():
        # 저장값이 없을 때 기존 설치는 "ko"로 답한다 — 브라우저 언어가 영어라고 쓰던 패널이 영어로 바뀌면 안 된다(스펙 §9).
        return {"language": await asyncio.to_thread(ui_prefs.effective_language)}

    @router.put("/api/ui-language")
    async def put_ui_language(data: dict):
        lang = data.get("language")
        if lang not in ui_prefs.LANGUAGES:
            raise HTTPException(400, "language must be 'ko' or 'en'")
        await asyncio.to_thread(ui_prefs.set_language, lang)
        return {"ok": True, "language": lang}

    return router
