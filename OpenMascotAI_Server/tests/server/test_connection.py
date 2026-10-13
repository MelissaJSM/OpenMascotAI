# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_connection.py
# 같은 client_id 재접속 레이스(스펙 2026-09-02 §4-5) — 옛 소켓 close, 뒤늦은 옛 disconnect가 새 등록을 지우지 않음.
# + 접속별 정보(이름·종류·접속 IP·접속 시각)·snapshot()·이름 정리·종류 폴백·루프백 판정·이름/주소 미기록(스펙 2026-10-13 §5).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import types

from Core.server.connection import ConnectionManager, client_states, clean_name, is_loopback, resolve_kind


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


# ── 접속별 정보·snapshot(스펙 2026-10-13 §5) ──────────────────────────────────
class FakeWSWithClient(FakeWS):
    """Starlette WebSocket.client(Address) 흉내 — 등록부는 host만 본다."""

    def __init__(self, host):
        super().__init__()
        self.client = types.SimpleNamespace(host=host, port=50000)


def test_connect_records_name_kind_host_and_snapshot_lists_them_in_order():
    m = ConnectionManager()
    asyncio.run(m.connect(FakeWSWithClient("192.168.0.12"), "c-pc", name="SER8", kind="pc"))
    asyncio.run(m.connect(FakeWSWithClient("127.0.0.1"), "c-here", name="DESKTOP-ABC", kind="pc"))
    snap = m.snapshot()
    assert [s["client_id"] for s in snap] == ["c-pc", "c-here"]                    # 접속 순
    first, second = snap
    assert first["name"] == "SER8" and first["kind"] == "pc" and first["host"] == "192.168.0.12" and first["local"] is False
    assert second["name"] == "DESKTOP-ABC" and second["local"] is True
    assert all(isinstance(s["age_sec"], int) and s["age_sec"] >= 0 for s in snap)
    assert all(isinstance(s["connected_at"], float) for s in snap)


def test_name_is_cleaned_and_capped():
    assert clean_name("  My\tPC\x00  name ") == "MyPC name"      # 제어문자 제거·연속 공백 한 칸·앞뒤 공백 제거
    assert clean_name("가" * 50) == "가" * 40                      # 40자 제한
    assert clean_name("a" * 39 + " b") == "a" * 39                  # 자른 뒤 끝 공백도 제거
    assert clean_name(None) == "" and clean_name("\x01\x7f") == ""


def test_kind_falls_back_to_client_id_prefix():
    assert resolve_kind("pc", "x") == "pc" and resolve_kind(" GLASS ", "x") == "glass"
    assert resolve_kind("", "glass-abc") == "glass"                 # 글래스는 아직 kind를 안 보낸다 — 접두사로
    assert resolve_kind(None, "0123abcd") == "pc"                   # 옛 PC 클라(deviceUniqueIdentifier)
    assert resolve_kind("toaster", "glass-1") == "glass" and resolve_kind("toaster", "c1") == "pc"


def test_loopback_detection():
    assert is_loopback("127.0.0.1") and is_loopback("127.5.5.5") and is_loopback("::1") and is_loopback("localhost")
    assert is_loopback("::ffff:127.0.0.1")
    assert not is_loopback("192.168.0.12") and not is_loopback("") and not is_loopback(None)


def test_socket_without_client_address_has_empty_host_and_pc_fallback():
    m = ConnectionManager()
    asyncio.run(m.connect(FakeWS(), "c1"))                          # 기존 2인자 호출 그대로 동작
    (s,) = m.snapshot()
    assert s["host"] == "" and s["local"] is False and s["name"] == "" and s["kind"] == "pc"


def test_reconnect_replaces_info_and_disconnect_clears_it():
    m = ConnectionManager()
    old, new = FakeWSWithClient("192.168.0.12"), FakeWSWithClient("192.168.0.30")
    asyncio.run(m.connect(old, "c1", name="A", kind="pc"))
    asyncio.run(m.connect(new, "c1", name="B", kind="pc"))
    assert m.info["c1"]["name"] == "B" and m.info["c1"]["host"] == "192.168.0.30"
    m.disconnect("c1", old)                      # 뒤늦은 옛 disconnect — 새 정보를 지우지 않는다
    assert "c1" in m.info
    m.disconnect("c1", new)
    assert "c1" not in m.info and m.snapshot() == []


def test_connect_does_not_log_name_or_host(caplog):
    """스펙 2026-10-13 §3 — 기기 이름·접속 주소는 로그에 남기지 않는다(진단 묶음에 System 로그 끝 300줄이 들어간다)."""
    m = ConnectionManager()
    with caplog.at_level(logging.INFO, logger="server.connection"):
        asyncio.run(m.connect(FakeWSWithClient("192.168.0.12"), "c-log", name="SER8", kind="pc"))
        m.disconnect("c-log")
    text = "\n".join(r.getMessage() for r in caplog.records)
    assert "c-log" in text                                           # 캡처가 실제로 됐다는 확인(빈 통과 방지)
    assert "SER8" not in text and "192.168.0.12" not in text
