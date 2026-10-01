import wave

import pytest

from Core.manager import config_service
from Core.manager.config_service import validate_gpu_config


def test_config_file_helpers_are_removed():
    """설정 단일화(S2): config.json 입출력 헬퍼는 소멸했다 — 저장은 save_command,
    로드는 server_config가 DB에서 한다."""
    for name in ("load_config", "save_config", "CONFIG_KEYS", "CONFIG_PATH"):
        assert not hasattr(config_service, name), f"{name} 잔존"


def test_db_row_normalization_is_removed():
    """설정 단일화(S3): DB fetch 라우트 소멸로 정규화 계층도 함께 소멸했다 —
    DB 컬럼→키 매핑의 진본은 server_config.DB_TO_APPLY 하나다."""
    for name in ("normalize_db_row", "DB_TO_CONFIG", "_UI_KEYS"):
        assert not hasattr(config_service, name), f"{name} 잔존"


def test_validate_gpu_config_matches():
    saved = [{"index": 0, "name": "RTX", "total_mb": 8192}]
    current = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_total": 8192}]
    assert validate_gpu_config(saved, current) is True
    assert validate_gpu_config(saved, []) is False
    assert validate_gpu_config([], current) is False
    changed = [{"gpu_id": 0, "gpu_name": "다른카드", "gpu_total": 8192}]
    assert validate_gpu_config(saved, changed) is False


# ── 참조 음성 검증 (validate_ref_audio, 2026-08-20) ──────────────────────────
from Core.manager.config_service import validate_ref_audio as _validate_ref_audio_items


def validate_ref_audio(overrides):
    """문구 비교용 — 검증기는 ui_fields("msg", …) 딕셔너리 목록을 돌려준다(스펙 2026-09-15 ui-i18n §6-3)."""
    errors, warnings = _validate_ref_audio_items(overrides)
    return [e["msg"] for e in errors], [w["msg"] for w in warnings]


def test_validate_ref_audio_items_carry_row_key_and_nested_reason(tmp_path):
    """웹 ref_audio.js는 tpl "참조 음성[{0}]: {1}"의 args[0]으로 행을 찾고 args[1](중첩 템플릿)을 번역해 붙인다."""
    errors, _ = _validate_ref_audio_items({"happy": {"path": str(tmp_path / "no.wav"), "text": "x", "lang": "ko"}})
    assert errors[0]["msg"] == f"참조 음성[happy]: 파일이 없습니다 — {tmp_path / 'no.wav'}"
    assert errors[0]["msg_i18n"] == {"tpl": "참조 음성[{0}]: {1}",
                                     "args": ["happy", {"tpl": "파일이 없습니다 — {0}", "args": [str(tmp_path / "no.wav")]}]}
    errors, _ = _validate_ref_audio_items([1])
    assert errors[0] == {"msg": "TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다", "msg_i18n": None}


def _wav(path, seconds, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes(bytes(2 * int(rate * seconds)))
    return str(path)


def test_validate_ref_audio_passes_good_file(tmp_path):
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, warnings = validate_ref_audio({"happy": {"path": ok, "text": "대사", "lang": "ko"}})
    assert errors == [] and warnings == []


def test_validate_ref_audio_rejects_missing_file_and_bad_lang(tmp_path):
    errors, _ = validate_ref_audio({"happy": {"path": str(tmp_path / "no.wav"), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "happy" in errors[0] and "파일이 없습니다" in errors[0]
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, _ = validate_ref_audio({"sad": {"path": ok, "text": "x", "lang": "fr"}})
    assert len(errors) == 1 and "언어" in errors[0]


def test_validate_ref_audio_rejects_non_wav_and_unreadable(tmp_path):
    mp3 = tmp_path / "voice.mp3"; mp3.write_bytes(b"ID3junk")
    errors, _ = validate_ref_audio({"angry": {"path": str(mp3), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and ".wav" in errors[0]
    fake = tmp_path / "fake.wav"; fake.write_bytes(b"not a wav at all")
    errors, _ = validate_ref_audio({"angry": {"path": str(fake), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "WAV" in errors[0]


def test_validate_ref_audio_rejects_unknown_emotion_and_empty_path(tmp_path):
    errors, _ = validate_ref_audio({"joy": {"path": "C:/x.wav", "text": "", "lang": "ko"}})
    assert len(errors) == 1 and "감정" in errors[0]
    errors, _ = validate_ref_audio({"neutral": {"path": "", "text": "", "lang": "ko"}})
    assert len(errors) == 1 and "경로" in errors[0]
    errors, _ = validate_ref_audio("nope")
    assert len(errors) == 1


def test_validate_ref_audio_warns_on_duration_and_empty_text(tmp_path):
    short = _wav(tmp_path / "short.wav", 2.0)
    long_ = _wav(tmp_path / "long.wav", 15.0)
    errors, warnings = validate_ref_audio({
        "happy": {"path": short, "text": "", "lang": "ko"},
        "sad": {"path": long_, "text": "대사", "lang": "ja"},
    })
    assert errors == []
    assert len(warnings) == 3
    assert any("happy" in w and "2.0초" in w for w in warnings)
    assert any("happy" in w and "대사" in w for w in warnings)
    assert any("sad" in w and "15.0초" in w for w in warnings)


def test_validate_ref_audio_empty_overrides_is_fine():
    assert validate_ref_audio({}) == ([], [])


def test_validate_ref_audio_accepts_json_string(tmp_path):
    """DB 저장 형태(JSON 문자열)로 와도 _apply와 같이 해석한다; 깨진 JSON은 거부."""
    import json
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, warnings = validate_ref_audio(json.dumps({"happy": {"path": ok, "text": "대사", "lang": "ko"}}))
    assert errors == [] and warnings == []
    errors, _ = validate_ref_audio("{broken")
    assert len(errors) == 1 and "JSON" in errors[0]


def test_wav_duration_falls_back_to_wave_when_soundfile_import_fails(tmp_path, monkeypatch):
    """soundfile은 설치돼 있어도 libsndfile이 없으면 import 시 OSError를 던진다 —
    그 경우 표준 wave로 폴백해야 정상 PCM 파일이 거부되지 않는다 (리뷰 2026-08-20)."""
    import builtins
    real_import = builtins.__import__

    def fake_import(name, *a, **kw):
        if name == "soundfile":
            raise OSError("sndfile library not found")
        return real_import(name, *a, **kw)

    monkeypatch.setattr(builtins, "__import__", fake_import)
    ok = _wav(tmp_path / "ok.wav", 5.0)
    assert config_service._wav_duration(ok) == 5.0
    errors, warnings = validate_ref_audio({"sad": {"path": ok, "text": "대사", "lang": "ja"}})
    assert errors == [] and warnings == []


@pytest.fixture
def lan_names(monkeypatch):
    """base_url의 이름 풀이를 표로 바꾼다 — 실제 네트워크를 타지 않는다."""
    from Core.llm import url_guard
    table = {"localhost": ["127.0.0.1", "::1"], "gpu-box": ["192.168.0.20"], "api.example.com": ["93.184.216.34"],
             "eu.api.openai.com": ["93.184.216.34"], "api.openai.com": ["162.159.140.245"]}

    def fake_resolve(host, port):
        if host not in table:
            raise OSError("name not found")
        return list(table[host])

    monkeypatch.setattr(url_guard, "resolve_host", fake_resolve)
    return table


def _problem(preset, base_url):
    """check_api_base_url의 문제 문구(없으면 빈 목록) — base_url 검증만 본다(모델은 validate_api_settings)."""
    from Core.manager import config_service as cs
    p, _ = cs.check_api_base_url(preset, base_url)
    return [p["msg"]] if p else []


@pytest.mark.parametrize("preset,base_url", [
    ("openai", ""), ("openai", "https://api.openai.com/v1"), ("openai", "https://API.OPENAI.COM/v1/"),
    ("openai", "https://eu.api.openai.com/v1"),
    ("openai_responses", "https://api.openai.com/v1"), ("anthropic", "https://api.anthropic.com"),
    ("gemini", "https://generativelanguage.googleapis.com/v1beta/openai"), ("xai", "https://api.x.ai/v1"),
    ("openrouter", "https://openrouter.ai/api/v1"),
    ("custom", "https://api.example.com/v1"), ("custom", "http://127.0.0.1:11434/v1"),
    ("custom", "http://localhost:8080/v1"), ("custom", "http://gpu-box:8000/v1"), ("custom", "http://10.0.0.5/v1"),
])
def test_api_base_url_accepted(lan_names, preset, base_url):
    assert _problem(preset, base_url) == []


@pytest.mark.parametrize("preset,base_url", [
    ("openai", "https://api.example.com/v1"), ("openai", "http://192.168.0.20:8000/v1"),
    ("openai", "https://openai.com/v1"),
    ("openai", "https://evil-api.openai.com/v1"),
    ("openai_responses", "https://openrouter.ai/api/v1"), ("anthropic", "https://api.openai.com/v1"),
    ("xai", "https://x.ai.example.com/v1"), ("gemini", "https://googleapis.com.example.com/v1"),
])
def test_api_base_url_must_match_preset_host_or_subhost(lan_names, preset, base_url):
    """사용자 정의가 아니면 키가 그 서비스(기본 호스트와 그 하위 호스트)로만 나간다 — 그 밖은 거부(사유에 기본 호스트)."""
    from Core.llm.providers import presets
    errs = _problem(preset, base_url)
    assert len(errs) == 1 and presets.default_host(preset) in errs[0] and "사용자 정의" in errs[0]


@pytest.mark.parametrize("preset,base_url", [
    ("custom", "http://api.example.com/v1"), ("custom", "http://8.8.8.8/v1"), ("custom", "http://unknown.example/v1"),
    ("openai", "http://api.openai.com/v1"),
])
def test_api_plain_http_only_for_this_pc_or_lan(lan_names, preset, base_url):
    """http://는 이 PC·내부망(로컬 추론 서버)만 — 공개 주소·풀리지 않는 이름으로 키를 평문 전송하지 않는다."""
    errs = _problem(preset, base_url)
    assert len(errs) == 1 and "https://" in errs[0]


@pytest.mark.parametrize("base_url", ["http://", "http://api.example.com\\@127.0.0.1/v1",
                                      "https://user@api.example.com/v1"])
def test_api_base_url_rejects_unsafe_authority(lan_names, base_url):
    """authority에 역슬래시·사용자 정보가 있거나 호스트가 없으면 거부 — requests가 다른 호스트로 접속하지 못하게."""
    errs = _problem("custom", base_url)
    assert len(errs) == 1


def test_check_api_base_url_returns_normalized_value(lan_names):
    """통과한 base_url은 해석 결과로 다시 조립한 문자열을 돌려준다(저장값) — 조각 제거·호스트 소문자·포트·경로 보존."""
    from Core.manager import config_service as cs
    assert cs.check_api_base_url("custom", "HTTPS://Api.Example.com:8443/v1#x") == (None, "https://api.example.com:8443/v1")
    assert cs.check_api_base_url("openai", "") == (None, "")
    assert cs.check_api_base_url("openai", "https://api.openai.com/v1")[1] == "https://api.openai.com/v1"
    problem, normalized = cs.check_api_base_url("openai", "https://api.example.com/v1")
    assert problem is not None and normalized is None


def test_api_base_url_problems_carry_i18n_templates(lan_names):
    from Core.manager import config_service as cs
    item = cs.api_base_url_problem("openai", "https://api.example.com/v1")
    assert set(item) == {"msg", "msg_i18n"} and item["msg_i18n"]["args"][1] == "api.openai.com"
    assert cs.api_base_url_problem("openai", "https://api.example.com/v1", field="error")["error"] == item["msg"]
    assert cs.api_base_url_problem("openai", "") is None


def test_validate_api_settings_checks_model_only_not_base_url():
    """validate_api_settings는 base_url을 보지 않는다 — base_url은 라우트가 check_api_base_url로 따로 보고 기존 값을 보호한다."""
    from Core.manager import config_service as cs
    assert cs.validate_api_settings({"LLM_PROVIDER_MODE": "local"}) == []
    assert cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "m"}) == []
    items = cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": "ftp://x", "API_MODEL": ""})
    errs = [e["msg"] for e in items]
    assert len(items) == 1 and any("모델" in e for e in errs)
    assert all(set(e) == {"msg", "msg_i18n"} for e in items)
