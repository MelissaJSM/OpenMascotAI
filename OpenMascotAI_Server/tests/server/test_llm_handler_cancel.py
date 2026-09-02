# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_llm_handler_cancel.py
# 취소 가능 LLM 호출(스펙 2026-09-02 §4-3) — SSE 조립이 비스트리밍 응답 모양과 같고, cancel 시 LLMCancelled + 스트림 close.
# ──────────────────────────────────────────────────────────────────────────────
import threading

import pytest

import Core.ai.llm_handler as llm_handler


class _CancelAfter:
    """is_set()이 n번째 호출부터 True — 조각 경계 취소를 흉내낸다."""
    def __init__(self, n):
        self.n = n
        self.calls = 0

    def is_set(self):
        self.calls += 1
        return self.calls > self.n


def _deltas(*items):
    def fake(payload):
        assert payload["stream"] is True
        for it in items:
            yield it
    return fake


def test_cancellable_call_assembles_like_non_streaming(monkeypatch):
    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", _deltas(
        {"content": "안녕"}, {"content": "하세요"},
        {"tool_calls": [{"index": 0, "id": "t1", "function": {"name": "web_search", "arguments": '{"q":'}}]},
        {"tool_calls": [{"index": 0, "function": {"arguments": '"x"}'}}]},
    ))
    res = llm_handler._call_llama_server_cancellable({"stream": False, "messages": []}, threading.Event())
    msg = res["choices"][0]["message"]
    assert msg["content"] == "안녕하세요"
    assert msg["tool_calls"][0]["id"] == "t1"
    assert msg["tool_calls"][0]["function"] == {"name": "web_search", "arguments": '{"q":"x"}'}


def test_cancel_mid_stream_raises_and_closes_generator(monkeypatch):
    closed = []

    def fake(payload):
        try:
            yield {"content": "첫"}
            yield {"content": "둘"}
            yield {"content": "셋"}
        finally:
            closed.append(True)       # with requests.post(...) 블록 종료 = 응답 close

    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", fake)
    with pytest.raises(llm_handler.LLMCancelled):
        llm_handler._call_llama_server_cancellable({}, _CancelAfter(1))
    assert closed == [True]


def test_execute_request_routes_by_cancel(monkeypatch):
    seen = []
    monkeypatch.setattr(llm_handler, "_prepare_llm_payload", lambda *a, **k: {"stream": False})
    monkeypatch.setattr(llm_handler, "_call_llama_server",
                        lambda p: seen.append("plain") or {"choices": [{"message": {"content": "a"}}]})
    monkeypatch.setattr(llm_handler, "_call_llama_server_cancellable",
                        lambda p, c: seen.append("cancellable") or {"choices": [{"message": {"content": "b"}}]})
    msgs = [{"role": "user", "content": "x"}]
    assert llm_handler._execute_llm_request(msgs) == "a"
    assert llm_handler._execute_llm_request(msgs, cancel=threading.Event()) == "b"
    assert seen == ["plain", "cancellable"]


def test_execute_request_preset_cancel_skips_request(monkeypatch):
    """락을 기다리는 동안 취소됐다면 요청을 보내지 않는다."""
    monkeypatch.setattr(llm_handler, "_prepare_llm_payload", lambda *a, **k: {})
    called = []
    monkeypatch.setattr(llm_handler, "_call_llama_server_cancellable", lambda p, c: called.append(1))
    ev = threading.Event()
    ev.set()
    with pytest.raises(llm_handler.LLMCancelled):
        llm_handler._execute_llm_request([], cancel=ev)
    assert called == []


def test_summary_request_passes_cancel(monkeypatch):
    monkeypatch.setattr(llm_handler, "_call_llama_server_cancellable",
                        lambda p, c: {"choices": [{"message": {"content": " 요약 "}}]})
    out = llm_handler.run_summary_request([{"role": "user", "content": "x"}], 100, cancel=threading.Event())
    assert out == "요약"


def test_generate_llm_response_forwards_cancel_for_observe_and_notification(monkeypatch):
    got = []
    monkeypatch.setattr(llm_handler, "_execute_llm_request",
                        lambda *a, **k: got.append(k.get("cancel")) or "{}")
    monkeypatch.setattr(llm_handler, "_build_observe_messages", lambda *a, **k: [])
    monkeypatch.setattr(llm_handler, "_build_notification_messages", lambda *a, **k: [])
    ev = threading.Event()
    llm_handler.generate_llm_response("u", [], llm_handler.InputTypeValue.OBSERVE, "", cancel=ev)
    llm_handler.generate_llm_response("u", [], llm_handler.InputTypeValue.NOTIFICATION, "Neutral", cancel=ev)
    assert got == [ev, ev]
