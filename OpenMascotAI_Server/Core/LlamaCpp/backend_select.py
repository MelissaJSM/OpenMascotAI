"""llama-server 기동 백엔드 결정 — 설정(auto/vulkan/cuda)·선택 GPU·설치 상태 → BackendDecision.

순수 함수만 둔다(파일시스템 접근은 decide()가 주입받은 resolve로만). supervisor(LLM·ASR)와
concept_gen이 같은 결정과 visibility_env를 쓴다 (스펙 2026-09-07 §4).
"""
from dataclasses import dataclass
from typing import Callable, Dict, List, Optional

from Core.hardware.nvidia_driver import is_nvidia
from Core.LlamaCpp import backends
from Core.LlamaCpp.backends import Backend
from Core.LlamaCpp.binaries import ServerBinary


@dataclass(frozen=True)
class BackendDecision:
    backend: Backend
    binary: Optional[ServerBinary]          # 기동에 쓸 바이너리 (error가 있으면 None일 수 있다)
    reason: str                             # "자동" | "설정" | "CUDA 미설치" | "비NVIDIA GPU 포함" | "선택 GPU 없음" | "이 OS는 Vulkan만 지원" | "CUDA 실패로 폴백: ..."
    fallback_allowed: bool = False          # 자동 모드 CUDA일 때만 True — 기동 실패 시 Vulkan 1회 재시도
    error: str = ""                         # 비어 있지 않으면 기동 불가
    vulkan_binary: Optional[ServerBinary] = None   # 폴백용 Vulkan 바이너리 (설치돼 있으면)

    @property
    def label(self) -> str:
        return self.backend.label


def selected_gpus(gpu_index_csv: str, all_gpus: List[dict]) -> List[dict]:
    """LLM.GPU_INDEX CSV 순서대로 gpu_info dict를 고른다 (없는 인덱스는 건너뛴다)."""
    by_id = {int(g.get("gpu_id")): g for g in (all_gpus or []) if g.get("gpu_id") is not None}
    out = []
    for token in str(gpu_index_csv or "").split(","):
        token = token.strip()
        if token.isdigit() and int(token) in by_id:
            out.append(by_id[int(token)])
    return out


def select_backend(setting: str, gpus: List[dict], installed: Dict[str, Optional[ServerBinary]],
                   system: str, errors: Optional[Dict[str, str]] = None) -> BackendDecision:
    """결정 규칙(스펙 §4-1). gpus는 선택된 GPU만, installed는 {"vulkan": bin|None, "cuda": bin|None}.
    errors는 decide()가 모은 백엔드별 준비 실패 사유 — Vulkan 오류는 error에, CUDA 오류는 reason에 덧붙인다."""
    errors = errors or {}
    vulkan_bin = installed.get("vulkan")
    cuda_bin = installed.get("cuda")
    setting = setting if setting in ("auto", "vulkan", "cuda") else "auto"
    non_nvidia = [g for g in gpus if not is_nvidia(g)]

    def _vulkan(reason: str) -> BackendDecision:
        if errors.get("cuda"):
            reason = f"{reason} ({errors['cuda']})"
        error = ""
        if vulkan_bin is None:
            error = "Vulkan 바이너리 준비 실패 — " + (
                errors.get("vulkan") or "라이브러리 탭 → 필수 파일에서 llama.cpp (Vulkan)을 다운로드하세요")
        return BackendDecision(backends.VULKAN, vulkan_bin, reason, False, error, vulkan_bin)

    if system != "Windows":
        return _vulkan("이 OS는 Vulkan만 지원")
    if setting == "vulkan":
        return _vulkan("설정")

    if setting == "cuda":
        if cuda_bin is None:
            detail = f" ({errors['cuda']})" if errors.get("cuda") else ""
            return BackendDecision(backends.newest_cuda(), None, "설정", False,
                                   "CUDA 바이너리가 설치되지 않았습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 받으세요" + detail,
                                   vulkan_bin)
        if non_nvidia:
            names = ", ".join(str(g.get("gpu_name")) for g in gpus)
            return BackendDecision(cuda_bin.backend, cuda_bin, "설정", False,
                                   f"CUDA는 NVIDIA GPU만 사용할 수 있습니다. 선택 GPU: {names}",
                                   vulkan_bin)
        return BackendDecision(cuda_bin.backend, cuda_bin, "설정", False, "", vulkan_bin)

    # auto
    if cuda_bin is None:
        return _vulkan("CUDA 미설치")
    if not gpus:
        return _vulkan("선택 GPU 없음")
    if non_nvidia:
        return _vulkan("비NVIDIA GPU 포함")
    return BackendDecision(cuda_bin.backend, cuda_bin, "자동", True, "", vulkan_bin)


def fallback_to_vulkan(decision: BackendDecision, vulkan_bin: Optional[ServerBinary],
                       cause: str) -> BackendDecision:
    """CUDA 기동 실패 후 Vulkan 재시도용 결정. Vulkan이 없으면 error."""
    error = "" if vulkan_bin is not None else "CUDA 기동에 실패했고 Vulkan 바이너리가 없어 폴백할 수 없습니다"
    return BackendDecision(backends.VULKAN, vulkan_bin, f"CUDA 실패로 폴백: {cause}",
                           False, error, vulkan_bin)


def visibility_env(decision: BackendDecision, gpu_index_csv: str, all_gpus: List[dict]) -> Dict[str, str]:
    """GPU 가시성 env. Vulkan은 인덱스 CSV 그대로, CUDA는 UUID 목록(선택 순서 고정)."""
    csv = str(gpu_index_csv or "").strip()
    if not csv:
        return {}
    if decision.backend.name != "cuda":
        return {"GGML_VK_VISIBLE_DEVICES": csv}
    by_id = {int(g.get("gpu_id")): g for g in (all_gpus or []) if g.get("gpu_id") is not None}
    uuids = []
    for token in csv.split(","):
        token = token.strip()
        if not token.isdigit() or int(token) not in by_id:
            raise ValueError(f"gpu_id={token}가 GPU 목록에 없습니다")
        uuid = by_id[int(token)].get("gpu_uuid")
        if not uuid:
            raise ValueError(f"gpu_id={token}({by_id[int(token)].get('gpu_name')})에 UUID가 없어 CUDA로 지정할 수 없습니다")
        uuids.append(f"GPU-{uuid}")
    return {"CUDA_VISIBLE_DEVICES": ",".join(uuids)}


def decide(base_dir: str, system: str, setting: str, gpu_index_csv: str, all_gpus: List[dict],
           resolve: Callable[..., ServerBinary]) -> BackendDecision:
    """설치 바이너리를 양쪽 다 준비(resolve)한 뒤 select_backend를 적용한다.

    resolve(base_dir, system, backend=...)는 binaries.resolve_server_binary 또는 테스트 대역.
    CUDA는 높은 버전부터 첫 설치본을 쓴다. FileNotFoundError는 미설치, 그 외 예외는 사유로 기록."""
    installed: Dict[str, Optional[ServerBinary]] = {"vulkan": None, "cuda": None}
    errors: Dict[str, str] = {}
    if backends.VULKAN.supported(system):
        try:
            installed["vulkan"] = resolve(base_dir, system, backend=backends.VULKAN)
        except Exception as e:      # FileNotFoundError 포함 — 메시지를 결정 오류에 싣는다
            errors["vulkan"] = str(e)
    for backend in backends.cuda_backends(system):
        try:
            installed["cuda"] = resolve(base_dir, system, backend=backend)
            break
        except FileNotFoundError:
            continue
        except Exception as e:
            errors["cuda"] = str(e)
            continue
    return select_backend(setting, selected_gpus(gpu_index_csv, all_gpus), installed, system, errors)
