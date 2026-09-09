# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_j_jarvis_only.py
# J. 자비스 전용(페르소나 없음) 공개 데이터셋 — 루시아 tools config(E 보강 후)에서 파생.
#    사용자 발화의 캐릭터 이름을 지우고, 어시스턴트 발화(최종 답변·중간 답변·검색 전 한마디)를
#    순정 모델(LoRA 없음)로 중립 존댓말로 다시 생성한다. 도구 정의·tool_calls·도구 결과는 그대로.
#    system은 `{{PERSONA}}` 자리표시자 + 서버 지시문 그대로라 사용자가 자기 프롬프트를 끼워 쓸 수 있다.
#
#    실행(서버 루트, 순정 llama-server가 떠 있어야 generate 가능):
#      venv/Scripts/python -m devtools.dataset.step_j_jarvis_only build      # work/jarvis_only/rows.jsonl
#      venv/Scripts/python -m devtools.dataset.step_j_jarvis_only generate   # gen.jsonl (재개 가능)
#      venv/Scripts/python -m devtools.dataset.step_j_jarvis_only assemble   # parquet + 검증 + 통계
#      venv/Scripts/python -m devtools.dataset.step_j_jarvis_only push --message "..." [--dry-run]
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import concurrent.futures as cf
import json
import re
import sys
import threading
import time
import zlib
from pathlib import Path

import pandas as pd
import requests

from devtools.dataset import common

REPO = "MelissaJ/OpenMascotAI_Jarvis"
WORK = common.WORK / "jarvis_only"
ROWS = WORK / "rows.jsonl"
GEN = WORK / "gen.jsonl"
README_SRC = common.AUTHORED / "jarvis_only_README.md"
LLM_URL = "http://127.0.0.1:3982/v1/chat/completions"
PARALLEL = 4
MAX_TRIES = 3

# 노트북·생성 프롬프트가 같이 쓰는 중립 시스템 프롬프트(자리표시자 {{PERSONA}}의 기본 치환값).
NEUTRAL_PERSONA = (
    "당신은 사용자의 컴퓨터를 대신 다뤄 주는 한국어 비서입니다. 정중하고 간결한 존댓말로 말합니다.\n"
    "부탁받은 일은 도구를 호출해 실제로 수행한 뒤 결과를 한두 문장으로 정확하게 보고합니다.\n"
    "실패·거부·못 하는 일은 숨기지 않고 그대로 말하고, 하지 않은 일을 했다고 말하지 않습니다.\n"
    "사용자에게 이름이나 특정 호칭을 붙이지 않습니다."
)
RULES_FINAL = ("\n\n[답변 규칙]\n- 한두 문장(검색 결과 요약은 세 문장까지), 존댓말, 줄바꿈 없이. 이모지·마크다운·목록 금지.\n"
               "- 사용자를 이름이나 호칭으로 부르지 않는다.\n- 도구 결과에 없는 내용을 지어내지 않는다.\n"
               "- 도구를 더 부르지 말고 지금까지 받은 결과만으로 답한다. 결과가 부족하면 부족하다고 말한다.\n"
               "- 담아야 할 사실: {brief}")
RULES_SAY = ("\n\n[답변 규칙]\n- 도구를 실행하기 직전에 무엇을 할지 알리는 한마디만 5~25자로 쓴다(예: \"서울 날씨 찾아보겠습니다.\").\n"
             "- 결과를 미리 말하지 않는다. 존댓말, 호칭 없음, 이모지 없음.")

_MARK = re.compile(r"멜리사|루시아|히요리|오빠")
_NAME_HEAD = re.compile(r"^(루시아|히요리)\s*(야|아)?\s*[,，]?\s*")
_MD = re.compile(r"(\*\*|^#|^- |^\d+\. |```)", re.M)
# 2026-09-07 내용 결함(실측 부록 A에서 드러난 유형). 규칙 통과 뒤 학습돼 모델이 그대로 외웠던 것들.
_STUTTER = re.compile(r"^([가-힣]{1,6})[,，.!?]\s*\1[,，.!?]")                      # "물도, 물도."
_SELF_LABEL = re.compile(r"저는 (인공지능|AI|프로그램|챗봇|언어 모델)|(인공지능|AI)(이라|이라서|라서|이기 때문)")
_ROLE_DENIAL = re.compile(r"컴퓨터를 직접 (다루|사용|써)[^.]{0,6}(못|않)")            # "컴퓨터를 직접 다루지는 못하지만"
_ACTION_CLAIM = re.compile(r"(실행|열|여|캡처|맞추|맞춰|틀|닫|정리|켜|끄|꺼|저장|삭제|옮기|보내|눌|조절|바꾸|바꿔|설정|확인|사용)"
                           r"[^ ]{0,3}(하겠습니다|해 보겠습니다|했습니다|는 중입니다|해 드리겠습니다|드리겠습니다|해 두었습니다"
                           r"|드렸습니다|두었습니다|겠습니다|해 드릴게요|드릴게요|했어요|할게요|볼게요)")
_ACTION_HEDGE = re.compile(r"없|못|어렵|자비스|불가|않|주시면|원하시|필요하시|알려|말씀|방법|어떻게|까요\?")
_lock = threading.Lock()

# 이름 보강(2026-09-08, 스펙 부록 D). 답변 6,477개 전부가 "이름을 부르지 않는" 예시라 LoRA가 세게 들어가면
# 프롬프트가 요구하는 이름("멜리사님")의 다음 토큰을 억눌러 다른 문자 체계로 새는 결함이 났다(부록 C, 8.0에서 2/40 온전).
# 행의 NAME_RATE만큼 system에 프로덕션 유저 프로필 블록을 넣고 마지막 답변에서 그 이름을 부르게 해 "프롬프트의 이름을
# 옮겨 쓰는" 법을 가르친다. 캐릭터 표식(_MARK)·실측 페르소나 이름(멜리사)은 풀에서 뺀다 — 일반화를 재기 위해서다.
NAME_POOL = ["지수", "민준", "서연", "하늘", "유진", "현우", "도윤", "수아", "예린", "태양", "지호", "채원", "시우", "은서",
             "준호", "다은", "건우", "소율", "재민", "가은", "제니", "리아", "노아", "엘리", "소피아", "에밀리", "다니엘",
             "루카스", "제이", "케빈"]
NAME_RATE = 0.12


# ── 순수 보조(테스트 대상) ───────────────────────────────────────────────────────

def neutralize_text(text: str) -> str:
    """캐릭터 이름을 중립어로 — 마스코트 자신을 가리키는 '루시아/히요리'는 '마스코트'(파일명·메모 내용 포함),
    사용자 이름 '멜리사(님)'은 '내'. 도구 인자·도구 결과에도 같은 규칙을 써서 발화와 인자가 어긋나지 않게 한다."""
    text = re.sub(r"(루시아|히요리)(야|아)(?=[\s,，.!?~]|$)", "마스코트", text)
    text = text.replace("루시아", "마스코트").replace("히요리", "마스코트")
    return text.replace("멜리사님", "내").replace("멜리사", "내")


def neutralize_user(content: str) -> str:
    """사용자 발화 — 앞머리 호격("루시아야, ")은 삭제, 나머지는 neutralize_text."""
    head, tail = content.split("[사용자 메시지]\n", 1) if "[사용자 메시지]\n" in content else ("", content)
    tail = neutralize_text(_NAME_HEAD.sub("", tail))
    return (head + "[사용자 메시지]\n" + tail) if head else tail


def targets(messages: list) -> list:
    """다시 생성할 메시지 인덱스 — 어시스턴트 본문 전부 + 캐릭터 표식이 든 한마디."""
    out = []
    for i, m in enumerate(messages):
        if m.get("role") != "assistant":
            continue
        c = m.get("content") or ""
        if m.get("tool_calls"):
            if c.strip() and _MARK.search(c):
                out.append(i)
        elif c.strip():
            out.append(i)
    return out


def brief_numbers(brief: str) -> list:
    return [n.replace(",", "") for n in re.findall(r"\d[\d,]*(?:\.\d+)?", brief) if len(n.replace(",", "")) >= 2]


def brief_for_prompt(brief: str) -> str:
    """brief의 ' — ' 뒤 채점 규칙("성공했다고 말하면 절대 안 된다")은 프롬프트에서 뺀다 — 모델이 그 문장을 따라 읽는다."""
    return brief.split(" — ")[0].strip()


def tidy(text: str) -> str:
    """모델이 사용자 말투를 따라 붙인 웃음·울음 표기(ㅎㅎ·ㅋㅋ·ㅠㅠ)를 떼고 공백을 정리한다 — 거부 대신 정리."""
    s = re.sub(r"\s*[ㅎㅋㅠㅜ]{2,}", "", text.strip())
    # 여러 줄·글머리표로 나온 요약은 한 단락으로 합친다(줄바꿈 거부 대신 정리) — 마크다운 강조는 check_final이 거른다
    s = "\n".join(re.sub(r"^\s*(?:[-•*]|\d+\.)\s+", "", line) for line in s.splitlines())
    s = re.sub(r"\s*\n+\s*", " ", s)
    return re.sub(r"\s+([,.!?])", r"\1", s).strip()


def check_final(text: str, brief: str, *, is_last: bool = True, tool_free: bool = False) -> list:
    """생성된 답변의 결함 — 하드(표식·한자·줄바꿈·길이·마크다운·웃음 표기·규칙 문구 되읽기·말더듬·'저희'·
    자기 규정·역할 부정·도구 없는 실행 주장) + soft(brief 숫자 누락, 마지막 답변만).

    tool_free=True는 행 전체에 tool_calls가 하나도 없다는 뜻 — 그 행에서 "실행하겠습니다/했습니다"는
    하지 않은 일을 했다고 말하는 것(false_action)이다. 도구 행에서는 정상 보고라 검사하지 않는다."""
    flags = []
    s = text.strip()
    if not s:
        return ["empty"]
    if _MARK.search(s):
        flags.append("persona")
    flags += common.check_text(s)
    if _STUTTER.search(s):
        flags.append("stutter")
    if "저희" in s:
        flags.append("jeohui")
    if _SELF_LABEL.search(s):
        flags.append("self_label")
    if _ROLE_DENIAL.search(s):
        flags.append("role_denial")
    if tool_free and _ACTION_CLAIM.search(s) and not _ACTION_HEDGE.search(s):
        flags.append("false_action")
    if "\n" in s:
        flags.append("newline")
    if len(s) < 8 or len(s) > 320:      # 검색 결과 요약(wc-/jrt-)은 세 문장까지 허용
        flags.append("length")
    if _MD.search(s):
        flags.append("markdown")
    if re.search(r"ㅎㅎ|ㅋㅋ|ㅠㅠ|ㅜㅜ", s):
        flags.append("laugh")
    if re.search(r"말하지(는)? 않겠|지어내지|성공했다고|담아야 할|답변 규칙", s):
        flags.append("meta")
    # 도구가 이미 실행된 행("…했다고 보고")에서 결과를 보고하지 않고 "할까요?"로 되묻는 것은 결과를 거꾸로 읽은 것
    if brief.split(" — ")[0].rstrip().endswith("보고") and re.search(r"(할까요|드릴까요|볼까요)\?\s*$", s) and "습니다" not in s:
        flags.append("asks_instead")
    if is_last:
        plain = s.replace(",", "")
        if any(n not in plain for n in brief_numbers(brief)):
            flags.append("soft:brief_number")
    return flags


def check_say(text: str) -> list:
    s = text.strip()
    flags = common.check_say(s)
    if _MARK.search(s):
        flags.append("persona")
    if "\n" in s:
        flags.append("newline")
    return flags


def pick_name(row_id: str):
    """행 id로 결정되는 보강 이름 — NAME_RATE 비율만 고르고 나머지는 None(재실행해도 같은 행·같은 이름)."""
    h = zlib.crc32(row_id.encode("utf-8"))
    if (h % 1000) >= NAME_RATE * 1000:
        return None
    return NAME_POOL[(h // 1000) % len(NAME_POOL)]


def address(text: str, name: str, variant: int):
    """중립 답변에 호칭을 자연스럽게 넣는다 — variant 짝수는 앞머리("지수님, …"), 홀수는 첫 문장 끝("…했습니다, 지수님.").
    이미 부르고 있거나 길이 상한(320)에 닿을 답변은 None(건너뜀)."""
    s = text.strip()
    if f"{name}님" in s or len(s) > 300:
        return None
    if s.startswith("네, "):
        return f"네, {name}님. {s[3:]}"
    if variant % 2 == 1:
        m = re.match(r"^([^.!?]{4,80}?(?:다|요))\.(\s+\S.*)?$", s)
        if m:
            return f"{m.group(1)}, {name}님.{m.group(2) or ''}"
    return f"{name}님, {s}"


def apply_name(msgs: list, texts: dict, name: str):
    """행 하나에 이름 보강 — system에 인적 정보 블록을 끼우고, 마지막 본문 답변(tool_calls 없는 target)에 호칭을 넣는다.
    넣을 자리가 없으면(본문 target 없음·이미 부름·너무 김) 아무것도 바꾸지 않고 None."""
    body_idx = [int(i) for i in texts if not msgs[int(i)].get("tool_calls")]
    if not body_idx:
        return None
    last = max(body_idx)
    new_text = address(texts[str(last)], name, zlib.crc32(texts[str(last)].encode("utf-8")))   # 앞·뒤 반반
    if new_text is None:
        return None
    system = msgs[0]["content"]
    if not system.startswith(common.PERSONA_PLACEHOLDER):
        return None
    msgs[0]["content"] = common.PERSONA_PLACEHOLDER + common.user_info_block(name) + system[len(common.PERSONA_PLACEHOLDER):]
    out = dict(texts)
    out[str(last)] = new_text
    return out


# ── build ───────────────────────────────────────────────────────────────────────

def build():
    WORK.mkdir(parents=True, exist_ok=True)
    n = n_targets = n_say = n_user_changed = 0
    with ROWS.open("w", encoding="utf-8") as f:
        for split in ("tools_train", "tools_eval"):
            df = common.load("lucia", split)
            for _, r in df.iterrows():
                msgs = json.loads(r["messages"])
                for m in msgs:
                    if m["role"] == "user":
                        new = neutralize_user(m["content"])
                        n_user_changed += new != m["content"]
                        m["content"] = new
                    elif m["role"] == "tool":
                        m["content"] = neutralize_text(m["content"])
                    for tc in m.get("tool_calls") or []:
                        tc["function"]["arguments"] = neutralize_text(tc["function"]["arguments"])
                t = targets(msgs)
                n_targets += len(t)
                n_say += sum(1 for i in t if msgs[i].get("tool_calls"))
                f.write(json.dumps({"id": r["id"], "split": split, "kind": r["kind"], "messages": msgs,
                                    "tools": json.loads(r["tools"]), "tool_names": json.loads(r["tool_names"]),
                                    "final_answer_needed": bool(r["final_answer_needed"]),
                                    # brief에 남은 캐릭터 이름도 중립화 — 모델이 brief의 이름을 답변에 옮겨 쓴다
                                    "final_brief": [neutralize_text(b) for b in json.loads(r["final_brief"])], "targets": t},
                                   ensure_ascii=False) + "\n")
                n += 1
    print(f"rows {n} | 재생성 대상 {n_targets}(한마디 {n_say}) | 이름 지운 사용자 발화 {n_user_changed} → {ROWS}")


# ── generate ───────────────────────────────────────────────────────────────────

def _catalog(rows: list) -> dict:
    cat = {}
    for r in rows:
        for t in r["tools"]:
            cat.setdefault(t["function"]["name"], t)
    return cat


def _llm(messages: list, tools: list | None, max_tokens: int, temperature: float) -> tuple:
    payload = {"messages": messages, "temperature": temperature, "top_p": 0.9, "max_tokens": max_tokens,
               "chat_template_kwargs": {"enable_thinking": False}}
    if tools:
        # 도구 정의는 앞 턴의 tool_calls 렌더용일 뿐 — 답변 차례에 다시 검색하지 못하게 호출을 막는다
        # (검색 결과가 빈약한 wc-pos 행에서 모델이 web_search를 또 부르던 실패 61건의 원인)
        payload["tools"] = tools
        payload["tool_choice"] = "none"
    for attempt in range(4):        # 서버가 잠깐 끊겨도(연결 리셋) 행 하나 때문에 전체가 죽지 않게
        try:
            r = requests.post(LLM_URL, json=payload, timeout=300)
            r.raise_for_status()
            break
        except (requests.ConnectionError, requests.Timeout) as e:
            if attempt == 3:
                raise
            time.sleep(5 * (attempt + 1))
    c = r.json()["choices"][0]["message"]
    return (c.get("content") or "").strip(), bool(c.get("tool_calls"))


def _regen_row(row: dict, cat: dict) -> dict:
    msgs = [dict(m) for m in row["messages"]]
    brief = (row["final_brief"] or [""])[0]
    used = [tc["function"]["name"] for m in msgs for tc in (m.get("tool_calls") or [])]
    tools = [cat[n] for n in dict.fromkeys(used) if n in cat]
    texts, fails, soft = {}, [], []
    last_idx = row["targets"][-1] if row["targets"] else -1
    tool_free = not any(m.get("tool_calls") for m in msgs)
    for idx in row["targets"]:
        target = msgs[idx]
        is_say = bool(target.get("tool_calls"))
        best, best_flags = None, ["never"]
        for attempt in range(MAX_TRIES):
            temp = 0.4 if attempt == 0 else 0.8      # 첫 시도는 낮은 온도로 도구 결과를 그대로 옮기게, 재시도는 다양성
            if is_say:
                user = next(m["content"] for m in msgs[:idx] if m["role"] == "user")
                tool = target["tool_calls"][0]["function"]["name"]
                hint = {"web_search": "검색해 보겠습니다 / 찾아보겠습니다 꼴", "read_webpage": "페이지를 읽어보겠습니다 꼴"}.get(tool, "")
                prompt = [{"role": "system", "content": NEUTRAL_PERSONA + RULES_SAY},
                          {"role": "user", "content": f"요청: {user.split('[사용자 메시지]')[-1].strip()}\n실행할 도구: {tool} {hint}\n한마디:"}]
                text, called = _llm(prompt, None, 40, temp)
                text = tidy(text)
                flags = check_say(text) + (["tool_call"] if called else [])
            else:
                # 행의 system이 [기억하고 있는 사실] 블록을 품고 있으면(mem-b-*) 생성 프롬프트에도 그대로 싣는다
                mem_block = msgs[0]["content"][len(common.PERSONA_PLACEHOLDER):-len(common.JARVIS + common.WEB)] \
                    if msgs[0]["content"].startswith(common.PERSONA_PLACEHOLDER) and msgs[0]["content"].endswith(common.JARVIS + common.WEB) else ""
                system = NEUTRAL_PERSONA + mem_block + common.JARVIS + common.WEB + RULES_FINAL.format(brief=brief_for_prompt(brief))
                history = [{"role": "system", "content": system}] + [
                    {k: v for k, v in m.items()} for m in msgs[1:idx]]
                text, called = _llm(history, tools, 160, temp)
                text = tidy(text)
                flags = check_final(text, brief, is_last=(idx == last_idx), tool_free=tool_free) + (["tool_call"] if called else [])
            hard = [f for f in flags if not f.startswith("soft:")]
            if not hard:
                best, best_flags = text, flags
                if not flags:
                    break
            elif best is None:
                best, best_flags = None, flags
        if best is None:
            fails.append({"idx": idx, "flags": best_flags})
            continue
        soft += [f for f in best_flags if f.startswith("soft:")]
        texts[str(idx)] = best
        msgs[idx] = dict(target, content=best)      # 뒤 턴 생성에 앞 턴의 새 답변을 문맥으로 쓴다
    return {"id": row["id"], "texts": texts, "fails": fails, "soft": sorted(set(soft)), "ok": not fails}


def generate(limit: int = 0):
    rows = [json.loads(l) for l in ROWS.read_text(encoding="utf-8").splitlines() if l.strip()]
    done = set()
    if GEN.exists():
        done = {json.loads(l)["id"] for l in GEN.read_text(encoding="utf-8").splitlines() if l.strip()}
    todo = [r for r in rows if r["id"] not in done]
    if limit:
        todo = todo[:limit]
    cat = _catalog(rows)
    print(f"전체 {len(rows)} / 완료 {len(done)} / 남음 {len(todo)} — 병렬 {PARALLEL}", flush=True)
    t0 = time.perf_counter()
    n_ok = n_fail = 0
    with GEN.open("a", encoding="utf-8") as out, cf.ThreadPoolExecutor(PARALLEL) as ex:
        for i, res in enumerate(ex.map(lambda r: _regen_row(r, cat), todo), 1):
            with _lock:
                out.write(json.dumps(res, ensure_ascii=False) + "\n")
                out.flush()
            n_ok += res["ok"]
            n_fail += not res["ok"]
            if i % 50 == 0 or i == len(todo):
                el = time.perf_counter() - t0
                print(f"{i}/{len(todo)} ok={n_ok} fail={n_fail} {el/60:.1f}분 (남은 예상 {(len(todo)-i)*el/i/60:.0f}분)", flush=True)
    print("generate 완료", flush=True)


# ── assemble ───────────────────────────────────────────────────────────────────

FIXES_SRC = common.AUTHORED / "jarvis_only_fixes.json"


def load_fixes() -> dict:
    """수기 교정본 {행 id: {메시지 인덱스(str): 텍스트}} — 재생성이 규칙은 통과했지만 내용이 깨진 행(스펙 부록 B)."""
    if not FIXES_SRC.exists():
        return {}
    return json.loads(FIXES_SRC.read_text(encoding="utf-8"))["rows"]


def assemble() -> dict:
    rows = {json.loads(l)["id"]: json.loads(l) for l in ROWS.read_text(encoding="utf-8").splitlines() if l.strip()}
    gens = {json.loads(l)["id"]: json.loads(l) for l in GEN.read_text(encoding="utf-8").splitlines() if l.strip()}
    fixes = load_fixes()
    unknown = sorted(set(fixes) - set(rows))
    if unknown:
        print(f"교정 파일의 알 수 없는 행 id {unknown}"); sys.exit(1)
    out = {"tools_train": [], "tools_eval": []}
    dropped, soft_count, manual_count, name_count, errors = [], 0, 0, 0, []
    from devtools.dataset import validate as _v
    # 홀드아웃(검사 8) — 실측 배터리 발화는 학습 데이터에 없어야 한다. 원본(루시아)이 통과했어도 여기서 다시 본다.
    holdout = {common.normalize_utterance(u): u for u in common.holdout_utterances()}
    for rid, row in rows.items():
        g = gens.get(rid)
        if g is None or not g["ok"]:
            dropped.append(rid)
            continue
        msgs = row["messages"]
        texts = dict(g["texts"])
        if rid in fixes:
            bad = [i for i in fixes[rid] if i not in texts]
            if bad:
                errors.append(f"{rid}: 교정 인덱스 {bad}는 재생성 대상이 아님")
            texts.update(fixes[rid])
            manual_count += 1
        name = pick_name(rid)
        named = apply_name(msgs, texts, name) if name else None
        if named is not None:
            texts = named
            name_count += 1
        for idx, text in texts.items():
            msgs[int(idx)]["content"] = text
        # 최종 검증 — 표식 잔존·한자·system 규칙·한마디 규칙 + 재생성/교정 텍스트 전부를 현재 규칙으로 다시 게이트
        # (규칙이 뒤에 추가돼도 옛 gen.jsonl이 그냥 통과하지 않게)
        brief = (row["final_brief"] or [""])[0]
        tool_free = not any(m.get("tool_calls") for m in msgs)
        last_idx = row["targets"][-1] if row["targets"] else -1
        for idx, text in texts.items():
            i = int(idx)
            if msgs[i].get("tool_calls"):
                hard = check_say(text)
            else:
                hard = [f for f in check_final(text, brief, is_last=(i == last_idx), tool_free=tool_free)
                        if not f.startswith("soft:")]
            if hard:
                errors.append(f"{rid}#{idx}: {hard} {text[:60]!r}")
        for m in msgs:
            if m["role"] == "assistant" and _MARK.search(m.get("content") or ""):
                errors.append(f"{rid}: 표식 잔존 {m['content'][:40]!r}")
            if m["role"] == "user" and re.search(r"루시아|히요리|멜리사", m["content"]):
                errors.append(f"{rid}: user 이름 잔존")
        errors.extend(_v.row_errors(rid, msgs, row["tools"]))
        errors.extend(_v.holdout_errors(rid, msgs, holdout))
        soft_count += bool(g["soft"])
        out[row["split"]].append({
            "id": rid, "kind": row["kind"], "messages": json.dumps(msgs, ensure_ascii=False),
            "tools": json.dumps(row["tools"], ensure_ascii=False), "tool_names": json.dumps(row["tool_names"], ensure_ascii=False),
            "final_answer_needed": row["final_answer_needed"], "final_brief": json.dumps(row["final_brief"], ensure_ascii=False),
            "final_source": ("manual" if rid in fixes else "stock-neutral") + ("+name" if named is not None else ""),
            "judge_ok": True,
            "judge_flags": json.dumps(g["soft"], ensure_ascii=False)})
    if errors:
        print(f"검증 실패 {len(errors)}건"); [print("  ", e) for e in errors[:60]]
        sys.exit(1)
    (WORK / "data").mkdir(parents=True, exist_ok=True)
    stats = {"dropped": len(dropped), "soft_rows": soft_count, "manual_rows": manual_count, "name_rows": name_count}
    for key, recs in out.items():
        df = pd.DataFrame(recs)
        path = WORK / common.FILES[key]
        df.to_parquet(path, index=False)
        stats[key] = len(df)
        print(f"[{key}] {len(df)}행 → {path}")
    print(f"제외(생성 실패) {len(dropped)}행: {dropped[:10]}{' …' if len(dropped) > 10 else ''} | brief 숫자 일부 누락(soft) {soft_count}행"
          f" | 수기 교정 {manual_count}행 | 이름 보강 {name_count}행")
    (WORK / "stats.json").write_text(json.dumps(stats, ensure_ascii=False, indent=1), encoding="utf-8")
    return stats


# ── push ───────────────────────────────────────────────────────────────────────

def push(message: str, dry_run: bool):
    from huggingface_hub import HfApi
    stats = json.loads((WORK / "stats.json").read_text(encoding="utf-8"))
    readme = README_SRC.read_text(encoding="utf-8")
    readme = readme.replace("{{TRAIN}}", f"{stats['tools_train']:,}").replace("{{EVAL}}", f"{stats['tools_eval']:,}")
    readme = readme.replace("{{TRAIN_RAW}}", str(stats["tools_train"])).replace("{{EVAL_RAW}}", str(stats["tools_eval"]))
    (WORK / "README.md").write_text(readme, encoding="utf-8")
    print(f"README {len(readme)}자, 행 수 {stats}")
    if dry_run:
        print("dry-run — 업로드하지 않음")
        return
    api = HfApi()
    api.create_repo(REPO, repo_type="dataset", exist_ok=True)
    for key in ("tools_train", "tools_eval"):
        api.upload_file(path_or_fileobj=str(WORK / common.FILES[key]), path_in_repo=common.FILES[key],
                        repo_id=REPO, repo_type="dataset", commit_message=message)
    api.upload_file(path_or_fileobj=str(WORK / "README.md"), path_in_repo="README.md",
                    repo_id=REPO, repo_type="dataset", commit_message=message + " (README)")
    print(f"푸시 완료: https://huggingface.co/datasets/{REPO}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["build", "generate", "assemble", "push"])
    ap.add_argument("--message", default="jarvis-only dataset")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--limit", type=int, default=0, help="generate: 이번 실행에서 처리할 행 수 상한(시험용)")
    a = ap.parse_args()
    {"build": build, "generate": lambda: generate(a.limit), "assemble": assemble,
     "push": lambda: push(a.message, a.dry_run)}[a.cmd]()


if __name__ == "__main__":
    main()
