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



# ── 묶음 S13: 도구 단위 수용 · 기기 거절 · 불수용 꼬리 · 도구 뒤 2차 검사 ─────────────────────────────────────────────
from types import SimpleNamespace as _NS

GLASS_CLIENT = ["set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers", "cancel_timer", "notify",
                "get_datetime", "media_control", "get_now_playing", "set_volume", "get_volume", "set_mute", "set_brightness"]
GLASS_SUP = jt.build_tools({f"allow_{c}": c in ("timer", "media", "web", "system", "display") for c in jt.CATEGORIES
                            if c != "memory"} | {"supported_tools": GLASS_CLIENT})
PC = jt.build_tools({})


def _calls(*names):
    return [_NS(name=n) for n in names]


def _glass(user):
    return done_guard.DoneGuard(user, GLASS_SUP, supported=set(GLASS_CLIENT))


def test_accepts_only_the_requested_tools_not_the_whole_category():
    """강제 재시도 호출은 요청 대상 도구여야 한다 — 같은 카테고리라도 다른 도구(다크 모드 요청에 set_mute, 화면 끄기에 밝기 0)는 받지 않는다."""
    g = done_guard.DoneGuard("다크 모드 켜줘", PC)
    assert g.accepts(_calls("toggle_dark_mode"))
    assert not g.accepts(_calls("set_mute"))
    assert not done_guard.DoneGuard("화면 꺼줘", PC).accepts(_calls("set_brightness"))
    assert done_guard.DoneGuard("화면 꺼줘", PC).accepts(_calls("turn_off_display"))


def test_action_request_rejects_lookups_only():
    """행동 요청에 조회 도구(list_*·get_*)만 왔으면 행동은 일어나지 않는다 — 받지 않는다. 조회 요청이면 받는다."""
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    assert not g.accepts(_calls("list_timers"))
    assert g.accepts(_calls("set_timer"))
    assert g.accepts(_calls("list_timers", "set_timer"))
    assert done_guard.DoneGuard("타이머 목록 보여줘", PC).accepts(_calls("list_timers"))


def test_unknown_targets_fall_back_to_the_category_rule(monkeypatch):
    monkeypatch.setattr(done_guard.claims, "target_tools", lambda text: frozenset())
    g = done_guard.DoneGuard("타이머 60초 맞춰줘", PC)
    assert g.armed and g.accepts(_calls("set_alarm")) and not g.accepts(_calls("set_mute"))


def test_device_without_the_target_tools_skips_the_forced_retry():
    """supported_tools가 있고 대상 도구가 하나도 목록에 없으면 도구를 강제하지 않는다(엉뚱한 도구 실행 금지) — 거짓 완료·약속이면
    기기 거절 답으로 바꾸고, 맞는 거절이나 되묻는 답은 그대로 둔다."""
    for user in ("다크 모드 켜줘", "화면 꺼줘", "유튜브 열어줘", "메모장 켜줘"):
        g = _glass(user)
        assert g.armed and g.device_blocked, user
        assert not g.should_retry("기능이 없어요.", held=True)
        assert not g.should_retry("켰어요!", held=True)
    g = _glass("다크 모드 켜줘")
    assert g.device_reply("다크 모드 켰어요!", held=True) == "이 기기에서는 다크 모드 전환은 할 수 없어요. PC에서 말하면 돼요."
    assert g.device_reply("다크 모드 켜 드릴게요~", held=True)
    assert g.device_reply("네! <function=toggle_dark_mode>", held=True)
    assert g.device_reply("이 기기에서는 다크 모드는 바꿀 수 없어요. PC에서 말씀하시면 돼요!", held=True) is None
    assert g.device_reply("몇 시부터 켤까요?", held=True) is None
    assert g.device_reply("다크 모드 켰어요!", held=False) is None              # 이미 말로 나간 답은 바꿀 수 없다
    assert _glass("화면 꺼줘").device_reply("화면 껐어요!", held=True) == "이 기기에서는 화면 끄기는 할 수 없어요. PC에서 말하면 돼요."


def test_device_that_has_the_target_tools_still_retries():
    g = _glass("볼륨 40으로")
    assert g.armed and not g.device_blocked
    assert g.should_retry("볼륨 기능이 없어요.", held=True) and g.device_reply("볼륨 40으로 맞췄어요!", held=True) is None
    assert g.accepts(_calls("set_volume")) and not g.accepts(_calls("set_brightness"))


def test_without_supported_tools_the_device_rule_is_off():
    """supported_tools가 없으면(PC·구 클라) 기기 거절 판정은 끈다 — 카테고리가 꺼져 목록에 없으면 종전처럼 무장하지 않는다."""
    g = done_guard.DoneGuard("메모장 켜줘", GLASS)
    assert not g.armed and not g.device_blocked and g.device_reply("메모장 켰어요!", held=True) is None
    pc = done_guard.DoneGuard("다크 모드 켜줘", PC)
    assert pc.armed and not pc.device_blocked and pc.should_retry("다크 모드 켰어요!", held=True)


def test_note_on_restore_marks_a_restored_false_claim():
    """강제 재시도를 받지 않아 첫 답으로 되돌릴 때 — 완료·약속·글자 툴콜이었으면 꼬리를 붙인다(거절이면 붙이지 않는다)."""
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    assert g.note_on_restore("30초 타이머 맞춰놨어요!")
    assert g.note_on_restore("30초 잴게요! <function=set_timer>")
    assert not g.note_on_restore("타이머 기능이 없어요.")


def test_false_after_tools_marks_a_done_claim_without_a_successful_action():
    """도구가 돈 뒤 — 행동 요청인데 성공한 행동 도구가 없으면(조회만·실패) 마무리 답의 완료 주장에 꼬리(재시도는 없다)."""
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    assert g.false_after_tools("30초 타이머 맞춰놨어요!", [("list_timers", {}, True, None)])
    assert g.false_after_tools("30초 타이머 맞춰놨어요!", [("set_timer", {"seconds": 30}, False, "timeout")])
    assert not g.false_after_tools("30초 타이머 맞춰놨어요!", [("set_timer", {"seconds": 30}, True, None)])
    assert not g.false_after_tools("타이머를 못 맞췄어요, 다시 말해 주세요.", [("set_timer", {}, False, "timeout")])
    assert not done_guard.DoneGuard("타이머 30초 맞춰줘", PC, enabled=False).false_after_tools(
        "30초 타이머 맞춰놨어요!", [("list_timers", {}, True, None)])


def test_device_refusal_sentence_falls_back_to_a_generic_target():
    assert done_guard.device_refusal("다크 모드 켜줘") == "이 기기에서는 다크 모드 전환은 할 수 없어요. PC에서 말하면 돼요."
    assert done_guard.device_refusal("") == "이 기기에서는 그건 할 수 없어요. PC에서 말하면 돼요."


def test_lookup_first_actions_accept_a_lookup_only_forced_call():
    """조회부터 하는 게 자연스러운 행동(취소·삭제·"확인하고 맞춰줘")은 강제 재시도에 조회 도구만 와도 받는다 — 학습 데이터의 올바른
    첫 호출(list_timers → cancel_timer, get_volume → set_volume)을 막지 않는다. 그 뒤 완료 주장은 2차 검사가 본다."""
    assert done_guard.DoneGuard("타이머 취소해줘", PC).accepts(_calls("list_timers"))
    assert done_guard.DoneGuard("볼륨 확인하고 30으로 맞춰줘", PC).accepts(_calls("get_volume"))
    assert done_guard.DoneGuard("창 목록 보고 메모장 창 닫아줘", PC).accepts(_calls("list_windows"))
    assert not done_guard.DoneGuard("타이머 30초 맞춰줘", PC).accepts(_calls("list_timers"))


def test_still_false_after_retry_also_marks_a_text_tool_call_again():
    """다시 불러도 읽지 못한 툴콜 글자로 끝나면 실행된 것은 없다 — 꼬리를 붙인다."""
    g = done_guard.DoneGuard("고마워", GLASS)
    g.mark_retried()
    assert g.still_false("<function=set_timer>")
    assert not done_guard.DoneGuard("고마워", GLASS).still_false("<function=set_timer>")    # 재시도 전에는 아니다


def test_device_reply_corrects_a_refusal_that_asks_to_turn_on_jarvis_mode():
    """자비스 턴에서 "자비스 모드를 켜 주시면"은 틀린 거절이다(이미 자비스 모드) — 기기 거절 답으로 바로잡는다(안경 재검토 g4)."""
    g = _glass("메모장 켜줘")
    wrong = "앗, 지금 모드에서는 제가 컴퓨터 프로그램을 직접 실행할 수가 없어요. 자비스 모드를 켜 주시면 열어 드릴 수 있어요."
    assert g.device_reply(wrong, held=True) == done_guard.device_refusal("메모장 켜줘")



def test_device_rule_needs_the_device_to_lack_the_tool_not_just_the_settings():
    """기기 거절은 클라가 그 도구를 실행하지 못할 때만이다 — 사용자가 카테고리를 꺼서(설정) 목록에 없는 것은 기기 탓이 아니다(종전처럼
    무장하지 않는다). 서버 실행 도구(기억)만 대상인 요청도 기기 거절이 아니다."""
    off = jt.build_tools({f"allow_{c}": c in ("timer", "media", "web", "display") for c in jt.CATEGORIES if c != "memory"}
                         | {"supported_tools": GLASS_CLIENT})
    g = done_guard.DoneGuard("볼륨 40으로", off, supported=set(GLASS_CLIENT))
    assert not g.device_blocked and not g.armed
    no_memory = jt.build_tools({f"allow_{c}": c in ("timer", "media", "web", "system", "display") for c in jt.CATEGORIES}
                               | {"supported_tools": GLASS_CLIENT})
    m = done_guard.DoneGuard("내 생일 9월 14일이야 기억해줘", no_memory, supported=set(GLASS_CLIENT))
    assert not m.device_blocked
