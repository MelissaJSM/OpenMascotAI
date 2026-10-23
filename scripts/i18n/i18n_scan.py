#!/usr/bin/env python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/i18n/i18n_scan.py
# UI 영어화 추출·검사 도구 (스펙 docs/superpowers/specs/2026-09-15-ui-i18n-design.md §7).
# 한국어 원문이 번역 키다. 영역(client/web)별 키를 모으고 감싸지 않은 한국어 리터럴을 찾는다.
# CLI 사용법: python scripts/i18n/i18n_scan.py --help
# 출력은 늘 UTF-8 — 한국어 Windows 콘솔(cp949)에서 '−'·'⏎' 같은 글자를 찍다 멈추지 않게 main이 맨 먼저 바꾼다(PYTHONIOENCODING 없이 된다).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import ast
import bisect
import io
import json
import os
import re
import sys
import tokenize
from dataclasses import dataclass, field
from html.parser import HTMLParser

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
CLIENT_ASSETS = os.path.join(ROOT, "OpenMascotAI_Client", "Assets")
SERVER_DIR = os.path.join(ROOT, "OpenMascotAI_Server")
TABLE_PATHS = {
    "client": os.path.join(CLIENT_ASSETS, "Resources", "Localization", "en.json"),
    "web": os.path.join(SERVER_DIR, "Ui", "web", "i18n", "en.json"),
}
ALLOWLIST_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "allowlist.txt")

HANGUL = re.compile(r"[\uac00-\ud7a3]")
_PLACEHOLDER = re.compile(r"\{(\d+)(?:[,:][^{}]*)?\}")


def has_hangul(s: str) -> bool:
    return bool(HANGUL.search(s or ""))


def placeholders(s: str) -> set[int]:
    """"{0}"·"{1:F1}" 같은 위치 인자 번호 집합 — 번역문과 원문이 같아야 한다."""
    return {int(m.group(1)) for m in _PLACEHOLDER.finditer(s or "")}


def rel(path: str) -> str:
    return os.path.relpath(path, ROOT).replace(os.sep, "/")


def _read(path: str) -> str:
    with open(path, encoding="utf-8-sig") as f:
        return f.read()


def _snippet(s: str) -> str:
    return s.replace("\n", "⏎")[:60]


@dataclass(frozen=True, order=True)
class Key:
    ko: str
    ctx: str = ""


@dataclass(frozen=True, order=True)
class Finding:
    path: str      # 저장소 기준 상대 경로(/)
    line: int
    detail: str

    def __str__(self) -> str:
        return f"{self.path}:{self.line}: {self.detail}"


class _LineIndex:
    def __init__(self, src: str):
        self._starts = [0] + [m.end() for m in re.finditer("\n", src)]

    def line(self, pos: int) -> int:
        return bisect.bisect_right(self._starts, pos)


# ── 번역 표 ──────────────────────────────────────────────────────────────────
def load_table(path: str) -> dict[Key, str]:
    """{"entries": [{"ko", "en", "ctx"}]} → {Key: en}. 파일이 없으면 빈 표, 중복 키는 ValueError."""
    if not os.path.isfile(path):
        return {}
    data = json.loads(_read(path))
    table: dict[Key, str] = {}
    for e in data.get("entries", []):
        key = Key(e["ko"], e.get("ctx") or "")
        if key in table:
            raise ValueError(f"{rel(path)}: 중복 항목 {key}")
        table[key] = e.get("en") or ""
    return table


def save_table(path: str, table: dict[Key, str]) -> None:
    """정렬·들여쓰기 고정으로 쓴다 — diff가 항목 단위로 보이게."""
    entries = [{"ko": k.ko, "en": table[k], "ctx": k.ctx} for k in sorted(table)]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump({"entries": entries}, f, ensure_ascii=False, indent=2)
        f.write("\n")


# ── Unity 씬·프리팹 ─────────────────────────────────────────────────────────
_UNITY_TEXT = re.compile(r"^\s*(?:-\s+)?m_[tT]ext:[ \t]?(.*)$")
_UNITY_OVERRIDE_PATH = re.compile(r"^\s*propertyPath:\s*(?:m_[tT]ext|m_Options\.m_Options\.Array\.data\[\d+\]\.m_Text)\s*$")
_UNITY_OVERRIDE_VALUE = re.compile(r"^\s*value:[ \t]?(.*)$")
_YAML_ESC = {"0": "\0", "a": "\a", "b": "\b", "t": "\t", "\t": "\t", "n": "\n", "v": "\v", "f": "\f",
             "r": "\r", "e": "\x1b", " ": " ", '"': '"', "/": "/", "\\": "\\", "N": "\x85", "_": "\xa0"}


def _odd_backslashes_before(s: str, pos: int) -> bool:
    k = 0
    while pos - 1 - k >= 0 and s[pos - 1 - k] == "\\":
        k += 1
    return k % 2 == 1


def _yaml_fold(raw: str) -> str:
    """YAML 큰따옴표 스칼라의 줄 접기 — 줄바꿈 1개는 공백, 빈 줄은 \\n, 줄 끝 '\\'는 이어 붙이기."""
    parts = raw.split("\n")
    out = parts[0]
    i = 1
    while i < len(parts):
        if _odd_backslashes_before(out, len(out)):
            out = out[:-1] + parts[i].lstrip(" \t")
            i += 1
            continue
        out = out.rstrip(" \t")
        blanks = 0
        while i < len(parts) - 1 and parts[i].strip() == "":
            blanks += 1
            i += 1
        out += ("\n" * blanks if blanks else " ") + parts[i].lstrip(" \t")
        i += 1
    return out


def _yaml_unescape(s: str) -> str:
    out = []
    i = 0
    while i < len(s):
        c = s[i]
        if c != "\\" or i + 1 >= len(s):
            out.append(c)
            i += 1
            continue
        n = s[i + 1]
        width = {"x": 2, "u": 4, "U": 8}.get(n)
        if width:
            out.append(chr(int(s[i + 2:i + 2 + width], 16)))
            i += 2 + width
        else:
            out.append(_YAML_ESC.get(n, n))
            i += 2
    # Unity는 BMP 밖 문자를 \uD83D\uDE00 같은 대리쌍으로 쓴다 — 합친다
    return "".join(out).encode("utf-16", "surrogatepass").decode("utf-16")


def _yaml_scalar(lines: list[str], i: int, rest: str) -> tuple[str, int]:
    """lines[i]의 'key: ' 뒤 rest부터 스칼라 하나를 디코드 → (값, 값이 끝난 줄 번호). 큰따옴표는 여러 줄·접기·이스케이프."""
    if rest.startswith('"'):
        buf = rest[1:]
        while True:
            end = next((k for k in range(len(buf)) if buf[k] == '"' and not _odd_backslashes_before(buf, k)), -1)
            if end >= 0:
                buf = buf[:end]
                break
            if i + 1 >= len(lines):
                break
            i += 1
            buf += "\n" + lines[i]
        return _yaml_unescape(_yaml_fold(buf)), i
    if rest.startswith("'"):
        return (rest[1:-1].replace("''", "'") if len(rest) > 1 and rest.endswith("'") else rest[1:]), i
    return rest.strip(), i


def scan_unity_texts(src: str) -> list[tuple[int, str]]:
    """씬·프리팹 YAML의 m_text(TMP)·m_Text(드롭다운 옵션·uGUI) 값 → [(줄, 디코드한 값)].
    프리팹 인스턴스 오버라이드(m_Modifications의 propertyPath: m_text … value: …)도 같은 규칙으로 읽는다."""
    lines = src.split("\n")
    found = []
    i = 0
    while i < len(lines):
        m = _UNITY_TEXT.match(lines[i])
        if not m and _UNITY_OVERRIDE_PATH.match(lines[i]) and i + 1 < len(lines):
            i += 1
            m = _UNITY_OVERRIDE_VALUE.match(lines[i])
        if not m:
            i += 1
            continue
        start = i
        value, i = _yaml_scalar(lines, i, m.group(1))
        found.append((start + 1, value))
        i += 1
    return found


# ── 정적 HTML ────────────────────────────────────────────────────────────────
_HTML_ATTRS = ("title", "placeholder", "aria-label", "alt")


class _HtmlTexts(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.found: list[tuple[int, str]] = []
        self._skip = 0

    def handle_starttag(self, tag, attrs):
        if tag in ("script", "style"):
            self._skip += 1
        for name, value in attrs:
            if name in _HTML_ATTRS and value and has_hangul(value):
                self.found.append((self.getpos()[0], value.strip()))

    def handle_endtag(self, tag):
        if tag in ("script", "style") and self._skip:
            self._skip -= 1

    def handle_data(self, data):
        text = data.strip()
        if not self._skip and has_hangul(text):
            self.found.append((self.getpos()[0], text))


def scan_html_texts(src: str) -> list[tuple[int, str]]:
    """정적 HTML의 한국어 텍스트 노드·속성 → [(줄, 앞뒤 공백을 뗀 값)]. 웹 i18n.js localizeDom과 같은 규칙."""
    p = _HtmlTexts()
    p.feed(src)
    p.close()
    return p.found


# ── 코드 리터럴 스캐너(C#·JS 공용 뼈대) ──────────────────────────────────────
@dataclass
class Lit:
    start: int          # 접두어($ @) 포함 시작 오프셋
    end: int            # 닫는 따옴표 다음 오프셋
    value: str          # 디코드한 본문(보간 구멍은 "{…}")
    interpolated: bool  # 보간 구멍이 있는 리터럴
    line: int


@dataclass
class Tokens:
    code: str                    # 리터럴 본문·주석·보간 괄호를 공백으로 지운 소스(오프셋·줄바꿈 유지, 구멍 속 코드는 남김)
    lits: list[Lit]
    comments: dict[int, str]     # 줄 → 주석 텍스트


@dataclass
class FileScan:
    keys: set[Key] = field(default_factory=set)
    violations: list[Finding] = field(default_factory=list)
    errors: list[Finding] = field(default_factory=list)


class _Scanner:
    def __init__(self, src: str):
        self.src = src
        self.n = len(src)
        self.code = list(src)
        self.lits: list[Lit] = []
        self.comments: dict[int, str] = {}
        self.lines = _LineIndex(src)

    def blank(self, a: int, b: int) -> None:
        for k in range(max(a, 0), min(b, self.n)):
            if self.code[k] != "\n":
                self.code[k] = " "

    def line_comment(self, i: int) -> int:
        j = self.src.find("\n", i)
        j = self.n if j < 0 else j
        ln = self.lines.line(i)
        self.comments[ln] = self.comments.get(ln, "") + self.src[i:j]
        self.blank(i, j)
        return j

    def block_comment(self, i: int) -> int:
        j = self.src.find("*/", i + 2)
        j = self.n if j < 0 else j + 2
        self.blank(i, j)
        return j

    def tokens(self) -> Tokens:
        self.scan(0, in_hole=False)
        return Tokens("".join(self.code), self.lits, self.comments)

    def scan(self, i: int, in_hole: bool) -> int:
        raise NotImplementedError


_CS_ESC = {"n": "\n", "t": "\t", "r": "\r", "0": "\0", "a": "\a", "b": "\b", "f": "\f", "v": "\v",
           "'": "'", '"': '"', "\\": "\\"}


def _cs_escape(src: str, i: int, out: list[str]) -> int:
    """src[i] == '\\' — 이스케이프 하나를 out에 붙이고 다음 오프셋을 돌려준다."""
    n = src[i + 1]
    if n in "uU":
        width = 4 if n == "u" else 8
        out.append(chr(int(src[i + 2:i + 2 + width], 16)))
        return i + 2 + width
    if n == "x":
        j = i + 2
        while j < len(src) and j < i + 6 and src[j] in "0123456789abcdefABCDEF":
            j += 1
        out.append(chr(int(src[i + 2:j], 16)))
        return j
    out.append(_CS_ESC.get(n, n))
    return i + 2


class _CsScanner(_Scanner):
    def scan(self, i: int, in_hole: bool) -> int:
        src, n = self.src, self.n
        depth = 0
        while i < n:
            c = src[i]
            nxt = src[i + 1] if i + 1 < n else ""
            if c == "/" and nxt == "/":
                i = self.line_comment(i)
            elif c == "/" and nxt == "*":
                i = self.block_comment(i)
            elif c == "'":
                j = i + 1
                while j < n and src[j] != "'" and src[j] != "\n":
                    j += 2 if src[j] == "\\" else 1
                self.blank(i + 1, j)
                i = j + 1
            elif c == '"' or (c in "$@" and (nxt == '"' or (nxt in "$@" and nxt != c and src[i + 2:i + 3] == '"'))):
                i = self.string(i)
            else:
                if in_hole:
                    if c == "{":
                        depth += 1
                    elif c == "}":
                        if depth == 0:
                            return i
                        depth -= 1
                i += 1
        return i

    def string(self, i: int) -> int:
        src, n = self.src, self.n
        start = i
        verbatim = interp = False
        while src[i] in "$@":
            interp |= src[i] == "$"
            verbatim |= src[i] == "@"
            i += 1
        i += 1                                    # 여는 따옴표
        seg = i
        out: list[str] = []
        has_hole = False
        while i < n:
            c = src[i]
            if c == '"':
                if verbatim and i + 1 < n and src[i + 1] == '"':
                    out.append('"')
                    i += 2
                    continue
                break
            if c == "\\" and not verbatim and i + 1 < n:
                i = _cs_escape(src, i, out)
                continue
            if interp and c in "{}":
                if i + 1 < n and src[i + 1] == c:
                    out.append(c)
                    i += 2
                    continue
                if c == "{":
                    self.blank(seg, i + 1)                 # 앞 텍스트 조각 + 여는 괄호
                    close = self.scan(i + 1, in_hole=True)
                    self.blank(close, close + 1)           # 닫는 괄호
                    out.append("{…}")
                    has_hole = True
                    i = close + 1
                    seg = i
                    continue
            if c == "\n" and not verbatim:
                break                                      # 닫히지 않은 문자열 — 줄 끝에서 멈춘다
            out.append(c)
            i += 1
        self.blank(seg, i)
        end = min(i + 1, n)
        self.lits.append(Lit(start, end, "".join(out), has_hole, self.lines.line(start)))
        return end


# ── 호출 문맥 판정 ───────────────────────────────────────────────────────────
_CALL_NAME = re.compile(r"(\bnew\s+)?([A-Za-z_$][\w.$]*)\s*(?:<[^<>()]*>)?\s*$")
_CTX_BEFORE = re.compile(r"\bctx\s*:\s*$")


@dataclass(frozen=True)
class Call:
    name: str        # 호출 이름. 생성자 호출이면 "new Foo"
    open_idx: int    # 여는 괄호 위치
    name_start: int  # 이름(new 포함) 시작 위치 — 속성 괄호 판정용


def _enclosing_calls(code: str, pos: int, block_is_boundary: bool):
    """pos를 감싸는 호출을 안쪽부터 Call로 낸다. 문장 경계(;, C#은 { }도)에서 멈춘다."""
    depth = 0
    i = pos - 1
    while i >= 0:
        c = code[i]
        if c in ")]}":
            if c == "}" and block_is_boundary and depth == 0:
                return
            depth += 1
        elif c in "([{":
            if depth == 0:
                if c == "{" and block_is_boundary:
                    return
                if c == "(":
                    base = max(0, i - 200)
                    m = _CALL_NAME.search(code[base:i])
                    if m:
                        yield Call(("new " if m.group(1) else "") + m.group(2), i, base + m.start())
                    else:
                        yield Call("", i, i)
            else:
                depth -= 1
        elif c == ";" and depth == 0:
            return
        i -= 1


def _unmatched_opener(code: str, pos: int) -> str:
    """pos 앞에서 닫히지 않은 가장 가까운 여는 괄호 문자(없거나 ; 를 먼저 만나면 "")."""
    depth = 0
    k = pos - 1
    while k >= 0:
        c = code[k]
        if c in ")]}":
            depth += 1
        elif c in "([{":
            if depth == 0:
                return c
            depth -= 1
        elif c == ";" and depth == 0:
            return ""
        k -= 1
    return ""


def _in_first_arg(code: str, open_idx: int, pos: int) -> bool:
    """호출 여는 괄호와 pos 사이에 최상위 쉼표가 없으면 첫 인자다(중첩 괄호 속 쉼표는 무시)."""
    depth = 0
    for k in range(open_idx + 1, pos):
        c = code[k]
        if c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
        elif c == "," and depth == 0:
            return False
    return True


_CS_ATTR_TARGET = re.compile(r"\b(?:assembly|module|field|event|method|param|property|return|type)\s*:\s*$")


def _is_cs_attribute(code: str, name_start: int) -> bool:
    """이름이 속성 괄호 바로 안인지 — [Tooltip(…)], [field: Tooltip(…)], [Header(…), Tooltip(…)]."""
    k = name_start - 1
    while k >= 0 and code[k] in " \t\r\n":
        k -= 1
    if k >= 0 and code[k] == ":":
        m = _CS_ATTR_TARGET.search(code[max(0, k - 20):k + 1])
        if not m:
            return False
        k -= len(m.group(0))
        while k >= 0 and code[k] in " \t\r\n":
            k -= 1
    if k < 0:
        return False
    if code[k] == "[":
        return True
    return code[k] == "," and _unmatched_opener(code, k) == "["


def _matching_close(code: str, open_idx: int) -> int:
    depth = 0
    for k in range(open_idx, len(code)):
        c = code[k]
        if c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
            if depth == 0:
                return k
    return len(code)


def _name_is(name: str, full: str) -> bool:
    return name == full or name.endswith("." + full)


def _ctx_of_call(toks: Tokens, open_idx: int) -> str:
    close = _matching_close(toks.code, open_idx)
    for lit in toks.lits:
        if open_idx < lit.start < close and _CTX_BEFORE.search(toks.code[max(0, lit.start - 40):lit.start]):
            return lit.value
    return ""


def _loc_arg_key(path: str, toks: Tokens, lit: Lit, open_idx: int, fn: str, out: FileScan) -> Key | None:
    """번역 함수의 첫 인자 리터럴 → 키. 보간·연결이면 오류 기록 후 None."""
    before = toks.code[max(0, lit.start - 40):lit.start]
    if lit.interpolated:
        out.errors.append(Finding(path, lit.line, f"{fn} 인자에 보간 문자열 — {{0}} 자리표시자로: {_snippet(lit.value)}"))
        return None
    if re.match(r"\s*\+", toks.code[lit.end:lit.end + 40]) or re.search(r"\+\s*$", before):
        out.errors.append(Finding(path, lit.line, f"{fn} 인자에서 문자열 연결 — 한 리터럴로: {_snippet(lit.value)}"))
        return None
    return Key(lit.value, _ctx_of_call(toks, open_idx))


def _classify(path: str, toks: Tokens, loc_fns: tuple[str, ...], exempt, block_is_boundary: bool) -> FileScan:
    """exempt(code, Call) -> bool: 감싸는 호출 중 하나라도 참이면 위반에서 뺀다(로그·속성·예외 등)."""
    out = FileScan()
    for lit in toks.lits:
        comment = toks.comments.get(lit.line, "")
        hangul = has_hangul(lit.value)
        if "loc-ignore" in comment:
            continue
        if "loc-key" in comment:
            if hangul and lit.interpolated:
                out.errors.append(Finding(path, lit.line, f"loc-key 줄의 보간 문자열: {_snippet(lit.value)}"))
            elif hangul:
                out.keys.add(Key(lit.value))
            continue
        calls = list(_enclosing_calls(toks.code, lit.start, block_is_boundary))
        fn = next((f for f in loc_fns if calls and _name_is(calls[0].name, f)), None)
        if fn:
            if _CTX_BEFORE.search(toks.code[max(0, lit.start - 40):lit.start]):
                continue                 # 문맥 리터럴 — 키가 아니다
            if _in_first_arg(toks.code, calls[0].open_idx, lit.start):
                key = _loc_arg_key(path, toks, lit, calls[0].open_idx, fn, out)
                if key is not None and hangul:
                    out.keys.add(key)
                continue
            # 서식 인자({0} 자리에 들어가는 값)는 그대로 보인다 — 아래 일반 판정으로
        if not hangul or any(exempt(toks.code, call) for call in calls):
            continue
        out.violations.append(Finding(path, lit.line, _snippet(lit.value)))
    return out


_CS_EXEMPT_CALL = re.compile(r"(?:^|\.)(?:DebugLog|Debug|Console|PerfProbe)\.\w+$")
_CS_EXEMPT_ATTR = re.compile(r"(?:^|\.)(?:Tooltip|Header|MenuItem|ContextMenu|InspectorName|Obsolete)$")
_CS_EXEMPT_NEW = re.compile(r"^new\s+[\w.]*Exception$")


def _cs_exempt(code: str, call: Call) -> bool:
    if _CS_EXEMPT_CALL.search(call.name) or _CS_EXEMPT_NEW.match(call.name):
        return True
    return bool(_CS_EXEMPT_ATTR.search(call.name)) and _is_cs_attribute(code, call.name_start)


def scan_cs(path: str, src: str) -> FileScan:
    return _classify(path, _CsScanner(src).tokens(), ("Loc.T", "Loc.F"), _cs_exempt, block_is_boundary=True)


_JS_ESC = {"n": "\n", "t": "\t", "r": "\r", "b": "\b", "f": "\f", "v": "\v", "0": "\0",
           "'": "'", '"': '"', "\\": "\\", "`": "`", "$": "$"}


def _js_escape(src: str, i: int, out: list[str]) -> int:
    n = src[i + 1]
    if n == "u" and src[i + 2:i + 3] == "{":
        close = src.index("}", i + 3)
        out.append(chr(int(src[i + 3:close], 16)))
        return close + 1
    if n == "u":
        out.append(chr(int(src[i + 2:i + 6], 16)))
        return i + 6
    if n == "x":
        out.append(chr(int(src[i + 2:i + 4], 16)))
        return i + 4
    out.append(_JS_ESC.get(n, n))
    return i + 2


class _JsScanner(_Scanner):
    _REGEX_PREV = set("(,=:[!&|?{};+-*%<>~^")
    _REGEX_WORDS = {"return", "typeof", "case", "in", "of", "delete", "void", "throw", "new", "else", "do"}

    def _regex_allowed(self, i: int) -> bool:
        k = i - 1
        while k >= 0 and self.code[k] in " \t\r\n":
            k -= 1
        if k >= 1 and self.code[k] in "+-" and self.code[k - 1] == self.code[k]:
            return False                 # a++ / 2 — 후위 증감 뒤는 나눗셈
        if k < 0 or self.code[k] in self._REGEX_PREV:
            return True
        m = re.search(r"([A-Za-z_$][\w$]*)$", "".join(self.code[max(0, k - 10):k + 1]))
        return bool(m and m.group(1) in self._REGEX_WORDS)

    def scan(self, i: int, in_hole: bool) -> int:
        src, n = self.src, self.n
        depth = 0
        while i < n:
            c = src[i]
            nxt = src[i + 1] if i + 1 < n else ""
            if c == "/" and nxt == "/":
                i = self.line_comment(i)
            elif c == "/" and nxt == "*":
                i = self.block_comment(i)
            elif c in "'\"":
                i = self.quoted(i)
            elif c == "`":
                i = self.template(i)
            elif c == "/" and self._regex_allowed(i):
                i = self.regex(i)
            else:
                if in_hole:
                    if c == "{":
                        depth += 1
                    elif c == "}":
                        if depth == 0:
                            return i
                        depth -= 1
                i += 1
        return i

    def quoted(self, i: int) -> int:
        src, n = self.src, self.n
        q, start = src[i], i
        i += 1
        out: list[str] = []
        while i < n and src[i] != q:
            if src[i] == "\\" and i + 1 < n:
                if src[i + 1] == "\n":
                    i += 2
                    continue
                i = _js_escape(src, i, out)
                continue
            if src[i] == "\n":
                break
            out.append(src[i])
            i += 1
        self.blank(start + 1, i)
        end = min(i + 1, n)
        self.lits.append(Lit(start, end, "".join(out), False, self.lines.line(start)))
        return end

    def template(self, i: int) -> int:
        src, n = self.src, self.n
        start = i
        i += 1
        seg = i
        out: list[str] = []
        has_hole = False
        while i < n and src[i] != "`":
            c = src[i]
            if c == "\\" and i + 1 < n:
                i = _js_escape(src, i, out)
                continue
            if c == "$" and i + 1 < n and src[i + 1] == "{":
                self.blank(seg, i + 2)
                close = self.scan(i + 2, in_hole=True)
                self.blank(close, close + 1)
                out.append("{…}")
                has_hole = True
                i = close + 1
                seg = i
                continue
            out.append(c)
            i += 1
        self.blank(seg, i)
        end = min(i + 1, n)
        self.lits.append(Lit(start, end, "".join(out), has_hole, self.lines.line(start)))
        return end

    def regex(self, i: int) -> int:
        src, n = self.src, self.n
        j = i + 1
        in_class = False
        while j < n and src[j] != "\n":
            c = src[j]
            if c == "\\":
                j += 2
                continue
            if c == "[":
                in_class = True
            elif c == "]":
                in_class = False
            elif c == "/" and not in_class:
                break
            j += 1
        self.blank(i + 1, j)
        j += 1
        while j < n and src[j].isalpha():
            j += 1
        return j


_JS_EXEMPT = re.compile(r"^console\.\w+$")


def scan_js(path: str, src: str) -> FileScan:
    return _classify(path, _JsScanner(src).tokens(), ("t",), lambda code, call: bool(_JS_EXEMPT.match(call.name)),
                     block_is_boundary=False)


# ── CSS ─────────────────────────────────────────────────────────────────────
def _css_escape(src: str, i: int, out: list[str]) -> int:
    """src[i] == '\\' — CSS 이스케이프(16진 1~6자리 + 공백 하나, 줄 이음, 그 밖의 문자 그대로)."""
    j = i + 1
    while j < len(src) and j < i + 7 and src[j] in "0123456789abcdefABCDEF":
        j += 1
    if j > i + 1:
        out.append(chr(min(int(src[i + 1:j], 16), 0x10FFFF)))
        if j < len(src) and src[j] in " \t\n":
            j += 1
        return j
    if j < len(src) and src[j] == "\n":
        return j + 1
    if j < len(src):
        out.append(src[j])
    return j + 1


def scan_css(path: str, src: str) -> FileScan:
    """따옴표 문자열(content: 등)의 한국어 → 위반. 같은 줄 주석에 loc-ignore가 있으면 제외. 번역 함수가 없어 키는 없다."""
    out = FileScan()
    lines = _LineIndex(src)
    comments: dict[int, str] = {}
    strings: list[tuple[int, str]] = []
    i, n = 0, len(src)
    while i < n:
        c = src[i]
        if c == "/" and src[i + 1:i + 2] == "*":
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            for ln in range(lines.line(i), lines.line(max(i, j - 1)) + 1):
                comments[ln] = comments.get(ln, "") + src[i:j]
            i = j
        elif c in "'\"":
            start, buf = i, []
            i += 1
            while i < n and src[i] != c and src[i] != "\n":
                if src[i] == "\\" and i + 1 < n:
                    i = _css_escape(src, i, buf)
                    continue
                buf.append(src[i])
                i += 1
            strings.append((lines.line(start), "".join(buf)))
            i += 1
        else:
            i += 1
    for ln, value in strings:
        if has_hangul(value) and "loc-ignore" not in comments.get(ln, ""):
            out.violations.append(Finding(path, ln, _snippet(value)))
    return out


# ── Python(서버) ─────────────────────────────────────────────────────────────
_PY_LOG_NAMES = {"logger", "log", "logging", "_log", "_logger", "LOG"}


def _py_call_name(func: ast.expr) -> str:
    parts = []
    while isinstance(func, ast.Attribute):
        parts.append(func.attr)
        func = func.value
    if isinstance(func, ast.Name):
        parts.append(func.id)
    return ".".join(reversed(parts))


def _py_comments(src: str) -> dict[int, str]:
    out: dict[int, str] = {}
    try:
        for tok in tokenize.generate_tokens(io.StringIO(src).readline):
            if tok.type == tokenize.COMMENT:
                out[tok.start[0]] = tok.string
    except (tokenize.TokenError, IndentationError):
        pass
    return out


_PY_UI_HELPERS = {"ui_str": 0, "ui_fields": 1, "ui_text": 0}     # 도우미 이름 → 문구 인자 위치


def _py_wrapped(node: ast.AST, parents: dict) -> bool:
    """node가 ui_str·ui_fields의 문구 인자 그 자체인지 — 나머지 인자(서식 값 등)는 감싼 것이 아니다."""
    parent = parents.get(node)
    if not isinstance(parent, ast.Call):
        return False
    idx = _PY_UI_HELPERS.get(_py_call_name(parent.func).split(".")[-1])
    return idx is not None and len(parent.args) > idx and parent.args[idx] is node


def _py_exempt(node: ast.AST, parents: dict) -> bool:
    """print·로거 호출 안의 문자열 → 화면에 보이지 않는다."""
    cur = parents.get(node)
    while cur is not None:
        if isinstance(cur, ast.Call):
            parts = _py_call_name(cur.func).split(".")
            if parts == ["print"] or any(p in _PY_LOG_NAMES for p in parts[:-1]):
                return True
        cur = parents.get(cur)
    return False


def scan_python(path: str, src: str, check_violations: bool) -> FileScan:
    """ui_str·ui_fields·ui_text 리터럴 → 키. check_violations면 그 밖의 한국어 문자열을 위반으로(로그·print·독스트링 제외)."""
    out = FileScan()
    tree = ast.parse(src)
    parents: dict[ast.AST, ast.AST] = {}
    for node in ast.walk(tree):
        for child in ast.iter_child_nodes(node):
            parents[child] = node
    for node in ast.walk(tree):
        if not isinstance(node, ast.Call):
            continue
        name = _py_call_name(node.func).split(".")[-1]
        idx = _PY_UI_HELPERS.get(name)
        if idx is None:
            continue
        arg = node.args[idx] if len(node.args) > idx else None
        if isinstance(arg, ast.Constant) and isinstance(arg.value, str):
            if has_hangul(arg.value):
                out.keys.add(Key(arg.value))
        else:
            out.errors.append(Finding(path, node.lineno, f"{name}의 문구 인자는 문자열 리터럴이어야 한다"))
    if not check_violations:
        return out
    comments = _py_comments(src)
    for node in ast.walk(tree):
        if isinstance(node, ast.Constant) and isinstance(node.value, str):
            text = node.value
        elif isinstance(node, ast.JoinedStr):
            text = "".join(v.value if isinstance(v, ast.Constant) else "{…}" for v in node.values)
        else:
            continue
        parent = parents.get(node)
        if not has_hangul(text) or isinstance(parent, (ast.JoinedStr, ast.Expr)):
            continue                     # f-string 조각은 바깥 JoinedStr가, 독스트링·단독 문자열은 제외
        comment = comments.get(node.lineno, "")
        if "loc-ignore" in comment:
            continue
        if "loc-key" in comment:
            if isinstance(node, ast.Constant):
                out.keys.add(Key(text))
            else:
                out.errors.append(Finding(path, node.lineno, f"loc-key 줄의 f-string: {_snippet(text)}"))
            continue
        if _py_wrapped(node, parents) or _py_exempt(node, parents):
            continue
        out.violations.append(Finding(path, node.lineno, _snippet(text)))
    return out


# ── 저장소 스캔 ─────────────────────────────────────────────────────────────
CS_ROOT = os.path.join(CLIENT_ASSETS, "Scripts", "OpenMascotAI")
CS_EXCLUDE_DIRS = {"Editor", "ThirdParty"}
UNITY_DIRS = ((os.path.join(CLIENT_ASSETS, "Scenes"), ".unity"), (os.path.join(CLIENT_ASSETS, "Prefabs"), ".prefab"))
WEB_JS_ROOT = os.path.join(SERVER_DIR, "Ui", "web", "js")
WEB_HTML = os.path.join(SERVER_DIR, "Ui", "web", "index.html")
WEB_CSS_ROOT = os.path.join(SERVER_DIR, "Ui", "web", "css")
SERVER_PY_ROOTS = (os.path.join(SERVER_DIR, "Core"), os.path.join(SERVER_DIR, "openmascotai.py"))
# 서버 위반 검사 대상(스펙 §6-4) — Core/ 아래 파이썬 전부. manager 밖에서도 웹 화면으로 가는 문구가 있어서
# (vram_estimate notes·backend_select 사유·다운로드 오류 등) 파일을 골라 넣지 않고 전부 본 뒤, LLM·대화 전용 파일은
# 허용 목록 keep, 섞인 파일은 프롬프트 줄만 # loc-ignore. 범위 밖(openmascotai.py 등)은 ui_str·ui_fields만 추출.
SERVER_UI_DIR = "OpenMascotAI_Server/Core/"


def server_checks_violations(rel_path: str) -> bool:
    """저장소 기준 상대 경로(/)의 서버 파이썬 파일이 감싸기 위반 검사 대상인지."""
    return rel_path.startswith(SERVER_UI_DIR) and rel_path.endswith(".py")
# 서버 파일 → 키가 들어갈 표(기본 web). 비어 있다 — GPU 용도 이름(gpu_roles.py의 '감정분석')은 예전에 클라 GPU 카드도 표에서 번역했지만, 지금 캐릭터 앱은 서버 값을
# 쉬운 이름으로 바꿔 보이므로(Layout/GpuCardFormat.RoleName — '감정분석'은 비교용 원문일 뿐) 그 키는 관리 패널 표에만 넣는다(캐릭터 앱 C9 — C4cd 검토 후속 M4:
# 클라 표에 남은 죽은 키 '감정분석'이 정적 게이트 기준치 banned|ko|g-emotion-ko를 지우지 못하게 했다). 다시 두 표에 넣을 서버 파일이 생기면 여기에 적는다.
SERVER_TABLES: dict[str, tuple[str, ...]] = {}


def _walk(root: str, ext: str, exclude_dirs=frozenset()):
    if os.path.isfile(root):
        yield root
        return
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = sorted(d for d in dirnames if d not in exclude_dirs and d != "__pycache__")
        for fn in sorted(filenames):
            if fn.endswith(ext):
                yield os.path.join(dirpath, fn)


@dataclass
class RepoScan:
    files: dict[str, dict[str, set[Key]]]     # 경로 → 표 → 키
    violations: dict[str, list[Finding]]      # 경로 → 위반
    errors: list[Finding]
    code_paths: set[str]                      # 위반 검사를 한 파일(cs·js·css·server_checks_violations)


def scan_repo() -> RepoScan:
    rs = RepoScan({}, {}, [], set())

    def add(path: str, tables: tuple[str, ...], fs: FileScan, checked: bool) -> None:
        p = rel(path)
        for t in tables:
            if fs.keys:
                rs.files.setdefault(p, {}).setdefault(t, set()).update(fs.keys)
        if fs.violations:
            rs.violations[p] = fs.violations
        rs.errors.extend(fs.errors)
        if checked:
            rs.code_paths.add(p)

    for path in _walk(CS_ROOT, ".cs", CS_EXCLUDE_DIRS):
        add(path, ("client",), scan_cs(rel(path), _read(path)), True)
    for root, ext in UNITY_DIRS:
        for path in _walk(root, ext):
            keys = {Key(v) for _, v in scan_unity_texts(_read(path)) if has_hangul(v)}
            add(path, ("client",), FileScan(keys=keys), False)
    for path in _walk(WEB_JS_ROOT, ".js"):
        add(path, ("web",), scan_js(rel(path), _read(path)), True)
    add(WEB_HTML, ("web",), FileScan(keys={Key(v) for _, v in scan_html_texts(_read(WEB_HTML))}), False)
    for path in _walk(WEB_CSS_ROOT, ".css"):
        add(path, ("web",), scan_css(rel(path), _read(path)), True)
    for root in SERVER_PY_ROOTS:
        for path in _walk(root, ".py"):
            p = rel(path)
            checked = server_checks_violations(p)
            add(path, SERVER_TABLES.get(p, ("web",)), scan_python(p, _read(path), checked), checked)
    return rs


# ── 허용 목록 ───────────────────────────────────────────────────────────────
_ALLOW_HEADER = """\
# UI 영어화 허용 목록 — scripts/i18n/i18n_scan.py (스펙 2026-09-15 ui-i18n, 계획 스펙 대비 조정 3)
# pending <경로>  아직 영어화 전: 감싸기 위반·키 번역 필수 검사 둘 다 제외. 그 파일 작업이 끝나면 줄을 지운다.
# keep <경로>     의도적 한국어(LLM 전용 문구·입력 매칭 별칭 등): 감싸기 위반만 제외, Loc 키는 번역 필수.
"""


def load_allowlist(path: str = ALLOWLIST_PATH) -> dict[str, str]:
    out: dict[str, str] = {}
    if not os.path.isfile(path):
        return out
    for n, raw in enumerate(_read(path).splitlines(), 1):
        line = raw.split("#", 1)[0].strip()
        if not line:
            continue
        status, _, p = line.partition(" ")
        if status not in ("pending", "keep") or not p.strip():
            raise ValueError(f"allowlist {n}행 형식 오류: {raw!r}")
        out[p.strip()] = status
    return out


def save_allowlist(entries: dict[str, str], path: str = ALLOWLIST_PATH) -> None:
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(_ALLOW_HEADER)
        for p in sorted(entries):
            f.write(f"{entries[p]} {p}\n")


# ── 평가 ────────────────────────────────────────────────────────────────────
@dataclass
class Report:
    missing: dict[str, list[Key]]     # 표에 없는 필수 키
    empty: dict[str, list[Key]]       # en이 빈 필수 키
    stale: dict[str, list[Key]]       # 코드·씬 어디에도 없는 표 항목
    placeholder: list[str]            # {0} 번호 집합이 원문과 다른 번역
    violations: list[Finding]         # 허용 목록 밖 감싸기 위반
    stale_allow: list[str]            # 지워야 할 허용 목록 줄
    errors: list[Finding]             # 사용 오류(보간·연결·비리터럴 인자)

    def ok(self) -> bool:
        return not (any(self.missing.values()) or any(self.empty.values()) or any(self.stale.values())
                    or self.placeholder or self.violations or self.stale_allow or self.errors)


def evaluate(rs: RepoScan, tables: dict[str, dict[Key, str]], allow: dict[str, str]) -> Report:
    required = {t: set() for t in TABLE_PATHS}
    known = {t: set() for t in TABLE_PATHS}
    for p, by_table in rs.files.items():
        for t, keys in by_table.items():
            known[t] |= keys
            if allow.get(p) != "pending":
                required[t] |= keys
    rep = Report({}, {}, {}, [], [], [], list(rs.errors))
    for t in TABLE_PATHS:
        table = tables.get(t, {})
        rep.missing[t] = sorted(k for k in required[t] if k not in table)
        rep.empty[t] = sorted(k for k in required[t] if k in table and not table[k])
        rep.stale[t] = sorted(k for k in table if k not in known[t])
        for k in sorted(table):
            if table[k] and placeholders(table[k]) != placeholders(k.ko):
                rep.placeholder.append(f"{t}: {k.ko!r} → {table[k]!r}")
    for p in sorted(rs.violations):
        if p not in allow:
            rep.violations.extend(rs.violations[p])
    for p in sorted(allow):
        if not os.path.exists(os.path.join(ROOT, p)):
            rep.stale_allow.append(f"{p} (파일 없음)")
        elif p in rs.code_paths and p not in rs.violations:
            rep.stale_allow.append(f"{p} ({allow[p]}: 위반 없음 — 줄을 지운다)")
    return rep


def _print_list(title: str, items, limit: int = 60) -> None:
    items = list(items)
    if not items:
        return
    print(f"■ {title} ({len(items)})")
    for it in items[:limit]:
        print(f"  {it}")
    if len(items) > limit:
        print(f"  … 외 {len(items) - limit}")


def _utf8_stdout() -> None:
    """표준 출력·오류를 UTF-8로(못 쓰는 글자는 바꿔 찍는다) — 바꾸지 못해도 계속한다(scripts/ui/check_simple_view.py와 같은 규칙).
    한국어 Windows 콘솔(cp949)에서 sync가 클라 표를 저장한 뒤 '−'(빼기 기호)를 찍다 UnicodeEncodeError로 죽어 웹 표를 남기지 못했다
    (관리 패널 5a 구현자 메모 — 그동안 PYTHONIOENCODING=utf-8로 비켜 갔다)."""
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError, OSError):
            pass


def main(argv=None) -> int:
    import argparse
    _utf8_stdout()      # 무엇을 읽거나 찍기 전에 — argparse의 한국어 도움말·오류도 같은 콘솔로 나간다
    ap = argparse.ArgumentParser(description="UI 영어화 추출·검사 (스펙 2026-09-15 ui-i18n §7)")
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("report", help="누락·잔여·위반 요약(문제가 있으면 종료 코드 1)")
    sub.add_parser("sync", help="필수 키(pending 밖)를 en 빈 값으로 넣고 코드·씬에 없는 항목을 지운다")
    m = sub.add_parser("missing", help="번역이 필요한 키를 JSON 배열로 출력(fill 입력 형식)")
    m.add_argument("table", choices=sorted(TABLE_PATHS))
    m.add_argument("--path", help="이 경로 접두어에서 나온 키만(pending 파일 포함)")
    fl = sub.add_parser("fill", help="번역 JSON으로 en을 채운다(없는 항목은 추가): {원문: 번역} 또는 [{ko, ctx, en}]")
    fl.add_argument("table", choices=sorted(TABLE_PATHS))
    fl.add_argument("json_file")
    v = sub.add_parser("violations", help="경로 접두어의 감싸기 위반(허용 목록 무시)")
    v.add_argument("prefix")
    sub.add_parser("allowlist-init", help="현재 위반 파일·씬·프리팹·index.html을 pending으로 기록(허용 목록이 비었을 때만)")
    args = ap.parse_args(argv)

    rs = scan_repo()
    allow = load_allowlist()
    tables = {t: load_table(p) for t, p in TABLE_PATHS.items()}

    if args.cmd == "report":
        rep = evaluate(rs, tables, allow)
        for t in TABLE_PATHS:
            _print_list(f"{t}: 표에 없는 필수 키 → sync 후 fill", rep.missing[t])
            _print_list(f"{t}: 번역이 빈 필수 키 → fill", rep.empty[t])
            _print_list(f"{t}: 코드에 없는 표 항목 → sync", rep.stale[t])
        _print_list("자리표시자 불일치", rep.placeholder)
        _print_list("감싸기 위반(허용 목록 밖)", rep.violations)
        _print_list("허용 목록 정리", rep.stale_allow)
        _print_list("사용 오류", rep.errors)
        pending = sorted(p for p, st in allow.items() if st == "pending")
        print(f"pending {len(pending)}개 · keep {len(allow) - len(pending)}개")
        print("OK" if rep.ok() else "문제 있음")
        return 0 if rep.ok() else 1

    def known_keys(t: str, prefix: str = "") -> set[Key]:
        return {k for p, by in rs.files.items() if p.startswith(prefix) for k in by.get(t, ())}

    if args.cmd == "sync":
        rep = evaluate(rs, tables, allow)
        for t, path in TABLE_PATHS.items():
            table = tables[t]
            for k in rep.missing[t]:
                table[k] = ""
            for k in rep.stale[t]:
                del table[k]
            save_table(path, table)
            print(f"{t}: +{len(rep.missing[t])} −{len(rep.stale[t])} → {len(table)}개")
        return 0

    if args.cmd == "missing":
        t = args.table
        if args.path:
            keys = known_keys(t, args.path)
        else:
            rep = evaluate(rs, tables, allow)
            keys = set(rep.missing[t]) | set(rep.empty[t])
        todo = sorted(k for k in keys if not tables[t].get(k))
        print(json.dumps([{"ko": k.ko, "ctx": k.ctx, "en": ""} for k in todo], ensure_ascii=False, indent=2))
        return 0

    if args.cmd == "fill":
        t = args.table
        data = json.loads(_read(args.json_file))
        items = [(Key(ko), en) for ko, en in data.items()] if isinstance(data, dict) \
            else [(Key(e["ko"], e.get("ctx") or ""), e.get("en") or "") for e in data]
        known = known_keys(t)
        problems = []
        for key, en in items:
            if key not in known:
                problems.append(f"코드·씬에 없는 키(원문·ctx 확인): {key}")
            elif en and placeholders(en) != placeholders(key.ko):
                problems.append(f"자리표시자 불일치: {key.ko!r} → {en!r}")
        if problems:
            _print_list("채우지 않음", problems, limit=200)
            return 1
        for key, en in items:
            if en:
                tables[t][key] = en
        save_table(TABLE_PATHS[t], tables[t])
        print(f"{t}: {sum(1 for _, en in items if en)}개 채움")
        return 0

    if args.cmd == "violations":
        found = [f for p in sorted(rs.violations) if p.startswith(args.prefix) for f in rs.violations[p]]
        _print_list("감싸기 위반", found, limit=10_000)
        return 0

    if args.cmd == "allowlist-init":
        if allow:
            print("허용 목록이 이미 있다 — 손으로 고친다")
            return 1
        entries = {p: "pending" for p in rs.violations}
        for p, by in rs.files.items():
            if p.endswith((".unity", ".prefab", ".html")) and by:
                entries[p] = "pending"
        save_allowlist(entries)
        for t, path in TABLE_PATHS.items():
            if not os.path.isfile(path):
                save_table(path, {})
        print(f"pending {len(entries)}개 기록")
        return 0
    return 2


if __name__ == "__main__":
    sys.exit(main())
