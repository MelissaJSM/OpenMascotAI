# 채팅 문장 단위 스트리밍 파이프라인 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 채팅 응답을 "전량 완성 후 1프레임"에서 "LLM 토큰 스트림 → 문장별 TTS → 문장별 순차 재생"으로 전환한다 (스펙: `docs/superpowers/specs/2026-08-31-chat-streaming-pipeline-design.md`).

**Architecture:** 서버는 llama-server SSE 스트림을 문장 경계에서 잘라 문장별로 감정(첫 문장 1회)·TTS·`chat_segment` 프레임을 내보내고, 끝나면 전문 재분석 감정과 함께 `chat_end`를 보낸다. 클라이언트는 세그먼트를 prefetch 큐로 받아 seq 순서로 재생하며, 중단 시 `chat_cancel`로 서버 스트림을 끊는다. 관찰·알림·자비스·폴백(`STREAM_CHAT=False`)은 기존 `chat_result` 경로 그대로.

**Tech Stack:** 서버 = Python/FastAPI WS + requests SSE + pytest. 클라 = Unity 6000.3.5f2, JsonUtility flat DTO, UnityWebRequest/DownloadHandlerAudioClip.

**중요 규약 (스펙과의 정합):**
- 서버→클라 프레임은 기존 관례대로 **flat JSON**(`op` + 필드가 최상위)이다. 스펙 §4의 예시는 `data` 래핑으로 그렸지만 기존 `chat_result`가 flat이므로 flat으로 구현한다. 클라→서버 `chat_cancel`은 기존 `Packet<T>` 래핑(`{"op":..,"data":{..}}`)을 쓴다.
- 서버 테스트 실행: `OpenMascotAI_Server/` 디렉터리에서 `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest <경로> -q`
- 커밋 메시지 끝에 항상:
  ```
  Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01TEhh4P8pYT7hBNC27pKtbZ
  ```

---

## 파일 구조 개요

| 파일 | 역할 |
|---|---|
| Create `Core/ai/sentence_splitter.py` | 증분 문장 분리기 (순수 로직) |
| Create `Core/server/stream_session.py` | 연결별 스트리밍 턴 취소 토큰 레지스트리 |
| Modify `Core/ai/llm_handler.py` | payload 조립 추출(`_prepare_llm_payload`) + SSE 스트리밍 생성기 |
| Modify `Core/runtime/server_config.py` | `LLM.STREAM_CHAT` 폴백 플래그 (코드 상수) |
| Modify `Core/server/handlers/chat.py` | 스트리밍 종착점 `_handle_chat_streaming` |
| Modify `Core/server/ws_loop.py` | `chat_cancel` 처리 + 새 chat의 스트림 선점 + 연결 종료 정리 |
| Create `tests/ai/test_sentence_splitter.py`, `tests/ai/test_llm_stream.py`, `tests/server/test_stream_session.py`, `tests/server/test_ws_chat_stream.py`, `tests/server/test_ws_loop_cancel.py` | 서버 테스트 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs` | `ChatSegment`/`ChatEnd`/`ChatCancelPayload` DTO |
| Modify `.../Server/ServerClient.Protocol.cs` | `chat_segment`/`chat_end` op 분기 |
| Modify `.../GUI/PanelManager.cs` | `ResponseTextAppend`(말풍선 문장 누적) |
| Create `.../Server/ServerClient.Streaming.cs` | 세그먼트 prefetch·순차 재생 큐 (partial) |
| Modify `.../Server/ServerClient.cs` | `ForceStopResponse`에 스트리밍 정리·`chat_cancel` 연동 |

---

### Task 1: 문장 분리기 `sentence_splitter.py`

**Files:**
- Create: `OpenMascotAI_Server/Core/ai/sentence_splitter.py`
- Test: `OpenMascotAI_Server/tests/ai/test_sentence_splitter.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/ai/test_sentence_splitter.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_sentence_splitter.py
# 증분 문장 분리기 — 경계 확정·델타 분할·소수점·짧은 조각 병합·flush.
# ──────────────────────────────────────────────────────────────────────────────
from Core.ai.sentence_splitter import SentenceSplitter


def _feed_all(pieces):
    sp = SentenceSplitter()
    out = []
    for p in pieces:
        out.extend(sp.feed(p))
    tail = sp.flush()
    if tail:
        out.append(tail)
    return out


def test_two_sentences_split():
    out = _feed_all(["안녕하세요! 오늘 날씨가 좋네요."])
    assert out == ["안녕하세요!", "오늘 날씨가 좋네요."]


def test_boundary_needs_next_char():
    """경계 문자가 버퍼 마지막이면 다음 델타가 올 때까지 확정하지 않는다
    (닫힘 따옴표·연속 부호가 뒤따를 수 있다)."""
    sp = SentenceSplitter()
    assert sp.feed("안녕하세요!") == []          # 아직 미확정
    assert sp.feed(" 반가워요.") == ["안녕하세요!"]
    assert sp.flush() == "반가워요."


def test_split_across_deltas():
    out = _feed_all(["안녕하", "세요! 오", "늘도 좋은 하루."])
    assert out == ["안녕하세요!", "오늘도 좋은 하루."]


def test_decimal_point_not_boundary():
    out = _feed_all(["원주율은 3.14 정도야. 신기하지?"])
    assert out == ["원주율은 3.14 정도야.", "신기하지?"]


def test_short_fragment_merges_forward():
    out = _feed_all(["네. 알겠습니다. 바로 확인할게요."])
    assert out == ["네. 알겠습니다.", "바로 확인할게요."]


def test_newline_is_boundary():
    out = _feed_all(["첫 줄이야\n둘째 줄이야."])
    assert out == ["첫 줄이야", "둘째 줄이야."]


def test_closer_consumed_with_boundary():
    """경계 부호에 붙은 닫힘 따옴표는 앞 문장에 딸려간다.
    알려진 한계: 문장 중간의 인용 감탄("좋아!")도 경계로 취급되어 짧게 갈라진다 —
    TTS 세그먼트 용도로는 허용(오디오는 이어 재생되므로 체감 차이 미미)."""
    out = _feed_all(['그가 "좋아!" 라고 했어. 그리고 웃었지.'])
    assert out == ['그가 "좋아!"', "라고 했어.", "그리고 웃었지."]


def test_ellipsis_consumed_together():
    """연속 부호(...)는 한 경계로 소비. "응."(2자)은 MIN 미만이라 경계 확정이
    안 되고 flush로 나온다."""
    out = _feed_all(["그게 말이야... 사실이야? 응."])
    assert out == ["그게 말이야...", "사실이야?", "응."]


def test_flush_empty_returns_none():
    sp = SentenceSplitter()
    sp.feed("완결된 문장. 그리고")
    sp.flush()
    assert sp.flush() is None
```

- [ ] **Step 2: 실패 확인**

Run (OpenMascotAI_Server/): `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/ai/test_sentence_splitter.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.ai.sentence_splitter'`

- [ ] **Step 3: 구현**

`Core/ai/sentence_splitter.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/sentence_splitter.py
# LLM 토큰 스트림을 문장 단위로 자르는 증분 분리기 (순수 로직 — I/O 없음).
# 채팅 스트리밍 파이프라인(스펙 2026-08-31 §3-1)용: 델타 조각을 feed()로 넣으면
# 완성된 문장 목록을 돌려주고, 스트림이 끝나면 flush()로 잔여 버퍼를 회수한다.
# ──────────────────────────────────────────────────────────────────────────────

SENTENCE_ENDERS = ".!?…。！？"
# 경계 부호 뒤에 붙어 문장에 함께 딸려가는 닫힘 문자(따옴표·괄호)
TRAILING_CLOSERS = "\"'”’」』)]}"
# 경계 앞 누적이 이보다 짧으면 문장으로 확정하지 않고 다음 경계까지 미룬다 ("네." 등)
MIN_SENTENCE_CHARS = 5


class SentenceSplitter:
    """feed(델타)→[완성 문장...], flush()→잔여 문장 or None."""

    def __init__(self):
        self._buf = ""

    def feed(self, piece: str) -> list:
        self._buf += piece
        out = []
        while True:
            cut = self._find_boundary()
            if cut is None:
                break
            sent = self._buf[:cut].strip()
            self._buf = self._buf[cut:]
            if sent:
                out.append(sent)
        return out

    def flush(self):
        tail = self._buf.strip()
        self._buf = ""
        return tail or None

    def _find_boundary(self):
        """확정 가능한 첫 문장 경계(경계 문자열 다음 인덱스)를 찾는다.

        - 경계 문자가 버퍼 마지막이면 보류한다 — 다음 델타에 연속 부호·닫힘 문자가
          올 수 있다(None 반환, 다음 feed에서 재시도).
        - 숫자.숫자(소수점)는 경계가 아니다.
        - 경계 앞 누적(strip)이 MIN_SENTENCE_CHARS 미만이면 그 경계는 건너뛴다.
        - 줄바꿈은 길이와 무관하게 항상 경계다.
        """
        i = 0
        n = len(self._buf)
        while i < n:
            ch = self._buf[i]
            if ch == "\n":
                return i + 1
            if ch in SENTENCE_ENDERS:
                if (ch == "." and 0 < i < n - 1
                        and self._buf[i - 1].isdigit() and self._buf[i + 1].isdigit()):
                    i += 1
                    continue
                j = i + 1
                while j < n and (self._buf[j] in SENTENCE_ENDERS
                                 or self._buf[j] in TRAILING_CLOSERS):
                    j += 1
                if j >= n:
                    return None     # 버퍼 끝에 걸림 — 다음 델타를 기다린다
                if len(self._buf[:j].strip()) < MIN_SENTENCE_CHARS:
                    i = j
                    continue
                return j
            i += 1
        return None
```

- [ ] **Step 4: 통과 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/ai/test_sentence_splitter.py -q`
Expected: 9 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/sentence_splitter.py OpenMascotAI_Server/tests/ai/test_sentence_splitter.py
git commit -m "feat(server): 증분 문장 분리기 추가 — 스트리밍 파이프라인 1단계"
```

---

### Task 2: `llm_handler` payload 조립 추출 (동작 불변 리팩터)

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_handler.py:273-356`

- [ ] **Step 1: `_prepare_llm_payload` 추출**

`_execute_llm_request`(llm_handler.py:273)의 본문 중 **payload 완성까지**(기존 274~350행: context 계산 → dynamic_max_tokens → `_attach_images` → payload dict → json_schema/tools/lora/temperature 주입)를 그대로 새 함수로 옮긴다. 코드 이동 외 수정 금지 — `"stream": False` 키도 기존 그대로 payload에 남긴다(스트리밍 호출자가 True로 덮어쓴다).

```python
def _prepare_llm_payload(messages, image_paths: Optional[List[str]] = None, use_think: bool = False,
                         json_schema: Optional[dict] = None, temperature: Optional[float] = None,
                         id_slot: int = SLOT_CHAT, tools: Optional[list] = None,
                         extra_prompt_tokens: int = 0, jarvis_turn: bool = False,
                         use_lora: bool = False, max_response_tokens: Optional[int] = None) -> dict:
    """요청 payload 조립 — 컨텍스트 예산·max_tokens 계산·이미지 인라인 포함.
    _execute_llm_request(비스트리밍)와 generate_chat_response_stream(스트리밍)이 공유한다."""
    # === 기존 _execute_llm_request 274~350행 본문을 그대로 이동 ===
    ...
    return payload
```

`_execute_llm_request`는 다음으로 줄인다 (raw_message 파라미터와 351행 이후 응답 처리 로직은 그대로 유지):

```python
def _execute_llm_request(messages, image_paths=None, use_think=False, json_schema=None,
                         temperature=None, id_slot=SLOT_CHAT, tools=None, raw_message=False,
                         extra_prompt_tokens=0, jarvis_turn=False, use_lora=False,
                         max_response_tokens=None):
    payload = _prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   json_schema=json_schema, temperature=temperature,
                                   id_slot=id_slot, tools=tools,
                                   extra_prompt_tokens=extra_prompt_tokens,
                                   jarvis_turn=jarvis_turn, use_lora=use_lora,
                                   max_response_tokens=max_response_tokens)

    print(f"🚀 LLM 요청 시작 (Model: {LLAMA_SERVER_MODEL} | Think 모드: {'켜짐' if use_think else '꺼짐'})")
    try:
        with model_lock:
            response = _call_llama_server(payload)
        # === 이하 기존 358~379행 그대로 ===
```

- [ ] **Step 2: 기존 테스트 회귀 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/ai tests/server -q`
Expected: 전부 통과 (기존 기준선과 동일 — 동작 불변 이동이므로 실패 시 이동 실수)

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/llm_handler.py
git commit -m "refactor(server): LLM payload 조립을 _prepare_llm_payload로 추출 — 스트리밍 경로와 공유 준비"
```

---

### Task 3: `llm_handler` SSE 스트리밍 생성기

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_handler.py` (Task 2 이후 상태 — `_call_llama_server` 아래에 추가)
- Test: `OpenMascotAI_Server/tests/ai/test_llm_stream.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/ai/test_llm_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_llm_stream.py
# LLM SSE 스트리밍 — 델타 순차 yield·[DONE] 종료·취소 이벤트·think 블록 보류.
# ──────────────────────────────────────────────────────────────────────────────
import json
import threading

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
```

- [ ] **Step 2: 실패 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/ai/test_llm_stream.py -q`
Expected: FAIL — `AttributeError: ... has no attribute 'generate_chat_response_stream'`

- [ ] **Step 3: 구현**

`llm_handler.py`의 `_call_llama_server` 아래에 추가:

```python
def _stream_llm_sse(payload):
    """llama-server SSE 스트림에서 content 델타를 순서대로 yield한다.
    청크 경계가 줄 중간에 걸릴 수 있어 바이트 버퍼로 줄을 복원한다."""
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
                piece = delta.get("content") or ""
                if piece:
                    yield piece


def generate_chat_response_stream(user_input, recent_conversation, emotion,
                                  image_paths: Optional[List[str]] = None,
                                  use_think: bool = False, summary: str = "",
                                  cancel=None):
    """채팅 전용 스트리밍 생성 — 텍스트 조각을 순서대로 yield한다.

    - 프롬프트 조립·RAG·토큰 예산은 비스트리밍 채팅 경로와 동일(_build_chat_messages
      + _prepare_llm_payload, 슬롯 0).
    - cancel(threading.Event)이 세트되면 다음 조각 경계에서 중단한다.
    - use_think=True면 사고 블록이 닫힐 때까지(<channel|>) 방출을 보류하고,
      끝내 닫히지 않으면 종료 시 _strip_reasoning_tags로 벗겨 방출한다.
    - model_lock은 제너레이터 소진(또는 close)까지 보유한다 — 호출자는 반드시
      끝까지 소비하거나 gen.close()를 불러야 한다.
    """
    has_image = bool(image_paths)
    messages = _build_chat_messages(user_input, recent_conversation, emotion,
                                    has_image=has_image, summary=summary)
    payload = _prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   id_slot=SLOT_CHAT)
    payload["stream"] = True
    print(f"🚀 LLM 스트리밍 요청 시작 (Model: {LLAMA_SERVER_MODEL} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    thinking = bool(use_think)
    held = ""
    with model_lock:
        for piece in _stream_llm_sse(payload):
            if cancel is not None and cancel.is_set():
                return
            if thinking:
                held += piece
                if "<channel|>" in held:
                    remainder = _strip_reasoning_tags(held)
                    thinking = False
                    held = ""
                    if remainder:
                        yield remainder
                continue
            yield piece
    if thinking and held:
        remainder = _strip_reasoning_tags(held)
        if remainder:
            yield remainder
```

- [ ] **Step 4: 통과 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/ai/test_llm_stream.py tests/ai -q`
Expected: 신규 5건 포함 전부 통과

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/llm_handler.py OpenMascotAI_Server/tests/ai/test_llm_stream.py
git commit -m "feat(server): 채팅 LLM SSE 스트리밍 생성기 — 취소 이벤트·think 블록 보류 포함"
```

---

### Task 4: 스트리밍 턴 취소 레지스트리 `stream_session.py`

**Files:**
- Create: `OpenMascotAI_Server/Core/server/stream_session.py`
- Test: `OpenMascotAI_Server/tests/server/test_stream_session.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/server/test_stream_session.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_stream_session.py
# 스트리밍 턴 취소 레지스트리 — begin이 이전 턴을 자동 취소, cancel/end 동작.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.stream_session import _StreamSessions


def test_begin_returns_turn_and_event():
    s = _StreamSessions()
    turn_id, ev = s.begin("c1")
    assert turn_id and not ev.is_set()


def test_begin_cancels_previous_turn():
    s = _StreamSessions()
    _, ev1 = s.begin("c1")
    turn2, ev2 = s.begin("c1")
    assert ev1.is_set() and not ev2.is_set()


def test_cancel_sets_event_and_clears():
    s = _StreamSessions()
    _, ev = s.begin("c1")
    assert s.cancel("c1") is True
    assert ev.is_set()
    assert s.cancel("c1") is False      # 이미 비었음


def test_end_only_clears_own_turn():
    s = _StreamSessions()
    turn1, _ = s.begin("c1")
    turn2, ev2 = s.begin("c1")
    s.end("c1", turn1)                  # 낡은 턴의 end는 무시
    assert s.cancel("c1") is True       # turn2가 아직 살아 있었다
    assert ev2.is_set()


def test_connections_are_isolated():
    s = _StreamSessions()
    _, ev_a = s.begin("a")
    s.begin("b")
    assert s.cancel("b") is True
    assert not ev_a.is_set()
```

- [ ] **Step 2: 실패 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server/test_stream_session.py -q`
Expected: FAIL — `ModuleNotFoundError`

- [ ] **Step 3: 구현**

`Core/server/stream_session.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/stream_session.py
# 연결(waiter_key)별 스트리밍 채팅 턴의 취소 토큰 레지스트리.
# 연결당 동시에 최대 1턴 — begin()이 이전 턴을 자동 취소한다.
# 취소 주체: 클라 chat_cancel, 새 chat 도착(선점), WS 종료 (ws_loop).
# ──────────────────────────────────────────────────────────────────────────────
import threading
import uuid


class _StreamSessions:
    def __init__(self):
        self._lock = threading.Lock()
        self._active = {}   # conn_key -> (turn_id, threading.Event)

    def begin(self, conn_key: str):
        """새 스트리밍 턴을 연다 → (turn_id, cancel_event). 이전 턴이 있으면 취소한다."""
        with self._lock:
            old = self._active.get(conn_key)
            if old:
                old[1].set()
            turn_id = uuid.uuid4().hex
            ev = threading.Event()
            self._active[conn_key] = (turn_id, ev)
            return turn_id, ev

    def cancel(self, conn_key: str) -> bool:
        """진행 중 턴을 취소한다. 취소한 턴이 있었으면 True."""
        with self._lock:
            cur = self._active.pop(conn_key, None)
        if cur:
            cur[1].set()
            return True
        return False

    def end(self, conn_key: str, turn_id: str) -> None:
        """턴 정상 종료 — 자기 턴일 때만 지운다(그 사이 begin된 새 턴 보호)."""
        with self._lock:
            cur = self._active.get(conn_key)
            if cur and cur[0] == turn_id:
                del self._active[conn_key]


stream_sessions = _StreamSessions()
```

- [ ] **Step 4: 통과 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server/test_stream_session.py -q`
Expected: 5 passed

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/stream_session.py OpenMascotAI_Server/tests/server/test_stream_session.py
git commit -m "feat(server): 스트리밍 턴 취소 레지스트리 추가"
```

---

### Task 5: `chat.py` 스트리밍 종착점 + `STREAM_CHAT` 플래그

**Files:**
- Modify: `OpenMascotAI_Server/Core/runtime/server_config.py:108` 부근 (LLM 클래스 끝)
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat.py`
- Test: `OpenMascotAI_Server/tests/server/test_ws_chat_stream.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/server/test_ws_chat_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_stream.py
# 채팅 스트리밍 파이프라인 — 세그먼트 순서·첫 문장 감정 고정·전문 재분석·
# TTS 실패 계속 진행·TTS_MODE=0·취소(부분 로그)·폴백 플래그.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
from Core.server.stream_session import stream_sessions


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.segment_sent = asyncio.Event()

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "chat_segment":
            self.segment_sent.set()

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx: ([], ""))

    emotions = []       # analyze_emotion 호출 기록 (인자)
    emo_queue = ["happy", "sad"]    # 첫 문장 → happy, 전문 재분석 → sad

    def fake_emotion(text):
        emotions.append(text)
        return emo_queue[min(len(emotions) - 1, len(emo_queue) - 1)]

    monkeypatch.setattr(chat, "analyze_emotion", fake_emotion)

    tts_calls = []
    monkeypatch.setattr(chat, "text_to_speech",
                        lambda text, emo: tts_calls.append((text, emo)) or b"WAV")
    monkeypatch.setattr(chat, "store_wav",
                        lambda b, host: ("seg.wav", "http://x/seg.wav"))

    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat, "record_log", fake_record_log)

    pieces = []     # 테스트가 채우는 LLM 델타 목록

    def fake_stream(user_input, recent_conversation, emotion, image_paths=None,
                    use_think=False, summary="", cancel=None):
        for p in pieces:
            if cancel is not None and cancel.is_set():
                return
            if isinstance(p, threading.Event):
                p.wait(5)       # 취소 테스트용 — 이벤트가 세트될 때까지 대기
                continue
            yield p

    monkeypatch.setattr(chat.llm_handler, "generate_chat_response_stream", fake_stream)
    legacy = []
    monkeypatch.setattr(chat, "generate_llm_response",
                        lambda **kw: legacy.append(kw) or "legacy reply")
    return SimpleNamespace(pieces=pieces, emotions=emotions, tts=tts_calls,
                           logged=logged, legacy=legacy)


def _run(ws, data, conn_key="c1", during=None):
    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, data, conn_key=conn_key))
        if during:
            await during()
        await task
    asyncio.run(go())


def test_segments_in_order_with_fixed_emotion(env):
    env.pieces.extend(["첫 문장입니다! ", "둘째 문장입니다. ", "셋째 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})

    segs = ws.frames("chat_segment")
    assert [s["seq"] for s in segs] == [0, 1, 2]
    assert [s["text"] for s in segs] == ["첫 문장입니다!", "둘째 문장입니다.", "셋째 문장입니다."]
    # 감정: 세그먼트는 전부 첫 문장 감정(happy) 고정
    assert all(s["emotion"] == "happy" for s in segs)
    assert all(s["audio_filename"] == "seg.wav" for s in segs)
    # TTS도 전부 happy 참조로
    assert all(e == "happy" for _, e in env.tts)

    end = ws.frames("chat_end")[0]
    assert end["segments"] == 3
    assert end["emotion"] == "sad"          # 전문 재분석 결과
    assert end["error"] == ""
    assert "첫 문장입니다!" in end["llm_response"]
    # 로그는 전문 + 최종 감정
    assert env.logged[0][2] == "sad"
    # 감정 분석은 정확히 2회: 첫 문장, 전문
    assert env.emotions[0] == "첫 문장입니다!"
    assert len(env.emotions) == 2


def test_turn_id_consistent(env):
    env.pieces.extend(["하나. ", "둘이다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    ids = {f["turn_id"] for f in ws.frames("chat_segment") + ws.frames("chat_end")}
    assert len(ids) == 1


def test_tts_off_sends_text_only(env, monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    env.pieces.extend(["소리 없는 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    seg = ws.frames("chat_segment")[0]
    assert seg["audio_filename"] == "" and seg["text"] == "소리 없는 문장입니다."
    assert env.tts == []


def test_tts_failure_continues(env, monkeypatch):
    calls = []

    def flaky(text, emo):
        calls.append(text)
        return None if len(calls) == 1 else b"WAV"

    monkeypatch.setattr(chat, "text_to_speech", flaky)
    env.pieces.extend(["실패할 문장입니다. ", "성공할 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    segs = ws.frames("chat_segment")
    assert segs[0]["audio_filename"] == ""      # 실패 문장 — 오디오 없이 전송
    assert segs[1]["audio_filename"] == "seg.wav"


def test_cancel_logs_partial(env):
    gate = threading.Event()
    env.pieces.extend(["첫 문장은 나갑니다. ", gate])   # 첫 문장 후 gate에서 멈춘다
    ws = FakeWebSocket()

    async def cancel_after_first():
        await asyncio.wait_for(ws.segment_sent.wait(), 5)
        stream_sessions.cancel("c1")
        gate.set()

    _run(ws, {"text": "hi"}, during=cancel_after_first)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled"
    # 방출된 문장까지만 로그에 남는다
    assert env.logged and env.logged[0][1] == "첫 문장은 나갑니다."


def test_stream_flag_off_uses_legacy(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert env.legacy                                  # 기존 경로 호출됨
    assert ws.frames("chat_result")                    # 단일 chat_result
    assert not ws.frames("chat_segment")
```

- [ ] **Step 2: 실패 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server/test_ws_chat_stream.py -q`
Expected: FAIL (chat_segment 프레임 없음 / STREAM_CHAT 미구현)

- [ ] **Step 3: `server_config.py`에 플래그 추가**

`class LLM:` 안, `OBSERVE_TEMPERATURE` 아래(108행 부근)에 추가:

```python
    # 채팅 스트리밍 파이프라인(스펙 2026-08-31) — 코드 상수(UI/DB 미노출) 폴백 스위치.
    # False면 기존 "전량 생성 → chat_result 1프레임" 경로로 되돌아간다.
    STREAM_CHAT = True
```

- [ ] **Step 4: `chat.py` 구현**

(a) import 추가 (기존 import 블록에):

```python
import queue

from Core.ai.sentence_splitter import SentenceSplitter
from Core.server.stream_session import stream_sessions
```

(`turn_id`는 `stream_sessions.begin`이 발급하므로 chat.py에 uuid는 필요 없다.)

(b) `handle_chat`의 `await websocket.send_json({"op": "status", "stage": "processing"})` (62행) 직후, 기존 `try: llm_res = ...` 앞에 분기 삽입:

```python
    if getattr(server_config.LLM, "STREAM_CHAT", False):
        try:
            await _handle_chat_streaming(websocket, data, text, conn_key or "",
                                         use_think, is_emotion, valid_paths,
                                         recent_logs, past_summary)
        except Exception as e:
            logger.warning(f"⚠️ Chat(stream) Failed: {e}")
            await ws_error(websocket, str(e))
        finally:
            cleanup_temp_images(valid_paths)
        return
```

(c) `_finalize_chat` 아래에 스트리밍 종착점 추가:

```python
async def _handle_chat_streaming(websocket: WebSocket, data: dict, text: str, conn_key: str,
                                 use_think: bool, is_emotion: bool, valid_paths: list,
                                 recent_logs, past_summary: str):
    """채팅 스트리밍 종착점(스펙 2026-08-31 §3-1) — LLM 델타를 문장으로 잘라
    문장별 TTS→chat_segment, 종료 시 전문 재분석 감정과 함께 chat_end→로그·요약.

    감정 정책(§5): 목소리 톤(TTS 참조)은 첫 문장 감정으로 턴 전체 고정,
    chat_end.emotion은 전문 재분석 결과(클라가 표정만 갱신), DB 로그도 최종 감정.
    취소(§3-2): stream_sessions 이벤트 — LLM 중단·잔여 큐 폐기·방출분까지만 로그.
    """
    turn_id, cancel_ev = stream_sessions.begin(conn_key)
    q: queue.Queue = queue.Queue()

    def producer():
        splitter = SentenceSplitter()
        raw_parts = []
        err = None
        gen = llm_handler.generate_chat_response_stream(
            user_input=text, recent_conversation=recent_logs,
            emotion="Neutral" if is_emotion else "", image_paths=valid_paths,
            use_think=use_think, summary=past_summary, cancel=cancel_ev)
        try:
            for piece in gen:
                raw_parts.append(piece)
                for s in splitter.feed(piece):
                    q.put(("sent", s))
                if cancel_ev.is_set():
                    break
            tail = splitter.flush()
            if tail:
                q.put(("sent", tail))
        except Exception as e:
            err = e
        finally:
            gen.close()     # model_lock 해제 보장 (제너레이터 미소진 케이스)
        q.put(("done", (err, "".join(raw_parts))))

    threading.Thread(target=producer, daemon=True).start()

    emo = None          # 첫 문장 감정 — 턴 전체의 TTS 참조·세그먼트 표기용
    seq = 0
    emitted = []        # 클라이언트에 실제로 나간 문장들 (취소 시 로그 범위)
    stream_err = None
    raw_text = ""

    while True:
        kind, val = await asyncio.to_thread(q.get)
        if kind == "done":
            stream_err, raw_text = val
            break
        if cancel_ev.is_set():
            continue    # 취소됨 — done 센티널까지 큐만 비운다
        sent_text = llm_handler._strip_reasoning_tags(val)
        if not sent_text:
            continue
        if emo is None:
            emo = await asyncio.to_thread(analyze_emotion, sent_text)
        wav_bytes = None
        if server_config.TTS.TTS_MODE != 0:
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', sent_text)
            wav_bytes = await asyncio.to_thread(text_to_speech, tts_text, emo)
        if cancel_ev.is_set():
            continue
        audio_filename, audio_url = "", ""
        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
        try:
            await websocket.send_json({
                "op": "chat_segment", "turn_id": turn_id, "seq": seq,
                "text": sent_text, "emotion": emo,
                "audio_filename": audio_filename, "audio_url": audio_url,
            })
        except Exception:
            cancel_ev.set()     # 소켓이 죽었다 — 남은 파이프라인 중단
            continue
        emitted.append(sent_text)
        seq += 1

    was_cancelled = cancel_ev.is_set()
    stream_sessions.end(conn_key, turn_id)

    if was_cancelled:
        full_text = " ".join(emitted)       # 클라가 실제로 받은 데까지만
    else:
        full_text = llm_handler._strip_reasoning_tags(raw_text or "") or " ".join(emitted)

    if stream_err is not None and not emitted:
        raise stream_err                     # 한 문장도 못 나감 — 기존 경로처럼 ws_error

    final_emo = emo or "neutral"
    if full_text:
        final_emo = await asyncio.to_thread(analyze_emotion, full_text)

    try:
        await websocket.send_json({
            "op": "chat_end", "turn_id": turn_id, "llm_response": full_text,
            "emotion": final_emo, "segments": seq,
            "error": "cancelled" if was_cancelled else
                     ("" if stream_err is None else str(stream_err)),
        })
    except Exception:
        pass

    if full_text:
        await record_log(text, full_text, final_emo, user_time=data.get("user_time"))
        _start_summary_worker()
```

- [ ] **Step 5: 통과 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server/test_ws_chat_stream.py -q`
Expected: 7 passed

- [ ] **Step 6: 기존 채팅·자비스 테스트 회귀 확인**

기존 자비스/채팅 테스트는 `STREAM_CHAT` 기본 True 상태에서 돌게 된다. 자비스 경로는 스트리밍 분기 앞(44~49행)에서 갈라지므로 영향이 없어야 하고, 일반 채팅을 검증하는 기존 테스트가 있다면 `chat_result`를 기대하므로 해당 테스트에 `monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)`를 추가한다 (fixture 한 줄).

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server -q`
Expected: 전부 통과

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/server_config.py OpenMascotAI_Server/Core/server/handlers/chat.py OpenMascotAI_Server/tests/server/test_ws_chat_stream.py OpenMascotAI_Server/tests/server
git commit -m "feat(server): 채팅 문장 단위 스트리밍 종착점 — chat_segment/chat_end + STREAM_CHAT 폴백"
```

---

### Task 6: `ws_loop` — `chat_cancel`·새 chat 선점·연결 종료 정리

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/ws_loop.py:80-92, 138-142`
- Test: `OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/server/test_ws_loop_cancel.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_loop_cancel.py
# 리더의 스트리밍 취소 — chat_cancel 즉시 처리(큐에 안 들어감), 새 chat의 스트림 선점.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json

from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.server.stream_session import stream_sessions


class FakeWS:
    def __init__(self, frames):
        self._frames = list(frames)
        self.sent = []

    async def receive_text(self):
        if not self._frames:
            raise WebSocketDisconnect(1000)
        return self._frames.pop(0)

    async def send_json(self, obj):
        self.sent.append(obj)


def _drain(q):
    items = []
    while not q.empty():
        items.append(q.get_nowait())
    return items


def test_chat_cancel_sets_event_without_queueing():
    conn = ws_loop.ConnInfo("cid", "cid:t1")
    _, ev = stream_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {"turn_id": "any"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert ev.is_set()
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat_cancel" not in ops     # 큐에는 들어가지 않는다 (즉답 op)


def test_new_chat_preempts_stream():
    conn = ws_loop.ConnInfo("cid", "cid:t2")
    _, ev = stream_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "새 질문"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert ev.is_set()                  # 진행 중 스트림 선점됨
    ops = [i[0] for i in _drain(q) if isinstance(i, tuple)]
    assert "chat" in ops                # 새 chat 자체는 정상 큐잉
```

- [ ] **Step 2: 실패 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server/test_ws_loop_cancel.py -q`
Expected: FAIL (`ev.is_set()` False — chat_cancel 미처리)

- [ ] **Step 3: 구현**

(a) import 추가:

```python
from Core.server.stream_session import stream_sessions
```

(b) `_reader`의 `if op == "tool_result":` 블록(80~84행) 뒤에 추가하고, 기존 `if op == "chat" and tool_waiter...` 블록(85~89행)을 아래처럼 확장:

```python
            if op == "chat_cancel":
                # 진행 중 스트리밍 턴 중단(클라 재생 중단 조작) — 즉답 op, 큐에 넣지 않는다.
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] chat_cancel — 진행 중 스트리밍 턴 취소 (conn={conn.waiter_key})")
                continue
            if op == "chat":
                # 새 채팅은 진행 중 스트리밍 턴을 선점한다 (자비스 선점과 같은 계층).
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] 새 chat 도착 — 진행 중 스트리밍 턴 선점 (conn={conn.waiter_key})")
                if tool_waiter.pending_count(conn.waiter_key) > 0:
                    n = tool_waiter.preempt(conn.waiter_key)
                    if n:
                        logger.info(f"[JARVIS] 새 chat 도착 — 진행 중 자비스 턴 {n}건 선점 (conn={conn.waiter_key})")
```

(c) `run_connection`의 `finally:` 블록(138행)에 한 줄 추가:

```python
    finally:
        stream_sessions.cancel(conn.waiter_key)     # WS 종료 — 진행 중 스트림 자동 취소
        tool_waiter.cancel_all(conn.waiter_key)
        if not dispatcher.done():
            dispatcher.cancel()
        manager.disconnect(client_id)
```

- [ ] **Step 4: 통과 + 회귀 확인**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests/server/test_ws_loop_cancel.py tests/server/test_ws_loop.py -q`
Expected: 전부 통과

- [ ] **Step 5: 서버 전체 테스트**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests -q`
Expected: 기존 1232건 + 신규 전부 통과

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/ws_loop.py OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py
git commit -m "feat(server): chat_cancel 즉답 처리·새 chat의 스트리밍 턴 선점·연결 종료 정리"
```

---

### Task 7: 클라 DTO + 프로토콜 분기

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs:147` 부근
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs:32-37` 부근

- [ ] **Step 1: DTO 추가**

`ServerStatus.cs`의 `ChatResult` 정의(147행) 아래에 추가:

```csharp
    /// <summary>스트리밍 채팅 문장 세그먼트(서버→클라, flat) — 스펙 2026-08-31 §4.</summary>
    [Serializable] public class ChatSegment { public string op; public string turn_id; public int seq; public string text; public string emotion; public string audio_filename; }

    /// <summary>스트리밍 채팅 턴 종료(서버→클라, flat). emotion은 전문 재분석 결과 — 표정만 갱신.</summary>
    [Serializable] public class ChatEnd { public string op; public string turn_id; public string llm_response; public string emotion; public int segments; public string error; }
```

`WebSocket DTOs` 리전의 `ClientPongPayload` 위에 추가:

```csharp
    /// <summary>진행 중 스트리밍 턴 중단 요청(클라→서버)용 페이로드입니다.</summary>
    [Serializable]
    public class ChatCancelPayload
    {
        [Tooltip("중단할 턴 ID (chat_segment.turn_id)")]
        public string turn_id;
    }
```

- [ ] **Step 2: Protocol 분기 추가**

`ServerClient.Protocol.cs`의 `case "chat_result":` 블록(32~37행) 아래에 추가:

```csharp
                case "chat_segment":
                    {
                        var seg = JsonUtility.FromJson<ChatSegment>(json);
                        _main.Enqueue(() => OnChatSegment(seg));
                        break;
                    }
                case "chat_end":
                    {
                        var end = JsonUtility.FromJson<ChatEnd>(json);
                        _main.Enqueue(() => OnChatEnd(end));
                        break;
                    }
```

(`OnChatSegment`/`OnChatEnd`는 Task 9의 새 partial에 구현 — 이 시점엔 컴파일 에러가 정상이며 Task 9까지 묶어 한 번에 커밋한다.)

---

### Task 8: `PanelManager.ResponseTextAppend` (말풍선 문장 누적)

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs:132` 부근 (`ResponseTextProcess` 아래)

- [ ] **Step 1: 구현**

`ResponseTextProcess`(111행) 바로 아래에 추가 — 가드·인덱스 접근은 기존 메서드와 동일 패턴:

```csharp
        /// <summary>
        /// 대화창(말풍선)에 문장을 누적 표시합니다 — 스트리밍 채팅 전용.
        /// 기존 텍스트가 있으면 공백으로 이어 붙입니다. (스펙 2026-08-31 §6: 자막은
        /// 해당 문장 오디오 재생 시작 시점에 추가)
        /// </summary>
        /// <param name="sentence">추가할 문장</param>
        /// <param name="isTalk">어시스턴트 발화 여부</param>
        public void ResponseTextAppend(string sentence, bool isTalk)
        {
            if (S.Current.chat.bubbleText == 0) return;

            if (string.IsNullOrWhiteSpace(sentence)) return;

            int talkValue = Convert.ToInt32(isTalk);
            if (S.Current.chat.bubbleText != talkValue)
            {
                var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
                if (!IsValid(panels, talkingPanelIndex)) return;

                var panel = panels[talkingPanelIndex];
                if (panel != null && !panel.activeSelf)
                    panel.SetActive(true);

                int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
                if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                {
                    var current = _textManager.Texts[respIdx].text;
                    _textManager.Texts[respIdx].text =
                        string.IsNullOrEmpty(current) ? sentence : current + " " + sentence;
                }
            }
        }
```

---

### Task 9: `ServerClient.Streaming.cs` — 세그먼트 prefetch·순차 재생 큐

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs:306-334` (`ForceStopResponse`)

- [ ] **Step 1: 새 partial 작성**

`ServerClient.Streaming.cs`:

```csharp
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 스트리밍 채팅(chat_segment/chat_end 수신·prefetch·순차 재생) 부분(partial).
    /// 스펙: docs/superpowers/specs/2026-08-31-chat-streaming-pipeline-design.md §6.</summary>
    public partial class ServerClient
    {
        private class StreamSegment
        {
            public int seq;
            public string text;
            public string audioFilename;
            public AudioClip clip;      // 다운로드 성공 시에만 채워짐
            public bool ready;          // 재생 가능(다운로드 완료 — 실패 포함, 실패면 읽기 시간 폴백)
        }

        private string _streamTurnId;                                   // 진행 중 턴 (null = 없음)
        private readonly Dictionary<int, StreamSegment> _streamSegments = new();
        private readonly List<Coroutine> _streamDownloadCos = new();
        private Coroutine _streamPlayCo;
        private bool _streamEndReceived;
        private int _streamTotal = -1;                                  // chat_end.segments (-1 = 미수신)
        private const float SegmentWaitTimeoutSec = 30f;                // 다음 세그먼트 대기 안전 상한

        private void OnChatSegment(ChatSegment seg)
        {
            if (IsIntroScene()) return;

            if (_streamTurnId != seg.turn_id)
            {
                // 취소 직후 전송 중이던 낡은 턴의 프레임 방어 (스펙 §3-2)
                if (seg.seq != 0)
                {
                    DebugLog.Verbose($"[Stream] stale 세그먼트 무시 (turn={seg.turn_id}, seq={seg.seq})");
                    return;
                }
                BeginStreamTurn(seg);
            }

            var entry = new StreamSegment { seq = seg.seq, text = seg.text, audioFilename = seg.audio_filename };
            if (string.IsNullOrEmpty(seg.audio_filename))
                entry.ready = true;                                     // TTS 꺼짐/실패 — 읽기 시간 폴백
            else
                _streamDownloadCos.Add(StartCoroutine(DownloadSegmentAudio(entry)));   // prefetch
            _streamSegments[seg.seq] = entry;

            _streamPlayCo ??= StartCoroutine(StreamPlaybackLoop());
        }

        private void BeginStreamTurn(ChatSegment first)
        {
            _isWaitingForChatResult = false;
            if (_hasActiveAnswer) ForceStopResponse();                  // 관찰 선톡 등 이전 재생 정리
            ResetStreamingState(sendCancel: false);                     // ForceStop이 정리했지만 방어적 초기화
            _hasActiveAnswer = true;
            _streamTurnId = first.turn_id;
            // 첫 문장 감정으로 표정 시작 + 로딩 표정 해제 (chat_end에서 전문 감정으로 갱신될 수 있다)
            _emotialController.UpdateLive2DExpression(string.IsNullOrEmpty(first.emotion) ? "Neutral" : first.emotion);
        }

        private void OnChatEnd(ChatEnd end)
        {
            if (IsIntroScene()) return;

            if (_streamTurnId == null || end.turn_id != _streamTurnId)
            {
                // 세그먼트가 하나도 없던 턴(빈 응답·즉시 오류·전량 취소) — 대기 상태만 푼다
                if (end.segments == 0 && _isWaitingForChatResult)
                {
                    _isWaitingForChatResult = false;
                    SetLive2DIdle();
                    if (!string.IsNullOrEmpty(end.error))
                        DebugLog.Verbose($"[Stream] 턴이 세그먼트 없이 종료됨 (error={end.error})");
                }
                return;
            }

            _streamEndReceived = true;
            _streamTotal = end.segments;
            // 전문 재분석 감정 — 재생 중이라도 표정만 갱신 (목소리 톤은 이미 고정, 스펙 §5)
            if (!string.IsNullOrEmpty(end.emotion))
                _emotialController.UpdateLive2DExpression(end.emotion);
        }

        private IEnumerator DownloadSegmentAudio(StreamSegment seg)
        {
            var url = httpAudioBase + seg.audioFilename;
            using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET);
            req.downloadHandler = new DownloadHandlerAudioClip(url, AudioType.WAV) { streamAudio = false };
            req.timeout = 15;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
                seg.clip = DownloadHandlerAudioClip.GetContent(req);
            else
                DebugLog.Verbose($"[Stream] 세그먼트 오디오 다운로드 실패 (seq={seg.seq}): {req.error} — 읽기 시간 폴백");
            seg.ready = true;
        }

        private IEnumerator StreamPlaybackLoop()
        {
            int next = 0;
            bool finished = false;
            while (!finished)
            {
                // 다음 세그먼트의 다운로드 완료(또는 턴 종료·타임아웃)를 기다린다
                float waitStart = Time.realtimeSinceStartup;
                StreamSegment seg = null;
                while (true)
                {
                    if (_streamSegments.TryGetValue(next, out var s) && s.ready) { seg = s; break; }
                    if (_streamEndReceived && _streamTotal >= 0 && next >= _streamTotal) { finished = true; break; }
                    if (Time.realtimeSinceStartup - waitStart > SegmentWaitTimeoutSec)
                    {
                        DebugLog.Verbose("[Stream] 세그먼트 대기 타임아웃 — 턴을 종료합니다.");
                        finished = true;
                        break;
                    }
                    yield return null;
                }
                if (finished) break;

                // 자막은 이 문장의 재생(또는 읽기) 시작 시점에 누적 (스펙 §6)
                _panelManager.ResponseTextAppend(seg.text, true);

                if (seg.clip != null)
                {
                    // 에코 방어 — 첫 재생부터 Suppress, 해제는 턴 종료의 ResponseTextEnd(true)가 보장
                    GameManager.Instance.StreamingSampleMic?.SuppressListening();
                    _audioSource.clip = seg.clip;
                    _audioSource.Play();
                    float maxWait = seg.clip.length + 5.0f;
                    float t0 = Time.realtimeSinceStartup;
                    while (_audioSource.isPlaying)
                    {
                        if (Time.realtimeSinceStartup - t0 > maxWait)
                        {
                            DebugLog.Verbose("[Stream] 세그먼트 재생이 비정상적으로 길어짐. 다음으로 넘어갑니다.");
                            break;
                        }
                        yield return null;
                    }
                }
                else
                {
                    yield return new WaitForSeconds(CalculateReadingDuration(seg.text));
                }
                next++;
            }

            // 턴 종료 — 기존 WaitForAudioEndRoutine과 같은 마무리 순서
            yield return _wait2Sec;
            _panelManager.ResponseTextEnd(true);
            SetLive2DIdle();
            _hasActiveAnswer = false;
            _streamPlayCo = null;                   // 자기 자신 — StopCoroutine 대신 참조만 끊는다
            ResetStreamingState(sendCancel: false);
        }

        /// <summary>스트리밍 상태 정리. sendCancel=true면 서버에 chat_cancel도 보낸다(사용자 중단·새 메시지).</summary>
        private void ResetStreamingState(bool sendCancel)
        {
            if (sendCancel && _streamTurnId != null && IsOpen)
            {
                var pkt = new Packet<ChatCancelPayload>
                {
                    op = "chat_cancel",
                    data = new ChatCancelPayload { turn_id = _streamTurnId }
                };
                SendJson(pkt);
            }
            if (_streamPlayCo != null) { StopCoroutine(_streamPlayCo); _streamPlayCo = null; }
            foreach (var co in _streamDownloadCos)
                if (co != null) StopCoroutine(co);
            _streamDownloadCos.Clear();
            _streamSegments.Clear();
            _streamTurnId = null;
            _streamEndReceived = false;
            _streamTotal = -1;
        }
    }
}
```

- [ ] **Step 2: `ForceStopResponse` 연동**

`ServerClient.cs`의 `ForceStopResponse()`(306행) — 오디오 정지 블록(309행) 앞에 추가:

```csharp
            // 스트리밍 턴 정리 + 서버 스트림 중단 요청 (스펙 §3-2 — 사용자 중단·새 메시지·종료 공통)
            ResetStreamingState(sendCancel: true);
```

- [ ] **Step 3: 배치 컴파일 확인**

Unity 에디터가 프로젝트를 열고 있지 않은지 먼저 확인한 후:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" `
  -logFile "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Logs\stream_compile.log"
```

Expected: 로그에 `error CS` 0건 (`Select-String "error CS" ...\Logs\stream_compile.log` 결과 없음)

- [ ] **Step 4: 커밋 (Task 7+8+9 묶음 — 클라 컴파일 단위)**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs
git commit -m "feat(client): 스트리밍 채팅 수신·prefetch·순차 재생 큐 — chat_segment/chat_end/chat_cancel"
```

(신규 .cs의 .meta는 Step 3 배치 실행이 생성한다 — 커밋에 반드시 포함.)

---

### Task 10: 클라 EditMode 기준선 + 빌드 확인

**Files:** 없음 (검증 전용)

- [ ] **Step 1: EditMode 테스트**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" `
  -runTests -testPlatform EditMode `
  -testResults "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Logs\stream_editmode.xml" `
  -logFile "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Logs\stream_editmode.log"
```

Expected: 기준선 유지 — 899/900 통과 (기존 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존 이슈)

- [ ] **Step 2: 플레이어 빌드**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" `
  -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 `
  -buildDir "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Builds\stream_check" `
  -logFile "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Logs\stream_build.log"
```

Expected: 빌드 성공 (로그 끝 `Build succeeded`)

---

### Task 11: E2E 확인 + PlayMode 실측 체크리스트 (사용자 협조)

- [ ] **Step 1: 서버 전체 테스트 최종 회귀**

Run: `& C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pytest tests -q`
Expected: 전부 통과

- [ ] **Step 2: 실서버 E2E 스모크 (서버만, 클라 없이)**

서버 재기동 후, 간단한 WS 클라이언트 스크립트로 `{"op":"chat","data":{"text":"안녕! 오늘 뭐 했어?"}}`를 보내 다음을 확인한다:
- `chat_segment`가 seq 0부터 순서대로 도착하고 각각 `audio_url`이 유효(HTTP 200)
- 마지막에 `chat_end`가 오고 `llm_response`가 세그먼트 텍스트의 상위집합
- 전송 직후 `{"op":"chat_cancel","data":{"turn_id":...}}`를 보내면 세그먼트가 곧 멈추고 `chat_end.error == "cancelled"`

- [ ] **Step 3: PlayMode 실측 체크리스트 기록 (사용자 실측 — 스펙 §8)**

1. 첫 소리까지 체감 지연 (짧은/긴 응답 각 1회 — 기대 ~2초)
2. 자막-오디오 동기 (문장 등장 타이밍이 해당 문장 재생 시작과 일치)
3. 문장 사이 오디오 공백 없음
4. 재생 중 새 메시지 전송 → 즉시 중단·새 턴 정상 (말풍선·마이크·표정 정리)
5. 표정 중간 갱신 (첫 문장 중립 → 뒤에서 감정 드러나는 응답 유도)
6. TTS 꺼짐 모드(TTS_MODE=0) — 문장 즉시 누적 표시
7. `STREAM_CHAT=False` 폴백 — 기존 단일 응답 동작 회귀
8. E2E 성능 실측 → 스펙 §1-2 추정치와 비교해 스펙에 부록으로 기록

- [ ] **Step 4: 최종 커밋 (스펙 부록 실측 기록)**

```bash
git add docs/superpowers/specs/2026-08-31-chat-streaming-pipeline-design.md
git commit -m "docs(spec): 스트리밍 파이프라인 E2E 실측 결과 부록 추가"
```

---

## 리스크·주의 사항 (구현자용)

1. **`model_lock` 보유 구간**: `generate_chat_response_stream`은 제너레이터가 소진/close될 때까지 락을 쥔다. 소비자(producer 스레드)는 `finally: gen.close()`를 절대 빼먹으면 안 된다 — 빼먹으면 이후 모든 LLM 호출이 데드락.
2. **자비스·관찰·알림 경로는 건드리지 않는다**: 스트리밍 분기는 `handle_chat`의 일반 경로에만 있다. `_finalize_chat`은 그대로 두고 수정 금지.
3. **JsonUtility 제약**: 서버→클라 프레임은 flat(중첩 없음). `ChatSegment`에 필드를 더할 때 중첩 객체를 넣지 말 것.
4. **클라 `_audioSource` 공유**: 스트리밍 재생도 기존 `GameManager.AudioSource` 하나를 쓴다(립싱크가 여기에 붙어 있다). 관찰 선톡과의 경합은 `BeginStreamTurn`의 `ForceStopResponse()`가 정리한다.
5. **`ResetStreamingState(sendCancel:true)`가 `ForceStopResponse` 안에 있으므로**, 서버발 새 턴 시작(`BeginStreamTurn`)에서도 이전 턴에 cancel이 나간다 — 서버 쪽 `stream_sessions.cancel`은 활성 턴이 없으면 no-op이라 무해하다.
6. **기존 일반 채팅 테스트**: `STREAM_CHAT` 기본 True로 바뀌므로 `chat_result`를 기대하는 기존 테스트에는 플래그 False monkeypatch가 필요하다 (Task 5 Step 6).
