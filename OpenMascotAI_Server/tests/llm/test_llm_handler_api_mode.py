"""프로바이더 시임(스펙 §4) — 로컬 모드 페이로드 골든·purpose 전달·락 분기·_post_checked 게이트웨이·API 모드 통합(변환·재시도·SSE 종료)."""
import contextlib
import logging
import threading

import pytest

import Core.llm.handler as llm_handler
import Core.llm.client as llm_client
import Core.llm.payload as llm_payload
import Core.memory.extract as extract
import Core.runtime.secrets as secrets
import Core.runtime.server_config as server_config
from Core.llm.providers import base, registry


@pytest.fixture(autouse=True)
def _restore(monkeypatch):
    snap = server_config.snapshot()
    registry.reset()
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    monkeypatch.setattr(llm_payload, "_lora_off_override", [{"id": 0, "scale": 0.0}])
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

    monkeypatch.setattr(llm_client, "_call_llama_server", fake_call)
    return seen


LOCAL_WIRE_KEYS = {"model", "messages", "stream", "max_tokens", "chat_template_kwargs", "stop", "id_slot"}
# _purpose는 내부 표식(호출별 토큰 로그의 용도, 보고서 P10) — 페이로드에는 실리고 와이어에서는 _post_checked가 뺀다.
LOCAL_KEYS = LOCAL_WIRE_KEYS | {"_purpose"}


def test_local_wire_body_is_the_golden_set(monkeypatch):
    """llama-server가 받는 본문 자체는 그대로다 — 내부 표식은 POST 직전에 빠진다."""
    sent = []

    class R:
        status_code = 200
        def raise_for_status(self): pass
        def json(self): return {"choices": [{"message": {"content": "{}"}}]}

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: sent.append(kw["json"]) or R())
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    assert set(sent[0]) == LOCAL_WIRE_KEYS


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
    assert p["json_schema"] == extract.EXTRACT_JSON_SCHEMA and p["temperature"] == 0.2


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

    monkeypatch.setattr(llm_client, "_stream_llm_sse_deltas", fake_stream)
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
    monkeypatch.setattr(llm_client.time, "sleep", lambda d: slept.append(d))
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
    monkeypatch.setattr(llm_payload, "_lora_off_override", None)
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
    monkeypatch.setattr(llm_client.time, "sleep", lambda s: None)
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
    monkeypatch.setattr(llm_client.time, "sleep", lambda s: slept.append(s))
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
    import Core.llm.context_guard as guard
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


# ── 스트리밍 경로의 프로바이더 재시도 훅(최종 리뷰 1) ──────────────────────────────────────────

class _SseOk:
    status_code = 200
    def __enter__(self): return self
    def __exit__(self, *a): return False
    def raise_for_status(self): pass
    def close(self): pass
    def iter_content(self, chunk_size=None):
        yield b'data: {"choices":[{"delta":{"content":"hi"},"finish_reason":null}]}\n'
        yield b'data: {"choices":[{"delta":{},"finish_reason":"stop"}]}\n'
        yield b'data: [DONE]\n'


class _Bad400:
    """OpenAI식 unsupported_parameter(max_tokens) 400 — 추론 모델 프로필 전환을 유도한다."""
    status_code = 400
    text = '{"error":{"code":"unsupported_parameter","param":"max_tokens","message":"Unsupported parameter: max_tokens"}}'
    content = text.encode()
    def close(self): pass
    def raise_for_status(self):
        raise llm_handler.requests.HTTPError("HTTP 400", response=self)


def test_chat_stream_uses_provider_retry_hook(monkeypatch):
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _SseOk()])
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "안녕"}])
    out = list(llm_handler.generate_chat_response_stream("안녕", [], "중립"))
    assert out == ["hi"]
    assert len(calls) == 2
    second = calls[1]["json"]
    assert "max_completion_tokens" in second and "max_tokens" not in second
    assert "temperature" not in second


def test_jarvis_stream_uses_provider_retry_hook(monkeypatch):
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _SseOk()])
    events = list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "안녕"}], []))
    assert ("content", "hi") in events
    assert len(calls) == 2 and "max_completion_tokens" in calls[1]["json"]


# ── _post_checked: 키 없으면 호출 전 차단·API 타임아웃·401 문구(최종 리뷰 5·6·7) ──────────────────

def test_requires_key_per_provider(monkeypatch):
    assert registry.active().requires_key() is False       # 로컬
    assert base.LlmProvider().requires_key() is False
    _api_mode(monkeypatch)
    assert registry.active().requires_key() is True


def test_api_mode_without_key_raises_before_http(monkeypatch):
    _api_mode(monkeypatch)
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: None)
    registry.reset()
    calls = _patch_post(monkeypatch, [])
    with pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._call_llama_server({"messages": []})
    assert calls == []
    # 문구는 ui_text 템플릿째 — exc_text·exc_tech를 거쳐도 받는 쪽(웹 tMeta)이 번역한다. 캐릭터 앱 말풍선까지 가므로 어디서(관리 패널의
    # 대화 모델 탭) 무엇을 할지([설정 적용]까지 — 키는 [설정 적용] 때 저장된다, 계획 7·8)
    assert str(excinfo.value) == "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"
    assert excinfo.value.args[0].i18n == {"tpl": "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요", "args": []}


def test_local_mode_without_auth_header_still_posts(monkeypatch):
    """로컬은 requires_key=False — 내부 키 헤더가 비어도 차단하지 않는다(로컬 인증은 llama-server 몫)."""
    monkeypatch.setattr(llm_handler, "_llm_auth_headers", lambda: {})
    calls = _patch_post(monkeypatch, [_FakeResp()])
    llm_handler._post_checked({"messages": []}, stream=False)
    assert len(calls) == 1


def test_post_checked_timeout_by_mode(monkeypatch):
    """로컬은 연결 10초·읽기 600초를 나눈다(보고서 P9) — 읽기 타임아웃이 프롬프트 평가(첫 바이트 전)를 포함하므로
    120초 하나로 묶으면 느린 PC의 긴 프롬프트가 끊긴다. 취소는 별도 경로라 길어도 안전하다. API 모드는 그대로."""
    calls = _patch_post(monkeypatch, [_FakeResp()])
    llm_handler._post_checked({"messages": []}, stream=False)
    assert calls[0]["timeout"] == (10, 600) == llm_client._LOCAL_TIMEOUT
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_FakeResp()])
    llm_handler._post_checked({"messages": []}, stream=True)
    assert calls[0]["timeout"] == (10, 60)


class _LogLines(logging.Handler):
    """로거 하나에 직접 다는 기록 모음 — 'system' 로거는 관리 패널 로그 다리(setup_manager_loggers)가 위로 넘기지 않게 해 caplog가 못 볼 수 있다."""
    def __init__(self, name):
        super().__init__(logging.DEBUG)
        self.lines, self.logger = [], logging.getLogger(name)

    def emit(self, record):
        self.lines.append(record.getMessage())

    def __enter__(self):
        self.logger.addHandler(self)
        return self

    def __exit__(self, *exc):
        self.logger.removeHandler(self)


def test_unauthorized_message_by_mode(monkeypatch):
    _patch_post(monkeypatch, [_FakeResp(401)])
    with _LogLines("server.llm") as local_log, pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    # 캐릭터 앱 말풍선까지 가는 글 — 엔진 이름·상태 번호 없이 할 일(계획 8). 번호는 서버 기록에만(8단계 검토)
    assert excinfo.value.args[0].i18n == {"tpl": "대화 엔진이 서버의 요청을 받아들이지 않았습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요",
                                          "args": []}
    assert any("HTTP 401" in line for line in local_log.lines), local_log.lines
    _api_mode(monkeypatch)
    key = "sk-test-SECRETKEY-0123456789"
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: key)
    registry.reset()
    # 401 — 키를 받아들이지 않았다: 키를 다시 넣으라고 한다
    _patch_post(monkeypatch, [_FakeResp(401)])
    with _LogLines("system.llm_api") as api_log, pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    assert excinfo.value.args[0].i18n == {"tpl": "외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요", "args": []}
    # 403 — 키는 맞고 그 모델을 쓸 권한이 없다: 키를 다시 넣으라고 하지 않는다(Anthropic 어댑터와 같은 문구 — 8단계 검토)
    _patch_post(monkeypatch, [_FakeResp(403)])
    with api_log, pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    assert excinfo.value.args[0].i18n == {"tpl": "API 키에 이 모델을 쓸 권한이 없습니다 — 관리 패널의 대화 모델 탭에서 키와 모델을 확인하세요", "args": []}
    assert "HTTP" not in str(excinfo.value)
    # 상태 번호는 기록에 남고(화면 글에서 뺐다) 키는 남지 않는다
    assert [line for line in api_log.lines if "HTTP 401" in line] and [line for line in api_log.lines if "HTTP 403" in line], api_log.lines
    assert not [line for line in api_log.lines if key in line or "SECRETKEY" in line]


@pytest.mark.parametrize("status, tpl", [(401, base.KEY_REJECTED_TEXT), (403, base.KEY_FORBIDDEN_TEXT)])
def test_key_refused_texts_by_status(status, tpl):
    """키 거부 문구 한 곳(providers/base.key_refused) — 401은 키를 다시 넣으라고, 403은 키와 모델(권한)을 확인하라고. 상태 번호는 글에 없다."""
    with _LogLines("system.llm_api") as log:
        err = base.key_refused(status)
    assert isinstance(err, base.LLMUnauthorized) and str(err) == tpl and err.args[0].i18n == {"tpl": tpl, "args": []}
    assert str(status) not in str(err) and log.lines == [f"외부 서비스가 API 키를 거부했습니다 (HTTP {status})"]


# ── 프로바이더 재시도 연쇄(최대 3회)·도구 호출 불가 모델(2026-09-10 gpt-6-astra 실측) ──────────────

class _Bad400StreamOptions:
    status_code = 400
    text = '{"error":{"code":"unsupported_parameter","param":"stream_options","message":"Unsupported parameter: stream_options"}}'
    content = text.encode()
    def close(self): pass
    def raise_for_status(self):
        raise llm_handler.requests.HTTPError("HTTP 400", response=self)


class _Bad400ToolsNeedResponses:
    """gpt-6-astra 실측 본문 — /v1/chat/completions에서는 도구 호출 불가."""
    status_code = 400
    text = ('{"error":{"code":null,"param":"reasoning_effort","message":"Function tools with reasoning_effort are not '
            'supported for gpt-6-astra in /v1/chat/completions. To use function tools, use /v1/responses or set '
            "reasoning_effort to 'none'.\"}}")
    content = text.encode()
    def close(self): pass
    def raise_for_status(self):
        raise llm_handler.requests.HTTPError("HTTP 400", response=self)


class _JsonOk:
    status_code = 200
    def close(self): pass
    def raise_for_status(self): pass
    def json(self): return {"choices": [{"message": {"content": "ok"}}]}


def test_chained_provider_retries_within_one_request(monkeypatch):
    """max_tokens 거부 → 프로필 전환 → stream_options 거부 → 생략 → 성공: 한 요청 안에서 두 번 고쳐 간다."""
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _Bad400StreamOptions(), _SseOk()])
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "안녕"}])
    assert list(llm_handler.generate_chat_response_stream("안녕", [], "중립")) == ["hi"]
    assert len(calls) == 3
    third = calls[2]["json"]
    assert "max_completion_tokens" in third and "stream_options" not in third


def test_chained_retries_non_stream(monkeypatch):
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _Bad400StreamOptions(), _JsonOk()])
    out = llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    assert out == "ok" and len(calls) == 3


def test_retry_chain_gives_up_after_max(monkeypatch):
    """같은 400이 계속 오면(고쳐도 안 바뀜) 상한(_PROVIDER_RETRY_MAX) 뒤 HTTPError."""
    _api_mode(monkeypatch)
    # 프로필을 켜도 계속 stream_options 거부 → 두 번째부터는 retry_payload가 같은 페이로드를 돌려주며 무한 반복할 수 있다
    calls = _patch_post(monkeypatch, [_Bad400StreamOptions()] * 6)
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "안녕"}])
    with pytest.raises((llm_handler.requests.HTTPError, RuntimeError)):
        list(llm_handler.generate_chat_response_stream("안녕", [], "중립"))
    assert len(calls) <= llm_handler._PROVIDER_RETRY_MAX + 1


class _Bad400EffortNoneRejected:
    """gpt-6-astra 실측 — reasoning_effort:none 자체를 거부(지원 목록 low/medium/high/xhigh)."""
    status_code = 400
    text = ('{"error":{"code":"unsupported_value","param":"reasoning_effort","message":"Unsupported value: '
            "'reasoning_effort' does not support 'none' with this model. Supported values are: 'low', 'medium', 'high', and 'xhigh'.\"}}")
    content = text.encode()
    def close(self): pass
    def raise_for_status(self):
        raise llm_handler.requests.HTTPError("HTTP 400", response=self)


_TOOLS = [{"type": "function", "function": {"name": "t", "description": "d", "parameters": {"type": "object", "properties": {}}}}]


def test_tools_need_effort_none_is_fixed_in_one_request(monkeypatch):
    """gpt-5.6 계열: max_tokens 거부 → '도구는 reasoning_effort none 필요' → none 붙여 성공(요청 3회)."""
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _Bad400ToolsNeedResponses(), _SseOk()])
    events = list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "안녕"}], _TOOLS))
    assert ("content", "hi") in events and len(calls) == 3
    assert calls[2]["json"]["reasoning_effort"] == "none" and "max_completion_tokens" in calls[2]["json"]
    # 이후 tools 요청은 처음부터 none을 싣고, tools 없는 요청엔 안 싣는다
    p = registry.active()
    assert p.transform_payload({"messages": [], "tools": _TOOLS, "max_tokens": 10}, "jarvis")["reasoning_effort"] == "none"
    assert "reasoning_effort" not in p.transform_payload({"messages": [], "max_tokens": 10}, "chat")


def test_tools_unsupported_switches_to_responses(monkeypatch):
    """gpt-6-astra: none마저 거부 → 인스턴스가 Responses 전송으로 전환하고 같은 요청을 own_transport로 재호출."""
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _Bad400ToolsNeedResponses(), _Bad400EffortNoneRejected()])
    p = registry.active()
    done = []
    monkeypatch.setattr(type(p), "stream", lambda self, payload, purpose, cancel=None: (done.append(purpose) or iter([{"content": "hi"}, {"finish_reason": "stop"}])), raising=False)
    events = list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "안녕"}], _TOOLS))
    assert ("content", "hi") in events and len(calls) == 3
    assert p.capabilities.own_transport is True and done == ["jarvis"]
    assert p._use_responses is True


def test_tools_unsupported_message_without_tools_is_not_special(monkeypatch):
    """같은 본문이라도 tools가 없는 요청이면 판정하지 않는다(None → 그냥 HTTPError)."""
    from Core.llm.providers.openai_compat import OpenAICompatProvider
    p = OpenAICompatProvider(preset="openai", base_url="", model="gpt-6-astra", context_tokens=1000)
    err = llm_handler.requests.HTTPError("400", response=_Bad400ToolsNeedResponses())
    assert p.retry_payload(err, {"messages": []}) is None


# ── SSE usage 원장 기록은 스트림당 1회(마지막 값)만(3차 최종 리뷰 1) ──────────────────────────────

class _SseCumulativeUsage:
    """Gemini OpenAI 호환·vLLM(continuous_usage_stats)처럼 매 청크에 '누적' usage를 싣는 응답(10→20→30)."""
    status_code = 200
    def __enter__(self): return self
    def __exit__(self, *a): return False
    def raise_for_status(self): pass
    def close(self): pass
    def iter_content(self, chunk_size=None):
        yield b'data: {"choices":[{"delta":{"content":"a"},"finish_reason":null}],"usage":{"prompt_tokens":5,"completion_tokens":10}}\n'
        yield b'data: {"choices":[{"delta":{"content":"b"},"finish_reason":null}],"usage":{"prompt_tokens":5,"completion_tokens":20}}\n'
        yield b'data: {"choices":[{"delta":{},"finish_reason":"stop"}],"usage":{"prompt_tokens":5,"completion_tokens":30}}\n'
        yield b'data: [DONE]\n'


class _SseCumulativeUsageNoDone(_SseCumulativeUsage):
    """[DONE] 없이 finish_reason 뒤 연결을 닫는 서비스 — API 모드는 정상 종료로 본다."""
    def iter_content(self, chunk_size=None):
        for line in super().iter_content(chunk_size):
            if line.startswith(b"data: [DONE]"):
                return
            yield line


def _capture_ledger(monkeypatch):
    from Core.llm import usage_ledger
    seen = []
    monkeypatch.setattr(usage_ledger, "record", lambda *a: seen.append(a))
    return seen


def test_sse_cumulative_usage_recorded_once_with_last_value(monkeypatch):
    _api_mode(monkeypatch)
    seen = _capture_ledger(monkeypatch)
    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: _SseCumulativeUsage())
    meta = {}
    out = [d.get("content") for d in llm_handler._stream_llm_sse_deltas({"stream": True, "_purpose": "observe"}, meta=meta)]
    assert out == ["a", "b"] and meta["finished_normally"] is True
    assert len(seen) == 1                                   # 청크 3개에 usage가 실렸어도 원장 기록은 1회
    preset, model, purpose, prompt, completion, cache, cache_write = seen[0]
    assert (purpose, prompt, completion) == ("observe", 5, 30)   # 마지막(누적 총합) 값


def test_sse_usage_recorded_once_without_done(monkeypatch):
    _api_mode(monkeypatch)
    seen = _capture_ledger(monkeypatch)
    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: _SseCumulativeUsageNoDone())
    meta = {}
    out = [d.get("content") for d in llm_handler._stream_llm_sse_deltas({"stream": True}, meta=meta)]
    assert out == ["a", "b"] and meta["finished_normally"] is True and meta["finish_reason"] == "stop"
    assert len(seen) == 1 and seen[0][2:5] == ("chat", 5, 30)
