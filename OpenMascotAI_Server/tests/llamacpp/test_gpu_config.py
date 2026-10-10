from Core.LlamaCpp.gpu_config import (
    align_context,
    select_active_tensor_split,
    normalize_cache_type,
    normalize_backend,
    normalize_split_mode,
    effective_split_mode,
)


def test_align_context_already_multiple():
    assert align_context(4096) == 4096


def test_align_context_rounds_up_to_256():
    assert align_context(4000) == 4096


def test_align_context_custom_multiple():
    assert align_context(10, multiple=4) == 12


def test_select_active_tensor_split_basic():
    assert select_active_tensor_split("1,2", "0,50,50,0,0") == "50,50"


def test_select_active_tensor_split_single_gpu():
    assert select_active_tensor_split("0", "100,0,0,0,0") == "100"


def test_select_active_tensor_split_empty_index_returns_empty():
    assert select_active_tensor_split("", "0,50,50,0,0") == ""


def test_select_active_tensor_split_missing_slot_defaults_zero():
    assert select_active_tensor_split("0,7", "50") == "50,0"


def test_normalize_cache_type_passthrough_valid():
    assert normalize_cache_type("q8_0") == "q8_0"


def test_normalize_cache_type_case_insensitive():
    assert normalize_cache_type("Q4_0") == "q4_0"


def test_normalize_cache_type_defaults_to_f16_when_empty():
    assert normalize_cache_type("") == "f16"


def test_normalize_cache_type_defaults_to_f16_when_unknown():
    assert normalize_cache_type("0") == "f16"


def test_normalize_cache_type_defaults_to_f16_when_none():
    assert normalize_cache_type(None) == "f16"


def test_normalize_cache_type_strips_whitespace():
    assert normalize_cache_type(" q8_0\n") == "q8_0"


def test_normalize_backend_passthrough_valid():
    assert normalize_backend("cuda") == "cuda"


def test_normalize_backend_strips_and_lowercases():
    assert normalize_backend(" Vulkan ") == "vulkan"


def test_normalize_backend_defaults_to_auto_when_unknown():
    assert normalize_backend("rocm") == "auto"


def test_normalize_backend_defaults_to_auto_when_none():
    assert normalize_backend(None) == "auto"


def test_normalize_split_mode_passthrough_valid():
    assert normalize_split_mode("tensor") == "tensor"


def test_normalize_split_mode_case_insensitive():
    assert normalize_split_mode("TENSOR") == "tensor"


def test_normalize_split_mode_reads_legacy_row_as_tensor():
    """옛 행 분할(row)은 b10903 CUDA 빌드에서 카드 1장에서도 'does not support split buffers'로 즉사한다
    (2026-10-10 윈도우 서버 RTX 3090×2 실사례 + 개발 PC 재현) — 저장된 row는 후속 방식인 tensor로 읽는다."""
    assert normalize_split_mode("row") == "tensor"
    assert normalize_split_mode(" Row ") == "tensor"


def test_normalize_split_mode_defaults_to_layer_when_unknown():
    assert normalize_split_mode("none") == "layer"


def test_normalize_split_mode_defaults_to_layer_when_empty():
    assert normalize_split_mode("") == "layer"


def test_effective_split_mode_tensor_on_cuda_multi_gpu():
    assert effective_split_mode("tensor", "cuda", 2) == "tensor"
    assert effective_split_mode("tensor", "cuda", 3) == "tensor"
    assert effective_split_mode("row", "cuda", 2) == "tensor"     # 옛 저장값도 같은 판정


def test_effective_split_mode_demotes_tensor_on_single_gpu():
    assert effective_split_mode("tensor", "cuda", 1) == "layer"


def test_effective_split_mode_demotes_tensor_on_vulkan():
    """Vulkan 2장 텐서 병렬은 실측이 없어 CUDA에서만 허용한다 — 그대로 넘기지 않고 layer로."""
    assert effective_split_mode("tensor", "vulkan", 2) == "layer"


def test_effective_split_mode_keeps_layer():
    assert effective_split_mode("layer", "cuda", 2) == "layer"
