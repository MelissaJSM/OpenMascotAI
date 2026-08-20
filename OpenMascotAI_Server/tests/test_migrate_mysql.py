# ──────────────────────────────────────────────────────────────────────────────
# tests/test_migrate_mysql.py
# MySQL→SQLite 1회용 이관 스크립트(scripts/migrate_mysql_to_sqlite.py) 테스트.
#
# mysql 연결은 connect_fn 주입으로 가짜를 넣어 검증한다 — 실제 mysql.connector는
# requirements에 없고(스크립트 내부 지연 import), 테스트에서도 불필요하다.
# scripts/는 패키지가 아니므로 importlib로 직접 로드한다.
# ──────────────────────────────────────────────────────────────────────────────
import datetime
import importlib.util
import json
import pathlib
import sqlite3
import sys

import pytest

ROOT = pathlib.Path(__file__).resolve().parents[1]

_spec = importlib.util.spec_from_file_location(
    "migrate_mysql_to_sqlite", ROOT / "scripts" / "migrate_mysql_to_sqlite.py")
mig = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(mig)


# ── 가짜 MySQL 커넥션 (SELECT 문두 매칭으로 응답) ────────────────────────────

class FakeCursor:
    def __init__(self, logs_rows, memory_row):
        self._logs = logs_rows
        self._memory = memory_row
        self._result = None

    def execute(self, sql, params=None):
        if "FROM logs" in sql:
            self._result = list(self._logs)
        elif "FROM memoryState" in sql:
            self._result = [self._memory] if self._memory is not None else []
        else:
            raise AssertionError(f"예상 밖 쿼리: {sql}")

    def fetchall(self):
        return list(self._result)

    def fetchone(self):
        return self._result[0] if self._result else None

    def close(self):
        pass


class FakeConnection:
    def __init__(self, logs_rows, memory_row):
        self._logs = logs_rows
        self._memory = memory_row
        self.closed = False

    def cursor(self):
        return FakeCursor(self._logs, self._memory)

    def close(self):
        self.closed = True


def _fake_connect(logs_rows, memory_row):
    return lambda: FakeConnection(logs_rows, memory_row)


_LOG_ROW = (4512, "u", "a", "neutral",
            "2026-08-05 22:43:42", "2026-08-05 22:43:55", 0, 0, "", "")
_MEMORY_ROW = (4200, "- 요약된 기억", 4400, "2026-08-05 22:00:00")


# ── 코어 migrate() ────────────────────────────────────────────────────────────

def test_migrate_copies_logs_and_memory(tmp_path):
    db_path = tmp_path / "lucia.db"
    result = mig.migrate(_fake_connect([_LOG_ROW], _MEMORY_ROW), str(db_path))

    conn = sqlite3.connect(db_path)
    rows = conn.execute(
        "SELECT id, user, assistant, emotion, userTime, assistantTime, "
        "isFeedback, isLearning, feedbackData, feedbackHint FROM logs").fetchall()
    assert rows == [_LOG_ROW]                      # id 포함 그대로 복사
    mem = conn.execute(
        "SELECT window_start_log_id, summary, last_summary_log_id, updated_at "
        "FROM memoryState WHERE id = 1").fetchone()
    assert mem == _MEMORY_ROW

    # AUTOINCREMENT 시퀀스가 복사된 최대 id를 따라가야 한다 — 다음 삽입은 4513
    conn.execute("INSERT INTO logs (user, assistant) VALUES ('n', 'n')")
    assert conn.execute("SELECT MAX(id) FROM logs").fetchone()[0] == 4513
    conn.close()

    assert result["logs_copied"] == 1
    assert result["max_log_id"] == 4512
    assert result["memory_state"]["summary"] == "- 요약된 기억"


def test_migrate_converts_datetime_timestamps(tmp_path):
    """mysql 커서가 timestamp 컬럼을 datetime 객체로 주면 문자열로 변환해 저장한다."""
    dt_user = datetime.datetime(2026, 8, 5, 22, 43, 42)
    dt_assist = datetime.datetime(2026, 8, 5, 22, 43, 55)
    dt_updated = datetime.datetime(2026, 7, 10, 10, 7, 22)
    log = (1, "u", "a", None, dt_user, dt_assist, 0, 0, None, None)
    memory = (0, "", 0, dt_updated)

    db_path = tmp_path / "lucia.db"
    mig.migrate(_fake_connect([log], memory), str(db_path))

    conn = sqlite3.connect(db_path)
    times = conn.execute("SELECT userTime, assistantTime FROM logs WHERE id = 1").fetchone()
    assert times == ("2026-08-05 22:43:42", "2026-08-05 22:43:55")
    updated = conn.execute("SELECT updated_at FROM memoryState WHERE id = 1").fetchone()[0]
    assert updated == "2026-07-10 10:07:22"
    conn.close()


def test_migrate_refuses_nonempty_target_without_force(tmp_path):
    db_path = tmp_path / "lucia.db"
    mig.migrate(_fake_connect([_LOG_ROW], _MEMORY_ROW), str(db_path))
    with pytest.raises(mig.TargetNotEmpty):
        mig.migrate(_fake_connect([_LOG_ROW], _MEMORY_ROW), str(db_path))


def test_migrate_force_overwrites(tmp_path):
    db_path = tmp_path / "lucia.db"
    mig.migrate(_fake_connect([_LOG_ROW], _MEMORY_ROW), str(db_path))

    new_log = (7, "u2", "a2", "joy", "2026-08-06 09:00:00", "2026-08-06 09:00:05",
               0, 0, "", "")
    result = mig.migrate(
        _fake_connect([new_log], _MEMORY_ROW), str(db_path), force=True)

    conn = sqlite3.connect(db_path)
    ids = [r[0] for r in conn.execute("SELECT id FROM logs").fetchall()]
    assert ids == [7]                              # 기존 logs는 삭제됐다
    # force 후에도 시퀀스는 새 최대 id 기준이어야 한다 (잔존 시퀀스 리셋)
    conn.execute("INSERT INTO logs (user, assistant) VALUES ('n', 'n')")
    assert conn.execute("SELECT MAX(id) FROM logs").fetchone()[0] == 8
    conn.close()
    assert result["logs_copied"] == 1


def test_migrate_midway_failure_leaves_target_unchanged(tmp_path):
    """이관은 한 트랜잭션 — 중간 실패 시 force의 DELETE까지 전부 원상이어야 한다.

    중복 id 행을 주입해 executemany가 도중에 IntegrityError를 던지게 한다.
    미래에 누군가 중간 commit을 끼워 넣으면 이 가드가 잡는다.
    """
    db_path = tmp_path / "lucia.db"
    mig.migrate(_fake_connect([_LOG_ROW], _MEMORY_ROW), str(db_path))

    good = (7, "u2", "a2", "joy", "2026-08-06 09:00:00", "2026-08-06 09:00:05",
            0, 0, "", "")
    duplicate = (7, "u3", "a3", "sad", "2026-08-06 10:00:00", "2026-08-06 10:00:05",
                 0, 0, "", "")
    with pytest.raises(sqlite3.IntegrityError):
        mig.migrate(_fake_connect([good, duplicate], _MEMORY_ROW),
                    str(db_path), force=True)

    conn = sqlite3.connect(db_path)
    rows = conn.execute(
        "SELECT id, user, assistant, emotion, userTime, assistantTime, "
        "isFeedback, isLearning, feedbackData, feedbackHint FROM logs").fetchall()
    conn.close()
    assert rows == [_LOG_ROW]        # 실패한 이관의 흔적이 없다 (삭제·부분 삽입 모두)


def test_migrate_empty_memory_row_keeps_seed(tmp_path):
    """MySQL memoryState가 비어 있으면 시드 기본행(0,'',0)을 그대로 둔다."""
    db_path = tmp_path / "lucia.db"
    result = mig.migrate(_fake_connect([_LOG_ROW], None), str(db_path))
    conn = sqlite3.connect(db_path)
    mem = conn.execute(
        "SELECT window_start_log_id, summary, last_summary_log_id "
        "FROM memoryState WHERE id = 1").fetchone()
    assert mem == (0, "", 0)
    conn.close()
    assert result["memory_state"] is None


# ── CLI: 지연 import·config 폴백 ─────────────────────────────────────────────

def test_missing_connector_prints_guidance(tmp_path, monkeypatch, capsys):
    """mysql.connector 미설치면 pip 설치 안내 후 exit 1 — DB는 건드리지 않는다."""
    monkeypatch.setitem(sys.modules, "mysql", None)   # import mysql.connector → ImportError
    db_path = tmp_path / "lucia.db"
    with pytest.raises(SystemExit) as exc:
        mig.main(["--host", "127.0.0.1", "--db", "myLucia",
                  "--user", "root", "--password", "pw"],
                 db_path=str(db_path))
    assert exc.value.code == 1
    assert "pip install mysql-connector-python" in capsys.readouterr().out
    assert not db_path.exists()


def test_resolve_config_prefers_args_over_config_json(tmp_path):
    cfg = tmp_path / "config.json"
    cfg.write_text(json.dumps({
        "MYSQL_HOST": "10.0.0.2", "MYSQL_DATABASE": "oldDb",
        "MYSQL_USER": "olduser", "MYSQL_PASSWORD": "oldpw", "MYSQL_PORT": 3307,
    }), encoding="utf-8")
    args = mig._parse_args(["--host", "127.0.0.1", "--user", "root"])
    resolved = mig._resolve_mysql_config(args, str(cfg))
    assert resolved == {"host": "127.0.0.1", "database": "oldDb",
                        "user": "root", "password": "oldpw", "port": 3307}


def test_resolve_config_falls_back_to_config_json(tmp_path):
    cfg = tmp_path / "config.json"
    cfg.write_text(json.dumps({
        "MYSQL_HOST": "10.0.0.2", "MYSQL_DATABASE": "myLucia",
        "MYSQL_USER": "lucia", "MYSQL_PASSWORD": "pw", "MYSQL_PORT": "3306",
    }), encoding="utf-8")
    args = mig._parse_args([])
    resolved = mig._resolve_mysql_config(args, str(cfg))
    assert resolved == {"host": "10.0.0.2", "database": "myLucia",
                        "user": "lucia", "password": "pw", "port": 3306}


def test_resolve_config_falls_back_to_migrated_file(tmp_path):
    """config.json이 없으면 설정 이관 훅이 남긴 config.json.migrated에서 폴백한다."""
    (tmp_path / "config.json.migrated").write_text(json.dumps({
        "MYSQL_HOST": "10.0.0.3", "MYSQL_DATABASE": "myLucia",
        "MYSQL_USER": "lucia", "MYSQL_PASSWORD": "pw",
    }), encoding="utf-8")
    args = mig._parse_args([])
    resolved = mig._resolve_mysql_config(args, str(tmp_path / "config.json"))
    assert resolved == {"host": "10.0.0.3", "database": "myLucia",
                        "user": "lucia", "password": "pw", "port": 3306}


def test_resolve_config_prefers_config_json_over_migrated(tmp_path):
    """폴백 순서: 인자 > config.json > config.json.migrated."""
    cfg = tmp_path / "config.json"
    cfg.write_text(json.dumps({
        "MYSQL_HOST": "1.1.1.1", "MYSQL_DATABASE": "a", "MYSQL_USER": "u",
    }), encoding="utf-8")
    (tmp_path / "config.json.migrated").write_text(json.dumps({
        "MYSQL_HOST": "2.2.2.2", "MYSQL_DATABASE": "b", "MYSQL_USER": "v",
    }), encoding="utf-8")
    resolved = mig._resolve_mysql_config(mig._parse_args([]), str(cfg))
    assert resolved["host"] == "1.1.1.1" and resolved["database"] == "a"


def test_resolve_config_missing_required_returns_none(tmp_path):
    """인자도 config.json 잔존 키도 없으면 None — main이 사용법 안내 후 exit 1."""
    cfg = tmp_path / "config.json"
    cfg.write_text("{}", encoding="utf-8")
    args = mig._parse_args([])
    assert mig._resolve_mysql_config(args, str(cfg)) is None


def test_main_without_connection_info_exits_with_usage(tmp_path, capsys):
    cfg = tmp_path / "config.json"
    cfg.write_text("{}", encoding="utf-8")
    with pytest.raises(SystemExit) as exc:
        mig.main([], db_path=str(tmp_path / "lucia.db"), config_path=str(cfg))
    assert exc.value.code == 1
    assert "--host" in capsys.readouterr().out
