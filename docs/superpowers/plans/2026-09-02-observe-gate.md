# 리얼톡 발화 예산·활성 창 메타데이터 게이트 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 화면 관찰(리얼톡)에 서버 측 발화 예산(쿨다운·시간당 상한)과 활성 창 메타데이터 게이트(프로세스 변경 강한 이벤트·동적 창 추론 쿨다운)를 넣고, 클라이언트가 활성 창 정보를 붙여 보내며 유휴 시 캡처를 멈추게 한다.

**Architecture:** 서버는 순수 파이썬 `ObserveGate`(`Core/server/observe_gate.py`)가 틱마다 예산 → 프로세스 변경 → 동적 창 쿨다운 → dHash 순으로 판정하고, `handlers/observe.py`가 판정 결과로 LLM 호출 여부를 정한 뒤 성공 시 `commit`한다. 설정 4개는 기존 관찰 설정처럼 DB 컬럼 → `server_config.LLM`으로 실린다. 클라이언트는 `ForegroundProbe`(P/Invoke)로 활성 창·유휴 초를 얻고, 순수 `ObserveSendPolicy`가 캡처 여부를 정하며, `observe` 패킷에 `process`·`title`을 실어 보낸다.

**Tech Stack:** Python 3.13 · FastAPI · asyncio · pytest / Unity 6000.3.5f2 · C# · NUnit EditMode · Win32 P/Invoke

**스펙:** `docs/superpowers/specs/2026-09-02-observe-gate-design.md`

**브랜치:** `feature/observe-gate` (Task 1에서 main 기반으로 생성)

**저장소 경로 약어**
- `SRV` = `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server`
- `CLI` = `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client`
- 서버 테스트: `cd SRV && venv/Scripts/python.exe -m pytest <경로> -q`
- Unity 배치(에디터가 프로젝트를 열고 있으면 실패, 동시 1개만):
  `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "CLI" -logFile <log> ...`
  - 컴파일만: `-quit` → 로그에서 `error CS` 0건 확인. 새 .cs 파일의 `.meta`는 이 실행이 생성하므로 함께 커밋한다.
  - EditMode: `-runTests -testPlatform EditMode -testResults <xml>` (**`-quit` 금지**) — 기준선: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 서드파티)만 허용
- 커밋 메시지 꼬리(모든 커밋 공통):
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
  ```

**스펙 대비 결정 3건(계획 시점):**
1. `ObserveGate.commit`은 동적 창 임계값이 필요하므로 `commit(cfg, meta, current_hash, spoke)`로 `cfg`를 첫 인자로 받는다(스펙 §3-1 시그니처에 `cfg` 추가).
2. 프로세스 변경 규칙은 **현재 프레임의 프로세스명과 직전 커밋된 프로세스명이 둘 다 비어 있지 않을 때만** 적용한다. 제목만 있고 프로세스명 조회가 실패한 프레임은 프로세스 변경으로 보지 않는다(스펙 §3-2 2의 "메타가 있고"를 프로세스명 기준으로 구체화).
3. `ObserveSendPolicy.ShouldCapture`는 유휴 초를 값이 아니라 `Func<double>`로 받는다. 싼 조건(리얼톡 OFF·채팅 중·간격 미경과)이 먼저 걸리면 P/Invoke를 부르지 않기 위해서다(스펙 §5-2의 시그니처를 이렇게 확정).

---

## 파일 구조

**서버 (SRV)**
- Create: `Core/server/observe_gate.py` — `GateConfig`·`FrameMeta`·`Decision`·`ObserveGate` (순수, I/O 없음)
- Create: `tests/server/test_observe_gate.py` — 게이트 규칙 단위 테스트
- Modify: `Core/runtime/server_config.py` — `LLM` 기본값 4개, `_positive_int`, `DB_TO_APPLY`, `_apply`, `snapshot`
- Modify: `Core/db/sql_schema.py` — 컬럼 4개 DDL
- Modify: `Core/db/sql_settings.py` — `SAVE_COLUMNS`에 4개
- Modify: `Core/server/handlers/observe.py` — 게이트 통합·메타 파싱·프롬프트 블록·틱 로그
- Modify: `Core/ai/llm_prompts.py` — 관찰 지침 1번 문장 추가
- Modify: `tests/runtime/test_server_config.py`, `tests/db/test_sql_register.py`, `tests/db/test_sql_filter.py`, `tests/server/test_ws_observe.py`, `tests/server/test_connection.py`, `tests/ai/test_llm_handler.py`

**클라이언트 (CLI)**
- Create: `Assets/Scripts/OpenMascotAI/Capture/Sampling/ObserveSendPolicy.cs` — 캡처 여부 순수 판정 (asmdef `OpenMascotAI.Capture.Sampling`)
- Create: `Assets/Tests/EditMode/Capture/ObserveSendPolicyTests.cs`
- Create: `Assets/Scripts/OpenMascotAI/Windows/ScreenMeta.cs` — 직렬화 구조체
- Create: `Assets/Scripts/OpenMascotAI/Windows/ForegroundProbe.cs` — 활성 창·유휴 P/Invoke
- Modify: `Assets/Scripts/OpenMascotAI/Windows/DesktopObserver.cs` — 유휴 정지·메타 수집·델리게이트
- Modify: `Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs` — `ObservePayload` 필드
- Modify: `Assets/Scripts/OpenMascotAI/Server/ServerClient.cs`, `ServerClient.Observe.cs` — 구독·페이로드

---

### Task 1: 브랜치 생성

- [x] **Step 1: main에서 feature 브랜치 생성**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI" && git checkout main && git pull --ff-only && git checkout -b feature/observe-gate && git status --short | head
```

Expected: 브랜치 `feature/observe-gate`, 추적 변경 없음(`error.png`는 기존 미추적 파일 — 건드리지 않는다).

---

### Task 2: 게이트 골격 — dHash 규칙과 commit (기존 동작 재현)

**Files:**
- Create: `SRV/Core/server/observe_gate.py`
- Test: `SRV/tests/server/test_observe_gate.py`

- [x] **Step 1: 실패 테스트 작성**

`SRV/tests/server/test_observe_gate.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_observe_gate.py
# ObserveGate 판정 규칙(스펙 2026-09-02 §3) — now_fn 주입으로 시간을 제어한다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate


class Clock:
    def __init__(self, t=1000.0):
        self.t = t

    def __call__(self):
        return self.t

    def advance(self, sec):
        self.t += sec


def _hash_fn(value, calls=None):
    """dHash 계산 콜러블 스텁 — 호출 횟수를 calls 리스트에 남긴다."""
    def fn():
        if calls is not None:
            calls.append(value)
        return value
    return fn


CFG = GateConfig(hash_threshold=10, speak_cooldown_sec=180, speak_max_per_hour=8,
                 dynamic_pass_count=3, dynamic_cooldown_sec=120)
NO_META = FrameMeta()


# ── dHash 규칙 (기존 동작 재현) ────────────────────────────────────────────────

def test_first_tick_passes_and_fills_current_hash():
    gate = ObserveGate(now_fn=Clock())
    d = gate.decide(CFG, NO_META, _hash_fn(0b1010))
    assert d.action == "pass" and d.rule == "pass"
    assert d.distance is None and d.current_hash == 0b1010


def test_similar_frame_dropped_by_hash_and_state_untouched():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, NO_META, 0, spoke=False)
    d = gate.decide(CFG, NO_META, _hash_fn(0b111))        # 거리 3 < 10
    assert d.action == "drop" and d.rule == "hash" and d.distance == 3
    assert gate.last_hash == 0                             # 폐기 프레임으로 기준을 갱신하지 않는다


def test_changed_frame_passes_with_distance():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, NO_META, 0, spoke=False)
    d = gate.decide(CFG, NO_META, _hash_fn((1 << 12) - 1))  # 거리 12 ≥ 10
    assert d.action == "pass" and d.rule == "pass" and d.distance == 12
    assert d.current_hash == (1 << 12) - 1


def test_commit_updates_last_hash():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, NO_META, 42, spoke=False)
    assert gate.last_hash == 42
```

- [x] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: `ModuleNotFoundError: No module named 'Core.server.observe_gate'`

- [x] **Step 3: 게이트 골격 구현**

`SRV/Core/server/observe_gate.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/observe_gate.py
# 화면 관찰 틱 게이트 — 발화 예산 → 프로세스 변경 → 동적 창 쿨다운 → dHash 순으로
# LLM 호출 여부를 정한다(스펙 2026-09-02 §3). 순수 파이썬: I/O·asyncio·PIL 의존 없음.
# 시간은 now_fn으로 주입한다(테스트). 단일 연결에서 직렬로 호출되므로 잠금은 두지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import time
from collections import OrderedDict, deque
from dataclasses import dataclass
from typing import Callable, Optional

from Core.server.frame_gate import hamming_distance

_MAX_WINDOW_KEYS = 50     # 창 키 표 상한 (LRU)
_HOUR_SEC = 3600.0


@dataclass(frozen=True)
class GateConfig:
    """틱마다 server_config.LLM에서 읽어 만든다 — 설정 핫 리로드가 다음 틱부터 반영된다."""
    hash_threshold: int = 10
    speak_cooldown_sec: float = 180.0
    speak_max_per_hour: int = 8
    dynamic_pass_count: int = 3
    dynamic_cooldown_sec: float = 120.0


@dataclass(frozen=True)
class FrameMeta:
    """클라가 프레임에 붙인 활성 창 정보. 둘 다 빈 문자열이면 '메타 없음'(구 클라·조회 실패)."""
    process: str = ""
    title: str = ""

    @property
    def present(self) -> bool:
        return bool(self.process or self.title)

    @property
    def key(self) -> Optional[str]:
        """창 키 = 프로세스|제목. 메타가 없으면 None."""
        return f"{self.process}|{self.title}" if self.present else None


@dataclass(frozen=True)
class Decision:
    action: str                          # "pass" | "drop"
    rule: str                            # "budget" | "process_change" | "dynamic_cooldown" | "hash" | "pass"
    distance: Optional[int] = None       # 직전 해시와 비교했을 때만
    current_hash: Optional[int] = None   # pass면 항상 채워진다(commit에 그대로 넘긴다)

    @property
    def passed(self) -> bool:
        return self.action == "pass"


class _WindowState:
    __slots__ = ("streak", "cooldown_until", "dynamic")

    def __init__(self):
        self.streak = 0              # 연속 통과 횟수 (dHash 폐기 시 0)
        self.cooldown_until = 0.0    # 동적 창 쿨다운 만료 시각
        self.dynamic = False         # 한 번 동적 창으로 판정되면 유지 (통과 1회마다 재쿨다운)


class ObserveGate:
    def __init__(self, now_fn: Callable[[], float] = time.monotonic):
        self._now = now_fn
        self.last_hash: Optional[int] = None       # 직전 '처리된' 프레임의 dHash
        self.last_process: Optional[str] = None    # 직전 '처리된' 프레임의 프로세스명
        self._speak_times: deque = deque()         # 최근 발화 시각 (1시간 슬라이딩)
        self._windows: "OrderedDict[str, _WindowState]" = OrderedDict()

    # ── 판정 ────────────────────────────────────────────────────────────────

    def decide(self, cfg: GateConfig, meta: FrameMeta, hash_fn: Callable[[], int]) -> Decision:
        current = hash_fn()
        if self.last_hash is None:
            return Decision("pass", "pass", current_hash=current)
        dist = hamming_distance(current, self.last_hash)
        if dist < cfg.hash_threshold:
            return Decision("drop", "hash", distance=dist, current_hash=current)
        return Decision("pass", "pass", distance=dist, current_hash=current)

    # ── 확정 (LLM 성공 시에만) ───────────────────────────────────────────────

    def commit(self, cfg: GateConfig, meta: FrameMeta, current_hash: int, spoke: bool) -> None:
        self.last_hash = current_hash
```

- [x] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: `4 passed`

- [x] **Step 5: 커밋**

```bash
cd SRV && git add Core/server/observe_gate.py tests/server/test_observe_gate.py && git commit -q -m "feat(server): ObserveGate 골격 — dHash 규칙·commit(기존 관찰 게이트 동작을 순수 클래스로)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 3: 발화 예산 규칙

**Files:**
- Modify: `SRV/Core/server/observe_gate.py`
- Test: `SRV/tests/server/test_observe_gate.py`

- [x] **Step 1: 실패 테스트 추가**

`SRV/tests/server/test_observe_gate.py` 끝에 추가:

```python
# ── 발화 예산 ──────────────────────────────────────────────────────────────────

def test_cooldown_after_speak_drops_without_hashing():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0, spoke=True)
    calls = []
    clock.advance(179)
    d = gate.decide(CFG, NO_META, _hash_fn(0xFFFF, calls))
    assert d.action == "drop" and d.rule == "budget"
    assert calls == []                                     # 예산 폐기는 PIL 디코드를 아낀다
    assert d.current_hash is None


def test_cooldown_expires_after_configured_seconds():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0, spoke=True)
    clock.advance(180)
    d = gate.decide(CFG, NO_META, _hash_fn(0xFFFF))
    assert d.action == "pass"


def test_speak_without_flag_does_not_start_cooldown():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, NO_META, 0, spoke=False)
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).rule == "pass"


def test_hourly_cap_blocks_ninth_speak_until_first_expires():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    for _ in range(8):
        gate.commit(CFG, NO_META, 0, spoke=True)
        clock.advance(200)                                 # 쿨다운(180)은 매번 지난다
    assert gate.budget_remaining(CFG) == 0
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).rule == "budget"
    # 첫 발화(t=1000)가 3600초 밖으로 나가는 순간 한 자리가 난다
    clock.t = 1000.0 + 3600.0
    assert gate.budget_remaining(CFG) == 1
    assert gate.decide(CFG, NO_META, _hash_fn(0xFFFF)).action == "pass"


def test_budget_remaining_counts_down():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    assert gate.budget_remaining(CFG) == 8
    gate.commit(CFG, NO_META, 0, spoke=True)
    assert gate.budget_remaining(CFG) == 7
```

- [x] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: 새 테스트 5건 FAIL (`AttributeError: 'ObserveGate' object has no attribute 'budget_remaining'` 또는 rule 불일치)

- [x] **Step 3: 예산 구현**

`SRV/Core/server/observe_gate.py`의 `ObserveGate`에 메서드를 추가하고 `decide`·`commit`을 바꾼다:

```python
    # ── 발화 예산 ────────────────────────────────────────────────────────────

    def _prune_speaks(self, now: float) -> None:
        while self._speak_times and now - self._speak_times[0] >= _HOUR_SEC:
            self._speak_times.popleft()

    def budget_remaining(self, cfg: GateConfig) -> int:
        """로그용: 이번 시간에 남은 발화 횟수."""
        self._prune_speaks(self._now())
        return max(0, cfg.speak_max_per_hour - len(self._speak_times))

    def _budget_exhausted(self, cfg: GateConfig, now: float) -> bool:
        self._prune_speaks(now)
        if self._speak_times and now - self._speak_times[-1] < cfg.speak_cooldown_sec:
            return True
        return len(self._speak_times) >= cfg.speak_max_per_hour

    # ── 판정 ────────────────────────────────────────────────────────────────

    def decide(self, cfg: GateConfig, meta: FrameMeta, hash_fn: Callable[[], int]) -> Decision:
        now = self._now()
        # 1. 발화 예산 소진 — 해시를 계산하지 않는다
        if self._budget_exhausted(cfg, now):
            return Decision("drop", "budget")
        # 4. dHash
        current = hash_fn()
        if self.last_hash is None:
            return Decision("pass", "pass", current_hash=current)
        dist = hamming_distance(current, self.last_hash)
        if dist < cfg.hash_threshold:
            return Decision("drop", "hash", distance=dist, current_hash=current)
        return Decision("pass", "pass", distance=dist, current_hash=current)

    # ── 확정 (LLM 성공 시에만) ───────────────────────────────────────────────

    def commit(self, cfg: GateConfig, meta: FrameMeta, current_hash: int, spoke: bool) -> None:
        now = self._now()
        self.last_hash = current_hash
        if spoke:
            self._speak_times.append(now)
```

- [x] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: `9 passed`

- [x] **Step 5: 커밋**

```bash
cd SRV && git add Core/server/observe_gate.py tests/server/test_observe_gate.py && git commit -q -m "feat(server): ObserveGate 발화 예산 — 쿨다운·시간당 상한, 소진 시 해시 계산 없이 폐기

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 4: 프로세스 변경·동적 창 규칙

**Files:**
- Modify: `SRV/Core/server/observe_gate.py`
- Test: `SRV/tests/server/test_observe_gate.py`

- [x] **Step 1: 실패 테스트 추가**

`SRV/tests/server/test_observe_gate.py` 끝에 추가:

```python
# ── 프로세스 변경 (강한 이벤트) ────────────────────────────────────────────────

CODE = FrameMeta("Code", "observe.py - OpenMascotAI")
CODE_OTHER_FILE = FrameMeta("Code", "chat.py - OpenMascotAI")
CHROME = FrameMeta("chrome", "YouTube - Chromium")


def test_process_change_passes_without_hash_compare():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, CODE, 0, spoke=False)
    d = gate.decide(CFG, CHROME, _hash_fn(0))               # 해시가 같아도 통과
    assert d.action == "pass" and d.rule == "process_change"
    assert d.distance is None and d.current_hash == 0       # 다음 틱 기준용 해시는 채운다


def test_process_compare_is_case_insensitive():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, FrameMeta("Chrome", "a"), 0, spoke=False)
    assert gate.decide(CFG, FrameMeta("chrome", "a"), _hash_fn(0)).rule == "hash"


def test_title_change_in_same_process_uses_hash():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, CODE, 0, spoke=False)
    assert gate.decide(CFG, CODE_OTHER_FILE, _hash_fn(0)).rule == "hash"


def test_process_rule_skipped_on_first_tick_and_without_meta():
    gate = ObserveGate(now_fn=Clock())
    assert gate.decide(CFG, CHROME, _hash_fn(0)).rule == "pass"    # last_process 없음
    gate.commit(CFG, NO_META, 0, spoke=False)                       # 메타 없는 커밋
    assert gate.last_process is None
    assert gate.decide(CFG, CHROME, _hash_fn(0)).rule == "hash"    # 여전히 비교 대상 없음


def test_empty_process_with_title_is_not_a_process_change():
    gate = ObserveGate(now_fn=Clock())
    gate.commit(CFG, CODE, 0, spoke=False)
    d = gate.decide(CFG, FrameMeta("", "some title"), _hash_fn(0))
    assert d.rule == "hash"
    gate.commit(CFG, FrameMeta("", "some title"), 0, spoke=False)
    assert gate.last_process == "Code"                              # 빈 프로세스명은 기준을 덮지 않는다


def test_budget_beats_process_change():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    gate.commit(CFG, CODE, 0, spoke=True)
    assert gate.decide(CFG, CHROME, _hash_fn(0xFFFF)).rule == "budget"


# ── 동적 창 추론 ──────────────────────────────────────────────────────────────

def _pass_ticks(gate, clock, meta, n, start_hash=0):
    """서로 충분히 다른 해시로 n번 통과·커밋한다."""
    h = start_hash
    for _ in range(n):
        h ^= (1 << 20) - 1                                   # 매번 20비트 뒤집기 → 거리 20
        d = gate.decide(CFG, meta, _hash_fn(h))
        assert d.action == "pass", d
        gate.commit(CFG, meta, d.current_hash, spoke=False)
        clock.advance(5)


def test_three_consecutive_passes_mark_window_dynamic_and_cool_down():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)
    calls = []
    d = gate.decide(CFG, CHROME, _hash_fn(0xABCD, calls))
    assert d.action == "drop" and d.rule == "dynamic_cooldown"
    assert calls == []                                       # 쿨다운 폐기도 해시를 계산하지 않는다


def test_dynamic_window_recools_after_every_single_pass():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)                      # 동적 창 판정 + 쿨다운 120s
    clock.advance(120)
    d = gate.decide(CFG, CHROME, _hash_fn(0xF0F0F0))         # 만료 후 1회 통과
    assert d.action == "pass"
    gate.commit(CFG, CHROME, d.current_hash, spoke=False)
    clock.advance(5)
    assert gate.decide(CFG, CHROME, _hash_fn(0x0F0F0F)).rule == "dynamic_cooldown"


def test_hash_drop_resets_streak_but_keeps_dynamic_flag():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 2)                      # streak 2
    assert gate.decide(CFG, CHROME, _hash_fn(gate.last_hash)).rule == "hash"   # streak 0
    _pass_ticks(gate, clock, CHROME, 2)                      # 다시 2 — 아직 동적 아님
    d = gate.decide(CFG, CHROME, _hash_fn(0xFFFF00))         # 직전 0과 거리 16
    assert d.action == "pass"
    # 동적 판정 후에는 hash 폐기가 있어도 플래그가 남아 다음 통과 1회에 재쿨다운
    gate.commit(CFG, CHROME, d.current_hash, spoke=False)    # streak 3 → dynamic
    clock.advance(120)
    assert gate.decide(CFG, CHROME, _hash_fn(gate.last_hash)).rule == "hash"
    d2 = gate.decide(CFG, CHROME, _hash_fn(0x0000FF))        # 0xFFFF00과 거리 24
    gate.commit(CFG, CHROME, d2.current_hash, spoke=False)
    clock.advance(5)
    assert gate.decide(CFG, CHROME, _hash_fn(0x111111)).rule == "dynamic_cooldown"


def test_different_title_is_a_separate_window_key():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)
    other = FrameMeta("chrome", "다른 영상 - Chromium")
    assert gate.decide(CFG, other, _hash_fn(0xFF00FF00)).action == "pass"   # 직전 0xFFFFF와 거리 20


def test_process_change_overrides_dynamic_cooldown():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, CHROME, 3)
    d = gate.decide(CFG, CODE, _hash_fn(0))
    assert d.rule == "process_change"
    gate.commit(CFG, CODE, 0, spoke=False)
    clock.advance(5)
    # 영상 창으로 되돌아오면 프로세스 변경으로 한 번은 통과한다 (창 키 쿨다운은 그 뒤 다시 적용)
    assert gate.decide(CFG, CHROME, _hash_fn(0)).rule == "process_change"


def test_window_table_is_capped_at_50_keys():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    for i in range(60):
        meta = FrameMeta("app", f"title {i}")
        d = gate.decide(CFG, meta, _hash_fn(0xFFFFFF if i % 2 else 0))   # 매번 거리 24 → 전부 통과
        assert d.action == "pass"
        gate.commit(CFG, meta, d.current_hash, spoke=False)
    assert len(gate._windows) == 50
    assert "app|title 0" not in gate._windows and "app|title 59" in gate._windows


def test_without_meta_only_budget_and_hash_apply():
    clock = Clock()
    gate = ObserveGate(now_fn=clock)
    _pass_ticks(gate, clock, NO_META, 5)                     # 동적 창 판정 없음
    assert gate.decide(CFG, NO_META, _hash_fn(0)).action == "pass"          # 직전 0xFFFFF와 거리 20
    assert gate._windows == {}
```

- [x] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: 새 테스트 대부분 FAIL (`process_change`·`dynamic_cooldown` rule이 나오지 않음, `_windows` 속성 없음)

- [x] **Step 3: 규칙 구현**

`SRV/Core/server/observe_gate.py`의 `decide`·`commit`을 아래로 교체하고 `_window` 헬퍼를 추가한다:

```python
    # ── 창 키 표 (LRU 50) ─────────────────────────────────────────────────────

    def _window(self, key: str) -> _WindowState:
        w = self._windows.get(key)
        if w is None:
            w = _WindowState()
            self._windows[key] = w
            while len(self._windows) > _MAX_WINDOW_KEYS:
                self._windows.popitem(last=False)
        else:
            self._windows.move_to_end(key)
        return w

    def _is_process_change(self, meta: FrameMeta) -> bool:
        """현재·직전 프로세스명이 둘 다 있고 서로 다를 때만(대소문자 무시)."""
        if not meta.process or not self.last_process:
            return False
        return meta.process.lower() != self.last_process.lower()

    # ── 판정 ────────────────────────────────────────────────────────────────

    def decide(self, cfg: GateConfig, meta: FrameMeta, hash_fn: Callable[[], int]) -> Decision:
        now = self._now()
        # 1. 발화 예산 소진 — 해시를 계산하지 않는다
        if self._budget_exhausted(cfg, now):
            return Decision("drop", "budget")
        # 2. 프로세스 변경 — 강한 이벤트, dHash 비교 없이 통과(다음 틱 기준용 해시는 채운다)
        if self._is_process_change(meta):
            return Decision("pass", "process_change", current_hash=hash_fn())
        # 3. 동적 창 쿨다운 — 해시를 계산하지 않는다
        key = meta.key
        if key is not None:
            w = self._windows.get(key)
            if w is not None and w.cooldown_until > now:
                return Decision("drop", "dynamic_cooldown")
        # 4. dHash
        current = hash_fn()
        if self.last_hash is None:
            return Decision("pass", "pass", current_hash=current)
        dist = hamming_distance(current, self.last_hash)
        if dist < cfg.hash_threshold:
            if key is not None and key in self._windows:
                self._windows[key].streak = 0
            return Decision("drop", "hash", distance=dist, current_hash=current)
        return Decision("pass", "pass", distance=dist, current_hash=current)

    # ── 확정 (LLM 성공 시에만) ───────────────────────────────────────────────

    def commit(self, cfg: GateConfig, meta: FrameMeta, current_hash: int, spoke: bool) -> None:
        now = self._now()
        self.last_hash = current_hash
        if meta.process:
            self.last_process = meta.process
        key = meta.key
        if key is not None:
            w = self._window(key)
            w.streak += 1
            threshold = 1 if w.dynamic else cfg.dynamic_pass_count
            if w.streak >= threshold:
                w.dynamic = True
                w.cooldown_until = now + cfg.dynamic_cooldown_sec
                w.streak = 0
        if spoke:
            self._speak_times.append(now)
```

- [x] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_observe_gate.py -q`
Expected: `22 passed`

- [x] **Step 5: 커밋**

```bash
cd SRV && git add Core/server/observe_gate.py tests/server/test_observe_gate.py && git commit -q -m "feat(server): ObserveGate 프로세스 변경 강한 이벤트·동적 창 추론(연속 통과 3회 → 창 쿨다운, LRU 50)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

- [x] **Step 6 (리뷰 반영, 2026-09-02 실행 중 추가):** 코드 리뷰 지적으로 후속 커밋에서 다음을 바꿨다 — `commit(..., rule: str = "pass")` 인자를 추가해 **dHash 통과(`rule == "pass"`)만** 동적 창 카운트에 넣는다(`process_change` 통과 제외), `FrameMeta.key`의 프로세스 세그먼트를 소문자로 정규화, LRU 갱신(`move_to_end`) 테스트·alt-tab 비동적 테스트·키 정규화 테스트 3건 추가(총 25건), `decide`/`commit` docstring. Task 7의 핸들러는 `gate.commit(cfg, meta, decision.current_hash, spoke=speak, rule=decision.rule)`로 부른다. 스펙 §3-1·§3-3·§8에 반영됨.

---

### Task 5: 설정 컬럼 4개 (DB → server_config)

**Files:**
- Modify: `SRV/Core/runtime/server_config.py`
- Modify: `SRV/Core/db/sql_schema.py`
- Modify: `SRV/Core/db/sql_settings.py`
- Modify: `SRV/Core/server/observe_gate.py` (`GateConfig.from_llm`)
- Test: `SRV/tests/runtime/test_server_config.py`, `SRV/tests/db/test_sql_register.py`, `SRV/tests/db/test_sql_filter.py`, `SRV/tests/server/test_observe_gate.py`

- [x] **Step 1: 실패 테스트 추가·수정**

`SRV/tests/runtime/test_server_config.py`:

(a) `test_reload_loads_unification_columns`의 `_seed_db(...)` 호출에 인자를 추가하고 단언을 붙인다:

```python
    _seed_db(tmp_path, monkeypatch,
             gpu_devices=json.dumps(devices),
             llama_host="127.0.0.9", llama_port=5001,
             tts_host="127.0.0.8", tts_port=5002,
             audio_server_host="127.0.0.7", audio_server_port=5003,
             main_server_host="127.0.0.6", main_server_port=5004,
             observe_hash_threshold=5, observe_temperature=0.15,
             observe_speak_cooldown_sec=60, observe_speak_max_per_hour=20,
             observe_dynamic_pass_count=5, observe_dynamic_cooldown_sec=30)
```
그리고 기존 `assert server_config.LLM.OBSERVE_TEMPERATURE == 0.15` 다음 줄에:
```python
    assert server_config.LLM.OBSERVE_SPEAK_COOLDOWN_SEC == 60
    assert server_config.LLM.OBSERVE_SPEAK_MAX_PER_HOUR == 20
    assert server_config.LLM.OBSERVE_DYNAMIC_PASS_COUNT == 5
    assert server_config.LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC == 30
```

(b) `_INT_KEYS`에 4개 키 추가:
```python
_INT_KEYS = frozenset({
    "CONTEXT", "CPU_THREADS", "GPU_LAYERS", "TTS_GPU_INDEX", "FILTER_GPU_INDEX",
    "LLAMA_PORT", "TTS_PORT", "AUDIO_SERVER_PORT", "MAIN_SERVER_PORT",
    "OBSERVE_HASH_THRESHOLD", "ASR_GPU_INDEX", "ASR_PORT",
    "OBSERVE_SPEAK_COOLDOWN_SEC", "OBSERVE_SPEAK_MAX_PER_HOUR",
    "OBSERVE_DYNAMIC_PASS_COUNT", "OBSERVE_DYNAMIC_COOLDOWN_SEC",
})
```

(c) 파일 끝에 0 이하 정규화 테스트:
```python
def test_observe_budget_settings_reject_non_positive(restore_config_after):
    """0 이하·비정수는 기본값으로 — speak_max_per_hour=0은 영구 침묵이라 허용하지 않는다(스펙 §4-1)."""
    server_config._apply({"OBSERVE_SPEAK_COOLDOWN_SEC": 0, "OBSERVE_SPEAK_MAX_PER_HOUR": -3,
                          "OBSERVE_DYNAMIC_PASS_COUNT": "abc", "OBSERVE_DYNAMIC_COOLDOWN_SEC": None})
    assert server_config.LLM.OBSERVE_SPEAK_COOLDOWN_SEC == 180
    assert server_config.LLM.OBSERVE_SPEAK_MAX_PER_HOUR == 8
    assert server_config.LLM.OBSERVE_DYNAMIC_PASS_COUNT == 3
    assert server_config.LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC == 120
```

`SRV/tests/db/test_sql_register.py`: `required` 집합의 `"observe_hash_threshold", "observe_temperature",` 줄 다음에 추가:
```python
        "observe_speak_cooldown_sec", "observe_speak_max_per_hour",
        "observe_dynamic_pass_count", "observe_dynamic_cooldown_sec",
```
그리고 `assert cols["observe_temperature"] == "REAL DEFAULT 0.3"` 다음에:
```python
    assert cols["observe_speak_cooldown_sec"] == "INTEGER DEFAULT 180"
    assert cols["observe_speak_max_per_hour"] == "INTEGER DEFAULT 8"
    assert cols["observe_dynamic_pass_count"] == "INTEGER DEFAULT 3"
    assert cols["observe_dynamic_cooldown_sec"] == "INTEGER DEFAULT 120"
```

`SRV/tests/db/test_sql_filter.py`: `monkeypatch.setattr(server_config.LLM, "OBSERVE_TEMPERATURE", 0.15)` 다음에:
```python
    monkeypatch.setattr(server_config.LLM, "OBSERVE_SPEAK_COOLDOWN_SEC", 60, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_SPEAK_MAX_PER_HOUR", 20, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_DYNAMIC_PASS_COUNT", 5, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_DYNAMIC_COOLDOWN_SEC", 30, raising=False)
```
그리고 `assert row["observe_temperature"] == 0.15` 다음에:
```python
    assert row["observe_speak_cooldown_sec"] == 60
    assert row["observe_speak_max_per_hour"] == 20
    assert row["observe_dynamic_pass_count"] == 5
    assert row["observe_dynamic_cooldown_sec"] == 30
```

`SRV/tests/server/test_observe_gate.py` 끝에:
```python
# ── server_config 배선 ────────────────────────────────────────────────────────

def test_gate_config_from_llm_reads_all_five_settings():
    from types import SimpleNamespace
    llm = SimpleNamespace(OBSERVE_HASH_THRESHOLD=7, OBSERVE_SPEAK_COOLDOWN_SEC=60,
                          OBSERVE_SPEAK_MAX_PER_HOUR=20, OBSERVE_DYNAMIC_PASS_COUNT=5,
                          OBSERVE_DYNAMIC_COOLDOWN_SEC=30)
    cfg = GateConfig.from_llm(llm)
    assert cfg == GateConfig(hash_threshold=7, speak_cooldown_sec=60.0, speak_max_per_hour=20,
                             dynamic_pass_count=5, dynamic_cooldown_sec=30.0)


def test_gate_config_from_llm_falls_back_to_defaults():
    from types import SimpleNamespace
    assert GateConfig.from_llm(SimpleNamespace()) == GateConfig()
```

- [x] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/runtime/test_server_config.py tests/db/test_sql_register.py tests/db/test_sql_filter.py tests/server/test_observe_gate.py -q`
Expected: 새 테스트·수정 테스트 FAIL (`no such column: observe_speak_cooldown_sec`, `AttributeError ... OBSERVE_SPEAK_COOLDOWN_SEC`, `from_llm` 없음). 3중 목록 가드(`test_sql_filter`의 SAVE_COLUMNS == DB_TO_APPLY)는 아직 양쪽 다 없어 통과 상태다.

- [x] **Step 3: 구현**

`SRV/Core/db/sql_schema.py` — `"observe_temperature": "REAL DEFAULT 0.3",` 다음 줄에:
```python
            # 관찰 발화 예산·동적 창 게이트 (2026-09-02 스펙 §4-1). DEFAULT = server_config 기본값
            "observe_speak_cooldown_sec": "INTEGER DEFAULT 180",
            "observe_speak_max_per_hour": "INTEGER DEFAULT 8",
            "observe_dynamic_pass_count": "INTEGER DEFAULT 3",
            "observe_dynamic_cooldown_sec": "INTEGER DEFAULT 120",
```

`SRV/Core/db/sql_settings.py` — `SAVE_COLUMNS`의 `"observe_hash_threshold", "observe_temperature",` 다음 줄에:
```python
    "observe_speak_cooldown_sec", "observe_speak_max_per_hour",
    "observe_dynamic_pass_count", "observe_dynamic_cooldown_sec",
```
**그리고 같은 파일 `save_command()`의 위치 기반 `values` 튜플**(실행 중 발견 2026-09-02: SQL은 `SAVE_COLUMNS`로 만들지만 바인딩 값은 손으로 쓴 튜플이라 컬럼만 늘리면 "Incorrect number of bindings" 오류)에 `OBSERVE_TEMPERATURE` 항목 바로 다음, `ASR_ENABLED` 앞에 같은 순서로:
```python
            int(server_config.LLM.OBSERVE_SPEAK_COOLDOWN_SEC),
            int(server_config.LLM.OBSERVE_SPEAK_MAX_PER_HOUR),
            int(server_config.LLM.OBSERVE_DYNAMIC_PASS_COUNT),
            int(server_config.LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC),
```

`SRV/Core/runtime/server_config.py`:

(a) `LLM` 클래스의 `OBSERVE_TEMPERATURE = 0.3` 줄 다음에:
```python
    # 관찰 발화 예산·동적 창 게이트 (스펙 2026-09-02 §4-1). 0 이하는 _apply가 기본값으로 되돌린다.
    OBSERVE_SPEAK_COOLDOWN_SEC = 180     # 발화 후 이 시간 동안은 LLM을 부르지 않는다
    OBSERVE_SPEAK_MAX_PER_HOUR = 8       # 최근 1시간 발화 상한
    OBSERVE_DYNAMIC_PASS_COUNT = 3       # 같은 창이 이 횟수 연속 통과하면 동적 창(영상·게임)
    OBSERVE_DYNAMIC_COOLDOWN_SEC = 120   # 동적 창 통과 뒤 창 단위 쿨다운
```

(b) `DB_TO_APPLY`의 `"observe_temperature": "OBSERVE_TEMPERATURE",` 다음에:
```python
    "observe_speak_cooldown_sec": "OBSERVE_SPEAK_COOLDOWN_SEC",
    "observe_speak_max_per_hour": "OBSERVE_SPEAK_MAX_PER_HOUR",
    "observe_dynamic_pass_count": "OBSERVE_DYNAMIC_PASS_COUNT",
    "observe_dynamic_cooldown_sec": "OBSERVE_DYNAMIC_COOLDOWN_SEC",
```

(c) `_as_flag` 정의 바로 앞에 헬퍼 추가:
```python
def _positive_int(value, default: int) -> int:
    """양의 정수 설정 정규화 — None·비정수·0 이하는 기본값."""
    try:
        v = int(value)
    except (TypeError, ValueError):
        return default
    return v if v > 0 else default
```

(d) `_apply`의 `LLM.OBSERVE_TEMPERATURE = float(...)` 다음에:
```python
    LLM.OBSERVE_SPEAK_COOLDOWN_SEC = _positive_int(data.get("OBSERVE_SPEAK_COOLDOWN_SEC"), 180)
    LLM.OBSERVE_SPEAK_MAX_PER_HOUR = _positive_int(data.get("OBSERVE_SPEAK_MAX_PER_HOUR"), 8)
    LLM.OBSERVE_DYNAMIC_PASS_COUNT = _positive_int(data.get("OBSERVE_DYNAMIC_PASS_COUNT"), 3)
    LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC = _positive_int(data.get("OBSERVE_DYNAMIC_COOLDOWN_SEC"), 120)
```

(e) `snapshot()`의 `"OBSERVE_TEMPERATURE": LLM.OBSERVE_TEMPERATURE,` 다음에:
```python
        "OBSERVE_SPEAK_COOLDOWN_SEC": LLM.OBSERVE_SPEAK_COOLDOWN_SEC,
        "OBSERVE_SPEAK_MAX_PER_HOUR": LLM.OBSERVE_SPEAK_MAX_PER_HOUR,
        "OBSERVE_DYNAMIC_PASS_COUNT": LLM.OBSERVE_DYNAMIC_PASS_COUNT,
        "OBSERVE_DYNAMIC_COOLDOWN_SEC": LLM.OBSERVE_DYNAMIC_COOLDOWN_SEC,
```

`SRV/Core/server/observe_gate.py` — `GateConfig`에 클래스메서드 추가:
```python
    @classmethod
    def from_llm(cls, llm) -> "GateConfig":
        """server_config.LLM(또는 같은 속성을 가진 객체)에서 읽는다. 없는 속성은 기본값."""
        d = cls()
        return cls(
            hash_threshold=int(getattr(llm, "OBSERVE_HASH_THRESHOLD", d.hash_threshold)),
            speak_cooldown_sec=float(getattr(llm, "OBSERVE_SPEAK_COOLDOWN_SEC", d.speak_cooldown_sec)),
            speak_max_per_hour=int(getattr(llm, "OBSERVE_SPEAK_MAX_PER_HOUR", d.speak_max_per_hour)),
            dynamic_pass_count=int(getattr(llm, "OBSERVE_DYNAMIC_PASS_COUNT", d.dynamic_pass_count)),
            dynamic_cooldown_sec=float(getattr(llm, "OBSERVE_DYNAMIC_COOLDOWN_SEC", d.dynamic_cooldown_sec)),
        )
```

- [x] **Step 4: 통과 확인 (설정 관련 전체)**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/runtime tests/db tests/manager tests/ai/test_asr_config.py tests/server/test_observe_gate.py -q`
Expected: 전부 PASS (3중 목록 가드·스냅샷 라운드트립·config_service 매핑 테스트 포함)

- [x] **Step 5: 커밋**

```bash
cd SRV && git add Core/runtime/server_config.py Core/db/sql_schema.py Core/db/sql_settings.py Core/server/observe_gate.py tests/runtime/test_server_config.py tests/db/test_sql_register.py tests/db/test_sql_filter.py tests/server/test_observe_gate.py && git commit -q -m "feat(server): 관찰 발화 예산·동적 창 설정 4컬럼(DB→server_config, 0 이하는 기본값)·GateConfig.from_llm

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 6: 관찰 지침 문장 추가 (llm_prompts)

**Files:**
- Modify: `SRV/Core/ai/llm_prompts.py:106-120`
- Test: `SRV/tests/ai/test_llm_handler.py`

- [x] **Step 1: 실패 테스트 추가**

`SRV/tests/ai/test_llm_handler.py`의 `test_build_observe_messages_without_history` 다음에:

```python
def test_build_observe_messages_tells_model_to_trust_active_window(monkeypatch):
    """[활성 창]은 시스템이 확인한 사실 — 프로그램 이름은 그것을 따르라는 지침(스펙 2026-09-02 §4-3)."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    msgs = llm_prompts._build_observe_messages("본문", None)
    system = msgs[0]["content"]
    assert "[활성 창]이 주어지면" in system
    assert "프로그램 이름은 이를 따르고" in system
```

(파일 상단에 `server_config`·`llm_prompts` import가 이미 있는지 확인하고, 없으면 기존 테스트가 쓰는 import 형태를 그대로 따른다.)

- [x] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/ai/test_llm_handler.py -k active_window -q`
Expected: `1 failed` (AssertionError)

- [x] **Step 3: 지침 문장 추가**

`SRV/Core/ai/llm_prompts.py`의 `observe_instruction` 1번 항목 끝, 즉
```python
        "(예: '코드 편집기와 터미널 로그가 보임') 적으십시오.\n"
```
를 다음으로 교체:
```python
        "(예: '코드 편집기와 터미널 로그가 보임') 적으십시오. "
        "[활성 창]이 주어지면 그것은 시스템이 확인한 사실이므로 프로그램 이름은 이를 따르고, "
        "화면 내용은 보이는 대로만 서술하십시오.\n"
```

- [x] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/ai/test_llm_handler.py -q`
Expected: 전부 PASS

- [x] **Step 5: 커밋**

```bash
cd SRV && git add Core/ai/llm_prompts.py tests/ai/test_llm_handler.py && git commit -q -m "feat(server): 관찰 지침에 [활성 창] 신뢰 문장 추가

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 7: 핸들러 통합 — 게이트·메타·프롬프트 블록·틱 로그

**Files:**
- Modify: `SRV/Core/server/handlers/observe.py`
- Modify: `SRV/tests/server/test_ws_observe.py`
- Modify: `SRV/tests/server/test_connection.py`

- [x] **Step 1: 기존 테스트를 게이트 상태로 옮기고 새 테스트 추가**

`SRV/tests/server/test_ws_observe.py`:

(a) import에 추가:
```python
import logging

from Core.server.observe_gate import FrameMeta, GateConfig, ObserveGate
```

(b) `_fresh_state`를 교체:
```python
def _fresh_state(last_hash=None, **overrides):
    gate = ObserveGate()
    gate.last_hash = last_hash
    state = {
        "memo": "",
        "recent_utterances": deque(maxlen=5),
        "is_processing": False,
        "gate": gate,
    }
    state.update(overrides)
    return state
```

(c) 기존 단언 4곳을 바꾼다:
- `test_speak_true_sends_result_and_updates_state`: `assert state["last_hash"] is not None` → `assert state["gate"].last_hash is not None`
- `test_invalid_json_ignores_tick_and_keeps_state`: `assert state["last_hash"] is None` → `assert state["gate"].last_hash is None`
- `test_llm_timeout_leaves_state_untouched`: 같은 치환
- `test_cancelled_llm_sends_superseded_and_keeps_state`: `state["last_hash"] is None` → `state["gate"].last_hash is None`

(d) 파일 끝(`test_server_app_imports_like_production` 앞)에 새 테스트:

```python
# ── 발화 예산·메타데이터 게이트 (스펙 2026-09-02) ──────────────────────────────

def _quiet_llm(monkeypatch, seen=None):
    def fake(**kw):
        if seen is not None:
            seen.append(kw)
        return json.dumps({"observation": "화면", "speak": False})
    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake)


def test_budget_exhausted_skips_llm_and_deletes_file(observe_env, monkeypatch, caplog):
    """방금 발화했으면(쿨다운) LLM을 부르지 않고 파일만 지운다 — 응답 프레임도 없다."""
    called = []
    _quiet_llm(monkeypatch, called)
    state = _fresh_state()
    state["gate"].commit(GateConfig(), FrameMeta(), 123, spoke=True)
    handlers.client_states["c1"] = state

    caplog.set_level(logging.INFO, logger="server.handlers")
    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert called == [] and ws.sent == []
    assert not os.path.exists(observe_env.image_path)
    assert "Observe gate[c1]: drop/budget" in caplog.text
    assert state["gate"].last_hash == 123                  # 상태 불변


def test_window_meta_goes_into_prompt_and_gate(observe_env, monkeypatch):
    seen = []
    _quiet_llm(monkeypatch, seen)
    handlers.client_states["c1"] = _fresh_state()

    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {
        "image_id": observe_env.image_id,
        "process": "Code", "title": "observe.py - OpenMascotAI",
    }))

    assert "[활성 창]\nCode — observe.py - OpenMascotAI\n" in seen[0]["user_input"]
    assert seen[0]["user_input"].index("[활성 창]") < seen[0]["user_input"].index("[현재 시간]")
    assert handlers.client_states["c1"]["gate"].last_process == "Code"


def test_missing_meta_omits_window_block(observe_env, monkeypatch):
    seen = []
    _quiet_llm(monkeypatch, seen)
    handlers.client_states["c1"] = _fresh_state()
    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {"image_id": observe_env.image_id}))
    assert "[활성 창]" not in seen[0]["user_input"]
    assert handlers.client_states["c1"]["gate"].last_process is None


def test_title_is_truncated_to_200_chars(observe_env, monkeypatch):
    seen = []
    _quiet_llm(monkeypatch, seen)
    handlers.client_states["c1"] = _fresh_state()
    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {
        "image_id": observe_env.image_id, "process": "x", "title": "가" * 500,
    }))
    assert "가" * 200 + "\n" in seen[0]["user_input"]
    assert "가" * 201 not in seen[0]["user_input"]


def test_process_change_bypasses_hash_gate(observe_env, monkeypatch):
    """직전 처리 프레임과 해시가 같아도 프로세스가 바뀌면 LLM에 간다."""
    seen = []
    _quiet_llm(monkeypatch, seen)
    state = _fresh_state(last_hash=compute_dhash(observe_env.image_path))
    state["gate"].last_process = "Code"
    handlers.client_states["c1"] = state
    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {
        "image_id": observe_env.image_id, "process": "chrome", "title": "YouTube",
    }))
    assert len(seen) == 1
    assert state["gate"].last_process == "chrome"


def test_speak_true_records_budget_and_next_tick_is_budget_drop(observe_env, monkeypatch, caplog):
    def fake(**kw):
        return json.dumps({"observation": "x", "speak": True, "utterance": "안녕!"})
    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake)
    handlers.client_states["c1"] = _fresh_state()
    caplog.set_level(logging.INFO, logger="server.handlers")

    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {"image_id": observe_env.image_id}))
    assert "Observe gate[c1]: pass/pass" in caplog.text and "budget=7/8" in caplog.text
    assert "speak=True" in caplog.text

    # 같은 client_id의 다음 틱(재접속 뒤라도 client_states는 이어진다) — 쿨다운 폐기
    Image.new("RGB", (320, 200), (0, 0, 0)).save(observe_env.image_path, "JPEG")
    caplog.clear()
    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {"image_id": observe_env.image_id}))
    assert "drop/budget" in caplog.text


def test_gate_created_for_legacy_state_dict(observe_env, monkeypatch):
    """gate 키가 없는 옛 상태 dict(재접속 전 잔존·구 테스트)에도 게이트를 붙여 동작한다."""
    _quiet_llm(monkeypatch)
    handlers.client_states["c1"] = {"memo": "", "recent_utterances": deque(maxlen=5), "is_processing": False}
    asyncio.run(handlers.handle_observe(FakeWebSocket(), "c1", {"image_id": observe_env.image_id}))
    assert isinstance(handlers.client_states["c1"]["gate"], ObserveGate)
    assert handlers.client_states["c1"]["gate"].last_hash is not None
```

`SRV/tests/server/test_connection.py`의 `test_reconnect_closes_old_socket_and_keeps_client_state`에서 `client_states["c1"] = {"memo": "기존 관찰 메모"}`를 다음으로 바꾸고 단언을 추가:
```python
    gate = object()                                          # 게이트 인스턴스 동일성만 본다
    client_states["c1"] = {"memo": "기존 관찰 메모", "gate": gate}
```
기존 `assert client_states["c1"]["memo"] == "기존 관찰 메모"` 다음에:
```python
    assert client_states["c1"]["gate"] is gate                # 발화 예산·동적 창 표도 잇는다
```

- [x] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py tests/server/test_connection.py -q`
Expected: 기존 테스트 다수 FAIL(`KeyError: 'last_hash'` — 핸들러가 아직 `state["last_hash"]`를 읽음), 새 테스트 FAIL. `test_connection` 수정분은 PASS(dict 보존은 기존 동작).

- [x] **Step 3: 핸들러 교체**

`SRV/Core/server/handlers/observe.py` 전체를 아래로 교체한다:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/observe.py
# WebSocket op "observe" — ObserveGate(발화 예산 → 프로세스 변경 → 동적 창 → dHash) →
# 관찰 LLM 호출 → 발화/TTS → observe_result. 스펙 2026-09-02(observe-gate) §3-4.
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

import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue, LLMCancelled
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.connection import client_states
from Core.server.frame_gate import compute_dhash
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded
from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

_MAX_PROCESS_LEN = 100
_MAX_TITLE_LEN = 200


def _get_state(client_id: str) -> dict:
    """클라별 관찰 상태. gate 키가 없는 옛 dict(재접속 전 잔존·구 테스트)에는 게이트를 붙인다."""
    state = client_states.get(client_id)
    if state is None:
        state = {
            "memo": "",                           # 롤링 관찰 메모 (모델이 매 호출 갱신)
            "recent_utterances": deque(maxlen=5), # 최근 발화 (assistant 턴으로 주입)
            "is_processing": False,
            "gate": ObserveGate(),                # 발화 예산·동적 창·last_hash (재접속 시 유지)
        }
        client_states[client_id] = state
    if "gate" not in state:
        state["gate"] = ObserveGate()
    return state


def _frame_meta(data: dict) -> FrameMeta:
    """클라가 붙인 활성 창 정보. 없거나 비면 '메타 없음' — 구 클라 호환(스펙 §4-2)."""
    process = str(data.get("process") or "")[:_MAX_PROCESS_LEN]
    title = str(data.get("title") or "")[:_MAX_TITLE_LEN]
    return FrameMeta(process=process, title=title)


def _log_gate(client_id: str, decision: Decision, meta: FrameMeta, gate: ObserveGate,
              cfg: GateConfig, llm_ms=None, speak=None) -> None:
    """틱 로그 한 줄(스펙 §3-5) — 임계값·예산 튜닝 근거."""
    dist = "-" if decision.distance is None else decision.distance
    proc = meta.process or "-"
    llm = "-" if llm_ms is None else f"{llm_ms:.0f}ms"
    spk = "-" if speak is None else speak
    logger.info(f"👀 Observe gate[{client_id}]: {decision.action}/{decision.rule} dist={dist} "
                f"proc={proc} budget={gate.budget_remaining(cfg)}/{cfg.speak_max_per_hour} "
                f"llm={llm} speak={spk}")


async def handle_observe(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
    current_image_id = data.get("image_id")
    if not current_image_id:
        return
    current_image_path = os.path.join(TEMP_IMAGE_PATH, current_image_id)
    if not os.path.exists(current_image_path):
        return

    state = _get_state(client_id)
    gate: ObserveGate = state["gate"]

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기.
    # 단일 연결에서는 수신 루프가 핸들러를 await하므로 이 분기는 사실상 도달 불가.
    # 같은 client_id로 중복 연결(재접속 레이스)이 생기는 경우를 방어한다.
    if state.get("is_processing"):
        cleanup_temp_images([current_image_path])
        return

    # [Gate 1~4] 발화 예산 → 프로세스 변경 → 동적 창 쿨다운 → dHash (Core/server/observe_gate).
    # PIL 디코드가 이벤트 루프를 막지 않도록 판정 전체를 스레드에서 돌린다.
    cfg = GateConfig.from_llm(server_config.LLM)
    meta = _frame_meta(data)
    try:
        decision = await asyncio.to_thread(
            gate.decide, cfg, meta, lambda: compute_dhash(current_image_path))
    except Exception as e:
        logger.warning(f"⚠️ Observe: dHash 계산 실패 ({e})")
        cleanup_temp_images([current_image_path])
        return
    if not decision.passed:
        _log_gate(client_id, decision, meta, gate, cfg)
        cleanup_temp_images([current_image_path])
        return

    state["is_processing"] = True
    # 사용자 chat이 도착하면 리더가 bg_sessions.cancel로 이 턴을 끊는다(스펙 §4-3).
    # conn_key가 없으면(구 호출부·단위 테스트) 레지스트리 없이 로컬 이벤트만 쓴다.
    bg_turn = None
    cancel_ev = threading.Event()
    if conn_key:
        bg_turn, cancel_ev = bg_sessions.begin(conn_key)
    try:
        memo = state["memo"] or "아직 관찰 기록이 없습니다. 이번이 첫 관찰입니다."
        history = [{"role": "assistant", "content": u} for u in state["recent_utterances"]]
        now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        window_block = ""
        if meta.present:
            window_block = f"[활성 창]\n{meta.process or '?'} — {meta.title or '(제목 없음)'}\n\n"
        user_content = (
            f"[지금까지의 관찰 메모]\n{memo}\n\n"
            f"{window_block}"
            f"[현재 시간]\n{now_str}\n\n"
            "첨부된 현재 화면을 보고 지침에 따라 JSON으로 응답하십시오."
        )

        def run_observe():
            return generate_llm_response(
                user_input=user_content,
                recent_conversation=history,
                inputType=InputTypeValue.OBSERVE,
                emotion="",
                image_paths=[current_image_path],
                cancel=cancel_ev,
            )

        llm_started = time.perf_counter()
        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=30.0)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        llm_ms = (time.perf_counter() - llm_started) * 1000.0
        if cancel_ev.is_set():
            # LLM은 끝났지만 그 사이 chat이 도착했다 — 결과를 쓰지 않는다(게이트·memo도 갱신하지 않음)
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 결과 폐기")
            await send_bg_superseded(websocket, "observe_result")
            return

        try:
            res = json.loads(raw)
        except (json.JSONDecodeError, TypeError):
            logger.warning(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
            return
        if not isinstance(res, dict):
            logger.warning(f"⚠️ Observe: 예상 밖 JSON 타입({type(res).__name__}). 틱 무시.")
            return

        observation = (res.get("observation") or "").strip()
        speak = bool(res.get("speak"))
        utterance = (res.get("utterance") or "").strip()

        reason = "Model decision"
        if speak and not utterance:
            speak = False
            reason = "Empty utterance"

        # LLM 호출이 성공했으므로 이 프레임을 '처리된 프레임'으로 확정 (last_hash·last_process·동적 창·발화 예산)
        gate.commit(cfg, meta, decision.current_hash, spoke=speak, rule=decision.rule)
        if observation:
            # 모델이 장황한 observation을 내도 메모/프롬프트가 무한 성장하지 않도록 상한
            state["memo"] = observation[:500]

        emotion_res = "Neutral"
        audio_filename = None
        audio_url = None

        if speak:
            def process_tts(text):
                tts_text = re.sub(r'[^\u0000-\uFFFF]', '', text)
                emo = analyze_emotion(text)
                wav_bytes = text_to_speech(tts_text, emo) if server_config.TTS.TTS_MODE != 0 else None
                return emo, wav_bytes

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
                "should_speak": speak,
                "llm_response": utterance if speak else None,
                "reason": reason,
                "emotion": emotion_res,
                "audio_filename": audio_filename,
                "audio_url": audio_url,
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning("⚠️ Observe: 클라이언트가 결과 수신 전에 연결을 끊었습니다.")
            else:
                raise
        _log_gate(client_id, decision, meta, gate, cfg, llm_ms=llm_ms, speak=speak)
        logger.info(f"👀 Observe[{client_id}]: memo: {state['memo'][:60]}")

        # 발화한 경우에만 백그라운드 이벤트로 기록 (현행 클라이언트 동작 재현)
        if speak and utterance:
            await record_log("System:BackgroundEvent", utterance, emotion_res)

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

주의: `speak`가 `"Empty utterance"`로 꺼진 경우 `commit(spoke=False)`가 되어 예산을 쓰지 않는다(발화가 실제로 나가지 않았으므로). `send_json` 실패로 예외가 나면 `commit`은 이미 끝났으므로 예산은 소모된 상태다(클라가 끊긴 경우라 다음 접속에서 쿨다운이 이어지는 것이 안전하다).

- [x] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server -q`
Expected: 전부 PASS (`test_ws_observe` 13+7건, `test_ws_loop*`·`test_connection` 포함)

- [x] **Step 5: 서버 전체 테스트**

Run: `cd SRV && venv/Scripts/python.exe -m pytest -q`
Expected: 전부 PASS (기준선 1496건 + 신규 약 40건). 실패가 있으면 이 Task 안에서 고친다.

- [x] **Step 6: 커밋**

```bash
cd SRV && git add Core/server/handlers/observe.py tests/server/test_ws_observe.py tests/server/test_connection.py && git commit -q -m "feat(server): 관찰 핸들러에 ObserveGate 통합 — 예산 소진 시 LLM 미호출, 활성 창 메타 프롬프트 주입, 틱 로그

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

- [x] **Step 7 (리뷰 반영, 2026-09-02 실행 중 추가):** 코드 리뷰 지적으로 후속 커밋에서 — ① 폐기 틱에 `observe_result{should_speak:false, reason:"gated:<rule>"}` 프레임 전송(`_send_gated`; 침묵하면 클라 `_isObservingBusy`가 60초 워치독까지 잠겨 주기가 60초가 되던 기존 결함), ② `_frame_meta`가 공백·줄바꿈을 한 칸으로 접음(프롬프트 블록 위조 방지), ③ `is_processing`을 `decide` 전에 세우고 폐기·예외 경로도 `finally`로 정리(중복 연결 경합), ④ 틱 로그를 `commit` 직후로. 테스트: 정적 프레임·예산 폐기 테스트의 `ws.sent` 단언을 gated 프레임으로 바꾸고, 공백 정규화·게이트 예외·동적 창 쿨다운 핸들러 테스트 3건 추가. 스펙 §3-4·§8 반영.

---

### Task 8: 클라 — `ObserveSendPolicy` (순수 판정) + EditMode 테스트

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/Capture/Sampling/ObserveSendPolicy.cs`
- Create: `CLI/Assets/Tests/EditMode/Capture/ObserveSendPolicyTests.cs`

- [x] **Step 1: 실패 테스트 작성**

`CLI/Assets/Tests/EditMode/Capture/ObserveSendPolicyTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Capture.Sampling;

namespace OpenMascotAI.Capture.Sampling.Tests
{
    /// <summary>
    /// 리얼톡 캡처 여부 판정(스펙 2026-09-02 §5-2). 싼 조건이 먼저 걸리면 유휴 초 조회(P/Invoke)를
    /// 부르지 않아야 한다 — Update마다 호출되므로.
    /// </summary>
    public class ObserveSendPolicyTests
    {
        static bool Call(bool realTalk = true, bool chatting = false, bool uiBusy = false, bool answering = false,
                         bool processing = false, float since = 10f, float min = 5f, double idle = 0, float idleStop = 300f,
                         int[] idleCalls = null)
        {
            return ObserveSendPolicy.ShouldCapture(realTalk, chatting, uiBusy, answering, processing, since, min,
                () => { if (idleCalls != null) idleCalls[0]++; return idle; }, idleStop);
        }

        [Test] public void AllClearCaptures() => Assert.IsTrue(Call());
        [Test] public void RealTalkOffBlocks() => Assert.IsFalse(Call(realTalk: false));
        [Test] public void ChattingBlocks() => Assert.IsFalse(Call(chatting: true));
        [Test] public void UiBusyBlocks() => Assert.IsFalse(Call(uiBusy: true));
        [Test] public void AnsweringBlocks() => Assert.IsFalse(Call(answering: true));
        [Test] public void ProcessingBlocks() => Assert.IsFalse(Call(processing: true));
        [Test] public void IntervalNotElapsedBlocks() => Assert.IsFalse(Call(since: 4.9f, min: 5f));
        [Test] public void IntervalExactlyElapsedCaptures() => Assert.IsTrue(Call(since: 5f, min: 5f));

        [Test]
        public void IdleAtOrBeyondStopBlocks()
        {
            Assert.IsFalse(Call(idle: 300, idleStop: 300f));
            Assert.IsFalse(Call(idle: 1800, idleStop: 300f));
        }

        [Test] public void IdleBelowStopCaptures() => Assert.IsTrue(Call(idle: 299.9, idleStop: 300f));

        [Test]
        public void IdleStopZeroDisablesIdleCheck()
        {
            Assert.IsTrue(Call(idle: 99999, idleStop: 0f));
        }

        [Test]
        public void IdleProviderNotCalledWhenCheapConditionsBlock()
        {
            var calls = new[] { 0 };
            Call(realTalk: false, idleCalls: calls);
            Call(since: 1f, idleCalls: calls);
            Call(processing: true, idleCalls: calls);
            Assert.AreEqual(0, calls[0]);
        }

        [Test]
        public void IdleProviderCalledOnceWhenCheapConditionsPass()
        {
            var calls = new[] { 0 };
            Call(idleCalls: calls);
            Assert.AreEqual(1, calls[0]);
        }

        [Test]
        public void IdleProviderNotCalledWhenIdleStopDisabled()
        {
            var calls = new[] { 0 };
            Call(idleStop: 0f, idleCalls: calls);
            Assert.AreEqual(0, calls[0]);
        }
    }
}
```

- [x] **Step 2: 구현**

`CLI/Assets/Scripts/OpenMascotAI/Capture/Sampling/ObserveSendPolicy.cs`:

```csharp
using System;

namespace OpenMascotAI.Capture.Sampling
{
    /// <summary>
    /// 리얼톡(화면 관찰) 캡처 여부 판정 — DesktopObserver.Update가 매 프레임 부른다(스펙 2026-09-02 §5-2).
    /// 순수 함수: 싼 조건(모드·UI·간격)을 먼저 보고, 전부 통과했을 때만 idleSeconds(P/Invoke)를 한 번 부른다.
    /// idleStopSeconds가 0 이하면 유휴 정지를 쓰지 않는다.
    /// </summary>
    public static class ObserveSendPolicy
    {
        public static bool ShouldCapture(
            bool realTalkOn, bool chatting, bool uiBusy, bool hasActiveAnswer, bool processing,
            float sinceLastSend, float minInterval,
            Func<double> idleSeconds, float idleStopSeconds)
        {
            if (!realTalkOn || chatting || uiBusy || hasActiveAnswer || processing) return false;
            if (sinceLastSend < minInterval) return false;
            if (idleStopSeconds > 0f)
            {
                double idle = idleSeconds != null ? idleSeconds() : 0;
                if (idle >= idleStopSeconds) return false;
            }
            return true;
        }
    }
}
```

- [x] **Step 3: 배치 컴파일로 .meta 생성 + 오류 확인**

Run (PowerShell):
```powershell
$LOG="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\compile-task8.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -logFile $LOG; Select-String -Path $LOG -Pattern "error CS" | Select-Object -First 5
```
Expected: 출력 없음(`error CS` 0건). `ObserveSendPolicy.cs.meta`·`ObserveSendPolicyTests.cs.meta`가 생성됨.

- [x] **Step 4: EditMode 테스트 실행 (신규 파일만 필터)**

Run (PowerShell):
```powershell
$XML="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\editmode-task8.xml"
$LOG="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\editmode-task8.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -runTests -testPlatform EditMode -testFilter "ObserveSendPolicyTests" -testResults $XML -logFile $LOG
Select-String -Path $XML -Pattern '<test-run ' | ForEach-Object { $_.Line -replace '.*(total="\d+").*(passed="\d+").*(failed="\d+").*','$1 $2 $3' }
```
Expected: `total="14" passed="14" failed="0"` (리뷰 반영 후 `NullIdleProviderIsTreatedAsNotIdle` 추가로 15)

- [x] **Step 5: 커밋**

```bash
cd CLI && git add Assets/Scripts/OpenMascotAI/Capture/Sampling/ObserveSendPolicy.cs Assets/Scripts/OpenMascotAI/Capture/Sampling/ObserveSendPolicy.cs.meta Assets/Tests/EditMode/Capture/ObserveSendPolicyTests.cs Assets/Tests/EditMode/Capture/ObserveSendPolicyTests.cs.meta && git commit -q -m "feat(client): ObserveSendPolicy — 리얼톡 캡처 판정 순수 함수(유휴 정지 포함, 싼 조건 통과 후에만 유휴 조회)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 9: 클라 — `ScreenMeta`·`ForegroundProbe` (P/Invoke)

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/Windows/ScreenMeta.cs`
- Create: `CLI/Assets/Scripts/OpenMascotAI/Windows/ForegroundProbe.cs`

P/Invoke라 EditMode 단위 테스트는 붙이지 않는다(스펙 §7-2). 컴파일과 PlayMode 실측(Task 11)으로 검증한다.

- [x] **Step 1: `ScreenMeta` 작성**

`CLI/Assets/Scripts/OpenMascotAI/Windows/ScreenMeta.cs`:

```csharp
using System;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 캡처 시점의 활성 창 정보 — observe 패킷의 process·title 필드(스펙 2026-09-02 §4-2).
    /// 둘 다 빈 문자열이면 서버는 '메타 없음'으로 보고 예산·dHash만 적용한다.
    /// </summary>
    [Serializable]
    public struct ScreenMeta
    {
        public string process;
        public string title;

        public ScreenMeta(string process, string title)
        {
            this.process = process ?? "";
            this.title = title ?? "";
        }

        public static ScreenMeta Empty => new ScreenMeta("", "");
        public bool IsEmpty => string.IsNullOrEmpty(process) && string.IsNullOrEmpty(title);
    }
}
```

- [x] **Step 2: `ForegroundProbe` 작성**

`CLI/Assets/Scripts/OpenMascotAI/Windows/ForegroundProbe.cs`:

```csharp
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 활성 창(프로세스명·제목)과 사용자 유휴 시간 조회(스펙 2026-09-02 §5-1).
    /// 자체 P/Invoke를 둔다(KakaoPopupWatcher와 같은 방식) — 자비스 asmdef의 Win32에 의존하지 않는다.
    /// 프로세스명은 Process.GetProcessById(pid).ProcessName — 자비스 WindowQuery.Live와 같은 경로로 실빌드(IL2CPP)에서 확인된 방식.
    /// 모든 실패는 빈 값/0으로 흡수한다(캡처를 막지 않는다).
    /// </summary>
    public static class ForegroundProbe
    {
        const int MaxTitleChars = 200;

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        /// <summary>활성 창의 프로세스명·제목(제목 200자 절단). 메인 스레드에서 부른다.</summary>
        public static ScreenMeta Query()
        {
            try
            {
                var h = GetForegroundWindow();
                if (h == IntPtr.Zero) return ScreenMeta.Empty;

                var sb = new StringBuilder(MaxTitleChars + 1);   // GetWindowText는 nMaxCount-1자까지 복사
                GetWindowText(h, sb, sb.Capacity);

                string proc = "";
                GetWindowThreadProcessId(h, out int pid);
                if (pid > 0)
                {
                    try { using var p = Process.GetProcessById(pid); proc = p.ProcessName ?? ""; }
                    catch (Exception) { proc = ""; }
                }
                return new ScreenMeta(proc, sb.ToString());
            }
            catch (Exception)
            {
                return ScreenMeta.Empty;
            }
        }

        /// <summary>마지막 키보드·마우스 입력 후 경과 초. 실패 시 0(유휴 아님).</summary>
        public static double IdleSeconds()
        {
            try
            {
                var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
                if (!GetLastInputInfo(ref info)) return 0;
                // dwTime은 32비트 틱 — 49.7일 래핑을 하위 32비트끼리의 뺄셈으로 흡수한다
                uint now32 = unchecked((uint)GetTickCount64());
                uint elapsed = unchecked(now32 - info.dwTime);
                return elapsed / 1000.0;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
```

- [x] **Step 3: 배치 컴파일 + .meta 생성 확인**

Run (PowerShell):
```powershell
$LOG="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\compile-task9.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -logFile $LOG; Select-String -Path $LOG -Pattern "error CS" | Select-Object -First 5
```
Expected: 출력 없음. `ScreenMeta.cs.meta`·`ForegroundProbe.cs.meta` 생성.

- [x] **Step 4: 커밋**

```bash
cd CLI && git add Assets/Scripts/OpenMascotAI/Windows/ScreenMeta.cs Assets/Scripts/OpenMascotAI/Windows/ScreenMeta.cs.meta Assets/Scripts/OpenMascotAI/Windows/ForegroundProbe.cs Assets/Scripts/OpenMascotAI/Windows/ForegroundProbe.cs.meta && git commit -q -m "feat(client): ForegroundProbe(활성 창 프로세스명·제목, GetLastInputInfo 유휴 초)·ScreenMeta

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 10: 클라 — `DesktopObserver`·`ServerClient` 배선

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Windows/DesktopObserver.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs:191-194`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs:204-215`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Observe.cs:17-82`

- [x] **Step 1: `ObservePayload`에 메타 필드**

`CLI/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs`의 `ObservePayload`를 교체:
```csharp
    // [DTO Definition]
    [Serializable]
    public class ObservePayload
    {
        public string image_id;
        public string process;   // 활성 창 프로세스명 (스펙 2026-09-02 §4-2, 비면 서버가 '메타 없음')
        public string title;     // 활성 창 제목 (클라에서 200자 절단)
    }
```

- [x] **Step 2: `DesktopObserver` 수정**

`CLI/Assets/Scripts/OpenMascotAI/Windows/DesktopObserver.cs`:

(a) 델리게이트 교체:
```csharp
    /// <summary>
    /// 캡처한 화면 이미지와 캡처 시점의 활성 창 정보를 전송하는 이벤트 델리게이트입니다.
    /// </summary>
    /// <param name="imageBytes">JPG로 인코딩된 이미지 데이터</param>
    /// <param name="meta">활성 창 프로세스명·제목(조회 실패 시 빈 값)</param>
    public delegate void ScreenChangedHandler(byte[] imageBytes, ScreenMeta meta);
```

(b) 인스펙터 필드 — `minSendInterval` 선언 다음에:
```csharp
        [Tooltip("마지막 키보드·마우스 입력 후 이 시간(초)이 지나면 캡처를 멈춘다. 0이면 유휴 정지 없음")]
        public float idleStopSeconds = 300f;
```

(c) `Update()` 전체 교체:
```csharp
        void Update()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name == "IntroScene")
                return;

            // UI 조작 중·잠금 패널 = uiBusy. 판정은 순수 함수(ObserveSendPolicy)가 하고, 유휴 초(P/Invoke)는
            // 싼 조건을 다 통과했을 때만 조회된다.
            bool uiBusy = _inputHandler.IsInputText || _settingController.SettingsOpen || _logController.LogsOpen
                          || _actionManager.IsLockedPanelActive();
            bool answering = _serverClient != null && _serverClient.HasActiveAnswer;

            if (!ObserveSendPolicy.ShouldCapture(
                    RuntimeState.IsRealTalk, isChatting, uiBusy, answering, _isProcessing,
                    Time.time - _lastSentTime, minSendInterval,
                    ForegroundProbe.IdleSeconds, idleStopSeconds))
                return;

            CaptureAndSend();
        }
```

(d) `CaptureAndSend()` 첫 줄 `_isProcessing = true;` 다음에 메타 수집:
```csharp
            // 활성 창 정보는 캡처와 같은 시점에 메인 스레드에서 읽는다(워커가 캡처하는 동안 창이 바뀔 수 있으니 먼저)
            var meta = ForegroundProbe.Query();
```

(e) 같은 메서드의 `OnScreenChanged?.Invoke(imageData);` → `OnScreenChanged?.Invoke(imageData, meta);`

(f) 클래스 주석의 "화면 변화 감지는 서버에서 수행하므로, 클라이언트는 캡처와 전송만 담당합니다." 뒤에 한 문장 추가:
```csharp
    /// 캡처마다 활성 창 프로세스명·제목을 함께 보내고, 사용자 입력이 idleStopSeconds 이상 없으면 캡처를 멈춘다(스펙 2026-09-02).
```

- [x] **Step 3: `ServerClient` 구독·페이로드**

`CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs`의 구독 람다를 교체:
```csharp
                desktopObserver.OnScreenChanged += (imageBytes, meta) =>
                {
                    // 백그라운드 스레드에서 이벤트가 발생하므로 메인 스레드 큐로 전달
                    _main.Enqueue(() =>
                    {
                        // 연결 상태이고, 인트로 씬이 아닐 때만 처리
                        if (IsOpen && !IsIntroScene())
                        {
                            StartCoroutine(ProcessObserveRoutine(imageBytes, meta));
                        }
                    });
                };
```

`CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Observe.cs`:
- 파일 상단에 `using OpenMascotAI.Windows;` 추가(없으면).
- 시그니처: `private IEnumerator ProcessObserveRoutine(byte[] imageBytes, ScreenMeta meta)`
- 요약 주석에 한 줄: `/// 활성 창 메타(process·title)는 캡처 시점 값을 그대로 싣는다 — 업로드 중 창이 바뀌어도 이미지와 짝이 맞아야 한다.`
- 패킷 조립 교체:
```csharp
                var pkt = new Packet<ObservePayload>
                {
                    op = "observe",
                    data = new ObservePayload
                    {
                        image_id = imageId,
                        process = meta.process ?? "",
                        title = meta.title ?? "",
                    }
                };
```

- [x] **Step 4: 배치 컴파일**

Run (PowerShell):
```powershell
$LOG="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\compile-task10.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -logFile $LOG; Select-String -Path $LOG -Pattern "error CS" | Select-Object -First 5
```
Expected: 출력 없음. (`OnScreenChanged` 구독처는 `ServerClient.cs` 한 곳뿐 — `grep -rn OnScreenChanged Assets/Scripts`로 재확인.)

- [x] **Step 5: EditMode 전체 실행 (기준선 확인)**

Run (PowerShell):
```powershell
$XML="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\editmode-task10.xml"
$LOG="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\editmode-task10.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -runTests -testPlatform EditMode -testResults $XML -logFile $LOG
Select-String -Path $XML -Pattern '<test-run ' | ForEach-Object { $_.Line -replace '.*(total="\d+").*(passed="\d+").*(failed="\d+").*','$1 $2 $3' }
Select-String -Path $XML -Pattern 'result="Failed"' | Select-String -Pattern 'test-case' | ForEach-Object { ($_.Line -replace '.*name="([^"]+)".*','$1') } | Select-Object -Unique
```
Expected: `failed="1"`이고 실패 이름이 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존)뿐. total은 직전 기준선 + 14(리뷰 반영 후 +15 = 1548, 실측 1547/1548).

- [x] **Step 6: 커밋**

```bash
cd CLI && git add Assets/Scripts/OpenMascotAI/Windows/DesktopObserver.cs Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.Observe.cs && git commit -q -m "feat(client): 리얼톡 캡처에 활성 창 메타(process·title) 동봉·유휴 300초 캡처 정지(ObserveSendPolicy·ForegroundProbe 배선)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

---

### Task 11: 통합 검증 — 실DB 스모크·플레이어 빌드·PlayMode 체크리스트

**Files:** 변경 없음(검증만). 실측 결과는 스펙 문서 §7-2 아래에 기록한다.

- [x] **Step 1: 실 DB 스키마 마이그레이션 확인 (읽기 전용 사본)**

```bash
cd SRV && cp Data/lucia.db "C:/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/ab95b15a-6365-4e4e-8fdf-03ae23e1f95f/scratchpad/lucia-smoke.db" && venv/Scripts/python.exe - <<'EOF'
import sqlite3
from Core.db.sql_schema import ensure_schema
p = "C:/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/ab95b15a-6365-4e4e-8fdf-03ae23e1f95f/scratchpad/lucia-smoke.db"
con = sqlite3.connect(p); ensure_schema(con)
cols = {c[1] for c in con.execute("pragma table_info(serverSettings)")}
row = con.execute("select observe_speak_cooldown_sec, observe_speak_max_per_hour, observe_dynamic_pass_count, observe_dynamic_cooldown_sec from serverSettings where id=1").fetchone()
print("cols ok:", {"observe_speak_cooldown_sec","observe_speak_max_per_hour","observe_dynamic_pass_count","observe_dynamic_cooldown_sec"} <= cols, "row:", row)
EOF
```
Expected: `cols ok: True row: (180, 8, 3, 120)` (기존 DB에 ALTER로 컬럼이 붙고 기본값이 채워진다). 실 DB `Data/lucia.db`는 건드리지 않는다.

- [x] **Step 2: 서버 전체 테스트 최종**

Run: `cd SRV && venv/Scripts/python.exe -m pytest -q`
Expected: 전부 PASS.

- [x] **Step 3: 플레이어 빌드**

Run (PowerShell):
```powershell
$LOG="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\build-task11.log"
$OUT="C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\ab95b15a-6365-4e4e-8fdf-03ae23e1f95f\scratchpad\build-observe-gate"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir $OUT -logFile $LOG
Select-String -Path $LOG -Pattern "Build succeeded|Build Finished|error CS|Error building" | Select-Object -First 5
```
Expected: 빌드 성공 줄, `error CS` 없음.

- [ ] **Step 4: PlayMode 실측 (사용자 협조, 서버 실행 상태)**

스펙 §7-2 체크리스트를 사용자가 실행하고 결과를 보고한다:
1. 리얼톡 ON 뒤 5분 무입력 → 클라 콘솔에 `[Observer] 화면 캡처 -> 전송!` 없음, 입력 후 재개.
2. 프로그램 전환 직후 → 서버 로그 `Observe gate[...]: pass/process_change`.
3. 유튜브 재생 → `drop/dynamic_cooldown` 반복, LLM 통과는 약 2분 간격.
4. 발화 뒤 3분 안에 두 번째 발화 없음(`drop/budget`).
5. 서버 로그 `proc=`·프롬프트의 제목이 실제 활성 창과 일치(서버 콘솔의 `📷 [이미지 첨부]` 직전 user_content 확인 또는 로그 `proc=`).
6. 구 클라(메타 없음)로 접속 — 현 빌드 이전 exe로 접속해 관찰이 동작하고 로그 `proc=-`.

결과(OK/NG와 관찰 내용)를 스펙 문서 끝에 `## 9. PlayMode 실측 (날짜)` 절로 추가하고 커밋한다:
```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI" && git add docs/superpowers/specs/2026-09-02-observe-gate-design.md && git commit -q -m "docs(spec): 리얼톡 게이트 PlayMode 실측 결과 기록

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL"
```

NG 항목이 있으면 이 계획 밖에서 `superpowers:systematic-debugging`으로 원인을 잡고, 수정은 해당 Task의 테스트를 먼저 추가한 뒤 한다.

---

### Task 12: 마무리 — 브랜치 통합

- [ ] **Step 1: 통합 방식 결정**

`superpowers:finishing-a-development-branch` 스킬을 호출해 main 병합(ff)·PR·보류 중 사용자가 고른다. 이 저장소의 관례는 main으로 ff 병합이다(자비스·화자 검증·모드 동시 실행 모두 ff).

---

## 자체 검토 결과

- **스펙 커버리지**: §3-1~3-3 → Task 2~5, §3-4·3-5 → Task 7, §4-1 → Task 5, §4-2 → Task 7(서버)·Task 10(클라), §4-3 → Task 6·7, §5-1 → Task 9, §5-2·5-3 → Task 8·10, §6 오류 표 → Task 5(설정 0 이하)·7(메타 없음·dHash 실패·상태 불변)·9(프로브 실패)·Task 7 `_get_state`(재접속), §7-1 → Task 2~7 테스트, §7-2 → Task 8·11.
- **타입 일관성**: `ObserveGate.decide(cfg, meta, hash_fn)`·`commit(cfg, meta, current_hash, spoke, rule)`·`budget_remaining(cfg)`·`GateConfig.from_llm(llm)`·`Decision.passed/current_hash`·`FrameMeta.present/key`가 Task 2~7 전체에서 같은 이름·인자 순서로 쓰인다. 클라는 `ScreenChangedHandler(byte[], ScreenMeta)`·`ProcessObserveRoutine(byte[], ScreenMeta)`·`ObserveSendPolicy.ShouldCapture(..., Func<double>, float)`로 Task 8~10에서 동일하다.
- **스펙과의 차이**: 머리말 "스펙 대비 결정 3건" 참조. 스펙 §3-1의 `commit` 시그니처는 실행 시 스펙 문서에도 `cfg` 인자를 반영한다(Task 11 Step 4의 문서 커밋에 함께 넣는다).
