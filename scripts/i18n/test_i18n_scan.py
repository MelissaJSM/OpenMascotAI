# ──────────────────────────────────────────────────────────────────────────────
# scripts/i18n/test_i18n_scan.py
# i18n_scan 추출기 단위 테스트 (스펙 2026-09-15 ui-i18n §7-1).
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

import i18n_scan as s


def test_table_roundtrip_is_sorted_and_keeps_ctx(tmp_path):
    p = tmp_path / "en.json"
    s.save_table(str(p), {s.Key("열기", "폴더"): "Open folder", s.Key("설정"): "Settings", s.Key("열기"): "Open"})
    data = json.loads(p.read_text(encoding="utf-8"))
    assert [(e["ko"], e["ctx"]) for e in data["entries"]] == [("설정", ""), ("열기", ""), ("열기", "폴더")]
    assert s.load_table(str(p))[s.Key("열기", "폴더")] == "Open folder"


def test_load_table_missing_file_is_empty(tmp_path):
    assert s.load_table(str(tmp_path / "none.json")) == {}


def test_load_table_rejects_duplicates(tmp_path):
    p = tmp_path / "en.json"
    p.write_text(json.dumps({"entries": [{"ko": "a", "en": "x"}, {"ko": "a", "en": "y", "ctx": ""}]}),
                 encoding="utf-8")
    with pytest.raises(ValueError):
        s.load_table(str(p))


def test_placeholders_collects_indices():
    assert s.placeholders("{0}개 {1:F1}초") == {0, 1}
    assert s.placeholders("괄호 {이름}") == set()


def test_unity_texts_decode_escapes_and_folding():
    src = (
        '  m_text: "\\uC124\\uC815"\n'
        '  m_text: "\\uC124\\uC815\\uC744 \\uCC98\\uC74C\n'
        '    \\uC0C1\\uD0DC\\uB85C"\n'
        '    - m_Text: "\\uC5C6\\uC74C"\n'
        '  m_text: About me\n'
        '  m_text: "\\uC904\\n\\uBC14\\uAFC8"\n'
        '  m_text: "a\\\n'
        '    b"\n'
    )
    assert s.scan_unity_texts(src) == [
        (1, "설정"), (2, "설정을 처음 상태로"), (4, "없음"), (5, "About me"), (6, "줄\n바꿈"), (7, "ab"),
    ]


def test_html_texts_nodes_and_attributes_skip_script():
    src = ('<title>관리 패널</title><button title="이번 세션 동안 숨김">✕</button>\n'
           '<span>새 버전 <b></b></span><script>const x = "무시";</script><p>English</p>')
    assert s.scan_html_texts(src) == [(1, "관리 패널"), (1, "이번 세션 동안 숨김"), (2, "새 버전")]
