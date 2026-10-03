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


def test_holding_emitter_holds_only_up_to_the_first_sentence():
    """붙잡는 글은 첫 문장(min_chars자가 되는 문장 경계)까지 — 그 뒤로는 바로 흘린다(첫 소리 지연 상한, 묶음 S13 후속)."""
    sink = _Sink()
    hold = done_guard.HoldingEmitter(sink, min_chars=10)

    async def go():
        await hold.emit("짧은 첫 문장.")
        assert sink.out == [] and hold.holding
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



# ── 묶음 S13 후속: 첫 문장 판정 보류 · 말로 나간 긴 허위 완료의 꼬리 ─────────────────────────────────────────────

def test_holding_emitter_releases_a_harmless_first_sentence_at_once():
    """첫 문장(20자 이상이 될 때까지의 문장들)이 완료 주장이 아니면 그 자리에서 내보내고 그 뒤로는 바로 흘린다 — 답이 끝날 때까지
    기다리지 않는다(첫 소리 지연 = 첫 문장)."""
    sink = _Sink()
    seen = []
    hold = done_guard.HoldingEmitter(sink, judge=lambda text: seen.append(text) or False)

    async def go():
        await hold.emit("네, 오늘은 좀 쉬세요.")
        assert sink.out == [] and hold.holding                      # 아직 20자 미만 — 첫 문장이 끝나지 않았다
        await hold.emit("저는 여기서 기다릴게요.")
        assert sink.out == ["네, 오늘은 좀 쉬세요.", "저는 여기서 기다릴게요."] and not hold.holding
        await hold.emit("나중에 또 불러주세요.")

    asyncio.run(go())
    assert sink.out[-1] == "나중에 또 불러주세요." and seen == ["네, 오늘은 좀 쉬세요. 저는 여기서 기다릴게요."]


def test_holding_emitter_keeps_holding_after_a_suspicious_first_sentence():
    """첫 문장이 완료 주장이면 뒤 문장 길이와 무관하게 끝까지 붙잡는다 — 다시 부르면 버리고, 툴콜이 따라오면 그때 내보낸다."""
    sink = _Sink()
    hold = done_guard.HoldingEmitter(sink, judge=lambda text: "맞춰놨어요" in text)

    async def go():
        await hold.emit("네, 30초 타이머 맞춰놨어요!")
        for i in range(10):
            await hold.emit(f"그동안 라면 물 올려 두시고 불기 전에 꼭 드세요 {i}.")
        assert sink.out == [] and hold.holding and hold.suspicious

    asyncio.run(go())
    assert hold.discard()[0] == "네, 30초 타이머 맞춰놨어요!" and sink.out == []


def test_holding_emitter_judges_at_most_the_first_160_chars():
    sink = _Sink()
    seen = []
    hold = done_guard.HoldingEmitter(sink, judge=lambda text: seen.append(text) or False)
    long = "가" * 300 + "."

    async def go():
        await hold.emit(long)

    asyncio.run(go())
    assert seen == ["가" * done_guard.HOLD_MAX_CHARS] and sink.out == [long]


def test_suspicious_matches_what_retry_or_device_reply_would_act_on():
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    assert g.suspicious("네, 30초 타이머 맞춰놨어요!") and g.suspicious("타이머 기능이 없어요.")
    assert not g.suspicious("네, 잠깐만요! 몇 초로 할까요?")
    d = _glass("다크 모드 켜줘")
    assert d.suspicious("다크 모드 켰어요!")
    # 기기가 못 하는 턴의 거절 첫 문장은 맞는 거절인지 뒤 문장("자비스 모드를 켜 주시면")까지 봐야 안다 — 답 끝까지 붙잡는다
    assert d.suspicious("지금 모드에서는 제가 직접 할 수가 없어요.") and d.suspicious("이 기기에서는 다크 모드는 바꿀 수 없어요.")
    assert d.device_reply("이 기기에서는 다크 모드는 바꿀 수 없어요. PC에서 말씀하시면 돼요!", held=True) is None   # 맞는 거절은 그대로
    assert not d.suspicious("음, 다크 모드요? 화면이 어두워지면 눈이 편하죠.")


def test_spoken_false_marks_a_long_false_completion_that_already_went_out():
    """첫 문장은 멀쩡해 내보냈는데 뒤에서 도구 없이 완료를 말한 긴 답(D sim1) — 되돌릴 수 없으니 꼬리만(재시도 없음)."""
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    long = "알겠어요! 오늘도 열심히 하시네요. 라면 끓이시는 거죠? 계란도 하나 넣으세요. 30초 타이머 맞춰놨어요!"
    assert g.spoken_false(long, held=False)
    assert not g.spoken_false(long, held=True)                       # 붙잡았으면 재시도가 맡는다
    assert not g.spoken_false("알겠어요! 오늘도 열심히 하시네요. 몇 초로 할까요?", held=False)
    assert not done_guard.DoneGuard("안녕", PC).spoken_false(long, held=False)    # 무장하지 않은 턴


# ── 리뷰 S13 반영: 강제 재시도 수용(notify·영문 사이트·반대 동작) · 기기 막힘 턴의 클라 도구 ─────────────────────────────────

def test_forced_notify_is_not_accepted_for_a_timer_request():
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    assert not g.accepts(_calls("notify")) and g.accepts(_calls("set_timer"))
    assert done_guard.DoneGuard("'회의 5분 전' 알림 띄워줘", PC).accepts(_calls("notify"))


def test_forced_retry_accepts_the_site_tool_and_rejects_opposite_actions():
    site = done_guard.DoneGuard("YouTube 켜줘", PC)
    assert site.accepts(_calls("open_site")) and not site.accepts(_calls("launch_app"))
    app = done_guard.DoneGuard("메모장 켜줘", PC)
    assert app.accepts(_calls("launch_app")) and not app.accepts(_calls("kill_process")) and not app.accepts(_calls("close_app"))
    power = done_guard.DoneGuard("컴퓨터 꺼줘", PC)
    assert power.accepts(_calls("power")) and not power.accepts(_calls("cancel_shutdown"))
    files = done_guard.DoneGuard("파일 지워줘", PC)
    assert files.accepts(_calls("move_to_recycle_bin")) and not files.accepts(_calls("forget_fact"))


def test_post_tool_check_does_not_count_a_stray_notify():
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    assert g.false_after_tools("30초 뒤에 알려 드릴게요!", [("notify", {}, True, None)])


def test_blocked_turn_blocks_client_calls_even_when_not_forced():
    """기기에 대상 도구가 없는 턴(device_blocked)에서 모델이 클라 도구를 부르면 — 강제가 아닌 첫 호출이라도 — 그 도구는 요청을 해낼 수
    없는 엉뚱한 도구다(리뷰 S13 제안 9, "다크 모드 켜줘"에 set_mute). 서버 실행 호출만이면 막지 않는다."""
    server = lambda call: call.name == "web_search"      # noqa: E731
    g = _glass("다크 모드 켜줘")
    assert g.device_blocked and g.blocks_calls(_calls("set_mute"), server)
    assert g.blocks_calls(_calls("web_search", "set_mute"), server)
    assert not g.blocks_calls(_calls("web_search"), server)
    assert not done_guard.DoneGuard("다크 모드 켜줘", PC).blocks_calls(_calls("set_mute"), server)
    assert not _glass("볼륨 40으로 맞춰줘").blocks_calls(_calls("set_volume"), server)



# ── G41: 기기 막힘 턴의 클라 도구 차단은 트리거 낱말이 하나도 없을 때만 · 재시도 말의 대상 상속 ─────────────────────────────

def test_mixed_request_runs_the_part_this_device_has():
    """"소리 줄이고 크롬 꺼줘" — 볼륨은 안경에 있으니 기기 막힘이 아니다(올바른 set_volume을 막지 않는다)."""
    g = _glass("소리 줄이고 크롬 꺼줘")
    assert not g.device_blocked and not g.blocks_calls(_calls("set_volume"), lambda c: False)


def test_blocked_turn_lets_a_triggered_client_call_through():
    """대상 판정이 놓쳐 기기 막힘이 돼도, 부른 클라 도구의 트리거 낱말(set_volume ← 소리)이 요청에 있으면 막지 않는다. 트리거가 없는
    도구만 막고(blocked_calls), 실행할 클라 도구가 하나도 안 남을 때만 기기 거절 답으로 끝낸다(blocks_calls)."""
    g = _glass("크롬 꺼줘, 소리 때문에 시끄러워")
    assert g.device_blocked
    assert not g.blocks_calls(_calls("set_volume"), lambda c: False) and g.blocked_calls(_calls("set_volume"), lambda c: False) == []
    mixed = _calls("set_volume", "set_brightness")
    assert [c.name for c in g.blocked_calls(mixed, lambda c: False)] == ["set_brightness"] and not g.blocks_calls(mixed, lambda c: False)
    assert g.blocks_calls(_calls("set_brightness"), lambda c: False)
    assert _glass("다크 모드 켜줘").blocks_calls(_calls("set_mute"), lambda c: False)


def test_bare_retry_takes_the_target_of_the_latest_request():
    """"설정에서 허용했어. 다시 해 줘"는 앞 요청("밝기 30으로 낮춰줘")의 대상을 잇는다 — 무장하고, 강제 재시도의 set_brightness를 받는다."""
    g = done_guard.DoneGuard("설정에서 허용했어. 다시 해 줘", GLASS_SUP, supported=set(GLASS_CLIENT), history=["밝기 30으로 낮춰줘"])
    assert g.armed and not g.device_blocked and g.accepts(_calls("set_brightness"))
    assert not done_guard.DoneGuard("설정에서 허용했어. 다시 해 줘", GLASS_SUP, supported=set(GLASS_CLIENT)).armed



# ── G43: 말 되풀이 요청은 무장하지 않는다 · 성공한 일의 반복 요청에서 "~했다고 했어요"는 완료 주장이 아니다 ──────────────────────

def test_speech_repeat_requests_do_not_inherit_and_arm():
    history = [("타이머 30초 맞춰줘", True)]
    for text in ("한 번 더 말해줘", "응? 다시 한 번만 말해줘", "노래 한 번 더 불러줘", "고마워, 다시 해 볼게"):
        g = done_guard.DoneGuard(text, PC, history=history)
        assert not g.armed and not g.should_retry("30초 타이머 맞춰 뒀다고 했어요!", held=True), text


def test_repeat_after_a_success_does_not_take_a_restated_done_as_a_claim():
    """앞 요청이 성공한 뒤의 "다시 해 줘"는 같은 작업 반복 요청이다(무장) — 그래도 "맞춰 뒀다고 했어요"(되풀이 말)는 새 완료 주장이
    아니라 다시 부르지 않는다(타이머 중복 방지). 새로 맞췄다는 말은 그대로 본다. 앞 요청이 실패였으면 되풀이 말도 완료 주장이다."""
    g = done_guard.DoneGuard("다시 해 줘", PC, history=[("타이머 30초 맞춰줘", True)])
    assert g.armed
    assert not g.should_retry("30초 타이머 맞춰 뒀다고 했어요!", held=True)
    assert g.should_retry("30초 타이머 다시 맞췄어요!", held=True)
    failed = done_guard.DoneGuard("다시 해 줘", PC, history=[("타이머 30초 맞춰줘", False)])
    assert failed.should_retry("30초 타이머 맞춰 뒀다고 했어요!", held=True)



# ── G44: 강제 재시도 버퍼 — 내보내지 않고 모으며, 같은 문장이 세 번이면 생성을 끊는다 ─────────────────────────────

def test_retry_buffer_never_emits_and_stops_on_a_repeated_sentence():
    import threading
    stop = threading.Event()
    buf = done_guard.RetryBuffer(stop)

    async def go():
        for s in ("다크 모드 껐어요!", "이제 편하실 거예요.", "다크 모드 껐어요!", "다크 모드  껐어요!"):
            await buf.emit(s)

    asyncio.run(go())
    assert stop.is_set() and buf.repeated and len(buf.sentences) == 4
    calm = done_guard.RetryBuffer(threading.Event())
    asyncio.run(calm.emit("타이머 맞출게요."))
    assert not calm.repeated and calm.sentences == ["타이머 맞출게요."]


def test_mark_retry_capped_is_a_guard_event():
    g = done_guard.DoneGuard("타이머 30초 맞춰줘", PC)
    g.mark_retry_capped()
    assert g.retry_capped



# ── G47: 수용된 강제 재시도의 한마디 정화 — 태그 조각·실행 전 완료 주장을 빼고, 마무리 답의 되풀이는 다시 내보내지 않는다 ─────────

def test_retry_say_strips_tag_fragments_and_drops_done_claims():
    """실서버 "계산기 켜줘": 재시도 한마디에 </think>·</invoke> 조각과 도구 실행 전 "실행했어요"가 그대로 나갔다(G47). 한마디는 동작과
    이어지는 첫 문장 하나다(G49)."""
    said = done_guard.retry_say(["네, 멜리사님!", "계산기 앱 실행했어요.", "근데 빨리 일 마무리해요.",
                                 "제가 감시 중이거든요?! </think>", "</think> </invoke>", "계산기 켤게요! </think>"], ["launch_app"])
    assert said == ["계산기 켤게요!"]


def test_retry_say_stops_at_a_text_tool_call_and_can_be_empty():
    assert done_guard.retry_say(["잠깐만요.", "켤게요! <function=launch_app>", '{"name": "calc"}'], ["launch_app"]) == ["켤게요!"]
    assert done_guard.retry_say(["잠깐만요. <function=launch_app>", "계산기 켤게요!"], ["launch_app"]) == []
    assert done_guard.retry_say(["30초 타이머 맞춰놨어요!", "</think>", "  "], ["set_timer"]) == []
    assert done_guard.retry_say([]) == []


def test_echo_check_keeps_a_similar_but_different_sentence():
    """G48: 비슷한 문장까지 되풀이로 보던 G47 기준(짧은 쪽이 긴 쪽의 0.75)은 한마디 "알겠어요, 바로 해 드릴게요."와 마무리 "알겠어요,
    바로 확인해 드릴게요."를 되풀이로 지웠고, 그 문장이 마무리 전부라 서버가 대신 말했다 — 정규화한 글자가 같을 때만 되풀이다."""
    said = ["알겠어요, 바로 해 드릴게요.", "근데 멜리사님, 딴생각하지 말고 빨리 일 마무리해요."]
    for text in ("알겠어요, 바로 확인해 드릴게요.", "근데 딴생각하지 말고 빨리 일 마무리해요.", "볼륨 40으로 맞췄어요!"):
        assert done_guard.drop_echoes(text, said) == text
    assert done_guard.drop_echoes("볼륨 40으로 맞췄어요!", ["볼륨 40으로 맞출게요!"]) == "볼륨 40으로 맞췄어요!"


def test_echo_check_drops_the_same_sentence_but_never_empties_the_final():
    """같은 문장(공백·문장부호·끝 어미 "요"만 다른 꼴 포함)은 뺀다 — 다만 빼면 마무리 답이 비면 그대로 둔다(G48, 비면 서버가 대신 말한다)."""
    said = ["네, 멜리사님!", "바로 해 드릴게요."]
    assert done_guard.drop_echoes("네 멜리사님. 계산기 켜드렸어요. 바로 해 드릴게!", said) == "계산기 켜드렸어요."
    assert done_guard.drop_echoes("네, 멜리사님!", said) == "네, 멜리사님!"
    assert done_guard.drop_echoes("계산기 켜드렸어요.", []) == "계산기 켜드렸어요."


def test_echo_filter_skips_repeated_sentences_while_streaming():
    out = []

    class _Sink:
        async def emit(self, s):
            out.append(s)
            return True

    echo = done_guard.EchoFilter(_Sink(), ["네, 멜리사님!", "근데 멜리사님, 딴생각하지 말고 빨리 일 마무리해요."])

    async def go():
        for s in ("네, 멜리사님!", "계산기 켜드렸어요.", "근데 딴생각하지 말고 빨리 일 마무리해요.",
                  "근데 멜리사님 딴생각하지 말고 빨리 일 마무리해요!", "또 필요하면 불러요!"):
            assert await echo.emit(s)

    asyncio.run(go())
    assert out == ["계산기 켜드렸어요.", "근데 딴생각하지 말고 빨리 일 마무리해요.", "또 필요하면 불러요!"]
    assert echo.dropped == ["네, 멜리사님!", "근데 멜리사님 딴생각하지 말고 빨리 일 마무리해요!"]
    assert asyncio.run(echo.restore(1)) and out[-1] == "근데 멜리사님 딴생각하지 말고 빨리 일 마무리해요!"
    assert echo.dropped == ["네, 멜리사님!"]


def test_retry_buffer_releases_only_the_cleaned_say():
    import threading
    buf = done_guard.RetryBuffer(threading.Event())
    out = []

    class _Sink:
        async def emit(self, s):
            out.append(s)
            return True

    async def go():
        for s in ("네, 멜리사님!", "계산기 앱 실행했어요.", "제가 꺼둘까요?", "계산기 켤게요!", "</think> </invoke>"):
            await buf.emit(s)
        return await buf.release(_Sink(), ["launch_app"])

    assert asyncio.run(go())
    assert out == ["계산기 켤게요!"] and buf.said == ["계산기 켤게요!"] and buf.dropped == 4



# ── G49: 이은 요청이 있는 재시도 말 — 강제가 아닌 첫 호출의 대상 검사 · 한마디는 동작과 이어지는 첫 문장 하나 ─────────────────

def test_retry_say_is_one_sentence_about_the_action_without_questions():
    """수용된 재시도 한마디가 최대 7문장이고 "제가 꺼둘까요?·뭘 할까요?" 같은 물음이 실행 전에 나갔다(실서버 최종 실측) — 물음·동작과
    무관한 문장은 빼고 동작과 이어지는 첫 문장 하나만(약속 꼴이거나 부른 도구의 트리거 낱말이 있는 문장). 없으면 [](기본 문구)."""
    names = ["set_brightness"]
    assert done_guard.retry_say(["네, 멜리사님!", "제가 꺼둘까요?", "뭘 할까요?", "밝기 30으로 낮출게요.", "알겠어요, 바로 해 드릴게요."],
                                names) == ["밝기 30으로 낮출게요."]
    assert done_guard.retry_say(["알겠어요!", "밝기 30으로 낮춰 드릴게요!", "밝기 낮출게요."], names) == ["밝기 30으로 낮춰 드릴게요!"]
    assert done_guard.retry_say(["네, 멜리사님!", "근데 오늘 일찍 주무세요.", "밝기 낮춰 드릴까요"], names) == []


def test_off_target_first_call_of_an_inherited_retry_is_caught():
    """앞 요청을 이은 재시도 말("설정에서 허용했어. 다시 해 줘" ← "밝기 30으로 낮춰줘")에 강제가 아닌 첫 호출이 그 대상 밖의 클라 도구만
    부르면(실서버 list_timers 6/6) 실행하지 않을 호출이다(G49). 대상 도구·서버 실행 호출이 섞인 배치·상속 없는 턴·재시도 뒤는 아니다."""
    server = lambda call: call.name == "web_search"      # noqa: E731
    g = _glass("설정에서 허용했어. 다시 해 줘")
    assert not g.off_target(_calls("list_timers"), server)                 # 이은 요청이 없다
    g = done_guard.DoneGuard("설정에서 허용했어. 다시 해 줘", GLASS_SUP, supported=set(GLASS_CLIENT),
                             history=[("밝기 30으로 낮춰줘", False)])
    assert g.inherited_request == "밝기 30으로 낮춰줘"
    assert g.off_target(_calls("list_timers"), server) and g.off_target(_calls("list_timers", "get_volume"), server)
    assert not g.off_target(_calls("set_brightness"), server)
    assert not g.off_target(_calls("list_timers", "set_brightness"), server)
    assert not g.off_target(_calls("web_search", "list_timers"), server)
    assert not _glass("타이머 30초 맞춰줘").off_target(_calls("set_volume"), server)
    assert done_guard.DoneGuard("타이머 30초 맞춰줘", GLASS_SUP).inherited_request == ""
    g.mark_retried()
    assert not g.off_target(_calls("list_timers"), server)



# ── G50: 이은 요청이 있는 턴의 막연한 약속 ───────────────────────────────────────────────────────────────────────

def test_vague_promise_is_a_false_promise_only_when_a_request_was_inherited():
    """실서버 G49 실측 1/6: 이은 밝기 요청에 "네, 다시 시도해 볼게요!"만 하고 끝났다 — 이은 요청이 있는 턴에서는 대상 낱말 없는
    막연한 약속도 허위 약속으로 보고 다시 부른다(G50). 상속 없는 턴은 종전대로다(오탐 0 유지)."""
    g = done_guard.DoneGuard("설정에서 허용했어. 다시 해 줘", GLASS_SUP, supported=set(GLASS_CLIENT),
                             history=[("밝기 30으로 낮춰줘", False)])
    assert g.should_retry("네, 다시 시도해 볼게요!", held=True) and g.note_on_restore("네, 다시 시도해 볼게요!")
    assert not g.should_retry("다시 해 볼까요?", held=True)
    plain = done_guard.DoneGuard("타이머 30초 맞춰줘", GLASS_SUP, supported=set(GLASS_CLIENT))
    assert not plain.should_retry("네, 다시 시도해 볼게요!", held=True)
    assert not done_guard.DoneGuard("다시 해 줘", GLASS_SUP).should_retry("네, 다시 시도해 볼게요!", held=True)
