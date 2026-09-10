# tests/ai/test_providers_openai_compat.py
"""OpenAI 호환 어댑터(스펙 §5) — 빠지는 필드·response_format 사다리·max_tokens 상한·샘플링·헬스."""
import pytest
import requests

import Core.runtime.server_config as server_config
from Core.ai.providers import base, openai_compat
from Core.ai.providers.openai_compat import OpenAICompatProvider


@pytest.fixture(autouse=True)
def _reset(monkeypatch):
    openai_compat.reset_schema_rung()
    monkeypatch.setattr(server_config.LLM, "TEMPERATURE", "0.7")
    monkeypatch.setattr(server_config.LLM, "TOP_P", "0.9")
    monkeypatch.setattr(server_config.LLM, "PRESENCE_PENALTY", "0.1")
    monkeypatch.setattr(server_config.LLM, "FREQUENCY_PENALTY", "0.2")
    yield
    openai_compat.reset_schema_rung()


def _p():
    return OpenAICompatProvider(preset="openai", base_url="", model="gpt-x", context_tokens=100000)


def _local_payload(**over):
    p = {"model": "gguf", "messages": [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}],
         "stream": False, "max_tokens": 6000,
         "chat_template_kwargs": {"enable_thinking": False},
         "stop": ["<eos>"], "id_slot": 0, "lora": [{"id": 0, "scale": 0.0}], "grammar": "root ::= x"}
    p.update(over)
    return p


def test_drops_local_only_fields_and_sets_model():
    out = _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)
    for k in ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar", "json_schema"):
        assert k not in out
    assert out["model"] == "gpt-x"
    assert out["messages"] == _local_payload()["messages"]


def test_original_payload_untouched():
    src = _local_payload()
    _p().transform_payload(src, base.PURPOSE_CHAT)
    assert "lora" in src and "grammar" in src


def test_max_tokens_clamped_per_purpose():
    p = _p()
    assert p.transform_payload(_local_payload(), base.PURPOSE_CHAT)["max_tokens"] == 1024
    assert p.transform_payload(_local_payload(), base.PURPOSE_OBSERVE)["max_tokens"] == 512
    assert p.transform_payload(_local_payload(), base.PURPOSE_OBSERVE_SPEAK)["max_tokens"] == 256
    assert p.transform_payload(_local_payload(), base.PURPOSE_OBSERVE_LOOKUP)["max_tokens"] == 128
    assert p.transform_payload(_local_payload(max_tokens=100), base.PURPOSE_CHAT)["max_tokens"] == 100


def test_sampling_is_always_explicit():
    out = _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)
    assert out["temperature"] == 0.7 and out["top_p"] == 0.9
    assert out["presence_penalty"] == 0.1 and out["frequency_penalty"] == 0.2
    out2 = _p().transform_payload(_local_payload(temperature=0.3), base.PURPOSE_OBSERVE)
    assert out2["temperature"] == 0.3            # 호출자가 준 값이 우선


def test_json_schema_moves_to_response_format_strict():
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"]}
    out = _p().transform_payload(_local_payload(json_schema=schema), base.PURPOSE_MEMORY)
    assert out["response_format"] == {"type": "json_schema",
                                      "json_schema": {"name": "memory", "schema": schema, "strict": True}}


def _http400(payload_had):
    r = requests.Response()
    r.status_code = 400
    return requests.HTTPError("400", response=r)


def test_retry_ladder_json_schema_to_json_object_to_prompt():
    p = _p()
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"]}
    first = p.transform_payload(_local_payload(json_schema=schema), base.PURPOSE_OBSERVE)
    second = p.retry_payload(_http400(first), first)
    assert second["response_format"] == {"type": "json_object"}
    assert second["messages"][0]["content"].endswith('JSON 객체만 출력한다. 키: a')
    assert openai_compat._schema_rung == 1
    third = p.retry_payload(_http400(second), second)
    assert "response_format" not in third
    assert third["messages"][0]["content"].endswith('JSON 객체만 출력한다. 키: a')
    assert openai_compat._schema_rung == 2
    assert p.retry_payload(_http400(third), third) is None     # 더 내려갈 단계 없음
    # 이후 요청은 처음부터 rung 2로 나간다
    later = p.transform_payload(_local_payload(json_schema=schema), base.PURPOSE_OBSERVE)
    assert "response_format" not in later and "JSON 객체만 출력한다" in later["messages"][0]["content"]


def test_retry_ignores_non_400_and_requests_without_schema():
    p = _p()
    plain = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    assert p.retry_payload(_http400(plain), plain) is None
    r = requests.Response(); r.status_code = 500
    withfmt = p.transform_payload(_local_payload(json_schema={"type": "object"}), base.PURPOSE_MEMORY)
    assert p.retry_payload(requests.HTTPError("500", response=r), withfmt) is None


def test_stream_requests_usage():
    out = _p().transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    assert out["stream_options"] == {"include_usage": True}
    assert "stream_options" not in _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)


class _Resp:
    def __init__(self, code, payload=None):
        self.status_code = code
        self._payload = payload or {}
    def json(self): return self._payload


def test_health_ok_unauthorized_down(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    monkeypatch.setattr(openai_compat.requests, "get", lambda url, headers, timeout: _Resp(200, {"data": [{"id": "a"}]}))
    assert _p().health()["status"] == "ok"
    monkeypatch.setattr(openai_compat.requests, "get", lambda url, headers, timeout: _Resp(401))
    assert _p().health()["status"] == "unauthorized"
    def boom(url, headers, timeout): raise requests.ConnectionError("x")
    monkeypatch.setattr(openai_compat.requests, "get", boom)
    assert _p().health()["status"] == "down"


def test_health_without_key_does_not_hit_network(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: None)
    def boom(*a, **k): raise AssertionError("HTTP 호출 금지")
    monkeypatch.setattr(openai_compat.requests, "get", boom)
    st = _p().health()
    assert st["status"] == "unauthorized" and "미설정" in st["detail"]


def test_health_custom_preset_without_base_url_is_error_without_network(monkeypatch):
    """사용자 정의 프리셋에 주소가 없으면 키 유무와 무관하게 error — HTTP를 치지 않는다."""
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    def boom(*a, **k): raise AssertionError("HTTP 호출 금지")
    monkeypatch.setattr(openai_compat.requests, "get", boom)
    p = OpenAICompatProvider(preset="custom", base_url="", model="m", context_tokens=8192)
    st = p.health()
    assert st["status"] == "error" and "base_url 없음" in st["detail"]
    with pytest.raises(RuntimeError, match="base_url 없음"):
        p.list_models()


def test_list_models(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    monkeypatch.setattr(openai_compat.requests, "get",
                        lambda url, headers, timeout: _Resp(200, {"data": [{"id": "b"}, {"id": "a"}]}))
    assert _p().list_models() == ["a", "b"]
