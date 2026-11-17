# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/db_service.py 단위 테스트 — HTTP 계층 없이 함수만 직접 부른다.
# (라우트 배선은 tests/manager/test_manager_app.py가 따로 덮는다)
# ──────────────────────────────────────────────────────────────────────────────
import glob
import os
import re
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.manager import db_backup, db_service
from Core.db.sql_schema import ensure_schema


@pytest.fixture(autouse=True)
def _restore_server_config_globals():
    """import_db는 성공하면 server_config.reload()로 관리 서버 전역을 교체본 값으로 바꾼다(보고서 D6) —
    테스트 사이에 전역이 새지 않게 앞뒤로 스냅샷을 떠 되돌린다(_apply(snapshot())은 전역을 바꾸지 않는다)."""
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


class FakeDB:
    def __init__(self, ok=True):
        self.ok = ok
        self.closed = False

    def save_command(self):
        return self.ok

    def close(self):
        self.closed = True


def test_save_command_reports_outcome(monkeypatch):
    db = FakeDB(ok=True)
    monkeypatch.setattr("Core.db.sql.DatabaseManager", lambda: db)
    assert db_service.save_command() is True
    assert db.closed is True                      # 연결은 항상 닫는다

    monkeypatch.setattr("Core.db.sql.DatabaseManager", lambda: FakeDB(ok=False))
    assert db_service.save_command() is False

    def boom():
        raise RuntimeError("no db")

    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert db_service.save_command() is False     # 예외도 밖으로 새지 않는다


def test_fetch_helpers_are_removed():
    """설정 단일화(S3): '불러오기' 경로 소멸 — 설정 조회는 server_config 전역
    (GET /api/config)이 유일하다. fetch/FETCHERS는 더 이상 없어야 한다."""
    for name in ("fetch", "FETCHERS"):
        assert not hasattr(db_service, name), f"{name} 잔존"


def test_status_opens_real_db_and_reports_path(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    report = db_service.status()
    assert report == {"ok": True, "error": None, "path": str(tmp_path / "lucia.db")}


def test_status_wraps_errors(monkeypatch):
    class Boom:
        def connect(self):
            raise RuntimeError("refused")

        def close(self):
            pass

    monkeypatch.setattr("Core.db.sql.DatabaseManager", Boom)
    report = db_service.status()
    assert report["ok"] is False and "refused" in report["error"]
    assert report["path"] == server_config.DB_PATH


def test_clear_logs_delegates_to_delete_all_logs(monkeypatch):
    """대화 기록 모두 지우기: DatabaseManager.delete_all_logs 위임 — 성공 응답의 backup은 지우기 전 자동 백업 파일 이름(꺼져 있었으면 None)."""
    class FakeClear:
        called = 0
        last_backup = None                        # 자동 백업이 꺼져 있었다(DatabaseManager.last_backup — 지우기 전 백업 경로)

        def delete_all_logs(self):
            FakeClear.called += 1
            return True

    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeClear)
    assert db_service.clear_logs() == {"ok": True, "error": None, "tech": "", "backup": None}
    assert FakeClear.called == 1

    class FakeBackedUp(FakeClear):
        def delete_all_logs(self):
            self.last_backup = os.path.join("data", "backups", "lucia-auto-20261016-101500-clear-logs.db")
            return True

    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeBackedUp)
    assert db_service.clear_logs() == {"ok": True, "error": None, "tech": "",
                                       "backup": "lucia-auto-20261016-101500-clear-logs.db"}   # 경로가 아니라 파일 이름만


def test_finished_destructive_actions_are_never_reported_as_failed(monkeypatch):
    """지우기·되돌리기가 끝났으면 백업 이름을 못 읽어도 ok True(이름만 빠진다) — 6단계 최종 검토: 결과 응답에 백업 이름을 더한 뒤
    last_backup이 없는 객체에서 난 AttributeError가 except로 가서 끝난 작업을 "지우지 못했습니다"(ok False)로 알렸다."""
    import Core.runtime.server_config as server_config

    class NoAttr:                                 # last_backup 속성이 아예 없다
        def delete_all_logs(self):
            return True

        def reset_settings(self):
            return True

    monkeypatch.setattr("Core.db.sql.DatabaseManager", NoAttr)
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: True)
    assert db_service.clear_logs() == {"ok": True, "error": None, "tech": "", "backup": None}
    assert db_service.reset_settings() == {"ok": True, "error": None, "tech": "", "backup": None}

    class OddValue(NoAttr):                       # 이름으로 바꿀 수 없는 값
        last_backup = 42

    monkeypatch.setattr("Core.db.sql.DatabaseManager", OddValue)
    assert db_service.clear_logs()["ok"] is True and db_service.clear_logs()["backup"] is None


def test_clear_logs_reports_failure_and_swallows_errors(monkeypatch):
    class Refuse:
        def delete_all_logs(self):
            return False

    monkeypatch.setattr("Core.db.sql.DatabaseManager", Refuse)
    report = db_service.clear_logs()
    assert report["ok"] is False and report["error"]

    class Boom:
        def delete_all_logs(self):
            raise RuntimeError("locked")

    monkeypatch.setattr("Core.db.sql.DatabaseManager", Boom)
    report = db_service.clear_logs()
    assert report["ok"] is False and "locked" in report["tech"] and "locked" not in report["error"]
    assert report["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["RuntimeError", "locked"]}     # exc_tech 템플릿(tech_value)


def test_mysql_era_stub_functions_are_removed():
    """접속정보 검증·원격 테이블 등록 경로는 SQLite 전환으로 소멸했다."""
    for name in ("check_connection", "register_schema", "format_register_report"):
        assert not hasattr(db_service, name)


# ── export_snapshot / import_db (백업·복원) ──────────────────────

@pytest.fixture
def data_dir(tmp_path, monkeypatch):
    """DB_PATH를 tmp 안 data/lucia.db로 고정하고 data 폴더 경로를 돌려준다."""
    d = tmp_path / "data"
    d.mkdir()
    monkeypatch.setattr(server_config, "DB_PATH", str(d / "lucia.db"))
    return d


def _seed_current_db(rows):
    """현재 DB_PATH 위치에 실스키마 DB를 만들고 로그 행을 넣는다."""
    from Core.db.sql import DatabaseManager
    for user, assistant in rows:
        assert DatabaseManager().insert_log(user, assistant, "neutral") is not None


def _current_users():
    raw = sqlite3.connect(server_config.DB_PATH)
    try:
        return [r[0] for r in raw.execute("SELECT user FROM logs ORDER BY id")]
    finally:
        raw.close()


def _upload_bytes(tmp_path, rows=(), ddl=None):
    """업로드 파일 내용을 만든다 — ddl 지정 시 해당 문장만으로 (구버전/불량 흉내)."""
    src = tmp_path / "upload-src.db"
    conn = sqlite3.connect(src)
    if ddl is None:
        ensure_schema(conn)
        for user, assistant in rows:
            conn.execute("INSERT INTO logs (user, assistant) VALUES (?, ?)",
                         (user, assistant))
    else:
        for stmt in ddl:
            conn.execute(stmt)
    conn.commit()
    conn.close()
    return src.read_bytes()


def _leftover_tmps(data_dir):
    return glob.glob(str(data_dir / "*.tmp"))


def test_export_snapshot_creates_file(data_dir, monkeypatch):
    _seed_current_db([("u", "a")])
    result = db_service.export_snapshot()
    assert result["ok"] is True and result["error"] is None
    # 임시 파일은 같은 볼륨(data/) 안의 유니크 .tmp
    assert os.path.dirname(result["path"]) == str(data_dir)
    assert os.path.basename(result["path"]).startswith("lucia-export-")
    assert result["path"].endswith(".tmp")
    assert re.fullmatch(r"lucia-backup-\d{8}-\d{6}\.db", result["filename"])
    rows = sqlite3.connect(result["path"]).execute("SELECT user FROM logs").fetchall()
    assert rows == [("u",)]


def test_export_of_a_damaged_db_points_to_restore_instead_of_storage(data_dir):
    """손상돼 열리지 않는 DB의 백업 실패는 저장 공간·권한 안내가 아니라 예전 백업으로 되돌리기 안내 — 원문은 tech."""
    (data_dir / "lucia.db").write_bytes(b"this is not an sqlite database at all" * 50)
    result = db_service.export_snapshot()
    assert result["ok"] is False
    assert result["error"] == ("데이터 파일이 손상돼 백업 파일을 만들지 못했습니다 — 예전 백업 파일이 있으면 데이터 탭에서 "
                               "되돌리세요")
    assert result["tech"].startswith("DatabaseError")
    assert _leftover_tmps(data_dir) == []


def test_export_snapshot_failure_on_a_healthy_db_keeps_the_storage_advice(data_dir, monkeypatch):
    """연결은 되는데 스냅샷만 실패(쓰기 실패 등)하면 지금처럼 저장 공간·권한 안내."""
    _seed_current_db([("u", "a")])

    class NoSnapshot:
        def snapshot_to(self, dest):
            return False

    monkeypatch.setattr("Core.db.sql.DatabaseManager", NoSnapshot)
    monkeypatch.setattr("Core.db.sql._LAST_CONNECT_ERROR", None)
    monkeypatch.setattr("Core.db.sql._LAST_SNAPSHOT_ERROR", None)
    result = db_service.export_snapshot()
    assert result["error"] == "백업 파일을 만들지 못했습니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인하세요"
    assert result["tech"] == "snapshot_to failed"


def _backup_api_raises(monkeypatch, exc: Exception):
    """연결·스키마 확인은 정상이고 backup API만 exc를 내는 연결로 바꾼다 — 파일 머리는 멀쩡한데 깊은 쪽 페이지가 망가진 DB
    (손상)나 스냅샷 도중 디스크가 찬 경우를 흉내 낸다."""
    real_connect = sqlite3.connect

    class BackupFails(sqlite3.Connection):
        def backup(self, *args, **kwargs):
            raise exc

    monkeypatch.setattr(sqlite3, "connect", lambda *args, **kwargs: real_connect(*args, factory=BackupFails, **kwargs))


def test_export_of_a_db_damaged_past_its_header_points_to_restore(data_dir, monkeypatch):
    """파일 머리는 멀쩡해 연결은 되는데 스냅샷 도중 망가진 페이지를 만나도(DatabaseError 그 자체) 손상 안내 — 저장 공간·권한
    안내가 아니다. 원문은 tech."""
    _seed_current_db([("u", "a")])
    _backup_api_raises(monkeypatch, sqlite3.DatabaseError("database disk image is malformed"))
    result = db_service.export_snapshot()
    assert result["ok"] is False
    assert result["error"] == ("데이터 파일이 손상돼 백업 파일을 만들지 못했습니다 — 예전 백업 파일이 있으면 데이터 탭에서 "
                               "되돌리세요")
    assert result["tech"] == "DatabaseError: database disk image is malformed"
    assert _leftover_tmps(data_dir) == []


def test_export_snapshot_failure_that_is_not_damage_keeps_the_storage_advice_with_its_reason(data_dir, monkeypatch):
    """스냅샷 도중 실패라도 손상이 아니면(하위 OperationalError — 디스크 가득 등) 저장 공간·권한 안내 — 원문은 tech."""
    _seed_current_db([("u", "a")])
    _backup_api_raises(monkeypatch, sqlite3.OperationalError("database or disk is full"))
    result = db_service.export_snapshot()
    assert result["error"] == "백업 파일을 만들지 못했습니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인하세요"
    assert result["tech"] == "OperationalError: database or disk is full"
    assert _leftover_tmps(data_dir) == []


def test_export_without_db_returns_error(data_dir, monkeypatch):
    result = db_service.export_snapshot()
    assert result["ok"] is False and result["error"]
    assert result["path"] is None and result["filename"] is None
    assert _leftover_tmps(data_dir) == []


def test_import_rejects_non_sqlite(data_dir, tmp_path):
    _seed_current_db([("old", "o")])
    result = db_service.import_db(b"PK\x03\x04 definitely not a sqlite file")
    assert result["ok"] is False and result["error"]
    assert _current_users() == ["old"]          # 원본 무손상
    assert _leftover_tmps(data_dir) == []       # 임시 파일 정리


def test_import_rejects_missing_tables(data_dir, tmp_path):
    _seed_current_db([("old", "o")])
    bad = _upload_bytes(tmp_path, ddl=["CREATE TABLE misc (x INTEGER)"])
    result = db_service.import_db(bad)
    assert result["ok"] is False and result["error"]
    assert _current_users() == ["old"]
    assert _leftover_tmps(data_dir) == []
    # 검증은 백업보다 앞 — 거부된 업로드가 pre-restore 파일을 남기지 않는다
    assert glob.glob(str(data_dir / "lucia-pre-restore-*.db")) == []


def test_import_creates_pre_restore_backup(data_dir, tmp_path):
    _seed_current_db([("old", "o")])
    result = db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))
    assert result["ok"] is True
    backups = glob.glob(str(data_dir / "lucia-pre-restore-*.db"))
    assert len(backups) == 1
    rows = sqlite3.connect(backups[0]).execute("SELECT user FROM logs").fetchall()
    assert rows == [("old",)]                   # 백업엔 교체 전 내용


def test_import_replaces_atomically_and_cleans_wal(data_dir, tmp_path):
    _seed_current_db([("old", "o")])
    # 이전 DB 세대의 -wal/-shm 잔재 흉내 — 교체 후 남으면 안 된다
    (data_dir / "lucia.db-wal").write_bytes(b"stale wal")
    (data_dir / "lucia.db-shm").write_bytes(b"stale shm")

    result = db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))
    assert result["ok"] is True and result["error"] is None
    assert _current_users() == ["new"]          # 교체 후 새 내용 조회
    assert not (data_dir / "lucia.db-wal").exists()
    assert not (data_dir / "lucia.db-shm").exists()
    assert _leftover_tmps(data_dir) == []


def test_import_upgrades_old_schema(data_dir, tmp_path):
    """구버전 백업(빠진 컬럼)을 가져오면 ensure_schema가 보강한다."""
    old = _upload_bytes(tmp_path, ddl=[
        "CREATE TABLE logs (id INTEGER PRIMARY KEY AUTOINCREMENT, "
        "user TEXT NOT NULL, assistant TEXT NOT NULL)",
        "CREATE TABLE memoryState (id INTEGER PRIMARY KEY)",
        "CREATE TABLE serverSettings (id INTEGER PRIMARY KEY)",
        "INSERT INTO logs (user, assistant) VALUES ('legacy', 'row')",
    ])
    result = db_service.import_db(old)
    assert result["ok"] is True

    raw = sqlite3.connect(server_config.DB_PATH)
    log_cols = {r[1] for r in raw.execute("PRAGMA table_info(logs)")}
    assert {"emotion", "userTime", "assistantTime"} <= log_cols
    settings_cols = {r[1] for r in raw.execute("PRAGMA table_info(serverSettings)")}
    assert "llm_stock_mode" not in settings_cols   # 소멸 컬럼은 가져오기 후 ensure_schema가 DROP
    # 기본 행(id=1) 시드까지 수행된다
    assert raw.execute("SELECT COUNT(*) FROM serverSettings WHERE id=1").fetchone()[0] == 1
    assert raw.execute("SELECT user FROM logs").fetchall() == [("legacy",)]


def test_import_invalidates_cache(data_dir, tmp_path, monkeypatch):
    """import 후 같은 경로 connect 시 ensure_schema가 다시 돈다 (캐시 무효화)."""
    import Core.db.sql as sql_module
    from Core.db.sql import DatabaseManager

    calls = []
    real = sql_module.ensure_schema

    def counting(conn):
        calls.append(1)
        return real(conn)

    monkeypatch.setattr(sql_module, "ensure_schema", counting)

    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    assert len(calls) == 1

    assert db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))["ok"] is True
    assert db.connect() is True
    db.close()
    assert len(calls) == 2


def test_import_rejects_empty_upload(data_dir, tmp_path):
    """0바이트 업로드(빈 파일 선택 등)는 매직 헤더 단계에서 조기 거부된다."""
    _seed_current_db([("old", "o")])
    result = db_service.import_db(b"")
    assert result["ok"] is False and result["error"] == "이 파일은 OpenMascotAI 백업 파일이 아닙니다 — 백업으로 받은 파일을 고르세요"
    assert result["tech"] == "not a SQLite database file"
    assert _current_users() == ["old"]
    assert _leftover_tmps(data_dir) == []


def test_import_post_replace_failure_reports_ok_with_warning(data_dir, tmp_path, monkeypatch):
    """os.replace 성공 이후의 실패(스키마 보강 등)는 교체가 이미 끝난 상태 —
    ok:true + warning으로 보고하고, 캐시 무효화는 그래도 반드시 수행된다."""
    import Core.db.sql as sql_module

    _seed_current_db([("old", "o")])
    upload = _upload_bytes(tmp_path, rows=[("new", "n")])  # 패치 전에 생성

    def boom(conn):
        raise sqlite3.OperationalError("disk I/O error")

    monkeypatch.setattr("Core.db.sql_schema.ensure_schema", boom)
    result = db_service.import_db(upload)

    assert result["ok"] is True and result["error"] is None
    assert result["warning"] and "데이터 정리가 덜 됐습니다" in result["warning"]
    assert result["backup"]                     # pre-restore 백업은 이미 만들어졌다
    assert _current_users() == ["new"]          # 교체 자체는 완료된 상태
    # 캐시 무효화는 finally로 보장 — 다음 connect가 ensure_schema를 재시도한다
    assert os.path.abspath(server_config.DB_PATH) not in sql_module._SCHEMA_ENSURED
    assert _leftover_tmps(data_dir) == []


def test_import_reports_busy_db_on_permission_error(data_dir, tmp_path, monkeypatch):
    """Windows: 다른 프로세스가 DB를 열고 있으면 os.replace가 PermissionError —
    한국어 안내로 감싸고 원본은 무손상이어야 한다."""
    _seed_current_db([("old", "o")])

    def busy(src, dst):
        raise PermissionError("in use")

    monkeypatch.setattr(db_backup.os, "replace", busy)
    result = db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))
    assert result["ok"] is False and "다른 프로그램이 쓰고 있습니다" in result["error"]
    assert result["tech"].startswith("PermissionError")
    assert result["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["PermissionError", "in use"]}
    assert _current_users() == ["old"]
    assert _leftover_tmps(data_dir) == []


def test_import_unexpected_failure_before_swap_keeps_data_and_says_what_to_do(data_dir, tmp_path, monkeypatch):
    """교체 전의 예상 밖 실패(임시 파일을 못 씀 등)는 쉬운 말 + 다음 할 일, 원문은 tech(exc_tech)·tech_i18n — 원본 무손상."""
    _seed_current_db([("old", "o")])
    upload = _upload_bytes(tmp_path, rows=[("new", "n")])

    def no_space(upload_bytes, tmp_path):
        raise OSError(28, "No space left on device")

    monkeypatch.setattr(db_backup, "_validate_upload", no_space)
    result = db_service.import_db(upload)
    assert result["ok"] is False
    assert result["error"] == ("되돌리지 못했지만 지금 데이터는 그대로입니다 — 저장 공간과 서버 폴더의 쓰기 권한을 확인한 뒤 "
                               "다시 시도하세요")
    assert result["tech"] == "OSError: [Errno 28] No space left on device"
    assert result["tech_i18n"]["tpl"] == "{0}: {1}"
    assert _current_users() == ["old"]
    assert _leftover_tmps(data_dir) == []


def test_import_aborts_when_pre_restore_backup_fails(data_dir, tmp_path, monkeypatch):
    """자동 백업이 스냅샷도, 파일 그대로 복사도 실패하면 교체하지 않는다 — 안전 우선. 사유는 저장 공간·권한, 원문은 tech."""
    _seed_current_db([("old", "o")])
    upload = _upload_bytes(tmp_path, rows=[("new", "n")])

    class NoSnapshot:
        def snapshot_to(self, dest):
            return False

    def no_space(src, dst, *args, **kwargs):
        raise OSError(28, "No space left on device")

    monkeypatch.setattr("Core.db.sql.DatabaseManager", NoSnapshot)
    monkeypatch.setattr(db_backup.shutil, "copy2", no_space)
    result = db_service.import_db(upload)
    assert result["ok"] is False and "지금 데이터를 먼저 따로 저장하지 못해" in result["error"]
    assert result["tech"] == "OSError: [Errno 28] No space left on device"
    assert _current_users() == ["old"]
    assert _leftover_tmps(data_dir) == []
    assert glob.glob(str(data_dir / "lucia-pre-restore-*")) == []      # 반쯤 만든 사본도 남기지 않는다


def test_import_over_a_damaged_db_keeps_a_raw_copy_and_restores(data_dir, tmp_path):
    """지금 DB가 손상돼 스냅샷(backup API)이 열지 못해도 되돌리기는 된다 — 복원 전 백업은 파일을 그대로 복사해 둔다.
    까닭은 tech에(언어 없는 원문)."""
    broken = b"this is not an sqlite database at all" * 50
    (data_dir / "lucia.db").write_bytes(broken)
    result = db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))
    assert result["ok"] is True and result["error"] is None
    assert result["backup"].startswith("lucia-pre-restore-")
    assert (data_dir / result["backup"]).read_bytes() == broken           # 손상된 지금 데이터를 그대로 보관
    assert result["tech"].startswith("pre-restore snapshot failed; raw copy kept") and "DatabaseError" in result["tech"]
    assert _current_users() == ["new"]
    assert _leftover_tmps(data_dir) == []


def test_raw_copy_takes_the_wal_and_shm_along(tmp_path):
    """파일 그대로 복사는 -wal·-shm이 남아 있으면 SQLite가 짝으로 찾는 이름(사본-wal·사본-shm)으로 함께 복사한다.
    (손상 DB를 열다 실패한 연결을 닫을 때 SQLite가 -wal을 지우므로 손상 DB에서는 대개 이미 없다 — 있으면 남긴다.)"""
    src = tmp_path / "lucia.db"
    src.write_bytes(b"main")
    (tmp_path / "lucia.db-wal").write_bytes(b"wal")
    dest = tmp_path / "copy.db"
    db_backup._raw_copy(str(src), str(dest))
    assert dest.read_bytes() == b"main" and (tmp_path / "copy.db-wal").read_bytes() == b"wal"
    assert not (tmp_path / "copy.db-shm").exists()


def _upload_with_context(tmp_path, context: int) -> bytes:
    """serverSettings.context_length만 기본값과 다른 업로드 DB — 복원 뒤 전역 반영 확인용."""
    src = tmp_path / "upload-ctx.db"
    conn = sqlite3.connect(src)
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET context_length = ? WHERE id = 1", (context,))
    conn.commit()
    conn.close()
    return src.read_bytes()


def test_import_reloads_settings_into_manager_globals(data_dir, tmp_path):
    """복원 성공 뒤 관리 서버 전역 설정을 교체본으로 다시 읽는다 — 안 그러면 다음 [시작]의 llama-server 인자가
    복원 전 설정으로 만들어지고 메인 프로세스는 복원된 DB를 읽어 어긋난다(보고서 D6)."""
    _seed_current_db([("old", "o")])
    assert server_config.LLM.CONTEXT != 7777
    result = db_service.import_db(_upload_with_context(tmp_path, 7777))
    assert result["ok"] is True and result["warning"] is None
    assert server_config.LLM.CONTEXT == 7777


def test_import_skips_reload_when_rejected(data_dir, monkeypatch):
    """교체 전에 거부된 복원은 설정을 다시 읽지 않는다 — DB가 그대로이므로."""
    reloads = []
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: reloads.append(1) or True)
    _seed_current_db([("old", "o")])
    assert db_service.import_db(b"not a sqlite file")["ok"] is False
    assert reloads == []


def test_import_reports_warning_when_reload_fails(data_dir, tmp_path, monkeypatch):
    """교체는 끝났는데 설정을 다시 읽지 못하면 ok는 유지하고 경고로 알린다(다른 교체 후 단계와 같은 규칙)."""
    _seed_current_db([("old", "o")])
    upload = _upload_bytes(tmp_path, rows=[("new", "n")])
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: False)
    result = db_service.import_db(upload)
    assert result["ok"] is True and _current_users() == ["new"]
    assert result["warning"] and "설정을 다시 읽지 못했습니다" in result["warning"]
    assert result["warning_i18n"] is not None


# ── DB 브라우저 (browse_*) ───────────────────────────────────────

@pytest.fixture
def browse_db(data_dir):
    """실스키마 DB + 로그 3행 — browse_* 테스트 공용 시드."""
    _seed_current_db([("u1", "a1"), ("u2", "a2"), ("u3", "a3")])
    return data_dir


def test_browse_tables_lists_user_tables_with_counts(browse_db):
    out = db_service.browse_tables()
    assert out["ok"] is True and out["error"] is None
    by_name = {t["name"]: t["rows"] for t in out["tables"]}
    assert by_name["logs"] == 3
    assert by_name["serverSettings"] == 1       # ensure_schema 시드 행
    assert by_name["memoryState"] == 1
    # sqlite 내부 테이블(sqlite_sequence 등)은 목록에서 제외된다
    assert not any(n.startswith("sqlite_") for n in by_name)


def test_browse_rows_returns_columns_meta_and_pk_desc(browse_db):
    out = db_service.browse_rows("logs", limit=2, offset=0)
    assert out["ok"] is True and out["total"] == 3
    cols = {c["name"]: c["pk"] for c in out["columns"]}
    assert cols["id"] == 1 and cols["user"] == 0    # PRAGMA table_info의 (name, pk)
    names = [c["name"] for c in out["columns"]]
    user_idx = names.index("user")
    # 정렬은 PK DESC(최신 우선) + limit 준수
    assert [r[user_idx] for r in out["rows"]] == ["u3", "u2"]


def test_browse_rows_pagination_boundary(browse_db):
    out = db_service.browse_rows("logs", limit=2, offset=2)
    names = [c["name"] for c in out["columns"]]
    assert [r[names.index("user")] for r in out["rows"]] == ["u1"]
    assert out["total"] == 3
    # 범위 밖 offset은 빈 페이지 — 오류가 아니다
    out = db_service.browse_rows("logs", limit=50, offset=10)
    assert out["ok"] is True and out["rows"] == [] and out["total"] == 3


def test_browse_rows_rejects_unknown_table(browse_db):
    out = db_service.browse_rows('logs"; DROP TABLE logs;--')
    assert out["ok"] is False and out["error"]
    assert out["error_i18n"] == {"tpl": "존재하지 않는 테이블입니다: {0}", "args": ['logs"; DROP TABLE logs;--']}
    assert _current_users() == ["u1", "u2", "u3"]   # 무손상


def test_browse_update_roundtrips_korean_and_quotes(browse_db):
    value = "한글 \"따옴표\" '홑따옴표' ; DROP -- 값"
    out = db_service.browse_update("logs", 1, "user", value)
    assert out == {"ok": True, "error": None, "hint": None}
    assert _current_users()[0] == value             # ? 바인딩 왕복


def test_browse_update_rejects_pk_column(browse_db):
    out = db_service.browse_update("logs", 1, "id", 999)
    assert out["ok"] is False and "PK" in out["error"]
    assert _current_users() == ["u1", "u2", "u3"]


def test_browse_update_rejects_unknown_identifiers(browse_db):
    assert db_service.browse_update("nope", 1, "user", "x")["ok"] is False
    out = db_service.browse_update("logs", 1, 'user"; --', "x")
    assert out["ok"] is False and out["error"]
    assert _current_users() == ["u1", "u2", "u3"]


def test_browse_update_missing_row_reports_error(browse_db):
    out = db_service.browse_update("logs", 999, "user", "x")
    assert out["ok"] is False and out["error"]


def test_browse_update_serversettings_reloads_and_hints(browse_db, monkeypatch):
    reloads = []
    monkeypatch.setattr(server_config, "reload",
                        lambda *a, **kw: reloads.append(1) or True)
    out = db_service.browse_update("serverSettings", 1, "character_name", "루시아")
    assert out["ok"] is True and reloads == [1]
    assert out["hint"] == "서버를 다시 시작하면 반영됩니다"      # 용어 사전의 '서버'(예전 '메인 서버는 재시작 시 …')
    raw = sqlite3.connect(server_config.DB_PATH)
    try:
        assert raw.execute("SELECT character_name FROM serverSettings "
                           "WHERE id = 1").fetchone()[0] == "루시아"
    finally:
        raw.close()


def _settings_cell(column: str):
    """serverSettings(id=1)의 한 칸을 원시 sqlite3로 읽는다 — (값, SQLite 저장 형)."""
    raw = sqlite3.connect(server_config.DB_PATH)
    try:
        return raw.execute(f"SELECT {column}, typeof({column}) FROM serverSettings "
                           "WHERE id = 1").fetchone()
    finally:
        raw.close()


@pytest.mark.parametrize("column,bad", [
    ("cpu_threads", ""), ("cpu_threads", "abc"), ("tts_port", "12abc"),
    ("llm_temperature", "warm"), ("observe_temperature", "1e999"),
])
def test_browse_update_rejects_non_number_in_numeric_settings_cell(browse_db, monkeypatch, column, bad):
    """숫자 칸에 숫자로 해석되지 않는 값은 커밋 전에 거부·롤백한다 — DB 값이 그대로이고 reload도 부르지 않는다
    (보고서 D5: 커밋 뒤에 검증하던 탓에 깨진 값이 DB에 남아 다음 기동의 설정 적용을 깨뜨렸다)."""
    reloads = []
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: reloads.append(1) or True)
    before = _settings_cell(column)

    out = db_service.browse_update("serverSettings", 1, column, bad)

    assert out["ok"] is False and out["hint"] is None
    assert out["error_i18n"] == {"tpl": "{0} 칸에는 숫자만 저장할 수 있습니다", "args": [column]}
    assert column in out["error"]
    assert _settings_cell(column) == before          # 롤백 — 커밋되지 않았다
    assert reloads == []


def test_browse_update_accepts_numeric_text_in_numeric_settings_cell(browse_db, monkeypatch):
    """웹 그리드는 값을 문자열로 보낸다 — 숫자 문자열은 SQLite가 숫자로 담으므로 통과하고 성공 뒤에 reload한다."""
    reloads = []
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: reloads.append(1) or True)

    assert db_service.browse_update("serverSettings", 1, "cpu_threads", "6")["ok"] is True
    assert db_service.browse_update("serverSettings", 1, "llm_temperature", "0.65")["ok"] is True

    assert _settings_cell("cpu_threads") == (6, "integer")
    assert _settings_cell("llm_temperature") == (0.65, "real")
    assert reloads == [1, 1]


def test_browse_update_non_serversettings_skips_reload(browse_db, monkeypatch):
    reloads = []
    monkeypatch.setattr(server_config, "reload",
                        lambda *a, **kw: reloads.append(1) or True)
    out = db_service.browse_update("logs", 1, "user", "x")
    assert out["ok"] is True and out["hint"] is None
    assert reloads == []


def test_browse_update_speaker_profile_hints_restart(browse_db):
    """speakerProfile 편집도 serverSettings와 같은 재시작 안내를 받는다."""
    out = db_service.browse_update("speakerProfile", 1, "profile", "{}")
    assert out["ok"] is True
    assert out["hint"] == "서버를 다시 시작하면 반영됩니다"


def test_browse_delete_row_whitelists_logs_only(browse_db):
    out = db_service.browse_delete_row("logs", 2)
    assert out == {"ok": True, "error": None}
    assert _current_users() == ["u1", "u3"]

    # 데이터 탭 '초기화' 카드의 실제 버튼 이름(탭별 기본 화면 5d)
    out = db_service.browse_delete_row("serverSettings", 1)
    assert out["ok"] is False and "'초기화' 카드의 [서버 설정 처음으로]" in out["error"]
    out = db_service.browse_delete_row("memoryState", 1)
    assert out["ok"] is False and "'초기화' 카드의 [대화 기록 모두 지우기]" in out["error"]
    out = db_service.browse_delete_row("memoryFacts", 1)
    assert out["ok"] is False and "기억 탭의 '기억 목록'" in out["error"]   # 카드 이름(탭별 기본 화면 5c)
    out = db_service.browse_delete_row("sessions", 1)
    assert out["ok"] is False and "기억 탭의 '대화 목록'" in out["error"]
    out = db_service.browse_delete_row("characterProfiles", 1)
    assert out["ok"] is False and "캐릭터 탭의 '저장해 둔 캐릭터(프로필)'" in out["error"]
    out = db_service.browse_delete_row("unknown", 1)
    assert out["ok"] is False and out["error"]


def test_browse_delete_row_missing_pk_reports_error(browse_db):
    out = db_service.browse_delete_row("logs", 999)
    assert out["ok"] is False and out["error"]
    assert _current_users() == ["u1", "u2", "u3"]


def test_browse_functions_swallow_errors(monkeypatch):
    """DB 계층 예외도 500이 아니라 {ok:false, error} 리포트로 (기존 관례)."""
    def boom():
        raise RuntimeError("no db")

    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert db_service.browse_tables()["ok"] is False
    assert db_service.browse_rows("logs")["ok"] is False
    assert db_service.browse_update("logs", 1, "user", "x")["ok"] is False
    assert db_service.browse_delete_row("logs", 1)["ok"] is False


def test_reset_settings_delegates_and_reloads(monkeypatch):
    """설정 초기화: DatabaseManager.reset_settings 위임 + 성공 시 server_config.reload."""
    import Core.runtime.server_config as server_config

    class FakeReset:
        called = 0
        last_backup = None                        # 자동 백업이 꺼져 있었다 — 성공 응답의 backup은 None

        def reset_settings(self):
            FakeReset.called += 1
            return True

    reloads = []
    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeReset)
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: reloads.append(1) or True)
    assert db_service.reset_settings() == {"ok": True, "error": None, "tech": "", "backup": None}
    assert FakeReset.called == 1
    assert reloads == [1]

    class FakeBackedUp(FakeReset):
        def reset_settings(self):
            self.last_backup = os.path.join("data", "backups", "x.db")
            return True

    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeBackedUp)
    assert db_service.reset_settings() == {"ok": True, "error": None, "tech": "", "backup": "x.db"}   # 되돌리기 전 백업 파일 이름
    assert reloads == [1, 1]


def test_reset_settings_failure_skips_reload(monkeypatch):
    """초기화 실패 시 reload를 부르지 않고 ok=False 리포트."""
    import Core.runtime.server_config as server_config

    class Refuse:
        def reset_settings(self):
            return False

    reloads = []
    monkeypatch.setattr("Core.db.sql.DatabaseManager", Refuse)
    monkeypatch.setattr(server_config, "reload", lambda *a, **kw: reloads.append(1))
    report = db_service.reset_settings()
    assert report["ok"] is False and report["error"]
    assert reloads == []


# ── 교체하지 못한 되돌리기는 되돌리기 전 사본을 남기지 않는다(점검 2026-11-17 S-18) ──────────
def test_import_that_could_not_swap_leaves_no_pre_restore_copy(data_dir, tmp_path, monkeypatch):
    """되돌리기 전 사본(lucia-pre-restore-*.db)을 만든 뒤 교체에 실패하면(다른 프로그램이 파일을 잡고 있음) 지금 데이터가 그대로라
    그 사본은 쓸 데가 없다 — 실패 응답은 사본 이름을 화면에 보이지 않아 대화가 든 사본이 모르게 남았다. 이제 그 자리에서 지운다."""
    _seed_current_db([("old", "o")])
    made = []
    real = db_backup._pre_restore_backup

    def spying(db_path, data_dir_):
        out = real(db_path, data_dir_)
        made.append(out[1])
        return out

    def busy(src, dst):
        raise PermissionError("in use")

    monkeypatch.setattr(db_backup, "_pre_restore_backup", spying)
    monkeypatch.setattr(db_backup.os, "replace", busy)
    result = db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))
    assert result["ok"] is False and result["backup"] is None
    assert made and made[0].startswith("lucia-pre-restore-")           # 사본은 실제로 만들어졌었다
    assert glob.glob(str(data_dir / "lucia-pre-restore-*")) == []
    assert _current_users() == ["old"]


def test_import_that_fails_unexpectedly_at_the_swap_leaves_no_pre_restore_copy(data_dir, tmp_path, monkeypatch):
    """교체 단계의 그 밖의 실패(저장 장치 오류 등)도 같다 — 지금 데이터는 그대로, 사본은 남기지 않는다."""
    _seed_current_db([("old", "o")])

    def broken(src, dst):
        raise OSError(5, "Input/output error")

    monkeypatch.setattr(db_backup, "_replace_db", broken)
    result = db_service.import_db(_upload_bytes(tmp_path, rows=[("new", "n")]))
    assert result["ok"] is False and result["backup"] is None
    assert glob.glob(str(data_dir / "lucia-pre-restore-*")) == []
    assert _current_users() == ["old"]
