# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_context_guard.py
# 컨텍스트 가드 — 실측 토큰으로 히스토리 쌍을 떨궈 프롬프트를 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 B).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.llm.context_guard as guard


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
    """초과분×1.3을 휴리스틱 토큰으로 환산한 만큼 한 번에 여러 쌍을 뺀다(최소 1쌍)."""
    msgs = _messages(20)
    measure = _measure_seq([8000, 3000])        # 8000+512-4096 = 4416 초과
    out, pairs, _ = guard.fit_messages_to_context(
        msgs, 20, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert pairs <= 20 - 2                       # 쌍당 ≈ 162토큰(휴리스틱) → 여러 쌍
    assert len(measure.calls) == 2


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
