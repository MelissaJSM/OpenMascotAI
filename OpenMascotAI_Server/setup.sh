#!/usr/bin/env bash
# ── ProjectLucia 환경 세팅 런처 (우분투) ─────────────────────
# Python 3.11~3.13 탐색(venv 생성 가능한 후보 우선) → venv 생성/복구 → scripts/setup_env.py
set -u
cd "$(dirname "$0")" || exit 1

# ensurepip(venv 생성 능력)까지 확인해 고른다 — 인터프리터만 있고
# python3.x-venv 패키지가 없는 경우 다음 후보로 넘어간다.
PY=""
PY_NOVENV=""
for v in 3.13 3.12 3.11; do
    command -v "python$v" >/dev/null 2>&1 || continue
    if "python$v" -c 'import ensurepip' >/dev/null 2>&1; then
        PY="python$v"
        break
    fi
    [ -z "$PY_NOVENV" ] && PY_NOVENV="python$v"
done
if [ -z "$PY" ] && command -v python3 >/dev/null 2>&1; then
    if python3 -c 'import sys; sys.exit(0 if (3,11)<=sys.version_info[:2]<=(3,13) else 1)' >/dev/null 2>&1; then
        if python3 -c 'import ensurepip' >/dev/null 2>&1; then
            PY="python3"
        elif [ -z "$PY_NOVENV" ]; then
            PY_NOVENV="python3"
        fi
    fi
fi
if [ -z "$PY" ]; then
    if [ -n "$PY_NOVENV" ]; then
        echo "[오류] $PY_NOVENV 는 있지만 venv 생성 모듈(ensurepip)이 없습니다."
        echo "       sudo apt install ${PY_NOVENV}-venv  후 다시 실행하세요."
    else
        echo "[오류] Python 3.11~3.13을 찾지 못했습니다."
        echo "       sudo apt install python3.13 python3.13-venv  (또는 3.12/3.11)"
    fi
    exit 1
fi

# venv 존재만으로 판정하지 않는다 — pip까지 있어야 정상 (중단된 생성 복구:
# 같은 폴더에 -m venv를 다시 돌리면 ensurepip이 재실행되어 고쳐진다)
if [ ! -x "venv/bin/python" ] || ! venv/bin/python -m pip --version >/dev/null 2>&1; then
    echo "=== venv 생성 ==="
    if ! "$PY" -m venv venv; then
        echo "[오류] venv 생성 실패 — venv 폴더를 지우고 다시 실행하세요."
        exit 1
    fi
fi

exec venv/bin/python scripts/setup_env.py
