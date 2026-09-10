# LLM API 모드 4차 구현 계획 — 저사양 프리셋·GPU 카드 예상 VRAM·컨셉 자동 생성 API화

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 모니터링 탭 `저사양` 버튼 하나로 보조 모델(TTS·감정·ASR)을 CPU/끄기로 바꾸고, LLM 탭 GPU 카드에 슬롯별 예상 VRAM(가중치+KV+보조 모델)을 보여주며, API 모드에서도 컨셉 자동 생성이 되게 한다. 로컬 모드 회귀 0.

**Architecture:** (1) 저사양 버튼은 window 이벤트 `oma:apply-low-vram-preset`(dryRun/changed 카운터)로 세 탭의 폼만 바꾸고 기존 dirty 폴링·설정 적용에 맡긴다. (2) `Core/hardware/vram_estimate.py`가 GGUF 헤더에서 레이어·KV 헤드·헤드 차원을 읽어 KV를 계산하고 파일 크기·고정비·보조 모델 실측 상수를 `gpu_roles` 배정대로 GPU별 합산, 관리 서버 `POST /api/llm/vram-estimate`가 폼 config를 받아 돌려주고 LLM 탭이 0.5초 디바운스로 그린다. (3) `Core/ai/providers/oneshot.py`가 활성 프로바이더로 비스트리밍 1회 호출(400 → `retry_payload` 사다리)을 하고 `concept_gen`이 API 모드면 임시 llama-server 대신 이걸 쓴다.

**Tech Stack:** Python 3.13/FastAPI, struct(GGUF 헤더), requests, 바닐라 JS. 스펙: `docs/superpowers/specs/2026-09-10-llm-api-mode-phase4-design.md`.

**작업 규칙(공통)**: 작업 디렉터리 `OpenMascotAI_Server/`, 테스트 `venv\Scripts\python.exe -m pytest <경로> -q`(전체 현재 2327 passed, 1 skipped — 매 태스크 녹색). 커밋 한국어 + 트레일러 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>` / `Claude-Session: https://claude.ai/code/session_01KmRqruZ8mgxhYRpoQarNxq`. 관리 프로세스는 `Core.ai.llm_handler`·SDK를 import하지 않는다(`tests/ai/test_anthropic_native.py::test_manager_import_does_not_load_sdk`). 파일 편집은 Edit/Write 도구로(파이썬 heredoc 패치 금지). 기존 테스트는 명시된 것만 수정.

**파일 구조**
```
Core/hardware/vram_estimate.py         (신규) GGUF 헤더 파서·KV 공식·LLM 추정·GPU별 합산
Core/manager/routes/vram.py            (신규) POST /api/llm/vram-estimate
Core/manager/routes/__init__.py        (수정) vram.build_router 등록
Core/ai/providers/base.py              (수정) PURPOSE_CONCEPT
Core/ai/providers/openai_compat.py     (수정) API_MAX_TOKENS[PURPOSE_CONCEPT]
Core/ai/providers/oneshot.py           (신규) complete_once
Core/manager/concept_gen.py            (수정) API 모드 분기 _run_generation_api
Core/manager/routes/character.py       (수정) API 모드 409 제거
Ui/web/js/main.js                      (수정) llm.setConfigCollector(collectAll)
Ui/web/js/tabs/llm.js                  (수정) 예상 VRAM 디바운스 조회·렌더 호출
Ui/web/js/tabs/llm/gpu.js              (수정) 슬롯별 예상 줄·renderEstimate
Ui/web/js/tabs/monitoring.js           (수정) 저사양 버튼
Ui/web/js/tabs/ttsfilter.js            (수정) oma:apply-low-vram-preset 구독
Ui/web/js/tabs/asr.js                  (수정) oma:apply-low-vram-preset 구독
Ui/web/js/tabs/character.js            (수정) API 모드 안내 문구·비활성 제거
Ui/web/css/style.css                   (수정) .gpu-est-warn/.gpu-est-over
tests/hardware/test_vram_estimate.py   (신규)
tests/manager/test_routes_vram.py      (신규)
tests/ai/test_oneshot.py               (신규)
tests/manager/test_concept_gen.py      (수정) API 모드 3건
tests/manager/test_routes_character.py (수정 또는 신규) API 모드 200
tests/test_web_ui_static.py            (수정) 4차 계약 2건
docs/superpowers/specs/…phase4-design.md (수정) §7 구현 결과
README.md                              (수정) 저사양·예상 VRAM·컨셉 생성 API 문장
```

---

### Task 1: `Core/hardware/vram_estimate.py` — GGUF 헤더·KV 공식·LLM 추정·GPU별 합산

**Files:**
- Create: `Core/hardware/vram_estimate.py`
- Test: `tests/hardware/test_vram_estimate.py`

배경: `Core/hardware/gpu_roles.py`의 `role_requests(llm_csv, tts_mode, tts_idx, filter_gpu, filter_idx, asr_on, asr_idx, provider_mode)`·`assign_roles(requests, gpu_ids) -> (by_gpu: {gpu_id: [역할...]}, auto: [역할...])`, 역할 상수 `ROLE_LLM="LLM"`, `ROLE_TTS="TTS"`, `ROLE_EMOTION="감정분석"`, `ROLE_ASR="ASR"`. `Core/LlamaCpp/server_args.py`의 `llm_total_context(context) -> int`(슬롯 수 × 컨텍스트), `LLM_N_SLOTS=2`. GPU 목록 항목: `{"gpu_id", "gpu_name", "gpu_total"(MB), "vendor_id", ...}`. config dict 키(폼/스냅샷과 동일): `LLM_PROVIDER_MODE`, `LOCATION`, `LOCATION_MODEL`, `MMPROJ_PATH`, `MTP_PATH`, `MTP_ENABLED`, `LORA_PATH`, `CONTEXT`, `CACHE_QUANT`(""·f16·q8_0·q4_0), `GPU_LAYERS`(-1=전체), `GPU_INDEX`("0,1"), `GPU_SPLIT`("60,40" 또는 ""), `BACKEND`(auto/vulkan/cuda), `TTS_MODE`(0/1/2), `TTS_GPU_INDEX`, `FILTER_USE_GPU`, `FILTER_GPU_INDEX`, `ASR_ENABLED`, `ASR_MODEL`("0.6b"/"1.7b"), `ASR_GPU_INDEX`, `SWA_FULL`(bool; 키가 없으면 False).

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/hardware/test_vram_estimate.py`

```python
import os
import struct
import pytest

from Core.hardware import vram_estimate as ve

# ── 합성 GGUF(헤더+KV 메타데이터만; 텐서 0개) ───────────────────────────────
_T_UINT32, _T_FLOAT32, _T_STRING, _T_ARRAY, _T_UINT64 = 4, 6, 8, 9, 10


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
    elif vtype == _T_ARRAY:          # value = (elem_type, [values]) — uint32 배열만 지원
        et, vals = value
        out += struct.pack("<IQ", et, len(vals)) + b"".join(struct.pack("<I", v) for v in vals)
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


def test_kv_total_limits_swa_layers_unless_swa_full():
    meta = _m(swa=1024)
    full = ve.kv_bytes_per_token(meta, "f16") * 8192
    limited = ve.kv_total_bytes(meta, "f16", n_ctx_total=8192, swa_full=False)
    # 절반이 SWA 레이어라 가정: 절반은 8192, 절반은 min(8192, 1024)
    assert limited == full // 2 + (full // 2) * 1024 // 8192
    assert ve.kv_total_bytes(meta, "f16", n_ctx_total=8192, swa_full=True) == full
    assert ve.kv_total_bytes(_m(), "f16", n_ctx_total=8192, swa_full=False) == ve.kv_bytes_per_token(_m(), "f16") * 8192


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
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/hardware/test_vram_estimate.py -q` → `ModuleNotFoundError: Core.hardware.vram_estimate`.

- [ ] **Step 3: 구현** — `Core/hardware/vram_estimate.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/vram_estimate.py
# 기동 전 예상 VRAM(스펙 4차 §3). 순수 함수 — 파일 stat·GGUF 헤더(KV 메타데이터)만 읽고 텐서는 건드리지 않는다.
# LLM = 가중치(GGUF 파일 크기 합) + KV 캐시(레이어×KV헤드×(K+V 차원)×타입 바이트×총 컨텍스트) + 컴퓨트 고정비.
# 보조 모델은 실측 상수(2026-09-10, 메모 aux-model-vram): TTS GPU 1.94GB·감정 0.58GB·ASR 0.6b 1.9GB(-c 2048 -np 1)·
# 1.7b 3.2GB·화자 0. CUDA 컨텍스트 고정비 ≈ 250MB(Vulkan 대비).
# 근사치다 — 드라이버·데스크톱·다른 프로그램 사용분은 포함하지 않는다(UI 안내 문구).
# ──────────────────────────────────────────────────────────────────────────────
import os
import struct
from dataclasses import dataclass
from typing import Dict, List, Optional, Tuple

from Core.hardware import gpu_roles
from Core.LlamaCpp.server_args import llm_total_context

TTS_GPU_MB = 1950
EMOTION_GPU_MB = 600
ASR_MB = {"0.6b": 1900, "1.7b": 3200}
SPEAKER_MB = 0
CUDA_CONTEXT_MB = 250
COMPUTE_OVERHEAD_MB = 512
WARN_RATIO = 0.9
OVER_RATIO = 1.0

# KV 캐시 타입별 토큰당 원소 바이트(블록 스케일 포함). 빈 값·미지 값은 f16.
_KV_BYTES = {"f16": 2.0, "bf16": 2.0, "q8_0": 1.0625, "q4_0": 0.5625, "q4_1": 0.625, "q5_0": 0.6875, "q5_1": 0.75}

_GGUF_MAGIC = b"GGUF"
# GGUF 값 타입 → struct 포맷(스칼라). 8=string, 9=array는 별도 처리.
_SCALAR = {0: "<B", 1: "<b", 2: "<H", 3: "<h", 4: "<I", 5: "<i", 6: "<f", 7: "<?", 10: "<Q", 11: "<q", 12: "<d"}
_T_STRING, _T_ARRAY = 8, 9
_MAX_STRING = 1 << 20          # 메타데이터 문자열 상한(토크나이저 어휘가 배열로 오지만 개별 문자열은 작다)


@dataclass(frozen=True)
class GgufMeta:
    arch: str
    block_count: int
    head_count: int
    head_count_kv: int
    key_length: int
    value_length: int
    sliding_window: int      # 0 = SWA 아님


_cache: Dict[Tuple[str, int, float], Optional[GgufMeta]] = {}


def reset_cache_for_tests() -> None:
    _cache.clear()


class _Reader:
    def __init__(self, f):
        self.f = f

    def raw(self, n: int) -> bytes:
        b = self.f.read(n)
        if len(b) != n:
            raise EOFError
        return b

    def scalar(self, fmt: str):
        return struct.unpack(fmt, self.raw(struct.calcsize(fmt)))[0]

    def string(self) -> str:
        n = self.scalar("<Q")
        if n > _MAX_STRING:
            raise ValueError("string too long")
        return self.raw(n).decode("utf-8", errors="replace")

    def value(self, vtype: int):
        """스칼라·문자열은 값, 배열은 list(숫자 배열만; 문자열 배열은 건너뛰고 None)."""
        if vtype in _SCALAR:
            return self.scalar(_SCALAR[vtype])
        if vtype == _T_STRING:
            return self.string()
        if vtype == _T_ARRAY:
            et = self.scalar("<I")
            n = self.scalar("<Q")
            if et in _SCALAR:
                fmt = _SCALAR[et]
                size = struct.calcsize(fmt)
                if n > 1 << 24:
                    raise ValueError("array too long")
                data = self.raw(size * n)
                return list(struct.unpack("<" + fmt[1] * n, data))
            if et == _T_STRING:
                for _ in range(n):
                    self.string()
                return None
            raise ValueError(f"unsupported array elem type {et}")
        raise ValueError(f"unsupported value type {vtype}")


def _num(v, default: int = 0) -> int:
    """스칼라면 int, 배열이면 평균(레이어별 값), 없으면 default."""
    if v is None:
        return default
    if isinstance(v, list):
        nums = [x for x in v if isinstance(x, (int, float))]
        return int(round(sum(nums) / len(nums))) if nums else default
    try:
        return int(v)
    except (TypeError, ValueError):
        return default


def _parse_gguf(path: str) -> Optional[GgufMeta]:
    try:
        with open(path, "rb") as f:
            r = _Reader(f)
            if r.raw(4) != _GGUF_MAGIC:
                return None
            version = r.scalar("<I")
            if version not in (2, 3):
                return None
            r.scalar("<Q")                        # tensor_count
            n_kv = r.scalar("<Q")
            if n_kv > 1 << 16:
                return None
            kv: Dict[str, object] = {}
            arch = None
            wanted_suffixes = ("block_count", "attention.head_count", "attention.head_count_kv",
                               "attention.key_length", "attention.value_length", "embedding_length",
                               "attention.sliding_window")
            for _ in range(n_kv):
                key = r.string()
                vtype = r.scalar("<I")
                val = r.value(vtype)
                if key == "general.architecture":
                    arch = str(val)
                elif key.endswith(wanted_suffixes):
                    kv[key] = val
            if not arch:
                return None
            layers = _num(kv.get(f"{arch}.block_count"))
            heads = _num(kv.get(f"{arch}.attention.head_count"))
            if layers <= 0 or heads <= 0:
                return None
            kv_heads = _num(kv.get(f"{arch}.attention.head_count_kv"), heads) or heads
            emb = _num(kv.get(f"{arch}.embedding_length"))
            head_dim = emb // heads if emb else 0
            key_len = _num(kv.get(f"{arch}.attention.key_length"), head_dim) or head_dim
            val_len = _num(kv.get(f"{arch}.attention.value_length"), head_dim) or head_dim
            if key_len <= 0 or val_len <= 0:
                return None
            return GgufMeta(arch=arch, block_count=layers, head_count=heads, head_count_kv=kv_heads,
                            key_length=key_len, value_length=val_len,
                            sliding_window=_num(kv.get(f"{arch}.attention.sliding_window")))
    except (OSError, EOFError, ValueError, struct.error):
        return None


def read_gguf_meta(path: str) -> Optional[GgufMeta]:
    """GGUF 헤더의 KV 메타데이터만 읽는다. 파일 없음·매직 불일치·파싱 실패 → None. (경로, size, mtime) 캐시."""
    try:
        st = os.stat(path)
    except OSError:
        return None
    key = (os.path.abspath(path), st.st_size, st.st_mtime)
    if key in _cache:
        return _cache[key]
    meta = _parse_gguf(path)
    _cache[key] = meta
    return meta


def kv_bytes_per_token(meta: GgufMeta, cache_type: str) -> int:
    per = _KV_BYTES.get(str(cache_type or "f16").lower(), 2.0)
    return int(meta.block_count * meta.head_count_kv * (meta.key_length + meta.value_length) * per)


def kv_total_bytes(meta: GgufMeta, cache_type: str, n_ctx_total: int, swa_full: bool) -> int:
    """총 KV 바이트. SWA 모델(sliding_window>0)은 --swa-full이 아니면 SWA 레이어의 KV가 창 크기로 제한된다 —
    레이어 패턴은 헤더에 없으므로 절반을 SWA 레이어로 가정한다(근사)."""
    per_tok = kv_bytes_per_token(meta, cache_type)
    if meta.sliding_window <= 0 or swa_full:
        return per_tok * n_ctx_total
    full_half = (per_tok * n_ctx_total) // 2
    swa_half = (per_tok * n_ctx_total) // 2
    return full_half + swa_half * min(n_ctx_total, meta.sliding_window) // n_ctx_total


def _file_mb(path: str) -> float:
    try:
        return os.path.getsize(path) / 1024 ** 2 if path else 0.0
    except OSError:
        return 0.0


def estimate_llm_mb(*, model_path: str, mmproj_path: str, mtp_path: str, lora_path: str,
                    n_ctx_total: int, cache_type: str, n_gpu_layers: int, backend: str, swa_full: bool) -> dict:
    """{"weights", "kv"(None=헤더 미상), "overhead", "total", "meta_ok"} (MB)."""
    meta = read_gguf_meta(model_path)
    weights = _file_mb(model_path) + _file_mb(mmproj_path) + _file_mb(mtp_path) + _file_mb(lora_path)
    kv: Optional[float] = None
    if meta is not None:
        kv = kv_total_bytes(meta, cache_type, max(int(n_ctx_total or 0), 0), bool(swa_full)) / 1024 ** 2
    scale = 1.0
    if meta is not None and n_gpu_layers is not None and 0 <= int(n_gpu_layers) < meta.block_count:
        scale = int(n_gpu_layers) / meta.block_count
    weights *= scale
    if kv is not None:
        kv *= scale
    overhead = COMPUTE_OVERHEAD_MB + (CUDA_CONTEXT_MB if str(backend).lower() == "cuda" else 0)
    total = weights + (kv or 0.0) + overhead
    return {"weights": round(weights, 1), "kv": None if kv is None else round(kv, 1),
            "overhead": overhead, "total": round(total, 1), "meta_ok": meta is not None}


def _split_ratios(split: str, n: int) -> List[float]:
    try:
        parts = [max(float(x), 0.0) for x in str(split or "").split(",") if x.strip()]
    except ValueError:
        parts = []
    if len(parts) != n or sum(parts) <= 0:
        return [1.0 / n] * n if n else []
    s = sum(parts)
    return [p / s for p in parts]


def _level(ratio: float) -> str:
    if ratio >= OVER_RATIO:
        return "over"
    if ratio >= WARN_RATIO:
        return "warn"
    return "ok"


def estimate_per_gpu(cfg: dict, gpus: list) -> dict:
    """폼 config(스냅샷과 같은 키) + GPU 목록 → GPU별 예상 사용량. gpu_roles 배정 규칙을 그대로 쓴다.
    자동(-1) 배정은 GPU가 여럿이면 첫 GPU로 가정하고 notes에 적는다."""
    notes: List[str] = []
    api_mode = str(cfg.get("LLM_PROVIDER_MODE", "local")) == "api"
    backend = str(cfg.get("BACKEND", "auto") or "auto").lower()
    gpu_ids = [int(g["gpu_id"]) for g in gpus]

    llm_est: Optional[dict] = None
    if not api_mode:
        model_path = os.path.join(str(cfg.get("LOCATION") or ""), str(cfg.get("LOCATION_MODEL") or ""))
        if not cfg.get("LOCATION") or not cfg.get("LOCATION_MODEL") or not os.path.isfile(model_path):
            notes.append("LLM 모델 미지정 — LLM 탭에서 모델을 고르면 LLM 몫이 계산됩니다")
        else:
            try:
                n_ctx_total = llm_total_context(int(cfg.get("CONTEXT") or 0))
            except (TypeError, ValueError):
                n_ctx_total = 0
            llm_est = estimate_llm_mb(
                model_path=model_path, mmproj_path=str(cfg.get("MMPROJ_PATH") or ""),
                mtp_path=str(cfg.get("MTP_PATH") or "") if cfg.get("MTP_ENABLED") else "",
                lora_path=str(cfg.get("LORA_PATH") or ""), n_ctx_total=n_ctx_total,
                cache_type=str(cfg.get("CACHE_QUANT") or "f16"),
                n_gpu_layers=int(cfg.get("GPU_LAYERS", -1) if cfg.get("GPU_LAYERS") not in (None, "") else -1),
                backend=backend, swa_full=bool(cfg.get("SWA_FULL", False)))
            if not llm_est["meta_ok"]:
                notes.append("GGUF 헤더를 읽지 못해 KV 캐시를 뺀 값입니다")

    requests = gpu_roles.role_requests(
        llm_csv=cfg.get("GPU_INDEX", "0"), tts_mode=cfg.get("TTS_MODE", 0), tts_idx=cfg.get("TTS_GPU_INDEX", -1),
        filter_gpu=cfg.get("FILTER_USE_GPU", False), filter_idx=cfg.get("FILTER_GPU_INDEX", -1),
        asr_on=cfg.get("ASR_ENABLED", False), asr_idx=cfg.get("ASR_GPU_INDEX", -1),
        provider_mode="api" if api_mode else "local")
    by_gpu, auto = gpu_roles.assign_roles(requests, gpu_ids)
    if auto and gpu_ids:
        for role in auto:
            by_gpu[gpu_ids[0]].append(role)
        notes.append("자동 배정 항목(" + "·".join(auto) + ")은 첫 GPU에 올라간다고 가정했습니다")

    llm_gpus = [g for g in gpu_ids if gpu_roles.ROLE_LLM in by_gpu.get(g, [])]
    ratios = dict(zip(llm_gpus, _split_ratios(cfg.get("GPU_SPLIT", ""), len(llm_gpus))))
    asr_mb = ASR_MB.get(str(cfg.get("ASR_MODEL") or "0.6b"), ASR_MB["0.6b"]) + (CUDA_CONTEXT_MB if backend == "cuda" else 0)

    rows = []
    for g in gpus:
        gid = int(g["gpu_id"])
        roles = by_gpu.get(gid, [])
        items = {
            "llm": round(llm_est["total"] * ratios[gid], 1) if (llm_est and gid in ratios) else None,
            "tts": TTS_GPU_MB if gpu_roles.ROLE_TTS in roles else None,
            "emotion": EMOTION_GPU_MB if gpu_roles.ROLE_EMOTION in roles else None,
            "asr": asr_mb if gpu_roles.ROLE_ASR in roles else None,
        }
        total = round(sum(v for v in items.values() if v), 1)
        cap = int(g.get("gpu_total") or 0)
        ratio = round(total / cap, 3) if cap > 0 else 0.0
        rows.append({"gpu_id": gid, "gpu_name": str(g.get("gpu_name") or ""), "capacity_mb": cap,
                     "items": items, "total_mb": total, "ratio": ratio, "level": _level(ratio) if cap > 0 else "ok"})
    return {"gpus": rows, "llm": llm_est, "notes": notes}
```

- [ ] **Step 4: 테스트 통과 확인** — `venv\Scripts\python.exe -m pytest tests/hardware/test_vram_estimate.py -q` → 전부 PASS. `tests/hardware/__init__.py`가 없으면 빈 파일 추가.

- [ ] **Step 5: 커밋** — `feat(hardware): 예상 VRAM 계산 모듈(GGUF 헤더 KV 공식·가중치·고정비·보조 모델 실측 상수·gpu_roles 배정별 합산)`

---

### Task 2: `POST /api/llm/vram-estimate` 라우트

**Files:**
- Create: `Core/manager/routes/vram.py`
- Modify: `Core/manager/routes/__init__.py`
- Test: `tests/manager/test_routes_vram.py`

배경: 라우터 모듈은 `build_router(ctx: ManagerContext) -> APIRouter` 를 제공하고 `routes/__init__.py`의 `ALL_BUILDERS` 튜플에 추가한다. 테스트는 `tests/manager/test_routes_usage.py`가 관리 앱 TestClient를 만드는 방식(픽스처)을 그대로 따른다(파일 첫 40줄을 읽고 같은 헬퍼를 쓴다). GPU 목록은 `Core.hardware.gpu_info.get_all_vram_info()`.

- [ ] **Step 1: 실패하는 테스트** — `tests/manager/test_routes_vram.py`

```python
# tests/manager/test_routes_usage.py의 client 픽스처/헬퍼를 그대로 재사용한다(import 또는 복사).
import pytest
from Core.manager.routes import vram as vram_routes


def test_vram_estimate_returns_per_gpu_shape(client, monkeypatch, tmp_path):
    from tests.hardware.test_vram_estimate import write_gguf, _meta
    write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=1024)
    monkeypatch.setattr(vram_routes, "_gpu_list", lambda: [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 12000}])
    body = {"LLM_PROVIDER_MODE": "local", "LOCATION": str(tmp_path), "LOCATION_MODEL": "m.gguf", "CONTEXT": 2048,
            "GPU_INDEX": "0", "TTS_MODE": 1, "TTS_GPU_INDEX": 0}
    r = client.post("/api/llm/vram-estimate", json=body)
    assert r.status_code == 200
    data = r.json()
    assert data["gpus"][0]["gpu_id"] == 0 and data["gpus"][0]["items"]["tts"] == 1950
    assert data["llm"]["kv"] is not None and data["gpus"][0]["level"] in ("ok", "warn", "over")
    assert isinstance(data["notes"], list)


def test_vram_estimate_api_mode_has_no_llm(client, monkeypatch):
    monkeypatch.setattr(vram_routes, "_gpu_list", lambda: [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 12000}])
    r = client.post("/api/llm/vram-estimate", json={"LLM_PROVIDER_MODE": "api", "TTS_MODE": 2})
    assert r.status_code == 200 and r.json()["llm"] is None and r.json()["gpus"][0]["total_mb"] == 0


def test_vram_estimate_never_500(client, monkeypatch):
    def boom():
        raise RuntimeError("vulkan down")
    monkeypatch.setattr(vram_routes, "_gpu_list", boom)
    r = client.post("/api/llm/vram-estimate", json={})
    assert r.status_code == 200
    assert r.json()["gpus"] == [] and r.json()["llm"] is None and any("추정 실패" in n for n in r.json()["notes"])


def test_vram_estimate_rejects_non_object_body(client):
    assert client.post("/api/llm/vram-estimate", json=[1, 2]).status_code == 400
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/manager/test_routes_vram.py -q` → ImportError.

- [ ] **Step 3: 구현** — `Core/manager/routes/vram.py`

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/vram.py
# POST /api/llm/vram-estimate — 폼 config(collectConfig() 결과)를 받아 GPU별 예상 VRAM을 돌려준다(스펙 4차 §3-3).
# 파일 stat·GGUF 헤더 읽기라 스레드로 뺀다. 실패해도 500 대신 notes에 사유를 실어 UI가 줄을 지우게 한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException, Request

from Core.hardware import vram_estimate
from Core.manager.context import ManagerContext


def _gpu_list() -> list:
    from Core.hardware import gpu_info          # 지연 import — 테스트가 바꿔 끼운다
    return gpu_info.get_all_vram_info()


def _compute(cfg: dict) -> dict:
    return vram_estimate.estimate_per_gpu(cfg, _gpu_list())


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.post("/api/llm/vram-estimate")
    async def vram_estimate_route(request: Request):
        try:
            body = await request.json()
        except Exception:      # noqa: BLE001
            body = None
        if not isinstance(body, dict):
            raise HTTPException(400, "본문은 설정 객체여야 합니다")
        try:
            return await asyncio.to_thread(_compute, body)
        except Exception as e:      # noqa: BLE001 — 추정은 곁가지, 실패로 UI를 깨지 않는다
            return {"gpus": [], "llm": None, "notes": [f"추정 실패: {type(e).__name__}: {e}"]}

    return router
```

`routes/__init__.py`: import 목록과 `ALL_BUILDERS`에 `vram`·`vram.build_router` 추가, 머리 주석의 모듈 목록에 `vram` 추가.

- [ ] **Step 4: 통과 확인** — `venv\Scripts\python.exe -m pytest tests/manager/test_routes_vram.py tests/manager -q`.

- [ ] **Step 5: 커밋** — `feat(manager): POST /api/llm/vram-estimate(폼 config → GPU별 예상 VRAM, 실패 시 notes)`

---

### Task 3: UI — LLM 탭 GPU 카드 예상 VRAM 줄

**Files:**
- Modify: `Ui/web/js/tabs/llm/gpu.js`, `Ui/web/js/tabs/llm.js`, `Ui/web/js/main.js`, `Ui/web/css/style.css`, `tests/test_web_ui_static.py`

배경: `gpu.js`의 `gpuSlotsHtml()`이 슬롯 5개를 `<div class="row">…</div>`로 그린다(id `llm-gpu-label-{i}`·`llm-gpu-chk-{i}`·`llm-gpu-ratio-{i}`·`llm-gpu-pct-{i}`), `gpuList[i]`가 슬롯 i의 GPU 정보(`gpu_id`). `llm.js`는 `init(state)`에서 카드들을 innerHTML로 만들고 `gpu.renderGpuSlots()`, `on("gpu", gpu.onGpuTick)`. `main.js`는 `collectAll()`(모든 탭 `collectConfig()` 합침)을 갖고 `dirty.install(collectAll)`을 부른다; 탭 전환 시 `oma:tab-shown` 이벤트(`detail.tab`). `api.post(path, body)`는 `../api.js`. 3차 사용량 카드의 `usageSeq` 응답 순번 패턴을 그대로 쓴다. 탭 모듈은 main.js를 import하지 않는다(순환 금지) — main.js가 `llm.setConfigCollector(collectAll)`로 주입한다.

- [ ] **Step 1: 정적 계약 테스트** — `tests/test_web_ui_static.py` 끝에 추가

```python
def test_phase4_vram_estimate_ui_contracts():
    """4차 §3-4: LLM 탭 GPU 카드 예상 VRAM — 슬롯별 줄·디바운스 조회·순번 가드·경고 클래스·근사치 안내."""
    gpu = _read("tabs/llm/gpu.js")
    assert 'id="llm-gpu-est-${i}"' in gpu and "export function renderEstimate" in gpu
    assert "gpu-est-warn" in gpu and "gpu-est-over" in gpu and "KV 미상" in gpu
    llm = _read("tabs/llm.js")
    assert "/api/llm/vram-estimate" in llm and "export function setConfigCollector" in llm
    assert "estimateSeq" in llm and "ESTIMATE_DEBOUNCE_MS = 500" in llm
    assert '"oma:tab-shown"' in llm and '"oma:apply-low-vram-preset"' in llm
    assert "가중치+KV 캐시 기준 근사치입니다" in llm
    main = _read("main.js")
    assert "llm.setConfigCollector(collectAll)" in main
    css = _read_css("style.css")
    assert ".gpu-est-warn" in css and ".gpu-est-over" in css
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/test_web_ui_static.py -q -k phase4_vram`.

- [ ] **Step 3: gpu.js** — `gpuSlotsHtml()`의 각 슬롯 `</div>` 직전(같은 row 안이 아니라 row 뒤)에 `<div id="llm-gpu-est-${i}" class="muted gpu-est"></div>`를 추가하고, 렌더 함수를 export:

```js
// 예상 VRAM 줄(스펙 4차 §3-4) — llm.js가 /api/llm/vram-estimate 응답을 넘긴다. 슬롯 i ↔ gpuList[i].gpu_id.
const EST_LABELS = { llm: "LLM", tts: "TTS", emotion: "감정", asr: "ASR" };
function gb(mb) { return (mb / 1024).toFixed(1); }

export function renderEstimate(data) {
  const rows = (data && data.gpus) || [];
  for (let i = 0; i < GPU_SLOTS; i++) {
    const el = document.getElementById(`llm-gpu-est-${i}`);
    if (!el) continue;
    const info = gpuList[i];
    const row = info ? rows.find((r) => r.gpu_id === info.gpu_id) : null;
    el.className = "muted gpu-est";
    if (!row) { el.textContent = ""; continue; }
    const parts = [];
    for (const key of ["llm", "tts", "emotion", "asr"]) {
      const v = row.items[key];
      if (v === null || v === undefined) continue;
      const kvUnknown = key === "llm" && data.llm && data.llm.kv === null;
      parts.push(`${EST_LABELS[key]} ${gb(v)}${kvUnknown ? "(KV 미상)" : ""}`);
    }
    let text = `예상 ${gb(row.total_mb)} / ${gb(row.capacity_mb)}GB`;
    if (parts.length) text += ` (${parts.join(" · ")})`;
    if (row.level === "over") { el.classList.add("gpu-est-over"); text += " ⚠ 기동 실패 가능성 높음"; }
    else if (row.level === "warn") { el.classList.add("gpu-est-warn"); text += " ⚠ 부족 예상"; }
    el.textContent = text;
  }
}
```

- [ ] **Step 4: llm.js** — 모듈 상단에

```js
// 예상 VRAM(스펙 4차 §3-4) — main.js가 주입한 전체 폼 수집 함수로 /api/llm/vram-estimate를 0.5초 디바운스 조회.
const ESTIMATE_DEBOUNCE_MS = 500;
let collectAllConfig = null;
let estimateTimer = null;
let estimateSeq = 0;
export function setConfigCollector(fn) { collectAllConfig = fn; scheduleEstimate(); }

function scheduleEstimate() {
  if (!collectAllConfig) return;
  clearTimeout(estimateTimer);
  estimateTimer = setTimeout(refreshEstimate, ESTIMATE_DEBOUNCE_MS);
}

async function refreshEstimate() {
  if (!collectAllConfig) return;
  const seq = ++estimateSeq;
  let data;
  try { data = await api.post("/api/llm/vram-estimate", collectAllConfig()); }
  catch (e) { if (seq === estimateSeq) gpu.renderEstimate(null); return; }
  if (seq !== estimateSeq) return;
  gpu.renderEstimate(data);
  const note = document.getElementById("llm-gpu-est-notes");
  if (note) note.textContent = (data.notes || []).join(" · ");
}
```

`init(state)`: GPU 슬롯 카드(`#llm-gpu-slots`) 아래에 `<div id="llm-gpu-est-notes" class="muted"></div><div class="muted">가중치+KV 캐시 기준 근사치입니다. 드라이버·다른 프로그램 사용분은 포함되지 않습니다.</div>` 추가. 배선: `document.getElementById("tab-llm").addEventListener("input", scheduleEstimate)`·`"change"` 동일; `window.addEventListener("oma:tab-shown", (e) => { if (e.detail && e.detail.tab === "llm") scheduleEstimate(); })`; `window.addEventListener("oma:apply-low-vram-preset", (e) => { if (!e.detail || !e.detail.dryRun) scheduleEstimate(); })`; `on("gpu", …)` 핸들러에서 GPU 목록 서명이 바뀔 때(기존 `onGpuTick` 뒤) `scheduleEstimate()` — gpu.js가 목록 변경을 알리는 콜백이 없으면 `gpu.onSelectionChanged`와 같은 패턴으로 `gpu.onListChanged(fn)`을 추가한다. `applyConfig(data)` 끝에서도 `scheduleEstimate()`(스냅샷 로드 뒤 1회).

`main.js`: `dirty.install(collectAll)` 바로 뒤에 `llm.setConfigCollector(collectAll);`.

`style.css` 끝: `.gpu-est { font-size: 12px; margin: -2px 0 6px 34px; } .gpu-est-warn { color: #e0a030; } .gpu-est-over { color: #e05050; font-weight: 600; }`(색은 파일의 기존 경고색 변수가 있으면 그것을 쓴다).

- [ ] **Step 5: 확인** — `venv\Scripts\python.exe -m pytest tests/test_web_ui_static.py -q` 전부 PASS(괄호 균형·상대 import 테스트 포함). 헤드리스: 스크래치 `e2e_usage.py`를 복사해 `e2e_vram.py`로: tmp에 합성 GGUF(Task 1 `write_gguf`, pad 10MB)를 두고 serverSettings에 `llm_location/llm_model_file` 시드, `gpu_info.get_all_vram_info`를 `[{"gpu_id":0,"gpu_name":"Fake","gpu_total":4000, ...}]`(기존 필드 포함)로 스텁 → 페이지 로드 후 `#llm-gpu-est-0` 텍스트가 "예상 "으로 시작, 컨텍스트 입력을 크게 바꾸면 1초 내 텍스트 변경·`gpu-est-over` 클래스, API 모드 전환 시 "LLM"이 사라짐. 결과 N/N 보고.

- [ ] **Step 6: 커밋** — `feat(ui): LLM 탭 GPU 카드 예상 VRAM 줄(슬롯별 합계·항목·90%/100% 경고, 0.5초 디바운스 조회·순번 가드)`

---

### Task 4: 저사양 프리셋 버튼

**Files:**
- Modify: `Ui/web/js/tabs/monitoring.js`, `Ui/web/js/tabs/ttsfilter.js`, `Ui/web/js/tabs/asr.js`, `tests/test_web_ui_static.py`

배경: monitoring.js `init` 템플릿의 `<div class="seg" id="mon-mode">…</div>` 뒤에 버튼. `appendLog({ channel: "system", css: "log-info", message })`로 System 로그. ttsfilter.js에 `setTtsMode(mode)`·`currentTtsMode()`·`setRadio(name, bool)`·`getRadio(name)`(감정 GPU 라디오 이름 `tf-filter-use`), asr.js에 `setRadio`·`getRadio`(라디오 이름 `asr-enable`). 두 탭 모두 `init` 안에서 `window.addEventListener("oma:provider-mode-view", …)`를 이미 쓴다 — 같은 자리에 구독을 추가.

- [ ] **Step 1: 정적 계약 테스트** — `tests/test_web_ui_static.py` 끝에 추가

```python
def test_phase4_low_vram_preset_contracts():
    """4차 §2: 저사양 버튼 — dryRun 선검사 → 확인창 → 세 탭 폼 변경(서버 호출 없음)."""
    mon = _read("tabs/monitoring.js")
    assert 'id="mon-low-vram"' in mon and '"oma:apply-low-vram-preset"' in mon
    assert "dryRun: true" in mon and "dryRun: false" in mon and "이미 저사양 설정입니다" in mon
    assert "TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다" in mon
    assert "api." not in mon.split("mon-low-vram")[1].split("addEventListener")[1][:600], "버튼 핸들러는 서버를 부르지 않는다"
    tf = _read("tabs/ttsfilter.js")
    assert '"oma:apply-low-vram-preset"' in tf and "setTtsMode(2)" in tf and 'setRadio("tf-filter-use", false)' in tf
    assert "e.detail.changed" in tf
    asr = _read("tabs/asr.js")
    assert '"oma:apply-low-vram-preset"' in asr and 'setRadio("asr-enable", false)' in asr and "e.detail.changed" in asr
```

- [ ] **Step 2: 실패 확인** — `-k low_vram`.

- [ ] **Step 3: monitoring.js** — 템플릿에 `<button id="mon-low-vram" title="TTS를 CPU로, 감정분석을 CPU로, 음성인식을 끕니다. 설정 적용을 눌러야 반영됩니다.">저사양</button>`(`#mon-mode` 세그먼트 바로 뒤). init에:

```js
  // 저사양 프리셋(스펙 4차 §2) — 보조 모델만 CPU/끄기로. 폼만 바꾸고 저장·재시작은 기존 "설정 적용"에 맡긴다.
  // 탭끼리는 import하지 않으므로 window 이벤트로 넘기고, 동기 디스패치라 detail.changed를 핸들러가 채운다.
  document.getElementById("mon-low-vram").addEventListener("click", () => {
    const probe = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: true, changed: 0 } });
    window.dispatchEvent(probe);
    if (probe.detail.changed === 0) {
      appendLog({ channel: "system", css: "log-info", message: "이미 저사양 설정입니다 (TTS CPU · 감정분석 CPU · 음성인식 끄기)" });
      return;
    }
    if (!window.confirm("TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다. 설정 적용을 누르면 반영됩니다. 계속할까요?")) return;
    window.dispatchEvent(new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0 } }));
    appendLog({ channel: "system", css: "log-info", message: "저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다" });
  });
```

- [ ] **Step 4: ttsfilter.js / asr.js** — init의 `oma:provider-mode-view` 구독 옆에:

```js
  // 저사양 프리셋(스펙 4차 §2): dryRun이면 바뀔 항목만 센다, 아니면 실제로 바꾼다.
  window.addEventListener("oma:apply-low-vram-preset", (e) => {
    const d = e.detail || {};
    if (currentTtsMode() !== 2) { d.changed = (d.changed || 0) + 1; if (!d.dryRun) setTtsMode(2); }
    if (getRadio("tf-filter-use")) { d.changed = (d.changed || 0) + 1; if (!d.dryRun) setRadio("tf-filter-use", false); }
  });
```
asr.js는 `if (getRadio("asr-enable")) { d.changed = (d.changed || 0) + 1; if (!d.dryRun) setRadio("asr-enable", false); }` 한 항목. 실제 변경 뒤 dirty 폴링이 1초 안에 잡는다(추가 코드 없음). ttsfilter.js의 `setTtsMode`가 GPU 인덱스 드롭다운 활성화 등 부수 처리를 별도 함수에서 하고 있으면(예: `updateTtsGpuControls()`), 그 함수도 같이 부른다.

- [ ] **Step 5: 확인** — 정적 테스트 PASS. 헤드리스: `e2e_usage.py` 기반 `e2e_lowvram.py`: 시드 DB를 TTS GPU(1)·감정 GPU·ASR 켜기로 → 클릭 → confirm 다이얼로그 수락(기존 하네스의 dialog 처리) → `tf-mode` 값 "2"·`tf-filter-use` no·`asr-enable` no → 1.5초 내 apply 버튼 dirty → 적용 클릭·재시작 확인 수락 → `/api/config`에 `TTS_MODE=2`·`FILTER_USE_GPU=false`·`ASR_ENABLED=false` → 다시 클릭 시 다이얼로그 없이 System 로그에 "이미 저사양 설정입니다". N/N 보고.

- [ ] **Step 6: 커밋** — `feat(ui): 모니터링 탭 저사양 프리셋 버튼(TTS CPU·감정 CPU·ASR 끄기, dryRun 선검사·확인창·폼만 변경)`

---

### Task 5: `Core/ai/providers/oneshot.py` — 1회성 completion

**Files:**
- Create: `Core/ai/providers/oneshot.py`
- Modify: `Core/ai/providers/base.py`(`PURPOSE_CONCEPT`), `Core/ai/providers/openai_compat.py`(`API_MAX_TOKENS`)
- Test: `tests/ai/test_oneshot.py`, `tests/ai/test_anthropic_native.py::test_manager_import_does_not_load_sdk`(문자열 1개 추가). 참고: `Capabilities`는 frozen dataclass라 인스턴스 교체는 `dataclasses.replace(p.capabilities, own_transport=True)`; openai_compat의 `headers()`는 `self._key()`(secrets.get_api_key)를 매번 부른다.

배경: `LlmProvider` 계약 — `chat_url()`, `headers()`, `requires_key()`, `model_name()`, `transform_payload(payload, purpose) -> dict`(openai_compat는 `_purpose`를 넣고 `max_tokens`를 `API_MAX_TOKENS[purpose]`로 자른다 — purpose가 표에 없으면 CHAT 상한 1024), `retry_payload(err: Exception, payload) -> Optional[dict]`(400 `requests.HTTPError`만 봄; `LLMSwitchTransport`를 던져 own_transport 전환을 알릴 수 있음), `capabilities.own_transport`, `complete(payload, purpose, cancel=None) -> {"choices":[{"message":{"content"}}]}`. `registry.active()`가 설정 기반 인스턴스(캐시). `LLMUnauthorized(RuntimeError)`. llm_handler의 비스트리밍 재시도 루프(`_PROVIDER_RETRY_MAX=3`, LLMSwitchTransport 시 원 페이로드로 되돌려 own_transport로)를 그대로 옮기되 llm_handler를 import하지 않는다. `_strip_reasoning_tags`는 llm_handler 것이라 쓰지 않는다 — `<think>…</think>` 제거는 `re.sub(r"<think>.*?</think>\s*", "", text, flags=re.S)` 한 줄로.

- [ ] **Step 1: 실패하는 테스트** — `tests/ai/test_oneshot.py`

```python
import dataclasses

import pytest
import requests

import Core.runtime.server_config as sc
from Core.ai.providers import base, oneshot, registry


@pytest.fixture
def api_mode(monkeypatch):
    snap = sc.snapshot()
    sc._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x", "API_CONTEXT_TOKENS": 32000})
    registry.reset()
    monkeypatch.setattr("Core.runtime.secrets.get_api_key", lambda preset: "sk-test")
    yield
    sc._apply(snap)
    registry.reset()


class _Resp:
    def __init__(self, status, body):
        self.status_code = status
        self._body = body
        self.text = str(body)

    def json(self):
        return self._body

    def raise_for_status(self):
        if self.status_code >= 400:
            err = requests.HTTPError(f"HTTP {self.status_code}")
            err.response = self
            raise err

    def close(self):
        pass


def _ok(text="컨셉 본문"):
    return _Resp(200, {"choices": [{"message": {"role": "assistant", "content": text}, "finish_reason": "stop"}]})


def test_complete_once_http_path_sends_transformed_payload(api_mode, monkeypatch):
    sent = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: sent.append((url, kw)) or _ok())
    out = oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=1024, timeout=30)
    assert out == "컨셉 본문"
    url, kw = sent[0]
    assert url.endswith("/chat/completions") and kw["headers"]["Authorization"] == "Bearer sk-test"
    body = kw["json"]
    assert body["model"] == "gpt-x" and body["stream"] is False and "_purpose" not in body
    assert body["max_tokens"] <= 1024 and kw["timeout"] == 30


def test_complete_once_retries_with_retry_payload_up_to_three(api_mode, monkeypatch):
    p = registry.active()
    calls = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: calls.append(kw["json"]) or (_Resp(400, {"error": {"message": "x"}}) if len(calls) < 3 else _ok("ok")))
    monkeypatch.setattr(type(p), "retry_payload", lambda self, err, payload: {**payload, "retried": len(calls)})
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "ok"
    assert len(calls) == 3 and calls[2]["retried"] == 2


def test_complete_once_gives_up_after_retry_max(api_mode, monkeypatch):
    p = registry.active()
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _Resp(400, {"error": {"message": "x"}}))
    monkeypatch.setattr(type(p), "retry_payload", lambda self, err, payload: dict(payload))
    with pytest.raises(RuntimeError, match="재시도"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)


def test_complete_once_no_retry_when_provider_returns_none(api_mode, monkeypatch):
    calls = []
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: calls.append(1) or _Resp(400, {"error": {"message": "context too long"}}))
    with pytest.raises(RuntimeError, match="HTTP 400"):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)
    assert len(calls) == 1


def test_complete_once_unauthorized(api_mode, monkeypatch):
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _Resp(401, {"error": "bad key"}))
    with pytest.raises(base.LLMUnauthorized):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)


def test_complete_once_missing_key_raises_before_http(api_mode, monkeypatch):
    monkeypatch.setattr("Core.runtime.secrets.get_api_key", lambda preset: None)
    registry.reset()
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: pytest.fail("HTTP가 나가면 안 된다"))
    with pytest.raises(base.LLMUnauthorized):
        oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5)


def test_complete_once_own_transport_uses_complete(api_mode, monkeypatch):
    p = registry.active()
    seen = {}

    def fake_complete(self, payload, purpose, cancel=None):
        seen["purpose"] = purpose; seen["payload"] = payload
        return {"choices": [{"message": {"content": "<think>x</think>본문"}}]}
    monkeypatch.setattr(type(p), "complete", fake_complete)
    monkeypatch.setattr(p, "capabilities", dataclasses.replace(p.capabilities, own_transport=True))
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: pytest.fail("own_transport면 HTTP 없음"))
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "본문"
    assert seen["purpose"] == base.PURPOSE_CONCEPT and "_purpose" not in seen["payload"]


def test_complete_once_switch_transport_falls_back_to_complete(api_mode, monkeypatch):
    p = registry.active()
    monkeypatch.setattr(oneshot.requests, "post", lambda url, **kw: _Resp(400, {"error": {"message": "use /v1/responses"}}))

    def switch(self, err, payload):
        self.capabilities = dataclasses.replace(self.capabilities, own_transport=True)
        raise base.LLMSwitchTransport()
    monkeypatch.setattr(type(p), "retry_payload", switch)
    monkeypatch.setattr(type(p), "complete", lambda self, payload, purpose, cancel=None: {"choices": [{"message": {"content": "via responses"}}]})
    assert oneshot.complete_once([{"role": "user", "content": "hi"}], max_tokens=64, timeout=5) == "via responses"


def test_purpose_concept_registered():
    from Core.ai.providers.openai_compat import API_MAX_TOKENS
    assert base.PURPOSE_CONCEPT == "concept" and API_MAX_TOKENS[base.PURPOSE_CONCEPT] == 1024


def test_oneshot_does_not_import_llm_handler():
    import subprocess, sys
    code = ("import sys; from Core.ai.providers import oneshot; "
            "assert 'Core.ai.llm_handler' not in sys.modules; print('ok')")
    out = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, cwd=".")
    assert out.returncode == 0 and "ok" in out.stdout, out.stderr[-500:]
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/ai/test_oneshot.py -q`.

- [ ] **Step 3: 구현**
  - `base.py`: `PURPOSE_MEMORY` 아래 `PURPOSE_CONCEPT = "concept"`.
  - `openai_compat.py`: `API_MAX_TOKENS`에 `PURPOSE_CONCEPT: 1024`(import 추가).
  - `Core/ai/providers/oneshot.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/oneshot.py
# 활성 프로바이더로 비스트리밍 completion 1회(스펙 4차 §4-1). 관리 서버(컨셉 자동 생성)가 쓴다 —
# Core.ai.llm_handler(무거운 의존)를 절대 import하지 않는다. 취소·스트리밍·원장 기록 없음(사용자가 버튼을 눌러
# 기다리는 1회 호출). 400이면 프로바이더의 retry_payload 사다리를 최대 RETRY_MAX회 잇고, LLMSwitchTransport면
# 원 페이로드로 own_transport(complete)로 넘어간다 — llm_handler의 비스트리밍 루프와 같은 규칙.
# ──────────────────────────────────────────────────────────────────────────────
import re
from typing import List

import requests

from Core.ai.providers import registry
from Core.ai.providers.base import LLMSwitchTransport, LLMUnauthorized, PURPOSE_CONCEPT

RETRY_MAX = 3
_THINK_RE = re.compile(r"<think>.*?</think>\s*", re.S)


def _content(data: dict) -> str:
    try:
        text = (data["choices"][0]["message"].get("content") or "")
    except (KeyError, IndexError, TypeError, AttributeError):
        text = ""
    return _THINK_RE.sub("", str(text)).strip()


def _post(p, payload: dict, timeout) -> dict:
    body = {k: v for k, v in payload.items() if k != "_purpose"}
    resp = requests.post(p.chat_url(), json=body, headers=p.headers(), timeout=timeout)
    code = getattr(resp, "status_code", 200)
    if code in (401, 403):
        raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — LLM 탭에서 API 키를 확인하세요")
    resp.raise_for_status()
    return resp.json()


def complete_once(messages: List[dict], *, max_tokens: int, purpose: str = PURPOSE_CONCEPT, timeout=60) -> str:
    """활성 프로바이더로 messages를 1회 보내고 assistant 본문(추론 태그 제거)을 돌려준다.
    키 없음·401/403 → LLMUnauthorized. 그 외 HTTP 오류는 requests.HTTPError → RuntimeError("HTTP nnn …")."""
    p = registry.active()
    if p.requires_key() and not p.headers().get("Authorization") and not p.headers().get("x-api-key"):
        raise LLMUnauthorized("API 키 미설정 — LLM 탭에서 입력하세요")
    base_payload = p.transform_payload(
        {"model": p.model_name(), "messages": messages, "max_tokens": int(max_tokens), "stream": False}, purpose)
    attempt = base_payload
    for _ in range(RETRY_MAX + 1):
        if p.capabilities.own_transport:
            body = {k: v for k, v in attempt.items() if k != "_purpose"}
            return _content(p.complete(body, purpose, None))
        try:
            return _content(_post(p, attempt, timeout))
        except requests.HTTPError as e:
            try:
                retry = p.retry_payload(e, attempt)
            except LLMSwitchTransport:
                attempt = base_payload           # 재시도 수정 전 페이로드로 own_transport(complete)에서 다시
                continue
            if retry is None:
                code = getattr(getattr(e, "response", None), "status_code", "?")
                text = str(getattr(getattr(e, "response", None), "text", ""))[:200]
                raise RuntimeError(f"HTTP {code} — {text}") from e
            attempt = retry
    raise RuntimeError(f"LLM 요청이 {RETRY_MAX}회 재시도 뒤에도 거부됐습니다")
```

  - `tests/ai/test_anthropic_native.py::test_manager_import_does_not_load_sdk`의 코드 문자열에 `"from Core.ai.providers import oneshot; "`를 `Core.manager.app` import 뒤에 추가(oneshot을 관리 경로에 넣어도 SDK·llm_handler가 안 올라옴을 고정).

- [ ] **Step 4: 통과 확인** — `venv\Scripts\python.exe -m pytest tests/ai/test_oneshot.py tests/ai/test_anthropic_native.py tests/ai/test_openai_compat.py -q`(openai_compat 테스트 파일명은 `ls tests/ai`로 확인).

- [ ] **Step 5: 커밋** — `feat(providers): 1회성 completion 헬퍼 oneshot.complete_once(활성 프로바이더·retry_payload 사다리·own_transport 전환·llm_handler 미의존) + PURPOSE_CONCEPT`

---

### Task 6: 컨셉 자동 생성 API 모드 분기·라우트·UI

**Files:**
- Modify: `Core/manager/concept_gen.py`, `Core/manager/routes/character.py`, `Ui/web/js/tabs/character.js`
- Test: `tests/manager/test_concept_gen.py`(추가 4건), `tests/manager/test_routes_character.py`(신규 1건 — 기존 캐릭터 라우트 테스트 파일 없음; usage 테스트의 client 픽스처 재사용), `tests/test_web_ui_static.py`

배경: `concept_gen.generate(fields, supervisor, bus)`는 서버 alive 검사 → `_lock.locked()` → 모델 경로 검사 → `build_messages` → `_run_generation(messages, bus)`. `_publish(bus, stage, detail)`, 예외 `ConceptGenError`/`ConceptGenBusy`. 테스트 헬퍼 `_Sup(alive)`·`_Bus`. `routes/character.py`가 API 모드면 409를 던진다(`"컨셉 자동 생성은 로컬 모드에서만 지원합니다"`). `character.js`는 `apiMode`로 버튼을 비활성하고 `API_ONLY_NOTE`를 status에 쓴다.

- [ ] **Step 1: 실패하는 테스트** — `tests/manager/test_concept_gen.py` 끝에 추가

```python
@pytest.fixture
def api_mode_cfg(monkeypatch):
    import Core.runtime.server_config as sc
    snap = sc.snapshot()
    sc._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x"})
    yield sc
    sc._apply(snap)


def test_generate_api_mode_runs_while_server_alive_without_llama(api_mode_cfg, monkeypatch):
    from Core.ai.providers import oneshot
    monkeypatch.setattr(concept_gen, "_spawn_llama", lambda *a, **k: pytest.fail("API 모드는 llama-server를 띄우지 않는다"))
    seen = {}

    def fake_once(messages, *, max_tokens, purpose="concept", timeout=60):
        seen["messages"] = messages; seen["max_tokens"] = max_tokens
        return "생성된 컨셉"
    monkeypatch.setattr(oneshot, "complete_once", fake_once)
    bus = _Bus()
    out = asyncio.run(concept_gen.generate({"character_name": "루시아"}, _Sup(alive=True), bus))
    assert out == {"concept": "생성된 컨셉"} and seen["max_tokens"] == concept_gen.GEN_MAX_TOKENS
    assert seen["messages"][0]["role"] == "system"
    stages = [p["stage"] for t, p in bus.events if t == "concept_gen"]
    assert stages[0] == "api" and stages[-1] == "done"


def test_generate_api_mode_error_mapping(api_mode_cfg, monkeypatch):
    from Core.ai.providers import base, oneshot
    monkeypatch.setattr(oneshot, "complete_once", lambda *a, **k: (_ for _ in ()).throw(base.LLMUnauthorized("x")))
    with pytest.raises(concept_gen.ConceptGenError, match="API 키"):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))
    monkeypatch.setattr(oneshot, "complete_once", lambda *a, **k: "")
    with pytest.raises(concept_gen.ConceptGenError, match="비었"):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))
    monkeypatch.setattr(oneshot, "complete_once", lambda *a, **k: (_ for _ in ()).throw(RuntimeError("HTTP 500 — boom")))
    with pytest.raises(concept_gen.ConceptGenError, match="API 호출 실패"):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))


def test_generate_api_mode_requires_model_id(api_mode_cfg, monkeypatch):
    api_mode_cfg._apply({**api_mode_cfg.snapshot(), "API_MODEL": ""})
    with pytest.raises(concept_gen.ConceptGenError, match="모델 ID"):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))


def test_generate_api_mode_publishes_error_stage_on_failure(api_mode_cfg, monkeypatch):
    from Core.ai.providers import oneshot
    monkeypatch.setattr(oneshot, "complete_once", lambda *a, **k: (_ for _ in ()).throw(RuntimeError("x")))
    bus = _Bus()
    with pytest.raises(concept_gen.ConceptGenError):
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), bus))
    assert [p["stage"] for t, p in bus.events if t == "concept_gen"][-1] == "error"
```

라우트 테스트 — `tests/manager/test_routes_character.py` 신규(경로 `POST /api/character/generate`):

```python
def test_concept_route_allows_api_mode(client, monkeypatch):
    import Core.runtime.server_config as sc
    from Core.manager import concept_gen
    snap = sc.snapshot(); sc._apply({**snap, "LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "m"})
    try:
        async def fake_generate(fields, supervisor, bus): return {"concept": "ok"}
        monkeypatch.setattr(concept_gen, "generate", fake_generate)
        r = client.post("/api/character/generate", json={})
        assert r.status_code == 200 and r.json()["concept"] == "ok"
    finally:
        sc._apply(snap)
```

정적 계약(`tests/test_web_ui_static.py`):

```python
def test_phase4_concept_api_mode_ui_contract():
    ch = _read("tabs/character.js")
    assert "컨셉 자동 생성은 로컬 모드에서만 지원합니다" not in ch
    assert "API 모드: 외부 서비스로 생성합니다(토큰 과금)" in ch
    assert "btn.disabled = serverRunning" in ch or "btn.disabled = (!apiMode && serverRunning)" in ch
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/manager/test_concept_gen.py -q`.

- [ ] **Step 3: concept_gen.py**

```python
async def generate(fields: dict, supervisor, bus) -> dict:
    """게이트 검사 후 컨셉을 생성해 {'concept': ...} 를 돌려준다. 로컬 모드 = 임시 llama-server(서버 정지 상태에서만),
    API 모드 = 활성 프로바이더 1회 호출(서버 실행 여부 무관, 스펙 4차 §4-2)."""
    if _lock.locked():
        raise ConceptGenBusy("이미 컨셉 생성이 진행 중입니다")
    api_mode = server_config.is_api_mode()
    if not api_mode and any(mp.alive for mp in supervisor.procs.values()):
        raise ConceptGenBusy("서버 구동 중에는 생성할 수 없습니다 — 서버를 정지한 뒤 시도하세요")
    async with _lock:
        if api_mode:
            if not str(server_config.API.MODEL or "").strip():
                raise ConceptGenError("LLM 탭에서 모델 ID를 고르세요")
        else:
            model_dir = str(server_config.LLM.LOCATION or "").strip()
            model_file = str(server_config.LLM.LOCATION_MODEL or "").strip()
            if not model_dir or not model_file:
                raise ConceptGenError("LLM 모델이 설정되지 않았습니다 — LLM 탭에서 모델을 지정하세요")
        fields = fields if isinstance(fields, dict) else {}
        messages = build_messages(
            fields.get("character_name") or server_config.LLM.LLM_CHARACTER_NAME,
            fields.get("user_name") or server_config.LLM.LLM_USER_NAME,
            fields.get("profile") or server_config.LLM.CHARACTER_PROFILE,
        )
        return await (_run_generation_api(messages, bus) if api_mode else _run_generation(messages, bus))


async def _run_generation_api(messages: list, bus) -> dict:
    """API 모드 — 활성 프로바이더로 1회(providers/oneshot). 임시 llama-server 없음."""
    from Core.ai.providers import oneshot
    from Core.ai.providers.base import LLMUnauthorized
    _publish(bus, "api", "외부 API 호출 중")
    try:
        text = await asyncio.wait_for(
            asyncio.to_thread(oneshot.complete_once, messages, max_tokens=GEN_MAX_TOKENS, timeout=COMPLETE_TIMEOUT_S),
            COMPLETE_TIMEOUT_S + 5)
    except asyncio.TimeoutError:
        _publish(bus, "error", "컨셉 생성 시간 초과")
        raise ConceptGenError(f"컨셉 생성이 {COMPLETE_TIMEOUT_S}초 안에 끝나지 않았습니다")
    except LLMUnauthorized:
        _publish(bus, "error", "API 키 없음")
        raise ConceptGenError("API 키를 먼저 저장하세요 (LLM 탭)")
    except Exception as e:      # noqa: BLE001 — HTTP·연결 오류 등은 메시지째로 사용자에게
        _publish(bus, "error", "API 호출 실패")
        raise ConceptGenError(f"API 호출 실패 — {e}")
    if not text.strip():
        _publish(bus, "error", "빈 응답")
        raise ConceptGenError("모델이 빈 응답을 돌려줬습니다 — 다시 시도해 보세요")
    _publish(bus, "done", "")
    return {"concept": text.strip()}
```

기존 테스트 `test_generate_rejects_while_server_running`·`test_generate_rejects_when_model_unset`는 로컬 모드(autouse 픽스처)라 그대로 통과해야 한다. 머리 주석의 "서버 정지 상태에서만" 문장을 "로컬 모드는 …, API 모드는 …"로 갱신.

- [ ] **Step 4: routes/character.py** — API 모드 409 분기(`raise HTTPException(409, "컨셉 자동 생성은 로컬 모드에서만 지원합니다 …")`)와 그 조건문을 제거.

- [ ] **Step 5: character.js** — `API_ONLY_NOTE` 상수 제거. `refreshGate`:

```js
  const API_NOTE = "API 모드: 외부 서비스로 생성합니다(토큰 과금)";
  const refreshGate = () => {
    // 생성 요청 중(busy)에는 status 재수신이 와도 버튼을 다시 켜지 않는다. API 모드는 서버 실행 여부와 무관(스펙 4차 §4-3).
    btn.disabled = (!apiMode && serverRunning) || !!btn.dataset.busy;
    btn.title = "";
    if (btn.dataset.busy) return;
    if (apiMode) status.textContent = API_NOTE;
    else if (serverRunning) status.textContent = "서버 구동 중에는 생성할 수 없습니다 — 서버 정지 후 사용";
    else status.textContent = "";
  };
```
`STAGE_TEXT`에 `api: "외부 API 호출 중…"` 추가. 파일 머리 주석의 "로컬 모드에서만" 문장 갱신.

- [ ] **Step 6: 확인** — `venv\Scripts\python.exe -m pytest tests/manager tests/test_web_ui_static.py -q`. 실키가 있으면(개발 PC DB가 API 모드·Claude 키) 스크래치에서 `asyncio.run(concept_gen.generate({...}, _Sup(alive=True), None))` 1회 실행해 본문 앞 80자만 보고(키·본문 전체 출력 금지); 키가 없으면 생략하고 §7에 "실키 실측 = 사용자 체크리스트"로.

- [ ] **Step 7: 커밋** — `feat(concept): API 모드 컨셉 자동 생성(활성 프로바이더 1회 호출, 서버 실행 중에도 가능) + 라우트 409 제거 + 캐릭터 탭 안내`

---

### Task 7: 문서·최종 검증

- [ ] 스펙 `2026-09-10-llm-api-mode-phase4-design.md` 끝에 `## 7. 구현 결과(2026-09-10)`: 커밋 목록, 전체 스위트 결과, 헤드리스 결과(Task 3·4 시나리오), 계획 대비 바뀐 결정(있으면), "남은 것 = §6 체크리스트".
- [ ] `README.md`: 기능 목록 "API 모드" 항목 뒤와 사용법 3번 문단에 두 문장 — "모니터링 탭의 `저사양` 버튼은 TTS·감정분석을 CPU로, 음성인식을 끄기로 한 번에 바꿉니다(설정 적용 뒤 반영). LLM 탭 GPU 카드는 현재 설정으로 예상되는 VRAM(가중치+KV 캐시+보조 모델)을 슬롯별로 보여 주고 90%·100%를 넘으면 경고합니다." + "API 모드에서는 컨셉 자동 생성도 외부 서비스로 동작합니다(서버 실행 중에도 가능)."
- [ ] 전체 스위트 `venv\Scripts\python.exe -m pytest -q -p no:cacheprovider` 녹색.
- [ ] 커밋 `docs(api-mode): 4차 구현 결과(§7)·README 저사양·예상 VRAM·컨셉 생성 API 안내`.

## 자체 점검
- 스펙 §2(버튼·이벤트·dryRun·로그) → Task 4. §3-1~3-5(모듈·앵커·라우트·UI·테스트) → Task 1·2·3. §4-1~4-4(oneshot·concept_gen·라우트·UI·테스트) → Task 5·6. §6 체크리스트 → Task 7 문서.
- 이름 일관성: `read_gguf_meta`/`kv_bytes_per_token`/`kv_total_bytes`/`estimate_llm_mb`/`estimate_per_gpu`/`reset_cache_for_tests`(Task 1 ↔ 2 ↔ 3 응답 키 `gpus[].items.{llm,tts,emotion,asr}`·`total_mb`·`capacity_mb`·`level`·`llm.kv`·`notes`), `oneshot.complete_once(messages, *, max_tokens, purpose, timeout)`(Task 5 ↔ 6), `PURPOSE_CONCEPT`, 이벤트 `oma:apply-low-vram-preset {dryRun, changed}`(Task 3·4), `llm.setConfigCollector`(Task 3 ↔ main.js).
- 플레이스홀더 없음. 실키 실측·실기 VRAM 비교는 사용자 체크리스트(§6)로 명시.
