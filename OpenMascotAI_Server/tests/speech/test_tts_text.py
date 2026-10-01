# ──────────────────────────────────────────────────────────────────────────────
# tests/speech/test_tts_text.py
# TTS 입력 정리(보고서 D15) — 이모지·일본어 가나·CJK 한자를 지우고 한글·영문·숫자·문장부호는 보존,
# 말할 글자가 하나도 안 남으면 빈 문자열. TTS 언어가 일본어·중국어면 그 언어의 글자는 남긴다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.speech.tts_text import clean_for_tts


def test_japanese_and_kanji_inside_korean_are_removed():
    """실측 사례 — 답에 섞인 일본어가 TTS로 그대로 넘어갔다."""
    assert clean_for_tts("작은折りたた이 우산", lang="ko") == "작은이 우산"


@pytest.mark.parametrize("text, expected", [
    ("좋아요😊👍", "좋아요"),                 # BMP 밖 그림 문자
    ("하트❤️ 보내요", "하트 보내요"),          # BMP 안 기호 + 이형 선택자(FE0F)
    ("노래해요♪", "노래해요"),
    ("가족👨‍👩‍👧 사진", "가족 사진"),          # ZWJ로 이은 이모지
])
def test_emoji_removed(text, expected):
    assert clean_for_tts(text, lang="ko") == expected


def test_korean_english_digits_and_punctuation_kept():
    text = "GPT-4o는 3.5배 빨라요! (정말?) 「인용」 10% — 끝…"
    assert clean_for_tts(text, lang="ko") == text


@pytest.mark.parametrize("text", ["そうですね。", "😊", "", "   ", "雨傘!", "^^"])
def test_nothing_speakable_left_returns_empty(text):
    """지우고 나서 문자·숫자가 하나도 없으면 빈 문자열 — 호출자는 합성하지 않는다."""
    assert clean_for_tts(text, lang="ko") == ""


def test_runs_of_spaces_left_by_removal_collapse():
    assert clean_for_tts("안녕 こんにちは 세상", lang="ko") == "안녕 세상"
    assert clean_for_tts("  앞뒤 공백  ", lang="ko") == "앞뒤 공백"


def test_halfwidth_katakana_and_kana_extensions_removed():
    assert clean_for_tts("가ｶﾀｶﾅ나ㇰ다", lang="ko") == "가나다"


def test_hangul_compat_jamo_is_not_mistaken_for_kana():
    """호환 자모(ㅋ·ㅎ, U+3131~318E)는 가타카나 확장(U+31F0~)과 이웃하지만 지우지 않는다."""
    assert clean_for_tts("ㅋㅋㅋ 그렇죠ㅎㅎ", lang="ko") == "ㅋㅋㅋ 그렇죠ㅎㅎ"


def test_english_tts_also_drops_kana_and_kanji():
    assert clean_for_tts("Hello 世界 さん", lang="en") == "Hello"


def test_japanese_tts_keeps_kana_and_kanji():
    """TTS 언어가 일본어면 가나·한자가 읽을 문장이다 — 이모지만 지운다."""
    assert clean_for_tts("작은折りたたみ傘😊", lang="ja") == "작은折りたたみ傘"


def test_chinese_tts_keeps_kanji_but_drops_kana():
    assert clean_for_tts("雨伞が好き", lang="zh") == "雨伞好"


def test_auto_language_keeps_mixed_scripts():
    """자동 감지는 구간마다 언어를 고른다 — 사용자가 섞인 말을 고른 것이라 이모지만 지운다."""
    assert clean_for_tts("작은折りたた이😊", lang="auto") == "작은折りたた이"


def test_default_language_comes_from_tts_settings(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ja")
    assert clean_for_tts("そうですね。") == "そうですね。"
    monkeypatch.setattr(server_config.TTS, "TTS_LANGUAGE", "ko")
    assert clean_for_tts("そうですね。") == ""


def test_non_string_input_is_empty():
    assert clean_for_tts(None, lang="ko") == ""
