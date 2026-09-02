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
