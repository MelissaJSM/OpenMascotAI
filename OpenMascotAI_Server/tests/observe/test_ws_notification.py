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
