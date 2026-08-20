# ──────────────────────────────────────────────────────────────────────────────
# 웹 파일 선택기 백엔드 — 디렉터리 목록 조회 (QFileDialog 대체).
# 관리 서버는 127.0.0.1 전용이므로 로컬 사용자 자신의 파일 탐색 용도다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import string


def list_roots() -> list[str]:
    """탐색 시작점 — Windows는 존재하는 드라이브, 그 외는 /."""
    if os.name == "nt":
        return [f"{d}:\\" for d in string.ascii_uppercase if os.path.isdir(f"{d}:\\")]
    return ["/"]


def list_dir(path: str, exts: list[str] | None) -> dict:
    """디렉터리 내용을 돌려준다. exts 지정 시 해당 확장자 파일만 (대소문자 무시).
    접근 불가 항목은 조용히 건너뛴다."""
    path = os.path.abspath(path)
    if not os.path.isdir(path):
        raise NotADirectoryError(path)
    lowered = tuple(e.lower() for e in exts) if exts else None
    dirs, files = [], []
    try:
        entries = sorted(os.scandir(path), key=lambda e: e.name.lower())
    except PermissionError:
        entries = []
    for e in entries:
        try:
            if e.is_dir():
                dirs.append({"name": e.name})
            elif lowered is None or e.name.lower().endswith(lowered):
                files.append({"name": e.name, "size": e.stat().st_size})
        except OSError:
            continue
    parent = os.path.dirname(path)
    return {
        "path": path,
        "parent": parent if parent != path else "",
        "sep": os.sep,
        "dirs": dirs,
        "files": files,
    }
