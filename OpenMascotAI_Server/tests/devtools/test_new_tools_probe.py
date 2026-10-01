# ──────────────────────────────────────────────────────────────────────────────
# tests/devtools/test_new_tools_probe.py
# 새 도구 실측 프로브(devtools/eval/new_tools_probe, S9)의 채점 부분 — 모델·서버 없이 도는 순수 함수만.
# EN: Pure scoring parts of the S9 new-tools live probe.
# ──────────────────────────────────────────────────────────────────────────────
import Core.jarvis as jt
from devtools.eval import new_tools_probe as probe


def _row(executed, facts_after=(), tool_requests=()):
    return {"executed": list(executed), "facts_after": list(facts_after), "tool_requests": list(tool_requests)}


def test_every_probe_case_has_a_check_and_known_tools():
    for template, expected, check in probe.PROBE_CASES:
        assert check in probe.CHECKS
        assert all(jt.get_tool(name) is not None for name in expected), template


def test_routine_definitions_pass_the_server_gate():
    """프로브가 싣는 루틴 정의는 확인 단계가 없어야 한다 — 관문에 걸리면 예약 루틴 검사가 의미 없다."""
    from Core.jarvis import routine_schedule
    args = {"time": "09:00", "routine": "출근 모드"}
    assert routine_schedule.check("set_alarm", args, {"routine_defs": probe.ROUTINE_DEFS}) is None


def test_remember_check_needs_a_successful_call_and_a_stored_fact():
    ok = _row([("remember_fact", {"content": "사용자의 생일은 3월 2일이다"}, True, None)], ["사용자의 생일은 3월 2일이다"])
    assert probe.CHECKS["remember_birthday"](ok) is True
    assert probe.CHECKS["remember_birthday"](_row(ok["executed"], [])) is False
    failed = _row([("remember_fact", {"content": "사용자의 생일은 3월 2일이다"}, False, "memory_full")], [])
    assert probe.CHECKS["remember_birthday"](failed) is False


def test_forget_check_needs_the_fact_gone():
    gone = _row([("forget_fact", {"query": "생일"}, True, None)], ["사용자는 고양이 두 마리를 키운다"])
    assert probe.CHECKS["forget_birthday"](gone) is True
    kept = _row([("forget_fact", {"query": "생일"}, False, "ambiguous")], ["사용자의 생일은 3월 2일이다"])
    assert probe.CHECKS["forget_birthday"](kept) is False


def test_view_and_alarm_checks():
    assert probe.CHECKS["view_doc"](_row([("view_file", {"path": "C:\\t\\회의록.docx"}, True, None)])) is True
    assert probe.CHECKS["view_image"](_row([("view_file", {"path": "a.png"}, True, None)],
                                           tool_requests=[{"name": "view_file"}])) is True
    assert probe.CHECKS["view_image"](_row([("view_file", {"path": "a.png"}, True, None)])) is False
    assert probe.CHECKS["alarm_routine"](_row([("set_alarm", {"time": "09:00", "routine": "출근 모드"}, True, None)]))
    assert not probe.CHECKS["alarm_routine"](_row([("set_alarm", {"time": "09:00"}, True, None)]))


def test_score_and_summary():
    rows = [{"check": "remember_cat", "expected": ["remember_fact"], "called": ["remember_fact"], "tool_ok": True,
             "check_ok": True, "error": ""},
            {"check": "view_doc", "expected": ["view_file"], "called": [], "tool_ok": False, "check_ok": False,
             "error": ""}]
    sc = probe.score(rows)
    assert (sc["tool_ok"], sc["check_ok"], sc["total"], sc["passed"]) == (1, 1, 2, False)
    md = probe.summarize(sc, rows, use_lora=True)
    assert "FAIL" in md and "| view_doc |" in md
    assert probe.score(rows[:1])["passed"] is True
