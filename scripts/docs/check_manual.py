# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/check_manual.py
# 사용설명서(docs/manual) 검사 — 목차·이미지 경로·문서 링크·이모지·표 열 수·루트 페이지의 .gitbook.yaml redirects.
#
# 왜 필요한가: 깃북은 SUMMARY가 없는 파일을 가리키면 동기화가 깨지고, 앱 가이드 파서는
# 이모지를 지우고 표 폭을 내용 길이로 나눈다. 루트 페이지(faq.md 등)는 깃북이 짧은 주소(/faq)를 만들어 주지 않아
# .gitbook.yaml redirects가 있어야 README·관리 패널 링크가 산다. 사람 눈으로 매번 확인할 수 없으니 기계가 본다.
#
#   python scripts/docs/check_manual.py docs/manual/ko
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import re
import sys
from pathlib import Path

# 목차 항목: * [제목](경로)
_SUMMARY_LINK = re.compile(r"^\s*[*-]\s+\[[^\]]*\]\(([^)]+)\)", re.MULTILINE)
# 이미지: ![대체텍스트](경로)
_IMAGE_REF = re.compile(r"!\[[^\]]*\]\(([^)\s]+)")
# 본문 링크: [글자](경로) — 앞에 !가 붙은 이미지는 제외한다
_MD_LINK = re.compile(r"(?<!!)\[[^\]]*\]\(([^)\s]+)\)")
# 이모지 — 앱 UI 폰트에 글리프가 없는 구간(GuideMarkdown.EmojiRx와 같은 범위)
_EMOJI = re.compile("[\U0001F000-\U0001FAFF☀-➿⬀-⯿]")
# 표 구분행 — 파이프·하이픈·콜론·공백만. 본문의 하이픈 든 칸과 구분하려고 fullmatch로 쓴다.
_TABLE_SEPARATOR = re.compile(r"\|[\s:|-]+\|")
_EXTERNAL = ("http://", "https://", "mailto:")
# .gitbook.yaml redirects 묶음의 한 줄: `  옛/주소: 파일.md` (주석 줄 제외)
_REDIRECT_LINE = re.compile(r"^[ \t]+([^\s#:][^:\n]*?)[ \t]*:[ \t]*(\S+\.md)[ \t]*$", re.MULTILINE)


def summary_links(text: str) -> list:
    """SUMMARY.md가 가리키는 저장소 내부 경로. 외부 URL은 제외."""
    return [u for u in _SUMMARY_LINK.findall(text) if not u.startswith(_EXTERNAL)]


def image_refs(text: str) -> list:
    """본문이 참조하는 이미지 경로(외부 URL 제외)."""
    return [u for u in _IMAGE_REF.findall(text) if not u.startswith(_EXTERNAL)]


def page_links(text: str) -> list:
    """본문이 가리키는 저장소 내부 문서 경로. 외부 URL과 이미지는 제외하고 앵커(#...)는 뗀다."""
    out = []
    for url in _MD_LINK.findall(text):
        if url.startswith(_EXTERNAL) or url.startswith("#"):
            continue
        out.append(url.split("#", 1)[0])
    return [u for u in out if u]


def find_emoji(text: str) -> list:
    """앱 파서가 지워 버리는 이모지 목록. 없으면 빈 목록."""
    return _EMOJI.findall(text)


def wide_table_lines(text: str, max_columns: int = 3) -> list:
    """열이 max_columns를 넘는 표의 머리행 줄 번호(1부터).

    표는 구분행(`|---|---|`)으로 찾는다. 본문에 하이픈이 든 칸(`| 가-나 | 다 |`)을 구분행으로
    잘못 보지 않도록, 파이프·하이픈·콜론·공백만으로 이루어진 줄만 구분행으로 인정한다.
    머리행은 구분행 바로 위 줄이다 — 0-기반 i의 바로 위는 i-1이고, 그 1-기반 번호가 i다.
    """
    lines = text.splitlines()
    offenders = []
    for i, line in enumerate(lines):
        stripped = line.strip()
        if i < 1 or not _TABLE_SEPARATOR.fullmatch(stripped):
            continue
        columns = len([c for c in stripped.strip("|").split("|") if c.strip()])
        if columns > max_columns:
            offenders.append(i)
    return offenders


def gitbook_redirects(text: str) -> dict:
    """.gitbook.yaml의 redirects 묶음(옛 주소 → 파일 경로). 묶음이 없으면 빈 dict.
    PyYAML 없이 `redirects:` 아래 들여쓴 `키: 값.md` 줄만 읽는다(이 파일의 다른 묶음은 보지 않는다)."""
    m = re.search(r"^redirects:[ \t]*$([\s\S]*?)(?=^\S|\Z)", text, re.MULTILINE)
    if not m:
        return {}
    return {k.strip(): v for k, v in _REDIRECT_LINE.findall(m.group(1))}


def root_pages_without_redirect(summary_text: str, yaml_text: str) -> list:
    """목차의 루트 페이지(폴더 없는 *.md, README.md 제외) 중 .gitbook.yaml redirects에 `이름: 파일.md`가 없는 것.

    깃북은 폴더 안 페이지(`server/monitoring`)는 파일 경로를 실제 주소(묶음 슬러그 포함)로 알아서 보내지만, 루트 페이지(`faq`)는
    404를 낸다(2026-10-12 실측). README와 관리 패널이 쓰는 짧은 주소(/faq, /firewall)는 redirects가 있어야 산다.
    """
    redirects = gitbook_redirects(yaml_text)
    out = []
    for rel in summary_links(summary_text):
        if "/" in rel or rel == "README.md" or not rel.endswith(".md"):
            continue
        if redirects.get(rel[:-3]) != rel:
            out.append(rel)
    return out


def check_space(root: Path) -> list:
    """한 언어 폴더를 검사하고 문제 목록을 돌려준다. 빈 목록이면 통과."""
    problems = []
    summary = root / "SUMMARY.md"
    if not summary.exists():
        return [f"{summary} 없음"]

    summary_text = summary.read_text(encoding="utf-8")
    listed = summary_links(summary_text)
    for rel in listed:
        if not (root / rel).exists():
            problems.append(f"SUMMARY가 없는 파일을 가리킨다: {rel}")

    gitbook_yaml = root / ".gitbook.yaml"
    if gitbook_yaml.exists():
        for rel in root_pages_without_redirect(summary_text, gitbook_yaml.read_text(encoding="utf-8")):
            problems.append(f".gitbook.yaml redirects에 없는 루트 페이지: {rel} — '{rel[:-3]}: {rel}' 줄이 있어야 /{rel[:-3]} 주소가 산다")

    listed_abs = {(root / rel).resolve() for rel in listed}
    for page in sorted(p for p in root.rglob("*.md") if p.name != "SUMMARY.md"):
        rel_name = page.relative_to(root)
        if page.resolve() not in listed_abs:
            problems.append(f"SUMMARY에 없는 페이지: {rel_name}")

        text = page.read_text(encoding="utf-8")
        for img in image_refs(text):
            if not (page.parent / img).resolve().exists():
                problems.append(f"{rel_name}: 깨진 이미지 {img}")
        for link in page_links(text):
            if not (page.parent / link).resolve().exists():
                problems.append(f"{rel_name}: 깨진 링크 {link}")
        for emo in find_emoji(text):
            problems.append(f"{rel_name}: 이모지 {emo!r} — 앱 가이드에서 사라진다")
        for line_no in wide_table_lines(text):
            problems.append(f"{rel_name}:{line_no} 표 열이 3개를 넘는다")
    return problems


def main() -> int:
    roots = [Path(a) for a in sys.argv[1:]] or [Path("docs/manual/ko")]
    failed = False
    for root in roots:
        problems = check_space(root)
        if problems:
            failed = True
            print(f"[{root}] 문제 {len(problems)}건")
            for p in problems:
                print(f"  - {p}")
        else:
            print(f"[{root}] 통과")
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
