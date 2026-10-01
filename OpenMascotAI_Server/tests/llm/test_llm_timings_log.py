# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_llm_timings_log.py
# 호출별 토큰 한 줄 로그(보고서 P10) — llama-server 응답의 timings(prompt_n·cache_n·prompt_ms·predicted_n)를
# 용도와 함께 "[LLM 토큰]" 한 줄로 남긴다. 스트림은 마지막 청크, 단발은 응답 본문. timings가 없으면(API 모드) 안 찍는다.
# 용도는 호출부가 _prepare_llm_payload(purpose=)로 넘긴 _purpose — 와이어 본문에서는 빠진다.
# ──────────────────────────────────────────────────────────────────────────────
import logging

import pytest

import Core.llm.client as llm_client
import Core.llm.handler as llm_handler
import Core.llm.payload as llm_payload
import Core.runtime.secrets as secrets
import Core.runtime.server_config as server_config
from Core.llm.providers import registry

TIMINGS = '{"cache_n":5000,"prompt_n":1234,"prompt_ms":456.4,"prompt_per_second":2700.1,"predicted_n":78,"predicted_ms":900.0}'


class _Sse:
    """llama-server 스트림처럼 마지막(finish_reason) 청크에 timings를 싣는 응답. with_timings=False면 API 서비스 모양."""
    status_code = 200

    def __init__(self, with_timings=True):
        self.with_timings = with_timings

    def __enter__(self): return self
    def __exit__(self, *a): return False
    def raise_for_status(self): pass
    def close(self): pass

    def iter_content(self, chunk_size=None):
        yield b'data: {"choices":[{"delta":{"content":"a"},"finish_reason":null}]}\n'
        last = '{"choices":[{"delta":{},"finish_reason":"stop"}]'
        last += (',"timings":' + TIMINGS + '}') if self.with_timings else '}'
        yield f"data: {last}\n".encode()
        yield b"data: [DONE]\n"


class _Json:
    """단발(non-stream) 응답 — 본문 최상위에 timings."""
    status_code = 200

    def __init__(self, body):
        self._body = body

    def raise_for_status(self): pass
    def json(self): return self._body


def _token_lines(caplog):
    return [r.getMessage() for r in caplog.records if "[LLM 토큰]" in r.getMessage()]


@pytest.fixture(autouse=True)
def _info_logs(caplog):
    caplog.set_level(logging.INFO, logger="server.llm")


@pytest.fixture(autouse=True)
def _restore_config(monkeypatch):
    """_apply()가 설정 전역을 바꾸므로 테스트 뒤 되돌린다. LoRA 목록은 네트워크 조회 없이 비워 둔다."""
    snap = server_config.snapshot()
    monkeypatch.setattr(llm_payload, "_lora_off_override", [])
    yield
    server_config._apply(snap)
    registry.reset()


def test_local_stream_logs_last_chunk_timings_once(monkeypatch, caplog):
    monkeypatch.setattr(llm_client.requests, "post", lambda url, **kw: _Sse())
    out = [d.get("content") for d in llm_client._stream_llm_sse_deltas({"stream": True, "_purpose": "observe"})]
    assert out == ["a"]
    assert _token_lines(caplog) == ["[LLM 토큰] 용도=observe 평가 1234(재사용 5000) 456ms 생성 78"]


def test_stream_without_timings_logs_nothing(monkeypatch, caplog):
    """API 모드(외부 서비스)는 timings를 보내지 않는다 — 줄을 찍지 않는다."""
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x"})
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    registry.reset()
    monkeypatch.setattr(llm_client.requests, "post", lambda url, **kw: _Sse(with_timings=False))
    list(llm_client._stream_llm_sse_deltas({"stream": True, "_purpose": "chat"}))
    assert _token_lines(caplog) == []


def test_non_stream_response_timings_are_logged(monkeypatch, caplog):
    body = {"choices": [{"message": {"content": "ok"}}], "timings": {"prompt_n": 3, "cache_n": 0,
                                                                      "prompt_ms": 12.6, "predicted_n": 1}}
    monkeypatch.setattr(llm_client.requests, "post", lambda url, **kw: _Json(body))
    llm_client._call_llama_server({"messages": [], "_purpose": "warmup"})
    assert _token_lines(caplog) == ["[LLM 토큰] 용도=warmup 평가 3(재사용 0) 13ms 생성 1"]


def test_purpose_defaults_to_llm_when_payload_has_none(monkeypatch, caplog):
    monkeypatch.setattr(llm_client.requests, "post", lambda url, **kw: _Sse())
    list(llm_client._stream_llm_sse_deltas({"stream": True}))
    assert _token_lines(caplog)[0].startswith("[LLM 토큰] 용도=llm ")


def test_broken_timings_are_ignored(monkeypatch, caplog):
    body = {"choices": [{"message": {"content": "ok"}}], "timings": {"prompt_n": "많이"}}
    monkeypatch.setattr(llm_client.requests, "post", lambda url, **kw: _Json(body))
    assert llm_client._call_llama_server({"messages": []})["choices"][0]["message"]["content"] == "ok"
    assert _token_lines(caplog) == []


def test_caller_purpose_reaches_the_log_but_not_the_wire(monkeypatch, caplog):
    """로컬 요청도 _purpose(호출부가 넘긴 용도)를 싣는다 — 줄에는 용도가 찍히고, llama-server로 가는 본문에서는 빠진다."""
    monkeypatch.setattr(llm_payload, "GLOBAL_TOKENIZER", None)
    sent = []
    body = {"choices": [{"message": {"content": "응"}}], "timings": {"prompt_n": 10, "cache_n": 900,
                                                                     "prompt_ms": 30.0, "predicted_n": 5}}
    monkeypatch.setattr(llm_client.requests, "post", lambda url, **kw: sent.append(kw["json"]) or _Json(body))
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "")
    llm_handler.run_memory_request([{"role": "user", "content": "x"}])
    assert [line.split()[2] for line in _token_lines(caplog)] == ["용도=chat", "용도=memory"]
    assert all("_purpose" not in b for b in sent) and len(sent) == 2


def test_warmup_payload_is_marked_warmup():
    for with_image in (False, True):
        assert llm_payload.build_warmup_payload(with_image)["_purpose"] == "warmup"


def test_token_line_passes_the_manager_output_filter():
    """관리 로그창 필터(NOISY_KEYWORDS)에 걸려 숨거나 오류색으로 칠해지지 않는 문구다."""
    from Core.manager.output_pipeline import NOISY_KEYWORDS
    from Core.runtime.failure_diagnosis import classify_line
    line = "[server.llm] [LLM 토큰] 용도=jarvis 평가 7731(재사용 0) 9822ms 생성 64"
    assert not any(k in line for k in NOISY_KEYWORDS)
    assert classify_line(line) is None
