import pytest

import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager


class FakeTokenizer:
    """1글자 = 1토큰으로 세는 결정적 토크나이저."""
    def encode(self, text):
        return list(text)


def _pairs(n, text="aaaa"):
    """id 1..n, user/assistant 각 text(4글자=4토큰, 쌍당 8토큰)인 로그 쌍 생성."""
    return [{"id": i, "user": text, "assistant": text} for i in range(1, n + 1)]


# ── estimate_tokens ──────────────────────────────────────────────

def test_estimate_tokens_uses_tokenizer_when_available():
    assert memory.estimate_tokens("abcd", FakeTokenizer()) == 4


def test_estimate_tokens_falls_back_to_char_heuristic():
    """토크나이저 미로드 시 글자수/2.5 근사치로 계산해야 한다."""
    assert memory.estimate_tokens("a" * 25, None) == 11  # 25/2.5 + 1


def test_estimate_tokens_empty_text_is_zero():
    assert memory.estimate_tokens("", FakeTokenizer()) == 0
    assert memory.estimate_tokens(None, None) == 0


# ── trim_window ──────────────────────────────────────────────────

def test_trim_window_under_budget_keeps_everything():
    """예산 이내면 경계가 움직이지 않아야 한다 (KV 캐시 안정성의 핵심)."""
    pairs = _pairs(5)  # 총 40토큰
    kept, new_start = memory.trim_window(pairs, budget_tokens=100, tokenizer=FakeTokenizer())
    assert kept == pairs
    assert new_start is None


def test_trim_window_over_budget_cuts_to_half_budget():
    """예산 초과 시 예산의 절반 이하가 될 때까지 오래된 쌍부터 버린다."""
    pairs = _pairs(10)  # 총 80토큰
    kept, new_start = memory.trim_window(pairs, budget_tokens=40, tokenizer=FakeTokenizer())
    # target=20 → 뒤에서 2쌍(16토큰)만 남는다
    assert [p["id"] for p in kept] == [9, 10]
    assert new_start == 8  # 마지막으로 버려진 쌍의 id


def test_trim_window_keeps_at_least_newest_pair():
    """단일 쌍이 예산을 넘는 극단 케이스에도 최소 1쌍은 유지한다."""
    pairs = [{"id": 1, "user": "a" * 100, "assistant": "a" * 100}]
    kept, new_start = memory.trim_window(pairs, budget_tokens=10, tokenizer=FakeTokenizer())
    assert len(kept) == 1
    assert new_start is None


def test_trim_window_empty_pairs():
    kept, new_start = memory.trim_window([], budget_tokens=100, tokenizer=None)
    assert kept == []
    assert new_start is None


# ── 요약 프롬프트 / 검증 ─────────────────────────────────────────

def test_build_summary_messages_contains_old_summary_and_dialog():
    msgs = memory.build_summary_messages(
        "- 사용자는 고양이를 키운다",
        [{"id": 1, "user": "안녕", "assistant": "반가워요"}],
    )
    assert msgs[0]["role"] == "system"
    assert "캐릭터 자아를 버리고" in msgs[0]["content"]
    assert "[기존 요약]" in msgs[1]["content"]
    assert "- 사용자는 고양이를 키운다" in msgs[1]["content"]
    assert "[새로 밀려난 대화]" in msgs[1]["content"]
    assert "user: 안녕" in msgs[1]["content"]
    assert "assistant: 반가워요" in msgs[1]["content"]


def test_build_summary_messages_handles_empty_old_summary():
    msgs = memory.build_summary_messages("", [{"id": 1, "user": "a", "assistant": "b"}])
    assert "(없음)" in msgs[1]["content"]


def test_validate_summary_rejects_empty():
    assert memory.validate_summary("", 600, None) is False
    assert memory.validate_summary("   ", 600, None) is False
    assert memory.validate_summary(None, 600, None) is False


def test_validate_summary_rejects_over_length():
    """상한(여유 20% 포함)을 넘는 요약은 거부한다."""
    long_text = "가" * 100  # FakeTokenizer 기준 100토큰
    assert memory.validate_summary(long_text, 50, FakeTokenizer()) is False


def test_validate_summary_rejects_dialog_remnants():
    """대화체 잔재(user:/assistant: 줄)가 있으면 요약 실패로 본다."""
    assert memory.validate_summary("- 좋은 요약\nuser: 안녕", 600, None) is False
    assert memory.validate_summary("Assistant: 네네", 600, None) is False


def test_validate_summary_accepts_bullet_summary():
    good = "- 사용자는 고양이를 키운다\n- 사용자의 생일은 6월이다"
    assert memory.validate_summary(good, 600, FakeTokenizer()) is True


def test_validate_summary_rejects_non_bullet_prose():
    """불릿 형식이 아닌 산문/인사말(페르소나 누출)은 거부한다."""
    assert memory.validate_summary("안녕하세요! 오늘도 즐거웠어요~", 600, None) is False


def test_validate_summary_rejects_preamble_before_bullets():
    """불릿 앞에 서두가 붙어 있으면 거부한다."""
    assert memory.validate_summary("요약해드릴게요:\n- 사용자는 고양이를 키운다", 600, None) is False


def test_validate_summary_rejects_bullet_wrapped_dialog_remnants():
    """불릿으로 감싼 대화체 잔재(- user: ...)도 거부한다."""
    assert memory.validate_summary("- user: 안녕", 600, None) is False
    assert memory.validate_summary("- 좋은 요약\n- assistant: 네네", 600, None) is False


# ── 오케스트레이션 (실SQLite 왕복 — mock 대신 DatabaseManager 사용) ──────────


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _seed(db, n_logs=0, window_start=0, summary="", last_summary=0, text="aaaa"):
    """로그 n쌍(id 1..n) + memoryState를 원하는 상태로 만든다."""
    for _ in range(n_logs):
        db.insert_log(text, text, "neutral")
    if summary or last_summary:
        db.update_memory_summary(summary, last_summary)
    if window_start:
        db.update_memory_window_start(window_start)
    return db


def test_fetch_chat_context_under_budget_keeps_boundary(db, monkeypatch):
    """예산 이내면 경계 갱신이 없어야 한다 (매 턴 캐시 유지의 핵심)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    _seed(db, n_logs=3, summary="- 옛 기억")  # 24토큰 < 예산 100
    messages, summary = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.fetch_memory_state()["window_start_log_id"] == 0
    assert len(messages) == 6  # 3쌍 × user/assistant
    assert messages[0] == {"role": "user", "content": "aaaa"}
    assert summary == "- 옛 기억"


def test_fetch_chat_context_over_budget_advances_boundary(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    _seed(db, n_logs=10)  # 80토큰 > 예산 40 → target 20 → 2쌍 유지
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    assert len(messages) == 4


def test_fetch_chat_context_summary_disabled_returns_empty_summary(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    _seed(db, n_logs=2, summary="- 기억")
    _, summary = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert summary == ""


def test_run_pending_summary_updates_on_valid_output(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    _seed(db, n_logs=10, window_start=5)
    calls = {}

    def fake_llm(messages, max_tokens):
        calls["messages"] = messages
        calls["max_tokens"] = max_tokens
        return "- 사용자는 고양이를 키운다"

    ok = memory.run_pending_summary(db, FakeTokenizer(), fake_llm)
    assert ok is True
    state = db.fetch_memory_state()
    assert state["summary"] == "- 사용자는 고양이를 키운다"
    assert state["last_summary_log_id"] == 5
    assert calls["max_tokens"] == 600
    assert "[새로 밀려난 대화]" in calls["messages"][1]["content"]


def test_run_pending_summary_keeps_old_summary_on_invalid_output(db, monkeypatch):
    """검증 탈락 시 last_summary_log_id를 올리지 않아 다음에 재시도된다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    _seed(db, n_logs=10, window_start=5, summary="- 옛 기억")
    ok = memory.run_pending_summary(db, FakeTokenizer(), lambda m, t: "user: 대화체 잔재")
    assert ok is False
    state = db.fetch_memory_state()
    assert state["summary"] == "- 옛 기억"
    assert state["last_summary_log_id"] == 0


def test_run_pending_summary_noop_when_nothing_pending(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    _seed(db, window_start=5, last_summary=5)
    called = []
    ok = memory.run_pending_summary(db, None, lambda m, t: called.append(1))
    assert ok is False
    assert called == []


def test_run_pending_summary_noop_when_disabled(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    _seed(db, n_logs=10, window_start=5)
    ok = memory.run_pending_summary(db, None, lambda m, t: "- 요약")
    assert ok is False
    assert db.fetch_memory_state()["last_summary_log_id"] == 0


def test_run_pending_summary_survives_llm_exception(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    _seed(db, n_logs=10, window_start=5)
    def boom(messages, max_tokens):
        raise RuntimeError("LLM down")

    ok = memory.run_pending_summary(db, None, boom)
    assert ok is False
    assert db.fetch_memory_state()["last_summary_log_id"] == 0


def test_run_pending_summary_advances_boundary_when_range_empty(db, monkeypatch):
    """구간에 로그가 없으면(삭제 등) llm 호출 없이 경계만 맞춰 재시도 루프를 막는다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    _seed(db, window_start=5, summary="- 옛 기억")
    called = []
    ok = memory.run_pending_summary(db, None, lambda m, t: called.append(1))
    assert ok is False
    assert called == []
    state = db.fetch_memory_state()
    assert state["summary"] == "- 옛 기억"
    assert state["last_summary_log_id"] == 5


def test_run_pending_summary_processes_backlog_in_chunks(db, monkeypatch):
    """밀린 백로그가 커도 한 번에 SUMMARY_MAX_PAIRS까지만 요약해 점진적으로 따라잡는다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    n = memory.SUMMARY_MAX_PAIRS + 5
    _seed(db, n_logs=n, window_start=n)
    ok = memory.run_pending_summary(db, FakeTokenizer(), lambda m, t: "- 요약")
    assert ok is True
    assert db.fetch_memory_state()["last_summary_log_id"] == memory.SUMMARY_MAX_PAIRS


def test_run_pending_summary_skips_when_already_running(db, monkeypatch):
    """요약이 이미 실행 중이면 중복 실행하지 않는다 (lost-update 방지)."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    _seed(db, n_logs=10, window_start=5)
    memory._summary_lock.acquire()
    try:
        ok = memory.run_pending_summary(db, None, lambda m, t: "- 요약")
    finally:
        memory._summary_lock.release()
    assert ok is False
    assert db.fetch_memory_state()["last_summary_log_id"] == 0
