# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/audio_store.py
# TTS 음성 파일 저장/정리와 정적 파일 서버. 경로는 cwd와 무관하게 프로젝트
# 루트(Core/의 상위) 기준 절대경로로 고정한다.
# app.py의 lifespan이 기동 시 cleanup_*(0)으로 잔여물을 비우고, start_file_server를 데몬 스레드로,
# audio_cleanup_loop를 asyncio 태스크로 띄운다. store_wav는 TTS를 쓰는 핸들러들이 부른다.
# EN: Stores TTS wav files (store_wav → filename + download URL), serves them over a tiny HTTP file server
#     on a daemon thread, and periodically purges old wavs and stale temp_images captures.
#     Started from the FastAPI lifespan in server/app.py.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import http.server
import logging
import os
import socketserver
import time
import uuid

import Core.runtime.server_config as server_config

logger = logging.getLogger("server.audio")

_PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

AUDIO_SAVE_PATH = os.environ.get("AUDIO_SAVE_PATH") or os.path.join(_PROJECT_ROOT, "audio_files")
os.makedirs(AUDIO_SAVE_PATH, exist_ok=True)

TEMP_IMAGE_PATH = os.path.join(os.path.dirname(AUDIO_SAVE_PATH), "temp_images")
os.makedirs(TEMP_IMAGE_PATH, exist_ok=True)

# TTS 음성 파일 정리 주기/보존 시간 (초)
# 클라이언트는 URL을 받아 HTTP GET으로 내려받으므로, 다운로드·다시 듣기 여유를 두고 삭제한다.
AUDIO_TTL_SECONDS = 30 * 60
AUDIO_CLEANUP_INTERVAL = 10 * 60

# temp_images(업로드/관찰/알림 캡처) 보존 시간 (초) — 취소·크래시로 남은 파일이 무한히 쌓이지 않도록.
# 잔여물은 취소·크래시분뿐이라 늦게 지워도 손해가 없고, 2시간이면 자비스 최장 턴을 덮는다.
TEMP_IMAGE_TTL_SECONDS = 2 * 60 * 60

FILE_SERVER_HOST = server_config.PORTS.AUDIO_SERVER_HOST
FILE_SERVER_PORT = server_config.PORTS.AUDIO_SERVER_PORT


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
    """AUDIO_SAVE_PATH를 루트로 하는 정적 파일 핸들러 — 클라가 store_wav의 URL로 wav를 내려받는다."""

    def __init__(self, *args, **kwargs):
        """서빙 루트를 AUDIO_SAVE_PATH로 고정한다(cwd 무관)."""
        super().__init__(*args, directory=AUDIO_SAVE_PATH, **kwargs)

    # 요청마다 찍히는 기본 접근 로그를 끈다(stderr 소음).
    def log_message(self, format, *args): pass

    def do_GET(self):
        """구 클라의 /audio/<파일명> 경로도 받도록 접두를 벗기고 기본 정적 서빙에 넘긴다."""
        if self.path.startswith("/audio/"): self.path = self.path.replace("/audio/", "/", 1)
        return super().do_GET()


def start_file_server():
    """음성 파일 HTTP 서버를 띄우고 serve_forever로 블로킹한다 — 데몬 스레드에서 부른다(app.py).
    포트가 아직 잡혀 있으면(이전 프로세스 종료 직후 등) 1초 간격으로 최대 5회 재시도한다."""
    retries = 5
    for i in range(retries):
        try:
            socketserver.TCPServer.allow_reuse_address = True
            server = socketserver.TCPServer((FILE_SERVER_HOST, FILE_SERVER_PORT), AudioFileHandler)
            logger.info(f"📂 File Server started on {FILE_SERVER_HOST}:{FILE_SERVER_PORT}")
            server.serve_forever()
            break
        except Exception:
            time.sleep(1)


def store_wav(wav_bytes: bytes, request_host: str | None) -> tuple[str, str]:
    """wav 바이트를 저장하고 (파일명, 다운로드 URL)을 돌려준다."""
    fname = f"{uuid.uuid4()}.wav"
    with open(os.path.join(AUDIO_SAVE_PATH, fname), "wb") as f:
        f.write(wav_bytes)
    host = request_host or "localhost"
    if host == "0.0.0.0":
        host = "localhost"
    return fname, f"http://{host}:{FILE_SERVER_PORT}/{fname}"
