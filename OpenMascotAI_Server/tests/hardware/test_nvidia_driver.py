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
