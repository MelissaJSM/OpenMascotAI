# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/jarvis_tools.py
# 자비스 모드 도구 카탈로그(단일 출처) — 도구 정의·카테고리 필터·위험등급·툴콜 파싱·토큰 추정.
# 클라이언트는 여기 이름으로만 디스패치한다(정의를 따로 들지 않는다). 스펙 §4·§5·§6.1.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import copy
import json
import os
import re
import uuid
import zlib
from dataclasses import dataclass, field
from typing import Any, Callable, Dict, List, Optional, Tuple

# 설정 탭의 '도구 허용' 토글 단위. 꺼진 카테고리의 도구는 프롬프트에서 빠진다.
CATEGORIES = [
    "app", "window", "system", "display", "file", "web", "shell", "media",
    "input", "timer", "clipboard", "notes", "screen", "self", "network",
]
# 기본 허용값 — shell만 OFF.
DEFAULT_ALLOW = {c: (c != "shell") for c in CATEGORIES}

# 확인(confirm) 그룹 — 설정 탭의 '한 번 더 묻기' 토글 단위.
RISK_GROUPS = ["powershell", "power", "recycle", "force_kill", "file_overwrite", "input", "app_exit",
               "mascot_mode", "alias_register"]

MAX_OUTPUT_CHARS = 2000
# 루틴(routine) 한 개의 단계 상한 — 클라 RoutineStore와 같아야 하고, 서버는 routine 호출을 이 배수만큼 기다린다.
ROUTINE_MAX_STEPS = 10


@dataclass(frozen=True)
class ToolSpec:
    name: str
    category: str
    description: str
    parameters: Dict[str, Any] = field(default_factory=dict)   # JSON Schema properties
    required: Tuple[str, ...] = ()
    risk_group: Optional[str] = None                            # 고정 confirm 그룹
    dynamic_risk: Optional[Callable[[dict], Optional[str]]] = None  # 인자에 따른 그룹
    server_side: bool = False                                   # True면 서버가 직접 실행(클라 왕복 없음)


def _s(desc: str = "", enum: Optional[List[str]] = None) -> dict:
    d: Dict[str, Any] = {"type": "string"}
    if desc: d["description"] = desc
    if enum: d["enum"] = enum
    return d


def _i(desc: str = "", minimum: Optional[int] = None, maximum: Optional[int] = None) -> dict:
    d: Dict[str, Any] = {"type": "integer"}
    if desc: d["description"] = desc
    if minimum is not None: d["minimum"] = minimum
    if maximum is not None: d["maximum"] = maximum
    return d


def _b(desc: str = "") -> dict:
    d: Dict[str, Any] = {"type": "boolean"}
    if desc: d["description"] = desc
    return d


def _arr_s(desc: str = "") -> dict:
    d: Dict[str, Any] = {"type": "array", "items": {"type": "string"}}
    if desc: d["description"] = desc
    return d


def _close_app_risk(args: dict) -> Optional[str]:
    return "force_kill" if args.get("force") is True else None


# 셸 호스트(인자 있음)·스크립트 실행은 run_powershell과 같은 위험 — 클라이언트 AppAliases와 같은 규칙.
_SHELL_HOSTS = {
    "cmd", "powershell", "pwsh", "wt", "wscript", "cscript",
    "mshta", "rundll32", "regsvr32", "msiexec", "bash", "wsl",
    "파워셸", "명령 프롬프트", "터미널",
}
_SCRIPT_EXTS = (".bat", ".cmd", ".ps1", ".vbs", ".js", ".wsf")


def _launch_risk(args: dict) -> Optional[str]:
    name = str(args.get("name_or_path") or "").strip().lower()
    if not name:
        return None
    if name.endswith(_SCRIPT_EXTS):
        return "powershell"
    # 셸 호스트(또는 그 바로가기)·.lnk(대상 불명)에 인자를 붙이면 run_powershell과 같은 위험
    if args.get("args") and (_is_shell_host(name) or name.endswith(".lnk")):
        return "powershell"
    # 탐색기는 폴더 열기가 일상이라 자유 — 인자가 실행파일·스크립트일 때만 위험
    if _is_explorer(name) and _args_executable(args.get("args")):
        return "powershell"
    return None


# 실행 파일·바로가기 — 기본 앱으로 "열기"만 해도 실행되므로 스크립트와 같은 위험(클라이언트 AppAliases.IsExecutableFile 미러).
_EXEC_EXTS = _SCRIPT_EXTS + (".exe", ".com", ".msi", ".scr", ".lnk")
_EXPLORER_NAMES = {"explorer", "탐색기", "파일 탐색기"}


def _is_explorer(name: str) -> bool:
    base = os.path.splitext(os.path.basename(name.replace("\\", "/")))[0].strip().lower()
    return base in _EXPLORER_NAMES


def _args_executable(args_val) -> bool:
    a = str(args_val or "").strip().strip('"').strip("'").lower()
    return a.endswith(_EXEC_EXTS)


def _is_shell_host(name: str) -> bool:
    """기본 이름이 셸 호스트이거나, 시작메뉴 바로가기 이름처럼 셸 호스트 단어를 품고 있으면 True
    ("Windows PowerShell", "Command Prompt", "터미널")."""
    base = os.path.splitext(os.path.basename(name.replace("\\", "/")))[0].strip().lower()
    if base in _SHELL_HOSTS:
        return True
    words = set(base.replace("-", " ").replace("_", " ").split())
    return bool(words & _SHELL_HOSTS) or ("command" in words and "prompt" in words)


def _open_risk(args: dict) -> Optional[str]:
    """open_path / play_file: 실행 파일·스크립트를 열면 run_powershell과 같은 위험."""
    path = str(args.get("path") or "").strip().lower()
    return "powershell" if path.endswith(_EXEC_EXTS) else None


def _open_with_risk(args: dict) -> Optional[str]:
    """open_with: 앱이 셸 호스트이거나(인자=path) 대상이 실행 파일·스크립트면 powershell 위험."""
    app = str(args.get("app") or "").strip().lower()
    if app and (_is_shell_host(app) or app.endswith(_SCRIPT_EXTS) or app.endswith(".lnk")):
        return "powershell"
    return _open_risk(args)


# 앱 종료·재시작은 되돌릴 수 없고(어시스턴트로는 복구 불가) 결과 보고도 못 하므로 항상 확인한다.
_APP_EXIT_ACTIONS = {"quit", "restart"}
# 캐릭터 교체·생각 모드·관찰 모드는 되돌릴 수 있지만 어시스턴트 자신의 동작 방식을 바꾼다 — 한 번 묻는다.
# toggle_observe는 처음에 "DesktopObserver만 켜고 끄며 음성으로 되돌릴 수 있다"는 이유로 무확인이었으나,
# 실사용 로그에서 의도치 않은 모드 전환 확인(2026-09-01): 사용자가 자기 행동을 서술한 문장
# ("이번엔 자비스모드를 켰어. 키고서 일반대화가 되는지 테스트…")을 모델이 명령으로 읽고
# toggle_observe(on)을 실행 — 확인 패널 없이 관찰(리얼톡) 모드가 조용히 켜졌다. 판단을 뒤집어 mascot_mode에 넣는다.
_MASCOT_MODE_ACTIONS = {"set_character", "toggle_think", "toggle_observe"}


def _mascot_risk(args: dict) -> Optional[str]:
    act = str(args.get("action") or "").strip().lower()
    if act in _APP_EXIT_ACTIONS:
        return "app_exit"
    if act in _MASCOT_MODE_ACTIONS:
        return "mascot_mode"
    return None


def _routine_risk(args: dict) -> Optional[str]:
    """save·delete는 별칭 등록과 같은 확인 그룹. run은 클라 러너가 단계별 위험을 모아 한 번 묻는다(서버는 safe)."""
    act = str(args.get("action") or "").strip().lower()
    return "alias_register" if act in ("save", "delete") else None


def _write_risk(args: dict) -> Optional[str]:
    # 덮어쓰기 여부는 파일 존재를 아는 클라이언트가 최종 판정(스펙 §5). append면 확인 불필요.
    return None if args.get("append") is True else "file_overwrite"


LEVEL = _i("0-100", 0, 100)
REPEAT = _s("none|daily|weekdays|weekly", enum=["none", "daily", "weekdays", "weekly"])
PATH = _s("file or folder path; ~, %ENV%, desktop-relative allowed")
TITLE = _s("window title substring (case-insensitive)")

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
    ToolSpec("set_mute", "system", "Mute or unmute master volume", {"on": _b()}, ("on",)),
    ToolSpec("set_app_volume", "system", "Set volume of one app in the mixer",
             {"app": _s("process name"), "level": LEVEL}, ("app", "level")),
    ToolSpec("set_audio_output", "system", "Switch the default speaker/headset output by (partial) device name; empty device lists outputs",
             {"device": _s("partial name, e.g. 헤드셋, Realtek")}),
    ToolSpec("power", "system", "Lock/sleep/hibernate/shutdown/restart/sign out",
             {"action": _s(enum=["lock", "sleep", "hibernate", "shutdown", "restart", "sign_out"]),
              "delay_sec": _i("delay before shutdown/restart", 0, 3600)},
             # 잠금 포함 전 동작 power 확인 — 구현 초기의 lock 무확인 예외는 설정 탭 문구·체크리스트와
             # 어긋났고 실측 제보(2026-08-28: 묻지 않고 잠김)로 제거(클라 SystemTools와 파리티).
             ("action",), risk_group="power"),
    ToolSpec("cancel_shutdown", "system", "Cancel a pending shutdown/restart"),
    ToolSpec("get_system_info", "system", "CPU/RAM/GPU/VRAM/disk/battery/uptime summary"),
    ToolSpec("get_battery", "system", "Battery percent, charging state, estimate"),
    ToolSpec("empty_recycle_bin", "system", "Empty the recycle bin", risk_group="recycle"),
    ToolSpec("open_settings_page", "system", "Open a Windows Settings page",
             {"page": _s("alias e.g. display, sound, bluetooth, network, update, apps, privacy, night_light, or ms-settings: uri")},
             ("page",)),
    ToolSpec("toggle_dark_mode", "system", "Switch Windows app/system theme", {"on": _b("true=dark")}, ("on",)),
    ToolSpec("set_wallpaper", "system", "Set desktop wallpaper from an image path", {"path": PATH}, ("path",)),
    # ── 4.4 display ───────────────────────────────────────────────────────────
    ToolSpec("set_brightness", "display", "Set screen brightness (laptops/supported monitors)", {"level": LEVEL}, ("level",)),
    ToolSpec("turn_off_display", "display", "Turn the display off (any input wakes it)"),
    ToolSpec("set_night_light", "display", "Turn Night light on/off", {"on": _b()}, ("on",)),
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
    ToolSpec("rename", "file", "Rename a file or folder", {"path": PATH, "new_name": _s()}, ("path", "new_name")),
    # 덮어쓰기 확인은 대상 존재 여부를 아는 클라이언트가 판정 — 서버는 risk_group 없음
    ToolSpec("copy", "file", "Copy a file/folder (overwrite asks confirmation)",
             {"src": PATH, "dst": PATH}, ("src", "dst"), risk_group=None),
    ToolSpec("move", "file", "Move a file/folder (overwrite asks confirmation)",
             {"src": PATH, "dst": PATH}, ("src", "dst"), risk_group=None),
    ToolSpec("move_to_recycle_bin", "file", "Send a file/folder to the recycle bin (no permanent delete)",
             {"path": PATH}, ("path",), risk_group="recycle"),
    ToolSpec("zip", "file", "Zip files/folders into an archive", {"paths": _arr_s(), "dst": PATH}, ("paths", "dst")),
    ToolSpec("unzip", "file", "Extract a zip archive", {"src": PATH, "dst": PATH}, ("src",)),
    ToolSpec("recent_files", "file", "Recently used files", {"max": _i("default 20", 1, 50)}),
    # ── 4.6 web ───────────────────────────────────────────────────────────────
    ToolSpec("open_url", "web", "Open a URL in the default browser", {"url": _s()}, ("url",)),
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
             {"cmd": _s()}, ("cmd",), risk_group="powershell"),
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
    ToolSpec("send_hotkey", "input", "Press a key combo like ctrl+s, alt+f4, win+d",
             {"keys": _s(), "window": TITLE}, ("keys",), risk_group="input"),
    ToolSpec("press_key", "input", "Press a single key like enter, esc, f5",
             {"key": _s()}, ("key",), risk_group="input"),
    # ── 4.10 timer ────────────────────────────────────────────────────────────
    ToolSpec("set_timer", "timer", "Start a countdown; the character announces when it ends",
             {"seconds": _i("", 1, 86400), "label": _s()}, ("seconds",)),
    ToolSpec("set_alarm", "timer", "Set an alarm at HH:MM today/tomorrow; repeat for recurring",
             {"time": _s("HH:MM"), "label": _s(), "repeat": REPEAT}, ("time",)),
    ToolSpec("add_reminder", "timer", "Remind at a date-time (persists across restarts); repeat for recurring",
             {"datetime": _s("YYYY-MM-DD HH:MM"), "text": _s(), "repeat": REPEAT}, ("datetime", "text")),
    ToolSpec("start_pomodoro", "timer",
             "Start a pomodoro (focus/break cycles, each switch announced); cancel via cancel_timer('포모도로')",
             {"work_min": _i("default 25", 1, 180), "break_min": _i("default 5", 1, 60), "cycles": _i("default 4", 1, 12)}),
    ToolSpec("list_timers", "timer", "List active timers, alarms, reminders"),
    ToolSpec("cancel_timer", "timer", "Cancel a timer/alarm/reminder by id or label", {"id_or_label": _s()}, ("id_or_label",)),
    ToolSpec("notify", "timer", "Show a Windows toast notification", {"title": _s(), "text": _s()}, ("text",)),
    ToolSpec("get_datetime", "timer", "Current date, time, weekday"),
    # ── 4.11 clipboard ────────────────────────────────────────────────────────
    ToolSpec("get_clipboard_text", "clipboard", "Read clipboard text"),
    ToolSpec("set_clipboard_text", "clipboard", "Put text on the clipboard", {"text": _s()}, ("text",)),
    ToolSpec("clipboard_history", "clipboard", "Recent clipboard history (Win+V)", {"max": _i("", 1, 25)}),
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
    ToolSpec("ocr_active_window", "screen", "Extract text from the active window (OCR, max 2000 chars)"),
    # ── 4.14 self (the mascot itself) ─────────────────────────────────────────
    ToolSpec("mascot", "self", "Control the mascot app itself (quit/restart close or relaunch the app)",
             {"action": _s(enum=["open_settings", "open_tab", "toggle_observe", "toggle_think",
                                 "hide", "show", "move_to", "set_character", "open_log",
                                 "quit", "restart"]),
              "value": _s("tab name / on|off / corner / character name")},
             ("action",), dynamic_risk=_mascot_risk),
    ToolSpec("mascot_status", "self", "Observe mode, TTS, character, server connection status"),
    ToolSpec("undo_last", "self",
             "Undo the last action(s) done this session — call it directly when the user says 취소/되돌려 (no need to ask which)",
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
    ToolSpec("speed_test_open", "network", "Open fast.com speed test"),
]

_BY_NAME: Dict[str, ToolSpec] = {s.name: s for s in CATALOG}

# 서버가 직접 실행하는 도구 — 나머지(94개)는 클라이언트가 구현·실행한다.
# 카탈로그는 96개지만 클라이언트 디스패처가 아는 이름은 94개다(이 둘은 클라로 내려가지 않는다).
SERVER_TOOLS = {s.name for s in CATALOG if s.server_side}

# 일반 채팅(자비스 OFF) 턴에 싣는 도구 — 서버 실행 도구 2개, 이 순서 고정(스펙 2026-09-02 §2-1).
WEB_TOOL_NAMES: Tuple[str, ...] = ("web_search", "read_webpage")


def get_tool(name: str) -> Optional[ToolSpec]:
    return _BY_NAME.get(name)


def _allowed_categories(settings: dict) -> set:
    return {c for c in CATEGORIES if bool(settings.get(f"allow_{c}", DEFAULT_ALLOW[c]))}


def category_allowed(name: str, settings: Optional[dict]) -> bool:
    """도구의 카테고리가 이번 턴 설정에서 허용됐는지. 꺼진 카테고리의 도구는 애초에
    프롬프트에 없지만(build_tools), 서버 실행 도구는 왕복 없이 바로 돌기 때문에 방어적으로 한 번 더 본다."""
    spec = get_tool(name)
    if spec is None:
        return False
    return spec.category in _allowed_categories(settings or {})


def _to_openai(spec: ToolSpec) -> dict:
    # LEVEL/PATH/TITLE 등은 여러 ToolSpec이 같은 dict 객체를 공유하므로 깊은 복사로 끊어준다.
    params: Dict[str, Any] = {"type": "object", "properties": copy.deepcopy(spec.parameters)}
    if spec.required:
        params["required"] = list(spec.required)
    return {"type": "function",
            "function": {"name": spec.name, "description": spec.description, "parameters": params}}


# 저장된 루틴 이름을 routine 도구 설명에 붙일 때의 상한 — 이름 10개·전체 200자(토큰 예산 보호).
ROUTINE_NAMES_MAX = 10
ROUTINE_NAMES_MAX_CHARS = 200


def saved_routine_names(settings: Optional[dict]) -> List[str]:
    """클라가 `jarvis.routines`로 실어 보낸 저장 루틴 이름(문자열만, 공백 제거, 중복 제거, 상한)."""
    return _names_from(settings, "routines")


# 설명 끝에 붙이는 (도구, 페이로드 키, 접두) — 루틴 이름·사용자 별칭(앱/사이트). 모델이 사용자가 지은 이름을
# 미리 알아야 "작업 세트 켜줘"·"그 별칭 열어줘"를 맞는 도구로 보낸다(2026-09-11 배터리·4차 스펙 §4).
_DESCRIPTION_INJECTIONS = (
    ("routine", "routines", "Saved"),
    ("launch_app", "app_aliases", "Known"),
    ("open_site", "site_aliases", "Known"),
)


def _names_from(settings: Optional[dict], key: str) -> List[str]:
    raw = (settings or {}).get(key)
    if not isinstance(raw, list):
        return []
    out: List[str] = []
    total = 0
    for item in raw:
        if not isinstance(item, str):
            continue
        name = item.strip().replace("\n", " ")
        if not name or name in out:
            continue
        if len(out) >= ROUTINE_NAMES_MAX or total + len(name) > ROUTINE_NAMES_MAX_CHARS:
            break
        out.append(name)
        total += len(name)
    return out


def build_tools(settings: Optional[dict]) -> List[dict]:
    """jarvis 설정(평면 dict)의 allow_* 토글로 카탈로그를 걸러 OpenAI tools 배열을 만든다.
    저장된 루틴 이름(`routines`)이 오면 routine 도구 설명 끝에 "Saved: a, b"를 붙인다 — 모델이 이름을 모르면
    "작업 세트 켜줘"를 다른 도구로 오해한다(2026-09-11 배터리 실측, LoRA ON/OFF 모두)."""
    settings = settings or {}
    allowed = _allowed_categories(settings)
    injections = {tool: (label, _names_from(settings, key)) for tool, key, label in _DESCRIPTION_INJECTIONS}
    tools = []
    for s in CATALOG:
        if s.category not in allowed:
            continue
        t = _to_openai(s)
        label, names = injections.get(s.name, (None, []))
        if names:
            t["function"]["description"] = s.description + f". {label}: " + ", ".join(names)
        tools.append(t)
    return tools


def build_web_tools() -> List[dict]:
    """일반 채팅용 OpenAI tools 배열 — web_search·read_webpage만. 자비스 카테고리 토글과 무관하다.
    정의 JSON은 build_tools와 같은 _to_openai를 거치므로 데이터셋의 도구 정의와 바이트 단위로 같다."""
    return [_to_openai(_BY_NAME[name]) for name in WEB_TOOL_NAMES]


def risk_for(name: str, args: Optional[dict], settings: Optional[dict]) -> str:
    """서버 측 기본 위험등급. 클라이언트는 이 값과 자기 설정을 다시 대조해 최종 판정한다(스펙 §5).

    - 그룹이 없으면 safe.
    - powershell 그룹은 confirm_master와 무관하게 confirm_powershell(기본 True)만 본다.
    - 나머지 그룹은 confirm_master(기본 True)가 꺼져 있으면 safe, 켜져 있으면 confirm_<group>(기본 True).
    인자는 validate_args를 통과한 값이어야 한다(불리언은 실제 bool만 인정).
    """
    settings = settings or {}
    args = args if isinstance(args, dict) else {}
    spec = get_tool(name)
    if spec is None:
        return "safe"
    group = spec.risk_group
    if spec.dynamic_risk is not None:
        group = spec.dynamic_risk(args) or group
    if group is None:
        return "safe"
    # powershell(임의 코드 실행)·app_exit(앱 종료·재시작, 되돌릴 수 없음)은
    # confirm_master 를 꺼도 각자의 토글만 본다.
    if group in ("powershell", "app_exit"):
        return "confirm" if bool(settings.get(f"confirm_{group}", True)) else "safe"
    if not bool(settings.get("confirm_master", True)):
        return "safe"
    return "confirm" if bool(settings.get(f"confirm_{group}", True)) else "safe"


def _type_ok(value: Any, schema: dict) -> bool:
    t = schema.get("type")
    if t == "string":
        return isinstance(value, str)
    if t == "boolean":
        return isinstance(value, bool)
    if t == "integer":
        if isinstance(value, bool):
            return False
        return isinstance(value, int) or (isinstance(value, float) and value.is_integer())
    if t == "number":
        return isinstance(value, (int, float)) and not isinstance(value, bool)
    if t == "array":
        if not isinstance(value, list):
            return False
        item_schema = schema.get("items") or {}
        return all(_type_ok(v, item_schema) for v in value) if item_schema else True
    return True


def validate_args(name: str, args: Any) -> Optional[str]:
    """카탈로그 스키마로 인자를 가볍게 검증한다. 문제 없으면 None, 있으면 에러 문자열.
    (jsonschema 의존 없이 type/required/enum/min/max만 본다 — 클라 왕복 전에 명백한 오류를 걸러낸다)"""
    spec = get_tool(name)
    if spec is None:
        return f"unknown_tool: {name}"
    if not isinstance(args, dict):
        return "args must be an object"
    for req in spec.required:
        if req not in args or args[req] is None:
            return f"missing required argument: {req}"
    for key, value in args.items():
        schema = spec.parameters.get(key)
        if schema is None or value is None:
            continue  # 모르는 인자는 무시(모델이 덧붙인 잡음), None은 미지정으로 취급
        if not _type_ok(value, schema):
            return f"argument '{key}' has wrong type (expected {schema.get('type')})"
        if "enum" in schema and value not in schema["enum"]:
            return f"argument '{key}' not in enum {schema['enum']}"
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            if "minimum" in schema and value < schema["minimum"]:
                return f"argument '{key}' below minimum {schema['minimum']}"
            if "maximum" in schema and value > schema["maximum"]:
                return f"argument '{key}' above maximum {schema['maximum']}"
    return None


@dataclass
class ToolCall:
    id: str
    name: str
    args: dict
    error: Optional[str] = None   # 인자 JSON 오류 등 — 클라 왕복 없이 tool 메시지로 되돌린다
    extra: Optional[dict] = None  # 프로바이더 확장(Gemini extra_content.google.thought_signature) — 되먹임에 그대로 싣는다


def new_call_id() -> str:
    return uuid.uuid4().hex[:8]


_TOOL_CALL_TAG = re.compile(r"<tool_call>\s*(\{.*?\})\s*</tool_call>", re.DOTALL)


def _coerce_args(raw: Any) -> Tuple[dict, Optional[str]]:
    if raw is None or raw == "":
        return {}, None
    if isinstance(raw, dict):
        return raw, None
    if isinstance(raw, str):
        try:
            parsed = json.loads(raw)
        except json.JSONDecodeError as e:
            return {}, f"invalid JSON arguments: {e.msg}"
        if isinstance(parsed, dict):
            return parsed, None
        return {}, "arguments must be a JSON object"
    return {}, "arguments must be a JSON object"


def _from_obj(obj: dict, call_id: Optional[str] = None) -> Optional[ToolCall]:
    """{"name":..., "arguments"|"parameters": {...}} 형태의 dict 하나를 ToolCall로."""
    name = obj.get("name")
    if not isinstance(name, str) or not name:
        return None
    raw_args = obj.get("arguments", obj.get("parameters"))
    args, err = _coerce_args(raw_args)
    return ToolCall(id=call_id or new_call_id(), name=name, args=args, error=err)


def parse_tool_calls(message: Optional[dict]) -> List[ToolCall]:
    """llama-server 응답 message에서 도구 호출을 뽑는다.
    1) message.tool_calls(OpenAI 포맷, --jinja 네이티브 파싱) 우선
    2) 없으면 content의 <tool_call>{...}</tool_call> 또는 content 전체가 {"name":..,"arguments"|"parameters":..}인 경우 1회 폴백
    평문이면 []."""
    if not message:
        return []
    calls: List[ToolCall] = []
    native = message.get("tool_calls")
    if isinstance(native, list) and native:
        for item in native:
            if not isinstance(item, dict):
                continue
            fn = item.get("function") or {}
            if not isinstance(fn, dict):
                continue
            name = fn.get("name")
            if not isinstance(name, str) or not name:
                continue
            args, err = _coerce_args(fn.get("arguments"))
            extra = item.get("extra_content")
            calls.append(ToolCall(id=str(item.get("id") or new_call_id()), name=name, args=args, error=err,
                                  extra=extra if isinstance(extra, dict) else None))
        return calls

    content = message.get("content")
    if not isinstance(content, str) or not content.strip():
        return []
    for m in _TOOL_CALL_TAG.finditer(content):
        try:
            obj = json.loads(m.group(1))
        except json.JSONDecodeError:
            continue
        if isinstance(obj, dict):
            tc = _from_obj(obj)
            if tc: calls.append(tc)
    if calls:
        return calls
    stripped = content.strip()
    if stripped.startswith("{") and stripped.endswith("}"):
        try:
            obj = json.loads(stripped)
        except json.JSONDecodeError:
            return []
        if isinstance(obj, dict) and isinstance(obj.get("name"), str) and ("arguments" in obj or "parameters" in obj):
            tc = _from_obj(obj)
            if tc: return [tc]
    return []


# ──────────────────────────────────────────────────────────────────────────────
# tool_request.say — 실행 전 한마디 기본 문구
#
# say는 원래 모델이 tool_calls와 함께 낸 평문(content)이다. 그런데 재학습 Qwen LoRA는
# 순수 함수 호출만 내보내 content=''가 되고(실측 2026-08-26, 0/26 — 스펙 부록 D),
# 확인 팝업이 뜨거나 검색이 도는 동안 마스코트가 그냥 침묵한다. 모델이 아무것도 주지
# 않았을 때만 이 표에서 한 줄을 골라 채운다 — **모델이 준 한마디는 절대 덮지 않는다.**
#
# 규칙: 카테고리별 2~3개, 각 20자 이하, 정중체, **호칭 없음**
# (캐릭터마다 멜리사님/오빠로 갈리므로 호칭이 들어가면 다른 캐릭터에서 어색해진다).
# 어떤 줄을 고를지는 call_id 해시로 정한다 — 같은 call_id면 늘 같은 줄(테스트 안정),
# 턴이 바뀌면 call_id가 바뀌어 매번 똑같은 대사를 반복하지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
DEFAULT_SAY: Dict[str, Tuple[str, ...]] = {
    "app":       ("바로 할게요", "지금 열게요", "금방 해드릴게요"),
    "window":    ("바로 할게요", "창 좀 볼게요", "금방 정리할게요"),
    "system":    ("바로 볼게요", "시스템 좀 볼게요", "금방 확인할게요"),
    "display":   ("화면 좀 만질게요", "바로 맞출게요", "금방 조절할게요"),
    "file":      ("파일 좀 볼게요", "파일 찾아볼게요", "바로 처리할게요"),
    "web":       ("확인해 볼게요", "찾아볼게요", "검색해 볼게요"),
    "shell":     ("바로 실행할게요", "조심히 해볼게요", "금방 돌려볼게요"),
    "media":     ("소리 좀 만질게요", "바로 틀게요", "금방 맞출게요"),
    "input":     ("바로 입력할게요", "제가 눌러둘게요", "금방 해둘게요"),
    "timer":     ("적어둘게요", "타이머 맞출게요", "시간 맞춰둘게요"),
    "clipboard": ("적어둘게요", "복사해 둘게요", "잠깐 담아둘게요"),
    "notes":     ("적어둘게요", "메모해 둘게요", "받아 적을게요"),
    "screen":    ("확인해 볼게요", "화면 좀 볼게요", "잠깐 볼게요"),
    "self":      ("바로 바꿀게요", "제 모습 좀 바꿀게요", "금방 할게요"),
    "network":   ("연결 좀 볼게요", "확인해 볼게요", "금방 확인할게요"),
}
# 카탈로그에 없는 이름(모델 환각·구버전 클라이언트)이 와도 예외 없이 무난한 한마디를 준다.
GENERIC_SAY: Tuple[str, ...] = ("잠시만요", "바로 할게요", "금방 할게요")
SAY_MAX_CHARS = 20

# 서버 실행 도구의 도구별 한마디 — 카테고리표(DEFAULT_SAY["web"])보다 우선한다.
# 스트리밍 루프가 모델 평문 없이 web_search를 부르면 이 문구를 chat_segment로 먼저 내보낸다
# (스펙 2026-09-02 §3-2). 결과를 미리 단정하지 않는 형태만 쓴다("찾아볼게요" O, "~래요" X).
TOOL_SAY: Dict[str, Tuple[str, ...]] = {
    "web_search":   ("잠깐 찾아볼게요", "웹에서 확인해 볼게요", "한번 검색해 볼게요",
                     "금방 찾아볼게요", "인터넷에서 찾아볼게요", "잠시 확인해 볼게요"),
    "read_webpage": ("페이지를 좀 읽어볼게요", "내용을 자세히 볼게요", "좀 더 읽어볼게요"),
}


def default_say(name: str, call_id: str = "") -> str:
    """모델이 say를 안 줬을 때 쓸 기본 한마디 — 도구별 표(TOOL_SAY) → 카테고리별 표 순으로 고른다.

    순수 함수이며 예외를 던지지 않는다: 모르는 도구/빈 이름은 GENERIC_SAY로 떨어진다.
    call_id 해시는 zlib.crc32 — 파이썬 내장 hash()는 프로세스마다 시드가 달라
    같은 call_id가 재기동 뒤 다른 줄을 고른다(테스트도 불안정해진다).
    """
    variants = TOOL_SAY.get(name) if isinstance(name, str) else None
    if not variants:
        spec = get_tool(name) if isinstance(name, str) else None
        variants = DEFAULT_SAY.get(spec.category) if spec is not None else None
    if not variants:
        variants = GENERIC_SAY
    key = str(call_id or "").encode("utf-8", "replace")
    return variants[zlib.crc32(key) % len(variants)]


def estimate_tools_tokens(tools: List[dict], tokenizer) -> int:
    """tools 정의가 프롬프트에서 차지할 토큰 수 추정 — 컨텍스트 예산 차감·max_tokens 계산용.
    토크나이저가 없으면 3문자≈1토큰 휴리스틱."""
    if not tools:
        return 0
    text = json.dumps(tools, ensure_ascii=False)
    if tokenizer is not None:
        try:
            return len(tokenizer.encode(text))
        except Exception:
            pass
    return len(text) // 3


def format_args(args: Optional[dict], max_len: int = 80) -> str:
    """도구 인자를 로그용 문자열로 렌더링하고 길이를 자른다(대용량 스크립트 등이
    로그 한 줄을 뒤덮지 않도록). 자를 때는 "..."을 포함해 max_len 이하가 되게 한다."""
    arg_s = ", ".join(f"{k}={v}" for k, v in (args or {}).items())
    if len(arg_s) > max_len:
        arg_s = arg_s[:max_len - 3] + "..."
    return arg_s


# 대화 로그에 붙는 도구 요약 줄의 머리말(단일 출처). Core.memory.facts가 프롬프트 히스토리를
# 만들 때 이 머리말로 시작하는 꼬리 줄을 걷어낸다 — 리터럴을 양쪽에 복제하지 않는다.
TOOL_SUMMARY_PREFIX = "[도구] "


def summarize_calls(results: List[Tuple[str, dict, bool, Optional[str]]]) -> str:
    """대화 로그에 남길 한 줄 요약. results = [(name, args, ok, error), ...]"""
    if not results:
        return ""
    parts = []
    for name, args, ok, error in results:
        arg_s = format_args(args)
        parts.append(f"{name}({arg_s}) " + ("ok" if ok else f"실패({error or 'error'})"))
    return TOOL_SUMMARY_PREFIX + "; ".join(parts)
