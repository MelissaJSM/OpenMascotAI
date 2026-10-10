# Core/runtime/failure_diagnosis.py 커버: 실시간 오류 줄 분류(classify_line)와
# 비정상 종료 진단(diagnose)의 시그니처 매칭·우선순위·폴백.
import logging

import pytest

from Core.runtime.failure_diagnosis import Diagnosis, classify_line, diagnose


# ── diagnose: 시그니처별 진단 ─────────────────────────────────────────

@pytest.mark.parametrize("line,summary_part,advice_part", [
    ("[Errno 10048] error while attempting to bind on address ('0.0.0.0', 3545)",
     "포트 충돌", "다른 프로그램"),
    ("OSError: [Errno 98] Address already in use",
     "포트 충돌", "다른 프로그램"),
    ("ggml_vulkan: failed to allocate device memory",
     "메모리 부족", "양자화"),
    ("torch.cuda.OutOfMemoryError: CUDA out of memory",
     "메모리 부족", "양자화"),
    ("llama_model_load: error loading model: failed to load model",
     "모델 로드 실패", "다시 다운로드"),
    ("gguf_init_from_file: invalid magic characters",
     "모델 로드 실패", "다시 다운로드"),
    ("ggml_vulkan: vk::PhysicalDevice error: ErrorInitializationFailed",
     "Vulkan", "드라이버"),
    ("FileNotFoundError: [Errno 2] No such file or directory: 'Models/LLM/x.gguf'",
     "파일 누락", "필수 파일"),
    ("PermissionError: [WinError 5] Access is denied",
     "권한", "관리자"),
    ("common_speculative: speculative decoding failed: draft vocab mismatch",
     "MTP", "MTP 사용"),
    ("srv  load_model: MTP head tensors not found in model",
     "MTP", "MTP 사용"),
    ("srv  load_model: failed to create MTP context",
     "MTP", "MTP 사용"),
    ("srv  load_model: failed to initialize speculative decoding context",
     "MTP", "MTP 사용"),
    ("spec  update_slots: draft model vocab must match target model to use speculation",
     "MTP", "MTP 사용"),
    ("ggml_cuda_init: failed to load cudart64_13.dll",
     "CUDA 런타임 DLL", "llama.cpp (CUDA)"),
    ("cuBLAS error: cublasLt64_12.dll not found",
     "CUDA 런타임 DLL", "llama.cpp (CUDA)"),
    ("ggml_cuda_init: CUDA driver version is insufficient for CUDA runtime version",
     "드라이버", "Vulkan"),
    ("ggml_cuda_init: failed to initialize CUDA: system has unsupported display driver / cuda driver combination",
     "드라이버", "Vulkan"),
    ("ggml_cuda_init: failed to initialize CUDA: no CUDA-capable device is detected",
     "GPU를 찾지 못함", "Vulkan"),
    ("ggml_backend_cuda_split_buffer: backend does not support split buffers",
     "분할 방식", "레이어"),
])
def test_diagnose_matches_signatures(line, summary_part, advice_part):
    d = diagnose("LLM", 1, ["시작 로그", line, "종료 로그"])
    assert summary_part in d.summary
    assert advice_part in d.advice
    assert any(line in ev for ev in d.evidence)


def test_cuda_oom_still_diagnosed_as_memory():
    """CUDA OOM 줄은 CUDA DLL/드라이버 규칙보다 먼저 나오는 메모리 부족 규칙에 잡혀야 한다."""
    d = diagnose("LLM", 1, ["ggml_cuda_init: CUDA out of memory"])
    assert "메모리 부족" in d.summary


def test_cuda_dll_rule_beats_generic_file_missing():
    """cudart64_*.dll을 못 찾는다는 문구는 일반 파일 누락이 아니라 CUDA DLL 규칙으로 잡혀야 한다."""
    d = diagnose("LLM", 1, ["...cannot find the file cudart64_13.dll"])
    assert "CUDA 런타임 DLL" in d.summary
    assert "필요한 파일 누락" not in d.summary


def test_vulkan_line_still_hits_vulkan_rule():
    """CUDA 규칙 추가 이후에도 기존 Vulkan 시그니처는 여전히 Vulkan 규칙으로 잡혀야 한다."""
    d = diagnose("LLM", 1, ["ggml_vulkan: vk::PhysicalDevice error"])
    assert "Vulkan" in d.summary


def test_diagnose_extracts_missing_module_name():
    """메인 서버의 패키지 누락 — 요약에 모듈 이름, 해결은 서버 꾸러미 목록 전체를 다시 설치(모듈 이름과 꾸러미 이름이 다른
    경우가 있다 — PIL/Pillow 등). 사용설명서 문제 해결의 '파이썬 패키지 누락' 줄과 같은 명령이다(묶음 S10)."""
    d = diagnose("Main", 1, ["ModuleNotFoundError: No module named 'fastapi'"])
    assert "fastapi" in d.summary and d.summary.startswith("파이썬 패키지 누락")
    assert "python -m pip install -r requirements.txt" in d.advice
    assert "requirements_onnx" not in d.advice


@pytest.mark.parametrize("module", ["librosa", "pyopenjtalk", "g2p_en.expand", "onnxruntime", "fastapi"])
def test_tts_missing_module_points_to_the_voice_engine_package_list(module):
    """TTS 프로세스(GptSoVits)의 패키지 누락은 목소리 엔진 꾸러미 전체(Lib/GptSoVits/requirements_onnx.txt)를 안내한다 — 그
    프로세스가 쓰는 꾸러미는 전부 그 목록에 있고(공용 onnxruntime-webgpu·fastapi 포함), 모듈 이름으로 pip install 하면 틀린
    꾸러미를 받는다(pyopenjtalk → pyopenjtalk-plus). 사용설명서 서버 설치의 '목소리 엔진 꾸러미 설치' 명령과 같다(묶음 S10)."""
    d = diagnose("TTS", 1, ["Traceback (most recent call last):", f"ModuleNotFoundError: No module named '{module}'"])
    assert d.summary == f"파이썬 패키지 누락: {module}"
    assert "python -m pip install -r Lib/GptSoVits/requirements_onnx.txt" in d.advice
    assert f"pip install {module}" not in d.advice


def test_diagnose_traceback_fallback_uses_last_exception_line():
    """알려진 시그니처가 없는 traceback은 마지막 예외 줄을 요약으로 쓴다."""
    lines = [
        "Traceback (most recent call last):",
        '  File "Core/server/app.py", line 10, in boot',
        "    do_thing()",
        "RuntimeError: something exploded badly",
    ]
    d = diagnose("Main", 1, lines)
    assert "RuntimeError: something exploded badly" in d.summary
    assert any("RuntimeError" in ev for ev in d.evidence)


def test_diagnose_priority_known_signature_beats_generic_traceback():
    """traceback 안에 알려진 시그니처(포트 충돌)가 있으면 일반 traceback이 아니라
    해당 진단이 나온다."""
    lines = [
        "Traceback (most recent call last):",
        "OSError: [Errno 98] Address already in use",
    ]
    d = diagnose("Main", 1, lines)
    assert "포트 충돌" in d.summary


def test_diagnose_exit_code_dll_missing_signed_and_unsigned():
    """QProcess는 NTSTATUS를 음수로 줄 수 있다 — 부호 정규화 확인."""
    for code in (0xC0000135, -1073741515):
        d = diagnose("LLM", code, [])
        assert "DLL" in d.summary
        assert "0xC0000135" in d.summary


def test_diagnose_exit_code_dll_missing_advice_mentions_cuda():
    """DLL 누락 종료 코드 안내는 CUDA 백엔드 재다운로드 경로도 함께 안내해야 한다."""
    d = diagnose("LLM", 0xC0000135, [])
    assert "llama.cpp (CUDA)" in d.advice


def test_diagnose_exit_code_access_violation():
    d = diagnose("LLM", -1073741819, [])  # 0xC0000005
    assert "크래시" in d.summary or "접근 위반" in d.summary


# ── llama.cpp abort 계열(2026-10-10 윈도우 서버 RTX 3090×2 실사례) ─────────────
# 텐서 병렬 + 런타임 LoRA가 메타 백엔드 단정으로 죽을 때 llama-server는 레벨 접두사 없는 한 줄만 남기고 abort(0xC0000409)한다.

META_ASSERT_LINE = ("D:/a/llama.cpp/llama.cpp/ggml/src/ggml-backend-meta.cpp:537: "
                    "GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN) failed")


@pytest.mark.parametrize("line,summary_part,advice_part", [
    (META_ASSERT_LINE, "텐서 병렬", "레이어"),
    ("D:/a/llama.cpp/llama.cpp/ggml/src/ggml-cuda/ggml-cuda.cu:120: GGML_ASSERT(ggml_is_contiguous(src0)) failed",
     "단정", "기본값"),
    ("CUDA error: an illegal memory access was encountered", "CUDA 실행 오류", "드라이버"),
])
def test_diagnose_llama_abort_signatures(line, summary_part, advice_part):
    d = diagnose("LLM", 3221226505, ["0.12.824.006 I cmn          init: llama threadpool init, n_threads = 8", line])
    assert summary_part in d.summary
    assert advice_part in d.advice
    assert any(line in ev for ev in d.evidence)


def test_diagnose_meta_assert_advice_mentions_lora_merge():
    """텐서 병렬 단정의 해결 안내는 레이어 분할뿐 아니라 LoRA(합친 모델)도 짚는다 — 실사례 원인이 런타임 LoRA였다."""
    d = diagnose("LLM", 3221226505, [META_ASSERT_LINE])
    assert "LoRA" in d.advice


def test_cuda_out_of_memory_stays_memory_rule():
    """"CUDA error: out of memory"는 새 CUDA 실행 오류 규칙보다 메모리 부족 규칙이 먼저 잡아야 한다."""
    d = diagnose("LLM", 1, ["CUDA error: out of memory"])
    assert "메모리 부족" in d.summary


def test_diagnose_exit_code_abort_without_lines():
    """원인 줄을 못 건졌어도 0xC0000409(Windows abort)는 단정/CUDA 오류로 읽고 LLM 로그를 보라고 안내한다."""
    for code in (3221226505, -1073740791):
        d = diagnose("LLM", code, [])
        assert "강제 종료" in d.summary and "0xC0000409" in d.summary
        assert "GGML_ASSERT" in d.advice


@pytest.mark.parametrize("line", [
    META_ASSERT_LINE,
    "CUDA error: an illegal memory access was encountered",
    "ggml/src/ggml.c:1234: GGML_ABORT(\"fatal error\")",
])
def test_classify_llama_abort_lines_as_error(line):
    """접두사 없는 abort 줄도 ERROR로 분류돼야 시스템 로그와 [진단] 근거에 오른다(실사례: INFO로 묻혀 원인이 안 보였다)."""
    assert classify_line(line) == logging.ERROR


def test_diagnose_fallback_collects_recent_error_lines():
    lines = ["normal line", "some FATAL thing happened", "another normal"]
    d = diagnose("TTS", 1, lines)
    assert "특정하지 못했습니다" in d.summary
    assert any("FATAL" in ev for ev in d.evidence)


def test_diagnose_fallback_without_any_error_lines():
    d = diagnose("TTS", 1, ["quiet line one", "quiet line two"])
    assert "특정하지 못했습니다" in d.summary
    assert d.advice  # 안내는 항상 존재


def test_diagnose_never_raises_on_weird_input():
    assert isinstance(diagnose("X", 0, []), Diagnosis)
    assert isinstance(diagnose("X", None if False else 999999, ["\x00\x01", " "]), Diagnosis)


# ── classify_line: 실시간 분류 ────────────────────────────────────────

@pytest.mark.parametrize("line", [
    "Traceback (most recent call last):",
    "RuntimeError: boom",
    "ModuleNotFoundError: No module named 'x'",
    "ggml_vulkan: failed to allocate device memory",
    "llama_model_load: error loading model: failed to load model",
    "OSError: [Errno 98] Address already in use",
    "CRITICAL: server crashed",
])
def test_classify_error_lines(line):
    assert classify_line(line) == logging.ERROR


def test_classify_warning_lines():
    assert classify_line("ggml_vulkan: Warning: device memory low") == logging.WARNING


@pytest.mark.parametrize("line", [
    # llama-server(b10186)·uvicorn·TTS의 정상 출력 대표 샘플 — 오탐 금지 회귀
    "llama_model_loader: loaded meta data with 38 key-value pairs",
    "print_info: n_ctx = 1024",
    "main: server is listening on http://127.0.0.1:3982 - starting the main loop",
    "srv  update_slots: all slots are idle",
    "INFO:     Uvicorn running on http://0.0.0.0:3545 (Press CTRL+C to quit)",
    "INFO:     Application startup complete.",
    "load_model: loading model 'Models/LLM/gemma.gguf'",
    "TTS 모델 로드 완료",
    "",
])
def test_classify_normal_lines_stay_none(line):
    assert classify_line(line) is None


def test_classify_never_raises():
    assert classify_line("\x00" * 10) in (None, logging.ERROR, logging.WARNING)


@pytest.mark.parametrize("line,expected", [
    # b10186 실측 출력 형식: 타임스탬프 + 레벨 문자(E/W/I) 접두사
    ("0.00.108.394 E srv llama_server: exiting due to model loading error", logging.ERROR),
    ("0.00.045.120 W srv log_server_r: CORS 관련 경고", logging.WARNING),
    ("0.00.114.901 I srv    load_model: loading model 'Models/LLM/gemma.gguf'", None),
])
def test_classify_llama_server_level_prefix(line, expected):
    """llama-server 자체 로그 레벨 문자(E/W)를 신뢰해 분류한다 (I는 평상)."""
    assert classify_line(line) == expected


def test_diagnose_ignores_benign_fitting_noise_lines():
    """메모리 피팅의 무해 소음 줄은 어떤 규칙도 촉발하면 안 된다 — 무관한
    크래시(0xC0000005)가 MTP 실패로 오진되는 회귀 방지."""
    lines = ["W srv load_model: [spec] failed to measure draft model memory: x"]
    d = diagnose("LLM", -1073741819, lines)
    assert "MTP" not in d.summary
    assert "메모리 접근 위반" in d.summary


def test_diagnose_benign_line_still_matches_other_rules():
    """무해 줄 제외는 MTP 규칙에만 한정된다 — 같은 줄에 실린 다른 진짜 신호
    (OOM 등)는 여전히 해당 규칙으로 진단돼야 한다."""
    lines = ["ggml_vulkan: [spec] failed to measure draft model memory: out of memory"]
    d = diagnose("LLM", 1, lines)
    assert "메모리 부족" in d.summary


# ── llama.cpp 인자 거부·예약 포트·포트 안내 (조사 A8 #13·#7) ─────────────────
# 나이틀리 llama.cpp가 서버가 넘긴 옵션을 없애거나 바꾸면 llama-server가 인자 파싱에서 바로 끝난다. 실측 문자열
# (b10903 llama-common.dll): "error: invalid argument: %s", 'error while handling argument "%s": %s',
# "expected value for argument". 이 규칙은 llama-server(LLM·ASR)에만 건다 — 파이썬의 "[Errno 22] Invalid argument"·
# argparse "unrecognized arguments"는 다른 뜻이다.

@pytest.mark.parametrize("server", ["LLM", "ASR"])
@pytest.mark.parametrize("line", [
    "error: invalid argument: --no-kv-unified",
    "error: invalid argument: 8.0",
    'error while handling argument "--flash-attn": unknown value for --flash-attn: maybe',
    "error: expected value for argument --mmproj",
    "error: unknown argument: --swa-full",
    "llama-server: unrecognized option '--no-ui'",
])
def test_llama_server_argument_rejection_points_to_llama_cpp_update(server, line):
    d = diagnose(server, 1, ["build: 10903 (abc) with MSVC", line])
    assert "옵션을 모릅니다" in d.summary
    assert "llama.cpp를 다시 받거나" in d.advice and "업데이트" in d.advice
    assert any(line in ev for ev in d.evidence)


@pytest.mark.parametrize("server", ["LLM", "ASR"])
@pytest.mark.parametrize("lines", [
    # b10903 ggml-cuda.dll "CUDA error: %s" + cudaGetErrorString(cudaErrorInvalidValue) == "invalid argument"
    ["CUDA error: invalid argument",
     "  current device: 0, in function ggml_cuda_op_mul_mat at D:/a/llama.cpp/ggml/src/ggml-cuda/ggml-cuda.cu:1700",
     "  cudaGetLastError()"],
    # 같은 출력의 HIP 빌드 이름(GGML_CUDA_NAME == "ROCm")
    ["ROCm error: invalid argument",
     "  current device: 0, in function ggml_cuda_set_device at ggml/src/ggml-cuda/ggml-cuda.cu:96"],
    # llama-server 자체 로그 접두사(타임스탬프 + 레벨 문자)가 붙은 같은 줄
    ["0.05.123.456 E CUDA error: invalid argument",
     "0.05.123.457 E   current device: 0, in function ggml_cuda_op_mul_mat at ggml/src/ggml-cuda/ggml-cuda.cu:1700"],
])
def test_gpu_runtime_invalid_argument_is_not_an_option_rejection(server, lines):
    """GPU 실행 오류의 'invalid argument'(잘못된 값)는 서버가 넘긴 옵션 문제가 아니다 — 인자 거부로 오진하면 원인·안내가
    둘 다 틀린다. llama.cpp 인자 거부는 "error: invalid argument: <넘긴 인자>"처럼 콜론 뒤에 인자가 온다."""
    d = diagnose(server, 1, lines)
    assert "옵션을 모릅니다" not in d.summary


@pytest.mark.parametrize("line", [
    "common_chat_templates_init: failed to parse chat template: Unknown argument 'foo' in call to 'raise_exception'",
    'json-schema-to-grammar: Unrecognized schema: {"type": "weird"}',
    "ggml_cuda_init: unrecognized option in GGML_CUDA_FORCE_MMQ, ignored",
])
def test_unknown_or_unrecognized_words_without_an_option_are_not_rejection(line):
    """'unknown argument'·'unrecognized option'은 뒤에 옵션(-·--로 시작)이 올 때만 인자 거부다 — 템플릿·스키마 오류 등은 아니다."""
    d = diagnose("LLM", 1, [line])
    assert "옵션을 모릅니다" not in d.summary


@pytest.mark.parametrize("server,line", [
    ("TTS", "OSError: [Errno 22] Invalid argument: 'C:/x/ref.wav'"),
    ("Main", "OSError: [Errno 22] Invalid argument: 'C:/x/ref.wav'"),
    ("TTS", "api_v2.py: error: unrecognized arguments: --foo"),
])
def test_python_invalid_argument_is_not_the_llama_rule(server, line):
    """파이썬 프로세스(메인·TTS)의 EINVAL·argparse 오류를 llama.cpp 빌드 문제로 오진하지 않는다."""
    d = diagnose(server, 1, [line])
    assert "옵션을 모릅니다" not in d.summary


@pytest.mark.parametrize("line", [
    "ERROR:    [Errno 10013] error while attempting to bind on address ('0.0.0.0', 3545): "
    "액세스 권한에 의해 숨겨진 소켓에 액세스를 시도했습니다",
    "ERROR:    [Errno 10013] error while attempting to bind on address ('127.0.0.1', 4595): "
    "an attempt was made to access a socket in a way forbidden by its access permissions",
    "OSError: [WinError 10013] An attempt was made to access a socket in a way forbidden by its access permissions",
])
def test_reserved_port_is_not_reported_as_another_program(line):
    """Windows 예약 포트(WinError 10013)는 '다른 프로그램' 충돌이 아니다 — netsh로 예약 범위를 확인하게 안내한다.
    uvicorn 줄은 일반 포트 충돌 패턴(error while attempting to bind)에도 걸리므로 이 규칙이 먼저여야 한다."""
    d = diagnose("Main", 1, [line])
    assert "예약" in d.summary
    assert "netsh interface ipv4 show excludedportrange protocol=tcp" in d.advice


def test_port_conflict_advice_lists_every_service_port_including_asr():
    d = diagnose("Main", 1, ["[Errno 10048] error while attempting to bind on address ('0.0.0.0', 3545)"])
    assert "포트 충돌" in d.summary
    for port in ("3545", "3546", "3982", "4595", "3983"):
        assert port in d.advice


def test_llama_server_bind_failure_is_a_port_conflict():
    """llama-server는 바인드 실패를 errno 없이 이 한 줄로 남긴다(b10903 llama-server-impl.dll 실측 문자열)."""
    d = diagnose("ASR", 1, ["srv    init: couldn't bind HTTP server socket, hostname: 127.0.0.1, port: 3983"])
    assert "포트 충돌" in d.summary
    assert "3983" in d.advice
