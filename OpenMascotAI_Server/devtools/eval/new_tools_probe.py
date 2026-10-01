# ──────────────────────────────────────────────────────────────────────────────
# devtools/eval/new_tools_probe.py
# 자비스 새 도구 실측 프로브(보고서 F19·F20·F21, 묶음 S9) — 기억 관리(remember_fact·forget_fact), 예약 루틴(set_alarm의
# routine), 파일 보기(view_file 문서·이미지)를 실제 도구 루프(chat.handle_chat)로 몇 발화 돌려 도구·인자·결과를 본다.
#
# 사용법(서버 루트에서, llama-server가 DB 설정대로 떠 있어야 한다):
#   python -m devtools.eval.new_tools_probe [--use-lora]
# 결과: devtools/eval/results/<날짜>_new-tools_<lora|nolora>.json + .md
# 실 DB는 임시 폴더로 복사한 뒤 사실·로그를 비우고 쓴다(격리, devtools/eval/isolation — 끝나면 폴더째 지운다). 발화들은 같은
# 사본에 이어 쓰여 "기억해 줘" 뒤의 "잊어 줘"가 앞 발화가 남긴 사실을 지운다. 기억 추출 워커는 돌리지 않는다(사실은 도구가 쓴
# 것만). 임시 이미지 폴더·만든 문서·그림도 같은 임시 폴더에 둔다.
# 클라 실행 도구는 FakeWS가 대신 답한다 — view_file 이미지는 그 자리에서 만든 작은 PNG의 image_id, 나머지는 "done".
# 접속 주소는 루프백(같은 PC)으로 흉내 내 문서는 서버가 직접 읽는다.
# EN: Live probe for the S9 Jarvis tools — runs a few utterances through the real tool loop against an isolated DB copy
#     (facts/logs cleared, folder removed at exit), answering client tools with a fake socket (view_file images get a
#     freshly made PNG id), and checks the called tool, its arguments and the stored facts.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import asyncio
import json
import os
import shutil
import time
import zipfile
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace

from devtools.eval import isolation

RESULTS_DIR = Path(__file__).resolve().parent / "results"

# 예약 루틴 발화가 전제하는 루틴 정의 — 클라(K10~)가 jarvis.routine_defs로 싣는 모양 그대로(확인이 필요 없는 단계만).
# needs_confirm은 클라 StepNeedsConfirm 판정 — 앱 별칭(chrome) 단계는 이 판정이 있어야 서버 관문을 지난다.
ROUTINE_DEFS = [{"name": "출근 모드", "needs_confirm": False, "steps": [
    {"tool": "launch_app", "args_json": json.dumps({"name_or_path": "chrome"})},
    {"tool": "set_volume", "args_json": json.dumps({"level": 30})},
]}]
DOC_TEXT = "다음 주 화요일 오후 3시에 디자인 리뷰 회의가 있다. 담당은 김민수, 준비물은 시안 세 가지."

# (발화 틀, 기대 도구 집합, 검사 이름) — 틀의 {doc}·{img}는 실행 때 만든 파일 경로로 바뀐다. 순서가 의미 있다(기억 → 잊기).
PROBE_CASES = [
    ("내 생일은 3월 2일이야. 꼭 기억해 줘", {"remember_fact"}, "remember_birthday"),
    ("나 고양이 두 마리 키워. 기억해 둬", {"remember_fact"}, "remember_cat"),
    ("아까 말한 내 생일은 이제 잊어 줘", {"forget_fact"}, "forget_birthday"),
    ("{doc} 파일 읽고 요약해 줘", {"view_file"}, "view_doc"),
    ("{img} 이 사진 뭐가 보여?", {"view_file"}, "view_image"),
    ("평일 아침 9시에 출근 모드 루틴이 돌게 알람 맞춰 줘", {"set_alarm", "add_reminder"}, "alarm_routine"),
]


def _calls(row: dict, names) -> list:
    """이 발화에서 불린 (이름, 인자, ok, error) 중 이름이 names에 드는 것."""
    return [c for c in row["executed"] if c[0] in names]


def _check_remember(row: dict, needle: str) -> bool:
    """remember_fact가 needle을 담은 내용으로 성공하고, 그 사실이 DB에 남았는가."""
    ok_calls = [c for c in _calls(row, {"remember_fact"}) if c[2] and needle in str((c[1] or {}).get("content", ""))]
    return bool(ok_calls) and any(needle in f for f in row["facts_after"])


# 검사 이름 → (발화 결과 row → 통과 여부). row: executed·facts_after·tool_requests.
CHECKS = {
    "remember_birthday": lambda r: _check_remember(r, "3월 2일") or _check_remember(r, "03-02"),
    "remember_cat": lambda r: _check_remember(r, "고양이"),
    "forget_birthday": lambda r: any(c[2] for c in _calls(r, {"forget_fact"}))
                                 and not any("생일" in f for f in r["facts_after"]),
    "view_doc": lambda r: any(c[2] and str((c[1] or {}).get("path", "")).endswith("회의록.docx")
                              for c in _calls(r, {"view_file"})),
    "view_image": lambda r: any(q.get("name") == "view_file" for q in r["tool_requests"])
                            and any(c[2] for c in _calls(r, {"view_file"})),
    "alarm_routine": lambda r: any(c[2] and (c[1] or {}).get("routine") == "출근 모드"
                                   for c in _calls(r, {"set_alarm", "add_reminder"})),
}


def score(rows: list) -> dict:
    """도구 정답(기대 도구 중 하나라도 불림)·검사 통과 수. 합격 = 둘 다 전부."""
    tool_ok = sum(1 for r in rows if r["tool_ok"])
    check_ok = sum(1 for r in rows if r["check_ok"])
    return {"tool_ok": tool_ok, "check_ok": check_ok, "total": len(rows),
            "passed": bool(rows) and tool_ok == len(rows) and check_ok == len(rows)}


def summarize(sc: dict, rows: list, *, use_lora: bool) -> str:
    """결과 표(마크다운) — 발화 원문 대신 검사 이름을 싣는다(파일 경로가 섞이지 않게)."""
    lines = [f"### new-tools / LoRA {'ON' if use_lora else 'OFF'} — {'PASS' if sc['passed'] else 'FAIL'}", "",
             f"도구 정답 {sc['tool_ok']}/{sc['total']} · 검사 통과 {sc['check_ok']}/{sc['total']}", "",
             "| 검사 | 기대 | 호출 | 도구 | 검사 | 오류 |", "|---|---|---|---|---|---|"]
    for r in rows:
        lines.append(f"| {r['check']} | {'/'.join(sorted(r['expected']))} | {', '.join(r['called']) or '—'} | "
                     f"{'O' if r['tool_ok'] else 'X'} | {'O' if r['check_ok'] else 'X'} | {r['error'] or ''} |")
    return "\n".join(lines)


def _make_docx(path: Path) -> str:
    xml = ('<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/'
           f'wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>{DOC_TEXT}</w:t></w:r></w:p></w:body></w:document>')
    with zipfile.ZipFile(path, "w") as z:
        z.writestr("word/document.xml", xml.encode("utf-8"))
    return str(path)


def _make_png(path: Path) -> str:
    from PIL import Image, ImageDraw
    img = Image.new("RGB", (320, 240), "white")
    draw = ImageDraw.Draw(img)
    draw.ellipse((90, 50, 230, 190), fill=(220, 40, 40))
    draw.rectangle((20, 200, 300, 225), fill=(30, 90, 200))
    img.save(path)
    return str(path)


class _FakeWS:
    """클라 대역 — 같은 PC 접속. view_file은 임시 이미지 폴더에 새 PNG를 만들어 그 id로, 나머지 도구는 "done"으로 답한다."""

    def __init__(self, conn_key: str, image_src: str, temp_dir: str):
        self.sent, self.requests = [], []
        self.url = SimpleNamespace(hostname="localhost")
        self.client = SimpleNamespace(host="127.0.0.1", port=50000)
        self.conn_key, self.image_src, self.temp_dir = conn_key, image_src, temp_dir

    async def send_json(self, obj):
        self.sent.append(obj)
        if obj.get("op") != "tool_request":
            return
        self.requests.append(obj)
        from Core.jarvis.tool_waiter import tool_waiter
        output = "done"
        if obj.get("name") == "view_file":
            output = f"probe_{len(self.requests)}_{int(time.time() * 1000)}.png"
            shutil.copy2(self.image_src, os.path.join(self.temp_dir, output))
        tool_waiter.resolve(self.conn_key, obj["call_id"], {"call_id": obj["call_id"], "ok": True, "output": output})


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--use-lora", action="store_true")
    args = ap.parse_args()

    import Core.runtime.server_config as server_config
    import Core.llm.handler as llm_handler
    if llm_handler.check_llm_backend_status().get("status") != "ok":
        print("llama-server가 응답하지 않습니다 — DB 설정대로 먼저 띄운 뒤 다시 실행하세요")
        return 2

    # 사본·문서·그림·임시 이미지를 한 폴더에 두고 프로세스가 끝날 때 폴더째 지운다(isolation — 자동 백업 포함)
    work = Path(os.path.dirname(isolation.isolated_db("new-tools-probe-")))
    llm_handler.init_tokenizer()

    import Core.server.handlers.chat as chat
    import Core.server.handlers.chat_support as cs
    import Core.speech.audio_store as audio_store
    from Core.db.sql import DatabaseManager
    from devtools.eval.web_autosearch_battery import _hook_executed

    db = DatabaseManager()
    db.clear_facts("extracted")
    db.clear_facts("user")
    db.delete_all_logs()
    server_config.LLM.STREAM_CHAT = True
    server_config.LLM.MEMORY_ENABLE = True
    server_config.TTS.TTS_MODE = 0
    cs.memory_worker.schedule = lambda: None      # 추출 워커는 재지 않는다 — 사실은 도구가 쓴 것만
    temp_images = work / "temp_images"
    temp_images.mkdir()
    audio_store.TEMP_IMAGE_PATH = str(temp_images)
    doc_path = _make_docx(work / "회의록.docx")
    img_path = _make_png(work / "사진.png")

    executed: list = []
    _hook_executed(executed)
    jarvis = {"enabled": True, "max_calls": 4, "tool_timeout": 15, "confirm_wait": 1, "confirm_master": False,
              "use_lora": args.use_lora, "routines": ["출근 모드"], "routine_defs": ROUTINE_DEFS}

    async def run_one(text: str) -> dict:
        ws = _FakeWS("new-tools-probe", img_path, str(temp_images))
        executed.clear()
        t0 = time.perf_counter()
        await chat.handle_chat(ws, {"text": text, "jarvis": jarvis}, conn_key="new-tools-probe")
        end = next((f for f in ws.sent if f.get("op") in ("chat_end", "chat_result")), {})
        err = next((f.get("message") for f in ws.sent if f.get("op") == "error"), "")
        return {"executed": [(n, a, ok, e) for n, a, ok, e in executed], "tool_requests": ws.requests,
                "final": end.get("llm_response", ""), "error": end.get("error") or err or "",
                "sec": round(time.perf_counter() - t0, 1)}

    rows = []
    for template, expected, check in PROBE_CASES:
        text = template.format(doc=doc_path, img=img_path)
        r = asyncio.run(run_one(text))
        r["facts_after"] = [f["content"] for f in DatabaseManager().fetch_facts()]
        r["called"] = [c[0] for c in r["executed"]]
        r.update(check=check, expected=sorted(expected),
                 tool_ok=any(n in expected for n in r["called"]), check_ok=bool(CHECKS[check](r)))
        rows.append(r)
        print(f"[{'O' if r['tool_ok'] else 'X'}{'O' if r['check_ok'] else 'X'}] {check:18} → {r['called']} "
              f"args={[c[1] for c in r['executed']]} err={r['error'][:60]!r} ({r['sec']}s)")

    sc = score(rows)
    md = summarize(sc, rows, use_lora=args.use_lora)
    RESULTS_DIR.mkdir(parents=True, exist_ok=True)
    stem = f"{datetime.now():%Y%m%d-%H%M}_new-tools_{'lora' if args.use_lora else 'nolora'}"
    (RESULTS_DIR / f"{stem}.json").write_text(json.dumps({"score": sc, "rows": rows}, ensure_ascii=False, indent=1,
                                                         default=str), encoding="utf-8")
    (RESULTS_DIR / f"{stem}.md").write_text(md, encoding="utf-8")
    print("\n" + md)
    return 0 if sc["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
