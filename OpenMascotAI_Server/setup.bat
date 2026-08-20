@echo off
rem ── OpenMascotAI 환경 세팅 런처 (윈도우) ─────────────────────
rem Python 3.11~3.13 탐색 → venv 생성/복구 → scripts\setup_env.py 실행
setlocal
for /f "tokens=2 delims=:" %%C in ('chcp') do set "OLD_CP=%%C"
chcp 65001 >nul
cd /d "%~dp0"

set "PY_CMD="
for %%V in (3.13 3.12 3.11) do (
    if not defined PY_CMD (
        py -%%V -c "" >nul 2>&1 && set "PY_CMD=py -%%V"
    )
)
if not defined PY_CMD (
    python -c "import sys; sys.exit(0 if (3,11)<=sys.version_info[:2]<=(3,13) else 1)" >nul 2>&1 && set "PY_CMD=python"
)
if not defined PY_CMD (
    echo [오류] Python 3.11~3.13을 찾지 못했습니다. https://www.python.org/downloads/ 에서
    echo        Python 3.13을 설치한 뒤 setup.bat 을 다시 실행하세요.
    goto :fail
)

rem venv 존재만으로 판정하지 않는다 — pip까지 있어야 정상 (중단된 생성 복구:
rem 같은 폴더에 -m venv를 다시 돌리면 ensurepip이 재실행되어 고쳐진다)
set "VENV_OK="
if exist "venv\Scripts\python.exe" (
    "venv\Scripts\python.exe" -m pip --version >nul 2>&1 && set "VENV_OK=1"
)
if not defined VENV_OK (
    echo === venv 생성 ===
    %PY_CMD% -m venv venv
    if errorlevel 1 (
        echo [오류] venv 생성에 실패했습니다. venv 폴더를 지운 뒤 다시 실행하세요.
        echo        계속 실패하면 python.org 표준 설치본으로 Python을 재설치하세요.
        goto :fail
    )
)

"venv\Scripts\python.exe" scripts\setup_env.py
set "RC=%ERRORLEVEL%"
if defined OLD_CP chcp %OLD_CP% >nul 2>nul
pause
exit /b %RC%

:fail
if defined OLD_CP chcp %OLD_CP% >nul 2>nul
pause
exit /b 1
