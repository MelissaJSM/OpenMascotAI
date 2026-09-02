# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_handler_cancel.py
# 취소 가능 LLM 호출(스펙 2026-09-02 §4-3) — SSE 조립이 비스트리밍 응답 모양과 같고, cancel 시 LLMCancelled + 스트림 close.
# 리뷰 반영: 첫 토큰 대기 중(프롬프트 평가) 취소·finish_reason 보존·[DONE] 이후 취소 무시.
# ──────────────────────────────────────────────────────────────────────────────
import threading
import time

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
    def fake(payload, meta=None, cancel=None):
        assert payload["stream"] is True
        for it in items:
            yield it
    return fake


class _FakeResp:
    """가짜 requests 스트리밍 응답. chunks를 소진한 뒤 block=True면 close()될 때까지
    (threading.Event) 대기하다가, close되면(워처 스레드가 취소로 close 호출) 예외를 던져
    실제 소켓 read가 close로 끊기는 상황을 흉내낸다."""

    def __init__(self, chunks, block=False):
        self._chunks = list(chunks)
        self._block = block
        self._closed = threading.Event()
        self.exited = False

    def raise_for_status(self):
        pass

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc, tb):
        self.exited = True
        self._closed.set()
        return False

    def close(self):
        self._closed.set()

    def iter_content(self, chunk_size=None):
        for c in self._chunks:
            yield c
        if self._block:
            self._closed.wait()
            raise ConnectionError("closed by cancel watcher")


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

    def fake(payload, meta=None, cancel=None):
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


# ── 리뷰 반영분: 첫 토큰(프롬프트 평가) 대기 중 취소·finish_reason 보존 ──────────

def test_real_response_is_closed_on_cancel(monkeypatch):
    """실제 requests.post 경로(전체 _stream_llm_sse_deltas)를 태운다 — 첫 델타를 받은 뒤
    두 번째 청크를 기다리며 블록된 상태에서 cancel을 세트하면, 워처 스레드가 resp.close()로
    블로킹 read를 깨워 LLMCancelled로 끝나야 한다(프롬프트 평가 구간 취소 핀)."""
    fake_resp = _FakeResp([b'data: {"choices":[{"delta":{"content":"a"}}]}\n'], block=True)
    monkeypatch.setattr(llm_handler.requests, "post", lambda *a, **k: fake_resp)

    cancel = threading.Event()
    box = {}

    def run():
        try:
            llm_handler._call_llama_server_cancellable({}, cancel)
        except llm_handler.LLMCancelled:
            box["cancelled"] = True
        except Exception as e:  # pragma: no cover - 실패 시 진단용
            box["error"] = e

    t = threading.Thread(target=run)
    t.start()
    time.sleep(0.05)          # 첫 델타 소비 후 다음 청크를 기다리며 블록될 시간을 준다
    cancel.set()
    t.join(timeout=1.0)

    assert not t.is_alive()
    assert box.get("cancelled") is True, box
    assert fake_resp.exited is True


def test_done_terminated_stream_returns_and_closes(monkeypatch):
    """[DONE]으로 정상 종료되면 RuntimeError 없이 조립 결과를 돌려주고 finish_reason을 보존한다."""
    body = (
        b'data: {"choices":[{"delta":{"content":"a"}}]}\n'
        b'data: {"choices":[{"delta":{},"finish_reason":"length"}]}\n'
        b'data: [DONE]\n'
    )
    fake_resp = _FakeResp([body], block=False)
    monkeypatch.setattr(llm_handler.requests, "post", lambda *a, **k: fake_resp)

    res = llm_handler._call_llama_server_cancellable({}, threading.Event())
    msg = res["choices"][0]["message"]
    assert msg["content"] == "a"
    assert res["choices"][0]["finish_reason"] == "length"
    assert fake_resp.exited is True


def test_cancel_after_last_delta_returns_result(monkeypatch):
    """스트림이 [DONE]으로 이미 정상 종료됐다면, 그 뒤 cancel이 세트돼 있어도 결과를 그대로 돌려준다."""
    def fake(payload, meta=None, cancel=None):
        yield {"content": "ok"}
        if meta is not None:
            meta["finished_normally"] = True

    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", fake)
    # is_set() 1번째 호출(델타 처리 전)은 False, 2번째(루프 종료 후 점검)부터 True
    res = llm_handler._call_llama_server_cancellable({}, _CancelAfter(1))
    assert res["choices"][0]["message"]["content"] == "ok"


def test_tool_calls_only_response_has_empty_content(monkeypatch):
    def fake(payload, meta=None, cancel=None):
        yield {"tool_calls": [{"index": 0, "id": "t1", "function": {"name": "f", "arguments": "{}"}}]}
        if meta is not None:
            meta["finished_normally"] = True

    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", fake)
    res = llm_handler._call_llama_server_cancellable({}, threading.Event())
    msg = res["choices"][0]["message"]
    assert msg["content"] == ""
    assert msg["tool_calls"][0]["id"] == "t1"


def test_llm_cancelled_propagates_and_releases_lock(monkeypatch):
    monkeypatch.setattr(llm_handler, "_prepare_llm_payload", lambda *a, **k: {})
    ev = threading.Event()
    ev.set()
    with pytest.raises(llm_handler.LLMCancelled):
        llm_handler._execute_llm_request([], cancel=ev)
    acquired = llm_handler.model_lock.acquire(blocking=False)
    assert acquired is True
    if acquired:
        llm_handler.model_lock.release()
