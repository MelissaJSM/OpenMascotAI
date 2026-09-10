"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 저장/삭제(스냅샷 마스킹), 연결 테스트, 컨셉 생성 409."""

import Core.runtime.server_config as server_config
from Core.runtime import secrets
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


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


def test_api_key_put_rejects_control_chars(tmp_path, monkeypatch):
    """개행이 든 키는 requests InvalidHeader 메시지에 키가 되비쳐 /api/llm/test 오류 문자열로 새나간다 — 400."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-a\nb"})
    assert r.status_code == 400 and "제어문자" in r.json()["detail"]
    assert secrets.has_api_key("openai") is False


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


def test_connection_test_rejects_unknown_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.post("/api/llm/test", json={"preset": "zzz", "base_url": ""})
    assert r.status_code == 400 and "zzz" in r.json()["detail"]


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


def test_config_put_publishes_status_when_server_stopped(tmp_path, monkeypatch):
    """서버가 꺼져 있어 재시작이 없어도 저장 직후 status를 발행한다 — UI 토글은 저장된 status를 따른다."""
    c = make_client(tmp_path, monkeypatch)
    published = []
    sup = c.app.state.supervisor
    monkeypatch.setattr(sup.bus, "publish", lambda type_, payload: published.append((type_, payload)))
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    assert r.status_code == 200 and r.json()["restarted"] is False
    statuses = [p for t, p in published if t == "status"]
    assert statuses and statuses[-1]["provider_mode"] == "api"
    assert statuses[-1]["llm_backend"]["label"].startswith("API")


def test_character_generate_409_in_api_mode(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    r = c.post("/api/character/generate", json={"character_name": "a", "user_name": "b", "profile": {}})
    assert r.status_code == 409 and "로컬 모드" in r.json()["detail"]


def test_api_key_routes_map_to_key_preset(tmp_path, monkeypatch):
    """openai_responses 프리셋의 키는 openai 키와 같은 자리(스펙 §2-2)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai_responses", "key": "sk-shared1234"})
    assert r.status_code == 200 and r.json()["preset"] == "openai_responses"
    assert secrets.get_api_key("openai") == "sk-shared1234"
    server_config._apply({**server_config.snapshot(), "API_PRESET": "openai_responses"})
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••1234"
    assert c.delete("/api/llm/api-key?preset=openai_responses").status_code == 200
    assert secrets.get_api_key("openai") is None


def test_presets_listing_has_kind_and_key_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert [r["key"] for r in rows] == ["openai", "openai_responses", "anthropic", "gemini", "openrouter", "groq", "custom"]
    assert rows[2]["kind"] == "anthropic" and rows[1]["key_preset"] == "openai"
