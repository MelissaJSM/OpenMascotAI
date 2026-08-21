import socket

from Core.runtime.process_utils import is_port_free, sanitize_process_output


def test_is_port_free_detects_bound_port():
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        s.bind(("127.0.0.1", 0))
        s.listen(1)
        port = s.getsockname()[1]
        assert is_port_free("127.0.0.1", port) is False
    assert is_port_free("127.0.0.1", port) is True


def test_sanitize_strips_ansi_color_codes():
    """ANSI 색상 코드(ESC[0;93m 등)는 로그창에서 해석되지 않고 '←[0;93m'처럼
    그대로 보이므로 제거한다. 종료 시퀀스 ESC[m(파라미터 생략형)도 포함."""
    raw = b"\x1b[0;93m2026-08-03 warning text\x1b[m"
    assert sanitize_process_output(raw) == "2026-08-03 warning text"


def test_sanitize_removes_nul_bytes_from_utf16_mixed_output():
    """onnxruntime(Windows)가 UTF-16 문자열을 섞어 내보내면 UTF-8 디코딩 후
    NUL이 끼어 'w a r n i n g'처럼 글자가 벌어져 보인다 — NUL을 제거한다."""
    raw = "warning".encode("utf-16-le")
    assert sanitize_process_output(raw) == "warning"


def test_sanitize_passes_plain_utf8_through():
    raw = "한글 로그 [main] INFO: 정상 줄".encode("utf-8")
    assert sanitize_process_output(raw) == "한글 로그 [main] INFO: 정상 줄"


def test_sanitize_handles_utf16_ansi_combined():
    """실측 증상 재현: ORT가 색상 코드 포함 UTF-16을 내보내면 NUL이 낀 ANSI가
    된다. NUL 제거가 ANSI 제거보다 먼저여야 쪼개진 ESC가 재조립돼 매칭된다 —
    순서를 뒤집는 리팩터링을 이 테스트가 막는다."""
    raw = "\x1b[0;93m[W:onnxruntime] Some nodes were not assigned\x1b[m".encode("utf-16-le")
    assert sanitize_process_output(raw) == "[W:onnxruntime] Some nodes were not assigned"
