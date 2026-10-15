# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_routes_sessions.py
# 관리 API /api/sessions/*(스펙 2026-10-08 chat-sessions §5-2) — 웹 기억 탭 "대화 목록" 카드가 부른다. 라우터만 붙인 앱 + 실 tmp DB.
# DB 브라우저는 sessions 행 삭제를 막고 기억 탭으로 안내한다.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.manager import db_service
from Core.manager.routes import ALL_BUILDERS
from Core.manager.routes import sessions as sessions_routes


@pytest.fixture
def client(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    app = FastAPI()
    app.include_router(sessions_routes.build_router(SimpleNamespace()))
    return TestClient(app)


def test_router_is_registered():
    assert sessions_routes.build_router in ALL_BUILDERS


def test_session_routes_roundtrip(client):
    r = client.get("/api/sessions")
    assert r.status_code == 200 and r.json()["ok"] is True and r.json()["current_session_id"] == 1
    assert client.post("/api/sessions").json()["created"] is False
    DatabaseManager().insert_log("u", "a", "neutral", title_hint="첫 말")
    out = client.post("/api/sessions").json()
    assert out["ok"] is True and out["session_id"] == 2 and out["created"] is True and out["boundary_log_id"] == 1
    assert client.post("/api/sessions/1/switch").json() == {"ok": True, "error": None, "session_id": 1}
    assert client.put("/api/sessions/2", json={"title": " 이름 "}).json() == {"ok": True, "error": None, "title": "이름"}
    assert [s["title"] for s in client.get("/api/sessions").json()["sessions"]] == ["이름", "첫 말"]
    out = client.delete("/api/sessions/2").json()
    assert out["ok"] is True and out["current_session_id"] == 1 and out["deleted_logs"] == 0
    assert [s["id"] for s in client.get("/api/sessions").json()["sessions"]] == [1]


def test_session_routes_report_failures_as_json(client):
    assert client.post("/api/sessions/999/switch").json()["ok"] is False
    assert client.put("/api/sessions/1", json={"title": ""}).json()["ok"] is False
    assert client.put("/api/sessions/1", json={}).json()["ok"] is False
    assert client.delete("/api/sessions/999").json()["ok"] is False
    assert client.post("/api/sessions/abc/switch").status_code == 422        # 경로 int 검증은 FastAPI가


def test_deleting_the_current_session_reports_the_new_current_one(client):
    DatabaseManager().insert_log("u", "a", "neutral")
    assert client.post("/api/sessions").json()["session_id"] == 2            # 세션 2 = 현재
    out = client.delete("/api/sessions/2").json()
    assert out["ok"] is True and out["current_session_id"] == 1
    assert client.get("/api/sessions").json()["current_session_id"] == 1


def test_rename_rejects_a_non_object_body_before_the_service(client):
    assert client.put("/api/sessions/1", json=[1, 2]).status_code == 422


def test_db_browser_refuses_to_delete_session_rows(client):
    assert DatabaseManager().connect() is True
    out = db_service.browse_delete_row("sessions", 1)
    assert out["ok"] is False and "'대화 목록'" in out["error"]   # 기억 탭 카드 이름(탭별 기본 화면 5c)
    assert "sessions" in db_service._BROWSE_DELETE_GUIDE and "sessions" not in db_service._BROWSE_DELETABLE
