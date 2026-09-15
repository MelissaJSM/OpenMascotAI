# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/
# 관리 서버 REST 라우터 — 도메인별 모듈(system·config·db·downloads·update·character·memory·llm_api·usage·vram·ui_language)이
# build_router(ctx) -> APIRouter 를 제공한다. 경로·응답 형태는 분할 전과 동일.
# ──────────────────────────────────────────────────────────────────────────────
from Core.manager.routes import character, config, db, downloads, llm_api, memory, system, ui_language, update, usage, vram

ALL_BUILDERS = (system.build_router, config.build_router, db.build_router,
                downloads.build_router, update.build_router, character.build_router,
                memory.build_router, llm_api.build_router, usage.build_router, vram.build_router,
                ui_language.build_router)
