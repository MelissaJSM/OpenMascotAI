# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_loop_cancel.py
# 리더의 스트리밍 취소 — chat_cancel 즉시 처리(큐에 안 들어감), 새 chat의 스트림 선점.
# 채팅 활동 카운터(보고서 D8)의 짝 맞춤·걸러진 관찰/알림 op의 첨부 프레임 정리(보고서 A1 #14)도 여기서 본다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json

import pytest
from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.server import turn_activity
from Core.server.stream_session import stream_sessions, bg_sessions
from Core.jarvis.tool_waiter import ToolTurnPreempted, tool_waiter


class FakeWS:
    def __init__(self, frames):
        self._frames = list(frames)
        self.sent = []

    async def receive_text(self):
        if not self._frames:
            raise WebSocketDisconnect(1000)
        return self._frames.pop(0)

    async def send_json(self, obj):
        self.sent.append(obj)


def _drain(q):
    items = []
    while not q.empty():
        items.append(q.get_nowait())
    return items


def test_chat_cancel_sets_event_without_queueing():
    conn = ws_loop.ConnInfo("cid", "cid:t1")
    _, ev = stream_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "any"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert ev.is_set()
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat_cancel" not in ops     # 큐에는 들어가지 않는다 (즉답 op)


def test_new_chat_preempts_stream():
    conn = ws_loop.ConnInfo("cid", "cid:t2")
    _, ev = stream_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "새 질문"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert ev.is_set()                  # 진행 중 스트림 선점됨
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat" in ops                # 새 chat 자체는 정상 큐잉


def test_chat_cancel_without_active_stream_is_noop():
    """활성 스트리밍 턴이 없을 때 chat_cancel — 예외 없이 조용히 지나간다."""
    conn = ws_loop.ConnInfo("cid", "cid:t3")
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "ghost"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))       # 예외 없이 완료되면 통과
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat_cancel" not in ops


def test_chat_cancel_preempts_jarvis_tool_wait():
    """게이트 스펙 §2(2026-08-31)에서 chat_cancel이 스트리밍 취소와 함께 자비스 도구 대기도
    선점하도록 계약이 바뀌었다(원래 이름·검증은 '건드리지 않는다'였으나 지금은 선점됨을 확인 —
    반전된 옛 테스트 test_chat_cancel_does_not_touch_jarvis_tool_wait를 여기 병합했다).

    주의: tool_waiter.preempt()는 대기 future를 취소 표시만 하고 즉시 제거하지 않는다 —
    실제 pending 항목 제거는 wait()가 CancelledError로 깨어나며 finally에서 수행한다
    (Core/jarvis/tool_waiter.py 문서화된 계약). 따라서 pending_count가 실제로 0으로
    떨어지는 것을 확인하려면 register()만으로는 부족하고, 실제 자비스 루프처럼 wait()로
    대기 중인 컨슈머 태스크가 있어야 한다.
    """
    conn = ws_loop.ConnInfo("cid", "cid:t5")

    async def _run():
        tool_waiter.register(conn.waiter_key, "call-9")   # register()는 실행 중인 루프가 필요하다
        _, ev = stream_sessions.begin(conn.waiter_key)

        async def waiter():
            with pytest.raises(ToolTurnPreempted):
                await tool_waiter.wait(conn.waiter_key, "call-9", timeout=5)

        waiter_task = asyncio.create_task(waiter())
        await asyncio.sleep(0)      # waiter가 wait() 내부에 진입할 시간을 준다

        ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "x"}})])
        q = asyncio.Queue()
        await ws_loop._reader(ws, conn, q)
        assert ev.is_set()           # 진행 중 스트리밍 턴도 함께 취소된다
        await waiter_task            # 선점 확인(ToolTurnPreempted) + finally의 discard()가 여기서 수행된다
        assert tool_waiter.pending_count(conn.waiter_key) == 0    # 도구 대기도 선점되어 비워짐

    try:
        asyncio.run(_run())
    finally:
        tool_waiter.cancel_all(conn.waiter_key)


def test_conninfo_has_mutable_chat_gen():
    conn = ws_loop.ConnInfo("cid", "cid:g")
    assert conn.client_id == "cid" and conn.waiter_key == "cid:g" and conn.chat_gen == 0


def test_new_chat_cancels_bg_session_and_yields_memory_worker(monkeypatch):
    """스펙 §4-1 — chat 도착은 관찰·알림 턴을 취소하고 기억 추출 워커를 양보시킨다."""
    conn = ws_loop.ConnInfo("cid", "cid:t6")
    _, bg_ev = bg_sessions.begin(conn.waiter_key)
    yielded = []
    monkeypatch.setattr(ws_loop.memory_worker, "yield_to_chat", lambda: yielded.append(1))
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "q"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert bg_ev.is_set() and yielded == [1]
    assert conn.chat_gen == 1


def test_chat_cancel_cancels_bg_session():
    """사용자 중단(chat_cancel)은 진행 중 선톡(관찰·알림) 턴도 끊는다 — 재생 중인 것이 무엇이든 멈춘다
    (스펙 2026-09-10 §3-3)."""
    conn = ws_loop.ConnInfo("cid", "cid:t7")
    _, bg_ev = bg_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {}})])
    asyncio.run(ws_loop._reader(ws, conn, asyncio.Queue()))
    assert bg_ev.is_set()
    assert bg_sessions.cancel(conn.waiter_key) is False     # 레지스트리에서도 빠졌다


def test_queued_stale_chat_is_superseded_without_handler(monkeypatch):
    """S1' — 큐에 쌓인 chat A 뒤에 chat B가 도착하면 A는 핸들러를 타지 않고 superseded 종결만 받는다."""
    conn = ws_loop.ConnInfo("cid", "cid:t8")
    ran = []

    async def fake_chat(ws, c, data):
        ran.append(data["text"])

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "A", "req_id": "ra"}}),
                 json.dumps({"op": "chat", "data": {"text": "B", "req_id": "rb"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)          # 둘 다 큐에 쌓인 뒤 리더 종료(_STOP 포함)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["B"]
    ends = [f for f in ws.sent if f["op"] == "chat_end"]
    assert ends == [{"op": "chat_end", "turn_id": "", "req_id": "ra", "source": "chat",
                     "llm_response": "", "emotion": "", "segments": 0, "error": "superseded"}]


def test_run_connection_cancels_bg_session_on_socket_death(monkeypatch):
    """소켓이 죽으면 run_connection 정리가 진행 중 관찰 턴(bg_sessions)도 취소한다.
    주의: 리더가 끝나면 run_connection이 큐 백로그를 버리므로, 핸들러가 실제로 돈 뒤에 소켓이 끊기도록
    receive_text를 핸들러 완료 이벤트에 묶는다."""
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)
    seen = {}

    class GateWS(FakeWS):
        def __init__(self):
            super().__init__([json.dumps({"op": "observe", "data": {"image_id": "f"}})])
            self.handled = asyncio.Event()

        async def receive_text(self):
            if self._frames:
                return self._frames.pop(0)
            await self.handled.wait()           # 핸들러가 bg 턴을 등록한 뒤에 끊긴다
            raise WebSocketDisconnect(1000)

    async def fake_observe(ws, conn, data):
        _, ev = bg_sessions.begin(conn.waiter_key)
        seen["ev"] = ev
        ws.handled.set()

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", fake_observe)

    async def run():
        await ws_loop.run_connection(GateWS(), "c1")

    asyncio.run(run())
    assert seen["ev"].is_set()


def test_run_connection_passes_socket_to_disconnect(monkeypatch):
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    got = []
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: got.append((cid, ws)))
    ws = FakeWS([])
    asyncio.run(ws_loop.run_connection(ws, "c3"))
    assert got == [("c3", ws)]


def test_queued_observe_behind_new_chat_is_superseded(monkeypatch):
    """큐에서 대기 중이던 관찰 뒤에 chat이 도착 — 관찰은 시작하지 않고 superseded 결과 프레임만 받는다(클라 락 해제)."""
    conn = ws_loop.ConnInfo("cid", "cid:t9")
    ran = []

    async def fake_observe(ws, c, data):
        ran.append("observe")

    async def fake_chat(ws, c, data):
        ran.append("chat")

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", fake_observe)
    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "observe", "data": {"image_id": "f"}}),
                 json.dumps({"op": "chat", "data": {"text": "q"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["chat"]
    assert [f["op"] for f in ws.sent] == ["observe_result"]
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "superseded"


def test_queued_observe_without_later_chat_runs_normally(monkeypatch):
    conn = ws_loop.ConnInfo("cid", "cid:t10")
    ran = []

    async def fake_observe(ws, c, data):
        ran.append("observe")

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", fake_observe)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "q"}}),
                 json.dumps({"op": "observe", "data": {"image_id": "f"}})])
    q = asyncio.Queue()

    async def fake_chat(ws, c, data):
        ran.append("chat")

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)

    async def go():
        await ws_loop._reader(ws, conn, q)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["chat", "observe"]           # chat 뒤에 온 관찰은 그대로 돈다
    assert ws.sent == []


# ── 채팅 활동 카운터(보고서 D8) — 리더가 큐에 넣을 때 +1, 디스패처가 끝내거나 걸러낼 때 −1 ────────────────

def test_chat_counts_as_active_from_queueing_until_its_handler_ends(monkeypatch):
    """리더가 chat을 큐에 넣는 순간부터 핸들러가 끝날 때까지 활동 중이다 — 그 사이 기억 추출이 끼어들지 않게."""
    conn = ws_loop.ConnInfo("cid", "cid:a1")
    seen = []

    async def fake_chat(ws, c, data):
        seen.append(turn_activity.count())

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "q"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        assert turn_activity.count() == 1          # 큐 대기 중에도 활동으로 센다
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert seen == [1] and turn_activity.count() == 0


def test_superseded_and_failed_chats_release_activity(monkeypatch):
    """선점돼 시작도 못 한 chat·핸들러가 예외로 끝난 chat도 활동을 내린다(짝이 어긋나면 추출이 영영 미뤄진다)."""
    conn = ws_loop.ConnInfo("cid", "cid:a2")

    async def boom(ws, c, data):
        raise RuntimeError("boom")

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", boom)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "A"}}),
                 json.dumps({"op": "chat", "data": {"text": "B"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        assert turn_activity.count() == 2
        await ws_loop._dispatcher(ws, conn, q)     # A는 선점, B는 예외

    asyncio.run(go())
    assert turn_activity.count() == 0


def test_backlog_dropped_on_socket_death_releases_activity(monkeypatch):
    """소켓이 죽어 큐 백로그를 버릴 때도 그 안의 chat 몫을 내린다."""
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)

    class GateWS(FakeWS):
        """첫 chat 핸들러가 도는 동안 뒤 chat 두 건이 큐에 쌓이고, 그 직후 소켓이 끊긴다."""
        def __init__(self):
            super().__init__([json.dumps({"op": "chat", "data": {"text": "slow"}})])
            self.started = asyncio.Event()
            self.backlog = [json.dumps({"op": "chat", "data": {"text": "x"}}),
                            json.dumps({"op": "chat", "data": {"text": "y"}})]

        async def receive_text(self):
            if self._frames:
                return self._frames.pop(0)
            await self.started.wait()
            if self.backlog:
                return self.backlog.pop(0)
            raise WebSocketDisconnect(1000)

    seen = []

    async def slow_chat(ws, c, data):
        ws.started.set()
        await asyncio.sleep(0.1)                   # 리더가 백로그를 쌓고 끊길 시간
        seen.append(turn_activity.count())          # 버린 백로그 2건은 이미 내려가고 자기 몫만 남는다

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", slow_chat)
    asyncio.run(ws_loop.run_connection(GateWS(), "c1"))
    assert seen == [1] and turn_activity.count() == 0


def test_queued_observe_behind_new_chat_deletes_its_frame(monkeypatch, tmp_path):
    """세대 번호로 걸러진 관찰·알림 op는 첨부 프레임을 그 자리에서 지운다 — 예전엔 2시간 TTL까지 남았다(보고서 A1 #14)."""
    import Core.speech.audio_store as audio_store
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    (tmp_path / "f1.jpg").write_bytes(b"jpg")
    (tmp_path / "n1.jpg").write_bytes(b"jpg")
    outside = tmp_path.parent / "keep-me.jpg"
    outside.write_bytes(b"jpg")
    conn = ws_loop.ConnInfo("cid", "cid:a3")

    async def fake_chat(ws, c, data):
        pass

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    monkeypatch.setitem(ws_loop.HANDLERS, "notification", fake_chat)
    ws = FakeWS([json.dumps({"op": "observe", "data": {"image_id": "f1.jpg"}}),
                 json.dumps({"op": "notification", "data": {"image_id": "n1.jpg"}}),
                 json.dumps({"op": "observe", "data": {"image_id": "../keep-me.jpg"}}),   # 폴더 밖은 건드리지 않는다
                 json.dumps({"op": "chat", "data": {"text": "q"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert [f["op"] for f in ws.sent] == ["observe_result", "notification_result", "observe_result"]
    assert not (tmp_path / "f1.jpg").exists() and not (tmp_path / "n1.jpg").exists()
    assert outside.exists()


@pytest.mark.parametrize("bad", ["ABS", "..", ".", "", None, 5, "sub/f.jpg"])
def test_discarded_bg_frame_never_touches_files_outside_temp(monkeypatch, tmp_path, tmp_path_factory, bad):
    """걸러진 관찰·알림 op의 첨부 정리도 같은 검증 헬퍼를 쓴다 — 폴더 밖 파일과 폴더 자체는 그대로 둔다."""
    import Core.speech.audio_store as audio_store
    temp = tmp_path / "temp_images"
    temp.mkdir()
    (temp / "f.jpg").write_bytes(b"jpg")
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(temp))
    outside = tmp_path_factory.mktemp("outside") / "keep.jpg"
    outside.write_bytes(b"jpg")

    ws_loop._discard_bg_frame({"image_id": str(outside) if bad == "ABS" else bad})

    assert outside.exists() and temp.is_dir() and (temp / "f.jpg").exists()


# ── 걸러진 chat의 첨부 이미지(보고서 A1 #14 후속 — S2 검토) ────────────────────────────────
def test_superseded_chat_deletes_its_attached_images(monkeypatch, tmp_path):
    """세대 번호로 걸러진(뒤에 새 chat이 와서 시작도 못 한) chat의 첨부 이미지도 바로 지운다 — 새 chat의 것은 남는다."""
    import Core.speech.audio_store as audio_store
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    for name in ("old1.jpg", "old2.jpg", "new.jpg"):
        (tmp_path / name).write_bytes(b"jpg")
    outside = tmp_path.parent / "keep-chat.jpg"
    outside.write_bytes(b"jpg")
    conn = ws_loop.ConnInfo("cid", "cid:c1")
    ran = []

    async def fake_chat(ws, c, data):
        ran.append(data.get("text"))

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "A", "image_ids": ["old1.jpg", "old2.jpg", "../keep-chat.jpg"]}}),
                 json.dumps({"op": "chat", "data": {"text": "B", "image_ids": ["new.jpg"]}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["B"]
    assert not (tmp_path / "old1.jpg").exists() and not (tmp_path / "old2.jpg").exists()
    assert (tmp_path / "new.jpg").exists()                    # 새 chat이 쓸 첨부는 그대로(핸들러가 턴 끝에 지운다)
    assert outside.exists()


def test_backlog_chat_dropped_on_socket_death_deletes_images(monkeypatch, tmp_path):
    """소켓이 죽어 실행하지 않고 버리는 큐의 chat도 첨부 이미지를 지운다(관찰·알림 프레임과 같은 규칙)."""
    import Core.speech.audio_store as audio_store
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    (tmp_path / "late.jpg").write_bytes(b"jpg")
    q = asyncio.Queue()
    q.put_nowait(("chat", {"text": "x", "image_ids": ["late.jpg"]}, 1))
    turn_activity.begin()
    ws_loop._drop_backlog(q)
    assert not (tmp_path / "late.jpg").exists() and turn_activity.count() == 0


@pytest.mark.parametrize("ids", [None, "late.jpg", 5, ["../x.jpg", "", None, 7]])
def test_discarded_chat_images_ignore_malformed_ids(monkeypatch, tmp_path, ids):
    import Core.speech.audio_store as audio_store
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    (tmp_path / "late.jpg").write_bytes(b"jpg")
    ws_loop._discard_chat_images({"image_ids": ids})
    ws_loop._discard_chat_images("not a dict")
    assert (tmp_path / "late.jpg").exists()


# ── 아직 시작 안 한 chat의 취소(점검 2026-11-17 S-20) ──────────────────────────────────────
def test_chat_cancel_reaches_a_chat_that_is_still_queued(monkeypatch, tmp_path):
    """보낸 직후 누른 취소 — 그 chat이 아직 큐에서 기다리는 중이면(앞의 op가 끝나기 전) 진행 중 턴이 없어 예전에는 취소가
    닿지 않고 답이 끝까지 만들어졌다. 이제 디스패처가 꺼낼 때 핸들러를 타지 않고 cancelled 무방출 종결 1건으로 끝낸다.
    첨부 이미지도 그 자리에서 지우고, 채팅 활동도 내린다."""
    import Core.speech.audio_store as audio_store
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    (tmp_path / "shot.jpg").write_bytes(b"jpg")
    monkeypatch.setattr(ws_loop.memory_worker, "yield_to_chat", lambda: None)
    conn = ws_loop.ConnInfo("cid", "cid:q1")
    ran = []

    async def fake_chat(ws, c, data):
        ran.append(data["text"])

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "A", "req_id": "ra", "image_ids": ["shot.jpg"]}}),
                 json.dumps({"op": "chat_cancel", "data": {"turn_id": ""}})])
    q = asyncio.Queue()
    before = turn_activity.count()

    async def go():
        await ws_loop._reader(ws, conn, q)          # chat이 큐에 쌓인 채 취소가 도착한다
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == []
    assert [f for f in ws.sent if f["op"] == "chat_end"] == [
        {"op": "chat_end", "turn_id": "", "req_id": "ra", "source": "chat",
         "llm_response": "", "emotion": "", "segments": 0, "error": "cancelled"}]
    assert not (tmp_path / "shot.jpg").exists()
    assert turn_activity.count() == before


def test_chat_sent_after_a_cancel_still_runs(monkeypatch):
    """취소는 그때까지 받은 chat에만 닿는다 — 취소 뒤에 보낸 chat(클라는 chat_cancel → chat 순서를 지킨다)은 그대로 돈다.
    취소된 앞 chat은 세대 선점(superseded)이 먼저 걸러 종결 프레임은 지금과 같다."""
    monkeypatch.setattr(ws_loop.memory_worker, "yield_to_chat", lambda: None)
    conn = ws_loop.ConnInfo("cid", "cid:q2")
    ran = []

    async def fake_chat(ws, c, data):
        ran.append(data["text"])

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "A", "req_id": "ra"}}),
                 json.dumps({"op": "chat_cancel", "data": {}}),
                 json.dumps({"op": "chat", "data": {"text": "B", "req_id": "rb"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["B"]
    ends = [(f["req_id"], f["error"]) for f in ws.sent if f["op"] == "chat_end"]
    assert ends == [("ra", "superseded")]


def test_chat_cancel_with_nothing_queued_does_not_touch_the_next_chat(monkeypatch):
    """받은 chat이 없을 때의 취소(재생 중단 조작 등)는 뒤에 오는 chat에 영향이 없다."""
    monkeypatch.setattr(ws_loop.memory_worker, "yield_to_chat", lambda: None)
    conn = ws_loop.ConnInfo("cid", "cid:q3")
    assert conn.cancel_gen == 0
    ran = []

    async def fake_chat(ws, c, data):
        ran.append(data["text"])

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {}}),
                 json.dumps({"op": "chat", "data": {"text": "A", "req_id": "ra"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["A"] and [f for f in ws.sent if f["op"] == "chat_end"] == []
