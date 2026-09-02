# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_d_conflicts.py
# D. default config에서 "최신 정보를 검색 없이 단정한" 행을 찾아 삭제한다(스펙 §5-4).
#    노트북 웹형 증강이 이런 행에 웹 도구를 얹으면 "검색하지 마라"를 가르치게 되므로.
#    1) extract: 후보(질문에 최신성 단서 + 응답에 구체 단정)를 authored/default_conflicts_<persona>.json으로
#       — 각 항목 "delete": null. 상위 모델이 true/false로 판정한다.
#    2) apply:   delete=true 행을 train parquet에서 제거하고 삭제 목록을 출력한다.
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import json
import re

from devtools.dataset import common

RECENCY = re.compile(r"(오늘|내일|지금|요즘|최근|최신|올해|이번 주|이번 달|어제|현재)")
TOPIC = re.compile(r"(날씨|기온|비 와|비 올|미세먼지|뉴스|주가|환율|코스피|비트코인|시세|가격|얼마|"
                   r"개봉|출시|발매|우승|경기|순위|근황|버전|몇 시에 열|영업|물가|금리)")
CLAIM = re.compile(r"(\d+\s*(도|℃|원|%|위|점|일|시|만|억)|맑|흐리|비가 오|눈이 오|올랐|내렸|출시됐|개봉했|우승했|이겼|졌|발표했)")


def find_candidates(df) -> list:
    items = []
    for i, (q, a) in enumerate(zip(df["instruction"], df["response"])):
        if RECENCY.search(q) and TOPIC.search(q) and CLAIM.search(a):
            items.append({"row": i, "instruction": q, "response": a, "delete": None})
    return items


def extract(persona: str):
    df = common.load(persona, "default_train")
    items = find_candidates(df)
    path = common.AUTHORED / f"default_conflicts_{persona}.json"
    path.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"[{persona}] 충돌 후보 {len(items)}건 / {len(df)}행 → {path}")


def apply(persona: str):
    path = common.AUTHORED / f"default_conflicts_{persona}.json"
    items = json.loads(path.read_text(encoding="utf-8"))
    assert all(it["delete"] in (True, False) for it in items), "판정(delete)이 비어 있는 항목이 있다"
    df = common.load(persona, "default_train")
    drop = []
    for it in items:
        if it["delete"]:
            assert df.iloc[it["row"]]["instruction"] == it["instruction"], "행 번호가 어긋났다 — extract를 다시"
            drop.append(it["row"])
    before = len(df)
    df = df.drop(index=drop).reset_index(drop=True)
    common.save(persona, "default_train", df)
    print(f"[{persona}] default {before} → {len(df)}행 ({len(drop)}행 삭제)")
    for it in items:
        if it["delete"]:
            print("  -", it["instruction"][:60].replace("\n", " "), "→", it["response"][:60].replace("\n", " "))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["extract", "apply"])
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    a = ap.parse_args()
    (extract if a.cmd == "extract" else apply)(a.persona)


if __name__ == "__main__":
    main()
