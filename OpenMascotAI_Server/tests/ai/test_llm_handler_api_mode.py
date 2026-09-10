"""프로바이더 시임(스펙 §4) — 로컬 모드 페이로드 골든·purpose 전달·락 분기·_post_checked 게이트웨이·API 모드 통합(변환·재시도·SSE 종료)."""
import contextlib
import threading

import pytest

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.secrets as secrets
import Core.runtime.server_config as server_config
from Core.ai.providers import base, registry


@pytest.fixture(autouse=True)
def _restore(monkeypatch):
    snap = server_config.snapshot()
    registry.reset()
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    monkeypatch.setattr(llm_handler, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    llm_handler.reset_grammar_support()
    yield
    server_config._apply(snap)
    registry.reset()
    llm_handler.reset_grammar_support()


def _capture(monkeypatch):
    seen = {}

    def fake_call(payload):
        seen["req"] = payload
        return {"choices": [{"message": {"content": "{}"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    return seen


LOCAL_KEYS = {"model", "messages", "stream", "max_tokens", "chat_template_kwargs", "stop", "id_slot"}


def test_local_chat_payload_golden(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    p = seen["req"]
    assert set(p) == LOCAL_KEYS
    assert p["model"] == llm_handler.LLAMA_SERVER_MODEL
    assert p["id_slot"] == llm_handler.SLOT_CHAT and p["stop"] == llm_handler.LLM_STOP_TOKENS
    assert p["chat_template_kwargs"] == {"enable_thinking": False}


def test_local_observe_payload_golden(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립")
    p = seen["req"]
    assert set(p) == LOCAL_KEYS | {"json_schema", "lora", "temperature"}
    assert p["id_slot"] == llm_handler.SLOT_OBSERVE and p["lora"] == [{"id": 0, "scale": 0.0}]


def test_local_memory_payload_golden(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.run_memory_request([{"role": "user", "content": "x"}])
    p = seen["req"]
    assert set(p) == LOCAL_KEYS | {"json_schema", "temperature"}
    assert p["json_schema"] == memory.EXTRACT_JSON_SCHEMA and p["temperature"] == 0.2


def test_local_speak_payload_keeps_grammar(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("구간", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "중립")
    assert "grammar" in seen["req"] and seen["req"]["stop"] == llm_handler.JARVIS_STOP_TOKENS


def test_execution_lock_is_model_lock_in_local_mode():
    assert llm_handler._execution_lock() is llm_handler.model_lock


def test_execution_lock_is_null_in_api_mode():
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    assert isinstance(llm_handler._execution_lock(), contextlib.nullcontext)


def test_purpose_reaches_transform(monkeypatch):
    seen = []

    class Spy(base.LlmProvider):
        name = "spy"
        capabilities = registry.active().capabilities
        def chat_url(self): return "http://x"
        def model_name(self): return "m"
        def context_tokens(self): return 4096
        def transform_payload(self, payload, purpose):
            seen.append(purpose)
            return payload
        def health(self): return {"status": "ok"}

    monkeypatch.setattr(registry, "active", lambda: Spy())
    _capture(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    llm_handler.run_memory_request([{"role": "user", "content": "x"}])
    llm_handler.run_jarvis_turn([{"role": "user", "content": "x"}], tools=[])
    llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립")
    llm_handler.generate_llm_response("구간", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "중립")
    llm_handler.generate_llm_response("결과", [], llm_handler.InputTypeValue.OBSERVE_LOOKUP, "중립",
                                      lookup_query="q")
    assert seen == [base.PURPOSE_CHAT, base.PURPOSE_NOTIFICATION, base.PURPOSE_MEMORY, base.PURPOSE_JARVIS,
                    base.PURPOSE_OBSERVE, base.PURPOSE_OBSERVE_SPEAK, base.PURPOSE_OBSERVE_LOOKUP]


def test_local_chat_stream_payload_golden(monkeypatch):
    seen = {}

    def fake_stream(payload, meta=None, cancel=None):
        seen["req"] = payload
        yield {"content": "안녕"}

    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", fake_stream)
    out = list(llm_handler.generate_chat_response_stream("안녕", [], "중립"))
    assert out == ["안녕"]
    p = seen["req"]
    assert p["stream"] is True and set(p) == LOCAL_KEYS
    assert p["model"] == llm_handler.LLAMA_SERVER_MODEL and p["id_slot"] == llm_handler.SLOT_CHAT


# ── _post_checked 게이트웨이 ────────────────────────────────────────────────────────────────────

class _FakeResp:
    def __init__(self, code=200, raise_http=False):
        self.status_code = code
        self.closed = 0
        self._raise = raise_http

    def raise_for_status(self):
        if self._raise or self.status_code >= 400:
            raise llm_handler.requests.HTTPError(f"HTTP {self.status_code}", response=self)

    def close(self):
        self.closed += 1

    def json(self):
        return {"choices": []}


def _patch_post(monkeypatch, responses):
    """responses: 각 호출이 돌려줄 값 — 예외 인스턴스면 raise. 호출 kwargs를 기록한다."""
    calls = []
    queue = list(responses)

    def fake_post(url, **kwargs):
        calls.append(kwargs)
        item = queue.pop(0)
        if isinstance(item, BaseException):
            raise item
        return item

    monkeypatch.setattr(llm_handler.requests, "post", fake_post)
    return calls


def _patch_sleep(monkeypatch):
    slept = []
    monkeypatch.setattr(llm_handler.time, "sleep", lambda d: slept.append(d))
    return slept


def _api_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x",
                          "API_CONTEXT_TOKENS": 100000})
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    registry.reset()


def test_post_checked_stream_kwarg_only_for_streaming(monkeypatch):
    calls = _patch_post(monkeypatch, [_FakeResp(), _FakeResp()])
    llm_handler._post_checked({"messages": []}, stream=False)
    llm_handler._post_checked({"messages": []}, stream=True)
    assert "stream" not in calls[0]
    assert calls[1]["stream"] is True
    assert calls[0]["json"] == {"messages": []} and "timeout" in calls[0]


def test_post_checked_local_429_raises_without_retry(monkeypatch):
    calls = _patch_post(monkeypatch, [_FakeResp(429)])
    slept = _patch_sleep(monkeypatch)
    with pytest.raises(llm_handler.requests.HTTPError):
        llm_handler._post_checked({"messages": []}, stream=False)
    assert len(calls) == 1 and slept == []


def test_post_checked_401_raises_unauthorized_and_closes(monkeypatch):
    resp = _FakeResp(401)
    _patch_post(monkeypatch, [resp])
    with pytest.raises(base.LLMUnauthorized):
        llm_handler._post_checked({"messages": []}, stream=True)
    assert resp.closed == 1


def test_post_checked_closes_error_response_before_raising(monkeypatch):
    resp = _FakeResp(400, raise_http=True)
    _patch_post(monkeypatch, [resp])
    with pytest.raises(llm_handler.requests.HTTPError) as ei:
        llm_handler._post_checked({"messages": [], "grammar": "root ::= x"}, stream=True)
    assert resp.closed == 1 and ei.value.response is resp


def test_post_checked_api_mode_retries_connection_error_twice(monkeypatch):
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [llm_handler.requests.ConnectionError("a"),
                                      llm_handler.requests.ConnectionError("b"),
                                      llm_handler.requests.ConnectionError("c")])
    slept = _patch_sleep(monkeypatch)
    with pytest.raises(llm_handler.requests.ConnectionError):
        llm_handler._post_checked({"messages": []}, stream=False)
    assert len(calls) == 3 and slept == [1.0, 3.0]
    assert calls[0]["headers"] == {"Authorization": "Bearer k"}


def test_post_checked_api_mode_backoff_stops_on_cancel(monkeypatch):
    """백오프 대기 중 cancel이 세트되면 재시도하지 않고 마지막 오류를 올린다(Event.wait 경로)."""
    _api_mode(monkeypatch)
    first = _FakeResp(503)
    calls = _patch_post(monkeypatch, [first, _FakeResp()])
    cancel = threading.Event()
    waited = []

    def fake_wait(d):
        waited.append(d)
        cancel.set()
        return True

    monkeypatch.setattr(cancel, "wait", fake_wait)
    with pytest.raises(llm_handler.requests.HTTPError):
        llm_handler._post_checked({"messages": []}, stream=True, cancel=cancel)
    assert len(calls) == 1 and waited == [1.0] and first.closed == 1


# ── API 모드 통합(Task 6) — 변환된 페이로드·재시도·SSE 종료 ────────────────────────────────────

def test_api_mode_chat_payload_has_no_local_fields(monkeypatch):
    _api_mode(monkeypatch)
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    p = seen["req"]
    for k in ("id_slot", "lora", "grammar", "stop", "chat_template_kwargs", "json_schema"):
        assert k not in p
    assert p["model"] == "gpt-x" and p["max_tokens"] <= 1024 and "temperature" in p


def test_api_mode_observe_uses_response_format_and_no_lora_http(monkeypatch):
    _api_mode(monkeypatch)
    monkeypatch.setattr(llm_handler, "_lora_off_override", None)
    def no_http(*a, **k): raise AssertionError("/lora-adapters 호출 금지")
    monkeypatch.setattr(llm_handler.requests, "get", no_http)
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립")
    assert seen["req"]["response_format"]["type"] == "json_schema"
    assert seen["req"]["max_tokens"] <= 512


def test_api_mode_speak_has_no_grammar_but_pass_rule_stays(monkeypatch):
    _api_mode(monkeypatch)
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("구간", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "중립")
    assert "grammar" not in seen["req"]
    assert any("<pass>" in (m.get("content") or "") for m in seen["req"]["messages"])


def test_api_mode_unauthorized_raises_without_retry(monkeypatch):
    _api_mode(monkeypatch)
    calls = []

    class R:
        status_code = 401
        def close(self): calls.append("closed")

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R())
    monkeypatch.setattr(llm_handler.time, "sleep", lambda s: None)
    with pytest.raises(base.LLMUnauthorized):
        llm_handler._call_llama_server({"messages": []})
    assert calls == ["closed"]


def test_api_mode_429_then_ok(monkeypatch):
    _api_mode(monkeypatch)
    seq = [429, 200]

    class R:
        def __init__(self, code): self.status_code = code
        def close(self): pass
        def raise_for_status(self): pass
        def json(self): return {"choices": [{"message": {"content": "ok"}}], "usage": {"prompt_tokens": 1, "completion_tokens": 1}}

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R(seq.pop(0)))
    slept = []
    monkeypatch.setattr(llm_handler.time, "sleep", lambda s: slept.append(s))
    assert llm_handler._call_llama_server({"messages": []})["choices"][0]["message"]["content"] == "ok"
    assert slept == [1.0]


def test_local_mode_never_retries_http(monkeypatch):
    seq = [500]

    class R:
        def __init__(self, code): self.status_code = code
        def close(self): pass
        def raise_for_status(self): raise llm_handler.requests.HTTPError("500")

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R(seq.pop(0)))
    with pytest.raises(llm_handler.requests.HTTPError):
        llm_handler._call_llama_server({"messages": []})


def test_measure_prompt_tokens_is_none_in_api_mode(monkeypatch):
    _api_mode(monkeypatch)
    import Core.ai.context_guard as guard
    def no_http(*a, **k): raise AssertionError("HTTP 금지")
    monkeypatch.setattr(guard.requests, "post", no_http)
    assert guard.measure_prompt_tokens([{"role": "user", "content": "x"}], None, False) is None


def test_sse_without_done_is_ok_in_api_mode_if_finish_seen(monkeypatch):
    _api_mode(monkeypatch)

    class R:
        status_code = 200
        def __enter__(self): return self
        def __exit__(self, *a): return False
        def raise_for_status(self): pass
        def close(self): pass
        def iter_content(self, chunk_size=None):
            yield b'data: {"choices":[{"delta":{"content":"hi"},"finish_reason":null}]}\n'
            yield b'data: {"choices":[{"delta":{},"finish_reason":"stop"}]}\n'

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R())
    meta = {}
    assert [d.get("content") for d in llm_handler._stream_llm_sse_deltas({"stream": True}, meta=meta)] == ["hi"]
    assert meta["finished_normally"] is True and meta["finish_reason"] == "stop"
