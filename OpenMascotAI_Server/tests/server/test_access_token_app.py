# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_access_token_app.py
# 메인 서버(3545)에 단 접속 토큰 미들웨어(보안 S2 2단계) — 켜져 있으면 다른 기기의 HTTP는 Bearer, /ws는 쿼리 token=(또는
# Bearer)이 맞아야 하고, 이 컴퓨터(루프백)는 토큰 없이 통과한다. 토큰 미들웨어는 Origin 가드를 대신하지 않고 그 바깥에 선다.
# TestClient를 with 없이 써서 lifespan을 건너뛴다. 토큰은 tests/conftest.py가 tmp로 돌린 secrets.json에만 저장한다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest
from fastapi.testclient import TestClient
from starlette.testclient import WebSocketDenialResponse
from starlette.websockets import WebSocketDisconnect

import Core.server.app as app_mod
from Core.runtime import access_guard, secrets

TOKEN = "Tok_abcdefghijklmnop1234"
REMOTE = ("192.168.0.9", 50000)
LOCAL = ("127.0.0.1", 50000)


@pytest.fixture()
def restarts(monkeypatch):
    """/restart의 백그라운드 재시작을 기록만 하게 바꾼다."""
    calls = []
    monkeypatch.setattr(app_mod, "restart_auto", lambda: calls.append("restart"))
    return calls


@pytest.fixture()
def fake_ws(monkeypatch):
    """/ws 수락 뒤 연결 수명을 대신한다 — 받은 쿼리를 기록하고 바로 끝낸다(서비스 대기 없음)."""
    seen = []

    async def ready(timeout=120):
        return True

    async def fake_run(websocket, client_id):
        seen.append((client_id, websocket.scope.get("query_string", b"").decode()))
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "wait_for_services", ready)
    monkeypatch.setattr(app_mod, "run_connection", fake_run)
    return seen


def test_token_middleware_is_outermost():
    """토큰 미들웨어가 가장 바깥이다 — 쿼리의 token=을 다른 어떤 층(Origin 거부 로그·접근 로그)보다 먼저 지운다."""
    assert app_mod.app.user_middleware[0].cls is access_guard.AccessTokenMiddleware


def test_remote_http_needs_bearer_when_token_is_on(restarts):
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=REMOTE)
    assert c.get("/health").status_code == 401
    assert c.post("/restart").status_code == 401 and restarts == []
    assert c.get("/health", headers={"Authorization": f"Bearer {TOKEN}"}).status_code in (200, 503)


def test_token_off_keeps_existing_remote_behaviour(restarts):
    """토큰을 켜지 않은 서버(기존 설치·글래스 앱)는 지금처럼 다른 기기의 요청을 받는다."""
    c = TestClient(app_mod.app, client=REMOTE)
    assert c.get("/health").status_code in (200, 503)
    assert c.post("/restart").status_code == 200 and restarts == ["restart"]


def test_loopback_needs_no_token(restarts):
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=LOCAL)
    assert c.get("/health").status_code in (200, 503)
    assert c.post("/restart").status_code == 200


def test_origin_guard_still_applies_with_a_valid_token(restarts):
    """토큰은 Origin 가드를 대신하지 않는다 — 맞는 토큰을 낸 브라우저 교차 출처 쓰기도 403."""
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=REMOTE)
    r = c.post("/restart", headers={"Authorization": f"Bearer {TOKEN}", "Origin": "http://evil.example"})
    assert r.status_code == 403 and restarts == []


def test_remote_ws_with_query_token_is_accepted_and_token_hidden(fake_ws):
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=REMOTE)
    with c.websocket_connect(f"/ws?client_id=t1&token={TOKEN}") as ws:
        assert ws.receive_json() == {"op": "hello", "client_id": "t1"}
    assert fake_ws == [("t1", "client_id=t1")]


def test_remote_ws_without_token_is_refused_before_waiting_for_services(monkeypatch):
    async def must_not_wait(timeout=120):
        raise AssertionError("refused sockets must not wait for services")

    monkeypatch.setattr(app_mod, "wait_for_services", must_not_wait)
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=REMOTE)
    with pytest.raises((WebSocketDenialResponse, WebSocketDisconnect)):
        with c.websocket_connect("/ws?client_id=t1"):
            pass


def test_loopback_ws_needs_no_token(fake_ws):
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=LOCAL)
    with c.websocket_connect("/ws?client_id=t2") as ws:
        assert ws.receive_json() == {"op": "hello", "client_id": "t2"}
