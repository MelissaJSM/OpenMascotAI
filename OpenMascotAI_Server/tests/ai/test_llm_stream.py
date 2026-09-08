# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_stream.py
# LLM SSE 스트리밍 — 델타 순차 yield·[DONE] 종료·취소 이벤트·think 블록 보류.
# ──────────────────────────────────────────────────────────────────────────────
import json
import threading

import pytest

import Core.ai.llm_handler as llm_handler


def _sse(content):
    body = json.dumps({"choices": [{"delta": {"content": content}}]}, ensure_ascii=False)
    return ("data: " + body + "\n\n").encode("utf-8")


_DONE = b"data: [DONE]\n\n"


class FakeResp:
    def __init__(self, chunks):
        self._chunks = chunks

    def __enter__(self): return self
    def __exit__(self, *a): return False
    def raise_for_status(self): pass

    def iter_content(self, chunk_size=None):
        yield from self._chunks


def _patch_stream(monkeypatch, chunks):
    calls = {}

    def fake_post(url, json=None, headers=None, timeout=None, stream=False):
        calls["payload"] = json
        calls["stream"] = stream
        return FakeResp(chunks)

    monkeypatch.setattr(llm_handler.requests, "post", fake_post)
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "hi"}])
    return calls


def test_stream_yields_deltas_in_order(monkeypatch):
    calls = _patch_stream(monkeypatch, [_sse("안녕"), _sse("하세요!"), _DONE])
    out = list(llm_handler.generate_chat_response_stream("hi", [], ""))
    assert out == ["안녕", "하세요!"]
    assert calls["payload"]["stream"] is True
    assert calls["stream"] is True


def test_stream_carries_activity_block(monkeypatch):
    """activity_block(스펙 2026-09-08 quiet-observe §3-2)이 실제 _build_chat_messages를 거쳐
    스트리밍 페이로드의 마지막 user 메시지까지 실려 간다(_build_chat_messages는 가짜로 바꾸지 않는다)."""
    calls = {}

    def fake_post(url, json=None, headers=None, timeout=None, stream=False):
        calls["payload"] = json
        return FakeResp([_sse("응답"), _DONE])

    monkeypatch.setattr(llm_handler.requests, "post", fake_post)
    out = list(llm_handler.generate_chat_response_stream(
        "안녕", [], "", activity_block="14:02~ 코딩 (지금)"))
    assert out == ["응답"]
    assert "[최근 화면 활동]\n14:02~ 코딩 (지금)" in calls["payload"]["messages"][-1]["content"]


def test_stream_chunk_split_mid_line(monkeypatch):
    """SSE 한 줄이 청크 경계에서 잘려 와도 버퍼링으로 복원한다."""
    whole = _sse("가나다")
    _patch_stream(monkeypatch, [whole[:10], whole[10:], _DONE])
    out = list(llm_handler.generate_chat_response_stream("hi", [], ""))
    assert out == ["가나다"]


def test_stream_cancel_stops_early(monkeypatch):
    cancel = threading.Event()
    chunks = [_sse("첫"), _sse("둘"), _sse("셋"), _DONE]
    _patch_stream(monkeypatch, chunks)
    out = []
    for piece in llm_handler.generate_chat_response_stream("hi", [], "", cancel=cancel):
        out.append(piece)
        cancel.set()
    assert out == ["첫"]


def test_stream_think_held_until_close(monkeypatch):
    """use_think=True면 사고 블록(<|channel>thought...<channel|>)이 닫힐 때까지 방출 보류."""
    _patch_stream(monkeypatch, [_sse("<|channel>thought 궁리중"),
                                _sse(" 계속<channel|>진짜 "), _sse("답변."), _DONE])
    out = list(llm_handler.generate_chat_response_stream("hi", [], "", use_think=True))
    assert "".join(out) == "진짜 답변."
    assert all("thought" not in p for p in out)


def test_stream_think_flush_when_no_close(monkeypatch):
    """닫힘 마커가 끝내 안 오면 스트림 종료 시 태그를 벗겨 잔여를 방출한다."""
    _patch_stream(monkeypatch, [_sse("그냥 답변만 왔다."), _DONE])
    out = list(llm_handler.generate_chat_response_stream("hi", [], "", use_think=True))
    assert out == ["그냥 답변만 왔다."]


def test_stream_ends_without_done_raises(monkeypatch):
    """[DONE] 없이 스트림이 끝나면 무음 절단 대신 예외 — 소비자가 chat_end.error로 구분한다."""
    _patch_stream(monkeypatch, [_sse("잘린 응답")])
    gen = llm_handler.generate_chat_response_stream("hi", [], "")
    with pytest.raises(RuntimeError):
        list(gen)
    assert not llm_handler.model_lock.locked()


def test_gen_close_releases_model_lock(monkeypatch):
    """중도 gen.close()가 model_lock을 해제한다 — 전역 락이라 회귀 시 서버 전체 데드락."""
    _patch_stream(monkeypatch, [_sse("첫"), _sse("둘"), _DONE])
    gen = llm_handler.generate_chat_response_stream("hi", [], "")
    assert next(gen) == "첫"
    assert llm_handler.model_lock.locked()
    gen.close()
    assert not llm_handler.model_lock.locked()


def test_stream_error_releases_model_lock(monkeypatch):
    """스트림 도중 예외에도 model_lock이 해제된다."""

    class BoomResp(FakeResp):
        def iter_content(self, chunk_size=None):
            yield _sse("첫")
            raise ConnectionError("boom")

    def fake_post(url, json=None, headers=None, timeout=None, stream=False):
        return BoomResp([])

    monkeypatch.setattr(llm_handler.requests, "post", fake_post)
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "hi"}])
    gen = llm_handler.generate_chat_response_stream("hi", [], "")
    with pytest.raises(ConnectionError):
        list(gen)
    assert not llm_handler.model_lock.locked()
