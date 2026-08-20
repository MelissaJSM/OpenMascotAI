# GPU 목록 벤더 중립화 (Vulkan 기반) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** LLM 탭 GPU 목록·클라이언트 전송을 NVML(NVIDIA 전용)에서 Vulkan 기반(AMD/Intel/NVIDIA 공통)으로 교체한다.

**Architecture:** `Core/gpu_info.py`를 ctypes로 vulkan-1.dll을 직접 호출하도록 전면 재작성한다(공개 API 형태 유지). Vulkan 경계 함수(`_create_instance`/`_enumerate_devices`/`_query_device` 등)를 seam으로 분리해 실 GPU 없이 테스트한다. gpu_id는 Vulkan 열거 인덱스 그대로 유지해 `GGML_VK_VISIBLE_DEVICES`와 정합시키고, UI 슬롯 위치와 gpu_id를 구분하는 매핑을 `collect_gpu_settings`/`_apply_gpu_config`에 넣는다.

**Tech Stack:** Python ctypes, Vulkan 1.1 (`VK_EXT_memory_budget`), PyQt5, pytest

**스펙:** `docs/superpowers/specs/2026-07-31-vendor-neutral-gpu-design.md` (v2 개정 포함 — Task 1b가 v2를 반영한다)

**v2 개정 경위:** Task 1 완료 후 실 GPU 실측에서 ① DEVICE_LOCAL 힙 합산 총량이 ReBAR 환경에서 ~19% 과대 계상, ② VK_EXT_memory_budget이 타 프로세스 VRAM 사용을 전혀 반영하지 않음(4GB 부하에 무반응)이 확인됐다. 또한 Ubuntu 지원 요구가 추가됐다. Task 1b가 총량=최대 힙, 사용량=플랫폼별 provider(Windows PDH·리눅스 NVML/sysfs), 리눅스 Vulkan 로드를 반영한다. PDH 방식은 실측 검증 완료(부하 578→4683→578MiB를 ~1% 오차로 추적, LUID 매칭 확인).

**주의(리포 특성):** 홈 디렉터리가 git 리포 루트라 `git status`/`git add .` 전체 스캔이 매우 느리다. 반드시 파일 경로를 명시해 `git add <상대경로>`만 쓰고, 커밋이 2분을 넘겨 타임아웃되어도 실제로는 완료됐을 수 있으니 `git log --oneline -1`로 먼저 확인할 것.

**실행 인터프리터:** 테스트는 `python -m pytest`로 실행 (작업 디렉터리: `C:\Users\USERNAME\Documents\GitHub\Lucia_backup`).

---

### Task 1: `Core/gpu_info.py` Vulkan 재작성 + `tests/test_vram_info.py` 재작성

**Files:**
- Modify: `Core/gpu_info.py` (전면 교체)
- Test: `tests/test_vram_info.py` (전면 교체)

- [ ] **Step 1: 테스트 파일 전면 재작성**

`tests/test_vram_info.py`를 아래 내용으로 통째로 교체한다:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_vram_info.py
# Core.gpu_info.get_all_vram_info / get_gpu_status 회귀 테스트 (Vulkan 기반).
#
# 배경(버그 리포트): "내 그래픽카드가 리스트에 안 나타나요."
#  - 초기화 실패든 개별 GPU 조회 실패든 전부 조용히 삼켜져 빈 리스트가 되고,
#  - GPU 하나의 에러가 나머지 멀쩡한 GPU까지 목록에서 지워버리는 구조였다.
#
# vulkan-1.dll이 없는 CI/개발 환경에서도 돌도록, Vulkan 경계 함수들
# (_create_instance/_destroy_instance/_enumerate_devices/_query_device)을
# monkeypatch로 대체한다. ctypes 실호출부는 실 GPU 스모크로만 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest

import Core.gpu_info as gpu_info

MB = 1024 ** 2


@pytest.fixture(autouse=True)
def _reset_vulkan_state(monkeypatch):
    monkeypatch.setattr(gpu_info, "_INSTANCE", None, raising=False)
    monkeypatch.setattr(gpu_info, "_LAST_GPU_ERROR", None, raising=False)
    gpu_info._DEVICE_ERRORS.clear()
    gpu_info._BUDGET_CACHE.clear()


def _discrete(name="NVIDIA GeForce RTX 4090", total_mb=24576, used_mb=1024):
    """discrete GPU의 _query_device 원시 dict를 만든다.
    두 번째 힙(공유 메모리)은 DEVICE_LOCAL이 아니므로 합산에서 빠져야 한다."""
    return {"name": name, "device_type": 2,
            "heaps": [(total_mb * MB, True), (16384 * MB, False)],
            "usage": [used_mb * MB, 0]}


@pytest.fixture
def fake_vulkan(monkeypatch):
    """gpu_info의 Vulkan 경계 함수들을 가짜로 심고 상태 객체를 돌려준다.

    state.devices 원소: _query_device 원시 dict 또는 Exception(해당 GPU 조회 실패).
    """
    state = SimpleNamespace(devices=[], init_error=None,
                            destroy_calls=0, init_calls=0, enumerate_error=None)

    def _create_instance():
        state.init_calls += 1
        if state.init_error is not None:
            raise state.init_error
        return object()  # 핸들 노릇만 하는 센티널

    def _destroy_instance():
        state.destroy_calls += 1

    def _enumerate_devices():
        if state.enumerate_error is not None:
            raise state.enumerate_error
        return list(range(len(state.devices)))

    def _query_device(dev, index):
        d = state.devices[index]
        if isinstance(d, Exception):
            raise d
        return d

    monkeypatch.setattr(gpu_info, "_HAS_VULKAN", True)
    # 실 vulkan-1.dll이 있는 개발 PC에서, 가짜 센티널 인스턴스가 실 Vulkan 호출
    # (_load_memprops2_fn → vkGetInstanceProcAddr)로 흘러들면 크래시하므로 차단한다.
    monkeypatch.setattr(gpu_info, "_load_memprops2_fn", lambda inst: None, raising=False)
    for fn in (_create_instance, _destroy_instance, _enumerate_devices, _query_device):
        monkeypatch.setattr(gpu_info, fn.__name__, fn, raising=False)
    return state


def test_all_devices_listed_on_success(fake_vulkan):
    fake_vulkan.devices = [
        _discrete("NVIDIA GeForce RTX 4090", total_mb=24576, used_mb=1024),
        _discrete("AMD Radeon RX 7900 XTX", total_mb=24560, used_mb=512),
    ]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [0, 1]
    assert infos[0]["gpu_name"] == "NVIDIA GeForce RTX 4090"
    assert infos[1]["gpu_name"] == "AMD Radeon RX 7900 XTX"
    assert infos[0]["gpu_total"] == 24576  # DEVICE_LOCAL 힙만 합산(공유 힙 16GB 제외)
    assert infos[0]["gpu_used"] == 1024
    assert gpu_info.get_gpu_status() is None


def test_integrated_gpu_listed(fake_vulkan):
    """iGPU(INTEGRATED_GPU=1)도 목록에 포함되어야 한다."""
    igpu = _discrete("Intel(R) Arc(TM) Graphics", total_mb=8192, used_mb=256)
    igpu["device_type"] = 1
    fake_vulkan.devices = [igpu]

    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert infos[0]["gpu_name"] == "Intel(R) Arc(TM) Graphics"


def test_cpu_software_device_filtered_but_index_kept(fake_vulkan):
    """소프트웨어 래스터라이저(CPU 타입=4)는 목록에서 빠지되, 뒤 장치의 gpu_id는
    Vulkan 열거 인덱스를 유지해야 한다(GGML_VK_VISIBLE_DEVICES 계약)."""
    sw = _discrete("llvmpipe (LLVM 15.0.7, 256 bits)", total_mb=32768, used_mb=0)
    sw["device_type"] = 4
    fake_vulkan.devices = [sw, _discrete()]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [1]
    assert gpu_info.get_gpu_status() is None  # 필터링은 실패가 아니다


def test_budget_unsupported_reports_none_usage(fake_vulkan):
    """VK_EXT_memory_budget 미지원 드라이버: 사용량은 None, 총량은 정상이어야 한다."""
    dev = _discrete()
    dev["usage"] = None
    fake_vulkan.devices = [dev]

    infos = gpu_info.get_all_vram_info()

    assert infos[0]["gpu_used"] is None
    assert infos[0]["gpu_total"] == 24576


def test_device_failure_skips_only_that_device(fake_vulkan):
    """회귀 재현: GPU 0 조회가 실패하면 멀쩡한 GPU 1까지 목록에서 사라졌다.
    이상 상태 GPU만 건너뛰고 나머지는 계속 나열해야 한다."""
    fake_vulkan.devices = [RuntimeError("GPU is lost"), _discrete()]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [1]


def test_init_failure_returns_empty_and_records_reason(fake_vulkan):
    """회귀 재현: 초기화 실패가 조용히 삼켜져 '조용한 빈 리스트'가 됐다.
    실패 사유를 get_gpu_status()로 조회할 수 있어야 한다."""
    fake_vulkan.init_error = RuntimeError("vkCreateInstance 실패 (VkResult=-9)")

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    status = gpu_info.get_gpu_status()
    assert status is not None
    assert "VkResult=-9" in status


def test_status_cleared_after_recovery(fake_vulkan):
    """드라이버 로딩 지연 등 일시 실패 후 정상화되면 상태도 정상(None)으로 돌아와야 한다."""
    fake_vulkan.init_error = RuntimeError("Driver Not Loaded")
    gpu_info.get_all_vram_info()
    assert gpu_info.get_gpu_status() is not None

    fake_vulkan.init_error = None
    fake_vulkan.devices = [_discrete()]
    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert gpu_info.get_gpu_status() is None


def test_all_devices_failing_still_reports_reason(fake_vulkan):
    """GPU가 감지는 됐는데 전부 조회 실패면 '정상적으로 GPU 없음'과 구분돼야 한다."""
    fake_vulkan.devices = [RuntimeError("Unknown Error")]

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    assert gpu_info.get_gpu_status() is not None


def test_destroy_not_called_on_normal_path(fake_vulkan):
    """정상 조회 경로에서는 인스턴스를 파괴하지 않는다(생성은 최초 1회, 세션 유지)."""
    fake_vulkan.devices = [_discrete()]
    gpu_info.get_all_vram_info()
    gpu_info.get_all_vram_info()

    assert fake_vulkan.destroy_calls == 0
    # persistent-init 계약의 핵심: 2회 호출해도 인스턴스 생성은 최초 1회만.
    # (이 단언이 없으면 _ensure_instance의 "이미 준비됐으면 재호출 안 함" 가드를
    # 지워도 통과해버린다.)
    assert fake_vulkan.init_calls == 1


def test_reinit_after_query_failure(fake_vulkan):
    """실패 → _reset_instance()(destroy) → 다음 호출에서 재초기화 사이클을 검증한다."""
    fake_vulkan.devices = [_discrete()]
    fake_vulkan.enumerate_error = RuntimeError("device lost")

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    assert fake_vulkan.init_calls == 1
    assert fake_vulkan.destroy_calls == 1  # 실패 시 인스턴스를 닫아 재초기화를 예약

    # 정상 동작으로 되돌린 뒤 다시 호출하면 재초기화되어 정상 목록을 반환해야 한다
    fake_vulkan.enumerate_error = None
    infos = gpu_info.get_all_vram_info()

    assert fake_vulkan.init_calls == 2
    assert len(infos) == 1
    assert infos[0]["gpu_name"] == "NVIDIA GeForce RTX 4090"


def test_import_failure_reports_reason(monkeypatch):
    """vulkan-1.dll 로드 실패 시에도 사용자에게 보여줄 사유가 있어야 한다."""
    monkeypatch.setattr(gpu_info, "_HAS_VULKAN", False)
    monkeypatch.setattr(gpu_info, "_VULKAN_IMPORT_ERROR",
                        "FileNotFoundError: Could not find module 'vulkan-1'",
                        raising=False)

    assert gpu_info.get_all_vram_info() == []
    status = gpu_info.get_gpu_status()
    assert status is not None
    assert "vulkan-1" in status
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_vram_info.py -v`
Expected: FAIL (AttributeError — `_BUDGET_CACHE`/`get_gpu_status` 미존재 등). 전부 실패해야 정상.

- [ ] **Step 3: `Core/gpu_info.py` 전면 재작성**

파일 전체를 아래 내용으로 교체한다:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/gpu_info.py
# Vulkan 기반 GPU VRAM 정보 조회 (NVIDIA/AMD/Intel 공통). UI(1초 폴링)와
# 서버(/hb/state)가 공용으로 쓴다. 인스턴스는 최초 1회만 생성하고, 조회 실패
# 시에만 재생성한다.
#
# 인덱스 계약: gpu_id는 vkEnumeratePhysicalDevices 열거 순서 그대로다.
# llama.cpp(Vulkan 백엔드)의 GGML_VK_VISIBLE_DEVICES가 같은 순서를 쓰므로
# 혼합 벤더 환경에서도 선택 인덱스가 어긋나지 않는다. 소프트웨어 장치
# (VK_PHYSICAL_DEVICE_TYPE_CPU)는 목록에서 빼되 인덱스는 건너뛴 채 유지한다.
# ──────────────────────────────────────────────────────────────────────────────
import ctypes
import logging
from typing import Any, Dict, List, Optional

logger = logging.getLogger("system.gpu_info")

# ── Vulkan ABI 상수 (vulkan_core.h) ──────────────────────────────────────────
_VK_SUCCESS = 0
_VK_INCOMPLETE = 5
_VK_ERROR_INCOMPATIBLE_DRIVER = -9
_VK_API_VERSION_1_0 = 1 << 22
_VK_API_VERSION_1_1 = (1 << 22) | (1 << 12)
_VK_STRUCTURE_TYPE_APPLICATION_INFO = 0
_VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO = 1
_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_MEMORY_PROPERTIES_2 = 1000059006
_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_MEMORY_BUDGET_PROPERTIES_EXT = 1000237000
VK_PHYSICAL_DEVICE_TYPE_CPU = 4
_VK_MEMORY_HEAP_DEVICE_LOCAL_BIT = 0x1
_VK_MAX_MEMORY_TYPES = 32
_VK_MAX_MEMORY_HEAPS = 16
_MEMORY_BUDGET_EXT = b"VK_EXT_memory_budget"


# ── Vulkan ABI 구조체 ────────────────────────────────────────────────────────
class _VkApplicationInfo(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("pApplicationName", ctypes.c_char_p),
        ("applicationVersion", ctypes.c_uint32),
        ("pEngineName", ctypes.c_char_p),
        ("engineVersion", ctypes.c_uint32),
        ("apiVersion", ctypes.c_uint32),
    ]


class _VkInstanceCreateInfo(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("flags", ctypes.c_uint32),
        ("pApplicationInfo", ctypes.POINTER(_VkApplicationInfo)),
        ("enabledLayerCount", ctypes.c_uint32),
        ("ppEnabledLayerNames", ctypes.POINTER(ctypes.c_char_p)),
        ("enabledExtensionCount", ctypes.c_uint32),
        ("ppEnabledExtensionNames", ctypes.POINTER(ctypes.c_char_p)),
    ]


class _VkPhysicalDeviceProperties(ctypes.Structure):
    # limits/sparseProperties(실제 524B)는 읽지 않으므로 넉넉한 8바이트 정렬
    # 패딩으로 대체한다. 드라이버는 실제 구조체 크기만큼만 쓰므로 과할당은 안전.
    _fields_ = [
        ("apiVersion", ctypes.c_uint32),
        ("driverVersion", ctypes.c_uint32),
        ("vendorID", ctypes.c_uint32),
        ("deviceID", ctypes.c_uint32),
        ("deviceType", ctypes.c_uint32),
        ("deviceName", ctypes.c_char * 256),
        ("pipelineCacheUUID", ctypes.c_uint8 * 16),
        ("_limits_and_sparse", ctypes.c_uint64 * 160),
    ]


class _VkMemoryType(ctypes.Structure):
    _fields_ = [("propertyFlags", ctypes.c_uint32), ("heapIndex", ctypes.c_uint32)]


class _VkMemoryHeap(ctypes.Structure):
    _fields_ = [("size", ctypes.c_uint64), ("flags", ctypes.c_uint32)]


class _VkPhysicalDeviceMemoryProperties(ctypes.Structure):
    _fields_ = [
        ("memoryTypeCount", ctypes.c_uint32),
        ("memoryTypes", _VkMemoryType * _VK_MAX_MEMORY_TYPES),
        ("memoryHeapCount", ctypes.c_uint32),
        ("memoryHeaps", _VkMemoryHeap * _VK_MAX_MEMORY_HEAPS),
    ]


class _VkPhysicalDeviceMemoryProperties2(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("memoryProperties", _VkPhysicalDeviceMemoryProperties),
    ]


class _VkPhysicalDeviceMemoryBudgetPropertiesEXT(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("heapBudget", ctypes.c_uint64 * _VK_MAX_MEMORY_HEAPS),
        ("heapUsage", ctypes.c_uint64 * _VK_MAX_MEMORY_HEAPS),
    ]


class _VkExtensionProperties(ctypes.Structure):
    _fields_ = [("extensionName", ctypes.c_char * 256), ("specVersion", ctypes.c_uint32)]


# ── DLL 로드 (드라이버가 설치돼 있으면 vulkan-1.dll이 시스템에 존재한다) ─────
try:
    _vk = ctypes.WinDLL("vulkan-1")
    _HAS_VULKAN = True
    _VULKAN_IMPORT_ERROR = None
except Exception as _e:
    _vk = None
    _HAS_VULKAN = False
    _VULKAN_IMPORT_ERROR = f"{type(_e).__name__}: {_e}"

if _HAS_VULKAN:
    _vk.vkCreateInstance.restype = ctypes.c_int
    _vk.vkDestroyInstance.restype = None
    _vk.vkEnumeratePhysicalDevices.restype = ctypes.c_int
    _vk.vkGetPhysicalDeviceProperties.restype = None
    _vk.vkGetPhysicalDeviceMemoryProperties.restype = None
    _vk.vkEnumerateDeviceExtensionProperties.restype = ctypes.c_int
    _vk.vkGetInstanceProcAddr.restype = ctypes.c_void_p
    _vk.vkGetInstanceProcAddr.argtypes = [ctypes.c_void_p, ctypes.c_char_p]

# ── 세션 상태 ────────────────────────────────────────────────────────────────
_LAST_GPU_ERROR: str | None = None
_DEVICE_ERRORS: Dict[int, str] = {}
_BUDGET_CACHE: Dict[int, bool] = {}  # 장치별 VK_EXT_memory_budget 지원 여부 캐시
_INSTANCE: Optional[ctypes.c_void_p] = None
_MEMPROPS2_FN = None  # vkGetPhysicalDeviceMemoryProperties2 포인터 (없으면 None)


def get_gpu_status() -> str | None:
    """마지막 GPU 목록 조회의 실패 사유를 돌려준다. 정상이면 None."""
    if not _HAS_VULKAN:
        return f"vulkan-1.dll 로드 실패(그래픽 드라이버 확인 필요): {_VULKAN_IMPORT_ERROR}"
    return _LAST_GPU_ERROR


def _set_gpu_error(msg: str):
    global _LAST_GPU_ERROR
    if msg != _LAST_GPU_ERROR:
        logger.warning(f"GPU 목록 조회 실패: {msg}")
    _LAST_GPU_ERROR = msg


def _create_instance() -> ctypes.c_void_p:
    """Vulkan 인스턴스를 만든다. 1.1을 요청하되, 구형 로더면 1.0으로 재시도한다.
    (1.0으로만 만들어지면 memory_budget 조회가 빠져 사용량이 None이 된다.)"""
    instance = ctypes.c_void_p()
    res = _VK_ERROR_INCOMPATIBLE_DRIVER
    for api_version in (_VK_API_VERSION_1_1, _VK_API_VERSION_1_0):
        app_info = _VkApplicationInfo(
            sType=_VK_STRUCTURE_TYPE_APPLICATION_INFO,
            pApplicationName=b"Lucia",
            apiVersion=api_version,
        )
        create_info = _VkInstanceCreateInfo(
            sType=_VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO,
            pApplicationInfo=ctypes.pointer(app_info),
        )
        res = _vk.vkCreateInstance(ctypes.byref(create_info), None, ctypes.byref(instance))
        if res == _VK_SUCCESS:
            return instance
        if res != _VK_ERROR_INCOMPATIBLE_DRIVER:
            break
    raise RuntimeError(f"vkCreateInstance 실패 (VkResult={res})")


def _load_memprops2_fn(instance):
    """memory_budget 조회용 vkGetPhysicalDeviceMemoryProperties2 포인터를 얻는다.
    1.0 전용 구형 환경이면 None → 사용량 없이 총량만 조회한다."""
    if _vk is None:
        return None
    proto = ctypes.WINFUNCTYPE(None, ctypes.c_void_p,
                               ctypes.POINTER(_VkPhysicalDeviceMemoryProperties2))
    for name in (b"vkGetPhysicalDeviceMemoryProperties2",
                 b"vkGetPhysicalDeviceMemoryProperties2KHR"):
        addr = _vk.vkGetInstanceProcAddr(instance, name)
        if addr:
            return proto(addr)
    return None


def _destroy_instance():
    if _INSTANCE is not None and _vk is not None:
        try:
            _vk.vkDestroyInstance(_INSTANCE, None)
        except Exception:
            pass


def _ensure_instance() -> bool:
    global _INSTANCE, _MEMPROPS2_FN
    if _INSTANCE is not None:
        return True
    try:
        _INSTANCE = _create_instance()
    except Exception as e:
        _set_gpu_error(f"Vulkan 초기화 실패(그래픽 드라이버 확인 필요): {e}")
        return False
    _MEMPROPS2_FN = _load_memprops2_fn(_INSTANCE)
    return True


def _reset_instance():
    """조회 실패 시 다음 호출에서 재초기화하도록 인스턴스를 닫는다."""
    global _INSTANCE, _MEMPROPS2_FN
    _destroy_instance()
    _INSTANCE = None
    _MEMPROPS2_FN = None
    _BUDGET_CACHE.clear()


def _enumerate_devices() -> List[ctypes.c_void_p]:
    count = ctypes.c_uint32(0)
    res = _vk.vkEnumeratePhysicalDevices(_INSTANCE, ctypes.byref(count), None)
    if res != _VK_SUCCESS:
        raise RuntimeError(f"vkEnumeratePhysicalDevices 실패 (VkResult={res})")
    if count.value == 0:
        return []
    handles = (ctypes.c_void_p * count.value)()
    res = _vk.vkEnumeratePhysicalDevices(_INSTANCE, ctypes.byref(count), handles)
    if res not in (_VK_SUCCESS, _VK_INCOMPLETE):
        raise RuntimeError(f"vkEnumeratePhysicalDevices 실패 (VkResult={res})")
    return [ctypes.c_void_p(h) for h in handles[: count.value]]


def _supports_memory_budget(dev, index: int) -> bool:
    """VK_EXT_memory_budget 지원 여부. 확장 열거가 비싸므로(1초 폴링) 인스턴스
    수명 동안 캐시한다."""
    cached = _BUDGET_CACHE.get(index)
    if cached is not None:
        return cached
    supported = False
    count = ctypes.c_uint32(0)
    res = _vk.vkEnumerateDeviceExtensionProperties(dev, None, ctypes.byref(count), None)
    if res == _VK_SUCCESS and count.value:
        exts = (_VkExtensionProperties * count.value)()
        res = _vk.vkEnumerateDeviceExtensionProperties(dev, None, ctypes.byref(count), exts)
        if res in (_VK_SUCCESS, _VK_INCOMPLETE):
            supported = any(e.extensionName == _MEMORY_BUDGET_EXT
                            for e in exts[: count.value])
    _BUDGET_CACHE[index] = supported
    return supported


def _query_device(dev, index: int) -> Dict[str, Any]:
    """장치 하나의 원시 정보를 조회한다.
    반환: {"name": str, "device_type": int,
           "heaps": [(size_bytes, is_device_local)], "usage": [bytes]|None}"""
    props = _VkPhysicalDeviceProperties()
    _vk.vkGetPhysicalDeviceProperties(dev, ctypes.byref(props))

    usage = None
    if _MEMPROPS2_FN is not None and _supports_memory_budget(dev, index):
        budget = _VkPhysicalDeviceMemoryBudgetPropertiesEXT(
            sType=_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_MEMORY_BUDGET_PROPERTIES_EXT)
        mem2 = _VkPhysicalDeviceMemoryProperties2(
            sType=_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_MEMORY_PROPERTIES_2,
            pNext=ctypes.cast(ctypes.pointer(budget), ctypes.c_void_p))
        _MEMPROPS2_FN(dev, ctypes.byref(mem2))
        mem = mem2.memoryProperties
        usage = list(budget.heapUsage)
    else:
        mem = _VkPhysicalDeviceMemoryProperties()
        _vk.vkGetPhysicalDeviceMemoryProperties(dev, ctypes.byref(mem))

    heaps = [(int(mem.memoryHeaps[i].size),
              bool(mem.memoryHeaps[i].flags & _VK_MEMORY_HEAP_DEVICE_LOCAL_BIT))
             for i in range(mem.memoryHeapCount)]
    return {"name": props.deviceName.decode("utf-8", errors="replace"),
            "device_type": int(props.deviceType), "heaps": heaps, "usage": usage}


def _build_info(index: int, raw: Dict[str, Any]) -> Optional[Dict[str, Any]]:
    """원시 조회 결과 → UI/서버 공용 dict. 소프트웨어(CPU) 장치는 None(목록 제외).
    총량/사용량은 DEVICE_LOCAL 힙 합산(MB). budget 미지원이면 gpu_used=None."""
    if raw["device_type"] == VK_PHYSICAL_DEVICE_TYPE_CPU:
        return None
    usage = raw.get("usage")
    total = 0
    used = 0 if usage is not None else None
    for heap_idx, (size, device_local) in enumerate(raw["heaps"]):
        if not device_local:
            continue
        total += size
        if used is not None and heap_idx < len(usage):
            used += usage[heap_idx]
    return {
        "gpu_id": index,
        "gpu_name": raw["name"],
        "gpu_used": used // 1024 ** 2 if used is not None else None,
        "gpu_total": total // 1024 ** 2,
    }


def get_all_vram_info() -> List[Dict[str, Any]]:
    global _LAST_GPU_ERROR
    infos: List[Dict[str, Any]] = []
    if not _HAS_VULKAN:
        return infos
    if not _ensure_instance():
        return infos
    try:
        devices = _enumerate_devices()
        failed = 0
        for i, dev in enumerate(devices):
            # GPU 하나가 이상 상태여도 나머지 GPU는 계속 나열한다
            try:
                raw = _query_device(dev, i)
            except Exception as e:
                msg = f"{type(e).__name__}: {e}"
                if _DEVICE_ERRORS.get(i) != msg:
                    _DEVICE_ERRORS[i] = msg
                    logger.warning(f"GPU {i} 정보 조회 실패, 목록에서 제외: {msg}")
                failed += 1
                continue
            _DEVICE_ERRORS.pop(i, None)
            info = _build_info(i, raw)
            if info is not None:
                infos.append(info)
        if devices and not infos and failed:
            _set_gpu_error(f"GPU {len(devices)}개가 감지되었으나 정보 조회에 모두 실패")
        else:
            _LAST_GPU_ERROR = None
    except Exception as e:
        _set_gpu_error(f"GPU 목록 조회 실패: {e}")
        _reset_instance()
    return infos


# 과도기 별칭 — Ui/gpu_panel.py가 아직 이 이름을 부른다. Task 2에서 UI가
# get_gpu_status로 전환하면서 이 줄을 제거한다.
get_nvml_status = get_gpu_status
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_vram_info.py -v`
Expected: 12개 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/gpu_info.py tests/test_vram_info.py
git commit -m "feat: GPU 목록 조회를 NVML에서 Vulkan(ctypes)으로 교체 — 전 벤더 지원"
```

---

### Task 1b: v2 개정 반영 — 총량=최대 힙, 사용량=플랫폼 provider, 리눅스 지원

**Files:**
- Modify: `Core/gpu_info.py` (v2로 전면 교체)
- Create: `Core/vram_usage.py`
- Test: `tests/test_vram_info.py` (v2로 전면 교체), Create: `tests/test_vram_usage.py`

- [ ] **Step 1: `tests/test_vram_usage.py` 신규 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_vram_usage.py
# Core.vram_usage — 플랫폼별 시스템 전체 VRAM 사용량 provider 테스트.
# OS API(PDH/NVML/sysfs) 경계 함수는 monkeypatch로 대체하고, 매칭·파싱 순수
# 로직을 검증한다. 실 OS 호출은 실 GPU 스모크로만 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.vram_usage as vram_usage

MB = 1024 ** 2


def test_luid_key_little_endian():
    """Vulkan deviceLUID는 리틀엔디안 8바이트(low DWORD 먼저). PDH 인스턴스명은
    luid_0x{High:08X}_0x{Low:08X} 순서다 (2026-07-31 실측으로 확인)."""
    assert vram_usage._luid_key(b"\x41\xf7\x00\x00\x00\x00\x00\x00") == (0, 0xF741)


def test_parse_pdh_instances_sums_phys_and_ignores_others():
    items = [
        ("luid_0x00000000_0x0000F741_phys_0", 100 * MB),
        ("luid_0x00000000_0x0000F741_phys_1", 50 * MB),
        ("luid_0x00000000_0x00010AEF_phys_0", 7 * MB),
        ("weird_instance_name", 999 * MB),
    ]

    by_luid = vram_usage._parse_pdh_instances(items)

    assert by_luid[(0, 0xF741)] == 150 * MB  # 같은 어댑터의 phys_N은 합산
    assert by_luid[(0, 0x10AEF)] == 7 * MB
    assert len(by_luid) == 2  # 형식이 다른 인스턴스는 무시


def test_usage_windows_matches_by_luid(monkeypatch):
    monkeypatch.setattr(vram_usage, "_collect_pdh_values",
                        lambda: [("luid_0x00000000_0x0000F741_phys_0", 600 * MB)])
    devices = [
        {"luid": b"\x41\xf7\x00\x00\x00\x00\x00\x00", "uuid": None, "pci": None},
        {"luid": b"\xff\xff\x00\x00\x00\x00\x00\x00", "uuid": None, "pci": None},
        {"luid": None, "uuid": None, "pci": None},
    ]

    assert vram_usage._usage_windows(devices) == [600, None, None]


def test_usage_windows_collect_failure_returns_all_none(monkeypatch):
    monkeypatch.setattr(vram_usage, "_collect_pdh_values", lambda: None)

    assert vram_usage._usage_windows([{"luid": b"\x00" * 8, "uuid": None, "pci": None}]) == [None]


def test_parse_nvml_uuid():
    assert (vram_usage._parse_nvml_uuid("GPU-00010203-0405-0607-0809-0a0b0c0d0e0f")
            == bytes(range(16)))
    assert vram_usage._parse_nvml_uuid("MIG-00010203-0405-0607-0809-0a0b0c0d0e0f") is None
    assert vram_usage._parse_nvml_uuid("garbage") is None


def test_usage_linux_matches_nvml_then_sysfs(monkeypatch):
    monkeypatch.setattr(vram_usage, "_nvml_usage_by_uuid",
                        lambda: {bytes(range(16)): 2048 * MB})
    monkeypatch.setattr(vram_usage, "_amdgpu_usage_by_pci",
                        lambda: {"0000:0b:00.0": 512 * MB})
    devices = [
        {"uuid": bytes(range(16)), "luid": None, "pci": "0000:01:00.0"},  # NVIDIA: UUID 매칭
        {"uuid": b"\xaa" * 16, "luid": None, "pci": "0000:0b:00.0"},      # AMD: PCI 매칭
        {"uuid": None, "luid": None, "pci": "0000:02:00.0"},              # Intel 등: 미지원
    ]

    assert vram_usage._usage_linux(devices) == [2048, 512, None]


def test_get_usage_mb_never_raises(monkeypatch):
    """provider가 어떤 예외를 내더라도 공용 API는 None 목록으로 강등해야 한다
    (1초 폴링 UI·서버 모니터링이 죽으면 안 된다)."""
    def boom(devices):
        raise RuntimeError("provider crashed")

    monkeypatch.setattr(vram_usage, "_usage_windows", boom)
    monkeypatch.setattr(vram_usage, "_usage_linux", boom)

    assert vram_usage.get_usage_mb([{}, {}]) == [None, None]
```

- [ ] **Step 2: `tests/test_vram_info.py`를 v2로 전면 교체**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_vram_info.py
# Core.gpu_info.get_all_vram_info / get_gpu_status 회귀 테스트 (Vulkan 기반).
#
# 배경(버그 리포트): "내 그래픽카드가 리스트에 안 나타나요."
#  - 초기화 실패든 개별 GPU 조회 실패든 전부 조용히 삼켜져 빈 리스트가 되고,
#  - GPU 하나의 에러가 나머지 멀쩡한 GPU까지 목록에서 지워버리는 구조였다.
#
# vulkan 런타임이 없는 CI/개발 환경에서도 돌도록, Vulkan 경계 함수들
# (_create_instance/_destroy_instance/_enumerate_devices/_query_device)과
# 사용량 provider(vram_usage)를 monkeypatch로 대체한다. ctypes 실호출부는
# 실 GPU 스모크로만 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest

import Core.gpu_info as gpu_info

MB = 1024 ** 2


@pytest.fixture(autouse=True)
def _reset_vulkan_state(monkeypatch):
    monkeypatch.setattr(gpu_info, "_INSTANCE", None, raising=False)
    monkeypatch.setattr(gpu_info, "_LAST_GPU_ERROR", None, raising=False)
    gpu_info._DEVICE_ERRORS.clear()
    gpu_info._PCI_EXT_CACHE.clear()


def _discrete(name="NVIDIA GeForce RTX 4090", total_mb=24576):
    """discrete GPU의 _query_device 원시 dict를 만든다.
    두 번째 힙(공유 메모리)은 DEVICE_LOCAL이 아니므로 총량 후보에서 빠져야 한다."""
    return {"name": name, "device_type": 2,
            "heaps": [(total_mb * MB, True), (16384 * MB, False)],
            "uuid": bytes(range(16)),
            "luid": b"\x41\xf7\x00\x00\x00\x00\x00\x00",
            "pci": "0000:01:00.0"}


@pytest.fixture
def fake_vulkan(monkeypatch):
    """gpu_info의 Vulkan 경계 함수·사용량 provider를 가짜로 심고 상태를 돌려준다.

    state.devices 원소: _query_device 원시 dict 또는 Exception(해당 GPU 조회 실패).
    state.usages: get_usage_mb가 돌려줄 목록 (None이면 전부 None 반환).
    state.usage_keys: get_usage_mb가 받은 매칭 키 목록 (호출 검증용).
    """
    state = SimpleNamespace(devices=[], init_error=None, destroy_calls=0,
                            init_calls=0, enumerate_error=None,
                            usages=None, usage_keys=None)

    def _create_instance():
        state.init_calls += 1
        if state.init_error is not None:
            raise state.init_error
        return object()  # 핸들 노릇만 하는 센티널

    def _destroy_instance():
        state.destroy_calls += 1

    def _enumerate_devices():
        if state.enumerate_error is not None:
            raise state.enumerate_error
        return list(range(len(state.devices)))

    def _query_device(dev, index):
        d = state.devices[index]
        if isinstance(d, Exception):
            raise d
        return d

    def get_usage_mb(keys):
        state.usage_keys = keys
        if state.usages is not None:
            return state.usages
        return [None] * len(keys)

    monkeypatch.setattr(gpu_info, "_HAS_VULKAN", True)
    # 실 vulkan 런타임이 있는 개발 PC에서, 가짜 센티널 인스턴스가 실 Vulkan 호출
    # (_load_props2_fn → vkGetInstanceProcAddr)로 흘러들면 크래시하므로 차단한다.
    monkeypatch.setattr(gpu_info, "_load_props2_fn", lambda inst: None, raising=False)
    monkeypatch.setattr(gpu_info, "vram_usage",
                        SimpleNamespace(get_usage_mb=get_usage_mb), raising=False)
    for fn in (_create_instance, _destroy_instance, _enumerate_devices, _query_device):
        monkeypatch.setattr(gpu_info, fn.__name__, fn, raising=False)
    return state


def test_all_devices_listed_on_success(fake_vulkan):
    fake_vulkan.devices = [
        _discrete("NVIDIA GeForce RTX 4090", total_mb=24576),
        _discrete("AMD Radeon RX 7900 XTX", total_mb=24560),
    ]
    fake_vulkan.usages = [1024, 512]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [0, 1]
    assert infos[0]["gpu_name"] == "NVIDIA GeForce RTX 4090"
    assert infos[1]["gpu_name"] == "AMD Radeon RX 7900 XTX"
    assert infos[0]["gpu_total"] == 24576  # 최대 DEVICE_LOCAL 힙 (공유 힙 16GB 제외)
    assert infos[0]["gpu_used"] == 1024
    assert infos[1]["gpu_used"] == 512
    # 사용량 provider에는 장치별 매칭 키(uuid/luid/pci)가 전달되어야 한다
    assert fake_vulkan.usage_keys[0]["luid"] == b"\x41\xf7\x00\x00\x00\x00\x00\x00"
    assert fake_vulkan.usage_keys[0]["pci"] == "0000:01:00.0"
    assert gpu_info.get_gpu_status() is None


def test_total_uses_largest_device_local_heap(fake_vulkan):
    """실측 회귀: ReBAR 환경은 DEVICE_LOCAL 힙이 2개(실 VRAM + ReBAR성 풀) 잡혀
    합산하면 총량이 ~19% 과대 계상됐다. 최대 힙 하나가 실제 VRAM이다."""
    dev = _discrete()
    dev["heaps"] = [(48565 * MB, True), (32656 * MB, False), (9713 * MB, True)]
    fake_vulkan.devices = [dev]

    infos = gpu_info.get_all_vram_info()

    assert infos[0]["gpu_total"] == 48565  # 58278(합산)이 아니라 최대 힙


def test_integrated_gpu_listed(fake_vulkan):
    """iGPU(INTEGRATED_GPU=1)도 목록에 포함되어야 한다."""
    igpu = _discrete("Intel(R) Arc(TM) Graphics", total_mb=8192)
    igpu["device_type"] = 1
    fake_vulkan.devices = [igpu]

    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert infos[0]["gpu_name"] == "Intel(R) Arc(TM) Graphics"


def test_cpu_software_device_filtered_but_index_kept(fake_vulkan):
    """소프트웨어 래스터라이저(CPU 타입=4)는 목록에서 빠지되, 뒤 장치의 gpu_id는
    Vulkan 열거 인덱스를 유지해야 한다(GGML_VK_VISIBLE_DEVICES 계약).
    리눅스에서는 llvmpipe가 흔히 잡히므로 실사용 경로다."""
    sw = _discrete("llvmpipe (LLVM 15.0.7, 256 bits)", total_mb=32768)
    sw["device_type"] = 4
    fake_vulkan.devices = [sw, _discrete()]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [1]
    assert len(fake_vulkan.usage_keys) == 1  # 걸러진 장치는 사용량 조회 대상도 아니다
    assert gpu_info.get_gpu_status() is None  # 필터링은 실패가 아니다


def test_usage_provider_missing_reports_none(fake_vulkan):
    """사용량 provider가 값을 못 주는 플랫폼/장치 조합: gpu_used=None, 총량은 정상."""
    fake_vulkan.devices = [_discrete()]

    infos = gpu_info.get_all_vram_info()

    assert infos[0]["gpu_used"] is None
    assert infos[0]["gpu_total"] == 24576


def test_device_failure_skips_only_that_device(fake_vulkan):
    """회귀 재현: GPU 0 조회가 실패하면 멀쩡한 GPU 1까지 목록에서 사라졌다.
    이상 상태 GPU만 건너뛰고 나머지는 계속 나열해야 한다."""
    fake_vulkan.devices = [RuntimeError("GPU is lost"), _discrete()]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [1]


def test_init_failure_returns_empty_and_records_reason(fake_vulkan):
    """회귀 재현: 초기화 실패가 조용히 삼켜져 '조용한 빈 리스트'가 됐다.
    실패 사유를 get_gpu_status()로 조회할 수 있어야 한다."""
    fake_vulkan.init_error = RuntimeError("vkCreateInstance 실패 (VkResult=-9)")

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    status = gpu_info.get_gpu_status()
    assert status is not None
    assert "VkResult=-9" in status


def test_status_cleared_after_recovery(fake_vulkan):
    """드라이버 로딩 지연 등 일시 실패 후 정상화되면 상태도 정상(None)으로 돌아와야 한다."""
    fake_vulkan.init_error = RuntimeError("Driver Not Loaded")
    gpu_info.get_all_vram_info()
    assert gpu_info.get_gpu_status() is not None

    fake_vulkan.init_error = None
    fake_vulkan.devices = [_discrete()]
    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert gpu_info.get_gpu_status() is None


def test_all_devices_failing_still_reports_reason(fake_vulkan):
    """GPU가 감지는 됐는데 전부 조회 실패면 '정상적으로 GPU 없음'과 구분돼야 한다."""
    fake_vulkan.devices = [RuntimeError("Unknown Error")]

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    assert gpu_info.get_gpu_status() is not None


def test_destroy_not_called_on_normal_path(fake_vulkan):
    """정상 조회 경로에서는 인스턴스를 파괴하지 않는다(생성은 최초 1회, 세션 유지)."""
    fake_vulkan.devices = [_discrete()]
    gpu_info.get_all_vram_info()
    gpu_info.get_all_vram_info()

    assert fake_vulkan.destroy_calls == 0
    # persistent-init 계약의 핵심: 2회 호출해도 인스턴스 생성은 최초 1회만.
    # (이 단언이 없으면 _ensure_instance의 "이미 준비됐으면 재호출 안 함" 가드를
    # 지워도 통과해버린다.)
    assert fake_vulkan.init_calls == 1


def test_reinit_after_query_failure(fake_vulkan):
    """실패 → _reset_instance()(destroy) → 다음 호출에서 재초기화 사이클을 검증한다."""
    fake_vulkan.devices = [_discrete()]
    fake_vulkan.enumerate_error = RuntimeError("device lost")

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    assert fake_vulkan.init_calls == 1
    assert fake_vulkan.destroy_calls == 1  # 실패 시 인스턴스를 닫아 재초기화를 예약

    # 정상 동작으로 되돌린 뒤 다시 호출하면 재초기화되어 정상 목록을 반환해야 한다
    fake_vulkan.enumerate_error = None
    infos = gpu_info.get_all_vram_info()

    assert fake_vulkan.init_calls == 2
    assert len(infos) == 1
    assert infos[0]["gpu_name"] == "NVIDIA GeForce RTX 4090"


def test_import_failure_reports_reason(monkeypatch):
    """Vulkan 런타임 로드 실패 시에도 사용자에게 보여줄 사유가 있어야 한다."""
    monkeypatch.setattr(gpu_info, "_HAS_VULKAN", False)
    monkeypatch.setattr(gpu_info, "_VULKAN_IMPORT_ERROR",
                        "FileNotFoundError: Could not find module 'vulkan-1'",
                        raising=False)

    assert gpu_info.get_all_vram_info() == []
    status = gpu_info.get_gpu_status()
    assert status is not None
    assert "Could not find module" in status
```

- [ ] **Step 3: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_vram_info.py tests/test_vram_usage.py -v`
Expected: test_vram_usage는 ModuleNotFoundError(Core.vram_usage 미존재), test_vram_info는 AttributeError(`_PCI_EXT_CACHE` 미존재 등)로 전부 FAIL

- [ ] **Step 4: `Core/vram_usage.py` 신규 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/vram_usage.py
# 시스템 전체 VRAM 사용량 조회 (플랫폼별 provider).
#
# Vulkan(VK_EXT_memory_budget)은 타 프로세스의 VRAM 사용을 반영하지 않는 것이
# 실측으로 확인되어(2026-07-31, RTX A6000/596.72: 타 프로세스 4GB 점유에도
# budget 무반응), 사용량은 OS 소스에서 얻는다:
#  - Windows: PDH 성능 카운터 "\GPU Adapter Memory(*)\Dedicated Usage"
#    (전 벤더 공통, Vulkan deviceLUID로 어댑터 매칭. 실측 오차 ~1%)
#  - Linux: NVIDIA→NVML(deviceUUID 매칭) / AMD→sysfs mem_info_vram_used
#    (PCI 주소 매칭) / 그 외→미지원(None)
# 실패는 항상 None(사용량 미지원)으로 강등되며 예외를 밖으로 내지 않는다
# (1초 폴링 UI·서버 모니터링 경로).
# ──────────────────────────────────────────────────────────────────────────────
import ctypes
import glob
import logging
import os
import re
import sys
from typing import Any, Dict, List, Optional, Tuple

logger = logging.getLogger("system.vram_usage")

_IS_WINDOWS = sys.platform == "win32"


def get_usage_mb(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """장치 매칭 키 목록(각 원소: uuid/luid/pci)을 받아 장치별 시스템 전체
    VRAM 사용량(MB) 목록을 돌려준다. 조회 불가 장치는 None."""
    try:
        if _IS_WINDOWS:
            return _usage_windows(devices)
        return _usage_linux(devices)
    except Exception as e:
        logger.warning(f"VRAM 사용량 조회 실패: {e}")
        return [None] * len(devices)


# ── Windows: PDH "GPU Adapter Memory / Dedicated Usage" ──────────────────────
_PDH_FMT_LARGE = 0x00000400
_PDH_MORE_DATA = 0x800007D2

# 인스턴스명 형식: luid_0x{HighPart:08X}_0x{LowPart:08X}_phys_{N} (실측 확인)
_LUID_RE = re.compile(r"luid_0x([0-9A-Fa-f]{8})_0x([0-9A-Fa-f]{8})")


class _PDH_FMT_COUNTERVALUE(ctypes.Structure):
    _fields_ = [("CStatus", ctypes.c_ulong), ("largeValue", ctypes.c_longlong)]


class _PDH_FMT_COUNTERVALUE_ITEM_W(ctypes.Structure):
    _fields_ = [("szName", ctypes.c_wchar_p), ("FmtValue", _PDH_FMT_COUNTERVALUE)]


_pdh = None
_PDH_QUERY = None
_PDH_COUNTER = None


def _luid_key(luid: bytes) -> Tuple[int, int]:
    """Vulkan deviceLUID(리틀엔디안 8바이트) → (HighPart, LowPart)."""
    return (int.from_bytes(luid[4:8], "little"), int.from_bytes(luid[0:4], "little"))


def _parse_pdh_instances(items: List[Tuple[str, int]]) -> Dict[Tuple[int, int], int]:
    """PDH 인스턴스 (이름, 바이트값) 목록 → {(High, Low): 합산 바이트}.
    같은 어댑터의 phys_N 인스턴스는 합산하고, luid 형식이 아닌 이름은 무시한다."""
    by_luid: Dict[Tuple[int, int], int] = {}
    for name, value in items:
        m = _LUID_RE.search(name or "")
        if not m:
            continue
        key = (int(m.group(1), 16), int(m.group(2), 16))
        by_luid[key] = by_luid.get(key, 0) + int(value)
    return by_luid


def _ensure_pdh() -> bool:
    global _pdh, _PDH_QUERY, _PDH_COUNTER
    if _PDH_QUERY is not None:
        return True
    try:
        pdh = ctypes.WinDLL("pdh")
        for fn in ("PdhOpenQueryW", "PdhAddEnglishCounterW", "PdhCollectQueryData",
                   "PdhGetFormattedCounterArrayW", "PdhCloseQuery"):
            getattr(pdh, fn).restype = ctypes.c_uint32
        query = ctypes.c_void_p()
        if pdh.PdhOpenQueryW(None, 0, ctypes.byref(query)) != 0:
            return False
        counter = ctypes.c_void_p()
        # 지역화된 카운터 이름 문제(한국어 Windows 등)를 피하려고 English API를 쓴다
        rc = pdh.PdhAddEnglishCounterW(query, r"\GPU Adapter Memory(*)\Dedicated Usage",
                                       0, ctypes.byref(counter))
        if rc != 0:
            pdh.PdhCloseQuery(query)
            return False
        _pdh, _PDH_QUERY, _PDH_COUNTER = pdh, query, counter
        return True
    except Exception as e:
        logger.warning(f"PDH 초기화 실패: {e}")
        return False


def _reset_pdh():
    """수집 실패 시 다음 호출에서 재초기화하도록 쿼리를 닫는다."""
    global _PDH_QUERY, _PDH_COUNTER
    if _pdh is not None and _PDH_QUERY is not None:
        try:
            _pdh.PdhCloseQuery(_PDH_QUERY)
        except Exception:
            pass
    _PDH_QUERY = None
    _PDH_COUNTER = None


def _collect_pdh_values() -> Optional[List[Tuple[str, int]]]:
    """카운터를 1회 수집해 (인스턴스명, 바이트값) 목록을 돌려준다. 실패는 None."""
    if not _ensure_pdh():
        return None
    try:
        if _pdh.PdhCollectQueryData(_PDH_QUERY) != 0:
            raise RuntimeError("PdhCollectQueryData 실패")
        buf_size = ctypes.c_ulong(0)
        item_count = ctypes.c_ulong(0)
        rc = _pdh.PdhGetFormattedCounterArrayW(
            _PDH_COUNTER, _PDH_FMT_LARGE, ctypes.byref(buf_size),
            ctypes.byref(item_count), None)
        if rc != _PDH_MORE_DATA:
            raise RuntimeError(f"PdhGetFormattedCounterArrayW 크기 조회 실패 (0x{rc:08X})")
        buf = (ctypes.c_byte * buf_size.value)()
        rc = _pdh.PdhGetFormattedCounterArrayW(
            _PDH_COUNTER, _PDH_FMT_LARGE, ctypes.byref(buf_size),
            ctypes.byref(item_count), buf)
        if rc != 0:
            raise RuntimeError(f"PdhGetFormattedCounterArrayW 실패 (0x{rc:08X})")
        items = ctypes.cast(buf, ctypes.POINTER(_PDH_FMT_COUNTERVALUE_ITEM_W))
        return [(items[i].szName, int(items[i].FmtValue.largeValue))
                for i in range(item_count.value)]
    except Exception as e:
        logger.warning(f"PDH 수집 실패: {e}")
        _reset_pdh()
        return None


def _usage_windows(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    values = _collect_pdh_values()
    if values is None:
        return [None] * len(devices)
    by_luid = _parse_pdh_instances(values)
    out: List[Optional[int]] = []
    for d in devices:
        luid = d.get("luid")
        key = _luid_key(luid) if luid else None
        out.append(by_luid[key] // 1024 ** 2 if key in by_luid else None)
    return out


# ── Linux: NVIDIA(NVML) + AMD(sysfs) ─────────────────────────────────────────
def _parse_nvml_uuid(uuid_str: str) -> Optional[bytes]:
    """NVML의 "GPU-xxxxxxxx-..." UUID 문자열 → Vulkan deviceUUID와 비교 가능한
    16바이트. GPU 프리픽스가 아니거나(MIG 등) 형식이 다르면 None."""
    s = str(uuid_str)
    if not s.startswith("GPU-"):
        return None
    hex_str = s[4:].replace("-", "")
    if len(hex_str) != 32:
        return None
    try:
        return bytes.fromhex(hex_str)
    except ValueError:
        return None


def _nvml_usage_by_uuid() -> Dict[bytes, int]:
    """NVIDIA: NVML로 {deviceUUID: 사용 바이트}. pynvml 미설치/실패는 빈 dict."""
    try:
        import pynvml
        pynvml.nvmlInit()
        try:
            out: Dict[bytes, int] = {}
            for i in range(pynvml.nvmlDeviceGetCount()):
                h = pynvml.nvmlDeviceGetHandleByIndex(i)
                uuid_raw = pynvml.nvmlDeviceGetUUID(h)
                if isinstance(uuid_raw, bytes):
                    uuid_raw = uuid_raw.decode("utf-8", errors="replace")
                uuid = _parse_nvml_uuid(uuid_raw)
                if uuid is None:
                    continue
                out[uuid] = int(pynvml.nvmlDeviceGetMemoryInfo(h).used)
            return out
        finally:
            pynvml.nvmlShutdown()
    except Exception:
        return {}


def _amdgpu_usage_by_pci() -> Dict[str, int]:
    """AMD(amdgpu): sysfs mem_info_vram_used → {PCI 주소: 사용 바이트}."""
    out: Dict[str, int] = {}
    for used_path in glob.glob("/sys/class/drm/card*/device/mem_info_vram_used"):
        try:
            dev_dir = os.path.dirname(used_path)
            pci = os.path.basename(os.path.realpath(dev_dir)).lower()
            with open(used_path) as f:
                out[pci] = int(f.read().strip())
        except Exception:
            continue
    return out


def _usage_linux(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    nvml_by_uuid = _nvml_usage_by_uuid()
    amd_by_pci = _amdgpu_usage_by_pci()
    out: List[Optional[int]] = []
    for d in devices:
        uuid, pci = d.get("uuid"), d.get("pci")
        if uuid and uuid in nvml_by_uuid:
            out.append(nvml_by_uuid[uuid] // 1024 ** 2)
        elif pci and pci in amd_by_pci:
            out.append(amd_by_pci[pci] // 1024 ** 2)
        else:
            out.append(None)
    return out
```

- [ ] **Step 5: `Core/gpu_info.py`를 v2로 전면 교체**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/gpu_info.py
# Vulkan 기반 GPU 열거·VRAM 총량 조회 (NVIDIA/AMD/Intel 공통, Windows/리눅스).
# 실시간 사용량은 Core/vram_usage.py(플랫폼별 provider)가 담당한다.
# UI(1초 폴링)와 서버(/hb/state)가 공용으로 쓴다. 인스턴스는 최초 1회만
# 생성하고, 조회 실패 시에만 재생성한다.
#
# 인덱스 계약: gpu_id는 vkEnumeratePhysicalDevices 열거 순서 그대로다.
# llama.cpp(Vulkan 백엔드)의 GGML_VK_VISIBLE_DEVICES가 같은 순서를 쓰므로
# 혼합 벤더 환경에서도 선택 인덱스가 어긋나지 않는다. 소프트웨어 장치
# (VK_PHYSICAL_DEVICE_TYPE_CPU, llvmpipe 등)는 목록에서 빼되 인덱스는
# 건너뛴 채 유지한다.
# ──────────────────────────────────────────────────────────────────────────────
import ctypes
import logging
import sys
from typing import Any, Dict, List, Optional

from Core import vram_usage

logger = logging.getLogger("system.gpu_info")

_IS_WINDOWS = sys.platform == "win32"
# Vulkan 호출 규약: Windows x86의 __stdcall / 그 외 cdecl (x64에서는 사실상 동일)
_FUNCTYPE = ctypes.WINFUNCTYPE if _IS_WINDOWS else ctypes.CFUNCTYPE

# ── Vulkan ABI 상수 (vulkan_core.h) ──────────────────────────────────────────
_VK_SUCCESS = 0
_VK_INCOMPLETE = 5
_VK_ERROR_INCOMPATIBLE_DRIVER = -9
_VK_API_VERSION_1_0 = 1 << 22
_VK_API_VERSION_1_1 = (1 << 22) | (1 << 12)
_VK_STRUCTURE_TYPE_APPLICATION_INFO = 0
_VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO = 1
_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_PROPERTIES_2 = 1000059001
_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_ID_PROPERTIES = 1000071004
_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_PCI_BUS_INFO_PROPERTIES_EXT = 1000212000
VK_PHYSICAL_DEVICE_TYPE_CPU = 4
_VK_MEMORY_HEAP_DEVICE_LOCAL_BIT = 0x1
_VK_MAX_MEMORY_TYPES = 32
_VK_MAX_MEMORY_HEAPS = 16
_PCI_BUS_INFO_EXT = b"VK_EXT_pci_bus_info"


# ── Vulkan ABI 구조체 ────────────────────────────────────────────────────────
class _VkApplicationInfo(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("pApplicationName", ctypes.c_char_p),
        ("applicationVersion", ctypes.c_uint32),
        ("pEngineName", ctypes.c_char_p),
        ("engineVersion", ctypes.c_uint32),
        ("apiVersion", ctypes.c_uint32),
    ]


class _VkInstanceCreateInfo(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("flags", ctypes.c_uint32),
        ("pApplicationInfo", ctypes.POINTER(_VkApplicationInfo)),
        ("enabledLayerCount", ctypes.c_uint32),
        ("ppEnabledLayerNames", ctypes.POINTER(ctypes.c_char_p)),
        ("enabledExtensionCount", ctypes.c_uint32),
        ("ppEnabledExtensionNames", ctypes.POINTER(ctypes.c_char_p)),
    ]


class _VkPhysicalDeviceProperties(ctypes.Structure):
    # limits/sparseProperties(실제 524B)는 읽지 않으므로 넉넉한 8바이트 정렬
    # 패딩으로 대체한다. 드라이버는 실제 구조체 크기만큼만 쓰므로 과할당은 안전.
    _fields_ = [
        ("apiVersion", ctypes.c_uint32),
        ("driverVersion", ctypes.c_uint32),
        ("vendorID", ctypes.c_uint32),
        ("deviceID", ctypes.c_uint32),
        ("deviceType", ctypes.c_uint32),
        ("deviceName", ctypes.c_char * 256),
        ("pipelineCacheUUID", ctypes.c_uint8 * 16),
        ("_limits_and_sparse", ctypes.c_uint64 * 160),
    ]


class _VkPhysicalDeviceProperties2(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("properties", _VkPhysicalDeviceProperties),
    ]


class _VkPhysicalDeviceIDProperties(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("deviceUUID", ctypes.c_uint8 * 16),
        ("driverUUID", ctypes.c_uint8 * 16),
        ("deviceLUID", ctypes.c_uint8 * 8),
        ("deviceNodeMask", ctypes.c_uint32),
        ("deviceLUIDValid", ctypes.c_uint32),
    ]


class _VkPhysicalDevicePCIBusInfoPropertiesEXT(ctypes.Structure):
    _fields_ = [
        ("sType", ctypes.c_int),
        ("pNext", ctypes.c_void_p),
        ("pciDomain", ctypes.c_uint32),
        ("pciBus", ctypes.c_uint32),
        ("pciDevice", ctypes.c_uint32),
        ("pciFunction", ctypes.c_uint32),
    ]


class _VkMemoryType(ctypes.Structure):
    _fields_ = [("propertyFlags", ctypes.c_uint32), ("heapIndex", ctypes.c_uint32)]


class _VkMemoryHeap(ctypes.Structure):
    _fields_ = [("size", ctypes.c_uint64), ("flags", ctypes.c_uint32)]


class _VkPhysicalDeviceMemoryProperties(ctypes.Structure):
    _fields_ = [
        ("memoryTypeCount", ctypes.c_uint32),
        ("memoryTypes", _VkMemoryType * _VK_MAX_MEMORY_TYPES),
        ("memoryHeapCount", ctypes.c_uint32),
        ("memoryHeaps", _VkMemoryHeap * _VK_MAX_MEMORY_HEAPS),
    ]


class _VkExtensionProperties(ctypes.Structure):
    _fields_ = [("extensionName", ctypes.c_char * 256), ("specVersion", ctypes.c_uint32)]


# ── 런타임 로드 (그래픽 드라이버가 설치돼 있으면 존재한다) ───────────────────
def _load_vulkan():
    if _IS_WINDOWS:
        return ctypes.WinDLL("vulkan-1")
    last_err = None
    for name in ("libvulkan.so.1", "libvulkan.so"):
        try:
            return ctypes.CDLL(name)
        except OSError as e:
            last_err = e
    raise OSError(f"libvulkan.so.1 로드 실패: {last_err}")


try:
    _vk = _load_vulkan()
    _HAS_VULKAN = True
    _VULKAN_IMPORT_ERROR = None
except Exception as _e:
    _vk = None
    _HAS_VULKAN = False
    _VULKAN_IMPORT_ERROR = f"{type(_e).__name__}: {_e}"

if _HAS_VULKAN:
    _vk.vkCreateInstance.restype = ctypes.c_int
    _vk.vkDestroyInstance.restype = None
    _vk.vkEnumeratePhysicalDevices.restype = ctypes.c_int
    _vk.vkGetPhysicalDeviceProperties.restype = None
    _vk.vkGetPhysicalDeviceMemoryProperties.restype = None
    _vk.vkEnumerateDeviceExtensionProperties.restype = ctypes.c_int
    _vk.vkGetInstanceProcAddr.restype = ctypes.c_void_p
    _vk.vkGetInstanceProcAddr.argtypes = [ctypes.c_void_p, ctypes.c_char_p]

# ── 세션 상태 ────────────────────────────────────────────────────────────────
_LAST_GPU_ERROR: str | None = None
_DEVICE_ERRORS: Dict[int, str] = {}
_PCI_EXT_CACHE: Dict[int, bool] = {}  # 장치별 VK_EXT_pci_bus_info 지원 여부 캐시
_INSTANCE: Optional[ctypes.c_void_p] = None
_PROPS2_FN = None  # vkGetPhysicalDeviceProperties2 포인터 (1.0 전용 환경이면 None)


def get_gpu_status() -> str | None:
    """마지막 GPU 목록 조회의 실패 사유를 돌려준다. 정상이면 None."""
    if not _HAS_VULKAN:
        return f"Vulkan 런타임 로드 실패(그래픽 드라이버 확인 필요): {_VULKAN_IMPORT_ERROR}"
    return _LAST_GPU_ERROR


def _set_gpu_error(msg: str):
    global _LAST_GPU_ERROR
    if msg != _LAST_GPU_ERROR:
        logger.warning(f"GPU 목록 조회 실패: {msg}")
    _LAST_GPU_ERROR = msg


def _create_instance() -> ctypes.c_void_p:
    """Vulkan 인스턴스를 만든다. 1.1을 요청하되, 구형 로더면 1.0으로 재시도한다.
    (1.0으로만 만들어지면 uuid/luid 매칭 키가 빠져 사용량이 None이 된다.)"""
    instance = ctypes.c_void_p()
    res = _VK_ERROR_INCOMPATIBLE_DRIVER
    for api_version in (_VK_API_VERSION_1_1, _VK_API_VERSION_1_0):
        app_info = _VkApplicationInfo(
            sType=_VK_STRUCTURE_TYPE_APPLICATION_INFO,
            pApplicationName=b"Lucia",
            apiVersion=api_version,
        )
        create_info = _VkInstanceCreateInfo(
            sType=_VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO,
            pApplicationInfo=ctypes.pointer(app_info),
        )
        res = _vk.vkCreateInstance(ctypes.byref(create_info), None, ctypes.byref(instance))
        if res == _VK_SUCCESS:
            return instance
        if res != _VK_ERROR_INCOMPATIBLE_DRIVER:
            break
    raise RuntimeError(f"vkCreateInstance 실패 (VkResult={res})")


def _load_props2_fn(instance):
    """uuid/luid/pci 매칭 키 조회용 vkGetPhysicalDeviceProperties2 포인터를 얻는다.
    1.0 전용 구형 환경이면 None → 매칭 키 없이 동작(사용량 None)."""
    if _vk is None:
        return None
    proto = _FUNCTYPE(None, ctypes.c_void_p,
                      ctypes.POINTER(_VkPhysicalDeviceProperties2))
    for name in (b"vkGetPhysicalDeviceProperties2",
                 b"vkGetPhysicalDeviceProperties2KHR"):
        addr = _vk.vkGetInstanceProcAddr(instance, name)
        if addr:
            return proto(addr)
    return None


def _destroy_instance():
    if _INSTANCE is not None and _vk is not None:
        try:
            _vk.vkDestroyInstance(_INSTANCE, None)
        except Exception:
            pass


def _ensure_instance() -> bool:
    global _INSTANCE, _PROPS2_FN
    if _INSTANCE is not None:
        return True
    try:
        _INSTANCE = _create_instance()
    except Exception as e:
        _set_gpu_error(f"Vulkan 초기화 실패(그래픽 드라이버 확인 필요): {e}")
        return False
    _PROPS2_FN = _load_props2_fn(_INSTANCE)
    return True


def _reset_instance():
    """조회 실패 시 다음 호출에서 재초기화하도록 인스턴스를 닫는다."""
    global _INSTANCE, _PROPS2_FN
    _destroy_instance()
    _INSTANCE = None
    _PROPS2_FN = None
    _PCI_EXT_CACHE.clear()


def _enumerate_devices() -> List[ctypes.c_void_p]:
    count = ctypes.c_uint32(0)
    res = _vk.vkEnumeratePhysicalDevices(_INSTANCE, ctypes.byref(count), None)
    if res != _VK_SUCCESS:
        raise RuntimeError(f"vkEnumeratePhysicalDevices 실패 (VkResult={res})")
    if count.value == 0:
        return []
    handles = (ctypes.c_void_p * count.value)()
    res = _vk.vkEnumeratePhysicalDevices(_INSTANCE, ctypes.byref(count), handles)
    if res not in (_VK_SUCCESS, _VK_INCOMPLETE):
        raise RuntimeError(f"vkEnumeratePhysicalDevices 실패 (VkResult={res})")
    return [ctypes.c_void_p(h) for h in handles[: count.value]]


def _supports_pci_ext(dev, index: int) -> bool:
    """VK_EXT_pci_bus_info 지원 여부. 확장 열거가 비싸므로(1초 폴링) 인스턴스
    수명 동안 캐시한다."""
    cached = _PCI_EXT_CACHE.get(index)
    if cached is not None:
        return cached
    supported = False
    count = ctypes.c_uint32(0)
    res = _vk.vkEnumerateDeviceExtensionProperties(dev, None, ctypes.byref(count), None)
    if res == _VK_SUCCESS and count.value:
        exts = (_VkExtensionProperties * count.value)()
        res = _vk.vkEnumerateDeviceExtensionProperties(dev, None, ctypes.byref(count), exts)
        if res in (_VK_SUCCESS, _VK_INCOMPLETE):
            supported = any(e.extensionName == _PCI_BUS_INFO_EXT
                            for e in exts[: count.value])
    _PCI_EXT_CACHE[index] = supported
    return supported


def _query_device(dev, index: int) -> Dict[str, Any]:
    """장치 하나의 원시 정보를 조회한다.
    반환: {"name": str, "device_type": int,
           "heaps": [(size_bytes, is_device_local)],
           "uuid": bytes|None, "luid": bytes|None, "pci": str|None}"""
    props = _VkPhysicalDeviceProperties()
    _vk.vkGetPhysicalDeviceProperties(dev, ctypes.byref(props))

    uuid = luid = pci = None
    if _PROPS2_FN is not None:
        idp = _VkPhysicalDeviceIDProperties(
            sType=_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_ID_PROPERTIES)
        pcip = None
        if _supports_pci_ext(dev, index):
            pcip = _VkPhysicalDevicePCIBusInfoPropertiesEXT(
                sType=_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_PCI_BUS_INFO_PROPERTIES_EXT)
            idp.pNext = ctypes.cast(ctypes.pointer(pcip), ctypes.c_void_p)
        props2 = _VkPhysicalDeviceProperties2(
            sType=_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_PROPERTIES_2,
            pNext=ctypes.cast(ctypes.pointer(idp), ctypes.c_void_p))
        _PROPS2_FN(dev, ctypes.byref(props2))
        uuid = bytes(idp.deviceUUID)
        if idp.deviceLUIDValid:
            luid = bytes(idp.deviceLUID)
        if pcip is not None:
            # sysfs PCI 주소 형식("0000:0b:00.0")과 그대로 비교되도록 맞춘다
            pci = f"{pcip.pciDomain:04x}:{pcip.pciBus:02x}:{pcip.pciDevice:02x}.{pcip.pciFunction:x}"

    mem = _VkPhysicalDeviceMemoryProperties()
    _vk.vkGetPhysicalDeviceMemoryProperties(dev, ctypes.byref(mem))
    heaps = [(int(mem.memoryHeaps[i].size),
              bool(mem.memoryHeaps[i].flags & _VK_MEMORY_HEAP_DEVICE_LOCAL_BIT))
             for i in range(mem.memoryHeapCount)]
    return {"name": props.deviceName.decode("utf-8", errors="replace"),
            "device_type": int(props.deviceType), "heaps": heaps,
            "uuid": uuid, "luid": luid, "pci": pci}


def _build_info(index: int, raw: Dict[str, Any]) -> Optional[Dict[str, Any]]:
    """원시 조회 결과 → UI/서버 공용 dict. 소프트웨어(CPU) 장치는 None(목록 제외).

    총량은 최대 DEVICE_LOCAL 힙(MB): ReBAR 환경은 DEVICE_LOCAL 힙이 2개
    (실 VRAM + ReBAR성 풀) 잡혀 합산하면 ~19% 과대 계상된다(실측).
    사용량은 여기서 채우지 않는다 — vram_usage(플랫폼 provider)가 채운다."""
    if raw["device_type"] == VK_PHYSICAL_DEVICE_TYPE_CPU:
        return None
    total = max((size for size, device_local in raw["heaps"] if device_local),
                default=0)
    return {
        "gpu_id": index,
        "gpu_name": raw["name"],
        "gpu_used": None,
        "gpu_total": total // 1024 ** 2,
    }


def get_all_vram_info() -> List[Dict[str, Any]]:
    global _LAST_GPU_ERROR
    infos: List[Dict[str, Any]] = []
    if not _HAS_VULKAN:
        return infos
    if not _ensure_instance():
        return infos
    try:
        devices = _enumerate_devices()
        failed = 0
        raws: List[Dict[str, Any]] = []
        for i, dev in enumerate(devices):
            # GPU 하나가 이상 상태여도 나머지 GPU는 계속 나열한다
            try:
                raw = _query_device(dev, i)
            except Exception as e:
                msg = f"{type(e).__name__}: {e}"
                if _DEVICE_ERRORS.get(i) != msg:
                    _DEVICE_ERRORS[i] = msg
                    logger.warning(f"GPU {i} 정보 조회 실패, 목록에서 제외: {msg}")
                failed += 1
                continue
            _DEVICE_ERRORS.pop(i, None)
            info = _build_info(i, raw)
            if info is not None:
                infos.append(info)
                raws.append(raw)
        if infos:
            keys = [{"uuid": r.get("uuid"), "luid": r.get("luid"), "pci": r.get("pci")}
                    for r in raws]
            for info, used in zip(infos, vram_usage.get_usage_mb(keys)):
                info["gpu_used"] = used
        if devices and not infos and failed:
            _set_gpu_error(f"GPU {len(devices)}개가 감지되었으나 정보 조회에 모두 실패")
        else:
            _LAST_GPU_ERROR = None
    except Exception as e:
        _set_gpu_error(f"GPU 목록 조회 실패: {e}")
        _reset_instance()
    return infos


# 과도기 별칭 — Ui/gpu_panel.py가 아직 이 이름을 부른다. Task 2에서 UI가
# get_gpu_status로 전환하면서 이 줄을 제거한다.
get_nvml_status = get_gpu_status
```

- [ ] **Step 6: 테스트 통과 확인**

Run: `python -m pytest tests/test_vram_info.py tests/test_vram_usage.py -v`
Expected: 19개 전부 PASS (vram_info 12 + vram_usage 7)

기존 스위트 회귀 확인: `python -m pytest tests/ -q` → 전부 PASS

- [ ] **Step 7: 실 GPU 스모크 (Windows 경로)**

Run: `python -c "import Core.gpu_info as g; import json; print(json.dumps(g.get_all_vram_info(), ensure_ascii=False)); print('status:', g.get_gpu_status())"`
Expected: RTX A6000이 `gpu_total` ≈ 48565(합산 58278이 아님), `gpu_used` ≈ nvidia-smi memory.used ±2% 로 출력, `status: None`

- [ ] **Step 8: 커밋**

```bash
git add Core/gpu_info.py Core/vram_usage.py tests/test_vram_info.py tests/test_vram_usage.py
git commit -m "fix: GPU 총량=최대 힙·사용량=OS provider(PDH/NVML/sysfs) — 실측 반영, 리눅스 지원"
```

---

### Task 2: `Ui/gpu_panel.py` 벤더 중립 문구·사용량 미지원 표시

**Files:**
- Modify: `Ui/gpu_panel.py`
- Test: `tests/test_ui_controllers.py`

- [ ] **Step 1: 기존 테스트 2건 갱신 + 신규 테스트 1건 추가**

`tests/test_ui_controllers.py`의 `test_update_gpu_info_shows_failure_reason_when_no_gpus`에서 monkeypatch 대상과 메시지를 교체한다:

```python
    monkeypatch.setattr(
        gpu_info, "get_gpu_status",
        lambda: "Vulkan 초기화 실패(그래픽 드라이버 확인 필요): Driver Not Loaded",
        raising=False,
    )
```

(같은 테스트의 `assert "Driver Not Loaded" in w.GpuLabel0.toolTip()`은 그대로 둔다.)

`test_update_gpu_info_keeps_plain_no_gpu_when_nvml_healthy`는 함수명과 monkeypatch를 함께 교체한다:

```python
def test_update_gpu_info_keeps_plain_no_gpu_when_vulkan_healthy(qapp, monkeypatch):
    """Vulkan은 정상인데 GPU가 정말 없는 경우에는 기존처럼 'No GPU' 표시를
    유지해야 한다(실패 안내를 띄우면 오히려 혼란)."""
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: None, raising=False)
```

(본문 나머지는 기존과 동일.)

신규 테스트를 GPU 회귀 테스트 구역(`test_update_gpu_usage_does_not_rebuild_when_list_already_built` 아래)에 추가한다:

```python
def test_update_gpu_usage_shows_placeholder_when_usage_unsupported(qapp, monkeypatch):
    """VK_EXT_memory_budget 미지원 드라이버: 사용량(gpu_used=None)은 자리 표시로,
    총량은 정상 표시해야 한다."""
    monkeypatch.setattr(gpu_info, "get_all_vram_info",
                        lambda: [{"gpu_name": "AMD Radeon RX 6600",
                                  "gpu_used": None, "gpu_total": 8192}])
    w = SimpleNamespace(GpuPercentLabel0=QLabel())
    fake_self = SimpleNamespace(w=w, _known_gpu_count=1, update_gpu_info=lambda: None)

    GpuPanel.update_gpu_usage(fake_self)

    assert "--%" in w.GpuPercentLabel0.text()
    assert "8192MB" in w.GpuPercentLabel0.text()
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v -k "gpu_usage or gpu_info"`
Expected: 갱신 2건 FAIL(gpu_panel이 아직 과도기 별칭 `get_nvml_status`를 호출해, 테스트가 심은 `get_gpu_status` 대체가 적용되지 않음), 신규 1건은 `--%` 미포함으로 FAIL

- [ ] **Step 3: `Ui/gpu_panel.py` 수정**

파일 머리 주석(2~4행)을 다음으로 교체:

```python
# Ui/gpu_panel.py
# LLM 탭의 GPU 슬롯 위젯(이미지·라벨·체크박스·스핀박스) 셋업과
# 1초 주기 VRAM 사용량 모니터링(Vulkan 기반, 전 벤더).
# 5슬롯 상한은 의도된 설계(.ui 위젯 5세트).
```

`update_gpu_info`의 실패 안내 블록(49~59행)을 교체:

```python
        # 목록이 비었을 때, 'GPU가 진짜 없음'과 'Vulkan 드라이버/런타임 문제로 조회
        # 실패'를 사용자가 구분할 수 있게 실패 사유를 라벨/툴팁으로 노출한다.
        if not gpu_infos:
            status = gpu_info.get_gpu_status()
            if status:
                logger.warning(f"GPU 목록 조회 실패 사유: {status}")
                for lbl_name in ("GpuLabel0",):
                    lbl = getattr(self.w, lbl_name, None)
                    if lbl:
                        lbl.setText("GPU 감지 실패")
                        lbl.setToolTip(status)
```

`update_gpu_usage`의 텍스트 조립 블록(134~141행)을 교체:

```python
                text = "N/A"
                if i < len(gpu_infos):
                    info = gpu_infos[i]
                    used = info.get('gpu_used')
                    total = info.get('gpu_total', 1) or 1
                    if used is None:
                        # VK_EXT_memory_budget 미지원 드라이버 — 총량만 표시
                        text = f"--% (사용량 미지원 / {total}MB)"
                    else:
                        percent = (used / total) * 100
                        text = f"{percent:.1f}% ({used}MB / {total}MB)"
```

`update_gpu_usage` docstring 위 주석(125~127행)의 "NVML 일시 실패" 표현을 "Vulkan 일시 실패"로 바꾼다.

마지막으로 `Core/gpu_info.py` 말미의 과도기 별칭 세 줄(주석 2줄 + `get_nvml_status = get_gpu_status`)을 삭제한다 — 이 시점부터 호출처가 없다.

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_ui_controllers.py tests/test_vram_info.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/gpu_info.py Ui/gpu_panel.py tests/test_ui_controllers.py
git commit -m "feat: LLM 탭 GPU 표시 벤더 중립화 — 사용량 미지원 드라이버 자리 표시"
```

---

### Task 3: 슬롯 위치 ↔ Vulkan gpu_id 매핑 정리 (`collect_gpu_settings` / `_apply_gpu_config` / `_validate_gpu_config`)

소프트웨어 장치가 필터링되면 UI 슬롯 위치와 Vulkan 인덱스가 어긋날 수 있다. `GPU_INDEX`(→`GGML_VK_VISIBLE_DEVICES`)와 `GPU_SPLIT`(→`select_active_tensor_split`)은 gpu_id 기준으로, 위젯 접근은 슬롯 위치 기준으로 분리한다.

**Files:**
- Modify: `Ui/gpu_panel.py` (`collect_gpu_settings`)
- Modify: `Ui/config_binding.py` (`_validate_gpu_config`, `_apply_gpu_config`)
- Test: `tests/test_ui_controllers.py`

- [ ] **Step 1: 테스트 4건 추가**

`tests/test_ui_controllers.py`의 상단 import에 `QCheckBox`를 추가한다
(`from PyQt5.QtWidgets import QApplication, QCheckBox, QDoubleSpinBox, QLabel, QRadioButton, QWidget`).

GPU 회귀 테스트 구역 끝에 추가:

```python
def test_collect_gpu_settings_uses_vulkan_index_when_device_filtered(qapp, monkeypatch):
    """소프트웨어 장치가 걸러져 슬롯 위치와 gpu_id가 어긋나도, GPU_INDEX/GPU_SPLIT은
    Vulkan 인덱스(gpu_id) 기준이어야 GGML_VK_VISIBLE_DEVICES·tensor_split과 맞는다."""
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [
        {"gpu_id": 1, "gpu_name": "RTX 4090", "gpu_used": 0, "gpu_total": 24576},
        {"gpu_id": 2, "gpu_name": "RX 7900", "gpu_used": 0, "gpu_total": 24560},
    ])
    w = SimpleNamespace(
        GpuCheckBox0=SimpleNamespace(isChecked=lambda: True),
        GpuSpinBox0=SimpleNamespace(value=lambda: 70.0),
        GpuCheckBox1=SimpleNamespace(isChecked=lambda: True),
        GpuSpinBox1=SimpleNamespace(value=lambda: 30.0),
    )
    fake_self = SimpleNamespace(w=w)

    gpu_index_str, gpu_split_str, gpu_list = GpuPanel.collect_gpu_settings(fake_self)

    assert gpu_index_str == "1,2"
    # 위치 = gpu_id (슬롯 0 자리는 필터된 장치 몫이라 "0")
    assert gpu_split_str == "0,70.0,30.0"
    assert [g["index"] for g in gpu_list] == [1, 2]


def test_collect_gpu_settings_unchanged_when_no_filtering(qapp, monkeypatch):
    """필터링이 없으면(gpu_id == 슬롯 위치) 기존 동작과 동일해야 한다."""
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [
        {"gpu_id": 0, "gpu_name": "RTX 4090", "gpu_used": 0, "gpu_total": 24576},
        {"gpu_id": 1, "gpu_name": "RTX 3060", "gpu_used": 0, "gpu_total": 12288},
    ])
    w = SimpleNamespace(
        GpuCheckBox0=SimpleNamespace(isChecked=lambda: True),
        GpuSpinBox0=SimpleNamespace(value=lambda: 100.0),
        GpuCheckBox1=SimpleNamespace(isChecked=lambda: False),
        GpuSpinBox1=SimpleNamespace(value=lambda: 50.0),
    )
    fake_self = SimpleNamespace(w=w)

    gpu_index_str, gpu_split_str, gpu_list = GpuPanel.collect_gpu_settings(fake_self)

    assert gpu_index_str == "0"
    assert gpu_split_str == "100.0,0"
    assert [g["enabled"] for g in gpu_list] == [True, False]


def test_validate_gpu_config_detects_index_change(qapp):
    """열거 순서(gpu_id)가 달라졌으면 저장된 GPU 구성을 무효로 봐야 한다."""
    saved = [{"index": 0, "name": "RTX 4090", "total_mb": 24576}]
    current = [{"gpu_id": 1, "gpu_name": "RTX 4090", "gpu_total": 24576}]

    assert ConfigBinder._validate_gpu_config(SimpleNamespace(), saved, current) is False


def test_apply_gpu_config_maps_saved_index_to_slot(qapp):
    """저장된 index(gpu_id)와 슬롯 위치가 어긋난 경우: 위젯은 슬롯(목록 순서)으로,
    체크 여부는 GPU_INDEX(gpu_id) 기준으로 매핑되어야 한다."""
    w = SimpleNamespace(
        GpuCheckBox0=QCheckBox(), GpuSpinBox0=QDoubleSpinBox(),
        GpuCheckBox1=QCheckBox(), GpuSpinBox1=QDoubleSpinBox(),
    )
    w.GpuSpinBox0.setMaximum(100.0)
    w.GpuSpinBox1.setMaximum(100.0)
    fake_self = SimpleNamespace(
        w=w, gpu=SimpleNamespace(update_parallel_checkbox_state=lambda: None))
    saved = [
        {"index": 1, "name": "RTX 4090", "total_mb": 24576, "ratio_percent": 70.0},
        {"index": 2, "name": "RX 7900", "total_mb": 24560, "ratio_percent": 30.0},
    ]
    data = {"GPU_INDEX": "2"}  # gpu_id 2만 활성

    ConfigBinder._apply_gpu_config(fake_self, data, saved, True)

    assert w.GpuCheckBox0.isChecked() is False  # 슬롯0 = gpu_id 1 → 비활성
    assert w.GpuCheckBox1.isChecked() is True   # 슬롯1 = gpu_id 2 → 활성
    assert w.GpuSpinBox0.value() == 70.0
    assert w.GpuSpinBox1.value() == 30.0
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v -k "collect_gpu or validate_gpu or apply_gpu"`
Expected: 신규 4건 중 `unchanged_when_no_filtering`를 제외한 3건 FAIL (`unchanged` 케이스는 기존 구현도 통과할 수 있음 — 통과해도 무방)

- [ ] **Step 3: `Ui/gpu_panel.py`의 `collect_gpu_settings` 교체**

```python
    def collect_gpu_settings(self):
        """save_config용: 현재 위젯 상태에서 GPU 설정 값을 수집한다.
        반환: (gpu_index_str, gpu_split_str, gpu_list)

        위젯 접근은 슬롯 위치(목록 순서), GPU_INDEX/GPU_SPLIT 값은 Vulkan
        열거 인덱스(gpu_id) 기준이다 — 소프트웨어 장치가 목록에서 걸러지면
        둘이 어긋날 수 있고, GGML_VK_VISIBLE_DEVICES·tensor_split은 gpu_id를
        쓰기 때문이다."""
        active_gpu_indices = []
        gpu_list = []
        current_gpus = gpu_info.get_all_vram_info()

        max_id = max((g["gpu_id"] for g in current_gpus), default=-1)
        gpu_split_values = ["0"] * (max_id + 1)

        for slot, gpu in enumerate(current_gpus):
            chk = getattr(self.w, f"GpuCheckBox{slot}", None)
            spin = getattr(self.w, f"GpuSpinBox{slot}", None)

            enabled = chk.isChecked() if chk else False
            ratio_percent = spin.value() if spin else 0.0

            if enabled:
                active_gpu_indices.append(str(gpu["gpu_id"]))
                gpu_split_values[gpu["gpu_id"]] = str(ratio_percent)

            gpu_list.append({
                "index": gpu["gpu_id"],
                "name": gpu["gpu_name"],
                "total_mb": gpu["gpu_total"],
                "enabled": enabled,
                "ratio_percent": ratio_percent
            })

        gpu_index_str = ",".join(active_gpu_indices) if active_gpu_indices else "0"
        gpu_split_str = ",".join(gpu_split_values) if gpu_split_values else ""

        return gpu_index_str, gpu_split_str, gpu_list
```

- [ ] **Step 4: `Ui/config_binding.py`의 `_validate_gpu_config`·`_apply_gpu_config` 교체**

```python
    def _validate_gpu_config(self, saved_gpus, current_gpus):
        """저장된 GPU 정보와 현재 시스템 정보가 일치하는지 확인"""
        if not saved_gpus or len(saved_gpus) != len(current_gpus):
            return False

        for i, saved in enumerate(saved_gpus):
            current = current_gpus[i]
            if (saved.get("name") != current["gpu_name"]
                    or saved.get("total_mb") != current["gpu_total"]
                    or saved.get("index") != current["gpu_id"]):
                logger.warning(f"GPU 변경 감지: 저장됨={saved.get('name')}, 현재={current['gpu_name']}")
                return False
        return True
```

```python
    def _apply_gpu_config(self, data, saved_gpus, is_valid):
        """GPU 관련 설정(체크박스, 스핀박스) 반영.
        위젯은 슬롯 위치(목록 순서), 저장된 index는 Vulkan gpu_id — 슬롯별로 매핑한다."""
        # LLM GPU 선택 및 할당량
        if is_valid:
            gpu_index_str = str(data.get("GPU_INDEX", "0"))
            try:
                active_indices = [int(x.strip()) for x in gpu_index_str.split(",") if x.strip().isdigit()]
            except Exception:
                active_indices = [0]

            for slot, saved in enumerate(saved_gpus[:5]):
                chk = getattr(self.w, f"GpuCheckBox{slot}", None)
                if chk: chk.setChecked(saved.get("index") in active_indices)
                spin = getattr(self.w, f"GpuSpinBox{slot}", None)
                if spin:
                    try:
                        spin.setValue(float(saved.get("ratio_percent", saved.get("limit_gb", 0))))
                    except Exception:
                        pass

            for slot in range(len(saved_gpus), 5):
                chk = getattr(self.w, f"GpuCheckBox{slot}", None)
                if chk: chk.setChecked(False)

        self.gpu.update_parallel_checkbox_state()
```

- [ ] **Step 5: 테스트 통과 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v`
Expected: 전부 PASS

- [ ] **Step 6: 커밋**

```bash
git add Ui/gpu_panel.py Ui/config_binding.py tests/test_ui_controllers.py
git commit -m "fix: GPU 설정 저장/복원을 Vulkan gpu_id 기준으로 — 슬롯 위치와 분리"
```

**참고(의도된 1회성 마이그레이션):** NVML 시절 저장된 config는 총량(MB) 값이 Vulkan 힙 합산과 달라 최초 로드에서 `_validate_gpu_config`가 False를 반환하고, GPU 설정이 기본값(전체 활성·100%)으로 시작한다. 이는 기존 "GPU 변경 감지" 경로와 동일한 의도된 동작이다.

---

### Task 4: `Ui/server_control.py` CUDA 환경변수 제거

**Files:**
- Modify: `Ui/server_control.py:212-216`, `Ui/server_control.py:401-402`
- Modify: `Core/LlamaCpp/gpu_config.py:14` (주석만)

- [ ] **Step 1: LLM 기동 환경변수 블록 교체**

`Ui/server_control.py` 212~216행을 다음으로 교체:

```python
        # GPU 설정 적용 (LLM 전용 — TTS는 ONNX 서버가 EP를 자동 선택)
        # 인덱스는 Vulkan 열거 순서(gpu_info의 gpu_id) 기준이다.
        if server_config.LLM.GPU_INDEX:
            env_llm.insert("GGML_VK_VISIBLE_DEVICES", str(server_config.LLM.GPU_INDEX))
```

- [ ] **Step 2: `_prepare_environment`의 CUDA_DEVICE_ORDER 제거**

`Ui/server_control.py` 401~402행의 아래 두 줄을 삭제:

```python
        # GPU 순서 고정 (PCI Bus ID 기준)
        env.insert("CUDA_DEVICE_ORDER", "PCI_BUS_ID")
```

(Vulkan 프리빌드는 CUDA 변수를 읽지 않고, GPU 순서는 Vulkan 열거 순서로 고정된다.)

- [ ] **Step 3: `Core/LlamaCpp/gpu_config.py` 주석 갱신**

14행의 docstring 한 줄을 교체:

```python
    gpu_index_csv: 활성 GPU 인덱스 CSV (예: "1,2"). GGML_VK_VISIBLE_DEVICES와 동일한 값(Vulkan 열거 인덱스).
```

- [ ] **Step 4: 관련 테스트 통과 확인**

Run: `python -m pytest tests/test_server_control.py tests/test_server_args.py tests/test_gpu_config.py -v`
Expected: 전부 PASS (CUDA 변수를 단언하는 테스트는 없음 — 실패 시 해당 단언을 GGML_VK 기준으로 갱신)

- [ ] **Step 5: 커밋**

```bash
git add Ui/server_control.py Core/LlamaCpp/gpu_config.py
git commit -m "chore: CUDA 환경변수 주입 제거 — GPU 인덱스는 GGML_VK_VISIBLE_DEVICES 단일화"
```

---

### Task 5: `requirements.txt` nvidia-ml-py 주석 갱신 (v2: 제거 취소, 용도 변경 유지)

**Files:**
- Modify: `requirements.txt:41-45`

- [ ] **Step 1: pynvml 블록 주석 교체**

`requirements.txt` 41~45행의 블록을 아래로 교체한다 (패키지는 유지):

```
# GPU 사용량 (리눅스 NVIDIA 전용 — Core/vram_usage.py가 UUID 매칭으로 사용)
# 열거·총량은 Vulkan(ctypes) 직접 호출이라 pip 의존성이 없고, Windows 사용량은
# PDH 성능 카운터를 쓴다. 'import pynvml'을 제공하는 공식 패키지는 nvidia-ml-py이다
# (PyPI의 'pynvml' 패키지는 deprecated — 둘을 같이 설치하지 말 것).
# 미설치여도 동작하며, 리눅스 NVIDIA에서 사용량만 '미지원'으로 표시된다.
nvidia-ml-py==13.595.45
```

- [ ] **Step 2: pynvml 잔존 참조 확인**

리포에서 `pynvml` 검색(Grep)이 `docs/` 밖에서는 `Core/vram_usage.py`(지연 import)와 `requirements.txt`에만 있는지 확인.
Expected: `Core/gpu_info.py`, `Ui/`, `tests/`에서 0건

- [ ] **Step 3: 커밋**

```bash
git add requirements.txt
git commit -m "chore: nvidia-ml-py 용도 변경 — 리눅스 NVIDIA 사용량 전용으로 유지"
```

---

### Task 6: 전체 검증 + 실환경 스모크

- [ ] **Step 1: 전체 테스트 실행**

Run: `python -m pytest tests/ -q`
Expected: 전체 PASS (기존 450+ 테스트 포함, 실패 0)

- [ ] **Step 2: 실 GPU 스모크 (ctypes 실호출 검증)**

Run: `python -c "import Core.gpu_info as g; import json; print(json.dumps(g.get_all_vram_info(), ensure_ascii=False)); print('status:', g.get_gpu_status())"`
Expected: 이 PC의 NVIDIA GPU가 이름·총 VRAM(최대 힙 기준)·사용량(MB)과 함께 출력되고 `status: None`. 사용량은 PDH 기반이며 `nvidia-smi --query-gpu=memory.used --format=csv` 값과 ±2% 이내여야 정상.

- [ ] **Step 3: 수동 스모크 항목을 사용자에게 안내 (자동화 불가)**

앱 실행 후: ① LLM 탭 GPU 목록에 장치 표시 ② 1초 사용량 갱신 ③ GPU 선택 후 서버 기동 시 llama-server가 해당 GPU 사용. 이 항목은 사용자 수동 확인으로 남긴다.

- [ ] **Step 4: 최종 커밋 (잔여 변경이 있으면)**

```bash
git add <수정된 파일들의 상대 경로>
git commit -m "test: GPU 벤더 중립화 전체 검증"
```
