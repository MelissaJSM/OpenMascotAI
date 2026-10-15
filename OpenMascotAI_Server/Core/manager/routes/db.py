# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/db.py
# DB 상태·로그 초기화·설정 초기화·브라우저·백업/복원 (Core/manager/app.py에서 분리).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 SQL 탭(sql.js). 규칙은 전부 db_service,
# 라우트는 스레드 배선·재시작 예약·실행 상태 검사만 한다.
# EN: /api/db/* — DB status, log clearing, settings reset, structured table browser, and snapshot
#     export/import. Thin wrappers over db_service; mounted by app.py through ALL_BUILDERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os

from fastapi import APIRouter, UploadFile
from fastapi.responses import FileResponse
from starlette.background import BackgroundTask

from Core.manager import db_service
from Core.manager.context import ManagerContext
from Core.runtime.ui_text import ui_str, ui_value


def build_router(ctx: ManagerContext) -> APIRouter:
    """DB 관리 라우터를 만든다. ctx.supervisor(실행 상태·재시작)와 ctx.fire(백그라운드 재시작)를 쓴다."""
    router = APIRouter()

    # ── DB 상태·로그 초기화 (SQL 탭) ────────────────────────────
    @router.get("/api/db/status")
    async def db_status():
        """DB 파일 열기(=스키마 자동 보장) 성공 여부와 경로(db_service.status) — SQL 탭 상태 표시."""
        return await asyncio.to_thread(db_service.status)

    @router.post("/api/db/clear-logs")
    async def db_clear_logs():
        """대화 로그 전체 삭제 + memoryState 리셋(db_service.clear_logs). 실패는 ok=False 리포트."""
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
        """사용자 테이블 목록 + 행 수 — 브라우저 드롭다운 재료."""
        return await asyncio.to_thread(db_service.browse_tables)

    @router.get("/api/db/browse/rows")
    async def db_browse_rows(table: str = "", limit: int = 50, offset: int = 0):
        """한 테이블의 페이지 조회(PK DESC) — 컬럼 메타·행·전체 수. 범위 밖 offset은 빈 페이지."""
        return await asyncio.to_thread(db_service.browse_rows, table, limit, offset)

    @router.post("/api/db/browse/update")
    async def db_browse_update(body: dict):
        """셀 인라인 편집 저장 — body {"table","pk","column","value"}로 PK 기준 단일 컬럼 UPDATE."""
        return await asyncio.to_thread(
            db_service.browse_update, body.get("table", ""), body.get("pk"),
            body.get("column", ""), body.get("value"))

    @router.post("/api/db/browse/delete-row")
    async def db_browse_delete_row(body: dict):
        """행 1개 삭제 — body {"table","pk"}. 허용 테이블 화이트리스트는 db_service가 판정."""
        return await asyncio.to_thread(
            db_service.browse_delete_row, body.get("table", ""), body.get("pk"))

    # ── DB 백업(내보내기)·복원(가져오기) (SQL 탭) ────────────────
    @router.get("/api/db/export")
    async def db_export():
        """DB 스냅샷 파일을 내려보낸다(백업). 성공이면 FileResponse, 실패면 JSON {"ok": False, "error", "tech", "tech_i18n"}."""
        # 스냅샷(backup API)이라 메인 서버 실행 중에도 안전 — 상태 검사 없음
        out = await asyncio.to_thread(db_service.export_snapshot)
        if not out["ok"]:
            # 실패는 JSON — 프런트가 Content-Type으로 파일/오류를 구분한다
            # error는 고정 문구(ui_str) — sql.js tMsg. tech는 원문(exc_tech면 템플릿을 tech_i18n으로)
            return {"ok": False, "error": out["error"], **ui_value("tech", out.get("tech", ""))}
        # 임시 파일은 전송 완료 후 BackgroundTask가 지운다 (export_snapshot 계약)
        return FileResponse(out["path"], filename=out["filename"],
                            media_type="application/octet-stream",
                            background=BackgroundTask(os.remove, out["path"]))

    @router.post("/api/db/import")
    async def db_import(file: UploadFile):
        """업로드한 DB 파일로 교체(복원). 자식 프로세스가 하나도 떠 있지 않을 때만 — 그 확인과 교체를 수명 잠금 안에서 한 번에
        한다(supervisor.run_while_idle — 그동안 [시작]은 기다린다). 오류로 멈춘 뒤(overall "오류 발생")에도 된다.
        떠 있는 프로세스가 있어 거절하면 code "server_running" — 웹 데이터 탭이 [서버 잠시 멈추기]를 붙인다(탭별 기본 화면 5d)."""
        data = await file.read()            # 업로드는 잠금 밖에서 받는다 — 잠금은 확인·교체 동안만 쥔다
        # 실행 중 프로세스가 열고 있는 DB는 교체 금지 (스펙 1단계 — 라우트 담당)
        ran, result = await ctx.supervisor.run_while_idle(db_service.import_db, data)
        if not ran:
            return {"ok": False, "code": "server_running",
                    "error": ui_str("서버를 멈춘 뒤 되돌릴 수 있습니다 — 홈에서 [중지]를 누르세요")}
        return result

    return router
