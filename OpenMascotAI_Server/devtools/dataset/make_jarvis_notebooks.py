# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/make_jarvis_notebooks.py
# 루시아 자비스 노트북 2종(Qwen38·Gemma4)에서 자비스 전용(페르소나 없음) 학습 노트북을 만든다.
#   - 데이터셋 → MelissaJ/OpenMascotAI_Jarvis (tools config만; default config 없음 → 대화 데이터 경로 비활성화)
#   - 페르소나 상수 → step_j_jarvis_only.NEUTRAL_PERSONA (자리표시자 {{PERSONA}} 치환값)
#   - 어댑터 이름 → jarvis_qwen38_27b_gguf / jarvis_gemma4_31B_qat_gguf
# 치환은 앵커 문자열 정확히 1회 일치를 확인하며, 하나라도 어긋나면 아무 파일도 쓰지 않는다.
#   실행: venv/Scripts/python -m devtools.dataset.make_jarvis_notebooks [--dir <노트북 폴더>] [--dry-run]
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import ast
import json
import re
from pathlib import Path

from devtools.dataset.step_j_jarvis_only import NEUTRAL_PERSONA, REPO

DEFAULT_DIR = Path(r"C:\Users\USERNAME\PycharmProjects\colab_finetune")
TARGETS = {
    "Qwen38_Lucia_jarvis_unsloth_gguf.ipynb": ("Qwen38_Jarvis_unsloth_gguf.ipynb", "lucia_qwen38_27b_gguf", "jarvis_qwen38_27b_gguf",
                                              "### Project Lucia — Qwen3.8 27B 파인튜닝 (Colab 전용)",
                                              "### OpenMascotAI Jarvis — Qwen3.8 27B 자비스 전용 LoRA 파인튜닝 (Colab 전용)"),
    "Gemma4_Lucia_jarvis_unsloth_gguf.ipynb": ("Gemma4_Jarvis_unsloth_gguf.ipynb", "lucia_gemma4_31B_qat_gguf", "jarvis_gemma4_31B_qat_gguf",
                                              "### Project Lucia — Gemma 4 파인튜닝 (Colab 전용)",
                                              "### OpenMascotAI Jarvis — Gemma 4 31B 자비스 전용 LoRA 파인튜닝 (Colab 전용)"),
}
INTRO_NOTE = """
> **자비스 전용 노트북.** 캐릭터 페르소나 없이 **도구 호출(자비스 모드) 행동만** 가르치는 LoRA를 만듭니다.
> 데이터셋 `MelissaJ/OpenMascotAI_Jarvis`는 `tools` config 하나뿐이며(대화 데이터 없음), system 프롬프트의
> `{{PERSONA}}` 자리에는 아래 [3]의 **중립 비서 프롬프트**가 들어갑니다. 자기 캐릭터로 바꾸고 싶으면 그 상수만
> 고치면 됩니다(답변 문체는 데이터가 중립 존댓말이라 캐릭터 말투까지 배우지는 않습니다 — 말투는 페르소나 LoRA의 몫).
> 결과 `*.lora.gguf`는 순정 베이스 GGUF에 `--lora-scaled <파일>:8.0` 으로 얹어 씁니다.
"""

PERSONA_BLOCK_RE = re.compile(r"# ==========================================\n# \[3\] 캐릭터 페르소나 설정.*\Z", re.S)
PERSONA_BLOCK_NEW = '''# ==========================================
# [3] 시스템 프롬프트 (중립 비서 — 페르소나 없음)
# ==========================================
# 데이터셋 tools config의 system 맨 앞 `{{PERSONA}}` 자리표시자에 들어갈 문장입니다.
# 서버 devtools/dataset/step_j_jarvis_only.py 의 NEUTRAL_PERSONA 와 같은 문장(데이터 생성에도 이 프롬프트를 썼습니다).
# 자기 캐릭터로 바꾸려면 이 두 상수만 고치세요. detail(학습) / summary(학습 후 추론 확인) 둘 다 같은 문장을 씁니다.
characterConcept_detail = """__NEUTRAL__"""

characterConcept_summary = characterConcept_detail
'''

# cell 11 — 대화(default) 데이터 경로 비활성화(앵커 → 치환)
CELL11_REPLACEMENTS = [
    ('print(f"📂 HuggingFace 데이터셋 로드: {DATASET_NAME}")\ndataset = load_dataset(DATASET_NAME, split = "train")',
     'USE_BASE_DATA = False   # 자비스 전용 데이터셋에는 대화(default) config가 없다 — tools config만 학습한다\n'
     'dataset = None\nprint(f"📂 자비스 전용 데이터셋: {DATASET_NAME} (tools config만, 대화 데이터 없음)")'),
    ('base_dataset = base_dataset.map(build_base_rows, batched = True,\n'
     '                                remove_columns = base_dataset.column_names)\n'
     'print(f"✅ 대화 데이터 가공 완료: {len(base_dataset)}건")',
     'if base_dataset is not None:\n'
     '    base_dataset = base_dataset.map(build_base_rows, batched = True,\n'
     '                                    remove_columns = base_dataset.column_names)\n'
     '    print(f"✅ 대화 데이터 가공 완료: {len(base_dataset)}건")'),
    ('base_dataset = drop_too_long(base_dataset, "대화")',
     'if base_dataset is not None:\n    base_dataset = drop_too_long(base_dataset, "대화")'),
    ('print("\\n첫 번째 데이터 예시(일부):")', 'print("\\n첫 번째 도구 데이터 예시(일부):")'),
    ('print(base_dataset[0]["text"][:1200])', 'print(tools_train_ds[0]["text"][:1200])'),
    ('if len(base_dataset) >= 50:', 'if base_dataset is not None and len(base_dataset) >= 50:'),
    ('    print(f"⚠️ 데이터가 적어({len(base_dataset)}건) eval 분할을 건너뜁니다. 전량 학습합니다.")',
     '    print("ℹ️ 대화 데이터 없음 — tools config만 학습합니다." if base_dataset is None\n'
     '          else f"⚠️ 데이터가 적어({len(base_dataset)}건) eval 분할을 건너뜁니다. 전량 학습합니다.")'),
    ('    train_dataset = concatenate_datasets([train_dataset, tools_train_ds]).shuffle(seed = 3407)\n'
     '    if eval_dataset is not None and tools_eval_ds is not None:\n'
     '        eval_dataset = concatenate_datasets([eval_dataset, tools_eval_ds])',
     '    train_dataset = concatenate_datasets([d for d in (train_dataset, tools_train_ds) if d is not None]).shuffle(seed = 3407)\n'
     '    if tools_eval_ds is not None:\n'
     '        eval_dataset = concatenate_datasets([d for d in (eval_dataset, tools_eval_ds) if d is not None])'),
]
CELL11_MUST_NOT_FAIL_SILENTLY = (
    'print("⚠️ 도구 호출 학습 없이 **대화 데이터만으로** 계속합니다. "',
    'raise RuntimeError("자비스 전용 노트북은 tools config 없이는 학습할 수 없습니다 — 데이터셋을 확인하세요.")\n'
    '        print("도구 호출 학습 없이 계속하지 않습니다. "',
)


def _replace_once(text: str, old: str, new: str, where: str) -> str:
    n = text.count(old)
    if n != 1:
        raise RuntimeError(f"{where}: 앵커가 {n}회 일치 (1회여야 함): {old[:60]!r}")
    return text.replace(old, new)


def convert(nb: dict, src_name: str) -> dict:
    out_name, old_lora, new_lora, old_title, new_title = TARGETS[src_name]
    cells = nb["cells"]
    # cell 0 — 제목 + 안내
    c0 = "".join(cells[0]["source"])
    c0 = _replace_once(c0, old_title, new_title + "\n" + INTRO_NOTE, f"{src_name} cell0")
    cells[0]["source"] = c0.splitlines(keepends=True)
    # cell 3 — 어댑터 이름·데이터셋·페르소나 블록
    c3 = "".join(cells[3]["source"])
    c3 = _replace_once(c3, f'LORA_ADAPTER_NAME = "{old_lora}"', f'LORA_ADAPTER_NAME = "{new_lora}"', f"{src_name} cell3")
    c3 = _replace_once(c3, 'DATASET_NAME = "MelissaJ/ProjectLucia_Hera"', f'DATASET_NAME = "{REPO}"', f"{src_name} cell3")
    if not PERSONA_BLOCK_RE.search(c3):
        raise RuntimeError(f"{src_name} cell3: 페르소나 블록을 찾지 못함")
    c3 = PERSONA_BLOCK_RE.sub(lambda _: PERSONA_BLOCK_NEW.replace("__NEUTRAL__", NEUTRAL_PERSONA), c3)
    cells[3]["source"] = c3.splitlines(keepends=True)
    # cell 11 — 대화 데이터 경로 비활성화
    c11 = "".join(cells[11]["source"])
    for old, new in CELL11_REPLACEMENTS:
        c11 = _replace_once(c11, old, new, f"{src_name} cell11")
    c11 = _replace_once(c11, *CELL11_MUST_NOT_FAIL_SILENTLY, f"{src_name} cell11")
    cells[11]["source"] = c11.splitlines(keepends=True)
    return nb


def _check_code_cells(nb: dict, name: str):
    for i, c in enumerate(nb["cells"]):
        if c["cell_type"] != "code":
            continue
        src = "".join(c["source"])
        src = "\n".join(l for l in src.splitlines() if not l.lstrip().startswith(("!", "%")))
        try:
            ast.parse(src)
        except SyntaxError as e:
            raise RuntimeError(f"{name} 셀 {i} 구문 오류: {e}") from e
        leftovers = re.findall(r"루시아|Lucia|멜리사|ProjectLucia", src)
        if leftovers:
            print(f"  ℹ️ {name} 셀 {i}에 남은 표식 {sorted(set(leftovers))} — 확인 요망")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dir", type=Path, default=DEFAULT_DIR)
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    results = []
    for src_name in TARGETS:
        raw = (a.dir / src_name).read_text(encoding="utf-8")
        nb = convert(json.loads(raw), src_name)
        _check_code_cells(nb, TARGETS[src_name][0])
        results.append((a.dir / TARGETS[src_name][0], json.dumps(nb, ensure_ascii=False, indent=1) + "\n"))
    if a.dry_run:
        print("dry-run —", [str(p) for p, _ in results])
        return
    for path, text in results:
        path.write_text(text, encoding="utf-8")
        print("wrote", path)


if __name__ == "__main__":
    main()
