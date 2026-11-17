# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/chat_export.py
# 대화 내보내기(보고서 F9) — 대화 기록(logs)을 사람이 읽는 파일(Markdown·텍스트) 또는 JSON으로 만든다.
# 서버가 로그에 남긴 표식은 사람 말로 바꿔 쓴다: 관찰·알림이 먼저 건넨 말의 user 칸(System:BackgroundEvent — 클라 로그창
# ChatLogFilter와 같은 계약 상수)은 "화면이나 알림을 보고 먼저 말함"(클라 로그창 캡션과 같은 문장), 대답 끝의 도구 요약 줄
# ([도구] name(args) ok; …)은 "도구 실행: name(args) 성공; …", 중단 표식([중단됨] …)은 "(응답 중단)". 표식을 걷어내는 규칙은
# 프롬프트 뷰(Core/memory/facts.strip_tool_summary)와 같다 — 끝에서부터 그 머리말로 시작하는 줄만 본다(인용한 글은 그대로).
# 범위는 날짜(YYYY-MM-DD, 양끝 포함) 또는 로그 번호(양끝 포함), 둘 다 없으면 전체. session_id가 주어지면 그 세션만, 없으면
# 전체(여러 대화가 시간순으로 섞인다 — md·txt는 날짜 묶음 안에서 대화가 바뀔 때마다 "대화 #번호 — 제목" 머리를 넣어 가른다,
# 점검 2026-11-17 S-21). DB는 PAGE_SIZE씩 id 순으로 읽어 흘려보낸다 —
# 큰 기록도 메모리에 다 올리지 않는다. 파일 문구(제목·이름표 등)는 한국어·영어 표를 이 모듈이 직접 가진다(파일 내용이라 웹
# 번역 표를 거치지 않는다) — 언어는 요청의 lang, 없으면 관리 패널 언어.
# 부르는 곳: Core/manager/routes/export.py(GET /api/logs/export). DB 쪽은 DatabaseManager.fetch_logs_for_export.
# EN: Conversation export (md / txt / json) streamed page by page from the logs table. Server markers are rewritten in
#     plain words (background turns, trailing tool-summary lines, the interruption marker). Range bounds are dates or
#     log ids (inclusive); an optional session_id limits the file to one conversation session (default: all sessions,
#     interleaved by time). File labels come from this module's own ko/en table. Used by routes/export.py.
# ──────────────────────────────────────────────────────────────────────────────
import datetime as dt
import json
import logging
import re
from dataclasses import dataclass

import Core.runtime.server_config as server_config
from Core.__version__ import __version__
from Core.jarvis import TOOL_SUMMARY_PREFIX
from Core.memory.facts import BACKGROUND_EVENT_USER, CANCELLED_MARKER_PREFIX
from Core.runtime.ui_text import ui_text

logger = logging.getLogger("system.manager.export")

# 형식 → (Content-Type, 확장자)
FORMATS = {
    "md": ("text/markdown; charset=utf-8", "md"),
    "txt": ("text/plain; charset=utf-8", "txt"),
    "json": ("application/json; charset=utf-8", "json"),
}
PAGE_SIZE = 500                          # DB에서 한 번에 읽는 행 수(id 순 쪽 단위)
JSON_FORMAT_NAME, JSON_FORMAT_VERSION = "openmascotai-chat-log", 1  # 필드 추가(session_id 등)는 그대로 1 — 기존 필드의 뜻·모양이 바뀔 때만 올린다
LANGUAGES = ("ko", "en")

# 파일 문구 — 한국어·영어(파일 내용이라 이 표가 번역의 진본이다). 배경 캡션은 클라 ChatLogFilter.BackgroundCaption과 같은 문장.
_LABELS = {
    "ko": {
        "title": "대화 기록",                    # loc-ignore — 내보내기 파일 문구(언어별 표를 이 모듈이 가진다)
        "exported_at": "내보낸 시각",            # loc-ignore — 내보내기 파일 문구
        "range": "범위",                         # loc-ignore — 내보내기 파일 문구
        "all": "전체",                           # loc-ignore — 내보내기 파일 문구
        "program": "프로그램",                   # loc-ignore — 내보내기 파일 문구
        "user": "사용자",                        # loc-ignore — 내보내기 파일 문구(사용자 이름이 비었을 때)
        "character": "캐릭터",                   # loc-ignore — 내보내기 파일 문구(캐릭터 이름이 비었을 때)
        "background": "화면이나 알림을 보고 먼저 말함",   # loc-ignore — 내보내기 파일 문구(클라 로그창 캡션과 같다)
        "tools": "도구 실행",                    # loc-ignore — 내보내기 파일 문구
        "ok": "성공",                            # loc-ignore — 내보내기 파일 문구
        "fail": "실패",                          # loc-ignore — 내보내기 파일 문구
        "interrupted": "응답 중단",              # loc-ignore — 내보내기 파일 문구
        "empty": "내보낼 대화가 없습니다",        # loc-ignore — 내보내기 파일 문구
        "count": "모두 {0}건",                   # loc-ignore — 내보내기 파일 문구
        "unknown_date": "날짜 모름",             # loc-ignore — 내보내기 파일 문구
        "session": "대화",                       # loc-ignore — 내보내기 파일 문구(대화 구분 머리 — "대화 #3 — 제목")
        "weekdays": ("월", "화", "수", "목", "금", "토", "일"),   # loc-ignore — 내보내기 파일 문구
        "error": "기록을 읽다가 오류가 나서 여기까지만 내보냈습니다",   # loc-ignore — 내보내기 파일 문구
    },
    "en": {
        "title": "Conversation log", "exported_at": "Exported at", "range": "Range", "all": "All",
        "program": "Program", "user": "User", "character": "Character",
        "background": "Spoke first after seeing the screen or a notification",
        "tools": "Tools run", "ok": "done", "fail": "failed", "interrupted": "reply interrupted",
        "empty": "No conversation to export", "count": "{0} entries", "unknown_date": "Unknown date",
        "session": "Conversation",
        "weekdays": ("Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"),
        "error": "Stopped here because reading the log failed",
    },
}

# 도구 요약 한 칸 — "name(args) ok" / "name(args) 실패(사유)" (Core/jarvis/say.summarize_calls 형식)
_TOOL_OK = re.compile(r"^(.*\)) ok$")
_TOOL_FAIL = re.compile(r"^(.*\)) 실패\((.*)\)$")   # loc-ignore — 서버 로그 형식 매칭(say.summarize_calls)
_DATE = re.compile(r"\d{4}-\d{2}-\d{2}")
_LOG_ID = re.compile(r"\d{1,15}")
# Markdown 줄머리에서 모양을 바꾸는 글자(제목·인용·목록·표·코드 울타리·구분선)와 번호 목록, 태그처럼 보이는 '<'
_MD_LINE_START = re.compile(r"^(\s*)([#>+\-*|=`~])")
_MD_ORDERED = re.compile(r"^(\s*\d+)([.)])(?=\s|$)")
_MD_TAG = re.compile(r"<(?=[A-Za-z/!?])")
_NO_SESSION = object()                   # md·txt 렌더러의 '아직 대화 머리를 넣지 않음' 표시(세션 id None과 구분)


class RangeError(ValueError):
    """기간 값이 잘못됐다 — args[0]은 ui_text(사람 말 — 라우트가 400 detail로 보내고 웹이 번역한다)."""


def labels_for(lang: str) -> dict:
    """언어별 파일 문구 표 — 모르는 언어는 한국어."""
    return _LABELS.get(lang, _LABELS["ko"])


# ── 기간 ─────────────────────────────────────────────────────────────────────
def parse_bound(value):
    """기간 한쪽 값 → ("date", "YYYY-MM-DD") · ("id", 로그 번호) · None(비었음). 그 밖의 글은 RangeError."""
    if value is None:
        return None
    text = str(value).strip()
    if not text:
        return None
    if _LOG_ID.fullmatch(text):
        return "id", int(text)
    if _DATE.fullmatch(text):
        try:
            dt.date.fromisoformat(text)
        except ValueError:
            raise RangeError(ui_text("없는 날짜입니다 — {0}", text)) from None
        return "date", text
    raise RangeError(ui_text("기간은 날짜(YYYY-MM-DD)나 로그 번호로 적어 주세요 — {0}", text[:40]))


@dataclass(frozen=True)
class ExportRange:
    """내보낼 범위 — 로그 번호(양끝 포함)와 userTime 문자열 구간(시작 이상·끝 미만). bounds는 받은 (종류, 값) 두 쪽."""
    id_from: int | None = None
    id_to: int | None = None
    time_from: str | None = None
    time_to: str | None = None
    bounds: tuple = (None, None)
    session_id: int | None = None   # 주어지면 그 세션만(스펙 2026-10-08 §7) — None = 전체


def parse_range(from_, to) -> ExportRange:
    """요청의 from·to → ExportRange. 끝 날짜는 그날 끝까지 포함(다음 날 0시 미만). 같은 종류인데 시작이 끝보다 뒤면 RangeError.
    날짜와 로그 번호를 섞어도 된다(각 조건을 함께 건다)."""
    lo, hi = parse_bound(from_), parse_bound(to)
    if lo is not None and hi is not None and lo[0] == hi[0] and lo[1] > hi[1]:
        raise RangeError(ui_text("기간의 시작이 끝보다 뒤입니다 — {0} ~ {1}", lo[1], hi[1]))
    kw = {"bounds": (lo, hi)}
    if lo is not None:
        if lo[0] == "id":
            kw["id_from"] = lo[1]
        else:
            kw["time_from"] = f"{lo[1]} 00:00:00"
    if hi is not None:
        if hi[0] == "id":
            kw["id_to"] = hi[1]
        else:
            try:
                kw["time_to"] = (dt.date.fromisoformat(hi[1]) + dt.timedelta(days=1)).isoformat() + " 00:00:00"
            except OverflowError:       # 9999-12-31 — 끝이 없는 것과 같다
                pass
    return ExportRange(**kw)


def _bound_text(bound) -> str:
    """기간 한쪽의 표시 글 — 날짜는 그대로, 로그 번호는 #번호."""
    kind, value = bound
    return f"#{value}" if kind == "id" else str(value)


def range_text(rng: ExportRange, labels: dict) -> str:
    """파일 머리의 범위 글 — 전체 / 시작 ~ / ~ 끝 / 시작 ~ 끝."""
    lo, hi = rng.bounds
    if lo is None and hi is None:
        return labels["all"]
    return f"{_bound_text(lo) if lo else ''} ~ {_bound_text(hi) if hi else ''}".strip()


# ── 행 → 내보내기 항목 ───────────────────────────────────────────────────────
def split_assistant(text):
    """대답 칸 → (본문, 끝의 도구 요약 줄 목록, 중단 표식이 있었는가). 끝에서부터 빈 줄·도구 요약 줄·중단 표식 줄만 걷어낸다 —
    줄 중간이나 들여 쓴 같은 글자(사용자가 인용한 경우)는 본문에 남긴다(Core/memory/facts.strip_tool_summary와 같은 규칙)."""
    if not text:
        return "", [], False
    lines = str(text).splitlines()
    end, tools, interrupted = len(lines), [], False
    while end > 0:
        line = lines[end - 1]
        if not line.strip():
            end -= 1
        elif line.startswith(TOOL_SUMMARY_PREFIX):
            tools.insert(0, line)
            end -= 1
        elif line.startswith(CANCELLED_MARKER_PREFIX):
            interrupted = True
            end -= 1
        else:
            break
    return "\n".join(lines[:end]).rstrip(), tools, interrupted


def humanize_tools(line: str, lang: str) -> list[str]:
    """도구 요약 줄 하나 → 도구마다 사람 말 한 칸("name(args) 성공" / "name(args) 실패(사유)")."""
    labels = labels_for(lang)
    body = line[len(TOOL_SUMMARY_PREFIX):] if line.startswith(TOOL_SUMMARY_PREFIX) else line
    out = []
    for part in body.split("; "):
        part = part.strip()
        if not part:
            continue
        ok = _TOOL_OK.match(part)
        fail = None if ok else _TOOL_FAIL.match(part)
        if ok:
            out.append(f"{ok.group(1)} {labels['ok']}")
        elif fail:
            out.append(f"{fail.group(1)} {labels['fail']}({fail.group(2)})")
        else:
            out.append(part)
    return out


def make_entry(row: dict, lang: str) -> dict:
    """로그 행 → 내보내기 항목(JSON에 그대로 싣는 모양). 관찰·알림 행은 kind "background" — user는 None, note가 캡션."""
    body, tool_lines, interrupted = split_assistant(row.get("assistant"))
    background = row.get("user") == BACKGROUND_EVENT_USER
    return {
        "id": row.get("id"),
        "kind": "background" if background else "chat",
        "user_time": row.get("userTime"),
        "assistant_time": row.get("assistantTime"),
        "user": None if background else (row.get("user") or ""),
        "assistant": body,
        "note": labels_for(lang)["background"] if background else None,
        "tools": [part for line in tool_lines for part in humanize_tools(line, lang)],
        "interrupted": interrupted,
        "session_id": row.get("session_id"),
        "emotion": row.get("emotion"),
    }


class _Entries:
    """행 반복자 → 항목 반복자. 읽다가 실패하면 그 자리에서 멈추고 failed를 세운다(파일 끝에 알림을 남긴다)."""

    def __init__(self, rows, lang: str):
        """rows: DB 행 반복자(iter_rows), lang: 사람 말 언어."""
        self.rows = rows
        self.lang = lang
        self.count = 0
        self.failed = False
        self.session_titles = {}    # 세션 id → 제목(행의 session_title) — md·txt의 대화 구분 머리가 읽는다(항목·JSON에는 싣지 않는다)

    def __iter__(self):
        """항목을 하나씩 낸다 — 예외는 밖으로 내지 않는다(이미 보낸 응답 머리를 바꿀 수 없다)."""
        try:
            for row in self.rows:
                entry = make_entry(row, self.lang)
                self.session_titles[entry["session_id"]] = row.get("session_title")
                self.count += 1
                yield entry
        except Exception:
            logger.exception("[내보내기] 대화 기록을 읽다가 멈췄습니다")   # loc-ignore — 로그
            self.failed = True


class ExportReadError(RuntimeError):
    """DB 쪽 읽기가 실패했다(DatabaseManager가 None을 돌려줌)."""


def iter_rows(rng: ExportRange):
    """범위 안의 로그 행을 id 순으로 PAGE_SIZE씩 읽어 하나씩 낸다. 쪽 읽기가 실패하면 ExportReadError."""
    from Core.db.sql import DatabaseManager
    after = 0
    while True:
        rows = DatabaseManager().fetch_logs_for_export(after, PAGE_SIZE, id_from=rng.id_from, id_to=rng.id_to,
                                                       time_from=rng.time_from, time_to=rng.time_to,
                                                       session_id=rng.session_id)
        if rows is None:
            raise ExportReadError("logs page read failed")
        yield from rows
        if len(rows) < PAGE_SIZE:
            return
        after = rows[-1]["id"]


# ── 렌더링 ───────────────────────────────────────────────────────────────────
def _date_of(entry: dict) -> str:
    """항목이 속한 날짜(YYYY-MM-DD) — userTime, 없으면 assistantTime의 앞 10자. 읽을 수 없으면 ""."""
    for value in (entry.get("user_time"), entry.get("assistant_time")):
        if isinstance(value, str) and _DATE.match(value):
            return value[:10]
    return ""


def _date_heading(date: str, labels: dict) -> str:
    """날짜 묶음 제목 — "2026-09-01 (화)". 날짜를 모르면 '날짜 모름'."""
    if not date:
        return labels["unknown_date"]
    try:
        weekday = labels["weekdays"][dt.date.fromisoformat(date).weekday()]
    except ValueError:
        return date
    return f"{date} ({weekday})"


def _session_heading(entry: dict, entries, labels: dict) -> str:
    """대화 구분 머리 글 — "대화 #3 — 제목"(제목이 비었으면 "대화 #3", 세션을 모르는 행이면 "대화"). 전체를 내보내면 여러 대화가
    기록된 순서로 섞이므로 날짜 묶음 안에서 대화가 바뀔 때마다 이 머리를 넣는다(점검 2026-11-17 S-21). 제목은 한 줄로 접는다."""
    session_id = entry.get("session_id")
    if session_id is None:
        return labels["session"]
    title = " ".join(str(entries.session_titles.get(session_id) or "").split())
    head = f"{labels['session']} #{session_id}"
    return f"{head} — {title}" if title else head


def _clock(value) -> str:
    """시각 칸('YYYY-MM-DD HH:MM:SS')의 HH:MM:SS — 형식이 다르면 ""."""
    return value[11:19] if isinstance(value, str) and len(value) >= 19 else ""


def _names(labels: dict) -> tuple[str, str]:
    """(사용자 이름, 캐릭터 이름) — 지금 설정의 이름, 비었으면 일반 이름표."""
    user = str(server_config.LLM.LLM_USER_NAME or "").strip() or labels["user"]
    character = str(server_config.LLM.LLM_CHARACTER_NAME or "").strip() or labels["character"]
    return user, character


def _md_inline(text: str) -> str:
    """Markdown 글 속의 태그처럼 보이는 '<'를 백슬래시로 막는다(HTML로 해석되지 않게)."""
    return _MD_TAG.sub(lambda _m: "\\<", text)


def _md_line(line: str) -> str:
    """Markdown 한 줄 — 줄머리의 모양 글자(제목·인용·목록 등)와 태그처럼 보이는 '<'를 백슬래시로 막아 글자 그대로 보이게 한다."""
    line = _MD_ORDERED.sub(lambda m: m.group(1) + "\\" + m.group(2), _md_inline(line), count=1)
    return _MD_LINE_START.sub(lambda m: m.group(1) + "\\" + m.group(2), line, count=1)


def _md_block(text: str) -> str:
    """여러 줄 글 → 줄바꿈이 그대로 보이는 Markdown(줄 끝 두 칸 = 강제 줄바꿈)."""
    return "  \n".join(_md_line(line) for line in str(text).splitlines())


def _title(labels: dict) -> str:
    """파일 제목 — "대화 기록 — 캐릭터 이름"(캐릭터 이름이 비었으면 제목만)."""
    name = str(server_config.LLM.LLM_CHARACTER_NAME or "").strip()
    return f"{labels['title']} — {name}" if name else labels["title"]


def render_md(entries: _Entries, meta: dict, labels: dict):
    """Markdown 조각을 차례로 낸다 — 머리(제목·내보낸 시각·범위·프로그램) → 날짜별 묶음(그 안에서 대화가 바뀔 때마다 대화 머리) → 건수."""
    user, character = _names(labels)
    yield (f"# {_md_inline(_title(labels))}\n\n- {labels['exported_at']}: {meta['exported_at']}\n"
           f"- {labels['range']}: {meta['range_text']}\n- {labels['program']}: OpenMascotAI {meta['app_version']}\n\n")
    current, session = None, _NO_SESSION
    for e in entries:
        date = _date_of(e)
        out = []
        if date != current:
            out.append(f"## {_date_heading(date, labels)}\n\n")
            current, session = date, _NO_SESSION      # 날짜가 바뀌면 대화 머리도 다시 넣는다
        if e["session_id"] != session:
            session = e["session_id"]
            out.append(f"### {_md_inline(_session_heading(e, entries, labels))}\n\n")
        if e["kind"] == "background":
            out.append(f"*{e['note']}*\n\n")
        else:
            out.append(f"**{_md_line(user)}** · {_clock(e['user_time'])}\n\n")
            if e["user"]:
                out.append(f"{_md_block(e['user'])}\n\n")
        out.append(f"**{_md_line(character)}** · {_clock(e['assistant_time'])}\n\n")
        if e["assistant"]:
            out.append(f"{_md_block(e['assistant'])}\n\n")
        if e["tools"]:
            out.append(f"> {labels['tools']}: {_md_inline('; '.join(e['tools']))}\n\n")
        if e["interrupted"]:
            out.append(f"*({labels['interrupted']})*\n\n")
        yield "".join(out)
    if entries.count == 0 and not entries.failed:
        yield f"*{labels['empty']}*\n\n"
    if entries.failed:
        yield f"*({labels['error']})*\n\n"
    yield labels["count"].format(entries.count) + "\n"


def _txt_said(clock: str, name: str, text: str) -> str:
    """텍스트 한 발화 — "[시각] 이름: 첫 줄" + 이어지는 줄은 네 칸 들여쓰기."""
    lines = str(text).splitlines() or [""]
    head = f"[{clock}] {name}: {lines[0]}" if clock else f"{name}: {lines[0]}"
    return "\n".join([head, *("    " + line for line in lines[1:])])


def render_txt(entries: _Entries, meta: dict, labels: dict):
    """텍스트 조각을 차례로 낸다 — 머리 → 날짜 구분선별 발화(그 안에서 대화가 바뀔 때마다 대화 구분선) → 건수."""
    user, character = _names(labels)
    yield (f"{_title(labels)}\n{labels['exported_at']}: {meta['exported_at']}\n"
           f"{labels['range']}: {meta['range_text']}\n{labels['program']}: OpenMascotAI {meta['app_version']}\n\n")
    current, session = None, _NO_SESSION
    for e in entries:
        date = _date_of(e)
        out = []
        if date != current:
            out.append(f"===== {_date_heading(date, labels)} =====\n\n")
            current, session = date, _NO_SESSION      # 날짜가 바뀌면 대화 구분선도 다시 넣는다
        if e["session_id"] != session:
            session = e["session_id"]
            out.append(f"--- {_session_heading(e, entries, labels)} ---\n\n")
        lines =[f"({e['note']})"] if e["kind"] == "background" else [_txt_said(_clock(e["user_time"]), user, e["user"])]
        lines.append(_txt_said(_clock(e["assistant_time"]), character, e["assistant"]))
        if e["tools"]:
            lines.append(f"    ({labels['tools']}: {'; '.join(e['tools'])})")
        if e["interrupted"]:
            lines.append(f"    ({labels['interrupted']})")
        out.append("\n".join(lines) + "\n\n")
        yield "".join(out)
    if entries.count == 0 and not entries.failed:
        yield f"({labels['empty']})\n\n"
    if entries.failed:
        yield f"({labels['error']})\n\n"
    yield labels["count"].format(entries.count) + "\n"


def render_json(entries: _Entries, meta: dict, labels: dict):
    """JSON 조각을 차례로 낸다 — 머리 필드 → entries 배열(한 줄에 한 항목) → count(읽다가 멈췄으면 error도)."""
    user = str(server_config.LLM.LLM_USER_NAME or "").strip()
    character = str(server_config.LLM.LLM_CHARACTER_NAME or "").strip()
    lo, hi = meta["range"].bounds
    head = {"format": JSON_FORMAT_NAME, "version": JSON_FORMAT_VERSION, "exported_at": meta["exported_at"],
            "app_version": meta["app_version"], "language": meta["lang"], "character_name": character,
            "user_name": user, "range": {"from": None if lo is None else lo[1], "to": None if hi is None else hi[1]},
            "session_id": meta["range"].session_id}
    yield "{\n" + "".join(f"  {json.dumps(k)}: {json.dumps(v, ensure_ascii=False)},\n" for k, v in head.items())
    yield '  "entries": ['
    first = True
    for e in entries:
        yield ("\n    " if first else ",\n    ") + json.dumps(e, ensure_ascii=False)
        first = False
    yield ("\n  ],\n" if not first else "],\n")
    if entries.failed:
        yield f'  "error": {json.dumps(labels["error"], ensure_ascii=False)},\n'
    yield f'  "count": {entries.count}\n}}\n'


_RENDERERS = {"md": render_md, "txt": render_txt, "json": render_json}


def filename(fmt: str, now: dt.datetime) -> str:
    """내려받을 파일 이름 — openmascotai-chat-YYYYMMDD-HHMMSS.확장자(내보낸 시각, ASCII만)."""
    return f"openmascotai-chat-{now:%Y%m%d-%H%M%S}.{FORMATS[fmt][1]}"


def stream(fmt: str, rng: ExportRange, lang: str, now: dt.datetime):
    """내보내기 파일 바이트를 조각으로 낸다(UTF-8) — StreamingResponse가 워커 스레드에서 돌린다(DB 쪽 읽기는 블로킹)."""
    labels = labels_for(lang)
    meta = {"exported_at": now.strftime("%Y-%m-%d %H:%M:%S"), "app_version": __version__, "lang": lang,
            "range": rng, "range_text": range_text(rng, labels)}
    entries = _Entries(iter_rows(rng), lang)
    for chunk in _RENDERERS[fmt](entries, meta, labels):
        yield chunk.encode("utf-8")
