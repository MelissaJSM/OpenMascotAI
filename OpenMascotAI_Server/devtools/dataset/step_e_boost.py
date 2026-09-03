# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_e_boost.py
# E. 보강 배치(스펙 docs/superpowers/specs/2026-09-03-dataset-boost-design.md) — 멱등.
#    1) 누출 발화 11행 재표현  2) 안정 상식 검색 13행 → 무호출 전환  3) 기억 창작 답변 재작성
#    4) 신규 tools 행 215(jrt/jkn/ckn/mem-h/mem-r/mem-b)  5) 신규 default 행 20
#    시드 authored/boost_seeds.json(공용) + 답변 authored/boost_<persona>.json.
#    실행: venv/Scripts/python -m devtools.dataset.step_e_boost apply  --persona lucia [--force-download]
#          venv/Scripts/python -m devtools.dataset.step_e_boost leaks  --persona lucia   (배터리 누출 목록)
#          venv/Scripts/python -m devtools.dataset.step_e_boost render --persona lucia  (Qwen 템플릿 렌더 검사)
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import copy
import json
import random
import shutil
from datetime import datetime, timedelta

import pandas as pd

from Core.ai import memory as memory_mod
from devtools.dataset import common

SEEDS = common.AUTHORED / "boost_seeds.json"
SEED = 20260903
BOOST_PREFIXES = ("jrt-", "jkn-", "ckn-", "mem-h-", "mem-r-", "mem-b-")
EVAL_EVERY = 10
NAMES = {"lucia": "루시아", "hiyori": "히요리"}
USER_TAG = "[사용자 메시지]\n"

# 자비스 ON 기억 행에서 빼는 방해 도구 — 이게 보이면 "메모/파일에서 찾아보기"가 정답이 될 수 있어 무호출이 유일한 정답이 아니게 된다.
MEMORY_EXCLUDED_TOOLS = {
    "read_notes", "list_notes", "take_note", "delete_note", "add_todo", "list_todos", "complete_todo",
    "add_reminder", "recent_files", "search_in_files", "read_text_file", "find_files", "clipboard_history",
    "get_clipboard_text", "list_dir", "get_file_info",
}
PREFIXES = ["{name}야, ", "{name}, ", "{name}야 ", "저기 ", "혹시 ", "아 맞다 ", "잠깐, ", "그럼 ", "미안한데 ", "야 ", "음, ", ""]
SUFFIXES = ["", " ㅎㅎ", "~", "!", "...", " 부탁해", " 좀", "?"]


# ── 순수 보조(테스트 대상) ───────────────────────────────────────────────────────

def split_user(content: str) -> tuple:
    """서버 모양 user 메시지를 (헤더, 발화)로 나눈다. 헤더가 없으면 ('', 전체)."""
    if USER_TAG in content:
        head, tail = content.split(USER_TAG, 1)
        return head + USER_TAG, tail
    return "", content


def variant(text: str, name: str, rng: random.Random) -> str:
    """접두·접미를 붙인 변형 — 원문과 같지 않게. 끝 물음표는 접미 '?' 중복을 피해 정리한다."""
    for _ in range(50):
        p = rng.choice(PREFIXES).format(name=name)
        s = rng.choice(SUFFIXES)
        core = text.rstrip()
        if s and core.endswith(("?", "!", "~", ".")) and s.strip() in ("?", "!", "~", "..."):
            core = core.rstrip("?!~.")
        out = f"{p}{core}{s}"
        if out != text:
            return out
    raise RuntimeError(f"변형 실패: {text!r}")


def convert_to_no_call(messages: list) -> list:
    """web_search 행을 무호출로 — [system, user, 마지막 assistant]. 마지막 답변이 도구 결과를 언급하지 않는 행에만 쓴다."""
    assert messages[0]["role"] == "system" and messages[1]["role"] == "user"
    final = messages[-1]
    assert final["role"] == "assistant" and not final.get("tool_calls") and (final.get("content") or "").strip()
    return [messages[0], messages[1], {"role": "assistant", "content": final["content"]}]


def memory_system(facts: list) -> str:
    """프로덕션 모양: {{PERSONA}} + 빈 줄 + [기억하고 있는 사실] 블록 + 자비스·웹 지시문."""
    lines = [memory_mod._fact_line({"category": c, "content": t}) for c, t in facts]
    block = memory_mod.MEMORY_BLOCK_HEADER + "\n" + "\n".join(lines)
    return common.PERSONA_PLACEHOLDER + "\n\n" + block + common.JARVIS + common.WEB


def first_user_text(messages: list) -> str:
    return split_user(next(m["content"] for m in messages if m["role"] == "user"))[1]


# ── 조립 ─────────────────────────────────────────────────────────────────────────

class Builder:
    def __init__(self, persona: str, seeds: dict, authored: dict, catalog: dict, existing_norm: set, holdout_norm: set):
        self.persona = persona
        self.name = NAMES[persona]
        self.seeds, self.authored, self.catalog = seeds, authored, catalog
        self.rng = random.Random(SEED)
        self.used = set(existing_norm)
        self.holdout = holdout_norm
        self.web_defs = json.loads(common.WEB_TOOLS_JSON)
        self.others = sorted(n for n in catalog if n not in {"web_search", "read_webpage"})
        self.base_now = datetime(2026, 9, 3, 9, 0, 0)

    # 보조 ---------------------------------------------------------------
    def _claim(self, text: str) -> str:
        n = common.normalize_utterance(text)
        if n in self.holdout:
            raise ValueError(f"배터리 발화와 같음: {text!r}")
        if n in self.used:
            raise ValueError(f"첫 발화 중복: {text!r}")
        self.used.add(n)
        return text

    def _unique_variant(self, text: str) -> str:
        for _ in range(200):
            v = variant(text, self.name, self.rng)
            n = common.normalize_utterance(v)
            if n not in self.used and n not in self.holdout:
                self.used.add(n)
                return v
        raise RuntimeError(f"고유 변형 실패: {text!r}")

    def _tools(self, *, jarvis: bool, k_min: int, k_max: int, exclude: set = frozenset()) -> list:
        if not jarvis:
            return copy.deepcopy(self.web_defs)
        pool = [n for n in self.others if n not in exclude]
        k = self.rng.randint(k_min, k_max)
        picked = [copy.deepcopy(self.catalog[n]) for n in self.rng.sample(pool, k)] + copy.deepcopy(self.web_defs)
        self.rng.shuffle(picked)
        return picked

    def _system(self, jarvis: bool) -> str:
        return common.PERSONA_PLACEHOLDER + (common.JARVIS if jarvis else "") + common.WEB

    def _user(self, text: str, with_time: bool) -> str:
        if not with_time:
            return text
        now = self.base_now + timedelta(days=self.rng.randint(-20, 0), hours=self.rng.randint(0, 14), minutes=self.rng.randint(0, 59))
        return common.server_user_content(text, now.strftime("%Y-%m-%d %H:%M:%S"))

    def _row(self, rid: str, kind: str, messages: list, tools: list, tool_names: list, brief: str) -> dict:
        return {"id": rid, "kind": kind, "messages": json.dumps(messages, ensure_ascii=False),
                "tools": json.dumps(tools, ensure_ascii=False), "tool_names": common.tool_names_json(tool_names),
                "final_answer_needed": True, "final_brief": json.dumps([brief], ensure_ascii=False),
                "final_source": "manual", "judge_ok": True, "judge_flags": "[]"}

    # 행 종류 --------------------------------------------------------------
    def twins(self, sources: list, prefix: str, *, jarvis: bool, k_min: int, k_max: int) -> list:
        """wc- 행의 쌍둥이 — 발화만 변형, 나머지 메시지는 복사. sources: (id, row) 리스트(정렬 완료)."""
        out = []
        for i, (_, row) in enumerate(sources, 1):
            msgs = copy.deepcopy(json.loads(row["messages"]))
            head, tail = split_user(msgs[1]["content"])
            msgs[0]["content"] = self._system(jarvis)
            msgs[1]["content"] = head + self._unique_variant(tail)
            names = json.loads(row["tool_names"])
            kind = row["kind"] if not names else ("multistep" if len(names) > 1 else "tool")
            if not names:
                kind = "chat_with_tools"
            out.append(self._row(f"{prefix}{i:04d}", kind, msgs, self._tools(jarvis=jarvis, k_min=k_min, k_max=k_max),
                                 names, json.loads(row["final_brief"])[0]))
        return out

    def knowledge(self, items: list, table: dict) -> list:
        out = []
        for i, it in enumerate(items):
            jarvis = it["ctx"] == "jarvis"
            a = table[it["id"]]
            msgs = [{"role": "system", "content": self._system(jarvis)},
                    {"role": "user", "content": self._user(self._claim(it["user"]), with_time=bool(i % 2))},
                    {"role": "assistant", "content": a["final"]}]
            out.append(self._row(it["id"], "chat_with_tools", msgs, self._tools(jarvis=jarvis, k_min=4, k_max=12), [], a["brief"]))
        return out

    def memory_h(self, items: list, table: dict) -> list:
        out = []
        for i, it in enumerate(items):
            jarvis = it["ctx"] == "jarvis"
            a = table[it["id"]]
            msgs = [{"role": "system", "content": self._system(jarvis)},
                    {"role": "user", "content": self._user(self._claim(it["user"]), with_time=bool(i % 2))},
                    {"role": "assistant", "content": a["final"]}]
            out.append(self._row(it["id"], "chat_with_tools", msgs,
                                 self._tools(jarvis=jarvis, k_min=4, k_max=12, exclude=MEMORY_EXCLUDED_TOOLS), [], a["brief"]))
        return out

    def memory_r(self, items: list, table: dict) -> list:
        out = []
        for it in items:
            jarvis = it["ctx"] == "jarvis"
            a = table[it["id"]]
            msgs = [{"role": "system", "content": self._system(jarvis)},
                    {"role": "user", "content": self._claim(it["prior_user"])},
                    {"role": "assistant", "content": a["prior_assistant"]},
                    {"role": "user", "content": self._user(it["user"], with_time=True)},
                    {"role": "assistant", "content": a["final"]}]
            out.append(self._row(it["id"], "chat_with_tools", msgs,
                                 self._tools(jarvis=jarvis, k_min=4, k_max=12, exclude=MEMORY_EXCLUDED_TOOLS), [], a["brief"]))
        return out

    def memory_b(self, items: list, table: dict) -> list:
        out = []
        for i, it in enumerate(items):
            a = table[it["id"]]
            msgs = [{"role": "system", "content": memory_system(it["facts"])},
                    {"role": "user", "content": self._user(self._claim(it["user"]), with_time=bool(i % 2))},
                    {"role": "assistant", "content": a["final"]}]
            out.append(self._row(it["id"], "chat_with_tools", msgs,
                                 self._tools(jarvis=True, k_min=4, k_max=12, exclude=MEMORY_EXCLUDED_TOOLS), [], a["brief"]))
        return out


def _catalog(*dfs) -> dict:
    cat = {}
    for df in dfs:
        for t in df["tools"]:
            for s in json.loads(t):
                cat.setdefault(s["function"]["name"], s)
    return cat


def _pick_jrt_sources(all_rows: pd.DataFrame, exclude: set, count: int) -> list:
    """wc-pos 전부에서 제외 id를 빼고, 2단계(read_webpage) 행을 먼저 담은 뒤 id 순으로 채운다. 결과는 id 순."""
    pos = all_rows[all_rows["id"].str.startswith("wc-pos-") & ~all_rows["id"].isin(exclude)].sort_values("id")
    read = [(r["id"], r) for _, r in pos.iterrows() if "read_webpage" in json.loads(r["tool_names"])]
    rest = [(r["id"], r) for _, r in pos.iterrows() if "read_webpage" not in json.loads(r["tool_names"])]
    chosen = (read + rest)[:count]
    assert len(chosen) == count, f"wc-pos 원본 부족: {len(chosen)}"
    return sorted(chosen, key=lambda x: x[0])


def _find(train: pd.DataFrame, ev: pd.DataFrame, rid: str):
    for name, df in (("tools_train", train), ("tools_eval", ev)):
        hit = df.index[df["id"] == rid]
        if len(hit):
            return name, df, hit[0]
    raise KeyError(rid)


def apply(persona: str, *, force_download: bool):
    common.download(persona, force=force_download)
    snap = common.local_dir(persona) / "backup" / f"pre-e-{common.stamp()}"
    snap.mkdir(parents=True, exist_ok=True)
    for key in common.FILES:
        shutil.copy2(common.local_dir(persona) / common.FILES[key], snap / common.FILES[key].split("/")[-1])

    seeds = json.loads(SEEDS.read_text(encoding="utf-8"))
    authored = json.loads((common.AUTHORED / f"boost_{persona}.json").read_text(encoding="utf-8"))
    train, ev, default = (common.load(persona, k) for k in ("tools_train", "tools_eval", "default_train"))

    # 멱등: 이전 실행이 넣은 보강 행 제거
    train = train[~train["id"].str.startswith(BOOST_PREFIXES)].reset_index(drop=True)
    ev = ev[~ev["id"].str.startswith(BOOST_PREFIXES)].reset_index(drop=True)
    default = default[~default["instruction"].isin(seeds["default_mem_h"])].reset_index(drop=True)

    # 1) 누출 발화 재표현
    for rid, new_text in seeds["leak_rephrase"].items():
        _, df, ix = _find(train, ev, rid)
        msgs = json.loads(df.at[ix, "messages"])
        head, _ = split_user(msgs[1]["content"])
        msgs[1]["content"] = head + new_text
        df.at[ix, "messages"] = json.dumps(msgs, ensure_ascii=False)

    # 2) 안정 상식 검색 → 무호출
    for rid in seeds["convert_no_call"]:
        _, df, ix = _find(train, ev, rid)
        msgs = json.loads(df.at[ix, "messages"])
        if any(m.get("tool_calls") for m in msgs):
            msgs = convert_to_no_call(msgs)
        df.at[ix, "messages"] = json.dumps(msgs, ensure_ascii=False)
        df.at[ix, "kind"] = "chat_with_tools"
        df.at[ix, "tool_names"] = "[]"
        df.at[ix, "final_answer_needed"] = True
        df.at[ix, "final_brief"] = json.dumps(["검색 없이 상식으로 답(2026-09-03 전환)"], ensure_ascii=False)
        df.at[ix, "final_source"] = "manual"

    # 3) 기억 창작 답변 재작성
    for rid, text in authored["rewrite_tools"].items():
        _, df, ix = _find(train, ev, rid)
        msgs = json.loads(df.at[ix, "messages"])
        assert msgs[-1]["role"] == "assistant"
        msgs[-1]["content"] = text
        df.at[ix, "messages"] = json.dumps(msgs, ensure_ascii=False)
        df.at[ix, "final_source"] = "manual"
    for ix_s, item in authored.get("rewrite_default", {}).items():
        ix = int(ix_s)
        assert default.at[ix, "instruction"].startswith(item["guard"]), f"default[{ix}] 불일치: {default.at[ix, 'instruction'][:40]!r}"
        default.at[ix, "response"] = item["response"]
    # default의 배터리 누출 발화 재표현(답변은 그대로) — 이미 바뀐 행은 guard 대신 새 문장으로 확인(멱등)
    for ix_s, item in authored.get("rephrase_default", {}).items():
        ix = int(ix_s)
        cur = default.at[ix, "instruction"]
        assert cur.startswith(item["guard"]) or cur == item["instruction"], f"default[{ix}] 불일치: {cur[:40]!r}"
        default.at[ix, "instruction"] = item["instruction"]

    # 4) 신규 tools 행
    all_rows = pd.concat([train, ev], ignore_index=True)
    existing = {common.normalize_utterance(first_user_text(json.loads(m))) for m in all_rows["messages"]}
    holdout = {common.normalize_utterance(u) for u in common.holdout_utterances()}
    b = Builder(persona, seeds, authored, _catalog(train, ev), existing, holdout)

    jrt_src = _pick_jrt_sources(all_rows, set(seeds["jrt"]["exclude"]), seeds["jrt"]["count"])
    jkn_src = [(rid, all_rows[all_rows["id"] == rid].iloc[0]) for rid in seeds["jkn_twins"]]
    new_rows = (b.twins(jrt_src, "jrt-", jarvis=True, k_min=5, k_max=15)
                + b.twins(jkn_src, "jkn-", jarvis=True, k_min=4, k_max=12)
                + b.knowledge(seeds["kn"], authored["kn"])
                + b.memory_h(seeds["mem_h"], authored["mem_h"])
                + b.memory_r(seeds["mem_r"], authored["mem_r"])
                + b.memory_b(seeds["mem_b"], authored["mem_b"]))
    assert len({r["id"] for r in new_rows}) == len(new_rows)
    add_train = [r for i, r in enumerate(new_rows) if (i + 1) % EVAL_EVERY]
    add_eval = [r for i, r in enumerate(new_rows) if not (i + 1) % EVAL_EVERY]
    for key, df, add in (("tools_train", train, add_train), ("tools_eval", ev, add_eval)):
        add_df = pd.DataFrame(add)[df.columns]
        for col in df.columns:
            if df[col].dtype != add_df[col].dtype:
                add_df[col] = add_df[col].astype(df[col].dtype)
        df = pd.concat([df, add_df], ignore_index=True)
        common.save(persona, key, df)
        print(f"[{persona}/{key}] 보강 {len(add)}행 추가 → 총 {len(df)}행")

    # 5) 신규 default 행
    resp = authored["default_mem_h"]
    assert len(resp) == len(seeds["default_mem_h"])
    add_df = pd.DataFrame({"response": resp, "instruction": seeds["default_mem_h"]})[default.columns]
    default = pd.concat([default, add_df], ignore_index=True)
    common.save(persona, "default_train", default)
    print(f"[{persona}/default_train] 기억 정직 {len(add_df)}행 추가 → 총 {len(default)}행 (백업 {snap})")
    calls = sum(1 for r in new_rows if json.loads(r["tool_names"]))
    print(f"[{persona}] 신규 tools 행 호출/무호출 = {calls}/{len(new_rows) - calls}")


def leaks(persona: str):
    holdout = {common.normalize_utterance(u): u for u in common.holdout_utterances()}
    for key in ("tools_train", "tools_eval"):
        df = common.load(persona, key)
        for rid, m in zip(df["id"], df["messages"]):
            n = common.normalize_utterance(first_user_text(json.loads(m)))
            if n in holdout:
                print(f"{key}:{rid} == {holdout[n]!r}")
    d = common.load(persona, "default_train")
    for i, ins in enumerate(d["instruction"]):
        if common.normalize_utterance(ins) in holdout:
            print(f"default_train[{i}] == {ins!r}")


def render(persona: str, max_tokens: int = 8192):
    """모든 tools 행을 Qwen3.8 챗 템플릿으로 렌더한다(노트북과 같은 전처리) — 예외 0·토큰 상한 확인."""
    from huggingface_hub import snapshot_download
    from transformers import AutoTokenizer
    path = snapshot_download("unsloth/Qwen3.8-27B", allow_patterns=["tokenizer*", "chat_template*", "vocab.json", "merges.txt"])
    tok = AutoTokenizer.from_pretrained(path)
    worst = (0, "")
    for key in ("tools_train", "tools_eval"):
        df = common.load(persona, key)
        for rid, m, t in zip(df["id"], df["messages"], df["tools"]):
            msgs = json.loads(m)
            msgs[0]["content"] = msgs[0]["content"].replace(common.PERSONA_PLACEHOLDER, "PERSONA")
            for msg in msgs:
                for tc in msg.get("tool_calls") or []:
                    tc["function"]["arguments"] = json.loads(tc["function"]["arguments"])
            text = tok.apply_chat_template(msgs, tools=json.loads(t), tokenize=False)
            n = len(tok(text).input_ids)
            if n > worst[0]:
                worst = (n, rid)
            assert n <= max_tokens, f"{rid}: {n}토큰 > {max_tokens}"
            # 호출 수만큼 <tool_call> 블록이 렌더돼야 한다(Qwen ChatML). system의 도구 안내문에 예시 블록이
            # 하나 들어 있으므로(줄바꿈 따르는 여는 태그 1개) 그만큼 빼고 센다.
            n_calls = sum(len(msg.get("tool_calls") or []) for msg in msgs)
            rendered = text.count("<tool_call>\n") - 1
            assert rendered == n_calls, f"{rid}: tool_call 렌더 {rendered} ≠ 호출 {n_calls}"
        print(f"[{persona}/{key}] 렌더 OK ({len(df)}행)")
    print(f"[{persona}] 최장 {worst[0]}토큰 ({worst[1]})")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["apply", "leaks", "render"])
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    ap.add_argument("--force-download", action="store_true", help="apply: work/ 파일을 HF 원본으로 다시 받는다")
    a = ap.parse_args()
    if a.cmd == "apply":
        apply(a.persona, force_download=a.force_download)
    elif a.cmd == "leaks":
        leaks(a.persona)
    else:
        render(a.persona)


if __name__ == "__main__":
    main()
