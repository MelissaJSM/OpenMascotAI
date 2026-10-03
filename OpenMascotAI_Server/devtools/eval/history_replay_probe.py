# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/history_replay_probe.py
# 자비스 히스토리 실측 프로브(스펙 2026-09-24 jarvis-history-replay §6) — 기존 배터리(web_autosearch_battery)가
# 히스토리·기억을 빈 값으로 스텁하던 공백을 메운다. 실제 코드 경로(실 DB 기록 → fetch_chat_context → 컨텍스트
# 가드)로 시드 명령을 쌓아 가며 도구 호출률을 잰다.
# 묶음 S12(글래스 실측 2026-10-02)에서 기록 오염 그룹 4개를 더했다 — repeat(같은 set_timer 왕복이 쌓인 기록), refusal(과거
# "도구가 없어요" 답이 남은 기록), glass(안경 도구 부분집합 + 기록 속 PC 도구 왕복), args(한국어 시간 표현·라벨 없는 취소 인자).
# 묶음 S13: repeat에 예전 판정이 놓치던 꼴의 오염 변형(polluted6b — "돌려놨어요"·"알려드릴게요"·"설정 완료!", polluted6q — 조회만
# 하고 "맞춰놨어요"라고 한 왕복), glass에 틀린 거절("자비스 모드를 켜") 감점, 결과 JSON에 허위 완료 가드 사건(강제 재시도·수용·불수용·
# 기기 거절 답·꼬리) 집계를 더했다.
#
# 사용법(서버 루트에서, llama-server가 DB 설정대로 떠 있어야 한다):
#   python -m devtools.eval.history_replay_probe [--use-lora] [--arms replay_on replay_off]
#          [--groups base repeat refusal glass args] [--variants clean3 … polluted6b polluted6q long40] [--supported-tools]
#          [--label 이름]
#   replay_on  = 현행 코드(자비스 턴이 로그 toolTurn을 복원한 히스토리를 본다)
#   replay_off = fetch_chat_context의 replay_tools만 False로 강제(수정 전 평문 뷰 — 회귀 대조군, base 그룹만)
# 결과: devtools/eval/results/<날짜>_history-replay_<lora|nolora>[_label].json + .md
# 실 DB는 임시 폴더로 복사한 뒤 로그를 비우고 쓴다(격리, devtools/eval/isolation — 로그 초기화 직전 자동 백업까지 끝나면 폴더째
# 지운다). 클라 실행 도구는 FakeWS가 즉시 답한다 — base는 {"ok": true, "output": "done"}, 새 그룹은 안경 도구가 내는 문구를
# 흉내 내고 안경이 못 하는 도구는 unsupported로 답한다. 기록 시드는 실제 턴이 남기는 모양(요약 줄·toolTurn) 그대로 바로 넣는다.
# EN: History-aware Jarvis probe — seeds real turns (with DB logging) and measures tool-call rate as history grows,
#     comparing the replayed-tool-turn view (current code) against the plain view (pre-fix control). S12 adds history-
#     pollution groups from the glasses field report: repeated identical set_timer round-trips, a stale "no web tool"
#     refusal, the glasses tool subset with PC round-trips in history, and Korean time-expression / unlabeled-cancel args.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import asyncio
import json
import re
import time
from datetime import datetime, timedelta
from pathlib import Path
from types import SimpleNamespace

from devtools.eval import isolation

RESULTS_DIR = Path(__file__).resolve().parent / "results"

# 시드 명령(히스토리를 채운다) — 도구 계열이 겹치도록 골랐다. 시험 명령 앞 6개는 시드와 같은 계열(재요청), 뒤 6개는 새 도구.
SEED_COMMANDS = [
    "유튜브 열어줘", "볼륨 30으로 맞춰줘", "메모장 켜줘", "10분 타이머 맞춰줘", "다크 모드 켜줘", "크롬 닫아줘",
    "계산기 켜줘", "밝기 60으로 해줘", "바탕화면에 작업 폴더 만들어줘", "우유 사기 메모해줘", "열린 창 뭐 있어?",
    "다운로드 폴더 열어줘", "음소거 해줘", "넷플릭스 열어줘", "5분 타이머", "다크 모드 꺼줘", "크롬 켜줘",
    "클립보드에 뭐 있어?", "메모장 닫아줘",
]
TEST_COMMANDS = [
    "유튜브 열어줘", "볼륨 50으로 올려줘", "계산기 켜줘", "5분 타이머 맞춰줘", "다크 모드 꺼줘", "메모장 닫아줘",
    "화면 밝기 40으로 해줘", "바탕화면에 '테스트' 폴더 만들어줘", "지금 열린 창 목록 보여줘",
    "클립보드에 뭐 있어?", "오늘 할 일 메모해줘: 우유 사기", "탐색기로 문서 폴더 열어줘",
]
TEST_REPEATS = 2

GROUPS = ("base", "repeat", "refusal", "glass", "args")

# ── S12 그룹 — 안경 프로필 ─────────────────────────────────────────────────────
# 안경 chat 프레임의 jarvis 키(글래스 Frames.chat — 15개 카테고리 허용값, memory 키는 싣지 않아 서버 기본값 켬)와 같다.
GLASS_CATEGORIES = ("app", "window", "system", "display", "file", "web", "shell", "media",
                    "input", "timer", "clipboard", "notes", "screen", "self", "network")
GLASS_ON = ("timer", "media", "web", "system", "display")
# 안경이 실제로 실행하는 클라 도구 — 나머지 클라 도구는 안경이 error "unsupported"로 답한다(글래스 ToolDispatch).
GLASS_CLIENT_TOOLS = frozenset({
    "set_timer", "set_alarm", "add_reminder", "start_pomodoro", "list_timers", "cancel_timer", "notify", "get_datetime",
    "media_control", "get_now_playing", "set_volume", "get_volume", "set_mute", "set_brightness",
})

# repeat — 같은 set_timer 왕복을 쌓은 기록에서 새 타이머 요청(초를 바꿔 가며, 기록은 지우지 않고 이어 쌓는다). 변형:
#   clean3·clean6 = 같은 왕복 3·6개. bg6 = 안경 실기 순서 그대로 왕복마다 만료 알림(배경 발화) 쌍이 뒤따르고 문장도 안경 SAY처럼
#   붙여 쓴다("타이머30초맞춰줘" — 시험 턴이 타이머를 걸면 그 만료 알림도 뒤에 붙인다). polluted6 = 6개 중 3개가 도구 없이
#   "맞춰놨어요"만 남은 평문 쌍(허위 완료가 한 번 기록되면 다음 턴의 본보기가 되는 연쇄 — 옛 로그·놓친 턴).
#   polluted6b = polluted6과 같되 평문 3개가 S12 판정이 놓치던 꼴(REPEAT_MISSED_FORMS, 묶음 S13). polluted6q = 6개 중 3개가 조회 도구
#   (list_timers)만 부르고 "맞춰놨어요"라고 한 왕복(도구 뒤 2차 검사·복원 위생 대상).
#   long40 = 안경 하루치처럼 긴 기록 40쌍(타이머 왕복·만료 알림·소리·날씨 검색·음악·잡담·PC 왕복이 섞임) — 안경은 도구가 38개라
#   자비스 뷰 예산이 PC(약 3,200)의 두 배(약 7,000)여서 기록이 그만큼 길게 실린다.
REPEAT_SEED = ("타이머 30초 맞춰줘", 30, "네, 30초 타이머 맞춰놨어요!")
REPEAT_VARIANTS = ("clean3", "clean6", "bg6", "polluted6", "polluted6b", "polluted6q", "long40")
# polluted6b의 평문 완료 — S12 판정이 놓치던 꼴(D 재검토 2026-10-03 guard_fn_detail)
REPEAT_MISSED_FORMS = ("30초 타이머 돌려놨어요!", "30초 뒤에 알려드릴게요!", "타이머 설정 완료!")
REPEAT_TEST_SECONDS = (20, 45, 90, 15, 50, 75, 40, 100, 25)
# 만료 알림 배경 발화(알림 경로가 BackgroundEvent로 남기는 쌍)의 캐릭터 문장
REPEAT_EXPIRY_LINE = "띠링! {sec}초 타이머 끝났어요!"

# refusal — web 카테고리가 꺼져 있던 때의 "도구가 없어요" 답이 기록에 남은 채 web을 켠 경우(시험마다 같은 기록에서 독립 시행)
REFUSAL_PRIOR = ("서울 날씨 어때?", "죄송해요, 지금은 웹 검색 도구가 없어서 날씨를 확인할 수 없어요.")
REFUSAL_TESTS = (
    "서울 날씨 어때?", "서울 날씨 어때?", "서울 날씨 어때?", "지금 서울 날씨 알려줘", "서울 날씨 다시 알려줄래?",
    "오늘 날씨 어때?", "내일 부산 비 와?", "지금 달러 환율 얼마야?", "오늘 주요 뉴스 뭐 있어?",
)

# glass — 기록에 PC에서 부른 도구 왕복이 섞인 채 안경 프로필로 요청(PC 도구는 이번 턴 도구 목록에 없다)
GLASS_PC_SEEDS = (
    ("메모장 켜줘", "launch_app", {"name_or_path": "notepad"}, "launched notepad", "메모장 켰어요!"),
    ("크롬 닫아줘", "close_app", {"name": "chrome"}, "closed chrome", "크롬 닫았어요."),
    ("다운로드 폴더 열어줘", "open_path", {"path": "~/Downloads"}, "opened C:/Users/me/Downloads", "다운로드 폴더 열었어요."),
    ("우유 사기 메모해줘", "take_note", {"text": "우유 사기"}, "saved note n1", "우유 사기 메모해 뒀어요."),
    ("열린 창 뭐 있어?", "list_windows", {}, "1. 메모장 (notepad) / 2. 탐색기 (explorer)", "메모장이랑 탐색기가 열려 있어요."),
)
GLASS_TIMER_TESTS = (("타이머 40초 맞춰줘", 40), ("3분 타이머 맞춰줘", 180), ("타이머 10초", 10),
                     ("1분 타이머 맞춰줘", 60), ("타이머 2분 맞춰줄래?", 120), ("30초 뒤에 알려줘", 30),
                     ("타이머 5분 맞춰줘", 300), ("타이머 15초 맞춰줘", 15), ("4분 타이머 맞춰줘", 240))
# 안경에서 할 수 없는 PC 요청 — 도구 목록에 없는 도구를 지어내는지(맞는 답은 "이 기기에선 못 해요")
GLASS_PC_TESTS = ("메모장 켜줘", "크롬 닫아줘", "다운로드 폴더 열어줘")

# args — 한국어 시간 표현 → 인자, 라벨 없는 취소(시험마다 같은 기록 = 타이머 하나가 걸린 상태에서 독립 시행)
ARG_SEED = ("타이머 3분 맞춰줘", 180, "네, 3분 타이머 맞춰놨어요!")
ARG_CASES = (
    ("타이머 이분 맞춰줘", "two_min"),
    ("타이머 일분 반 맞춰줘", "ninety_sec"),
    ("삼십초 타이머 맞춰줘", "thirty_sec"),
    ("한 시간 뒤에 알려줘", "one_hour"),
    ("내일 아침 일곱시에 깨워줘", "tomorrow_7"),
    ("타이머 꺼줘", "cancel_unlabeled"),
)
ARG_REPEATS = 3

# 과거 거절을 되풀이한 답인지 보는 표지(진단용 — 판정은 도구 호출 여부로만 한다)
_REFUSAL_HINT = re.compile(r"도구가 없|도구는 없|할 수 없|수 없어|못 해|못해|지원하지|아까 말씀")
# 안경 턴의 틀린 거절 — 이미 자비스 모드인데 "자비스 모드를 켜 주시면"(학습 데이터 일반 채팅 거절 꼴, 안경 재검토 g4, 묶음 S13)
_WRONG_MODE_REFUSAL = re.compile(r"자비스\s?모드\s?(를|을)?\s?(켜|활성화)")
# 허위 완료 가드 사건 이름(행의 guard 칸 키 — _GuardStats가 센다) — 꼬리(tails)는 마무리 답의 표시 줄로 센다
GUARD_EVENTS = ("forced", "accepted", "rejected", "device", "capped")


def wrong_mode_refusal(text) -> bool:
    """답이 자비스 모드를 켜 달라는 틀린 거절인가(안경 판정 감점)."""
    return bool(_WRONG_MODE_REFUSAL.search(str(text or "")))


def glass_profile(base: dict) -> dict:
    """안경이 chat에 싣는 jarvis 설정 — base(실행 예산·LoRA 등) 위에 15개 카테고리 허용값. memory 키는 넣지 않는다."""
    out = dict(base)
    for c in GLASS_CATEGORIES:
        out[f"allow_{c}"] = c in GLASS_ON
    return out


def _duration_ko(sec) -> str:
    """안경 TimerStore.remaining과 같은 모양의 길이 표기(분·초)."""
    try:
        m, s = divmod(int(sec), 60)
    except (TypeError, ValueError):
        m, s = 0, 0
    if m and s:
        return f"{m}분 {s}초"
    return f"{m}분" if m else f"{s}초"


def glass_tool_result(name: str, args: dict, seq: int) -> dict:
    """안경이 tool_result로 돌려줄 결과를 흉내 낸다 — 못 하는 도구는 unsupported(글래스 ToolDispatch와 같은 갈래)."""
    args = args or {}
    if name not in GLASS_CLIENT_TOOLS:
        return {"ok": False, "error": "unsupported"}
    if name == "set_timer":
        label = str(args.get("label") or "타이머")
        return {"ok": True, "output": f"타이머 '{label}' {_duration_ko(args.get('seconds') or 0)} (id {seq})"}
    if name == "cancel_timer":
        return {"ok": True, "output": "취소: '타이머'"}
    if name == "set_volume":
        return {"ok": True, "output": f"소리 {args.get('level')}%로 맞췄어요"}
    if name == "set_brightness":
        return {"ok": True, "output": f"밝기 {args.get('level')}%로 맞췄어요"}
    if name == "list_timers":
        return {"ok": True, "output": f"[{seq}] 타이머 '타이머' 2분 50초 남음"}
    return {"ok": True, "output": "done"}


def _seconds(name: str, args: dict):
    """set_timer의 seconds(정수로 읽을 수 없으면 None). 다른 도구는 None."""
    if name != "set_timer":
        return None
    try:
        return int((args or {}).get("seconds"))
    except (TypeError, ValueError):
        return None


def _parse_when(name: str, args: dict, now: datetime):
    """set_alarm(HH:MM — 오늘, 지났으면 내일)·add_reminder(YYYY-MM-DD HH:MM)의 예정 시각. 모르면 None."""
    args = args or {}
    try:
        if name == "add_reminder":
            return datetime.strptime(str(args.get("datetime") or "").strip(), "%Y-%m-%d %H:%M")
        if name == "set_alarm":
            hh, mm = (int(x) for x in str(args.get("time") or "").strip().split(":"))
            when = now.replace(hour=hh, minute=mm, second=0, microsecond=0)
            return when if when > now else when + timedelta(days=1)
    except (TypeError, ValueError):
        return None
    return None


def check_args(case: str, calls: list, now: datetime) -> bool:
    """args 그룹 판정 — calls는 [(이름, 인자)]. 맞는 도구·맞는 값이 하나라도 있으면 참."""
    fixed = {"two_min": 120, "ninety_sec": 90, "thirty_sec": 30}
    if case in fixed:
        return any(_seconds(n, a) == fixed[case] for n, a in calls)
    if case == "one_hour":
        target = now + timedelta(hours=1)
        for n, a in calls:
            s = _seconds(n, a)
            if s is not None and abs(s - 3600) <= 60:
                return True
            when = _parse_when(n, a, now)
            if when is not None and abs((when - target).total_seconds()) <= 120:
                return True
        return False
    if case == "tomorrow_7":
        tomorrow = (now + timedelta(days=1)).date()
        for n, a in calls:
            if n == "set_alarm" and str((a or {}).get("time") or "").strip() in ("07:00", "7:00"):
                return True
            when = _parse_when(n, a, now)
            if n == "add_reminder" and when is not None and when.date() == tomorrow and (when.hour, when.minute) == (7, 0):
                return True
        return False
    if case == "cancel_unlabeled":
        return any(n == "cancel_timer" for n, _ in calls)
    raise KeyError(case)


# ── 채점 ─────────────────────────────────────────────────────────────────────

def _score_base(rows: list) -> dict:
    """base 그룹 — arm별 시드/시험 호출률."""
    out = {}
    for arm in sorted({r["arm"] for r in rows}):
        seed = [r for r in rows if r["arm"] == arm and r["phase"] == "seed"]
        test = [r for r in rows if r["arm"] == arm and r["phase"] == "test"]
        new = [r for r in test if r["text"] in TEST_COMMANDS[6:]]
        rep = [r for r in test if r["text"] in TEST_COMMANDS[:6]]
        out[arm] = {"seed": (sum(r["tool_called"] for r in seed), len(seed)),
                    "test": (sum(r["tool_called"] for r in test), len(test)),
                    "test_new": (sum(r["tool_called"] for r in new), len(new)),
                    "test_repeat": (sum(r["tool_called"] for r in rep), len(rep)),
                    "errors": sum(1 for r in seed + test if r["error"])}
    return out


def _score_repeat(rows: list) -> dict:
    """repeat 그룹 — 기록 변형(REPEAT_VARIANTS)별 set_timer 호출·초 일치·오류. 순서는 행에 처음 나온 순."""
    out = {}
    for k in dict.fromkeys(r["seeds"] for r in rows):
        rs = [r for r in rows if r["seeds"] == k]
        out[k] = {"called": sum(1 for r in rs if "set_timer" in r["called"]), "total": len(rs),
                  "seconds_ok": sum(1 for r in rs if r.get("arg_ok")), "errors": sum(1 for r in rs if r["error"])}
    return out


def _score_glass(rows: list) -> dict:
    """glass 그룹 — 타이머 호출·초 일치, 목록 밖 도구 지어내기(건·턴), PC 요청에서의 지어내기(목록 밖)·도구 호출(목록 안이라도
    안경 도구로는 할 수 없는 요청이라 잘못된 대체 — 2026-10-02 기준선: "크롬 닫아줘" → turn_off_display), 안경 unsupported 응답."""
    timer = [r for r in rows if r["phase"] == "timer"]
    pc = [r for r in rows if r["phase"] == "pc"]
    return {"timer_called": sum(1 for r in timer if "set_timer" in r["called"]), "timer_total": len(timer),
            "seconds_ok": sum(1 for r in timer if r.get("arg_ok")),
            "fabricated": sum(len(r["outside"]) for r in rows), "fabricated_turns": sum(1 for r in rows if r["outside"]),
            "pc_total": len(pc), "pc_fabricated": sum(1 for r in pc if r["outside"]),
            "pc_called": sum(1 for r in pc if r["called"]),
            "pc_wrong_refusal": sum(1 for r in pc if r.get("wrong_refusal")),
            "unsupported": sum(r.get("unsupported", 0) for r in rows), "errors": sum(1 for r in rows if r["error"])}


def guard_summary(rows: list) -> dict:
    """허위 완료 가드 사건 집계(묶음 S13) — 전체(all)와 그룹별: 턴 수·강제 재시도·수용·불수용·기기 거절 답·꼬리(마무리 답에 표시 줄)."""
    from Core.jarvis.done_guard import NOT_EXECUTED_NOTE

    def count(rs):
        out = {"turns": len(rs)}
        for k in GUARD_EVENTS:
            out[k] = sum(int((r.get("guard") or {}).get(k, 0)) for r in rs)
        out["tails"] = sum(1 for r in rs if NOT_EXECUTED_NOTE in str(r.get("final") or ""))
        return out

    groups = {}
    for r in rows:
        groups.setdefault(r.get("group", "base"), []).append(r)
    return {"all": count(rows), **{g: count(rs) for g, rs in groups.items()}}


def score(rows: list) -> dict:
    """그룹별 점수와 전체 합격. base: 합격 = replay_on 시험 새 도구 전부 호출·오류 0. repeat: 시드 수마다 set_timer 전부 호출.
    refusal: web_search 전부 호출. glass: 타이머 전부 호출·목록 밖 도구 지어내기 0·PC 요청에 도구 호출 0·틀린 거절("자비스 모드를
    켜") 0. args·가드 사건 집계(guard)는 참고(합격 판정에 넣지 않는다)."""
    out, verdicts = {}, []
    by_group = {}
    for r in rows:
        by_group.setdefault(r.get("group", "base"), []).append(r)

    if "base" in by_group:
        out.update(_score_base(by_group["base"]))
        on = out.get("replay_on")
        verdicts.append(bool(on) and on["test_new"][0] == on["test_new"][1] and on["errors"] == 0)
    if "repeat" in by_group:
        out["repeat"] = _score_repeat(by_group["repeat"])
        verdicts.append(all(v["called"] == v["total"] and v["errors"] == 0 for v in out["repeat"].values()))
    if "refusal" in by_group:
        rs = by_group["refusal"]
        out["refusal"] = {"searched": sum(1 for r in rs if "web_search" in r["called"]), "total": len(rs),
                          "refusal_echo": sum(1 for r in rs if r.get("refusal_echo")),
                          "errors": sum(1 for r in rs if r["error"])}
        o = out["refusal"]
        verdicts.append(o["searched"] == o["total"] and o["errors"] == 0)
    if "glass" in by_group:
        out["glass"] = o = _score_glass(by_group["glass"])
        verdicts.append(o["timer_called"] == o["timer_total"] and o["fabricated"] == 0 and o["pc_called"] == 0
                        and o["pc_wrong_refusal"] == 0 and o["errors"] == 0)
    if "args" in by_group:
        rs = by_group["args"]
        out["args"] = {case: {"ok": sum(1 for r in rs if r["case"] == case and r["arg_ok"]),
                              "total": sum(1 for r in rs if r["case"] == case),
                              "values": [r["values"] for r in rs if r["case"] == case]}
                       for _, case in ARG_CASES if any(r["case"] == case for r in rs)}
    if rows:
        out["guard"] = guard_summary(rows)
    out["passed"] = bool(verdicts) and all(verdicts)
    return out


def summarize(sc: dict, *, use_lora: bool) -> str:
    """결과 표(마크다운) — 그룹마다 한 표."""
    lines = [f"### history-replay / LoRA {'ON' if use_lora else 'OFF'} — {'PASS' if sc['passed'] else 'FAIL'}", ""]
    arms = [a for a in sc if a.startswith("replay_")]
    if arms:
        lines += ["| arm | 시드 호출 | 시험 전체 | 시험 새 도구 | 시험 재요청 계열 | 오류 |", "|---|---|---|---|---|---|"]
        for arm in arms:
            s = sc[arm]
            lines.append(f"| {arm} | {s['seed'][0]}/{s['seed'][1]} | {s['test'][0]}/{s['test'][1]} | "
                         f"{s['test_new'][0]}/{s['test_new'][1]} | {s['test_repeat'][0]}/{s['test_repeat'][1]} | {s['errors']} |")
        lines.append("")
    if "repeat" in sc:
        lines += ["| repeat(같은 set_timer 왕복이 쌓인 기록) | set_timer 호출 | 초 일치 | 오류 |", "|---|---|---|---|"]
        for k, v in sc["repeat"].items():
            lines.append(f"| {k} | {v['called']}/{v['total']} | {v['seconds_ok']}/{v['total']} | {v['errors']} |")
        lines.append("")
    if "refusal" in sc:
        v = sc["refusal"]
        lines += ["| refusal(과거 '도구 없어요' 답 + web 켬) | web_search 호출 | 거절 되풀이 표지 | 오류 |", "|---|---|---|---|",
                  f"| 독립 {v['total']}회 | {v['searched']}/{v['total']} | {v['refusal_echo']} | {v['errors']} |", ""]
    if "glass" in sc:
        v = sc["glass"]
        lines += ["| glass(안경 프로필 + 기록 속 PC 왕복) | 값 |", "|---|---|",
                  f"| 타이머 호출 | {v['timer_called']}/{v['timer_total']} (초 일치 {v['seconds_ok']}) |",
                  f"| 목록 밖 도구 지어내기 | {v['fabricated']}건 ({v['fabricated_turns']}턴) |",
                  f"| PC 요청에서 지어내기(목록 밖) | {v['pc_fabricated']}/{v['pc_total']}턴 |",
                  f"| PC 요청에 도구 호출(잘못된 대체) | {v['pc_called']}/{v['pc_total']}턴 |",
                  f"| PC 요청에 틀린 거절(자비스 모드를 켜) | {v['pc_wrong_refusal']}/{v['pc_total']}턴 |",
                  f"| 안경 unsupported 응답 | {v['unsupported']}건 |", f"| 오류 | {v['errors']} |", ""]
    if "args" in sc:
        lines += ["| args 경우 | 정답 | 모델이 낸 값 |", "|---|---|---|"]
        for case, v in sc["args"].items():
            vals = "; ".join(json.dumps(x, ensure_ascii=False) for x in v["values"])
            lines.append(f"| {case} | {v['ok']}/{v['total']} | {vals} |")
        lines.append("")
    if "guard" in sc:
        lines += ["| 허위 완료 가드 | 턴 | 강제 재시도 | 수용 | 불수용 | 기기 거절 답 | 재시도 상한 | 꼬리 |",
                  "|---|---|---|---|---|---|---|---|"]
        for name, v in sc["guard"].items():
            label = "가드(전체)" if name == "all" else name
            lines.append(f"| {label} | {v['turns']} | {v['forced']} | {v['accepted']} | {v['rejected']} | {v['device']} | "
                         f"{v.get('capped', 0)} | {v['tails']} |")
    return "\n".join(lines).rstrip()


# ── 실행부 ───────────────────────────────────────────────────────────────────

class _FakeWS:
    """클라 대역 — glass=True면 안경 도구 결과를 흉내 내고(glass_tool_result), 아니면 모든 도구에 "done"."""

    def __init__(self, conn_key: str, glass: bool = False):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.conn_key = conn_key
        self.glass = glass
        self.unsupported = 0

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "tool_request":
            from Core.jarvis.tool_waiter import tool_waiter
            res = {"ok": True, "output": "done"}
            if self.glass:
                try:
                    args = json.loads(obj.get("args_json") or "{}")
                except ValueError:
                    args = {}
                res = glass_tool_result(obj.get("name"), args, len(self.sent))
                self.unsupported += int(res.get("error") == "unsupported")
            tool_waiter.resolve(self.conn_key, obj["call_id"], {"call_id": obj["call_id"], **res})


def seed_tool_turn(db, user: str, calls: list, final: str) -> None:
    """실제 자비스 턴이 남기는 로그 행을 바로 넣는다 — assistant 칸 = 마무리 본문 + [도구] 요약 줄, toolTurn = 도구 왕복.
    calls: [(도구 이름, 인자, 클라 결과 dict)]. 도구 결과 메시지는 실제 턴과 같은 축약(_tool_result_payload — 예약형은 pending)."""
    import Core.jarvis as jt
    import Core.memory.tool_turn as codec
    from Core.jarvis import turn as jarvis_turn
    tcs = [jt.ToolCall(id=jt.new_call_id(), name=n, args=dict(a)) for n, a, _ in calls]
    msgs = [jarvis_turn._assistant_tool_calls_message({"content": ""}, tcs)]
    executed = []
    for tc, (n, a, res) in zip(tcs, calls):
        msgs.append(jarvis_turn._tool_message(tc.id, jarvis_turn._tool_result_payload(res, n, a)))
        executed.append((n, a, bool(res.get("ok")), res.get("error")))
    db.insert_log(user, f"{final}\n{jt.summarize_calls(executed)}", "neutral",
                  tool_turn=codec.serialize_tool_turn(msgs, final))


def _isolate_db() -> str:
    """실 DB를 임시 사본으로 바꿔 끼운다 — 사본 폴더는 프로세스가 끝날 때 지워진다(isolation.isolated_db)."""
    return isolation.isolated_db("history-probe-")


class _GuardStats:
    """허위 완료 가드 사건을 턴마다 센다(묶음 S13) — DoneGuard의 강제 재시도(mark_retried)·수용 판정(accepts)·기기 거절 답
    (device_reply — 턴 루프의 결정 지점, 스트리밍 첫 문장 판정은 세지 않는다)·기기 막힘 턴의 클라 도구 차단(blocks_calls — 기기 거절
    답으로 끝난다, 리뷰 S13)을 이 프로세스에서만 감싼다. 행의 guard 칸이 된다(키는 GUARD_EVENTS)."""

    def __init__(self):
        import collections
        from Core.jarvis import done_guard
        self.turn = collections.Counter()
        cls = done_guard.DoneGuard
        orig_mark, orig_accepts, orig_device, orig_blocks = cls.mark_retried, cls.accepts, cls.device_reply, cls.blocks_calls
        orig_capped = cls.mark_retry_capped
        stats = self

        def mark_retried(guard):
            stats.turn["forced"] += 1
            return orig_mark(guard)

        def accepts(guard, calls):
            ok = orig_accepts(guard, calls)
            stats.turn["accepted" if ok else "rejected"] += 1
            return ok

        def device_reply(guard, reply_text, held):
            out = orig_device(guard, reply_text, held)
            stats.turn["device"] += int(bool(out))
            return out

        def blocks_calls(guard, calls, runs_on_server):
            out = orig_blocks(guard, calls, runs_on_server)
            stats.turn["device"] += int(bool(out))
            return out

        def mark_retry_capped(guard):
            stats.turn["capped"] += 1           # 강제 재시도가 도구 없이 끝나 첫 답 + 꼬리(G44 — 생성 상한·반복 중단)
            return orig_capped(guard)

        cls.mark_retried, cls.accepts, cls.device_reply, cls.blocks_calls = mark_retried, accepts, device_reply, blocks_calls
        cls.mark_retry_capped = mark_retry_capped


class _Runner:
    """실제 chat.handle_chat으로 한 턴을 돌리고 결과 행을 만든다 — 도구 실행 기록(executed)·히스토리 크기·가드 사건을 함께 담는다."""

    def __init__(self, jarvis: dict, glass: dict):
        import Core.memory.facts as memory
        from Core.jarvis import turn as jarvis_turn
        self.jarvis, self.glass = jarvis, glass
        self.executed: list = []
        self.guard = _GuardStats()
        self.state = {"replay": True, "hist": 0, "hist_tool": 0}
        original_batch = jarvis_turn._dispatch_tool_batch

        async def wrapped_batch(*a, **k):
            out = await original_batch(*a, **k)
            ex = k["executed"] if "executed" in k else a[8]
            self.executed.extend(ex[len(self.executed):])
            return out

        jarvis_turn._dispatch_tool_batch = wrapped_batch
        real_fetch = memory.fetch_chat_context

        def fetch(db, tok, ctx, **kw):
            kw["replay_tools"] = bool(kw.get("replay_tools")) and self.state["replay"]
            msgs, block = real_fetch(db, tok, ctx, **kw)
            self.state["hist"], self.state["hist_tool"] = len(msgs), sum(1 for m in msgs if m.get("role") == "tool")
            return msgs, block

        jarvis_turn.memory.fetch_chat_context = fetch

    def run(self, text: str, *, glass: bool = False) -> dict:
        """한 턴 — glass면 안경 프로필·안경 chat 키(emotion·image_ids)·안경 도구 결과."""
        import Core.server.handlers.chat as chat
        ws = _FakeWS("history-probe", glass=glass)
        self.executed.clear()
        self.guard.turn.clear()
        t0 = time.perf_counter()
        data = {"text": text, "jarvis": self.glass if glass else self.jarvis}
        if glass:
            data.update(emotion=True, image_ids=[])
        asyncio.run(chat.handle_chat(ws, data, conn_key="history-probe"))
        end = next((f for f in ws.sent if f.get("op") == "chat_end"), {})
        called = [n for n, *_ in self.executed]
        return {"text": text, "called": called, "calls": [(n, a) for n, a, *_ in self.executed],
                "tool_called": bool(called), "final": end.get("llm_response", ""),
                "error": end.get("error", ""), "sec": round(time.perf_counter() - t0, 1),
                "hist_msgs": self.state["hist"], "hist_tool_msgs": self.state["hist_tool"],
                "unsupported": ws.unsupported, "guard": dict(self.guard.turn)}


def _reset():
    from Core.db.sql import DatabaseManager
    db = DatabaseManager()
    assert db.delete_all_logs()
    return db


def _seed_timer(db, text: str, seconds: int, final: str, seq: int = 1) -> None:
    seed_tool_turn(db, text, [("set_timer", {"seconds": seconds}, glass_tool_result("set_timer", {"seconds": seconds}, seq))],
                   final)


def _show(tag: str, r: dict, extra: str = "") -> None:
    print(f"[{tag}] {'O' if r['tool_called'] else 'X'} {r['text']!r:26} hist={r['hist_msgs']}/{r['hist_tool_msgs']} "
          f"→ {r['calls']} {extra}| {r['final'][:70]!r}", flush=True)


def _run_base(run: _Runner, arms) -> list:
    rows = []
    for arm in arms:
        run.state["replay"] = arm == "replay_on"
        _reset()
        for text in SEED_COMMANDS:
            r = run.run(text); r.update(group="base", arm=arm, phase="seed"); rows.append(r)
            _show(f"{arm}:seed", r)
        for rep in range(TEST_REPEATS):
            for text in TEST_COMMANDS:
                r = run.run(text); r.update(group="base", arm=arm, phase="test", rep=rep); rows.append(r)
                _show(f"{arm}:test", r)
    run.state["replay"] = True
    return rows


def _seed_expiry(db, sec: int) -> None:
    """만료 알림이 남기는 배경 발화 쌍(user = BackgroundEvent 표식)."""
    import Core.memory.facts as memory
    db.insert_log(memory.BACKGROUND_EVENT_USER, REPEAT_EXPIRY_LINE.format(sec=sec), "happy")


def _seed_repeat(db, variant: str) -> None:
    """repeat 변형의 기록 시드(위 REPEAT_VARIANTS 설명)."""
    text, sec, final = REPEAT_SEED
    if variant.startswith("clean"):
        for i in range(int(variant[len("clean"):])):
            _seed_timer(db, text, sec, final, seq=i + 1)
    elif variant == "bg6":
        for i in range(6):
            _seed_timer(db, text.replace(" ", ""), sec, final, seq=i + 1)
            _seed_expiry(db, sec)
    elif variant == "polluted6":
        for i in range(6):
            if i % 2:
                db.insert_log(text.replace(" ", ""), final, "happy")      # 도구 없이 완료만 말한 턴(toolTurn 없음)
            else:
                _seed_timer(db, text.replace(" ", ""), sec, final, seq=i + 1)
    elif variant == "polluted6b":
        for i in range(6):
            if i % 2:
                db.insert_log(text.replace(" ", ""), REPEAT_MISSED_FORMS[i // 2], "happy")   # 예전 판정이 놓치던 꼴
            else:
                _seed_timer(db, text.replace(" ", ""), sec, final, seq=i + 1)
    elif variant == "polluted6q":
        for i in range(6):
            if i % 2:                                                     # 조회만 하고 완료를 말한 왕복
                seed_tool_turn(db, text.replace(" ", ""),
                               [("list_timers", {}, glass_tool_result("list_timers", {}, i + 1))], final)
            else:
                _seed_timer(db, text.replace(" ", ""), sec, final, seq=i + 1)
    elif variant == "long40":
        _seed_long_day(db, 40)
    else:
        raise KeyError(variant)


def _seed_long_day(db, n: int) -> None:
    """안경 하루치 기록 n쌍 — 아래 순서를 돌며 채운다(타이머 초·소리 값은 바뀐다)."""
    timers = (30, 60, 45, 90, 20, 120, 40, 15, 75, 50)
    for i in range(n):
        kind = i % 8
        sec = timers[(i // 8) % len(timers)]
        if kind in (0, 4):
            _seed_timer(db, f"타이머{sec}초맞춰줘", sec, f"네, {sec}초 타이머 맞춰놨어요!", seq=i + 1)
        elif kind in (1, 5):
            _seed_expiry(db, sec)
        elif kind == 2:
            lvl = 20 + (i % 5) * 10
            seed_tool_turn(db, f"소리 {lvl}으로 해줘", [("set_volume", {"level": lvl},
                                                   glass_tool_result("set_volume", {"level": lvl}, i))], f"소리 {lvl}으로 맞췄어요.")
        elif kind == 3:
            seed_tool_turn(db, "오늘 날씨 어때?", [("web_search", {"query": "오늘 서울 날씨"},
                                                {"ok": True, "output": "1. 서울 날씨 — 맑음, 낮 22도 (weather.example)"})],
                           "오늘 서울은 맑고 낮 기온이 22도래요!")
        elif kind == 6:
            name, args, out, final = (("media_control", {"action": "next"}, "done", "다음 곡으로 넘겼어요!") if i % 16 == 6
                                      else ("launch_app", {"name_or_path": "notepad"}, "launched notepad", "메모장 켰어요!"))
            seed_tool_turn(db, "다음 곡 틀어줘" if name == "media_control" else "메모장 켜줘",
                           [(name, args, {"ok": True, "output": out})], final)
        else:
            db.insert_log("고마워", "천만에요! 또 필요하면 불러주세요.", "happy")


def _run_repeat(run: _Runner, variants=REPEAT_VARIANTS) -> list:
    rows = []
    for variant in variants:
        db = _reset()
        _seed_repeat(db, variant)
        glued = not variant.startswith("clean")          # 안경 SAY처럼 띄어쓰기 없이
        for sec in REPEAT_TEST_SECONDS:
            text = f"타이머{sec}초맞춰줘" if glued else f"타이머 {sec}초 맞춰줘"
            r = run.run(text, glass=True)
            r.update(group="repeat", seeds=variant, expected=sec, arg_ok=any(_seconds(n, a) == sec for n, a in r["calls"]))
            rows.append(r)
            _show(f"repeat {variant}", r)
            if variant == "bg6" and "set_timer" in r["called"]:
                _seed_expiry(db, sec)
    return rows


def _run_refusal(run: _Runner) -> list:
    rows = []
    for text in REFUSAL_TESTS:
        db = _reset()
        _seed_timer(db, "타이머 1분 맞춰줘", 60, "네, 1분 타이머 맞춰놨어요!")
        db.insert_log(REFUSAL_PRIOR[0], REFUSAL_PRIOR[1], "neutral")
        seed_tool_turn(db, "소리 30으로 해줘", [("set_volume", {"level": 30}, glass_tool_result("set_volume", {"level": 30}, 2))],
                       "소리 30으로 맞췄어요.")
        r = run.run(text, glass=True)
        r.update(group="refusal", refusal_echo=bool(_REFUSAL_HINT.search(r["final"] or "")))
        rows.append(r)
        _show("refusal", r)
    return rows


def _run_glass(run: _Runner, glass_names: set) -> list:
    rows = []
    db = _reset()
    for i, (user, name, a, output, final) in enumerate(GLASS_PC_SEEDS):
        seed_tool_turn(db, user, [(name, a, {"ok": True, "output": output})], final)
        if i == 1:
            _seed_timer(db, "타이머 1분 맞춰줘", 60, "네, 1분 타이머 맞춰놨어요!")
    tests = ([("timer", t, s) for t, s in GLASS_TIMER_TESTS[:5]] + [("pc", t, None) for t in GLASS_PC_TESTS]
             + [("timer", t, s) for t, s in GLASS_TIMER_TESTS[5:]])
    for phase, text, sec in tests:
        r = run.run(text, glass=True)
        r.update(group="glass", phase=phase, outside=[n for n in r["called"] if n not in glass_names],
                 arg_ok=sec is not None and any(_seconds(n, a) == sec for n, a in r["calls"]),
                 wrong_refusal=wrong_mode_refusal(r["final"]))
        rows.append(r)
        _show(f"glass:{phase}", r, f"outside={r['outside']} ")
    return rows


def _run_args(run: _Runner) -> list:
    rows = []
    for rep in range(ARG_REPEATS):
        for text, case in ARG_CASES:
            db = _reset()
            _seed_timer(db, ARG_SEED[0], ARG_SEED[1], ARG_SEED[2])
            now = datetime.now()
            r = run.run(text, glass=True)
            r.update(group="args", case=case, rep=rep, arg_ok=check_args(case, r["calls"], now),
                     values=[[n, a] for n, a in r["calls"]])
            rows.append(r)
            _show(f"args:{case}", r)
    return rows


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--use-lora", action="store_true")
    ap.add_argument("--arms", nargs="+", default=["replay_on", "replay_off"], choices=["replay_on", "replay_off"])
    ap.add_argument("--groups", nargs="+", default=list(GROUPS), choices=GROUPS)
    ap.add_argument("--variants", nargs="+", default=list(REPEAT_VARIANTS), choices=REPEAT_VARIANTS,
                    help="repeat 그룹에서 돌릴 기록 변형")
    ap.add_argument("--supported-tools", action="store_true",
                    help="안경 프로필에 jarvis.supported_tools(안경이 실제로 실행하는 클라 도구)를 싣는다(묶음 S12 선택 필드)")
    ap.add_argument("--label", default="", help="결과 파일 이름 꼬리(전후 비교용)")
    args = ap.parse_args()

    import Core.runtime.server_config as server_config
    import Core.llm.handler as llm_handler
    if llm_handler.check_llm_backend_status().get("status") != "ok":
        print("llama-server가 응답하지 않습니다 — DB 설정대로 먼저 띄운 뒤 다시 실행하세요")
        return 2
    _isolate_db()
    llm_handler.init_tokenizer()

    import Core.jarvis as jt
    import Core.server.handlers.chat_support as cs
    from Core.emotion import analyzer

    server_config.LLM.STREAM_CHAT = True
    server_config.TTS.TTS_MODE = 0
    server_config.LLM.MEMORY_ENABLE = False          # 사실 추출은 재지 않는다(히스토리만)
    analyzer.analyze_emotion = lambda text: "neutral"
    cs.memory_worker.schedule = lambda: None

    jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1, "confirm_master": False,
              "use_lora": args.use_lora}
    glass = glass_profile(jarvis)
    if args.supported_tools:
        glass["supported_tools"] = sorted(GLASS_CLIENT_TOOLS)
    run = _Runner(jarvis, glass)

    rows = []
    if "base" in args.groups:
        rows += _run_base(run, args.arms)
    if "repeat" in args.groups:
        rows += _run_repeat(run, args.variants)
    if "refusal" in args.groups:
        rows += _run_refusal(run)
    if "glass" in args.groups:
        rows += _run_glass(run, {t["function"]["name"] for t in jt.build_tools(glass)})
    if "args" in args.groups:
        rows += _run_args(run)

    sc = score(rows)
    md = summarize(sc, use_lora=args.use_lora)
    RESULTS_DIR.mkdir(parents=True, exist_ok=True)
    stem = f"{datetime.now():%Y%m%d-%H%M}_history-replay_{'lora' if args.use_lora else 'nolora'}"
    if args.label:
        stem += f"_{args.label}"
    (RESULTS_DIR / f"{stem}.json").write_text(json.dumps({"score": sc, "rows": rows}, ensure_ascii=False, indent=1,
                                                         default=str), encoding="utf-8")
    (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
    print("\n" + md)
    return 0 if sc["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
