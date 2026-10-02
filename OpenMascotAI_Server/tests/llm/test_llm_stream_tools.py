# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_stream_tools.py
# 자비스 스트리밍 턴 — tool_calls 델타 조립·content 이벤트·<tool_call 폴백 방어·취소.
# ──────────────────────────────────────────────────────────────────────────────
import json
import threading

import pytest

import Core.llm.handler as llm_handler


def _sse_delta(delta: dict) -> bytes:
    body = json.dumps({"choices": [{"delta": delta}]}, ensure_ascii=False)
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


def _patch(monkeypatch, chunks):
    monkeypatch.setattr(llm_handler.requests, "post",
                        lambda url, json=None, headers=None, timeout=None, stream=False: FakeResp(chunks))


def _events(monkeypatch, chunks, **kw):
    _patch(monkeypatch, chunks)
    return list(llm_handler.stream_jarvis_turn(
        [{"role": "user", "content": "hi"}], [{"type": "function"}], **kw))


# ── 조립기 단위 ───────────────────────────────────────────────────────────────

def test_assembler_joins_split_arguments():
    a = llm_handler._ToolCallAssembler()
    a.feed([{"index": 0, "id": "abc", "type": "function",
             "function": {"name": "open_app", "arguments": "{"}}])
    a.feed([{"index": 0, "function": {"arguments": "\"name\":\"메"}}])
    a.feed([{"index": 0, "function": {"arguments": "모장\"}"}}])
    out = a.result()
    assert out == [{"id": "abc", "type": "function",
                    "function": {"name": "open_app", "arguments": "{\"name\":\"메모장\"}"}}]


def test_assembler_multiple_indices_sorted():
    a = llm_handler._ToolCallAssembler()
    a.feed([{"index": 1, "id": "b", "function": {"name": "t2", "arguments": "{}"}}])
    a.feed([{"index": 0, "id": "a", "function": {"name": "t1", "arguments": "{}"}}])
    names = [c["function"]["name"] for c in a.result()]
    assert names == ["t1", "t2"]


# ── stream_jarvis_turn 이벤트 ────────────────────────────────────────────────

def test_content_then_toolcalls_message(monkeypatch):
    """프로브 실측 순서: content(한마디) 먼저 → tool_calls 델타 → message에 둘 다."""
    chunks = [_sse_delta({"content": "메모장을 열게요. 잠시만요."}),
              _sse_delta({"tool_calls": [{"index": 0, "id": "x", "type": "function",
                                          "function": {"name": "open_app", "arguments": "{\"name\":\"메모장\"}"}}]}),
              _DONE]
    ev = _events(monkeypatch, chunks)
    kinds = [k for k, _ in ev]
    assert kinds[-1] == "message"
    content_joined = "".join(v for k, v in ev if k == "content")
    assert "메모장을 열게요." in content_joined
    msg = ev[-1][1]
    assert msg["tool_calls"][0]["function"]["name"] == "open_app"
    assert "메모장을 열게요." in msg["content"]


def test_plain_answer_has_no_toolcalls(monkeypatch):
    ev = _events(monkeypatch, [_sse_delta({"content": "안녕하세요!"}), _DONE])
    msg = ev[-1][1]
    assert "tool_calls" not in msg
    assert "".join(v for k, v in ev if k == "content") == "안녕하세요!"


def test_toolcall_text_fallback_suppressed(monkeypatch):
    """서버 파싱 실패로 content에 <tool_call> 텍스트가 새는 경우 —
    그 지점부터 content 이벤트로 방출되지 않고 message.content에는 남는다(폴백 파서용)."""
    chunks = [_sse_delta({"content": "알겠어요. "}),
              _sse_delta({"content": "<tool_call>{\"name\":\"open_app\",\"arguments\":{\"name\":\"메모장\"}}</tool_call>"}),
              _DONE]
    ev = _events(monkeypatch, chunks)
    emitted = "".join(v for k, v in ev if k == "content")
    assert "<tool_call" not in emitted
    assert "알겠어요." in emitted
    msg = ev[-1][1]
    assert "<tool_call>" in msg["content"]       # 폴백 파서(parse_tool_calls)가 읽는다


def test_partial_sentinel_across_pieces_suppressed(monkeypatch):
    """"<tool_call"이 두 조각에 걸쳐 잘려 와도 홀드백으로 새지 않는다."""
    chunks = [_sse_delta({"content": "네! <tool"}),
              _sse_delta({"content": "_call>{\"name\":\"open_app\",\"arguments\":{}}</tool_call>"}),
              _DONE]
    ev = _events(monkeypatch, chunks)
    emitted = "".join(v for k, v in ev if k == "content")
    assert "<tool" not in emitted
    assert emitted.startswith("네!")


def test_xml_function_text_is_suppressed_too(monkeypatch):
    """Qwen XML 꼴 툴콜(<function=…>)이 <tool_call 없이 본문에 글자로 새도 그 지점부터 말로 나가지 않는다 — 걸쳐 잘려 와도
    (묶음 S12: 학습 데이터 67행이 이 꼴을 글자로 가르쳤다는 관찰). message.content에는 남아 가드가 재시도 대상으로 본다."""
    chunks = [_sse_delta({"content": "네! 맞출게요 <func"}),
              _sse_delta({"content": "tion=set_timer>\n<parameter=seconds>\n60\n</parameter>\n</function>"}),
              _DONE]
    ev = _events(monkeypatch, chunks)
    emitted = "".join(v for k, v in ev if k == "content")
    assert "<func" not in emitted and emitted.startswith("네! 맞출게요")
    assert "<function=set_timer>" in ev[-1][1]["content"]


def test_cancel_stops_without_message(monkeypatch):
    cancel = threading.Event()
    chunks = [_sse_delta({"content": "첫 번째 조각이고요. "}),
              _sse_delta({"content": "둘째."}), _DONE]
    _patch(monkeypatch, chunks)
    gen = llm_handler.stream_jarvis_turn([{"role": "user", "content": "hi"}], [],
                                         cancel=cancel)
    ev = []
    for item in gen:
        ev.append(item)
        cancel.set()
    assert all(k != "message" for k, _ in ev)
    assert not llm_handler.model_lock.locked()


def test_unclosed_think_tail_with_toolcall_text_suppressed(monkeypatch):
    """미종결 사고 블록의 flush tail에 실린 <tool_call> 텍스트도 방출되지 않는다
    (flush 경로 센티널 방어 — 품질 리뷰 재현 케이스)."""
    chunks = [_sse_delta({"content": "생각중... <tool_call>{\"name\":\"open_app\",\"arguments\":{}}</tool_call>"}),
              _DONE]
    _patch(monkeypatch, chunks)
    ev = list(llm_handler.stream_jarvis_turn(
        [{"role": "user", "content": "hi"}], [{"type": "function"}], use_think=True))
    emitted = "".join(v for k, v in ev if k == "content")
    assert "<tool_call" not in emitted
    msg = ev[-1][1]
    assert "<tool_call>" in msg["content"]     # 폴백 파서용 원문은 유지


def test_think_filter_reused_by_chat_stream(monkeypatch):
    """_ThinkFilter 추출 후에도 기존 채팅 스트리밍의 think 동작이 유지된다(회귀 앵커)."""
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "hi"}])
    _patch(monkeypatch, [_sse_delta({"content": "<|channel>thought 궁리"}),
                         _sse_delta({"content": "<channel|>진짜 "}),
                         _sse_delta({"content": "답변."}), _DONE])
    out = list(llm_handler.generate_chat_response_stream("hi", [], "", use_think=True))
    assert "".join(out) == "진짜 답변."


def test_assembler_keeps_extra_content_thought_signature():
    """Gemini 3(OpenAI 호환)는 도구 호출 델타에 extra_content.google.thought_signature를 싣고, 되먹일 때 이게
    없으면 400(2026-09-11 실측). 최초 델타의 extra_content를 보존한다."""
    a = llm_handler._ToolCallAssembler()
    a.feed([{"index": 0, "id": "x", "type": "function", "function": {"name": "open_site", "arguments": ""},
             "extra_content": {"google": {"thought_signature": "SIG"}}}])
    a.feed([{"index": 0, "function": {"arguments": "{\"alias\":\"youtube\"}"}}])
    out = a.result()
    assert out[0]["extra_content"] == {"google": {"thought_signature": "SIG"}}
    assert "extra_content" not in llm_handler._ToolCallAssembler().result() if False else True
    b = llm_handler._ToolCallAssembler(); b.feed([{"index": 0, "id": "y", "function": {"name": "t", "arguments": "{}"}}])
    assert "extra_content" not in b.result()[0]
