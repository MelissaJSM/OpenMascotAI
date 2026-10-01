# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_health_outbound.py
# /health의 외부 전송 표시(보고서 F5) — llm_mode(local|api)·api_preset(API 모드일 때만)·web_tools·tts_enabled를 더한다.
# 기존 필드(status·version·model_name·character_name)와 준비 전 503 응답은 그대로다(추가 필드만, 구 클라 호환).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json

import Core.runtime.server_config as server_config
import Core.server.app as app_mod


def _health(monkeypatch):
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", True)
    resp = asyncio.run(app_mod.health())
    assert resp.status_code == 200
    return json.loads(resp.body)


def test_local_mode_has_no_preset_and_reports_web_and_tts(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "local")
    monkeypatch.setattr(server_config.API, "PRESET", "anthropic")
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", True)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    body = _health(monkeypatch)
    assert body["llm_mode"] == "local" and body["api_preset"] == ""
    assert body["web_tools"] is True and body["tts_enabled"] is False
    assert body["status"] == "ok" and {"version", "model_name", "character_name"} <= set(body)


def test_api_mode_reports_the_preset(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api")
    monkeypatch.setattr(server_config.API, "PRESET", "anthropic")
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 2)
    body = _health(monkeypatch)
    assert body["llm_mode"] == "api" and body["api_preset"] == "anthropic"
    assert body["web_tools"] is False and body["tts_enabled"] is True


def test_warming_up_answer_is_unchanged(monkeypatch):
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", False)
    resp = asyncio.run(app_mod.health())
    assert resp.status_code == 503 and json.loads(resp.body) == {"status": "warming_up"}
