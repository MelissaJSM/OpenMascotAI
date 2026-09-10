# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/vram_estimate.py
# 기동 전 예상 VRAM(스펙 4차 §3). 순수 함수 — 파일 stat·GGUF 헤더(KV 메타데이터)만 읽고 텐서는 건드리지 않는다.
# LLM = 가중치(GGUF 파일 크기 합) + KV 캐시(레이어×KV헤드×(K+V 차원)×타입 바이트×총 컨텍스트) + 컴퓨트 고정비.
# 레이어 구조는 헤더가 알려 주는 만큼 반영한다(실제 GGUF 덤프 2026-09-10):
#   · gemma4: `attention.sliding_window_pattern`(bool 배열, True=SWA)·레이어별 `head_count_kv`(SWA 16/전역 4)·
#     `key_length_swa`(256, 전역 512) — 균일 가정이면 KV가 5배 과대.
#   · qwen35(하이브리드): `full_attention_interval`=4 → 4층 중 1층만 토큰별 KV(나머지는 SSM 상태, 토큰 무관).
#   패턴이 없는 SWA 모델(gemma3 등)은 절반을 SWA로 가정한다(근사).
# SWA 레이어 캐시는 --swa-full이 아니면 llama.cpp iswa 규칙(n_swa × 슬롯 수 + n_ubatch)만큼만 잡는다.
# 보조 모델은 실측 상수(2026-09-10, 메모 aux-model-vram): TTS GPU 1.94GB·감정 0.58GB·ASR 0.6b 1.9GB(-c 2048 -np 1)·
# 1.7b 3.2GB·화자 0. CUDA 컨텍스트 고정비 ≈ 250MB(Vulkan 대비).
# 근사치다 — 드라이버·데스크톱·다른 프로그램 사용분은 포함하지 않는다(UI 안내 문구).
# ──────────────────────────────────────────────────────────────────────────────
import os
import struct
from dataclasses import dataclass
from typing import Dict, List, Optional, Tuple

from Core.hardware import gpu_roles
from Core.LlamaCpp.server_args import LLM_N_SLOTS, llm_total_context

TTS_GPU_MB = 1950
EMOTION_GPU_MB = 600
ASR_MB = {"0.6b": 1900, "1.7b": 3200}
SPEAKER_MB = 0
CUDA_CONTEXT_MB = 250
COMPUTE_OVERHEAD_MB = 512
SWA_UBATCH = 512               # llama-server 기본 n_ubatch — iswa 캐시 크기 = n_swa × n_seq_max + n_ubatch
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
    # 아래는 헤더가 알려 줄 때만 채워진다(기본값 = 미상 → 균일/절반 가정).
    attn_layers: int = -1        # 토큰별 KV를 갖는 레이어 수(하이브리드 full_attention_interval), -1 = 전 레이어
    swa_layers: int = -1         # SWA 레이어 수(sliding_window_pattern), -1 = 미상(절반 가정)
    head_count_kv_swa: int = 0   # SWA 레이어 KV 헤드(레이어별 배열에서 평균), 0 = head_count_kv
    head_count_kv_full: int = 0  # 전역 레이어 KV 헤드, 0 = head_count_kv
    key_length_swa: int = 0      # 0 = key_length
    value_length_swa: int = 0    # 0 = value_length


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
                               "attention.sliding_window", "attention.sliding_window_pattern",
                               "attention.key_length_swa", "attention.value_length_swa", "full_attention_interval")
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
            kv_heads_raw = kv.get(f"{arch}.attention.head_count_kv")
            kv_heads = _num(kv_heads_raw, heads) or heads
            emb = _num(kv.get(f"{arch}.embedding_length"))
            head_dim = emb // heads if emb else 0
            key_len = _num(kv.get(f"{arch}.attention.key_length"), head_dim) or head_dim
            val_len = _num(kv.get(f"{arch}.attention.value_length"), head_dim) or head_dim
            if key_len <= 0 or val_len <= 0:
                return None
            # SWA 레이어 패턴(bool 배열) → SWA 레이어 수 + 레이어별 KV 헤드를 SWA/전역 그룹별 평균
            swa_layers, kv_swa, kv_full = -1, 0, 0
            pattern = kv.get(f"{arch}.attention.sliding_window_pattern")
            if isinstance(pattern, list) and pattern:
                is_swa = [bool(p) for p in pattern[:layers]]
                swa_layers = sum(is_swa)
                if isinstance(kv_heads_raw, list) and len(kv_heads_raw) >= len(is_swa):
                    kv_swa = _num([h for h, s in zip(kv_heads_raw, is_swa) if s], kv_heads)
                    kv_full = _num([h for h, s in zip(kv_heads_raw, is_swa) if not s], kv_heads)
            interval = _num(kv.get(f"{arch}.full_attention_interval"))
            attn_layers = layers // interval if interval > 1 else -1
            return GgufMeta(arch=arch, block_count=layers, head_count=heads, head_count_kv=kv_heads,
                            key_length=key_len, value_length=val_len,
                            sliding_window=_num(kv.get(f"{arch}.attention.sliding_window")),
                            attn_layers=attn_layers, swa_layers=swa_layers,
                            head_count_kv_swa=kv_swa, head_count_kv_full=kv_full,
                            key_length_swa=_num(kv.get(f"{arch}.attention.key_length_swa")),
                            value_length_swa=_num(kv.get(f"{arch}.attention.value_length_swa")))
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


def _kv_groups(meta: GgufMeta, cache_type: str) -> Tuple[int, int]:
    """→ (전역 레이어 토큰당 바이트, SWA 레이어 토큰당 바이트). 토큰별 KV를 갖는 레이어만 센다(하이브리드).
    SWA 모델인데 패턴이 미상이면 절반을 SWA로 가정한다."""
    per = _KV_BYTES.get(str(cache_type or "f16").lower(), 2.0)
    n_kv_layers = meta.attn_layers if meta.attn_layers >= 0 else meta.block_count
    n_kv_layers = min(n_kv_layers, meta.block_count)
    dim_full = meta.key_length + meta.value_length
    if meta.sliding_window <= 0:
        return int(n_kv_layers * meta.head_count_kv * dim_full * per), 0
    n_swa = meta.swa_layers if meta.swa_layers >= 0 else n_kv_layers // 2
    n_swa = min(n_swa, n_kv_layers)
    n_full = n_kv_layers - n_swa
    kv_full = meta.head_count_kv_full or meta.head_count_kv
    kv_swa = meta.head_count_kv_swa or meta.head_count_kv
    dim_swa = (meta.key_length_swa or meta.key_length) + (meta.value_length_swa or meta.value_length)
    return int(n_full * kv_full * dim_full * per), int(n_swa * kv_swa * dim_swa * per)


def kv_bytes_per_token(meta: GgufMeta, cache_type: str) -> int:
    """제한 없는(--swa-full 또는 비SWA) 토큰당 KV 바이트 = 전역 레이어분 + SWA 레이어분."""
    full_b, swa_b = _kv_groups(meta, cache_type)
    return full_b + swa_b


def swa_cache_tokens(sliding_window: int, n_ctx_total: int) -> int:
    """--swa-full이 아닐 때 SWA 레이어 캐시가 잡는 토큰 수 — llama.cpp iswa 규칙
    min(n_ctx, n_swa × n_seq_max + n_ubatch). n_seq_max = LLM_N_SLOTS(-np)."""
    if sliding_window <= 0:
        return n_ctx_total
    return min(n_ctx_total, sliding_window * LLM_N_SLOTS + SWA_UBATCH)


def kv_total_bytes(meta: GgufMeta, cache_type: str, n_ctx_total: int, swa_full: bool) -> int:
    """총 KV 바이트. SWA 모델(sliding_window>0)은 --swa-full이 아니면 SWA 레이어의 KV가 창 크기로 제한된다."""
    full_b, swa_b = _kv_groups(meta, cache_type)
    if meta.sliding_window <= 0 or swa_full:
        return (full_b + swa_b) * n_ctx_total
    return full_b * n_ctx_total + swa_b * swa_cache_tokens(meta.sliding_window, n_ctx_total)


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
