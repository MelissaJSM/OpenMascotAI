"""server_config.PORTS 값이 실제 사용처까지 배선되는지 검증한다.

회귀 재현: 메인 서버는 system_controller가 host/port를 리터럴로 하드코딩해
config.json의 MAIN_SERVER_PORT가 조용히 무시됐고, 오디오 파일 서버는
AUDIO_SERVER_HOST와 무관하게 항상 모든 인터페이스("")에 바인딩됐다.
"""
import pytest

import Core.speech.audio_store as audio_store
import Core.runtime.server_config as server_config
from Core.manager.supervisor import Supervisor
from Core.runtime.process_utils import probe_host


@pytest.mark.parametrize("bind_host,expected", [
    ("0.0.0.0", "127.0.0.1"),
    ("::", "127.0.0.1"),
    ("", "127.0.0.1"),
    ("127.0.0.1", "127.0.0.1"),
    ("192.168.0.7", "192.168.0.7"),
])
def test_probe_host_normalizes_wildcard(bind_host, expected):
    """바인딩용 와일드카드 주소는 접속(프로브) 대상이 될 수 없으므로 루프백으로 바꾼다."""
    assert probe_host(bind_host) == expected


def test_supervisor_defaults_follow_ports():
    """host/port를 넘기지 않으면 PORTS.MAIN_SERVER_HOST/PORT를 따라야 한다."""
    sup = Supervisor(bus=None, workdir=".", module_spec="dummy:app")
    assert sup.host == server_config.PORTS.MAIN_SERVER_HOST
    assert sup.port == server_config.PORTS.MAIN_SERVER_PORT


def test_supervisor_host_follows_a_later_bind_change(monkeypatch):
    """관리 패널의 '다른 기기에서 접속 허용'(ALLOW_REMOTE)이 바인드 주소를 바꾸면 패널을 다시 켜지 않아도 다음 기동
    (설정 적용 뒤 재시작)이 새 주소로 뜬다(보안 S2 2단계). 직접 넘긴 host는 그대로다."""
    sup = Supervisor(bus=None, workdir=".", module_spec="dummy:app")
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "0.0.0.0")
    assert sup.host == "0.0.0.0"
    _prog, args = sup._best_server_cmd_program_args("python")
    assert args[args.index("--host") + 1] == "0.0.0.0"
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "127.0.0.1")
    assert sup.host == "127.0.0.1"
    explicit = Supervisor(bus=None, workdir=".", module_spec="dummy:app", host="10.1.2.3")
    assert explicit.host == "10.1.2.3"


def test_main_server_ignores_proxy_headers():
    """메인 서버는 프록시 머리글(X-Forwarded-For 등)로 접속 주소를 바꾸지 않는다(보안 S2 2단계) — 접속 토큰의 루프백 면제는
    실제 접속 주소로만 판정하고, 환경 변수로 신뢰 범위가 넓어지는 길도 닫는다."""
    sup = Supervisor(bus=None, workdir=".", module_spec="dummy:app")
    _prog, args = sup._best_server_cmd_program_args("python")
    assert "--no-proxy-headers" in args and "--proxy-headers" not in args


def test_file_server_binds_configured_host(monkeypatch):
    """오디오 파일 서버는 AUDIO_SERVER_HOST/PORT로 바인딩해야 한다."""
    captured = {}

    class FakeServer:
        def __init__(self, addr, handler):
            captured["addr"] = addr

        def serve_forever(self):
            pass

    monkeypatch.setattr(audio_store, "AudioFileServer", FakeServer)
    audio_store.start_file_server()
    assert captured["addr"] == (
        server_config.PORTS.AUDIO_SERVER_HOST,
        server_config.PORTS.AUDIO_SERVER_PORT,
    )


def test_apply_reads_main_and_audio_overrides():
    """config.json의 MAIN_SERVER_HOST/PORT, AUDIO_SERVER_HOST/PORT 키가 반영돼야 한다."""
    try:
        server_config._apply({
            "MAIN_SERVER_HOST": "127.0.0.1",
            "MAIN_SERVER_PORT": 4001,
            "AUDIO_SERVER_HOST": "127.0.0.1",
            "AUDIO_SERVER_PORT": 4002,
        })
        assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
        assert server_config.PORTS.MAIN_SERVER_PORT == 4001
        assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"
        assert server_config.PORTS.AUDIO_SERVER_PORT == 4002
    finally:
        # _apply는 전역 설정 전체를 덮어쓰므로 config.json 기준으로 원상 복구
        server_config.reload()


# ── 음성 파일 서버 중복 바인드 (S3 검토 후속) ──────────────────────────────────
# 윈도우의 SO_REUSEADDR는 TIME_WAIT 재사용이 아니라 "이미 듣고 있는 주소·포트에 함께 바인드"를 허용한다(둘 다 켰을 때) —
# 남은 이전 메인이나 같은 옵션을 쓰는 다른 프로그램이 같은 주소의 3546을 쥐고 있어도 바인드가 성공해 실패 로그가 안 났다.
# 실제 서버 두 개를 127.0.0.1의 임시 포트에 묶어 본다 — 기본 포트(3546)는 건드리지 않는다.

def test_audio_server_cannot_bind_a_port_another_audio_server_holds():
    first = audio_store.AudioFileServer(("127.0.0.1", 0), audio_store.AudioFileHandler)
    try:
        port = first.server_address[1]
        with pytest.raises(OSError):
            second = audio_store.AudioFileServer(("127.0.0.1", port), audio_store.AudioFileHandler)
            second.server_close()
    finally:
        first.server_close()


def test_start_file_server_logs_bind_failure_when_the_port_is_taken(monkeypatch, caplog):
    """포트를 이미 다른 음성 파일 서버가 쥐고 있으면 시도마다 바인드 실패 경고, 끝내 오류 한 줄 — 몰래 함께 듣지 않는다."""
    import logging
    first = audio_store.AudioFileServer(("127.0.0.1", 0), audio_store.AudioFileHandler)
    served = []
    monkeypatch.setattr(audio_store.AudioFileServer, "serve_forever",
                        lambda self, *a, **kw: served.append(self.server_address))
    monkeypatch.setattr(audio_store, "FILE_SERVER_HOST", "127.0.0.1")
    monkeypatch.setattr(audio_store, "FILE_SERVER_PORT", first.server_address[1])
    monkeypatch.setattr(audio_store.time, "sleep", lambda s: None)
    try:
        with caplog.at_level(logging.WARNING, logger="server.audio"):
            audio_store.start_file_server()
    finally:
        first.server_close()
    assert served == [], "이미 쥔 포트에 두 번째 서버가 함께 바인드됐다"
    warnings = [r for r in caplog.records if r.levelno == logging.WARNING]
    errors = [r for r in caplog.records if r.levelno >= logging.ERROR]
    assert len(warnings) == 5 and "바인드 실패" in warnings[0].getMessage()
    assert len(errors) == 1


def test_audio_server_rebinds_right_after_serving_and_closing(tmp_path, monkeypatch):
    """옵션을 꺼도 직전 서버가 내려준 연결의 TIME_WAIT 때문에 재기동이 막히지 않는다(메인 /restart 직후 재바인드)."""
    import http.client
    import threading
    import uuid
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(tmp_path))
    name = f"{uuid.uuid4()}.wav"
    (tmp_path / name).write_bytes(b"RIFFfake")
    first = audio_store.AudioFileServer(("127.0.0.1", 0), audio_store.AudioFileHandler)
    port = first.server_address[1]
    thread = threading.Thread(target=first.serve_forever, kwargs={"poll_interval": 0.05}, daemon=True)
    thread.start()
    try:
        for _ in range(3):                            # 서버가 먼저 끊는 HTTP/1.0 응답 — 서버 쪽 TIME_WAIT가 남는다
            conn = http.client.HTTPConnection("127.0.0.1", port, timeout=5)
            conn.request("GET", f"/{name}")
            assert conn.getresponse().read() == b"RIFFfake"
            conn.close()
    finally:
        first.shutdown()
        first.server_close()
        thread.join(timeout=5)
    again = audio_store.AudioFileServer(("127.0.0.1", port), audio_store.AudioFileHandler)
    again.server_close()
