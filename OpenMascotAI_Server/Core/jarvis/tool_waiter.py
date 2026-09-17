# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/tool_waiter.py
# 자비스 도구 왕복 대기표 — 연결(client_id)별 call_id → asyncio.Future.
# 리더 태스크(ws_loop)가 tool_result를 resolve하고, chat 핸들러가 wait한다. 스펙 §3·§6.1.
# 진입점: jarvis/turn.py(_request_tool_result가 register→wait)·server/ws_loop.py(tool_result 수신 시 resolve,
# 새 chat 도착 시 preempt, 연결 종료 시 cancel_all). 모듈 전역 tool_waiter 하나를 공유한다.
# 스레드: 전부 asyncio 이벤트 루프 스레드에서만 부른다(락 없음 — 루프 단일 스레드 전제).
# EN: Per-connection registry of pending tool round-trips (call_id -> asyncio.Future). The WS reader
#     resolves futures from tool_result frames; the chat handler awaits them. Also implements
#     preemption when a new chat arrives on the same connection. Event-loop thread only.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
from typing import Dict


class ToolTurnPreempted(Exception):
    """같은 연결에서 새 chat이 들어와 진행 중인 자비스 턴이 선점·취소됨."""


class ToolResultWaiter:
    """연결(client_id)별 call_id → asyncio.Future 대기표.

    항목은 register()로 생기고, wait()가 반환·예외 발생하거나 cancel_all()이
    호출될 때까지 살아있다. resolve()는 _pending에서 항목을 꺼내지 않고 그
    자리에서 future에 결과만 채운다 — 따라서 resolve()가 wait()보다 먼저
    도착해도(등록 직후 결과가 바로 오는 레이스) 뒤따르는 wait()가 그대로
    찾아서 회수한다. register()만 하고 wait() 전에 실패하는 호출측(예: 전송
    실패)은 반드시 discard()로 직접 정리해야 한다.

    preempt() 호출 시에도 항목을 바로 제거하지 않는다 — future에 취소 표시만
    남기고, 실제 제거는 wait()가 깨어나며 finally에서(또는 cancel_all로)
    수행한다. 따라서 pending_count() > 0은 "턴이 아직 살아있다"가 아니라
    "아직 정리되지 않은 진행 중 턴이 있다"를 뜻한다.
    """

    def __init__(self):
        """빈 대기표. client_id → {call_id → Future} 2단 딕셔너리."""
        self._pending: Dict[str, Dict[str, asyncio.Future]] = {}

    def register(self, client_id: str, call_id: str) -> asyncio.Future:
        """call_id에 대한 새 Future를 만들어 등록하고 돌려준다(실행 중인 루프에서 불러야 한다).

        같은 call_id가 아직 살아 있으면 그것을 선점 표시 후 취소한다 — 새 턴이 같은 id를 다시 쓴 경우.
        호출자는 wait()까지 못 가면 discard()로 직접 정리해야 한다(클래스 docstring 참고).
        """
        loop = asyncio.get_running_loop()
        bucket = self._pending.setdefault(client_id, {})
        prev = bucket.get(call_id)
        if prev is not None and not prev.done():
            prev._oma_preempted = True  # type: ignore[attr-defined]
            prev.cancel()
        fut: asyncio.Future = loop.create_future()
        fut._oma_preempted = False  # type: ignore[attr-defined]
        bucket[call_id] = fut
        return fut

    def resolve(self, client_id: str, call_id: str, payload: dict) -> bool:
        """tool_result 도착. 대기 중이 아니거나 이미 끝난 call_id면 False(중복·지연 도착 무시)."""
        fut = self._pending.get(client_id, {}).get(call_id)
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
            self.discard(client_id, call_id, fut)

    def discard(self, client_id: str, call_id: str, fut: asyncio.Future | None = None) -> None:
        """대기표에서 항목을 제거한다(있으면). 내부 딕셔너리가 비면 client_id 자체도 제거. 멱등적.

        fut가 주어졌는데 현재 등록된 future가 그것과 다르면(이미 새 턴이 같은
        call_id로 재등록함) 아무것도 하지 않는다 — 남의 항목을 지우지 않는다.
        """
        bucket = self._pending.get(client_id)
        if bucket is not None:
            if fut is not None and bucket.get(call_id) is not fut:
                return
            bucket.pop(call_id, None)
            if not bucket:
                self._pending.pop(client_id, None)

    def preempt(self, client_id: str) -> int:
        """새 chat 선점 — 이 연결의 대기 future를 전부 '선점' 표시 후 취소한다.
        실제로 취소한 future 개수를 반환한다(호출측이 로그 여부를 판단할 수 있게).

        항목은 여기서 제거하지 않는다. wait()가 깨어나며 finally에서(또는
        cancel_all로) 제거될 때까지 pending으로 남는다.
        """
        pending = self._pending.get(client_id, {})
        n = 0
        for fut in pending.values():
            if not fut.done():
                fut._oma_preempted = True  # type: ignore[attr-defined]
                fut.cancel()
                n += 1
        return n

    def cancel_all(self, client_id: str) -> None:
        """연결 종료 — 대기 future 전부 취소."""
        for fut in self._pending.pop(client_id, {}).values():
            if not fut.done():
                fut.cancel()

    def pending_count(self, client_id: str) -> int:
        """이 연결에 아직 정리되지 않은 항목 수(선점됐지만 wait()가 못 깨어난 것도 포함 — 클래스 docstring)."""
        return len(self._pending.get(client_id, {}))


# 프로세스 전역 인스턴스 — ws_loop(리더)와 handlers/chat(대기자)이 공유한다.
tool_waiter = ToolResultWaiter()
