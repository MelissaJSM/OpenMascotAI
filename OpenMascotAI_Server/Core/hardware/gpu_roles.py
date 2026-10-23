# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/gpu_roles.py
# 어느 GPU를 어떤 기능(LLM·TTS·감정분석·ASR)이 쓰는지 — 설정값만으로 계산하는
# 순수 모듈(스펙 2026-09-09 서버 그래픽카드 §3-2). 실제 자식 프로세스가 잡은
# 장치를 묻지 않는다: 지정 인덱스(0 이상)는 그 GPU, 자동(-1)은 GPU가 1장일 때만
# 그 GPU에 확정하고 2장 이상이면 auto 목록으로 따로 낸다(틀린 GPU에 붙이지 않는다).
# 태그 문자열은 클라이언트가 가공 없이 그대로 잇는다.
# 호출처: Core/server/gpu_report.py(requests_from_config → assign_roles, 클라 GPU 카드용)와
# Core/hardware/vram_estimate.py(role_requests → assign_roles, 예상 VRAM 배정).
# EN: Pure mapping from config values to "which GPU hosts which role" (LLM/TTS/emotion/ASR).
#     Explicit indices bind to that GPU; auto (-1) binds only when there is a single GPU, otherwise
#     it is reported separately. Used by server/gpu_report.py and hardware/vram_estimate.py.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Any, Dict, List, Optional, Tuple

from Core.runtime.ui_text import ui_str

ROLE_LLM = "LLM"
ROLE_TTS = "TTS"
ROLE_EMOTION = ui_str("감정분석")     # 값은 한국어 그대로(식별자) — 캐릭터 앱 GPU 카드는 이 값과 견줘 쉬운 이름으로 바꿔 보이고(Layout/GpuCardFormat), 메모 문구는 vram_estimate._ROLE_NAMES
ROLE_ASR = "ASR"
ROLE_ORDER = (ROLE_LLM, ROLE_TTS, ROLE_EMOTION, ROLE_ASR)

Request = Tuple[str, Optional[int]]   # (역할, 지정 gpu_id / None=자동)


def _parse_csv(csv: Any) -> List[int]:
    """LLM.GPU_INDEX CSV → 순서 보존·중복 제거·비정수/음수 무시
    (backend_select._resolve_csv와 같은 규칙)."""
    seen: List[int] = []
    for token in str(csv or "").split(","):
        token = token.strip()
        if not token.isdigit():
            continue
        idx = int(token)
        if idx in seen:
            continue
        seen.append(idx)
    return seen


def _explicit(idx: Any) -> Optional[int]:
    """지정 인덱스(0 이상)면 그 값, 자동(-1)·비정수는 None."""
    try:
        i = int(idx)
    except (TypeError, ValueError):
        return None
    return i if i >= 0 else None


def role_requests(llm_csv: Any, tts_mode: Any, tts_idx: Any, filter_gpu: Any, filter_idx: Any,
                  asr_on: Any, asr_idx: Any, provider_mode: Any = "local") -> List[Request]:
    """설정값 → (역할, 지정 인덱스) 목록. 꺼진 기능(TTS_MODE≠1, FILTER_USE_GPU False,
    ASR_ENABLED False)은 GPU를 안 쓰므로 빠진다.
    API 모드(provider_mode='api')는 LLM이 GPU를 안 쓰므로 LLM 태그가 빠진다."""
    out: List[Request] = [] if str(provider_mode) == "api" else [(ROLE_LLM, i) for i in _parse_csv(llm_csv)]
    if _explicit(tts_mode) == 1:
        out.append((ROLE_TTS, _explicit(tts_idx)))
    if bool(filter_gpu):
        out.append((ROLE_EMOTION, _explicit(filter_idx)))
    if bool(asr_on):
        out.append((ROLE_ASR, _explicit(asr_idx)))
    return out


def requests_from_config(cfg) -> List[Request]:
    """server_config 모듈(또는 같은 모양의 객체)에서 role_requests 인자를 뽑는다."""
    return role_requests(
        llm_csv=getattr(cfg.LLM, "GPU_INDEX", ""),
        tts_mode=getattr(cfg.TTS, "TTS_MODE", 0),
        tts_idx=getattr(cfg.TTS, "TTS_GPU_INDEX", -1),
        filter_gpu=getattr(cfg.FILTER, "FILTER_USE_GPU", False),
        filter_idx=getattr(cfg.FILTER, "FILTER_GPU_INDEX", -1),
        asr_on=getattr(cfg.ASR, "ASR_ENABLED", False),
        asr_idx=getattr(cfg.ASR, "ASR_GPU_INDEX", -1),
        provider_mode=getattr(cfg.LLM, "PROVIDER_MODE", "local"))


def assign_roles(requests: List[Request], gpu_ids: List[int]) -> Tuple[Dict[int, List[str]], List[str]]:
    """→ ({gpu_id: [태그...]} (모든 gpu_id 키 존재), 자동인데 확정 못 한 태그 목록).
    태그 순서는 ROLE_ORDER 고정, 같은 GPU에 같은 역할은 한 번만. 목록에 없는
    지정 인덱스는 버린다(기동 쪽이 이미 경고했다)."""
    by_gpu: Dict[int, set] = {g: set() for g in gpu_ids}
    auto: set = set()
    for role, idx in requests:
        if idx is None:
            if len(gpu_ids) == 1:
                by_gpu[gpu_ids[0]].add(role)
            else:
                auto.add(role)
        elif idx in by_gpu:
            by_gpu[idx].add(role)
    ordered = {g: [r for r in ROLE_ORDER if r in roles] for g, roles in by_gpu.items()}
    return ordered, [r for r in ROLE_ORDER if r in auto]
