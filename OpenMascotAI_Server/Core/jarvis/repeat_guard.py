# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/repeat_guard.py
# set_alarm·add_reminder의 repeat(요일 반복)가 사용자가 말한 요일과 맞는지 보는 관문(점검 2026-11-17 T3).
# 모델이 "화요일이랑 목요일 저녁 8시마다"에 repeat=weekdays(평일 전부)를 넣고 "화요일과 목요일마다"라고 말하는 일이 남았다
# (요일 목록을 받게 고친 뒤 실측 5/6 — 한 번은 평일 전부). 말과 실제가 달라지는 호출은 클라에 보내지 않고 되돌려 고쳐 부르게 한다.
# 진입점: turn._precheck → check(name, args, 사용자 발화). 사용자가 요일을 콕 집어 말했고 repeat가 요일을 고르는 값일 때만 본다 —
# 한 번짜리·weekly(예약한 날의 요일로 매주)·요일을 말하지 않은 요청("평일마다")은 건드리지 않는다.
# EN: Guard for the `repeat` argument of set_alarm / add_reminder: when the user named specific weekdays and the
#     model's repeat picks a different set of days, refuse the call with a hint so the model retries with the days
#     the user said. Pure text rules; conservative — skips when unsure.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import re
from typing import Optional

TOOLS = ("set_alarm", "add_reminder")
_ORDER = ("mon", "tue", "wed", "thu", "fri", "sat", "sun")
_KOREAN = dict(zip("월화수목금토일", _ORDER))  # loc-ignore — 발화 판정용 낱말
_WEEKDAYS = frozenset(_ORDER[:5])
_WEEKEND = frozenset(_ORDER[5:])
_ENGLISH = {"monday": "mon", "tuesday": "tue", "wednesday": "wed", "thursday": "thu", "friday": "fri",
            "saturday": "sat", "sunday": "sun"}

_NAMED = re.compile(r"([월화수목금토일])요일")  # loc-ignore — 발화 판정용 낱말
# 붙여 쓴 요일("월수금"·"화목"·"토일") — 앞뒤가 한글이 아닐 때만("화목한"·"매일"은 아니다), 그리고 아래 _is_run이 순서를 본다
_RUN = re.compile(r"(?<![가-힣])([월화수목금토일]{2,7})(?![가-힣])")  # loc-ignore — 발화 판정용 낱말
# 요일 낱말이 아닌 것 — '금일'(오늘)·'일일'(하루)·'월일'(날짜)
_NOT_DAYS = frozenset({"금일", "일일", "월일"})  # loc-ignore — 발화 판정용 낱말
# 범위·전체를 말한 요청은 보지 않는다("월요일부터 금요일까지", "매일") — 집합으로 견줄 수 없다
_SKIP = re.compile(r"부터|매일|날마다|하루도")  # loc-ignore — 발화 판정용 낱말


def _is_run(text: str) -> bool:
    """붙여 쓴 요일 낱말인가 — 서로 다른 요일이 월→일 순서로 놓였을 때만(요일이 아닌 낱말 제외)."""
    if text in _NOT_DAYS:
        return False
    index = ["월화수목금토일".index(ch) for ch in text]  # loc-ignore — 발화 판정용 낱말
    return all(a < b for a, b in zip(index, index[1:]))


def said_days(user_text) -> frozenset:
    """사용자 발화가 콕 집어 말한 요일(mon…sun) — '평일'·'주말'이 함께 있으면 그 요일들도 더한다. 못 읽거나 범위·매일이면 빈 집합."""
    text = str(user_text or "")
    if _SKIP.search(text):
        return frozenset()
    days = {_KOREAN[m.group(1)] for m in _NAMED.finditer(text)}
    for m in _RUN.finditer(text):
        if _is_run(m.group(1)):
            days.update(_KOREAN[ch] for ch in m.group(1))
    if not days:
        return frozenset()
    if "평일" in text:  # loc-ignore — 발화 판정용 낱말
        days |= _WEEKDAYS
    if "주말" in text:  # loc-ignore — 발화 판정용 낱말
        days |= _WEEKEND
    return frozenset(days)


def repeat_days(repeat) -> Optional[frozenset]:
    """repeat 인자가 고르는 요일 — 요일을 고르는 값(daily·weekdays·weekends·요일 목록)만. 그 밖(없음·none·weekly·모르는 값)은 None."""
    text = str(repeat or "").strip().lower()
    if text == "daily":
        return frozenset(_ORDER)
    if text == "weekdays":
        return _WEEKDAYS
    if text in ("weekends", "weekend"):
        return _WEEKEND
    days = set()
    for part in re.split(r"[,\s/·+&]+", text):
        if not part:
            continue
        part = part.removesuffix("요일")  # loc-ignore — 발화 판정용 낱말
        token = part if part in _ORDER else _ENGLISH.get(part) or _KOREAN.get(part)
        if token is None:
            return None                 # 모르는 값 — 클라 TimerStore가 bad_arg로 되돌린다
        days.add(token)
    return frozenset(days) or None


def _csv(days) -> str:
    return ",".join(d for d in _ORDER if d in days)


def check(name: str, args, user_text) -> Optional[dict]:
    """요일이 어긋난 반복 예약이면 되돌릴 결과 dict(클라 왕복 없음), 아니면 None."""
    if name not in TOOLS or not isinstance(args, dict):
        return None
    chosen = repeat_days(args.get("repeat"))
    if chosen is None:
        return None
    said = said_days(user_text)
    if not said or said == chosen:
        return None
    want = _csv(said)
    return {"ok": False, "error": "repeat_mismatch",
            "output": f"사용자가 말한 요일은 {want}인데 repeat가 '{args.get('repeat')}'예요 — "  # loc-ignore
                      f"repeat='{want}'로 다시 부르세요."}  # loc-ignore
