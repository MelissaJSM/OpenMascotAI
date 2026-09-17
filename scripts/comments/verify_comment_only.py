#!/usr/bin/env python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/comments/verify_comment_only.py
# 주석 보강 작업이 코드를 한 글자도 바꾸지 않았는지 검증하는 게이트.
# 기준 커밋(기본 main)과 작업 트리를 파일마다 비교한다 —
#   .py : docstring을 벗긴 AST 덤프가 같아야 한다(주석은 AST에 없다).
#   .cs/.js/.css/.html : 주석을 벗기고 공백을 정규화한 토큰 열이 같아야 한다.
# 새 파일·삭제 파일·.meta 변경도 위반으로 본다(주석 작업은 기존 파일만 만진다).
# EN: Gate that proves a comment-only pass changed no code: compares the working tree against a base
#     commit using docstring-stripped ASTs (Python) or comment-stripped token streams (C#/JS/CSS).
#
# 사용법: python scripts/comments/verify_comment_only.py [--base main] [--paths <경로>...]
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import ast
import os
import re
import subprocess
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DEFAULT_PATHS = (
    "OpenMascotAI_Server/Core",
    "OpenMascotAI_Server/openmascotai.py",
    "OpenMascotAI_Server/Ui/web",
    "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI",
)
CODE_EXTS = (".py", ".cs", ".js", ".css", ".html")


def _git(*args: str) -> str:
    return subprocess.run(["git", *args], cwd=REPO, capture_output=True, text=True, encoding="utf-8",
                          errors="replace").stdout


def _git_show(base: str, rel: str) -> str | None:
    r = subprocess.run(["git", "show", f"{base}:{rel}"], cwd=REPO, capture_output=True)
    if r.returncode != 0:
        return None
    return r.stdout.decode("utf-8-sig", errors="replace")


# ── 파이썬: docstring 제거 AST ────────────────────────────────────────────────
def _strip_docstrings(tree: ast.AST) -> ast.AST:
    for node in ast.walk(tree):
        if isinstance(node, (ast.Module, ast.ClassDef, ast.FunctionDef, ast.AsyncFunctionDef)):
            body = getattr(node, "body", None)
            if body and isinstance(body[0], ast.Expr) and isinstance(getattr(body[0], "value", None), ast.Constant) \
                    and isinstance(body[0].value.value, str):
                node.body = body[1:] or [ast.Pass()]
    return tree


def py_signature(src: str) -> str:
    tree = ast.parse(src)
    return ast.dump(_strip_docstrings(tree), include_attributes=False)


# ── C#/JS/CSS: 주석 제거 후 공백 정규화 ─────────────────────────────────────
def strip_comments_c_like(src: str, lang: str) -> str:
    """문자열·문자 리터럴은 보존하고 // 줄 주석·/* */ 블록 주석만 지운다.
    C#의 @"..."(따옴표 두 개가 이스케이프)·$"..."·JS의 `템플릿`을 구분한다."""
    out = []
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        nxt = src[i + 1] if i + 1 < n else ""
        # 줄 주석
        if c == "/" and nxt == "/":
            j = src.find("\n", i)
            i = n if j < 0 else j
            continue
        # 블록 주석
        if c == "/" and nxt == "*":
            j = src.find("*/", i + 2)
            i = n if j < 0 else j + 2
            out.append(" ")
            continue
        # C# verbatim 문자열 @"..." / $@"..." / @$"..."
        if lang == "cs" and src.startswith(('@"', '$@"', '@$"'), i):
            k = src.find('"', i)
            j = k + 1
            while j < n:
                if src[j] == '"':
                    if j + 1 < n and src[j + 1] == '"':
                        j += 2
                        continue
                    break
                j += 1
            out.append(src[i:j + 1])
            i = j + 1
            continue
        # 일반 문자열 "..." / '...' / JS 템플릿 `...`
        if c in ('"', "'") or (lang == "js" and c == "`"):
            q = c
            j = i + 1
            while j < n:
                if src[j] == "\\":
                    j += 2
                    continue
                if src[j] == q:
                    break
                if q != "`" and src[j] == "\n":
                    break
                j += 1
            out.append(src[i:j + 1])
            i = j + 1
            continue
        # CSS: 문자열은 위에서 처리, 나머지는 그대로
        out.append(c)
        i += 1
    text = "".join(out)
    # 공백 정규화 — 줄바꿈·들여쓰기·연속 공백은 의미 없음
    return re.sub(r"\s+", " ", text).strip()


def signature(rel: str, src: str) -> str:
    ext = os.path.splitext(rel)[1]
    if ext == ".py":
        return py_signature(src)
    if ext == ".cs":
        return strip_comments_c_like(src, "cs")
    if ext == ".js":
        return strip_comments_c_like(src, "js")
    if ext == ".css":
        return strip_comments_c_like(src, "css")
    if ext == ".html":
        # <!-- --> 주석만 지운다. 인라인 <script>는 이 저장소에 없다(모두 js/ 파일).
        return re.sub(r"\s+", " ", re.sub(r"<!--.*?-->", " ", src, flags=re.S)).strip()
    raise ValueError(ext)


def _changed_files(base: str, paths: tuple[str, ...]) -> list[tuple[str, str]]:
    """(상태, 경로) — 기준 대비 작업 트리에서 바뀐 파일(추적·미추적 모두)."""
    out = []
    diff = _git("diff", "--name-status", base, "--", *paths)
    for line in diff.splitlines():
        parts = line.split("\t")
        if len(parts) >= 2:
            out.append((parts[0][0], parts[-1]))
    untracked = _git("ls-files", "--others", "--exclude-standard", "--", *paths)
    for line in untracked.splitlines():
        if line.strip():
            out.append(("?", line.strip()))
    return out


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--base", default="main")
    ap.add_argument("--paths", nargs="*", default=list(DEFAULT_PATHS))
    args = ap.parse_args()

    problems: list[str] = []
    checked = 0
    for status, rel in _changed_files(args.base, tuple(args.paths)):
        ext = os.path.splitext(rel)[1]
        if rel.endswith(".meta"):
            problems.append(f"[meta 변경] {rel}")
            continue
        if ext not in CODE_EXTS:
            problems.append(f"[코드 외 파일 변경 {status}] {rel}")
            continue
        if status in ("A", "?"):
            problems.append(f"[새 파일] {rel}")
            continue
        if status == "D":
            problems.append(f"[삭제] {rel}")
            continue
        before = _git_show(args.base, rel)
        abs_path = os.path.join(REPO, rel)
        if before is None or not os.path.isfile(abs_path):
            problems.append(f"[읽기 실패] {rel}")
            continue
        # newline="" — 줄바꿈을 번역하지 않고 읽어야 CRLF 유무를 비교할 수 있다.
        with open(abs_path, "r", encoding="utf-8-sig", errors="replace", newline="") as f:
            after = f.read()
        # 편집 도구가 줄바꿈 방식을 통째로 바꾸면 diff가 파일 전체로 번진다 — CRLF 유무가 달라지면 위반.
        crlf_before, crlf_after = "\r\n" in before, "\r\n" in after
        if crlf_before != crlf_after:
            problems.append(f"[줄바꿈 방식 변경] {rel} (기준 {'CRLF' if crlf_before else 'LF'} → 작업 트리 {'CRLF' if crlf_after else 'LF'})")
            continue
        try:
            a, b = signature(rel, before), signature(rel, after)
        except SyntaxError as e:
            problems.append(f"[구문 오류] {rel}: {e}")
            continue
        checked += 1
        if a != b:
            # 첫 차이 지점을 짧게 보여준다
            k = next((idx for idx, (x, y) in enumerate(zip(a, b)) if x != y), min(len(a), len(b)))
            problems.append(f"[코드 변경] {rel}\n    before: …{a[max(0, k - 60):k + 60]}…\n    after : …{b[max(0, k - 60):k + 60]}…")

    print(f"검사한 파일: {checked}")
    if problems:
        print("위반:")
        for p in problems:
            print("  " + p)
        return 1
    print("OK — 주석 외 변경 없음")
    return 0


if __name__ == "__main__":
    sys.exit(main())
