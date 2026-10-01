# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/maintenance.py
# 관리 패널 유지 설정 API — DB 자동 백업(보고서 D19/F4: 켜기·보관 개수·백업 목록)과 진단 로그 파일(D18: 켜기·끄기).
# 값은 data/ui_prefs.json(Core/runtime/ui_prefs)에 두고 재시작 없이 바로 반영한다(진단 로그는 핸들러를 곧바로 붙이거나 뗀다).
# 잘못된 값은 400 + 사람 말 사유({"detail", "detail_i18n"} — 웹 api.js가 tErr로 번역한다).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면은 웹 W3 묶음이 만든다.
# EN: Maintenance settings API — DB auto-backup (enabled/keep + list of auto snapshots) and the optional
#     diagnostic log file (enabled). Stored in ui_prefs.json and applied immediately; invalid input gets a 400 with
#     translatable reasons. UI comes in a later web bundle.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter
from fastapi.responses import JSONResponse

from Core.db import auto_backup
from Core.manager import diag_log
from Core.runtime import ui_prefs
from Core.runtime.ui_text import ui_fields, ui_msgs


def _backup_payload() -> dict:
    """백업 설정 응답 — 켜기·보관 개수(허용 범위 포함)·폴더·자동 백업 이름(최신부터)."""
    settings = ui_prefs.auto_backup_settings()
    return {**settings, "keep_min": 1, "keep_max": ui_prefs.AUTO_BACKUP_KEEP_MAX,
            "folder": auto_backup.backups_dir(), "backups": list(reversed(auto_backup.list_auto_backups()))}


def _diag_payload() -> dict:
    """진단 로그 설정 응답 — 저장된 켜기 여부, 지금 파일에 쓰는 중인지(active), 파일 경로."""
    return {"enabled": ui_prefs.diag_log_enabled(), "active": diag_log.current_handler() is not None,
            "path": diag_log.log_path()}


def _backup_problems(data: dict) -> list:
    """백업 설정 요청의 거부 사유 목록(ui_fields("msg", …)) — 비면 통과. 준 값만 본다."""
    problems = []
    enabled = data.get("enabled")
    if enabled is not None and not isinstance(enabled, bool):
        problems.append(ui_fields("msg", "자동 백업 켜기 값은 켬·끔(true·false)이어야 합니다"))
    keep = data.get("keep")
    if keep is not None and not ui_prefs.valid_backup_keep(keep):
        problems.append(ui_fields("msg", "보관 개수는 {0}~{1} 사이의 정수여야 합니다", 1, ui_prefs.AUTO_BACKUP_KEEP_MAX))
    return problems


def _bad_request(problems: list) -> JSONResponse:
    """400 응답 — {"detail": 사유들, "detail_i18n": 번역 템플릿들}(routes/update.py 409와 같은 모양)."""
    return JSONResponse(status_code=400, content=ui_msgs(problems))


def build_router(ctx) -> APIRouter:
    """유지 설정 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/backup/settings")
    async def get_backup_settings():
        """DB 자동 백업 설정과 자동 백업 목록(최신부터) — 파일 목록을 읽으므로 스레드에서."""
        return await asyncio.to_thread(_backup_payload)

    @router.put("/api/backup/settings")
    async def put_backup_settings(data: dict):
        """body {"enabled"?: bool, "keep"?: 1~keep_max 정수} — 준 것만 저장한다. 잘못된 값은 400(사람 말 사유)."""
        problems = _backup_problems(data)
        if problems:
            return _bad_request(problems)
        await asyncio.to_thread(ui_prefs.set_auto_backup, data.get("enabled"), data.get("keep"))
        return await asyncio.to_thread(_backup_payload)

    @router.get("/api/diagnostics/log-file")
    async def get_diag_log():
        """진단 로그 파일 설정 — {"enabled", "active", "path"}."""
        return await asyncio.to_thread(_diag_payload)

    @router.put("/api/diagnostics/log-file")
    async def put_diag_log(data: dict):
        """body {"enabled": bool} — 저장하고 곧바로 적용한다(재시작 없음). bool이 아니면 400(사람 말 사유)."""
        enabled = data.get("enabled")
        if not isinstance(enabled, bool):
            return _bad_request([ui_fields("msg", "진단 로그 파일 켜기 값은 켬·끔(true·false)이어야 합니다")])
        await asyncio.to_thread(ui_prefs.set_diag_log_enabled, enabled)
        await asyncio.to_thread(diag_log.apply, enabled)
        return await asyncio.to_thread(_diag_payload)

    return router
