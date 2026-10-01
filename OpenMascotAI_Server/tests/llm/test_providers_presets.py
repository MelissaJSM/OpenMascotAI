"""2차 프리셋 표(스펙 §2-2) — kind·key_preset·순서·API_PRESETS 파생·registry kind 분기·own_transport 기본값."""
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


def test_order_and_new_entries():
    assert presets._ORDER == ("openai", "openai_responses", "anthropic", "gemini", "xai", "openrouter", "custom")
    assert presets.PRESETS["openai_responses"] == {"label": "OpenAI (gpt-6 이상)", "base_url": "https://api.openai.com/v1",
                                                   "kind": "responses", "key_preset": "openai"}
    assert presets.PRESETS["anthropic"] == {"label": "Anthropic (Claude)", "base_url": "https://api.anthropic.com",
                                            "kind": "anthropic", "key_preset": "anthropic"}
    for k in ("openai", "gemini", "xai", "openrouter", "custom"):
        assert presets.PRESETS[k]["kind"] == "chat" and presets.PRESETS[k]["key_preset"] == k


def test_default_host_is_the_preset_base_url_host():
    """API 키를 묶을 호스트 — 사용자 정의는 묶지 않는다(빈 문자열)."""
    assert presets.default_host("openai") == "api.openai.com"
    assert presets.default_host("openai_responses") == "api.openai.com"
    assert presets.default_host("anthropic") == "api.anthropic.com"
    assert presets.default_host("gemini") == "generativelanguage.googleapis.com"
    assert presets.default_host("xai") == "api.x.ai"
    assert presets.default_host("openrouter") == "openrouter.ai"
    assert presets.default_host("custom") == ""
    assert presets.default_host("zzz") == ""


def test_helpers():
    assert presets.key_preset_for("openai_responses") == "openai"
    assert presets.key_preset_for("anthropic") == "anthropic"
    assert presets.key_preset_for("zzz") == "zzz"          # 모르는 값은 그대로(호출자가 검증)
    assert presets.kind_for("openai_responses") == "responses"
    assert presets.kind_for("zzz") == "chat"
    row = presets.listing()[1]
    assert row == {"key": "openai_responses", "label": "OpenAI (gpt-6 이상)",
                   "base_url": "https://api.openai.com/v1", "kind": "responses", "key_preset": "openai"}


def test_api_presets_derived_from_table():
    assert server_config.API_PRESETS == presets._ORDER
    assert server_config.normalize_api_preset("anthropic") == "anthropic"
    assert server_config.normalize_api_preset("openai_responses") == "openai_responses"


def test_base_capabilities_and_hooks():
    caps = base.Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False, count_tokens=False,
                             serialize=False, warmup=False, gate_on_health=False, requires_done=False,
                             local_tokenizer=False, http_retry=False)
    assert caps.own_transport is False                      # 기본값 False — 기존 두 프로바이더 불변
    with pytest.raises(NotImplementedError):
        base.LlmProvider().complete({}, "chat")
    with pytest.raises(NotImplementedError):
        next(base.LlmProvider().stream({}, "chat"))
    assert issubclass(base.LLMSwitchTransport, Exception)


def test_registry_dispatches_by_kind(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai_responses", "API_MODEL": "gpt-6-astra"})
    p = registry.active()
    assert p.name == "openai_responses" and p.capabilities.own_transport
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-5.2"})
    p = registry.active()
    assert p.name == "openai_compat" and not p.capabilities.own_transport


def test_registry_dispatches_anthropic(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-haiku-4-5"})
    p = registry.active()
    assert p.name == "anthropic" and p.capabilities.own_transport


def test_openai_compat_capabilities_are_per_instance(monkeypatch):
    from Core.llm.providers.openai_compat import OpenAICompatProvider, CAPS
    a = OpenAICompatProvider(preset="openai", base_url="", model="m", context_tokens=1)
    b = OpenAICompatProvider(preset="openai", base_url="", model="m", context_tokens=1)
    import dataclasses
    a.capabilities = dataclasses.replace(CAPS, own_transport=True)
    assert b.capabilities.own_transport is False and OpenAICompatProvider.capabilities.own_transport is False


def test_key_preset_is_shared_for_responses(monkeypatch):
    from Core.runtime import secrets
    seen = []
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: seen.append(preset) or "k")
    from Core.llm.providers.openai_compat import OpenAICompatProvider
    OpenAICompatProvider(preset="openai_responses", base_url="", model="m", context_tokens=1).headers()
    assert seen == ["openai"]
