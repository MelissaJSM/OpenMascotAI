# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/memory_service.py 단위 테스트 — HTTP 계층 없이 함수만 직접 부른다(실 tmp SQLite).
# (라우트 배선은 tests/manager/test_manager_app.py가 덮는다)
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.manager import memory_service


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


def test_add_fact_rejects_when_cap_reached(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 1)
    assert memory_service.add_fact("하나", "other")["ok"] is True
    out = memory_service.add_fact("둘", "other")
    assert out["ok"] is False and "상한" in out["error"]


def test_update_and_delete_fact(db):
    fid = memory_service.add_fact("원래", "other")["id"]
    assert memory_service.update_fact(fid, content="고침", category="event")["ok"] is True
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"]) == ("고침", "event")
    assert memory_service.update_fact(fid, content="   ")["ok"] is False
    assert memory_service.update_fact(fid)["ok"] is False                 # 바꿀 내용 없음
    assert memory_service.update_fact(999, content="x")["ok"] is False
    assert memory_service.delete_fact(fid)["ok"] is True
    assert memory_service.delete_fact(fid)["ok"] is False


def test_clear_facts_removes_everything_including_user(db):
    memory_service.add_fact("직접", "other")
    db.apply_fact_patch({"add": [{"content": "추출", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    out = memory_service.clear_facts()
    assert out == {"ok": True, "deleted": 2, "error": None}
    assert db.fetch_facts() == []


def test_failures_are_reported_not_raised(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert memory_service.list_facts()["ok"] is False
    assert memory_service.add_fact("x", "other")["ok"] is False
    assert memory_service.clear_facts()["ok"] is False
