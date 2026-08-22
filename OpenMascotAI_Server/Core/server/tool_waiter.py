# ──────────────────────────────────────────────────────────────────────────────
# Core/server/tool_waiter.py
# 자비스 도구 왕복 대기표 — 연결(client_id)별 call_id → asyncio.Future.
# 리더 태스크(ws_loop)가 tool_result를 resolve하고, chat 핸들러가 wait한다. 스펙 §3·§6.1.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
from typing import Dict


class ToolTurnPreempted(Exception):
    """같은 연결에서 새 chat이 들어와 진행 중인 자비스 턴이 선점·취소됨."""


class ToolResultWaiter:
    def __init__(self):
        self._pending: Dict[str, Dict[str, asyncio.Future]] = {}
        self._preempted: Dict[str, set] = {}

    def register(self, client_id: str, call_id: str) -> asyncio.Future:
        loop = asyncio.get_event_loop()
        fut: asyncio.Future = loop.create_future()
        self._pending.setdefault(client_id, {})[call_id] = fut
        return fut

    def resolve(self, client_id: str, call_id: str, payload: dict) -> bool:
        """tool_result 도착. 대기 중이 아니거나 이미 끝난 call_id면 False(중복·지연 도착 무시)."""
        fut = self._pending.get(client_id, {}).pop(call_id, None)
        if fut is None or fut.done():
            return False
        fut.set_result(payload)
        return True

    async def wait(self, client_id: str, call_id: str, timeout: float) -> dict:
        """register된 call_id의 결과를 기다린다. 시간 초과면 asyncio.TimeoutError, 선점이면 ToolTurnPreempted."""
        fut = self._pending.get(client_id, {}).get(call_id)
        if fut is None:
            raise KeyError(call_id)
        try:
            return await asyncio.wait_for(fut, timeout)
        except asyncio.TimeoutError:
            self._pending.get(client_id, {}).pop(call_id, None)
            raise
        except asyncio.CancelledError:
            # preempt()가 이 future를 취소했다면 선점 표시가 남아있다.
            preempted_calls = self._preempted.get(client_id)
            if preempted_calls is not None and call_id in preempted_calls:
                preempted_calls.discard(call_id)
                if not preempted_calls:
                    self._preempted.pop(client_id, None)
                raise ToolTurnPreempted() from None
            raise

    def preempt(self, client_id: str) -> None:
        """새 chat 선점 — 이 연결의 대기 future를 전부 '선점' 표시 후 취소한다."""
        pending = self._pending.pop(client_id, {})
        if not pending:
            return
        marks = self._preempted.setdefault(client_id, set())
        for call_id, fut in pending.items():
            if not fut.done():
                marks.add(call_id)
                fut.cancel()

    def cancel_all(self, client_id: str) -> None:
        """연결 종료 — 대기 future 전부 취소."""
        for fut in self._pending.pop(client_id, {}).values():
            if not fut.done():
                fut.cancel()
        self._preempted.pop(client_id, None)

    def pending_count(self, client_id: str) -> int:
        return len(self._pending.get(client_id, {}))


# 프로세스 전역 인스턴스 — ws_loop(리더)와 handlers/chat(대기자)이 공유한다.
tool_waiter = ToolResultWaiter()
