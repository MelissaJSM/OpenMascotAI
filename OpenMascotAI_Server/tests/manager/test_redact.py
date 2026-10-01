# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_redact.py
# 진단 묶음 가리기 규칙(보고서 F12) — 순수 함수. 사용자 폴더 이름(W2 Ui/web/js/redact.js와 같은 규칙), 비밀값(알고 있는 값·
# Bearer·--api-key·주소의 token=·키 모양), 대화 원문(서버 로그 중 대화 문장을 싣는 줄의 그 부분과 이어지는 줄, LLM 표식 줄).
# 진단 줄·필수 파일 줄처럼 대화가 아닌 줄은 그대로 남아야 한다(문의 자료로 쓸모가 있게).
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re

import pytest

from Core.manager import redact

U, S, C = redact.USER_PLACEHOLDER, redact.SECRET_PLACEHOLDER, redact.CONVERSATION_PLACEHOLDER


# ── 사용자 폴더 이름 ──────────────────────────────────────────────────────────
@pytest.mark.parametrize("raw, want", [
    (r"C:\Users\Melissa\Documents\m.gguf", rf"C:\Users\{U}\Documents\m.gguf"),
    ("C:/Users/Melissa/Models/x", f"C:/Users/{U}/Models/x"),
    (r"'C:\\Users\\Melissa\\Models\\x'", rf"'C:\\Users\\{U}\\Models\\x'"),     # 파이썬 repr(역슬래시 두 개)
    (r"D:\users\jane doe\voices\a.wav", rf"D:\users\{U}\voices\a.wav"),        # 띄어 쓴 이름 + 대소문자
    (r"경로: C:\Users\Melissa", rf"경로: C:\Users\{U}"),
    ("/home/mel/models/a.gguf", f"/home/{U}/models/a.gguf"),
    ("/Users/mel/Library", f"/Users/{U}/Library"),
    ("Lib/GptSoVits/Emotions/neutral.wav", "Lib/GptSoVits/Emotions/neutral.wav"),
])
def test_user_folder_names_are_masked(raw, want):
    assert redact.mask_user_paths(raw) == want
    assert redact.mask_user_paths(want) == want          # 두 번 넣어도 같다


def test_user_folder_rules_match_the_web_panel_copy():
    """웹 [진단 정보 복사](Ui/web/js/redact.js)와 같은 글자의 규칙이다 — 한쪽만 고치면 여기서 잡힌다."""
    path = os.path.join(os.path.dirname(__file__), "..", "..", "Ui", "web", "js", "redact.js")
    with open(path, encoding="utf-8") as f:
        src = f.read()
    block = src[src.index("export const USER_DIR_PATTERNS"):]
    js = re.findall(r"source: String\.raw`([^`]*)`", block[:block.index("];")])
    assert js == [p.pattern for p in redact.USER_DIR_PATTERNS]


# ── 비밀값 ───────────────────────────────────────────────────────────────────
def test_known_secret_values_are_masked_anywhere():
    line = "connecting with key sk-live-0123456789abcdef and token Tok_abcdefghijklmnop1234!"
    out = redact.mask_secrets(line, known=("sk-live-0123456789abcdef", "Tok_abcdefghijklmnop1234", "", "abc"))
    assert "0123456789abcdef" not in out and "Tok_abcdefghijklmnop1234" not in out
    assert out.count(S) == 2


@pytest.mark.parametrize("raw, leaked", [
    ("Authorization: Bearer abcdefghijklmnop1234", "abcdefghijklmnop1234"),
    ("args: --api-key 6f1e2d3c4b5a69788796a5b4c3d2e1f0 --port 3983", "6f1e2d3c4b5a69788796a5b4c3d2e1f0"),
    ("GET /ws?client=1&token=Tok_abcdefghijklmnop1234 HTTP/1.1", "Tok_abcdefghijklmnop1234"),
    ('{"api_key": "AKIA-very-secret-value"}', "AKIA-very-secret-value"),
    ("password=hunter2hunter2", "hunter2hunter2"),
    ("OpenAI error with sk-proj-ABCDEFGHIJKLMNOPQRSTUV123456", "ABCDEFGHIJKLMNOPQRSTUV123456"),
    ("key AIzaSyA1234567890abcdefghijklmnopqrstu used", "AIzaSyA1234567890abcdefghijklmnopqrstu"),
    ("hf_abcdefghijklmnopqrstuvwxyz012345 token", "hf_abcdefghijklmnopqrstuvwxyz012345"),
])
def test_secret_shapes_are_masked(raw, leaked):
    out = redact.mask_secrets(raw)
    assert leaked not in out and S in out


def test_ordinary_lines_keep_their_text():
    for line in ("[필수 파일] 점검: 7/7 정상", "LLM 서버 시작: --port 3982 -c 26624", "[진단] 원인: 포트 3545를 다른 프로그램이 씁니다"):
        assert redact.mask_secrets(line) == line
        assert redact.mask_conversation_line(line) == (line, False)


# ── 대화 원문 ─────────────────────────────────────────────────────────────────
MAIN = "[12:00:01][system][INFO] [2026-10-01 12:00:01] [main] "


@pytest.mark.parametrize("line, secret, kept", [
    (MAIN + "🗣️ TTS 요청: '오늘 병원 가는 날이야' (감정: happy -> happy)", "병원", "(감정: happy -> happy)"),
    (MAIN + "[system.emotion_analyzer] 입력: '오늘 병원 가는 날이야' -> 예측: 기쁨 (신뢰도: 0.9000)", "병원", "-> 예측: 기쁨"),
    (MAIN + "[server.handlers] 🔔 Notification[c1] App: KakaoTalk -> Msg: 엄마가 전화하래요 (notification)", "엄마",
     "App: KakaoTalk"),
    (MAIN + "[system.rag] 🚀 [DDGS Search] 카테고리: text | 검색어: 서울 내과 병원", "내과", "카테고리: text"),
    (MAIN + "🌐 [web_search] 네트워크 검색 (5건): 서울 내과 병원", "내과", "[web_search]"),
    (MAIN + "📄 [read_webpage] 본문 1200자: https://example.com/health/me", "example.com", "[read_webpage]"),
    (MAIN + "⚠️ [Extract] 추출 실패 (https://example.com/a): HTTP 404", "example.com", "[Extract]"),
    (MAIN + "⚠️ Observe lookup 실패 (Timeout) — 김철수 배우", "김철수", "Observe lookup"),
    (MAIN + "⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {\"utterance\": \"안녕\"}", "utterance", "JSON 파싱 실패"),
    (MAIN + "Raw Response: {'content': '비밀 이야기'}", "비밀", "Raw Response"),
    (MAIN + "⚠️ [기억] 상한 80건 도달 — 추가 무시: 사용자는 고양이를 키운다", "고양이", "상한 80건"),
    ("[12:00:01][system.memory][INFO] 기억 추가: #12 (profile) 사용자는 고양이를 키운다", "고양이", "#12 (profile)"),
    (MAIN + "[server.handlers] [JARVIS] type_text(text=내 비밀번호는 1234) → ok=True err=None", "비밀번호",
     "→ ok=True err=None"),
    (MAIN + "❌ TTS 서버 오류 (500): text '병원 가는 날' failed", "병원", "TTS 서버 오류 (500)"),
    (MAIN + "⚠️ API 400 (재시도 규칙 없음): Invalid input '병원'", "병원", "API 400"),
    (MAIN + "[server.handlers] 👀 Observe seg[c1] evidence: 사용자가 은행 앱을 봄", "은행", "evidence"),
    (MAIN + "🔹 LLM 응답: 병원은 오후 3시예요", "병원", "🔹"),
    ("[12:00:01][llm][INFO] 🔸 프롬프트: 비밀", "비밀", "🔸"),
])
def test_conversation_text_is_masked(line, secret, kept):
    out, masked = redact.mask_conversation_line(line)
    assert masked is True
    assert secret not in out and C in out and kept in out


def test_generic_text_arguments_are_masked():
    out, masked = redact.mask_conversation_line("tool call send_message(query=친구에게 사랑해, n=3)")
    assert masked is True and "사랑해" not in out and "n=3" in out


def test_continuation_lines_after_a_masked_line_are_masked_too():
    lines = [
        MAIN + "🗣️ TTS 요청: '첫 줄",
        MAIN + "둘째 줄도 대화' (감정: neutral -> neutral)",
        MAIN + "[server.app] 다음 기록",
        MAIN + "Traceback (most recent call last):",
        MAIN + '  File "x.py", line 1, in <module>',
    ]
    out = redact.redact_log_lines(lines)
    assert "첫 줄" not in out[0] and "둘째 줄" not in out[1] and out[1].startswith(MAIN)
    assert out[2] == lines[2] and out[3] == lines[3] and out[4] == lines[4]   # 대화가 아닌 기록·트레이스백은 그대로


def test_redact_log_lines_combines_all_rules():
    lines = [
        r"[12:00:00][system.manager][INFO] 모델 경로 C:\Users\Melissa\Models\a.gguf",
        MAIN + "🗣️ TTS 요청: '안녕' (감정: neutral -> neutral)",
        "[12:00:02][system][INFO] Authorization: Bearer abcdefghijklmnop1234",
        "[12:00:03][system][INFO] 내 키 sk-known-secret-value-123 노출",
    ]
    out = redact.redact_log_lines(lines, known_secrets=("sk-known-secret-value-123",))
    joined = "\n".join(out)
    for leaked in ("Melissa", "안녕", "abcdefghijklmnop1234", "sk-known-secret-value-123"):
        assert leaked not in joined
    assert U in out[0] and C in out[1] and S in out[2] and S in out[3]


def test_multiline_messages_are_split_before_masking():
    out = redact.redact_log_lines(["[12:00:00][system][ERROR] 실패\n" + MAIN + "🗣️ TTS 요청: '비밀' (감정: a -> a)"])
    assert len(out) == 2 and "비밀" not in out[1]


# ── TTS 프로세스 줄(검토 S8 #1) — 알려진 안전 줄만 남기고 전부 가린다 ────────────────────────
TTS = "[22:00:01][system][INFO] [2026-10-01 22:00:01] [tts-proc] "
TTS_FILE = "[2026-10-01 22:00:01][system][INFO] [2026-10-01 22:00:01] [tts-proc] "     # 진단 로그 파일 형식
SECRET_TEXT = "오늘은 민수랑 강남역에서 만나기로 했지?"


def _engine_output(prefix, text_lines, segments):
    """Lib/GptSoVits/GPT_SoVITS/onnx_infer/frontend.py가 합성마다 찍는 그대로 — 머리 줄, 원문(줄바꿈이면 여러 줄),
    문장 분리 머리 줄, 문장 리스트(print(list)), 특징 추출 머리 줄."""
    return ([prefix + "############ 텍스트 분할 ############", prefix + "실제 입력된 목표 텍스트:"]
            + [prefix + line for line in text_lines]
            + [prefix + "실제 입력된 목표 텍스트(문장 분리 후):", prefix + repr(segments),
               prefix + "############ 텍스트 특징 추출 ############"])


@pytest.mark.parametrize("prefix", [TTS, TTS_FILE])
def test_tts_engine_echo_of_the_sentence_is_masked(prefix):
    lines = _engine_output(prefix, [SECRET_TEXT, "둘째 줄: 병원은 3시야"], [SECRET_TEXT, "둘째 줄: 병원은 3시야"])
    out = redact.redact_log_lines(lines)
    joined = "\n".join(out)
    for leaked in ("민수", "강남역", "병원"):
        assert leaked not in joined, leaked
    assert len(out) == len(lines) and all(o.startswith(prefix) for o in out)
    # 내용 없는 머리 줄은 남겨 합성이 있었는지는 보인다
    assert out[0] == lines[0] and out[1] == lines[1] and out[-1] == lines[-1]
    assert out[2] == prefix + C and out[5] == prefix + C


def test_tts_process_keeps_only_known_safe_lines():
    keep = [
        "✅ ONNX 백엔드로 기동 (device=auto)",
        "🔒 TTS 제어 라우트 비활성(/control, /set_gpt_weights) · 모든 요청에 기동 키 확인",
        "[onnx_infer] providers: ['WebGpuExecutionProvider', 'CPUExecutionProvider']",
        "[onnx_infer] GPU 지정: NVIDIA RTX A6000 (LUID=12345)",
        "INFO:     Started server process [1234]",
        "INFO:     Waiting for application startup.",
        "INFO:     Application startup complete.",
        "INFO:     Uvicorn running on http://127.0.0.1:4595 (Press CTRL+C to quit)",
        'INFO:     127.0.0.1:50123 - "POST /tts HTTP/1.1" 400 Bad Request',
        "Traceback (most recent call last):",
        '  File "C:\\x\\api_v2.py", line 410, in tts_handle',
        "onnxruntime.capi.onnxruntime_pybind11_state.Fail: [ONNXRuntimeError] : 1 : FAIL : bad node",
    ]
    for line in keep:
        assert redact.redact_log_lines([TTS + line]) == [TTS + line], line


@pytest.mark.parametrize("line, leaked", [
    ("오늘은 민수랑 강남역에서 만나기로 했지?", "민수"),
    ("['오늘은 민수랑 강남역에서 만나기로 했지?']", "민수"),
    ('INFO:     127.0.0.1:50123 - "GET /tts?text=민수랑+만나 HTTP/1.1" 200 OK', "민수"),   # 주소에 실린 문장
    ("ValueError: cannot convert '민수랑 만나'", "민수"),                                 # 예외 문구는 이름만 남긴다
    ("    phones = g2p(text)  # 민수", "민수"),
    ("Building something with 민수", "민수"),                                            # 모르는 줄은 전부 가린다
])
def test_tts_process_unknown_or_text_lines_are_masked(line, leaked):
    out = redact.redact_log_lines([TTS + line])[0]
    assert leaked not in out and out.startswith(TTS) and C in out


# 실제 형식 표본(검토 S8 3차, 이 PC onnxruntime 1.27 실측) — 실행 중 GPU 오류의 단서라 묶음에 남아야 한다
ORT_LOG_W = ("2026-10-01 23:23:01.0009063 [W:onnxruntime:, transformer_memcpy.cc:74 "
             "onnxruntime::MemcpyTransformer::ApplyImpl] 4 Memcpy nodes are added to the graph for DmlExecutionProvider.")
ORT_LOG_E = ("2026-10-01 23:23:01.0009063 [E:onnxruntime:, sequential_executor.cc:516 onnxruntime::ExecuteKernel] "
             "Non-zero status code returned while running MatMul node. Status Message: DML 887A0005")


@pytest.mark.parametrize("line", [
    ORT_LOG_W, ORT_LOG_E,
    "2026-10-01 23:23:01 [I:onnxruntime:, inference_session.cc:1700 Initialize] Session successfully initialized.",
    "2026-10-01 23:23:01.123 [F:onnxruntime:Default, env.cc:228 ThreadMain] pthread_setaffinity_np failed",
    "[W:onnxruntime:, transformer_memcpy.cc:74 ApplyImpl] 4 Memcpy nodes are added",
    "onnxruntime.capi.onnxruntime_pybind11_state.InvalidProtobuf: [ONNXRuntimeError] : 7 : INVALID_PROTOBUF : "
    "Failed to load model because protobuf parsing failed.",
    "onnxruntime.capi.onnxruntime_pybind11_state.InvalidArgument: [ONNXRuntimeError] : 2 : INVALID_ARGUMENT : "
    "Unexpected input data type. Actual: (tensor(float)) , expected: (tensor(int64))",
    "onnxruntime.capi.onnxruntime_pybind11_state.RuntimeException: [ONNXRuntimeError] : 6 : RUNTIME_EXCEPTION : DML device removed",
    "ERROR:    [Errno 10048] error while attempting to bind on address ('127.0.0.1', 4595): "
    "only one usage of each socket address (protocol/network address/port) is normally permitted",
])
def test_tts_runtime_diagnostics_survive(line):
    assert redact.redact_log_lines([TTS + line]) == [TTS + line]


def test_tts_onnx_errors_keep_the_message_but_mask_the_user_folder():
    """[ONNXRuntimeError]면 예외 이름(NoSuchFile 등)과 상관없이 남기되, 메시지 속 사용자 폴더 이름은 가린다."""
    line = (TTS + "onnxruntime.capi.onnxruntime_pybind11_state.NoSuchFile: [ONNXRuntimeError] : 3 : NO_SUCHFILE : "
            "Load model from C:\\Users\\Melissa\\m\\t2s.onnx failed:File doesn't exist")
    out = redact.redact_log_lines([line])[0]
    assert "NO_SUCHFILE" in out and "Melissa" not in out and f"C:\\Users\\{U}\\m\\t2s.onnx" in out
    out = redact.redact_log_lines([TTS + "FileNotFoundError: [Errno 2] No such file or directory: "
                                         "'C:\\\\Users\\\\Melissa\\\\m\\\\bert'"])[0]
    assert "[Errno 2] No such file or directory" in out and "Melissa" not in out


@pytest.mark.parametrize("line", [
    "2026-10-01 23:23:01.0009063 오늘은 민수랑 강남역에서 만나기로 했지?",               # 시각만 앞에 붙은 글
    "2026-10-01 23:23:01 [onnxruntime] 민수랑 만나",
    "ValueError: [ONNX-like] 민수랑 만나",
    "ERROR:    민수랑 만나",
])
def test_lines_that_only_resemble_diagnostics_are_still_masked(line):
    out = redact.redact_log_lines([TTS + line])[0]
    assert "민수" not in out and C in out


def test_tts_exception_line_keeps_the_exception_name():
    assert redact.redact_log_lines([TTS + "ValueError: cannot convert '민수'"]) == [TTS + "ValueError: " + C]
    assert redact.redact_log_lines([TTS + "KeyboardInterrupt"]) == [TTS + "KeyboardInterrupt"]


def test_tts_lines_inside_the_diagnostics_bundle_text_flow():
    """관리 패널 로그(재생 버퍼)에서 [tts-proc] 줄이 다른 프로세스 줄 사이에 섞여도 원문이 한 번도 남지 않는다."""
    lines = ([MAIN + "🗣️ TTS 요청: '" + SECRET_TEXT + "' (감정: neutral -> neutral)"]
             + _engine_output(TTS, [SECRET_TEXT], [SECRET_TEXT])
             + [MAIN + "[server.app] TTS 워밍업 완료 (1.2s)"])
    joined = "\n".join(redact.redact_log_lines(lines))
    assert joined.count("민수") == 0 and "TTS 워밍업 완료" in joined


# ── 관찰 줄의 화면 내용(검토 S8 #2) — 표본은 실제 로그 함수가 찍는 그대로 만든다(칸 순서가 바뀌면 여기서 드러난다) ──
def _gate_line(caplog, lookup, reason="continued:hash"):
    """Core/observe/handler._log_gate가 실제로 찍는 줄(메인 서버 앞머리를 붙인 관리 패널 로그 모양)."""
    from Core.observe import handler as observe_handler
    from Core.observe.gate import Decision, FrameMeta
    caplog.clear()
    with caplog.at_level(logging.INFO, logger="server.handlers"):
        observe_handler._log_gate("c1", Decision(action="pass", rule="pass", distance=3),
                                  FrameMeta(process="chrome.exe", title="창 제목"), "normal", 5.0,
                                  llm_ms=10.0, lookup_q=lookup, note="yes", reason=reason)
    (record,) = [r for r in caplog.records if "Observe gate" in r.getMessage()]
    return MAIN + "[server.handlers] " + record.getMessage()


def _segment_line(caplog, act, subj):
    """Core/observe/handler._log_segment가 실제로 찍는 INFO 줄(근거 evidence는 DEBUG라 빠진다)."""
    from Core.observe import handler as observe_handler
    from Core.observe.timeline import Observation
    obs = Observation(evidence="화면 근거", app="KakaoTalk", activity=act, subject=subj, confidence="high",
                      same_as_previous=False)
    caplog.clear()
    with caplog.at_level(logging.INFO, logger="server.handlers"):
        observe_handler._log_segment("c1", True, obs, obs, 100.0)
    (record,) = [r for r in caplog.records if "Observe seg" in r.getMessage() and r.levelno == logging.INFO]
    return MAIN + "[server.handlers] " + record.getMessage()


def test_observe_gate_line_masks_the_lookup_query(caplog):
    out, masked = redact.mask_conversation_line(_gate_line(caplog, "홍길동 병원 진료 예약"))
    assert masked and "홍길동" not in out and f"lookup={C} note=yes" in out
    assert "proc=chrome.exe" in out and "reason=continued:hash" in out and "dist=3" in out
    # 검색어가 없으면(-) 그대로 — 가릴 것이 없다
    line = _gate_line(caplog, None)
    assert "lookup=- note=yes" in line and redact.mask_conversation_line(line) == (line, False)


def test_observe_gate_reason_keeps_codes_but_not_free_text(caplog):
    """reason은 서버가 코드(continued:hash·gated:api_guard:hourly 등)만 넣지만, 글이 들어오면 가린다(방어)."""
    line = _gate_line(caplog, None, reason="gated:api_guard:hourly")
    assert redact.mask_conversation_line(line) == (line, False)
    out, masked = redact.mask_conversation_line(_gate_line(caplog, None, reason="사용자가 카톡으로 민수와 대화 중"))
    assert masked and "민수" not in out and out.endswith(f"reason={C}")


def test_observe_segment_line_masks_activity_and_subject(caplog):
    out, masked = redact.mask_conversation_line(_segment_line(caplog, "민수와 카카오톡 대화", "민수"))
    assert masked and "민수" not in out
    assert f"act={C} app=KakaoTalk/KakaoTalk subj={C} conf=high" in out
    line = _segment_line(caplog, "unknown", "unknown")
    assert "act=unknown app=" in line and redact.mask_conversation_line(line) == (line, False)


# ── 토큰 수 줄은 남긴다(검토 S8 #4) ─────────────────────────────────────────────────
@pytest.mark.parametrize("line", [
    MAIN + "📈 [usage] prompt=1234 completion=56 total=1290",
    MAIN + "📈 [usage] prompt=None completion=None",
    MAIN + "[LLM 토큰] 용도=chat 평가 1200(재사용 1100) 35ms 생성 56",
])
def test_token_count_lines_survive(line):
    assert redact.mask_conversation_line(line) == (line, False)


def test_text_arguments_are_still_masked_up_to_the_next_field():
    out, masked = redact.mask_conversation_line("call foo(prompt=안녕 비밀 이야기 n=3)")
    assert masked and "비밀" not in out and "n=3" in out
