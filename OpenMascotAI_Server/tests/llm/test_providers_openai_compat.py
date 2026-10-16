# tests/ai/test_providers_openai_compat.py
"""OpenAI 호환 어댑터(스펙 §5) — 빠지는 필드·response_format 사다리(오류 본문 분기)·추론 모델 프로필·
max_tokens 상한·샘플링·헬스·모델 목록."""
import json

import pytest
import requests

import Core.runtime.server_config as server_config
from Core.llm.providers import base, openai_compat
from Core.llm.providers.openai_compat import OpenAICompatProvider


@pytest.fixture(autouse=True)
def _sampling(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "TEMPERATURE", "0.7")
    monkeypatch.setattr(server_config.LLM, "TOP_P", "0.9")
    monkeypatch.setattr(server_config.LLM, "PRESENCE_PENALTY", "0.1")
    monkeypatch.setattr(server_config.LLM, "FREQUENCY_PENALTY", "0.2")


def _p():
    return OpenAICompatProvider(preset="openai", base_url="", model="gpt-x", context_tokens=100000)


def _local_payload(**over):
    p = {"model": "gguf", "messages": [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}],
         "stream": False, "max_tokens": 6000,
         "chat_template_kwargs": {"enable_thinking": False},
         "stop": ["<eos>"], "id_slot": 0, "lora": [{"id": 0, "scale": 0.0}], "grammar": "root ::= x"}
    p.update(over)
    return p


SCHEMA = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"]}
SCHEMA_400 = {"error": {"param": "response_format", "code": "invalid_request_error",
                        "message": "Invalid schema for response_format 'observe'"}}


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
    out = _p().transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_MEMORY)
    assert out["response_format"] == {"type": "json_schema",
                                      "json_schema": {"name": "memory", "schema": SCHEMA, "strict": True}}


def _http400(body=None):
    """HTTP 400 HTTPError. body(dict)를 주면 JSON 본문으로 실어 err.response.text로 읽힌다."""
    r = requests.Response()
    r.status_code = 400
    if isinstance(body, dict):
        r._content = json.dumps(body).encode()
    elif isinstance(body, (str, bytes)):
        r._content = body.encode() if isinstance(body, str) else body
    return requests.HTTPError("400", response=r)


# ── response_format 사다리 ───────────────────────────────────────────────────────────────────

def test_retry_ladder_json_schema_to_json_object_to_prompt():
    p = _p()                                     # 한 인스턴스로 transform→retry→retry→transform
    first = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)
    second = p.retry_payload(_http400(SCHEMA_400), first)
    assert second["response_format"] == {"type": "json_object"}
    assert second["messages"][0]["content"].endswith('JSON 객체만 출력한다. 키: a')
    assert p._schema_rung == 1
    third = p.retry_payload(_http400(SCHEMA_400), second)
    assert "response_format" not in third
    assert third["messages"][0]["content"].endswith('JSON 객체만 출력한다. 키: a')
    assert p._schema_rung == 2
    assert p.retry_payload(_http400(SCHEMA_400), third) is None     # 더 내려갈 단계 없음
    # 이후 요청은 처음부터 rung 2로 나간다
    later = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)
    assert "response_format" not in later and "JSON 객체만 출력한다" in later["messages"][0]["content"]
    # 새 인스턴스(프리셋/모델 변경 시 registry가 만든다)는 사다리가 처음부터
    assert _p()._schema_rung == 0
    assert "response_format" in _p().transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)


def test_retry_ignores_non_400_and_requests_without_schema():
    p = _p()
    plain = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    assert p.retry_payload(_http400(SCHEMA_400), plain) is None
    r = requests.Response(); r.status_code = 500
    withfmt = p.transform_payload(_local_payload(json_schema={"type": "object"}), base.PURPOSE_MEMORY)
    assert p.retry_payload(requests.HTTPError("500", response=r), withfmt) is None
    assert p._schema_rung == 0


def test_unrelated_400_does_not_step_schema_ladder():
    """컨텍스트 초과 같은 400은 response_format 탓이 아니다 — 사다리를 내리지 않는다."""
    p = _p()
    first = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)
    err = _http400({"error": {"code": "context_length_exceeded", "param": "messages",
                              "message": "This model's maximum context length is 128000 tokens"}})
    assert p.retry_payload(err, first) is None
    assert p._schema_rung == 0
    assert "response_format" in p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)


def test_schema_error_matched_by_message_without_param():
    p = _p()
    first = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)
    err = _http400({"error": {"message": "Invalid schema for response_format"}})
    second = p.retry_payload(err, first)
    assert second is not None and second["response_format"] == {"type": "json_object"}
    assert p._schema_rung == 1


def test_non_json_400_body_is_conservative():
    p = _p()
    first = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)
    assert p.retry_payload(_http400("<html>Bad Request</html>"), first) is None
    assert p.retry_payload(_http400(), first) is None                  # 본문 없음
    assert p._schema_rung == 0


# ── 추론 모델 프로필 ─────────────────────────────────────────────────────────────────────────

def test_unsupported_max_tokens_switches_to_reasoning_profile():
    p = _p()
    first = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_CHAT)
    err = _http400({"error": {"code": "unsupported_parameter", "param": "max_tokens",
                              "message": "Unsupported parameter: 'max_tokens' is not supported with this model. "
                                         "Use 'max_completion_tokens' instead."}})
    retry = p.retry_payload(err, first)
    assert retry["max_completion_tokens"] == 1024 and "max_tokens" not in retry
    for k in ("temperature", "top_p", "presence_penalty", "frequency_penalty"):
        assert k not in retry
    assert retry["response_format"] == first["response_format"]        # 사다리는 그대로
    assert p._schema_rung == 0
    # 이후 요청도 같은 프로필
    later = p.transform_payload(_local_payload(stream=True), base.PURPOSE_OBSERVE)
    assert later["max_completion_tokens"] == 512 and "max_tokens" not in later
    assert not any(k in later for k in ("temperature", "top_p", "presence_penalty", "frequency_penalty"))
    assert later["stream_options"] == {"include_usage": True}           # 프로필과 무관


def test_unsupported_temperature_by_message_switches_profile():
    """o-시리즈 실제 메시지 형태(code=unsupported_value·param=temperature)도 프로필로 잡는다."""
    p = _p()
    first = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    err = _http400({"error": {"code": "unsupported_value", "param": "temperature",
                              "message": "Unsupported value: 'temperature' does not support 0.7 with this model."}})
    retry = p.retry_payload(err, first)
    assert retry is not None and "temperature" not in retry and "max_completion_tokens" in retry
    assert p._reasoning_profile is True


def test_unsupported_stream_options_is_dropped_and_not_sent_again():
    p = _p()
    first = p.transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    assert "stream_options" in first
    err = _http400({"error": {"code": "unsupported_parameter", "param": "stream_options",
                              "message": "Unrecognized request argument supplied: stream_options"}})
    retry = p.retry_payload(err, first)
    assert retry is not None and "stream_options" not in retry
    assert retry["max_tokens"] == 1024 and "temperature" in retry        # 추론 프로필은 켜지지 않음
    later = p.transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    assert "stream_options" not in later


# ── 알 수 없는 필드(Gemini OpenAI 호환: 배열 본문 + "Unknown name") ────────────────────────────────

GEMINI_UNKNOWN = [{"error": {"code": 400, "status": "INVALID_ARGUMENT",
                             "message": 'Invalid JSON payload received. Unknown name "frequency_penalty": Cannot find field.',
                             "details": [{"@type": "type.googleapis.com/google.rpc.BadRequest",
                                          "fieldViolations": [{"description": 'Invalid JSON payload received. Unknown name "frequency_penalty": Cannot find field.'}]}]}}]


def test_parse_error_accepts_google_style_array_body():
    from Core.llm.providers.openai_compat import _parse_error
    info = _parse_error(_http400(json.dumps(GEMINI_UNKNOWN)))
    assert "Unknown name" in info["message"] and info["code"] == "400"


def test_unknown_field_is_dropped_and_not_sent_again():
    """2026-09-11 실측(gemini-3.8-flash): frequency_penalty를 "Unknown name … Cannot find field"로 거부 →
    그 필드만 빼고 재시도, 이후 요청도 생략. 추론 프로필(max_completion_tokens·샘플링 전부 생략)은 켜지 않는다."""
    p = _p()
    first = p.transform_payload(_local_payload(stream=True), base.PURPOSE_JARVIS)
    assert "frequency_penalty" in first
    retry = p.retry_payload(_http400(json.dumps(GEMINI_UNKNOWN)), first)
    assert retry is not None and "frequency_penalty" not in retry
    assert "temperature" in retry and retry["max_tokens"] == 1024 and "stream_options" in retry
    later = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    assert "frequency_penalty" not in later and "presence_penalty" in later
    # 두 번째 필드(presence_penalty)도 같은 형식으로 거부되면 사다리가 이어진다
    body2 = [{"error": {"code": 400, "message": 'Invalid JSON payload received. Unknown name "presence_penalty": Cannot find field.'}}]
    retry2 = p.retry_payload(_http400(json.dumps(body2)), retry)
    assert retry2 is not None and "presence_penalty" not in retry2 and "frequency_penalty" not in retry2


def test_unknown_field_only_drops_known_optional_keys():
    """messages·model 같은 필수 키를 "Unknown name"으로 지목하면 빼지 않고 None(다른 원인)."""
    p = _p()
    first = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    body = [{"error": {"code": 400, "message": 'Invalid JSON payload received. Unknown name "messages": Cannot find field.'}}]
    assert p.retry_payload(_http400(json.dumps(body)), first) is None


def test_openai_style_unknown_parameter_message_is_dropped_too():
    p = _p()
    first = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    err = _http400({"error": {"code": None, "param": None, "message": "Unrecognized request argument supplied: presence_penalty"}})
    retry = p.retry_payload(err, first)
    assert retry is not None and "presence_penalty" not in retry and "temperature" in retry


def test_stream_requests_usage():
    out = _p().transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    assert out["stream_options"] == {"include_usage": True}
    assert "stream_options" not in _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)


# ── 헬스·모델 목록 ──────────────────────────────────────────────────────────────────────────

class _Resp:
    def __init__(self, code, payload=None, raw=None):
        self.status_code = code
        self._payload = payload or {}
        self._raw = raw
    def json(self):
        if self._raw is not None:
            return json.loads(self._raw)
        return self._payload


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
    assert st["status"] == "unauthorized" and st["detail"] == "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"     # 인자 없는 틀은 원문 그대로(웹이 원문으로 번역한다)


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


def test_list_models_non_json_body_raises_hint(monkeypatch):
    """잘못된 base_url(HTML 200 등)이면 JSON 파싱 실패를 base_url 힌트로 바꾼다."""
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    monkeypatch.setattr(openai_compat.requests, "get",
                        lambda url, headers, timeout: _Resp(200, raw="<html>welcome</html>"))
    with pytest.raises(RuntimeError, match="JSON이 아닙니다"):
        _p().list_models()
    monkeypatch.setattr(openai_compat.requests, "get", lambda url, headers, timeout: _Resp(200, raw="[1, 2]"))
    assert _p().list_models() == []                                     # dict가 아닌 JSON은 빈 목록


def test_string_error_body_steps_schema_ladder():
    """LM Studio식 {"error": "<문자열>"} 본문도 메시지로 읽는다."""
    p = _p()
    first = p.transform_payload(_local_payload(json_schema=SCHEMA), base.PURPOSE_OBSERVE)
    err = _http400({"error": "Unsupported response_format type 'json_schema'"})
    second = p.retry_payload(err, first)
    assert second is not None and second["response_format"] == {"type": "json_object"}
    assert p._schema_rung == 1


def test_dotted_param_matches_top_level_name():
    """param이 'stream_options.include_usage'처럼 하위 경로여도 최상위 이름으로 분기한다."""
    p = _p()
    first = p.transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    err = _http400({"error": {"code": "unsupported_parameter", "param": "stream_options.include_usage",
                              "message": "Unrecognized request argument supplied"}})
    retry = p.retry_payload(err, first)
    assert retry is not None and "stream_options" not in retry
    assert p._no_stream_options is True and p._reasoning_profile is False


# ── Gemini thought_signature(도구 호출 되먹임) ─────────────────────────────────────────────────

def _msgs_with_tool_calls(extra=None):
    tc = {"id": "c1", "type": "function", "function": {"name": "open_site", "arguments": "{}"}}
    if extra is not None:
        tc["extra_content"] = extra
    return [{"role": "user", "content": "유튜브"},
            {"role": "assistant", "content": "", "tool_calls": [tc]},
            {"role": "tool", "tool_call_id": "c1", "content": "{}"}]


def test_gemini_keeps_tool_call_extra_content_but_others_strip_it():
    sig = {"google": {"thought_signature": "SIG"}}
    g = OpenAICompatProvider(preset="gemini", base_url="", model="models/gemini-3.8-flash", context_tokens=32000)
    out = g.transform_payload(_local_payload(messages=_msgs_with_tool_calls(sig)), base.PURPOSE_JARVIS)
    assert out["messages"][1]["tool_calls"][0]["extra_content"] == sig
    o = _p().transform_payload(_local_payload(messages=_msgs_with_tool_calls(sig)), base.PURPOSE_JARVIS)
    assert "extra_content" not in o["messages"][1]["tool_calls"][0]


def test_missing_thought_signature_400_retries_with_dummy_signature():
    """서명 없는 옛 히스토리(수정 전 대화·다른 프로바이더에서 넘어온 툴콜)를 되먹이면 Gemini가 400 —
    더미 서명(context_engineering_is_the_way_to_go, 검증 생략)을 붙여 재시도하고 이후 요청도 같은 규칙."""
    g = OpenAICompatProvider(preset="gemini", base_url="", model="models/gemini-3.8-flash", context_tokens=32000)
    first = g.transform_payload(_local_payload(messages=_msgs_with_tool_calls()), base.PURPOSE_JARVIS)
    body = [{"error": {"code": 400, "status": "INVALID_ARGUMENT",
                       "message": "Function call is missing a thought_signature in functionCall parts. This is required for tools to work correctly, and missing thought_signature may lead to degraded model performance."}}]
    retry = g.retry_payload(_http400(json.dumps(body)), first)
    assert retry is not None
    assert retry["messages"][1]["tool_calls"][0]["extra_content"] == {"google": {"thought_signature": "context_engineering_is_the_way_to_go"}}
    later = g.transform_payload(_local_payload(messages=_msgs_with_tool_calls()), base.PURPOSE_JARVIS)
    assert later["messages"][1]["tool_calls"][0]["extra_content"]["google"]["thought_signature"] == "context_engineering_is_the_way_to_go"
    # 진짜 서명이 있는 툴콜은 덮지 않는다
    sig = {"google": {"thought_signature": "REAL"}}
    keep = g.transform_payload(_local_payload(messages=_msgs_with_tool_calls(sig)), base.PURPOSE_JARVIS)
    assert keep["messages"][1]["tool_calls"][0]["extra_content"] == sig


def test_xai_does_not_support_parameter_camel_case_is_dropped():
    """2026-09-11 실측(xAI grok-4.6·grok-4.20-reasoning): "Model grok-4.6 does not support parameter presencePenalty." —
    camelCase 이름을 snake_case로 바꿔 그 키만 빼고 재시도, 이후 요청도 생략."""
    p = OpenAICompatProvider(preset="xai", base_url="", model="grok-4.6", context_tokens=32000)
    first = p.transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    err = _http400({"code": "Client specified an invalid argument", "error": "Model grok-4.6 does not support parameter presencePenalty."})
    retry = p.retry_payload(err, first)
    assert retry is not None and "presence_penalty" not in retry and "temperature" in retry and "stream_options" in retry
    err2 = _http400({"error": "Model grok-4.6 does not support parameter frequencyPenalty."})
    retry2 = p.retry_payload(err2, retry)
    assert retry2 is not None and "frequency_penalty" not in retry2 and "presence_penalty" not in retry2
    later = p.transform_payload(_local_payload(), base.PURPOSE_JARVIS)
    assert "presence_penalty" not in later and "frequency_penalty" not in later and "top_p" in later



def test_forced_tool_choice_passes_through_to_chat_completions():
    """허위 완료 가드 재시도의 tool_choice "required"(묶음 S13)는 chat/completions 와이어에 그대로 간다 — OpenAI 호환 표준 값이다.
    서버가 tool_choice를 모른다며 400을 주면 기존 사다리(_unknown_field, _DROPPABLE_KEYS)가 빼고 다시 보낸다(auto와 같다)."""
    tools = [{"type": "function", "function": {"name": "set_volume", "parameters": {"type": "object", "properties": {}}}}]
    out = _p().transform_payload(_local_payload(tools=tools, tool_choice="required"), base.PURPOSE_JARVIS)
    assert out["tool_choice"] == "required" and out["tools"] == tools
