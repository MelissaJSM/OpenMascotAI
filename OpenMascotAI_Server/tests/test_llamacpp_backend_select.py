# Core/LlamaCpp/backend_select.py 커버: 백엔드 결정 표, 가시성 env, 폴백, decide 조립.
import pytest

from Core.LlamaCpp import backend_select as bs
from Core.LlamaCpp.backends import VULKAN, cuda
from Core.LlamaCpp.binaries import ServerBinary

CUDA = cuda("13.3")
VK_BIN = ServerBinary("v/llama-server.exe", "v", {}, VULKAN)
CU_BIN = ServerBinary("c/llama-server.exe", "c", {}, CUDA)


def _nv(i, uuid="aaaaaaaa-0000-0000-0000-00000000000%d"):
    return {"gpu_id": i, "gpu_name": f"RTX{i}", "gpu_vendor_id": 0x10DE, "gpu_uuid": uuid % i}


def _nv_no_uuid(i):
    gpu = _nv(i)
    gpu["gpu_uuid"] = None
    return gpu


def _amd(i):
    return {"gpu_id": i, "gpu_name": f"RX{i}", "gpu_vendor_id": 0x1002, "gpu_uuid": None}


BOTH = {"vulkan": VK_BIN, "cuda": CU_BIN}
VK_ONLY = {"vulkan": VK_BIN, "cuda": None}
CU_ONLY = {"vulkan": None, "cuda": CU_BIN}


@pytest.mark.parametrize("setting,gpus,installed,system,backend,fallback,error_part", [
    ("auto", [_nv(0)], BOTH, "Windows", "cuda", True, ""),
    ("auto", [_nv(0), _nv(1)], BOTH, "Windows", "cuda", True, ""),
    ("auto", [_nv(0), _amd(1)], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv_no_uuid(0)], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv(0)], VK_ONLY, "Windows", "vulkan", False, ""),
    ("auto", [], BOTH, "Windows", "vulkan", False, ""),
    ("auto", [_nv(0)], BOTH, "Linux", "vulkan", False, ""),
    ("vulkan", [_nv(0)], BOTH, "Windows", "vulkan", False, ""),
    ("cuda", [_nv(0)], BOTH, "Windows", "cuda", False, ""),
    ("cuda", [_nv(0)], VK_ONLY, "Windows", "cuda", False, "CUDA 바이너리가 설치되지 않았습니다"),
    ("cuda", [_nv(0), _amd(1)], BOTH, "Windows", "cuda", False, "NVIDIA GPU만"),
    ("cuda", [_nv_no_uuid(0)], BOTH, "Windows", "cuda", False, "UUID가 있어야"),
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
    assert bs.select_backend("auto", [_nv_no_uuid(0)], BOTH, "Windows").reason == "GPU UUID 없음"
    assert bs.select_backend("auto", [], BOTH, "Windows").reason == "선택 GPU 없음"


def test_select_backend_mixed_error_lists_gpu_names():
    d = bs.select_backend("cuda", [_nv(0), _amd(1)], BOTH, "Windows")
    assert "RX1" in d.error


def test_select_backend_uuid_error_lists_only_offending_gpu():
    d = bs.select_backend("cuda", [_nv(0), _nv_no_uuid(1)], BOTH, "Windows")
    assert "RTX1" in d.error and "RTX0" not in d.error


def test_select_backend_vulkan_missing_includes_resolver_error():
    d = bs.select_backend("auto", [_amd(0)], CU_ONLY, "Windows", errors={"vulkan": "아카이브 없음 X"})
    assert "아카이브 없음 X" in d.error


def test_select_backend_cuda_error_only_annotates_missing_reason():
    """CUDA 준비 실패 사유는 "CUDA 미설치"에만 붙는다 — 다른 경로의 사유를 어지럽히지 않는다."""
    noisy = {"cuda": "RuntimeError: 손상된 아카이브"}
    assert bs.select_backend("vulkan", [_nv(0)], BOTH, "Windows", errors=noisy).reason == "설정"
    assert bs.select_backend("auto", [_amd(0)], BOTH, "Windows",
                             errors=noisy).reason == "비NVIDIA GPU 포함"
    missing = bs.select_backend("auto", [_nv(0)], VK_ONLY, "Windows", errors=noisy)
    assert missing.reason == "CUDA 미설치 (RuntimeError: 손상된 아카이브)"


def test_select_backend_error_detail_is_first_line_and_capped():
    long_reason = "가" * 200 + "\n둘째 줄"
    d = bs.select_backend("cuda", [_nv(0)], VK_ONLY, "Windows", errors={"cuda": long_reason})
    assert "둘째 줄" not in d.error and "가" * 120 in d.error and "가" * 121 not in d.error


def test_decision_carries_vulkan_binary_for_fallback():
    d = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    assert d.vulkan_binary is VK_BIN and d.label == "CUDA 13.3"


def test_decision_carries_resolved_gpus():
    """분할 모드 판정이 CSV를 다시 파싱하지 않도록 결정이 선택 GPU를 들고 있는다."""
    gpus = [_nv(0), _nv(1)]
    d = bs.select_backend("auto", gpus, BOTH, "Windows")
    assert len(d.gpus) == 2 and d.gpus[0]["gpu_id"] == 0
    assert bs.fallback_to_vulkan(d, "x").gpus == d.gpus


def test_visibility_keys_cover_both_backends():
    assert set(bs.VISIBILITY_KEYS) == {"GGML_VK_VISIBLE_DEVICES", "CUDA_VISIBLE_DEVICES"}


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
    # 해석되는 장치가 없으면 제한하지 않는다 (빈 CUDA_VISIBLE_DEVICES = 장치 없음이라 기동 실패)
    assert bs.visibility_env(cu, "9", all_gpus) == {}


def test_visibility_env_deduplicates_repeated_index():
    all_gpus = [_nv(0), _nv(1)]
    cu = bs.select_backend("cuda", all_gpus[:1], BOTH, "Windows")
    assert bs.visibility_env(cu, "0,0", all_gpus) == {
        "CUDA_VISIBLE_DEVICES": "GPU-aaaaaaaa-0000-0000-0000-000000000000"}


def test_fallback_to_vulkan():
    cu = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    fb = bs.fallback_to_vulkan(cu, "cudart64_13.dll not found")
    assert fb.backend is VULKAN and fb.binary is VK_BIN and fb.fallback_allowed is False
    assert fb.reason == "CUDA 실패로 폴백: cudart64_13.dll not found" and fb.error == ""
    fb2 = bs.fallback_to_vulkan(bs.select_backend("cuda", [_nv(0)], CU_ONLY, "Windows"), "x")
    assert "Vulkan" in fb2.error


def test_selected_gpus_filters_by_index_csv():
    gpus = [_nv(0), _nv(1), _amd(2)]
    assert [g["gpu_id"] for g in bs.selected_gpus("2,0", gpus)] == [2, 0]
    assert bs.selected_gpus("", gpus) == []
    assert bs.selected_gpus("7", gpus) == []
    assert [g["gpu_id"] for g in bs.selected_gpus("0,0,1", gpus)] == [0, 1]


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


def test_decide_with_vulkan_setting_never_touches_cuda(tmp_path):
    """resolve는 아카이브 해제·구버전 정리를 하므로, 사용자가 끈 백엔드는 건드리지 않는다."""
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.name)
        return ServerBinary("x", "y", {}, backend)

    d = bs.decide(str(tmp_path), "Windows", "vulkan", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and calls == ["vulkan"]


def test_decide_on_unsupported_os_reports_error_without_resolving(tmp_path):
    calls = []

    def fake_resolve(base_dir, system=None, *, backend):
        calls.append(backend.name)
        return ServerBinary("x", "y", {}, backend)

    d = bs.decide(str(tmp_path), "Darwin", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert calls == [] and "지원하지 않는 OS: Darwin" in d.error


def test_decide_reports_vulkan_resolver_error(tmp_path):
    def fake_resolve(base_dir, system=None, *, backend):
        raise FileNotFoundError(f"{backend.label} 프리빌드가 없습니다")

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.error and "Vulkan 프리빌드가 없습니다" in d.error


def test_decide_damaged_cuda_is_recorded_but_does_not_block_vulkan(tmp_path):
    def fake_resolve(base_dir, system=None, *, backend):
        if backend.name == "cuda":
            raise RuntimeError("손상된 아카이브")
        return ServerBinary("v.exe", str(tmp_path), {}, backend)

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and d.error == "" and "손상된 아카이브" in d.reason
