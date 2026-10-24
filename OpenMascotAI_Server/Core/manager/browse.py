# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/browse.py
# 웹 파일 선택기 백엔드 — 디렉터리 목록 조회 (QFileDialog 대체) + 탐색기로 폴더 열기.
# 관리 서버는 127.0.0.1 전용이므로 로컬 사용자 자신의 파일 탐색 용도다.
# 경로는 긴 이름으로 돌려주고(8.3 짧은 이름 USERNA~1 → 긴 이름), 처음 여는 곳은 사용자 폴더다 — 참조 음성 미리듣기
# (tts_preview, 보고서 F18)가 허용 폴더(사용자 폴더 등)를 경로 글자로 먼저 비교하므로 짧은 이름이면 그 안의 파일도 거부된다.
# 네트워크(UNC)·장치 이름 공간 경로는 파일 시스템을 건드리기 전에 글자로 거부한다(path_guard, 검토 W3 #1) — GET /api/browse는
# 쓰기가 아니라 Origin을 보지 않으므로, 패널 밖 요청이 \\서버\공유를 주면 원격 SMB 접속(계정 정보 전송)이 생길 수 있었다.
# 드라이브 문자로 연결한 네트워크 드라이브(Z:\)는 예전처럼 연다.
# routes/system.py(GET /api/browse, POST /api/models/open-folder)와 routes/maintenance.py(POST /api/backup/open-folder — 데이터 탭
# '자동 백업' 카드의 [폴더 열기], 서버가 정한 자동 백업 폴더)가 asyncio.to_thread로 부른다 — 전부 동기 함수.
# EN: Backend for the web file picker — lists drives/directories (long path names, starting in the user folder) and
#     opens a folder in the OS file manager. Network (UNC) and device paths are refused by their text before any
#     file-system call. Called synchronously (via to_thread) from routes/system.py and routes/maintenance.py (the
#     automatic-backup folder); local-only.
# ──────────────────────────────────────────────────────────────────────────────
import os
import string
import subprocess

from Core.manager import path_guard


def list_roots() -> list[str]:
    """탐색 시작점 — Windows는 존재하는 드라이브, 그 외는 /."""
    if os.name == "nt":
        return [f"{d}:\\" for d in string.ascii_uppercase if os.path.isdir(f"{d}:\\")]
    return ["/"]


def long_path(path: str) -> str:
    """Windows 8.3 짧은 이름(C:\\Users\\USERNA~1 등)을 긴 이름으로 푼다 — 이름만 늘리고 링크·정션·subst 드라이브는 그대로
    둔다(GetLongPathNameW). 다른 OS거나 풀지 못하면(없는 경로 등) 받은 그대로. 네트워크·장치 경로는 부르지 않고 받은 그대로
    (GetLongPathNameW도 원격 공유에 접속한다)."""
    if os.name != "nt" or path_guard.is_remote_or_device(path):
        return path
    try:
        import ctypes
        buf = ctypes.create_unicode_buffer(32768)
        n = ctypes.windll.kernel32.GetLongPathNameW(str(path), buf, len(buf))
    except Exception:       # noqa: BLE001 — 표기만 바꾸는 곁가지라 실패해도 원래 경로로 탐색한다
        return path
    return buf.value if 0 < n < len(buf) else path


def home_dir() -> str:
    """사용자 폴더(긴 경로) — 선택기가 처음 여는 곳. 참조 음성 미리듣기가 받는 파일이 이 아래에 있다."""
    return long_path(os.path.abspath(os.path.expanduser("~")))


def _refuse_remote(path: str) -> None:
    """네트워크(UNC)·장치 경로면 OSError — 라우트가 404로 돌려준다. 글자만 본다(파일 시스템을 건드리지 않는다)."""
    if path_guard.is_remote_or_device(path):
        raise OSError(f"network or device paths are not browsed: {path}")


def list_dir(path: str, exts: list[str] | None) -> dict:
    """디렉터리 내용을 돌려준다. exts 지정 시 해당 확장자 파일만 (대소문자 무시).
    접근 불가 항목은 조용히 건너뛴다. 경로·부모는 긴 이름이다(long_path).
    네트워크·장치 경로는 경로를 풀거나 폴더를 보기 전에 OSError로 거부한다 — 받은 글자와 절대 경로로 만든 글자를 둘 다 본다."""
    raw = str(path or "").strip()
    _refuse_remote(raw)
    path = os.path.abspath(raw)          # 글자 계산뿐(GetFullPathNameW — 파일 시스템을 보지 않는다)
    _refuse_remote(path)
    path = long_path(path)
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


def open_folder(path: str) -> None:
    """OS 파일 관리자로 폴더를 연다 — 관리 UI는 서버와 같은 PC에서 뜨므로 서버가 직접 띄운다.
    호출자가 경로를 정하거나 허용 범위를 먼저 검사한다 — routes/system.py /api/models/open-folder(허용 범위 검사),
    routes/maintenance.py /api/backup/open-folder(서버가 정한 자동 백업 폴더 — 요청은 경로를 받지 않는다)."""
    if os.name == "nt":
        os.startfile(path)  # noqa: S606 — 로컬 관리자 자신의 폴더
    else:
        subprocess.Popen(["xdg-open", path])
