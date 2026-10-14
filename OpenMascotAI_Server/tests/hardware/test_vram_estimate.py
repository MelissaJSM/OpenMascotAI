import os
import struct
import pytest

from Core.hardware import vram_estimate as ve
# 합성 GGUF 헬퍼는 tests/hardware/gguf_fixture.py(비테스트 모듈)에 있다 — 라우트 테스트와 공유.
from .gguf_fixture import _T_ARRAY, _T_BOOL, _T_FLOAT32, _T_STRING, _T_UINT32, _kv, _meta, _s, write_gguf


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


def test_read_gguf_meta_integer_sliding_window_pattern(tmp_path):
    # gemma-embedding류: 정수 N = N층마다 1층이 전역 → SWA 레이어 = layers - layers//N
    m = _meta(arch="gemma3", layers=12, extra={"gemma3.attention.sliding_window": (_T_UINT32, 512),
                                                "gemma3.attention.sliding_window_pattern": (_T_UINT32, 6)})
    assert ve.read_gguf_meta(write_gguf(tmp_path / "ge.gguf", m)).swa_layers == 10


def test_read_gguf_meta_rejects_bad_magic_missing_file_and_truncated(tmp_path):
    assert ve.read_gguf_meta(str(tmp_path / "none.gguf")) is None
    assert ve.read_gguf_meta(write_gguf(tmp_path / "bad.gguf", _meta(), magic=b"GGML")) is None
    p = write_gguf(tmp_path / "t.gguf", _meta())
    with open(p, "r+b") as f:
        f.truncate(40)
    assert ve.read_gguf_meta(p) is None


def test_read_gguf_meta_rejects_v1_and_unknown_value_type(tmp_path):
    assert ve.read_gguf_meta(write_gguf(tmp_path / "v1.gguf", _meta(), version=1)) is None
    m = {"general.weird": (99, None)}; m.update(_meta())          # 미지 타입 99(페이로드 없음) → None
    assert ve.read_gguf_meta(write_gguf(tmp_path / "unk.gguf", m)) is None


def test_read_gguf_meta_skips_string_arrays_and_unwanted_keys(tmp_path):
    m = {"tokenizer.ggml.tokens": (_T_ARRAY, (_T_STRING, ["<s>", "</s>", "안녕"])),
         "general.name": (_T_STRING, "x"), "llama.rope.freq_base": (_T_FLOAT32, 10000.0)}
    m.update(_meta())
    m["llama.vocab_size"] = (_T_ARRAY, (_T_UINT32, [1, 2, 3]))
    meta = ve.read_gguf_meta(write_gguf(tmp_path / "s.gguf", m))
    assert meta is not None and meta.block_count == 32


def test_read_gguf_meta_rejects_oversized_array(tmp_path):
    body = b"GGUF" + struct.pack("<I", 3) + struct.pack("<QQ", 0, 2)
    body += _kv("general.architecture", _T_STRING, "llama")
    body += _s("llama.attention.head_count_kv") + struct.pack("<I", _T_ARRAY) + struct.pack("<IQ", _T_UINT32, 1 << 25)
    p = tmp_path / "big.gguf"; p.write_bytes(body)
    assert ve.read_gguf_meta(str(p)) is None


def test_read_gguf_meta_rejects_numeric_array_over_materialize_cap(tmp_path):
    """값으로 읽는 숫자 배열은 _MAX_NUM_ARRAY(65536)까지만 — 65537개면 스킵 상한(_MAX_ARRAY) 아래여도 None."""
    n = ve._MAX_NUM_ARRAY + 1
    assert n < ve._MAX_ARRAY
    m = _meta()
    m["llama.attention.head_count_kv"] = (_T_ARRAY, (_T_UINT32, [8] * n))
    assert ve.read_gguf_meta(write_gguf(tmp_path / "num.gguf", m)) is None
    m["llama.attention.head_count_kv"] = (_T_ARRAY, (_T_UINT32, [8] * (n - 1)))
    assert ve.read_gguf_meta(write_gguf(tmp_path / "num_ok.gguf", m)).head_count_kv == 8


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


def test_swa_cache_tokens_follows_llama_cpp_iswa_non_unified_rule():
    # --no-kv-unified: 스트림(=슬롯)별 min(n_ctx/슬롯, n_swa + n_ubatch) × 슬롯 수
    from Core.LlamaCpp.server_args import LLM_N_SLOTS
    assert ve.swa_cache_tokens(1024, 8192) == LLM_N_SLOTS * (1024 + ve.SWA_UBATCH)
    assert ve.swa_cache_tokens(1024, 1500) == LLM_N_SLOTS * (1500 // LLM_N_SLOTS)
    assert ve.swa_cache_tokens(1024, 40960, n_slots=4) == 4 * (1024 + ve.SWA_UBATCH)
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


# ── 합성 앵커(스펙 §3-2) ─────────────────────────────────────────────────────
# gemma-4 31B 실제 헤더값(2026-09-10 덤프)과 파일 크기 상수로 실측 두 점을 재현한다.
GEMMA4_META = ve.GgufMeta(arch="gemma4", block_count=60, head_count=32, head_count_kv=14, key_length=512, value_length=512,
                          sliding_window=1024, swa_layers=50, head_count_kv_swa=16, head_count_kv_full=4,
                          key_length_swa=256, value_length_swa=256)
GEMMA4_MODEL_MB, GEMMA4_MMPROJ_MB = 16833, 1145      # gemma-4-31B_q4_0-it.gguf · gemma-4-31B-it-mmproj.gguf
ANCHOR_A_MB = 24700                                  # 실측 -np 2 -c 20480 (mmproj 포함 구성) → 24.7GB
ANCHOR_SLOPE_MB = 4000                               # 실측 -np 2/c 20480 → -np 4/c 40960: +4.0GB


def test_synthetic_anchor_gemma4_total_and_slope():
    kv_a = ve.kv_total_bytes(GEMMA4_META, "f16", n_ctx_total=20480, swa_full=False, n_slots=2) / 1024 ** 2
    total_a = GEMMA4_MODEL_MB + GEMMA4_MMPROJ_MB + kv_a + ve.COMPUTE_OVERHEAD_MB + ve.MMPROJ_COMPUTE_MB
    assert ANCHOR_A_MB * 0.85 <= total_a <= ANCHOR_A_MB * 1.15
    # 두 실측점은 -np도 다르다(2 → 4): 슬롯 2 고정이면 전역 레이어분 +1600MiB만 늘어 기울기를 재현하지 못한다.
    kv_b = ve.kv_total_bytes(GEMMA4_META, "f16", n_ctx_total=40960, swa_full=False, n_slots=4) / 1024 ** 2
    assert ANCHOR_SLOPE_MB * 0.75 <= kv_b - kv_a <= ANCHOR_SLOPE_MB * 1.25


# ── LLM 추정 ──────────────────────────────────────────────────────────────────
def test_estimate_llm_mb_sums_files_kv_and_overhead(tmp_path):
    model = write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=10 * 1024 * 1024)      # ≈10MB
    mmproj = tmp_path / "mmproj.gguf"; mmproj.write_bytes(b"\0" * (2 * 1024 * 1024))     # 2MB
    est = ve.estimate_llm_mb(model_path=model, mmproj_path=str(mmproj), mtp_path="", lora_path="",
                             n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert est["weights"] == pytest.approx(12, abs=1)
    assert est["kv"] == pytest.approx(131072 * 4096 / 1024 ** 2, abs=1)      # 512MB
    assert est["overhead"] == ve.COMPUTE_OVERHEAD_MB + ve.MMPROJ_COMPUTE_MB   # mmproj → clip 컴퓨트 버퍼 가산
    assert est["total"] == pytest.approx(est["weights"] + est["kv"] + est["overhead"], abs=1)
    cuda = ve.estimate_llm_mb(model_path=model, mmproj_path=str(mmproj), mtp_path="", lora_path="",
                              n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="cuda", swa_full=False)
    assert cuda["overhead"] == ve.COMPUTE_OVERHEAD_MB + ve.MMPROJ_COMPUTE_MB + ve.CUDA_CONTEXT_MB
    plain = ve.estimate_llm_mb(model_path=model, mmproj_path="", mtp_path="", lora_path="",
                               n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert plain["overhead"] == ve.COMPUTE_OVERHEAD_MB
    # 지정됐지만 존재하지 않는 mmproj 경로 — 기동이 로드하지 못하므로 clip 컴퓨트 버퍼도 가산하지 않는다
    missing = ve.estimate_llm_mb(model_path=model, mmproj_path=str(tmp_path / "nope-mmproj.gguf"), mtp_path="",
                                 lora_path="", n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1,
                                 backend="vulkan", swa_full=False)
    assert missing["overhead"] == ve.COMPUTE_OVERHEAD_MB and missing["weights"] == plain["weights"]


def test_estimate_llm_mb_partial_offload_scales_model_and_kv_only(tmp_path):
    model = write_gguf(tmp_path / "m.gguf", _meta(layers=32), pad_bytes=32 * 1024 * 1024)
    lora = tmp_path / "a.lora.gguf"; lora.write_bytes(b"\0" * (4 * 1024 * 1024))         # 4MB — -ngl과 무관하게 전량
    full = ve.estimate_llm_mb(model_path=model, mmproj_path="", mtp_path="", lora_path=str(lora),
                              n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    half = ve.estimate_llm_mb(model_path=model, mmproj_path="", mtp_path="", lora_path=str(lora),
                              n_ctx_total=4096, cache_type="f16", n_gpu_layers=16, backend="vulkan", swa_full=False)
    assert full["weights"] == pytest.approx(36, abs=1)
    assert half["weights"] == pytest.approx(16 + 4, abs=1)
    assert half["kv"] == pytest.approx(full["kv"] / 2, abs=1)


def test_estimate_llm_mb_without_meta_reports_kv_none(tmp_path):
    p = tmp_path / "raw.gguf"; p.write_bytes(b"\0" * (3 * 1024 * 1024))
    est = ve.estimate_llm_mb(model_path=str(p), mmproj_path="", mtp_path="", lora_path="",
                             n_ctx_total=4096, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert est["kv"] is None and est["total"] == pytest.approx(3 + ve.COMPUTE_OVERHEAD_MB, abs=1)


# ── GPU별 합산 ────────────────────────────────────────────────────────────────
GPUS = [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 12000}, {"gpu_id": 1, "gpu_name": "B", "gpu_total": 8000}]


def _cfg(tmp_path, **kw):
    write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=10 * 1024 * 1024)     # LOCATION/LOCATION_MODEL이 가리키는 파일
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
    assert out["llm"] is None and any("대화 모델을 고르지 않았거나 그 파일이 없어" in n for n in out["notes"])


def test_estimate_per_gpu_auto_roles_go_to_first_gpu_with_note(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, TTS_GPU_INDEX=-1, FILTER_GPU_INDEX=-1, ASR_GPU_INDEX=-1), GPUS)
    assert out["gpus"][0]["items"]["tts"] == ve.TTS_GPU_MB and out["gpus"][0]["items"]["asr"] == ve.ASR_MB["0.6b"]
    assert any("자동" in n for n in out["notes"])
    auto = next(m for m in out["notes_i18n"] if m["tpl"].startswith("자동으로 정해지는 부품"))
    assert auto["args"][0]["tpl"].count("{") >= 2          # 부품 목록은 원소별 중첩 인자(용어 사전 이름 — 웹이 번역)
    assert {"tpl": "감정 분석", "args": []} in auto["args"][0]["args"]
    assert {"tpl": "목소리", "args": []} in auto["args"][0]["args"]


def test_estimate_per_gpu_asr_cuda_adds_context_overhead(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, BACKEND="cuda"), GPUS)
    assert out["gpus"][1]["items"]["asr"] == ve.ASR_MB["0.6b"] + ve.CUDA_CONTEXT_MB


def test_estimate_per_gpu_handles_empty_gpu_list(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path), [])
    assert out["gpus"] == [] and out["llm"] is not None


def test_estimate_per_gpu_llm_without_assigned_gpu_falls_back_to_all(tmp_path):
    base = dict(TTS_MODE=0, FILTER_USE_GPU=False, ASR_ENABLED=False)
    for idx in ("", "7"):                                    # 빈 값 · 목록에 없는 id
        out = ve.estimate_per_gpu(_cfg(tmp_path, GPU_INDEX=idx, **base), GPUS)
        llm0, llm1 = out["gpus"][0]["items"]["llm"], out["gpus"][1]["items"]["llm"]
        assert llm0 is not None and llm0 == pytest.approx(llm1, abs=1)
        assert llm0 + llm1 == pytest.approx(out["llm"]["total"], abs=1)
        assert any("정해지지 않았거나 찾을 수 없어" in n for n in out["notes"])


def test_estimate_per_gpu_mmproj_fallback_from_model_dir(tmp_path):
    (tmp_path / "x-mmproj.gguf").write_bytes(b"\0" * (2 * 1024 * 1024))
    out = ve.estimate_per_gpu(_cfg(tmp_path, MMPROJ_PATH=""), GPUS)
    assert out["llm"]["overhead"] == ve.COMPUTE_OVERHEAD_MB + ve.MMPROJ_COMPUTE_MB
    assert out["llm"]["weights"] == pytest.approx(12, abs=1)
    assert not any("그림 이해용 파일" in n for n in out["notes"])


def test_estimate_per_gpu_missing_mmproj_path_notes(tmp_path):
    """지정한 mmproj 경로가 파일이 아니면 note로 알린다(기동 resolve_model_files가 mmproj를 필수로 봄) —
    LLM 추정은 그대로 계산하고 clip 컴퓨트 버퍼는 가산하지 않는다."""
    out = ve.estimate_per_gpu(_cfg(tmp_path, MMPROJ_PATH=str(tmp_path / "nope-mmproj.gguf")), GPUS)
    assert any("그림 이해용 파일" in n for n in out["notes"])
    assert any("다시 고른 뒤 [설정 적용]을 누르세요" in n for n in out["notes"])      # 경고에는 다음 할 일을 붙인다
    assert out["llm"] is not None and out["llm"]["overhead"] == ve.COMPUTE_OVERHEAD_MB


@pytest.mark.parametrize("bad", ["abc", "3.5", " "])
def test_estimate_per_gpu_tolerates_non_int_gpu_layers(tmp_path, bad):
    """폼 입력 중 값("abc"·"3.5")은 -1(전량 오프로드)로 관용 — 예외 없이 LLM이 계산된다."""
    out = ve.estimate_per_gpu(_cfg(tmp_path, GPU_LAYERS=bad), GPUS)
    full = ve.estimate_per_gpu(_cfg(tmp_path, GPU_LAYERS=-1), GPUS)
    assert out["llm"] is not None and out["llm"]["total"] == full["llm"]["total"]


def test_estimate_per_gpu_normalizes_string_booleans(tmp_path):
    out = ve.estimate_per_gpu(_cfg(tmp_path, FILTER_USE_GPU="false", ASR_ENABLED="1", SWA_FULL="true"), GPUS)
    assert out["gpus"][0]["items"]["emotion"] is None and out["gpus"][1]["items"]["asr"] == ve.ASR_MB["0.6b"]


def _find_gemma4_model():
    import glob
    root = os.path.join(os.path.dirname(ve.__file__), "..", "..", "Models", "LLM")
    hits = sorted(p for p in glob.glob(os.path.join(root, "**", "gemma-4*.gguf"), recursive=True)
                  if "mmproj" not in os.path.basename(p).lower())
    return hits[0] if hits else None


def test_anchor_real_model_if_present():
    """실측 앵커(server_args.py 주석): gemma-4 31B f16 KV, -np 2 -c 20480, mmproj 포함 구성 → 24.7GB.
    단위: 실측 24.7GB를 24700MiB로 본다(GB/GiB 차 ±3.5%는 ±15% 허용 범위 안). 개발 PC에 모델이 없으면 skip."""
    from Core.LlamaCpp.mmproj import find_mmproj_file
    path = _find_gemma4_model()
    if not path:
        pytest.skip("gemma-4 GGUF 없음")
    mmproj = find_mmproj_file(os.path.dirname(path)) or ""
    est = ve.estimate_llm_mb(model_path=path, mmproj_path=mmproj, mtp_path="", lora_path="",
                             n_ctx_total=20480, cache_type="f16", n_gpu_layers=-1, backend="vulkan", swa_full=False)
    assert est["kv"] is not None
    assert ANCHOR_A_MB * 0.85 <= est["total"] <= ANCHOR_A_MB * 1.15, est
