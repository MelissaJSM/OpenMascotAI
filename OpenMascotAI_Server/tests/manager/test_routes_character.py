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


def test_concept_route_error_carries_detail_i18n(client, monkeypatch):
    """거부 사유는 HTTPException과 같은 detail에 detail_i18n 템플릿 목록을 덧붙인다(웹 api.js → tErr). 원문은 tech·tech_i18n
    ('▸ 자세히'), 409는 웹이 바로 가기를 고를 code도 싣는다(스펙 2026-10-13 control-panel-ui §4-5·§6-2)."""
    from Core.manager import concept_gen
    from Core.runtime.ui_text import ui_text

    async def busy(fields, supervisor, bus):
        raise concept_gen.ConceptGenBusy(ui_text("이미 컨셉 생성이 진행 중입니다"))
    monkeypatch.setattr(concept_gen, "generate", busy)
    r = client.post("/api/character/generate", json={})
    assert r.status_code == 409
    assert r.json() == {"detail": "이미 컨셉 생성이 진행 중입니다",
                        "detail_i18n": [{"tpl": "이미 컨셉 생성이 진행 중입니다", "args": []}],
                        "code": "busy", "tech": "", "tech_i18n": None}

    async def plain(fields, supervisor, bus):
        raise concept_gen.ConceptGenError("평문")
    monkeypatch.setattr(concept_gen, "generate", plain)
    r = client.post("/api/character/generate", json={})
    assert r.status_code == 400 and r.json() == {"detail": "평문", "detail_i18n": [{"tpl": "평문", "args": []}],
                                                 "tech": "", "tech_i18n": None}
