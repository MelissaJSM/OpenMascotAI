# LLM 요청 종류별 KV 슬롯 고정(id_slot) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관찰(observe)·요약·알림 요청이 채팅의 llama-server KV 캐시를 덮어쓰지 않도록, 요청 종류별로 슬롯을 고정하고(`id_slot`) 기동 인자에 `-np 4 --kv-unified`와 컨텍스트 예비분을 명시한다.

**Architecture:** `Core/LlamaCpp/server_args.py`에 슬롯 수·예비분 상수와 `llm_context_with_reserve()` 순수 함수를 두고, `build_server_args()`가 `-np`/`--kv-unified`를 항상 넣는다. `Core/manager/supervisor_launch._build_llm_invocation`이 `-c`를 `align_context(CONTEXT) + 4096`으로 계산한다. `Core/llm_handler.py`는 `SLOT_*` 상수를 정의하고 `_execute_llm_request`/`run_summary_request`가 payload에 `id_slot`을 넣는다. UI의 CONTEXT·히스토리 예산·max_tokens 계산은 불변.

**Tech Stack:** Python 3.13 · llama.cpp llama-server(win-vulkan-b10509, OpenAI 호환 `/v1/chat/completions`의 `id_slot` 필드) · pytest

**Spec:** `docs/superpowers/specs/2026-08-21-llm-slot-pinning-design.md`

> **계획 드리프트 (2026-08-21, 구현 중):** Task 1~3은 계획대로 구현·커밋했으나(88251e9 / 79aa867 / 08178b7),
> Task 4 실측에서 **kv_unified에서는 다른 슬롯 요청이 끝나면 채팅 슬롯 KV가 통째로 사라져(cache_n=0)**
> 슬롯 고정이 무의미함을 확인했다(텍스트/이미지 요청 무관, `--swa-full`로도 동일). 분리 실험 후
> **`-np 2 --no-kv-unified`, `-c = 2×CONTEXT`, 채팅=슬롯0 단독 / 관찰·요약·알림·피드백=슬롯1 공유**로
> 변경해 5e900cb로 커밋했다. 따라서 아래 Task 1~3의 `--kv-unified`·`SLOT_RESERVE_TOKENS`·
> `llm_context_with_reserve`·"4슬롯 상이" 서술은 최종 코드와 다르다 — 최종 계약은 스펙 2.1/3.2(개정) 참조.
> (`-np 4 --no-kv-unified`는 VRAM +4GB라 기각, `-np 2`는 24.7GB로 현재 unified 25.4GB보다 낮음.)

**실행 환경 메모 (작업자 필독)**
- 리포 루트: `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI` (브랜치 `main`). 서버 코드는 `OpenMascotAI_Server/` 아래. 아래 경로는 전부 `OpenMascotAI_Server/` 기준, 명령도 거기서 실행.
- 테스트: `venv/Scripts/python.exe -m pytest <경로> -q` (pytest.ini가 `pythonpath = .`).
- 커밋은 리포 루트에서 `git add OpenMascotAI_Server/...`. 커밋 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- `tests/test_server_args.py`의 `_pairs(args)`는 `['-np','4']`를 `{'-np':'4'}`로, 단독 플래그(`--kv-unified`)는 값 `None`으로 만든다.
- `tests/test_llm_handler.py`는 `monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)`로 payload를 포착하는 패턴을 쓴다. `_set_persona(monkeypatch)` 헬퍼가 같은 파일 안에 이미 있다.

---

## 파일 구조

| 파일 | 역할 | 변경 |
|---|---|---|
| `Core/LlamaCpp/server_args.py` | llama-server 인자 조립(순수 함수) | `LLM_N_SLOTS`, `SLOT_RESERVE_TOKENS`, `llm_context_with_reserve()`, `build_server_args`에 `-np`/`--kv-unified` |
| `Core/manager/supervisor_launch.py` | 기동 인자 구성 | `_build_llm_invocation`의 `-c` 계산에 예비분 |
| `Core/llm_handler.py` | LLM 요청 | `SLOT_*` 상수, `_execute_llm_request(id_slot=)`, 종류별 배정, 요약 `id_slot` |
| `tests/test_server_args.py` | 인자 테스트 | `-np`/`--kv-unified`/예비분 테스트 |
| `tests/manager/test_supervisor_launch_ctx.py` (신규) | `_build_llm_invocation` 컨텍스트 테스트 | `-c = align(CONTEXT)+4096` |
| `tests/test_llm_handler.py` | 요청 테스트 | 종류별 `id_slot` 테스트 |

---

### Task 1: server_args — 슬롯 수·예비분 상수와 `-np`/`--kv-unified`

**Files:**
- Modify: `Core/LlamaCpp/server_args.py`
- Test: `tests/test_server_args.py`

- [ ] **Step 1: 실패하는 테스트 추가** — `tests/test_server_args.py` 끝에:

```python
# ──────────────────────────────────────────────────────────────────────────────
# 슬롯 고정(id_slot) 계약 — 슬롯 수·unified KV·컨텍스트 예비분
# ──────────────────────────────────────────────────────────────────────────────
from Core.LlamaCpp.server_args import (LLM_N_SLOTS, SLOT_RESERVE_TOKENS,
                                       llm_context_with_reserve)


def test_parallel_slots_and_unified_kv_always_explicit():
    """요청별 id_slot 고정은 슬롯 수 계약에 의존하므로 -np와 --kv-unified를 항상 명시한다
    (llama.cpp의 자동값 변화에 휘둘리지 않도록)."""
    args = build_server_args(**_base_kwargs())
    got = _pairs(args)
    assert got["-np"] == str(LLM_N_SLOTS)
    assert LLM_N_SLOTS == 4
    assert "--kv-unified" in args


def test_context_with_reserve_adds_fixed_headroom():
    """채팅 외 슬롯(관찰·요약·알림)이 공유 KV에서 쓸 예비분 4096을 더한다."""
    assert SLOT_RESERVE_TOKENS == 4096
    assert llm_context_with_reserve(10240) == 10240 + 4096
    assert llm_context_with_reserve(4096) == 8192
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_server_args.py -q`
Expected: ImportError (`LLM_N_SLOTS` 없음) 로 수집 단계 실패.

- [ ] **Step 3: 구현** — `Core/LlamaCpp/server_args.py`

`from Core.LlamaCpp.mmproj import find_mmproj_file` 아래에 상수·함수 추가:

```python
# llama-server 슬롯 수 — Core/llm_handler의 SLOT_*(요청 종류별 id_slot) 계약의 상한.
# 채팅(0)·관찰(1)·요약(2)·알림/피드백(3). 자동값(-np -1)도 현재 4이지만, 슬롯 번호
# 계약이 llama.cpp 기본값 변화에 휘둘리지 않도록 항상 명시한다.
LLM_N_SLOTS = 4

# 공유(unified) KV에서 채팅 외 슬롯(관찰 ≈1.9k, 요약 ≈1.5k, 알림)이 쓸 예비분.
# 실측(2026-08-21, gemma-4 31B): -c 10240→16384에 VRAM +0.5GB.
SLOT_RESERVE_TOKENS = 4096


def llm_context_with_reserve(context: int) -> int:
    """llama-server에 넘길 -c: UI 컨텍스트(채팅 예산의 기준) + 다른 슬롯용 예비분.

    UI의 CONTEXT·히스토리 예산·max_tokens 계산은 그대로 두고 서버 쪽 버퍼만 키운다."""
    return int(context) + SLOT_RESERVE_TOKENS
```

`build_server_args`의 `args = [...]` 리스트에서 `"--no-ui",` 줄 다음(리스트 닫기 전)에 추가:

```python
        "-np", str(LLM_N_SLOTS),   # 요청별 id_slot 고정 계약 (Core/llm_handler.SLOT_*)
        "--kv-unified",            # 슬롯들이 KV 버퍼를 공유 — 슬롯 수만큼 VRAM이 늘지 않는다
```

그리고 docstring 끝에 한 줄: `-np/--kv-unified는 항상 명시한다 — 요청별 id_slot 고정(Core/llm_handler) 계약.`

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_server_args.py -q`
Expected: 전부 PASS (기존 20 + 2).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/LlamaCpp/server_args.py OpenMascotAI_Server/tests/test_server_args.py
git commit -m "feat(server): llama-server 기동 인자에 -np 4 --kv-unified 명시 + 컨텍스트 예비분 상수(llm_context_with_reserve) (슬롯 고정 1/3)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: supervisor_launch — `-c`에 예비분 적용

**Files:**
- Modify: `Core/manager/supervisor_launch.py` (`_build_llm_invocation`)
- Create: `tests/manager/test_supervisor_launch_ctx.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/manager/test_supervisor_launch_ctx.py`:

```python
"""_build_llm_invocation — llama-server -c 에 슬롯 예비분이 더해지는지."""
from types import SimpleNamespace

import Core.server_config as server_config
from Core.LlamaCpp.server_args import SLOT_RESERVE_TOKENS
from Core.manager.supervisor_launch import SupervisorLaunchMixin


def _pairs(args):
    out = {}
    for i in range(len(args) - 1):
        out.setdefault(args[i], args[i + 1])
    return out


def test_llm_context_flag_includes_slot_reserve(monkeypatch, restore_config_after):
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 10240)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "D:/m")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "model.gguf")
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "100")
    monkeypatch.setattr(server_config.LLM, "CPU_THREADS", 4)
    monkeypatch.setattr(server_config.LLM, "CACHE_QUANT", "f16")
    server_bin = SimpleNamespace(exe_path="D:/bin/llama-server.exe", bin_dir="D:/bin", env={})

    args, cwd = SupervisorLaunchMixin._build_llm_invocation(
        SimpleNamespace(), server_bin=server_bin, mmproj_path="D:/m/mmproj.gguf",
        lora_path="", mtp_path="", mtp_enabled=False, llm_api_key="k")

    assert _pairs(args)["-c"] == str(10240 + SLOT_RESERVE_TOKENS)
    assert cwd == "D:/bin"


def test_llm_context_flag_aligns_before_reserve(monkeypatch, restore_config_after):
    """UI 값이 256 배수가 아니면 먼저 올림 보정(align_context)한 뒤 예비분을 더한다."""
    monkeypatch.setattr(server_config.LLM, "CONTEXT", 4000)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "D:/m")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "model.gguf")
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "100")
    monkeypatch.setattr(server_config.LLM, "CPU_THREADS", 4)
    monkeypatch.setattr(server_config.LLM, "CACHE_QUANT", "f16")
    server_bin = SimpleNamespace(exe_path="D:/bin/llama-server.exe", bin_dir="D:/bin", env={})

    args, _ = SupervisorLaunchMixin._build_llm_invocation(
        SimpleNamespace(), server_bin=server_bin, mmproj_path="D:/m/mmproj.gguf",
        lora_path="", mtp_path="", mtp_enabled=False, llm_api_key="k")

    assert _pairs(args)["-c"] == str(4096 + SLOT_RESERVE_TOKENS)
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_supervisor_launch_ctx.py -q`
Expected: 2 FAIL — `-c`가 `10240`/`4096` (예비분 없음).

- [ ] **Step 3: 구현** — `Core/manager/supervisor_launch.py`

import 줄 `from Core.LlamaCpp.server_args import build_server_args, resolve_model_files` →
`from Core.LlamaCpp.server_args import (build_server_args, llm_context_with_reserve, resolve_model_files)`.

`_build_llm_invocation`의

```python
        context_val = gpu_config.align_context(int(server_config.LLM.CONTEXT) if str(server_config.LLM.CONTEXT).isdigit() else 4096)
```
를
```python
        # UI의 CONTEXT는 채팅 예산의 기준(히스토리 70%·max_tokens)이고, 서버 -c에는
        # 관찰/요약/알림 슬롯이 공유 KV에서 쓸 예비분을 더한다 (스펙 2026-08-21 슬롯 고정).
        context_val = llm_context_with_reserve(gpu_config.align_context(
            int(server_config.LLM.CONTEXT) if str(server_config.LLM.CONTEXT).isdigit() else 4096))
```
로 바꾼다.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_supervisor_launch_ctx.py tests/manager -q`
Expected: 신규 2 PASS, 기존 manager 테스트 전부 PASS.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/supervisor_launch.py OpenMascotAI_Server/tests/manager/test_supervisor_launch_ctx.py
git commit -m "feat(server): llama-server -c = align(CONTEXT) + 슬롯 예비분 4096 (슬롯 고정 2/3)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: llm_handler — 요청 종류별 `id_slot`

**Files:**
- Modify: `Core/llm_handler.py`
- Test: `tests/test_llm_handler.py`

- [ ] **Step 1: 실패하는 테스트 추가** — `tests/test_llm_handler.py` 끝에:

```python
# ──────────────────────────────────────────────────────────────────────────────
# 요청 종류별 KV 슬롯 고정(id_slot) — 관찰/요약/알림이 채팅 캐시를 덮지 않게
# ──────────────────────────────────────────────────────────────────────────────
from Core.LlamaCpp.server_args import LLM_N_SLOTS


def _capture_payload(monkeypatch, content="응답"):
    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": content}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    return captured


def _no_rag(monkeypatch):
    monkeypatch.setattr(llm_handler.intent_router, "classify",
                        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"})
    monkeypatch.setattr(llm_handler, "preprocess_webrag", lambda **kwargs: {"best_text": ""})


def test_slot_constants_are_distinct_and_within_server_slots():
    slots = [llm_handler.SLOT_CHAT, llm_handler.SLOT_OBSERVE,
             llm_handler.SLOT_SUMMARY, llm_handler.SLOT_MISC]
    assert len(set(slots)) == 4
    assert all(0 <= s < LLM_N_SLOTS for s in slots)
    assert llm_handler.SLOT_CHAT == 0   # 채팅이 슬롯 0 — 가장 긴 프롬프트, 캐시 가치 최대


def test_chat_request_pins_chat_slot(monkeypatch):
    _set_persona(monkeypatch); _no_rag(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_CHAT


def test_observe_request_pins_observe_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    captured = _capture_payload(monkeypatch, '{"observation": "x", "speak": false}')
    llm_handler.generate_llm_response("관찰", [], llm_handler.InputTypeValue.OBSERVE, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_OBSERVE


def test_notification_and_feedback_share_misc_slot(monkeypatch):
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(server_config.LLM, "LLM_FEEDBACK_FORMAT", "피드백({userName}/{characterName})")
    monkeypatch.setattr(llm_handler.db_manager, "feedback_call",
                        lambda log_id: {"user": "q", "assistant": "a"})
    captured = _capture_payload(monkeypatch)

    llm_handler.generate_llm_response("알림", [], llm_handler.InputTypeValue.NOTIFICATION, "Neutral")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_MISC

    llm_handler.generate_llm_response("별로야", 1, llm_handler.InputTypeValue.FEEDBACK, "")
    assert captured["req"]["id_slot"] == llm_handler.SLOT_MISC


def test_summary_request_pins_summary_slot(monkeypatch):
    captured = _capture_payload(monkeypatch, "- 요약")
    llm_handler.run_summary_request([{"role": "user", "content": "u"}], 600)
    assert captured["req"]["id_slot"] == llm_handler.SLOT_SUMMARY
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llm_handler.py -q -k "slot"`
Expected: 5 FAIL (`SLOT_CHAT` 속성 없음 / `id_slot` 키 없음).

- [ ] **Step 3: 구현** — `Core/llm_handler.py`

(a) `model_lock = threading.Lock()` 위에 상수 추가:

```python
# llama-server KV 슬롯 고정 (요청 payload의 id_slot). 슬롯을 지정하지 않으면 서버가
# "앞부분이 가장 비슷한 슬롯"을 고르는데, 관찰 프롬프트는 채팅과 페르소나를 공유해
# 채팅 슬롯을 재사용하며 히스토리 KV를 덮어썼다 (실측 2026-08-21: 채팅 +2.3~3.0s,
# 관찰 +2.2~2.7s). 종류별로 슬롯을 나눠 서로의 캐시를 보존한다.
# 상한은 Core/LlamaCpp/server_args.LLM_N_SLOTS(-np) — 테스트가 범위를 고정한다.
SLOT_CHAT = 0      # 채팅 — 프롬프트가 가장 길어 캐시 가치 최대
SLOT_OBSERVE = 1   # 화면 관찰(이미지 포함)
SLOT_SUMMARY = 2   # 롤링 요약(백그라운드)
SLOT_MISC = 3      # 알림·피드백 — 드물고 짧아 공유
```

(b) `_execute_llm_request` 시그니처에 `id_slot: int = SLOT_CHAT` 추가:

```python
def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, json_schema: Optional[dict] = None, temperature: Optional[float] = None, id_slot: int = SLOT_CHAT):
```

payload 딕셔너리에 키 추가 (`"stop": LLM_STOP_TOKENS` 다음 줄):

```python
        "stop": LLM_STOP_TOKENS,
        "id_slot": id_slot,   # 종류별 KV 슬롯 고정 (SLOT_*)
```

(c) `generate_llm_response`의 4개 호출에 슬롯 전달:
- OBSERVE: `_execute_llm_request(messages, image_paths, use_think=False, json_schema=OBSERVE_JSON_SCHEMA, temperature=server_config.LLM.OBSERVE_TEMPERATURE, id_slot=SLOT_OBSERVE)`
- CHAT: `_execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT)`
- FEEDBACK: `_execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC)`
- NOTIFICATION: `_execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC)`

(d) `run_summary_request`의 payload에 `"id_slot": SLOT_SUMMARY,` 추가 (`"stop": LLM_STOP_TOKENS` 다음).

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llm_handler.py tests/test_server_args.py tests/manager -q`
Expected: 전부 PASS.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/llm_handler.py OpenMascotAI_Server/tests/test_llm_handler.py
git commit -m "feat(server): LLM 요청 종류별 KV 슬롯 고정 — chat=0/observe=1/summary=2/misc=3 (id_slot) (슬롯 고정 3/3)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: 전체 테스트 + 실측 검증 + 스펙에 결과 기록

**Files:**
- Modify: `docs/superpowers/specs/2026-08-21-llm-slot-pinning-design.md` (결과 섹션 추가)

- [ ] **Step 1: 전체 테스트**

Run: `venv/Scripts/python.exe -m pytest -q`
Expected: 전부 PASS (시작 기준 통과 상태 유지).

- [ ] **Step 2: 실측 — e2e 벤치 재실행** (세션 스크래치의 `e2e_bench.py`는 `build_server_args`를 import하므로 새 `-np/--kv-unified`가 자동 반영되고, `handle_chat`/`handle_observe`가 실제 `llm_handler`를 쓰므로 `id_slot`도 반영된다. 단 `-c`는 스크립트가 `int(S["context_length"])`를 직접 넘기므로 `llm_context_with_reserve(...)`로 감싸 수정한 뒤 실행.)

Run (스크래치 폴더에서): `<venv python> e2e_bench.py mtp_on > e2e_slot.out 2>&1`
Expected: `[observe#0]`/`[observe#1]` 뒤 `[chat#3]`의 `cached=`가 1,275가 아니라 직전 채팅 총길이(≈1,970~2,100)이고 `pp=`가 ~1,000~1,400ms(기존 3,037ms). llama 로그에 `selected slot by LCP similarity`가 아니라 id_slot 지정 흔적(`id  0`/`id  1` 고정).

- [ ] **Step 3: 스펙에 "구현 결과" 섹션 추가** — 커밋 해시 3개, 테스트 수, 실측 전/후 `cached`·`pp` 값을 `## 5. 구현 결과 (2026-08-21)`로 기록.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/docs/superpowers/specs/2026-08-21-llm-slot-pinning-design.md
git commit -m "docs(server): 슬롯 고정 스펙 — 구현 결과(커밋·테스트·실측 전후) 기록

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
