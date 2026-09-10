"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 저장/삭제(스냅샷 마스킹), 연결 테스트, 컨셉 생성 409."""
import pytest

import Core.runtime.server_config as server_config
from Core.runtime import secrets
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


@pytest.fixture(autouse=True)
def _secrets(tmp_path, monkeypatch):
    monkeypatch.setattr(secrets, "SECRETS_PATH", str(tmp_path / "secrets.json"))
    secrets.reset_cache()


def test_presets_listing(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert rows[0]["key"] == "openai" and rows[-1]["key"] == "custom"


def test_api_key_put_delete_and_masked_in_config(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-abcdefgh"})
    assert r.status_code == 200 and r.json() == {"ok": True, "preset": "openai", "hint": "••••efgh"}
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••efgh"
    assert "sk-abcdefgh" not in c.get("/api/config").text
    r = c.delete("/api/llm/api-key?preset=openai")
    assert r.status_code == 200
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is False and cfg["API_KEY_HINT"] == ""


def test_api_key_put_rejects_empty_and_bad_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/llm/api-key", json={"preset": "openai", "key": "  "}).status_code == 400
    assert c.put("/api/llm/api-key", json={"preset": "zzz", "key": "k"}).status_code == 400


def test_config_put_ignores_api_key_fields(tmp_path, monkeypatch):
    """스냅샷에 실린 마스킹 필드가 PUT으로 되돌아와도 저장 배관에 섞이지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_KEY_SET": True, "API_KEY_HINT": "••••x", "API_MODEL": "m"})
    assert r.status_code == 200
    assert server_config.API.MODEL == "m"


def test_connection_test_success(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "k")
    monkeypatch.setattr("Core.ai.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: ["gpt-a", "gpt-b"])
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json() == {"ok": True, "models": ["gpt-a", "gpt-b"], "error": None}


def test_connection_test_without_key(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json()["ok"] is False and "키" in r.json()["error"]


def test_connection_test_unauthorized(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "bad")
    def boom(self): raise PermissionError("API 키 거부(HTTP 401)")
    monkeypatch.setattr("Core.ai.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json()["ok"] is False and "401" in r.json()["error"]


def test_config_put_rejects_custom_without_base_url(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": "", "API_MODEL": "m"})
    assert r.status_code == 400 and "base_url" in r.json()["detail"]
    assert server_config.LLM.PROVIDER_MODE == "local"      # 거부면 전역 불변


def test_config_put_rejects_api_mode_without_model(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": ""})
    assert r.status_code == 400 and "모델" in r.json()["detail"]


def test_config_put_local_mode_never_validates_api_fields(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "local", "API_PRESET": "custom", "API_BASE_URL": "", "API_MODEL": ""})
    assert r.status_code == 200


def test_character_generate_409_in_api_mode(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    r = c.post("/api/character/generate", json={"character_name": "a", "user_name": "b", "profile": {}})
    assert r.status_code == 409 and "로컬 모드" in r.json()["detail"]
