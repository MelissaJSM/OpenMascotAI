# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_simple_view.py
# 기본 화면 용어 검사기 테스트 — terms.json 형식과 규칙별 걸림·안 걸림, CLI 종료 코드.
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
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
