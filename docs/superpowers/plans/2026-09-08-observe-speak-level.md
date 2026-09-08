# 리얼톡 발화 판단 — 캐릭터 판단 전환·발화 적극성 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 리얼톡의 고정 발화 예산(쿨다운 180초·시간당 8회)을 없애고, 새 구간마다 캐릭터가 마지막 발화 경과 시간과 발화 적극성(조용히/보통/적극적)을 근거로 말할지 스스로 정하게 한다. 적극성은 클라 기타 탭 드롭다운으로 고르고 관찰 패킷에 실려 간다.

**Architecture:** 서버는 `SpeakGate`를 지우고 클라별 `last_spoken`(시각·문장)과 `speak_stats` 카운터를 둔다. 관찰 패킷의 `speak_level`(`quiet|normal|active`, 없으면 normal)이 발화 프롬프트의 단계 문장을 고르고, user 턴에 `[마지막 발화]` 블록이 들어간다. 클라는 `DesktopSettings.speakLevel`(int 0/1/2)을 인덱스 드롭다운으로 편집하고 `SpeakLevelModel.ToWire`로 문자열로 바꿔 보낸다. 씬 카드는 기존 `TargetMonitorRowBaker`의 복제 방식을 재사용한 `SpeakLevelRowBaker`가 1회 굽는다.

**Tech Stack:** Python 3 (FastAPI WebSocket, llama-server OpenAI 호환 API), pytest; Unity 6 C# (EditMode NUnit, Editor 베이커).

**스펙:** `docs/superpowers/specs/2026-09-08-observe-speak-level-design.md`

**작업 규칙**
- 서버 작업 디렉터리는 `OpenMascotAI_Server/`. 테스트는 `venv/Scripts/python.exe -m pytest <경로> -q -p no:cacheprovider`.
- 파일 수정은 Read/Edit 도구로. 정규식·이스케이프가 든 줄은 Write로 통째로 쓰지 말고 Edit로 부분 수정한다(Write가 `\u0000`을 리터럴로 쓴 전례). 커밋 전 NUL 검사: `python -c "print(b'\x00' in open('<file>','rb').read())"`.
- 커밋은 각 태스크의 파일만 `git add`한다(작업 트리에 무관한 미커밋 변경이 있다). 브랜치는 `feature/observe-speak-level`.
- 커밋 메시지 끝에 아래 두 줄을 붙인다(임시 파일 + `git commit -F`).
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01CpMpLTPyDqGwe7boJ79Lq7
  ```
- 클라 검증: `"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -runTests -testPlatform EditMode -testResults <xml> -logFile <log>` (**`-quit` 금지**). 기준선: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`)만 허용, `error CS` 0. 베이커는 `-batchmode -projectPath OpenMascotAI_Client -executeMethod OpenMascotAI.EditorTools.SpeakLevelRowBaker.Bake -quit -logFile <log>`. 에디터가 프로젝트를 열고 있으면 둘 다 실패한다.
- 서버 전체 테스트는 llama-server가 꺼진 상태에서 돌린다(3982가 열려 있으면 supervisor 2건이 환경 의존으로 실패 — 스펙 observe-pipeline-v2 §10).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/server/observe_gate.py` | `SpeakGate` 삭제, `GateConfig`에서 speak 필드 2개 삭제 |
| `Core/ai/llm_prompts.py` | `SPEAK_LEVELS`, `_SPEAK_LEVEL_LINES`, `_build_observe_speak_messages(user_input, history_log=None, level="normal")` |
| `Core/ai/llm_handler.py` | `generate_llm_response(..., speak_level="normal")` → OBSERVE_SPEAK 분기에 전달 |
| `Core/server/handlers/observe.py` | `speak_level` 파싱, `last_spoken`·`speak_stats`, `[마지막 발화]`, 예산 갈래 제거, 로그 |
| `tests/server/test_observe_gate.py` | SpeakGate 테스트 삭제, `GateConfig` 테스트 갱신 |
| `tests/ai/test_llm_prompts_observe.py` | 단계 문장·참기 규칙·`[마지막 발화]` |
| `tests/ai/test_llm_handler.py` | OBSERVE_SPEAK가 level을 넘김 |
| `tests/server/test_ws_observe.py` | 예산 테스트 → 캐릭터 판단·`speak_level`·`last_spoken`·카운터 테스트 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakLevelModel.cs` (신규) | `Quiet/Normal/Active` 상수, `Clamp`, `ToWire` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | `DesktopSettings.speakLevel = 1`, `Normalize` clamp |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` | `DropDownEnum.SpeakLevel = 18` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` | `AddDropdown` 바인딩 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs` | `ObservePayload.speak_level` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Observe.cs` | 패킷에 `speak_level` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs` | 가이드 한 줄 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs` | 헬퍼 9개를 `internal static`으로 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs` (신규) | 기타 탭에 "발화 적극성" 카드 베이크 |
| `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` | 베이크 산출물 |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/{SpeakLevelModelTests(신규),AppSettingsTests}.cs` | 매핑·기본값·clamp |

---

### Task 0: 브랜치

- [x] **Step 1**: 저장소 루트에서 `git checkout -b feature/observe-speak-level main` (main HEAD가 8fb0b7a 이상인지 `git log --oneline -1`로 확인).

---

### Task 1: `SpeakGate`와 예산 설정 필드 삭제

**Files:**
- Modify: `Core/server/observe_gate.py`
- Test: `tests/server/test_observe_gate.py`

- [x] **Step 1: 테스트 갱신**

`tests/server/test_observe_gate.py`:
- 머리 주석 4행("SpeakGate(발화 예산, …) 테스트도 함께 있다.")을 삭제.
- import를 `from Core.server.observe_gate import FrameMeta, GateConfig, ObserveGate`로.
- `CFG = GateConfig(hash_threshold=10, dynamic_pass_count=3, dynamic_cooldown_sec=120)`.
- `# ── 발화 게이트 (SpeakGate …` 섹션의 테스트 5개(`test_speak_gate_allows_when_never_spoke`, `test_speak_gate_cooldown_blocks_until_configured_seconds`, `test_speak_gate_allow_does_not_consume_budget`, `test_speak_gate_hourly_cap_blocks_ninth_until_first_expires`, `test_frame_gate_ignores_speak_budget`)를 삭제.
- `test_gate_config_from_llm_reads_all_five_settings`를 아래로 교체:
```python
def test_gate_config_from_llm_reads_three_settings_and_ignores_speak_budget():
    """발화 예산 두 컬럼(OBSERVE_SPEAK_*)은 더 읽지 않는다 — DB 컬럼은 남아 있어도 무시(스펙 2026-09-08 speak-level §3-1)."""
    from types import SimpleNamespace
    llm = SimpleNamespace(OBSERVE_HASH_THRESHOLD=7, OBSERVE_DYNAMIC_PASS_COUNT=5, OBSERVE_DYNAMIC_COOLDOWN_SEC=30,
                          OBSERVE_SPEAK_COOLDOWN_SEC=60, OBSERVE_SPEAK_MAX_PER_HOUR=20)
    cfg = GateConfig.from_llm(llm)
    assert cfg == GateConfig(hash_threshold=7, dynamic_pass_count=5, dynamic_cooldown_sec=30.0)
    assert not hasattr(cfg, "speak_cooldown_sec") and not hasattr(cfg, "speak_max_per_hour")
```

- [x] **Step 2: 실패 확인**
Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: FAIL (`GateConfig`에 speak 필드가 있어 `hasattr`가 True, 또는 CFG 생성 시 인자 불일치)

- [x] **Step 3: 구현**

`Core/server/observe_gate.py`:
- 머리 주석의 `#  - SpeakGate(발화 게이트): …` 줄을 삭제하고 첫 줄을 `# 화면 관찰 프레임 게이트(스펙 2026-09-02 §3, 2026-09-08 §6-1). 순수 파이썬: I/O·asyncio·PIL 의존 없음.`로. 발화 예산은 캐릭터 판단으로 대체됐다는 한 줄(스펙 2026-09-08 speak-level §3-1)을 덧붙인다.
- `GateConfig`에서 `speak_cooldown_sec`·`speak_max_per_hour` 필드와 `from_llm`의 두 줄을 삭제.
- `class SpeakGate` 전체 삭제. `_HOUR_SEC` 상수와 `deque` import가 더 쓰이지 않으면 삭제.

- [x] **Step 4: 통과 확인**
Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: 전부 PASS. (`test_ws_observe.py`는 Task 4까지 깨져 있어도 된다.)

- [x] **Step 5: 커밋**
```bash
git add Core/server/observe_gate.py tests/server/test_observe_gate.py
git commit -m "refactor(observe): SpeakGate·발화 예산 설정 필드 삭제 — 캐릭터 판단으로 대체 (스펙 2026-09-08 speak-level §3-1)"
```

---

### Task 2: 발화 프롬프트 — 단계 문장·참기 규칙·`[마지막 발화]`

**Files:**
- Modify: `Core/ai/llm_prompts.py` (`_build_observe_speak_messages`)
- Modify: `Core/ai/llm_handler.py` (`generate_llm_response` 시그니처·OBSERVE_SPEAK 분기)
- Test: `tests/ai/test_llm_prompts_observe.py`, `tests/ai/test_llm_handler.py`

- [x] **Step 1: 실패 테스트**

`tests/ai/test_llm_prompts_observe.py` 끝에 추가:
```python
# ── 발화 적극성·참기 (스펙 2026-09-08 speak-level §3-3) ──────────────────────

def test_speak_levels_constant():
    assert llm_prompts.SPEAK_LEVELS == ("quiet", "normal", "active")


def test_speak_system_has_level_line_for_each_level(monkeypatch):
    _set_persona(monkeypatch)
    quiet = llm_prompts._build_observe_speak_messages("x", [], level="quiet")[0]["content"]
    normal = llm_prompts._build_observe_speak_messages("x", [], level="normal")[0]["content"]
    active = llm_prompts._build_observe_speak_messages("x", [], level="active")[0]["content"]
    assert "조용한 모드" in quiet and "말하지 않는 것이 기본" in quiet
    assert "보통 모드" in normal and "참습니다" in normal
    assert "적극적인 모드" in active and "되풀이하지는" in active
    assert quiet != normal != active


def test_speak_system_defaults_to_normal_and_rejects_unknown_level(monkeypatch):
    _set_persona(monkeypatch)
    default = llm_prompts._build_observe_speak_messages("x", [])[0]["content"]
    bogus = llm_prompts._build_observe_speak_messages("x", [], level="loud")[0]["content"]
    assert "보통 모드" in default and "보통 모드" in bogus


def test_speak_system_explains_holding_back_with_last_utterance(monkeypatch):
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages("x", [])[0]["content"]
    assert "빈 문자열로 내는 것이 곧 참는 것" in system
    assert "[마지막 발화]" in system
```

`tests/ai/test_llm_handler.py`의 `test_observe_speak_request_keeps_lora_uses_speak_schema_and_history` 끝에 추가:
```python
    system = req["messages"][0]["content"]
    assert "보통 모드" in system                      # speak_level 기본값 normal
```
그리고 새 테스트:
```python
def test_observe_speak_request_passes_speak_level(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_handler, "_lora_off_override", [])
    captured = _capture_payload(monkeypatch, '{"utterance": ""}')
    llm_handler.generate_llm_response("[지금 활동]\n…", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "",
                                      speak_level="quiet")
    assert "조용한 모드" in captured["req"]["messages"][0]["content"]
```

- [x] **Step 2: 실패 확인**
Run: `venv/Scripts/python.exe -m pytest tests/ai/test_llm_prompts_observe.py tests/ai/test_llm_handler.py -q -k "speak"`
Expected: FAIL (`SPEAK_LEVELS` 없음, `level` 인자 없음)

- [x] **Step 3: 구현**

`Core/ai/llm_prompts.py` — `_build_observe_speak_messages` 위에 추가하고 함수를 교체:
```python
# 발화 적극성(스펙 2026-09-08 speak-level §2). 숫자 없이 지시문 차이만 — 캐릭터가 최선의 판단으로 참는다.
SPEAK_LEVELS = ("quiet", "normal", "active")
_SPEAK_LEVEL_LINES = {
    "quiet": ("지금은 조용한 모드입니다. 말하지 않는 것이 기본이고, 정말 눈에 띄는 변화(전혀 다른 일을 시작했거나 "
              "오래 이어지던 일이 끝났을 때)에만 한마디 합니다."),
    "normal": ("지금은 보통 모드입니다. 새로운 활동이 시작됐고 자연스럽게 건넬 말이 있으면 한마디 하되, "
               "방금 말했거나 비슷한 말을 이미 했으면 참습니다."),
    "active": "지금은 적극적인 모드입니다. 변화를 보면 반갑게 말을 걸되, 같은 말을 되풀이하지는 않습니다.",
}


def _build_observe_speak_messages(user_input, history_log=None, level="normal"):
    """발화 호출(§6-2): 채팅과 같은 페르소나 + 짧은 지침. history_log에는 캐릭터의 최근 관찰 발화가
    assistant 턴으로 들어와 반복 회피가 대화 맥락으로 동작한다. 이미지는 붙이지 않는다.
    level(quiet|normal|active)이 단계 문장을 고른다 — 목록 밖 값은 normal(스펙 2026-09-08 speak-level §3-3)."""
    persona = server_config.LLM.LLM_CHAT_FORMAT
    observer_name = str(server_config.LLM.LLM_USER_NAME or "").strip() or "사용자"
    level_line = _SPEAK_LEVEL_LINES.get(level, _SPEAK_LEVEL_LINES["normal"])
    instruction = (
        "\n\n[관찰 발화 지침]\n"
        f"당신은 {observer_name}님의 컴퓨터 화면을 옆에서 지켜보고 있고, 방금 새로운 활동이 시작됐습니다.\n"
        f"{level_line}\n"
        "1. [직전 활동]과 [지금 활동]을 보고, 옆에서 지켜보던 캐릭터로서 건넬 한마디를 한국어 한 문장으로 "
        "'utterance'에 씁니다. [현재 시간]이 어울릴 때만 자연스럽게 반영합니다.\n"
        "2. [직전 활동]이 \"없음\"이면 이번이 첫 관찰이므로, 이전에 무엇을 했는지는 추측하지 않습니다. "
        "기록에 unknown이 있으면 시스템이 알아내지 못했다는 뜻이므로 그 항목은 언급하지 않고, 아는 것만으로 말합니다.\n"
        "3. [직전 활동]·[지금 활동]은 시스템이 정리한 내부 기록입니다. 시각·프로그램 이름·영어 활동 이름을 "
        "그대로 읽지 말고 자연스러운 말로 바꿉니다. 기록에 없는 화면 내용은 지어내지 않습니다.\n"
        "4. 'utterance'를 빈 문자열로 내는 것이 곧 참는 것입니다. [마지막 발화]가 얼마 안 지났거나 지금 활동에 "
        "대해 이미 말했거나 대화 기록의 최근 발언과 의미가 겹치면 빈 문자열을 냅니다.\n"
    )
    messages = [{"role": "system", "content": persona + instruction}]
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    messages.append({"role": "user", "content": user_input})
    return messages
```
기존 규칙 4("할 말이 없거나 …")는 위 새 규칙 4로 대체된다. `test_speak_system_allows_empty_utterance_and_forbids_invention`이 요구하는 `"빈 문자열"`·`"지어내지"`·`"한 문장"`은 그대로 포함된다.

`Core/ai/llm_handler.py`:
- `generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths=None, use_think=False, memory_block="", cancel=None, speak_level="normal")`.
- OBSERVE_SPEAK 분기: `messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level)`.

- [x] **Step 4: 통과 확인**
Run: `venv/Scripts/python.exe -m pytest tests/ai -q -p no:cacheprovider`
Expected: 전부 PASS

- [x] **Step 5: 커밋**
```bash
git add Core/ai/llm_prompts.py Core/ai/llm_handler.py tests/ai/test_llm_prompts_observe.py tests/ai/test_llm_handler.py
git commit -m "feat(observe): 발화 프롬프트에 적극성 단계 문장·참기 규칙·[마지막 발화] (스펙 2026-09-08 speak-level §3-3)"
```

---

### Task 3: 핸들러 — 예산 갈래 제거, `speak_level`·`last_spoken`·카운터

**Files:**
- Modify: `Core/server/handlers/observe.py`
- Test: `tests/server/test_ws_observe.py`

- [x] **Step 1: 테스트 갱신**

`tests/server/test_ws_observe.py`:

import에서 `SpeakGate`를 빼고(`from Core.server.observe_gate import FrameMeta, GateConfig, ObserveGate`), `_fresh_state`를 아래로:
```python
def _fresh_state(last_hash=None, **overrides):
    gate = ObserveGate()
    gate.last_hash = last_hash
    state = {
        "recent_utterances": deque(maxlen=5),
        "is_processing": False,
        "gate": gate,
        "timeline": Timeline(),
        "last_spoken": {"at": None, "text": ""},
        "speak_stats": {"asked": 0, "declined": 0, "spoken": 0},
    }
    state.update(overrides)
    return state
```

기존 테스트 중 `speak_gate`/`budget`을 만지는 곳을 이렇게 바꾼다.
- `test_new_segment_calls_speak_and_sends_utterance`: `assert state["speak_gate"].budget_remaining(GateConfig()) == 7` → `assert state["last_spoken"]["text"] == "오, 코드 짜시네요!" and state["last_spoken"]["at"] is not None`; `assert state["speak_stats"] == {"asked": 1, "declined": 0, "spoken": 1}`. caplog 단언 `"speak=True"` → `"speak=spoken"`; 추가로 `"level=normal since_last=-"`와 `"Observe speak[c1]: asked=1 declined=0 spoken=1"`가 caplog에 있음.
- `test_budget_exhausted_updates_timeline_but_skips_speak`를 삭제하고 대신:
```python
def test_no_floor_between_new_segments_every_change_asks_character(observe_env, monkeypatch, caplog):
    """바닥 간격·상한이 없다 — 창을 번갈아 써서 새 구간이 연속으로 와도 매번 캐릭터에게 묻는다(스펙 §2)."""
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    _write_changed_frame(observe_env.image_path)
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "chrome", "title": "YouTube"})
    assert [kw["inputType"] for kw in seen] == [OBSERVE, SPEAK, OBSERVE, SPEAK]
    assert state["speak_stats"]["asked"] == 2 and state["speak_stats"]["spoken"] == 2
    assert "gated:budget" not in caplog.text
```
- `test_speak_declined_with_empty_utterance_does_not_consume_budget` → 이름 `test_speak_declined_with_empty_utterance_keeps_last_spoken`, 단언을 `state["last_spoken"]["at"] is None and state["speak_stats"] == {"asked": 1, "declined": 1, "spoken": 0}`로.
- `test_speak_failure_keeps_timeline_and_budget` → 단언을 `state["last_spoken"]["at"] is None and state["speak_stats"]["asked"] == 1 and state["speak_stats"]["spoken"] == 0`로.
- 취소 테스트 4곳(`test_cancel_after_observe_updates_timeline_but_skips_speak`, `test_cancel_during_speak_discards_utterance`, `test_speak_cancelled_exception_sends_superseded`, `test_cancel_during_tts_discards_utterance_and_budget`)과 `test_unknown_activity_new_segment_skips_speak`의 `budget_remaining(...) == 8` 단언을 `state["last_spoken"]["at"] is None`로.
- `test_state_created_for_legacy_state_dict`: `isinstance(st["speak_gate"], SpeakGate)` → `st["last_spoken"] == {"at": None, "text": ""} or st["last_spoken"]["at"] is not None`(발화가 나가므로 후자) — 간단히 `"last_spoken" in st and "speak_stats" in st`로.

새 테스트 추가:
```python
# ── 발화 적극성·마지막 발화 (스펙 2026-09-08 speak-level §3-2·§3-3) ───────────

def test_speak_level_from_packet_reaches_speak_call_and_log(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    caplog.set_level(logging.INFO, logger="server.handlers")
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "speak_level": " Quiet "})
    assert seen[1]["speak_level"] == "quiet"
    assert "level=quiet" in caplog.text


@pytest.mark.parametrize("raw", [None, "", "loud", 3])
def test_speak_level_defaults_to_normal(observe_env, monkeypatch, raw):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    data = {"image_id": observe_env.image_id}
    if raw is not None:
        data["speak_level"] = raw
    _run(FakeWebSocket(), data)
    assert seen[1]["speak_level"] == "normal"


def test_last_utterance_block_is_none_on_first_speak_and_elapsed_afterwards(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert "[마지막 발화]\n없음" in seen[1]["user_input"]
    assert seen[1]["user_input"].index("[지금 활동]") < seen[1]["user_input"].index("[마지막 발화]") \
        < seen[1]["user_input"].index("[현재 시간]")
    state["last_spoken"]["at"] -= 192.0                      # 3분 12초 전에 말한 것처럼
    _write_changed_frame(observe_env.image_path)
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "chrome", "title": "b"})
    assert "[마지막 발화]\n3분 12초 전: '오, 코드 짜시네요!'" in seen[3]["user_input"]


def test_since_text_formats():
    f = handlers.observe._since_text
    assert f(0) == "0초 전" and f(59.4) == "59초 전" and f(60) == "1분 0초 전" and f(192.6) == "3분 12초 전"


def test_last_spoken_updates_only_when_spoken(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, speak='{"utterance": ""}')
    state = _fresh_state()
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id})
    assert state["last_spoken"] == {"at": None, "text": ""}
```

- [x] **Step 2: 실패 확인**
Run: `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py -q`
Expected: 다수 FAIL (`SpeakGate` import 오류 → 핸들러가 아직 참조)

- [x] **Step 3: 핸들러 수정**

`Core/server/handlers/observe.py`:

머리 주석 3~4행을 `# → 검증·구간 타임라인 → 새 구간이면 발화 호출(페르소나, 적극성 단계·마지막 발화 참고) → TTS → observe_result.`로 바꾸고 스펙 참조에 `2026-09-08(observe-speak-level) §3`을 더한다.

import: `from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate` (SpeakGate 제거). `from Core.ai.llm_prompts import SPEAK_LEVELS` 추가.

상수 아래에 추가:
```python
_DEFAULT_SPEAK_LEVEL = "normal"


def _speak_level(data: dict) -> str:
    """관찰 패킷의 speak_level(quiet|normal|active). 없거나 목록 밖이면 normal — 구 클라 호환(스펙 speak-level §3-2)."""
    raw = data.get("speak_level")
    level = str(raw).strip().lower() if isinstance(raw, str) else ""
    return level if level in SPEAK_LEVELS else _DEFAULT_SPEAK_LEVEL


def _since_text(seconds: float) -> str:
    """[마지막 발화] 경과 표기 — 60초 미만 'N초 전', 그 외 'M분 S초 전'."""
    s = int(seconds)
    return f"{s}초 전" if s < 60 else f"{s // 60}분 {s % 60}초 전"


def _new_last_spoken() -> dict:
    return {"at": None, "text": ""}


def _new_speak_stats() -> dict:
    return {"asked": 0, "declined": 0, "spoken": 0}
```

`_get_state`: `speak_gate` 블록을 지우고 `if "last_spoken" not in state: state["last_spoken"] = _new_last_spoken()`, `if "speak_stats" not in state: state["speak_stats"] = _new_speak_stats()`를 둔다. docstring의 "게이트·타임라인" 문구를 "게이트·타임라인·마지막 발화"로.

`_log_gate` 시그니처를 `(client_id, decision, meta, level, since_last, llm_ms=None, speak_ms=None, speak=None, reason=None)`로 바꾸고 본문을:
```python
    dist = "-" if decision.distance is None else decision.distance
    proc = meta.process or "-"
    llm = "-" if llm_ms is None else f"{llm_ms:.0f}ms"
    spk_llm = "-" if speak_ms is None else f"{speak_ms:.0f}ms"
    spk = "-" if speak is None else speak
    since = "-" if since_last is None else f"{since_last:.0f}s"
    logger.info(f"👀 Observe gate[{client_id}]: {decision.action}/{decision.rule} dist={dist} "
                f"proc={proc} level={level} since_last={since} "
                f"llm={llm} speak_llm={spk_llm} speak={spk} reason={reason or '-'}")
```
`speak` 값은 문자열(`"asked"`·`"declined"`·`"spoken"`) 또는 None. 기존 `speak=False` 호출은 모두 `speak=None`(생략)으로, `speak=True`는 `speak="spoken"`으로.

새 로그 함수:
```python
def _log_speak_stats(client_id: str, stats: dict) -> None:
    logger.info(f"👀 Observe speak[{client_id}]: asked={stats['asked']} declined={stats['declined']} spoken={stats['spoken']}")
```

`handle_observe` 본문:
- `speak_gate: SpeakGate = state["speak_gate"]` 줄 삭제. 대신 `last_spoken = state["last_spoken"]`, `stats = state["speak_stats"]`, `level = _speak_level(data)`.
- `cfg = GateConfig.from_llm(...)` 그대로.
- `since_last` 계산: `since_last = None if last_spoken["at"] is None else max(0.0, time.monotonic() - last_spoken["at"])` — 프레임 게이트 판정 직후, `log` 클로저 정의 전에 둔다.
- `log` 클로저: `_log_gate(client_id, decision, meta, level, since_last, reason=reason, **kw)`.
- `if not speak_gate.allow(cfg): …` 갈래(3줄+로그) 삭제.
- 발화 입력:
```python
        prev_line, cur_line = timeline.speak_lines()
        last_line = "없음" if last_spoken["at"] is None else f"{_since_text(since_last)}: '{last_spoken['text']}'"
        speak_input = (
            f"[직전 활동]\n{prev_line}\n\n"
            f"[지금 활동]\n{cur_line}\n\n"
            f"[마지막 발화]\n{last_line}\n\n"
            f"[현재 시간]\n{now_str}"
        )
```
- `run_speak`의 `generate_llm_response(...)`에 `speak_level=level` 추가. 발화 호출 직전에 `stats["asked"] += 1`.
- 발화 실패 갈래(타임아웃·JSON 실패)는 `log("error:speak", llm_ms=llm_ms, speak_ms=speak_ms, speak="asked")`.
- 빈 문자열: `stats["declined"] += 1` 후 `log("declined", ..., speak="declined")`, `_log_speak_stats(client_id, stats)`.
- TTS 뒤 취소 검사 다음, `speak_gate.commit(cfg)` 자리에:
```python
        last_spoken["at"] = time.monotonic()
        last_spoken["text"] = utterance
        stats["spoken"] += 1
        log("spoken", llm_ms=llm_ms, speak_ms=speak_ms, speak="spoken")
        _log_speak_stats(client_id, stats)
```
- 타임아웃 경고 문구의 "예산 미차감" → "마지막 발화 미갱신".
- `_send_gated` docstring의 "예산 없음" 삭제.

- [x] **Step 4: 통과 확인**
Run: `venv/Scripts/python.exe -m pytest tests/server -q -p no:cacheprovider && grep -rn "speak_gate\|SpeakGate\|gated:budget\|budget_remaining" Core tests --include=*.py`
Expected: 전부 PASS, grep 출력 없음

- [x] **Step 5: 서버 전체(llama-server 꺼진 상태)**
Run: `venv/Scripts/python.exe -m pytest tests -q -p no:cacheprovider`
Expected: 전부 PASS

- [x] **Step 6: 커밋**
```bash
git add Core/server/handlers/observe.py tests/server/test_ws_observe.py
git commit -m "feat(observe): 발화 예산 갈래 제거 — speak_level·[마지막 발화]·asked/declined/spoken 카운터 (스펙 2026-09-08 speak-level §3-2·§3-4)"
```

---

### Task 4: 클라 — `SpeakLevelModel`·설정 필드

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakLevelModel.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` (`DesktopSettings`, `Normalize`)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakLevelModelTests.cs` (신규), `AppSettingsTests.cs`

- [x] **Step 1: 테스트**

`SpeakLevelModelTests.cs` (기존 `Settings` 테스트 파일의 네임스페이스·using을 따른다):
```csharp
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Tests.Settings
{
    public class SpeakLevelModelTests
    {
        [Test]
        public void Constants_AreDropdownIndices()
        {
            Assert.AreEqual(0, SpeakLevelModel.Quiet);
            Assert.AreEqual(1, SpeakLevelModel.Normal);
            Assert.AreEqual(2, SpeakLevelModel.Active);
            Assert.AreEqual(SpeakLevelModel.Normal, SpeakLevelModel.Default);
        }

        [TestCase(0, "quiet")] [TestCase(1, "normal")] [TestCase(2, "active")]
        public void ToWire_MapsIndexToServerString(int index, string expected)
            => Assert.AreEqual(expected, SpeakLevelModel.ToWire(index));

        [TestCase(-1)] [TestCase(3)] [TestCase(99)]
        public void ToWire_OutOfRange_IsNormal(int index)
            => Assert.AreEqual("normal", SpeakLevelModel.ToWire(index));

        [Test]
        public void Clamp_KeepsRangeAndDefaultsOutOfRangeToNormal()
        {
            Assert.AreEqual(0, SpeakLevelModel.Clamp(0));
            Assert.AreEqual(2, SpeakLevelModel.Clamp(2));
            Assert.AreEqual(1, SpeakLevelModel.Clamp(-5));
            Assert.AreEqual(1, SpeakLevelModel.Clamp(7));
        }
    }
}
```
`AppSettingsTests.cs`의 기본값 테스트에 `Assert.AreEqual(1, s.desktop.speakLevel);` 추가, 그리고:
```csharp
        [Test]
        public void Normalize_SpeakLevel_OutOfRange_FallsBackToNormal()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"desktop\":{\"speakLevel\":9}}");
            s.Normalize();
            Assert.AreEqual(1, s.desktop.speakLevel);
        }
```
(`Normalize()`가 public인지 확인 — `SettingsService`가 부르므로 public이다.)

- [x] **Step 2: 구현**

`SpeakLevelModel.cs`:
```csharp
namespace OpenMascotAI.Settings
{
    /// <summary>리얼톡 발화 적극성(스펙 2026-09-08 speak-level §4). 저장값은 드롭다운 인덱스(0 조용히·1 보통·2 적극적),
    /// 서버에는 문자열(quiet|normal|active)로 보낸다. 범위 밖은 보통.</summary>
    public static class SpeakLevelModel
    {
        public const int Quiet = 0;
        public const int Normal = 1;
        public const int Active = 2;
        public const int Default = Normal;

        public static int Clamp(int v) => v < Quiet || v > Active ? Default : v;

        public static string ToWire(int v)
        {
            switch (Clamp(v))
            {
                case Quiet: return "quiet";
                case Active: return "active";
                default: return "normal";
            }
        }
    }
}
```
`AppSettings.cs` `DesktopSettings`에 `public int speakLevel = SpeakLevelModel.Default;   // 리얼톡 발화 적극성 0 조용히·1 보통·2 적극적 (스펙 2026-09-08 speak-level §4)`. `Normalize()`의 `desktop.minSendInterval = ...` 다음 줄에 `desktop.speakLevel = SpeakLevelModel.Clamp(desktop.speakLevel);`.

- [x] **Step 3: EditMode(클래스 필터)**
```
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -runTests -testPlatform EditMode -testFilter "SpeakLevelModelTests|AppSettingsTests" -testResults OpenMascotAI_Client\Logs\editmode-speak-level-a.xml -logFile OpenMascotAI_Client\Logs\editmode-speak-level-a.log
```
Expected: `error CS` 0, 전부 Passed.

- [x] **Step 4: 커밋**
```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakLevelModel.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/SpeakLevelModel.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakLevelModelTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/SpeakLevelModelTests.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs
git commit -m "feat(client): 리얼톡 발화 적극성 설정 speakLevel·SpeakLevelModel (스펙 2026-09-08 speak-level §4)"
```
(.meta는 Unity 배치가 생성한다 — Step 3 뒤에 존재하는지 확인하고 함께 add.)

---

### Task 5: 클라 — 드롭다운 카드 베이크·바인딩·패킷·가이드

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` (`DropDownEnum`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs` (헬퍼 가시성)
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs` (`ObservePayload`)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Observe.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs`
- Modify: `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` (베이크 산출물)

- [x] **Step 1: enum·헬퍼 가시성**

`UISettingEnums.cs` `DropDownEnum`의 `TargetMonitor = 17,` 다음에:
```csharp
            [Tooltip("리얼톡 발화 적극성(조용히/보통/적극적)")]
            SpeakLevel = 18,
```
`TargetMonitorRowBaker.cs`의 `static` 헬퍼 `RowLabelOf`, `CardChildOf`, `LowestChildBottom`, `SetText`, `ClearPersistentCalls`, `SetListElement`, `UnpackIfInstance`, `MarkChanged`, `PathOf`를 `internal static`으로 바꾼다(본문 무변경). `Clear`·`SelfCheck`는 그대로.

- [x] **Step 2: 베이커 작성**

`SpeakLevelRowBaker.cs`:
```csharp
using System;
using System.Linq;
using OpenMascotAI.GUI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '발화 적극성' 드롭다운 카드 베이크(1회, 멱등). 기타 탭의 RealtimePixel 카드
    /// (CardHeader + 드롭다운 + 스크롤바)를 같은 콘텐츠 안에 복제해 스크롤바를 떼고 헤더·라벨을 바꾼 뒤
    /// 콘텐츠 맨 아래에 붙이고 DropdownManager.dropdowns[18]에 등록한다(스펙 2026-09-08 speak-level §4).
    /// 옵션(조용히/보통/적극적)은 여기서 굽고, 값 배선은 런타임(SettingsBindingInstaller).
    /// 복제·배치 유틸은 TargetMonitorRowBaker의 internal 헬퍼를 그대로 쓴다.
    /// </summary>
    public static class SpeakLevelRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string CardName = "SpeakLevelCard";
        const string HeaderText = "발화 적극성";
        const string RowLabelText = "말 거는 정도";
        static readonly string[] Options = { "조용히", "보통", "적극적" };
        const int SrcDropdownIndex = 11;   // UISettingEnums.DropDownEnum.RealtimePixel
        const int DropdownIndex = 18;      // UISettingEnums.DropDownEnum.SpeakLevel
        const float CardGap = 16f;
        const float BottomPad = 16f;

        [MenuItem("Tools/OpenMascotAI/Bake Speak Level Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](RealtimePixel) 없음");
            var srcRow = (RectTransform)srcDd.transform.parent;
            var srcCard = (RectTransform)srcRow.parent;
            if (srcCard.Find("CardHeader") == null)
                throw new Exception("복제 원본이 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(srcCard));
            var content = (RectTransform)srcCard.parent;

            // 멱등 — 기존 산출물 제거 후 콘텐츠 높이 되감기
            var old = content.Find(CardName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
                float fit = 0f;
                foreach (RectTransform sibling in content)
                {
                    float bottom = -(sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y);
                    if (bottom > fit) fit = bottom;
                }
                if (fit > 0f && content.sizeDelta.y > fit + BottomPad)
                {
                    content.sizeDelta = new Vector2(content.sizeDelta.x, fit + BottomPad);
                    TargetMonitorRowBaker.MarkChanged(content);
                }
            }

            // 1) 복제 → 스크롤바 행 제거 → 헤더·라벨 교체
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, content).transform;
            card.gameObject.name = CardName;
            TargetMonitorRowBaker.UnpackIfInstance(card.gameObject);
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("복제 카드에 드롭다운 없음");
            var ddRow = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            ddRow.name = "SpeakLevel";
            foreach (var t in ddRow.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("RealtimePixel", StringComparison.Ordinal))
                    t.name = "SpeakLevel" + t.name.Substring("RealtimePixel".Length);
            TargetMonitorRowBaker.SetText(TargetMonitorRowBaker.RowLabelOf(ddRow, dd), RowLabelText);
            var scrollbar = card.GetComponentsInChildren<Scrollbar>(true)
                                .FirstOrDefault(s => !s.transform.IsChildOf(ddRow))
                            ?? throw new Exception("복제 카드에 스크롤바 행 없음(구조 변화?)");
            Object.DestroyImmediate(TargetMonitorRowBaker.CardChildOf(card, scrollbar.transform).gameObject);
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), HeaderText);
            TargetMonitorRowBaker.ClearPersistentCalls(card);

            // 2) 높이 축소
            float newHeight = TargetMonitorRowBaker.LowestChildBottom(card) + BottomPad;
            card.sizeDelta = new Vector2(card.sizeDelta.x, newHeight);

            // 3) 같은 콘텐츠 맨 아래 배치
            float minBottom = 0f;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                float bottom = sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y;
                if (bottom < minBottom) minBottom = bottom;
            }
            card.anchoredPosition = new Vector2(srcCard.anchoredPosition.x, minBottom - CardGap - newHeight * 0.5f);

            // 4) 콘텐츠 높이 확장
            float needed = -(card.anchoredPosition.y - newHeight * 0.5f) + BottomPad;
            if (content.sizeDelta.y < needed)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, needed);
                TargetMonitorRowBaker.MarkChanged(content);
            }

            // 5) 드롭다운 정규화 + 옵션(인덱스 = 저장값, SpeakLevelModel과 순서 일치)
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            foreach (var o in Options) dd.options.Add(new TMP_Dropdown.OptionData(o));
            dd.value = 1;
            dd.RefreshShownValue();

            // 6) dropdowns[18] 등록
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            SelfCheck(dm, content, card, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SpeakLevelRowBaker] OK — " + TargetMonitorRowBaker.PathOf(card));
        }

        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform card, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var so = new SerializedObject(dm);
            var list = so.FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[18]이 새 드롭다운이 아님");
            Must(list.GetArrayElementAtIndex(SrcDropdownIndex).objectReferenceValue != null, "원본 dropdowns[11]이 사라짐");
            Must(list.GetArrayElementAtIndex(17).objectReferenceValue != null, "dropdowns[17](TargetMonitor)이 사라짐");
            Must(card.parent == content, "카드가 기타 탭 콘텐츠에 있지 않음");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            var ddRow = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            Must(TargetMonitorRowBaker.RowLabelOf(ddRow, dd).GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(card.GetComponentsInChildren<Scrollbar>(true).All(s => s.transform.IsChildOf(ddRow)), "스크롤바 행이 남아 있음");
            Must(card.sizeDelta.y >= TargetMonitorRowBaker.LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존");
            Must(dd.options.Count == Options.Length && dd.options[0].text == "조용히" && dd.options[2].text == "적극적", "옵션 3개");
            var srcRow = dm.Dropdowns[SrcDropdownIndex].transform.parent;
            var srcCard = (RectTransform)srcRow.parent;
            Must(srcCard.GetComponentsInChildren<Scrollbar>(true).Any(s => !s.transform.IsChildOf(srcRow)), "원본 카드의 스크롤바 행이 사라짐");
            float cardBottom = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f);
            Must(content.sizeDelta.y + 0.5f >= cardBottom, "콘텐츠 높이가 새 카드보다 짧음");
        }
    }
}
```

- [x] **Step 3: 바인딩·패킷·가이드**

`SettingsBindingInstaller.cs` — `// ── Desktop ──` 그룹의 `AddDropdownText(Pick(dd, (int)UISettingEnums.DropDownEnum.RealtimePixel, ...` 뒤에:
```csharp
            AddDropdown(Pick(dd, (int)UISettingEnums.DropDownEnum.SpeakLevel, "SpeakLevel"),
                () => S.desktop.speakLevel, v => S.desktop.speakLevel = SpeakLevelModel.Clamp(v));
```
(`using OpenMascotAI.Settings;`가 있는지 확인 — `S = OpenMascotAI.Settings.SettingsService` 별칭이 있으니 네임스페이스는 접근 가능하나 `SpeakLevelModel`은 using이 필요할 수 있다.)

`ServerStatus.cs` `ObservePayload`에 `public string speak_level;   // 발화 적극성 quiet|normal|active (스펙 2026-09-08 speak-level §3-2, 비면 서버가 normal)`.

`ServerClient.Observe.cs` 패킷 생성부:
```csharp
                        title = meta.title ?? "",
                        speak_level = SpeakLevelModel.ToWire(S.Current.desktop.speakLevel),
```
(`S` 별칭·`using OpenMascotAI.Settings;`가 이 partial에 없으면 추가. 다른 partial이 `S.Current.desktop.realTalkPixel`을 어떻게 읽는지 참고.)

`GuideViewer.cs` "설정 창 개요" 본문의 분석 해상도 줄 뒤에:
```csharp
             "· 기타 > 발화 적극성 > 말 거는 정도 — 리얼톡에서 캐릭터가 먼저 말을 거는 빈도입니다" +
             "(조용히/보통/적극적, 기본 보통)."),
```
(앞 줄 끝의 `"),`를 `\n" +`로 바꿔 이어 붙인다.)

- [x] **Step 4: 베이크 실행(에디터 닫힌 상태)**
```
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -executeMethod OpenMascotAI.EditorTools.SpeakLevelRowBaker.Bake -quit -logFile OpenMascotAI_Client\Logs\bake-speak-level.log
```
Expected: 로그에 `[SpeakLevelRowBaker] OK — …/SpeakLevelCard`, `error CS` 0. `git status`에 `MainScene.unity` 수정만 추가로 보임. 두 번 실행해도 결과가 같은지(멱등) 로그로 확인.

- [x] **Step 5: EditMode 전체**
```
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -runTests -testPlatform EditMode -testResults OpenMascotAI_Client\Logs\editmode-speak-level.xml -logFile OpenMascotAI_Client\Logs\editmode-speak-level.log
```
Expected: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`)만, `error CS` 0. 씬 검사 테스트(`SceneFontScaleTests` 등)가 새 카드 텍스트 크기를 잡으면 그 테스트의 기대치 규약(폰트 토큰)에 맞춰 베이커에서 `SettingRowLayoutBaker.Normalize`가 이미 처리했는지 확인하고, 실패하면 원인을 보고한다.

- [x] **Step 6: 커밋**
```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/SpeakLevelRowBaker.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Observe.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs OpenMascotAI_Client/Assets/Scenes/MainScene.unity
git commit -m "feat(client): 기타 탭 '발화 적극성' 드롭다운 베이크·바인딩·관찰 패킷 speak_level·가이드 (스펙 2026-09-08 speak-level §4)"
```

---

### Task 6: 마무리 — 전체 검증·스펙 메모·메모리

- [x] **Step 1**: 서버 전체 `venv/Scripts/python.exe -m pytest tests -q -p no:cacheprovider`(llama-server 꺼진 상태) 전부 PASS, 수 기록.
- [x] **Step 2**: `docs/superpowers/specs/2026-09-08-observe-speak-level-design.md` 제목 아래에 `> 구현 완료 <날짜> (브랜치 feature/observe-speak-level, 서버 <N> tests, EditMode 기준선 유지). 남은 것 = §5 수동 실측 6항목.` 추가. `docs/superpowers/specs/2026-09-08-observe-pipeline-v2-design.md` §6-1의 발화 게이트 단락 앞에 `> (2026-09-08 speak-level 스펙으로 대체 — SpeakGate 삭제, 캐릭터 판단)` 한 줄.
- [x] **Step 3**: 커밋 `docs(spec): 발화 적극성 구현 메모·v2 스펙 교차 참조`.
- [x] **Step 4**: 메모리 `observe-pipeline-v2-2026-09-08.md`와 `MEMORY.md` 갱신(발화 예산 제거·적극성 드롭다운·남은 실측).

---

## 자체 검토 메모

- 스펙 §3-1 → Task 1·3, §3-2 → Task 3(`_speak_level`), §3-3 → Task 2, §3-4 → Task 3, §3-5 변경 없음, §4 → Task 4·5, §5 → 각 태스크 테스트 + Task 6.
- `generate_llm_response`의 새 kwarg 이름 `speak_level`은 Task 2에서 정의되고 Task 3 핸들러 호출·테스트(`seen[1]["speak_level"]`)가 같은 이름을 쓴다.
- `_since_text` 경계: 59.4 → "59초 전", 60 → "1분 0초 전".
- 클라 `speakLevel`(int)과 서버 `speak_level`(str)의 매핑은 `SpeakLevelModel.ToWire`가 유일한 출처.
