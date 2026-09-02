# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_memory.py
# memoryFacts·memoryFactSources 스키마 + MemoryFactsMixin(실SQLite 왕복) + 로그 삭제 cascade.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.db.sql_schema import ensure_schema


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _raw(db):
    db.connect(); db.close()
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn


# ── 스키마 ───────────────────────────────────────────────────────────────────

def test_schema_has_fact_tables_and_unique_source_index(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    tables = {r[0] for r in conn.execute("SELECT name FROM sqlite_master WHERE type='table'")}
    assert {"memoryFacts", "memoryFactSources"} <= tables
    cols = {r[1] for r in conn.execute("PRAGMA table_info(memoryState)")}
    assert "last_fact_log_id" in cols
    conn.execute("INSERT INTO memoryFactSources (fact_id, log_id) VALUES (1, 1)")
    with pytest.raises(sqlite3.IntegrityError):
        conn.execute("INSERT INTO memoryFactSources (fact_id, log_id) VALUES (1, 1)")
    assert ensure_schema(conn)["created"] == []          # 멱등


def test_memory_state_seed_has_fact_watermark(db):
    assert db.fetch_memory_state()["last_fact_log_id"] == 0


# ── MemoryFactsMixin ─────────────────────────────────────────────────────────

def test_fetch_logs_for_extraction_includes_background_rows_and_respects_limit(db):
    db.insert_log("u1", "a1", "neutral")
    db.insert_log("System:BackgroundEvent", "선제 발화", "neutral")
    db.insert_log("u3", "", "neutral")                    # 응답 없는 행은 제외
    db.insert_log("u4", "a4", "neutral")
    rows = db.fetch_logs_for_extraction(0, 2)
    assert [r["id"] for r in rows] == [1, 2]
    assert set(rows[0]) == {"id", "user", "assistant", "userTime"}
    assert [r["id"] for r in db.fetch_logs_for_extraction(2, 10)] == [4]


def test_apply_fact_patch_adds_updates_deletes_and_advances_watermark(db):
    ok = db.apply_fact_patch({"add": [{"content": "사용자는 서울에 산다", "category": "profile"},
                                     {"content": "고양이 모카를 키운다", "category": "relationship"}],
                              "update": [], "delete": []}, source_log_ids=[3, 4], watermark=4)
    assert ok is True
    facts = db.fetch_facts()
    assert [(f["content"], f["category"], f["origin"], f["sources"]) for f in facts] == [
        ("사용자는 서울에 산다", "profile", "extracted", [3, 4]),
        ("고양이 모카를 키운다", "relationship", "extracted", [3, 4])]
    assert db.fetch_memory_state()["last_fact_log_id"] == 4

    ok = db.apply_fact_patch({"add": [], "update": [{"id": facts[0]["id"], "content": "사용자는 부산에 산다"}],
                              "delete": [facts[1]["id"]]}, source_log_ids=[7], watermark=7)
    assert ok is True
    facts = db.fetch_facts()
    assert len(facts) == 1
    assert facts[0]["content"] == "사용자는 부산에 산다"
    assert facts[0]["sources"] == [3, 4, 7]                # 갱신은 출처를 누적한다
    raw = _raw(db)
    assert raw.execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 3   # 고아 출처 정리
    assert db.fetch_memory_state()["last_fact_log_id"] == 7


def test_apply_fact_patch_update_on_user_fact_keeps_origin_and_adds_no_sources(db):
    fid = db.insert_fact("직접 적은 사실", "other")
    assert db.apply_fact_patch({"add": [], "update": [{"id": fid, "content": "모델이 고친 사실"}],
                                "delete": []}, source_log_ids=[9], watermark=9) is True
    fact = db.fetch_facts()[0]
    assert (fact["content"], fact["origin"], fact["sources"]) == ("모델이 고친 사실", "user", [])


def test_advance_fact_watermark(db):
    assert db.advance_fact_watermark(12) is True
    assert db.fetch_memory_state()["last_fact_log_id"] == 12


def test_insert_update_delete_fact(db):
    fid = db.insert_fact("사용자는 커피를 좋아한다", "preference")
    assert isinstance(fid, int)
    f = db.fetch_facts()[0]
    assert (f["id"], f["origin"], f["sources"], f["category"]) == (fid, "user", [], "preference")
    assert f["created_at"] and f["updated_at"]

    assert db.update_fact(fid, content="사용자는 홍차를 좋아한다") is True
    assert db.update_fact(fid, category="other") is True
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"]) == ("사용자는 홍차를 좋아한다", "other")
    assert db.update_fact(999, content="x") is False

    assert db.delete_fact(fid) is True
    assert db.delete_fact(fid) is False
    assert db.fetch_facts() == []


def test_update_fact_turns_extracted_into_user_and_drops_sources(db):
    db.apply_fact_patch({"add": [{"content": "추출된 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[5], watermark=5)
    fid = db.fetch_facts()[0]["id"]
    assert db.update_fact(fid, content="사용자가 고친 사실") is True
    f = db.fetch_facts()[0]
    assert (f["origin"], f["sources"]) == ("user", [])


def test_clear_facts_extracted_only_keeps_user_facts(db):
    db.apply_fact_patch({"add": [{"content": "추출 1", "category": "other"},
                                 {"content": "추출 2", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    db.insert_fact("직접 작성", "other")
    assert db.clear_facts(extracted_only=True) == 2
    facts = db.fetch_facts()
    assert [f["content"] for f in facts] == ["직접 작성"]
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 0
    assert db.clear_facts(extracted_only=False) == 1
    assert db.fetch_facts() == []


def test_apply_fact_patch_delete_skips_user_facts(db):
    """추출 중 관리 UI가 user로 바꾼 사실을 오래된 스냅샷 기반 delete가 지우지 못한다 (TOCTOU 방어)."""
    db.apply_fact_patch({"add": [{"content": "추출된 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    extracted_id = db.fetch_facts()[0]["id"]
    user_id = db.insert_fact("직접 작성", "other")
    assert db.apply_fact_patch({"add": [], "update": [], "delete": [user_id, extracted_id]},
                               source_log_ids=[2], watermark=2) is True
    assert [(f["id"], f["origin"]) for f in db.fetch_facts()] == [(user_id, "user")]
