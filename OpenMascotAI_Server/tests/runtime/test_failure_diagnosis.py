# Core/runtime/failure_diagnosis.py 커버: 실시간 오류 줄 분류(classify_line)와
# 비정상 종료 진단(diagnose)의 시그니처 매칭·우선순위·폴백, 진단 구조(쉬운 원인·해결 + 기술 안내 detail·바로 가기 action·
# 규칙 이름 code — 스펙 2026-10-13 control-panel-ui §6-1). 문구는 바뀔 수 있으므로 규칙은 code로 가르고, 기술 내용(명령·포트·
# 종료 코드)은 detail에 있는지 본다. 기본 화면 금지어 검사는 tests/manager/test_basic_view_copy.py.
import json
import logging
import re
from pathlib import Path

import pytest

import Core.runtime.failure_diagnosis as fd
from Core.runtime import process_utils
from Core.runtime.failure_diagnosis import Diagnosis, classify_line, diagnose

REPO_DIR = Path(__file__).resolve().parents[3]


# ── diagnose: 시그니처별 진단 ─────────────────────────────────────────

@pytest.mark.parametrize("line,code", [
    ("[Errno 10048] error while attempting to bind on address ('0.0.0.0', 3545)", "port_in_use"),
    ("OSError: [Errno 98] Address already in use", "port_in_use"),
    ("ggml_vulkan: failed to allocate device memory", "out_of_memory"),
    ("torch.cuda.OutOfMemoryError: CUDA out of memory", "out_of_memory"),
    ("llama_model_load: error loading model: failed to load model", "model_load_failed"),
    ("gguf_init_from_file: invalid magic characters", "model_load_failed"),
    ("ggml_vulkan: vk::PhysicalDevice error: ErrorInitializationFailed", "graphics_init_failed"),
    ("FileNotFoundError: [Errno 2] No such file or directory: 'Models/LLM/x.gguf'", "file_missing"),
    ("PermissionError: [WinError 5] Access is denied", "file_access_denied"),
    ("common_speculative: speculative decoding failed: draft vocab mismatch", "mtp_failed"),
    ("srv  load_model: MTP head tensors not found in model", "mtp_failed"),
    ("srv  load_model: failed to create MTP context", "mtp_failed"),
    ("srv  load_model: failed to initialize speculative decoding context", "mtp_failed"),
    ("spec  update_slots: draft model vocab must match target model to use speculation", "mtp_failed"),
    ("ggml_cuda_init: failed to load cudart64_13.dll", "cuda_runtime_missing"),
    ("cuBLAS error: cublasLt64_12.dll not found", "cuda_runtime_missing"),
    ("ggml_cuda_init: CUDA driver version is insufficient for CUDA runtime version", "nvidia_driver_old"),
    ("ggml_cuda_init: failed to initialize CUDA: system has unsupported display driver / cuda driver combination",
     "nvidia_driver_old"),
    ("ggml_cuda_init: failed to initialize CUDA: no CUDA-capable device is detected", "cuda_no_device"),
    ("ggml_backend_cuda_split_buffer: backend does not support split buffers", "split_unsupported"),
])
def test_diagnose_matches_signatures(line, code):
    d = diagnose("LLM", 1, ["시작 로그", line, "종료 로그"])
    assert d.code == code
    assert d.summary and d.advice and d.detail          # 쉬운 원인·해결과 기술 안내가 늘 함께 있다
    assert any(line in ev for ev in d.evidence)


def test_technical_guidance_lives_in_detail():
    """명령·포트·설정 키·양자화 이름은 기본 화면 문구(summary·advice)가 아니라 detail에 있다(스펙 §6-1·§6-2)."""
    oom = diagnose("LLM", 1, ["ggml_vulkan: failed to allocate device memory"])
    assert "Q4_K_M" in oom.detail and "Q4_K_M" not in oom.advice
    assert oom.action == {"kind": "tab", "target": "llm", "key": ""}
    gpu = diagnose("LLM", 1, ["ggml_vulkan: vk::PhysicalDevice error"])
    assert "GPU_INDEX" in gpu.detail and gpu.action["key"] == "GPU_INDEX"


def test_cuda_oom_still_diagnosed_as_memory():
    """CUDA OOM 줄은 CUDA DLL/드라이버 규칙보다 먼저 나오는 메모리 부족 규칙에 잡혀야 한다."""
    d = diagnose("LLM", 1, ["ggml_cuda_init: CUDA out of memory"])
    assert d.code == "out_of_memory"


def test_cuda_dll_rule_beats_generic_file_missing():
    """cudart64_*.dll을 못 찾는다는 문구는 일반 파일 누락이 아니라 CUDA DLL 규칙으로 잡혀야 한다."""
    d = diagnose("LLM", 1, ["...cannot find the file cudart64_13.dll"])
    assert d.code == "cuda_runtime_missing"


def test_vulkan_line_still_hits_vulkan_rule():
    """CUDA 규칙 추가 이후에도 기존 Vulkan 시그니처는 여전히 Vulkan 규칙으로 잡혀야 한다."""
    d = diagnose("LLM", 1, ["ggml_vulkan: vk::PhysicalDevice error"])
    assert d.code == "graphics_init_failed"


def test_diagnose_extracts_missing_module_name():
    """메인 서버의 패키지 누락 — 모듈 이름과 명령은 detail에, 해결은 서버 꾸러미 목록 전체를 다시 설치(모듈 이름과 꾸러미 이름이
    다른 경우가 있다 — PIL/Pillow 등). 사용설명서 문제 해결의 '파이썬 패키지 누락' 줄과 같은 명령이다(묶음 S10)."""
    d = diagnose("Main", 1, ["ModuleNotFoundError: No module named 'fastapi'"])
    assert d.code == "server_package_missing"
    assert "fastapi" in d.detail and "python -m pip install -r requirements.txt" in d.detail
    assert "requirements_onnx" not in d.detail
    assert d.action == {"kind": "doc", "page": "getting-started/install-server"}


@pytest.mark.parametrize("module", ["librosa", "pyopenjtalk", "g2p_en.expand", "onnxruntime", "fastapi"])
def test_tts_missing_module_points_to_the_voice_engine_package_list(module):
    """TTS 프로세스(GptSoVits)의 패키지 누락은 목소리 엔진 꾸러미 전체(Lib/GptSoVits/requirements_onnx.txt)를 안내한다 — 그
    프로세스가 쓰는 꾸러미는 전부 그 목록에 있고(공용 onnxruntime-webgpu·fastapi 포함), 모듈 이름으로 pip install 하면 틀린
    꾸러미를 받는다(pyopenjtalk → pyopenjtalk-plus). 사용설명서 서버 설치의 '목소리 엔진 꾸러미 설치' 명령과 같다(묶음 S10)."""
    d = diagnose("TTS", 1, ["Traceback (most recent call last):", f"ModuleNotFoundError: No module named '{module}'"])
    assert d.code == "voice_package_missing" and module in d.detail
    assert "python -m pip install -r Lib/GptSoVits/requirements_onnx.txt" in d.detail
    assert f"pip install {module}" not in d.detail


def test_diagnose_traceback_fallback_uses_last_exception_line():
    """알려진 시그니처가 없는 traceback은 마지막 예외 줄을 기술 안내(detail)와 근거로 쓴다 — 기본 화면 문구에는 넣지 않는다."""
    lines = [
        "Traceback (most recent call last):",
        '  File "Core/server/app.py", line 10, in boot',
        "    do_thing()",
        "RuntimeError: something exploded badly",
    ]
    d = diagnose("Main", 1, lines)
    assert d.code == "python_exception"
    assert "RuntimeError: something exploded badly" in d.detail
    assert "RuntimeError" not in d.summary
    assert any("RuntimeError" in ev for ev in d.evidence)


def test_diagnose_priority_known_signature_beats_generic_traceback():
    """traceback 안에 알려진 시그니처(포트 충돌)가 있으면 일반 traceback이 아니라
    해당 진단이 나온다."""
    lines = [
        "Traceback (most recent call last):",
        "OSError: [Errno 98] Address already in use",
    ]
    d = diagnose("Main", 1, lines)
    assert d.code == "port_in_use"


def test_diagnose_exit_code_dll_missing_signed_and_unsigned():
    """QProcess는 NTSTATUS를 음수로 줄 수 있다 — 부호 정규화 확인. 종료 코드 번호는 detail에만."""
    for code in (0xC0000135, -1073741515):
        d = diagnose("LLM", code, [])
        assert d.code == "dll_missing"
        assert "0xC0000135" in d.detail and "0xC0000135" not in d.summary


def test_diagnose_exit_code_dll_missing_detail_mentions_cuda():
    """DLL 누락 종료 코드 안내는 CUDA 백엔드 재다운로드 경로도 함께 안내해야 한다(기술 안내)."""
    d = diagnose("LLM", 0xC0000135, [])
    assert "llama.cpp (CUDA)" in d.detail
    assert d.action == {"kind": "tab", "target": "library", "key": ""}


def test_diagnose_exit_code_access_violation():
    d = diagnose("LLM", -1073741819, [])  # 0xC0000005
    assert d.code == "crashed" and "0xC0000005" in d.detail


# ── llama.cpp abort 계열(2026-10-10 윈도우 서버 RTX 3090×2 실사례) ─────────────
# 텐서 병렬 + 런타임 LoRA가 메타 백엔드 단정으로 죽을 때 llama-server는 레벨 접두사 없는 한 줄만 남기고 abort(0xC0000409)한다.

META_ASSERT_LINE = ("D:/a/llama.cpp/llama.cpp/ggml/src/ggml-backend-meta.cpp:537: "
                    "GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN) failed")


@pytest.mark.parametrize("line,code", [
    (META_ASSERT_LINE, "tensor_parallel_failed"),
    ("D:/a/llama.cpp/llama.cpp/ggml/src/ggml-cuda/ggml-cuda.cu:120: GGML_ASSERT(ggml_is_contiguous(src0)) failed",
     "engine_assert"),
    ("CUDA error: an illegal memory access was encountered", "cuda_error"),
])
def test_diagnose_llama_abort_signatures(line, code):
    d = diagnose("LLM", 3221226505, ["0.12.824.006 I cmn          init: llama threadpool init, n_threads = 8", line])
    assert d.code == code
    assert d.action["target"] == "llm" and d.action["key"] in ("SPLIT_MODE", "BACKEND")
    assert any(line in ev for ev in d.evidence)


def test_diagnose_meta_assert_advice_mentions_lora_merge():
    """텐서 병렬 단정의 해결 안내는 레이어 분할뿐 아니라 캐릭터 말투(LoRA)(합친 모델)도 짚는다 — 실사례 원인이 런타임 LoRA였다."""
    d = diagnose("LLM", 3221226505, [META_ASSERT_LINE])
    assert "LoRA" in d.advice and "합친 모델" in d.advice


def test_cuda_out_of_memory_stays_memory_rule():
    """"CUDA error: out of memory"는 새 CUDA 실행 오류 규칙보다 메모리 부족 규칙이 먼저 잡아야 한다."""
    d = diagnose("LLM", 1, ["CUDA error: out of memory"])
    assert d.code == "out_of_memory"


def test_diagnose_exit_code_abort_without_lines():
    """원인 줄을 못 건졌어도 0xC0000409(Windows abort)는 단정/CUDA 오류로 읽고 대화 모델 기록을 보라고 안내한다(기술 안내)."""
    for code in (3221226505, -1073740791):
        d = diagnose("LLM", code, [])
        assert d.code == "engine_aborted" and "강제 종료" in d.summary
        assert "0xC0000409" in d.detail and "GGML_ASSERT" in d.detail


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
    assert d.code == "unknown"
    assert any("FATAL" in ev for ev in d.evidence)
    assert d.action == {"kind": "tab", "target": "logs", "key": ""}


def test_diagnose_fallback_without_any_error_lines():
    d = diagnose("TTS", 1, ["quiet line one", "quiet line two"])
    assert d.code == "unknown"
    assert d.advice and d.detail  # 안내는 항상 존재


def test_diagnose_never_raises_on_weird_input():
    assert isinstance(diagnose("X", 0, []), Diagnosis)
    assert isinstance(diagnose("X", None if False else 999999, ["\x00\x01", " "]), Diagnosis)


def test_diagnose_internal_failure_falls_back(monkeypatch):
    """본체가 예외를 내도 폴백 진단(code unknown)을 돌려준다 — 어떤 입력에도 예외를 던지지 않는 계약."""
    def boom(*a):
        raise RuntimeError("x")
    monkeypatch.setattr(fd, "_diagnose", boom)
    d = diagnose("LLM", 1, ["a"])
    assert d.code == "unknown" and d.evidence == []


# ── 진단 구조: to_payload·바로 가기 ─────────────────────────────────────

def test_to_payload_carries_templates_for_the_web():
    """상태 이벤트로 나가는 구조 — 문구 셋은 {필드, 필드_i18n}(웹 tMsg가 번역), 값이 끼는 문구는 인자까지, JSON으로 그대로 직렬화된다."""
    d = diagnose("LLM", 1, ["ggml_vulkan: failed to allocate device memory"])
    p = d.to_payload()
    assert set(p) == {"code", "summary", "summary_i18n", "advice", "advice_i18n", "detail", "detail_i18n",
                      "action", "evidence"}
    assert p["code"] == "out_of_memory"
    assert p["summary"] == str(d.summary) and p["summary_i18n"] == {"tpl": str(d.summary), "args": []}
    assert p["advice_i18n"]["tpl"] == str(d.advice) and p["detail_i18n"]["tpl"] == str(d.detail)
    assert p["action"] == {"kind": "tab", "target": "llm", "key": ""} and p["action"] is not d.action
    assert p["evidence"] == ["ggml_vulkan: failed to allocate device memory"]
    json.dumps(p)
    pkg = diagnose("Main", 1, ["ModuleNotFoundError: No module named 'fastapi'"]).to_payload()
    assert pkg["detail_i18n"]["args"] == ["fastapi"]
    assert pkg["action"] == {"kind": "doc", "page": "getting-started/install-server"}


def test_plain_diagnosis_still_builds_with_defaults():
    """옛 호출 모양(summary·advice만)도 그대로 만들어진다 — 새 칸은 기본값(빈 detail·바로 가기 없음·이름 없음)."""
    d = Diagnosis(summary="a", advice="b")
    assert (d.evidence, d.detail, d.action, d.code) == ([], "", None, "")
    assert d.to_payload()["detail_i18n"] is None and d.to_payload()["action"] is None


def _table_rules():
    return (fd._LLAMA_ARG_RULE,) + fd._RULES + tuple(fd._EXIT_CODES.values()) + (fd._FALLBACK,)


def test_rule_codes_are_unique_and_actions_point_at_known_places():
    """규칙 이름은 겹치지 않고, 바로 가기는 패널 탭 id(ACTION_TABS)·서버 설정 키(SETTING_APPLY)·있는 설명서 페이지(ko·en)만 가리킨다."""
    from Core.manager import config_service
    rules = _table_rules()
    codes = [r.code for r in rules]
    assert all(codes) and len(codes) == len(set(codes))
    for r in rules:
        _assert_action_known(r.action, config_service.SETTING_APPLY)


def _assert_action_known(action, setting_keys):
    if action is None:
        return
    if action["kind"] == "tab":
        assert set(action) == {"kind", "target", "key"}
        assert action["target"] in fd.ACTION_TABS
        assert action["key"] == "" or action["key"] in setting_keys
        return
    assert action["kind"] == "doc" and set(action) == {"kind", "page"}
    for lang in ("ko", "en"):
        assert (REPO_DIR / "docs" / "manual" / lang / f"{action['page']}.md").is_file(), action["page"]


def test_diagnosis_action_is_a_copy_of_the_rule_table():
    """진단의 바로 가기는 규칙 표의 사본이다 — 받은 쪽(감독자·웹 페이로드)이 고쳐도 규칙 표와 다음 진단에 번지지 않는다."""
    line = "ggml_vulkan: failed to allocate device memory"
    first = diagnose("LLM", 1, [line])
    first.action["target"] = "about"
    assert diagnose("LLM", 1, [line]).action == {"kind": "tab", "target": "llm", "key": ""}
    rule = next(r for r in fd._RULES if r.code == "out_of_memory")
    assert rule.action == {"kind": "tab", "target": "llm", "key": ""} and first.action is not rule.action


def test_action_tabs_match_the_panel_sidebar():
    """바로 가기 탭 id(ACTION_TABS)는 관리 패널 사이드바의 data-tab과 같다 — 탭을 더하거나 이름을 바꾸면 함께 고친다."""
    html = (REPO_DIR / "OpenMascotAI_Server" / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    tabs = re.findall(r'data-tab="([^"]+)"', html)
    assert tabs and set(tabs) == set(fd.ACTION_TABS)
    assert len(fd.ACTION_TABS) == len(set(fd.ACTION_TABS))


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
    assert d.code == "crashed"


def test_diagnose_benign_line_still_matches_other_rules():
    """무해 줄 제외는 MTP 규칙에만 한정된다 — 같은 줄에 실린 다른 진짜 신호
    (OOM 등)는 여전히 해당 규칙으로 진단돼야 한다."""
    lines = ["ggml_vulkan: [spec] failed to measure draft model memory: out of memory"]
    d = diagnose("LLM", 1, lines)
    assert d.code == "out_of_memory"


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
    assert d.code == "engine_option_rejected"
    assert "옵션을 모릅니다" in d.detail and "업데이트" in d.advice
    assert d.action == {"kind": "tab", "target": "library", "key": ""}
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
    assert d.code != "engine_option_rejected"


@pytest.mark.parametrize("line", [
    "common_chat_templates_init: failed to parse chat template: Unknown argument 'foo' in call to 'raise_exception'",
    'json-schema-to-grammar: Unrecognized schema: {"type": "weird"}',
    "ggml_cuda_init: unrecognized option in GGML_CUDA_FORCE_MMQ, ignored",
])
def test_unknown_or_unrecognized_words_without_an_option_are_not_rejection(line):
    """'unknown argument'·'unrecognized option'은 뒤에 옵션(-·--로 시작)이 올 때만 인자 거부다 — 템플릿·스키마 오류 등은 아니다."""
    d = diagnose("LLM", 1, [line])
    assert d.code != "engine_option_rejected"


@pytest.mark.parametrize("server,line", [
    ("TTS", "OSError: [Errno 22] Invalid argument: 'C:/x/ref.wav'"),
    ("Main", "OSError: [Errno 22] Invalid argument: 'C:/x/ref.wav'"),
    ("TTS", "api_v2.py: error: unrecognized arguments: --foo"),
])
def test_python_invalid_argument_is_not_the_llama_rule(server, line):
    """파이썬 프로세스(메인·TTS)의 EINVAL·argparse 오류를 llama.cpp 빌드 문제로 오진하지 않는다."""
    d = diagnose(server, 1, [line])
    assert d.code != "engine_option_rejected"


@pytest.mark.parametrize("line", [
    "ERROR:    [Errno 10013] error while attempting to bind on address ('0.0.0.0', 3545): "
    "액세스 권한에 의해 숨겨진 소켓에 액세스를 시도했습니다",
    "ERROR:    [Errno 10013] error while attempting to bind on address ('127.0.0.1', 4595): "
    "an attempt was made to access a socket in a way forbidden by its access permissions",
    "OSError: [WinError 10013] An attempt was made to access a socket in a way forbidden by its access permissions",
])
def test_reserved_port_is_not_reported_as_another_program(line):
    """Windows 예약 포트(WinError 10013)는 '다른 프로그램' 충돌이 아니다 — PC를 다시 시작하라고 하고, netsh 확인은 기술 안내에.
    uvicorn 줄은 일반 포트 충돌 패턴(error while attempting to bind)에도 걸리므로 이 규칙이 먼저여야 한다."""
    d = diagnose("Main", 1, [line])
    assert d.code == "port_reserved"
    assert "netsh interface ipv4 show excludedportrange protocol=tcp" in d.detail
    assert "netsh" not in d.advice


def test_port_conflict_detail_lists_every_service_port_including_asr():
    d = diagnose("Main", 1, ["[Errno 10048] error while attempting to bind on address ('0.0.0.0', 3545)"])
    assert d.code == "port_in_use"
    for port in ("3545", "3546", "3982", "4595", "3983"):
        assert port in d.detail
        assert port not in d.summary and port not in d.advice


def test_llama_server_bind_failure_is_a_port_conflict():
    """llama-server는 바인드 실패를 errno 없이 이 한 줄로 남긴다(b10903 llama-server-impl.dll 실측 문자열)."""
    d = diagnose("ASR", 1, ["srv    init: couldn't bind HTTP server socket, hostname: 127.0.0.1, port: 3983"])
    assert d.code == "port_in_use"
    assert "3983" in d.detail


# ── 기동 진단(감독자가 직접 만든다) ──────────────────────────────────────

def _launch_diagnoses():
    """기동 진단 전부 — 이름을 아는·모르는 포트 점유와 합친 모델의 세 상태까지 변형별로 하나씩."""
    from types import SimpleNamespace
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]
    unnamed = [SimpleNamespace(name=process_utils.UNKNOWN_PROCESS_NAME, pid=77)]
    return [fd.port_held(3545, holders), fd.port_held(3545, unnamed), fd.port_stuck(3545), fd.port_stuck(None),
            fd.engine_unavailable("x"), fd.asr_engine_unavailable("y"), fd.model_files_invalid("z"),
            fd.asr_model_missing("C:/m.gguf"), fd.spawn_failed("LLM", "OSError: boom"),
            *(fd.merged_model_needed(s, "a.lora.gguf", "m.gguf") for s in ("missing", "stale", "broken"))]


def test_launch_diagnoses_have_codes_and_known_actions():
    """기동 진단마다 이름·쉬운 원인·해결·기술 안내가 있고, 이름은 규칙 표와 겹치지 않으며, 바로 가기는 아는 곳만 가리킨다."""
    from Core.manager import config_service
    ds = _launch_diagnoses()
    assert {d.code for d in ds} == {"port_held", "port_stuck", "engine_unavailable", "asr_engine_unavailable",
                                    "model_files_invalid", "asr_model_missing", "merged_model_needed", "spawn_failed"}
    assert not {r.code for r in _table_rules()} & {d.code for d in ds}, "기동 진단 이름이 규칙 표와 겹친다"
    for d in ds:
        assert d.summary and d.advice and d.detail
        _assert_action_known(d.action, config_service.SETTING_APPLY)


def test_port_held_names_programs_plainly_and_pids_only_in_detail():
    """남의 프로그램 이름은 쉬운 원인에, PID·포트 번호는 기술 안내에만(PID는 기본 화면 금지어). 이름은 중첩 문구라 '알 수 없는
    프로그램'도 웹이 번역한다."""
    from types import SimpleNamespace
    d = fd.port_held(3545, [SimpleNamespace(name="foo.exe", pid=4321)])
    assert "foo.exe" in d.summary and "PID" not in d.summary and "3545" not in d.summary
    assert "foo.exe(PID 4321)" in d.detail and "3545번 포트를" in d.detail      # '3545번 포트를' — 숫자 뒤 조사가 어떤 번호든 맞게
    assert "대신 끄지 않습니다" in d.advice and "서버를 다시 켜세요" in d.advice
    assert d.to_payload()["summary_i18n"]["args"] == [{"tpl": "{0}", "args": [{"tpl": "foo.exe", "args": []}]}]
    assert "3545번 포트를" in fd.port_stuck(3545).detail and "?" in fd.port_stuck(None).detail


def test_port_held_without_a_known_name_drops_the_parenthetical():
    """프로세스 이름을 하나도 못 읽었으면(PortHolder가 자리표시 이름 process_utils.UNKNOWN_PROCESS_NAME을 싣는다) 원인이 '다른
    프로그램(알 수 없는 프로그램)이'가 되지 않는다 — 괄호 없이 출력 줄 규칙 port_in_use와 같은 문장이고, 끌 프로그램을 짚지 못하니
    해결도 port_in_use와 같다(모르면 PC 다시 시작). 자리표시 이름은 기술 안내에 남고, 하나라도 이름을 알면 모두 늘어놓고 해결도
    이름을 아는 경우의 것이다. 한 번만 도는 이터레이터를 받아도 두 번 쓸 수 있어야 한다(holders를 먼저 목록으로 만든다)."""
    from types import SimpleNamespace
    unknown = SimpleNamespace(name=process_utils.UNKNOWN_PROCESS_NAME, pid=77)
    named = SimpleNamespace(name="foo.exe", pid=4321)
    d = fd.port_held(3545, [unknown])
    same = diagnose("Main", 1, ["[Errno 10048] error while attempting to bind on address ('0.0.0.0', 3545)"])
    assert d.summary == same.summary and d.summary.i18n == same.summary.i18n      # 번역 키를 규칙과 나눠 쓴다
    assert d.advice == same.advice and d.advice.i18n == same.advice.i18n
    assert d.to_payload()["summary_i18n"]["args"] == []
    assert "다른 프로그램(" not in d.summary and "알 수 없는" not in d.summary        # 통로(포트)의 괄호는 그대로
    assert f"{process_utils.UNKNOWN_PROCESS_NAME}(PID 77)" in d.detail and "3545번 포트를" in d.detail
    mixed = fd.port_held(3545, [named, unknown])
    assert "foo.exe" in mixed.summary and process_utils.UNKNOWN_PROCESS_NAME in mixed.summary
    assert mixed.advice == fd.port_held(3545, [named]).advice and "대신 끄지 않습니다" in mixed.advice
    once = fd.port_held(3545, iter([named]))
    assert "foo.exe" in once.summary and "foo.exe(PID 4321)" in once.detail


@pytest.mark.parametrize("status,needle,button", [("missing", "합친 모델이 없습니다", "[합친 모델 만들기]"),
                                                  ("stale", "다릅니다", "[다시 만들기]"),
                                                  ("broken", "읽을 수 없습니다", "[다시 만들기]")])
def test_merged_model_needed_keeps_the_reason_in_detail(status, needle, button):
    """이유(없음·다름·손상)는 기술 안내에, 해결은 웹 버튼 이름을 따른다 — 합친 모델이 이미 있으면(다름·손상) 웹 버튼은 [다시 만들기]다
    (Ui/web/js/tabs/llm/model_select.js). 원인은 세 경우 모두 같고 '없다'고 하지 않는다(있는데 다르거나 손상일 수 있다).
    홈 마무리 — 원인은 쉬운 말(텐서 병렬은 '그래픽카드 여러 장이 함께 계산하는 방식' 뒤 괄호 속 이름으로만), 해결은 분할 방식 칸·합친
    모델 줄이 고급 칸이라 가는 길('고급 설정 보기'를 켜고)부터 — 옛 접기 상자 이름('고급 설정의')이 아니라 스위치 이름. 기술 이름은 detail에만."""
    d = fd.merged_model_needed(status, "a.lora.gguf", "merged.gguf")
    assert d.code == "merged_model_needed" and needle in d.detail
    other = "[다시 만들기]" if button == "[합친 모델 만들기]" else "[합친 모델 만들기]"
    assert button in d.advice and other not in d.advice                     # 상태에 맞는 버튼 이름 하나만
    assert "캐릭터 말투(LoRA)를 '없음'" in d.advice and "'레이어 분할'" in d.advice
    assert d.advice.startswith("'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서") and "고급 설정의" not in d.advice
    assert d.summary == fd.merged_model_needed("missing", "x", "y").summary
    assert "(LoRA)" in d.summary and "합친 모델" in d.summary and "없" not in d.summary
    assert d.summary.startswith("그래픽카드 여러 장이 함께 계산하는 방식(텐서 병렬)")    # 기술 이름은 쉬운 말 뒤 괄호 속에만
    assert "llama.cpp" in d.detail and "llama.cpp" not in d.summary + d.advice and "런타임" not in d.summary + d.advice
    assert d.action == {"kind": "tab", "target": "llm", "key": "SPLIT_MODE"}


def test_model_files_invalid_advice_starts_the_server_again_and_points_at_details():
    """[설정 적용]은 멈춘 서버를 켜 주지 않고, 같은 폴더를 다시 골라도 같은 실패가 되풀이된다 — 서버를 다시 켜라고 안내하고, 같은
    모델이면 '자세히'에서 빠진 파일을 보게 한다."""
    d = fd.model_files_invalid("mmproj 없음")
    assert "[설정 적용]을 누른 뒤 서버를 다시 켜세요" in d.advice and "'자세히'에서 빠진 파일을 확인" in d.advice
    assert "mmproj 없음" in d.detail and d.action == {"kind": "tab", "target": "llm", "key": ""}


@pytest.mark.parametrize("line,code,pointer", [
    ("FileNotFoundError: [Errno 2] No such file or directory: 'Models/LLM/x.gguf'", "file_missing",
     "'자세히'에서 어떤 파일인지 확인하세요"),
    ("PermissionError: [Errno 13] Permission denied: 'data/lucia.db'", "file_access_denied",
     "'자세히'에 나온 파일을 쓰는 다른 프로그램(백신 포함)을 닫은 뒤"),
])
def test_file_rules_point_at_details_for_which_file(line, code, pointer):
    """파일 없음·권한 없음은 어떤 파일인지(경로)를 기본 화면에 쓰지 않는다 — 경로는 근거 줄('▸ 자세히')에만 있으므로 해결이 '자세히'를
    가리킨다. 권한 없음은 '자세히'에 나온 그 파일을 쓰는 프로그램부터 닫게 한다(두 문장 — 닫고 다시 켜기, 계속되면 관리자 권한)."""
    d = diagnose("Main", 1, [line])
    assert d.code == code and d.evidence == [line]
    assert pointer in d.advice
    if code == "file_access_denied":
        assert d.advice.endswith("계속되면 관리 패널을 관리자 권한으로 실행해 보세요")


def _every_diagnosis():
    """규칙 표·기동 진단에 파이썬 패키지 누락(서버·목소리 엔진)·파이썬 예외까지 — 문구 규칙 검사용."""
    built = [diagnose("Main", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("TTS", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("Main", 1, ["Traceback (most recent call last):", "RuntimeError: boom"])]
    return [*_table_rules(), *_launch_diagnoses(), *built]


def test_texts_pointing_at_the_logs_tab_say_how_to_reach_it():
    """기록·진단은 고급 전용 탭이다(사이드바 버튼 data-level="advanced" — '고급 설정 보기'가 꺼져 있으면 숨는다). 그 탭을 가리키는
    문구는 원인·해결·기술 안내 어디에 있든 가는 길('고급 설정 보기'를 켜고)까지 말한다 — 폴백·파이썬 예외·강제 종료 등."""
    pointing = {}
    for d in _every_diagnosis():
        for field in ("summary", "advice", "detail"):
            text = str(getattr(d, field))
            if "기록·진단" in text:
                pointing[f"{d.code}/{field}"] = text
    assert {"unknown/detail", "python_exception/detail", "engine_aborted/detail"} <= set(pointing)   # 검사가 비지 않게
    for where, text in sorted(pointing.items()):
        assert "'고급 설정 보기'를 켜고 기록·진단 탭" in text, where


def test_texts_pointing_at_the_chat_model_advanced_cards_say_how_to_reach_them():
    """대화 모델 탭의 고급 칸은 '고급 설정 보기'를 켜야 보이는 카드 셋('성능·메모리'·'그래픽카드 세부'·'샘플링' —
    Ui/web/js/tabs/llm.js)에 있고, 예전 '고급 설정' 접기 상자는 없어졌다(5a Task 1). 그 칸을 가리키는 문구는 원인·해결·기술 안내 어디에
    있든 옛 접기 상자("고급 설정에서/의")를 말하지 않고 가는 길('고급 설정 보기'를 켜고)과 카드 이름으로 말한다. 이름을 댄 카드는 그
    탭에 정말 있고, 해결이 카드 이름을 대면 바로 가기 칸(action의 key)도 그 카드 안에 있다(홈 최종 검토 후속)."""
    llm = (REPO_DIR / "OpenMascotAI_Server" / "Ui" / "web" / "js" / "tabs" / "llm.js").read_text(encoding="utf-8")
    cards = ("성능·메모리", "그래픽카드 세부", "샘플링")
    heads = {card: llm.index(f'<h3>${{t("{card}")}}</h3>') for card in cards}   # 카드 제목 — 없으면 ValueError
    perf = llm[heads["성능·메모리"]:heads["그래픽카드 세부"]]
    gpu = llm[heads["그래픽카드 세부"]:heads["샘플링"]]
    card_of_key = {"MTP_ENABLED": "성능·메모리", "BACKEND": "그래픽카드 세부", "GPU_INDEX": "그래픽카드 세부",
                   "SPLIT_MODE": "그래픽카드 세부"}
    assert "modelSelect.mtpHtml(" in perf, "빠른 생성(MTP_ENABLED)은 '성능·메모리' 카드"
    for key in ("BACKEND", "GPU_INDEX", "SPLIT_MODE"):
        assert f'settingAttrs("{key}"' in gpu, f"{key} 칸은 '그래픽카드 세부' 카드"
    old_fold = re.compile(r"고급\s*설정(?!\s*보기)")
    named = set()
    for d in _every_diagnosis():
        for field in ("summary", "advice", "detail"):
            text = str(getattr(d, field))
            assert not old_fold.search(text), f"{d.code}/{field}: 없어진 '고급 설정' 접기 상자를 가리킨다 — {text}"
            if any(f"'{card}'" in text for card in cards):
                named.add(f"{d.code}/{field}")
                assert "'고급 설정 보기'를 켜고" in text or "'고급 설정 보기' →" in text, f"{d.code}/{field}: 가는 길이 없다 — {text}"
        key = (d.action or {}).get("key")
        advice_cards = [card for card in cards if f"'{card}'" in str(d.advice)]
        if key and advice_cards:
            card = card_of_key.get(key)
            assert card, f"{d.code}: 바로 가기 칸 {key}가 위 card_of_key 표에 없다 — 그 칸이 있는 카드 이름을 표에 더하세요"
            assert card in advice_cards, f"{d.code}: 바로 가기 칸 {key}는 '{card}' 카드 — 해결은 {advice_cards}"
    assert {"mtp_failed/advice", "out_of_memory/detail", "nvidia_driver_old/advice", "cuda_no_device/advice",
            "split_unsupported/advice", "tensor_parallel_failed/advice", "engine_assert/advice", "cuda_error/advice",
            "graphics_init_failed/advice", "engine_aborted/advice", "engine_unavailable/advice",
            "merged_model_needed/advice"} <= named   # 검사가 비지 않게


def test_advice_that_changes_chat_model_settings_says_apply_then_start():
    """[시작]은 저장된 설정으로 서버를 켠다 — 대화 모델 탭의 칸을 바꾸거나 고르라는 해결은 [설정 적용]까지 말한다(바꾸기만 하고 다시
    켜면 같은 실패가 되풀이된다 — 5a Task 1 품질 검토·홈 최종 후속 검토). 해결(advice)이 대화 모델 탭을 가리키면 '[설정 적용]을 누른 뒤
    서버를 다시 켜'가 들어 있다(합친 모델을 만드는 길은 다 만들어지면 그대로 켜면 되지만, 함께 말하는 설정 바꾸기 길에 그 단계를 둔다).
    API 키 안내는 뺀다 — 키는 [설정 적용]이 아니라 키 칸 옆 [키 저장]으로 저장한다(컨셉 오류 문구 검사와 같은 예외 —
    tests/manager/test_concept_gen.py). MTP 기술 안내('▸ 자세히')는 칸 이름(빠른 생성(MTP))과 할 일로 말한다."""
    checked = set()
    for d in _every_diagnosis():
        advice = str(d.advice)
        if "대화 모델 탭" in advice and "API 키" not in advice:
            checked.add(d.code)
            assert "[설정 적용]을 누른 뒤 서버를 다시 켜" in advice, f"{d.code}: [설정 적용] 단계가 없다 — {advice}"
    assert {"mtp_failed", "split_unsupported", "tensor_parallel_failed", "engine_assert", "engine_aborted", "nvidia_driver_old",
            "cuda_error", "cuda_no_device", "graphics_init_failed", "model_load_failed", "engine_unavailable",
            "model_files_invalid", "merged_model_needed"} <= checked, checked      # 검사가 비지 않게
    detail = str(fd._MTP_RULE.detail)
    assert "빠른 생성(MTP)을 '아니오'로 두거나" in detail and "MTP 사용을 끄거나" not in detail


def test_speech_recognition_launch_advice_offers_turning_it_off():
    """음성 인식 엔진·모델을 준비하지 못하면 받는 길과 함께 '음성 인식을 안 쓰면 끄기'도 알려 준다(둘 다 목소리·듣기 탭). 정확한 모델을 받는
    곳은 그 탭의 고급 카드 '음성 인식 세부'라 가는 길('고급 설정 보기'를 켜고)과 카드 이름을 함께 말한다 — 그 카드가 탭에 정말 있다(5a 마무리)."""
    for d in (fd.asr_engine_unavailable("x"), fd.asr_model_missing("C:/m.gguf")):
        assert "음성 인식을 쓰지 않는다면 목소리·듣기 탭에서 끄세요" in d.advice
    assert "음성 인식도 이 엔진을 씁니다" in fd.asr_engine_unavailable("x").advice
    advice = str(fd.asr_model_missing("C:/m.gguf").advice)
    assert "정확한 모델을 골랐다면 '고급 설정 보기'를 켜고 목소리·듣기 탭의 '음성 인식 세부'에서 그 모델을 받으세요" in advice, advice
    asr = (REPO_DIR / "OpenMascotAI_Server" / "Ui" / "web" / "js" / "tabs" / "asr.js").read_text(encoding="utf-8")
    card = asr[asr.index('<div class="card" id="asr-detail-card" data-level="advanced">'):]
    assert card.index('<h3>${t("음성 인식 세부")}</h3>') < card.index('t("정확한 모델 받기")'), "'음성 인식 세부'는 정확한 모델을 받는 고급 카드"


def test_bracketed_button_names_exist_in_the_web_ui():
    """진단 안내가 가리키는 [버튼 이름]은 웹에 실제로 있는 이름이다 — 버튼 이름을 바꾸면 안내도 함께 고친다. 웹은 고정 문구를
    t("…")로 감싸고, 정적 HTML 버튼은 태그 사이 글자다. 영어 이름은 tests/manager/test_basic_view_copy.py가 본다."""
    web = REPO_DIR / "OpenMascotAI_Server" / "Ui" / "web"
    source = "\n".join(p.read_text(encoding="utf-8") for p in [web / "index.html", *sorted((web / "js").rglob("*.js"))])
    texts = [t for d in (*_table_rules(), *_launch_diagnoses()) for t in (d.summary, d.advice)]
    labels = {label for text in texts for label in re.findall(r"\[([^\]]+)\]", str(text))}
    assert {"합친 모델 만들기", "다시 만들기", "설정 적용", "진단 묶음 저장"} <= labels      # 검사가 비어 버리지 않게
    for label in sorted(labels):
        assert f't("{label}")' in source or f">{label}<" in source, f"웹 화면에 [{label}] 버튼이 없다"
