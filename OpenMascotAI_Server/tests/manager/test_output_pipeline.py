import logging

from Core.manager.output_pipeline import OutputPipeline


class ListHandler(logging.Handler):
    def __init__(self):
        super().__init__()
        self.records = []
    def emit(self, record): self.records.append(record)


def make_pipeline(name="llm"):
    sys_h, llm_h = ListHandler(), ListHandler()
    sys_lg = logging.getLogger(f"test.pipeline.sys.{name}")
    llm_lg = logging.getLogger(f"test.pipeline.llm.{name}")
    for lg, h in ((sys_lg, sys_h), (llm_lg, llm_h)):
        lg.handlers = [h]; lg.setLevel(logging.DEBUG); lg.propagate = False
    p = OutputPipeline(prefix=f"[{name}-proc]", logger=sys_lg, logger_llm=llm_lg)
    return p, sys_h, llm_h


def test_split_chunks_reassemble_lines():
    p, sys_h, _ = make_pipeline()
    p.feed("에러 발".encode("utf-8")[:5])           # 멀티바이트 문자("러") 중간 절단
    p.feed("에러 발".encode("utf-8")[5:] + b"\n")
    assert len(sys_h.records) == 1
    assert "에러 발" in sys_h.records[0].getMessage()


def test_cr_only_is_line_boundary():
    p, sys_h, _ = make_pipeline()
    p.feed(b"progress 10%\rprogress 20%\r")
    assert len(sys_h.records) == 2


def test_noisy_lines_hidden_but_kept_in_ring():
    p, sys_h, _ = make_pipeline()
    p.feed(b"GET /health 200\nreal error line\n")
    assert len(sys_h.records) == 1                      # 표시는 1줄만
    assert len(p.recent) == 2                           # 링버퍼에는 둘 다


def test_flush_emits_tail_without_newline():
    p, sys_h, _ = make_pipeline()
    p.feed(b"crashed without newline")
    assert len(sys_h.records) == 0
    p.flush()
    assert len(sys_h.records) == 1


def test_llm_lines_route_to_llm_logger():
    p, sys_h, llm_h = make_pipeline()
    p.feed("🔸 생성 시작\n".encode("utf-8"))
    assert len(llm_h.records) == 1 and len(sys_h.records) == 0


def test_error_line_classified_as_error_level():
    p, sys_h, _ = make_pipeline()
    p.feed(b"error: something failed\n")
    assert sys_h.records[0].levelno >= logging.ERROR


def test_pathological_64kb_without_newline_flushes():
    p, sys_h, _ = make_pipeline()
    p.feed(b"x" * 70000)
    assert len(sys_h.records) == 1                      # 통째로 밀어냄
    assert p.pending == b""


def test_all_known_benign_noise_lines_hidden_but_kept_in_ring():
    """스펙의 무해 소음 5종(NOISY_KEYWORDS)이 전부 표시에서 걸러지되 진단
    링버퍼에는 남아야 한다 (tests/test_server_control.py의 동일 취지 케이스 포팅)."""
    p, sys_h, _ = make_pipeline()
    lines = (
        b"0.01.140.996 E llama_init_from_model: failed to initialize the context: "
        b"Gemma4Assistant requires ctx_other to be set "
        b"(this warning is normal during memory fitting)",
        b"W srv load_model: [spec] failed to measure draft model memory: x",
        b"[W:onnxruntime:, session_state.cc:1367 onnxruntime::VerifyEachNodeIsAssignedToAnEp] Some nodes were not assigned",
        b"W load: control-looking token: 50 '' was not control-type",
        b"W load: special_eog_ids contains '' token",
    )
    for line in lines:
        p.feed(line + b"\n")
    assert len(sys_h.records) == 0
    assert len(p.recent) == len(lines)


def test_ansi_sequence_split_across_chunks_still_sanitized():
    """읽기 청크가 ANSI 시퀀스 중간에서 끊겨도(개행 전) 이어붙여 정화한다
    (tests/test_server_control.py::test_ingest_output_reassembles_ansi_split_across_chunks 포팅)."""
    p, sys_h, _ = make_pipeline()
    p.feed(b"\x1b[0;9")
    assert len(sys_h.records) == 0
    p.feed(b"3mchunked line\x1b[m\n")
    assert len(sys_h.records) == 1
    msg = sys_h.records[0].getMessage()
    assert "\x1b" not in msg
    assert "chunked line" in msg


def test_reset_clears_pending_and_ring_without_stale_merge():
    p, sys_h, _ = make_pipeline()
    p.feed(b"first line\n")                 # 링버퍼 채움, pending은 비워짐
    p.feed(b"stale tail without newline")   # pending 채움, 아직 표시 안 됨
    assert p.pending != b""
    assert len(p.recent) == 1

    p.reset()
    assert p.pending == b""
    assert len(p.recent) == 0

    p.feed(b"second line\n")
    assert len(sys_h.records) == 2
    assert "stale tail" not in sys_h.records[-1].getMessage()
    assert "second line" in sys_h.records[-1].getMessage()


def test_ring_maxlen_defaults_to_200():
    p, _, _ = make_pipeline()
    assert p.recent.maxlen == 200


def test_lowercase_and_uppercase_llm_prefix_route_to_llm_logger():
    p, sys_h, llm_h = make_pipeline()
    p.feed(b"[llm] lowercase prefixed line\n")
    p.feed(b"[LLM] uppercase prefixed line\n")
    assert len(llm_h.records) == 2
    assert len(sys_h.records) == 0


# ── 여러 줄 LLM 응답의 채널 연속성 (2026-09-07: JSON 응답이 "{"에서 끊겨 보이던 문제) ──

def _msgs(handler):
    return [r.getMessage().split("] ", 1)[1] for r in handler.records]


def test_multiline_llm_response_stays_in_llm_logger():
    p, sys_h, llm_h = make_pipeline()
    p.feed('🔹 LLM 응답: {\n  "emotion": "happy",\n  "text": "안녕"\n}\n'.encode("utf-8"))
    p.feed("[system.emotion_analyzer] 모델 로드\n".encode("utf-8"))
    assert _msgs(llm_h) == ['🔹 LLM 응답: {', '  "emotion": "happy",', '  "text": "안녕"', '}']
    assert _msgs(sys_h) == ["[llm-proc] [system.emotion_analyzer] 모델 로드"]


def test_multiline_llm_response_continues_across_chunks():
    p, sys_h, llm_h = make_pipeline()
    p.feed('🔹 LLM 응답: 첫 줄\n두 번째 줄'.encode("utf-8"))
    p.feed(" 이어짐\n세 번째 줄\n".encode("utf-8"))
    assert _msgs(llm_h) == ["🔹 LLM 응답: 첫 줄", "두 번째 줄 이어짐", "세 번째 줄"]
    assert sys_h.records == []


def test_new_record_after_llm_line_returns_to_system_logger():
    p, sys_h, llm_h = make_pipeline()
    p.feed("🔹 LLM 응답: 한 줄\n".encode("utf-8"))
    p.feed("⚠️ 경고 한 줄\nINFO:     127.0.0.1 - GET /x\nTraceback (most recent call last):\n  File \"x.py\"\n".encode("utf-8"))
    assert _msgs(llm_h) == ["🔹 LLM 응답: 한 줄"]
    assert [m.split("] ", 1)[1] for m in _msgs(sys_h)] == [
        "⚠️ 경고 한 줄", "INFO:     127.0.0.1 - GET /x",
        "Traceback (most recent call last):", '  File "x.py"']


def test_reset_clears_llm_continuation():
    p, sys_h, llm_h = make_pipeline()
    p.feed("🔹 LLM 응답: 한 줄\n".encode("utf-8"))
    p.reset()
    p.feed("이어지는 것처럼 보이는 줄\n".encode("utf-8"))
    assert _msgs(llm_h) == ["🔹 LLM 응답: 한 줄"]
    assert len(sys_h.records) == 1


# ── 서드파티 혼합 대소문자 경고 (2026-09-12: Dawn/WebGPU 한도 클램프 안내) ──

DAWN_LIMIT_WARNING = (
    b"Warning: maxDynamicUniformBuffersPerPipelineLayout artificially reduced "
    b"from 500000 to 16 to fit dynamic offset allocation limit."
)


def test_dawn_webgpu_limit_warning_hidden_but_kept_in_ring():
    """onnxruntime WebGPU EP(Dawn)가 장치 생성 때 찍는 한도 클램프 안내는
    실패가 아니라 정보성이다 — 표시에서 걸러지되 링버퍼에는 남아야 한다."""
    p, sys_h, llm_h = make_pipeline()
    p.feed(DAWN_LIMIT_WARNING + b"\n")
    assert sys_h.records == []
    assert llm_h.records == []
    assert len(p.recent) == 1


def test_mixed_case_warning_after_llm_line_returns_to_system_logger():
    """"Warning:"/"Error:"처럼 대소문자가 섞인 서드파티 줄도 새 레코드다 —
    직전 LLM 줄의 연속으로 오인돼 LLM 로그창에 붙으면 안 된다."""
    p, sys_h, llm_h = make_pipeline()
    p.feed("🔹 LLM 응답: 한 줄\n".encode("utf-8"))
    p.feed(b"Warning: some third-party notice\nError: another notice\n")
    assert _msgs(llm_h) == ["🔹 LLM 응답: 한 줄"]
    assert [m.split("] ", 1)[1] for m in _msgs(sys_h)] == [
        "Warning: some third-party notice", "Error: another notice"]


def test_line_timestamp_is_system_local_time(monkeypatch):
    """로그 줄 머리의 시각은 시스템 현지 시각이다 — Asia/Seoul 고정이면 관리 패널 자신의 로그(현지 시각)와
    어긋났다(보고서 D14). 형식 "[YYYY-MM-DD HH:MM:SS] "는 그대로."""
    from datetime import datetime, timedelta, timezone
    import Core.manager.output_pipeline as op

    class _LocalClock(datetime):
        @classmethod
        def now(cls, tz=None):
            instant = datetime(2026, 3, 1, 21, 7, 5, tzinfo=timezone(timedelta(hours=-5)))
            return instant.astimezone(tz) if tz is not None else cls(2026, 3, 1, 21, 7, 5)

    monkeypatch.setattr(op, "datetime", _LocalClock)
    p, sys_h, llm_h = make_pipeline()
    p.feed(b"server line\n")
    p.feed("🔸 LLM 줄\n".encode("utf-8"))
    assert [r.getMessage() for r in sys_h.records] == ["[2026-03-01 21:07:05] [llm-proc] server line"]
    assert [r.getMessage() for r in llm_h.records] == ["[2026-03-01 21:07:05] 🔸 LLM 줄"]
