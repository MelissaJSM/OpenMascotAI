"""OpenAI Responses 어댑터(스펙 2차 §3) — 요청 변환·응답 변환·스트리밍·왕복 표·구조화 출력 사다리·401."""
import json

import pytest
import requests

from Core.llm.providers import base
from Core.llm.providers.openai_responses import OpenAIResponsesProvider, to_input_items, to_tools


@pytest.fixture(autouse=True)
def _key(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")


def _p():
    return OpenAIResponsesProvider(preset="openai_responses", base_url="", model="gpt-6-astra", context_tokens=32000)


TOOLS = [{"type": "function", "function": {"name": "set_volume", "description": "볼륨", "parameters": {"type": "object", "properties": {"level": {"type": "integer"}}}}}]


def test_to_input_items_basic_roles_and_images():
    msgs = [{"role": "system", "content": "S1"}, {"role": "system", "content": "S2"},
            {"role": "user", "content": [{"type": "image_url", "image_url": {"url": "data:image/jpeg;base64,AAA"}}, {"type": "text", "text": "뭐야"}]},
            {"role": "assistant", "content": "답"},
            {"role": "user", "content": "다음"}]
    instructions, items = to_input_items(msgs, replay=None)
    assert instructions == "S1\n\nS2"
    assert items[0] == {"role": "user", "content": [{"type": "input_image", "image_url": "data:image/jpeg;base64,AAA"}, {"type": "input_text", "text": "뭐야"}]}
    assert items[1] == {"role": "assistant", "content": [{"type": "output_text", "text": "답"}]}
    assert items[2] == {"role": "user", "content": [{"type": "input_text", "text": "다음"}]}


def test_to_input_items_tool_calls_and_results_and_replay():
    from Core.llm.providers.replay_store import ReplayStore
    replay = ReplayStore()
    msgs = [{"role": "user", "content": "볼륨"},
            {"role": "assistant", "content": "", "tool_calls": [{"id": "call_1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]},
            {"role": "tool", "tool_call_id": "call_1", "content": '{"ok":true}'}]
    _, items = to_input_items(msgs, replay=replay)
    assert items[1] == {"type": "function_call", "call_id": "call_1", "name": "set_volume", "arguments": '{"level":30}'}
    assert items[2] == {"type": "function_call_output", "call_id": "call_1", "output": '{"ok":true}'}
    original = [{"type": "reasoning", "id": "rs_1", "encrypted_content": "xyz", "summary": []},
                {"type": "function_call", "call_id": "call_1", "name": "set_volume", "arguments": '{"level":30}', "id": "fc_1"}]
    replay.remember(["call_1"], original)
    _, items = to_input_items(msgs, replay=replay)
    assert items[1:3] == original                          # 원본(reasoning 포함)이 재구성을 대체
    assert items[3]["type"] == "function_call_output"


def test_to_tools_flat_format():
    assert to_tools(TOOLS) == [{"type": "function", "name": "set_volume", "description": "볼륨",
                                "parameters": {"type": "object", "properties": {"level": {"type": "integer"}}}}]


def test_build_request_fields():
    p = _p()
    body = p._build_request({"messages": [{"role": "user", "content": "hi"}], "tools": TOOLS, "max_tokens": 5000,
                             "temperature": 0.8, "top_p": 0.9, "json_schema": None, "stream": True}, "jarvis")
    assert body["model"] == "gpt-6-astra" and body["max_output_tokens"] == 1024      # API_MAX_TOKENS[jarvis]
    assert body["store"] is False and body["include"] == ["reasoning.encrypted_content"]
    assert body["tools"][0]["name"] == "set_volume" and body["tool_choice"] == "auto"
    assert body["stream"] is True and "temperature" not in body and "top_p" not in body and "reasoning" not in body
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    body = p._build_request({"messages": [{"role": "user", "content": "hi"}], "json_schema": schema, "stream": False}, "observe")
    assert body["text"] == {"format": {"type": "json_schema", "name": "observe", "schema": schema, "strict": True}}
    assert body["max_output_tokens"] == 512


class _Resp:
    def __init__(self, code, payload=None, text=""):
        self.status_code = code; self._payload = payload; self.text = text or (json.dumps(payload) if payload is not None else "")
        self.content = self.text.encode()
    def json(self): return self._payload
    def close(self): pass
    def raise_for_status(self):
        if self.status_code >= 400: raise requests.HTTPError(str(self.status_code), response=self)


def test_complete_converts_output_and_remembers_reasoning(monkeypatch):
    p = _p()
    out = {"id": "resp_1", "status": "completed", "usage": {"input_tokens": 10, "output_tokens": 4},
           "output": [{"type": "reasoning", "id": "rs_1", "encrypted_content": "enc", "summary": []},
                      {"type": "message", "role": "assistant", "content": [{"type": "output_text", "text": "볼륨을 "}, {"type": "output_text", "text": "맞출게"}]},
                      {"type": "function_call", "id": "fc_1", "call_id": "call_9", "name": "set_volume", "arguments": '{"level":30}'}]}
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(200, out))
    r = p.complete({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 100}, "jarvis")
    msg = r["choices"][0]["message"]
    assert msg["content"] == "볼륨을 맞출게"
    assert msg["tool_calls"] == [{"id": "call_9", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]
    assert r["choices"][0]["finish_reason"] == "tool_calls" and r["usage"] == {"prompt_tokens": 10, "completion_tokens": 4}
    assert p._replay.lookup(["call_9"]) == out["output"]


def test_complete_incomplete_max_tokens_and_401(monkeypatch):
    p = _p()
    out = {"status": "incomplete", "incomplete_details": {"reason": "max_output_tokens"}, "output": [{"type": "message", "content": [{"type": "output_text", "text": "잘림"}]}], "usage": {}}
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(200, out))
    r = p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert r["choices"][0]["finish_reason"] == "length" and r["choices"][0]["message"]["content"] == "잘림"
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(401, {"error": {"message": "bad key"}}))
    with pytest.raises(base.LLMUnauthorized):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


def test_complete_schema_ladder_on_400(monkeypatch):
    p = _p()
    seq = [_Resp(400, {"error": {"param": "text.format", "message": "Invalid schema for response format"}}),
           _Resp(200, {"status": "completed", "output": [{"type": "message", "content": [{"type": "output_text", "text": '{"a":1}'}]}], "usage": {}})]
    bodies = []
    def post(url, **kw): bodies.append(kw["json"]); return seq.pop(0)
    monkeypatch.setattr(requests, "post", post)
    r = p.complete({"messages": [{"role": "system", "content": "s"}, {"role": "user", "content": "x"}], "json_schema": {"type": "object", "properties": {"a": {}}}, "max_tokens": 5}, "memory")
    assert r["choices"][0]["message"]["content"] == '{"a":1}'
    assert "text" not in bodies[1] and "JSON 객체만" in bodies[1]["instructions"]
    assert p._format_unsupported is True


def _sse(events):
    lines = []
    for name, data in events:
        lines.append(f"event: {name}\ndata: {json.dumps(data)}\n\n")
    return "".join(lines).encode()


class _StreamResp:
    status_code = 200
    def __init__(self, raw): self._raw = raw
    def __enter__(self): return self
    def __exit__(self, *a): return False
    def raise_for_status(self): pass
    def close(self): pass
    def iter_content(self, chunk_size=None):
        for i in range(0, len(self._raw), 40):
            yield self._raw[i:i + 40]


def test_stream_events_to_deltas(monkeypatch):
    p = _p()
    final = {"id": "resp_2", "status": "completed", "usage": {"input_tokens": 7, "output_tokens": 3},
             "output": [{"type": "reasoning", "id": "rs_2", "encrypted_content": "e", "summary": []},
                        {"type": "function_call", "id": "fc_2", "call_id": "call_2", "name": "set_volume", "arguments": '{"level":30}'}]}
    raw = _sse([("response.created", {"response": {"id": "resp_2"}}),
                ("response.in_progress", {"response": {"id": "resp_2"}}),                  # 무시
                ("response.output_item.added", {"output_index": 0, "item": {"type": "reasoning", "id": "rs_2"}}),   # 무시
                ("response.output_text.delta", {"delta": "안"}),
                ("response.output_text.delta", {"delta": "녕"}),
                ("response.output_item.added", {"output_index": 1, "item": {"type": "function_call", "id": "fc_2", "call_id": "call_2", "name": "set_volume", "arguments": ""}}),
                ("response.function_call_arguments.delta", {"output_index": 1, "delta": '{"level"'}),
                ("response.function_call_arguments.delta", {"output_index": 7, "delta": 'stray'}),  # 모르는 항목 — 버린다
                ("response.function_call_arguments.delta", {"output_index": 1, "delta": ':30}'}),
                ("response.function_call_arguments.done", {"output_index": 1, "arguments": '{"level":30}'}),   # 무시
                ("response.output_item.done", {"output_index": 1, "item": final["output"][1]}),               # 무시
                ("response.completed", {"response": final})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    deltas = list(p.stream({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 50, "stream": True}, "jarvis"))
    assert deltas[0] == {"content": "안"} and deltas[1] == {"content": "녕"}
    assert deltas[2] == {"tool_calls": [{"index": 0, "id": "call_2", "type": "function", "function": {"name": "set_volume", "arguments": ""}}]}
    assert deltas[3] == {"tool_calls": [{"index": 0, "function": {"arguments": '{"level"'}}]}
    assert deltas[4] == {"tool_calls": [{"index": 0, "function": {"arguments": ':30}'}}]}
    assert len(deltas) == 6
    assert deltas[-1] == {"finish_reason": "tool_calls", "usage": {"prompt_tokens": 7, "completion_tokens": 3}}
    assert p._replay.lookup(["call_2"]) == final["output"]


def test_stream_cancel_stops_quietly(monkeypatch):
    import threading
    p = _p()
    raw = _sse([("response.output_text.delta", {"delta": "a"}), ("response.output_text.delta", {"delta": "b"}),
                ("response.completed", {"response": {"status": "completed", "output": [], "usage": {}}})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    ev = threading.Event()
    got = []
    for d in p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat", cancel=ev):
        got.append(d); ev.set()
    assert got == [{"content": "a"}]


def test_stream_error_event_raises(monkeypatch):
    p = _p()
    raw = _sse([("response.failed", {"response": {"status": "failed", "error": {"message": "boom"}}})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    with pytest.raises(RuntimeError, match="boom"):
        list(p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat"))


def test_build_request_accepts_post_switch_chat_payload():
    """자동 전환 뒤 llm_handler는 chat/completions용으로 변환된 페이로드를 넘긴다 — 추론 프로필(max_completion_tokens)·
    response_format·reasoning_effort·stream_options·_purpose가 섞여 있어도 올바른 Responses 본문이 나와야 한다."""
    p = _p()
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    chat_payload = {"model": "gpt-6-astra", "messages": [{"role": "system", "content": "s"}, {"role": "user", "content": "hi"}],
                    "max_completion_tokens": 900, "reasoning_effort": "none", "stream": True,
                    "stream_options": {"include_usage": True}, "tool_choice": "auto", "_purpose": "memory",
                    "response_format": {"type": "json_schema", "json_schema": {"name": "memory", "schema": schema, "strict": True}}}
    body = p._build_request(chat_payload, "memory")
    assert body["max_output_tokens"] == 900                      # min(900, API_MAX_TOKENS[memory]=1024)
    assert body["text"] == {"format": {"type": "json_schema", "name": "memory", "schema": schema, "strict": True}}
    assert body["instructions"] == "s" and body["stream"] is True
    for k in ("reasoning", "reasoning_effort", "stream_options", "response_format", "_purpose", "temperature", "top_p",
              "presence_penalty", "frequency_penalty", "max_completion_tokens", "max_tokens"):
        assert k not in body
    assert "tools" not in body and "tool_choice" not in body       # tools 없이 tool_choice 문자열만 있으면 버린다
    body = p._build_request({"messages": [{"role": "user", "content": "hi"}], "max_completion_tokens": 5000}, "chat")
    assert body["max_output_tokens"] == 1024


def test_compat_retry_payload_is_inert_after_switch():
    """전환 뒤의 400은 Responses 어댑터 몫 — chat 휴리스틱을 돌리거나 다시 전환하지 않는다."""
    from Core.llm.providers.openai_compat import OpenAICompatProvider
    c = OpenAICompatProvider(preset="openai", base_url="", model="gpt-6-astra", context_tokens=1)
    with pytest.raises(base.LLMSwitchTransport):
        c._switch_to_responses({"message": "use /v1/responses"})
    assert isinstance(c._responses, OpenAIResponsesProvider) and c.capabilities.own_transport
    delegate = c._responses
    err = requests.HTTPError("400", response=_Resp(400, {"error": {"code": "unsupported_parameter", "param": "max_tokens", "message": "Unsupported parameter: max_tokens"}}))
    assert c.retry_payload(err, {"messages": [], "max_tokens": 5, "tools": TOOLS}) is None
    assert c._responses is delegate and c._reasoning_profile is False


def test_stream_without_completed_raises(monkeypatch):
    p = _p()
    raw = _sse([("response.output_text.delta", {"delta": "a"}), ("response.output_text.delta", {"delta": "b"})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    gen = p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat")
    assert next(gen) == {"content": "a"} and next(gen) == {"content": "b"}
    with pytest.raises(RuntimeError, match="response.completed"):
        next(gen)


def test_responses_provider_retry_payload_is_none():
    """직접 선택한 openai_responses 프리셋도 chat 휴리스틱을 물려받지 않는다(구조화 출력 폴백은 어댑터 내부)."""
    p = _p()
    err = requests.HTTPError("400", response=_Resp(400, {"error": {"code": "unsupported_parameter", "param": "max_tokens", "message": "Unsupported parameter: max_tokens"}}))
    assert p.retry_payload(err, {"messages": [], "max_tokens": 5}) is None and p._reasoning_profile is False


def test_replay_hit_replaces_whole_turn_without_duplicate_text():
    """content가 비어 있지 않은 assistant 턴에 왕복 원본이 있으면 원본만 쓴다 — output_text 중복 없음, 순서(reasoning→message→function_call) 유지."""
    from Core.llm.providers.replay_store import ReplayStore
    replay = ReplayStore()
    original = [{"type": "reasoning", "id": "rs_1", "encrypted_content": "xyz", "summary": []},
                {"type": "message", "id": "msg_1", "role": "assistant", "content": [{"type": "output_text", "text": "볼륨 맞출게"}]},
                {"type": "function_call", "call_id": "call_1", "name": "set_volume", "arguments": '{"level":30}', "id": "fc_1"}]
    replay.remember(["call_1"], original)
    msgs = [{"role": "user", "content": "볼륨"},
            {"role": "assistant", "content": "볼륨 맞출게", "tool_calls": [{"id": "call_1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]},
            {"role": "tool", "tool_call_id": "call_1", "content": '{"ok":true}'}]
    _, items = to_input_items(msgs, replay=replay)
    assert items[1:4] == original and items[4]["type"] == "function_call_output" and len(items) == 5
    assert json.dumps(items, ensure_ascii=False).count("output_text") == 1


def test_format_fallback_ignores_unrelated_400(monkeypatch):
    """이미지 거부("unsupported image format", param=input)는 text.format 사다리를 건드리지 않고 그대로 전파."""
    p = _p()
    calls = []
    def post(url, **kw):
        calls.append(1)
        return _Resp(400, {"error": {"param": "input", "message": "unsupported image format"}})
    monkeypatch.setattr(requests, "post", post)
    with pytest.raises(requests.HTTPError):
        p.complete({"messages": [{"role": "user", "content": "x"}], "json_schema": {"type": "object", "properties": {"a": {}}}, "max_tokens": 5}, "observe")
    assert p._format_unsupported is False and len(calls) == 1


def test_build_request_omits_empty_instructions():
    body = _p()._build_request({"messages": [{"role": "user", "content": "hi"}], "max_tokens": 5}, "chat")
    assert "instructions" not in body


def test_finish_reason_content_filter_and_user_parts_guard():
    from Core.llm.providers.openai_responses import _finish_reason
    assert _finish_reason({"status": "incomplete", "incomplete_details": {"reason": "content_filter"}}, False) == "content_filter"
    assert _finish_reason({"status": "incomplete", "incomplete_details": {"reason": "max_output_tokens"}}, True) == "length"
    _, items = to_input_items([{"role": "user", "content": ["문자열 조각", None, {"type": "text", "text": "ok"}]}], replay=None)
    assert items[0]["content"] == [{"type": "input_text", "text": "ok"}]


def test_stream_incomplete_delivers_tool_calls_with_length(monkeypatch):
    p = _p()
    final = {"status": "incomplete", "incomplete_details": {"reason": "max_output_tokens"}, "usage": {"input_tokens": 1, "output_tokens": 2},
             "output": [{"type": "function_call", "id": "fc_3", "call_id": "call_3", "name": "set_volume", "arguments": '{"level":30}'}]}
    raw = _sse([("response.output_item.added", {"output_index": 0, "item": {**final["output"][0], "arguments": ""}}),
                ("response.function_call_arguments.delta", {"output_index": 0, "delta": '{"level":30}'}),
                ("response.incomplete", {"response": final})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    deltas = list(p.stream({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 16, "stream": True}, "jarvis"))
    assert deltas[0]["tool_calls"][0]["id"] == "call_3" and deltas[1]["tool_calls"][0]["function"]["arguments"] == '{"level":30}'
    assert deltas[-1] == {"finish_reason": "length", "usage": {"prompt_tokens": 1, "completion_tokens": 2}}
    assert p._replay.lookup(["call_3"]) == final["output"]


def test_stream_top_level_error_event(monkeypatch):
    p = _p()
    raw = _sse([("error", {"type": "error", "code": "server_error", "message": "top-level boom"})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    with pytest.raises(RuntimeError, match="top-level boom"):
        list(p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat"))


def test_post_backoff_honors_cancel(monkeypatch):
    import threading
    p = _p()
    calls = []
    monkeypatch.setattr(requests, "post", lambda url, **kw: calls.append(1) or _Resp(503, {"error": {"message": "busy"}}))
    ev = threading.Event()
    class _Cancel:                       # wait()가 호출되면 즉시 취소된 것으로
        def wait(self, d): ev.set()
        def is_set(self): return ev.is_set()
    with pytest.raises(requests.HTTPError):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat", cancel=_Cancel())
    assert len(calls) == 1               # 취소된 뒤에는 재시도하지 않는다


def test_complete_failed_status_raises(monkeypatch):
    p = _p()
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(200, {"status": "failed", "error": {"message": "boom"}, "output": []}))
    with pytest.raises(RuntimeError, match="boom"):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


def test_complete_with_timeout_passes_requests_timeout_and_no_timeout_retry(monkeypatch):
    """complete(timeout=)는 requests timeout으로 쓰이고, 읽기 시간 초과는 재시도 없이 그대로 올린다(중복 과금 방지)."""
    p = _p()
    out = {"id": "r", "status": "completed", "output": [{"type": "message", "role": "assistant",
                                                          "content": [{"type": "output_text", "text": "ok"}]}]}
    seen = []

    def ok_post(url, **kw):
        seen.append(kw["timeout"]); return _Resp(200, out)
    monkeypatch.setattr(requests, "post", ok_post)
    r = p.complete({"messages": [{"role": "user", "content": "hi"}], "max_tokens": 10}, "concept", timeout=180)
    assert r["choices"][0]["message"]["content"] == "ok" and seen == [180]
    seen.clear()
    p.complete({"messages": [{"role": "user", "content": "hi"}], "max_tokens": 10}, "chat")
    assert seen == [(10, 60)]                  # 기본 _TIMEOUT
    calls = {"n": 0}

    def timeout_post(url, **kw):
        calls["n"] += 1; raise requests.Timeout("read timed out")
    monkeypatch.setattr(requests, "post", timeout_post)
    monkeypatch.setattr("Core.llm.providers.openai_responses.time.sleep", lambda d: None)
    with pytest.raises(requests.Timeout):
        p.complete({"messages": [{"role": "user", "content": "hi"}], "max_tokens": 10}, "concept", timeout=180)
    assert calls["n"] == 1



# ── 묶음 S13: 허위 완료 가드의 도구 강제(tool_choice=required) ─────────────────────────────────────────────────────

def test_build_request_forces_tools_when_the_guard_asks():
    p = _p()
    msgs = [{"role": "user", "content": "hi"}]
    assert p._build_request({"messages": msgs, "tools": TOOLS, "tool_choice": "required"}, "jarvis")["tool_choice"] == "required"
    assert p._build_request({"messages": msgs, "tools": TOOLS, "tool_choice": "auto"}, "jarvis")["tool_choice"] == "auto"
    assert "tool_choice" not in p._build_request({"messages": msgs, "tool_choice": "required"}, "jarvis")


def test_forced_tool_choice_falls_back_to_auto_on_a_400(monkeypatch, capsys):
    """강제를 400으로 거부하면 auto로 한 번 다시 보내고 이후 요청도 auto(인스턴스 기억) — 로그를 남긴다."""
    p = _p()
    ok = {"status": "completed", "output": [{"type": "message", "content": [{"type": "output_text", "text": "ok"}]}], "usage": {}}
    seq = [_Resp(400, {"error": {"param": "tool_choice", "message": "tool_choice 'required' is not supported with this model"}}),
           _Resp(200, ok), _Resp(200, ok)]
    bodies = []

    def post(url, **kw):
        bodies.append(kw["json"])
        return seq.pop(0)

    monkeypatch.setattr(requests, "post", post)
    payload = {"messages": [{"role": "user", "content": "x"}], "tools": TOOLS, "tool_choice": "required", "max_tokens": 5}
    assert p.complete(payload, "jarvis")["choices"][0]["message"]["content"] == "ok"
    assert bodies[0]["tool_choice"] == "required" and bodies[1]["tool_choice"] == "auto" and p._forced_tool_unsupported
    p.complete(payload, "jarvis")
    assert bodies[2]["tool_choice"] == "auto"
    assert "tool_choice" in capsys.readouterr().out
