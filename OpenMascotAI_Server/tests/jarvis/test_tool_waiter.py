# tests/jarvis/test_tool_waiter.py
import asyncio

import pytest

from Core.jarvis.tool_waiter import ToolResultWaiter, ToolTurnPreempted


def test_resolve_delivers_payload_to_waiter():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "abc")
        assert w.resolve("c1", "abc", {"call_id": "abc", "ok": True, "output": "done"}) is True
        res = await w.wait("c1", "abc", 1)
        assert res["ok"] is True and res["output"] == "done"
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_resolve_unknown_or_duplicate_is_ignored():
    async def run():
        w = ToolResultWaiter()
        assert w.resolve("c1", "nope", {}) is False
        w.register("c1", "abc")
        assert w.resolve("c1", "abc", {"ok": True}) is True
        assert w.resolve("c1", "abc", {"ok": False}) is False   # 중복/지연 도착 무시
        assert (await w.wait("c1", "abc", 1))["ok"] is True
    asyncio.run(run())


def test_wait_times_out_and_cleans_up():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "abc")
        with pytest.raises(asyncio.TimeoutError):
            await w.wait("c1", "abc", timeout=0.05)
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_cancel_all_cancels_pending_futures_of_that_client_only():
    async def run():
        w = ToolResultWaiter()
        f1 = w.register("c1", "a")
        f2 = w.register("c2", "b")
        w.cancel_all("c1")
        assert f1.cancelled() and not f2.cancelled()
        assert w.pending_count("c1") == 0 and w.pending_count("c2") == 1
    asyncio.run(run())


def test_preempt_raises_tool_turn_preempted_in_waiter():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")

        async def waiter():
            return await w.wait("c1", "a", timeout=5)

        task = asyncio.create_task(waiter())
        await asyncio.sleep(0)
        w.preempt("c1")
        with pytest.raises(ToolTurnPreempted):
            await task
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_wait_without_register_raises_key_error():
    async def run():
        w = ToolResultWaiter()
        with pytest.raises(KeyError):
            await w.wait("c1", "zzz", timeout=0.1)
    asyncio.run(run())


def test_preempt_before_wait_enters_raises_preempted_not_keyerror():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")
        w.preempt("c1")                      # register→send→wait 사이에 새 chat이 끼어든 경우
        with pytest.raises(ToolTurnPreempted):
            await w.wait("c1", "a", timeout=1)
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_result_arriving_at_deadline_is_returned_not_lost():
    async def run():
        w = ToolResultWaiter()
        fut = w.register("c1", "a")
        fut.set_result({"ok": True, "output": "late"})   # 이미 결과가 들어간 future에 timeout=0으로 진입
        res = await w.wait("c1", "a", timeout=0)
        assert res["output"] == "late"
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_external_task_cancel_propagates_cancelled_error_and_cleans_up():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")
        task = asyncio.create_task(w.wait("c1", "a", timeout=5))
        await asyncio.sleep(0)
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_external_cancel_after_preempt_mark_is_still_cancelled_error():
    async def run():
        w = ToolResultWaiter()
        fut = w.register("c1", "a")

        async def waiter():
            return await w.wait("c1", "a", timeout=5)

        task = asyncio.create_task(waiter())
        await asyncio.sleep(0)
        fut._oma_preempted = True          # 선점 표시만 된 상태에서 태스크 자체가 취소되면
        task.cancel()
        with pytest.raises(asyncio.CancelledError):
            await task
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_stale_waiter_finally_does_not_evict_reregistered_future():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")

        async def old_waiter():
            return await w.wait("c1", "a", timeout=5)

        task = asyncio.create_task(old_waiter())
        await asyncio.sleep(0)
        w.preempt("c1")
        f2 = w.register("c1", "a")                 # 새 턴이 같은 call_id로 재등록
        with pytest.raises(ToolTurnPreempted):
            await task                             # 옛 waiter가 finally로 정리하지만 f2는 남아야 한다
        assert w.pending_count("c1") == 1
        assert w.resolve("c1", "a", {"ok": True, "output": "new"}) is True
        assert (await w.wait("c1", "a", 1))["output"] == "new"
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_reregister_displaced_waiter_sees_preempted():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")
        task = asyncio.create_task(w.wait("c1", "a", timeout=5))
        await asyncio.sleep(0)
        w.register("c1", "a")
        with pytest.raises(ToolTurnPreempted):
            await task
    asyncio.run(run())


def test_reregister_same_call_id_cancels_previous_future():
    async def run():
        w = ToolResultWaiter()
        f1 = w.register("c1", "a")
        f2 = w.register("c1", "a")
        assert f1.cancelled() and not f2.done()
        assert w.pending_count("c1") == 1
    asyncio.run(run())


def test_discard_removes_registered_entry_without_wait():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")
        w.discard("c1", "a")
        assert w.pending_count("c1") == 0
        w.discard("c1", "a")   # 멱등
    asyncio.run(run())


def test_multiple_call_ids_per_client_resolve_independently():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a"); w.register("c1", "b")
        w.resolve("c1", "b", {"ok": True, "output": "B"})
        assert (await w.wait("c1", "b", 1))["output"] == "B"
        assert w.pending_count("c1") == 1
        w.cancel_all("c1")
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_module_singleton_exists():
    from Core.jarvis.tool_waiter import tool_waiter
    assert isinstance(tool_waiter, ToolResultWaiter)
