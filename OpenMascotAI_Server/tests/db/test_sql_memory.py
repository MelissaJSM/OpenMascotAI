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
    assert set(rows[0]) == {"id", "user", "assistant", "userTime", "sessionId"}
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


def _seed_mixed(db):
    db.apply_fact_patch({"add": [{"content": "추출 1", "category": "other"},
                                 {"content": "추출 2", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    db.insert_fact("직접 작성", "other")


def test_clear_facts_extracted_scope_keeps_user_facts(db):
    _seed_mixed(db)
    assert db.clear_facts("extracted") == 2
    assert [f["content"] for f in db.fetch_facts()] == ["직접 작성"]
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 0
    assert db.clear_facts("extracted") == 0          # 남은 것이 user뿐이면 0건


def test_clear_facts_user_scope_keeps_extracted_facts(db):
    _seed_mixed(db)
    assert db.clear_facts("user") == 1
    facts = db.fetch_facts()
    assert sorted(f["content"] for f in facts) == ["추출 1", "추출 2"]
    assert all(f["origin"] == "extracted" and f["sources"] == [1] for f in facts)   # 출처는 그대로


@pytest.mark.parametrize("scope", ["all", "", None, True, "EXTRACTED"])
def test_clear_facts_rejects_unknown_scope(db, scope):
    """범위 밖 값은 -1 — 아무것도 지우지 않는다(전체 삭제 경로는 없다)."""
    _seed_mixed(db)
    assert db.clear_facts(scope) == -1
    assert len(db.fetch_facts()) == 3
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 2


def test_apply_fact_patch_delete_skips_user_facts(db):
    """추출 중 관리 UI가 user로 바꾼 사실을 오래된 스냅샷 기반 delete가 지우지 못한다 (TOCTOU 방어)."""
    db.apply_fact_patch({"add": [{"content": "추출된 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    extracted_id = db.fetch_facts()[0]["id"]
    user_id = db.insert_fact("직접 작성", "other")
    assert db.apply_fact_patch({"add": [], "update": [], "delete": [user_id, extracted_id]},
                               source_log_ids=[2], watermark=2) is True
    assert [(f["id"], f["origin"]) for f in db.fetch_facts()] == [(user_id, "user")]


# ── 로그 삭제 cascade (스펙 §8) ──────────────────────────────────────────────

def _seed_cascade(db):
    """logs 1..3, extracted 사실 A(출처 1,2)·B(출처 3), user 사실 C(출처 2).

    user 사실의 출처 행은 프로덕션 경로로는 만들 수 없음 — 스펙 §8 방어 규칙 검증용으로 raw SQL로 심는다.
    """
    for i in range(1, 4):
        db.insert_log(f"u{i}", f"a{i}", "neutral")
    db.apply_fact_patch({"add": [{"content": "A", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1, 2], watermark=2)
    db.apply_fact_patch({"add": [{"content": "B", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[3], watermark=3)
    c = db.insert_fact("C", "other")
    raw = _raw(db)
    raw.execute("INSERT INTO memoryFactSources (fact_id, log_id) VALUES (?, 2)", (c,))
    raw.commit(); raw.close()


def test_delete_log_removes_extracted_facts_sourced_from_it_but_keeps_user_facts(db):
    _seed_cascade(db)
    assert db.delete_log(2) is True
    contents = {f["content"]: f for f in db.fetch_facts()}
    assert set(contents) == {"B", "C"}                       # A(출처 1,2) 삭제 — 합쳐진 사실도 지운다
    assert contents["C"]["sources"] == []                     # user 사실은 출처 항목만 빠진다
    assert contents["B"]["sources"] == [3]
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 1
    assert [r["id"] for r in db.query_logs()] == [3, 1]


def test_delete_log_missing_id_is_false_and_touches_nothing(db):
    _seed_cascade(db)
    assert db.delete_log(999) is False
    assert len(db.fetch_facts()) == 3
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 4
    assert len(db.query_logs()) == 3


def test_delete_log_rolls_back_everything_when_cascade_fails(db, monkeypatch):
    """cascade 도중 예외가 나면 로그 행·사실·출처가 모두 그대로 남는다(한 트랜잭션)."""
    _seed_cascade(db)

    def boom(cur):
        raise sqlite3.OperationalError("고아 출처 정리 실패 (테스트)")

    monkeypatch.setattr(DatabaseManager, "_purge_orphan_sources", staticmethod(boom))
    assert db.delete_log(2) is False
    assert [r["id"] for r in db.query_logs()] == [3, 2, 1]
    assert {f["content"] for f in db.fetch_facts()} == {"A", "B", "C"}
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 4


def test_delete_all_logs_clears_extracted_facts_and_keeps_user_facts(db):
    _seed_cascade(db)
    db.update_memory_window_start(2)
    assert db.delete_all_logs() is True
    assert db.query_logs() == []
    facts = db.fetch_facts()
    assert [(f["content"], f["origin"], f["sources"]) for f in facts] == [("C", "user", [])]
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}


# ── apply_fact_patch 원자성·빈 패치·구DB 마이그레이션 (Task 3 리뷰) ──────────

def test_apply_fact_patch_is_atomic_on_failure(db):
    """두 번째 add가 NOT NULL 위반이면 첫 add도 남지 않고 워터마크도 전진하지 않는다."""
    db.advance_fact_watermark(5)
    ok = db.apply_fact_patch({"add": [{"content": "정상", "category": "other"},
                                     {"content": None, "category": "other"}], "update": [], "delete": []},
                             source_log_ids=[6], watermark=6)
    assert ok is False
    assert db.fetch_facts() == []
    assert db.fetch_memory_state()["last_fact_log_id"] == 5


def test_apply_fact_patch_empty_patch_still_advances_watermark(db):
    assert db.apply_fact_patch({"add": [], "update": [], "delete": []}, source_log_ids=[], watermark=9) is True
    assert db.fetch_memory_state()["last_fact_log_id"] == 9


# ── apply_fact_patch 워터마크 CAS (최종 리뷰) ─────────────────────────────────

_ADD = {"add": [{"content": "추출된 사실", "category": "other"}], "update": [], "delete": []}


def test_apply_fact_patch_cas_miss_rolls_back_and_keeps_watermark(db):
    """배치를 가져온 뒤 워터마크가 움직였으면(로그 삭제 등) 사실도 안 들어가고 워터마크도 그대로."""
    db.advance_fact_watermark(3)
    db.delete_all_logs()                                           # 워터마크 0으로 리셋 — 경합 시뮬레이션
    assert db.apply_fact_patch(_ADD, source_log_ids=[4], watermark=5, expected_watermark=3) is False
    assert db.fetch_facts() == []
    assert db.fetch_memory_state()["last_fact_log_id"] == 0


def test_apply_fact_patch_cas_hit_applies_and_advances(db):
    for i in range(1, 5):
        db.insert_log(f"u{i}", f"a{i}", "neutral")      # CAS 모드는 출처 로그(4)가 있어야 적용한다(스펙 2026-10-08 §4-4)
    db.advance_fact_watermark(3)
    assert db.apply_fact_patch(_ADD, source_log_ids=[4], watermark=5, expected_watermark=3) is True
    assert [f["content"] for f in db.fetch_facts()] == ["추출된 사실"]
    assert db.fetch_memory_state()["last_fact_log_id"] == 5


def test_apply_fact_patch_without_expected_watermark_advances_unconditionally(db):
    db.advance_fact_watermark(3)
    assert db.apply_fact_patch(_ADD, source_log_ids=[4], watermark=5) is True   # expected_watermark=None
    assert db.fetch_memory_state()["last_fact_log_id"] == 5


def test_ensure_schema_adds_fact_watermark_column_to_old_db_and_keeps_values(tmp_path):
    conn = sqlite3.connect(tmp_path / "old.db")
    conn.execute("CREATE TABLE memoryState (id INTEGER PRIMARY KEY, window_start_log_id INTEGER DEFAULT 0, updated_at TEXT)")
    conn.execute("INSERT INTO memoryState (id, window_start_log_id) VALUES (1, 42)")
    conn.commit()
    report = ensure_schema(conn)
    assert "last_fact_log_id" in report["added"]["memoryState"]
    assert conn.execute("SELECT last_fact_log_id FROM memoryState WHERE id = 1").fetchone()[0] == 0
    # 옛 전역 경계(42)는 세션 1의 경계로 옮겨지고 컬럼은 떨어진다(스펙 2026-10-08 §3-3)
    assert conn.execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 42
    assert "window_start_log_id" not in {r[1] for r in conn.execute("PRAGMA table_info(memoryState)")}


# ── 사용자 메모(memoryState.user_note) ───────────────────────────────────────

def test_user_note_column_defaults_empty_and_roundtrips(db):
    assert db.fetch_user_note() == ""
    assert db.save_user_note("사용자의 고양이 이름은 복실이다\n생일은 6월") is True
    assert db.fetch_user_note() == "사용자의 고양이 이름은 복실이다\n생일은 6월"
    assert db.save_user_note("") is True
    assert db.fetch_user_note() == ""


def test_user_note_survives_log_clear_and_fact_clear(db):
    db.save_user_note("남아야 한다")
    db.insert_log("u", "a", "neutral")
    db.insert_fact("직접", "other")
    assert db.delete_all_logs() is True
    assert db.clear_facts("user") == 1
    assert db.clear_facts("extracted") == 0
    assert db.fetch_user_note() == "남아야 한다"


def test_apply_fact_patch_update_does_not_touch_user_fact(db):
    """직접 작성 항목은 검증기가 걸러도 DB 층에서 한 번 더 막는다(origin='extracted' 조건)."""
    fid = db.insert_fact("직접 적은 사실", "other")
    assert db.apply_fact_patch({"add": [], "update": [{"id": fid, "content": "모델이 고친 사실"}],
                                "delete": []}, source_log_ids=[9], watermark=9) is True
    fact = db.fetch_facts()[0]
    assert (fact["content"], fact["origin"], fact["sources"]) == ("직접 적은 사실", "user", [])


def test_fetch_user_note_null_column_reads_as_empty(db):
    """user_note가 NULL이어도(수동 편집 등) 빈 문자열로 읽힌다."""
    raw = _raw(db)
    raw.execute("UPDATE memoryState SET user_note = NULL WHERE id = 1")
    raw.commit(); raw.close()
    assert db.fetch_user_note() == ""


# ── 직전 로그 행 (스펙 2026-09-11 observe-memory §3-4) ─────────────────────────

def test_fetch_log_before_returns_previous_row_or_none(db):
    db.insert_log("u1", "a1", "neutral", "2026-09-11 10:00:00", "2026-09-11 10:00:01")
    db.insert_log("u2", "a2", "neutral")
    db.insert_log("u3", "a3", "neutral")
    db.delete_log(2)
    assert db.fetch_log_before(1) is None
    row = db.fetch_log_before(3)
    assert (row["id"], row["user"], row["assistant"], row["userTime"]) == (1, "u1", "a1", "2026-09-11 10:00:00")
