# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_sessions_memory.py
# 대화 세션과 기억(스펙 2026-10-08 chat-sessions §4-4) — 노출 규칙(현재 세션 창 안 출처만 숨김)·히스토리는 현재 세션·
# 뷰 시작점은 세션별·추출 배치는 세션이 바뀌는 지점에서 절단·lead-in은 같은 세션·근거 로그가 지워진 패치는 폐기.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3
import threading
import time

import pytest

import Core.memory.extract as extract
import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.memory import service as memory_service


class FakeTokenizer:
    def encode(self, text):
        return list(text)


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 10)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    extract._batch_failures.clear()
    memory.reset_view_anchors()
    yield DatabaseManager()
    memory.reset_view_anchors()


def _fact(fid, content, sources=(), origin="extracted"):
    return {"id": fid, "content": content, "category": "other", "origin": origin, "sources": list(sources),
            "created_at": "2026-10-08 00:00:00", "updated_at": "2026-10-08 00:00:00"}


def _add_fact(db, content, sources):
    db.apply_fact_patch({"add": [{"content": content, "category": "event"}], "update": [], "delete": []},
                        source_log_ids=list(sources), watermark=db.fetch_memory_state()["last_fact_log_id"])


def _patch_json(add=()):
    return json.dumps({"add": list(add), "update": [], "delete": []}, ensure_ascii=False)


# ── 노출 규칙 ────────────────────────────────────────────────────────────────

def test_visible_facts_hide_only_sources_inside_the_current_window():
    facts = [_fact(1, "현재 세션 창 안", sources=[12]), _fact(2, "다른 세션 원문", sources=[13]),
             _fact(3, "경계 앞", sources=[5]), _fact(4, "직접", sources=[12], origin="user"),
             _fact(5, "두 세션 출처", sources=[12, 13])]
    visible = lambda window: [f["id"] for f in memory.select_visible_facts(facts, 10, window_log_ids=window)]
    assert visible({11, 12}) == [2, 3, 4]                                             # 모두 기타(other) → id 순
    # 두 세션에 걸친 출처(5)는 어느 쪽 창에 원문이 있어도 숨고, 둘 다 창 밖이면 보인다
    assert visible({13}) == [1, 3, 4]
    assert visible({14}) == [1, 2, 3, 4, 5]
    assert [f["id"] for f in memory.select_visible_facts(facts, 10)] == [3, 4]        # 종전 규칙(한 줄기)


def test_facts_from_another_session_are_visible_and_own_session_facts_hidden(db):
    db.insert_log("나 고양이 모모 키워", "귀엽겠다", "neutral")                          # 세션 1, log 1
    _add_fact(db, "사용자는 고양이 모모를 키운다", [1])
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), 400)
    assert "모모" not in block                                                          # 원문이 창 안
    db.start_new_conversation()                                                         # 세션 2
    db.insert_log("안녕", "안녕!", "neutral")                                            # log 2
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), 400)
    assert "모모" in block                                                              # 다른 세션 원문 → 노출
    db.switch_session(1)
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), 400)
    assert "모모" not in block                                                          # 돌아오면 다시 숨김


def test_list_facts_visibility_follows_the_current_session(db):
    db.insert_log("u", "a", "neutral")
    _add_fact(db, "세션 1 사실", [1])
    assert memory_service.list_facts()["facts"][0]["visible"] is False
    db.start_new_conversation()
    out = memory_service.list_facts()
    assert out["facts"][0]["visible"] is True and out["current_session_id"] == 2


# ── 히스토리·뷰 ──────────────────────────────────────────────────────────────

def test_fetch_chat_context_reads_the_current_session_and_reports_it(db):
    db.insert_log("세션1", "a", "neutral")
    db.start_new_conversation()
    db.insert_log("세션2", "a", "neutral")
    info = {}
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), 400, view_info=info)
    assert [m["content"] for m in messages if m["role"] == "user"] == ["세션2"] and info["session_id"] == 2
    db.switch_session(1)
    info = {}
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), 400, view_info=info)
    assert [m["content"] for m in messages if m["role"] == "user"] == ["세션1"] and info["session_id"] == 1


def test_trimming_moves_only_the_current_sessions_boundary(db):
    for _ in range(10):
        db.insert_log("aaaa", "aaaa", "neutral")       # 80토큰 > 예산 40 → 트리밍
    db.start_new_conversation()
    db.switch_session(1)
    memory.fetch_chat_context(db, FakeTokenizer(), 80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    db.switch_session(2)
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_view_anchor_is_kept_per_session(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    for i in range(1, 11):
        db.insert_log(f"u{i:03d}", f"a{i:03d}", "neutral")
    view = lambda: memory.fetch_chat_context(db, FakeTokenizer(), 400, view_reserve_tokens=320)[0]
    assert view()[0]["content"] == "u008"                      # 뷰 예산 40 → VIEW_CHUNK_RATIO까지 줄여 3쌍
    db.start_new_conversation()
    assert view() == []                                        # 새 세션 — 다른 키
    for i in range(11, 21):
        db.insert_log(f"u{i:03d}", f"a{i:03d}", "neutral")
    assert view()[0]["content"] == "u018"
    # 세션 1에서 시작한 턴이 그 세션에 기록됐다 — 고정된 시작점이면 4쌍(32 ≤ 40)이라 그대로, 새로 재면 11쌍을 3쌍으로 줄여 u009
    db.insert_log("u021", "a021", "neutral", session_id=1)
    db.switch_session(1)
    assert view()[0]["content"] == "u008"                      # 세션 1의 시작점은 그대로


# ── 추출 ─────────────────────────────────────────────────────────────────────

def test_extraction_rows_carry_the_session(db):
    db.insert_log("u", "a", "neutral")
    assert set(db.fetch_logs_for_extraction(0, 10)[0]) == {"id", "user", "assistant", "userTime", "sessionId"}


def test_extraction_batch_stops_where_the_session_changes(db):
    db.insert_log("세션1 말", "a", "neutral")
    db.start_new_conversation()
    db.insert_log("세션2 말", "a", "neutral")
    called = []
    assert extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json()) is True
    assert "세션1 말" in called[0][1]["content"] and "세션2 말" not in called[0][1]["content"]
    assert db.fetch_memory_state()["last_fact_log_id"] == 1
    assert extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json()) is True
    assert "세션2 말" in called[1][1]["content"] and db.fetch_memory_state()["last_fact_log_id"] == 2


def test_cut_batch_runs_even_below_min_pairs(db):
    """API 묶음 추출(min_pairs)이어도 세션이 바뀌어 잘린 배치는 더 커질 수 없으니 바로 돈다."""
    db.insert_log("세션1 말", "a", "neutral")
    db.start_new_conversation()
    db.insert_log("세션2 말", "a", "neutral")
    called, meta = [], {}
    assert extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json(),
                                          min_pairs=3, meta=meta) is True
    assert len(called) == 1 and not meta.get("deferred")


def test_lead_in_only_from_the_same_session(db):
    db.insert_log(memory.BACKGROUND_EVENT_USER, "카톡 보시네요?", "neutral",
                  "2026-10-08 10:00:00", "2026-10-08 10:00:00")
    db.advance_fact_watermark(1)
    db.start_new_conversation()
    db.insert_log("응 여친이랑", "오!", "neutral", "2026-10-08 10:01:00", "2026-10-08 10:01:00")
    called = []
    extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json())
    assert "먼저 건넨 말" not in called[0][1]["content"]


def test_patch_is_discarded_when_its_session_was_deleted_during_the_llm_call(db, monkeypatch):
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db.insert_log("u1", "a1", "neutral")                        # 세션 1, log 1
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral")                        # 세션 2, log 2
    assert extract.run_pending_extraction(db, lambda m: _patch_json()) is True   # 세션 1 배치 → 워터마크 1

    def delete_then_patch(messages):
        assert db.delete_session(2)["ok"] is True
        return _patch_json(add=[{"content": "지워진 대화의 사실", "category": "other"}])

    assert extract.run_pending_extraction(db, delete_then_patch) is False
    assert db.fetch_facts() == [] and extract._batch_failures == {}
    assert db.fetch_memory_state()["last_fact_log_id"] == 1


def test_apply_fact_patch_checks_sources_only_in_cas_mode(db):
    ok = db.apply_fact_patch({"add": [{"content": "근거 없는 사실", "category": "other"}], "update": [], "delete": []},
                             source_log_ids=[42], watermark=0)
    assert ok is True                                                             # 종전 동작(테스트·기억 도구)
    ok = db.apply_fact_patch({"add": [{"content": "x", "category": "other"}], "update": [], "delete": []},
                             source_log_ids=[43], watermark=1, expected_watermark=0)
    assert ok is False
    assert [f["content"] for f in db.fetch_facts()] == ["근거 없는 사실"]
    assert db.fetch_memory_state()["last_fact_log_id"] == 0


def test_patch_guard_holds_the_write_lock_against_a_concurrent_session_delete(db, monkeypatch):
    """가드가 통과한 직후 끼어드는 세션 삭제 — 쓰기 잠금 때문에 삭제가 기다렸다가 패치가 넣은 사실까지 함께 지운다(고아 출처 없음).
    잠금이 없으면 삭제가 가드와 첫 쓰기 사이에 커밋되고, 패치가 지워진 로그를 가리키는 출처를 남겨 그 사실은 어느 창에도 안 들어
    영원히 노출된다(Task 4 품질 검토 재현)."""
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db.insert_log("u1", "a1", "neutral")                        # 세션 1
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral")                        # 세션 2, log 2
    db.advance_fact_watermark(1)
    deleted = []
    deleter = threading.Thread(target=lambda: deleted.append(DatabaseManager().delete_session(2)))

    class RacingPatch(dict):
        """첫 get("delete") — apply_fact_patch에서 출처 가드 바로 뒤 — 에 다른 연결의 세션 삭제를 띄운다."""
        def get(self, key, default=None):
            if key == "delete" and not deleter.is_alive() and not getattr(self, "fired", False):
                self.fired = True
                deleter.start()          # 가드(COUNT)는 이미 지났다 — 삭제는 우리 잠금을 기다려야 한다
                time.sleep(0.3)
            return super().get(key, default)

    patch = RacingPatch({"add": [{"content": "지워진 대화의 사실", "category": "other"}], "update": [], "delete": []})
    db.apply_fact_patch(patch, source_log_ids=[2], watermark=2, expected_watermark=1)
    deleter.join(timeout=10)
    assert not deleter.is_alive() and deleted[0]["ok"] is True
    raw = sqlite3.connect(server_config.DB_PATH)
    try:
        orphans = raw.execute("SELECT COUNT(*) FROM memoryFactSources s "
                              "WHERE NOT EXISTS (SELECT 1 FROM logs l WHERE l.id = s.log_id)").fetchone()[0]
    finally:
        raw.close()
    assert orphans == 0                                         # 지워진 로그를 가리키는 출처가 남지 않는다
    assert db.fetch_facts() == []                               # 삭제가 패치 뒤에 돌아 그 사실까지 지웠다
