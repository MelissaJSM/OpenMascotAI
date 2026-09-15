#!/usr/bin/env python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/i18n/i18n_scan.py
# UI 영어화 추출·검사 도구 (스펙 docs/superpowers/specs/2026-09-15-ui-i18n-design.md §7).
# 한국어 원문이 번역 키다. 영역(client/web)별 키를 모으고 감싸지 않은 한국어 리터럴을 찾는다.
# CLI 사용법: python scripts/i18n/i18n_scan.py --help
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

HANGUL = re.compile(r"[가-힣]")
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
    # Unity는 BMP 밖 문자를 😀 같은 대리쌍으로 쓴다 — 합친다
    return "".join(out).encode("utf-16", "surrogatepass").decode("utf-16")


def scan_unity_texts(src: str) -> list[tuple[int, str]]:
    """씬·프리팹 YAML의 m_text(TMP)·m_Text(드롭다운 옵션·uGUI) 값 → [(줄, 디코드한 값)]."""
    lines = src.split("\n")
    found = []
    i = 0
    while i < len(lines):
        m = _UNITY_TEXT.match(lines[i])
        if not m:
            i += 1
            continue
        start, rest = i, m.group(1)
        if rest.startswith('"'):
            buf = rest[1:]
            while True:
                end = next((k for k in range(len(buf)) if buf[k] == '"' and not _odd_backslashes_before(buf, k)), -1)
                if end >= 0:
                    buf = buf[:end]
                    break
                i += 1
                if i >= len(lines):
                    break
                buf += "\n" + lines[i]
            value = _yaml_unescape(_yaml_fold(buf))
        elif rest.startswith("'"):
            value = rest[1:-1].replace("''", "'") if len(rest) > 1 and rest.endswith("'") else rest[1:]
        else:
            value = rest.strip()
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
_CALL_NAME = re.compile(r"(?:\bnew\s+)?([A-Za-z_$][\w.$]*)\s*(?:<[^<>()]*>)?\s*$")
_CTX_BEFORE = re.compile(r"\bctx\s*:\s*$")


def _enclosing_calls(code: str, pos: int, block_is_boundary: bool):
    """pos를 감싸는 호출을 안쪽부터 (이름, 여는 괄호 위치)로 낸다. 문장 경계(;, C#은 { }도)에서 멈춘다."""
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
                    m = _CALL_NAME.search(code[max(0, i - 200):i])
                    yield (m.group(1) if m else ""), i
            else:
                depth -= 1
        elif c == ";" and depth == 0:
            return
        i -= 1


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
    """번역 함수의 직접 인자 리터럴 → 키. 문맥 리터럴이면 None, 보간·연결이면 오류 기록 후 None."""
    before = toks.code[max(0, lit.start - 40):lit.start]
    if _CTX_BEFORE.search(before):
        return None
    if lit.interpolated:
        out.errors.append(Finding(path, lit.line, f"{fn} 인자에 보간 문자열 — {{0}} 자리표시자로: {_snippet(lit.value)}"))
        return None
    if re.match(r"\s*\+", toks.code[lit.end:lit.end + 40]) or re.search(r"\+\s*$", before):
        out.errors.append(Finding(path, lit.line, f"{fn} 인자에서 문자열 연결 — 한 리터럴로: {_snippet(lit.value)}"))
        return None
    return Key(lit.value, _ctx_of_call(toks, open_idx))


def _classify(path: str, toks: Tokens, loc_fns: tuple[str, ...], exempt: re.Pattern,
              block_is_boundary: bool) -> FileScan:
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
        fn = next((f for f in loc_fns if calls and _name_is(calls[0][0], f)), None)
        if fn:
            key = _loc_arg_key(path, toks, lit, calls[0][1], fn, out)
            if key is not None and hangul:
                out.keys.add(key)
            continue
        if not hangul or any(exempt.search(name) for name, _ in calls):
            continue
        out.violations.append(Finding(path, lit.line, _snippet(lit.value)))
    return out


_CS_EXEMPT = re.compile(r"(?:^|\.)(?:DebugLog\.\w+|Debug\.\w+|Console\.\w+|PerfProbe\.\w+|Tooltip|Header|MenuItem|"
                        r"ContextMenu|InspectorName|Obsolete|\w*Exception)$")


def scan_cs(path: str, src: str) -> FileScan:
    return _classify(path, _CsScanner(src).tokens(), ("Loc.T", "Loc.F"), _CS_EXEMPT, block_is_boundary=True)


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
    return _classify(path, _JsScanner(src).tokens(), ("t",), _JS_EXEMPT, block_is_boundary=False)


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


def _py_exempt(node: ast.AST, parents: dict) -> bool:
    cur = parents.get(node)
    while cur is not None:
        if isinstance(cur, ast.Call):
            parts = _py_call_name(cur.func).split(".")
            if parts == ["print"] or any(p in _PY_LOG_NAMES for p in parts[:-1]) or parts[-1] in ("ui_str", "ui_fields"):
                return True
        cur = parents.get(cur)
    return False


def scan_python(path: str, src: str, check_violations: bool) -> FileScan:
    """ui_str·ui_fields 리터럴 → 키. check_violations면 그 밖의 한국어 문자열을 위반으로(로그·print·독스트링 제외)."""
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
        idx = {"ui_str": 0, "ui_fields": 1}.get(name)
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
        if _py_exempt(node, parents):
            continue
        out.violations.append(Finding(path, node.lineno, _snippet(text)))
    return out
