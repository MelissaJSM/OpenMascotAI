# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_fact_tools.py
# 자비스 기억 도구(remember_fact·forget_fact, 보고서 F19)의 본체 Core/memory/fact_tools — 실 tmp SQLite로 부른다.
# 저장 출처(extracted·출처 없음·워터마크 불변), 중복·상한·꺼짐, 후보 여럿이면 지우지 않음, 직접 적은 기억 보호.
# EN: Unit tests for the Jarvis memory tools (remember_fact / forget_fact) against a temporary SQLite DB.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.memory import fact_tools


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACT_MAX_CHARS", 120)
    return DatabaseManager()


def _extracted(db, content, category="other", sources=(), watermark=0):
    """추출기가 넣은 것과 같은 사실 한 건(출처·워터마크 지정)."""
    assert db.apply_fact_patch({"add": [{"content": content, "category": category}], "update": [], "delete": []},
                               source_log_ids=list(sources), watermark=watermark)
    return db.fetch_facts()[-1]["id"]


# ── remember_fact ───────────────────────────────────────────────────

def test_remember_saves_an_extracted_fact_without_sources_and_keeps_the_watermark(db):
    _extracted(db, "사용자는 커피를 좋아한다", "preference", sources=[1], watermark=5)
    out = fact_tools.remember({"content": "사용자의 생일은 3월 2일이다", "category": "profile"})
    assert out["ok"] is True and "사용자의 생일은 3월 2일이다" in out["output"]
    fact = db.fetch_facts()[-1]
    assert (fact["content"], fact["category"], fact["origin"], fact["sources"]) == \
        ("사용자의 생일은 3월 2일이다", "profile", "extracted", [])
    assert db.fetch_memory_state()["last_fact_log_id"] == 5, "추출 워터마크는 그대로다"


def test_remember_cleans_content_and_falls_back_to_other_category(db):
    assert fact_tools.remember({"content": "  사용자는\n 고양이를  키운다 ", "category": "pet"})["ok"] is True
    assert fact_tools.remember({"content": "사용자는 매운 음식을 못 먹는다"})["ok"] is True
    facts = db.fetch_facts()
    assert [(f["content"], f["category"]) for f in facts] == [
        ("사용자는 고양이를 키운다", "other"), ("사용자는 매운 음식을 못 먹는다", "other")]


def test_remember_does_not_duplicate_a_fact_or_a_note_line(db):
    _extracted(db, "사용자의 생일은 3월 2일이다", "profile")
    db.save_user_note("사용자는 서울에 산다")
    for content in ("사용자의 생일은 3월 2일이다", "사용자는 서울에 산다"):
        out = fact_tools.remember({"content": content})
        assert out["ok"] is True and "이미" in out["output"]
    assert len(db.fetch_facts()) == 1


def test_remember_refuses_when_the_cap_is_reached(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 1)
    _extracted(db, "하나")
    out = fact_tools.remember({"content": "둘"})
    assert out["ok"] is False and out["error"] == "memory_full"
    assert "관리 패널" in out["output"]
    assert len(db.fetch_facts()) == 1


def test_remember_refuses_when_long_term_memory_is_off(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    out = fact_tools.remember({"content": "사용자의 생일은 3월 2일이다"})
    assert out["ok"] is False and out["error"] == "memory_disabled"
    assert db.fetch_facts() == []


@pytest.mark.parametrize("content", ["", "   ", "user: 안녕", 3, None])
def test_remember_rejects_content_that_cannot_be_a_fact(db, content):
    out = fact_tools.remember({"content": content})
    assert out["ok"] is False and out["error"] == "bad_content"
    assert db.fetch_facts() == []


def test_remember_retries_when_the_extractor_moves_the_watermark_and_never_rolls_it_back(db, monkeypatch):
    """추출기가 같은 순간 워터마크를 옮기면(CAS 실패) 새 값으로 다시 시도한다 — 옛 값으로 되돌리지 않는다."""
    _extracted(db, "사용자는 커피를 좋아한다", watermark=7)
    real = DatabaseManager.fetch_memory_state
    calls = {"n": 0}

    def stale_first(self):
        calls["n"] += 1
        state = real(self)
        if calls["n"] == 1:
            state["last_fact_log_id"] = 6          # 읽은 뒤 추출기가 7로 옮긴 상황
        return state

    monkeypatch.setattr(DatabaseManager, "fetch_memory_state", stale_first)
    out = fact_tools.remember({"content": "사용자의 생일은 3월 2일이다"})
    assert out["ok"] is True
    monkeypatch.setattr(DatabaseManager, "fetch_memory_state", real)
    assert db.fetch_memory_state()["last_fact_log_id"] == 7
    assert [f["content"] for f in db.fetch_facts()] == ["사용자는 커피를 좋아한다", "사용자의 생일은 3월 2일이다"]


# ── forget_fact ─────────────────────────────────────────────────────

def test_forget_deletes_the_single_matching_extracted_fact(db):
    keep = _extracted(db, "사용자는 커피를 좋아한다", "preference", sources=[1], watermark=3)
    _extracted(db, "사용자의 생일은 3월 2일이다", "profile", sources=[2], watermark=3)
    out = fact_tools.forget({"query": "생일"})
    assert out["ok"] is True and "사용자의 생일은 3월 2일이다" in out["output"]
    assert [f["id"] for f in db.fetch_facts()] == [keep]
    assert db.fetch_memory_state()["last_fact_log_id"] == 3


def test_forget_with_several_matches_returns_candidates_and_deletes_nothing(db):
    _extracted(db, "사용자의 생일은 3월 2일이다", "profile")
    _extracted(db, "사용자의 엄마 생일은 5월 3일이다", "relationship")
    out = fact_tools.forget({"query": "생일"})
    assert out["ok"] is False and out["error"] == "ambiguous"
    assert "사용자의 생일은 3월 2일이다" in out["output"] and "사용자의 엄마 생일은 5월 3일이다" in out["output"]
    assert len(db.fetch_facts()) == 2
    # 되물은 뒤 모델이 후보 문장을 그대로 넘기면 그 하나만 지운다
    assert fact_tools.forget({"query": "사용자의 엄마 생일은 5월 3일이다"})["ok"] is True
    assert [f["content"] for f in db.fetch_facts()] == ["사용자의 생일은 3월 2일이다"]


def test_forget_never_deletes_a_fact_the_user_wrote(db):
    fid = db.insert_fact("사용자는 땅콩 알레르기가 있다", "profile")
    out = fact_tools.forget({"query": "땅콩"})
    assert out["ok"] is False and out["error"] == "user_written"
    assert "관리 패널" in out["output"]
    assert [f["id"] for f in db.fetch_facts()] == [fid]


def test_forget_reports_not_found(db):
    _extracted(db, "사용자는 커피를 좋아한다")
    out = fact_tools.forget({"query": "생일"})
    assert out["ok"] is False and out["error"] == "not_found"
    assert len(db.fetch_facts()) == 1


def test_forget_matches_words_with_particles_and_spacing(db):
    _extracted(db, "사용자의 엄마 생일은 5월 3일이다", "relationship")
    out = fact_tools.forget({"query": "엄마 생일은"})
    assert out["ok"] is True
    assert db.fetch_facts() == []


def test_forget_does_not_delete_on_a_partial_word_match(db):
    """찾을 말의 일부 낱말만 맞는 하나는 지우지 않고 확인을 받는다(실수 삭제 방지)."""
    _extracted(db, "사용자의 생일은 3월 2일이다", "profile")
    out = fact_tools.forget({"query": "동생 생일"})
    assert out["ok"] is False and out["error"] == "ambiguous"
    assert len(db.fetch_facts()) == 1


@pytest.mark.parametrize("query", ["", "   ", None, 5])
def test_forget_rejects_an_empty_query(db, query):
    _extracted(db, "사용자는 커피를 좋아한다")
    out = fact_tools.forget({"query": query})
    assert out["ok"] is False and out["error"] == "bad_query"
    assert len(db.fetch_facts()) == 1


def test_forget_still_works_when_long_term_memory_is_off(db, monkeypatch):
    """기억을 꺼 둬도 '잊어 줘'는 지운다 — 남아 있는 기억을 지우는 것은 사용자 보호 쪽이다."""
    _extracted(db, "사용자의 생일은 3월 2일이다", "profile")
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    assert fact_tools.forget({"query": "생일"})["ok"] is True
    assert db.fetch_facts() == []


def test_forget_prefers_an_exact_sentence_over_facts_that_contain_it(db):
    """되물은 뒤 모델이 후보 문장을 그대로 넘기면, 그 문장을 품은 다른 사실이 있어도 완전 일치 하나를 지운다."""
    _extracted(db, "사용자는 커피를 좋아한다", "preference")
    _extracted(db, "사용자는 커피를 좋아한다고 자주 말한다", "event")
    out = fact_tools.forget({"query": "사용자는 커피를 좋아한다."})
    assert out["ok"] is True
    assert [f["content"] for f in db.fetch_facts()] == ["사용자는 커피를 좋아한다고 자주 말한다"]


def test_remember_rechecks_duplicates_when_the_extractor_wins_the_race(db, monkeypatch):
    """CAS가 어긋난 사이 추출기가 같은 사실을 넣었으면, 다시 시도할 때 중복으로 보고 두 번 넣지 않는다."""
    real_apply = DatabaseManager.apply_fact_patch
    calls = {"n": 0}

    def racing_apply(self, patch, source_log_ids, watermark, expected_watermark=None):
        calls["n"] += 1
        if calls["n"] == 1:
            # 추출기가 먼저 같은 사실을 넣고 워터마크를 7로 옮겼다 — 이어지는 이번 쓰기의 CAS는 실패한다
            real_apply(self, {"add": [{"content": "사용자의 생일은 3월 2일이다", "category": "profile"}],
                              "update": [], "delete": []}, [7], 7)
        return real_apply(self, patch, source_log_ids, watermark, expected_watermark)

    monkeypatch.setattr(DatabaseManager, "apply_fact_patch", racing_apply)
    out = fact_tools.remember({"content": "사용자의 생일은 3월 2일이다", "category": "profile"})
    assert out["ok"] is True and "이미" in out["output"]
    assert [f["content"] for f in db.fetch_facts()] == ["사용자의 생일은 3월 2일이다"]
    assert db.fetch_memory_state()["last_fact_log_id"] == 7


def test_forget_with_memory_off_deletes_a_clear_match_without_echoing_it(db, monkeypatch):
    """장기기억을 끄면 기억을 대화에 쓰지 않는다 — 지울 때도 저장된 문장을 모델에게 돌려주지 않는다(S9 검토)."""
    _extracted(db, "사용자의 생일은 3월 2일이다", "profile")
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    out = fact_tools.forget({"query": "생일"})
    assert out["ok"] is True and "3월 2일" not in out["output"] and "사용자의 생일" not in out["output"]
    assert db.fetch_facts() == []


@pytest.mark.parametrize("case", ["several", "user_written", "missing"])
def test_forget_with_memory_off_never_reveals_stored_sentences(db, monkeypatch, case):
    stored = ["사용자의 생일은 3월 2일이다", "사용자의 엄마 생일은 5월 3일이다"]
    if case == "several":
        for content in stored:
            _extracted(db, content, "profile")
        query = "생일"
    elif case == "user_written":
        db.insert_fact(stored[0], "profile")
        query = "생일"
    else:
        _extracted(db, stored[0], "profile")
        query = "고양이"
    before = db.fetch_facts()
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    out = fact_tools.forget({"query": query})
    assert out["ok"] is False and "관리 패널" in out["output"]
    for content in stored:
        assert content not in out["output"] and "월" not in out["output"]
    assert db.fetch_facts() == before, "하나로 뚜렷하지 않으면 지우지 않는다"


def test_failures_are_reported_not_raised(monkeypatch, tmp_path):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)

    def boom(self):
        raise RuntimeError("no db")

    monkeypatch.setattr(DatabaseManager, "fetch_facts", boom)
    for out in (fact_tools.remember({"content": "사용자는 커피를 좋아한다"}), fact_tools.forget({"query": "커피"})):
        assert out["ok"] is False and out["error"] == "memory_failed"
