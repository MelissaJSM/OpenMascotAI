# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/gpu_info.py
# Vulkan 기반 GPU 열거·VRAM 총량 조회 (NVIDIA/AMD/Intel 공통, Windows/리눅스).
# 실시간 사용량은 Core/hardware/vram_usage.py(플랫폼별 provider)가 담당한다.
# UI(1초 폴링)와 서버(/hb/state)가 공용으로 쓴다. 인스턴스는 최초 1회만
# 생성하고, 조회 실패 시에만 재생성한다.
#
# 인덱스 계약: gpu_id는 vkEnumeratePhysicalDevices 열거 순서 그대로다.
# llama.cpp(Vulkan 백엔드)의 GGML_VK_VISIBLE_DEVICES가 같은 순서를 쓰므로
# 혼합 벤더 환경에서도 선택 인덱스가 어긋나지 않는다. 소프트웨어 장치
# (VK_PHYSICAL_DEVICE_TYPE_CPU, llvmpipe 등)는 목록에서 빼되 인덱스는
# 건너뛴 채 유지한다.
#
# 스레드 계약: 전역 세션 상태(_INSTANCE·vram_usage의 PDH/NVML 핸들)를 여러 스레드가
# 공유한다 — 메인 서버는 이벤트 루프(monitoring·/hb/state)와 워밍업 스레드(onnx_device),
# 관리 서버는 asyncio.to_thread 워커 여럿이 동시에 부른다. 그래서 get_all_vram_info
# 전체를 _LOCK으로 직렬화한다(한 번 조회는 수 ms라 대기 비용이 무시할 만하다).
# ──────────────────────────────────────────────────────────────────────────────
import ctypes
import logging
import sys
import threading
import uuid as _uuid
from typing import Any, Dict, List, Optional

from Core.hardware import vram_usage
from Core.runtime.ui_text import exc_text, ui_text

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
    raise OSError(ui_text("libvulkan.so.1 로드 실패: {0}", last_err))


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
_LOCK = threading.Lock()  # 조회 1회(인스턴스 준비~사용량 수집)를 직렬화 — 위 스레드 계약 참고


def get_gpu_status() -> str | None:
    """마지막 GPU 목록 조회의 실패 사유를 돌려준다(ui_text — 웹이 번역). 정상이면 None."""
    if not _HAS_VULKAN:
        return ui_text("Vulkan 런타임 로드 실패(그래픽 드라이버 확인 필요): {0}", _VULKAN_IMPORT_ERROR)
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
            pApplicationName=b"OpenMascotAI",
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
    raise RuntimeError(ui_text("vkCreateInstance 실패 (VkResult={0})", res))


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
        _set_gpu_error(ui_text("Vulkan 초기화 실패(그래픽 드라이버 확인 필요): {0}", exc_text(e)))
        return False
    try:
        # FFI 호출 실패가 1초 폴링 호출자로 새지 않도록 인스턴스 생성과 분리한다.
        # 실패해도 인스턴스 자체는 유효하므로 매칭 키(uuid/luid/pci) 없이 계속한다.
        _PROPS2_FN = _load_props2_fn(_INSTANCE)
    except Exception as e:
        logger.warning(f"vkGetPhysicalDeviceProperties2 로드 실패, uuid/luid/pci 매칭 없이 진행: {e}")
        _PROPS2_FN = None
    return True


def _reset_instance():
    """조회 실패 시 다음 호출에서 재초기화하도록 인스턴스를 닫는다.
    재초기화 후에는 Vulkan 열거 인덱스가 바뀔 수 있으므로 인덱스별 캐시도 함께
    비워야 옛 인덱스의 에러 상태가 새 장치에 잘못 붙는 것을 막는다."""
    global _INSTANCE, _PROPS2_FN
    _destroy_instance()
    _INSTANCE = None
    _PROPS2_FN = None
    _PCI_EXT_CACHE.clear()
    _DEVICE_ERRORS.clear()


def _enumerate_devices() -> List[ctypes.c_void_p]:
    count = ctypes.c_uint32(0)
    res = _vk.vkEnumeratePhysicalDevices(_INSTANCE, ctypes.byref(count), None)
    if res != _VK_SUCCESS:
        raise RuntimeError(ui_text("vkEnumeratePhysicalDevices 실패 (VkResult={0})", res))
    if count.value == 0:
        return []
    handles = (ctypes.c_void_p * count.value)()
    res = _vk.vkEnumeratePhysicalDevices(_INSTANCE, ctypes.byref(count), handles)
    if res not in (_VK_SUCCESS, _VK_INCOMPLETE):
        raise RuntimeError(ui_text("vkEnumeratePhysicalDevices 실패 (VkResult={0})", res))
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
           "uuid": bytes|None, "luid": bytes|None, "pci": str|None,
           "vendor_id": int, "device_id": int, "driver_version": int}"""
    props = _VkPhysicalDeviceProperties()
    _vk.vkGetPhysicalDeviceProperties(dev, ctypes.byref(props))

    uuid = luid = pci = None
    if _PROPS2_FN is not None:
        idp = _VkPhysicalDeviceIDProperties(
            sType=_VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_ID_PROPERTIES)
        pcip = None
        # c_void_p 캐스트는 ctypes가 원본 객체를 keep-alive해주지 않으므로,
        # idp/pcip 로컬 참조를 _PROPS2_FN 호출이 끝날 때까지 유지해야 한다
        # (그렇지 않으면 GC가 회수해 pNext가 댕글링 포인터가 될 수 있다).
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
            "uuid": uuid, "luid": luid, "pci": pci,
            "vendor_id": int(props.vendorID), "device_id": int(props.deviceID),
            "driver_version": int(props.driverVersion)}


def _build_info(index: int, raw: Dict[str, Any]) -> Optional[Dict[str, Any]]:
    """원시 조회 결과 → UI/서버 공용 dict. 소프트웨어(CPU) 장치는 None(목록 제외).

    총량은 최대 DEVICE_LOCAL 힙(MB): ReBAR 환경은 DEVICE_LOCAL 힙이 2개
    (실 VRAM + ReBAR성 풀) 잡혀 합산하면 ~19% 과대 계상된다(실측).
    사용량은 여기서 채우지 않는다 — vram_usage(플랫폼 provider)가 채운다.
    gpu_luid/gpu_vendor_id/gpu_device_id는 onnx_device 매칭 키다.
    gpu_uuid는 Vulkan deviceUUID(NVIDIA에서는 CUDA UUID와 동일), gpu_driver_raw는
    driverVersion 원시값이다 — CUDA_VISIBLE_DEVICES=GPU-<uuid> 지정과 드라이버
    판정(Core/hardware/nvidia_driver.py)에 쓴다."""
    if raw["device_type"] == VK_PHYSICAL_DEVICE_TYPE_CPU:
        return None
    total = max((size for size, device_local in raw["heaps"] if device_local),
                default=0)
    luid = raw.get("luid")
    dev_uuid = raw.get("uuid")
    return {
        "gpu_id": index,
        "gpu_name": raw["name"],
        "gpu_used": None,
        "gpu_load": None,   # 부하 %(0~100), 측정 불가 None — vram_usage.get_metrics가 채운다
        "gpu_total": total // 1024 ** 2,
        "gpu_luid": int.from_bytes(luid, "little") if luid else None,
        "gpu_vendor_id": int(raw.get("vendor_id") or 0),
        "gpu_device_id": int(raw.get("device_id") or 0),
        "gpu_uuid": str(_uuid.UUID(bytes=bytes(dev_uuid))) if dev_uuid and any(dev_uuid) else None,
        "gpu_driver_raw": int(raw.get("driver_version") or 0),
    }


def get_all_vram_info() -> List[Dict[str, Any]]:
    with _LOCK:
        return _get_all_vram_info_locked()


def _get_all_vram_info_locked() -> List[Dict[str, Any]]:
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
            # GPU 하나가 이상 상태여도 나머지 GPU는 계속 나열한다 —
            # _build_info까지 같은 try에 넣어야 가공 단계 예외도 이 장치만
            # 건너뛰고, 바깥 try(전체 재초기화)까지 새지 않는다.
            try:
                raw = _query_device(dev, i)
                info = _build_info(i, raw)
            except Exception as e:
                msg = f"{type(e).__name__}: {e}"
                if _DEVICE_ERRORS.get(i) != msg:
                    _DEVICE_ERRORS[i] = msg
                    logger.warning(f"GPU {i} 정보 조회 실패, 목록에서 제외: {msg}")
                failed += 1
                continue
            _DEVICE_ERRORS.pop(i, None)
            if info is not None:
                infos.append(info)
                raws.append(raw)
        if infos:
            keys = [{"uuid": r.get("uuid"), "luid": r.get("luid"), "pci": r.get("pci")}
                    for r in raws]
            usage, load = vram_usage.get_metrics(keys)
            for info, used, pct in zip(infos, usage, load):
                info["gpu_used"] = used
                info["gpu_load"] = pct
        if devices and not infos and failed:
            _set_gpu_error(ui_text("GPU {0}개가 감지되었으나 정보 조회에 모두 실패", len(devices)))
        else:
            _LAST_GPU_ERROR = None
    except Exception as e:
        _set_gpu_error(ui_text("GPU 목록 조회 실패: {0}", exc_text(e)))
        _reset_instance()
    return infos
