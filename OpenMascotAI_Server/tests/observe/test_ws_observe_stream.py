# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_observe_stream.py
# 관찰 발화 스트리밍(스펙 2026-09-10 §3-6) — 세그먼트·종결·<pass>·양보(방출분만 기록)·타임아웃·통계·로그.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import re
import threading
from collections import deque
from types import SimpleNamespace

import pytest
from PIL import Image

import Core.runtime.server_config as server_config
import Core.speech.audio_store as audio_store
from Core.server.connection import client_states
from Core.observe import handler as observe_handler
from Core.observe import support
import Core.server.handlers.segment_stream as segment_stream
from Core.observe.frame_gate import compute_dhash
from Core.observe.gate import FrameMeta, ObserveGate
from Core.observe.timeline import Timeline, timeline_store
from Core.server.stream_session import bg_sessions

OBSERVE = observe_handler.InputTypeValue.OBSERVE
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
        "last_ask": {"at": None},
    }


def _obs_json(same=False, evidence="observe.py 탭"):
    return json.dumps({"evidence": evidence, "app": "Code", "activity": "coding",
                       "subject": "observe.py", "confidence": "high",
                       "same_as_previous": same, "lookup": ""})


@pytest.fixture
def env(tmp_path, monkeypatch):
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10, raising=False)
    monkeypatch.setattr(segment_stream, "analyze_emotion", lambda t: "happy")
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: b"WAV")
    monkeypatch.setattr(segment_stream, "store_wav", lambda b, h: ("seg.wav", "http://x/seg.wav"))
    client_states.clear()
    timeline_store.clear()

    # 관찰 호출은 기존 단발 함수, 발화는 스트리밍 제너레이터 — 각각 가로챈다
    monkeypatch.setattr(observe_handler, "generate_llm_response",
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
            if isinstance(p, Exception):
                raise p                     # 스트림 중도 오류(llama-server 끊김 등)
            yield p

    monkeypatch.setattr(observe_handler, "stream_plain_response", fake_stream)
    logged = []
    logged_ws = []

    async def fake_log(*a, **k):
        logged.append(a)
        logged_ws.append(k.get("ws"))

    monkeypatch.setattr(observe_handler, "record_log", fake_log)

    img_path = tmp_path / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    state = _fresh_state()
    client_states["c1"] = state
    yield SimpleNamespace(image_id="frame.jpg", image_path=str(img_path), pieces=pieces,
                          logged=logged, logged_ws=logged_ws, state=state, speak=speak_kwargs)
    bg_sessions.cancel(CONN)
    client_states.clear()
    timeline_store.clear()


def _run(ws, env, during=None):
    async def go():
        task = asyncio.create_task(observe_handler.handle_observe(ws, "c1", {"image_id": env.image_id}, conn_key=CONN))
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
    assert env.logged == [(observe_handler.memory.BACKGROUND_EVENT_USER, "오, 코드 짜시네요! 재밌어 보여요.", "happy")]
    assert env.logged_ws == [ws]        # log_added 푸시용 연결 전달(2026-09-11)
    assert "speak=spoken(2)" in caplog.text
    # 소요 로그: speak_llm은 첫 세그먼트까지(값 있음), stream은 전체 소요(§3-6)
    spoken_line = next(ln for ln in caplog.text.splitlines() if "speak=spoken(2)" in ln)
    assert re.search(r"speak_llm=\d+ms ", spoken_line) and "speak_llm=- " not in spoken_line
    assert "stream=" in caplog.text and re.search(r"stream=\d+ms ", spoken_line)
    # 발화 호출 인자: 관찰 슬롯·토큰 상한·문법·취소 토큰
    assert env.speak["id_slot"] == observe_handler.SLOT_OBSERVE
    assert env.speak["max_response_tokens"] == server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS
    assert env.speak["grammar"] == observe_handler.SPEAK_GRAMMAR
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


def test_trailing_pass_after_words_is_scrubbed_to_empty_and_declines(env):
    """문법은 앞머리 `<`만 막는다 — "음… <pass>"처럼 뒤쪽에 붙은 센티널은 후처리로 지우고, 빈 문장이 되면 방출하지
    않는다(=declined). 그렇지 않으면 "<pass>"가 그대로 읽힌다."""
    env.pieces.extend(["음… <pass>"])
    ws = FakeWebSocket()
    _run(ws, env)
    assert ws.frames("chat_segment") == [] and ws.frames("chat_end") == []
    res = ws.frames("observe_result")[0]
    assert res["should_speak"] is False and res["reason"] == "declined"
    assert env.state["speak_stats"] == {"asked": 1, "declined": 1, "spoken": 0}
    assert env.logged == []


def test_pass_in_middle_of_sentence_is_scrubbed_and_rest_is_spoken(env):
    env.pieces.extend(["그렇군요 <pass> 응원할게요."])
    ws = FakeWebSocket()
    _run(ws, env)
    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["그렇군요 응원할게요."]
    assert ws.frames("chat_end")[0]["llm_response"] == "그렇군요 응원할게요."
    assert env.state["last_spoken"]["text"] == "그렇군요 응원할게요."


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


def test_error_after_first_sentence_records_emitted_as_cut(env, caplog):
    """방출 ≥1 뒤 스트림 오류 — 클라가 chat_end.error를 받는 것과 대칭으로 기록에도 중단 표식."""
    caplog.set_level(logging.INFO, logger="server.handlers")
    env.pieces.extend(["첫 문장이에요. ", RuntimeError("boom")])
    ws = FakeWebSocket()
    _run(ws, env)
    end = ws.frames("chat_end")[0]
    assert end["error"] == "boom" and end["segments"] == 1
    assert env.state["last_spoken"]["text"] == "첫 문장이에요."
    assert env.state["speak_stats"]["spoken"] == 1
    assert env.logged[0][1] == "첫 문장이에요.\n" + segment_stream.CANCELLED_LOG_MARKER
    assert "speak=spoken(1,cut)" in caplog.text


async def _wait_until(cond, what: str, limit: float = 5.0):
    """조건이 참이 될 때까지 폴링 — 고정 sleep 대신 결정적 대기(상한 초과면 실패)."""
    deadline = asyncio.get_running_loop().time() + limit
    while not cond():
        if asyncio.get_running_loop().time() >= deadline:
            pytest.fail(f"timed out waiting for {what}")
        await asyncio.sleep(0.01)


def test_cancel_before_any_sentence_is_superseded(env):
    gate = threading.Event()
    env.pieces.extend([gate, "늦은 문장."])
    ws = FakeWebSocket()

    async def during():
        # 핸들러가 bg_sessions.begin에 도달한 뒤(턴이 등록된 뒤) 취소해야 이 턴이 끊긴다
        await _wait_until(lambda: CONN in bg_sessions._active, "bg turn begin")
        bg_sessions.cancel(CONN)
        gate.set()

    _run(ws, env, during)
    assert ws.frames("chat_segment") == []
    res = ws.frames("observe_result")[0]
    assert res["should_speak"] is False and res["reason"] == "superseded"
    assert env.state["last_spoken"]["at"] is None and env.logged == []
    assert env.state["speak_stats"]["spoken"] == 0


def test_cancel_during_first_sentence_tts_records_nothing(env, monkeypatch):
    """첫 문장 TTS가 도는 사이 사용자 chat 도착 — 방출 전이므로 세그먼트 없이 superseded, 기록 없음."""
    tts_started = threading.Event()
    tts_gate = threading.Event()

    def blocking_tts(text, emo):
        tts_started.set()
        tts_gate.wait(5)
        return b"WAV"

    monkeypatch.setattr(segment_stream, "text_to_speech", blocking_tts)
    env.pieces.extend(["첫 문장이에요."])
    ws = FakeWebSocket()

    async def during():
        await _wait_until(tts_started.is_set, "first-sentence TTS start")
        bg_sessions.cancel(CONN)
        tts_gate.set()

    _run(ws, env, during)
    assert ws.frames("chat_segment") == []
    res = ws.frames("observe_result")[0]
    assert res["should_speak"] is False and res["reason"] == "superseded"
    assert env.state["last_spoken"]["at"] is None and env.logged == []
    assert env.state["speak_stats"]["spoken"] == 0


def test_first_deadline_reports_error_speak(env, monkeypatch, caplog):
    caplog.set_level(logging.INFO, logger="server.handlers")
    monkeypatch.setattr(observe_handler, "_SPEAK_TIMEOUT_SEC", 0.2)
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


def test_streaming_speak_prompt_has_memory_block(env, monkeypatch):
    """스트리밍 발화 프롬프트에도 장기 기억이 들어간다(스펙 2026-09-11 observe-memory §3-3)."""
    monkeypatch.setattr(support, "_fetch_speak_memory_block", lambda: "[기억하고 있는 사실]\n- 솔로")
    env.pieces.extend(["오, 코드 짜시네요!"])
    _run(FakeWebSocket(), env)
    assert "- 솔로" in env.speak["messages"][0]["content"]
    # 새 구간은 종전 그대로 — 이어지는 구간 전용 블록이 새지 않는다(스펙 2026-09-12 §3-4)
    assert "[이어지는 활동]" not in env.speak["messages"][0]["content"]


def test_continued_stream_speak_gets_continued_block(env, monkeypatch):
    """스트리밍 경로도 이어지는 구간 전용 system 블록과 [지금 화면]을 받는다(스펙 2026-09-12 §3-4)."""
    # 픽스처의 '발화는 스트리밍이어야 한다' 안전망을 그대로 유지한 채 관찰 응답만 same=True로 바꾼다.
    monkeypatch.setattr(observe_handler, "generate_llm_response",
                        lambda **kw: _obs_json(same=True) if kw["inputType"] == OBSERVE
                        else pytest.fail("speak must stream"))
    meta = FrameMeta("Code", "a")
    obs = observe_handler.verify_observation(
        observe_handler.normalize_observation(json.loads(_obs_json())), meta)
    env.state["timeline"].apply(obs, meta)
    # 낮은 32비트를 뒤집어 이번 프레임과의 해밍 거리를 정확히 32로 만든다.
    env.state["gate"].last_hash = compute_dhash(env.image_path) ^ ((1 << 32) - 1)

    ws = FakeWebSocket()
    asyncio.run(observe_handler.handle_observe(ws, "c1", {
        "image_id": env.image_id, "process": "Code", "title": "a", "speak_level": "active"}, conn_key=CONN))

    messages = env.speak["messages"]
    assert "[이어지는 활동]" in messages[0]["content"]
    assert "[지금 화면]\nobserve.py 탭" in messages[-1]["content"]


def test_quiet_mode_streams_observe_speech_without_synthesis(env, monkeypatch):
    """조용한 모드(보고서 F10) — 관찰 패킷의 tts:false면 발화 세그먼트에 소리가 없다. 글·감정·기록은 그대로."""
    tts = []
    monkeypatch.setattr(segment_stream, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    env.pieces.extend(["오, 코드 짜시네요!"])
    ws = FakeWebSocket()
    asyncio.run(observe_handler.handle_observe(ws, "c1", {"image_id": env.image_id, "tts": False}, conn_key=CONN))
    seg = ws.frames("chat_segment")[0]
    assert seg["text"] == "오, 코드 짜시네요!" and seg["emotion"] == "happy"
    assert seg["audio_filename"] == "" and seg["tts_enabled"] is False
    assert tts == [] and env.logged
