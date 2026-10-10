"""_build_llm_invocation — llama-server -c 가 슬롯 수 × CONTEXT(슬롯별 독립 KV 균등 분할)인지."""
from types import SimpleNamespace

import Core.runtime.server_config as server_config
from Core.LlamaCpp.server_args import LLM_N_SLOTS
from Core.manager.supervisor_launch import SupervisorLaunchMixin


def _pairs(args):
    out = {}
    for i in range(len(args) - 1):
        out.setdefault(args[i], args[i + 1])
    return out


def _set_llm_config(monkeypatch, context):
    monkeypatch.setattr(server_config.LLM, "CONTEXT", context)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "D:/m")
    monkeypatch.setattr(server_config.LLM, "LOCATION_MODEL", "model.gguf")
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "100")
    monkeypatch.setattr(server_config.LLM, "CPU_THREADS", 4)
    monkeypatch.setattr(server_config.LLM, "CACHE_QUANT", "f16")


def _invoke():
    server_bin = SimpleNamespace(exe_path="D:/bin/llama-server.exe", bin_dir="D:/bin", env={})
    return SupervisorLaunchMixin._build_llm_invocation(
        SimpleNamespace(), server_bin=server_bin, mmproj_path="D:/m/mmproj.gguf",
        lora_path="", mtp_path="", mtp_enabled=False, llm_api_key="k")


def test_llm_context_flag_is_slots_times_context(monkeypatch, restore_config_after):
    _set_llm_config(monkeypatch, 13312)
    args, cwd = _invoke()
    assert _pairs(args)["-c"] == str(LLM_N_SLOTS * 13312) == "26624"
    assert cwd == "D:/bin"


def test_llm_context_flag_uses_the_shipped_default(monkeypatch, restore_config_after):
    """기본값(슬롯당 13,312)이 그대로 llama-server -c 26624로 나간다 — 13312은 256의
    배수라 align_context가 손대지 않는다."""
    import Core.db.sql_schema as sql_schema
    _set_llm_config(monkeypatch, sql_schema.DEFAULT_SLOT_CONTEXT)
    assert _pairs(_invoke()[0])["-c"] == "26624"


def test_llm_context_flag_aligns_before_multiplying(monkeypatch, restore_config_after):
    """UI 값이 256 배수가 아니면 먼저 올림 보정(align_context)한 뒤 슬롯 수를 곱한다."""
    _set_llm_config(monkeypatch, 4000)
    args, _ = _invoke()
    assert _pairs(args)["-c"] == str(LLM_N_SLOTS * 4096)


def test_llm_swa_full_flag_follows_config(monkeypatch, restore_config_after):
    _set_llm_config(monkeypatch, 4096)
    monkeypatch.setattr(server_config.LLM, "SWA_FULL", True, raising=False)
    args, _ = _invoke()
    assert "--swa-full" in args
    monkeypatch.setattr(server_config.LLM, "SWA_FULL", False, raising=False)
    args, _ = _invoke()
    assert "--swa-full" not in args


def test_split_mode_tensor_only_for_cuda_multi_gpu(monkeypatch, restore_config_after):
    """tensor(텐서 병렬)는 CUDA + 활성 GPU 2장 이상에서만 — 그 외에는 layer로 강등한다. 옛 row 저장값은 tensor로 읽고,
    row가 쓰던 --main-gpu는 더 붙이지 않는다(2026-10-10)."""
    _set_llm_config(monkeypatch, 4096)
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0,1")
    monkeypatch.setattr(server_config.LLM, "GPU_SPLIT", "50,50")
    monkeypatch.setattr(server_config.LLM, "SPLIT_MODE", "tensor", raising=False)
    server_bin = SimpleNamespace(exe_path="D:/bin/llama-server.exe", bin_dir="D:/bin", env={})
    kw = dict(server_bin=server_bin, mmproj_path="D:/m/mmproj.gguf",
              lora_path="", mtp_path="", mtp_enabled=False, llm_api_key="k")
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    assert _pairs(args)["--split-mode"] == "tensor" and "--main-gpu" not in args
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="vulkan", **kw)
    assert _pairs(args)["--split-mode"] == "layer"
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0")
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    assert _pairs(args)["--split-mode"] == "layer"
    monkeypatch.setattr(server_config.LLM, "GPU_INDEX", "0,0")     # 중복 인덱스는 1장
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    assert _pairs(args)["--split-mode"] == "layer"
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", active_gpu_count=2, **kw)
    assert _pairs(args)["--split-mode"] == "tensor"
    monkeypatch.setattr(server_config.LLM, "SPLIT_MODE", "row", raising=False)   # 옛 저장값
    args, _ = SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", active_gpu_count=2, **kw)
    assert _pairs(args)["--split-mode"] == "tensor" and "--main-gpu" not in args
