# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/db_service.py
# 관리 앱의 DB(SQLite) 관련 동기 작업 모음 — 설정 저장, 상태 확인,
# 대화 로그 초기화, 백업 내보내기(export_snapshot)/복원 가져오기(import_db).
# (설정 조회 fetch는 설정 단일화(2026-08-07 S3)로 소멸 — 조회는 server_config
#  전역(GET /api/config) 하나다.)
# 전부 워커 스레드(asyncio.to_thread)에서 불린다.
# app.py의 라우트는 이 함수들을 배선만 한다 (create_app 클로저를 얇게 유지).
# DatabaseManager는 함수 안에서 임포트한다 — DB 없는 환경에서도 앱이 뜨게.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import sqlite3
import uuid
from datetime import datetime

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.manager.db")


def save_command() -> bool:
    """현 server_config 전역을 serverSettings(id=1)에 upsert — 설정 저장의 단일 경로.
    실패는 예외 대신 False로 알린다 (라우트가 db_saved 응답 키로 프런트에 전달)."""
    from Core.db.sql import DatabaseManager
    try:
        db = DatabaseManager()
        try:
            if db.save_command():
                logger.info("DB 설정 저장 완료")
                return True
            logger.warning("DB 설정 저장 실패 또는 변경사항 없음")
            return False
        finally:
            db.close()
    except Exception:
        logger.exception("DB 저장 중 오류")
        return False


def status() -> dict:
    """SQL 탭의 DB 상태 — DB 파일 열기(=스키마 자동 보장) 성공 여부 + 경로.

    SQLite는 접속 파라미터가 없으므로 인자를 받지 않는다."""
    from Core.db.sql import DatabaseManager
    db = DatabaseManager()
    try:
        ok = db.connect()
        return {"ok": bool(ok), "error": None if ok else "DB 파일을 열 수 없습니다",
                "path": server_config.DB_PATH}
    except Exception as e:
        return {"ok": False, "error": str(e), "path": server_config.DB_PATH}
    finally:
        if db is not None:
            db.close()


# SQLite 파일 매직 헤더 — https://www.sqlite.org/fileformat.html
_SQLITE_MAGIC = b"SQLite format 3\x00"
# 가져오기 시 존재를 요구하는 테이블 (Core/db/sql_schema.EXPECTED_SCHEMA의 3종)
_REQUIRED_TABLES = ("logs", "memoryState", "serverSettings")


def _remove_quiet(path: str):
    """임시 파일을 조용히 지운다 — 없으면 무시, 실패는 경고만 (호출부는 계속 진행)."""
    try:
        if path and os.path.exists(path):
            os.remove(path)
    except OSError:
        logger.warning(f"임시 파일 정리 실패: {path}")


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
                "error": "DB 파일이 아직 없습니다 (서버 첫 실행 전)"}

    tmp_path = os.path.join(os.path.dirname(db_path),
                            f"lucia-export-{uuid.uuid4().hex}.tmp")
    try:
        if not DatabaseManager().snapshot_to(tmp_path):
            _remove_quiet(tmp_path)
            return {"ok": False, "path": None, "filename": None,
                    "error": "DB 스냅샷 생성에 실패했습니다"}
        # 파일명 타임스탬프는 로컬 시간 — DB 기록 시각과 같은 의미론
        filename = datetime.now().strftime("lucia-backup-%Y%m%d-%H%M%S.db")
        return {"ok": True, "path": tmp_path, "filename": filename, "error": None}
    except Exception as e:
        logger.exception("DB 내보내기 중 오류")
        _remove_quiet(tmp_path)
        return {"ok": False, "path": None, "filename": None, "error": str(e)}


def _import_fail(error: str, backup: str | None = None) -> dict:
    """import_db 실패 응답 한 벌 — 반환 키를 성공 경로와 동일하게 유지한다."""
    return {"ok": False, "error": error, "warning": None, "backup": backup}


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
        return (f"업로드 파일을 DB로 열 수 없습니다: {e} — "
                "내보내기로 받은 .db 파일을 선택하세요")
    missing = [t for t in _REQUIRED_TABLES if t not in tables]
    if missing:
        return ("필수 테이블 누락(" + ", ".join(missing) + ") — "
                "Lucia 백업 파일이 맞는지 확인하세요")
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
        return ("복원 전 자동 백업 실패로 중단했습니다 — data/ 폴더의 "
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
        return "WAL 잔재 정리 실패(무시 가능): " + ", ".join(failed)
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
            ensure_schema(conn)
        finally:
            conn.close()
        return None
    except (sqlite3.Error, OSError) as e:
        logger.warning(f"교체본 스키마 보강 실패(다음 연결에서 재시도): {e}")
        return f"스키마 보강 실패(다음 연결에서 재시도됩니다): {e}"


def import_db(upload_bytes: bytes) -> dict:
    """업로드된 DB 파일로 현재 DB를 교체한다 — 스펙 5단계 중 2~5.

    (1단계 '메인 서버 실행 중 거부'는 라우트가 supervisor 상태로 판단한다.)
    2. 검증: 매직 헤더 + 임시 파일로 쓰고 필수 테이블 확인 (_validate_upload)
    3. 자동 안전 백업: 현 DB → pre-restore 파일 (_pre_restore_backup)
    4. 원자 교체: os.replace (_replace_db)
    5. 교체 후 처리: -wal/-shm 잔재 정리 + 스키마 보강 + 캐시 무효화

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
        return _import_fail("SQLite DB 파일이 아닙니다 — "
                            "내보내기로 받은 .db 파일을 선택하세요")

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
            return _import_fail("DB 파일이 사용 중입니다 — 메인 서버와 다른 "
                                "프로그램을 닫고 다시 시도하세요", backup=backup_name)
    except Exception as e:
        logger.exception("DB 가져오기 중 오류 (교체 전 — 원본 무손상)")
        return _import_fail(str(e))
    finally:
        # 교체 성공 시엔 os.replace가 임시 파일을 소모 — 남은 경우만 지워진다
        _remove_quiet(tmp_path)

    # ── 5단계: 교체 완료 — 이후 실패는 ok 유지 + 경고로 보고 ─────
    warnings = []
    try:
        for post_step in (_cleanup_wal_leftovers, _reensure_schema):
            warning = post_step(db_path)
            if warning:
                warnings.append(warning)
    finally:
        invalidate_schema_cache(db_path)  # 캐시 무효화만은 반드시 보장

    warning = "; ".join(warnings) if warnings else None
    logger.info("DB 가져오기 완료"
                + (f" (교체 전 백업: {backup_name})" if backup_name else "")
                + (f" — 경고: {warning}" if warning else ""))
    return {"ok": True, "error": None, "warning": warning, "backup": backup_name}


# ──────────────────────────────────────────────────────────────────────────────
# DB 브라우저 (SQL 탭 구조화 뷰어) — 조회·셀 편집·행 삭제.
#
# 안전 원칙 (스펙 필수):
#   · 식별자(테이블·컬럼)는 요청 문자열을 SQL에 넣지 않는다 — sqlite_master/
#     PRAGMA의 실존 목록과 대조한 뒤 "그 목록의 문자열"만 f-string에 쓴다.
#   · 값은 전부 ? 바인딩 (한글·따옴표·세미콜론이 값으로 그대로 왕복한다).
#   · PK 컬럼(pk>0) 편집 거부, 행 삭제는 logs만 허용 (단일 행 테이블 보호).
#   · 실패는 예외 대신 {ok:false, error} — 기존 /api/db/* 관례.
# ──────────────────────────────────────────────────────────────────────────────

# 행 삭제 화이트리스트 — 나머지는 전용 초기화 버튼으로 안내한다
_BROWSE_DELETABLE = frozenset({"logs"})
_BROWSE_DELETE_GUIDE = {
    "serverSettings": "[서버 설정 초기화]를 사용하세요",
    "memoryState": "[대화 로그 초기화]를 사용하세요",
}
_BROWSE_LIMIT_MAX = 500          # 한 페이지 상한 (UI는 50 고정 — 방어적 클램프)


def _quote_ident(name: str) -> str:
    """실존 검증을 통과한 식별자를 SQL에 넣기 위한 큰따옴표 인용.

    이름 자체는 sqlite_master/PRAGMA에서 온 것만 쓰지만, 이론상 식별자에
    포함될 수 있는 큰따옴표는 SQL 표준대로 겹따옴표로 이스케이프한다."""
    return '"' + name.replace('"', '""') + '"'


def _browse_user_tables(cur) -> list[str]:
    """사용자 테이블 이름 목록 — sqlite_ 내부 테이블 제외. 식별자 검증의 원본."""
    cur.execute("SELECT name FROM sqlite_master WHERE type = 'table' "
                "AND name NOT LIKE 'sqlite_%' ORDER BY name")
    return [r[0] for r in cur.fetchall()]


def _browse_columns(cur, table: str) -> list[dict]:
    """PRAGMA table_info의 (name, pk) 메타 — table은 실존 검증을 마친 이름."""
    cur.execute(f"PRAGMA table_info({_quote_ident(table)})")
    return [{"name": r[1], "pk": r[5]} for r in cur.fetchall()]


def _jsonable(value):
    """SQLite 값 → JSON 직렬화 가능 값. BLOB만 표시용 문자열로 바꾼다."""
    if isinstance(value, (bytes, bytearray, memoryview)):
        return f"<BLOB {len(value)}바이트>"
    return value


def browse_tables() -> dict:
    """사용자 테이블 목록 + 행 수 — DB 브라우저의 드롭다운 재료.

    Returns:
        dict: {ok, tables:[{name, rows}], error}
    """
    from Core.db.sql import DatabaseManager
    db = None
    try:
        db = DatabaseManager()
        cur = db._cursor()
        if cur is None:
            return {"ok": False, "tables": [], "error": "DB 파일을 열 수 없습니다"}
        tables = []
        for name in _browse_user_tables(cur):
            cur.execute(f"SELECT COUNT(*) FROM {_quote_ident(name)}")
            tables.append({"name": name, "rows": cur.fetchone()[0]})
        return {"ok": True, "tables": tables, "error": None}
    except Exception as e:
        logger.exception("DB 브라우저 테이블 목록 조회 중 오류")
        return {"ok": False, "tables": [], "error": str(e)}
    finally:
        if db is not None:
            db.close()


def browse_rows(table: str, limit: int = 50, offset: int = 0) -> dict:
    """한 테이블의 페이지 조회 — 컬럼 메타(PRAGMA) + 행 + 전체 수.

    정렬은 PK DESC(최신 우선). 범위 밖 offset은 빈 페이지일 뿐 오류가 아니다.

    Returns:
        dict: {ok, columns:[{name, pk}], rows:[[...]], total, error}
    """
    from Core.db.sql import DatabaseManager
    fail = {"ok": False, "columns": [], "rows": [], "total": 0}
    db = None
    try:
        db = DatabaseManager()
        cur = db._cursor()
        if cur is None:
            return {**fail, "error": "DB 파일을 열 수 없습니다"}
        if table not in _browse_user_tables(cur):
            return {**fail, "error": f"존재하지 않는 테이블입니다: {table}"}
        limit = max(1, min(int(limit), _BROWSE_LIMIT_MAX))
        offset = max(0, int(offset))

        columns = _browse_columns(cur, table)
        pk_cols = [c["name"] for c in sorted(
            (c for c in columns if c["pk"] > 0), key=lambda c: c["pk"])]
        order = (" ORDER BY " + ", ".join(f"{_quote_ident(c)} DESC" for c in pk_cols)
                 if pk_cols else "")
        quoted = _quote_ident(table)
        cur.execute(f"SELECT COUNT(*) FROM {quoted}")
        total = cur.fetchone()[0]
        cur.execute(f"SELECT * FROM {quoted}{order} LIMIT ? OFFSET ?",
                    (limit, offset))
        rows = [[_jsonable(v) for v in row] for row in cur.fetchall()]
        return {"ok": True, "columns": columns, "rows": rows,
                "total": total, "error": None}
    except Exception as e:
        logger.exception("DB 브라우저 행 조회 중 오류")
        return {**fail, "error": str(e)}
    finally:
        if db is not None:
            db.close()


def browse_update(table: str, pk, column: str, value) -> dict:
    """PK 기준 단일 컬럼 UPDATE — 셀 인라인 편집의 저장 경로.

    serverSettings 편집 성공 시 관리 서버 전역을 reload하고, 메인 서버는
    재시작해야 반영됨을 hint로 알린다.

    Returns:
        dict: {ok, error, hint}
    """
    from Core.db.sql import DatabaseManager
    db = None
    try:
        db = DatabaseManager()
        cur = db._cursor()
        if cur is None:
            return {"ok": False, "error": "DB 파일을 열 수 없습니다", "hint": None}
        if table not in _browse_user_tables(cur):
            return {"ok": False, "hint": None,
                    "error": f"존재하지 않는 테이블입니다: {table}"}
        columns = {c["name"]: c["pk"] for c in _browse_columns(cur, table)}
        if column not in columns:
            return {"ok": False, "hint": None,
                    "error": f"존재하지 않는 컬럼입니다: {column}"}
        if columns[column] > 0:
            return {"ok": False, "hint": None,
                    "error": "PK 컬럼은 편집할 수 없습니다"}
        pk_cols = [name for name, flag in columns.items() if flag > 0]
        if len(pk_cols) != 1:
            return {"ok": False, "hint": None,
                    "error": "단일 PK 테이블만 편집할 수 있습니다"}

        cur.execute(f"UPDATE {_quote_ident(table)} "
                    f"SET {_quote_ident(column)} = ? "
                    f"WHERE {_quote_ident(pk_cols[0])} = ?", (value, pk))
        db.connection.commit()
        if cur.rowcount == 0:
            return {"ok": False, "hint": None,
                    "error": f"해당 행이 없습니다 (pk={pk})"}

        hint = None
        if table == "serverSettings":
            # 관리 서버 전역은 즉시 반영, 메인 서버는 재시작 시 반영 (스펙)
            if not server_config.reload():
                logger.warning("serverSettings 편집 후 reload 실패 — "
                               "전역은 다음 reload까지 이전 값 유지")
            hint = "메인 서버는 재시작 시 반영됩니다"
        logger.info(f"DB 브라우저 편집: {table}.{column} (pk={pk})")
        return {"ok": True, "error": None, "hint": hint}
    except Exception as e:
        logger.exception("DB 브라우저 편집 중 오류")
        return {"ok": False, "error": str(e), "hint": None}
    finally:
        if db is not None:
            db.close()


def browse_delete_row(table: str, pk) -> dict:
    """행 1개 삭제 — 화이트리스트(logs)만. 단일 행 테이블은 전용 버튼으로 안내.

    Returns:
        dict: {ok, error}
    """
    from Core.db.sql import DatabaseManager
    try:
        if table in _BROWSE_DELETE_GUIDE:
            return {"ok": False,
                    "error": ("이 테이블의 행은 삭제할 수 없습니다 — "
                              + _BROWSE_DELETE_GUIDE[table])}
        if table not in _BROWSE_DELETABLE:
            return {"ok": False, "error": "행 삭제는 logs 테이블만 지원합니다"}
        # logs 삭제는 기존 단건 삭제 경로 재사용 (없는 id면 False)
        deleted = DatabaseManager().delete_log(pk)
        if not deleted:
            return {"ok": False, "error": f"해당 행이 없습니다 (pk={pk})"}
        logger.info(f"DB 브라우저 행 삭제: {table} (pk={pk})")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("DB 브라우저 행 삭제 중 오류")
        return {"ok": False, "error": str(e)}


def reset_settings() -> dict:
    """서버 설정을 스키마 기본값으로 초기화 — 성공 시 관리 서버 전역도 즉시 반영.

    logs·memoryState는 무손상 (clear_logs의 반대 범위). 실패는 ok=False 리포트로.
    """
    from Core.db.sql import DatabaseManager
    import Core.runtime.server_config as server_config
    try:
        ok = DatabaseManager().reset_settings()
        if ok and not server_config.reload():   # 초기화된 기본값을 관리 서버 전역에 반영
            logger.warning("설정 초기화 후 reload 실패 — 전역은 다음 reload까지 이전 값 유지")
        return {"ok": bool(ok), "error": None if ok else "설정 초기화 실패"}
    except Exception as e:
        logger.exception("설정 초기화 중 오류")
        return {"ok": False, "error": str(e)}


def clear_logs() -> dict:
    """대화 로그 전체 삭제 + memoryState 리셋 — delete_all_logs가 한 트랜잭션으로
    처리하고 연결도 스스로 닫는다. 실패는 500이 아니라 ok=False 리포트로."""
    from Core.db.sql import DatabaseManager
    try:
        ok = DatabaseManager().delete_all_logs()
        return {"ok": bool(ok), "error": None if ok else "로그 초기화 실패"}
    except Exception as e:
        logger.exception("로그 초기화 중 오류")
        return {"ok": False, "error": str(e)}
