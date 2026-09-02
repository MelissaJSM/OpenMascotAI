# ──────────────────────────────────────────────────────────────────────────────
# Core/server/app.py의 POST /asr, GET /asr/status 커버.
# app은 전역 인스턴스이고 lifespan이 DB 연결·워밍업 스레드까지 돌린다 —
# TestClient(app)를 `with` 없이 쓰면 lifespan(startup/shutdown)이 전혀 실행되지
# 않는다는 ASGI 동작을 이용해 그 부담을 회피한다. /asr, /asr/status는
# SERVER_IS_READY 플래그를 보지 않으므로 lifespan 미실행이어도 정상 동작한다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.server.app import app


@pytest.fixture()
def client():
    return TestClient(app)


def _post_wav(client, data=b"RIFFfakewav"):
    return client.post("/asr", files={"file": ("u.wav", data, "audio/wav")})


def test_asr_disabled(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    r = _post_wav(client)
    assert r.status_code == 200
    assert r.json() == {"ok": False, "code": "disabled"}


def test_asr_not_ready(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: False)
    assert _post_wav(client).json() == {"ok": False, "code": "not_ready"}


def test_asr_non_korean(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: "language Japanese<asr_text>こんにちは")
    out = _post_wav(client).json()
    assert out == {"ok": False, "code": "non_korean", "language": "Japanese"}


def test_asr_silent(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", lambda b: "")
    assert _post_wav(client).json() == {"ok": True, "code": "silent"}


def test_asr_ok(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: "language Korean<asr_text>안녕하세요")
    assert _post_wav(client).json() == {"ok": True, "code": "ok", "text": "안녕하세요"}


def test_asr_transcribe_error(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    def boom(b): raise RuntimeError("down")
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", boom)
    assert _post_wav(client).json() == {"ok": False, "code": "error"}


def test_asr_status(client, monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    out = client.get("/asr/status").json()
    assert out["enabled"] is True and out["ready"] is True
    assert set(out) >= {"speaker_enrolled", "speaker_stale", "speaker_ready"}


def test_asr_status_disabled_skips_is_ready(client, monkeypatch):
    """비활성 상태면 is_ready()를 아예 호출하지 않아야 한다(불필요한 헬스체크 방지)."""
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    def boom():
        raise AssertionError("ASR_ENABLED=False일 때 is_ready가 호출되면 안 된다")
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", boom)
    out = client.get("/asr/status").json()
    assert out["enabled"] is False and out["ready"] is False
