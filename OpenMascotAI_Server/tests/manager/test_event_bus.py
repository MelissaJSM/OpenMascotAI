import asyncio
import threading

from Core.manager.event_bus import EventBus


def test_publish_reaches_subscriber():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        q = bus.subscribe()
        bus.publish("status", {"overall": "stopped"})
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev == {"type": "status", "payload": {"overall": "stopped"}}
    asyncio.run(run())


def test_log_events_replay_to_late_subscriber():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        bus.publish("log", {"message": "early"})
        await asyncio.sleep(0)  # call_soon_threadsafe 소화
        q = bus.subscribe()     # 늦게 구독해도 log는 재생된다
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev["payload"]["message"] == "early"
    asyncio.run(run())


def test_non_log_events_do_not_replay():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        bus.publish("gpu", {"list": []})
        await asyncio.sleep(0)
        q = bus.subscribe()
        assert q.empty()
    asyncio.run(run())


def test_publish_from_worker_thread():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        q = bus.subscribe()
        t = threading.Thread(target=bus.publish, args=("log", {"message": "from-thread"}))
        t.start(); t.join()
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev["payload"]["message"] == "from-thread"
    asyncio.run(run())


def test_publish_before_bind_does_not_crash():
    bus = EventBus()
    bus.publish("log", {"message": "no-loop"})  # 루프 없이도 예외 없어야 함


def test_unsubscribe_stops_delivery():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        q = bus.subscribe()
        bus.unsubscribe(q)
        bus.publish("status", {})
        await asyncio.sleep(0)
        assert q.empty()
    asyncio.run(run())


def test_worker_publish_then_immediate_subscribe_no_duplicate():
    # 워커 스레드 publish 직후(팬아웃 콜백이 아직 소화되기 전) subscribe()가 끼어들어도
    # 재생 버퍼분 + 라이브분으로 같은 이벤트를 2번 받으면 안 된다.
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        t = threading.Thread(target=bus.publish, args=("log", {"message": "dup-check"}))
        t.start(); t.join()
        q = bus.subscribe()      # 팬아웃 콜백 실행 전에 구독
        await asyncio.sleep(0)   # call_soon_threadsafe 콜백 소화
        assert q.qsize() == 1
        ev = q.get_nowait()
        assert ev["payload"]["message"] == "dup-check"
        assert q.empty()
    asyncio.run(run())


def test_publish_after_loop_closed_does_not_raise():
    # is_closed() 체크와 call_soon_threadsafe 사이의 TOCTOU 대비:
    # 닫힌 루프로 publish해도 예외가 호출자에게 전파되면 안 되고,
    # log 이벤트는 재생 버퍼에는 남아야 한다.
    loop = asyncio.new_event_loop()
    bus = EventBus()
    bus.bind_loop(loop)
    loop.close()
    bus.publish("log", {"message": "closed-loop"})  # 예외가 전파되면 안 됨
    assert bus._replay[-1]["payload"]["message"] == "closed-loop"


def test_publish_toctou_runtimeerror_swallowed_and_log_kept_in_replay():
    class _ToctouLoop:
        def is_closed(self): return False
        def call_soon_threadsafe(self, cb, *a): raise RuntimeError("Event loop is closed")

    bus = EventBus()
    bus.bind_loop(_ToctouLoop())
    bus.publish("log", {"message": "toctou"})       # 예외가 전파되면 실패
    bus.publish("gpu", {"list": []})                # 비-log는 재생 버퍼 미보존
    assert [e["payload"]["message"] for e in bus._replay] == ["toctou"]


def test_subscriber_count_tracks_subscribe_and_unsubscribe():
    """관리 서버 GPU 루프는 구독자(WS 접속자)가 없으면 쉰다 — 그 판단에 쓰는 구독자 수(보고서 U16)."""
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        assert bus.subscriber_count() == 0
        q1, q2 = bus.subscribe(), bus.subscribe()
        assert bus.subscriber_count() == 2
        bus.unsubscribe(q1)
        bus.unsubscribe(q1)             # 이미 뺀 큐를 또 빼도 무해
        assert bus.subscriber_count() == 1
        bus.unsubscribe(q2)
        assert bus.subscriber_count() == 0
    asyncio.run(run())
