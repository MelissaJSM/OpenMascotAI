# Ui/Core 대규모 재구조화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** CLAUDE.md 요구사항 이행 — (1) 함수에 몰아넣어 난해해진 코드를 역할별 파일로 풀어 가독성을 높이고, (2) Qt 의존 코드는 `Ui/`, 구동 핵심 로직은 `Core/`로 재배치하며, (3) 그 과정에서 실측 가능한 성능 개선(UI 기동 시 무거운 import 제거, NVML 매초 init/shutdown 제거, DB 커넥션 누수 수정)을 함께 적용한다.

**Architecture:** 분리 기준은 단 하나 — **PyQt5를 import하면 `Ui/`, 아니면 `Core/`**. 백엔드인 `Ui/ws_server.py`(876줄)는 `Core/server/` 패키지로 해체 이전하고, `Ui/controllers.py`(1,218줄)·`Ui/server_control.py`(805줄)·`Core/sql.py`(817줄)는 역할별 모듈로 분리한다. 모든 태스크는 "테스트 경로 먼저 수정(실패 확인) → 코드 이동 → 통과 → 커밋" 순서로 진행하며, 매 태스크 후 전체 스위트(기준선 163개)가 통과해야 한다.

**Tech Stack:** Python 3.10, PyQt5, FastAPI/uvicorn, pynvml, mysql-connector, pytest

---

## 배경: 분석 결과 요약 (실행자가 알아야 할 사실)

1. **실행 구조**: Qt 앱(`ui_main.py`)이 `ServerControl`(QProcess)로 3개 서브프로세스를 띄운다 — 메인 FastAPI 서버(uvicorn, **cwd=Ui, 모듈명 `ws_server:app`**), LLM 서버(`Core/LlamaCpp/server.py`), TTS 서버(`Core/GptSoVits/api_v2.py`).
2. **핵심 문제**: UI 프로세스가 GPU VRAM 표시를 위해 `import Ui.ws_server`를 한다. 이 import는 FastAPI + `Core.llm_handler` + transformers까지 연쇄 로드한다 → **Qt 앱 기동이 불필요하게 무겁다**. NVML 조회 함수만 `Core/gpu_info.py`로 추출하면 해결된다.
3. **성능 문제 2**: `get_all_vram_info()`가 호출마다 `nvmlInit()`/`nvmlShutdown()`을 수행한다. 이 함수는 UI 타이머(1초)와 `/hb/state` 폴링(1초)에서 반복 호출된다.
4. **버그(수정 대상)**: `ws_server.handle_chat()`이 `MySQLManager()`를 만들고 `close()`하지 않는다 (채팅마다 커넥션 누수).
5. **경로 주의**: `Core/server_config.py`는 config.json을 `__file__` 기준 절대경로로 찾으므로 cwd와 무관 (안전). 반면 `ws_server.py`의 `AUDIO_SAVE_PATH="audio_files"`는 **cwd 상대경로**라서 현재 `Ui/audio_files`에 저장된다. 서버를 Core로 옮기면 cwd가 프로젝트 루트로 바뀌므로, 이번 기회에 절대경로로 고정한다.
6. **git 주의(메모리)**: 이 폴더는 자체 리포가 아니라 홈 디렉터리가 리포 루트다. `git add`는 반드시 프로젝트 폴더 기준 **상대 경로**로 실행한다. `config.json`은 gitignore 대상(비밀)이므로 절대 add하지 않는다.
7. **의도된 설계(메모리)**: controllers의 `range(5)` GPU 슬롯 상한은 의도된 설계다(가정용 보드 최대 5 GPU, .ui 위젯 5세트). 리팩터링 시 유지하고 결함으로 취급하지 말 것.
8. **기준선**: 현재 브랜치 `ui-layout-rebuild`, 테스트 163개 통과 상태. 미커밋 변경(`Ui/controllers.py`, `Ui/server_control.py`, `Ui/untitled.ui`)이 있으므로 Task 0에서 먼저 커밋한다.

## 최종 목표 구조

```
ui_main.py                     # 진입점 (Qt)
Core/                          # ── Qt 없음: 구동 핵심 ──
  server_config.py             # (유지)
  sql.py                       # MySQLManager: 연결 + 조회/저장 쿼리
  sql_schema.py                # [신규] DDL/스키마 등록 (sql.py에서 분리)
  gpu_info.py                  # [신규] NVML VRAM 조회 (ws_server에서 추출)
  frame_gate.py                # [이동] Ui/frame_gate.py
  process_utils.py             # [신규] 포트/프로세스 트리 유틸 (server_control에서 추출)
  llm_handler.py ... (기존 유지)
  server/                      # [신규 패키지] 구 Ui/ws_server.py 해체
    __init__.py
    app.py                     # FastAPI 앱 + REST/WS 엔드포인트 + lifespan + 서비스 대기
    connection.py              # ConnectionManager + heartbeat + client_states
    audio_store.py             # 오디오 저장/정리 + 정적 파일 서버 (절대경로)
    handlers.py                # observe/notification/chat/feedback 핸들러
  LlamaCpp/  GptSoVits/        # (유지)
Ui/                            # ── Qt 전용 ──
  nav_controller.py            # [분리] NavController
  system_controller.py         # [분리] SystemController (조립 + 이벤트 핸들러)
  gpu_panel.py                 # [분리] GPU 위젯 셋업/모니터링
  config_binding.py            # [분리] config.json/DB ↔ UI 위젯 매핑
  download_controller.py       # [분리] DownloadController
  server_control.py            # ServerControl (프로세스 생명주기만)
  server_status_view.py        # [분리] 상태 위젯 색/텍스트 표시
  download_task.py  qt_log_handler.py  model_registrys.py  utils.py  untitled.ui
```

`Ui/controllers.py`와 `Ui/ws_server.py`는 최종적으로 **삭제**된다.

## 검증 공통 규칙 (모든 태스크에 적용)

- 테스트 실행: 프로젝트 루트에서 `python -m pytest -q`
- 기대값: 전체 통과 (개수는 태스크에 따라 증감. 감소는 불가)
- 커밋: 프로젝트 루트에서 상대 경로로 `git add` 후 커밋. 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>` 추가.

---

### Task 0: 기준선 확정

**Files:** 없음 (git만)

- [ ] **Step 1: 미커밋 변경 커밋**

```bash
git add Ui/controllers.py Ui/server_control.py Ui/untitled.ui
git commit -m "chore: checkpoint before Ui/Core restructure"
```

- [ ] **Step 2: 기준선 테스트 실행**

Run: `python -m pytest -q`
Expected: `163 passed` (실제 숫자를 기록해 이후 태스크의 기준으로 삼는다)

---

### Task 1: `Core/gpu_info.py` 추출 + NVML 상시 초기화(성능)

**Files:**
- Create: `Core/gpu_info.py`
- Modify: `Ui/ws_server.py` (NVML 블록 제거, re-export), `Ui/controllers.py` (참조 교체)
- Test: `tests/test_vram_info.py` (모듈 경로 교체 + 상시 init 반영)

- [ ] **Step 1: 테스트를 새 경로로 수정 (실패 유도)**

`tests/test_vram_info.py`에서 `import Ui.ws_server as ws_server` → `import Core.gpu_info as gpu_info`로 바꾸고 파일 전체의 `ws_server.` 참조를 `gpu_info.`로 치환한다. 픽스처에 NVML 상태 리셋을 추가한다:

```python
import Core.gpu_info as gpu_info

@pytest.fixture(autouse=True)
def _reset_nvml_state(monkeypatch):
    monkeypatch.setattr(gpu_info, "_NVML_READY", False, raising=False)
    monkeypatch.setattr(gpu_info, "_LAST_NVML_ERROR", None, raising=False)
    gpu_info._DEVICE_ERRORS.clear()
```

기존 테스트가 `nvmlShutdown` 호출을 단언하는 부분이 있으면 "정상 경로에서는 shutdown하지 않는다"로 수정한다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_vram_info.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.gpu_info'`

- [ ] **Step 3: `Core/gpu_info.py` 작성**

`Ui/ws_server.py` L52~65(try-import 블록)와 L97~162(`_LAST_NVML_ERROR`, `_DEVICE_ERRORS`, `get_nvml_status`, `_set_nvml_error`, `get_all_vram_info`)를 가져오되, **호출마다 init/shutdown하던 것을 상시 초기화로 바꾼다**:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/gpu_info.py
# NVML 기반 GPU VRAM 정보 조회. UI(1초 폴링)와 서버(/hb/state)가 공용으로 쓴다.
# nvmlInit은 최초 1회만 수행하고, 조회 실패 시에만 재초기화한다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
from typing import Any, Dict, List

try:
    from pynvml import (
        nvmlInit, nvmlShutdown, nvmlDeviceGetCount,
        nvmlDeviceGetHandleByIndex, nvmlDeviceGetMemoryInfo, nvmlDeviceGetName,
    )
    _HAS_NVML = True
    _NVML_IMPORT_ERROR = None
except Exception as _e:
    _HAS_NVML = False
    _NVML_IMPORT_ERROR = f"{type(_e).__name__}: {_e}"

logger = logging.getLogger("system.gpu_info")

_LAST_NVML_ERROR: str | None = None
_DEVICE_ERRORS: Dict[int, str] = {}
_NVML_READY = False


def get_nvml_status() -> str | None:
    """마지막 GPU 목록 조회의 실패 사유를 돌려준다. 정상이면 None."""
    if not _HAS_NVML:
        return f"pynvml 로드 실패(미설치 또는 NVIDIA 드라이버 문제): {_NVML_IMPORT_ERROR}"
    return _LAST_NVML_ERROR


def _set_nvml_error(msg: str):
    global _LAST_NVML_ERROR
    if msg != _LAST_NVML_ERROR:
        logger.warning(f"GPU 목록 조회 실패: {msg}")
    _LAST_NVML_ERROR = msg


def _ensure_nvml() -> bool:
    global _NVML_READY
    if _NVML_READY:
        return True
    try:
        nvmlInit()
        _NVML_READY = True
        return True
    except Exception as e:
        _set_nvml_error(f"NVML 초기화 실패(NVIDIA 드라이버 확인 필요): {e}")
        return False


def _reset_nvml():
    """조회 실패 시 다음 호출에서 재초기화하도록 세션을 닫는다."""
    global _NVML_READY
    _NVML_READY = False
    try:
        nvmlShutdown()
    except Exception:
        pass


def get_all_vram_info() -> List[Dict[str, Any]]:
    global _LAST_NVML_ERROR
    infos: List[Dict[str, Any]] = []
    if not _HAS_NVML:
        return infos
    if not _ensure_nvml():
        return infos
    try:
        count = nvmlDeviceGetCount()
        for i in range(count):
            # GPU 하나가 이상 상태(GPU lost, 권한 등)여도 나머지 GPU는 계속 나열한다
            try:
                h = nvmlDeviceGetHandleByIndex(i)
                m = nvmlDeviceGetMemoryInfo(h)
                name = nvmlDeviceGetName(h)
            except Exception as e:
                msg = f"{type(e).__name__}: {e}"
                if _DEVICE_ERRORS.get(i) != msg:
                    _DEVICE_ERRORS[i] = msg
                    logger.warning(f"GPU {i} 정보 조회 실패, 목록에서 제외: {msg}")
                continue
            _DEVICE_ERRORS.pop(i, None)
            if isinstance(name, bytes):
                name = name.decode("utf-8")
            infos.append({
                "gpu_id": i,
                "gpu_name": name,
                "gpu_used": m.used // 1024 ** 2,
                "gpu_total": m.total // 1024 ** 2,
            })
        if count > 0 and not infos:
            _set_nvml_error(f"GPU {count}개가 감지되었으나 정보 조회에 모두 실패")
        else:
            _LAST_NVML_ERROR = None
    except Exception as e:
        _set_nvml_error(f"GPU 목록 조회 실패: {e}")
        _reset_nvml()
    return infos
```

- [ ] **Step 4: 참조 교체**

`Ui/ws_server.py`: L52~65와 L97~162의 NVML 코드를 삭제하고, 상단 Core import 묶음에 한 줄 추가:

```python
from Core.gpu_info import get_all_vram_info, get_nvml_status
```

(`/hb/state`와 `monitoring` op가 그대로 동작한다. `import pynvml` 흔적도 모두 제거.)

`Ui/controllers.py`: `import Ui.ws_server as ws_server` 삭제 → `import Core.gpu_info as gpu_info`. 파일 내 `ws_server.get_all_vram_info` 4곳(L319, L480, L699, L973)과 `ws_server.get_nvml_status`(L350)를 `gpu_info.`로 치환.

`tests/test_controllers.py`: `import Ui.ws_server as ws_server` → `import Core.gpu_info as gpu_info`, `monkeypatch.setattr(ws_server, ...)` 5곳을 `gpu_info`로 치환.

- [ ] **Step 5: 전체 테스트**

Run: `python -m pytest -q`
Expected: 기준선과 동일 개수 통과

- [ ] **Step 6: 커밋**

```bash
git add Core/gpu_info.py Ui/ws_server.py Ui/controllers.py tests/test_vram_info.py tests/test_controllers.py
git commit -m "refactor: extract NVML VRAM query into Core/gpu_info with persistent init"
```

이 시점부터 UI 프로세스는 FastAPI/transformers를 import하지 않는다 (기동 속도 개선 1차 달성).

---

### Task 2: `frame_gate` → Core 이동

**Files:**
- Move: `Ui/frame_gate.py` → `Core/frame_gate.py`
- Modify: `Ui/ws_server.py:50`, `tests/test_frame_gate.py:3`, `tests/test_ws_observe.py:15`

- [ ] **Step 1:** `tests/test_frame_gate.py`와 `tests/test_ws_observe.py`의 `from Ui.frame_gate import ...` → `from Core.frame_gate import ...` 로 수정
- [ ] **Step 2:** Run: `python -m pytest tests/test_frame_gate.py -q` → Expected: FAIL (`ModuleNotFoundError`)
- [ ] **Step 3:** `git mv Ui/frame_gate.py Core/frame_gate.py` 실행. `Ui/ws_server.py:50`을 `from Core.frame_gate import compute_dhash, hamming_distance`로 수정 (주석 L48~49도 삭제)
- [ ] **Step 4:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 5:** 커밋

```bash
git add Core/frame_gate.py Ui/ws_server.py tests/test_frame_gate.py tests/test_ws_observe.py
git rm --cached Ui/frame_gate.py 2>/dev/null; git add -A Ui/frame_gate.py 2>/dev/null
git commit -m "refactor: move frame_gate (pure image hashing) from Ui to Core"
```

---

### Task 3: `Core/server/audio_store.py` 분리 (경로 절대화 포함)

**Files:**
- Create: `Core/server/__init__.py` (빈 파일), `Core/server/audio_store.py`
- Modify: `Ui/ws_server.py`
- Test: `tests/test_audio_cleanup.py`

- [ ] **Step 1: 테스트 경로 교체 (실패 유도)**

`tests/test_audio_cleanup.py`: `import Ui.ws_server as ws_server` → `import Core.server.audio_store as audio_store`, `ws_server.` 참조 전부 `audio_store.`로 치환.

Run: `python -m pytest tests/test_audio_cleanup.py -q` → Expected: FAIL

- [ ] **Step 2: `Core/server/audio_store.py` 작성**

`Ui/ws_server.py`의 L71~83(경로/TTL 상수), L182~234(`cleanup_audio_files`, `_audio_cleanup_loop`, `AudioFileHandler`, `start_file_server`, `_file_server_thread`)를 본문 그대로 옮기되, 경로를 프로젝트 루트 기준 절대경로로 바꾼다. 새 파일 헤더와 변경 부분:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/audio_store.py
# TTS 음성 파일 저장/정리와 정적 파일 서버. 경로는 cwd와 무관하게 프로젝트
# 루트(Core/의 상위) 기준 절대경로로 고정한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import http.server
import os
import socketserver
import threading
import time
import uuid

import Core.server_config as server_config

_PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

AUDIO_SAVE_PATH = os.environ.get("AUDIO_SAVE_PATH") or os.path.join(_PROJECT_ROOT, "audio_files")
os.makedirs(AUDIO_SAVE_PATH, exist_ok=True)

TEMP_IMAGE_PATH = os.path.join(os.path.dirname(AUDIO_SAVE_PATH), "temp_images")
os.makedirs(TEMP_IMAGE_PATH, exist_ok=True)

AUDIO_TTL_SECONDS = 30 * 60
AUDIO_CLEANUP_INTERVAL = 10 * 60

FILE_SERVER_PORT = server_config.PORTS.AUDIO_SERVER_PORT
```

(이하 `cleanup_audio_files` / `_audio_cleanup_loop` / `AudioFileHandler` / `start_file_server` / `_file_server_thread` 본문은 원본 그대로.)

추가로, 세 핸들러에서 중복되던 "wav 저장 + URL 조립" 코드를 이 모듈의 공용 함수로 만든다:

```python
def store_wav(wav_bytes: bytes, request_host: str | None) -> tuple[str, str]:
    """wav 바이트를 저장하고 (파일명, 다운로드 URL)을 돌려준다."""
    fname = f"{uuid.uuid4()}.wav"
    with open(os.path.join(AUDIO_SAVE_PATH, fname), "wb") as f:
        f.write(wav_bytes)
    host = request_host or "localhost"
    if host == "0.0.0.0":
        host = "localhost"
    return fname, f"http://{host}:{FILE_SERVER_PORT}/{fname}"
```

- [ ] **Step 3: `Ui/ws_server.py`에서 해당 블록 삭제 후 import로 대체**

```python
from Core.server.audio_store import (
    AUDIO_SAVE_PATH, TEMP_IMAGE_PATH, AUDIO_TTL_SECONDS, AUDIO_CLEANUP_INTERVAL,
    cleanup_audio_files, _audio_cleanup_loop, start_file_server, store_wav,
)
```

세 핸들러(observe L568~579, notification L678~687, chat L768~777)의 wav 저장 블록을 `store_wav()` 호출로 교체:

```python
if wav_bytes is not None:
    audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
```

- [ ] **Step 4:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 5:** 커밋 — `git add Core/server tests/test_audio_cleanup.py Ui/ws_server.py` / `refactor: extract audio storage into Core/server/audio_store with absolute paths`

---

### Task 4: `Core/server/connection.py` 분리

**Files:**
- Create: `Core/server/connection.py`
- Modify: `Ui/ws_server.py`

- [ ] **Step 1:** `Ui/ws_server.py` L77~78(하트비트 상수), L88~89(`client_states`), L241~288(`ConnectionManager`, `manager`, `_heartbeat_loop`)을 새 파일로 옮긴다. 헤더:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/connection.py
# WebSocket 연결 수명 관리(등록/해제/하트비트)와 클라이언트별 관찰 상태 저장소.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import time
from typing import Any, Dict

from fastapi import WebSocket

HEARTBEAT_INTERVAL = 1.0
HEARTBEAT_TIMEOUT = 60.0

# 클라이언트별 화면 관찰 상태 저장소 (observe 핸들러가 사용)
client_states: Dict[str, Dict[str, Any]] = {}
```

(클래스/함수 본문은 원본 그대로. `manager = ConnectionManager()`와 `_heartbeat_loop`도 이 파일로.)

- [ ] **Step 2:** `Ui/ws_server.py`에서 삭제 후 대체 import:

```python
from Core.server.connection import client_states, manager, _heartbeat_loop
```

- [ ] **Step 3:** Run: `python -m pytest -q` → Expected: 전체 통과 (test_ws_observe는 `ws_server.client_states`를 쓰는데, re-export되므로 동작. 단 `monkeypatch.setattr(ws_server, "client_states", ...)`처럼 rebinding하는 테스트가 있으면 `Core.server.connection` 대상으로 수정)
- [ ] **Step 4:** 커밋 — `refactor: extract ConnectionManager/heartbeat into Core/server/connection`

---

### Task 5: `Core/server/handlers.py` 분리 + chat DB 누수 수정

**Files:**
- Create: `Core/server/handlers.py`
- Modify: `Ui/ws_server.py`
- Test: `tests/test_ws_observe.py`

- [ ] **Step 1: 테스트 경로 교체 (실패 유도)**

`tests/test_ws_observe.py`: `import Ui.ws_server as ws_server` → `import Core.server.handlers as handlers`로 바꾸고 `ws_server.handle_observe` / `ws_server.client_states` / `ws_server.generate_llm_response` / `ws_server.analyze_emotion` / `ws_server.TEMP_IMAGE_PATH` 등 monkeypatch·호출 대상을 `handlers.`로 치환한다. (`client_states`는 `handlers`가 `from Core.server.connection import client_states`로 들여오므로 `handlers.client_states`로 접근 가능.) L230의 운영 import 테스트는 Task 6에서 재작성하므로 일단 `@pytest.mark.skip(reason="Task 6에서 재작성")` 처리.

Run: `python -m pytest tests/test_ws_observe.py -q` → Expected: FAIL

- [ ] **Step 2: `Core/server/handlers.py` 작성**

`Ui/ws_server.py`의 L165~179(`ws_error`, `_cleanup_temp_images`)와 L456~813(4개 핸들러)을 본문 그대로 옮긴다. 헤더:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers.py
# WebSocket op 핸들러(observe / notification / chat / feedback).
# 무거운 LLM/TTS 호출은 asyncio.to_thread로 이벤트 루프 밖에서 실행한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import os
import re
import threading
import time
import traceback
from collections import deque
from datetime import datetime

from fastapi import WebSocket

import Core.llm_handler as llm_handler
import Core.memory as memory
import Core.server_config as server_config
from Core.emotion_analyzer import analyze_emotion
from Core.frame_gate import compute_dhash, hamming_distance
from Core.llm_handler import generate_llm_response, InputTypeValue
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.connection import client_states
from Core.sql import MySQLManager
from Core.tts_client import text_to_speech
```

- [ ] **Step 3: chat 핸들러의 DB 커넥션 누수 수정**

`handle_chat` 내 `db = MySQLManager()` 사용부를 try/finally로 감싼다:

```python
    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = MySQLManager()
    try:
        try:
            context_tokens = int(getattr(server_config.LLM, "CONTEXT", 4096))
        except (ValueError, TypeError):
            context_tokens = 4096
        recent_logs, past_summary = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, context_tokens
        )
    finally:
        db.close()
```

- [ ] **Step 4:** `Ui/ws_server.py`에서 해당 블록을 삭제하고 대체 import:

```python
from Core.server.handlers import (
    ws_error, handle_observe, handle_notification, handle_chat, handle_feedback,
)
```

- [ ] **Step 5:** Run: `python -m pytest -q` → Expected: 전체 통과 (skip 1)
- [ ] **Step 6:** 커밋 — `refactor: extract WS op handlers into Core/server/handlers; fix chat DB connection leak`

---

### Task 6: `Core/server/app.py` 완성, `Ui/ws_server.py` 삭제, 기동 경로 전환

**Files:**
- Create: `Core/server/app.py`
- Delete: `Ui/ws_server.py`
- Modify: `Ui/server_control.py`, `Ui/controllers.py`
- Test: `tests/test_ws_observe.py` (운영 import 테스트 재작성)

- [ ] **Step 1: `Core/server/app.py` 작성**

`Ui/ws_server.py`에 남은 전부를 옮긴다 — L295~331(`check_port_open`, `wait_for_services`, `init_server_settings`), L334~402(`lifespan`), L409~449(app 생성 + `/health`, `/hb/state`, `/restart`, `/upload/image`), L820~877(`websocket_endpoint`). 헤더:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/app.py
# Lucia 메인 FastAPI 서버. uvicorn 진입점: "Core.server.app:app" (cwd=프로젝트 루트)
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import os
import threading
import time
import uuid
from contextlib import asynccontextmanager

from fastapi import (
    BackgroundTasks, FastAPI, File, HTTPException, Request,
    UploadFile, WebSocket, WebSocketDisconnect, status,
)
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

import Core.server_config as server_config
from Core.emotion_analyzer import analyze_emotion
from Core.gpu_info import get_all_vram_info
from Core.llm_handler import init_tokenizer
from Core.runtime_control import restart_auto
from Core.server.audio_store import (
    AUDIO_TTL_SECONDS, FILE_SERVER_PORT, TEMP_IMAGE_PATH,
    _audio_cleanup_loop, cleanup_audio_files, start_file_server,
)
from Core.server.connection import _heartbeat_loop, manager
from Core.server.handlers import (
    handle_chat, handle_feedback, handle_notification, handle_observe,
)
from Core import intent_router
from Core.sql import MySQLManager
from Core.tts_client import text_to_speech

SERVER_IS_READY = False
```

원본에서 안 쓰이던 import(`gc`, `ast`, `urllib.request`, `RedirectResponse`, `PlainTextResponse`, `ADMIN_TOKEN` 등)는 옮기지 않는다. `sys.path.append` 트릭도 불필요 (정식 패키지 import이므로) — 제거.

- [ ] **Step 2: 기동 지점 수정**

`Ui/controllers.py` `SystemController.__init__` (L152~165):

```python
        project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))

        # 1. ServerControl 초기화 (백그라운드 서버 프로세스 관리)
        self.ctrl = ServerControl(
            workdir=project_root,
            module_spec="Core.server.app:app",
            host="0.0.0.0",
            port=3545,
            venv_dir=None,
            python_exe=None,
            parent=self.w,
        )
```

`Ui/server_control.py` `start()` L208: `project_root = os.path.abspath(os.path.join(self.workdir, ".."))` → `project_root = self.workdir` (workdir가 이제 프로젝트 루트이므로). `_prepare_environment()` L358의 `open("./config.json", ...)`은 cwd 의존을 없애기 위해 `open(server_config.DEFAULT_CFG, "r", encoding="utf-8")`로 교체.

- [ ] **Step 3: `Ui/ws_server.py` 삭제**

`git rm Ui/ws_server.py`. 프로젝트 전체에서 `ws_server` 잔여 참조를 검색(`grep -rn "ws_server" Ui Core ui_main.py tests`)해 0건인지 확인.

- [ ] **Step 4: 운영 import 테스트 재작성**

`tests/test_ws_observe.py`의 skip했던 테스트를 새 운영 방식으로 교체:

```python
def test_server_app_imports_like_production():
    """운영 기동(uvicorn Core.server.app:app, cwd=프로젝트 루트)과 동일한 방식으로 import돼야 한다."""
    project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    env = {k: v for k, v in os.environ.items() if k != "PYTHONPATH"}
    result = subprocess.run(
        [sys.executable, "-c", "import Core.server.app"],
        cwd=project_root,
        env=env,
        capture_output=True,
        text=True,
        timeout=180,
    )
    assert result.returncode == 0, f"운영 방식 import 실패:\n{result.stderr[-2000:]}"
```

- [ ] **Step 5:** Run: `python -m pytest -q` → Expected: 전체 통과 (skip 0)
- [ ] **Step 6: 수동 스모크 (필수)**

`python ui_main.py` 실행 → 시작 버튼 → Main/LLM/Audio 상태가 running으로 전환되는지, `http://127.0.0.1:3545/health` 응답 확인 후 정지·종료. (LLM 모델 미설정 환경이면 Main+Audio 기동까지만 확인.)

- [ ] **Step 7:** 커밋 — `refactor!: relocate FastAPI server to Core/server package (uvicorn Core.server.app:app, cwd=project root)`

---

### Task 7: `Core/process_utils.py` 분리

**Files:**
- Create: `Core/process_utils.py`
- Modify: `Ui/server_control.py`
- Test: `tests/test_process_utils.py` (신규)

- [ ] **Step 1: 신규 테스트 작성 (실패 유도)**

```python
# tests/test_process_utils.py
import socket

from Core.process_utils import is_port_free


def test_is_port_free_detects_bound_port():
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        s.bind(("127.0.0.1", 0))
        s.listen(1)
        port = s.getsockname()[1]
        assert is_port_free("127.0.0.1", port) is False
    assert is_port_free("127.0.0.1", port) is True
```

Run: `python -m pytest tests/test_process_utils.py -q` → Expected: FAIL (`ModuleNotFoundError`)

- [ ] **Step 2: `Core/process_utils.py` 작성**

`Ui/server_control.py`의 `_is_port_free`(L648), `_pids_listening_on`(L673), `_terminate_tree`(L684), `_force_free_port`(L707) 본문을 **모듈 함수**로 옮긴다 (self 제거, psutil try-import 포함):

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/process_utils.py
# 포트 점유 확인과 프로세스 트리 종료 유틸. Qt 의존 없음.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import socket
import time
from typing import Set

try:
    import psutil
except ImportError:
    psutil = None

logger = logging.getLogger("system.process_utils")


def is_port_free(host: str, port: int) -> bool: ...          # 원본 L648~654 본문
def pids_listening_on(port: int) -> Set[int]: ...            # 원본 L673~682 본문
def terminate_tree(pid: int, timeout: float = 2.0): ...      # 원본 L684~705 본문
def force_free_port(port: int, retries: int = 2) -> bool: ...# 원본 L707~716 본문 (self._pids_listening_on → pids_listening_on 등 내부 호출명만 수정)
```

- [ ] **Step 3:** `Ui/server_control.py`에서 4개 메서드 삭제, `from Core.process_utils import is_port_free, terminate_tree, force_free_port` 추가, 호출부 치환 (`self._is_port_free(` → `is_port_free(`, `self._terminate_tree(` → `terminate_tree(`, `self._force_free_port(` → `force_free_port(`). psutil import 블록(L21~25)도 server_control에서 제거.
- [ ] **Step 4:** Run: `python -m pytest -q` → Expected: 기존 + 신규 1개 통과
- [ ] **Step 5:** 커밋 — `refactor: extract port/process-tree utilities into Core/process_utils`

---

### Task 8: `Ui/server_status_view.py` 분리

**Files:**
- Create: `Ui/server_status_view.py`
- Modify: `Ui/server_control.py`, `tests/test_server_control.py` (필요 시)

- [ ] **Step 1: `ServerStatusView` 클래스 작성**

`Ui/server_control.py` L721~805(`_update_controls`, `_update_status_widget`, `_update_status_in_widget`, `_update_status_out_widget`, `_update_status_llm`, `_update_status_tts`, `_update_status_audio`, `_mark_error_hint`)를 새 클래스로 옮긴다:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/server_status_view.py
# 서버 상태를 버튼/상태 위젯에 색·텍스트로 반영하는 표시 전용 클래스.
# 프로세스 제어 로직은 Ui/server_control.py에 있다.
# ──────────────────────────────────────────────────────────────────────────────
from PyQt5.QtWidgets import QPushButton, QTextBrowser


class ServerStatusView:
    def __init__(self, controls: dict):
        # controls: {"startstop","restart","status_in","status_out","status_llm","status_tts","status_audio"}
        self._controls = controls
```

메서드는 원본 본문 그대로 앞의 `_`만 떼어 옮긴다: `update_controls(status)`, `update_status_in(status, error_hint=False)`, `update_status_out(...)`, `update_status_llm(status)`, `update_status_tts(status)`, `update_status_audio(status)`, `mark_error_hint(current_status)` (원본 `_mark_error_hint`는 `self._status`를 읽으므로 인자로 받게 변경). `_update_status_widget`은 내부 헬퍼로 유지. `mark_error_hint`가 참조하던 `server_config.TTS.TTS_ENABLE` 때문에 `import Core.server_config as server_config` 필요.

- [ ] **Step 2:** `Ui/server_control.py`에서 해당 메서드 삭제, `__init__`에서 `self.view = ServerStatusView(self._controls)` 생성(`bind_controls`에서 controls 딕셔너리가 채워진 뒤에도 같은 dict 객체를 공유하므로 참조 유지됨), 호출부를 일괄 치환:
  - `self._update_status_in_widget(` → `self.view.update_status_in(`
  - `self._update_status_out_widget(` → `self.view.update_status_out(`
  - `self._update_status_llm(` → `self.view.update_status_llm(`
  - `self._update_status_tts(` → `self.view.update_status_tts(`
  - `self._update_status_audio(` → `self.view.update_status_audio(`
  - `self._update_controls` (시그널 연결 포함) → `self.view.update_controls`
  - `self._mark_error_hint()` → `self.view.mark_error_hint(self._status)`
- [ ] **Step 3:** Run: `python -m pytest -q` → Expected: 전체 통과. `tests/test_server_control.py`가 `_update_status_*`를 직접 monkeypatch하면 `view` 대상으로 수정.
- [ ] **Step 4:** 커밋 — `refactor: split status widget rendering out of ServerControl into ServerStatusView`

---

### Task 9: `Ui/nav_controller.py` 분리

**Files:**
- Create: `Ui/nav_controller.py`
- Modify: `Ui/controllers.py`, `ui_main.py:30`

- [ ] **Step 1:** `Ui/controllers.py` L73~143(`NavController` 전체)을 `Ui/nav_controller.py`로 이동. 헤더:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/nav_controller.py
# StackedWidget 페이지 전환(네비게이션) 컨트롤러.
# ──────────────────────────────────────────────────────────────────────────────
import logging

from PyQt5.QtWidgets import QDialog

logger = logging.getLogger("system.controllers")
```

- [ ] **Step 2:** `ui_main.py:30` → `from Ui.nav_controller import NavController` / `from Ui.controllers import SystemController` 두 줄로 분리. `Ui/controllers.py`에서 NavController 삭제.
- [ ] **Step 3:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 4:** 커밋 — `refactor: move NavController to Ui/nav_controller`

---

### Task 10: `Ui/gpu_panel.py` 분리

**Files:**
- Create: `Ui/gpu_panel.py`
- Modify: `Ui/controllers.py`, `tests/test_controllers.py`

- [ ] **Step 1: `GpuPanel` 클래스 작성**

`Ui/controllers.py`에서 GPU 위젯 관련 메서드 전부를 옮긴다 — `_update_gpu_info`(L317), `_setup_gpu_widget`(L359), `_setup_tts_gpu_widget`(L418), `_setup_filter_gpu_widget`(L427), `_setup_radio_gpu_widget`(L436), `_update_gpu_usage`(L477), `on_gpu_checkbox_clicked`(L550), `_update_parallel_checkbox_state`(L564). 메서드 본문은 그대로, `self.w` 참조 구조도 동일하게 유지:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/gpu_panel.py
# LLM/TTS/필터 탭의 GPU 슬롯 위젯(이미지·라벨·체크박스·라디오) 셋업과
# 1초 주기 VRAM 사용량 모니터링. 5슬롯 상한은 의도된 설계(.ui 위젯 5세트).
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
from functools import partial

from PyQt5.QtCore import Qt, QTimer
from PyQt5.QtGui import QPixmap
from PyQt5.QtWidgets import QDialog, QGraphicsColorizeEffect

import Core.gpu_info as gpu_info

logger = logging.getLogger("system.controllers")


class GpuPanel:
    def __init__(self, root: QDialog):
        self.w = root
        self._known_gpu_count = 0

    def start_monitoring(self):
        """1초 주기 VRAM 모니터링 타이머를 시작한다."""
        self.gpu_timer = QTimer(self.w)
        self.gpu_timer.timeout.connect(self.update_gpu_usage)
        self.gpu_timer.start(1000)

    def collect_gpu_settings(self):
        """save_config용: 현재 위젯 상태에서 GPU 설정 값을 수집한다.
        반환: (gpu_index_str, gpu_split_str, gpu_list, tts_gpu_val, filter_gpu_val)"""
        ...  # 원본 save_config L955~997의 GPU 수집 블록을 그대로 이관
```

공개 메서드 이름은 `update_gpu_info`, `update_gpu_usage`(앞 `_` 제거), 나머지 셋업 헬퍼는 `_` 유지.

- [ ] **Step 2:** `SystemController`에서 해당 메서드 삭제, `__init__`의 `_init_ui_components`에서:

```python
        self.gpu = GpuPanel(self.w)
        self.gpu.update_gpu_info()
        self.gpu.start_monitoring()
```

`save_config`의 GPU 수집 블록(L955~997)을 `self.gpu.collect_gpu_settings()` 호출로 교체. `load_config`의 `_validate_gpu_config` / `_apply_gpu_config`는 Task 11에서 함께 이동하므로 이 태스크에서는 `gpu_info.get_all_vram_info()` 참조만 유지.

- [ ] **Step 3:** `tests/test_controllers.py`에서 `SystemController`의 GPU 메서드를 직접 호출/패치하는 부분을 `sc.gpu.` 경유로 수정.
- [ ] **Step 4:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 5:** 커밋 — `refactor: extract GPU slot widgets and VRAM monitoring into Ui/gpu_panel`

---

### Task 11: `Ui/config_binding.py` 분리

**Files:**
- Create: `Ui/config_binding.py`
- Modify: `Ui/controllers.py`, `tests/test_controllers.py`

- [ ] **Step 1: `ConfigBinder` 클래스 작성**

`Ui/controllers.py`의 설정 입출력 전부를 옮긴다 — `load_config`(L684), `_validate_gpu_config`(L724), `_apply_basic_config`(L736), `_apply_gpu_config`(L756), `_refresh_mmproj_display`(L792), `_apply_llm_tts_ui`(L805), `_apply_filter_ui`(L882), `save_config`(L921), `_fetch_and_apply`(L1111), `on_command_fetch*` 4종(L1095~1109). 본문 그대로, 의존성은 생성자 주입:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/config_binding.py
# config.json / MySQL ↔ UI 위젯 값 매핑 (로드/저장/DB fetch).
# 위젯 게터·세터 헬퍼(get_text/set_spin 등)는 이 파일에만 존재한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os

from PyQt5.QtWidgets import QDialog

import Core.gpu_info as gpu_info
import Core.server_config as server_config
from Core.sql import MySQLManager
from Ui.gpu_panel import GpuPanel

CONFIG_PATH = "config.json"
logger = logging.getLogger("system.controllers")


class ConfigBinder:
    def __init__(self, root: QDialog, gpu_panel: GpuPanel, server_ctrl):
        self.w = root
        self.gpu = gpu_panel
        self.ctrl = server_ctrl  # save 후 재시작용 (ServerControl)
```

`save_config` 내부의 GPU 수집 블록은 `self.gpu.collect_gpu_settings()` 호출(Task 10에서 만든 것), TTS 상태 동기화 콜백(`_update_tts_ui_state`, `_update_filter_gpu_ui_state`)은 SystemController 메서드이므로 `_apply_llm_tts_ui`/`_apply_filter_ui` 끝의 동기화 두 블록은 SystemController가 load 후 직접 호출하도록 옮긴다 (아래 Step 2).

- [ ] **Step 2:** `SystemController`는 `self.cfg = ConfigBinder(self.w, self.gpu, self.ctrl)`를 만들고:
  - `self.load_config()` → `self.cfg.load_config()` 후:

```python
        yes_btn = getattr(self.w, "TTSEnableButtonYes", None)
        if yes_btn:
            self._update_tts_ui_state(yes_btn.isChecked())
        yes_btn = getattr(self.w, "FilterGpuEnableYes", None)
        if yes_btn:
            self._update_filter_gpu_ui_state(yes_btn.isChecked())
```

  - `on_apply` → `self.cfg.save_config()`
  - `_connect_buttons`의 LoadCommandButton 4종 연결 대상 → `self.cfg.on_command_fetch*`
- [ ] **Step 3:** `tests/test_controllers.py`의 load/save 관련 참조를 `sc.cfg.` 경유로 수정.
- [ ] **Step 4:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 5:** 커밋 — `refactor: extract config load/save/DB-fetch into Ui/config_binding`

---

### Task 12: controllers 마무리 — `Ui/system_controller.py` + `Ui/download_controller.py`, `Ui/controllers.py` 삭제

**Files:**
- Create: `Ui/system_controller.py`, `Ui/download_controller.py`
- Delete: `Ui/controllers.py`
- Modify: `ui_main.py`, `tests/test_controllers.py`

- [ ] **Step 1:** `DownloadController`(L1135~1219)를 `Ui/download_controller.py`로 그대로 이동 (헤더: `import logging, os` + `from Ui.download_task import DownloadTask` try-import + `logger = logging.getLogger("system.controllers")`).
- [ ] **Step 2:** 남은 `SystemController`(+ `format_register_report`, `MODEL_*` 상수, `_set_text`, 각종 on_* 핸들러, `_init_download_controller`)를 `Ui/system_controller.py`로 이동. import 정리:

```python
from Ui.config_binding import ConfigBinder
from Ui.download_controller import DownloadController
from Ui.gpu_panel import GpuPanel
from Ui.server_control import ServerControl
from Core.sql import MySQLManager
import Core.server_config as server_config
```

- [ ] **Step 3:** `git rm Ui/controllers.py`. `ui_main.py` → `from Ui.system_controller import SystemController`. `tests/test_controllers.py` → `from Ui.system_controller import SystemController`.
- [ ] **Step 4:** 잔여 참조 검색: `grep -rn "Ui.controllers\|from Ui import controllers" .` → 0건 확인.
- [ ] **Step 5:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 6: 수동 스모크 (필수)** — `python ui_main.py` 기동, 탭 전환·설정 저장/로드·GPU 표시 확인.
- [ ] **Step 7:** 커밋 — `refactor!: dissolve Ui/controllers into nav/system/gpu/config/download modules`

---

### Task 13: `Core/sql_schema.py` 분리

**Files:**
- Create: `Core/sql_schema.py`
- Modify: `Core/sql.py`, `tests/test_sql_register.py` (경로만)

- [ ] **Step 1:** `Core/sql.py`에서 스키마 정의부를 옮긴다 — `insert_default_server_settings`(L461~553)의 DDL/기본값과 `register_schema`(L695~776)의 테이블/컬럼 명세를 `Core/sql_schema.py`로 이동. 형태는 "명세는 모듈 상수 + 로직은 모듈 함수, `MySQLManager`는 위임":

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/sql_schema.py
# 서버가 요구하는 MySQL 테이블/컬럼 명세와 프로비저닝(register) 로직.
# 런타임 자동 DDL은 금지 — UI의 'SQL 테이블 등록' 버튼에서만 호출된다.
# ──────────────────────────────────────────────────────────────────────────────
```

`register_schema(host, database, user, password, port) -> dict` 함수 시그니처와 반환 형식(`{"ok", "created", "added", "error"}`)은 기존과 동일하게 유지하고, `Core/sql.py`의 `MySQLManager.register_schema`는 한 줄 위임으로 남긴다:

```python
    def register_schema(self, host, database, user, password, port):
        from Core.sql_schema import register_schema
        return register_schema(host, database, user, password, port)
```

(`insert_default_server_settings`도 같은 방식으로 위임. 호출부인 `Ui/system_controller.py`·`tests/test_sql_register.py`는 수정 불필요하지만, 테스트가 내부 SQL 문자열을 직접 검사한다면 상수 import 경로를 `Core.sql_schema`로 바꾼다.)

- [ ] **Step 2:** Run: `python -m pytest tests/test_sql_register.py tests/test_sql_filter.py -q` → Expected: PASS
- [ ] **Step 3:** Run: `python -m pytest -q` → Expected: 전체 통과
- [ ] **Step 4:** 커밋 — `refactor: extract MySQL schema spec/provisioning into Core/sql_schema`

---

### Task 14: 마무리 정리 + 전체 검증

**Files:**
- Modify: 잔여 파일 소소한 정리

- [ ] **Step 1: 죽은 코드/불필요 항목 제거**
  - `Ui/untitled_back.ui`, `Ui/_scratch/` — 백업/실험 파일. **삭제 전 사용자에게 확인** (임의 삭제 금지).
  - 각 파일의 미사용 import 검사: `python -m pyflakes Ui Core ui_main.py 2>/dev/null || pip install pyflakes` 후 보고된 미사용 import만 제거 (동작 변경 금지).
  - `Ui/` 아래 `audio_files/`, `temp_images/` 폴더는 Task 3의 경로 절대화로 더 이상 쓰이지 않는다 — 내용 확인 후 사용자 확인 하에 삭제.
- [ ] **Step 2: 최종 전체 테스트**

Run: `python -m pytest -q`
Expected: 기준선 이상 통과, skip 0

- [ ] **Step 3: 최종 수동 스모크**

`python ui_main.py` → 서버 시작 → WS 클라이언트 접속 가능 확인(`/health` 200) → 설정 저장 → 재시작 → 정지 → 종료.

- [ ] **Step 4:** 커밋 — `chore: remove dead imports and obsolete files after restructure`

---

## Self-Review 결과

- **CLAUDE.md 요구 1 (난해한 코드 풀기)**: Task 5~13이 담당 — 876줄 ws_server → 4개 모듈, 1,218줄 controllers → 5개 모듈, 805줄 server_control → 3개 모듈, 817줄 sql → 2개 모듈. ✅
- **CLAUDE.md 요구 2 (Ui/Core 재배치)**: Task 1~6 — Qt 없는 코드(ws_server, frame_gate, gpu_info, process_utils, sql_schema)가 모두 Core로. Ui에는 PyQt5 import 파일만 남음. ✅
- **성능 최적화**: UI 프로세스의 FastAPI/transformers import 제거(Task 1), NVML 매초 init/shutdown 제거(Task 1), chat DB 커넥션 누수 수정(Task 5), wav 저장 중복 3벌 → 1함수(Task 3). ✅
- **위험 지점**: Task 6의 기동 경로 전환이 가장 위험 — 수동 스모크를 태스크 내 필수 단계로 포함했다. Ui의 `audio_files` 상대경로 → 절대경로 전환은 Task 3에 명시.
- **타입/시그니처 일관성**: `store_wav`는 Task 3에서 정의, Task 5·6에서 동일 시그니처로 사용. `collect_gpu_settings`는 Task 10 정의, Task 11 사용. `register_schema` 반환 dict 형식은 기존 `format_register_report`와 호환 유지. ✅
