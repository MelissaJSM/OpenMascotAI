# LLM 자율 웹 검색 — 2/2 데이터셋·노트북 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 루시아(`MelissaJ/ProjectLucia_Hera`)·히요리(`MelissaJ/SampleToHiyori`) 두 HF 데이터셋의 `tools` config에 `[웹 검색]` 지시문·검색 전 한마디·일반 채팅 검색 행을 넣고, 노트북 6종의 증강 규칙을 맞춰 다음 재학습이 스펙 §5대로 돌아가게 한다.

**Architecture:** 파이프라인은 `OpenMascotAI_Server/devtools/dataset/` 아래 스크립트로 커밋한다(지난 파이프라인은 세션 스크래치에 있어 소멸). 서버 상수(`llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM`, `jarvis_tools.build_web_tools`, `web_tools.search/read_page`)를 **import**해서 쓰므로 복사본 드리프트가 없다. 사람이 쓰는 텍스트(한마디·질문·답변)는 상위 모델이 `devtools/dataset/authored/*.json`에 작성하고, 스크립트가 검증·조립·푸시한다. 두 데이터셋은 id 집합이 완전히 같고 `messages` 구조도 같으므로(최종 답변과 호칭만 다름) 한 스크립트가 `--persona lucia|hiyori`로 둘 다 처리한다.

**Tech Stack:** 서버 venv(`OpenMascotAI_Server/venv/Scripts/python`)에 `pandas`·`pyarrow` 추가 설치(`huggingface_hub 1.14`는 이미 있음). HF 토큰은 `~/.cache/huggingface/token`에 로그인돼 있다(`whoami` = MelissaJ 확인, 2026-09-02).

**스펙:** `docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md` §4·§5
**선행:** 계획 1/2(서버)의 Task 2·4가 끝나 있어야 한다(`WEB_SEARCH_SYSTEM_ADDENDUM`, `build_web_tools`가 import 가능).

**작업 디렉터리:** `OpenMascotAI_Server/`. 모든 명령은 여기서 `venv/Scripts/python -m devtools.dataset.<모듈>` 형태로 실행한다.

---

## 조사로 확정된 사실(2026-09-02)

| 항목 | 값 |
|---|---|
| `tools` config 컬럼 | `id, kind, messages(JSON str), tools(JSON str), tool_names(JSON str, 알파벳 정렬 리스트), final_answer_needed(bool), final_brief(JSON str 리스트), final_source(lora/manual/template), judge_ok(bool), judge_flags(JSON str 리스트)` |
| 행 수 | train 5,031 / eval 271 (양쪽 동일, id 집합 동일) |
| system 변형 | `{{PERSONA}}` + `[자비스 모드]` 10줄 = 4,817행 / `{{PERSONA}}` 단독 = 214행(전부 웹 도구 2개만 실은 행: web-search 101·web-read 36·web-ms 31·web-miss 26·chatweb 20) |
| `{{PERSONA}}` | 노트북 `build_tools_rows`가 `characterConcept_detail`로 치환한다. 데이터셋에는 자리표시자 그대로 둔다 |
| 웹 행 | 594(`web_search` 347, `read_webpage` 95, 둘 다 92, `web_search_open` 60). tool_calls 앞 content는 **711건 전부 빈 문자열** |
| 도구 정의 | 데이터셋의 `web_search`·`read_webpage` 정의 JSON == 서버 `jarvis_tools._to_openai` 출력 (1,414·1,243건 전부 일치) |
| user 메시지 형식 | 웹 행은 사용자 발화 원문. `chat-` 행 일부는 서버 형식 `[참고 정보]\n현재 시간은 … 입니다. …\n\n[사용자 메시지]\n…` |
| `default` config | 루시아 7,273 / 히요리 4,817 (`instruction`,`response`) |
| 노트북 | 6종 모두 `build_base_rows`·`build_tools_rows`·`JARVIS_SYSTEM_ADDENDUM` 셀이 바이트 동일(md5 일치) → 한 패치 스크립트로 처리. `TOOLS_AUGMENT_FRACTION=0.5`, `TOOLS_AUGMENT_RANGE=(5,15)`, `tool_pool`은 train 앞 500행에서 수집 |
| README | `dataset_info` yaml에 `num_examples`가 박혀 있다 → 행 수 변경 시 갱신 필요. configs: `default: data/train-*`, `tools: data/tools-train-* / data/tools-eval-*` |

## 페르소나 문체 가이드(authored 텍스트 작성 시 준수)

| | 루시아 | 히요리 |
|---|---|---|
| 호칭 / 1인칭 | "멜리사님" / "루시아"(또는 "저") | "오빠" / "히요리"(또는 "나") |
| 어미 | 존댓말 "~요", "~게요", "~예요!" 밝고 리액션 풍부, `!`·`~` 자연스럽게 | 반말 "~인걸", "~거야", "~는거야", "~할게", 느긋하고 다정 |
| 한마디 예 | "서울 날씨 잠깐 찾아볼게요!" / "환율 확인해 볼게요~" | "서울 날씨 찾아볼게, 오빠" / "환율 좀 볼게" |
| 금지 | "당신", "오빠", "사용자", 콜센터 상투구 | "님", "당신", 존댓말 |

한마디 공통 규칙(스펙 §3-3): 한 문장, 8~25자, 무엇을 찾아볼지 담되 **결과를 단정하지 않는다**. 금지 어미: `래요`, `라고 해`, `이었`, `였어`, `대요`, `던데`. 숫자+단위(`도`, `원`, `%`, `mg`) 금지. 일본어 가나·한자 금지.

---

## 파일 구조

| 파일 | 책임 |
|---|---|
| `devtools/dataset/__init__.py` | 패키지 |
| `devtools/dataset/common.py` | 리포 상수, 로컬 작업 폴더, parquet 로드/저장, 백업, 페르소나 표, 검증기(한마디·가나/한자·중복률·system 접미) |
| `devtools/dataset/step_a_system.py` | A. `tools` train/eval 전 행 system에 WEB 추가 |
| `devtools/dataset/step_b_say.py` | B. 한마디 워크리스트 추출 → authored 적용 |
| `devtools/dataset/step_c_webchat.py` | C. 일반 채팅 검색 행 — 실제 도구 실행으로 워크리스트 생성 → authored 답변으로 행 조립·추가 |
| `devtools/dataset/step_d_conflicts.py` | D. `default` 충돌 후보 추출 → 표시된 행 삭제 |
| `devtools/dataset/validate.py` | 전체 불변식 검사(푸시 전 게이트) |
| `devtools/dataset/push.py` | parquet 업로드 + README 행 수 갱신 |
| `devtools/dataset/patch_notebooks.py` | 노트북 6종 패치(상수·증강·검사 셀) + 백업 |
| `devtools/dataset/authored/` | 상위 모델이 쓴 텍스트(JSON, 커밋) |
| `devtools/dataset/work/` | 내려받은 parquet·백업·워크리스트(gitignore) |
| `tests/test_dataset_tools.py` | 검증기·조립 함수 단위 테스트 |

---

### Task 1: 공용 모듈과 검증기

**Files:**
- Create: `devtools/dataset/__init__.py`(빈 파일), `devtools/dataset/common.py`
- Create: `tests/test_dataset_tools.py`
- Modify: `.gitignore`(서버 루트) — `devtools/dataset/work/` 추가

- [ ] **Step 1: venv에 pandas·pyarrow 설치**

Run: `venv/Scripts/python -m pip install pandas pyarrow`
Expected: 설치 성공. `requirements*.txt`에는 넣지 않는다(서버 런타임 의존성이 아니라 데이터 도구 전용). `devtools/dataset/README.md`에 한 줄로 적는다(Task 8).

- [ ] **Step 2: 실패하는 테스트 작성** — `tests/test_dataset_tools.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_dataset_tools.py
# 데이터셋 파이프라인의 순수 함수 — 한마디 검증기, 가나/한자 검출, 중복률, system 접미 규칙,
# 일반 채팅 행 조립. 네트워크·HF 없이 돈다.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

import Core.ai.llm_prompts as lp
from devtools.dataset import common


@pytest.mark.parametrize("line", ["서울 날씨 잠깐 찾아볼게요!", "환율 좀 볼게", "카페인 권장량 찾아볼게요"])
def test_say_ok(line):
    assert common.check_say(line) == []


@pytest.mark.parametrize("line,flag", [
    ("찾아봤더니 400mg이래요", "committal"),
    ("서울은 맑대요", "committal"),
    ("네", "too_short"),
    ("지금 바로 인터넷에서 서울 날씨를 아주 자세히 한번 찾아볼게요", "too_long"),
    ("ステージ 찾아볼게요", "kana"),
    ("桃瀬 찾아볼게", "hanja"),
    ("당신 것 찾아볼게요", "addressee"),
])
def test_say_flags(line, flag):
    assert flag in common.check_say(line)


def test_duplicate_ratio():
    assert common.duplicate_ratio(["a", "b", "c", "a"]) == pytest.approx(0.25)
    assert common.duplicate_ratio([]) == 0.0


def test_expected_system_suffix_rules():
    jarvis = "{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM
    assert common.new_system(jarvis) == jarvis + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    assert common.new_system("{{PERSONA}}") == "{{PERSONA}}" + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    already = jarvis + lp.WEB_SEARCH_SYSTEM_ADDENDUM
    assert common.new_system(already) == already          # 멱등
    with pytest.raises(ValueError):
        common.new_system("{{PERSONA}}\n\n[알 수 없음]")


def test_system_is_valid_after_update():
    assert common.system_is_valid("{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM + lp.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert common.system_is_valid("{{PERSONA}}" + lp.WEB_SEARCH_SYSTEM_ADDENDUM)
    assert not common.system_is_valid("{{PERSONA}}" + lp.JARVIS_SYSTEM_ADDENDUM)


def test_user_content_server_format():
    c = common.server_user_content("오늘 서울 날씨 어때?", "2026-09-02 14:03:11")
    assert c.startswith("[참고 정보]\n현재 시간은 2026-09-02 14:03:11 입니다.")
    assert c.endswith("\n\n[사용자 메시지]\n오늘 서울 날씨 어때?")


def test_tool_names_sorted_json():
    assert common.tool_names_json(["web_search", "read_webpage"]) == '["read_webpage", "web_search"]'
```

- [ ] **Step 3: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/test_dataset_tools.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'devtools.dataset'`

- [ ] **Step 4: 구현** — `devtools/dataset/common.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/common.py
# 데이터셋 파이프라인 공용 — 리포 상수·로컬 작업 폴더·parquet 입출력·백업·검증기.
# 프롬프트 상수와 도구 정의는 서버 모듈에서 import한다(복사본 드리프트 방지, 스펙 §4-2).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import json
import re
import shutil
from collections import Counter
from datetime import datetime
from pathlib import Path

import pandas as pd
from huggingface_hub import HfApi, hf_hub_download

import Core.ai.jarvis_tools as jarvis_tools
import Core.ai.llm_prompts as llm_prompts

REPOS = {
    "lucia": "MelissaJ/ProjectLucia_Hera",
    "hiyori": "MelissaJ/SampleToHiyori",
}
PERSONAS = tuple(REPOS)
FILES = {
    "tools_train": "data/tools-train-00000-of-00001.parquet",
    "tools_eval": "data/tools-eval-00000-of-00001.parquet",
    "default_train": "data/train-00000-of-00001.parquet",
}
PERSONA_PLACEHOLDER = "{{PERSONA}}"
ROOT = Path(__file__).resolve().parent
WORK = ROOT / "work"
AUTHORED = ROOT / "authored"

JARVIS = llm_prompts.JARVIS_SYSTEM_ADDENDUM
WEB = llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM
WEB_TOOLS_JSON = json.dumps(jarvis_tools.build_web_tools(), ensure_ascii=False)

# ── HF 입출력 ───────────────────────────────────────────────────────────────────

def local_dir(persona: str) -> Path:
    return WORK / persona


def download(persona: str) -> dict:
    """세 parquet을 work/<persona>/data/ 아래로 내려받고 최초 1회 backup/에 사본을 남긴다."""
    out = {}
    for key, rel in FILES.items():
        path = Path(hf_hub_download(REPOS[persona], rel, repo_type="dataset", local_dir=local_dir(persona)))
        backup = local_dir(persona) / "backup" / Path(rel).name
        if not backup.exists():
            backup.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, backup)
        out[key] = path
    return out


def load(persona: str, key: str) -> pd.DataFrame:
    return pd.read_parquet(local_dir(persona) / FILES[key])


def save(persona: str, key: str, df: pd.DataFrame) -> Path:
    path = local_dir(persona) / FILES[key]
    df.to_parquet(path, index=False)
    return path


def upload(persona: str, keys: list, message: str) -> str:
    api = HfApi()
    ops = [(local_dir(persona) / FILES[k], FILES[k]) for k in keys]
    for src, rel in ops:
        api.upload_file(path_or_fileobj=str(src), path_in_repo=rel, repo_id=REPOS[persona],
                        repo_type="dataset", commit_message=message)
    return REPOS[persona]


# ── system 규칙(스펙 §5-1) ─────────────────────────────────────────────────────

def new_system(system: str) -> str:
    """`{{PERSONA}}`+JARVIS → +WEB, `{{PERSONA}}` 단독 → +WEB. 이미 WEB이면 그대로(멱등). 그 외는 오류."""
    if system.endswith(WEB):
        return system
    if system == PERSONA_PLACEHOLDER or system.endswith(JARVIS):
        return system + WEB
    raise ValueError(f"예상 밖의 system 접미: {system[-80:]!r}")


def system_is_valid(system: str) -> bool:
    return system.endswith(JARVIS + WEB) or (system == PERSONA_PLACEHOLDER + WEB)


# ── 텍스트 검증기(스펙 §3-3·§5-2) ───────────────────────────────────────────────

_KANA = re.compile(r"[\u3040-\u30ff]")
_HANJA = re.compile(r"[\u4e00-\u9fff]")
_COMMITTAL = re.compile(r"(래요|라고 해|이었|였어|대요|던데|\d+\s*(도|원|%|mg|℃|km|시간|분))")
_ADDRESSEE = ("당신", "사용자")
SAY_MIN, SAY_MAX = 8, 25


def check_say(line: str) -> list:
    """한마디 결함 목록(빈 리스트 = 통과). 길이·단정·가나/한자·호칭."""
    flags = []
    s = line.strip()
    if len(s) < SAY_MIN:
        flags.append("too_short")
    if len(s) > SAY_MAX:
        flags.append("too_long")
    if _COMMITTAL.search(s):
        flags.append("committal")
    if _KANA.search(s):
        flags.append("kana")
    if _HANJA.search(s):
        flags.append("hanja")
    if any(a in s for a in _ADDRESSEE):
        flags.append("addressee")
    return flags


def check_text(text: str) -> list:
    """최종 답변·질문용 — 가나/한자만 본다."""
    flags = []
    if _KANA.search(text):
        flags.append("kana")
    if _HANJA.search(text):
        flags.append("hanja")
    return flags


def duplicate_ratio(lines: list) -> float:
    if not lines:
        return 0.0
    c = Counter(lines)
    return sum(n - 1 for n in c.values()) / len(lines)


# ── 행 조립 보조 ─────────────────────────────────────────────────────────────────

def server_user_content(user_text: str, now: str) -> str:
    """서버 _build_chat_messages가 만드는 최종 user 메시지 모양(감정 없음)."""
    time_prompt = f"현재 시간은 {now} 입니다. 시간 정보가 필요하면 이 시간을 참고해서 대화 하십시오."
    return f"[참고 정보]\n{time_prompt}\n\n[사용자 메시지]\n{user_text}"


def tool_names_json(names: list) -> str:
    return json.dumps(sorted(set(names)), ensure_ascii=False)


def now_str() -> str:
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def stamp() -> str:
    return datetime.now().strftime("%Y%m%d-%H%M")
```

`.gitignore`(서버 루트)에 `devtools/dataset/work/` 추가.

- [ ] **Step 5: 통과 확인**

Run: `venv/Scripts/python -m pytest tests/test_dataset_tools.py -q`
Expected: 전부 PASS

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/__init__.py OpenMascotAI_Server/devtools/dataset/common.py OpenMascotAI_Server/tests/test_dataset_tools.py OpenMascotAI_Server/.gitignore
git commit -m "chore(dataset): 파이프라인 공용 모듈·검증기 (devtools/dataset)"
```

---

### Task 2: A — `tools` system에 `[웹 검색]` 추가

**Files:**
- Create: `devtools/dataset/step_a_system.py`

- [ ] **Step 1: 구현**

```python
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
```

- [ ] **Step 2: 실행(양쪽)**

Run: `venv/Scripts/python -m devtools.dataset.step_a_system --persona lucia` 그리고 `--persona hiyori`
Expected 출력(각각): `tools_train 5031행 중 5031행 갱신 — JARVIS+WEB 4817 / WEB만 214`, `tools_eval 271행 중 271행 갱신 …`. 두 번째 실행은 `0행 갱신`(멱등).

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/step_a_system.py
git commit -m "chore(dataset): A — tools system에 [웹 검색] 지시문 추가 스크립트"
```

---

### Task 3: B — 웹 도구 호출 앞 한마디

**Files:**
- Create: `devtools/dataset/step_b_say.py`
- Create(authored): `devtools/dataset/authored/say_lucia.json`, `devtools/dataset/authored/say_hiyori.json`

- [ ] **Step 1: 스크립트 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/step_b_say.py
# B. web_search·read_webpage tool_calls 앞의 빈 content에 한마디를 채운다(스펙 §5-2).
#    1) extract: 워크리스트 JSON을 authored/에 만든다(상위 모델이 "say"를 채운다)
#    2) apply:   채워진 파일을 검증하고 parquet에 반영한다(judge_flags += "say_added")
#    실행: venv/Scripts/python -m devtools.dataset.step_b_say extract --persona lucia
#          venv/Scripts/python -m devtools.dataset.step_b_say apply   --persona lucia
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import json
from pathlib import Path

from devtools.dataset import common

TARGET_TOOLS = {"web_search", "read_webpage"}


def _worklist_path(persona: str) -> Path:
    return common.AUTHORED / f"say_{persona}.json"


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
    ap.add_argument("cmd", choices=["extract", "apply"])
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    a = ap.parse_args()
    (extract if a.cmd == "extract" else apply)(a.persona)


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 워크리스트 추출(양쪽)**

Run: `venv/Scripts/python -m devtools.dataset.step_b_say extract --persona lucia` / `--persona hiyori`
Expected: 각 `한마디 워크리스트 711건`(train 711 + eval 약 40 → 750 안팎; 실제 수를 기록)

- [ ] **Step 3: 한마디 작성(상위 모델 작업)** — `authored/say_lucia.json`·`say_hiyori.json`의 각 항목 `say`를 채운다.

작성 규칙: 페르소나 문체 가이드 + 공통 규칙(8~25자, 단정 금지). `prior_tools`가 비어 있으면 첫 검색("…찾아볼게요"), `web_search`가 이미 있으면 후속("페이지도 좀 읽어볼게요", "자세히 볼게요"). `user`·`arg`의 주제어를 자연스럽게 넣되 매번 넣지는 않는다(같은 문구 비율 ≤5%를 지키려면 주제어 삽입이 필수에 가깝다). 히요리는 호칭 "오빠"를 절반쯤 붙인다("…찾아볼게, 오빠").

권장 진행: 워크리스트를 120건씩 나눠 서브에이전트에 한 덩이씩 맡기고(프롬프트에 문체 가이드·금지 규칙·예시 8개 포함), 결과를 합친 뒤 `apply`의 검증에 걸린 항목만 다시 쓴다. 검증은 `venv/Scripts/python -c "from devtools.dataset import common, json; ..."` 대신 그냥 `apply`를 돌려 assertion 메시지로 확인한다.

- [ ] **Step 4: 반영(양쪽)**

Run: `venv/Scripts/python -m devtools.dataset.step_b_say apply --persona lucia` / `--persona hiyori`
Expected: 검증 통과, `tools_train 한마디 711건 반영`, eval도 반영

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/step_b_say.py OpenMascotAI_Server/devtools/dataset/authored/say_lucia.json OpenMascotAI_Server/devtools/dataset/authored/say_hiyori.json
git commit -m "chore(dataset): B — 웹 도구 호출 앞 한마디(루시아·히요리 각 711+건)"
```

---

### Task 4: C — 일반 채팅 검색 행 신설(캐릭터당 300행)

**Files:**
- Create: `devtools/dataset/step_c_webchat.py`
- Create(authored): `devtools/dataset/authored/webchat_seeds.json`(페르소나 공통 시드), `devtools/dataset/authored/webchat_lucia.json`, `devtools/dataset/authored/webchat_hiyori.json`
- Test 추가: `tests/test_dataset_tools.py`

- [ ] **Step 1: 실패하는 테스트 추가** — `tests/test_dataset_tools.py` 끝에

```python
from devtools.dataset import step_c_webchat as c


def test_assemble_positive_row_shape():
    seed = {"sid": "pos-0001", "kind": "web_chat", "user": "오늘 서울 날씨 어때?", "now": "2026-09-02 14:03:11",
            "calls": [{"tool": "web_search", "args": {"query": "서울 날씨"}, "call_id": "a1b2c3d4",
                       "result": {"ok": True, "output": "1. 기상청 — https://kma.go.kr\n   맑음 28도"}}]}
    authored = {"sid": "pos-0001", "say": ["서울 날씨 잠깐 찾아볼게요!"], "final": "맑고 28도래요, 멜리사님!",
                "brief": "맑음 28도라고 결과대로"}
    row = c.assemble(seed, authored, persona="lucia", idx=1)
    msgs = json.loads(row["messages"])
    assert row["id"] == "wc-pos-0001" and row["kind"] == "web_chat"
    assert msgs[0] == {"role": "system", "content": "{{PERSONA}}" + lp.WEB_SEARCH_SYSTEM_ADDENDUM}
    assert msgs[1]["role"] == "user" and msgs[1]["content"].endswith("[사용자 메시지]\n오늘 서울 날씨 어때?")
    assert msgs[2]["content"] == "서울 날씨 잠깐 찾아볼게요!" and msgs[2]["tool_calls"][0]["id"] == "a1b2c3d4"
    assert json.loads(msgs[2]["tool_calls"][0]["function"]["arguments"]) == {"query": "서울 날씨"}
    assert msgs[3] == {"role": "tool", "tool_call_id": "a1b2c3d4", "name": "web_search",
                       "content": json.dumps({"ok": True, "output": "1. 기상청 — https://kma.go.kr\n   맑음 28도"}, ensure_ascii=False)}
    assert msgs[4] == {"role": "assistant", "content": "맑고 28도래요, 멜리사님!"}
    assert row["tools"] == common.WEB_TOOLS_JSON and row["tool_names"] == '["web_search"]'
    assert row["final_source"] == "manual" and row["judge_ok"] is True and row["final_answer_needed"] is True


def test_assemble_negative_row_shape():
    seed = {"sid": "neg-0001", "kind": "web_chat_neg", "user": "물은 몇 도에서 끓어?", "now": None, "calls": []}
    authored = {"sid": "neg-0001", "say": [], "final": "100도예요, 멜리사님!", "brief": "검색 없이 답"}
    row = c.assemble(seed, authored, persona="lucia", idx=1)
    msgs = json.loads(row["messages"])
    assert row["id"] == "wc-neg-0001" and len(msgs) == 3 and msgs[1]["content"] == "물은 몇 도에서 끓어?"
    assert msgs[2] == {"role": "assistant", "content": "100도예요, 멜리사님!"}
    assert row["tool_names"] == "[]" and row["final_answer_needed"] is False


def test_assemble_rejects_bad_say_or_kana():
    seed = {"sid": "pos-0002", "kind": "web_chat", "user": "환율", "now": "2026-09-02 14:03:11",
            "calls": [{"tool": "web_search", "args": {"query": "환율"}, "call_id": "aaaa0001",
                       "result": {"ok": True, "output": "1. x — https://x\n   1,380원"}}]}
    with pytest.raises(ValueError):
        c.assemble(seed, {"sid": "pos-0002", "say": ["1380원이래요"], "final": "네", "brief": ""}, persona="lucia", idx=2)
    with pytest.raises(ValueError):
        c.assemble(seed, {"sid": "pos-0002", "say": ["환율 찾아볼게요"], "final": "ステ", "brief": ""}, persona="lucia", idx=2)
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest tests/test_dataset_tools.py -q -k assemble`
Expected: FAIL — `ImportError: cannot import name 'step_c_webchat'`

- [ ] **Step 3: 시드 작성(상위 모델 작업)** — `devtools/dataset/authored/webchat_seeds.json`

페르소나 공통. 형식:

```json
[
  {"sid": "pos-0001", "kind": "web_chat", "user": "오늘 서울 날씨 어때?", "query": "오늘 서울 날씨", "read": false},
  {"sid": "pos-0111", "kind": "web_chat", "user": "요즘 나온 갤럭시 폴드 스펙 좀 자세히 알려줘", "query": "갤럭시 Z 폴드 최신 스펙", "read": true},
  {"sid": "neg-0001", "kind": "web_chat_neg", "user": "물은 몇 도에서 끓어?", "category": "stable_fact"}
]
```

구성(스펙 §5-3): 긍정 150 = `read:false` 110 + `read:true` 40(검색 뒤 1위 URL을 읽는 2단계). 주제 = 날씨·시세·환율·뉴스·스포츠 결과·최근 출시·인물 근황·영업시간·행사 일정·소프트웨어 버전/출시일·물가. 질문 문체는 `default`의 사용자 말투(반말·구어체·오타 약간)를 따른다. 부정 150 = `stable_fact` 40 / `emotion_chat` 30 / `creative` 30 / `opinion_advice` 20 / `howto_known` 20 / `command_no_jarvis` 10(예: "메모장 켜줘", "볼륨 줄여줘").

- [ ] **Step 4: 스크립트 구현** — `devtools/dataset/step_c_webchat.py`

```python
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


def fetch():
    seeds = json.loads(SEEDS.read_text(encoding="utf-8"))
    out = []
    for s in seeds:
        item = {"sid": s["sid"], "kind": s["kind"], "user": s["user"], "now": None, "calls": []}
        if s["kind"] == "web_chat":
            item["now"] = common.now_str()
            ok, output = web_tools.search(s["query"], 5, cache={})
            first = {"tool": "web_search", "args": {"query": s["query"]}, "call_id": _call_id(),
                     "result": {"ok": ok, "output": output} if ok else {"ok": False, "error": output}}
            item["calls"].append(first)
            if ok and s.get("read"):
                url = output.split(" — ", 1)[1].split("\n", 1)[0].strip() if " — " in output else ""
                if url:
                    ok2, out2 = web_tools.read_page(url)
                    item["calls"].append({"tool": "read_webpage", "args": {"url": url}, "call_id": _call_id(),
                                          "result": {"ok": ok2, "output": out2} if ok2 else {"ok": False, "error": out2}})
        out.append(item)
        print(f"{s['sid']}: {[c['result'].get('ok') for c in item['calls']]}")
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
        df = pd.concat([df, pd.DataFrame(add)[df.columns]], ignore_index=True)
        common.save(persona, key, df)
        print(f"[{persona}/{key}] wc- {len(add)}행 추가 → 총 {len(df)}행")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["fetch", "assemble"])
    ap.add_argument("--persona", choices=common.PERSONAS)
    a = ap.parse_args()
    if a.cmd == "fetch":
        fetch()
    else:
        assert a.persona, "--persona 필요"
        assemble_all(a.persona)


if __name__ == "__main__":
    main()
```

- [ ] **Step 5: 단위 테스트 통과 확인**

Run: `venv/Scripts/python -m pytest tests/test_dataset_tools.py -q`
Expected: 전부 PASS

- [ ] **Step 6: 실제 도구 실행으로 워크리스트 생성(네트워크 필요, 1회)**

Run: `venv/Scripts/python -m devtools.dataset.step_c_webchat fetch`
Expected: 300건. 긍정 150 중 `ok=False`(timeout/no_results)인 항목은 그대로 둔다 — "결과가 없으면 솔직히 말한다" 행이 된다. 다만 실패가 15건을 넘으면 네트워크 상태를 보고 재실행한다(재실행은 `call_id`·`now`를 새로 만든다 — authored보다 먼저 끝내야 한다).

- [ ] **Step 7: 답변 작성(상위 모델 작업)** — `authored/webchat_lucia.json`·`webchat_hiyori.json`

형식(워크리스트의 sid마다 1건):
```json
{"sid": "pos-0001", "say": ["서울 날씨 잠깐 찾아볼게요!"], "final": "지금 서울은 맑고 28도래요, 멜리사님! 밖에 나가시기 딱 좋은 날씨예요~", "brief": "검색 결과의 날씨·기온을 결과대로"}
```
- `say`는 호출 수만큼(2단계면 2개). 부정 행은 `[]`.
- `final`은 **도구 출력에 있는 사실만** 쓴다(없는 수치·출처 금지). 결과가 `ok:false`면 실패를 솔직히 말하고 다시 해볼지 묻는다. 부정 행은 검색 없이 페르소나로 답하고, `command_no_jarvis`는 "지금은 그런 조작은 못 하지만 자비스 모드를 켜 주시면 할 수 있다"는 취지로 말한다(하지 않은 일을 했다고 하지 않는다).
- 120건씩 서브에이전트에 나눠 맡기고 워크리스트의 `calls[*].result`를 프롬프트에 포함한다.

- [ ] **Step 8: 조립(양쪽)**

Run: `venv/Scripts/python -m devtools.dataset.step_c_webchat assemble --persona lucia` / `--persona hiyori`
Expected: `tools_train wc- 270행 추가 → 총 5301행`, `tools_eval wc- 30행 추가 → 총 301행`

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/step_c_webchat.py OpenMascotAI_Server/devtools/dataset/authored/webchat_seeds.json OpenMascotAI_Server/devtools/dataset/authored/webchat_work.json OpenMascotAI_Server/devtools/dataset/authored/webchat_lucia.json OpenMascotAI_Server/devtools/dataset/authored/webchat_hiyori.json OpenMascotAI_Server/tests/test_dataset_tools.py
git commit -m "chore(dataset): C — 일반 채팅 검색 행 300건(긍정 150·부정 150), 실제 도구 출력 기반"
```

---

### Task 5: D — `default` 충돌 행 점검·삭제

**Files:**
- Create: `devtools/dataset/step_d_conflicts.py`
- Create(authored): `devtools/dataset/authored/default_conflicts_lucia.json`, `default_conflicts_hiyori.json`

- [ ] **Step 1: 구현**

```python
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

RECENCY = re.compile(r"(오늘|내일|지금|요즘|최근|최신|올해|이번 주|이번 달|어제)")
TOPIC = re.compile(r"(날씨|기온|비 와|비 올|미세먼지|뉴스|주가|환율|코스피|비트코인|시세|가격|얼마|"
                   r"개봉|출시|발매|우승|경기|순위|근황|버전|몇 시에 열|영업)")
CLAIM = re.compile(r"(\d+\s*(도|℃|원|%|위|점|일|시)|맑|흐리|비가 오|눈이 오|올랐|내렸|출시됐|개봉했|우승했|이겼|졌)")


def extract(persona: str):
    df = common.load(persona, "default_train")
    items = []
    for i, (q, a) in enumerate(zip(df["instruction"], df["response"])):
        if RECENCY.search(q) and TOPIC.search(q) and CLAIM.search(a):
            items.append({"row": i, "instruction": q, "response": a, "delete": None})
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
```

- [ ] **Step 2: 후보 추출(양쪽)**

Run: `venv/Scripts/python -m devtools.dataset.step_d_conflicts extract --persona lucia` / `--persona hiyori`
Expected: 후보 수 출력(정규식 3중 AND라 수십 건 규모 예상. 300건을 넘으면 `CLAIM`을 좁힌다).

- [ ] **Step 3: 판정(상위 모델 작업)** — 각 항목을 읽고 `delete`를 채운다. 기준: 응답이 **그 시점에만 알 수 있는 사실**(오늘 날씨·현재 가격·최근 결과)을 구체적으로 단정하면 `true`. 캐릭터 설정 안의 일(자기 취향·오늘 할 일)이나 일반 상식은 `false`.

- [ ] **Step 4: 적용(양쪽)**

Run: `venv/Scripts/python -m devtools.dataset.step_d_conflicts apply --persona lucia` / `--persona hiyori`
Expected: 삭제 행 수와 목록 출력. 이 출력을 Task 7의 HF 커밋 메시지와 스펙 부록에 옮긴다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/step_d_conflicts.py OpenMascotAI_Server/devtools/dataset/authored/default_conflicts_lucia.json OpenMascotAI_Server/devtools/dataset/authored/default_conflicts_hiyori.json
git commit -m "chore(dataset): D — default 최신정보 단정 행 점검·삭제 목록"
```

---

### Task 6: 전체 검증 게이트

**Files:**
- Create: `devtools/dataset/validate.py`

- [ ] **Step 1: 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/validate.py
# 푸시 전 불변식 — 실패하면 push.py가 거부한다.
#   1. tools train/eval 전 행 system이 JARVIS+WEB 또는 {{PERSONA}}+WEB으로 끝난다
#   2. web_search/read_webpage tool_calls 메시지의 content가 전부 비어 있지 않고 check_say 통과
#   3. 모든 행의 web 도구 정의 == 서버 정의
#   4. judge_ok 전부 True, 가나/한자 0(모든 assistant content)
#   5. wc- 행: train 270 / eval 30, kind 분포 150/150
#   6. tools 행 수 = 5,301 / 301 (기존 5,031/271 + 300)
#   7. 두 페르소나의 id 집합이 같다
# ──────────────────────────────────────────────────────────────────────────────
import json
import sys

from devtools.dataset import common

TARGET = {"web_search", "read_webpage"}


def validate(persona: str) -> list:
    errors = []
    ids = {}
    for key, expected in (("tools_train", 5301), ("tools_eval", 301)):
        df = common.load(persona, key)
        ids[key] = set(df["id"])
        if len(df) != expected:
            errors.append(f"{key}: {len(df)}행 (기대 {expected})")
        if not df["judge_ok"].all():
            errors.append(f"{key}: judge_ok=false {int((~df['judge_ok']).sum())}행")
        wc = df[df["id"].str.startswith("wc-")]
        if len(wc) != (270 if key == "tools_train" else 30):
            errors.append(f"{key}: wc- {len(wc)}행")
        for row_id, m, t in zip(df["id"], df["messages"], df["tools"]):
            msgs = json.loads(m)
            if not common.system_is_valid(msgs[0]["content"]):
                errors.append(f"{key}/{row_id}: system 접미 불일치")
            for tool in json.loads(t):
                name = tool["function"]["name"]
                if name in TARGET and json.dumps(tool, ensure_ascii=False) not in common.WEB_TOOLS_JSON:
                    errors.append(f"{key}/{row_id}: {name} 정의가 서버와 다름")
            for msg in msgs:
                if msg.get("role") != "assistant":
                    continue
                content = msg.get("content") or ""
                if (f := common.check_text(content)):
                    errors.append(f"{key}/{row_id}: {f} in {content[:30]!r}")
                if msg.get("tool_calls"):
                    names = {tc["function"]["name"] for tc in msg["tool_calls"]}
                    if names & TARGET:
                        if not content.strip():
                            errors.append(f"{key}/{row_id}: 웹 도구 앞 한마디 없음")
                        elif (f := common.check_say(content)):
                            errors.append(f"{key}/{row_id}: 한마디 결함 {f}: {content!r}")
    return errors


def main():
    all_ids = {}
    failed = False
    for persona in common.PERSONAS:
        errs = validate(persona)
        all_ids[persona] = {k: set(common.load(persona, k)["id"]) for k in ("tools_train", "tools_eval")}
        print(f"[{persona}] {'OK' if not errs else f'{len(errs)}건 실패'}")
        for e in errs[:30]:
            print("   ", e)
        failed |= bool(errs)
    if all_ids["lucia"] != all_ids["hiyori"]:
        print("id 집합이 페르소나 간에 다르다")
        failed = True
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 실행**

Run: `venv/Scripts/python -m devtools.dataset.validate`
Expected: `[lucia] OK`, `[hiyori] OK`, 종료 코드 0. 실패 항목이 있으면 해당 Task(A~C)로 돌아가 고친 뒤 재실행.

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/validate.py
git commit -m "chore(dataset): 푸시 전 불변식 검증기"
```

---

### Task 7: HF 푸시(양쪽)

**Files:**
- Create: `devtools/dataset/push.py`

- [ ] **Step 1: 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/push.py
# validate 통과 후 parquet 3종을 올리고 README의 dataset_info num_examples를 갱신한다.
#    실행: venv/Scripts/python -m devtools.dataset.push --persona lucia --message "..."
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import re
import subprocess
import sys

from huggingface_hub import HfApi, hf_hub_download

from devtools.dataset import common


def _update_readme(persona: str, counts: dict) -> str:
    path = hf_hub_download(common.REPOS[persona], "README.md", repo_type="dataset", local_dir=common.local_dir(persona))
    text = open(path, encoding="utf-8").read()
    # yaml: config_name 블록 안의 split별 num_examples
    def fix(block_name, split, n):
        nonlocal text
        pat = re.compile(rf"(config_name: {block_name}.*?- name: {split}\n(?:.*?\n)*?\s*num_examples: )\d+", re.S)
        text, k = pat.subn(rf"\g<1>{n}", text, count=1)
        assert k == 1, f"README에서 {block_name}/{split} num_examples를 못 찾음"
    fix("default", "train", counts["default_train"])
    fix("tools", "train", counts["tools_train"])
    fix("tools", "eval", counts["tools_eval"])
    open(path, "w", encoding="utf-8").write(text)
    return path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    ap.add_argument("--message", required=True)
    a = ap.parse_args()
    if subprocess.call([sys.executable, "-m", "devtools.dataset.validate"]) != 0:
        sys.exit("validate 실패 — 푸시 중단")
    counts = {k: len(common.load(a.persona, k)) for k in common.FILES}
    readme = _update_readme(a.persona, counts)
    api = HfApi()
    for key, rel in common.FILES.items():
        api.upload_file(path_or_fileobj=str(common.local_dir(a.persona) / rel), path_in_repo=rel,
                        repo_id=common.REPOS[a.persona], repo_type="dataset", commit_message=a.message)
    api.upload_file(path_or_fileobj=readme, path_in_repo="README.md", repo_id=common.REPOS[a.persona],
                    repo_type="dataset", commit_message=a.message + " (README 행 수)")
    print(f"[{a.persona}] 푸시 완료: {counts}")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 푸시 — 사용자 확인 후 실행**

이 단계는 외부 리포지토리를 바꾸는 작업이다. 실행 전에 validate 결과·행 수 변화·D 삭제 목록을 사용자에게 보여주고 진행 여부를 확인한다(사용자가 이미 "데이터셋 수정해도 된다"고 했지만, 삭제 행 목록은 한 번 보여준다).

Run: `venv/Scripts/python -m devtools.dataset.push --persona lucia --message "web-autosearch: [웹 검색] 지시문 전 행, 한마디 711+건, web_chat 300행, default 충돌 N행 삭제 (스펙 2026-09-02)"`
그리고 `--persona hiyori`.
Expected: 두 리포에 커밋 4건씩. HF 웹에서 tools 행 수 5,301/301 확인.

- [ ] **Step 3: README 본문 표 갱신(선택)** — README 본문의 행 수 표(`| \`tools\` | \`train\` / \`eval\` | 5,031 / 271 |`)도 같은 수로 고친다. `_update_readme`는 yaml만 고치므로 본문은 로컬 파일을 열어 수정 후 같은 방식으로 업로드한다.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/push.py
git commit -m "chore(dataset): HF 푸시 스크립트(validate 게이트·README 행 수 갱신)"
```

---

### Task 8: 노트북 6종 패치

**Files:**
- Create: `devtools/dataset/patch_notebooks.py`, `devtools/dataset/README.md`
- Modify(외부): `C:\Users\USERNAME\PycharmProjects\colab_finetune\{Gemma4_Hiyori_unsloth_gguf, Gemma4_Hiyori_unsloth_gguf_local, Gemma4_Lucia_jarvis_unsloth_gguf, Gemma4_Lucia_unsloth_gguf_local, Qwen38_Hiyori_unsloth_gguf, Qwen38_Lucia_jarvis_unsloth_gguf}.ipynb` (+ `backup/*.20260902.*.bak.ipynb`)

- [ ] **Step 1: 구현** — `devtools/dataset/patch_notebooks.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/patch_notebooks.py
# 학습 노트북 6종에 (1) WEB_SEARCH_SYSTEM_ADDENDUM 상수 (2) 증강 분할(자비스형 0.35 + 웹형 0.15)
# (3) tools 행 system 접미 검사 — 를 넣는다(스펙 §5-5). 6종의 해당 셀은 바이트 동일(md5 확인)이라
# 같은 문자열 치환이 전부에 적용된다. 실행 전 backup/<이름>.<YYYYMMDD>.<HHMM>.bak.ipynb 를 남긴다.
#    실행: venv/Scripts/python -m devtools.dataset.patch_notebooks [--dir <노트북 폴더>]
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import json
import shutil
from datetime import datetime
from pathlib import Path

from devtools.dataset import common

NOTEBOOKS = [
    "Gemma4_Hiyori_unsloth_gguf.ipynb", "Gemma4_Hiyori_unsloth_gguf_local.ipynb",
    "Gemma4_Lucia_jarvis_unsloth_gguf.ipynb", "Gemma4_Lucia_unsloth_gguf_local.ipynb",
    "Qwen38_Hiyori_unsloth_gguf.ipynb", "Qwen38_Lucia_jarvis_unsloth_gguf.ipynb",
]
DEFAULT_DIR = Path(r"C:\Users\USERNAME\PycharmProjects\colab_finetune")

OLD_FRACTION = '''TOOLS_AUGMENT_FRACTION = 0.5      # 기존 대화 행 중 이 비율에 도구 목록을 얹는다
                                  # ("도구가 보여도 잡담엔 호출하지 않는다"를 학습)'''
NEW_FRACTION = '''TOOLS_AUGMENT_FRACTION = 0.35     # 자비스형: 기존 대화 행 중 이 비율에 무작위 도구 5~15개 +
                                  # [자비스 모드]+[웹 검색]을 얹는다("도구가 보여도 잡담엔 호출 안 함")
WEB_AUGMENT_FRACTION   = 0.15     # 웹형: web_search·read_webpage 2개 + [웹 검색]만 — 일반 채팅(자비스 OFF)
                                  # 추론 프롬프트와 같은 모양(2026-09-02 자율 웹 검색 스펙 §5-5)'''

WEB_CONST_ANCHOR = '- "취소"·"되돌려"는 직전에 실제로 한 동작을 기준으로 판단하고, 대상이 불분명하면 되묻는다."""\n'
WEB_CONST = WEB_CONST_ANCHOR + '''
# 서버 Core/ai/llm_prompts.py 의 WEB_SEARCH_SYSTEM_ADDENDUM 원문 (한 글자도 바꾸지 말 것, 2026-09-02).
# 일반 채팅(자비스 OFF)에서는 이것만, 자비스 ON에서는 [자비스 모드] 뒤에 붙는다. 데이터셋 tools config의
# system도 같은 규칙으로 재푸시됐다(아래 검사 셀이 확인한다).
WEB_SEARCH_SYSTEM_ADDENDUM = """''' + common.WEB + '"""\n'
# ↑ 상수 원문에는 따옴표·역슬래시가 없으므로 삼중따옴표 리터럴로 그대로 감싸면 된다(main()의 assert가 확인).
WEB_CONST_EXPECTED_TAIL = 'WEB_SEARCH_SYSTEM_ADDENDUM = """' + common.WEB + '"""\n'

OLD_POOL_PRINT = '    print(f"🧰 방해 도구 풀 {len(tool_pool)}개 확보 / 도구 대화 {len(tools_train)}건")\n'
NEW_POOL_PRINT = OLD_POOL_PRINT + '''
    # 웹형 증강용 — 일반 채팅이 싣는 서버 실행 도구 2개(이 순서). 전 행을 훑어 정의를 찾는다.
    _web_defs = {}
    for _row in tools_train:
        for _t in json.loads(_row["tools"]):
            if _t["function"]["name"] in ("web_search", "read_webpage"):
                _web_defs.setdefault(_t["function"]["name"], _t)
        if len(_web_defs) == 2:
            break
    web_pool = [_web_defs[n] for n in ("web_search", "read_webpage") if n in _web_defs]
    if len(web_pool) != 2:
        raise RuntimeError("tools config에서 web_search/read_webpage 정의를 못 찾았습니다 — 리비전을 확인하세요.")

    # train/infer 일치 검사 — tools 행 system은 [자비스 모드]+[웹 검색] 또는 [웹 검색]으로 끝나야 한다.
    _tails = (JARVIS_SYSTEM_ADDENDUM + WEB_SEARCH_SYSTEM_ADDENDUM, WEB_SEARCH_SYSTEM_ADDENDUM)
    for _row in tools_train.select(range(min(300, len(tools_train)))):
        _sys = json.loads(_row["messages"])[0]["content"]
        if not _sys.endswith(_tails):
            raise RuntimeError("tools config의 system 지시문이 노트북 상수와 다릅니다 — "
                               "데이터셋 리비전 또는 JARVIS/WEB 상수를 확인하세요 (2026-09-02 규칙).")
    print("✅ tools config system 지시문 = 노트북 상수 (JARVIS+WEB / WEB)")
'''

OLD_AUGMENT = '''        if tool_pool and _rng.random() < TOOLS_AUGMENT_FRACTION:
            k = _rng.randint(*TOOLS_AUGMENT_RANGE)
            tools = _rng.sample(tool_pool, min(k, len(tool_pool)))
            system = system + JARVIS_SYSTEM_ADDENDUM
'''
NEW_AUGMENT = '''        _r = _rng.random()
        if tool_pool and _r < TOOLS_AUGMENT_FRACTION:
            # 자비스형 — 무작위 도구 + [자비스 모드]+[웹 검색] (자비스 ON 추론 프롬프트 모양)
            k = _rng.randint(*TOOLS_AUGMENT_RANGE)
            tools = _rng.sample(tool_pool, min(k, len(tool_pool)))
            system = system + JARVIS_SYSTEM_ADDENDUM + WEB_SEARCH_SYSTEM_ADDENDUM
        elif tool_pool and _r < TOOLS_AUGMENT_FRACTION + WEB_AUGMENT_FRACTION:
            # 웹형 — 웹 도구 2개 + [웹 검색]만 (일반 채팅 추론 프롬프트 모양): 잡담엔 검색하지 않는다
            tools = list(web_pool)
            system = system + WEB_SEARCH_SYSTEM_ADDENDUM
'''

PATCHES = [(OLD_FRACTION, NEW_FRACTION), (WEB_CONST_ANCHOR, WEB_CONST),
           (OLD_POOL_PRINT, NEW_POOL_PRINT), (OLD_AUGMENT, NEW_AUGMENT)]


def _split_keepends(src: str) -> list:
    return src.splitlines(keepends=True)


def patch_notebook(path: Path, backup_dir: Path) -> int:
    nb = json.loads(path.read_text(encoding="utf-8"))
    applied = 0
    for cell in nb["cells"]:
        if cell["cell_type"] != "code":
            continue
        src = "".join(cell["source"])
        if "WEB_SEARCH_SYSTEM_ADDENDUM" in src:
            return 0                                     # 이미 패치됨(멱등)
        new = src
        for old, rep in PATCHES:
            if old in new:
                new = new.replace(old, rep, 1)
                applied += 1
        if new != src:
            cell["source"] = _split_keepends(new)
    if applied != len(PATCHES):
        raise RuntimeError(f"{path.name}: 치환 {applied}/{len(PATCHES)} — 셀 내용이 예상과 다르다")
    backup_dir.mkdir(exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d.%H%M")
    shutil.copy2(path, backup_dir / f"{path.stem}.{stamp}.bak.ipynb")
    path.write_text(json.dumps(nb, ensure_ascii=False, indent=1), encoding="utf-8")
    return applied


def main():
    assert WEB_CONST.endswith(WEB_CONST_EXPECTED_TAIL), "WEB 상수 리터럴 생성이 어긋났다"
    ap = argparse.ArgumentParser()
    ap.add_argument("--dir", default=str(DEFAULT_DIR))
    a = ap.parse_args()
    root = Path(a.dir)
    for name in NOTEBOOKS:
        n = patch_notebook(root / name, root / "backup")
        print(f"{name}: {'이미 패치됨' if n == 0 else f'치환 {n}건'}")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: WEB 상수 리터럴 생성 확인(드라이런)**

Run: `venv/Scripts/python -c "from devtools.dataset import patch_notebooks as p; print(p.WEB_CONST[-420:])"`
Expected: `WEB_SEARCH_SYSTEM_ADDENDUM = """` 뒤에 빈 줄 2개 + `[웹 검색]` + 4줄 + `"""`. 서버 상수와 눈으로 대조(assert도 main에서 돈다).

- [ ] **Step 3: 패치 실행**

Run: `venv/Scripts/python -m devtools.dataset.patch_notebooks`
Expected: 6줄 모두 `치환 4건`. `backup/`에 6개 `.20260902.*.bak.ipynb` 생성.

- [ ] **Step 4: 패치 결과 검증** — 노트북의 해당 셀을 파이썬으로 컴파일해 문법 오류가 없는지, 상수가 서버와 같은지 확인

Run:
```
venv/Scripts/python - <<'EOF'
import json, ast
from pathlib import Path
from devtools.dataset import common, patch_notebooks as p
for name in p.NOTEBOOKS:
    nb = json.loads((p.DEFAULT_DIR / name).read_text(encoding="utf-8"))
    cell = next("".join(c["source"]) for c in nb["cells"] if c["cell_type"] == "code" and "def build_base_rows" in "".join(c["source"]))
    ast.parse(cell)
    ns = {}
    exec(cell.split("\n\ndef _apply")[0].split("JARVIS_SYSTEM_ADDENDUM = ")[0] + "JARVIS_SYSTEM_ADDENDUM = " + cell.split("JARVIS_SYSTEM_ADDENDUM = ", 1)[1].split("\n\n\ndef _apply")[0], ns)
    assert ns["WEB_SEARCH_SYSTEM_ADDENDUM"] == common.WEB and ns["JARVIS_SYSTEM_ADDENDUM"] == common.JARVIS, name
    print(name, "OK")
EOF
```
Expected: 6줄 `OK`. (exec 구간 자르기가 셀 구조와 안 맞으면 `WEB_SEARCH_SYSTEM_ADDENDUM = """` 뒤 문자열만 정규식으로 뽑아 비교해도 된다.)

- [ ] **Step 5: `devtools/dataset/README.md` 작성**

```markdown
# devtools/dataset — 루시아·히요리 데이터셋 파이프라인

서버 상수(`llm_prompts.WEB_SEARCH_SYSTEM_ADDENDUM`, `jarvis_tools.build_web_tools`)를 import해서 쓰므로
반드시 서버 루트에서 `venv/Scripts/python -m devtools.dataset.<모듈>`로 실행한다. `pandas`·`pyarrow`가 venv에 필요하다.

| 순서 | 명령 | 하는 일 |
|---|---|---|
| A | `step_a_system --persona {lucia,hiyori}` | tools system 끝에 [웹 검색] 추가 |
| B | `step_b_say extract/apply --persona …` | 웹 도구 호출 앞 한마디(authored/say_*.json) |
| C | `step_c_webchat fetch` → `assemble --persona …` | 일반 채팅 검색 행 300건(실제 도구 출력) |
| D | `step_d_conflicts extract/apply --persona …` | default 최신정보 단정 행 삭제 |
| V | `validate` | 푸시 전 불변식 |
| P | `push --persona … --message "…"` | HF 업로드 + README 행 수 |
| N | `patch_notebooks` | 노트북 6종 상수·증강·검사 셀 |

작업 폴더 `work/`(gitignore)에 원본 백업이 남는다. 되돌리려면 `work/<persona>/backup/*.parquet`를 올린다.
스펙: `docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md` §5.
```

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/devtools/dataset/patch_notebooks.py OpenMascotAI_Server/devtools/dataset/README.md
git commit -m "chore(dataset): 노트북 6종 패치 스크립트 — WEB 상수·증강 분할(0.35/0.15)·system 검사 셀"
```

노트북 자체는 별도 저장소(`PycharmProjects/colab_finetune`)에 있다 — 그쪽이 git이면 거기서도 커밋한다(`git -C C:\Users\USERNAME\PycharmProjects\colab_finetune status`로 확인).

---

### Task 9: 마무리 — 스펙 부록·메모리

- [ ] **Step 1: 스펙 부록 추가** — `docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md` 끝에 `## 부록 A. 데이터셋 변경 기록(2026-09-02)`: 각 리포 HF 커밋 해시, 행 수 변화(tools 5,031→5,301 / 271→301, default 삭제 수), 한마디 건수, 검증 통과 출력, D 삭제 목록.

- [ ] **Step 2: 전체 테스트**

Run: `venv/Scripts/python -m pytest -q`
Expected: 실패 0

- [ ] **Step 3: 커밋**

```bash
git add docs/superpowers/specs/2026-09-02-llm-autonomous-web-search-design.md
git commit -m "docs(spec): 자율 웹 검색 데이터셋 변경 기록 부록"
```

- [ ] **Step 4: 사용자에게 넘길 것** — 재학습은 코랩에서 사용자가 실행한다(Qwen38·Gemma4 노트북 모두 갱신됨). 학습 후 계획 1/2 Task 6의 배터리를 `--mode chat`(루시아·히요리)과 `--mode jarvis --use-lora`로 돌려 스펙 §7 합격선을 판정한다. 통과하면 라우터 삭제 커밋(스펙 §8)을 별도 계획으로 진행한다.

---

## 자기 검토 결과

- 스펙 §5-1(A) → Task 2. §5-2(B) → Task 3. §5-3(C, 실제 도구 출력·부정 구성·eval 10%) → Task 4. §5-4(D) → Task 5. §5-5(노트북 상수·증강 0.35/0.15·검사 셀·백업) → Task 8. §4-2(스크립트가 서버 상수 import) → Task 1 `common.py`. 판정 기준(한마디 단정 금지·도구 출력 밖 사실 금지) → `check_say` + Task 4 Step 7 지침. 푸시 전 게이트 → Task 6·7.
- 이름 일치: `common.WEB/JARVIS/WEB_TOOLS_JSON/new_system/system_is_valid/check_say/check_text/duplicate_ratio/server_user_content/tool_names_json`, `step_c_webchat.assemble(seed, authored, persona=, idx=)`, 파일명 `say_<persona>.json`, `webchat_seeds.json`, `webchat_work.json`, `webchat_<persona>.json`, `default_conflicts_<persona>.json` — 정의와 사용이 일치.
- validate의 기대 행 수(5,301/301, wc- 270/30)는 C의 시드 300건·`EVAL_EVERY=10`과 일치. D는 default만 줄이므로 tools 수에 영향 없음.
- `patch_notebooks.WEB_CONST`의 리터럴 생성은 Step 2 드라이런과 `main()`의 assert로 이중 확인한다. 어긋나면 Step 2에 적힌 단순형으로 교체.
