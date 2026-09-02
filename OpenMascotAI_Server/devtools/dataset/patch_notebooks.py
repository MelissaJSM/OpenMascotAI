# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/patch_notebooks.py
# 학습 노트북 6종에 (1) WEB_SEARCH_SYSTEM_ADDENDUM 상수 (2) 증강 분할(자비스형 0.35 + 웹형 0.15)
# (3) 웹 도구 풀 + tools 행 system 접미 검사 — 를 넣는다(스펙 §5-5).
#
# 6종의 대상 셀은 Gemma4 4종 / Qwen38 2종으로 두 변종이지만, 아래 5개 앵커 구간은 전부 바이트 동일이라
# 같은 문자열 치환이 여섯 노트북 모두에 적용된다(앵커별 출현 횟수 1회를 매번 확인한다).
# 실행 전 backup/<이름>.<YYYYMMDD>.<HHMM>.bak.ipynb 를 남기며, 치환이 하나라도 어긋나면 아무 것도 쓰지 않는다.
#
#   실행: venv/Scripts/python -m devtools.dataset.patch_notebooks [--dir <노트북 폴더>] [--dry-run]
#   검증: venv/Scripts/python -m devtools.dataset.patch_notebooks verify [--dir <노트북 폴더>]
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import ast
import json
import re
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
CELL_MARKER = "def build_base_rows"
GUARD = "WEB_SEARCH_SYSTEM_ADDENDUM"          # 이 이름이 이미 있으면 패치된 노트북(멱등)

# ── P1. 증강 비율 분할 ─────────────────────────────────────────────────────────
OLD_FRACTION = '''TOOLS_AUGMENT_FRACTION = 0.5      # 기존 대화 행 중 이 비율에 도구 목록을 얹는다
                                  # ("도구가 보여도 잡담엔 호출하지 않는다"를 학습)'''
NEW_FRACTION = '''TOOLS_AUGMENT_FRACTION = 0.35     # 자비스형: 기존 대화 행 중 이 비율에 무작위 도구 5~15개 +
                                  # [자비스 모드]+[웹 검색]을 얹는다("도구가 보여도 잡담엔 호출 안 함")
WEB_AUGMENT_FRACTION   = 0.15     # 웹형: web_search·read_webpage 2개 + [웹 검색]만 — 일반 채팅(자비스 OFF)
                                  # 추론 프롬프트와 같은 모양(2026-09-02 자율 웹 검색 스펙 §5-5)'''

# ── P2. WEB 상수 삽입(JARVIS 상수 바로 뒤) ─────────────────────────────────────
WEB_CONST_ANCHOR = '- "취소"·"되돌려"는 직전에 실제로 한 동작을 기준으로 판단하고, 대상이 불분명하면 되묻는다."""\n'
# 상수 원문에는 따옴표·역슬래시가 없으므로 삼중따옴표로 그대로 감싸면 된다(main()/verify의 assert가 확인).
WEB_CONST_LITERAL = 'WEB_SEARCH_SYSTEM_ADDENDUM = """' + common.WEB + '"""\n'
WEB_CONST = WEB_CONST_ANCHOR + '''
# 서버 Core/ai/llm_prompts.py 의 WEB_SEARCH_SYSTEM_ADDENDUM 원문 (한 글자도 바꾸지 말 것, 2026-09-02).
# 일반 채팅(자비스 OFF)에서는 이것만, 자비스 ON에서는 [자비스 모드] 뒤에 붙는다. 데이터셋 tools config의
# system도 같은 규칙으로 재푸시됐다(아래 검사 셀이 확인한다).
''' + WEB_CONST_LITERAL

# ── P3. 웹 도구 풀 + train/infer 일치 검사 ─────────────────────────────────────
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

# ── P4. 증강 분기(자비스형 / 웹형) ─────────────────────────────────────────────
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

# ── P5. web_pool 초기화(USE_TOOLS_DATA=False 여도 build_base_rows가 이름을 찾도록) ──
OLD_POOL_INIT = 'tool_pool = []\n'
NEW_POOL_INIT = 'tool_pool = []\nweb_pool = []\n'

PATCHES = [
    ("P1 증강 비율", OLD_FRACTION, NEW_FRACTION),
    ("P2 WEB 상수", WEB_CONST_ANCHOR, WEB_CONST),
    ("P3 웹 풀·검사", OLD_POOL_PRINT, NEW_POOL_PRINT),
    ("P4 증강 분기", OLD_AUGMENT, NEW_AUGMENT),
    ("P5 web_pool 초기화", OLD_POOL_INIT, NEW_POOL_INIT),
]

_RE_JARVIS = re.compile(r'^JARVIS_SYSTEM_ADDENDUM = """(.*?)"""', re.S | re.M)
_RE_WEB = re.compile(r'^WEB_SEARCH_SYSTEM_ADDENDUM = """(.*?)"""', re.S | re.M)


# ── 노트북 입출력(줄바꿈·들여쓰기·끝 개행을 원본 그대로 유지) ────────────────────
def _read_nb(path: Path) -> tuple:
    raw = path.read_bytes()
    text = raw.decode("utf-8")
    crlf = "\r\n" in text
    if crlf:
        text = text.replace("\r\n", "\n")
    return json.loads(text), crlf, text.endswith("\n")


def _write_nb(path: Path, nb: dict, crlf: bool, trailing_nl: bool) -> None:
    text = json.dumps(nb, ensure_ascii=False, indent=1)
    if trailing_nl:
        text += "\n"
    if crlf:
        text = text.replace("\n", "\r\n")     # 구조적 줄바꿈만 — 문자열 안의 \n은 이미 이스케이프돼 있다
    path.write_bytes(text.encode("utf-8"))


def _target_cell(nb: dict) -> dict:
    hits = [c for c in nb["cells"]
            if c.get("cell_type") == "code" and CELL_MARKER in "".join(c["source"])]
    if len(hits) != 1:
        raise RuntimeError(f"'{CELL_MARKER}' 코드 셀이 {len(hits)}개 — 1개여야 합니다")
    return hits[0]


def plan_patches(src: str) -> tuple:
    """(적용한 패치 이름 목록, 치환된 소스). 앵커가 정확히 1회가 아니면 예외."""
    out, cur = [], src
    for name, old, new in PATCHES:
        n = cur.count(old)
        if n != 1:
            raise RuntimeError(f"{name}: 앵커 출현 {n}회 (1회여야 함) — 셀 내용이 예상과 다릅니다")
        cur = cur.replace(old, new, 1)
        out.append(name)
    return out, cur


def patch_notebook(path: Path, backup_dir: Path, *, dry_run: bool = False) -> tuple:
    """(적용 건수, 메시지). 이미 패치됐으면 (0, '이미 패치됨')."""
    nb, crlf, trailing_nl = _read_nb(path)
    cell = _target_cell(nb)
    src = "".join(cell["source"])
    if GUARD in src:
        return 0, "이미 패치됨"

    names, new_src = plan_patches(src)
    ast.parse(new_src)                                    # 문법이 깨졌으면 여기서 멈춘다
    m = _RE_WEB.search(new_src)
    if m is None or ast.literal_eval('"""' + m.group(1) + '"""') != common.WEB:
        raise RuntimeError(f"{path.name}: 삽입된 WEB 상수가 서버 상수와 다릅니다")
    if dry_run:
        return len(names), "치환 예정 " + ", ".join(names)

    cell["source"] = new_src.splitlines(keepends=True)
    backup_dir.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d.%H%M")
    shutil.copy2(path, backup_dir / f"{path.stem}.{stamp}.bak.ipynb")
    _write_nb(path, nb, crlf, trailing_nl)
    return len(names), f"치환 {len(names)}건"


def verify_notebook(path: Path) -> str:
    nb, _, _ = _read_nb(path)
    src = "".join(_target_cell(nb)["source"])
    ast.parse(src)
    for label, rx, expect in (("JARVIS", _RE_JARVIS, common.JARVIS), ("WEB", _RE_WEB, common.WEB)):
        m = rx.search(src)
        if m is None:
            raise RuntimeError(f"{path.name}: {label}_SYSTEM_ADDENDUM 리터럴을 못 찾았습니다")
        if ast.literal_eval('"""' + m.group(1) + '"""') != expect:
            raise RuntimeError(f"{path.name}: {label} 상수가 서버 상수와 다릅니다")
    for needed in ("TOOLS_AUGMENT_FRACTION = 0.35", "WEB_AUGMENT_FRACTION   = 0.15",
                   "web_pool = []", "web_pool = [_web_defs[n]", "tools = list(web_pool)",
                   "elif tool_pool and _r < TOOLS_AUGMENT_FRACTION + WEB_AUGMENT_FRACTION:"):
        if needed not in src:
            raise RuntimeError(f"{path.name}: 기대 코드 누락 — {needed!r}")
    if path.name.startswith("Gemma4_") and GEMMA_SPLIT_GUARD not in src:
        raise RuntimeError(f"{path.name}: Gemma 한마디/tool_calls 분리 패치가 없습니다 (gemma-split 실행 필요)")
    return "OK (문법·JARVIS·WEB 상수·증강 분할·웹 풀" + ("·gemma-split)" if path.name.startswith("Gemma4_") else ")")


# ── Gemma4 전용 2차 패치: 한마디(content)와 tool_calls 분리 ─────────────────────────────
# 실측(2026-09-02, unsloth/gemma-4-31B-it-qat-q4_0-unquantized 챗 템플릿): assistant 메시지에
# content와 tool_calls가 함께 있으면 "<|tool_call>…<tool_call|><|tool_response>…<tool_response|>content"
# 순으로 렌더돼 실행 전 한마디가 도구 응답 **뒤**에 붙는다. 같은 model 턴 안에서 연속 assistant
# 메시지는 헤더 없이 이어지므로, 한마디를 별도 assistant 메시지로 앞에 떼면
# "한마디<|tool_call>…" 순서(= 추론 시 모델 출력 순서)가 된다. Qwen3.8 ChatML은 content → <tool_call>
# 순으로 이미 올바르게 렌더하므로 적용하지 않는다.
GEMMA_NOTEBOOKS = [n for n in NOTEBOOKS if n.startswith("Gemma4_")]
GEMMA_SPLIT_GUARD = "Gemma4 템플릿은 content+tool_calls"
GEMMA_SPLIT_OLD = """                    for tc in m["tool_calls"]]
            conv.append(m)
"""
GEMMA_SPLIT_NEW = """                    for tc in m["tool_calls"]]
                # Gemma4 템플릿은 content+tool_calls 메시지를 "tool_call → content" 순으로 렌더해
                # 실행 전 한마디가 도구 응답 뒤에 붙는다(2026-09-02 실측). 한마디를 별도 assistant
                # 메시지로 앞에 떼어 놓으면 같은 model 턴 안에서 "한마디<|tool_call>…"로 이어진다 —
                # 추론 시 모델이 내는 순서(content → tool_call)와 같다. (Qwen ChatML은 분리 불필요)
                if (m.get("content") or "").strip():
                    conv.append({"role": "assistant", "content": m["content"]})
                    m["content"] = ""
            conv.append(m)
"""


def patch_gemma_split(path: Path, backup_dir: Path, *, dry_run: bool = False) -> str:
    nb, crlf, trailing_nl = _read_nb(path)
    cell = _target_cell(nb)
    src = "".join(cell["source"])
    if GEMMA_SPLIT_GUARD in src:
        return "이미 패치됨(gemma-split)"
    if src.count(GEMMA_SPLIT_OLD) != 1:
        raise RuntimeError(f"{path.name}: build_tools_rows 앵커가 {src.count(GEMMA_SPLIT_OLD)}회 — 예상과 다르다")
    new_src = src.replace(GEMMA_SPLIT_OLD, GEMMA_SPLIT_NEW, 1)
    ast.parse(new_src)
    if dry_run:
        return "치환 예정 gemma-split"
    cell["source"] = new_src.splitlines(keepends=True)
    backup_dir.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d.%H%M")
    shutil.copy2(path, backup_dir / f"{path.stem}.{stamp}.bak.ipynb")
    _write_nb(path, nb, crlf, trailing_nl)
    return "치환 1건 gemma-split"


def main() -> None:
    assert WEB_CONST.endswith(WEB_CONST_LITERAL), "WEB 상수 리터럴 생성이 어긋났다"
    assert ast.literal_eval(WEB_CONST_LITERAL.split(" = ", 1)[1].strip()) == common.WEB, \
        "WEB 상수 리터럴이 서버 상수와 다르다"

    ap = argparse.ArgumentParser(description="학습 노트북 6종에 웹 검색 증강 패치를 적용한다(스펙 §5-5)")
    ap.add_argument("command", nargs="?", default="patch", choices=("patch", "verify", "gemma-split"))
    ap.add_argument("--dir", default=str(DEFAULT_DIR), help="노트북 폴더")
    ap.add_argument("--dry-run", action="store_true", help="적용 대상만 보고하고 파일은 쓰지 않는다")
    a = ap.parse_args()
    root = Path(a.dir)

    if a.command == "verify":
        for name in NOTEBOOKS:
            print(f"{name}: {verify_notebook(root / name)}")
        return
    if a.command == "gemma-split":
        if a.dry_run:
            print("[dry-run] 파일을 쓰지 않습니다.")
        for name in GEMMA_NOTEBOOKS:
            print(f"{name}: {patch_gemma_split(root / name, root / 'backup', dry_run=a.dry_run)}")
        return

    if a.dry_run:
        print("[dry-run] 파일을 쓰지 않습니다.")
    for name in NOTEBOOKS:
        n, msg = patch_notebook(root / name, root / "backup", dry_run=a.dry_run)
        print(f"{name}: {msg}")


if __name__ == "__main__":
    main()
