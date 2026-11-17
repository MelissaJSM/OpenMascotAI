# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/db_backup.py
# 관리 앱 DB 백업(내보내기 스냅샷)·복원(가져오기 검증→원자 교체→WAL 정리→스키마 보강→설정 다시 읽기).
# 전부 워커 스레드(asyncio.to_thread)에서 불린다. DatabaseManager·ensure_schema는 함수 안에서
# 임포트한다 — DB 없는 환경에서도 관리 앱이 뜨게(db_service와 같은 규칙).
# 라우트(routes/db.py)는 db_service가 재export한 export_snapshot/import_db를 부른다 — import_db는 supervisor.run_while_idle
# 안에서(자식 프로세스가 하나도 없을 때만, 수명 잠금을 쥔 채) 돈다.
# 복원 전 백업(lucia-pre-restore-*.db)이 복원의 "되돌릴 수 없는 작업 직전 백업"을 겸한다(보고서 D19 — 자동 백업을 따로 두지 않는다).
# 지금 DB가 손상돼 스냅샷(backup API)이 열지 못하면 복원 전 백업은 파일을 그대로 복사한다(-wal·-shm이 남아 있으면 함께) —
# 되돌리기가 가장 필요한 때다. 손상된 DB의 내보내기는 저장 공간 안내 대신 예전 백업으로 되돌리기를 안내한다 — 열리지 않는 DB
# (연결 실패)도, 열리는데 스냅샷 도중 망가진 페이지를 만난 DB(Core/db/sql.last_snapshot_error)도 같다.
# 패널이 꺼지며 남긴 내보내기·가져오기 임시 파일은 기동 때 cleanup_stale_temp_files가 지운다(조사 A2 #16).
# 복원 전 백업을 만든 뒤 교체에 실패하면 그 사본은 그 자리에서 지운다(지금 데이터가 그대로라 쓸 데가 없고 화면에도 안 보인다,
# 점검 2026-11-17 S-18) — 되돌리기에 성공한 복원 전 백업은 저절로 지우지 않는다(결과 줄과 설명서가 파일 이름을 알린다).
# EN: DB backup/restore for the management app — export_snapshot() writes a WAL-consistent copy to a
#     temp file for download; import_db() validates an upload, takes a pre-restore backup (a raw file copy when a
#     damaged DB can't be snapshotted), swaps the file atomically, repairs WAL leftovers/schema and reloads
#     server_config from the restored DB.
#     cleanup_stale_temp_files() removes export/import temp copies left by a previous run at panel start.
#     Reached through db_service from routes/db.py.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import shutil
import sqlite3
import time
import uuid
from datetime import datetime

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import UiText, exc_tech, ui_join, ui_str, ui_text, ui_value

logger = logging.getLogger("system.manager.db")


# SQLite 파일 매직 헤더 — https://www.sqlite.org/fileformat.html
_SQLITE_MAGIC = b"SQLite format 3\x00"
# 가져오기 시 존재를 요구하는 테이블 (Core/db/sql_schema.EXPECTED_SCHEMA의 핵심 3종
# — speakerProfile은 구 백업 호환을 위해 제외. 교체 후 ensure_schema가 생성한다)
_REQUIRED_TABLES = ("logs", "memoryState", "serverSettings")
# 기본 화면 문구(스펙 2026-10-13 control-panel-ui §4-7·§6-2) — 원문(예외·빠진 표)은 응답의 tech로 따로 싣는다.
_EXPORT_FAILED = ui_str("백업 파일을 만들지 못했습니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인하세요")
_EXPORT_DAMAGED = ui_str("데이터 파일이 손상돼 백업 파일을 만들지 못했습니다 — 예전 백업 파일이 있으면 데이터 탭에서 되돌리세요")
_NOT_A_BACKUP = ui_str("이 파일은 OpenMascotAI 백업 파일이 아닙니다 — 백업으로 받은 파일을 고르세요")


def _remove_quiet(path: str):
    """임시 파일을 조용히 지운다 — 없으면 무시, 실패는 경고만 (호출부는 계속 진행)."""
    try:
        if path and os.path.exists(path):
            os.remove(path)
    except OSError:
        logger.warning(f"임시 파일 정리 실패: {path}")


# 내보내기·가져오기 임시 파일 이름(export_snapshot·import_db가 data/에 만든다).
_TEMP_RE = re.compile(r"^lucia-(?:export|import)-.+\.tmp$")
# 이보다 새 임시 파일은 다른 요청이 지금 쓰는 중일 수 있어 남긴다(초).
STALE_TEMP_AGE_S = 120


def cleanup_stale_temp_files(max_age_s: float = STALE_TEMP_AGE_S) -> list:
    """관리 패널 기동 때 — 지난 실행이 남긴 내보내기·가져오기 임시 파일(data/lucia-export-*.tmp·lucia-import-*.tmp)을 지운다.

    DB 사본이라 대화가 그대로 들어 있다. 막 만든 파일(max_age_s 이내)은 남긴다. 지운 파일 이름 목록을 돌려준다.
    """
    folder = os.path.dirname(os.path.abspath(server_config.DB_PATH))
    try:
        names = os.listdir(folder)
    except OSError:
        return []
    now, removed = time.time(), []
    for name in names:
        path = os.path.join(folder, name)
        try:
            if _TEMP_RE.match(name) and os.path.isfile(path) and now - os.path.getmtime(path) >= max_age_s:
                os.remove(path)
                removed.append(name)
        except OSError:
            logger.warning(f"지난 실행의 임시 파일 정리 실패(무시): {name}")
    if removed:
        logger.info(f"지난 실행이 남긴 DB 임시 파일 {len(removed)}개를 정리했습니다")
    return removed


def _damaged_db_reason() -> str | None:
    """마지막 DB 연결 실패나 스냅샷 도중 실패가 파일 손상이면 그 원문(Core/db/sql.py가 남긴 "DatabaseError: …"), 아니면 None.

    손상('file is not a database'·'database disk image is malformed')은 sqlite3.DatabaseError 그 자체로 난다 — 하위의
    OperationalError(잠김·열기 실패·디스크 가득)와 OSError(권한·디스크)는 손상이 아니라 저장 공간·권한 안내가 맞다.
    파일 머리는 멀쩡해 연결은 되는데 backup API가 깊은 쪽의 망가진 페이지를 만나면 연결 사유는 비고 스냅샷 사유
    (last_snapshot_error)에 남는다."""
    from Core.db.sql import last_connect_error, last_snapshot_error

    for reason in (last_connect_error(), last_snapshot_error()):
        if reason and reason.startswith("DatabaseError:"):
            return reason
    return None


def export_snapshot() -> dict:
    """현재 DB의 WAL 반영 스냅샷을 data/ 안 임시 파일로 만든다 (내보내기 1/2).

    라우트가 이 임시 파일을 FileResponse로 전송한 뒤 BackgroundTasks로 지운다.
    임시 파일을 data/ 폴더 안에 두는 이유: 같은 볼륨이라 후속 처리(정리)가
    단순하고, 시스템 임시 폴더의 권한·용량 문제를 피한다.

    Returns:
        dict: {ok, path(임시 파일 경로), filename(다운로드용 이름), error(쉬운 말), tech(원문 — 웹 '▸ 자세히')}.
        예외 원문은 exc_tech(우리 문장이면 템플릿을 든 UiText) — 라우트가 ui_value로 tech·tech_i18n을 싣는다.
    """
    from Core.db.sql import DatabaseManager, last_connect_error, last_snapshot_error

    db_path = os.path.abspath(server_config.DB_PATH)
    if not os.path.exists(db_path):
        return {"ok": False, "path": None, "filename": None,
                "error": ui_str("아직 백업할 데이터가 없습니다 — 서버를 한 번 켠 뒤 다시 시도하세요"), "tech": ""}

    tmp_path = os.path.join(os.path.dirname(db_path),
                            f"lucia-export-{uuid.uuid4().hex}.tmp")
    try:
        if not DatabaseManager().snapshot_to(tmp_path):
            _remove_quiet(tmp_path)
            damaged = _damaged_db_reason()
            if damaged:         # 손상된 DB(열리지 않거나 스냅샷 도중 망가진 페이지) — 저장 공간·권한 안내는 틀린 말이라 되돌리기를 안내한다
                return {"ok": False, "path": None, "filename": None, "error": _EXPORT_DAMAGED, "tech": damaged}
            return {"ok": False, "path": None, "filename": None, "error": _EXPORT_FAILED,
                    "tech": last_connect_error() or last_snapshot_error() or "snapshot_to failed"}
        # 파일명 타임스탬프는 로컬 시간 — DB 기록 시각과 같은 의미론
        filename = datetime.now().strftime("lucia-backup-%Y%m%d-%H%M%S.db")
        return {"ok": True, "path": tmp_path, "filename": filename, "error": None, "tech": ""}
    except Exception as e:
        logger.exception("DB 내보내기 중 오류")
        _remove_quiet(tmp_path)
        # 손상은 sqlite3.DatabaseError 그 자체(_damaged_db_reason와 같은 기준) — 그 밖은 저장 공간·권한 안내
        error = _EXPORT_DAMAGED if type(e) is sqlite3.DatabaseError else _EXPORT_FAILED
        return {"ok": False, "path": None, "filename": None, "error": error, "tech": exc_tech(e)}


def _import_fail(error: str, backup: str | None = None, tech: str = "") -> dict:
    """import_db 실패 응답 한 벌 — 반환 키를 성공 경로와 동일하게 유지한다(error_i18n·warning_i18n·tech·tech_i18n 포함).
    error는 쉬운 말, tech는 원문(예외는 exc_tech·빠진 표 이름 — 웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6-2)."""
    return {"ok": False, **ui_value("error", error), "warning": None, "warning_i18n": None, "backup": backup,
            **ui_value("tech", tech)}


def _validate_upload(upload_bytes: bytes, tmp_path: str) -> tuple[str, str] | None:
    """업로드 내용을 임시 파일에 완전히 쓰고 SQLite/필수 테이블을 검증한다.

    Returns:
        tuple | None: (쉬운 거부 사유, 원문) — 통과 시 None
    """
    with open(tmp_path, "wb") as f:
        f.write(upload_bytes)
    try:
        conn = sqlite3.connect(tmp_path)
        try:
            tables = {r[0] for r in conn.execute(
                "SELECT name FROM sqlite_master WHERE type = 'table'")}
        finally:
            conn.close()
    except sqlite3.Error as e:
        return _NOT_A_BACKUP, exc_tech(e)
    missing = [t for t in _REQUIRED_TABLES if t not in tables]
    if missing:
        return (ui_str("이 파일에는 필요한 데이터가 없습니다 — OpenMascotAI 백업 파일이 맞는지 확인하세요"),
                "missing tables: " + ", ".join(missing))
    return None


def _raw_copy(db_path: str, dest: str):
    """DB 파일과 (있으면) -wal·-shm을 그대로 복사한다 — 손상돼 스냅샷(backup API)이 열지 못하는 DB용. 사본 이름은 dest와
    dest-wal·dest-shm(SQLite가 짝으로 찾는 이름). 실패하면 만든 사본을 지우고 예외를 그대로 올린다.
    손상 DB를 열다 실패한 연결을 닫을 때 SQLite가 -wal을 지우므로(스냅샷 시도·상태 확인) 손상 DB에서는 대개 이미 없다."""
    try:
        shutil.copy2(db_path, dest)
        for suffix in ("-wal", "-shm"):
            if os.path.exists(db_path + suffix):
                shutil.copy2(db_path + suffix, dest + suffix)
    except OSError:
        for path in (dest, dest + "-wal", dest + "-shm"):
            _remove_quiet(path)
        raise


def _pre_restore_backup(db_path: str, data_dir: str) -> tuple[str | None, str | None, str]:
    """현 DB를 data/lucia-pre-restore-타임스탬프.db로 백업한다 (backup API).

    현 DB가 없으면 생략하고 진행 — 첫 실행 전 복원을 허용한다. 스냅샷이 실패하면(손상돼 열리지 않는 DB — 되돌리기가 가장
    필요한 때) 같은 이름으로 파일을 그대로 복사해 두고 진행한다(_raw_copy). 그 복사마저 실패할 때만 멈춘다.

    Returns:
        (error, backup_name, tech): 실패 시 (사유, None, 원문 — 복사 실패 예외), 성공/생략 시 (None, 파일명|None, 원문 —
        파일을 그대로 복사했으면 그 까닭, 아니면 "")
    """
    from Core.db.sql import DatabaseManager, last_connect_error, last_snapshot_error

    if not os.path.exists(db_path):
        return None, None, ""
    backup_name = datetime.now().strftime("lucia-pre-restore-%Y%m%d-%H%M%S.db")
    dest = os.path.join(data_dir, backup_name)
    if DatabaseManager().snapshot_to(dest):
        return None, backup_name, ""
    reason = last_connect_error() or last_snapshot_error()   # 연결부터 실패(손상 등)든 스냅샷 도중 실패든 그 원문
    try:
        _raw_copy(db_path, dest)
    except OSError as e:
        logger.warning(f"복원 전 백업 실패 — 스냅샷({reason or '?'})도 파일 그대로 복사({e})도 하지 못했습니다")
        return (ui_text("지금 데이터를 먼저 따로 저장하지 못해 되돌리기를 멈췄습니다 — 저장 공간과 서버 폴더의 쓰기 "
                        "권한을 확인하세요"), None, exc_tech(e))
    logger.warning(f"복원 전 스냅샷 실패({reason or '?'}) — 파일을 그대로 복사해 두었습니다: {backup_name}")
    return None, backup_name, "pre-restore snapshot failed; raw copy kept" + (f" ({reason})" if reason else "")


def _drop_unused_pre_restore(data_dir: str, backup_name: str | None):
    """되돌리기 전 사본을 만들었는데 교체를 하지 못했다 — 지금 데이터가 그대로라 그 사본은 쓸 데가 없고, 실패 응답은 사본 이름을
    화면에 보이지 않으니 대화가 든 사본이 모르게 남는다(점검 2026-11-17 S-18). 방금 만든 그 파일(과 파일 그대로 복사한 -wal·-shm)만
    지운다 — 되돌리기에 성공한 사본은 예전처럼 저절로 지우지 않는다."""
    if not backup_name:
        return
    dest = os.path.join(data_dir, backup_name)
    for path in (dest, dest + "-wal", dest + "-shm"):
        _remove_quiet(path)


def _replace_db(tmp_path: str, db_path: str):
    """임시 파일을 os.replace로 원자 교체한다. 실패는 예외로 전파
    (PermissionError = 다른 프로세스가 DB를 열고 있음 — 호출부가 안내로 변환)."""
    os.replace(tmp_path, db_path)


def _cleanup_wal_leftovers(db_path: str) -> str | None:
    """교체 전 세대의 -wal/-shm 잔재를 지운다 (교체 후 단계).

    실패는 경고 문자열로 보고 — 새 DB와 salt가 달라 SQLite가 무시하는
    파일이라 치명적이지 않다.
    """
    failed = []
    for leftover in (db_path + "-wal", db_path + "-shm"):
        try:
            if os.path.exists(leftover):
                os.remove(leftover)
        except OSError:
            logger.warning(f"WAL 잔재 정리 실패(무시 가능): {leftover}")
            failed.append(os.path.basename(leftover))
    if failed:
        return ui_text("되돌리기는 끝났지만 남은 임시 파일 일부를 지우지 못했습니다(그대로 둬도 됩니다)")
    return None


def _reensure_schema(db_path: str) -> str | None:
    """교체본에 스키마 보강(ensure_schema)을 직접 실행한다 (교체 후 단계).

    실패는 경고 문자열로 보고 — 캐시 무효화는 호출부가 보장하므로 다음
    connect()의 ensure_schema가 재시도한다.
    """
    from Core.db.sql_schema import ensure_schema

    try:
        conn = sqlite3.connect(db_path)
        try:
            report = ensure_schema(conn)
        finally:
            conn.close()
        if report["migrated"]:      # 옛 백업을 복원했을 때 값·구조 이관이 실제로 일어난 경우만 남긴다
            logger.info(f"교체본 DB 이관: {', '.join(report['migrated'])}")   # loc-ignore
        return None
    except (sqlite3.Error, OSError) as e:
        logger.warning(f"교체본 스키마 보강 실패(다음 연결에서 재시도): {e}")
        return ui_text("되돌리기는 끝났지만 데이터 정리가 덜 됐습니다 — 서버를 켤 때 다시 정리합니다")


def _reload_settings(_db_path: str) -> str | None:
    """교체본의 serverSettings를 관리 서버 전역에 다시 읽는다 (교체 후 단계, 보고서 D6).

    안 하면 관리 서버 메모리는 복원 전 설정으로 남아, 다음 [시작]의 llama-server 인자는 옛 설정으로 만들어지고
    메인 프로세스는 복원된 DB를 읽어 서로 어긋난다. reload()는 예외를 올리지 않는다 — 못 읽으면 경고로 보고.
    """
    if server_config.reload():
        return None
    logger.warning("DB 복원 뒤 설정 다시 읽기 실패 — 관리 서버 전역은 이전 값 유지")
    return ui_text("설정을 다시 읽지 못했습니다 — 관리 패널을 다시 시작하면 반영됩니다")


def import_db(upload_bytes: bytes) -> dict:
    """업로드된 DB 파일로 현재 DB를 교체한다 — 스펙 5단계 중 2~5.

    (1단계 '서버 실행 중 거부'는 라우트가 supervisor.run_while_idle로 한다 — 자식 프로세스가 하나라도 떠 있으면 거부, 아니면
    수명 잠금을 쥔 채 이 함수를 돌린다.)
    2. 검증: 매직 헤더 + 임시 파일로 쓰고 필수 테이블 확인 (_validate_upload)
    3. 자동 안전 백업: 현 DB → pre-restore 파일 (_pre_restore_backup — 스냅샷이 안 되는 손상 DB는 파일 그대로 복사)
    4. 원자 교체: os.replace (_replace_db)
    5. 교체 후 처리: -wal/-shm 잔재 정리 + 스키마 보강 + 설정 다시 읽기 + 캐시 무효화

    실패 보고 원칙: 교체(4단계) 전 실패는 원본 무손상 + {ok:false, error}.
    교체 후 실패는 이미 새 DB로 바뀐 상태이므로 {ok:true, warning}으로
    보고한다 (캐시 무효화만은 finally로 반드시 수행). 임시 파일은 어떤
    경로에서도 정리된다.

    Returns:
        dict: {ok, error, warning, backup(pre-restore 파일명 | None), tech(실패 원문 — 웹 '▸ 자세히'. 성공이면 "" 또는
        복원 전 백업을 파일 그대로 복사한 까닭)} + error_i18n·warning_i18n·tech_i18n
    """
    from Core.db.sql import invalidate_schema_cache

    # ── 2단계: 검증 — 매직 헤더 (0바이트 업로드 포함 조기 거부) ──
    if not upload_bytes.startswith(_SQLITE_MAGIC):
        return _import_fail(_NOT_A_BACKUP, tech="not a SQLite database file")

    db_path = os.path.abspath(server_config.DB_PATH)
    data_dir = os.path.dirname(db_path)
    os.makedirs(data_dir, exist_ok=True)
    # 임시 파일도 data/ 안 — os.replace가 같은 볼륨 안에서 원자적이도록
    tmp_path = os.path.join(data_dir, f"lucia-import-{uuid.uuid4().hex}.tmp")
    backup_name = None          # 되돌리기 전 사본 — 교체에 실패하면 지운다(_drop_unused_pre_restore)
    try:
        # ── 2단계: 검증 — 임시 파일로 쓰고 필수 테이블 확인 ─────
        rejected = _validate_upload(upload_bytes, tmp_path)
        if rejected:
            return _import_fail(rejected[0], tech=rejected[1])

        # ── 3단계: 자동 안전 백업 (현 DB가 있을 때만 — 손상 DB는 파일 그대로 복사) ─
        error, backup_name, backup_tech = _pre_restore_backup(db_path, data_dir)
        if error:
            return _import_fail(error, tech=backup_tech)

        # ── 4단계: 원자 교체 — 여기까지 실패는 원본 무손상 ───────
        try:
            _replace_db(tmp_path, db_path)
        except PermissionError as e:
            _drop_unused_pre_restore(data_dir, backup_name)     # 교체하지 못했다 — 지금 데이터가 그대로라 사본은 남기지 않는다
            return _import_fail(ui_text("데이터 파일을 다른 프로그램이 쓰고 있습니다 — 서버와 데이터 파일을 연 프로그램을 "
                                        "닫고 다시 시도하세요"), tech=exc_tech(e))
    except Exception as e:
        logger.exception("DB 가져오기 중 오류 (교체 전 — 원본 무손상)")
        _drop_unused_pre_restore(data_dir, backup_name)         # 사본을 만든 뒤의 실패였으면(교체 단계) 그 사본도 지운다
        # 교체 전 실패는 대개 data/에 임시 파일을 쓰지 못한 것(저장 공간·쓰기 권한 — snapshot_to는 예외 대신 False)
        return _import_fail(ui_str("되돌리지 못했지만 지금 데이터는 그대로입니다 — 저장 공간과 서버 폴더의 쓰기 권한을 "
                                   "확인한 뒤 다시 시도하세요"), tech=exc_tech(e))
    finally:
        # 교체 성공 시엔 os.replace가 임시 파일을 소모 — 남은 경우만 지워진다
        _remove_quiet(tmp_path)

    # ── 5단계: 교체 완료 — 이후 실패는 ok 유지 + 경고로 보고 ─────
    warnings = []
    try:
        # 설정 다시 읽기는 스키마 보강 뒤 — 구버전 백업도 기본 행(id=1)·새 컬럼이 채워진 상태로 읽는다
        for post_step in (_cleanup_wal_leftovers, _reensure_schema, _reload_settings):
            warning = post_step(db_path)
            if warning:
                warnings.append(warning)
    finally:
        invalidate_schema_cache(db_path)  # 캐시 무효화만은 반드시 보장

    warning = ui_join("; ", warnings) if warnings else None
    logger.info("DB 가져오기 완료"
                + (f" (교체 전 백업: {backup_name})" if backup_name else "")
                + (f" — 경고: {warning}" if warning else ""))
    return {"ok": True, "error": None, "error_i18n": None,
            "warning": str.__str__(warning) if isinstance(warning, UiText) else None,
            "warning_i18n": dict(warning.i18n) if isinstance(warning, UiText) else None, "backup": backup_name,
            **ui_value("tech", backup_tech)}
