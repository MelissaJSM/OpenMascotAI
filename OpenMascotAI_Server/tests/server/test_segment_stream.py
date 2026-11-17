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


def test_quoted_sentinel_still_declines(env):
    """모델이 "<pass>"처럼 따옴표로 감싸도 센티널로 본다(홀드백 비교는 앞 공백·따옴표·백틱 제거 후)."""
    ws = FakeWebSocket()
    out = _run(ws, ['"<pa', 'ss>"'], sentinel="<pass>")
    assert ws.sent == [] and out.declined and out.emitted == []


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


def test_wall_deadline_applies_when_consumer_is_slower_than_producer(env, monkeypatch):
    """프로듀서가 소비자(문장당 TTS)보다 빨라 큐가 비지 않아도 wall 마감은 매 반복 평가된다."""
    monkeypatch.setattr(ss, "text_to_speech", lambda t, e: time.sleep(0.15) or b"WAV")
    ws = FakeWebSocket()
    out = _run(ws, [f"문장 {i}. " for i in range(12)], first=5.0, wall=0.3)
    end = ws.frames("chat_end")[0]
    assert out.timed_out and end["error"] == "timeout"
    assert 0 < end["segments"] < 12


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


def test_consumer_error_after_first_sentence_still_ends_turn(env, monkeypatch):
    """소비자 측 오류(후처리·감정 분석 등)도 stream_err로 흡수 — 방출 ≥1이면 chat_end(error)로 종결하고 세션을 닫는다.
    (음성 파일 저장 실패는 방출기가 스스로 삼킨다 — 아래 test_wav_store_failure_…)"""
    calls = []

    def flaky_post(sentence):
        calls.append(sentence)
        if len(calls) == 2:
            raise OSError("disk full")
        return sentence

    ws = FakeWebSocket()
    out = _run(ws, ["첫 문장. ", "둘째 문장. ", "셋째 문장."], postprocess=flaky_post)
    assert len(ws.frames("chat_segment")) == 1
    end = ws.frames("chat_end")[0]
    assert "disk full" in end["error"] and end["segments"] == 1
    assert isinstance(out.error, OSError) and out.emitted == ["첫 문장."]
    assert not out.cancelled and not out.timed_out
    assert bg_sessions.cancel("c1") is False                    # 세션이 정리됐다


def test_wav_store_failure_sends_that_sentence_without_audio_and_the_turn_still_ends(env, monkeypatch):
    """음성 파일을 쓰지 못해도(저장 공간·권한) 턴이 깨지지 않는다(점검 2026-11-17 S-15) — 그 문장만 소리 없이 나가고
    (말할 글자가 없을 때와 같은 프레임) 다음 문장과 종결 프레임이 그대로 이어진다. 예전에는 예외가 방출기 밖으로 새어
    채팅·자비스 턴이 앞 문장을 내보낸 채 chat_end 없이 끝났다."""
    calls = []

    def flaky_store(b, h):
        calls.append(b)
        if len(calls) == 2:
            raise OSError("disk full")
        return ("seg.wav", "http://x/seg.wav")

    monkeypatch.setattr(ss, "store_wav", flaky_store)
    ws = FakeWebSocket()
    out = _run(ws, ["첫 문장. ", "둘째 문장. ", "셋째 문장."])
    segs = ws.frames("chat_segment")
    assert [s["seq"] for s in segs] == [0, 1, 2]
    assert [s["audio_filename"] for s in segs] == ["seg.wav", "", "seg.wav"]
    assert segs[1]["audio_url"] == "" and segs[1]["tts_enabled"] is True and segs[1]["text"] == "둘째 문장."
    end = ws.frames("chat_end")[0]
    assert end["error"] == "" and end["segments"] == 3
    assert out.error is None and out.emitted == ["첫 문장.", "둘째 문장.", "셋째 문장."]


def test_emitter_swallows_a_wav_store_failure(env, monkeypatch):
    """채팅·자비스 턴이 직접 쓰는 방출기 — 저장 실패가 emit 밖으로 새지 않는다(True를 돌려주고 문장은 나간다)."""
    def broken_store(b, h):
        raise PermissionError("denied")

    monkeypatch.setattr(ss, "store_wav", broken_store)
    ws = FakeWebSocket()
    emitter = ss.SegmentEmitter(ws, "t1", threading.Event(), req_id="r1")
    assert asyncio.run(emitter.emit("저장이 안 되는 문장입니다.")) is True
    seg = ws.frames("chat_segment")[0]
    assert seg["audio_filename"] == "" and seg["audio_url"] == "" and seg["req_id"] == "r1"
    assert emitter.seq == 1 and emitter.emitted == ["저장이 안 되는 문장입니다."]


def test_stream_error_before_any_sentence_sends_nothing(env):
    ws = FakeWebSocket()
    out = _run(ws, [RuntimeError("boom")])
    assert ws.sent == [] and isinstance(out.error, RuntimeError) and out.emitted == []


def test_missing_turn_id_falls_back_to_fresh_uuid(env):
    """turn_id가 비어 있으면(conn_key 빈 호출 등) uuid로 대체한다 — chat_segment.turn_id는 절대 null이 아니다."""
    ws = FakeWebSocket()
    turn = (None, threading.Event())

    async def go():
        return await ss.stream_plain_turn(
            ws, "c-none", bg_sessions, turn, _gen(["첫 문장. ", "둘째 문장."], turn[1]), source="observe",
            first_deadline=15.0, wall_deadline=30.0)

    out = asyncio.run(go())
    segs = ws.frames("chat_segment")
    assert len(segs) == 2 and out.emitted == ["첫 문장.", "둘째 문장."]
    ids = {s["turn_id"] for s in segs} | {ws.frames("chat_end")[0]["turn_id"]}
    assert len(ids) == 1
    tid = ids.pop()
    assert isinstance(tid, str) and len(tid) == 32     # uuid4().hex
    assert bg_sessions.cancel("c-none") is False


def test_tts_off_sends_text_only(env, monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    ws = FakeWebSocket()
    _run(ws, ["소리 없는 문장."])
    seg = ws.frames("chat_segment")[0]
    assert seg["audio_filename"] == "" and seg["tts_enabled"] is False and env.tts == []


def test_tts_text_drops_japanese_but_segment_text_is_unchanged(env, monkeypatch):
    """방출기는 TTS 입력에서만 일본어·한자·이모지를 뺀다(보고서 D15) — 화면 문장(chat_segment.text)은 그대로."""
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    ws = FakeWebSocket()
    _run(ws, ["작은折りたた이 우산 챙겨요😊."])
    seg = ws.frames("chat_segment")[0]
    assert seg["text"] == "작은折りたた이 우산 챙겨요😊."
    assert [t for t, _ in env.tts] == ["작은이 우산 챙겨요."]
    assert seg["audio_filename"] == "seg.wav"


def test_sentence_with_nothing_speakable_is_sent_without_audio(env, monkeypatch):
    """지우고 나서 말할 글자가 없으면 합성하지 않는다 — 문장은 소리 없이 그대로 나간다(보고서 D15)."""
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    ws = FakeWebSocket()
    _run(ws, ["そうですね。"])
    seg = ws.frames("chat_segment")[0]
    assert seg["text"] == "そうですね。" and seg["audio_filename"] == "" and seg["tts_enabled"] is True
    assert env.tts == []


# ── 조용한 모드(보고서 F10) — 방출기는 tts=False면 합성만 건너뛴다 ─────────────────────────────

def test_emitter_without_tts_still_sends_text_and_emotion(env):
    ws = FakeWebSocket()
    cancel = threading.Event()
    emitter = ss.SegmentEmitter(ws, "t1", cancel, req_id="r1", tts=False)
    assert asyncio.run(emitter.emit("소리 없이 보낼 문장입니다.")) is True
    seg = ws.frames("chat_segment")[0]
    assert seg["text"] == "소리 없이 보낼 문장입니다." and seg["emotion"] == "happy"
    assert seg["audio_filename"] == "" and seg["audio_url"] == ""
    assert seg["tts_enabled"] is False          # 클라는 자막만 바로 붙인다(TTS 꺼짐과 같은 재생 규칙)
    assert env.tts == []


def test_plain_turn_passes_quiet_mode_to_the_emitter(env):
    ws = FakeWebSocket()
    turn = bg_sessions.begin("c1")
    out = asyncio.run(ss.stream_plain_turn(ws, "c1", bg_sessions, turn, _gen(["첫 문장. ", "둘째 문장."]),
                                           source="notification", tts=False))
    assert out.emitted == ["첫 문장.", "둘째 문장."]
    assert env.tts == []
    assert all(s["tts_enabled"] is False for s in ws.frames("chat_segment"))
    assert ws.frames("chat_end")[0]["segments"] == 2
