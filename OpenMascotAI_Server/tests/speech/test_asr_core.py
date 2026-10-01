import os
from Core.speech import asr
def test_parse_normal():
    lang, text = asr.parse_asr_output("language Korean<asr_text>안녕하세요. 반갑습니다.")
    assert lang == "Korean"
    assert text == "안녕하세요. 반갑습니다."


def test_parse_japanese():
    lang, text = asr.parse_asr_output("language Japanese<asr_text>こんにちは")
    assert lang == "Japanese"
    assert text == "こんにちは"


def test_parse_empty_and_malformed():
    assert asr.parse_asr_output("") == ("", "")
    assert asr.parse_asr_output("그냥 텍스트") == ("", "")
    assert asr.parse_asr_output("language Korean<asr_text>") == ("Korean", "")


def test_model_files_and_dir():
    files = asr.model_files("0.6b")
    assert files == ("Qwen3-ASR-0.6B-Q8_0.gguf", "mmproj-Qwen3-ASR-0.6B-Q8_0.gguf")
    assert asr.model_dir("1.7b").endswith(os.path.join("Models", "Asr", "1.7b"))


def test_transcribe_builds_request(monkeypatch):
    captured = {}

    class FakeResp:
        status_code = 200
        def json(self):
            return {"choices": [{"message": {"content":
                "language Korean<asr_text>테스트"}}]}
        def raise_for_status(self): pass

    def fake_post(url, json=None, timeout=None, headers=None):
        captured["url"] = url; captured["json"] = json; captured["timeout"] = timeout
        return FakeResp()

    monkeypatch.setattr(asr.requests, "post", fake_post)
    out = asr.transcribe(b"RIFF....fake-wav")
    assert out == "language Korean<asr_text>테스트"
    assert "/v1/chat/completions" in captured["url"]
    assert captured["json"]["temperature"] == 0
    assert captured["json"]["max_tokens"] == 512   # 환각 루프 백스톱
    content = captured["json"]["messages"][0]["content"][0]
    assert content["type"] == "input_audio"
    assert content["input_audio"]["format"] == "wav"
    assert captured["timeout"] == 15


# ── ASR 서버 키(보안 부록 S9) — 감독자가 ASR_API_KEY env로 넘긴 키를 Authorization: Bearer로 보낸다 ─────

class _AsrResp:
    status_code = 200

    def json(self):
        return {"choices": [{"message": {"content": "language Korean<asr_text>네"}}]}

    def raise_for_status(self):
        pass


def test_transcribe_sends_the_launch_key(monkeypatch):
    seen = {}
    monkeypatch.setenv("ASR_API_KEY", "asr-key-1")
    monkeypatch.setattr(asr.requests, "post",
                        lambda url, json=None, timeout=None, headers=None: seen.update(headers=headers) or _AsrResp())
    asr.transcribe(b"RIFF")
    assert seen["headers"] == {"Authorization": "Bearer asr-key-1"}


def test_transcribe_without_key_sends_no_authorization(monkeypatch):
    seen = {}
    monkeypatch.delenv("ASR_API_KEY", raising=False)
    monkeypatch.setattr(asr.requests, "post",
                        lambda url, json=None, timeout=None, headers=None: seen.update(headers=headers) or _AsrResp())
    asr.transcribe(b"RIFF")
    assert "Authorization" not in (seen["headers"] or {})


def test_is_ready_sends_the_launch_key(monkeypatch):
    seen = {}

    class _Health:
        status_code = 200

    monkeypatch.setenv("ASR_API_KEY", "asr-key-2")
    monkeypatch.setattr(asr.requests, "get",
                        lambda url, timeout=None, headers=None: seen.update(url=url, headers=headers) or _Health())
    assert asr.is_ready() is True
    assert seen["url"].endswith("/health") and seen["headers"] == {"Authorization": "Bearer asr-key-2"}
