# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/
# 관리 서버 REST 라우터 — 도메인별 모듈(system·config·db·downloads·update·character·memory·llm_api·usage·vram·ui_language·
# maintenance·export·diagnostics·tts·sessions·lora_merge)이 build_router(ctx) -> APIRouter 를 제공한다. 경로·응답 형태는 분할 전과 동일.
# 진입점: Core/manager/app.py의 create_app이 ALL_BUILDERS를 순회하며 각 라우터를 include_router 한다.
# EN: Package of REST routers for the manager panel, one module per domain. app.py iterates ALL_BUILDERS,
#     calling build_router(ctx) on each and mounting the result.
# ──────────────────────────────────────────────────────────────────────────────
from Core.manager.routes import (character, config, db, diagnostics, downloads, export, llm_api, lora_merge, maintenance,
                                 memory, sessions, system, tts, ui_language, update, usage, vram)

# 라우터 빌더 목록 — app.py가 이 순서대로 마운트한다(경로가 겹치지 않으므로 순서는 의미 없음).
ALL_BUILDERS = (system.build_router, config.build_router, db.build_router,
                downloads.build_router, update.build_router, character.build_router,
                memory.build_router, llm_api.build_router, usage.build_router, vram.build_router,
                ui_language.build_router, maintenance.build_router, export.build_router, diagnostics.build_router,
                tts.build_router, sessions.build_router, lora_merge.build_router)
