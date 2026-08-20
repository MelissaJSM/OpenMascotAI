# ──────────────────────────────────────────────────────────────────────────────
# scripts/migrate_mysql_to_sqlite.py
# 기존 MySQL(myLucia)의 대화 데이터를 새 SQLite(data/lucia.db)로 복사하는
# 1회용 이관 스크립트 — SQLite 전환 이전부터 쓰던 사용자 전용이다.
# (스펙: docs/superpowers/specs/2026-08-06-sqlite-migration-design.md 섹션 6)
#
# - logs: id 포함 그대로 복사 (AUTOINCREMENT 시퀀스는 SQLite가 자동 갱신 — 검증).
# - memoryState: id=1 행의 값을 UPDATE (대화 컨텍스트·요약이 이어진다).
# - serverSettings: 복사하지 않는다 — 설정은 config.json 이관 훅(관리 서버 기동)
#   또는 관리 UI 첫 저장으로 DB에 반영된다.
# - 대상에 이미 로그가 있으면 중단한다. --force면 기존 logs를 지우고 진행.
# - mysql.connector는 지연 import — requirements에 없다(이 스크립트에서만 필요).
#
# 사용: 프로젝트 루트에서
#   python scripts/migrate_mysql_to_sqlite.py [--host H --db D --user U --password P --port N] [--force]
# 인자를 생략하면 config.json(없으면 config.json.migrated)의 MYSQL_* 키를 사용한다.
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import datetime
import json
import os
import sqlite3
import sys
import time

_PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, _PROJECT_ROOT)

from Core.sql_schema import ensure_schema                     # noqa: E402

_DEFAULT_CONFIG = os.path.join(_PROJECT_ROOT, "config.json")

# MySQL에서 읽어오는 컬럼 순서 — INSERT 문과 짝이 맞아야 한다
_LOG_COLUMNS = ("id", "user", "assistant", "emotion", "userTime", "assistantTime",
                "isFeedback", "isLearning", "feedbackData", "feedbackHint")

# datetime→문자열 변환 대상(timestamp 컬럼) 인덱스 — 컬럼 순서에서 유도해
# _LOG_COLUMNS 순서가 바뀌어도 침묵 오변환이 없도록 한다
_TIME_INDICES = (_LOG_COLUMNS.index("userTime"), _LOG_COLUMNS.index("assistantTime"))


class TargetNotEmpty(RuntimeError):
    """대상 SQLite에 이미 로그가 있어 이관을 중단했다 (--force로 덮어쓰기 가능)."""


def _to_time_str(value):
    """mysql 커서의 timestamp 값(datetime 객체)을 로컬 시간 문자열로 통일한다.

    mysqldata.sql 기준 userTime/assistantTime/updated_at은 timestamp 컬럼이라
    mysql.connector가 datetime 객체로 돌려준다 — SQLite에는 서버가 쓰는 것과
    같은 'YYYY-MM-DD HH:MM:SS' TEXT로 저장한다. None/문자열은 그대로 둔다.
    """
    if isinstance(value, datetime.datetime):
        return value.strftime("%Y-%m-%d %H:%M:%S")
    return value


def migrate(connect_fn, db_path, force=False) -> dict:
    """MySQL → SQLite 이관 코어. connect_fn()은 mysql 커넥션을 돌려준다.

    Returns:
        dict: {"logs_copied", "max_log_id", "memory_state", "elapsed"}
    Raises:
        TargetNotEmpty: 대상 logs가 비어있지 않은데 force가 아니면.
    """
    started = time.monotonic()

    # ── 1) 원본 MySQL에서 읽기 ────────────────────────────────────────────
    src = connect_fn()
    try:
        cur = src.cursor()
        cur.execute(f"SELECT {', '.join(_LOG_COLUMNS)} FROM logs ORDER BY id")
        log_rows = cur.fetchall()
        cur.execute("SELECT window_start_log_id, summary, last_summary_log_id, "
                    "updated_at FROM memoryState WHERE id = 1")
        memory_row = cur.fetchone()
        cur.close()
    finally:
        src.close()

    # ── 2) 대상 SQLite 준비 (스키마 보장 + 비어있는지 확인) ────────────────
    parent = os.path.dirname(os.path.abspath(db_path))
    if parent:
        os.makedirs(parent, exist_ok=True)
    dst = sqlite3.connect(db_path)
    try:
        ensure_schema(dst)
        existing = dst.execute("SELECT COUNT(*) FROM logs").fetchone()[0]
        if existing > 0:
            if not force:
                raise TargetNotEmpty(
                    f"대상 DB에 이미 로그 {existing}건이 있습니다: {db_path}\n"
                    "  덮어쓰려면 --force를 지정하세요 (기존 logs 삭제 후 진행).")
            dst.execute("DELETE FROM logs")
            # 잔존 시퀀스가 새 최대 id보다 크면 이후 삽입 id가 어긋난다 — 리셋
            dst.execute("DELETE FROM sqlite_sequence WHERE name = 'logs'")

        # ── 3) logs 복사 (id 포함 — 시퀀스는 SQLite가 자동 갱신) ──────────
        converted = [
            tuple(_to_time_str(v) if i in _TIME_INDICES else v for i, v in enumerate(row))
            for row in log_rows
        ]
        dst.executemany(
            f"INSERT INTO logs ({', '.join(_LOG_COLUMNS)}) "
            f"VALUES ({', '.join('?' * len(_LOG_COLUMNS))})",
            converted,
        )

        # AUTOINCREMENT 시퀀스 검증 — 다음 삽입이 max(id)+1이어야 요약 경계가 안전
        max_log_id = max((row[0] for row in log_rows), default=None)
        if max_log_id is not None:
            seq_row = dst.execute(
                "SELECT seq FROM sqlite_sequence WHERE name = 'logs'").fetchone()
            seq = seq_row[0] if seq_row else 0
            if seq < max_log_id:
                raise RuntimeError(
                    f"AUTOINCREMENT 시퀀스 불일치: seq={seq} < max_id={max_log_id}")

        # ── 4) memoryState 복사 (id=1 행 UPDATE — 시드 행은 이미 존재) ────
        memory_state = None
        if memory_row is not None:
            window_start, summary, last_summary, updated_at = memory_row
            dst.execute(
                "UPDATE memoryState SET window_start_log_id = ?, summary = ?, "
                "last_summary_log_id = ?, updated_at = ? WHERE id = 1",
                (window_start, summary, last_summary, _to_time_str(updated_at)),
            )
            memory_state = {
                "window_start_log_id": window_start,
                "summary": summary,
                "last_summary_log_id": last_summary,
            }

        dst.commit()
    finally:
        dst.close()

    return {
        "logs_copied": len(log_rows),
        "max_log_id": max_log_id if log_rows else None,
        "memory_state": memory_state,
        "elapsed": time.monotonic() - started,
    }


# ──────────────────────────────────────────────────────────────────────────────
# CLI
# ──────────────────────────────────────────────────────────────────────────────

def _parse_args(argv=None):
    parser = argparse.ArgumentParser(
        description="기존 MySQL의 logs/memoryState를 SQLite(data/lucia.db)로 1회 복사")
    parser.add_argument("--host", help="MySQL 호스트 (미지정 시 config.json의 MYSQL_HOST)")
    parser.add_argument("--db", help="MySQL DB명 (미지정 시 MYSQL_DATABASE)")
    parser.add_argument("--user", help="MySQL 계정 (미지정 시 MYSQL_USER)")
    parser.add_argument("--password", help="MySQL 비밀번호 (미지정 시 MYSQL_PASSWORD)")
    parser.add_argument("--port", type=int, help="MySQL 포트 (미지정 시 MYSQL_PORT, 기본 3306)")
    parser.add_argument("--force", action="store_true",
                        help="대상 SQLite의 기존 로그를 지우고 덮어쓴다")
    return parser.parse_args(argv)


def _resolve_mysql_config(args, config_path):
    """인자 우선, 없으면 config.json → config.json.migrated 순으로 MYSQL_* 폴백.

    (.migrated는 설정 SQLite 단일화 이관 훅이 개명해 둔 파일 — 이관 후에도
    이 스크립트가 접속 정보를 찾을 수 있어야 한다.)
    host/db/user 중 하나라도 확정 못 하면 None (main이 사용법 안내 후 종료).
    비밀번호는 빈 문자열 허용, 포트는 기본 3306.
    """
    residual = {}
    for candidate in (config_path, config_path + ".migrated"):
        if not os.path.isfile(candidate):
            continue
        try:
            with open(candidate, "r", encoding="utf-8") as f:
                residual = json.load(f)
            break
        except (OSError, json.JSONDecodeError):
            continue  # 깨진 파일은 다음 후보로

    host = args.host or residual.get("MYSQL_HOST")
    database = args.db or residual.get("MYSQL_DATABASE")
    user = args.user or residual.get("MYSQL_USER")
    password = args.password if args.password is not None \
        else residual.get("MYSQL_PASSWORD", "")
    port = args.port if args.port is not None else residual.get("MYSQL_PORT", 3306)

    if not host or not database or not user:
        return None
    return {"host": host, "database": database, "user": user,
            "password": password, "port": int(port)}


def _load_connector():
    """mysql.connector 지연 import — 미설치면 설치 안내 후 exit 1.

    requirements.txt에는 없다(서버는 더 이상 MySQL을 쓰지 않는다) — 이관할
    사용자만 일시적으로 설치했다가 지워도 된다.
    """
    try:
        import mysql.connector
        return mysql.connector
    except ImportError:
        print("mysql.connector가 설치되어 있지 않습니다. 이관에만 필요하므로")
        print("아래 명령으로 설치한 뒤 다시 실행하세요 (이관 후 제거해도 됩니다):")
        print("  pip install mysql-connector-python")
        sys.exit(1)


def main(argv=None, db_path=None, config_path=None):
    args = _parse_args(argv)
    config_path = config_path or _DEFAULT_CONFIG

    if db_path is None:
        import Core.server_config as server_config
        db_path = server_config.DB_PATH

    mysql_cfg = _resolve_mysql_config(args, config_path)
    if mysql_cfg is None:
        print("MySQL 접속 정보를 찾을 수 없습니다.")
        print("config.json에 MYSQL_* 키가 없으므로 인자로 직접 지정하세요:")
        print("  python scripts/migrate_mysql_to_sqlite.py "
              "--host 127.0.0.1 --db myLucia --user 계정 --password 비밀번호 [--port 3306]")
        sys.exit(1)

    connector = _load_connector()

    def connect_fn():
        return connector.connect(
            host=mysql_cfg["host"], database=mysql_cfg["database"],
            user=mysql_cfg["user"], password=mysql_cfg["password"],
            port=mysql_cfg["port"])

    print(f"MySQL {mysql_cfg['host']}:{mysql_cfg['port']}/{mysql_cfg['database']}"
          f" → SQLite {db_path}")
    try:
        result = migrate(connect_fn, db_path, force=args.force)
    except TargetNotEmpty as e:
        print(f"중단: {e}")
        sys.exit(1)

    # ── 결과 요약 ─────────────────────────────────────────────────────────
    print(f"완료: logs {result['logs_copied']}건 복사"
          f" (최대 id {result['max_log_id']}), {result['elapsed']:.1f}초")
    mem = result["memory_state"]
    if mem is not None:
        print(f"memoryState 복사: window_start={mem['window_start_log_id']}, "
              f"last_summary={mem['last_summary_log_id']}, "
              f"summary {len(mem['summary'] or '')}자")
    else:
        print("memoryState: 원본에 행이 없어 기본값(0,'',0)을 유지했습니다.")
    print("serverSettings는 복사하지 않습니다 — 관리 서버 기동 시 config.json "
          "이관 훅(또는 관리 UI 첫 저장)으로 반영됩니다.")


if __name__ == "__main__":
    main()
