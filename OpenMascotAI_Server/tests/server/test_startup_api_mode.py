"""API 모드 기동(스펙 §6) — WS 게이트는 health를 기다리지 않고, 워밍업·토크나이저 로드를 생략한다."""
import asyncio

import pytest

import Core.runtime.server_config as server_config
import Core.server.app as app_mod
from Core.ai.providers import registry


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    registry.reset()
    yield
    server_config._apply(snap)
    registry.reset()


def test_check_llm_ready_true_in_api_mode_even_when_unauthorized(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    registry.reset()
    monkeypatch.setattr(app_mod, "check_llm_backend_status", lambda: {"status": "unauthorized"})
    assert asyncio.run(app_mod.check_llm_ready()) is True


def test_check_llm_ready_still_gates_local_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "local"})
    registry.reset()
    monkeypatch.setattr(app_mod, "check_llm_backend_status", lambda: {"status": "loading"})
    assert asyncio.run(app_mod.check_llm_ready()) is False


def test_warmup_core_skips_tokenizer_and_llm_in_api_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: calls.append("tok"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: calls.append("emo"))
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: calls.append("llm"))
    app_mod._warmup_core()
    assert calls == ["emo"]


def test_warmup_core_full_in_local_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "local"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: calls.append("tok"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: calls.append("emo"))
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: calls.append("llm"))
    app_mod._warmup_core()
    assert calls == ["tok", "emo", "llm"]
