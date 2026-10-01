# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/tts_text.py
# TTS에 넘기기 직전 문장 정리(보고서 D15) — 이모지와, 설정된 TTS 언어가 읽지 못하는 일본어 가나·CJK 한자를 지운다.
# 실측 6턴 중 1턴에서 한국어 답에 일본어가 섞였고("작은折りたた이 우산") 그대로 합성됐다. 화면 문장은 건드리지 않는다 —
# 호출자는 TTS 입력에만 쓰고, 빈 문자열이 돌아오면 합성하지 않는다.
# 부르는 곳: Core/server/handlers/segment_stream.py(SegmentEmitter)·chat_support.py(_finalize_chat)·
# Core/observe/notification.py·Core/observe/handler.py(단발 경로의 TTS).
# EN: Cleans one sentence right before TTS — strips emoji, plus the Japanese kana / CJK ideographs the configured TTS
#     language cannot read (all kept for ja and auto, ideographs kept for zh). Returns "" when nothing speakable is
#     left so callers skip synthesis. The on-screen text is never changed.
# ──────────────────────────────────────────────────────────────────────────────
import re
from typing import Optional

import Core.runtime.server_config as server_config

# 이모지 — BMP 밖 전부(그림 문자 대부분)와 BMP 안의 기호(☀♪♡)·딩뱃(✨❤)·별·화살표 기호(⭐),
# 이모지를 잇거나 꾸미는 ZWJ·키캡·이형 선택자. 문장부호(…—「」 등)는 이 범위에 들지 않는다.
_EMOJI_RE = re.compile(r"[^\u0000-\uFFFF]|[\u2600-\u27BF\u2B00-\u2BFF\u200D\u20E3\uFE00-\uFE0F]")
# 일본어 가나 — 히라가나·가타카나·가타카나 음성 확장·반각 가타카나. 한글 호환 자모(U+3131~318E)는 들지 않는다.
_KANA = r"\u3040-\u309F\u30A0-\u30FF\u31F0-\u31FF\uFF66-\uFF9F"
# CJK 한자 — 확장 A·통합 한자·호환 한자(BMP 밖 확장 B 이후는 _EMOJI_RE가 이미 지운다).
_HAN = r"\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF"
_KANA_RE = re.compile(f"[{_KANA}]")
_KANA_HAN_RE = re.compile(f"[{_KANA}{_HAN}]")
# 지운 자리에 남는 연속 공백(전각 공백 포함) — 한 칸으로 접는다. 줄바꿈은 그대로 둔다.
_SPACE_RUN_RE = re.compile(r"[ \t\u3000]{2,}")


def _script_filter(lang: str):
    """TTS 언어별로 지울 글자 정규식 — 일본어(ja)·자동 감지(auto)는 가나·한자를 읽으므로 None(지우지 않음),
    중국어(zh)는 가나만, 그 밖(ko·en 등)은 가나와 한자 둘 다."""
    if lang in ("ja", "auto"):
        return None
    if lang == "zh":
        return _KANA_RE
    return _KANA_HAN_RE


def clean_for_tts(text, lang: Optional[str] = None) -> str:
    """TTS 입력용 문장을 돌려준다 — 이모지와, TTS 언어(lang, 기본 server_config.TTS.TTS_LANGUAGE)가 못 읽는
    글자를 지우고 연속 공백을 한 칸으로 접는다. 한글·영문·숫자·문장부호는 그대로 둔다.
    지우고 나서 말할 글자(문자·숫자)가 하나도 없으면(전부 일본어·이모지·기호) 빈 문자열 — 호출자는 합성하지 않는다."""
    if not isinstance(text, str):
        return ""
    if lang is None:
        lang = str(getattr(server_config.TTS, "TTS_LANGUAGE", "ko") or "ko").strip().lower()
    out = _EMOJI_RE.sub("", text)
    script = _script_filter(lang)
    if script is not None:
        out = script.sub("", out)
    out = _SPACE_RUN_RE.sub(" ", out).strip()
    return out if any(ch.isalnum() for ch in out) else ""
