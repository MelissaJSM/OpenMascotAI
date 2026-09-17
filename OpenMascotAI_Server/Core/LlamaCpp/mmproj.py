# ──────────────────────────────────────────────────────────────────────────────
# Core/LlamaCpp/mmproj.py
# 모델 폴더에서 mmproj GGUF를 찾는 한 함수. server_args.resolve_model_files(기동 검증)·autoselect(드롭다운)·
# hardware/vram_estimate(예상 VRAM)가 같은 폴백 규칙을 공유하려고 여기로 뺐다.
# EN: Single helper that finds the vision-projector (*mmproj*.gguf) in a model folder. Shared by
#     server_args.resolve_model_files, autoselect and vram_estimate so all three fall back identically.
# ──────────────────────────────────────────────────────────────────────────────
"""모델 폴더에서 vision projector(mmproj) GGUF 파일을 자동 탐색한다."""
import glob
import os
from typing import Optional


def find_mmproj_file(model_dir: str) -> Optional[str]:
    """
    model_dir 안에서 파일명에 'mmproj'가 포함된 *.gguf 파일을 찾는다.
    여러 개면 정렬 후 첫 번째를 반환한다. 없으면 None (vision 미지원으로 간주).
    """
    if not model_dir or not os.path.isdir(model_dir):
        return None

    candidates = sorted(glob.glob(os.path.join(glob.escape(model_dir), "*mmproj*.gguf")))
    return candidates[0] if candidates else None
