# ──────────────────────────────────────────────────────────────────────────────
# Core/server/upload_limits.py
# 메인 서버 업로드 상한·확장자 규칙(보안 부록 S11) — 이미지 20MB·음성 10MB.
# BodyLimitMiddleware는 경로별 본문 상한을 본문을 다 받기 전에 건다(Content-Length가 넘으면 읽기 전에, 길이 표시 없이
# 오면 받는 도중 넘는 순간 413). FastAPI는 UploadFile을 핸들러 전에 다 받아 두므로 상한은 이 층에서만 의미가 있다.
# 핸들러는 파일 한 개 단위 상한(read_capped·save_capped)과 확장자(image_extension·is_wav_name)를 본다.
# 공식 클라이언트는 항상 .jpg·.wav를 보낸다. 진입점: Core/server/app.py가 미들웨어를 달고 업로드 라우트가 헬퍼를 쓴다.
# EN: Upload caps for the main server — 20 MB images, 10 MB audio. BodyLimitMiddleware enforces per-path body
#     limits before the body is fully received (413); helpers enforce per-file caps and the extension allowlists.
# ──────────────────────────────────────────────────────────────────────────────
import os

from fastapi.responses import JSONResponse

IMAGE_MAX_BYTES = 20 * 1024 * 1024
AUDIO_MAX_BYTES = 10 * 1024 * 1024
# 멀티파트 경계·파트 헤더·폼 필드 몫 — 파일 상한에 더해 본문 상한으로 쓴다.
MULTIPART_SLACK = 64 * 1024

IMAGE_EXTENSIONS = (".jpg", ".jpeg", ".png", ".webp")
DEFAULT_IMAGE_EXTENSION = ".jpg"     # 이름에 확장자가 없을 때(예전 동작 유지)
AUDIO_EXTENSIONS = (".wav",)

_CHUNK = 1024 * 1024


class BodyTooLarge(Exception):
    """파일 한 개가 상한을 넘었다 — 업로드 라우트가 413으로 바꾼다."""


def _declared_length(scope) -> int | None:
    """요청 헤더의 Content-Length(바이트). 없거나 숫자가 아니면 None."""
    for name, value in scope.get("headers") or ():
        if name == b"content-length":
            try:
                return int(value)
            except ValueError:
                return None
    return None


async def _reject(scope, receive, send) -> None:
    """413 응답 한 건을 보낸다."""
    await JSONResponse({"detail": "request body too large"}, status_code=413)(scope, receive, send)


class BodyLimitMiddleware:
    """경로별 요청 본문 상한(바이트) — limits에 없는 경로·HTTP가 아닌 요청은 그대로 통과한다.

    Content-Length가 상한을 넘으면 본문을 읽지 않고 413. 길이 표시가 없거나 맞으면 상한까지만 받아 두었다가
    넘는 순간 413으로 끊고, 끝까지 상한 안이면 받은 본문을 그대로 앱에 넘긴다(앱은 원래 receive를 이어서 쓴다).
    """

    def __init__(self, app, limits: dict):
        """app: 감쌀 ASGI 앱. limits: {경로: 본문 상한 바이트}."""
        self.app = app
        self.limits = dict(limits)

    async def __call__(self, scope, receive, send):
        """상한이 걸린 HTTP 요청이면 본문을 상한까지 먼저 받아 본 뒤 앱을 부른다."""
        limit = self.limits.get(scope.get("path", "")) if scope["type"] == "http" else None
        if limit is None:
            await self.app(scope, receive, send)
            return
        declared = _declared_length(scope)
        if declared is not None and declared > limit:
            await _reject(scope, receive, send)
            return
        body = bytearray()
        while True:
            message = await receive()
            if message["type"] != "http.request":
                return                                   # 받는 도중 연결이 끊겼다 — 앱을 부르지 않는다
            body += message.get("body", b"")
            if len(body) > limit:
                await _reject(scope, receive, send)
                return
            if not message.get("more_body", False):
                break
        data = bytes(body)
        del body                      # 큰 bytearray를 즉시 놓아준다 — 요청 내내 두 벌이 살아 있지 않게
        await self.app(scope, _replay(data, receive), send)


def _replay(body: bytes, receive):
    """받아 둔 본문을 한 번에 돌려주고, 그 뒤로는 원래 receive(연결 끊김 알림 등)를 잇는 receive."""
    sent = False

    async def replay_receive():
        """첫 호출은 받아 둔 본문 전체, 이후는 원래 receive."""
        nonlocal sent
        if not sent:
            sent = True
            return {"type": "http.request", "body": body, "more_body": False}
        return await receive()

    return replay_receive


def image_extension(filename) -> str | None:
    """업로드 이미지 이름의 확장자(소문자) — 허용 목록에 있으면 그대로, 확장자가 없으면 .jpg, 그 밖은 None."""
    ext = os.path.splitext(str(filename or ""))[1].lower()
    if not ext:
        return DEFAULT_IMAGE_EXTENSION
    return ext if ext in IMAGE_EXTENSIONS else None


def is_wav_name(filename) -> bool:
    """음성 업로드 이름이 .wav인지(대소문자 무시)."""
    return os.path.splitext(str(filename or ""))[1].lower() in AUDIO_EXTENSIONS


async def read_capped(upload, limit: int) -> bytes:
    """UploadFile을 limit 바이트까지만 읽는다 — 넘으면 BodyTooLarge."""
    data = await upload.read(limit + 1)
    if len(data) > limit:
        raise BodyTooLarge()
    return data


async def save_capped(upload, path: str, limit: int) -> None:
    """UploadFile을 청크로 path에 쓴다 — limit을 넘는 순간 쓰던 파일을 지우고 BodyTooLarge. 다른 실패도 파일을 남기지 않는다."""
    total = 0
    try:
        with open(path, "wb") as f:
            while True:
                chunk = await upload.read(_CHUNK)
                if not chunk:
                    break
                total += len(chunk)
                if total > limit:
                    raise BodyTooLarge()
                f.write(chunk)
    except BaseException:
        try:
            os.remove(path)
        except OSError:
            pass
        raise
