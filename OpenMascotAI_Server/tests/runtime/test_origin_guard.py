# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_origin_guard.py
# 교차 출처·Host 규칙(Core/runtime/origin_guard.py, 보안 부록 S2 1단계·S8) — 관리 패널과 메인 서버가 함께 쓴다.
# Origin이 없으면(브라우저가 아닌 프로그램) 언제나 통과, 있으면 루프백만(포트 목록을 주면 http + 그 포트만).
# ──────────────────────────────────────────────────────────────────────────────
import logging

import pytest
from fastapi import FastAPI, WebSocket
from fastapi.testclient import TestClient
from starlette.websockets import WebSocketDisconnect

import openmascotai
from Core.runtime import origin_guard


@pytest.mark.parametrize("origin", [None, "", "http://127.0.0.1:8765", "http://localhost:3990",
                                    "http://[::1]:4000", "https://localhost:9000"])
def test_origin_allowed_without_ports_accepts_missing_or_loopback(origin):
    assert origin_guard.origin_allowed(origin) is True


@pytest.mark.parametrize("origin", ["null", "http://evil.example", "http://127.0.0.1.evil.example",
                                    "http://192.168.0.7:3990", "http://127.0.0.1:99999", "file://", "garbage"])
def test_origin_allowed_without_ports_rejects_other_origins(origin):
    assert origin_guard.origin_allowed(origin) is False


@pytest.mark.parametrize("origin", [None, "", "http://127.0.0.1:3990", "http://localhost:4009", "http://[::1]:3995"])
def test_origin_allowed_with_panel_ports_accepts_missing_or_panel(origin):
    assert origin_guard.origin_allowed(origin, origin_guard.PANEL_PORTS) is True


@pytest.mark.parametrize("origin", ["null", "http://127.0.0.1:8080", "http://localhost:4010", "http://localhost",
                                    "https://127.0.0.1:3990", "http://evil.example:3990"])
def test_origin_allowed_with_panel_ports_rejects_everything_else(origin):
    assert origin_guard.origin_allowed(origin, origin_guard.PANEL_PORTS) is False


def test_panel_ports_match_the_launcher_range():
    assert origin_guard.PANEL_PORTS == range(openmascotai.MANAGER_PORT_START, openmascotai.MANAGER_PORT_START + 20)


@pytest.mark.parametrize("host", [None, "", "127.0.0.1", "127.0.0.1:3990", "localhost", "LOCALHOST:4009",
                                  "[::1]", "[::1]:3990"])
def test_host_allowed_accepts_loopback_names_with_optional_port(host):
    assert origin_guard.host_allowed(host) is True


@pytest.mark.parametrize("host", ["evil.example", "evil.example:3990", "127.0.0.1.evil.example:3990",
                                  "localhost.evil.example", "192.168.0.7:3990", "testserver", "127.0.0.1:",
                                  "127.0.0.1:x", "[::1", "::1", "localhost:3990:1"])
def test_host_allowed_rejects_other_names(host):
    assert origin_guard.host_allowed(host) is False


# ── 미들웨어 ──────────────────────────────────────────────────────────────────

def _app(**options):
    app = FastAPI()

    @app.get("/r")
    async def read():
        return {"ok": True}

    @app.post("/w")
    async def write():
        return {"ok": True}

    @app.websocket("/ws")
    async def ws(websocket: WebSocket):
        await websocket.accept()
        await websocket.send_json({"op": "hello"})
        await websocket.close()

    app.add_middleware(origin_guard.OriginGuardMiddleware, logger=logging.getLogger("test.origin"), **options)
    return app


def test_middleware_blocks_foreign_origin_writes_only():
    c = TestClient(_app(ports=origin_guard.PANEL_PORTS))
    assert c.post("/w", headers={"Origin": "http://evil.example"}).status_code == 403
    assert c.post("/w").status_code == 200
    assert c.post("/w", headers={"Origin": "http://127.0.0.1:3990"}).status_code == 200
    assert c.get("/r", headers={"Origin": "http://evil.example"}).status_code == 200


def test_middleware_rejects_foreign_origin_websocket_before_accept():
    c = TestClient(_app(ports=origin_guard.PANEL_PORTS))
    with pytest.raises(WebSocketDisconnect) as exc:
        with c.websocket_connect("/ws", headers={"Origin": "http://evil.example"}):
            pass
    assert exc.value.code == 1008
    with c.websocket_connect("/ws") as ws:
        assert ws.receive_json() == {"op": "hello"}


def test_middleware_host_check_covers_every_http_method():
    """Host가 루프백 이름이 아니면 메서드와 무관하게 403 — 읽기(GET·HEAD)도 막는다."""
    app = _app(check_host=True)
    bad = TestClient(app, base_url="http://evil.example:3990")
    assert bad.get("/r").status_code == 403
    assert bad.head("/r").status_code == 403
    assert bad.post("/w").status_code == 403
    good = TestClient(app, base_url="http://127.0.0.1:3990")
    assert good.get("/r").status_code == 200 and good.post("/w").status_code == 200


def test_middleware_host_check_covers_the_websocket_too():
    """check_host면 WebSocket 핸드셰이크도 Host를 본다 — Host가 루프백 이름이 아니면 Origin이 루프백이어도 닫는다(1008).
    (WS의 Host 헤더는 절대 URL에서 온다 — TestClient base_url은 WS에 반영되지 않는다)"""
    c = TestClient(_app(check_host=True))
    with pytest.raises(WebSocketDisconnect) as exc:
        with c.websocket_connect("ws://evil.example:3990/ws", headers={"Origin": "http://127.0.0.1:3990"}):
            pass
    assert exc.value.code == 1008
    with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
        assert ws.receive_json() == {"op": "hello"}


def test_middleware_without_host_check_ignores_host():
    c = TestClient(_app(ports=origin_guard.PANEL_PORTS), base_url="http://192.168.0.7:3545")
    assert c.get("/r").status_code == 200 and c.post("/w").status_code == 200


def test_middleware_logs_rejections(caplog):
    c = TestClient(_app(ports=origin_guard.PANEL_PORTS))
    with caplog.at_level(logging.WARNING, logger="test.origin"):
        c.post("/w", headers={"Origin": "http://evil.example"})
    assert any("evil.example" in r.getMessage() and "/w" in r.getMessage() for r in caplog.records)
