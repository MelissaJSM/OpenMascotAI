# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/gpu_config.py
# llama-server 인자로 넘기기 전 설정값 정규화 — 컨텍스트 256 배수 올림, 활성 GPU만 고른 tensor-split,
# 캐시 타입·백엔드·분할 모드 검증과 tensor→layer 강등(옛 row 설정값은 tensor로 읽는다). 순수 함수.
# 호출처: manager/supervisor_launch.py(LLM 기동 인자 조립), backend_select.py(normalize_backend).
# EN: Pure normalizers for llama-server launch settings: context alignment, tensor-split selection for the
#     active GPUs, cache-type/backend/split-mode validation and the tensor→layer downgrade rule (legacy "row"
#     reads as tensor). Called from manager/supervisor_launch.py and LlamaCpp/backend_select.py.
# ──────────────────────────────────────────────────────────────────────────────
"""llama.cpp 실행 인자 구성을 위한 순수 함수 모음."""
from typing import Optional


def align_context(context: int, multiple: int = 256) -> int:
    """컨텍스트 길이를 multiple의 배수로 올림 보정한다."""
    if context % multiple == 0:
        return context
    return ((context // multiple) + 1) * multiple


def select_active_tensor_split(gpu_index_csv: str, gpu_split_csv: str) -> str:
    """
    gpu_index_csv: 활성 GPU 인덱스 CSV (예: "1,2"). GGML_VK_VISIBLE_DEVICES와 동일한 값(Vulkan 열거 인덱스).
    gpu_split_csv: gpu_id 위치별 비율 CSV(장치 수에 따라 5개를 넘을 수 있음) (예: "0,50,50,0,0").
    활성 인덱스에 해당하는 비율만 순서대로 골라 CSV로 반환한다.
    """
    if not gpu_index_csv:
        return ""

    all_splits = [v.strip() for v in gpu_split_csv.split(",")] if gpu_split_csv else []
    target_indices = [int(i.strip()) for i in gpu_index_csv.split(",") if i.strip().isdigit()]

    selected = []
    for idx in target_indices:
        if idx < len(all_splits):
            selected.append(all_splits[idx])
        else:
            selected.append("0")
    return ",".join(selected)


# 웹 LLM 탭 CACHE_QUANT 드롭다운이 내는 값 — llama-server --cache-type-k/v에 그대로 들어간다.
_VALID_CACHE_TYPES = {"f16", "q8_0", "q4_0"}


def normalize_cache_type(value: Optional[str]) -> str:
    """저장된 캐시 타입 문자열을 검증하고, 비어있거나 알 수 없으면 f16으로 폴백한다."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_CACHE_TYPES else "f16"


# LLM.BACKEND / LLM.SPLIT_MODE 허용값(스펙 2026-09-07 CUDA 백엔드 옵션). 그 외는 각각 auto/layer로 폴백.
# 분할 방식은 llama.cpp --split-mode {none,layer,row,tensor} 중 layer·tensor만 쓴다(2026-10-10):
#   · tensor = 가중치·KV를 카드들에 나눠 동시에 계산하는 텐서 병렬(llama.cpp 표기 EXPERIMENTAL, AllReduce 기반).
#   · row(옛 텐서 병렬)는 b10903 CUDA 빌드에서 카드 1장에서도 "device CUDA0 does not support split buffers"로 즉사한다
#     (윈도우 서버 RTX 3090×2 실사례 + 개발 PC 재현) — 저장된 row는 후속 방식인 tensor로 읽는다(_LEGACY_SPLIT_MODES).
_VALID_BACKENDS = {"auto", "vulkan", "cuda"}
_VALID_SPLIT_MODES = {"layer", "tensor"}
_LEGACY_SPLIT_MODES = {"row": "tensor"}


def normalize_backend(value) -> str:
    """LLM.BACKEND 정규화 — 알 수 없는 값은 "auto"."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_BACKENDS else "auto"


def normalize_split_mode(value) -> str:
    """LLM.SPLIT_MODE 정규화 — layer/tensor 그대로, 옛 row는 tensor, 알 수 없는 값은 "layer"."""
    normalized = str(value).strip().lower() if value else ""
    normalized = _LEGACY_SPLIT_MODES.get(normalized, normalized)
    return normalized if normalized in _VALID_SPLIT_MODES else "layer"


def effective_split_mode(setting: str, backend_name: str, active_gpu_count: int) -> str:
    """실제로 llama-server에 넘길 --split-mode.

    tensor(텐서 병렬)는 CUDA + 활성 GPU 2장 이상에서만 — Vulkan 2장 텐서 병렬은 실측이 없어 허용하지 않고,
    1장은 llama.cpp도 권하지 않으므로 layer로 강등한다(스펙 2026-09-07 §4-3의 row 규칙을 tensor가 이어받음).
    호출자는 normalize_split_mode(setting)과 이 결과를 비교해 강등 여부를 로그로 남긴다."""
    if normalize_split_mode(setting) == "tensor" and backend_name == "cuda" and active_gpu_count >= 2:
        return "tensor"
    return "layer"
