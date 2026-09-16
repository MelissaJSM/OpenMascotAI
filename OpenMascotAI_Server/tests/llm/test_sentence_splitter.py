# ──────────────────────────────────────────────────────────────────────────────
# tests/ai/test_sentence_splitter.py
# 증분 문장 분리기 — 경계 확정·델타 분할·소수점·짧은 조각 병합·flush.
# ──────────────────────────────────────────────────────────────────────────────
from Core.llm.sentence_splitter import SentenceSplitter


def _feed_all(pieces):
    sp = SentenceSplitter()
    out = []
    for p in pieces:
        out.extend(sp.feed(p))
    tail = sp.flush()
    if tail:
        out.append(tail)
    return out


def test_two_sentences_split():
    out = _feed_all(["안녕하세요! 오늘 날씨가 좋네요."])
    assert out == ["안녕하세요!", "오늘 날씨가 좋네요."]


def test_boundary_needs_next_char():
    """경계 문자가 버퍼 마지막이면 다음 델타가 올 때까지 확정하지 않는다
    (닫힘 따옴표·연속 부호가 뒤따를 수 있다)."""
    sp = SentenceSplitter()
    assert sp.feed("안녕하세요!") == []          # 아직 미확정
    assert sp.feed(" 반가워요.") == ["안녕하세요!"]
    assert sp.flush() == "반가워요."


def test_split_across_deltas():
    out = _feed_all(["안녕하", "세요! 오", "늘도 좋은 하루."])
    assert out == ["안녕하세요!", "오늘도 좋은 하루."]


def test_decimal_point_not_boundary():
    out = _feed_all(["원주율은 3.14 정도야. 신기하지?"])
    assert out == ["원주율은 3.14 정도야.", "신기하지?"]


def test_short_fragment_merges_forward():
    out = _feed_all(["네. 알겠습니다. 바로 확인할게요."])
    assert out == ["네. 알겠습니다.", "바로 확인할게요."]


def test_newline_is_boundary():
    out = _feed_all(["첫 줄이야\n둘째 줄이야."])
    assert out == ["첫 줄이야", "둘째 줄이야."]


def test_closer_consumed_with_boundary():
    """경계 부호에 붙은 닫힘 따옴표는 앞 문장에 딸려간다.
    알려진 한계: 문장 중간의 인용 감탄("좋아!")도 경계로 취급되어 짧게 갈라진다 —
    TTS 세그먼트 용도로는 허용(오디오는 이어 재생되므로 체감 차이 미미)."""
    out = _feed_all(['그가 "좋아!" 라고 했어. 그리고 웃었지.'])
    assert out == ['그가 "좋아!"', "라고 했어.", "그리고 웃었지."]


def test_ellipsis_consumed_together():
    """연속 부호(...)는 한 경계로 소비. "응."(2자)은 MIN 미만이라 경계 확정이
    안 되고 flush로 나온다."""
    out = _feed_all(["그게 말이야... 사실이야? 응."])
    assert out == ["그게 말이야...", "사실이야?", "응."]


def test_flush_empty_returns_none():
    sp = SentenceSplitter()
    sp.feed("완결된 문장. 그리고")
    sp.flush()
    assert sp.flush() is None
