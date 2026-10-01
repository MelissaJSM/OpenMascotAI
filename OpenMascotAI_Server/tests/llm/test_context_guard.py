# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_context_guard.py
# 컨텍스트 가드 — 실측 토큰으로 히스토리 쌍을 떨궈 프롬프트를 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 B).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.llm.context_guard as guard
import Core.memory.facts as memory


def _messages(history_pairs, tail=None):
    msgs = [{"role": "system", "content": "sys"}]
    for i in range(history_pairs):
        msgs.append({"role": "user", "content": f"u{i}" * 100})
        msgs.append({"role": "assistant", "content": f"a{i}" * 100})
    msgs.append({"role": "user", "content": "now"})
    msgs.extend(tail or [])
    return msgs


def _measure_seq(values):
    """호출마다 정해진 측정값을 돌려주는 스텁 — 호출 기록을 남긴다."""
    calls = []

    def measure(messages, tools, use_think):
        calls.append([dict(m) for m in messages])
        return values[min(len(calls) - 1, len(values) - 1)]

    measure.calls = calls
    return measure


def test_within_budget_returns_unchanged_and_measured():
    msgs = _messages(3)
    measure = _measure_seq([1000])
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 3, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert out == msgs and pairs == 3 and measured == 1000
    assert len(measure.calls) == 1


def test_over_budget_drops_oldest_pairs_and_remeasures():
    msgs = _messages(5)
    # 1차 3700(한도 4096-512=3584 초과 116 → ×1.3 ≈ 151토큰 ≈ 1쌍) → 2차 3300(이내)
    measure = _measure_seq([3700, 3300])
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 5, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert measured == 3300 and pairs == 4
    assert out[0]["role"] == "system" and out[-1]["content"] == "now"
    # 가장 오래된 쌍(u0/a0)이 먼저 빠진다
    assert not any(m["content"].startswith("u0") for m in out)
    assert out[1]["content"].startswith(f"u{5 - pairs}")
    assert len(measure.calls) == 2


def test_drop_count_scales_with_overflow():
    """초과분이 크면 실측 기준 블록 크기로 환산한 만큼 한 번에 여러 쌍을 뺀다(최소 1쌍)."""
    msgs = _messages(20)
    measure = _measure_seq([8000, 3000])        # 8000+512-4096 = 4416 초과
    out, pairs, _ = guard.fit_messages_to_context(
        msgs, 20, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert pairs <= 20 - 2                       # 쌍당 ≈ 162토큰(휴리스틱) → 여러 쌍
    assert len(measure.calls) == 2


def _uniform_history(pairs, chars=100):
    """한글 chars자 user/assistant 쌍 — 휴리스틱으로 메시지당 chars/2.5+1토큰."""
    msgs = [{"role": "system", "content": "s" * 2500}]
    for _ in range(pairs):
        msgs.append({"role": "user", "content": "가" * chars})
        msgs.append({"role": "assistant", "content": "나" * chars})
    msgs.append({"role": "user", "content": "now"})
    return msgs


def test_drop_amount_tracks_real_overflow_without_tokenizer():
    """보고서 P3: 휴리스틱이 실제 토큰을 덜 세는 만큼(×1.3) 블록 크기를 보정해, 초과 1,000이면 실제로 1,000~1,300만 뺀다.
    예전에는 초과×1.3을 휴리스틱 크기로 채워 실제로는 2배 가까이 떨궜다(스펙 2026-09-07 부록: 초과 1,194에 2,700 제거)."""
    msgs = _uniform_history(40)

    def actual(messages):          # 실제 토큰 = 휴리스틱 × 1.3 (한국어 실측 1.27~1.6의 하단)
        return int(sum(memory.estimate_tokens(m["content"]) for m in messages) * 1.3)

    initial = actual(msgs)
    context = initial + guard.RESPONSE_RESERVE_TOKENS - 1000          # 초과 1,000
    _, pairs, measured = guard.fit_messages_to_context(
        msgs, 40, tools=None, use_think=False, context_tokens=context, measure=lambda m, t, u: actual(m))
    assert 1000 <= initial - measured <= 1300
    assert pairs < 40


def test_drop_amount_uses_tokenizer_count_when_available():
    """토크나이저가 있으면 보정 없이 그 수로 센다 — 실제와 같으므로 초과 1,000에 1,000~1,300."""
    class CharTokenizer:
        def encode(self, text):
            return list(text)

    msgs = _uniform_history(40)

    def actual(messages):
        return sum(len(m["content"]) for m in messages)

    initial = actual(msgs)
    context = initial + guard.RESPONSE_RESERVE_TOKENS - 1000
    _, _, measured = guard.fit_messages_to_context(
        msgs, 40, tools=None, use_think=False, context_tokens=context, tokenizer=CharTokenizer(),
        measure=lambda m, t, u: actual(m))
    assert 1000 <= initial - measured <= 1300


def test_view_info_reflects_drop_into_pin_and_drops_the_chunk_now(monkeypatch):
    """보고서 P1: 가드가 떨군 결과를 뷰 시작점에 반영한다 — memory.note_guard_drop이 돌려준 블록 수만큼 지금 프롬프트에서도
    더 빼고 다시 잰다. 다음 턴이 이번 프롬프트와 같은 자리에서 시작해야 KV 프리픽스가 이어진다."""
    seen = []

    def fake_note(info, dropped):
        seen.append((info, dropped))
        return 3

    monkeypatch.setattr(guard.memory, "note_guard_drop", fake_note)
    msgs = _messages(10)
    info = {"key": "k"}
    measure = _measure_seq([3700, 3300, 2900])       # 초과 → 1쌍 → 반영으로 3쌍 더 → 재측정
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 10, tools=None, use_think=False, context_tokens=4096, measure=measure, view_info=info)
    assert seen == [(info, 1)]
    assert pairs == 6 and measured == 2900 and len(measure.calls) == 3
    assert out[1]["content"].startswith("u4") and out[-1]["content"] == "now"


def test_view_info_refreshes_the_system_in_the_same_turn(monkeypatch):
    """시작점을 옮겨 사실 노출이 바뀌면(view_info["memory_block"]) 같은 턴의 system을 같은 빌더(rebuild_system)로 다시
    만들고 다시 잰다 — 다음 턴에 system이 바뀌어 도구 정의까지 재평가하는 일이 없게(검토 재현, S6)."""
    def fake_note(info, dropped):
        info["memory_block"] = "NEW"
        return 0

    monkeypatch.setattr(guard.memory, "note_guard_drop", fake_note)
    msgs = _messages(5)
    msgs[0] = {"role": "system", "content": "sys+OLD"}
    info = {"key": "k", "memory_block": "OLD", "rebuild_system": lambda block: "sys+" + block}
    measure = _measure_seq([3700, 3300, 3350])
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 5, tools=None, use_think=False, context_tokens=4096, measure=measure, view_info=info)
    assert out[0] == {"role": "system", "content": "sys+NEW"} and msgs[0]["content"] == "sys+OLD"
    assert pairs == 4 and measured == 3350 and len(measure.calls) == 3


def test_refreshed_system_that_no_longer_fits_drops_more_history(monkeypatch):
    """새로 드러난 사실로 system이 커져 다시 넘치면 히스토리를 더 뺀다 — 한도를 넘긴 채 보내지 않는다."""
    monkeypatch.setattr(guard.memory, "note_guard_drop",
                        lambda info, dropped, chunk=True: info.update(memory_block="BIG") or 0)
    msgs = _messages(6)
    msgs[0] = {"role": "system", "content": "sys"}
    info = {"key": "k", "memory_block": "", "rebuild_system": lambda block: "sys" + block}
    measure = _measure_seq([3700, 3300, 3700, 3000])
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 6, tools=None, use_think=False, context_tokens=4096, measure=measure, view_info=info)
    assert out[0]["content"] == "sysBIG" and measured == 3000 and pairs < 5


def test_second_drop_after_refresh_also_moves_the_view_start(monkeypatch):
    """S6 재검토: 고친 system이 다시 넘쳐 더 떨군 몫도 시작점에 반영한다 — VIEW_CHUNK_RATIO 추가 축소 없이(chunk=False)
    떨군 블록 수만큼만. 첫 반영은 종전대로 축소를 곁들인다."""
    calls = []

    def fake_note(info, dropped, chunk=True):
        calls.append((dropped, chunk))
        if chunk:
            info["memory_block"] = "BIG"
        return 0

    monkeypatch.setattr(guard.memory, "note_guard_drop", fake_note)
    msgs = _messages(6)
    msgs[0] = {"role": "system", "content": "sys"}
    info = {"key": "k", "memory_block": "", "rebuild_system": lambda block: "sys" + block}
    measure = _measure_seq([3700, 3300, 3700, 3000])
    _, pairs, measured = guard.fit_messages_to_context(
        msgs, 6, tools=None, use_think=False, context_tokens=4096, measure=measure, view_info=info)
    assert calls == [(1, True), (1, False)] and pairs == 4 and measured == 3000


def test_view_info_is_left_alone_when_nothing_was_dropped(monkeypatch):
    monkeypatch.setattr(guard.memory, "note_guard_drop", lambda *a: pytest.fail("드롭이 없으면 반영도 없다"))
    msgs = _messages(3)
    out, pairs, _ = guard.fit_messages_to_context(
        msgs, 3, tools=None, use_think=False, context_tokens=4096, measure=_measure_seq([1000]), view_info={"key": "k"})
    assert out == msgs and pairs == 3


def test_view_info_extra_drop_keeps_block_boundaries():
    """반영으로 더 빼는 몫도 블록째 — 도구 왕복 블록(4메시지)이 반쪽만 남지 않는다(실제 note_guard_drop과 함께)."""
    import Core.memory.facts as facts
    facts.reset_view_anchors()
    msgs = _block_messages([4, 2, 4, 2, 4])
    # 실제 고정점을 만들어 둔다 — 뷰 ids 1..5, 블록별 크기 같게
    key = "replay:1:t"
    facts._view_anchors[key] = facts._ViewAnchor("db", 0, 0, (1, 2, 3, 4, 5))
    info = {"key": key, "ids": [1, 2, 3, 4, 5], "sizes": [10, 10, 10, 10, 10]}
    measure = _measure_seq([3700, 3300, 3000])
    out, remaining, measured = guard.fit_messages_to_context(
        msgs, [4, 2, 4, 2, 4], tools=None, use_think=False, context_tokens=4096, measure=measure, view_info=info)
    # 1블록 떨굼 → 남은 4블록(40)을 VIEW_CHUNK_RATIO 이하로 한 번 더 — 75%(30)면 3블록을 남겨 [4, 2, 4]
    keep = max(1, int(40 * facts.VIEW_CHUNK_RATIO) // 10)
    assert 0 < keep < 4
    assert remaining == [2, 4, 2, 4][4 - keep:] and measured == 3000
    assert out[1]["role"] == "user" and sum(remaining) == len(out) - 2
    assert facts._view_anchors[key].boundary == 5 - keep and info["ids"] == list(range(6 - keep, 6))
    facts.reset_view_anchors()


def test_stops_after_max_rounds_and_warns(caplog):
    msgs = _messages(50)
    measure = _measure_seq([9000])               # 계속 초과
    with caplog.at_level("WARNING"):
        out, pairs, measured = guard.fit_messages_to_context(
            msgs, 50, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert len(measure.calls) == guard.MAX_FIT_ROUNDS + 1 or pairs == 0
    assert measured == 9000
    assert any("컨텍스트 가드" in r.getMessage() for r in caplog.records)


def test_no_history_but_over_budget_returns_original_with_warning(caplog):
    msgs = _messages(0)
    measure = _measure_seq([5000])
    with caplog.at_level("WARNING"):
        out, pairs, measured = guard.fit_messages_to_context(
            msgs, 0, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert out == msgs and pairs == 0 and measured == 5000
    assert any("컨텍스트 가드" in r.getMessage() for r in caplog.records)


def test_measure_failure_returns_unchanged_and_none():
    msgs = _messages(3)
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 3, tools=None, use_think=False, context_tokens=4096, measure=lambda *a: None)
    assert out == msgs and pairs == 3 and measured is None


def test_image_margin_counts_toward_reserve():
    msgs = _messages(3)
    measure = _measure_seq([3000, 2000])         # 3000+512+2048 > 4096 → 드롭
    out, pairs, _ = guard.fit_messages_to_context(
        msgs, 3, tools=None, use_think=False, context_tokens=4096, n_images=1, measure=measure)
    assert pairs < 3


def test_original_list_is_not_mutated_and_tail_preserved():
    tail = [{"role": "assistant", "content": "", "tool_calls": [{"id": "t1"}]},
            {"role": "tool", "tool_call_id": "t1", "content": "ok"}]
    msgs = _messages(4, tail=tail)
    snapshot = [dict(m) for m in msgs]
    measure = _measure_seq([5000, 3000])
    out, pairs, _ = guard.fit_messages_to_context(
        msgs, 4, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert msgs == snapshot
    assert out[-2:] == tail
    assert out[1 + 2 * pairs]["content"] == "now"


# ── measure_prompt_tokens (HTTP) ────────────────────────────────────────────

class _Resp:
    def __init__(self, data, status=200):
        self._data, self.status_code = data, status

    def raise_for_status(self):
        if self.status_code >= 400:
            raise RuntimeError(f"HTTP {self.status_code}")

    def json(self):
        return self._data


def test_measure_calls_apply_template_then_tokenize(monkeypatch):
    seen = []

    def fake_post(url, json=None, headers=None, timeout=None):
        seen.append((url, json, headers, timeout))
        if url.endswith("/apply-template"):
            return _Resp({"prompt": "<|im_start|>system\nsys<|im_end|>"})
        return _Resp({"tokens": [1, 2, 3, 4, 5]})

    monkeypatch.setattr(guard.requests, "post", fake_post)
    monkeypatch.setattr(guard.llm_handler, "LLAMA_SERVER_URL", "http://h:1/")
    monkeypatch.setenv("LLAMA_API_KEY", "k")
    tools = [{"type": "function", "function": {"name": "x", "parameters": {}}}]
    n = guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], tools, True)
    assert n == 5
    assert seen[0][0] == "http://h:1/apply-template"
    assert seen[0][1]["tools"] == tools
    assert seen[0][1]["chat_template_kwargs"] == {"enable_thinking": True}
    assert seen[0][2] == {"Authorization": "Bearer k"}
    assert seen[0][3] == guard.MEASURE_TIMEOUT_SEC
    assert seen[1][0] == "http://h:1/tokenize"
    assert seen[1][1] == {"content": "<|im_start|>system\nsys<|im_end|>", "add_special": False}


def test_measure_omits_tools_key_when_empty(monkeypatch):
    seen = []

    def fake_post(url, json=None, headers=None, timeout=None):
        seen.append(json)
        return _Resp({"prompt": "p"}) if url.endswith("/apply-template") else _Resp({"tokens": [1]})

    monkeypatch.setattr(guard.requests, "post", fake_post)
    assert guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], [], False) == 1
    assert "tools" not in seen[0]


@pytest.mark.parametrize("failure", ["exc", "http", "badjson"])
def test_measure_failures_return_none(monkeypatch, failure):
    def fake_post(url, json=None, headers=None, timeout=None):
        if failure == "exc":
            raise ConnectionError("refused")
        if failure == "http":
            return _Resp({}, status=503)
        return _Resp({"nope": 1})

    monkeypatch.setattr(guard.requests, "post", fake_post)
    guard.reset_measure_warning()
    assert guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], None, False) is None


def test_measure_warns_once_per_reason(monkeypatch, caplog):
    def boom(*a, **k):
        raise ConnectionError("refused")

    monkeypatch.setattr(guard.requests, "post", boom)
    guard.reset_measure_warning()
    with caplog.at_level("WARNING"):
        guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], None, False)
        guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], None, False)
    assert sum("측정 실패" in r.getMessage() for r in caplog.records) == 1


# ── 블록 단위 히스토리(도구 왕복 복원, 스펙 2026-09-24 jarvis-history-replay §4) ─────────────

def _block_messages(blocks, tail=None):
    """blocks = 블록별 메시지 수. 4짜리 블록은 user → assistant(tool_calls) → tool → assistant, 2짜리는 user/assistant."""
    msgs = [{"role": "system", "content": "sys"}]
    for i, size in enumerate(blocks):
        msgs.append({"role": "user", "content": f"u{i}" * 100})
        if size == 4:
            msgs.append({"role": "assistant", "content": "", "tool_calls": [
                {"id": f"t{i}", "type": "function", "function": {"name": "set_volume", "arguments": '{"level": 30}'}}]})
            msgs.append({"role": "tool", "tool_call_id": f"t{i}", "content": '{"ok": true}'})
        msgs.append({"role": "assistant", "content": f"a{i}" * 100})
    msgs.append({"role": "user", "content": "now"})
    msgs.extend(tail or [])
    return msgs


def test_block_history_drops_whole_oldest_block_and_returns_remaining_sizes():
    """도구 왕복이 복원된 블록(4메시지)은 통째로 빠져야 한다 — assistant(tool_calls) 뒤의 tool 메시지가
    고아로 남으면 채팅 템플릿이 깨진다."""
    msgs = _block_messages([4, 2, 4])
    measure = _measure_seq([3700, 3300])
    out, remaining, measured = guard.fit_messages_to_context(
        msgs, [4, 2, 4], tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert remaining == [2, 4] and measured == 3300
    assert out[1]["content"].startswith("u1")
    assert not any(m.get("tool_call_id") == "t0" for m in out)
    assert out[-1]["content"] == "now"


def test_block_history_within_budget_returns_sizes_unchanged():
    msgs = _block_messages([4, 2])
    out, remaining, _ = guard.fit_messages_to_context(
        msgs, [4, 2], tools=None, use_think=False, context_tokens=4096, measure=_measure_seq([1000]))
    assert out == msgs and remaining == [4, 2]


def test_block_history_drop_count_uses_block_tokens():
    """초과분이 크면 여러 블록을 한 번에 뺀다 — 블록 크기가 달라도 경계를 지킨다."""
    msgs = _block_messages([4, 4, 2, 2, 4])
    measure = _measure_seq([8000, 3000])
    out, remaining, _ = guard.fit_messages_to_context(
        msgs, [4, 4, 2, 2, 4], tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert len(remaining) < 5 and sum(remaining) == len(out) - 2       # system + now 제외
    assert out[1]["role"] == "user"


def test_block_history_empty_list_behaves_like_zero_pairs(caplog):
    msgs = _block_messages([])
    with caplog.at_level("WARNING"):
        out, remaining, _ = guard.fit_messages_to_context(
            msgs, [], tools=None, use_think=False, context_tokens=4096, measure=_measure_seq([5000]))
    assert out == msgs and remaining == []
    assert any("컨텍스트 가드" in r.getMessage() for r in caplog.records)
