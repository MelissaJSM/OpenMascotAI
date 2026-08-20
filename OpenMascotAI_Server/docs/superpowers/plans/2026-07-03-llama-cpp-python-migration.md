# LLM 백엔드 교체 (ExLlamaV3 → llama-cpp-python) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Project Lucia Server의 LLM 추론 백엔드를 `exllamav3`에서 `llama-cpp-python`(GGUF)으로 완전히 교체한다.

**Architecture:** 기존과 동일한 커스텀 FastAPI 래퍼 서버(`/v1/chat/completions` 멀티파트 계약 유지)를 `llama_cpp.Llama`로 다시 구현한다. GPU 배분/캐시양자화/스레드 관련 UI와 설정 스키마는 llama.cpp의 실제 개념(`n_gpu_layers`, `tensor_split`, `split_mode`, `cache_type_k/v`)에 맞게 재설계한다. GGUF 모델 변환/업로드는 범위 밖(사용자가 별도 진행).

**Tech Stack:** Python 3.10+, FastAPI, uvicorn, llama-cpp-python, PyQt5 (Qt Designer `.ui`), MySQL, pytest

**Spec:** `docs/superpowers/specs/2026-07-03-llama-cpp-python-migration-design.md`

---

## 사전 준비 (implementer가 Task 8 전에 1회 확인)

```bash
pip install llama-cpp-python pytest
python -c "from llama_cpp import llama_cpp as lc; print(lc.LLAMA_SPLIT_MODE_ROW, lc.GGML_TYPE_Q8_0, lc.GGML_TYPE_Q4_0, lc.GGML_TYPE_F16)"
```

이 명령이 실패하면(속성 없음/ImportError) 설치된 `llama-cpp-python` 버전에서 해당 상수의 이름/위치가 다른 것이다. Task 8의 `_resolve_cache_type`/`_resolve_split_mode`는 이미 이런 실패를 잡아서 기본값으로 폴백하도록 작성되어 있으므로, 상수 이름이 다르면 그 두 함수 내부의 매핑 딕셔너리만 실제 설치된 버전에 맞게 고치면 된다.

---

### Task 1: `gpu_config.py` — `align_context`

**Files:**
- Create: `Core/LlamaCpp/__init__.py`
- Create: `Core/LlamaCpp/gpu_config.py`
- Create: `pytest.ini`
- Test: `tests/test_gpu_config.py`

- [ ] **Step 1: pytest 스캐폴딩 생성**

`pytest.ini` (repo root):

```ini
[pytest]
testpaths = tests
pythonpath = .
```

- [ ] **Step 2: 빈 패키지 파일 생성**

`Core/LlamaCpp/__init__.py`: 빈 파일로 생성.

- [ ] **Step 3: 실패하는 테스트 작성**

`tests/test_gpu_config.py`:

```python
from Core.LlamaCpp.gpu_config import align_context


def test_align_context_already_multiple():
    assert align_context(4096) == 4096


def test_align_context_rounds_up_to_256():
    assert align_context(4000) == 4096


def test_align_context_custom_multiple():
    assert align_context(10, multiple=4) == 12
```

- [ ] **Step 4: 테스트 실패 확인**

Run: `pytest tests/test_gpu_config.py -v`
Expected: FAIL (`ModuleNotFoundError: No module named 'Core.LlamaCpp.gpu_config'`)

- [ ] **Step 5: 최소 구현 작성**

`Core/LlamaCpp/gpu_config.py`:

```python
"""llama.cpp 실행 인자 구성을 위한 순수 함수 모음."""
from typing import Optional


def align_context(context: int, multiple: int = 256) -> int:
    """컨텍스트 길이를 multiple의 배수로 올림 보정한다."""
    if context % multiple == 0:
        return context
    return ((context // multiple) + 1) * multiple
```

- [ ] **Step 6: 테스트 통과 확인**

Run: `pytest tests/test_gpu_config.py -v`
Expected: PASS (3 passed)

- [ ] **Step 7: 커밋**

```bash
git add pytest.ini Core/LlamaCpp/__init__.py Core/LlamaCpp/gpu_config.py tests/test_gpu_config.py
git commit -m "feat: add llama.cpp gpu_config module with align_context"
```

---

### Task 2: `gpu_config.py` — `select_active_tensor_split`

**Files:**
- Modify: `Core/LlamaCpp/gpu_config.py`
- Test: `tests/test_gpu_config.py`

이 함수는 기존 `Ui/server_control.py`의 gpu_split 필터링 로직(`start()` 메서드 내 `if server_config.LLM.GPU_SPLIT:` 블록, 삭제 예정)과 동일한 방식으로 동작한다: `GPU_INDEX`(활성 GPU, 예: `"1,2"`)에 해당하는 슬롯만 `GPU_SPLIT`(5칸 CSV, 예: `"0,50,50,0,0"`)에서 뽑아 순서대로 이어붙인다.

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_gpu_config.py`에 추가:

```python
from Core.LlamaCpp.gpu_config import select_active_tensor_split


def test_select_active_tensor_split_basic():
    assert select_active_tensor_split("1,2", "0,50,50,0,0") == "50,50"


def test_select_active_tensor_split_single_gpu():
    assert select_active_tensor_split("0", "100,0,0,0,0") == "100"


def test_select_active_tensor_split_empty_index_returns_empty():
    assert select_active_tensor_split("", "0,50,50,0,0") == ""


def test_select_active_tensor_split_missing_slot_defaults_zero():
    assert select_active_tensor_split("0,7", "50") == "50,0"
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `pytest tests/test_gpu_config.py -v`
Expected: FAIL (`ImportError: cannot import name 'select_active_tensor_split'`)

- [ ] **Step 3: 구현 작성**

`Core/LlamaCpp/gpu_config.py`에 추가:

```python
def select_active_tensor_split(gpu_index_csv: str, gpu_split_csv: str) -> str:
    """
    gpu_index_csv: 활성 GPU 인덱스 CSV (예: "1,2"). CUDA_VISIBLE_DEVICES와 동일한 값.
    gpu_split_csv: 슬롯별(0~4) 비율 CSV (예: "0,50,50,0,0").
    활성 인덱스에 해당하는 비율만 순서대로 골라 CSV로 반환한다.
    """
    if not gpu_index_csv:
        return ""

    all_splits = [v.strip() for v in gpu_split_csv.split(",")] if gpu_split_csv else []
    target_indices = [int(i.strip()) for i in gpu_index_csv.split(",") if i.strip().isdigit()]

    selected = []
    for idx in target_indices:
        if idx < len(all_splits):
            selected.append(all_splits[idx])
        else:
            selected.append("0")
    return ",".join(selected)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `pytest tests/test_gpu_config.py -v`
Expected: PASS (7 passed)

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/gpu_config.py tests/test_gpu_config.py
git commit -m "feat: add select_active_tensor_split to gpu_config"
```

---

### Task 3: `gpu_config.py` — `derive_split_mode` / `normalize_cache_type`

**Files:**
- Modify: `Core/LlamaCpp/gpu_config.py`
- Test: `tests/test_gpu_config.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_gpu_config.py`에 추가:

```python
from Core.LlamaCpp.gpu_config import derive_split_mode, normalize_cache_type


def test_derive_split_mode_row_when_checked():
    assert derive_split_mode(True) == "row"


def test_derive_split_mode_layer_when_unchecked():
    assert derive_split_mode(False) == "layer"


def test_normalize_cache_type_passthrough_valid():
    assert normalize_cache_type("q8_0") == "q8_0"


def test_normalize_cache_type_case_insensitive():
    assert normalize_cache_type("Q4_0") == "q4_0"


def test_normalize_cache_type_defaults_to_f16_when_empty():
    assert normalize_cache_type("") == "f16"


def test_normalize_cache_type_defaults_to_f16_when_unknown():
    assert normalize_cache_type("0") == "f16"


def test_normalize_cache_type_defaults_to_f16_when_none():
    assert normalize_cache_type(None) == "f16"
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `pytest tests/test_gpu_config.py -v`
Expected: FAIL (`ImportError`)

- [ ] **Step 3: 구현 작성**

`Core/LlamaCpp/gpu_config.py`에 추가:

```python
def derive_split_mode(tensor_parallel_checked: bool) -> str:
    """ParallelCheckBox 상태를 llama.cpp split_mode로 변환한다."""
    return "row" if tensor_parallel_checked else "layer"


_VALID_CACHE_TYPES = {"f16", "q8_0", "q4_0"}


def normalize_cache_type(value: Optional[str]) -> str:
    """저장된 캐시 타입 문자열을 검증하고, 비어있거나 알 수 없으면 f16으로 폴백한다."""
    if value and str(value).lower() in _VALID_CACHE_TYPES:
        return str(value).lower()
    return "f16"
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `pytest tests/test_gpu_config.py -v`
Expected: PASS (14 passed)

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/gpu_config.py tests/test_gpu_config.py
git commit -m "feat: add derive_split_mode and normalize_cache_type to gpu_config"
```

---

### Task 4: `mmproj.py` — vision projector 자동 탐색

**Files:**
- Create: `Core/LlamaCpp/mmproj.py`
- Test: `tests/test_mmproj.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_mmproj.py`:

```python
import os
from Core.LlamaCpp.mmproj import find_mmproj_file


def test_find_mmproj_file_returns_none_when_missing(tmp_path):
    model_dir = tmp_path / "model"
    model_dir.mkdir()
    (model_dir / "model.gguf").write_bytes(b"")
    assert find_mmproj_file(str(model_dir)) is None


def test_find_mmproj_file_finds_match(tmp_path):
    model_dir = tmp_path / "model"
    model_dir.mkdir()
    (model_dir / "model.gguf").write_bytes(b"")
    (model_dir / "mmproj-model-f16.gguf").write_bytes(b"")
    result = find_mmproj_file(str(model_dir))
    assert result is not None
    assert os.path.basename(result) == "mmproj-model-f16.gguf"


def test_find_mmproj_file_nonexistent_dir_returns_none():
    assert find_mmproj_file("/path/does/not/exist") is None


def test_find_mmproj_file_empty_dir_returns_none():
    assert find_mmproj_file("") is None
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `pytest tests/test_mmproj.py -v`
Expected: FAIL (`ModuleNotFoundError`)

- [ ] **Step 3: 구현 작성**

`Core/LlamaCpp/mmproj.py`:

```python
"""모델 폴더에서 vision projector(mmproj) GGUF 파일을 자동 탐색한다."""
import glob
import os
from typing import Optional


def find_mmproj_file(model_dir: str) -> Optional[str]:
    """
    model_dir 안에서 파일명에 'mmproj'가 포함된 *.gguf 파일을 찾는다.
    여러 개면 정렬 후 첫 번째를 반환한다. 없으면 None (vision 미지원으로 간주).
    """
    if not model_dir or not os.path.isdir(model_dir):
        return None

    candidates = sorted(glob.glob(os.path.join(model_dir, "*mmproj*.gguf")))
    return candidates[0] if candidates else None
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `pytest tests/test_mmproj.py -v`
Expected: PASS (4 passed)

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/mmproj.py tests/test_mmproj.py
git commit -m "feat: add mmproj auto-detection helper"
```

---

### Task 5: `server_config.py` — `GPU_LAYERS` 필드 추가

**Files:**
- Modify: `Core/server_config.py:29-51` (LLM 클래스), `Core/server_config.py:112-130` (`_apply`)
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_config.py`:

```python
import json
import Core.server_config as server_config


def test_gpu_layers_defaults_when_key_missing(tmp_path):
    cfg_path = tmp_path / "config.json"
    cfg_path.write_text(json.dumps({}), encoding="utf-8")

    assert server_config.reload(str(cfg_path)) is True
    assert server_config.LLM.GPU_LAYERS == -1


def test_gpu_layers_loaded_from_file(tmp_path):
    cfg_path = tmp_path / "config.json"
    cfg_path.write_text(json.dumps({"GPU_LAYERS": 20}), encoding="utf-8")

    assert server_config.reload(str(cfg_path)) is True
    assert server_config.LLM.GPU_LAYERS == 20
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `pytest tests/test_server_config.py -v`
Expected: FAIL (`AttributeError: type object 'LLM' has no attribute 'GPU_LAYERS'`)

- [ ] **Step 3: `LLM` 클래스에 필드 추가**

`Core/server_config.py:36-39` 근처, 기존:

```python
    CACHE_QUANT = ""            # 캐시 양자화 (4bit, 8bit 등)
    TENSOR_PARALLEL = False     # 텐서 병렬화 사용 여부
    GPU_INDEX = "0"             # 사용할 GPU 인덱스 (콤마로 구분)
    GPU_SPLIT = ""              # GPU 메모리 분할 설정
```

다음으로 교체:

```python
    CACHE_QUANT = ""            # KV 캐시 타입 (f16 / q8_0 / q4_0)
    TENSOR_PARALLEL = False     # split_mode=row 사용 여부 (False면 layer)
    GPU_INDEX = "0"             # 사용할 GPU 인덱스 (콤마로 구분)
    GPU_SPLIT = ""              # GPU별 레이어 분배 비율(%) (콤마로 구분, 5슬롯)
    GPU_LAYERS = -1              # GPU에 오프로드할 레이어 수 (-1 = 전체)
```

- [ ] **Step 4: `_apply`에 로드 로직 추가**

`Core/server_config.py:116-119` 근처, 기존:

```python
    LLM.CACHE_QUANT = data.get("CACHE_QUANT", "")
    LLM.TENSOR_PARALLEL = data.get("TENSOR_PARALLEL", False)
    LLM.GPU_INDEX = data.get("GPU_INDEX", "0")
    LLM.GPU_SPLIT = data.get("GPU_SPLIT", "")
```

다음으로 교체:

```python
    LLM.CACHE_QUANT = data.get("CACHE_QUANT", "")
    LLM.TENSOR_PARALLEL = data.get("TENSOR_PARALLEL", False)
    LLM.GPU_INDEX = data.get("GPU_INDEX", "0")
    LLM.GPU_SPLIT = data.get("GPU_SPLIT", "")
    LLM.GPU_LAYERS = int(data.get("GPU_LAYERS", -1))
```

- [ ] **Step 5: 테스트 통과 확인**

Run: `pytest tests/test_server_config.py -v`
Expected: PASS (2 passed)

주의: `reload()`가 모듈 임포트 시 기본 경로(`DEFAULT_CFG`)로 이미 한 번 실행되므로, 이 테스트는 그 이후 상태를 명시적으로 덮어써서 검증한다. 다른 테스트 파일과 실행 순서가 섞여도 각 테스트가 자체적으로 `reload()`를 호출하므로 격리된다.

- [ ] **Step 6: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: add GPU_LAYERS setting to server_config"
```

---

### Task 6: `sql.py` — `llm_gpu_layers` 컬럼 추가

**Files:**
- Modify: `Core/sql.py:232-248` (`fetch_llm_settings`), `Core/sql.py:389-394` (`_fix_schema`), `Core/sql.py:305-350` (`insert_default_server_settings`), `Core/sql.py:419-499` (`save_command`)

이 계층은 실제 MySQL 서버가 있어야 동작을 검증할 수 있어(기존 코드도 자동화 테스트가 없고, UI의 `SqlTestButton`으로 수동 검증하는 것이 기존 관례) 자동화 테스트 대신 수동 검증 절차를 마지막 Step에 남긴다.

- [ ] **Step 1: `fetch_llm_settings`의 SELECT 컬럼 목록에 추가**

`Core/sql.py:232-248`, 기존:

```python
            query = """ \
                    SELECT commu_log_interval, \
                           context_length, \
                           cpu_threads, \
                           llm_cache_quant, \
                           llm_tensor_parallel, \
                           llm_gpu_index, \
                           llm_gpu_split, \
                           llm_temperature, \
```

다음으로 교체 (`llm_gpu_split,` 다음 줄에 `llm_gpu_layers,` 추가):

```python
            query = """ \
                    SELECT commu_log_interval, \
                           context_length, \
                           cpu_threads, \
                           llm_cache_quant, \
                           llm_tensor_parallel, \
                           llm_gpu_index, \
                           llm_gpu_split, \
                           llm_gpu_layers, \
                           llm_temperature, \
```

- [ ] **Step 2: `_fix_schema`에 컬럼 추가 ALTER 문 추가**

`Core/sql.py:389-394`, 기존:

```python
            # 1. GPU 컬럼 타입 변경 (INT -> VARCHAR)
            try:
                cur.execute("ALTER TABLE serverSettings MODIFY COLUMN llm_gpu_index VARCHAR(255) DEFAULT '0';")
                cur.execute("ALTER TABLE serverSettings MODIFY COLUMN llm_gpu_split VARCHAR(255) DEFAULT '';")
            except Exception:
                pass
```

다음으로 교체:

```python
            # 1. GPU 컬럼 타입 변경 (INT -> VARCHAR)
            try:
                cur.execute("ALTER TABLE serverSettings MODIFY COLUMN llm_gpu_index VARCHAR(255) DEFAULT '0';")
                cur.execute("ALTER TABLE serverSettings MODIFY COLUMN llm_gpu_split VARCHAR(255) DEFAULT '';")
            except Exception:
                pass

            # 1-1. GPU 레이어 오프로드 수 컬럼 추가 (llama.cpp n_gpu_layers)
            try:
                cur.execute("ALTER TABLE serverSettings ADD COLUMN llm_gpu_layers INT DEFAULT -1;")
            except Exception:
                pass
```

- [ ] **Step 3: `insert_default_server_settings`의 INSERT 문에 컬럼 추가**

`Core/sql.py:305-319`, 기존:

```python
                sql = """ \
                      INSERT INTO serverSettings \
                      (id, commu_log_interval, character_concept, command_feedback, command_search, character_name, \
                       context_length, gpu_tts, tts_enable, cpu_threads, \
                       llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, \
                       llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
                       llm_frequency_penalty, \
                       tts_text_split_method, tts_batch_size, tts_parallel_infer, tts_split_bucket, tts_seed, \
                       tts_top_k, tts_top_p, tts_temperature, tts_repetition_penalty, tts_speed_factor, tts_language) \
                      VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, %s); \
          """
```

다음으로 교체 (`llm_gpu_split,` 다음에 `llm_gpu_layers,` 컬럼 추가, 두 번째 `%s` 행에 `%s` 하나 추가):

```python
                sql = """ \
                      INSERT INTO serverSettings \
                      (id, commu_log_interval, character_concept, command_feedback, command_search, character_name, \
                       context_length, gpu_tts, tts_enable, cpu_threads, \
                       llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, llm_gpu_layers, \
                       llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
                       llm_frequency_penalty, \
                       tts_text_split_method, tts_batch_size, tts_parallel_infer, tts_split_bucket, tts_seed, \
                       tts_top_k, tts_top_p, tts_temperature, tts_repetition_penalty, tts_speed_factor, tts_language) \
                      VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, \
                              %s, %s, %s, %s, %s, %s); \
          """
```

- [ ] **Step 4: `insert_default_server_settings`의 values 튜플에 값 추가**

`Core/sql.py:320-331`, 기존:

```python
                values = (
                    server_config.LLM.COMMU_LOG_INTERVAL,
                    "", "", "", "",
                    server_config.LLM.CONTEXT,
                    server_config.TTS.GPU_TTS,
                    1 if server_config.TTS.TTS_ENABLE else 0,
                    server_config.LLM.CPU_THREADS,
                    # 🟢 [삭제됨] server_config.LLM.MODEL_TYPE 제거
                    server_config.LLM.CACHE_QUANT,
                    1 if server_config.LLM.TENSOR_PARALLEL else 0,
                    server_config.LLM.GPU_INDEX,
                    server_config.LLM.GPU_SPLIT,
                    server_config.LLM.TEMPERATURE,
```

다음으로 교체 (`GPU_SPLIT,` 다음에 `GPU_LAYERS` 추가):

```python
                values = (
                    server_config.LLM.COMMU_LOG_INTERVAL,
                    "", "", "", "",
                    server_config.LLM.CONTEXT,
                    server_config.TTS.GPU_TTS,
                    1 if server_config.TTS.TTS_ENABLE else 0,
                    server_config.LLM.CPU_THREADS,
                    # 🟢 [삭제됨] server_config.LLM.MODEL_TYPE 제거
                    server_config.LLM.CACHE_QUANT,
                    1 if server_config.LLM.TENSOR_PARALLEL else 0,
                    server_config.LLM.GPU_INDEX,
                    server_config.LLM.GPU_SPLIT,
                    server_config.LLM.GPU_LAYERS,
                    server_config.LLM.TEMPERATURE,
```

- [ ] **Step 5: `save_command`의 INSERT ... ON DUPLICATE KEY UPDATE 문에 컬럼 추가**

`Core/sql.py:419-432`, 기존:

```python
        sql = """ \
              INSERT INTO serverSettings \
              (id, commu_log_interval, character_concept, character_name, command_feedback, command_search, \
               context_length, gpu_tts, tts_enable, cpu_threads, \
               llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, \
               llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
               llm_frequency_penalty, \
               tts_text_split_method, tts_batch_size, tts_parallel_infer, tts_split_bucket, tts_seed, \
               tts_top_k, tts_top_p, tts_temperature, tts_repetition_penalty, tts_speed_factor, tts_language) \
              VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, %s) ON DUPLICATE KEY \
              UPDATE \
                  commu_log_interval = VALUES(commu_log_interval), \
                  character_concept = VALUES(character_concept), \
                  character_name = VALUES(character_name), \
                  command_feedback = VALUES(command_feedback), \
                  command_search = VALUES(command_search), \
                  context_length = VALUES(context_length), \
                  gpu_tts = VALUES(gpu_tts), \
                  tts_enable = VALUES(tts_enable), \
                  cpu_threads = VALUES(cpu_threads), \
                  llm_cache_quant = VALUES(llm_cache_quant), \
                  llm_tensor_parallel = VALUES(llm_tensor_parallel), \
                  llm_gpu_index = VALUES(llm_gpu_index), \
                  llm_gpu_split = VALUES(llm_gpu_split), \
                  llm_temperature = VALUES(llm_temperature), \
```

다음으로 교체:

```python
        sql = """ \
              INSERT INTO serverSettings \
              (id, commu_log_interval, character_concept, character_name, command_feedback, command_search, \
               context_length, gpu_tts, tts_enable, cpu_threads, \
               llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, llm_gpu_layers, \
               llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
               llm_frequency_penalty, \
               tts_text_split_method, tts_batch_size, tts_parallel_infer, tts_split_bucket, tts_seed, \
               tts_top_k, tts_top_p, tts_temperature, tts_repetition_penalty, tts_speed_factor, tts_language) \
              VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, \
                      %s, %s, %s, %s, %s, %s) ON DUPLICATE KEY \
              UPDATE \
                  commu_log_interval = VALUES(commu_log_interval), \
                  character_concept = VALUES(character_concept), \
                  character_name = VALUES(character_name), \
                  command_feedback = VALUES(command_feedback), \
                  command_search = VALUES(command_search), \
                  context_length = VALUES(context_length), \
                  gpu_tts = VALUES(gpu_tts), \
                  tts_enable = VALUES(tts_enable), \
                  cpu_threads = VALUES(cpu_threads), \
                  llm_cache_quant = VALUES(llm_cache_quant), \
                  llm_tensor_parallel = VALUES(llm_tensor_parallel), \
                  llm_gpu_index = VALUES(llm_gpu_index), \
                  llm_gpu_split = VALUES(llm_gpu_split), \
                  llm_gpu_layers = VALUES(llm_gpu_layers), \
                  llm_temperature = VALUES(llm_temperature), \
```

- [ ] **Step 6: `save_command`의 values 튜플에 값 추가**

`Core/sql.py:466-480`, 기존:

```python
        values = (
            server_config.LLM.COMMU_LOG_INTERVAL,
            server_config.LLM.LLM_CHAT_FORMAT,       
            server_config.LLM.LLM_CHARACTER_NAME,    
            server_config.LLM.LLM_FEEDBACK_FORMAT,  
            server_config.LLM.LLM_RAG_SEARCH_FORMAT,
            server_config.LLM.CONTEXT,
            server_config.TTS.GPU_TTS,
            1 if server_config.TTS.TTS_ENABLE else 0,
            server_config.LLM.CPU_THREADS,
            # 🟢 [삭제됨] server_config.LLM.MODEL_TYPE 제거
            server_config.LLM.CACHE_QUANT,
            1 if server_config.LLM.TENSOR_PARALLEL else 0,
            server_config.LLM.GPU_INDEX,
            server_config.LLM.GPU_SPLIT,
            server_config.LLM.TEMPERATURE,
```

다음으로 교체:

```python
        values = (
            server_config.LLM.COMMU_LOG_INTERVAL,
            server_config.LLM.LLM_CHAT_FORMAT,       
            server_config.LLM.LLM_CHARACTER_NAME,    
            server_config.LLM.LLM_FEEDBACK_FORMAT,  
            server_config.LLM.LLM_RAG_SEARCH_FORMAT,
            server_config.LLM.CONTEXT,
            server_config.TTS.GPU_TTS,
            1 if server_config.TTS.TTS_ENABLE else 0,
            server_config.LLM.CPU_THREADS,
            # 🟢 [삭제됨] server_config.LLM.MODEL_TYPE 제거
            server_config.LLM.CACHE_QUANT,
            1 if server_config.LLM.TENSOR_PARALLEL else 0,
            server_config.LLM.GPU_INDEX,
            server_config.LLM.GPU_SPLIT,
            server_config.LLM.GPU_LAYERS,
            server_config.LLM.TEMPERATURE,
```

- [ ] **Step 7: 수동 검증 (실제 MySQL 연결 필요)**

앱을 실행하고 설정 탭에서 `SqlTestButton`으로 연결을 확인한 뒤, `ApplyButton`을 눌러 `save_command()`가 에러 없이 완료되는지 확인한다. 기존 테이블에 `llm_gpu_layers` 컬럼이 없다면 `insert_default_server_settings`가 `errno == 1054` 처리 경로를 타면서 `_fix_schema()`가 자동으로 컬럼을 추가하므로, 별도 수동 마이그레이션은 필요 없다.

- [ ] **Step 8: 커밋**

```bash
git add Core/sql.py
git commit -m "feat: add llm_gpu_layers column to serverSettings schema"
```

---

### Task 7: `model_registrys.py` — GGUF 네이밍으로 재구성

**Files:**
- Modify: `Ui/model_registrys.py` (전체 재작성)
- Test: `tests/test_model_registrys.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_model_registrys.py`:

```python
from Ui.model_registrys import build_default_registry


def test_every_item_has_a_url_map_entry():
    registry = build_default_registry()
    for key in registry.items:
        assert key in registry.url_map, f"{key} missing from url_map"


def test_no_legacy_exllama_bpw_naming():
    registry = build_default_registry()
    for key in registry.items:
        assert "_0" not in key or key in ("TTS1", "Emotion"), f"{key} still uses bpw-style naming"


def test_gguf_quant_levels_present():
    registry = build_default_registry()
    assert "Gemma3_27b_Q4_K_M" in registry.items
    assert "Gemma3_27b_Q8_0" in registry.items
```

- [ ] **Step 2: 테스트 실패 확인**

Run: `pytest tests/test_model_registrys.py -v`
Expected: FAIL (`AssertionError` — 기존 항목은 `Gemma3_27b_2_0` 같은 bpw 네이밍)

- [ ] **Step 3: 레지스트리 재작성**

`Ui/model_registrys.py` 전체를 다음으로 교체:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/model_registrys.py
# 모델 다운로드에 필요한 정보(Hugging Face 리포지토리 ID)를 관리하는 레지스트리입니다.
# GGUF 양자화 레벨(Q4_K_M/Q5_K_M/Q6_K/Q8_0)로 구성되어 있습니다.
# url_map 값은 GGUF 변환/업로드가 완료되는 대로 채워집니다 (빈 문자열 = 미업로드).
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from typing import Dict, List, Optional


@dataclass(frozen=True)
class ModelRegistry:
    items: List[str]  # 모델 식별자 목록
    url_map: Dict[str, str]  # 허깅페이스 원본 리포지토리 ID (미업로드 시 빈 문자열)


_QUANT_LEVELS = ["Q4_K_M", "Q5_K_M", "Q6_K", "Q8_0"]
_SIZE_TIERS = ["27b", "12b", "4b", "1b", "270m"]
_GEMMA4_TIERS = ["31b", "26b_a4b"]


def _build_size_items(prefix: str, tiers: List[str], suffix: str = "") -> List[str]:
    items = []
    for tier in tiers:
        for quant in _QUANT_LEVELS:
            items.append(f"{prefix}_{tier}_{quant}{suffix}")
    return items


def build_default_registry() -> ModelRegistry:
    items: List[str] = []
    items += _build_size_items("Gemma3", _SIZE_TIERS)
    items += _build_size_items("Gemma4", _GEMMA4_TIERS)
    items += _build_size_items("Gemma3", _SIZE_TIERS, suffix="_Origin")
    items += _build_size_items("Gemma4", _GEMMA4_TIERS, suffix="_Origin")
    items += ["TTS1", "Emotion"]

    # GGUF 리포지토리 ID는 사용자가 변환/업로드하는 대로 채운다.
    # 지금은 전부 미업로드 상태(빈 문자열)이며, 다운로드 버튼은 값이 채워지기 전까지 비활성화된다.
    url_map: Dict[str, str] = {key: "" for key in items}

    # 변환 대상이 아닌 항목(감정분석/TTS)은 기존 리포지토리를 그대로 유지한다.
    url_map["TTS1"] = "LuciaValentine/TTS1-hiyori-Model"
    url_map["Emotion"] = "MelissaJ/koelectra-emotion-6-emotion-base"

    return ModelRegistry(items=items, url_map=url_map)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `pytest tests/test_model_registrys.py -v`
Expected: PASS (3 passed)

- [ ] **Step 5: 다운로드 버튼 비활성화 로직 확인**

`Ui/controllers.py`의 `DownloadController._bind_download_tasks`(`Ui/controllers.py:927-963`)는 `DownloadTask` 생성 시 `repo_id=self._reg.url_map.get(key)`를 그대로 넘긴다. `Ui/download_task.py`를 열어 `repo_id`가 빈 문자열일 때 다운로드 시작 버튼을 누르면 어떻게 동작하는지 확인한다:

```bash
grep -n "repo_id" Ui/download_task.py
```

빈 문자열에 대한 방어 로직이 없다면(허깅페이스 API 호출이 그대로 시도되어 에러가 나는 구조라면), `DownloadTask.__init__` 또는 시작 버튼 클릭 핸들러 초입에 다음 가드를 추가한다 — 정확한 위치는 `grep` 결과의 클래스 구조를 보고 판단하되, 버튼 클릭 시점에 `if not self.repo_id: 상태 라벨에 "미업로드" 표시 후 return`과 같은 형태로 막는다.

- [ ] **Step 6: 커밋**

```bash
git add Ui/model_registrys.py tests/test_model_registrys.py
git commit -m "refactor: rebuild model registry with GGUF quant naming"
```

---

### Task 8: `Core/LlamaCpp/server.py` — 신규 추론 서버

**Files:**
- Create: `Core/LlamaCpp/server.py`

이 파일은 실제 GGUF 모델과 GPU가 있어야 완전히 검증되므로(기존 `Core/ExLlamaV3/server.py`도 동일하게 자동화 테스트가 없었음), 구현 후 Task 14의 수동 E2E 체크리스트로 검증한다. 아래 코드는 기존 `Core/ExLlamaV3/server.py`의 엔드포인트 계약(`/v1/chat/completions`, 멀티파트 이미지 + `request_json`, 응답 포맷)을 그대로 유지한다.

- [ ] **Step 1: 전체 파일 작성**

`Core/LlamaCpp/server.py`:

```python
import argparse
import asyncio
import io
import json
import os
import sys
import time
from typing import Any, Dict, List, Optional

import uvicorn
from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from pydantic import BaseModel, Field
from starlette.concurrency import run_in_threadpool

from llama_cpp import Llama

current_dir = os.path.dirname(os.path.abspath(__file__))
project_root = os.path.dirname(os.path.dirname(current_dir))
if project_root not in sys.path:
    sys.path.append(project_root)

from Core.LlamaCpp.mmproj import find_mmproj_file

try:
    from PIL import Image
except ImportError:
    print("❌ PIL(Pillow) 라이브러리가 설치되지 않았습니다. 'pip install pillow'를 실행하세요.")
    sys.exit(1)

# =====================================================================
# 1. llama-cpp-python 버전별 상수 해석 (없으면 기본값으로 폴백)
# =====================================================================
def _resolve_cache_type(name: str):
    try:
        from llama_cpp import llama_cpp as llama_cpp_lib
        mapping = {
            "f16": llama_cpp_lib.GGML_TYPE_F16,
            "q8_0": llama_cpp_lib.GGML_TYPE_Q8_0,
            "q4_0": llama_cpp_lib.GGML_TYPE_Q4_0,
        }
        return mapping.get(name)
    except (ImportError, AttributeError) as e:
        print(f"⚠️ 캐시 타입 상수를 불러올 수 없어 라이브러리 기본값을 사용합니다: {e}")
        return None


def _resolve_split_mode(name: str):
    try:
        from llama_cpp import llama_cpp as llama_cpp_lib
        mapping = {
            "layer": llama_cpp_lib.LLAMA_SPLIT_MODE_LAYER,
            "row": llama_cpp_lib.LLAMA_SPLIT_MODE_ROW,
        }
        return mapping.get(name)
    except (ImportError, AttributeError) as e:
        print(f"⚠️ split_mode 상수를 불러올 수 없어 라이브러리 기본값을 사용합니다: {e}")
        return None


# =====================================================================
# 2. Vision(mmproj) chat handler 연결
# =====================================================================
_CHAT_HANDLER_REGISTRY = {
    "llava-1-5": "Llava15ChatHandler",
}


def _build_chat_handler(mmproj_path: Optional[str], handler_name: str):
    if not mmproj_path:
        print("ℹ️ mmproj 파일을 찾지 못해 텍스트 전용으로 기동합니다.")
        return None
    try:
        from llama_cpp import llama_chat_format
        cls_name = _CHAT_HANDLER_REGISTRY.get(handler_name)
        if not cls_name or not hasattr(llama_chat_format, cls_name):
            print(f"⚠️ chat handler '{handler_name}'를 찾을 수 없어 텍스트 전용으로 기동합니다.")
            return None
        handler_cls = getattr(llama_chat_format, cls_name)
        print(f"👀 Vision chat handler 로드: {cls_name} (mmproj: {mmproj_path})")
        return handler_cls(clip_model_path=mmproj_path, verbose=False)
    except Exception as e:
        print(f"ℹ️ Vision chat handler 로드 실패 (텍스트 전용으로 진행): {e}")
        return None


# =====================================================================
# 3. 인자 파싱
# =====================================================================
parser = argparse.ArgumentParser(description="llama-cpp-python Binary Vision Server")
parser.add_argument("-m", "--model_path", type=str, required=True, help="GGUF 모델 파일 경로")
parser.add_argument("--mmproj_path", type=str, default=None, help="mmproj GGUF 경로 (미지정 시 모델 폴더에서 자동 탐색)")
parser.add_argument("--chat_handler", type=str, default="llava-1-5", help="Vision chat handler 이름")
parser.add_argument("--host", type=str, default="0.0.0.0")
parser.add_argument("--port", type=int, default=8000)
parser.add_argument("--n_ctx", type=int, default=4096)
parser.add_argument("--n_gpu_layers", type=int, default=-1)
parser.add_argument("--tensor_split", type=str, default=None, help="콤마로 구분된 GPU별 비율, 예: '50,50'")
parser.add_argument("--split_mode", type=str, choices=["layer", "row"], default="layer")
parser.add_argument("--n_threads", type=int, default=None)
parser.add_argument("--cache_type_k", type=str, default="f16")
parser.add_argument("--cache_type_v", type=str, default="f16")

parser.add_argument("-temp", "--temperature", type=float, default=0.8)
parser.add_argument("-topk", "--top_k", type=int, default=50)
parser.add_argument("-topp", "--top_p", type=float, default=0.8)
parser.add_argument("-minp", "--min_p", type=float, default=0.0)
parser.add_argument("-repp", "--repetition_penalty", type=float, default=1.05)
parser.add_argument("-presp", "--presence_penalty", type=float, default=0.0)
parser.add_argument("-freqp", "--frequency_penalty", type=float, default=0.0)

args = None
llm: Optional[Llama] = None
gpu_lock = asyncio.Lock()


# =====================================================================
# 4. 데이터 모델 (기존 exllama 서버와 동일한 계약)
# =====================================================================
class Message(BaseModel):
    role: str
    content: str


class ChatRequestConfig(BaseModel):
    messages: List[Message]
    max_tokens: int = Field(default=1000, alias="max_response_tokens")

    thinking_budget: Optional[int] = None
    no_think: bool = False
    tools: Optional[List[Dict[str, Any]]] = None

    temperature: Optional[float] = None
    top_k: Optional[int] = None
    top_p: Optional[float] = None
    min_p: Optional[float] = None
    repetition_penalty: Optional[float] = None
    presence_penalty: Optional[float] = None
    frequency_penalty: Optional[float] = None
    stop: Optional[List[str]] = None


# =====================================================================
# 5. FastAPI 서버
# =====================================================================
app = FastAPI(title="llama-cpp-python Binary Vision Server")


def _image_to_data_uri(file_bytes: bytes) -> str:
    import base64
    b64 = base64.b64encode(file_bytes).decode("utf-8")
    return f"data:image/jpeg;base64,{b64}"


@app.post("/v1/chat/completions")
async def chat_endpoint_binary(
    images: List[UploadFile] = File(None),
    request_json: str = Form(...)
):
    global llm, args

    if llm is None:
        raise HTTPException(status_code=503, detail="Model is not loaded yet.")

    try:
        try:
            req_dict = json.loads(request_json)
            req = ChatRequestConfig(**req_dict)
        except json.JSONDecodeError:
            raise HTTPException(status_code=400, detail="Invalid JSON format in 'request_json'")

        messages_for_llama: List[Dict[str, Any]] = [
            {"role": m.role, "content": m.content} for m in req.messages
        ]

        if images:
            print(f"🖼️ 이미지 {len(images)}장 수신됨")
            image_parts = []
            for img_file in images:
                file_bytes = await img_file.read()
                Image.open(io.BytesIO(file_bytes)).convert("RGB")  # 유효성 검증
                image_parts.append({
                    "type": "image_url",
                    "image_url": {"url": _image_to_data_uri(file_bytes)},
                })

            for i in range(len(messages_for_llama) - 1, -1, -1):
                if messages_for_llama[i]["role"] == "user":
                    text_content = messages_for_llama[i]["content"]
                    messages_for_llama[i]["content"] = image_parts + [
                        {"type": "text", "text": text_content}
                    ]
                    break

        stop_conditions = ["<end_of_turn>", "<eos>", "<|endoftext|>", "<|eot_id|>", "<|im_end|>", "</s>"]
        if req.stop:
            stop_conditions.extend(req.stop)

        sampler_kwargs = dict(
            temperature=req.temperature if req.temperature is not None else args.temperature,
            top_k=req.top_k if req.top_k is not None else args.top_k,
            top_p=req.top_p if req.top_p is not None else args.top_p,
            min_p=req.min_p if req.min_p is not None else args.min_p,
            repeat_penalty=req.repetition_penalty if req.repetition_penalty is not None else args.repetition_penalty,
            presence_penalty=req.presence_penalty if req.presence_penalty is not None else args.presence_penalty,
            frequency_penalty=req.frequency_penalty if req.frequency_penalty is not None else args.frequency_penalty,
        )

        t_gen_start = time.time()

        async with gpu_lock:
            result = await run_in_threadpool(
                llm.create_chat_completion,
                messages=messages_for_llama,
                max_tokens=req.max_tokens,
                stop=stop_conditions,
                **sampler_kwargs,
            )

        t_end = time.time()

        answer = result["choices"][0]["message"]["content"].strip()
        usage = result.get("usage", {})
        prompt_tokens = usage.get("prompt_tokens", 0)
        completion_tokens = usage.get("completion_tokens", 0)
        total_tokens = usage.get("total_tokens", prompt_tokens + completion_tokens)
        time_gen = t_end - t_gen_start
        tps = completion_tokens / time_gen if time_gen > 0 else 0

        print(f"🤖 생성 완료: {completion_tokens} tokens ({tps:.2f} t/s)")

        return {
            "choices": [{"message": {"role": "assistant", "content": answer}}],
            "usage": {
                "prompt_tokens": prompt_tokens,
                "completion_tokens": completion_tokens,
                "total_tokens": total_tokens,
                "tps": round(tps, 2),
            },
        }

    except HTTPException:
        raise
    except Exception as e:
        import traceback
        traceback.print_exc()
        raise HTTPException(status_code=500, detail=str(e))


@app.get("/health")
async def health():
    return {"status": "ok" if llm is not None else "loading"}


# =====================================================================
# 6. 메인 실행 블록
# =====================================================================
if __name__ == "__main__":
    args = parser.parse_args()

    tensor_split = None
    if args.tensor_split:
        tensor_split = [float(v) for v in args.tensor_split.split(",") if v.strip()]

    mmproj_path = args.mmproj_path or find_mmproj_file(os.path.dirname(args.model_path))
    chat_handler = _build_chat_handler(mmproj_path, args.chat_handler)

    split_mode = _resolve_split_mode(args.split_mode)
    cache_type_k = _resolve_cache_type(args.cache_type_k)
    cache_type_v = _resolve_cache_type(args.cache_type_v)

    llama_kwargs: Dict[str, Any] = dict(
        model_path=args.model_path,
        n_ctx=args.n_ctx,
        n_gpu_layers=args.n_gpu_layers,
        n_threads=args.n_threads,
        chat_handler=chat_handler,
        verbose=True,
    )
    if tensor_split:
        llama_kwargs["tensor_split"] = tensor_split
    if split_mode is not None:
        llama_kwargs["split_mode"] = split_mode
    if cache_type_k is not None:
        llama_kwargs["type_k"] = cache_type_k
    if cache_type_v is not None:
        llama_kwargs["type_v"] = cache_type_v

    print(f"⏳ 모델 로딩 시작... {args.model_path}")
    try:
        llm = Llama(**llama_kwargs)
    except Exception as e:
        print(f"❌ 모델 로드 실패: {e}")
        sys.exit(1)

    print(f"🚀 서버 시작: http://{args.host}:{args.port}")
    uvicorn.run(app, host=args.host, port=args.port)
```

- [ ] **Step 2: 구문 검사**

Run: `python -c "import ast; ast.parse(open('Core/LlamaCpp/server.py', encoding='utf-8').read())"`
Expected: 에러 없이 종료 (exit code 0)

- [ ] **Step 3: 커밋**

```bash
git add Core/LlamaCpp/server.py
git commit -m "feat: add llama-cpp-python inference server"
```

---

### Task 9: `Ui/server_control.py` — 실행 인자 llama.cpp로 교체

**Files:**
- Modify: `Ui/server_control.py:216-277` (`start()` 메서드 내 LLM 서버 실행 블록)

- [ ] **Step 1: import 추가**

`Ui/server_control.py:27-29` 근처, 기존:

```python
# Core 접근 경로 설정
sys.path.append(os.path.abspath(os.path.join(os.path.dirname(__file__), '..')))
import Core.server_config as server_config
```

다음으로 교체:

```python
# Core 접근 경로 설정
sys.path.append(os.path.abspath(os.path.join(os.path.dirname(__file__), '..')))
import Core.server_config as server_config
from Core.LlamaCpp import gpu_config
```

- [ ] **Step 2: LLM 서버 실행 블록 교체**

`Ui/server_control.py:216-277`, 기존 전체 블록:

```python
        # ─────────────────────────────────────────────
        # 3. LLM 서버 실행 (ExLlamaV3)
        # ─────────────────────────────────────────────
        # ─────────────────────────────────────────────
        # 3. LLM 서버 실행 (ExLlamaV3)
        # ─────────────────────────────────────────────
        llama_model_path = f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}"
        llm_script = os.path.join(project_root, "Core", "ExLlamaV3", "server.py")
        
        # Context Size 보정 (256의 배수)
        try:
            context_val = int(server_config.LLM.CONTEXT)
        except (ValueError, TypeError):
            context_val = 4096
        if context_val % 256 != 0:
            new_context = ((context_val + 255) // 256) * 256
            logger.warning(f"Context size {context_val} -> {new_context} (256 배수 보정)")
            context_val = new_context

        # 설정된 파라미터 무조건 적용 (프리셋 무시)
        gen_params = {
            "temperature": server_config.LLM.TEMPERATURE,
            "top_k": server_config.LLM.TOP_K,
            "top_p": server_config.LLM.TOP_P,
            "min_p": server_config.LLM.MIN_P,
            "repetition_penalty": server_config.LLM.REPETITION_PENALTY,
            "presence_penalty": server_config.LLM.PRESENCE_PENALTY,
            "frequency_penalty": server_config.LLM.FREQUENCY_PENALTY,
        }

        # LLM 실행 인자 구성 (-mode 인자 완전 삭제)
        llama_args = [
            llm_script,
            "-m", llama_model_path,
            "--host", LLAMA_HOST,
            "--port", str(LLAMA_PORT),
            "--cache_size", str(context_val),
            "--gpu_index", str(server_config.LLM.GPU_INDEX),
            "--temperature", str(gen_params["temperature"]),
            "--top_k", str(gen_params["top_k"]),
            "--top_p", str(gen_params["top_p"]),
            "--min_p", str(gen_params["min_p"]),
            "--repetition_penalty", str(gen_params["repetition_penalty"]),
            "--presence_penalty", str(gen_params["presence_penalty"]),
            "--frequency_penalty", str(gen_params["frequency_penalty"]),
        ]

        if server_config.LLM.GPU_SPLIT:
            llama_args.extend(["--gpu_split", str(server_config.LLM.GPU_SPLIT)])
        if str(server_config.LLM.CACHE_QUANT) != "0":
            llama_args.extend(["--cache_quant", str(server_config.LLM.CACHE_QUANT)])
        
        # Tensor Parallelism (UI 체크박스 확인)
        if self.parent and hasattr(self.parent, "ParallelCheckBox") and self.parent.ParallelCheckBox.isChecked():
            llama_args.append("--tensor_parallel")
            logger.info("Tensor Parallelism 활성화됨")

        self.proc_llm.setWorkingDirectory(project_root)
        self.proc_llm.setProcessEnvironment(env_llm)
        logger.info(f"LLM 시작: {' '.join(llama_args)}")
        self._update_status_llm("booting")
        self.proc_llm.start(pyexe, llama_args)
```

다음으로 교체:

```python
        # ─────────────────────────────────────────────
        # 3. LLM 서버 실행 (llama-cpp-python)
        # ─────────────────────────────────────────────
        llama_model_path = f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}"
        llm_script = os.path.join(project_root, "Core", "LlamaCpp", "server.py")

        context_val = gpu_config.align_context(int(server_config.LLM.CONTEXT) if str(server_config.LLM.CONTEXT).isdigit() else 4096)

        tensor_split_str = gpu_config.select_active_tensor_split(
            str(server_config.LLM.GPU_INDEX), str(server_config.LLM.GPU_SPLIT)
        )
        split_mode = gpu_config.derive_split_mode(
            bool(self.parent and hasattr(self.parent, "ParallelCheckBox") and self.parent.ParallelCheckBox.isChecked())
        )
        cache_type = gpu_config.normalize_cache_type(str(server_config.LLM.CACHE_QUANT))
        gpu_layers = int(getattr(server_config.LLM, "GPU_LAYERS", -1))
        n_threads = int(server_config.LLM.CPU_THREADS) if str(server_config.LLM.CPU_THREADS).isdigit() else 1

        # 설정된 파라미터 무조건 적용 (프리셋 무시)
        gen_params = {
            "temperature": server_config.LLM.TEMPERATURE,
            "top_k": server_config.LLM.TOP_K,
            "top_p": server_config.LLM.TOP_P,
            "min_p": server_config.LLM.MIN_P,
            "repetition_penalty": server_config.LLM.REPETITION_PENALTY,
            "presence_penalty": server_config.LLM.PRESENCE_PENALTY,
            "frequency_penalty": server_config.LLM.FREQUENCY_PENALTY,
        }

        llama_args = [
            llm_script,
            "-m", llama_model_path,
            "--host", LLAMA_HOST,
            "--port", str(LLAMA_PORT),
            "--n_ctx", str(context_val),
            "--n_gpu_layers", str(gpu_layers),
            "--split_mode", split_mode,
            "--n_threads", str(n_threads),
            "--cache_type_k", cache_type,
            "--cache_type_v", cache_type,
            "--temperature", str(gen_params["temperature"]),
            "--top_k", str(gen_params["top_k"]),
            "--top_p", str(gen_params["top_p"]),
            "--min_p", str(gen_params["min_p"]),
            "--repetition_penalty", str(gen_params["repetition_penalty"]),
            "--presence_penalty", str(gen_params["presence_penalty"]),
            "--frequency_penalty", str(gen_params["frequency_penalty"]),
        ]

        if tensor_split_str:
            llama_args.extend(["--tensor_split", tensor_split_str])

        self.proc_llm.setWorkingDirectory(project_root)
        self.proc_llm.setProcessEnvironment(env_llm)
        logger.info(f"LLM 시작: {' '.join(llama_args)}")
        self._update_status_llm("booting")
        self.proc_llm.start(pyexe, llama_args)
```

- [ ] **Step 3: 구문 검사**

Run: `python -c "import ast; ast.parse(open('Ui/server_control.py', encoding='utf-8').read())"`
Expected: 에러 없이 종료

- [ ] **Step 4: 커밋**

```bash
git add Ui/server_control.py
git commit -m "refactor: launch llama-cpp-python server instead of ExLlamaV3"
```

---

### Task 10: `Ui/untitled.ui` — 기존 위젯 재해석 (캐시양자화/GPU비율/병렬모드/크레딧)

**Files:**
- Modify: `Ui/untitled.ui`

`.ui`는 Qt Designer XML이므로 각 Step은 정확한 텍스트 치환이다. 실행자는 Edit 도구로 아래 old/new 블록을 그대로 적용한다.

- [ ] **Step 1: `LLMCacheQuantComboBox` 항목을 llama.cpp 캐시 타입으로 교체**

`Ui/untitled.ui:394-424`, 기존:

```xml
            <widget class="QComboBox" name="LLMCacheQuantComboBox">
             <property name="geometry">
              <rect>
               <x>620</x>
               <y>30</y>
               <width>111</width>
               <height>31</height>
              </rect>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;0 : 일반&lt;/p&gt;&lt;p&gt;4 : 4비트 양자화&lt;/p&gt;&lt;p&gt;8 : 8비트 양자화 &lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="whatsThis">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;&lt;br/&gt;&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <item>
              <property name="text">
               <string>0</string>
              </property>
             </item>
             <item>
              <property name="text">
               <string>4</string>
              </property>
             </item>
             <item>
              <property name="text">
               <string>8</string>
              </property>
             </item>
            </widget>
```

다음으로 교체:

```xml
            <widget class="QComboBox" name="LLMCacheQuantComboBox">
             <property name="geometry">
              <rect>
               <x>620</x>
               <y>30</y>
               <width>111</width>
               <height>31</height>
              </rect>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;f16 : 양자화 없음 (기본)&lt;/p&gt;&lt;p&gt;q8_0 : 8비트 KV 캐시 양자화&lt;/p&gt;&lt;p&gt;q4_0 : 4비트 KV 캐시 양자화&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="whatsThis">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;&lt;br/&gt;&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <item>
              <property name="text">
               <string>f16</string>
              </property>
             </item>
             <item>
              <property name="text">
               <string>q8_0</string>
              </property>
             </item>
             <item>
              <property name="text">
               <string>q4_0</string>
              </property>
             </item>
            </widget>
```

- [ ] **Step 2: `GpuSpinBox0`을 GB 입력에서 비율(%) 입력으로 변경**

`Ui/untitled.ui:997-1012`, 기존:

```xml
             <widget class="QDoubleSpinBox" name="GpuSpinBox0">
              <property name="geometry">
               <rect>
                <x>20</x>
                <y>160</y>
                <width>101</width>
                <height>31</height>
               </rect>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;첫번째 그래픽카드의 최대 vram 사용량을 설정합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="singleStep">
               <double>0.010000000000000</double>
              </property>
             </widget>
```

다음으로 교체:

```xml
             <widget class="QDoubleSpinBox" name="GpuSpinBox0">
              <property name="geometry">
               <rect>
                <x>20</x>
                <y>160</y>
                <width>101</width>
                <height>31</height>
               </rect>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;첫번째 그래픽카드에 분배할 레이어 비율(%)을 설정합니다. (tensor_split)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="maximum">
               <double>100.000000000000000</double>
              </property>
              <property name="decimals">
               <number>0</number>
              </property>
              <property name="singleStep">
               <double>1.000000000000000</double>
              </property>
             </widget>
```

- [ ] **Step 3: `GpuSpinBox1`~`GpuSpinBox4`에 동일 패턴 적용**

`Ui/untitled.ui`에서 `GpuSpinBox1`, `GpuSpinBox2`, `GpuSpinBox3`, `GpuSpinBox4` 각각에 대해 Step 2와 동일한 방식으로 적용한다. 각 위젯은 `x`좌표(163/305/444/591)와 툴팁의 서수(두번째/세번째/네번째/다섯번째)만 다르고 구조는 동일하다. 예를 들어 `GpuSpinBox1`의 기존:

```xml
             <widget class="QDoubleSpinBox" name="GpuSpinBox1">
              <property name="geometry">
               <rect>
                <x>163</x>
                <y>160</y>
                <width>101</width>
                <height>31</height>
               </rect>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;두번째 그래픽카드의 최대 vram 사용량을 설정합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="singleStep">
               <double>0.010000000000000</double>
              </property>
             </widget>
```

다음으로 교체 (2/3/4도 동일 패턴, `x`/서수만 원본 그대로 유지):

```xml
             <widget class="QDoubleSpinBox" name="GpuSpinBox1">
              <property name="geometry">
               <rect>
                <x>163</x>
                <y>160</y>
                <width>101</width>
                <height>31</height>
               </rect>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;두번째 그래픽카드에 분배할 레이어 비율(%)을 설정합니다. (tensor_split)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="maximum">
               <double>100.000000000000000</double>
              </property>
              <property name="decimals">
               <number>0</number>
              </property>
              <property name="singleStep">
               <double>1.000000000000000</double>
              </property>
             </widget>
```

`GpuSpinBox2`(x=305, 세번째), `GpuSpinBox3`(x=444, 네번째), `GpuSpinBox4`(x=591, 다섯번째)도 같은 방식으로 툴팁 텍스트와 `maximum`/`decimals`/`singleStep` 속성을 추가한다.

- [ ] **Step 4: `ParallelCheckBox` 텍스트/툴팁을 split_mode=row 의미로 교체**

`Ui/untitled.ui:1232-1268`, 기존:

```xml
             <widget class="QCheckBox" name="ParallelCheckBox">
              <property name="geometry">
               <rect>
                <x>580</x>
                <y>240</y>
                <width>121</width>
                <height>21</height>
               </rect>
              </property>
              <property name="sizePolicy">
               <sizepolicy hsizetype="Minimum" vsizetype="Fixed">
                <horstretch>0</horstretch>
                <verstretch>0</verstretch>
               </sizepolicy>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;병렬 연산시 각 그래픽카드에 골고루 vram 을 할당합니다.&lt;/p&gt;&lt;p&gt;같은 사양의 그래픽카드를 여러개 사용하시거나 NvLink 사용시 추천드립니다.&lt;br/&gt;(현재 Gemma4 미지원)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="styleSheet">
               <string notr="true"/>
              </property>
              <property name="text">
               <string>병렬 연산 활성화</string>
              </property>
              <property name="iconSize">
               <size>
                <width>16</width>
                <height>16</height>
               </size>
              </property>
              <property name="checkable">
               <bool>true</bool>
              </property>
              <property name="checked">
               <bool>false</bool>
              </property>
             </widget>
```

다음으로 교체:

```xml
             <widget class="QCheckBox" name="ParallelCheckBox">
              <property name="geometry">
               <rect>
                <x>580</x>
                <y>240</y>
                <width>121</width>
                <height>21</height>
               </rect>
              </property>
              <property name="sizePolicy">
               <sizepolicy hsizetype="Minimum" vsizetype="Fixed">
                <horstretch>0</horstretch>
                <verstretch>0</verstretch>
               </sizepolicy>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;행 단위(Row)로 텐서를 분산합니다 (split_mode=row).&lt;/p&gt;&lt;p&gt;같은 사양의 그래픽카드를 여러개 사용하시거나 NvLink 사용시 추천드립니다. 끄면 레이어 단위(layer) 분산을 사용합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="styleSheet">
               <string notr="true"/>
              </property>
              <property name="text">
               <string>행 단위 분산 (Row Split)</string>
              </property>
              <property name="iconSize">
               <size>
                <width>16</width>
                <height>16</height>
               </size>
              </property>
              <property name="checkable">
               <bool>true</bool>
              </property>
              <property name="checked">
               <bool>false</bool>
              </property>
             </widget>
```

- [ ] **Step 5: 크레딧 링크를 exllamav3에서 llama-cpp-python으로 교체**

`Ui/untitled.ui:13285`, 기존 (한 줄):

```xml
&lt;p style=&quot; margin-top:5px; margin-bottom:0px; margin-left:0px; margin-right:0px; -qt-block-indent:0; text-indent:0px;&quot;&gt;      &lt;span style=&quot; font-size:14pt;&quot;&gt;        - &lt;/span&gt;&lt;a href=&quot;https://github.com/turboderp-org/exllamav3&quot;&gt;&lt;span style=&quot; font-size:14pt; text-decoration: underline; color:#000000;&quot;&gt;turboderp-org / exllama3&lt;/span&gt;&lt;/a&gt;&lt;span style=&quot; font-size:14pt;&quot;&gt;     &lt;/span&gt;  &lt;/p&gt;
```

다음으로 교체:

```xml
&lt;p style=&quot; margin-top:5px; margin-bottom:0px; margin-left:0px; margin-right:0px; -qt-block-indent:0; text-indent:0px;&quot;&gt;      &lt;span style=&quot; font-size:14pt;&quot;&gt;        - &lt;/span&gt;&lt;a href=&quot;https://github.com/abetlen/llama-cpp-python&quot;&gt;&lt;span style=&quot; font-size:14pt; text-decoration: underline; color:#000000;&quot;&gt;abetlen / llama-cpp-python&lt;/span&gt;&lt;/a&gt;&lt;span style=&quot; font-size:14pt;&quot;&gt;     &lt;/span&gt;  &lt;/p&gt;
```

- [ ] **Step 6: XML 유효성 검사**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui')"`
Expected: 에러 없이 종료

- [ ] **Step 7: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "refactor: reinterpret GPU/cache-quant widgets for llama.cpp semantics"
```

---

### Task 11: `Ui/untitled.ui` — GPU 레이어 수 / mmproj 위젯 신규 추가

**Files:**
- Modify: `Ui/untitled.ui`

이 태스크는 새 위젯을 추가하기 위해 3개 컨테이너의 높이와, 그 아래 형제 위젯들의 y좌표를 함께 조정한다. 순서대로 적용한다.

- [ ] **Step 1: `LLMFindGroupBox` 높이를 늘리고 mmproj 상태 위젯 추가**

`Ui/untitled.ui:199-294`, 기존 (그룹박스 geometry + 닫는 태그 부분만 표시):

```xml
        <widget class="QGroupBox" name="LLMFindGroupBox">
         <property name="geometry">
          <rect>
           <x>10</x>
           <y>10</y>
           <width>791</width>
           <height>71</height>
          </rect>
         </property>
```

다음으로 교체:

```xml
        <widget class="QGroupBox" name="LLMFindGroupBox">
         <property name="geometry">
          <rect>
           <x>10</x>
           <y>10</y>
           <width>791</width>
           <height>111</height>
          </rect>
         </property>
```

그리고 같은 그룹박스의 닫는 태그 바로 앞(`Ui/untitled.ui:292-294`), 기존:

```xml
          </widget>
         </widget>
        </widget>
        <widget class="QPushButton" name="LoadCommandButtonLLM">
```

다음으로 교체 (mmproj 상태 라벨/텍스트브라우저/버튼 3개 위젯을 `LLMLocationGroupBox` 닫힘 다음, `LLMFindGroupBox` 닫힘 전에 삽입):

```xml
          </widget>
         </widget>
         <widget class="QLabel" name="MmprojStatusLabel">
          <property name="geometry">
           <rect>
            <x>20</x>
            <y>72</y>
            <width>121</width>
            <height>31</height>
           </rect>
          </property>
          <property name="toolTip">
           <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델 폴더에서 자동 탐색된 vision projector(mmproj) 파일입니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
          <property name="text">
           <string>Vision(mmproj)</string>
          </property>
         </widget>
         <widget class="QTextBrowser" name="MmprojPathTextBrowser">
          <property name="geometry">
           <rect>
            <x>150</x>
            <y>72</y>
            <width>471</width>
            <height>31</height>
           </rect>
          </property>
          <property name="toolTip">
           <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;자동 탐색되었거나 수동으로 지정한 mmproj 파일 경로입니다. 비어있으면 텍스트 전용으로 기동됩니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
          <property name="styleSheet">
           <string notr="true">QTextBrowser {
    border: none;
    background-color: transparent;
}
</string>
          </property>
          <property name="html">
           <string>&lt;!DOCTYPE HTML PUBLIC &quot;-//W3C//DTD HTML 4.0//EN&quot; &quot;http://www.w3.org/TR/REC-html40/strict.dtd&quot;&gt;
&lt;html&gt;&lt;head&gt;&lt;meta name=&quot;qrichtext&quot; content=&quot;1&quot; /&gt;&lt;style type=&quot;text/css&quot;&gt;
p, li { white-space: pre-wrap; }
&lt;/style&gt;&lt;/head&gt;&lt;body style=&quot; font-family:'Gulim'; font-size:9pt; font-weight:400; font-style:normal;&quot;&gt;
&lt;p style=&quot; margin-top:0px; margin-bottom:0px; margin-left:0px; margin-right:0px; -qt-block-indent:0; text-indent:0px;&quot;&gt;(미탐지)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
         </widget>
         <widget class="QPushButton" name="MmprojFindButton">
          <property name="geometry">
           <rect>
            <x>630</x>
            <y>72</y>
            <width>141</width>
            <height>31</height>
           </rect>
          </property>
          <property name="toolTip">
           <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;자동 탐색이 실패했거나 다른 mmproj 파일을 쓰고 싶을 때 수동으로 지정합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
          </property>
          <property name="text">
           <string>수동 지정</string>
          </property>
         </widget>
        </widget>
        <widget class="QPushButton" name="LoadCommandButtonLLM">
```

- [ ] **Step 2: `LLMstackedWidget`과 `LoadCommandButtonLLM`을 40px 아래로 이동**

`Ui/untitled.ui:295-322`, 기존:

```xml
        <widget class="QPushButton" name="LoadCommandButtonLLM">
         <property name="geometry">
          <rect>
           <x>80</x>
           <y>638</y>
           <width>631</width>
           <height>51</height>
          </rect>
         </property>
         <property name="toolTip">
          <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;SQL 서버에 저장되어있는 설정 데이터를 불러옵니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
         </property>
         <property name="text">
          <string>SQL 서버에서 불러오기</string>
         </property>
        </widget>
        <widget class="QStackedWidget" name="LLMstackedWidget">
         <property name="geometry">
          <rect>
           <x>0</x>
           <y>80</y>
           <width>811</width>
           <height>541</height>
          </rect>
         </property>
```

다음으로 교체:

```xml
        <widget class="QPushButton" name="LoadCommandButtonLLM">
         <property name="geometry">
          <rect>
           <x>80</x>
           <y>678</y>
           <width>631</width>
           <height>51</height>
          </rect>
         </property>
         <property name="toolTip">
          <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;SQL 서버에 저장되어있는 설정 데이터를 불러옵니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
         </property>
         <property name="text">
          <string>SQL 서버에서 불러오기</string>
         </property>
        </widget>
        <widget class="QStackedWidget" name="LLMstackedWidget">
         <property name="geometry">
          <rect>
           <x>0</x>
           <y>120</y>
           <width>811</width>
           <height>541</height>
          </rect>
         </property>
```

- [ ] **Step 3: `LLMSettingGroupBox` 높이를 늘려 GPU 레이어 행 공간 확보**

`Ui/untitled.ui:324-335`, 기존:

```xml
          <widget class="QGroupBox" name="LLMSettingGroupBox">
           <property name="geometry">
            <rect>
             <x>10</x>
             <y>10</y>
             <width>791</width>
             <height>491</height>
            </rect>
           </property>
           <property name="title">
            <string>LLM 일반 설정</string>
           </property>
```

다음으로 교체:

```xml
          <widget class="QGroupBox" name="LLMSettingGroupBox">
           <property name="geometry">
            <rect>
             <x>10</x>
             <y>10</y>
             <width>791</width>
             <height>531</height>
            </rect>
           </property>
           <property name="title">
            <string>LLM 일반 설정</string>
           </property>
```

- [ ] **Step 4: CPU 그룹박스(`LLMOutputInGroupBox_3`) 높이를 늘리고 `LLMGpuLayersSpinBox` 추가**

`Ui/untitled.ui:1271-1283`, 기존:

```xml
           <widget class="QGroupBox" name="LLMOutputInGroupBox_3">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>430</y>
              <width>751</width>
              <height>51</height>
             </rect>
            </property>
            <property name="title">
             <string>CPU</string>
            </property>
            <widget class="QLabel" name="ThreadLabel">
```

다음으로 교체:

```xml
           <widget class="QGroupBox" name="LLMOutputInGroupBox_3">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>430</y>
              <width>751</width>
              <height>91</height>
             </rect>
            </property>
            <property name="title">
             <string>CPU / GPU 레이어</string>
            </property>
            <widget class="QLabel" name="GpuLayersLabel">
             <property name="geometry">
              <rect>
               <x>10</x>
               <y>50</y>
               <width>201</width>
               <height>31</height>
              </rect>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GPU에 오프로드할 레이어 수입니다. -1은 전체 레이어를 GPU에 올립니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="text">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p align=&quot;center&quot;&gt;GPU 레이어&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
            </widget>
            <widget class="QSpinBox" name="LLMGpuLayersSpinBox">
             <property name="geometry">
              <rect>
               <x>270</x>
               <y>50</y>
               <width>461</width>
               <height>31</height>
              </rect>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;-1 : 전체 레이어 GPU 오프로드 (기본)&lt;/p&gt;&lt;p&gt;0 : CPU 전용&lt;/p&gt;&lt;p&gt;그 외 : 지정한 레이어 수만큼만 GPU에 오프로드&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="minimum">
              <number>-1</number>
             </property>
             <property name="maximum">
              <number>999</number>
             </property>
             <property name="value">
              <number>-1</number>
             </property>
            </widget>
            <widget class="QLabel" name="ThreadLabel">
```

- [ ] **Step 5: `LLMAdvancedButton`을 40px 아래로 이동**

`Ui/untitled.ui:1560-1574` 부근, 기존:

```xml
          <widget class="QPushButton" name="LLMAdvancedButton">
           <property name="geometry">
            <rect>
             <x>650</x>
             <y>510</y>
             <width>121</width>
             <height>31</height>
            </rect>
           </property>
           <property name="toolTip">
            <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;고급 설정으로 이동합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
           </property>
           <property name="text">
            <string>고급 설정 &gt;&gt;</string>
           </property>
          </widget>
```

다음으로 교체:

```xml
          <widget class="QPushButton" name="LLMAdvancedButton">
           <property name="geometry">
            <rect>
             <x>650</x>
             <y>550</y>
             <width>121</width>
             <height>31</height>
            </rect>
           </property>
           <property name="toolTip">
            <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;고급 설정으로 이동합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
           </property>
           <property name="text">
            <string>고급 설정 &gt;&gt;</string>
           </property>
          </widget>
```

- [ ] **Step 6: XML 유효성 검사**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui')"`
Expected: 에러 없이 종료

- [ ] **Step 7: 앱을 띄워 레이아웃 육안 확인**

Run: `python ui_main.py`
Expected: 앱이 예외 없이 뜨고, LLM 탭에서 mmproj 행/GPU 레이어 행이 다른 위젯과 겹치지 않고 표시됨. 겹치거나 잘리면 Qt Designer에서 좌표를 미세 조정한다 (기능 자체는 좌표와 무관하게 동작함).

- [ ] **Step 8: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "feat: add GPU layer count and mmproj widgets to LLM settings UI"
```

---

### Task 12: `Ui/controllers.py` — 신규/변경 위젯 로드·저장 연결

**Files:**
- Modify: `Ui/controllers.py:262-272` (Windows 스레드 비활성화 제거), `Ui/controllers.py:650-709` (`_apply_llm_tts_ui`), `Ui/controllers.py:783-800` (`save_config`)

- [ ] **Step 1: Windows에서 `ThreadComboBox` 비활성화하던 로직 제거**

`Ui/controllers.py:262-272`, 기존:

```python
        # Windows 환경 예외 처리
        if platform.system() == "Windows":
            if hasattr(self.w, "ThreadComboBox"):
                self.w.ThreadComboBox.setEnabled(False)
                self.w.ThreadComboBox.setCurrentText("1")
                self.w.ThreadComboBox.setToolTip("Windows에서는 멀티 워커를 지원하지 않아 1로 고정됩니다.")
                logger.info("Windows 환경 감지: ThreadComboBox 비활성화 (1로 고정)")
        else:
            if hasattr(self.w, "ThreadComboBox"):
                self.w.ThreadComboBox.setEnabled(True)
                self.w.ThreadComboBox.setToolTip("")
```

다음으로 교체 (`ThreadComboBox`는 이제 uvicorn 워커 수가 아니라 llama.cpp `n_threads`를 의미하므로 OS와 무관하게 항상 활성화):

```python
        # ThreadComboBox는 llama.cpp의 n_threads(CPU 추론 스레드 수)를 의미하므로
        # OS와 무관하게 항상 활성화한다 (uvicorn 워커 수와는 무관).
        if hasattr(self.w, "ThreadComboBox"):
            self.w.ThreadComboBox.setEnabled(True)
            self.w.ThreadComboBox.setToolTip("코어가 아니라 스레드 갯수를 지정해주세요.\n실제 스레드 갯수보다 초과되면 안됩니다.")
```

- [ ] **Step 2: `_apply_llm_tts_ui`에 `LLMGpuLayersSpinBox`, mmproj 표시 반영 추가**

`Ui/controllers.py:676-681`, 기존:

```python
        # LLM 설정
        self._set_text("LLMLocationTextBrowser", data.get("LOCATION"))
        self._set_text("LLMModelTextBrowser", data.get("LOCATION_MODEL"))
        set_spin("LLMOutputSpinBox", data.get("CONTEXT", data.get("context")))
        set_combo("ThreadComboBox", data.get("CPU_THREADS", data.get("cpu_threads")))
        set_combo("LLMCacheQuantComboBox", data.get("CACHE_QUANT", data.get("llm_cache_quant")))
```

다음으로 교체:

```python
        # LLM 설정
        self._set_text("LLMLocationTextBrowser", data.get("LOCATION"))
        self._set_text("LLMModelTextBrowser", data.get("LOCATION_MODEL"))
        set_spin("LLMOutputSpinBox", data.get("CONTEXT", data.get("context")))
        set_combo("ThreadComboBox", data.get("CPU_THREADS", data.get("cpu_threads")))
        set_combo("LLMCacheQuantComboBox", data.get("CACHE_QUANT", data.get("llm_cache_quant")))
        set_spin("LLMGpuLayersSpinBox", data.get("GPU_LAYERS", data.get("llm_gpu_layers", -1)))
        self._refresh_mmproj_display(data.get("LOCATION"), data.get("LOCATION_MODEL"))
```

- [ ] **Step 3: mmproj 자동탐색 표시 헬퍼 메서드 추가**

`Ui/controllers.py`의 `_apply_llm_tts_ui` 메서드 바로 위(`Ui/controllers.py:650` 앞)에 새 메서드를 추가한다:

```python
    def _refresh_mmproj_display(self, location, location_model):
        """모델 폴더에서 mmproj 파일을 자동 탐색해 상태 텍스트브라우저에 표시한다."""
        from Core.LlamaCpp.mmproj import find_mmproj_file

        if not location or not location_model:
            self._set_text("MmprojPathTextBrowser", "(미탐지)")
            return

        model_dir = os.path.join(location, location_model)
        model_dir = model_dir if os.path.isdir(model_dir) else location
        found = find_mmproj_file(model_dir)
        self._set_text("MmprojPathTextBrowser", found or "(미탐지)")
```

- [ ] **Step 4: `MmprojFindButton` 클릭 시 수동 지정 다이얼로그 연결**

`Ui/controllers.py:210-217` 근처(`_connect_buttons` 메서드 내 모델 파일 찾기 버튼들), 기존:

```python
        # 모델 파일 찾기 버튼
        if hasattr(self.w, "LLMFindButton"):
            self.w.LLMFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_LLM))
        if hasattr(self.w, "EmotionFindButton"):
            self.w.EmotionFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_EMOTION))
        if hasattr(self.w, "TTSGPTFindButton"):
            self.w.TTSGPTFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_TTS_GPT))
        if hasattr(self.w, "TTSCKPTFindButton"):
            self.w.TTSCKPTFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_TTS_CKPT))
```

다음으로 교체:

```python
        # 모델 파일 찾기 버튼
        if hasattr(self.w, "LLMFindButton"):
            self.w.LLMFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_LLM))
        if hasattr(self.w, "EmotionFindButton"):
            self.w.EmotionFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_EMOTION))
        if hasattr(self.w, "TTSGPTFindButton"):
            self.w.TTSGPTFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_TTS_GPT))
        if hasattr(self.w, "TTSCKPTFindButton"):
            self.w.TTSCKPTFindButton.clicked.connect(partial(self.on_model_find_button, MODEL_TTS_CKPT))
        if hasattr(self.w, "MmprojFindButton"):
            self.w.MmprojFindButton.clicked.connect(self.on_mmproj_find_button)
```

그리고 `on_model_find_button` 메서드(`Ui/controllers.py:498-522`) 바로 뒤에 새 핸들러를 추가한다:

```python
    def on_mmproj_find_button(self, *_, **__):
        """mmproj GGUF 파일을 수동으로 지정합니다."""
        path, _ = QFileDialog.getOpenFileName(self.w, "mmproj 파일 선택", "", "GGUF Files (*.gguf)")
        if path:
            self._set_text("MmprojPathTextBrowser", path)
```

- [ ] **Step 5: `save_config`에 `GPU_LAYERS` 저장 추가**

`Ui/controllers.py:792` 근처, 기존:

```python
            "CACHE_QUANT": get_combo_text("LLMCacheQuantComboBox"),
            "TENSOR_PARALLEL": get_check("ParallelCheckBox"),
```

다음으로 교체:

```python
            "CACHE_QUANT": get_combo_text("LLMCacheQuantComboBox"),
            "TENSOR_PARALLEL": get_check("ParallelCheckBox"),
            "GPU_LAYERS": int(get_spin("LLMGpuLayersSpinBox", -1)),
```

- [ ] **Step 6: `GpuSpinBox{i}` 저장 값의 의미가 GB→퍼센트로 바뀌었는지 확인**

`save_config`의 GPU 설정 수집 루프(`Ui/controllers.py:745-780`)는 이미 `GpuSpinBox{i}.value()`를 그대로 `gpu_split_values`에 담아 `GPU_SPLIT` 문자열로 저장하는 구조라 코드 변경은 필요 없다 — Task 10에서 스핀박스의 `maximum`을 100으로 바꿨으므로 저장되는 값 자체가 자동으로 "퍼센트"가 된다. 다만 로컬 변수명 `limit_gb`가 이제 오해를 유발하므로 가독성을 위해 리네임한다.

`Ui/controllers.py:745-780`, 기존:

```python
        active_gpu_indices = []
        gpu_split_values = []
        gpu_list = []
        current_gpus = ws_server.get_all_vram_info()
        
        for i, gpu in enumerate(current_gpus):
            chk = getattr(self.w, f"GpuCheckBox{i}", None)
            spin = getattr(self.w, f"GpuSpinBox{i}", None)
            
            enabled = chk.isChecked() if chk else False
            limit_gb = spin.value() if spin else 0.0
            
            if enabled:
                active_gpu_indices.append(str(i))
                gpu_split_values.append(str(limit_gb))
            else:
                gpu_split_values.append("0")
                
            gpu_list.append({
                "index": i,
                "name": gpu["gpu_name"],
                "total_mb": gpu["gpu_total"],
                "enabled": enabled,
                "limit_gb": limit_gb
            })
```

다음으로 교체:

```python
        active_gpu_indices = []
        gpu_split_values = []
        gpu_list = []
        current_gpus = ws_server.get_all_vram_info()
        
        for i, gpu in enumerate(current_gpus):
            chk = getattr(self.w, f"GpuCheckBox{i}", None)
            spin = getattr(self.w, f"GpuSpinBox{i}", None)
            
            enabled = chk.isChecked() if chk else False
            ratio_percent = spin.value() if spin else 0.0
            
            if enabled:
                active_gpu_indices.append(str(i))
                gpu_split_values.append(str(ratio_percent))
            else:
                gpu_split_values.append("0")
                
            gpu_list.append({
                "index": i,
                "name": gpu["gpu_name"],
                "total_mb": gpu["gpu_total"],
                "enabled": enabled,
                "ratio_percent": ratio_percent
            })
```

`_apply_gpu_config`(`Ui/controllers.py:614-648`)도 `saved.get("limit_gb", 0)`을 읽으므로 함께 확인한다:

`Ui/controllers.py:638-646`, 기존:

```python
            for saved in saved_gpus:
                idx = saved.get("index")
                if idx is None: continue
                spin = getattr(self.w, f"GpuSpinBox{idx}", None)
                if spin:
                    try:
                        spin.setValue(float(saved.get("limit_gb", 0)))
                    except Exception:
                        pass
```

다음으로 교체 (신규 키 `ratio_percent`를 우선 읽고, 예전 `config.json`(구 `limit_gb` 키)과의 하위 호환을 위해 폴백한다):

```python
            for saved in saved_gpus:
                idx = saved.get("index")
                if idx is None: continue
                spin = getattr(self.w, f"GpuSpinBox{idx}", None)
                if spin:
                    try:
                        spin.setValue(float(saved.get("ratio_percent", saved.get("limit_gb", 0))))
                    except Exception:
                        pass
```

- [ ] **Step 7: 구문 검사**

Run: `python -c "import ast; ast.parse(open('Ui/controllers.py', encoding='utf-8').read())"`
Expected: 에러 없이 종료

- [ ] **Step 8: 커밋**

```bash
git add Ui/controllers.py
git commit -m "feat: wire GPU layers and mmproj widgets into config load/save"
```

---

### Task 13: ExLlamaV3 제거 및 문서 갱신

**Files:**
- Delete: `Core/ExLlamaV3/`
- Modify: `README.md`

- [ ] **Step 1: ExLlamaV3 폴더 삭제**

```bash
git rm -r Core/ExLlamaV3
```

- [ ] **Step 2: 잔여 참조 확인**

Run: `grep -rin "exllama" --include="*.py" .`
Expected: 결과 없음 (있다면 해당 파일을 찾아 llama-cpp-python 관련 내용으로 교체)

- [ ] **Step 3: README.md 기술 스택/구조 섹션 갱신**

`README.md:45-47`, 기존:

```markdown
### AI & ML
*   **LLM Backend**: ExLlamaV3 (Gemma 3, Phi-4 지원)
*   **TTS Engine**: GPT-SoVITS
```

다음으로 교체:

```markdown
### AI & ML
*   **LLM Backend**: llama-cpp-python (GGUF, Gemma 3/4 지원)
*   **TTS Engine**: GPT-SoVITS
```

`README.md:117-134` 프로젝트 구조 섹션, 기존:

```markdown
├── Core/                  # 핵심 로직 (AI, DB, 통신)
│   ├── emotion_analyzer.py  # 감정 분석 (KoELECTRA)
│   ├── llm_handler.py       # LLM 추론 및 프롬프트 관리
│   ├── rag_search.py        # 웹 검색 (RAG) 로직
│   ├── server_config.py     # 전역 설정 클래스
│   ├── sql.py               # MySQL 데이터베이스 관리
│   ├── tts_client.py        # GPT-SoVITS 클라이언트
│   ├── runtime_control.py   # 프로세스 재시작 제어
│   ├── ExLlamaV3/           # (Submodule) LLM 백엔드
│   └── GptSoVits/           # (Submodule) TTS 백엔드
```

다음으로 교체:

```markdown
├── Core/                  # 핵심 로직 (AI, DB, 통신)
│   ├── emotion_analyzer.py  # 감정 분석 (KoELECTRA)
│   ├── llm_handler.py       # LLM 추론 및 프롬프트 관리
│   ├── rag_search.py        # 웹 검색 (RAG) 로직
│   ├── server_config.py     # 전역 설정 클래스
│   ├── sql.py               # MySQL 데이터베이스 관리
│   ├── tts_client.py        # GPT-SoVITS 클라이언트
│   ├── runtime_control.py   # 프로세스 재시작 제어
│   ├── LlamaCpp/             # llama-cpp-python 기반 LLM 백엔드
│   └── GptSoVits/           # (Submodule) TTS 백엔드
```

- [ ] **Step 4: 커밋**

```bash
git add README.md
git commit -m "chore: remove ExLlamaV3 backend and update docs"
```

---

### Task 14: 수동 End-to-End 검증

**Files:** 없음 (검증 전용 태스크)

이 태스크는 실제 GGUF 모델 파일과 GPU가 필요하므로 자동화하지 않는다. 사용자가 GGUF 변환/업로드를 완료한 뒤 아래 체크리스트를 수행한다.

- [ ] **Step 1: 의존성 설치 확인**

```bash
pip install llama-cpp-python
```
CUDA 가속이 필요하면 `CMAKE_ARGS="-DGGML_CUDA=on"` 환경변수를 설정한 뒤 재설치한다 (플랫폼에 따라 정확한 빌드 플래그는 llama-cpp-python 공식 문서를 참고).

- [ ] **Step 2: 텍스트 전용 모델 기동 확인**

```bash
python Core/LlamaCpp/server.py -m <텍스트전용.gguf 경로> --host 127.0.0.1 --port 8000 --n_ctx 4096 --n_gpu_layers -1
```
Expected: "🚀 서버 시작" 로그 출력, `curl http://127.0.0.1:8000/health`가 `{"status":"ok"}` 반환.

- [ ] **Step 3: `/v1/chat/completions` 텍스트 요청 확인**

```bash
curl -X POST http://127.0.0.1:8000/v1/chat/completions \
  -F 'request_json={"messages":[{"role":"user","content":"안녕"}],"max_response_tokens":64}'
```
Expected: `choices[0].message.content`에 정상 응답, `usage.tps` > 0.

- [ ] **Step 4: mmproj가 있는 모델로 이미지 요청 확인**

mmproj GGUF를 모델과 같은 폴더에 두고 서버를 재기동한 뒤:

```bash
curl -X POST http://127.0.0.1:8000/v1/chat/completions \
  -F 'images=@test.jpg' \
  -F 'request_json={"messages":[{"role":"user","content":"이 이미지를 설명해줘"}],"max_response_tokens":128}'
```
Expected: 이미지 내용을 반영한 응답.

- [ ] **Step 5: 멀티 GPU / split_mode 확인**

2개 이상 GPU 환경에서 `--tensor_split "50,50"`, `--split_mode row`와 `--split_mode layer` 각각으로 기동해 정상 로딩되는지 확인한다.

- [ ] **Step 6: UI를 통한 전체 흐름 확인**

```bash
python ui_main.py
```
LLM 탭에서 GGUF 모델 경로 지정 → GPU 체크박스/비율(%) 조정 → GPU 레이어 스핀박스 설정 → 캐시 타입 선택 → 적용 → 시작 버튼 클릭. `Core/LlamaCpp/server.py`가 올바른 인자로 기동되는지 로그(`LLM 시작: ...`)를 확인하고, 상태 표시등이 `running(ready)`가 되는지 확인한다.

- [ ] **Step 7: 설정 왕복(로드→저장→재로드) 확인**

GPU 비율/레이어 수/캐시 타입을 변경 후 적용 → 앱 재시작 → 값이 그대로 복원되는지 확인한다.

- [ ] **Step 8: 회귀 확인**

TTS, 감정 분석, RAG 검색이 이번 변경과 무관하게 정상 동작하는지 짧게 확인한다 (백엔드 교체가 `llm_handler.py` 계약을 유지했으므로 정상이어야 함).

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 6개 섹션(서버, 실행계약, GPU/설정 UI, 설정저장계층, 모델레지스트리, 삭제대상) 모두 Task 1~13에 매핑됨. 에러 처리/테스트계획 섹션은 Task 8, 14에 반영.
- **플레이스홀더 스캔**: TBD/TODO 없음. Task 14는 자동화 불가 항목이라 명시적으로 "수동 검증"으로 표시했으며 각 스텝에 실행 가능한 명령과 기대 결과를 명시함.
- **타입/이름 일관성**: `gpu_config.py`의 함수 시그니처(`align_context`, `select_active_tensor_split`, `derive_split_mode`, `normalize_cache_type`)는 Task 1~3에서 정의된 그대로 Task 9(`server_control.py`)와 Task 8(`server.py`는 이 모듈을 쓰지 않고 자체 CLI 인자를 받으므로 무관)에서 동일하게 사용됨. `GPU_LAYERS`(서버설정)/`llm_gpu_layers`(DB)/`GPU_LAYERS`(config.json)/`LLMGpuLayersSpinBox`(UI) 명명이 Task 5, 6, 11, 12에서 일관되게 연결됨.
