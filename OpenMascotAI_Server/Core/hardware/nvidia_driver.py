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
