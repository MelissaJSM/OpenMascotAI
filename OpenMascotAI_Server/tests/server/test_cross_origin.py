# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_cross_origin.py
# 메인 서버(3545)의 브라우저 교차 출처 차단(보안 부록 S2 1단계) — 쓰기 요청과 /ws 수락에서 Origin이 있으면
# 관리 패널 오리진(127.0.0.1·localhost의 3990~4009)만 통과, Origin이 없으면(Unity 클라·글래스 앱) 지금처럼 통과.
# CORS 와일드카드 응답 헤더도 더는 붙지 않는다. TestClient를 with 없이 써서 lifespan을 건너뛴다.
# ──────────────────────────────────────────────────────────────────────────────
import os

import pytest
from fastapi.testclient import TestClient
from starlette.websockets import WebSocketDisconnect

import Core.server.app as app_mod
import Core.speech.audio_store as audio_store
from Core.speech import speaker_store

EVIL = {"Origin": "http://evil.example"}


@pytest.fixture()
def restarts(monkeypatch):
    """/restart의 백그라운드 재시작을 기록만 하게 바꾼다 — 테스트 프로세스를 실제로 다시 띄우지 않게."""
    calls = []
    monkeypatch.setattr(app_mod, "restart_auto", lambda: calls.append("restart"))
    return calls


@pytest.fixture()
def client():
    return TestClient(app_mod.app)


@pytest.mark.parametrize("origin", ["http://evil.example", "null", "http://127.0.0.1:8080",
                                    "https://127.0.0.1:3990", "http://localhost:4010"])
def test_restart_with_foreign_origin_is_403(client, restarts, origin):
    r = client.post("/restart", headers={"Origin": origin})
    assert r.status_code == 403
    assert restarts == []


def test_restart_without_origin_is_allowed(client, restarts):
    """Unity 클라이언트와 글래스 앱은 Origin을 보내지 않는다 — 지금처럼 동작한다."""
    r = client.post("/restart")
    assert r.status_code == 200 and r.json() == {"ok": True}
    assert restarts == ["restart"]


@pytest.mark.parametrize("origin", ["http://127.0.0.1:3990", "http://localhost:4009"])
def test_restart_from_panel_origin_is_allowed(client, restarts, origin):
    assert client.post("/restart", headers={"Origin": origin}).status_code == 200


def test_upload_and_speaker_delete_with_foreign_origin_are_403(client, tmp_path, monkeypatch):
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    cleared = []
    monkeypatch.setattr(speaker_store, "clear", lambda: cleared.append(1) or True)
    r = client.post("/upload/image", headers=EVIL, files={"file": ("a.jpg", b"\xff\xd8", "image/jpeg")})
    assert r.status_code == 403 and os.listdir(tmp_path) == []
    assert client.delete("/asr/speaker", headers=EVIL).status_code == 403 and cleared == []
    assert client.delete("/asr/speaker").status_code == 200 and cleared == [1]


def test_reads_are_not_blocked_but_carry_no_cors_allow_headers(client):
    r = client.get("/health", headers=EVIL)
    assert r.status_code in (200, 503)
    assert "access-control-allow-origin" not in r.headers
    pre = client.options("/restart", headers={**EVIL, "Access-Control-Request-Method": "POST"})
    assert "access-control-allow-origin" not in pre.headers


def test_ws_with_foreign_origin_is_rejected_before_waiting_for_services(client, monkeypatch):
    async def must_not_wait(timeout=120):
        raise AssertionError("cross-origin socket must be refused before waiting for services")

    monkeypatch.setattr(app_mod, "wait_for_services", must_not_wait)
    with pytest.raises(WebSocketDisconnect) as exc:
        with client.websocket_connect("/ws?client_id=t1", headers=EVIL):
            pass
    assert exc.value.code == 1008


def test_ws_without_origin_is_accepted(client, monkeypatch):
    async def ready(timeout=120):
        return True

    async def fake_run(websocket, client_id):
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "wait_for_services", ready)
    monkeypatch.setattr(app_mod, "run_connection", fake_run)
    with client.websocket_connect("/ws?client_id=t1") as ws:
        assert ws.receive_json() == {"op": "hello", "client_id": "t1"}


def test_main_app_has_no_wildcard_cors_middleware():
    from fastapi.middleware.cors import CORSMiddleware
    assert not [m for m in app_mod.app.user_middleware if m.cls is CORSMiddleware]
