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
