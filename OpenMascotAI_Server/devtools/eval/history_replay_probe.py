# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/history_replay_probe.py
# 자비스 히스토리 실측 프로브(스펙 2026-09-24 jarvis-history-replay §6) — 기존 배터리(web_autosearch_battery)가
# 히스토리·기억을 빈 값으로 스텁하던 공백을 메운다. 실제 코드 경로(실 DB 기록 → fetch_chat_context → 컨텍스트
# 가드)로 시드 명령을 쌓아 가며 도구 호출률을 잰다.
#
# 사용법(서버 루트에서, llama-server가 DB 설정대로 떠 있어야 한다):
#   python -m devtools.eval.history_replay_probe [--use-lora] [--arms replay_on replay_off]
#   replay_on  = 현행 코드(자비스 턴이 로그 toolTurn을 복원한 히스토리를 본다)
#   replay_off = fetch_chat_context의 replay_tools만 False로 강제(수정 전 평문 뷰 — 회귀 대조군)
# 결과: devtools/eval/results/<날짜>_history-replay_<lora|nolora>.json + .md
# 실 DB는 임시 폴더로 복사한 뒤 로그를 비우고 쓴다(격리). 클라 실행 도구는 FakeWS가 즉시 {"ok": true, "output": "done"}.
# EN: History-aware Jarvis probe — seeds real turns (with DB logging) and measures tool-call rate as history grows,
#     comparing the replayed-tool-turn view (current code) against the plain view (pre-fix control).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import asyncio
import json
import os
import shutil
import tempfile
import time
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace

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


def score(rows: list) -> dict:
    """arm별 시드/시험 호출률. 합격선: replay_on 시험 새 도구 6종 × 반복 전부 호출."""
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
    on = out.get("replay_on")
    out["passed"] = bool(on) and on["test_new"][0] == on["test_new"][1] and on["errors"] == 0
    return out


def summarize(sc: dict, *, use_lora: bool) -> str:
    lines = [f"### history-replay / LoRA {'ON' if use_lora else 'OFF'} — {'PASS' if sc['passed'] else 'FAIL'}", "",
             "| arm | 시드 호출 | 시험 전체 | 시험 새 도구 | 시험 재요청 계열 | 오류 |", "|---|---|---|---|---|---|"]
    for arm, s in sc.items():
        if arm == "passed":
            continue
        lines.append(f"| {arm} | {s['seed'][0]}/{s['seed'][1]} | {s['test'][0]}/{s['test'][1]} | "
                     f"{s['test_new'][0]}/{s['test_new'][1]} | {s['test_repeat'][0]}/{s['test_repeat'][1]} | {s['errors']} |")
    return "\n".join(lines)


class _FakeWS:
    def __init__(self, conn_key: str):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.conn_key = conn_key

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") == "tool_request":
            from Core.jarvis.tool_waiter import tool_waiter
            tool_waiter.resolve(self.conn_key, obj["call_id"],
                                {"call_id": obj["call_id"], "ok": True, "output": "done"})


def _isolate_db() -> str:
    import Core.runtime.server_config as server_config
    tmp = tempfile.mkdtemp(prefix="history-probe-")
    dst = os.path.join(tmp, os.path.basename(server_config.DB_PATH))
    shutil.copy2(server_config.DB_PATH, dst)
    server_config.DB_PATH = dst
    server_config.reload()
    return dst


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--use-lora", action="store_true")
    ap.add_argument("--arms", nargs="+", default=["replay_on", "replay_off"], choices=["replay_on", "replay_off"])
    args = ap.parse_args()

    import Core.runtime.server_config as server_config
    import Core.llm.handler as llm_handler
    if llm_handler.check_llm_backend_status().get("status") != "ok":
        print("llama-server가 응답하지 않습니다 — DB 설정대로 먼저 띄운 뒤 다시 실행하세요")
        return 2
    _isolate_db()
    llm_handler.init_tokenizer()

    import Core.memory.facts as memory
    import Core.server.handlers.chat as chat
    import Core.server.handlers.chat_support as cs
    from Core.db.sql import DatabaseManager
    from Core.emotion import analyzer
    from Core.jarvis import turn as jarvis_turn

    server_config.LLM.STREAM_CHAT = True
    server_config.TTS.TTS_MODE = 0
    server_config.LLM.MEMORY_ENABLE = False          # 사실 추출은 재지 않는다(히스토리만)
    analyzer.analyze_emotion = lambda text: "neutral"
    cs.memory_worker.schedule = lambda: None

    executed: list = []
    original_batch = jarvis_turn._dispatch_tool_batch

    async def wrapped_batch(*a, **k):
        out = await original_batch(*a, **k)
        ex = k["executed"] if "executed" in k else a[8]
        executed.extend(ex[len(executed):])
        return out

    jarvis_turn._dispatch_tool_batch = wrapped_batch

    real_fetch = memory.fetch_chat_context
    state = {"replay": True, "hist": 0, "hist_tool": 0}

    def fetch(db, tok, ctx, **kw):
        kw["replay_tools"] = bool(kw.get("replay_tools")) and state["replay"]
        msgs, block = real_fetch(db, tok, ctx, **kw)
        state["hist"], state["hist_tool"] = len(msgs), sum(1 for m in msgs if m.get("role") == "tool")
        return msgs, block

    jarvis_turn.memory.fetch_chat_context = fetch
    jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 5, "confirm_wait": 1, "confirm_master": False,
              "use_lora": args.use_lora}

    async def run_one(text: str) -> dict:
        ws = _FakeWS("history-probe")
        executed.clear()
        t0 = time.perf_counter()
        await chat.handle_chat(ws, {"text": text, "jarvis": jarvis}, conn_key="history-probe")
        end = next((f for f in ws.sent if f.get("op") == "chat_end"), {})
        called = [n for n, *_ in executed]
        return {"text": text, "called": called, "tool_called": bool(called), "final": end.get("llm_response", ""),
                "error": end.get("error", ""), "sec": round(time.perf_counter() - t0, 1),
                "hist_msgs": state["hist"], "hist_tool_msgs": state["hist_tool"]}

    rows = []
    for arm in args.arms:
        state["replay"] = arm == "replay_on"
        assert DatabaseManager().delete_all_logs()
        for text in SEED_COMMANDS:
            r = asyncio.run(run_one(text)); r.update(arm=arm, phase="seed"); rows.append(r)
            print(f"[{arm}:seed] {'O' if r['tool_called'] else 'X'} {text!r:24} hist={r['hist_msgs']}/{r['hist_tool_msgs']} → {r['called']}")
        for rep in range(TEST_REPEATS):
            for text in TEST_COMMANDS:
                r = asyncio.run(run_one(text)); r.update(arm=arm, phase="test", rep=rep); rows.append(r)
                print(f"[{arm}:test] {'O' if r['tool_called'] else 'X'} {text!r:24} hist={r['hist_msgs']}/{r['hist_tool_msgs']} → {r['called']} | {r['final'][:60]!r}")

    sc = score(rows)
    md = summarize(sc, use_lora=args.use_lora)
    RESULTS_DIR.mkdir(parents=True, exist_ok=True)
    stem = f"{datetime.now():%Y%m%d-%H%M}_history-replay_{'lora' if args.use_lora else 'nolora'}"
    (RESULTS_DIR / f"{stem}.json").write_text(json.dumps({"score": sc, "rows": rows}, ensure_ascii=False, indent=1),
                                               encoding="utf-8")
    (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
    print("\n" + md)
    return 0 if sc["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
