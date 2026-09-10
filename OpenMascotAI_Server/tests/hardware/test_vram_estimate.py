import os
import struct
import pytest

from Core.hardware import vram_estimate as ve

# ── 합성 GGUF(헤더+KV 메타데이터만; 텐서 0개) ───────────────────────────────
_T_UINT32, _T_FLOAT32, _T_BOOL, _T_STRING, _T_ARRAY, _T_UINT64 = 4, 6, 7, 8, 9, 10
_ARR_FMT = {_T_UINT32: "<I", _T_BOOL: "<?"}


def _s(text: str) -> bytes:
    b = text.encode("utf-8")
    return struct.pack("<Q", len(b)) + b


def _kv(key: str, vtype: int, value) -> bytes:
    out = _s(key) + struct.pack("<I", vtype)
    if vtype == _T_UINT32:
        out += struct.pack("<I", value)
    elif vtype == _T_FLOAT32:
        out += struct.pack("<f", value)
    elif vtype == _T_STRING:
        out += _s(value)
    elif vtype == _T_ARRAY:          # value = (elem_type, [values]) — uint32·bool 배열만 지원
        et, vals = value
        out += struct.pack("<IQ", et, len(vals)) + b"".join(struct.pack(_ARR_FMT[et], v) for v in vals)
    return out


def write_gguf(path, meta: dict, version: int = 3, magic: bytes = b"GGUF", pad_bytes: int = 0):
    """meta: {key: (vtype, value)} — 순서대로 쓴다. pad_bytes만큼 뒤에 0을 붙여 파일 크기를 흉내 낸다."""
    body = magic + struct.pack("<I", version) + struct.pack("<QQ", 0, len(meta))
    for k, (t, v) in meta.items():
        body += _kv(k, t, v)
    with open(path, "wb") as f:
        f.write(body + b"\0" * pad_bytes)
    return str(path)


def _meta(arch="llama", layers=32, heads=32, kv_heads=8, key_len=128, val_len=128, emb=4096, extra=None):
    m = {
        "general.architecture": (_T_STRING, arch),
        f"{arch}.block_count": (_T_UINT32, layers),
        f"{arch}.attention.head_count": (_T_UINT32, heads),
        f"{arch}.attention.head_count_kv": (_T_UINT32, kv_heads),
        f"{arch}.attention.key_length": (_T_UINT32, key_len),
        f"{arch}.attention.value_length": (_T_UINT32, val_len),
        f"{arch}.embedding_length": (_T_UINT32, emb),
    }
    m.update(extra or {})
    return m


def test_read_gguf_meta_basic(tmp_path):
    p = write_gguf(tmp_path / "m.gguf", _meta())
    meta = ve.read_gguf_meta(p)
    assert meta is not None
    assert (meta.arch, meta.block_count, meta.head_count, meta.head_count_kv) == ("llama", 32, 32, 8)
    assert (meta.key_length, meta.value_length, meta.sliding_window) == (128, 128, 0)


def test_read_gguf_meta_falls_back_to_embedding_over_heads(tmp_path):
    m = _meta()
    del m["llama.attention.key_length"]; del m["llama.attention.value_length"]
    p = write_gguf(tmp_path / "m.gguf", m)
    meta = ve.read_gguf_meta(p)
    assert meta.key_length == 4096 // 32 and meta.value_length == 4096 // 32


def test_read_gguf_meta_kv_heads_default_to_heads_and_array_average(tmp_path):
    m = _meta()
    del m["llama.attention.head_count_kv"]
    m["llama.attention.head_count_kv"] = (_T_ARRAY, (_T_UINT32, [8, 8, 4, 4]))   # 레이어별 배열 → 평균 6
    p = write_gguf(tmp_path / "m.gguf", m)
    assert ve.read_gguf_meta(p).head_count_kv == 6
    m2 = _meta(); del m2["llama.attention.head_count_kv"]
    assert ve.read_gguf_meta(write_gguf(tmp_path / "m2.gguf", m2)).head_count_kv == 32


def test_read_gguf_meta_reads_sliding_window(tmp_path):
    m = _meta(arch="gemma3", extra={"gemma3.attention.sliding_window": (_T_UINT32, 1024)})
    assert ve.read_gguf_meta(write_gguf(tmp_path / "g.gguf", m)).sliding_window == 1024


def test_read_gguf_meta_reads_swa_pattern_and_per_group_kv_heads(tmp_path):
    """gemma-4 실제 헤더 모양: 레이어별 head_count_kv(SWA 16·전역 4)·sliding_window_pattern(bool)·key_length_swa."""
    m = _meta(arch="gemma4", layers=6, kv_heads=16, key_len=512, val_len=512, extra={
        "gemma4.attention.head_count_kv": (_T_ARRAY, (_T_UINT32, [16, 16, 16, 16, 16, 4])),
        "gemma4.attention.sliding_window": (_T_UINT32, 1024),
        "gemma4.attention.sliding_window_pattern": (_T_ARRAY, (_T_BOOL, [True, True, True, True, True, False])),
        "gemma4.attention.key_length_swa": (_T_UINT32, 256),
        "gemma4.attention.value_length_swa": (_T_UINT32, 256),
    })
    meta = ve.read_gguf_meta(write_gguf(tmp_path / "g4.gguf", m))
    assert (meta.swa_layers, meta.head_count_kv_swa, meta.head_count_kv_full) == (5, 16, 4)
    assert (meta.key_length_swa, meta.value_length_swa) == (256, 256)
    assert meta.attn_layers == -1                      # 하이브리드 아님 → 전 레이어가 KV 보유


def test_read_gguf_meta_reads_full_attention_interval(tmp_path):
    """qwen35 하이브리드: full_attention_interval=4 → 4레이어 중 1개만 토큰별 KV(나머지는 선형/SSM)."""
    m = _meta(arch="qwen35", layers=8, extra={"qwen35.full_attention_interval": (_T_UINT32, 4)})
    meta = ve.read_gguf_meta(write_gguf(tmp_path / "q.gguf", m))
    assert meta.attn_layers == 2 and meta.swa_layers == -1


def test_read_gguf_meta_rejects_bad_magic_missing_file_and_truncated(tmp_path):
    assert ve.read_gguf_meta(str(tmp_path / "none.gguf")) is None
    assert ve.read_gguf_meta(write_gguf(tmp_path / "bad.gguf", _meta(), magic=b"GGML")) is None
    p = write_gguf(tmp_path / "t.gguf", _meta())
    with open(p, "r+b") as f:
        f.truncate(40)
    assert ve.read_gguf_meta(p) is None


def test_read_gguf_meta_is_cached_by_path_size_mtime(tmp_path, monkeypatch):
    p = write_gguf(tmp_path / "m.gguf", _meta())
    ve.reset_cache_for_tests()
    ve.read_gguf_meta(p)
    calls = []
    monkeypatch.setattr(ve, "_parse_gguf", lambda path: calls.append(path) or None)
    ve.read_gguf_meta(p)                       # 같은 (경로, size, mtime) → 파싱 안 함
    assert calls == []


# ── KV 공식 ──────────────────────────────────────────────────────────────────
def _m(**kw):
    return ve.GgufMeta(arch="llama", block_count=kw.get("layers", 32), head_count=32,
                       head_count_kv=kw.get("kv", 8), key_length=128, value_length=128,
                       sliding_window=kw.get("swa", 0))


def test_kv_bytes_per_token_f16_and_quant():
    # 2(K,V 아님 — key+value 합으로 표현) : layers × kv_heads × (128+128) × 2바이트 = 32×8×256×2 = 131072
    assert ve.kv_bytes_per_token(_m(), "f16") == 131072
    assert ve.kv_bytes_per_token(_m(), "") == 131072            # 빈 값 = f16
    assert ve.kv_bytes_per_token(_m(), "q8_0") == int(32 * 8 * 256 * 1.0625)
    assert ve.kv_bytes_per_token(_m(), "q4_0") == int(32 * 8 * 256 * 0.5625)


def test_swa_cache_tokens_follows_llama_cpp_iswa_cache_size():
    # llama.cpp iswa 캐시 = n_swa × n_seq_max + n_ubatch(총 컨텍스트 상한)
    from Core.LlamaCpp.server_args import LLM_N_SLOTS
    assert ve.swa_cache_tokens(1024, 8192) == 1024 * LLM_N_SLOTS + ve.SWA_UBATCH
    assert ve.swa_cache_tokens(1024, 1500) == 1500
    assert ve.swa_cache_tokens(0, 8192) == 8192


def test_kv_total_limits_swa_layers_unless_swa_full():
    meta = _m(swa=1024)
    full = ve.kv_bytes_per_token(meta, "f16") * 8192
    limited = ve.kv_total_bytes(meta, "f16", n_ctx_total=8192, swa_full=False)
    # 패턴 미상 → 절반이 SWA 레이어라 가정: 절반은 8192, 절반은 SWA 캐시 토큰 수
    assert limited == full // 2 + (full // 2) * ve.swa_cache_tokens(1024, 8192) // 8192
    assert ve.kv_total_bytes(meta, "f16", n_ctx_total=8192, swa_full=True) == full
    assert ve.kv_total_bytes(_m(), "f16", n_ctx_total=8192, swa_full=False) == ve.kv_bytes_per_token(_m(), "f16") * 8192


def test_kv_uses_header_swa_pattern_and_per_group_heads():
    # gemma-4 31B 실제 값: 60층 중 SWA 50(16헤드×(256+256))·전역 10(4헤드×(512+512))
    meta = ve.GgufMeta(arch="gemma4", block_count=60, head_count=32, head_count_kv=14, key_length=512, value_length=512,
                       sliding_window=1024, swa_layers=50, head_count_kv_swa=16, head_count_kv_full=4,
                       key_length_swa=256, value_length_swa=256)
    full_per_tok = 10 * 4 * 1024 * 2
    swa_per_tok = 50 * 16 * 512 * 2
    assert ve.kv_bytes_per_token(meta, "f16") == full_per_tok + swa_per_tok
    n = 20480
    assert ve.kv_total_bytes(meta, "f16", n_ctx_total=n, swa_full=False) == full_per_tok * n + swa_per_tok * ve.swa_cache_tokens(1024, n)
    assert ve.kv_total_bytes(meta, "f16", n_ctx_total=n, swa_full=True) == (full_per_tok + swa_per_tok) * n


def test_kv_hybrid_counts_only_attention_layers():
    # qwen35류: 65층 중 full_attention_interval=4 → 16층만 토큰별 KV
    meta = ve.GgufMeta(arch="qwen35", block_count=65, head_count=24, head_count_kv=4, key_length=256, value_length=256,
                       sliding_window=0, attn_layers=16)
    assert ve.kv_bytes_per_token(meta, "f16") == 16 * 4 * 512 * 2
    assert ve.kv_total_bytes(meta, "f16", n_ctx_total=1000, swa_full=False) == 16 * 4 * 512 * 2 * 1000


# ── LLM 추정 ──────────────────────────────────────────────────────────────────
def test_estimate_llm_mb_sums_files_kv_and_overhead(tmp_path):
    model = write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=10 * 1024 * 1024)      # ≈10MB
    mmproj = tmp_path / "mmproj.gguf"; mmproj.write_bytes(b"\0" * (2 * 1024 * 1024))     # 2MB
    est = ve.estimate_llm_mb(model_path=model, mmproj_path=str(mmproj), mtp_path="", lora_path="",
                             n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert est["weights"] == pytest.approx(12, abs=1)
    assert est["kv"] == pytest.approx(131072 * 4096 / 1024 ** 2, abs=1)      # 512MB
    assert est["overhead"] == ve.COMPUTE_OVERHEAD_MB
    assert est["total"] == pytest.approx(est["weights"] + est["kv"] + est["overhead"], abs=1)
    cuda = ve.estimate_llm_mb(model_path=model, mmproj_path=str(mmproj), mtp_path="", lora_path="",
                              n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="cuda", swa_full=False)
    assert cuda["overhead"] == ve.COMPUTE_OVERHEAD_MB + ve.CUDA_CONTEXT_MB


def test_estimate_llm_mb_partial_offload_scales_weights_and_kv(tmp_path):
    model = write_gguf(tmp_path / "m.gguf", _meta(layers=32), pad_bytes=32 * 1024 * 1024)
    full = ve.estimate_llm_mb(model_path=model, mmproj_path="", mtp_path="", lora_path="",
                              n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    half = ve.estimate_llm_mb(model_path=model, mmproj_path="", mtp_path="", lora_path="",
                              n_ctx_total=4096, cache_type="f16", n_gpu_layers=16, backend="vulkan", swa_full=False)
    assert half["weights"] == pytest.approx(full["weights"] / 2, abs=1)
    assert half["kv"] == pytest.approx(full["kv"] / 2, abs=1)


def test_estimate_llm_mb_without_meta_reports_kv_none(tmp_path):
    p = tmp_path / "raw.gguf"; p.write_bytes(b"\0" * (3 * 1024 * 1024))
    est = ve.estimate_llm_mb(model_path=str(p), mmproj_path="", mtp_path="", lora_path="",
                             n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert est["kv"] is None and est["total"] == pytest.approx(3 + ve.COMPUTE_OVERHEAD_MB, abs=1)


# ── GPU별 합산 ────────────────────────────────────────────────────────────────
GPUS = [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 12000}, {"gpu_id": 1, "gpu_name": "B", "gpu_total": 8000}]


def _cfg(tmp_path, **kw):
    model = write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=10 * 1024 * 1024)
    base = {"LLM_PROVIDER_MODE": "local", "LOCATION": str(tmp_path), "LOCATION_MODEL": "m.gguf",
            "MMPROJ_PATH": "", "MTP_PATH": "", "MTP_ENABLED": False, "LORA_PATH": "", "CONTEXT": 2048,
            "CACHE_QUANT": "f16", "GPU_LAYERS": -1, "GPU_INDEX": "0", "GPU_SPLIT": "", "BACKEND": "vulkan",
            "TTS_MODE": 1, "TTS_GPU_INDEX": 0, "FILTER_USE_GPU": True, "FILTER_GPU_INDEX": 0,
            "ASR_ENABLED": True, "ASR_MODEL": "0.6b", "ASR_GPU_INDEX": 1}
    base.update(kw)
    return base


def test_estimate_per_gpu_assigns_roles_and_levels(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path), GPUS)
    g0, g1 = out["gpus"]
    assert g0["items"]["llm"] is not None and g0["items"]["tts"] == ve.TTS_GPU_MB and g0["items"]["emotion"] == ve.EMOTION_GPU_MB
    assert g0["items"]["asr"] is None and g1["items"]["asr"] == ve.ASR_MB["0.6b"] and g1["items"]["llm"] is None
    assert g0["total_mb"] == pytest.approx(g0["items"]["llm"] + ve.TTS_GPU_MB + ve.EMOTION_GPU_MB, abs=1)
    assert g0["capacity_mb"] == 12000 and g0["level"] == "ok" and out["llm"]["total"] == pytest.approx(g0["items"]["llm"], abs=1)
    assert g0["ratio"] == pytest.approx(g0["total_mb"] / 12000, abs=0.001)


def test_estimate_per_gpu_levels_ok_warn_over(tmp_path):
    # LLM = 가중치 ≈10MB + KV(131072B/토큰 × 2×CONTEXT) + 고정비 512MB; TTS 1950MB; 총량 3200MB
    small = [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 3200}]
    base = dict(ASR_ENABLED=False, FILTER_USE_GPU=False, TTS_MODE=1)
    ok = ve.estimate_per_gpu(_cfg(tmp_path, CONTEXT=1024, **base), small)      # KV 256 → ≈2728/3200 = 0.85
    assert ok["gpus"][0]["level"] == "ok"
    warn = ve.estimate_per_gpu(_cfg(tmp_path, CONTEXT=2048, **base), small)    # KV 512 → ≈2984/3200 = 0.93
    assert warn["gpus"][0]["level"] == "warn"
    over = ve.estimate_per_gpu(_cfg(tmp_path, CONTEXT=4096, **base), small)    # KV 1024 → ≈3496/3200 = 1.09
    assert over["gpus"][0]["level"] == "over"


def test_estimate_per_gpu_splits_llm_by_ratio_or_evenly(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, GPU_INDEX="0,1", GPU_SPLIT="75,25", TTS_MODE=0, FILTER_USE_GPU=False, ASR_ENABLED=False), GPUS)
    llm0, llm1 = out["gpus"][0]["items"]["llm"], out["gpus"][1]["items"]["llm"]
    assert llm0 == pytest.approx(out["llm"]["total"] * 0.75, abs=1) and llm1 == pytest.approx(out["llm"]["total"] * 0.25, abs=1)
    even = ve.estimate_per_gpu(_cfg(tmp_path, GPU_INDEX="0,1", GPU_SPLIT="", TTS_MODE=0, FILTER_USE_GPU=False, ASR_ENABLED=False), GPUS)
    assert even["gpus"][0]["items"]["llm"] == pytest.approx(even["gpus"][1]["items"]["llm"], abs=1)


def test_estimate_per_gpu_api_mode_has_no_llm(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, LLM_PROVIDER_MODE="api"), GPUS)
    assert out["llm"] is None and all(g["items"]["llm"] is None for g in out["gpus"])
    assert out["gpus"][0]["items"]["tts"] == ve.TTS_GPU_MB


def test_estimate_per_gpu_model_missing_note(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, LOCATION_MODEL="nope.gguf"), GPUS)
    assert out["llm"] is None and any("LLM 모델" in n for n in out["notes"])


def test_estimate_per_gpu_auto_roles_go_to_first_gpu_with_note(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, TTS_GPU_INDEX=-1, FILTER_GPU_INDEX=-1, ASR_GPU_INDEX=-1), GPUS)
    assert out["gpus"][0]["items"]["tts"] == ve.TTS_GPU_MB and out["gpus"][0]["items"]["asr"] == ve.ASR_MB["0.6b"]
    assert any("자동" in n for n in out["notes"])


def test_estimate_per_gpu_asr_cuda_adds_context_overhead(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, BACKEND="cuda"), GPUS)
    assert out["gpus"][1]["items"]["asr"] == ve.ASR_MB["0.6b"] + ve.CUDA_CONTEXT_MB


def test_estimate_per_gpu_handles_empty_gpu_list(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path), [])
    assert out["gpus"] == [] and out["llm"] is not None


def test_anchor_real_model_if_present():
    """실측 앵커(server_args.py 주석): gemma-4 31B f16 KV, 총 컨텍스트 20480 → 24.7GB. 개발 PC에 모델이 없으면 skip."""
    import Core.runtime.server_config as sc
    path = os.path.join(str(sc.LLM.LOCATION or ""), str(sc.LLM.LOCATION_MODEL or ""))
    if not (sc.LLM.LOCATION and os.path.isfile(path) and "gemma-4" in path.lower()):
        pytest.skip("gemma-4 GGUF 없음")
    est = ve.estimate_llm_mb(model_path=path, mmproj_path="", mtp_path="", lora_path="",
                             n_ctx_total=20480, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert est["kv"] is not None
    assert 24700 * 0.85 <= est["total"] <= 24700 * 1.15
