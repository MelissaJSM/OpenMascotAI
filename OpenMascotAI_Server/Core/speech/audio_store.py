# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/audio_store.py
# TTS 음성 파일 저장/정리와 정적 파일 서버. 경로는 cwd와 무관하게 프로젝트
# 루트(Core/의 상위) 기준 절대경로로 고정한다.
# app.py의 lifespan이 기동 시 cleanup_*(0)으로 잔여물을 비우고, start_file_server를 데몬 스레드로,
# audio_cleanup_loop를 asyncio 태스크로 띄운다. store_wav는 TTS를 쓰는 핸들러들이 부른다.
# 클라가 보낸 image_id는 resolve_temp_image 하나로만 경로가 된다(관찰·알림·채팅·자비스 캡처·걸러진 op 정리 공용) —
# temp_images 바로 안의 실제 파일 이름만 받는다(보안 부록 S1).
# 파일 서버는 store_wav가 만든 uuid.wav 이름만 내준다 — 폴더 목록·다른 이름은 404, 요청마다 스레드·연결별 시간 제한(부록 S3).
# 접속 토큰이 켜져 있으면 다른 기기의 요청은 쿼리 token=(또는 Bearer 헤더)이 맞아야 한다 — 메인 서버와 같은 규칙(access_guard).
# 윈도우에서는 SO_REUSEADDR를 쓰지 않는다 — 같은 주소·포트를 이미 쥔 소켓이 있으면 바인드가 실패해 실패 로그가 난다(S3 검토 후속).
# EN: Stores TTS wav files (store_wav → filename + download URL), serves them over a tiny HTTP file server
#     on a daemon thread, and periodically purges old wavs and stale temp_images captures.
#     resolve_temp_image/is_temp_image_file are the only way a client image_id becomes a path. The file server
#     answers only uuid.wav names (404 for listings and anything else), one thread per request with a socket timeout,
#     and applies the optional access token (?token= or Bearer) to non-loopback requests.
#     Started from the FastAPI lifespan in server/app.py.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import http.server
import logging
import math
import os
import re
import socketserver
import time
import urllib.parse
import uuid

import Core.runtime.server_config as server_config
from Core.runtime import access_guard

logger = logging.getLogger("server.audio")

_PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def _ensure_dir(path: str) -> bool:
    """폴더를 만든다 — 실패(설치 폴더에 쓰기 권한 없음 등)해도 예외를 올리지 않고 사유를 한 줄 남긴다(만들었으면 True).

    이 모듈은 메인 서버가 import할 때 폴더를 만든다 — 여기서 예외가 새면 서버가 사유도 없이 import에서 죽는다
    (점검 2026-11-17 S-22). 폴더가 없어도 글 대화는 되므로 띄우고, 목소리·캡처 저장이 안 되는 까닭을 로그로 알린다.
    """
    try:
        os.makedirs(path, exist_ok=True)
        return True
    except OSError as e:
        logger.error(f"❌ 폴더를 만들지 못했습니다: {path} ({e}) — 목소리·화면 캡처 파일을 저장할 수 없습니다. "
                     f"설치 폴더의 쓰기 권한을 확인하세요")
        return False


AUDIO_SAVE_PATH = os.environ.get("AUDIO_SAVE_PATH") or os.path.join(_PROJECT_ROOT, "audio_files")
_ensure_dir(AUDIO_SAVE_PATH)

TEMP_IMAGE_PATH = os.path.join(os.path.dirname(AUDIO_SAVE_PATH), "temp_images")
_ensure_dir(TEMP_IMAGE_PATH)

# TTS 음성 파일 정리 주기/보존 시간 (초)
# 클라이언트는 URL을 받아 HTTP GET으로 내려받으므로, 다운로드·다시 듣기 여유를 두고 삭제한다.
AUDIO_TTL_SECONDS = 30 * 60
AUDIO_CLEANUP_INTERVAL = 10 * 60

# temp_images(업로드/관찰/알림 캡처) 보존 시간 (초) — 취소·크래시로 남은 파일이 무한히 쌓이지 않도록.
# 잔여물은 취소·크래시분뿐이라 늦게 지워도 손해가 없고, 2시간이면 자비스 최장 턴을 덮는다.
TEMP_IMAGE_TTL_SECONDS = 2 * 60 * 60

# image_id로 받는 이름 — 업로드가 만드는 "uuid.확장자"를 덮는 영숫자·점·밑줄·하이픈만(점으로 시작하는 이름은 안 받는다).
_TEMP_IMAGE_ID_RE = re.compile(r"[A-Za-z0-9_-][A-Za-z0-9._-]{0,127}")

FILE_SERVER_HOST = server_config.PORTS.AUDIO_SERVER_HOST
FILE_SERVER_PORT = server_config.PORTS.AUDIO_SERVER_PORT

# 파일 서버가 내주는 이름 — store_wav가 만드는 "uuid4.wav"뿐(대소문자 무시). 그 밖의 경로는 전부 404다.
_AUDIO_NAME_RE = re.compile(r"[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\.wav", re.IGNORECASE)
# 구 클라이언트가 붙이는 URL 접두(http://host:port/audio/<파일명>) — 벗기고 같은 규칙으로 본다.
_LEGACY_AUDIO_PREFIX = "/audio/"
# 연결 하나가 요청 없이 붙잡고 있을 수 있는 시간(초) — 지나면 그 연결만 닫힌다(wav 한 개 전송에는 넉넉하다).
AUDIO_HANDLER_TIMEOUT_SEC = 10.0


def cleanup_audio_files(max_age_seconds: float):
    """AUDIO_SAVE_PATH에서 생성 후 max_age_seconds가 지난 .wav 파일을 삭제합니다.

    max_age_seconds=0이면 전체 삭제(서버 시작 시 잔여 파일 정리용)입니다.
    """
    now = time.time()
    try:
        names = os.listdir(AUDIO_SAVE_PATH)
    except OSError:
        return
    for name in names:
        if not name.endswith(".wav"):
            continue
        path = os.path.join(AUDIO_SAVE_PATH, name)
        try:
            if now - os.path.getmtime(path) >= max_age_seconds:
                os.remove(path)
        except OSError:
            # 전송 중이거나 이미 삭제된 파일은 다음 주기에 재시도
            pass


def is_temp_image_file(path) -> bool:
    """path가 temp_images 바로 안의 실제 파일인지 — 실제 경로(링크·상위 경로 성분을 푼 뒤)로 판정한다.

    폴더 자체·하위 폴더·폴더 밖은 False. 판정 중 오류(형식이 다른 값 등)도 False다.
    """
    if not isinstance(path, str) or not path:
        return False
    try:
        root = os.path.normcase(os.path.realpath(TEMP_IMAGE_PATH))
        real = os.path.realpath(path)
        return os.path.normcase(os.path.dirname(real)) == root and os.path.isfile(real)
    except (OSError, ValueError):
        return False


def resolve_temp_image(image_id):
    """클라가 보낸 image_id를 temp_images 안의 실제 파일 경로로 바꾼다. 쓸 수 없으면 None.

    문자열이고, 경로 성분이 없는 평범한 이름(_TEMP_IMAGE_ID_RE)이며, 폴더 바로 안의 실제 파일일 때만 경로를 준다 —
    빈 값·"."·".."·구분자·드라이브 표기·절대 경로는 같은 이름의 파일이 폴더에 있어도 거부한다.
    돌려주는 경로는 TEMP_IMAGE_PATH와 이름을 이은 것이다(테스트·로그가 보는 모양 유지).
    """
    if not isinstance(image_id, str) or os.path.basename(image_id) != image_id:
        return None
    if not _TEMP_IMAGE_ID_RE.fullmatch(image_id):
        return None
    path = os.path.join(TEMP_IMAGE_PATH, image_id)
    return path if is_temp_image_file(path) else None


def cleanup_temp_images_dir(max_age_seconds: float):
    """TEMP_IMAGE_PATH에서 생성 후 max_age_seconds가 지난 파일을 삭제합니다.

    cleanup_audio_files와 달리 확장자를 가리지 않는다 — 이 폴더는 캡처/업로드 이미지 전용이라
    업로드 원 파일명의 확장자가 제각각이다(jpg/png/...). max_age=0은 기동 전용(지금 쓰는 파일도
    지운다) — 서버가 방금 시작한 시점에는 진행 중인 요청이 없으므로 지난 세션 잔여물만 있다고 가정한다.
    """
    now = time.time()
    try:
        names = os.listdir(TEMP_IMAGE_PATH)
    except OSError:
        return
    for name in names:
        path = os.path.join(TEMP_IMAGE_PATH, name)
        try:
            if now - os.path.getmtime(path) >= max_age_seconds:
                os.remove(path)
        except OSError:
            # 전송/사용 중이거나 이미 삭제된 파일은 다음 주기에 재시도
            pass


async def audio_cleanup_loop():
    """주기 정리 태스크 — AUDIO_CLEANUP_INTERVAL마다 오래된 wav와 temp_images를 지운다. 서버 수명 동안 돈다(취소로 종료)."""
    while True:
        await asyncio.sleep(AUDIO_CLEANUP_INTERVAL)
        # os.listdir/getmtime/remove는 블로킹 I/O — 스레드로 돌려 이벤트 루프를 막지 않는다.
        await asyncio.to_thread(cleanup_audio_files, AUDIO_TTL_SECONDS)
        await asyncio.to_thread(cleanup_temp_images_dir, TEMP_IMAGE_TTL_SECONDS)


class AudioFileHandler(http.server.SimpleHTTPRequestHandler):
    """AUDIO_SAVE_PATH의 uuid.wav만 내주는 정적 파일 핸들러 — 클라가 store_wav의 URL로 wav를 내려받는다.
    GET·HEAD 모두 send_head를 거치므로 이름 규칙이 두 메서드에 같이 걸린다. 폴더 목록은 만들지 않는다."""

    # 소켓 시간 제한(StreamRequestHandler.setup이 적용) — 요청을 보내지 않는 연결이 스레드를 붙잡지 않게.
    timeout = AUDIO_HANDLER_TIMEOUT_SEC

    def __init__(self, *args, **kwargs):
        """서빙 루트를 AUDIO_SAVE_PATH로 고정한다(cwd 무관)."""
        super().__init__(*args, directory=AUDIO_SAVE_PATH, **kwargs)

    # 요청마다 찍히는 기본 접근 로그를 끈다(stderr 소음).
    def log_message(self, format, *args): pass

    def _requested_name(self):
        """요청 경로의 파일 이름 — 쿼리를 떼고 구 클라의 /audio/ 접두를 벗긴 뒤 uuid.wav 형식일 때만, 아니면 None."""
        path = urllib.parse.urlsplit(self.path).path
        if path.startswith(_LEGACY_AUDIO_PREFIX):
            path = "/" + path[len(_LEGACY_AUDIO_PREFIX):]
        name = urllib.parse.unquote(path[1:]) if path.startswith("/") else ""
        return name if _AUDIO_NAME_RE.fullmatch(name) else None

    def _deny(self, verdict: str, retry: float) -> None:
        """접속 토큰 거부 응답(본문 없음) — 401(WWW-Authenticate: Bearer) 또는 429(Retry-After)."""
        if verdict == access_guard.RATE_LIMITED:
            self.send_response(429)
            self.send_header("Retry-After", str(max(1, math.ceil(retry))))
        else:
            self.send_response(401)
            self.send_header("WWW-Authenticate", "Bearer")
        self.send_header("Content-Length", "0")
        self.end_headers()

    def send_head(self):
        """접속 토큰 규칙(보안 S2 2단계 — 켜져 있으면 다른 기기는 쿼리 token= 또는 Bearer 헤더)을 먼저 보고, uuid.wav 이름만
        기본 정적 서빙(파일 열기·헤더)에 넘긴다. 그 밖의 요청(폴더 목록 포함)은 404. 요청 로그는 남기지 않는다(log_message)."""
        verdict, retry = access_guard.check(
            self.client_address[0],
            [access_guard.query_token(self.path), access_guard.parse_bearer(self.headers.get("Authorization"))])
        if verdict != access_guard.OK:
            self._deny(verdict, retry)
            return None
        name = self._requested_name()
        if name is None:
            self.send_error(404)
            return None
        self.path = "/" + name
        return super().send_head()

    def list_directory(self, path):
        """폴더 목록은 내주지 않는다 — 어떤 경로로 와도 404."""
        self.send_error(404)
        return None


class AudioFileServer(http.server.ThreadingHTTPServer):
    """음성 파일 서버 — 요청마다 데몬 스레드라 멈춘 연결 하나가 다른 내려받기를 막지 않는다."""

    daemon_threads = True
    # 윈도우의 SO_REUSEADDR는 TIME_WAIT 재사용이 아니라 이미 듣고 있는 주소·포트에 함께 바인드하는 옵션이다 —
    # 켜 두면 남은 이전 메인이나 같은 옵션을 쓰는 다른 프로그램이 같은 주소·포트를 쥐고 있어도 바인드가 성공해
    # 아래 바인드 실패 로그가 나지 않는다(S3 검토 후속). 윈도우는 끈다 — 끄면 같은 주소·포트의 두 번째 바인드는
    # 실패하고(10048), TIME_WAIT만 남은 포트는 그대로 다시 잡힌다(2026-10-01 실측). 와일드카드(0.0.0.0)와 특정 주소
    # (127.0.0.1)는 이 옵션과 무관하게 같은 포트에 함께 묶일 수 있다(같은 날 실측) — 그 경우는 이 설정으로 막지 못한다.
    # 다른 OS의 SO_REUSEADDR는 TIME_WAIT 재사용 의미라 예전처럼 켠다.
    allow_reuse_address = os.name != "nt"

    def server_bind(self):
        """HTTPServer.server_bind의 이름 역조회(socket.getfqdn)를 건너뛴다 — 이름 풀이가 느린 PC에서 기동이 늦어지지 않게
        예전 TCPServer와 같이 주소만 묶는다."""
        socketserver.TCPServer.server_bind(self)
        host, port = self.server_address[:2]
        self.server_name = str(host)
        self.server_port = port


def start_file_server():
    """음성 파일 HTTP 서버를 띄우고 serve_forever로 블로킹한다 — 데몬 스레드에서 부른다(app.py).
    포트가 아직 잡혀 있으면(이전 프로세스 종료 직후 등) 1초 간격으로 최대 5회 다시 시도하고, 실패 사유는 시도마다
    경고로, 끝내 못 띄우면 오류 한 줄로 남긴다."""
    retries = 5
    for attempt in range(1, retries + 1):
        try:
            server = AudioFileServer((FILE_SERVER_HOST, FILE_SERVER_PORT), AudioFileHandler)
        except Exception as e:
            logger.warning(f"⚠️ 음성 파일 서버 바인드 실패 {FILE_SERVER_HOST}:{FILE_SERVER_PORT} "
                           f"({attempt}/{retries}): {e}")
            time.sleep(1)
            continue
        logger.info(f"📂 File Server started on {FILE_SERVER_HOST}:{FILE_SERVER_PORT}")
        server.serve_forever()
        return
    logger.error(f"❌ 음성 파일 서버를 띄우지 못했습니다 — {FILE_SERVER_HOST}:{FILE_SERVER_PORT} 포트를 "
                 f"다른 프로그램이 쓰고 있는지 확인하세요")


def store_wav(wav_bytes: bytes, request_host: str | None) -> tuple[str, str]:
    """wav 바이트를 저장하고 (파일명, 다운로드 URL)을 돌려준다."""
    fname = f"{uuid.uuid4()}.wav"
    with open(os.path.join(AUDIO_SAVE_PATH, fname), "wb") as f:
        f.write(wav_bytes)
    host = request_host or "localhost"
    if host == "0.0.0.0":
        host = "localhost"
    return fname, f"http://{host}:{FILE_SERVER_PORT}/{fname}"
