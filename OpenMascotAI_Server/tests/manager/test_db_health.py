# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_db_health.py
# DB 열기 실패 알림(조사 A2 #16): 연결·설정 읽기 실패를 print·조용한 기본값으로만 두지 않고 사유를 남겨
# 관리 패널 상태(/api/state.db_error)에 싣는다. 내보내기·가져오기 임시 파일은 패널 기동 때 정리한다.
# DB_PATH는 tests/conftest.py가 tmp로 격리한다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import time

import pytest

import Core.runtime.server_config as server_config
from Core.db import sql
from Core.db.sql import DatabaseManager
from Core.manager import db_backup, db_service
from Core.runtime.ui_text import ui_str


@pytest.fixture
def keep_config():
    """reload()가 바꾼 설정 전역과 읽기 실패 기록을 테스트 뒤 되돌린다 — 실 DB를 다시 읽지 않는다."""
    snap = server_config.snapshot()
    err, loaded = server_config.last_load_error(), server_config.ever_loaded()
    yield
    server_config._apply(snap)
    server_config._LOAD_ERROR, server_config._EVER_LOADED = err, loaded


def _broken_db(tmp_path, monkeypatch):
    path = tmp_path / "data" / "lucia.db"
    path.parent.mkdir(parents=True)
    path.write_bytes(b"this is not an sqlite database at all" * 50)
    monkeypatch.setattr(server_config, "DB_PATH", str(path))
    return path


def test_connect_failure_reason_is_recorded_and_cleared(tmp_path, monkeypatch):
    _broken_db(tmp_path, monkeypatch)
    assert DatabaseManager().connect() is False
    reason = sql.last_connect_error()
    assert reason and "not a database" in reason
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "ok" / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    assert sql.last_connect_error() is None


def test_settings_read_failure_reason_is_recorded(tmp_path, monkeypatch, keep_config):
    """설정 읽기 실패는 예전처럼 기본값을 유지하되(S1 계약), 사유를 남긴다 — "설정이 초기화됐다"로만 보이지 않게."""
    _broken_db(tmp_path, monkeypatch)
    assert server_config.reload() is False
    assert "not a database" in (server_config.last_load_error() or "")
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "missing" / "lucia.db"))
    assert server_config.reload() is False
    assert server_config.last_load_error() is None          # 첫 실행 전(파일 없음)은 실패가 아니다


def test_db_problem_reports_reason_for_panel_state(tmp_path, monkeypatch, keep_config):
    _broken_db(tmp_path, monkeypatch)
    problem = db_service.db_problem()
    assert problem.message == ("데이터 파일을 열지 못했습니다 — 손상됐을 수 있습니다. 백업 파일이 있으면 데이터 탭에서 "
                               "되돌리세요")                         # 쉬운 말 + 할 일 — /api/state.db_error
    assert "not a database" in problem.tech                           # 원문 — /api/state.db_error_tech('▸ 자세히')


def test_db_problem_none_for_healthy_or_missing_db(tmp_path, monkeypatch, keep_config):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "fresh" / "lucia.db"))
    assert db_service.db_problem() is None                   # 첫 실행 전
    assert not os.path.exists(server_config.DB_PATH)          # 상태 확인이 DB를 만들지 않는다
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    server_config.reload()
    assert db_service.db_problem() is None


def test_db_problem_reports_settings_read_failure_when_connect_works(tmp_path, monkeypatch, keep_config):
    """연결은 되는데 설정 읽기만 실패 — 한 번도 못 읽었으면 "기본값으로 동작 중", 앞서 읽은 적이 있으면 "이전 값 유지"(상황별 문구)."""
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "x" / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    monkeypatch.setattr(server_config, "last_load_error", lambda: "no such table: serverSettings")
    monkeypatch.setattr(server_config, "_EVER_LOADED", False)
    assert db_service.db_problem() == (ui_str("저장된 설정을 읽지 못해 기본값으로 동작하고 있습니다"),
                                       "no such table: serverSettings")
    monkeypatch.setattr(server_config, "_EVER_LOADED", True)
    assert db_service.db_problem().message == "설정을 다시 읽지 못해 앞서 읽은 값으로 동작하고 있습니다"


def test_ever_loaded_tracks_a_successful_read(tmp_path, monkeypatch, keep_config):
    monkeypatch.setattr(server_config, "_EVER_LOADED", False)
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "y" / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    assert server_config.ever_loaded() is False
    assert server_config.reload() is True
    assert server_config.ever_loaded() is True
    _broken_db(tmp_path, monkeypatch)
    assert server_config.reload() is False and server_config.ever_loaded() is True


def test_stale_export_and_import_temp_files_are_cleaned(tmp_path, monkeypatch):
    """패널이 꺼지며 남긴 내보내기·가져오기 임시 파일(대화가 든 DB 사본)을 기동 때 지운다 — 막 만든 것은 남긴다."""
    data = tmp_path / "data"
    data.mkdir()
    monkeypatch.setattr(server_config, "DB_PATH", str(data / "lucia.db"))
    old = time.time() - 3600
    names = ["lucia-export-aaa.tmp", "lucia-import-bbb.tmp"]
    for name in names:
        (data / name).write_bytes(b"db")
        os.utime(data / name, (old, old))
    (data / "lucia-export-fresh.tmp").write_bytes(b"in flight")       # 다른 요청이 지금 쓰는 중일 수 있다
    (data / "lucia.db").write_bytes(b"")
    (data / "notes.tmp").write_bytes(b"keep")
    os.utime(data / "notes.tmp", (old, old))

    removed = db_backup.cleanup_stale_temp_files()

    assert sorted(removed) == sorted(names)
    assert sorted(os.listdir(data)) == ["lucia-export-fresh.tmp", "lucia.db", "notes.tmp"]
