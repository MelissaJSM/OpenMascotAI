# 서버 실행 도구 calculate(Core/jarvis/calc) — 사칙연산·퍼센트·날짜 계산이 정확한가, 허용하지 않은 문법을 거절하는가.
# 점검 2026-11-17 T5: 모델의 암산·날짜 차이가 14/24였다("오늘부터 크리스마스까지 며칠" 0/6, 1234×5678에서 끝없는 숫자 출력).
from datetime import date

import pytest

import Core.jarvis as jt
from Core.jarvis import calc

TODAY = date(2026, 11, 17)      # 화요일 — 점검 실측 날짜


def _ok(expression):
    ok, text = calc.evaluate(expression, TODAY)
    assert ok, text
    return text.rsplit(" = ", 1)[1]


@pytest.mark.parametrize("expression, result", [
    ("1234*5678", "7006652"),
    ("1234 × 5678", "7006652"),
    ("378000*15%", "56700"),              # 실측에서 "56만 7천 원"이라고 답했다
    ("378000 * 0.15", "56700"),
    ("15% * 378000", "56700"),
    ("10 % 3", "1"),                      # 뒤에 수가 오면 나머지
    ("2^10", "1024"),
    ("1,234,567 + 1", "1234568"),         # 자릿수 쉼표
    ("min(3, 1, 2)", "1"),                # 함수 인자의 쉼표는 그대로
    ("0.1 + 0.2", "0.3"),
    ("7 / 2", "3.5"),
    ("7 // 2", "3"),
    ("-(3 + 4) * 2", "-14"),
    ("round(3.14159, 2)", "3.14"),
    ("sqrt(144)", "12"),
    ("100 * 1.1", "110"),
])
def test_arithmetic(expression, result):
    assert _ok(expression) == result


def test_date_difference_is_days():
    assert _ok("date('2026-12-25') - today()") == "38일"       # 실측 0/6(44·34·65·44·35·34일)
    assert _ok("date(2026, 12, 25) - date('2026-11-17')") == "38일"
    assert _ok("(date('2026-12-25') - today()) // 7") == "5"    # 날짜 차이를 다시 계산하면 보통 수


def test_date_plus_days_shows_weekday():
    assert _ok("today() + 100") == "2027-02-25 (목요일)"        # 실측 3회 중 1회만 맞았다
    assert _ok("today() - 30") == "2026-10-18 (일요일)"
    assert _ok("100 + today()") == "2027-02-25 (목요일)"
    assert _ok("weekday(date('2026-12-25'))") == "금요일"


def test_result_text_repeats_the_expression():
    assert calc.evaluate("378000 * 0.15 =", TODAY) == (True, "378000 * 0.15 = 56700")


@pytest.mark.parametrize("expression", [
    "", "   ", "a + 1", "__import__('os')", "open('x')", "(1).real", "[1, 2][0]", "1 if 1 else 2", "lambda: 1",
    "1 < 2", "'a' * 3", "'2026-01-01'", "today() * 2", "today() + today()", "3 - today()", "today() + 1.5",
    "date('2026-02-30')", "date('내일')", "1/0", "9**9**9", "2**5000", "1e400", "weekday(3)", "sqrt(-1)",
    "round(1, 2, 3)", "min()", "1 +", "x" * 400,
])
def test_rejects_what_it_cannot_compute(expression):
    ok, text = calc.evaluate(expression, TODAY)
    assert ok is False and text.startswith("calc_error: ")


def test_deep_expression_is_refused_not_crashed():
    ok, text = calc.evaluate("1+(" * 60 + "1" + ")" * 60, TODAY)
    assert ok is False and text.startswith("calc_error: ")


def test_catalog_entry_is_server_side_and_validates():
    spec = jt.get_tool("calculate")
    assert spec.server_side is True and spec.risk_group is None and spec.dynamic_risk is None
    assert "calculate" in jt.SERVER_TOOLS
    assert jt.validate_args("calculate", {"expression": "1+1"}) is None
    assert jt.validate_args("calculate", {"expression": " "}) == "missing required argument: expression"
    names = [t["function"]["name"] for t in jt.build_tools({})]
    assert "calculate" in names


def test_turn_runs_calculate_on_the_server():
    from Core.jarvis import turn
    ok, text = turn._execute_server_tool("calculate", {"expression": "6*7"}, {})
    assert (ok, text) == (True, "6*7 = 42")
