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


# ── 도구 요약 줄 필터 (스펙 부록 I.11) ──────────────────────────
# 자비스 턴이 로그에 남기는 "[도구] 이름(인자) ok" 줄은 DB에는 그대로 두되,
# 프롬프트 히스토리에서는 걷어낸다 — 모델이 자기 발화로 그 형식을 흉내 내
# 도구를 부르지 않고 완료를 위조했다(부록 I.4).

MARKER = "[도구] set_volume(level=30) ok"


def test_strip_tool_summary_removes_trailing_marker_line():
    assert memory.strip_tool_summary("볼륨 30으로 맞췄어요.\n" + MARKER) == "볼륨 30으로 맞췄어요."


def test_strip_tool_summary_without_marker_is_unchanged():
    assert memory.strip_tool_summary("그냥 인사예요") == "그냥 인사예요"


def test_strip_tool_summary_marker_only_becomes_empty():
    """요약 줄이 내용의 전부면 빈 문자열이 된다 (교대를 위해 메시지는 남는다)."""
    assert memory.strip_tool_summary(MARKER) == ""
    assert memory.strip_tool_summary("\n" + MARKER + "\n") == ""


def test_strip_tool_summary_handles_trailing_whitespace_and_blank_lines():
    assert memory.strip_tool_summary("했어요.\n\n" + MARKER + "  \n\n") == "했어요."
    assert memory.strip_tool_summary("했어요.   \n") == "했어요."


def test_strip_tool_summary_removes_several_stacked_marker_lines():
    """한 턴에 요약 줄이 여러 개 쌓여 있어도 꼬리 전체를 걷어낸다."""
    text = "정리했어요.\n" + MARKER + "\n[도구] launch_app(name_or_path=notepad) ok"
    assert memory.strip_tool_summary(text) == "정리했어요."


def test_strip_tool_summary_empty_input():
    assert memory.strip_tool_summary("") == ""
    assert memory.strip_tool_summary(None) == ""


def test_strip_tool_summary_keeps_marker_quoted_inside_prose():
    """규칙은 '줄 맨 앞에서 시작하는 꼬리 줄'만이다 — 문장 안이나 들여쓴 인용은 살린다."""
    inline = '아까 "' + MARKER + '" 같은 줄이 왜 나오죠?'
    assert memory.strip_tool_summary(inline) == inline
    indented = "예를 들면 이런 거예요:\n    " + MARKER
    assert memory.strip_tool_summary(indented) == indented


def test_strip_tool_summary_keeps_marker_line_in_the_middle():
    """서버는 언제나 맨 끝에 붙인다 — 중간 줄은 사용자 텍스트로 보고 남긴다."""
    text = MARKER + "\n그 뒤에 이어지는 진짜 대사"
    assert memory.strip_tool_summary(text) == text


def test_strip_tool_summary_removes_trailing_cancelled_marker():
    """중단 표식 줄([중단됨] …)도 도구 요약 줄과 같은 이유로 프롬프트에서 걷어낸다
    (2026-09-01: 중단된 스트리밍 턴의 부분 로그에 표식을 붙이기 시작)."""
    text = ("첫 문장은 나갑니다.\n"
            + memory.CANCELLED_MARKER_PREFIX + " 재생 중단 — 이후 내용은 전달되지 않았어요")
    assert memory.strip_tool_summary(text) == "첫 문장은 나갑니다."


def test_strip_tool_summary_removes_mixed_tool_and_cancelled_tail():
    """[도구] 줄과 [중단됨] 줄이 함께 쌓인 꼬리도 전부 걷어낸다."""
    text = ("정리했어요.\n" + MARKER + "\n"
            + memory.CANCELLED_MARKER_PREFIX + " 재생 중단 — 이후 내용은 전달되지 않았어요")
    assert memory.strip_tool_summary(text) == "정리했어요."


# ── pairs_to_messages ────────────────────────────────────────────

def test_pairs_to_messages_strips_tool_summary_from_assistant():
    pairs = [{"id": 1, "user": "볼륨 30", "assistant": "맞췄어요.\n" + MARKER}]
    msgs = memory.pairs_to_messages(pairs)
    assert msgs == [
        {"role": "user", "content": "볼륨 30"},
        {"role": "assistant", "content": "맞췄어요."},
    ]


def test_pairs_to_messages_leaves_stored_pairs_untouched():
    """필터링되는 것은 '프롬프트로 나가는 뷰'뿐 — 원본 dict는 건드리지 않는다."""
    stored = "맞췄어요.\n" + MARKER
    pairs = [{"id": 1, "user": "볼륨 30", "assistant": stored}]
    memory.pairs_to_messages(pairs)
    assert pairs[0]["assistant"] == stored


def test_pairs_to_messages_multi_turn_history_comes_out_clean():
    pairs = [
        {"id": 1, "user": "메모장 켜줘",
         "assistant": "켰어요!\n[도구] launch_app(name_or_path=notepad) ok"},
        {"id": 2, "user": "고마워", "assistant": "천만에요~"},
        {"id": 3, "user": "볼륨 30", "assistant": "맞췄어요.\n" + MARKER},
    ]
    msgs = memory.pairs_to_messages(pairs)
    assert [m["content"] for m in msgs if m["role"] == "assistant"] == [
        "켰어요!", "천만에요~", "맞췄어요.",
    ]
    assert not any("[도구]" in m["content"] for m in msgs)


def test_pairs_to_messages_keeps_alternation_when_marker_was_everything():
    pairs = [{"id": 1, "user": "볼륨 30", "assistant": MARKER}]
    msgs = memory.pairs_to_messages(pairs)
    assert [m["role"] for m in msgs] == ["user", "assistant"]
    assert msgs[1]["content"] == ""


def test_build_summary_messages_strips_tool_summary():
    """롤링 요약도 모델이 읽는 텍스트다 — 거르지 않으면 형식이 장기기억에 영구히 남는다."""
    pairs = [{"id": 1, "user": "볼륨 30", "assistant": "맞췄어요.\n" + MARKER}]
    msgs = memory.build_summary_messages("", pairs)
    assert "[도구]" not in msgs[1]["content"]
    assert "assistant: 맞췄어요." in msgs[1]["content"]


def test_trim_window_budget_counts_stripped_assistant():
    """예산 계산은 '실제로 보내는 텍스트' 기준이어야 한다 — 요약 줄은 세지 않는다."""
    marker_pairs = [{"id": i, "user": "aaaa", "assistant": "aaaa\n" + MARKER}
                    for i in range(1, 4)]
    plain_pairs = [{"id": i, "user": "aaaa", "assistant": "aaaa"} for i in range(1, 4)]
    tok = FakeTokenizer()
    # 저장 원문은 훨씬 길지만, 걷어낸 뒤 토큰 수는 평범한 쌍과 같아야 한다.
    assert (memory._pair_tokens(marker_pairs[0], tok)
            == memory._pair_tokens(plain_pairs[0], tok))
    # 그래서 예산 24토큰(=3쌍×8)에서 아무것도 잘리지 않는다.
    kept, new_start = memory.trim_window(marker_pairs, budget_tokens=24, tokenizer=tok)
    assert len(kept) == 3
    assert new_start is None


# ── 관찰·알림 발화(BackgroundEvent) 치환 ─────────────────────────


def test_background_event_user_constant_matches_client_contract():
    """클라 ChatLogFilter.BackgroundEventUser와 글자 단위로 같아야 한다 — 바꾸지 말 것."""
    assert memory.BACKGROUND_EVENT_USER == "System:BackgroundEvent"


def test_pairs_to_messages_replaces_background_event_user_with_note():
    pairs = [{"id": 1, "user": memory.BACKGROUND_EVENT_USER, "assistant": "새벽 2시예요, 주무세요!"}]
    out = memory.pairs_to_messages(pairs)
    assert out == [{"role": "user", "content": memory.BACKGROUND_EVENT_NOTE},
                   {"role": "assistant", "content": "새벽 2시예요, 주무세요!"}]
    assert "System:BackgroundEvent" not in out[0]["content"]


def test_pairs_to_messages_only_exact_match_is_replaced():
    pairs = [{"id": 1, "user": "System:BackgroundEvent 라고 뜨던데?", "assistant": "아, 그건 관찰 표식이에요."}]
    assert memory.pairs_to_messages(pairs)[0]["content"] == "System:BackgroundEvent 라고 뜨던데?"


def test_pair_tokens_counts_the_note_not_the_raw_marker():
    tok = FakeTokenizer()
    pair = {"id": 1, "user": memory.BACKGROUND_EVENT_USER, "assistant": "a"}
    assert memory._pair_tokens(pair, tok) == len(memory.BACKGROUND_EVENT_NOTE) + 1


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
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=3, summary="- 옛 기억")  # 24토큰 < 예산 100
    messages, summary = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.fetch_memory_state()["window_start_log_id"] == 0
    assert len(messages) == 6  # 3쌍 × user/assistant
    assert messages[0] == {"role": "user", "content": "aaaa"}
    assert summary == "- 옛 기억"


def test_fetch_chat_context_over_budget_advances_boundary(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)  # 80토큰 > 예산 40 → target 20 → 2쌍 유지
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    assert len(messages) == 4


def test_fetch_chat_context_renders_background_event_row_as_note(db, monkeypatch):
    """DB에는 마커가 남고 프롬프트 뷰에서만 고정 문구로 바뀐다(결정표 '관찰·알림 쌍')."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.insert_log(memory.BACKGROUND_EVENT_USER, "새벽이에요, 주무세요", "neutral")
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert messages[0] == {"role": "user", "content": memory.BACKGROUND_EVENT_NOTE}
    assert db.fetch_logs_after(0)[0]["user"] == memory.BACKGROUND_EVENT_USER


def test_fetch_chat_context_summary_disabled_returns_empty_summary(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=2, summary="- 기억")
    _, summary = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert summary == ""


def test_run_pending_summary_updates_on_valid_output(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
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
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    _seed(db, n_logs=10, window_start=5, summary="- 옛 기억")
    ok = memory.run_pending_summary(db, FakeTokenizer(), lambda m, t: "user: 대화체 잔재")
    assert ok is False
    state = db.fetch_memory_state()
    assert state["summary"] == "- 옛 기억"
    assert state["last_summary_log_id"] == 0


def test_run_pending_summary_noop_when_nothing_pending(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, window_start=5, last_summary=5)
    called = []
    ok = memory.run_pending_summary(db, None, lambda m, t: called.append(1))
    assert ok is False
    assert called == []


def test_run_pending_summary_noop_when_disabled(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=10, window_start=5)
    ok = memory.run_pending_summary(db, None, lambda m, t: "- 요약")
    assert ok is False
    assert db.fetch_memory_state()["last_summary_log_id"] == 0


def test_run_pending_summary_survives_llm_exception(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    _seed(db, n_logs=10, window_start=5)
    def boom(messages, max_tokens):
        raise RuntimeError("LLM down")

    ok = memory.run_pending_summary(db, None, boom)
    assert ok is False
    assert db.fetch_memory_state()["last_summary_log_id"] == 0


def test_run_pending_summary_advances_boundary_when_range_empty(db, monkeypatch):
    """구간에 로그가 없으면(삭제 등) llm 호출 없이 경계만 맞춰 재시도 루프를 막는다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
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
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "SUMMARY_MAX_TOKENS", 600)
    n = memory.SUMMARY_MAX_PAIRS + 5
    _seed(db, n_logs=n, window_start=n)
    ok = memory.run_pending_summary(db, FakeTokenizer(), lambda m, t: "- 요약")
    assert ok is True
    assert db.fetch_memory_state()["last_summary_log_id"] == memory.SUMMARY_MAX_PAIRS


def test_run_pending_summary_skips_when_already_running(db, monkeypatch):
    """요약이 이미 실행 중이면 중복 실행하지 않는다 (lost-update 방지)."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10, window_start=5)
    memory._summary_lock.acquire()
    try:
        ok = memory.run_pending_summary(db, None, lambda m, t: "- 요약")
    finally:
        memory._summary_lock.release()
    assert ok is False
    assert db.fetch_memory_state()["last_summary_log_id"] == 0


def test_fetch_chat_context_filters_marker_but_db_keeps_it(db, monkeypatch):
    """프롬프트에서는 사라지고 DB(로그 창 조회)에는 그대로 남아야 한다."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    stored = "볼륨 30으로 맞췄어요.\n" + MARKER
    db.insert_log("볼륨 30으로", stored, "neutral")

    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=2000)
    assert messages[1] == {"role": "assistant", "content": "볼륨 30으로 맞췄어요."}

    assert db.query_logs()[0]["assistant"] == stored
    assert db.fetch_logs_after(0)[0]["assistant"] == stored


# ── 사실 기억: 가시성·프롬프트 블록 ───────────────────────────────────────────


def _fact(fid, content, category="other", origin="extracted", sources=(), updated_at="2026-09-01 00:00:00"):
    return {"id": fid, "content": content, "category": category, "origin": origin,
            "sources": list(sources), "created_at": updated_at, "updated_at": updated_at}


def test_select_visible_facts_three_conditions_and_order():
    facts = [
        _fact(1, "윈도우 안", sources=[10, 12]),                  # 출처 12 > 경계 11 → 숨김
        _fact(2, "밀려남", category="plan", sources=[5, 11]),      # 전부 ≤ 11 → 보임
        _fact(3, "출처 없음", category="event"),                    # 이관된 요약 등 → 보임
        _fact(4, "직접 작성", category="profile", origin="user", sources=[99]),  # user → 항상
    ]
    out = memory.select_visible_facts(facts, window_start_log_id=11)
    assert [f["id"] for f in out] == [4, 2, 3]                  # profile → plan → event 순


def test_select_visible_facts_unknown_category_sorts_last():
    facts = [_fact(1, "a", category="weird"), _fact(2, "b", category="other")]
    assert [f["id"] for f in memory.select_visible_facts(facts, 0)] == [2, 1]


def test_format_memory_block_shape():
    facts = [_fact(1, "사용자는 서울에 산다", category="profile"),
             _fact(2, "2026-09-09 병원 예약", category="plan")]
    block = memory.format_memory_block(facts, FakeTokenizer(), max_tokens=10_000)
    assert block.startswith("[기억하고 있는 사실]\n")
    assert "- (인적사항) 사용자는 서울에 산다\n- (약속·일정) 2026-09-09 병원 예약" in block
    assert memory.format_memory_block([], FakeTokenizer(), 100) == ""


def test_format_memory_block_drops_oldest_updated_first_when_over_budget():
    facts = [_fact(1, "새것" * 10, updated_at="2026-09-03 00:00:00"),
             _fact(2, "옛것" * 10, updated_at="2026-09-01 00:00:00"),
             _fact(3, "중간" * 10, updated_at="2026-09-02 00:00:00")]
    header = len(memory.MEMORY_BLOCK_HEADER)
    line = len("- (기타) " + "새것" * 10) + 1
    # max_tokens = 2건 렌더 길이와 정확히 같음(> 비교라 2건은 통과, 3건은 초과)
    block = memory.format_memory_block(facts, FakeTokenizer(), max_tokens=header + line * 2)
    assert "옛것" not in block and "새것" in block and "중간" in block
    assert block.index("새것") < block.index("중간")            # 남은 항목은 원래 순서(id) 유지


# ── 사실 기억: 추출 프롬프트·패치 검증 ────────────────────────────────────────


def test_build_extract_messages_lists_facts_with_ids_and_dates_dialog(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    facts = [_fact(12, "사용자는 서울에 산다", category="profile"),
             _fact(15, "2026-09-09 병원 예약", category="plan", origin="user")]
    pairs = [{"id": 3, "user": "안녕", "assistant": "안녕하세요\n" + MARKER, "userTime": "2026-09-02 15:31:39"},
             {"id": 4, "user": "고양이 데려왔어", "assistant": "우와!", "userTime": "2026-09-03 02:00:00"}]
    messages = memory.build_extract_messages(facts, pairs)
    assert messages[0] == {"role": "system", "content": memory.EXTRACT_SYSTEM_PROMPT}
    body = messages[1]["content"]
    assert "[현재 기억 목록] (2/80건)" in body
    assert "#12 (인적사항) 사용자는 서울에 산다" in body
    assert "#15 (약속·일정) [직접 작성] 2026-09-09 병원 예약" in body
    assert "--- 2026-09-02 (수) ---\nuser: 안녕\nassistant: 안녕하세요\n--- 2026-09-03 (목) ---\nuser: 고양이 데려왔어" in body
    assert MARKER not in body


def test_build_extract_messages_without_facts_says_none():
    body = memory.build_extract_messages([], [{"id": 1, "user": "u", "assistant": "a", "userTime": ""}])[1]["content"]
    assert "(없음)" in body and "--- 날짜 미상 ---" in body


def test_sanitize_fact_content_rules():
    assert memory.sanitize_fact_content("  사용자는\n 서울에   산다 ", 120) == "사용자는 서울에 산다"
    assert memory.sanitize_fact_content("가" * 130, 120) == "가" * 120
    assert memory.sanitize_fact_content("   ", 120) is None
    assert memory.sanitize_fact_content(None, 120) is None
    assert memory.sanitize_fact_content("user: 대화체", 120) is None
    assert memory.sanitize_fact_content(MARKER, 120) is None


def test_validate_patch_filters_everything_the_model_may_get_wrong():
    facts = [_fact(1, "기존 사실"), _fact(2, "직접 작성", origin="user"), _fact(3, "삭제될 사실")]
    raw = {
        "add": [{"content": "기존 사실", "category": "profile"},          # 완전 중복 → 무시
                {"content": "새 사실", "category": "이상한값"},            # 분류 폴백 other
                {"content": "새 사실", "category": "event"},               # 같은 패치 안 중복 → 무시
                {"content": "  ", "category": "event"}],                   # 빈 내용 → 무시
        "update": [{"id": 2, "content": "직접 작성 갱신"},                 # user도 갱신 가능
                   {"id": 999, "content": "없는 id"},                       # 무시
                   {"id": 3, "content": "삭제와 겹침"},                    # delete 우선 → 무시
                   {"id": 1, "content": "기존 사실"}],                      # 내용 동일 → 무시
        "delete": [3, 2, 999],                                             # user(2)·없는 id 무시
    }
    patch = memory.validate_patch(raw, facts, max_count=80, max_chars=120)
    assert patch == {"add": [{"content": "새 사실", "category": "other"}],
                     "update": [{"id": 2, "content": "직접 작성 갱신"}],
                     "delete": [3]}


def test_validate_patch_enforces_total_cap_after_deletes():
    facts = [_fact(i, f"사실 {i}") for i in range(1, 4)]
    raw = {"add": [{"content": "a", "category": "other"}, {"content": "b", "category": "other"}],
           "update": [], "delete": [1]}
    patch = memory.validate_patch(raw, facts, max_count=3, max_chars=120)
    assert [a["content"] for a in patch["add"]] == ["a"]        # 3-1=2건 → 1건만 더 들어간다


def test_validate_patch_non_dict_is_empty():
    assert memory.validate_patch("garbage", [], 80, 120) == {"add": [], "update": [], "delete": []}


# ── 사실 기억: run_pending_extraction (실SQLite 왕복) ─────────────────────────


@pytest.fixture
def extract_env(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 10)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    memory._batch_failures.clear()
    return db


def _patch_json(add=(), update=(), delete=()):
    import json
    return json.dumps({"add": list(add), "update": list(update), "delete": list(delete)}, ensure_ascii=False)


def test_run_pending_extraction_disabled_or_nothing_pending(extract_env, monkeypatch):
    called = []
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    extract_env.insert_log("u", "a", "neutral")
    assert memory.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    extract_env.advance_fact_watermark(1)
    assert memory.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    assert called == []


def test_run_pending_extraction_applies_patch_with_sources_and_watermark(extract_env):
    extract_env.insert_log("고양이 데려왔어, 이름은 모카", "귀여워요!", "neutral")
    extract_env.insert_log("다음주 화요일 병원", "기억할게요", "neutral")
    seen = {}

    def fake_llm(messages):
        seen["messages"] = messages
        return _patch_json(add=[{"content": "사용자는 고양이 모카를 키운다", "category": "relationship"}])

    assert memory.run_pending_extraction(extract_env, fake_llm) is True
    facts = extract_env.fetch_facts()
    assert [(f["content"], f["sources"]) for f in facts] == [("사용자는 고양이 모카를 키운다", [1, 2])]
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 2
    assert "고양이 데려왔어" in seen["messages"][1]["content"]


def test_run_pending_extraction_skips_background_rows_but_advances_watermark(extract_env):
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제 발화", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "또 선제 발화", "neutral")
    called = []
    assert memory.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    assert called == []
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 2

    extract_env.insert_log("진짜 대화", "응답", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제", "neutral")
    memory.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    body = called[0][1]["content"]
    assert "진짜 대화" in body and "선제" not in body
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 4


def test_run_pending_extraction_cancelled_none_keeps_state_and_no_failure_count(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    assert memory.run_pending_extraction(extract_env, lambda m: None) is False
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
    assert memory._batch_failures == {}


def test_run_pending_extraction_skips_batch_after_max_failures(extract_env):
    extract_env.insert_log("u", "a", "neutral")

    def boom(messages):
        raise RuntimeError("LLM down")

    for n in (1, 2):
        assert memory.run_pending_extraction(extract_env, boom) is False
        assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
        assert memory._batch_failures == {1: n}
    assert memory.run_pending_extraction(extract_env, boom) is False       # 3회째 — 건너뜀
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 1
    assert memory._batch_failures == {}


def test_run_pending_extraction_invalid_json_counts_as_failure(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    assert memory.run_pending_extraction(extract_env, lambda m: "not json") is False
    assert memory._batch_failures == {1: 1}


def test_run_pending_extraction_success_clears_failure_count(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    memory._batch_failures[1] = 2
    assert memory.run_pending_extraction(extract_env, lambda m: _patch_json()) is True
    assert memory._batch_failures == {}


def test_run_pending_extraction_skips_when_already_running(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    memory._extract_lock.acquire()
    try:
        assert memory.run_pending_extraction(extract_env, lambda m: _patch_json()) is False
    finally:
        memory._extract_lock.release()
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0


# ── 사실 기억: 리뷰 반영(교체 패턴·중복 update·bool id·표식 제거·요일·경고 억제·적용 실패 회계) ──


def test_validate_patch_allows_add_replacing_deleted_content():
    """delete #3 + 같은 내용 add(교체 패턴) — 삭제된 사실의 내용은 중복으로 보지 않는다."""
    facts = [_fact(1, "기존"), _fact(3, "교체될 사실")]
    raw = {"add": [{"content": "교체될 사실", "category": "event"}], "update": [], "delete": [3]}
    patch = memory.validate_patch(raw, facts, max_count=80, max_chars=120)
    assert patch == {"add": [{"content": "교체될 사실", "category": "event"}], "update": [], "delete": [3]}


def test_validate_patch_duplicate_update_id_takes_first():
    facts = [_fact(1, "원래")]
    raw = {"add": [], "update": [{"id": 1, "content": "첫 갱신"}, {"id": 1, "content": "둘째 갱신"}], "delete": []}
    assert memory.validate_patch(raw, facts, 80, 120)["update"] == [{"id": 1, "content": "첫 갱신"}]


def test_validate_patch_update_to_another_facts_content_is_ignored():
    facts = [_fact(1, "사실 A"), _fact(2, "사실 B")]
    raw = {"add": [], "update": [{"id": 1, "content": "사실 B"}, {"id": 2, "content": "사실 B"}], "delete": []}
    assert memory.validate_patch(raw, facts, 80, 120)["update"] == []


def test_validate_patch_ignores_bool_ids():
    facts = [_fact(1, "사실 1")]
    raw = {"add": [], "update": [{"id": True, "content": "갱신"}], "delete": [True]}
    assert memory.validate_patch(raw, facts, 80, 120) == {"add": [], "update": [], "delete": []}


def test_sanitize_fact_content_strips_user_written_mark():
    assert memory.sanitize_fact_content("[직접 작성] 사용자는  서울에 산다", 120) == "사용자는 서울에 산다"
    assert memory.sanitize_fact_content("[직접 작성]", 120) is None


def test_build_extract_messages_unparseable_date_is_unknown():
    pairs = [{"id": 1, "user": "u", "assistant": "a", "userTime": "2026/09/03 10:00"}]
    body = memory.build_extract_messages([], pairs)[1]["content"]
    assert "--- 날짜 미상 ---" in body and "2026/09/03" not in body


def test_format_memory_block_warns_only_when_dropped_count_changes(capsys):
    memory._last_dropped_count = 0
    facts = [_fact(1, "새것" * 10, updated_at="2026-09-03 00:00:00"),
             _fact(2, "옛것" * 10, updated_at="2026-09-01 00:00:00"),
             _fact(3, "중간" * 10, updated_at="2026-09-02 00:00:00")]
    budget = len(memory.MEMORY_BLOCK_HEADER) + (len("- (기타) " + "새것" * 10) + 1) * 2
    memory.format_memory_block(facts, FakeTokenizer(), budget)
    memory.format_memory_block(facts, FakeTokenizer(), budget)
    assert capsys.readouterr().out.count("건 제외") == 1        # 같은 1건 제외 — 두 번째는 침묵
    memory.format_memory_block(facts, FakeTokenizer(), 10_000)  # 초과 없음 → 0으로 조용히 복귀
    memory.format_memory_block(facts, FakeTokenizer(), budget)
    assert capsys.readouterr().out.count("건 제외") == 1        # 0→1로 바뀌었으니 다시 찍힌다


def test_run_pending_extraction_apply_failure_counts_and_skips_after_max(extract_env, monkeypatch):
    extract_env.insert_log("u", "a", "neutral")
    monkeypatch.setattr(extract_env, "apply_fact_patch", lambda *a, **k: False)
    for n in (1, 2):
        assert memory.run_pending_extraction(extract_env, lambda m: _patch_json()) is False
        assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
        assert memory._batch_failures == {1: n}
    assert memory.run_pending_extraction(extract_env, lambda m: _patch_json()) is False   # 3회째 — 건너뜀
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 1
    assert memory._batch_failures == {}


def test_batch_failures_tracks_only_current_batch(extract_env):
    extract_env.insert_log("u1", "a1", "neutral")

    def boom(messages):
        raise RuntimeError("LLM down")

    memory.run_pending_extraction(extract_env, boom)
    assert memory._batch_failures == {1: 1}
    extract_env.advance_fact_watermark(1)                      # 배치 1이 다른 경로로 끝났다고 치고
    extract_env.insert_log("u2", "a2", "neutral")
    memory.run_pending_extraction(extract_env, boom)
    assert memory._batch_failures == {2: 1}                     # 옛 키 1은 남지 않는다
