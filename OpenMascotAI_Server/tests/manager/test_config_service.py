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
    """웹 ref_audio.js는 tpl "'{0}' 목소리 파일: {1}"을 알아보고 args[2](감정 키)로 행을 찾아 args[1](중첩 템플릿)을 번역해 붙인다 — 감정 이름
    (args[0])도 중첩 템플릿이라 받는 쪽이 번역하고, 감정 키·버튼이 아닌 대괄호·전체 경로는 글에 없다(계획 7)."""
    errors, _ = _validate_ref_audio_items({"happy": {"path": str(tmp_path / "no.wav"), "text": "x", "lang": "ko"}})
    assert errors[0]["msg"] == "'기쁨' 목소리 파일: 파일을 찾지 못했습니다(no.wav) — 옮기거나 지웠다면 다시 고르세요"
    assert errors[0]["msg_i18n"] == {"tpl": "'{0}' 목소리 파일: {1}",
                                     "args": [{"tpl": "기쁨", "args": []},
                                              {"tpl": "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", "args": ["no.wav"]},
                                              "happy"]}
    errors, _ = _validate_ref_audio_items([1])
    assert errors[0] == {"msg": "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 누르세요",
                         "msg_i18n": None}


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
    assert len(errors) == 1 and "'기쁨' 목소리 파일" in errors[0] and "파일을 찾지 못했습니다(no.wav)" in errors[0]
    assert str(tmp_path) not in errors[0], "파일 이름만 — 전체 경로는 그 줄의 풍선에 있다"
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, _ = validate_ref_audio({"sad": {"path": ok, "text": "x", "lang": "fr"}})
    assert len(errors) == 1 and "언어" in errors[0]


def test_validate_ref_audio_rejects_non_wav_and_unreadable(tmp_path):
    mp3 = tmp_path / "voice.mp3"; mp3.write_bytes(b"ID3junk")
    errors, _ = validate_ref_audio({"angry": {"path": str(mp3), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "wav 파일이 아닙니다(voice.mp3)" in errors[0]
    fake = tmp_path / "fake.wav"; fake.write_bytes(b"not a wav at all")
    errors, _ = validate_ref_audio({"angry": {"path": str(fake), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "파일을 읽지 못했습니다(fake.wav)" in errors[0] and "PCM" not in errors[0]


def test_validate_ref_audio_rejects_unknown_emotion_and_empty_path(tmp_path):
    errors, _ = validate_ref_audio({"joy": {"path": "C:/x.wav", "text": "", "lang": "ko"}})
    # 모르는 감정(옛 페이지에서 온 줄)도 할 일까지 말한다(계획 7 검토 수정)
    assert errors == ["'joy' 목소리 파일: 알 수 없는 감정입니다 — 페이지를 새로 읽은 뒤 다시 고르세요"]
    errors, _ = validate_ref_audio({"neutral": {"path": "", "text": "", "lang": "ko"}})
    assert len(errors) == 1 and "파일을 고르지 않았습니다" in errors[0]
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
    assert "'기쁨' 목소리 파일: 길이가 2.0초입니다 — 3~10초 길이일 때 목소리가 가장 자연스럽습니다" in warnings
    assert any(w.startswith("'기쁨' 목소리 파일: '그 파일에서 하는 말'이 비어 있습니다") for w in warnings)
    assert any(w.startswith("'슬픔' 목소리 파일: 길이가 15.0초입니다") for w in warnings)


def test_validate_ref_audio_empty_overrides_is_fine():
    assert validate_ref_audio({}) == ([], [])


# ── API 키 칸 모양(계획 7 — [설정 적용]이 함께 저장하는 키, 연결 확인도 같은 규칙) ─────────────────────────────────────
ZERO_WIDTH_SPACE = chr(0x200B)      # 눈에 안 보이는 글자 — str.isspace()는 거짓이라 빈칸 규칙에 걸리지 않는다
NBSP = chr(0x00A0)


@pytest.mark.parametrize("value, issue", [
    (None, None), ("", None), ("   ", None), ("sk-abc123", None), ("  sk-abc123  ", None),
    ("sk-a b", "space"), ("sk-a\nb", "space"), ("sk-a\tb", "space"), ("sk" + NBSP + "abc", "space"), ("sk-a" + chr(0) + "b", "space"),
    (12345, "space"),
    ("sk-" + ZERO_WIDTH_SPACE + "abc", "chars"), ("sk-키값abc", "chars"), ("sk-ćabc", "chars"), ("sk-abc" + chr(0x0085) + "x", "space"),
    ("sk-abc" + chr(0x200E), "chars"),
])
def test_api_key_issue_rejects_spaces_and_characters_keys_never_contain(value, issue):
    """빈칸·줄바꿈·제어 문자(space)와 한글·보이지 않는 글자처럼 키에 없는 글자(chars — ASCII 밖이거나 인쇄되지 않는 글자)를 가른다(계획 7 검토
    수정 — 폭 없는 빈칸·한글은 예전 규칙을 지나 저장됐다). 비었으면 문제가 아니다(저장할 키가 없다)."""
    assert config_service.api_key_issue(value) == issue


def test_api_key_problem_names_what_is_wrong_with_the_key():
    """저장(PUT /api/config)이 보이는 사유 — 'API 설정:' 꼴(웹이 '외부 서비스' 카드 아래 줄에도 보인다), 키 값은 싣지 않는다."""
    assert config_service.api_key_problem("sk-ok-1234") is None and config_service.api_key_problem("") is None
    space = config_service.api_key_problem("sk-a b")
    assert space["msg"] == "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요"
    chars = config_service.api_key_problem("sk-" + ZERO_WIDTH_SPACE + "secret")
    assert chars["msg"].startswith("API 설정: API 키에 한글이나 보이지 않는 글자처럼 키에 없는 글자가 들어 있습니다 — ")
    assert "secret" not in chars["msg"] and chars["msg_i18n"] is None


def test_validate_ref_audio_accepts_json_string(tmp_path):
    """DB 저장 형태(JSON 문자열)로 와도 _apply와 같이 해석한다; 깨진 JSON은 거부."""
    import json
    ok = _wav(tmp_path / "ok.wav", 5.0)
    errors, warnings = validate_ref_audio(json.dumps({"happy": {"path": ok, "text": "대사", "lang": "ko"}}))
    assert errors == [] and warnings == []
    errors, _ = validate_ref_audio("{broken")
    assert len(errors) == 1 and "캐릭터 목소리 설정을 읽지 못했습니다" in errors[0]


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
    # 모델이 비어 있는 저장 거부는 화면의 단추 이름 [연결 확인]으로 안내한다(웹 외부 서비스 카드의 단추) — 옛 이름 '연결 테스트'가 아니다
    assert "모델이 비어 있습니다" in errs[0] and "[연결 확인]" in errs[0] and "연결 테스트" not in errs[0], errs
    assert all(set(e) == {"msg", "msg_i18n"} for e in items)


def test_http_name_rejection_hints_at_ip_address(lan_names):
    """S3 후속(웹 W2): 내부망 이름이 공인 주소로도 풀려 http://가 거부되면 사유에 "IP 주소로 입력" 힌트를 싣는다 —
    IP 표기로 넣은 공개 주소는 힌트가 필요 없다(이름 문제가 아니다)."""
    lan_names["nas-box"] = ["192.168.0.30", "2001:db8::30", "8.8.4.4"]
    named = _problem("custom", "http://nas-box:8000/v1")
    assert len(named) == 1 and "https://" in named[0] and "IP 주소" in named[0]
    literal = _problem("custom", "http://8.8.8.8/v1")
    assert len(literal) == 1 and "IP 주소" not in literal[0]


# ── 숫자 설정 검증 (보고서 U7 — PUT /api/config 전처리) ──────────────────────
def _num(data, old=None):
    """validate_numbers 결과를 (오류 문구, 경고 문구) 목록으로."""
    from Core.manager import config_service as cs
    errors, warnings = cs.validate_numbers(data, old or {})
    return [e["msg"] for e in errors], [w["msg"] for w in warnings]


def test_validate_numbers_accepts_in_range_values_and_numeric_strings():
    errs, warns = _num({"CONTEXT": 13312, "LLM_TEMPERATURE": "0.8", "LLM_TOP_K": 40.0, "LLM_TOP_P": 1,
                        "LLM_PRESENCE_PENALTY": -2, "GPU_LAYERS": -1, "CPU_THREADS": 4})
    assert errs == [] and warns == []


def test_validate_numbers_ignores_keys_not_in_the_request():
    """부분 요청 — 보낸 키만 본다(저장값이 범위 밖이어도 이번 요청이 건드리지 않으면 말하지 않는다)."""
    assert _num({"LOCATION": "C:/m"}, {"CONTEXT": 0}) == ([], [])


@pytest.mark.parametrize("key,value", [
    ("CONTEXT", "abc"), ("CONTEXT", ""), ("LLM_TOP_P", None), ("LLM_TEMPERATURE", True),
    ("LLM_MIN_P", float("nan")), ("GPU_LAYERS", [1]),
])
def test_validate_numbers_rejects_values_that_are_not_numbers(key, value):
    errs, warns = _num({key: value})
    assert len(errs) == 1 and warns == []


@pytest.mark.parametrize("key,value", [
    ("LLM_TOP_P", 9), ("LLM_TEMPERATURE", 2.5), ("LLM_MIN_P", -0.1), ("LLM_TOP_K", 201),
    ("LLM_REPETITION_PENALTY", 0.4), ("LLM_PRESENCE_PENALTY", 2.01), ("LLM_FREQUENCY_PENALTY", -3),
    ("CONTEXT", 0), ("CONTEXT", 1000), ("CONTEXT", 300000), ("GPU_LAYERS", -2), ("CPU_THREADS", 0),
    ("API_CONTEXT_TOKENS", 500), ("API_PRICE_INPUT", -1), ("OBSERVE_API_CALLS_PER_HOUR", -5),
])
def test_validate_numbers_rejects_changed_values_out_of_range(key, value):
    errs, warns = _num({key: value})
    assert len(errs) == 1 and warns == []


def test_validate_numbers_rejects_fractions_for_integer_keys():
    errs, _ = _num({"LLM_TOP_K": 40.5, "CONTEXT": "13312.7"})
    assert len(errs) == 2 and all("정수" in e for e in errs)


def test_validate_numbers_keeps_an_unchanged_stored_value_with_a_warning():
    """기존 저장값이 범위 밖이어도 바꾸지 않았으면 경고만(S3 기존값 보호와 같은 방식) — 무관한 설정 저장까지 막지 않는다.
    같은 값은 표기만 달라도(문자열·실수) 같은 것으로 본다."""
    errs, warns = _num({"CONTEXT": 0, "LLM_TOP_P": 9.0, "LLM_TEMPERATURE": "abc"},
                       {"CONTEXT": "0", "LLM_TOP_P": 9, "LLM_TEMPERATURE": "abc"})
    assert errs == [] and len(warns) == 3
    errs, warns = _num({"CONTEXT": 1024}, {"CONTEXT": 0})       # 범위 밖 저장값을 다른 범위 밖 값으로 — 바꾼 것이라 거부
    assert len(errs) == 1 and warns == []


def test_cpu_threads_has_no_upper_bound_on_the_server():
    """코어 수는 PC마다 다르다(다른 PC에서 옮긴 DB) — 서버는 하한만 본다. 웹은 코어 수까지만 고르게 한다."""
    assert _num({"CPU_THREADS": 99}) == ([], [])


def test_number_problems_carry_translatable_templates():
    """사유는 ui_fields("msg", …) — 라벨은 중첩 템플릿(웹 tMeta가 번역), 값·범위는 인자."""
    from Core.manager import config_service as cs
    errors, _ = cs.validate_numbers({"CONTEXT": 0}, {})
    item = errors[0]
    assert set(item) == {"msg", "msg_i18n"} and "컨텍스트" in item["msg"]
    meta = item["msg_i18n"]
    assert isinstance(meta, dict) and isinstance(meta["tpl"], str)
    flat = repr(meta)
    assert "컨텍스트" in flat and "2048" in flat and "262144" in flat
    _, warnings = cs.validate_numbers({"CONTEXT": 0}, {"CONTEXT": 0})
    assert set(warnings[0]) == {"msg", "msg_i18n"} and "컨텍스트" in warnings[0]["msg"]


def test_number_rules_cover_the_web_fields_with_api_screen_ranges():
    """범위는 API 화면과 같다(temperature 0~2, top_p·min_p 0~1, presence·frequency −2~2) — 웹 정적 테스트가 JS 표와 대조한다."""
    from Core.manager import config_service as cs
    r = cs.NUMBER_RULES
    assert (r["LLM_TEMPERATURE"].low, r["LLM_TEMPERATURE"].high) == (0, 2)
    assert (r["LLM_TOP_P"].low, r["LLM_TOP_P"].high) == (0, 1)
    assert (r["LLM_MIN_P"].low, r["LLM_MIN_P"].high) == (0, 1)
    assert (r["LLM_TOP_K"].low, r["LLM_TOP_K"].high, r["LLM_TOP_K"].integer) == (0, 200, True)
    assert (r["LLM_REPETITION_PENALTY"].low, r["LLM_REPETITION_PENALTY"].high) == (0.5, 2)
    assert (r["LLM_PRESENCE_PENALTY"].low, r["LLM_FREQUENCY_PENALTY"].high) == (-2, 2)
    assert (r["CONTEXT"].low, r["CONTEXT"].high, r["CONTEXT"].integer) == (2048, 262144, True)
    assert r["CPU_THREADS"].low == 1 and r["CPU_THREADS"].high is None


def test_jarvis_min_context_is_tool_catalog_plus_history_guard():
    """자비스 하한 = 기본 도구 목록 추정 토큰 + 히스토리 3,000 — 웹 LLM 탭 컨텍스트 칸의 경고 기준(보고서 U7)."""
    import Core.jarvis as jt
    from Core.manager import config_service as cs
    tools = jt.estimate_tools_tokens(jt.build_tools({}), None)
    info = cs.jarvis_context_hint()
    assert info == {"tools": tools, "history": 3000, "min": tools + 3000}


def test_validate_numbers_reports_huge_integers_instead_of_crashing():
    """JSON 정수는 자릿수 제한이 없다 — float로 못 바꾸는 큰 수(OverflowError)도 500이 아니라 사유 한 줄(W2 검토 후속).
    사유에 수백 자리를 그대로 싣지 않는다."""
    errs, warns = _num({"CONTEXT": 10 ** 400, "LLM_TOP_P": -(10 ** 400)})
    assert len(errs) == 2 and warns == []
    assert all(len(e) < 200 for e in errs)


def test_normalize_numbers_stores_numeric_strings_as_numbers():
    """검증을 통과한 숫자 문자열은 숫자로 바꿔 저장한다 — "4096.0"이 server_config의 int() 변환에서 기본값으로 바뀌지
    않게(W2 검토 후속). 숫자로 못 읽는 값(저장값 그대로라 경고만 남긴 손상 값)과 규칙 밖 키는 그대로 둔다."""
    data = {"CONTEXT": "4096.0", "LLM_TEMPERATURE": " 0.8 ", "LLM_TOP_K": 40.0, "CPU_THREADS": "abc",
            "LOCATION": "C:/m"}
    config_service.normalize_numbers(data)
    assert data["CONTEXT"] == 4096 and type(data["CONTEXT"]) is int
    assert data["LLM_TEMPERATURE"] == 0.8 and type(data["LLM_TEMPERATURE"]) is float
    assert data["LLM_TOP_K"] == 40 and type(data["LLM_TOP_K"]) is int
    assert data["CPU_THREADS"] == "abc" and data["LOCATION"] == "C:/m"


# ── 서버 설정 기본값(스펙 2026-10-13 control-panel-ui §7 숨긴 값 알림) ─────────────────────
def test_setting_defaults_match_a_fresh_reset_row():
    """기본값은 '서버 설정 처음으로'가 만드는 DDL 기본값 — 켜기·끄기 칸은 bool, JSON 칸은 객체·목록, 나머지는 SQLite 값
    그대로(int·float·str). DDL 기본값이 없는 캐릭터 이름·컨셉(비면 코드 기본값)만 빠진다."""
    import Core.runtime.server_config as server_config
    d = config_service.setting_defaults()
    assert set(config_service.SETTING_APPLY) - set(d) == {"CHARACTER_NAME", "CHARACTER_CONCEPT"}
    assert set(d) <= set(config_service.SETTING_APPLY)
    assert d["CONTEXT"] == 13312 and d["CPU_THREADS"] == 1 and d["LLM_TEMPERATURE"] == 0.8
    assert d["SPLIT_MODE"] == "layer" and d["BACKEND"] == "auto" and d["MAIN_SERVER_HOST"] == "127.0.0.1"
    assert d["MEMORY_ENABLE"] is True and d["MTP_ENABLED"] is False and d["ASR_ENABLED"] is False
    assert d["TTS_REF_AUDIO_OVERRIDES"] == {} and d["CHARACTER_PROFILE"] == {} and d["GPU_DEVICES"] == []
    snap = server_config.snapshot()
    for key, value in d.items():
        if isinstance(snap[key], (bool, dict, list)):
            assert type(value) is type(snap[key]), key
        else:
            assert type(value) in (int, float, str), key


@pytest.mark.parametrize("sample,raw,expected", [
    (False, 1, True), (True, 0, False), (False, "1", True), (True, "0", False),
    (False, "true", True), (True, "off", False), (False, "on", True),   # bool(int(raw))였다면 ValueError로 표 전체가 실패한다
    (True, "maybe", True), (False, "maybe", False),                       # 알아볼 수 없는 글자 — 지금 값과 같다고 본다
])
def test_flag_defaults_use_the_same_parser_as_applying_settings(sample, raw, expected):
    """켜기·끄기 칸의 DDL 기본값은 설정 적용과 같은 해석기(server_config._as_flag)로 읽는다 — 글자로 된 기본값도 bool."""
    assert config_service._default_value(sample, raw) is expected


def test_defaults_ignore_lists_the_graphics_card_keys():
    """그래픽카드 구성에 따라 정해지는 키 — 숨긴 값 알림이 비교에서 뺀다(웹이 [설정 적용]마다 이 PC의 카드 목록에서 다시 만든다)."""
    assert set(config_service.DEFAULTS_IGNORE) == {"GPU_DEVICES", "GPU_INDEX", "GPU_SPLIT", "TTS_GPU_INDEX",
                                                   "FILTER_GPU_INDEX", "ASR_GPU_INDEX"}
    assert set(config_service.DEFAULTS_IGNORE) <= set(config_service.SETTING_APPLY)


def test_voice_file_messages_speak_plainly():
    """계획 7 Task 5 — 감정별 목소리 파일 문구(스펙 2026-10-13 control-panel-ui §6): 감정 키 대신 감정 이름, 버튼이 아닌 대괄호 없음, 형식 이름
    (PCM·WAV 머리글)·설정 키 이름(TTS_REF_AUDIO_OVERRIDES)·'참조 음성'·'대사' 없이 할 일까지. 웹과 같은 틀 "'{0}' 목소리 파일: {1}"을 쓴다
    (tabs/ttsfilter/ref_audio.js REF_MSG_TPL — 감정 키는 args[2])."""
    import ast
    import inspect
    import re
    from pathlib import Path

    tree = ast.parse(inspect.getsource(config_service))
    texts = []
    for fn in (n for n in ast.walk(tree) if isinstance(n, ast.FunctionDef) and n.name in ("validate_ref_audio", "_ref_msg")):
        for call in ast.walk(fn):
            if isinstance(call, ast.Call) and isinstance(call.func, ast.Name) and call.func.id in ("ui_text", "ui_fields"):
                literals = [a.value for a in call.args if isinstance(a, ast.Constant) and isinstance(a.value, str) and a.value != "msg"]
                texts += literals[:1]
    assert len(texts) >= 11 and "'{0}' 목소리 파일: {1}" in texts, texts
    for text in texts:
        for old in ("참조 음성", "PCM", "WAV", "TTS_", "대사", "JSON", "[{0}]"):
            assert old not in text, f"{old!r} — {text}"
        assert "[" not in text.replace("[설정 적용]", ""), f"대괄호는 화면의 버튼 이름에만 — {text}"
    web = Path(config_service.__file__).resolve().parents[2] / "Ui" / "web" / "js"
    ra = (web / "tabs" / "ttsfilter" / "ref_audio.js").read_text(encoding="utf-8")
    notes = (web / "voice_file_notes.js").read_text(encoding="utf-8")     # 틀은 공용 모듈에(계획 8 — 알림 셋이 같이 쓴다)
    assert 'export const REF_MSG_TPL = "\'{0}\' 목소리 파일: {1}";' in notes and "add(String(part.args[2])," in ra
    assert not re.search(r"참조 음성\\\[", ra), "옛 원문 파싱(참조 음성[감정키])은 없다"


# ── 받을 주소(바인드) 모양 — 웹 '기기 연결' 탭 '받을 주소' 칸(tabs/devices/remote.js hostProblem)과 같은 규칙(7단계 최종 검토) ──────────────
# 웹 결과(문제 종류)와 같은 표 — 웹은 IPv4 모양("ipv4")·IPv6 모양("ipv6")·그 밖("name")·빈 값("empty")을 같은 갈래로 가른다. 글이 아닌 값은 웹이
# 보내지 않는다(칸의 글을 다듬어 보낸다) — 서버는 모두 문제로 본다
_HOST_CASES = [
    ("0.0.0.0", None), ("127.0.0.1", None), ("192.168.0.10", None), ("  192.168.0.10 ", None), ("255.255.255.255", None),
    ("1.2.3.04", None), ("localhost", None), ("my-pc", None), ("MY-PC.local", None), ("a" * 63, None),
    (".".join(["a" * 63] * 3 + ["a" * 61]), None), ("::", None), ("::1", None), ("[::1]", None), ("fe80::1%12", None),
    ("fe80::1%eth0", None), ("::ffff:127.0.0.1", None),
    ("", "empty"), ("   ", "empty"), (None, "empty"),
    ("bad host!", "name"), ("my_pc", "name"), ("-pc", "name"), ("pc-", "name"), ("a" * 64, "name"), ("pc..local", "name"),
    ("한글피시", "name"), ("１.２.３.４", "name"), ("[1.2.3.4]", "name"), (".".join(["a" * 63] * 4), "name"), (12, "name"),
    (True, "name"), (["0.0.0.0"], "name"),
    ("256.1.1.1", "ipv4"), ("1.2.3", "ipv4"), ("1.2.3.4.5", "ipv4"), ("1234.1.1.1", "ipv4"), ("1..2.3", "ipv4"),
    ("1:2", "ipv6"), ("1.2.3.4:80", "ipv6"), ("fe80::g", "ipv6"), ("[::1", "ipv6"), ("fe80::1%", "ipv6"), ("::1 %1", "ipv6"),
]


@pytest.mark.parametrize("value,issue", _HOST_CASES)
def test_host_issue_follows_the_web_listening_address_rule(value, issue):
    assert config_service.host_issue(value) == issue


def test_host_problem_speaks_plainly_and_names_where_to_fix_it():
    """받을 주소 문제 문구 — 기본 화면 사이드바 알림("설정을 저장하지 못했습니다: …")에도 나오므로 쉬운 말과 고치는 곳('고급 설정 보기'·기기 연결 탭의
    '받을 주소' 카드)만, 설정 키·'메인 서버'·이 컴퓨터 주소 표기 없이. 받은 값은 앞부분만 싣고 번역 템플릿을 함께 싣는다."""
    assert config_service.host_problem("192.168.0.10") is None
    empty = config_service.host_problem("  ")
    bad = config_service.host_problem("bad host!")
    long = config_service.host_problem("x!" * 40)
    for p in (empty, bad, long):
        assert "받을 주소" in p["msg"] and "기기 연결 탭의 '받을 주소' 카드" in p["msg"]
        for word in ("MAIN_SERVER_HOST", "메인 서버", "0.0.0.0", "127.0.0.1", "["):
            assert word not in p["msg"], f"{word!r} — {p['msg']}"
        assert p["msg"].count("—") == 1
    assert empty["msg_i18n"] is None, "값이 끼지 않는 문구는 원문이 번역 키(ui_fields 규칙)"
    assert "'bad host!'" in bad["msg"] and bad["msg_i18n"]["tpl"] and bad["msg_i18n"]["args"] == ["bad host!"]
    assert len(long["msg_i18n"]["args"][0]) <= 24 and long["msg_i18n"]["args"][0].endswith("…")


def test_validate_hosts_checks_changed_values_only_and_trims_them():
    """PUT /api/config 전처리 — 요청에 든 받을 주소 가운데 바꾼 값만 본다(저장돼 있던 값을 그대로 다시 보낸 경우는 막지 않는다 — 웹 규칙과 같다).
    통과한 바꾼 값은 앞뒤 빈칸을 뗀 글로 둔다. 문제가 있으면 키마다 문구 하나."""
    current = {"MAIN_SERVER_HOST": "0.0.0.0", "AUDIO_SERVER_HOST": "bad stored!"}
    data = {"MAIN_SERVER_HOST": " 192.168.0.10 ", "AUDIO_SERVER_HOST": " bad stored! ", "LOCATION": "C:/m"}
    assert config_service.validate_hosts(data, current) == []
    assert data["MAIN_SERVER_HOST"] == "192.168.0.10" and data["AUDIO_SERVER_HOST"] == " bad stored! "
    assert config_service.validate_hosts({"LOCATION": "C:/m"}, current) == []
    data = {"MAIN_SERVER_HOST": "bad host!", "AUDIO_SERVER_HOST": ""}
    errors = config_service.validate_hosts(data, current)
    assert len(errors) == 2 and "'bad host!'" in errors[0]["msg"] and "비어 있습니다" in errors[1]["msg"]
    assert data == {"MAIN_SERVER_HOST": "bad host!", "AUDIO_SERVER_HOST": ""}, "거부한 값은 손대지 않는다"
    assert len(config_service.validate_hosts({"MAIN_SERVER_HOST": 3545}, current)) == 1, "글이 아닌 값은 문제"
