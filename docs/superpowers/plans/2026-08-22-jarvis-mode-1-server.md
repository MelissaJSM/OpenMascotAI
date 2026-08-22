# 자비스 모드 ① 서버 구현 플랜 (카탈로그 · LLM 툴콜 루프 · WS 리더/디스패처)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버가 `chat` 요청의 `jarvis` 설정을 받아 도구 카탈로그를 LLM에 주입하고, `tool_calls`가 나오면 클라이언트와 `tool_request`/`tool_result`를 왕복한 뒤 최종 `chat_result`를 내보내는 루프를 완성한다. 모드 OFF 경로는 바이트 단위로 동일하게 유지한다.

**Architecture:** (1) `Core/ai/jarvis_tools.py`가 도구 정의·카테고리 필터·위험등급·툴콜 파싱의 단일 출처. (2) `llm_handler`에 tools/raw_message/extra_prompt_tokens 옵션과 `run_jarvis_turn`을 추가. (3) `Core/server/ws_loop.py`가 WS 연결을 리더 태스크(항상 수신, `tool_result` 즉시 라우팅, 선점 신호)와 디스패처(기존과 같은 순차 처리)로 분리하고 `Core/server/tool_waiter.py`가 `call_id → Future` 대기표를 관리. (4) `handlers/chat.py`가 jarvis 분기에서 LLM → tool_request → tool_result → 재호출 루프를 돈다.

**Tech Stack:** Python 3.13, FastAPI WebSocket, asyncio, llama.cpp `/v1/chat/completions`(OpenAI tools 포맷, `--jinja`), pytest. 작업 디렉터리는 항상 `OpenMascotAI_Server/`, 테스트 실행은 `venv\Scripts\python -m pytest ...`.

**스펙:** `docs/superpowers/specs/2026-08-22-jarvis-mode-design.md` (§3 프로토콜, §4 카탈로그, §5 안전 등급, §6 서버, §8 테스트, §10 충돌 검토)

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| Create `Core/ai/jarvis_tools.py` | `ToolSpec`·`CATALOG`(약 70개)·`CATEGORIES`·`build_tools`·`risk_for`·`validate_args`·`parse_tool_calls`·`estimate_tools_tokens`·`summarize_calls`·`new_call_id` |
| Modify `Core/ai/llm_handler.py` | `_message_text`, `JARVIS_STOP_TOKENS`, `_execute_llm_request(tools, raw_message, extra_prompt_tokens)`, `run_jarvis_turn` |
| Modify `Core/ai/llm_prompts.py` | `JARVIS_SYSTEM_ADDENDUM`, `build_jarvis_chat_messages` |
| Create `Core/server/tool_waiter.py` | `ToolResultWaiter` (연결별 `call_id → Future`, resolve/cancel_all/preempt) |
| Create `Core/server/ws_loop.py` | `run_connection(websocket, client_id)` = 리더 태스크 + 디스패처 태스크 |
| Modify `Core/server/app.py` | `websocket_endpoint`가 `run_connection`을 호출하도록 교체 |
| Modify `Core/server/handlers/chat.py` | `handle_chat(websocket, data, client_id=None)` + jarvis 루프 `_run_jarvis_chat` |
| Modify `Core/server/handlers/__init__.py` | 변경 없음(시그니처 호환) — 확인만 |
| Create `tests/ai/test_jarvis_tools.py`, `tests/ai/test_llm_handler_jarvis.py`, `tests/ai/test_llm_prompts_jarvis.py`, `tests/server/test_tool_waiter.py`, `tests/server/test_ws_loop.py`, `tests/server/test_ws_chat_jarvis.py` | 테스트 |
| Modify `README.md`(서버) | WS 프로토콜에 `tool_request`/`tool_result` 항목 추가 |

모든 명령은 `OpenMascotAI_Server/`에서 실행한다. 사전 확인:

```
venv\Scripts\python -m pytest tests -q -x
```
Expected: `966 passed`(현재 기준; 숫자는 달라질 수 있으나 실패 0).

---

### Task 1: 도구 카탈로그 골격 — `ToolSpec`, `CATEGORIES`, `build_tools` 필터

**Files:**
- Create: `Core/ai/jarvis_tools.py`
- Test: `tests/ai/test_jarvis_tools.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/ai/test_jarvis_tools.py
import json

import pytest

import Core.ai.jarvis_tools as jt


def _names(tools):
    return [t["function"]["name"] for t in tools]


def test_catalog_names_unique_and_categories_known():
    names = [s.name for s in jt.CATALOG]
    assert len(names) == len(set(names)), "도구 이름 중복"
    for spec in jt.CATALOG:
        assert spec.category in jt.CATEGORIES, spec.name
        assert spec.risk_group in (None, *jt.RISK_GROUPS), spec.name
        assert len(spec.description) <= 120, f"{spec.name} 설명이 너무 길다"
        assert isinstance(spec.parameters, dict)
        for req in spec.required:
            assert req in spec.parameters, f"{spec.name}: required {req}가 parameters에 없음"


def test_build_tools_default_settings_excludes_shell_only():
    tools = jt.build_tools({})
    names = _names(tools)
    assert "launch_app" in names
    assert "run_powershell" not in names, "shell 카테고리는 기본 OFF"
    for t in tools:
        assert t["type"] == "function"
        fn = t["function"]
        assert fn["parameters"]["type"] == "object"
        assert "properties" in fn["parameters"]
        json.dumps(t)  # 직렬화 가능


def test_build_tools_respects_allow_flags():
    tools = jt.build_tools({"allow_app": False, "allow_shell": True})
    names = _names(tools)
    assert "launch_app" not in names
    assert "run_powershell" in names


def test_build_tools_every_category_has_at_least_one_tool():
    all_on = {f"allow_{c}": True for c in jt.CATEGORIES}
    names = set(_names(jt.build_tools(all_on)))
    for c in jt.CATEGORIES:
        assert any(s.name in names for s in jt.CATALOG if s.category == c), c
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.ai.jarvis_tools'`

- [ ] **Step 3: 최소 구현 — 모듈 골격 + 전체 카탈로그**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/jarvis_tools.py
# 자비스 모드 도구 카탈로그(단일 출처) — 도구 정의·카테고리 필터·위험등급·툴콜 파싱·토큰 추정.
# 클라이언트는 여기 이름으로만 디스패치한다(정의를 따로 들지 않는다). 스펙 §4·§5·§6.1.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import json
import re
import uuid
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
RISK_GROUPS = ["powershell", "power", "recycle", "force_kill", "file_overwrite", "input"]

MAX_OUTPUT_CHARS = 2000


@dataclass(frozen=True)
class ToolSpec:
    name: str
    category: str
    description: str
    parameters: Dict[str, Any] = field(default_factory=dict)   # JSON Schema properties
    required: Tuple[str, ...] = ()
    risk_group: Optional[str] = None                            # 고정 confirm 그룹
    dynamic_risk: Optional[Callable[[dict], Optional[str]]] = None  # 인자에 따른 그룹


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


def _power_risk(args: dict) -> Optional[str]:
    return None if args.get("action") == "lock" else "power"


def _close_app_risk(args: dict) -> Optional[str]:
    return "force_kill" if args.get("force") else None


def _write_risk(args: dict) -> Optional[str]:
    # 덮어쓰기 여부는 파일 존재를 아는 클라이언트가 최종 판정(스펙 §5). append면 확인 불필요.
    return None if args.get("append") else "file_overwrite"


LEVEL = _i("0-100", 0, 100)
PATH = _s("file or folder path; ~, %ENV%, desktop-relative allowed")
TITLE = _s("window title substring (case-insensitive)")

CATALOG: List[ToolSpec] = [
    # ── 4.1 app ───────────────────────────────────────────────────────────────
    ToolSpec("launch_app", "app", "Launch an app by alias, Start-menu name, or path",
             {"name_or_path": _s("e.g. notepad, 계산기, chrome, C:\\\\x.exe"), "args": _s("command-line args")},
             ("name_or_path",)),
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
    ToolSpec("power", "system", "Lock/sleep/hibernate/shutdown/restart/sign out",
             {"action": _s(enum=["lock", "sleep", "hibernate", "shutdown", "restart", "sign_out"]),
              "delay_sec": _i("delay before shutdown/restart", 0, 3600)},
             ("action",), dynamic_risk=_power_risk),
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
    ToolSpec("open_path", "file", "Open a file/folder with its default app or Explorer", {"path": PATH}, ("path",)),
    ToolSpec("open_with", "file", "Open a file with a specific app", {"path": PATH, "app": _s()}, ("path", "app")),
    ToolSpec("list_dir", "file", "List a folder (max 200 entries)", {"path": PATH, "pattern": _s("glob like *.pdf")}, ("path",)),
    ToolSpec("find_files", "file", "Find files by glob under desktop/documents/downloads or root",
             {"pattern": _s("glob, e.g. *보고서*.docx"), "root": PATH, "max": _i("default 50", 1, 50)}, ("pattern",)),
    ToolSpec("get_file_info", "file", "Size, dates, type of a path", {"path": PATH}, ("path",)),
    ToolSpec("read_text_file", "file", "Read a text file (max 4000 chars)",
             {"path": PATH, "max_chars": _i("", 1, 4000)}, ("path",)),
    ToolSpec("write_text_file", "file", "Write or append text to a file (overwrite asks confirmation)",
             {"path": PATH, "text": _s(), "append": _b()}, ("path", "text"), dynamic_risk=_write_risk),
    ToolSpec("create_folder", "file", "Create a folder", {"path": PATH}, ("path",)),
    ToolSpec("rename", "file", "Rename a file or folder", {"path": PATH, "new_name": _s()}, ("path", "new_name")),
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
    # ── 4.7 shell (default OFF) ───────────────────────────────────────────────
    ToolSpec("run_powershell", "shell", "Run a PowerShell script (always confirmed; output max 2000 chars)",
             {"script": _s(), "timeout": _i("seconds, default 30", 1, 300)}, ("script",), risk_group="powershell"),
    ToolSpec("run_command", "shell", "Run one cmd.exe command line (always confirmed)",
             {"cmd": _s()}, ("cmd",), risk_group="powershell"),
    # ── 4.8 media ─────────────────────────────────────────────────────────────
    ToolSpec("media_control", "media", "Send a media key",
             {"action": _s(enum=["play_pause", "next", "prev", "stop"])}, ("action",)),
    ToolSpec("get_now_playing", "media", "Currently playing media (title, artist, app)"),
    ToolSpec("play_file", "media", "Play a media file with its default app", {"path": PATH}, ("path",)),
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
    ToolSpec("set_alarm", "timer", "Set an alarm at HH:MM today/tomorrow", {"time": _s("HH:MM"), "label": _s()}, ("time",)),
    ToolSpec("add_reminder", "timer", "Remind at a date-time (persists across restarts)",
             {"datetime": _s("YYYY-MM-DD HH:MM"), "text": _s()}, ("datetime", "text")),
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
    ToolSpec("capture_screen", "screen", "Capture the screen so you can look at it (image is attached next)",
             {"monitor": _i("", 1, 8), "window": TITLE}),
    ToolSpec("save_screenshot", "screen", "Save a screenshot to a file", {"path": PATH}),
    ToolSpec("ocr_active_window", "screen", "Extract text from the active window (OCR, max 2000 chars)"),
    # ── 4.14 self (the mascot itself) ─────────────────────────────────────────
    ToolSpec("mascot", "self", "Control the mascot app itself",
             {"action": _s(enum=["open_settings", "open_tab", "toggle_observe", "toggle_tts", "set_tts_volume",
                                 "hide", "show", "move_to", "set_character", "open_log"]),
              "value": _s("tab name / on|off / 0-100 / corner / character name")},
             ("action",)),
    ToolSpec("mascot_status", "self", "Observe mode, TTS, character, server connection status"),
    # ── 4.15 network ──────────────────────────────────────────────────────────
    ToolSpec("get_network_status", "network", "Connection type, SSID, IP, internet reachability"),
    ToolSpec("toggle_wifi", "network", "Turn Wi-Fi on/off", {"on": _b()}, ("on",), risk_group="power"),
    ToolSpec("toggle_bluetooth", "network", "Turn Bluetooth on/off", {"on": _b()}, ("on",), risk_group="power"),
    ToolSpec("ping", "network", "Ping a host 4 times", {"host": _s()}, ("host",)),
    ToolSpec("speed_test_open", "network", "Open fast.com speed test"),
]

_BY_NAME: Dict[str, ToolSpec] = {s.name: s for s in CATALOG}


def get_tool(name: str) -> Optional[ToolSpec]:
    return _BY_NAME.get(name)


def _allowed_categories(settings: dict) -> set:
    return {c for c in CATEGORIES if bool(settings.get(f"allow_{c}", DEFAULT_ALLOW[c]))}


def _to_openai(spec: ToolSpec) -> dict:
    params: Dict[str, Any] = {"type": "object", "properties": dict(spec.parameters)}
    if spec.required:
        params["required"] = list(spec.required)
    return {"type": "function",
            "function": {"name": spec.name, "description": spec.description, "parameters": params}}


def build_tools(settings: Optional[dict]) -> List[dict]:
    """jarvis 설정(평면 dict)의 allow_* 토글로 카탈로그를 걸러 OpenAI tools 배열을 만든다."""
    settings = settings or {}
    allowed = _allowed_categories(settings)
    return [_to_openai(s) for s in CATALOG if s.category in allowed]
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: `4 passed`

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/jarvis_tools.py tests/ai/test_jarvis_tools.py
git commit -m "feat(server): 자비스 도구 카탈로그(ToolSpec·CATALOG·build_tools) — 카테고리 필터"
```

---

### Task 2: 위험등급 계산 `risk_for` · 인자 검증 `validate_args`

**Files:**
- Modify: `Core/ai/jarvis_tools.py`
- Test: `tests/ai/test_jarvis_tools.py`

- [ ] **Step 1: 실패하는 테스트 추가**

```python
# tests/ai/test_jarvis_tools.py 에 추가

@pytest.mark.parametrize("name,args,settings,expected", [
    ("launch_app", {"name_or_path": "notepad"}, {}, "safe"),
    ("move_to_recycle_bin", {"path": "a.txt"}, {}, "confirm"),
    ("move_to_recycle_bin", {"path": "a.txt"}, {"confirm_recycle": False}, "safe"),
    ("move_to_recycle_bin", {"path": "a.txt"}, {"confirm_master": False}, "safe"),
    ("power", {"action": "lock"}, {}, "safe"),
    ("power", {"action": "shutdown"}, {}, "confirm"),
    ("close_app", {"name": "notepad"}, {}, "safe"),
    ("close_app", {"name": "notepad", "force": True}, {}, "confirm"),
    ("close_app", {"name": "notepad", "force": True}, {"confirm_force_kill": False}, "safe"),
    ("write_text_file", {"path": "a.txt", "text": "x"}, {}, "confirm"),
    ("write_text_file", {"path": "a.txt", "text": "x", "append": True}, {}, "safe"),
    ("type_text", {"text": "hi"}, {}, "confirm"),
    ("type_text", {"text": "hi"}, {"confirm_input": False}, "safe"),
    # PowerShell은 마스터가 꺼져도 자기 토글로 독립 제어
    ("run_powershell", {"script": "ls"}, {"confirm_master": False}, "confirm"),
    ("run_powershell", {"script": "ls"}, {"confirm_master": False, "confirm_powershell": False}, "safe"),
    ("toggle_wifi", {"on": False}, {}, "confirm"),
])
def test_risk_for(name, args, settings, expected):
    assert jt.risk_for(name, args, settings) == expected


def test_risk_for_unknown_tool_is_safe():
    assert jt.risk_for("no_such_tool", {}, {}) == "safe"


def test_validate_args_ok_and_errors():
    assert jt.validate_args("set_volume", {"level": 30}) is None
    assert "unknown_tool" in jt.validate_args("nope", {})
    assert "missing" in jt.validate_args("set_volume", {})
    assert "type" in jt.validate_args("set_volume", {"level": "loud"})
    assert "enum" in jt.validate_args("power", {"action": "explode"})
    assert "type" in jt.validate_args("zip", {"paths": "a.txt", "dst": "a.zip"})
    assert jt.validate_args("zip", {"paths": ["a.txt"], "dst": "a.zip"}) is None
    # 정수 필드에 정수형 실수(30.0)는 허용, 불리언은 정수로 취급하지 않음
    assert jt.validate_args("set_volume", {"level": 30.0}) is None
    assert "type" in jt.validate_args("set_volume", {"level": True})
    assert "args must be an object" in jt.validate_args("set_volume", ["x"])
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: FAIL — `AttributeError: module 'Core.ai.jarvis_tools' has no attribute 'risk_for'`

- [ ] **Step 3: 구현 추가** (`build_tools` 아래에 덧붙인다)

```python
def risk_for(name: str, args: Optional[dict], settings: Optional[dict]) -> str:
    """서버 측 기본 위험등급. 클라이언트는 이 값과 자기 설정을 다시 대조해 최종 판정한다(스펙 §5).

    - 그룹이 없으면 safe.
    - powershell 그룹은 confirm_master와 무관하게 confirm_powershell(기본 True)만 본다.
    - 나머지 그룹은 confirm_master(기본 True)가 꺼져 있으면 safe, 켜져 있으면 confirm_<group>(기본 True).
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
    if group == "powershell":
        return "confirm" if bool(settings.get("confirm_powershell", True)) else "safe"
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
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: `22 passed`

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/jarvis_tools.py tests/ai/test_jarvis_tools.py
git commit -m "feat(server): 자비스 위험등급 risk_for·인자 검증 validate_args"
```

---

### Task 3: 툴콜 파싱 `parse_tool_calls` · 토큰 추정 · 요약 · call_id

**Files:**
- Modify: `Core/ai/jarvis_tools.py`
- Test: `tests/ai/test_jarvis_tools.py`

- [ ] **Step 1: 실패하는 테스트 추가**

```python
# tests/ai/test_jarvis_tools.py 에 추가

def test_parse_tool_calls_native_openai_format():
    msg = {"role": "assistant", "content": "",
           "tool_calls": [{"id": "call_1", "type": "function",
                           "function": {"name": "set_volume", "arguments": "{\"level\": 30}"}}]}
    calls = jt.parse_tool_calls(msg)
    assert len(calls) == 1
    c = calls[0]
    assert (c.id, c.name, c.args, c.error) == ("call_1", "set_volume", {"level": 30}, None)


def test_parse_tool_calls_arguments_may_be_dict_and_missing_id_gets_generated():
    msg = {"tool_calls": [{"type": "function", "function": {"name": "get_volume", "arguments": {}}}]}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].name == "get_volume" and calls[0].args == {} and calls[0].id


def test_parse_tool_calls_bad_json_arguments_reports_error():
    msg = {"tool_calls": [{"id": "x", "function": {"name": "set_volume", "arguments": "{level: 30"}}]}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].name == "set_volume" and calls[0].args == {} and "invalid JSON" in calls[0].error


def test_parse_tool_calls_fallback_tool_call_tag_in_content():
    msg = {"content": "좋아요! <tool_call>{\"name\": \"launch_app\", \"arguments\": {\"name_or_path\": \"notepad\"}}</tool_call>"}
    calls = jt.parse_tool_calls(msg)
    assert len(calls) == 1 and calls[0].name == "launch_app" and calls[0].args == {"name_or_path": "notepad"}


def test_parse_tool_calls_fallback_whole_content_json_with_parameters_key():
    msg = {"content": "{\"name\": \"set_volume\", \"parameters\": {\"level\": 10}}"}
    calls = jt.parse_tool_calls(msg)
    assert calls[0].name == "set_volume" and calls[0].args == {"level": 10}


def test_parse_tool_calls_plain_text_returns_empty():
    assert jt.parse_tool_calls({"content": "오늘 기분 좋아요!"}) == []
    assert jt.parse_tool_calls({"content": "{\"mood\": \"happy\"}"}) == []
    assert jt.parse_tool_calls({}) == []


def test_estimate_tools_tokens_with_and_without_tokenizer():
    tools = jt.build_tools({})

    class Tok:
        def encode(self, text):
            return text.split()

    with_tok = jt.estimate_tools_tokens(tools, Tok())
    without = jt.estimate_tools_tokens(tools, None)
    assert with_tok > 0 and without > 0
    assert jt.estimate_tools_tokens([], None) == 0


def test_full_catalog_token_budget_heuristic():
    """전체 ON 기준 tools JSON 크기 가드 — 설명이 늘어나 프롬프트가 비대해지는 회귀를 막는다.
    (토크나이저 없는 환경 — 3문자≈1토큰 휴리스틱, 상한 6500. 실제 토큰은 모델 실측 단계에서 기록; 스펙 §6.2)"""
    all_on = {f"allow_{c}": True for c in jt.CATEGORIES}
    assert jt.estimate_tools_tokens(jt.build_tools(all_on), None) <= 6500


def test_summarize_calls_and_new_call_id():
    s = jt.summarize_calls([
        ("launch_app", {"name_or_path": "notepad"}, True, None),
        ("set_volume", {"level": 30}, False, "denied_by_user"),
    ])
    assert s == "[도구] launch_app(name_or_path=notepad) ok; set_volume(level=30) 실패(denied_by_user)"
    assert jt.summarize_calls([]) == ""
    a, b = jt.new_call_id(), jt.new_call_id()
    assert len(a) == 8 and a != b
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: FAIL — `AttributeError: ... 'parse_tool_calls'`

- [ ] **Step 3: 구현 추가**

```python
@dataclass
class ToolCall:
    id: str
    name: str
    args: dict
    error: Optional[str] = None   # 인자 JSON 오류 등 — 클라 왕복 없이 tool 메시지로 되돌린다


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
            name = fn.get("name")
            if not isinstance(name, str) or not name:
                continue
            args, err = _coerce_args(fn.get("arguments"))
            calls.append(ToolCall(id=str(item.get("id") or new_call_id()), name=name, args=args, error=err))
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


def summarize_calls(results: List[Tuple[str, dict, bool, Optional[str]]]) -> str:
    """대화 로그에 남길 한 줄 요약. results = [(name, args, ok, error), ...]"""
    if not results:
        return ""
    parts = []
    for name, args, ok, error in results:
        arg_s = ", ".join(f"{k}={v}" for k, v in (args or {}).items())
        if len(arg_s) > 80:
            arg_s = arg_s[:77] + "..."
        parts.append(f"{name}({arg_s}) " + ("ok" if ok else f"실패({error or 'error'})"))
    return "[도구] " + "; ".join(parts)
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_jarvis_tools.py -q`
Expected: `31 passed`

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/jarvis_tools.py tests/ai/test_jarvis_tools.py
git commit -m "feat(server): 툴콜 파싱(네이티브·폴백)·토큰 추정·실행 요약·call_id"
```

---

### Task 4: `llm_handler` — `_message_text`, `JARVIS_STOP_TOKENS`, tools/raw_message/extra_prompt_tokens, `run_jarvis_turn`

**Files:**
- Modify: `Core/ai/llm_handler.py` (`LLM_STOP_TOKENS` 아래, `_execute_llm_request` 본문, 파일 끝)
- Test: `tests/ai/test_llm_handler_jarvis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/ai/test_llm_handler_jarvis.py
import Core.ai.llm_handler as llm_handler


def test_message_text_handles_none_list_and_tool_calls():
    assert llm_handler._message_text({"role": "tool", "content": None}) == ""
    assert llm_handler._message_text({"role": "user", "content": "hi"}) == "hi"
    assert llm_handler._message_text({"role": "user", "content": [
        {"type": "image_url", "image_url": {"url": "data:..."}}, {"type": "text", "text": "look"}]}) == "look"
    m = {"role": "assistant", "content": None,
         "tool_calls": [{"function": {"name": "set_volume", "arguments": "{\"level\": 30}"}}]}
    assert "set_volume" in llm_handler._message_text(m) and "30" in llm_handler._message_text(m)


def test_jarvis_stop_tokens_drop_user_prefix_only():
    assert "user:" in llm_handler.LLM_STOP_TOKENS
    assert "user:" not in llm_handler.JARVIS_STOP_TOKENS
    assert "<|tool_response>" in llm_handler.JARVIS_STOP_TOKENS
    assert set(llm_handler.JARVIS_STOP_TOKENS) == set(llm_handler.LLM_STOP_TOKENS) - {"user:"}


def _capture_payload(monkeypatch, reply_message):
    sent = {}

    def fake_call(payload):
        sent.update(payload)
        return {"choices": [{"message": reply_message, "finish_reason": "stop"}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    return sent


def test_execute_without_tools_payload_unchanged(monkeypatch):
    sent = _capture_payload(monkeypatch, {"content": "안녕"})
    out = llm_handler._execute_llm_request([{"role": "user", "content": "hi"}])
    assert out == "안녕"
    assert "tools" not in sent and "tool_choice" not in sent
    assert sent["stop"] == llm_handler.LLM_STOP_TOKENS


def test_execute_with_tools_sets_tools_choice_and_jarvis_stop(monkeypatch):
    tools = [{"type": "function", "function": {"name": "x", "description": "d", "parameters": {"type": "object", "properties": {}}}}]
    sent = _capture_payload(monkeypatch, {"content": "", "tool_calls": [{"id": "1", "function": {"name": "x", "arguments": "{}"}}]})
    msg = llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], tools=tools, raw_message=True)
    assert sent["tools"] == tools and sent["tool_choice"] == "auto"
    assert sent["stop"] == llm_handler.JARVIS_STOP_TOKENS
    assert isinstance(msg, dict) and msg["tool_calls"][0]["function"]["name"] == "x"
    assert msg["content"] == ""


def test_raw_message_strips_reasoning_from_content(monkeypatch):
    _capture_payload(monkeypatch, {"content": "<|channel>thought 생각중<channel|>결과"})
    msg = llm_handler._execute_llm_request([{"role": "user", "content": "hi"}], raw_message=True)
    assert msg["content"] == "결과"


def test_extra_prompt_tokens_reduces_max_tokens(monkeypatch):
    class Tok:
        def encode(self, text):
            return [0] * len(text)

    sent_a, sent_b = {}, {}

    def make(store):
        def fake_call(payload):
            store.update(payload)
            return {"choices": [{"message": {"content": "ok"}}]}
        return fake_call

    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", Tok())
    monkeypatch.setattr(llm_handler, "_call_llama_server", make(sent_a))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 100}])
    monkeypatch.setattr(llm_handler, "_call_llama_server", make(sent_b))
    llm_handler._execute_llm_request([{"role": "user", "content": "x" * 100}], extra_prompt_tokens=500)
    assert sent_b["max_tokens"] < sent_a["max_tokens"]


def test_run_jarvis_turn_uses_chat_slot_and_returns_message(monkeypatch):
    sent = _capture_payload(monkeypatch, {"content": "done"})
    msg = llm_handler.run_jarvis_turn([{"role": "user", "content": "hi"}], tools=[], use_think=False)
    assert msg["content"] == "done"
    assert sent["id_slot"] == llm_handler.SLOT_CHAT
    assert sent["chat_template_kwargs"] == {"enable_thinking": False}
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_llm_handler_jarvis.py -q`
Expected: FAIL — `AttributeError: module 'Core.ai.llm_handler' has no attribute '_message_text'`

- [ ] **Step 3: 구현**

`LLM_STOP_TOKENS` 정의 바로 아래에 추가:

```python
# 자비스(tools 포함) 턴 전용 stop — "user:"는 도구 인자(파일 내용 등)에 흔히 등장해 생성을 끊을 수
# 있으므로 제외한다. 나머지(모델 스페셜 토큰)는 유지. 스펙 §10 충돌 #4.
JARVIS_STOP_TOKENS = [t for t in LLM_STOP_TOKENS if t != "user:"]
```

`_attach_images` 위(또는 아래)에 헬퍼 추가:

```python
def _message_text(m: dict) -> str:
    """토큰 추정용 텍스트. content가 None(tool_calls 메시지)·list(이미지 parts)·str 모두 처리하고,
    assistant의 tool_calls 인자 문자열도 포함한다 — 자비스 루프의 role:tool 메시지에서 " ".join이 깨지던 문제(스펙 §10 충돌 #3)."""
    content = m.get("content")
    if isinstance(content, str):
        text = content
    elif isinstance(content, list):
        text = " ".join(p.get("text", "") for p in content if isinstance(p, dict) and p.get("type") == "text")
    else:
        text = ""
    for tc in m.get("tool_calls") or []:
        fn = (tc or {}).get("function") or {}
        args = fn.get("arguments")
        text += f" {fn.get('name', '')} {args if isinstance(args, str) else json.dumps(args or {}, ensure_ascii=False)}"
    return text
```

파일 상단 import에 `import json` 추가.

`_execute_llm_request` 시그니처와 본문을 아래처럼 바꾼다(기존 줄은 그대로 두고 표시된 부분만 교체):

```python
def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False,
                         json_schema: Optional[dict] = None, temperature: Optional[float] = None,
                         id_slot: int = SLOT_CHAT, tools: Optional[list] = None,
                         raw_message: bool = False, extra_prompt_tokens: int = 0):
    ...
    if GLOBAL_TOKENIZER:
        prompt_text = " ".join(_message_text(m) for m in messages)          # ← 기존 " ".join([m["content"] ...]) 교체
        prompt_tokens = len(GLOBAL_TOKENIZER.encode(prompt_text)) + int(extra_prompt_tokens)   # ← extra 반영
        ...
    else:
        dynamic_max_tokens = int(aligned_context * (0.3 if image_paths else 0.7))
        dynamic_max_tokens = max(dynamic_max_tokens - int(extra_prompt_tokens), MIN_RESPONSE_TOKENS)  # ← extra 반영
        ...

    payload = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_tokens": dynamic_max_tokens,
        "chat_template_kwargs": {"enable_thinking": use_think},
        "stop": JARVIS_STOP_TOKENS if tools else LLM_STOP_TOKENS,           # ← 교체
        "id_slot": id_slot,
    }

    if json_schema:
        payload["json_schema"] = json_schema
    if tools:                                                                # ← 추가
        payload["tools"] = tools
        payload["tool_choice"] = "auto"
    ...
    try:
        with model_lock:
            response = _call_llama_server(payload)

        choice = response["choices"][0]
        message = choice["message"]
        result = (message.get("content") or "").strip()
        if not result and not message.get("tool_calls"):                     # ← tool_calls면 경고 생략
            print(f"⚠️ content가 비어 있습니다 (finish_reason={choice.get('finish_reason')}) "
                  f"— reasoning이 응답 토큰을 소진했을 수 있습니다.")
        result = _strip_reasoning_tags(result)
        if raw_message:                                                      # ← 추가: 루프용 원본 message
            out = dict(message)
            out["content"] = result
            print(f"🔹 LLM 응답(raw): content={result[:80]!r} tool_calls={len(message.get('tool_calls') or [])}")
            return out
        print(f"🔹 LLM 응답: {result}")
        return result
```

파일 끝에 추가:

```python
def run_jarvis_turn(messages: list, tools: list, use_think: bool = False,
                    image_paths: Optional[List[str]] = None, extra_prompt_tokens: int = 0) -> dict:
    """자비스 루프 1스텝 — tools를 포함해 채팅 슬롯으로 호출하고 message dict(content·tool_calls)를 돌려준다.
    tools가 비어 있으면(max_calls 초과 마무리 호출) 일반 채팅과 같은 stop/페이로드를 쓴다."""
    return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT,
                                tools=tools or None, raw_message=True,
                                extra_prompt_tokens=extra_prompt_tokens)
```

- [ ] **Step 4: 통과 확인 + 기존 llm_handler 테스트 회귀**

Run: `venv\Scripts\python -m pytest tests/ai/test_llm_handler_jarvis.py tests/ai/test_llm_handler.py -q`
Expected: 전부 PASS (새 7개 + 기존)

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/llm_handler.py tests/ai/test_llm_handler_jarvis.py
git commit -m "feat(server): llm_handler tools/raw_message/extra_prompt_tokens·_message_text·JARVIS_STOP_TOKENS·run_jarvis_turn"
```

---

### Task 5: `llm_prompts` — `JARVIS_SYSTEM_ADDENDUM` · `build_jarvis_chat_messages`

**Files:**
- Modify: `Core/ai/llm_prompts.py` (파일 끝)
- Test: `tests/ai/test_llm_prompts_jarvis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/ai/test_llm_prompts_jarvis.py
import Core.ai.llm_prompts as llm_prompts


def test_build_jarvis_chat_messages_appends_addendum_to_system_only(monkeypatch):
    base = [{"role": "system", "content": "페르소나"},
            {"role": "user", "content": "이전"}, {"role": "assistant", "content": "답"},
            {"role": "user", "content": "[사용자 메시지]\n메모장 켜줘"}]
    monkeypatch.setattr(llm_prompts, "_build_chat_messages", lambda *a, **k: [dict(m) for m in base])

    out = llm_prompts.build_jarvis_chat_messages("메모장 켜줘", [], "", user_info=None, has_image=False, summary="")
    assert out[0]["role"] == "system"
    assert out[0]["content"].startswith("페르소나")
    assert llm_prompts.JARVIS_SYSTEM_ADDENDUM.strip() in out[0]["content"]
    assert out[1:] == base[1:]


def test_addendum_mentions_core_rules():
    a = llm_prompts.JARVIS_SYSTEM_ADDENDUM
    for kw in ("도구", "호출", "거부", "list_windows"):
        assert kw in a
    assert len(a) < 900, "프롬프트 토큰 절약 — 짧게 유지"
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_llm_prompts_jarvis.py -q`
Expected: FAIL — `AttributeError ... 'build_jarvis_chat_messages'`

- [ ] **Step 3: 구현** (`llm_prompts.py` 끝에 추가)

```python
# ── 자비스 모드 ──────────────────────────────────────────────────────────────
# 자비스 ON일 때만 system 프롬프트 끝에 붙는 짧은 지시. tools 정의는 템플릿이 system 영역에 넣으므로
# 이 문구와 함께 프리픽스로 고정되어 KV 캐시에 남는다(스펙 §6.2). 모드 OFF면 한 글자도 붙지 않는다.
JARVIS_SYSTEM_ADDENDUM = """

[자비스 모드]
- 사용자가 컴퓨터에서 무언가를 해 달라고 하면 말로만 답하지 말고 해당 도구를 호출해 실제로 수행한다.
- 도구 결과를 받은 뒤에는 원문을 그대로 읽지 말고, 평소 말투로 한두 문장으로 결과를 보고한다.
- 실패·거부(denied_by_user)·시간 초과는 숨기지 말고 솔직히 말한다. 거부된 작업은 다시 시도하지 않는다.
- 대상이 불확실하면 list_windows·find_files·list_dir로 먼저 확인한 뒤 실행한다.
- 사용자가 명시하지 않은 삭제·종료·덮어쓰기 같은 파괴적 작업은 하지 않는다.
- 도구가 필요 없는 일반 대화·질문에는 도구를 호출하지 않고 평소처럼 대화한다."""


def build_jarvis_chat_messages(user_input, history_log, emotion, user_info=None, has_image=False, summary=""):
    """일반 채팅 메시지를 그대로 만든 뒤 system 끝에 자비스 지시를 덧붙인다."""
    messages = _build_chat_messages(user_input, history_log, emotion, user_info=user_info,
                                    has_image=has_image, summary=summary)
    if messages and messages[0].get("role") == "system":
        messages[0] = dict(messages[0])
        messages[0]["content"] = f"{messages[0]['content']}{JARVIS_SYSTEM_ADDENDUM}"
    else:
        messages.insert(0, {"role": "system", "content": JARVIS_SYSTEM_ADDENDUM.strip()})
    return messages
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python -m pytest tests/ai/test_llm_prompts_jarvis.py -q`
Expected: `2 passed`

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/llm_prompts.py tests/ai/test_llm_prompts_jarvis.py
git commit -m "feat(server): 자비스 시스템 지시문·build_jarvis_chat_messages"
```

---

### Task 6: `ToolResultWaiter` — 연결별 `call_id → Future`

**Files:**
- Create: `Core/server/tool_waiter.py`
- Test: `tests/server/test_tool_waiter.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/server/test_tool_waiter.py
import asyncio

import pytest

from Core.server.tool_waiter import ToolResultWaiter, ToolTurnPreempted


def test_resolve_delivers_payload_to_waiter():
    async def run():
        w = ToolResultWaiter()
        fut = w.register("c1", "abc")
        assert w.resolve("c1", "abc", {"call_id": "abc", "ok": True, "output": "done"}) is True
        res = await asyncio.wait_for(fut, 1)
        assert res["ok"] is True and res["output"] == "done"
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_resolve_unknown_or_duplicate_is_ignored():
    async def run():
        w = ToolResultWaiter()
        assert w.resolve("c1", "nope", {}) is False
        fut = w.register("c1", "abc")
        assert w.resolve("c1", "abc", {"ok": True}) is True
        assert w.resolve("c1", "abc", {"ok": False}) is False   # 중복/지연 도착 무시
        assert (await fut)["ok"] is True
    asyncio.run(run())


def test_wait_times_out_and_cleans_up():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "abc")
        with pytest.raises(asyncio.TimeoutError):
            await w.wait("c1", "abc", timeout=0.05)
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_cancel_all_cancels_pending_futures_of_that_client_only():
    async def run():
        w = ToolResultWaiter()
        f1 = w.register("c1", "a")
        f2 = w.register("c2", "b")
        w.cancel_all("c1")
        assert f1.cancelled() and not f2.cancelled()
        assert w.pending_count("c1") == 0 and w.pending_count("c2") == 1
    asyncio.run(run())


def test_preempt_raises_tool_turn_preempted_in_waiter():
    async def run():
        w = ToolResultWaiter()
        w.register("c1", "a")

        async def waiter():
            return await w.wait("c1", "a", timeout=5)

        task = asyncio.create_task(waiter())
        await asyncio.sleep(0)
        w.preempt("c1")
        with pytest.raises(ToolTurnPreempted):
            await task
        assert w.pending_count("c1") == 0
    asyncio.run(run())


def test_wait_without_register_raises_key_error():
    async def run():
        w = ToolResultWaiter()
        with pytest.raises(KeyError):
            await w.wait("c1", "zzz", timeout=0.1)
    asyncio.run(run())
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/server/test_tool_waiter.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.server.tool_waiter'`

- [ ] **Step 3: 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/tool_waiter.py
# 자비스 도구 왕복 대기표 — 연결(client_id)별 call_id → asyncio.Future.
# 리더 태스크(ws_loop)가 tool_result를 resolve하고, chat 핸들러가 wait한다. 스펙 §3·§6.1.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
from typing import Dict


class ToolTurnPreempted(Exception):
    """같은 연결에서 새 chat이 들어와 진행 중인 자비스 턴이 선점·취소됨."""


class ToolResultWaiter:
    def __init__(self):
        self._pending: Dict[str, Dict[str, asyncio.Future]] = {}

    def register(self, client_id: str, call_id: str) -> asyncio.Future:
        loop = asyncio.get_event_loop()
        fut: asyncio.Future = loop.create_future()
        self._pending.setdefault(client_id, {})[call_id] = fut
        return fut

    def resolve(self, client_id: str, call_id: str, payload: dict) -> bool:
        """tool_result 도착. 대기 중이 아니거나 이미 끝난 call_id면 False(중복·지연 도착 무시)."""
        fut = self._pending.get(client_id, {}).pop(call_id, None)
        if fut is None or fut.done():
            return False
        fut.set_result(payload)
        return True

    async def wait(self, client_id: str, call_id: str, timeout: float) -> dict:
        """register된 call_id의 결과를 기다린다. 시간 초과면 asyncio.TimeoutError, 선점이면 ToolTurnPreempted."""
        fut = self._pending.get(client_id, {}).get(call_id)
        if fut is None:
            raise KeyError(call_id)
        try:
            return await asyncio.wait_for(asyncio.shield(fut), timeout)
        except asyncio.TimeoutError:
            self._pending.get(client_id, {}).pop(call_id, None)
            if not fut.done():
                fut.cancel()
            raise
        except asyncio.CancelledError:
            if getattr(fut, "_preempted", False):
                raise ToolTurnPreempted()
            raise

    def preempt(self, client_id: str) -> None:
        """새 chat 선점 — 이 연결의 대기 future를 전부 '선점' 표시 후 취소한다."""
        for fut in self._pending.pop(client_id, {}).values():
            if not fut.done():
                fut._preempted = True  # type: ignore[attr-defined]
                fut.cancel()

    def cancel_all(self, client_id: str) -> None:
        """연결 종료 — 대기 future 전부 취소."""
        for fut in self._pending.pop(client_id, {}).values():
            if not fut.done():
                fut.cancel()

    def pending_count(self, client_id: str) -> int:
        return len(self._pending.get(client_id, {}))


# 프로세스 전역 인스턴스 — ws_loop(리더)와 handlers/chat(대기자)이 공유한다.
tool_waiter = ToolResultWaiter()
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python -m pytest tests/server/test_tool_waiter.py -q`
Expected: `6 passed`

- [ ] **Step 5: 커밋**

```bash
git add Core/server/tool_waiter.py tests/server/test_tool_waiter.py
git commit -m "feat(server): ToolResultWaiter — call_id 대기표(resolve/wait/preempt/cancel_all)"
```

---

### Task 7: `ws_loop` — 리더/디스패처 분리, `app.py` 엔드포인트 교체

**Files:**
- Create: `Core/server/ws_loop.py`
- Modify: `Core/server/app.py:273-333` (`websocket_endpoint` 본문)
- Test: `tests/server/test_ws_loop.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/server/test_ws_loop.py
import asyncio
import json
from types import SimpleNamespace

import pytest
from fastapi import WebSocketDisconnect

import Core.server.ws_loop as ws_loop
from Core.server.tool_waiter import tool_waiter


class ScriptedWebSocket:
    """receive_text가 스크립트된 메시지를 차례로 돌려주고, 다 쓰면 WebSocketDisconnect.
    incoming에 'WAIT'를 넣으면 event가 set될 때까지 멈춘다(핸들러 진행 중 수신 시나리오)."""

    def __init__(self, incoming):
        self.incoming = list(incoming)
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")
        self.gate = asyncio.Event()

    async def receive_text(self):
        while self.incoming:
            item = self.incoming.pop(0)
            if item == "WAIT":
                await self.gate.wait()
                self.gate.clear()
                continue
            return json.dumps(item) if not isinstance(item, str) else item
        raise WebSocketDisconnect()

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def loop_env(monkeypatch):
    calls = []
    seen = []
    monkeypatch.setattr(ws_loop.manager, "mark_seen", lambda cid: seen.append(cid))
    monkeypatch.setattr(ws_loop, "get_all_vram_info", lambda: [{"gpu": 0}])

    async def fake_chat(ws, data, client_id=None):
        calls.append(("chat", data.get("text")))
        if data.get("slow"):
            # 진행 중 tool_result 수신 시나리오 — 대기표에 등록하고 리더가 resolve해 주길 기다린다
            tool_waiter.register(client_id, "cid1")
            ws.gate.set()
            res = await tool_waiter.wait(client_id, "cid1", timeout=1)
            calls.append(("tool_result", res["output"]))

    async def fake_observe(ws, cid, data):
        calls.append(("observe", data.get("image_id")))

    monkeypatch.setattr(ws_loop, "HANDLERS", {
        "chat": lambda ws, cid, data: fake_chat(ws, data, client_id=cid),
        "observe": fake_observe,
    })
    return SimpleNamespace(calls=calls, seen=seen)


def test_ops_are_dispatched_sequentially_in_order(loop_env):
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "a"}},
        {"op": "observe", "data": {"image_id": "f1"}},
        {"op": "chat", "data": {"text": "b"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert loop_env.calls == [("chat", "a"), ("observe", "f1"), ("chat", "b")]
    assert loop_env.seen.count("c1") >= 3


def test_ping_monitoring_and_client_pong_answered_by_reader(loop_env):
    ws = ScriptedWebSocket([
        {"op": "client_pong"},
        {"op": "ping"},
        {"op": "monitoring"},
        "not json at all",
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    ops = [m["op"] for m in ws.sent]
    assert ops == ["pong", "monitoring"]
    assert loop_env.calls == []


def test_tool_result_routed_while_chat_handler_is_running(loop_env):
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "slow", "slow": True}},
        "WAIT",
        {"op": "tool_result", "data": {"call_id": "cid1", "ok": True, "output": "notepad opened"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert ("tool_result", "notepad opened") in loop_env.calls


def test_new_chat_preempts_waiting_tool_turn(loop_env, monkeypatch):
    preempted = []
    real_preempt = tool_waiter.preempt
    monkeypatch.setattr(tool_waiter, "preempt", lambda cid: preempted.append(cid) or real_preempt(cid))
    ws = ScriptedWebSocket([
        {"op": "chat", "data": {"text": "slow", "slow": True}},
        "WAIT",
        {"op": "chat", "data": {"text": "second"}},
    ])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert preempted == ["c1"]
    assert ("chat", "second") in loop_env.calls


def test_disconnect_cancels_pending_and_calls_manager_disconnect(loop_env, monkeypatch):
    disconnected = []
    monkeypatch.setattr(ws_loop.manager, "disconnect", lambda cid: disconnected.append(cid))
    ws = ScriptedWebSocket([{"op": "chat", "data": {"text": "x"}}])
    asyncio.run(ws_loop.run_connection(ws, "c9"))
    assert disconnected == ["c9"]
    assert tool_waiter.pending_count("c9") == 0


def test_unknown_op_is_ignored(loop_env):
    ws = ScriptedWebSocket([{"op": "what", "data": {}}])
    asyncio.run(ws_loop.run_connection(ws, "c1"))
    assert loop_env.calls == [] and ws.sent == []
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/server/test_ws_loop.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.server.ws_loop'`

- [ ] **Step 3: `ws_loop.py` 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/ws_loop.py
# WS 연결 1개의 수신/처리 루프 — 리더 태스크(항상 수신: 하트비트·tool_result 즉시 라우팅·선점)와
# 디스패처 태스크(큐에서 op를 꺼내 기존과 같은 순서로 순차 처리)로 분리한다.
# 배경: 기존 app.py는 핸들러를 수신 루프 안에서 await해 처리 중엔 소켓을 읽지 않았다 —
# 자비스 턴이 tool_result를 기다리면 데드락, 60s 하트비트도 못 읽는다(스펙 §10 충돌 #1).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import asyncio
import json
import logging
import time

from fastapi import WebSocket, WebSocketDisconnect

from Core.hardware.gpu_info import get_all_vram_info
from Core.server.connection import manager
from Core.server.handlers import (
    handle_chat, handle_feedback, handle_log_delete, handle_log_delete_all,
    handle_log_query, handle_notification, handle_observe,
)
from Core.server.tool_waiter import tool_waiter

logger = logging.getLogger("server.ws_loop")

# op → 핸들러(websocket, client_id, data). 기존 시그니처 차이는 람다로 흡수한다.
HANDLERS = {
    "observe": handle_observe,
    "notification": handle_notification,
    "chat": lambda ws, cid, data: handle_chat(ws, data, client_id=cid),
    "feedback": lambda ws, cid, data: handle_feedback(ws, data),
    "log_query": lambda ws, cid, data: handle_log_query(ws, data),
    "log_delete": lambda ws, cid, data: handle_log_delete(ws, data),
    "log_delete_all": lambda ws, cid, data: handle_log_delete_all(ws, data),
}

_STOP = object()


async def _reader(websocket: WebSocket, client_id: str, queue: asyncio.Queue) -> None:
    """소켓을 끊길 때까지 읽는다. 즉답 op는 여기서 처리하고, tool_result는 대기표로, 나머지는 큐로."""
    try:
        while True:
            try:
                data_str = await websocket.receive_text()
            except WebSocketDisconnect:
                break
            except Exception:
                break

            manager.mark_seen(client_id)

            try:
                obj = json.loads(data_str)
            except Exception:
                continue
            if not isinstance(obj, dict):
                continue

            op = obj.get("op", "")
            data = obj.get("data", {}) or {}

            if op == "client_pong":
                continue
            if op == "ping":
                await websocket.send_json({"op": "pong", "ts": time.time()})
                continue
            if op == "monitoring":
                await websocket.send_json({"op": "monitoring", "gpus": get_all_vram_info()})
                continue
            if op == "tool_result":
                call_id = str(data.get("call_id", ""))
                if not tool_waiter.resolve(client_id, call_id, data):
                    logger.info(f"[JARVIS] 대기 중이 아닌 tool_result 무시 (client={client_id}, call_id={call_id})")
                continue
            if op == "chat" and tool_waiter.pending_count(client_id) > 0:
                # 자비스 턴이 도구 결과를 기다리는 중 새 채팅 — 현재 턴 선점(취소) 후 새 채팅을 큐로
                logger.info(f"[JARVIS] 새 chat 도착 — 진행 중 자비스 턴 선점 (client={client_id})")
                tool_waiter.preempt(client_id)
            if op in HANDLERS:
                await queue.put((op, data))
            # 그 외 op는 무시(기존 동작과 동일)
    finally:
        await queue.put(_STOP)


async def _dispatcher(websocket: WebSocket, client_id: str, queue: asyncio.Queue) -> None:
    """큐의 op를 기존과 같은 순서로 하나씩 처리한다(핸들러 내부 동시성 가정 불변)."""
    while True:
        item = await queue.get()
        if item is _STOP:
            return
        op, data = item
        handler = HANDLERS.get(op)
        if handler is None:
            continue
        try:
            await handler(websocket, client_id, data)
        except Exception as e:
            logger.warning(f"[WS] handler '{op}' failed: {e}")


async def run_connection(websocket: WebSocket, client_id: str) -> None:
    """accept 이후 연결 1개의 전체 수명. 종료 시 대기표·ConnectionManager 정리."""
    queue: asyncio.Queue = asyncio.Queue()
    reader = asyncio.create_task(_reader(websocket, client_id, queue))
    dispatcher = asyncio.create_task(_dispatcher(websocket, client_id, queue))
    try:
        await reader
        # 리더가 끝났으면(_STOP 투입) 디스패처가 큐를 비우고 끝나길 기다리되, 도구 대기로 영원히 멈추지 않게 취소
        tool_waiter.cancel_all(client_id)
        try:
            await asyncio.wait_for(dispatcher, timeout=5)
        except (asyncio.TimeoutError, asyncio.CancelledError):
            dispatcher.cancel()
    finally:
        tool_waiter.cancel_all(client_id)
        if not dispatcher.done():
            dispatcher.cancel()
        manager.disconnect(client_id)
```

- [ ] **Step 4: `app.py` 엔드포인트 교체**

`Core/server/app.py`의 `websocket_endpoint` 본문에서 `await manager.connect(websocket, client_id)` 이후 전체(`try: while True: ... finally: manager.disconnect(client_id)`)를 아래 한 줄로 바꾼다:

```python
    client_id = websocket.query_params.get("client_id") or f"client-{uuid.uuid4().hex[:8]}"
    await manager.connect(websocket, client_id)
    await run_connection(websocket, client_id)
```

import 블록 수정:
- 추가: `from Core.server.ws_loop import run_connection`
- `from Core.server.handlers import (...)`와 `from Core.hardware.gpu_info import get_all_vram_info`, `WebSocketDisconnect`는 app.py의 다른 곳에서 쓰지 않으면 제거(`grep -n "handle_\|get_all_vram_info\|WebSocketDisconnect\|json\." Core/server/app.py`로 확인 — `json`은 다른 곳에서 쓰면 유지).

- [ ] **Step 5: 통과 확인 + 기존 WS 테스트 회귀**

Run: `venv\Scripts\python -m pytest tests/server -q`
Expected: 전부 PASS (새 6개 포함)

Run: `venv\Scripts\python -c "import Core.server.app"`
Expected: 에러 없이 종료(임포트 정리 확인)

- [ ] **Step 6: 커밋**

```bash
git add Core/server/ws_loop.py Core/server/app.py tests/server/test_ws_loop.py
git commit -m "refactor(server): WS 수신을 리더/디스패처로 분리 — tool_result 즉시 라우팅·선점·하트비트 유지"
```

---

### Task 8: `handle_chat` 자비스 루프

**Files:**
- Modify: `Core/server/handlers/chat.py`
- Test: `tests/server/test_ws_chat_jarvis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/server/test_ws_chat_jarvis.py
import asyncio
import json
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat
from Core.server.tool_waiter import tool_waiter, ToolTurnPreempted


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


def _msg(content="", tool_calls=None):
    m = {"role": "assistant", "content": content}
    if tool_calls:
        m["tool_calls"] = [{"id": f"tc{i}", "type": "function",
                            "function": {"name": n, "arguments": json.dumps(a, ensure_ascii=False)}}
                           for i, (n, a) in enumerate(tool_calls)]
    return m


@pytest.fixture
def env(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 8192)
    monkeypatch.setattr(chat, "analyze_emotion", lambda text: "Neutral")
    monkeypatch.setattr(chat.memory, "fetch_chat_context", lambda db, tok, ctx: ([], ""))
    monkeypatch.setattr(chat.llm_prompts, "build_jarvis_chat_messages",
                        lambda *a, **k: [{"role": "system", "content": "sys"}, {"role": "user", "content": a[0]}])
    logged = []

    async def fake_record_log(user, assistant, emotion, user_time=None, assistant_time=None):
        logged.append((user, assistant, emotion))

    monkeypatch.setattr(chat, "record_log", fake_record_log)

    replies = []
    seen_messages = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0):
        seen_messages.append(([dict(m) for m in messages], list(tools or [])))
        return replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    legacy = []
    monkeypatch.setattr(chat, "generate_llm_response", lambda **kw: legacy.append(kw) or "legacy reply")
    return SimpleNamespace(replies=replies, seen=seen_messages, logged=logged, legacy=legacy)


def _run(ws, data, client_id="c1", resolver=None):
    async def go():
        task = asyncio.create_task(chat.handle_chat(ws, data, client_id=client_id))
        if resolver:
            await resolver(task)
        await task
    asyncio.run(go())


def _jarvis(**over):
    d = {"enabled": True, "max_calls": 4, "tool_timeout": 1, "confirm_wait": 1}
    d.update(over)
    return d


def test_mode_off_uses_legacy_path_untouched(env):
    ws = FakeWebSocket()
    _run(ws, {"text": "안녕"})
    assert env.legacy and env.seen == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "legacy reply"


def test_jarvis_enabled_no_tool_call_behaves_like_chat(env):
    env.replies.append(_msg("그냥 대화"))
    ws = FakeWebSocket()
    _run(ws, {"text": "기분 어때", "jarvis": _jarvis()})
    assert env.legacy == []
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "그냥 대화"
    assert env.seen[0][1], "tools가 주입되어야 한다"
    assert env.logged == [("기분 어때", "그냥 대화", "Neutral")]


def test_single_tool_roundtrip(env):
    env.replies.append(_msg("메모장 켤게요", [("launch_app", {"name_or_path": "notepad"})]))
    env.replies.append(_msg("켰어요!"))
    ws = FakeWebSocket()

    async def resolver(task):
        for _ in range(50):
            await asyncio.sleep(0.01)
            req = next((m for m in ws.sent if m["op"] == "tool_request"), None)
            if req:
                break
        assert req["name"] == "launch_app"
        assert json.loads(req["args_json"]) == {"name_or_path": "notepad"}
        assert req["risk"] == "safe" and req["say"] == "메모장 켤게요"
        assert {"op": "status", "stage": "tool_running"} in ws.sent
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "pid 123"})

    _run(ws, {"text": "메모장 켜줘", "jarvis": _jarvis()}, resolver=resolver)
    assert ws.sent[-1]["op"] == "chat_result" and ws.sent[-1]["llm_response"] == "켰어요!"
    # 두 번째 LLM 호출에 assistant(tool_calls) + tool 메시지가 이어 붙었는지
    msgs2 = env.seen[1][0]
    assert msgs2[-2]["role"] == "assistant" and msgs2[-2]["tool_calls"]
    assert msgs2[-1]["role"] == "tool" and msgs2[-1]["tool_call_id"] == msgs2[-2]["tool_calls"][0]["id"]
    assert json.loads(msgs2[-1]["content"]) == {"ok": True, "output": "pid 123"}
    # 로그에는 최종 답변 + 도구 요약
    assert env.logged[0][1] == "켰어요!\n[도구] launch_app(name_or_path=notepad) ok"


def test_denied_result_is_passed_to_llm_and_reported(env):
    env.replies.append(_msg("", [("move_to_recycle_bin", {"path": "a.txt"})]))
    env.replies.append(_msg("알겠어요, 안 지울게요"))
    ws = FakeWebSocket()

    async def resolver(task):
        await asyncio.sleep(0.02)
        req = next(m for m in ws.sent if m["op"] == "tool_request")
        assert req["risk"] == "confirm"
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": False, "error": "denied_by_user"})

    _run(ws, {"text": "a.txt 지워", "jarvis": _jarvis()}, resolver=resolver)
    tool_msg = env.seen[1][0][-1]
    assert json.loads(tool_msg["content"])["error"] == "denied_by_user"
    assert env.logged[0][1].endswith("[도구] move_to_recycle_bin(path=a.txt) 실패(denied_by_user)")


def test_timeout_returns_timeout_error_to_llm(env):
    env.replies.append(_msg("", [("get_volume", {})]))
    env.replies.append(_msg("응답이 없네요"))
    ws = FakeWebSocket()
    _run(ws, {"text": "볼륨?", "jarvis": _jarvis(tool_timeout=0.05, confirm_wait=0)})
    assert json.loads(env.seen[1][0][-1]["content"]) == {"ok": False, "error": "timeout"}
    assert ws.sent[-1]["llm_response"] == "응답이 없네요"


def test_unknown_tool_and_bad_args_do_not_roundtrip(env):
    env.replies.append(_msg("", [("fly_to_moon", {}), ("set_volume", {"level": "loud"})]))
    env.replies.append(_msg("그건 못 해요"))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis()})
    assert not any(m["op"] == "tool_request" for m in ws.sent)
    tools_msgs = [m for m in env.seen[1][0] if m["role"] == "tool"]
    assert "unknown_tool" in json.loads(tools_msgs[0]["content"])["error"]
    assert "wrong type" in json.loads(tools_msgs[1]["content"])["error"]


def test_max_calls_exceeded_finishes_without_tools(env):
    for _ in range(2):
        env.replies.append(_msg("", [("get_datetime", {})]))
    env.replies.append(_msg("여기까지 했어요"))
    ws = FakeWebSocket()

    async def resolver(task):
        seen = set()
        for _ in range(200):
            await asyncio.sleep(0.005)
            for m in ws.sent:
                if m["op"] == "tool_request" and m["call_id"] not in seen:
                    seen.add(m["call_id"])
                    tool_waiter.resolve("c1", m["call_id"], {"call_id": m["call_id"], "ok": True, "output": "12:00"})
            if task.done():
                break

    _run(ws, {"text": "x", "jarvis": _jarvis(max_calls=2)}, resolver=resolver)
    assert len(env.seen) == 3
    assert env.seen[2][1] == [], "상한 초과 마무리 호출은 tools 없이"
    assert ws.sent[-1]["llm_response"] == "여기까지 했어요"


def test_category_filter_from_settings_reaches_tools(env):
    env.replies.append(_msg("ok"))
    ws = FakeWebSocket()
    _run(ws, {"text": "x", "jarvis": _jarvis(allow_app=False, allow_shell=True)})
    names = [t["function"]["name"] for t in env.seen[0][1]]
    assert "launch_app" not in names and "run_powershell" in names


def test_preempted_turn_ends_silently_without_chat_result(env):
    env.replies.append(_msg("", [("get_volume", {})]))
    ws = FakeWebSocket()

    async def resolver(task):
        await asyncio.sleep(0.02)
        tool_waiter.preempt("c1")

    _run(ws, {"text": "x", "jarvis": _jarvis()}, resolver=resolver)
    assert not any(m["op"] in ("chat_result", "error") for m in ws.sent)
    assert env.logged == []


def test_capture_screen_result_attaches_image_to_next_turn(env, monkeypatch, tmp_path):
    img = tmp_path / "shot.jpg"
    img.write_bytes(b"\xff\xd8\xff\xd9")
    monkeypatch.setattr(chat, "TEMP_IMAGE_PATH", str(tmp_path))
    env.replies.append(_msg("", [("capture_screen", {})]))
    env.replies.append(_msg("화면에 메모장이 떠 있네요"))
    captured_paths = []

    def fake_turn(messages, tools, use_think=False, image_paths=None, extra_prompt_tokens=0):
        captured_paths.append(list(image_paths or []))
        env.seen.append(([dict(m) for m in messages], list(tools or [])))
        return env.replies.pop(0)

    monkeypatch.setattr(chat.llm_handler, "run_jarvis_turn", fake_turn)
    ws = FakeWebSocket()

    async def resolver(task):
        await asyncio.sleep(0.02)
        req = next(m for m in ws.sent if m["op"] == "tool_request")
        tool_waiter.resolve("c1", req["call_id"], {"call_id": req["call_id"], "ok": True, "output": "shot.jpg"})

    _run(ws, {"text": "화면에 뭐 있어?", "jarvis": _jarvis()}, resolver=resolver)
    assert captured_paths[1] == [str(img)]
    assert env.seen[1][0][-1]["role"] == "user" and "캡처" in env.seen[1][0][-1]["content"]
    assert not img.exists(), "턴 종료 후 임시 이미지 정리"
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python -m pytest tests/server/test_ws_chat_jarvis.py -q`
Expected: FAIL — `TypeError: handle_chat() got an unexpected keyword argument 'client_id'` 또는 `AttributeError: module ... has no attribute 'llm_prompts'`

- [ ] **Step 3: `chat.py` 구현**

import 블록에 추가:

```python
import json
import time

import Core.ai.jarvis_tools as jarvis_tools
import Core.ai.llm_prompts as llm_prompts
from Core.server.tool_waiter import tool_waiter, ToolTurnPreempted
```

`handle_chat` 시그니처를 `async def handle_chat(websocket: WebSocket, data: dict, client_id: str = None):`로 바꾸고, `if not text and not img_ids: return` 바로 다음(= `status fetch_context` 전송 전)에 분기 추가:

```python
    jarvis = data.get("jarvis")
    if isinstance(jarvis, dict) and jarvis.get("enabled"):
        await _run_jarvis_chat(websocket, data, client_id or "", text, is_emotion, img_ids, user_info, use_think, jarvis)
        return
```

파일 끝(`handle_feedback` 앞)에 루프 구현 추가:

```python
# ── 자비스 모드 ──────────────────────────────────────────────────────────────

def _tool_message(call_id: str, payload: dict) -> dict:
    """클라/서버 결과를 role:tool 메시지로. 출력은 MAX_OUTPUT_CHARS로 한 번 더 자른다."""
    body = {"ok": bool(payload.get("ok"))}
    if payload.get("output") is not None:
        body["output"] = str(payload.get("output"))[:jarvis_tools.MAX_OUTPUT_CHARS]
    if payload.get("error"):
        body["error"] = str(payload.get("error"))
    return {"role": "tool", "tool_call_id": call_id, "content": json.dumps(body, ensure_ascii=False)}


def _assistant_tool_calls_message(msg: dict, calls: list) -> dict:
    """모델이 낸 tool_calls를 대화에 다시 넣을 assistant 메시지(폴백 파싱이어도 OpenAI 포맷으로 정규화)."""
    return {
        "role": "assistant",
        "content": msg.get("content") or "",
        "tool_calls": [{"id": c.id, "type": "function",
                        "function": {"name": c.name, "arguments": json.dumps(c.args, ensure_ascii=False)}}
                       for c in calls],
    }


async def _run_jarvis_chat(websocket: WebSocket, data: dict, client_id: str, text: str, is_emotion: bool,
                           img_ids: list, user_info: dict, use_think: bool, jarvis: dict):
    """자비스 루프: LLM(tools) → tool_calls면 tool_request/tool_result 왕복 → 재호출 … → chat_result.
    스펙 §3·§6.1. 모드 OFF 경로(handle_chat 본문)는 건드리지 않는다."""
    max_calls = max(1, min(int(jarvis.get("max_calls", 4) or 4), 8))
    tool_timeout = float(jarvis.get("tool_timeout", 30) or 30)
    confirm_wait = float(jarvis.get("confirm_wait", 30) or 30)

    tools = jarvis_tools.build_tools(jarvis)
    tools_tokens = jarvis_tools.estimate_tools_tokens(tools, llm_handler.GLOBAL_TOKENIZER)

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        try:
            context_tokens = int(getattr(server_config.LLM, "CONTEXT", 4096))
        except (ValueError, TypeError):
            context_tokens = 4096
        # tools 정의가 프리픽스에 들어가므로 히스토리 예산에서 미리 뺀다(스펙 §6.2)
        recent_logs, past_summary = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, max(512, context_tokens - tools_tokens)
        )
    finally:
        db.close()

    valid_paths = [os.path.join(TEMP_IMAGE_PATH, i) for i in img_ids if
                   os.path.exists(os.path.join(TEMP_IMAGE_PATH, i))]
    extra_image_paths: list = []          # capture_screen 결과 — 다음 호출에 첨부 후 정리
    executed: list = []                   # (name, args, ok, error) — 로그 요약용

    await websocket.send_json({"op": "status", "stage": "processing"})
    messages = llm_prompts.build_jarvis_chat_messages(
        text, recent_logs, "Neutral" if is_emotion else "", user_info=user_info,
        has_image=bool(valid_paths), summary=past_summary)

    try:
        calls_used = 0
        final_text = ""
        while True:
            use_tools = tools if calls_used < max_calls else []
            image_paths = (valid_paths if calls_used == 0 else []) + extra_image_paths
            msg = await asyncio.to_thread(
                llm_handler.run_jarvis_turn, messages, use_tools, use_think, image_paths or None,
                tools_tokens if use_tools else 0)
            cleanup_temp_images(extra_image_paths)
            extra_image_paths = []

            calls = jarvis_tools.parse_tool_calls(msg) if use_tools else []
            if not calls:
                final_text = (msg.get("content") or "").strip()
                break

            calls_used += 1
            messages.append(_assistant_tool_calls_message(msg, calls))
            say = (msg.get("content") or "").strip()[:60] or None

            for call in calls:
                # 1) 서버에서 걸러지는 오류 — 클라 왕복 없음
                err = call.error or jarvis_tools.validate_args(call.name, call.args)
                if err:
                    executed.append((call.name, call.args, False, err))
                    messages.append(_tool_message(call.id, {"ok": False, "error": err}))
                    continue
                # 2) 클라로 실행 요청
                risk = jarvis_tools.risk_for(call.name, call.args, jarvis)
                call_id = jarvis_tools.new_call_id()
                tool_waiter.register(client_id, call_id)
                await websocket.send_json({"op": "status", "stage": "tool_running"})
                await websocket.send_json({
                    "op": "tool_request", "call_id": call_id, "name": call.name,
                    "args_json": json.dumps(call.args, ensure_ascii=False),
                    "risk": risk, "say": say,
                })
                say = None
                timeout = tool_timeout + (confirm_wait if risk == "confirm" else 0)
                try:
                    result = await tool_waiter.wait(client_id, call_id, timeout)
                except asyncio.TimeoutError:
                    result = {"ok": False, "error": "timeout"}
                logger.info(f"[JARVIS] {call.name}({call.args}) → ok={result.get('ok')} err={result.get('error')}")
                executed.append((call.name, call.args, bool(result.get("ok")), result.get("error")))
                # 3) capture_screen 계열 — output의 image_id를 다음 호출 이미지로
                if call.name == "capture_screen" and result.get("ok"):
                    path = os.path.join(TEMP_IMAGE_PATH, str(result.get("output") or ""))
                    if os.path.exists(path):
                        extra_image_paths.append(path)
                        messages.append(_tool_message(call.id, {"ok": True, "output": "captured; image attached below"}))
                        messages.append({"role": "user", "content": "(자동 첨부) 방금 capture_screen으로 캡처한 화면 이미지입니다. 이 이미지를 보고 이어서 답하세요."})
                        continue
                messages.append(_tool_message(call.id, result))

        # 최종 발화 → 감정/TTS → chat_result (기존 포맷)
        def finish():
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', final_text)
            emo_out = analyze_emotion(final_text)
            wav_bytes = text_to_speech(tts_text, emo_out) if server_config.TTS.TTS_MODE != 0 else None
            return emo_out, wav_bytes

        emo_res, wav_bytes = await asyncio.to_thread(finish)
        audio_filename = audio_url = None
        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
        try:
            await websocket.send_json({
                "op": "chat_result", "llm_response": final_text, "emotion": emo_res,
                "audio_filename": audio_filename, "audio_url": audio_url,
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning("⚠️ Client disconnected before receiving the chat result.")
            else:
                raise e

        summary_line = jarvis_tools.summarize_calls(executed)
        logged_text = f"{final_text}\n{summary_line}" if summary_line else final_text
        await record_log(text, logged_text, emo_res, user_time=data.get("user_time"))

        if server_config.LLM.MEMORY_SUMMARY_ENABLE:
            def _summary_worker():
                db = DatabaseManager()
                try:
                    memory.run_pending_summary(db, llm_handler.GLOBAL_TOKENIZER, llm_handler.run_summary_request)
                finally:
                    db.close()
            threading.Thread(target=_summary_worker, daemon=True).start()

    except ToolTurnPreempted:
        logger.info(f"[JARVIS] 턴 선점됨 — 새 채팅으로 교체 (client={client_id})")
    except Exception as e:
        logger.warning(f"⚠️ Jarvis Chat Failed: {e}")
        await ws_error(websocket, str(e))
    finally:
        cleanup_temp_images(valid_paths)
        cleanup_temp_images(extra_image_paths)
```

- [ ] **Step 4: 통과 확인 + 전체 서버 테스트**

Run: `venv\Scripts\python -m pytest tests/server/test_ws_chat_jarvis.py -q`
Expected: `11 passed`

Run: `venv\Scripts\python -m pytest tests -q`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/server/handlers/chat.py tests/server/test_ws_chat_jarvis.py
git commit -m "feat(server): 자비스 채팅 루프 — tools 주입·tool_request/tool_result 왕복·상한·타임아웃·선점·캡처 첨부·로그 요약"
```

---

### Task 9: README 프로토콜 문서 + 전체 회귀

**Files:**
- Modify: `README.md`(서버) — 클라이언트 연동 절(`ws://<SERVER_IP>:3545/ws` 언급 부근)

- [ ] **Step 1: README에 절 추가**

`README.md`의 WebSocket 연동 설명 아래에 추가:

```markdown
#### 자비스 모드(도구 호출) 프로토콜
`chat` 요청에 `jarvis: {enabled: true, allow_<카테고리>: bool, confirm_<그룹>: bool, max_calls, tool_timeout, confirm_wait}`를 실으면
서버가 `Core/ai/jarvis_tools.py` 카탈로그를 LLM에 주입한다. 모델이 도구를 호출하면 서버→클라 `tool_request
{call_id, name, args_json, risk: "safe"|"confirm", say}`를 보내고 클라→서버 `tool_result {call_id, ok, output, error?}`를
기다린 뒤(최대 `max_calls`회) 평소와 같은 `chat_result`로 마무리한다. 처리 중 `status.stage == "tool_running"`이 흐른다.
`jarvis`가 없거나 `enabled:false`면 기존 경로와 완전히 동일하다. 설계: `docs/superpowers/specs/2026-08-22-jarvis-mode-design.md`(루트).
```

- [ ] **Step 2: 전체 테스트 + 임포트 점검**

Run: `venv\Scripts\python -m pytest tests -q`
Expected: 전부 PASS (기존 966 + 신규 ≈ 40)

Run: `venv\Scripts\python -c "import Core.server.app, Core.server.ws_loop, Core.ai.jarvis_tools; print('ok')"`
Expected: `ok`

- [ ] **Step 3: 커밋**

```bash
git add README.md
git commit -m "docs(server): 자비스 모드 WS 프로토콜 절 추가"
```

---

## 수동 확인 (서버 단독, 클라 없이)

서버 기동 후 `websocat`/파이썬 스크립트로 `ws://127.0.0.1:3545/ws`에 접속해:
1. `{"op":"chat","data":{"text":"안녕"}}` → `chat_result` 정상(모드 OFF 회귀).
2. `{"op":"chat","data":{"text":"메모장 켜줘","jarvis":{"enabled":true}}}` → `status tool_running` + `tool_request{name:"launch_app"}` 수신 확인 → `{"op":"tool_result","data":{"call_id":"<받은값>","ok":true,"output":"ok"}}` 송신 → `chat_result` 수신.
3. 2를 반복하되 결과를 보내지 않고 35초 대기 → `chat_result`에 "응답 없음" 취지 발화, 연결은 유지(하트비트 OK).

이 결과(모델별 툴콜 성공 여부·stop 토큰 절단 여부)는 스펙 §8 "모델 실측" 표의 1차 데이터로 기록한다.
