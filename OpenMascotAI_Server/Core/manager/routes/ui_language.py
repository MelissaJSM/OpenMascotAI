# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/ui_language.py
# GET/PUT /api/ui-language — 관리 패널 UI 언어(스펙 2026-09-15 ui-i18n §5-4). 설정 적용 흐름과 무관 — 재시작 없음.
# GET/PUT /api/ui-view — '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7). 화면 표시만 바꾸고 바로 저장한다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 i18n 부트스트랩(i18n.js)·언어 토글·'고급 설정 보기' 스위치(view.js).
# 저장소는 Core/runtime/ui_prefs.py(serverSettings와 별개 파일) — 클라이언트 앱 언어와도 독립이다.
# EN: Read/write the web panel's UI language ("ko"/"en") and its "show advanced settings" switch via ui_prefs.
#     Independent of server settings and of the desktop client; no restart involved.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException

from Core.manager.context import ManagerContext
from Core.runtime import ui_prefs


def build_router(ctx: ManagerContext) -> APIRouter:
    """UI 언어·'고급 설정 보기' 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/ui-language")
    async def get_ui_language():
        """현재 유효 언어 {"language": "ko"|"en"} — 저장값이 없으면 ui_prefs가 기본값을 정한다."""
        # 저장값이 없을 때 기존 설치는 "ko"로 답한다 — 브라우저 언어가 영어라고 쓰던 패널이 영어로 바뀌면 안 된다(스펙 §9).
        return {"language": await asyncio.to_thread(ui_prefs.effective_language)}

    @router.put("/api/ui-language")
    async def put_ui_language(data: dict):
        """언어 저장 — body {"language": "ko"|"en"}. 그 외 값은 400(개발자용 영문 문구, 화면에 안 보임)."""
        lang = data.get("language")
        if lang not in ui_prefs.LANGUAGES:
            raise HTTPException(400, "language must be 'ko' or 'en'")
        await asyncio.to_thread(ui_prefs.set_language, lang)
        return {"ok": True, "language": lang}

    @router.get("/api/ui-view")
    async def get_ui_view():
        """'고급 설정 보기' {"advanced": bool} — 저장값이 없으면 꺼짐(스펙 2026-10-13 user-centered-ui §4-2)."""
        return {"advanced": await asyncio.to_thread(ui_prefs.show_advanced)}

    @router.put("/api/ui-view")
    async def put_ui_view(data: dict):
        """'고급 설정 보기' 저장 — body {"advanced": bool}. bool이 아니면 400(개발자용 영문 문구, 화면에 안 보임)."""
        advanced = data.get("advanced")
        if not isinstance(advanced, bool):
            raise HTTPException(400, "advanced must be true or false")
        await asyncio.to_thread(ui_prefs.set_show_advanced, advanced)
        return {"ok": True, "advanced": advanced}

    return router
