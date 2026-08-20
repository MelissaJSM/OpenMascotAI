# 화면 관찰(Observe) 파이프라인 단일 호출 재설계 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스크린샷 관찰 파이프라인을 "dHash 게이트 + 단일 페르소나 LLM 호출(grammar 강제 JSON)" 구조로 재작성해 2단계 호출·점수 휴리스틱·정규식 폴백을 제거한다.

**Architecture:** 서버가 프레임 수신 시 dHash로 변화 없는 프레임을 코드 수준에서 폐기하고, 변화 시에만 페르소나+롤링 관찰 메모+최근 발화 이력+현재 이미지 1장으로 LLM을 1회 호출한다. 출력은 json_schema grammar로 `{"observation", "speak", "utterance"}`를 강제하며, 코드는 최소 발화 간격 하드 리밋만 담당한다.

**Tech Stack:** Python 3.10, FastAPI/WebSocket, llama-cpp-python(MTMDChatHandler), Pillow, pytest(monkeypatch, tmp_path)

**스펙:** `docs/superpowers/specs/2026-07-10-observe-pipeline-redesign-design.md`

**⚠️ 실행 환경 주의:**
- 이 프로젝트(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)는 자체 git 리포가 아니라 **홈 디렉터리(`C:\Users\USERNAME`) 전체가 리포 루트**다. `git add`는 반드시 **프로젝트 루트(cwd) 기준 상대 경로**로만 하라 (예: `git add Core/server_config.py`). 리포 루트 기준 경로(`Documents/GitHub/Lucia_backup/...`)를 쓰면 cwd 기준으로 이중 결합되어 실패한다.
- 이 리포는 거대해서 `git commit`이 2분을 넘길 수 있다. 커밋 명령은 타임아웃을 300초 이상으로 잡고, 타임아웃이 나더라도 `git log -1 --oneline`으로 커밋 생성 여부를 먼저 확인하라 (커밋은 이미 성공했을 수 있다).
- 모든 명령의 작업 디렉터리는 프로젝트 루트(`...\Lucia_backup`)다. 테스트 실행: `python -m pytest`.

---

## 파일 구조 개요

| 파일 | 작업 | 책임 |
|---|---|---|
| `Core/server_config.py` | 수정 | `OBSERVE_HASH_THRESHOLD`, `OBSERVE_MIN_SPEAK_INTERVAL` 설정 로드 |
| `config.json` | 수정 | 위 두 키 추가 |
| `Ui/frame_gate.py` | 신규 | dHash 계산 + 해밍 거리 (순수 함수, Pillow만 의존) |
| `Core/LlamaCpp/server.py` | 수정 | `response_format` 요청 필드를 chat handler로 전달 |
| `Core/llm_handler.py` | 수정 | `_build_observe_messages` 재작성, `_execute_llm_request`에 `response_format` 경로, OBSERVE 스키마 상수 |
| `Ui/ws_server.py` | 수정 | `handle_observe` 재작성(게이트→단일 호출→하드 리밋), 상태 구조 교체, disconnect 정리 |
| `tests/test_server_config.py` | 수정 | 설정 키 테스트 추가 |
| `tests/test_frame_gate.py` | 신규 | dHash 게이트 테스트 |
| `tests/test_llamacpp_server.py` | 수정 | `ChatRequestConfig.response_format` 테스트 추가 |
| `tests/test_llm_handler.py` | 수정 | 관찰 메시지 빌더/response_format 주입 테스트 추가 |
| `tests/test_ws_observe.py` | 신규 | `handle_observe` 흐름 테스트 (LLM/TTS mock) |
| `tests/manual_observe_schema_check.py` | 신규 | MTMDChatHandler grammar 존중 여부 수동 검증 스크립트 |

---

### Task 1: 관찰 설정 키 추가 (`OBSERVE_HASH_THRESHOLD`, `OBSERVE_MIN_SPEAK_INTERVAL`)

**Files:**
- Modify: `Core/server_config.py` (LLM 클래스 및 `_apply`)
- Modify: `config.json`
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_config.py` 끝에 추가:

```python
import pytest


@pytest.fixture
def restore_config_after():
    """_apply()가 모듈 전역 상태를 바꾸므로 테스트 후 실제 config.json으로 복원한다."""
    yield
    server_config.reload()


def test_observe_settings_defaults(restore_config_after):
    server_config._apply({})
    assert server_config.LLM.OBSERVE_HASH_THRESHOLD == 10
    assert server_config.LLM.OBSERVE_MIN_SPEAK_INTERVAL == 60


def test_observe_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "OBSERVE_HASH_THRESHOLD": 5,
        "OBSERVE_MIN_SPEAK_INTERVAL": 120,
    })
    assert server_config.LLM.OBSERVE_HASH_THRESHOLD == 5
    assert server_config.LLM.OBSERVE_MIN_SPEAK_INTERVAL == 120
```

주의: 이 파일 상단에 이미 `import Core.server_config as server_config`(또는 동등 import)가 있는지 확인하고, 없으면 추가하라. `pytest` import도 파일에 없으면 추가.

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_server_config.py -v -k observe`
Expected: FAIL — `AttributeError: ... has no attribute 'OBSERVE_HASH_THRESHOLD'`

- [ ] **Step 3: 구현**

`Core/server_config.py`의 `LLM` 클래스에서 `SUMMARY_MAX_TOKENS = 600` 줄 바로 아래에 추가:

```python
    # 화면 관찰(Observe) 설정
    OBSERVE_HASH_THRESHOLD = 10      # dHash 해밍 거리 임계값 (64비트 중, 미만이면 프레임 폐기)
    OBSERVE_MIN_SPEAK_INTERVAL = 60  # 관찰 발화 최소 간격 (초)
```

`_apply()`의 `LLM.MEMORY_SUMMARY_ENABLE = ...` 줄 바로 아래에 추가:

```python
    LLM.OBSERVE_HASH_THRESHOLD = int(data.get("OBSERVE_HASH_THRESHOLD", 10))
    LLM.OBSERVE_MIN_SPEAK_INTERVAL = int(data.get("OBSERVE_MIN_SPEAK_INTERVAL", 60))
```

`config.json`의 `"MEMORY_SUMMARY_ENABLE": true,` 줄 아래에 추가:

```json
    "OBSERVE_HASH_THRESHOLD": 10,
    "OBSERVE_MIN_SPEAK_INTERVAL": 60,
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 전부 PASS (기존 테스트 포함)

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: add observe hash threshold and min speak interval settings"
```

**🚨 보안: `config.json`은 절대 git add 하지 마라.** DB 비밀번호 등 민감 정보가 들어 있어 `.gitignore`로 제외되어 있다. config.json 수정은 로컬 파일로만 반영한다.

(참고: 리포 루트가 홈 디렉터리이므로 위 경로가 맞다. 프로젝트 루트에서 실행 시 `git add Core/server_config.py config.json tests/test_server_config.py`처럼 상대 경로도 동작한다.)

---

### Task 2: dHash 게이트 유틸 (`Ui/frame_gate.py`)

**Files:**
- Create: `Ui/frame_gate.py`
- Test: `tests/test_frame_gate.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_frame_gate.py` 신규 작성:

```python
from PIL import Image, ImageDraw

from Ui.frame_gate import compute_dhash, hamming_distance


def _save_gradient(path: str, reverse: bool = False):
    """좌→우 밝기 그라데이션. reverse=True면 방향이 반대라 dHash 전 비트가 뒤집힌다."""
    img = Image.new("L", (320, 200))
    for x in range(320):
        v = 255 - int(x * 255 / 319) if reverse else int(x * 255 / 319)
        for y in range(200):
            img.putpixel((x, y), v)
    img.convert("RGB").save(path, "JPEG")


def test_identical_images_have_zero_distance(tmp_path):
    p1 = str(tmp_path / "a.jpg")
    p2 = str(tmp_path / "b.jpg")
    _save_gradient(p1)
    _save_gradient(p2)
    assert hamming_distance(compute_dhash(p1), compute_dhash(p2)) == 0


def test_small_change_stays_below_default_threshold(tmp_path):
    """구석의 작은 UI 변화(커서 깜빡임, 시계 등)는 기본 임계값(10) 미만이어야 한다."""
    p1 = str(tmp_path / "a.jpg")
    p2 = str(tmp_path / "b.jpg")
    _save_gradient(p1)
    img = Image.open(p1).convert("RGB")
    draw = ImageDraw.Draw(img)
    draw.rectangle([0, 0, 20, 20], fill=(0, 0, 0))  # 320x200 중 20x20 박스만 변경
    img.save(p2, "JPEG")
    dist = hamming_distance(compute_dhash(p1), compute_dhash(p2))
    assert 0 <= dist < 10


def test_screen_switch_exceeds_threshold(tmp_path):
    """화면 전환급 변화(그라데이션 반전 = 전 비트 반전)는 임계값을 크게 넘어야 한다."""
    p1 = str(tmp_path / "a.jpg")
    p2 = str(tmp_path / "b.jpg")
    _save_gradient(p1)
    _save_gradient(p2, reverse=True)
    dist = hamming_distance(compute_dhash(p1), compute_dhash(p2))
    assert dist >= 32


def test_dhash_is_64_bits(tmp_path):
    p1 = str(tmp_path / "a.jpg")
    _save_gradient(p1)
    h = compute_dhash(p1)
    assert isinstance(h, int)
    assert 0 <= h < (1 << 64)
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_frame_gate.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Ui.frame_gate'`

- [ ] **Step 3: 구현**

`Ui/frame_gate.py` 신규 작성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/frame_gate.py
# 스크린샷 프레임의 변화 감지 게이트.
# 9x8 그레이스케일 축소 후 인접 픽셀 밝기 비교(dHash)로 64비트 지문을 만들고,
# 해밍 거리로 두 프레임의 시각적 차이를 측정한다. LLM 호출 없이 코드로만 동작.
# ──────────────────────────────────────────────────────────────────────────────
from PIL import Image


def compute_dhash(image_path: str) -> int:
    """이미지 파일의 64비트 dHash를 계산한다."""
    with Image.open(image_path) as img:
        gray = img.convert("L").resize((9, 8), Image.LANCZOS)
        pixels = list(gray.getdata())

    bits = 0
    for row in range(8):
        for col in range(8):
            left = pixels[row * 9 + col]
            right = pixels[row * 9 + col + 1]
            bits = (bits << 1) | (1 if left > right else 0)
    return bits


def hamming_distance(a: int, b: int) -> int:
    """두 dHash 사이에 다른 비트 수 (0~64)."""
    return bin(a ^ b).count("1")
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_frame_gate.py -v`
Expected: 4개 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Documents/GitHub/Lucia_backup/Ui/frame_gate.py Documents/GitHub/Lucia_backup/tests/test_frame_gate.py
git commit -m "feat: add dHash frame gate for observe pipeline"
```

---

### Task 3: LlamaCpp 서버에 `response_format` 전달 경로 추가

**Files:**
- Modify: `Core/LlamaCpp/server.py` (`ChatRequestConfig` 및 엔드포인트)
- Test: `tests/test_llamacpp_server.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_server.py` 끝에 추가 (파일 상단 import에 `from Core.LlamaCpp.server import ChatRequestConfig`가 이미 있는지 확인, 없으면 테스트 함수 안에서 import):

```python
def test_chat_request_config_accepts_response_format():
    from Core.LlamaCpp.server import ChatRequestConfig
    req = ChatRequestConfig(
        messages=[{"role": "user", "content": "hi"}],
        response_format={
            "type": "json_object",
            "schema": {"type": "object", "properties": {"speak": {"type": "boolean"}}},
        },
    )
    assert req.response_format["type"] == "json_object"
    assert req.response_format["schema"]["properties"]["speak"]["type"] == "boolean"


def test_chat_request_config_response_format_defaults_to_none():
    from Core.LlamaCpp.server import ChatRequestConfig
    req = ChatRequestConfig(messages=[{"role": "user", "content": "hi"}])
    assert req.response_format is None
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_llamacpp_server.py -v -k response_format`
Expected: FAIL — pydantic이 `response_format` 필드를 모르거나 `AttributeError`

- [ ] **Step 3: 구현**

`Core/LlamaCpp/server.py`의 `ChatRequestConfig`에서 `stop: Optional[List[str]] = None` 줄 아래에 추가:

```python
    # 구조화 출력: {"type": "json_object", "schema": {...}} 형태.
    # 스키마가 있으면 llama.cpp grammar로 변환되어 출력이 문법 수준에서 강제된다.
    response_format: Optional[Dict[str, Any]] = None
```

같은 파일의 엔드포인트에서 기존 핸들러 호출부:

```python
        async with gpu_lock:
            result = await run_in_threadpool(
                chat_handler,
                llama=llm,
                messages=messages_for_llama,
                max_tokens=req.max_tokens,
                stop=stop_conditions,
                enable_thinking=not req.no_think,
                **sampler_kwargs,
            )
```

를 다음으로 교체:

```python
        handler_kwargs: Dict[str, Any] = dict(
            llama=llm,
            messages=messages_for_llama,
            max_tokens=req.max_tokens,
            stop=stop_conditions,
            enable_thinking=not req.no_think,
            **sampler_kwargs,
        )
        if req.response_format:
            handler_kwargs["response_format"] = req.response_format

        async with gpu_lock:
            result = await run_in_threadpool(chat_handler, **handler_kwargs)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_llamacpp_server.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Documents/GitHub/Lucia_backup/Core/LlamaCpp/server.py Documents/GitHub/Lucia_backup/tests/test_llamacpp_server.py
git commit -m "feat: pass response_format through llama-cpp server to chat handler"
```

---

### Task 4: `llm_handler` 관찰 경로 재작성 (스키마 상수 + 메시지 빌더 + response_format 주입)

**Files:**
- Modify: `Core/llm_handler.py`
- Test: `tests/test_llm_handler.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llm_handler.py` 끝에 추가:

```python
import json


def _set_persona(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나({userName}/{characterName})")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")


def test_build_observe_messages_layout(monkeypatch):
    """관찰 메시지는 [페르소나+관찰 지침 system] → [최근 발화 assistant 턴들] → [user] 순서."""
    _set_persona(monkeypatch)
    history = [
        {"role": "assistant", "content": "첫 번째 발화"},
        {"role": "assistant", "content": "두 번째 발화"},
    ]
    msgs = llm_handler._build_observe_messages("[지금까지의 관찰 메모]\n없음", history)

    assert msgs[0]["role"] == "system"
    assert "페르소나(멜리사/루시아)" in msgs[0]["content"]
    assert "[관찰 모드 지침]" in msgs[0]["content"]
    assert msgs[1] == {"role": "assistant", "content": "첫 번째 발화"}
    assert msgs[2] == {"role": "assistant", "content": "두 번째 발화"}
    assert msgs[-1]["role"] == "user"
    assert "[지금까지의 관찰 메모]" in msgs[-1]["content"]


def test_build_observe_messages_without_history(monkeypatch):
    _set_persona(monkeypatch)
    msgs = llm_handler._build_observe_messages("메모 없음", None)
    assert [m["role"] for m in msgs] == ["system", "user"]


def test_observe_request_includes_response_format_schema(monkeypatch):
    """OBSERVE 모드는 grammar 강제를 위해 response_format(json_schema)을 서버로 보내야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(data, files=None):
        captured["req"] = json.loads(data["request_json"])
        return {"choices": [{"message": {"content": '{"observation": "x", "speak": false}'}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="관찰해줘",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.OBSERVE,
        emotion="",
        image_paths=None,
    )

    rf = captured["req"]["response_format"]
    assert rf["type"] == "json_object"
    assert rf["schema"]["required"] == ["observation", "speak"]
    assert set(rf["schema"]["properties"].keys()) == {"observation", "speak", "utterance"}
    assert out == '{"observation": "x", "speak": false}'


def test_chat_request_does_not_include_response_format(monkeypatch):
    """일반 채팅은 자유 텍스트여야 하므로 response_format이 없어야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(
        llm_handler, "preprocess_webrag",
        lambda **kwargs: {"best_text": ""},
    )

    captured = {}

    def fake_call(data, files=None):
        captured["req"] = json.loads(data["request_json"])
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="안녕",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
    )

    assert "response_format" not in captured["req"]
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_llm_handler.py -v -k "observe or response_format"`
Expected: FAIL — `_build_observe_messages`가 새 시그니처(2인자)가 아니고, `response_format` 키 부재

- [ ] **Step 3: 구현**

`Core/llm_handler.py`에서 기존 `_build_observe_messages` 함수 전체(비전 분석 엔진 프롬프트 포함)를 삭제하고 다음으로 교체:

```python
# 관찰 모드 구조화 출력 스키마: grammar로 강제되어 출력이 항상 이 형태의 JSON이다.
OBSERVE_RESPONSE_FORMAT = {
    "type": "json_object",
    "schema": {
        "type": "object",
        "properties": {
            "observation": {"type": "string"},
            "speak": {"type": "boolean"},
            "utterance": {"type": "string"},
        },
        "required": ["observation", "speak"],
    },
}


def _build_observe_messages(user_input, history_log=None):
    """관찰 모드: 페르소나를 유지한 채 단일 호출로 관찰 메모 갱신 + 발화 판단 + 대사
    생성을 모두 처리한다. history_log에는 캐릭터의 최근 관찰 발화가 assistant 턴으로
    들어와, 반복 회피가 외부 카운터가 아닌 자연스러운 대화 맥락으로 동작한다."""
    persona = server_config.LLM.LLM_CHAT_FORMAT.format(
        userName=server_config.LLM.LLM_USER_NAME,
        characterName=server_config.LLM.LLM_CHARACTER_NAME,
    )
    observe_instruction = (
        "\n\n[관찰 모드 지침]\n"
        f"당신은 지금 {server_config.LLM.LLM_USER_NAME}님의 컴퓨터 화면을 옆에서 지켜보고 있습니다.\n"
        "1. 첨부된 스크린샷과 [지금까지의 관찰 메모]를 비교해, 다음 관찰 때 맥락이 이어지도록 "
        "현재 상황을 'observation'에 한두 문장으로 갱신해 서술하십시오.\n"
        "2. 말을 걸 가치가 있는 새로운 변화나 흥미로운 상황일 때만 'speak'를 true로 하십시오. "
        "사소한 변화라면 false입니다.\n"
        "3. 'speak'가 true면 'utterance'에 캐릭터로서 할 말을 한국어 한 문장으로 쓰십시오.\n"
        "4. 대화 기록에 있는 당신의 최근 발언과 의미가 겹치는 말은 하지 마십시오. "
        "겹치면 'speak'를 false로 하십시오.\n"
    )
    messages = [{"role": "system", "content": persona + observe_instruction}]
    if isinstance(history_log, list) and history_log:
        messages.extend(history_log)
    messages.append({"role": "user", "content": user_input})
    return messages
```

`_execute_llm_request` 시그니처를 변경:

```python
def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, response_format: Optional[dict] = None):
```

같은 함수에서 `req_dict = { ... }` 정의 직후에 추가:

```python
    if response_format:
        req_dict["response_format"] = response_format
```

`generate_llm_response`의 OBSERVE 분기를 다음으로 교체:

```python
    # 🟢 [1] 관찰 모드: 페르소나 단일 호출 + grammar 강제 JSON
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input, recent_conversation)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    response_format=OBSERVE_RESPONSE_FORMAT)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_llm_handler.py -v`
Expected: 전부 PASS (기존 테스트 포함)

- [ ] **Step 5: 커밋**

```bash
git add Documents/GitHub/Lucia_backup/Core/llm_handler.py Documents/GitHub/Lucia_backup/tests/test_llm_handler.py
git commit -m "feat: single persona observe call with grammar-enforced JSON output"
```

---

### Task 5: `handle_observe` 재작성 (게이트 → 단일 호출 → 하드 리밋)

**Files:**
- Modify: `Ui/ws_server.py` (`handle_observe` 전체 교체, import 추가, `ConnectionManager.disconnect` 정리)
- Test: `tests/test_ws_observe.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_ws_observe.py` 신규 작성:

```python
import asyncio
import json
import os
import time
from collections import deque
from types import SimpleNamespace

import pytest
from PIL import Image

import Core.server_config as server_config
import Ui.ws_server as ws_server
from Ui.frame_gate import compute_dhash


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


def _fresh_state(**overrides):
    state = {
        "memo": "",
        "last_hash": None,
        "recent_utterances": deque(maxlen=5),
        "last_speak_ts": 0.0,
        "is_processing": False,
    }
    state.update(overrides)
    return state


@pytest.fixture
def observe_env(tmp_path, monkeypatch):
    monkeypatch.setattr(ws_server, "TEMP_IMAGE_PATH", str(tmp_path))
    monkeypatch.setattr(server_config.TTS, "TTS_ENABLE", False)
    monkeypatch.setattr(ws_server, "analyze_emotion", lambda text: "Neutral")
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10, raising=False)
    monkeypatch.setattr(server_config.LLM, "OBSERVE_MIN_SPEAK_INTERVAL", 60, raising=False)
    ws_server.client_states.clear()

    img_path = tmp_path / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    yield SimpleNamespace(image_id="frame.jpg", image_path=str(img_path))
    ws_server.client_states.clear()


def test_static_frame_dropped_without_llm_call(observe_env, monkeypatch):
    """직전 처리 프레임과 dHash가 같으면 LLM을 부르지 않고 조용히 폐기 + 파일 삭제."""
    called = []
    monkeypatch.setattr(ws_server, "generate_llm_response",
                        lambda **kw: called.append(kw) or "{}")
    ws_server.client_states["c1"] = _fresh_state(
        memo="기존 메모",
        last_hash=compute_dhash(observe_env.image_path),
    )

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert called == []
    assert ws.sent == []
    assert not os.path.exists(observe_env.image_path)
    assert ws_server.client_states["c1"]["memo"] == "기존 메모"


def test_speak_true_sends_result_and_updates_state(observe_env, monkeypatch):
    def fake_llm(**kwargs):
        return json.dumps({
            "observation": "유저가 에디터에서 코드를 보고 있음",
            "speak": True,
            "utterance": "오, 그 코드 재밌어 보여요!",
        })

    monkeypatch.setattr(ws_server, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = ws_server.client_states["c1"]
    assert state["memo"] == "유저가 에디터에서 코드를 보고 있음"
    assert list(state["recent_utterances"]) == ["오, 그 코드 재밌어 보여요!"]
    assert state["last_hash"] is not None
    assert state["last_speak_ts"] > 0
    assert state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)

    assert len(ws.sent) == 1
    res = ws.sent[0]
    assert res["op"] == "observe_result"
    assert res["should_speak"] is True
    assert res["llm_response"] == "오, 그 코드 재밌어 보여요!"
    assert res["emotion"] == "Neutral"


def test_speak_false_updates_memo_but_not_utterances(observe_env, monkeypatch):
    def fake_llm(**kwargs):
        return json.dumps({"observation": "같은 화면 계속", "speak": False, "utterance": ""})

    monkeypatch.setattr(ws_server, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = ws_server.client_states["c1"]
    assert state["memo"] == "같은 화면 계속"
    assert list(state["recent_utterances"]) == []
    assert ws.sent[0]["should_speak"] is False
    assert ws.sent[0]["llm_response"] is None


def test_speak_suppressed_by_min_interval(observe_env, monkeypatch):
    """하드 리밋: 최근에 말했으면 speak=true여도 강제 침묵. 단 메모는 갱신."""
    def fake_llm(**kwargs):
        return json.dumps({"observation": "새로운 상황", "speak": True, "utterance": "말할래요!"})

    monkeypatch.setattr(ws_server, "generate_llm_response", fake_llm)
    ws_server.client_states["c1"] = _fresh_state(last_speak_ts=time.time())

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = ws_server.client_states["c1"]
    assert ws.sent[0]["should_speak"] is False
    assert state["memo"] == "새로운 상황"
    assert list(state["recent_utterances"]) == []


def test_recent_utterances_fed_back_as_assistant_history(observe_env, monkeypatch):
    """최근 발화가 assistant 턴으로 LLM 호출에 들어가야 한다 (반복 회피 맥락)."""
    captured = {}

    def fake_llm(**kwargs):
        captured.update(kwargs)
        return json.dumps({"observation": "x", "speak": False})

    monkeypatch.setattr(ws_server, "generate_llm_response", fake_llm)
    ws_server.client_states["c1"] = _fresh_state(
        recent_utterances=deque(["예전에 한 말"], maxlen=5),
    )

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert captured["recent_conversation"] == [{"role": "assistant", "content": "예전에 한 말"}]
    assert captured["inputType"] == ws_server.InputTypeValue.OBSERVE
    assert captured["image_paths"] == [observe_env.image_path]


def test_invalid_json_ignores_tick_and_keeps_state(observe_env, monkeypatch):
    """grammar 강제로 사실상 발생 불가지만, 파싱 실패 시 상태 불변 + 무응답 + 파일 삭제."""
    monkeypatch.setattr(ws_server, "generate_llm_response", lambda **kw: "JSON 아님")

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = ws_server.client_states["c1"]
    assert ws.sent == []
    assert state["memo"] == ""
    assert state["last_hash"] is None
    assert state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)


def test_busy_state_drops_frame_and_deletes_file(observe_env, monkeypatch):
    called = []
    monkeypatch.setattr(ws_server, "generate_llm_response",
                        lambda **kw: called.append(kw) or "{}")
    ws_server.client_states["c1"] = _fresh_state(is_processing=True)

    ws = FakeWebSocket()
    asyncio.run(ws_server.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert called == []
    assert ws.sent == []
    assert not os.path.exists(observe_env.image_path)
    # 진행 중 플래그는 원래 작업 소유이므로 건드리지 않는다
    assert ws_server.client_states["c1"]["is_processing"] is True
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_ws_observe.py -v`
Expected: FAIL — 기존 `handle_observe`는 warm-up/score 로직이라 상태 키(`memo`, `last_hash`)가 없어 전멸

- [ ] **Step 3: 구현**

`Ui/ws_server.py` 상단 import 구역(`from datetime import datetime` 근처)에 추가:

```python
from collections import deque

from Ui.frame_gate import compute_dhash, hamming_distance
```

`[STATE STORE]` 주석의 `client_states` 선언은 그대로 두고, `handle_observe` 함수 **전체**를 다음으로 교체 (기존 warm-up/score/cooldown/actor_prompt/`SPEECH_THRESHOLD` 코드는 전부 삭제된다):

```python
async def handle_observe(websocket: WebSocket, client_id: str, data: dict):
    user_name = data.get("user_name")
    if user_name:
        server_config.LLM.LLM_USER_NAME = user_name

    current_image_id = data.get("image_id")
    if not current_image_id:
        return
    current_image_path = os.path.join(TEMP_IMAGE_PATH, current_image_id)
    if not os.path.exists(current_image_path):
        return

    if client_id not in client_states:
        client_states[client_id] = {
            "memo": "",                           # 롤링 관찰 메모 (모델이 매 호출 갱신)
            "last_hash": None,                    # 직전 '처리된' 프레임의 dHash
            "recent_utterances": deque(maxlen=5), # 최근 발화 (assistant 턴으로 주입)
            "last_speak_ts": 0.0,                 # 발화 하드 리밋용
            "is_processing": False,
        }
    state = client_states[client_id]

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기
    if state.get("is_processing"):
        _cleanup_temp_images([current_image_path])
        return

    # [Gate 1] dHash: 직전에 '처리된' 프레임과 비교한다. 폐기된 프레임으로 기준을
    # 갱신하지 않으므로, 느리게 변하는 화면도 드리프트가 누적되면 결국 게이트를 넘는다.
    try:
        current_hash = compute_dhash(current_image_path)
    except Exception as e:
        print(f"⚠️ Observe: dHash 계산 실패 ({e})")
        _cleanup_temp_images([current_image_path])
        return

    threshold = int(getattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10))
    last_hash = state.get("last_hash")
    if last_hash is not None and hamming_distance(current_hash, last_hash) < threshold:
        _cleanup_temp_images([current_image_path])
        return

    state["is_processing"] = True
    try:
        memo = state["memo"] or "아직 관찰 기록이 없습니다. 이번이 첫 관찰입니다."
        history = [{"role": "assistant", "content": u} for u in state["recent_utterances"]]
        now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        user_content = (
            f"[지금까지의 관찰 메모]\n{memo}\n\n"
            f"[현재 시간]\n{now_str}\n\n"
            "첨부된 현재 화면을 보고 지침에 따라 JSON으로 응답하십시오."
        )

        def run_observe():
            return generate_llm_response(
                user_input=user_content,
                recent_conversation=history,
                inputType=InputTypeValue.OBSERVE,
                emotion="",
                image_paths=[current_image_path],
            )

        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=30.0)
        except asyncio.TimeoutError:
            print("⚠️ Observe: LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            return

        try:
            res = json.loads(raw)
        except (json.JSONDecodeError, TypeError):
            print(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
            return
        if not isinstance(res, dict):
            print(f"⚠️ Observe: 예상 밖 JSON 타입({type(res).__name__}). 틱 무시.")
            return

        observation = (res.get("observation") or "").strip()
        speak = bool(res.get("speak"))
        utterance = (res.get("utterance") or "").strip()

        # LLM 호출이 성공했으므로 이 프레임을 '처리된 프레임' 기준으로 확정
        state["last_hash"] = current_hash
        if observation:
            state["memo"] = observation

        reason = "Model decision"
        if speak and not utterance:
            speak = False
            reason = "Empty utterance"

        # [Gate 2] 발화 하드 리밋: 최소 간격 미만이면 강제 침묵 (메모는 이미 갱신됨)
        min_interval = int(getattr(server_config.LLM, "OBSERVE_MIN_SPEAK_INTERVAL", 60))
        if speak and (time.time() - state["last_speak_ts"]) < min_interval:
            speak = False
            reason = f"Rate-limited ({min_interval}s)"

        emotion_res = "Neutral"
        audio_filename = None
        audio_url = None

        if speak:
            def process_tts(text):
                tts_text = re.sub(r'[^ -￿]', '', text)
                emo = analyze_emotion(text)
                wav_bytes = text_to_speech(tts_text, emo) if server_config.TTS.TTS_ENABLE else None
                return emo, wav_bytes

            try:
                emo, wav_bytes = await asyncio.to_thread(process_tts, utterance)
                emotion_res = emo
                if wav_bytes is not None:
                    fname = f"{uuid.uuid4()}.wav"
                    with open(os.path.join(AUDIO_SAVE_PATH, fname), "wb") as f:
                        f.write(wav_bytes)
                    host = websocket.url.hostname or "localhost"
                    if host == "0.0.0.0":
                        host = "localhost"
                    audio_filename = fname
                    audio_url = f"http://{host}:{FILE_SERVER_PORT}/{fname}"
            except Exception as e:
                print(f"⚠️ Observe TTS Error: {e}")

            state["recent_utterances"].append(utterance)
            state["last_speak_ts"] = time.time()

        await websocket.send_json({
            "op": "observe_result",
            "should_speak": speak,
            "llm_response": utterance if speak else None,
            "reason": reason,
            "emotion": emotion_res,
            "audio_filename": audio_filename,
            "audio_url": audio_url,
        })
        print(f"👀 Observe[{client_id}]: speak={speak} ({reason}) / memo: {state['memo'][:60]}")

    except Exception as e:
        print(f"⚠️ Observe Error: {e}")
        traceback.print_exc()
    finally:
        # 프레임 파일은 어떤 경로로든 이 틱이 끝나면 즉시 삭제한다 (과거 이미지 보관 없음)
        _cleanup_temp_images([current_image_path])
        if client_id in client_states:
            client_states[client_id]["is_processing"] = False
```

주의: 위 코드에서 Gate 0/Gate 1의 조기 return은 `is_processing`을 아직 잡기 전이므로 `finally` 블록을 타지 않는다. 그래서 각 조기 return 직전에 `_cleanup_temp_images`를 직접 호출한다.

`ConnectionManager.disconnect`에서 기존 `stored_images` 정리 블록:

```python
            if client_id in client_states:
                state = client_states.pop(client_id)
                stored_images = state.get("stored_images", [])
                if stored_images:
                    _cleanup_temp_images(stored_images)
```

를 다음으로 교체 (프레임 파일은 틱마다 즉시 삭제되므로 상태만 제거):

```python
            client_states.pop(client_id, None)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_ws_observe.py -v`
Expected: 7개 전부 PASS

- [ ] **Step 5: 전체 테스트 회귀 확인**

Run: `python -m pytest -v`
Expected: 전부 PASS

- [ ] **Step 6: 커밋**

```bash
git add Documents/GitHub/Lucia_backup/Ui/ws_server.py Documents/GitHub/Lucia_backup/tests/test_ws_observe.py
git commit -m "feat: rewrite handle_observe as dHash-gated single persona call"
```

---

### Task 6: MTMDChatHandler의 `response_format` 존중 여부 실기기 검증 (수동)

**Files:**
- Create: `tests/manual_observe_schema_check.py` (CI 아님, 수동 실행 — 기존 `manual_summary_check.py` 관례)
- (검증 실패 시에만) Modify: `Core/LlamaCpp/server.py`

- [ ] **Step 1: 수동 검증 스크립트 작성**

`tests/manual_observe_schema_check.py` 신규 작성:

```python
"""수동 실행 스크립트: MTMDChatHandler가 response_format(json_schema)을 존중하는지 확인.

사용법 (LLM 서버가 떠 있는 상태에서, 프로젝트 루트 기준):
    python tests/manual_observe_schema_check.py                # 텍스트만
    python tests/manual_observe_schema_check.py 스크린샷.jpg    # 이미지 포함 (실전과 동일 경로)

성공 기준: RAW 출력이 곧바로 json.loads 가능하고 observation/speak 키가 있어야 한다.
실패 시: 계획 Task 6 Step 3의 grammar 폴백을 Core/LlamaCpp/server.py에 적용한다.
"""
import json
import sys

import requests

URL = "http://127.0.0.1:8000/v1/chat/completions"

req = {
    "model": "manual-check",
    "messages": [
        {"role": "system", "content": "화면을 관찰하고 JSON으로만 응답하십시오."},
        {"role": "user", "content": "[지금까지의 관찰 메모]\n없음\n\n현재 상황을 관찰해 JSON으로 응답하십시오."},
    ],
    "max_response_tokens": 256,
    "no_think": True,
    "response_format": {
        "type": "json_object",
        "schema": {
            "type": "object",
            "properties": {
                "observation": {"type": "string"},
                "speak": {"type": "boolean"},
                "utterance": {"type": "string"},
            },
            "required": ["observation", "speak"],
        },
    },
}

files = None
if len(sys.argv) > 1:
    files = [("images", ("screen.jpg", open(sys.argv[1], "rb"), "image/jpeg"))]

resp = requests.post(URL, data={"request_json": json.dumps(req)}, files=files, timeout=120)
resp.raise_for_status()
content = resp.json()["choices"][0]["message"]["content"]
print("RAW:", content)
parsed = json.loads(content)  # 여기서 예외가 나면 response_format 미존중
assert "observation" in parsed and "speak" in parsed
print("✅ response_format 존중 확인:", parsed)
```

- [ ] **Step 2: LLM 서버를 띄우고 스크립트 실행**

UI에서 서버를 기동하거나 기존 방식대로 LLM 서버(포트 8000)를 띄운 뒤:

Run: `python tests/manual_observe_schema_check.py` (가능하면 실제 스크린샷 경로도 넘겨 이미지 경로 재검증)
Expected: `✅ response_format 존중 확인: {...}` 출력

- [ ] **Step 3 (검증 실패 시에만): grammar 직접 변환 폴백 적용**

Step 2에서 `json.loads`가 실패하면(핸들러가 response_format을 무시하면), `Core/LlamaCpp/server.py`의 Task 3에서 넣은 분기:

```python
        if req.response_format:
            handler_kwargs["response_format"] = req.response_format
```

를 다음으로 교체:

```python
        if req.response_format:
            # MTMDChatHandler가 response_format을 무시하는 버전 대응:
            # 스키마를 llama.cpp grammar로 직접 변환해 넘긴다 (문법 수준 강제, 효과 동일).
            schema = req.response_format.get("schema")
            if schema:
                from llama_cpp.llama_grammar import LlamaGrammar
                handler_kwargs["grammar"] = LlamaGrammar.from_json_schema(json.dumps(schema))
            else:
                handler_kwargs["response_format"] = req.response_format
```

적용 후 서버 재시작 → Step 2를 다시 실행해 성공 확인.

- [ ] **Step 4: 커밋**

```bash
git add Documents/GitHub/Lucia_backup/tests/manual_observe_schema_check.py
git commit -m "test: add manual response_format compliance check for observe schema"
```

(Step 3을 적용했다면 `Documents/GitHub/Lucia_backup/Core/LlamaCpp/server.py`도 함께 add하고 메시지에 grammar 폴백 적용을 명시.)

---

### Task 7: 최종 회귀 확인

- [ ] **Step 1: 전체 테스트**

Run: `python -m pytest -v`
Expected: 전부 PASS

- [ ] **Step 2: 죽은 참조 확인**

이번 재설계로 삭제된 심볼이 코드 어디에도 남아 있지 않은지 확인:

Run: `grep -rn "SPEECH_THRESHOLD\|stored_images\|last_spoken\|actor_prompt" Core Ui tests --include="*.py"`
Expected: 출력 없음 (매치 0건)

- [ ] **Step 3: 커밋 로그 확인**

Run: `git log --oneline -7`
Expected: Task 1~6의 커밋이 모두 존재

---

## Self-Review 체크 결과

- **스펙 커버리지:** 설정 키(Task 1), dHash 게이트(Task 2), response_format 전달(Task 3), 스키마/빌더/주입(Task 4), handle_observe 재작성·상태 구조·disconnect·하드 리밋·정리(Task 5), MTMD 검증+폴백(Task 6) — 스펙 1~9절 모두 대응 태스크 있음.
- **플레이스홀더:** 없음. 모든 코드 블록 완결.
- **타입 일관성:** `compute_dhash`/`hamming_distance` 이름과 시그니처가 Task 2 정의 = Task 5 사용 일치. `OBSERVE_RESPONSE_FORMAT` 상수명 Task 4 정의 = 스키마 필드 Task 6 스크립트와 일치. 상태 키(`memo`/`last_hash`/`recent_utterances`/`last_speak_ts`/`is_processing`)가 Task 5 구현·테스트 전반에서 동일.
