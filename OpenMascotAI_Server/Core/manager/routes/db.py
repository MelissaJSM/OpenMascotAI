# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/db.py
# DB 상태·로그 초기화·설정 초기화·브라우저·백업/복원 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os

from fastapi import APIRouter, UploadFile
from fastapi.responses import FileResponse
from starlette.background import BackgroundTask

from Core.manager import db_service
from Core.manager.context import ManagerContext
from Core.runtime.ui_text import ui_str


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    # ── DB 상태·로그 초기화 (SQL 탭) ────────────────────────────
    @router.get("/api/db/status")
    async def db_status():
        return await asyncio.to_thread(db_service.status)

    @router.post("/api/db/clear-logs")
    async def db_clear_logs():
        return await asyncio.to_thread(db_service.clear_logs)

    @router.post("/api/db/reset-settings")
    async def db_reset_settings():
        """설정을 스키마 기본값으로 초기화. 메인 서버 실행 중이면 재시작으로 반영
        (PUT /api/config의 설정 변경 후 재시작과 동일 패턴)."""
        result = await asyncio.to_thread(db_service.reset_settings)
        restarted = False
        if result.get("ok") and ctx.supervisor.procs["main"].alive:
            ctx.fire(ctx.supervisor.restart(), "설정 초기화 후 재시작")   # loc-ignore — 백그라운드 작업 이름(로그)
            restarted = True
        return {**result, "restarted": restarted}

    # ── DB 브라우저 (SQL 탭 구조화 뷰어) ─────────────────────────
    # 안전 규칙(식별자 실존 검증·PK 편집 거부·삭제 화이트리스트)은 전부
    # db_service.browse_*가 수행한다 — 라우트는 배선만.
    @router.get("/api/db/browse/tables")
    async def db_browse_tables():
        return await asyncio.to_thread(db_service.browse_tables)

    @router.get("/api/db/browse/rows")
    async def db_browse_rows(table: str = "", limit: int = 50, offset: int = 0):
        return await asyncio.to_thread(db_service.browse_rows, table, limit, offset)

    @router.post("/api/db/browse/update")
    async def db_browse_update(body: dict):
        return await asyncio.to_thread(
            db_service.browse_update, body.get("table", ""), body.get("pk"),
            body.get("column", ""), body.get("value"))

    @router.post("/api/db/browse/delete-row")
    async def db_browse_delete_row(body: dict):
        return await asyncio.to_thread(
            db_service.browse_delete_row, body.get("table", ""), body.get("pk"))

    # ── DB 백업(내보내기)·복원(가져오기) (SQL 탭) ────────────────
    @router.get("/api/db/export")
    async def db_export():
        # 스냅샷(backup API)이라 메인 서버 실행 중에도 안전 — 상태 검사 없음
        out = await asyncio.to_thread(db_service.export_snapshot)
        if not out["ok"]:
            # 실패는 JSON — 프런트가 Content-Type으로 파일/오류를 구분한다
            return {"ok": False, "error": out["error"]}      # 고정 문구(ui_str) — sql.js tMsg
        # 임시 파일은 전송 완료 후 BackgroundTask가 지운다 (export_snapshot 계약)
        return FileResponse(out["path"], filename=out["filename"],
                            media_type="application/octet-stream",
                            background=BackgroundTask(os.remove, out["path"]))

    @router.post("/api/db/import")
    async def db_import(file: UploadFile):
        # 실행 중 프로세스가 열고 있는 DB는 교체 금지 (스펙 1단계 — 라우트 담당)
        if ctx.supervisor.snapshot()["overall"] != "stopped":
            return {"ok": False,
                    "error": ui_str("서버를 먼저 중지하세요 — 실행 중에는 DB를 교체할 수 없습니다")}
        data = await file.read()
        return await asyncio.to_thread(db_service.import_db, data)

    return router
