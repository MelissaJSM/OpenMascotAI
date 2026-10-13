# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_hb_state_activity.py
# /hb/state의 대화·합성 진행 표시(보고서 F18) — 관리 패널의 참조 음성 미리듣기가 대화 중이면 409로 거절하려고 읽는다.
# turn_active: 채팅 턴이 큐에 있거나 처리 중(Core/server/turn_activity), tts_busy: 메인 서버가 지금 합성 중(tts_lock).
# 추가 필드라 기존 소비자(감독자 상태 폴링·관리 패널 실행 정보)는 그대로다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json

import Core.server.app as app_mod
from Core.server import turn_activity
from Core.speech import tts_client


def _hb(monkeypatch):
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", True)
    resp = asyncio.run(app_mod.hb_state())
    assert resp.status_code == 200
    return json.loads(resp.body)


def test_idle_server_reports_no_activity(monkeypatch):
    body = _hb(monkeypatch)
    assert body["turn_active"] is False and body["tts_busy"] is False
    assert body["ok"] is True and "active_count" in body and "observe_guard" in body      # 기존 필드 그대로


def test_queued_chat_turn_is_reported(monkeypatch):
    turn_activity.begin()
    try:
        assert _hb(monkeypatch)["turn_active"] is True
    finally:
        turn_activity.end()
    assert _hb(monkeypatch)["turn_active"] is False


def test_running_synthesis_is_reported(monkeypatch):
    with tts_client.tts_lock:
        assert _hb(monkeypatch)["tts_busy"] is True
    assert _hb(monkeypatch)["tts_busy"] is False


def test_warming_up_answer_is_unchanged(monkeypatch):
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", False)
    resp = asyncio.run(app_mod.hb_state())
    assert resp.status_code == 503 and json.loads(resp.body) == {"ok": False}


class _WS:
    """등록부 테스트용 가짜 소켓 — client.host만 본다."""

    def __init__(self, host):
        import types
        self.client = types.SimpleNamespace(host=host, port=1)

    async def accept(self):
        pass

    async def send_json(self, obj):
        pass

    async def close(self, code=1000):
        pass


def test_connected_clients_are_listed(monkeypatch):
    """스펙 2026-10-13 §6 — clients 목록(이름·종류·주소·접속 시간)이 active_count 옆에 덧붙는다. 기존 필드는 그대로."""
    m = app_mod.manager
    asyncio.run(m.connect(_WS("192.168.0.12"), "hb-c1", name="SER8", kind="pc"))
    try:
        body = _hb(monkeypatch)
        (c,) = [x for x in body["clients"] if x["client_id"] == "hb-c1"]
        assert c["name"] == "SER8" and c["kind"] == "pc" and c["host"] == "192.168.0.12" and c["local"] is False
        assert isinstance(c["age_sec"], int) and body["active_count"] >= 1
    finally:
        m.disconnect("hb-c1")
    assert not any(x["client_id"] == "hb-c1" for x in _hb(monkeypatch)["clients"])
