# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/db_service.py
# 관리 앱의 DB(SQLite) 관련 동기 작업 모음 — 설정 저장, 상태 확인,
# DB 브라우저(조회·편집·삭제), 설정/대화 로그 초기화, DB 열기 실패 사유(db_problem — 관리 패널 상태 db_error).
# 백업 내보내기·복원 가져오기는 db_backup.py — 여기서 재export만 한다. 초기화·로그 삭제 직전의 자동 백업은
# DatabaseManager(Core/db/auto_backup)가 한다 — 메인 서버 WS 경로와 같은 지점이다. 그 백업 파일 이름은 성공 응답의 backup(웹 결과 줄),
# 자동 백업이 켜져 있는데 백업을 만들지 못해 하지 않았으면 code "backup_failed"와 쉬운 사유(원문은 tech).
# (설정 조회 fetch는 설정 단일화(2026-08-07 S3)로 소멸 — 조회는 server_config
#  전역(GET /api/config) 하나다.)
# 전부 워커 스레드(asyncio.to_thread)에서 불린다.
# 라우트(Core/manager/routes/db.py·config.py)는 이 함수들을 배선만 한다.
# DatabaseManager는 함수 안에서 임포트한다 — DB 없는 환경에서도 앱이 뜨게.
# EN: Synchronous SQLite operations behind the management routes — settings upsert (save_command),
#     DB status and open-failure reason (db_problem for /api/state), the SQL-tab browser (list/page/update/delete
#     with identifier whitelisting and ? binding) and settings/log resets (which name the pre-delete auto backup, or refuse
#     with code "backup_failed" when automatic backup is on but that backup failed). Always run via asyncio.to_thread.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import math
import os
from typing import NamedTuple

import Core.runtime.server_config as server_config
from Core.runtime.ui_text import tech_value, ui_fields, ui_str, ui_text
from Core.manager.db_backup import export_snapshot, import_db  # 라우트·테스트가 db_service 경유로 호출 (관리 DB 작업 퍼사드)

__all__ = ["export_snapshot", "import_db"]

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


class DbProblem(NamedTuple):
    """데이터 파일 열기·설정 읽기 실패 — message는 쉬운 말(/api/state.db_error), tech는 원문(db_error_tech, '▸ 자세히')."""
    message: str
    tech: str


def db_problem():
    """DB 열기·설정 읽기 실패(DbProblem — 쉬운 말 + 원문) 또는 None — 관리 패널 상태 db_error(조사 A2 #16, 웹 W2가 카드로 보인다).

    DB 파일이 아직 없으면(첫 실행 전) 문제가 아니다 — 확인하느라 파일을 새로 만들지도 않는다. 있으면 연결을 한 번 열어
    손상 여부를 보고(실패 사유는 Core/db/sql.last_connect_error), 열리는데 설정 읽기가 실패했으면 그 사유를 알린다
    (server_config는 읽기 실패를 기본값으로 버티므로 그대로 두면 "설정이 초기화됐다"로만 보인다). 문구는 상황별 —
    한 번도 못 읽었으면 기본값으로 동작 중, 앞서 읽은 적이 있으면 그 값을 그대로 쓰는 중이다. message는 원인만 적는다 — 되돌리기 안내
    (백업 파일·데이터 탭)는 홈 DB 카드(웹 tabs/monitoring.js)의 고정 문단이 맡아 같은 말이 두 번 나오지 않는다.
    """
    from Core.db.sql import DatabaseManager, last_connect_error
    if not os.path.isfile(server_config.DB_PATH):
        return None
    db = DatabaseManager()
    try:
        ok = db.connect()
    finally:
        db.close()
    if not ok:
        return DbProblem(ui_str("데이터 파일을 열지 못했습니다 — 손상됐을 수 있습니다"), last_connect_error() or "?")
    load_error = server_config.last_load_error()
    if not load_error:
        return None
    if server_config.ever_loaded():
        return DbProblem(ui_str("설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다"), load_error)
    return DbProblem(ui_str("저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다"), load_error)


def status() -> dict:
    """SQL 탭의 DB 상태 — DB 파일 열기(=스키마 자동 보장) 성공 여부 + 경로.

    SQLite는 접속 파라미터가 없으므로 인자를 받지 않는다."""
    from Core.db.sql import DatabaseManager
    db = DatabaseManager()
    try:
        ok = db.connect()
        return {"ok": bool(ok), "error": None if ok else ui_str("DB 파일을 열 수 없습니다"),
                "path": server_config.DB_PATH}
    except Exception as e:
        return {"ok": False, "error": str(e), "path": server_config.DB_PATH}
    finally:
        if db is not None:
            db.close()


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
    # 데이터 탭 '초기화' 카드의 버튼 이름(스펙 2026-10-13 control-panel-ui §4-7 — 탭별 기본 화면 5d: 데이터 표 도구줄에서 옮겼다)
    "serverSettings": ui_text("데이터 탭 '초기화' 카드의 [서버 설정 처음으로]를 누르세요"),
    "memoryState": ui_text("데이터 탭 '초기화' 카드의 [대화 기록 모두 지우기]를 누르세요"),
    # 기억·캐릭터 탭의 카드 이름(스펙 2026-10-13 control-panel-ui §4-5·§4-6 — 탭별 기본 화면 5c). 탭 이름에는 대괄호를 쓰지 않는다(대괄호는 버튼 이름)
    "memoryFacts": ui_text("기억 탭의 '기억 목록'에서 지우세요"),
    "memoryFactSources": ui_text("기억 탭의 '기억 목록'에서 지우세요"),
    "characterProfiles": ui_text("캐릭터 탭의 '저장해 둔 캐릭터(프로필)'에서 지우세요"),     # 보고서 F16
    "sessions": ui_text("기억 탭의 '대화 목록'에서 지우세요"),   # 스펙 2026-10-08 chat-sessions §7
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


def _numeric_affinity(decl_type: str) -> bool:
    """SQLite 선언 형의 친화도가 숫자(INTEGER·REAL·NUMERIC)인지 — SQLite 친화도 규칙(INT → CHAR/CLOB/TEXT →
    BLOB·형 없음 → 나머지 숫자)을 그 순서대로 따른다."""
    t = (decl_type or "").upper()
    if "INT" in t:
        return True
    if not t or any(k in t for k in ("CHAR", "CLOB", "TEXT", "BLOB")):
        return False
    return True


def _numeric_columns(cur, table: str) -> set[str]:
    """선언 형의 친화도가 숫자인 컬럼 이름 집합(PRAGMA table_info) — table은 실존 검증을 마친 이름."""
    cur.execute(f"PRAGMA table_info({_quote_ident(table)})")
    return {r[1] for r in cur.fetchall() if _numeric_affinity(r[2])}


def _settings_cell_problem(cur, column: str, pk_col: str, pk):
    """serverSettings 셀 편집을 커밋 전에 검사한다(보고서 D5) — 문제없으면 None, 있으면 ui_fields("error", …).

    숫자 칸(친화도 INTEGER·REAL)에 숫자로 해석되지 않는 값을 쓰면 SQLite는 그 값을 TEXT로 그대로 담는다.
    다음 설정 적용이 그 칸을 코드 기본값으로 떨어뜨리므로(server_config._as_int) 저장을 거부한다. 판정은 같은
    트랜잭션에서 방금 쓴 값을 다시 읽어 SQLite가 실제로 담은 형태로 한다 — 숫자 문자열("6")은 숫자로 바뀌어
    통과하고, 문자열·BLOB·inf/NaN은 거부한다. NULL은 "값 없음"(적용 시 기본값)이라 통과한다.
    """
    if column not in _numeric_columns(cur, "serverSettings"):
        return None
    cur.execute(f"SELECT {_quote_ident(column)} FROM serverSettings "
                f"WHERE {_quote_ident(pk_col)} = ?", (pk,))
    row = cur.fetchone()
    stored = row[0] if row is not None else None
    if isinstance(stored, (str, bytes)) or (isinstance(stored, float) and not math.isfinite(stored)):
        return ui_fields("error", "{0} 칸에는 숫자만 저장할 수 있습니다", column)
    return None


def _jsonable(value):
    """SQLite 값 → JSON 직렬화 가능 값. BLOB만 표시용 문자열로 바꾼다."""
    if isinstance(value, (bytes, bytearray, memoryview)):
        return f"<BLOB {len(value)}바이트>"   # loc-ignore — 그리드 셀 값 자리표시(데이터 값으로 왕복 — 번역하지 않음)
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
            return {"ok": False, "tables": [], "error": ui_str("DB 파일을 열 수 없습니다")}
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
            return {**fail, "error": ui_str("DB 파일을 열 수 없습니다")}
        if table not in _browse_user_tables(cur):
            return {**fail, **ui_fields("error", "존재하지 않는 테이블입니다: {0}", table)}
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

    serverSettings 편집은 커밋 전에 _settings_cell_problem으로 검사해 숫자 칸의 비숫자 값을 롤백·거부하고,
    성공(커밋)한 뒤에만 관리 서버 전역을 reload한다. 메인 서버는 재시작해야 반영됨을 hint로 알린다.

    Returns:
        dict: {ok, error, hint}
    """
    from Core.db.sql import DatabaseManager
    db = None
    try:
        db = DatabaseManager()
        cur = db._cursor()
        if cur is None:
            return {"ok": False, "error": ui_str("DB 파일을 열 수 없습니다"), "hint": None}
        if table not in _browse_user_tables(cur):
            return {"ok": False, "hint": None,
                    **ui_fields("error", "존재하지 않는 테이블입니다: {0}", table)}
        columns = {c["name"]: c["pk"] for c in _browse_columns(cur, table)}
        if column not in columns:
            return {"ok": False, "hint": None,
                    **ui_fields("error", "존재하지 않는 컬럼입니다: {0}", column)}
        if columns[column] > 0:
            return {"ok": False, "hint": None,
                    "error": ui_str("PK 컬럼은 편집할 수 없습니다")}
        pk_cols = [name for name, flag in columns.items() if flag > 0]
        if len(pk_cols) != 1:
            return {"ok": False, "hint": None,
                    "error": ui_str("단일 PK 테이블만 편집할 수 있습니다")}

        cur.execute(f"UPDATE {_quote_ident(table)} "
                    f"SET {_quote_ident(column)} = ? "
                    f"WHERE {_quote_ident(pk_cols[0])} = ?", (value, pk))
        if cur.rowcount == 0:
            db.connection.rollback()
            return {"ok": False, "hint": None,
                    **ui_fields("error", "해당 행이 없습니다 (pk={0})", pk)}
        if table == "serverSettings":
            problem = _settings_cell_problem(cur, column, pk_cols[0], pk)
            if problem is not None:
                db.connection.rollback()      # 깨진 값을 DB에 남기지 않는다 — 다음 기동의 설정 적용 보호
                return {"ok": False, "hint": None, **problem}
        db.connection.commit()

        hint = None
        if table in ("serverSettings", "speakerProfile"):
            # 관리 서버 전역은 즉시 반영, 메인 서버는 재시작 시 반영 (스펙)
            if not server_config.reload():
                logger.warning("serverSettings 편집 후 reload 실패 — "
                               "전역은 다음 reload까지 이전 값 유지")
            hint = ui_str("서버를 다시 시작하면 반영됩니다")   # 새로 읽은 뒤 사이드바 알림에도 보인다 — 용어 사전의 '서버'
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
                    **ui_fields("error", "이 테이블의 행은 삭제할 수 없습니다 — {0}", _BROWSE_DELETE_GUIDE[table])}
        if table not in _BROWSE_DELETABLE:
            return {"ok": False, "error": ui_str("행 삭제는 logs 테이블만 지원합니다")}
        # logs 삭제는 기존 단건 삭제 경로 재사용 (없는 id면 False)
        deleted = DatabaseManager().delete_log(pk)
        if not deleted:
            return {"ok": False, **ui_fields("error", "해당 행이 없습니다 (pk={0})", pk)}
        logger.info(f"DB 브라우저 행 삭제: {table} (pk={pk})")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("DB 브라우저 행 삭제 중 오류")
        return {"ok": False, "error": str(e)}


# 초기화 실패의 쉬운 말(스펙 2026-10-13 control-panel-ui §4-7 '초기화' 카드) — 원문은 결과의 tech로 따로 싣는다
# (예외면 tech_value — exc_tech 원문과 그 템플릿 tech_i18n).
_RESET_FAILED = ui_str("서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요")
_CLEAR_FAILED = ui_str("대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요")
# 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못해 하지 않은 것(code "backup_failed" — Core/db/auto_backup.BackupFailed). 웹 확인 창이
# "자동 백업이 켜져 있어 그 전 데이터가 백업으로 남습니다"라고 약속하므로 백업 없이 지우지 않는다. 원문(저장 공간·권한 등)은 tech와 로그
_CLEAR_NO_BACKUP = ui_str("지우기 전 백업을 만들지 못해 대화 기록을 지우지 않았습니다 — 저장 공간을 확인한 뒤 다시 해 보세요")
_RESET_NO_BACKUP = ui_str("처음으로 되돌리기 전 백업을 만들지 못해 서버 설정을 그대로 두었습니다 — 저장 공간을 확인한 뒤 다시 해 보세요")


def _backup_name(db) -> str | None:
    """되돌릴 수 없는 작업 직전에 만든 자동 백업의 파일 이름(웹 결과 줄 "지우기 전 백업: …") — 자동 백업이 꺼져 있었으면 None.
    작업은 이미 끝났으므로 여기서 실패하지 않는다 — last_backup이 없는 객체(테스트 대역 등)·이름으로 바꿀 수 없는 값도 None(이름만 빠진다):
    예전에는 그 AttributeError가 아래 except로 가서 끝난 지우기·되돌리기를 "하지 못했습니다"(ok False)로 알렸다(6단계 최종 검토)."""
    path = getattr(db, "last_backup", None)
    if not path:
        return None
    try:
        return os.path.basename(os.fspath(path)) or None
    except TypeError:
        return None


def reset_settings() -> dict:
    """서버 설정을 스키마 기본값으로 초기화 — 성공 시 관리 서버 전역도 즉시 반영. 성공 응답의 backup은 되돌리기 전 자동 백업 파일 이름
    (꺼져 있으면 None).

    logs·memoryState는 무손상 (clear_logs의 반대 범위). 실패는 ok=False 리포트로 — 자동 백업이 켜져 있는데 되돌리기 전 백업을 만들지
    못했으면 설정은 그대로 두고 code "backup_failed"와 쉬운 사유(원문은 tech).
    """
    from Core.db.auto_backup import BackupFailed
    from Core.db.sql import DatabaseManager
    import Core.runtime.server_config as server_config
    try:
        db = DatabaseManager()
        ok = db.reset_settings()
        if ok and not server_config.reload():   # 초기화된 기본값을 관리 서버 전역에 반영
            logger.warning("설정 초기화 후 reload 실패 — 전역은 다음 reload까지 이전 값 유지")
        if ok:
            return {"ok": True, "error": None, "tech": "", "backup": _backup_name(db)}
        return {"ok": False, "error": _RESET_FAILED, "tech": "reset_settings returned False"}
    except BackupFailed as e:
        return {"ok": False, "error": _RESET_NO_BACKUP, "code": "backup_failed", **tech_value(e.cause)}
    except Exception as e:
        logger.exception("설정 초기화 중 오류")
        return {"ok": False, "error": _RESET_FAILED, **tech_value(e)}


def clear_logs() -> dict:
    """대화 로그 전체 삭제 + memoryState 리셋 — delete_all_logs가 한 트랜잭션으로
    처리하고 연결도 스스로 닫는다. 성공 응답의 backup은 지우기 전 자동 백업 파일 이름(꺼져 있으면 None). 실패는 500이 아니라 ok=False
    리포트로 — 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했으면 지우지 않고 code "backup_failed"와 쉬운 사유(원문은 tech)."""
    from Core.db.auto_backup import BackupFailed
    from Core.db.sql import DatabaseManager
    try:
        db = DatabaseManager()
        ok = db.delete_all_logs()
        if ok:
            return {"ok": True, "error": None, "tech": "", "backup": _backup_name(db)}
        return {"ok": False, "error": _CLEAR_FAILED, "tech": "delete_all_logs returned False"}
    except BackupFailed as e:
        return {"ok": False, "error": _CLEAR_NO_BACKUP, "code": "backup_failed", **tech_value(e.cause)}
    except Exception as e:
        logger.exception("로그 초기화 중 오류")
        return {"ok": False, "error": _CLEAR_FAILED, **tech_value(e)}
