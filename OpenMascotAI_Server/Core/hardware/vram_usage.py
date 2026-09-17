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
# 부하율(%)도 같은 소스에서 얻는다(2026-09-09 서버 그래픽카드 §3-1):
#  - Windows: PDH "\GPU Engine(*)\Utilization Percentage" — (luid, engtype)별
#    합산 → engtype 최댓값(작업 관리자 정의). 비율 카운터라 한 폴링의
#    PdhCollectQueryData 1회를 메모리 카운터와 **공유**한다(따로 수집하면
#    간격이 수 ms라 무의미). 첫 수집 직후는 PDH_INVALID_DATA → None.
#  - Linux: NVIDIA→NVML utilization.gpu / AMD→sysfs gpu_busy_percent
# 실패는 항상 None(사용량 미지원)으로 강등되며 예외를 밖으로 내지 않는다
# (1초 폴링 UI·서버 모니터링 경로).
#
# 세션 패턴: PDH·NVML 둘 다 "핸들/쿼리는 최초 1회만 열고, 실패 시에만 닫아
# 다음 호출에서 재초기화"한다(2026-07-18 재구조화에서 매 호출 nvmlInit/Shutdown
# 반복이 성능 문제로 지적되어 고쳐진 이력을 반복하지 않는다).
#
# 진입점: get_metrics(keys) — gpu_info._get_all_vram_info_locked가 장치별 매칭 키(uuid/luid/pci)를
# 넘겨 부른다(gpu_info의 _LOCK 안, 즉 한 번에 한 스레드). 직접 부르는 다른 호출자는 없다.
# EN: System-wide VRAM usage and GPU load per device, from OS sources instead of Vulkan budgets:
#     Windows PDH counters (matched by LUID; one PdhCollectQueryData shared by memory and load),
#     Linux NVML (UUID) or amdgpu sysfs (PCI address). Never raises — unknown values are None.
#     Called only from gpu_info.get_all_vram_info under its lock.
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
    """카테고리(key)별로 같은 메시지는 한 번만 경고 로그를 남긴다. 회복 시 _clear_log로 풀어 준다."""
    if _LAST_LOG.get(key) != msg:
        logger.warning(msg)
        _LAST_LOG[key] = msg


def _clear_log(key: str):
    """카테고리 복구 시 마지막 로그 기록을 지운다 — 그래야 "실패→회복→재실패"가
    다시 벌어졌을 때 dedup에 가로막히지 않고 재로깅된다."""
    _LAST_LOG.pop(key, None)


def get_metrics(devices: List[Dict[str, Any]]) -> Tuple[List[Optional[int]], List[Optional[int]]]:
    """장치 매칭 키 목록(각 원소: uuid/luid/pci) → (장치별 시스템 전체 VRAM 사용량 MB,
    장치별 부하 %). 조회 불가 항목은 None. 예외는 밖으로 내지 않는다.
    Windows는 사용량 조회가 PDH 수집 1회를 수행하고 부하는 그 수집을 그대로
    읽으므로 **사용량 → 부하 순서**를 지켜야 한다."""
    n = len(devices)
    try:
        usage = _usage_windows(devices) if _IS_WINDOWS else _usage_linux(devices)
    except Exception as e:
        _warn_once("usage", f"VRAM 사용량 조회 실패: {e}")
        usage = [None] * n
    try:
        load = _load_windows(devices) if _IS_WINDOWS else _load_linux(devices)
    except Exception as e:
        _warn_once("load", f"GPU 부하 조회 실패: {e}")
        load = [None] * n
    return usage, load


def get_usage_mb(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """호환용 — get_metrics의 사용량 부분."""
    return get_metrics(devices)[0]


# ── Windows: PDH "GPU Adapter Memory / Dedicated Usage" ──────────────────────
_PDH_FMT_LARGE = 0x00000400    # PdhGetFormattedCounterArrayW 포맷 플래그 — 64비트 정수(largeValue)로 받는다
_PDH_MORE_DATA = 0x800007D2    # 크기 조회(버퍼 NULL) 호출의 정상 반환 코드 — 필요한 버퍼 크기가 채워진다
# PDH_CSTATUS_VALID_DATA / PDH_CSTATUS_NEW_DATA — 이 두 상태만 값을 신뢰할 수
# 있다(PDH_CSTATUS_NO_INSTANCE 등 그 외 상태는 값이 0으로 채워져 있어도 무효).
_PDH_CSTATUS_VALID_DATA = 0
_PDH_CSTATUS_NEW_DATA = 1

# 인스턴스명 형식: luid_0x{HighPart:08X}_0x{LowPart:08X}_phys_{N} (실측 확인)
_LUID_RE = re.compile(r"luid_0x([0-9A-Fa-f]{8})_0x([0-9A-Fa-f]{8})")
# GPU Engine 인스턴스명: pid_{N}_luid_0x{High}_0x{Low}_phys_{N}_eng_{N}_engtype_{종류}
_ENGTYPE_RE = re.compile(r"engtype_(\w+)$")
# 비율 카운터는 두 번째 수집부터 값이 있다 — 첫 수집 직후 배열 조회는 이 코드로 실패한다.
# 실측(2026-09-09, RTX A6000/Win11): PdhGetFormattedCounterArrayW가 PDH_CSTATUS_INVALID_DATA(0xC0000BBA)를
# 돌려준다. 문서상 PDH_INVALID_DATA(0xC0000BC6)도 같은 뜻이라 둘 다 "아직 없음"으로 본다 — 여기서 쿼리를
# 닫아 버리면 매 폴링이 첫 수집이 되어 부하가 영원히 None이다.
_PDH_INVALID_DATA = 0xC0000BC6
_PDH_CSTATUS_INVALID_DATA = 0xC0000BBA
_PDH_NO_DATA_YET = (_PDH_INVALID_DATA, _PDH_CSTATUS_INVALID_DATA)


def _parse_pdh_load(items: List[Tuple[str, int]]) -> Dict[Tuple[int, int], int]:
    """PDH "GPU Engine / Utilization Percentage" 인스턴스 (이름, %) 목록 →
    {(High, Low): 부하 %}. (luid, engtype)별로 pid·엔진을 합산한 뒤 engtype 중
    최댓값을 취한다 — 작업 관리자의 GPU 전체 값과 같은 정의(엔진 전부를 더하면
    100을 넘는다). 결과는 0~100 정수. luid/engtype 형식이 아닌 이름은 무시."""
    by_key: Dict[Tuple[Tuple[int, int], str], int] = {}
    for name, value in items:
        m = _LUID_RE.search(name or "")
        e = _ENGTYPE_RE.search(name or "")
        if not m or not e:
            continue
        key = ((int(m.group(1), 16), int(m.group(2), 16)), e.group(1))
        by_key[key] = by_key.get(key, 0) + int(value)
    out: Dict[Tuple[int, int], int] = {}
    for (luid, _engtype), total in by_key.items():
        out[luid] = max(out.get(luid, 0), min(100, max(0, int(round(total)))))
    return out


class _PDH_FMT_COUNTERVALUE(ctypes.Structure):
    """PDH_FMT_COUNTERVALUE(PDH_FMT_LARGE 전용 레이아웃) — CStatus + 64비트 값. 유니온의 다른 멤버는 안 쓴다."""
    _fields_ = [("CStatus", ctypes.c_ulong), ("largeValue", ctypes.c_longlong)]


class _PDH_FMT_COUNTERVALUE_ITEM_W(ctypes.Structure):
    """PDH_FMT_COUNTERVALUE_ITEM_W — 인스턴스 이름(luid_…)과 값. 배열 조회 결과의 원소."""
    _fields_ = [("szName", ctypes.c_wchar_p), ("FmtValue", _PDH_FMT_COUNTERVALUE)]


# PDH 세션 상태 — _ensure_pdh가 채우고 _reset_pdh가 닫는다(상단 "세션 패턴").
_pdh = None                 # ctypes.WinDLL("pdh") 핸들
_PDH_QUERY = None           # PdhOpenQueryW 쿼리 핸들(None = 미초기화)
_PDH_COUNTER = None         # GPU Adapter Memory / Dedicated Usage 카운터
_PDH_LOAD_COUNTER = None    # GPU Engine / Utilization Percentage 카운터(못 달면 None)
# 부하 카운터(GPU Engine)만 못 다는 환경이면 부하만 포기하고 메모리는 계속 쓴다.
_PDH_LOAD_UNAVAILABLE = False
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
    """PDH 쿼리·카운터를 최초 1회 연다. 이미 열려 있으면 True, 환경 결함(_PDH_UNAVAILABLE)이면 재시도 없이 False.
    메모리 카운터는 필수, 부하 카운터는 선택(실패해도 메모리만으로 True)."""
    global _pdh, _PDH_QUERY, _PDH_COUNTER, _PDH_UNAVAILABLE, _PDH_LOAD_COUNTER, _PDH_LOAD_UNAVAILABLE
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
        load_counter = None
        if not _PDH_LOAD_UNAVAILABLE:
            lc = ctypes.c_void_p()
            rc = pdh.PdhAddEnglishCounterW(query, r"\GPU Engine(*)\Utilization Percentage",
                                           0, ctypes.byref(lc))
            if rc == 0:
                load_counter = lc
            else:
                # 부하만 포기 — 메모리 카운터는 유효하므로 쿼리를 닫지 않는다
                _warn_once("pdh_load", f"GPU Engine 카운터 추가 실패 (0x{rc:08X}) — 부하율 미표시")
                _PDH_LOAD_UNAVAILABLE = True
        _pdh, _PDH_QUERY, _PDH_COUNTER, _PDH_LOAD_COUNTER = pdh, query, counter, load_counter
        _clear_log("pdh_ensure")
        return True
    except Exception as e:
        _warn_once("pdh_ensure", f"PDH 초기화 실패: {e}")
        _PDH_UNAVAILABLE = True
        return False


def _reset_pdh():
    """수집 실패(일시 장애) 시 다음 호출에서 재초기화하도록 쿼리를 닫는다.
    _PDH_UNAVAILABLE(환경 결함 캐시)은 건드리지 않는다 — 그건 별개 실패 종류다."""
    global _PDH_QUERY, _PDH_COUNTER, _PDH_LOAD_COUNTER
    if _pdh is not None and _PDH_QUERY is not None:
        try:
            _pdh.PdhCloseQuery(_PDH_QUERY)
        except Exception:
            pass
    _PDH_QUERY = None
    _PDH_COUNTER = None
    _PDH_LOAD_COUNTER = None


def _read_pdh_array(counter) -> Optional[List[Tuple[str, int]]]:
    """직전 PdhCollectQueryData 결과에서 한 카운터의 인스턴스 배열을 읽는다
    (수집은 하지 않는다). 비율 카운터의 첫 수집(_PDH_NO_DATA_YET)은 None이되
    장애가 아니므로 쿼리를 닫지 않는다. 그 외 실패는 None + 재초기화."""
    try:
        buf_size = ctypes.c_ulong(0)
        item_count = ctypes.c_ulong(0)
        rc = _pdh.PdhGetFormattedCounterArrayW(
            counter, _PDH_FMT_LARGE, ctypes.byref(buf_size),
            ctypes.byref(item_count), None)
        if rc in _PDH_NO_DATA_YET:
            return None
        if rc != _PDH_MORE_DATA:
            raise RuntimeError(f"PdhGetFormattedCounterArrayW 크기 조회 실패 (0x{rc:08X})")
        buf = (ctypes.c_byte * buf_size.value)()
        rc = _pdh.PdhGetFormattedCounterArrayW(
            counter, _PDH_FMT_LARGE, ctypes.byref(buf_size),
            ctypes.byref(item_count), buf)
        if rc in _PDH_NO_DATA_YET:   # 실측: 크기 조회는 MORE_DATA로 통과하고 본 조회에서 이 코드가 난다
            return None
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


def _collect_pdh_values() -> Optional[List[Tuple[str, int]]]:
    """카운터를 1회 수집해 메모리 카운터의 (인스턴스명, 바이트값) 목록을 돌려준다.
    실패는 None. 한 폴링의 수집은 여기 한 번뿐이다 — 부하 배열은
    _collect_pdh_load_values가 이 수집 결과를 그대로 읽는다."""
    if not _ensure_pdh():
        return None
    try:
        if _pdh.PdhCollectQueryData(_PDH_QUERY) != 0:
            raise RuntimeError("PdhCollectQueryData 실패")
    except Exception as e:
        _warn_once("pdh_collect", f"PDH 수집 실패: {e}")
        _reset_pdh()
        return None
    return _read_pdh_array(_PDH_COUNTER)


def _collect_pdh_load_values() -> Optional[List[Tuple[str, int]]]:
    """직전 수집의 GPU Engine 부하 배열(인스턴스명, %). 카운터가 없으면 None."""
    if not _ensure_pdh() or _PDH_LOAD_COUNTER is None:
        return None
    return _read_pdh_array(_PDH_LOAD_COUNTER)


def _usage_windows(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """Windows 사용량 provider: PDH 수집 1회 → luid로 장치를 매칭해 MB 목록. luid가 없거나 못 찾으면 None."""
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


def _load_windows(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """Windows 부하 provider: _usage_windows가 방금 한 수집을 그대로 읽어 luid별 % 목록(get_metrics의 순서 계약)."""
    values = _collect_pdh_load_values()
    if values is None:
        return [None] * len(devices)
    by_luid = _parse_pdh_load(values)
    out: List[Optional[int]] = []
    for d in devices:
        luid = d.get("luid")
        key = _luid_key(luid) if luid else None
        out.append(by_luid.get(key) if key is not None else None)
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


# NVML 세션 상태 — _ensure_nvml이 채우고 _reset_nvml이 닫는다(PDH와 같은 세션 패턴).
_nvml = None            # pynvml 모듈(초기화 성공 뒤)
_NVML_READY = False     # nvmlInit 완료·핸들 매핑 구축 여부
# deviceUUID → nvml 핸들. 매핑 자체는 세션 동안 불변이므로 init 시 1회만
# 구축하고, 매 폴링에는 nvmlDeviceGetMemoryInfo만 호출한다.
_NVML_UUID_TO_HANDLE: Dict[bytes, Any] = {}
# pynvml이 아예 없는 환경(미설치, 또는 리눅스 NVIDIA가 아님)이면 세션 수명
# 동안 재시도하지 않는다 — PDH의 _PDH_UNAVAILABLE과 같은 이유(1초 폴링마다
# 무의미한 import를 반복하지 않기 위함). nvmlInit/장치 열거 실패는 드라이버가
# 늦게 뜨는 등 일시적일 수 있어 이 플래그와 무관하게 매 호출 재시도한다.
_NVML_UNAVAILABLE = False


def _ensure_nvml() -> bool:
    """NVML을 최초 1회 초기화하고 deviceUUID→핸들 매핑을 만든다. pynvml 부재는 세션 동안 재시도하지 않고,
    nvmlInit/열거 실패는 일시적으로 보아 다음 호출에서 다시 시도한다."""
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


def _nvml_load_by_uuid() -> Dict[bytes, int]:
    """NVIDIA: NVML 부하율 {deviceUUID: %}. 세션은 _nvml_usage_by_uuid와 공유."""
    if not _ensure_nvml():
        return {}
    try:
        result = {uuid: int(_nvml.nvmlDeviceGetUtilizationRates(h).gpu)
                  for uuid, h in _NVML_UUID_TO_HANDLE.items()}
        _clear_log("nvml_load")
        return result
    except Exception as e:
        _warn_once("nvml_load", f"NVML 부하율 조회 실패: {e}")
        return {}


def _amdgpu_load_by_pci() -> Dict[str, int]:
    """AMD(amdgpu): sysfs gpu_busy_percent → {PCI 주소: %}."""
    out: Dict[str, int] = {}
    for busy_path in glob.glob("/sys/class/drm/card*/device/gpu_busy_percent"):
        try:
            dev_dir = os.path.dirname(busy_path)
            pci = os.path.basename(os.path.realpath(dev_dir)).lower()
            with open(busy_path) as f:
                out[pci] = min(100, max(0, int(f.read().strip())))
        except Exception:
            continue
    return out


def _load_linux(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """Linux 부하 provider: NVIDIA는 uuid로 NVML, AMD는 pci로 sysfs. 둘 다 못 맞추면 None."""
    nvml_by_uuid = _nvml_load_by_uuid()
    amd_by_pci = _amdgpu_load_by_pci()
    out: List[Optional[int]] = []
    for d in devices:
        uuid, pci = d.get("uuid"), d.get("pci")
        if uuid and uuid in nvml_by_uuid:
            out.append(nvml_by_uuid[uuid])
        elif pci and pci in amd_by_pci:
            out.append(amd_by_pci[pci])
        else:
            out.append(None)
    return out


def _usage_linux(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """Linux 사용량 provider: NVIDIA는 uuid로 NVML, AMD는 pci로 sysfs(바이트 → MB). 못 맞추면 None."""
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
