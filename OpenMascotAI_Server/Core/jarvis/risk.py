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

# 열기·인자 허용 목록(부록 S4) — 클라이언트 AppAliases.DocMediaExts와 글자 단위로 같아야 한다(파리티).
# "열기"가 뷰어·편집기를 띄울 뿐 코드가 돌지 않는 형식만 담는다. .svg는 스크립트를 품을 수 있고 기본 앱이
# 브라우저일 수 있어 뺐다 — 열 때 확인을 받는다(검토 2).
_DOC_MEDIA_EXTS = {
    ".txt", ".md", ".rtf", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".csv", ".tsv",
    ".hwp", ".hwpx", ".odt", ".ods", ".odp", ".json", ".xml", ".log", ".ini", ".cfg", ".yaml", ".yml",
    ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff", ".heic",
    ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma", ".opus",
    ".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv", ".flv", ".m4v", ".mpg", ".mpeg",
}

# 쓰기·이름변경으로 새로 만들면 코드가 될 수 있는 실행·스크립트 확장자(부록 S4) — 클라이언트 AppAliases.CodeExecExts와 같다.
_CODE_EXEC_EXTS = (
    ".bat", ".cmd", ".ps1", ".psm1", ".psc1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta",
    ".exe", ".com", ".msi", ".scr", ".lnk", ".pif", ".cpl", ".msc", ".reg", ".inf", ".scf", ".url",
    ".jar", ".sh", ".py", ".pyw", ".gadget", ".application",
)


def _ext(path: str) -> str:
    """소문자 확장자(점 포함). 감싼 따옴표는 벗기고 본다."""
    return os.path.splitext(str(path or "").strip().strip('"').strip("'").lower())[1]


def _launch_args_allowed(args_val) -> bool:
    """launch_app 인자를 확인 없이 둬도 되는가 — 문서·미디어 파일 경로 하나뿐일 때만(부록 S4). 플래그·여러 인자는 확인."""
    a = str(args_val or "").strip()
    if not a:
        return True
    if len(a) >= 2 and a[0] == '"' and a[-1] == '"':
        a = a[1:-1]
    if " " in a or "\t" in a:
        return False
    if a[:1] in ("-", "/"):
        return False
    return _ext(a) in _DOC_MEDIA_EXTS


def _launch_risk(args: dict) -> Optional[str]:
    """launch_app: 스크립트 직접 실행, 셸 호스트/.lnk에 인자 부착, 탐색기로 실행 파일 열기, 그리고 일반 앱이라도
    인자가 '문서·미디어 파일 하나'가 아니면(플래그·여러 인자·비문서) 임의 실행에 가까워 powershell 그룹으로 확인받는다(부록 S4 ①).
    """
    name = str(args.get("name_or_path") or "").strip().lower()
    if not name:
        return None
    if name.endswith(_SCRIPT_EXTS):
        return "powershell"
    args_val = args.get("args")
    # 셸 호스트(또는 그 바로가기)·.lnk(대상 불명)에 인자를 붙이면 run_powershell과 같은 위험
    if args_val and (_is_shell_host(name) or name.endswith(".lnk")):
        return "powershell"
    # 탐색기는 폴더 열기가 일상이라 자유 — 인자가 실행파일·스크립트일 때만 위험
    if _is_explorer(name):
        return "powershell" if _args_executable(args_val) else None
    # 일반 앱 + 인자 — 문서·미디어 파일 하나가 아니면 확인
    if args_val and not _launch_args_allowed(args_val):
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
    """open_path / play_file: 문서·미디어·폴더(확장자 없음) 허용 목록 밖이면 확인(부록 S4 ③ — 거부 목록을 허용 목록으로 뒤집음).

    폴더·확장자 없는 대상은 기본 앱/탐색기로 열 뿐이라 안전. 파일 존재·폴더 여부는 클라이언트가 최종 판정한다(스펙 §5).
    """
    ext = _ext(args.get("path"))
    if not ext:
        return None
    return None if ext in _DOC_MEDIA_EXTS else "powershell"


def _open_with_risk(args: dict) -> Optional[str]:
    """open_with: 앱이 셸 호스트이거나(인자=path) 대상이 허용 목록 밖이면 powershell 위험(부록 S4 ③)."""
    app = str(args.get("app") or "").strip().lower()
    if app and (_is_shell_host(app) or app.endswith(_SCRIPT_EXTS) or app.endswith(".lnk")):
        return "powershell"
    return _open_risk(args)


def _rename_risk(args: dict) -> Optional[str]:
    """rename: 새 이름이 실행·스크립트 확장자면 확인(부록 S4 ② — 문서를 코드 파일로 바꿔치기 방지)."""
    return "powershell" if _ext(args.get("new_name")) in _CODE_EXEC_EXTS else None


def _dst_code_risk(args: dict) -> Optional[str]:
    """copy / move: 대상(dst)이 실행·스크립트 확장자면 확인(부록 S4 ②). 덮어쓰기 여부는 클라이언트가 판정한다(스펙 §5)."""
    return "powershell" if _ext(args.get("dst")) in _CODE_EXEC_EXTS else None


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
    """write_text_file: 실행·스크립트 파일을 만들거나 덧붙이면(append 무관) 확인(부록 S4 ②).
    그 밖에는 기존 규칙 — append면 확인 불필요, 아니면 file_overwrite(덮어쓰기 여부는 클라이언트가 최종 판정, 스펙 §5)."""
    if _ext(args.get("path")) in _CODE_EXEC_EXTS:
        return "powershell"
    return None if args.get("append") is True else "file_overwrite"
