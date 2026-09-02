# tests/server/test_speaker_endpoints.py
# POST /asr 화자 판정 순서 · GET /asr/status 화자 필드 · /asr/speaker/{enroll,calibrate} · DELETE /asr/speaker.
# TestClient(app)를 with 없이 써서 lifespan을 건너뛴다(test_asr_endpoint.py와 같은 이유).
# 임베딩은 대역: WAV의 주파수(freq)로 벡터를 결정해 "같은 목소리/다른 목소리"를 흉내낸다.
import numpy as np
import pytest
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.ai import speaker
from Core.server import speaker_store
from Core.server.app import app
from wavgen import make_wav


@pytest.fixture()
def client():
    return TestClient(app)


@pytest.fixture(autouse=True)
def _env(monkeypatch):
    speaker_store.invalidate()
    speaker.reset_for_tests()
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: "language Korean<asr_text>안녕하세요")
    monkeypatch.setattr(speaker, "is_ready", lambda: True)
    yield
    speaker_store.invalidate()


def fake_embed(samples, max_seconds=10.0):
    """대역 임베딩 — 지배 주파수를 빈으로 삼는 원-핫(정규화). 220Hz=주인, 440Hz=타인."""
    spec = np.abs(np.fft.rfft(np.asarray(samples, dtype=np.float32)[: 16000]))
    bin_hz = int(np.argmax(spec[1:]) + 1)
    v = np.zeros(4, dtype=np.float32)
    v[0 if bin_hz < 330 else 1] = 1.0
    return v


def enroll_owner(monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    profile = speaker.build_profile([fake_embed(speaker.decode_wav(make_wav(3.0, freq=220)))] * 5,
                                    server_config.SPEAKER.MODEL_FILE)
    assert speaker_store.save(profile)


def post_asr(client, wav, threshold=None):
    data = {"speaker_threshold": str(threshold)} if threshold is not None else None
    return client.post("/asr", files={"file": ("u.wav", wav, "audio/wav")}, data=data).json()


# ── /asr 판정 순서 ────────────────────────────────────────────────────────────
def test_asr_without_enrollment_unchanged(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    assert post_asr(client, make_wav(2.0, freq=440), 0.55) == {"ok": True, "code": "ok", "text": "안녕하세요"}


def test_asr_enrolled_but_no_threshold_field_skips_judge(client, monkeypatch):
    enroll_owner(monkeypatch)
    assert post_asr(client, make_wav(2.0, freq=440)) == {"ok": True, "code": "ok", "text": "안녕하세요"}


def test_asr_owner_passes_with_similarity(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = post_asr(client, make_wav(2.0, freq=220), 0.55)
    assert out["code"] == "ok" and out["text"] == "안녕하세요"
    assert out["similarity"] == pytest.approx(1.0)


def test_asr_other_rejected_before_transcribe(client, monkeypatch):
    enroll_owner(monkeypatch)
    def boom(b): raise AssertionError("거부된 발화는 전사하면 안 된다")
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", boom)
    out = post_asr(client, make_wav(2.0, freq=440), 0.55)
    assert out == {"ok": False, "code": "not_owner", "similarity": pytest.approx(0.0)}


def test_asr_bad_format_rejected(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = post_asr(client, make_wav(2.0, rate=44100), 0.55)
    assert out == {"ok": False, "code": "bad_format"}


def test_asr_model_failure_is_closed(client, monkeypatch):
    enroll_owner(monkeypatch)
    def boom(s, max_seconds=10.0): raise speaker.SpeakerModelError("no model")
    monkeypatch.setattr(speaker, "embed", boom)
    assert post_asr(client, make_wav(2.0, freq=220), 0.55) == {"ok": False, "code": "speaker_error"}


def test_asr_disabled_wins_over_judge(client, monkeypatch):
    enroll_owner(monkeypatch)
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", False)
    assert post_asr(client, make_wav(2.0, freq=440), 0.55) == {"ok": False, "code": "disabled"}


# ── /asr/status ───────────────────────────────────────────────────────────────
def test_status_fields(client, monkeypatch):
    s = client.get("/asr/status").json()
    assert s == {"enabled": True, "ready": True,
                 "speaker_enrolled": False, "speaker_stale": False, "speaker_ready": True}
    enroll_owner(monkeypatch)
    assert client.get("/asr/status").json()["speaker_enrolled"] is True
