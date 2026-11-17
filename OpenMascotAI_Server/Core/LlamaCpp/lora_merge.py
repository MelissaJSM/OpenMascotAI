# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/lora_merge.py
# LoRA GGUF를 베이스 GGUF 가중치에 더한 '합친 모델'(텐서 병렬용)을 만든다 — 계획(plan_merge)·병합(merge)·상태 판정(merge_state).
# 왜: llama.cpp b10903의 --split-mode tensor(메타 백엔드)는 런타임 LoRA(--lora-scaled)와 함께 쓰면
#     "GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN)"로 즉사한다(2026-10-10 실사례·재현). LoRA를 미리 더한 GGUF는 평범한 모델이라
#     텐서 병렬이 그대로 돈다. 스펙 docs/superpowers/specs/2026-10-10-lora-merge-design.md.
# 호출처: manager/lora_merge_service.py(만들기 잡)·manager/routes/lora_merge.py(상태·예상 크기)·manager/supervisor_launch.py(텐서 병렬 기동 때
#        merge_state로 합친 파일을 고른다). gguf-py는 함수 안에서 지연 import — 없으면 LoraMergeError("no_gguf").
# EN: Merges a LoRA GGUF into the base GGUF weights ("merged model" for tensor parallelism), streaming tensor by tensor with
#     gguf-py + numpy. Targets are dequantized, delta s·B·A added, then re-quantized to the original type when gguf-py can
#     (float, Q8_0, Q4_0/Q4_1/Q5_0/Q5_1) or upgraded to Q8_0 (K-quants, IQ...). Other tensors are byte-copied. Marker KVs
#     (openmascotai.merge.*) let merge_state() tell ok / stale / broken / missing. Pure module (no manager imports).
# ──────────────────────────────────────────────────────────────────────────────
"""LoRA 합치기 — 베이스 GGUF + LoRA GGUF → <모델 폴더>/merged/<모델>+<LoRA>.merged.gguf (순수 모듈)."""
import datetime
import os
import shutil
import struct
import time
from dataclasses import dataclass, field
from typing import Any, Callable, Dict, List, Optional, Tuple

import numpy as np

from Core.__version__ import __version__
from Core.LlamaCpp.server_args import LORA_SCALE
from Core.runtime.ui_text import ui_text

MERGED_DIR = "merged"                     # 합친 파일을 두는 모델 폴더 하위 폴더 — autoselect(비재귀)가 모델로 잡지 않는다
MERGED_SUFFIX = ".merged.gguf"
MARK = "openmascotai.merge."              # 합친 파일의 표식 KV 접두사(상태 판정 근거)
DISK_MARGIN = 256 * 1024 ** 2             # 여유 공간 판정에 더하는 여유분
# 되묶기 규칙(스펙 §3): gguf-py 0.19.0이 양자화 구현을 가진 타입만 원래 타입을 지킨다. K-양자(Q2_K~Q6_K)·IQ·MXFP4·NVFP4·TQ는
# 역양자화만 있어 Q8_0으로 올린다(실측: Q8_0 오차 rms ≈ 가중치 rms의 0.5%).
_KEEP_FLOAT = ("F32", "F16", "BF16")
_KEEP_QUANT = ("Q8_0", "Q4_0", "Q4_1", "Q5_0", "Q5_1")
FALLBACK_QUANT = "Q8_0"
_LORA_DTYPES = ("F32", "F16", "BF16")     # 양자화된 LoRA는 받지 않는다(llama-export-lora와 같다)
_HEADER_SLACK = 4096                      # 예상 크기에 더하는 표식 KV·정렬 여유

ProgressFn = Callable[[int, int, int, int, str], None]   # (done_bytes, total_bytes, index, count, tensor_name)


class LoraMergeError(Exception):
    """검증·디스크 실패 — code는 웹 문구 표·로그용 짧은 코드, detail은 사람 말(ui_text — 라우트·잡이 그대로 보여 준다)."""

    def __init__(self, code: str, detail: str):
        super().__init__(detail)
        self.code = code
        self.detail = detail


@dataclass(frozen=True)
class HeaderTensor:
    """_read_header가 돌려주는 텐서 정보 — gguf-py ReaderTensor와 같은 속성 이름(shape는 ne 순서)."""
    name: str
    shape: Tuple[int, ...]
    tensor_type: Any            # gguf.constants.GGMLQuantizationType
    n_elements: int
    n_bytes: int
    data_offset: int


@dataclass(frozen=True)
class Header:
    """_read_header 결과 — 스칼라·문자열 KV(큰 배열은 건너뜀)와 텐서 정보 목록."""
    kv: Dict[str, Any]
    tensors: Tuple[HeaderTensor, ...]


@dataclass(frozen=True)
class MergePlan:
    """plan_merge 결과 — 대상·스케일·예상 크기. pairs는 merge 내부용(대상 이름 → (lora_a 이름, lora_b 이름, 전치 여부, 유효 스케일))."""
    base_path: str
    lora_path: str
    scale: float
    scale_eff: float          # 첫 대상의 유효 스케일(scale·alpha/rank) — 표시용
    alpha: float
    rank: int                 # 대상 중 최대 rank
    arch: str
    targets: Tuple[str, ...]  # 베이스 텐서 순서
    n_tensors: int
    out_bytes: int            # 합친 파일 예상 크기
    upgraded: int             # 원래 타입을 못 지켜 Q8_0으로 올라가는 대상 수
    pairs: Dict[str, Tuple[str, str, bool, float]] = field(default_factory=dict, repr=False, compare=False)


@dataclass(frozen=True)
class MergedInfo:
    """합친 파일의 표식 KV(openmascotai.merge.*)."""
    path: str
    size_bytes: int
    base_name: str
    base_size: int
    lora_name: str
    lora_size: int
    scale: float
    alpha: float
    rank: int
    targets: int
    upgraded: int
    created: str
    server_version: str
    # 만들 때의 베이스·LoRA 내용 표본(_content_sample) — 이름·크기가 같은 채 내용만 바뀐 파일을 가린다(점검 2026-11-17 S-16).
    # 이 표식이 없던 때 만든 합친 파일은 ""(대조하지 않는다 — 예전처럼 이름·크기·scale만 본다).
    base_sample: str = ""
    lora_sample: str = ""


@dataclass(frozen=True)
class MergeState:
    """merge_state 결과 — status: missing(없음) / ok(지금 모델·LoRA·scale과 일치) / stale(다름) / broken(표식 없음·못 읽음)."""
    status: str
    path: str
    size_bytes: int = 0
    info: Optional[MergedInfo] = None


@dataclass(frozen=True)
class MergeResult:
    """merge 결과 요약."""
    path: str
    size_bytes: int
    targets: int
    upgraded: int
    seconds: float


# ──────────────────────────────────────────────────────────────
# 작은 헬퍼
# ──────────────────────────────────────────────────────────────
def _gguf():
    """gguf-py 지연 import — 없으면 LoraMergeError("no_gguf")."""
    try:
        import gguf  # noqa: F401
        from gguf import quants  # noqa: F401
    except ImportError as e:
        raise LoraMergeError("no_gguf", ui_text(
            "gguf 파이썬 패키지가 없습니다 — 서버 폴더에서 python -m pip install -r requirements.txt 를 실행하세요")) from e
    return gguf


def merged_path(base_path: str, lora_path: str) -> str:
    """합친 파일 경로 — <베이스 폴더>/merged/<베이스 stem>+<LoRA stem>.merged.gguf."""
    base_stem = os.path.splitext(os.path.basename(base_path))[0]
    lora_stem = os.path.splitext(os.path.basename(lora_path))[0]
    return os.path.join(os.path.dirname(os.path.abspath(base_path)), MERGED_DIR, f"{base_stem}+{lora_stem}{MERGED_SUFFIX}")


def human_bytes(n) -> str:
    """바이트 수 → "12.34 MB"(웹 library.js humanBytes·manager download_http.human_bytes와 같은 표기). None이면 "-"."""
    if n is None:
        return "-"
    value = float(n)
    for unit in ("B", "KB", "MB", "GB", "TB"):
        if value < 1024 or unit == "TB":
            return f"{value:.2f} {unit}" if unit != "B" else f"{int(value)} B"
        value /= 1024
    return f"{value:.2f} TB"


def _free_bytes(path: str):
    """path가 놓일 드라이브의 남은 바이트 — 못 재면 None(검사 생략). 테스트가 바꿔 끼운다."""
    p = os.path.abspath(path)
    while not os.path.isdir(p):
        parent = os.path.dirname(p)
        if parent == p:
            return None
        p = parent
    try:
        return shutil.disk_usage(p).free
    except OSError:
        return None


_SAMPLE_CHUNK = 1024 * 1024               # 내용 표본 한 조각(1MiB)
_SAMPLE_POINTS = 4                        # 표본 조각 수 — 앞·1/3·2/3·끝


def _content_sample(path: str) -> str:
    """파일 내용 표본의 sha256(16진) — 크기와, 앞·1/3·2/3·끝의 1MiB 조각 넷(작은 파일은 전체)을 읽는다.

    다시 학습한 캐릭터 말투(LoRA)는 모양(rank·대상)이 같으면 파일 이름도 크기도 그대로다 — 이름·크기만 대조하면 옛 LoRA로 만든
    합친 모델을 '맞음'으로 본다(점검 2026-11-17 S-16). 수십 GB 베이스를 통째로 해시하면 상태 조회마다 수십 초라 표본만 읽는다
    (가중치가 바뀌면 조각마다 달라진다). 못 읽으면 OSError를 그대로 올린다.
    """
    import hashlib
    size = os.path.getsize(path)
    h = hashlib.sha256(str(size).encode("ascii"))
    with open(path, "rb") as f:
        if size <= _SAMPLE_CHUNK * _SAMPLE_POINTS:
            h.update(f.read())
        else:
            last = size - _SAMPLE_CHUNK
            for i in range(_SAMPLE_POINTS):
                f.seek(last * i // (_SAMPLE_POINTS - 1))
                h.update(f.read(_SAMPLE_CHUNK))
    return h.hexdigest()


def _kv(reader, key: str, default=None):
    """KV 값 — Header(dict)면 그대로, gguf-py 리더면 contents(). 없거나 못 읽으면 default."""
    if isinstance(reader, Header):
        return reader.kv.get(key, default)
    f = reader.fields.get(key)
    if f is None:
        return default
    try:
        return f.contents()
    except Exception:
        return default


# ── 가벼운 머리글 파서 ─────────────────────────────────────────────────────────
# gguf-py GGUFReader는 토크나이저 배열(수십만 문자열)을 전부 numpy 뷰로 만들어 27B 모델 머리글에 7~8초가 걸린다(실측).
# 상태 조회(선택마다)·기동 판정(merge_state)은 스칼라 KV와 텐서 정보만 필요하므로 큰 배열은 건너뛰며 읽는다(0.5초 안쪽).
_GGUF_MAGIC = b"GGUF"
_SCALAR_FMT = {0: "<B", 1: "<b", 2: "<H", 3: "<h", 4: "<I", 5: "<i", 6: "<f", 7: "<?", 10: "<Q", 11: "<q", 12: "<d"}
_ARRAY_KEEP_MAX = 64      # 이보다 긴 배열은 값을 읽지 않는다(토크나이저 등)


def _read_header(path: str) -> Header:
    """GGUF 머리글(v2·v3)만 읽는다 — 스칼라·문자열·짧은 배열 KV와 텐서 정보(이름·ne·타입·바이트·데이터 위치)."""
    from gguf.constants import GGML_QUANT_SIZES, GGMLQuantizationType

    with open(path, "rb") as f:
        def u(fmt):
            size = struct.calcsize(fmt)
            buf = f.read(size)
            if len(buf) != size:
                raise ValueError("truncated header")
            return struct.unpack(fmt, buf)[0]

        def s():
            n = u("<Q")
            return f.read(n).decode("utf-8", "replace")

        def value(vtype, keep):
            """keep=False면 값을 만들지 않고 건너뛴다(큰 배열)."""
            if vtype == 8:
                n = u("<Q")
                if keep:
                    return f.read(n).decode("utf-8", "replace")
                f.seek(n, 1)
                return None
            if vtype == 9:
                et = u("<I")
                n = u("<Q")
                keep_items = keep and n <= _ARRAY_KEEP_MAX
                if et in _SCALAR_FMT and not keep_items:
                    f.seek(struct.calcsize(_SCALAR_FMT[et]) * n, 1)
                    return None
                items = [value(et, keep_items) for _ in range(n)]
                return items if keep_items else None
            fmt = _SCALAR_FMT.get(vtype)
            if fmt is None:
                raise ValueError(f"unknown gguf value type {vtype}")
            return u(fmt)

        if f.read(4) != _GGUF_MAGIC:
            raise ValueError("not a GGUF file")
        version = u("<I")
        if version not in (2, 3):
            raise ValueError(f"unsupported GGUF version {version}")
        n_tensors = u("<Q")
        n_kv = u("<Q")
        kv: Dict[str, Any] = {}
        for _ in range(n_kv):
            key = s()
            vtype = u("<I")
            v = value(vtype, True)
            if v is not None:
                kv[key] = v
        infos = []
        for _ in range(n_tensors):
            name = s()
            n_dims = u("<I")
            dims = tuple(u("<Q") for _ in range(n_dims))
            type_id = u("<I")
            offset = u("<Q")
            infos.append((name, dims, type_id, offset))
        alignment = int(kv.get("general.alignment", 32) or 32)
        data_start = (f.tell() + alignment - 1) // alignment * alignment

    tensors = []
    for name, dims, type_id, offset in infos:
        tt = GGMLQuantizationType(type_id)
        block, size = GGML_QUANT_SIZES[tt]
        n_elems = 1
        for d in dims:
            n_elems *= int(d)
        tensors.append(HeaderTensor(name=name, shape=dims, tensor_type=tt, n_elements=n_elems,
                                    n_bytes=n_elems // block * size, data_offset=data_start + offset))
    return Header(kv=kv, tensors=tuple(tensors))


def _np_shape(t) -> Tuple[int, ...]:
    """텐서의 요소 모양(numpy 순서 = ne 역순) — HeaderTensor·gguf-py ReaderTensor 모두."""
    return tuple(int(x) for x in reversed(list(t.shape)))


def _dequant(t, quants) -> np.ndarray:
    """리더 텐서 → float32 요소 배열(F32/F16은 캐스팅, 나머지는 gguf-py dequantize)."""
    name = t.tensor_type.name
    if name == "F32":
        return np.asarray(t.data, dtype=np.float32)
    if name == "F16":
        return np.asarray(t.data).astype(np.float32)
    return quants.dequantize(np.asarray(t.data), t.tensor_type)


def _out_type(tt, qtype_enum):
    """되묶기 타입 — 지킬 수 있는 타입은 그대로, 아니면 Q8_0."""
    if tt.name in _KEEP_FLOAT or tt.name in _KEEP_QUANT:
        return tt
    return qtype_enum[FALLBACK_QUANT]


def _nbytes(n_elems: int, tt, gguf_mod) -> int:
    """요소 수와 타입으로 바이트 수."""
    block, size = gguf_mod.constants.GGML_QUANT_SIZES[tt]
    return n_elems // block * size


def _quantize(arr: np.ndarray, tt, quants) -> np.ndarray:
    """float32 배열 → 출력 타입 데이터(F32/F16은 캐스팅, 나머지는 gguf-py quantize → 바이트 배열)."""
    if tt.name == "F32":
        return np.ascontiguousarray(arr, dtype=np.float32)
    if tt.name == "F16":
        return np.ascontiguousarray(arr).astype(np.float16)
    return quants.quantize(np.ascontiguousarray(arr, dtype=np.float32), tt)


def _align(n: int) -> int:
    """GGUF 기본 정렬(32)로 올림."""
    return (n + 31) // 32 * 32


# ──────────────────────────────────────────────────────────────
# 계획
# ──────────────────────────────────────────────────────────────
def _lora_pairs(lora_header: Header) -> Dict[str, dict]:
    """LoRA 텐서를 대상 이름 → {"a", "b"}로 묶는다. 규칙 밖 이름·짝 없음·양자화 LoRA는 LoraMergeError."""
    pairs: Dict[str, dict] = {}
    for t in lora_header.tensors:
        if t.name.endswith(".lora_a"):
            pairs.setdefault(t.name[:-7], {})["a"] = t
        elif t.name.endswith(".lora_b"):
            pairs.setdefault(t.name[:-7], {})["b"] = t
        else:
            raise LoraMergeError("lora_tensor", ui_text("LoRA 텐서 이름이 .lora_a/.lora_b 규칙이 아닙니다: {0}", t.name))
    for target, ab in pairs.items():
        if "a" not in ab or "b" not in ab:
            raise LoraMergeError("lora_tensor", ui_text("LoRA 텐서 짝(lora_a·lora_b)이 맞지 않습니다: {0}", target))
        for t in ab.values():
            if t.tensor_type.name not in _LORA_DTYPES:
                raise LoraMergeError("lora_type", ui_text(
                    "양자화된 LoRA는 합칠 수 없습니다 ({0}: {1}) — F16/F32 LoRA를 쓰세요", t.name, t.tensor_type.name))
    return pairs


def plan_merge(base_path: str, lora_path: str, scale: float = LORA_SCALE) -> MergePlan:
    """베이스·LoRA 머리글만 읽어(_read_header, 큰 배열 건너뜀) 대상·모양·스케일을 검증하고 예상 크기를 낸다 — 데이터는 읽지 않는다."""
    gguf_mod = _gguf()
    from gguf.constants import GGMLQuantizationType as T

    if not base_path or not os.path.isfile(base_path):
        raise LoraMergeError("not_found", ui_text("모델 파일이 없습니다: {0}", base_path or ""))
    if not lora_path or not os.path.isfile(lora_path):
        raise LoraMergeError("not_found", ui_text("LoRA 파일이 없습니다: {0}", lora_path or ""))
    try:
        base = _read_header(base_path)
        lora = _read_header(lora_path)
    except Exception as e:
        raise LoraMergeError("unreadable", ui_text("GGUF를 읽을 수 없습니다: {0}", f"{type(e).__name__}: {e}")) from e

    if _kv(lora, "general.type") != "adapter" or _kv(lora, "adapter.type") != "lora":
        raise LoraMergeError("not_adapter", ui_text("LoRA GGUF가 아닙니다: {0}", os.path.basename(lora_path)))
    arch = str(_kv(base, "general.architecture", "") or "")
    lora_arch = str(_kv(lora, "general.architecture", "") or "")
    if lora_arch and lora_arch != arch:
        raise LoraMergeError("arch_mismatch", ui_text("LoRA({0})와 모델({1})의 아키텍처가 다릅니다 — 다른 모델용 LoRA입니다",
                                                      lora_arch, arch))
    try:
        alpha = float(_kv(lora, "adapter.lora.alpha", 0.0) or 0.0)
    except (TypeError, ValueError):
        alpha = 0.0

    base_t = {t.name: t for t in base.tensors}
    pairs: Dict[str, Tuple[str, str, bool, float]] = {}
    ranks = []
    for target, ab in _lora_pairs(lora).items():
        bt = base_t.get(target)
        if bt is None:
            raise LoraMergeError("target_missing", ui_text("LoRA 대상 가중치가 모델에 없습니다: {0}", target))
        bshape, ashape, bbshape = _np_shape(bt), _np_shape(ab["a"]), _np_shape(ab["b"])
        mismatch = LoraMergeError("shape_mismatch", ui_text(
            "LoRA 모양이 모델과 맞지 않습니다: {0} — 다른 모델(크기)용 LoRA입니다", target))
        if len(bshape) != 2 or len(ashape) != 2 or len(bbshape) != 2:
            raise mismatch
        rank = bbshape[1]
        if ashape[0] != rank:
            raise mismatch
        # a (r, n_in)·b (n_out, r) → B·A = (n_out, n_in); 임베딩류는 전치로 저장돼 (B·A)ᵀ가 맞는다
        if (bbshape[0], ashape[1]) == bshape:
            transposed = False
        elif (ashape[1], bbshape[0]) == bshape:
            transposed = True
        else:
            raise mismatch
        ranks.append(rank)
        # llama.cpp 런타임(llama_adapter_lora_weight::get_scale)·llama-export-lora와 같은 식
        s = scale * alpha / rank if (alpha and rank) else scale
        pairs[target] = (ab["a"].name, ab["b"].name, transposed, s)

    ordered = tuple(t.name for t in base.tensors if t.name in pairs)
    data_start = min((int(t.data_offset) for t in base.tensors), default=0)
    out_bytes = data_start + _HEADER_SLACK
    upgraded = 0
    for t in base.tensors:
        if t.name in pairs:
            ot = _out_type(t.tensor_type, T)
            upgraded += ot != t.tensor_type
            out_bytes += _align(_nbytes(int(t.n_elements), ot, gguf_mod))
        else:
            out_bytes += _align(int(t.n_bytes))
    first = pairs[ordered[0]][3] if ordered else scale
    return MergePlan(base_path=base_path, lora_path=lora_path, scale=scale, scale_eff=first, alpha=alpha,
                     rank=max(ranks) if ranks else 0, arch=arch, targets=ordered, n_tensors=len(base.tensors),
                     out_bytes=out_bytes, upgraded=upgraded, pairs=pairs)


# ──────────────────────────────────────────────────────────────
# 병합
# ──────────────────────────────────────────────────────────────
def _copy_kv(reader, writer, value_type_enum) -> None:
    """베이스 KV를 그대로 옮긴다 — general.architecture·GGUF.*는 Writer가 쓰고, 옛 표식(베이스가 합친 모델이면)은 버린다."""
    for f in reader.fields.values():
        if f.name == "general.architecture" or f.name.startswith("GGUF.") or f.name.startswith(MARK):
            continue
        vtype = f.types[0]
        sub = f.types[-1] if vtype == value_type_enum.ARRAY else None
        writer.add_key_value(f.name, f.contents(), vtype, sub_type=sub)


def _add_marks(writer, plan: MergePlan) -> None:
    """표식 KV — merge_state가 지금 모델·LoRA와 대조하는 근거(파일명·크기·scale)와 기록용 정보."""
    writer.add_string(MARK + "base_name", os.path.basename(plan.base_path))
    writer.add_uint64(MARK + "base_size", os.path.getsize(plan.base_path))
    writer.add_string(MARK + "lora_name", os.path.basename(plan.lora_path))
    writer.add_uint64(MARK + "lora_size", os.path.getsize(plan.lora_path))
    writer.add_string(MARK + "base_sample", _content_sample(plan.base_path))
    writer.add_string(MARK + "lora_sample", _content_sample(plan.lora_path))
    writer.add_float32(MARK + "scale", float(plan.scale))
    writer.add_float32(MARK + "alpha", float(plan.alpha))
    writer.add_uint32(MARK + "rank", int(plan.rank))
    writer.add_uint32(MARK + "targets", len(plan.targets))
    writer.add_uint32(MARK + "upgraded", int(plan.upgraded))
    writer.add_string(MARK + "created", datetime.datetime.now().astimezone().isoformat(timespec="seconds"))
    writer.add_string(MARK + "server_version", str(__version__))


def _verify_written(part_path: str, base_reader) -> None:
    """다 쓴 파일을 다시 열어 텐서 이름·순서가 베이스와 같은지 본다 — 깨진 파일이 최종 이름을 얻지 않게."""
    from gguf import GGUFReader
    out = GGUFReader(part_path)
    if [t.name for t in out.tensors] != [t.name for t in base_reader.tensors]:
        raise LoraMergeError("verify_failed", ui_text("합친 파일 검증 실패 — 텐서 목록이 모델과 다릅니다"))
    if not _kv(out, MARK + "base_name"):
        raise LoraMergeError("verify_failed", ui_text("합친 파일 검증 실패 — 표식이 없습니다"))


def _in_use_text():
    """합친 모델 파일을 다른 프로그램(보통 텐서 병렬로 켠 서버)이 열어 두어 바꿀 수 없을 때의 안내(ui_text)."""
    return ui_text("합친 모델 파일을 지금 쓰고 있어 다시 만들 수 없습니다 — 서버가 켜져 있으면 홈에서 [중지]를 누른 뒤 다시 만드세요")


def _require_replaceable(out: str) -> None:
    """이미 있는 합친 파일을 나중에 새 파일로 바꿀 수 있는지 먼저 본다 — 못 바꾸면 LoraMergeError("in_use").

    Windows는 다른 프로세스가 연 파일(텐서 병렬로 켠 서버가 쓰는 합친 모델)을 바꾸거나 지우지 못한다 — 예전에는 몇 분을 다 합친
    뒤 마지막 교체(os.replace)에서 실패하고 만든 파일을 버렸다(점검 2026-11-17 S-16). 제 이름으로 이름 바꾸기를 해 보면 열린
    파일은 같은 까닭(공유 위반)으로 바로 실패한다 — 파일은 그대로다. 다른 OS는 열린 파일도 바꿀 수 있어 늘 통과한다.
    """
    if not os.path.isfile(out):
        return
    try:
        os.rename(out, out)
    except OSError as e:
        raise LoraMergeError("in_use", _in_use_text()) from e


def merge(base_path: str, lora_path: str, out_path: Optional[str] = None, scale: float = LORA_SCALE, *,
          progress: Optional[ProgressFn] = None, cancelled: Optional[Callable[[], bool]] = None) -> MergeResult:
    """LoRA를 베이스에 더한 GGUF를 만든다 — <out>.part에 텐서 단위로 스트리밍한 뒤 검증·교체.

    대상 텐서: 역양자화 → + s·B·A → 되묶기(_out_type). 그 밖은 바이트 복사. 메모리는 텐서 하나분이다.
    progress(done, total, index, count, name)는 텐서마다, cancelled()는 텐서 경계마다 본다(참이면 InterruptedError, .part 삭제).
    실패·취소면 .part를 지우고 예외를 그대로 올린다. 돌려주는 MergeResult.path는 최종 파일.
    """
    gguf_mod = _gguf()
    from gguf import GGUFReader, GGUFWriter, quants
    from gguf.constants import GGMLQuantizationType as T, GGUFValueType

    plan = plan_merge(base_path, lora_path, scale)
    out = out_path or merged_path(base_path, lora_path)
    part = out + ".part"
    os.makedirs(os.path.dirname(out), exist_ok=True)
    _require_replaceable(out)             # 서버가 쓰는 중인 합친 모델은 끝에서 못 바꾼다 — 몇 분 합치기 전에 먼저 본다
    if os.path.exists(part):
        os.remove(part)
    free = _free_bytes(os.path.dirname(out))
    if free is not None and plan.out_bytes + DISK_MARGIN > free:
        raise LoraMergeError("disk_full", ui_text("저장 공간 부족 — {0} 필요, {1} 남음",
                                                  human_bytes(plan.out_bytes), human_bytes(free)))

    t0 = time.monotonic()
    base = GGUFReader(base_path)              # 데이터(memmap)·KV 전체 복사가 필요하므로 여기서는 gguf-py 리더
    lora_t = {t.name: t for t in GGUFReader(lora_path).tensors}
    writer = GGUFWriter(part, plan.arch)
    try:
        _copy_kv(base, writer, GGUFValueType)
        _add_marks(writer, plan)

        # 1) 텐서 정보(모양·타입·바이트) — 대상은 되묶기 타입 기준, 나머지는 그대로
        entries = []   # (tensor, out_type|None, nbytes)
        for t in base.tensors:
            if t.name in plan.pairs:
                ot = _out_type(t.tensor_type, T)
                nbytes = _nbytes(int(t.n_elements), ot, gguf_mod)
                if ot.name in ("F32", "F16"):
                    writer.add_tensor_info(t.name, _np_shape(t), np.dtype(np.float32 if ot.name == "F32" else np.float16),
                                           nbytes)
                else:
                    writer.add_tensor_info(t.name, quants.quant_shape_to_byte_shape(_np_shape(t), ot), np.dtype(np.uint8),
                                           nbytes, ot)
                entries.append((t, ot, nbytes))
            else:
                writer.add_tensor_info(t.name, t.data.shape, t.data.dtype, t.data.nbytes, t.tensor_type)
                entries.append((t, None, int(t.data.nbytes)))
        writer.write_header_to_file()
        writer.write_kv_data_to_file()
        writer.write_ti_data_to_file()

        # 2) 데이터 — 텐서마다 취소 확인·진행 보고
        total = sum(n for _, _, n in entries)
        done = 0
        count = len(entries)
        for i, (t, ot, nbytes) in enumerate(entries):
            if cancelled is not None and cancelled():
                raise InterruptedError("lora merge cancelled")
            if ot is None:
                data = t.data
            else:
                a_name, b_name, transposed, s = plan.pairs[t.name]
                delta = _dequant(lora_t[b_name], quants) @ _dequant(lora_t[a_name], quants)
                if transposed:
                    delta = delta.T
                data = _quantize(_dequant(t, quants) + np.float32(s) * delta, ot, quants)
            writer.write_tensor_data(data)
            done += nbytes
            if progress is not None:
                progress(done, total, i + 1, count, t.name)
        writer.close()
        _verify_written(part, base)
        try:
            os.replace(part, out)
        except PermissionError as e:
            # 합치는 동안 서버가 옛 합친 모델을 열었다(시작할 때는 비어 있었다) — 원문 대신 까닭과 할 일로 알린다
            raise LoraMergeError("in_use", _in_use_text()) from e
    except BaseException:
        try:
            writer.close()
        except Exception:
            pass
        try:
            if os.path.exists(part):
                os.remove(part)
        except OSError:
            pass
        raise
    return MergeResult(path=out, size_bytes=os.path.getsize(out), targets=len(plan.targets), upgraded=plan.upgraded,
                       seconds=time.monotonic() - t0)


# ──────────────────────────────────────────────────────────────
# 상태
# ──────────────────────────────────────────────────────────────
def inspect_merged(path: str) -> Optional[MergedInfo]:
    """합친 파일의 표식 KV(_read_header — 큰 배열 건너뜀) — 없거나(평범한 모델) 못 읽으면 None."""
    try:
        _gguf()
        r = _read_header(path)
    except Exception:
        return None
    base_name = _kv(r, MARK + "base_name")
    if not base_name:
        return None

    def _int(key):
        try:
            return int(_kv(r, key, 0) or 0)
        except (TypeError, ValueError):
            return 0

    def _float(key):
        try:
            return float(_kv(r, key, 0.0) or 0.0)
        except (TypeError, ValueError):
            return 0.0

    try:
        size = os.path.getsize(path)
    except OSError:
        size = 0
    return MergedInfo(path=path, size_bytes=size, base_name=str(base_name), base_size=_int(MARK + "base_size"),
                      lora_name=str(_kv(r, MARK + "lora_name", "") or ""), lora_size=_int(MARK + "lora_size"),
                      scale=_float(MARK + "scale"), alpha=_float(MARK + "alpha"), rank=_int(MARK + "rank"),
                      targets=_int(MARK + "targets"), upgraded=_int(MARK + "upgraded"),
                      created=str(_kv(r, MARK + "created", "") or ""),
                      server_version=str(_kv(r, MARK + "server_version", "") or ""),
                      base_sample=str(_kv(r, MARK + "base_sample", "") or ""),
                      lora_sample=str(_kv(r, MARK + "lora_sample", "") or ""))


def merge_state(base_path: str, lora_path: str, scale: float = LORA_SCALE) -> MergeState:
    """지금 모델·LoRA·scale에 맞는 합친 파일이 있는가 — 파일명·크기·scale을 표식과 대조한다(mtime은 복사·이동으로 바뀌어 안 본다).
    이름·크기가 같아도 내용 표본(base_sample·lora_sample 표식 — 있을 때만)이 다르면 stale이다 — 같은 이름으로 다시 학습한 LoRA를
    옛 합친 모델과 '맞음'으로 보지 않게(점검 2026-11-17 S-16)."""
    path = merged_path(base_path, lora_path)
    if not os.path.isfile(path):
        return MergeState("missing", path)
    info = inspect_merged(path)
    if info is None:
        return MergeState("broken", path, _size_or_zero(path))
    try:
        same = (info.base_name == os.path.basename(base_path) and info.base_size == os.path.getsize(base_path)
                and info.lora_name == os.path.basename(lora_path) and info.lora_size == os.path.getsize(lora_path)
                and abs(info.scale - float(scale)) < 1e-6
                and (not info.lora_sample or info.lora_sample == _content_sample(lora_path))
                and (not info.base_sample or info.base_sample == _content_sample(base_path)))
    except OSError:
        same = False
    return MergeState("ok" if same else "stale", path, info.size_bytes, info)


def _size_or_zero(path: str) -> int:
    """파일 크기 — 못 재면 0."""
    try:
        return os.path.getsize(path)
    except OSError:
        return 0
