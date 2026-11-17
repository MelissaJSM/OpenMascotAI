# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_chat_stream.py
# 채팅 스트리밍 파이프라인 — 세그먼트 순서·첫 문장 감정 고정·전문 재분석·
# TTS 실패 계속 진행·TTS_MODE=0·취소(부분 로그)·폴백 플래그.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
from types import SimpleNamespace

import pytest

import Core.llm.prompts as llm_prompts
import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
import Core.server.handlers.segment_stream as segment_stream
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
    # 이 파일은 도구 없는 예전 일반 채팅 경로 자체를 검증한다 — 웹 도구 루프(기본 켜짐)를 꺼 둔다
    # (스펙 2026-09-02 §2-1: '웹 검색 사용'(DB chat_web_tools)이 꺼지면 예전 경로).
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", True, raising=False)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)

    def fake_fetch_chat_context(db, tok, ctx, **kw):
        kw["view_info"]["session_id"] = 7      # 턴 시작 때 읽은 세션 — 기록까지 들고 가는지 본다(스펙 2026-10-08 §4-2)
        return [], ""

    monkeypatch.setattr(chat.memory, "fetch_chat_context", fake_fetch_chat_context)
    monkeypatch.setattr(chat.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)

    emotions = []       # analyze_emotion 호출 기록 (인자)
    emo_queue = ["happy", "sad"]    # 첫 문장 → happy, 전문 재분석 → sad

    def fake_emotion(text):
        emotions.append(text)
        return emo_queue[min(len(emotions) - 1, len(emo_queue) - 1)]

    monkeypatch.setattr(chat.analyzer, "analyze_emotion", fake_emotion)   # chat·chat_support·turn 공용(소유 모듈 1곳)
    monkeypatch.setattr(segment_stream, "analyze_emotion", fake_emotion)

    tts_calls = []
    fake_tts = lambda text, emo: tts_calls.append((text, emo)) or b"WAV"
    fake_store = lambda b, host: ("seg.wav", "http://x/seg.wav")
    monkeypatch.setattr(chat.cs, "text_to_speech", fake_tts)
    monkeypatch.setattr(segment_stream, "text_to_speech", fake_tts)
    monkeypatch.setattr(chat.cs, "store_wav", fake_store)
    monkeypatch.setattr(segment_stream, "store_wav", fake_store)

    logged = []
    logged_ws = []
    sessions = []       # record_log가 받은 session_id

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None, ws=None,
                              tool_turn=None, session_id=None):
        logged.append((user, assistant, emotion))
        logged_ws.append(ws)
        sessions.append(session_id)

    monkeypatch.setattr(chat.common, "record_log", fake_record_log)   # chat·chat_support·turn 공용(소유 모듈 1곳)

    pieces = []     # 테스트가 채우는 LLM 델타 목록
    # 핸들러가 넘긴 인자로 실제 빌더가 조립하는 마지막 user 메시지 — 프롬프트 주입 검증용
    # (activity_block은 kwarg로 오므로 user_input만 봐서는 주입 여부를 알 수 없다).
    inputs = []

    def fake_stream(user_input, recent_conversation, emotion, image_paths=None,
                    use_think=False, memory_block="", cancel=None, activity_block=""):
        inputs.append(llm_prompts._build_chat_messages(
            user_input, recent_conversation, emotion, memory_block=memory_block,
            activity_block=activity_block)[-1]["content"])
        for p in pieces:
            if cancel is not None and cancel.is_set():
                return
            if isinstance(p, Exception):
                raise p
            if isinstance(p, threading.Event):
                p.wait(5)       # 취소 테스트용 — 이벤트가 세트될 때까지 대기
                continue
            yield p

    monkeypatch.setattr(chat.llm_handler, "generate_chat_response_stream", fake_stream)
    legacy = []
    monkeypatch.setattr(chat, "generate_llm_response",
                        lambda **kw: legacy.append(kw) or "legacy reply")
    return SimpleNamespace(pieces=pieces, emotions=emotions, tts=tts_calls,
                           logged=logged, logged_ws=logged_ws, legacy=legacy, inputs=inputs, sessions=sessions)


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
    assert env.logged_ws == [ws]        # log_added 푸시용 연결 전달(2026-09-11)
    assert env.sessions == [7]          # 턴 시작 때 읽은 세션에 기록(스펙 2026-10-08 §4-2)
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

    monkeypatch.setattr(chat.cs, "text_to_speech", flaky)
    monkeypatch.setattr(segment_stream, "text_to_speech", flaky)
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
    # 방출된 문장까지만 로그에 남고, 중단 표식이 꼬리 줄로 붙는다 (로그 창에서
    # "왜 짧은지"가 보이도록 — 2026-09-01 제보). 프레임 본문에는 붙지 않는다.
    logged = env.logged[0][1]
    assert logged.startswith("첫 문장은 나갑니다.")
    assert "[중단됨]" in logged
    assert "[중단됨]" not in end["llm_response"]


def test_stream_flag_off_uses_legacy(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert env.legacy                                  # 기존 경로 호출됨
    assert ws.frames("chat_result")                    # 단일 chat_result
    assert not ws.frames("chat_segment")


def test_legacy_path_tts_drops_japanese_but_reply_is_unchanged(env, monkeypatch):
    """단발 마무리(_finalize_chat)도 TTS 입력에서만 일본어·한자를 뺀다(보고서 D15) — chat_result 문장은 그대로."""
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    monkeypatch.setattr(chat, "generate_llm_response", lambda **kw: "작은折りたた이 우산 챙기세요")
    ws = FakeWebSocket()
    _run(ws, {"text": "비 와?"})
    assert [t for t, _ in env.tts] == ["작은이 우산 챙기세요"]
    assert ws.frames("chat_result")[0]["llm_response"] == "작은折りたた이 우산 챙기세요"


def test_legacy_path_skips_tts_when_nothing_speakable(env, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    monkeypatch.setattr(chat, "generate_llm_response", lambda **kw: "そうですね。")
    ws = FakeWebSocket()
    _run(ws, {"text": "응?"})
    assert env.tts == []
    res = ws.frames("chat_result")[0]
    assert res["llm_response"] == "そうですね。" and res["audio_filename"] is None


def test_stream_error_after_segments_sends_chat_end_with_error(env):
    """스트림 중간 오류(스펙 §7 1행) — 방출분까지 유효, chat_end.error에 사유, 부분 로그."""
    env.pieces.extend(["첫 문장은 나갑니다. ", RuntimeError("boom")])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert len(ws.frames("chat_segment")) == 1
    end = ws.frames("chat_end")[0]
    assert "boom" in end["error"]
    assert end["llm_response"] == "첫 문장은 나갑니다."      # 방출분까지만
    assert env.logged and env.logged[0][1] == "첫 문장은 나갑니다."


def test_stream_error_before_any_segment_uses_ws_error(env):
    """한 문장도 못 나간 오류 — 기존 경로처럼 error op, chat_end 없음(클라는 turn_id를 모른다)."""
    env.pieces.append(RuntimeError("early boom"))
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert not ws.frames("chat_segment")
    assert not ws.frames("chat_end")
    assert ws.frames("error")           # ws_error 프레임
    assert not env.logged


def test_segment_carries_tts_enabled_flag(env, monkeypatch):
    env.pieces.extend(["소리 있는 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert ws.frames("chat_segment")[0]["tts_enabled"] is True

    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    env.pieces.clear()
    env.pieces.extend(["소리 없는 문장입니다."])
    ws2 = FakeWebSocket()
    _run(ws2, {"text": "hi"})
    assert ws2.frames("chat_segment")[0]["tts_enabled"] is False


def test_final_emotion_failure_keeps_first_sentence_emotion(env, monkeypatch):
    """전문 재분석 실패 — ws_error로 새지 않고 첫 문장 감정으로 chat_end가 나간다."""
    calls = {"n": 0}

    def flaky_emotion(text):
        calls["n"] += 1
        if calls["n"] == 1:
            return "happy"
        raise RuntimeError("emotion boom")

    monkeypatch.setattr(chat.analyzer, "analyze_emotion", flaky_emotion)
    monkeypatch.setattr(segment_stream, "analyze_emotion", flaky_emotion)
    env.pieces.extend(["한 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    end = ws.frames("chat_end")[0]
    assert end["emotion"] == "happy" and end["error"] == ""
    assert not ws.frames("error")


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
    def fetch_and_cancel(db, tok, ctx, **kw):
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


def test_prepare_failure_releases_turn_registry(env, monkeypatch):
    """handle_chat이 진입 즉시 begin한 턴은 준비 단계 예외에도 finally로 정리된다 — 레지스트리 누수 방지."""
    def boom(db, tok, ctx, **kw):
        raise RuntimeError("db down")

    monkeypatch.setattr(chat.memory, "fetch_chat_context", boom)
    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "hi", "req_id": "r-4"}, conn_key="c1"))
    assert ws.frames("error")[0]["req_id"] == "r-4"    # 종결 프레임 1건(error)으로 끝난다
    assert stream_sessions.cancel("c1") is False       # 등록된 턴이 남아 있지 않다


# ── LLM 로그 창에 최종 답변 한 줄 (🔹 마커 → output_pipeline이 llm 채널로 분류) ─────────

def test_stream_prints_final_reply_line_for_llm_log(env, capsys):
    env.pieces.extend(["첫 문장입니다! ", "둘째 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    out = capsys.readouterr().out
    assert "🔹 LLM 응답: 첫 문장입니다! 둘째 문장입니다." in out


# ── [최근 화면 활동] 블록 주입 (스펙 2026-09-08 quiet-observe §3-3) ───────────────

def _seed_timeline(client_id: str, subject: str = "a.py"):
    """관찰 타임라인에 구간 1개를 심는다 — 관찰 핸들러가 저장소를 채운 상태를 흉내낸다."""
    from Core.observe.gate import FrameMeta
    from Core.observe.timeline import (normalize_observation, timeline_store,
                                              verify_observation)
    meta = FrameMeta("Code", "a")
    obs = verify_observation(normalize_observation(
        {"evidence": "e", "app": "x", "activity": "coding", "subject": subject,
         "confidence": "high", "same_as_previous": False}), meta)
    timeline_store.get(client_id).apply(obs, meta)


def test_activity_block_from_store_goes_into_prompt_but_not_log(env):
    """저장소에 구간이 있으면 LLM 입력에 [최근 화면 활동]이 붙고, DB 로그에는 원문만(스펙 quiet-observe §3-3)."""
    from Core.observe.timeline import timeline_store
    timeline_store.clear()
    try:
        _seed_timeline("c1")
        env.pieces.extend(["안녕하세요."])
        ws = FakeWebSocket()
        asyncio.run(chat.handle_chat(ws, {"text": "나 아까 뭐 했지?"}, conn_key="c1:k", client_id="c1"))
        assert "[최근 화면 활동]\n" in env.inputs[0] and "코딩 — a.py (지금)" in env.inputs[0]
        assert env.logged[0][0] == "나 아까 뭐 했지?"      # 로그는 사용자 원문만
    finally:
        timeline_store.clear()


def test_activity_block_reaches_the_legacy_non_streaming_path(env, monkeypatch):
    """STREAM_CHAT=False인 예전 경로도 같은 블록을 받는다(generate_llm_response의 activity_block)."""
    from Core.observe.timeline import timeline_store
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    timeline_store.clear()
    try:
        _seed_timeline("c1")
        ws = FakeWebSocket()
        asyncio.run(chat.handle_chat(ws, {"text": "나 아까 뭐 했지?"}, conn_key="c1:k", client_id="c1"))
        assert "코딩 — a.py (지금)" in env.legacy[0]["activity_block"]
        assert ws.frames("chat_result")                    # 기존 계약 그대로 단일 chat_result
        assert env.logged[0][0] == "나 아까 뭐 했지?"      # 로그는 사용자 원문만
    finally:
        timeline_store.clear()


def test_no_client_id_or_empty_store_means_no_block(env):
    """client_id가 없거나(구 클라·라우트 밖 호출) 저장소가 비면 블록도 없다 — 기존 프롬프트 그대로."""
    from Core.observe.timeline import timeline_store
    timeline_store.clear()
    env.pieces.extend(["응."])

    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "x"}, conn_key="c9:k"))    # client_id 없음
    assert "[최근 화면 활동]" not in env.inputs[0]

    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "x"}, conn_key="c1:k", client_id="c1"))   # 빈 저장소
    assert "[최근 화면 활동]" not in env.inputs[1]


def test_store_failure_does_not_break_chat(env, monkeypatch):
    """저장소가 터져도 채팅은 블록 없이 정상 종결한다 — 관찰이 대화를 망가뜨리지 않는다."""
    from Core.observe.timeline import timeline_store

    def boom(*a, **k):
        raise RuntimeError("boom")

    monkeypatch.setattr(timeline_store, "recent_block", boom)
    env.pieces.extend(["응."])
    ws = FakeWebSocket()
    asyncio.run(chat.handle_chat(ws, {"text": "x"}, conn_key="c1:k", client_id="c1"))
    assert ws.frames("chat_end") and "[최근 화면 활동]" not in env.inputs[0]


def test_chat_segments_carry_source_chat(env):
    """스펙 2026-09-10 §3-2 — 채팅 턴의 세그먼트·종결 프레임은 source="chat"을 싣는다."""
    env.pieces.extend(["하나. ", "둘이다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi"})
    assert all(s["source"] == "chat" for s in ws.frames("chat_segment"))
    assert ws.frames("chat_end")[0]["source"] == "chat"


# ── 조용한 모드(보고서 F10) — 페이로드 tts:false면 합성만 건너뛰고 글·감정·표정 프레임은 그대로 ─────────

def test_quiet_mode_streams_text_and_emotion_without_synthesis(env):
    env.pieces.extend(["첫 문장입니다! ", "둘째 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "tts": False})
    segs = ws.frames("chat_segment")
    assert [s["text"] for s in segs] == ["첫 문장입니다!", "둘째 문장입니다."]
    assert all(s["emotion"] == "happy" and s["audio_filename"] == "" and s["tts_enabled"] is False for s in segs)
    assert env.tts == []
    end = ws.frames("chat_end")[0]
    assert end["emotion"] == "sad" and end["segments"] == 2       # 전문 재분석(표정)은 그대로
    assert env.logged and env.logged[0][2] == "sad"


@pytest.mark.parametrize("data", [{}, {"tts": True}, {"tts": 0}, {"tts": "false"}, {"tts": None}])
def test_only_boolean_false_turns_the_voice_off(env, data):
    """구 클라(필드 없음)와 bool false가 아닌 값은 지금처럼 합성한다 — 관찰 lookup 플래그와 같은 규칙."""
    env.pieces.extend(["소리 있는 문장입니다."])
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", **data})
    assert ws.frames("chat_segment")[0]["audio_filename"] == "seg.wav"
    assert len(env.tts) == 1


def test_quiet_mode_on_the_legacy_single_frame_path(env, monkeypatch):
    """단발 마무리(_finalize_chat — 일반 채팅·자비스 단발 공용)도 tts:false면 합성하지 않는다. 감정은 그대로."""
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "tts": False})
    res = ws.frames("chat_result")[0]
    assert res["llm_response"] == "legacy reply" and res["emotion"] == "happy"
    assert res["audio_filename"] is None and res["audio_url"] is None
    assert env.tts == []


# ── 대화 실패 사유는 쉬운 말로(점검 2026-11-17 S-1) ─────────────────────────────────────────
def _http_error(status):
    """requests가 raise_for_status로 올리는 것과 같은 HTTPError(본문에 요청 주소가 든다)."""
    import requests
    resp = requests.Response()
    resp.status_code = status
    return requests.HTTPError(f"{status} Client Error: Too Many Requests for url: https://api.example/v1/chat/completions",
                              response=resp)


def _wrapped(message, cause):
    """Anthropic 어댑터처럼 `raise RuntimeError(...) from cause`로 감싼 예외."""
    try:
        raise RuntimeError(message) from cause
    except RuntimeError as e:
        return e


class _SdkStatusError(Exception):
    """SDK 상태 오류 흉내 — status_code만 든다."""
    def __init__(self, status_code):
        super().__init__(f"status {status_code}")
        self.status_code = status_code


def _plain_cases():
    import requests
    from Core.llm.providers.base import KEY_REJECTED_TEXT, LLMUnauthorized
    api, local = True, False
    return [
        (api, _http_error(429), "외부 서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 해 보고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요"),
        (api, _http_error(402), "외부 서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 해 보고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요"),
        (api, _wrapped("Anthropic 오류(HTTP 429): rate_limit_error", _SdkStatusError(429)),   # loc-ignore — 어댑터 원문 흉내
         "외부 서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 해 보고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요"),
        (api, _http_error(404), "외부 서비스가 고른 모델을 찾지 못했습니다 — 관리 패널의 대화 모델 탭에서 모델을 다시 고르고 [설정 적용]을 누르세요"),
        (api, requests.ConnectionError("HTTPSConnectionPool(host='api.example', port=443): Max retries exceeded"),
         "외부 서비스에 연결하지 못했습니다 — 인터넷 연결을 확인한 뒤 다시 해 보세요"),
        (api, requests.ReadTimeout("HTTPSConnectionPool(host='api.example', port=443): Read timed out."),
         "외부 서비스가 제때 답하지 않았습니다 — 잠시 뒤 다시 보내 보세요"),
        (api, TimeoutError("Anthropic 요청 시간 초과"), "외부 서비스가 제때 답하지 않았습니다 — 잠시 뒤 다시 보내 보세요"),   # loc-ignore
        (api, _http_error(500), "외부 서비스에 요청하지 못했습니다 — 잠시 뒤 다시 시도해 보세요"),
        (api, LLMUnauthorized(KEY_REJECTED_TEXT), str(KEY_REJECTED_TEXT)),        # 이미 쉬운 문장 — 그대로
        (api, KeyError("choices"), "서버에서 문제가 생겼습니다 — 다시 보내 보고, 계속되면 관리 패널 홈에서 [다시 시작]을 누르세요"),
        (local, requests.ConnectionError("HTTPConnectionPool(host='127.0.0.1', port=8080): Max retries exceeded"),
         "대화 엔진에 연결하지 못했습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요"),
        (local, requests.ReadTimeout("HTTPConnectionPool(host='127.0.0.1', port=8080): Read timed out."),
         "대화 모델이 제때 답하지 않았습니다 — 잠시 뒤 다시 보내 보세요"),
        (local, _http_error(500), "대화 엔진이 요청을 처리하지 못했습니다 — 다시 보내 보고, 계속되면 관리 패널 홈에서 [다시 시작]을 누르세요"),
        (local, _http_error(404), "대화 엔진이 요청을 처리하지 못했습니다 — 다시 보내 보고, 계속되면 관리 패널 홈에서 [다시 시작]을 누르세요"),
        (local, RuntimeError("db down"), "서버에서 문제가 생겼습니다 — 다시 보내 보고, 계속되면 관리 패널 홈에서 [다시 시작]을 누르세요"),
    ]


@pytest.mark.parametrize("api_mode, exc, plain", _plain_cases())
def test_chat_failure_reaches_the_bubble_in_plain_words(env, monkeypatch, caplog, api_mode, exc, plain):
    """error 프레임의 message는 캐릭터 앱 말풍선에 그대로 나온다 — 예외 원문("429 Client Error … for url", "HTTPConnectionPool…")
    대신 무슨 일인지와 할 일을 싣는다(컨셉 만들기와 같은 갈래: 사용 한도·모델·연결·시간 초과, 키 거부는 원래 문장 그대로).
    원문은 서버 기록에 남는다. 프레임의 꼴(op·code·message·req_id)은 그대로다."""
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api" if api_mode else "local")
    env.pieces.append(exc)
    ws = FakeWebSocket()
    with caplog.at_level("WARNING", logger="server.handlers"):
        _run(ws, {"text": "hi", "req_id": "r-9"})
    assert ws.frames("error") == [{"op": "error", "code": 500, "message": plain, "req_id": "r-9"}]
    assert len(plain) <= 120                                    # 말풍선이 자르는 길이(ChatTurnNotices.MaxReasonChars) 안
    raw = str(exc)
    if raw and raw != plain:
        assert raw not in ws.frames("error")[0]["message"]
        assert any(raw in r.getMessage() for r in caplog.records)   # 원문은 서버 기록에


def test_context_fetch_failure_is_also_plain(env, monkeypatch):
    """LLM 밖의 실패(대화 기록을 읽지 못함)도 같은 길을 탄다 — 원문("db down") 대신 '그 밖' 문구."""
    def boom(db, tok, ctx, **kw):
        raise RuntimeError("db down")

    monkeypatch.setattr(chat.memory, "fetch_chat_context", boom)
    ws = FakeWebSocket()
    _run(ws, {"text": "hi", "req_id": "r-10"})
    frame = ws.frames("error")[0]
    assert frame["req_id"] == "r-10" and "db down" not in frame["message"]
    assert frame["message"].startswith("서버에서 문제가 생겼습니다 — ")
