import pytest

import Core.memory.extract as extract
import Core.memory.facts as memory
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


# ── trim_view (자비스 뷰 전용 축소 — DB 경계와 무관) ─────────────────────

def test_trim_view_under_budget_returns_all_and_none():
    pairs = _pairs(5)  # 40토큰
    kept, dropped = memory.trim_view(pairs, budget_tokens=100, tokenizer=FakeTokenizer())
    assert kept == pairs and dropped is None


def test_trim_view_drops_oldest_until_within_budget_without_half_rule():
    pairs = _pairs(10)  # 80토큰, 쌍당 8
    kept, dropped = memory.trim_view(pairs, budget_tokens=40, tokenizer=FakeTokenizer())
    assert [p["id"] for p in kept] == [6, 7, 8, 9, 10]   # 40토큰 — 절반(20)까지 자르지 않는다
    assert dropped == 5


def test_trim_view_keeps_at_least_newest_pair():
    pairs = [{"id": 1, "user": "a" * 50, "assistant": "a" * 50},
             {"id": 2, "user": "a" * 50, "assistant": "a" * 50}]
    kept, dropped = memory.trim_view(pairs, budget_tokens=10, tokenizer=FakeTokenizer())
    assert [p["id"] for p in kept] == [2] and dropped == 1


def test_trim_view_empty():
    assert memory.trim_view([], 10, None) == ([], None)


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


def _seed(db, n_logs=0, window_start=0, text="aaaa"):
    """로그 n쌍(id 1..n) + memoryState를 원하는 상태로 만든다."""
    for _ in range(n_logs):
        db.insert_log(text, text, "neutral")
    if window_start:
        db.update_memory_window_start(window_start)
    return db


def test_fetch_chat_context_under_budget_keeps_boundary(db, monkeypatch):
    """예산 이내면 경계 갱신이 없어야 한다 (매 턴 캐시 유지의 핵심)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=3)  # 24토큰 < 예산 100
    db.insert_fact("사용자는 고양이를 키운다", "relationship")
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.fetch_memory_state()["window_start_log_id"] == 0
    assert len(messages) == 6  # 3쌍 × user/assistant
    assert messages[0] == {"role": "user", "content": "aaaa"}
    assert block == memory.MEMORY_BLOCK_HEADER + "\n- (관계) 사용자는 고양이를 키운다"


def test_fetch_chat_context_over_budget_advances_boundary_and_reveals_trimmed_facts(db, monkeypatch):
    """트리밍으로 경계가 8로 전진하면, 출처가 ≤8인 사실은 **같은 턴에** 노출된다(새 경계 기준)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)  # 80토큰 > 예산 40 → target 20 → 2쌍 유지
    db.apply_fact_patch({"add": [{"content": "밀려난 사실", "category": "event"},
                                 {"content": "아직 창 안", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[8], watermark=8)
    fid_inside = db.fetch_facts()[1]["id"]
    db.apply_fact_patch({"add": [], "update": [{"id": fid_inside, "content": "아직 창 안"}], "delete": []},
                        source_log_ids=[9], watermark=9)
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    assert len(messages) == 4
    assert "밀려난 사실" in block and "아직 창 안" not in block


def test_fetch_chat_context_deducts_facts_block_from_history_budget(db, monkeypatch):
    """사실 블록이 크면 그만큼 히스토리 예산이 줄어 트리밍이 더 일찍 일어난다(스펙 2026-09-07 §2-1)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_PROMPT_MAX_TOKENS", 1500)
    _seed(db, n_logs=10)          # 80토큰; 예산 = 200×0.5 = 100 → 사실 없으면 트리밍 없음
    db.insert_fact("x" * 60, "other")   # 블록 ≈ 헤더 + "- (기타) " + 60자 > 40토큰 → 예산 < 80
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.fetch_memory_state()["window_start_log_id"] > 0     # 트리밍이 일어났다
    assert "x" * 60 in block


def test_fetch_chat_context_facts_deduction_respects_half_floor(db, monkeypatch):
    """메모+사실 차감을 합쳐도 예산은 원 예산의 절반 아래로 내려가지 않는다."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_PROMPT_MAX_TOKENS", 1500)
    _seed(db, n_logs=6)           # 48토큰; 원 예산 100, 하한 50 → 48 ≤ 50이면 트리밍 없음
    db.save_user_note("n" * 200)
    db.insert_fact("y" * 200, "other")
    memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_fetch_chat_context_facts_block_rebuilt_at_new_boundary(db, monkeypatch):
    """선차감은 옛 경계의 블록으로, 최종 블록은 트리밍 후 새 경계로 조립한다(밀려난 사실이 보인다)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)
    db.apply_fact_patch({"add": [{"content": "밀려난 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[8], watermark=8)
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    assert "밀려난 사실" in block


def test_fetch_chat_context_view_reserve_shrinks_view_but_not_db_boundary(db, monkeypatch):
    """자비스(tools 예약)는 뷰만 줄이고 update_memory_window_start를 부르지 않는다(스펙 2026-09-07 §2-8)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=10)          # 80토큰; DB 예산 100 → 트리밍 없음
    calls = []
    real = db.update_memory_window_start
    monkeypatch.setattr(db, "update_memory_window_start", lambda v: calls.append(v) or real(v))
    # 뷰 예산 = (200-120)×0.5 = 40 → 넘치므로 예산의 VIEW_CHUNK_RATIO(75% → 30)까지 한 번에 줄여 3쌍(보고서 P1 청크 규칙)
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200, view_reserve_tokens=120)
    assert len(messages) == 6 and calls == []
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_fetch_chat_context_view_reserve_zero_is_noop(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=10)
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200, view_reserve_tokens=0)
    assert len(messages) == 20


def test_fetch_chat_context_view_trim_reveals_facts_of_dropped_pairs(db, monkeypatch):
    """뷰에서 빠진 쌍(id ≤ 유효 경계)의 사실은 그 턴 블록에 보인다(스펙 §2-9)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)
    db.apply_fact_patch({"add": [{"content": "뷰에서 밀린 사실", "category": "event"},
                                 {"content": "아직 뷰 안", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[3], watermark=3)
    fid = db.fetch_facts()[1]["id"]
    db.apply_fact_patch({"add": [], "update": [{"id": fid, "content": "아직 뷰 안"}], "delete": []},
                        source_log_ids=[9], watermark=9)
    # 선차감 시점(경계 0)에는 두 사실 모두 창 안이라 블록이 비어 차감 0 → DB 예산 200 ≥ 80(트리밍 없음)
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=400, view_reserve_tokens=320)
    # 뷰 예산 = (400-320)×0.5 = 40 → VIEW_CHUNK_RATIO(75% → 30)까지 3쌍(id 8..10) → 유효 경계 7 → 출처 3 사실만 노출
    assert len(messages) == 6
    assert "뷰에서 밀린 사실" in block and "아직 뷰 안" not in block
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_fetch_chat_context_renders_background_event_row_as_note(db, monkeypatch):
    """DB에는 마커가 남고 프롬프트 뷰에서만 고정 문구로 바뀐다(결정표 '관찰·알림 쌍')."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.insert_log(memory.BACKGROUND_EVENT_USER, "새벽이에요, 주무세요", "neutral")
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert messages[0] == {"role": "user", "content": memory.BACKGROUND_EVENT_NOTE}
    assert db.fetch_logs_after(0)[0]["user"] == memory.BACKGROUND_EVENT_USER


def test_fetch_chat_context_disabled_returns_empty_block(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=2)
    db.insert_fact("직접 작성", "other")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == ""


def test_summary_symbols_are_gone():
    for name in ("SUMMARY_SYSTEM_PROMPT", "SUMMARY_MAX_PAIRS", "build_summary_messages",
                 "validate_summary", "run_pending_summary", "_summary_lock"):
        assert not hasattr(memory, name), f"{name} 잔존"


def test_fact_block_reaches_system_prompt_end_to_end(db, monkeypatch):
    """fetch_chat_context → llm_prompts._build_chat_messages 경로에서 [기억하고 있는 사실] 헤더가 system 끝에 붙는다."""
    import Core.llm.prompts as llm_prompts
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    db.insert_fact("사용자는 서울에 산다", "profile")
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    out = llm_prompts._build_chat_messages("안녕", messages, "", memory_block=block)
    assert out[0]["role"] == "system"
    assert out[0]["content"].rstrip().endswith("- (인적사항) 사용자는 서울에 산다")
    assert "[기억하고 있는 사실]" in out[0]["content"]
    assert "[과거 대화 요약]" not in out[0]["content"]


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


def test_format_memory_block_never_drops_user_origin_facts():
    """상한 초과 시 추출 항목만 오래된 순으로 빠지고, 직접 작성(origin=user) 항목은 남는다(2026-09-07 결정)."""
    facts = [_fact(1, "직접" * 10, origin="user", updated_at="2026-08-01 00:00:00"),   # 가장 오래됐지만 user
             _fact(2, "추출A" * 10, updated_at="2026-09-01 00:00:00"),
             _fact(3, "추출B" * 10, updated_at="2026-09-02 00:00:00")]
    header = len(memory.MEMORY_BLOCK_HEADER)
    line = len("- (기타) " + "추출A" * 10) + 1
    block = memory.format_memory_block(facts, FakeTokenizer(), max_tokens=header + line * 2)
    assert "직접" in block and "추출B" in block and "추출A" not in block


def test_format_memory_block_user_only_over_budget_keeps_all():
    """직접 작성 항목만으로 상한을 넘어도 하나도 빼지 않는다(경고 없음)."""
    facts = [_fact(i, f"직접{i}" * 10, origin="user") for i in range(1, 4)]
    block = memory.format_memory_block(facts, FakeTokenizer(), max_tokens=10)
    assert all(f"직접{i}" in block for i in range(1, 4))


# ── 사실 기억: 추출 프롬프트·패치 검증 ────────────────────────────────────────


def test_build_extract_messages_lists_facts_with_ids_and_dates_dialog(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    facts = [_fact(12, "사용자는 서울에 산다", category="profile"),
             _fact(15, "2026-09-09 병원 예약", category="plan", origin="user")]
    pairs = [{"id": 3, "user": "안녕", "assistant": "안녕하세요\n" + MARKER, "userTime": "2026-09-02 15:31:39"},
             {"id": 4, "user": "고양이 데려왔어", "assistant": "우와!", "userTime": "2026-09-03 02:00:00"}]
    messages = extract.build_extract_messages(facts, pairs)
    assert messages[0] == {"role": "system", "content": extract.EXTRACT_SYSTEM_PROMPT}
    body = messages[1]["content"]
    assert "[현재 기억 목록] (2/80건)" in body
    assert "#12 (인적사항) 사용자는 서울에 산다" in body
    assert "#15 (약속·일정) [직접 작성] 2026-09-09 병원 예약" in body
    assert "--- 2026-09-02 (수) ---\nuser: 안녕\nassistant: 안녕하세요\n--- 2026-09-03 (목) ---\nuser: 고양이 데려왔어" in body
    assert MARKER not in body


def test_build_extract_messages_without_facts_says_none():
    body = extract.build_extract_messages([], [{"id": 1, "user": "u", "assistant": "a", "userTime": ""}])[1]["content"]
    assert "(없음)" in body and "--- 날짜 미상 ---" in body


def test_sanitize_fact_content_rules():
    assert extract.sanitize_fact_content("  사용자는\n 서울에   산다 ", 120) == "사용자는 서울에 산다"
    assert extract.sanitize_fact_content("가" * 130, 120) == "가" * 120
    assert extract.sanitize_fact_content("   ", 120) is None
    assert extract.sanitize_fact_content(None, 120) is None
    assert extract.sanitize_fact_content("user: 대화체", 120) is None
    assert extract.sanitize_fact_content(MARKER, 120) is None


def test_validate_patch_filters_everything_the_model_may_get_wrong():
    facts = [_fact(1, "기존 사실"), _fact(2, "직접 작성", origin="user"), _fact(3, "삭제될 사실")]
    raw = {
        "add": [{"content": "기존 사실", "category": "profile"},          # 완전 중복 → 무시
                {"content": "새 사실", "category": "이상한값"},            # 분류 폴백 other
                {"content": "새 사실", "category": "event"},               # 같은 패치 안 중복 → 무시
                {"content": "  ", "category": "event"}],                   # 빈 내용 → 무시
        "update": [{"id": 2, "content": "직접 작성 갱신"},                 # user는 갱신 불가 → 무시
                   {"id": 999, "content": "없는 id"},                       # 무시
                   {"id": 3, "content": "삭제와 겹침"},                    # delete 우선 → 무시
                   {"id": 1, "content": "기존 사실"}],                      # 내용 동일 → 무시
        "delete": [3, 2, 999],                                             # user(2)·없는 id 무시
    }
    patch = extract.validate_patch(raw, facts, max_count=80, max_chars=120)
    assert patch == {"add": [{"content": "새 사실", "category": "other"}],
                     "update": [],
                     "delete": [3]}


def test_validate_patch_enforces_total_cap_after_deletes():
    facts = [_fact(i, f"사실 {i}") for i in range(1, 4)]
    raw = {"add": [{"content": "a", "category": "other"}, {"content": "b", "category": "other"}],
           "update": [], "delete": [1]}
    patch = extract.validate_patch(raw, facts, max_count=3, max_chars=120)
    assert [a["content"] for a in patch["add"]] == ["a"]        # 3-1=2건 → 1건만 더 들어간다


def test_validate_patch_non_dict_is_empty():
    assert extract.validate_patch("garbage", [], 80, 120) == {"add": [], "update": [], "delete": []}


# ── 사실 기억: run_pending_extraction (실SQLite 왕복) ─────────────────────────


@pytest.fixture
def extract_env(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 10)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    extract._batch_failures.clear()
    return db


def _patch_json(add=(), update=(), delete=()):
    import json
    return json.dumps({"add": list(add), "update": list(update), "delete": list(delete)}, ensure_ascii=False)


def test_run_pending_extraction_disabled_or_nothing_pending(extract_env, monkeypatch):
    called = []
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    extract_env.insert_log("u", "a", "neutral")
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    extract_env.advance_fact_watermark(1)
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    assert called == []


def test_run_pending_extraction_applies_patch_with_sources_and_watermark(extract_env):
    extract_env.insert_log("고양이 데려왔어, 이름은 모카", "귀여워요!", "neutral")
    extract_env.insert_log("다음주 화요일 병원", "기억할게요", "neutral")
    seen = {}

    def fake_llm(messages):
        seen["messages"] = messages
        return _patch_json(add=[{"content": "사용자는 고양이 모카를 키운다", "category": "relationship"}])

    assert extract.run_pending_extraction(extract_env, fake_llm) is True
    facts = extract_env.fetch_facts()
    assert [(f["content"], f["sources"]) for f in facts] == [("사용자는 고양이 모카를 키운다", [1, 2])]
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 2
    assert "고양이 데려왔어" in seen["messages"][1]["content"]


def test_run_pending_extraction_skips_background_rows_but_advances_watermark(extract_env):
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제 발화", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "또 선제 발화", "neutral")
    called = []
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    assert called == []
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 2

    extract_env.insert_log("진짜 대화", "응답", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "뒤 발화", "neutral")
    extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    body = called[0][1]["content"]
    assert "진짜 대화" in body and "뒤 발화" not in body
    assert "assistant(먼저 건넨 말): 또 선제 발화" in body      # 직전 배경 행은 맥락으로(observe-memory §3-4)
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 4


def test_run_pending_extraction_skips_over_all_background_batches_in_one_call(extract_env, monkeypatch):
    """관찰 발화만인 배치가 앞에 여러 개 쌓여 있어도 한 번의 호출로 실제 대화 배치까지 도달한다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 2)
    for _ in range(5):
        extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제", "neutral")
    extract_env.insert_log("진짜 대화", "응답", "neutral")
    called = []
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json()) is True
    assert len(called) == 1 and "진짜 대화" in called[0][1]["content"]
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 6


def test_run_pending_extraction_skip_limit_stops_and_resumes_next_call(extract_env, monkeypatch):
    """배경 배치 건너뛰기 상한에 닿으면 False로 끝나되 워터마크는 전진해 다음 호출이 이어간다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 2)
    monkeypatch.setattr(extract, "MEMORY_SKIP_BATCH_LIMIT", 2)
    for _ in range(5):
        extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제", "neutral")
    extract_env.insert_log("진짜 대화", "응답", "neutral")
    called = []
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json()) is False
    assert called == []
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 4
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json()) is True
    assert len(called) == 1 and extract_env.fetch_memory_state()["last_fact_log_id"] == 6


def test_run_pending_extraction_cancelled_none_keeps_state_and_no_failure_count(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    assert extract.run_pending_extraction(extract_env, lambda m: None) is False
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
    assert extract._batch_failures == {}


def test_run_pending_extraction_skips_batch_after_max_failures(extract_env):
    extract_env.insert_log("u", "a", "neutral")

    def boom(messages):
        raise RuntimeError("LLM down")

    for n in (1, 2):
        assert extract.run_pending_extraction(extract_env, boom) is False
        assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
        assert extract._batch_failures == {1: n}
    assert extract.run_pending_extraction(extract_env, boom) is False       # 3회째 — 건너뜀
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 1
    assert extract._batch_failures == {}


def test_run_pending_extraction_discards_patch_when_logs_cleared_during_llm_call(extract_env):
    """LLM 호출 중 로그 전체 삭제(워터마크 0 리셋) — 패치는 폐기하되 실패로 세지 않는다."""
    extract_env.insert_log("u1", "a1", "neutral")
    extract_env.insert_log("u2", "a2", "neutral")
    assert extract.run_pending_extraction(extract_env, lambda m: _patch_json()) is True   # 워터마크 2
    extract_env.insert_log("u3", "a3", "neutral")

    def clear_then_patch(messages):
        assert extract_env.delete_all_logs() is True                # 동시 삭제 시뮬레이션 → 워터마크 0
        return _patch_json(add=[{"content": "지워진 로그 기반 사실", "category": "other"}])

    assert extract.run_pending_extraction(extract_env, clear_then_patch) is False
    assert extract_env.fetch_facts() == []
    assert extract._batch_failures == {}
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0


def test_run_pending_extraction_invalid_json_counts_as_failure(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    assert extract.run_pending_extraction(extract_env, lambda m: "not json") is False
    assert extract._batch_failures == {1: 1}


def test_run_pending_extraction_success_clears_failure_count(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    extract._batch_failures[1] = 2
    assert extract.run_pending_extraction(extract_env, lambda m: _patch_json()) is True
    assert extract._batch_failures == {}


def test_run_pending_extraction_skips_when_already_running(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    extract._extract_lock.acquire()
    try:
        assert extract.run_pending_extraction(extract_env, lambda m: _patch_json()) is False
    finally:
        extract._extract_lock.release()
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0


# ── 사실 기억: API 모드 묶음 추출(보고서 P4) — min_pairs 미만이면 LLM 없이 미룬다 ─────────────────

def test_run_pending_extraction_defers_below_min_pairs(extract_env):
    """새 쌍이 min_pairs 미만이면 LLM을 부르지 않고 meta["deferred"]로 알린다 — 워터마크·실패 회계는 그대로."""
    extract_env.insert_log("u1", "a1", "neutral")
    called, meta = [], {}
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json(),
                                          min_pairs=3, meta=meta) is False
    assert called == [] and meta.get("deferred") is True
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
    assert extract._batch_failures == {}


def test_run_pending_extraction_runs_once_min_pairs_are_waiting(extract_env):
    for i in range(3):
        extract_env.insert_log(f"u{i}", f"a{i}", "neutral")
    called, meta = [], {}
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json(),
                                          min_pairs=3, meta=meta) is True
    assert len(called) == 1 and not meta.get("deferred")
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 3


def test_run_pending_extraction_full_window_runs_below_min_pairs(extract_env, monkeypatch):
    """배치 창(MEMORY_EXTRACT_MAX_PAIRS)이 관찰 행과 섞여 꽉 찼으면 쌍이 min_pairs에 못 미쳐도 추출한다 —
    창 밖의 쌍은 이 배치에 들어올 수 없어 기다려도 늘지 않는다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 4)
    extract_env.insert_log("u1", "a1", "neutral")
    for _ in range(3):
        extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제", "neutral")
    extract_env.insert_log("u2", "a2", "neutral")           # 창(4행) 밖
    called = []
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json(), min_pairs=3) is True
    assert len(called) == 1 and extract_env.fetch_memory_state()["last_fact_log_id"] == 4


def test_run_pending_extraction_default_min_pairs_is_one(extract_env):
    """로컬 모드(기본값 1)는 지금대로 1쌍이어도 추출한다."""
    extract_env.insert_log("u1", "a1", "neutral")
    called = []
    assert extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json()) is True
    assert len(called) == 1


# ── 사실 기억: 리뷰 반영(교체 패턴·중복 update·bool id·표식 제거·요일·경고 억제·적용 실패 회계) ──


def test_validate_patch_allows_add_replacing_deleted_content():
    """delete #3 + 같은 내용 add(교체 패턴) — 삭제된 사실의 내용은 중복으로 보지 않는다."""
    facts = [_fact(1, "기존"), _fact(3, "교체될 사실")]
    raw = {"add": [{"content": "교체될 사실", "category": "event"}], "update": [], "delete": [3]}
    patch = extract.validate_patch(raw, facts, max_count=80, max_chars=120)
    assert patch == {"add": [{"content": "교체될 사실", "category": "event"}], "update": [], "delete": [3]}


def test_validate_patch_duplicate_update_id_takes_first():
    facts = [_fact(1, "원래")]
    raw = {"add": [], "update": [{"id": 1, "content": "첫 갱신"}, {"id": 1, "content": "둘째 갱신"}], "delete": []}
    assert extract.validate_patch(raw, facts, 80, 120)["update"] == [{"id": 1, "content": "첫 갱신"}]


def test_validate_patch_update_to_another_facts_content_is_ignored():
    facts = [_fact(1, "사실 A"), _fact(2, "사실 B")]
    raw = {"add": [], "update": [{"id": 1, "content": "사실 B"}, {"id": 2, "content": "사실 B"}], "delete": []}
    assert extract.validate_patch(raw, facts, 80, 120)["update"] == []


def test_validate_patch_ignores_bool_ids():
    facts = [_fact(1, "사실 1")]
    raw = {"add": [], "update": [{"id": True, "content": "갱신"}], "delete": [True]}
    assert extract.validate_patch(raw, facts, 80, 120) == {"add": [], "update": [], "delete": []}


def test_sanitize_fact_content_strips_user_written_mark():
    assert extract.sanitize_fact_content("[직접 작성] 사용자는  서울에 산다", 120) == "사용자는 서울에 산다"
    assert extract.sanitize_fact_content("[직접 작성]", 120) is None


def test_build_extract_messages_unparseable_date_is_unknown():
    pairs = [{"id": 1, "user": "u", "assistant": "a", "userTime": "2026/09/03 10:00"}]
    body = extract.build_extract_messages([], pairs)[1]["content"]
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
        assert extract.run_pending_extraction(extract_env, lambda m: _patch_json()) is False
        assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
        assert extract._batch_failures == {1: n}
    assert extract.run_pending_extraction(extract_env, lambda m: _patch_json()) is False   # 3회째 — 건너뜀
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 1
    assert extract._batch_failures == {}


def test_batch_failures_tracks_only_current_batch(extract_env):
    extract_env.insert_log("u1", "a1", "neutral")

    def boom(messages):
        raise RuntimeError("LLM down")

    extract.run_pending_extraction(extract_env, boom)
    assert extract._batch_failures == {1: 1}
    extract_env.advance_fact_watermark(1)                      # 배치 1이 다른 경로로 끝났다고 치고
    extract_env.insert_log("u2", "a2", "neutral")
    extract.run_pending_extraction(extract_env, boom)
    assert extract._batch_failures == {2: 1}                     # 옛 키 1은 남지 않는다


# ── 사용자 메모 블록 ─────────────────────────────────────────────────────────


def test_format_user_note_block():
    assert memory.format_user_note_block("") == ""
    assert memory.format_user_note_block("  \n ") == ""
    block = memory.format_user_note_block("  고양이 이름은 복실이\n생일은 6월  ")
    assert block == memory.USER_NOTE_BLOCK_HEADER + "\n고양이 이름은 복실이\n생일은 6월"


def test_fetch_chat_context_puts_user_note_before_facts(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.save_user_note("고양이 이름은 복실이")
    db.insert_fact("사용자는 서울에 산다", "profile")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block.startswith(memory.USER_NOTE_BLOCK_HEADER + "\n고양이 이름은 복실이\n\n" + memory.MEMORY_BLOCK_HEADER)
    assert block.endswith("- (인적사항) 사용자는 서울에 산다")


def test_fetch_chat_context_user_note_alone_and_disabled(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.save_user_note("메모만")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == memory.USER_NOTE_BLOCK_HEADER + "\n메모만"
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == ""


def test_build_extract_messages_includes_user_note_read_only(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    pairs = [{"id": 1, "user": "u", "assistant": "a", "userTime": "2026-09-03 00:00:00"}]
    body = extract.build_extract_messages([], pairs, user_note="고양이 이름은 복실이")[1]["content"]
    assert body.index("[사용자가 직접 남긴 기억") < body.index("[현재 기억 목록]")
    assert "편집 불가" in body and "고양이 이름은 복실이" in body
    assert "[사용자가 직접 남긴 기억" not in extract.build_extract_messages([], pairs)[1]["content"]
    assert "[사용자가 직접 남긴 기억]에 이미 있는 내용은 add하지 않습니다" in extract.EXTRACT_SYSTEM_PROMPT


def test_run_pending_extraction_passes_user_note_to_prompt(extract_env):
    extract_env.save_user_note("고양이 이름은 복실이")
    extract_env.insert_log("u", "a", "neutral")
    seen = {}
    extract.run_pending_extraction(extract_env, lambda m: seen.setdefault("m", m) or _patch_json())
    assert "고양이 이름은 복실이" in seen["m"][1]["content"]


def test_validate_patch_ignores_update_on_user_fact():
    facts = [_fact(2, "직접 작성", origin="user")]
    patch = extract.validate_patch({"add": [], "update": [{"id": 2, "content": "고침"}], "delete": []}, facts, 80, 120)
    assert patch["update"] == []


# ── 사용자 메모: 히스토리 예산 차감·완전 중복 add 무시·공백 메모 (리뷰 반영) ─────


def test_fetch_chat_context_whitespace_note_yields_facts_block_only(db, monkeypatch):
    """공백만인 메모는 블록을 만들지 않는다 — 결과는 사실 블록만(선행 빈 줄 없음)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.save_user_note("  \n ")
    db.insert_fact("사용자는 서울에 산다", "profile")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == memory.MEMORY_BLOCK_HEADER + "\n- (인적사항) 사용자는 서울에 산다"


def test_fetch_chat_context_user_note_tokens_are_deducted_from_history_budget(db, monkeypatch):
    """메모 블록 토큰만큼 히스토리 예산이 줄어 같은 로그에서도 트리밍이 더 일찍 일어난다."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)                                            # 80토큰, 예산 150 → 경계 유지
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=300)
    assert db.fetch_memory_state()["window_start_log_id"] == 0 and len(messages) == 20
    # 메모 블록을 정확히 72토큰으로 → 예산 150-72=78 < 80 → target 39 → 4쌍(32토큰) 유지, 경계 6
    note = "가" * (72 - len(memory.USER_NOTE_BLOCK_HEADER) - 1)
    assert len(memory.format_user_note_block(note)) == 72
    db.save_user_note(note)
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=300)
    assert db.fetch_memory_state()["window_start_log_id"] == 6
    assert len(messages) == 8
    assert block.startswith(memory.USER_NOTE_BLOCK_HEADER)


def test_fetch_chat_context_user_note_deduction_keeps_half_budget_floor(db, monkeypatch):
    """메모가 아무리 길어도 히스토리 예산은 원 예산의 절반 아래로 내려가지 않는다."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)                                            # 80토큰, 예산 150
    db.save_user_note("가" * 2000)                                   # 하한 없으면 예산 음수 → 1쌍만 남을 것
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=300)
    # 하한 75 < 80 → target 37 → 4쌍(32토큰) 유지
    assert db.fetch_memory_state()["window_start_log_id"] == 6 and len(messages) == 8


def test_fetch_chat_context_note_does_not_touch_budget_when_memory_disabled(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=10)
    db.save_user_note("가" * 2000)
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=300)
    assert db.fetch_memory_state()["window_start_log_id"] == 0 and len(messages) == 20 and block == ""


def test_validate_patch_ignores_add_identical_to_a_user_note_line():
    """메모의 한 줄과 완전히 같은 add는 무시(정제 후 비교), 다른 내용은 채택. 근사 일치는 범위 밖."""
    raw = {"add": [{"content": "  고양이 이름은   복실이 ", "category": "relationship"},
                   {"content": "고양이 이름은 복실이다", "category": "relationship"},
                   {"content": "사용자는 서울에 산다", "category": "profile"}], "update": [], "delete": []}
    patch = extract.validate_patch(raw, [], 80, 120, user_note="고양이 이름은 복실이\n\n생일은 6월")
    assert [a["content"] for a in patch["add"]] == ["고양이 이름은 복실이다", "사용자는 서울에 산다"]
    # 기본값(메모 없음)이면 종전과 같다
    assert len(extract.validate_patch(raw, [], 80, 120)["add"]) == 3


def test_run_pending_extraction_drops_add_duplicating_user_note(extract_env):
    extract_env.save_user_note("고양이 이름은 복실이")
    extract_env.insert_log("u", "a", "neutral")
    extract.run_pending_extraction(extract_env, lambda m: _patch_json(
        add=[{"content": "고양이 이름은 복실이", "category": "relationship"},
             {"content": "사용자는 서울에 산다", "category": "profile"}]))
    assert [f["content"] for f in extract_env.fetch_facts()] == ["사용자는 서울에 산다"]


# ── 리얼톡 발화용 기억 블록 (스펙 2026-09-11 observe-memory §3-1) ─────────────

def test_background_memory_block_shows_all_facts_even_inside_history_window(db, monkeypatch):
    """채팅은 창 안 원문이 있는 사실을 숨기지만, 리얼톡은 히스토리가 없으니 전부 노출한다."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.insert_log("나 솔로야", "그렇군요", "neutral")
    db.apply_fact_patch({"add": [{"content": "사용자는 연애 중이 아니다", "category": "relationship"}],
                         "update": [], "delete": []}, [1], 1)
    db.insert_fact("사용자는 고양이 모카를 키운다", "relationship")
    db.save_user_note("생일은 6월 2일")
    block = memory.fetch_background_memory_block(db, FakeTokenizer())
    assert block.startswith(memory.USER_NOTE_BLOCK_HEADER)
    assert "생일은 6월 2일" in block
    assert memory.MEMORY_BLOCK_HEADER in block
    assert block.index("생일은 6월 2일") < block.index(memory.MEMORY_BLOCK_HEADER)
    assert "사용자는 연애 중이 아니다" in block and "사용자는 고양이 모카를 키운다" in block


def test_background_memory_block_is_read_only(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=3, window_start=1)
    db.insert_fact("사실", "other")
    before = db.fetch_memory_state()
    memory.fetch_background_memory_block(db, FakeTokenizer())
    assert db.fetch_memory_state() == before


def test_background_memory_block_empty_when_nothing_or_disabled(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    assert memory.fetch_background_memory_block(db, FakeTokenizer()) == ""
    db.insert_fact("사실", "other")
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    assert memory.fetch_background_memory_block(db, FakeTokenizer()) == ""


# ── 추출기 lead-in (스펙 2026-09-11 observe-memory §3-4) ─────────────────────

def test_extract_prompt_explains_lead_in_line():
    assert "assistant(먼저 건넨 말):" in extract.EXTRACT_SYSTEM_PROMPT
    assert "사실을 뽑지 않습니다" in extract.EXTRACT_SYSTEM_PROMPT


def test_build_extract_messages_renders_lead_in_before_user_line():
    pairs = [{"id": 2, "user": "내가 연애하면 너는 없었어", "assistant": "아하!", "userTime": "2026-09-11 10:01:00",
              "lead_in": "카톡 보시네요? 연애중이세요?"}]
    body = extract.build_extract_messages([], pairs)[1]["content"]
    lines = body.splitlines()
    i = lines.index("assistant(먼저 건넨 말): 카톡 보시네요? 연애중이세요?")
    assert lines[i - 1].startswith("--- 2026-09-11")
    assert lines[i + 1] == "user: 내가 연애하면 너는 없었어"


def _lead_in_body(extract_env, bg_time, user_time, bg_text="카톡 보시네요? 연애중이세요?"):
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, bg_text, "neutral", bg_time, bg_time)
    extract_env.insert_log("내가 연애하면 너는 없었어", "아하!", "neutral", user_time, user_time)
    called = []
    extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json(
        add=[{"content": "사용자는 연애 중이 아니다", "category": "relationship"}]))
    return called[0][1]["content"]


def test_lead_in_attached_within_batch_and_not_a_source(extract_env):
    body = _lead_in_body(extract_env, "2026-09-11 10:00:00", "2026-09-11 10:01:00")
    assert "assistant(먼저 건넨 말): 카톡 보시네요? 연애중이세요?\nuser: 내가 연애하면 너는 없었어" in body
    assert [f["sources"] for f in extract_env.fetch_facts()] == [[2]]


def test_lead_in_not_attached_after_max_gap(extract_env):
    body = _lead_in_body(extract_env, "2026-09-11 09:00:00", "2026-09-11 10:00:01")
    assert "먼저 건넨 말" not in body


def test_lead_in_found_before_watermark_for_first_row(extract_env):
    """배경 행이 이전 추출에서 워터마크 뒤로 넘어갔어도 배치 첫 사용자 쌍의 lead-in으로 붙는다."""
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "카톡 보시네요?", "neutral",
                           "2026-09-11 10:00:00", "2026-09-11 10:00:00")
    extract_env.advance_fact_watermark(1)
    extract_env.insert_log("응 여친이랑", "오!", "neutral", "2026-09-11 10:02:00", "2026-09-11 10:02:00")
    called = []
    extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    assert "assistant(먼저 건넨 말): 카톡 보시네요?\nuser: 응 여친이랑" in called[0][1]["content"]


def test_lead_in_only_from_background_row_and_strips_cancel_marker(extract_env):
    extract_env.insert_log("평범한 질문", "평범한 답", "neutral", "2026-09-11 10:00:00", "2026-09-11 10:00:00")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, f"잘린 발화\n{memory.CANCELLED_MARKER_PREFIX} 중단", "neutral",
                           "2026-09-11 10:01:00", "2026-09-11 10:01:00")
    extract_env.insert_log("대답", "응", "neutral", "2026-09-11 10:02:00", "2026-09-11 10:02:00")
    called = []
    extract.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    body = called[0][1]["content"]
    assert body.count("먼저 건넨 말") == 1                    # 첫 쌍 앞(없음)·셋째 쌍 앞(배경)만
    assert "assistant(먼저 건넨 말): 잘린 발화\nuser: 대답" in body
    assert memory.CANCELLED_MARKER_PREFIX not in body


# ── 도구 왕복 복원 뷰(스펙 2026-09-24 jarvis-history-replay §4) ─────────────────
# 자비스 턴은 tool_calls·도구 결과를 toolTurn 컬럼에 남기고, 자비스 프롬프트 히스토리는 그것을
# 학습 데이터와 같은 user → assistant(tool_calls) → tool → assistant 구조로 되살린다. 기본 뷰(일반 채팅)는 종전 그대로.

def _turn_json(final="켰어요!"):
    import Core.memory.tool_turn as tt
    msgs = [{"role": "assistant", "content": "", "tool_calls": [
                {"id": "t1", "type": "function",
                 "function": {"name": "launch_app", "arguments": '{"name_or_path": "notepad"}'}}]},
            {"role": "tool", "tool_call_id": "t1", "content": '{"ok": true, "output": "done"}'}]
    return tt.serialize_tool_turn(msgs, final)


def test_pairs_to_messages_replays_tool_turn_when_asked():
    pairs = [{"id": 1, "user": "메모장 켜줘", "assistant": "앱 켤게요 켰어요!\n" + MARKER,
              "toolTurn": _turn_json("켰어요!")}]
    msgs = memory.pairs_to_messages(pairs, replay_tools=True)
    assert [m["role"] for m in msgs] == ["user", "assistant", "tool", "assistant"]
    assert msgs[0] == {"role": "user", "content": "메모장 켜줘"}
    assert msgs[1]["tool_calls"][0]["function"]["name"] == "launch_app"
    assert msgs[2]["tool_call_id"] == "t1"
    assert msgs[3] == {"role": "assistant", "content": "켰어요!"}     # 서버 한마디가 붙은 로그 원문이 아니라 모델 본문


def test_pairs_to_messages_default_view_ignores_tool_turn():
    """일반 채팅 뷰는 종전과 같다 — 클라 실행 도구가 프롬프트에 없는 턴에 tool_calls를 보여 주지 않는다."""
    pairs = [{"id": 1, "user": "메모장 켜줘", "assistant": "앱 켤게요 켰어요!\n" + MARKER, "toolTurn": _turn_json()}]
    assert memory.pairs_to_messages(pairs) == [{"role": "user", "content": "메모장 켜줘"},
                                               {"role": "assistant", "content": "앱 켤게요 켰어요!"}]


def test_pairs_to_messages_replay_falls_back_to_plain_pair_when_tool_turn_missing_or_broken():
    pairs = [{"id": 1, "user": "u1", "assistant": "a1", "toolTurn": None},
             {"id": 2, "user": "u2", "assistant": "a2", "toolTurn": "garbage"},
             {"id": 3, "user": "u3", "assistant": "a3"}]
    msgs = memory.pairs_to_messages(pairs, replay_tools=True)
    assert [m["role"] for m in msgs] == ["user", "assistant"] * 3
    assert [m["content"] for m in msgs] == ["u1", "a1", "u2", "a2", "u3", "a3"]


def test_pairs_to_messages_replay_keeps_background_event_note():
    pairs = [{"id": 1, "user": memory.BACKGROUND_EVENT_USER, "assistant": "새벽이에요, 주무세요!", "toolTurn": None}]
    assert memory.pairs_to_messages(pairs, replay_tools=True)[0]["content"] == memory.BACKGROUND_EVENT_NOTE


def test_history_block_sizes_follow_user_boundaries():
    pairs = [{"id": 1, "user": "u1", "assistant": "a1", "toolTurn": _turn_json()},
             {"id": 2, "user": "u2", "assistant": "a2", "toolTurn": None},
             {"id": 3, "user": "u3", "assistant": "a3", "toolTurn": _turn_json()}]
    msgs = memory.pairs_to_messages(pairs, replay_tools=True)
    assert memory.history_block_sizes(msgs) == [4, 2, 4]
    assert memory.history_block_sizes(memory.pairs_to_messages(pairs)) == [2, 2, 2]
    assert memory.history_block_sizes([]) == []


def test_pair_tokens_count_replay_only_when_replaying():
    tok = FakeTokenizer()
    pair = {"id": 1, "user": "aaaa", "assistant": "bbbb\n" + MARKER, "toolTurn": _turn_json("bbbb")}
    plain = memory._pair_tokens(pair, tok)
    assert plain == 8
    assert memory._pair_tokens(pair, tok, replay_tools=True) > plain + len("launch_app")


def test_trim_window_ignores_replay_size():
    """DB 경계는 모드와 무관하게 평문 크기로만 움직인다(스펙 2026-09-07 §2-8) — 복원 뷰가 커도 경계는 그대로."""
    tok = FakeTokenizer()
    pairs = [{"id": i, "user": "aaaa", "assistant": "aaaa", "toolTurn": _turn_json("aaaa")} for i in range(1, 4)]
    kept, new_start = memory.trim_window(pairs, budget_tokens=24, tokenizer=tok)
    assert len(kept) == 3 and new_start is None


def test_fetch_chat_context_replay_returns_tool_messages_and_trims_view_by_replay_size(db, monkeypatch):
    """복원 뷰는 tool 메시지를 포함하고, 뷰 축소는 복원 크기로 센다 — DB 경계는 그대로."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    for _ in range(10):            # 평문 8토큰/쌍 → 80 < 예산 100 → DB 트리밍 없음
        db.insert_log("aaaa", "aaaa", "neutral", tool_turn=_turn_json("aaaa"))
    plain, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert len(plain) == 20 and not any(m["role"] == "tool" for m in plain)

    replay, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200, replay_tools=True)
    assert any(m["role"] == "tool" for m in replay)
    blocks = memory.history_block_sizes(replay)
    assert 1 <= len(blocks) < 10 and all(b == 4 for b in blocks)     # 복원 크기(≈100토큰/쌍)로 뷰가 줄었다
    assert replay[0]["role"] == "user" and replay[-1]["role"] == "assistant"
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_fetch_chat_context_replay_view_trim_reveals_facts_of_dropped_pairs(db, monkeypatch):
    """복원 뷰에서 밀려난 쌍의 사실은 그 턴에 노출된다(스펙 2026-09-07 §2-9와 같은 규칙)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    for _ in range(10):
        db.insert_log("aaaa", "aaaa", "neutral", tool_turn=_turn_json("aaaa"))
    db.apply_fact_patch({"add": [{"content": "첫 쌍의 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    _, block_plain = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=400)
    assert "첫 쌍의 사실" not in block_plain                       # 평문 뷰엔 원문이 창 안 → 숨김
    _, block_replay = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=400, replay_tools=True)
    assert "첫 쌍의 사실" in block_replay                          # 복원 뷰에서 밀려남 → 노출


# ── 프롬프트 뷰 시작점 고정(보고서 P1) ─────────────────────────────────────────
# 자비스 뷰는 매 턴 "예산 안에 드는 가장 긴 꼬리"를 새로 구해 히스토리 첫 메시지가 턴마다 바뀌었다 — llama-server KV
# 프리픽스가 깨져 매 턴 약 3,200토큰을 다시 평가했다. 이제 모드(도구 구성)별 시작점을 기억해 두고, 뷰가 예산을 넘을
# 때만 예산의 VIEW_CHUNK_RATIO(75%)까지 한 번에 줄여 옮긴다. DB 경계가 시작점을 지나거나 그 뒤 로그가 사라지면 다시 계산한다.

def _seed_numbered(db, start, end):
    """id 순서대로 u001/a001… 4글자 쌍(쌍당 8토큰)을 넣는다 — 뷰 첫 메시지로 시작점을 알아본다(새 DB는 id가 1부터)."""
    for i in range(start, end + 1):
        db.insert_log(f"u{i:03d}", f"a{i:03d}", "neutral")


def _view(db, **kw):
    """뷰 예산 (400-320)×0.5 = 40 · DB 예산 200 — 쌍 8토큰이라 뷰 5쌍, DB 25쌍. 넘치면 VIEW_CHUNK_RATIO까지 줄여 3쌍이 남는다
    (비율 0.6~0.79 — 아래 시험의 u008 같은 기대값은 이 3쌍 기준)."""
    kw.setdefault("view_reserve_tokens", 320)
    return memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=400, **kw)


def _kept_after_guard_chunk(n_pairs, pair_tokens):
    """note_guard_drop의 청크 규칙 — 같은 크기(pair_tokens) n쌍을 합계의 VIEW_CHUNK_RATIO 이하로 줄이면 남는 쌍 수(최소 1).
    기대값을 비율 상수로 적어 두려고 쓴다 — 비율을 조정해도(사용자 결정 G19: 60% → 75%) 시험이 따라온다."""
    return max(1, int(n_pairs * pair_tokens * memory.VIEW_CHUNK_RATIO) // pair_tokens)


@pytest.fixture
def view_env(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    return db


def test_view_start_is_pinned_across_turns_and_jumps_only_on_overflow(view_env):
    db = view_env
    _seed_numbered(db, 1, 10)                  # 80토큰 — 뷰 예산 40을 넘는다
    firsts = []
    for turn in range(11, 16):
        messages, _ = _view(db)
        firsts.append(messages[0]["content"])
        _seed_numbered(db, turn, turn)           # 턴이 끝나 로그 한 쌍이 붙는다
    # 첫 턴: VIEW_CHUNK_RATIO(75% → 30)까지 → 8..10. 다음 두 턴은 같은 시작점(32·40 ≤ 40), 넘친 턴에 한 번에 11..13으로 옮긴다
    # (예전 규칙은 매 턴 5쌍 꼬리라 u006 → u007 → u008 → u009 → u010으로 밀렸다)
    assert firsts == ["u008", "u008", "u008", "u011", "u011"]
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_view_pin_survives_db_boundary_behind_it_and_resets_past_it(view_env):
    db = view_env
    _seed_numbered(db, 1, 10)
    assert _view(db)[0][0]["content"] == "u008"
    db.update_memory_window_start(5)         # DB 경계가 시작점 앞에서 전진 — 뷰는 그대로
    assert _view(db)[0][0]["content"] == "u008"
    db.update_memory_window_start(9)         # 시작점을 지나 전진 — 고정점을 버리고 다시 잰다
    assert _view(db)[0][0]["content"] == "u010"


def test_view_pin_resets_when_logs_after_it_disappear(view_env):
    db = view_env
    _seed_numbered(db, 1, 10)
    assert _view(db)[0][0]["content"] == "u008"
    for log_id in (6, 7, 8, 9, 10):           # 시작점 뒤의 로그가 사라졌다(삭제·옛 DB 복원)
        assert db.delete_log(log_id)
    messages, _ = _view(db)
    # 낡은 시작점(7)을 그대로 쓰면 뷰가 텅 빈다 — 남은 1..5(40토큰)로 다시 만든다
    assert [m["content"] for m in messages[::2]] == ["u001", "u002", "u003", "u004", "u005"]


def test_view_pin_is_kept_per_tool_configuration(view_env):
    db = view_env
    _seed_numbered(db, 1, 10)
    info = {}
    assert _view(db, view_key="tools-A", view_info=info)[0][0]["content"] == "u008"
    memory.note_guard_drop(info, 1)                                         # A의 시작점만 옮긴다
    assert _view(db, view_key="tools-B")[0][0]["content"] == "u008"          # 도구 구성이 다르면 따로 계산
    assert _view(db, view_key="tools-A")[0][0]["content"] == "u010"          # A는 옮긴 자리 그대로


def test_plain_view_skips_trim_inside_small_budget_band(view_env):
    """일반 채팅(웹 도구 2개, replay 없음): DB 예산과 뷰 예산 차가 5% 미만이면 뷰를 줄이지 않는다 — 그 좁은 띠 때문에
    시작점이 밀리던 턴(시뮬레이션 4%)이 없어진다. 띠가 넓으면 그대로 줄인다."""
    db = view_env
    _seed_numbered(db, 1, 62)                 # 496토큰 — 뷰 예산 490 초과, DB 예산 500 이하
    tok = FakeTokenizer()
    narrow, _ = memory.fetch_chat_context(db, tok, context_tokens=1000, view_reserve_tokens=20)
    assert len(narrow) == 124
    wide, _ = memory.fetch_chat_context(db, tok, context_tokens=1000, view_reserve_tokens=100)
    assert len(wide) < 124


def test_guard_drop_moves_pin_and_chunks_once(view_env):
    """가드가 앞 블록을 떨구면 시작점을 그 뒤로 옮기면서 남은 뷰를 VIEW_CHUNK_RATIO까지 한 번 더 줄인다 — 다음 턴은 그
    자리에서 시작하고, 매 턴 조금씩 떨궈 시작점이 밀리지 않는다. 지금 프롬프트에서 더 뺄 블록 수를 돌려준다."""
    db = view_env
    _seed_numbered(db, 1, 10)
    info = {}
    # 띠가 좁은 평문 뷰(예약 10) — 뷰 = DB 창 전체
    messages, _ = _view(db, view_reserve_tokens=10, view_info=info)
    assert messages[0]["content"] == "u001" and info["ids"] == list(range(1, 11))
    extra = memory.note_guard_drop(info, 2)
    keep = _kept_after_guard_chunk(8, 8)                    # 남은 8쌍(64)을 VIEW_CHUNK_RATIO 이하로 — 75%(48)면 6쌍
    assert 0 < extra == 8 - keep and info["ids"] == list(range(11 - keep, 11))
    _seed_numbered(db, 11, 11)
    assert _view(db, view_reserve_tokens=10)[0][0]["content"] == f"u{11 - keep:03d}"


def test_guard_drop_is_ignored_when_view_changed_meanwhile(view_env):
    db = view_env
    _seed_numbered(db, 1, 10)
    stale = {}
    _view(db, view_reserve_tokens=10, view_info=stale)
    _seed_numbered(db, 11, 11)
    _view(db, view_reserve_tokens=10)                        # 다른 턴이 뷰를 새로 만들었다
    assert memory.note_guard_drop(stale, 2) == 0
    assert memory.note_guard_drop({}, 2) == 0                # 스텁(뷰 정보 없음)도 무시
    assert _view(db, view_reserve_tokens=10)[0][0]["content"] == "u001"


def test_read_only_fetch_pins_view_without_moving_db_boundary(view_env):
    """기동 워밍업(보고서 P2)은 persist=False — DB 경계를 옮기지 않고 같은 뷰를 만든다. 다음 실제 턴은 같은 뷰다."""
    db = view_env
    _seed_numbered(db, 1, 10)                 # DB 예산 (120×0.5)=60 < 80 → 3쌍만 남기는 트리밍 대상
    tok = FakeTokenizer()
    warm, _ = memory.fetch_chat_context(db, tok, context_tokens=120, view_reserve_tokens=40, persist=False)
    assert db.fetch_memory_state()["window_start_log_id"] == 0
    real, _ = memory.fetch_chat_context(db, tok, context_tokens=120, view_reserve_tokens=40)
    assert db.fetch_memory_state()["window_start_log_id"] == 7
    assert warm == real and real[0]["content"] == "u008"


def test_fact_block_stays_the_same_while_view_start_is_pinned(view_env, monkeypatch):
    """사실 노출 기준도 고정된 시작점 — 시작점이 그대로인 턴에는 기억 블록(system)도 바이트 단위로 같다."""
    db = view_env
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed_numbered(db, 1, 10)
    db.apply_fact_patch({"add": [{"content": "뷰 앞쪽 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[7], watermark=7)
    _, first = _view(db)
    _seed_numbered(db, 11, 11)
    _, second = _view(db)
    assert "뷰 앞쪽 사실" in first and second == first


def test_guard_drop_hands_the_moved_memory_block_to_the_same_turn(view_env, monkeypatch):
    """검토 재현(S6): 가드가 앞 2블록을 떨궈 시작점을 옮기면 그 사이 쌍에서 나온 사실이 노출되는데, 예전엔 다음 턴에야
    기억 블록(system)이 바뀌어 자비스는 도구 정의까지 다시 평가했다. 옮긴 시작점 기준 블록을 그 턴에 넘겨(view_info) 가드가
    같은 턴의 system을 고치게 한다 — 다음 턴 기억 블록과 바이트 단위로 같아야 한다."""
    db = view_env
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed_numbered(db, 1, 10)
    db.apply_fact_patch({"add": [{"content": "앞쪽 쌍에서 나온 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[4], watermark=4)
    info = {}
    _, block_now = _view(db, view_reserve_tokens=10, view_info=info)
    assert "앞쪽 쌍에서 나온 사실" not in block_now and info["memory_block"] == block_now
    memory.note_guard_drop(info, 2)                          # 2블록 + 청크 몫(75%면 2쌍) → 시작점 4 — 출처 4가 뷰 밖으로
    assert "앞쪽 쌍에서 나온 사실" in info["memory_block"]
    _seed_numbered(db, 11, 11)
    _, block_next = _view(db, view_reserve_tokens=10)
    assert block_next == info["memory_block"]


def test_guard_turn_system_equals_the_next_turn_system_end_to_end(view_env, monkeypatch):
    """검토 재현의 종단판 — 실제 빌더·컨텍스트 가드로: 가드가 시작점을 옮긴 턴에 보낸 system이 다음 턴 system과 같다
    (예전엔 다음 턴에 사실 노출이 바뀌어 system부터 다시 평가했다)."""
    import Core.llm.context_guard as guard
    import Core.llm.prompts as prompts
    from Core.jarvis.turn import system_rebuilder
    db = view_env
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    _seed_numbered(db, 1, 10)
    db.apply_fact_patch({"add": [{"content": "앞쪽 쌍에서 나온 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[4], watermark=4)
    builder = prompts.build_web_chat_messages
    info = {}
    history, block = _view(db, view_reserve_tokens=10, view_info=info)
    info["rebuild_system"] = system_rebuilder(builder, "", False, "")
    first = iter([3593])                                   # 한도 3584를 9 넘는다 → 휴리스틱으로 2블록
    measure = lambda msgs, tools, think: next(first, 3000)
    sent, _, _ = guard.fit_messages_to_context(builder("지금", history, "", memory_block=block), 10, tools=None,
                                               use_think=False, context_tokens=4096, measure=measure, view_info=info)
    assert "앞쪽 쌍에서 나온 사실" in sent[0]["content"]       # 같은 턴에 system을 고쳤다

    _seed_numbered(db, 11, 11)
    history_next, block_next = _view(db, view_reserve_tokens=10)
    nxt = builder("다음", history_next, "", memory_block=block_next)
    assert nxt[0] == sent[0]                              # system 그대로 — 재평가는 가드 턴 한 번뿐
    assert nxt[1:len(sent) - 1] == sent[1:-1]              # 히스토리도 가드가 자른 자리에서 이어진다


def test_second_guard_drop_after_system_refresh_keeps_the_next_turn_aligned(view_env, monkeypatch):
    """S6 재검토 재현(guard_refit_edge): 시작점을 옮겨 드러난 사실로 system이 커져 다시 넘치면 가드가 히스토리를 한 번 더
    떨군다 — 그 몫도 시작점에 반영돼야(VIEW_CHUNK_RATIO 추가 축소 없이) 다음 턴 히스토리가 이번에 보낸 자리에서 이어진다.
    예전엔 다음 턴이 첫 반영 자리(두 번째 드롭 앞)부터 시작해 한 턴을 다시 평가했다."""
    import Core.llm.context_guard as guard
    import Core.llm.prompts as prompts
    from Core.jarvis.turn import system_rebuilder
    db = view_env
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "JARVIS_HISTORY_MAX_PAIRS", None)    # 가드 드롭 반영만 본다(쌍 상한은 따로 시험)
    _seed_numbered(db, 1, 20)
    db.apply_fact_patch({"add": [{"content": "앞쪽 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[4], watermark=4)
    builder = prompts.build_jarvis_chat_messages
    info = {}
    history, block = memory.fetch_chat_context(db, None, 4096, view_reserve_tokens=10, replay_tools=True,
                                               view_info=info)
    info["rebuild_system"] = system_rebuilder(builder, "", False, "")
    seq = iter([3593, 3000, 3600, 3000])           # 첫 드롭 뒤 맞음 → 반영·system 고침 뒤 다시 넘침 → 더 떨굼
    sent, _, _ = guard.fit_messages_to_context(builder("지금", history, "", memory_block=block),
                                               memory.history_block_sizes(history), tools=None, use_think=False,
                                               context_tokens=4096, measure=lambda m, t, u: next(seq, 3000),
                                               view_info=info)
    # 첫 드롭 2블록(초과 9 — 휴리스틱 블록 5토큰씩) → 남은 18쌍(쌍당 4토큰)을 VIEW_CHUNK_RATIO로 한 번 더 줄임 → 드러난
    # 사실로 system이 커져 다시 넘쳐 4블록 더(초과 16, chunk=False) — 보낸 히스토리는 그다음 쌍부터(75%면 u012)
    first = 2 + (18 - _kept_after_guard_chunk(18, 4)) + 4 + 1
    assert sent[1]["content"] == f"u{first:03d}" and "앞쪽 사실" in sent[0]["content"]

    _seed_numbered(db, 21, 21)
    history_next, block_next = memory.fetch_chat_context(db, None, 4096, view_reserve_tokens=10, replay_tools=True)
    nxt = builder("다음", history_next, "", memory_block=block_next)
    assert nxt[0] == sent[0] and nxt[1:len(sent) - 1] == sent[1:-1]


def test_view_chunk_floor_at_the_shipped_defaults():
    """사용자 결정 G19: 시작점을 옮긴 직후 자비스 히스토리는 뷰 예산의 VIEW_CHUNK_RATIO까지 줄어든다. 60%면 기본 설정
    (슬롯 13,312) 예산 3,222의 약 1,930토큰으로, 슬롯 컨텍스트를 올리기 전 문제 수준(1,851토큰 — tests/runtime/
    test_server_config의 test_history_budget_at_the_shipped_slot_context)과 비슷해 75%(하한 약 2,420)로 올렸다. 대가는
    옮기는 빈도 약 2배(옮길 때마다 약 3k토큰 재평가 1회). 비율이나 기본 예산이 움직여 하한이 그 수준으로 돌아가면 여기서
    먼저 걸린다."""
    import Core.db.sql_schema as sql_schema
    import Core.jarvis as jt
    tools_tokens = jt.estimate_tools_tokens(jt.build_tools({}), None)       # 자비스 턴의 view_reserve_tokens와 같은 추정
    budget = int(max(0, sql_schema.DEFAULT_SLOT_CONTEXT - tools_tokens) * server_config.LLM.HISTORY_BUDGET_RATIO)
    assert memory.VIEW_CHUNK_RATIO == 0.75
    assert int(budget * memory.VIEW_CHUNK_RATIO) >= 2200, "옮긴 직후 히스토리가 1,851 문제 수준에 가깝다"


# ── 새 대화 시작(보고서 F3) — 기록·사실·추출 워터마크는 두고 대화 맥락 경계만 마지막 로그 뒤로 ─────────────

def _add_fact(db, content, source):
    db.apply_fact_patch({"add": [{"content": content, "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[source], watermark=db.fetch_memory_state()["last_fact_log_id"])


def test_new_conversation_moves_the_boundary_and_keeps_records(db):
    _seed_numbered(db, 1, 6)
    _add_fact(db, "창 안 사실", 5)
    db.advance_fact_watermark(4)
    facts_before = db.fetch_facts()
    assert db.start_new_conversation() == 6
    assert db.fetch_memory_state() == {"window_start_log_id": 6, "last_fact_log_id": 4}   # 워터마크는 그대로
    assert len(db.query_logs()) == 6
    assert db.fetch_facts() == facts_before


def test_new_conversation_on_empty_log_and_never_moves_backwards(db):
    assert db.start_new_conversation() == 0
    _seed_numbered(db, 1, 3)
    db.update_memory_window_start(3)
    assert db.delete_log(3)                     # 마지막 로그가 지워져 MAX(id)=2 < 경계
    assert db.start_new_conversation() == 3
    assert db.fetch_memory_state()["window_start_log_id"] == 3


def test_window_start_update_never_moves_backwards(db):
    """채팅 턴의 트리밍(메인 서버)과 새 대화 시작(관리 패널 — 다른 프로세스)이 겹쳐도 경계가 뒤로 밀려 옛 대화가 다시
    맥락에 들어오지 않는다 — 트리밍이 계산한 경계가 그사이 옮겨진 경계보다 앞이면 그대로 둔다."""
    db.update_memory_window_start(7)
    db.update_memory_window_start(5)
    assert db.fetch_memory_state()["window_start_log_id"] == 7


def test_after_new_conversation_history_is_empty_and_facts_widen(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.7)
    _seed_numbered(db, 1, 4)
    _add_fact(db, "어제 병원 다녀옴", 4)
    history, block = memory.fetch_chat_context(db, FakeTokenizer(), 4096)
    assert history and "어제 병원 다녀옴" not in block      # 원문이 아직 맥락 안에 있어 사실은 숨긴다
    db.start_new_conversation()
    history, block = memory.fetch_chat_context(db, FakeTokenizer(), 4096)
    assert history == [] and "어제 병원 다녀옴" in block      # 원문이 맥락 밖으로 나가 사실로 보인다
    visible = memory.select_visible_facts(db.fetch_facts(), db.fetch_memory_state()["window_start_log_id"])
    assert [f["content"] for f in visible] == ["어제 병원 다녀옴"]


def test_new_conversation_drops_a_pinned_view(view_env):
    """고정된 뷰 시작점(보고서 P1)은 DB 경계가 시작점을 지나면 버린다 — 새 대화 시작 뒤 첫 턴의 히스토리는 비어 있고,
    그다음 턴은 새 로그만 본다(옛 시작점으로 되돌아가지 않는다)."""
    db = view_env
    _seed_numbered(db, 1, 10)
    assert _view(db)[0][0]["content"] == "u008"      # 시작점 7에 고정
    db.start_new_conversation()
    assert _view(db)[0] == []
    _seed_numbered(db, 11, 11)
    assert [m["content"] for m in _view(db)[0]] == ["u011", "a011"]



def test_fetch_chat_context_reports_the_window_pairs_before_replay_hygiene(db, monkeypatch):
    """view_info["window_pairs"]는 기록 위생(replay_keep) 전의 DB 창 쌍이다 — 뷰에서 빠진 평문 거절 쌍도 있다(G47: 허위 완료 가드가
    대상 없는 재시도 말의 대상을 여기서 잇는다. 뷰는 메시지 꼴이고 위생이 앞 요청을 뺄 수 있다)."""
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    db.insert_log("밝기 30으로 낮춰줘", "밝기 권한이 없어요. 설정에서 허용해 주세요.", "neutral")
    db.insert_log("고마워", "천만에요!", "neutral")
    info = {}
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=2000, replay_tools=True,
                                            replay_names={"set_brightness"}, view_info=info)
    assert [m["content"] for m in messages if m["role"] == "user"] == ["고마워"]
    assert [p["user"] for p in info["window_pairs"]] == ["밝기 30으로 낮춰줘", "고마워"]
