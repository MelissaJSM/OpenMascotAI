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
import Core.speech.audio_store as audio_store
from Core.observe import notification as notification_handler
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
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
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

    monkeypatch.setattr(notification_handler, "stream_plain_response", fake_stream)
    monkeypatch.setattr(notification_handler, "generate_llm_response",
                        lambda **kw: pytest.fail("streaming path must not call generate_llm_response"))
    logged = []
    logged_ws = []

    async def fake_log(*a, **k):
        logged.append(a)
        logged_ws.append(k.get("ws"))

    monkeypatch.setattr(notification_handler, "record_log", fake_log)
    yield SimpleNamespace(pieces=pieces, logged=logged, logged_ws=logged_ws, seen=seen, tmp=tmp_path)
    bg_sessions.cancel(CONN)


def _run(ws, data, during=None):
    async def go():
        task = asyncio.create_task(notification_handler.handle_notification(ws, "c1", data, conn_key=CONN))
        if during:
            await during()
        await task
    asyncio.run(go())


def test_clean_notification_strips_quotes_and_name_prefix():
    assert notification_handler._clean_notification('"Lucia: 안녕"') == "안녕"
    assert notification_handler._clean_notification("") == ""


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
    assert env.logged == [(notification_handler.memory.BACKGROUND_EVENT_USER, "새 메시지네요! 확인해 보세요.", "happy")]
    assert env.logged_ws == [ws]        # log_added 푸시용 연결 전달(2026-09-11)
    assert env.seen["id_slot"] == notification_handler.SLOT_MISC
    assert env.seen["max_response_tokens"] == server_config.LLM.NOTIFY_MAX_TOKENS
    assert "KakaoTalk" in env.seen["messages"][-1]["content"]


def test_image_attached_and_cleaned(env):
    img = env.tmp / "n1.jpg"
    img.write_bytes(b"jpg")
    env.pieces.extend(["사진 봤어요."])
    _run(FakeWebSocket(), {"app_name": "A", "content": "", "image_id": "n1.jpg"})
    assert env.seen["image_paths"] == [str(img)]
    assert not os.path.exists(img)


@pytest.mark.parametrize("make_id", [
    lambda p: str(p),                                   # 절대 경로
    lambda p: os.path.join("..", p.parent.name, p.name),  # 상위 폴더를 거치는 경로
    lambda p: f"{p.parent.name}/{p.name}",              # 구분자가 든 값
], ids=["absolute", "parent", "separator"])
def test_image_id_with_path_parts_is_not_read_or_deleted(env, tmp_path_factory, make_id):
    """임시 폴더 안의 파일 이름이 아니면 이미지 없이 진행한다 — 폴더 밖 파일은 LLM에 싣지도, 지우지도 않는다."""
    outside = tmp_path_factory.mktemp("outside") / "keep.jpg"
    outside.write_bytes(b"jpg")
    env.pieces.extend(["알림이에요."])
    _run(FakeWebSocket(), {"app_name": "A", "content": "새 메시지", "image_id": make_id(outside)})
    assert env.seen["image_paths"] == []
    assert outside.exists()


def test_unusable_image_without_content_does_nothing(env):
    """쓸 수 없는 이미지만 왔고 내용이 비면 이미지·내용 둘 다 없는 알림과 같다 — 아무것도 하지 않는다."""
    ws = FakeWebSocket()
    _run(ws, {"app_name": "A", "content": "", "image_id": 42})
    _run(ws, {"app_name": "A", "content": "", "image_id": "nope.jpg"})
    assert ws.sent == [] and "messages" not in env.seen


def test_persona_only_in_system_message(env, monkeypatch):
    """스트리밍 경로도 페르소나는 system에만 — user 프롬프트에 또 붙지 않는다(보고서 P5)."""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "PERSONA-MARK 루시아 설정")
    env.pieces.extend(["알림 왔어요."])
    _run(FakeWebSocket(), {"app_name": "KakaoTalk", "content": "회의 10분 전"})
    system, user = env.seen["messages"][0], env.seen["messages"][-1]
    assert system["role"] == "system" and "PERSONA-MARK" in system["content"]
    assert user["role"] == "user" and "PERSONA-MARK" not in user["content"]
    assert "KakaoTalk" in user["content"]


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
