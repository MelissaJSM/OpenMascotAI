# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/path_guard.py
# 경로 글자만 보고 네트워크(UNC)·장치 이름 공간 경로를 가린다 — 파일 시스템을 건드리기 전에 쓴다. 판정 전에 실제 경로를 풀거나
# 폴더를 보면 그 순간 원격 SMB 접속이 일어나 Windows 계정 정보(NTLM)가 보내질 수 있다(검토 S8 #3·W3 #1).
#   · 장치: \\?\…(긴 경로·UNC 접두어), \\.\…(장치), \??\…(NT 개체) — 구분자를 역슬래시로 맞춘 뒤(//?/·혼합 구분자 포함)
#   · 네트워크: 구분자를 맞춘 뒤 \\로 시작(\\서버\공유, //서버/공유, \/서버/공유, /\서버\공유) — 장치 접두어도 여기 든다
# 드라이브 문자로 연결한 네트워크 드라이브(Z:\)는 가리지 않는다(사용자가 직접 연결한 드라이브는 예전처럼 쓴다).
# 부르는 곳: browse.py(파일 선택기 — GET /api/browse는 쓰기가 아니라 Origin을 보지 않는다)·tts_preview.py(참조 음성 미리듣기).
# S8 tts_preview의 _is_network·_is_device를 그대로 옮겨 공용으로 올렸다(같은 규칙).
# EN: Text-only checks for network (UNC) and device-namespace paths, done before any file-system call so that browsing or
#     previewing never opens a remote SMB connection. Mapped drive letters are not affected. Used by browse.py and
#     tts_preview.py.
# ──────────────────────────────────────────────────────────────────────────────


def backslashed(path) -> str:
    """앞뒤 공백을 떼고 구분자를 역슬래시로 맞춘 글 — 슬래시·역슬래시를 섞어 쓰거나 공백을 붙인 경로도 같은 모양으로 판정한다
    (글자만 본다)."""
    return str(path).strip().replace("/", "\\")


def is_device_path(path) -> bool:
    r"""장치·개체 이름 공간 경로인가 — \\?\…(긴 경로·UNC 접두어), \\.\…(장치), \??\…(NT 개체). 파일 시스템을 건드리지 않는다."""
    return backslashed(path).startswith(("\\\\?\\", "\\\\.\\", "\\??\\"))


def is_network_path(path) -> bool:
    r"""네트워크(UNC) 경로인가 — 구분자를 맞춘 뒤 \\로 시작하면 참(\\서버\공유, //서버/공유, \/서버/공유, /\서버\공유).
    글자만 본다 — 판정 전에 실제 경로를 풀면 그 순간 네트워크 접속(계정 정보 전송)이 일어난다."""
    return backslashed(path).startswith("\\\\")


def is_remote_or_device(path) -> bool:
    """네트워크(UNC)나 장치 이름 공간 경로인가 — 파일 시스템 호출 전에 거를 경로(드라이브 문자 경로는 거짓)."""
    return is_device_path(path) or is_network_path(path)
