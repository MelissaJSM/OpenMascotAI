# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/db_backup.py
# 관리 앱 DB 백업(내보내기 스냅샷)·복원(가져오기 검증→원자 교체→WAL 정리→스키마 보강→설정 다시 읽기).
# 전부 워커 스레드(asyncio.to_thread)에서 불린다. DatabaseManager·ensure_schema는 함수 안에서
# 임포트한다 — DB 없는 환경에서도 관리 앱이 뜨게(db_service와 같은 규칙).
# 라우트(routes/db.py)는 db_service가 재export한 export_snapshot/import_db를 부른다.
# 복원 전 백업(lucia-pre-restore-*.db)이 복원의 "되돌릴 수 없는 작업 직전 백업"을 겸한다(보고서 D19 — 자동 백업을 따로 두지 않는다).
# 패널이 꺼지며 남긴 내보내기·가져오기 임시 파일은 기동 때 cleanup_stale_temp_files가 지운다(조사 A2 #16).
# EN: DB backup/restore for the management app — export_snapshot() writes a WAL-consistent copy to a
#     temp file for download; import_db() validates an upload, takes a pre-restore backup, swaps the
#     file atomically, repairs WAL leftovers/schema and reloads server_config from the restored DB.
#     cleanup_stale_temp_files() removes export/import temp copies left by a previous run at panel start.
#     Reached through db_service from routes/db.py.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import sqlite3
import time
import uuid
from datetime import datetime

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import UiText, ui_join, ui_str, ui_text, ui_value

logger = logging.getLogger("system.manager.db")


# SQLite 파일 매직 헤더 — https://www.sqlite.org/fileformat.html
_SQLITE_MAGIC = b"SQLite format 3\x00"
# 가져오기 시 존재를 요구하는 테이블 (Core/db/sql_schema.EXPECTED_SCHEMA의 핵심 3종
# — speakerProfile은 구 백업 호환을 위해 제외. 교체 후 ensure_schema가 생성한다)
_REQUIRED_TABLES = ("logs", "memoryState", "serverSettings")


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


def export_snapshot() -> dict:
    """현재 DB의 WAL 반영 스냅샷을 data/ 안 임시 파일로 만든다 (내보내기 1/2).

    라우트가 이 임시 파일을 FileResponse로 전송한 뒤 BackgroundTasks로 지운다.
    임시 파일을 data/ 폴더 안에 두는 이유: 같은 볼륨이라 후속 처리(정리)가
    단순하고, 시스템 임시 폴더의 권한·용량 문제를 피한다.

    Returns:
        dict: {ok, path(임시 파일 경로), filename(다운로드용 이름), error}
    """
    from Core.db.sql import DatabaseManager

    db_path = os.path.abspath(server_config.DB_PATH)
    if not os.path.exists(db_path):
        return {"ok": False, "path": None, "filename": None,
                "error": ui_str("DB 파일이 아직 없습니다 (서버 첫 실행 전)")}

    tmp_path = os.path.join(os.path.dirname(db_path),
                            f"lucia-export-{uuid.uuid4().hex}.tmp")
    try:
        if not DatabaseManager().snapshot_to(tmp_path):
            _remove_quiet(tmp_path)
            return {"ok": False, "path": None, "filename": None,
                    "error": ui_str("DB 스냅샷 생성에 실패했습니다")}
        # 파일명 타임스탬프는 로컬 시간 — DB 기록 시각과 같은 의미론
        filename = datetime.now().strftime("lucia-backup-%Y%m%d-%H%M%S.db")
        return {"ok": True, "path": tmp_path, "filename": filename, "error": None}
    except Exception as e:
        logger.exception("DB 내보내기 중 오류")
        _remove_quiet(tmp_path)
        return {"ok": False, "path": None, "filename": None, "error": str(e)}


def _import_fail(error: str, backup: str | None = None) -> dict:
    """import_db 실패 응답 한 벌 — 반환 키를 성공 경로와 동일하게 유지한다(error_i18n·warning_i18n 포함)."""
    return {"ok": False, **ui_value("error", error), "warning": None, "warning_i18n": None, "backup": backup}


def _validate_upload(upload_bytes: bytes, tmp_path: str) -> str | None:
    """업로드 내용을 임시 파일에 완전히 쓰고 SQLite/필수 테이블을 검증한다.

    Returns:
        str | None: 거부 사유 (통과 시 None)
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
        return ui_text("업로드 파일을 DB로 열 수 없습니다: {0} — 내보내기로 받은 .db 파일을 선택하세요", e)
    missing = [t for t in _REQUIRED_TABLES if t not in tables]
    if missing:
        return ui_text("필수 테이블 누락({0}) — Lucia 백업 파일이 맞는지 확인하세요", ", ".join(missing))
    return None


def _pre_restore_backup(db_path: str, data_dir: str) -> tuple[str | None, str | None]:
    """현 DB를 data/lucia-pre-restore-타임스탬프.db로 백업한다 (backup API).

    현 DB가 없으면 생략하고 진행 — 첫 실행 전 복원을 허용한다.

    Returns:
        (error, backup_name): 실패 시 (사유, None), 성공/생략 시 (None, 파일명|None)
    """
    from Core.db.sql import DatabaseManager

    if not os.path.exists(db_path):
        return None, None
    backup_name = datetime.now().strftime("lucia-pre-restore-%Y%m%d-%H%M%S.db")
    if not DatabaseManager().snapshot_to(os.path.join(data_dir, backup_name)):
        return ui_text("복원 전 자동 백업 실패로 중단했습니다 — data/ 폴더의 "
                       "쓰기 권한과 디스크 공간을 확인하세요"), None
    return None, backup_name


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
        return ui_text("WAL 잔재 정리 실패(무시 가능): {0}", ", ".join(failed))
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
        return ui_text("스키마 보강 실패(다음 연결에서 재시도됩니다): {0}", e)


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

    (1단계 '메인 서버 실행 중 거부'는 라우트가 supervisor 상태로 판단한다.)
    2. 검증: 매직 헤더 + 임시 파일로 쓰고 필수 테이블 확인 (_validate_upload)
    3. 자동 안전 백업: 현 DB → pre-restore 파일 (_pre_restore_backup)
    4. 원자 교체: os.replace (_replace_db)
    5. 교체 후 처리: -wal/-shm 잔재 정리 + 스키마 보강 + 설정 다시 읽기 + 캐시 무효화

    실패 보고 원칙: 교체(4단계) 전 실패는 원본 무손상 + {ok:false, error}.
    교체 후 실패는 이미 새 DB로 바뀐 상태이므로 {ok:true, warning}으로
    보고한다 (캐시 무효화만은 finally로 반드시 수행). 임시 파일은 어떤
    경로에서도 정리된다.

    Returns:
        dict: {ok, error, warning, backup(pre-restore 파일명 | None)}
    """
    from Core.db.sql import invalidate_schema_cache

    # ── 2단계: 검증 — 매직 헤더 (0바이트 업로드 포함 조기 거부) ──
    if not upload_bytes.startswith(_SQLITE_MAGIC):
        return _import_fail(ui_text("SQLite DB 파일이 아닙니다 — "
                                    "내보내기로 받은 .db 파일을 선택하세요"))

    db_path = os.path.abspath(server_config.DB_PATH)
    data_dir = os.path.dirname(db_path)
    os.makedirs(data_dir, exist_ok=True)
    # 임시 파일도 data/ 안 — os.replace가 같은 볼륨 안에서 원자적이도록
    tmp_path = os.path.join(data_dir, f"lucia-import-{uuid.uuid4().hex}.tmp")
    try:
        # ── 2단계: 검증 — 임시 파일로 쓰고 필수 테이블 확인 ─────
        error = _validate_upload(upload_bytes, tmp_path)
        if error:
            return _import_fail(error)

        # ── 3단계: 자동 안전 백업 (현 DB가 있을 때만) ────────────
        error, backup_name = _pre_restore_backup(db_path, data_dir)
        if error:
            return _import_fail(error)

        # ── 4단계: 원자 교체 — 여기까지 실패는 원본 무손상 ───────
        try:
            _replace_db(tmp_path, db_path)
        except PermissionError:
            return _import_fail(ui_text("DB 파일이 사용 중입니다 — 메인 서버와 다른 "
                                        "프로그램을 닫고 다시 시도하세요"), backup=backup_name)
    except Exception as e:
        logger.exception("DB 가져오기 중 오류 (교체 전 — 원본 무손상)")
        return _import_fail(str(e))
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
            "warning_i18n": dict(warning.i18n) if isinstance(warning, UiText) else None, "backup": backup_name}
