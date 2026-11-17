# ──────────────────────────────────────────────────────────────────────────────
# Core/db/auto_backup.py
# DB 자동 백업(보고서 D19/F4) — data/backups/lucia-auto-YYYYMMDD-HHMMSS[-이유].db 스냅샷과 보관 회전. 하루 1회 백업은 최근 N개
# (기본 7), 지우기 전 백업(이유가 붙은 이름)은 따로 세어 최근 30일 안의 것을 30개까지 남긴다(점검 2026-11-17 S-2).
#   · 관리 패널 기동 때 하루 1회(daily_snapshot — Core/manager/app.py lifespan이 스레드로 부른다).
#   · 되돌릴 수 없는 작업 직전 1회(before_destructive) — 대화 로그 전체 삭제·서버 설정 초기화·대화 하나 삭제. 공용 지점은
#     DatabaseManager.delete_all_logs·reset_settings·delete_session 맨 앞이라 관리 패널 경로(db_service·session_service)와 메인 서버
#     WS 경로(handlers/logs.handle_log_delete_all·handlers/sessions)가 같이 지난다. DB 복원은 기존 복원 전 백업(db_backup)이 같은 역할이다.
# 스냅샷은 sqlite backup API(DatabaseManager.snapshot_to)를 쓰고 임시 이름에 쓴 뒤 바꾼다. 켜기·보관 개수는
# data/ui_prefs.json(Core/runtime/ui_prefs). 하루 1회 백업의 실패는 경고만 남긴다. 되돌릴 수 없는 작업 직전 백업은 자동 백업이 켜져
# 있는데 만들지 못하면 BackupFailed로 그 작업을 막는다 — 관리 패널 확인 창이 "자동 백업이 켜져 있어 그 전 데이터가 백업으로 남습니다"라고
# 약속하므로 백업 없이 지우지 않는다(서비스가 쉬운 거절 문구로 바꾼다, 원문은 로그와 tech). 꺼져 있으면 백업 없이 그대로 한다.
# 백업 파일에는 대화 기록과 목소리 등록값이 그대로 들어간다(설명서 묶음에서 안내).
# EN: Automatic SQLite snapshots — once a day at panel start and once right before irreversible operations
#     (delete-all-logs / settings reset / deleting one conversation, reached from both the manager and the main-server WS
#     path). Keeps the newest N auto snapshots in data/backups; settings live in ui_prefs.json. A failed daily snapshot only
#     warns; a failed pre-delete snapshot while automatic backup is on raises BackupFailed so the operation does not run.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import time
from datetime import datetime, timedelta

import Core.runtime.server_config as server_config
from Core.runtime import ui_prefs

logger = logging.getLogger("system.db.backup")

BACKUP_SUBDIR = "backups"      # data/ 아래 자동 백업 폴더
AUTO_PREFIX = "lucia-auto-"    # 자동 백업 이름 머리 — 보관 회전은 이 이름만 센다(사용자 파일·수동 백업은 건드리지 않는다)
# 지우기 전 백업(이름에 이유가 붙은 것)의 보관 — 하루 1회 백업의 보관 개수(설정)와 따로 센다(점검 2026-11-17 S-2). 날짜로만 두면
# 연달아 지울 때 저장 공간이 끝없이 늘 수 있어 개수 상한도 둔다(상한을 넘으면 오래된 것부터).
DESTRUCTIVE_KEEP_DAYS = 30
DESTRUCTIVE_KEEP_MAX = 30
# 이보다 새 임시 파일(.db.tmp)은 다른 프로세스가 지금 쓰는 중일 수 있어 남긴다(초).
STALE_TMP_AGE_S = 600
# lucia-auto-YYYYMMDD-HHMMSS[-이유].db — 이유가 없는 것이 하루 1회 백업이다.
_NAME_RE = re.compile(r"^lucia-auto-(\d{8})-(\d{6})(?:-([a-z0-9-]+))?\.db$")


class BackupFailed(Exception):
    """자동 백업이 켜져 있는데 되돌릴 수 없는 작업 직전 스냅샷을 만들지 못했다 — 그 작업은 하지 않았다(아무것도 바꾸지 않았다).
    cause는 원래 예외(웹 '▸ 자세히'의 tech 원문 — 서비스가 tech_value(e.cause)로 싣는다), str(e)는 "예외 이름: 메시지"."""

    def __init__(self, cause: BaseException):
        """cause — 스냅샷을 만들다 난 예외(저장 공간·권한·손상된 데이터 파일 등)."""
        super().__init__(f"{type(cause).__name__}: {cause}")
        self.cause = cause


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


def rotate(keep: int, now=None) -> list:
    """오래된 자동 백업을 지운다 — 지운 이름 목록(오래된 것부터). 지우기 실패는 경고만.

    하루 1회 백업(이유 없는 이름)은 최근 keep개만 남긴다. 지우기 전 백업(이유가 붙은 이름)은 따로 센다 — 최근
    DESTRUCTIVE_KEEP_DAYS일 안의 것을 DESTRUCTIVE_KEEP_MAX개까지 남긴다. 예전에는 둘을 한 줄로 세어 대화 8개를 연달아 지우면 첫
    대화의 지우기 전 백업이 밀려났다(확인 창은 "백업으로 남습니다"라고 약속한다 — 점검 2026-11-17 S-2). now: 기준 시각(테스트 주입).
    """
    daily, destructive = [], []
    for name in list_auto_backups():
        (destructive if _NAME_RE.match(name).group(3) else daily).append(name)
    doomed = set(daily[:max(0, len(daily) - keep)])
    cutoff = ((now or datetime.now()) - timedelta(days=DESTRUCTIVE_KEEP_DAYS)).strftime("%Y%m%d-%H%M%S")
    doomed.update(destructive[:max(0, len(destructive) - DESTRUCTIVE_KEEP_MAX)])
    doomed.update(n for n in destructive if "-".join(_NAME_RE.match(n).group(1, 2)) < cutoff)
    removed = []
    for name in sorted(doomed):
        try:
            os.remove(os.path.join(backups_dir(), name))
            removed.append(name)
        except OSError as e:
            logger.warning(f"[백업] 오래된 자동 백업 정리 실패(무시): {name} — {e}")
    return removed


def cleanup_stale_tmp(max_age_s: float = STALE_TMP_AGE_S) -> list:
    """스냅샷을 쓰다가 프로세스가 꺼져 남은 임시 파일(backups/lucia-auto-*.db.tmp)을 지운다 — 지운 이름 목록(점검 2026-11-17 S-18).

    쓰다 만 DB 사본이라 대화가 들어 있을 수 있고 보관 회전(rotate)은 이 이름을 세지 않아 그대로 남았다. 막 만든 파일(max_age_s 이내)은
    다른 프로세스(관리 패널·메인 서버)가 지금 쓰는 중일 수 있어 남긴다. 지우기 실패는 경고만.
    """
    folder = backups_dir()
    try:
        names = os.listdir(folder)
    except OSError:
        return []
    now, removed = time.time(), []
    for name in sorted(names):
        if not (name.endswith(".tmp") and _NAME_RE.match(name[:-len(".tmp")])):
            continue
        path = os.path.join(folder, name)
        try:
            if os.path.isfile(path) and now - os.path.getmtime(path) >= max_age_s:
                os.remove(path)
                removed.append(name)
        except OSError as e:
            logger.warning(f"[백업] 남은 임시 파일 정리 실패(무시): {name} — {e}")
    if removed:
        logger.info(f"[백업] 쓰다 만 자동 백업 임시 파일 {len(removed)}개를 정리했습니다")
    return removed


def _take(reason: str = "", now=None):
    """DB 스냅샷 1개를 만들고 보관 개수만큼 회전한다 — 만든 경로, DB 파일이 아직 없으면 None(백업할 것이 없다). 만들지 못하면 그 예외를
    그대로 올린다(임시 파일은 지운다) — 경고만 남길지(snapshot) 작업을 막을지(before_destructive)는 부르는 쪽이 정한다.

    reason: 이름 끝에 붙는 이유(예: clear-logs) — 비면 하루 1회 백업 이름이 된다. now: 이름 시각(테스트 주입).
    """
    db_path = os.path.abspath(server_config.DB_PATH)
    if not os.path.isfile(db_path):
        return None
    folder = backups_dir()
    stamp = (now or datetime.now()).strftime("%Y%m%d-%H%M%S")
    path = os.path.join(folder, f"{AUTO_PREFIX}{stamp}{'-' + reason if reason else ''}.db")
    if reason:
        # 같은 초에 같은 이유로 한 번 더(대화를 연달아 지울 때) — 앞 백업을 덮어쓰면 먼저 지운 대화가 백업에서도 사라진다.
        # 이름 끝에 -2, -3…을 붙여 따로 남긴다(이유 칸의 글자 규칙 안이라 보관 회전이 그대로 센다, 점검 2026-11-17 S-2).
        n = 2
        while os.path.exists(path):
            path = os.path.join(folder, f"{AUTO_PREFIX}{stamp}-{reason}-{n}.db")
            n += 1
    tmp = path + ".tmp"
    try:
        # 지연 import — sql.py가 이 모듈을 import한다. snapshot_to는 실패를 False로만 알려 그 사유(스냅샷 도중·연결)를 예외에 싣는다
        from Core.db.sql import DatabaseManager, last_connect_error, last_snapshot_error
        os.makedirs(folder, exist_ok=True)
        if not DatabaseManager().snapshot_to(tmp):
            raise OSError(last_snapshot_error() or last_connect_error() or "snapshot_to failed")
        os.replace(tmp, path)
    except BaseException:
        try:
            if os.path.exists(tmp):
                os.remove(tmp)
        except OSError:
            pass
        raise
    rotate(ui_prefs.auto_backup_settings()["keep"], now=now)
    logger.info(f"[백업] DB 자동 백업 — {os.path.basename(path)}")
    return path


def snapshot(reason: str = "", now=None):
    """DB 스냅샷 1개를 만들고 보관 개수만큼 회전한다 — 만든 경로, DB가 없거나 실패하면 None(경고만 — 하루 1회 백업).

    reason: 이름 끝에 붙는 이유(예: clear-logs) — 비면 하루 1회 백업 이름이 된다. now: 이름 시각(테스트 주입).
    """
    try:
        return _take(reason, now)
    except Exception as e:
        logger.warning(f"[백업] DB 자동 백업 실패(작업은 계속합니다): {type(e).__name__}: {e}")
        return None


def daily_snapshot(now=None):
    """관리 패널 기동 때 부른다 — 켜져 있고 오늘 만든 하루 백업이 없으면 1개 만든다(경로, 아니면 None).
    자동 백업을 꺼 두었어도 지난 실행이 쓰다 만 임시 파일은 여기서 치운다(cleanup_stale_tmp)."""
    try:
        cleanup_stale_tmp()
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
    """되돌릴 수 없는 작업 직전 1회 스냅샷 — 만든 파일 경로. 자동 백업이 꺼져 있거나 백업할 DB 파일이 아직 없으면 None(작업은 그대로 한다).
    켜져 있는데 만들지 못하면 BackupFailed — 부르는 쪽(DatabaseManager)은 아무것도 바꾸지 않고 그대로 올리고, 서비스(db_service·
    session_service)가 쉬운 거절 문구로 바꾼다. 관리 패널 확인 창의 "자동 백업이 켜져 있어 그 전 데이터가 백업으로 남습니다"가 거짓이 되지
    않게 백업 없이 지우지 않는다. 원문 사유는 여기서 경고 로그로 남긴다.

    reason: 이름 끝에 붙는 영문 소문자 이유(clear-logs·reset-settings·delete-session).
    """
    if not ui_prefs.auto_backup_settings()["enabled"]:
        return None
    try:
        return _take(reason=reason)
    except Exception as e:
        logger.warning(f"[백업] 지우기 전 자동 백업 실패 — 작업을 하지 않습니다({reason}): {type(e).__name__}: {e}")
        raise BackupFailed(e) from e
