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
    assert bs.select_backend("auto", [], BOTH, "Windows").reason == "선택 GPU 없음"


def test_select_backend_mixed_error_lists_gpu_names():
    d = bs.select_backend("cuda", [_nv(0), _amd(1)], BOTH, "Windows")
    assert "RX1" in d.error


def test_select_backend_vulkan_missing_includes_resolver_error():
    d = bs.select_backend("auto", [_amd(0)], CU_ONLY, "Windows", errors={"vulkan": "아카이브 없음 X"})
    assert "아카이브 없음 X" in d.error


def test_decision_carries_vulkan_binary_for_fallback():
    d = bs.select_backend("auto", [_nv(0)], BOTH, "Windows")
    assert d.vulkan_binary is VK_BIN and d.label == "CUDA 13.3"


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


def test_decide_damaged_cuda_is_recorded_but_does_not_block_vulkan(tmp_path):
    def fake_resolve(base_dir, system=None, *, backend):
        if backend.name == "cuda":
            raise RuntimeError("손상된 아카이브")
        return ServerBinary("v.exe", str(tmp_path), {}, backend)

    d = bs.decide(str(tmp_path), "Windows", "auto", "0", [_nv(0)], resolve=fake_resolve)
    assert d.backend is VULKAN and d.error == "" and "손상된 아카이브" in d.reason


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
