# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/service.py 단위 테스트 — HTTP 계층 없이 함수만 직접 부른다(실 tmp SQLite).
# (라우트 배선은 tests/manager/test_manager_app.py가 덮는다)
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.memory import service as memory_service
@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACT_MAX_CHARS", 120)
    return DatabaseManager()


def test_list_facts_reports_state_and_visibility(db):
    db.insert_log("u", "a", "neutral")
    db.insert_log("u", "a", "neutral")
    db.apply_fact_patch({"add": [{"content": "창 안", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[2], watermark=2)
    db.update_memory_window_start(1)
    fid = db.insert_fact("직접", "profile")
    out = memory_service.list_facts()
    assert out["ok"] is True and out["enabled"] is True
    assert (out["count"], out["max"], out["window_start_log_id"], out["last_fact_log_id"]) == (2, 80, 1, 2)
    by_content = {f["content"]: f for f in out["facts"]}
    assert by_content["창 안"]["visible"] is False and by_content["창 안"]["sources"] == [2]
    assert by_content["직접"]["visible"] is True and by_content["직접"]["id"] == fid


def test_add_fact_sanitizes_and_rejects_bad_input(db):
    out = memory_service.add_fact("  사용자는\n 커피를  좋아한다 ", "preference")
    assert out["ok"] is True and isinstance(out["id"], int)
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"], f["origin"]) == ("사용자는 커피를 좋아한다", "preference", "user")
    assert memory_service.add_fact("   ", "other")["ok"] is False
    assert memory_service.add_fact("분류 폴백", "이상한값")["ok"] is True
    assert db.fetch_facts()[1]["category"] == "other"
    # 비문자열 content는 정제기가 거부한다(라우트가 str()로 뭉개지 않는다는 전제)
    for bad in (5, [1, 2], {"a": 1}):
        assert memory_service.add_fact(bad, "other")["ok"] is False
    assert len(db.fetch_facts()) == 2


def test_add_fact_strips_user_written_mark_and_reports_saved_content(db):
    out = memory_service.add_fact("[직접 작성] 사실", "other")
    assert out["ok"] is True and out["content"] == "사실"
    assert db.fetch_facts()[0]["content"] == "사실"
    out = memory_service.add_fact("가" * 300, "other")
    assert out["ok"] is True and len(out["content"]) == 120


def test_add_fact_rejects_when_cap_reached(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 1)
    assert memory_service.add_fact("하나", "other")["ok"] is True
    out = memory_service.add_fact("둘", "other")
    assert out["ok"] is False and "상한" in out["error"]
    # 값이 끼는 실패 문구는 error_i18n 템플릿(웹 memory.js tMsg) — error는 평범한 문자열
    assert out["error_i18n"] == {"tpl": "기억 상한({0}건)에 도달했습니다 — 먼저 정리하세요", "args": ["1"]}
    assert type(out["error"]) is str
    assert "error_i18n" not in memory_service.update_fact(1, category="zzz")    # 고정 문구는 원문으로 번역


def test_update_and_delete_fact(db):
    fid = memory_service.add_fact("원래", "other")["id"]
    out = memory_service.update_fact(fid, content="고침", category="event")
    assert out["ok"] is True and out["content"] == "고침"
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"]) == ("고침", "event")
    # 수정에서는 잘못된 분류를 폴백하지 않고 거부 — 기존 분류 유지
    assert memory_service.update_fact(fid, category="이상한값")["ok"] is False
    assert memory_service.update_fact(fid, category="")["ok"] is False
    assert db.fetch_facts()[0]["category"] == "event"
    out = memory_service.update_fact(fid, category="plan")
    assert out["ok"] is True and "content" not in out
    assert db.fetch_facts()[0]["category"] == "plan"
    out = memory_service.update_fact(fid, content="나" * 300)
    assert out["ok"] is True and len(out["content"]) == 120
    assert memory_service.update_fact(fid, content="   ")["ok"] is False
    assert memory_service.update_fact(fid)["ok"] is False                 # 바꿀 내용 없음
    assert memory_service.update_fact(999, content="x")["ok"] is False
    assert memory_service.delete_fact(fid)["ok"] is True
    assert memory_service.delete_fact(fid)["ok"] is False


def _seed_mixed(db):
    memory_service.add_fact("직접", "other")
    db.apply_fact_patch({"add": [{"content": "추출", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)


def test_clear_facts_extracted_scope_keeps_user(db):
    _seed_mixed(db)
    out = memory_service.clear_facts("extracted")
    assert out == {"ok": True, "deleted": 1, "error": None, "scope": "extracted"}
    assert [f["origin"] for f in db.fetch_facts()] == ["user"]


def test_clear_facts_user_scope_keeps_extracted(db):
    _seed_mixed(db)
    out = memory_service.clear_facts("user")
    assert out == {"ok": True, "deleted": 1, "error": None, "scope": "user"}
    assert [f["origin"] for f in db.fetch_facts()] == ["extracted"]


@pytest.mark.parametrize("scope", ["all", None, "", 3])
def test_clear_facts_rejects_invalid_scope_without_touching_db(db, scope):
    _seed_mixed(db)
    out = memory_service.clear_facts(scope)
    assert out["ok"] is False and out["deleted"] == 0 and out["scope"] == scope
    assert "extracted 또는 user" in out["error"]
    assert len(db.fetch_facts()) == 2


def test_failures_are_reported_not_raised(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    out = memory_service.list_facts()
    assert out["ok"] is False
    assert set(out) >= {"enabled", "count", "max", "window_start_log_id", "last_fact_log_id", "facts"}
    assert memory_service.add_fact("x", "other")["ok"] is False
    assert memory_service.update_fact(1, content="x")["ok"] is False
    assert memory_service.delete_fact(1)["ok"] is False
    assert memory_service.clear_facts("extracted")["ok"] is False


def test_list_facts_reports_unopenable_db(tmp_path, monkeypatch):
    # DB_PATH가 디렉터리면 connect()가 False — 예외 대신 문구로 보고
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path))
    out = memory_service.list_facts()
    assert out["ok"] is False and "열 수 없" in out["error"]
    assert (out["window_start_log_id"], out["last_fact_log_id"], out["facts"]) == (0, 0, [])


# ── 사용자 메모 ─────────────────────────────────────────────────────────────

def test_user_note_get_and_save_roundtrip(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_USER_NOTE_MAX_CHARS", 2000)
    out = memory_service.get_user_note()
    assert out == {"ok": True, "error": None, "note": "", "max_chars": 2000}
    out = memory_service.save_user_note("  고양이 이름은 복실이\r\n생일은 6월  ")
    assert out == {"ok": True, "error": None, "length": len("고양이 이름은 복실이\n생일은 6월")}
    assert db.fetch_user_note() == "고양이 이름은 복실이\n생일은 6월"
    assert memory_service.save_user_note("")["ok"] is True and db.fetch_user_note() == ""


def test_user_note_rejects_non_string_and_over_limit(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_USER_NOTE_MAX_CHARS", 10)
    assert memory_service.save_user_note(123)["ok"] is False
    assert memory_service.save_user_note(None)["ok"] is False
    out = memory_service.save_user_note("가" * 11)
    assert out["ok"] is False and "10" in out["error"]
    assert memory_service.save_user_note("가" * 10)["ok"] is True


def test_user_note_failures_are_reported(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert memory_service.get_user_note()["ok"] is False
    assert memory_service.save_user_note("x")["ok"] is False


def test_get_user_note_reports_unopenable_db(tmp_path, monkeypatch):
    # DB_PATH가 디렉터리면 connect()가 False — 예외 대신 문구로 보고(list_facts와 같은 방식)
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path))
    out = memory_service.get_user_note()
    assert out["ok"] is False and "열 수 없" in out["error"]
    assert (out["note"], out["max_chars"]) == ("", server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS)


def test_save_user_note_reports_db_layer_failure(db, monkeypatch):
    monkeypatch.setattr(DatabaseManager, "save_user_note", lambda self, t: False)
    out = memory_service.save_user_note("x")
    assert out["ok"] is False and out["error"] == "메모 저장 실패"


# ── 새 대화 시작(보고서 F3) — 관리 API(기억 탭)와 메인 서버 WS op new_conversation이 같은 함수를 쓴다 ──

def test_start_new_conversation_reports_the_new_session(db):
    db.insert_log("u", "a", "neutral")
    db.insert_log("u", "a", "neutral")
    out = memory_service.start_new_conversation()
    assert out == {"ok": True, "error": None, "session_id": 2, "created": True, "boundary_log_id": 2}
    assert memory_service.list_facts()["window_start_log_id"] == 0
    assert memory_service.start_new_conversation()["created"] is False            # 빈 세션은 재사용


def test_start_new_conversation_reports_failures(db, tmp_path, monkeypatch):
    monkeypatch.setattr(DatabaseManager, "start_new_conversation", lambda self: None)
    out = memory_service.start_new_conversation()
    assert (out["ok"] is False and out["boundary_log_id"] is None and out["error"]
            and out["session_id"] is None and out["created"] is False)
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path))      # 디렉터리 — 열 수 없다
    out = memory_service.start_new_conversation()
    assert out["ok"] is False and "열 수 없" in out["error"]
