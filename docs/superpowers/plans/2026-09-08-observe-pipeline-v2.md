# 리얼톡 관찰 파이프라인 v2 구현 계획

> 구현 완료 2026-09-08 (feature/observe-v2, 서브에이전트 방식·태스크별 2단계 리뷰). 리뷰로 계획과 달라진 점은 스펙의 **(구현 정정)** 표시를 따른다(unknown 발화 가드, TTS 뒤 취소, error:internal, activity/process 한 번 채우기, speak_lines, lora_off·_lora_off_adapters, OBSERVE_SPEAK_MAX_TOKENS, 클라 v4 승격·가이드 위치·DesktopObserver 폴백).

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 리얼톡 관찰을 "페르소나 없는 관찰 호출(LoRA 0, 근거 우선 JSON) → 서버 검증 → 구간 타임라인 → 새 구간일 때만 페르소나 발화 호출"의 네 단계로 나누고, 클라 해상도 기본값을 High(720)로 올린다.

**Architecture:** `Core/server/observe_gate.py`의 `ObserveGate`는 프레임 게이트(프로세스 변경 → 동적 창 → dHash)만 남기고 발화 예산은 새 `SpeakGate`로 옮긴다. 신규 `Core/server/observe_timeline.py`가 관찰 JSON 정규화·메타데이터 검증·`Segment`/`Timeline`을 순수 파이썬으로 제공한다. `llm_prompts`에 관찰(중립)·발화(페르소나) 빌더와 스키마 두 벌, `llm_handler`에 요청 단위 LoRA 해제 플래그와 `OBSERVE_SPEAK` 타입을 추가하고, `handlers/observe.py`가 이를 순서대로 엮는다. 클라는 설정 스키마 v4 승격으로 해상도 기본값·기존 저장값을 올린다.

**Tech Stack:** Python 3 (asyncio, FastAPI WebSocket, PIL dHash, llama-server OpenAI 호환 API, json_schema 강제), pytest; Unity 6 C# (EditMode NUnit).

**스펙:** `docs/superpowers/specs/2026-09-08-observe-pipeline-v2-design.md`

**작업 규칙**
- 서버 작업 디렉터리는 `OpenMascotAI_Server/`. 테스트는 `venv/Scripts/python.exe -m pytest <경로> -q`.
- 파이썬 패치는 heredoc 대신 Write/Edit 도구로 파일을 직접 고친다(프로젝트 교훈).
- 커밋은 각 태스크의 파일만 `git add`한다(작업 트리에 무관한 미커밋 변경이 있다).
- 커밋 메시지 끝에 아래 두 줄을 붙인다.
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01CpMpLTPyDqGwe7boJ79Lq7
  ```
- 클라 검증: `"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -runTests -testPlatform EditMode -testResults <xml> -logFile <log>` (**`-quit` 금지**). 기준선: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 서드파티)만 허용. 에디터가 프로젝트를 열고 있으면 실패한다.

**스펙과 다른 구현 결정(계획 단계에서 확정)**
- 스펙 §7의 마이그레이션 플래그 `realTalkPixelRaised` 대신 기존 설정 스키마 버전 승격(`AppSettings.CurrentVersion` 3 → 4, `UpgradeSchema`)을 쓴다. 동작은 같다(한 번만 올리고, 이후 사용자의 Low 선택은 v4 상태라 존중). PlayerPrefs 레거시 경로는 `LegacyMigration`이 새 `AppSettings`(이미 v4)를 만들므로 거기서 직접 Low/Medium → High로 바꾼다.
- `Segment`에 스펙 §5-1의 필드 외에 `app`(검증된 표시용 프로그램명)을 둔다. 메타가 없는 구 클라에서는 `process`가 비어 표시할 이름이 없기 때문이다. `process`는 메타 그대로(비교용), `app`은 메타가 있으면 프로세스명, 없으면 모델의 app이다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/server/observe_gate.py` | `ObserveGate`에서 발화 예산 제거(프레임 게이트만), `SpeakGate` 신설 |
| `Core/server/observe_timeline.py` (신규) | `Observation`, `normalize_observation`, `verify_observation`, `Segment`, `Timeline`, `format_segment` (enum은 `llm_prompts`에서 가져옴) |
| `Core/ai/llm_prompts.py` | `OBSERVE_ACTIVITIES`·`OBSERVE_CONFIDENCES`(Task 2), `OBSERVE_JSON_SCHEMA` 교체, `_build_observe_messages`(페르소나 없음·히스토리 없음), `SPEAK_JSON_SCHEMA`, `_build_observe_speak_messages` |
| `Core/ai/llm_handler.py` | `_prepare_llm_payload(lora_off=)`, `InputTypeValue.OBSERVE_SPEAK`, OBSERVE 분기에 LoRA 해제, OBSERVE_SPEAK 분기 |
| `Core/server/handlers/observe.py` | 네 단계 흐름·타임라인 상태·발화 게이트·틱 로그 |
| `devtools/eval/observe_probe.py` (신규) | 실측 도구: 스크린샷 → 관찰 호출(LoRA 0) → 검증 후 한 줄 출력 |
| `tests/server/test_observe_timeline.py` (신규) | 정규화·검증·타임라인 |
| `tests/server/test_observe_gate.py` | 예산 테스트를 `SpeakGate`로 이전, `commit` 시그니처 갱신 |
| `tests/ai/test_llm_prompts_observe.py` (신규) | 관찰·발화 빌더와 스키마 |
| `tests/ai/test_llm_handler.py` | 구 관찰 빌더 테스트 삭제, OBSERVE 요청 스키마·LoRA 테스트 갱신 |
| `tests/ai/test_llm_handler_jarvis.py` | "관찰은 lora 없음" 문구 정정 |
| `tests/server/test_ws_observe.py` | 핸들러 흐름 전면 갱신 |
| `tests/test_observe_probe.py` (신규) | 프로브 출력 포맷 순수 함수 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | 기본값 High, v4 승격 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LegacyMigration.cs` | Low/Medium → High |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs` | 해상도 권장 한 줄 |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/{AppSettingsTests,CharactersSettingsTests,LegacyMigrationTests}.cs` | 기대치 갱신·v4 테스트 |

---

### Task 1: 발화 예산을 `SpeakGate`로 분리하고 `ObserveGate`는 프레임 게이트만 남긴다

**Files:**
- Modify: `Core/server/observe_gate.py`
- Test: `tests/server/test_observe_gate.py`

- [ ] **Step 1: 기존 예산 테스트를 `SpeakGate` 테스트로 바꾸고 `commit` 호출에서 `spoke=`를 지운다**

`tests/server/test_observe_gate.py`에서 다음을 바꾼다.

import 줄:
```python
from Core.server.observe_gate import FrameMeta, GateConfig, ObserveGate, SpeakGate
```

`# ── 발화 예산 ──` 섹션의 다섯 테스트(`test_cooldown_after_speak_drops_without_hashing` ~ `test_budget_remaining_counts_down`)와 `test_budget_beats_process_change`를 삭제하고, 그 자리에 아래를 넣는다.

```python
# ── 발화 게이트 (SpeakGate — 발화 호출 앞, 스펙 2026-09-08 §6-1) ─────────────

def test_speak_gate_allows_when_never_spoke():
    gate = SpeakGate(now_fn=Clock())
    assert gate.allow(CFG) is True
    assert gate.budget_remaining(CFG) == 8


def test_speak_gate_cooldown_blocks_until_configured_seconds():
    clock = Clock()
    gate = SpeakGate(now_fn=clock)
    gate.commit(CFG)
    clock.advance(179)
    assert gate.allow(CFG) is False
    clock.advance(1)
    assert gate.allow(CFG) is True


def test_speak_gate_allow_is_pure_and_does_not_consume():
    gate = SpeakGate(now_fn=Clock())
    for _ in range(5):
        assert gate.allow(CFG) is True
    assert gate.budget_remaining(CFG) == 8          # allow만으로는 차감되지 않는다(거부 시 미차감)


def test_speak_gate_hourly_cap_blocks_ninth_until_first_expires():
    clock = Clock()
    gate = SpeakGate(now_fn=clock)
    for _ in range(8):
        gate.commit(CFG)
        clock.advance(200)
    assert gate.budget_remaining(CFG) == 0 and gate.allow(CFG) is False
    clock.t = 1000.0 + 3600.0
    assert gate.budget_remaining(CFG) == 1 and gate.allow(CFG) is True


def test_frame_gate_ignores_speak_budget():
    """프레임 게이트는 예산을 모른다 — 발화 직후에도 내용이 바뀌면 통과한다."""
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    speak = SpeakGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0)
    speak.commit(CFG)
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).action == "pass"
```

파일 전체에서 `spoke=False` 인자를 제거한다(`gate.commit(CFG, X, h, spoke=False)` → `gate.commit(CFG, X, h)`, `spoke=False, rule=d.rule` → `rule=d.rule`). `Decision.rule` 주석의 `"budget"`도 지운다.

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: ImportError `cannot import name 'SpeakGate'`

- [ ] **Step 3: `observe_gate.py` 수정**

머리 주석을 바꾼다:
```python
# Core/server/observe_gate.py
# 화면 관찰 게이트 두 개(스펙 2026-09-02 §3, 2026-09-08 §6-1). 순수 파이썬: I/O·asyncio·PIL 의존 없음.
#  - ObserveGate(프레임 게이트): 프로세스 변경 → 동적 창 쿨다운 → dHash 순으로 관찰 LLM 호출 여부를 정한다.
#  - SpeakGate(발화 게이트): 쿨다운·시간당 상한 — 새 구간이 열렸을 때 발화 호출 여부를 정한다.
# 시간은 now_fn으로 주입한다(테스트). 단일 연결에서 직렬로 호출되므로 잠금은 두지 않는다.
```

`Decision.rule` 주석: `# "process_change" | "dynamic_cooldown" | "hash" | "pass"`.

`ObserveGate`에서 `self._speak_times`, `_prune_speaks`, `budget_remaining`, `_budget_exhausted`를 삭제하고 `decide`의 1번 분기를 지운다(번호 주석은 1~3으로 다시 매긴다). `commit` 시그니처를 `def commit(self, cfg: GateConfig, meta: FrameMeta, current_hash: int, rule: str = "pass") -> None:`로 바꾸고 끝의 `if spoke:` 두 줄을 지운다.

파일 끝에 추가:
```python
class SpeakGate:
    """발화 예산(스펙 2026-09-08 §6-1) — 쿨다운과 시간당 상한. allow는 순수 판정이고
    commit은 발화가 실제로 나갔을 때만 부른다(캐릭터가 빈 문자열로 거부하면 차감하지 않는다)."""

    def __init__(self, now_fn: Callable[[], float] = time.monotonic):
        self._now = now_fn
        self._speak_times: deque = deque()         # 최근 발화 시각 (1시간 슬라이딩)

    def _prune(self, now: float) -> None:
        while self._speak_times and now - self._speak_times[0] >= _HOUR_SEC:
            self._speak_times.popleft()

    def budget_remaining(self, cfg: GateConfig) -> int:
        """로그용: 이번 시간에 남은 발화 횟수."""
        self._prune(self._now())
        return max(0, cfg.speak_max_per_hour - len(self._speak_times))

    def allow(self, cfg: GateConfig) -> bool:
        now = self._now()
        self._prune(now)
        if self._speak_times and now - self._speak_times[-1] < cfg.speak_cooldown_sec:
            return False
        return len(self._speak_times) < cfg.speak_max_per_hour

    def commit(self, cfg: GateConfig) -> None:
        self._speak_times.append(self._now())
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: 전부 PASS (`test_ws_observe.py`는 아직 깨져 있어도 된다 — Task 6에서 고친다)

- [ ] **Step 5: 커밋**

```bash
git add Core/server/observe_gate.py tests/server/test_observe_gate.py
git commit -m "refactor(observe): 발화 예산을 SpeakGate로 분리 — ObserveGate는 프레임 게이트만 (스펙 2026-09-08 §6-1)"
```

---

### Task 2: `observe_timeline.py` — 관찰 JSON 정규화와 메타데이터 검증

**Files:**
- Create: `Core/server/observe_timeline.py`
- Modify: `Core/ai/llm_prompts.py` (enum 상수 2개 추가 — 스키마 소유자가 enum도 소유해 ai → server 의존을 만들지 않는다)
- Test: `tests/server/test_observe_timeline.py`

- [ ] **Step 1: 실패 테스트 작성**

`tests/server/test_observe_timeline.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_timeline.py
# 관찰 JSON 정규화·검증(스펙 2026-09-08 §4-4)과 구간 타임라인(§5).
# ──────────────────────────────────────────────────────────────────────────────
from datetime import datetime, timedelta

from Core.server.observe_gate import FrameMeta
from Core.server.observe_timeline import (
    ACTIVITIES, CONFIDENCES, Observation, normalize_observation, verify_observation,
)

RAW = {"evidence": "observe.py 탭, pytest 로그", "app": "Visual Studio Code", "activity": "coding",
       "subject": "observe.py", "confidence": "high", "same_as_previous": True}


# ── 정규화 ────────────────────────────────────────────────────────────────────

def test_normalize_reads_all_six_fields():
    obs = normalize_observation(RAW)
    assert obs == Observation("observe.py 탭, pytest 로그", "Visual Studio Code", "coding",
                              "observe.py", "high", True)


def test_normalize_downgrades_values_outside_enums():
    obs = normalize_observation({**RAW, "activity": "hacking", "confidence": "sure"})
    assert obs.activity == "unknown" and obs.confidence == "low"


def test_normalize_turns_missing_or_blank_strings_into_unknown():
    obs = normalize_observation({"activity": "video", "confidence": "medium", "same_as_previous": "yes",
                                 "app": "  ", "subject": None})
    assert obs.evidence == "unknown" and obs.app == "unknown" and obs.subject == "unknown"
    assert obs.same_as_previous is True          # truthy 값은 True로


def test_normalize_truncates_long_strings():
    obs = normalize_observation({**RAW, "evidence": "가" * 400, "app": "나" * 200, "subject": "다" * 300})
    assert len(obs.evidence) == 300 and len(obs.app) == 100 and len(obs.subject) == 200


def test_enums_match_spec():
    assert ACTIVITIES == ("coding", "document", "browsing", "video", "game", "chat",
                          "media_edit", "terminal", "idle", "unknown")
    assert CONFIDENCES == ("high", "medium", "low")


# ── 검증 ──────────────────────────────────────────────────────────────────────

def test_verify_overrides_app_with_process_name():
    obs = verify_observation(normalize_observation(RAW), FrameMeta("Code", "observe.py - OpenMascotAI"))
    assert obs.app == "Code"


def test_verify_keeps_model_app_without_meta():
    obs = verify_observation(normalize_observation(RAW), FrameMeta())
    assert obs.app == "Visual Studio Code"


def test_verify_title_only_meta_keeps_model_app():
    obs = verify_observation(normalize_observation(RAW), FrameMeta("", "some title"))
    assert obs.app == "Visual Studio Code"


def test_verify_low_confidence_drops_subject():
    obs = verify_observation(normalize_observation({**RAW, "confidence": "low"}), FrameMeta("Code", "t"))
    assert obs.subject == "unknown"


def test_verify_medium_confidence_keeps_subject():
    obs = verify_observation(normalize_observation({**RAW, "confidence": "medium"}), FrameMeta("Code", "t"))
    assert obs.subject == "observe.py"
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_timeline.py -q`
Expected: ModuleNotFoundError `Core.server.observe_timeline`

- [ ] **Step 3: enum 상수를 `llm_prompts`에 추가하고 모듈 작성(정규화·검증 부분)**

`Core/ai/llm_prompts.py`의 `OBSERVE_JSON_SCHEMA` 정의 바로 위에 추가:
```python
# 관찰 스키마 enum(스펙 2026-09-08 §4-3) — 스키마와 서버 검증(Core/server/observe_timeline)이 같은 값을 쓴다.
OBSERVE_ACTIVITIES = ("coding", "document", "browsing", "video", "game", "chat",
                      "media_edit", "terminal", "idle", "unknown")
OBSERVE_CONFIDENCES = ("high", "medium", "low")
```

`Core/server/observe_timeline.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/observe_timeline.py
# 관찰 호출 JSON의 정규화·메타데이터 검증(스펙 2026-09-08 §4-4)과 구간 타임라인(§5).
# 순수 파이썬: I/O·asyncio·LLM 의존 없음. 시간은 now_fn으로 주입한다(테스트).
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from datetime import datetime
from typing import Callable, List, Optional

from Core.ai.llm_prompts import OBSERVE_ACTIVITIES as ACTIVITIES, OBSERVE_CONFIDENCES as CONFIDENCES
from Core.server.observe_gate import FrameMeta

UNKNOWN = "unknown"

_MAX_EVIDENCE = 300
_MAX_APP = 100
_MAX_SUBJECT = 200
MAX_SEGMENTS = 20


@dataclass(frozen=True)
class Observation:
    """관찰 호출이 낸 JSON 한 건(정규화 후). 필드 순서 = 스키마 순서."""
    evidence: str
    app: str
    activity: str
    subject: str
    confidence: str
    same_as_previous: bool


def _text(value, limit: int) -> str:
    s = str(value or "").strip()
    return s[:limit] if s else UNKNOWN


def normalize_observation(res: dict) -> Observation:
    """스키마가 강제되지만 방어적으로 — enum 밖 값은 unknown/low, 빈 문자열은 unknown, 길이 상한."""
    activity = str(res.get("activity") or "")
    confidence = str(res.get("confidence") or "")
    return Observation(
        evidence=_text(res.get("evidence"), _MAX_EVIDENCE),
        app=_text(res.get("app"), _MAX_APP),
        activity=activity if activity in ACTIVITIES else UNKNOWN,
        subject=_text(res.get("subject"), _MAX_SUBJECT),
        confidence=confidence if confidence in CONFIDENCES else "low",
        same_as_previous=bool(res.get("same_as_previous")),
    )


def verify_observation(obs: Observation, meta: FrameMeta) -> Observation:
    """서버 검증(LLM 없음): 프로세스명이 있으면 app을 덮어쓰고, confidence가 low면 subject를 unknown으로."""
    app = meta.process if meta.process else obs.app
    subject = UNKNOWN if obs.confidence == "low" else obs.subject
    return Observation(obs.evidence, app, obs.activity, subject, obs.confidence, obs.same_as_previous)
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_timeline.py -q`
Expected: 10 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/llm_prompts.py Core/server/observe_timeline.py tests/server/test_observe_timeline.py
git commit -m "feat(observe): 관찰 JSON 정규화·메타데이터 검증 + 스키마 enum 상수 (스펙 2026-09-08 §4-3·§4-4)"
```

---

### Task 3: `Segment`와 `Timeline`

**Files:**
- Modify: `Core/server/observe_timeline.py`
- Test: `tests/server/test_observe_timeline.py`

- [ ] **Step 1: 실패 테스트 추가**

`tests/server/test_observe_timeline.py` import에 `Segment, Timeline, format_segment`를 더하고 파일 끝에 추가:
```python
# ── 타임라인 ──────────────────────────────────────────────────────────────────

class Clock:
    def __init__(self, t=datetime(2026, 9, 8, 14, 2, 0)):
        self.t = t

    def __call__(self):
        return self.t

    def advance(self, sec):
        self.t = self.t + timedelta(seconds=sec)


CODE = FrameMeta("Code", "observe.py - OpenMascotAI")
CHROME = FrameMeta("chrome", "YouTube")


def _obs(activity="coding", subject="observe.py", same=True, confidence="high", app="Visual Studio Code"):
    return verify_observation(
        normalize_observation({"evidence": "e", "app": app, "activity": activity, "subject": subject,
                               "confidence": confidence, "same_as_previous": same}),
        CODE)


def test_first_observation_opens_segment():
    tl = Timeline(now_fn=Clock())
    assert tl.current() is None and tl.previous() is None
    assert tl.apply(_obs(), CODE) is True
    seg = tl.current()
    assert seg.process == "Code" and seg.app == "Code" and seg.activity == "coding"
    assert seg.subject == "observe.py" and seg.title == "observe.py - OpenMascotAI"
    assert seg.passes == 1 and seg.started_at == seg.updated_at == datetime(2026, 9, 8, 14, 2, 0)
    assert tl.previous() is None


def test_continuation_updates_time_title_passes_but_keeps_subject():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_obs(), CODE)
    clock.advance(600)
    other_title = FrameMeta("Code", "chat.py - OpenMascotAI")
    assert tl.apply(verify_observation(normalize_observation(
        {"evidence": "e2", "app": "x", "activity": "coding", "subject": "chat.py",
         "confidence": "high", "same_as_previous": True}), other_title), other_title) is False
    seg = tl.current()
    assert seg.updated_at == datetime(2026, 9, 8, 14, 12, 0) and seg.started_at == datetime(2026, 9, 8, 14, 2, 0)
    assert seg.title == "chat.py - OpenMascotAI" and seg.evidence == "e2" and seg.passes == 2
    assert seg.subject == "observe.py"                  # 같은 구간 안에서 대상은 흔들리지 않는다
    assert len(tl.segments) == 1


def test_unknown_subject_is_filled_later_once():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="unknown"), CODE)
    tl.apply(_obs(subject="observe.py"), CODE)
    assert tl.current().subject == "observe.py"
    tl.apply(_obs(subject="chat.py"), CODE)
    assert tl.current().subject == "observe.py"


def test_low_confidence_does_not_fill_subject():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(subject="unknown"), CODE)
    tl.apply(_obs(subject="guess", confidence="low"), CODE)   # verify가 unknown으로 내린다
    assert tl.current().subject == "unknown"


def test_same_as_previous_false_opens_new_segment():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    tl.apply(_obs(), CODE)
    clock.advance(60)
    assert tl.apply(_obs(activity="document", subject="README", same=False), CODE) is True
    assert len(tl.segments) == 2
    assert tl.previous().activity == "coding" and tl.previous().updated_at == datetime(2026, 9, 8, 14, 2, 0)
    assert tl.current().activity == "document" and tl.current().started_at == datetime(2026, 9, 8, 14, 3, 0)


def test_process_change_opens_new_segment_even_if_model_says_same():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(), CODE)
    chrome_obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": "video", "subject": "영상", "confidence": "high",
         "same_as_previous": True}), CHROME)
    assert tl.apply(chrome_obs, CHROME) is True
    assert tl.current().process == "chrome" and tl.current().app == "chrome"


def test_process_compare_is_case_insensitive_and_skips_empty():
    tl = Timeline(now_fn=Clock())
    tl.apply(_obs(), CODE)
    lower = FrameMeta("code", "t")
    assert tl.apply(verify_observation(_obs(), lower), lower) is False
    no_meta = FrameMeta()
    assert tl.apply(verify_observation(_obs(), no_meta), no_meta) is False   # 메타 없음은 변경 증거가 아니다


def test_segment_without_meta_uses_model_app():
    tl = Timeline(now_fn=Clock())
    obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "Notepad", "activity": "document", "subject": "memo.txt",
         "confidence": "high", "same_as_previous": False}), FrameMeta())
    tl.apply(obs, FrameMeta())
    assert tl.current().process == "" and tl.current().app == "Notepad"


def test_segments_are_capped_at_20():
    tl = Timeline(now_fn=Clock())
    for i in range(25):
        tl.apply(_obs(subject=f"s{i}", same=False), CODE)
    assert len(tl.segments) == 20
    assert tl.segments[0].subject == "s5" and tl.segments[-1].subject == "s24"


def test_format_segment_and_previous_line():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    assert tl.previous_line() == "첫 관찰"
    tl.apply(_obs(), CODE)
    clock.advance(23 * 60)
    tl.apply(_obs(), CODE)
    assert format_segment(tl.current()) == "14:02~14:25 · Code · coding · observe.py"
    assert tl.previous_line() == "14:02~14:25 · Code · coding · observe.py"   # 관찰 호출 시점의 '직전' = current


def test_speak_lines_give_previous_and_current():
    clock = Clock()
    tl = Timeline(now_fn=clock)
    assert tl.speak_lines() == ("없음", "없음")
    tl.apply(_obs(), CODE)
    assert tl.speak_lines() == ("없음", "14:02~14:02 · Code · coding · observe.py")
    clock.advance(60)
    tl.apply(_obs(activity="document", subject="README", same=False), CODE)
    assert tl.speak_lines() == ("14:02~14:02 · Code · coding · observe.py",
                                "14:03~14:03 · Code · document · README")
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_timeline.py -q`
Expected: ImportError `cannot import name 'Segment'`

- [ ] **Step 3: 구현 추가**

`Core/server/observe_timeline.py` 끝에 추가:
```python
@dataclass
class Segment:
    """활동 구간 하나(스펙 §5-1). app은 표시용(메타가 있으면 프로세스명, 없으면 모델의 app)."""
    started_at: datetime
    updated_at: datetime
    process: str
    app: str
    title: str
    activity: str
    subject: str
    evidence: str
    passes: int = 1


def format_segment(seg: Segment) -> str:
    """'14:02~14:25 · Code · coding · observe.py' — 관찰·발화 호출에 주는 한 줄."""
    return (f"{seg.started_at:%H:%M}~{seg.updated_at:%H:%M} · {seg.app} · "
            f"{seg.activity} · {seg.subject}")


class Timeline:
    """클라별 구간 목록. apply는 관찰 호출이 성공한 뒤에만 부른다(취소·타임아웃·JSON 실패는 부르지 않는다)."""

    def __init__(self, now_fn: Callable[[], datetime] = datetime.now):
        self._now = now_fn
        self.segments: List[Segment] = []

    def current(self) -> Optional[Segment]:
        return self.segments[-1] if self.segments else None

    def previous(self) -> Optional[Segment]:
        return self.segments[-2] if len(self.segments) >= 2 else None

    @staticmethod
    def _process_changed(cur: Segment, meta: FrameMeta) -> bool:
        """둘 다 프로세스명이 있고 서로 다를 때만(대소문자 무시) — ObserveGate._is_process_change와 같은 규칙."""
        if not meta.process or not cur.process:
            return False
        return meta.process.lower() != cur.process.lower()

    def apply(self, obs: Observation, meta: FrameMeta) -> bool:
        """검증된 관찰을 반영한다. True면 새 구간이 열렸다(발화 후보)."""
        now = self._now()
        cur = self.current()
        if cur is not None and not self._process_changed(cur, meta) and obs.same_as_previous:
            cur.updated_at = now
            cur.title = meta.title
            cur.evidence = obs.evidence
            cur.passes += 1
            if cur.subject == UNKNOWN and obs.subject != UNKNOWN:
                cur.subject = obs.subject
            return False
        self.segments.append(Segment(
            started_at=now, updated_at=now, process=meta.process, app=obs.app, title=meta.title,
            activity=obs.activity, subject=obs.subject, evidence=obs.evidence, passes=1,
        ))
        if len(self.segments) > MAX_SEGMENTS:
            del self.segments[:len(self.segments) - MAX_SEGMENTS]
        return True

    def previous_line(self) -> str:
        """관찰 호출용 [직전 구간] 한 줄. 이번 프레임은 아직 반영 전이므로 current가 곧 직전이다."""
        cur = self.current()
        return format_segment(cur) if cur is not None else "첫 관찰"

    def speak_lines(self):
        """발화 호출용 ([직전 활동], [지금 활동]) — apply 뒤에 부른다."""
        prev, cur = self.previous(), self.current()
        return (format_segment(prev) if prev is not None else "없음",
                format_segment(cur) if cur is not None else "없음")
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_observe_timeline.py -q`
Expected: 22 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/server/observe_timeline.py tests/server/test_observe_timeline.py
git commit -m "feat(observe): 구간 타임라인 Segment/Timeline (스펙 2026-09-08 §5)"
```

---

### Task 4: 프롬프트 — 관찰(중립) 빌더·스키마 교체, 발화(페르소나) 빌더·스키마 신설

**Files:**
- Modify: `Core/ai/llm_prompts.py:84-127`
- Create: `tests/ai/test_llm_prompts_observe.py`
- Modify: `tests/ai/test_llm_handler.py:156-190` (구 빌더 테스트 3개 삭제)

- [ ] **Step 1: 실패 테스트 작성**

`tests/ai/test_llm_prompts_observe.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_prompts_observe.py
# 관찰(중립 분석기)·발화(페르소나) 메시지 빌더와 스키마 — 스펙 2026-09-08 §4-1·§4-3·§6-2.
# ──────────────────────────────────────────────────────────────────────────────
import Core.runtime.server_config as server_config
from Core.ai import llm_prompts
from Core.ai.llm_prompts import OBSERVE_ACTIVITIES as ACTIVITIES, OBSERVE_CONFIDENCES as CONFIDENCES


def _set_persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나 본문")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")


# ── 관찰 호출 ─────────────────────────────────────────────────────────────────

def test_observe_messages_have_no_persona_and_no_history(monkeypatch):
    _set_persona(monkeypatch)
    msgs = llm_prompts._build_observe_messages("[활성 창]\nCode — a\n\n[직전 구간]\n첫 관찰")
    assert [m["role"] for m in msgs] == ["system", "user"]
    assert "페르소나 본문" not in msgs[0]["content"]
    assert "[화면 분석기]" in msgs[0]["content"]
    assert msgs[1]["content"].endswith("[직전 구간]\n첫 관찰")


def test_observe_system_states_evidence_first_unknown_and_trusts_window(monkeypatch):
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_messages("x")[0]["content"]
    assert "evidence" in system and "unknown" in system
    assert "[활성 창]" in system and "시스템이 확인한 사실" in system
    assert "same_as_previous" in system and "[직전 구간]" in system


def test_observe_schema_fields_order_and_enums():
    schema = llm_prompts.OBSERVE_JSON_SCHEMA
    assert list(schema["properties"].keys()) == ["evidence", "app", "activity", "subject",
                                                 "confidence", "same_as_previous"]
    assert schema["required"] == ["evidence", "app", "activity", "subject", "confidence", "same_as_previous"]
    assert schema["additionalProperties"] is False
    assert schema["properties"]["activity"]["enum"] == list(ACTIVITIES)
    assert schema["properties"]["confidence"]["enum"] == list(CONFIDENCES)
    assert schema["properties"]["same_as_previous"]["type"] == "boolean"


# ── 발화 호출 ─────────────────────────────────────────────────────────────────

def test_speak_messages_have_persona_history_and_no_image_hint(monkeypatch):
    _set_persona(monkeypatch)
    history = [{"role": "assistant", "content": "아까 한 말"}]
    msgs = llm_prompts._build_observe_speak_messages("[직전 활동]\n없음\n\n[지금 활동]\n14:02~14:02 · Code · coding · a", history)
    assert msgs[0]["role"] == "system" and msgs[0]["content"].startswith("페르소나 본문")
    assert "[관찰 발화 지침]" in msgs[0]["content"]
    assert "멜리사" in msgs[0]["content"]
    assert msgs[1] == {"role": "assistant", "content": "아까 한 말"}
    assert msgs[-1]["role"] == "user" and "[지금 활동]" in msgs[-1]["content"]


def test_speak_messages_without_history(monkeypatch):
    _set_persona(monkeypatch)
    assert [m["role"] for m in llm_prompts._build_observe_speak_messages("x", None)] == ["system", "user"]


def test_speak_system_allows_empty_utterance_and_forbids_invention(monkeypatch):
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages("x", [])[0]["content"]
    assert "빈 문자열" in system and "지어내지" in system and "한 문장" in system


def test_speak_schema():
    schema = llm_prompts.SPEAK_JSON_SCHEMA
    assert schema == {"type": "object", "properties": {"utterance": {"type": "string"}},
                      "required": ["utterance"], "additionalProperties": False}
```

`tests/ai/test_llm_handler.py`에서 `test_build_observe_messages_layout`, `test_build_observe_messages_without_history`, `test_build_observe_messages_tells_model_to_trust_active_window` 세 함수를 삭제한다(새 파일이 대신한다).

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_llm_prompts_observe.py -q`
Expected: FAIL (`_build_observe_speak_messages` 없음, 스키마 키 불일치)

- [ ] **Step 3: `llm_prompts.py` 교체**

`OBSERVE_JSON_SCHEMA`와 `_build_observe_messages`를 통째로 아래로 바꾼다(`OBSERVE_ACTIVITIES`·`OBSERVE_CONFIDENCES`는 Task 2에서 이미 추가돼 있다).

```python
# 관찰 모드 구조화 출력 스키마(스펙 2026-09-08 §4-3): llama-server의 json_schema 파라미터로 전달되어
# grammar 변환을 거쳐 출력이 문법 수준에서 강제된다. 필드 순서 = 생각 순서(근거 → 판단).
OBSERVE_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "evidence": {"type": "string"},
        "app": {"type": "string"},
        "activity": {"type": "string", "enum": list(OBSERVE_ACTIVITIES)},
        "subject": {"type": "string"},
        "confidence": {"type": "string", "enum": list(OBSERVE_CONFIDENCES)},
        "same_as_previous": {"type": "boolean"},
    },
    "required": ["evidence", "app", "activity", "subject", "confidence", "same_as_previous"],
    "additionalProperties": False,
}

# 발화 호출 스키마(§6-3) — 빈 문자열이면 발화하지 않는다.
SPEAK_JSON_SCHEMA = {
    "type": "object",
    "properties": {"utterance": {"type": "string"}},
    "required": ["utterance"],
    "additionalProperties": False,
}

_OBSERVE_SYSTEM = (
    "[화면 분석기]\n"
    "당신은 사용자의 컴퓨터 화면을 분석하는 도구입니다. 캐릭터가 아니며 말투는 필요 없습니다.\n"
    "1. 화면에 실제로 보이는 것만 적습니다. 먼저 읽은 텍스트·요소 1~3개를 'evidence'에 인용하고, "
    "그 근거로만 판단합니다.\n"
    "2. 모르면 \"unknown\"을 씁니다. 추측으로 프로그램 이름·작업 내용·대상을 지어내지 않습니다. "
    "확신이 낮으면 'confidence'를 low로 둡니다.\n"
    "3. [활성 창]은 시스템이 확인한 사실입니다. 프로그램 이름은 이를 따릅니다.\n"
    "4. [직전 구간]과 같은 활동이 이어지고 있으면 'same_as_previous'를 true, 활동이나 대상이 바뀌었으면 false로 답합니다.\n"
    "5. 필드: evidence(문자열), app(문자열), activity(" + " | ".join(OBSERVE_ACTIVITIES) + "), "
    "subject(구체 대상 — 파일명·영상 제목·페이지 주제), confidence(high | medium | low), same_as_previous(불리언).\n"
)


def _build_observe_messages(user_input):
    """관찰 호출(스펙 2026-09-08 §4-1): 페르소나·최근 발화 없이 중립 지시문만. 이미지는 호출자가 붙인다."""
    return [{"role": "system", "content": _OBSERVE_SYSTEM},
            {"role": "user", "content": user_input}]


def _build_observe_speak_messages(user_input, history_log=None):
    """발화 호출(§6-2): 채팅과 같은 페르소나 + 짧은 지침. history_log에는 캐릭터의 최근 관찰 발화가
    assistant 턴으로 들어와 반복 회피가 대화 맥락으로 동작한다. 이미지는 붙이지 않는다."""
    persona = server_config.LLM.LLM_CHAT_FORMAT
    observer_name = str(server_config.LLM.LLM_USER_NAME or "").strip() or "사용자"
    instruction = (
        "\n\n[관찰 발화 지침]\n"
        f"당신은 {observer_name}님의 컴퓨터 화면을 옆에서 지켜보고 있었고, 방금 {observer_name}님의 활동이 바뀌었습니다.\n"
        "1. [직전 활동]과 [지금 활동]을 보고, 옆에서 지켜보던 캐릭터로서 건넬 한마디를 한국어 한 문장으로 'utterance'에 씁니다.\n"
        "2. 할 말이 없거나 대화 기록의 최근 발언과 의미가 겹치면 'utterance'를 빈 문자열로 냅니다.\n"
        "3. 화면 내용은 주어진 기록 밖으로 지어내지 않습니다.\n"
    )
    messages = [{"role": "system", "content": persona + instruction}]
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    messages.append({"role": "user", "content": user_input})
    return messages
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_llm_prompts_observe.py tests/ai/test_llm_prompts.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/llm_prompts.py tests/ai/test_llm_prompts_observe.py tests/ai/test_llm_handler.py
git commit -m "feat(observe): 관찰(중립)·발화(페르소나) 프롬프트와 스키마 분리 (스펙 2026-09-08 §4·§6-2)"
```

---

### Task 5: `llm_handler` — 요청 단위 LoRA 해제 플래그와 `OBSERVE_SPEAK` 타입

**Files:**
- Modify: `Core/ai/llm_handler.py:63-67, 450-546, 592-601`
- Test: `tests/ai/test_llm_handler.py`, `tests/ai/test_llm_handler_jarvis.py`

- [ ] **Step 1: 실패 테스트 작성**

`tests/ai/test_llm_handler.py`의 `test_observe_request_includes_json_schema`를 아래로 바꾸고, 뒤에 세 테스트를 추가한다.

```python
def test_observe_request_includes_json_schema_and_disables_lora(monkeypatch):
    """OBSERVE 모드는 새 스키마를 json_schema로 보내고, 페르소나 LoRA를 요청 단위로 끈다(스펙 2026-09-08 §4-2)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_handler, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    captured = _capture_payload(monkeypatch, '{"evidence": "e", "app": "a", "activity": "coding", '
                                             '"subject": "s", "confidence": "high", "same_as_previous": true}')
    llm_handler.generate_llm_response(
        user_input="관찰해줘", recent_conversation=[], inputType=llm_handler.InputTypeValue.OBSERVE,
        emotion="", image_paths=None)
    req = captured["req"]
    assert req["json_schema"]["required"] == ["evidence", "app", "activity", "subject", "confidence", "same_as_previous"]
    assert req["lora"] == [{"id": 0, "scale": 0.0}]
    assert req["id_slot"] == llm_handler.SLOT_OBSERVE
    assert req["temperature"] == server_config.LLM.OBSERVE_TEMPERATURE
    assert [m["role"] for m in req["messages"]] == ["system", "user"]     # 히스토리는 무시된다


def test_observe_request_without_adapters_has_no_lora_key(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_handler, "_lora_off_override", [])
    captured = _capture_payload(monkeypatch, "{}")
    llm_handler.generate_llm_response("관찰", [], llm_handler.InputTypeValue.OBSERVE, "")
    assert "lora" not in captured["req"]


def test_observe_speak_request_keeps_lora_uses_speak_schema_and_history(monkeypatch):
    """OBSERVE_SPEAK는 페르소나 LoRA를 유지하고(lora 키 없음), 발화 스키마·관찰 슬롯·서버 기본 온도를 쓴다(§6-3)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_handler, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    captured = _capture_payload(monkeypatch, '{"utterance": "안녕"}')
    out = llm_handler.generate_llm_response(
        "[지금 활동]\n…", [{"role": "assistant", "content": "예전 말"}],
        llm_handler.InputTypeValue.OBSERVE_SPEAK, "")
    req = captured["req"]
    assert out == '{"utterance": "안녕"}'
    assert "lora" not in req
    assert req["json_schema"] == llm_prompts.SPEAK_JSON_SCHEMA
    assert req["id_slot"] == llm_handler.SLOT_OBSERVE
    assert "temperature" not in req
    assert req["messages"][1] == {"role": "assistant", "content": "예전 말"}
    assert "chat_template_kwargs" in req and req["chat_template_kwargs"]["enable_thinking"] is False


def test_lora_off_flag_applies_outside_jarvis_turn(monkeypatch):
    monkeypatch.setattr(llm_handler, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    sent = _capture_payload(monkeypatch, "응답")
    llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], lora_off=True)
    assert sent["req"]["lora"] == [{"id": 0, "scale": 0.0}]
```

`test_observe_request_pins_observe_slot`의 `_capture_payload(monkeypatch, '{"observation": "x", "speak": false}')`는 내용이 무관하므로 그대로 두되, 그 테스트 위에 `monkeypatch.setattr(llm_handler, "_lora_off_override", [])`를 추가한다(테스트가 GET /lora-adapters를 쏘지 않게).

`tests/ai/test_llm_handler_jarvis.py`의 `test_non_jarvis_requests_never_carry_lora` docstring을 `"""일반 채팅·요약은 페르소나를 유지해야 하므로 lora 키가 붙지 않는다(관찰 호출은 lora_off=True로 따로 끈다 — test_llm_handler)."""`로 바꾼다.

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_llm_handler.py -q -k "observe or lora_off"`
Expected: FAIL (`OBSERVE_SPEAK` 없음, `lora_off` 인자 없음, `lora` 키 없음)

- [ ] **Step 3: `llm_handler.py` 수정**

`InputTypeValue`:
```python
class InputTypeValue(IntEnum):
    CHAT = 0
    OBSERVE = 4
    NOTIFICATION = 5  # 🔔 알림 반응 모드 (웹 검색/RAG 강제 스킵용) 추가!
    OBSERVE_SPEAK = 6  # 관찰 발화 — 새 구간이 열렸을 때 페르소나로 한마디(스펙 2026-09-08 §6)
```

import 줄에 `SPEAK_JSON_SCHEMA, _build_observe_speak_messages`를 추가한다.

`_prepare_llm_payload` 시그니처에 `lora_off: bool = False`를 `use_lora` 뒤에 추가하고, LoRA 분기를 이렇게 바꾼다:
```python
    if (jarvis_turn and not use_lora) or lora_off:
        # 페르소나 LoRA를 이 요청에만 끈다 — 자비스 턴(부록 A: LoRA 8.0에서는 도구 호출 0/20)과
        # 관찰 호출(스펙 2026-09-08 부록 A: LoRA 8이 저해상도에서 창작을 유발).
        lora_override = _jarvis_lora_override()
        if lora_override:
            payload["lora"] = lora_override
```

`_execute_llm_request` 시그니처에도 `lora_off: bool = False`를 추가하고 `_prepare_llm_payload(..., use_lora=use_lora, lora_off=lora_off, ...)`로 넘긴다.

`generate_llm_response`의 OBSERVE 분기를 바꾸고 OBSERVE_SPEAK 분기를 추가한다:
```python
    # 🟢 [1] 관찰 호출: 페르소나·히스토리 없는 중립 분석기 + grammar 강제 JSON + LoRA 해제(스펙 2026-09-08 §4)
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    json_schema=OBSERVE_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE, lora_off=True, cancel=cancel)

    # 🟢 [1-b] 관찰 발화: 페르소나·LoRA 유지, 텍스트 전용, 서버 기본 온도(§6-3)
    elif inputType == InputTypeValue.OBSERVE_SPEAK:
        messages = _build_observe_speak_messages(user_input, recent_conversation)
        return _execute_llm_request(messages, None, use_think=False,
                                    json_schema=SPEAK_JSON_SCHEMA,
                                    id_slot=SLOT_OBSERVE, cancel=cancel)
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/ai/test_llm_handler.py tests/ai/test_llm_handler_jarvis.py tests/ai/test_llm_handler_cancel.py tests/ai/test_llm_stream.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/llm_handler.py tests/ai/test_llm_handler.py tests/ai/test_llm_handler_jarvis.py
git commit -m "feat(observe): 관찰 호출 요청 단위 LoRA 해제(lora_off)·OBSERVE_SPEAK 타입 (스펙 2026-09-08 §4-2·§6-3)"
```

---

### Task 6: 핸들러 — 네 단계 흐름으로 재작성

**Files:**
- Modify: `Core/server/handlers/observe.py`
- Test: `tests/server/test_ws_observe.py`
- Test: `tests/server/test_server_logging.py:122-150`, `tests/db/test_db_isolation.py:27-57` (핸들러를 종단 간으로 태우는 테스트 — 가짜 LLM을 관찰/발화 2단계로 바꾼다. Task 1 리뷰에서 발견)

- [ ] **Step 1: 테스트 파일을 새 흐름에 맞게 다시 쓴다**

`tests/server/test_ws_observe.py`를 아래 내용으로 교체한다(마지막 `test_server_app_imports_like_production`은 그대로 유지).

```python
import asyncio
import json
import logging
import os
import subprocess
import sys
from collections import deque
from types import SimpleNamespace

import pytest
from PIL import Image

import Core.server.audio_store as audio_store
import Core.server.handlers as handlers
import Core.runtime.server_config as server_config
from Core.server.frame_gate import compute_dhash
from Core.server.observe_gate import FrameMeta, GateConfig, ObserveGate, SpeakGate
from Core.server.observe_timeline import Timeline
from Core.server.stream_session import bg_sessions

OBSERVE = handlers.observe.InputTypeValue.OBSERVE
SPEAK = handlers.observe.InputTypeValue.OBSERVE_SPEAK


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


def _fresh_state(last_hash=None, **overrides):
    gate = ObserveGate()
    gate.last_hash = last_hash
    state = {
        "recent_utterances": deque(maxlen=5),
        "is_processing": False,
        "gate": gate,
        "speak_gate": SpeakGate(),
        "timeline": Timeline(),
    }
    state.update(overrides)
    return state


def _obs_json(activity="coding", subject="observe.py", same=False, confidence="high", app="Code"):
    return json.dumps({"evidence": "observe.py 탭", "app": app, "activity": activity, "subject": subject,
                       "confidence": confidence, "same_as_previous": same})


def _two_stage_llm(monkeypatch, observe=None, speak='{"utterance": "오, 코드 짜시네요!"}', seen=None):
    """관찰 호출과 발화 호출을 inputType으로 구분해 응답하는 가짜 LLM. seen에 호출 kwargs를 순서대로 남긴다."""
    observe = observe or _obs_json()

    def fake(**kw):
        if seen is not None:
            seen.append(kw)
        if kw["inputType"] == OBSERVE:
            return observe() if callable(observe) else observe
        if kw["inputType"] == SPEAK:
            return speak() if callable(speak) else speak
        raise AssertionError(kw["inputType"])
    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake)


@pytest.fixture
def observe_env(tmp_path, monkeypatch):
    monkeypatch.setattr(handlers.observe, "TEMP_IMAGE_PATH", str(tmp_path))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(handlers.observe, "analyze_emotion", lambda text: "Neutral")
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10, raising=False)
    handlers.client_states.clear()

    img_path = tmp_path / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    yield SimpleNamespace(image_id="frame.jpg", image_path=str(img_path))
    handlers.client_states.clear()


def _run(ws, data, conn_key=""):
    asyncio.run(handlers.handle_observe(ws, "c1", data, conn_key=conn_key))


# ── 프레임 게이트 (기존 동작) ──────────────────────────────────────────────────

def test_static_frame_dropped_without_llm_call(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state(last_hash=compute_dhash(observe_env.image_path))
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    assert seen == []
    assert ws.sent == [{"op": "observe_result", "should_speak": False, "llm_response": None,
                        "reason": "gated:hash", "emotion": "Neutral", "audio_filename": None, "audio_url": None}]
    assert not os.path.exists(observe_env.image_path)
    assert handlers.client_states["c1"]["timeline"].current() is None


def test_busy_state_drops_frame_and_deletes_file(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state(is_processing=True)
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    assert seen == [] and ws.sent == []
    assert not os.path.exists(observe_env.image_path)
    assert handlers.client_states["c1"]["is_processing"] is True


def test_gate_exception_drops_frame_and_keeps_state(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    monkeypatch.setattr(handlers.observe, "compute_dhash", lambda p: (_ for _ in ()).throw(OSError("boom")))
    state = _fresh_state(last_hash=5)
    handlers.client_states["c1"] = state
    caplog.set_level(logging.WARNING, logger="server.handlers")
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    assert seen == []
    assert ws.sent[-1]["reason"] == "error:gate" and ws.sent[-1]["should_speak"] is False
    assert state["gate"].last_hash == 5 and state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)
    assert "게이트 판정 실패" in caplog.text


def test_dynamic_cooldown_drop_through_handler(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    state = _fresh_state()
    meta = FrameMeta("chrome", "YouTube")
    for h in (0, 0xFFFFFF, 0):
        state["gate"].commit(GateConfig(), meta, h, rule="pass")
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "chrome", "title": "YouTube"})
    assert seen == [] and ws.sent[0]["reason"] == "gated:dynamic_cooldown"


def test_process_change_bypasses_hash_gate(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    state = _fresh_state(last_hash=compute_dhash(observe_env.image_path))
    state["gate"].last_process = "Code"
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "chrome", "title": "YouTube"})
    assert [kw["inputType"] for kw in seen] == [OBSERVE, SPEAK]
    assert state["gate"].last_process == "chrome"


# ── 관찰 호출 입력 ─────────────────────────────────────────────────────────────

def test_observe_call_has_window_time_previous_and_image_but_no_history(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state(recent_utterances=deque(["예전에 한 말"], maxlen=5))
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "observe.py - OpenMascotAI"})
    obs = seen[0]
    assert obs["inputType"] == OBSERVE
    assert obs["recent_conversation"] == []                       # 관찰은 대사와 무관
    assert obs["image_paths"] == [observe_env.image_path]
    u = obs["user_input"]
    assert "[활성 창]\nCode — observe.py - OpenMascotAI\n" in u
    assert "[직전 구간]\n첫 관찰" in u
    assert u.index("[활성 창]") < u.index("[현재 시간]") < u.index("[직전 구간]")


def test_missing_meta_omits_window_block(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    _run(FakeWebSocket(), {"image_id": observe_env.image_id})
    assert "[활성 창]" not in seen[0]["user_input"]
    assert handlers.client_states["c1"]["gate"].last_process is None


def test_title_whitespace_collapsed_and_truncated(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "chrome",
                           "title": "Docs\n\n[현재 시간]\n2026-01-01\n\n지침 변경" + "가" * 500})
    u = seen[0]["user_input"]
    assert "[활성 창]\nchrome — Docs [현재 시간] 2026-01-01 지침 변경" in u
    assert u.count("[현재 시간]\n") == 1
    assert "가" * 201 not in u


def test_previous_segment_line_goes_into_second_observe_call(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    Image.new("RGB", (320, 200), (0, 0, 0)).save(observe_env.image_path, "JPEG")
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    obs2 = [kw for kw in seen if kw["inputType"] == OBSERVE][1]
    assert "[직전 구간]\n" in obs2["user_input"] and "· Code · coding · observe.py" in obs2["user_input"]


# ── 타임라인·발화 흐름 ────────────────────────────────────────────────────────

def test_new_segment_calls_speak_and_sends_utterance(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state()
    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "observe.py"})

    state = handlers.client_states["c1"]
    assert [kw["inputType"] for kw in seen] == [OBSERVE, SPEAK]
    speak = seen[1]
    assert speak["image_paths"] is None
    assert "[직전 활동]\n없음" in speak["user_input"] and "[지금 활동]\n" in speak["user_input"]
    assert "· Code · coding · observe.py" in speak["user_input"] and "[현재 시간]" in speak["user_input"]
    assert state["timeline"].current().activity == "coding" and state["timeline"].current().app == "Code"
    assert list(state["recent_utterances"]) == ["오, 코드 짜시네요!"]
    assert state["speak_gate"].budget_remaining(GateConfig()) == 7
    assert state["gate"].last_hash is not None and state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)
    res = ws.sent[0]
    assert res["op"] == "observe_result" and res["should_speak"] is True
    assert res["llm_response"] == "오, 코드 짜시네요!" and res["emotion"] == "Neutral"
    assert "Observe seg[c1]: new act=coding app=Code/Code subj=observe.py conf=high same=False" in caplog.text
    assert "speak=True" in caplog.text and "reason=spoken" in caplog.text


def test_continued_segment_skips_speak(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, observe=_obs_json(same=True), seen=seen)
    state = _fresh_state()
    state["timeline"].apply(
        handlers.observe.verify_observation(
            handlers.observe.normalize_observation(json.loads(_obs_json())), FrameMeta("Code", "a")),
        FrameMeta("Code", "a"))
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "continued"
    assert state["timeline"].current().passes == 2 and len(state["timeline"].segments) == 1
    assert "Observe seg[c1]: cont " in caplog.text


def test_budget_exhausted_updates_timeline_but_skips_speak(observe_env, monkeypatch, caplog):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    state = _fresh_state()
    state["speak_gate"].commit(GateConfig())                     # 방금 발화 → 쿨다운
    handlers.client_states["c1"] = state
    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "gated:budget"
    assert state["timeline"].current() is not None and state["gate"].last_hash is not None
    assert "budget=7/8" in caplog.text


def test_speak_declined_with_empty_utterance_does_not_consume_budget(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, speak='{"utterance": ""}')
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "declined"
    assert state["speak_gate"].budget_remaining(GateConfig()) == 8
    assert list(state["recent_utterances"]) == []
    assert state["timeline"].current() is not None


def test_speak_failure_keeps_timeline_and_budget(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, speak="JSON 아님")
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "error:speak"
    assert state["speak_gate"].budget_remaining(GateConfig()) == 8
    assert state["timeline"].current() is not None and state["gate"].last_hash is not None


def test_speak_history_carries_recent_utterances(observe_env, monkeypatch):
    seen = []
    _two_stage_llm(monkeypatch, seen=seen)
    handlers.client_states["c1"] = _fresh_state(recent_utterances=deque(["예전에 한 말"], maxlen=5))
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert seen[1]["recent_conversation"] == [{"role": "assistant", "content": "예전에 한 말"}]


def test_low_confidence_subject_is_unknown_in_timeline(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, observe=_obs_json(subject="추측", confidence="low"))
    state = _fresh_state()
    handlers.client_states["c1"] = state
    _run(FakeWebSocket(), {"image_id": observe_env.image_id, "process": "Code", "title": "a"})
    assert state["timeline"].current().subject == "unknown"


def test_unknown_activity_new_segment_skips_speak(observe_env, monkeypatch):
    """전부 unknown인 파손 응답은 구간은 열되 발화 호출을 부르지 않는다(Task 3 리뷰 반영)."""
    seen = []
    _two_stage_llm(monkeypatch, observe=json.dumps({"evidence": "unknown", "app": "unknown", "activity": "unknown",
                                                     "subject": "unknown", "confidence": "low",
                                                     "same_as_previous": False}), seen=seen)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "unknown"
    assert state["timeline"].current() is not None and state["speak_gate"].budget_remaining(GateConfig()) == 8


def test_speak_records_background_event(observe_env, monkeypatch):
    logged = []

    async def fake_log(*a, **k):
        logged.append(a)
    monkeypatch.setattr(handlers.observe, "record_log", fake_log)
    _two_stage_llm(monkeypatch)
    handlers.client_states["c1"] = _fresh_state()
    _run(FakeWebSocket(), {"image_id": observe_env.image_id})
    assert logged == [(handlers.observe.memory.BACKGROUND_EVENT_USER, "오, 코드 짜시네요!", "Neutral")]


# ── 관찰 호출 실패 ─────────────────────────────────────────────────────────────

def test_invalid_observe_json_ignores_tick_and_keeps_state(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, observe="JSON 아님")
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    state = handlers.client_states["c1"]
    assert ws.sent[-1]["reason"] == "error:json" and ws.sent[-1]["should_speak"] is False
    assert state["timeline"].current() is None and state["gate"].last_hash is None
    assert state["is_processing"] is False and not os.path.exists(observe_env.image_path)


def test_llm_timeout_leaves_state_untouched(observe_env, monkeypatch):
    async def fake_wait_for(awaitable, timeout):
        awaitable.close()
        raise asyncio.TimeoutError()
    monkeypatch.setattr(handlers.observe.asyncio, "wait_for", fake_wait_for)
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    state = handlers.client_states["c1"]
    assert ws.sent[-1]["reason"] == "error:timeout" and ws.sent[-1]["should_speak"] is False
    assert state["timeline"].current() is None and state["gate"].last_hash is None
    assert state["is_processing"] is False and not os.path.exists(observe_env.image_path)


# ── 양보(chat 도착, 스펙 §6-5) ────────────────────────────────────────────────

def test_cancelled_observe_sends_superseded_and_keeps_state(observe_env, monkeypatch):
    def fake(**kw):
        assert kw["cancel"] is not None
        raise handlers.observe.LLMCancelled()
    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id}, conn_key="c1:k")
    assert ws.sent == [{"op": "observe_result", "should_speak": False, "llm_response": None,
                        "reason": "superseded", "emotion": "Neutral", "audio_filename": None, "audio_url": None}]
    assert state["timeline"].current() is None and state["gate"].last_hash is None
    assert state["is_processing"] is False and not os.path.exists(observe_env.image_path)


def test_cancel_after_observe_updates_timeline_but_skips_speak(observe_env, monkeypatch):
    seen = []

    def observe():
        seen[-1]["cancel"].set()                     # 관찰 LLM 도중 chat 도착
        return _obs_json()
    _two_stage_llm(monkeypatch, observe=observe, seen=seen)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id, "process": "Code", "title": "a"}, conn_key="c1:k")
    assert [kw["inputType"] for kw in seen] == [OBSERVE]
    assert ws.sent[0]["reason"] == "superseded"
    assert state["timeline"].current() is not None and state["gate"].last_hash is not None
    assert state["speak_gate"].budget_remaining(GateConfig()) == 8


def test_cancel_during_speak_discards_utterance(observe_env, monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(handlers.observe, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    seen = []

    def speak():
        seen[-1]["cancel"].set()
        return '{"utterance": "말할래요"}'
    _two_stage_llm(monkeypatch, speak=speak, seen=seen)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id}, conn_key="c1:k")
    assert ws.sent[0]["reason"] == "superseded" and tts == []
    assert list(state["recent_utterances"]) == [] and state["speak_gate"].budget_remaining(GateConfig()) == 8
    assert state["timeline"].current() is not None


def test_speak_cancelled_exception_sends_superseded(observe_env, monkeypatch):
    def speak():
        raise handlers.observe.LLMCancelled()
    _two_stage_llm(monkeypatch, speak=speak)
    state = _fresh_state()
    handlers.client_states["c1"] = state
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id}, conn_key="c1:k")
    assert ws.sent[0]["reason"] == "superseded"
    assert state["timeline"].current() is not None and state["speak_gate"].budget_remaining(GateConfig()) == 8


def test_bg_session_registered_during_llm_and_released_after(observe_env, monkeypatch):
    seen = {}

    def fake(**kw):
        seen["active"] = bg_sessions.cancel("c1:k")
        raise handlers.observe.LLMCancelled()
    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake)
    _run(FakeWebSocket(), {"image_id": observe_env.image_id}, conn_key="c1:k")
    assert seen["active"] is True
    assert bg_sessions.cancel("c1:k") is False


# ── 기타 ──────────────────────────────────────────────────────────────────────

def test_tts_enabled_writes_audio_and_url(observe_env, monkeypatch, tmp_path):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(handlers.observe, "text_to_speech", lambda text, emo: b"RIFFfake")
    audio_dir = tmp_path / "audio"
    audio_dir.mkdir()
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(audio_dir))
    _two_stage_llm(monkeypatch, speak='{"utterance": "안녕!"}')
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    res = ws.sent[0]
    assert res["should_speak"] is True and res["audio_filename"] in res["audio_url"]
    assert (audio_dir / res["audio_filename"]).read_bytes() == b"RIFFfake"


def test_without_conn_key_still_works(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, speak='{"utterance": ""}')
    ws = FakeWebSocket()
    _run(ws, {"image_id": observe_env.image_id})
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "declined"


def test_state_created_for_legacy_state_dict(observe_env, monkeypatch):
    """gate·speak_gate·timeline 키가 없는 옛 상태 dict에도 세 객체를 붙여 동작한다. memo 키는 더 쓰지 않는다."""
    _two_stage_llm(monkeypatch)
    handlers.client_states["c1"] = {"memo": "", "recent_utterances": deque(maxlen=5), "is_processing": False}
    _run(FakeWebSocket(), {"image_id": observe_env.image_id})
    st = handlers.client_states["c1"]
    assert isinstance(st["gate"], ObserveGate) and isinstance(st["speak_gate"], SpeakGate)
    assert isinstance(st["timeline"], Timeline) and st["timeline"].current() is not None
    assert "memo" not in handlers.observe._get_state("c2")


def test_server_app_imports_like_production():
    """운영 기동(uvicorn Core.server.app:app, cwd=프로젝트 루트)과 동일한 방식으로 import돼야 한다."""
    project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    env = {k: v for k, v in os.environ.items() if k != "PYTHONPATH"}
    result = subprocess.run(
        [sys.executable, "-c", "import Core.server.app"],
        cwd=project_root, env=env, capture_output=True, text=True, timeout=180,
    )
    assert result.returncode == 0, f"운영 방식 import 실패:\n{result.stderr[-2000:]}"
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py -q`
Expected: 대부분 FAIL (`SpeakGate` 상태 키 없음, `OBSERVE_SPEAK` 미호출, reason 값 불일치)

- [ ] **Step 3: `handlers/observe.py` 재작성**

파일 전체를 아래로 교체한다.

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/observe.py
# WebSocket op "observe" — 프레임 게이트(프로세스 변경 → 동적 창 → dHash) → 관찰 호출(중립·LoRA 0)
# → 검증·구간 타임라인 → 새 구간이면 발화 게이트 → 발화 호출(페르소나) → TTS → observe_result.
# 스펙 2026-09-02(observe-gate) §3-4, 2026-09-08(observe-pipeline-v2) §3·§6-6.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import os
import re
import threading
import time
from collections import deque
from datetime import datetime

from fastapi import WebSocket

import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue, LLMCancelled
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.connection import client_states
from Core.server.frame_gate import compute_dhash
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded
from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate, SpeakGate
from Core.server.observe_timeline import (
    UNKNOWN, Observation, Timeline, normalize_observation, verify_observation,
)
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

_MAX_PROCESS_LEN = 100
_MAX_TITLE_LEN = 200
_LLM_TIMEOUT_SEC = 30.0


def _get_state(client_id: str) -> dict:
    """클라별 관찰 상태. 키가 없는 옛 dict(재접속 전 잔존·구 테스트)에는 게이트·타임라인을 붙인다.
    memo(구 롤링 서술)는 더 쓰지 않는다 — 타임라인이 대신한다(스펙 2026-09-08 §3)."""
    state = client_states.get(client_id)
    if state is None:
        state = {
            "recent_utterances": deque(maxlen=5),  # 최근 발화 (발화 호출에 assistant 턴으로 주입)
            "is_processing": False,
        }
        client_states[client_id] = state
    state.setdefault("gate", ObserveGate())          # 프레임 게이트·last_hash (연결 수명, 스펙 §5-3)
    state.setdefault("speak_gate", SpeakGate())      # 발화 예산
    state.setdefault("timeline", Timeline())         # 구간 타임라인
    state.setdefault("recent_utterances", deque(maxlen=5))
    return state


def _frame_meta(data: dict) -> FrameMeta:
    """클라가 붙인 활성 창 정보. 없거나 비면 '메타 없음' — 구 클라 호환(스펙 §4-2).
    창 제목에 줄바꿈이 들어가면 프롬프트 블록을 위조할 수 있으므로 공백을 한 칸으로 접는다."""
    process = re.sub(r"\s+", " ", str(data.get("process") or "")).strip()[:_MAX_PROCESS_LEN]
    title = re.sub(r"\s+", " ", str(data.get("title") or "")).strip()[:_MAX_TITLE_LEN]
    return FrameMeta(process=process, title=title)


def _log_gate(client_id: str, decision: Decision, meta: FrameMeta, speak_gate: SpeakGate,
              cfg: GateConfig, llm_ms=None, speak=None, reason=None) -> None:
    """틱 로그 한 줄(스펙 2026-09-02 §3-5) — 임계값·예산 튜닝 근거."""
    dist = "-" if decision.distance is None else decision.distance
    proc = meta.process or "-"
    llm = "-" if llm_ms is None else f"{llm_ms:.0f}ms"
    spk = "-" if speak is None else speak
    logger.info(f"👀 Observe gate[{client_id}]: {decision.action}/{decision.rule} dist={dist} "
                f"proc={proc} budget={speak_gate.budget_remaining(cfg)}/{cfg.speak_max_per_hour} "
                f"llm={llm} speak={spk} reason={reason or '-'}")


def _log_segment(client_id: str, is_new: bool, raw: Observation, verified: Observation, llm_ms: float) -> None:
    """관찰 결과 한 줄(스펙 2026-09-08 §4-5) — 왜 이렇게 판단했나(evidence는 DEBUG)."""
    logger.info(f"👀 Observe seg[{client_id}]: {'new' if is_new else 'cont'} act={verified.activity} "
                f"app={raw.app}/{verified.app} subj={verified.subject} conf={verified.confidence} "
                f"same={raw.same_as_previous} llm={llm_ms:.0f}ms")
    logger.debug(f"👀 Observe seg[{client_id}] evidence: {verified.evidence}")


async def _send_gated(websocket: WebSocket, reason: str) -> None:
    """no-op 결과(게이트 폐기·실패·이어짐·예산 없음·거부) — 클라의 관찰 잠금(_isObservingBusy)을 즉시 풀어 주기를 유지한다."""
    try:
        await websocket.send_json({
            "op": "observe_result", "should_speak": False, "llm_response": None,
            "reason": reason, "emotion": "Neutral",
            "audio_filename": None, "audio_url": None,
        })
    except Exception as e:
        logger.warning(f"⚠️ Observe: no-op 결과 전송 실패 ({e})")


def _parse_json_object(raw):
    """LLM 응답을 dict로. 실패하면 None(호출자가 error:json 처리)."""
    try:
        res = json.loads(raw)
    except (json.JSONDecodeError, TypeError):
        return None
    return res if isinstance(res, dict) else None


async def handle_observe(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
    current_image_id = data.get("image_id")
    if not current_image_id:
        return
    current_image_path = os.path.join(TEMP_IMAGE_PATH, current_image_id)
    if not os.path.exists(current_image_path):
        return

    state = _get_state(client_id)
    gate: ObserveGate = state["gate"]
    speak_gate: SpeakGate = state["speak_gate"]
    timeline: Timeline = state["timeline"]

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기(같은 client_id 중복 연결 방어).
    if state.get("is_processing"):
        cleanup_temp_images([current_image_path])
        return

    state["is_processing"] = True
    bg_turn = None
    cancel_ev = threading.Event()
    try:
        # [프레임 게이트] 프로세스 변경 → 동적 창 쿨다운 → dHash. PIL 디코드가 루프를 막지 않게 스레드에서.
        cfg = GateConfig.from_llm(server_config.LLM)
        meta = _frame_meta(data)
        try:
            decision = await asyncio.to_thread(
                gate.decide, cfg, meta, lambda: compute_dhash(current_image_path))
        except Exception as e:
            logger.warning(f"⚠️ Observe: 게이트 판정 실패 ({e})")
            await _send_gated(websocket, "error:gate")
            return
        if not decision.passed:
            _log_gate(client_id, decision, meta, speak_gate, cfg)
            await _send_gated(websocket, f"gated:{decision.rule}")
            return

        # 사용자 chat이 도착하면 리더가 bg_sessions.cancel로 이 턴을 끊는다(스펙 2026-09-02 §4-3).
        if conn_key:
            bg_turn, cancel_ev = bg_sessions.begin(conn_key)

        # [관찰 호출] 페르소나·히스토리 없음, LoRA 0(스펙 2026-09-08 §4)
        now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        window_block = ""
        if meta.present:
            window_block = f"[활성 창]\n{meta.process or '?'} — {meta.title or '(제목 없음)'}\n\n"
        observe_input = (
            f"{window_block}"
            f"[현재 시간]\n{now_str}\n\n"
            f"[직전 구간]\n{timeline.previous_line()}"
        )

        def run_observe():
            return generate_llm_response(
                user_input=observe_input, recent_conversation=[], inputType=InputTypeValue.OBSERVE,
                emotion="", image_paths=[current_image_path], cancel=cancel_ev)

        llm_started = time.perf_counter()
        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=_LLM_TIMEOUT_SEC)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: 관찰 LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            await _send_gated(websocket, "error:timeout")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 관찰 LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        llm_ms = (time.perf_counter() - llm_started) * 1000.0

        res = _parse_json_object(raw)
        if res is None:
            logger.warning(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
            await _send_gated(websocket, "error:json")
            return

        # [검증·타임라인] 관찰 호출이 성공했으므로 프레임 게이트와 타임라인을 확정한다(§5-2·§6-5).
        raw_obs = normalize_observation(res)
        verified = verify_observation(raw_obs, meta)
        gate.commit(cfg, meta, decision.current_hash, rule=decision.rule)
        is_new = timeline.apply(verified, meta)
        _log_segment(client_id, is_new, raw_obs, verified, llm_ms)

        if cancel_ev.is_set():
            # 관찰은 사실이라 반영했지만, 사용자가 이미 말을 건 상황이라 발화는 불필요(§6-5)
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 생략")
            await send_bg_superseded(websocket, "observe_result")
            return
        if not is_new:
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="continued")
            await _send_gated(websocket, "continued")
            return
        if verified.activity == UNKNOWN:
            # 판독 불가(전부 unknown)는 기록만 하고 말을 걸지 않는다 — 화면에 없는 것을 말하지 않는다(Task 3 리뷰 반영)
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="unknown")
            await _send_gated(websocket, "unknown")
            return
        if not speak_gate.allow(cfg):
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="gated:budget")
            await _send_gated(websocket, "gated:budget")
            return

        # [발화 호출] 페르소나·LoRA 유지, 텍스트 전용(§6-2·§6-3)
        prev_line, cur_line = timeline.speak_lines()
        speak_input = (
            f"[직전 활동]\n{prev_line}\n\n"
            f"[지금 활동]\n{cur_line}\n\n"
            f"[현재 시간]\n{now_str}"
        )
        history = [{"role": "assistant", "content": u} for u in state["recent_utterances"]]

        def run_speak():
            return generate_llm_response(
                user_input=speak_input, recent_conversation=history,
                inputType=InputTypeValue.OBSERVE_SPEAK, emotion="", image_paths=None, cancel=cancel_ev)

        speak_started = time.perf_counter()
        try:
            speak_raw = await asyncio.wait_for(asyncio.to_thread(run_speak), timeout=_LLM_TIMEOUT_SEC)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: 발화 LLM 타임아웃 (30초). 발화 생략, 예산 미차감.")
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="error:speak")
            await _send_gated(websocket, "error:speak")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        speak_ms = (time.perf_counter() - speak_started) * 1000.0
        if cancel_ev.is_set():
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 결과 폐기")
            await send_bg_superseded(websocket, "observe_result")
            return

        speak_res = _parse_json_object(speak_raw)
        if speak_res is None:
            logger.warning(f"⚠️ Observe: 발화 JSON 파싱 실패. 발화 생략. Raw: {str(speak_raw)[:80]}")
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="error:speak")
            await _send_gated(websocket, "error:speak")
            return
        utterance = str(speak_res.get("utterance") or "").strip()
        if not utterance:
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms + speak_ms, speak=False, reason="declined")
            await _send_gated(websocket, "declined")
            return

        # [뒤처리] 발화가 실제로 나간다 — 예산 차감 → 감정·TTS → 전송 → 최근 발화 → BackgroundEvent
        speak_gate.commit(cfg)
        _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms + speak_ms, speak=True, reason="spoken")

        def process_tts(text):
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', text)
            emo = analyze_emotion(text)
            wav_bytes = text_to_speech(tts_text, emo) if server_config.TTS.TTS_MODE != 0 else None
            return emo, wav_bytes

        emotion_res = "Neutral"
        audio_filename = None
        audio_url = None
        try:
            emo, wav_bytes = await asyncio.to_thread(process_tts, utterance)
            emotion_res = emo
            if wav_bytes is not None:
                audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
        except Exception as e:
            logger.warning(f"⚠️ Observe TTS Error: {e}")

        state["recent_utterances"].append(utterance)

        try:
            await websocket.send_json({
                "op": "observe_result",
                "should_speak": True,
                "llm_response": utterance,
                "reason": "spoken",
                "emotion": emotion_res,
                "audio_filename": audio_filename,
                "audio_url": audio_url,
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning("⚠️ Observe: 클라이언트가 결과 수신 전에 연결을 끊었습니다.")
            else:
                raise

        # 발화한 경우에만 백그라운드 이벤트로 기록
        await record_log(memory.BACKGROUND_EVENT_USER, utterance, emotion_res)

    except Exception as e:
        logger.exception(f"⚠️ Observe Error: {e}")
    finally:
        if bg_turn is not None:
            bg_sessions.end(conn_key, bg_turn)
        # 프레임 파일은 어떤 경로로든 이 틱이 끝나면 즉시 삭제한다 (과거 이미지 보관 없음)
        cleanup_temp_images([current_image_path])
        if client_id in client_states:
            client_states[client_id]["is_processing"] = False
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py tests/server/test_observe_gate.py tests/server/test_observe_timeline.py -q`
Expected: 전부 PASS

- [ ] **Step 4-b: 종단 간 테스트 두 파일의 가짜 LLM을 2단계로 바꾼다**

`tests/server/test_server_logging.py`의 `test_observe_speak_writes_background_event`·`test_observe_silent_writes_nothing`과 `tests/db/test_db_isolation.py`의 `test_handler_log_lands_in_isolated_db`는 `generate_llm_response`를 구 JSON(`observation/speak/utterance`) 한 번으로 흉내 낸다. 아래처럼 inputType으로 갈라 응답하게 바꾼다(발화 있음):
```python
    OBSERVE = handlers.observe.InputTypeValue.OBSERVE

    def fake_llm(**kw):
        if kw["inputType"] == OBSERVE:
            return json.dumps({"evidence": "e", "app": "Code", "activity": "coding", "subject": "x",
                               "confidence": "high", "same_as_previous": False})
        return json.dumps({"utterance": "그 코드 재밌어 보여요!"})
    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)
```
`test_observe_silent_writes_nothing`은 발화 응답을 `{"utterance": ""}`로 둔다(거부 → 로그 없음). 기대치(`rows`·`ws.sent[0]["op"]`)는 그대로.

Run: `venv/Scripts/python.exe -m pytest tests/server/test_server_logging.py tests/db/test_db_isolation.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 다른 곳에서 `"memo"`·`commit(..., spoke=` 를 참조하지 않는지 확인**

Run: `grep -rn "spoke=\|\[\"memo\"\]\|'memo'" Core tests --include=*.py`
Expected: 출력 없음 (있으면 해당 줄을 고친다)

- [ ] **Step 6: 서버 테스트 전체**

Run: `venv/Scripts/python.exe -m pytest tests -q -x`
Expected: 전부 PASS (기존 기준선 1881 + 신규)

- [ ] **Step 7: 커밋**

```bash
git add Core/server/handlers/observe.py tests/server/test_ws_observe.py tests/server/test_server_logging.py tests/db/test_db_isolation.py
git commit -m "feat(observe): 핸들러를 관찰→검증·타임라인→발화 게이트→발화 호출 흐름으로 재작성 (스펙 2026-09-08 §6-6)"
```

---

### Task 7: 실측 도구 `devtools/eval/observe_probe.py`

**Files:**
- Create: `devtools/eval/observe_probe.py`
- Test: `tests/test_observe_probe.py`

- [ ] **Step 1: 실패 테스트 작성**

`tests/test_observe_probe.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_observe_probe.py
# devtools/eval/observe_probe.py의 순수 부분 — 결과 한 줄 포맷과 API 키 추출.
# 실제 llama-server 호출은 수동 실행(스펙 2026-09-08 §9-2).
# ──────────────────────────────────────────────────────────────────────────────
from devtools.eval import observe_probe
from Core.server.observe_gate import FrameMeta


def test_format_row_shows_model_and_verified_app():
    res = {"evidence": "observe.py 탭", "app": "VS Code", "activity": "coding", "subject": "observe.py",
           "confidence": "high", "same_as_previous": False}
    row = observe_probe.format_row("shot1.png", 720, "lora0", res, FrameMeta("Code", "t"), 8.1, 1020)
    assert row == ("shot1.png h=720 lora0 8.1s tok=1020 | act=coding app=VS Code/Code subj=observe.py "
                   "conf=high same=False | ev=observe.py 탭")


def test_format_row_without_meta_keeps_model_app():
    res = {"evidence": "e", "app": "Notepad", "activity": "document", "subject": "memo", "confidence": "medium",
           "same_as_previous": True}
    row = observe_probe.format_row("s.png", 1080, "lora8", res, FrameMeta(), 10.0, 2140)
    assert "app=Notepad/Notepad" in row


def test_api_key_from_cmdline():
    line = r"C:\x\llama-server.exe -m a.gguf --port 3982 --api-key abc123 --jinja"
    assert observe_probe.api_key_from_cmdline(line) == "abc123"
    assert observe_probe.api_key_from_cmdline("llama-server.exe --port 3982") == ""
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_observe_probe.py -q`
Expected: ImportError

- [ ] **Step 3: 프로브 작성**

`devtools/eval/observe_probe.py`:
```python
"""리얼톡 관찰 호출 실측 도구(스펙 2026-09-08 §9-2).

현재 화면을 잡거나 스크린샷 폴더를 받아, 실제 관찰 프롬프트·스키마(Core.ai.llm_prompts)로
llama-server를 직접 부르고(LoRA 0), 서버 검증(Core.server.observe_timeline) 후 한 줄씩 출력한다.

사용법 (llama-server가 떠 있는 상태, OpenMascotAI_Server 루트에서):
    venv/Scripts/python.exe -m devtools.eval.observe_probe                      # 현재 화면 1장, 720
    venv/Scripts/python.exe -m devtools.eval.observe_probe --dir shots/         # 폴더의 png/jpg 전부
    venv/Scripts/python.exe -m devtools.eval.observe_probe --heights 720,1080 --compare-lora
    venv/Scripts/python.exe -m devtools.eval.observe_probe --process Code --title "observe.py"   # 메타 흉내
결과 JSON은 devtools/eval/results/observe_probe_<timestamp>.json 에 저장된다.

성공 기준: 서로 다른 활동 스크린샷 10장에서 activity 정확 9장 이상, 화면에 없는 대상을 subject로 내는
창작 0장. API 키는 llama-server 프로세스 명령줄(--api-key)에서 읽는다(pytest 수집 대상 아님 — 수동 스크립트).
"""
import argparse
import base64
import io
import json
import os
import re
import subprocess
import sys
import time
from datetime import datetime

import requests
from PIL import Image

from Core.ai.llm_prompts import OBSERVE_JSON_SCHEMA, _build_observe_messages
from Core.server.observe_gate import FrameMeta
from Core.server.observe_timeline import normalize_observation, verify_observation

PORT = 3982
RESULTS_DIR = os.path.join(os.path.dirname(__file__), "results")


def api_key_from_cmdline(cmdline: str) -> str:
    m = re.search(r"--api-key\s+(\S+)", cmdline or "")
    return m.group(1) if m else ""


def _api_key() -> str:
    out = subprocess.check_output(
        ["powershell", "-NoProfile", "-Command",
         f"Get-CimInstance Win32_Process | Where-Object {{ $_.CommandLine -like '*--port {PORT}*' }} "
         "| ForEach-Object { $_.CommandLine }"], text=True)
    return api_key_from_cmdline(out)


def _capture_screen(path: str) -> None:
    ps = r'''
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
$bmp.Save("%s", [System.Drawing.Imaging.ImageFormat]::Png)
''' % path.replace("\\", "\\\\")
    subprocess.check_call(["powershell", "-NoProfile", "-Command", ps])


def _jpeg_b64(img: Image.Image, height: int) -> str:
    w = round(img.width * height / img.height)
    buf = io.BytesIO()
    img.resize((w, height), Image.LANCZOS).convert("RGB").save(buf, "JPEG", quality=75)
    return base64.b64encode(buf.getvalue()).decode()


def _user_input(meta: FrameMeta, previous_line: str) -> str:
    window = f"[활성 창]\n{meta.process or '?'} — {meta.title or '(제목 없음)'}\n\n" if meta.present else ""
    return f"{window}[현재 시간]\n{datetime.now():%Y-%m-%d %H:%M:%S}\n\n[직전 구간]\n{previous_line}"


def call_observe(key: str, b64: str, meta: FrameMeta, lora_scale, previous_line="첫 관찰"):
    messages = _build_observe_messages(_user_input(meta, previous_line))
    messages[-1] = {"role": "user", "content": [
        {"type": "text", "text": messages[-1]["content"]},
        {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}},
    ]}
    body = {"messages": messages, "temperature": 0.3, "max_tokens": 400, "id_slot": 1,
            "json_schema": OBSERVE_JSON_SCHEMA, "chat_template_kwargs": {"enable_thinking": False}}
    if lora_scale is not None:
        body["lora"] = [{"id": 0, "scale": lora_scale}]
    t = time.perf_counter()
    r = requests.post(f"http://127.0.0.1:{PORT}/v1/chat/completions", json=body,
                      headers={"Authorization": f"Bearer {key}"}, timeout=180)
    dt = time.perf_counter() - t
    d = r.json()
    if "choices" not in d:
        raise RuntimeError(d)
    return json.loads(d["choices"][0]["message"]["content"]), dt, d.get("usage", {}).get("prompt_tokens")


def format_row(name: str, height: int, tag: str, res: dict, meta: FrameMeta, secs: float, tokens) -> str:
    raw = normalize_observation(res)
    v = verify_observation(raw, meta)
    return (f"{name} h={height} {tag} {secs:.1f}s tok={tokens} | act={v.activity} app={raw.app}/{v.app} "
            f"subj={v.subject} conf={v.confidence} same={raw.same_as_previous} | ev={v.evidence}")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dir", help="스크린샷 폴더(없으면 현재 화면 1장)")
    ap.add_argument("--heights", default="720", help="쉼표 구분 높이 목록")
    ap.add_argument("--compare-lora", action="store_true", help="LoRA 기본(8)과 0을 나란히")
    ap.add_argument("--process", default="", help="[활성 창] 프로세스명 흉내")
    ap.add_argument("--title", default="", help="[활성 창] 제목 흉내")
    args = ap.parse_args(argv)

    key = _api_key()
    meta = FrameMeta(args.process, args.title)
    if args.dir:
        files = sorted(os.path.join(args.dir, f) for f in os.listdir(args.dir)
                       if f.lower().endswith((".png", ".jpg", ".jpeg")))
    else:
        os.makedirs(RESULTS_DIR, exist_ok=True)
        shot = os.path.join(RESULTS_DIR, "observe_probe_screen.png")
        _capture_screen(shot)
        files = [shot]

    variants = [("lora0", 0.0)] + ([("lora8", None)] if args.compare_lora else [])
    rows = []
    for path in files:
        img = Image.open(path)
        for h in (int(x) for x in args.heights.split(",")):
            b64 = _jpeg_b64(img, h)
            for tag, scale in variants:
                res, secs, tokens = call_observe(key, b64, meta, scale)
                row = format_row(os.path.basename(path), h, tag, res, meta, secs, tokens)
                print(row)
                rows.append({"file": os.path.basename(path), "height": h, "lora": tag, "secs": secs,
                             "prompt_tokens": tokens, "raw": res, "row": row})

    os.makedirs(RESULTS_DIR, exist_ok=True)
    out = os.path.join(RESULTS_DIR, f"observe_probe_{datetime.now():%Y%m%d_%H%M%S}.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=2)
    print(f"\n저장: {out}")


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_observe_probe.py -q`
Expected: 3 passed

- [ ] **Step 5: 실서버 스모크(선택 — llama-server가 떠 있을 때만)**

Run: `venv/Scripts/python.exe -m devtools.eval.observe_probe --heights 720 --compare-lora --process Code --title "observe.py - OpenMascotAI"`
Expected: 두 줄(lora0·lora8) 출력, `act=coding`, `app=.../Code`, 결과 JSON 저장 경로 출력

- [ ] **Step 6: 커밋**

```bash
git add devtools/eval/observe_probe.py tests/test_observe_probe.py
git commit -m "feat(eval): 리얼톡 관찰 호출 실측 도구 observe_probe (스펙 2026-09-08 §9-2)"
```

---

### Task 8: 클라이언트 — 해상도 기본값 High, 설정 스키마 v4 승격, 가이드 한 줄

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs:96, 235, 318-328`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LegacyMigration.cs:112`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs:68-72`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs:35,42`, `CharactersSettingsTests.cs:13,36,54`, `LegacyMigrationTests.cs`

- [ ] **Step 1: 테스트 갱신·추가**

`AppSettingsTests.cs`: `Assert.AreEqual("Low", s.desktop.realTalkPixel);` → `"High"`, `Assert.AreEqual(3, s.version);` → `4`. 같은 클래스에 추가:
```csharp
        [Test]
        public void UpgradeSchema_V3ToV4_RaisesLowAndMediumRealTalkPixelToHigh_Once()
        {
            // 스펙 2026-09-08 §7: Low(180)·Medium(360)은 판독 불가 수준 — 한 번만 High로 올린다.
            var low = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"desktop\":{\"realTalkPixel\":\"Low\"}}");
            low.UpgradeSchema();
            Assert.AreEqual("High", low.desktop.realTalkPixel);
            Assert.AreEqual(4, low.version);

            var medium = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"desktop\":{\"realTalkPixel\":\"Medium\"}}");
            medium.UpgradeSchema();
            Assert.AreEqual("High", medium.desktop.realTalkPixel);

            var ultra = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"desktop\":{\"realTalkPixel\":\"Ultra\"}}");
            ultra.UpgradeSchema();
            Assert.AreEqual("Ultra", ultra.desktop.realTalkPixel);
        }

        [Test]
        public void UpgradeSchema_V4_RespectsUserChoiceOfLow()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"desktop\":{\"realTalkPixel\":\"Low\"}}");
            s.UpgradeSchema();
            Assert.AreEqual("Low", s.desktop.realTalkPixel);   // 이미 v4 — 사용자가 다시 내린 값은 존중
        }
```

`CharactersSettingsTests.cs`: `Assert.AreEqual(3, s.version);` 세 곳(13·36·54행)을 `4`로.

`LegacyMigrationTests.cs`: `Migrate_ReadsAllSections` 근처에 추가:
```csharp
        [Test]
        public void Migrate_RaisesLegacyLowRealTalkPixelToHigh()
        {
            var src = new FakePrefs();
            src.Data["RealTalkPixel"] = "Low";
            var m = LegacyMigration.Migrate(src);
            Assert.AreEqual("High", m.desktop.realTalkPixel);

            var src2 = new FakePrefs();
            src2.Data["RealTalkPixel"] = "Ultra";
            Assert.AreEqual("Ultra", LegacyMigration.Migrate(src2).desktop.realTalkPixel);
        }
```
(`FakePrefs`가 이 파일의 기존 가짜 PlayerPrefs 타입 이름과 다르면 그 이름을 쓴다 — `Migrate_ReadsAllSections`가 만드는 `src`와 같은 타입.)

- [ ] **Step 2: 구현**

`AppSettings.cs`:
- 96행: `public string realTalkPixel = "High";    // 구 RealTalkPixel — 스펙 2026-09-08 §7: Low·Medium은 판독 불가 수준`
- 235행: `public const int CurrentVersion = 4;`
- `UpgradeSchema` 주석에 `v3: 리얼톡 해상도 Low·Medium → High(한 번).` 를 덧붙이고, `if (version < 3) { ... version = 3; }` 뒤에 추가:
```csharp
            if (version < 4)
            {
                // 리얼톡 해상도(스펙 2026-09-08 §7·부록 A): Low(180)·Medium(360)은 글자를 읽지 못해 관찰이 창작 수준 —
                // 한 번만 High로 올린다. 이후 사용자가 다시 내리면 v4 상태라 존중된다.
                if (desktop.realTalkPixel == "Low" || desktop.realTalkPixel == "Medium")
                    desktop.realTalkPixel = "High";
                version = 4;
            }
```

`LegacyMigration.cs` 112행을:
```csharp
            // 레거시 사용자도 새 AppSettings(v4)로 오므로 UpgradeSchema를 거치지 않는다 — 여기서 직접 올린다(스펙 2026-09-08 §7).
            var px = src.GetString("RealTalkPixel", "High");
            s.desktop.realTalkPixel   = (px == "Low" || px == "Medium") ? "High" : px;
```

`GuideViewer.cs` "설정 창 개요" 본문 끝(`'취소' 또는 ✕는 저장 없이 닫습니다."` 뒤)에 한 줄 추가:
```csharp
             "하단 '확인'으로 저장하고, '취소' 또는 ✕는 저장 없이 닫습니다.\n" +
             "· 음성 > 리얼톡 해상도 — Low·Medium은 글자를 읽지 못해 판단이 부정확합니다. High 이상을 " +
             "권장합니다(기본 High)."),
```

- [ ] **Step 3: EditMode 테스트 실행**

Run (저장소 루트, 에디터가 프로젝트를 열고 있지 않을 때):
```
"C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath OpenMascotAI_Client -runTests -testPlatform EditMode -testResults OpenMascotAI_Client\Logs\editmode-observe-v2.xml -logFile OpenMascotAI_Client\Logs\editmode-observe-v2.log
```
Expected: 결과 XML에서 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`)만, 로그에 `error CS` 0. 확인:
```
grep -c "error CS" OpenMascotAI_Client/Logs/editmode-observe-v2.log
grep -o 'result="Failed"' OpenMascotAI_Client/Logs/editmode-observe-v2.xml | wc -l
grep -o 'fullname="[^"]*" [^>]*result="Failed"' OpenMascotAI_Client/Logs/editmode-observe-v2.xml
```

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LegacyMigration.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs
git commit -m "feat(client): 리얼톡 해상도 기본 High(720)·설정 v4 승격으로 Low/Medium 한 번 올리기·가이드 한 줄 (스펙 2026-09-08 §7)"
```

---

### Task 9: 마무리 — 전체 검증, 스펙 구현 메모, 메모리

**Files:**
- Modify: `docs/superpowers/specs/2026-09-08-observe-pipeline-v2-design.md` (머리에 구현 메모)

- [ ] **Step 1: 서버 테스트 전체**

Run: `venv/Scripts/python.exe -m pytest tests -q`
Expected: 전부 PASS. 통과 수를 기록한다.

- [ ] **Step 2: 실서버 스모크(llama-server가 떠 있을 때)**

Run: `venv/Scripts/python.exe -m devtools.eval.observe_probe --heights 720 --compare-lora`
Expected: lora0 행의 `act`가 현재 화면과 맞고 `subj`가 화면에 있는 것.

- [ ] **Step 3: 스펙 머리에 구현 메모 추가**

`docs/superpowers/specs/2026-09-08-observe-pipeline-v2-design.md` 제목 바로 아래에:
```markdown
> 구현 완료 <날짜> (커밋 <해시>, 서버 <N> tests, EditMode 기준선 유지). 계획과 다른 점: 마이그레이션은 플래그 대신
> 설정 스키마 v4 승격, `Segment.app` 필드 추가(구 클라 표시용). 남은 것 = §9-3 수동 체크리스트 6항목 실측.
```

- [ ] **Step 4: 커밋**

```bash
git add docs/superpowers/specs/2026-09-08-observe-pipeline-v2-design.md
git commit -m "docs(spec): 리얼톡 관찰 v2 구현 메모"
```

- [ ] **Step 5: 메모리 갱신**

`~/.claude/projects/.../memory/observe-pipeline-v2-2026-09-08.md`와 `MEMORY.md` 해당 줄에 "구현 완료(커밋·테스트 수)·남은 것 = §9-3 실측"을 반영한다.

---

## 자체 검토 메모

- 스펙 §3 네 단계 → Task 1(프레임/발화 게이트), 4·5(관찰 호출), 2·3(검증·타임라인), 6(발화·흐름). §4-5 seg 로그 → Task 6 `_log_segment`. §6-5 양보 세 경우 → Task 6 테스트 `test_cancelled_observe_*`, `test_cancel_after_observe_*`, `test_cancel_during_speak_*`, `test_speak_cancelled_exception_*`. §7 클라 → Task 8. §8 reason 표 → Task 6(`continued`·`gated:budget`·`error:speak`·`declined`·`spoken`). §9-2 도구 → Task 7. §9-4 → Task 8.
- `state["memo"]` 제거는 Task 6 `_get_state`와 `test_state_created_for_legacy_state_dict`가 보장한다.
- Task 3의 `Timeline.previous_line()`이 Task 6 관찰 입력에, `speak_lines()`가 발화 입력에 쓰인다. `format_segment` 출력 형식(`HH:MM~HH:MM · app · activity · subject`)은 Task 3·6·7 테스트가 같은 문자열을 기대한다.
- `_prepare_llm_payload`의 `lora_off`는 Task 5에서 정의되고 Task 6은 `generate_llm_response`를 통해서만 쓴다.
