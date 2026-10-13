# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/ui_prefs.py
# 관리 패널 설정 — DB 파일 옆 작은 JSON(data/ui_prefs.json). 웹 UI 언어(스펙 2026-09-15 ui-i18n §5-4)와
# DB 자동 백업 켜기·보관 개수(보고서 D19/F4, 기본 켜짐·7개), 진단 로그 파일 켜기(D18, 기본 꺼짐 — 결정 G9),
# 관리 패널을 켤 때 서버 자동 시작(F11, 기본 꺼짐 — 결정 G10. 이 PC의 설치에 딸린 값이라 DB 백업·복원을 따라가지 않는다),
# '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7, 기본 꺼짐 — 화면 표시만 바꾼다).
# serverSettings(설정 적용·재시작 흐름, 3중 드리프트 가드)와 분리해 이 값들의 변경이 메인 서버 재시작을 부르지 않게 하고,
# 창 제목(openmascotai.py)이 DB 초기화 없이 읽을 수 있게 한다. 한 파일을 여러 설정이 나눠 쓰므로 저장은 늘
# 읽기 → 고칠 키만 바꾸기 → 원자 교체다(다른 설정을 지우지 않는다).
# 부르는 곳: Core/manager/routes/ui_language.py(GET/PUT 언어·고급 설정 보기)·openmascotai.py(window_title)·Core/db/auto_backup.py(백업 설정)·
# Core/manager/diag_log.py·routes/maintenance.py(백업·진단 로그·자동 시작 설정 읽기·쓰기)·Core/manager/autostart.py(자동 시작).
# EN: Control-panel preferences stored in data/ui_prefs.json, kept apart from serverSettings so changing them never
#     triggers a main-server restart: UI language, DB auto-backup (on/keep, default on/7), the diagnostic
#     log file (default off), starting the main server with the panel (default off) and "show advanced settings"
#     (default off, display only). Every write merges into the
#     existing file atomically.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import tempfile
import threading

import Core.runtime.server_config as server_config

LANGUAGES = ("ko", "en")
AUTO_BACKUP_KEEP_DEFAULT = 7     # 자동 백업 보관 개수 기본값(결정 G9)
AUTO_BACKUP_KEEP_MAX = 60        # 보관 개수 상한 — 백업 하나가 DB 전체라 너무 많이 두지 않는다
_lock = threading.Lock()


def prefs_path() -> str:
    """설정 파일 경로 — DB 파일(data/lucia.db)과 같은 폴더의 ui_prefs.json. 매번 계산해 테스트의 DB_PATH 교체를 따라간다."""
    return os.path.join(os.path.dirname(server_config.DB_PATH), "ui_prefs.json")


def _read_all() -> dict:
    """설정 파일 전체 — 없거나 손상됐거나 객체가 아니면 {}(모든 값이 기본값)."""
    try:
        with open(prefs_path(), encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return {}
    return data if isinstance(data, dict) else {}


def _update(**fields) -> None:
    """설정 파일에서 fields의 키만 바꿔 원자적으로 저장한다(임시 파일 → os.replace) — 다른 키는 그대로 둔다."""
    path = prefs_path()
    folder = os.path.dirname(path)
    with _lock:
        data = _read_all()
        data.update(fields)
        os.makedirs(folder, exist_ok=True)
        fd, tmp = tempfile.mkstemp(dir=folder, prefix=".ui_prefs.", suffix=".tmp")
        try:
            with os.fdopen(fd, "w", encoding="utf-8") as f:
                json.dump(data, f)
            os.replace(tmp, path)
        except BaseException:
            try:
                os.unlink(tmp)
            except OSError:
                pass
            raise


def get_language() -> str:
    """"ko"·"en" 또는 ""(미정·파일 없음·손상·알 수 없는 값)."""
    lang = _read_all().get("language")
    return lang if lang in LANGUAGES else ""


def effective_language() -> str:
    """화면에 적용할 언어. 저장값이 있으면 그것, 없으면 기존 설치는 "ko"·새 설치는 ""(브라우저 언어가 정한다).

    기존 설치 판정 = DB 파일이 이미 있다(스펙 2026-09-15 ui-i18n §9). 지금까지 한국어 패널을 써 온 설치본이
    업데이트만으로 영어로 바뀌면 안 되고, 진짜 첫 설치에서만 브라우저 언어가 정하게 한다.
    """
    lang = get_language()
    if lang:
        return lang
    return "ko" if os.path.exists(server_config.DB_PATH) else ""


def set_language(lang: str) -> None:
    """언어 저장(다른 설정은 그대로). 알 수 없는 값은 ValueError."""
    if lang not in LANGUAGES:
        raise ValueError(f"unknown ui language: {lang!r}")
    _update(language=lang)


# ── DB 자동 백업(보고서 D19/F4) ───────────────────────────────────────────────
def valid_backup_keep(value) -> bool:
    """보관 개수로 쓸 수 있는 값인가 — 1~AUTO_BACKUP_KEEP_MAX의 정수(bool 제외). 관리 API가 거부 사유를 가를 때도 쓴다."""
    return isinstance(value, int) and not isinstance(value, bool) and 1 <= value <= AUTO_BACKUP_KEEP_MAX


def auto_backup_settings() -> dict:
    """{"enabled": bool, "keep": int} — 저장값이 없거나 깨졌으면 기본값(켜짐·7개)."""
    data = _read_all()
    enabled = data.get("auto_backup_enabled")
    keep = data.get("auto_backup_keep")
    return {"enabled": enabled if isinstance(enabled, bool) else True,
            "keep": keep if valid_backup_keep(keep) else AUTO_BACKUP_KEEP_DEFAULT}


def set_auto_backup(enabled=None, keep=None) -> dict:
    """자동 백업 켜기(bool)·보관 개수(1~AUTO_BACKUP_KEEP_MAX 정수) 중 준 것만 저장하고 저장 뒤 설정을 돌려준다. 잘못된 값은 ValueError."""
    fields = {}
    if enabled is not None:
        if not isinstance(enabled, bool):
            raise ValueError(f"auto backup enabled must be bool: {enabled!r}")
        fields["auto_backup_enabled"] = enabled
    if keep is not None:
        if not valid_backup_keep(keep):
            raise ValueError(f"auto backup keep must be 1..{AUTO_BACKUP_KEEP_MAX}: {keep!r}")
        fields["auto_backup_keep"] = keep
    if fields:
        _update(**fields)
    return auto_backup_settings()


# ── 진단 로그 파일(보고서 D18) ────────────────────────────────────────────────
def diag_log_enabled() -> bool:
    """진단 로그 파일(data/logs/server.log)을 남기는가 — 기본 꺼짐(결정 G9)."""
    return _read_all().get("diag_log_enabled") is True


def set_diag_log_enabled(enabled: bool) -> None:
    """진단 로그 파일 켜기·끄기 저장. bool이 아니면 ValueError."""
    if not isinstance(enabled, bool):
        raise ValueError(f"diag log enabled must be bool: {enabled!r}")
    _update(diag_log_enabled=enabled)


# ── 서버 자동 시작(보고서 F11) ────────────────────────────────────────────────
def auto_start_server() -> bool:
    """관리 패널을 켤 때 메인 서버도 시작하는가 — 기본 꺼짐(결정 G10). 로그인 시 패널 실행은 레지스트리가 곧 상태다(autostart)."""
    return _read_all().get("auto_start_server") is True


def set_auto_start_server(enabled: bool) -> None:
    """서버 자동 시작 켜기·끄기 저장. bool이 아니면 ValueError."""
    if not isinstance(enabled, bool):
        raise ValueError(f"auto start server must be bool: {enabled!r}")
    _update(auto_start_server=enabled)


# ── '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7, 스펙 2026-10-13 user-centered-ui §4-2) ───────────
def show_advanced() -> bool:
    """관리 패널이 고급 항목(세부 조정·기록·진단·데이터 표 편집)을 보이는가 — 기본 꺼짐. 화면 표시만 바꾸고 설정값은 그대로다."""
    return _read_all().get("show_advanced") is True


def set_show_advanced(enabled: bool) -> None:
    """'고급 설정 보기' 켜기·끄기 저장(다른 설정은 그대로). bool이 아니면 ValueError."""
    if not isinstance(enabled, bool):
        raise ValueError(f"show advanced must be bool: {enabled!r}")
    _update(show_advanced=enabled)
