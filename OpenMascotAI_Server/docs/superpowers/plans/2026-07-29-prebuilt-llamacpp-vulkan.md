# 프리빌드 llama.cpp(Vulkan) 전환 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** llama-cpp-python(FastAPI 래퍼)을 llama.cpp 공식 프리빌드 Vulkan 바이너리(`llama-server`, b10173)로 교체해 Windows/Ubuntu · 인텔/AMD/엔비디아 전 벤더에서 LLM 추론을 구동한다.

**Architecture:** `Core/LlamaCpp/binaries.py`(신설)가 OS별 아카이브를 자동 해제해 실행 파일을 제공하고, `Ui/server_control.py`가 그 바이너리를 직접 기동한다(파이썬 프록시 삭제). `Core/llm_handler.py`는 커스텀 multipart 계약에서 OpenAI 표준 계약(이미지 base64 인라인, `json_schema`, `chat_template_kwargs`)으로 전환한다.

**Tech Stack:** Python 3.10+, 표준 라이브러리(zipfile/tarfile), requests, PyQt5(QProcess/QNetworkAccessManager), pytest.

**스펙:** `docs/superpowers/specs/2026-07-29-prebuilt-llamacpp-vulkan-design.md`

**리포 주의사항:**
- 이 프로젝트의 git 리포 루트는 홈 디렉터리다. `git add`는 반드시 작업 디렉터리(`Lucia_backup`) 기준 **상대 경로**로 실행한다.
- `git commit`/`git status`가 거대한 워크트리 스캔 때문에 1~2분 이상 걸릴 수 있다. 타임아웃이 나도 `git log --oneline -1`로 커밋 성공 여부를 먼저 확인할 것.
- 테스트 실행: 작업 디렉터리 `C:\Users\USERNAME\Documents\GitHub\Lucia_backup`에서 `python -m pytest ...`.

---

### Task 1: 바이너리 부트스트랩 모듈 `Core/LlamaCpp/binaries.py`

OS를 판별해 맞는 아카이브(zip/tar.gz)를 `Core/LlamaCpp/bin/<os>-vulkan-b10173/`에 멱등하게 해제하고 `llama-server` 실행 파일 경로와 추가 환경변수를 돌려준다.

**Files:**
- Create: `Core/LlamaCpp/binaries.py`
- Test: `tests/test_llamacpp_binaries.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_binaries.py` 전체 내용:

```python
"""binaries.resolve_server_binary — OS별 프리빌드 아카이브 자동 해제 테스트.

실제 수백 MB 아카이브 대신, 실제와 같은 내부 구조(윈도우 zip은 루트가 평평,
우분투 tar.gz는 최상위 llama-b10173/ 폴더)를 가진 가짜 아카이브로 검증한다.
"""
import os
import tarfile
import zipfile

import pytest

from Core.LlamaCpp import binaries


def _make_fake_win_zip(base_dir):
    """실제 zip처럼 루트에 exe/dll이 평평하게 들어있는 가짜 아카이브를 만든다."""
    archive = os.path.join(base_dir, binaries.WIN_ARCHIVE)
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", "fake exe")
        zf.writestr("ggml-vulkan.dll", "fake dll")
    return archive


def _make_fake_linux_targz(base_dir):
    """실제 tar.gz처럼 최상위 llama-b10173/ 폴더 안에 파일이 들어있는 가짜 아카이브."""
    archive = os.path.join(base_dir, binaries.LINUX_ARCHIVE)
    src = os.path.join(base_dir, "_src", "llama-b10173")
    os.makedirs(src)
    for name in ("llama-server", "libggml-vulkan.so", "LICENSE"):
        with open(os.path.join(src, name), "w", encoding="utf-8") as f:
            f.write("fake bin")
    with tarfile.open(archive, "w:gz") as tf:
        tf.add(src, arcname="llama-b10173")
    return archive


def test_windows_extracts_flat_zip_and_returns_exe(tmp_path):
    base = str(tmp_path)
    _make_fake_win_zip(base)

    result = binaries.resolve_server_binary(base, system="Windows")

    assert result.exe_path == os.path.join(base, "bin", binaries.WIN_BIN_DIR, "llama-server.exe")
    assert os.path.isfile(result.exe_path)
    assert os.path.isfile(os.path.join(result.bin_dir, "ggml-vulkan.dll"))
    assert result.env == {}


def test_linux_strips_top_folder_and_sets_ld_library_path(tmp_path):
    """tar.gz의 최상위 llama-b10173/ 폴더를 벗겨내고 bin_dir 바로 아래에 풀어야 하며,
    .so 로딩을 위해 LD_LIBRARY_PATH를 bin_dir로 지정해야 한다."""
    base = str(tmp_path)
    _make_fake_linux_targz(base)

    result = binaries.resolve_server_binary(base, system="Linux")

    assert result.exe_path == os.path.join(base, "bin", binaries.LINUX_BIN_DIR, "llama-server")
    assert os.path.isfile(result.exe_path)
    # 최상위 폴더가 벗겨지지 않았다면 이 경로가 존재한다
    assert not os.path.exists(os.path.join(result.bin_dir, "llama-b10173"))
    assert result.env == {"LD_LIBRARY_PATH": result.bin_dir}


def test_linux_marks_extracted_files_executable(tmp_path, monkeypatch):
    """리눅스에서는 해제된 파일에 실행 권한을 부여해야 한다 (tar 해제만으로는 부족할 수 있음)."""
    import stat
    base = str(tmp_path)
    _make_fake_linux_targz(base)
    chmod_calls = []
    real_chmod = os.chmod
    monkeypatch.setattr(os, "chmod", lambda p, m: chmod_calls.append((p, m)) or real_chmod(p, m))

    result = binaries.resolve_server_binary(base, system="Linux")

    exec_bits = stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH
    server_calls = [m for p, m in chmod_calls if os.path.basename(p) == "llama-server"]
    assert server_calls, "llama-server에 chmod가 호출되지 않았습니다"
    assert server_calls[0] & exec_bits == exec_bits


def test_resolve_is_idempotent_and_skips_extraction_when_exe_exists(tmp_path):
    """이미 해제돼 있으면(실행 파일 존재) 아카이브가 없어도 재해제 없이 성공해야 한다."""
    base = str(tmp_path)
    archive = _make_fake_win_zip(base)
    first = binaries.resolve_server_binary(base, system="Windows")
    os.remove(archive)  # 아카이브를 지워도

    second = binaries.resolve_server_binary(base, system="Windows")  # 예외 없이

    assert second.exe_path == first.exe_path
    assert os.path.isfile(second.exe_path)


def test_missing_archive_raises_helpful_error(tmp_path):
    with pytest.raises(FileNotFoundError) as excinfo:
        binaries.resolve_server_binary(str(tmp_path), system="Windows")
    msg = str(excinfo.value)
    assert binaries.WIN_ARCHIVE in msg
    assert "Core/LlamaCpp" in msg


def test_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError) as excinfo:
        binaries.resolve_server_binary(str(tmp_path), system="Darwin")
    assert "Darwin" in str(excinfo.value)
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_llamacpp_binaries.py -v`
Expected: FAIL — `ModuleNotFoundError` 또는 `ImportError: cannot import name 'binaries'`

- [ ] **Step 3: 최소 구현 작성**

`Core/LlamaCpp/binaries.py` 전체 내용:

```python
"""OS별 프리빌드 llama.cpp(Vulkan) 아카이브를 해제하고 llama-server 경로를 제공한다.

아카이브 2종은 사용자가 직접 받아 Core/LlamaCpp/에 둔다 (수백 MB — gitignore 대상).
  - Windows: llama-b10173-bin-win-vulkan-x64.zip  (압축 루트에 exe/dll이 평평)
  - Ubuntu : llama-b10173-bin-ubuntu-vulkan-x64.tar.gz  (최상위 llama-b10173/ 폴더 포함)
해제 폴더명에 빌드 번호가 들어가므로, 아카이브를 새 빌드로 교체하면 새 폴더에
자동으로 다시 해제된다.
"""
import os
import platform
import stat
import tarfile
import zipfile
from dataclasses import dataclass, field
from typing import Dict, Optional

BUILD = "b10173"
WIN_ARCHIVE = f"llama-{BUILD}-bin-win-vulkan-x64.zip"
LINUX_ARCHIVE = f"llama-{BUILD}-bin-ubuntu-vulkan-x64.tar.gz"
WIN_BIN_DIR = f"win-vulkan-{BUILD}"
LINUX_BIN_DIR = f"ubuntu-vulkan-{BUILD}"


@dataclass
class ServerBinary:
    exe_path: str   # llama-server 실행 파일 절대경로
    bin_dir: str    # 해제된 바이너리 폴더 (리눅스에서는 작업 디렉터리 겸 LD_LIBRARY_PATH)
    env: Dict[str, str] = field(default_factory=dict)  # 기동 시 추가할 환경변수


def resolve_server_binary(base_dir: str, system: Optional[str] = None) -> ServerBinary:
    """현재 OS에 맞는 llama-server를 준비한다. 필요 시 아카이브를 해제한다(멱등).

    Args:
        base_dir: 아카이브가 놓인 폴더 (= Core/LlamaCpp).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
    """
    system = system or platform.system()

    if system == "Windows":
        bin_dir = os.path.join(base_dir, "bin", WIN_BIN_DIR)
        exe = os.path.join(bin_dir, "llama-server.exe")
        if not os.path.isfile(exe):
            _extract_zip(os.path.join(base_dir, WIN_ARCHIVE), bin_dir)
        return ServerBinary(exe_path=exe, bin_dir=bin_dir)

    if system == "Linux":
        bin_dir = os.path.join(base_dir, "bin", LINUX_BIN_DIR)
        exe = os.path.join(bin_dir, "llama-server")
        if not os.path.isfile(exe):
            _extract_tar_stripped(os.path.join(base_dir, LINUX_ARCHIVE), bin_dir)
            _make_executable(bin_dir)
        return ServerBinary(exe_path=exe, bin_dir=bin_dir, env={"LD_LIBRARY_PATH": bin_dir})

    raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")


def _require_archive(archive: str) -> None:
    if not os.path.isfile(archive):
        raise FileNotFoundError(
            f"llama.cpp 프리빌드 아카이브가 없습니다: {archive}\n"
            f"https://github.com/ggml-org/llama.cpp/releases 에서 "
            f"{os.path.basename(archive)} 를 받아 Core/LlamaCpp/ 에 두세요."
        )


def _extract_zip(archive: str, dest: str) -> None:
    """윈도우 zip은 루트가 평평하므로 그대로 해제한다."""
    _require_archive(archive)
    os.makedirs(dest, exist_ok=True)
    with zipfile.ZipFile(archive) as zf:
        zf.extractall(dest)


def _extract_tar_stripped(archive: str, dest: str) -> None:
    """우분투 tar.gz는 최상위 llama-<빌드>/ 폴더를 벗겨내고(dest 바로 아래로) 해제한다."""
    _require_archive(archive)
    os.makedirs(dest, exist_ok=True)
    with tarfile.open(archive, "r:gz") as tf:
        for member in tf.getmembers():
            parts = member.name.split("/", 1)
            if len(parts) < 2 or not parts[1]:
                continue  # 최상위 폴더 엔트리 자체는 건너뛴다
            member.name = parts[1]
            tf.extract(member, dest)


def _make_executable(bin_dir: str) -> None:
    """해제된 모든 파일에 실행 권한을 부여한다 (llama-server 및 .so 로더 대비)."""
    exec_bits = stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH
    for name in os.listdir(bin_dir):
        path = os.path.join(bin_dir, name)
        if os.path.isfile(path):
            os.chmod(path, os.stat(path).st_mode | exec_bits)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_llamacpp_binaries.py -v`
Expected: 6 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/binaries.py tests/test_llamacpp_binaries.py
git commit -m "feat: llama.cpp 프리빌드 아카이브 OS별 자동 해제 모듈"
```

---

### Task 2: 인자 조립·모델 파일 검증 `Core/LlamaCpp/server_args.py`

llama-server CLI 인자 조립과 mmproj/LoRA 경로 확정·검증을 담당하는 순수 함수. 기존 `Ui/server_control.py`의 `collect_model_path_args`와 구 `server.py`의 `_validate_startup_files`를 대체한다.

**Files:**
- Create: `Core/LlamaCpp/server_args.py`
- Test: `tests/test_server_args.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_args.py` 전체 내용:

```python
"""server_args — llama-server 인자 조립과 mmproj/LoRA 검증 테스트."""
import pytest

from Core.LlamaCpp.server_args import build_server_args, resolve_model_files


def _base_kwargs(**overrides):
    kwargs = dict(
        model_path="D:/m/model.gguf",
        mmproj_path="D:/m/mmproj.gguf",
        host="127.0.0.1",
        port=8000,
        n_ctx=4096,
        n_gpu_layers=-1,
        split_mode="layer",
        n_threads=4,
        cache_type="f16",
        gen_params={
            "temperature": "0.8", "top_k": "40", "top_p": "0.9", "min_p": "0.05",
            "repetition_penalty": "1.05", "presence_penalty": "0.0", "frequency_penalty": "0.0",
        },
    )
    kwargs.update(overrides)
    return kwargs


def _is_value(token):
    """옵션 값 판별: '-'로 시작해도 음수(-1 등)면 값으로 취급한다."""
    if not token.startswith("-"):
        return True
    try:
        float(token)
        return True
    except ValueError:
        return False


def _pairs(args):
    """['-m', 'x', ...] → {'-m': 'x', ...} (플래그 단독 옵션은 값 None)"""
    result = {}
    i = 0
    while i < len(args):
        if i + 1 < len(args) and _is_value(args[i + 1]):
            result[args[i]] = args[i + 1]
            i += 2
        else:
            result[args[i]] = None
            i += 1
    return result


def test_basic_arg_mapping():
    args = build_server_args(**_base_kwargs())
    got = _pairs(args)
    assert got["-m"] == "D:/m/model.gguf"
    assert got["--mmproj"] == "D:/m/mmproj.gguf"
    assert got["--host"] == "127.0.0.1"
    assert got["--port"] == "8000"
    assert got["-c"] == "4096"
    assert got["-ngl"] == "-1"
    assert got["--split-mode"] == "layer"
    assert got["-t"] == "4"
    assert got["--cache-type-k"] == "f16"
    assert got["--cache-type-v"] == "f16"
    assert got["--temp"] == "0.8"
    assert got["--top-k"] == "40"
    assert got["--top-p"] == "0.9"
    assert got["--min-p"] == "0.05"
    assert got["--repeat-penalty"] == "1.05"
    assert got["--presence-penalty"] == "0.0"
    assert got["--frequency-penalty"] == "0.0"
    # 채팅 템플릿(chat_template_kwargs 지원)과 웹 UI 비활성화는 항상 켠다
    assert "--jinja" in args
    assert "--no-webui" in args


def test_flash_attn_forced_on_when_cache_quantized():
    """KV 캐시 양자화(q8_0/q4_0)는 Flash Attention이 필요하다 — -fa on 동반."""
    args = build_server_args(**_base_kwargs(cache_type="q8_0"))
    assert _pairs(args)["--cache-type-v"] == "q8_0"
    idx = args.index("-fa")
    assert args[idx + 1] == "on"


def test_no_flash_attn_flag_for_f16_cache():
    """f16이면 -fa를 강제하지 않는다 (llama-server 기본값 auto에 맡긴다)."""
    args = build_server_args(**_base_kwargs(cache_type="f16"))
    assert "-fa" not in args


def test_tensor_split_included_only_when_set():
    with_ts = build_server_args(**_base_kwargs(tensor_split="50,50"))
    without_ts = build_server_args(**_base_kwargs())
    assert _pairs(with_ts)["-ts"] == "50,50"
    assert "-ts" not in without_ts


def test_lora_scaled_included_with_scale():
    """런타임 LoRA는 --lora-scaled <경로> <스케일> 형태여야 한다.
    스케일 8.0은 rslora(r=64, alpha=64)의 유효 스케일(alpha/√r) 재현 필수값."""
    args = build_server_args(**_base_kwargs(lora_path="D:/m/x.lora.gguf"))
    idx = args.index("--lora-scaled")
    assert args[idx + 1] == "D:/m/x.lora.gguf"
    assert args[idx + 2] == "8.0"


def test_lora_omitted_when_empty():
    args = build_server_args(**_base_kwargs())
    assert "--lora-scaled" not in args


# ──────────────────────────────────────────────────────────────────────────────
# resolve_model_files — mmproj(필수)/LoRA(선택) 확정·검증
# ──────────────────────────────────────────────────────────────────────────────

def _touch(path):
    path.write_bytes(b"x")
    return str(path)


def test_resolve_uses_explicit_mmproj(tmp_path):
    mmproj = _touch(tmp_path / "custom-mmproj.gguf")
    got_mmproj, got_lora = resolve_model_files(str(tmp_path), mmproj, "", stock_mode=False)
    assert got_mmproj == mmproj
    assert got_lora == ""


def test_resolve_autodiscovers_mmproj_from_model_dir(tmp_path):
    """UI 미지정 시 모델 폴더에서 *mmproj*.gguf를 자동 탐색한다 (구 server.py 동작 이관)."""
    auto = _touch(tmp_path / "model-mmproj-f16.gguf")
    got_mmproj, _ = resolve_model_files(str(tmp_path), "", "", stock_mode=False)
    assert got_mmproj == auto


def test_resolve_raises_when_mmproj_unresolved(tmp_path):
    """mmproj는 필수: 자동 탐색까지 실패하면 기동 전에 막아야 한다."""
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), "", "", stock_mode=False)


def test_resolve_raises_when_explicit_mmproj_missing(tmp_path):
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), str(tmp_path / "no-such.gguf"), "", stock_mode=False)


def test_resolve_stock_mode_drops_lora(tmp_path):
    """순정모드면 저장된 LoRA 경로를 무시하고 베이스만 구동한다."""
    _touch(tmp_path / "mmproj.gguf")
    lora = _touch(tmp_path / "x.lora.gguf")
    _, got_lora = resolve_model_files(str(tmp_path), "", lora, stock_mode=True)
    assert got_lora == ""


def test_resolve_raises_when_lora_missing(tmp_path):
    """LoRA가 지정됐는데 파일이 없으면 에러 (조용한 무시 금지)."""
    _touch(tmp_path / "mmproj.gguf")
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), "", str(tmp_path / "no-such.lora.gguf"), stock_mode=False)


def test_resolve_passes_existing_lora(tmp_path):
    _touch(tmp_path / "mmproj.gguf")
    lora = _touch(tmp_path / "x.lora.gguf")
    _, got_lora = resolve_model_files(str(tmp_path), "", lora, stock_mode=False)
    assert got_lora == lora
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_server_args.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.LlamaCpp.server_args'`

- [ ] **Step 3: 최소 구현 작성**

`Core/LlamaCpp/server_args.py` 전체 내용:

```python
"""llama-server 기동 인자 조립과 모델 파일(mmproj/LoRA) 확정·검증 — 순수 함수."""
import os
from typing import Dict, List, Tuple

from Core.LlamaCpp.mmproj import find_mmproj_file


def build_server_args(
    *,
    model_path: str,
    mmproj_path: str,
    host: str,
    port: int,
    n_ctx: int,
    n_gpu_layers: int,
    split_mode: str,
    n_threads: int,
    cache_type: str,
    gen_params: Dict[str, str],
    tensor_split: str = "",
    lora_path: str = "",
    lora_scale: float = 8.0,
) -> List[str]:
    """llama-server CLI 인자 리스트를 조립한다.

    lora_scale=8.0은 rslora(r=64, alpha=64) 학습의 유효 스케일(alpha/√r) 재현 필수값.
    """
    args = [
        "-m", model_path,
        "--mmproj", mmproj_path,
        "--host", host,
        "--port", str(port),
        "-c", str(n_ctx),
        "-ngl", str(n_gpu_layers),
        "--split-mode", split_mode,
        "-t", str(n_threads),
        "--cache-type-k", cache_type,
        "--cache-type-v", cache_type,
        "--temp", str(gen_params["temperature"]),
        "--top-k", str(gen_params["top_k"]),
        "--top-p", str(gen_params["top_p"]),
        "--min-p", str(gen_params["min_p"]),
        "--repeat-penalty", str(gen_params["repetition_penalty"]),
        "--presence-penalty", str(gen_params["presence_penalty"]),
        "--frequency-penalty", str(gen_params["frequency_penalty"]),
        "--jinja",      # 모델 채팅 템플릿 + chat_template_kwargs(think 제어) 지원에 필수
        "--no-webui",   # 내장 웹 UI 비활성화 (API 전용)
    ]
    if cache_type != "f16":
        # KV 캐시 양자화(V 캐시)는 Flash Attention이 켜져 있어야 동작한다
        args.extend(["-fa", "on"])
    if tensor_split:
        args.extend(["-ts", tensor_split])
    if lora_path:
        args.extend(["--lora-scaled", lora_path, str(lora_scale)])
    return args


def resolve_model_files(
    model_dir: str, mmproj_override: str, lora_path: str, stock_mode: bool
) -> Tuple[str, str]:
    """mmproj(필수)와 LoRA(선택) 경로를 기동 전에 확정·검증한다.

    - mmproj: UI 지정값 우선, 없으면 모델 폴더에서 자동 탐색. 최종 미확보면 ValueError.
    - LoRA: 순정모드면 무시(빈 문자열). 지정됐는데 파일이 없으면 ValueError.

    Returns:
        (mmproj_path, lora_path) — lora_path는 미사용 시 빈 문자열.
    """
    mmproj = str(mmproj_override or "").strip() or (find_mmproj_file(model_dir) or "")
    if not mmproj or not os.path.isfile(mmproj):
        raise ValueError(
            f"mmproj GGUF를 찾을 수 없습니다 (필수): "
            f"{mmproj or model_dir} — 모델 폴더에 mmproj GGUF를 두거나 경로를 지정하세요."
        )
    if stock_mode:
        return mmproj, ""
    lora = str(lora_path or "").strip()
    if lora and not os.path.isfile(lora):
        raise ValueError(f"LoRA 파일이 존재하지 않습니다: {lora}")
    return mmproj, lora
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_server_args.py -v`
Expected: 13 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/server_args.py tests/test_server_args.py
git commit -m "feat: llama-server 인자 조립 + mmproj/LoRA 기동 전 검증 순수 함수"
```

---

### Task 3: `Core/llm_handler.py` OpenAI 표준 계약 전환

전송 계층만 교체한다: multipart 폼(`request_json` + 파일 첨부) → JSON POST. 이미지는 base64 data URI로 메시지에 인라인, think 제어는 `chat_template_kwargs`, 관찰 모드 JSON 강제는 `json_schema`, 상태 체크는 GET `/health`. 메시지 빌더(`_build_*`)와 시그니처는 유지한다.

**Files:**
- Modify: `Core/llm_handler.py`
- Test: `tests/test_llm_handler.py` (기존 계약 의존 테스트 갱신 + 신규 추가)

- [ ] **Step 1: 기존 테스트를 새 계약으로 갱신하고 신규 테스트 추가**

`tests/test_llm_handler.py`에서 아래 3개 테스트를 **교체**한다 (fake_call 시그니처가 `data["request_json"]` → payload dict로 바뀜).

`test_run_summary_request_uses_no_think_and_low_temperature` (114-133행)를 다음으로 교체:

```python
def test_run_summary_request_uses_no_think_and_low_temperature(monkeypatch):
    """요약 요청은 think 끔(chat_template_kwargs) + 낮은 temperature + 토큰 상한으로 나가야 한다."""
    captured = {}

    def fake_call(payload):
        captured.update(payload)
        return {"choices": [{"message": {"content": "- 요약 결과"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    result = llm_handler.run_summary_request(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}], 600
    )

    assert result == "- 요약 결과"
    assert captured["chat_template_kwargs"] == {"enable_thinking": False}
    assert captured["temperature"] == 0.2
    assert captured["max_tokens"] == 600
    assert captured["stream"] is False
```

`test_observe_request_includes_response_format_schema` (166-191행)를 다음으로 교체:

```python
def test_observe_request_includes_json_schema(monkeypatch):
    """OBSERVE 모드는 문법 수준 출력 강제를 위해 json_schema를 서버로 보내야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": '{"observation": "x", "speak": false}'}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="관찰해줘",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.OBSERVE,
        emotion="",
        image_paths=None,
    )

    schema = captured["req"]["json_schema"]
    assert schema["required"] == ["observation", "speak"]
    assert set(schema["properties"].keys()) == {"observation", "speak", "utterance"}
    assert out == '{"observation": "x", "speak": false}'
```

`test_chat_request_does_not_include_response_format` (194-222행)를 다음으로 교체:

```python
def test_chat_request_does_not_include_json_schema(monkeypatch):
    """일반 채팅은 자유 텍스트여야 하므로 json_schema가 없어야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)
    monkeypatch.setattr(
        llm_handler.intent_router, "classify",
        lambda text: {"label": "chat", "confidence": 1.0, "rule": "model"},
    )
    monkeypatch.setattr(
        llm_handler, "preprocess_webrag",
        lambda **kwargs: {"best_text": ""},
    )

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="안녕",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
    )

    assert "json_schema" not in captured["req"]
    assert captured["req"]["chat_template_kwargs"] == {"enable_thinking": False}
```

그리고 파일 끝에 신규 테스트 4개를 **추가**:

```python
# ──────────────────────────────────────────────────────────────────────────────
# OpenAI 표준 계약 (프리빌드 llama-server 전환)
# ──────────────────────────────────────────────────────────────────────────────

def test_images_inlined_as_base64_data_uri(monkeypatch, tmp_path):
    """이미지는 multipart 첨부가 아니라, 마지막 user 메시지 content parts에
    base64 data URI(image_url)로 인라인되어야 한다 (llama-server 멀티모달 계약)."""
    import base64
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    img = tmp_path / "shot.jpg"
    img.write_bytes(b"fake-jpeg-bytes")

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "이미지 봤어요"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="이 사진 뭐야?",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
        image_paths=[str(img)],
    )

    last_user = captured["req"]["messages"][-1]
    assert last_user["role"] == "user"
    parts = last_user["content"]
    assert isinstance(parts, list)
    expected_b64 = base64.b64encode(b"fake-jpeg-bytes").decode("utf-8")
    assert parts[0]["type"] == "image_url"
    assert parts[0]["image_url"]["url"] == f"data:image/jpeg;base64,{expected_b64}"
    assert parts[-1]["type"] == "text"
    assert "이 사진 뭐야?" in parts[-1]["text"]


def test_missing_image_file_is_skipped_and_content_stays_text(monkeypatch):
    """이미지 경로가 전부 무효면 메시지는 문자열 content 그대로여야 한다."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    captured = {}

    def fake_call(payload):
        captured["req"] = payload
        return {"choices": [{"message": {"content": "응답"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    llm_handler.generate_llm_response(
        user_input="안녕",
        recent_conversation=[],
        inputType=llm_handler.InputTypeValue.CHAT,
        emotion="",
        image_paths=["Z:/no/such/file.jpg"],
    )

    assert isinstance(captured["req"]["messages"][-1]["content"], str)


def test_response_with_separate_reasoning_content(monkeypatch):
    """--jinja 환경에서 reasoning이 message.reasoning_content로 분리되어 와도
    content만 취해야 한다 (사고 내용이 사용자에게 노출되면 안 됨)."""
    _set_persona(monkeypatch)
    monkeypatch.setattr(llm_handler, "GLOBAL_TOKENIZER", None)

    def fake_call(payload):
        return {"choices": [{
            "message": {
                "content": "최종 답변이에요.",
                "reasoning_content": "사용자가 인사를 했으니...",
            },
            "finish_reason": "stop",
        }]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)

    out = llm_handler.generate_llm_response(
        user_input="안녕", recent_conversation=[],
        inputType=llm_handler.InputTypeValue.NOTIFICATION, emotion="",
    )
    assert out == "최종 답변이에요."


def test_check_llm_backend_status_uses_health_endpoint(monkeypatch):
    """상태 체크는 1토큰 생성 핑이 아니라 GET /health로 한다.
    llama-server는 로딩 중 503을 반환하므로 ok/loading/down을 구분할 수 있다."""
    class _FakeResp:
        def __init__(self, code):
            self.status_code = code

    monkeypatch.setattr(llm_handler.requests, "get", lambda url, timeout: _FakeResp(200))
    assert llm_handler.check_llm_backend_status()["status"] == "ok"

    monkeypatch.setattr(llm_handler.requests, "get", lambda url, timeout: _FakeResp(503))
    assert llm_handler.check_llm_backend_status()["status"] == "loading"

    def raise_conn(url, timeout):
        raise llm_handler.requests.exceptions.ConnectionError("refused")

    monkeypatch.setattr(llm_handler.requests, "get", raise_conn)
    assert llm_handler.check_llm_backend_status()["status"] == "down"
```

- [ ] **Step 2: 갱신·신규 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_llm_handler.py -v`
Expected: 교체한 3개 + 신규 4개 FAIL (기존 multipart 계약이 아직 남아있으므로), 나머지는 PASS

- [ ] **Step 3: `Core/llm_handler.py` 수정**

3-1. 임포트 정리 — 파일 상단(1-20행)에서 `json`, `ExitStack` 임포트를 제거하고 `base64`를 추가:

```python
# Core/llm_handler.py
import os
import time
import base64
import threading
import requests
import re
from datetime import datetime
from typing import List, Optional
from enum import IntEnum
import pytz
```

(이하 `from Core.rag_search ...`부터는 기존 그대로)

3-2. `_call_llama_server`(56-61행)를 JSON POST로 교체:

```python
def _call_llama_server(payload: dict) -> dict:
    url = LLAMA_SERVER_URL.rstrip("/") + "/v1/chat/completions"
    timeout = getattr(server_config.LLM, "TIMEOUT", 120)
    resp = requests.post(url, json=payload, timeout=timeout)
    resp.raise_for_status()
    return resp.json()
```

3-3. `check_llm_backend_status`(64-75행)를 `/health` 기반으로 교체:

```python
def check_llm_backend_status() -> dict:
    """llama-server의 /health를 조회한다. 200=ok, 503=loading(모델 로딩 중), 연결 실패=down."""
    url = LLAMA_SERVER_URL.rstrip("/") + "/health"
    start = time.time()
    try:
        resp = requests.get(url, timeout=5)
        latency_ms = int((time.time() - start) * 1000)
        if resp.status_code == 200:
            return {"status": "ok", "latency_ms": latency_ms}
        if resp.status_code == 503:
            return {"status": "loading", "latency_ms": latency_ms}
        return {"status": "error", "detail": f"HTTP {resp.status_code}", "latency_ms": latency_ms}
    except Exception as e:
        return {"status": "down", "detail": str(e)}
```

3-4. `OBSERVE_RESPONSE_FORMAT`(171-183행)을 스키마 본체만 남기고 이름 변경:

```python
# 관찰 모드 구조화 출력 스키마: llama-server의 json_schema 파라미터로 전달되어
# grammar 변환을 거쳐 출력이 문법 수준에서 강제된다.
OBSERVE_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "observation": {"type": "string"},
        "speak": {"type": "boolean"},
        "utterance": {"type": "string"},
    },
    "required": ["observation", "speak"],
    "additionalProperties": False,
}
```

3-5. `_execute_llm_request`(260-336행)를 다음으로 교체 (이미지 인라인 헬퍼 2개 포함):

```python
def _encode_image_part(path: str) -> dict:
    """이미지 파일을 OpenAI content part(base64 data URI)로 변환한다."""
    with open(path, "rb") as f:
        b64 = base64.b64encode(f.read()).decode("utf-8")
    return {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}}


def _attach_images(messages: list, image_paths: List[str]) -> list:
    """마지막 user 메시지의 content를 [이미지 parts..., 텍스트 part]로 바꾼다.

    구 FastAPI 서버가 하던 multipart→content parts 변환을 클라이언트로 이관한 것.
    유효한 이미지가 하나도 없으면 메시지를 그대로 돌려준다(텍스트 전용 요청).
    """
    parts = []
    for path in image_paths:
        if not os.path.exists(path):
            print(f"⚠️ 이미지 파일 없음: {path}")
            continue
        try:
            parts.append(_encode_image_part(path))
            print(f"📷 [이미지 첨부] {path}")
        except Exception as e:
            print(f"⚠️ 이미지 파일 열기 실패 ({path}): {e}")
    if not parts:
        return messages
    for i in range(len(messages) - 1, -1, -1):
        if messages[i]["role"] == "user":
            messages[i] = dict(messages[i])
            messages[i]["content"] = parts + [{"type": "text", "text": messages[i]["content"]}]
            break
    return messages


def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, json_schema: Optional[dict] = None, temperature: Optional[float] = None):
    try:
        base_context = int(getattr(server_config.LLM, "CONTEXT", 4096))
    except (ValueError, TypeError):
        base_context = 4096

    aligned_context = ((base_context + 255) // 256) * 256
    MIN_RESPONSE_TOKENS = 256

    # 토큰 계산은 이미지 인라인 전(문자열 content 상태)에 수행한다
    if GLOBAL_TOKENIZER:
        prompt_text = " ".join([m["content"] for m in messages])
        prompt_tokens = len(GLOBAL_TOKENIZER.encode(prompt_text))
        available_space = aligned_context - prompt_tokens

        if image_paths:
            ideal_image_margin = len(image_paths) * 2048
            if available_space - ideal_image_margin < MIN_RESPONSE_TOKENS:
                dynamic_max_tokens = int(available_space * 0.3)
            else:
                dynamic_max_tokens = available_space - ideal_image_margin
        else:
            dynamic_max_tokens = int(available_space * 0.8)

        dynamic_max_tokens = max(dynamic_max_tokens, MIN_RESPONSE_TOKENS)
        print(f"📊 [유연한 토큰 계산] 컨텍스트: {aligned_context} / 입력: {prompt_tokens} / 응답 한도: {dynamic_max_tokens}")
    else:
        dynamic_max_tokens = int(aligned_context * (0.3 if image_paths else 0.7))
        dynamic_max_tokens = max(dynamic_max_tokens, MIN_RESPONSE_TOKENS)
        print(f"📊 [토크나이저 미탑재 폴백] 응답 한도: {dynamic_max_tokens}")

    if image_paths:
        messages = _attach_images(messages, image_paths)

    payload = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_tokens": dynamic_max_tokens,
        "chat_template_kwargs": {"enable_thinking": use_think},
        "stop": ["<end_of_turn>", "<eos>", "<|endoftext|>", "user:", "<turn|>", "<|turn>", "<|/think|>", "<|tool_response>"]
    }

    if json_schema:
        payload["json_schema"] = json_schema

    # temperature 미지정(None) 시에는 키를 넣지 않아 llama-server 기동 기본값을 그대로 쓴다.
    # 관찰 모드는 낮은 온도를 명시적으로 넘겨 화면에 없는 디테일 작화를 억제한다.
    if temperature is not None:
        payload["temperature"] = temperature

    print(f"🚀 LLM 요청 시작 (Model: {LLAMA_SERVER_MODEL} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    try:
        with model_lock:
            response = _call_llama_server(payload)

        choice = response["choices"][0]
        message = choice["message"]
        result = (message.get("content") or "").strip()
        if not result:
            # 이전 대화 모델은 reasoning이 max_tokens를 먼저 소진해 content가 빌 수 있다
            print(f"⚠️ content가 비어 있습니다 (finish_reason={choice.get('finish_reason')}) "
                  f"— reasoning이 응답 토큰을 소진했을 수 있습니다.")
        result = _strip_reasoning_tags(result)
        print(f"🔹 LLM 응답: {result}")
        return result

    except (KeyError, IndexError, TypeError) as e:
        print(f"❌ LLM 응답 파싱 오류: {e}")
        if 'response' in locals(): print(f"Raw Response: {response}")
        raise
```

3-6. `generate_llm_response`의 OBSERVE 분기(342-346행)에서 파라미터명 변경:

```python
    # 🟢 [1] 관찰 모드: 페르소나 단일 호출 + grammar 강제 JSON
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input, recent_conversation)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    json_schema=OBSERVE_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE)
```

3-7. `run_summary_request`(371-385행)를 새 계약으로 교체:

```python
def run_summary_request(messages, max_tokens: int) -> str:
    """롤링 요약 전용 LLM 호출. 페르소나 억제를 위해 think 끔 + 낮은 temperature."""
    payload = {
        "model": LLAMA_SERVER_MODEL,
        "messages": messages,
        "stream": False,
        "max_tokens": int(max_tokens),
        "temperature": 0.2,
        "chat_template_kwargs": {"enable_thinking": False},
        "stop": ["<end_of_turn>", "<eos>", "<|endoftext|>", "user:", "<turn|>", "<|turn>", "<|/think|>", "<|tool_response>"]
    }
    with model_lock:
        response = _call_llama_server(payload)
    return _strip_reasoning_tags(response["choices"][0]["message"]["content"].strip())
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_llm_handler.py -v`
Expected: 전체 PASS (기존 유지 테스트 포함)

- [ ] **Step 5: 커밋**

```bash
git add Core/llm_handler.py tests/test_llm_handler.py
git commit -m "feat: llm_handler를 OpenAI 표준 계약으로 전환 (이미지 base64 인라인, json_schema, /health)"
```

---

### Task 4: `Ui/server_control.py` — llama-server 직접 기동

파이썬 스크립트 대신 프리빌드 바이너리를 직접 기동하고, Vulkan GPU 선택 환경변수를 추가하며, LLM 상태 체크를 `/health` HTTP 기반으로 바꾼다. `collect_model_path_args`는 Task 2의 `resolve_model_files`로 대체되어 삭제한다.

**Files:**
- Modify: `Ui/server_control.py`
- Modify: `tests/test_server_control.py:236-261` (구 `collect_model_path_args` 테스트 4개 삭제)

- [ ] **Step 1: 구 테스트 삭제**

`tests/test_server_control.py`의 236-261행 — `test_collect_model_path_args_stock_mode_excludes_lora`, `test_collect_model_path_args_passes_lora_when_stock_mode_off`, `test_collect_model_path_args_omits_lora_when_unset`, `test_collect_model_path_args_omits_mmproj_when_unset` 4개 함수를 삭제한다. (대체 검증은 Task 2의 `tests/test_server_args.py`가 담당.)

- [ ] **Step 2: 임포트 교체**

`Ui/server_control.py` 21행:

```python
from Core.LlamaCpp import gpu_config
```

을 다음으로 교체:

```python
from Core.LlamaCpp import gpu_config
from Core.LlamaCpp.binaries import resolve_server_binary
from Core.LlamaCpp.server_args import build_server_args, resolve_model_files
```

- [ ] **Step 3: `collect_model_path_args` 함수(72-89행) 삭제**

`resolve_model_files`(Task 2)가 자동 탐색·검증까지 포함해 대체한다.

- [ ] **Step 4: `start()`의 GPU 환경변수(216-217행)에 Vulkan 추가**

```python
        # GPU 설정 적용 (LLM 전용 — TTS는 ONNX 서버가 EP를 자동 선택)
        # Vulkan 백엔드는 CUDA_VISIBLE_DEVICES를 무시하므로 GGML_VK_VISIBLE_DEVICES도 함께 준다.
        if server_config.LLM.GPU_INDEX:
            env_llm.insert("CUDA_VISIBLE_DEVICES", str(server_config.LLM.GPU_INDEX))
            env_llm.insert("GGML_VK_VISIBLE_DEVICES", str(server_config.LLM.GPU_INDEX))
```

- [ ] **Step 5: `start()`의 LLM 서버 실행 섹션(223-286행) 교체**

기존 "3. LLM 서버 실행 (llama-cpp-python)" 블록 전체(`llama_model_path = ...`부터 `self.proc_llm.start(pyexe, llama_args)`까지)를 다음으로 교체:

```python
        # ─────────────────────────────────────────────
        # 3. LLM 서버 실행 (프리빌드 llama.cpp llama-server, Vulkan)
        # ─────────────────────────────────────────────
        try:
            server_bin = resolve_server_binary(os.path.join(project_root, "Core", "LlamaCpp"))
        except Exception as e:
            logger.error(f"llama-server 바이너리 준비 실패: {e}")
            self.view.mark_error_hint(self._status)
            self._set_status("오류 발생")
            return

        stock_mode = bool(getattr(server_config.LLM, "STOCK_MODE", False))
        if stock_mode:
            logger.info("순정모드: LoRA를 제외하고 구동합니다.")
        try:
            mmproj_path, lora_path = resolve_model_files(
                server_config.LLM.LOCATION,
                getattr(server_config.LLM, "MMPROJ_PATH", ""),
                getattr(server_config.LLM, "LORA_PATH", ""),
                stock_mode,
            )
        except ValueError as e:
            logger.error(f"모델 파일 검증 실패: {e}")
            self.view.mark_error_hint(self._status)
            self._set_status("오류 발생")
            return

        llama_model_path = f"{server_config.LLM.LOCATION}/{server_config.LLM.LOCATION_MODEL}"
        context_val = gpu_config.align_context(int(server_config.LLM.CONTEXT) if str(server_config.LLM.CONTEXT).isdigit() else 4096)
        tensor_split_str = gpu_config.select_active_tensor_split(
            str(server_config.LLM.GPU_INDEX), str(server_config.LLM.GPU_SPLIT)
        )
        split_mode = gpu_config.derive_split_mode(bool(server_config.LLM.TENSOR_PARALLEL))
        cache_type = gpu_config.normalize_cache_type(str(server_config.LLM.CACHE_QUANT))
        gpu_layers = int(getattr(server_config.LLM, "GPU_LAYERS", -1))
        n_threads = int(server_config.LLM.CPU_THREADS) if str(server_config.LLM.CPU_THREADS).isdigit() else 1

        llama_args = build_server_args(
            model_path=llama_model_path,
            mmproj_path=mmproj_path,
            host=LLAMA_HOST,
            port=LLAMA_PORT,
            n_ctx=context_val,
            n_gpu_layers=gpu_layers,
            split_mode=split_mode,
            n_threads=n_threads,
            cache_type=cache_type,
            gen_params={
                "temperature": server_config.LLM.TEMPERATURE,
                "top_k": server_config.LLM.TOP_K,
                "top_p": server_config.LLM.TOP_P,
                "min_p": server_config.LLM.MIN_P,
                "repetition_penalty": server_config.LLM.REPETITION_PENALTY,
                "presence_penalty": server_config.LLM.PRESENCE_PENALTY,
                "frequency_penalty": server_config.LLM.FREQUENCY_PENALTY,
            },
            tensor_split=tensor_split_str,
            lora_path=lora_path,
        )

        # 리눅스에서는 .so 로딩용 LD_LIBRARY_PATH가 env에 담겨 온다
        for key, value in server_bin.env.items():
            env_llm.insert(key, value)

        self.proc_llm.setWorkingDirectory(server_bin.bin_dir)
        self.proc_llm.setProcessEnvironment(env_llm)
        logger.info(f"LLM 시작: {server_bin.exe_path} {' '.join(llama_args)}")
        self.view.update_status_llm("booting")
        self.proc_llm.start(server_bin.exe_path, llama_args)
```

주의: `pyexe = self._pick_python_exe()`와 `project_root = self.workdir` 줄(219-220행)은 TTS/Main 서버가 계속 쓰므로 유지한다.

- [ ] **Step 6: LLM 상태 체크를 `/health` 기반으로 교체**

`__init__`의 URL 초기화 부분(140-143행)에 LLM health URL을 추가:

```python
        probe_host = self.host if self.host not in ("0.0.0.0", "::", "") else "127.0.0.1"
        self._url_health = QUrl(f"http://{probe_host}:{self.port}/health")
        self._url_hb = QUrl(f"http://{probe_host}:{self.port}/hb/state")
        self._url_restart = QUrl(f"http://{probe_host}:{self.port}/restart")
        llm_probe_host = LLAMA_HOST if LLAMA_HOST not in ("0.0.0.0", "::", "") else "127.0.0.1"
        self._url_llm_health = QUrl(f"http://{llm_probe_host}:{LLAMA_PORT}/health")
```

`_poll_tick`의 서브 서버 체크(558-560행)에서 LLM 줄만 교체:

```python
        # 서브 서버 체크 (LLM은 /health HTTP, TTS는 소켓 연결)
        self._probe_llm_health_once()
        self._check_sub_server_status(self.proc_tts, TTS_HOST, TTS_PORT, self.view.update_status_tts)
```

`_check_sub_server_status` 메서드(571-576행) 아래에 새 메서드 2개 추가:

```python
    def _probe_llm_health_once(self):
        """llama-server는 모델 로딩 중에도 포트를 열기 때문에 소켓 연결만으로는
        준비 여부를 알 수 없다. /health가 200이면 running, 그 외(503=로딩 중)는 booting."""
        if self.proc_llm.state() == QProcess.NotRunning:
            return
        reply = self.net.get(QNetworkRequest(self._url_llm_health))
        reply.finished.connect(lambda r=reply: self._on_llm_health_done(r))

    def _on_llm_health_done(self, reply):
        code = reply.attribute(QNetworkRequest.HttpStatusCodeAttribute)
        ok = (reply.error() == reply.NoError and code == 200)
        reply.deleteLater()
        if self.proc_llm.state() == QProcess.NotRunning:
            return
        self.view.update_status_llm("running" if ok else "booting")
```

- [ ] **Step 7: 전체 테스트 실행**

Run: `python -m pytest tests/ -v`
Expected: 전체 PASS (test_server_control.py에서 삭제한 4개 제외, test_llamacpp_server.py는 Task 5에서 삭제 예정이므로 이 시점에는 실패할 수 있다 — 해당 파일만 실패라면 정상. `python -m pytest tests/ -v --ignore=tests/test_llamacpp_server.py`로 재확인)

- [ ] **Step 8: 커밋**

```bash
git add Ui/server_control.py tests/test_server_control.py
git commit -m "feat: llama-server 바이너리 직접 기동 + Vulkan GPU 선택 + /health 상태 체크"
```

---

### Task 5: 구 서버 삭제·아카이브 이동·의존성 정리

**Files:**
- Delete: `Core/LlamaCpp/server.py`, `tests/test_llamacpp_server.py`
- Move: `Core/llama-b10173-bin-*.{zip,tar.gz}` → `Core/LlamaCpp/`
- Modify: `.gitignore`, `requirements.txt`, `README.md`

- [ ] **Step 1: 구 FastAPI 서버와 그 테스트 삭제**

```bash
git rm Core/LlamaCpp/server.py tests/test_llamacpp_server.py
```

(git rm이 실패하면 — untracked인 경우 — `rm`으로 지우면 된다.)

- [ ] **Step 2: 아카이브를 Core/LlamaCpp/로 이동**

```bash
mv Core/llama-b10173-bin-win-vulkan-x64.zip Core/LlamaCpp/
mv Core/llama-b10173-bin-ubuntu-vulkan-x64.tar.gz Core/LlamaCpp/
```

- [ ] **Step 3: `.gitignore`에 아카이브·해제 폴더 추가**

`.gitignore` 끝에 추가:

```gitignore
# llama.cpp 프리빌드 아카이브(수백 MB — 직접 다운로드)와 자동 해제된 바이너리
Core/LlamaCpp/llama-*-bin-*
Core/LlamaCpp/bin/
```

- [ ] **Step 4: `requirements.txt`에서 llama-cpp-python 제거**

7행의 주석:

```
#  - llama-cpp-python은 CUDA 빌드로 설치해야 GPU 추론이 동작한다 (프로젝트 CUDA 빌드 가이드 참고).
```

을 다음으로 교체:

```
#  - LLM은 프리빌드 llama.cpp(Vulkan) llama-server 바이너리로 구동된다 (pip 의존성 없음, README 참고).
```

27행의 `llama-cpp-python==0.3.33` 줄을 삭제한다.

- [ ] **Step 5: README에 아카이브 준비 안내 추가**

`README.md`의 설치/준비 관련 섹션 끝에 다음 섹션을 추가 (적절한 위치가 애매하면 문서 끝):

```markdown
## LLM 백엔드 준비 (프리빌드 llama.cpp, Vulkan)

LLM은 llama.cpp 공식 프리빌드 `llama-server`(Vulkan)로 구동됩니다. 인텔/AMD/엔비디아
GPU 모두 지원합니다. 아카이브는 용량 문제로 리포에 포함되지 않으므로 직접 받아야 합니다.

1. https://github.com/ggml-org/llama.cpp/releases 에서 **b10173** 릴리스의 아래 파일을 받습니다.
   - Windows: `llama-b10173-bin-win-vulkan-x64.zip`
   - Ubuntu: `llama-b10173-bin-ubuntu-vulkan-x64.tar.gz`
2. 받은 파일을 압축을 풀지 말고 그대로 `Core/LlamaCpp/` 폴더에 둡니다.
3. 서버 첫 기동 시 현재 OS에 맞는 아카이브가 `Core/LlamaCpp/bin/`에 자동으로 해제됩니다.

다른 빌드 번호를 쓰려면 `Core/LlamaCpp/binaries.py`의 `BUILD` 상수를 함께 바꿔야 합니다.
```

- [ ] **Step 6: 전체 테스트 실행**

Run: `python -m pytest tests/ -v`
Expected: 전체 PASS (test_llamacpp_server.py가 삭제되어 수집되지 않음)

- [ ] **Step 7: 커밋**

```bash
git add .gitignore requirements.txt README.md
git add -A Core/LlamaCpp tests
git commit -m "chore: llama-cpp-python 서버 삭제, 아카이브 gitignore·이동, README 안내"
```

---

### Task 6: 최종 검증

- [ ] **Step 1: 전체 테스트 스위트 실행**

Run: `python -m pytest tests/ -v`
Expected: 전체 PASS. 실패가 있으면 커밋 전에 원인을 고친다.

- [ ] **Step 2: 잔여 참조 검사**

Run: `grep -rn "llama_cpp\|request_json\|collect_model_path_args\|OBSERVE_RESPONSE_FORMAT\|max_response_tokens" --include="*.py" Core Ui tests`
Expected: 매치 없음 (docs 폴더 제외). 나오면 해당 참조를 정리한다.

- [ ] **Step 3: 수동 스모크 체크리스트 안내 (사용자 수행)**

자동화 불가 — 사용자에게 아래 체크리스트를 전달하고 종료한다:

1. UI에서 서버 시작 → 첫 기동 시 `Core/LlamaCpp/bin/win-vulkan-b10173/` 자동 생성 확인
2. LLM 상태가 booting(로딩 중) → running(로드 완료)으로 바뀌는지 확인
3. 텍스트 채팅 1회, 이미지 첨부 채팅 1회, 관찰 모드 1회(JSON 응답)
4. 순정모드 토글 후 재기동(LoRA 미적용 확인), 다시 해제 후 재기동
5. 서버 정지 → llama-server 프로세스가 남지 않는지 작업 관리자에서 확인
6. (가능 시) 우분투 장비에서 1~3 반복

**전체 완료 후:** superpowers:finishing-a-development-branch 스킬로 마무리(병합/PR 결정)한다.
