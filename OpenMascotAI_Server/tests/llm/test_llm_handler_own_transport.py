# tests/ai/test_llm_handler_own_transport.py
"""own_transport 분기(스펙 2차 §2) — complete/stream 위임·purpose 전달·finish 처리·전환 신호 재호출·로컬 불변."""
import dataclasses

import pytest

import Core.llm.handler as llm_handler
import Core.llm.client as llm_client
import Core.runtime.server_config as server_config
from Core.llm.providers import base, registry
from Core.llm.providers.llama_local import CAPS as LOCAL_CAPS


@pytest.fixture(autouse=True)
def _restore(monkeypatch):
    snap = server_config.snapshot()
    registry.reset()
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    yield
    server_config._apply(snap)
    registry.reset()


OWN = dataclasses.replace(LOCAL_CAPS, grammar=False, id_slot=False, lora_toggle=False, special_stop=False,
                          count_tokens=False, serialize=False, warmup=False, gate_on_health=False,
                          requires_done=False, local_tokenizer=False, http_retry=False, own_transport=True)


class Spy(base.LlmProvider):
    name = "spy"
    capabilities = OWN

    def __init__(self):
        self.completes, self.streams = [], []

    def chat_url(self): return "http://unused"
    def model_name(self): return "spy-model"
    def context_tokens(self): return 8000
    def transform_payload(self, payload, purpose):
        return {**payload, "_purpose": purpose}
    def health(self): return {"status": "ok"}

    def complete(self, payload, purpose, cancel=None):
        self.completes.append((payload, purpose))
        return {"choices": [{"message": {"role": "assistant", "content": "완료"}, "finish_reason": "stop"}],
                "usage": {"prompt_tokens": 3, "completion_tokens": 1}}

    def stream(self, payload, purpose, cancel=None):
        self.streams.append((payload, purpose))
        yield {"content": "안"}
        yield {"tool_calls": [{"index": 0, "id": "c1", "type": "function", "function": {"name": "set_volume", "arguments": ""}}]}
        yield {"tool_calls": [{"index": 0, "function": {"arguments": '{"level":30}'}}]}
        yield {"finish_reason": "tool_calls", "usage": {"prompt_tokens": 5, "completion_tokens": 2}}


def _use(monkeypatch, spy):
    monkeypatch.setattr(registry, "active", lambda: spy)


def test_complete_is_delegated_with_purpose(monkeypatch):
    spy = Spy(); _use(monkeypatch, spy)
    out = llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    assert out == "완료"
    payload, purpose = spy.completes[0]
    assert purpose == "notification" and "_purpose" not in payload     # 전송 직전에 뺀다
    assert payload["messages"] and "max_tokens" in payload


def test_stream_is_delegated_and_finish_recorded(monkeypatch):
    spy = Spy(); _use(monkeypatch, spy)
    events = list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "볼륨"}], tools=[{"type": "function", "function": {"name": "set_volume", "parameters": {}}}]))
    assert ("content", "안") in events
    msg = [e for e in events if e[0] == "message"][0][1]
    assert msg["tool_calls"][0]["function"] == {"name": "set_volume", "arguments": '{"level":30}'}
    assert spy.streams[0][1] == "jarvis"


def test_cancellable_path_uses_stream_and_finish(monkeypatch):
    import threading
    spy = Spy(); _use(monkeypatch, spy)
    out = llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립", cancel=threading.Event())
    assert out == "안"                           # 취소 가능 경로는 스트림을 모아 비스트리밍 모양으로


def test_switch_transport_signal_recalls_once(monkeypatch):
    class Switching(Spy):
        def __init__(self):
            super().__init__(); self.capabilities = dataclasses.replace(OWN, own_transport=False); self.switched = False
        def transform_payload(self, payload, purpose): return {**payload, "_purpose": purpose}
        def retry_payload(self, err, payload):
            self.capabilities = OWN; self.switched = True
            raise base.LLMSwitchTransport()
    sw = Switching(); _use(monkeypatch, sw)

    class R:
        status_code = 400; text = '{"error":{"message":"use /v1/responses"}}'; content = text.encode()
        def close(self): pass
        def raise_for_status(self): raise llm_handler.requests.HTTPError("400", response=self)
    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R())
    out = llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    assert out == "완료" and sw.switched and len(sw.completes) == 1


def test_log_usage_appends_cache_hits_when_present(capsys):
    llm_handler._log_usage({"usage": {"prompt_tokens": 10, "completion_tokens": 4, "cache_read_input_tokens": 500}})
    llm_handler._log_usage({"usage": {"prompt_tokens": 10, "completion_tokens": 4, "cache_read_input_tokens": 0}})
    llm_handler._log_usage({"usage": {"prompt_tokens": 10, "completion_tokens": 4}})
    llm_handler._log_usage({"usage": {"prompt_tokens": 10, "completion_tokens": 4, "cache_write_tokens": 8600}})
    lines = capsys.readouterr().out.strip().splitlines()
    assert lines[0].endswith("prompt=10 completion=4 cache=500")
    assert lines[1].endswith("prompt=10 completion=4") and lines[2].endswith("prompt=10 completion=4")
    assert lines[3].endswith("prompt=10 completion=4 cache_write=8600")


def test_local_mode_untouched(monkeypatch):
    """로컬 모드 와이어 본문은 그대로다 — 내부 표식 _purpose(호출별 토큰 로그의 용도, 보고서 P10)는 페이로드에
    실리지만 llama-server로 보낼 때 _post_checked가 뺀다."""
    seen, sent = {}, {}

    class R:
        status_code = 200
        def raise_for_status(self): pass
        def json(self): return {"choices": [{"message": {"content": "ok"}}]}

    real_call = llm_client._call_llama_server
    monkeypatch.setattr(llm_client, "_call_llama_server", lambda payload: seen.update(p=payload) or real_call(payload))
    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: sent.update(kw["json"]) or R())
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    assert seen["p"]["_purpose"] == "chat"
    assert "_purpose" not in sent and "id_slot" in sent


def test_identity_transform_still_gets_purpose(monkeypatch):
    """안전판 — own_transport 프로바이더가 기본(무변환) transform_payload를 쓰더라도 complete가 올바른 purpose를 받는다."""
    class Identity(Spy):
        transform_payload = base.LlmProvider.transform_payload
    spy = Identity(); _use(monkeypatch, spy)
    out = llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    assert out == "완료"
    payload, purpose = spy.completes[0]
    assert purpose == "notification" and "_purpose" not in payload


def test_cancelled_own_transport_stream_raises_llm_cancelled(monkeypatch):
    """최종 리뷰: 어댑터가 취소로 조용히 끝나면 정상 종료로 표시하지 않는다 — 잘린 JSON이 관찰 파서로 새면 안 된다."""
    import threading

    class Cancelling(Spy):
        def stream(self, payload, purpose, cancel=None):
            yield {"content": '{"a":'}
            cancel.set()
            yield {"content": '1}'}
            yield {"finish_reason": "stop"}

    _use(monkeypatch, Cancelling())
    with pytest.raises(llm_handler.LLMCancelled):
        llm_handler._call_llama_server_cancellable({"messages": [], "_purpose": "observe"}, threading.Event())


def test_log_usage_records_to_ledger_in_api_mode(monkeypatch):
    from Core.llm import usage_ledger
    seen = []
    monkeypatch.setattr(usage_ledger, "record", lambda *a: seen.append(a))
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-sonnet-5"}); registry.reset()
    llm_handler._log_usage({"usage": {"prompt_tokens": 7, "completion_tokens": 3, "cache_read_input_tokens": 500}}, purpose="observe")
    llm_handler._log_usage({"usage": {"prompt_tokens": 7, "completion_tokens": 3, "cache_write_tokens": 900}}, purpose="jarvis")
    # 마지막 칸 = 캐시 쓰기 토큰(보고서 D9) — 없으면 None(원장이 0으로 센다)
    assert seen == [("anthropic", "claude-sonnet-5", "observe", 7, 3, 500, None),
                    ("anthropic", "claude-sonnet-5", "jarvis", 7, 3, None, 900)]


def test_log_usage_does_not_record_in_local_mode(monkeypatch):
    from Core.llm import usage_ledger
    seen = []
    monkeypatch.setattr(usage_ledger, "record", lambda *a: seen.append(a))
    server_config._apply({"LLM_PROVIDER_MODE": "local"}); registry.reset()
    llm_handler._log_usage({"usage": {"prompt_tokens": 7, "completion_tokens": 3}}, purpose="chat")
    assert seen == []
