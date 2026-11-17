# 요일 반복 관문(Core/jarvis/repeat_guard) — 사용자가 말한 요일과 repeat가 어긋난 예약을 되돌리는가, 애매하면 건드리지 않는가.
# 점검 2026-11-17 T3: "화요일이랑 목요일 저녁 8시마다"에 repeat=weekdays를 넣고 "화요일과 목요일마다"라고 말했다(고친 뒤에도 6번 중 1번).
import pytest

from Core.jarvis import repeat_guard as rg


@pytest.mark.parametrize("text, days", [
    ("화요일이랑 목요일 저녁 8시마다 영어 공부하라고 알려줘", {"tue", "thu"}),
    ("월수금 아침 7시에 운동 알람 맞춰줘", {"mon", "wed", "fri"}),
    ("화목 저녁 8시마다 알려줘", {"tue", "thu"}),
    ("토일 아침 10시에 청소하라고 알려줘", {"sat", "sun"}),
    ("평일이랑 토요일 아침 8시에 깨워줘", {"mon", "tue", "wed", "thu", "fri", "sat"}),
    ("주말이랑 수요일마다 알려줘", {"wed", "sat", "sun"}),
    ("금요일 저녁마다 회식 알려줘", {"fri"}),
])
def test_said_days_reads_named_and_compact_days(text, days):
    assert rg.said_days(text) == frozenset(days)


@pytest.mark.parametrize("text", [
    "평일 아침 8시마다 출근 준비하라고 알려줘",        # 요일을 콕 집지 않았다
    "주말마다 아침 10시에 청소하라고 알려줘",
    "매일 아침 7시 알람",
    "월요일부터 금요일까지 아침 7시에 깨워줘",          # 범위는 보지 않는다
    "금일 오후 3시에 알려줘",                          # '금일' = 오늘
    "화목한 분위기로 7시에 알려줘",
    "내일 9시에 알람",
    "", None,
])
def test_said_days_is_empty_when_unsure(text):
    assert rg.said_days(text) == frozenset()


def test_repeat_days_only_for_day_picking_values():
    assert rg.repeat_days("weekdays") == frozenset({"mon", "tue", "wed", "thu", "fri"})
    assert rg.repeat_days("weekends") == frozenset({"sat", "sun"})
    assert rg.repeat_days("daily") == frozenset(rg._ORDER)
    assert rg.repeat_days("Tue, Thu") == frozenset({"tue", "thu"})
    assert rg.repeat_days("화,목") == frozenset({"tue", "thu"})
    for value in (None, "", "none", "weekly", "monthly", "mon,funday"):
        assert rg.repeat_days(value) is None


def test_check_refuses_days_the_user_did_not_say():
    text = "화요일이랑 목요일 저녁 8시마다 영어 공부하라고 알려줘"
    refused = rg.check("add_reminder", {"datetime": "2026-11-17 20:00", "text": "영어", "repeat": "weekdays"}, text)
    assert refused["ok"] is False and refused["error"] == "repeat_mismatch"
    assert "repeat='tue,thu'" in refused["output"]
    assert rg.check("set_alarm", {"time": "07:00", "repeat": "mon,wed,fri"}, text)["error"] == "repeat_mismatch"  # 예시를 베낀 경우
    assert rg.check("set_alarm", {"time": "10:00", "repeat": "weekly"}, "주말이랑 수요일마다 알려줘") is None


def test_check_passes_matching_or_unjudgeable_calls():
    text = "화요일이랑 목요일 저녁 8시마다 영어 공부하라고 알려줘"
    assert rg.check("add_reminder", {"datetime": "2026-11-17 20:00", "text": "영어", "repeat": "tue,thu"}, text) is None
    assert rg.check("add_reminder", {"datetime": "2026-11-17 20:00", "text": "영어", "repeat": "Thu,Tue"}, text) is None
    # 한 번짜리·weekly는 보지 않는다("다음 주 금요일 오후 2시에 알려줘", 요일마다 따로 건 매주 예약)
    assert rg.check("add_reminder", {"datetime": "2026-11-27 14:00", "text": "병원"}, "다음 주 금요일 오후 2시에 병원 예약 알려줘") is None
    assert rg.check("add_reminder", {"datetime": "2026-11-17 20:00", "text": "영어", "repeat": "weekly"}, text) is None
    # 요일을 콕 집지 않은 요청, 다른 도구, 발화를 모를 때
    assert rg.check("set_alarm", {"time": "08:00", "repeat": "weekdays"}, "평일 아침 8시마다 알람") is None
    assert rg.check("set_timer", {"seconds": 60, "repeat": True}, text) is None
    assert rg.check("set_alarm", {"time": "08:00", "repeat": "weekdays"}, "") is None
    assert rg.check("set_alarm", {"time": "10:00", "repeat": "weekends"}, "토요일 일요일 아침 10시마다 알람") is None


def test_turn_precheck_uses_the_users_words():
    """턴 표식(_TurnTag.user_text)에 실린 사용자 발화로 판정한다 — 표식이 없거나 발화가 비면 건드리지 않는다."""
    from types import SimpleNamespace

    from Core.jarvis import turn

    tag = turn._TurnTag("r1")
    tag.user_text = "화요일이랑 목요일 저녁 8시마다 영어 공부하라고 알려줘"
    call = SimpleNamespace(name="add_reminder", args={"datetime": "2026-11-17 20:00", "text": "영어", "repeat": "weekdays"})
    ctx = SimpleNamespace(tag=tag, jarvis={})
    assert turn._precheck(call, ctx)["error"] == "repeat_mismatch"
    call.args["repeat"] = "tue,thu"
    assert turn._precheck(call, ctx) is None
    call.args["repeat"] = "weekdays"
    assert turn._precheck(call, SimpleNamespace(tag=turn._TurnTag(), jarvis={})) is None
    assert turn._precheck(call, SimpleNamespace(tag=None, jarvis={})) is None
