# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/nvidia_driver.py
# NVIDIA 드라이버 버전 해석과 CUDA 프리빌드 버전 판정 (순수 함수).
# Vulkan VkPhysicalDeviceProperties.driverVersion은 벤더별 인코딩이다 — NVIDIA는
# 상위 10비트 major, 다음 8비트 minor, 다음 8비트 patch (예: 580.88 → 580<<22 | 88<<14).
# 판정 기준(스펙 2026-09-07 §3-3, 리뷰 반영): 580.88 이상 CUDA 13.3,
# 528.33 이상 CUDA 12.4, 미만 불가. NVIDIA 실제 최소 드라이버는 major만이 아니라
# minor까지 고정돼 있어(528.02/528.24 등 major만 528대인 구버전이 실재) major
# 단독 비교로는 오탐(불가한 드라이버를 가능으로 오판)이 생긴다 — (major, minor)
# 튜플 비교로 판정한다.
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from typing import Optional, Tuple

from Core.runtime.ui_text import ui_text

NVIDIA_VENDOR_ID = 0x10DE
CUDA_13_MIN_DRIVER = (580, 88)
CUDA_12_MIN_DRIVER = (528, 33)


def decode_nvidia_driver(raw: int) -> Tuple[int, int]:
    """(major, minor). raw는 Vulkan driverVersion 원시값."""
    return (raw >> 22) & 0x3FF, (raw >> 14) & 0xFF


def pick_cuda_version(major: int, minor: int = 0) -> Optional[str]:
    ver = (major, minor)
    if ver >= CUDA_13_MIN_DRIVER:
        return "13.3"
    if ver >= CUDA_12_MIN_DRIVER:
        return "12.4"
    return None


def is_nvidia(gpu: dict) -> bool:
    return int(gpu.get("gpu_vendor_id") or 0) == NVIDIA_VENDOR_ID


@dataclass(frozen=True)
class CudaAvailability:
    version: Optional[str]   # "12.4" | "13.3" | None(불가)
    reason: str              # 불가 사유 (가능하면 빈 문자열) — ui_text(UiText)라 페이로드에 ui_value로 싣는다
    driver_major: int = 0    # 판정에 쓴 드라이버 major (NVIDIA 없으면 0)
    driver_minor: int = 0    # 판정에 쓴 드라이버 minor (NVIDIA 없으면 0)


def cuda_availability(gpus) -> CudaAvailability:
    """gpu_info dict 목록으로 이 PC에 받을 CUDA 버전을 정한다.

    NVIDIA가 여러 장이면 가장 낮은 드라이버(major, minor) 기준(보통 동일)."""
    nvidia = [g for g in (gpus or []) if is_nvidia(g)]
    if not nvidia:
        return CudaAvailability(None, ui_text("NVIDIA GPU 없음"))
    major, minor = min(
        decode_nvidia_driver(int(g.get("gpu_driver_raw") or 0)) for g in nvidia)
    version = pick_cuda_version(major, minor)
    if version is None:
        min_major, min_minor = CUDA_12_MIN_DRIVER
        return CudaAvailability(
            None,
            ui_text("NVIDIA 드라이버 {0}.{1} 이상 필요 (현재 {2}.{3})",
                    min_major, f"{min_minor:02d}", major, f"{minor:02d}"),
            major, minor)
    return CudaAvailability(version, "", major, minor)
