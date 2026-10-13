# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/check_simple_view.py
# 기본 화면(고급 끔) 용어 검사기 — 화면에서 모은 글에 개발 용어(금지어)가 있는지 찾는다.
# 단일 출처는 같은 폴더의 terms.json(용어 사전·금지 규칙·허용 문구). 스펙 2026-10-13 user-centered-ui §5·§7·§8.
# 수집은 각 프로그램 쪽 수집기(관리 패널 playwright, 캐릭터 앱 글 쏟기)가 하고, 이 파일은 대조만 한다.
#
#   python scripts/ui/check_simple_view.py collected.json   # 위반이 있으면 1, 없으면 0, 파일 오류면 2
#   python scripts/ui/check_simple_view.py --self-check      # terms.json만 검사
#
# collected.json = [{"lang": "ko"|"en", "where": "panel/home", "text": "화면에 보이는 글"}, ...]
# EN: Simple-view vocabulary gate. Matches collected on-screen text against the banned rules in terms.json
#     (after blanking allowed phrases such as "캐릭터 말투(LoRA)") and reports where/lang/rule/snippet.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import dataclass
from pathlib import Path

TERMS_PATH = Path(__file__).with_name("terms.json")
LANGS = ("ko", "en")
# 위반 앞뒤로 보여 줄 글자 수 — 어디서 나왔는지 알아볼 만큼만
SNIPPET_RADIUS = 15


@dataclass(frozen=True)
class Rule:
    """금지 규칙 또는 허용 문구 하나 — terms.json의 banned/allow 항목을 컴파일한 것."""
    id: str
    langs: tuple
    regex: re.Pattern
    note: str = ""


@dataclass(frozen=True)
class Terms:
    """terms.json 전체 — glossary는 사람용 표(검사에는 안 씀), banned·allow는 검사 규칙."""
    glossary: tuple
    banned: tuple
    allow: tuple


def validate_terms(raw: dict) -> list:
    """terms.json 내용의 문제 목록(빈 목록이면 정상). 판본·id 중복·언어·플래그·정규식·용어 사전 칸을 본다."""
    problems = []
    if raw.get("version") != 1:
        problems.append("version은 1이어야 합니다")
    seen = set()
    for section in ("banned", "allow"):
        for entry in raw.get(section, []):
            rid = entry.get("id")
            if not rid:
                problems.append(f"{section}: id 없음 — {entry}")
                continue
            if rid in seen:
                problems.append(f"{section}: id 중복 {rid}")
            seen.add(rid)
            langs = entry.get("langs") or []
            if not langs or any(lang not in LANGS for lang in langs):
                problems.append(f"{rid}: langs는 ko·en 중 하나 이상이어야 합니다")
            if set(entry.get("flags", "")) - {"i"}:
                problems.append(f"{rid}: flags는 'i'만 쓸 수 있습니다")
            pattern = entry.get("pattern")
            if not pattern:
                problems.append(f"{rid}: pattern 없음")
                continue
            try:
                re.compile(pattern)
            except re.error as e:
                problems.append(f"{rid}: 정규식 오류 {e}")
    for entry in raw.get("glossary", []):
        if not entry.get("ko") or not entry.get("en"):
            problems.append(f"용어 사전 항목에 ko·en 없음: {entry}")
    return problems


def _compile(entry: dict) -> Rule:
    flags = re.IGNORECASE if "i" in entry.get("flags", "") else 0
    return Rule(entry["id"], tuple(entry["langs"]), re.compile(entry["pattern"], flags), entry.get("note", ""))


def load_terms(path: Path = TERMS_PATH) -> Terms:
    """terms.json을 읽어 검사 규칙으로 만든다. 문제가 있으면 ValueError(문제 목록)."""
    raw = json.loads(Path(path).read_text(encoding="utf-8"))
    problems = validate_terms(raw)
    if problems:
        raise ValueError("terms.json 오류:\n" + "\n".join(problems))
    return Terms(
        glossary=tuple(raw.get("glossary", [])),
        banned=tuple(_compile(e) for e in raw.get("banned", [])),
        allow=tuple(_compile(e) for e in raw.get("allow", [])),
    )


@dataclass(frozen=True)
class Violation:
    """기본 화면에서 찾은 금지어 하나 — 어디서(where)·어느 언어·무슨 규칙·찾은 말·앞뒤 글·고치는 방향(note)."""
    where: str
    lang: str
    rule_id: str
    match: str
    snippet: str
    note: str = ""


def _blank_allowed(text: str, lang: str, terms: Terms) -> str:
    """허용 문구를 같은 길이의 공백으로 바꾼다 — 위치(앞뒤 글)는 그대로 두고 금지 규칙만 피하게."""
    for rule in terms.allow:
        if lang in rule.langs:
            text = rule.regex.sub(lambda m: " " * len(m.group(0)), text)
    return text


def find_violations(text: str, lang: str, terms: Terms, where: str = "") -> list:
    """글 하나에서 그 언어에 걸리는 금지어를 모두 찾는다(규칙 순서 → 글 안 위치 순서)."""
    if lang not in LANGS:
        raise ValueError(f"lang은 ko·en 중 하나여야 합니다: {lang!r}")
    scan = _blank_allowed(text, lang, terms)
    found = []
    for rule in terms.banned:
        if lang not in rule.langs:
            continue
        for m in rule.regex.finditer(scan):
            start, end = m.start(), m.end()
            snippet = text[max(0, start - SNIPPET_RADIUS):end + SNIPPET_RADIUS].replace("\n", " ")
            found.append(Violation(where, lang, rule.id, text[start:end], snippet, rule.note))
    return found


def check_items(items, terms: Terms) -> list:
    """수집기 결과(글 묶음) 전체를 검사한다. 형식이 틀린 항목이 있으면 ValueError(몇 번 항목인지)."""
    found = []
    for index, item in enumerate(items):
        if not isinstance(item, dict) or not isinstance(item.get("text"), str) or item.get("lang") not in LANGS:
            raise ValueError(f"{index}번 항목 형식 오류 — "
                             f"{{\"lang\": \"ko\"|\"en\", \"where\": \"…\", \"text\": \"…\"}} 이어야 합니다: {item!r}")
        found.extend(find_violations(item["text"], item["lang"], terms, item.get("where") or f"#{index}"))
    return found


def format_violation(v: Violation) -> str:
    """사람이 읽는 한 줄 — 어디서·어느 언어·무슨 규칙·찾은 말·앞뒤 글·(고치는 방향)."""
    line = f"{v.where} [{v.lang}] {v.rule_id}: '{v.match}' — …{v.snippet}…"
    return f"{line} ({v.note})" if v.note else line


def _utf8_stdout() -> None:
    # 윈도우 콘솔(cp949)에서 '—'·'…'·한국어 출력이 예외로 멈추지 않게 — 바꾸지 못해도 검사는 계속한다
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError, OSError):
        pass


def main(argv=None) -> int:
    """명령줄 진입점 — 위반이 있으면 1, 없으면 0, 용어 파일·수집 파일이 잘못됐으면 2."""
    _utf8_stdout()      # parse_args가 --help를 찍기 전에 — cp949 콘솔에서 '—'·한국어 도움말이 예외로 멈추지 않게
    parser = argparse.ArgumentParser(description="기본 화면(고급 끔) 금지어 검사 — 스펙 2026-10-13 user-centered-ui §5-3")
    parser.add_argument("collected", nargs="?",
                        help='수집기가 만든 JSON — [{"lang": "ko", "where": "panel/home", "text": "…"}]')
    parser.add_argument("--terms", default=str(TERMS_PATH), help="용어 파일(기본: 같은 폴더의 terms.json)")
    parser.add_argument("--self-check", action="store_true", help="terms.json만 검사한다")
    args = parser.parse_args(argv)
    try:
        terms = load_terms(Path(args.terms))
    except (ValueError, OSError) as e:
        print(e)
        return 2
    if args.self_check:
        print(f"terms.json 정상 — 금지 규칙 {len(terms.banned)}개 · 허용 문구 {len(terms.allow)}개 · "
              f"용어 {len(terms.glossary)}개")
        return 0
    if not args.collected:
        parser.error("검사할 JSON 파일이 필요합니다(또는 --self-check)")
    try:
        items = json.loads(Path(args.collected).read_text(encoding="utf-8"))
        violations = check_items(items, terms)
    except (ValueError, OSError) as e:
        print(e)
        return 2
    for v in violations:
        print(format_violation(v))
    print(f"검사 {len(items)}개 · 위반 {len(violations)}건")
    return 1 if violations else 0


if __name__ == "__main__":
    sys.exit(main())
