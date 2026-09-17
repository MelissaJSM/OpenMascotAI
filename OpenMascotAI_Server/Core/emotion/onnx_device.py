# ──────────────────────────────────────────────────────────────────────────────
# Core/emotion/onnx_device.py
# ONNX Runtime 세션을 특정 GPU에 고정하는 공용 헬퍼 (현재 호출처는 감정분석 analyzer뿐 — TTS는 별도 프로세스).
#
# onnxruntime 1.27+의 EP Devices API(get_ep_devices/add_provider_for_devices)를
# 쓴다. 매칭 키 우선순위: LUID(Windows — Vulkan deviceLUID와 동일 값임을 실측
# 확인) → PCI vendor/device ID + 이름(리눅스 폴백) → 이름. 어떤 실패도 None을
# 돌려주며(기본 어댑터 폴백), 예외를 밖으로 내지 않는다.
# 진입점: Core/emotion/analyzer.py load_emotion_model()이 pinned_options_for_gpu_index(FILTER_GPU_INDEX)를 부른다.
# GPU 목록은 Core/hardware/gpu_info.get_all_vram_info()(gpu_luid·vendor/device id·이름)에서 받는다.
# EN: Pins an ONNX Runtime session to one GPU via the EP Devices API (LUID → PCI ids+name → name matching).
#     Every failure returns None so callers fall back to the default adapter; never raises.
#     Called from analyzer.load_emotion_model with the Vulkan gpu_id chosen in the filter tab.
# ──────────────────────────────────────────────────────────────────────────────
import logging
from typing import Any, Dict, List, Optional

logger = logging.getLogger("system.onnx_device")

# 사유별(key) 마지막 경고 문구 — 같은 문구가 반복 로드마다 로그를 채우지 않게 한다
_LAST_LOG: Dict[str, str] = {}


def _warn_once(key: str, msg: str):
    """key에 대해 직전과 같은 msg면 로그를 건너뛰고, 문구가 바뀌면 다시 경고한다."""
    if _LAST_LOG.get(key) != msg:
        logger.warning(msg)
    _LAST_LOG[key] = msg


def _clear_log(key: str):
    """key의 억제 상태를 지운다 — 성공한 뒤 다시 실패하면 경고가 다시 나가도록."""
    _LAST_LOG.pop(key, None)


def _get_ep_devices():
    """ort.get_ep_devices() 결과. 미지원(구버전 ORT)이면 None."""
    import onnxruntime as ort  # 지연 임포트 — 테스트 대역 주입 용이
    if not hasattr(ort, "get_ep_devices"):
        return None
    return ort.get_ep_devices()


def _make_session_options(matched: Dict[str, Any]):
    """매칭된 EP 장치에 고정된 SessionOptions를 만든다."""
    import onnxruntime as ort
    so = ort.SessionOptions()
    so.add_provider_for_devices([matched["raw"]], {})
    return so


def _device_entries(ep_devices) -> List[Dict[str, Any]]:
    """EP 장치 목록에서 WebGPU 항목만 {luid,name,vendor_id,device_id,raw}로 정규화."""
    out: List[Dict[str, Any]] = []
    for d in ep_devices:
        if getattr(d, "ep_name", "") != "WebGpuExecutionProvider":
            continue
        try:
            meta = dict(d.device.metadata)
        except Exception:
            meta = {}
        luid_str = str(meta.get("LUID", ""))
        out.append({
            "luid": int(luid_str) if luid_str.lstrip("-").isdigit() else None,
            "name": meta.get("Description", ""),
            "vendor_id": int(getattr(d.device, "vendor_id", 0) or 0),
            "device_id": int(getattr(d.device, "device_id", 0) or 0),
            "raw": d,
        })
    return out


def _match_entry(entries: List[Dict[str, Any]], gpu_luid, gpu_name,
                 gpu_vendor_id, gpu_device_id) -> Optional[Dict[str, Any]]:
    """매칭 우선순위: LUID → PCI ID(+이름 일치 시 우선) → 이름. 실패는 None."""
    if gpu_luid is not None:
        for e in entries:
            if e["luid"] == int(gpu_luid):
                return e
    if gpu_vendor_id and gpu_device_id:
        candidates = [e for e in entries
                      if e["vendor_id"] == int(gpu_vendor_id)
                      and e["device_id"] == int(gpu_device_id)]
        if candidates:
            for e in candidates:
                if gpu_name and e["name"] == gpu_name:
                    return e
            # 동일 모델 다중 GPU는 리눅스(LUID 부재)에서 구분 불가 — 첫 후보(베스트에포트)
            return candidates[0]
    if gpu_name:
        for e in entries:
            if e["name"] == gpu_name:
                return e
    return None


def make_pinned_session_options(gpu_luid=None, gpu_name=None,
                                gpu_vendor_id=None, gpu_device_id=None):
    """지정 GPU에 고정된 SessionOptions를 돌려준다. 실패/미지정/미지원은 None
    (호출부는 기본 어댑터 → CPU 폴백 체인으로 동작)."""
    if gpu_luid is None and not gpu_name and not (gpu_vendor_id and gpu_device_id):
        return None
    try:
        ep_devices = _get_ep_devices()
        if ep_devices is None:
            _warn_once("epdev", "이 onnxruntime 버전은 GPU 지정(get_ep_devices)을 "
                                "지원하지 않아 기본 GPU로 동작합니다")
            return None
        matched = _match_entry(_device_entries(ep_devices),
                               gpu_luid, gpu_name, gpu_vendor_id, gpu_device_id)
        if matched is None:
            _warn_once("match", f"지정한 GPU를 찾지 못해 기본 GPU로 동작합니다 "
                                f"(luid={gpu_luid}, name={gpu_name})")
            return None
        so = _make_session_options(matched)
        _clear_log("epdev")
        _clear_log("match")
        _clear_log("pin")
        logger.info(f"ONNX 세션 GPU 지정: {matched['name']} (LUID={matched['luid']})")
        return so
    except Exception as e:
        _warn_once("pin", f"GPU 지정 실패 — 기본 GPU로 동작합니다: {e}")
        return None


def _current_gpus():
    """현재 GPU 목록(gpu_info). 테스트 대역 주입용 seam."""
    from Core.hardware import gpu_info
    return gpu_info.get_all_vram_info()


def pinned_options_for_gpu_index(gpu_index):
    """Vulkan gpu_id로 장치 고정 SessionOptions를 만든다.
    -1(자동)/목록에 없음/비정수는 None(기본 어댑터)."""
    try:
        idx = int(gpu_index)
    except (TypeError, ValueError):
        return None
    if idx < 0:
        return None
    try:
        for info in _current_gpus():
            if info.get("gpu_id") == idx:
                _clear_log("gpuidx")
                return make_pinned_session_options(
                    gpu_luid=info.get("gpu_luid"),
                    gpu_name=info.get("gpu_name"),
                    gpu_vendor_id=info.get("gpu_vendor_id"),
                    gpu_device_id=info.get("gpu_device_id"),
                )
    except Exception as e:
        _warn_once("gpuidx", f"GPU 목록 조회 실패 — 기본 GPU로 동작합니다: {e}")
        return None
    _warn_once("gpuidx", f"지정한 GPU 인덱스 {idx}가 현재 목록에 없어 기본 GPU로 동작합니다")
    return None
