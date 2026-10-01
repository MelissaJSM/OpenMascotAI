# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_upload_limits.py
# 메인 서버 업로드 상한·확장자(보안 부록 S11) — 이미지 20MB·음성 10MB, 본문을 다 받기 전에 413.
# 이미지는 .jpg .jpeg .png .webp만 받고(이름 없는 확장자는 예전처럼 .jpg), 음성은 .wav만.
# 본문 상한 미들웨어(Core/server/upload_limits.BodyLimitMiddleware)는 작은 상한의 시험용 앱으로 따로 본다.
# TestClient를 with 없이 써서 lifespan을 건너뛴다(test_asr_endpoint.py와 같은 이유).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os

import pytest
from fastapi import FastAPI, Request
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
import Core.speech.audio_store as audio_store
from Core.server import upload_limits
from Core.server.app import app


@pytest.fixture()
def client():
    return TestClient(app)


@pytest.fixture()
def temp_dir(tmp_path, monkeypatch):
    monkeypatch.setattr(audio_store, "TEMP_IMAGE_PATH", str(tmp_path))
    return tmp_path


def _upload(client, name, data=b"\xff\xd8\xff\xd9"):
    return client.post("/upload/image", files={"file": (name, data, "image/jpeg")})


# ── /upload/image ─────────────────────────────────────────────────────────────

@pytest.mark.parametrize("name,ext", [("screen.jpg", ".jpg"), ("a.jpeg", ".jpeg"), ("a.png", ".png"),
                                      ("a.webp", ".webp"), ("SHOT.JPG", ".jpg"), ("blob", ".jpg")])
def test_image_upload_keeps_allowed_extension(client, temp_dir, name, ext):
    r = _upload(client, name)
    assert r.status_code == 200 and r.json()["ok"] is True
    image_id = r.json()["image_id"]
    assert image_id.endswith(ext)
    assert (temp_dir / image_id).read_bytes() == b"\xff\xd8\xff\xd9"
    assert audio_store.resolve_temp_image(image_id) is not None, "올린 이름은 관찰·채팅 검증을 그대로 통과한다"


@pytest.mark.parametrize("name", ["x.exe", "x.html", "x.svg", "x.jpg.bat", "x.gif"])
def test_image_upload_rejects_other_extensions(client, temp_dir, name):
    r = _upload(client, name)
    assert r.status_code == 415
    assert os.listdir(temp_dir) == []


def test_image_over_limit_is_413_and_nothing_is_saved(client, temp_dir):
    r = _upload(client, "big.jpg", b"\0" * (upload_limits.IMAGE_MAX_BYTES + 1))
    assert r.status_code == 413
    assert os.listdir(temp_dir) == []


def test_image_at_limit_is_saved(client, temp_dir):
    r = _upload(client, "edge.jpg", b"\1" * upload_limits.IMAGE_MAX_BYTES)
    assert r.status_code == 200
    assert os.path.getsize(temp_dir / r.json()["image_id"]) == upload_limits.IMAGE_MAX_BYTES


# ── 음성 업로드 ───────────────────────────────────────────────────────────────

@pytest.fixture()
def asr_on(monkeypatch):
    monkeypatch.setattr(server_config.ASR, "ASR_ENABLED", True)
    monkeypatch.setattr("Core.server.app.asr_core.is_ready", lambda: True)
    monkeypatch.setattr("Core.server.app.asr_core.transcribe", lambda b: "language Korean<asr_text>안녕")


def test_asr_rejects_non_wav_name_with_bad_format(client, asr_on):
    r = client.post("/asr", files={"file": ("u.mp3", b"RIFFfake", "audio/mpeg")})
    assert r.status_code == 200 and r.json() == {"ok": False, "code": "bad_format"}


def test_asr_over_limit_is_413(client, asr_on, monkeypatch):
    monkeypatch.setattr("Core.server.app.asr_core.transcribe",
                        lambda b: pytest.fail("상한을 넘은 음성은 전사하지 않는다"))
    r = client.post("/asr", files={"file": ("u.wav", b"\0" * (upload_limits.AUDIO_MAX_BYTES + 1), "audio/wav")})
    assert r.status_code == 413


def test_calibrate_rejects_non_wav_name(client, monkeypatch):
    monkeypatch.setattr("Core.server.app.speaker_store.active_profile", lambda: {"refs": []})
    r = client.post("/asr/speaker/calibrate", files={"file": ("c.ogg", b"OggS", "audio/ogg")})
    assert r.status_code == 200 and r.json() == {"ok": False, "code": "bad_format"}


def test_calibrate_over_limit_is_413(client, monkeypatch):
    monkeypatch.setattr("Core.server.app.speaker_store.active_profile", lambda: {"refs": []})
    r = client.post("/asr/speaker/calibrate",
                    files={"file": ("c.wav", b"\0" * (upload_limits.AUDIO_MAX_BYTES + 1), "audio/wav")})
    assert r.status_code == 413


def test_enroll_rejects_non_wav_name_with_index(client):
    files = [("files", (f"s{i}.wav", b"RIFF", "audio/wav")) for i in range(5)]
    files[3] = ("files", ("s3.flac", b"fLaC", "audio/flac"))
    r = client.post("/asr/speaker/enroll", files=files)
    assert r.status_code == 200 and r.json() == {"ok": False, "code": "bad_format", "index": 3}


def test_enroll_file_over_limit_is_413(client):
    """본문 전체는 등록 상한(5개분) 안이어도 한 파일이 음성 상한을 넘으면 413."""
    files = [("files", (f"s{i}.wav", b"RIFF", "audio/wav")) for i in range(5)]
    files[1] = ("files", ("s1.wav", b"\0" * (upload_limits.AUDIO_MAX_BYTES + 1), "audio/wav"))
    r = client.post("/asr/speaker/enroll", files=files)
    assert r.status_code == 413


def test_main_app_installs_body_limits_for_every_upload_route():
    mw = [m for m in app.user_middleware if m.cls is upload_limits.BodyLimitMiddleware]
    assert len(mw) == 1
    limits = mw[0].kwargs["limits"]
    # /notify(외부 트리거, 보고서 F23)도 본문을 다 읽기 전에 자른다 — 2,000자 알림 본문 몫
    assert set(limits) == {"/upload/image", "/asr", "/asr/speaker/calibrate", "/asr/speaker/enroll", "/notify"}
    assert 8 * 1024 <= limits["/notify"] <= 64 * 1024
    assert limits["/upload/image"] > upload_limits.IMAGE_MAX_BYTES
    assert limits["/asr"] > upload_limits.AUDIO_MAX_BYTES
    assert limits["/asr/speaker/enroll"] > 5 * upload_limits.AUDIO_MAX_BYTES


# ── 본문 상한 미들웨어 ────────────────────────────────────────────────────────

@pytest.fixture()
def small_app():
    """상한 100바이트의 시험용 앱 — 받은 본문 길이를 돌려준다. 앱이 불렸는지 calls에 남긴다."""
    inner = FastAPI()
    calls = []

    @inner.post("/up")
    async def up(request: Request):
        body = await request.body()
        calls.append(len(body))
        return {"n": len(body)}

    @inner.post("/free")
    async def free(request: Request):
        return {"n": len(await request.body())}

    inner.add_middleware(upload_limits.BodyLimitMiddleware, limits={"/up": 100})
    return TestClient(inner), calls


def test_declared_length_over_limit_is_rejected_before_the_app_runs(small_app):
    client, calls = small_app
    r = client.post("/up", content=b"x" * 101)
    assert r.status_code == 413 and calls == []


def test_body_within_limit_reaches_the_app_unchanged(small_app):
    client, calls = small_app

    def chunks():
        yield b"a" * 40
        yield b"b" * 60

    assert client.post("/up", content=chunks()).json() == {"n": 100}
    assert client.post("/up", content=b"z" * 100).json() == {"n": 100}
    assert calls == [100, 100]


def test_paths_without_a_limit_are_untouched(small_app):
    client, _calls = small_app
    assert client.post("/free", content=b"q" * 5000).json() == {"n": 5000}


# ── 청크 중간 차단(ASGI receive를 직접 몰아 본다 — TestClient는 본문을 한 덩어리로 보낸다) ──────────────

def test_streamed_body_without_content_length_is_blocked_mid_chunk():
    """길이 표시가 없을 때, 상한을 넘는 순간 바로 413 — 뒤 청크는 읽지 않고 앱도 불리지 않는다."""
    ran = []

    async def inner(scope, receive, send):
        ran.append("app")

    mw = upload_limits.BodyLimitMiddleware(inner, limits={"/up": 100})
    scope = {"type": "http", "path": "/up", "headers": []}     # Content-Length 없음
    chunks = [
        {"type": "http.request", "body": b"a" * 40, "more_body": True},
        {"type": "http.request", "body": b"b" * 40, "more_body": True},
        {"type": "http.request", "body": b"c" * 40, "more_body": True},   # 여기서 120바이트 → 상한 초과
        {"type": "http.request", "body": b"d" * 40, "more_body": False},  # 읽히면 안 된다
    ]
    pulled = []

    async def receive():
        msg = chunks[len(pulled)]
        pulled.append(msg)
        return msg

    sent = []

    async def send(message):
        sent.append(message)

    asyncio.run(mw(scope, receive, send))
    assert ran == [], "상한을 넘으면 앱을 부르지 않는다"
    assert len(pulled) == 3, "상한을 넘는 청크까지만 읽고 멈춘다(뒤 청크는 읽지 않는다)"
    starts = [m for m in sent if m["type"] == "http.response.start"]
    assert starts and starts[0]["status"] == 413


def test_streamed_body_within_limit_reaches_app_as_one_message():
    """상한 안이면 받아 둔 본문을 한 덩어리로 앱에 넘긴다(원래 receive를 대신하는 재생 receive)."""
    seen = []

    async def inner(scope, receive, send):
        msg = await receive()
        seen.append((msg["type"], msg["body"], msg.get("more_body", False)))

    mw = upload_limits.BodyLimitMiddleware(inner, limits={"/up": 100})
    scope = {"type": "http", "path": "/up", "headers": []}
    chunks = [
        {"type": "http.request", "body": b"a" * 40, "more_body": True},
        {"type": "http.request", "body": b"b" * 60, "more_body": False},
    ]
    pulled = []

    async def receive():
        msg = chunks[len(pulled)]
        pulled.append(msg)
        return msg

    async def send(message):
        pass

    asyncio.run(mw(scope, receive, send))
    assert seen == [("http.request", b"a" * 40 + b"b" * 60, False)]
