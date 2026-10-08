# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_session_service.py
# Core/memory/session_service — 제목 규칙(자동 24자·손 1~40자)과 세션 서비스(목록·새로·전환·이름·삭제). HTTP 계층 없이 함수만
# 실 tmp SQLite로 부른다(라우트는 tests/manager/test_routes_sessions.py, WS는 tests/server/test_ws_sessions.py).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.memory import session_service


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    return DatabaseManager()


def test_auto_title_rules():
    assert session_service.auto_title("  오늘\n뭐 먹지?   라면  ") == "오늘 뭐 먹지? 라면"
    assert session_service.auto_title("가" * 40) == "가" * session_service.TITLE_AUTO_CHARS
    assert session_service.auto_title("   ") == "" and session_service.auto_title(None) == ""
    assert session_service.auto_title("안녕\x00하세요\x7f") == "안녕하세요"        # 제어 문자는 지운다


def test_clean_title_rules():
    assert session_service.clean_title(" 제목\n둘째 줄 ") == "제목 둘째 줄"
    assert session_service.clean_title("") is None and session_service.clean_title("   ") is None
    assert session_service.clean_title("가" * 41) is None and session_service.clean_title("가" * 40) == "가" * 40
    assert session_service.clean_title(5) is None
    assert session_service.clean_title("a\x00b\x7fc") == "abc"          # 제어 문자는 지운다(탭·줄바꿈은 위처럼 공백으로 접힌다)


def test_list_new_switch_rename_delete_roundtrip(db):
    out = session_service.list_sessions()
    assert out["ok"] is True and out["current_session_id"] == 1 and [s["id"] for s in out["sessions"]] == [1]
    assert session_service.new_session() == {"ok": True, "error": None, "session_id": 1, "created": False,
                                             "boundary_log_id": 0}
    db.insert_log("u", "a", "neutral", title_hint=session_service.auto_title("첫 말"))
    out = session_service.new_session()
    assert out["ok"] is True and out["session_id"] == 2 and out["created"] is True
    assert session_service.switch_session(1) == {"ok": True, "error": None, "session_id": 1}
    assert session_service.rename_session(2, " 새 이름 ") == {"ok": True, "error": None, "title": "새 이름"}
    assert [s["title"] for s in session_service.list_sessions()["sessions"]] == ["새 이름", "첫 말"]
    out = session_service.delete_session(2)
    assert out == {"ok": True, "error": None, "current_session_id": 1, "deleted_logs": 0, "deleted_facts": 0}
    assert [s["id"] for s in session_service.list_sessions()["sessions"]] == [1]


@pytest.mark.parametrize("bad", [None, "", "x", 0, -1, True, 2.5, 2**63])
def test_bad_session_ids_are_rejected_without_touching_db(db, bad):
    assert session_service.switch_session(bad)["ok"] is False
    assert session_service.rename_session(bad, "t")["ok"] is False
    assert session_service.delete_session(bad)["ok"] is False
    assert db.fetch_memory_state()["current_session_id"] == 1
    # id 검증이 거절해야 한다 — 2**63은 SQLite 바인딩의 OverflowError까지 가면 ok=False여도 날 예외 문구가 샌다
    assert "올바르지" in session_service.switch_session(bad)["error"]


def test_missing_session_and_bad_title_are_reported(db):
    out = session_service.switch_session(999)
    assert out["ok"] is False and "999" in out["error"] and out["error_i18n"]["args"] == ["999"]
    assert session_service.rename_session(1, "   ")["ok"] is False
    assert session_service.rename_session(1, "가" * 41)["ok"] is False
    assert session_service.delete_session(999)["ok"] is False


def test_failures_are_reported_not_raised(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert session_service.list_sessions()["ok"] is False
    assert session_service.new_session()["ok"] is False
    assert session_service.switch_session(1)["ok"] is False
    assert session_service.rename_session(1, "t")["ok"] is False
    assert session_service.delete_session(1)["ok"] is False


def test_unopenable_db_is_reported(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path))        # 디렉터리 — 열 수 없다
    out = session_service.list_sessions()
    assert out["ok"] is False and "열 수 없" in out["error"] and out["sessions"] == []
    assert session_service.new_session()["ok"] is False


def test_missing_id_on_rename_and_db_layer_none_paths(db, monkeypatch):
    out = session_service.rename_session(999, "t")
    assert out["ok"] is False and out["title"] is None and "999" in out["error"]
    monkeypatch.setattr(DatabaseManager, "delete_session", lambda self, sid: None)
    out = session_service.delete_session(1)
    assert out["ok"] is False and "지우지 못했" in out["error"] and out["current_session_id"] is None
    monkeypatch.setattr(DatabaseManager, "list_sessions", lambda self: None)
    out = session_service.list_sessions()
    assert out["ok"] is False and "읽지 못했" in out["error"] and out["sessions"] == []
