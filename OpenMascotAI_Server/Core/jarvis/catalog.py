# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/catalog.py
# 자비스 모드 도구 카탈로그(단일 출처) — 도구 정의·카테고리 필터·위험등급·툴콜 파싱·토큰 추정.
# 클라이언트는 여기 이름으로만 디스패치한다(정의를 따로 들지 않는다). 스펙 §4·§5·§6.1.
# 진입점: schema.py(build_tools/validate_args/risk_for)·say.py(get_tool)가 읽는다. 도구를 추가·수정하면
# 클라 JarvisDispatcher(같은 이름)와 LoRA 데이터셋(서버 실행 도구 설명은 글자 단위 일치)을 함께 본다.
# EN: Single source of truth for the Jarvis tool catalog (ToolSpec list, categories, confirm groups,
#     server-side tool set). schema.py turns it into OpenAI tool JSON and validates arguments;
#     the client dispatches purely by tool name.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Callable, Dict, List, Optional, Tuple

from Core.jarvis.risk import (
    _close_app_risk,
    _dst_code_risk,
    _launch_risk,
    _mascot_risk,
    _open_risk,
    _open_with_risk,
    _rename_risk,
    _routine_risk,
    _write_risk,
)

# 설정 탭의 '도구 허용' 토글 단위. 꺼진 카테고리의 도구는 프롬프트에서 빠진다.
# memory(기억 관리, 보고서 F19)는 서버 실행 도구만 있다 — 클라 허용 목록에 allow_memory 키가 없으면(구 클라) 기본값(켬)을 쓴다.
CATEGORIES = [
    "app", "window", "system", "display", "file", "web", "shell", "media",
    "input", "timer", "clipboard", "notes", "screen", "self", "network", "memory",
]
# 기본 허용값 — shell만 OFF.
DEFAULT_ALLOW = {c: (c != "shell") for c in CATEGORIES}

# 확인(confirm) 그룹 — 설정 탭의 '한 번 더 묻기' 토글 단위.
RISK_GROUPS = ["powershell", "power", "recycle", "force_kill", "file_overwrite", "input", "app_exit",
               "mascot_mode", "alias_register"]

# 도구 결과(output)를 모델에게 되돌릴 때의 글자 상한 — 긴 셸 출력·페이지 본문이 컨텍스트를 삼키지 않게(turn._tool_result_payload).
MAX_OUTPUT_CHARS = 2000
# 루틴(routine) 한 개의 단계 상한 — 클라 RoutineStore와 같아야 하고, 서버는 routine 호출을 이 배수만큼 기다린다.
ROUTINE_MAX_STEPS = 10


@dataclass(frozen=True)
class ToolSpec:
    """도구 한 개의 정의 — 이름·카테고리·모델에게 보여줄 설명·인자 스키마·확인(confirm) 그룹.

    risk_group은 인자와 무관한 고정 그룹, dynamic_risk는 인자를 보고 그룹을 정하는 함수(risk.py)로
    둘 다 있으면 dynamic_risk의 결과가 우선한다(schema.risk_for). frozen이라 CATALOG는 불변이다.
    """
    name: str
    category: str
    description: str
    parameters: Dict[str, Any] = field(default_factory=dict)   # JSON Schema properties
    required: Tuple[str, ...] = ()
    risk_group: Optional[str] = None                            # 고정 confirm 그룹
    dynamic_risk: Optional[Callable[[dict], Optional[str]]] = None  # 인자에 따른 그룹
    server_side: bool = False                                   # True면 서버가 직접 실행(클라 왕복 없음)
    # False면 모델에게 보이지 않는다(schema.build_tools가 뺀다) — 다른 도구로 같은 일을 할 수 있어 프롬프트에서 뺀 도구다
    # (도구 토큰 상한, 점검 2026-11-17). 정의는 남긴다: 저장된 루틴의 단계·지난 기록이 이 이름을 쓰고(routine_schedule은
    # 카탈로그에 없는 단계를 '확인할 수 없음'으로 막는다), 구 클라·안경도 같은 이름으로 실행한다.
    offered: bool = True


def _s(desc: str = "", enum: Optional[List[str]] = None) -> dict:
    """문자열 인자의 JSON Schema 조각. desc·enum은 있을 때만 키를 넣는다(빈 키가 프롬프트 토큰을 먹지 않게)."""
    d: Dict[str, Any] = {"type": "string"}
    if desc: d["description"] = desc
    if enum: d["enum"] = enum
    return d


def _i(desc: str = "", minimum: Optional[int] = None, maximum: Optional[int] = None) -> dict:
    """정수 인자의 JSON Schema 조각. minimum/maximum은 schema.validate_args가 범위 검사에 쓴다."""
    d: Dict[str, Any] = {"type": "integer"}
    if desc: d["description"] = desc
    if minimum is not None: d["minimum"] = minimum
    if maximum is not None: d["maximum"] = maximum
    return d


def _b(desc: str = "") -> dict:
    """불리언 인자의 JSON Schema 조각."""
    d: Dict[str, Any] = {"type": "boolean"}
    if desc: d["description"] = desc
    return d


def _arr_s(desc: str = "") -> dict:
    """문자열 배열 인자의 JSON Schema 조각(창 제목 목록·zip 대상 경로 등)."""
    d: Dict[str, Any] = {"type": "array", "items": {"type": "string"}}
    if desc: d["description"] = desc
    return d


# 여러 도구가 공유하는 인자 스키마 조각 — 같은 dict 객체를 나눠 쓰므로 schema._to_openai가 깊은 복사로 끊는다.
# enum·minimum/maximum이 이미 말하는 값은 description에 다시 적지 않는다(도구 토큰 상한, S9 — 예전 "0-100"·"none|daily|…").
LEVEL = _i("", 0, 100)
# 반복 주기 — 요일을 골라 받으려고 enum을 풀었다(점검 2026-11-17 T3: enum이 넷뿐이라 "월수금"이 평일 전부로, "주말마다"가 토요일만
# 예약됐다). 값 검사는 클라 TimerStore.NormalizeRepeat가 한다(모르는 값은 bad_arg로 되돌아와 모델이 고쳐 부른다).
# 설명에는 요일 철자 일곱 개를 다 적는다 — "days like mon,wed,fri"처럼 예시 하나만 적었더니 "화요일이랑 목요일"에도 그 예시를 그대로 넣었다(실측 3/3).
REPEAT = _s("daily|weekdays|weekends|weekly, or the chosen days from mon,tue,wed,thu,fri,sat,sun")
PATH = _s("file or folder path; ~, %ENV%, desktop-relative allowed")
TITLE = _s("window title substring")
# set_alarm·add_reminder의 선택 인자 — 그 시각에 돌릴 저장 루틴 이름(보고서 F20). 서버가 루틴 정의(jarvis.routine_defs)로
# 확인이 필요한 단계가 없는지 먼저 본다(jarvis/routine_schedule).
ROUTINE = _s()
# remember_fact의 분류 — Core.memory.facts.FACT_CATEGORIES와 글자 단위로 같다(테스트가 지킨다). 여기서 그 모듈을 부르면
# memory.facts → Core.jarvis → catalog 순환이 생겨 값을 옮겨 적는다.
FACT_CATEGORY_ENUM = ["profile", "preference", "relationship", "plan", "event", "other"]

CATALOG: List[ToolSpec] = [
    # ── 4.1 app ───────────────────────────────────────────────────────────────
    ToolSpec("launch_app", "app",
             "Launch an app by alias, Start-menu name, or path (shell/script targets with args need confirmation)",
             {"name_or_path": _s("e.g. notepad, 계산기, chrome, C:\\\\x.exe"), "args": _s("command-line args")},
             ("name_or_path",), dynamic_risk=_launch_risk),
    ToolSpec("close_app", "app", "Close an app gracefully; force=true kills it",
             {"name": _s("process or window name"), "force": _b()}, ("name",), dynamic_risk=_close_app_risk),
    ToolSpec("restart_app", "app", "Close then relaunch an app", {"name": _s()}, ("name",)),
    ToolSpec("list_processes", "app", "Top processes by cpu or memory",
             {"sort": _s(enum=["cpu", "memory"]), "top": _i("default 10", 1, 50)}),
    ToolSpec("kill_process", "app", "Force-kill a process by name or pid", {"name_or_pid": _s()}, ("name_or_pid",),
             risk_group="force_kill"),
    ToolSpec("is_running", "app", "Check whether a process is running", {"name": _s()}, ("name",)),
    # ── 4.2 window ────────────────────────────────────────────────────────────
    ToolSpec("list_windows", "window", "List visible top-level windows (title, process, monitor)"),
    ToolSpec("get_active_window", "window", "Get the focused window"),
    ToolSpec("focus_window", "window", "Bring a window to front", {"title": TITLE}, ("title",)),
    ToolSpec("arrange_window", "window", "Minimize/maximize/restore or snap a window",
             {"title": TITLE,
              "action": _s(enum=["minimize", "maximize", "restore", "left", "right", "center", "fullscreen_off"]),
              "monitor": _i("1-based monitor index", 1, 8)},
             ("title", "action")),
    ToolSpec("close_window", "window", "Close a window (WM_CLOSE)", {"title": TITLE}, ("title",)),
    ToolSpec("close_browser_tab", "window",
             "Close one browser tab whose title contains the text (not the whole browser); empty title lists open tabs",
             {"title": TITLE}),
    ToolSpec("set_always_on_top", "window", "Pin/unpin a window on top", {"title": TITLE, "on": _b()}, ("title", "on")),
    ToolSpec("show_desktop", "window", "Minimize all windows and show the desktop"),
    ToolSpec("snap_layout", "window", "Arrange several windows side by side",
             {"layout": _s(enum=["two_side_by_side", "three_columns"]), "titles": _arr_s("windows in order")},
             ("layout", "titles")),
    # ── 4.3 system ────────────────────────────────────────────────────────────
    ToolSpec("set_volume", "system", "Set master volume", {"level": LEVEL}, ("level",)),
    ToolSpec("get_volume", "system", "Get master volume and mute state"),
    # 스피커와 마이크를 설명에서 가른다(점검 2026-11-17 T2) — 마이크 도구가 없을 때 "마이크 음소거"가 set_mute(스피커)로 가고
    # 캐릭터는 "마이크를 음소거했어요"라고 말했다(실측 10/10).
    ToolSpec("set_mute", "system", "Mute or unmute speaker output", {"on": _b()}, ("on",)),
    ToolSpec("set_mic_mute", "system", "Mute or unmute the microphone", {"on": _b()}, ("on",)),
    ToolSpec("set_app_volume", "system", "Set volume of one app in the mixer",
             {"app": _s("process name"), "level": LEVEL}, ("app", "level")),
    ToolSpec("set_audio_output", "system", "Switch the default speaker/headset output by (partial) device name; empty device lists outputs",
             {"device": _s("partial name, e.g. 헤드셋, Realtek")}),
    ToolSpec("power", "system", "Lock/sleep/hibernate/shutdown/restart/sign out",
             {"action": _s(enum=["lock", "sleep", "hibernate", "shutdown", "restart", "sign_out"]),
              # 상한은 하루(점검 2026-11-17 T1) — 3600일 때 모델이 "2시간 뒤"를 거절하지 않고 한 자리를 줄여 720초(12분)로
              # 넣었다(실측 15/15, 캐릭터는 "2시간 뒤"라고 말함). 확인 창과 결과 글도 사람 단위 시간을 보인다(클라 SystemTools).
              "delay_sec": _i("seconds before shutdown/restart", 0, 86400)},
             # 잠금 포함 전 동작 power 확인 — 구현 초기의 lock 무확인 예외는 설정 탭 문구·체크리스트와
             # 어긋났고 실측 제보(2026-08-28: 묻지 않고 잠김)로 제거(클라 SystemTools와 파리티).
             ("action",), risk_group="power"),
    ToolSpec("cancel_shutdown", "system", "Cancel a pending shutdown/restart"),
    ToolSpec("get_system_info", "system", "CPU/RAM/GPU/VRAM/disk/battery/uptime summary"),
    ToolSpec("get_battery", "system", "Battery percent, charging state, estimate", offered=False),   # get_system_info에 배터리가 있다
    ToolSpec("empty_recycle_bin", "system", "Empty the recycle bin", risk_group="recycle"),
    ToolSpec("open_settings_page", "system", "Open a Windows Settings page",
             {"page": _s("alias e.g. display, sound, bluetooth, network, update, apps, privacy, night_light, or ms-settings: uri")},
             ("page",)),
    ToolSpec("toggle_dark_mode", "system", "Switch Windows app/system theme", {"on": _b("true=dark")}, ("on",)),
    ToolSpec("set_wallpaper", "system", "Set desktop wallpaper from an image path", {"path": PATH}, ("path",)),
    # ── 4.4 display ───────────────────────────────────────────────────────────
    ToolSpec("set_brightness", "display", "Set screen brightness (laptops/supported monitors)", {"level": LEVEL}, ("level",)),
    ToolSpec("turn_off_display", "display", "Turn the display off (any input wakes it)"),
    # set_night_light는 뺐다(S9) — 공개 API가 없어 클라가 늘 설정 페이지만 열고 미지원으로 답했다(open_settings_page night_light로 대신).
    ToolSpec("list_monitors", "display", "List monitors with resolution and primary flag"),
    # ── 4.5 file ──────────────────────────────────────────────────────────────
    ToolSpec("open_path", "file", "Open a file/folder with its default app or Explorer", {"path": PATH}, ("path",),
             dynamic_risk=_open_risk),
    ToolSpec("open_with", "file", "Open a file with a specific app", {"path": PATH, "app": _s()}, ("path", "app"),
             dynamic_risk=_open_with_risk),
    ToolSpec("list_dir", "file", "List a folder (max 200 entries)", {"path": PATH, "pattern": _s("glob like *.pdf")}, ("path",)),
    ToolSpec("find_files", "file", "Find files by NAME pattern (glob) under desktop/documents/downloads or root",
             {"pattern": _s("glob, e.g. *보고서*.docx"), "root": PATH, "max": _i("default 50", 1, 50)}, ("pattern",)),
    ToolSpec("search_in_files", "file",
             "Search text INSIDE files (grep). Use when the user recalls the CONTENT, not the file name",
             {"query": _s("text to find inside files"), "root": PATH,
              "pattern": _s("name filter, e.g. *.md (default: common text files)"),
              "max": _i("default 20", 1, 50)},
             ("query",)),
    ToolSpec("get_file_info", "file", "Size, dates, type of a path", {"path": PATH}, ("path",)),
    ToolSpec("read_text_file", "file", "Read a text file (max 4000 chars)",
             {"path": PATH, "max_chars": _i("", 1, 4000)}, ("path",)),
    ToolSpec("write_text_file", "file", "Write or append text to a file (overwrite asks confirmation)",
             {"path": PATH, "text": _s(), "append": _b()}, ("path", "text"), dynamic_risk=_write_risk),
    ToolSpec("create_folder", "file", "Create a folder", {"path": PATH}, ("path",)),
    # 새 이름이 실행·스크립트 확장자면 확인(부록 S4) — 그 밖은 확인 없음
    ToolSpec("rename", "file", "Rename a file or folder", {"path": PATH, "new_name": _s()}, ("path", "new_name"),
             dynamic_risk=_rename_risk),
    # 덮어쓰기 확인은 대상 존재 여부를 아는 클라이언트가 판정 — 서버는 대상이 실행·스크립트 확장자일 때만 확인(부록 S4)
    ToolSpec("copy", "file", "Copy a file/folder (overwrite asks confirmation)",
             {"src": PATH, "dst": PATH}, ("src", "dst"), dynamic_risk=_dst_code_risk),
    ToolSpec("move", "file", "Move a file/folder (overwrite asks confirmation)",
             {"src": PATH, "dst": PATH}, ("src", "dst"), dynamic_risk=_dst_code_risk),
    ToolSpec("move_to_recycle_bin", "file", "Send a file/folder to the recycle bin (no permanent delete)",
             {"path": PATH}, ("path",), risk_group="recycle"),
    ToolSpec("zip", "file", "Zip files/folders into an archive", {"paths": _arr_s(), "dst": PATH}, ("paths", "dst")),
    ToolSpec("unzip", "file", "Extract a zip archive", {"src": PATH, "dst": PATH}, ("src",)),
    ToolSpec("recent_files", "file", "Recently used files", {"max": _i("default 20", 1, 50)}),
    # 파일 보기(보고서 F21) — 이미지는 클라가 기존 업로드 경로로 올려 image_id를 돌려주고(tool_request), PDF·DOCX는 서버가
    # 가로채 텍스트를 뽑는다(jarvis/file_view). start는 문서의 이어 읽기 위치(글자) — 잘림 표시가 다음 값을 알려 준다.
    # path는 PATH 설명을 싣지 않는다(토큰 상한) — 경로 규칙(~·%ENV%·바탕화면 기준)은 다른 파일 도구와 같고 모델은 그쪽에서 읽는다.
    ToolSpec("view_file", "file", "View an image or read a PDF/DOCX text",
             {"path": _s(), "start": _i("", 0)}, ("path",)),
    # ── 4.6 web ───────────────────────────────────────────────────────────────
    # 속도 측정 힌트 — speed_test_open을 프롬프트에서 뺀 뒤 "인터넷 속도 측정해줘"가 ping으로 갔다(실측 1/2)
    ToolSpec("open_url", "web", "Open a URL in the default browser (speed test: fast.com)", {"url": _s()}, ("url",)),
    ToolSpec("web_search_open", "web", "Open a search results page in the browser",
             {"query": _s(), "engine": _s(enum=["google", "naver", "youtube", "bing", "duckduckgo"])}, ("query",)),
    ToolSpec("open_site", "web", "Open a well-known site by alias",
             {"alias": _s("e.g. youtube, netflix, gmail, github, naver, chatgpt")}, ("alias",)),
    ToolSpec("get_browser_url", "web", "Get the URL and title of the page open in the active browser (then read_webpage to read it)"),
    ToolSpec("register_alias", "web",
             "Register a personal alias for a site URL or app path, when the user asks to remember one",
             {"name": _s("alias the user will say"),
              "target": _s("https:// URL or full app path")},
             ("name", "target"), risk_group="alias_register"),
    # ↓ 서버 실행 도구(server_side=True) — 클라이언트로 tool_request가 내려가지 않는다.
    #   설명·인자·출력 포맷은 재학습 데이터셋과 글자 단위로 일치해야 한다(바꾸면 LoRA를 다시 학습해야 함).
    ToolSpec("web_search", "web",
             "Search the web and return top results (title, url, snippet). Use for current events, "
             "facts you are unsure of, prices, weather, news, or anything that needs up-to-date information",
             {"query": _s("the search query in the language most likely to find good results"),
              "max_results": _i("default 5", 1, 8)}, ("query",), server_side=True),
    ToolSpec("read_webpage", "web",
             "Fetch a web page and return its main text (max 2000 chars) so you can read or summarize it",
             {"url": _s()}, ("url",), server_side=True),
    # ── 4.7 shell (default OFF) ───────────────────────────────────────────────
    ToolSpec("run_powershell", "shell", "Run a PowerShell script (always confirmed; output max 2000 chars)",
             {"script": _s(), "timeout": _i("seconds, default 30", 1, 300)}, ("script",), risk_group="powershell"),
    ToolSpec("run_command", "shell", "Run one cmd.exe command line (always confirmed)",
             {"cmd": _s()}, ("cmd",), risk_group="powershell", offered=False),   # run_powershell로 같은 일을 한다
    # ── 4.8 media ─────────────────────────────────────────────────────────────
    ToolSpec("media_control", "media", "Send a media key",
             {"action": _s(enum=["play_pause", "next", "prev", "stop"])}, ("action",)),
    ToolSpec("get_now_playing", "media", "Currently playing media (title, artist, app)"),
    ToolSpec("play_file", "media", "Play a media file with its default app", {"path": PATH}, ("path",),
             dynamic_risk=_open_risk),
    ToolSpec("open_camera", "media", "Open the Camera app"),
    ToolSpec("open_sound_mixer", "media", "Open the volume mixer"),
    # ── 4.9 input ─────────────────────────────────────────────────────────────
    ToolSpec("type_text", "input", "Type text into the active (or named) window",
             {"text": _s(), "window": TITLE}, ("text",), risk_group="input"),
    ToolSpec("send_hotkey", "input", "Press a key or combo like enter, f5, ctrl+s, alt+f4",
             {"keys": _s(), "window": TITLE}, ("keys",), risk_group="input"),
    ToolSpec("press_key", "input", "Press a single key like enter, esc, f5",
             {"key": _s()}, ("key",), risk_group="input", offered=False),   # send_hotkey가 키 하나도 누른다
    # ── 4.10 timer ────────────────────────────────────────────────────────────
    # repeat(점검 2026-11-17 T3) — "30분마다"가 한 번짜리로 예약됐다. 참이면 같은 길이로 되풀이한다(cancel_timer로 멈춘다).
    ToolSpec("set_timer", "timer", "Start a countdown; the character announces when it ends",
             {"seconds": _i("", 1, 86400), "label": _s(), "repeat": _b("every N seconds until cancelled")}, ("seconds",)),
    ToolSpec("set_alarm", "timer", "Set an alarm at HH:MM today/tomorrow; repeat for recurring; routine runs a saved one then",
             {"time": _s("HH:MM"), "label": _s(), "repeat": REPEAT, "routine": ROUTINE}, ("time",)),
    ToolSpec("add_reminder", "timer",
             "Remind at a date-time (persists across restarts); repeat for recurring; routine runs a saved one then",
             {"datetime": _s("YYYY-MM-DD HH:MM"), "text": _s(), "repeat": REPEAT, "routine": ROUTINE},
             ("datetime", "text")),
    ToolSpec("start_pomodoro", "timer",
             "Start a pomodoro (focus/break cycles, each switch announced); cancel via cancel_timer('포모도로')",
             {"work_min": _i("default 25", 1, 180), "break_min": _i("default 5", 1, 60), "cycles": _i("default 4", 1, 12)}),
    ToolSpec("list_timers", "timer", "List active timers, alarms, reminders"),
    ToolSpec("cancel_timer", "timer", "Cancel a timer/alarm/reminder by id or label", {"id_or_label": _s()}, ("id_or_label",)),
    ToolSpec("notify", "timer", "Show a Windows toast notification", {"title": _s(), "text": _s()}, ("text",)),
    ToolSpec("get_datetime", "timer", "Current date, time, weekday"),
    # 계산(점검 2026-11-17 T5) — 서버가 직접 계산한다(Core/jarvis/calc). 모델이 머리로 한 계산은 실측 14/24였다(D-day 0/6, 큰 곱셈에서
    # 숫자가 끝없이 이어진 출력 1건). 클라 왕복이 없어 안경·홀로그램도 같이 쓴다. 데이터셋에 없는 도구라 글자 계약이 없다.
    ToolSpec("calculate", "timer",
             "Exact math and date arithmetic; use it instead of mental math. e.g. 1234*5678, 378000*15%, "
             "date('2026-12-25')-today(), today()+100",
             {"expression": _s()}, ("expression",), server_side=True),
    # ── 4.11 clipboard ────────────────────────────────────────────────────────
    ToolSpec("get_clipboard_text", "clipboard", "Read clipboard text"),
    ToolSpec("set_clipboard_text", "clipboard", "Put text on the clipboard", {"text": _s()}, ("text",)),
    # clipboard_history는 뺐다(S9) — Win+V 기록은 데스크톱 앱에서 못 읽어 클라가 늘 미지원으로 답했다.
    # ── 4.12 notes ────────────────────────────────────────────────────────────
    ToolSpec("take_note", "notes", "Save a note", {"text": _s(), "title": _s()}, ("text",)),
    ToolSpec("read_notes", "notes", "Search/read saved notes", {"query": _s(), "max": _i("", 1, 20)}),
    ToolSpec("list_notes", "notes", "List saved notes"),
    ToolSpec("delete_note", "notes", "Delete a note (moved to trash folder)", {"id": _s()}, ("id",), risk_group="recycle"),
    ToolSpec("add_todo", "notes", "Add a to-do item", {"text": _s()}, ("text",)),
    ToolSpec("list_todos", "notes", "List to-do items"),
    ToolSpec("complete_todo", "notes", "Mark a to-do done", {"id": _s()}, ("id",)),
    # ── 4.13 screen (read-only vision) ────────────────────────────────────────
    ToolSpec("capture_screen", "screen",
             "Take a screenshot so you can SEE the screen: what is on screen, read/describe UI or text (image is attached next)",
             {"monitor": _i("", 1, 8), "window": TITLE}),
    ToolSpec("save_screenshot", "screen", "Save a screenshot to a file", {"path": PATH}),
    # ocr_active_window는 뺐다(S9) — OCR 엔진을 싣지 않아 클라가 늘 미지원으로 답했다(capture_screen으로 모델이 직접 읽는다).
    # ── 4.14 self (the mascot itself) ─────────────────────────────────────────
    ToolSpec("mascot", "self", "Control the mascot app itself (quit/restart close or relaunch the app)",
             {"action": _s(enum=["open_settings", "open_tab", "toggle_observe", "toggle_think",
                                 "hide", "show", "move_to", "set_character", "open_log",
                                 "quit", "restart"]),
              "value": _s("tab name / on|off / corner / character name")},
             ("action",), dynamic_risk=_mascot_risk),
    ToolSpec("mascot_status", "self", "Observe mode, TTS, character, server connection status"),
    # 설명은 자비스 지시문("'취소'·'되돌려'는 직전에 실제로 한 동작 기준, 대상이 불분명하면 되묻는다")과 맞춘다 — 예전 "(no need to ask
    # which)"는 되묻기를 막아 지시문과 어긋났다(데이터 분석 관찰, 묶음 S12). 직전 동작이 기준이라는 단서는 남긴다.
    ToolSpec("undo_last", "self",
             "Undo the last action(s) done this session — for 취소/되돌려, the action just done",
             {"steps": _i("default 1", 1, 5)}),
    ToolSpec("list_undo", "self", "List actions undo_last can revert"),
    ToolSpec("routine", "self",
             "Saved command sets: save(name; pass last_n=N recent actions or steps), run(name), list, delete(name)",
             {"action": _s(enum=["save", "run", "list", "delete"]),
              "name": _s("routine name the user will say"),
              "steps": {"type": "array", "items": {"type": "object"}, "description": "[{tool, args}] to save (or use last_n)"},
              "last_n": _i("save: how many of the actions just executed to keep (required unless steps given)", 1, ROUTINE_MAX_STEPS)},
             ("action",), dynamic_risk=_routine_risk),
    # ── 4.15 network ──────────────────────────────────────────────────────────
    ToolSpec("get_network_status", "network", "Connection type, SSID, IP, internet reachability"),
    ToolSpec("toggle_wifi", "network", "Turn Wi-Fi on/off", {"on": _b()}, ("on",), risk_group="power"),
    ToolSpec("toggle_bluetooth", "network", "Open Bluetooth settings to turn it on/off (no direct toggle)", {"on": _b()}, ("on",)),
    ToolSpec("ping", "network", "Ping a host 4 times", {"host": _s()}, ("host",)),
    ToolSpec("speed_test_open", "network", "Open fast.com speed test", offered=False),   # open_url로 연다
    # ── 4.16 memory (보고서 F19 — 서버 실행, 기억 서비스 Core/memory/fact_tools) ─────────────
    # 모델이 쓴 사실은 extracted 출처로 저장한다(추출기가 고칠 수 있게). forget_fact는 후보가 여럿이면 지우지 않고 되돌려
    # 모델이 되묻게 하고, 사용자가 직접 적은 기억은 지우지 않는다(관리 패널 안내). 데이터셋에 없는 도구라 글자 계약이 없다.
    # content의 "absolute dates" — 추출기 규칙 3처럼 "내일"을 절대 날짜로 적게 한다(토큰 상한 때문에 설명은 짧게).
    ToolSpec("remember_fact", "memory", "Save a user fact when asked to remember it",
             {"content": _s("absolute dates"), "category": _s(enum=FACT_CATEGORY_ENUM)}, ("content",), server_side=True),
    ToolSpec("forget_fact", "memory", "Forget a saved fact; returns candidates if several match",
             {"query": _s()}, ("query",), server_side=True),
]

# 이름 → ToolSpec 색인. get_tool과 schema.build_web_tools가 쓴다(카탈로그 안에 같은 이름은 없다고 전제).
_BY_NAME: Dict[str, ToolSpec] = {s.name: s for s in CATALOG}

# 서버가 직접 실행하는 도구 — 웹 2개(web_search·read_webpage), 기억 2개(remember_fact·forget_fact), 계산 1개(calculate).
# 나머지(93개)는 클라이언트가 구현·실행한다. 카탈로그는 98개, 그중 모델에게 보이는 것은 94개다(offered=False 4개는 정의만
# 남긴다). view_file은 K10 클라부터, set_mic_mute는 2026-11-17 클라부터다 — 구 클라는 not_implemented로 답한다.
SERVER_TOOLS = {s.name for s in CATALOG if s.server_side}

# 일반 채팅(자비스 OFF) 턴에 싣는 도구 — 서버 실행 도구 2개, 이 순서 고정(스펙 2026-09-02 §2-1).
WEB_TOOL_NAMES: Tuple[str, ...] = ("web_search", "read_webpage")


def get_tool(name: str) -> Optional[ToolSpec]:
    """이름으로 ToolSpec을 찾는다. 카탈로그에 없으면(모델 환각·구버전 클라) None — 예외를 던지지 않는다."""
    return _BY_NAME.get(name)
