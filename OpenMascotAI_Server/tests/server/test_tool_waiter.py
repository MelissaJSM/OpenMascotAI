# tests/server/test_tool_waiter.py
import asyncio

import pytest

from Core.server.tool_waiter import ToolResultWaiter, ToolTurnPreempted


def test_resolve_delivers_payload_to_waiter():
    async def run():
        w = ToolResultWaiter()
        fut = w.register("c1", "abc")
        assert w.resolve("c1", "abc", {"call_id": "abc", "ok": True, "output": "done"}) is True
        res = await asyncio.wait_for(fut, 1)
        assert res["ok"] is True and res["output"] == "done"
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_resolve_unknown_or_duplicate_is_ignored():
    async def run():
        w = ToolResultWaiter()
        assert w.resolve("c1", "nope", {}) is False
        fut = w.register("c1", "abc")
        assert w.resolve("c1", "abc", {"ok": True}) is True
        assert w.resolve("c1", "abc", {"ok": False}) is False   # 중복/지연 도착 무시
        assert (await fut)["ok"] is True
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
