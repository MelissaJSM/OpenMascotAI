# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/llm_api.py
# LLM API 모드 보조 라우트(스펙 2026-09-10 §3-2·§7-2): 프리셋 목록, API 키 저장/삭제(재시작 없음),
# 연결 테스트(GET /models → 모델 목록). 키는 절대 응답에 싣지 않는다 — 힌트(뒤 4자)만.
# 연결 테스트는 저장과 같은 base_url 검사(config_service.api_base_url_problem)를 먼저 통과해야 저장된 키로 요청한다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 LLM 탭 API 모드 카드(tabs/llm/api_view.js).
# 키 저장소는 Core/runtime/secrets.py, 프리셋 표는 Core/llm/providers/presets.py.
# EN: /api/llm/presets, PUT/DELETE /api/llm/api-key, POST /api/llm/test — API-mode helpers for the web
#     LLM tab. Keys go through secrets.py and never appear in responses (masked hint only).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException
from fastapi.responses import JSONResponse

import Core.runtime.server_config as server_config
from Core.llm.providers import presets
from Core.manager import config_service
from Core.manager.context import ManagerContext
from Core.runtime import secrets
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs, ui_str, ui_value


def build_router(ctx: ManagerContext) -> APIRouter:
    """LLM API 모드 보조 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/llm/presets")
    async def llm_presets():
        """프리셋 표(이름·기본 base_url·kind 등)를 UI 드롭다운용으로 돌려준다."""
        return {"presets": presets.listing()}

    @router.put("/api/llm/api-key")
    async def put_api_key(data: dict):
        """프리셋의 API 키를 저장한다(재시작 없음). body {"preset", "key"}.

        모르는 프리셋·빈 키는 400. 응답 hint는 마스킹된 뒤 4자 — 키 원문은 싣지 않는다.
        """
        preset = str((data or {}).get("preset") or "").strip().lower()
        key = str((data or {}).get("key") or "").strip()
        if preset not in server_config.API_PRESETS:
            return _bad_preset(preset)
        if not key:
            raise HTTPException(400, ui_str("API 키가 비어 있습니다"))
        try:
            # 검증은 요청 프리셋, 저장은 표의 key_preset(openai_responses → openai 키 공유, 스펙 2차 §2-2)
            await asyncio.to_thread(secrets.set_api_key, presets.key_preset_for(preset), key)
        except ValueError as e:         # 공백·개행·제어문자
            return JSONResponse(status_code=400, content=ui_msgs([ui_value("msg", exc_text(e))]))
        return {"ok": True, "preset": preset, "hint": secrets.mask(key)}

    @router.delete("/api/llm/api-key")
    async def delete_api_key(preset: str):
        """프리셋의 저장된 API 키를 지운다(쿼리 ?preset=). 키를 공유하는 프리셋(key_preset)이 같이 영향받는다."""
        preset = str(preset or "").strip().lower()
        if preset not in server_config.API_PRESETS:
            return _bad_preset(preset)
        await asyncio.to_thread(secrets.delete_api_key, presets.key_preset_for(preset))
        return {"ok": True, "preset": preset}

    @router.post("/api/llm/test")
    async def llm_test(data: dict):
        """폼의 프리셋·base_url(아직 저장 전일 수 있다)과 저장된 키로 모델 목록 조회. 실패는 500이 아니라 ok=False.
        base_url이 저장 검증(api_base_url_problem)에 걸리면 키를 보내지 않고 그 사유로 끝낸다(보안 부록 S10).
        프로바이더 모듈은 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙). 설정을 바꾸지 않으므로
        registry를 거치지 않고 프리셋 표의 kind로 직접 분기한다 — anthropic은 전용 프로바이더,
        responses/chat은 같은 GET /models이라 OpenAICompatProvider."""
        preset = str((data or {}).get("preset") or "").strip().lower()
        if preset not in server_config.API_PRESETS:      # PUT/DELETE와 같은 거부 — 조용히 openai로 바꾸지 않는다
            return _bad_preset(preset)
        base_url = str((data or {}).get("base_url") or "")
        problem = await asyncio.to_thread(config_service.api_base_url_problem, preset, base_url, "error")
        if problem:
            return {"ok": False, "models": [], **problem}
        if not secrets.has_api_key(presets.key_preset_for(preset)):
            return {"ok": False, "models": [], **ui_fields("error", "이 프리셋의 API 키가 없습니다 — 먼저 저장하세요")}
        if presets.kind_for(preset) == "anthropic":
            from Core.llm.providers.anthropic_native import AnthropicProvider as provider_cls
        else:
            from Core.llm.providers.openai_compat import OpenAICompatProvider as provider_cls
        provider = provider_cls(preset=preset, base_url=base_url, model="", context_tokens=1)
        try:
            models = await asyncio.wait_for(asyncio.to_thread(provider.list_models), timeout=15.0)
        except asyncio.TimeoutError:
            return {"ok": False, "models": [], **ui_fields("error", "{0}초 안에 응답이 없습니다 — base_url·네트워크를 확인하세요", 15)}
        except Exception as e:      # noqa: BLE001 — 사유를 그대로 보여준다
            return {"ok": False, "models": [], **ui_value("error", exc_text(e))}
        return {"ok": True, "models": models, "error": None, "error_i18n": None}

    return router


def _bad_preset(preset: str) -> JSONResponse:
    """400 {"detail", "detail_i18n"} — HTTPException(400, 문구)와 같은 detail에 템플릿을 덧붙인다(웹 tErr)."""
    return JSONResponse(status_code=400, content=ui_msgs([ui_fields("msg", "알 수 없는 프리셋: {0}", preset)]))
