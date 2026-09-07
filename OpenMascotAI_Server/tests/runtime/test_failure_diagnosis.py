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
     "행 분할", "레이어"),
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
    d = diagnose("Main", 1, ["ModuleNotFoundError: No module named 'fastapi'"])
    assert "fastapi" in d.summary
    assert "pip install fastapi" in d.advice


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
