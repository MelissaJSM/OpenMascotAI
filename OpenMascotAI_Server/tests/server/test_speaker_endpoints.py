# tests/server/test_speaker_endpoints.py
# POST /asr 화자 판정 순서 · GET /asr/status 화자 필드 · /asr/speaker/{enroll,calibrate} · DELETE /asr/speaker.
# TestClient(app)를 with 없이 써서 lifespan을 건너뛴다(test_asr_endpoint.py와 같은 이유).
# 임베딩은 대역: WAV의 주파수(freq)로 벡터를 결정해 "같은 목소리/다른 목소리"를 흉내낸다.
import io
import wave

import numpy as np
import pytest
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.speech import speaker
from Core.speech import speaker_store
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


def make_padded_wav(lead=0.6, voiced=1.0, tail=0.5, freq=220.0) -> bytes:
    """VAD가 붙이는 앞 프리롤·뒤 무음을 흉내낸 WAV(16kHz 모노 16bit)."""
    sr = 16000
    tone = np.sin(2 * np.pi * freq * np.arange(int(voiced * sr)) / sr) * 0.3
    pcm = np.concatenate([np.zeros(int(lead * sr)), tone, np.zeros(int(tail * sr))])
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((pcm * 32767).astype("<i2").tobytes())
    return buf.getvalue()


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


# ── 등록/보정/삭제 ───────────────────────────────────────────────────────────
def post_enroll(client, wavs):
    return client.post("/asr/speaker/enroll",
                       files=[("files", (f"s{i}.wav", w, "audio/wav")) for i, w in enumerate(wavs)]).json()


def test_enroll_count_guard(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = post_enroll(client, [make_wav(3.0, freq=220)] * 4)
    assert out == {"ok": False, "code": "count", "expected": 5, "received": 4}


def test_enroll_too_short_and_bad_format_report_index(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    wavs = [make_wav(3.0, freq=220)] * 5
    wavs[2] = make_wav(1.0, freq=220)
    assert post_enroll(client, wavs) == {"ok": False, "code": "too_short", "index": 2}
    wavs[2] = make_wav(3.0, rate=44100)
    assert post_enroll(client, wavs) == {"ok": False, "code": "bad_format", "index": 2}


def test_enroll_inconsistent_reports_index(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    wavs = [make_wav(3.0, freq=220)] * 5
    wavs[3] = make_wav(3.0, freq=440)
    assert post_enroll(client, wavs) == {"ok": False, "code": "inconsistent", "index": 3}
    assert speaker_store.get() == {}


def test_enroll_ok_persists_and_suggests(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = post_enroll(client, [make_wav(3.0, freq=220)] * 5)
    assert out["ok"] is True and out["code"] == "ok" and out["sample_count"] == 5
    assert out["self_similarity"]["min"] == pytest.approx(1.0)
    assert out["suggested_threshold"] == 0.80          # LOO 유사도 1.0 - 0.05 → 상한 클램프
    assert client.get("/asr/status").json()["speaker_enrolled"] is True
    assert speaker_store.get()["model"] == server_config.SPEAKER.MODEL_FILE


def test_enroll_model_failure(client, monkeypatch):
    def boom(s, max_seconds=10.0): raise speaker.SpeakerModelError("no model")
    monkeypatch.setattr(speaker, "embed", boom)
    assert post_enroll(client, [make_wav(3.0, freq=220)] * 5) == {"ok": False, "code": "speaker_error"}


def test_calibrate_requires_enrollment(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = client.post("/asr/speaker/calibrate", files={"file": ("c.wav", make_wav(5.0, freq=220), "audio/wav")}).json()
    assert out == {"ok": False, "code": "not_enrolled"}


def test_calibrate_ok(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = client.post("/asr/speaker/calibrate", files={"file": ("c.wav", make_wav(5.0, freq=220), "audio/wav")}).json()
    assert out["ok"] is True and out["code"] == "ok"
    assert out["similarity"] == pytest.approx(1.0)
    assert out["suggested_threshold"] == 0.80
    short = client.post("/asr/speaker/calibrate", files={"file": ("c.wav", make_wav(1.0, freq=220), "audio/wav")}).json()
    assert short == {"ok": False, "code": "too_short"}


def test_delete_clears(client, monkeypatch):
    enroll_owner(monkeypatch)
    assert client.delete("/asr/speaker").json() == {"ok": True}
    assert client.get("/asr/status").json()["speaker_enrolled"] is False


def test_delete_failure_returns_error(client, monkeypatch):
    enroll_owner(monkeypatch)
    monkeypatch.setattr(speaker_store, "clear", lambda: False)
    assert client.delete("/asr/speaker").json() == {"ok": False, "code": "error"}


# ── 품질 리뷰 보강: 임계값 클램프·차원 불일치·enroll 0개·not_ready 우선순위 ──────
@pytest.mark.parametrize("bad_threshold", [float("nan"), -1, 0.0])
def test_asr_threshold_clamped_against_bad_values(client, monkeypatch, bad_threshold):
    """클라가 0.0·NaN·음수를 보내도 서버가 범위를 강제해 조용히 게이트가 열리지 않아야 한다."""
    enroll_owner(monkeypatch)
    out = post_asr(client, make_wav(2.0, freq=440), bad_threshold)
    assert out["code"] == "not_owner"


def test_asr_profile_dimension_mismatch_is_speaker_error(client, monkeypatch):
    """등록 당시와 다른 차원의 임베딩(모델 교체 등)이 비교되면 500 대신 speaker_error로 닫혀야 한다."""
    monkeypatch.setattr(speaker, "embed", fake_embed)
    profile = speaker.build_profile([np.array([1.0, 0.0], dtype=np.float32)], server_config.SPEAKER.MODEL_FILE)
    assert speaker_store.save(profile)
    out = post_asr(client, make_wav(2.0, freq=440), 0.55)
    assert out == {"ok": False, "code": "speaker_error"}


def test_enroll_zero_files_reports_count(client, monkeypatch):
    monkeypatch.setattr(speaker, "embed", fake_embed)
    out = client.post("/asr/speaker/enroll", data={}).json()
    assert out == {"ok": False, "code": "count", "expected": 5, "received": 0}


def test_calibrate_bad_format(client, monkeypatch):
    enroll_owner(monkeypatch)
    out = client.post("/asr/speaker/calibrate",
                      files={"file": ("c.wav", make_wav(3.0, rate=44100), "audio/wav")}).json()
    assert out == {"ok": False, "code": "bad_format"}


# ── 참조 집합 채점(짧은 발화 대응) ────────────────────────────────────────────
def test_enroll_stores_window_references_in_profile(client, monkeypatch):
    """프로필에 전체 임베딩 + 2초 창 임베딩이 참조로 저장돼야 짧은 발화를 창 참조로 채점할 수 있다."""
    monkeypatch.setattr(speaker, "embed", fake_embed)
    assert post_enroll(client, [make_wav(3.0, freq=220)] * 5)["ok"] is True
    profile = speaker_store.get()
    assert len(profile["samples"]) == 5
    assert len(profile["refs"]) == 5 + 5 * 2           # 3초 샘플당 2초 창 2개
    assert all(len(r) == 4 for r in profile["refs"])


def test_asr_judges_with_legacy_profile_without_refs(client, monkeypatch):
    """refs가 없는 구 프로필(이전 버전 등록)도 평균 임베딩으로 판정돼야 한다 — 재등록 강요 금지."""
    monkeypatch.setattr(speaker, "embed", fake_embed)
    profile = speaker.build_profile([fake_embed(speaker.decode_wav(make_wav(3.0, freq=220)))] * 5,
                                    server_config.SPEAKER.MODEL_FILE)
    profile.pop("refs")
    assert speaker_store.save(profile)
    assert post_asr(client, make_wav(2.0, freq=220), 0.55)["similarity"] == pytest.approx(1.0)
    assert post_asr(client, make_wav(2.0, freq=440), 0.55)["code"] == "not_owner"


def test_asr_trims_silence_before_embedding(client, monkeypatch):
    """앞뒤 무음이 붙은 짧은 발화도 판정에 쓰이는 오디오는 발화 구간만이어야 한다."""
    enroll_owner(monkeypatch)
    seen = {}
    def spy(samples, max_seconds=10.0):
        seen["n"] = len(samples); return fake_embed(samples, max_seconds)
    monkeypatch.setattr(speaker, "embed", spy)
    out = post_asr(client, make_padded_wav(lead=0.6, voiced=1.0, tail=0.5, freq=220), 0.55)
    assert out["code"] == "ok"
    assert seen["n"] == pytest.approx(16000 + 3200, abs=400)   # 발화 1초 + 양끝 0.1초


def test_asr_not_ready_wins_over_speaker_judge(client, monkeypatch):
    """not_ready는 화자 판정보다 먼저 결정돼야 한다 — 판정을 위해 embed가 호출되면 안 된다."""
    enroll_owner(monkeypatch)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: False)
    def boom(s, max_seconds=10.0): raise AssertionError("not_ready면 화자 판정 전에 끝나야 한다")
    monkeypatch.setattr(speaker, "embed", boom)
    out = post_asr(client, make_wav(2.0, freq=440), 0.55)
    assert out == {"ok": False, "code": "not_ready"}
