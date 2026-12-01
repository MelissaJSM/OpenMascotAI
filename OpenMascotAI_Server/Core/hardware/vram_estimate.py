# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/vram_estimate.py
# 기동 전 예상 VRAM(스펙 4차 §3). 순수 함수 — 파일 stat·GGUF 헤더(KV 메타데이터)만 읽고 텐서는 건드리지 않는다.
# LLM = 가중치(GGUF 파일 크기 합) + KV 캐시(레이어×KV헤드×(K+V 차원)×타입 바이트×총 컨텍스트) + 컴퓨트 고정비.
# 레이어 구조는 헤더가 알려 주는 만큼 반영한다(실제 GGUF 덤프 2026-09-10):
#   · SWA 모델: `attention.sliding_window_pattern`(bool 배열, True=SWA)·레이어별 `head_count_kv`(SWA·전역 그룹이 다르다)·
#     `key_length_swa` — 균일 가정이면 KV가 몇 배 과대.
#   · qwen35(하이브리드): `full_attention_interval`=4 → 4층 중 1층만 토큰별 KV. 나머지 층의 SSM 상태(시퀀스당
#     고정, 토큰 무관·수십 MB)는 세지 않는다.
#   패턴이 없는 SWA 모델은 절반을 SWA로 가정한다(근사).
# SWA 레이어 캐시(--swa-full 아님)는 llama.cpp iswa 규칙으로 센다(swa_cache_tokens 참고).
# 컴퓨트 고정비 512MB ≈ n_ubatch × (n_embd + n_vocab) × 4B(512 × (5376 + 262144) × 4 ≈ 522MiB, 어휘 26만급 31B 모델 기준).
# mmproj가 있으면 clip 컴퓨트 버퍼(MMPROJ_COMPUTE_MB)를 더한다 — SigLIP 896px mmproj의 llama.cpp
# "clip … compute allocated memory ≈ 1132MB" 로그 근거.
# 보조 모델은 실측 상수(2026-09-10, 메모 aux-model-vram): TTS GPU 1.94GB·감정 0.58GB·ASR 0.6b 1.9GB(-c 2048 -np 1)·
# 1.7b 3.2GB·화자 0. CUDA 컨텍스트 고정비 ≈ 250MB(Vulkan 대비).
# 여러 조각으로 나뉜 본체(…-00001-of-0000N.gguf — Qwen3.8 27B 16비트 등)는 같은 폴더의 조각 크기를 모두 더한다(_model_file_mb).
# 근사치다 — 드라이버·데스크톱·다른 프로그램 사용분은 포함하지 않는다(UI 안내 문구).
# 진입점: estimate_per_gpu(cfg, gpus) — manager/routes/vram.py(POST /api/vram/estimate, 웹 LLM 탭의
# "예상 VRAM" 카드)가 폼 config와 최신 GPU 목록으로 부른다.
# EN: Pre-launch VRAM estimate per GPU: GGUF header parse (layers/KV heads/SWA pattern) → weights + KV cache
#     + fixed compute overhead for the LLM, plus measured constants for TTS/emotion/ASR, assigned to GPUs
#     with gpu_roles. Pure functions (stat + header read only); entry point is estimate_per_gpu via routes/vram.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
import re
import struct
from dataclasses import dataclass
from typing import Any, Dict, List, Optional, Tuple

from Core.hardware import gpu_roles
from Core.LlamaCpp.mmproj import find_mmproj_file
from Core.LlamaCpp.server_args import LLM_N_SLOTS, llm_total_context
from Core.runtime.ui_text import UiText, ui_join, ui_text

# 보조 모델 실측 상수(MB, 2026-09-10 — 상단 주석). ASR은 모델 크기별, 화자 검증은 CPU라 0.
TTS_GPU_MB = 1950
EMOTION_GPU_MB = 600
ASR_MB = {"0.6b": 1900, "1.7b": 3200}
SPEAKER_MB = 0
# 메모 문구에 끼우는 부품 이름(용어 사전, 스펙 2026-10-13 control-panel-ui §6-2) — gpu_roles의 역할 값(LLM·TTS·감정분석·ASR)은
# 캐릭터 앱 GPU 카드도 쓰는 식별자라 그대로 두고 여기서만 바꿔 부른다.
_ROLE_NAMES = {gpu_roles.ROLE_LLM: ui_text("대화 모델"), gpu_roles.ROLE_TTS: ui_text("목소리"),
               gpu_roles.ROLE_EMOTION: ui_text("감정 분석"), gpu_roles.ROLE_ASR: ui_text("음성 인식")}
CUDA_CONTEXT_MB = 250          # CUDA 백엔드일 때 프로세스당 컨텍스트 고정비(Vulkan 대비 추가분)
COMPUTE_OVERHEAD_MB = 512      # ≈ n_ubatch × (n_embd + n_vocab) × 4B (상단 주석)
MMPROJ_COMPUTE_MB = 1024       # clip 컴퓨트 버퍼(mmproj 로드 시) — 상단 주석
SWA_UBATCH = 512               # llama-server 기본 n_ubatch — iswa 캐시 크기 항
# 예상 사용량/총량 비율의 단계 경계 — 0.9 이상 "warn", 1.0 이상 "over"(_level). 웹이 색으로 표시한다.
WARN_RATIO = 0.9
OVER_RATIO = 1.0

# KV 캐시 타입별 토큰당 원소 바이트(블록 스케일 포함). 빈 값·미지 값은 f16.
_KV_BYTES = {"f16": 2.0, "bf16": 2.0, "q8_0": 1.0625, "q4_0": 0.5625, "q4_1": 0.625, "q5_0": 0.6875, "q5_1": 0.75}

# GGUF 파일 선두 4바이트 매직 — 아니면 GGUF가 아니라 보고 None.
_GGUF_MAGIC = b"GGUF"
# GGUF 값 타입 → struct 포맷(스칼라). 8=string, 9=array는 별도 처리.
_SCALAR = {0: "<B", 1: "<b", 2: "<H", 3: "<h", 4: "<I", 5: "<i", 6: "<f", 7: "<?", 10: "<Q", 11: "<q", 12: "<d"}
# 스칼라가 아닌 두 값 타입 코드(GGUF 스펙): 문자열·배열.
_T_STRING, _T_ARRAY = 8, 9
_MAX_STRING = 1 << 20          # 메타데이터 문자열 상한(토크나이저 어휘가 배열로 오지만 개별 문자열은 작다)
_MAX_ARRAY = 1 << 24           # 건너뛰기(seek) 경로의 배열 길이 상한 — 토크나이저 어휘·merges가 여기 온다
_MAX_NUM_ARRAY = 1 << 16       # 값으로 읽는(materialize) 숫자 배열 상한 — 원하는 키는 레이어별 값(수십~수백 개)뿐
# 헤더에서 읽을 키의 접미사. 나머지 키(토크나이저 어휘 등)는 값을 건너뛴다(seek).
_WANTED_SUFFIXES = ("block_count", "attention.head_count", "attention.head_count_kv",
                    "attention.key_length", "attention.value_length", "embedding_length",
                    "attention.sliding_window", "attention.sliding_window_pattern",
                    "attention.key_length_swa", "attention.value_length_swa", "full_attention_interval")


@dataclass(frozen=True)
class GgufMeta:
    """KV 캐시 계산에 필요한 GGUF 헤더 값만 추린 구조(read_gguf_meta 결과). 텐서·어휘는 담지 않는다."""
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


# 헤더 파싱 결과 캐시 — 키 (절대경로, 파일 크기, mtime). 파싱 실패(None)도 캐시해 매 폴링 재파싱을 막는다.
_cache: Dict[Tuple[str, int, float], Optional[GgufMeta]] = {}


def reset_cache_for_tests() -> None:
    """테스트 격리용 — 헤더 캐시를 비운다."""
    _cache.clear()


class _Reader:
    """GGUF 헤더용 최소 바이너리 리더 — 리틀엔디안 스칼라·문자열·배열을 읽거나(seek로) 건너뛴다.
    길이 상한(_MAX_*)을 넘는 값은 ValueError로 끊어 손상 파일에서 메모리를 태우지 않는다."""
    def __init__(self, f):
        """f: "rb"로 연 파일 객체(위치는 매직 직전)."""
        self.f = f

    def raw(self, n: int) -> bytes:
        """정확히 n바이트를 읽는다. 모자라면 EOFError(잘린 파일)."""
        b = self.f.read(n)
        if len(b) != n:
            raise EOFError
        return b

    def scalar(self, fmt: str):
        """struct 포맷 하나(예: "<Q")를 읽어 파이썬 값으로."""
        return struct.unpack(fmt, self.raw(struct.calcsize(fmt)))[0]

    def string(self) -> str:
        """GGUF 문자열(u64 길이 + UTF-8 바이트). _MAX_STRING 초과는 ValueError."""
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
                if n > _MAX_NUM_ARRAY:
                    raise ValueError("array too long")
                data = self.raw(size * n)
                return list(struct.unpack("<" + fmt[1] * n, data))
            if et == _T_STRING:
                self._skip_strings(n)
                return None
            raise ValueError(f"unsupported array elem type {et}")
        raise ValueError(f"unsupported value type {vtype}")

    def skip(self, vtype: int) -> None:
        """원치 않는 키의 값을 읽지 않고 건너뛴다(seek). 타입 검증은 value()와 같다 — 미지 타입이면 예외."""
        if vtype in _SCALAR:
            self.f.seek(struct.calcsize(_SCALAR[vtype]), 1)
            return
        if vtype == _T_STRING:
            self.f.seek(self.scalar("<Q"), 1)
            return
        if vtype == _T_ARRAY:
            et = self.scalar("<I")
            n = self.scalar("<Q")
            if et in _SCALAR:
                self.f.seek(struct.calcsize(_SCALAR[et]) * n, 1)
                return
            if et == _T_STRING:
                self._skip_strings(n)
                return
            raise ValueError(f"unsupported array elem type {et}")
        raise ValueError(f"unsupported value type {vtype}")

    def _skip_strings(self, n: int) -> None:
        """문자열 배열 n개를 읽지 않고 건너뛴다(토크나이저 어휘·merges가 여기 온다)."""
        if n > _MAX_ARRAY:
            raise ValueError("array too long")
        for _ in range(n):
            self.f.seek(self.scalar("<Q"), 1)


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
    """GGUF v2/v3 헤더의 KV 메타데이터를 한 번 훑어 GgufMeta로 만든다(캐시 없음 — read_gguf_meta가 감싼다).
    매직·버전 불일치, 필수 키(block_count·head_count·head_dim) 누락, I/O·파싱 예외는 모두 None."""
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
            # 조기 종료 없이 끝까지 훑는다 — 선택 키(sliding_window 등)가 어디에 있을지 모른다.
            for _ in range(n_kv):
                key = r.string()
                vtype = r.scalar("<I")
                if key == "general.architecture":
                    arch = str(r.value(vtype))
                elif key.endswith(_WANTED_SUFFIXES):
                    kv[key] = r.value(vtype)
                else:
                    r.skip(vtype)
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
            # SWA 레이어 패턴: bool 배열(True=SWA) → 레이어 수 + 레이어별 KV 헤드를 SWA/전역 그룹별 평균.
            # 정수 스칼라 N이면 N층마다 1층이 전역 → SWA = layers - layers//N.
            swa_layers, kv_swa, kv_full = -1, 0, 0
            pattern = kv.get(f"{arch}.attention.sliding_window_pattern")
            if isinstance(pattern, list) and pattern:
                is_swa = [bool(p) for p in pattern[:layers]]
                swa_layers = sum(is_swa)
                if isinstance(kv_heads_raw, list) and len(kv_heads_raw) >= len(is_swa):
                    kv_swa = _num([h for h, s in zip(kv_heads_raw, is_swa) if s], kv_heads)
                    kv_full = _num([h for h, s in zip(kv_heads_raw, is_swa) if not s], kv_heads)
            elif _num(pattern) > 1:
                swa_layers = layers - layers // _num(pattern)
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


def swa_cache_tokens(sliding_window: int, n_ctx_total: int, n_slots: int = LLM_N_SLOTS) -> int:
    """--swa-full이 아닐 때 SWA 레이어 캐시가 잡는 셀 수(전 스트림 합).
    llama.cpp iswa(llama-kv-cache-iswa.cpp): 스트림별 size_swa = min(kv_size, n_swa × (unified ? n_seq : 1) + n_ubatch).
    기동은 --no-kv-unified 고정(server_args.py)이라 n_stream = n_seq = n_slots, kv_size = n_ctx_total / n_slots →
    총 셀 = n_slots × min(n_ctx_total // n_slots, n_swa + n_ubatch). 실측(-np2/c20480 → -np4/c40960 +4.0GB)과 일치."""
    if sliding_window <= 0:
        return n_ctx_total
    n_slots = max(int(n_slots), 1)
    return n_slots * min(n_ctx_total // n_slots, sliding_window + SWA_UBATCH)


def kv_total_bytes(meta: GgufMeta, cache_type: str, n_ctx_total: int, swa_full: bool,
                   n_slots: int = LLM_N_SLOTS) -> int:
    """총 KV 바이트. SWA 모델(sliding_window>0)은 --swa-full이 아니면 SWA 레이어의 KV가 창 크기로 제한된다.
    n_slots는 기동 -np(기본 LLM_N_SLOTS) — 실측 재현(앵커) 용도."""
    full_b, swa_b = _kv_groups(meta, cache_type)
    if meta.sliding_window <= 0 or swa_full:
        return (full_b + swa_b) * n_ctx_total
    return full_b * n_ctx_total + swa_b * swa_cache_tokens(meta.sliding_window, n_ctx_total, n_slots)


def _file_mb(path: str) -> float:
    """파일 크기(MB). 빈 경로·없는 파일은 0.0(가중치 항에서 그냥 빠진다)."""
    try:
        return os.path.getsize(path) / 1024 ** 2 if path else 0.0
    except OSError:
        return 0.0


# 나뉜 GGUF의 첫 조각 이름(llama.cpp gguf-split 규칙: <이름>-00001-of-<총 조각 수 다섯 자리>.gguf)
_SPLIT_FIRST = re.compile(r"^(?P<stem>.+)-00001-of-(?P<count>\d{5})\.gguf$", re.IGNORECASE)


def _model_file_mb(path: str) -> float:
    """본체 크기(MB). 첫 조각(…-00001-of-0000N.gguf)이면 같은 폴더의 조각 N개를 모두 더한다 — llama-server는 첫 조각 경로를 받아
    나머지를 같은 폴더에서 읽으므로 그래픽카드에 올라가는 것도 전부다. 빠진 조각은 0(기동도 실패한다)."""
    m = _SPLIT_FIRST.match(os.path.basename(path or ""))
    if not m:
        return _file_mb(path)
    folder, count = os.path.dirname(path), m.group("count")
    return sum(_file_mb(os.path.join(folder, f"{m.group('stem')}-{i:05d}-of-{count}.gguf"))
               for i in range(1, int(count) + 1))


def _truthy(v: Any) -> bool:
    """라우트가 임의 JSON을 받으므로 bool/숫자/"true"/"1"/"yes"를 모두 참으로 정규화."""
    if isinstance(v, str):
        return v.strip().lower() in ("1", "true", "yes", "on")
    return bool(v)


def estimate_llm_mb(*, model_path: str, mmproj_path: str, mtp_path: str, lora_path: str,
                    n_ctx_total: int, cache_type: str, n_gpu_layers: int, backend: str, swa_full: bool) -> dict:
    """{"weights", "kv"(None=헤더 미상), "overhead", "total", "meta_ok"} (MB).
    n_gpu_layers 비율은 모델 파일에만 적용 — mmproj·LoRA·MTP는 -ngl과 무관하게 전량 GPU."""
    meta = read_gguf_meta(model_path)       # 나뉜 모델은 첫 조각이 KV 메타데이터를 모두 갖는다
    model_mb = _model_file_mb(model_path)
    extra_mb = _file_mb(mmproj_path) + _file_mb(mtp_path) + _file_mb(lora_path)
    kv: Optional[float] = None
    if meta is not None:
        kv = kv_total_bytes(meta, cache_type, max(int(n_ctx_total or 0), 0), bool(swa_full)) / 1024 ** 2
    scale = 1.0
    if meta is not None and n_gpu_layers is not None and 0 <= int(n_gpu_layers) < meta.block_count:
        scale = int(n_gpu_layers) / meta.block_count
    weights = model_mb * scale + extra_mb
    if kv is not None:
        kv *= scale
    overhead = COMPUTE_OVERHEAD_MB + (CUDA_CONTEXT_MB if str(backend).lower() == "cuda" else 0)
    if mmproj_path and os.path.isfile(mmproj_path):      # 존재하는 파일만 — 없는 경로는 기동도 로드 못 한다
        overhead += MMPROJ_COMPUTE_MB
    total = weights + (kv or 0.0) + overhead
    return {"weights": round(weights, 1), "kv": None if kv is None else round(kv, 1),
            "overhead": overhead, "total": round(total, 1), "meta_ok": meta is not None}


def _split_ratios(split: str, n: int) -> List[float]:
    """GPU_SPLIT CSV → 합이 1인 비율 n개. 개수가 안 맞거나 합이 0·파싱 실패면 균등 분할."""
    try:
        parts = [max(float(x), 0.0) for x in str(split or "").split(",") if x.strip()]
    except ValueError:
        parts = []
    if len(parts) != n or sum(parts) <= 0:
        return [1.0 / n] * n if n else []
    s = sum(parts)
    return [p / s for p in parts]


def _level(ratio: float) -> str:
    """예상/총량 비율 → "ok" | "warn"(WARN_RATIO 이상) | "over"(OVER_RATIO 이상). 웹 카드의 색 단계."""
    if ratio >= OVER_RATIO:
        return "over"
    if ratio >= WARN_RATIO:
        return "warn"
    return "ok"


def estimate_per_gpu(cfg: dict, gpus: list) -> dict:
    """폼 config(스냅샷과 같은 키) + GPU 목록 → GPU별 예상 사용량. gpu_roles 배정 규칙을 그대로 쓴다.
    자동(-1) 배정은 GPU가 여럿이면 첫 GPU로 가정하고 notes에 적는다. notes는 한국어 문장, notes_i18n은 같은 순서의
    {tpl, args}(웹 llm.js가 번역 — 스펙 2026-09-15 ui-i18n)."""
    notes: List[UiText] = []
    api_mode = str(cfg.get("LLM_PROVIDER_MODE", "local")) == "api"
    backend = str(cfg.get("BACKEND", "auto") or "auto").lower()
    gpu_ids = [int(g["gpu_id"]) for g in gpus]

    llm_est: Optional[dict] = None
    if not api_mode:
        model_dir = str(cfg.get("LOCATION") or "")
        model_path = os.path.join(model_dir, str(cfg.get("LOCATION_MODEL") or ""))
        if not cfg.get("LOCATION") or not cfg.get("LOCATION_MODEL") or not os.path.isfile(model_path):
            notes.append(ui_text("대화 모델을 고르지 않았거나 그 파일이 없어 대화 모델 몫은 빼고 계산했습니다 — "
                                 "대화 모델을 고르면 함께 계산합니다"))
        else:
            try:
                n_ctx_total = llm_total_context(int(cfg.get("CONTEXT") or 0))
            except (TypeError, ValueError):
                n_ctx_total = 0
            try:           # 폼 입력 중("abc"·"3.5")은 전량 오프로드(-1)로 관용 — CONTEXT와 같은 방식
                n_gpu_layers = int(cfg.get("GPU_LAYERS")) if cfg.get("GPU_LAYERS") not in (None, "") else -1
            except (TypeError, ValueError):
                n_gpu_layers = -1
            # mmproj 폴백은 기동(resolve_model_files)과 같다: 지정이 비면 모델 폴더에서 *mmproj*.gguf 탐색.
            mmproj_path = str(cfg.get("MMPROJ_PATH") or "") or (find_mmproj_file(model_dir) or "")
            if cfg.get("MMPROJ_PATH") and not os.path.isfile(mmproj_path):
                notes.append(ui_text("대화 모델의 그림 이해용 파일이 지정한 곳에 없어 서버가 켜지지 않습니다 — 대화 모델 "
                                     "탭에서 모델을 다시 고른 뒤 [설정 적용]을 누르세요"))
            llm_est = estimate_llm_mb(
                model_path=model_path, mmproj_path=mmproj_path,
                mtp_path=str(cfg.get("MTP_PATH") or "") if _truthy(cfg.get("MTP_ENABLED")) else "",
                lora_path=str(cfg.get("LORA_PATH") or ""), n_ctx_total=n_ctx_total,
                cache_type=str(cfg.get("CACHE_QUANT") or "f16"), n_gpu_layers=n_gpu_layers,
                backend=backend, swa_full=_truthy(cfg.get("SWA_FULL", False)))
            if not llm_est["meta_ok"]:
                notes.append(ui_text("모델 파일 정보를 읽지 못해 대화 내용을 담는 메모리는 빼고 계산했습니다 (실제로는 더 필요합니다)"))

    requests = gpu_roles.role_requests(
        llm_csv=cfg.get("GPU_INDEX", "0"), tts_mode=cfg.get("TTS_MODE", 0), tts_idx=cfg.get("TTS_GPU_INDEX", -1),
        filter_gpu=_truthy(cfg.get("FILTER_USE_GPU", False)), filter_idx=cfg.get("FILTER_GPU_INDEX", -1),
        asr_on=_truthy(cfg.get("ASR_ENABLED", False)), asr_idx=cfg.get("ASR_GPU_INDEX", -1),
        provider_mode="api" if api_mode else "local")
    by_gpu, auto = gpu_roles.assign_roles(requests, gpu_ids)
    if auto and gpu_ids:
        for role in auto:
            by_gpu[gpu_ids[0]].append(role)
        notes.append(ui_text("자동으로 정해지는 부품({0})은 첫 번째 그래픽카드에 올라간다고 보고 계산했습니다",
                             ui_join("·", [_ROLE_NAMES.get(role, role) for role in auto])))

    llm_gpus = [g for g in gpu_ids if gpu_roles.ROLE_LLM in by_gpu.get(g, [])]
    if llm_est is not None and not llm_gpus and gpu_ids:
        # 기동(backend_select.visibility_env)과 같은 취지: 지정이 비거나 목록에 없으면 제한 없이 모든 GPU가 보인다.
        llm_gpus = list(gpu_ids)
        notes.append(ui_text("대화 모델에 쓸 그래픽카드가 정해지지 않았거나 찾을 수 없어 모든 그래픽카드에 고르게 나눠 "
                             "계산했습니다"))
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
    return {"gpus": rows, "llm": llm_est, **notes_payload(notes)}


def notes_payload(notes: List[UiText]) -> dict:
    """{"notes": [한국어 문장], "notes_i18n": [{tpl, args}]} — 목록형이라 ui_fields 대신 나란한 두 목록."""
    return {"notes": [str.__str__(n) for n in notes], "notes_i18n": [dict(n.i18n) for n in notes]}
