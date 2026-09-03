# ──────────────────────────────────────────────────────────────────────────────
# devtools/dataset/push.py
# validate 통과 후 parquet 3종을 올리고 README의 dataset_info num_examples를 갱신한다.
#    실행: venv/Scripts/python -m devtools.dataset.push --persona lucia --message "..." [--dry-run]
#    --skip-validate: validate를 건너뛴다(--dry-run 전용 — 실제 푸시에서는 거부한다)
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import difflib
import re
import subprocess
import sys
from pathlib import Path

from huggingface_hub import HfApi, hf_hub_download

from devtools.dataset import common

# ── README yaml num_examples 갱신 ────────────────────────────────────────────

_CFG_RE = re.compile(r"^(\s*)-\s*config_name:\s*(\S+)\s*$")
_SEC_RE = re.compile(r"^\s*(splits|features):\s*$")
_END_SEC_RE = re.compile(r"^\s*(download_size|dataset_size):")
_NAME_RE = re.compile(r"^\s*-\s*name:\s*(\S+)\s*$")
_NUM_RE = re.compile(r"^(\s*)num_examples:\s*\d+\s*$")


def _apply_num_examples(text: str, target: dict) -> tuple:
    """yaml `dataset_info` 블록을 줄 단위로 훑어 (config_name, split) → num_examples를 갱신한다.

    한 메가 정규식 대신 config_name/splits(features는 무시)/split name/num_examples를
    상태로 추적하는 방식이라 이스케이프·중첩 이슈에 덜 취약하다.
    target: {(config_name, split_name): 새 행 수}. 돌려주는 건 (새 텍스트, 실제로 고친 키 집합).
    """
    config = None
    section = None
    split = None
    done = set()
    out_lines = []

    for line in text.split("\n"):
        m = _CFG_RE.match(line)
        if m:
            config = m.group(2)
            section = None
            split = None
        elif _SEC_RE.match(line):
            section = _SEC_RE.match(line).group(1)
            split = None
        elif _END_SEC_RE.match(line):
            section = None
            split = None
        elif section == "splits":
            m = _NAME_RE.match(line)
            if m:
                split = m.group(1)

        m = _NUM_RE.match(line)
        if m and section == "splits" and (config, split) in target and (config, split) not in done:
            n = target[(config, split)]
            line = f"{m.group(1)}num_examples: {n}"
            done.add((config, split))

        out_lines.append(line)

    return "\n".join(out_lines), done


_DEFAULT_ROW_RE = re.compile(r"(\|\s*`default`\s*\|\s*`train`\s*\|\s*)[\d,]+(\s*\|)")
_TOOLS_ROW_RE = re.compile(r"(\|\s*`tools`\s*\|\s*`train`\s*/\s*`eval`\s*\|\s*)[\d,]+\s*/\s*[\d,]+(\s*\|)")


def _update_body_table(text: str, counts: dict) -> str:
    """README 본문의 행 수 표(예: `| tools | train / eval | 5,031 / 271 |`)를 갱신한다.

    행을 찾지 못하면 경고만 찍고 텍스트를 그대로 둔다(표 형식이 바뀌었을 수 있음 — push를 막지 않는다).
    """
    new_text, n = _DEFAULT_ROW_RE.subn(rf"\g<1>{counts['default_train']:,}\g<2>", text, count=1)
    if n:
        text = new_text
    else:
        print("[경고] README 본문에서 `default`/`train` 표 행을 찾지 못함 — 건너뜀")

    tools_repl = f"{counts['tools_train']:,} / {counts['tools_eval']:,}"
    new_text, n = _TOOLS_ROW_RE.subn(rf"\g<1>{tools_repl}\g<2>", text, count=1)
    if n:
        text = new_text
    else:
        print("[경고] README 본문에서 `tools`/`train`·`eval` 표 행을 찾지 못함 — 건너뜀")

    return text


def _compute_new_readme(text: str, counts: dict) -> str:
    target = {
        ("default", "train"): counts["default_train"],
        ("tools", "train"): counts["tools_train"],
        ("tools", "eval"): counts["tools_eval"],
    }
    new_text, done = _apply_num_examples(text, target)
    missing = set(target) - done
    assert not missing, f"README yaml에서 num_examples를 못 찾음: {missing}"
    return _update_body_table(new_text, counts)


def _update_readme(persona: str, counts: dict) -> str:
    """README.md를 내려받아 num_examples(yaml)와 본문 표를 갱신하고, 갱신된 로컬 경로를 돌려준다."""
    path = hf_hub_download(common.REPOS[persona], "README.md", repo_type="dataset", local_dir=common.local_dir(persona))
    text = Path(path).read_text(encoding="utf-8")
    new_text = _compute_new_readme(text, counts)
    Path(path).write_text(new_text, encoding="utf-8")
    return path


_REVISION_HEADING = "### 개정 이력"


def insert_revision(text: str, note: str) -> str:
    """개정 이력 제목 바로 아래(최신이 위)에 note를 넣는다. 제목이 없으면 끝에 덧붙인다. 이미 들어 있으면 그대로."""
    note = note.strip("\n")
    if note in text:
        return text
    if _REVISION_HEADING in text:
        head, tail = text.split(_REVISION_HEADING, 1)
        return f"{head}{_REVISION_HEADING}\n\n{note}\n\n{tail.lstrip(chr(10))}"
    return text.rstrip("\n") + f"\n\n{_REVISION_HEADING}\n\n{note}\n"


# ── 메인 ──────────────────────────────────────────────────────────────────────

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--persona", choices=common.PERSONAS, required=True)
    ap.add_argument("--message", required=True)
    ap.add_argument("--dry-run", action="store_true", help="검증·README 갱신만 하고 업로드는 하지 않는다")
    ap.add_argument("--skip-validate", action="store_true",
                     help="validate를 건너뛴다 — --dry-run과 함께만 허용")
    ap.add_argument("--readme-append", type=Path, default=None,
                     help="README '### 개정 이력' 제목 바로 아래에 끼워 넣을 마크다운 파일(없으면 끝에 덧붙임)")
    a = ap.parse_args()

    if a.skip_validate and not a.dry_run:
        sys.exit("--skip-validate는 --dry-run과 함께만 쓸 수 있다")

    if a.skip_validate:
        print("[경고] --skip-validate — validate를 건너뛴다(dry-run 전용)")
    elif subprocess.call([sys.executable, "-m", "devtools.dataset.validate"]) != 0:
        sys.exit("validate 실패 — 푸시 중단")

    counts = {k: len(common.load(a.persona, k)) for k in common.FILES}
    print(f"[{a.persona}] 행 수: {counts}")

    before_path = hf_hub_download(common.REPOS[a.persona], "README.md", repo_type="dataset",
                                   local_dir=common.local_dir(a.persona))
    before = Path(before_path).read_text(encoding="utf-8")

    readme_path = _update_readme(a.persona, counts)
    if a.readme_append:
        text = Path(readme_path).read_text(encoding="utf-8")
        text = insert_revision(text, a.readme_append.read_text(encoding="utf-8"))
        Path(readme_path).write_text(text, encoding="utf-8")
    after = Path(readme_path).read_text(encoding="utf-8")

    diff = list(difflib.unified_diff(
        before.splitlines(keepends=True), after.splitlines(keepends=True),
        fromfile="README.md (before)", tofile="README.md (after)",
    ))
    print("".join(diff) if diff else "[README] 변경 없음")

    if a.dry_run:
        print(f"[{a.persona}] dry-run — 업로드하지 않음")
        return

    api = HfApi()
    for key, rel in common.FILES.items():
        api.upload_file(path_or_fileobj=str(common.local_dir(a.persona) / rel), path_in_repo=rel,
                         repo_id=common.REPOS[a.persona], repo_type="dataset", commit_message=a.message)
    api.upload_file(path_or_fileobj=readme_path, path_in_repo="README.md", repo_id=common.REPOS[a.persona],
                     repo_type="dataset", commit_message=a.message + " (README 행 수)")
    print(f"[{a.persona}] 푸시 완료: {counts}")


if __name__ == "__main__":
    main()
