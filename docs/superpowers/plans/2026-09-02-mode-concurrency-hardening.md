# 대화 모드 동시 실행 충돌 대응(A안) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버 5건(S1·S1'·S2·S3·S4·S5)·클라 8건(C1~C8)의 동시 실행 충돌을 핀포인트 수정으로 닫고, 사용자 채팅에 `req_id`를 도입해 클라 대기 회계를 테스트 가능한 POCO로 만든다.

**Architecture:** 서버는 `handle_chat` 진입 즉시 턴을 등록해 취소 창을 없애고, 새 chat 도착 시 관찰·알림(`bg_sessions`)·롤링 요약(`summary_worker`)을 양보시키며, 큐에 대기 중인 옛 chat은 세대 번호로 걸러낸다. 비스트리밍 LLM 호출에 취소 가능한 SSE 조립 경로(`cancel=`)를 추가한다. 클라는 `ChatTurnLedger`(순수 C#)로 req_id 회계·stale 판정을 하고, 말풍선 텍스트 소유 토큰과 일시 상태 텍스트로 시스템 안내·자비스 표시가 사용자 턴을 덮어쓰지 못하게 한다.

**Tech Stack:** Python 3.13 · FastAPI · asyncio/threading · pytest / Unity 6000.3.5f2 · C# · NUnit EditMode

**스펙:** `docs/superpowers/specs/2026-09-02-mode-concurrency-hardening-design.md`
**브랜치:** `feature/mode-concurrency` (Task 1에서 main 기반으로 생성)

**저장소 경로 약어**
- `SRV` = `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server`
- `CLI` = `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client`
- 서버 테스트: `cd SRV && venv/Scripts/python.exe -m pytest <경로> -q`
- Unity 배치(에디터가 프로젝트를 열고 있으면 실패, 동시 1개만):
  `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "CLI" -logFile <log> ...`
  - 컴파일만: `-quit`
  - EditMode: `-runTests -testPlatform EditMode -testResults <xml>` (**`-quit` 금지**) — 기준선: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 서드파티)만 허용
- 커밋 메시지 꼬리(모든 커밋 공통):
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
  ```

**스펙 대비 결정 2건(계획 시점):**
1. 스펙 §5-3의 `ResponseTextEnd(bool, int? expectGen)`는 시그니처를 바꾸지 않고, 안내 코루틴이 `PanelManager.TextGen`을 비교해 스스로 닫기를 건너뛰는 방식으로 구현한다(결과 동일, 호출부 30여 곳 무변경).
2. 스펙 §4-3의 `LLMCancelled`은 `Exception` 파생으로 둔다 — `memory.run_pending_summary`의 기존 `except Exception`(요약 실패 → 상태 불변·재시도)에 자연히 흡수되기 때문이다.

---

## 파일 구조

**서버 (신설)**
| 파일 | 책임 |
|---|---|
| `SRV/Core/server/summary_worker.py` | 롤링 요약 예약(2초 유예)·양보(`yield_to_chat`) — chat.py의 `_start_summary_worker`가 위임 |
| `SRV/tests/server/test_connection.py` | 재접속 레이스(S3) |
| `SRV/tests/server/test_llm_handler_cancel.py` | 취소 가능 LLM 호출 조립·중단 |
| `SRV/tests/server/test_summary_worker.py` | 유예·양보 |
| `SRV/tests/server/test_ws_notification.py` | 알림 턴 취소 |

**서버 (수정)**
| 파일 | 변경 |
|---|---|
| `Core/server/stream_session.py` | `bg_sessions` 인스턴스 추가 |
| `Core/server/connection.py` | `connect` 옛 소켓 close, `disconnect(client_id, websocket=None)` 동일성 가드 |
| `Core/ai/llm_handler.py` | `LLMCancelled`, `_call_llama_server_cancellable`, `_execute_llm_request(cancel)`, `generate_llm_response(cancel)`, `run_summary_request(cancel)` |
| `Core/server/handlers/common.py` | `ws_error(req_id)`, `send_chat_superseded`, `send_bg_superseded` |
| `Core/server/handlers/observe.py` · `notification.py` | `conn_key` 인자, `bg_sessions` 등록, 취소 시 superseded 프레임 |
| `Core/server/handlers/chat.py` | begin 선행(`turn=`), 준비 후 취소 검사, `req_id` 에코, `_run_server_tool(cancel_ev)`, 요약 워커 위임 |
| `Core/server/ws_loop.py` | `ConnInfo` 클래스(`chat_gen`), 리더 chat 분기 확장, 디스패처 세대 검사, `disconnect(…, websocket)` |
| `tests/server/test_ws_loop.py` | `disconnect` 몽키패치 시그니처 갱신 |
| `tests/server/test_ws_loop_cancel.py` · `test_ws_chat_stream.py` · `test_ws_chat_jarvis_stream.py` · `test_ws_observe.py` · `test_stream_session.py` | 신규 케이스 |

**클라이언트 (신설)**
| 파일 | 책임 |
|---|---|
| `CLI/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs` (+.meta) | req_id 회계·Accept/Promote/Stale 판정 (순수 C#) |
| `CLI/Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs` (+.meta) | 위 테스트 |

**클라이언트 (수정)**
| 파일 | 변경 |
|---|---|
| `Server/Protocol/WsOpParser.cs` | `QuickReqId` |
| `Server/ServerStatus.cs` | `ChatSegment`·`ChatEnd`·`ChatPayload`에 `req_id` |
| `GUI/PanelManager.cs` | `TextGen`, `ShowTransientStatus`, `ResponseTextClear`, `_transient` 교체 규칙 |
| `Live2D/ActionManager.cs` | 안내 3종 게이트 + 토큰 비교 닫기 |
| `Server/ServerClient.Streaming.cs` | `_ledger` 도입, `_streamTurnId`·`_pendingChats` 제거, 첫 세그먼트 전 cancel |
| `Server/ServerClient.cs` | 전송 게이트 확장, `_isWaitingForChatResult` 속성화, 업로드 코루틴 추적, `IsSpeakingOrWaiting` |
| `Server/ServerClient.Protocol.cs` | `error`/`chat_result`의 회계 → ledger |
| `Server/ServerClient.Transport.cs` | 끊김 시 `HardReset`, `SendJson` 직렬 큐 |
| `Server/ServerClient.Jarvis.cs` | `OnToolRunning` 일시 상태 표시 |
| `JarvisHost/JarvisHost.cs` | confirm 질문 일시 상태, 마이크 부활을 오디오 종료 후로 |
| `Server/SettingController.cs` | 닫기 3곳 `ResponseTextEnd(true)` → 발화 중 보존·`false` |
| `Tests/EditMode/Server/WsOpParserTests.cs` | `QuickReqId` 케이스 |

---

## Part 1 — 서버

### Task 1: 브랜치 생성

- [ ] **Step 1: main에서 브랜치 생성**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI" && git checkout -b feature/mode-concurrency main && git status --short | head
```
Expected: `Switched to a new branch 'feature/mode-concurrency'`, 변경 없음(`error.png` 미추적 파일만).

### Task 2: `bg_sessions` 레지스트리

**Files:**
- Modify: `SRV/Core/server/stream_session.py` (파일 끝)
- Test: `SRV/tests/server/test_stream_session.py`

- [ ] **Step 1: 실패 테스트 추가** — `test_stream_session.py` 끝에:

```python
def test_bg_sessions_is_separate_registry():
    """관찰·알림 턴 레지스트리는 채팅 턴 레지스트리와 독립이다 — chat 취소가 관찰을 건드리지 않고 그 역도 성립."""
    from Core.server.stream_session import bg_sessions, stream_sessions
    assert bg_sessions is not stream_sessions
    _, chat_ev = stream_sessions.begin("k1")
    _, bg_ev = bg_sessions.begin("k1")
    assert bg_sessions.cancel("k1") is True and bg_ev.is_set() and not chat_ev.is_set()
    stream_sessions.cancel("k1")
```

- [ ] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_stream_session.py -q`
Expected: 1 failed — `ImportError: cannot import name 'bg_sessions'`

- [ ] **Step 3: 구현** — `stream_session.py` 마지막 줄 `stream_sessions = _StreamSessions()` 아래에:

```python

# 관찰·알림(백그라운드 발화) 턴의 취소 레지스트리 — 연결당 최대 1개(클라 _isObservingBusy가 보장).
# 취소 주체: 새 chat 도착(ws_loop 리더 — 사용자 우선), WS 종료. chat_cancel(사용자 중단)은 건드리지 않는다.
# 스펙 2026-09-02 §4-3.
bg_sessions = _StreamSessions()
```

- [ ] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_stream_session.py -q`
Expected: 6 passed

- [ ] **Step 5: 커밋**

```bash
cd SRV && git add Core/server/stream_session.py tests/server/test_stream_session.py && git commit -q -F - <<'EOF'
feat(server): bg_sessions — 관찰·알림 턴 취소 레지스트리 분리

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
EOF
```

### Task 3: 재접속 레이스 (S3)

**Files:**
- Modify: `SRV/Core/server/connection.py:26-42`
- Create: `SRV/tests/server/test_connection.py`

- [ ] **Step 1: 실패 테스트 작성** — `tests/server/test_connection.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_connection.py
# 같은 client_id 재접속 레이스(스펙 2026-09-02 §4-5) — 옛 소켓 close, 뒤늦은 옛 disconnect가 새 등록을 지우지 않음.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from Core.server.connection import ConnectionManager, client_states


class FakeWS:
    def __init__(self):
        self.closed = False
        self.sent = []

    async def accept(self):
        pass

    async def send_json(self, obj):
        self.sent.append(obj)

    async def close(self, code=1000):
        self.closed = True


def test_reconnect_closes_old_socket_and_keeps_client_state():
    m = ConnectionManager()
    client_states.clear()
    old, new = FakeWS(), FakeWS()
    asyncio.run(m.connect(old, "c1"))
    client_states["c1"] = {"memo": "기존 관찰 메모"}
    asyncio.run(m.connect(new, "c1"))
    assert old.closed is True
    assert m.active["c1"] is new
    assert client_states["c1"]["memo"] == "기존 관찰 메모"     # 같은 클라의 재접속 — 메모를 잇는다
    client_states.clear()


def test_stale_disconnect_does_not_remove_new_connection():
    m = ConnectionManager()
    client_states.clear()
    old, new = FakeWS(), FakeWS()
    asyncio.run(m.connect(old, "c1"))
    asyncio.run(m.connect(new, "c1"))
    client_states["c1"] = {"memo": "새 연결"}
    m.disconnect("c1", old)                     # 옛 run_connection의 뒤늦은 finally
    assert m.active["c1"] is new
    assert "c1" in client_states
    m.disconnect("c1", new)                     # 진짜 종료
    assert "c1" not in m.active and "c1" not in m.last_seen and "c1" not in client_states


def test_disconnect_without_socket_removes_current():
    m = ConnectionManager()
    ws = FakeWS()
    asyncio.run(m.connect(ws, "c2"))
    m.disconnect("c2")                          # heartbeat_tick 경로(소켓 미지정)
    assert "c2" not in m.active and "c2" not in m.last_seen
```

- [ ] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_connection.py -q`
Expected: 2 failed (`old.closed is False`, `TypeError: disconnect() takes 2 positional arguments`)

- [ ] **Step 3: 구현** — `connection.py`의 `connect`/`disconnect`를 교체:

```python
    async def connect(self, websocket: WebSocket, client_id: str):
        await websocket.accept()
        old = self.active.get(client_id)
        if old is not None and old is not websocket:
            # 같은 client_id 재접속(순단·앱 재시작) — 옛 소켓을 먼저 닫아 두 연결이 겹치지 않게 한다.
            # client_states(관찰 메모)는 같은 클라의 것이므로 지우지 않고 잇는다. 스펙 2026-09-02 §4-5.
            try:
                await old.close()
            except Exception:
                pass
            logger.info(f"[WS] duplicate client_id — old socket closed: {client_id}")
        self.active[client_id] = websocket
        self.last_seen[client_id] = time.time()
        logger.info(f"[WS] connected: {client_id}")
        try:
            await websocket.send_json({"op": "hello", "client_id": client_id})
        except Exception:
            pass

    def disconnect(self, client_id: str, websocket: WebSocket = None):
        """등록 해제. websocket을 넘기면 **그 소켓이 현재 등록분일 때만** 지운다 — 재접속으로
        새 소켓이 이미 등록된 뒤 옛 run_connection의 finally가 새 등록을 지우는 레이스 방어."""
        cur = self.active.get(client_id)
        if cur is None:
            return
        if websocket is not None and cur is not websocket:
            logger.info(f"[WS] stale disconnect ignored: {client_id}")
            return
        del self.active[client_id]
        self.last_seen.pop(client_id, None)
        logger.info(f"[WS] disconnected: {client_id}")
        client_states.pop(client_id, None)
```

- [ ] **Step 4: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_connection.py -q`
Expected: 3 passed

- [ ] **Step 5: 커밋**

```bash
cd SRV && git add Core/server/connection.py tests/server/test_connection.py && git commit -q -F - <<'EOF'
fix(server): 같은 client_id 재접속 레이스 — 옛 소켓 close·disconnect 소켓 동일성 가드 (S3)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
EOF
```

### Task 4: 취소 가능한 비스트리밍 LLM 호출

**Files:**
- Modify: `SRV/Core/ai/llm_handler.py` (`_call_llama_server` 아래에 신설 함수, `_execute_llm_request`, `generate_llm_response`, `run_summary_request`)
- Create: `SRV/tests/server/test_llm_handler_cancel.py`

- [ ] **Step 1: 실패 테스트 작성** — `tests/server/test_llm_handler_cancel.py`:

```python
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
```

- [ ] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_llm_handler_cancel.py -q`
Expected: 6 failed/errors (`AttributeError: ... has no attribute '_call_llama_server_cancellable'` / `LLMCancelled`)

- [ ] **Step 3: 구현 — 예외·조립 함수** — `llm_handler.py`의 `_call_llama_server` 함수 바로 아래에 추가:

```python
class LLMCancelled(Exception):
    """cancel 이벤트로 중단된 LLM 호출 — 호출자는 결과 없이 조용히 끝낸다(관찰·알림·요약). 스펙 2026-09-02 §4-3."""


def _call_llama_server_cancellable(payload: dict, cancel) -> dict:
    """비스트리밍 요청을 stream:true로 받아 같은 응답 모양({"choices":[{"message":…}]})으로 조립한다.

    조각 경계마다 cancel(threading.Event 호환 — is_set())을 보고, 세트되면 SSE 제너레이터를 닫아
    (with requests.post 블록 종료 → 연결 close → llama-server가 슬롯을 회수) LLMCancelled을 던진다.
    관찰·알림·요약처럼 '사용자 chat에 양보'해야 하는 백그라운드 호출 전용 — 채팅 스트리밍은 자기
    제너레이터(generate_chat_response_stream / stream_jarvis_turn)를 쓴다.
    """
    payload = dict(payload)
    payload["stream"] = True
    assembler = _ToolCallAssembler()
    parts = []
    gen = _stream_llm_sse_deltas(payload)
    try:
        for delta in gen:
            if cancel.is_set():
                raise LLMCancelled()
            if delta.get("tool_calls"):
                assembler.feed(delta["tool_calls"])
            piece = delta.get("content") or ""
            if piece:
                parts.append(piece)
    finally:
        gen.close()
    message = {"role": "assistant", "content": "".join(parts)}
    tool_calls = assembler.result()
    if tool_calls:
        message["tool_calls"] = tool_calls
    return {"choices": [{"message": message, "finish_reason": "stop"}]}
```

- [ ] **Step 4: 구현 — `_execute_llm_request`** — 시그니처 끝에 `cancel=None` 추가, 락 블록 교체:

```python
def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, json_schema: Optional[dict] = None, temperature: Optional[float] = None, id_slot: int = SLOT_CHAT, tools: Optional[list] = None, raw_message: bool = False, extra_prompt_tokens: int = 0, jarvis_turn: bool = False, use_lora: bool = False, max_response_tokens: Optional[int] = None, cancel=None):
```
기존
```python
    try:
        with model_lock:
            response = _call_llama_server(payload)
```
변경
```python
    try:
        with model_lock:
            if cancel is not None and cancel.is_set():
                raise LLMCancelled()          # 락 대기 중 취소됨 — 요청을 보내지 않는다
            response = (_call_llama_server_cancellable(payload, cancel) if cancel is not None
                        else _call_llama_server(payload))
```

- [ ] **Step 5: 구현 — `generate_llm_response`** — 시그니처 끝에 `cancel=None` 추가하고 OBSERVE·NOTIFICATION 분기의 `_execute_llm_request(...)` 호출에 `cancel=cancel` 인자를 추가:

```python
def generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths: Optional[List[str]] = None, use_think: bool = False, summary: str = "", cancel=None):

    # 🟢 [1] 관찰 모드: 페르소나 단일 호출 + grammar 강제 JSON
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input, recent_conversation)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    json_schema=OBSERVE_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE, cancel=cancel)
    ...
    elif inputType == InputTypeValue.NOTIFICATION:
        messages = _build_notification_messages(user_input, emotion)
        print("🔔 알림 반응 처리 (웹 검색 스킵 적용됨)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC,
                                    max_response_tokens=server_config.LLM.NOTIFY_MAX_TOKENS,
                                    cancel=cancel)
```
(CHAT 분기는 그대로.)

- [ ] **Step 6: 구현 — `run_summary_request`**

```python
def run_summary_request(messages, max_tokens: int, cancel=None) -> str:
    """롤링 요약 전용 LLM 호출. 페르소나 억제를 위해 think 끔 + 낮은 temperature.
    cancel(요약 워커의 양보 이벤트)이 세트되면 LLMCancelled — 사용자 chat이 락을 기다리게 하지 않는다."""
    payload = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_tokens": int(max_tokens),
        "temperature": 0.2,
        "chat_template_kwargs": {"enable_thinking": False},
        "stop": LLM_STOP_TOKENS,
        "id_slot": SLOT_SUMMARY,
    }
    with model_lock:
        if cancel is not None and cancel.is_set():
            raise LLMCancelled()
        response = (_call_llama_server_cancellable(payload, cancel) if cancel is not None
                    else _call_llama_server(payload))
    content = (response["choices"][0]["message"].get("content") or "").strip()
    return _strip_reasoning_tags(content)
```

- [ ] **Step 7: 통과 확인 + 기존 llm 테스트 회귀**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_llm_handler_cancel.py tests/ai -q`
Expected: 신규 6 passed, `tests/ai` 기존 전부 passed

- [ ] **Step 8: 커밋**

```bash
cd SRV && git add Core/ai/llm_handler.py tests/server/test_llm_handler_cancel.py && git commit -q -F - <<'EOF'
feat(server/llm): 취소 가능 비스트리밍 호출 — LLMCancelled·SSE 조립(cancel=) — 관찰·알림·요약이 사용자 chat에 양보

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
EOF
```

### Task 5: 요약 워커 양보 (S4)

**Files:**
- Create: `SRV/Core/server/summary_worker.py`
- Create: `SRV/tests/server/test_summary_worker.py`
- Modify: `SRV/Core/server/handlers/chat.py` (`_start_summary_worker`, import)

- [ ] **Step 1: 실패 테스트 작성** — `tests/server/test_summary_worker.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_summary_worker.py
# 롤링 요약 워커(스펙 2026-09-02 §4-4) — 2초 유예 뒤 실행, chat 도착 시 양보(유예 중 취소·진행 중 cancel).
# ──────────────────────────────────────────────────────────────────────────────
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.summary_worker as sw


@pytest.fixture
def fast(monkeypatch):
    monkeypatch.setattr(sw, "SUMMARY_GRACE_SEC", 0.05)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(sw, "DatabaseManager", lambda: SimpleNamespace(close=lambda: None))
    calls = []
    done = threading.Event()

    def fake_run(db, tok, llm_call):
        calls.append(llm_call)
        done.set()
        return True

    monkeypatch.setattr(sw.memory, "run_pending_summary", fake_run)
    yield SimpleNamespace(calls=calls, done=done)
    sw.yield_to_chat()      # 잔여 타이머 정리


def test_runs_after_grace_with_cancel_bound(fast):
    sw.schedule()
    assert fast.done.wait(1.0)
    llm_call = fast.calls[0]
    assert llm_call.func is sw.llm_handler.run_summary_request
    assert llm_call.keywords["cancel"] is sw._yield


def test_yield_during_grace_skips_run(fast):
    sw.schedule()
    sw.yield_to_chat()
    assert not fast.done.wait(0.3)
    assert fast.calls == []


def test_yield_while_running_sets_cancel(fast, monkeypatch):
    seen = {}

    def fake_run(db, tok, llm_call):
        sw.yield_to_chat()                                  # 요약 LLM 도중 chat 도착
        seen["set"] = llm_call.keywords["cancel"].is_set()
        fast.done.set()

    monkeypatch.setattr(sw.memory, "run_pending_summary", fake_run)
    sw.schedule()
    assert fast.done.wait(1.0)
    assert seen["set"] is True


def test_reschedule_clears_previous_yield(fast):
    sw.yield_to_chat()          # 이전 턴에서 양보한 상태
    sw.schedule()               # 새 턴 종료 — 새 유예 창
    assert fast.done.wait(1.0)


def test_disabled_does_nothing(fast, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    sw.schedule()
    assert not fast.done.wait(0.2)
```

- [ ] **Step 2: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_summary_worker.py -q`
Expected: `ModuleNotFoundError: No module named 'Core.server.summary_worker'`

- [ ] **Step 3: 구현** — `Core/server/summary_worker.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/summary_worker.py
# 롤링 요약 백그라운드 워커 — 턴 종료 후 짧은 유예를 두고 시작하고, 어느 연결에서든 새 chat이
# 도착하면 양보한다(유예 중이면 시작 취소, 진행 중이면 LLM 스트림 취소). 요약은 상태가 갱신되지
# 않으면 다음 턴 종료에 자연 재시도되므로(memory.run_pending_summary) 건너뛰어도 잃는 것이 없다.
# 배경: 요약 스레드가 model_lock을 잡은 채 도는 동안 다음 턴 첫 소리가 그만큼 늦었다(스펙 2026-09-02 S4).
# ──────────────────────────────────────────────────────────────────────────────
import functools
import logging
import threading

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager

logger = logging.getLogger("server.summary")

SUMMARY_GRACE_SEC = 2.0     # 턴 종료 → 요약 시작까지 유예. 연속 전송(다음 메시지)이 이 안에 오면 시작하지 않는다.

_yield = threading.Event()  # 세트 = 사용자 chat이 우선 — 진행 중 요약 LLM은 조각 경계에서 중단된다
_lock = threading.Lock()
_timer = None               # threading.Timer (유예 중) — None이면 예약 없음


def schedule() -> None:
    """턴 종료 시 호출 — SUMMARY_GRACE_SEC 뒤 요약을 시작하는 데몬 타이머를 (재)예약한다."""
    global _timer
    if not server_config.LLM.MEMORY_SUMMARY_ENABLE:
        return
    with _lock:
        if _timer is not None:
            _timer.cancel()
        _yield.clear()                      # 새 유예 창 — 이전 턴의 양보 표시는 소멸
        _timer = threading.Timer(SUMMARY_GRACE_SEC, _run)
        _timer.daemon = True
        _timer.start()


def yield_to_chat() -> None:
    """리더의 chat 분기에서 호출 — 유예 중이면 시작을 취소하고, 진행 중이면 LLM에 취소를 전한다."""
    global _timer
    with _lock:
        if _timer is not None:
            _timer.cancel()
            _timer = None
        _yield.set()


def _run() -> None:
    global _timer
    with _lock:
        _timer = None
    if _yield.is_set():
        return
    db = DatabaseManager()
    try:
        memory.run_pending_summary(
            db, llm_handler.GLOBAL_TOKENIZER,
            functools.partial(llm_handler.run_summary_request, cancel=_yield))
    except Exception as e:
        logger.warning(f"⚠️ 롤링 요약 워커 실패(다음 턴에 재시도): {e}")
    finally:
        db.close()
```

- [ ] **Step 4: chat.py 위임** — import 블록에 `import Core.server.summary_worker as summary_worker` 추가(`from Core.server.stream_session import stream_sessions` 윗줄), `_start_summary_worker`를 교체:

```python
def _start_summary_worker():
    """턴 종료 — 롤링 요약을 예약한다(2초 유예·chat 도착 시 양보, summary_worker 참조)."""
    summary_worker.schedule()
```

- [ ] **Step 5: 통과 확인 + 채팅 테스트 회귀**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_summary_worker.py tests/server/test_ws_chat_stream.py tests/server/test_ws_chat_jarvis_stream.py -q`
Expected: 전부 passed

- [ ] **Step 6: 커밋**

```bash
cd SRV && git add Core/server/summary_worker.py tests/server/test_summary_worker.py Core/server/handlers/chat.py && git commit -q -F - <<'MSG'
feat(server): 롤링 요약 워커 — 2초 유예·chat 도착 시 양보(summary_worker) (S4)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 6: 관찰·알림 턴 취소 (S2)

**Files:**
- Modify: `SRV/Core/server/handlers/common.py` (`send_bg_superseded` 추가)
- Modify: `SRV/Core/server/handlers/observe.py`
- Modify: `SRV/Core/server/handlers/notification.py`
- Test: `SRV/tests/server/test_ws_observe.py` (추가), Create: `SRV/tests/server/test_ws_notification.py`

- [ ] **Step 1: 실패 테스트 — 관찰** — `test_ws_observe.py` 상단 import에 `from Core.server.stream_session import bg_sessions` 추가, 파일 끝에:

```python
def test_cancelled_llm_sends_superseded_and_keeps_state(observe_env, monkeypatch):
    """LLM 도중 chat 도착(LLMCancelled) — TTS·발화·로그 없이 superseded 프레임, 관찰 상태 불변."""
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(handlers.observe, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    logged = []

    async def fake_log(*a, **k):
        logged.append(a)

    monkeypatch.setattr(handlers.observe, "record_log", fake_log)

    def fake_llm(**kw):
        assert kw["cancel"] is not None
        raise handlers.observe.LLMCancelled()

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)
    handlers.client_states["c1"] = _fresh_state(memo="기존 메모")

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}, conn_key="c1:k"))

    assert len(ws.sent) == 1
    assert ws.sent[0]["op"] == "observe_result"
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "superseded"
    state = handlers.client_states["c1"]
    assert state["memo"] == "기존 메모" and state["last_hash"] is None
    assert list(state["recent_utterances"]) == [] and state["is_processing"] is False
    assert tts == [] and logged == []
    assert not os.path.exists(observe_env.image_path)


def test_cancel_after_llm_skips_tts_and_speech(observe_env, monkeypatch):
    """LLM은 끝났지만 그 사이 chat이 도착(cancel 세트) — 결과를 쓰지 않고 superseded."""
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(handlers.observe, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")

    def fake_llm(**kw):
        kw["cancel"].set()          # bg_sessions.cancel이 LLM 도중 불린 것과 같다
        return json.dumps({"observation": "새 관찰", "speak": True, "utterance": "말할래요"})

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)
    handlers.client_states["c1"] = _fresh_state(memo="기존 메모")

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}, conn_key="c1:k"))

    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "superseded"
    assert handlers.client_states["c1"]["memo"] == "기존 메모"
    assert list(handlers.client_states["c1"]["recent_utterances"]) == []
    assert tts == []


def test_bg_session_registered_during_llm_and_released_after(observe_env, monkeypatch):
    seen = {}

    def fake_llm(**kw):
        seen["active"] = bg_sessions.cancel("c1:k")     # 진행 중 등록돼 있어야 True — 그리고 이 호출로 취소됨
        raise handlers.observe.LLMCancelled()

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)
    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}, conn_key="c1:k"))
    assert seen["active"] is True
    assert bg_sessions.cancel("c1:k") is False          # finally의 end로 정리됨


def test_without_conn_key_still_works(observe_env, monkeypatch):
    """conn_key 없이(구 호출부·단위 테스트) 불러도 레지스트리 없이 정상 동작."""
    monkeypatch.setattr(handlers.observe, "generate_llm_response",
                        lambda **kw: json.dumps({"observation": "o", "speak": False, "utterance": ""}))
    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "Model decision"
```

- [ ] **Step 2: 실패 테스트 — 알림** — `tests/server/test_ws_notification.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_notification.py
# 알림 턴 취소(스펙 2026-09-02 §4-3) — chat 도착 시 TTS·로그 없이 superseded 프레임.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers as handlers
from Core.server.stream_session import bg_sessions


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    tts = []
    monkeypatch.setattr(handlers.notification, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    monkeypatch.setattr(handlers.notification, "store_wav", lambda b, h: ("n.wav", "http://x/n.wav"))
    monkeypatch.setattr(handlers.notification, "analyze_emotion", lambda t: "Neutral")
    logged = []

    async def fake_log(*a, **k):
        logged.append(a)

    monkeypatch.setattr(handlers.notification, "record_log", fake_log)
    return SimpleNamespace(tts=tts, logged=logged)


def test_cancelled_llm_sends_superseded(env, monkeypatch):
    def fake_llm(**kw):
        assert kw["cancel"] is not None
        raise handlers.notification.LLMCancelled()

    monkeypatch.setattr(handlers.notification, "generate_llm_response", fake_llm)
    ws = FakeWebSocket()
    asyncio.run(handlers.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}, conn_key="c1:k"))
    assert ws.sent == [{"op": "notification_result", "should_speak": False, "llm_response": None,
                        "reason": "superseded", "emotion": "Neutral",
                        "audio_filename": None, "audio_url": None}]
    assert env.tts == [] and env.logged == []
    assert bg_sessions.cancel("c1:k") is False


def test_cancel_after_llm_skips_tts(env, monkeypatch):
    def fake_llm(**kw):
        kw["cancel"].set()
        return "새 메시지네요!"

    monkeypatch.setattr(handlers.notification, "generate_llm_response", fake_llm)
    ws = FakeWebSocket()
    asyncio.run(handlers.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}, conn_key="c1:k"))
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "superseded"
    assert env.tts == [] and env.logged == []


def test_normal_path_speaks(env, monkeypatch):
    monkeypatch.setattr(handlers.notification, "generate_llm_response", lambda **kw: "새 메시지네요!")
    ws = FakeWebSocket()
    asyncio.run(handlers.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}, conn_key="c1:k"))
    assert ws.sent[0]["should_speak"] is True and ws.sent[0]["audio_filename"] == "n.wav"
    assert env.tts == ["새 메시지네요!"] and len(env.logged) == 1
```

- [ ] **Step 3: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py tests/server/test_ws_notification.py -q`
Expected: 신규 7건 failed (`TypeError: ... unexpected keyword argument 'conn_key'` / `AttributeError: LLMCancelled`)

- [ ] **Step 4: 구현 — common.py 헬퍼** — `ws_error` 아래에 추가:

```python
async def send_bg_superseded(ws: WebSocket, op: str):
    """관찰·알림 턴이 사용자 chat에 양보해 끝났음을 알린다(스펙 2026-09-02 §3) —
    클라는 이 프레임으로 _isObservingBusy를 풀고, should_speak=False라 아무것도 재생하지 않는다."""
    try:
        await ws.send_json({"op": op, "should_speak": False, "llm_response": None,
                            "reason": "superseded", "emotion": "Neutral",
                            "audio_filename": None, "audio_url": None})
    except Exception:
        pass
```

- [ ] **Step 5: 구현 — observe.py**

import 변경:
```python
import threading
...
from Core.ai.llm_handler import generate_llm_response, InputTypeValue, LLMCancelled
...
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded
from Core.server.stream_session import bg_sessions
```
시그니처:
```python
async def handle_observe(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
```
`state["is_processing"] = True` 바로 뒤(기존 `try:` 앞)에:
```python
    state["is_processing"] = True
    # 사용자 chat이 도착하면 리더가 bg_sessions.cancel로 이 턴을 끊는다(스펙 §4-3).
    # conn_key가 없으면(구 호출부·단위 테스트) 레지스트리 없이 로컬 이벤트만 쓴다.
    bg_turn = None
    cancel_ev = threading.Event()
    if conn_key:
        bg_turn, cancel_ev = bg_sessions.begin(conn_key)
    try:
```
`run_observe` 내부 `generate_llm_response(...)` 호출에 `cancel=cancel_ev,` 추가. LLM 호출 블록을 교체:
```python
        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=30.0)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        if cancel_ev.is_set():
            # LLM은 끝났지만 그 사이 chat이 도착했다 — 결과를 쓰지 않는다(last_hash·memo도 갱신하지 않음)
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 결과 폐기")
            await send_bg_superseded(websocket, "observe_result")
            return
```
`finally` 맨 앞에 추가:
```python
    finally:
        if bg_turn is not None:
            bg_sessions.end(conn_key, bg_turn)
        # (기존 프레임 삭제·is_processing 해제 그대로)
```

- [ ] **Step 6: 구현 — notification.py**

import 변경:
```python
import threading
...
from Core.ai.llm_handler import generate_llm_response, InputTypeValue, LLMCancelled
...
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded
from Core.server.stream_session import bg_sessions
```
시그니처 `async def handle_notification(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):`.
기존 `process_notification` 함수와 `try:` 블록 앞부분을 다음으로 교체(`prompt` 조립까지는 그대로):

```python
    bg_turn = None
    cancel_ev = threading.Event()
    if conn_key:
        bg_turn, cancel_ev = bg_sessions.begin(conn_key)

    def run_llm():
        llm_out = generate_llm_response(
            user_input=prompt,
            recent_conversation=[],
            inputType=InputTypeValue.NOTIFICATION,
            emotion="Neutral",
            image_paths=valid_paths,
            cancel=cancel_ev,
        )
        # 앞뒤 따옴표 및 Lucia: 같은 태그 제거
        return llm_out.replace('"', '').replace("Lucia:", "").strip()

    def process_tts(message):
        tts_text = re.sub(r'[^\u0000-\uFFFF]', '', message)
        emo_out = analyze_emotion(message)
        wav_bytes = None
        if server_config.TTS.TTS_MODE != 0 and message:
            wav_bytes = text_to_speech(tts_text, emo_out)
        return emo_out, wav_bytes

    try:
        try:
            message = await asyncio.to_thread(run_llm)
        except LLMCancelled:
            logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — LLM 중단")
            await send_bg_superseded(websocket, "notification_result")
            return
        if cancel_ev.is_set():
            logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — 결과 폐기")
            await send_bg_superseded(websocket, "notification_result")
            return
        emo_out, wav_bytes = await asyncio.to_thread(process_tts, message)

        audio_filename = None
        audio_url = None
        # (이하 store_wav → send_json(notification_result) → record_log 기존 그대로)
```
`finally`에 `if bg_turn is not None: bg_sessions.end(conn_key, bg_turn)` 추가(기존 `cleanup_temp_images(valid_paths)` 위).

- [ ] **Step 7: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py tests/server/test_ws_notification.py tests/server/test_server_logging.py -q`
Expected: 전부 passed

- [ ] **Step 8: 커밋**

```bash
cd SRV && git add Core/server/handlers/common.py Core/server/handlers/observe.py Core/server/handlers/notification.py tests/server/test_ws_observe.py tests/server/test_ws_notification.py && git commit -q -F - <<'MSG'
feat(server): 관찰·알림 턴이 사용자 chat에 양보 — bg_sessions 등록·LLM 취소·superseded 프레임 (S2)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 7: chat.py — begin 선행·req_id 에코·서버 도구 취소 (S1·S5)

**Files:**
- Modify: `SRV/Core/server/handlers/common.py` (`ws_error` 확장, `send_chat_superseded` 추가)
- Modify: `SRV/Core/server/handlers/chat.py` (`handle_chat`, `_SegmentEmitter`, `_handle_chat_streaming`, `_run_jarvis_chat_streaming`, `_run_server_tool`, `_dispatch_tool_batch` 호출부)
- Test: `SRV/tests/server/test_ws_chat_stream.py`, `SRV/tests/server/test_ws_chat_jarvis_stream.py`

- [ ] **Step 1: 실패 테스트 — 일반 채팅 경로** — `test_ws_chat_stream.py` 끝에:

```python
def test_req_id_echoed_on_segments_and_end(env):
    env.pieces.extend(["하나. ", "둘."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "req_id": "r-1"})
    assert all(s["req_id"] == "r-1" for s in ws.frames("chat_segment"))
    assert ws.frames("chat_end")[0]["req_id"] == "r-1"


def test_req_id_echoed_on_early_error(env):
    env.pieces.append(RuntimeError("early boom"))
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "req_id": "r-2"})
    assert ws.frames("error")[0]["req_id"] == "r-2"


def test_missing_req_id_sends_empty_string(env):
    env.pieces.extend(["하나."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert ws.frames("chat_segment")[0]["req_id"] == ""
    assert ws.frames("chat_end")[0]["req_id"] == ""


def test_cancel_during_context_fetch_skips_llm(env, monkeypatch):
    """스펙 §4-2 — 컨텍스트 준비 중 취소되면 LLM을 태우지 않고 superseded 종결 프레임만 낸다."""
    def fetch_and_cancel(db, tok, ctx):
        # 준비 단계(DB·RAG) 도중 chat_cancel/새 chat이 도착한 것과 같다 — 턴이 이미 등록돼 있어야 잡힌다
        assert stream_sessions.cancel("c1") is True
        return ([], "")

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fetch_and_cancel)
    env.pieces.extend(["나오면 안 되는 문장."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "req_id": "r-3"})
    assert not ws.frames("chat_segment")
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 0 and end["error"] == "superseded" and end["req_id"] == "r-3"
    assert not env.logged
```

- [ ] **Step 2: 실패 테스트 — 자비스/웹 도구 경로** — `test_ws_chat_jarvis_stream.py` 끝에:

```python
def test_req_id_echoed_on_jarvis_turn(env):
    env.turns.append([("content", "안녕! "), ("message", _msg("안녕!"))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "jarvis": _jarvis(), "req_id": "r-7"})
    assert ws.frames("chat_segment")[0]["req_id"] == "r-7"
    assert ws.frames("chat_end")[0]["req_id"] == "r-7"


def test_cancel_during_prepare_skips_llm_jarvis(env, monkeypatch):
    """스펙 §4-2 — 도구 컨텍스트 준비 중 취소 → LLM 스크립트 미소비, superseded 프레임."""
    def fetch_and_cancel(db, tok, ctx):
        assert stream_sessions.cancel("c1") is True
        return ([], "")

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fetch_and_cancel)
    env.turns.append([("content", "나오면 안 됨. "), ("message", _msg("나오면 안 됨."))])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "jarvis": _jarvis(), "req_id": "r-9"})
    assert not ws.frames("chat_segment")
    end = ws.frames("chat_end")[0]
    assert end["segments"] == 0 and end["error"] == "superseded" and end["req_id"] == "r-9"
    assert env.turns                     # LLM 스크립트가 소비되지 않았다
    assert not env.logged


def test_preempted_superseded_frame_carries_req_id(env):
    env.turns.append([("message", _msg("", [("launch_app", {"name_or_path": "메모장"})]))])
    ws = FakeWebSocket()

    async def preempt():
        await ws.next_request()
        tool_waiter.preempt("c1")

    _run(ws, {"text": "메모장 열어줘", "jarvis": _jarvis(), "req_id": "r-10"}, during=preempt)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "superseded" and end["req_id"] == "r-10"


def test_server_tool_returns_cancelled_promptly(monkeypatch):
    """스펙 §4-2 S5 — 실행 중인 서버 도구는 cancel_ev 세트 후 폴링 주기 안에 cancelled로 돌아온다."""
    gate = threading.Event()
    monkeypatch.setattr(chat.jarvis_tools, "category_allowed", lambda name, j: True)
    monkeypatch.setattr(chat, "_execute_server_tool",
                        lambda n, a, c: (gate.wait(5), (True, "late"))[1])
    monkeypatch.setattr(chat, "_SERVER_TOOL_POLL_SEC", 0.02)
    ws = FakeWebSocket()
    cancel = threading.Event()
    call = SimpleNamespace(name="web_search", args={"query": "x"})

    async def go():
        task = asyncio.create_task(chat._run_server_tool(ws, call, {}, 5.0, {}, cancel_ev=cancel))
        await asyncio.sleep(0.05)
        cancel.set()
        t0 = asyncio.get_running_loop().time()
        res = await task
        assert res == {"ok": False, "error": "cancelled"}
        assert asyncio.get_running_loop().time() - t0 < 0.5
        gate.set()                      # 워커 스레드를 풀어 asyncio.run의 executor 종료가 막히지 않게

    asyncio.run(go())
    assert ws.frames("status") and ws.frames("status")[0]["stage"] == "tool_running"


def test_server_tool_normal_and_timeout(monkeypatch):
    monkeypatch.setattr(chat.jarvis_tools, "category_allowed", lambda name, j: True)
    monkeypatch.setattr(chat, "_SERVER_TOOL_POLL_SEC", 0.02)
    call = SimpleNamespace(name="web_search", args={"query": "x"})

    monkeypatch.setattr(chat, "_execute_server_tool", lambda n, a, c: (True, "결과"))
    assert asyncio.run(chat._run_server_tool(FakeWebSocket(), call, {}, 1.0, {})) == {"ok": True, "output": "결과"}

    monkeypatch.setattr(chat, "_execute_server_tool", lambda n, a, c: (False, "fetch_failed"))
    assert asyncio.run(chat._run_server_tool(FakeWebSocket(), call, {}, 1.0, {})) == {"ok": False, "error": "fetch_failed"}

    gate = threading.Event()
    monkeypatch.setattr(chat, "_execute_server_tool", lambda n, a, c: (gate.wait(5), (True, "late"))[1])

    async def slow():
        res = await chat._run_server_tool(FakeWebSocket(), call, {}, 0.1, {})
        gate.set()
        return res

    assert asyncio.run(slow()) == {"ok": False, "error": "timeout"}
```

- [ ] **Step 3: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_chat_stream.py tests/server/test_ws_chat_jarvis_stream.py -q`
Expected: 신규 9건 failed (`KeyError: 'req_id'`, `AssertionError` on `stream_sessions.cancel("c1") is True`, `TypeError: unexpected keyword argument 'cancel_ev'`)

- [ ] **Step 4: 구현 — common.py**

`ws_error`를 교체하고 `send_chat_superseded`를 추가:
```python
async def ws_error(ws: WebSocket, message: str, code: int = 500, req_id: str = ""):
    """무방출 오류 프레임. req_id(있으면)를 에코해 클라가 어느 chat의 실패인지 알게 한다(스펙 2026-09-02 §3)."""
    frame = {"op": "error", "code": code, "message": message}
    if req_id:
        frame["req_id"] = req_id
    try:
        await ws.send_json(frame)
    except Exception:
        pass


async def send_chat_superseded(ws: WebSocket, req_id: str = "", error: str = "superseded"):
    """무방출 종결 프레임 — chat 1건 = 종결 프레임 1건 회계(스트리밍 스펙 §4)를 지킨다.
    선점(superseded)·취소(cancelled)·정상 무방출("")에 공통."""
    try:
        await ws.send_json({"op": "chat_end", "turn_id": "", "llm_response": "", "emotion": "",
                            "segments": 0, "error": error, "req_id": req_id})
    except Exception:
        pass
```

- [ ] **Step 5: 구현 — chat.py import·상수**

import 줄 변경: `from Core.server.handlers.common import cleanup_temp_images, record_log, ws_error, send_chat_superseded`
`_TOOL_RUNNING_HEARTBEAT_SEC` 아래에:
```python
# 서버 실행 도구(web_search·read_webpage)가 도는 동안 cancel_ev를 살피는 폴링 주기 — 선점·취소 시
# 워커 스레드는 그대로 두고(HTTP 자체 타임아웃으로 소멸) 턴만 즉시 돌아온다(스펙 2026-09-02 S5).
_SERVER_TOOL_POLL_SEC = 0.25
```

- [ ] **Step 6: 구현 — `handle_chat` 전체 교체**

```python
async def handle_chat(websocket: WebSocket, data: dict, conn_key: str = None):
    text = data.get("text", "")
    is_emotion = bool(data.get("emotion"))
    img_ids = data.get("image_ids") or []
    if data.get("image_id"): img_ids.append(data.get("image_id"))

    # 🟢 [추가] 클라이언트에서 'think' 값을 받아옵니다. (안 보내면 기본값 False로 초고속 모드)
    use_think = bool(data.get("think", False))

    if not text and not img_ids: return

    conn_key = conn_key or ""
    req_id = str(data.get("req_id") or "")        # 클라 발급 — 모든 세그먼트·종결·오류 프레임에 에코(스펙 2026-09-02 §3)
    streaming = bool(getattr(server_config.LLM, "STREAM_CHAT", False))
    # 취소 창 제거(스펙 §4-2): 컨텍스트 준비(DB·RAG 최대 6초) **전에** 턴을 등록해 그 사이 도착한
    # chat_cancel·새 chat이 이 턴을 잡을 수 있게 한다. 스트리밍 함수는 turn을 받으면 스스로 begin하지 않는다.
    turn = stream_sessions.begin(conn_key) if streaming else None
    try:
        await _handle_chat_body(websocket, data, conn_key, text, is_emotion, img_ids, use_think,
                                streaming, turn, req_id)
    finally:
        if turn is not None:
            stream_sessions.end(conn_key, turn[0])      # 정상 종료·예외 모두 — 자기 턴일 때만 지운다


async def _handle_chat_body(websocket: WebSocket, data: dict, conn_key: str, text: str,
                            is_emotion: bool, img_ids: list, use_think: bool,
                            streaming: bool, turn, req_id: str):
    # 도구 루프 분기 — 자비스 ON이면 카탈로그 전체, OFF여도(기본) 웹 도구 2개만 실어 같은 루프를 탄다
    # (스펙 2026-09-02 §2-1). CHAT_WEB_TOOLS=off면 예전 순수 대화 경로.
    jarvis = data.get("jarvis")
    jarvis_on = isinstance(jarvis, dict) and bool(jarvis.get("enabled"))
    if jarvis_on or web_tools.chat_web_tools_enabled():
        settings = jarvis if jarvis_on else {}
        web_only = not jarvis_on
        label = "Jarvis" if jarvis_on else "WebChat"
        if streaming:
            try:
                await _run_jarvis_chat_streaming(websocket, data, conn_key, text,
                                                 is_emotion, img_ids, use_think, settings,
                                                 web_only=web_only, turn=turn, req_id=req_id)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat(stream) Failed: {e}")
                await ws_error(websocket, str(e), req_id=req_id)
        else:
            try:
                await _run_jarvis_chat(websocket, data, conn_key, text, is_emotion,
                                       img_ids, use_think, settings, web_only=web_only)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat Failed (준비 단계): {e}")
                await ws_error(websocket, str(e), req_id=req_id)
        return

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        recent_logs, past_summary = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, _context_tokens()
        )
    finally:
        db.close()

    valid_paths = _existing_image_paths(img_ids)

    if streaming:
        if turn[1].is_set():
            # 준비 단계 중 선점·취소됨 — LLM을 태우지 않는다 (스펙 §4-2)
            cleanup_temp_images(valid_paths)
            await send_chat_superseded(websocket, req_id)
            return
        await websocket.send_json({"op": "status", "stage": "processing"})
        try:
            await _handle_chat_streaming(websocket, data, text, conn_key,
                                         use_think, is_emotion, valid_paths,
                                         recent_logs, past_summary, turn=turn, req_id=req_id)
        except Exception as e:
            logger.warning(f"⚠️ Chat(stream) Failed: {e}")
            await ws_error(websocket, str(e), req_id=req_id)
        finally:
            cleanup_temp_images(valid_paths)
        return

    await websocket.send_json({"op": "status", "stage": "processing"})
    try:
        llm_res = await asyncio.to_thread(
            generate_llm_response,
            user_input=text,
            recent_conversation=recent_logs,
            inputType=InputTypeValue.CHAT,
            emotion="Neutral" if is_emotion else "",
            image_paths=valid_paths,
            use_think=use_think,  # 🟢 [추가] 추출한 값을 핸들러로 넘김
            summary=past_summary
        )
        await _finalize_chat(websocket, data, text, llm_res)
    except Exception as e:
        logger.warning(f"⚠️ Chat Failed: {e}")
        await ws_error(websocket, str(e), req_id=req_id)
    finally:
        cleanup_temp_images(valid_paths)
```

- [ ] **Step 7: 구현 — `_SegmentEmitter` req_id**

```python
    def __init__(self, websocket: WebSocket, turn_id: str, cancel_ev, req_id: str = ""):
        self._websocket = websocket
        self.turn_id = turn_id
        self.req_id = req_id     # 클라 대기 회계용 에코 (스펙 2026-09-02 §3)
        ...
```
`send_json` 딕셔너리에 `"req_id": self.req_id,` 추가(`"turn_id": self.turn_id` 다음).

- [ ] **Step 8: 구현 — `_handle_chat_streaming`**

시그니처 끝에 `, turn=None, req_id: str = ""` 추가. 첫 줄 교체:
```python
    turn_id, cancel_ev = turn if turn is not None else stream_sessions.begin(conn_key)
```
`emitter = _SegmentEmitter(websocket, turn_id, cancel_ev, req_id)`. `chat_end` send_json에 `"req_id": req_id,` 추가.

- [ ] **Step 9: 구현 — `_run_jarvis_chat_streaming`**

시그니처 끝에 `, turn=None, req_id: str = ""` 추가. `ctx = await _prepare_tool_context(...)` try/except 뒤의 `turn_id, cancel_ev = stream_sessions.begin(conn_key)` 줄을 다음으로 교체:
```python
    turn_id, cancel_ev = turn if turn is not None else stream_sessions.begin(conn_key)
    if cancel_ev.is_set():
        # 준비 단계(DB·RAG) 중 선점·취소됨 — LLM·도구를 태우지 않고 무방출 종결 (스펙 §4-2)
        cleanup_temp_images(ctx.valid_paths)
        stream_sessions.end(conn_key, turn_id)
        await send_chat_superseded(websocket, req_id)
        return
    emitter = _SegmentEmitter(websocket, turn_id, cancel_ev, req_id)
```
(기존 `emitter = _SegmentEmitter(websocket, turn_id, cancel_ev)` 줄은 삭제.)
무방출 종결 블록을 헬퍼로 교체:
```python
    if not emitter.emitted:
        if stream_err is not None:
            raise stream_err                 # 무방출 오류 — 기존 경로처럼 ws_error (호출자 except)
        # 무방출 종결(선점 포함) — 기존 superseded 계약 (클라 대기 회계 1건)
        await send_chat_superseded(websocket, req_id,
                                   error="superseded" if preempted else ("cancelled" if was_cancelled else ""))
        return
```
최종 `chat_end` send_json에 `"req_id": req_id,` 추가.

- [ ] **Step 10: 구현 — `_run_server_tool` 교체 + 호출부**

```python
async def _run_server_tool(websocket: WebSocket, call, jarvis: dict, tool_timeout: float,
                           turn_cache: dict, cancel_ev=None) -> dict:
    """서버 실행 도구 1건. 클라이언트로 tool_request를 보내지 않는다(확인 팝업도 없다 —
    둘 다 읽기 전용이라 위험 그룹이 없다). 결과 모양은 클라 tool_result와 같다.
    cancel_ev가 세트되면(선점·취소) 폴링 주기 안에 cancelled로 돌아온다 — 워커 스레드는
    자체 HTTP 타임아웃으로 소멸하고 결과는 버린다(스펙 2026-09-02 S5)."""
    if not jarvis_tools.category_allowed(call.name, jarvis):
        return {"ok": False, "error": _CATEGORY_DISABLED}

    # 실행 중 표시는 클라 도구와 똑같이 흘려준다(사용자에겐 같은 '도구 실행 중').
    await websocket.send_json({"op": "status", "stage": "tool_running"})
    task = asyncio.ensure_future(
        asyncio.to_thread(_execute_server_tool, call.name, call.args, turn_cache))
    # 결과를 버리고 떠날 때 "exception was never retrieved" 경고가 남지 않게 미리 회수한다
    task.add_done_callback(lambda t: (not t.cancelled()) and t.exception())
    loop = asyncio.get_running_loop()
    deadline = loop.time() + tool_timeout
    try:
        while True:
            done, _ = await asyncio.wait({task}, timeout=_SERVER_TOOL_POLL_SEC)
            if done:
                ok, output = task.result()
                return {"ok": True, "output": output} if ok else {"ok": False, "error": output}
            if cancel_ev is not None and cancel_ev.is_set():
                return {"ok": False, "error": "cancelled"}
            if loop.time() >= deadline:
                return {"ok": False, "error": "timeout"}
    except Exception as e:
        logger.warning(f"⚠️ [JARVIS] 서버 실행 도구 실패 ({call.name}): {e}")
        return {"ok": False, "error": "fetch_failed"}
```
`_dispatch_tool_batch` 안의 호출을 `result = await _run_server_tool(websocket, call, jarvis, tool_timeout, turn_cache, cancel_ev=cancel_ev)`로 변경.

- [ ] **Step 11: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_chat_stream.py tests/server/test_ws_chat_jarvis_stream.py tests/server/test_ws_chat_jarvis.py tests/server/test_ws_chat_web_tools.py -q`
Expected: 전부 passed (기존 케이스 무변경 통과 포함)

- [ ] **Step 12: 커밋**

```bash
cd SRV && git add Core/server/handlers/common.py Core/server/handlers/chat.py tests/server/test_ws_chat_stream.py tests/server/test_ws_chat_jarvis_stream.py && git commit -q -F - <<'MSG'
feat(server/chat): 턴 등록을 handle_chat 진입으로 선행(취소 창 제거)·req_id 에코·서버 도구 취소 (S1·S5)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 8: ws_loop — 세대 번호·관찰 취소·요약 양보·재접속 정리 (S1'·S2·S3·S4 배선)

**Files:**
- Modify: `SRV/Core/server/ws_loop.py`
- Modify: `SRV/tests/server/test_ws_loop.py` (`disconnect` 몽키패치 3곳)
- Test: `SRV/tests/server/test_ws_loop_cancel.py` (추가)

- [ ] **Step 1: 실패 테스트** — `test_ws_loop_cancel.py` import에 `from Core.server.stream_session import stream_sessions, bg_sessions` (기존 줄 교체), 파일 끝에:

```python
def test_conninfo_has_mutable_chat_gen():
    conn = ws_loop.ConnInfo("cid", "cid:g")
    assert conn.client_id == "cid" and conn.waiter_key == "cid:g" and conn.chat_gen == 0


def test_new_chat_cancels_bg_session_and_yields_summary(monkeypatch):
    """스펙 §4-1 — chat 도착은 관찰·알림 턴을 취소하고 요약 워커를 양보시킨다."""
    conn = ws_loop.ConnInfo("cid", "cid:t6")
    _, bg_ev = bg_sessions.begin(conn.waiter_key)
    yielded = []
    monkeypatch.setattr(ws_loop.summary_worker, "yield_to_chat", lambda: yielded.append(1))
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "q"}})])
    q = asyncio.Queue()
    asyncio.run(ws_loop._reader(ws, conn, q))
    assert bg_ev.is_set() and yielded == [1]
    assert conn.chat_gen == 1


def test_chat_cancel_does_not_touch_bg_session():
    """사용자 중단(chat_cancel)은 관찰·알림 턴을 건드리지 않는다."""
    conn = ws_loop.ConnInfo("cid", "cid:t7")
    _, bg_ev = bg_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {}})])
    asyncio.run(ws_loop._reader(ws, conn, asyncio.Queue()))
    assert not bg_ev.is_set()
    bg_sessions.cancel(conn.waiter_key)


def test_queued_stale_chat_is_superseded_without_handler(monkeypatch):
    """S1' — 큐에 쌓인 chat A 뒤에 chat B가 도착하면 A는 핸들러를 타지 않고 superseded 종결만 받는다."""
    conn = ws_loop.ConnInfo("cid", "cid:t8")
    ran = []

    async def fake_chat(ws, c, data):
        ran.append(data["text"])

    monkeypatch.setitem(ws_loop.HANDLERS, "chat", fake_chat)
    ws = FakeWS([json.dumps({"op": "chat", "data": {"text": "A", "req_id": "ra"}}),
                 json.dumps({"op": "chat", "data": {"text": "B", "req_id": "rb"}})])
    q = asyncio.Queue()

    async def go():
        await ws_loop._reader(ws, conn, q)          # 둘 다 큐에 쌓인 뒤 리더 종료(_STOP 포함)
        await ws_loop._dispatcher(ws, conn, q)

    asyncio.run(go())
    assert ran == ["B"]
    ends = [f for f in ws.sent if f["op"] == "chat_end"]
    assert ends == [{"op": "chat_end", "turn_id": "", "llm_response": "", "emotion": "",
                     "segments": 0, "error": "superseded", "req_id": "ra"}]


def test_run_connection_cancels_bg_session_on_socket_death(monkeypatch):
    """소켓이 죽으면 run_connection 정리가 진행 중 관찰 턴(bg_sessions)도 취소한다.
    주의: 리더가 끝나면 run_connection이 큐 백로그를 버리므로, 핸들러가 실제로 돈 뒤에 소켓이 끊기도록
    receive_text를 핸들러 완료 이벤트에 묶는다."""
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)
    seen = {}

    class GateWS(FakeWS):
        def __init__(self):
            super().__init__([json.dumps({"op": "observe", "data": {"image_id": "f"}})])
            self.handled = asyncio.Event()

        async def receive_text(self):
            if self._frames:
                return self._frames.pop(0)
            await self.handled.wait()           # 핸들러가 bg 턴을 등록한 뒤에 끊긴다
            raise WebSocketDisconnect(1000)

    async def fake_observe(ws, conn, data):
        _, ev = bg_sessions.begin(conn.waiter_key)
        seen["ev"] = ev
        ws.handled.set()

    monkeypatch.setitem(ws_loop.HANDLERS, "observe", fake_observe)

    async def run():
        await ws_loop.run_connection(GateWS(), "c1")

    asyncio.run(run())
    assert seen["ev"].is_set()


def test_run_connection_passes_socket_to_disconnect(monkeypatch):
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: None)
    got = []
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: got.append((cid, ws)))
    ws = FakeWS([])
    asyncio.run(ws_loop.run_connection(ws, "c3"))
    assert got == [("c3", ws)]
```

- [ ] **Step 2: 기존 테스트의 `disconnect` 몽키패치 갱신** — `test_ws_loop.py`에서 세 곳:
  - `loop_env`: `monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid, ws=None: None)`
  - `test_disconnect_cancels_pending_and_calls_manager_disconnect`: `lambda cid, ws=None: disconnected.append(cid)`
  - `test_chat_handler_receives_conn_key`: `lambda cid, ws=None: None`

- [ ] **Step 3: 실패 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_loop_cancel.py tests/server/test_ws_loop.py -q`
Expected: 신규 6건 failed (`AttributeError: ... no attribute 'chat_gen'` / `'summary_worker'`)

- [ ] **Step 4: 구현 — ws_loop.py**

import 변경:
```python
from Core.server.connection import manager
from Core.server.handlers import (
    handle_chat, handle_log_delete, handle_log_delete_all,
    handle_log_query, handle_notification, handle_observe,
)
from Core.server.handlers.common import send_chat_superseded
import Core.server.summary_worker as summary_worker
from Core.server.stream_session import bg_sessions, stream_sessions
from Core.server.tool_waiter import ToolTurnPreempted, tool_waiter
```
`ConnInfo = namedtuple(...)` 줄과 `from collections import namedtuple` import를 삭제하고:
```python
class ConnInfo:
    """연결 1개의 식별자 묶음. chat_gen은 리더가 chat마다 올리는 세대 번호 — 디스패처가 큐에서 꺼낸
    chat의 세대가 최신이 아니면(뒤에 더 새 chat이 도착) 시작하지 않고 superseded로 종결한다(스펙 2026-09-02 §4-1)."""
    __slots__ = ("client_id", "waiter_key", "chat_gen")

    def __init__(self, client_id: str, waiter_key: str):
        self.client_id = client_id
        self.waiter_key = waiter_key
        self.chat_gen = 0
```
HANDLERS의 observe·notification 람다 교체:
```python
    "observe": lambda ws, conn, data: handle_observe(ws, conn.client_id, data, conn_key=conn.waiter_key),
    "notification": lambda ws, conn, data: handle_notification(ws, conn.client_id, data, conn_key=conn.waiter_key),
```
리더의 `chat` 분기 교체(기존 `if op == "chat":` 블록부터 `if op in HANDLERS:` 큐잉까지):
```python
            if op == "chat":
                # 새 채팅은 진행 중인 모든 것을 선점한다(사용자 우선, 스펙 2026-09-02 §4-1):
                # 스트리밍 턴 · 자비스 도구 대기 · 관찰/알림 턴 · 롤링 요약(양보).
                # 큐에서 기다리는 옛 chat은 세대 번호로 디스패처가 걸러낸다.
                if stream_sessions.cancel(conn.waiter_key):
                    logger.info(f"[STREAM] 새 chat 도착 — 진행 중 스트리밍 턴 선점 (conn={conn.waiter_key})")
                if tool_waiter.pending_count(conn.waiter_key) > 0:
                    # 자비스 턴이 도구 결과를 기다리는 중 새 채팅 — 현재 턴 선점(취소) 후 새 채팅을 큐로
                    n = tool_waiter.preempt(conn.waiter_key)
                    if n:
                        logger.info(f"[JARVIS] 새 chat 도착 — 진행 중 자비스 턴 {n}건 선점 (conn={conn.waiter_key})")
                if bg_sessions.cancel(conn.waiter_key):
                    logger.info(f"[BG] 새 chat 도착 — 진행 중 관찰/알림 턴 취소 (conn={conn.waiter_key})")
                summary_worker.yield_to_chat()
                conn.chat_gen += 1
                await queue.put((op, data, conn.chat_gen))
                continue
            if op in HANDLERS:
                await queue.put((op, data, 0))
            # 그 외 op는 무시(기존 동작과 동일)
```
디스패처 루프 교체:
```python
    while True:
        item = await queue.get()
        if item is _STOP:
            return
        op, data, gen = item
        handler = HANDLERS.get(op)
        if handler is None:
            continue
        if op == "chat" and gen != conn.chat_gen:
            # 큐에서 기다리는 동안 더 새 chat이 도착했다 — 시작도 않고 무방출 종결(스펙 §4-1, S1')
            logger.info(f"[STREAM] 대기 중이던 chat 세대 {gen} 선점됨 (최신 {conn.chat_gen}, conn={conn.waiter_key})")
            await send_chat_superseded(websocket, str((data or {}).get("req_id") or ""))
            continue
        try:
            await handler(websocket, conn, data)
        ...(기존 except 그대로)
```
`run_connection`: 리더 종료 뒤 정리에 `bg_sessions.cancel(conn.waiter_key)` 추가(`stream_sessions.cancel` 다음 줄), `finally`에도 같은 줄 추가하고 마지막 줄을 `manager.disconnect(client_id, websocket)`로 변경.

- [ ] **Step 5: 통과 확인**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests/server/test_ws_loop_cancel.py tests/server/test_ws_loop.py tests/server/test_ws_logs.py -q`
Expected: 전부 passed

- [ ] **Step 6: 커밋**

```bash
cd SRV && git add Core/server/ws_loop.py tests/server/test_ws_loop.py tests/server/test_ws_loop_cancel.py && git commit -q -F - <<'MSG'
feat(server/ws): chat 도착 시 관찰·알림 취소·요약 양보·큐 대기 chat 세대 선점, 재접속 정리 소켓 동일성 (S1'·S2·S3·S4 배선)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 9: 서버 전체 스위트

- [ ] **Step 1: 전체 실행**

Run: `cd SRV && venv/Scripts/python.exe -m pytest tests -q -x --ignore=tests/test_web_autosearch_battery.py`
Expected: 기존 1232 + 신규 약 30건 passed, 0 failed (배터리 실측 테스트는 실서버 필요라 제외 — 기존 관례)

- [ ] **Step 2: 실패가 있으면** 해당 태스크의 구현을 고치고 다시 돈다. 특히 `disconnect` 시그니처 변경으로 `tests/server/test_app_warmup_router.py` 등 다른 파일이 `disconnect`를 몽키패치했다면 `lambda cid, ws=None` 형태로 맞춘다.

---

## Part 2 — 클라이언트

> Unity 파일 규칙: 새 `.cs`에는 `.meta`가 필요하다. 에디터를 띄우지 않고 만들려면 기존 `.meta`를 복사해 `guid`만 새 값으로 바꾼다(아래 Task 10 Step 5). 배치 컴파일은 Task 15에서 한 번만 돈다 — 그 전 태스크는 코드 리뷰 수준에서 문법을 맞춘다.

### Task 10: `ChatTurnLedger` POCO + `WsOpParser.QuickReqId`

**Files:**
- Create: `CLI/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs` (+ `.meta`)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/Protocol/WsOpParser.cs`
- Create: `CLI/Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs` (+ `.meta`)
- Modify: `CLI/Assets/Tests/EditMode/Server/WsOpParserTests.cs`

- [ ] **Step 1: 테스트 작성** — `Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>클라 채팅 대기 회계(스펙 2026-09-02 §5-1) — req_id 등록/해소, seg0 승격·stale 판정, TTL, 레거시 폴백.</summary>
    public class ChatTurnLedgerTests
    {
        static ChatTurnLedger NewLedger(params string[] ids)
        {
            var q = new Queue<string>(ids);
            return new ChatTurnLedger(() => q.Count > 0 ? q.Dequeue() : System.Guid.NewGuid().ToString("N"));
        }

        [Test]
        public void Register_ReturnsIdAndCountsPending()
        {
            var l = NewLedger("a");
            Assert.That(l.Register(0f), Is.EqualTo("a"));
            Assert.That(l.PendingCount, Is.EqualTo(1));
            Assert.That(l.IsWaiting, Is.True);
        }

        [Test]
        public void Judge_Seg0WithPendingReqId_PromotesAndConsumes()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("T1", 0, "a", 1f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentTurnId, Is.EqualTo("T1"));
            Assert.That(l.PendingCount, Is.EqualTo(0));
            Assert.That(l.Judge("T1", 1, "a", 2f), Is.EqualTo(SegmentVerdict.Accept));
        }

        [Test]
        public void Judge_Seg0OfUnknownReqId_IsStale()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("T9", 0, "ghost", 1f), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.PendingCount, Is.EqualTo(1));      // 진짜 요청의 자격은 남아 있다
        }

        [Test]
        public void Judge_NonZeroSeqOfOtherTurn_IsStale()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("T1", 3, "a", 1f), Is.EqualTo(SegmentVerdict.Stale));
        }

        [Test]
        public void ErrorOnFirstRequest_DoesNotStealSecondRequestsSeat()
        {
            // C6 회귀 — 연타 A·B, A가 무방출 오류로 죽어도 B의 seg0는 승격된다
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            Assert.That(l.Resolve("a"), Is.True);                 // error{req_id:a}
            Assert.That(l.Judge("TB", 0, "b", 1f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.PendingCount, Is.EqualTo(0));
        }

        [Test]
        public void CancelCurrentTurn_KeepsPendingUntilServerTerminates()
        {
            // C4 — 생성 중 중단: 서버가 보낼 종결 프레임(superseded)이 자격을 지운다
            var l = NewLedger("a");
            l.Register(0f);
            l.CancelCurrentTurn();
            Assert.That(l.IsWaiting, Is.True);
            Assert.That(l.Resolve("a"), Is.True);                 // chat_end{segments:0, req_id:a}
            Assert.That(l.IsWaiting, Is.False);
        }

        [Test]
        public void StragglerSeg0OfCancelledTurn_ThenNewTurn_BothResolveInOrder()
        {
            // 취소 직전에 이미 송신된 A의 seg0가 도착 → 승격(한 문장) → A chat_end → B seg0 승격
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            Assert.That(l.Judge("TA", 0, "a", 1f), Is.EqualTo(SegmentVerdict.Promote));
            l.EndTurn("TA");
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.Judge("TB", 0, "b", 2f), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentTurnId, Is.EqualTo("TB"));
        }

        [Test]
        public void EndTurn_OnlyClearsOwnTurn()
        {
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            l.Judge("TA", 0, "a", 1f);
            l.Judge("TB", 0, "b", 2f);                            // 새 턴이 이전 턴을 인수
            l.EndTurn("TA");                                      // 낡은 종료 — 무시
            Assert.That(l.CurrentTurnId, Is.EqualTo("TB"));
        }

        [Test]
        public void LegacyEmptyReqId_FallsBackToCounterRules()
        {
            var l = NewLedger("a", "b");
            l.Register(0f); l.Register(0f);
            Assert.That(l.Judge("T1", 0, "", 1f), Is.EqualTo(SegmentVerdict.Promote));   // 가장 오래된 1건 소모
            Assert.That(l.PendingCount, Is.EqualTo(1));
            Assert.That(l.Resolve(""), Is.True);                                          // 종결 프레임(구 서버) — 1건 소모
            Assert.That(l.Resolve(""), Is.False);
            Assert.That(l.Judge("T2", 0, "", 2f), Is.EqualTo(SegmentVerdict.Stale));     // 자격 0이면 stale
        }

        [Test]
        public void Expire_DropsPendingPastTtl()
        {
            var l = NewLedger("a");
            l.Register(0f);
            l.Expire(ChatTurnLedger.PendingTtlSec + 1f);
            Assert.That(l.IsWaiting, Is.False);
            Assert.That(l.Judge("T1", 0, "a", ChatTurnLedger.PendingTtlSec + 2f), Is.EqualTo(SegmentVerdict.Stale));
        }

        [Test]
        public void HardReset_ClearsEverything()
        {
            var l = NewLedger("a");
            l.Register(0f);
            l.Judge("T1", 0, "a", 1f);
            l.Register(1f);
            l.HardReset();
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.PendingCount, Is.EqualTo(0));
        }
    }
}
```

`WsOpParserTests.cs`에 케이스 추가:
```csharp
        [Test]
        public void QuickReqId_ReadsTopLevelReqId()
            => Assert.That(WsOpParser.QuickReqId("{\"op\":\"error\",\"code\":500,\"message\":\"x\",\"req_id\":\"r1\"}"), Is.EqualTo("r1"));

        [Test]
        public void QuickReqId_NullWhenAbsent()
            => Assert.That(WsOpParser.QuickReqId("{\"op\":\"error\",\"message\":\"x\"}"), Is.Null);
```

- [ ] **Step 2: 구현 — `ChatTurnLedger.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>세그먼트 프레임 판정 결과.</summary>
    public enum SegmentVerdict
    {
        /// <summary>진행 중 턴의 후속 세그먼트.</summary>
        Accept,
        /// <summary>대기 중 chat의 첫 세그먼트(seq 0) — 새 턴으로 승격, 해당 req_id 자격 소모.</summary>
        Promote,
        /// <summary>낡은 턴(취소·선점된 턴)의 프레임 — 무시.</summary>
        Stale,
    }

    /// <summary>
    /// 클라 채팅 대기 회계(스펙 2026-09-02 §5-1). 보낸 chat마다 req_id를 발급·등록하고, 서버가 에코한
    /// req_id로 세그먼트 승격·종결·오류를 해당 chat에 정확히 귀속시킨다. 서버가 종결 프레임을 못 보낸
    /// chat은 TTL로 만료된다. req_id가 빈 프레임(구 서버)은 옛 카운터 규칙(가장 오래된 1건 소모)으로 폴백.
    /// 순수 C# — MonoBehaviour 배선은 ServerClient.Streaming.cs.
    /// </summary>
    public sealed class ChatTurnLedger
    {
        public const float PendingTtlSec = 120f;

        readonly List<(string id, float at)> _pending = new List<(string, float)>();
        readonly Func<string> _newId;

        public ChatTurnLedger(Func<string> idFactory = null)
        {
            _newId = idFactory ?? (() => Guid.NewGuid().ToString("N"));
        }

        /// <summary>재생 중(자막·오디오) 턴의 turn_id. null이면 없음.</summary>
        public string CurrentTurnId { get; private set; }
        public int PendingCount => _pending.Count;
        /// <summary>종결 프레임을 못 받은 chat이 남아 있는가 — 관찰·알림 게이트가 본다.</summary>
        public bool IsWaiting => _pending.Count > 0;

        /// <summary>새 chat 송신 직전 호출 — req_id를 발급·등록해 돌려준다.</summary>
        public string Register(float now)
        {
            Expire(now);
            var id = _newId();
            _pending.Add((id, now));
            return id;
        }

        /// <summary>종결·오류 프레임 — 해당 req_id의 자격을 지운다. 빈 값이면(구 서버) 가장 오래된 1건.</summary>
        public bool Resolve(string reqId)
        {
            if (string.IsNullOrEmpty(reqId))
            {
                if (_pending.Count == 0) return false;
                _pending.RemoveAt(0);
                return true;
            }
            int i = _pending.FindIndex(p => p.id == reqId);
            if (i < 0) return false;
            _pending.RemoveAt(i);
            return true;
        }

        /// <summary>세그먼트 프레임 판정. Promote면 CurrentTurnId를 turnId로 바꾼다(호출자가 이전 턴을 정리한다).</summary>
        public SegmentVerdict Judge(string turnId, int seq, string reqId, float now)
        {
            Expire(now);
            if (!string.IsNullOrEmpty(turnId) && turnId == CurrentTurnId) return SegmentVerdict.Accept;
            if (seq != 0) return SegmentVerdict.Stale;
            if (string.IsNullOrEmpty(reqId))
            {
                if (_pending.Count == 0) return SegmentVerdict.Stale;   // 자격 0 — 취소된 턴의 늦은 첫 프레임
                _pending.RemoveAt(0);
            }
            else
            {
                int i = _pending.FindIndex(p => p.id == reqId);
                if (i < 0) return SegmentVerdict.Stale;
                _pending.RemoveAt(i);
            }
            CurrentTurnId = turnId;
            return SegmentVerdict.Promote;
        }

        /// <summary>재생 종료 — 자기 턴일 때만 지운다(그 사이 승격된 새 턴 보호).</summary>
        public void EndTurn(string turnId)
        {
            if (turnId != null && turnId == CurrentTurnId) CurrentTurnId = null;
        }

        /// <summary>사용자 중단·새 메시지 — 재생 턴만 지우고 pending은 남긴다(서버 종결 프레임이 지운다).</summary>
        public void CancelCurrentTurn() => CurrentTurnId = null;

        /// <summary>연결 끊김·종료 — 종결 프레임이 영원히 오지 않으므로 전부 초기화.</summary>
        public void HardReset()
        {
            _pending.Clear();
            CurrentTurnId = null;
        }

        /// <summary>TTL을 넘긴 pending 제거(서버가 종결 프레임을 못 보낸 chat 방어).</summary>
        public void Expire(float now)
        {
            _pending.RemoveAll(p => now - p.at > PendingTtlSec);
        }
    }
}
```

- [ ] **Step 3: 구현 — `WsOpParser.QuickReqId`** — `QuickRequestId` 아래에:

```csharp
        /// <summary>최상위 "req_id" 문자열 값(채팅 대기 회계 에코, 스펙 2026-09-02 §3). 없으면 null.</summary>
        public static string QuickReqId(string json) => QuickString(json, "\"req_id\"");
```

- [ ] **Step 4: 문법 점검(에디터 없이)** — `dotnet` 없이도 눈으로: `System.Guid`·`List<(string,float)>` 튜플은 C# 9(Unity 6) OK. `.meta`는 Step 5.

- [ ] **Step 5: `.meta` 생성** — 기존 메타를 복사해 guid만 교체:

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Assets" && for f in Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs Tests/EditMode/Server/ChatTurnLedgerTests.cs; do g=$(python -c "import uuid;print(uuid.uuid4().hex)"); sed "s/^guid: .*/guid: $g/" Scripts/OpenMascotAI/Server/Protocol/WsOpParser.cs.meta > "$f.meta"; head -2 "$f.meta"; done
```
Expected: 두 파일 각각 `fileFormatVersion: 2` / `guid: <새 32자리>` 출력.

- [ ] **Step 6: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" && git add Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs.meta Assets/Scripts/OpenMascotAI/Server/Protocol/WsOpParser.cs Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs.meta Assets/Tests/EditMode/Server/WsOpParserTests.cs && git commit -q -F - <<'MSG'
feat(client/protocol): ChatTurnLedger — req_id 대기 회계·seg0 승격/stale 판정 POCO + WsOpParser.QuickReqId (EditMode 11건)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 11: 말풍선 소유 토큰·일시 상태 텍스트 + 시스템 안내 게이트 (C1)

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs` (`ResponseTextProcess`·`ResponseTextAppend`·`ResponseTextEnd`, 신설 `ShowTransientStatus`·`ResponseTextClear`·`TextGen`)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Live2D/ActionManager.cs` (안내 3종 + 코루틴 3종 + Awake)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` (`IsSpeakingOrWaiting` 속성 — Task 12에서 `_isWaitingForChatResult`가 속성화되지만 지금은 필드라 그대로 컴파일된다)

- [ ] **Step 1: PanelManager 필드 추가** — `#region Private Fields` 안, `_lastDownloadInteractableState` 아래:

```csharp
        // 말풍선 텍스트 소유 토큰(스펙 2026-09-02 §5-3) — 텍스트를 쓸 때마다 증가. 시스템 안내 코루틴은
        // 자기가 쓴 토큰이 그대로일 때만 말풍선을 닫는다(그 사이 채팅 턴이 인수했으면 손대지 않음).
        private int _textGen;
        public int TextGen => _textGen;

        // 일시 상태 텍스트("…작업 중"·confirm 질문) 표시 중 — 다음 ResponseTextAppend가 누적하지 않고 교체한다(§5-4).
        private bool _transient;
```

- [ ] **Step 2: `ResponseTextProcess` 반환형 `int`로 변경** — 시그니처 `public int ResponseTextProcess(string responseText, bool isTalk)`, 두 `return;`을 `return _textGen;`으로, 텍스트를 쓰는 분기 끝에 `_transient = false; return ++_textGen;`, 메서드 마지막(게이트 불일치로 표시 안 한 경로)에 `return _textGen;`:

```csharp
        public int ResponseTextProcess(string responseText, bool isTalk)
        {
            if (S.Current.chat.bubbleText == 0) return _textGen; // 말풍선 끄기 설정 시 무시

            if (string.IsNullOrWhiteSpace(responseText)) return _textGen;

            int talkValue = Convert.ToInt32(isTalk);
            // 설정값과 발화 타입이 일치할 때만 표시 (예: 어시스턴트만 표시 등)
            if (S.Current.chat.bubbleText != talkValue)
            {
                var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
                if (!IsValid(panels, talkingPanelIndex)) return _textGen;

                var panel = panels[talkingPanelIndex];
                if (panel != null && !panel.activeSelf)
                    panel.SetActive(true);

                int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
                if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                    _textManager.Texts[respIdx].text = responseText;
                _transient = false;
                return ++_textGen;
            }
            return _textGen;
        }
```

- [ ] **Step 3: `ResponseTextAppend` — 일시 상태 교체 + 반환형 `int`**

```csharp
        public int ResponseTextAppend(string sentence, bool isTalk)
        {
            if (S.Current.chat.bubbleText == 0) return _textGen; // 말풍선 끄기 설정 시 무시

            if (string.IsNullOrWhiteSpace(sentence)) return _textGen;

            int talkValue = Convert.ToInt32(isTalk);
            if (S.Current.chat.bubbleText != talkValue)
            {
                var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
                if (!IsValid(panels, talkingPanelIndex)) return _textGen;

                var panel = panels[talkingPanelIndex];
                if (panel != null && !panel.activeSelf)
                    panel.SetActive(true);

                int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
                if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                {
                    // 일시 상태("…작업 중"·confirm 질문)가 떠 있었다면 누적하지 않고 교체한다 (스펙 2026-09-02 §5-4)
                    var current = _transient ? string.Empty : _textManager.Texts[respIdx].text;
                    _textManager.Texts[respIdx].text =
                        string.IsNullOrEmpty(current) ? sentence : current + " " + sentence;
                }
                _transient = false;
                return ++_textGen;
            }
            return _textGen;
        }
```

- [ ] **Step 4: 신설 `ShowTransientStatus`·`ResponseTextClear`** — `ResponseTextAppend` 바로 아래:

```csharp
        /// <summary>
        /// 일시 상태 텍스트를 말풍선에 표시한다("…작업 중", 자비스 confirm 질문). 어시스턴트 발화와 같은
        /// 표시 규칙(isTalk=true)을 따르되, 다음 문장(ResponseTextAppend)이 오면 누적되지 않고 교체된다.
        /// (스펙 2026-09-02 §5-4 — "…작업 중"이 답변 문장에 눌어붙던 문제)
        /// </summary>
        public int ShowTransientStatus(string text)
        {
            int gen = ResponseTextProcess(text, true);
            if (gen != _textGen) return gen;       // 표시되지 않았다(설정으로 꺼짐) — 상태 표시도 없음
            _transient = true;
            return gen;
        }

        /// <summary>
        /// 말풍선 텍스트만 비운다 — 패널 표시·마이크 상태는 건드리지 않는다. 채팅 턴이 시작될 때 남아 있던
        /// 시스템 안내 문구를 지우는 용도(스펙 2026-09-02 §5-3 — 오류 문구 뒤에 첫 문장이 이어 붙던 문제).
        /// </summary>
        public void ResponseTextClear()
        {
            int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
            if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                _textManager.Texts[respIdx].text = string.Empty;
            _transient = false;
            ++_textGen;
        }
```

- [ ] **Step 5: `ResponseTextEnd`** — 텍스트를 비우는 줄 다음에 `_transient = false; ++_textGen;` 추가(닫힘도 소유권 이동이다):

```csharp
            int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
            if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                _textManager.Texts[respIdx].text = string.Empty;
            _transient = false;
            ++_textGen;
```

- [ ] **Step 6: ServerClient 공개 속성** — `ServerClient.cs`의 `public bool HasActiveAnswer => _hasActiveAnswer;` 아래:

```csharp
        /// <summary>발화 중이거나 채팅 응답을 기다리는 중 — 시스템 안내(ActionManager)가 말풍선·표정을 건드리지 않아야 하는 상태(스펙 2026-09-02 §5-3).</summary>
        public bool IsSpeakingOrWaiting => _hasActiveAnswer || _isWaitingForChatResult;
```

- [ ] **Step 7: ActionManager 게이트** — `using OpenMascotAI.Server;` 추가, 필드 `private ServerClient _serverClient;` 추가(`_panelManager` 아래), `Awake`에 `_serverClient = GameManager.Instance.ServerClient;` 추가. 헬퍼를 `#region Helper Methods`에 추가:

```csharp
        /// <summary>
        /// 발화·응답 대기 중이면 시스템 안내가 말풍선·표정을 건드리지 않는다(스펙 2026-09-02 §5-3 — 재생 중 자막 소실·마이크 조기 해제).
        /// 안내 문구는 로그로만 남긴다. 미연결 오류처럼 대기 상태가 아닌 안내는 그대로 뜬다.
        /// </summary>
        private bool SuppressAnnouncement(string kind, int code)
        {
            if (_serverClient == null || !_serverClient.IsSpeakingOrWaiting) return false;
            DebugLog.Verbose($"[Action] 발화·대기 중 — 시스템 안내 생략 ({kind} {code})");
            return true;
        }
```
`ErrorCharacterAction`·`SuccessCharacterAction`·`AnnounceCharacterAction` 각각의 `if (IsLockedPanelActive()) return;` 다음 줄에 추가:
```csharp
            if (SuppressAnnouncement("error", errorCode)) return;        // Error
            if (SuppressAnnouncement("success", successCode)) return;    // Success
            if (SuppressAnnouncement("announce", announceCode)) return;  // Announce
```
(`LoadingCharacterAction`은 사용자 턴의 일부이므로 게이트하지 않는다.)

- [ ] **Step 8: 안내 코루틴 3종 — 토큰 비교 닫기**

```csharp
        private IEnumerator ErrorTalking(string errorText, bool isTalk)
        {
            int gen = _panelManager.ResponseTextProcess(errorText, false);
            yield return _wait5Sec; // 캐싱된 WaitForSeconds 사용

            // 그 사이 채팅 턴이 말풍선을 인수했으면(토큰 변경) 닫지도, 표정을 되돌리지도 않는다 (스펙 2026-09-02 §5-3)
            if (_panelManager.TextGen != gen) yield break;
            _emotialController.UpdateLive2DExpression(ExpIdle);
            _panelManager.ResponseTextEnd(isTalk);
        }

        private IEnumerator SuccessTalking(string successText)
        {
            int gen = _panelManager.ResponseTextProcess(successText, false);
            yield return _wait3Sec; // 캐싱된 WaitForSeconds 사용

            if (_panelManager.TextGen != gen) yield break;
            _emotialController.UpdateLive2DExpression(ExpIdle);
            _panelManager.ResponseTextEnd(false);
        }

        private IEnumerator AnnounceTalking(string announceText)
        {
            int gen = _panelManager.ResponseTextProcess(announceText, false);
            yield return _wait3Sec; // 캐싱된 WaitForSeconds 사용

            if (_panelManager.TextGen != gen) yield break;
            _emotialController.UpdateLive2DExpression(ExpIdle);
            _panelManager.ResponseTextEnd(false);
        }
```

- [ ] **Step 9: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" && git add Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs Assets/Scripts/OpenMascotAI/Live2D/ActionManager.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.cs && git commit -q -F - <<'MSG'
fix(client/ui): 시스템 안내가 발화 중 말풍선을 덮지 않음 — 텍스트 소유 토큰·일시 상태 텍스트·안내 게이트 (C1)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 12: 스트리밍 회계 → `ChatTurnLedger` 통합·전송 게이트·업로드 추적 (C4·C5·C6)

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs` (`ChatSegment`·`ChatEnd`·`ChatPayload`에 `req_id`)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs`
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` (`Close` 정리 부분)

- [ ] **Step 1: DTO** — `ServerStatus.cs`:

```csharp
    /// <summary>스트리밍 채팅 문장 세그먼트(서버→클라, flat) — 스펙 2026-08-31 §4. req_id = 클라가 보낸 chat의 식별자 에코(2026-09-02 §3).</summary>
    [Serializable] public class ChatSegment { public string op; public string turn_id; public int seq; public string text; public string emotion; public string audio_filename; public bool tts_enabled; public string req_id; }

    /// <summary>스트리밍 채팅 턴 종료(서버→클라, flat). emotion은 전문 재분석 결과 — 표정만 갱신. req_id 에코 포함.</summary>
    [Serializable] public class ChatEnd { public string op; public string turn_id; public string llm_response; public string emotion; public int segments; public string error; public string req_id; }
```
`ChatPayload`에 필드 추가(`think` 아래):
```csharp
        [Tooltip("클라 발급 요청 식별자 — 서버가 세그먼트·종결·오류 프레임에 에코(스펙 2026-09-02 §3)")]
        public string req_id;
```

- [ ] **Step 2: Streaming.cs — 필드 교체**

`using OpenMascotAI.Server.Protocol;` 추가. 필드 블록에서 `private string _streamTurnId;` 줄과 `_pendingChats` 필드·주석, `ConsumePendingChat()` 메서드를 삭제하고 다음을 추가:
```csharp
        // 채팅 대기 회계·턴 식별(스펙 2026-09-02 §5-1) — req_id 등록/해소, seg0 승격/stale 판정은 순수 로직(EditMode 테스트)에.
        private readonly ChatTurnLedger _ledger = new ChatTurnLedger();
```

- [ ] **Step 3: Streaming.cs — `OnChatSegment` 판정부 교체**

```csharp
        private void OnChatSegment(ChatSegment seg)
        {
            if (IsIntroScene()) return;

            var verdict = _ledger.Judge(seg.turn_id, seg.seq, seg.req_id, Time.realtimeSinceStartup);
            if (verdict == SegmentVerdict.Stale)
            {
                // 취소·선점된 턴의 늦은 프레임(스펙 §3-2) — req_id가 대기 목록에 없거나 seq≠0
                DebugLog.Verbose($"[Stream] stale 세그먼트 무시 (turn={seg.turn_id}, seq={seg.seq}, req={seg.req_id})");
                return;
            }
            if (verdict == SegmentVerdict.Promote) BeginStreamTurn(seg);

            var entry = new StreamSegment { seq = seg.seq, text = seg.text, audioFilename = seg.audio_filename, ttsEnabled = seg.tts_enabled };
            // (이하 기존 그대로)
```

- [ ] **Step 4: Streaming.cs — `BeginStreamTurn`**

`ConsumePendingChat();` 줄과 `_streamTurnId = first.turn_id;` 줄 삭제(ledger의 Judge가 이미 처리). `ResetStreamingState(sendCancel: false);` 다음 줄에 추가:
```csharp
            // 남아 있던 시스템 안내 문구(오류·설정 안내)를 지우고 시작 — 첫 문장이 그 뒤에 이어 붙지 않게 (스펙 2026-09-02 §5-3)
            _panelManager.ResponseTextClear();
```

- [ ] **Step 5: Streaming.cs — `OnChatEnd` 앞부분 교체**

```csharp
        private void OnChatEnd(ChatEnd end)
        {
            if (IsIntroScene()) return;

            var current = _ledger.CurrentTurnId;
            if (current == null || end.turn_id != current)
            {
                // 내 재생 턴이 아닌 종결 — 해당 chat의 대기 자격만 지운다.
                // req_id가 있으면 그 chat만(선점된 턴·취소된 턴 모두), 없으면(구 서버) 세그먼트 0건일 때 가장 오래된 1건.
                bool resolved = !string.IsNullOrEmpty(end.req_id)
                    ? _ledger.Resolve(end.req_id)
                    : (end.segments == 0 && _ledger.Resolve(null));
                if (resolved && !_ledger.IsWaiting && !_hasActiveAnswer) SetLive2DIdle();
                if (!string.IsNullOrEmpty(end.error))
                    DebugLog.Verbose($"[Stream] 다른 턴의 종결 (segments={end.segments}, error={end.error}, req={end.req_id})");
                return;
            }
            // (이하 _streamEndReceived 이후 기존 그대로)
```

- [ ] **Step 6: Streaming.cs — `StreamPlaybackLoop` 종료·`ResetStreamingState`**

`StreamPlaybackLoop` 끝의 `_panelManager.ResponseTextEnd(true);` 앞에 `_ledger.EndTurn(_ledger.CurrentTurnId);` 추가.
`ResetStreamingState`의 cancel 송신부와 `_streamTurnId = null;` 교체:
```csharp
        private void ResetStreamingState(bool sendCancel)
        {
            // 첫 세그먼트 전(생성 중)에도 보낸다 — 서버는 turn_id를 검증하지 않고 '현재 턴'을 취소한다(스펙 2026-09-02 §5-2, C4).
            var current = _ledger.CurrentTurnId;
            if (sendCancel && (current != null || _ledger.IsWaiting) && IsOpen)
            {
                var pkt = new Packet<ChatCancelPayload>
                {
                    op = "chat_cancel",
                    data = new ChatCancelPayload { turn_id = current ?? "" }
                };
                SendJson(pkt);
            }
            // (재생 코루틴·다운로드·세그먼트 정리 기존 그대로)
            ...
            _streamEndReceived = false;
            _streamTotal = -1;
            _streamWaitEpoch = 0f;
            // CurrentTurnId는 여기서 지우지 않는다 — Promote 직후 BeginStreamTurn이 이 함수를 부르기 때문.
            // 취소는 ForceStopResponse의 _ledger.CancelCurrentTurn(), 종료는 StreamPlaybackLoop의 EndTurn이 맡는다.
        }
```

- [ ] **Step 7: ServerClient.cs — 필드·속성**

`private bool _isWaitingForChatResult; // ...` 줄을 교체:
```csharp
        // [1순위] 유저 채팅 결과를 기다리는 중인지 — 종결 프레임을 못 받은 chat(req_id)이 있거나 캡처 업로드가 진행 중
        private bool _isWaitingForChatResult => _ledger.IsWaiting || _uploadChatCo != null;
        private Coroutine _uploadChatCo;              // 캡처 첨부 채팅의 업로드 코루틴 — ForceStopResponse·끊김에서 멈춘다 (C5)
        private List<Texture2D> _uploadTextures;      // 업로드 중인 스냅샷 텍스처 — 완료·취소 양쪽에서 Destroy
```
(`using System.Collections.Generic;`는 이미 있음.)

- [ ] **Step 8: ServerClient.cs — `SendMessageToServer` 교체(주석 부분부터 끝까지)**

```csharp
            // 자비스: 새 채팅은 서버가 진행 중 도구 턴을 선점한다(ws_loop) — 확인 패널·대기 호출도 함께 정리(스펙 §10 #7).
            GameManager.Instance?.JarvisHost?.CancelPending("superseded");

            // [1순위 인터럽트] 말하는 중·관찰/알림 분석 중·**응답 생성 중(첫 문장 전)**이면 즉시 끊는다 (스펙 2026-09-02 C4)
            if (_hasActiveAnswer || _isObservingBusy || _isWaitingForChatResult)
            {
                DebugLog.Verbose("[우선순위] 유저 채팅 감지! 진행 중인 대화 및 백그라운 작업을 강제 중단합니다.");
                ForceStopResponse();
            }

            IsUserTyping = true;

            DebugLog.Verbose("Sending message to server : " + message);
            userDateTime = NowString();
            _actionManager.LoadingCharacterAction(3545);

            // 캡처 갤러리 이미지 확인 — 스냅샷 직후 갤러리를 비워 연타 시 같은 이미지가 다시 붙지 않게 한다 (C5)
            var captured = _captureGalleryManager != null ? _captureGalleryManager.GetAllTextures() : null;
            if (captured is { Count: > 0 })
            {
                _uploadTextures = new List<Texture2D>(captured);
                _captureGalleryManager.ClearAll();          // GameObject만 파괴 — 텍스처는 _uploadTextures가 소유
                _uploadChatCo = StartCoroutine(UploadImagesAndSendChat(message, _uploadTextures, useThink));
            }
            else
                SendChatPacket(message, null, useThink);
        }
```

- [ ] **Step 9: ServerClient.cs — `ForceStopResponse` 끝부분 교체**

기존 `// 모든 락(Lock) 초기화` 블록을:
```csharp
            // 캡처 첨부 업로드 중이면 chat이 나가기 전에 멈춘다 — 서버 GPU 낭비·stale 답변 방지 (C5)
            StopChatUpload();

            // 모든 락(Lock) 초기화 — 대기 회계(pending req_id)는 지우지 않는다: 서버가 종결 프레임
            // (chat_end superseded/cancelled·error)을 반드시 보내므로 그때 지운다 (스펙 2026-09-02 §2)
            _hasActiveAnswer = false;
            IsUserTyping = false;
            _isObservingBusy = false;
            _ledger.CancelCurrentTurn();
        }

        /// <summary>진행 중 캡처 업로드 코루틴 중단 + 스냅샷 텍스처 해제.</summary>
        private void StopChatUpload()
        {
            if (_uploadChatCo != null) { StopCoroutine(_uploadChatCo); _uploadChatCo = null; }
            DestroyUploadTextures();
        }

        private void DestroyUploadTextures()
        {
            if (_uploadTextures == null) return;
            foreach (var t in _uploadTextures) if (t != null) Destroy(t);
            _uploadTextures = null;
        }
```

- [ ] **Step 10: ServerClient.cs — `UploadImagesAndSendChat`·`SendChatPacket`**

```csharp
        private IEnumerator UploadImagesAndSendChat(string message, List<Texture2D> images, bool useThink)
        {
            var uploadedIds = new List<string>();
            foreach (var img in images)
            {
                if (img == null) continue;
                byte[] bytes = img.EncodeToJPG();
                WWWForm form = new WWWForm();
                form.AddBinaryData("file", bytes, "image.jpg", "image/jpeg");

                using UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form);
                www.timeout = requestTimeout;
                yield return www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success)
                {
                    var res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                    if (res is { ok: true }) uploadedIds.Add(res.image_id);
                }
            }
            _uploadChatCo = null;
            DestroyUploadTextures();            // 갤러리는 전송 시점에 이미 비웠다 — 텍스처 수명은 여기서 끝난다

            SendChatPacket(message, uploadedIds, useThink);
        }

        private void SendChatPacket(string message, List<string> imageIds, bool useThink)
        {
            // 실제 송신 시점에 등록한다 — 업로드 중 취소된 chat은 대기 자격을 남기지 않는다 (스펙 2026-09-02 §5-1)
            var reqId = _ledger.Register(Time.realtimeSinceStartup);
            var pkt = new Packet<ChatPayload>
            {
                op = "chat",
                data = new ChatPayload
                {
                    text = message,
                    emotion = S.Current.misc.emotion,
                    image_ids = imageIds,
                    think = useThink,
                    user_time = userDateTime, // 서버가 로그 기록 시 사용 (없으면 수신 시각 폴백)
                    jarvis = OpenMascotAI.Jarvis.JarvisChatPayload.From(S.Current.jarvis),
                    req_id = reqId
                }
            };
            SendJson(pkt);

            // 전송 완료 후 입력 시각 리셋 (구 InsertLogData가 하던 역할)
            userDateTime = null;

            // 전송 완료 후 타이핑 종료 (응답 대기 상태는 _ledger.IsWaiting이 나타낸다)
            IsUserTyping = false;
        }
```

- [ ] **Step 11: Protocol.cs — `error`·`chat_result`**

`case "error":` 블록 교체:
```csharp
                case "error":
                    {
                        DebugLog.Verbose(json);
                        var reqId = WsOpParser.QuickReqId(json);       // 서버가 에코한 chat 식별자(없으면 구 서버 — 가장 오래된 1건)
                        _main.Enqueue(() =>
                        {
                            // 무방출 오류 턴(chat_end 없이 error로 종료) — 해당 chat의 대기 자격만 소모 (C6)
                            if (_ledger.Resolve(reqId) && !_ledger.IsWaiting && !_hasActiveAnswer) SetLive2DIdle();
                        });
                        break;
                    }
```
`OnChatResult`의 `ConsumePendingChat();`을 `_ledger.Resolve(null);      // 레거시 단일 프레임 경로(STREAM_CHAT=False) — 식별자 없음`으로 교체.

- [ ] **Step 12: Transport.cs — `Close` 정리부**

```csharp
                    _ledger.HardReset();                 // 종결 프레임은 영원히 오지 않는다 — 대기 회계 전부 초기화
                    StopChatUpload();
                    GameManager.Instance?.JarvisHost?.CancelPending("disconnected");
```
(기존 `_isWaitingForChatResult = false; _pendingChats = 0;` 두 줄을 대체.)

- [ ] **Step 13: 잔여 참조 확인**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Assets/Scripts" && grep -rn "_streamTurnId\|_pendingChats\|ConsumePendingChat\|_isWaitingForChatResult = " --include=*.cs . ; echo "exit=$?"
```
Expected: 출력 없음(`exit=1`). 남은 것이 있으면 `_ledger.CurrentTurnId`/`_ledger.Resolve(...)`로 바꾼다.

- [ ] **Step 14: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" && git add Assets/Scripts/OpenMascotAI/Server && git commit -q -F - <<'MSG'
feat(client/chat): 대기 회계를 ChatTurnLedger(req_id)로 — 생성 중 재전송 취소·업로드 코루틴 추적·error 귀속 (C4·C5·C6)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 13: `SendJson` 직렬 송신 큐 (C8)

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs` (`SendJson`, `ResetTransport`)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` (필드 2개)

- [ ] **Step 1: 필드** — `ServerClient.cs` `#region Private Fields`의 `_main` 아래:

```csharp
        // 송신 직렬화(스펙 2026-09-02 C8) — ClientWebSocket은 SendAsync 동시 호출을 허용하지 않는 구현이 있고,
        // chat_cancel → chat 순서가 뒤집히면 안 된다. 큐 + 단일 펌프로 순서·단일성을 보장한다.
        private readonly ConcurrentQueue<byte[]> _sendQueue = new();
        private int _sendPumpRunning;       // 0/1 (Interlocked)
```

- [ ] **Step 2: `SendJson` 교체 + 펌프** — Transport.cs:

```csharp
        private void SendJson<T>(Packet<T> pkt)
        {
            if (!IsOpen) { DebugLog.Verbose("WS not connected"); return; }
            var json = JsonUtility.ToJson(pkt);
            _sendQueue.Enqueue(Encoding.UTF8.GetBytes(json));
            if (Interlocked.CompareExchange(ref _sendPumpRunning, 1, 0) == 0) _ = SendPump();
        }

        /// <summary>큐의 프레임을 도착 순서대로 하나씩 보낸다 — 동시에 하나만 돈다(_sendPumpRunning).</summary>
        private async Task SendPump()
        {
            try
            {
                while (_sendQueue.TryDequeue(out var bytes))
                {
                    var ws = _ws; var cts = _cts;
                    if (ws == null || ws.State != WebSocketState.Open || cts == null) continue;   // 끊김 — 프레임 폐기
                    await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
                }
            }
            catch (Exception ex)
            {
                DebugLog.Verbose($"SendJson failed: {ex.Message}");
                _ = Close("send failed", hard: true);
            }
            finally
            {
                Interlocked.Exchange(ref _sendPumpRunning, 0);
                // 루프 종료와 플래그 해제 사이에 들어온 프레임 — 다시 펌프를 띄운다
                if (!_sendQueue.IsEmpty && IsOpen && Interlocked.CompareExchange(ref _sendPumpRunning, 1, 0) == 0) _ = SendPump();
            }
        }
```
`ResetTransport()` 맨 앞에 `while (_sendQueue.TryDequeue(out _)) { }` 추가(끊긴 소켓용 프레임 폐기).

- [ ] **Step 3: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" && git add Assets/Scripts/OpenMascotAI/Server/ServerClient.Transport.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.cs && git commit -q -F - <<'MSG'
fix(client/ws): SendJson 직렬 송신 큐 — 동시 SendAsync 예외·cancel/chat 순서 역전 방어 (C8)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 14: 자비스 상태 표시·confirm 마이크·설정창 (C2·C3·C7)

**Files:**
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs` (`OnToolRunning`)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs` (필드, `ConfirmAsync` 표시·마이크, `Update`, `SuppressMicAfterConfirm`, `CancelPending`)
- Modify: `CLI/Assets/Scripts/OpenMascotAI/Server/SettingController.cs` (3곳)

- [ ] **Step 1: `OnToolRunning`** — Jarvis.cs:

```csharp
        private void OnToolRunning()
        {
            _streamWaitEpoch = Time.realtimeSinceStartup;   // 도구 실행 중 — 세그먼트 대기 연장 (게이트 스펙 §4)
            // 로딩 표정은 채팅 전송 시 이미 LoadingCharacterAction(3545)로 시작됨.
            // 세그먼트 자막이 이미 떠 있으면 유지한다(게이트 스펙 §5 "말풍선 유지") — 덮어쓰면 앞 문장이 사라진다.
            // 자막이 없을 때만 일시 상태로 표시 — 다음 문장이 오면 누적되지 않고 교체된다 (스펙 2026-09-02 §5-4, C2).
            if (_panelManager == null || _ledger.CurrentTurnId != null) return;
            _panelManager.ShowTransientStatus("…작업 중");
        }
```

- [ ] **Step 2: JarvisHost — 필드·confirm 표시·마이크 지연**

필드(`_confirmAvailable` 아래):
```csharp
        /// <summary>confirm 패널이 떴지만 한마디 오디오가 아직 재생 중 — 재생이 끝난 뒤 마이크를 되살린다(자기 목소리 에코 방지, 스펙 2026-09-02 §5-5).</summary>
        bool _confirmMicPending;
```
`ConfirmAsync`의 `Post(...)` 안:
```csharp
                GameManager.Instance?.PanelManager?.ShowTransientStatus(req.Message);     // 다음 문장이 오면 교체되는 일시 상태 (C2)
                // 스펙 §5 — 음성으로 "응/아니"에 답할 수 있어야 한다. 단, 도구 호출 전 한마디가 아직 재생 중이면
                // 자기 목소리가 마이크로 들어가 일반 채팅으로 전송돼 이 턴을 스스로 취소한다(C3) —
                // 재생이 끝난 뒤에 되살린다(PumpConfirmMic).
                _confirmMicPending = true;
                _confirm.Show(req, yes =>
                {
                    _confirmMicPending = false;
                    SuppressMicAfterConfirm();
                    tcs.TrySetResult(yes);
                });
```
(기존 `ResumeMicForConfirm();` 직접 호출 줄 삭제.)

`Update()`에 펌프 추가(`PumpAnnounce` 앞):
```csharp
            try { PumpConfirmMic(); } catch (Exception e) { LogUpdateError("confirm-mic", e); }
```
메서드 추가(`ResumeMicForConfirm` 위):
```csharp
        /// <summary>confirm 대기 중 마이크 부활 — 스피커에서 한마디가 끝난 뒤 1회. 패널이 닫혔으면 취소.</summary>
        void PumpConfirmMic()
        {
            if (!_confirmMicPending) return;
            if (!HasPendingConfirm) { _confirmMicPending = false; return; }
            var src = GameManager.Instance != null ? GameManager.Instance.AudioSource : null;
            if (src != null && src.isPlaying) return;       // 아직 말하는 중 — 에코 방지
            _confirmMicPending = false;
            ResumeMicForConfirm();
        }
```
`CancelPending`의 첫 줄에 `_confirmMicPending = false;` 추가.

- [ ] **Step 3: SettingController 3곳** — 설정창 열기 토글의 닫기 분기, `OnSettingsApply`(적용), `OnSettingsCancel`(취소)에서

기존
```csharp
                if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf)
                {
                    _panelManager.ResponseTextEnd(true);
                }
```
변경(3곳 동일)
```csharp
                // 발화 중이면 말풍선을 보존한다. 아니면 안내 문구만 닫는다 — isTalk=false: 마이크는
                // ResumeVoiceIfNoWindowLeft가 소유하므로 여기서 되살리지 않는다 (스펙 2026-09-02 §5-5, C7)
                if (_panelManager.Panels[(int)UISettingEnums.PanelsEnum.TalikngPanel].activeSelf && !_serverClient.HasActiveAnswer)
                {
                    _panelManager.ResponseTextEnd(false);
                }
```

- [ ] **Step 4: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" && git add Assets/Scripts/OpenMascotAI/Server/ServerClient.Jarvis.cs Assets/Scripts/OpenMascotAI/JarvisHost/JarvisHost.cs Assets/Scripts/OpenMascotAI/Server/SettingController.cs && git commit -q -F - <<'MSG'
fix(client/jarvis): "…작업 중"·confirm 질문은 일시 상태 텍스트, confirm 마이크 부활은 재생 종료 후, 설정창 닫기의 마이크 조기 해제 제거 (C2·C3·C7)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

### Task 15: 배치 컴파일 + EditMode 테스트

- [ ] **Step 1: 에디터가 프로젝트를 열고 있지 않은지 확인** — 열려 있으면 사용자에게 닫아 달라고 요청한 뒤 진행.

- [ ] **Step 2: 컴파일**

```bash
LOG="C:/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/3149f65c-0d93-4d36-bf50-a6fcff915766/scratchpad/unity-compile.log"
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -logFile "$LOG"; echo "exit=$?"; grep -c "error CS" "$LOG"
```
Expected: `exit=0`, `error CS` 0건. 오류가 있으면 `grep "error CS" "$LOG"`로 위치를 보고 해당 태스크 코드를 고친다(흔한 실수: `ResponseTextProcess` 반환형 변경으로 `void`를 기대한 람다, `_isWaitingForChatResult`에 대입하는 잔여 코드).

- [ ] **Step 3: EditMode 테스트**

```bash
XML="C:/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/3149f65c-0d93-4d36-bf50-a6fcff915766/scratchpad/editmode.xml"
LOG2="${XML%.xml}.log"
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -runTests -testPlatform EditMode -testResults "$XML" -logFile "$LOG2"; echo "exit=$?"
python - <<'PY'
import re,io,os
x=io.open(os.environ.get("XML") or r"C:/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/3149f65c-0d93-4d36-bf50-a6fcff915766/scratchpad/editmode.xml",encoding="utf-8").read()
m=re.search(r'<test-run[^>]*total="(\d+)"[^>]*passed="(\d+)"[^>]*failed="(\d+)"',x); print("total/passed/failed:",m.groups())
print(re.findall(r'<test-case[^>]*fullname="([^"]+)"[^>]*result="Failed"',x))
PY
```
Expected: failed 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 기존 서드파티)만. `ChatTurnLedgerTests` 11건·`WsOpParserTests` 7건 passed.

- [ ] **Step 4: 배치가 생성한 부산물 확인·커밋** — Unity가 `.meta`를 재작성했거나 새로 만든 파일이 있으면 포함:

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" && git status --short | head -20
```
`Assets/` 아래 변경만 `git add`하고(`Library/`·`Logs/`는 무시) 커밋:
```bash
git commit -q -F - <<'MSG'
chore(client): 배치 컴파일·EditMode 통과 부산물(.meta)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```
(변경이 없으면 이 단계는 건너뛴다.)

### Task 16: 마무리 — 스펙 갱신·PlayMode 인계

- [ ] **Step 1: 스펙에 구현 메모 추가** — `docs/superpowers/specs/2026-09-02-mode-concurrency-hardening-design.md` §7 앞에 절 추가:

```markdown
## 6-1. 구현 메모 (2026-09-02)

- 스펙 §5-3의 `ResponseTextEnd(bool, int? expectGen)`는 시그니처 변경 없이 `PanelManager.TextGen` 비교로 구현했다(안내 코루틴이 자기 토큰이 바뀌었으면 닫기·표정 복원을 건너뛴다).
- `LLMCancelled`은 `Exception` 파생 — `memory.run_pending_summary`의 기존 예외 처리(요약 실패 → 상태 불변·재시도)에 흡수된다.
- 큐 대기 chat 세대 번호(S1')는 `ConnInfo.chat_gen`(리더 증가) ↔ 큐 항목 `(op, data, gen)`(디스패처 비교)로 구현.
- 서버 pytest 신규 약 30건, 클라 EditMode `ChatTurnLedgerTests` 11건 + `WsOpParserTests` 2건.
```

- [ ] **Step 2: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI" && git add docs/superpowers/specs/2026-09-02-mode-concurrency-hardening-design.md && git commit -q -F - <<'MSG'
docs(spec): 동시 실행 충돌 대응 — 구현 메모(§6-1)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
MSG
```

- [ ] **Step 3: 사용자 인계** — 스펙 §7 PlayMode 체크리스트 8항목을 사용자에게 전달한다(실측은 사용자 협조). 병합 여부는 `superpowers:finishing-a-development-branch`로 결정한다.

---

## 자기 검토 결과

- **스펙 커버리지**: S1(Task 7 Step 6·9), S1'(Task 8), S2(Task 6·8), S3(Task 3·8), S4(Task 5·8), S5(Task 7 Step 10), req_id 프로토콜(Task 7·10·12), C1(Task 11·12 Step 4), C2(Task 11 Step 3·4, Task 14 Step 1·2), C3(Task 14 Step 2), C4(Task 12 Step 6·8), C5(Task 12 Step 8~10·12), C6(Task 10·12 Step 11), C7(Task 14 Step 3), C8(Task 13), EditMode POCO 테스트(Task 10), 서버 테스트(Task 2~8), 전체 회귀(Task 9·15).
- **타입 일관성**: `ChatTurnLedger.Register(float)→string` / `Resolve(string)→bool` / `Judge(string,int,string,float)→SegmentVerdict` / `EndTurn(string)` / `CancelCurrentTurn()` / `HardReset()` / `Expire(float)` / `CurrentTurnId` / `IsWaiting` — Task 10 정의와 Task 12 사용이 일치. `PanelManager.ShowTransientStatus(string)→int`, `ResponseTextClear()`, `TextGen` — Task 11 정의, Task 12·14 사용 일치. 서버 `send_chat_superseded(ws, req_id, error=)`·`send_bg_superseded(ws, op)`·`ws_error(ws, msg, code, req_id)` — Task 6·7 정의, Task 8 사용 일치. `handle_observe/handle_notification(..., conn_key="")` — Task 6 정의, Task 8 람다 일치. `ConnInfo(client_id, waiter_key)` 위치 인자 유지.
