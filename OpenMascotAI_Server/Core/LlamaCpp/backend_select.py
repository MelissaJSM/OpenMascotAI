# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/backend_select.py
# 기동 시 어떤 llama.cpp 백엔드(Vulkan/CUDA)를 쓸지 정하고(decide → select_backend), 자식 프로세스의
# GPU 가시성 env(GGML_VK_VISIBLE_DEVICES / CUDA_VISIBLE_DEVICES)를 조립한다(apply_backend_env).
# 호출처: manager/supervisor_launch.py(LLM·ASR 기동, CUDA 실패 시 fallback_to_vulkan)·manager/concept_gen.py.
# EN: Chooses the launch backend from the setting (auto/vulkan/cuda), the selected GPUs and what is installed,
#     and builds the GPU-visibility environment for the child process. Pure decision (select_backend) plus a
#     resolve-injected wrapper (decide). Used by the manager's LLM/ASR launcher and concept generator.
# ──────────────────────────────────────────────────────────────────────────────
"""llama-server 기동 백엔드 결정 — 설정(auto/vulkan/cuda)·선택 GPU·설치 상태 → BackendDecision.

결정 자체는 순수 함수다(파일시스템 접근은 decide()가 주입받은 resolve로만).
supervisor(LLM·ASR)와 concept_gen이 같은 결정과 visibility_env를 쓴다 (스펙 2026-09-07 §4).
"""
import os
from dataclasses import dataclass
from typing import Callable, Dict, List, Optional, Tuple

from Core.hardware.nvidia_driver import is_nvidia
from Core.LlamaCpp import backends, gpu_config
from Core.LlamaCpp.backends import Backend
from Core.LlamaCpp.binaries import ServerBinary
from Core.runtime.ui_text import exc_text, ui_text

# 백엔드별 GPU 가시성 환경변수 이름 — 재시도(폴백) 시 이전 백엔드의 값이 남지 않도록
# 호출자가 두 키를 모두 지운 뒤 새 결정의 visibility_env()를 적용한다.
VISIBILITY_KEYS: Tuple[str, ...] = ("GGML_VK_VISIBLE_DEVICES", "CUDA_VISIBLE_DEVICES")

# 준비 실패 사유를 상태 라벨에 실을 때의 글자 상한(_brief) — 라벨 한 줄에 들어갈 길이.
_BRIEF_LIMIT = 120


@dataclass(frozen=True)
class BackendDecision:
    """기동 백엔드 결정 결과. error가 비어 있지 않으면 기동하지 말아야 하고, fallback_allowed면 CUDA 기동
    실패 시 fallback_to_vulkan으로 한 번 더 시도한다. reason은 상태 표시용(ui_text)."""
    backend: Backend
    binary: Optional[ServerBinary]          # 기동에 쓸 바이너리 (error가 있으면 None일 수 있다)
    reason: str                             # "자동" | "설정" | "CUDA 미설치" | "비NVIDIA GPU 포함" | "GPU UUID 없음" | "선택 GPU 없음" | "이 OS는 Vulkan만 지원" | "CUDA 실패로 폴백: ..." (ui_text — 페이로드에 reason_i18n)
    fallback_allowed: bool = False          # 자동 모드 CUDA일 때만 True — 기동 실패 시 Vulkan 1회 재시도
    error: str = ""                         # 비어 있지 않으면 기동 불가
    vulkan_binary: Optional[ServerBinary] = None   # 폴백용 Vulkan 바이너리 (설치돼 있으면)
    gpus: tuple = ()                        # 해석된 선택 GPU (분할 모드 판정 등에 재파싱 없이 쓴다)

    @property
    def label(self) -> str:
        """표시용 백엔드 이름("Vulkan"/"CUDA 13.4") — CUDA는 설치본의 실제 소수 버전, 설치본이 없으면 줄("CUDA 13.x")."""
        return self.backend.label


def _brief(message: Optional[str], limit: int = _BRIEF_LIMIT) -> str:
    """예외 메시지를 상태 라벨에 실을 수 있게 첫 줄·limit자로 줄인다 (안내문 여러 줄 방지)."""
    lines = str(message or "").strip().splitlines()
    return lines[0].strip()[:limit] if lines else ""


def _error_reason(e: BaseException) -> str:
    """준비 실패 예외 → "예외이름: 메시지". 메시지가 ui_text(binaries.py 안내문)면 중첩 인자로 실어 웹이 번역한다."""
    return ui_text("{0}: {1}", type(e).__name__, exc_text(e))


def _resolve_csv(gpu_index_csv: str, all_gpus: List[dict]) -> List[dict]:
    """GPU_INDEX CSV 해석의 단일 진입점 — 순서 보존, 중복 제거(첫 등장), 없는 인덱스 무시.

    선택 판정(select_backend)과 가시성 env가 같은 목록을 봐야 "CUDA 자격 있음"과
    "CUDA env를 만들 수 있음"이 어긋나지 않는다.
    """
    by_id = {int(g.get("gpu_id")): g for g in (all_gpus or []) if g.get("gpu_id") is not None}
    resolved: List[dict] = []
    seen = set()
    for token in str(gpu_index_csv or "").split(","):
        token = token.strip()
        if not token.isdecimal():
            continue
        index = int(token)
        if index in by_id and index not in seen:
            seen.add(index)
            resolved.append(by_id[index])
    return resolved


def selected_gpus(gpu_index_csv: str, all_gpus: List[dict]) -> List[dict]:
    """LLM.GPU_INDEX CSV 순서대로 gpu_info dict를 고른다 (없는 인덱스·중복은 제외)."""
    return _resolve_csv(gpu_index_csv, all_gpus)


def select_backend(setting: str, gpus: List[dict], installed: Dict[str, Optional[ServerBinary]],
                   system: str, errors: Optional[Dict[str, str]] = None) -> BackendDecision:
    """설정이 vulkan이면 Vulkan, cuda면 CUDA(미설치·비NVIDIA·UUID 없음은 error로 기동 불가), auto면
    CUDA 설치·선택 GPU 전부 NVIDIA·UUID 보유일 때만 CUDA(Vulkan 폴백 허용) 아니면 사유를 남기고 Vulkan.
    결정 규칙(스펙 §4-1). gpus는 선택된 GPU만, installed는 {"vulkan": bin|None, "cuda": bin|None}.

    errors는 decide()가 모은 백엔드별 준비 실패 사유 — Vulkan 오류는 error에,
    CUDA 오류는 "CUDA 미설치" 사유에만 덧붙인다(그 외 경로에서는 사유를 어지럽히지 않는다).
    """
    errors = errors or {}
    vulkan_bin = installed.get("vulkan")
    cuda_bin = installed.get("cuda")
    setting = gpu_config.normalize_backend(setting)
    gpus = list(gpus or [])
    selected = tuple(gpus)
    non_nvidia = [g for g in gpus if not is_nvidia(g)]
    no_uuid = [g for g in gpus if not g.get("gpu_uuid")]

    def _vulkan(reason: str) -> BackendDecision:
        """Vulkan 결정을 만든다. Vulkan 바이너리가 없으면 준비 실패 사유(또는 다운로드 안내)를 error에 싣는다."""
        error = ""
        if vulkan_bin is None:
            error = ui_text("Vulkan 바이너리 준비 실패 — {0}", errors.get("vulkan") or ui_text(
                "다운로드 탭 → 필수 파일에서 '대화 엔진 (모든 그래픽카드)'을 받으세요"))
        return BackendDecision(backends.VULKAN, vulkan_bin, reason, False, error, vulkan_bin,
                               selected)

    def _cuda(backend: Backend, binary: Optional[ServerBinary], reason: str,
              fallback_allowed: bool = False, error: str = "") -> BackendDecision:
        """CUDA 결정을 만든다. 폴백용 Vulkan 바이너리와 선택 GPU를 함께 실어 재시도 때 재해석하지 않게 한다."""
        return BackendDecision(backend, binary, reason, fallback_allowed, error, vulkan_bin,
                               selected)

    if system != "Windows":
        return _vulkan(ui_text("이 OS는 Vulkan만 지원"))
    if setting == "vulkan":
        return _vulkan(ui_text("설정"))

    if setting == "cuda":
        if cuda_bin is None:
            detail = _brief(errors.get("cuda"))
            return _cuda(backends.newest_cuda(), None, ui_text("설정"), False,
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 '대화 엔진 (NVIDIA 전용, 선택)'을 받으세요 ({0})",
                                 detail) if detail else
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 '대화 엔진 (NVIDIA 전용, 선택)'을 받으세요"))
        if non_nvidia:
            names = ", ".join(str(g.get("gpu_name")) for g in gpus)
            return _cuda(cuda_bin.backend, cuda_bin, ui_text("설정"), False,
                         ui_text("CUDA는 NVIDIA GPU만 사용할 수 있습니다. 선택 GPU: {0}", names))
        if no_uuid:
            # CUDA_VISIBLE_DEVICES는 UUID로만 지정한다 — 여기서 막지 않으면 기동 직전에
            # visibility_env가 터진다(자격 조건 = env 생성 가능 조건).
            names = ", ".join(str(g.get("gpu_name")) for g in no_uuid)
            return _cuda(cuda_bin.backend, cuda_bin, ui_text("설정"), False,
                         ui_text("CUDA는 GPU UUID가 있어야 지정할 수 있습니다. UUID 없는 GPU: {0}", names))
        return _cuda(cuda_bin.backend, cuda_bin, ui_text("설정"))

    # auto — 조건을 하나라도 못 채우면 사유를 남기고 Vulkan으로 간다
    if cuda_bin is None:
        detail = _brief(errors.get("cuda"))
        return _vulkan(ui_text("CUDA 미설치 ({0})", detail) if detail else ui_text("CUDA 미설치"))
    if not gpus:
        return _vulkan(ui_text("선택 GPU 없음"))
    if non_nvidia:
        return _vulkan(ui_text("비NVIDIA GPU 포함"))
    if no_uuid:
        return _vulkan(ui_text("GPU UUID 없음"))
    return _cuda(cuda_bin.backend, cuda_bin, ui_text("자동"), True)


def fallback_to_vulkan(decision: BackendDecision, cause: str) -> BackendDecision:
    """CUDA 기동 실패 후 Vulkan 재시도용 결정. 결정이 들고 있던 Vulkan 바이너리를 쓴다."""
    vulkan_bin = decision.vulkan_binary
    error = "" if vulkan_bin is not None else ui_text("CUDA 기동에 실패했고 Vulkan 바이너리가 없어 폴백할 수 없습니다")
    return BackendDecision(backends.VULKAN, vulkan_bin, ui_text("CUDA 실패로 폴백: {0}", cause),
                           False, error, vulkan_bin, decision.gpus)


def visibility_env(decision: BackendDecision, gpu_index_csv: str,
                   all_gpus: List[dict]) -> Dict[str, str]:
    """GPU 가시성 env. Vulkan은 인덱스 CSV 그대로, CUDA는 UUID 목록(선택 순서 고정).

    CSV가 비었거나 CUDA에서 해석되는 장치가 하나도 없으면 빈 dict를 준다 — 제한을
    걸지 않아 llama-server가 모든 장치를 본다. 빈 CUDA_VISIBLE_DEVICES는 "장치 없음"이라
    기동이 실패하므로 키 자체를 두지 않는다.
    """
    csv = str(gpu_index_csv or "").strip()
    if not csv:
        return {}
    if decision.backend.name != "cuda":
        return {"GGML_VK_VISIBLE_DEVICES": csv}
    gpus = _resolve_csv(csv, all_gpus)
    if not gpus:
        return {}
    uuids = []
    for gpu in gpus:
        uuid = gpu.get("gpu_uuid")
        if not uuid:
            raise ValueError(ui_text("gpu_id={0}({1})에 UUID가 없어 CUDA로 지정할 수 없습니다",
                                     gpu.get("gpu_id"), gpu.get("gpu_name")))
        uuids.append(f"GPU-{uuid}")
    return {"CUDA_VISIBLE_DEVICES": ",".join(uuids)}


def apply_backend_env(base_env: Dict[str, str], decision: BackendDecision, gpu_index_csv: str,
                      all_gpus: List[dict], server_bin: ServerBinary) -> Dict[str, str]:
    """기동 env 조립: 사본 → 가시성 키 제거 → visibility_env → 바이너리 env(LD_LIBRARY_PATH 등) 앞에 붙임.

    LLM·ASR·컨셉 생성이 같은 조립 규칙을 쓴다. visibility_env의 ValueError는 그대로
    전파한다 — 호출자가 정책(경고 후 계속 / 실패)을 정한다. base_env는 바꾸지 않는다.
    """
    env = dict(base_env)
    for key in VISIBILITY_KEYS:
        env.pop(key, None)
    env.update(visibility_env(decision, gpu_index_csv, all_gpus))
    for key, value in (server_bin.env if server_bin is not None else {}).items():
        prev = env.get(key, "")
        env[key] = value + (os.pathsep + prev if prev else "")
    return env


def decide(base_dir: str, system: str, setting: str, gpu_index_csv: str, all_gpus: List[dict],
           resolve: Callable[..., ServerBinary]) -> BackendDecision:
    """설치 바이너리를 준비(resolve)한 뒤 select_backend를 적용한다.

    resolve는 binaries.resolve_server_binary(또는 테스트 대역)로, 필요하면 아카이브를
    해제하고 구버전을 정리한다 — 즉 이 함수는 순수 조회가 아니라 **기동 경로에서만**
    부를 동작이다(상태 표시용으로 부르지 말 것).
    설정이 vulkan이면 CUDA는 아예 건드리지 않는다(사용자가 끈 백엔드의 아카이브를
    해제·정리하지 않는다). CUDA는 높은 줄(13 → 12)부터 첫 설치본을 쓰며 — 줄 안에서는 소수
    버전과 무관하게 최고 빌드이고 결정의 백엔드는 resolve가 찾은 소수 버전("CUDA 13.3")이다 —
    FileNotFoundError는 미설치, 그 외 예외는 사유로 기록한다.
    """
    setting = gpu_config.normalize_backend(setting)
    gpus = selected_gpus(gpu_index_csv, all_gpus)
    if not backends.VULKAN.supported(system):
        return BackendDecision(backends.VULKAN, None, ui_text("지원하지 않는 OS"), False,
                               ui_text("지원하지 않는 OS: {0} (Windows/Linux만 지원합니다)", system),
                               None, tuple(gpus))

    installed: Dict[str, Optional[ServerBinary]] = {"vulkan": None, "cuda": None}
    errors: Dict[str, str] = {}
    try:
        installed["vulkan"] = resolve(base_dir, system, backend=backends.VULKAN)
    except Exception as e:      # FileNotFoundError 포함 — 메시지를 결정 오류에 싣는다(템플릿 보존)
        errors["vulkan"] = _error_reason(e)

    if setting != "vulkan":
        for backend in backends.cuda_backends(system):
            try:
                installed["cuda"] = resolve(base_dir, system, backend=backend)
                break
            except FileNotFoundError:
                continue
            except Exception as e:
                errors["cuda"] = _error_reason(e)
                continue
    return select_backend(setting, gpus, installed, system, errors)
