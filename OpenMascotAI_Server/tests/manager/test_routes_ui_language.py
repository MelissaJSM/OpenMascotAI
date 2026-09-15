"""GET/PUT /api/ui-language(스펙 2026-09-15 ui-i18n §5-4) — 설정 적용 흐름(PUT /api/config·재시작)과 무관한 전용 API."""
import pytest

from Core.runtime import ui_prefs
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


@pytest.fixture
def client(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        yield c


def test_get_is_empty_before_choice(client):
    r = client.get("/api/ui-language")
    assert r.status_code == 200 and r.json() == {"language": ""}


def test_put_then_get_roundtrip(client):
    r = client.put("/api/ui-language", json={"language": "en"})
    assert r.status_code == 200 and r.json() == {"ok": True, "language": "en"}
    assert client.get("/api/ui-language").json() == {"language": "en"}
    assert ui_prefs.get_language() == "en"


@pytest.mark.parametrize("body", [{"language": "ja"}, {"language": ""}, {}])
def test_put_rejects_unknown_language(client, body):
    assert client.put("/api/ui-language", json=body).status_code == 400
    assert ui_prefs.get_language() == ""
