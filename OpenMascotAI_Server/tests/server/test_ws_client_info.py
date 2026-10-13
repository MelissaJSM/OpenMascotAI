# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_client_info.py
# /ws 진입점이 쿼리의 name·kind를 등록부에 넘기는지(스펙 2026-10-13 §5-4). 접속 토큰 가드는 token 키만 지우므로 두 값은 남는다.
# name은 서비스 대기·accept·1013 거절보다 앞서 scope 쿼리에서 지워 uvicorn 수락/거절 로그에 남지 않는다(토큰과 같은 처리).
# TestClient를 with 없이 써서 lifespan을 건너뛴다. run_connection은 등록 결과만 기록하고 바로 끝낸다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest
from fastapi.testclient import TestClient
from starlette.testclient import WebSocketDenialResponse
from starlette.websockets import WebSocketDisconnect

import Core.server.app as app_mod


@pytest.fixture()
def seen(monkeypatch):
    """/ws 수락 직후의 등록부 스냅샷을 기록한다(서비스 대기 없음)."""
    out = []

    async def ready(timeout=120):
        return True

    async def fake_run(websocket, client_id):
        out.extend(app_mod.manager.snapshot())
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "wait_for_services", ready)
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


@pytest.fixture()
def queries(monkeypatch):
    """run_connection이 받는 시점의 scope 쿼리 문자열을 기록한다 — uvicorn 접근 로그가 찍는 것과 같은 값."""
    out = []

    async def ready(timeout=120):
        return True

    async def fake_run(websocket, client_id):
        out.append(websocket.scope.get("query_string", b"").decode())
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "wait_for_services", ready)
    monkeypatch.setattr(app_mod, "run_connection", fake_run)
    return out


def test_ws_name_is_removed_from_the_scope_query_before_accept(queries):
    """기기 이름은 uvicorn 접근 로그('"WebSocket /ws?…" [accepted]')에 남지 않게 accept 전에 scope 쿼리에서 지운다(토큰과 같은 처리).
    client_id·kind는 남는다."""
    c = TestClient(app_mod.app, client=("127.0.0.1", 50000))
    with c.websocket_connect("/ws?client_id=t3&kind=pc&name=My%20PC") as ws:
        ws.receive_json()
    assert queries == ["client_id=t3&kind=pc"]


def test_ws_name_is_removed_even_when_refused_before_services_are_ready(monkeypatch):
    """서비스가 준비되지 않아 1013으로 거절되는 핸드셰이크도 uvicorn이 거절 줄('"WebSocket /ws?…" 403')에 scope 쿼리를 찍으므로, 이름은
    서비스 대기·거절보다 앞서 지워야 한다. 앱 바깥에서 scope 객체를 붙잡는 스파이로 확인한다(진입점이 바꾸는 dict가 uvicorn이 로그 줄을
    만드는 것과 같은 객체다)."""
    scopes = []

    async def not_ready(timeout=120):
        return False

    async def must_not_run(websocket, client_id):
        raise AssertionError("a refused socket must not reach run_connection")

    async def spy(scope, receive, send):
        scopes.append(scope)
        await app_mod.app(scope, receive, send)

    monkeypatch.setattr(app_mod, "wait_for_services", not_ready)
    monkeypatch.setattr(app_mod, "run_connection", must_not_run)
    c = TestClient(spy, client=("127.0.0.1", 50000))
    with pytest.raises((WebSocketDenialResponse, WebSocketDisconnect)):
        with c.websocket_connect("/ws?client_id=t4&kind=pc&name=My%20PC"):
            pass
    assert scopes[0]["query_string"] == b"client_id=t4&kind=pc"
