# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/validate.py
# 푸시 전 불변식 — 실패하면 push.py가 거부한다.
#   1. tools train/eval 전 행 system이 JARVIS+WEB 또는 {{PERSONA}}+WEB으로 끝난다
#   2. web_search/read_webpage tool_calls 메시지의 content가 전부 비어 있지 않고 check_say 통과
#   3. 모든 행의 web 도구 정의 == 서버 정의
#   4. judge_ok 전부 True, 가나/한자 0(모든 assistant content)
#   5. wc- 행: train 270 / eval 30
#   6. tools 행 수 = 5,495 / 322 (2026-09-02 5,301/301 + E 보강 194/21)
#   7. 두 페르소나의 id 집합이 같다
#   8. 실측 배터리 발화(devtools/eval/prompts_web.py)와 정규화 일치하는 첫 발화가 없다(홀드아웃, E 보강)
#    실행: venv/Scripts/python -m devtools.dataset.validate [--allow-counts]  (--allow-counts: 5·6을 경고로만)
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import sys

from devtools.dataset import common

TARGET = {"web_search", "read_webpage"}

# 서버 웹 도구 정의를 한 번만 파싱해 이름→정의 dict로 둔다(검사 3).
_WEB_TOOL_DEFS = {t["function"]["name"]: t for t in json.loads(common.WEB_TOOLS_JSON)}

_ROW_COUNTS = {"tools_train": 5495, "tools_eval": 322}
_WC_COUNTS = {"tools_train": 270, "tools_eval": 30}


def row_errors(row_id, messages_json, tools_json) -> list:
    """한 행의 messages/tools(이미 파싱된 파이썬 객체)를 검사한다.

    parquet 없이 단위 테스트 가능하도록 순수 함수로 뺐다. messages_json은 OpenAI 스타일
    메시지 dict 리스트, tools_json은 그 행에 실린 도구 정의 dict 리스트다.
    검사 항목: system 접미(§1), 웹 도구 정의 일치(§3), 웹 tool_calls 앞 한마디(§2),
    모든 assistant content의 가나/한자(§4의 텍스트 부분).
    """
    errors = []
    if not messages_json or messages_json[0].get("role") != "system":
        errors.append(f"{row_id}: system 메시지가 없음")
        return errors

    system = messages_json[0].get("content", "")
    if not common.system_is_valid(system):
        errors.append(f"{row_id}: system 접미 불일치")

    for tool in tools_json or []:
        name = tool.get("function", {}).get("name")
        if name in TARGET and tool != _WEB_TOOL_DEFS.get(name):
            errors.append(f"{row_id}: {name} 도구 정의가 서버 정의와 다름")

    for msg in messages_json:
        if msg.get("role") != "assistant":
            continue
        content = msg.get("content") or ""
        if content:
            flags = common.check_text(content)
            if flags:
                errors.append(f"{row_id}: {flags} in {content[:30]!r}")
        if msg.get("tool_calls"):
            names = {tc["function"]["name"] for tc in msg["tool_calls"]}
            if names & TARGET:
                if not content.strip():
                    errors.append(f"{row_id}: 웹 도구 호출 앞 한마디 없음")
                else:
                    say_flags = common.check_say(content)
                    if say_flags:
                        errors.append(f"{row_id}: 한마디 결함 {say_flags}: {content!r}")
    return errors


def validate(persona: str, *, allow_counts: bool = False) -> list:
    """페르소나 하나의 불변식을 검사한다. 오류 문자열 리스트를 돌려준다(빈 리스트 = OK).

    allow_counts=True면 검사 5·6(행 수)은 실패로 세지 않고 경고만 찍는다 — 스텝 C·D를
    아직 적용하지 않은 중간 상태에서 나머지 검사를 확인하려는 용도.
    """
    errors = []
    for key, expected in _ROW_COUNTS.items():
        df = common.load(persona, key)

        if len(df) != expected:
            msg = f"{key}: {len(df)}행 (기대 {expected})"
            if allow_counts:
                print(f"[경고][{persona}] {msg}")
            else:
                errors.append(msg)

        if "judge_ok" in df.columns and not df["judge_ok"].all():
            bad = int((~df["judge_ok"]).sum())
            errors.append(f"{key}: judge_ok=false {bad}행")

        wc_expected = _WC_COUNTS[key]
        wc_len = int(df["id"].astype(str).str.startswith("wc-").sum())
        if wc_len != wc_expected:
            msg = f"{key}: wc- 행 {wc_len} (기대 {wc_expected})"
            if allow_counts:
                print(f"[경고][{persona}] {msg}")
            else:
                errors.append(msg)

        holdout = {common.normalize_utterance(u): u for u in common.holdout_utterances()}
        for row_id, m, t in zip(df["id"], df["messages"], df["tools"]):
            msgs = json.loads(m)
            errors.extend(row_errors(row_id, msgs, json.loads(t)))
            errors.extend(holdout_errors(row_id, msgs, holdout))

    return errors


def holdout_errors(row_id, messages_json, holdout: dict) -> list:
    """검사 8 — 첫 user 발화가 실측 배터리 발화와 정규화 일치하면 오류(학습·측정 분리)."""
    first = next((m.get("content", "") for m in messages_json if m.get("role") == "user"), "")
    key = common.normalize_utterance(first)
    return [f"{row_id}: 배터리 발화 누출 {holdout[key]!r}"] if key in holdout else []


def _load_ids(persona: str) -> dict:
    return {k: set(common.load(persona, k)["id"]) for k in ("tools_train", "tools_eval")}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--allow-counts", action="store_true",
                     help="검사 5·6(행 수)을 실패가 아닌 경고로만 표시한다")
    args = ap.parse_args()

    failed = False
    ids = {}
    for persona in common.PERSONAS:
        errs = validate(persona, allow_counts=args.allow_counts)
        ids[persona] = _load_ids(persona)
        if errs:
            print(f"[{persona}] {len(errs)}건 실패")
            for e in errs[:30]:
                print("   ", e)
            failed = True
        else:
            print(f"[{persona}] OK")

    a, b = common.PERSONAS[0], common.PERSONAS[1]
    if ids[a] != ids[b]:
        print(f"[id] {a}/{b} id 집합이 다르다")
        failed = True
    else:
        print(f"[id] {a}/{b} id 집합 일치")

    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
