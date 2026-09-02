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
