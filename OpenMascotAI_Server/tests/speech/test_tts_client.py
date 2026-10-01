import os
import wave

import Core.speech.tts_client as tts_client
from Core.runtime.server_config import TTS, TTS_EMOTION_KEYS


def test_payload_contains_only_supported_fields(monkeypatch):
    """ONNX TTS 서버가 무시하는 샘플링/배치 파라미터는 더 이상 보내지 않는다."""
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    def fake_post(url, json=None, timeout=None, headers=None):
        captured["url"] = url
        captured["payload"] = json
        return FakeResponse()

    monkeypatch.setattr(tts_client.requests, "post", fake_post)
    monkeypatch.setattr(TTS, "TTS_LANGUAGE", "ko")
    monkeypatch.setattr(TTS, "TEXT_SPLIT_METHOD", "cut5")

    result = tts_client.text_to_speech("안녕하세요", "happy")

    assert result == b"RIFFfake"
    payload = captured["payload"]
    assert set(payload.keys()) == {
        "text", "text_lang", "ref_audio_path", "prompt_text", "prompt_lang",
        "text_split_method", "streaming_mode", "media_type",
    }
    assert payload["text_lang"] == "ko"
    assert payload["text_split_method"] == "cut5"
    assert payload["media_type"] == "wav"


def test_unknown_emotion_falls_back_to_neutral_reference(monkeypatch):
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    monkeypatch.setattr(
        tts_client.requests, "post",
        lambda url, json=None, timeout=None, headers=None: captured.update(payload=json) or FakeResponse(),
    )

    tts_client.text_to_speech("문장", "모르는감정")
    assert "neutral.wav" in captured["payload"]["ref_audio_path"]


# ── 참조 음성 결정 (resolve_ref_audio, 2026-08-20) ───────────────────────────

def _make_wav(path, seconds=1.0, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"\x00\x00" * int(rate * seconds))
    return str(path)


def _fake_defaults(tmp_path, *, with_neutral=True, with_happy=True):
    """DEFAULT_REF_AUDIO 대역 — 실제 Lib/GptSoVits/Emotions 파일에 의존하지 않는다."""
    d = {}
    for key in ("neutral", "happy", "sad", "angry", "surprise"):
        p = tmp_path / f"{key}.wav"
        if (key == "neutral" and with_neutral) or (key == "happy" and with_happy) or key not in ("neutral", "happy"):
            _make_wav(p)
        d[key] = {"path": str(p), "text": f"{key}-default", "lang": "ja"}
    return d


def test_resolve_prefers_override_when_file_exists(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    custom = _make_wav(tmp_path / "my_happy.wav")
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES",
                        {"happy": {"path": custom, "text": "내 목소리", "lang": "ko"}})
    ref = tts_client.resolve_ref_audio("happy")
    assert ref == {"path": custom, "text": "내 목소리", "lang": "ko", "is_default": False}


def test_resolve_falls_back_to_same_emotion_default_when_override_missing(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES",
                        {"happy": {"path": str(tmp_path / "gone.wav"), "text": "x", "lang": "ko"}})
    ref = tts_client.resolve_ref_audio("happy")
    assert ref["path"] == str(tmp_path / "happy.wav")
    assert ref["text"] == "happy-default" and ref["lang"] == "ja" and ref["is_default"] is True


def test_resolve_falls_back_to_neutral_when_own_default_missing(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path, with_happy=False))
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES", {})
    ref = tts_client.resolve_ref_audio("happy")
    assert ref["path"] == str(tmp_path / "neutral.wav") and ref["is_default"] is True


def test_resolve_normalizes_korean_and_unknown_emotions(tmp_path, monkeypatch):
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES", {})
    assert tts_client.normalize_emotion("기쁨") == "happy"
    assert tts_client.normalize_emotion("HAPPY") == "happy"
    assert tts_client.normalize_emotion("모르는감정") == "neutral"
    assert tts_client.normalize_emotion(None) == "neutral"
    assert tts_client.resolve_ref_audio("슬픔")["path"] == str(tmp_path / "sad.wav")


def test_default_ref_audio_returns_absolute_paths_for_all_emotions():
    for key in TTS_EMOTION_KEYS:
        d = tts_client.default_ref_audio(key)
        assert os.path.isabs(d["path"]) and d["path"].endswith(f"{key}.wav")
        assert d["text"] and d["lang"] == "ja"
    assert set(tts_client.EMOTION_LABELS) == set(TTS_EMOTION_KEYS)


def test_payload_uses_override_reference(tmp_path, monkeypatch):
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    monkeypatch.setattr(tts_client.requests, "post",
                        lambda url, json=None, timeout=None, headers=None: captured.update(payload=json) or FakeResponse())
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    custom = _make_wav(tmp_path / "angry_custom.wav")
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES",
                        {"angry": {"path": custom, "text": "화났어", "lang": "ko"}})

    tts_client.text_to_speech("문장", "분노")
    p = captured["payload"]
    assert p["ref_audio_path"] == custom and p["prompt_text"] == "화났어" and p["prompt_lang"] == "ko"


def test_missing_override_warning_prints_once_per_path(tmp_path, monkeypatch, capsys):
    """사라진 사용자 지정 파일 경고는 (감정, 경로)당 1회 — 발화마다 반복하지 않는다."""
    monkeypatch.setattr(tts_client, "DEFAULT_REF_AUDIO", _fake_defaults(tmp_path))
    monkeypatch.setattr(tts_client, "_warned_missing_override", set())
    gone = str(tmp_path / "gone.wav")
    monkeypatch.setattr(TTS, "REF_AUDIO_OVERRIDES", {"happy": {"path": gone, "text": "x", "lang": "ko"}})
    tts_client.resolve_ref_audio("happy")
    tts_client.resolve_ref_audio("happy")
    out = capsys.readouterr().out
    assert out.count("사용자 지정 참조 오디오를 찾을 수 없습니다") == 1


# ── TTS 서버 키(보안 부록 S9) — 감독자가 TTS_API_KEY env로 넘긴 키를 Authorization: Bearer로 보낸다 ─────

class _WavResponse:
    status_code = 200
    headers = {"Content-Type": "audio/wav"}
    content = b"RIFFfake"


def test_text_to_speech_sends_the_launch_key(monkeypatch):
    seen = {}
    monkeypatch.setenv("TTS_API_KEY", "tts-key-1")
    monkeypatch.setattr(tts_client.requests, "post",
                        lambda url, json=None, timeout=None, headers=None: seen.update(headers=headers) or _WavResponse())
    assert tts_client.text_to_speech("문장", "neutral") == b"RIFFfake"
    assert seen["headers"] == {"Authorization": "Bearer tts-key-1"}


def test_text_to_speech_without_key_sends_no_authorization(monkeypatch):
    seen = {}
    monkeypatch.delenv("TTS_API_KEY", raising=False)
    monkeypatch.setattr(tts_client.requests, "post",
                        lambda url, json=None, timeout=None, headers=None: seen.update(headers=headers) or _WavResponse())
    tts_client.text_to_speech("문장", "neutral")
    assert "Authorization" not in (seen["headers"] or {})


def test_rejected_key_is_not_echoed_in_the_log(monkeypatch, capsys):
    """키가 틀려 401이 와도 로그에 키를 남기지 않는다."""
    class _Denied:
        status_code = 401
        headers = {"Content-Type": "application/json"}
        text = '{"message":"unauthorized"}'

    monkeypatch.setenv("TTS_API_KEY", "tts-secret-zz")
    monkeypatch.setattr(tts_client.requests, "post", lambda url, json=None, timeout=None, headers=None: _Denied())
    assert tts_client.text_to_speech("문장", "neutral") is None
    assert "tts-secret-zz" not in capsys.readouterr().out
