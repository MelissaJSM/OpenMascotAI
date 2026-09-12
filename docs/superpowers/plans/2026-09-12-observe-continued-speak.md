# 리얼톡 이어지는 구간 발화 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 적극적 단계에 한해, 같은 활동이 이어져도 화면이 크게 달라졌으면 캐릭터에게 발화를 물어본다.

**Architecture:** `handlers/observe.py`의 `if not is_new: → continued; return` 한 지점에 예외를 둔다. 예외 조건(단계·판독 품질·dHash 거리·마지막으로 물어본 뒤 경과·화면 근거 유무)은 순수 함수 `_continued_block_reason`으로 뽑아 단위 테스트한다. 통과하면 발화 호출에 `[지금 화면]`(= `Segment.evidence`) 블록과 `continued=True` 전용 system 블록을 붙여, 구간 요약이 동일해도 캐릭터가 달라진 것을 짚을 수 있게 한다. 새 구간 발화 경로는 프롬프트 바이트 단위로 불변이다.

**Tech Stack:** Python 3 / FastAPI WebSocket / pytest. 서버만 수정하며 Unity 클라이언트는 변경 없음.

**Spec:** `docs/superpowers/specs/2026-09-12-observe-continued-speak-design.md`

---

## 사전 확인

- [x] **작업 브랜치를 만든다**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git checkout -b feature/observe-continued-speak
```

- [x] **기준선 테스트를 돌려 현재 통과 수를 적어둔다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest -q
```

기대: `2408 passed, 2 skipped` (2026-09-12 실측 기준선). 서버 파이썬 환경은 conda `ProjectLucia` 하나다 — venv를 만들지 않는다.

---

## 파일 구조

| 파일 | 책임 | 변경 |
|---|---|---|
| `OpenMascotAI_Server/Core/runtime/server_config.py` | 상수 두 개(코드 상수, UI·DB 미노출) | 수정 |
| `OpenMascotAI_Server/Core/ai/llm_prompts.py` | 이어지는 구간 전용 system 블록·빌더 인자 | 수정 |
| `OpenMascotAI_Server/Core/ai/llm_handler.py` | `continued` 인자를 `OBSERVE_SPEAK` 분기로 전달 | 수정 |
| `OpenMascotAI_Server/Core/server/handlers/observe.py` | 상태(`last_ask`)·게이트 예외·`[지금 화면]` 블록·양 경로 배선 | 수정 |
| `OpenMascotAI_Server/tests/ai/test_llm_prompts_observe.py` | 프롬프트 조립 테스트 | 수정 |
| `OpenMascotAI_Server/tests/server/test_ws_observe.py` | 게이트 예외·상태·단발 경로 테스트 | 수정 |
| `OpenMascotAI_Server/tests/server/test_ws_observe_stream.py` | 스트리밍 경로 배선 테스트 | 수정 |

---

## Task 1: 이어지는 구간 전용 system 블록

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_prompts.py:205-250` (`_SPEAK_MEMORY_RULE` 아래, `_build_observe_speak_messages`)
- Modify: `OpenMascotAI_Server/Core/ai/llm_handler.py:910`, `:925-927`
- Test: `OpenMascotAI_Server/tests/ai/test_llm_prompts_observe.py`

- [x] **Step 1: 실패하는 테스트를 쓴다**

`tests/ai/test_llm_prompts_observe.py` 파일 끝에 추가:

```python
# ── 이어지는 구간 발화 (스펙 2026-09-12 §3-3) ────────────────────────────────

def test_speak_system_has_no_continued_block_by_default(monkeypatch):
    """새 구간 경로의 system은 종전과 같아야 한다 — 회귀 가드."""
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages("x")[0]["content"]
    assert "[이어지는 활동]" not in system
    assert system == llm_prompts._build_observe_speak_messages("x", continued=False)[0]["content"]


def test_speak_system_appends_continued_block(monkeypatch):
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages("x", continued=True)[0]["content"]
    assert system.endswith(llm_prompts._SPEAK_CONTINUED_RULE)
    assert "[이어지는 활동]" in system and "[지금 화면]" in system and "<pass>" in system


def test_speak_continued_block_comes_after_memory_rule(monkeypatch):
    """조립 순서: 페르소나 → 기억 블록 → 지침 → 기억 규칙 → 이어지는 활동."""
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages(
        "x", memory_block="[기억하고 있는 사실]\n- 고양이를 키운다\n\n", continued=True)[0]["content"]
    assert system.index(llm_prompts._SPEAK_MEMORY_RULE) < system.index(llm_prompts._SPEAK_CONTINUED_RULE)


def test_speak_continued_keeps_level_line(monkeypatch):
    """단계 문장은 이어지는 구간에서도 그대로 들어간다."""
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages("x", level="active", continued=True)[0]["content"]
    assert llm_prompts._SPEAK_LEVEL_LINES["active"] in system
```

- [x] **Step 2: 실패를 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/ai/test_llm_prompts_observe.py -q -k continued
```

기대: FAIL — `TypeError: _build_observe_speak_messages() got an unexpected keyword argument 'continued'`

- [x] **Step 3: 상수를 추가한다**

`Core/ai/llm_prompts.py`, `_SPEAK_MEMORY_RULE` 정의 바로 아래에 추가:

```python
# 이어지는 구간 발화에만 붙는 블록(스펙 2026-09-12 §3-3). 규칙 4의 (나)("지금 활동에 대해 이미 말했다")를
# 좁히지 않으면 같은 구간이 이어질 때 캐릭터가 100% <pass>를 낸다 — 이 블록이 없으면 기능이 동작하지 않는다.
# 번호를 붙이지 않는다: _SPEAK_MEMORY_RULE이 이미 "5."를 쓰고 있어 조건부 조합마다 번호가 어긋난다.
_SPEAK_CONTINUED_RULE = (
    "\n[이어지는 활동]\n"
    "지금은 같은 활동이 계속 이어지는 중이고 화면만 달라졌습니다. 위 지침의 \"방금 새로운 활동이 "
    "시작됐습니다\"는 이 경우 해당하지 않습니다. [지금 활동]은 새로 시작된 활동이 아니므로 활동 "
    "자체를 다시 소개하지 않습니다(예: \"게임 하고 있네\"). 규칙 4의 (나)도 활동을 소개하는 말에만 "
    "해당합니다.\n"
    "[지금 화면]은 방금 화면에서 읽힌 글자 조각입니다. 조각을 그대로 읽지 말고, 그중 이전에 말하지 "
    "않은 새로운 것 하나를 골라 짧게 한마디 합니다. 새로운 것이 없거나 대화 기록의 최근 발언과 "
    "겹치면 <pass>를 냅니다.\n"
)
```

- [x] **Step 4: 빌더에 인자를 더한다**

`Core/ai/llm_prompts.py`의 `_build_observe_speak_messages` 시그니처를 바꾼다:

```python
def _build_observe_speak_messages(user_input, history_log=None, level="normal", memory_block="",
                                  continued=False):
```

docstring 끝에 한 문장을 더한다:

```python
    continued=True(스펙 2026-09-12 §3-3)면 지침 맨 끝에 _SPEAK_CONTINUED_RULE을 붙인다 — 같은 구간이
    이어지는 중이라는 사실과 [지금 화면]을 읽는 법을 알린다. False면 system은 종전과 바이트 단위로 같다.
```

system 조립부(현재 `if memory_block: ... else: ...`) 바로 아래에 두 줄을 더한다:

```python
    if memory_block:
        system = f"{persona}\n\n{memory_block}{instruction}{_SPEAK_MEMORY_RULE}"
    else:
        system = persona + instruction
    if continued:
        system += _SPEAK_CONTINUED_RULE
```

- [x] **Step 5: 테스트가 통과하는지 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/ai/test_llm_prompts_observe.py -q
```

기대: PASS (기존 테스트 포함 전부)

- [x] **Step 6: `generate_llm_response`에 인자를 흘려보낸다**

`Core/ai/llm_handler.py:910` 시그니처 끝에 인자를 더한다(마지막 인자 `lookup_context: str = ""` 뒤):

```python
def generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths: Optional[List[str]] = None, use_think: bool = False, memory_block: str = "", cancel=None, speak_level: str = "normal", activity_block: str = "", lookup_query: str = "", lookup_context: str = "", continued: bool = False):
```

바로 아래 주석(현재 `# speak_level(quiet|normal|active|silent)은 OBSERVE_SPEAK 전용이다 …`) 다음 줄에 추가:

```python
    # continued(이어지는 구간 발화, 스펙 2026-09-12)도 OBSERVE_SPEAK 전용이다.
```

`OBSERVE_SPEAK` 분기(`:925-927`)를 고친다:

```python
    elif inputType == InputTypeValue.OBSERVE_SPEAK:
        messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level,
                                                 memory_block=memory_block, continued=continued)
```

- [x] **Step 7: 배선 테스트를 쓰고 돌린다**

`tests/ai/test_llm_prompts_observe.py` 끝에 추가:

```python
def test_generate_llm_response_forwards_continued(monkeypatch):
    """OBSERVE_SPEAK 분기가 continued를 빌더로 넘긴다 — 단발 경로 배선 가드."""
    from Core.ai import llm_handler
    _set_persona(monkeypatch)
    seen = {}

    def fake_execute(messages, **kw):
        seen["system"] = messages[0]["content"]
        return "한마디"

    monkeypatch.setattr(llm_handler, "_execute_llm_request", fake_execute)
    llm_handler.generate_llm_response(
        user_input="x", recent_conversation=[], inputType=llm_handler.InputTypeValue.OBSERVE_SPEAK,
        emotion="", continued=True)
    assert "[이어지는 활동]" in seen["system"]
    llm_handler.generate_llm_response(
        user_input="x", recent_conversation=[], inputType=llm_handler.InputTypeValue.OBSERVE_SPEAK,
        emotion="")
    assert "[이어지는 활동]" not in seen["system"]
```

`_execute_llm_request`는 `OBSERVE_SPEAK` 분기가 실제로 부르는 함수다(`Core/ai/llm_handler.py:928`).

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/ai/test_llm_prompts_observe.py -q
```

기대: PASS

- [x] **Step 8: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Server/Core/ai/llm_prompts.py OpenMascotAI_Server/Core/ai/llm_handler.py OpenMascotAI_Server/tests/ai/test_llm_prompts_observe.py
git commit -m "feat(observe): 이어지는 구간 발화용 system 블록·continued 인자"
```

---

## Task 2: `last_ask` 상태 — 마지막으로 '물어본' 시각

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/observe.py:111-140` (`_new_last_spoken` 아래, `_get_state`), `:395-420` (`stats["asked"] += 1` 부근)
- Test: `OpenMascotAI_Server/tests/server/test_ws_observe.py`

- [x] **Step 1: 실패하는 테스트를 쓴다**

먼저 `tests/server/test_ws_observe.py`의 `_fresh_state` 헬퍼에 키를 더한다(`"speak_stats"` 줄 아래):

```python
        "last_ask": {"at": None},
```

그리고 파일 끝에 테스트를 추가:

```python
# ── last_ask (스펙 2026-09-12 §3-2) ──────────────────────────────────────────

def test_new_segment_stamps_last_ask(observe_env, monkeypatch):
    """새 구간 발화도 '물어본 시각'을 남긴다 — 직후의 이어지는 구간이 바로 묻지 않게."""
    _two_stage_llm(monkeypatch)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert state["last_ask"]["at"] is not None


def test_declined_speak_still_stamps_last_ask(observe_env, monkeypatch):
    """캐릭터가 참아도(<pass>) 갱신된다 — 참기 연타가 매 틱 LLM을 부르지 않게."""
    _two_stage_llm(monkeypatch, speak="<pass>")
    state = _fresh_state()
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert state["last_ask"]["at"] is not None
    assert state["last_spoken"]["at"] is None


def test_get_state_backfills_last_ask(observe_env, monkeypatch):
    """last_ask 키가 없는 옛 dict(재접속 전 잔존)에도 붙는다."""
    _two_stage_llm(monkeypatch)
    state = _fresh_state()
    del state["last_ask"]
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert state["last_ask"]["at"] is not None
```

- [x] **Step 2: 실패를 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/server/test_ws_observe.py -q -k last_ask
```

기대: FAIL — `KeyError: 'last_ask'` 또는 `assert None is not None`

- [x] **Step 3: 상태 생성자를 추가한다**

`Core/server/handlers/observe.py`의 `_new_last_spoken` 정의 바로 아래에 추가:

```python
def _new_last_ask() -> dict:
    """마지막으로 캐릭터에게 발화를 물어본 시각(monotonic). 캐릭터가 참아도(<pass>) 갱신된다 —
    이어지는 구간 경로의 바닥 간격이 '물어본' 기준이라야 참기 연타가 매 틱 발화 LLM을 부르지 않는다
    (스펙 2026-09-12 §3-2). 발화가 나갔을 때만 갱신하는 last_spoken과 구분한다."""
    return {"at": None}
```

- [x] **Step 4: `_get_state`에 초기화를 더한다**

`if "last_spoken" not in state:` 블록 바로 아래에 추가:

```python
    if "last_ask" not in state:
        state["last_ask"] = _new_last_ask()          # 마지막으로 물어본 시각(이어지는 구간 바닥 간격)
```

- [x] **Step 5: 핸들러에서 읽고 갱신한다**

`handle_observe` 안, `last_spoken: dict = state["last_spoken"]` 줄 바로 아래에 추가:

```python
    last_ask: dict = state["last_ask"]
```

발화 호출 직전 `stats["asked"] += 1` 줄 바로 아래에 추가:

```python
        last_ask["at"] = time.monotonic()   # 참아도·실패해도 갱신 — 즉시 재시도를 막는다(스펙 2026-09-12 §5)
```

- [x] **Step 6: 테스트가 통과하는지 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/server/test_ws_observe.py -q
```

기대: PASS (기존 테스트 포함 전부)

- [x] **Step 7: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Server/Core/server/handlers/observe.py OpenMascotAI_Server/tests/server/test_ws_observe.py
git commit -m "feat(observe): 마지막으로 물어본 시각(last_ask) 상태 추가"
```

---

## Task 3: 게이트 예외 — 이어지는 구간에서 발화를 물을 조건

**Files:**
- Modify: `OpenMascotAI_Server/Core/runtime/server_config.py:131-132` (`OBSERVE_DYNAMIC_COOLDOWN_SEC` 아래)
- Modify: `OpenMascotAI_Server/Core/server/handlers/observe.py:385-388` (`if not is_new:` 블록)
- Test: `OpenMascotAI_Server/tests/server/test_ws_observe.py`

- [x] **Step 1: 테스트 헬퍼를 준비한다**

`tests/server/test_ws_observe.py`의 `_obs_json` 헬퍼에 `evidence` 인자를 더한다(기존 호출부는 기본값을 쓰므로 영향 없음):

```python
def _obs_json(activity="coding", subject="observe.py", same=False, confidence="high", app="Code",
              lookup="", evidence="observe.py 탭"):
    return json.dumps({"evidence": evidence, "app": app, "activity": activity, "subject": subject,
                       "confidence": confidence, "same_as_previous": same, "lookup": lookup})
```

`_write_changed_frame` 정의 아래에 헬퍼를 추가:

```python
def _seed_continued(state, image_path, distance=None):
    """구간 하나를 심어 다음 틱이 '이어지는 구간'이 되게 하고, 게이트가 이번 프레임에서 정확히
    distance만큼 벌어졌다고 보게 last_hash를 맞춘다. distance=None이면 last_hash를 비워 둔다
    (Decision.distance가 None인 경우 — 첫 프레임·process_change)."""
    meta = FrameMeta("Code", "a")
    obs = handlers.observe.verify_observation(
        handlers.observe.normalize_observation(json.loads(_obs_json())), meta)
    state["timeline"].apply(obs, meta)
    # 낮은 distance 비트만 뒤집으면 해밍 거리가 정확히 distance가 된다.
    state["gate"].last_hash = None if distance is None else compute_dhash(image_path) ^ ((1 << distance) - 1)


def _tick(level="active", **data):
    """이어지는 구간 틱 한 번. 프로세스·제목은 _seed_continued가 심은 구간과 같게 둔다."""
    ws = FakeWebSocket()
    _run(ws, {"image_id": OBS_IMAGE_ID, "process": "Code", "title": "a", "speak_level": level, **data})
    return ws
```

`_tick`이 쓰는 이미지 id는 픽스처 값과 같다. 파일 상단 `SPEAK = ...` 줄 아래에 상수를 둔다:

```python
OBS_IMAGE_ID = "frame.jpg"      # observe_env 픽스처가 만드는 프레임 파일명
```

- [x] **Step 2: 실패하는 테스트를 쓴다**

`tests/server/test_ws_observe.py` 끝에 추가:

```python
# ── 이어지는 구간 발화 게이트 (스펙 2026-09-12 §3-1) ─────────────────────────

def test_continued_active_big_change_asks_character(observe_env, monkeypatch, caplog):
    """적극적 + 화면이 크게 달라짐 + 물어본 적 없음 → 캐릭터에게 묻는다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE, SPEAK]
    assert "reason=spoken" in caplog.text
    assert state["timeline"].current().passes == 2 and len(state["timeline"].segments) == 1


@pytest.mark.parametrize("level", ["normal", "quiet", "silent"])
def test_continued_other_levels_stay_silent(observe_env, monkeypatch, caplog, level):
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = _tick(level=level)
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "continued"
    assert "reason=continued:level" in caplog.text


def test_continued_small_change_blocked(observe_env, monkeypatch, caplog):
    """프레임 게이트(10)는 넘었지만 '크게 달라짐'(20)에는 못 미친다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=12)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert "reason=continued:hash" in caplog.text


def test_continued_without_distance_blocked(observe_env, monkeypatch, caplog):
    """변화량을 모르는 틱(last_hash 없음)은 말하지 않는다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=None)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert "reason=continued:hash" in caplog.text


def test_continued_lowconf_blocked(observe_env, monkeypatch, caplog):
    """화면을 못 읽은 틱은 '새로운 것'을 말할 근거가 없다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True, confidence="low"), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert "reason=continued:lowconf" in caplog.text


def test_continued_recent_ask_blocked(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state(last_ask={"at": time.monotonic()})
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert "reason=continued:interval" in caplog.text


def test_continued_old_ask_allowed(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state(last_ask={"at": time.monotonic() - 130})
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE, SPEAK]


def test_continued_without_evidence_blocked(observe_env, monkeypatch, caplog):
    """evidence가 판독 불가(unknown)면 [지금 화면]에 쓸 것이 없다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True, evidence=""), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert "reason=continued:noevidence" in caplog.text


def test_continued_unknown_activity_uses_existing_path(observe_env, monkeypatch, caplog):
    """판독 불가 활동은 기존 unknown 경로로 끊긴다 — 새 조건이 그 앞을 가로채지 않는다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True, activity="unknown"), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = _tick()
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["reason"] == "unknown" and "reason=unknown" in caplog.text
```

파일 상단 import에 `time`을 더한다(`import sys` 아래):

```python
import time
```

- [x] **Step 3: 실패를 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/server/test_ws_observe.py -q -k continued
```

기대: FAIL — `test_continued_active_big_change_asks_character`가 `[OBSERVE] != [OBSERVE, SPEAK]`로 떨어지고, 사유 로그 단언들이 `reason=continued`(접미사 없음)를 만나 실패한다.

- [x] **Step 4: 상수를 추가한다**

`Core/runtime/server_config.py`의 `OBSERVE_DYNAMIC_COOLDOWN_SEC = 120` 줄 바로 아래에 추가:

```python
    # 이어지는 구간 발화(스펙 2026-09-12 §3-5) — 코드 상수(UI·DB 미노출). 적극적 단계에서만 쓰인다.
    # 실측으로 보정한 뒤 필요하면 DB·웹 UI로 승격한다(스펙 §8).
    OBSERVE_CONTINUED_HASH_MIN = 20            # 이 이상 벌어진 프레임만 "화면이 크게 달라졌다"로 본다
    OBSERVE_CONTINUED_ASK_INTERVAL_SEC = 120   # 마지막으로 '물어본' 뒤 이만큼은 다시 묻지 않는다
```

- [x] **Step 5: 판정 함수를 추가한다**

`Core/server/handlers/observe.py`의 `_log_segment` 정의 바로 위에 추가:

```python
def _continued_block_reason(level, verified, distance, last_ask, current_seg) -> str:
    """이어지는 구간에서 발화를 묻지 못하는 첫 사유(스펙 2026-09-12 §3-1). 빈 문자열이면 물어도 된다.

    싼 조건부터 순서대로 본다. distance가 None이면(첫 프레임·process_change 통과) 변화량을 모르므로
    막는다 — "모르면 말하지 않는다". 설정값은 틱마다 읽어 핫 리로드가 다음 틱부터 반영되게 한다."""
    if level != "active":
        return "level"
    if verified.confidence == LOW:
        return "lowconf"
    if distance is None or distance < server_config.LLM.OBSERVE_CONTINUED_HASH_MIN:
        return "hash"
    at = last_ask.get("at")
    if at is not None and (time.monotonic() - at) < server_config.LLM.OBSERVE_CONTINUED_ASK_INTERVAL_SEC:
        return "interval"
    if current_seg is None or current_seg.evidence == UNKNOWN:
        return "noevidence"
    return ""
```

- [x] **Step 6: 게이트 예외를 배선한다**

`Core/server/handlers/observe.py:385`의 블록을 바꾼다.

바꾸기 전:

```python
        if not is_new:
            log("continued", llm_ms=llm_ms)
            await reply_noop("continued")
            return
```

바꾼 뒤:

```python
        # 이어지는 구간도 적극적 단계에서는 화면이 크게 달라졌으면 발화 후보다(스펙 2026-09-12 §3-1).
        # 클라에 보내는 reason은 종전대로 "continued" — 사유는 서버 로그에만 남긴다.
        continued_speak = False
        if not is_new:
            why = _continued_block_reason(level, verified, decision.distance, last_ask, timeline.current())
            if why:
                log(f"continued:{why}", llm_ms=llm_ms)
                await reply_noop("continued")
                return
            continued_speak = True
```

- [x] **Step 7: 테스트가 통과하는지 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/server/test_ws_observe.py -q
```

기대: PASS. 기존 `test_continued_segment_skips_speak`도 통과해야 한다 — 그 테스트는 `speak_level`을 보내지 않아 `normal`이므로 `continued:level`로 막히고, 클라가 받는 `reason`은 `"continued"` 그대로다.

- [x] **Step 8: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Server/Core/runtime/server_config.py OpenMascotAI_Server/Core/server/handlers/observe.py OpenMascotAI_Server/tests/server/test_ws_observe.py
git commit -m "feat(observe): 적극적 단계에서 이어지는 구간도 화면이 크게 바뀌면 발화 후보로"
```

---

## Task 4: `[지금 화면]` 블록과 양 경로 배선

> Task 3까지만 반영된 상태에서는 캐릭터가 규칙 4(나) 때문에 거의 항상 `<pass>`를 낸다. 이 태스크가 기능을 완성한다.

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/observe.py:400-415` (`speak_input` 조립), `:418-421` (`run_speak`), `:440-445` (스트리밍 `stream_plain_response` 호출)
- Test: `OpenMascotAI_Server/tests/server/test_ws_observe.py`, `OpenMascotAI_Server/tests/server/test_ws_observe_stream.py`

- [x] **Step 1: 실패하는 테스트를 쓴다**

`tests/server/test_ws_observe.py` 끝에 추가:

```python
def test_continued_speak_input_has_screen_block(observe_env, monkeypatch):
    """이어지는 구간 발화에는 [지금 화면]이 [지금 활동]과 [마지막 발화] 사이에 들어간다."""
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True, evidence="사격 훈련장, 스파이더"), seen=seen)
    state = _fresh_state()
    _seed_continued(state, observe_env.image_path, distance=32)
    handlers.client_states["c1"] = state
    _tick()
    speak = seen[1]
    assert speak["continued"] is True
    text = speak["user_input"]
    assert "[지금 화면]\n사격 훈련장, 스파이더" in text
    assert text.index("[지금 활동]") < text.index("[지금 화면]") < text.index("[마지막 발화]")


def test_new_segment_speak_input_has_no_screen_block(observe_env, monkeypatch):
    """새 구간 발화의 입력은 종전과 같다 — 회귀 가드."""
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a",
                           "speak_level": "active"})
    speak = seen[1]
    assert speak["continued"] is False
    assert "[지금 화면]" not in speak["user_input"]
```

`tests/server/test_ws_observe_stream.py`도 고친다. 세 군데다.

(a) `_fresh_state`의 dict에 키를 더한다(`"speak_stats"` 항목과 같은 dict 안):

```python
        "last_ask": {"at": None},
```

(b) `_obs_json`에 인자를 더한다(기존 호출부는 기본값을 쓰므로 영향 없음):

```python
def _obs_json(same=False, evidence="observe.py 탭"):
    return json.dumps({"evidence": evidence, "app": "Code", "activity": "coding",
                       "subject": "observe.py", "confidence": "high",
                       "same_as_previous": same, "lookup": ""})
```

(c) `env` 픽스처의 `yield SimpleNamespace(...)`(현재 `:100`)에 프레임 경로를 노출한다 — 이어지는 구간 테스트가 `last_hash`를 그 프레임 기준으로 심어야 한다:

```python
    yield SimpleNamespace(image_id="frame.jpg", image_path=str(img_path), pieces=pieces,
                          logged=logged, logged_ws=logged_ws, state=state, speak=speak_kwargs)
```

그리고 파일 끝에 테스트를 추가한다. 픽스처가 이미 `client_states["c1"] = state`까지 해 두므로 `env.state`를 그대로 쓴다:

```python
def test_continued_stream_speak_gets_continued_block(env, monkeypatch):
    """스트리밍 경로도 이어지는 구간 전용 system 블록과 [지금 화면]을 받는다(스펙 2026-09-12 §3-4)."""
    from Core.server.frame_gate import compute_dhash
    from Core.server.observe_gate import FrameMeta

    monkeypatch.setattr(handlers.observe, "generate_llm_response", lambda **kw: _obs_json(same=True))
    meta = FrameMeta("Code", "a")
    obs = handlers.observe.verify_observation(
        handlers.observe.normalize_observation(json.loads(_obs_json())), meta)
    env.state["timeline"].apply(obs, meta)
    # 낮은 32비트를 뒤집어 이번 프레임과의 해밍 거리를 정확히 32로 만든다.
    env.state["gate"].last_hash = compute_dhash(env.image_path) ^ ((1 << 32) - 1)

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {
        "image_id": env.image_id, "process": "Code", "title": "a", "speak_level": "active"}, conn_key=CONN))

    messages = env.speak["messages"]
    assert "[이어지는 활동]" in messages[0]["content"]
    assert "[지금 화면]\nobserve.py 탭" in messages[-1]["content"]
```

- [x] **Step 2: 실패를 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/server/test_ws_observe.py::test_continued_speak_input_has_screen_block tests/server/test_ws_observe_stream.py::test_continued_stream_speak_gets_continued_block -q
```

기대: FAIL — `KeyError: 'continued'` / `[지금 화면]`이 입력에 없음

- [x] **Step 3: `speak_input`에 블록을 끼운다**

`Core/server/handlers/observe.py`의 `speak_input` 조립부를 바꾼다.

바꾸기 전:

```python
        speak_input = (
            f"[직전 활동]\n{prev_line}\n\n"
            f"[지금 활동]\n{cur_line}\n\n"
            f"[마지막 발화]\n{last_line}\n\n"
            f"[현재 시간]\n{now_str}"
        )
```

바꾼 뒤:

```python
        # 이어지는 구간은 [직전 활동]·[지금 활동] 두 줄이 같아 줄 정보가 없다 — 방금 화면에서 읽힌
        # evidence를 근거로 준다(스펙 2026-09-12 §3-3). 공백 접기·길이 제한은 normalize_observation이 이미 했다.
        screen_block = ""
        if continued_speak:
            speak_seg = timeline.current()
            screen_block = f"[지금 화면]\n{speak_seg.evidence}\n\n"
        speak_input = (
            f"[직전 활동]\n{prev_line}\n\n"
            f"[지금 활동]\n{cur_line}\n\n"
            f"{screen_block}"
            f"[마지막 발화]\n{last_line}\n\n"
            f"[현재 시간]\n{now_str}"
        )
```

- [x] **Step 4: 단발 경로에 `continued`를 넘긴다**

`run_speak` 안의 `generate_llm_response(...)` 호출에 인자를 더한다:

```python
        def run_speak():
            return generate_llm_response(
                user_input=speak_input, recent_conversation=history,
                inputType=InputTypeValue.OBSERVE_SPEAK, emotion="", image_paths=None, cancel=cancel_ev,
                speak_level=level, memory_block=memory_block, continued=continued_speak)
```

- [x] **Step 5: 스트리밍 경로에 `continued`를 넘긴다**

`stream_plain_response(...)` 호출의 첫 인자를 고친다:

```python
            gen = stream_plain_response(
                _build_observe_speak_messages(speak_input, history, level=level,
                                              memory_block=memory_block, continued=continued_speak),
                id_slot=SLOT_OBSERVE, max_response_tokens=server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS,
                cancel=cancel_ev, grammar=SPEAK_GRAMMAR)
```

- [x] **Step 6: 테스트가 통과하는지 확인한다**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest tests/server/test_ws_observe.py tests/server/test_ws_observe_stream.py -q
```

기대: PASS

- [x] **Step 7: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Server/Core/server/handlers/observe.py OpenMascotAI_Server/tests/server/test_ws_observe.py OpenMascotAI_Server/tests/server/test_ws_observe_stream.py
git commit -m "feat(observe): 이어지는 구간 발화에 [지금 화면] 블록·continued 배선(단발·스트리밍)"
```

---

## Task 5: 문서·회귀

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/observe.py:1-10` (파일 머리 주석)
- Modify: `docs/superpowers/specs/2026-09-12-observe-continued-speak-design.md` (머리말)

- [x] **Step 1: 핸들러 머리 주석에 스펙을 추가한다**

`Core/server/handlers/observe.py` 파일 머리 주석의 스펙 목록 마지막 줄 뒤에 추가:

```python
# 2026-09-12(observe-continued-speak) §3-1 — 적극적 단계는 이어지는 구간도 화면이 크게 바뀌면 발화 후보.
```

- [x] **Step 2: 전체 회귀 테스트**

```bash
cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/ProjectLucia/python.exe -m pytest -q
```

기대: 사전 확인에서 적어둔 기준선 + 새 테스트 수만큼 통과, 실패 0. 실패가 있으면 **여기서 멈추고** 원인을 찾는다 — 새 조건이 기존 경로를 가로챈 것인지부터 본다.

- [x] **Step 3: 스펙 문서에 구현 상태를 적는다**

`docs/superpowers/specs/2026-09-12-observe-continued-speak-design.md`의 제목 줄 바로 아래에 인용 블록을 삽입한다(기존 스펙들의 관례). `<N>`은 Step 2에서 실제로 나온 숫자로 바꾼다:

```markdown
> **구현 완료 2026-09-12** (브랜치 `feature/observe-continued-speak`, 서버 <N> tests). 남은 것 = §7 수동 실측 7항목.
```

- [x] **Step 4: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add OpenMascotAI_Server/Core/server/handlers/observe.py docs/superpowers/specs/2026-09-12-observe-continued-speak-design.md
git commit -m "docs(observe): 이어지는 구간 발화 구현 상태·핸들러 머리 주석 갱신"
```

---

## 완료 기준

- [x] 서버 `pytest` 전체 통과, 실패 0
- [x] 새 테스트 20건 안팎이 모두 통과(게이트 예외 11 + 상태 3 + 프롬프트 5 + 배선 3)
- [x] `git diff main --stat`에 `OpenMascotAI_Client/`가 **없다**(클라이언트 무변경)
- [x] `grep -rn "OBSERVE_CONTINUED" OpenMascotAI_Server/Core/db/ OpenMascotAI_Server/Ui/`가 비어 있다(DB 마이그레이션·웹 UI 노출 없음 — 코드 상수로만 둔다)
- [x] 새 코드는 전부 기존 패키지 안에 머문다 — 새 모듈 파일을 만들지 않았다(`Core/` 역할별 패키지 규칙, `OpenMascotAI_Server/CLAUDE.md` 3항)
- [x] 스펙 §7 수동 실측 7항목은 **사용자 몫**으로 남긴다 — 실빌드 게임 플레이가 필요하다
