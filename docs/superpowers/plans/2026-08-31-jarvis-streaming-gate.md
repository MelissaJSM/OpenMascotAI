# 자비스 스트리밍 게이트 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 자비스(툴 콜) 턴도 문장 단위로 스트리밍한다 — content는 즉시 방출, `delta.tool_calls`는 수집해 기존 도구 루프 (스펙: `docs/superpowers/specs/2026-08-31-jarvis-streaming-gate-design.md`).

**Architecture:** llm_handler에 stream+tools 이벤트 제너레이터(`stream_jarvis_turn`)와 tool_calls 델타 조립기를 추가하고, chat.py의 문장 방출부를 `_SegmentEmitter`로 추출해 일반 채팅과 자비스 스트리밍 루프(`_run_jarvis_chat_streaming`)가 공유한다. 클라는 도구 실행 중 세그먼트 대기 타이머 리셋 1건.

**Tech Stack:** 기존과 동일 (Python/FastAPI/pytest, Unity 6000.3.5f2). 브랜치 `feature/jarvis-streaming-gate` (베이스 feature/chat-streaming).

**공통 규약:**
- 서버 테스트: `OpenMascotAI_Server/`에서 `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest <경로> -q`
- 현재 전체 기준선: **1289 passed**
- 커밋 메시지 끝에 항상:
  ```
  Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01TEhh4P8pYT7hBNC27pKtbZ
  ```

## 파일 구조 개요

| 파일 | 역할 |
|---|---|
| Modify `Core/ai/llm_handler.py` | `_ToolCallAssembler`·`_ThinkFilter`·`_stream_llm_sse_deltas`(리팩터)·`stream_jarvis_turn` |
| Modify `Core/server/handlers/chat.py` | `_SegmentEmitter` 추출, `_prepare_jarvis_context` 추출, `_run_jarvis_chat_streaming` + `_consume_jarvis_stream` |
| Modify `Core/server/ws_loop.py` | `chat_cancel`이 `tool_waiter.preempt`도 수행 |
| Test: `tests/ai/test_llm_stream_tools.py`, `tests/server/test_ws_chat_jarvis_stream.py`, `tests/server/test_ws_loop_cancel.py`(추가) | |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs` | `_streamWaitEpoch` 타이머 리셋 |
| Modify `.../Server/ServerClient.Jarvis.cs` | `OnToolRunning`/`OnToolRequest`에서 epoch 갱신 |

---

### Task 1: `llm_handler` — 델타 조립기·think 필터 추출·`stream_jarvis_turn`

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_handler.py`
- Test: `OpenMascotAI_Server/tests/ai/test_llm_stream_tools.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/ai/test_llm_stream_tools.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_stream_tools.py
# 자비스 스트리밍 턴 — tool_calls 델타 조립·content 이벤트·<tool_call 폴백 방어·취소.
# ──────────────────────────────────────────────────────────────────────────────
import json
import threading

import pytest

import Core.ai.llm_handler as llm_handler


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


def test_think_filter_reused_by_chat_stream(monkeypatch):
    """_ThinkFilter 추출 후에도 기존 채팅 스트리밍의 think 동작이 유지된다(회귀 앵커)."""
    monkeypatch.setattr(llm_handler, "_build_chat_messages",
                        lambda *a, **k: [{"role": "user", "content": "hi"}])
    _patch(monkeypatch, [_sse_delta({"content": "<|channel>thought 궁리"}),
                         _sse_delta({"content": "<channel|>진짜 "}),
                         _sse_delta({"content": "답변."}), _DONE])
    out = list(llm_handler.generate_chat_response_stream("hi", [], "", use_think=True))
    assert "".join(out) == "진짜 답변."
```

- [ ] **Step 2: 실패 확인**

Run: `pytest tests/ai/test_llm_stream_tools.py -q` → FAIL (`_ToolCallAssembler`/`stream_jarvis_turn` 없음)

- [ ] **Step 3: 구현** — `llm_handler.py`:

(a) `_stream_llm_sse`를 델타 제너레이터 + 얇은 래퍼로 리팩터 (동작 불변 — 기존 파싱 본문을 `_stream_llm_sse_deltas`로 옮기고 content 필터만 래퍼에 남긴다):

```python
def _stream_llm_sse_deltas(payload):
    """llama-server SSE에서 delta dict를 순서대로 yield한다(내용 무필터).
    [DONE] 규율·바이트 버퍼링·RuntimeError는 기존 _stream_llm_sse와 동일."""
    url = LLAMA_SERVER_URL.rstrip("/") + "/v1/chat/completions"
    timeout = getattr(server_config.LLM, "TIMEOUT", 120)
    with requests.post(url, json=payload, headers=_llm_auth_headers(),
                       timeout=timeout, stream=True) as resp:
        resp.raise_for_status()
        buf = b""
        for chunk in resp.iter_content(chunk_size=None):
            buf += chunk
            while b"\n" in buf:
                raw, buf = buf.split(b"\n", 1)
                line = raw.decode("utf-8", errors="replace").strip()
                if not line.startswith("data: "):
                    continue
                body = line[6:].strip()
                if body == "[DONE]":
                    return
                try:
                    delta = ((json.loads(body).get("choices") or [{}])[0].get("delta") or {})
                except json.JSONDecodeError:
                    continue
                if delta:
                    yield delta
    raise RuntimeError("LLM SSE 스트림이 [DONE] 없이 끊겼습니다 — 응답이 잘렸을 수 있습니다.")


def _stream_llm_sse(payload):
    """content 델타만 골라 yield하는 얇은 래퍼 — 기존 호출자(채팅 스트리밍) 계약 유지."""
    for delta in _stream_llm_sse_deltas(payload):
        piece = delta.get("content") or ""
        if piece:
            yield piece
```

(`_stream_llm_sse`의 기존 독스트링 취지는 `_stream_llm_sse_deltas`로 옮긴다.)

(b) think 보류 로직을 `_ThinkFilter`로 추출하고 `generate_chat_response_stream`이 사용하도록 교체 (동작 불변 — 기존 tests/ai/test_llm_stream.py 8건이 회귀 앵커):

```python
class _ThinkFilter:
    """think 모드 사고 블록 보류 필터 — 닫힘 마커(<channel|>)까지 조각을 붙잡고,
    닫히면 블록만 제거한 잔여를 돌려준다(바깥 공백 보존 — 조각 이어붙기 안전).
    feed()는 방출 가능 문자열 또는 None, flush()는 스트림 종료 시 잔여(또는 None)."""

    def __init__(self, enabled: bool):
        self._thinking = bool(enabled)
        self._held = ""

    def feed(self, piece: str):
        if not self._thinking:
            return piece
        self._held += piece
        if "<channel|>" in self._held:
            remainder = _REASONING_BLOCK_PATTERN.sub("", self._held)
            for tag in _STANDALONE_TAGS:
                remainder = remainder.replace(tag, "")
            self._thinking = False
            self._held = ""
            return remainder or None
        return None

    def flush(self):
        if self._thinking and self._held:
            return _strip_reasoning_tags(self._held) or None
        return None
```

`generate_chat_response_stream`의 본문 루프를 다음으로 교체 (독스트링·payload 조립·print는 유지):

```python
    think = _ThinkFilter(use_think)
    with model_lock:
        for piece in _stream_llm_sse(payload):
            if cancel is not None and cancel.is_set():
                return
            out = think.feed(piece)
            if out:
                yield out
    tail = think.flush()
    if tail:
        yield tail
```

(c) 조립기 + 자비스 스트리밍 턴 (배치: `run_jarvis_turn` 아래):

```python
class _ToolCallAssembler:
    """delta.tool_calls 조각(index 기반)을 OpenAI message.tool_calls 형식으로 조립한다.
    id/type/name은 최초 델타에서 오고(name은 분할 대비 이어붙임), arguments는 문자열 누적."""

    def __init__(self):
        self._by_index = {}

    def feed(self, deltas: list) -> None:
        for d in deltas or []:
            if not isinstance(d, dict):
                continue
            idx = d.get("index", 0)
            slot = self._by_index.setdefault(
                idx, {"id": "", "type": "function",
                      "function": {"name": "", "arguments": ""}})
            if d.get("id"):
                slot["id"] = str(d["id"])
            if d.get("type"):
                slot["type"] = str(d["type"])
            fn = d.get("function")
            if isinstance(fn, dict):
                if fn.get("name"):
                    slot["function"]["name"] += str(fn["name"])
                if fn.get("arguments"):
                    slot["function"]["arguments"] += str(fn["arguments"])

    def result(self) -> list:
        return [self._by_index[i] for i in sorted(self._by_index)]


# content 폴백 방어용 감지 문자열 — 서버 파싱 실패 시 content로 새는 <tool_call> 텍스트
_TOOL_CALL_SENTINEL = "<tool_call"


def stream_jarvis_turn(messages: list, tools: list, use_think: bool = False,
                       image_paths: Optional[List[str]] = None, extra_prompt_tokens: int = 0,
                       use_lora: bool = False, cancel=None):
    """자비스 턴 1스텝의 스트리밍판 — 이벤트 튜플을 순서대로 yield한다 (스펙 §3-1).

    ("content", piece): 즉시 방출 가능한 content 조각 (think 필터·<tool_call 방어 통과분)
    ("message", msg):   스트림 종료 — run_jarvis_turn과 동등한 message dict
                        (content=전체 누적 정리본 — 폴백 <tool_call> 포함, tool_calls=조립본[있으면])
    취소(cancel) 시 message 없이 조기 종료한다 — 호출자는 cancel 상태를 확인해야 한다.
    model_lock은 소진/close까지 보유(generate_chat_response_stream과 동일 계약).
    """
    payload = _prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   id_slot=SLOT_CHAT, tools=tools or None,
                                   extra_prompt_tokens=extra_prompt_tokens,
                                   jarvis_turn=True, use_lora=use_lora)
    payload["stream"] = True
    print(f"🚀 자비스 스트리밍 턴 시작 (tools={len(tools or [])})")

    think = _ThinkFilter(use_think)
    assembler = _ToolCallAssembler()
    content_parts = []      # 방어 이전의 전체 content — message.content 재료(폴백 파서용)
    hold = ""               # <tool_call 부분 걸침 방지 홀드백
    suppress = False        # content에 <tool_call 등장 — 이후 content 이벤트 금지

    with model_lock:
        for delta in _stream_llm_sse_deltas(payload):
            if cancel is not None and cancel.is_set():
                return
            if delta.get("tool_calls"):
                assembler.feed(delta["tool_calls"])
            piece = delta.get("content") or ""
            if not piece:
                continue
            piece = think.feed(piece)
            if not piece:
                continue
            content_parts.append(piece)
            if suppress:
                continue
            hold += piece
            cut = hold.find(_TOOL_CALL_SENTINEL)
            if cut != -1:
                suppress = True
                out, hold = hold[:cut], ""
            elif len(hold) > len(_TOOL_CALL_SENTINEL):
                keep = len(_TOOL_CALL_SENTINEL) - 1
                out, hold = hold[:-keep], hold[-keep:]
            else:
                continue
            if out:
                yield ("content", out)

    tail = think.flush()
    if tail:
        content_parts.append(tail)
        if not suppress:
            hold += tail
    if not suppress and hold:
        yield ("content", hold)

    msg = {"role": "assistant",
           "content": _strip_reasoning_tags("".join(content_parts))}
    tool_calls = assembler.result()
    if tool_calls:
        msg["tool_calls"] = tool_calls
    yield ("message", msg)
```

- [ ] **Step 4: 통과 + 회귀 확인**

Run: `pytest tests/ai/test_llm_stream_tools.py tests/ai/test_llm_stream.py -q` → 신규 8 + 기존 8 전부 통과
Run: `pytest tests/ai -q` → 전부 통과

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/llm_handler.py OpenMascotAI_Server/tests/ai/test_llm_stream_tools.py
git commit -m "feat(server): 자비스 스트리밍 턴 — tool_calls 델타 조립·content 이벤트·폴백 방어"
```

---

### Task 2: `_SegmentEmitter` 추출 (동작 불변 리팩터)

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat.py:180-305` (`_handle_chat_streaming`)

- [ ] **Step 1: 추출 구현**

`_handle_chat_streaming` 위에 클래스 신설 — 소비 루프의 "문장 처리" 본문(현재 237~264행: `_strip_reasoning_tags` → 첫 문장 감정 → BMP 정규식 → TTS → store_wav → chat_segment 전송 → emitted/seq)을 그대로 옮긴다:

```python
class _SegmentEmitter:
    """한 턴(turn_id)의 문장 방출기 — 일반 채팅과 자비스 스트리밍이 공유한다 (게이트 스펙 §3-2).

    감정 정책(§5): 첫 방출 문장에서 analyze_emotion 1회 → 턴 전체의 TTS 참조·세그먼트 표기 고정.
    취소·전송 실패 시 False를 돌려주고(전송 실패는 cancel_ev도 세운다) 이후 emit은 no-op이 된다.
    """

    def __init__(self, websocket: WebSocket, turn_id: str, cancel_ev):
        self._websocket = websocket
        self.turn_id = turn_id
        self._cancel_ev = cancel_ev
        self.emo = None          # 첫 방출 문장 감정 (None = 아직 없음)
        self.seq = 0
        self.emitted = []        # 실제로 나간 문장들 (로그·취소 범위)

    async def emit(self, sentence: str) -> bool:
        if self._cancel_ev.is_set():
            return False
        # 비-think 모드 잔여 태그 방어. 한계: 사고 블록이 문장 경계에 걸쳐 갈라지면
        # 양쪽 다 패턴 불일치로 새어나갈 수 있다(enable_thinking=False 기본에선 발생 희박).
        sent_text = llm_handler._strip_reasoning_tags(sentence)
        if not sent_text:
            return False
        if self.emo is None:
            self.emo = await asyncio.to_thread(analyze_emotion, sent_text)
        wav_bytes = None
        if server_config.TTS.TTS_MODE != 0:
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', sent_text)
            wav_bytes = await asyncio.to_thread(text_to_speech, tts_text, self.emo)
        if self._cancel_ev.is_set():
            return False
        audio_filename, audio_url = "", ""
        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, self._websocket.url.hostname)
        try:
            await self._websocket.send_json({
                "op": "chat_segment", "turn_id": self.turn_id, "seq": self.seq,
                "text": sent_text, "emotion": self.emo,
                "audio_filename": audio_filename, "audio_url": audio_url,
                "tts_enabled": server_config.TTS.TTS_MODE != 0,
            })
        except Exception:
            self._cancel_ev.set()     # 소켓이 죽었다 — 남은 파이프라인 중단
            return False
        self.emitted.append(sent_text)
        self.seq += 1
        return True
```

`_handle_chat_streaming`은 `emitter = _SegmentEmitter(websocket, turn_id, cancel_ev)`를 만들고, 소비 루프의 문장 처리부를 `await emitter.emit(val)`로 교체한다. 이후 마무리 블록의 `emo`/`seq`/`emitted` 참조는 `emitter.emo`/`emitter.seq`/`emitter.emitted`로 바꾼다. **로직 변경 금지 — 순수 이동.**

- [ ] **Step 2: 회귀 확인**

Run: `pytest tests/server/test_ws_chat_stream.py -q` → **10 passed (기존 그대로, 테스트 수정 없음)**
Run: `pytest tests/server -q` → 전부 통과

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/chat.py
git commit -m "refactor(server): 문장 방출부를 _SegmentEmitter로 추출 — 자비스 스트리밍과 공유 준비"
```

---

### Task 3: `_prepare_jarvis_context` 추출 + `_run_jarvis_chat_streaming`

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat.py`
- Test: `OpenMascotAI_Server/tests/server/test_ws_chat_jarvis_stream.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/server/test_ws_chat_jarvis_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_jarvis_stream.py
# 자비스 스트리밍 게이트 — 한마디 방출→도구 왕복→후속 문장(같은 turn_id), say 비움,
# 도구 없는 대화, 취소(부분 로그), 선점 superseded, 폴백 <tool_call 차단.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
from Core.server.stream_session import stream_sessions
from Core.server.tool_waiter import tool_waiter


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.tool_request_sent = asyncio.Event()
        self._read = 0

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "tool_request":
            self.tool_request_sent.set()

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]

    async def next_request(self, timeout=5.0):
        while self._read >= len(self.frames("tool_request")):
            self.tool_request_sent.clear()
            await asyncio.wait_for(self.tool_request_sent.wait(), timeout)
        req = self.frames("tool_request")[self._read]
        self._read += 1
        return req


def _msg(content="", tool_calls=None):
    m = {"role": "assistant", "content": content}
    if tool_calls:
        m["tool_calls"] = [{"id": f"tc{i}", "type": "function",
                            "function": {"name": n, "arguments": json.dumps(a, ensure_ascii=False)}}
                           for i, (n, a) in enumerate(tool_calls)]
    return m


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)     # 오디오 없이 문장 프레임만 검증
    monkeypatch.setattr(chat, "analyze_emotion", lambda text: "neutral")
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx: ([], ""))
    monkeypatch.setattr(chat.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"},
                                         {"role": "user", "content": a[0]}])
    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat, "record_log", fake_record_log)

    # 각 LLM 호출을 (이벤트 목록) 스크립트로 흉내낸다 — pop(0)씩 소비.
    # 이벤트: ("content", str) / ("message", dict) / ("gate", threading.Event) — gate는 대기 후 통과
    turns = []

    def fake_stream_jarvis_turn(messages, tools, use_think=False, image_paths=None,
                                extra_prompt_tokens=0, use_lora=False, cancel=None):
        script = turns.pop(0)
        for item in script:
            if cancel is not None and cancel.is_set():
                return
            if item[0] == "gate":
                item[1].wait(5)
                continue
            yield item

    monkeypatch.setattr(chat.llm_handler, "stream_jarvis_turn", fake_stream_jarvis_turn)
    return SimpleNamespace(turns=turns, logged=logged)


def _run(ws, data, conn_key="c1", during=None):
    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, data, conn_key=conn_key))
        if during:
            try:
                await during()
            except BaseException:
                task.cancel()
                raise
        await task
    asyncio.run(go())


def _jarvis(**over):
    d = {"enabled": True, "max_calls": 4, "tool_timeout": 1, "confirm_wait": 1}
    d.update(over)
    return d


def test_say_then_tool_then_final_same_turn(env):
    """한마디 방출 → 도구 왕복 → 후속 문장 — 같은 turn_id, say는 비워진다."""
    env.turns.append([("content", "메모장을 열게요. "),
                      ("message", _msg("메모장을 열게요. ", [("open_app", {"name": "메모장"})]))])
    env.turns.append([("content", "메모장을 열었어요! "),
                      ("message", _msg("메모장을 열었어요! "))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req.get("say") in (None, "")            # 한마디가 이미 방출됨 — say 비움
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)

    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["메모장을 열게요.", "메모장을 열었어요!"]
    assert len({s["turn_id"] for s in segs}) == 1      # 도구 전후가 한 턴
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 2 and end["error"] == ""
    assert "open_app" in env.logged[0][1]              # 도구 요약 줄이 로그에 붙는다


def test_no_content_tool_keeps_default_say(env):
    """한마디 없이 즉시 도구 — say는 기존 규칙(default_say)대로 채워진다."""
    env.turns.append([("message", _msg("", [("open_app", {"name": "메모장"})]))])
    env.turns.append([("message", _msg("완료했어요!"))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        assert req.get("say")                          # default_say가 붙는다
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=resolve_tool)
    assert [s["text"] for s in ws.frames("chat_segment")] == ["완료했어요!"]


def test_plain_jarvis_chat_streams(env):
    """도구 없는 자비스 대화 — 일반 채팅처럼 문장 스트리밍."""
    env.turns.append([("content", "안녕하세요! 반가워요. "),
                      ("message", _msg("안녕하세요! 반가워요. "))])
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    assert [s["text"] for s in ws.frames("chat_segment")] == ["안녕하세요!", "반가워요."]
    assert ws.frames("chat_end")[0]["error"] == ""


def test_cancel_mid_stream_logs_partial(env):
    gate = threading.Event()
    env.turns.append([("content", "첫 문장은 나갑니다. "), ("gate", gate),
                      ("message", _msg("첫 문장은 나갑니다."))])
    ws = FakeWebSocket()

    async def cancel_after_first():
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        stream_sessions.cancel("c1")
        gate.set()

    _run(ws, {"text": "hi", "jarvis": _jarvis()}, during=cancel_after_first)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled"
    assert env.logged and env.logged[0][1].startswith("첫 문장은 나갑니다.")


def test_preempt_during_tool_wait_without_emit_sends_superseded(env):
    """방출 0 상태에서 도구 대기 중 선점 — superseded 종결 프레임(기존 계약)."""
    env.turns.append([("message", _msg("", [("open_app", {"name": "메모장"})]))])
    ws = FakeWebSocket()

    async def preempt():
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis()}, during=preempt)
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 0 and end["error"] == "superseded"
    assert not env.logged


def test_budget_exhausted_final_turn_streams(env):
    """실행 예산 소진 후 마무리 턴(tools 없음)도 스트리밍된다 (게이트 스펙 §5)."""
    env.turns.append([("message", _msg("", [("open_app", {"name": "메모장"})]))])
    env.turns.append([("content", "예산을 다 썼지만 마무리는 말로 해요. "),
                      ("message", _msg("예산을 다 썼지만 마무리는 말로 해요."))])
    ws = FakeWebSocket()

    async def resolve_tool():
        req = await ws.next_request()
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "ok"})

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis(max_calls=1)}, during=resolve_tool)
    assert [s["text"] for s in ws.frames("chat_segment")] == ["예산을 다 썼지만 마무리는 말로 해요."]
    assert ws.frames("chat_end")[0]["error"] == ""


def test_legacy_jarvis_when_flag_off(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    legacy = []
    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn",
                        lambda *a, **k: legacy.append(1) or _msg("레거시 응답입니다."))
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕", "jarvis": _jarvis()})
    assert legacy and ws.frames("chat_result")
    assert not ws.frames("chat_segment")
```

- [ ] **Step 2: 실패 확인** — `pytest tests/server/test_ws_chat_jarvis_stream.py -q` → FAIL

- [ ] **Step 3: 구현** — `chat.py`:

(a) `handle_chat`의 자비스 분기(44~49행)를 교체:

```python
    jarvis = data.get("jarvis")
    if isinstance(jarvis, dict) and jarvis.get("enabled"):
        if getattr(server_config.LLM, "STREAM_CHAT", False):
            await _run_jarvis_chat_streaming(websocket, data, conn_key or "", text,
                                             is_emotion, img_ids, use_think, jarvis)
        else:
            await _run_jarvis_chat(websocket, data, conn_key or "", text, is_emotion,
                                   img_ids, use_think, jarvis)
        return
```

(b) `_run_jarvis_chat`의 준비부(설정 클램프 → tools → 컨텍스트 조회 → valid_paths →
status processing → build_jarvis_chat_messages, 현재 564~609행)를 **그대로**
`_prepare_jarvis_context`로 추출한다 (동작 불변 — 기존 자비스 테스트가 앵커):

```python
async def _prepare_jarvis_context(websocket: WebSocket, conn_key: str, text: str,
                                  is_emotion: bool, img_ids: list, jarvis: dict):
    """자비스 턴 공통 준비 — 레거시 루프와 스트리밍 루프가 공유한다 (동작 불변 추출)."""
    # === 기존 _run_jarvis_chat 564~609행 본문 그대로 이동 ===
    ...
    return SimpleNamespace(max_calls=max_calls, tool_timeout=tool_timeout,
                           confirm_wait=confirm_wait, use_lora=use_lora,
                           tools=tools, tools_tokens=tools_tokens,
                           valid_paths=valid_paths, messages=messages,
                           turn_cache=turn_cache)
```

(`from types import SimpleNamespace` import 추가. `_run_jarvis_chat`은 이 헬퍼를 호출하도록 줄인다 — 루프·예외 처리는 기존 그대로.)

(c) 스트리밍 소비 헬퍼 + 스트리밍 루프 신설 (`_run_jarvis_chat` 아래):

```python
async def _consume_jarvis_stream(messages, tools, use_think, image_paths, tools_tokens,
                                 use_lora, cancel_ev, emitter):
    """자비스 LLM 1호출을 스트리밍 소비 — 문장은 emitter로 방출, (message, error)를 돌려준다.
    producer/센티널/락 해제 규율은 _handle_chat_streaming과 동일 패턴."""
    q: queue.Queue = queue.Queue()

    def producer():
        splitter = SentenceSplitter()
        holder = {"msg": None}
        err = None
        gen = llm_handler.stream_jarvis_turn(messages, tools, use_think, image_paths,
                                             tools_tokens, use_lora, cancel=cancel_ev)
        try:
            for kind, val in gen:
                if kind == "content":
                    for s in splitter.feed(val):
                        q.put(("sent", s))
                elif kind == "message":
                    tail = splitter.flush()
                    if tail:
                        q.put(("sent", tail))
                    holder["msg"] = val
                if cancel_ev.is_set():
                    break
        except Exception as e:
            err = e
        finally:
            try:
                gen.close()
            except Exception as close_err:
                logger.warning(f"⚠️ [JARVIS-STREAM] 제너레이터 close 실패: {close_err}")
            q.put(("done", (err, holder["msg"])))

    threading.Thread(target=producer, daemon=True).start()
    while True:
        kind, val = await asyncio.to_thread(q.get)
        if kind == "done":
            err, msg = val
            return msg, err
        if cancel_ev.is_set():
            continue
        await emitter.emit(val)


async def _run_jarvis_chat_streaming(websocket: WebSocket, data: dict, conn_key: str,
                                     text: str, is_emotion: bool, img_ids: list,
                                     use_think: bool, jarvis: dict):
    """자비스 스트리밍 루프 (게이트 스펙 §3-3) — content는 즉시 문장 방출, 도구 호출은
    수집해 기존 왕복 로직 재사용. 도구 전후 문장이 하나의 turn_id에 이어 붙는다."""
    if not conn_key:
        logger.warning("⚠️ [JARVIS] 연결 키가 비어 있습니다 — tool_result를 받을 수 없어 "
                       "모든 도구 호출이 타임아웃으로 끝납니다.")

    ctx = await _prepare_jarvis_context(websocket, conn_key, text, is_emotion, img_ids, jarvis)
    turn_id, cancel_ev = stream_sessions.begin(conn_key)
    emitter = _SegmentEmitter(websocket, turn_id, cancel_ev)
    extra_image_paths = []
    executed = []
    stream_err = None
    preempted = False

    try:
        try:
            calls_used = 0
            while True:
                use_tools = ctx.tools if calls_used < ctx.max_calls else []
                image_paths = (ctx.valid_paths if calls_used == 0 else []) + extra_image_paths
                seq_before = emitter.seq
                msg, turn_err = await _consume_jarvis_stream(
                    ctx.messages, use_tools, use_think, image_paths or None,
                    ctx.tools_tokens if use_tools else 0, ctx.use_lora, cancel_ev, emitter)
                cleanup_temp_images(extra_image_paths)
                extra_image_paths = []
                if cancel_ev.is_set():
                    break
                if turn_err is not None:
                    stream_err = turn_err
                    break
                calls = jarvis_tools.parse_tool_calls(msg) if use_tools else []
                if not calls:
                    break
                # 한마디가 이미 음성으로 나간 배치는 say를 비운다 (게이트 스펙 §2 — 중복 방지)
                say = None if emitter.seq > seq_before else ((msg.get("content") or "").strip()[:60] or None)
                ctx.messages.append(_assistant_tool_calls_message(msg, calls))
                ctx.messages.extend(await _dispatch_tool_batch(
                    websocket, conn_key, calls, jarvis, say,
                    ctx.tool_timeout, ctx.confirm_wait, ctx.max_calls - calls_used,
                    executed, extra_image_paths, ctx.turn_cache))
                calls_used += len(calls)
        except ToolTurnPreempted:
            logger.info(f"[JARVIS] 진행 중이던 자비스 스트리밍 턴이 새 chat으로 선점됨 (conn={conn_key})")
            preempted = True
            cancel_ev.set()
        except BaseException:
            cancel_ev.set()     # 오류·태스크 취소 — 프로듀서와 LLM 스트림도 같이 세운다
            raise
    finally:
        stream_sessions.end(conn_key, turn_id)
        cleanup_temp_images(ctx.valid_paths)
        cleanup_temp_images(extra_image_paths)

    was_cancelled = cancel_ev.is_set()

    if not was_cancelled and stream_err is None and not emitter.emitted and executed:
        # 도구는 돌았는데 마무리 문장이 비었다 — 침묵 대신 최소한의 보고 (기존 폴백)
        await emitter.emit(_EMPTY_FINAL_FALLBACK)

    if not emitter.emitted:
        if stream_err is not None:
            raise stream_err                 # 무방출 오류 — 기존 경로처럼 ws_error (호출자 except)
        # 무방출 종결(선점 포함) — 기존 superseded 계약 (클라 대기 회계 1건)
        try:
            await websocket.send_json({
                "op": "chat_end", "turn_id": "", "llm_response": "",
                "emotion": "", "segments": 0,
                "error": "superseded" if (preempted or was_cancelled) else "",
            })
        except Exception:
            pass
        return

    full_text = " ".join(emitter.emitted)
    final_emo = emitter.emo or "neutral"
    try:
        final_emo = await asyncio.to_thread(analyze_emotion, full_text)
    except Exception as e:
        logger.warning(f"⚠️ [JARVIS-STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")

    try:
        await websocket.send_json({
            "op": "chat_end", "turn_id": turn_id, "llm_response": full_text,
            "emotion": final_emo, "segments": emitter.seq,
            "error": "cancelled" if was_cancelled else
                     ("" if stream_err is None else str(stream_err)),
        })
    except Exception:
        pass

    # 선점된 턴은 로그를 남기지 않는다(기존 계약 — 새 chat이 이어서 기록된다).
    if not preempted:
        summary_line = jarvis_tools.summarize_calls(executed)
        logged_text = f"{full_text}\n{summary_line}" if summary_line else full_text
        await record_log(text, logged_text, final_emo, user_time=data.get("user_time"))
        _start_summary_worker()
```

주의사항:
- **`_run_jarvis_chat`(레거시)은 준비부 추출 외 무변경** — STREAM_CHAT=False 폴백이자 회귀 앵커.
- 스트리밍 함수 자체는 예외를 위로 던진다(무방출 오류) — 호출부(handle_chat 자비스 분기)에 기존 레거시와 같은 try/except ws_error가 없으므로, 분기 지점에서 감싼다:

```python
        if getattr(server_config.LLM, "STREAM_CHAT", False):
            try:
                await _run_jarvis_chat_streaming(...)
            except Exception as e:
                logger.warning(f"⚠️ Jarvis Chat(stream) Failed: {e}")
                await ws_error(websocket, str(e))
        else:
            await _run_jarvis_chat(...)
        return
```

- 선점 + 방출 있음 케이스: `was_cancelled` 경로로 `chat_end{error:"cancelled"}` + **로그는 preempted면 생략** — 위 코드가 그렇게 되어 있다.

- [ ] **Step 4: 통과 + 회귀**

Run: `pytest tests/server/test_ws_chat_jarvis_stream.py -q` → 7 passed
Run: `pytest tests/server/test_ws_chat_jarvis.py tests/server/test_ws_chat_stream.py -q` → 전부 통과 (기존 자비스 테스트는 fixture가 STREAM_CHAT=False라 레거시 경로 그대로)
Run: `pytest tests -q` → 전부 통과

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/chat.py OpenMascotAI_Server/tests/server/test_ws_chat_jarvis_stream.py
git commit -m "feat(server): 자비스 스트리밍 루프 — 한마디 즉시 방출·도구 왕복·say 중복 억제·선점 수렴"
```

---

### Task 4: `ws_loop` — `chat_cancel`이 자비스 도구 대기도 선점

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/ws_loop.py` (`chat_cancel` 분기)
- Test: `OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py` (추가)

- [ ] **Step 1: 테스트 추가** — `test_ws_loop_cancel.py`에:

```python
def test_chat_cancel_preempts_jarvis_tool_wait():
    """게이트 스펙 §2: chat_cancel은 스트리밍 취소와 함께 자비스 도구 대기도 선점한다."""
    from Core.server.tool_waiter import tool_waiter
    conn = ws_loop.ConnInfo("cid", "cid:t5")

    async def _run():
        tool_waiter.register(conn.waiter_key, "call-9")
        _, ev = stream_sessions.begin(conn.waiter_key)
        ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "x"}})])
        q = asyncio.Queue()
        await ws_loop._reader(ws, conn, q)
        assert ev.is_set()
        assert tool_waiter.pending_count(conn.waiter_key) == 0    # 도구 대기 선점됨

    try:
        asyncio.run(_run())
    finally:
        from Core.server.tool_waiter import tool_waiter as tw
        tw.cancel_all(conn.waiter_key)
```

기존 `test_chat_cancel_does_not_touch_jarvis_tool_wait`는 **새 계약과 정면 충돌**하므로 삭제하지 말고 다음과 같이 갱신한다 — 단언을 `pending_count == 0`으로 뒤집고, docstring을 "게이트 스펙 §2(2026-08-31)에서 chat_cancel이 도구 대기도 선점하도록 계약이 바뀌었다"로 교체한다. (이 갱신으로 신규 테스트와 중복되면 기존 테스트를 신규 내용으로 대체해도 된다 — 파일 내 총 검증 범위가 줄지만 않으면 됨.)

- [ ] **Step 2: 구현** — `ws_loop.py`의 `chat_cancel` 분기에 추가:

```python
            if op == "chat_cancel":
                # 진행 중 스트리밍 턴 중단(클라 재생 중단 조작) — 즉답 op, 큐에 넣지 않는다.
                # turn_id는 검증하지 않는다: 연결당 활성 턴이 최대 1개(stream_session 불변식)라
                # "현재 턴 취소"로 충분하다 — 값은 디버깅용으로만 로그에 남긴다.
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] chat_cancel — 진행 중 스트리밍 턴 취소 "
                                f"(conn={conn.waiter_key}, client_turn_id={data.get('turn_id', '')})")
                # 자비스 도구 대기도 함께 선점한다 (게이트 스펙 §2 — 사용자 중단 = 도구 왕복도 중단.
                # 이미 실행 중인 클라 도구는 완료되지만 결과는 무시된다).
                n = tool_waiter.preempt(conn.waiter_key)
                if n:
                    logger.info(f"[JARVIS] chat_cancel — 대기 중 도구 호출 {n}건 선점 (conn={conn.waiter_key})")
                continue
```

- [ ] **Step 3: 통과 + 회귀**

Run: `pytest tests/server/test_ws_loop_cancel.py tests/server/test_ws_loop.py -q` → 전부 통과
Run: `pytest tests -q` → 전부 통과

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/ws_loop.py OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py
git commit -m "feat(server): chat_cancel이 자비스 도구 대기도 선점 — 게이트 스펙 §2"
```

---

### Task 5: 클라 — 도구 실행 중 세그먼트 대기 타이머 리셋

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs`

- [ ] **Step 1: 구현**

(a) `ServerClient.Streaming.cs` — 상태 필드 블록(`private const float SegmentWaitTimeoutSec` 아래)에 추가:

```csharp
        // 도구 실행 신호(tool_running/tool_request)의 마지막 수신 시각 — 자비스 스트리밍 턴에서
        // 도구가 도는 동안(confirm 대기 최대 300초) 세그먼트 대기 30초 타임아웃이 턴을
        // 조기 종료하지 않도록, 대기 기준 시각을 이 값으로 미룬다 (게이트 스펙 §4).
        private float _streamWaitEpoch;
```

`StreamPlaybackLoop`의 내부 대기 while에서 타임아웃 판정을 교체:

```csharp
                    float baseTime = Mathf.Max(waitStart, _streamWaitEpoch);
                    if (Time.realtimeSinceStartup - baseTime > SegmentWaitTimeoutSec)
```

`ResetStreamingState`의 상태 초기화부(`_streamTotal = -1;` 옆)에 `_streamWaitEpoch = 0f;` 추가.

(b) `ServerClient.Jarvis.cs` — `OnToolRunning()`과 `OnToolRequest(...)` 본문 첫머리에 각각 추가:

```csharp
            _streamWaitEpoch = Time.realtimeSinceStartup;   // 도구 실행 중 — 세그먼트 대기 연장 (게이트 스펙 §4)
```

(`OnToolRequest`는 null 가드(`if (req == null ...) return;`) **뒤**에 넣는다.)

- [ ] **Step 2: 배치 컴파일 확인**

```powershell
Remove-Item "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Logs\jarvis_gate_compile.log" -ErrorAction SilentlyContinue
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -logFile "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Logs\jarvis_gate_compile.log"
```

프로세스 종료 대기 후 세 마커 확인: `error CS` 0건 / `ExitCode: 0` / `Exiting batchmode successfully`.
(Unity 에디터가 열려 있으면 실패 — BLOCKED 보고.)

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs
git commit -m "feat(client): 도구 실행 중 세그먼트 대기 타이머 연장 — 자비스 스트리밍 게이트 §4"
```

---

### Task 6: 최종 검증 (E2E는 서버 기동 필요 — 사용자 협조)

- [ ] **Step 1: 서버 전체 테스트** — `pytest tests -q` → 전부 통과 (기준선 1289 + 신규 ≈15)
- [ ] **Step 2: 클라 EditMode 기준선** — 기존 명령(stream_editmode 참조)으로 1478/1479 유지 확인
- [ ] **Step 3: E2E 스모크 (서버 기동 후)** — WS 스크립트로 자비스 활성 채팅:
  1. 도구 없는 대화 → chat_segment 문장 스트리밍 + chat_end
  2. 도구 호출 대화("메모장 열어줘") → 한마디 세그먼트 → tool_request(say 빈 값) →
     tool_result 회신 → 후속 세그먼트(같은 turn_id) → chat_end(로그에 도구 요약)
  3. 도구 대기 중 chat_cancel → 도구 왕복 중단 + 종결 프레임 1건
- [ ] **Step 4: PlayMode 실측 체크리스트 (사용자)** — 게이트 스펙 §6의 4항목
- [ ] **Step 5: 실측 결과를 게이트 스펙 부록으로 커밋**

---

## 리스크·주의 사항 (구현자용)

1. **레거시 자비스 루프는 준비부 추출 외 절대 무변경** — STREAM_CHAT=False 폴백의 생명선.
2. **producer의 `finally: gen.close() + done 센티널`** 패턴은 `_handle_chat_streaming`과 동일하게 — 빼먹으면 model_lock 데드락/소비자 영구 블록 (상위 스펙에서 리뷰로 잡았던 결함).
3. `stream_jarvis_turn`은 취소 시 `("message", ...)`를 **주지 않는다** — 소비자는 `cancel_ev` 확인이 우선이고, msg가 None인 done은 취소·오류에서만 나온다.
4. `_SegmentEmitter` 추출(Task 2)과 자비스 루프(Task 3)를 한 커밋에 섞지 마라 — 리팩터 회귀와 신기능 결함을 구분할 수 없게 된다.
5. 기존 `test_chat_cancel_does_not_touch_jarvis_tool_wait`는 계약 변경(§2)에 따라 단언이 뒤집힌다 — 삭제가 아니라 갱신이며 사유를 docstring에 남긴다.
6. 클라 `_streamWaitEpoch`는 `Time.realtimeSinceStartup` 기준 — `Mathf.Max`로 waitStart와 합성하므로 0f 초기값은 무해하다.
