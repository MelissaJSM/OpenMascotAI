# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_c_webchat.py
# C. 일반 채팅 검색 행(kind web_chat / web_chat_neg) 신설(스펙 §5-3).
#    1) fetch:    시드의 query로 서버 web_tools.search/read_page를 **실제로** 실행해 워크리스트를 만든다
#                 (도구 출력 포맷이 서버와 글자 단위로 같아지도록). authored/webchat_work.json
#    2) (상위 모델) authored/webchat_<persona>.json 에 say·final·brief 작성
#    3) assemble: 검증·조립 → tools_train/eval에 추가(train 270 / eval 30, 시드 순서로 10건마다 1건 eval)
#    실행: venv/Scripts/python -m devtools.dataset.step_c_webchat fetch
#          venv/Scripts/python -m devtools.dataset.step_c_webchat assemble --persona lucia
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import json
import uuid

import pandas as pd

import Core.ai.web_tools as web_tools
from devtools.dataset import common

SEEDS = common.AUTHORED / "webchat_seeds.json"
WORK = common.AUTHORED / "webchat_work.json"
EVAL_EVERY = 10


def _call_id() -> str:
    return uuid.uuid4().hex[:8]


def _first_url(search_output: str) -> str:
    """web_search 출력 "1. {title} — {url}\n   {snippet}..." 에서 1위 URL."""
    first_line = search_output.split("\n", 1)[0]
    return first_line.rsplit(" — ", 1)[1].strip() if " — " in first_line else ""


def fetch(only_missing: bool = False):
    seeds = json.loads(SEEDS.read_text(encoding="utf-8"))
    prev = {}
    if only_missing and WORK.exists():
        prev = {w["sid"]: w for w in json.loads(WORK.read_text(encoding="utf-8"))}
    out = []
    for s in seeds:
        if only_missing and s["sid"] in prev and all(c["result"].get("ok") for c in prev[s["sid"]]["calls"]):
            out.append(prev[s["sid"]])
            continue
        item = {"sid": s["sid"], "kind": s["kind"], "user": s["user"], "now": None, "calls": []}
        if s["kind"] == "web_chat":
            item["now"] = common.now_str()
            ok, output = web_tools.search(s["query"], 5, cache={})
            item["calls"].append({"tool": "web_search", "args": {"query": s["query"]}, "call_id": _call_id(),
                                  "result": {"ok": ok, "output": output} if ok else {"ok": False, "error": output}})
            if ok and s.get("read"):
                url = _first_url(output)
                if url:
                    ok2, out2 = web_tools.read_page(url)
                    item["calls"].append({"tool": "read_webpage", "args": {"url": url}, "call_id": _call_id(),
                                          "result": {"ok": ok2, "output": out2} if ok2 else {"ok": False, "error": out2}})
        out.append(item)
        print(f"{s['sid']}: {[c['result'].get('ok') for c in item['calls']]}", flush=True)
    WORK.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"워크리스트 {len(out)}건 → {WORK}")


def _tool_payload(result: dict) -> str:
    payload = {"ok": bool(result.get("ok"))}
    if result.get("ok"):
        payload["output"] = result["output"]
    else:
        payload["output"] = ""
        payload["error"] = result.get("error", "fetch_failed")
    return json.dumps(payload, ensure_ascii=False)


def assemble(seed: dict, authored: dict, *, persona: str, idx: int) -> dict:
    """행 1개를 만든다. authored: {"sid","say":[호출별 한마디],"final","brief"}. 검증 실패는 ValueError."""
    assert seed["sid"] == authored["sid"]
    calls = seed["calls"]
    says = authored.get("say") or []
    if len(says) != len(calls):
        raise ValueError(f"{seed['sid']}: say {len(says)}개 ≠ 호출 {len(calls)}개")
    for s in says:
        if (f := common.check_say(s)):
            raise ValueError(f"{seed['sid']}: 한마디 결함 {f}: {s!r}")
    final = authored["final"].strip()
    if not final or (f := common.check_text(final)):
        raise ValueError(f"{seed['sid']}: 최종 답변 결함 {f if final else 'empty'}")

    system = common.PERSONA_PLACEHOLDER + common.WEB
    user = common.server_user_content(seed["user"], seed["now"]) if seed["now"] else seed["user"]
    msgs = [{"role": "system", "content": system}, {"role": "user", "content": user}]
    for say, call in zip(says, calls):
        msgs.append({"role": "assistant", "content": say.strip(),
                     "tool_calls": [{"id": call["call_id"], "type": "function",
                                     "function": {"name": call["tool"],
                                                  "arguments": json.dumps(call["args"], ensure_ascii=False)}}]})
        msgs.append({"role": "tool", "tool_call_id": call["call_id"], "name": call["tool"],
                     "content": _tool_payload(call["result"])})
    msgs.append({"role": "assistant", "content": final})

    tag = "pos" if seed["kind"] == "web_chat" else "neg"
    return {
        "id": f"wc-{tag}-{idx:04d}", "kind": seed["kind"],
        "messages": json.dumps(msgs, ensure_ascii=False),
        "tools": common.WEB_TOOLS_JSON,
        "tool_names": common.tool_names_json([c["tool"] for c in calls]),
        "final_answer_needed": bool(calls),
        "final_brief": json.dumps([authored.get("brief", "")], ensure_ascii=False),
        "final_source": "manual", "judge_ok": True, "judge_flags": "[]",
    }


def assemble_all(persona: str):
    work = json.loads(WORK.read_text(encoding="utf-8"))
    authored = {a["sid"]: a for a in json.loads((common.AUTHORED / f"webchat_{persona}.json").read_text(encoding="utf-8"))}
    rows, counters = [], {"pos": 0, "neg": 0}
    for seed in work:
        tag = "pos" if seed["kind"] == "web_chat" else "neg"
        counters[tag] += 1
        rows.append(assemble(seed, authored[seed["sid"]], persona=persona, idx=counters[tag]))
    train = [r for i, r in enumerate(rows) if (i + 1) % EVAL_EVERY]
    ev = [r for i, r in enumerate(rows) if not (i + 1) % EVAL_EVERY]
    for key, add in (("tools_train", train), ("tools_eval", ev)):
        df = common.load(persona, key)
        df = df[~df["id"].str.startswith("wc-")]                     # 재실행 시 이전 wc- 행 교체(멱등)
        add_df = pd.DataFrame(add)[df.columns]
        for col in df.columns:
            if df[col].dtype != add_df[col].dtype:
                add_df[col] = add_df[col].astype(df[col].dtype)
        df = pd.concat([df, add_df], ignore_index=True)
        common.save(persona, key, df)
        print(f"[{persona}/{key}] wc- {len(add)}행 추가 → 총 {len(df)}행")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["fetch", "assemble"])
    ap.add_argument("--persona", choices=common.PERSONAS)
    ap.add_argument("--only-missing", action="store_true", help="fetch: 이전 워크리스트에서 실패한 시드만 다시 조회")
    a = ap.parse_args()
    if a.cmd == "fetch":
        fetch(only_missing=a.only_missing)
    else:
        assert a.persona, "--persona 필요"
        assemble_all(a.persona)


if __name__ == "__main__":
    main()
