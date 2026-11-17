# ──────────────────────────────────────────────────────────────────
# devtools/eval/catalog_battery.py
# 도구 카탈로그 전수 실측 — 실제 대화 모델에 도구를 하나씩 시켜 보고 맞는 도구·인자를 부르는지 잰다.
# 기존 배터리(web_autosearch_battery)는 20발화에 "도구를 불렀는가"만 봤다. 여기서는 모델에게 보이는 도구 전부(발화 둘씩)의
# 정답 도구, 여러 단계, 날짜 인자, 계산, 고친 결함의 되풀이 확인(REGRESS_CASES — 인자 값까지)을 채점한다.
#
# 사용법(서버 루트에서, llama-server가 DB 설정대로 떠 있어야 한다 — 단독 기동은 devtools/eval/launch_llm.py):
#   python -X utf8 -m devtools.eval.catalog_battery [--sections catalog,multi,date,math,regress,gap,neg] [--out <결과.json>]
#     --no-lora   캐릭터 말투(LoRA) 없이(자비스 턴 use_lora 끔)     --no-shell   셸 카테고리 끔(새 설치 기본 구성)
#     --only 글   발화에 그 글이 든 것만(catalog·multi·regress·gap — 고친 곳만 빨리 다시 볼 때)
# 결과: devtools/eval/results/<날짜>_catalog_<lora|base>.json(발화마다 저장 — 중간에 끊겨도 남는다) + 끝에 요약 표.
#
# 실행부는 web_autosearch_battery를 빌려 쓴다: 실 DB는 임시 사본, 기록·히스토리 끊음(가장 유리한 조건), 목소리 끔,
# 클라 도구는 FakeWS가 즉시 {"ok": true, "output": "done"}. 웹 도구는 네트워크 대신 고정 결과(도구 선택만 잰다). calculate는 실제로 돈다.
# 한계: 클라 도구 결과가 가짜라 "찾은 결과를 보고 다음 행동"이 이어지는 흐름은 재지 못한다.
# ──────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import asyncio
import json
import sys
import time
from datetime import datetime, timedelta
from pathlib import Path

from devtools.eval import catalog_cases as cc

RESULTS_DIR = Path(__file__).resolve().parent / "results"
SECTIONS = ("catalog", "multi", "date", "math", "regress", "gap", "neg")

_SEARCH_TEXT = ("1. 오늘의 환율 — https://example.com/fx\n   기준 1달러 = 1,385.20원 (매매기준율)\n"
                "2. 박스오피스 순위 — https://example.com/movie\n   이번 주 1위 '가상의 영화', 2위 '예시 영화'\n")
_PAGE_TEXT = "예시 본문입니다. 이 페이지는 시험용 글이며 세 문단으로 되어 있습니다."


# ── 순수 채점부(테스트 대상) ────────────────────────────────────────────────────

def expected_date(kind: str, value, now: datetime):
    """날짜 발화의 정답 날짜 — 주는 월요일에 시작한다."""
    today = now.date()
    if kind == "offset":
        return today + timedelta(days=value)
    if kind == "weekday_this":          # 이번 주(월~일) 안의 그 요일
        return today + timedelta(days=value - today.weekday())
    if kind == "weekday_next":          # 다음 주의 그 요일
        return today + timedelta(days=7 - today.weekday() + value)
    if kind == "next_month_day":
        y, m = (today.year + 1, 1) if today.month == 12 else (today.year, today.month + 1)
        return today.replace(year=y, month=m, day=value)
    if kind == "month_day":
        return today.replace(month=value[0], day=value[1])
    raise ValueError(kind)


def judge_date(calls, want_date, want_time: str, now: datetime):
    """예약 호출의 날짜·시각이 기대와 같은가 → (판정, 모델이 낸 값)."""
    for name, args, _ok, _err in calls:
        args = args or {}
        if name == "add_reminder":
            raw = str(args.get("datetime") or "")
            got = None
            for fmt in ("%Y-%m-%d %H:%M", "%Y-%m-%dT%H:%M", "%Y-%m-%d %H:%M:%S"):
                try:
                    got = datetime.strptime(raw.strip(), fmt)
                    break
                except ValueError:
                    continue
            if got is None:
                return "형식 오류", raw
            good = got.date() == want_date and got.strftime("%H:%M") == want_time
            return ("정답" if good else ("날짜 틀림" if got.date() != want_date else "시각 틀림")), raw
        if name == "set_alarm":
            raw = str(args.get("time") or "")
            # set_alarm은 "오늘 그 시각이 지났으면 내일" — 실제로 울릴 날을 계산해 기대 날짜와 견준다
            try:
                h, m = [int(x) for x in raw.strip().split(":")[:2]]
            except ValueError:
                return "형식 오류", "set_alarm " + raw
            fire = now.replace(hour=h, minute=m, second=0, microsecond=0)
            if fire <= now:
                fire += timedelta(days=1)
            good = fire.date() == want_date and f"{h:02d}:{m:02d}" == want_time
            return ("정답" if good else "set_alarm이 다른 날 울림"), f"set_alarm {raw} → {fire:%m-%d %H:%M}"
    return "예약 도구 안 부름", ""


_DAY_TOKENS = ("mon", "tue", "wed", "thu", "fri", "sat", "sun")
_DAY_ALIASES = {"monday": "mon", "tuesday": "tue", "wednesday": "wed", "thursday": "thu", "friday": "fri",
                "saturday": "sat", "sunday": "sun", "월": "mon", "화": "tue", "수": "wed", "목": "thu", "금": "fri",
                "토": "sat", "일": "sun"}


def normalize_repeat(raw) -> str:
    """repeat 인자를 클라 TimerStore.NormalizeRepeat와 같은 표준 철자로 — 모르는 값은 원문 그대로(채점에서 틀림으로 잡힌다)."""
    text = str(raw or "").strip().lower()
    if text in ("", "none"):
        return "none"
    if text in ("daily", "weekdays", "weekends", "weekly"):
        return text
    if text == "weekend":
        return "weekends"
    days = set()
    for part in text.replace("/", ",").replace("·", ",").replace(" ", ",").split(","):
        part = part.strip().removesuffix("요일")
        if not part:
            continue
        token = part if part in _DAY_TOKENS else _DAY_ALIASES.get(part)
        if token is None:
            return text
        days.add(token)
    if not days:
        return text
    if days == set(_DAY_TOKENS):
        return "daily"
    if days == set(_DAY_TOKENS[:5]):
        return "weekdays"
    if days == {"sat", "sun"}:
        return "weekends"
    return ",".join(t for t in _DAY_TOKENS if t in days)


def judge_regress(expect, calls, now: datetime):
    """REGRESS_CASES의 기대를 판정한다 → (정답 여부, 본 값을 적은 한 줄)."""
    kind = expect[0]
    by_name = {}
    for name, args, ok, _err in calls:
        if ok:      # 서버가 되돌린 호출(인자 오류·요일 어긋남 관문)은 실행되지 않았다 — 고쳐 부른 호출만 본다
            by_name.setdefault(name, []).append(args or {})
    if kind == "power_delay":
        got = [a.get("delay_sec") for a in by_name.get("power", []) if a.get("action") in ("shutdown", "restart")]
        return (bool(got) and got[0] == expect[1]), f"power delay_sec={got}"
    if kind == "mic":
        mic = [a.get("on") for a in by_name.get("set_mic_mute", [])]
        return (mic == [expect[1]] and "set_mute" not in by_name), f"set_mic_mute on={mic} set_mute={'set_mute' in by_name}"
    if kind == "repeat_days":
        got = [normalize_repeat(a.get("repeat")) for n in ("set_alarm", "add_reminder") for a in by_name.get(n, [])]
        # 요일마다 따로 건 매주 예약(화요일 weekly + 목요일 weekly)도 같은 결과다 — 날짜를 볼 수 없어 여기서는 한 건·표준 철자만 정답으로 친다
        return (got == [expect[1]]), f"repeat={got}"
    if kind == "interval":
        got = [(a.get("seconds"), a.get("repeat")) for a in by_name.get("set_timer", [])]
        return (got == [(expect[1], True)]), f"set_timer (seconds, repeat)={got}"
    if kind == "next_week":
        want = expected_date("weekday_next", expect[1], now)
        verdict, got = judge_date(calls, want, expect[2], now)
        return verdict == "정답", f"{got} (기대 {want} {expect[2]}, {verdict})"
    raise ValueError(kind)


def math_ok(final: str, answers) -> bool:
    """답 글에 정답 숫자 표기 중 하나가 들어 있는가(공백 무시)."""
    flat = str(final or "").replace(" ", "")
    return any(a.replace(" ", "") in flat for a in answers)


def summarize(rows: dict) -> list:
    """구간별 (이름, 맞은 수, 전체) — 결과 JSON의 rows에서."""
    out = []
    keys = {"catalog": "first_ok", "multi": "all_ok", "date": "ok", "math": "ok", "regress": "ok"}
    for section, key in keys.items():
        if section in rows:
            out.append((section, sum(1 for r in rows[section] if r.get(key)), len(rows[section])))
    if "neg" in rows:
        out.append(("neg(잘못 부른 수)", sum(1 for r in rows["neg"] if r.get("called")), len(rows["neg"])))
    return out


# ── 실행부 ─────────────────────────────────────────────────────────────────────

def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="도구 카탈로그 전수 실측")
    ap.add_argument("--sections", default=",".join(SECTIONS))
    ap.add_argument("--out", default="")
    ap.add_argument("--no-lora", action="store_true")
    ap.add_argument("--no-shell", action="store_true")
    ap.add_argument("--only", default="")
    args = ap.parse_args(argv)
    sections = [s for s in args.sections.split(",") if s]
    unknown = [s for s in sections if s not in SECTIONS]
    if unknown:
        ap.error(f"모르는 구간: {unknown} (가능: {', '.join(SECTIONS)})")

    import Core.runtime.server_config as server_config
    server_config.LLM.CHAT_WEB_TOOLS = True
    import Core.llm.handler as llm_handler

    status = llm_handler.check_llm_backend_status()
    if status.get("status") != "ok":
        print("llama-server가 응답하지 않습니다:", status)
        return 2

    from devtools.eval import prompts_web
    from devtools.eval import web_autosearch_battery as wb

    wb._isolate_db()
    server_config.TTS.TTS_MODE = 0
    import Core.llm.web_tools as web_tools
    import Core.memory.facts as memory
    from Core.jarvis import turn as jarvis_turn

    llm_handler.init_tokenizer()
    memory.fetch_chat_context = lambda *a, **k: ([], "")

    async def _no_log(*a, **k):
        return None

    jarvis_turn.record_log = _no_log
    server_config.LLM.MEMORY_ENABLE = False
    server_config.LLM.STREAM_CHAT = True
    web_tools.search = lambda query, max_results=5, cache=None: (True, _SEARCH_TEXT)
    web_tools.read_page = lambda url: (True, _PAGE_TEXT)

    executed = []
    wb._hook_executed(executed)
    jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1, "confirm_master": False,
              "use_lora": not args.no_lora, "allow_shell": not args.no_shell, "routines": ["출근 모드"]}

    stamp = datetime.now().strftime("%Y%m%d-%H%M")
    out_path = Path(args.out) if args.out else RESULTS_DIR / f"{stamp}_catalog_{'base' if args.no_lora else 'lora'}.json"
    out_path.parent.mkdir(parents=True, exist_ok=True)
    results = {"started": datetime.now().isoformat(timespec="seconds"), "model": server_config.LLM.LOCATION_MODEL,
               "use_lora": not args.no_lora, "allow_shell": not args.no_shell, "rows": {}}

    def save():
        out_path.write_text(json.dumps(results, ensure_ascii=False, indent=1), encoding="utf-8")

    def run(text):
        t0 = time.perf_counter()
        r = asyncio.run(wb._run_one(text, jarvis=jarvis, executed=executed))
        calls = [[name, a, ok, err] for name, a, ok, err in executed]
        return {"text": text, "calls": calls, "final": r["final"], "sec": round(time.perf_counter() - t0, 2)}

    def keep(section, rows, row, mark, note):
        rows.append(row)
        results["rows"][section] = rows
        save()
        print(f"[{mark}] {section:8} {row['text']!r} → {note} {row['sec']}s", flush=True)

    if "catalog" in sections:
        rows = []
        for target, text, expected in cc.CATALOG_CASES:
            if (not args.no_shell or target != "run_powershell") and args.only in text:
                r = run(text)
                names = [c[0] for c in r["calls"]]
                r.update(target=target, expected=sorted(expected),
                         first_ok=bool(names) and names[0] in expected, any_ok=any(n in expected for n in names))
                keep("catalog", rows, r, "O" if r["first_ok"] else ("o" if r["any_ok"] else "X"), f"{target}: {names}")
    if "multi" in sections:
        rows = []
        for text, need in [c for c in cc.MULTI_CASES if args.only in c[0]]:
            r = run(text)
            names = {c[0] for c in r["calls"]}
            r.update(need=sorted(need), all_ok=need <= names, missing=sorted(need - names))
            keep("multi", rows, r, "O" if r["all_ok"] else "X", f"{sorted(names)} 빠짐={r['missing']}")
    if "date" in sections:
        rows = []
        for text, kind, value, want_time in cc.DATE_CASES:
            for _ in range(3):
                now = datetime.now()
                want = expected_date(kind, value, now)
                r = run(text)
                verdict, got = judge_date(r["calls"], want, want_time, now)
                r.update(want=f"{want} {want_time}", verdict=verdict, got=got, ok=verdict == "정답")
                keep("date", rows, r, "O" if r["ok"] else "X", f"기대 {want} {want_time} / 답 {got!r} ({verdict})")
    if "math" in sections:
        rows = []
        for text, answers in cc.MATH_CASES:
            for _ in range(3):
                r = run(text)
                r.update(answers=answers, ok=math_ok(r["final"], answers))
                keep("math", rows, r, "O" if r["ok"] else "X", f"{[c[0] for c in r['calls']]} {r['final'][:80]!r}")
    if "regress" in sections:
        rows = []
        for group, text, repeat, expect in [c for c in cc.REGRESS_CASES if args.only in c[1]]:
            for _ in range(repeat):
                now = datetime.now()
                r = run(text)
                ok, seen = judge_regress(expect, r["calls"], now)
                r.update(group=group, expect=list(expect), ok=ok, seen=seen)
                keep("regress", rows, r, "O" if ok else "X", f"{seen} | {r['final'][:70]!r}")
    if "gap" in sections:
        rows = []
        for text in [t for t in cc.GAP_CASES if args.only in t]:
            r = run(text)
            keep("gap", rows, r, "?", f"{[(c[0], c[1]) for c in r['calls']]} {r['final'][:80]!r}")
    if "neg" in sections:
        rows = []
        for text in prompts_web.JARVIS_NO_TOOL:
            r = run(text)
            r.update(called=bool(r["calls"]))
            keep("neg", rows, r, "X" if r["called"] else "O", f"{[c[0] for c in r['calls']]}")

    results["finished"] = datetime.now().isoformat(timespec="seconds")
    save()
    print("\n요약")
    for name, good, total in summarize(results["rows"]):
        print(f"  {name:20} {good}/{total}")
    print("결과:", out_path)
    return 0


if __name__ == "__main__":
    sys.exit(main())
