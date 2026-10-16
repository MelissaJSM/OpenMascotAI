# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/maintenance.py
# 관리 패널 유지 설정 API — DB 자동 백업(보고서 D19/F4: 켜기·보관 개수·백업 목록), 진단 로그 파일(D18: 켜기·끄기),
# 자동 시작(F11: 관리 패널을 켤 때 서버 자동 시작·Windows 로그인 시 관리 패널 실행), 자동 백업 폴더 열기(데이터 탭 '자동 백업' 카드의
# [폴더 열기] — 탭별 기본 화면 5d, 스펙 2026-10-13 control-panel-ui §4-7: 열 폴더는 서버가 정한다, 요청은 경로를 받지 않는다).
# 값은 data/ui_prefs.json(Core/runtime/ui_prefs)에 두고 재시작 없이 바로 반영한다(진단 로그는 핸들러를 곧바로 붙이거나 뗀다).
# 로그인 시 실행은 HKCU Run 값 하나가 곧 상태다(autostart). 잘못된 값은 400, 레지스트리 쓰기·폴더 열기 실패는 500 — 모두
# 사람 말 사유({"detail", "detail_i18n"} — 웹 api.js가 tErr로 번역한다; 폴더 열기 실패는 원문 tech·tech_i18n도 — 웹 '▸ 자세히').
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면은 웹 홈(관리 패널 자동 시작 — tabs/monitoring/panel_prefs.js),
# 고급 '기록·진단' 탭(진단 로그 파일 — tabs/logs/diag_log.js), 데이터 탭(자동 백업·[폴더 열기] — tabs/sql/auto_backup.js).
# EN: Maintenance settings API — DB auto-backup (enabled/keep + list of auto snapshots), the optional diagnostic log
#     file (enabled) and auto start (start the main server with the panel; launch the panel at Windows sign-in via
#     HKCU Run), plus opening the automatic-backup folder in the file manager (the server picks the folder). Applied
#     immediately; invalid input gets a 400 and a registry or file-manager failure a 500, all with translatable reasons.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

from fastapi import APIRouter
from fastapi.responses import JSONResponse

from Core.db import auto_backup
from Core.manager import autostart, browse, diag_log
from Core.runtime import ui_prefs
from Core.runtime.ui_text import exc_text, tech_value, ui_fields, ui_msgs

logger = logging.getLogger("system.maintenance")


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


def _autostart_payload() -> dict:
    """자동 시작 설정 응답 — 서버 자동 시작(ui_prefs), 로그인 시 실행 등록 여부·지원 여부·옛 경로 등록(옮긴 설치) 여부."""
    login = autostart.login_status()
    return {"server": ui_prefs.auto_start_server(), "login": login["registered"],
            "login_supported": login["supported"], "login_stale": login["stale"]}


def _autostart_problems(data: dict) -> list:
    """자동 시작 요청의 거부 사유 목록(ui_fields("msg", …)) — 비면 통과. 준 값(None이 아닌 것)만 본다."""
    problems = []
    server = data.get("server")
    if server is not None and not isinstance(server, bool):
        problems.append(ui_fields("msg", "서버 자동 시작 값은 켬·끔(true·false)이어야 합니다"))
    login = data.get("login")
    if login is not None and not isinstance(login, bool):
        problems.append(ui_fields("msg", "로그인 시 실행 값은 켬·끔(true·false)이어야 합니다"))
    elif login is not None and not autostart.supported():
        problems.append(ui_fields("msg", "로그인 시 관리 패널 실행은 Windows에서만 설정할 수 있습니다"))
    return problems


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

    @router.post("/api/backup/open-folder")
    async def open_backup_folder():
        """'자동 백업' 카드 [폴더 열기] — 자동 백업 폴더(data/backups, 없으면 만든다)를 파일 관리자로 연다. 열 폴더는 서버가 정한다(본문을
        읽지 않는다 — 다른 경로를 열 수 없다). 열지 못하면 500 — 쉬운 사유(detail·detail_i18n)와 원문(tech·tech_i18n, 웹 '▸ 자세히')."""
        folder = auto_backup.backups_dir()
        try:
            await asyncio.to_thread(os.makedirs, folder, exist_ok=True)
            await asyncio.to_thread(browse.open_folder, folder)
        except OSError as e:
            problem = ui_fields("msg", "백업 폴더를 열지 못했습니다 — 서버 폴더의 data/backups를 직접 열어 보세요")
            return JSONResponse(status_code=500, content={**ui_msgs([problem]), **tech_value(e)})
        return {"ok": True, "folder": folder}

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

    # ── 자동 시작(보고서 F11) — 관리 패널을 켤 때 서버 자동 시작·Windows 로그인 시 관리 패널 실행 ──
    @router.get("/api/autostart")
    async def get_autostart():
        """{"server", "login", "login_supported", "login_stale"} — 레지스트리를 읽으므로 스레드에서."""
        return await asyncio.to_thread(_autostart_payload)

    @router.put("/api/autostart")
    async def put_autostart(data: dict):
        """body {"server"?: bool, "login"?: bool} — 준 것만 바로 반영한다(재시작 없음). login 참은 지금 경로로 다시 등록한다
        (옮긴 설치도 고친다). 잘못된 값·Windows가 아닌 OS의 login은 400, 레지스트리 쓰기 실패는 500(사람 말 사유)."""
        data = data or {}
        problems = _autostart_problems(data)
        if problems:
            return _bad_request(problems)
        if data.get("server") is not None:
            await asyncio.to_thread(ui_prefs.set_auto_start_server, data["server"])
        login = data.get("login")
        if login is not None:
            try:
                await asyncio.to_thread(autostart.set_login, login)
            except OSError as e:
                # 기본 화면(홈 '켜는 방법' 결과 알림)에는 할 일까지 쉬운 말로, 원문은 tech와 서버 기록(고급 '기록·진단')에만(관리 패널 5d 후속)
                logger.warning(f"Windows 시작 프로그램 {'등록' if login else '해제'} 실패: {exc_text(e)}")   # loc-ignore — 서버 기록(원문)
                problem = (ui_fields("msg", "Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 "
                                     "프로그램이 막고 있는지 확인하세요") if login
                           else ui_fields("msg", "Windows 시작 프로그램에서 빼지 못했습니다 — 잠시 뒤 다시 꺼 보고, 계속되면 백신 "
                                          "프로그램이 막고 있는지 확인하세요"))
                return JSONResponse(status_code=500, content={**ui_msgs([problem]), **tech_value(e)})
        return await asyncio.to_thread(_autostart_payload)

    return router
