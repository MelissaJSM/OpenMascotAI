"""POST /api/character/generate — 관리 앱(create_app) 경로 테스트.
스펙 4차 §4-3: API 모드에서도 409로 막지 않고 concept_gen.generate로 넘긴다(oneshot 스텁)."""
import pytest

import Core.runtime.server_config as server_config
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


@pytest.fixture
def client(tmp_path, monkeypatch):
    return make_client(tmp_path, monkeypatch)


def test_concept_route_allows_api_mode(client, monkeypatch):
    from Core.manager import concept_gen
    snap = server_config.snapshot()
    server_config._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "m"})
    try:
        assert server_config.is_api_mode()

        async def fake_generate(fields, supervisor, bus):
            return {"concept": "ok"}
        monkeypatch.setattr(concept_gen, "generate", fake_generate)
        r = client.post("/api/character/generate", json={})
        assert r.status_code == 200 and r.json()["concept"] == "ok"
    finally:
        server_config._apply(snap)
