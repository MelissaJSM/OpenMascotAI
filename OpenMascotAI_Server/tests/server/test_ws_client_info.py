# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_client_info.py
# /ws 진입점이 쿼리의 name·kind를 등록부에 넘기는지(스펙 2026-10-13 §5-4). 접속 토큰 가드는 token만 지우고 name·kind는 진입점까지 온다;
# 진입점이 name을 읽은 뒤 서비스 대기·accept·1013 거절보다 앞서 scope 쿼리에서 지워 uvicorn 수락/거절 로그에 남지 않는다(토큰과 같은 처리).
# 순서까지 고정하려고, uvicorn이 로그 줄을 만드는 ASGI 메시지(websocket.accept·websocket.close)가 나가는 순간의 scope 쿼리를
# 앱 바깥 스파이로 기록한다 — accept/close 뒤에 지우는 구현은 통과하지 못한다.
# TestClient를 with 없이 써서 lifespan을 건너뛴다. run_connection은 바로 끝나는 가짜로 바꾼다(등록부 테스트는 그 안에서 등록 결과를 기록).
# ──────────────────────────────────────────────────────────────────────────────
import pytest
from fastapi.testclient import TestClient
from starlette.testclient import WebSocketDenialResponse
from starlette.websockets import WebSocketDisconnect

import Core.server.app as app_mod


@pytest.fixture()
def ready_services(monkeypatch):
    """서비스는 준비됐고 연결 수명(run_connection)은 등록만 풀고 바로 끝난다 — 아무것도 기록하지 않는다."""
    async def ready(timeout=120):
        return True

    async def fake_run(websocket, client_id):
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "wait_for_services", ready)
    monkeypatch.setattr(app_mod, "run_connection", fake_run)


@pytest.fixture()
def seen(monkeypatch, ready_services):
    """/ws 수락 직후의 등록부 스냅샷을 기록한다(서비스 대기 없음) — ready_services 위에 기록을 얹는다."""
    out = []

    async def fake_run(websocket, client_id):
        out.extend(app_mod.manager.snapshot())
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "run_connection", fake_run)
    return out


def test_ws_query_name_and_kind_reach_the_registry(seen):
    c = TestClient(app_mod.app, client=("192.168.0.9", 50000))
    with c.websocket_connect("/ws?client_id=t1&kind=pc&name=My%20PC") as ws:
        assert ws.receive_json() == {"op": "hello", "client_id": "t1"}
    (s,) = [x for x in seen if x["client_id"] == "t1"]
    assert s["name"] == "My PC" and s["kind"] == "pc" and s["host"] == "192.168.0.9" and s["local"] is False


def test_ws_without_name_or_kind_falls_back(seen):
    c = TestClient(app_mod.app, client=("127.0.0.1", 50000))
    with c.websocket_connect("/ws?client_id=glass-abc") as ws:
        ws.receive_json()
    (s,) = [x for x in seen if x["client_id"] == "glass-abc"]
    assert s["name"] == "" and s["kind"] == "glass" and s["local"] is True


def _spy_send_at_accept_or_close(events):
    """app을 감싸 websocket.accept/websocket.close가 전송되는 순간의 scope 쿼리를 기록한다 — uvicorn이 수락/거절 로그 줄을
    만드는 바로 그 시점이라, 그때 name이 없어야 로그에도 없다."""
    async def spy(scope, receive, send):
        async def send_spy(msg):
            if msg["type"] in ("websocket.accept", "websocket.close"):
                events.append((msg["type"], bytes(scope.get("query_string", b""))))
            await send(msg)
        await app_mod.app(scope, receive, send_spy)
    return spy


def test_ws_name_is_removed_before_accept(ready_services):
    """기기 이름은 uvicorn 수락 로그('"WebSocket /ws?…" [accepted]')에 남지 않게 accept 전에 scope 쿼리에서 지운다(토큰과 같은 처리).
    client_id·kind는 남는다."""
    events = []
    c = TestClient(_spy_send_at_accept_or_close(events), client=("127.0.0.1", 50000))
    with c.websocket_connect("/ws?client_id=t3&kind=pc&name=My%20PC") as ws:
        ws.receive_json()
    assert events == [("websocket.accept", b"client_id=t3&kind=pc")]


def test_ws_name_is_removed_before_the_1013_close_when_services_are_not_ready(monkeypatch):
    """서비스 준비 전 1013 거절 경로도 같다 — 거절 로그('… 403')에 이름이 남지 않는다."""
    async def not_ready(timeout=120):
        return False

    async def must_not_run(websocket, client_id):
        raise AssertionError("refused sockets must not reach run_connection")

    monkeypatch.setattr(app_mod, "wait_for_services", not_ready)
    monkeypatch.setattr(app_mod, "run_connection", must_not_run)
    events = []
    c = TestClient(_spy_send_at_accept_or_close(events), client=("127.0.0.1", 50000))
    with pytest.raises((WebSocketDenialResponse, WebSocketDisconnect)):
        with c.websocket_connect("/ws?client_id=t4&kind=pc&name=My%20PC"):
            pass
    assert events == [("websocket.close", b"client_id=t4&kind=pc")]
