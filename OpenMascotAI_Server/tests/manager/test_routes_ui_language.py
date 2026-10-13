"""GET/PUT /api/ui-language(스펙 2026-09-15 ui-i18n §5-4)·/api/ui-view('고급 설정 보기', 스펙 2026-10-13 control-panel-ui §7) — 설정 적용 흐름(PUT /api/config·재시작)과 무관한 전용 API."""
import os

import pytest

import Core.runtime.server_config as server_config
from Core.runtime import ui_prefs
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


@pytest.fixture
def client(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        yield c


def test_get_is_empty_before_choice(client):
    # DB 파일도 prefs도 없는 첫 설치 → 브라우저 언어가 정한다(스펙 §9).
    r = client.get("/api/ui-language")
    assert r.status_code == 200 and r.json() == {"language": ""}


def test_get_is_korean_for_existing_install(client):
    # DB 파일이 이미 있다 = 쓰던 설치본 → 저장값이 없어도 한국어로 답한다.
    os.makedirs(os.path.dirname(server_config.DB_PATH), exist_ok=True)
    with open(server_config.DB_PATH, "wb"):
        pass
    assert client.get("/api/ui-language").json() == {"language": "ko"}
    assert ui_prefs.get_language() == ""        # 저장은 하지 않는다 — 판정만


def test_get_explicit_choice_wins_over_existing_install(client):
    os.makedirs(os.path.dirname(server_config.DB_PATH), exist_ok=True)
    with open(server_config.DB_PATH, "wb"):
        pass
    client.put("/api/ui-language", json={"language": "en"})
    assert client.get("/api/ui-language").json() == {"language": "en"}


def test_put_then_get_roundtrip(client):
    r = client.put("/api/ui-language", json={"language": "en"})
    assert r.status_code == 200 and r.json() == {"ok": True, "language": "en"}
    assert client.get("/api/ui-language").json() == {"language": "en"}
    assert ui_prefs.get_language() == "en"


@pytest.mark.parametrize("body", [{"language": "ja"}, {"language": ""}, {}])
def test_put_rejects_unknown_language(client, body):
    assert client.put("/api/ui-language", json=body).status_code == 400
    assert ui_prefs.get_language() == ""


# ── '고급 설정 보기'(스펙 2026-10-13 control-panel-ui §7) ─────────────────────
def test_ui_view_defaults_off(client):
    r = client.get("/api/ui-view")
    assert r.status_code == 200 and r.json() == {"advanced": False}


def test_ui_view_put_then_get_roundtrip(client):
    r = client.put("/api/ui-view", json={"advanced": True})
    assert r.status_code == 200 and r.json() == {"ok": True, "advanced": True}
    assert client.get("/api/ui-view").json() == {"advanced": True}
    assert ui_prefs.show_advanced() is True
    r = client.put("/api/ui-view", json={"advanced": False})
    assert r.status_code == 200 and r.json() == {"ok": True, "advanced": False}
    assert client.get("/api/ui-view").json() == {"advanced": False}
    assert ui_prefs.show_advanced() is False


@pytest.mark.parametrize("body", [{"advanced": 1}, {"advanced": "yes"}, {}])
def test_ui_view_rejects_non_bool(client, body):
    assert client.put("/api/ui-view", json=body).status_code == 400
    assert ui_prefs.show_advanced() is False


def test_ui_view_does_not_touch_language(client):
    client.put("/api/ui-language", json={"language": "en"})
    client.put("/api/ui-view", json={"advanced": True})
    assert client.get("/api/ui-language").json() == {"language": "en"}
    client.put("/api/ui-language", json={"language": "ko"})
    assert client.get("/api/ui-view").json() == {"advanced": True}
