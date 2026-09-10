# 선톡(리얼톡 발화·알림 반응) 문장 단위 스트리밍 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 리얼톡 관찰 발화와 알림(윈도우 토스트·카톡) 반응을 채팅과 같은 `chat_segment`/`chat_end` 파이프라인으로 문장 단위 재생한다. 스펙: `docs/superpowers/specs/2026-09-10-background-utterance-streaming-design.md`.

**Architecture:** 서버는 `chat.py`의 세그먼트 방출기를 새 모듈 `segment_stream.py`로 옮기고, 평문 스트림을 문장으로 잘라 방출·종결하는 `stream_plain_turn`을 그 옆에 둔다. 관찰·알림 핸들러는 `STREAM_CHAT`이 켜져 있으면 이 함수를 타고, 결과(`StreamOutcome`)로 기록·통계를 갱신한다. 관찰 발화 프롬프트는 JSON 대신 평문+`<pass>` 센티널로 바뀌며 단발 경로도 같은 프롬프트를 쓴다. 클라이언트는 `source` 필드로 배경 턴을 식별해 원장 승격 규칙 하나를 더하고, `chat_end(source≠chat)`로 관찰 잠금을 푼다.

**Tech Stack:** 서버 Python 3(FastAPI WebSocket, llama-server SSE, pytest — `OpenMascotAI_Server/venv/Scripts/python.exe -m pytest`), 클라 Unity 6000.3.5f2 C#(NUnit EditMode 배치 실행). 작업 디렉터리는 태스크마다 명시.

**서버 테스트 명령(공통):** `OpenMascotAI_Server/`에서 `venv/Scripts/python.exe -m pytest <경로> -q -p no:cacheprovider`.

**클라 EditMode 명령(공통):** `OpenMascotAI_Client/`에서
`"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Server.Protocol.Tests.ChatTurnLedgerTests" -testResults results.xml -logFile test.log` 뒤에
`grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1`. (`-quit` 금지.)

**커밋 규칙:** 태스크마다 커밋. 작업 트리에 이 작업과 무관한 수정(Live2D SDK 교체 등)이 있으므로 **파일을 명시해 `git add`** 한다. 커밋 메시지 끝에 세션 attribution 두 줄을 붙인다.

---

## 파일 구조

| 파일 | 역할 | 변경 |
|---|---|---|
| `OpenMascotAI_Server/Core/server/handlers/segment_stream.py` | `SegmentEmitter`(공용 방출기, `source` 필드), `StreamOutcome`, `stream_plain_turn`(평문 스트림 → 문장 방출 → `chat_end`), `CANCELLED_LOG_MARKER` | 신규 |
| `OpenMascotAI_Server/Core/server/handlers/chat.py` | `_SegmentEmitter`·`_CANCELLED_LOG_MARKER` 정의 삭제 → import | 수정 |
| `OpenMascotAI_Server/Core/ai/llm_handler.py` | `grammar` 페이로드 지원, `stream_plain_response` 제너레이터, `OBSERVE_SPEAK` 단발 경로 grammar 전환 | 수정 |
| `OpenMascotAI_Server/Core/ai/llm_prompts.py` | `SPEAK_PASS`·`SPEAK_GRAMMAR`·`is_speak_pass`, 발화 지침 1·4 평문화, `SPEAK_JSON_SCHEMA` 삭제 | 수정 |
| `OpenMascotAI_Server/Core/server/ws_loop.py` | `chat_cancel`이 `bg_sessions`도 취소 | 수정 |
| `OpenMascotAI_Server/Core/server/handlers/observe.py` | 발화 스트리밍 분기·결과 처리, 단발 경로 센티널 검사, 로그 표기 | 수정 |
| `OpenMascotAI_Server/Core/server/handlers/notification.py` | 스트리밍 분기·문장별 정리·결과 처리 | 수정 |
| `OpenMascotAI_Server/tests/server/test_segment_stream.py` | `stream_plain_turn` 단위 테스트 | 신규 |
| `OpenMascotAI_Server/tests/server/test_ws_observe_stream.py` | 관찰 발화 스트리밍 WS 테스트 | 신규 |
| `OpenMascotAI_Server/tests/server/test_ws_notification_stream.py` | 알림 스트리밍 WS 테스트 | 신규 |
| `OpenMascotAI_Server/tests/server/test_ws_observe.py`·`test_ws_notification.py`·`test_ws_loop_cancel.py`, `tests/ai/test_llm_handler.py`·`test_llm_prompts_observe.py` | 단발 경로 고정(`STREAM_CHAT=False`)·평문 발화·센티널·grammar·`chat_cancel` 반전 | 수정 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs` | `ChatSegment`·`ChatEnd`에 `source` | 수정 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs` | `Judge(source, busy)` 배경 승격 규칙, `IsBackground` | 수정 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs` | `OnChatSegment`·`OnChatEnd` 배선, `ReleaseObserveBusy` | 수정 |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs` | 배경 승격 테스트 5건 | 수정 |

설계 메모: 채팅 스트리밍 루프(`_handle_chat_streaming`·`_consume_jarvis_stream`)는 req_id 회계·사용자 로그·기억 추출이 얽혀 있어 **그대로 둔다**. 채팅·자비스·배경 셋이 공유하는 것은 `SegmentEmitter`이고, `stream_plain_turn`은 같은 프로듀서/큐/센티널 패턴으로 배경 전용 골격을 새로 만든다(스펙 §3-1의 "동작 불변·import만 변경" 요구를 이 형태로 충족한다).

---

### Task 1: `SegmentEmitter`를 `segment_stream.py`로 옮기고 `source` 필드 추가

**Files:**
- Create: `OpenMascotAI_Server/Core/server/handlers/segment_stream.py`
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat.py:262-313`
- Test: `OpenMascotAI_Server/tests/server/test_ws_chat_stream.py`

- [ ] **Step 1: 실패하는 테스트 추가** — `tests/server/test_ws_chat_stream.py` 끝에:

```python
def test_chat_segments_carry_source_chat(env):
    """스펙 2026-09-10 §3-2 — 채팅 턴의 세그먼트·종결 프레임은 source="chat"을 싣는다."""
    env.pieces.extend(["하나. ", "둘이다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert all(s["source"] == "chat" for s in ws.frames("chat_segment"))
    assert ws.frames("chat_end")[0]["source"] == "chat"
```

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_chat_stream.py::test_chat_segments_carry_source_chat -q -p no:cacheprovider` → FAIL (`KeyError: 'source'`).

- [ ] **Step 3: 새 모듈 작성** — `Core/server/handlers/segment_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/segment_stream.py
# 문장 단위 스트리밍 공용부 — 세그먼트 방출기(채팅·자비스·선톡 공유)와 평문 스트림 골격(선톡 전용).
# 스펙: docs/superpowers/specs/2026-09-10-background-utterance-streaming-design.md §3-1.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import re
import time

from fastapi import WebSocket

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import store_wav

logger = logging.getLogger("server.handlers")

# 중단된 턴의 로그 표식 줄 — 로그 창에서 "왜 짧게 끝났는지"가 보이게 한다. 프롬프트 히스토리에서는
# memory.strip_tool_summary가 걷어낸다([도구] 줄과 동일 취급).
CANCELLED_LOG_MARKER = memory.CANCELLED_MARKER_PREFIX + " 재생 중단 — 이후 내용은 전달되지 않았어요"


class SegmentEmitter:
    """한 턴(turn_id)의 문장 방출기 — 일반 채팅·자비스·선톡 스트리밍이 공유한다 (게이트 스펙 §3-2).

    감정 정책(§5): 첫 방출 문장에서 analyze_emotion 1회 → 턴 전체의 TTS 참조·세그먼트 표기 고정.
    취소·전송 실패 시 False를 돌려주고(전송 실패는 cancel_ev도 세운다) 이후 emit은 no-op이 된다.
    source(chat|observe|notification)는 클라 원장이 배경 턴 승격 규칙을 고르는 근거다(스펙 2026-09-10 §4-2).
    """

    def __init__(self, websocket: WebSocket, turn_id: str, cancel_ev, req_id: str = "",
                 source: str = "chat"):
        self._websocket = websocket
        self.turn_id = turn_id
        self.req_id = req_id     # 클라 대기 회계용 에코 (스펙 2026-09-02 §3) — 배경 턴은 빈 문자열
        self.source = source
        self._cancel_ev = cancel_ev
        self.emo = None          # 첫 방출 문장 감정 (None = 아직 없음)
        self.seq = 0
        self.emitted = []        # 실제로 나간 문장들 (로그·취소 범위)
        self.first_sent_at = None   # 첫 세그먼트 전송 시각(perf_counter) — 첫 소리 지연 지표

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
                "op": "chat_segment", "turn_id": self.turn_id, "req_id": self.req_id,
                "source": self.source, "seq": self.seq,
                "text": sent_text, "emotion": self.emo,
                "audio_filename": audio_filename, "audio_url": audio_url,
                "tts_enabled": server_config.TTS.TTS_MODE != 0,
            })
        except Exception:
            self._cancel_ev.set()     # 소켓이 죽었다 — 남은 파이프라인 중단
            return False
        if self.first_sent_at is None:
            self.first_sent_at = time.perf_counter()
        self.emitted.append(sent_text)
        self.seq += 1
        return True
```

- [ ] **Step 4: `chat.py` 정리** — 262~313행의 `_CANCELLED_LOG_MARKER = ...`와 `class _SegmentEmitter` 전체를 삭제하고, import 블록(`from Core.server.stream_session import stream_sessions` 아래)에 추가:

```python
from Core.server.handlers.segment_stream import SegmentEmitter, CANCELLED_LOG_MARKER
```

파일 안의 `_SegmentEmitter(` 2곳(361·976행 부근)을 `SegmentEmitter(`로, `_CANCELLED_LOG_MARKER` 2곳(418·1073행 부근)을 `CANCELLED_LOG_MARKER`로 바꾼다. `chat_end` 전송 2곳(일반 경로 `"op": "chat_end", "turn_id": turn_id, ...` 와 자비스 경로)에 `"source": "chat",`을 추가한다. `chat.py`에서 더 이상 쓰지 않는 import(`analyze_emotion`·`text_to_speech`·`store_wav`·`re`)는 다른 함수(`_finalize_chat`)가 여전히 쓰므로 **그대로 둔다**.

주의: `tests/server/test_ws_chat_stream.py`는 `chat.analyze_emotion`·`chat.text_to_speech`·`chat.store_wav`를 monkeypatch한다. 방출기가 `segment_stream` 모듈의 이름을 보게 되므로 기존 테스트가 깨진다. `tests/server/test_ws_chat_stream.py`·`test_ws_chat_jarvis_stream.py`·`test_ws_chat_web_tools.py`의 monkeypatch 대상을 확인해, 방출기 경유(`analyze_emotion`·`text_to_speech`·`store_wav`)는 `segment_stream` 모듈에도 같이 패치한다. 예(`test_ws_chat_stream.py` env 픽스처):

```python
import Core.server.handlers.segment_stream as segment_stream
...
    monkeypatch.setattr(chat, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(segment_stream, "analyze_emotion", fake_emotion)
    monkeypatch.setattr(chat, "text_to_speech", fake_tts)
    monkeypatch.setattr(segment_stream, "text_to_speech", fake_tts)
    monkeypatch.setattr(chat, "store_wav", fake_store)
    monkeypatch.setattr(segment_stream, "store_wav", fake_store)
```

(람다를 변수로 빼서 두 곳에 같은 객체를 넣는다.) 세 테스트 파일 모두에 같은 처리.

- [ ] **Step 5: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_chat_stream.py tests/server/test_ws_chat_jarvis_stream.py tests/server/test_ws_chat_web_tools.py tests/db/test_memory.py -q -p no:cacheprovider` → 전부 PASS. `venv/Scripts/python.exe -c "import Core.server.app"` OK.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/segment_stream.py OpenMascotAI_Server/Core/server/handlers/chat.py OpenMascotAI_Server/tests/server/test_ws_chat_stream.py OpenMascotAI_Server/tests/server/test_ws_chat_jarvis_stream.py OpenMascotAI_Server/tests/server/test_ws_chat_web_tools.py
git commit -m "refactor(stream): 세그먼트 방출기를 segment_stream 모듈로 분리 + chat_segment/chat_end source 필드(스펙 2026-09-10 §3-1·§3-2)"
```

---

### Task 2: `stream_plain_turn` — 평문 스트림 골격(홀드백·이중 타임아웃·종결)

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/segment_stream.py`
- Test: `OpenMascotAI_Server/tests/server/test_segment_stream.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/server/test_segment_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_segment_stream.py
# stream_plain_turn(스펙 2026-09-10 §3-1) — 문장 방출·센티널 홀드백·취소·이중 타임아웃·후처리·종결 프레임.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
import time
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.segment_stream as ss
from Core.server.stream_session import bg_sessions


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    emotions = []
    queue = ["happy", "sad"]

    def fake_emotion(text):
        emotions.append(text)
        return queue[min(len(emotions) - 1, len(queue) - 1)]

    monkeypatch.setattr(ss, "analyze_emotion", fake_emotion)
    tts = []
    monkeypatch.setattr(ss, "text_to_speech", lambda t, e: tts.append((t, e)) or b"WAV")
    monkeypatch.setattr(ss, "store_wav", lambda b, h: ("seg.wav", "http://x/seg.wav"))
    yield SimpleNamespace(emotions=emotions, tts=tts)
    bg_sessions.cancel("c1")


def _gen(pieces, cancel=None):
    """조각 목록을 흘리는 가짜 LLM 스트림. threading.Event 항목은 세트될 때까지 대기(취소·타임아웃 시험용),
    Exception 항목은 그 자리에서 raise, float 항목은 그만큼 sleep."""
    def gen():
        for p in pieces:
            if cancel is not None and cancel.is_set():
                return
            if isinstance(p, Exception):
                raise p
            if isinstance(p, threading.Event):
                p.wait(5)
                continue
            if isinstance(p, float):
                time.sleep(p)
                continue
            yield p
    return gen()


def _run(ws, pieces, *, source="observe", sentinel=None, first=15.0, wall=30.0,
         postprocess=None, during=None):
    turn = bg_sessions.begin("c1")
    cancel = turn[1]

    async def go():
        task = asyncio.create_task(ss.stream_plain_turn(
            ws, "c1", bg_sessions, turn, _gen(pieces, cancel), source=source,
            holdback_sentinel=sentinel, first_deadline=first, wall_deadline=wall,
            postprocess=postprocess))
        if during:
            await during(cancel)
        return await task
    return asyncio.run(go())


def test_two_sentences_emit_segments_and_end(env):
    ws = FakeWebSocket()
    out = _run(ws, ["첫 문장입니다! ", "둘째 문장입니다."])
    segs = ws.frames("chat_segment")
    assert [s["seq"] for s in segs] == [0, 1]
    assert [s["text"] for s in segs] == ["첫 문장입니다!", "둘째 문장입니다."]
    assert all(s["source"] == "observe" and s["req_id"] == "" for s in segs)
    assert all(s["emotion"] == "happy" for s in segs)          # 첫 문장 감정 고정
    end = ws.frames("chat_end")[0]
    assert end["source"] == "observe" and end["segments"] == 2 and end["error"] == ""
    assert end["emotion"] == "sad"                              # 전문 재분석
    assert end["llm_response"] == "첫 문장입니다! 둘째 문장입니다."
    assert out.emitted == ["첫 문장입니다!", "둘째 문장입니다."]
    assert out.full_text == "첫 문장입니다! 둘째 문장입니다." and out.final_emo == "sad"
    assert not out.cancelled and not out.declined and not out.timed_out and out.error is None
    assert out.first_ms is not None and out.first_ms >= 0
    assert bg_sessions.cancel("c1") is False                    # 세션이 정리됐다


def test_sentinel_declines_without_frames(env):
    ws = FakeWebSocket()
    out = _run(ws, ["<pa", "ss>"], sentinel="<pass>")
    assert ws.sent == [] and out.declined and out.emitted == []


def test_sentinel_with_trailing_noise_still_declines(env):
    ws = FakeWebSocket()
    out = _run(ws, ["<pass>.", " 더 있음"], sentinel="<pass>")
    assert ws.sent == [] and out.declined


def test_non_sentinel_angle_start_is_emitted(env):
    ws = FakeWebSocket()
    out = _run(ws, ["<par", "ty> 가자!"], sentinel="<pass>")
    assert [s["text"] for s in ws.frames("chat_segment")] == ["<party> 가자!"]
    assert not out.declined


def test_short_utterance_under_sentinel_length_is_emitted(env):
    ws = FakeWebSocket()
    out = _run(ws, ["응."], sentinel="<pass>")
    assert [s["text"] for s in ws.frames("chat_segment")] == ["응."]
    assert out.emitted == ["응."] and not out.declined


def test_cancel_after_first_sentence_ends_with_cancelled(env):
    gate = threading.Event()
    ws = FakeWebSocket()

    async def during(cancel):
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        cancel.set()
        gate.set()

    out = _run(ws, ["첫 문장. ", gate, "둘째 문장."], during=during)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled" and end["segments"] == 1
    assert out.cancelled and out.emitted == ["첫 문장."] and out.full_text == "첫 문장."


def test_cancel_before_any_sentence_sends_nothing(env):
    gate = threading.Event()
    ws = FakeWebSocket()

    async def during(cancel):
        await asyncio.sleep(0.05)
        cancel.set()
        gate.set()

    out = _run(ws, [gate, "늦은 문장."], during=during)
    assert ws.sent == [] and out.cancelled and out.emitted == []


def test_first_deadline_before_any_sentence(env):
    ws = FakeWebSocket()
    out = _run(ws, [0.6, "늦은 문장."], first=0.2, wall=5.0)
    assert ws.sent == [] and out.timed_out and not out.cancelled and out.emitted == []


def test_wall_deadline_after_first_sentence(env):
    ws = FakeWebSocket()
    out = _run(ws, ["첫 문장. ", 0.6, "둘째 문장."], first=5.0, wall=0.3)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "timeout" and end["segments"] == 1
    assert out.timed_out and out.emitted == ["첫 문장."]


def test_postprocess_can_clean_or_drop_sentence(env):
    ws = FakeWebSocket()
    out = _run(ws, ["Lucia: 안녕! ", "삭제할 문장."],
               postprocess=lambda s: "" if "삭제" in s else s.replace("Lucia:", "").strip())
    assert [s["text"] for s in ws.frames("chat_segment")] == ["안녕!"]
    assert out.full_text == "안녕!"


def test_stream_error_after_first_sentence_reports_error(env):
    ws = FakeWebSocket()
    out = _run(ws, ["첫 문장. ", RuntimeError("boom")])
    end = ws.frames("chat_end")[0]
    assert end["error"] == "boom" and end["segments"] == 1
    assert isinstance(out.error, RuntimeError) and out.emitted == ["첫 문장."]


def test_stream_error_before_any_sentence_sends_nothing(env):
    ws = FakeWebSocket()
    out = _run(ws, [RuntimeError("boom")])
    assert ws.sent == [] and isinstance(out.error, RuntimeError) and out.emitted == []


def test_tts_off_sends_text_only(env, monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    ws = FakeWebSocket()
    _run(ws, ["소리 없는 문장."])
    seg = ws.frames("chat_segment")[0]
    assert seg["audio_filename"] == "" and seg["tts_enabled"] is False and env.tts == []
```

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_segment_stream.py -q -p no:cacheprovider` → FAIL (`AttributeError: ... has no attribute 'stream_plain_turn'`).

- [ ] **Step 3: 구현** — `segment_stream.py`에 import 추가(`import queue`, `import threading`, `from dataclasses import dataclass, field`, `from typing import Optional`, `from Core.ai.sentence_splitter import SentenceSplitter`) 후 파일 끝에:

```python
@dataclass
class StreamOutcome:
    """stream_plain_turn의 결과 — 호출자(관찰·알림)가 기록·통계·no-op 프레임을 결정하는 재료."""
    emitted: list = field(default_factory=list)   # 실제로 나간 문장
    full_text: str = ""        # 방출 문장 이어붙임(방출 0건이면 "")
    final_emo: str = "neutral"  # 전문 재분석 감정(전문 없으면 첫 문장 감정, 그것도 없으면 neutral)
    cancelled: bool = False    # 외부 취소(새 chat·chat_cancel·WS 종료)
    declined: bool = False     # 센티널로 끝남(프레임 0건)
    timed_out: bool = False    # first/wall 마감 초과
    error: Optional[Exception] = None
    first_ms: Optional[float] = None   # 시작 → 첫 세그먼트 전송(ms). 방출 0건이면 None
    total_ms: float = 0.0


# 소비자가 큐를 살피는 주기 — 마감 판정과 취소 전파가 이 간격 안에서 이루어진다.
_POLL_SEC = 0.1


def _get(q: "queue.Queue", timeout: float):
    try:
        return q.get(timeout=timeout)
    except queue.Empty:
        return None


async def stream_plain_turn(websocket: WebSocket, conn_key: str, sessions, turn, gen, *, source: str,
                            holdback_sentinel: Optional[str] = None,
                            first_deadline: float = 15.0, wall_deadline: float = 30.0,
                            postprocess=None) -> StreamOutcome:
    """평문 조각 제너레이터 → 문장 분리 → SegmentEmitter → chat_end (스펙 2026-09-10 §3-1).

    - turn=(turn_id, cancel_ev)는 호출자가 sessions.begin으로 연 것. 종료 시 sessions.end.
    - holdback_sentinel: 누적 앞 len(sentinel)자가 센티널이면 declined — 프레임을 하나도 보내지 않는다.
      스트림이 그 길이 전에 끝나면 그대로 방출한다.
    - first_deadline: 센티널 판정 또는 첫 세그먼트 전송까지. wall_deadline: 스트림 전체.
      초과 시 cancel_ev를 세워 생성을 끊고, 방출분까지로 종결(timed_out=True).
    - chat_end는 방출 1건 이상일 때만 보낸다. 방출 0건(declined·취소·타임아웃·오류·빈 전문)은 프레임을
      보내지 않고 호출자가 should_speak=False 프레임으로 클라 잠금을 푼다.
    - postprocess(sentence)->str: 문장별 정리 훅. 빈 문자열이 되면 그 문장은 방출하지 않는다.
    """
    turn_id, cancel_ev = turn
    q: queue.Queue = queue.Queue()
    started = time.perf_counter()

    def producer():
        splitter = SentenceSplitter()
        held = ""
        deciding = holdback_sentinel is not None
        declined = False
        err = None
        try:
            for piece in gen:
                if deciding:
                    held += piece
                    if len(held.lstrip()) < len(holdback_sentinel):
                        continue
                    deciding = False
                    if held.lstrip().startswith(holdback_sentinel):
                        declined = True
                        break
                    piece = held
                for s in splitter.feed(piece):
                    q.put(("sent", s))
                if cancel_ev.is_set():
                    break
            if deciding and held.strip():
                # 센티널 길이 전에 끝난 짧은 한마디 — 그대로 방출
                for s in splitter.feed(held):
                    q.put(("sent", s))
            if not declined:
                tail = splitter.flush()
                if tail:
                    q.put(("sent", tail))
        except Exception as e:
            err = e
        finally:
            try:
                gen.close()     # model_lock 해제 보장 (제너레이터 미소진 케이스)
            except Exception as close_err:
                logger.warning(f"⚠️ [BG-STREAM] 제너레이터 close 실패: {close_err}")
            # done 센티널은 어떤 경우에도 반드시 들어가야 한다 — 소비자 영구 블록 방지
            q.put(("done", (err, declined)))

    threading.Thread(target=producer, daemon=True).start()

    emitter = SegmentEmitter(websocket, turn_id, cancel_ev, source=source)
    stream_err = None
    declined = False
    timed_out = False
    try:
        while True:
            item = await asyncio.to_thread(_get, q, _POLL_SEC)
            if item is None:
                if not timed_out and not cancel_ev.is_set():
                    elapsed = time.perf_counter() - started
                    limit = first_deadline if emitter.seq == 0 else wall_deadline
                    if elapsed >= limit:
                        timed_out = True
                        cancel_ev.set()       # 생성 중단 — done 센티널은 그래도 온다
                continue
            kind, val = item
            if kind == "done":
                stream_err, declined = val
                break
            if cancel_ev.is_set():
                continue    # 취소·타임아웃 — done 센티널까지 큐만 비운다
            sentence = postprocess(val) if postprocess is not None else val
            if not sentence or not sentence.strip():
                continue
            await emitter.emit(sentence)
    except BaseException:
        cancel_ev.set()     # 오류·태스크 취소 — 프로듀서와 LLM 스트림도 같이 세운다
        raise
    finally:
        sessions.end(conn_key, turn_id)

    cancelled = cancel_ev.is_set() and not timed_out
    full_text = " ".join(emitter.emitted)
    final_emo = emitter.emo or "neutral"
    if full_text:
        try:
            final_emo = await asyncio.to_thread(analyze_emotion, full_text)
        except Exception as e:
            logger.warning(f"⚠️ [BG-STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")
        error = ("cancelled" if cancelled else "timeout" if timed_out
                 else "" if stream_err is None else str(stream_err))
        try:
            await websocket.send_json({
                "op": "chat_end", "turn_id": turn_id, "req_id": "", "source": source,
                "llm_response": full_text, "emotion": final_emo,
                "segments": emitter.seq, "error": error,
            })
        except Exception:
            pass

    total_ms = (time.perf_counter() - started) * 1000.0
    first_ms = None if emitter.first_sent_at is None else (emitter.first_sent_at - started) * 1000.0
    return StreamOutcome(emitted=list(emitter.emitted), full_text=full_text, final_emo=final_emo,
                         cancelled=cancelled, declined=declined, timed_out=timed_out,
                         error=stream_err, first_ms=first_ms, total_ms=total_ms)
```

- [ ] **Step 4: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_segment_stream.py -q -p no:cacheprovider` → 13 passed. 타임아웃 테스트가 흔들리면 `_gen`의 sleep 값(0.6)과 마감(0.2/0.3) 간격을 유지한 채 값을 키운다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/segment_stream.py OpenMascotAI_Server/tests/server/test_segment_stream.py
git commit -m "feat(stream): stream_plain_turn — 평문 스트림 문장 방출·<pass> 홀드백·이중 타임아웃·chat_end 종결(스펙 2026-09-10 §3-1)"
```

---

### Task 3: `llm_handler` — `grammar` 페이로드와 `stream_plain_response`

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_handler.py:459-603, 616-624, 657-690`
- Modify: `OpenMascotAI_Server/Core/ai/llm_prompts.py:118-124`
- Test: `OpenMascotAI_Server/tests/ai/test_llm_handler.py`

- [ ] **Step 1: 실패하는 테스트** — `tests/ai/test_llm_handler.py`의 `test_observe_speak_request_keeps_lora_uses_speak_schema_and_history`를 아래로 교체하고, 그 뒤에 스트리밍 테스트 2건을 추가:

```python
def test_observe_speak_request_keeps_lora_uses_grammar_and_history(monkeypatch):
    """OBSERVE_SPEAK(단발 경로)는 페르소나 LoRA를 유지하고, JSON 스키마 대신 평문+<pass> 문법·관찰 슬롯·
    서버 기본 온도를 쓴다(스펙 2026-09-10 §3-4)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(llm_handler, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    captured = _capture_payload(monkeypatch, "안녕")
    out = llm_handler.generate_llm_response(
        "[지금 활동]\n…", [{"role": "assistant", "content": "예전 말"}],
        llm_handler.InputTypeValue.OBSERVE_SPEAK, "")
    req = captured["req"]
    assert out == "안녕"
    assert "lora" not in req
    assert "json_schema" not in req
    assert req["grammar"] == llm_prompts.SPEAK_GRAMMAR
    assert req["id_slot"] == llm_handler.SLOT_OBSERVE
    assert "temperature" not in req
    assert req["messages"][1] == {"role": "assistant", "content": "예전 말"}
    assert all(isinstance(m["content"], str) for m in req["messages"])   # 이미지 없음(텍스트 전용)
    assert "chat_template_kwargs" in req and req["chat_template_kwargs"]["enable_thinking"] is False
    assert req["max_tokens"] <= server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS


def test_stream_plain_response_payload_and_pieces(monkeypatch):
    """stream_plain_response(스펙 2026-09-10 §3-4) — stream:true·grammar·슬롯·토큰 상한·think 끔, content 델타만 yield."""
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = {}

    def fake_deltas(payload, meta=None, cancel=None):
        captured["req"] = payload
        captured["cancel"] = cancel
        yield {"content": "안녕"}
        yield {"role": "assistant"}          # content 없는 델타는 건너뛴다
        yield {"content": "하세요."}

    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", fake_deltas)
    ev = threading.Event()
    pieces = list(llm_handler.stream_plain_response(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}],
        id_slot=llm_handler.SLOT_MISC, max_response_tokens=64, cancel=ev, grammar="root ::= \"x\""))
    req = captured["req"]
    assert pieces == ["안녕", "하세요."]
    assert req["stream"] is True and req["grammar"] == 'root ::= "x"'
    assert req["id_slot"] == llm_handler.SLOT_MISC and req["max_tokens"] <= 64
    assert req["chat_template_kwargs"]["enable_thinking"] is False
    assert "json_schema" not in req and "lora" not in req
    assert captured["cancel"] is ev        # 프롬프트 평가 중 취소도 SSE 리더가 본다


def test_stream_plain_response_stops_at_cancel(monkeypatch):
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    ev = threading.Event()

    def fake_deltas(payload, meta=None, cancel=None):
        yield {"content": "하나. "}
        ev.set()
        yield {"content": "둘."}

    monkeypatch.setattr(llm_handler, "_stream_llm_sse_deltas", fake_deltas)
    gen = llm_handler.stream_plain_response(
        [{"role": "user", "content": "u"}], id_slot=llm_handler.SLOT_OBSERVE,
        max_response_tokens=64, cancel=ev)
    assert list(gen) == ["하나. "]
```

파일 상단에 `import threading`이 없으면 추가. `_capture_payload`·`_set_persona`는 같은 파일의 기존 헬퍼다.

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/ai/test_llm_handler.py -q -p no:cacheprovider -k "observe_speak or stream_plain"` → FAIL (`SPEAK_GRAMMAR` 없음 / `stream_plain_response` 없음).

- [ ] **Step 3: `llm_prompts.py` — 스키마를 문법으로 교체** — 118~124행의 `SPEAK_JSON_SCHEMA` 블록을 아래로 교체:

```python
# 발화 호출(§6-3, 스펙 2026-09-10 §3-5) — 평문 한 줄 또는 침묵 토큰. JSON 스키마는 폐기했다(스트리밍 불가).
SPEAK_PASS = "<pass>"
# GBNF: 출력이 '<'로 시작하면 센티널뿐이고, 평문은 개행 없는 한 줄이다.
SPEAK_GRAMMAR = 'root ::= "<pass>" | [^<\\n] [^\\n]*'


def is_speak_pass(text) -> bool:
    """발화 전문(strip 뒤)이 침묵 토큰으로 시작하면 참 — 뒤에 잡음이 붙어도 앞부분만 본다. 빈 응답도 참."""
    s = str(text or "").strip()
    return not s or s.startswith(SPEAK_PASS)
```

- [ ] **Step 4: `llm_handler.py` — grammar 지원과 스트리밍 제너레이터**

(a) import 블록의 `SPEAK_JSON_SCHEMA,` → `SPEAK_GRAMMAR,`.

(b) `_prepare_llm_payload` 시그니처에 `grammar: Optional[str] = None` 추가(마지막 인자), 본문 `if json_schema:` 블록 아래에:

```python
    if grammar:
        payload["grammar"] = grammar
```

(c) `_execute_llm_request` 시그니처에 `grammar: Optional[str] = None` 추가하고 `_prepare_llm_payload(...)` 호출에 `grammar=grammar` 전달.

(d) `OBSERVE_SPEAK` 분기(616~624행) 교체:

```python
    # 🟢 [1-b] 관찰 발화(단발 경로): 페르소나·LoRA 유지, 텍스트 전용, 평문+<pass> 문법(스펙 2026-09-10 §3-4)
    elif inputType == InputTypeValue.OBSERVE_SPEAK:
        messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level)
        return _execute_llm_request(messages, image_paths=None, use_think=False,
                                    grammar=SPEAK_GRAMMAR,
                                    id_slot=SLOT_OBSERVE,
                                    max_response_tokens=server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS,
                                    cancel=cancel)
```

(e) `generate_chat_response_stream` 바로 아래에 추가:

```python
def stream_plain_response(messages, *, id_slot: int, max_response_tokens: int, cancel=None,
                          image_paths: Optional[List[str]] = None, grammar: Optional[str] = None,
                          lora_off: bool = False):
    """선톡(관찰 발화·알림) 전용 평문 스트리밍 — content 델타를 순서대로 yield한다(스펙 2026-09-10 §3-4).

    - think 끔, json_schema 없음. grammar가 있으면 GBNF로 출력 형태를 강제한다.
    - cancel(threading.Event)은 델타 경계와 프롬프트 평가 대기(SSE 리더 워처) 양쪽에서 본다.
    - model_lock은 제너레이터 소진(또는 close)까지 보유 — 호출자는 반드시 끝까지 소비하거나 close.
    """
    payload = _prepare_llm_payload(messages, image_paths, use_think=False, id_slot=id_slot,
                                   lora_off=lora_off, max_response_tokens=max_response_tokens,
                                   grammar=grammar)
    payload["stream"] = True
    print(f"🚀 LLM 평문 스트리밍 요청 시작 (Model: {LLAMA_SERVER_MODEL} | slot={id_slot})")

    think = _ThinkFilter(False)
    with model_lock:
        if cancel is not None and cancel.is_set():
            return
        for delta in _stream_llm_sse_deltas(payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            piece = delta.get("content") or ""
            if not piece:
                continue
            out = think.feed(piece)
            if out:
                yield out
    tail = think.flush()
    if tail:
        yield tail
```

- [ ] **Step 5: 프롬프트 테스트 갱신** — `tests/ai/test_llm_prompts_observe.py`의 `test_speak_schema`를 교체:

```python
def test_speak_grammar_and_pass_helper():
    assert llm_prompts.SPEAK_PASS == "<pass>"
    assert llm_prompts.SPEAK_GRAMMAR == 'root ::= "<pass>" | [^<\\n] [^\\n]*'
    assert llm_prompts.is_speak_pass("<pass>") and llm_prompts.is_speak_pass("  <pass>.") \
        and llm_prompts.is_speak_pass("") and llm_prompts.is_speak_pass(None)
    assert not llm_prompts.is_speak_pass("<party> 가자!") and not llm_prompts.is_speak_pass("안녕")
    assert not hasattr(llm_prompts, "SPEAK_JSON_SCHEMA")
```

- [ ] **Step 6: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/ai -q -p no:cacheprovider` → 전부 PASS(프롬프트 문구 테스트 `test_speak_system_allows_empty_utterance_and_forbids_invention`은 Task 4에서 다룬다 — 이 시점엔 아직 통과해야 한다).

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/llm_handler.py OpenMascotAI_Server/Core/ai/llm_prompts.py OpenMascotAI_Server/tests/ai/test_llm_handler.py OpenMascotAI_Server/tests/ai/test_llm_prompts_observe.py
git commit -m "feat(llm): stream_plain_response(선톡 평문 스트리밍) + grammar 페이로드, 관찰 발화 JSON 스키마 → <pass> 문법(스펙 2026-09-10 §3-4)"
```

---

### Task 4: 관찰 발화 프롬프트 평문화

**Files:**
- Modify: `OpenMascotAI_Server/Core/ai/llm_prompts.py:200-231`
- Test: `OpenMascotAI_Server/tests/ai/test_llm_prompts_observe.py`

- [ ] **Step 1: 실패하는 테스트** — `test_speak_system_allows_empty_utterance_and_forbids_invention`(130행 부근)을 교체:

```python
def test_speak_system_plain_text_and_pass_sentinel(monkeypatch):
    """발화 지침(스펙 2026-09-10 §3-5): 평문 한 문장, 따옴표·JSON 금지, 참기는 정확히 <pass>. 참기 조건 3개 유지."""
    _set_persona(monkeypatch)
    system = llm_prompts._build_observe_speak_messages("x", [])[0]["content"]
    assert "평문으로" in system and "한 문장" in system and "JSON" in system
    assert "정확히 <pass>만" in system
    assert "'utterance'" not in system and "빈 문자열" not in system
    assert "지어내지" in system
    assert "(가)" in system and "(나)" in system and "(다)" in system
```

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/ai/test_llm_prompts_observe.py -q -p no:cacheprovider -k plain_text` → FAIL.

- [ ] **Step 3: 지침 1·4 교체** — `_build_observe_speak_messages`의 `instruction` 안에서:

1번 문장을
```python
        "1. [직전 활동]과 [지금 활동]을 보고, 옆에서 지켜보던 캐릭터로서 건넬 한마디를 한국어 한 문장으로 "
        "평문으로 씁니다. 따옴표·JSON·이름 접두 없이 말 자체만 출력합니다. [현재 시간]이 어울릴 때만 "
        "자연스럽게 반영합니다.\n"
```
4번 문장을
```python
        "4. 참으려면 다른 말 없이 정확히 <pass>만 출력합니다. 다음 중 하나라도 해당하면 <pass>를 냅니다 "
        "— (가) [마지막 발화]가 방금이다, (나) 지금 활동에 대해 이미 말했다, (다) 대화 기록의 최근 발언과 "
        "의미가 겹친다. [마지막 발화]가 \"없음\"이면 아직 한 번도 말하지 않았다는 뜻이므로 이 조건에 걸리지 "
        "않습니다.\n"
```
로 바꾼다. 2·3번과 docstring은 그대로.

- [ ] **Step 4: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/ai/test_llm_prompts_observe.py -q -p no:cacheprovider` → PASS. 다른 테스트가 `'utterance'` 문자열을 기대하면 그 기대만 평문 문구로 고친다(`grep -n utterance tests/ai/test_llm_prompts_observe.py`).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/ai/llm_prompts.py OpenMascotAI_Server/tests/ai/test_llm_prompts_observe.py
git commit -m "feat(observe): 관찰 발화 지침 평문화 — 한 문장 평문, 참기는 정확히 <pass>(스펙 2026-09-10 §3-5)"
```

---

### Task 5: `chat_cancel`이 배경 턴도 끊는다

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/ws_loop.py:104-116`
- Test: `OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py:124-131`

- [ ] **Step 1: 테스트 반전** — `test_chat_cancel_does_not_touch_bg_session`을 교체:

```python
def test_chat_cancel_cancels_bg_session():
    """사용자 중단(chat_cancel)은 진행 중 선톡(관찰·알림) 턴도 끊는다 — 재생 중인 것이 무엇이든 멈춘다
    (스펙 2026-09-10 §3-3)."""
    conn = ws_loop.ConnInfo("cid", "cid:t7")
    _, bg_ev = bg_sessions.begin(conn.waiter_key)
    ws = FakeWS([json.dumps({"op": "chat_cancel", "data": {}})])
    asyncio.run(ws_loop._reader(ws, conn, asyncio.Queue()))
    assert bg_ev.is_set()
    assert bg_sessions.cancel(conn.waiter_key) is False     # 레지스트리에서도 빠졌다
```

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_loop_cancel.py -q -p no:cacheprovider -k cancels_bg` → FAIL.

- [ ] **Step 3: 구현** — `ws_loop.py`의 `chat_cancel` 블록, `n = tool_waiter.preempt(...)` 앞에:

```python
                # 선톡(관찰·알림) 스트리밍 턴도 끊는다 — 사용자 중단 = 재생 중인 것이 무엇이든 멈춤(스펙 2026-09-10 §3-3)
                if bg_sessions.cancel(conn.waiter_key):
                    logger.info(f"[BG] chat_cancel — 진행 중 선톡 턴 취소 (conn={conn.waiter_key})")
```

파일 상단 주석(8~9행)의 "chat_cancel(사용자 중단)은 건드리지 않는다"류 문구와 `stream_session.py`의 `bg_sessions` 주석("chat_cancel(사용자 중단)은 건드리지 않는다")을 "chat_cancel도 끊는다(2026-09-10)"로 고친다.

- [ ] **Step 4: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_loop_cancel.py -q -p no:cacheprovider` → PASS.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/ws_loop.py OpenMascotAI_Server/Core/server/stream_session.py OpenMascotAI_Server/tests/server/test_ws_loop_cancel.py
git commit -m "feat(ws): chat_cancel이 선톡(bg_sessions) 턴도 취소(스펙 2026-09-10 §3-3)"
```

---

### Task 6: 관찰 핸들러 — 단발 경로 센티널 전환 + 기존 테스트 고정

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/observe.py:394-402`
- Test: `OpenMascotAI_Server/tests/server/test_ws_observe.py`

- [ ] **Step 1: 기존 테스트를 평문·센티널로 전환** — 스크래치패드에 `patch_observe_tests.py`를 만들어 실행(heredoc 금지 — 파일로 작성):

```python
import re
p = "tests/server/test_ws_observe.py"
s = open(p, encoding="utf-8").read()
s = s.replace("""speak='{"utterance": ""}'""", "speak='<pass>'")
s = re.sub(r"""speak='\{"utterance": "([^"]*)"\}'""", r"speak='\1'", s)
s = s.replace('speak=\'{"utterance": "오, 코드 짜시네요!"}\'', "speak='오, 코드 짜시네요!'")
# 단발 경로 고정 — 이 파일은 STREAM_CHAT=False(레거시) 경로를 검증한다
s = s.replace('    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)\n    monkeypatch.setattr(handlers.observe, "analyze_emotion"',
              '    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)\n    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)\n    monkeypatch.setattr(handlers.observe, "analyze_emotion"')
s = s.replace("def test_speak_declined_with_empty_utterance_keeps_last_spoken",
              "def test_speak_declined_with_pass_sentinel_keeps_last_spoken")
# JSON 파싱 실패 케이스는 사라졌다 — 발화 호출 예외가 error:speak로 가는지로 바꾼다
s = s.replace('''def test_speak_failure_keeps_timeline_and_last_spoken(observe_env, monkeypatch):
    _two_stage_llm(monkeypatch, speak="JSON 아님")''',
              '''def test_speak_failure_keeps_timeline_and_last_spoken(observe_env, monkeypatch):
    def boom():
        raise RuntimeError("boom")
    _two_stage_llm(monkeypatch, speak=boom)''')
open(p, "w", encoding="utf-8").write(s)
print(s.count("utterance"))
```

실행: `venv/Scripts/python.exe <scratchpad>/patch_observe_tests.py` → 남은 `utterance` 수가 0인지 확인(`callable(speak)`로 JSON을 만드는 곳이 있으면 손으로 평문화). `_two_stage_llm`의 기본값 `speak='{"utterance": "오, 코드 짜시네요!"}'`가 `speak='오, 코드 짜시네요!'`로 바뀌었는지 확인.

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py -q -p no:cacheprovider` → 발화 관련 테스트 FAIL(핸들러가 아직 JSON 파싱을 기대).

- [ ] **Step 3: 단발 경로 구현** — `observe.py`에서 `speak_res = _parse_json_object(speak_raw)` ~ `utterance = str(speak_res.get("utterance") or "").strip()` 블록을 교체:

```python
        if is_speak_pass(speak_raw):
            stats["declined"] += 1
            log("declined", llm_ms=llm_ms, speak_ms=speak_ms, speak="declined")
            _log_speak_stats(client_id, stats)
            await reply_noop("declined")
            return
        utterance = str(speak_raw).strip()
```

(기존의 `if speak_res is None:` error:speak 분기와 `if not utterance:` declined 분기는 이 교체로 없어진다.) import에 `from Core.ai.llm_prompts import SPEAK_LEVELS, SPEAK_PASS, is_speak_pass`.

발화 호출의 `try: speak_raw = await asyncio.wait_for(...)` 블록에 예외 분기를 하나 더 둔다(`except LLMCancelled:` 아래) — 발화 호출이 죽어도 틱은 error:speak로 끝나고 타임라인·마지막 발화는 유지된다:

```python
            except Exception as e:
                logger.warning(f"⚠️ Observe: 발화 LLM 실패 ({e}). 발화 생략, 마지막 발화 미갱신.")
                log("error:speak", llm_ms=llm_ms, speak_ms=speak_ms, speak="asked")
                _log_speak_stats(client_id, stats)
                await reply_noop("error:speak")
                return
```

- [ ] **Step 4: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe.py -q -p no:cacheprovider` → 전부 PASS.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/observe.py OpenMascotAI_Server/tests/server/test_ws_observe.py
git commit -m "feat(observe): 단발 경로 발화를 평문+<pass> 센티널로 전환, 기존 테스트 STREAM_CHAT=False 고정(스펙 2026-09-10 §3-6)"
```

---

### Task 7: 관찰 핸들러 — 발화 스트리밍 분기

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/observe.py:44-47, 349-468`
- Test: `OpenMascotAI_Server/tests/server/test_ws_observe_stream.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/server/test_ws_observe_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_observe_stream.py
# 관찰 발화 스트리밍(스펙 2026-09-10 §3-6) — 세그먼트·종결·<pass>·양보(방출분만 기록)·타임아웃·통계·로그.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import threading
from collections import deque
from types import SimpleNamespace

import pytest
from PIL import Image

import Core.runtime.server_config as server_config
import Core.server.handlers as handlers
import Core.server.handlers.segment_stream as segment_stream
from Core.server.observe_gate import ObserveGate
from Core.server.observe_timeline import Timeline, timeline_store
from Core.server.stream_session import bg_sessions

OBSERVE = handlers.observe.InputTypeValue.OBSERVE
CONN = "c1:k"


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]


def _fresh_state():
    gate = ObserveGate()
    gate.last_hash = None
    return {
        "recent_utterances": deque(maxlen=5), "is_processing": False, "gate": gate,
        "timeline": Timeline(), "last_spoken": {"at": None, "text": ""},
        "speak_stats": {"asked": 0, "declined": 0, "spoken": 0},
    }


def _obs_json():
    return json.dumps({"evidence": "observe.py 탭", "app": "Code", "activity": "coding",
                       "subject": "observe.py", "confidence": "high", "same_as_previous": False, "lookup": ""})


@pytest.fixture
def env(tmp_path, monkeypatch):
    monkeypatch.setattr(handlers.observe, "TEMP_IMAGE_PATH", str(tmp_path))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10, raising=False)
    monkeypatch.setattr(segment_stream, "analyze_emotion", lambda t: "happy")
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: b"WAV")
    monkeypatch.setattr(segment_stream, "store_wav", lambda b, h: ("seg.wav", "http://x/seg.wav"))
    handlers.client_states.clear()
    timeline_store.clear()

    # 관찰 호출은 기존 단발 함수, 발화는 스트리밍 제너레이터 — 각각 가로챈다
    monkeypatch.setattr(handlers.observe, "generate_llm_response",
                        lambda **kw: _obs_json() if kw["inputType"] == OBSERVE else pytest.fail("speak must stream"))
    pieces = []
    speak_kwargs = {}

    def fake_stream(messages, **kw):
        speak_kwargs.update(kw)
        speak_kwargs["messages"] = messages
        cancel = kw.get("cancel")
        for p in pieces:
            if cancel is not None and cancel.is_set():
                return
            if isinstance(p, threading.Event):
                p.wait(5)
                continue
            yield p

    monkeypatch.setattr(handlers.observe, "stream_plain_response", fake_stream)
    logged = []

    async def fake_log(*a, **k):
        logged.append(a)

    monkeypatch.setattr(handlers.observe, "record_log", fake_log)

    img_path = tmp_path / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    state = _fresh_state()
    handlers.client_states["c1"] = state
    yield SimpleNamespace(image_id="frame.jpg", pieces=pieces, logged=logged, state=state, speak=speak_kwargs)
    bg_sessions.cancel(CONN)
    handlers.client_states.clear()
    timeline_store.clear()


def _run(ws, env, during=None):
    async def go():
        task = asyncio.create_task(handlers.handle_observe(ws, "c1", {"image_id": env.image_id}, conn_key=CONN))
        if during:
            await during()
        await task
    asyncio.run(go())


def test_spoken_streams_segments_and_records(env, caplog):
    caplog.set_level(logging.INFO, logger="server.handlers")
    env.pieces.extend(["오, 코드 짜시네요! ", "재밌어 보여요."])
    ws = FakeWebSocket()
    _run(ws, env)
    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["오, 코드 짜시네요!", "재밌어 보여요."]
    assert all(s["source"] == "observe" and s["req_id"] == "" for s in segs)
    end = ws.frames("chat_end")[0]
    assert end["source"] == "observe" and end["segments"] == 2 and end["error"] == ""
    assert ws.frames("observe_result") == []                     # 말한 틱은 세그먼트+종결만
    assert env.state["last_spoken"]["text"] == "오, 코드 짜시네요! 재밌어 보여요."
    assert list(env.state["recent_utterances"]) == ["오, 코드 짜시네요! 재밌어 보여요."]
    assert env.state["speak_stats"] == {"asked": 1, "declined": 0, "spoken": 1}
    assert env.logged == [(handlers.observe.memory.BACKGROUND_EVENT_USER, "오, 코드 짜시네요! 재밌어 보여요.", "happy")]
    assert "speak=spoken(2)" in caplog.text
    # 발화 호출 인자: 관찰 슬롯·토큰 상한·문법·취소 토큰
    assert env.speak["id_slot"] == handlers.observe.SLOT_OBSERVE
    assert env.speak["max_response_tokens"] == server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS
    assert env.speak["grammar"] == handlers.observe.SPEAK_GRAMMAR
    assert isinstance(env.speak["cancel"], threading.Event)
    assert env.speak["messages"][-1]["role"] == "user" and "[지금 활동]" in env.speak["messages"][-1]["content"]


def test_pass_sentinel_declines(env, caplog):
    caplog.set_level(logging.INFO, logger="server.handlers")
    env.pieces.extend(["<pass>"])
    ws = FakeWebSocket()
    _run(ws, env)
    assert ws.frames("chat_segment") == [] and ws.frames("chat_end") == []
    res = ws.frames("observe_result")[0]
    assert res["should_speak"] is False and res["reason"] == "declined"
    assert env.state["speak_stats"] == {"asked": 1, "declined": 1, "spoken": 0}
    assert env.state["last_spoken"]["at"] is None and env.logged == []
    assert "speak=declined" in caplog.text


def test_cancel_after_first_sentence_records_emitted_only(env, caplog):
    caplog.set_level(logging.INFO, logger="server.handlers")
    gate = threading.Event()
    env.pieces.extend(["첫 문장이에요. ", gate, "둘째 문장이에요."])
    ws = FakeWebSocket()

    async def during():
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        bg_sessions.cancel(CONN)        # 새 chat 도착 = 리더가 bg 턴 취소
        gate.set()

    _run(ws, env, during)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled" and end["segments"] == 1
    assert env.state["last_spoken"]["text"] == "첫 문장이에요."
    assert env.state["speak_stats"]["spoken"] == 1
    assert env.logged[0][1] == "첫 문장이에요.\n" + segment_stream.CANCELLED_LOG_MARKER
    assert "speak=spoken(1,cut)" in caplog.text


def test_cancel_before_any_sentence_is_superseded(env):
    gate = threading.Event()
    env.pieces.extend([gate, "늦은 문장."])
    ws = FakeWebSocket()

    async def during():
        await asyncio.sleep(0.05)
        bg_sessions.cancel(CONN)
        gate.set()

    _run(ws, env, during)
    assert ws.frames("chat_segment") == []
    res = ws.frames("observe_result")[0]
    assert res["should_speak"] is False and res["reason"] == "superseded"
    assert env.state["last_spoken"]["at"] is None and env.logged == []
    assert env.state["speak_stats"]["spoken"] == 0


def test_first_deadline_reports_error_speak(env, monkeypatch, caplog):
    caplog.set_level(logging.INFO, logger="server.handlers")
    monkeypatch.setattr(handlers.observe, "_SPEAK_TIMEOUT_SEC", 0.2)
    gate = threading.Event()
    env.pieces.extend([gate, "늦은 문장."])
    ws = FakeWebSocket()

    async def during():
        await asyncio.sleep(0.5)
        gate.set()

    _run(ws, env, during)
    res = ws.frames("observe_result")[0]
    assert res["should_speak"] is False and res["reason"] == "error:speak"
    assert env.state["last_spoken"]["at"] is None
    assert "error:speak" in caplog.text


def test_empty_stream_declines(env):
    ws = FakeWebSocket()
    _run(ws, env)              # pieces 비어 있음 → 방출 0·정상 종료
    res = ws.frames("observe_result")[0]
    assert res["reason"] == "declined" and env.state["speak_stats"]["declined"] == 1
```

- [ ] **Step 2: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe_stream.py -q -p no:cacheprovider` → FAIL (`stream_plain_response` 속성 없음).

- [ ] **Step 3: 구현** — `observe.py`:

(a) import 추가:
```python
from Core.ai.llm_handler import (generate_llm_response, stream_plain_response, InputTypeValue,
                                 LLMCancelled, SLOT_OBSERVE)
from Core.ai.llm_prompts import (SPEAK_LEVELS, SPEAK_PASS, SPEAK_GRAMMAR, is_speak_pass,
                                 _build_observe_speak_messages)
from Core.server.handlers.segment_stream import stream_plain_turn, CANCELLED_LOG_MARKER
```
(기존 `from Core.ai.llm_handler import ...`·`from Core.ai.llm_prompts import ...` 줄을 이것으로 대체.)

(b) 상수(46행 `_SPEAK_TIMEOUT_SEC = 15.0` 아래):
```python
# 발화 스트리밍 전체 상한(스펙 2026-09-10 §3-6) — _SPEAK_TIMEOUT_SEC는 첫 결정(센티널 판정·첫 세그먼트)까지.
_SPEAK_WALL_SEC = 30.0
```

(c) `stats["asked"] += 1` 부터 `record_log(...)`까지의 발화 블록을 아래로 교체(위쪽 `speak_input`·`history`·`run_speak` 정의는 유지):

```python
        stats["asked"] += 1
        speak_started = time.perf_counter()
        speak_ms = None                   # 첫 세그먼트(스트리밍) 또는 발화 호출 종료(단발)까지
        streaming = bool(getattr(server_config.LLM, "STREAM_CHAT", False))

        if streaming:
            # [발화 스트리밍] 평문 조각 → 문장 방출 → chat_end. 결과 프레임(observe_result)은 방출 0건일 때만(§3-6).
            gen = stream_plain_response(
                _build_observe_speak_messages(speak_input, history, level=level),
                id_slot=SLOT_OBSERVE, max_response_tokens=server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS,
                cancel=cancel_ev, grammar=SPEAK_GRAMMAR)
            outcome = await stream_plain_turn(
                websocket, conn_key, bg_sessions, (bg_turn, cancel_ev), gen, source="observe",
                holdback_sentinel=SPEAK_PASS, first_deadline=_SPEAK_TIMEOUT_SEC,
                wall_deadline=_SPEAK_WALL_SEC)
            bg_turn = None                # stream_plain_turn이 sessions.end를 이미 했다 — finally 중복 방지
            speak_ms = outcome.first_ms
            if not outcome.emitted:
                if outcome.cancelled:
                    logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 방출 전 중단")
                    log("superseded", llm_ms=llm_ms, speak="asked")
                    _log_speak_stats(client_id, stats)
                    await reply_superseded()
                    return
                if outcome.timed_out or outcome.error is not None:
                    why = "타임아웃" if outcome.timed_out else f"오류 {outcome.error}"
                    logger.warning(f"⚠️ Observe: 발화 스트림 {why} — 발화 생략, 마지막 발화 미갱신.")
                    log("error:speak", llm_ms=llm_ms, speak="asked")
                    _log_speak_stats(client_id, stats)
                    await reply_noop("error:speak")
                    return
                # declined(<pass>) 또는 정리 뒤 빈 전문
                stats["declined"] += 1
                log("declined", llm_ms=llm_ms, speak_ms=outcome.total_ms, speak="declined")
                _log_speak_stats(client_id, stats)
                await reply_noop("declined")
                return
            utterance = outcome.full_text
            emotion_res = outcome.final_emo
            cut = outcome.cancelled or outcome.timed_out
            frame_sent = True             # chat_end가 클라 잠금을 푼다
            speak_tag = f"spoken({len(outcome.emitted)}{',cut' if cut else ''})"
        else:
            # [발화 단발] 기존 경로 — 전문 생성 뒤 센티널 검사·감정·TTS·observe_result 한 프레임
            try:
                speak_raw = await asyncio.wait_for(asyncio.to_thread(run_speak), timeout=_SPEAK_TIMEOUT_SEC)
            except asyncio.TimeoutError:
                logger.warning(f"⚠️ Observe: 발화 LLM 타임아웃 ({_SPEAK_TIMEOUT_SEC:.0f}초). 발화 생략, 마지막 발화 미갱신.")
                log("error:speak", llm_ms=llm_ms, speak_ms=speak_ms, speak="asked")
                _log_speak_stats(client_id, stats)
                await reply_noop("error:speak")
                return
            except LLMCancelled:
                logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 LLM 중단")
                _log_speak_stats(client_id, stats)
                await reply_superseded()
                return
            except Exception as e:
                logger.warning(f"⚠️ Observe: 발화 LLM 실패 ({e}). 발화 생략, 마지막 발화 미갱신.")
                log("error:speak", llm_ms=llm_ms, speak_ms=speak_ms, speak="asked")
                _log_speak_stats(client_id, stats)
                await reply_noop("error:speak")
                return
            speak_ms = (time.perf_counter() - speak_started) * 1000.0
            if cancel_ev.is_set():
                logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 결과 폐기")
                _log_speak_stats(client_id, stats)
                await reply_superseded()
                return
            if is_speak_pass(speak_raw):
                stats["declined"] += 1
                log("declined", llm_ms=llm_ms, speak_ms=speak_ms, speak="declined")
                _log_speak_stats(client_id, stats)
                await reply_noop("declined")
                return
            utterance = str(speak_raw).strip()
            cut = False
            speak_tag = "spoken"

            # [뒤처리] 감정 → TTS → 취소 재확인 → 전송. 마지막 발화 갱신은 TTS 뒤(아래 공통 블록).
            def synth_tts(text, emo):
                tts_text = re.sub(r'[^\u0000-\uFFFF]', '', text)
                return text_to_speech(tts_text, emo)

            emotion_res = "Neutral"
            audio_filename = None
            audio_url = None
            try:
                emotion_res = await asyncio.to_thread(analyze_emotion, utterance)
            except Exception as e:
                logger.warning(f"⚠️ Observe 감정 분석 실패(Neutral로 진행): {e}")
            if server_config.TTS.TTS_MODE != 0:
                try:
                    wav_bytes = await asyncio.to_thread(synth_tts, utterance, emotion_res)
                    if wav_bytes is not None:
                        audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
                except Exception as e:
                    logger.warning(f"⚠️ Observe TTS Error: {e}")
            if cancel_ev.is_set():
                logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 결과 폐기(TTS 뒤)")
                _log_speak_stats(client_id, stats)
                await reply_superseded()
                return
            try:
                await websocket.send_json({
                    "op": "observe_result", "should_speak": True, "llm_response": utterance,
                    "reason": "spoken", "emotion": emotion_res,
                    "audio_filename": audio_filename, "audio_url": audio_url,
                })
            except RuntimeError as e:
                if "once a close message has been sent" in str(e):
                    logger.warning("⚠️ Observe: 클라이언트가 결과 수신 전에 연결을 끊었습니다.")
                else:
                    raise
            frame_sent = True

        # [공통 기록] 방출·전송된 발화만 남긴다(결정 A) — 마지막 발화·통계·최근 발화·BackgroundEvent
        last_spoken["at"] = time.monotonic()
        last_spoken["text"] = utterance
        stats["spoken"] += 1
        log("spoken", llm_ms=llm_ms, speak_ms=speak_ms, speak=speak_tag)
        _log_speak_stats(client_id, stats)
        state["recent_utterances"].append(utterance)
        logged_text = f"{utterance}\n{CANCELLED_LOG_MARKER}" if cut else utterance
        await record_log(memory.BACKGROUND_EVENT_USER, logged_text, emotion_res)
```

(d) finally의 `if bg_turn is not None: bg_sessions.end(conn_key, bg_turn)`는 그대로 둔다 — 스트리밍 분기가 `bg_turn = None`으로 중복 end를 막는다. `_parse_json_object`는 관찰 호출이 계속 쓰므로 남긴다.

- [ ] **Step 4: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_observe_stream.py tests/server/test_ws_observe.py -q -p no:cacheprovider` → 전부 PASS. `test_speak_timeout_uses_shorter_budget`(단발 경로)은 `STREAM_CHAT=False`라 여전히 `wait_for` 두 번을 본다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/observe.py OpenMascotAI_Server/tests/server/test_ws_observe_stream.py
git commit -m "feat(observe): 관찰 발화 스트리밍 — chat_segment/chat_end(source=observe)·<pass> 홀드백·양보 시 방출분만 기록·이중 타임아웃(스펙 2026-09-10 §3-6)"
```

---

### Task 8: 알림 핸들러 스트리밍

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/notification.py`
- Test: `OpenMascotAI_Server/tests/server/test_ws_notification_stream.py` (신규), `tests/server/test_ws_notification.py`

- [ ] **Step 1: 기존 테스트 단발 고정** — `test_ws_notification.py`의 `env` 픽스처 첫 줄 아래에:
```python
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
```

- [ ] **Step 2: 실패하는 테스트 작성** — `tests/server/test_ws_notification_stream.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_notification_stream.py
# 알림 반응 스트리밍(스펙 2026-09-10 §3-7) — source=notification 세그먼트·종결, 문장별 정리, 양보, 이미지 정리, 빈 전문.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers as handlers
import Core.server.handlers.segment_stream as segment_stream
from Core.server.stream_session import bg_sessions

CONN = "c1:k"


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)

    def frames(self, op):
        return [f for f in self.sent if f.get("op") == op]


@pytest.fixture
def env(monkeypatch, tmp_path):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(handlers.notification, "TEMP_IMAGE_PATH", str(tmp_path))
    monkeypatch.setattr(segment_stream, "analyze_emotion", lambda t: "happy")
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: b"WAV")
    monkeypatch.setattr(segment_stream, "store_wav", lambda b, h: ("n.wav", "http://x/n.wav"))
    pieces = []
    seen = {}

    def fake_stream(messages, **kw):
        seen.update(kw)
        seen["messages"] = messages
        cancel = kw.get("cancel")
        for p in pieces:
            if cancel is not None and cancel.is_set():
                return
            if isinstance(p, threading.Event):
                p.wait(5)
                continue
            yield p

    monkeypatch.setattr(handlers.notification, "stream_plain_response", fake_stream)
    monkeypatch.setattr(handlers.notification, "generate_llm_response",
                        lambda **kw: pytest.fail("streaming path must not call generate_llm_response"))
    logged = []

    async def fake_log(*a, **k):
        logged.append(a)

    monkeypatch.setattr(handlers.notification, "record_log", fake_log)
    yield SimpleNamespace(pieces=pieces, logged=logged, seen=seen, tmp=tmp_path)
    bg_sessions.cancel(CONN)


def _run(ws, data, during=None):
    async def go():
        task = asyncio.create_task(handlers.handle_notification(ws, "c1", data, conn_key=CONN))
        if during:
            await during()
        await task
    asyncio.run(go())


def test_clean_notification_strips_quotes_and_name_prefix():
    assert handlers.notification._clean_notification('"Lucia: 안녕"') == "안녕"
    assert handlers.notification._clean_notification("") == ""


def test_streams_segments_with_cleanup_and_records(env):
    env.pieces.extend(["Lucia: 새 메시지네요! ", "확인해 보세요."])
    ws = FakeWebSocket()
    _run(ws, {"app_name": "KakaoTalk", "content": "안녕"})
    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["새 메시지네요!", "확인해 보세요."]
    assert all(s["source"] == "notification" and s["req_id"] == "" for s in segs)
    end = ws.frames("chat_end")[0]
    assert end["source"] == "notification" and end["segments"] == 2 and end["error"] == ""
    assert ws.frames("notification_result") == []
    assert env.logged == [(handlers.notification.memory.BACKGROUND_EVENT_USER, "새 메시지네요! 확인해 보세요.", "happy")]
    assert env.seen["id_slot"] == handlers.notification.SLOT_MISC
    assert env.seen["max_response_tokens"] == server_config.LLM.NOTIFY_MAX_TOKENS
    assert "KakaoTalk" in env.seen["messages"][-1]["content"]


def test_image_attached_and_cleaned(env):
    img = env.tmp / "n1.jpg"
    img.write_bytes(b"jpg")
    env.pieces.extend(["사진 봤어요."])
    _run(FakeWebSocket(), {"app_name": "A", "content": "", "image_id": "n1.jpg"})
    assert env.seen["image_paths"] == [str(img)]
    assert not os.path.exists(img)


def test_cancel_after_first_sentence_records_emitted_only(env):
    gate = threading.Event()
    env.pieces.extend(["첫 문장. ", gate, "둘째 문장."])
    ws = FakeWebSocket()

    async def during():
        while not ws.frames("chat_segment"):
            await asyncio.sleep(0.01)
        bg_sessions.cancel(CONN)
        gate.set()

    _run(ws, {"app_name": "A", "content": "x"}, during)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "cancelled" and end["segments"] == 1
    assert env.logged[0][1] == "첫 문장.\n" + segment_stream.CANCELLED_LOG_MARKER


def test_cancel_before_any_sentence_is_superseded(env):
    gate = threading.Event()
    env.pieces.extend([gate, "늦은 문장."])
    ws = FakeWebSocket()

    async def during():
        await asyncio.sleep(0.05)
        bg_sessions.cancel(CONN)
        gate.set()

    _run(ws, {"app_name": "A", "content": "x"}, during)
    assert ws.frames("chat_segment") == []
    res = ws.frames("notification_result")[0]
    assert res["should_speak"] is False and res["reason"] == "superseded"
    assert env.logged == []


def test_empty_stream_sends_no_speak_frame(env):
    ws = FakeWebSocket()
    _run(ws, {"app_name": "A", "content": "x"})
    res = ws.frames("notification_result")[0]
    assert res["should_speak"] is False and res["reason"] == "empty"
    assert env.logged == []
```

- [ ] **Step 3: 실패 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_notification_stream.py -q -p no:cacheprovider` → FAIL.

- [ ] **Step 4: 구현** — `notification.py`:

(a) import 교체/추가:
```python
from Core.ai.llm_handler import (generate_llm_response, stream_plain_response, InputTypeValue,
                                 LLMCancelled, SLOT_MISC)
from Core.ai.llm_prompts import _build_notification_messages
from Core.server.handlers.segment_stream import stream_plain_turn, CANCELLED_LOG_MARKER
```

(b) 모듈 수준 헬퍼와 상수(`logger` 아래):
```python
# 스트리밍 마감(스펙 2026-09-10 §3-7) — 첫 세그먼트까지 / 전체
_FIRST_DEADLINE_SEC = 15.0
_WALL_DEADLINE_SEC = 30.0


def _clean_notification(text: str) -> str:
    """앞뒤 따옴표 및 'Lucia:' 같은 이름 접두 제거 — 단발 경로와 같은 정리를 문장 단위로 적용한다."""
    return str(text or "").replace('"', '').replace("Lucia:", "").strip()
```

(c) `run_llm`의 `return llm_out.replace(...)`를 `return _clean_notification(llm_out)`로.

(d) `try:` 본문 맨 앞(`message = await asyncio.to_thread(run_llm)` 전)에 스트리밍 분기:

```python
        if bool(getattr(server_config.LLM, "STREAM_CHAT", False)):
            gen = stream_plain_response(
                _build_notification_messages(prompt, "Neutral"), id_slot=SLOT_MISC,
                max_response_tokens=server_config.LLM.NOTIFY_MAX_TOKENS, cancel=cancel_ev,
                image_paths=valid_paths)
            outcome = await stream_plain_turn(
                websocket, conn_key, bg_sessions, (bg_turn, cancel_ev), gen, source="notification",
                postprocess=_clean_notification, first_deadline=_FIRST_DEADLINE_SEC,
                wall_deadline=_WALL_DEADLINE_SEC)
            bg_turn = None
            if not outcome.emitted:
                if outcome.cancelled:
                    logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — 방출 전 중단")
                    await send_bg_superseded(websocket, "notification_result")
                    return
                if outcome.timed_out or outcome.error is not None:
                    logger.warning(f"⚠️ Notification: 스트림 {'타임아웃' if outcome.timed_out else outcome.error} — 반응 생략")
                await websocket.send_json({
                    "op": "notification_result", "should_speak": False, "llm_response": None,
                    "reason": "empty", "emotion": "Neutral", "audio_filename": None, "audio_url": None,
                })
                return
            cut = outcome.cancelled or outcome.timed_out
            logger.info(f"🔔 Notification[{client_id}] App: {app_name} -> Msg: {outcome.full_text} "
                        f"({len(outcome.emitted)} seg{', cut' if cut else ''})")
            logged_text = f"{outcome.full_text}\n{CANCELLED_LOG_MARKER}" if cut else outcome.full_text
            await record_log(memory.BACKGROUND_EVENT_USER, logged_text, outcome.final_emo)
            return
```

기존 단발 경로는 그 아래 그대로. `image_paths`는 빈 리스트여도 그대로 넘긴다(`_prepare_llm_payload`는 falsy면 첨부하지 않는다).

- [ ] **Step 5: 통과 확인** — `venv/Scripts/python.exe -m pytest tests/server/test_ws_notification_stream.py tests/server/test_ws_notification.py -q -p no:cacheprovider` → PASS.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/notification.py OpenMascotAI_Server/tests/server/test_ws_notification_stream.py OpenMascotAI_Server/tests/server/test_ws_notification.py
git commit -m "feat(notification): 알림 반응 스트리밍 — chat_segment/chat_end(source=notification)·문장별 정리·양보 시 방출분만 기록(스펙 2026-09-10 §3-7)"
```

---

### Task 9: 서버 전체 테스트·스모크

**Files:** 없음(검증만)

- [ ] **Step 1: 전체 테스트** — `venv/Scripts/python.exe -m pytest tests -q -p no:cacheprovider` → 실패 0(참고: `test_supervisor` 2건은 main에서 이미 실패 중이면 그대로 두고 보고).
- [ ] **Step 2: import 스모크** — `venv/Scripts/python.exe -c "import Core.server.app; import Core.server.handlers.segment_stream"` OK.
- [ ] **Step 3: grammar 프로브(선택, llama-server가 떠 있을 때)** — `venv/Scripts/python.exe -c "import Core.ai.llm_handler as h, Core.ai.llm_prompts as p; print(''.join(h.stream_plain_response([{'role':'user','content':'한 문장으로 인사해. 아니면 <pass>'}], id_slot=h.SLOT_OBSERVE, max_response_tokens=64, grammar=p.SPEAK_GRAMMAR)))"` → 평문 한 줄 또는 `<pass>`. 400 오류(grammar 미지원)면 스펙 §3-5대로 `grammar=None`으로 두고 홀드백만 사용 — 그 경우 Task 3의 `OBSERVE_SPEAK` 분기와 Task 7의 `grammar=SPEAK_GRAMMAR`를 `grammar=None`으로 바꾸고 테스트 기대치도 맞춘다.

---

### Task 10: 클라 — 프로토콜 필드와 원장 승격 규칙

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs:226-229`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs:68-88`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs`

- [ ] **Step 1: 실패하는 테스트** — `ChatTurnLedgerTests.cs` 클래스 끝에 추가:

```csharp
        // ── 선톡(관찰·알림) 배경 턴 승격 (스펙 2026-09-10 §4-2) ──────────────────

        [Test]
        public void Judge_BackgroundSeg0_NoPendingNotBusy_Promotes()
        {
            var l = NewLedger();
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.CurrentTurnId, Is.EqualTo("B1"));
            Assert.That(l.Judge("B1", 1, "", 2f, "observe", true), Is.EqualTo(SegmentVerdict.Accept));
        }

        [Test]
        public void Judge_BackgroundSeg0_WithPending_IsStaleAndKeepsPending()
        {
            var l = NewLedger("a");
            l.Register(0f);
            Assert.That(l.Judge("B1", 0, "", 1f, "notification", false), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);
            Assert.That(l.PendingCount, Is.EqualTo(1));      // 배경 턴은 내 chat 자격을 소모하지 않는다
        }

        [Test]
        public void Judge_BackgroundSeg0_WhenBusy_IsStale()
        {
            var l = NewLedger();
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", true), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.Null);
        }

        [Test]
        public void Judge_EmptyOrChatSource_UsesChatRule()
        {
            var l = NewLedger("a");
            l.Register(0f);
            // 빈 source(구 서버)·"chat"은 기존 규칙: req_id가 pending에 있어야 승격, 자격 소모
            Assert.That(l.Judge("T1", 0, "a", 1f, "", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.PendingCount, Is.EqualTo(0));
            var m = NewLedger("b");
            m.Register(0f);
            Assert.That(m.Judge("T2", 0, "ghost", 1f, "chat", false), Is.EqualTo(SegmentVerdict.Stale));
        }

        [Test]
        public void Judge_BackgroundFollowupOfOtherTurn_IsStale()
        {
            var l = NewLedger();
            Assert.That(l.Judge("B1", 0, "", 1f, "observe", false), Is.EqualTo(SegmentVerdict.Promote));
            Assert.That(l.Judge("B2", 1, "", 2f, "observe", true), Is.EqualTo(SegmentVerdict.Stale));
            Assert.That(l.CurrentTurnId, Is.EqualTo("B1"));
        }

        [Test]
        public void IsBackground_ClassifiesSource()
        {
            Assert.That(ChatTurnLedger.IsBackground(null), Is.False);
            Assert.That(ChatTurnLedger.IsBackground(""), Is.False);
            Assert.That(ChatTurnLedger.IsBackground("chat"), Is.False);
            Assert.That(ChatTurnLedger.IsBackground("observe"), Is.True);
            Assert.That(ChatTurnLedger.IsBackground("notification"), Is.True);
        }
```

- [ ] **Step 2: 실패 확인** — EditMode 명령 실행 → `grep -c "error CS" test.log`가 0이 아니다(시그니처 없음).

- [ ] **Step 3: 구현**

`ServerStatus.cs` 226·229행의 두 클래스에 `public string source;`를 마지막 필드로 추가하고 주석에 "source: chat|observe|notification(빈 값=chat, 구 서버)"를 덧붙인다.

`ChatTurnLedger.cs`의 `Judge`를 교체:

```csharp
        /// <summary>source가 선톡(관찰·알림)인가 — 빈 값(구 서버)·"chat"은 채팅 턴.</summary>
        public static bool IsBackground(string source) => !string.IsNullOrEmpty(source) && source != "chat";

        /// <summary>세그먼트 프레임 판정. Promote면 CurrentTurnId를 turnId로 바꾼다(호출자가 이전 턴을 정리한다).
        /// 선톡(source≠chat) 첫 프레임은 내 chat 대기가 없고 재생 중인 답변도 없을 때만 승격하며 pending을 소모하지
        /// 않는다(스펙 2026-09-10 §4-2 — 기존 OnObserveResult의 무시 조건과 동일). busy는 호출자의 _hasActiveAnswer.</summary>
        public SegmentVerdict Judge(string turnId, int seq, string reqId, float now, string source = null, bool busy = false)
        {
            Expire(now);
            if (!string.IsNullOrEmpty(turnId) && turnId == CurrentTurnId) return SegmentVerdict.Accept;
            if (seq != 0) return SegmentVerdict.Stale;
            if (IsBackground(source))
            {
                if (_pending.Count > 0 || busy) return SegmentVerdict.Stale;
                CurrentTurnId = turnId;
                return SegmentVerdict.Promote;
            }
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
```

- [ ] **Step 4: 통과 확인** — EditMode 명령 → `error CS` 0, `results.xml`의 failed="0", 기존 케이스 + 6건 통과.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ChatTurnLedger.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/ChatTurnLedgerTests.cs
git commit -m "feat(client): chat_segment/chat_end source 필드 + 원장 배경 턴 승격 규칙(스펙 2026-09-10 §4-1·§4-2)"
```

---

### Task 11: 클라 — 세그먼트·종결 배선

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs:40-108`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs:93-101`

- [ ] **Step 1: `OnChatSegment` 판정 호출 교체**

```csharp
            var verdict = _ledger.Judge(seg.turn_id, seg.seq, seg.req_id, Time.realtimeSinceStartup, seg.source, _hasActiveAnswer);
            if (verdict == SegmentVerdict.Stale)
            {
                // 취소·선점된 턴의 늦은 프레임(스펙 §3-2), 또는 채팅 대기·재생 중에 도착한 선톡(스펙 2026-09-10 §4-2)
                DebugLog.Verbose($"[Stream] stale 세그먼트 무시 (turn={seg.turn_id}, seq={seg.seq}, req={seg.req_id}, source={seg.source})");
                return;
            }
```

- [ ] **Step 2: 관찰 busy 해제 헬퍼** — `ServerClient.Protocol.cs`의 `OnObserveResult` 앞 6줄(타임아웃 코루틴 정지 + `_isObservingBusy=false`)을 메서드로 뽑아 양쪽에서 쓴다:

```csharp
        /// <summary>관찰/알림 잠금 해제 — 결과 프레임(observe_result·notification_result) 또는
        /// 선톡 스트리밍 종결(chat_end source≠chat)이 도착했을 때(스펙 2026-09-10 §4-3).</summary>
        private void ReleaseObserveBusy()
        {
            if (_observeTimeoutCo != null)
            {
                StopCoroutine(_observeTimeoutCo);
                _observeTimeoutCo = null;
            }
            _isObservingBusy = false;
        }
```
`OnObserveResult` 시작부를 `ReleaseObserveBusy();` 한 줄로 바꾼다.

- [ ] **Step 3: `OnChatEnd` 배경 처리** — `if (IsIntroScene()) return;` 다음에:

```csharp
            // 선톡 종결 — 턴 여부와 무관하게 관찰 잠금부터 푼다(무시된 선톡도 이 프레임으로 다음 틱이 나간다)
            bool background = ChatTurnLedger.IsBackground(end.source);
            if (background) ReleaseObserveBusy();

            var current = _ledger.CurrentTurnId;
            if (current == null || end.turn_id != current)
            {
                if (background)
                {
                    // 승격되지 않은(채팅 대기·재생 중이라 무시된) 선톡의 종결 — pending은 건드리지 않는다
                    DebugLog.Verbose($"[Stream] 선톡 종결 무시 (source={end.source}, segments={end.segments}, error={end.error})");
                    return;
                }
                ... (기존 코드 그대로)
```

- [ ] **Step 4: 컴파일·EditMode 확인** — EditMode 명령(필터 `OpenMascotAI.Server.Protocol.Tests`) → `error CS` 0, failed 0.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Streaming.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs
git commit -m "feat(client): 선톡 세그먼트 승격 배선 + chat_end(source≠chat)로 관찰 잠금 해제(스펙 2026-09-10 §4-3)"
```

---

### Task 12: 클라 전체 EditMode·빌드, 스펙 상태 기록

**Files:**
- Modify: `docs/superpowers/specs/2026-09-10-background-utterance-streaming-design.md`(머리말 상태 줄)

- [ ] **Step 1: EditMode 전체** — `OpenMascotAI_Client/`에서 `-testFilter` 없이 EditMode 명령 실행 → 기준선(직전 메모 1571/1572 수준) 유지, 실패 0(기존 알려진 1건 제외).
- [ ] **Step 2: 플레이어 빌드** — 기존 빌드 메서드(`-executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -quit`)로 빌드 성공 확인.
- [ ] **Step 3: 스펙 머리말에 상태 추가** — 제목 아래에:

```markdown
> **구현 완료 2026-09-10** (서버 tests N, 클라 EditMode N/N, 빌드 OK). 남은 것 = §6 수동 실측 7항목.
```
N은 실제 수치로.

- [ ] **Step 4: 커밋**

```bash
git add docs/superpowers/specs/2026-09-10-background-utterance-streaming-design.md
git commit -m "docs(spec): 선톡 스트리밍 구현 완료 상태 기록"
```

---

## 셀프 리뷰

- **스펙 커버리지**: §3-1 Task 1·2 / §3-2 Task 1·2 / §3-3 Task 5 / §3-4 Task 3 / §3-5 Task 4 / §3-6 Task 6·7 / §3-7 Task 8 / §4-1·§4-2 Task 10 / §4-3 Task 11 / §5-1 Task 2·5·7·8 / §5-2 Task 10 / §6 실측은 사용자 몫(Task 12에서 남은 것으로 기록).
- **타입 일관성**: `SegmentEmitter(websocket, turn_id, cancel_ev, req_id="", source="chat")`, `stream_plain_turn(websocket, conn_key, sessions, turn, gen, *, source, holdback_sentinel, first_deadline, wall_deadline, postprocess)`, `StreamOutcome(emitted, full_text, final_emo, cancelled, declined, timed_out, error, first_ms, total_ms)`, `stream_plain_response(messages, *, id_slot, max_response_tokens, cancel, image_paths, grammar, lora_off)`, `Judge(turnId, seq, reqId, now, source, busy)` — Task 2·3·7·8·10·11에서 같은 이름·순서로 쓴다.
- **스펙과의 차이(의도된 것)**: `StreamOutcome.full_text`는 정상 종료 시에도 방출 문장 이어붙임이다(전문과 내용이 같고 "방출된 것만 기록" 원칙과 일치). 채팅 스트리밍 루프는 `stream_plain_turn`으로 옮기지 않고 `SegmentEmitter`만 공유한다(파일 구조 설계 메모).
