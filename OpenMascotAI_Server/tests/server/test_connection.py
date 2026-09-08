# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_connection.py
# 같은 client_id 재접속 레이스(스펙 2026-09-02 §4-5) — 옛 소켓 close, 뒤늦은 옛 disconnect가 새 등록을 지우지 않음.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from Core.server.connection import ConnectionManager, client_states


class FakeWS:
    def __init__(self):
        self.closed = False
        self.sent = []

    async def accept(self):
        pass

    async def send_json(self, obj):
        self.sent.append(obj)

    async def close(self, code=1000):
        self.closed = True


def test_reconnect_closes_old_socket_and_keeps_client_state():
    m = ConnectionManager()
    client_states.clear()
    old, new = FakeWS(), FakeWS()
    asyncio.run(m.connect(old, "c1"))
    gate = object()                                          # 게이트 인스턴스 동일성만 본다
    client_states["c1"] = {"marker": "기존 관찰 상태", "gate": gate}
    asyncio.run(m.connect(new, "c1"))
    assert old.closed is True
    assert m.active["c1"] is new
    assert client_states["c1"]["marker"] == "기존 관찰 상태"   # 같은 클라의 재접속 — 관찰 상태를 잇는다
    assert client_states["c1"]["gate"] is gate                # 발화 예산·동적 창 표도 잇는다
    client_states.clear()


def test_stale_disconnect_does_not_remove_new_connection():
    m = ConnectionManager()
    client_states.clear()
    old, new = FakeWS(), FakeWS()
    asyncio.run(m.connect(old, "c1"))
    asyncio.run(m.connect(new, "c1"))
    client_states["c1"] = {"marker": "새 연결"}
    m.disconnect("c1", old)                     # 옛 run_connection의 뒤늦은 finally
    assert m.active["c1"] is new
    assert "c1" in client_states
    m.disconnect("c1", new)                     # 진짜 종료
    assert "c1" not in m.active and "c1" not in m.last_seen and "c1" not in client_states


def test_disconnect_without_socket_removes_current():
    m = ConnectionManager()
    ws = FakeWS()
    asyncio.run(m.connect(ws, "c2"))
    m.disconnect("c2")                          # heartbeat_tick 경로(소켓 미지정)
    assert "c2" not in m.active and "c2" not in m.last_seen
