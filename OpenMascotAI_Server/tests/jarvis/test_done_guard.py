# ──────────────────────────────────────────────────────────────────────────────
# tests/jarvis/test_done_guard.py
# 허위 완료 가드(Core/jarvis/done_guard.py, 묶음 S12) — 언제 첫 답을 붙잡는지(무장), 언제 버리고 도구를 강제해 한 번 더 부르는지,
# 붙잡은 문장을 어떻게 내보내는지. 턴 통합은 tests/server/test_ws_chat_jarvis*.py가 본다.
# EN: False-completion guard — arming, the retry decision and the holding emitter.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

import Core.jarvis as jt
from Core.jarvis import done_guard

GLASS = jt.build_tools({f"allow_{c}": c in ("timer", "media", "web", "system", "display") for c in jt.CATEGORIES})
NO_WEB = jt.build_tools({f"allow_{c}": c in ("timer",) for c in jt.CATEGORIES})


def test_arms_for_requests_and_info_questions_it_can_check():
    assert done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS).armed
    assert done_guard.DoneGuard("오늘 서울 날씨 어때?", GLASS).armed            # web_search가 있으면 정보 질문도
    assert not done_guard.DoneGuard("오늘 서울 날씨 어때?", NO_WEB).armed
    assert not done_guard.DoneGuard("안녕! 오늘 기분 어때?", GLASS).armed
    assert not done_guard.DoneGuard("메모장 켜줘", GLASS).armed                 # 할 도구가 이 턴에 없다
    assert not done_guard.DoneGuard("타이머는 어떻게 맞춰?", GLASS).armed
    assert not done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS, enabled=False).armed


def test_retries_once_on_false_done_promise_or_false_refusal():
    g = done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS)
    assert g.should_retry("네, 60초 타이머 맞춰놨어요!", held=True)
    g.mark_retried()
    assert not g.should_retry("네, 60초 타이머 맞춰놨어요!", held=True)          # 한 번만
    assert done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS).should_retry("네, 맞춰 둘게요!", held=True)
    w = done_guard.DoneGuard("오늘 서울 날씨 어때?", GLASS)
    assert w.should_retry("죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.", held=True)
    assert not w.should_retry("오늘 서울은 맑고 22도래요!", held=True)            # 도구 없이 답했지만 완료·거절 주장은 아니다


def test_does_not_retry_questions_or_already_spoken_claims():
    g = done_guard.DoneGuard("타이머 맞춰줘", GLASS)
    assert not g.should_retry("몇 분으로 맞춰드릴까요?", held=True)
    assert not g.should_retry("네, 맞춰놨어요!", held=False)                    # 이미 말로 나간 답은 되돌릴 수 없다


def test_text_tool_call_is_retried_even_when_spoken_and_even_unarmed():
    """파싱하지 못한 글자 툴콜 — 말로 나간 앞부분은 한마디로 남고, 도구를 강제해 다시 부른다."""
    g = done_guard.DoneGuard("고마워", GLASS)
    assert not g.armed
    assert g.should_retry("네! <function=set_timer><parameter=seconds>", held=False)


def test_still_false_after_retry_marks_the_answer():
    g = done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS)
    g.mark_retried()
    assert g.still_false("네, 60초 타이머 맞춰놨어요!")
    assert not g.still_false("몇 초로 할까요?")
    assert not done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS).still_false("네, 맞춰놨어요!")   # 재시도 전에는 아니다


class _Sink:
    def __init__(self):
        self.out = []

    async def emit(self, s):
        self.out.append(s)
        return True


def test_holding_emitter_holds_short_answers_and_releases_or_discards():
    sink = _Sink()
    hold = done_guard.HoldingEmitter(sink)

    async def go():
        await hold.emit("네, 60초 타이머")
        await hold.emit("맞춰놨어요!")
        assert sink.out == [] and hold.holding and hold.text == "네, 60초 타이머 맞춰놨어요!"
        hold.discard()
        await hold.emit("다시 할게요.")
        await hold.release()

    asyncio.run(go())
    assert sink.out == ["다시 할게요."]


def test_holding_emitter_passes_long_answers_through():
    """붙잡는 글은 짧은 답까지만 — 넘으면 그때까지를 내보내고 그 뒤로는 바로 흘린다(첫 소리 지연 상한)."""
    sink = _Sink()
    hold = done_guard.HoldingEmitter(sink, limit=10)

    async def go():
        await hold.emit("짧은 첫 문장.")
        await hold.emit("두 번째 문장이에요.")
        await hold.emit("세 번째.")

    asyncio.run(go())
    assert sink.out == ["짧은 첫 문장.", "두 번째 문장이에요.", "세 번째."] and not hold.holding



def test_chat_samples_never_trigger_a_retry():
    """검토 실측 오탐 표본 — 잡담에 "드릴게요"·"기능이 없어요"로 답해도 재시도하지 않는다(재시도는 도구를 강제한다)."""
    samples = [("음악 추천해줘", "잔잔한 재즈 추천해 드릴게요!"), ("응원해줘", "멜리사님, 응원해 드릴게요!"),
               ("칭찬 좀 해줘", "칭찬해 드릴게요!"), ("소리 없이 지켜줘", "조용히 지켜 드릴게요."),
               ("TV 꺼줘", "죄송해요, TV를 끄는 기능이 없어요."), ("불 좀 꺼줘", "저는 불을 끌 기능이 없어요.")]
    for user, reply in samples:
        g = done_guard.DoneGuard(user, jt.build_tools({}))
        assert not g.should_retry(reply, held=True), user


def test_forced_retry_result_must_match_the_requested_category():
    """강제 재시도가 부른 도구가 요청 카테고리 밖이면 받지 않는다 — 첫 답으로 되돌린다(요청 없는 도구 실행 방지)."""
    from types import SimpleNamespace as NS
    g = done_guard.DoneGuard("타이머 60초 맞춰줘", GLASS)
    assert g.accepts([NS(name="set_timer")])
    assert not g.accepts([NS(name="turn_off_display")])
    assert not g.accepts([NS(name="set_timer"), NS(name="media_control")])
    w = done_guard.DoneGuard("오늘 서울 날씨 어때?", GLASS)
    assert w.accepts([NS(name="web_search")]) and not w.accepts([NS(name="set_mute")])
