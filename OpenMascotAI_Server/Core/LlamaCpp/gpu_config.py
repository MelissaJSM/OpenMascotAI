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


_VALID_CACHE_TYPES = {"f16", "q8_0", "q4_0"}


def normalize_cache_type(value: Optional[str]) -> str:
    """저장된 캐시 타입 문자열을 검증하고, 비어있거나 알 수 없으면 f16으로 폴백한다."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_CACHE_TYPES else "f16"


_VALID_BACKENDS = {"auto", "vulkan", "cuda"}
_VALID_SPLIT_MODES = {"layer", "row"}


def normalize_backend(value) -> str:
    """LLM.BACKEND 정규화 — 알 수 없는 값은 "auto"."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_BACKENDS else "auto"


def normalize_split_mode(value) -> str:
    """LLM.SPLIT_MODE 정규화 — 알 수 없는 값은 "layer"."""
    normalized = str(value).strip().lower() if value else ""
    return normalized if normalized in _VALID_SPLIT_MODES else "layer"


def effective_split_mode(setting: str, backend_name: str, active_gpu_count: int) -> str:
    """실제로 llama-server에 넘길 --split-mode.

    row(텐서 병렬)는 CUDA + 활성 GPU 2장 이상에서만 — Vulkan은 row 분할(split buffer)
    미구현으로 즉사하므로 layer로 강등한다(스펙 2026-09-07 §4-3).
    호출자는 normalize_split_mode(setting)과 이 결과를 비교해 강등 여부를 로그로 남긴다."""
    if normalize_split_mode(setting) == "row" and backend_name == "cuda" and active_gpu_count >= 2:
        return "row"
    return "layer"
