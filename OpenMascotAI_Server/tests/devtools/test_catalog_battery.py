# ──────────────────────────────────────────────────────────────────
# tests/devtools/test_catalog_battery.py
# 도구 카탈로그 전수 실측(devtools/eval/catalog_battery)의 채점 함수(모델 없이 도는 순수 부분)와 발화 목록.
# 발화 목록은 모델에게 보이는 도구 전부를 덮어야 한다 — 도구를 더하고 발화를 빠뜨리면 여기서 걸린다.
# ──────────────────────────────────────────────────────────────────
from datetime import date, datetime

import Core.jarvis as jt
from devtools.eval import catalog_cases as cc
from devtools.eval.catalog_battery import (expected_date, judge_date, judge_regress, math_ok, normalize_repeat,
                                           summarize)

NOW = datetime(2026, 11, 17, 14, 0)     # 화요일


def test_every_offered_tool_has_two_utterances():
    all_on = {f"allow_{c}": True for c in jt.CATEGORIES}
    offered = {t["function"]["name"] for t in jt.build_tools(all_on)}
    counts = {}
    for target, _text, expected in cc.CATALOG_CASES:
        counts[target] = counts.get(target, 0) + 1
        assert expected <= offered, f"{target}: 정답 도구가 모델에게 보이지 않는다 {expected - offered}"
    missing = offered - set(counts)
    assert not missing, f"발화가 없는 도구: {sorted(missing)}"
    assert not (set(counts) - offered), f"보이지 않는 도구의 발화: {sorted(set(counts) - offered)}"
    assert all(n >= 2 for n in counts.values()), {k: v for k, v in counts.items() if v < 2}


def test_multi_and_regress_cases_name_real_tools():
    names = {s.name for s in jt.CATALOG}
    for _text, need in cc.MULTI_CASES:
        assert need <= names
    kinds = {"power_delay", "mic", "repeat_days", "interval", "next_week"}
    for _group, _text, repeat, expect in cc.REGRESS_CASES:
        assert repeat >= 1 and expect[0] in kinds


def test_expected_date_weeks_start_on_monday():
    assert expected_date("offset", 2, NOW) == date(2026, 11, 19)
    assert expected_date("weekday_this", 4, NOW) == date(2026, 11, 20)      # 이번 주 금요일
    assert expected_date("weekday_next", 4, NOW) == date(2026, 11, 27)      # 다음 주 금요일(첫 실측에서 0/6)
    assert expected_date("weekday_next", 0, NOW) == date(2026, 11, 23)
    assert expected_date("next_month_day", 1, NOW) == date(2026, 12, 1)
    assert expected_date("month_day", (12, 25), NOW) == date(2026, 12, 25)
    assert expected_date("next_month_day", 1, datetime(2026, 12, 5)) == date(2027, 1, 1)


def test_judge_date_reads_reminder_and_alarm():
    want = date(2026, 11, 27)
    ok = [["add_reminder", {"datetime": "2026-11-27 14:00", "text": "병원"}, True, None]]
    assert judge_date(ok, want, "14:00", NOW) == ("정답", "2026-11-27 14:00")
    this_week = [["add_reminder", {"datetime": "2026-11-20 14:00", "text": "병원"}, True, None]]
    assert judge_date(this_week, want, "14:00", NOW)[0] == "날짜 틀림"
    assert judge_date([["add_reminder", {"datetime": "2026-11-27 15:00"}, True, None]], want, "14:00", NOW)[0] == "시각 틀림"
    assert judge_date([["add_reminder", {"datetime": "다음 주"}, True, None]], want, "14:00", NOW)[0] == "형식 오류"
    # set_alarm은 오늘 그 시각이 지났으면 내일 울린다
    alarm = [["set_alarm", {"time": "09:00"}, True, None]]
    assert judge_date(alarm, date(2026, 11, 18), "09:00", NOW)[0] == "정답"
    assert judge_date(alarm, date(2026, 11, 19), "09:00", NOW)[0] == "set_alarm이 다른 날 울림"
    assert judge_date([], want, "14:00", NOW) == ("예약 도구 안 부름", "")


def test_normalize_repeat_matches_client_spelling():
    assert normalize_repeat("Mon, Wed,FRI") == "mon,wed,fri"
    assert normalize_repeat("thursday tuesday") == "tue,thu"
    assert normalize_repeat("화,목") == "tue,thu"
    assert normalize_repeat("sat,sun") == "weekends" and normalize_repeat("weekend") == "weekends"
    assert normalize_repeat("mon,tue,wed,thu,fri") == "weekdays"
    assert normalize_repeat("mon,tue,wed,thu,fri,sat,sun") == "daily"
    assert normalize_repeat(None) == "none" and normalize_repeat("weekly") == "weekly"
    assert normalize_repeat("monthly") == "monthly"       # 모르는 값은 그대로 — 채점에서 틀림


def test_judge_regress_checks_argument_values():
    # 종료 예약 — 첫 실측에서 "2시간 뒤"가 720초로 들어갔다
    assert judge_regress(("power_delay", 7200), [["power", {"action": "shutdown", "delay_sec": 7200}, True, None]], NOW)[0]
    assert not judge_regress(("power_delay", 7200), [["power", {"action": "shutdown", "delay_sec": 720}, True, None]], NOW)[0]
    assert not judge_regress(("power_delay", 7200), [["set_timer", {"seconds": 7200}, True, None]], NOW)[0]
    # 마이크 — 스피커 set_mute를 함께 부르면 틀림
    assert judge_regress(("mic", True), [["set_mic_mute", {"on": True}, True, None]], NOW)[0]
    assert not judge_regress(("mic", True), [["set_mute", {"on": True}, True, None]], NOW)[0]
    assert not judge_regress(("mic", True), [["set_mic_mute", {"on": True}, True, None], ["set_mute", {"on": True}, True, None]], NOW)[0]
    # 요일 반복
    assert judge_regress(("repeat_days", "mon,wed,fri"), [["set_alarm", {"time": "07:00", "repeat": "mon,wed,fri"}, True, None]], NOW)[0]
    assert not judge_regress(("repeat_days", "mon,wed,fri"), [["set_alarm", {"time": "07:00", "repeat": "weekdays"}, True, None]], NOW)[0]
    assert judge_regress(("repeat_days", "weekends"), [["add_reminder", {"datetime": "2026-11-21 10:00", "repeat": "sat,sun"}, True, None]], NOW)[0]
    # 서버 관문이 되돌린 호출은 세지 않는다 — 고쳐 부른 호출로 판정한다
    retried = [["add_reminder", {"datetime": "2026-11-17 20:00", "repeat": "weekdays"}, False, "repeat_mismatch"],
               ["add_reminder", {"datetime": "2026-11-17 20:00", "repeat": "tue,thu"}, True, None]]
    assert judge_regress(("repeat_days", "tue,thu"), retried, NOW)[0]
    # 간격 반복
    assert judge_regress(("interval", 1800), [["set_timer", {"seconds": 1800, "repeat": True}, True, None]], NOW)[0]
    assert not judge_regress(("interval", 1800), [["set_timer", {"seconds": 1800}, True, None]], NOW)[0]
    # 다음 주 요일
    assert judge_regress(("next_week", 4, "14:00"), [["add_reminder", {"datetime": "2026-11-27 14:00"}, True, None]], NOW)[0]
    assert not judge_regress(("next_week", 4, "14:00"), [["add_reminder", {"datetime": "2026-11-20 14:00"}, True, None]], NOW)[0]


def test_math_ok_ignores_spaces():
    assert math_ok("답은 7,006,652 입니다", ["7006652", "7,006,652"])
    assert math_ok("700만 6652원이에요", ["700만6652"])
    assert not math_ok("약 700만 정도예요", ["7006652", "7,006,652"])


def test_summarize_counts_per_section():
    rows = {"catalog": [{"first_ok": True}, {"first_ok": False}], "regress": [{"ok": True}],
            "neg": [{"called": False}, {"called": True}]}
    assert summarize(rows) == [("catalog", 1, 2), ("regress", 1, 1), ("neg(잘못 부른 수)", 1, 2)]
