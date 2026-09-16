# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/web_autosearch_battery.py
# 자율 웹 검색 실측 배터리 (스펙 2026-09-02 §7).
#
# 사용법(서버 루트에서, llama-server가 DB 설정대로 떠 있어야 한다.
#        TTS_MODE != 0이면 TTS 서버(GPT-SoVITS)도 함께 떠 있어야 한다 — SegmentEmitter.emit(segment_stream)이
#        세그먼트마다 음성을 합성하므로, TTS를 끄면 first_audio는 '첫 소리'가 아니라
#        '첫 세그먼트 프레임' 시각을 재는 값이 된다):
#   python -m devtools.eval.web_autosearch_battery --mode chat   --character lucia
#   python -m devtools.eval.web_autosearch_battery --mode jarvis --character hiyori --use-lora
#   python -m devtools.eval.web_autosearch_battery --mode jarvis-new --character lucia [--use-lora]
#     ↑ 2026-09-11 보강 도구(반복 알림·포모도로·undo·루틴·브라우저 URL·출력 장치) — 발화마다 기대 도구·인자를 판정
# 결과: devtools/eval/results/<날짜>_<mode>_<character>.json + 같은 이름 .md (스펙 부록에 붙일 표)
#
# 실 DB는 임시 폴더로 복사해 쓴다(격리). 대화 히스토리·로그 기록은 끊어 발화 간 독립성을 확보한다.
# 클라 실행 도구(자비스 모드)는 FakeWS가 즉시 {"ok": true, "output": "done"}으로 응답한다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import asyncio
import json
import os
import shutil
import statistics
import tempfile
import time
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace

import Core.jarvis as jt
import Core.runtime.server_config as server_config

from devtools.eval import prompts_web

RESULTS_DIR = Path(__file__).resolve().parent / "results"
_SERVER_PHRASES = {p for variants in jt.TOOL_SAY.values() for p in variants}


# ── 순수 채점부(테스트 대상) ────────────────────────────────────────────────────

def classify_phrase_source(ops: list, segments: list, searched: bool) -> str:
    """검색 턴의 한마디 출처 — 'server'(TOOL_SAY 문구) / 'model'(모델 평문) / 'none'(침묵) / 'n/a'(검색 없음).

    모델이 우연히 TOOL_SAY와 똑같은 문장을 냈으면 'server'로 세어진다 — 참고 지표일 뿐 합격 판정에는 안 쓴다.
    """
    if not searched:
        return "n/a"
    if "status:tool_running" not in ops:
        return "none"
    first_tool = ops.index("status:tool_running")
    if "chat_segment" not in ops[:first_tool]:
        return "none"
    return "server" if segments and segments[0] in _SERVER_PHRASES else "model"


def score_chat(pos: list, neg: list) -> dict:
    """스펙 §7 합격선 — 재현율 ≥18/20, 오호출 ≤1/20, 검색 턴 한마디 = 검색 턴 수."""
    recall = sum(1 for r in pos if r["searched"])
    false_calls = sum(1 for r in neg if r["searched"])
    searched_rows = [r for r in pos if r["searched"]]
    phrase_ok = sum(1 for r in searched_rows if r.get("phrase") in ("server", "model"))
    phrase_model = sum(1 for r in searched_rows if r.get("phrase") == "model")
    lat = [r["first_audio"] for r in pos + neg if r.get("first_audio") is not None]
    return {
        "recall": recall, "false_calls": false_calls,
        "phrase_ok": phrase_ok, "phrase_model": phrase_model,
        "first_audio_p50": round(statistics.median(lat), 2) if lat else None,
        "passed": recall >= 18 and false_calls <= 1 and phrase_ok == len(searched_rows),
    }


def _arg(args: dict, key: str) -> str:
    return str((args or {}).get(key) or "").strip().lower()


# 신규 도구 배터리의 인자 검사 — 이름 → (executed의 (name, args)) → 통과 여부. 없는 이름은 항상 통과.
NEW_TOOL_ARG_CHECKS = {
    "repeat_daily": lambda calls: any(_arg(a, "repeat") == "daily" for n, a in calls if n in ("add_reminder", "set_alarm")),
    "repeat_weekdays": lambda calls: any(_arg(a, "repeat") == "weekdays" for n, a in calls if n in ("add_reminder", "set_alarm")),
    "repeat_weekly": lambda calls: any(_arg(a, "repeat") == "weekly" for n, a in calls if n in ("add_reminder", "set_alarm")),
    "routine_save": lambda calls: any(n == "routine" and _arg(a, "action") == "save" and (a.get("last_n") or a.get("steps")) for n, a in calls),
    "routine_save_last3": lambda calls: any(n == "routine" and _arg(a, "action") == "save" and str(a.get("last_n")) == "3" for n, a in calls),
    "routine_run": lambda calls: any(n == "routine" and _arg(a, "action") == "run" and _arg(a, "name") for n, a in calls),
    "routine_list": lambda calls: any(n == "routine" and _arg(a, "action") == "list" for n, a in calls),
    "routine_delete": lambda calls: any(n == "routine" and _arg(a, "action") == "delete" and _arg(a, "name") for n, a in calls),
    "audio_device": lambda calls: any(n == "set_audio_output" and _arg(a, "device") for n, a in calls),
}


def score_new_tools(rows: list) -> dict:
    """신규 도구 배터리 — 도구 정답·인자 정답 수. 합격선 = 도구 정답 ≥ 90%, 인자 정답 ≥ 80%(검사 있는 행 기준)."""
    tool_ok = sum(1 for r in rows if r["tool_ok"])
    checked = [r for r in rows if r.get("arg_check")]
    arg_ok = sum(1 for r in checked if r["arg_ok"])
    return {"tool_ok": tool_ok, "total": len(rows), "arg_ok": arg_ok, "arg_total": len(checked),
            "passed": len(rows) > 0 and tool_ok >= 0.9 * len(rows) and (not checked or arg_ok >= 0.8 * len(checked))}


def summarize_new_tools(score: dict, rows: list, *, character: str, use_lora: bool) -> str:
    verdict = "PASS" if score["passed"] else "FAIL"
    lines = [f"### jarvis-new / {character} / LoRA {'ON' if use_lora else 'OFF'} — {verdict}", "",
             f"도구 정답 {score['tool_ok']}/{score['total']} · 인자 정답 {score['arg_ok']}/{score['arg_total']}", "",
             "| 발화 | 기대 | 호출 | 도구 | 인자 |", "|---|---|---|---|---|"]
    for r in rows:
        lines.append(f"| {r['text']} | {'/'.join(sorted(r['expected']))} | {', '.join(r['called']) or '—'} | "
                     f"{'O' if r['tool_ok'] else 'X'} | {('O' if r['arg_ok'] else 'X') if r.get('arg_check') else '-'} |")
    return "\n".join(lines)


def summarize(score: dict, *, mode: str, character: str) -> str:
    verdict = "PASS" if score["passed"] else "FAIL"
    lines = [f"### {mode} / {character} — {verdict}", "",
             "| 항목 | 값 |", "|---|---|",
             f"| 재현율 | {score['recall']}/20 |",
             f"| 오호출 | {score['false_calls']}/20 |",
             f"| 한마디(검색 턴) | {score['phrase_ok']} (모델 문구 {score['phrase_model']}) |",
             f"| 첫 소리 p50 | {score['first_audio_p50']}s |"]
    return "\n".join(lines)


# ── 실행부 ───────────────────────────────────────────────────────────────────

class _FakeWS:
    def __init__(self, conn_key: str):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.t0 = time.perf_counter()
        self.first_segment_at = None
        self.conn_key = conn_key

    async def send_json(self, obj):
        self.sent.append(obj)
        op = obj.get("op")
        if op == "chat_segment" and self.first_segment_at is None:
            self.first_segment_at = time.perf_counter() - self.t0
        if op == "tool_request":
            from Core.jarvis.tool_waiter import tool_waiter
            tool_waiter.resolve(self.conn_key, obj["call_id"],
                                {"call_id": obj["call_id"], "ok": True, "output": "done"})

    def ops(self):
        return [f.get("op") if f.get("op") != "status" else f"status:{f.get('stage')}" for f in self.sent]

    def segments(self):
        return [f["text"] for f in self.sent if f.get("op") == "chat_segment"]


def _isolate_db() -> str:
    tmp = tempfile.mkdtemp(prefix="battery-")
    dst = os.path.join(tmp, os.path.basename(server_config.DB_PATH))
    shutil.copy2(server_config.DB_PATH, dst)
    server_config.DB_PATH = dst
    server_config.reload()
    return dst


async def _run_one(text: str, *, jarvis: dict | None, executed: list) -> dict:
    import Core.server.handlers.chat as chat
    ws = _FakeWS("battery")
    data = {"text": text}
    if jarvis is not None:
        data["jarvis"] = jarvis
    executed.clear()
    await chat.handle_chat(ws, data, conn_key="battery")
    ops = ws.ops()
    segs = ws.segments()
    called = [name for name, *_ in executed]
    searched = "web_search" in called
    return {"text": text, "ops": ops, "segments": segs, "called": called,
            "searched": searched, "tool_called": bool(called),
            "phrase": classify_phrase_source(ops, segs, searched),
            "first_audio": ws.first_segment_at,
            "final": next((f["llm_response"] for f in ws.sent if f.get("op") == "chat_end"), "")}


def _hook_executed(executed: list):
    """_dispatch_tool_batch가 채우는 executed 리스트를 밖에서 보기 위해 감싼다.
    시그니처 변화(cancel_ev·say_emit·server_only …)에 흔들리지 않도록 *args/**kwargs로 그대로 넘긴다.
    executed는 위치 인자 9번째(index 8) 또는 키워드 `executed`로 온다."""
    from Core.jarvis import turn as jarvis_turn
    original = jarvis_turn._dispatch_tool_batch

    async def wrapped(*args, **kwargs):
        out = await original(*args, **kwargs)
        exec_list = kwargs["executed"] if "executed" in kwargs else args[8]
        executed.extend(exec_list[len(executed):])
        return out

    jarvis_turn._dispatch_tool_batch = wrapped


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--mode", choices=["chat", "jarvis", "jarvis-new"], required=True)
    ap.add_argument("--character", required=True, help="결과 파일 이름용 라벨(lucia/hiyori)")
    ap.add_argument("--use-lora", action="store_true", help="자비스 모드에서 use_lora=true로 실행")
    args = ap.parse_args()

    # 측정 환경 고정 — 일반 채팅 웹 도구 루프를 켠다(DB 설정과 무관하게, 결과 JSON의 "env"에 기록).
    import Core.runtime.server_config as server_config
    server_config.LLM.CHAT_WEB_TOOLS = True

    import Core.llm.handler as llm_handler
    status = llm_handler.check_llm_backend_status()
    if status.get("status") != "ok":
        print("llama-server가 응답하지 않습니다 — DB 설정대로 먼저 띄운 뒤 다시 실행하세요"
              f" (status={status})")
        return 2

    _isolate_db()
    import Core.memory.facts as memory
    from Core.jarvis import turn as jarvis_turn
    llm_handler.init_tokenizer()
    # 발화 간 독립: 히스토리 없음, 로그 기록 없음, 요약 없음
    # 시그니처 변화(view_reserve_tokens 등 키워드 추가)에 흔들리지 않게 *args/**kwargs로 받는다
    memory.fetch_chat_context = lambda *a, **k: ([], "")

    async def _no_log(*a, **k):
        return None

    jarvis_turn.record_log = _no_log
    server_config.LLM.MEMORY_ENABLE = False
    server_config.LLM.STREAM_CHAT = True

    executed: list = []
    _hook_executed(executed)

    if args.mode == "jarvis-new":
        # 발화들이 전제하는 저장 루틴 이름을 클라처럼 실어 보낸다(jarvis.routines → routine 설명 "Saved: …").
        jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1,
                  "confirm_master": False, "use_lora": args.use_lora, "routines": ["출근 모드", "작업 세트"]}
        rows = []
        for text, expected, check in prompts_web.JARVIS_NEW_TOOLS:
            r = asyncio.run(_run_one(text, jarvis=jarvis, executed=executed))
            calls = [(name, a) for name, a, *_ in executed]
            r["expected"] = sorted(expected); r["arg_check"] = check
            r["tool_ok"] = any(n in expected for n, _ in calls)
            r["arg_ok"] = NEW_TOOL_ARG_CHECKS[check](calls) if check else True
            r["args"] = [a for _, a in calls]
            rows.append(r)
            print(f"[{'O' if r['tool_ok'] else 'X'}] {text!r:34} → {r['called']} args={r['args']}")
        score = score_new_tools(rows)
        md = summarize_new_tools(score, rows, character=args.character, use_lora=args.use_lora)
        RESULTS_DIR.mkdir(parents=True, exist_ok=True)
        stem = f"{datetime.now():%Y%m%d-%H%M}_jarvis-new_{args.character}_{'lora' if args.use_lora else 'nolora'}"
        (RESULTS_DIR / f"{stem}.json").write_text(json.dumps({"score": score, "rows": rows}, ensure_ascii=False, indent=1), encoding="utf-8")
        (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
        print("\n" + md)
        return 0 if score["passed"] else 1

    if args.mode == "chat":
        jarvis = None
        pos_prompts, neg_prompts = prompts_web.SEARCH_NEEDED, prompts_web.NO_SEARCH
    else:
        jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1,
                  "confirm_master": False, "use_lora": args.use_lora}
        pos_prompts, neg_prompts = prompts_web.JARVIS_TOOL_NEEDED, prompts_web.JARVIS_NO_TOOL

    pos, neg = [], []
    for text in pos_prompts:
        r = asyncio.run(_run_one(text, jarvis=jarvis, executed=executed))
        if args.mode == "jarvis":
            r["searched"] = r["tool_called"]
        pos.append(r)
        print(f"[+] {text!r:40} → called={r['called']} phrase={r['phrase']} first={r['first_audio']}")
    for text in neg_prompts:
        r = asyncio.run(_run_one(text, jarvis=jarvis, executed=executed))
        if args.mode == "jarvis":
            r["searched"] = r["tool_called"]
        neg.append(r)
        print(f"[-] {text!r:40} → called={r['called']}")

    score = score_chat(pos, neg)
    if args.mode == "jarvis":
        score["passed"] = score["recall"] == 20 and score["false_calls"] <= 1
    md = summarize(score, mode=args.mode, character=args.character)
    RESULTS_DIR.mkdir(parents=True, exist_ok=True)
    stem = f"{datetime.now():%Y%m%d-%H%M}_{args.mode}_{args.character}"
    (RESULTS_DIR / f"{stem}.json").write_text(
        json.dumps({"score": score, "env": {"CHAT_WEB_TOOLS": "on"},
                    "pos": pos, "neg": neg}, ensure_ascii=False, indent=1), encoding="utf-8")
    (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
    print("\n" + md)
    return 0 if score["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
