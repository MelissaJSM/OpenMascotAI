"""server_config.PORTS 값이 실제 사용처까지 배선되는지 검증한다.

회귀 재현: 메인 서버는 system_controller가 host/port를 리터럴로 하드코딩해
config.json의 MAIN_SERVER_PORT가 조용히 무시됐고, 오디오 파일 서버는
AUDIO_SERVER_HOST와 무관하게 항상 모든 인터페이스("")에 바인딩됐다.
"""
import pytest

import Core.server.audio_store as audio_store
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


def test_file_server_binds_configured_host(monkeypatch):
    """오디오 파일 서버는 AUDIO_SERVER_HOST/PORT로 바인딩해야 한다."""
    captured = {}

    class FakeTCPServer:
        allow_reuse_address = False

        def __init__(self, addr, handler):
            captured["addr"] = addr

        def serve_forever(self):
            pass

    monkeypatch.setattr(audio_store.socketserver, "TCPServer", FakeTCPServer)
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
