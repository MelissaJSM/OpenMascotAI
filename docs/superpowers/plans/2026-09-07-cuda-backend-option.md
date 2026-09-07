# llama.cpp CUDA 백엔드 선택 옵션 구현 계획

> 구현 완료 2026-09-07 (feature/cuda-backend). 리뷰로 바뀐 시그니처는 끝의 메모 참고.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Windows에서 llama.cpp CUDA 프리빌드(12.4/13.3)를 Vulkan과 나란히 설치하고, 설정(자동/Vulkan/CUDA)으로 기동 백엔드를 고르며, CUDA + 다중 GPU에서 row 분할(텐서 병렬)을 되살리고, 자동 모드에서 CUDA 기동 실패 시 Vulkan으로 1회 폴백한다.

**Architecture:** `Core/LlamaCpp/backends.py`가 백엔드(자산 정규식·폴더 접두어·동반 아카이브)를 정의하고, 기존 `releases`/`binaries`가 백엔드를 인자로 받아 일반화된다. `Core/LlamaCpp/backend_select.py`의 순수 함수가 설정·GPU 목록·설치 상태로 `BackendDecision`을 내고, supervisor·ASR·컨셉 생성이 그 결정과 `visibility_env`를 공유한다. CUDA 가시성은 `CUDA_VISIBLE_DEVICES=GPU-<uuid>`로 넘겨 선택 순서를 고정한다.

**Tech Stack:** Python 3 (asyncio, ctypes Vulkan 열거, SQLite), pytest, FastAPI 관리 서버, 바닐라 JS 웹 UI.

**스펙:** `docs/superpowers/specs/2026-09-07-cuda-backend-option-design.md`

**작업 규칙**
- 작업 디렉터리는 `OpenMascotAI_Server/`. 테스트는 `venv/Scripts/python.exe -m pytest <경로> -q`.
- 파이썬 패치는 heredoc 대신 Write/Edit 도구로 파일을 직접 고친다(프로젝트 교훈).
- 커밋 메시지 끝에 아래 두 줄을 붙인다.
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_0112F5vKsZQUztCviqy44Lip
  ```
- 커밋은 각 태스크 파일만 `git add`한다(작업 트리에 무관한 미커밋 변경이 있다).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/LlamaCpp/backends.py` (신규) | `Backend` dataclass, `vulkan()`, `cuda(version)`, `VULKAN`, `CUDA_VERSIONS`, 잔재 정규식 |
| `Core/hardware/nvidia_driver.py` (신규) | Vulkan driverVersion 해석, CUDA 버전 판정, `cuda_availability` |
| `Core/hardware/gpu_info.py` | `gpu_uuid`·`gpu_driver_raw` 필드 추가 |
| `Core/LlamaCpp/releases.py` | CUDA 본체·cudart URL 추출, `url_for(system, backend)`, `cudart_url_for(version)` |
| `Core/LlamaCpp/binaries.py` | 백엔드 인자, cudart 병합 해제, 백엔드별 구버전 정리, `find_companion_archive` |
| `Core/LlamaCpp/backend_select.py` (신규) | `BackendDecision`, `select_backend`, `decide`, `fallback_to_vulkan`, `visibility_env` |
| `Core/LlamaCpp/gpu_config.py` | `normalize_backend`, `normalize_split_mode`, `effective_split_mode` |
| `Core/LlamaCpp/server_args.py` | `main_gpu` 인자 |
| `Core/runtime/essential_check.py` | CUDA 라벨·잔재 정규식·선택 항목 판정 |
| `Core/manager/registry.py` | `EssentialItem.cuda_version`, `LlamaCppCuda` 항목 |
| `Core/manager/download_jobs.py` | `_receive(response, archive_path)` 일반화, `CudaReleaseJob` |
| `Core/manager/downloads.py` | `_make_cuda_release_job`, `llama_installed_builds`, `gpus` 주입 |
| `Core/manager/startup_checks.py` | GPU 목록 주입, 백엔드별 업데이트 확인 |
| `Core/runtime/server_config.py` | `LLM.BACKEND`, `LLM.SPLIT_MODE` |
| `Core/db/sql_schema.py`, `Core/db/sql_settings.py` | `llm_backend`, `llm_split_mode` 컬럼 |
| `Core/manager/supervisor_launch.py` | 결정·env·분할·폴백 |
| `Core/manager/supervisor.py` | `llm_backend_decision`, `_llm_fallback_pending`, snapshot 확장 |
| `Core/manager/concept_gen.py` | 결정 공유 |
| `Core/runtime/failure_diagnosis.py` | CUDA 진단 규칙 |
| `Core/manager/routes/system.py`, `Core/manager/app.py` | 상태 페이로드·`DownloadManager(gpus=...)` |
| `Ui/web/js/tabs/llm.js`, `llm/gpu.js`, `library.js`, `monitoring.js` | 드롭다운·CUDA 행·상태 라벨 |

---

## Task 1: 백엔드 정의 모듈

**Files:**
- Create: `Core/LlamaCpp/backends.py`
- Test: `tests/test_llamacpp_backends.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_backends.py`:

```python
# Core/LlamaCpp/backends.py 커버: 백엔드별 아카이브명·폴더명·정규식·OS 지원.
import pytest

from Core.LlamaCpp import backends
from Core.LlamaCpp.backends import VULKAN, CUDA_VERSIONS, cuda


def test_vulkan_names_match_existing_rules():
    assert VULKAN.name == "vulkan" and VULKAN.label == "Vulkan" and VULKAN.cuda_version == ""
    assert VULKAN.archive_name("b10830", "Windows") == "llama-b10830-bin-win-vulkan-x64.zip"
    assert VULKAN.archive_name("b10830", "Linux") == "llama-b10830-bin-ubuntu-vulkan-x64.tar.gz"
    assert VULKAN.bin_dir_name("b10830", "Windows") == "win-vulkan-b10830"
    assert VULKAN.bin_dir_name("b10830", "Linux") == "ubuntu-vulkan-b10830"
    assert VULKAN.supported("Windows") and VULKAN.supported("Linux")
    assert not VULKAN.supported("Darwin")
    assert VULKAN.companion_re is None and VULKAN.companion_marker_glob == ""


@pytest.mark.parametrize("version", CUDA_VERSIONS)
def test_cuda_names_include_version(version):
    b = cuda(version)
    assert b.name == "cuda" and b.label == f"CUDA {version}" and b.cuda_version == version
    assert b.archive_name("b10830", "Windows") == f"llama-b10830-bin-win-cuda-{version}-x64.zip"
    assert b.bin_dir_name("b10830", "Windows") == f"win-cuda-{version}-b10830"
    assert b.supported("Windows") and not b.supported("Linux")
    assert b.companion_re.match(f"cudart-llama-bin-win-cuda-{version}-x64.zip")
    assert b.companion_marker_glob == "cudart64_*.dll"


def test_cuda_rejects_unknown_version():
    with pytest.raises(ValueError):
        cuda("11.8")


def test_archive_regex_extracts_build_and_is_anchored():
    m = VULKAN.archive_res["Windows"].match("llama-b10830-bin-win-vulkan-x64.zip")
    assert m and m.group(1) == "b10830"
    assert VULKAN.archive_res["Windows"].match("llama-b10830-bin-win-vulkan-x64.zip\n") is None
    m = cuda("13.3").archive_res["Windows"].match("llama-b10830-bin-win-cuda-13.3-x64.zip")
    assert m and m.group(1) == "b10830"
    # 12.4 백엔드는 13.3 아카이브를 잡지 않는다 (버전 분리)
    assert cuda("12.4").archive_res["Windows"].match("llama-b10830-bin-win-cuda-13.3-x64.zip") is None


def test_bin_dir_regex_separates_backends():
    assert VULKAN.bin_dir_res["Windows"].match("win-vulkan-b10830").group(1) == "b10830"
    assert VULKAN.bin_dir_res["Windows"].match("win-cuda-13.3-b10830") is None
    assert cuda("13.3").bin_dir_res["Windows"].match("win-cuda-13.3-b10830").group(1) == "b10830"
    assert cuda("13.3").bin_dir_res["Windows"].match("win-cuda-12.4-b10830") is None


def test_any_regexes_cover_residue_of_own_backend_only():
    assert VULKAN.any_archive_re.match("llama-b1-bin-win-vulkan-x64.zip.part")
    assert VULKAN.any_archive_re.match("llama-b1-bin-ubuntu-vulkan-x64.tar.gz")
    assert VULKAN.any_archive_re.match("llama-b1-bin-win-cuda-12.4-x64.zip") is None
    assert VULKAN.any_bin_dir_re.match("win-vulkan-b1.tmp")
    assert VULKAN.any_bin_dir_re.match("win-cuda-12.4-b1") is None
    c = cuda("12.4")
    assert c.any_archive_re.match("llama-b1-bin-win-cuda-12.4-x64.zip.part")
    assert c.any_archive_re.match("cudart-llama-bin-win-cuda-12.4-x64.zip") is None   # cudart는 정리 대상 아님
    assert c.any_bin_dir_re.match("win-cuda-12.4-b1.tmp")


def test_part_residue_regex_covers_all_llama_archives():
    for name in ("llama-b1-bin-win-vulkan-x64.zip.part",
                 "llama-b1-bin-ubuntu-vulkan-x64.tar.gz.part",
                 "llama-b1-bin-win-cuda-13.3-x64.zip.part",
                 "cudart-llama-bin-win-cuda-12.4-x64.zip.part"):
        assert backends.LLAMA_PART_RE.match(name), name
    assert backends.LLAMA_PART_RE.match("llama-b1-bin-win-vulkan-x64.zip") is None


def test_from_name_roundtrip():
    assert backends.from_name("vulkan") is VULKAN
    assert backends.from_name("cuda", "12.4").cuda_version == "12.4"
    with pytest.raises(ValueError):
        backends.from_name("rocm")
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_backends.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.LlamaCpp.backends'`

- [ ] **Step 3: 구현**

`Core/LlamaCpp/backends.py`:

```python
"""llama.cpp 프리빌드 백엔드 정의 — Vulkan / CUDA(12.4·13.3).

릴리즈 자산 파일명·해제 폴더 접두어·동반 아카이브(cudart) 규칙을 한 곳에 둔다.
releases.py(자산 URL 추출)·binaries.py(설치 스캔·해제·정리)·essential_check.py
(잔재 탐지)가 전부 이 정의를 쓴다. Ubuntu에는 CUDA 프리빌드가 없으므로
cuda(...)는 Linux를 지원하지 않는다(supported("Linux") == False).
"""
import re
from dataclasses import dataclass
from typing import Dict, Optional, Pattern

# llama.cpp 릴리즈가 배포하는 Windows CUDA 빌드 버전 (2026-09-07 b10830 기준).
# 순서 = 낮은 버전 → 높은 버전. 설치 탐색은 reversed()로 높은 버전부터 본다.
CUDA_VERSIONS = ("12.4", "13.3")

# 받다 만 llama.cpp 아카이브(.part) 잔재 — 백엔드·OS 무관 (essential_check가 쓴다)
LLAMA_PART_RE = re.compile(
    r"^(?:llama-b\d+-bin-(?:win-vulkan|ubuntu-vulkan|win-cuda-\d+\.\d+)-x64\.(?:zip|tar\.gz)"
    r"|cudart-llama-bin-win-cuda-\d+\.\d+-x64\.zip)\.part\Z")


@dataclass(frozen=True)
class Backend:
    name: str                              # "vulkan" | "cuda"
    label: str                             # "Vulkan" | "CUDA 12.4" | "CUDA 13.3"
    cuda_version: str                      # "" | "12.4" | "13.3"
    archive_res: Dict[str, Pattern]        # OS → 아카이브 파일명 정규식 (group 1 = 빌드 태그)
    archive_templates: Dict[str, str]      # OS → 파일명 템플릿 ("{build}" 치환)
    bin_dir_res: Dict[str, Pattern]        # OS → 해제 폴더명 정규식 (group 1 = 빌드 태그)
    dir_prefixes: Dict[str, str]           # OS → 해제 폴더 접두어
    any_archive_re: Pattern                # 이 백엔드의 모든 OS 아카이브(+.part) — 정리용
    any_bin_dir_re: Pattern                # 이 백엔드의 모든 OS 해제 폴더(+.tmp) — 정리용
    companion_re: Optional[Pattern]        # 동반 아카이브(cudart) 파일명 정규식, 없으면 None
    companion_marker_glob: str             # 설치 완료 판정에 추가로 필요한 파일 glob ("" = 없음)

    def supported(self, system: str) -> bool:
        return system in self.archive_res

    def archive_name(self, build: str, system: str) -> str:
        return self.archive_templates[system].format(build=build)

    def bin_dir_name(self, build: str, system: str) -> str:
        return f"{self.dir_prefixes[system]}-{build}"


def vulkan() -> Backend:
    return Backend(
        name="vulkan", label="Vulkan", cuda_version="",
        archive_res={
            "Windows": re.compile(r"^llama-(b\d+)-bin-win-vulkan-x64\.zip\Z"),
            "Linux": re.compile(r"^llama-(b\d+)-bin-ubuntu-vulkan-x64\.tar\.gz\Z"),
        },
        archive_templates={
            "Windows": "llama-{build}-bin-win-vulkan-x64.zip",
            "Linux": "llama-{build}-bin-ubuntu-vulkan-x64.tar.gz",
        },
        bin_dir_res={
            "Windows": re.compile(r"^win-vulkan-(b\d+)\Z"),
            "Linux": re.compile(r"^ubuntu-vulkan-(b\d+)\Z"),
        },
        dir_prefixes={"Windows": "win-vulkan", "Linux": "ubuntu-vulkan"},
        any_archive_re=re.compile(
            r"^llama-(b\d+)-bin-(?:win|ubuntu)-vulkan-x64\.(?:zip|tar\.gz)(?:\.part)?\Z"),
        any_bin_dir_re=re.compile(r"^(?:win|ubuntu)-vulkan-(b\d+)(?:\.tmp)?\Z"),
        companion_re=None, companion_marker_glob="",
    )


def cuda(version: str) -> Backend:
    if version not in CUDA_VERSIONS:
        raise ValueError(f"지원하지 않는 CUDA 버전: {version!r} (허용: {', '.join(CUDA_VERSIONS)})")
    v = re.escape(version)
    return Backend(
        name="cuda", label=f"CUDA {version}", cuda_version=version,
        archive_res={"Windows": re.compile(rf"^llama-(b\d+)-bin-win-cuda-{v}-x64\.zip\Z")},
        archive_templates={"Windows": f"llama-{{build}}-bin-win-cuda-{version}-x64.zip"},
        bin_dir_res={"Windows": re.compile(rf"^win-cuda-{v}-(b\d+)\Z")},
        dir_prefixes={"Windows": f"win-cuda-{version}"},
        any_archive_re=re.compile(rf"^llama-(b\d+)-bin-win-cuda-{v}-x64\.zip(?:\.part)?\Z"),
        any_bin_dir_re=re.compile(rf"^win-cuda-{v}-(b\d+)(?:\.tmp)?\Z"),
        companion_re=re.compile(rf"^cudart-llama-bin-win-cuda-{v}-x64\.zip\Z"),
        companion_marker_glob="cudart64_*.dll",
    )


VULKAN = vulkan()


def from_name(name: str, cuda_version: str = "") -> Backend:
    """설정 문자열 → Backend. "vulkan"은 싱글턴, "cuda"는 버전 필수."""
    if name == "vulkan":
        return VULKAN
    if name == "cuda":
        return cuda(cuda_version)
    raise ValueError(f"알 수 없는 백엔드: {name!r}")
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_backends.py -q`
Expected: PASS (8 tests)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/LlamaCpp/backends.py OpenMascotAI_Server/tests/test_llamacpp_backends.py
git commit -m "feat(server): llama.cpp 백엔드 정의 모듈 — Vulkan/CUDA 12.4·13.3 자산·폴더·동반 아카이브 규칙"
```

---

## Task 2: NVIDIA 드라이버 판정 + gpu_info UUID·드라이버 노출

**Files:**
- Create: `Core/hardware/nvidia_driver.py`
- Modify: `Core/hardware/gpu_info.py` (`_query_device` 반환 dict, `_build_info`)
- Test: `tests/hardware/test_nvidia_driver.py`, `tests/hardware/test_vram_info.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/hardware/test_nvidia_driver.py`:

```python
# Core/hardware/nvidia_driver.py 커버: Vulkan driverVersion 비트 해석, CUDA 버전 경계, 가용성 사유.
import pytest

from Core.hardware import nvidia_driver as nd


def _raw(major, minor=0, patch=0):
    """NVIDIA Vulkan driverVersion 인코딩: major 10비트 << 22 | minor 8비트 << 14 | patch 8비트 << 6."""
    return (major << 22) | (minor << 14) | (patch << 6)


def test_decode_nvidia_driver_extracts_major_minor():
    assert nd.decode_nvidia_driver(_raw(580, 88)) == (580, 88)
    assert nd.decode_nvidia_driver(_raw(566, 36, 3)) == (566, 36)


@pytest.mark.parametrize("major,expected", [
    (527, None), (528, "12.4"), (579, "12.4"), (580, "13.3"), (600, "13.3"),
])
def test_pick_cuda_version_boundaries(major, expected):
    assert nd.pick_cuda_version(major) == expected


def _gpu(vendor, major, name="GPU"):
    return {"gpu_id": 0, "gpu_name": name, "gpu_vendor_id": vendor, "gpu_driver_raw": _raw(major)}


def test_availability_without_nvidia():
    a = nd.cuda_availability([_gpu(0x1002, 999, "Radeon")])
    assert a.version is None and a.reason == "NVIDIA GPU 없음"


def test_availability_with_old_driver_reports_required_version():
    a = nd.cuda_availability([_gpu(nd.NVIDIA_VENDOR_ID, 500)])
    assert a.version is None
    assert a.reason == "NVIDIA 드라이버 528 이상 필요 (현재 500)"
    assert a.driver_major == 500


def test_availability_uses_lowest_nvidia_driver():
    gpus = [_gpu(nd.NVIDIA_VENDOR_ID, 590), _gpu(nd.NVIDIA_VENDOR_ID, 560), _gpu(0x8086, 1)]
    a = nd.cuda_availability(gpus)
    assert a.version == "12.4" and a.reason == "" and a.driver_major == 560


def test_availability_empty_list():
    assert nd.cuda_availability([]).reason == "NVIDIA GPU 없음"


def test_is_nvidia_helper():
    assert nd.is_nvidia({"gpu_vendor_id": nd.NVIDIA_VENDOR_ID})
    assert not nd.is_nvidia({"gpu_vendor_id": 0x1002})
    assert not nd.is_nvidia({})
```

`tests/hardware/test_vram_info.py`에 추가(파일 끝):

```python
def test_build_info_exposes_uuid_and_driver_raw():
    """CUDA 가시성(GPU-<uuid>)·드라이버 판정 재료 — Vulkan deviceUUID와 driverVersion을 그대로 내보낸다."""
    import Core.hardware.gpu_info as gi
    raw = {"name": "RTX", "device_type": 2, "heaps": [(8 << 30, True)],
           "uuid": bytes(range(16)), "luid": None, "pci": None,
           "vendor_id": 0x10DE, "device_id": 0x2684, "driver_version": (580 << 22) | (88 << 14)}
    info = gi._build_info(0, raw)
    assert info["gpu_uuid"] == "00010203-0405-0607-0809-0a0b0c0d0e0f"
    assert info["gpu_driver_raw"] == (580 << 22) | (88 << 14)


def test_build_info_uuid_none_when_absent():
    import Core.hardware.gpu_info as gi
    raw = {"name": "X", "device_type": 2, "heaps": [(1 << 30, True)],
           "uuid": None, "luid": None, "pci": None, "vendor_id": 0, "device_id": 0}
    info = gi._build_info(0, raw)
    assert info["gpu_uuid"] is None and info["gpu_driver_raw"] == 0
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/hardware/test_nvidia_driver.py tests/hardware/test_vram_info.py -q`
Expected: FAIL — `nvidia_driver` 모듈 없음, `gpu_uuid` KeyError

- [ ] **Step 3: 구현**

`Core/hardware/nvidia_driver.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/nvidia_driver.py
# NVIDIA 드라이버 버전 해석과 CUDA 프리빌드 버전 판정 (순수 함수).
# Vulkan VkPhysicalDeviceProperties.driverVersion은 벤더별 인코딩이다 — NVIDIA는
# 상위 10비트 major, 다음 8비트 minor, 다음 8비트 patch (예: 580.88 → 580<<22 | 88<<14).
# 판정 기준(스펙 2026-09-07 §3-3): 580 이상 CUDA 13.3, 528 이상 CUDA 12.4, 미만 불가.
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from typing import Optional, Tuple

NVIDIA_VENDOR_ID = 0x10DE
CUDA_13_MIN_DRIVER = 580
CUDA_12_MIN_DRIVER = 528


def decode_nvidia_driver(raw: int) -> Tuple[int, int]:
    """(major, minor). raw는 Vulkan driverVersion 원시값."""
    return (raw >> 22) & 0x3FF, (raw >> 14) & 0xFF


def pick_cuda_version(major: int) -> Optional[str]:
    if major >= CUDA_13_MIN_DRIVER:
        return "13.3"
    if major >= CUDA_12_MIN_DRIVER:
        return "12.4"
    return None


def is_nvidia(gpu: dict) -> bool:
    return int(gpu.get("gpu_vendor_id") or 0) == NVIDIA_VENDOR_ID


@dataclass(frozen=True)
class CudaAvailability:
    version: Optional[str]   # "12.4" | "13.3" | None(불가)
    reason: str              # 불가 사유 (가능하면 빈 문자열)
    driver_major: int = 0    # 판정에 쓴 드라이버 major (NVIDIA 없으면 0)


def cuda_availability(gpus) -> CudaAvailability:
    """gpu_info dict 목록으로 이 PC에 받을 CUDA 버전을 정한다.

    NVIDIA가 여러 장이면 가장 낮은 드라이버 major 기준(보통 동일)."""
    nvidia = [g for g in (gpus or []) if is_nvidia(g)]
    if not nvidia:
        return CudaAvailability(None, "NVIDIA GPU 없음")
    major = min(decode_nvidia_driver(int(g.get("gpu_driver_raw") or 0))[0] for g in nvidia)
    version = pick_cuda_version(major)
    if version is None:
        return CudaAvailability(
            None, f"NVIDIA 드라이버 {CUDA_12_MIN_DRIVER} 이상 필요 (현재 {major})", major)
    return CudaAvailability(version, "", major)
```

`Core/hardware/gpu_info.py` 수정:

1. `_query_device`의 반환 dict에 `"driver_version": int(props.driverVersion)` 추가 (docstring의 반환 설명도 갱신):

```python
    return {"name": props.deviceName.decode("utf-8", errors="replace"),
            "device_type": int(props.deviceType), "heaps": heaps,
            "uuid": uuid, "luid": luid, "pci": pci,
            "vendor_id": int(props.vendorID), "device_id": int(props.deviceID),
            "driver_version": int(props.driverVersion)}
```

2. 파일 상단 import에 `import uuid as _uuid` 추가하고, `_build_info`의 반환 dict에 두 필드 추가:

```python
    luid = raw.get("luid")
    dev_uuid = raw.get("uuid")
    return {
        "gpu_id": index,
        "gpu_name": raw["name"],
        "gpu_used": None,
        "gpu_total": total // 1024 ** 2,
        "gpu_luid": int.from_bytes(luid, "little") if luid else None,
        "gpu_vendor_id": int(raw.get("vendor_id") or 0),
        "gpu_device_id": int(raw.get("device_id") or 0),
        # CUDA 가시성(CUDA_VISIBLE_DEVICES=GPU-<uuid>)·드라이버 판정 재료 (스펙 2026-09-07)
        "gpu_uuid": str(_uuid.UUID(bytes=bytes(dev_uuid))) if dev_uuid else None,
        "gpu_driver_raw": int(raw.get("driver_version") or 0),
    }
```

docstring에 "gpu_uuid는 Vulkan deviceUUID(NVIDIA에서는 CUDA UUID와 동일), gpu_driver_raw는 driverVersion 원시값" 한 줄을 덧붙인다.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/hardware -q`
Expected: PASS (기존 + 신규 전부)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/hardware/nvidia_driver.py OpenMascotAI_Server/Core/hardware/gpu_info.py OpenMascotAI_Server/tests/hardware/test_nvidia_driver.py OpenMascotAI_Server/tests/hardware/test_vram_info.py
git commit -m "feat(server): NVIDIA 드라이버 해석·CUDA 버전 판정 + gpu_info에 gpu_uuid/gpu_driver_raw 노출"
```

---

## Task 3: 릴리즈 조회에 CUDA 본체·cudart URL 추가

**Files:**
- Modify: `Core/LlamaCpp/releases.py`
- Test: `tests/test_llamacpp_releases.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_releases.py`의 `_vulkan_assets(tag)`를 실제 b10830 자산명으로 확장하고 테스트를 추가한다. 기존 3번째 항목(`win-cuda-x64.zip`, 버전 없음)은 그대로 둔다(접두어 변경 내성 검증용):

```python
def _vulkan_assets(tag):
    return [
        {"name": f"llama-{tag}-bin-win-vulkan-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/win.zip"},
        {"name": f"llama-{tag}-bin-ubuntu-vulkan-x64.tar.gz",
         "browser_download_url": f"https://example.com/{tag}/linux.tar.gz"},
        {"name": f"llama-{tag}-bin-win-cuda-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/cuda.zip"},
        {"name": f"llama-{tag}-bin-win-cuda-12.4-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/cuda124.zip"},
        {"name": f"llama-{tag}-bin-win-cuda-13.3-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/cuda133.zip"},
        {"name": "cudart-llama-bin-win-cuda-12.4-x64.zip",
         "browser_download_url": "https://example.com/cudart124.zip"},
        {"name": "cudart-llama-bin-win-cuda-13.3-x64.zip",
         "browser_download_url": "https://example.com/cudart133.zip"},
        {"name": f"llama-{tag}-bin-win-cuda-13.4-arm64.zip",
         "browser_download_url": f"https://example.com/{tag}/arm.zip"},
    ]
```

파일 끝에 추가:

```python
from Core.LlamaCpp.backends import VULKAN, cuda


def test_fetch_parses_cuda_and_cudart_urls(monkeypatch):
    _patch_urlopen(monkeypatch, [_release("b10830")])
    rel = releases.fetch_latest_release()
    assert rel.cuda_urls == {"12.4": "https://example.com/b10830/cuda124.zip",
                             "13.3": "https://example.com/b10830/cuda133.zip"}
    assert rel.cudart_urls == {"12.4": "https://example.com/cudart124.zip",
                               "13.3": "https://example.com/cudart133.zip"}


def test_url_for_backend_selects_cuda_variant():
    rel = releases.LatestRelease(build="b1", win_url="w", linux_url="l",
                                 cuda_urls={"12.4": "c124"}, cudart_urls={"12.4": "r124"})
    assert rel.url_for("Windows") == "w"                       # 기본 = Vulkan (기존 호환)
    assert rel.url_for("Windows", VULKAN) == "w"
    assert rel.url_for("Windows", cuda("12.4")) == "c124"
    assert rel.cudart_url_for("12.4") == "r124"


def test_url_for_cuda_raises_when_missing_or_linux():
    rel = releases.LatestRelease(build="b1", win_url="w", linux_url="l")
    with pytest.raises(RuntimeError, match="CUDA 13.3"):
        rel.url_for("Windows", cuda("13.3"))
    with pytest.raises(RuntimeError, match="Linux"):
        rel.url_for("Linux", cuda("12.4"))
    with pytest.raises(RuntimeError, match="cudart"):
        rel.cudart_url_for("12.4")


def test_fetch_release_without_cuda_still_serves_vulkan(monkeypatch):
    """같은 릴리즈에 CUDA 자산이 없으면 Vulkan은 정상, CUDA url_for만 실패한다."""
    vulkan_only = _vulkan_assets("b2")[:2]
    _patch_urlopen(monkeypatch, [_release("b2", assets=vulkan_only)])
    rel = releases.fetch_latest_release()
    assert rel.url_for("Windows") == "https://example.com/b2/win.zip"
    with pytest.raises(RuntimeError):
        rel.url_for("Windows", cuda("12.4"))
```

`_patch_urlopen(monkeypatch, payload)`·`_release(tag, assets=None)`은 파일 상단에 이미 있는 헬퍼다.

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_releases.py -q`
Expected: FAIL — `cuda_urls` 인자 없음

- [ ] **Step 3: 구현**

`Core/LlamaCpp/releases.py` 수정:

```python
import json
import re
import urllib.request
from dataclasses import dataclass, field
from typing import Dict, Optional, Tuple

from Core.LlamaCpp import backends

RELEASES_API_URL = (
    "https://api.github.com/repos/ggml-org/llama.cpp/releases?per_page=30")

# backends.py의 아카이브 명명 규칙과 같은 접미어 — 함께 갱신할 것
_WIN_ASSET_RE = re.compile(r"bin-win-vulkan-x64\.zip$")
_LINUX_ASSET_RE = re.compile(r"bin-ubuntu-vulkan-x64\.tar\.gz$")
_WIN_CUDA_ASSET_RE = re.compile(r"bin-win-cuda-(\d+\.\d+)-x64\.zip$")
_CUDART_ASSET_RE = re.compile(r"^cudart-llama-bin-win-cuda-(\d+\.\d+)-x64\.zip$")
_BUILD_RE = re.compile(r"^b(\d+)$")


@dataclass(frozen=True)
class LatestRelease:
    build: str      # 릴리즈 태그 (예: "b10245")
    win_url: str    # Windows Vulkan zip 다운로드 URL
    linux_url: str  # Ubuntu Vulkan tar.gz 다운로드 URL
    cuda_urls: Dict[str, str] = field(default_factory=dict)    # {"12.4": url, "13.3": url} Windows CUDA 본체
    cudart_urls: Dict[str, str] = field(default_factory=dict)  # {"12.4": url, "13.3": url} CUDA 런타임 DLL

    def url_for(self, system: str, backend: Optional[backends.Backend] = None) -> str:
        """OS·백엔드별 본체 아카이브 URL. backend 미지정은 Vulkan(기존 호출 호환)."""
        backend = backend or backends.VULKAN
        if backend.name == "cuda":
            if system != "Windows":
                raise RuntimeError(f"{system}에는 CUDA 프리빌드가 없습니다 (Windows 전용)")
            url = self.cuda_urls.get(backend.cuda_version, "")
            if not url:
                raise RuntimeError(f"이번 릴리즈({self.build})에 {backend.label} 자산이 없습니다")
            return url
        if system == "Windows":
            url = self.win_url
        elif system == "Linux":
            url = self.linux_url
        else:
            raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")
        if not url:
            raise RuntimeError(f"이번 릴리즈({self.build})에 {system}용 Vulkan 자산이 없습니다")
        return url

    def cudart_url_for(self, cuda_version: str) -> str:
        url = self.cudart_urls.get(cuda_version, "")
        if not url:
            raise RuntimeError(f"이번 릴리즈({self.build})에 CUDA {cuda_version} cudart 자산이 없습니다")
        return url
```

`_vulkan_urls`를 `_asset_urls`로 바꿔 네 값을 돌려준다:

```python
def _asset_urls(release: dict) -> Tuple[str, str, Dict[str, str], Dict[str, str]]:
    """릴리즈 하나의 자산 목록에서 (Windows Vulkan, Linux Vulkan, CUDA 본체{버전:url}, cudart{버전:url})."""
    win_url = linux_url = ""
    cuda_urls: Dict[str, str] = {}
    cudart_urls: Dict[str, str] = {}
    for asset in release.get("assets") or []:
        name = asset.get("name") or ""
        url = asset.get("browser_download_url") or ""
        if _WIN_ASSET_RE.search(name):
            win_url = url
        elif _LINUX_ASSET_RE.search(name):
            linux_url = url
        elif _CUDART_ASSET_RE.match(name):
            cudart_urls[_CUDART_ASSET_RE.match(name).group(1)] = url
        elif _WIN_CUDA_ASSET_RE.search(name):
            cuda_urls[_WIN_CUDA_ASSET_RE.search(name).group(1)] = url
    return win_url, linux_url, cuda_urls, cudart_urls
```

`fetch_latest_release`의 루프:

```python
    for _, tag, release in candidates:
        win_url, linux_url, cuda_urls, cudart_urls = _asset_urls(release)
        if win_url or linux_url:
            return LatestRelease(build=tag, win_url=win_url, linux_url=linux_url,
                                 cuda_urls=cuda_urls, cudart_urls=cudart_urls)
```

모듈 docstring 첫 줄을 "tag_name(빌드)과 Vulkan·CUDA 아카이브 자산 URL"로 고친다.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_releases.py tests/test_llamacpp_backends.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/LlamaCpp/releases.py OpenMascotAI_Server/tests/test_llamacpp_releases.py
git commit -m "feat(server): 릴리즈 조회에 CUDA 본체·cudart 자산 URL 추가 — url_for(system, backend)"
```

---

## Task 4: binaries 백엔드 매개변수화 + CUDA 병합 설치

**Files:**
- Modify: `Core/LlamaCpp/binaries.py`
- Test: `tests/test_llamacpp_binaries.py`

- [ ] **Step 1: 기존 테스트를 새 시그니처로 이관**

`tests/test_llamacpp_binaries.py` 상단 import에 추가:

```python
from Core.LlamaCpp.backends import VULKAN, cuda
```

Bash로 호출 형태를 일괄 치환한다(OpenMascotAI_Server에서):

```bash
sed -i -E 's/resolve_server_binary\((.*), system="([A-Za-z]+)"\)/resolve_server_binary(\1, system="\2", backend=VULKAN)/; s/install_from_archive\((.*), system="([A-Za-z]+)"\)/install_from_archive(\1, system="\2", backend=VULKAN)/; s/find_installed\((.*), "([A-Za-z]+)"\)/find_installed(\1, "\2", VULKAN)/; s/cleanup_old_builds\((.*), ("[^"]*")\)/cleanup_old_builds(\1, \2, VULKAN)/' tests/test_llamacpp_binaries.py
grep -n "find_installed(\|resolve_server_binary(\|install_from_archive(\|cleanup_old_builds(" tests/test_llamacpp_binaries.py | grep -v "VULKAN"
```

마지막 grep에 남는 줄(여러 줄에 걸친 호출)은 손으로 `backend=VULKAN`/`VULKAN`을 붙인다. `test_archive_and_bin_dir_name_helpers`는 `binaries.archive_name(...)`/`bin_dir_name(...)`을 그대로 쓴다(기본 Vulkan 유지).

- [ ] **Step 2: CUDA 테스트 추가**

`tests/test_llamacpp_binaries.py` 끝에 추가:

```python
# ── CUDA 백엔드 (스펙 2026-09-07 §3-4) ─────────────────────────────────────
CUDA = cuda("13.3")
CUDA_ARCHIVE = "llama-b10173-bin-win-cuda-13.3-x64.zip"
CUDART_ARCHIVE = "cudart-llama-bin-win-cuda-13.3-x64.zip"
CUDA_BIN_DIR = "win-cuda-13.3-b10173"


def _make_fake_cuda_zip(base_dir, build="b10173"):
    archive = os.path.join(base_dir, f"llama-{build}-bin-win-cuda-13.3-x64.zip")
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", "cuda exe")
        zf.writestr("ggml-cuda.dll", "fake dll")
    return archive


def _make_fake_cudart_zip(base_dir):
    archive = os.path.join(base_dir, CUDART_ARCHIVE)
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("cudart64_13.dll", "rt")
        zf.writestr("cublas64_13.dll", "blas")
    return archive


def test_cuda_install_merges_cudart_and_keeps_cudart_archive(tmp_path):
    base = str(tmp_path)
    body = _make_fake_cuda_zip(base)
    rt = _make_fake_cudart_zip(base)

    result = binaries.install_from_archive(base, body, system="Windows",
                                           backend=CUDA, companion_path=rt)

    assert result.exe_path == os.path.join(base, "bin", CUDA_BIN_DIR, "llama-server.exe")
    assert os.path.isfile(os.path.join(result.bin_dir, "cudart64_13.dll"))
    assert os.path.isfile(os.path.join(result.bin_dir, "ggml-cuda.dll"))
    assert result.backend is CUDA
    assert not os.path.exists(body)        # 본체 원본은 정리
    assert os.path.isfile(rt)              # cudart는 다음 빌드에 재사용하므로 보관


def test_cuda_install_without_companion_raises(tmp_path):
    base = str(tmp_path)
    body = _make_fake_cuda_zip(base)
    with pytest.raises(FileNotFoundError, match="cudart"):
        binaries.install_from_archive(base, body, system="Windows", backend=CUDA)
    assert os.path.isfile(body)            # 실패 시 아카이브 보존


def test_cuda_bin_dir_without_cudart_marker_is_not_installed(tmp_path):
    d = tmp_path / "bin" / CUDA_BIN_DIR
    d.mkdir(parents=True)
    (d / "llama-server.exe").write_text("exe")
    assert binaries.find_installed(str(tmp_path), "Windows", CUDA) is None
    (d / "cudart64_13.dll").write_text("rt")
    found = binaries.find_installed(str(tmp_path), "Windows", CUDA)
    assert found is not None and found.build == "b10173" and found.exe_path


def test_vulkan_and_cuda_installs_coexist_and_cleanup_is_per_backend(tmp_path):
    base = str(tmp_path)
    _make_fake_win_zip(base)                                   # vulkan b10173
    binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)
    _make_fake_cuda_zip(base, "b10100")                        # cuda 구버전
    _make_fake_cudart_zip(base)
    binaries.resolve_server_binary(base, system="Windows", backend=CUDA)
    _make_fake_cuda_zip(base, "b10173")                        # cuda 신버전
    binaries.resolve_server_binary(base, system="Windows", backend=CUDA)

    bins = sorted(os.listdir(os.path.join(base, "bin")))
    assert bins == sorted([WIN_BIN_DIR, CUDA_BIN_DIR])         # vulkan 유지, cuda 구버전만 정리
    assert os.path.isfile(os.path.join(base, CUDART_ARCHIVE))  # cudart 보관


def test_resolve_cuda_uses_companion_archive_from_base_dir(tmp_path):
    """수동 배치 폴백: 본체+cudart zip만 두면 기동 시 해제된다."""
    base = str(tmp_path)
    _make_fake_cuda_zip(base)
    _make_fake_cudart_zip(base)
    result = binaries.resolve_server_binary(base, system="Windows", backend=CUDA)
    assert os.path.isfile(os.path.join(result.bin_dir, "cudart64_13.dll"))


def test_resolve_cuda_missing_reports_backend_label(tmp_path):
    with pytest.raises(FileNotFoundError, match="CUDA 13.3"):
        binaries.resolve_server_binary(str(tmp_path), system="Windows", backend=CUDA)


def test_cuda_not_supported_on_linux(tmp_path):
    with pytest.raises(RuntimeError, match="Linux"):
        binaries.find_installed(str(tmp_path), "Linux", CUDA)


def test_find_companion_archive(tmp_path):
    base = str(tmp_path)
    assert binaries.find_companion_archive(base, VULKAN) == ""
    assert binaries.find_companion_archive(base, CUDA) == ""
    rt = _make_fake_cudart_zip(base)
    assert binaries.find_companion_archive(base, CUDA) == rt
```

- [ ] **Step 3: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_binaries.py -q`
Expected: FAIL — `backend` 인자 없음

- [ ] **Step 4: 구현**

`Core/LlamaCpp/binaries.py`를 다음과 같이 고친다.

상단 정규식 블록(`_EXE_NAMES` 제외한 `_ARCHIVE_RES`, `_BIN_DIR_RES`, `_ANY_ARCHIVE_RE`, `_ANY_BIN_DIR_RE`)을 삭제하고 import를 바꾼다:

```python
import glob
...
from Core.LlamaCpp import backends, releases
from Core.LlamaCpp.backends import Backend

_EXE_NAMES = {"Windows": "llama-server.exe", "Linux": "llama-server"}


def _require_supported(backend: Backend, system: str) -> None:
    if system not in _EXE_NAMES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")
    if not backend.supported(system):
        raise RuntimeError(f"{system}에는 {backend.label} 프리빌드가 없습니다")


def archive_name(build: str, system: str, backend: Backend = backends.VULKAN) -> str:
    """빌드 태그로 OS별 아카이브 파일명을 조립한다 (기본 Vulkan — 안내 문구용)."""
    return backend.archive_name(build, system)


def bin_dir_name(build: str, system: str, backend: Backend = backends.VULKAN) -> str:
    return backend.bin_dir_name(build, system)
```

`find_installed`:

```python
def find_installed(base_dir: str, system: str, backend: Backend) -> Optional[InstalledBuild]:
    """base_dir을 스캔해 해당 백엔드의 설치된(아카이브 또는 완전 해제본) 최고 빌드를 찾는다.

    실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다. 동반 마커(cudart DLL)가
    필요한 백엔드는 마커까지 있어야 완전 해제본이다.
    """
    _require_supported(backend, system)

    builds: Dict[str, Dict[str, str]] = {}
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = backend.archive_res[system].match(name)
            if m and os.path.isfile(os.path.join(base_dir, name)):
                builds.setdefault(m.group(1), {})["archive"] = os.path.join(base_dir, name)

    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = backend.bin_dir_res[system].match(name)
            if not m:
                continue
            exe = os.path.join(bin_root, name, _EXE_NAMES[system])
            if os.path.isfile(exe) and _companion_marker_present(os.path.join(bin_root, name), backend):
                builds.setdefault(m.group(1), {})["exe"] = exe

    if not builds:
        return None
    best = max(builds, key=lambda b: releases.build_number(b) or 0)
    return InstalledBuild(build=best, archive_path=builds[best].get("archive", ""),
                          exe_path=builds[best].get("exe", ""))


def _companion_marker_present(bin_dir: str, backend: Backend) -> bool:
    if not backend.companion_marker_glob:
        return True
    return bool(glob.glob(os.path.join(bin_dir, backend.companion_marker_glob)))


def find_companion_archive(base_dir: str, backend: Backend) -> str:
    """동반 아카이브(cudart zip) 경로. 백엔드에 동반 규칙이 없거나 파일이 없으면 ""."""
    if backend.companion_re is None or not os.path.isdir(base_dir):
        return ""
    for name in sorted(os.listdir(base_dir)):
        path = os.path.join(base_dir, name)
        if backend.companion_re.match(name) and os.path.isfile(path):
            return path
    return ""
```

`cleanup_old_builds`:

```python
def cleanup_old_builds(base_dir: str, keep_build: str, backend: Backend) -> None:
    """같은 백엔드의 keep_build 외 빌드 아카이브(.part 포함)와 해제 폴더를 지운다.
    다른 백엔드의 설치본과 동반 아카이브(cudart)는 건드리지 않는다. (나머지 규약은 기존과 동일)"""
    if releases.build_number(keep_build) is None:
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 빌드 태그 형식이 아님: {keep_build!r}")
        return
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = backend.any_archive_re.match(name)
            if m and m.group(1) != keep_build:
                _remove_quietly(os.path.join(base_dir, name))
    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = backend.any_bin_dir_re.match(name)
            if m and (name.endswith(".tmp") or m.group(1) != keep_build):
                _remove_quietly(os.path.join(bin_root, name))
```

`ServerBinary`에 필드 추가:

```python
@dataclass
class ServerBinary:
    exe_path: str
    bin_dir: str
    env: Dict[str, str] = field(default_factory=dict)
    backend: Optional[Backend] = None   # 이 바이너리의 백엔드 (resolve/install이 채운다)
```

`install_from_archive`:

```python
def install_from_archive(base_dir: str, archive_path: str, system: Optional[str] = None,
                         *, backend: Backend, companion_path: str = "") -> ServerBinary:
    """아카이브(+동반 아카이브)를 해제·검증하고, 성공 시 본체 원본 삭제 + 같은 백엔드 구버전 정리.

    companion_path는 CUDA의 cudart zip — 같은 폴더에 덮어 푼다. 보관용이므로 삭제하지 않는다.
    (나머지 규약: 기존 docstring과 동일)
    """
    system = system or platform.system()
    _require_supported(backend, system)
    _require_archive(archive_path)
    if backend.companion_re is not None and not companion_path:
        raise FileNotFoundError(
            f"{backend.label} 런타임 아카이브(cudart)가 없습니다 — "
            f"라이브러리 탭 → 필수 파일에서 llama.cpp ({backend.label})를 다시 다운로드하세요.")
    if companion_path:
        _require_archive(companion_path)

    m = backend.archive_res[system].match(os.path.basename(archive_path))
    if not m:
        raise RuntimeError(
            f"llama.cpp 아카이브 파일명 형식이 아닙니다: {os.path.basename(archive_path)}\n"
            f"(예: {backend.archive_name('b10245', system)} — b10245는 예시 빌드)")
    build = m.group(1)

    bin_dir = os.path.join(base_dir, "bin", backend.bin_dir_name(build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not (os.path.isfile(exe) and _companion_marker_present(bin_dir, backend)):
        try:
            if system == "Windows":
                def _extract_all(tmp_dir: str) -> None:
                    _extract_zip(archive_path, tmp_dir)
                    if companion_path:
                        _extract_zip(companion_path, tmp_dir)
                _atomic_extract(bin_dir, _extract_all)
            else:
                def _extract_and_chmod(tmp_dir: str) -> None:
                    _extract_tar_stripped(archive_path, tmp_dir)
                    _make_executable(tmp_dir)
                _atomic_extract(bin_dir, _extract_and_chmod)
        except (zipfile.BadZipFile, tarfile.TarError, EOFError,
                gzip.BadGzipFile, zlib.error) as e:
            raise RuntimeError(
                f"llama.cpp 아카이브({build}, {backend.label})가 손상된 것 같습니다: {archive_path}\n"
                f"필수 파일 탭에서 다시 다운로드하세요. ({e})"
            ) from e

        if not os.path.isfile(exe):
            raise RuntimeError(
                f"llama.cpp 아카이브({build})에 llama-server가 없습니다: {archive_path}\n"
                f"필수 파일 탭에서 다시 다운로드하세요.")
        if not _companion_marker_present(bin_dir, backend):
            raise RuntimeError(
                f"{backend.label} 런타임 DLL({backend.companion_marker_glob})이 없습니다: {companion_path}\n"
                f"라이브러리 탭에서 llama.cpp ({backend.label})를 다시 다운로드하세요.")

    _remove_quietly(archive_path, action="원본 아카이브 정리")

    newest = find_installed(base_dir, system, backend)
    if newest is None or newest.build == build:
        cleanup_old_builds(base_dir, build, backend)
    else:
        logger.warning(f"[llama.cpp] 구버전 정리 생략 — 설치 빌드({build})보다 "
                       f"높은 빌드({newest.build})가 존재합니다")

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env, backend=backend)
```

`resolve_server_binary`:

```python
def resolve_server_binary(base_dir: str, system: Optional[str] = None,
                          *, backend: Backend) -> ServerBinary:
    """설치된 최고 빌드의 llama-server(해당 백엔드)를 준비한다. 필요 시 아카이브를 해제한다(멱등)."""
    system = system or platform.system()
    _require_supported(backend, system)

    installed = find_installed(base_dir, system, backend)
    if installed is None:
        raise FileNotFoundError(
            f"llama.cpp {backend.label} 프리빌드가 없습니다: {base_dir}\n"
            f"라이브러리 탭 → 필수 파일에서 llama.cpp ({backend.label})을 다운로드하거나, "
            f"https://github.com/ggml-org/llama.cpp/releases 의 "
            f"{backend.archive_name('b10245', system)} 형식(b10245는 예시 빌드) 아카이브를 "
            f"Lib/LlamaCpp/ 에 두세요."
        )

    bin_dir = os.path.join(base_dir, "bin", backend.bin_dir_name(installed.build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not installed.exe_path:
        _require_archive(installed.archive_path)
        return install_from_archive(base_dir, installed.archive_path, system,
                                    backend=backend,
                                    companion_path=find_companion_archive(base_dir, backend))

    if installed.archive_path:
        _remove_quietly(installed.archive_path, action="원본 아카이브 정리")
    cleanup_old_builds(base_dir, installed.build, backend)

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env, backend=backend)
```

(기존 `if not os.path.isfile(exe)` 분기는 `installed.exe_path` 판정으로 대체된다 — cudart 마커 누락도 "미해제"로 취급되어 재설치 경로를 탄다.)

모듈 docstring 첫 줄을 "OS·백엔드별 프리빌드 llama.cpp(Vulkan/CUDA) 아카이브를 해제하고…"로 고친다.

- [ ] **Step 5: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_binaries.py tests/test_llamacpp_backends.py -q`
Expected: PASS. 이 시점에 `tests/runtime/test_essential_check.py`, `tests/manager/test_downloads.py`, `tests/manager/test_supervisor.py` 등은 호출부 미갱신으로 실패할 수 있다 — Task 5·6·9에서 고친다.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/LlamaCpp/binaries.py OpenMascotAI_Server/tests/test_llamacpp_binaries.py
git commit -m "feat(server): binaries 백엔드 매개변수화 — CUDA cudart 병합 해제·마커 판정·백엔드별 구버전 정리"
```

---

## Task 5: 필수 파일 점검·레지스트리·기동 점검의 백엔드 인식

**Files:**
- Modify: `Core/runtime/essential_check.py`, `Core/manager/registry.py`, `Core/manager/startup_checks.py`
- Test: `tests/runtime/test_essential_check.py`, `tests/manager/test_registry.py`, `tests/ai/test_asr_registry.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/runtime/test_essential_check.py`의 `_Item`에 `cuda_version=""` 인자를 추가하고, 파일 끝에 추가:

```python
# ── LlamaCppCuda (선택 항목, 스펙 2026-09-07 §3-5) ───────────────────────────

def _cuda_item(tmp_path, enabled=True, reason=""):
    d = tmp_path / "LlamaCpp"
    d.mkdir(exist_ok=True)
    item = _Item("LlamaCppCuda", str(d), source="", enabled=enabled, cuda_version="13.3")
    item.disabled_reason = reason
    return item


def test_cuda_ok_when_exe_and_cudart_marker_exist(tmp_path):
    item = _cuda_item(tmp_path)
    d = tmp_path / "LlamaCpp" / "bin" / "win-cuda-13.3-b10830"
    d.mkdir(parents=True)
    (d / "llama-server.exe").write_text("exe")
    (d / "cudart64_13.dll").write_text("rt")
    r = _one([item])
    assert r.status == "ok" and r.label == "llama.cpp (CUDA 13.3)" and "b10830" in r.detail


def test_cuda_missing_is_optional_not_blocking(tmp_path):
    """미설치 CUDA는 'skipped'(선택 항목) — 기동 점검 요약의 문제 건수에 들어가지 않는다."""
    r = _one([_cuda_item(tmp_path)])
    assert r.status == "skipped" and "선택" in r.detail


def test_cuda_disabled_reports_reason(tmp_path):
    r = _one([_cuda_item(tmp_path, enabled=False, reason="NVIDIA GPU 없음")])
    assert r.status == "skipped" and r.detail == "NVIDIA GPU 없음"


def test_cuda_part_residue_detected(tmp_path):
    item = _cuda_item(tmp_path)
    (tmp_path / "LlamaCpp" / "cudart-llama-bin-win-cuda-13.3-x64.zip.part").write_text("x")
    r = _one([item])
    assert r.status == "damaged" and ".part" in r.detail


def test_vulkan_part_regex_still_covers_cuda_body_residue(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / "llama-b1-bin-win-cuda-12.4-x64.zip.part").write_text("x")
    assert ec._llama_part_exists(item.save_dir)
```

`tests/manager/test_registry.py` 끝에 추가:

```python
def _nv(major):
    return {"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE,
            "gpu_driver_raw": (major << 22), "gpu_uuid": "u"}


def test_cuda_item_enabled_only_on_windows_with_supported_driver():
    from Core.manager.registry import build_essential_registry
    win = {i.key: i for i in build_essential_registry(system="Windows", gpus=[_nv(580)])}
    item = win["LlamaCppCuda"]
    assert item.enabled and item.kind == "latest_release" and item.cuda_version == "13.3"
    assert item.save_dir == win["LlamaCpp"].save_dir

    old = {i.key: i for i in build_essential_registry(system="Windows", gpus=[_nv(500)])}["LlamaCppCuda"]
    assert not old.enabled and old.disabled_reason == "NVIDIA 드라이버 528 이상 필요 (현재 500)"

    amd = {i.key: i for i in build_essential_registry(system="Windows", gpus=[{"gpu_vendor_id": 0x1002}])}["LlamaCppCuda"]
    assert not amd.enabled and amd.disabled_reason == "NVIDIA GPU 없음"

    linux = {i.key: i for i in build_essential_registry(system="Linux", gpus=[_nv(580)])}["LlamaCppCuda"]
    assert not linux.enabled and "Windows 전용" in linux.disabled_reason

    none = {i.key: i for i in build_essential_registry(system="Windows")}["LlamaCppCuda"]
    assert not none.enabled          # gpus 미지정 = NVIDIA 없음으로 취급


def test_cuda_item_follows_vulkan_item_in_order():
    from Core.manager.registry import build_essential_registry
    keys = [i.key for i in build_essential_registry(system="Windows", gpus=[_nv(580)])]
    assert keys[:2] == ["LlamaCpp", "LlamaCppCuda"]
```

`tests/ai/test_asr_registry.py`의 `build_essential_registry(system=...)` 호출은 그대로 통과해야 한다(gpus 기본 None).

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/runtime/test_essential_check.py tests/manager/test_registry.py -q`
Expected: FAIL — `gpus` 인자 없음, `LlamaCppCuda` 키 없음, `find_installed` 인자 오류

- [ ] **Step 3: 구현**

`Core/manager/registry.py`:

```python
from Core.hardware import nvidia_driver

@dataclass(frozen=True)
class EssentialItem:
    key: str
    kind: str
    source: str
    save_dir: str
    extract_dir: str = ""
    enabled: bool = True
    disabled_reason: str = ""
    files: tuple = ()
    cuda_version: str = ""     # kind="latest_release"의 CUDA 항목: 받을 CUDA 버전 ("12.4"/"13.3")


def build_essential_registry(system: Optional[str] = None, gpus=None) -> List[EssentialItem]:
    """현재 OS에 맞는 필수 파일 7종(llama.cpp Vulkan·CUDA, GptSoVits, ffmpeg, 감정, ASR, 화자)을 돌려준다.

    llama.cpp (CUDA)는 Windows + NVIDIA 감지 + 드라이버 기준 충족(cuda_availability)일 때만
    enabled — 그 외에는 사유와 함께 비활성. gpus는 gpu_info.get_all_vram_info() 결과이며
    None이면 NVIDIA 없음으로 취급한다(호출부가 명시적으로 넘긴다).
    (나머지 설명은 기존 docstring 유지)
    """
    system = system or platform.system()
    lib = server_config.LIB_DIR
    if system != "Windows":
        cuda_enabled, cuda_reason, cuda_version = False, "Windows 전용 (리눅스는 CUDA 프리빌드 없음)", ""
    else:
        avail = nvidia_driver.cuda_availability(gpus or [])
        cuda_enabled, cuda_reason, cuda_version = avail.version is not None, avail.reason, avail.version or ""
    return [
        EssentialItem(
            key="LlamaCpp", kind="latest_release", source="",
            save_dir=os.path.join(lib, "LlamaCpp"),
        ),
        EssentialItem(
            key="LlamaCppCuda", kind="latest_release", source="",
            save_dir=os.path.join(lib, "LlamaCpp"),
            enabled=cuda_enabled, disabled_reason=cuda_reason, cuda_version=cuda_version,
        ),
        ... (GptSoVits 이하 기존 항목 그대로)
    ]
```

`Core/runtime/essential_check.py`:

```python
from Core.LlamaCpp import backends, binaries

_LABELS = {
    "LlamaCpp": "llama.cpp (Vulkan)",
    "LlamaCppCuda": "llama.cpp (CUDA)",     # 버전이 있으면 _check_item에서 "(CUDA 13.3)"으로 바뀐다
    ...
}

# 받다 만 llama.cpp 아카이브(.part) 잔재 — 백엔드·OS 무관 (backends.LLAMA_PART_RE 단일 출처)
_LLAMA_PART_RE = backends.LLAMA_PART_RE
```

`_check_item` 첫머리:

```python
def _check_item(item, label: str, system: str) -> CheckResult:
    if item.key == "LlamaCppCuda":
        version = getattr(item, "cuda_version", "") or ""
        if version:
            label = f"llama.cpp (CUDA {version})"
        if not getattr(item, "enabled", True):
            return CheckResult(item.key, label, "skipped", getattr(item, "disabled_reason", "") or "")
        return _check_llamacpp(item, label, system, backends.cuda(version), optional=True)

    if not getattr(item, "enabled", True):
        ... (기존)
    if item.key == "LlamaCpp":
        return _check_llamacpp(item, label, system, backends.VULKAN)
    ...
```

`_check_llamacpp`:

```python
def _check_llamacpp(item, label: str, system: str, backend, optional: bool = False) -> CheckResult:
    """스캔으로 찾은 최고 빌드 기준: 해제된 llama-server 또는 열리는 아카이브면 정상.

    optional=True(CUDA)는 미설치를 'skipped'(선택 항목)로 보고해 기동을 막지 않는다."""
    check_system = system if system == "Windows" else "Linux"
    if not backend.supported(check_system):
        return CheckResult(item.key, label, "skipped", f"{check_system}에는 {backend.label} 프리빌드가 없습니다")
    installed = binaries.find_installed(item.save_dir, check_system, backend)
    residue = ("이전 다운로드가 중단된 흔적(.part)이 있습니다."
               if _llama_part_exists(item.save_dir) else "")

    if installed is None:
        if residue:
            return CheckResult(item.key, label, "damaged", "받다 만 파일(.part)만 있습니다")
        if optional:
            return CheckResult(item.key, label, "skipped", "선택 항목 — 미설치 (NVIDIA면 라이브러리 탭에서 받을 수 있습니다)")
        return CheckResult(item.key, label, "missing")

    detail = " — ".join(x for x in (f"설치 빌드: {installed.build}", residue) if x)
    if installed.exe_path:
        return CheckResult(item.key, label, "ok", detail)
    if binaries.archive_readable(installed.archive_path):
        return CheckResult(item.key, label, "ok", detail)
    return CheckResult(item.key, label, "damaged",
                       f"아카이브가 열리지 않습니다 (설치 빌드: {installed.build})")
```

`Core/manager/startup_checks.py`:

```python
import Core.hardware.gpu_info as gpu_info
from Core.LlamaCpp import backends, binaries, releases

def log_essential_check() -> None:
    try:
        gpus = gpu_info.get_all_vram_info()
        results = check_essential_files(build_essential_registry(gpus=gpus))
        ... (기존)
```

`log_llamacpp_update_check`의 설치본 비교를 백엔드별로 돈다:

```python
        base = os.path.join(server_config.LIB_DIR, "LlamaCpp")
        targets = [backends.VULKAN] + [backends.cuda(v) for v in reversed(backends.CUDA_VERSIONS)]
        seen_cuda = False
        for backend in targets:
            if not backend.supported(check_system):
                continue
            if backend.name == "cuda" and seen_cuda:
                continue
            installed = binaries.find_installed(base, check_system, backend)
            if installed is None:
                continue
            if backend.name == "cuda":
                seen_cuda = True
            current = releases.build_number(installed.build)
            newest = releases.build_number(latest.build)
            if current is None or newest is None:
                logger.debug(f"[업데이트] 빌드 번호 비교 불가 ({backend.label}: 설치 {installed.build}, 최신 {latest.build})")
                continue
            if newest > current:
                logger.warning(f"[업데이트] llama.cpp ({backend.label}) 새 버전 {latest.build} 출시 "
                               f"(현재 {installed.build}) — 라이브러리 탭 → 필수 파일에서 다운로드하세요")
            else:
                logger.log(SUCCESS_LEVEL,
                           f"[업데이트] llama.cpp ({backend.label}) 최신 버전입니다 ({installed.build})")
```

(`tests/manager/test_manager_app.py`의 `monkeypatch.setattr(startup_checks, "build_essential_registry", lambda: [])`는 `gpus=` 키워드 호출과 충돌한다 — 해당 6곳을 `lambda **kw: []`로 바꾼다.)

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/runtime/test_essential_check.py tests/manager/test_registry.py tests/ai/test_asr_registry.py tests/manager/test_manager_app.py -q`
Expected: PASS (test_manager_app는 Task 6의 DownloadManager 변경 전이라 `LlamaCppCuda` 잡 생성에서 실패하는 항목이 있으면 Task 6 이후 재확인)

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/essential_check.py OpenMascotAI_Server/Core/manager/registry.py OpenMascotAI_Server/Core/manager/startup_checks.py OpenMascotAI_Server/tests/runtime/test_essential_check.py OpenMascotAI_Server/tests/manager/test_registry.py OpenMascotAI_Server/tests/manager/test_manager_app.py
git commit -m "feat(server): llama.cpp (CUDA) 필수 파일 항목 — NVIDIA·드라이버 기준 활성, 선택 등급 점검, 백엔드별 업데이트 확인"
```

---

## Task 6: CUDA 다운로드 잡 + 설치 빌드 조회

**Files:**
- Modify: `Core/manager/download_jobs.py`, `Core/manager/downloads.py`, `Core/manager/app.py`
- Test: `tests/manager/test_downloads.py`, `tests/manager/test_download_jobs.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/manager/test_downloads.py`의 `_fake_latest`를 CUDA URL까지 갖도록 확장:

```python
def _fake_latest(build="b10300", win_url=None):
    return dl.releases.LatestRelease(
        build=build,
        win_url=win_url or f"https://example.com/llama-{build}-bin-win-vulkan-x64.zip",
        linux_url=f"https://example.com/llama-{build}-bin-ubuntu-vulkan-x64.tar.gz",
        cuda_urls={"13.3": f"https://example.com/llama-{build}-bin-win-cuda-13.3-x64.zip"},
        cudart_urls={"13.3": "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip"})
```

`_make_manager`에 `gpus` 인자를 추가:

```python
def _make_manager(tmp_path, monkeypatch, bus=None, gpus=None):
    _patch_lib_dirs(tmp_path, monkeypatch)
    return DownloadManager(bus=bus or FakeBus(), save_dir=str(tmp_path / "Models"), gpus=gpus)


NV_GPU = {"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE,
          "gpu_driver_raw": (580 << 22), "gpu_uuid": "u"}


def _cuda_job(tmp_path, monkeypatch, bus=None, latest=None):
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    monkeypatch.setattr(dl.releases, "fetch_latest_release",
                        lambda timeout=5.0: latest or _fake_latest())
    mgr = _make_manager(tmp_path, monkeypatch, bus, gpus=[NV_GPU])
    return mgr, mgr.get("LlamaCppCuda")
```

파일 끝에 추가:

```python
# ── llama.cpp (CUDA) 잡 (스펙 2026-09-07 §3-5) ─────────────────────────────

def _cuda_body(exe="cuda exe"):
    return _zip_bytes({"llama-server.exe": exe, "ggml-cuda.dll": "dll"})


def _cudart():
    return _zip_bytes({"cudart64_13.dll": "rt", "cublas64_13.dll": "blas"})


def _serve(monkeypatch, table: dict, hits: list):
    def fake(url):
        hits.append(url)
        return _Resp(table[url])
    monkeypatch.setattr(jobs, "http_get_stream", fake)


def test_cuda_job_is_disabled_without_nvidia(tmp_path, monkeypatch):
    monkeypatch.setattr(dl.platform, "system", lambda: "Windows")
    mgr = _make_manager(tmp_path, monkeypatch, gpus=[])
    job = mgr.get("LlamaCppCuda")
    assert job.disabled and "NVIDIA GPU 없음" in job.last["status_text"]
    assert "LlamaCppCuda" not in mgr.essential_keys()


def test_cuda_job_downloads_body_then_cudart_and_installs(tmp_path, monkeypatch):
    bus = FakeBus()
    mgr, job = _cuda_job(tmp_path, monkeypatch, bus)
    assert isinstance(job, jobs.CudaReleaseJob)
    hits = []
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, hits)

    job.run()

    assert [h.rsplit("/", 1)[-1] for h in hits] == [
        "llama-b10300-bin-win-cuda-13.3-x64.zip", "cudart-llama-bin-win-cuda-13.3-x64.zip"]
    bin_dir = os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300")
    assert os.path.isfile(os.path.join(bin_dir, "llama-server.exe"))
    assert os.path.isfile(os.path.join(bin_dir, "cudart64_13.dll"))
    assert not os.path.exists(os.path.join(job.save_dir, "llama-b10300-bin-win-cuda-13.3-x64.zip"))
    assert os.path.isfile(os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip"))
    assert "설치 완료" in bus.events[-1][1]["status_text"]
    builds = mgr.llama_installed_builds()
    assert builds["cuda"] == "b10300" and builds["cuda_version"] == "13.3"
    assert builds["vulkan"] is None


def test_cuda_job_reuses_existing_cudart(tmp_path, monkeypatch):
    mgr, job = _cuda_job(tmp_path, monkeypatch)
    os.makedirs(job.save_dir, exist_ok=True)
    with open(os.path.join(job.save_dir, "cudart-llama-bin-win-cuda-13.3-x64.zip"), "wb") as f:
        f.write(_cudart())
    hits = []
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
    }, hits)

    job.run()

    assert len(hits) == 1                      # cudart는 다시 받지 않는다
    assert os.path.isfile(os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300", "cudart64_13.dll"))


def test_cuda_job_skips_when_build_installed(tmp_path, monkeypatch):
    bus = FakeBus()
    mgr, job = _cuda_job(tmp_path, monkeypatch, bus)
    d = os.path.join(job.save_dir, "bin", "win-cuda-13.3-b10300")
    os.makedirs(d)
    for name in ("llama-server.exe", "cudart64_13.dll"):
        with open(os.path.join(d, name), "w") as f:
            f.write("x")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: pytest.fail("설치됐으면 받지 않는다"))
    job.run()
    assert "이미 설치됨" in bus.events[-1][1]["status_text"]


def test_cuda_job_does_not_touch_vulkan_install(tmp_path, monkeypatch):
    mgr, job = _cuda_job(tmp_path, monkeypatch)
    vk = os.path.join(job.save_dir, "bin", "win-vulkan-b10100")
    os.makedirs(vk)
    with open(os.path.join(vk, "llama-server.exe"), "w") as f:
        f.write("vk")
    _serve(monkeypatch, {
        "https://example.com/llama-b10300-bin-win-cuda-13.3-x64.zip": _cuda_body(),
        "https://example.com/cudart-llama-bin-win-cuda-13.3-x64.zip": _cudart(),
    }, [])
    job.run()
    assert os.path.isfile(os.path.join(vk, "llama-server.exe"))
    assert mgr.llama_installed_builds() == {"vulkan": "b10100", "cuda": "b10300", "cuda_version": "13.3"}


def test_essential_keys_include_cuda_when_enabled(tmp_path, monkeypatch):
    mgr, _ = _cuda_job(tmp_path, monkeypatch)
    assert mgr.essential_keys()[:2] == ["LlamaCpp", "LlamaCppCuda"]
```

기존 `_llama_job`은 `_make_manager(...)`를 gpus 없이 부르므로 CUDA 항목이 비활성 잡으로 만들어진다 — 기존 테스트는 그대로 통과해야 한다.

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_downloads.py -q`
Expected: FAIL — `gpus` 인자 없음, `CudaReleaseJob` 없음

- [ ] **Step 3: 구현**

`Core/manager/download_jobs.py` — `ArchiveJob._receive`를 경로 인자형으로 일반화하고 `CudaReleaseJob`을 추가한다.

`_receive` 시그니처와 본문의 `self.archive_path`/`self._part_path` 참조를 인자로 바꾼다:

```python
    def _download(self):
        self.report(status_text="상태: 연결 중...")
        self._part_path = self.archive_path + ".part"
        response = http_get_stream(self.url)
        try:
            already_downloaded, total = self._receive(response, self.archive_path)
        finally:
            close_quietly(response)
        ... (이하 기존)

    def _receive(self, response, archive_path: str) -> tuple[bool, int]:
        """응답 본문을 archive_path + '.part'로 받아 archive_path로 바꾼다. (규약은 기존 docstring 그대로)"""
        response.raise_for_status()
        total = int(response.headers.get("Content-Length", 0))
        part_path = archive_path + ".part"
        self._part_path = part_path          # 취소 정리가 지금 받는 조각을 지우도록

        already_downloaded = (
            os.path.isfile(archive_path) and total > 0
            and os.path.getsize(archive_path) == total
        )
        if already_downloaded and not binaries.archive_readable(archive_path):
            os.remove(archive_path)
            already_downloaded = False

        if already_downloaded:
            self.report(pct=100, received=total, total=total, speed_bps=None, eta_s=None)
            return True, total

        os.makedirs(self.save_dir, exist_ok=True)
        received = 0
        self.report(total=total, status_text="상태: 다운로드 중...")

        with open(part_path, "wb") as f:
            for chunk in response.iter_content(chunk_size=CHUNK_SIZE):
                if self.cancelled():
                    raise InterruptedError("사용자에 의해 취소됨")
                if chunk:
                    f.write(chunk)
                    received += len(chunk)
                    self.progress(received, total)

        os.replace(part_path, archive_path)
        return False, total
```

파일 끝에 추가:

```python
class CudaReleaseJob(ArchiveJob):
    """llama.cpp CUDA 프리빌드: 본체 zip → cudart zip 순으로 받고, 둘 다 갖춰지면 on_complete(body, cudart).

    cudart(약 391MB, 빌드 번호 없음)는 save_dir에 보관해 다음 빌드에서 재사용한다 —
    이미 있고 열리면 다시 받지 않는다. 진행률은 파일별(본체 → cudart)로 0~100%가 두 번 흐른다.
    """

    def __init__(self, bus, key: str, save_dir: str, *, url_provider, cudart_url_provider,
                 on_complete, already_installed):
        super().__init__(bus, key, save_dir, "", url="", url_provider=url_provider,
                         on_complete=on_complete, already_installed=already_installed,
                         installed_text="상태: 이미 설치됨 (최신 버전)")
        self.cudart_url_provider = cudart_url_provider   # url_provider 뒤에 호출 (같은 릴리즈)
        self.cudart_path = ""

    def _download(self):
        self.report(status_text="상태: 연결 중...")
        response = http_get_stream(self.url)
        try:
            self._receive(response, self.archive_path)
        finally:
            close_quietly(response)

        cudart_url = self.cudart_url_provider()
        self.cudart_path = os.path.join(self.save_dir, cudart_url.rsplit("/", 1)[-1])
        if not (os.path.isfile(self.cudart_path) and binaries.archive_readable(self.cudart_path)):
            self._last_t, self._last_bytes = None, 0       # 속도 계산을 두 번째 파일 기준으로
            self.report(status_text="상태: CUDA 런타임(cudart) 다운로드 중...", pct=0, received=0, total=0)
            response = http_get_stream(cudart_url)
            try:
                self._receive(response, self.cudart_path)
            finally:
                close_quietly(response)

        self.report(done=True, pct=100, speed_bps=None, eta_s=None,
                    status_text="상태: 다운로드 완료!")
        self._notify_complete()

    def _notify_complete(self):
        if self.on_complete is None:
            return
        try:
            self.on_complete(self.archive_path, self.cudart_path)
        except Exception:
            logger.exception("[다운로드] 완료 후처리(on_complete) 실패")
```

`Core/manager/downloads.py`:

```python
import Core.hardware.gpu_info as gpu_info   # (사용 안 하면 생략 — gpus는 app이 넘긴다)
from Core.LlamaCpp import backends, binaries, releases
from Core.manager.download_jobs import (  # noqa: F401
    ArchiveJob, BaseJob, CudaReleaseJob, HfFilesJob, HfRepoJob,
)


class DownloadManager:
    def __init__(self, bus, save_dir: str, gpus=None):
        """gpus: gpu_info.get_all_vram_info() 결과 — llama.cpp (CUDA) 항목 활성 판정에 쓴다."""
        self.bus = bus
        self.save_dir = save_dir
        self.jobs: dict[str, BaseJob] = {}
        self.essential_items = build_essential_registry(gpus=gpus)
        ...
        for item in self.essential_items:
            if not item.enabled:
                ... (기존)
                continue
            if item.kind == "latest_release":
                if item.key == "LlamaCppCuda":
                    self.jobs[item.key] = self._make_cuda_release_job(item)
                else:
                    self.jobs[item.key] = self._make_latest_release_job(item)
            ...
```

기존 `_make_latest_release_job` 안의 `binaries.find_installed(item.save_dir, platform.system())` 두 곳을 `binaries.find_installed(item.save_dir, platform.system(), backends.VULKAN)`으로, `binaries.install_from_archive(item.save_dir, archive_path, platform.system())`을 `binaries.install_from_archive(item.save_dir, archive_path, platform.system(), backend=backends.VULKAN)`으로 바꾼다.

새 메서드:

```python
    def _make_cuda_release_job(self, item):
        """llama.cpp (CUDA): 본체 + cudart를 받아 병합 설치한다 (스펙 2026-09-07 §3-5)."""
        backend = backends.cuda(item.cuda_version)
        resolved = {}
        holder = {}

        def provider():
            rel = releases.fetch_latest_release()
            resolved["build"] = rel.build
            resolved["release"] = rel
            return rel.url_for(platform.system(), backend)

        def cudart_provider():
            return resolved["release"].cudart_url_for(backend.cuda_version)

        def already_installed():
            build = resolved.get("build")
            found = binaries.find_installed(item.save_dir, platform.system(), backend)
            return bool(build and found is not None and found.build == build and found.exe_path)

        def on_complete(archive_path, cudart_path):
            job = holder["job"]
            build = resolved.get("build")
            found = binaries.find_installed(item.save_dir, platform.system(), backend)
            if not (build and found is not None and found.build == build
                    and binaries.archive_readable(archive_path)
                    and binaries.archive_readable(cudart_path)):
                logger.warning(
                    f"[다운로드] 즉시 해제 생략 — 받은 파일이 최신 {backend.label} 빌드로 "
                    f"인식되지 않음 (기대 {build!r}, 인식 {found.build if found else None!r})")
                job.report(status_text="상태: 다운로드 완료 — 설치 보류 (로그를 확인하세요)")
                return
            job.report(status_text="상태: 해제 중...")
            try:
                binaries.install_from_archive(item.save_dir, archive_path, platform.system(),
                                              backend=backend, companion_path=cudart_path)
            except Exception:
                logger.exception(f"[다운로드] llama.cpp ({backend.label}) 즉시 해제 실패")
                job.report(status_text="상태: 해제 실패 — 서버 시작 시 재시도됩니다")
                return
            job.report(status_text="상태: 다운로드·설치 완료!")

        job = CudaReleaseJob(self.bus, item.key, item.save_dir,
                             url_provider=provider, cudart_url_provider=cudart_provider,
                             on_complete=on_complete, already_installed=already_installed)
        holder["job"] = job
        return job

    def llama_installed_build(self) -> str | None:
        """Vulkan 설치 빌드 (기존 호환)."""
        found = binaries.find_installed(
            os.path.join(server_config.LIB_DIR, "LlamaCpp"), platform.system(), backends.VULKAN)
        return found.build if found is not None and found.exe_path else None

    def llama_installed_builds(self) -> dict:
        """{"vulkan": 빌드|None, "cuda": 빌드|None, "cuda_version": "13.3"|""} — 라이브러리 탭·상태 표시용."""
        base = os.path.join(server_config.LIB_DIR, "LlamaCpp")
        system = platform.system()
        out = {"vulkan": self.llama_installed_build(), "cuda": None, "cuda_version": ""}
        for version in reversed(backends.CUDA_VERSIONS):
            backend = backends.cuda(version)
            if not backend.supported(system):
                continue
            found = binaries.find_installed(base, system, backend)
            if found is not None and found.exe_path:
                out["cuda"], out["cuda_version"] = found.build, version
                break
        return out

    def essential_keys(self) -> list[str]:
        return [i.key for i in self.essential_items if i.enabled]
```

`Core/manager/app.py`의 매니저 생성:

```python
    downloads = DownloadManager(bus, save_dir=save_dir, gpus=gpu_info.get_all_vram_info())
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_downloads.py tests/manager/test_download_jobs.py tests/manager/test_manager_app.py tests/ai/test_asr_registry.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/download_jobs.py OpenMascotAI_Server/Core/manager/downloads.py OpenMascotAI_Server/Core/manager/app.py OpenMascotAI_Server/tests/manager/test_downloads.py
git commit -m "feat(server): llama.cpp (CUDA) 다운로드 잡 — 본체→cudart 순차 수신·cudart 재사용·병합 설치, 백엔드별 설치 빌드 조회"
```

---

## Task 7: 백엔드 선택 순수 함수 + 분할 모드 + 서버 인자

**Files:**
- Create: `Core/LlamaCpp/backend_select.py`
- Modify: `Core/LlamaCpp/gpu_config.py`, `Core/LlamaCpp/server_args.py`
- Test: `tests/test_llamacpp_backend_select.py`, `tests/ai/test_server_args.py`, `tests/ai/test_gpu_config.py`(있으면; 없으면 `tests/test_llamacpp_backend_select.py`에 포함)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_backend_select.py`:

```python
# Core/LlamaCpp/backend_select.py 커버: 백엔드 결정 표, 가시성 env, 폴백, decide 조립.
import pytest

from Core.LlamaCpp import backend_select as bs
from Core.LlamaCpp import gpu_config
from Core.LlamaCpp.backends import VULKAN, cuda
from Core.LlamaCpp.binaries import ServerBinary

CUDA = cuda("13.3")
VK_BIN = ServerBinary("v/llama-server.exe", "v", {}, VULKAN)
CU_BIN = ServerBinary("c/llama-server.exe", "c", {}, CUDA)


def _nv(i, uuid="aaaaaaaa-0000-0000-0000-00000000000%d"):
    return {"gpu_id": i, "gpu_name": f"RTX{i}", "gpu_vendor_id": 0x10DE, "gpu_uuid": uuid % i}


def _amd(i):
    return {"gpu_id": i, "gpu_name": f"RX{i}", "gpu_vendor_id": 0x1002, "gpu_uuid": None}


BOTH = {"vulkan": VK_BIN, "cuda": CU_BIN}
VK_ONLY = {"vulkan": VK_BIN, "cuda": None}
CU_ONLY = {"vulkan": None, "cuda": CU_BIN}


@pytest.mark.parametrize("setting,gpus,installed,system,backend,fallback,error_part", [
    ("auto", [_nv(0)], BOTH, "Windows", "cuda", True, ""),
    ("auto", [_nv(0), _nv(1)], BOTH, "Windows", "cuda", True, ""),
    ("auto", [_nv(0), _amd(1)], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv(0)], VK_ONLY, "Windows", "vulkan", False, ""),
    ("auto", [], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv(0)], BOTH, "Linux", "vulkan", False, ""),
    ("vulkan", [_nv(0)], BOTH, "Windows", "vulkan", False, ""),
    ("cuda", [_nv(0)], BOTH, "Windows", "cuda", False, ""),
    ("cuda", [_nv(0)], VK_ONLY, "Windows", "cuda", False, "CUDA 바이너리가 설치되지 않았습니다"),
    ("cuda", [_nv(0), _amd(1)], BOTH, "Windows", "cuda", False, "NVIDIA GPU만"),
    ("cuda", [_nv(0)], BOTH, "Linux", "vulkan", False, ""),
    ("auto", [_amd(0)], CU_ONLY, "Windows", "vulkan", False, "Vulkan"),
    ("weird", [_nv(0)], BOTH, "Windows", "cuda", True, ""),
])
def test_select_backend_table(setting, gpus, installed, system, backend, fallback, error_part):
    d = bs.select_backend(setting, gpus, installed, system)
    assert d.backend.name == backend
    assert d.fallback_allowed is fallback
    if error_part:
        assert error_part in d.error
    else:
        assert d.error == "" and d.binary is installed[backend]


def test_select_backend_reasons():
    assert bs.select_backend("auto", [_nv(0)], BOTH, "Windows").reason == "자동"
    assert bs.select_backend("vulkan", [_nv(0)], BOTH, "Windows").reason == "설정"
    assert bs.select_backend("auto", [_nv(0)], BOTH, "Linux").reason == "이 OS는 Vulkan만 지원"
    assert bs.select_backend("auto", [_nv(0)], VK_ONLY, "Windows").reason == "CUDA 미설치"
    assert bs.select_backend("auto", [_nv(0), _amd(1)], BOTH, "Windows").reason == "비NVIDIA GPU 포함"


def test_select_backend_mixed_error_lists_gpu_names():
    d = bs.select_backend("cuda", [_nv(0), _amd(1)], BOTH, "Windows")
    assert "RX1" in d.error


def test_select_backend_vulkan_missing_includes_resolver_error():
    d = bs.select_backend("auto", [_amd(0)], CU_ONLY, "Windows", errors={"vulkan": "아카이브 없음 X"})
    assert "아카이브 없음 X" in d.error


def test_visibility_env_vulkan_and_cuda():
    all_gpus = [_nv(0), _nv(1), _amd(2)]
    vk = bs.select_backend("vulkan", all_gpus[:2], BOTH, "Windows")
    assert bs.visibility_env(vk, "0,1", all_gpus) == {"GGML_VK_VISIBLE_DEVICES": "0,1"}
    assert bs.visibility_env(vk, "", all_gpus) == {}
    cu = bs.select_backend("cuda", all_gpus[:2], BOTH, "Windows")
    assert bs.visibility_env(cu, "1,0", all_gpus) == {
        "CUDA_VISIBLE_DEVICES": "GPU-aaaaaaaa-0000-0000-0000-000000000001,GPU-aaaaaaaa-0000-0000-0000-000000000000"}
    with pytest.raises(ValueError):
        bs.visibility_env(cu, "2", all_gpus)      # UUID 없는 장치
    with pytest.raises(ValueError):
        bs.visibility_env(cu, "9", all_gpus)      # 목록에 없는 인덱스


def test_fallback_to_vulkan():
    cu = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    fb = bs.fallback_to_vulkan(cu, VK_BIN, "cudart64_13.dll not found")
    assert fb.backend is VULKAN and fb.binary is VK_BIN and fb.fallback_allowed is False
    assert fb.reason == "CUDA 실패로 폴백: cudart64_13.dll not found" and fb.error == ""
    fb2 = bs.fallback_to_vulkan(cu, None, "x")
    assert "Vulkan" in fb2.error


def test_selected_gpus_filters_by_index_csv():
    gpus = [_nv(0), _nv(1), _amd(2)]
    assert [g["gpu_id"] for g in bs.selected_gpus("2,0", gpus)] == [2, 0]
    assert bs.selected_gpus("", gpus) == []
    assert bs.selected_gpus("7", gpus) == []


def test_decide_resolves_both_backends_and_prefers_newest_cuda(tmp_path):
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.label)
        if backend.name == "cuda" and backend.cuda_version == "13.3":
            raise FileNotFoundError("없음")
        return ServerBinary(f"{backend.name}.exe", str(tmp_path), {}, backend)

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend.name == "cuda" and d.backend.cuda_version == "12.4"
    assert d.vulkan_binary is not None and d.vulkan_binary.backend is VULKAN
    assert calls == ["Vulkan", "CUDA 13.3", "CUDA 12.4"]


def test_decide_on_linux_never_touches_cuda(tmp_path):
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.name)
        return ServerBinary("x", "y", {}, backend)

    d = bs.decide(str(tmp_path), "Linux", "cuda", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and calls == ["vulkan"]


def test_decide_reports_vulkan_resolver_error(tmp_path):
    def fake_resolve(base_dir, system=None, *, backend):
        raise FileNotFoundError(f"{backend.label} 프리빌드가 없습니다")

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.error and "Vulkan 프리빌드가 없습니다" in d.error


# ── gpu_config 정규화·분할 강등 ──────────────────────────────────────────────

def test_normalize_backend_and_split_mode():
    assert gpu_config.normalize_backend("cuda") == "cuda"
    assert gpu_config.normalize_backend(" Vulkan ") == "vulkan"
    assert gpu_config.normalize_backend("rocm") == "auto"
    assert gpu_config.normalize_backend(None) == "auto"
    assert gpu_config.normalize_split_mode("row") == "row"
    assert gpu_config.normalize_split_mode("ROW") == "row"
    assert gpu_config.normalize_split_mode("tensor") == "layer"
    assert gpu_config.normalize_split_mode("") == "layer"


@pytest.mark.parametrize("setting,backend,count,expected", [
    ("row", "cuda", 2, "row"),
    ("row", "cuda", 3, "row"),
    ("row", "cuda", 1, "layer"),
    ("row", "vulkan", 2, "layer"),
    ("layer", "cuda", 2, "layer"),
])
def test_effective_split_mode(setting, backend, count, expected):
    assert gpu_config.effective_split_mode(setting, backend, count) == expected
```

`tests/ai/test_server_args.py` 끝에 추가:

```python
def test_main_gpu_flag_only_when_given():
    base = dict(model_path="m", mmproj_path="p", host="h", port=1, n_ctx=8, n_gpu_layers=-1,
                split_mode="row", n_threads=1, cache_type="f16",
                gen_params={"temperature": 0.5, "top_k": 40, "top_p": 0.9, "min_p": 0.05,
                            "repetition_penalty": 1.0, "presence_penalty": 0, "frequency_penalty": 0})
    from Core.LlamaCpp.server_args import build_server_args
    args = build_server_args(**base, main_gpu=0)
    assert args[args.index("--split-mode") + 1] == "row"
    assert args[args.index("--main-gpu") + 1] == "0"
    assert "--main-gpu" not in build_server_args(**base)
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_backend_select.py tests/ai/test_server_args.py -q`
Expected: FAIL — 모듈/함수 없음

- [ ] **Step 3: 구현**

`Core/LlamaCpp/gpu_config.py` 끝에 추가:

```python
_VALID_BACKENDS = {"auto", "vulkan", "cuda"}
_VALID_SPLIT_MODES = {"layer", "row"}


def normalize_backend(value) -> str:
    """LLM.BACKEND 정규화 — 알 수 없는 값은 "auto"."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_BACKENDS else "auto"


def normalize_split_mode(value) -> str:
    """LLM.SPLIT_MODE 정규화 — 알 수 없는 값은 "layer"."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_SPLIT_MODES else "layer"


def effective_split_mode(setting: str, backend_name: str, active_gpu_count: int) -> str:
    """실제로 llama-server에 넘길 --split-mode.

    row(텐서 병렬)는 CUDA + 활성 GPU 2장 이상에서만 — Vulkan은 row 분할(split buffer)
    미구현으로 즉사하므로 layer로 강등한다(스펙 2026-09-07 §4-3)."""
    if normalize_split_mode(setting) == "row" and backend_name == "cuda" and active_gpu_count >= 2:
        return "row"
    return "layer"
```

`Core/LlamaCpp/server_args.py`의 `build_server_args`에 `main_gpu: Optional[int] = None` 키워드 인자를 추가하고(`from typing import Any, Dict, List, Optional, Tuple`), `--split-mode` 처리 뒤에:

```python
    if main_gpu is not None:
        # row 분할에서 KV 캐시·미분할 텐서를 둘 장치 — 가시성 env로 재배열된 순서의 인덱스
        args.extend(["--main-gpu", str(main_gpu)])
```

(`args` 리스트 초기 구성 직후, `cache_type` 분기 앞에 넣는다.) docstring에 "main_gpu는 split_mode='row'일 때 호출자가 0(선택 목록 첫 장)을 넘긴다" 한 줄 추가.

`Core/LlamaCpp/backend_select.py`:

```python
"""llama-server 기동 백엔드 결정 — 설정(auto/vulkan/cuda)·선택 GPU·설치 상태 → BackendDecision.

순수 함수만 둔다(파일시스템 접근은 decide()가 주입받은 resolve로만). supervisor(LLM·ASR)와
concept_gen이 같은 결정과 visibility_env를 쓴다 (스펙 2026-09-07 §4).
"""
from dataclasses import dataclass
from typing import Callable, Dict, List, Optional

from Core.hardware.nvidia_driver import is_nvidia
from Core.LlamaCpp import backends
from Core.LlamaCpp.backends import Backend
from Core.LlamaCpp.binaries import ServerBinary


@dataclass(frozen=True)
class BackendDecision:
    backend: Backend
    binary: Optional[ServerBinary]          # 기동에 쓸 바이너리 (error가 있으면 None일 수 있다)
    reason: str                             # "자동" | "설정" | "CUDA 미설치" | "비NVIDIA GPU 포함" | "이 OS는 Vulkan만 지원" | "CUDA 실패로 폴백: ..."
    fallback_allowed: bool = False          # 자동 모드 CUDA일 때만 True — 기동 실패 시 Vulkan 1회 재시도
    error: str = ""                         # 비어 있지 않으면 기동 불가
    vulkan_binary: Optional[ServerBinary] = None   # 폴백용 Vulkan 바이너리 (설치돼 있으면)

    @property
    def label(self) -> str:
        return self.backend.label


def selected_gpus(gpu_index_csv: str, all_gpus: List[dict]) -> List[dict]:
    """LLM.GPU_INDEX CSV 순서대로 gpu_info dict를 고른다 (없는 인덱스는 건너뛴다)."""
    by_id = {int(g.get("gpu_id")): g for g in (all_gpus or []) if g.get("gpu_id") is not None}
    out = []
    for token in str(gpu_index_csv or "").split(","):
        token = token.strip()
        if token.isdigit() and int(token) in by_id:
            out.append(by_id[int(token)])
    return out


def select_backend(setting: str, gpus: List[dict], installed: Dict[str, Optional[ServerBinary]],
                   system: str, errors: Optional[Dict[str, str]] = None) -> BackendDecision:
    """결정 규칙(스펙 §4-1). gpus는 선택된 GPU만, installed는 {"vulkan": bin|None, "cuda": bin|None}."""
    errors = errors or {}
    vulkan_bin = installed.get("vulkan")
    cuda_bin = installed.get("cuda")
    setting = setting if setting in ("auto", "vulkan", "cuda") else "auto"
    non_nvidia = [g for g in gpus if not is_nvidia(g)]

    def _vulkan(reason: str) -> BackendDecision:
        error = ""
        if vulkan_bin is None:
            error = "Vulkan 바이너리 준비 실패 — " + (
                errors.get("vulkan") or "라이브러리 탭 → 필수 파일에서 llama.cpp (Vulkan)을 다운로드하세요")
        return BackendDecision(backends.VULKAN, vulkan_bin, reason, False, error, vulkan_bin)

    if system != "Windows":
        return _vulkan("이 OS는 Vulkan만 지원")
    if setting == "vulkan":
        return _vulkan("설정")

    if setting == "cuda":
        if cuda_bin is None:
            return BackendDecision(backends.cuda(backends.CUDA_VERSIONS[-1]), None, "설정", False,
                                   "CUDA 바이너리가 설치되지 않았습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 받으세요",
                                   vulkan_bin)
        if non_nvidia:
            names = ", ".join(str(g.get("gpu_name")) for g in gpus)
            return BackendDecision(cuda_bin.backend, cuda_bin, "설정", False,
                                   f"CUDA는 NVIDIA GPU만 사용할 수 있습니다. 선택 GPU: {names}",
                                   vulkan_bin)
        return BackendDecision(cuda_bin.backend, cuda_bin, "설정", False, "", vulkan_bin)

    # auto
    if cuda_bin is None:
        return _vulkan("CUDA 미설치")
    if not gpus or non_nvidia:
        return _vulkan("비NVIDIA GPU 포함" if non_nvidia else "선택 GPU 없음")
    return BackendDecision(cuda_bin.backend, cuda_bin, "자동", True, "", vulkan_bin)


def fallback_to_vulkan(decision: BackendDecision, vulkan_bin: Optional[ServerBinary],
                       cause: str) -> BackendDecision:
    """CUDA 기동 실패 후 Vulkan 재시도용 결정. Vulkan이 없으면 error."""
    error = "" if vulkan_bin is not None else "CUDA 기동에 실패했고 Vulkan 바이너리가 없어 폴백할 수 없습니다"
    return BackendDecision(backends.VULKAN, vulkan_bin, f"CUDA 실패로 폴백: {cause}",
                           False, error, vulkan_bin)


def visibility_env(decision: BackendDecision, gpu_index_csv: str, all_gpus: List[dict]) -> Dict[str, str]:
    """GPU 가시성 env. Vulkan은 인덱스 CSV 그대로, CUDA는 UUID 목록(선택 순서 고정)."""
    csv = str(gpu_index_csv or "").strip()
    if not csv:
        return {}
    if decision.backend.name != "cuda":
        return {"GGML_VK_VISIBLE_DEVICES": csv}
    by_id = {int(g.get("gpu_id")): g for g in (all_gpus or []) if g.get("gpu_id") is not None}
    uuids = []
    for token in csv.split(","):
        token = token.strip()
        if not token.isdigit() or int(token) not in by_id:
            raise ValueError(f"gpu_id={token}가 GPU 목록에 없습니다")
        uuid = by_id[int(token)].get("gpu_uuid")
        if not uuid:
            raise ValueError(f"gpu_id={token}({by_id[int(token)].get('gpu_name')})에 UUID가 없어 CUDA로 지정할 수 없습니다")
        uuids.append(f"GPU-{uuid}")
    return {"CUDA_VISIBLE_DEVICES": ",".join(uuids)}


def decide(base_dir: str, system: str, setting: str, gpu_index_csv: str, all_gpus: List[dict],
           resolve: Callable[..., ServerBinary]) -> BackendDecision:
    """설치 바이너리를 양쪽 다 준비(resolve)한 뒤 select_backend를 적용한다.

    resolve(base_dir, system, backend=...)는 binaries.resolve_server_binary 또는 테스트 대역.
    CUDA는 높은 버전부터 첫 설치본을 쓴다. FileNotFoundError는 미설치, 그 외 예외는 사유로 기록."""
    installed: Dict[str, Optional[ServerBinary]] = {"vulkan": None, "cuda": None}
    errors: Dict[str, str] = {}
    if backends.VULKAN.supported(system):
        try:
            installed["vulkan"] = resolve(base_dir, system, backend=backends.VULKAN)
        except Exception as e:      # FileNotFoundError 포함 — 메시지를 결정 오류에 싣는다
            errors["vulkan"] = str(e)
    for version in reversed(backends.CUDA_VERSIONS):
        backend = backends.cuda(version)
        if not backend.supported(system):
            continue
        try:
            installed["cuda"] = resolve(base_dir, system, backend=backend)
            break
        except FileNotFoundError:
            continue
        except Exception as e:
            errors["cuda"] = str(e)
            continue
    return select_backend(setting, selected_gpus(gpu_index_csv, all_gpus), installed, system, errors)
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_llamacpp_backend_select.py tests/ai/test_server_args.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/LlamaCpp/backend_select.py OpenMascotAI_Server/Core/LlamaCpp/gpu_config.py OpenMascotAI_Server/Core/LlamaCpp/server_args.py OpenMascotAI_Server/tests/test_llamacpp_backend_select.py OpenMascotAI_Server/tests/ai/test_server_args.py
git commit -m "feat(server): 백엔드 결정 순수 함수(select_backend/decide/visibility_env/fallback) + 분할 강등·--main-gpu"
```

---

## Task 8: 설정·DB 컬럼 (LLM.BACKEND, LLM.SPLIT_MODE)

**Files:**
- Modify: `Core/runtime/server_config.py`, `Core/db/sql_schema.py`, `Core/db/sql_settings.py`
- Test: `tests/runtime/test_server_config.py`, `tests/db/test_sql_register.py`, `tests/db/test_sql_filter.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/runtime/test_server_config.py`:
- `_TYPED_SENTINELS`에 `"BACKEND": "cuda", "SPLIT_MODE": "row",` 추가(정규화가 살아남는 비기본값).
- 파일 끝에 추가:

```python
def test_apply_normalizes_backend_and_split_mode(restore_config_after):
    server_config._apply({"BACKEND": "CUDA", "SPLIT_MODE": "Row"})
    assert server_config.LLM.BACKEND == "cuda" and server_config.LLM.SPLIT_MODE == "row"
    server_config._apply({"BACKEND": "rocm", "SPLIT_MODE": "tensor"})
    assert server_config.LLM.BACKEND == "auto" and server_config.LLM.SPLIT_MODE == "layer"
    server_config._apply({})
    assert server_config.LLM.BACKEND == "auto" and server_config.LLM.SPLIT_MODE == "layer"
    assert server_config.DB_TO_APPLY["llm_backend"] == "BACKEND"
    assert server_config.DB_TO_APPLY["llm_split_mode"] == "SPLIT_MODE"
```

`tests/db/test_sql_register.py`: `test_expected_schema_covers_all_code_columns`의 `required` 집합에 `"llm_backend", "llm_split_mode"` 추가하고 파일 끝에:

```python
def test_expected_schema_has_backend_columns():
    cols = EXPECTED_SCHEMA["serverSettings"]["columns"]
    assert cols["llm_backend"] == "TEXT NOT NULL DEFAULT 'auto'"
    assert cols["llm_split_mode"] == "TEXT NOT NULL DEFAULT 'layer'"
```

`tests/db/test_sql_filter.py`의 `test_save_command_roundtrips_settings`에 추가:

```python
    monkeypatch.setattr(server_config.LLM, "BACKEND", "cuda", raising=False)
    monkeypatch.setattr(server_config.LLM, "SPLIT_MODE", "row", raising=False)
    ...
    assert row["llm_backend"] == "cuda" and row["llm_split_mode"] == "row"
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/runtime/test_server_config.py tests/db -q`
Expected: FAIL — 컬럼/키 없음

- [ ] **Step 3: 구현**

`Core/runtime/server_config.py`:
- `class LLM` 로드 옵션 블록에:
  ```python
  BACKEND: str = "auto"       # llama-server 실행 백엔드: auto / vulkan / cuda (스펙 2026-09-07)
  SPLIT_MODE: str = "layer"   # 다중 GPU 분할: layer / row(텐서 병렬, CUDA + 2장 이상에서만 유효)
  ```
- `DB_TO_APPLY`에 `"llm_backend": "BACKEND", "llm_split_mode": "SPLIT_MODE",` (llm_gpu_split 줄 다음).
- `_apply`에서 `LLM.GPU_LAYERS = ...` 다음:
  ```python
  from Core.LlamaCpp import gpu_config as _gpu_config   # 파일 상단 import 블록에 둔다 (순환 없음: gpu_config는 무의존)
  LLM.BACKEND = _gpu_config.normalize_backend(data.get("BACKEND", "auto"))
  LLM.SPLIT_MODE = _gpu_config.normalize_split_mode(data.get("SPLIT_MODE", "layer"))
  ```
- `snapshot()`의 LLM 로드 옵션에 `"BACKEND": LLM.BACKEND, "SPLIT_MODE": LLM.SPLIT_MODE,` 추가.

`Core/db/sql_schema.py` serverSettings 컬럼(`llm_swa_full` 다음):
```python
            "llm_backend": "TEXT NOT NULL DEFAULT 'auto'",
            "llm_split_mode": "TEXT NOT NULL DEFAULT 'layer'",
```

`Core/db/sql_settings.py`: `SAVE_COLUMNS`의 `"llm_swa_full",` 뒤에 `"llm_backend", "llm_split_mode",`; `values` 튜플의 `1 if server_config.LLM.SWA_FULL else 0,` 뒤에
```python
            server_config.LLM.BACKEND,
            server_config.LLM.SPLIT_MODE,
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/runtime/test_server_config.py tests/db tests/manager/test_config_service.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/server_config.py OpenMascotAI_Server/Core/db/sql_schema.py OpenMascotAI_Server/Core/db/sql_settings.py OpenMascotAI_Server/tests/runtime/test_server_config.py OpenMascotAI_Server/tests/db/test_sql_register.py OpenMascotAI_Server/tests/db/test_sql_filter.py
git commit -m "feat(server): LLM.BACKEND(auto/vulkan/cuda)·LLM.SPLIT_MODE(layer/row) 설정 + DB 컬럼 llm_backend/llm_split_mode"
```

---

## Task 9: 기동 배선 — 결정·가시성 env·분할·폴백·ASR·컨셉 생성·상태

**Files:**
- Modify: `Core/manager/supervisor_launch.py`, `Core/manager/supervisor.py`, `Core/manager/concept_gen.py`
- Test: `tests/manager/test_supervisor.py`, `tests/manager/test_supervisor_launch_ctx.py`, `tests/manager/test_concept_gen.py`

- [ ] **Step 1: 기존 테스트 대역을 새 시그니처로 고친다**

`tests/manager/test_supervisor.py`:
- snapshot 등식 3곳(약 70·100·173행)의 기대 dict에 `"llm_backend": {"active": None, "label": "", "reason": ""}`를 추가한다.
- `_stub_llm_resolvers`의 resolve 스텁을 백엔드 인식형으로:
  ```python
    def fake_resolve_bin(base_dir, system=None, *, backend):
        if backend.name == "cuda":
            raise FileNotFoundError("CUDA 미설치")       # 결정이 늘 Vulkan이 되도록
        return ServerBinary(exe_path="X:/bin/llama-server.exe", bin_dir="X:/bin", env={}, backend=backend)

    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_server_binary", fake_resolve_bin)
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: [])
  ```
- `test_start_llm_binary_resolve_failure_aborts_with_diagnosis`의 `boom`을 `def boom(base_dir, system=None, *, backend): raise FileNotFoundError("아카이브가 없습니다")`로.

`tests/manager/test_concept_gen.py`의 `test_spawn_llama_uses_full_context_and_api_key`:
```python
    from Core.LlamaCpp.backends import VULKAN
    def fake_resolve(base, system=None, *, backend):
        if backend.name == "cuda":
            raise FileNotFoundError("없음")
        return SimpleNamespace(exe_path="llama-server.exe", bin_dir=str(tmp_path), env={}, backend=VULKAN)
    monkeypatch.setattr(binaries, "resolve_server_binary", fake_resolve)
    import Core.hardware.gpu_info as gpu_info
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
```

- [ ] **Step 2: 새 테스트 작성**

`tests/manager/test_supervisor_launch_ctx.py` 끝에:

```python
def test_split_mode_row_only_for_cuda_multi_gpu(monkeypatch, restore_config_after):
    _set_llm_config(monkeypatch, 4096)
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0,1")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "50,50")
    monkeypatch.setattr(server_config.LLM, "SPLIT_MODE", "row", raising=False)
    server_bin = SimpleNamespace(exe_path="D:/bin/llama-server.exe", bin_dir="D:/bin", env={})
    kw = dict(server_bin=server_bin, mmproj_path="D:/m/mmproj.gguf",
              lora_path="", mtp_path="", mtp_enabled=False, llm_api_key="k")
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    assert _pairs(args)["--split-mode"] == "row" and _pairs(args)["--main-gpu"] == "0"
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="vulkan", **kw)
    assert _pairs(args)["--split-mode"] == "layer" and "--main-gpu" not in args
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    assert _pairs(args)["--split-mode"] == "layer"
```

`tests/manager/test_supervisor.py` 끝에:

```python
# ── CUDA 백엔드 결정·폴백 (스펙 2026-09-07 §4-4) ──────────────────────────────
from Core.LlamaCpp.backends import VULKAN, cuda as _cuda_backend

NV = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE,
       "gpu_uuid": "aaaaaaaa-0000-0000-0000-000000000000", "gpu_driver_raw": 580 << 22}]


def _stub_both_backends(monkeypatch, lora_path: str = ""):
    """Vulkan·CUDA 둘 다 설치된 것처럼 스텁한다 (NVIDIA 1장, GPU_INDEX 0)."""
    def fake_resolve_bin(base_dir, system=None, *, backend):
        return ServerBinary(exe_path=f"X:/{backend.name}/llama-server.exe",
                            bin_dir=f"X:/{backend.name}", env={}, backend=backend)

    def fake_resolve(model_dir, mmproj_override, lora_override, stock_mode, mtp_path=""):
        return "mmproj.gguf", lora_path, mtp_path

    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_server_binary", fake_resolve_bin)
    monkeypatch.setattr("Core.manager.supervisor_launch.resolve_model_files", fake_resolve)
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: NV)
    monkeypatch.setattr("Core.manager.supervisor_launch.platform.system", lambda: "Windows")
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "100")
    monkeypatch.setattr(server_config.LLM, "LOCATION", "D:/m")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "model.gguf")


async def _start_llm_only(sup, monkeypatch):
    """_start_llm만 돌린다 (TTS/ASR/Main 생략)."""
    env, env_llm = {}, {}
    return await sup._start_llm(env, env_llm)


def test_auto_picks_cuda_and_passes_uuid_visibility(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        monkeypatch.setattr("Core.manager.supervisor_launch.CUDA_FALLBACK_GRACE_S", 0.0)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        async def survived(grace_s):
            return None
        monkeypatch.setattr(sup, "_llm_exited_early", survived)

        assert await _start_llm_only(sup, monkeypatch) is True
        assert len(calls) == 1
        assert calls[0]["program"] == "X:/cuda/llama-server.exe"
        assert calls[0]["env"]["CUDA_VISIBLE_DEVICES"] == "GPU-aaaaaaaa-0000-0000-0000-000000000000"
        assert "GGML_VK_VISIBLE_DEVICES" not in calls[0]["env"]
        snap = sup.snapshot()
        assert snap["llm_backend"] == {"active": "cuda", "label": "CUDA 13.3", "reason": "자동"}
    asyncio.run(run())


def test_auto_falls_back_to_vulkan_once_when_cuda_dies_early(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        outcomes = iter(["cudart64_13.dll을 찾을 수 없습니다", None])

        async def exited(grace_s):
            return next(outcomes)
        monkeypatch.setattr(sup, "_llm_exited_early", exited)

        with _capture_system_log() as records:
            assert await _start_llm_only(sup, monkeypatch) is True
        assert [c["program"] for c in calls] == ["X:/cuda/llama-server.exe", "X:/vulkan/llama-server.exe"]
        assert "CUDA_VISIBLE_DEVICES" not in calls[1]["env"]
        assert calls[1]["env"]["GGML_VK_VISIBLE_DEVICES"] == "0"
        snap = sup.snapshot()["llm_backend"]
        assert snap["active"] == "vulkan" and snap["reason"].startswith("CUDA 실패로 폴백: cudart64_13.dll")
        assert any("Vulkan으로 재시도" in m for m in _messages(records))
        assert sup._llm_fallback_pending is False
    asyncio.run(run())


def test_forced_cuda_does_not_fall_back(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "cuda", raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        async def never(grace_s):
            raise AssertionError("강제 CUDA는 조기 종료 판정을 하지 않는다")
        monkeypatch.setattr(sup, "_llm_exited_early", never)

        assert await _start_llm_only(sup, monkeypatch) is True
        assert len(calls) == 1 and calls[0]["program"] == "X:/cuda/llama-server.exe"
        assert sup.snapshot()["llm_backend"]["reason"] == "설정"
    asyncio.run(run())


def test_forced_cuda_with_mixed_gpus_fails_with_diagnosis(monkeypatch):
    async def run():
        _stub_both_backends(monkeypatch)
        mixed = NV + [{"gpu_id": 1, "gpu_name": "RX", "gpu_vendor_id": 0x1002, "gpu_uuid": None}]
        monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: mixed)
        monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0,1")
        monkeypatch.setattr(server_config.LLM, "BACKEND", "cuda", raising=False)
        _port_stubs(monkeypatch, free=True)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)
        with _capture_system_log() as records:
            assert await _start_llm_only(sup, monkeypatch) is False
        assert calls == []
        msgs = _messages(records)
        assert any("[진단] 원인: llama-server 바이너리 준비 실패 — CUDA는 NVIDIA GPU만" in m for m in msgs)
        assert sup.snapshot()["overall"] == "오류 발생"
    asyncio.run(run())


def test_on_finished_ignores_llm_exit_while_fallback_pending(monkeypatch):
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        sup._llm_fallback_pending = True
        before = sup.snapshot()
        await sup._on_finished("llm", 3, sup._generation)
        assert sup.snapshot() == before        # 상태 불변 — 폴백 절차가 처리한다
    asyncio.run(run())


def test_asr_reuses_llm_backend_decision(monkeypatch, tmp_path):
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "auto", raising=False)
        monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", 0)
        monkeypatch.setattr(server_config.ASR, "ASR_MODEL", "0.6b")
        model = tmp_path / "a.gguf"
        mmproj = tmp_path / "b.gguf"
        model.write_text("m")
        mmproj.write_text("p")
        monkeypatch.setattr("Core.ai.asr.model_paths", lambda m: (str(model), str(mmproj)))
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        async def survived(grace_s):
            return None
        monkeypatch.setattr(sup, "_llm_exited_early", survived)

        assert await _start_llm_only(sup, monkeypatch) is True
        assert await sup._start_asr({}) is True
        asr = [c for c in calls if c["name"] == "asr"][0]
        assert asr["program"] == "X:/cuda/llama-server.exe"
        assert asr["env"]["CUDA_VISIBLE_DEVICES"].startswith("GPU-")
    asyncio.run(run())
```

(`_capture_system_log`·`_messages`는 파일에 이미 있는 헬퍼다.)

- [ ] **Step 3: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_supervisor.py tests/manager/test_supervisor_launch_ctx.py tests/manager/test_concept_gen.py -q`
Expected: FAIL — `backend_name` 인자 없음, `llm_backend` 키 없음, `_llm_exited_early` 없음

- [ ] **Step 4: 구현 — supervisor.py**

`Supervisor.__init__`(세대 카운터 근처)에:

```python
        # LLM 백엔드 결정 (스펙 2026-09-07) — ASR·컨셉 생성·상태 표시가 재사용한다
        self.llm_backend_decision = None
        self._llm_gpus: list = []
        # CUDA 자동 모드 기동 판정 창 — True인 동안 LLM 종료는 폴백 절차가 처리한다
        self._llm_fallback_pending = False
```

`snapshot()`:

```python
    def snapshot(self) -> dict:
        return {"overall": self._overall, **self._service,
                "error_hint": self._error_hint, "running": self.procs["main"].alive,
                "llm_backend": self._llm_backend_payload()}

    def _llm_backend_payload(self) -> dict:
        d = self.llm_backend_decision
        if d is None:
            return {"active": None, "label": "", "reason": ""}
        return {"active": d.backend.name, "label": d.backend.label, "reason": d.reason}
```

`_on_finished`의 세대 검사 직후, `logger.info(f"{prefix} 종료됨 ...")` 앞에:

```python
        if name == "llm" and self._llm_fallback_pending and not self._intentional_stop:
            logger.info(f"{prefix} 종료됨 (code={code}) — CUDA 기동 판정 중: 폴백 절차가 처리합니다")
            return
```

`_stop_locked` 시작부에 `self._llm_fallback_pending = False`를 넣어 정지 중 판정 창을 닫는다.

- [ ] **Step 5: 구현 — supervisor_launch.py**

import 블록:

```python
from Core.LlamaCpp import backend_select, gpu_config
from Core.LlamaCpp.backend_select import BackendDecision
from Core.LlamaCpp.binaries import ServerBinary, resolve_server_binary
```

모듈 상수:

```python
# CUDA 자동 모드: 기동 후 이 시간 안에 프로세스가 죽으면 초기화 실패(DLL·드라이버·혼합)로 보고
# Vulkan으로 1회 재시도한다. 모델 로드는 이보다 오래 걸려도 프로세스는 살아 있으므로 영향 없다.
CUDA_FALLBACK_GRACE_S = 10.0
```

`_start_llm` 전체 교체:

```python
    async def _start_llm(self, env: dict, env_llm: dict) -> bool:
        """LLM 서버 기동 (프리빌드 llama.cpp llama-server, Vulkan 또는 CUDA).

        env(메인용)에는 LLAMA_API_KEY를 채운다. env_llm은 기동 env의 바탕이며 시도마다
        사본에 GPU 가시성·라이브러리 경로를 얹는다.

        단계: 백엔드 결정(_decide_llm_backend) → 모델 파일 검증(_resolve_llm_models)
        → 기동 인자/cwd 구성(_build_llm_invocation) → 프로세스 기동 →
        (자동 CUDA) 조기 종료 판정 → 실패 시 Vulkan 1회 재시도.
        """
        self._set_service("llm", "booting")
        decision = await self._decide_llm_backend()
        if decision is None:
            return False

        resolved = self._resolve_llm_models()
        if resolved is None:
            return False
        mmproj_path, lora_path, mtp_path, mtp_enabled = resolved

        llm_api_key = secrets.token_hex(32)
        env["LLAMA_API_KEY"] = llm_api_key

        while True:
            self.llm_backend_decision = decision
            server_bin = decision.binary
            llama_args, llm_cwd = self._build_llm_invocation(
                server_bin=server_bin, mmproj_path=mmproj_path, lora_path=lora_path,
                mtp_path=mtp_path, mtp_enabled=mtp_enabled, llm_api_key=llm_api_key,
                backend_name=decision.backend.name)
            attempt_env = dict(env_llm)
            attempt_env.update(backend_select.visibility_env(
                decision, str(server_config.LLM.GPU_INDEX), self._llm_gpus))
            for key, value in server_bin.env.items():
                prev = attempt_env.get(key, "")
                attempt_env[key] = value + (os.pathsep + prev if prev else "")

            log_args = ["****" if a == llm_api_key else a for a in llama_args]
            logger.info(f"LLM 시작 [{decision.backend.label} · {decision.reason}]: "
                        f"{server_bin.exe_path} {' '.join(log_args)}")
            self._llm_fallback_pending = decision.fallback_allowed
            if not await self._spawn("llm", server_bin.exe_path, llama_args, llm_cwd, attempt_env):
                self._llm_fallback_pending = False
                return False
            if not decision.fallback_allowed:
                break
            cause = await self._llm_exited_early(CUDA_FALLBACK_GRACE_S)
            self._llm_fallback_pending = False
            if cause is None:
                break
            logger.warning(f"[LLM] CUDA 기동 실패 — Vulkan으로 재시도합니다 ({cause})")
            decision = backend_select.fallback_to_vulkan(decision, decision.vulkan_binary, cause)
            if decision.error:
                self._fail_llm_binary(decision.error)
                return False

        self._publish()      # llm_backend 스냅샷 갱신
        logger.info(f"[LLM] 프로세스 시작됨 ({decision.backend.label})")
        return True

    async def _decide_llm_backend(self) -> BackendDecision | None:
        """설치 바이너리(Vulkan·CUDA)를 준비하고 백엔드를 결정한다 — 실패 시 [진단] 로그 후 None."""
        logger.info("llama-server 바이너리 준비 중... (수동으로 아카이브만 둔 경우 첫 기동 시 해제로 수십 초 걸릴 수 있습니다)")
        base_dir = os.path.join(self.workdir, "Lib", "LlamaCpp")
        try:
            self._llm_gpus = await asyncio.to_thread(gpu_info.get_all_vram_info)
            decision = await asyncio.to_thread(
                backend_select.decide, base_dir, platform.system(),
                str(getattr(server_config.LLM, "BACKEND", "auto")),
                str(server_config.LLM.GPU_INDEX), self._llm_gpus, resolve_server_binary)
        except Exception as e:
            self._fail_llm_binary(str(e))
            return None
        if decision.error:
            self._fail_llm_binary(decision.error)
            return None
        return decision

    def _fail_llm_binary(self, cause: str) -> None:
        logger.error("❌ LLM 서버 시작 실패")
        logger.error(f"[진단] 원인: llama-server 바이너리 준비 실패 — {cause}")
        logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 다시 다운로드하거나 LLM 탭의 실행 백엔드를 확인하세요")
        self._mark_error_hint()
        self._set_overall("오류 발생")

    async def _llm_exited_early(self, grace_s: float) -> str | None:
        """grace_s 동안 LLM 프로세스가 죽으면 원인 한 줄(마지막 출력 또는 종료 코드)을, 살아남으면 None."""
        mp = self.procs["llm"]
        loop = asyncio.get_running_loop()
        deadline = loop.time() + grace_s
        while True:
            if not mp.alive:
                rc = await mp.wait()
                lines = [ln.strip() for ln in list(mp.pipeline.recent) if ln.strip()]
                return (lines[-1][:160] if lines else f"exit code={rc}")
            if loop.time() >= deadline:
                return None
            await asyncio.sleep(0.25)
```

`_resolve_llm_binary` 메서드는 삭제한다(호출부가 사라진다).

`_build_llm_invocation` 시그니처에 `backend_name: str = "vulkan"`을 추가하고 `split_mode = "layer"` 고정 부분을 교체:

```python
        # 분할 모드: row(텐서 병렬)는 CUDA + 활성 GPU 2장 이상에서만 — Vulkan은 row 분할(split buffer)
        # 미구현으로 즉사한다(RTX 3090 x2 실사례 "does not support split buffers"). 스펙 2026-09-07 §4-3.
        active_count = len([t for t in str(server_config.LLM.GPU_INDEX).split(",") if t.strip().isdigit()])
        wanted = gpu_config.normalize_split_mode(getattr(server_config.LLM, "SPLIT_MODE", "layer"))
        split_mode = gpu_config.effective_split_mode(wanted, backend_name, active_count)
        if wanted == "row" and split_mode != "row":
            logger.warning("row 분할은 CUDA + GPU 2장 이상에서만 지원 — layer로 실행합니다")
        main_gpu = 0 if split_mode == "row" else None
```

`build_server_args(...)` 호출에 `main_gpu=main_gpu,`를 추가한다.

`_start_asr`의 바이너리·env 부분 교체:

```python
        decision = self.llm_backend_decision
        if decision is None or decision.binary is None:
            logger.error("❌ ASR 서버 시작 실패")
            logger.error("[진단] 원인: LLM 백엔드 결정 없음 — LLM이 먼저 기동되어야 합니다")
            self._mark_error_hint()
            self._set_overall("오류 발생")
            await self._error_teardown_locked()
            return False
        server_bin = decision.binary   # LLM과 같은 백엔드·프리빌드 재사용
        ...
        # GPU 지정: LLM과 같은 백엔드의 가시성 env (자식 프로세스별 사본이라 충돌 없음)
        env_asr = dict(env_base)
        asr_idx = int(server_config.ASR.ASR_GPU_INDEX)
        if asr_idx >= 0:
            try:
                env_asr.update(backend_select.visibility_env(decision, str(asr_idx), self._llm_gpus))
            except ValueError as e:
                logger.warning(f"ASR 지정 GPU(gpu_id={asr_idx})를 {decision.backend.label}에서 쓸 수 없어 "
                               f"기본 GPU로 기동합니다 ({e})")
        for key, value in server_bin.env.items():
            ...
```

- [ ] **Step 6: 구현 — concept_gen.py**

`_spawn_llama`의 바이너리 준비와 env 조립을 교체:

```python
    import platform
    import Core.hardware.gpu_info as gpu_info
    from Core.LlamaCpp import backend_select, binaries
    from Core.LlamaCpp.server_args import build_server_args, llm_total_context, resolve_model_files
    from Core.runtime.process_utils import force_free_port, is_port_free

    workdir = os.getcwd()
    try:
        gpus = await asyncio.to_thread(gpu_info.get_all_vram_info)
        decision = await asyncio.to_thread(
            backend_select.decide, os.path.join(workdir, "Lib", "LlamaCpp"), platform.system(),
            str(getattr(server_config.LLM, "BACKEND", "auto")), str(server_config.LLM.GPU_INDEX),
            gpus, binaries.resolve_server_binary)
    except Exception as e:
        raise ConceptGenError(f"llama-server 바이너리 준비 실패 — {e}")
    if decision.error:
        raise ConceptGenError(f"llama-server 바이너리 준비 실패 — {decision.error}")
    server_bin = decision.binary
    ...
    env = dict(os.environ)
    # 임시 구성은 폴백하지 않는다 — 실패하면 사용자에게 바로 알린다 (스펙 §4-5)
    env.update(backend_select.visibility_env(decision, str(server_config.LLM.GPU_INDEX), gpus))
    for key, value in server_bin.env.items():
        ...
    logger.info(f"컨셉 생성용 llama-server 임시 기동 [{decision.backend.label}]: {server_bin.exe_path}")
```

- [ ] **Step 7: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager -q`
Expected: PASS

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/supervisor_launch.py OpenMascotAI_Server/Core/manager/supervisor.py OpenMascotAI_Server/Core/manager/concept_gen.py OpenMascotAI_Server/tests/manager/test_supervisor.py OpenMascotAI_Server/tests/manager/test_supervisor_launch_ctx.py OpenMascotAI_Server/tests/manager/test_concept_gen.py
git commit -m "feat(server): LLM 기동에 백엔드 결정·UUID 가시성·row 분할·자동 모드 Vulkan 폴백 배선 — ASR·컨셉 생성 결정 공유, 상태 llm_backend"
```

---

## Task 10: 기동 실패 진단 규칙

**Files:**
- Modify: `Core/runtime/failure_diagnosis.py`
- Test: `tests/runtime/test_failure_diagnosis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`test_diagnose_matches_signatures`의 parametrize 목록에 추가:

```python
    ("ggml_cuda_init: failed to load cudart64_13.dll",
     "CUDA 런타임 DLL", "llama.cpp (CUDA)"),
    ("cuBLAS error: cublasLt64_12.dll not found",
     "CUDA 런타임 DLL", "llama.cpp (CUDA)"),
    ("ggml_cuda_init: CUDA driver version is insufficient for CUDA runtime version",
     "드라이버", "Vulkan"),
    ("ggml_backend_cuda_split_buffer: backend does not support split buffers",
     "행 분할", "레이어"),
```

그리고 OOM 우선순위 회귀 가드:

```python
def test_cuda_oom_still_diagnosed_as_memory():
    d = diagnose("LLM", 1, ["ggml_cuda_init: CUDA out of memory"])
    assert "메모리 부족" in d.summary
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/runtime/test_failure_diagnosis.py -q`
Expected: FAIL (신규 4건)

- [ ] **Step 3: 구현**

`_RULES`에서 "GPU/메모리 부족" 규칙 다음, "LLM 모델 로드 실패" 규칙 앞에 삽입:

```python
    (_rx(r"cudart64_\d+\.dll", r"cublas(?:lt)?64_\d+\.dll", r"failed to load.*ggml-cuda"),
     "CUDA 런타임 DLL 누락",
     "CUDA 런타임 DLL을 찾지 못했습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 다시 받으세요"),
    (_rx(r"cuda driver version is insufficient", r"cudaErrorInsufficientDriver",
         r"no cuda-capable device is detected"),
     "NVIDIA 드라이버가 CUDA 빌드보다 오래됨",
     "드라이버를 업데이트하거나 LLM 탭에서 실행 백엔드를 Vulkan으로 바꾸세요"),
    (_rx(r"does not support split buffers"),
     "현재 백엔드는 행 분할(텐서 병렬)을 지원하지 않음",
     "LLM 탭에서 분할 방식을 레이어로 바꾸세요"),
```

`_EXIT_CODES[0xC0000135]`의 안내를 `"VC++ 재배포 패키지를 설치하거나 필수 파일을 다시 다운로드하세요 (CUDA 백엔드면 라이브러리 탭에서 llama.cpp (CUDA) 재다운로드)"`로 바꾼다.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/runtime/test_failure_diagnosis.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/failure_diagnosis.py OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py
git commit -m "feat(server): CUDA 기동 실패 진단 규칙 — cudart DLL 누락·드라이버 부족·split buffers"
```

---

## Task 11: 관리 API 상태 페이로드

**Files:**
- Modify: `Core/manager/routes/system.py`
- Test: `tests/manager/test_manager_app.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`test_state_endpoint`에 추가:

```python
        assert body["cuda_supported"] == (body["platform"] == "Windows")
        assert body["cuda_availability"] == {"version": None, "reason": "NVIDIA GPU 없음"}
        assert body["llama_installed_builds"] == {"vulkan": None, "cuda": None, "cuda_version": ""}
        assert body["status"]["llm_backend"] == {"active": None, "label": "", "reason": ""}
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_manager_app.py::test_state_endpoint -q`
Expected: FAIL — 키 없음

- [ ] **Step 3: 구현**

`Core/manager/routes/system.py`:

```python
from Core.hardware import nvidia_driver
...
    @router.get("/api/state")
    async def get_state():
        infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
        builds = await asyncio.to_thread(downloads.llama_installed_builds)
        avail = nvidia_driver.cuda_availability(infos)
        return {
            "status": supervisor.snapshot(),
            "downloads": downloads.snapshot(),
            "gpu": ctx.gpu_payload(infos),
            "llama_installed_build": builds["vulkan"],     # 기존 호환 (Vulkan)
            "llama_installed_builds": builds,
            "cuda_supported": platform.system() == "Windows",
            "cuda_availability": {"version": avail.version, "reason": avail.reason},
            "cpu_count": os.cpu_count(),
            "platform": platform.system(),
            "version": __version__,
            "update": update_service.snapshot(),
            "lora_items": lora_items_payload(),
        }
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python.exe -m pytest tests/manager/test_manager_app.py -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/routes/system.py OpenMascotAI_Server/tests/manager/test_manager_app.py
git commit -m "feat(server): /api/state에 cuda_supported·cuda_availability·llama_installed_builds 추가"
```

---

## Task 12: 웹 UI — 백엔드·분할 드롭다운, CUDA 행, 상태 라벨

**Files:**
- Modify: `Ui/web/js/tabs/llm.js`, `Ui/web/js/tabs/llm/gpu.js`, `Ui/web/js/tabs/library.js`, `Ui/web/js/tabs/monitoring.js`
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_web_ui_static.py` 끝에:

```python
def test_llm_tab_has_backend_and_split_mode_controls():
    src = _read("tabs/llm.js")
    for needle in ('id="llm-backend"', 'value="auto"', 'value="vulkan"', 'value="cuda"',
                   'id="llm-split-mode"', 'value="layer"', 'value="row"',
                   "BACKEND:", "SPLIT_MODE:", 'has("BACKEND")', 'has("SPLIT_MODE")',
                   "cuda_supported", "llm-backend-active", 'on("status"'):
        assert needle in src, f"{needle} 누락"


def test_gpu_module_exposes_nvidia_selection_helpers():
    src = _read("tabs/llm/gpu.js")
    for needle in ("export function checkedGpus", "export function allCheckedNvidia",
                   "0x10DE", "onSelectionChanged"):
        assert needle in src, f"{needle} 누락"


def test_library_tab_has_cuda_row():
    src = _read("tabs/library.js")
    for needle in ('"LlamaCppCuda"', "llama_installed_builds", "cuda_availability",
                   "setLlamaTitles", "llama.cpp (CUDA"):
        assert needle in src, f"{needle} 누락"


def test_monitoring_tab_shows_llm_backend_label():
    src = _read("tabs/monitoring.js")
    assert 'id="st-llm-backend"' in src and "llm_backend" in src
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python.exe -m pytest tests/test_web_ui_static.py -q`
Expected: FAIL (신규 4건)

- [ ] **Step 3: 구현 — gpu.js**

`Ui/web/js/tabs/llm/gpu.js`에 추가·수정:

```js
const NVIDIA_VENDOR_ID = 0x10DE;
let selectionListener = null;   // 체크박스 변경 시 llm.js가 드롭다운 활성 상태를 다시 계산한다

export function onSelectionChanged(fn) { selectionListener = fn; }

function notifySelection() { if (selectionListener) selectionListener(); }

// 체크된 GPU의 gpu_info 항목 목록 (슬롯 순서)
export function checkedGpus() {
  const out = [];
  gpuList.forEach((gpu, slot) => {
    const chk = slot < GPU_SLOTS ? document.getElementById(`llm-gpu-chk-${slot}`) : null;
    if (chk && !chk.disabled && chk.checked) out.push(gpu);
  });
  return out;
}

// 체크된 GPU가 1장 이상이고 전부 NVIDIA인가 — 백엔드 자동 판정과 같은 규칙 (backend_select.select_backend)
export function allCheckedNvidia() {
  const list = checkedGpus();
  return list.length > 0 && list.every((g) => Number(g.gpu_vendor_id) === NVIDIA_VENDOR_ID);
}
```

`onGpuCheckboxChanged` 끝에 `notifySelection();`를, `renderGpuSlots`와 `applyGpuConfig` 끝에도 `notifySelection();`를 추가한다.

- [ ] **Step 4: 구현 — llm.js**

`init(state)`에서 GPU 카드를 다음으로 교체:

```js
    <div class="card">
      <div class="row"><h3>GPU</h3>
        <span id="llm-backend-active" class="muted"></span></div>
      <div class="row">
        <div class="field" title="자동: 선택 GPU가 전부 NVIDIA이고 llama.cpp (CUDA)가 설치돼 있으면 CUDA, 아니면 Vulkan. CUDA 기동에 실패하면 자동 모드에서만 Vulkan으로 한 번 재시도합니다.">
          <label>실행 백엔드</label>
          <select id="llm-backend">
            <option value="auto">자동</option>
            <option value="vulkan">Vulkan</option>
            <option value="cuda">CUDA</option>
          </select></div>
        <div class="field" title="행 분할(텐서 병렬)은 CUDA + GPU 2장 이상에서만. PCIe 환경에서는 프롬프트 처리는 빨라지고 토큰 생성은 느려질 수 있습니다.">
          <label>다중 GPU 분할 방식</label>
          <select id="llm-split-mode">
            <option value="layer">레이어 분할</option>
            <option value="row">행 분할(텐서 병렬)</option>
          </select></div>
        <span id="llm-backend-note" class="muted"></span>
      </div>
      <div id="llm-gpu-slots">${gpu.gpuSlotsHtml()}</div>
    </div>`;
```

`init` 끝부분(이벤트 배선):

```js
  cudaSupported = Boolean(state && state.cuda_supported);
  installedBuilds = (state && state.llama_installed_builds) || {};
  const backendSel = document.getElementById("llm-backend");
  const cudaOpt = backendSel.querySelector('option[value="cuda"]');
  if (!cudaSupported) { cudaOpt.disabled = true; cudaOpt.title = "이 OS는 Vulkan만 지원"; }
  backendSel.addEventListener("change", updateBackendControls);
  gpu.onSelectionChanged(updateBackendControls);
  on("status", (s) => applyBackendStatus(s));
  on("download_progress", (p) => { if (p && p.key === "LlamaCppCuda" && p.done) refreshInstalledBuilds(); });
  applyBackendStatus(state && state.status);
  updateBackendControls();
```

모듈 상단 상태와 헬퍼:

```js
let cudaSupported = false;
let installedBuilds = {};

// 백엔드·분할 드롭다운의 활성 상태와 안내문을 현재 선택으로 다시 계산한다 (스펙 2026-09-07 §5-2)
function updateBackendControls() {
  const backend = document.getElementById("llm-backend").value;
  const split = document.getElementById("llm-split-mode");
  const note = document.getElementById("llm-backend-note");
  const cudaLike = backend === "cuda" || (backend === "auto" && gpu.allCheckedNvidia());
  const count = gpu.checkedGpus().length;
  let reason = "";
  if (!cudaLike) reason = "Vulkan은 미지원";
  else if (count < 2) reason = "GPU 2장 이상 필요";
  split.disabled = Boolean(reason);
  split.title = reason;
  if (backend === "cuda" && cudaSupported && !installedBuilds.cuda) {
    note.textContent = "라이브러리 탭에서 llama.cpp (CUDA)를 받으세요. 재시작 후 반영됩니다";
  } else {
    note.textContent = reason ? `행 분할: ${reason}` : "";
  }
}

// ws "status" — 실행 중인 백엔드 표시 (LLM이 내려가 있으면 비운다)
function applyBackendStatus(s) {
  const el = document.getElementById("llm-backend-active");
  if (!el) return;
  const b = s && s.llm_backend;
  if (!b || !b.active || s.llm === "stopped" || s.llm === "error") { el.textContent = ""; return; }
  el.textContent = `실행 중: ${b.label} (${b.reason})`;
}

async function refreshInstalledBuilds() {
  try {
    const st = await api.get("/api/state");
    installedBuilds = (st && st.llama_installed_builds) || {};
    updateBackendControls();
  } catch (err) { log(`[llama.cpp] 설치 상태 재조회 실패: ${err.message}`, "log-error"); }
}
```

(`api`는 `import { api } from "../api.js";`, `log`는 `import { appendLog } from "./monitoring.js";`로 `function log(message, css = "log-info") { appendLog({ channel: "system", css, message }); }` — llm.js에 이미 같은 import가 없으면 추가한다.)

`applyConfig`:

```js
  if (has("BACKEND")) { setSelect("llm-backend", data.BACKEND); }
  if (has("SPLIT_MODE")) { setSelect("llm-split-mode", data.SPLIT_MODE); }
  gpu.applyGpuConfig(data);
  updateBackendControls();
```

`collectConfig` 반환 객체에:

```js
    BACKEND: document.getElementById("llm-backend").value,
    SPLIT_MODE: document.getElementById("llm-split-mode").value,
```

- [ ] **Step 5: 구현 — library.js**

```js
const ESSENTIAL_KEYS = ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"];
```

`setLlamaTitle` 호출 2곳을 `setLlamaTitles(state)`로 바꾸고 함수 교체:

```js
// ── llama.cpp 행 제목 규칙 — Vulkan은 기존 규칙, CUDA는 설치 빌드·판정 버전·불가 사유 (스펙 2026-09-07 §3-5)
function setLlamaTitles(state) {
  const builds = (state && state.llama_installed_builds) || {};
  const vk = builds.vulkan || (state && state.llama_installed_build);
  setTitle("LlamaCpp", vk
    ? `llama.cpp (Vulkan) — ${vk} 설치됨`
    : "llama.cpp (Vulkan) — 항상 최신 버전을 받습니다");
  const avail = (state && state.cuda_availability) || {};
  if (builds.cuda) {
    setTitle("LlamaCppCuda", `llama.cpp (CUDA ${builds.cuda_version}) — ${builds.cuda} 설치됨`);
  } else if (avail.version) {
    setTitle("LlamaCppCuda", `llama.cpp (CUDA ${avail.version}) — 선택 · NVIDIA 전용, 항상 최신 버전을 받습니다`);
  } else {
    setTitle("LlamaCppCuda", `llama.cpp (CUDA) — ${avail.reason || "사용 불가"}`);
  }
}

async function refreshLlamaTitle() {
  try {
    const state = await api.get("/api/state");
    setLlamaTitles(state);
  } catch (err) {
    log(`[llama.cpp] 설치 상태 재조회 실패: ${err.message}`, "log-error");
  }
}
```

`init`의 제목 루프에서 `if (key === "LlamaCpp") continue;`를 `if (key === "LlamaCpp" || key === "LlamaCppCuda") continue;`로. `onDownloadProgress`의 트리거를 `(payload.key === "LlamaCpp" || payload.key === "LlamaCppCuda")`로.

- [ ] **Step 6: 구현 — monitoring.js**

상태 행: `<span>LLM <b id="st-llm" class="st-stopped">■</b> <span id="st-llm-backend" class="muted"></span></span>`

`applyStatus(s)` 끝에:

```js
  const lb = document.getElementById("st-llm-backend");
  const b = s.llm_backend;
  lb.textContent = (b && b.active && s.llm !== "stopped" && s.llm !== "error")
    ? `${b.label}${b.reason && b.reason !== "설정" && b.reason !== "자동" ? " · " + b.reason : ""}`
    : "";
```

- [ ] **Step 7: 통과 확인 + 브라우저 스모크**

Run: `venv/Scripts/python.exe -m pytest tests/test_web_ui_static.py -q`
Expected: PASS

관리 UI를 띄워(`venv/Scripts/python.exe openmascotai.py` 또는 기존 실행 방식) LLM 탭에 드롭다운 둘이 보이고, GPU 체크박스를 바꾸면 분할 드롭다운 활성이 바뀌며, 라이브러리 탭에 "llama.cpp (CUDA …)" 행이 뜨는지 확인한다. 콘솔 오류가 없어야 한다.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js OpenMascotAI_Server/Ui/web/js/tabs/library.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/tests/test_web_ui_static.py
git commit -m "feat(web): LLM 탭 실행 백엔드·분할 방식 드롭다운, 라이브러리 llama.cpp (CUDA) 행, 실행 백엔드 상태 라벨"
```

---

## Task 13: 전체 검증·스펙 정합·문서

**Files:**
- Modify: `docs/superpowers/specs/2026-09-07-cuda-backend-option-design.md` (§3-4 cudart 파일명), `OpenMascotAI_Server/README.md`(필수 파일 목록에 CUDA 한 줄)

- [ ] **Step 1: 전체 테스트**

Run: `venv/Scripts/python.exe -m pytest tests -q -x`
Expected: 전부 PASS. 실패가 있으면 해당 태스크로 돌아가 고친다.

- [ ] **Step 2: 스펙 정합**

스펙 §3-4의 "cudart zip은 `Lib/LlamaCpp/cudart-<버전>.zip`으로 한 번 받아 두고" 문장을 "cudart zip은 릴리즈 파일명 그대로(`Lib/LlamaCpp/cudart-llama-bin-win-cuda-<버전>-x64.zip`) 한 번 받아 두고"로 고친다(구현이 파일명을 유지한다). §4-1 결정 객체 설명에 `vulkan_binary` 필드를 한 줄 추가한다.

- [ ] **Step 3: README**

`OpenMascotAI_Server/README.md`의 필수 파일/라이브러리 설명에 "llama.cpp (CUDA): Windows + NVIDIA 전용 선택 항목. 드라이버 580 이상은 CUDA 13.3, 528 이상은 12.4를 자동 선택. LLM 탭 실행 백엔드 자동/Vulkan/CUDA, 다중 GPU 분할 방식 레이어/행" 한 단락을 추가한다.

- [ ] **Step 4: 실측 준비 안내**

스펙 §7-2 실측 체크리스트를 사용자에게 전달한다. 특히 1번(UUID 동일성)은 첫 CUDA 기동 로그의 장치명과 `nvidia-smi -L`의 UUID를 대조하면 된다.

- [ ] **Step 5: 커밋**

```bash
git add docs/superpowers/specs/2026-09-07-cuda-backend-option-design.md OpenMascotAI_Server/README.md
git commit -m "docs: CUDA 백엔드 스펙 정합(cudart 파일명·vulkan_binary) + README 필수 파일 안내"
```

---

## 자기 검토 메모

- **스펙 커버리지**: §3-1 Task 1 / §3-2 Task 3 / §3-3 Task 2 / §3-4 Task 4 / §3-5 Task 5·6 / §4-1~4-2 Task 7 / §4-3 Task 7·9 / §4-4 Task 9 / §4-5 Task 9 / §5-1 Task 8 / §5-2~5-3 Task 11·12 / §5-4 Task 10 / §7-1 각 태스크 테스트 / §7-2 Task 13 안내.
- **시그니처 일관성(구현 확정본)**: `resolve_server_binary(base_dir, system=None, *, backend)`, `install_from_archive(base_dir, archive_path, system=None, *, backend, companion_path="")`, `find_installed(base_dir, system, backend)`, `find_installed_exe(base_dir, system, backend)`(표시용 — 완전 해제본만), `cleanup_old_builds(base_dir, keep_build, backend)`, `select_backend(setting, gpus, installed, system, errors=None)`, `decide(base_dir, system, setting, gpu_index_csv, all_gpus, resolve)`, `visibility_env(decision, gpu_index_csv, all_gpus)`, `apply_backend_env(base_env, decision, gpu_index_csv, all_gpus, server_bin)`(LLM·ASR·컨셉 생성 공용 env 조립), `fallback_to_vulkan(decision, cause)`(Vulkan 바이너리는 `decision.vulkan_binary`에서 온다 — 인자로 받지 않는다), `effective_split_mode(setting, backend_name, active_gpu_count)`, `build_server_args(..., main_gpu=None)`, `_build_llm_invocation(..., backend_name="vulkan")`, `DownloadManager(bus, save_dir, gpus=None)`, `build_essential_registry(system=None, gpus=None)`, `log_essential_check(gpus=None)`, `CudaReleaseJob(bus, key, save_dir, *, url_provider, cudart_url_provider, on_complete, already_installed)`.
  - `DownloadManager` / `build_essential_registry` / `log_essential_check`의 `gpus=None`은 모두 "NVIDIA 없음"으로 취급한다(CUDA 항목 비활성). `Core/manager/app.py`가 `startup_gpus`를 한 번 열거해 셋에 같은 목록을 넘긴다 — `gpu_info` 단일 스레드 계약.
  - `BackendDecision`은 스펙의 5필드에 `vulkan_binary`(폴백용 — `resolve` 재호출 방지)와 `gpus`(해석된 선택 GPU 튜플)가 더 붙었다.
- **스펙과의 차이(의도적)**: cudart 보관 파일명은 릴리즈 원본명 유지(Task 13에서 스펙 반영). `LatestRelease`는 dict 대신 기존 필드 + `cuda_urls`/`cudart_urls`로 호환 유지.
- **Task 13에서 스펙에 되반영한 항목**: 드라이버 임계 `(580,88)`/`(528,33)` 튜플 비교, `CudaAvailability.driver_major/minor`, `gpu_uuid`가 0/부재면 `None`, cudart 원본 파일명 보관·멱등 설치·손상 파일 지목, 진행률 파일별(합산 아님)·cudart URL 선확정, `.part` 백엔드별 판정·CUDA 건너뜀 INFO 로그, `select_backend`의 UUID 규칙과 오류 사유 부착 위치, `apply_backend_env`·`VISIBILITY_KEYS`, ASR의 NVIDIA 확인, 폴백의 시도 토큰(`_llm_attempt`)·`_drain_reader` 직렬화·링버퍼 리셋·유예 10초, 상태 페이로드의 중첩 `llm_backend`, `/api/state` 필드, 진단 규칙 2건 추가.
