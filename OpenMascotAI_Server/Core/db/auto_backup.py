# ──────────────────────────────────────────────────────────────────────────────
# Core/db/auto_backup.py
# DB 자동 백업(보고서 D19/F4) — data/backups/lucia-auto-YYYYMMDD-HHMMSS[-이유].db 스냅샷과 최근 N개 보관(기본 7).
#   · 관리 패널 기동 때 하루 1회(daily_snapshot — Core/manager/app.py lifespan이 스레드로 부른다).
#   · 되돌릴 수 없는 작업 직전 1회(before_destructive) — 대화 로그 전체 삭제·서버 설정 초기화. 공용 지점은
#     DatabaseManager.delete_all_logs·reset_settings 맨 앞이라 관리 패널 경로(db_service)와 메인 서버 WS 경로
#     (handlers/logs.handle_log_delete_all)가 같이 지난다. DB 복원은 기존 복원 전 백업(db_backup)이 같은 역할이다.
# 스냅샷은 sqlite backup API(DatabaseManager.snapshot_to)를 쓰고 임시 이름에 쓴 뒤 바꾼다. 켜기·보관 개수는
# data/ui_prefs.json(Core/runtime/ui_prefs). 실패는 경고만 남기고 삭제 작업을 막지 않는다.
# 백업 파일에는 대화 기록과 목소리 등록값이 그대로 들어간다(설명서 묶음에서 안내).
# EN: Automatic SQLite snapshots — once a day at panel start and once right before irreversible operations
#     (delete-all-logs / settings reset, reached from both the manager and the main-server WS path). Keeps the newest
#     N auto snapshots in data/backups; settings live in ui_prefs.json. Failures only warn.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
from datetime import datetime

import Core.runtime.server_config as server_config
from Core.runtime import ui_prefs

logger = logging.getLogger("system.db.backup")

BACKUP_SUBDIR = "backups"      # data/ 아래 자동 백업 폴더
AUTO_PREFIX = "lucia-auto-"    # 자동 백업 이름 머리 — 보관 회전은 이 이름만 센다(사용자 파일·수동 백업은 건드리지 않는다)
# lucia-auto-YYYYMMDD-HHMMSS[-이유].db — 이유가 없는 것이 하루 1회 백업이다.
_NAME_RE = re.compile(r"^lucia-auto-(\d{8})-(\d{6})(?:-([a-z0-9-]+))?\.db$")


def backups_dir() -> str:
    """자동 백업 폴더 — DB 파일과 같은 폴더의 backups/. 매번 계산해 테스트의 DB_PATH 교체를 따라간다."""
    return os.path.join(os.path.dirname(os.path.abspath(server_config.DB_PATH)), BACKUP_SUBDIR)


def list_auto_backups() -> list:
    """자동 백업 파일 이름 목록 — 오래된 것부터(이름의 시각 순)."""
    try:
        names = os.listdir(backups_dir())
    except OSError:
        return []
    return sorted(n for n in names if _NAME_RE.match(n))


def rotate(keep: int) -> list:
    """자동 백업을 최근 keep개만 남기고 지운다 — 지운 이름 목록. 지우기 실패는 경고만."""
    names = list_auto_backups()
    removed = []
    for name in names[:max(0, len(names) - keep)]:
        try:
            os.remove(os.path.join(backups_dir(), name))
            removed.append(name)
        except OSError as e:
            logger.warning(f"[백업] 오래된 자동 백업 정리 실패(무시): {name} — {e}")
    return removed


def snapshot(reason: str = "", now=None):
    """DB 스냅샷 1개를 만들고 보관 개수만큼 회전한다 — 만든 경로, DB가 없거나 실패하면 None(경고만).

    reason: 이름 끝에 붙는 이유(예: clear-logs) — 비면 하루 1회 백업 이름이 된다. now: 이름 시각(테스트 주입).
    """
    db_path = os.path.abspath(server_config.DB_PATH)
    if not os.path.isfile(db_path):
        return None
    folder = backups_dir()
    stamp = (now or datetime.now()).strftime("%Y%m%d-%H%M%S")
    path = os.path.join(folder, f"{AUTO_PREFIX}{stamp}{'-' + reason if reason else ''}.db")
    tmp = path + ".tmp"
    try:
        from Core.db.sql import DatabaseManager   # 지연 import — sql.py가 이 모듈을 import한다
        os.makedirs(folder, exist_ok=True)
        if not DatabaseManager().snapshot_to(tmp):
            raise OSError("snapshot_to failed")
        os.replace(tmp, path)
    except Exception as e:
        logger.warning(f"[백업] DB 자동 백업 실패(작업은 계속합니다): {type(e).__name__}: {e}")
        try:
            if os.path.exists(tmp):
                os.remove(tmp)
        except OSError:
            pass
        return None
    rotate(ui_prefs.auto_backup_settings()["keep"])
    logger.info(f"[백업] DB 자동 백업 — {os.path.basename(path)}")
    return path


def daily_snapshot(now=None):
    """관리 패널 기동 때 부른다 — 켜져 있고 오늘 만든 하루 백업이 없으면 1개 만든다(경로, 아니면 None)."""
    try:
        if not ui_prefs.auto_backup_settings()["enabled"]:
            return None
        today = (now or datetime.now()).strftime("%Y%m%d")
        for name in list_auto_backups():
            m = _NAME_RE.match(name)
            if m and m.group(1) == today and not m.group(3):
                return None
        return snapshot(now=now)
    except Exception as e:
        logger.warning(f"[백업] 하루 자동 백업 확인 실패(무시): {type(e).__name__}: {e}")
        return None


def before_destructive(reason: str):
    """되돌릴 수 없는 작업 직전 1회 스냅샷 — 꺼져 있으면 건너뛰고, 실패는 경고만(작업을 막지 않는다).

    reason: 이름 끝에 붙는 영문 소문자 이유(clear-logs·reset-settings·delete-session).
    """
    try:
        if not ui_prefs.auto_backup_settings()["enabled"]:
            return None
        return snapshot(reason=reason)
    except Exception as e:
        logger.warning(f"[백업] 삭제 전 자동 백업 실패(작업은 계속합니다): {type(e).__name__}: {e}")
        return None
