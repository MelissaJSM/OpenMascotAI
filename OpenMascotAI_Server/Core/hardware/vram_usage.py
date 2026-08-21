# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/vram_usage.py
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
#
# 세션 패턴: PDH·NVML 둘 다 "핸들/쿼리는 최초 1회만 열고, 실패 시에만 닫아
# 다음 호출에서 재초기화"한다(2026-07-18 재구조화에서 매 호출 nvmlInit/Shutdown
# 반복이 성능 문제로 지적되어 고쳐진 이력을 반복하지 않는다).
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

# 카테고리별 마지막 로그 메시지 — 1초 폴링에서 같은 실패가 매번 로그를 채우지
# 않도록 gpu_info._set_gpu_error와 같은 dedup 패턴을 쓴다.
_LAST_LOG: Dict[str, str] = {}


def _warn_once(key: str, msg: str):
    if _LAST_LOG.get(key) != msg:
        logger.warning(msg)
        _LAST_LOG[key] = msg


def _clear_log(key: str):
    """카테고리 복구 시 마지막 로그 기록을 지운다 — 그래야 "실패→회복→재실패"가
    다시 벌어졌을 때 dedup에 가로막히지 않고 재로깅된다."""
    _LAST_LOG.pop(key, None)


def get_usage_mb(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """장치 매칭 키 목록(각 원소: uuid/luid/pci)을 받아 장치별 시스템 전체
    VRAM 사용량(MB) 목록을 돌려준다. 조회 불가 장치는 None."""
    try:
        if _IS_WINDOWS:
            return _usage_windows(devices)
        return _usage_linux(devices)
    except Exception as e:
        _warn_once("usage", f"VRAM 사용량 조회 실패: {e}")
        return [None] * len(devices)


# ── Windows: PDH "GPU Adapter Memory / Dedicated Usage" ──────────────────────
_PDH_FMT_LARGE = 0x00000400
_PDH_MORE_DATA = 0x800007D2
# PDH_CSTATUS_VALID_DATA / PDH_CSTATUS_NEW_DATA — 이 두 상태만 값을 신뢰할 수
# 있다(PDH_CSTATUS_NO_INSTANCE 등 그 외 상태는 값이 0으로 채워져 있어도 무효).
_PDH_CSTATUS_VALID_DATA = 0
_PDH_CSTATUS_NEW_DATA = 1

# 인스턴스명 형식: luid_0x{HighPart:08X}_0x{LowPart:08X}_phys_{N} (실측 확인)
_LUID_RE = re.compile(r"luid_0x([0-9A-Fa-f]{8})_0x([0-9A-Fa-f]{8})")


class _PDH_FMT_COUNTERVALUE(ctypes.Structure):
    _fields_ = [("CStatus", ctypes.c_ulong), ("largeValue", ctypes.c_longlong)]


class _PDH_FMT_COUNTERVALUE_ITEM_W(ctypes.Structure):
    _fields_ = [("szName", ctypes.c_wchar_p), ("FmtValue", _PDH_FMT_COUNTERVALUE)]


_pdh = None
_PDH_QUERY = None
_PDH_COUNTER = None
# PdhOpenQueryW/PdhAddEnglishCounterW가 rc!=0으로 실패하면(카운터셋 부재 등
# 환경 결함) 세션 수명 동안 다시 시도하지 않는다 — 안 그러면 1초마다
# open/add/close를 헛되이 반복한다. _collect_pdh_values의 수집 실패(일시
# 장애)는 이 플래그와 무관하게 기존대로 재시도한다.
_PDH_UNAVAILABLE = False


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


def _valid_pdh_items(raw_items: List[Tuple[str, int, int]]) -> List[Tuple[str, int]]:
    """(이름, 값, CStatus) 원시 목록 → CStatus가 VALID/NEW_DATA인 것만 (이름, 값)으로
    걸러낸다. 그 외 상태(NO_INSTANCE 등)는 값을 신뢰할 수 없으므로 제외한다."""
    return [(name, value) for name, value, status in raw_items
            if status in (_PDH_CSTATUS_VALID_DATA, _PDH_CSTATUS_NEW_DATA)]


def _load_pdh():
    """실제 pdh.dll 로드. 테스트에서 이 함수를 통째로 대체해 가짜 DLL을 주입한다."""
    pdh = ctypes.WinDLL("pdh")
    for fn in ("PdhOpenQueryW", "PdhAddEnglishCounterW", "PdhCollectQueryData",
               "PdhGetFormattedCounterArrayW", "PdhCloseQuery"):
        getattr(pdh, fn).restype = ctypes.c_uint32
    return pdh


def _ensure_pdh() -> bool:
    global _pdh, _PDH_QUERY, _PDH_COUNTER, _PDH_UNAVAILABLE
    if _PDH_QUERY is not None:
        return True
    if _PDH_UNAVAILABLE:
        return False
    try:
        pdh = _load_pdh()
        query = ctypes.c_void_p()
        rc = pdh.PdhOpenQueryW(None, 0, ctypes.byref(query))
        if rc != 0:
            _warn_once("pdh_ensure", f"PdhOpenQueryW 실패 (0x{rc:08X})")
            _PDH_UNAVAILABLE = True
            return False
        counter = ctypes.c_void_p()
        # 지역화된 카운터 이름 문제(한국어 Windows 등)를 피하려고 English API를 쓴다
        rc = pdh.PdhAddEnglishCounterW(query, r"\GPU Adapter Memory(*)\Dedicated Usage",
                                       0, ctypes.byref(counter))
        if rc != 0:
            pdh.PdhCloseQuery(query)
            _warn_once("pdh_ensure", f"PdhAddEnglishCounterW 실패 (0x{rc:08X})")
            _PDH_UNAVAILABLE = True
            return False
        _pdh, _PDH_QUERY, _PDH_COUNTER = pdh, query, counter
        _clear_log("pdh_ensure")
        return True
    except Exception as e:
        _warn_once("pdh_ensure", f"PDH 초기화 실패: {e}")
        _PDH_UNAVAILABLE = True
        return False


def _reset_pdh():
    """수집 실패(일시 장애) 시 다음 호출에서 재초기화하도록 쿼리를 닫는다.
    _PDH_UNAVAILABLE(환경 결함 캐시)은 건드리지 않는다 — 그건 별개 실패 종류다."""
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
        raw = [(items[i].szName, int(items[i].FmtValue.largeValue),
                int(items[i].FmtValue.CStatus))
               for i in range(item_count.value)]
        result = _valid_pdh_items(raw)
        _clear_log("pdh_collect")
        return result
    except Exception as e:
        _warn_once("pdh_collect", f"PDH 수집 실패: {e}")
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


def _import_pynvml():
    """실제 pynvml 임포트. 테스트에서 이 함수를 통째로 대체해 가짜 모듈을 주입한다."""
    import pynvml
    return pynvml


_nvml = None
_NVML_READY = False
# deviceUUID → nvml 핸들. 매핑 자체는 세션 동안 불변이므로 init 시 1회만
# 구축하고, 매 폴링에는 nvmlDeviceGetMemoryInfo만 호출한다.
_NVML_UUID_TO_HANDLE: Dict[bytes, Any] = {}
# pynvml이 아예 없는 환경(미설치, 또는 리눅스 NVIDIA가 아님)이면 세션 수명
# 동안 재시도하지 않는다 — PDH의 _PDH_UNAVAILABLE과 같은 이유(1초 폴링마다
# 무의미한 import를 반복하지 않기 위함). nvmlInit/장치 열거 실패는 드라이버가
# 늦게 뜨는 등 일시적일 수 있어 이 플래그와 무관하게 매 호출 재시도한다.
_NVML_UNAVAILABLE = False


def _ensure_nvml() -> bool:
    global _nvml, _NVML_READY, _NVML_UUID_TO_HANDLE, _NVML_UNAVAILABLE
    if _NVML_READY:
        return True
    if _NVML_UNAVAILABLE:
        return False
    try:
        nvml = _import_pynvml()
    except Exception as e:
        _warn_once("nvml_ensure", f"pynvml 임포트 실패(미설치 또는 비-NVIDIA 리눅스): {e}")
        _NVML_UNAVAILABLE = True
        return False

    try:
        nvml.nvmlInit()
    except Exception as e:
        _warn_once("nvml_ensure", f"NVML 초기화 실패: {e}")
        return False

    try:
        uuid_to_handle: Dict[bytes, Any] = {}
        for i in range(nvml.nvmlDeviceGetCount()):
            h = nvml.nvmlDeviceGetHandleByIndex(i)
            uuid_raw = nvml.nvmlDeviceGetUUID(h)
            if isinstance(uuid_raw, bytes):
                uuid_raw = uuid_raw.decode("utf-8", errors="replace")
            uuid = _parse_nvml_uuid(uuid_raw)
            if uuid is not None:
                uuid_to_handle[uuid] = h
    except Exception as e:
        # nvmlInit은 성공해 refcount가 올라간 상태이므로, 짝을 맞춰 shutdown하지
        # 않으면 다음 재시도에서 초기화 카운트가 누적된다.
        _warn_once("nvml_ensure", f"NVML 장치 열거 실패: {e}")
        try:
            nvml.nvmlShutdown()
        except Exception:
            pass
        return False

    _nvml = nvml
    _NVML_UUID_TO_HANDLE = uuid_to_handle
    _NVML_READY = True
    _clear_log("nvml_ensure")
    return True


def _reset_nvml():
    """조회 실패 시 다음 호출에서 재초기화하도록 세션을 닫는다."""
    global _NVML_READY, _NVML_UUID_TO_HANDLE
    if _nvml is not None and _NVML_READY:
        try:
            _nvml.nvmlShutdown()
        except Exception:
            pass
    _NVML_READY = False
    _NVML_UUID_TO_HANDLE = {}


def _nvml_usage_by_uuid() -> Dict[bytes, int]:
    """NVIDIA: NVML로 {deviceUUID: 사용 바이트}. pynvml 미설치/실패는 빈 dict.
    UUID→핸들 매핑은 세션 동안 캐시되어 있으므로 여기서는 메모리 조회만 한다."""
    if not _ensure_nvml():
        return {}
    try:
        result = {uuid: int(_nvml.nvmlDeviceGetMemoryInfo(h).used)
                  for uuid, h in _NVML_UUID_TO_HANDLE.items()}
        _clear_log("nvml_query")
        return result
    except Exception as e:
        _warn_once("nvml_query", f"NVML 사용량 조회 실패: {e}")
        _reset_nvml()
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
