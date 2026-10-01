# ──────────────────────────────────────────────────────────────────────────────
# tests/test_db_isolation.py
# 테스트 스위트가 실제 사용자 DB(data/lucia.db)를 절대 건드리지 않는지 검증.
# 배경: 서버가 observe/chat 응답 시점에 logs 테이블을 직접 기록하게 된 뒤,
# DB_PATH를 격리하지 않은 핸들러 테스트가 매 실행마다 가짜 LLM 문장
# ("안녕!", "오, 그 코드 재밌어 보여요!")을 실 DB에 남겼다 (2026-08-13~21, 60행).
# conftest의 autouse 픽스처가 모든 테스트의 DB_PATH를 tmp로 돌려야 한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import os
import sqlite3
from types import SimpleNamespace

from PIL import Image

from Core.server.connection import client_states
from Core.observe import handler as observe_handler
import Core.runtime.server_config as server_config
import Core.speech.audio_store as audio_store


def test_db_path_is_redirected_away_from_real_db(real_db_path):
    """아무 픽스처도 요청하지 않은 테스트조차 실 DB 경로를 보면 안 된다."""
    assert os.path.abspath(server_config.DB_PATH) != real_db_path
    assert not os.path.exists(server_config.DB_PATH)  # 아직 아무도 안 만든 빈 tmp 경로


def test_handler_log_lands_in_isolated_db(tmp_path, monkeypatch, real_db_path):
    """핸들러가 남기는 대화 로그는 격리된 tmp DB로 가야 한다 (실 DB 오염 회귀 방지)."""
    img_dir = tmp_path / "img"
    img_dir.mkdir()
    img_path = img_dir / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(img_dir))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)   # 단발 경로 고정
    monkeypatch.setattr(observe_handler, "analyze_emotion", lambda text: "Neutral")
    OBSERVE = observe_handler.InputTypeValue.OBSERVE

    def fake_llm(**kw):
        if kw["inputType"] == OBSERVE:
            return json.dumps({"evidence": "e", "app": "Code", "activity": "coding", "subject": "x",
                               "confidence": "high", "same_as_previous": False})
        return "격리 DB 확인용 발화"          # 발화는 평문(스펙 2026-09-10 §3-6)
    monkeypatch.setattr(observe_handler, "generate_llm_response", fake_llm)
    client_states.clear()

    class FakeWebSocket:
        def __init__(self): self.sent = []
        async def send_json(self, obj): self.sent.append(obj)
    ws = FakeWebSocket()
    ws.url = SimpleNamespace(hostname="localhost")
    try:
        asyncio.run(observe_handler.handle_observe(ws, "c1", {"image_id": "frame.jpg"}))
    finally:
        client_states.clear()

    assert ws.sent and ws.sent[0]["op"] == "observe_result"
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        rows = conn.execute("SELECT assistant FROM logs").fetchall()
    finally:
        conn.close()
    assert rows == [("격리 DB 확인용 발화",)]
    assert os.path.abspath(server_config.DB_PATH) != real_db_path
