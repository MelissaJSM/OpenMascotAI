"""Anthropic 어댑터(스펙 2차 §4) — 가짜 SDK 클라이언트로 변환·역변환·effort/format 사다리·refusal·스트리밍·취소·오류 매핑·헬스."""
import json
from types import SimpleNamespace as NS

import httpx2          # anthropic 1.x가 쓰는 HTTP 스택(_base_client가 httpx2를 import) — SDK 예외의 response 타입
import pytest
import requests

import Core.runtime.server_config as server_config
from Core.llm.providers import base
from Core.llm.providers.anthropic_native import (AnthropicProvider, EFFORT_BY_PURPOSE, to_anthropic_messages,
                                                to_anthropic_tools)


@pytest.fixture(autouse=True)
def _key(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")


def _p(client=None, model="claude-sonnet-5"):
    p = AnthropicProvider(preset="anthropic", base_url="", model=model, context_tokens=32000)
    if client is not None:
        p._client = lambda: client
    return p


TOOLS = [{"type": "function", "function": {"name": "set_volume", "description": "볼륨", "parameters": {"type": "object", "properties": {"level": {"type": "integer"}}, "required": ["level"]}}}]


def test_messages_conversion_system_images_and_tool_results():
    msgs = [{"role": "system", "content": "S1"}, {"role": "system", "content": "S2"},
            {"role": "user", "content": [{"type": "image_url", "image_url": {"url": "data:image/jpeg;base64,QUJD"}}, {"type": "text", "text": "뭐야"}]},
            {"role": "assistant", "content": "", "tool_calls": [{"id": "t1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}},
                                                                 {"id": "t2", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":40}'}}]},
            {"role": "tool", "tool_call_id": "t1", "content": '{"ok":true}'},
            {"role": "tool", "tool_call_id": "t2", "content": '{"ok":false}'},
            {"role": "user", "content": "고마워"}]
    system, out = to_anthropic_messages(msgs, replay=None)
    assert system == "S1\n\nS2"
    assert out[0] == {"role": "user", "content": [{"type": "image", "source": {"type": "base64", "media_type": "image/jpeg", "data": "QUJD"}}, {"type": "text", "text": "뭐야"}]}
    assert out[1] == {"role": "assistant", "content": [{"type": "tool_use", "id": "t1", "name": "set_volume", "input": {"level": 30}},
                                                       {"type": "tool_use", "id": "t2", "name": "set_volume", "input": {"level": 40}}]}
    assert out[2] == {"role": "user", "content": [{"type": "tool_result", "tool_use_id": "t1", "content": '{"ok":true}'},
                                                  {"type": "tool_result", "tool_use_id": "t2", "content": '{"ok":false}'},
                                                  {"type": "text", "text": "고마워"}]}


def test_messages_conversion_uses_replay_blocks():
    from Core.llm.providers.replay_store import ReplayStore
    replay = ReplayStore()
    original = [{"type": "thinking", "thinking": "", "signature": "sig"}, {"type": "text", "text": "볼륨 맞출게"},
                {"type": "tool_use", "id": "t1", "name": "set_volume", "input": {"level": 30}}]
    replay.remember(["t1"], original)
    msgs = [{"role": "user", "content": "볼륨"},
            {"role": "assistant", "content": "볼륨 맞출게", "tool_calls": [{"id": "t1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]},
            {"role": "tool", "tool_call_id": "t1", "content": "ok"}]
    _, out = to_anthropic_messages(msgs, replay=replay)
    assert out[1] == {"role": "assistant", "content": original}


def test_messages_conversion_skips_empty_text_and_non_data_images():
    """Anthropic은 빈 text 블록을 거부한다 — 빈 조각은 버리고, 블록이 하나도 없는 user 메시지는 보내지 않는다."""
    msgs = [{"role": "user", "content": [{"type": "text", "text": ""}, {"type": "image_url", "image_url": {"url": "https://x/a.png"}}]},
            {"role": "user", "content": ""}, {"role": "user", "content": "실제"}]
    _, out = to_anthropic_messages(msgs, replay=None)
    assert out == [{"role": "user", "content": [{"type": "text", "text": "실제"}]}]


def test_tools_conversion_and_cache_control():
    out = to_anthropic_tools(TOOLS)
    assert out[-1] == {"name": "set_volume", "description": "볼륨", "input_schema": TOOLS[0]["function"]["parameters"],
                       "cache_control": {"type": "ephemeral"}}
    assert to_anthropic_tools(None) == []


def test_build_kwargs_effort_format_temperature():
    p = _p()
    kw = p._build_kwargs({"messages": [{"role": "system", "content": "S"}, {"role": "user", "content": "hi"}], "tools": TOOLS,
                          "max_tokens": 9000, "stream": True}, "jarvis")
    assert kw["model"] == "claude-sonnet-5" and kw["max_tokens"] == 1024
    assert kw["system"] == [{"type": "text", "text": "S", "cache_control": {"type": "ephemeral"}}]
    assert kw["tool_choice"] == {"type": "auto"} and kw["tools"][0]["name"] == "set_volume"
    assert kw["output_config"] == {"effort": "medium"}
    # 샘플링은 보내지 않는다(Opus 4.7+·Sonnet 5는 400, SDK 1.x는 키워드 자체가 없다)
    assert "extra_body" not in kw and "temperature" not in kw
    assert "thinking" not in kw and "top_p" not in kw and "stream" not in kw
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    kw = p._build_kwargs({"messages": [{"role": "user", "content": "x"}], "json_schema": schema, "temperature": 0.3}, "observe")
    assert kw["output_config"] == {"effort": "low", "format": {"type": "json_schema", "schema": schema}}
    assert "extra_body" not in kw and kw["max_tokens"] == 512
    assert "system" not in kw and "tools" not in kw and "tool_choice" not in kw
    assert EFFORT_BY_PURPOSE == {"jarvis": "medium"} or EFFORT_BY_PURPOSE.get("chat") == "low"


def test_transform_payload_strips_local_keys_and_marks_purpose():
    p = _p()
    out = p.transform_payload({"messages": [], "grammar": "g", "id_slot": 0, "lora": [], "stop": ["x"],
                               "chat_template_kwargs": {}, "max_tokens": 5}, "chat")
    assert out == {"messages": [], "max_tokens": 5, "_purpose": "chat"}
    assert p.requires_key() and p.chat_url() == "https://api.anthropic.com/v1/messages"
    assert p.model_name() == "claude-sonnet-5" and p.context_tokens() == 32000


def _msg(content_blocks, stop_reason="end_turn", usage=None):
    blocks = [NS(**b) for b in content_blocks]
    for b, src in zip(blocks, content_blocks):
        b.model_dump = (lambda s=src, **kw: {k: v for k, v in s.items() if not (kw.get("exclude_none") and v is None)})
    u = NS(input_tokens=10, output_tokens=4, cache_read_input_tokens=0, cache_creation_input_tokens=0)
    if usage: [setattr(u, k, v) for k, v in usage.items()]
    return NS(content=blocks, stop_reason=stop_reason, usage=u)


class _FakeMessages:
    def __init__(self, responses): self.responses = list(responses); self.calls = []
    def create(self, **kw):
        self.calls.append(kw); r = self.responses.pop(0)
        if isinstance(r, Exception): raise r
        return r


def test_preload_sdk_imports_the_anthropic_package():
    """기동 워밍업용 — 첫 요청의 지연 import(실측 1.3~2.1초)를 미리 치른다(보고서 A1 #14)."""
    import sys
    _p().preload_sdk()
    assert "anthropic" in sys.modules


def test_usage_dict_carries_cache_write_tokens():
    """Anthropic의 input_tokens는 캐시 안 된 나머지뿐이다 — 캐시 쓰기(cache_creation_input_tokens)를 cache_write_tokens로
    따로 싣는다(보고서 D9). 0이면(캐시 미스가 아닌 연속 턴) 키를 넣지 않는다 — 캐시 읽기와 같은 규칙."""
    from Core.llm.providers.anthropic_native import _usage_dict
    u = NS(input_tokens=12, output_tokens=4, cache_read_input_tokens=0, cache_creation_input_tokens=8600)
    assert _usage_dict(u) == {"prompt_tokens": 12, "completion_tokens": 4, "cache_write_tokens": 8600}
    u = NS(input_tokens=12, output_tokens=4, cache_read_input_tokens=8600, cache_creation_input_tokens=0)
    assert _usage_dict(u) == {"prompt_tokens": 12, "completion_tokens": 4, "cache_read_input_tokens": 8600}
    assert _usage_dict(NS(input_tokens=1, output_tokens=2)) == {"prompt_tokens": 1, "completion_tokens": 2}


def test_complete_converts_blocks_usage_and_remembers(monkeypatch):
    msgs = _FakeMessages([_msg([{"type": "thinking", "thinking": "", "signature": "s"}, {"type": "text", "text": "볼륨 "},
                                {"type": "text", "text": "맞출게"}, {"type": "tool_use", "id": "t9", "name": "set_volume", "input": {"level": 30}}],
                               stop_reason="tool_use",
                               usage={"cache_read_input_tokens": 500, "cache_creation_input_tokens": 300})])
    p = _p(NS(messages=msgs))
    r = p.complete({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 100}, "jarvis")
    m = r["choices"][0]["message"]
    assert m["content"] == "볼륨 맞출게"
    assert m["tool_calls"] == [{"id": "t9", "type": "function", "function": {"name": "set_volume", "arguments": '{"level": 30}'}}]
    assert r["choices"][0]["finish_reason"] == "tool_calls"
    assert r["usage"] == {"prompt_tokens": 10, "completion_tokens": 4, "cache_read_input_tokens": 500,
                          "cache_write_tokens": 300}
    assert [b["type"] for b in p._replay.lookup(["t9"])] == ["thinking", "text", "text", "tool_use"]


def test_replay_blocks_drop_none_fields_and_sdk_only_parsed_output():
    """SDK model_dump는 citations/caller/toolset_name=None·parsed_output을 싣는다 — 되돌릴 땐 요청 스키마 필드만."""
    msgs = _FakeMessages([_msg([{"type": "text", "text": "볼륨", "citations": None, "parsed_output": None},
                                {"type": "tool_use", "id": "t5", "name": "set_volume", "input": {"level": 1}, "caller": None, "toolset_name": None}],
                               stop_reason="tool_use")])
    p = _p(NS(messages=msgs))
    p.complete({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 100}, "jarvis")
    assert p._replay.lookup(["t5"]) == [{"type": "text", "text": "볼륨"},
                                        {"type": "tool_use", "id": "t5", "name": "set_volume", "input": {"level": 1}}]


def test_complete_refusal_and_max_tokens():
    p = _p(NS(messages=_FakeMessages([_msg([], stop_reason="refusal"), _msg([{"type": "text", "text": "잘림"}], stop_reason="max_tokens")])))
    r = p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert r["choices"][0]["finish_reason"] == "refusal" and "답할 수 없어요" in r["choices"][0]["message"]["content"]
    r = p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert r["choices"][0]["finish_reason"] == "length"


def _status_error(cls, code, message, error_type="invalid_request_error"):
    """SDK 상태 오류 — 실제 Anthropic 본문 모양({"type":"error","error":{"type","message"}}, param 없음)."""
    body = {"type": "error", "error": {"type": error_type, "message": message}}
    resp = httpx2.Response(code, request=httpx2.Request("POST", "https://api.anthropic.com/v1/messages"),
                           content=json.dumps(body).encode())
    return cls(message, response=resp, body=body)


def _bad_request(message):
    import anthropic
    return _status_error(anthropic.BadRequestError, 400, message)


def test_effort_ladder_drops_effort_for_models_that_reject_it():
    msgs = _FakeMessages([_bad_request("effort is not supported for this model"),
                          _msg([{"type": "text", "text": "ok"}])])
    p = _p(NS(messages=msgs))
    assert p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")["choices"][0]["message"]["content"] == "ok"
    assert "output_config" not in msgs.calls[1] and p._effort_unsupported is True


def test_effort_ladder_matches_parent_field_message():
    """실제 Anthropic 400은 param 없이 부모 필드명만 온다 — "output_config: Extra inputs are not permitted"."""
    msgs = _FakeMessages([_bad_request("output_config: Extra inputs are not permitted"), _msg([{"type": "text", "text": "ok"}])])
    p = _p(NS(messages=msgs))
    p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert "output_config" not in msgs.calls[1] and p._effort_unsupported and not p._format_unsupported


def test_known_effort_rejecting_models_are_seeded():
    """Haiku 4.5·Sonnet 4.5는 effort를 거부한다고 알려져 있다 — 첫 요청부터 빼되 format은 그대로 보낸다."""
    msgs = _FakeMessages([_msg([{"type": "text", "text": "ok"}]), _msg([{"type": "text", "text": '{"a":"1"}'}])])
    p = _p(NS(messages=msgs), model="claude-haiku-4-5")
    assert p._effort_unsupported is True
    p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "jarvis")
    assert "output_config" not in msgs.calls[0]
    schema = {"type": "object", "properties": {"a": {"type": "string"}}}
    p.complete({"messages": [{"role": "user", "content": "x"}], "json_schema": schema, "max_tokens": 5}, "observe")
    assert msgs.calls[1]["output_config"] == {"format": {"type": "json_schema", "schema": schema}}
    assert _p(model="claude-sonnet-4-5")._effort_unsupported and not _p(model="claude-sonnet-4-6")._effort_unsupported


def test_format_ladder_drops_format_and_adds_instruction():
    msgs = _FakeMessages([_bad_request("output_config.format: json_schema is not supported for this model"),
                          _msg([{"type": "text", "text": '{"a":"1"}'}])])
    p = _p(NS(messages=msgs))
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    r = p.complete({"messages": [{"role": "system", "content": "S"}, {"role": "user", "content": "x"}], "json_schema": schema, "max_tokens": 5}, "memory")
    assert r["choices"][0]["message"]["content"] == '{"a":"1"}'
    assert "format" not in msgs.calls[1]["output_config"] and "JSON 객체만" in msgs.calls[1]["system"][0]["text"]


def test_format_ladder_after_effort_dropped_uses_parent_field():
    """effort를 이미 뺀 뒤의 "output_config: …"는 남은 게 format뿐이니 format 칸으로."""
    msgs = _FakeMessages([_bad_request("output_config: Extra inputs are not permitted"), _msg([{"type": "text", "text": "{}"}])])
    p = _p(NS(messages=msgs), model="claude-haiku-4-5")
    p.complete({"messages": [{"role": "user", "content": "x"}], "json_schema": {"type": "object", "properties": {}}, "max_tokens": 5}, "observe")
    assert p._format_unsupported and "output_config" not in msgs.calls[1] and "JSON 객체만" in msgs.calls[1]["system"][0]["text"]


def test_unrelated_400_propagates_with_message():
    msgs = _FakeMessages([_bad_request("messages: first message must use the user role")])
    p = _p(NS(messages=msgs))
    with pytest.raises(RuntimeError, match="400"):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert len(msgs.calls) == 1 and not p._effort_unsupported and not p._format_unsupported


def test_image_format_400_is_not_mistaken_for_format_ladder():
    """맨몸 "format"은 안 본다 — "unsupported image format"은 그대로 전파, _format_unsupported 유지."""
    msgs = _FakeMessages([_bad_request("messages.0.content.0.image.source: unsupported image format")])
    p = _p(NS(messages=msgs))
    with pytest.raises(RuntimeError, match="unsupported image format"):
        p.complete({"messages": [{"role": "user", "content": "x"}], "json_schema": {"type": "object"}, "max_tokens": 5}, "observe")
    assert p._format_unsupported is False and len(msgs.calls) == 1


def test_non_400_status_and_connection_errors_map_to_runtime_error():
    import anthropic
    msgs = _FakeMessages([_status_error(anthropic.RateLimitError, 429, "rate limited", "rate_limit_error"),
                          anthropic.APIConnectionError(request=httpx2.Request("POST", "https://api.anthropic.com/v1/messages"))])
    p = _p(NS(messages=msgs))
    with pytest.raises(RuntimeError, match="429"):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    with pytest.raises(RuntimeError, match="연결 실패"):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


def test_sdk_timeout_maps_to_builtin_timeout_error():
    """APITimeoutError(APIConnectionError의 하위)는 연결 실패 RuntimeError가 아니라 builtin TimeoutError —
    concept_gen이 HTTP 경로(requests.Timeout)와 같은 시간 초과 문구로 매핑한다."""
    import anthropic
    msgs = _FakeMessages([anthropic.APITimeoutError(request=httpx2.Request("POST", "https://api.anthropic.com/v1/messages"))])
    p = _p(NS(messages=msgs))
    with pytest.raises(TimeoutError, match="시간 초과") as ei:
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert not isinstance(ei.value, RuntimeError) and isinstance(ei.value.__cause__, anthropic.APITimeoutError)


def test_client_is_rebuilt_when_key_changes(monkeypatch):
    import anthropic
    from Core.runtime import secrets
    built = []
    monkeypatch.setattr(anthropic, "Anthropic", lambda **kw: built.append(kw) or NS(messages=None, key=kw["api_key"]))
    p = _p()
    a = p._client(); assert a is p._client() and built[-1]["api_key"] == "k" and len(built) == 1
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k2")
    b = p._client()
    assert b is not a and len(built) == 2 and built[-1]["api_key"] == "k2" and b is p._client()
    assert built[-1]["base_url"] == "https://api.anthropic.com" and built[-1]["max_retries"] == 2


def test_auth_error_maps_to_unauthorized():
    import anthropic
    resp = requests.Response(); resp.status_code = 401; resp._content = b'{"error":{"message":"invalid x-api-key"}}'
    msgs = _FakeMessages([anthropic.AuthenticationError("bad", response=resp, body=None)])
    p = _p(NS(messages=msgs))
    with pytest.raises(base.LLMUnauthorized):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


def test_missing_key_raises_unauthorized_without_sdk(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: None)
    p = _p()
    with pytest.raises(base.LLMUnauthorized):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


class _FakeStream:
    def __init__(self, events, final): self._events = events; self._final = final; self.closed = False
    def __enter__(self): return self
    def __exit__(self, *a): self.closed = True; return False
    def __iter__(self): return iter(self._events)
    def get_final_message(self): return self._final


def test_stream_events_to_deltas():
    events = [NS(type="message_start"),
              NS(type="content_block_start", index=0, content_block=NS(type="text")),
              NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="안")),
              NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="녕")),
              NS(type="content_block_start", index=1, content_block=NS(type="tool_use", id="t3", name="set_volume")),
              NS(type="content_block_delta", index=1, delta=NS(type="input_json_delta", partial_json='{"level"')),
              NS(type="content_block_delta", index=1, delta=NS(type="input_json_delta", partial_json=':30}')),
              NS(type="message_delta", delta=NS(stop_reason="tool_use"), usage=NS(output_tokens=3)),
              NS(type="message_stop")]
    final = _msg([{"type": "text", "text": "안녕"}, {"type": "tool_use", "id": "t3", "name": "set_volume", "input": {"level": 30}}], "tool_use")
    fake = NS(messages=NS(stream=lambda **kw: _FakeStream(events, final)))
    p = _p(fake)
    deltas = list(p.stream({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 50, "stream": True}, "jarvis"))
    assert deltas[0] == {"content": "안"} and deltas[1] == {"content": "녕"}
    assert deltas[2] == {"tool_calls": [{"index": 0, "id": "t3", "type": "function", "function": {"name": "set_volume", "arguments": ""}}]}
    assert deltas[3] == {"tool_calls": [{"index": 0, "function": {"arguments": '{"level"'}}]}
    assert deltas[-1]["finish_reason"] == "tool_calls" and deltas[-1]["usage"]["prompt_tokens"] == 10
    assert p._replay.lookup(["t3"]) is not None


def test_stream_cancel_closes_quietly():
    import threading
    events = [NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="a")),
              NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="b"))]
    fs = _FakeStream(events, _msg([{"type": "text", "text": "ab"}]))
    fake = NS(messages=NS(stream=lambda **kw: fs))
    p = _p(fake); ev = threading.Event(); got = []
    for d in p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat", cancel=ev):
        got.append(d); ev.set()
    assert got == [{"content": "a"}] and fs.closed


def test_stream_mid_iteration_api_error_maps_to_runtime_error():
    import anthropic
    def events():
        yield NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="a"))
        raise anthropic.APIConnectionError(request=httpx2.Request("POST", "https://api.anthropic.com/v1/messages"))
    fs = _FakeStream(events(), None)
    p = _p(NS(messages=NS(stream=lambda **kw: fs)))
    got = []
    with pytest.raises(RuntimeError, match="스트림 오류"):
        for d in p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat"):
            got.append(d)
    assert got == [{"content": "a"}] and fs.closed


def test_stream_ladder_catches_400_raised_on_enter():
    """SDK는 messages.stream()이 아니라 컨텍스트 진입(__enter__)에서 HTTP 요청을 보낸다 — 사다리가 그 400도 잡아야 한다."""
    class _Rejecting:
        def __enter__(self): raise _bad_request("effort is not supported")
        def __exit__(self, *a): return False
    calls = []
    good = _FakeStream([NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="ok"))],
                       _msg([{"type": "text", "text": "ok"}]))
    def stream(**kw):
        calls.append(kw); return _Rejecting() if len(calls) == 1 else good
    p = _p(NS(messages=NS(stream=stream)))
    deltas = list(p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat"))
    assert deltas[0] == {"content": "ok"} and deltas[-1]["finish_reason"] == "stop"
    assert "output_config" not in calls[1] and p._effort_unsupported and good.closed


def test_stream_refusal_yields_refusal_text():
    fs = _FakeStream([NS(type="message_delta", delta=NS(stop_reason="refusal"), usage=NS(output_tokens=0))],
                     _msg([], stop_reason="refusal"))
    p = _p(NS(messages=NS(stream=lambda **kw: fs)))
    deltas = list(p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat"))
    assert "답할 수 없어요" in deltas[0]["content"] and deltas[-1]["finish_reason"] == "refusal"


class _R:
    def __init__(self, code, payload=None): self.status_code = code; self._payload = payload or {}
    def json(self): return self._payload


def test_health_and_list_models_use_requests_with_anthropic_headers(monkeypatch):
    p = _p()
    seen = {}
    def get(url, headers, timeout): seen.update(url=url, headers=headers); return _R(200, {"data": [{"id": "claude-sonnet-5"}, {"id": "claude-haiku-4-5"}]})
    from Core.llm.providers import anthropic_native
    monkeypatch.setattr(anthropic_native.requests, "get", get)
    assert p.health()["status"] == "ok" and p.list_models() == ["claude-haiku-4-5", "claude-sonnet-5"]
    assert seen["url"] == "https://api.anthropic.com/v1/models"
    assert seen["headers"]["x-api-key"] == "k" and seen["headers"]["anthropic-version"] == "2023-06-01"
    monkeypatch.setattr(anthropic_native.requests, "get", lambda url, headers, timeout: _R(401))
    assert p.health()["status"] == "unauthorized"
    with pytest.raises(PermissionError):
        p.list_models()


def test_health_without_key_or_unreachable(monkeypatch):
    from Core.llm.providers import anthropic_native
    p = _p()
    def boom(url, headers, timeout): raise requests.ConnectionError("no route")
    monkeypatch.setattr(anthropic_native.requests, "get", boom)
    assert p.health()["status"] == "down"
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: None)
    assert p.health()["status"] == "unauthorized" and p.headers() == {}


def test_manager_import_does_not_load_sdk():
    import subprocess, sys
    code = ("import sys; import Core.manager.app; from Core.llm.providers import oneshot; from Core.llm.providers import registry; "
            "import Core.runtime.server_config as sc; sc._apply({**sc.snapshot(), 'LLM_PROVIDER_MODE':'api','API_PRESET':'anthropic','API_MODEL':'m'}); "
            "p = registry.active(); p.health(); assert 'anthropic' not in sys.modules, 'SDK loaded in manager path'; "
            "assert 'Core.llm.handler' not in sys.modules, 'llm_handler loaded in manager path'; "
            "assert 'transformers' not in sys.modules, 'transformers loaded in manager path'; print('ok')")
    out = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, cwd=".")
    assert out.returncode == 0 and "ok" in out.stdout, out.stderr[-500:]


def test_base_url_trailing_v1_is_stripped():
    p = AnthropicProvider(preset="anthropic", base_url="https://api.anthropic.com/v1/", model="m", context_tokens=1)
    assert p.base_url == "https://api.anthropic.com" and p.models_url() == "https://api.anthropic.com/v1/models"


def test_complete_with_timeout_uses_with_options_no_retries():
    """oneshot이 넘긴 timeout은 with_options(timeout, max_retries=0)로 1회만 — SDK 자동 재전송(중복 과금) 없이."""
    msgs = _FakeMessages([_msg([{"type": "text", "text": "본문"}], stop_reason="end_turn")])
    seen = {}

    class _Client:
        messages = _FakeMessages([])          # timeout 없이 이 messages를 쓰면 실패(응답 없음)
        def with_options(self, **kw):
            seen.update(kw); return NS(messages=msgs)
    p = _p(_Client())
    r = p.complete({"messages": [{"role": "user", "content": "hi"}], "max_tokens": 100}, "concept", timeout=180)
    assert r["choices"][0]["message"]["content"] == "본문"
    assert seen == {"timeout": 180.0, "max_retries": 0}
    # timeout 없음 = 어댑터 기본(with_options 미호출)
    seen.clear()
    plain = _FakeMessages([_msg([{"type": "text", "text": "기본"}], stop_reason="end_turn")])
    r = _p(NS(messages=plain)).complete({"messages": [{"role": "user", "content": "hi"}], "max_tokens": 100}, "chat")
    assert r["choices"][0]["message"]["content"] == "기본" and seen == {}


# ── 히스토리 캐시 중단점(보고서 P7) ─────────────────────────────────────────────
# system 끝·마지막 도구에만 중단점이 있어 히스토리는 매 요청 정가였다. 마지막 히스토리 블록에도 둔다 — 쓰기가 1.25배라
# 같은 용도의 직전 호출이 5분 안이었거나 같은 턴의 도구 루프 안일 때만. 왕복 표 원본 블록은 복사한 뒤 표시한다.
HIST = [{"role": "system", "content": "S"},
        {"role": "user", "content": "어제 질문"}, {"role": "assistant", "content": "어제 답"},
        {"role": "user", "content": "볼륨"},
        {"role": "assistant", "content": "", "tool_calls": [
            {"id": "old", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]},
        {"role": "tool", "tool_call_id": "old", "content": "ok"},
        {"role": "assistant", "content": "맞췄어요"}]
NOW = {"role": "user", "content": "[참고 정보]\n현재 시간은 지금\n\n[사용자 메시지]\n안녕"}


def _marks(kw):
    """요청 본문의 중단점 위치 목록 — ("system"|"tools"|"messages", 메시지 번호, 블록 번호)."""
    out = [("system", 0, i) for i, b in enumerate(kw.get("system") or []) if "cache_control" in b]
    out += [("tools", 0, i) for i, t in enumerate(kw.get("tools") or []) if "cache_control" in t]
    for mi, m in enumerate(kw["messages"]):
        content = m["content"] if isinstance(m["content"], list) else []
        out += [("messages", mi, bi) for bi, b in enumerate(content) if "cache_control" in b]
    return out


def test_replayed_tool_round_trip_keeps_tool_results_right_after_tool_use():
    """되살린 자비스 히스토리(assistant tool_calls → tool → assistant)는 tool_result가 tool_use 바로 다음 user 메시지에
    와야 한다 — 예전 변환은 결과를 다음 사용자 발화까지 미뤄 assistant가 두 번 이어졌다(API가 400으로 거부)."""
    _, out = to_anthropic_messages(HIST + [NOW], replay=None)
    assert [m["role"] for m in out] == ["user", "assistant", "user", "assistant", "user", "assistant", "user"]
    assert out[4]["content"] == [{"type": "tool_result", "tool_use_id": "old", "content": "ok"}]
    assert out[5]["content"] == [{"type": "text", "text": "맞췄어요"}]
    assert out[6]["content"] == [{"type": "text", "text": NOW["content"]}]


def test_history_breakpoint_only_after_a_recent_call_of_the_same_purpose():
    clock = [1000.0]
    msgs = _FakeMessages([_msg([{"type": "text", "text": "네"}]) for _ in range(4)])
    p = _p(NS(messages=msgs))
    p._clock = lambda: clock[0]
    p.complete({"messages": HIST + [NOW], "tools": TOOLS}, "jarvis")
    assert _marks(msgs.calls[0]) == [("system", 0, 0), ("tools", 0, 0)]     # 첫 호출 — 쓰기 1.25배를 아낀다
    clock[0] += 120
    p.complete({"messages": HIST + [NOW], "tools": TOOLS}, "jarvis")
    second = msgs.calls[1]
    assert ("messages", 5, 0) in _marks(second) and len(_marks(second)) == 3
    assert second["messages"][5]["content"][-1] == {"type": "text", "text": "맞췄어요", "cache_control": {"type": "ephemeral"}}
    assert "cache_control" not in second["messages"][-1]["content"][-1]        # 이번 사용자 발화(시각 포함)는 뒤에
    clock[0] += 301
    p.complete({"messages": HIST + [NOW], "tools": TOOLS}, "jarvis")
    assert len(_marks(msgs.calls[2])) == 2                                       # 5분 넘게 쉬었다 — 다시 붙이지 않는다
    p.complete({"messages": HIST + [NOW]}, "observe")
    assert not any(k == "messages" for k, _, _ in _marks(msgs.calls[3]))         # 히스토리 없는 용도·다른 용도는 대상 아님


def test_history_breakpoint_inside_the_tool_loop_of_the_same_turn():
    """같은 턴의 도구 루프(현재 발화 뒤에 tool_calls·결과가 붙은 호출)는 첫 호출이라도 붙인다 — 다음 호출이 곧 읽는다."""
    msgs = _FakeMessages([_msg([{"type": "text", "text": "네"}])])
    p = _p(NS(messages=msgs))
    loop = HIST + [NOW, {"role": "assistant", "content": "", "tool_calls": [
        {"id": "t1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":40}'}}]},
        {"role": "tool", "tool_call_id": "t1", "content": "ok"}]
    p.complete({"messages": loop, "tools": TOOLS}, "jarvis")
    kw = msgs.calls[0]
    assert ("messages", 5, 0) in _marks(kw)
    assert all(mi <= 5 for k, mi, _ in _marks(kw) if k == "messages")


def test_history_breakpoint_lands_on_tool_result_merged_with_the_current_message():
    """히스토리가 도구 결과로 끝나면 그 결과는 현재 발화와 한 user 메시지로 합쳐진다 — 결과 블록에만 표시하고 현재 발화
    text(시각 포함)에는 두지 않는다. 왕복 표 원본 블록은 건드리지 않는다."""
    msgs = _FakeMessages([_msg([{"type": "text", "text": "네"}])])
    p = _p(NS(messages=msgs))
    original = [{"type": "thinking", "thinking": "", "signature": "sig"}, {"type": "text", "text": "볼륨 맞출게"},
                {"type": "tool_use", "id": "old", "name": "set_volume", "input": {"level": 30}}]
    p._replay.remember(["old"], original)
    # 되살린 왕복의 마무리 본문이 비었다(replay_messages는 빈 assistant로 끝낸다 — 변환에서 빠진다)
    loop = HIST[:6] + [{"role": "assistant", "content": ""}, NOW, {"role": "assistant", "content": "", "tool_calls": [
        {"id": "t1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":40}'}}]},
        {"role": "tool", "tool_call_id": "t1", "content": "ok"}]
    p.complete({"messages": loop, "tools": TOOLS}, "jarvis")
    kw = msgs.calls[0]
    merged = kw["messages"][4]["content"]
    assert merged[0] == {"type": "tool_result", "tool_use_id": "old", "content": "ok", "cache_control": {"type": "ephemeral"}}
    assert "cache_control" not in merged[1]
    assert kw["messages"][3]["content"] == original and all("cache_control" not in b for b in original)


def test_history_breakpoint_skips_thinking_and_copies_replay_blocks():
    """thinking 블록에는 중단점을 둘 수 없다 — 그 앞의 블록에 둔다. 왕복 표 원본은 참조 공유라 복사한 뒤 표시한다."""
    from Core.llm.providers.anthropic_native import _mark_history_end
    from Core.llm.providers.replay_store import ReplayStore
    replay = ReplayStore()
    original = [{"type": "text", "text": "볼륨 맞출게"},
                {"type": "tool_use", "id": "old", "name": "set_volume", "input": {"level": 30}},
                {"type": "thinking", "thinking": "", "signature": "sig"}]
    replay.remember(["old"], original)
    internal = HIST[:5] + [NOW]                           # (인위적) 히스토리가 왕복 표 원본 assistant로 끝난다
    _, out = to_anthropic_messages(internal, replay)
    assert _mark_history_end(internal, out, replay, used=2) is True
    marked = out[3]["content"]
    assert marked[1].get("cache_control") == {"type": "ephemeral"} and "cache_control" not in marked[2]
    assert marked is not original and all("cache_control" not in b for b in original)


def test_history_breakpoint_respects_the_four_breakpoint_cap():
    from Core.llm.providers.anthropic_native import _mark_history_end
    internal = HIST + [NOW]
    _, out = to_anthropic_messages(internal, replay=None)
    assert _mark_history_end(internal, out, None, used=4) is False
    assert not any("cache_control" in b for m in out for b in m["content"])
    assert _mark_history_end(internal, out, None, used=2) is True



# ── 묶음 S13: 허위 완료 가드의 도구 강제(tool_choice=required) ─────────────────────────────────────────────────────

def test_forced_tool_choice_maps_to_any_for_models_that_accept_it():
    """가드 재시도의 tool_choice=required → Anthropic {"type": "any"}. 강제를 400으로 거부한다고 알려진 모델(Fable 5.1·Mythos 5.1·
    Opus 5.5·Sonnet 5.5 — "tool_choice: type "tool" and "any" are not supported for this model.")은 처음부터 auto로 보낸다."""
    payload = {"messages": [{"role": "user", "content": "x"}], "tools": TOOLS, "tool_choice": "required"}
    assert _p(model="claude-sonnet-5")._build_kwargs(payload, "jarvis")["tool_choice"] == {"type": "any"}
    assert _p(model="claude-opus-5")._build_kwargs(payload, "jarvis")["tool_choice"] == {"type": "any"}
    for model in ("claude-opus-5-5", "claude-sonnet-5-5", "claude-fable-5-1", "claude-mythos-5-1"):
        assert _p(model=model)._build_kwargs(payload, "jarvis")["tool_choice"] == {"type": "auto"}, model
    assert _p()._build_kwargs({**payload, "tool_choice": "auto"}, "jarvis")["tool_choice"] == {"type": "auto"}
    assert "tool_choice" not in _p()._build_kwargs({"messages": payload["messages"], "tool_choice": "required"}, "jarvis")


def test_forced_tool_choice_falls_back_to_auto_on_a_400(capsys):
    """모르는 모델이 강제를 400으로 거부하면 auto로 한 번 다시 보내고 이후 요청도 auto(인스턴스 기억) — 로그를 남긴다."""
    msgs = _FakeMessages([_bad_request('tool_choice: type "tool" and "any" are not supported for this model.'),
                          _msg([{"type": "text", "text": "ok"}]), _msg([{"type": "text", "text": "ok2"}])])
    p = _p(NS(messages=msgs), model="claude-sonnet-5")
    payload = {"messages": [{"role": "user", "content": "x"}], "tools": TOOLS, "tool_choice": "required", "max_tokens": 5}
    assert p.complete(payload, "jarvis")["choices"][0]["message"]["content"] == "ok"
    assert msgs.calls[0]["tool_choice"] == {"type": "any"} and msgs.calls[1]["tool_choice"] == {"type": "auto"}
    assert p._forced_tool_unsupported is True and p._effort_unsupported is False
    p.complete(payload, "jarvis")
    assert msgs.calls[2]["tool_choice"] == {"type": "auto"}
    assert "tool_choice" in capsys.readouterr().out



# ── 리뷰 S13 제안 10: 도구 강제를 받지 않는 모델의 가드 재시도에 끝 system 지시 ─────────────────────────────────────

def test_forced_retry_on_models_without_forced_tool_choice_appends_a_system_instruction():
    """도구 강제를 받지 않는 모델(Fable 5.1·Mythos 5.1·Opus 5.5·Sonnet 5.5)의 가드 재시도는 auto로 보내 첫 요청과 입력이 같다 —
    대화 끝에 system 메시지(대화 중간 system 메시지)로 이번 턴은 도구를 꼭 부르라고 덧붙인다. 다른 요청·강제를 받는 모델은 그대로."""
    import Core.llm.providers.anthropic_native as an
    payload = {"messages": [{"role": "system", "content": "S"}, {"role": "user", "content": "x"}], "tools": TOOLS,
               "tool_choice": "required"}
    for model in ("claude-opus-5-5", "claude-sonnet-5-5", "claude-fable-5-1", "claude-mythos-5-1"):
        kw = _p(model=model)._build_kwargs(payload, "jarvis")
        assert kw["tool_choice"] == {"type": "auto"}
        assert kw["messages"][-1] == {"role": "system", "content": an.FORCED_TOOL_NOTE}, model
        assert kw["messages"][-2]["role"] == "user"
    assert all(m["role"] != "system" for m in _p(model="claude-opus-5")._build_kwargs(payload, "jarvis")["messages"])
    plain = {**payload, "tool_choice": "auto"}
    assert all(m["role"] != "system" for m in _p(model="claude-opus-5-5")._build_kwargs(plain, "jarvis")["messages"])


def test_forced_retry_system_instruction_is_dropped_if_the_model_rejects_it(capsys):
    """대화 중간 system 메시지를 400으로 거부하면("role 'system' is not supported") 빼고 한 번 다시 보낸다(사다리 한 칸)."""
    msgs = _FakeMessages([_bad_request("messages: role 'system' is not supported on this model"),
                          _msg([{"type": "text", "text": "ok"}])])
    p = _p(NS(messages=msgs), model="claude-opus-5-5")
    payload = {"messages": [{"role": "user", "content": "x"}], "tools": TOOLS, "tool_choice": "required", "max_tokens": 5}
    assert p.complete(payload, "jarvis")["choices"][0]["message"]["content"] == "ok"
    assert msgs.calls[0]["messages"][-1]["role"] == "system" and msgs.calls[1]["messages"][-1]["role"] == "user"
    assert "system" in capsys.readouterr().out



def test_forced_retry_note_stays_in_place_for_the_rest_of_the_turn():
    """끝 system 지시를 넣은 가드 재시도의 응답(생각 블록 포함)은 다음 요청에서도 그 지시 바로 뒤에 와야 한다 — 생각 블록은 앞 대화에
    묶여 있어 접두가 달라지면 400("bound to a different conversation", 리뷰 재확인 중요 1). 다음 요청(도구 결과)도 지시를 같은 자리에
    둔다(접두 동일). 재시도가 아니었던 응답 앞에는 넣지 않는다."""
    import Core.llm.providers.anthropic_native as an
    retry_resp = _msg([{"type": "thinking", "thinking": "", "signature": "SIG"},
                       {"type": "tool_use", "id": "tu1", "name": "set_volume", "input": {"level": 30}}], stop_reason="tool_use")
    final_resp = _msg([{"type": "text", "text": "볼륨 30으로 맞췄어요"}])
    msgs = _FakeMessages([retry_resp, final_resp])
    p = _p(NS(messages=msgs), model="claude-opus-5-5")
    user = {"role": "user", "content": "볼륨 30으로 해줘"}
    p.complete({"messages": [user], "tools": TOOLS, "tool_choice": "required", "max_tokens": 5}, "jarvis")
    follow = [user, {"role": "assistant", "content": "", "tool_calls": [
        {"id": "tu1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level": 30}'}}]},
        {"role": "tool", "tool_call_id": "tu1", "content": '{"ok": true}'}]
    p.complete({"messages": follow, "tools": TOOLS, "max_tokens": 5}, "jarvis")
    first, second = msgs.calls[0]["messages"], msgs.calls[1]["messages"]
    assert first[-1] == {"role": "system", "content": an.FORCED_TOOL_NOTE}
    assert second[:len(first)] == first
    assert second[len(first)]["role"] == "assistant" and second[len(first)]["content"][0]["type"] == "thinking"
    # 강제가 아닌 첫 호출의 응답 앞에는 지시가 없다
    plain = _p(model="claude-opus-5-5")
    plain._replay.remember(["tu2"], [{"type": "tool_use", "id": "tu2", "name": "set_volume", "input": {"level": 30}}])
    kw = plain._build_kwargs({"messages": [user, {"role": "assistant", "content": "", "tool_calls": [
        {"id": "tu2", "type": "function", "function": {"name": "set_volume", "arguments": '{"level": 30}'}}]},
        {"role": "tool", "tool_call_id": "tu2", "content": '{"ok": true}'}], "tools": TOOLS}, "jarvis")
    assert all(m["role"] != "system" for m in kw["messages"])
