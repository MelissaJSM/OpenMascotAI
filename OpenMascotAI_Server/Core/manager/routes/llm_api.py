# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/llm_api.py
# LLM API 모드 보조 라우트(스펙 2026-09-10 §3-2·§7-2): 프리셋 목록, API 키 저장/삭제(재시작 없음),
# 연결 테스트(GET /models → 모델 목록). 키는 절대 응답에 싣지 않는다 — 힌트(뒤 4자)만.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException

import Core.runtime.server_config as server_config
from Core.ai.providers import presets
from Core.manager.context import ManagerContext
from Core.runtime import secrets


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/llm/presets")
    async def llm_presets():
        return {"presets": presets.listing()}

    @router.put("/api/llm/api-key")
    async def put_api_key(data: dict):
        preset = str((data or {}).get("preset") or "").strip().lower()
        key = str((data or {}).get("key") or "").strip()
        if preset not in server_config.API_PRESETS:
            raise HTTPException(400, f"알 수 없는 프리셋: {preset}")
        if not key:
            raise HTTPException(400, "API 키가 비어 있습니다")
        try:
            await asyncio.to_thread(secrets.set_api_key, preset, key)
        except ValueError as e:         # 공백·개행·제어문자
            raise HTTPException(400, str(e))
        return {"ok": True, "preset": preset, "hint": secrets.mask(key)}

    @router.delete("/api/llm/api-key")
    async def delete_api_key(preset: str):
        preset = str(preset or "").strip().lower()
        if preset not in server_config.API_PRESETS:
            raise HTTPException(400, f"알 수 없는 프리셋: {preset}")
        await asyncio.to_thread(secrets.delete_api_key, preset)
        return {"ok": True, "preset": preset}

    @router.post("/api/llm/test")
    async def llm_test(data: dict):
        """폼의 프리셋·base_url(아직 저장 전일 수 있다)과 저장된 키로 GET /models. 실패는 500이 아니라 ok=False.
        openai_compat은 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙)."""
        from Core.ai.providers.openai_compat import OpenAICompatProvider
        preset = str((data or {}).get("preset") or "").strip().lower()
        if preset not in server_config.API_PRESETS:      # PUT/DELETE와 같은 거부 — 조용히 openai로 바꾸지 않는다
            raise HTTPException(400, f"알 수 없는 프리셋: {preset}")
        base_url = str((data or {}).get("base_url") or "")
        if not secrets.has_api_key(preset):
            return {"ok": False, "models": [], "error": "이 프리셋의 API 키가 없습니다 — 먼저 저장하세요"}
        provider = OpenAICompatProvider(preset=preset, base_url=base_url, model="", context_tokens=1)
        try:
            models = await asyncio.wait_for(asyncio.to_thread(provider.list_models), timeout=15.0)
        except asyncio.TimeoutError:
            return {"ok": False, "models": [], "error": "15초 안에 응답이 없습니다 — base_url·네트워크를 확인하세요"}
        except Exception as e:      # noqa: BLE001 — 사유를 그대로 보여준다
            return {"ok": False, "models": [], "error": f"{e}"}
        return {"ok": True, "models": models, "error": None}

    return router
