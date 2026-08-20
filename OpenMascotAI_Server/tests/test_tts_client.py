import Core.tts_client as tts_client
from Core.server_config import TTS


def test_payload_contains_only_supported_fields(monkeypatch):
    """ONNX TTS 서버가 무시하는 샘플링/배치 파라미터는 더 이상 보내지 않는다."""
    captured = {}

    class FakeResponse:
        status_code = 200
        headers = {"Content-Type": "audio/wav"}
        content = b"RIFFfake"

    def fake_post(url, json=None, timeout=None):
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
        lambda url, json=None, timeout=None: captured.update(payload=json) or FakeResponse(),
    )

    tts_client.text_to_speech("문장", "모르는감정")
    assert "neutral.wav" in captured["payload"]["ref_audio_path"]
