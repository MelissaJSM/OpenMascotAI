# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/risk.py
# 자비스 도구 카탈로그 — 인자 기반 동적 위험 판정. ToolSpec.dynamic_risk가 참조한다.
# 아무것도 import하지 않는다(Core.jarvis 안에서 가장 안쪽 모듈).
# 각 함수는 (args: dict) -> 확인 그룹 이름 | None 계약이며 catalog.py의 ToolSpec.dynamic_risk에 꽂혀
# schema.risk_for에서 호출된다. 클라이언트 AppAliases·SystemTools의 판정과 규칙을 맞춰 둔다(파리티).
# EN: Argument-dependent confirm-group resolvers (e.g. launching a shell host with args counts as
#     "powershell", closing with force=true as "force_kill"). Plugged into ToolSpec.dynamic_risk and
#     evaluated by schema.risk_for; mirrors the client-side rules.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import os
from typing import Optional


def _close_app_risk(args: dict) -> Optional[str]:
    """close_app: force=true(강제 종료)만 force_kill 그룹. 정상 종료(WM_CLOSE)는 확인 없음."""
    return "force_kill" if args.get("force") is True else None


# 셸 호스트(인자 있음)·스크립트 실행은 run_powershell과 같은 위험 — 클라이언트 AppAliases와 같은 규칙.
_SHELL_HOSTS = {
    "cmd", "powershell", "pwsh", "wt", "wscript", "cscript",
    "mshta", "rundll32", "regsvr32", "msiexec", "bash", "wsl",
    "파워셸", "명령 프롬프트", "터미널",
}
_SCRIPT_EXTS = (".bat", ".cmd", ".ps1", ".vbs", ".js", ".wsf")


def _launch_risk(args: dict) -> Optional[str]:
    """launch_app: 스크립트 직접 실행, 셸 호스트/.lnk에 인자 부착, 탐색기로 실행 파일 열기는 powershell 그룹.

    일반 앱(메모장·크롬 등)은 인자가 있어도 확인하지 않는다 — 일상 사용 빈도가 높아서다.
    """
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
    """경로·이름의 기본 이름(확장자 제외)이 탐색기인지(explorer.exe·한국어 별칭 포함)."""
    base = os.path.splitext(os.path.basename(name.replace("\\", "/")))[0].strip().lower()
    return base in _EXPLORER_NAMES


def _args_executable(args_val) -> bool:
    """args 문자열이 실행 파일·스크립트 경로로 끝나는지(감싼 따옴표는 벗기고 본다)."""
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
    """mascot: quit/restart는 app_exit, 캐릭터·모드 전환은 mascot_mode, 나머지(hide/show/open_tab 등)는 확인 없음."""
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
    """write_text_file: append가 아니면 file_overwrite 그룹(서버는 파일 존재를 모르므로 보수적으로)."""
    # 덮어쓰기 여부는 파일 존재를 아는 클라이언트가 최종 판정(스펙 §5). append면 확인 불필요.
    return None if args.get("append") is True else "file_overwrite"
