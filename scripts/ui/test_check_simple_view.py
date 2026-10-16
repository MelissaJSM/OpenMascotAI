# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_simple_view.py
# 기본 화면 용어 검사기 테스트 — terms.json 형식과 규칙별 걸림·안 걸림, CLI 종료 코드.
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
# EN: Tests for the simple-view vocabulary gate (terms.json schema, per-rule hits and misses, CLI exit codes).
# ──────────────────────────────────────────────────────────────────────────────
import json
import re

import pytest

import check_simple_view as c


@pytest.fixture(scope="module")
def terms():
    return c.load_terms()


def test_terms_file_is_valid():
    raw = json.loads(c.TERMS_PATH.read_text(encoding="utf-8"))
    assert c.validate_terms(raw) == []


def test_terms_file_has_no_control_characters():
    # Write 도구가 이스케이프를 풀어 \b(백스페이스) 같은 제어 문자를 심은 사고를 막는다
    text = c.TERMS_PATH.read_text(encoding="utf-8")
    bad = sorted({hex(ord(ch)) for ch in text if ord(ch) < 0x20 and ch not in "\n\r\t"})
    assert bad == []


def test_validate_terms_reports_problems():
    raw = {
        "version": 1,
        "glossary": [{"ko": "서버"}],
        "banned": [
            {"id": "x", "langs": ["ko"], "pattern": "("},
            {"id": "x", "langs": ["jp"], "pattern": "a", "flags": "m"},
        ],
        "allow": [],
    }
    problems = c.validate_terms(raw)
    assert any("정규식 오류" in p for p in problems)
    assert any("id 중복 x" in p for p in problems)
    assert any("langs" in p for p in problems)
    assert any("flags" in p for p in problems)
    assert any("ko·en" in p for p in problems)


def test_load_terms_compiles_rules(terms):
    assert terms.banned and terms.allow and terms.glossary
    assert all(isinstance(rule.regex, re.Pattern) for rule in terms.banned + terms.allow)


def test_load_terms_rejects_broken_file(tmp_path):
    bad = tmp_path / "terms.json"
    bad.write_text(json.dumps({"version": 1, "glossary": [], "banned": [{"id": "x", "langs": ["ko"], "pattern": "("}],
                               "allow": []}), encoding="utf-8")
    with pytest.raises(ValueError, match="정규식 오류"):
        c.load_terms(bad)


def test_glossary_records_user_decisions(terms):
    # 사용자 결정(2026-10-13) — 이름이 바뀌면 스펙과 함께 바꿔야 한다
    pairs = {(g["ko"], g["en"]) for g in terms.glossary}
    assert ("캐릭터 말투(LoRA)", "character style (LoRA)") in pairs
    assert ("캐릭터 앱", "character app") in pairs
    assert ("관리 패널", "control panel") in pairs
    assert ("대화 기록", "chat history") in pairs
    assert ("접속 코드", "access code") in pairs


def rule_ids(text, lang, terms):
    return [v.rule_id for v in c.find_violations(text, lang, terms)]


@pytest.mark.parametrize("text, rule", [
    ("LLM 로그", "acronym"),
    ("TTS 사용", "acronym"),
    ("GPU 선택", "acronym"),
    ("VRAM 부족", "acronym"),
    ("컨텍스트 13312", "context-ko"),
    ("접속 토큰", "token-ko"),
    ("캐시 양자화 f16", "quant-ko"),
    ("Temperature 0.8", "sampling"),
    ("Top K 40", "sampling"),
    ("llama.cpp (Vulkan) — b10903 설치됨", "engine-names"),
    ("DB 파일 경로", "data-terms"),
    ("서버 IP localhost", "local-address"),
    ("python -m pip install", "dev-tools"),
    ("확인 실패 — HTTPError: HTTP Error 404: Not Found", "exception-name"),
    ("확인 실패 — HTTPError: HTTP Error 404: Not Found", "http-status"),
    ("[16:54:22][system][INFO] 관리 서버 초기화", "log-tag"),
    ("oma_happy.exp3.json", "dev-file"),
    ("About me", "about-me"),
    ("LoRA 파일", "lora"),
    ("클라이언트 연결 (1)", "g-character-app-ko"),
    ("서버 {0} ≠ 클라 {1}", "g-character-app-ko"),
    ("서버 관리 창에서 확인", "g-server-names-ko"),
    ("장기기억 사용", "g-memory-ko"),
    ("음성인식 사용", "g-asr-ko"),
    ("서버 재부팅", "g-restart-ko"),
    ("디버그", "g-debug-ko"),
    ("매핑 편집", "g-mapping-ko"),
    ("VSync 끄기", "vsync"),
    ("분석 해상도 High", "g-preset-names-ko"),
    ("안티앨리어싱 None", "g-preset-names-ko"),
])
def test_korean_banned_terms_are_reported(terms, text, rule):
    assert rule in rule_ids(text, "ko", terms)


@pytest.mark.parametrize("text", [
    "캐릭터 말투(LoRA)",
    "캐릭터 말투 (LoRA): 루시아",
    "NVIDIA RTX A6000 (48GB)",
    "Windows에 로그인하면 관리 패널 실행",
    "Live2D · VRM 모델 가져오기",
    "참조 음성 파일(wav)",
    "로그인할 때 자동 실행",
    "클라우드 저장",
    "서버 주소 192.168.0.10",
    "음성 인식 사용",
    "대화 모델을 불러오는 중… 보통 30초 안팎",
    "그래픽카드 메모리 36.6 / 47.4GB",
    "볼륨 100%",
    "사용한 라이브러리",
])
def test_plain_korean_passes(terms, text):
    assert rule_ids(text, "ko", terms) == []


@pytest.mark.parametrize("text, rule", [
    ("Access token", "token-en"),
    ("Context size 32000", "context-en"),
    ("Quantization", "quant-en"),
    ("Client connection", "g-character-app-en"),
    ("Open the admin panel", "g-server-names-en"),
    ("Debug", "g-debug-en"),
    ("LLM log", "acronym"),
    ("lucia.lora.gguf", "lora"),
    ("lucia.lora.gguf", "dev-file"),
    ("Preset VeryHigh", "g-preset-names-en"),
])
def test_english_banned_terms_are_reported(terms, text, rule):
    assert rule in rule_ids(text, "en", terms)


@pytest.mark.parametrize("text", [
    "Character style (LoRA)",
    "Right-click opens the context menu",
    "Explorations of the floral garden",
    "Volume 3 dB",
    "Chat model",
    "Control panel",
    "Error",
])
def test_plain_english_passes(terms, text):
    assert rule_ids(text, "en", terms) == []


def test_rules_only_apply_to_their_language(terms):
    # 한국어 전용 규칙(컨텍스트)은 영어 글에서 찾지 않는다
    assert "context-ko" not in rule_ids("컨텍스트", "en", terms)


def test_glossary_acronyms_are_banned_in_both_languages(terms):
    # 용어 사전이 대신하는 약어(LLM·TTS·GPU·DB …)는 두 언어 모두 기본 화면에서 걸려야 한다
    acronyms = {r for g in terms.glossary for r in g.get("replaces_en", []) if re.fullmatch(r"[A-Z]{2,5}", r)}
    assert acronyms >= {"LLM", "TTS", "ASR", "RAG", "GPU", "VRAM", "DB", "VAD"}
    for word in sorted(acronyms):
        assert rule_ids(word, "ko", terms), word
        assert rule_ids(word, "en", terms), word


def test_violation_carries_where_match_snippet_and_note(terms):
    v = c.find_violations("왼쪽 메뉴 맨 아래 LLM 로그 창을 엽니다", "ko", terms, where="panel/home")[0]
    assert (v.where, v.lang, v.rule_id, v.match) == ("panel/home", "ko", "acronym", "LLM")
    assert "LLM 로그" in v.snippet
    assert v.note


def test_unknown_language_is_rejected(terms):
    with pytest.raises(ValueError):
        c.find_violations("텍스트", "jp", terms)


def test_check_items_collects_all(terms):
    items = [
        {"lang": "ko", "where": "a", "text": "LLM"},
        {"lang": "en", "where": "b", "text": "Chat model"},
        {"lang": "en", "where": "c", "text": "Access token"},
    ]
    got = [(v.where, v.rule_id) for v in c.check_items(items, terms)]
    assert got == [("a", "acronym"), ("c", "token-en")]


def test_check_items_names_items_without_where(terms):
    got = c.check_items([{"lang": "ko", "text": "디버그"}], terms)
    assert got[0].where == "#0"


@pytest.mark.parametrize("item", [{"lang": "ko"}, {"lang": "jp", "text": "x"}, "LLM"])
def test_check_items_rejects_bad_items(terms, item):
    with pytest.raises(ValueError, match="0번 항목"):
        c.check_items([item], terms)


def test_format_violation_shows_note(terms):
    v = c.find_violations("클라이언트 연결", "ko", terms, where="panel/home")[0]
    line = c.format_violation(v)
    assert line.startswith("panel/home [ko] g-character-app-ko: '클라이언트'")
    assert line.endswith("(→ 캐릭터 앱)")


def _write(tmp_path, items):
    path = tmp_path / "collected.json"
    path.write_text(json.dumps(items, ensure_ascii=False), encoding="utf-8")
    return str(path)


def test_cli_returns_1_and_prints_violations(tmp_path, capsys):
    path = _write(tmp_path, [{"lang": "ko", "where": "panel/llm", "text": "컨텍스트 13312"}])
    assert c.main([path]) == 1
    out = capsys.readouterr().out
    assert "panel/llm [ko] context-ko" in out
    assert "검사 1개 · 위반 1건" in out


def test_cli_returns_0_when_clean(tmp_path, capsys):
    path = _write(tmp_path, [{"lang": "ko", "where": "panel/home", "text": "준비됨"}])
    assert c.main([path]) == 0
    assert "검사 1개 · 위반 0건" in capsys.readouterr().out


def test_cli_self_check(capsys):
    assert c.main(["--self-check"]) == 0
    assert "terms.json 정상" in capsys.readouterr().out


def test_cli_reports_broken_terms_file(tmp_path, capsys):
    bad = tmp_path / "terms.json"
    bad.write_text(json.dumps({"version": 1, "glossary": [], "banned": [{"id": "x", "langs": ["ko"], "pattern": "("}],
                               "allow": []}), encoding="utf-8")
    assert c.main(["--terms", str(bad), "--self-check"]) == 2
    assert "정규식 오류" in capsys.readouterr().out


def test_cli_reports_bad_collected_file(tmp_path, capsys):
    path = _write(tmp_path, [{"lang": "ko"}])
    assert c.main([path]) == 2
    assert "0번 항목" in capsys.readouterr().out



@pytest.mark.parametrize("text, lang", [("관리 서버가 응답하지 않습니다", "ko"), ("관리서버 연결", "ko"),
                                        ("The management server is not responding", "en")],
                         ids=["ko-sentence", "ko-no-space", "en"])
def test_management_server_is_not_a_glossary_name(terms, text, lang):
    """서버 쪽 이름은 '서버'·'관리 패널' 둘뿐이다(공통 설계 §5-2) — '관리 서버'('management server')도 기본 화면에 쓰지 않는다(관리 패널 마무리 —
    계획 8: 예전에는 창 글 게이트만 따로 찾았고 부팅 실패 카드의 "관리 서버가 응답하지 않습니다."는 빠져나갔다)."""
    assert rule_ids(text, lang, terms) == [f"g-server-names-{lang}"]
