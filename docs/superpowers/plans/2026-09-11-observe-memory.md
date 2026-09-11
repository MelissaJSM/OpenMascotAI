# 리얼톡 장기 기억 주입 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 리얼톡 발화 호출이 장기 기억(메모+사실)을 알고, 추출기가 사용자 대답 바로 앞의 리얼톡·알림 발화를 맥락으로 보게 한다.

**Architecture:** `memory.fetch_background_memory_block`이 순수 조회로 기억 블록을 만들고, 관찰 핸들러가 발화 직전에 이를 조회해 발화 빌더(스트리밍·단발 모두)에 넘긴다. 추출기는 사용자 쌍 직전 행이 BackgroundEvent이고 30분 이내면 `lead_in`으로 붙여 `assistant(먼저 건넨 말):` 한 줄로 렌더링한다.

**Tech Stack:** Python 3.13, SQLite, pytest (conda env `ProjectLucia`, 서버 루트 `OpenMascotAI_Server`)

**스펙:** `docs/superpowers/specs/2026-09-11-observe-memory-design.md`

**주의 — 사용자 미커밋 변경:** `Core/ai/llm_handler.py`·`tests/ai/test_llm_handler.py` 등에 사용자 작업이 올라가 있다. 이 계획은 `tests/ai/test_llm_handler.py`를 건드리지 않는다. `Core/ai/llm_handler.py`는 한 줄만 바꾸고, 커밋할 때 **내 hunk만** 인덱스에 올린다(Task 2 Step 6).

테스트 실행 명령(서버 루트에서):
```bash
conda run -n ProjectLucia python -m pytest <경로> -q
```

---

### Task 1: 리얼톡용 기억 블록 조회

**Files:**
- Modify: `Core/ai/memory.py` (fetch_chat_context 뒤에 함수 추가)
- Test: `tests/db/test_memory.py` (fetch_chat_context 테스트 묶음 뒤)

- [ ] **Step 1: 실패하는 테스트 작성**

```python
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
```

- [ ] **Step 2: 실패 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/db/test_memory.py -q -k background_memory_block`
Expected: FAIL — `AttributeError: module 'Core.ai.memory' has no attribute 'fetch_background_memory_block'`

- [ ] **Step 3: 구현** — `Core/ai/memory.py` 맨 끝(fetch_chat_context 뒤)에 추가

```python
def fetch_background_memory_block(db, tokenizer) -> str:
    """리얼톡(관찰 발화) 호출에 넣을 기억 블록 — 메모 블록 + **전체** 사실 블록(스펙 2026-09-11 observe-memory §3-1).

    채팅과 달리 발화 호출에는 히스토리가 없으므로 창 안에 원문이 있는 사실도 숨기지 않는다(정렬은
    select_visible_facts와 같다). 경계·워터마크는 읽지도 쓰지도 않는 순수 조회다. 장기기억이 꺼져 있으면 "".
    """
    if not server_config.LLM.MEMORY_ENABLE:
        return ""
    note_block = format_user_note_block(db.fetch_user_note())
    facts = sorted(db.fetch_facts(), key=lambda f: (_category_rank(f.get("category")), f["id"]))
    blocks = (note_block,
              format_memory_block(facts, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS))
    return "\n\n".join(b for b in blocks if b)
```

- [ ] **Step 4: 통과 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/db/test_memory.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/memory.py tests/db/test_memory.py
git commit -m "feat(observe): 리얼톡용 기억 블록 조회(fetch_background_memory_block)"
```

---

### Task 2: 발화 빌더에 기억 블록·절제 규칙, 단발 경로 전달

**Files:**
- Modify: `Core/ai/llm_prompts.py` (`_build_observe_speak_messages`)
- Modify: `Core/ai/llm_handler.py` (OBSERVE_SPEAK 분기 한 줄)
- Test: `tests/ai/test_llm_prompts_observe.py`

- [ ] **Step 1: 실패하는 테스트 작성** — 파일 끝에 추가

```python
# ── 발화 호출의 장기 기억 (스펙 2026-09-11 observe-memory §3-2) ──────────────────

def test_speak_system_unchanged_without_memory_block(monkeypatch):
    _set_persona(monkeypatch)
    plain = llm_prompts._build_observe_speak_messages("x", None)[0]["content"]
    assert llm_prompts._build_observe_speak_messages("x", None, memory_block="")[0]["content"] == plain
    assert "이미 답한 것" not in plain


def test_speak_system_puts_memory_between_persona_and_instruction_with_rule(monkeypatch):
    _set_persona(monkeypatch)
    block = "[기억하고 있는 사실]\n- (관계) 사용자는 연애 중이 아니다"
    system = llm_prompts._build_observe_speak_messages("x", None, memory_block=block)[0]["content"]
    assert system.startswith("페르소나 본문\n\n" + block)
    assert system.index(block) < system.index("[관찰 발화 지침]")
    assert "5. " in system and "이미 답한 것은 다시 묻지 않습니다" in system
    assert "화면과 상관없는 기억" in system


def test_generate_llm_response_passes_memory_block_to_speak_builder(monkeypatch):
    from Core.ai import llm_handler
    _set_persona(monkeypatch)
    seen = {}
    monkeypatch.setattr(llm_handler, "_execute_llm_request", lambda messages, **kw: seen.setdefault("m", messages))
    llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "",
                                      memory_block="[기억하고 있는 사실]\n- 기억 A")
    assert "- 기억 A" in seen["m"][0]["content"]
```

- [ ] **Step 2: 실패 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/ai/test_llm_prompts_observe.py -q -k "memory"`
Expected: FAIL — `TypeError: ... unexpected keyword argument 'memory_block'`

- [ ] **Step 3: 빌더 구현** — `Core/ai/llm_prompts.py`

`_SPEAK_LEVEL_LINES` 정의 뒤에 상수 추가:
```python
# 발화 호출에 장기 기억이 들어갈 때만 붙는 규칙(스펙 2026-09-11 observe-memory §3-2) — 기억 언급 절제.
_SPEAK_MEMORY_RULE = (
    "5. [사용자가 직접 남긴 기억]·[기억하고 있는 사실]은 앞뒤가 맞지 않는 말을 피하는 데 씁니다. "
    "사용자가 이미 답한 것은 다시 묻지 않습니다. 기억은 지금 화면과 직접 관련될 때만 가볍게 언급하고, "
    "화면과 상관없는 기억을 꺼내 말을 만들지 않습니다.\n"
)
```

함수 시그니처·본문 변경:
```python
def _build_observe_speak_messages(user_input, history_log=None, level="normal", memory_block=""):
    """(기존 docstring 유지) + 끝에 한 줄:
    memory_block(스펙 2026-09-11 observe-memory §3-2)이 있으면 persona 뒤·지침 앞에 두고 규칙 5를 붙인다.
    없으면 system은 종전과 한 글자도 다르지 않다."""
    ...  # persona·observer_name·level_line·instruction 조립은 그대로
    if memory_block:
        system = f"{persona}\n\n{memory_block}{instruction}{_SPEAK_MEMORY_RULE}"
    else:
        system = persona + instruction
    messages = [{"role": "system", "content": system}]
```
(instruction은 `"\n\n[관찰 발화 지침]\n"`으로 시작하고 `"\n"`으로 끝나므로 규칙 5가 새 줄로 이어진다.)

- [ ] **Step 4: 단발 경로 구현** — `Core/ai/llm_handler.py` OBSERVE_SPEAK 분기

```python
        messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level,
                                                 memory_block=memory_block)
```

- [ ] **Step 5: 통과 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/ai/test_llm_prompts_observe.py -q`
Expected: 전부 PASS

- [ ] **Step 6: 커밋 — llm_handler.py는 내 hunk만**

사용자 미커밋 변경을 섞지 않도록 HEAD 버전에 내 한 줄만 적용한 blob을 인덱스에 올린다.
```bash
git show HEAD:OpenMascotAI_Server/Core/ai/llm_handler.py > "$TMP/llm_handler_head.py"
python - "$TMP/llm_handler_head.py" <<'EOF'
import sys, pathlib
p = pathlib.Path(sys.argv[1]); s = p.read_text(encoding="utf-8")
old = "messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level)\n"
new = ("messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level,\n"
       "                                                 memory_block=memory_block)\n")
assert s.count(old) == 1; p.write_text(s.replace(old, new), encoding="utf-8")
EOF
blob=$(git hash-object -w "$TMP/llm_handler_head.py")
git update-index --cacheinfo 100644,$blob,OpenMascotAI_Server/Core/ai/llm_handler.py
git add Core/ai/llm_prompts.py tests/ai/test_llm_prompts_observe.py
git diff --cached --stat   # llm_handler.py가 +2 -1만인지 확인
git commit -m "feat(observe): 발화 빌더에 장기 기억 블록·언급 절제 규칙"
```
(파일 줄바꿈이 CRLF면 파이썬 스크립트를 `newline=""`로 읽고 쓴다. 커밋 뒤 `git diff Core/ai/llm_handler.py`에 사용자 변경만 남아야 한다.)

---

### Task 3: 관찰 핸들러가 발화 직전에 기억 조회

**Files:**
- Modify: `Core/server/handlers/observe.py`
- Test: `tests/server/test_ws_observe.py`, `tests/server/test_ws_observe_stream.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/server/test_ws_observe.py`의 `test_speak_history_carries_recent_utterances` 뒤:
```python
def test_speak_call_gets_memory_block(observe_env, monkeypatch):
    """발화 호출에 장기 기억 블록이 들어간다(스펙 2026-09-11 observe-memory §3-3)."""
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    monkeypatch.setattr(handlers.observe, "_fetch_speak_memory_block", lambda: "[기억하고 있는 사실]\n- 솔로")
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert seen[0].get("memory_block", "") == ""           # 관찰(비전) 호출에는 넣지 않는다
    assert seen[1]["memory_block"] == "[기억하고 있는 사실]\n- 솔로"


def test_memory_lookup_failure_falls_back_to_empty(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    monkeypatch.setattr(handlers.observe.memory, "fetch_background_memory_block",
                        lambda db, tok: (_ for _ in ()).throw(RuntimeError("db down")))
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert seen[1]["memory_block"] == ""
    assert any(f.get("op") == "observe_result" for f in ws.sent)


def test_fetch_speak_memory_block_reads_real_db(monkeypatch):
    from Core.db.sql import DatabaseManager
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    DatabaseManager().insert_fact("사용자는 연애 중이 아니다", "relationship")
    assert "사용자는 연애 중이 아니다" in handlers.observe._fetch_speak_memory_block()
```

`tests/server/test_ws_observe_stream.py`의 `test_empty_stream_declines` 뒤:
```python
def test_streaming_speak_prompt_has_memory_block(env, monkeypatch):
    monkeypatch.setattr(handlers.observe, "_fetch_speak_memory_block", lambda: "[기억하고 있는 사실]\n- 솔로")
    env.pieces.extend(["오, 코드 짜시네요!"])
    _run(FakeWebSocket(), env)
    assert "- 솔로" in env.speak["messages"][0]["content"]
```

- [ ] **Step 2: 실패 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/server/test_ws_observe.py tests/server/test_ws_observe_stream.py -q -k memory`
Expected: FAIL — `_fetch_speak_memory_block` 없음 / `KeyError: 'memory_block'`

- [ ] **Step 3: 구현** — `Core/server/handlers/observe.py`

import 추가:
```python
import Core.ai.llm_handler as llm_handler
from Core.db.sql import DatabaseManager
```

모듈 함수(`_since_text` 근처):
```python
def _fetch_speak_memory_block() -> str:
    """발화 호출용 장기 기억 블록(스펙 2026-09-11 observe-memory §3-3). 동기 — 호출자가 스레드로 넘긴다.
    조회 실패는 경고 뒤 "" — 기억 때문에 발화가 막히면 안 된다."""
    try:
        return memory.fetch_background_memory_block(DatabaseManager(), llm_handler.GLOBAL_TOKENIZER)
    except Exception as e:
        logger.warning(f"⚠️ Observe 기억 블록 조회 실패(기억 없이 진행): {e}")
        return ""
```
(DatabaseManager 메서드는 각자 연결을 열고 닫으므로 별도 close가 필요 없다.)

발화 호출부(`history = [...]` 바로 뒤):
```python
        memory_block = await asyncio.to_thread(_fetch_speak_memory_block)
```
`run_speak`의 `generate_llm_response(...)`에 `memory_block=memory_block` 추가, 스트리밍의
`_build_observe_speak_messages(speak_input, history, level=level)`를
`_build_observe_speak_messages(speak_input, history, level=level, memory_block=memory_block)`로.

- [ ] **Step 4: 통과 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/server/test_ws_observe.py tests/server/test_ws_observe_stream.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/server/handlers/observe.py tests/server/test_ws_observe.py tests/server/test_ws_observe_stream.py
git commit -m "feat(observe): 발화 직전 장기 기억 조회·스트리밍/단발 모두 전달"
```

---

### Task 4: 직전 로그 행 조회 `fetch_log_before`

**Files:**
- Modify: `Core/db/sql_memory.py` (`fetch_logs_for_extraction` 뒤)
- Test: `tests/db/test_sql_memory.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
def test_fetch_log_before_returns_previous_row_or_none(db):
    db.insert_log("u1", "a1", "neutral", "2026-09-11 10:00:00", "2026-09-11 10:00:01")
    db.insert_log("u2", "a2", "neutral")
    db.insert_log("u3", "a3", "neutral")
    db.delete_log(2)
    assert db.fetch_log_before(1) is None
    row = db.fetch_log_before(3)
    assert (row["id"], row["user"], row["assistant"], row["userTime"]) == (1, "u1", "a1", "2026-09-11 10:00:00")
```

- [ ] **Step 2: 실패 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/db/test_sql_memory.py -q -k fetch_log_before`
Expected: FAIL — `AttributeError: 'DatabaseManager' object has no attribute 'fetch_log_before'`

- [ ] **Step 3: 구현**

```python
    def fetch_log_before(self, log_id: int):
        """id가 log_id보다 작은 가장 최근 로그 1행(id·user·assistant·userTime) 또는 None.
        추출기가 배치 첫 사용자 쌍 앞의 관찰·알림 발화(lead-in)를 찾을 때 쓴다 — 워터마크 이전 행이어도 된다
        (스펙 2026-09-11 observe-memory §3-4)."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute("SELECT id, user, assistant, userTime FROM logs WHERE id < ? ORDER BY id DESC LIMIT 1",
                        (int(log_id),))
            row = cur.fetchone()
            cur.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 직전 로그 조회 실패: {e}")
            return None
        finally:
            self.close()
```

- [ ] **Step 4: 통과 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/db/test_sql_memory.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/db/sql_memory.py tests/db/test_sql_memory.py
git commit -m "feat(memory): 직전 로그 행 조회 fetch_log_before"
```

---

### Task 5: 추출기 lead-in 맥락

**Files:**
- Modify: `Core/ai/memory.py` (상수·EXTRACT_SYSTEM_PROMPT·build_extract_messages·run_pending_extraction·새 `_attach_lead_ins`)
- Test: `tests/db/test_memory.py`

- [ ] **Step 1: 실패하는 테스트 작성 + 기존 테스트 기대값 갱신**

기존 `test_run_pending_extraction_skips_background_rows_but_advances_watermark`의 뒷부분을 다음으로 바꾼다(행 2가 행 3의 lead-in이 되므로 "선제" 부재 단언이 더는 맞지 않다 — 뒤따르는 배경 행 4는 여전히 안 들어간다):
```python
    extract_env.insert_log("진짜 대화", "응답", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "뒤 발화", "neutral")
    memory.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    body = called[0][1]["content"]
    assert "진짜 대화" in body and "뒤 발화" not in body
    assert "assistant(먼저 건넨 말): 또 선제 발화" in body      # 직전 배경 행은 맥락으로(observe-memory §3-4)
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 4
```

새 테스트(`test_run_pending_extraction_passes_user_note_to_prompt` 근처):
```python
# ── 추출기 lead-in (스펙 2026-09-11 observe-memory §3-4) ─────────────────────

def test_extract_prompt_explains_lead_in_line():
    assert "assistant(먼저 건넨 말):" in memory.EXTRACT_SYSTEM_PROMPT
    assert "사실을 뽑지 않습니다" in memory.EXTRACT_SYSTEM_PROMPT


def test_build_extract_messages_renders_lead_in_before_user_line():
    pairs = [{"id": 2, "user": "내가 연애하면 너는 없었어", "assistant": "아하!", "userTime": "2026-09-11 10:01:00",
              "lead_in": "카톡 보시네요? 연애중이세요?"}]
    body = memory.build_extract_messages([], pairs)[1]["content"]
    lines = body.splitlines()
    i = lines.index("assistant(먼저 건넨 말): 카톡 보시네요? 연애중이세요?")
    assert lines[i - 1].startswith("--- 2026-09-11")
    assert lines[i + 1] == "user: 내가 연애하면 너는 없었어"


def _lead_in_body(extract_env, bg_time, user_time, bg_text="카톡 보시네요? 연애중이세요?"):
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, bg_text, "neutral", bg_time, bg_time)
    extract_env.insert_log("내가 연애하면 너는 없었어", "아하!", "neutral", user_time, user_time)
    called = []
    memory.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json(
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
    memory.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    assert "assistant(먼저 건넨 말): 카톡 보시네요?\nuser: 응 여친이랑" in called[0][1]["content"]


def test_lead_in_only_from_background_row_and_strips_cancel_marker(extract_env):
    extract_env.insert_log("평범한 질문", "평범한 답", "neutral", "2026-09-11 10:00:00", "2026-09-11 10:00:00")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, f"잘린 발화\n{memory.CANCELLED_MARKER_PREFIX} 중단", "neutral",
                           "2026-09-11 10:01:00", "2026-09-11 10:01:00")
    extract_env.insert_log("대답", "응", "neutral", "2026-09-11 10:02:00", "2026-09-11 10:02:00")
    called = []
    memory.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    body = called[0][1]["content"]
    assert body.count("먼저 건넨 말") == 1                    # 첫 쌍 앞(없음)·셋째 쌍 앞(배경)만
    assert "assistant(먼저 건넨 말): 잘린 발화\nuser: 대답" in body
    assert memory.CANCELLED_MARKER_PREFIX not in body
```

- [ ] **Step 2: 실패 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/db/test_memory.py -q -k "lead_in or skips_background_rows"`
Expected: FAIL (lead-in 미구현)

- [ ] **Step 3: 구현** — `Core/ai/memory.py`

상수(`MEMORY_SKIP_BATCH_LIMIT` 근처):
```python
# 추출기 lead-in(스펙 2026-09-11 observe-memory §3-4): 사용자 대답 바로 앞의 관찰·알림 발화를 맥락으로 붙이는
# 최대 간격. 그보다 오래된 발화는 그 대답과 무관하다고 본다.
LEAD_IN_MAX_GAP_SEC = 1800
LEAD_IN_LABEL = "assistant(먼저 건넨 말):"
```

EXTRACT_SYSTEM_PROMPT 규칙 1 문자열 끝(`"\"assistant:\" 줄은 캐릭터의 말입니다.\n"`)을 다음으로 교체:
```python
    "\"assistant:\" 줄은 캐릭터의 말입니다. \"assistant(먼저 건넨 말):\" 줄은 캐릭터가 화면이나 알림을 보고 먼저 건넨 "
    "말입니다. 바로 다음 user 대답의 뜻을 이해하는 데만 쓰고, 그 줄에서 사실을 뽑지 않습니다. 사용자가 "
    "무엇을 보고 있었는지는 기억하지 않습니다.\n"
```

build_extract_messages의 대화 루프:
```python
        lead_in = p.get("lead_in")
        if lead_in:
            dialog.append(f"{LEAD_IN_LABEL} {lead_in}")
        dialog.append(f"user: {p['user']}")
```
docstring의 "관찰·알림 행은 … 여기까지 오지 않는다" 문장 뒤에 "다만 쌍에 lead_in이 있으면 user 줄 앞에 LEAD_IN_LABEL 줄로 싣는다(observe-memory §3-4)."를 덧붙인다.

새 헬퍼(run_pending_extraction 앞):
```python
def _parse_log_time(value):
    try:
        return datetime.strptime((value or "")[:19], "%Y-%m-%d %H:%M:%S")
    except (TypeError, ValueError):
        return None


def _attach_lead_ins(db, rows) -> None:
    """사용자 쌍 바로 앞 행이 관찰·알림 발화이고 LEAD_IN_MAX_GAP_SEC 이내면 그 발화를 쌍의 lead_in으로 붙인다.

    배치 첫 행이 사용자 쌍이면 직전 행을 DB에서 따로 찾는다(워터마크 이전이어도 된다). lead_in 행은 사실의
    출처가 아니다 — 호출자는 여전히 사용자 쌍 id만 출처로 넘긴다(스펙 2026-09-11 observe-memory §3-4).
    """
    prev = None
    for i, row in enumerate(rows):
        if row["user"] == BACKGROUND_EVENT_USER:
            prev = row
            continue
        if i == 0:
            prev = db.fetch_log_before(row["id"])
        if prev is not None and prev.get("user") == BACKGROUND_EVENT_USER:
            text = strip_tool_summary(prev.get("assistant") or "").strip()
            t_bg, t_user = _parse_log_time(prev.get("userTime")), _parse_log_time(row.get("userTime"))
            if text and t_bg and t_user and 0 <= (t_user - t_bg).total_seconds() <= LEAD_IN_MAX_GAP_SEC:
                row["lead_in"] = text
        prev = row
```

run_pending_extraction: `facts = db.fetch_facts()` 바로 앞에 `_attach_lead_ins(db, rows)` 한 줄(rows는 dict라 pairs 원소에 반영된다).

- [ ] **Step 4: 통과 확인**

Run: `conda run -n ProjectLucia python -m pytest tests/db/test_memory.py tests/server/test_memory_worker.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/memory.py tests/db/test_memory.py
git commit -m "feat(memory): 추출기가 사용자 대답 앞 리얼톡·알림 발화를 lead-in 맥락으로"
```

---

### Task 6: 전체 회귀·문서

- [ ] **Step 1:** `conda run -n ProjectLucia python -m pytest -q -p no:cacheprovider` — 알려진 기존 실패(test_supervisor 2건) 외 전부 PASS인지 확인.
- [ ] **Step 2:** 스펙 §6 실측 체크리스트는 사용자 몫으로 남긴다. 메모리 파일에 결과 기록.
