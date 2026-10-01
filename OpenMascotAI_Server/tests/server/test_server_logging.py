# ──────────────────────────────────────────────────────────────────────────────
# tests/test_server_logging.py
# 서버 직접 로그 기록 테스트 — chat/observe/notification 응답 시점에
# 서버가 logs 테이블에 기록한다 (기존 Unity 클라이언트의 INSERT/UPDATE 이관).
# 실DB(tmp_path SQLite)로 왕복 검증. 기록 실패는 응답 전송을 막지 않아야 한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import sqlite3
from types import SimpleNamespace

import pytest
from PIL import Image

import Core.server.handlers.chat as chat_handler
from Core.server.connection import client_states
from Core.observe import handler as observe_handler
from Core.observe import notification as notification_handler
import Core.runtime.server_config as server_config
import Core.speech.audio_store as audio_store
from Core.db.sql import DatabaseManager


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def db_env(tmp_path, monkeypatch):
    """테스트 전용 SQLite 파일 DB. 스키마를 미리 보장해 '기록 0건' 검증도 가능하게 한다."""
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    db = DatabaseManager()
    assert db.connect() is True
    db.close()


def _fetch_logs():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT * FROM logs ORDER BY id")]
    finally:
        conn.close()


@pytest.fixture
def chat_env(db_env, monkeypatch):
    """LLM/TTS/컨텍스트 대역 — handle_chat이 chat_result까지 도달하게 한다."""
    # 대역은 예전 순수 대화 경로(generate_llm_response)다 — 일반 채팅 웹 도구 루프(기본 켜짐)를 꺼 둔다
    # (스펙 2026-09-02 §2-1: '웹 검색 사용'(DB chat_web_tools)이 꺼지면 예전 경로).
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False, raising=False)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(chat_handler.analyzer, "analyze_emotion", lambda text: "Joy")
    monkeypatch.setattr(chat_handler.memory, "fetch_chat_context",
                        lambda db, tokenizer, ctx, **kw: ([], ""))
    monkeypatch.setattr(chat_handler.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat_handler, "generate_llm_response",
                        lambda **kw: "안녕하세요, 반가워요!")


# ── chat ─────────────────────────────────────────────────────────

def test_chat_result_writes_log(chat_env):
    ws = FakeWebSocket()
    asyncio.run(chat_handler.handle_chat(ws, {"text": "오늘 날씨 어때?", "user_name": "u"}))

    assert any(m.get("op") == "chat_result" for m in ws.sent)
    rows = _fetch_logs()
    assert len(rows) == 1
    row = rows[0]
    assert row["user"] == "오늘 날씨 어때?"
    assert row["assistant"] == "안녕하세요, 반가워요!"
    assert row["emotion"] == "Joy"
    assert row["userTime"] and row["assistantTime"]


def test_chat_uses_client_user_time_when_present(chat_env):
    ws = FakeWebSocket()
    asyncio.run(chat_handler.handle_chat(
        ws, {"text": "안녕", "user_time": "2026-01-02 03:04:05"}))

    rows = _fetch_logs()
    assert len(rows) == 1
    assert rows[0]["userTime"] == "2026-01-02 03:04:05"


def test_log_write_failure_does_not_block_reply(chat_env, monkeypatch):
    def boom(self, *args, **kwargs):
        raise RuntimeError("DB 죽음")

    monkeypatch.setattr(chat_handler.DatabaseManager, "insert_log", boom)

    ws = FakeWebSocket()
    asyncio.run(chat_handler.handle_chat(ws, {"text": "기록 실패 테스트"}))

    # chat_result는 정상 수신, error op는 없어야 한다
    assert any(m.get("op") == "chat_result" for m in ws.sent)
    assert not any(m.get("op") == "error" for m in ws.sent)


# ── observe / notification ──────────────────────────────────────

@pytest.fixture
def observe_env(db_env, tmp_path, monkeypatch):
    img_dir = tmp_path / "img"
    img_dir.mkdir()
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(img_dir))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(observe_handler, "analyze_emotion", lambda text: "Neutral")
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10, raising=False)
    # 단발 경로 고정 — 발화 스트리밍(STREAM_CHAT)은 test_ws_observe_stream.py가 본다
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    client_states.clear()

    img_path = img_dir / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    yield SimpleNamespace(image_id="frame.jpg", image_path=str(img_path))
    client_states.clear()


def test_observe_speak_writes_background_event(observe_env, monkeypatch):
    OBSERVE = observe_handler.InputTypeValue.OBSERVE

    def fake_llm(**kw):
        if kw["inputType"] == OBSERVE:
            return json.dumps({"evidence": "e", "app": "Code", "activity": "coding", "subject": "x",
                               "confidence": "high", "same_as_previous": False})
        return "그 코드 재밌어 보여요!"          # 발화는 평문(스펙 2026-09-10 §3-6)
    monkeypatch.setattr(observe_handler, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(observe_handler.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert ws.sent[0]["op"] == "observe_result"
    rows = _fetch_logs()
    assert len(rows) == 1
    assert rows[0]["user"] == "System:BackgroundEvent"
    assert rows[0]["assistant"] == "그 코드 재밌어 보여요!"
    assert rows[0]["emotion"] == "Neutral"


def test_observe_silent_writes_nothing(observe_env, monkeypatch):
    OBSERVE = observe_handler.InputTypeValue.OBSERVE

    def fake_llm(**kw):
        if kw["inputType"] == OBSERVE:
            return json.dumps({"evidence": "e", "app": "Code", "activity": "coding", "subject": "x",
                               "confidence": "high", "same_as_previous": False})
        return "<pass>"                       # 침묵 센티널(스펙 2026-09-10 §3-6)
    monkeypatch.setattr(observe_handler, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(observe_handler.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert _fetch_logs() == []


def test_notification_writes_background_event(db_env, monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    # 단발 경로 고정 — 알림 스트리밍(STREAM_CHAT)은 test_ws_notification_stream.py가 본다
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(notification_handler, "analyze_emotion", lambda text: "Surprise")
    monkeypatch.setattr(notification_handler, "generate_llm_response",
                        lambda **kw: "새 메시지가 왔네요!")

    ws = FakeWebSocket()
    asyncio.run(notification_handler.handle_notification(
        ws, "c1", {"app_name": "KakaoTalk", "content": "새 메시지"}))

    assert ws.sent[0]["op"] == "notification_result"
    rows = _fetch_logs()
    assert len(rows) == 1
    assert rows[0]["user"] == "System:BackgroundEvent"
    assert rows[0]["assistant"] == "새 메시지가 왔네요!"
    assert rows[0]["emotion"] == "Surprise"


# ── record_log: 자비스 턴의 도구 왕복 JSON(스펙 2026-09-24 jarvis-history-replay §3) ────────

def test_record_log_stores_tool_turn_column(db_env):
    from Core.server.handlers import common
    turn = '{"v": 1, "messages": [], "final": "켰어요"}'
    asyncio.run(common.record_log("메모장 켜줘", "켰어요!", "joy", tool_turn=turn))
    asyncio.run(common.record_log("안녕", "반가워요", "joy"))
    rows = _fetch_logs()
    assert [r["toolTurn"] for r in rows] == [turn, None]
