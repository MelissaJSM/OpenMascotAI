# tests/runtime/test_server_config_api_mode.py
"""API 모드 설정 키(스펙 2026-09-10 §3-1) — 기본은 local, 정규화, 라운드트립, 컨텍스트 헬퍼."""
import pytest

import Core.runtime.server_config as server_config


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def test_defaults_are_local_mode():
    server_config._apply({})
    assert server_config.LLM.PROVIDER_MODE == "local"
    assert server_config.API.PRESET == "openai"
    assert server_config.API.BASE_URL == ""
    assert server_config.API.MODEL == ""
    assert server_config.API.CONTEXT_TOKENS == 32000
    assert server_config.is_api_mode() is False


def test_normalize_provider_mode_rejects_garbage():
    assert server_config.normalize_provider_mode("api") == "api"
    assert server_config.normalize_provider_mode(" API ") == "api"
    assert server_config.normalize_provider_mode("local") == "local"
    assert server_config.normalize_provider_mode("cloud") == "local"
    assert server_config.normalize_provider_mode(None) == "local"


def test_apply_and_snapshot_roundtrip_api_keys():
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "gemini",
                          "API_BASE_URL": "http://x/v1", "API_MODEL": "m1",
                          "API_CONTEXT_TOKENS": "32000"})
    assert server_config.is_api_mode() is True
    snap = server_config.snapshot()
    assert snap["LLM_PROVIDER_MODE"] == "api"
    assert snap["API_PRESET"] == "gemini"
    assert snap["API_BASE_URL"] == "http://x/v1"
    assert snap["API_MODEL"] == "m1"
    assert snap["API_CONTEXT_TOKENS"] == 32000
    server_config._apply(snap)
    assert server_config.snapshot() == snap


def test_unknown_preset_falls_back_to_openai_and_bad_context_to_default():
    server_config._apply({"API_PRESET": "nope", "API_CONTEXT_TOKENS": "-5"})
    assert server_config.API.PRESET == "openai"
    assert server_config.API.CONTEXT_TOKENS == 32000


def test_llm_context_tokens_follows_mode():
    server_config._apply({"CONTEXT": 12288, "API_CONTEXT_TOKENS": 200000, "LLM_PROVIDER_MODE": "local"})
    assert server_config.llm_context_tokens() == 12288
    server_config._apply({"CONTEXT": 12288, "API_CONTEXT_TOKENS": 200000, "LLM_PROVIDER_MODE": "api"})
    assert server_config.llm_context_tokens() == 200000


def test_db_to_apply_has_api_columns():
    for col, key in {"llm_provider_mode": "LLM_PROVIDER_MODE", "api_preset": "API_PRESET",
                     "api_base_url": "API_BASE_URL", "api_model": "API_MODEL",
                     "api_context_tokens": "API_CONTEXT_TOKENS"}.items():
        assert server_config.DB_TO_APPLY[col] == key


def test_llm_context_tokens_guards_bad_api_value(monkeypatch):
    server_config._apply({"CONTEXT": 12288, "LLM_PROVIDER_MODE": "api"})
    monkeypatch.setattr(server_config.API, "CONTEXT_TOKENS", "abc")
    assert server_config.llm_context_tokens() == 32000


def test_phase3_keys_defaults_and_roundtrip():
    server_config._apply({})
    assert server_config.API.PRICE_INPUT == 0.0 and server_config.API.PRICE_OUTPUT == 0.0 and server_config.API.PRICE_CACHE == 0.0
    assert server_config.API.DAILY_TOKEN_BUDGET == 0 and server_config.LLM.OBSERVE_API_CALLS_PER_HOUR == 20
    server_config._apply({"API_PRICE_INPUT": "3", "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": "0.3",
                          "API_DAILY_TOKEN_BUDGET": "200000", "OBSERVE_API_CALLS_PER_HOUR": "0"})
    snap = server_config.snapshot()
    assert snap["API_PRICE_INPUT"] == 3.0 and snap["API_PRICE_OUTPUT"] == 15.0 and snap["API_PRICE_CACHE"] == 0.3
    assert snap["API_DAILY_TOKEN_BUDGET"] == 200000 and snap["OBSERVE_API_CALLS_PER_HOUR"] == 0
    server_config._apply(snap); assert server_config.snapshot() == snap
    server_config._apply({"API_PRICE_INPUT": "-1", "API_DAILY_TOKEN_BUDGET": "abc", "OBSERVE_API_CALLS_PER_HOUR": -5})
    assert server_config.API.PRICE_INPUT == 0.0 and server_config.API.DAILY_TOKEN_BUDGET == 0 and server_config.LLM.OBSERVE_API_CALLS_PER_HOUR == 20


def test_non_negative_int_inf_falls_back_to_default():
    """JSON Infinity(float inf)·"1e400" 같은 오버플로 입력은 예외 없이 기본값(OverflowError 보강)."""
    assert server_config._non_negative_int(float("inf"), 20) == 20
    assert server_config._non_negative_int("1e400", 20) == 20
    server_config._apply({"OBSERVE_API_CALLS_PER_HOUR": float("inf"), "API_DAILY_TOKEN_BUDGET": float("inf")})
    assert server_config.LLM.OBSERVE_API_CALLS_PER_HOUR == 20
    assert server_config.API.DAILY_TOKEN_BUDGET == 0
