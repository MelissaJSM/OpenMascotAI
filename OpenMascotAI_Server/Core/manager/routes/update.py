# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/update.py
# 서버 자체 업데이트 확인·적용·마지막 로그 (Core/manager/app.py에서 분리).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 업데이트 카드(update.js).
# 상태기계·다운로드·스테이징은 Core/manager/update/service.py(UpdateService), 진행 상태는 WS update_status로 흐른다.
# EN: /api/update/check|apply|last-log — thin wrappers over UpdateService (check feed, start the
#     download/stage job in the background, read the previous apply log).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter
from fastapi.responses import JSONResponse

from Core.manager.context import ManagerContext
from Core.runtime.ui_text import ui_msgs, ui_value


def build_router(ctx: ManagerContext) -> APIRouter:
    """업데이트 라우터를 만든다. ctx.update_service와 ctx.fire(백그라운드 잡 실행)를 쓴다."""
    router = APIRouter()
    update_service = ctx.update_service

    # ── 서버 자체 업데이트 ───────────────────────────────────────
    @router.post("/api/update/check")
    async def update_check():
        """최신 릴리스 조회(네트워크 — 스레드) 후 상태 스냅샷을 돌려준다. 실패도 200이며 error 필드에 담긴다."""
        return await asyncio.to_thread(update_service.check)

    @router.post("/api/update/apply")
    async def update_apply():
        """적용 시작 — start_apply로 상태 전이·검증을 한 뒤 다운로드 잡을 백그라운드로 돌린다.

        거부(진행 중·적용기 실행 중·업데이트 없음)는 409. 이후 진행은 WS download_progress/update_status로.
        """
        ok, reason = await asyncio.to_thread(update_service.start_apply)
        if not ok:
            # {"detail", "detail_i18n"} — HTTPException(409)과 같은 detail에 템플릿(웹 update.js tErr)
            return JSONResponse(status_code=409, content=ui_msgs([ui_value("msg", reason)]))
        ctx.fire(asyncio.to_thread(update_service.run_job), "서버 업데이트 다운로드")   # loc-ignore — 백그라운드 작업 이름(로그)
        return {"ok": True}

    @router.get("/api/update/last-log")
    async def update_last_log():
        """직전 적용기 로그(update-last.log 끝부분) — 없으면 빈 문자열."""
        return {"text": update_service.read_last_log()}

    return router
