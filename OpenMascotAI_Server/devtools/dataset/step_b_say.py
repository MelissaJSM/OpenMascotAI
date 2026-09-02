# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_b_say.py
# B. web_search·read_webpage tool_calls 앞의 빈 content에 한마디를 채운다(스펙 §5-2).
#    1) extract: 워크리스트 JSON을 authored/에 만든다(상위 모델이 "say"를 채운다)
#    2) split:   워크리스트를 120건씩 authored/chunks/say_<persona>_<NN>.json으로 나눈다
#                (서브에이전트에 한 덩이씩 맡기기 쉽도록. 각 항목에 원본 인덱스 "i"를 남긴다)
#    3) merge:   채워진 청크들을 인덱스 순서로 다시 워크리스트 파일에 합친다
#    4) apply:   채워진 파일을 검증하고 parquet에 반영한다(judge_flags += "say_added")
#    실행: venv/Scripts/python -m devtools.dataset.step_b_say extract --persona lucia
#          venv/Scripts/python -m devtools.dataset.step_b_say split   --persona lucia
#          venv/Scripts/python -m devtools.dataset.step_b_say merge   --persona lucia
#          venv/Scripts/python -m devtools.dataset.step_b_say apply   --persona lucia
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import json
from pathlib import Path

from devtools.dataset import common

TARGET_TOOLS = {"web_search", "read_webpage"}
DEFAULT_CHUNK_SIZE = 120


def _worklist_path(persona: str) -> Path:
    return common.AUTHORED / f"say_{persona}.json"


def _chunk_dir() -> Path:
    return common.AUTHORED / "chunks"


def _user_text(msgs: list, upto: int) -> str:
    """직전 user 발화(서버 형식이면 [사용자 메시지] 뒤만)."""
    for m in reversed(msgs[:upto]):
        if m["role"] == "user":
            c = m["content"]
            return c.split("[사용자 메시지]\n", 1)[-1].strip()
    return ""


def extract(persona: str):
    items = []
    for key in ("tools_train", "tools_eval"):
        df = common.load(persona, key)
        for row_id, m in zip(df["id"], df["messages"]):
            msgs = json.loads(m)
            for i, msg in enumerate(msgs):
                if msg.get("role") != "assistant" or not msg.get("tool_calls"):
                    continue
                names = [tc["function"]["name"] for tc in msg["tool_calls"]]
                if not (set(names) & TARGET_TOOLS):
                    continue
                if (msg.get("content") or "").strip():
                    continue
                first = msg["tool_calls"][0]["function"]
                args = json.loads(first["arguments"])
                # 이 호출 앞에 같은 턴의 도구 결과가 있었나(2단계 호출이면 "페이지도 읽어볼게"류)
                prior_tools = [x["name"] for x in msgs[:i] if x.get("role") == "tool"]
                items.append({
                    "split": key, "id": row_id, "msg_index": i,
                    "tool": first["name"], "arg": args.get("query") or args.get("url") or "",
                    "user": _user_text(msgs, i), "prior_tools": prior_tools,
                    "say": "",
                })
    path = _worklist_path(persona)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"[{persona}] 한마디 워크리스트 {len(items)}건 → {path}")


def split_chunks(persona: str, chunk_size: int = DEFAULT_CHUNK_SIZE) -> list:
    """워크리스트를 chunk_size건씩 나눠 authored/chunks/say_<persona>_<NN>.json으로 쓴다.
    각 항목에 원본 인덱스 "i"를 붙여 merge_chunks가 순서를 되찾을 수 있게 한다."""
    items = json.loads(_worklist_path(persona).read_text(encoding="utf-8"))
    chunk_dir = _chunk_dir()
    chunk_dir.mkdir(parents=True, exist_ok=True)
    n_chunks = max(1, -(-len(items) // chunk_size))
    width = max(2, len(str(n_chunks)))
    paths = []
    for idx, start in enumerate(range(0, len(items), chunk_size), start=1):
        chunk_items = [{**it, "i": start + j} for j, it in enumerate(items[start:start + chunk_size])]
        path = chunk_dir / f"say_{persona}_{idx:0{width}d}.json"
        path.write_text(json.dumps(chunk_items, ensure_ascii=False, indent=1), encoding="utf-8")
        paths.append(path)
    print(f"[{persona}] 워크리스트 {len(items)}건 → 청크 {len(paths)}개 → {chunk_dir}")
    return paths


def merge_chunks(persona: str) -> Path:
    """authored/chunks/say_<persona>_*.json을 인덱스 순서로 합쳐 say_<persona>.json에 되돌려 쓴다."""
    chunk_dir = _chunk_dir()
    chunk_files = sorted(chunk_dir.glob(f"say_{persona}_*.json"))
    assert chunk_files, f"{persona} 청크 파일이 없다 — 먼저 split을 실행"
    merged = {}
    for f in chunk_files:
        for it in json.loads(f.read_text(encoding="utf-8")):
            it = dict(it)
            i = it.pop("i")
            assert i not in merged, f"중복 인덱스 {i} ({f.name})"
            merged[i] = it
    worklist_path = _worklist_path(persona)
    original = json.loads(worklist_path.read_text(encoding="utf-8"))
    assert set(merged) == set(range(len(original))), "청크 인덱스가 원본 워크리스트 길이와 안 맞는다"
    items = [merged[i] for i in range(len(original))]
    worklist_path.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"[{persona}] 청크 {len(chunk_files)}개 → 워크리스트 {len(items)}건 → {worklist_path}")
    return worklist_path


def apply(persona: str):
    items = json.loads(_worklist_path(persona).read_text(encoding="utf-8"))
    bad = [(it["id"], it["msg_index"], it["say"], f) for it in items for f in [common.check_say(it["say"])] if f]
    assert not bad, f"한마디 검증 실패 {len(bad)}건, 예: {bad[:5]}"
    dup = common.duplicate_ratio([it["say"] for it in items])
    assert dup <= 0.05, f"동일 문구 비율 {dup:.1%} > 5%"
    by_split = {}
    for it in items:
        by_split.setdefault(it["split"], {}).setdefault(it["id"], []).append(it)
    for key, by_id in by_split.items():
        df = common.load(persona, key).copy()
        applied = 0
        new_msgs, new_flags = [], []
        for row_id, m, flags in zip(df["id"], df["messages"], df["judge_flags"]):
            msgs = json.loads(m)
            fl = json.loads(flags)
            for it in by_id.get(row_id, []):
                msg = msgs[it["msg_index"]]
                assert msg.get("tool_calls") and msg["tool_calls"][0]["function"]["name"] == it["tool"]
                msg["content"] = it["say"].strip()
                applied += 1
            if row_id in by_id and "say_added" not in fl:
                fl.append("say_added")
            new_msgs.append(json.dumps(msgs, ensure_ascii=False))
            new_flags.append(json.dumps(fl, ensure_ascii=False))
        df["messages"], df["judge_flags"] = new_msgs, new_flags
        common.save(persona, key, df)
        print(f"[{persona}/{key}] 한마디 {applied}건 반영")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["extract", "split", "merge", "apply"])
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    ap.add_argument("--chunk-size", type=int, default=DEFAULT_CHUNK_SIZE)
    a = ap.parse_args()
    if a.cmd == "extract":
        extract(a.persona)
    elif a.cmd == "split":
        split_chunks(a.persona, a.chunk_size)
    elif a.cmd == "merge":
        merge_chunks(a.persona)
    else:
        apply(a.persona)


if __name__ == "__main__":
    main()
