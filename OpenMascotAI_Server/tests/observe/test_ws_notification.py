# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_notification.py
# 알림 턴 취소(스펙 2026-09-02 §4-3) — chat 도착 시 TTS·로그 없이 superseded 프레임.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
from Core.observe import notification as notification_handler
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
    # 단발 경로 고정 — 알림 스트리밍(STREAM_CHAT)은 test_ws_notification_stream.py가 본다
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    tts = []
    monkeypatch.setattr(notification_handler, "text_to_speech", lambda t, e: tts.append(t) or b"WAV")
    monkeypatch.setattr(notification_handler, "store_wav", lambda b, h: ("n.wav", "http://x/n.wav"))
    monkeypatch.setattr(notification_handler, "analyze_emotion", lambda t: "Neutral")
    logged = []
    logged_ws = []

    async def fake_log(*a, **k):
        logged.append(a)
        logged_ws.append(k.get("ws"))

    monkeypatch.setattr(notification_handler, "record_log", fake_log)
    return SimpleNamespace(tts=tts, logged=logged, logged_ws=logged_ws)


def test_cancelled_llm_sends_superseded(env, monkeypatch):
    def fake_llm(**kw):
        assert kw["cancel"] is not None
        raise notification_handler.LLMCancelled()

    monkeypatch.setattr(notification_handler, "generate_llm_response", fake_llm)
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}, conn_key="c1:k"))
    assert ws.sent == [{"op": "notification_result", "should_speak": False, "llm_response": None,
                        "reason": "superseded", "emotion": "Neutral",
                        "audio_filename": None, "audio_url": None}]
    assert env.tts == [] and env.logged == []
    assert bg_sessions.cancel("c1:k") is False


def test_cancel_after_llm_skips_tts(env, monkeypatch):
    def fake_llm(**kw):
        kw["cancel"].set()
        return "새 메시지네요!"

    monkeypatch.setattr(notification_handler, "generate_llm_response", fake_llm)
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}, conn_key="c1:k"))
    assert ws.sent[0]["should_speak"] is False and ws.sent[0]["reason"] == "superseded"
    assert env.tts == [] and env.logged == []


def test_normal_path_speaks(env, monkeypatch):
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: "새 메시지네요!")
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}, conn_key="c1:k"))
    assert ws.sent[0]["should_speak"] is True and ws.sent[0]["audio_filename"] == "n.wav"
    assert env.tts == ["새 메시지네요!"] and len(env.logged) == 1
    assert env.logged_ws == [ws]        # log_added 푸시용 연결 전달(2026-09-11)


def test_without_conn_key_still_speaks(env, monkeypatch):
    """conn_key 없이(구 호출부·단위 테스트) 불러도 레지스트리 없이 정상 발화."""
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: "알림이에요!")
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}))
    assert ws.sent[0]["should_speak"] is True and env.tts == ["알림이에요!"]


def test_user_prompt_does_not_repeat_persona(env, monkeypatch):
    """페르소나는 system에만 있다(_build_notification_messages) — user 프롬프트 앞에 또 붙이지 않는다(보고서 P5)."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "PERSONA-MARK 루시아 설정")
    seen = {}
    monkeypatch.setattr(notification_handler, "generate_llm_response",
                        lambda **kw: seen.update(kw) or "알림이에요!")
    asyncio.run(notification_handler.handle_notification(ws := FakeWebSocket(), "c1",
                                                         {"app_name": "KakaoTalk", "content": "회의 10분 전"}))
    assert ws.sent[0]["should_speak"] is True
    assert "PERSONA-MARK" not in seen["user_input"]
    assert "KakaoTalk" in seen["user_input"] and "회의 10분 전" in seen["user_input"]


def test_tts_gets_text_without_japanese_or_kanji(env, monkeypatch):
    """TTS에는 일본어·한자를 뺀 문장이 가고(보고서 D15), 화면 문장(llm_response)은 그대로다."""
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: "작은折りたた이 우산 챙기세요")
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}))
    assert env.tts == ["작은이 우산 챙기세요"]
    assert ws.sent[0]["llm_response"] == "작은折りたた이 우산 챙기세요"


def test_tts_skipped_when_nothing_speakable_remains(env, monkeypatch):
    """전부 일본어라 지우고 나면 말할 글자가 없으면 합성하지 않는다 — 화면 문장은 그대로 나간다(보고서 D15)."""
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: "そうですね。")
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x"}))
    assert env.tts == []
    assert ws.sent[0]["should_speak"] is True and ws.sent[0]["llm_response"] == "そうですね。"
    assert ws.sent[0]["audio_filename"] is None


# ── 외부 트리거(보고서 F23) 단발 경로 — 말한 경우에만 결과 프레임(source 표시), 무방출·양보는 프레임 없음 ─────

def test_notify_single_path_marks_its_source(env, monkeypatch):
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: "빌드가 끝났대요!")
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "외부 알림", "content": "빌드"},
                                                         conn_key="c1:k", source="notify"))
    assert len(ws.sent) == 1
    res = ws.sent[0]
    assert res["op"] == "notification_result" and res["source"] == "notify"
    assert res["should_speak"] is True and res["llm_response"] == "빌드가 끝났대요!"
    assert len(env.logged) == 1


@pytest.mark.parametrize("reply", ["", None])
def test_notify_single_path_with_nothing_to_say_sends_no_frame(env, monkeypatch, reply):
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: reply)
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "외부 알림", "content": "빌드"},
                                                         conn_key="c1:k", source="notify"))
    assert ws.sent == [] and env.logged == []


def test_notify_single_path_yielding_sends_no_frame(env, monkeypatch):
    def fake_llm(**kw):
        raise notification_handler.LLMCancelled()

    monkeypatch.setattr(notification_handler, "generate_llm_response", fake_llm)
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "외부 알림", "content": "빌드"},
                                                         conn_key="c1:k", source="notify"))
    assert ws.sent == [] and env.tts == []


def test_quiet_mode_single_notification_has_no_audio(env, monkeypatch):
    """조용한 모드(보고서 F10) — 단발 알림 반응도 tts:false면 합성하지 않는다. 글·감정·기록은 그대로."""
    monkeypatch.setattr(notification_handler, "generate_llm_response", lambda **kw: "새 메시지네요!")
    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(ws, "c1", {"app_name": "A", "content": "x", "tts": False},
                                                         conn_key="c1:k"))
    assert ws.sent == [{"op": "notification_result", "should_speak": True, "llm_response": "새 메시지네요!",
                        "reason": "[A] 알림 감지 반응", "emotion": "Neutral",
                        "audio_filename": None, "audio_url": None}]
    assert env.tts == [] and len(env.logged) == 1



def test_timer_expiry_prompt_says_the_time_is_already_up():
    """타이머 만료 알림(PC·안경 모두 app_name "타이머") — 괄호 속 길이·시각은 예약했던 값이고 이미 끝났다는 것을 프롬프트가 못 박는다
    (묶음 S12: "(40초)"를 "40초 남았어요"로 읽은 실측). 다른 앱 알림 프롬프트는 그대로다."""
    timer = notification_handler.notification_prompt("타이머", "'타이머' 시간이 됐어요 (40초 타이머)")
    assert "'타이머' 시간이 됐어요 (40초 타이머)" in timer
    assert "이미" in timer and "남은 시간이 아니" in timer and "끝났" in timer
    other = notification_handler.notification_prompt("KakaoTalk", "회의 10분 전")
    assert "남은 시간이 아니" not in other
    assert other == notification_handler.notification_prompt("KakaoTalk", "회의 10분 전")
