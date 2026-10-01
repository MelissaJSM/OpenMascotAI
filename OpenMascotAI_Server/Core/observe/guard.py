# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/guard.py
# 관찰 비용 가드(스펙 3차 §3) — API 모드에서만 관찰 LLM 호출을 시간당 상한·하루 토큰 예산으로 막는다.
# 프레임 게이트를 통과한 뒤, LLM 호출 직전에 allow()를 묻고 호출하면 note_call(). 막힌 틱은 조용히 버린다.
# 채팅·자비스·알림·기억 추출은 영향이 없다. 로그는 사유 전환 시 1회 + 같은 사유 시간당 1회.
# 로컬 모드에서는 어떤 검사도 하지 않는다(0=무제한).
# 인스턴스는 handler.py의 모듈 전역 API_GUARD 하나 — _stage_gate가 admit()(allow+note_call)을, app.py의 /hb/state가
# snapshot()을 부른다. 둘 다 캐시 미스 때 원장 DB를 읽어 스레드에서 돌므로(보고서 A1 #14) 상태는 _lock으로 지킨다.
# EN: API-mode cost guard for observe calls — hourly call cap and daily token budget. Single global instance
#     in observe/handler.py (admit() per tick, run in a worker thread); snapshot() feeds /hb/state → /api/usage.
#     Internal state is guarded by a lock because both callers run off the event loop.
# ──────────────────────────────────────────────────────────────────────────────
import threading
import time
from collections import deque
from typing import Callable, Optional, Tuple

import Core.runtime.server_config as server_config

WINDOW_SEC = 3600.0             # 슬라이딩 창 — 최근 1시간의 관찰 호출 수를 센다
LOG_REPEAT_SEC = 3600.0         # 같은 사유로 계속 막히는 동안 정지 로그 반복 간격
REASON_TEXT = {"hourly_limit": "시간당 관찰 호출 상한 도달", "daily_budget": "오늘 토큰 예산 소진"}


class ObserveApiGuard:
    """관찰 호출 허용 판정. today_tokens는 오늘 총 토큰(입력+출력+캐시 읽기·쓰기)을 돌려주는 콜러블
    (usage_ledger.today_total_tokens). 여러 스레드(관찰 틱·/hb/state)에서 불려도 안전하다 — 공개 메서드가 _lock을 잡는다."""

    def __init__(self, today_tokens: Callable[[], int]):
        """today_tokens: 오늘 누적 토큰을 돌려주는 콜러블(원장 조회) — allow()가 예산 검사 때마다 부른다."""
        self._today_tokens = today_tokens
        self._calls: deque = deque()            # 창 안의 호출 시각(monotonic)
        self._paused_reason = ""
        self._last_log_at: Optional[float] = None
        # 창 정리(_trim)가 동시에 돌면 앞 항목을 두 번 빼거나 빈 deque를 읽어 IndexError가 난다 — 재진입 가능(admit→allow)
        self._lock = threading.RLock()

    def _limits(self) -> Tuple[int, int]:
        """(시간당 호출 상한, 하루 토큰 예산) — 매번 설정에서 읽어 핫 리로드를 반영한다. 0은 무제한."""
        return (int(getattr(server_config.LLM, "OBSERVE_API_CALLS_PER_HOUR", 20) or 0),
                int(getattr(server_config.API, "DAILY_TOKEN_BUDGET", 0) or 0))

    def _trim(self, now: float) -> None:
        """슬라이딩 창(WINDOW_SEC) 밖으로 나간 호출 시각을 앞에서부터 버린다."""
        while self._calls and now - self._calls[0] >= WINDOW_SEC:
            self._calls.popleft()

    def allow(self, now: Optional[float] = None) -> Tuple[bool, str]:
        """(허용 여부, 사유). 사유는 "" | "hourly_limit" | "daily_budget". 로컬 모드는 항상 허용."""
        if not server_config.is_api_mode():
            return True, ""
        now = time.monotonic() if now is None else now
        with self._lock:
            self._trim(now)
            limit, budget = self._limits()
            reason = ""
            used = 0
            if limit and len(self._calls) >= limit:
                reason = "hourly_limit"
            elif budget:
                used = int(self._today_tokens())
                if used >= budget:
                    reason = "daily_budget"
            self._log_transition(reason, now, used)
            return (reason == ""), reason

    def note_call(self, now: Optional[float] = None) -> None:
        """실제로 관찰 LLM을 불렀을 때 1회 적립한다(막힌 틱은 세지 않는다).
        로컬 모드는 allow()가 _trim()을 타지 않고 바로 반환하므로, 여기서도 창 밖 항목을 정리해야
        _calls가 무한히 쌓이지 않는다(로컬 모드에서도 note_call은 프레임 게이트를 통과한 틱마다 호출됨)."""
        now = time.monotonic() if now is None else now
        with self._lock:
            self._calls.append(now)
            self._trim(now)

    def admit(self, now: Optional[float] = None) -> Tuple[bool, str]:
        """allow() + 허용이면 그 자리에서 note_call() — (허용 여부, 사유). 관찰 틱(_stage_gate)이 스레드에서 부른다.
        판정과 적립을 한 락 안에서 해, 동시에 도는 다른 틱이 그 사이에 끼어 시간당 상한을 넘기지 못한다."""
        with self._lock:
            ok, reason = self.allow(now)
            if ok:
                self.note_call(now)
            return ok, reason

    def _log_transition(self, reason: str, now: float, used: int) -> None:
        """used = allow()가 이미 읽은 오늘 토큰(daily_budget 상세용) — 원장을 다시 읽지 않는다."""
        if reason:
            if reason != self._paused_reason or self._last_log_at is None or now - self._last_log_at >= LOG_REPEAT_SEC:
                limit, budget = self._limits()
                detail = f"{limit}회" if reason == "hourly_limit" else f"{used:,} / {budget:,} 토큰"
                print(f"⏸️ 관찰 정지: {REASON_TEXT[reason]} ({detail}) — 채팅·자비스는 계속 됩니다")
                self._last_log_at = now
            self._paused_reason = reason
        elif self._paused_reason:
            print("▶️ 관찰 재개")
            self._paused_reason = ""
            self._last_log_at = None

    def snapshot(self, now: Optional[float] = None) -> dict:
        """/hb/state → 관리 서버 /api/usage로 전달되는 상태.
        paused/reason은 마지막 allow() 결과(_paused_reason — 로그 전이 전용)가 아니라 지금 기준으로 다시 계산한다 —
        창이 비어 실제로는 풀렸는데 새 관찰 틱이 올 때까지 카드가 "관찰 정지"로 남지 않도록(최종 리뷰 2)."""
        now = time.monotonic() if now is None else now
        with self._lock:
            self._trim(now)
            limit, budget = self._limits()
            used = int(self._today_tokens())
            calls = len(self._calls)
        reason = ""
        if server_config.is_api_mode():
            if limit and calls >= limit:
                reason = "hourly_limit"
            elif budget and used >= budget:
                reason = "daily_budget"
        return {"paused": bool(reason), "reason": reason,
                "calls_last_hour": calls, "limit_per_hour": limit,
                "budget": budget, "used_today": used}
