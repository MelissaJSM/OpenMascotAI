# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_audio_file_server.py
# 음성 파일 서버(Core/speech/audio_store.py) — uuid.wav 형식의 파일만 내주고(구 클라 /audio/ 접두 포함) 폴더 목록·
# 다른 이름은 404, 요청마다 스레드로 처리해 멈춘 연결 하나가 음성 전달을 막지 않음, 바인드 실패 사유 로그(보안 부록 S3).
# 실제 서버를 127.0.0.1의 임시 포트에 띄워 확인한다 — 기본 포트(3546)는 건드리지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import http.client
import logging
import socket
import threading
import uuid

import pytest

import Core.speech.audio_store as audio_store


@pytest.fixture
def file_server(tmp_path, monkeypatch):
    """AUDIO_SAVE_PATH를 tmp로 돌리고 임시 포트에 음성 파일 서버를 띄운다. (host, port, 폴더)를 준다."""
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(tmp_path))
    server = audio_store.AudioFileServer(("127.0.0.1", 0), audio_store.AudioFileHandler)
    thread = threading.Thread(target=server.serve_forever, kwargs={"poll_interval": 0.05}, daemon=True)
    thread.start()
    try:
        yield "127.0.0.1", server.server_address[1], tmp_path
    finally:
        server.shutdown()
        server.server_close()
        thread.join(timeout=5)


def _get(host, port, path, method="GET", timeout=5.0):
    conn = http.client.HTTPConnection(host, port, timeout=timeout)
    try:
        conn.request(method, path)
        resp = conn.getresponse()
        return resp.status, resp.read()
    finally:
        conn.close()


def _wav(folder, data=b"RIFFfakewav"):
    name = f"{uuid.uuid4()}.wav"
    (folder / name).write_bytes(data)
    return name


def test_serves_uuid_wav_at_root_and_legacy_audio_prefix(file_server):
    host, port, folder = file_server
    name = _wav(folder)
    assert _get(host, port, f"/{name}") == (200, b"RIFFfakewav")
    assert _get(host, port, f"/audio/{name}") == (200, b"RIFFfakewav")
    assert _get(host, port, f"/{name}?t=1")[0] == 200


def test_head_of_uuid_wav_answers_without_body(file_server):
    host, port, folder = file_server
    name = _wav(folder)
    assert _get(host, port, f"/{name}", method="HEAD") == (200, b"")


@pytest.mark.parametrize("path", ["/", "/audio/", "/audio", "/?C=M;O=D", "/sub/"])
def test_folder_listing_is_404(file_server, path):
    host, port, folder = file_server
    _wav(folder)
    (folder / "sub").mkdir()
    status, body = _get(host, port, path)
    assert status == 404
    assert b".wav" not in body


@pytest.mark.parametrize("name", ["notes.txt", "song.wav", "1234.wav", "x" * 36 + ".wav"])
def test_names_other_than_uuid_wav_are_404(file_server, name):
    host, port, folder = file_server
    (folder / name).write_bytes(b"data")
    assert _get(host, port, f"/{name}")[0] == 404
    assert _get(host, port, f"/audio/{name}")[0] == 404


def test_missing_uuid_wav_is_404(file_server):
    host, port, _folder = file_server
    assert _get(host, port, f"/{uuid.uuid4()}.wav")[0] == 404


def test_idle_connection_does_not_block_other_downloads(file_server):
    """요청을 보내지 않는 연결이 하나 열려 있어도 다른 내려받기는 바로 처리된다(요청별 스레드)."""
    host, port, folder = file_server
    name = _wav(folder)
    idle = socket.create_connection((host, port), timeout=5)
    try:
        assert _get(host, port, f"/{name}", timeout=3.0) == (200, b"RIFFfakewav")
    finally:
        idle.close()


def test_server_uses_threads_and_handler_time_limit():
    assert issubclass(audio_store.AudioFileServer, audio_store.http.server.ThreadingHTTPServer)
    assert audio_store.AudioFileServer.daemon_threads is True
    assert audio_store.AudioFileHandler.timeout == audio_store.AUDIO_HANDLER_TIMEOUT_SEC
    assert 0 < audio_store.AUDIO_HANDLER_TIMEOUT_SEC <= 30


def test_bind_failure_reason_is_logged(monkeypatch, caplog):
    """포트를 못 잡으면 사유를 시도마다 남기고, 끝내 실패하면 오류 한 줄을 남긴다(예전엔 조용히 삼켰다)."""
    class BusyServer:
        def __init__(self, addr, handler):
            raise OSError(10048, "address already in use")

    monkeypatch.setattr(audio_store, "AudioFileServer", BusyServer)
    monkeypatch.setattr(audio_store.time, "sleep", lambda s: None)
    with caplog.at_level(logging.WARNING, logger="server.audio"):
        audio_store.start_file_server()
    warnings = [r for r in caplog.records if r.levelno == logging.WARNING]
    errors = [r for r in caplog.records if r.levelno >= logging.ERROR]
    assert len(warnings) == 5 and all("address already in use" in r.getMessage() for r in warnings)
    assert len(errors) == 1 and str(audio_store.FILE_SERVER_PORT) in errors[0].getMessage()


# ── 접속 토큰(보안 S2 2단계) — 메인 서버와 같은 규칙, 음성 URL은 쿼리 token= ─────────────────────

TOKEN = "Tok_abcdefghijklmnop1234"


@pytest.fixture
def as_remote(monkeypatch):
    """임시 서버는 127.0.0.1에 묶여 있다 — 다른 기기에서 온 요청처럼 보이게 루프백 판정을 끈다."""
    from Core.runtime import access_guard
    monkeypatch.setattr(access_guard, "is_loopback", lambda host: False)


def _get_with(host, port, path, headers):
    conn = http.client.HTTPConnection(host, port, timeout=5.0)
    try:
        conn.request("GET", path, headers=headers)
        resp = conn.getresponse()
        return resp.status, resp.read(), dict(resp.getheaders())
    finally:
        conn.close()


def test_token_off_keeps_serving_other_devices(file_server, as_remote):
    host, port, folder = file_server
    name = _wav(folder)
    assert _get(host, port, f"/{name}") == (200, b"RIFFfakewav")


def test_token_on_other_device_needs_query_token(file_server, as_remote):
    from Core.runtime import secrets
    host, port, folder = file_server
    name = _wav(folder)
    secrets.set_access_token(TOKEN)
    assert _get(host, port, f"/{name}")[0] == 401
    assert _get(host, port, f"/{name}?token=wrong-wrong-wrong-0")[0] == 401
    assert _get(host, port, f"/{name}?token={TOKEN}") == (200, b"RIFFfakewav")
    assert _get(host, port, f"/audio/{name}?token={TOKEN}") == (200, b"RIFFfakewav")


def test_token_on_bearer_header_also_works(file_server, as_remote):
    from Core.runtime import secrets
    host, port, folder = file_server
    name = _wav(folder)
    secrets.set_access_token(TOKEN)
    status, body, _ = _get_with(host, port, f"/{name}", {"Authorization": f"Bearer {TOKEN}"})
    assert (status, body) == (200, b"RIFFfakewav")


def test_token_on_this_computer_needs_no_token(file_server):
    from Core.runtime import secrets
    host, port, folder = file_server
    name = _wav(folder)
    secrets.set_access_token(TOKEN)
    assert _get(host, port, f"/{name}") == (200, b"RIFFfakewav")


def test_token_failures_are_rate_limited(file_server, as_remote):
    from Core.runtime import access_guard, secrets
    host, port, folder = file_server
    name = _wav(folder)
    secrets.set_access_token(TOKEN)
    for _ in range(access_guard.FAILURE_LIMIT):
        assert _get(host, port, f"/{name}")[0] == 401
    status, _body, headers = _get_with(host, port, f"/{name}?token={TOKEN}", {})
    assert status == 429 and int(headers["Retry-After"]) >= 1
