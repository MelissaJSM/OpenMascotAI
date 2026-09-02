# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_a_system.py
# A. tools config train/eval 전 행의 system 끝에 [웹 검색] 4줄을 붙인다(스펙 §5-1). 멱등.
#    실행: venv/Scripts/python -m devtools.dataset.step_a_system --persona lucia
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import json
from collections import Counter

from devtools.dataset import common


def apply(df):
    changed = 0
    tails = Counter()
    rows = []
    for m in df["messages"]:
        msgs = json.loads(m)
        assert msgs[0]["role"] == "system", "첫 메시지는 system이어야 한다"
        before = msgs[0]["content"]
        after = common.new_system(before)
        if after != before:
            changed += 1
        msgs[0]["content"] = after
        tails[after.endswith(common.JARVIS + common.WEB)] += 1
        rows.append(json.dumps(msgs, ensure_ascii=False))
    df = df.copy()
    df["messages"] = rows
    return df, changed, tails


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    args = ap.parse_args()
    common.download(args.persona)
    for key in ("tools_train", "tools_eval"):
        df = common.load(args.persona, key)
        df, changed, tails = apply(df)
        assert all(common.system_is_valid(json.loads(m)[0]["content"]) for m in df["messages"])
        common.save(args.persona, key, df)
        print(f"[{args.persona}/{key}] {len(df)}행 중 {changed}행 갱신 — JARVIS+WEB {tails[True]} / WEB만 {tails[False]}")


if __name__ == "__main__":
    main()
