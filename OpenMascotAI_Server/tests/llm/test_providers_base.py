# tests/ai/test_providers_base.py
"""프로바이더 뼈대 — 프리셋 표·기본 URL·registry 모드 분기·캐시 무효화."""
import pytest

import Core.runtime.server_config as server_config
from Core.llm.providers import base, presets, registry


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    registry.reset()
    yield
    server_config._apply(snap)
    registry.reset()


def test_presets_cover_config_list_and_have_urls():
    assert set(presets.PRESETS) == set(server_config.API_PRESETS)
    assert presets.base_url_for("openai", "") == "https://api.openai.com/v1"
    assert presets.base_url_for("gemini", "") == "https://generativelanguage.googleapis.com/v1beta/openai"
    assert presets.base_url_for("openrouter", "") == "https://openrouter.ai/api/v1"
    assert presets.base_url_for("xai", "") == "https://api.x.ai/v1"
    assert presets.base_url_for("custom", "") == ""
    assert presets.base_url_for("openai", "http://my/v1/") == "http://my/v1"   # 사용자 값 우선·끝 슬래시 제거


def test_presets_listing_for_ui():
    rows = presets.listing()
    assert rows[0] == {"key": "openai", "label": "OpenAI", "base_url": "https://api.openai.com/v1",
                       "kind": "chat", "key_preset": "openai"}      # 2차: kind·key_preset 동반(§2-2)
    assert [r["key"] for r in rows] == list(server_config.API_PRESETS)


def test_registry_returns_local_by_default():
    server_config._apply({})
    p = registry.active()
    assert p.name == "llama_local"
    assert p.capabilities.grammar and p.capabilities.id_slot and p.capabilities.serialize
    assert registry.active() is p          # 캐시


def test_registry_switches_to_openai_compat_and_invalidates_on_change():
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "xai", "API_MODEL": "m"})
    p = registry.active()
    assert p.name == "openai_compat"
    assert not p.capabilities.grammar and not p.capabilities.id_slot and not p.capabilities.serialize
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "xai", "API_MODEL": "m2"})
    assert registry.active() is not p      # 모델이 바뀌면 새 인스턴스


def test_preload_sdk_is_a_no_op_by_default():
    """SDK를 지연 import하지 않는 프로바이더(로컬·OpenAI 호환)는 기동 워밍업에서 할 일이 없다."""
    server_config._apply({})
    assert registry.active().preload_sdk() is None
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "xai", "API_MODEL": "m"})
    assert registry.active().preload_sdk() is None


def test_purpose_constants_are_stable():
    assert base.PURPOSE_CHAT == "chat" and base.PURPOSE_JARVIS == "jarvis"
    assert base.PURPOSE_OBSERVE == "observe" and base.PURPOSE_OBSERVE_SPEAK == "observe_speak"
    assert base.PURPOSE_OBSERVE_LOOKUP == "observe_lookup" and base.PURPOSE_NOTIFICATION == "notification"
    assert base.PURPOSE_MEMORY == "memory"
