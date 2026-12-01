# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/autoselect.py
# 모델 폴더 스캔 — 파일명 규칙으로 코어/mmproj/LoRA/MTP GGUF를 배정하고 드롭다운 항목을 만든다.
# 호출처: manager/routes/system.py(GET /api/models/llm: list_model_folders·describe_model_folder·is_under).
# EN: Scans a model folder and assigns core / mmproj / LoRA / MTP GGUFs by filename convention; builds the
#     entries for the web LLM-model dropdown. Called from manager/routes/system.py (/api/models/llm).
# ──────────────────────────────────────────────────────────────────────────────
"""모델 폴더 스캔: 폴더 안의 코어 모델/mmproj/LoRA/MTP GGUF를 파일명 규칙으로 배정한다.
관리 UI의 모델 드롭다운(GET /api/models/llm)이 이 규칙으로 Models/LLM/ 하위 폴더를 나열한다
(2026-09-02 이전의 '자동 선택' 버튼도 같은 규칙을 썼다).

네 파일은 모두 같은 폴더에 두고, 파일명으로 구분한다 (우선순위 mmproj → mtp → lora).
  - mmproj: 파일명에 'mmproj'가 포함된 *.gguf (비전 프로젝터)
  - mtp   : 파일명에 'mtp'가 포함된 *.gguf (MTP draft 모델 — 분리형. Qwen3.8 27B는 리포에 따로 있다)
  - lora  : 파일명에 'lora'가 포함된 *.gguf (예: *.lora.gguf)
  - core  : 위 셋으로 분류되지 않은 나머지 *.gguf (언어 모델 본체)

llama.cpp(llama-server)는 LoRA를 GGUF로만 적용하므로, lora GGUF가 없으면 lora는 미탐지(None).
MTP 파일이 없는 폴더(MTP를 본체에 통합한 모델이거나 받지 않은 경우)는 mtp 미탐지(None)가 정상이다.
코어 후보가 여럿이면 이름순 첫 번째 — 여러 조각으로 나뉜 본체(…-00001-of-0000N.gguf)는 첫 조각이 잡히고 llama-server가 나머지를 읽는다.
"""
import glob
import os
from typing import Any, Dict, List, Optional

from Core.LlamaCpp.mmproj import find_mmproj_file
from Core.runtime.ui_text import ui_str


def _is_lora_name(name: str) -> bool:
    """파일명(경로 아님)에 'lora'가 들어가면 LoRA 후보 — 대소문자 무시."""
    return "lora" in name.lower()


def _is_mtp_name(name: str) -> bool:
    """파일명에 'mtp'가 들어가면 MTP draft 후보 — 대소문자 무시."""
    return "mtp" in name.lower()


def _is_mmproj_name(name: str) -> bool:
    """파일명에 'mmproj'가 들어가면 비전 프로젝터 후보 — 대소문자 무시."""
    return "mmproj" in name.lower()


def _find_mtp_gguf(folder: str) -> Optional[str]:
    """같은 폴더에서 파일명에 'mtp'가 포함된 *.gguf를 찾는다 (mmproj 우선 — 제외)."""
    candidates = sorted(
        f for f in glob.glob(os.path.join(glob.escape(folder), "*.gguf"))
        if _is_mtp_name(os.path.basename(f)) and not _is_mmproj_name(os.path.basename(f))
    )
    return candidates[0] if candidates else None


def list_lora_files(folder: str) -> List[str]:
    """폴더 안의 LoRA GGUF 전부(파일명 정렬) — 'lora'가 있고 'mtp'는 없는 *.gguf.
    _find_lora_gguf는 이 목록의 첫 번째를 돌려주고, 드롭다운은 전부를 보여준다."""
    if not folder or not os.path.isdir(folder):
        return []
    return sorted(
        f for f in glob.glob(os.path.join(glob.escape(folder), "*.gguf"))
        if _is_lora_name(os.path.basename(f)) and not _is_mtp_name(os.path.basename(f))
    )


def _find_lora_gguf(folder: str) -> Optional[str]:
    """같은 폴더에서 파일명에 'lora'가 포함된 *.gguf를 찾는다 (mtp 우선 — 제외)."""
    files = list_lora_files(folder)
    return files[0] if files else None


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
        f for f in glob.glob(os.path.join(glob.escape(folder), "*.gguf"))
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


def describe_model_folder(folder: str) -> Dict[str, Any]:
    """모델 드롭다운 한 항목 — 코어/mmproj/MTP 배정 + LoRA 목록 + 선택 가능 여부.

    model_file은 파일명만(저장 키 LOCATION_MODEL 형식), mmproj/mtp/loras[].path는 절대경로
    (MMPROJ_PATH·MTP_PATH·LORA_PATH 형식). 코어가 없으면 "코어 GGUF 없음", mmproj가 없으면
    "mmproj GGUF 없음"으로 invalid — 기동 검증(resolve_model_files)이 mmproj를 필수로 보기 때문.
    """
    picked = resolve_model_folder(folder)
    loras = [{"name": os.path.basename(p), "path": p} for p in list_lora_files(folder)]
    if not picked["model_file"]:
        status, problem = "invalid", ui_str("코어 GGUF 없음")
    elif not picked["mmproj"]:
        status, problem = "invalid", ui_str("mmproj GGUF 없음")
    else:
        status, problem = "ok", ""
    return {
        "id": os.path.basename(os.path.normpath(folder)) if folder else "",
        "folder": folder,
        "model_file": os.path.basename(picked["model_file"]) if picked["model_file"] else None,
        "mmproj": picked["mmproj"],
        "mtp": picked["mtp"],
        "loras": loras,
        "status": status,
        "problem": problem,
    }


def list_model_folders(root: str) -> List[Dict[str, Any]]:
    """root(Models/LLM) 바로 아래 디렉터리를 이름순(대소문자 무시)으로 describe한다.
    숨김(.) 폴더·파일은 제외. 루트가 없거나 나열 권한이 없으면 빈 목록(오류 아님 —
    아직 아무 모델도 받지 않은 신규 설치이거나 일시적 접근 제한일 수 있다)."""
    if not root or not os.path.isdir(root):
        return []
    try:
        names = sorted(os.listdir(root), key=str.casefold)
    except OSError:
        return []
    out = []
    for name in names:
        if name.startswith("."):
            continue
        folder = os.path.join(root, name)
        if os.path.isdir(folder):
            out.append(describe_model_folder(folder))
    return out


def is_under(path: str, root: str) -> bool:
    """path가 root의 하위 경로인지 — 대소문자·구분자·정션(realpath) 차이를 무시한다.
    root 자신은 하위가 아니며, 'LLM2'처럼 접두 문자열만 같은 형제 폴더도 하위가 아니다."""
    if not path or not root:
        return False
    p = os.path.normcase(os.path.realpath(path))
    r = os.path.normcase(os.path.realpath(root))
    return p != r and p.startswith(r.rstrip(os.sep) + os.sep)
