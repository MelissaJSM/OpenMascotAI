# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/calc.py
# 서버 실행 도구 calculate의 본체 — 사칙연산·퍼센트·거듭제곱과 날짜 계산(날짜 차이·며칠 뒤·요일)을 정확히 계산한다.
# 모델이 머리로 한 계산이 자주 틀려서 둔다(점검 2026-11-17 T5: 암산·날짜 차이 14/24, "크리스마스까지 며칠" 0/6).
# 진입점: turn._execute_server_tool("calculate") → evaluate(expression) → (ok, 모델이 읽을 글).
# 식은 파이썬 문법 나무(ast)로 읽되 허용한 마디만 계산한다 — eval·이름 조회·속성·첨자·호출 대상 바꾸기는 없다.
# EN: Safe evaluator behind the server-side `calculate` tool: arithmetic, percent, powers and date math
#     (date('YYYY-MM-DD'), today(), date - date = days, date ± n = date, weekday(d)). Walks a Python AST with
#     a whitelist of nodes and functions; never calls eval. Returns (ok, text) like the other server tools.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import ast
import math
import operator
import re
from datetime import date, datetime, timedelta
from typing import Any, Callable, Dict, Optional, Tuple

# 식 길이·거듭제곱·결과 크기 상한 — 모델이 낸 식 하나가 서버를 오래 붙잡지 못하게 한다(9**9**9 같은 식).
MAX_EXPRESSION_CHARS = 300
_MAX_POWER = 1000
_MAX_DIGITS = 400
_MAX_DEPTH = 40

_WEEKDAYS = ("월요일", "화요일", "수요일", "목요일", "금요일", "토요일", "일요일")  # loc-ignore — 도구 결과(LLM 전용)
_USAGE = ("use numbers, + - * / // % ** ( ), 15% for percent, sqrt/abs/round/floor/ceil/min/max, "
          "date('YYYY-MM-DD'), today(), weekday(date)")


class CalcError(ValueError):
    """계산할 수 없는 식 — 글은 모델에게 그대로 간다(식을 고쳐 다시 부르게)."""


class Days(int):
    """날짜 차이(일) — 결과 글에 '일'을 붙이려고 정수와 구분한다. 다른 수와 계산하면 보통 정수가 된다."""


class Label(str):
    """글로 된 결과(요일 이름) — 식에 적힌 문자열 상수(date('…')의 인자)와 구분한다. 계산에 끼면 '수가 아님'으로 거절된다."""


def _fail(reason: str) -> CalcError:
    return CalcError(f"{reason} — {_USAGE}")


def _number(value: Any) -> Any:
    """계산에 쓸 수 있는 수인가 — bool·복소수·무한대·NaN은 받지 않는다."""
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise _fail("not a number")
    if isinstance(value, float) and not math.isfinite(value):
        raise CalcError("result is not a finite number")
    if isinstance(value, int) and abs(value) >= 10 ** _MAX_DIGITS:
        raise CalcError("number too large")
    return value


def _add(a, b):
    if isinstance(a, date) and isinstance(b, date):
        raise _fail("cannot add two dates")
    if isinstance(a, date):
        return a + timedelta(days=_whole_days(b))
    if isinstance(b, date):
        return b + timedelta(days=_whole_days(a))
    return _number(operator.add(_number(a), _number(b)))


def _sub(a, b):
    if isinstance(a, date) and isinstance(b, date):
        return Days((a - b).days)
    if isinstance(a, date):
        return a - timedelta(days=_whole_days(b))
    if isinstance(b, date):
        raise _fail("cannot subtract a date from a number")
    return _number(operator.sub(_number(a), _number(b)))


def _whole_days(value) -> int:
    """날짜에 더하고 뺄 날 수 — 정수(또는 정수값 실수)만."""
    value = _number(value)
    if isinstance(value, float):
        if not value.is_integer():
            raise _fail("days must be a whole number")
        value = int(value)
    if abs(value) > 366 * 3000:
        raise CalcError("date out of range")
    return value


def _arith(fn: Callable) -> Callable:
    def run(a, b):
        if isinstance(a, date) or isinstance(b, date):
            raise _fail("dates only support + and -")
        try:
            return _number(fn(_number(a), _number(b)))
        except ZeroDivisionError:
            raise CalcError("division by zero") from None
        except OverflowError:
            raise CalcError("number too large") from None
    return run


def _pow(a, b):
    if isinstance(a, date) or isinstance(b, date):
        raise _fail("dates only support + and -")
    a, b = _number(a), _number(b)
    if abs(b) > _MAX_POWER or (isinstance(a, int) and abs(a) > 1 and abs(b) * len(str(abs(a))) > _MAX_DIGITS):
        raise CalcError("number too large")
    try:
        result = operator.pow(a, b)
    except ZeroDivisionError:
        raise CalcError("division by zero") from None
    except OverflowError:
        raise CalcError("number too large") from None
    if isinstance(result, complex):
        raise CalcError("result is not a real number")
    return _number(result)


_BINARY: Dict[type, Callable] = {
    ast.Add: _add, ast.Sub: _sub,
    ast.Mult: _arith(operator.mul), ast.Div: _arith(operator.truediv),
    ast.FloorDiv: _arith(operator.floordiv), ast.Mod: _arith(operator.mod),
    ast.Pow: _pow,
}


def _date(*args) -> date:
    """date('2026-12-25') 또는 date(2026, 12, 25)."""
    try:
        if len(args) == 1 and isinstance(args[0], str):
            return datetime.strptime(args[0].strip().replace("/", "-").replace(".", "-"), "%Y-%m-%d").date()
        if len(args) == 3 and all(isinstance(a, int) and not isinstance(a, bool) for a in args):
            return date(*args)
    except ValueError:
        raise CalcError("invalid date — use date('YYYY-MM-DD')") from None
    raise CalcError("invalid date — use date('YYYY-MM-DD')")


def _weekday(d) -> str:
    if not isinstance(d, date):
        raise _fail("weekday() needs a date")
    return Label(_WEEKDAYS[d.weekday()])


def _sqrt(x):
    x = _number(x)
    if x < 0:
        raise CalcError("result is not a real number")
    return math.sqrt(x)


def _round(x, digits=0):
    digits = _number(digits)
    if not isinstance(digits, int) or abs(digits) > 15:
        raise _fail("round(x, digits) needs whole digits")
    value = round(_number(x), digits)
    return int(value) if digits <= 0 else value


def _functions(today: date) -> Dict[str, Callable]:
    """식에서 부를 수 있는 함수 — 이 표에 없는 이름은 부를 수 없다."""
    return {
        "date": _date,
        "today": lambda: today,
        "weekday": _weekday,
        "sqrt": _sqrt,
        "abs": lambda x: abs(_number(x)),
        "round": _round,
        "floor": lambda x: math.floor(_number(x)),
        "ceil": lambda x: math.ceil(_number(x)),
        "min": lambda *xs: min(_number(x) for x in _some(xs)),
        "max": lambda *xs: max(_number(x) for x in _some(xs)),
    }


def _some(xs):
    if not xs:
        raise _fail("min/max need at least one number")
    return xs


def _eval(node: ast.AST, functions: Dict[str, Callable], depth: int = 0):
    """허용한 마디만 계산한다 — 그 밖의 문법(이름·속성·첨자·비교·람다…)은 전부 거절."""
    if depth > _MAX_DEPTH:
        raise CalcError("expression too deep")
    if isinstance(node, ast.Constant):
        if isinstance(node.value, str):
            return node.value           # date('…')의 인자로만 쓸모가 있다 — 다른 계산에 끼면 _number가 거절한다
        return _number(node.value)
    if isinstance(node, ast.BinOp) and type(node.op) in _BINARY:
        return _BINARY[type(node.op)](_eval(node.left, functions, depth + 1), _eval(node.right, functions, depth + 1))
    if isinstance(node, ast.UnaryOp) and isinstance(node.op, (ast.UAdd, ast.USub)):
        value = _number(_eval(node.operand, functions, depth + 1))
        return -value if isinstance(node.op, ast.USub) else value
    if isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and not node.keywords:
        fn = functions.get(node.func.id.lower())
        if fn is None:
            raise _fail(f"unknown function {node.func.id}")
        try:
            return fn(*[_eval(a, functions, depth + 1) for a in node.args])
        except TypeError:
            raise _fail(f"wrong arguments for {node.func.id}") from None
    raise _fail("unsupported syntax")


# "15%"(뒤에 수·괄호·이름이 오지 않는 %)는 퍼센트, "10 % 3"은 나머지 — 모델이 "378000*15%"처럼 쓴다.
_PERCENT = re.compile(r"(\d+(?:\.\d+)?)\s*%(?!\s*[\d.(A-Za-z_])")
# 자릿수 쉼표(1,234,567) — 함수 인자의 쉼표(min(1, 2))와 가르려고 '숫자,숫자 세 자리' 꼴만 지운다.
_THOUSANDS = re.compile(r"(?<![\d.])(\d{1,3}(?:,\d{3})+)(?![\d])")


def _normalize(expression: str) -> str:
    """모델이 쓰는 표기를 파이썬 식으로 — ×·÷·^, 자릿수 쉼표, 퍼센트, 끝의 '='."""
    text = expression.strip().rstrip("=").strip()
    text = text.replace("×", "*").replace("÷", "/").replace("−", "-").replace("^", "**").replace("，", ",")
    text = _THOUSANDS.sub(lambda m: m.group(1).replace(",", ""), text)
    return _PERCENT.sub(lambda m: f"({m.group(1)}/100)", text)


def _format(value) -> str:
    """결과를 모델이 읽을 글로 — 날짜는 요일과 함께, 날짜 차이는 '일', 실수는 군더더기 없는 자릿수."""
    if isinstance(value, date):
        return f"{value.isoformat()} ({_WEEKDAYS[value.weekday()]})"
    if isinstance(value, Days):
        return f"{int(value)}일"  # loc-ignore — 도구 결과(LLM 전용)
    if isinstance(value, str):
        return value
    if isinstance(value, float):
        if value.is_integer() and abs(value) < 1e15:
            return str(int(value))
        return format(value, ".12g")
    return str(value)


def evaluate(expression: str, today: Optional[date] = None) -> Tuple[bool, str]:
    """식 하나를 계산한다 → (True, "식 = 결과") 또는 (False, "calc_error: 사유"). today는 테스트가 고정한다(기본: 서버 현지 날짜)."""
    raw = str(expression or "").strip()
    if not raw:
        return False, f"calc_error: empty expression — {_USAGE}"
    if len(raw) > MAX_EXPRESSION_CHARS:
        return False, "calc_error: expression too long"
    try:
        tree = ast.parse(_normalize(raw), mode="eval")
        value = _eval(tree.body, _functions(today or datetime.now().date()))
        if isinstance(value, str) and not isinstance(value, Label):
            raise _fail("not a number")
        return True, f"{raw.rstrip('= ')} = {_format(value)}"
    except CalcError as e:
        return False, f"calc_error: {e}"
    except (SyntaxError, ValueError, RecursionError, MemoryError):
        return False, f"calc_error: cannot parse — {_USAGE}"
