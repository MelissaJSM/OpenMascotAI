"""Core.runtime.ui_text — 화면 문자열 표시 헬퍼(스펙 2026-09-15 ui-i18n §6, 계획 스펙 대비 조정 8)."""
from Core.runtime.ui_text import ui_fields, ui_msgs, ui_str


def test_ui_str_returns_value():
    assert ui_str("상태: 대기") == "상태: 대기"


def test_ui_fields_formats_and_attaches_template():
    assert ui_fields("status_text", "상태: 에러 ({0})", "TimeoutError") == {
        "status_text": "상태: 에러 (TimeoutError)",
        "status_text_i18n": {"tpl": "상태: 에러 ({0})", "args": ["TimeoutError"]},
    }


def test_ui_fields_without_args_clears_template():
    assert ui_fields("status_text", "상태: 대기") == {"status_text": "상태: 대기", "status_text_i18n": None}


def test_ui_fields_stringifies_args_and_keeps_unknown_placeholders_and_braces():
    out = ui_fields("detail", "{0}개 {1} {{json}}", 3)
    assert out["detail"] == "3개 {1} {{json}}"
    assert out["detail_i18n"] == {"tpl": "{0}개 {1} {{json}}", "args": ["3"]}


def test_ui_msgs_joins_messages_and_keeps_each_template():
    items = [ui_fields("msg", "참조 음성[{0}]: 파일이 없습니다", "joy"), ui_fields("msg", "API 설정: 모델 ID가 비어 있습니다")]
    assert ui_msgs(items) == {
        "detail": "참조 음성[joy]: 파일이 없습니다 / API 설정: 모델 ID가 비어 있습니다",
        "detail_i18n": [{"tpl": "참조 음성[{0}]: 파일이 없습니다", "args": ["joy"]},
                        {"tpl": "API 설정: 모델 ID가 비어 있습니다", "args": []}],
    }
