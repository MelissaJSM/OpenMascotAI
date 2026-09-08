# ──────────────────────────────────────────────────────────────────────────────
# Core/server/observe_gate.py
# 화면 관찰 게이트 두 개(스펙 2026-09-02 §3, 2026-09-08 §6-1). 순수 파이썬: I/O·asyncio·PIL 의존 없음.
#  - ObserveGate(프레임 게이트): 프로세스 변경 → 동적 창 쿨다운 → dHash 순으로 관찰 LLM 호출 여부를 정한다.
#  - SpeakGate(발화 게이트): 쿨다운·시간당 상한 — 새 구간이 열렸을 때 발화 호출 여부를 정한다.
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
        """창 키 = 프로세스(소문자)|제목. _is_process_change와 같은 대소문자 무시 규칙. 메타가 없으면 None."""
        return f"{self.process.lower()}|{self.title}" if self.present else None


@dataclass(frozen=True)
class Decision:
    action: str                          # "pass" | "drop"
    rule: str                            # "process_change" | "dynamic_cooldown" | "hash" | "pass"
    distance: Optional[int] = None       # 직전 해시와 비교했을 때만
    current_hash: Optional[int] = None   # pass면 항상 채워진다(commit에 그대로 넘긴다)

    @property
    def passed(self) -> bool:
        return self.action == "pass"


class _WindowState:
    __slots__ = ("streak", "cooldown_until", "dynamic")

    def __init__(self):
        self.streak: int = 0              # 연속 통과 횟수 (dHash 폐기 시 0)
        self.cooldown_until: float = 0.0  # 동적 창 쿨다운 만료 시각
        self.dynamic: bool = False        # 한 번 동적 창으로 판정되면 유지 (통과 1회마다 재쿨다운)


class ObserveGate:
    def __init__(self, now_fn: Callable[[], float] = time.monotonic):
        self._now = now_fn
        self.last_hash: Optional[int] = None       # 직전 '처리된' 프레임의 dHash
        self.last_process: Optional[str] = None    # 직전 '처리된' 프레임의 프로세스명
        self._windows: "OrderedDict[str, _WindowState]" = OrderedDict()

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
        """틱 판정. 부수효과는 dHash 폐기 시 그 창 키의 streak 초기화뿐이다. 창 키를 새로 만들지는 않는다(commit만 만든다)."""
        now = self._now()
        # 1. 프로세스 변경 — 강한 이벤트, dHash 비교 없이 통과(다음 틱 기준용 해시는 채운다)
        if self._is_process_change(meta):
            return Decision("pass", "process_change", current_hash=hash_fn())
        # 2. 동적 창 쿨다운 — 해시를 계산하지 않는다
        key = meta.key
        if key is not None:
            w = self._windows.get(key)
            if w is not None and w.cooldown_until > now:
                return Decision("drop", "dynamic_cooldown")
        # 3. dHash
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

    def commit(self, cfg: GateConfig, meta: FrameMeta, current_hash: int, rule: str = "pass") -> None:
        """LLM 호출 성공 시 틱당 정확히 한 번만 부른다(멱등이 아니다 — 두 번 부르면 streak가 중복된다). rule은 decide()가 돌려준 Decision.rule."""
        now = self._now()
        self.last_hash = current_hash
        if meta.process:
            self.last_process = meta.process
        key = meta.key
        if key is not None and rule == "pass":
            # process_change 통과는 내용 변화의 증거가 아니므로(창을 번갈아 쓰기만 해도 셈이 늘어난다) 셈에 넣지 않는다
            w = self._window(key)
            w.streak += 1
            threshold = 1 if w.dynamic else cfg.dynamic_pass_count
            if w.streak >= threshold:
                w.dynamic = True
                w.cooldown_until = now + cfg.dynamic_cooldown_sec
                w.streak = 0  # dynamic이면 임계가 1이라 streak 값은 더 이상 판정에 쓰이지 않는다(기록용)


class SpeakGate:
    """발화 예산(스펙 2026-09-08 §6-1) — 쿨다운과 시간당 상한. allow는 예산을 차감하지 않고
    (만료된 발화 시각 정리는 한다) commit은 발화가 실제로 나갔을 때만 부른다(캐릭터가 빈 문자열로
    거부하면 차감하지 않는다)."""

    def __init__(self, now_fn: Callable[[], float] = time.monotonic):
        self._now = now_fn
        self._speak_times: "deque[float]" = deque()  # 최근 발화 시각 (1시간 슬라이딩)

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
        # cfg는 쓰지 않지만 allow/budget_remaining과 시그니처를 맞춘다.
        now = self._now()
        self._prune(now)
        self._speak_times.append(now)
