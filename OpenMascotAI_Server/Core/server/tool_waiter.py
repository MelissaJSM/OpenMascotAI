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
    """연결(client_id)별 call_id → asyncio.Future 대기표.

    preempt() 호출 시 항목을 바로 제거하지 않는다 — future에 취소 표시만 남기고,
    실제 제거는 wait()가 깨어나며 finally에서(또는 cancel_all로) 수행한다.
    따라서 pending_count() > 0은 "턴이 아직 살아있다"가 아니라
    "아직 정리되지 않은 진행 중 턴이 있다"를 뜻한다.

    resolve()가 wait()보다 먼저 도착하는 레이스(등록 직후 결과가 바로 오는 경우)를
    위해, resolve()로 넘겨받은 완료된 future는 _resolved에 잠시 보관해뒀다가
    뒤늦게 오는 wait() 호출이 회수한다(회수 시 또는 discard/cancel_all 시 정리).
    """

    def __init__(self):
        self._pending: Dict[str, Dict[str, asyncio.Future]] = {}
        self._resolved: Dict[str, Dict[str, asyncio.Future]] = {}

    def register(self, client_id: str, call_id: str) -> asyncio.Future:
        loop = asyncio.get_running_loop()
        bucket = self._pending.setdefault(client_id, {})
        prev = bucket.get(call_id)
        if prev is not None and not prev.done():
            prev.cancel()
        # 이전 사이클에서 회수되지 않은 완료 future가 남아있다면 버린다.
        resolved_bucket = self._resolved.get(client_id)
        if resolved_bucket is not None:
            resolved_bucket.pop(call_id, None)
        fut: asyncio.Future = loop.create_future()
        fut._oma_preempted = False  # type: ignore[attr-defined]
        bucket[call_id] = fut
        return fut

    def resolve(self, client_id: str, call_id: str, payload: dict) -> bool:
        """tool_result 도착. 대기 중이 아니거나 이미 끝난 call_id면 False(중복·지연 도착 무시)."""
        bucket = self._pending.get(client_id)
        if bucket is None:
            return False
        fut = bucket.pop(call_id, None)
        if not bucket:
            self._pending.pop(client_id, None)
        if fut is None or fut.done():
            return False
        fut.set_result(payload)
        # wait()가 아직 호출되기 전이라면 뒤늦게 회수할 수 있도록 보관한다.
        self._resolved.setdefault(client_id, {})[call_id] = fut
        return True

    async def wait(self, client_id: str, call_id: str, timeout: float) -> dict:
        """register된 call_id의 결과를 기다린다. 시간 초과면 asyncio.TimeoutError, 선점이면 ToolTurnPreempted."""
        fut = self._pending.get(client_id, {}).get(call_id)
        if fut is None:
            fut = self._resolved.get(client_id, {}).get(call_id)
        if fut is None:
            raise KeyError(call_id)
        try:
            return await asyncio.wait_for(fut, timeout)
        except asyncio.TimeoutError:
            if fut.done() and not fut.cancelled():
                # 마감과 동시에 결과가 도착한 경우 — 유실하지 않는다.
                return fut.result()
            raise
        except asyncio.CancelledError:
            # preempt()가 이 future를 취소했다면 _oma_preempted가 표시돼있다.
            # 단, wait()를 감싼 태스크 자체가 외부에서 취소된 경우(task.cancelling() > 0)에는
            # 선점 표시가 남아있더라도 원래의 CancelledError를 그대로 전파해야 한다.
            task = asyncio.current_task()
            if getattr(fut, "_oma_preempted", False) and (task is None or task.cancelling() == 0):
                raise ToolTurnPreempted() from None
            raise
        finally:
            self.discard(client_id, call_id)

    def discard(self, client_id: str, call_id: str) -> None:
        """대기표에서 항목을 제거한다(있으면). 내부 딕셔너리가 비면 client_id 자체도 제거. 멱등적."""
        bucket = self._pending.get(client_id)
        if bucket is not None:
            bucket.pop(call_id, None)
            if not bucket:
                self._pending.pop(client_id, None)
        resolved_bucket = self._resolved.get(client_id)
        if resolved_bucket is not None:
            resolved_bucket.pop(call_id, None)
            if not resolved_bucket:
                self._resolved.pop(client_id, None)

    def preempt(self, client_id: str) -> None:
        """새 chat 선점 — 이 연결의 대기 future를 전부 '선점' 표시 후 취소한다.

        항목은 여기서 제거하지 않는다. wait()가 깨어나며 finally에서(또는
        cancel_all로) 제거될 때까지 pending으로 남는다.
        """
        pending = self._pending.get(client_id, {})
        for fut in pending.values():
            if not fut.done():
                fut._oma_preempted = True  # type: ignore[attr-defined]
                fut.cancel()

    def cancel_all(self, client_id: str) -> None:
        """연결 종료 — 대기 future 전부 취소."""
        for fut in self._pending.pop(client_id, {}).values():
            if not fut.done():
                fut.cancel()
        self._resolved.pop(client_id, None)

    def pending_count(self, client_id: str) -> int:
        return len(self._pending.get(client_id, {}))


# 프로세스 전역 인스턴스 — ws_loop(리더)와 handlers/chat(대기자)이 공유한다.
tool_waiter = ToolResultWaiter()
