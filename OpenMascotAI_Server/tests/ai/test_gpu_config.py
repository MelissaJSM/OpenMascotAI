from Core.LlamaCpp.gpu_config import (
    align_context,
    select_active_tensor_split,
    normalize_cache_type,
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
