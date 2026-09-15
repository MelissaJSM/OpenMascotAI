import wave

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


def test_validate_api_settings():
    from Core.manager import config_service as cs
    assert cs.validate_api_settings({"LLM_PROVIDER_MODE": "local"}) == []
    assert cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "m"}) == []
    items = cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": " ", "API_MODEL": ""})
    errs = [e["msg"] for e in items]
    assert any("base_url" in e for e in errs) and any("모델" in e for e in errs)
    assert all(set(e) == {"msg", "msg_i18n"} for e in items)
    errs = [e["msg"] for e in cs.validate_api_settings(
        {"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": "ftp://x", "API_MODEL": "m"})]
    assert any("http" in e for e in errs)
