"""'자동 선택'용: 선택한 폴더에서 코어 모델/mmproj/LoRA/MTP GGUF를 규칙 기반으로 찾는다.

네 파일은 모두 같은 폴더에 두고, 파일명으로 구분한다 (우선순위 mmproj → mtp → lora).
  - mmproj: 파일명에 'mmproj'가 포함된 *.gguf (비전 프로젝터)
  - mtp   : 파일명에 'mtp'가 포함된 *.gguf (MTP draft 모델 — Gemma4류 분리형)
  - lora  : 파일명에 'lora'가 포함된 *.gguf (예: *.lora.gguf)
  - core  : 위 셋으로 분류되지 않은 나머지 *.gguf (언어 모델 본체)

llama.cpp(llama-server)는 LoRA를 GGUF로만 적용하므로, lora GGUF가 없으면 lora는 미탐지(None).
Qwen류는 MTP가 베이스에 통합되어 별도 파일이 없다 — mtp 미탐지(None)가 정상이다.
"""
import glob
import os
from typing import Dict, Optional

from Core.LlamaCpp.mmproj import find_mmproj_file


def _is_lora_name(name: str) -> bool:
    return "lora" in name.lower()


def _is_mtp_name(name: str) -> bool:
    return "mtp" in name.lower()


def _is_mmproj_name(name: str) -> bool:
    return "mmproj" in name.lower()


def _find_mtp_gguf(folder: str) -> Optional[str]:
    """같은 폴더에서 파일명에 'mtp'가 포함된 *.gguf를 찾는다 (mmproj 우선 — 제외)."""
    candidates = sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if _is_mtp_name(os.path.basename(f)) and not _is_mmproj_name(os.path.basename(f))
    )
    return candidates[0] if candidates else None


def _find_lora_gguf(folder: str) -> Optional[str]:
    """같은 폴더에서 파일명에 'lora'가 포함된 *.gguf를 찾는다 (mtp 우선 — 제외)."""
    candidates = sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if _is_lora_name(os.path.basename(f)) and not _is_mtp_name(os.path.basename(f))
    )
    return candidates[0] if candidates else None


def resolve_model_folder(folder: str) -> Dict[str, Optional[str]]:
    """폴더에서 코어/mmproj/lora/mtp GGUF 경로를 배정해 dict로 반환한다.

    Returns:
        {"model_dir", "model_file", "mmproj", "lora", "mtp"} — 각 값은 절대경로 또는 None.
    """
    result: Dict[str, Optional[str]] = {
        "model_dir": folder or None,
        "model_file": None,
        "mmproj": None,
        "lora": None,
        "mtp": None,
    }
    if not folder or not os.path.isdir(folder):
        return result

    mmproj = find_mmproj_file(folder)
    mtp = _find_mtp_gguf(folder)
    lora = _find_lora_gguf(folder)

    # 코어 모델: mmproj/mtp/lora로 이미 분류된 GGUF를 제외한 나머지 중 첫 번째
    claimed = {p for p in (mmproj, mtp, lora) if p}
    core_candidates = sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if f not in claimed
        and not _is_lora_name(os.path.basename(f))
        and not _is_mtp_name(os.path.basename(f))
        and not _is_mmproj_name(os.path.basename(f))
    )

    result["mmproj"] = mmproj
    result["mtp"] = mtp
    result["lora"] = lora
    result["model_file"] = core_candidates[0] if core_candidates else None
    return result
