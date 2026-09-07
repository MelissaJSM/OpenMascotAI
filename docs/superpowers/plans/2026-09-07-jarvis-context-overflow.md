# 자비스 턴 컨텍스트 초과 방지 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 과거 대화·기억 사실이 가득 찬 상태에서도 자비스 턴 프롬프트가 슬롯 컨텍스트를 넘지 않게 한다(스펙 `docs/superpowers/specs/2026-09-07-jarvis-context-overflow-design.md`).

**Architecture:** (A) `memory.fetch_chat_context`가 사실 기억 블록 토큰을 히스토리 예산에서 선차감하고, (C) 자비스의 추가 축소는 `view_reserve_tokens`로 프롬프트 뷰에서만 한다(DB 경계 미저장). (B) 새 모듈 `Core/ai/context_guard.py`가 llama-server `/apply-template`+`/tokenize`로 실제 길이를 재고 초과분만큼 오래된 히스토리 쌍을 떨군다. 도구 루프의 매 LLM 호출 직전에 가드를 걸고 측정값을 `max_tokens` 계산에 쓴다.

**Tech Stack:** Python 3.13, pytest(서버 루트 `OpenMascotAI_Server`에서 `python -m pytest`), requests, llama-server HTTP API.

모든 명령은 `OpenMascotAI_Server` 디렉터리에서 실행한다. 테스트 실행 예: `python -m pytest tests/db/test_memory.py -q`.

---

### Task 1: `memory.trim_view` — 뷰 전용 축소

**Files:**
- Modify: `Core/ai/memory.py` (`trim_window` 바로 아래)
- Test: `tests/db/test_memory.py`

- [ ] **Step 1: 실패 테스트 작성** — `tests/db/test_memory.py`의 `# ── trim_window` 절 끝에 추가

```python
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
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/db/test_memory.py -k trim_view -q`
Expected: 4 FAILED — `AttributeError: module 'Core.ai.memory' has no attribute 'trim_view'`

- [ ] **Step 3: 구현** — `Core/ai/memory.py`의 `trim_window` 함수 뒤에 추가

```python
def trim_view(pairs, budget_tokens, tokenizer=None):
    """프롬프트 뷰 전용 축소 — 예산 이하가 될 때까지 오래된 쌍부터 뺀다(절반 규칙 없음).

    자비스 턴처럼 tools 정의만큼 히스토리를 더 줄여야 할 때 쓴다. DB 경계(window_start)는
    건드리지 않는다 — 그 몫은 trim_window. 최소 1쌍은 남긴다.

    Returns:
        (남길 pairs, 마지막으로 뺀 쌍의 id 또는 None(변경 없음))
    """
    if not pairs:
        return [], None
    total = sum(_pair_tokens(p, tokenizer) for p in pairs)
    kept = list(pairs)
    last_dropped_id = None
    while len(kept) > 1 and total > budget_tokens:
        dropped = kept.pop(0)
        last_dropped_id = dropped["id"]
        total -= _pair_tokens(dropped, tokenizer)
    return kept, last_dropped_id
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/db/test_memory.py -k trim_view -q`
Expected: 4 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/memory.py tests/db/test_memory.py
git commit -m "feat(memory): trim_view — 절반 규칙 없는 프롬프트 뷰 전용 히스토리 축소"
```

---

### Task 2: (A) 사실 기억 블록 토큰을 히스토리 예산에서 차감

**Files:**
- Modify: `Core/ai/memory.py:500-539` (`fetch_chat_context`)
- Test: `tests/db/test_memory.py`

- [ ] **Step 1: 실패 테스트 작성** — `test_fetch_chat_context_over_budget_advances_boundary_and_reveals_trimmed_facts` 뒤에 추가

```python
def test_fetch_chat_context_deducts_facts_block_from_history_budget(db, monkeypatch):
    """사실 블록이 크면 그만큼 히스토리 예산이 줄어 트리밍이 더 일찍 일어난다(스펙 §2-1)."""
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
```

`db.save_user_note`가 없으면 `tests/db/test_memory.py` 상단의 기존 메모 테스트가 쓰는 메서드명(`grep -n "user_note" tests/db/test_memory.py`)으로 바꾼다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/db/test_memory.py -k "deducts_facts or half_floor or rebuilt_at_new" -q`
Expected: `deducts_facts` FAILED(`window_start_log_id == 0`), 나머지 2개는 PASS여도 된다(회귀 방지용).

- [ ] **Step 3: 구현** — `fetch_chat_context` 본문을 아래로 교체(시그니처는 아직 그대로)

```python
def fetch_chat_context(db, tokenizer, context_tokens):
    """채팅에 넣을 (히스토리 메시지, 기억 블록)을 반환한다.

    예산 초과 시 청크 트리밍하고 새 경계를 DB에 저장한다. 기억 블록은 사용자 메모 블록(user_note) 뒤에
    **그 턴의 새 경계** 기준으로 노출 사실을 골라 조립한다(select_visible_facts). 장기기억이 꺼져 있으면
    메모까지 포함해 빈 문자열이다.

    메모 블록과 사실 블록은 system에 들어가므로 그 토큰만큼 히스토리 예산을 줄인다(하한 = 원 예산의 절반).
    사실 블록은 현 경계 기준으로 먼저 조립해 차감하고, 트리밍으로 경계가 전진하면 새 경계로 다시 조립한다
    (스펙 2026-09-07 §2-1 — 재조립로 늘어난 몫은 컨텍스트 가드가 흡수).
    """
    state = db.fetch_memory_state()
    pairs = db.fetch_logs_after(state["window_start_log_id"])
    base_budget = int(context_tokens * server_config.LLM.HISTORY_BUDGET_RATIO)
    note_block = ""
    facts = []
    deduction = 0
    if server_config.LLM.MEMORY_ENABLE:
        note_block = format_user_note_block(db.fetch_user_note())
        facts = db.fetch_facts()
        facts_pre = format_memory_block(select_visible_facts(facts, state["window_start_log_id"]),
                                        tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS)
        deduction = estimate_tokens(note_block, tokenizer) + estimate_tokens(facts_pre, tokenizer)
    budget = max(base_budget // 2, base_budget - deduction)

    kept, new_start = trim_window(pairs, budget, tokenizer)
    window_start = state["window_start_log_id"]
    if new_start is not None:
        db.update_memory_window_start(new_start)
        window_start = new_start
        print(f"✂️ [기억 트리밍] 윈도우 경계 → log id {new_start} (남은 {len(kept)}쌍)")

    memory_block = ""
    if server_config.LLM.MEMORY_ENABLE:
        # 사용자 메모 블록이 앞, 사실 블록이 뒤 — 빈 블록은 뺀다(둘 다 비면 "")
        visible = select_visible_facts(facts, window_start)
        blocks = (note_block,
                  format_memory_block(visible, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS))
        memory_block = "\n\n".join(b for b in blocks if b)
    return pairs_to_messages(kept), memory_block
```

주의: `format_memory_block`은 상한 초과 경고를 `_last_dropped_count`로 억제하므로 두 번 불러도 로그가 두 번 찍히지 않는다.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/db/test_memory.py -q`
Expected: 전부 passed (기존 메모 차감 테스트 포함)

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/memory.py tests/db/test_memory.py
git commit -m "fix(memory): 사실 기억 블록 토큰을 히스토리 예산에서 선차감 (스펙 2026-09-07 A)"
```

---

### Task 3: (C) `view_reserve_tokens` — 자비스 축소는 뷰 전용, 유효 경계로 사실 노출

**Files:**
- Modify: `Core/ai/memory.py` (`fetch_chat_context`)
- Test: `tests/db/test_memory.py`

- [ ] **Step 1: 실패 테스트 작성** — Task 2 테스트 뒤에 추가

```python
def test_fetch_chat_context_view_reserve_shrinks_view_but_not_db_boundary(db, monkeypatch):
    """자비스(tools 예약)는 뷰만 줄이고 update_memory_window_start를 부르지 않는다(스펙 §2-8)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=10)          # 80토큰; DB 예산 100 → 트리밍 없음
    calls = []
    real = db.update_memory_window_start
    monkeypatch.setattr(db, "update_memory_window_start", lambda v: calls.append(v) or real(v))
    # 뷰 예산 = (200-120)×0.5 = 40 → 5쌍만
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200, view_reserve_tokens=120)
    assert len(messages) == 10 and calls == []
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
    # 사실 블록 차감 후에도 DB 예산(100-블록)이 80 이상이 되도록 컨텍스트를 넉넉히 준다
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=400, view_reserve_tokens=320)
    # 뷰 예산 = (400-320)×0.5 = 40 - 블록 → 하한 20 → 2쌍(id 9,10) → 유효 경계 8
    assert len(messages) <= 6
    assert "뷰에서 밀린 사실" in block and "아직 뷰 안" not in block
    assert db.fetch_memory_state()["window_start_log_id"] == 0
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/db/test_memory.py -k view_reserve -q`
Expected: 3 FAILED — `TypeError: fetch_chat_context() got an unexpected keyword argument 'view_reserve_tokens'`

- [ ] **Step 3: 구현** — Task 2의 함수를 아래로 바꾼다(시그니처·뷰 축소·유효 경계)

```python
def fetch_chat_context(db, tokenizer, context_tokens, *, view_reserve_tokens=0):
    """채팅에 넣을 (히스토리 메시지, 기억 블록)을 반환한다.

    예산 초과 시 청크 트리밍하고 새 경계를 DB에 저장한다. 기억 블록은 사용자 메모 블록(user_note) 뒤에
    **그 턴의 유효 경계** 기준으로 노출 사실을 골라 조립한다(select_visible_facts). 장기기억이 꺼져 있으면
    메모까지 포함해 빈 문자열이다.

    메모 블록과 사실 블록은 system에 들어가므로 그 토큰만큼 히스토리 예산을 줄인다(하한 = 원 예산의 절반).
    사실 블록은 현 경계 기준으로 먼저 조립해 차감하고, 트리밍으로 경계가 전진하면 새 경계로 다시 조립한다
    (스펙 2026-09-07 §2-1 — 재조립로 늘어난 몫은 컨텍스트 가드가 흡수).

    view_reserve_tokens(자비스 tools 추정 토큰): 같은 예산식을 `context_tokens - reserve`로 다시 계산한
    뷰 예산이 DB 예산보다 작으면 **프롬프트 뷰만** 추가 축소한다(trim_view). DB 경계는 모드와 무관하게
    DB 예산으로만 움직인다(스펙 §2-8). 뷰에서 빠진 쌍의 사실은 유효 경계 기준으로 노출한다(§2-9).
    """
    state = db.fetch_memory_state()
    pairs = db.fetch_logs_after(state["window_start_log_id"])
    note_block = ""
    facts = []
    deduction = 0
    if server_config.LLM.MEMORY_ENABLE:
        note_block = format_user_note_block(db.fetch_user_note())
        facts = db.fetch_facts()
        facts_pre = format_memory_block(select_visible_facts(facts, state["window_start_log_id"]),
                                        tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS)
        deduction = estimate_tokens(note_block, tokenizer) + estimate_tokens(facts_pre, tokenizer)

    def _budget(ctx):
        base = int(ctx * server_config.LLM.HISTORY_BUDGET_RATIO)
        return max(base // 2, base - deduction)

    budget = _budget(context_tokens)
    kept, new_start = trim_window(pairs, budget, tokenizer)
    window_start = state["window_start_log_id"]
    if new_start is not None:
        db.update_memory_window_start(new_start)
        window_start = new_start
        print(f"✂️ [기억 트리밍] 윈도우 경계 → log id {new_start} (남은 {len(kept)}쌍)")

    effective_start = window_start
    if view_reserve_tokens > 0:
        view_budget = _budget(max(0, context_tokens - view_reserve_tokens))
        if view_budget < budget:
            kept, view_dropped = trim_view(kept, view_budget, tokenizer)
            if view_dropped is not None:
                effective_start = view_dropped

    memory_block = ""
    if server_config.LLM.MEMORY_ENABLE:
        # 사용자 메모 블록이 앞, 사실 블록이 뒤 — 빈 블록은 뺀다(둘 다 비면 "")
        visible = select_visible_facts(facts, effective_start)
        blocks = (note_block,
                  format_memory_block(visible, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS))
        memory_block = "\n\n".join(b for b in blocks if b)
    return pairs_to_messages(kept), memory_block
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/db/test_memory.py -q`
Expected: 전부 passed. `view_trim_reveals` 테스트의 `len(messages) <= 6` 단언이 실패하면 FakeTokenizer 기준 숫자를 실제 블록 길이로 다시 계산해 조정한다(의도는 "2~3쌍만 남고 id 3의 사실이 보인다").

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/memory.py tests/db/test_memory.py
git commit -m "feat(memory): view_reserve_tokens — 자비스 히스토리 축소는 뷰 전용, DB 경계 미저장 (스펙 2026-09-07 C)"
```

---

### Task 4: `context_guard.fit_messages_to_context` — 측정 주입형 가드

**Files:**
- Create: `Core/ai/context_guard.py`
- Create: `tests/ai/test_context_guard.py`

- [ ] **Step 1: 실패 테스트 작성** — `tests/ai/test_context_guard.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_context_guard.py
# 컨텍스트 가드 — 실측 토큰으로 히스토리 쌍을 떨궈 프롬프트를 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 B).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.ai.context_guard as guard


def _messages(history_pairs, tail=None):
    msgs = [{"role": "system", "content": "sys"}]
    for i in range(history_pairs):
        msgs.append({"role": "user", "content": f"u{i}" * 20})
        msgs.append({"role": "assistant", "content": f"a{i}" * 20})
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
    # 1차 4000(초과 416+예약 512) → 2차 3300(이내)
    measure = _measure_seq([4000, 3300])
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 5, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert measured == 3300 and pairs < 5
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
    assert pairs <= 20 - 2                       # 쌍당 ≈ 32토큰(휴리스틱) → 여러 쌍
    assert len(measure.calls) == 2


def test_stops_after_max_rounds_and_warns(caplog):
    msgs = _messages(50)
    measure = _measure_seq([9000])               # 계속 초과
    out, pairs, measured = guard.fit_messages_to_context(
        msgs, 50, tools=None, use_think=False, context_tokens=4096, measure=measure)
    assert len(measure.calls) == guard.MAX_FIT_ROUNDS + 1 or pairs == 0
    assert measured == 9000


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
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/ai/test_context_guard.py -q`
Expected: ERROR/FAILED — `ModuleNotFoundError: No module named 'Core.ai.context_guard'`

- [ ] **Step 3: 구현** — `Core/ai/context_guard.py` 생성 (측정 함수는 Task 5에서 채운다; 지금은 시그니처만)

```python
"""컨텍스트 가드 — 조립된 프롬프트를 llama-server로 실측해 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 §2-2~7).

fit_messages_to_context는 순수 함수(측정 함수 주입). measure_prompt_tokens가 운영 측정기다.
"""
import logging
from typing import Optional

import Core.ai.memory as memory

logger = logging.getLogger(__name__)

RESPONSE_RESERVE_TOKENS = 512      # 도구 호출(say + 호출 1~2건) 또는 마무리 답변 한 턴 분량
IMAGE_MARGIN_TOKENS = 2048         # llm_handler._prepare_llm_payload의 이미지 여유와 동일
MAX_FIT_ROUNDS = 4                 # 드롭→재측정 반복 상한
OVERFLOW_DROP_FACTOR = 1.3         # 휴리스틱 과소를 감안해 초과분보다 넉넉히 뺀다
MEASURE_TIMEOUT_SEC = 3.0


def measure_prompt_tokens(messages, tools, use_think) -> Optional[int]:
    """llama-server /apply-template → /tokenize로 실제 프롬프트 토큰 수를 잰다. 실패 시 None."""
    raise NotImplementedError   # Task 5


def _pairs_to_drop(overflow_tokens, history_msgs, tokenizer) -> int:
    """초과분×계수를 오래된 쌍부터 휴리스틱으로 누적해 몇 쌍을 뺄지 정한다(최소 1쌍)."""
    need = overflow_tokens * OVERFLOW_DROP_FACTOR
    acc = 0
    n = 0
    for i in range(0, len(history_msgs) - 1, 2):
        acc += (memory.estimate_tokens(history_msgs[i].get("content") or "", tokenizer)
                + memory.estimate_tokens(history_msgs[i + 1].get("content") or "", tokenizer))
        n += 1
        if acc >= need:
            break
    return max(1, n)


def fit_messages_to_context(messages, history_pairs, *, tools, use_think, context_tokens,
                            n_images=0, tokenizer=None, measure=None):
    """(맞춘 messages, 남은 history_pairs, 측정 토큰 또는 None).

    messages = [system, *history(2·history_pairs), 현재 user, *도구 왕복…]. 원본은 바꾸지 않는다.
    prompt + RESPONSE_RESERVE + IMAGE_MARGIN·n_images ≤ context_tokens가 될 때까지 오래된 쌍부터
    떨구고 재측정한다(최대 MAX_FIT_ROUNDS). 측정 실패(None)면 무변경·None. 히스토리가 0쌍인데도
    초과면 경고만 남기고 그대로 돌려준다(llama-server 오류가 오늘처럼 표면화된다).
    """
    measure = measure or measure_prompt_tokens
    msgs = list(messages)
    pairs = int(history_pairs)
    reserve = RESPONSE_RESERVE_TOKENS + IMAGE_MARGIN_TOKENS * int(n_images or 0)
    limit = int(context_tokens) - reserve

    measured = measure(msgs, tools, use_think)
    if measured is None:
        return msgs, pairs, None
    initial = measured
    rounds = 0
    while measured > limit and pairs > 0 and rounds < MAX_FIT_ROUNDS:
        history = msgs[1:1 + 2 * pairs]
        n = min(pairs, _pairs_to_drop(measured - limit, history, tokenizer))
        del msgs[1:1 + 2 * n]
        pairs -= n
        rounds += 1
        measured = measure(msgs, tools, use_think)
        if measured is None:
            return msgs, pairs, None
    if measured > limit:
        logger.warning(
            f"⚠️ [컨텍스트 가드] 히스토리를 {'모두 ' if pairs == 0 else ''}제외해도 초과 "
            f"(측정 {measured} + 예약 {reserve} > n_ctx {context_tokens}) — "
            f"CONTEXT를 늘리거나 도구 카테고리를 줄이세요")
    elif rounds:
        logger.info(f"[컨텍스트 가드] 히스토리 {int(history_pairs) - pairs}쌍 제외 "
                    f"(측정 {initial} → {measured} / n_ctx {context_tokens}, 예약 {reserve})")
    return msgs, pairs, measured
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/ai/test_context_guard.py -q`
Expected: 8 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/context_guard.py tests/ai/test_context_guard.py
git commit -m "feat(ai): context_guard.fit_messages_to_context — 실측 기반 히스토리 드롭 (스펙 2026-09-07 B)"
```

---

### Task 5: `context_guard.measure_prompt_tokens` — llama-server 실측

**Files:**
- Modify: `Core/ai/context_guard.py`
- Test: `tests/ai/test_context_guard.py`

- [ ] **Step 1: 실패 테스트 작성** — 파일 끝에 추가

```python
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
    monkeypatch.setattr(guard.requests, "post",
                        lambda *a, **k: (_ for _ in ()).throw(ConnectionError("refused")))
    guard.reset_measure_warning()
    with caplog.at_level("WARNING"):
        guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], None, False)
        guard.measure_prompt_tokens([{"role": "user", "content": "hi"}], None, False)
    assert sum("측정 실패" in r.getMessage() for r in caplog.records) == 1
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/ai/test_context_guard.py -k measure -q`
Expected: FAILED — `AttributeError: module ... has no attribute 'requests'` / `NotImplementedError`

- [ ] **Step 3: 구현** — `Core/ai/context_guard.py`의 import와 `measure_prompt_tokens`를 교체

```python
import requests

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
```

```python
_last_warned_reason = None


def reset_measure_warning() -> None:
    """테스트용 — 사유별 1회 경고 상태 초기화."""
    global _last_warned_reason
    _last_warned_reason = None


def _warn_once(reason: str) -> None:
    global _last_warned_reason
    if reason == _last_warned_reason:
        return
    _last_warned_reason = reason
    logger.warning(f"⚠️ [컨텍스트 가드] 측정 실패 — 휴리스틱으로 진행: {reason}")


def measure_prompt_tokens(messages, tools, use_think) -> Optional[int]:
    """llama-server /apply-template → /tokenize로 실제 프롬프트 토큰 수를 잰다.

    apply-template은 chat/completions와 같은 파서를 쓰므로 tools 렌더·think 프리필까지 포함된
    최종 프롬프트 문자열을 준다. tokenize는 add_special=false(템플릿이 이미 스페셜 토큰을 담고 있다)로
    센다. 미기동·타임아웃·4xx·JSON 이상이면 None — 호출자는 휴리스틱으로 진행한다(스펙 §2-7).
    """
    base = llm_handler.LLAMA_SERVER_URL.rstrip("/")
    headers = llm_handler._llm_auth_headers()
    body = {"messages": messages, "chat_template_kwargs": {"enable_thinking": bool(use_think)}}
    if tools:
        body["tools"] = tools
    try:
        r = requests.post(f"{base}/apply-template", json=body, headers=headers,
                          timeout=MEASURE_TIMEOUT_SEC)
        r.raise_for_status()
        prompt = r.json()["prompt"]
        r = requests.post(f"{base}/tokenize", json={"content": prompt, "add_special": False},
                          headers=headers, timeout=MEASURE_TIMEOUT_SEC)
        r.raise_for_status()
        tokens = r.json()["tokens"]
        n = len(tokens)
    except Exception as e:      # noqa: BLE001 — 어떤 실패든 가드만 끄고 채팅은 계속
        _warn_once(f"{type(e).__name__}: {e}"[:200])
        return None
    return n
```

예외 메시지는 사유 문자열로 쓰되 `KeyError('prompt')`처럼 짧게 남는다.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/ai/test_context_guard.py -q`
Expected: 전부 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/context_guard.py tests/ai/test_context_guard.py
git commit -m "feat(ai): context_guard.measure_prompt_tokens — llama-server apply-template+tokenize 실측"
```

---

### Task 6: `llm_handler` — `measured_prompt_tokens`로 응답 한도 계산

**Files:**
- Modify: `Core/ai/llm_handler.py:450-540` (`_prepare_llm_payload`), `541-548` (`_execute_llm_request`), `657-666` (`run_jarvis_turn`), `703-717` (`stream_jarvis_turn`)
- Test: `tests/ai/test_llm_handler_jarvis.py`

- [ ] **Step 1: 실패 테스트 작성** — `test_fallback_without_extra_keeps_legacy_ratio` 뒤에 추가

```python
def test_measured_prompt_tokens_sets_max_tokens_exactly(monkeypatch):
    """측정값이 있으면 응답 한도 = 정렬 컨텍스트 − 측정값(0.8 배율 없음, 하한 256) — 스펙 2026-09-07 §2-6."""
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 9000}],
                                     extra_prompt_tokens=1000, measured_prompt_tokens=7000)
    assert sent["max_tokens"] == 8192 - 7000
    sent2 = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x"}], measured_prompt_tokens=8100)
    assert sent2["max_tokens"] == 256


def test_measured_prompt_tokens_keeps_image_margin(monkeypatch, tmp_path):
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    img = tmp_path / "a.png"
    img.write_bytes(b"\x89PNG")
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler._execute_llm_request([{"role": "user", "content": "x"}], image_paths=[str(img)],
                                     measured_prompt_tokens=3000)
    assert sent["max_tokens"] == 8192 - 3000 - 2048


def test_run_and_stream_jarvis_turn_accept_measured(monkeypatch):
    sent = _capture_payload(monkeypatch, {"content": "ok"})
    llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], measured_prompt_tokens=4000)
    assert sent["max_tokens"] > 0
    import inspect
    assert "measured_prompt_tokens" in inspect.signature(llm_handler.stream_jarvis_turn).parameters
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/ai/test_llm_handler_jarvis.py -k measured -q`
Expected: 3 FAILED — `TypeError: ... unexpected keyword argument 'measured_prompt_tokens'`

- [ ] **Step 3: 구현**

`_prepare_llm_payload` 시그니처에 `measured_prompt_tokens: Optional[int] = None` 추가하고, `if GLOBAL_TOKENIZER:` 분기 **앞**에 다음을 넣는다(측정값이 있으면 토크나이저 분기·폴백 분기를 모두 건너뛴다):

```python
    if measured_prompt_tokens is not None:
        # 컨텍스트 가드가 llama-server로 실측한 프롬프트 길이 — 휴리스틱 대신 그대로 쓴다(스펙 2026-09-07 §2-6).
        available_space = aligned_context - int(measured_prompt_tokens)
        if image_paths:
            available_space -= len(image_paths) * 2048
        dynamic_max_tokens = max(available_space, MIN_RESPONSE_TOKENS)
        print(f"📊 [실측 토큰] 컨텍스트: {aligned_context} / 입력: {measured_prompt_tokens} / 응답 한도: {dynamic_max_tokens}")
    elif GLOBAL_TOKENIZER:
        ...(기존 토크나이저 분기 그대로)
    else:
        ...(기존 폴백 분기 그대로)
```

`_execute_llm_request`에 `measured_prompt_tokens: Optional[int] = None` 인자를 추가하고 `_prepare_llm_payload(..., measured_prompt_tokens=measured_prompt_tokens)`로 전달. `run_jarvis_turn`·`stream_jarvis_turn` 시그니처 끝에 `measured_prompt_tokens: Optional[int] = None`을 추가하고 각각 `_execute_llm_request`/`_prepare_llm_payload` 호출에 넘긴다(`stream_jarvis_turn`은 `cancel` 앞이 아니라 **맨 끝** 키워드로 둔다 — 기존 위치 인자 호출 호환).

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/ai/test_llm_handler_jarvis.py tests/ai/test_llm_stream_tools.py tests/ai/test_llm_handler.py -q`
Expected: 전부 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/llm_handler.py tests/ai/test_llm_handler_jarvis.py
git commit -m "feat(llm): measured_prompt_tokens — 실측 프롬프트 길이로 응답 한도 계산"
```

---

### Task 7: `chat.py` 배선 — 뷰 예약·`history_pairs`·루프 가드

**Files:**
- Modify: `Core/server/handlers/chat.py` (`_prepare_tool_context`, `_run_jarvis_chat`, `_consume_jarvis_stream`, `_run_jarvis_chat_streaming`)
- Modify(스텁 시그니처): `tests/server/test_ws_chat_jarvis.py:64,78-79,552-553`, `tests/server/test_ws_chat_jarvis_stream.py:59,75-76`, `tests/server/test_ws_chat_stream.py:40`, `tests/server/test_ws_chat_web_tools.py:52,79-80,317,334-335`, `tests/server/test_server_logging.py:57`
- Test: `tests/server/test_ws_chat_jarvis_stream.py`, `tests/server/test_ws_chat_jarvis.py`

- [ ] **Step 1: 기존 스텁을 새 인자와 호환되게 고친다**

`fetch_chat_context` 람다 5곳: `lambda db, tok, ctx: ([], "")` → `lambda db, tok, ctx, **kw: ([], "")`
(`test_server_logging.py:57`은 여러 줄이면 같은 방식으로 `**kw` 추가.)

`fake_turn`/`boom_turn`/`fake_run_jarvis_turn`(레거시) 시그니처: `use_lora=False)` → `use_lora=False, measured_prompt_tokens=None)`
`fake_stream_jarvis_turn` 2곳: `use_lora=False, cancel=None)` → `use_lora=False, cancel=None, measured_prompt_tokens=None)`

각 env 픽스처(`test_ws_chat_jarvis.py`·`test_ws_chat_jarvis_stream.py`·`test_ws_chat_web_tools.py` 두 픽스처·`test_ws_chat_stream.py`)에 네트워크 차단용 한 줄 추가:

```python
    monkeypatch.setattr(chat.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
```

- [ ] **Step 2: 실패 테스트 작성** — `tests/server/test_ws_chat_jarvis_stream.py` 끝에 추가

```python
# ── 컨텍스트 가드 배선 (스펙 2026-09-07 §2-5) ─────────────────────────────

def test_guard_runs_before_every_llm_call_and_drops_history(env, monkeypatch):
    """도구 왕복 1회 = LLM 호출 2회 → 가드 2회. 두 번째 측정만 초과시키면 두 번째 호출의 messages에서
    가장 오래된 히스토리 쌍이 빠진다."""
    hist = [{"role": "user", "content": "옛날 질문"}, {"role": "assistant", "content": "옛날 답"},
            {"role": "user", "content": "최근 질문"}, {"role": "assistant", "content": "최근 답"}]
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx, **kw: (list(hist), ""))
    monkeypatch.setattr(chat.llm_prompts, "build_jarvis_chat_messages",
                        lambda text, logs, *a, **k: [{"role": "system", "content": "sys"}, *logs,
                                                     {"role": "user", "content": text}])
    measurements = iter([1000, 9000, 1000])       # 1차 이내, 2차 초과→드롭→재측정 이내
    measured_seen = []
    monkeypatch.setattr(chat.context_guard, "measure_prompt_tokens",
                        lambda msgs, tools, think: measured_seen.append(len(msgs)) or next(measurements))
    env.turns.append([("message", _msg("", [("get_volume", {})]))])
    env.turns.append([("content", "볼륨은 30이에요."), ("message", _msg("볼륨은 30이에요."))])
    ws = FakeWebSocket()

    async def resolve(task):
        req = await ws.next_request()
        await tool_waiter.resolve(req["call_id"], {"ok": True, "output": "30"})

    _run(ws, {"text": "볼륨 알려줘", "jarvis": _jarvis()}, during=resolve)
    assert len(measured_seen) == 3
    first, second = env.seen[0][0], env.seen[1][0]
    assert any(m["content"] == "옛날 질문" for m in first)
    assert not any(m["content"] == "옛날 질문" for m in second)
    assert any(m["content"] == "최근 질문" for m in second)
    assert env.measured == [1000, 1000]
```

`env.seen`·`env.measured`가 없으면 픽스처의 `fake_stream_jarvis_turn`에 아래를 넣어 노출한다(기존 픽스처 반환 SimpleNamespace에 `seen=seen, measured=measured` 추가):

```python
    seen, measured = [], []
    def fake_stream_jarvis_turn(messages, tools, use_think=False, image_paths=None,
                                extra_prompt_tokens=0, use_lora=False, cancel=None,
                                measured_prompt_tokens=None):
        seen.append(([dict(m) for m in messages], list(tools or [])))
        measured.append(measured_prompt_tokens)
        ...(기존 스크립트 소비 로직)
```

`_run(..., during=...)` 시그니처는 파일의 기존 헬퍼를 따른다(`grep -n "def _run" tests/server/test_ws_chat_jarvis_stream.py`).

레거시 경로에도 같은 테스트를 `tests/server/test_ws_chat_jarvis.py`에 추가한다(`env.replies`에 `_msg("", [("get_volume", {})])`, `_msg("볼륨은 30이에요.")` 두 개를 넣고 `env.seen[0][0]`/`env.seen[1][0]`으로 같은 단언; `env.measured`는 픽스처 `fake_turn`에 `measured.append(measured_prompt_tokens)` 추가).

- [ ] **Step 3: 실패 확인**

Run: `python -m pytest tests/server/test_ws_chat_jarvis_stream.py tests/server/test_ws_chat_jarvis.py -k guard -q`
Expected: 2 FAILED — `AttributeError: module 'Core.server.handlers.chat' has no attribute 'context_guard'`

- [ ] **Step 4: 구현**

(1) import 추가(`chat.py:18` 근처): `import Core.ai.context_guard as context_guard`

(2) `_prepare_tool_context`의 컨텍스트 조회를 교체:

```python
    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        # DB 트리밍 예산은 모드와 무관하게 CONTEXT 기준. tools 정의가 먹는 몫은 뷰 예약으로만 넘겨
        # 프롬프트 뷰에서 더 잘라낸다 — 자비스 턴이 DB 경계를 옮기던 부수 효과 제거(스펙 2026-09-07 §2-8).
        recent_logs, memory_block = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, _context_tokens(),
            view_reserve_tokens=tools_tokens,
        )
    finally:
        db.close()
```

`asyncio.to_thread`는 키워드를 그대로 전달하므로 위 형태로 된다. 반환 SimpleNamespace에 `history_pairs=len(recent_logs) // 2` 추가.

(3) 가드 헬퍼를 `_prepare_tool_context` 위에 추가:

```python
async def _guard_context(ctx, use_tools, use_think, image_paths):
    """도구 루프의 매 LLM 호출 직전 — 실측으로 프롬프트를 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 §2-5).
    ctx.messages·ctx.history_pairs를 갱신하고 측정 토큰(또는 None)을 돌려준다."""
    ctx.messages, ctx.history_pairs, measured = await asyncio.to_thread(
        functools.partial(
            context_guard.fit_messages_to_context, ctx.messages, ctx.history_pairs,
            tools=use_tools or None, use_think=use_think, context_tokens=_context_tokens(),
            n_images=len(image_paths or []), tokenizer=llm_handler.GLOBAL_TOKENIZER))
    return measured
```

(4) 레거시 루프 `_run_jarvis_chat`: 지역 변수 `messages = ctx.messages`를 그대로 쓰던 것을 **`ctx.messages`로 통일**한다(가드가 리스트를 교체하므로). 즉 `tools, tools_tokens, valid_paths, messages, turn_cache = (...)`에서 `messages`를 빼고, 루프 안 `messages.append`/`messages.extend`/`run_jarvis_turn(messages, …)`를 `ctx.messages`로 바꾼 뒤 호출 직전에:

```python
            measured = await _guard_context(ctx, use_tools, use_think, image_paths)
            msg = await asyncio.to_thread(
                llm_handler.run_jarvis_turn, ctx.messages, use_tools, use_think,
                image_paths or None, tools_tokens if use_tools else 0, use_lora,
                measured
            )
```

(`run_jarvis_turn`의 7번째 위치 인자가 `measured_prompt_tokens` — Task 6 시그니처 순서와 맞춘다.)

(5) 스트리밍 루프 `_run_jarvis_chat_streaming`: `_consume_jarvis_stream` 호출 직전에 `measured = await _guard_context(ctx, use_tools, use_think, image_paths)`를 넣고, `_consume_jarvis_stream(..., emitter, measured)`로 넘긴다. `_consume_jarvis_stream` 시그니처에 `measured_prompt_tokens=None`을 추가하고 `llm_handler.stream_jarvis_turn(messages, tools, use_think, image_paths, tools_tokens, use_lora, cancel=cancel_ev, measured_prompt_tokens=measured_prompt_tokens)`로 전달.

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/server -q`
Expected: 전부 passed (기존 자비스·웹툴·스트리밍·로깅 테스트 포함)

- [ ] **Step 6: 커밋**

```bash
git add Core/server/handlers/chat.py tests/server
git commit -m "feat(server): 도구 루프 매 호출 전 컨텍스트 가드 + 뷰 예약으로 DB 경계 보존 (스펙 2026-09-07)"
```

---

### Task 8: 수동 검증 스크립트·전체 테스트·스펙 부록

**Files:**
- Create: `tests/manual_context_budget_check.py`
- Modify: `docs/superpowers/specs/2026-09-07-jarvis-context-overflow-design.md` (부록 A)

- [ ] **Step 1: 수동 검증 스크립트** — 세션 스크래치의 `jarvis_budget_repro.py`를 옮겨 A·C 적용 후 합계를 찍는다. `tests/` 아래지만 파일명이 `test_`로 시작하지 않아 pytest가 수집하지 않는다(`manual_memory_check.py`와 같은 관례).

```python
"""수동 확인 — 히스토리·기억이 가득 찬 DB에서 자비스 프롬프트 실측 토큰(스펙 2026-09-07 §6).

실행: python tests/manual_context_budget_check.py   (HF 캐시에 unsloth/Qwen3.8-27B 토크나이저 필요)
기대: A·C 적용 후 '프롬프트 전체' ≤ CONTEXT − 512 (가드 없이도 대부분 이내), 가드 시뮬레이션 후 항상 이내.
"""
import os, sys, shutil, sqlite3
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, ROOT); os.chdir(ROOT)

import Core.runtime.server_config as sc
sc.reload()
CONTEXT = int(sc.LLM.CONTEXT)
repro_db = os.path.join(ROOT, "temp_images", "context_check.db")
shutil.copy(os.path.join(ROOT, "data", "lucia.db"), repro_db)
sc.DB_PATH = repro_db

from Core.db.sql import DatabaseManager
import Core.ai.memory as memory, Core.ai.jarvis_tools as jarvis_tools, Core.ai.llm_prompts as llm_prompts
import Core.ai.context_guard as guard
from transformers import AutoTokenizer
tok = AutoTokenizer.from_pretrained("unsloth/Qwen3.8-27B")

c = sqlite3.connect(repro_db)
base = c.execute("select user, assistant from logs order by id").fetchall() or [("질문", "답")]
c.execute("update memoryState set window_start_log_id = 0")
for i in range(120):
    u, a = base[i % len(base)]
    c.execute("insert into logs(user, assistant, emotion, userTime, assistantTime) values(?,?,?,?,?)",
              (f"{u} ({i})", f"{a} ({i})", "Neutral", "2026-09-07 10:00:00", "2026-09-07 10:00:05"))
c.execute("delete from memoryFacts")
for k in range(30):
    c.execute("insert into memoryFacts(content, category, origin, created_at, updated_at) values(?,?,?,?,?)",
              (f"사용자는 {k}번째로 방울토마토를 좋아하고 주말마다 CUDA 백엔드를 손본다.", "other", "extracted",
               "2026-09-07 10:00:00", "2026-09-07 10:00:00"))
c.commit(); c.close()

tools = jarvis_tools.build_tools({"allow_shell": False})
tools_tokens = jarvis_tools.estimate_tools_tokens(tools, None)
db = DatabaseManager()
try:
    logs, block = memory.fetch_chat_context(db, None, CONTEXT, view_reserve_tokens=tools_tokens)
    print("DB 경계:", db.fetch_memory_state()["window_start_log_id"])
finally:
    db.close()
messages = llm_prompts.build_jarvis_chat_messages("메모장 열어줘", logs, "Neutral", memory_block=block)

def measure(msgs, tls, think):
    return len(tok.encode(tok.apply_chat_template(msgs, tools=tls, tokenize=False,
                                                  add_generation_prompt=True, enable_thinking=think)))

before = measure(messages, tools, False)
fitted, pairs, after = guard.fit_messages_to_context(messages, len(logs) // 2, tools=tools, use_think=False,
                                                     context_tokens=CONTEXT, measure=measure)
print(f"히스토리 {len(logs)//2}쌍 → 가드 후 {pairs}쌍 | 실측 {before} → {after} / n_ctx {CONTEXT} "
      f"(예약 {guard.RESPONSE_RESERVE_TOKENS}) → {'OK' if after + guard.RESPONSE_RESERVE_TOKENS <= CONTEXT else 'FAIL'}")
os.remove(repro_db)
```

- [ ] **Step 2: 실행**

Run: `"C:/Users/USERNAME/.conda/envs/projectLucia/python.exe" tests/manual_context_budget_check.py`
Expected: 마지막 줄 `... → OK`, `DB 경계`는 일반 채팅 예산 기준 값(자비스 예산 기준보다 작은 id).

- [ ] **Step 3: 전체 테스트**

Run: `python -m pytest -q -x`
Expected: 전부 passed (기존 1833 + 신규 ≈ 20)

- [ ] **Step 4: 스펙 부록 A 추가** — 스펙 문서 끝에 실행 결과를 표로 기록(가드 전/후 실측, DB 경계, 테스트 수).

- [ ] **Step 5: 커밋**

```bash
git add tests/manual_context_budget_check.py docs/superpowers/specs/2026-09-07-jarvis-context-overflow-design.md
git commit -m "test: 컨텍스트 예산 수동 검증 스크립트 + 스펙 부록 A 실측"
```
