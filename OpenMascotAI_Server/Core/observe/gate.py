# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/gate.py
# 화면 관찰 프레임 게이트(스펙 2026-09-02 §3, 2026-09-08 §6-1). 순수 파이썬: I/O·asyncio·PIL 의존 없음.
#  - ObserveGate(프레임 게이트): 프로세스 변경 → 동적 창 쿨다운 → dHash 순으로 관찰 LLM 호출 여부를 정한다.
# 발화 예산(구 SpeakGate)은 캐릭터 판단으로 대체되어 삭제되었다(스펙 2026-09-08 speak-level §3-1).
# 시간은 now_fn으로 주입한다(테스트). 단일 연결에서 직렬로 호출되므로 잠금은 두지 않는다.
# handler.py가 클라별 state["gate"]에 ObserveGate를 하나 두고 틱마다 decide() → (관찰 성공 시) commit()을 부른다.
# EN: Pure-Python frame gate deciding whether an observe tick should call the LLM: process change →
#     dynamic-window cooldown → dHash distance. One ObserveGate per client, driven by observe/handler.py
#     (decide() each tick, commit() only after a successful observe call).
# ──────────────────────────────────────────────────────────────────────────────
import time
from collections import OrderedDict
from dataclasses import dataclass
from typing import Callable, Optional

from Core.observe.frame_gate import hamming_distance

_MAX_WINDOW_KEYS = 50     # 창 키 표 상한 (LRU)


@dataclass(frozen=True)
class GateConfig:
    """틱마다 server_config.LLM에서 읽어 만든다 — 설정 핫 리로드가 다음 틱부터 반영된다."""
    hash_threshold: int = 10
    dynamic_pass_count: int = 3
    dynamic_cooldown_sec: float = 120.0

    @classmethod
    def from_llm(cls, llm) -> "GateConfig":
        """server_config.LLM(또는 같은 속성을 가진 객체)에서 읽는다. 없는 속성은 기본값."""
        d = cls()
        return cls(
            hash_threshold=int(getattr(llm, "OBSERVE_HASH_THRESHOLD", d.hash_threshold)),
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
        """프로세스명이나 제목 중 하나라도 있으면 True(메타 있음)."""
        return bool(self.process or self.title)

    @property
    def key(self) -> Optional[str]:
        """창 키 = 프로세스(소문자)|제목. _is_process_change와 같은 대소문자 무시 규칙. 메타가 없으면 None."""
        return f"{self.process.lower()}|{self.title}" if self.present else None


@dataclass(frozen=True)
class Decision:
    """decide()의 결과 — 통과/폐기와 어느 규칙이 정했는지. pass면 current_hash를 commit()에 그대로 넘긴다."""
    action: str                          # "pass" | "drop"
    rule: str                            # "process_change" | "dynamic_cooldown" | "hash" | "pass"
    distance: Optional[int] = None       # 직전 해시와 비교했을 때만
    current_hash: Optional[int] = None   # pass면 항상 채워진다(commit에 그대로 넘긴다)

    @property
    def passed(self) -> bool:
        """action이 "pass"면 True."""
        return self.action == "pass"


class _WindowState:
    """창 키(프로세스|제목) 하나의 동적 창 판정 상태. ObserveGate._windows(LRU)의 값."""
    __slots__ = ("streak", "cooldown_until", "dynamic")

    def __init__(self):
        """초기 상태 — 통과 0회·쿨다운 없음·정적 창."""
        self.streak: int = 0              # 연속 통과 횟수 (dHash 폐기 시 0)
        self.cooldown_until: float = 0.0  # 동적 창 쿨다운 만료 시각
        self.dynamic: bool = False        # 한 번 동적 창으로 판정되면 유지 (통과 1회마다 재쿨다운)


class ObserveGate:
    """클라 연결 하나의 프레임 게이트 — 직전 처리 프레임의 해시·프로세스명과 창별 동적 판정 상태를 든다.
    decide()로 판정하고, 관찰 LLM이 성공한 틱에만 commit()으로 기준을 갱신한다. 잠금 없음(연결당 직렬 호출)."""

    def __init__(self, now_fn: Callable[[], float] = time.monotonic):
        """now_fn: 단조 시계(테스트에서 가짜 시계를 주입)."""
        self._now = now_fn
        self.last_hash: Optional[int] = None       # 직전 '처리된' 프레임의 dHash
        self.last_process: Optional[str] = None    # 직전 '처리된' 프레임의 프로세스명
        self._windows: "OrderedDict[str, _WindowState]" = OrderedDict()

    # ── 창 키 표 (LRU 50) ─────────────────────────────────────────────────────

    def _window(self, key: str) -> _WindowState:
        """창 키의 상태를 얻는다(없으면 새로 만들고, 있으면 LRU 최신으로). 상한을 넘으면 가장 오래된 키를 버린다."""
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
