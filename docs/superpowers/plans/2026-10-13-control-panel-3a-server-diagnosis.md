# 관리 패널 사용자 중심 UI 1단계 — 서버 ① 구조화된 진단(쉬운 원인·해결·자세히·바로 가기) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버 진단(`Diagnosis`)을 기본 화면용 쉬운 원인(`summary`)·해결(`advice`)과 '▸ 자세히'용 기술 안내(`detail`)·근거 원문(`evidence`), 바로 가기(`action`), 규칙 이름(`code`)으로 나눈다. 시그니처 규칙 16개·Windows 종료 코드 4개·파이썬 패키지 누락 2개(서버·목소리 엔진)·파이썬 예외·폴백·감독자 기동 진단 8개의 문구를 쉬운 말(합니다체, 용어 사전)로 다시 쓰고, 감독자 상태 스냅샷의 새 칸 `diagnosis`(WS `status` 이벤트·`/api/state.status`)로 웹에 보낸다. 기본 화면 문구 금지어 게이트(서버 pytest)를 만든다. 웹 화면(홈 '문제' 카드)은 이 계획에서 바꾸지 않는다.

**Architecture:** `Core/runtime/failure_diagnosis.py`가 진단 문구의 단일 출처다 — 출력 줄 규칙 표(`_Rule`)·종료 코드 표·특수 경우와, 감독자가 직접 아는 실패용 공장 함수(`port_held` 등 8개). 문구는 `ui_text`라 `Diagnosis.to_payload()`가 `{필드, 필드_i18n}`으로 실어 웹 `tMsg`가 번역한다. `Core/manager/supervisor.py`는 `_report_diagnosis(d)` 하나로 `[진단] 원인/해결/자세히/근거` 로그 줄을 남기고(웹 '최근 진단' 카드는 지금처럼 원인·해결 줄을 고정해 보인다 — 이제 쉬운 말) `snapshot()["diagnosis"]`로 발행하며, 새 기동과 사용자 정지가 지운다. `supervisor_launch.py`의 기동 실패 다섯 곳과 `LlmLaunchRefused`도 같은 길을 쓴다. 게이트 `tests/manager/test_basic_view_copy.py`는 `scripts/ui/check_simple_view.py`를 경로로 불러 한국어 원문과 `en.json` 영어를 함께 검사한다(② 계획이 파일 단위로 넓힌다). 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §3-3·§6-1·§6-2·§9-2, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4-4·§5.

**Tech Stack:** Python 3.13(FastAPI·pytest), `scripts/ui` 용어 검사기, `scripts/i18n` 번역 도구.

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 계획 문서(`?? docs/superpowers/plans/…`) 말고는 없어야 한다 — 다른 단계(1단계 기반·2단계 탭 이동)의 미커밋 변경이 이 계획의 커밋(`en.json` 포함)에 섞이지 않게. 이 계획은 웹 JS·HTML·CSS를 고치지 않는다(`Ui/web/i18n/en.json`은 번역 도구가 고친다).
- 문구는 2단계 뒤의 탭 이름(홈·캐릭터·기억·대화 모델·목소리·듣기·다운로드·기기 연결·데이터·업데이트·정보·기록·진단)을 쓴다. 2단계보다 먼저 실행해도 동작은 같고 화면 이름만 앞선다. 영어 탭 이름은 Home·Character·Memory·Chat model·Voice & listening·Downloads·Devices·Data·Update·About·Logs & diagnostics로 썼다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다.
- 서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`scripts/i18n`, 지금 44개)와 용어 검사기 테스트(`scripts/ui`)는 저장소 루트에서 돌린다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 화면에 보이는 서버 문구는 `ui_text`·`ui_str`·`ui_fields`로 만들고, 화면에 안 보이는 한국어(로그는 자동 제외, 오류 문구 매칭 패턴 등)는 같은 줄에 `# loc-ignore`. 새 한국어 문구는 Task마다 `$PY scripts/i18n/i18n_scan.py sync` → 스크래치 폴더에 채움 파일 작성 → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`인지 확인한다. 채움 파일은 저장소 밖에 둔다(커밋하지 않는다).
- 한국어·역슬래시가 든 파일은 Bash heredoc 대신 Write/Edit 도구로 쓴다(heredoc은 `\\`·`\uXXXX`를 바꿔 버린다). `\uXXXX` 이스케이프는 쓰지 않는다. 정규식(`r"\berror:…"`, `r"\[winerror 10013\]"`)은 글자 그대로 옮기고, Task 1 Step 6의 바이트 확인으로 본다.
- CPU 사용을 낮게(이 PC는 무거운 작업 중 멈춘 이력이 있다): 테스트는 이 계획이 적은 파일만 돌린다. 서버 전체 pytest는 ② 계획(`2026-10-13-control-panel-3b-server-copy.md`)의 마지막 Task에서 한 번만.
- Expected의 테스트 수는 이 계획을 쓴 시점(2026-10-13 저장소) 기준이다. 웹 단계(1단계 기반·2단계 탭 이동)가 같은 테스트 파일에 테스트를 더했으면 `passed`·`deselected` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트가 같으면 된다.
- 추적하지 않는 `result.json`은 건드리지 않는다. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>`의 `{구현 모델 이름}`은 구현하는 모델 이름으로 바꿔 쓴다(예: `Claude Opus 5.5`).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Core/runtime/failure_diagnosis.py` | `Diagnosis`에 `detail`·`action`·`code`·`to_payload()`, 바로 가기 어휘(`ACTION_TABS`·`tab_action`·`doc_action`), 규칙 표 `_Rule`, 문구 다시 쓰기(Task 1), 기동 진단 공장 함수 8개(Task 2) |
| `OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py` | 규칙을 문구 대신 `code`로 가르는 테스트로 다시 쓰기 + 구조·바로 가기·공장 함수 테스트 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` (새) | 기본 화면 서버 문구 금지어 게이트 — 진단의 summary·advice(한국어 + 영어) |
| `scripts/i18n/allowlist.txt` | `failure_diagnosis.py`의 `keep` 줄 삭제(이제 화면 문구는 전부 `ui_text`, 매칭 패턴은 `# loc-ignore`) |
| `OpenMascotAI_Server/Core/manager/supervisor.py` | `_report_diagnosis`·`snapshot()["diagnosis"]`·기동/정지 때 지우기, 포트 충돌·실행 실패 진단 |
| `OpenMascotAI_Server/Core/manager/supervisor_launch.py` | 기동 실패 다섯 곳 → `_report_diagnosis(fd.…)`, `LlmLaunchRefused(diagnosis)` |
| `OpenMascotAI_Server/tests/manager/test_supervisor.py` | 상태 스냅샷 `diagnosis` 칸, 바뀐 로그 문구, 새 테스트 4개 |
| `OpenMascotAI_Server/tests/manager/test_supervisor_launch_ctx.py` | 기동 거부가 진단을 싣는지 |
| `OpenMascotAI_Server/tests/server/test_asr_launch.py` | 음성 인식 모델 없음 진단(감독자 코어 로거로 받기) |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 94개의 영어(도구가 고친다) |

진단 이름(code)과 바로 가기 — 웹 2·3단계(홈 '문제' 카드)가 버튼을 붙일 때 쓰는 표다. `action`은 `{"kind": "tab", "target": <사이드바 data-tab>, "key": <설정 키 또는 "">}` 또는 `{"kind": "doc", "page": <설명서 경로>}` 또는 `null`. `key`가 있으면 고급 칸이다 — 웹이 '고급 설정 보기'를 켜고 그 칸으로 옮긴다(공통 설계 §4-4).

| code | 상황 | action |
|---|---|---|
| `engine_option_rejected` | llama-server가 넘긴 옵션을 모름(LLM·음성 인식만) | tab `library` |
| `port_reserved` | Windows 예약 포트(10013) | doc `troubleshooting` |
| `port_in_use` | 포트 충돌(출력 줄) | doc `troubleshooting` |
| `out_of_memory` | 그래픽카드 메모리 부족 | tab `llm` |
| `cuda_runtime_missing` | CUDA 런타임 DLL 없음 | tab `library` |
| `nvidia_driver_old` | 드라이버가 CUDA 빌드보다 오래됨 | tab `llm` · `BACKEND` |
| `cuda_no_device` | CUDA가 쓸 GPU 없음 | tab `llm` · `GPU_INDEX` |
| `split_unsupported` | split buffer 미지원 | tab `llm` · `SPLIT_MODE` |
| `tensor_parallel_failed` | 텐서 병렬 메타 백엔드 단정 | tab `llm` · `SPLIT_MODE` |
| `engine_assert` | 그 밖의 GGML_ASSERT | tab `llm` · `SPLIT_MODE` |
| `cuda_error` | CUDA 실행 오류 | tab `llm` · `BACKEND` |
| `model_load_failed` | 모델 GGUF를 못 엶 | tab `llm` |
| `graphics_init_failed` | Vulkan 초기화 실패 | tab `llm` · `GPU_INDEX` |
| `file_missing` | 파일 없음 | tab `library` |
| `file_access_denied` | 권한 거부 | 없음 |
| `mtp_failed` | MTP·speculative 초기화 실패 | tab `llm` · `MTP_ENABLED` |
| `dll_missing` | 종료 코드 0xC0000135 | tab `library` |
| `crashed` | 종료 코드 0xC0000005 | 없음 |
| `killed` | 종료 코드 0xC000013A | 없음 |
| `engine_aborted` | 종료 코드 0xC0000409 | tab `llm` · `SPLIT_MODE` |
| `server_package_missing` | 메인 서버 파이썬 패키지 누락 | doc `getting-started/install-server` |
| `voice_package_missing` | 목소리 엔진(TTS) 패키지 누락 | doc `getting-started/install-server` |
| `python_exception` | 그 밖의 파이썬 예외 | 없음 |
| `unknown` | 원인을 못 찾음(폴백) | tab `logs` |
| `port_held` | 기동 전 — 남의 프로그램이 포트를 쥠 | doc `troubleshooting` |
| `port_stuck` | 기동 전 — 포트를 비우지 못함 | doc `troubleshooting` |
| `engine_unavailable` | 대화 엔진 바이너리·백엔드 준비 실패 | tab `library` |
| `asr_engine_unavailable` | 음성 인식용 엔진 준비 실패 | tab `library` |
| `model_files_invalid` | 대화 모델 파일 검증 실패 | tab `llm` |
| `asr_model_missing` | 음성 인식 모델 파일 없음 | tab `library` |
| `merged_model_needed` | 텐서 병렬 + 캐릭터 말투(LoRA)인데 합친 모델 없음·다름·손상 | tab `llm` · `SPLIT_MODE` |
| `spawn_failed` | 자식 프로세스 실행 자체 실패 | tab `library` |

---

### Task 1: 진단 구조와 규칙·종료 코드·특수 경우 문구 다시 쓰기

**Files:**
- Modify(전체 다시 쓰기): `OpenMascotAI_Server/Core/runtime/failure_diagnosis.py`
- Modify(전체 다시 쓰기): `OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py`
- Create: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`
- Modify: `scripts/i18n/allowlist.txt`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py`를 아래 내용으로 바꾼다(Write 도구). classify_line 테스트는 그대로 두고, diagnose 테스트는 문구 대신 규칙 이름(`code`)으로 가르며, 기술 내용(명령·포트·종료 코드·모듈 이름)이 `detail`에 있고 기본 화면 문구에는 없는지 본다. 구조(`to_payload`)·바로 가기 검사가 새로 들어간다.

```python
# Core/runtime/failure_diagnosis.py 커버: 실시간 오류 줄 분류(classify_line)와
# 비정상 종료 진단(diagnose)의 시그니처 매칭·우선순위·폴백, 진단 구조(쉬운 원인·해결 + 기술 안내 detail·바로 가기 action·
# 규칙 이름 code — 스펙 2026-10-13 control-panel-ui §6-1). 문구는 바뀔 수 있으므로 규칙은 code로 가르고, 기술 내용(명령·포트·
# 종료 코드)은 detail에 있는지 본다. 기본 화면 금지어 검사는 tests/manager/test_basic_view_copy.py.
import json
import logging
from pathlib import Path

import pytest

import Core.runtime.failure_diagnosis as fd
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
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`를 아래 내용으로 만든다(Write 도구).

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_basic_view_copy.py
# 관리 패널 기본 화면(고급 끔)에 나오는 서버 문구의 금지어 검사(스펙 2026-10-13 control-panel-ui §6·§9-2, 공통 설계 §5-3).
# 용어 규칙의 단일 출처 scripts/ui/terms.json과 검사기 scripts/ui/check_simple_view.py를 그대로 불러, 한국어 원문과
# Ui/web/i18n/en.json의 영어 번역을 함께 본다. '▸ 자세히'로 가는 것(진단 detail·근거 evidence)은 검사하지 않는다.
# 값 자리({0})에는 표본 값을 넣는다 — 프로그램 이름·경로 같은 사용자 데이터는 검사 범위 밖이다(스펙 §9-1).
# 서버 테스트로 두는 까닭: 문구를 만드는 서버 모듈을 불러야 하고(테스트 격리 conftest가 필요하다), 검사기는 표준 라이브러리만
# 쓰는 단일 파일이라 경로로 바로 불러올 수 있다. 서버 전체 pytest에 들어가 문구를 고칠 때마다 함께 돈다.
# EN: Simple-view vocabulary gate for server-made strings — Korean source plus the English from en.json, using the
#     shared checker (scripts/ui). Technical detail and raw evidence (the "Details" fold) are out of scope.
# ──────────────────────────────────────────────────────────────────────────────
import importlib.util
import json
import re
import sys
from pathlib import Path

from Core.runtime import failure_diagnosis as fd
from Core.runtime.ui_text import UiText

SERVER_DIR = Path(__file__).resolve().parents[2]
REPO_DIR = SERVER_DIR.parent
EN_TABLE = SERVER_DIR / "Ui" / "web" / "i18n" / "en.json"
_HANGUL = re.compile(r"[가-힣]")
_SLOT = re.compile(r"\{(\d+)\}")


def _load_script(name: str, rel: str):
    """저장소 scripts/ 아래 단일 파일 모듈을 경로로 불러온다 — sys.modules에 먼저 넣는다(dataclass가 모듈을 찾는다)."""
    if name in sys.modules:
        return sys.modules[name]
    spec = importlib.util.spec_from_file_location(name, REPO_DIR / rel)
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


GATE = _load_script("check_simple_view", "scripts/ui/check_simple_view.py")
TERMS = GATE.load_terms()
EN = {e["ko"]: e["en"] for e in json.loads(EN_TABLE.read_text(encoding="utf-8"))["entries"] if not e.get("ctx")}


def _meta(text) -> dict:
    """문구 → {tpl, args} — ui_text가 만든 UiText면 그 템플릿, 아니면 원문 자체(인자 없음)."""
    return dict(text.i18n) if isinstance(text, UiText) else {"tpl": str(text), "args": []}


def _english(meta: dict, missing: list) -> str:
    """{tpl, args}를 en.json으로 옮긴 글(중첩 인자도). 한국어인데 번역이 없는 템플릿은 missing에 모은다."""
    tpl = EN.get(meta["tpl"]) or ""
    if not tpl:
        if _HANGUL.search(meta["tpl"]):
            missing.append(meta["tpl"])
        tpl = meta["tpl"]
    args = [_english(a, missing) if isinstance(a, dict) else str(a) for a in meta.get("args") or []]
    return _SLOT.sub(lambda m: args[int(m.group(1))] if int(m.group(1)) < len(args) else m.group(0), tpl)


def _check(where: str, text) -> list:
    """문구 하나의 문제 — 한국어 원문과 영어 번역의 금지어, 빠진 번역. 사람이 읽는 줄 목록."""
    missing: list = []
    english = _english(_meta(text), missing)
    found = GATE.find_violations(str(text), "ko", TERMS, where) + GATE.find_violations(english, "en", TERMS, where)
    return [GATE.format_violation(v) for v in found] + [f"{where} [en] 번역 없음: {m!r}" for m in missing]


# ── 진단(스펙 §6-1) — 규칙 표·종료 코드·패키지 누락·예외·폴백 ───────────────────
def _diagnoses() -> list:
    """기본 화면(홈 '문제' 카드)에 나올 수 있는 진단 전부 — (어디, Diagnosis 또는 규칙)."""
    rules = (fd._LLAMA_ARG_RULE,) + fd._RULES + tuple(fd._EXIT_CODES.values()) + (fd._FALLBACK,)
    out = [(f"diagnosis/{r.code}", r) for r in rules]
    out += [
        ("diagnosis/server_package_missing", fd.diagnose("Main", 1, ["ModuleNotFoundError: No module named 'x'"])),
        ("diagnosis/voice_package_missing", fd.diagnose("TTS", 1, ["ModuleNotFoundError: No module named 'x'"])),
        ("diagnosis/python_exception", fd.diagnose("Main", 1, ["Traceback (most recent call last):",
                                                                "RuntimeError: boom"])),
    ]
    return out


def test_diagnosis_basic_text_has_no_dev_terms():
    """진단의 쉬운 원인·해결(summary·advice)에 금지어가 없다 — 한국어와 영어 둘 다. detail·evidence는 '▸ 자세히'라 뺀다."""
    problems = []
    for where, d in _diagnoses():
        problems += _check(f"{where}/summary", d.summary)
        problems += _check(f"{where}/advice", d.advice)
    assert not problems, "\n".join(problems)
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_failure_diagnosis.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `78 failed, 26 passed`. 진단 테스트는 `AttributeError: 'Diagnosis' object has no attribute 'code'`, 게이트는 `AttributeError: module 'Core.runtime.failure_diagnosis' has no attribute '_FALLBACK'`.

- [ ] **Step 3: 구현 — `failure_diagnosis.py` 다시 쓰기**

`OpenMascotAI_Server/Core/runtime/failure_diagnosis.py`를 아래 내용으로 바꾼다(Write 도구). 패턴·규칙 순서·판정 흐름(`_diagnose`)은 그대로이고, 규칙이 `_Rule`이 되어 문구 셋(쉬운 원인·해결, 기술 안내)과 바로 가기·이름을 든다. 예전 원인·해결 문구의 기술 내용(netsh 명령·포트 목록·`Q4_K_M`·`exit code=0x…`·pip 명령)은 `detail`로 옮겼다. 한국어 Windows 오류 문구를 맞추는 패턴 세 줄에는 `# loc-ignore`를 단다.

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/failure_diagnosis.py
# 서버(Main/LLM/TTS/ASR) 출력에서 오류를 사람이 이해할 수 있는 진단으로 바꾼다.
#  - classify_line: 실시간 출력 줄의 오류성 판정 (로그창 색상 강조용)
#  - diagnose: 비정상 종료 시 최근 출력 → 진단(시그니처 테이블 기반). llama-server(LLM·ASR)에만 거는 규칙
#    (인자 거부 — 나이틀리 llama.cpp가 서버가 넘긴 옵션을 모를 때)은 서버 이름으로 가른다. 파이썬 패키지 누락의 안내도
#    서버 이름으로 가른다 — TTS는 목소리 엔진 꾸러미 목록(Lib/GptSoVits/requirements_onnx.txt), 메인은 서버 목록(requirements.txt).
# 진단 하나(Diagnosis)는 기본 화면에 보일 쉬운 원인(summary)·해결(advice), '▸ 자세히'에 보일 기술 안내(detail)·근거 원문
# (evidence), 바로 가기(action), 규칙 이름(code)을 든다(스펙 2026-10-13 control-panel-ui §6-1). 문구는 ui_text라 웹이
# 번역한다(to_payload의 *_i18n). summary·advice는 기본 화면 금지어 검사를 받는다(tests/manager/test_basic_view_copy.py)
# — 명령·포트·설정 키·파일 이름·엔진 이름은 detail에만 쓴다. 로그에는 감독자가 원인·해결·자세히·근거를 모두 남긴다.
# Qt 무관 순수 모듈. 어떤 입력에도 예외를 던지지 않는 것이 계약이다.
# 부르는 곳: Core/manager/output_pipeline.py(classify_line — 출력 줄마다)·
# Core/manager/supervisor.py(diagnose — 자식 프로세스가 비정상 종료했을 때).
# EN: Turns child-process (main/LLM/TTS/ASR server) output into human-readable diagnoses. A Diagnosis carries a
#     plain-language summary/advice for the basic view, technical detail and raw evidence for the "Details" fold,
#     a jump target (action) and a stable rule code; to_payload() is the structured form the supervisor publishes.
#     classify_line() tags live lines as error/warning for the log view (output_pipeline.py). Pure module; never raises.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re
from dataclasses import dataclass, field
from typing import List, Optional, Tuple

from Core.runtime.ui_text import ui_text, ui_value

# 바로 가기 대상 탭 — 관리 패널 사이드바의 data-tab id(스펙 2026-10-13 control-panel-ui §2의 탭 구성).
ACTION_TABS = ("monitoring", "character", "memory", "llm", "ttsfilter", "library", "devices", "sql", "update", "about",
               "logs")


def tab_action(target: str, key: str = "") -> dict:
    """탭 바로 가기 {"kind": "tab", "target": 탭 id, "key": 설정 키 또는 ""}.

    key는 고급 칸으로 보낼 때만 채운다(Core/manager/config_service.SETTING_APPLY의 키) — 웹이 '고급 설정 보기'를 켜고 그
    칸으로 옮긴다(공통 설계 §4-4). 버튼 이름은 웹이 탭 이름으로 붙인다."""
    return {"kind": "tab", "target": target, "key": key}


def doc_action(page: str) -> dict:
    """설명서 바로 가기 {"kind": "doc", "page": 설명서 파일 경로(확장자 없음 — 웹 docs.docUrl이 주소를 만든다)}."""
    return {"kind": "doc", "page": page}


@dataclass(frozen=True)
class Diagnosis:
    """비정상 종료·기동 실패 진단 — 감독자가 [진단] 로그 줄과 상태 스냅샷(status.diagnosis)에 싣는다."""
    summary: str                              # 쉬운 원인 한 줄(기본 화면)
    advice: str                               # 쉬운 해결 한 줄(기본 화면)
    evidence: List[str] = field(default_factory=list)  # 근거 원시 줄 (최대 3개, '▸ 자세히')
    detail: str = ""                          # 기술 안내 — 명령·포트·설정 키·파일 이름('▸ 자세히')
    action: Optional[dict] = None             # 바로 가기(tab_action·doc_action) 또는 None
    code: str = ""                            # 규칙 이름 — 웹·테스트는 문구 대신 이것으로 가른다

    def to_payload(self) -> dict:
        """상태 스냅샷용 dict — 문구 셋은 {필드, 필드_i18n}(웹 tMsg가 번역), action·evidence는 사본."""
        return {"code": self.code, **ui_value("summary", self.summary), **ui_value("advice", self.advice),
                **ui_value("detail", self.detail), "action": dict(self.action) if self.action else None,
                "evidence": list(self.evidence)}


@dataclass(frozen=True)
class _Rule:
    """진단 규칙 하나 — 출력 줄 패턴(종료 코드 규칙은 빈 튜플)과 진단 문구."""
    code: str
    patterns: Tuple[re.Pattern, ...]
    summary: str
    advice: str
    detail: str = ""
    action: Optional[dict] = None


def _diagnosis(rule: _Rule, evidence: List[str]) -> Diagnosis:
    """규칙 → 진단(근거 줄을 붙인다)."""
    return Diagnosis(summary=rule.summary, advice=rule.advice, evidence=list(evidence), detail=rule.detail,
                     action=rule.action, code=rule.code)


# ──────────────────────────────────────────────────────────────
# 시그니처 테이블 (위에서부터 첫 매칭 승리)
# ──────────────────────────────────────────────────────────────
def _rx(*patterns: str) -> Tuple[re.Pattern, ...]:
    """정규식 문자열들을 대소문자 무시 패턴 튜플로 컴파일한다(시그니처 테이블 작성용)."""
    return tuple(re.compile(p, re.IGNORECASE) for p in patterns)


# 시그니처 매칭에서 제외할 알려진 무해 줄 — 메모리 피팅의 예정된 실패는
# MTP 규칙을 촉발하면 안 된다 (다른 규칙은 같은 줄의 진짜 신호를 계속 잡는다)
_BENIGN_LINE_RE = _rx(r"normal during memory fitting", r"\[spec\] failed to measure")
# ※ 표시 숨김 목록(Core/manager/output_pipeline.NOISY_KEYWORDS)과 취지를 같이한다 — 수정 시 함께 검토

_MODULE_RE = re.compile(r"ModuleNotFoundError: No module named '([^']+)'")
_TRACEBACK_RE = re.compile(r"Traceback \(most recent call last\)")
_EXCEPTION_LINE_RE = re.compile(r"^\s*[\w.]*(?:Error|Exception)\b.*:.*|^\s*[\w.]*(?:Error|Exception)\s*$")
# 패키지 누락·서버 설치 안내가 있는 설명서 페이지(docs/manual/{ko,en}/getting-started/install-server.md)
_INSTALL_PAGE = "getting-started/install-server"

# MTP 규칙 — 무해 피팅 줄(_BENIGN_LINE_RE)은 이 규칙에서만 제외한다
# (무관한 크래시가 MTP 실패로 오진되는 것 방지. 다른 규칙은 같은 줄의
#  진짜 신호(OOM 등)를 계속 잡아야 한다)
_MTP_RULE = _Rule(
    "mtp_failed",
    _rx(r"(?:fail\w*|error|not\s*compatible).*(?:\bmtp\b|specul\w*|draft[- ]?model|draft vocab)",
        r"\bmtp\b.*(?:not\s*found|unsupported|not\s*supported|missing|mismatch|invalid|fail)",
        r"(?:unsupported|not\s*supported|invalid|missing).*\bmtp\b",
        r"spec(?:ulative)?\b.*(?:unsupported|not\s*supported|incompatib\w*|mismatch|fail\w*)",
        r"draft[- ]?model.*(?:incompatib\w*|mismatch|vocab|must\s*match)"),
    ui_text("대화 모델의 빠른 생성 기능을 켜지 못했습니다"),
    ui_text("대화 모델 탭 고급 설정에서 빠른 생성 기능을 끈 뒤 다시 켜 보세요"),
    ui_text("MTP/speculative decoding 초기화 실패 — 모델이 MTP를 지원하지 않거나 MTP GGUF가 잘못됐습니다. "
            "MTP 사용을 끄거나 올바른 MTP GGUF를 지정하세요"),
    tab_action("llm", "MTP_ENABLED"),
)

# llama.cpp 인자 거부(조사 A8 #13) — 받는 날의 나이틀리 빌드가 서버가 넘긴 옵션을 없애거나 바꾸면 llama-server가
# 인자 파싱에서 바로 끝난다. b10903 llama-common.dll 실측 문자열: "error: invalid argument: %s",
# 'error while handling argument "%s": %s', "expected value for argument". llama-server(LLM·ASR)에만 건다 —
# 파이썬 프로세스의 "[Errno 22] Invalid argument"·argparse "unrecognized arguments"는 다른 뜻이다(_LLAMA_SERVERS).
# 패턴은 인자 파서 출력 모양으로 좁힌다: 같은 llama-server의 GPU 실행 오류 "CUDA error: invalid argument"(ggml-cuda.dll
# "CUDA error: %s" + cudaGetErrorString(cudaErrorInvalidValue), HIP 빌드는 "ROCm error: …")는 옵션 문제가 아니다 —
# 인자 거부는 콜론 뒤에 넘긴 인자가 온다. "unknown argument"·"unrecognized option"도 뒤에 옵션(-·--)이 올 때만
# (채팅 템플릿의 "Unknown argument 'foo'"·환경 변수 경고 등은 아니다).
_LLAMA_ARG_RULE = _Rule(
    "engine_option_rejected",
    _rx(r"\berror:\s*invalid argument:\s*\S", r"error while handling argument", r"expected value for argument",
        r"unknown argument:?\s*\W?-{1,2}\w", r"unrecognized (?:option|argument)s?:?\s*\W?-{1,2}\w"),
    ui_text("대화 엔진이 서버가 넘긴 설정을 알아듣지 못했습니다"),
    ui_text("다운로드 탭에서 대화 엔진을 다시 받거나 서버를 업데이트하세요"),
    ui_text("llama.cpp 빌드가 서버가 넘긴 옵션을 모릅니다 — 받은 나이틀리 빌드에서 그 옵션이 없어졌거나 이름이 "
            "바뀌었을 수 있습니다. 근거 줄의 옵션 이름을 확인하세요"),
    tab_action("library"),
)
_LLAMA_SERVERS = frozenset({"LLM", "ASR"})

# 시그니처 규칙들 (MySQL 접속 실패 규칙은 SQLite 전환(2026-08-06)으로 소멸 — 서버가 더 이상
#  MySQL에 접속하지 않아 해당 오류가 나올 수 없다)
_RULES = (
    # Windows 예약 포트(WinError 10013 — Hyper-V·WSL·Docker가 잡아 둔 포트 범위). 반드시 아래 포트 충돌 규칙보다 먼저:
    # uvicorn은 "[Errno 10013] error while attempting to bind ..."처럼 두 규칙에 모두 걸리는 한 줄을 남기는데, 이 경우
    # 끌 "다른 프로그램"이 없다. 한국어 Windows의 10013 문구도 함께 본다(FormatMessage 실측).
    _Rule("port_reserved",
          _rx(r"\[winerror 10013\]", r"\[errno 10013\]", r"access a socket in a way forbidden by its access permissions",
              r"액세스 권한에 의해 숨겨진 소켓"),   # loc-ignore — 한국어 Windows 오류 문구 매칭 패턴
          ui_text("Windows가 서버가 쓰는 통로(포트)를 다른 용도로 잡아 두었습니다"),
          ui_text("PC를 다시 시작한 뒤 서버를 다시 켜 보세요"),
          ui_text("netsh interface ipv4 show excludedportrange protocol=tcp 로 예약 범위를 확인하세요 — 서버 포트"
                  "(3545/3546/3982/4595/3983)가 그 안에 있으면 PC를 다시 시작하면 대개 풀립니다(Hyper-V·WSL·Docker가 "
                  "범위를 잡아 둡니다)"),
          doc_action("troubleshooting")),
    # llama-server는 바인드 실패를 errno 없이 "couldn't bind HTTP server socket"으로만 남긴다(b10903 실측 문자열) —
    # 예약 포트인지 알 수 없어 기술 안내에 netsh 확인을 함께 둔다.
    _Rule("port_in_use",
          _rx(r"address already in use", r"error while attempting to bind", r"bind on address",
              r"\[winerror 10048\]", r"errno 10048", r"couldn't bind http server socket"),
          ui_text("다른 프로그램이 서버가 쓰는 통로(포트)를 쓰고 있습니다"),
          ui_text("그 프로그램을 끈 뒤 서버를 다시 켜 보세요. 어떤 프로그램인지 모르면 PC를 다시 시작하세요"),
          ui_text("포트(3545/3546/3982/4595/3983)를 쓰는 다른 프로그램을 종료하세요 — 쓰는 프로그램이 없으면 "
                  "netsh interface ipv4 show excludedportrange protocol=tcp 로 Windows 예약 포트인지 확인하세요"),
          doc_action("troubleshooting")),
    _Rule("out_of_memory",
          _rx(r"out of memory", r"failed to allocate", r"erroroutofdevicememory", r"memoryerror"),
          ui_text("그래픽카드 메모리가 모자랍니다"),
          ui_text("더 작은 대화 모델을 고르거나 외부 서비스(API)로 바꾸세요"),
          ui_text("GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화(Q4_K_M 등) 모델을 쓰세요 — 대화 모델 탭 고급 "
                  "설정의 '성능·메모리'에서 바꿉니다"),
          tab_action("llm")),
    # CUDA 백엔드(Task 9) 진단 규칙 — 스펙 2026-09-07 §5-4.
    # 반드시 위 GPU/메모리 부족 규칙 뒤에 둔다: "CUDA out of memory" 같은 줄은
    # CUDA DLL/드라이버 규칙이 아니라 메모리 부족 규칙으로 먼저 잡혀야 한다.
    _Rule("cuda_runtime_missing",
          _rx(r"cudart64_\d+\.dll", r"cublas(?:lt)?64_\d+\.dll", r"failed to load.*ggml-cuda"),
          ui_text("대화 엔진 (NVIDIA 전용)의 파일 일부가 없습니다"),
          ui_text("다운로드 탭에서 대화 엔진 (NVIDIA 전용)을 다시 받으세요"),
          ui_text("CUDA 런타임 DLL(cudart64_*.dll·cublas64_*.dll)을 찾지 못했습니다 — llama.cpp (CUDA)를 다시 받으면 "
                  "함께 설치됩니다"),
          tab_action("library")),
    _Rule("nvidia_driver_old",
          _rx(r"cuda driver version is insufficient", r"cudaErrorInsufficientDriver",
              r"unsupported display driver"),
          ui_text("NVIDIA 그래픽카드 드라이버가 대화 엔진이 요구하는 것보다 오래됐습니다"),
          ui_text("그래픽카드 드라이버를 최신으로 업데이트한 뒤 서버를 다시 켜 보세요"),
          ui_text("드라이버가 CUDA 빌드보다 오래됐습니다 — 드라이버를 업데이트하거나 대화 모델 탭 고급 설정의 실행 "
                  "백엔드를 Vulkan으로 바꾸세요"),
          tab_action("llm", "BACKEND")),
    _Rule("cuda_no_device",
          _rx(r"no cuda-capable device is detected", r"cudaErrorNoDevice"),
          ui_text("대화 엔진 (NVIDIA 전용)이 쓸 그래픽카드를 찾지 못했습니다"),
          ui_text("대화 모델 탭에서 고른 그래픽카드가 NVIDIA인지, 그래픽카드 드라이버가 정상인지 확인하세요"),
          ui_text("CUDA에서 쓸 GPU를 찾지 못했습니다 — 대화 모델 탭 고급 설정의 그래픽카드 선택(GPU_INDEX)이 NVIDIA를 "
                  "가리키는지 확인하거나 실행 백엔드를 Vulkan으로 바꾸세요"),
          tab_action("llm", "GPU_INDEX")),
    # 옛 row 분할의 split buffer — 서버는 2026-10-10부터 row를 넘기지 않지만(tensor로 대체) 옛 서버·수동 인자 대비로 남긴다.
    _Rule("split_unsupported",
          _rx(r"does not support split buffers"),
          ui_text("지금 설정으로는 대화 모델을 그래픽카드 여러 장에 이렇게 나눠 싣지 못합니다"),
          ui_text("대화 모델 탭 고급 설정에서 분할 방식을 '레이어 분할'로 바꾸세요"),
          ui_text("현재 백엔드는 이 분할 방식(split buffer — 옛 row 분할)을 지원하지 않습니다 — 분할 방식을 레이어로 "
                  "바꾸세요"),
          tab_action("llm", "SPLIT_MODE")),
    # 텐서 병렬(메타 백엔드) 단정 — 실사례(2026-10-10 윈도우 서버 RTX 3090×2): 런타임 LoRA(--lora-scaled)와 함께 쓰면
    # "ggml-backend-meta.cpp:537: GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN) failed" 한 줄만 남기고 abort(0xC0000409).
    # 서버는 LoRA를 합친 모델(lora_merge)로 피하므로, 그래도 여기 오면 모델·옵션 조합이 메타 백엔드 밖이다. 아래 일반 단정 규칙보다 먼저.
    _Rule("tensor_parallel_failed",
          _rx(r"ggml-backend-meta\.cpp.*GGML_ASSERT", r"GGML_BACKEND_SPLIT_AXIS"),
          ui_text("그래픽카드 여러 장에 나눠 싣는 방식(텐서 병렬)이 지금 대화 모델 조합을 처리하지 못했습니다"),
          ui_text("분할 방식을 '레이어 분할'로 바꾸세요. 캐릭터 말투(LoRA)를 쓴다면 합친 모델을 만들거나 캐릭터 말투를 "
                  "'없음'으로 두세요"),
          ui_text("llama.cpp 메타 백엔드 단정 실패(ggml-backend-meta.cpp GGML_ASSERT) — 텐서 병렬은 런타임 LoRA"
                  "(--lora-scaled)를 처리하지 못합니다. 합친 모델(대화 모델 탭 → [합친 모델 만들기])을 쓰거나 분할 방식을 "
                  "레이어로 바꾸세요"),
          tab_action("llm", "SPLIT_MODE")),
    # llama.cpp 내부 단정(GGML_ASSERT) — 레벨 접두사가 없는 한 줄이라 classify_line도 따로 잡는다(_LINE_ERROR_PATTERNS).
    _Rule("engine_assert",
          _rx(r"GGML_ASSERT\(.*\) failed"),
          ui_text("대화 엔진이 내부 오류로 멈췄습니다"),
          ui_text("대화 모델 탭 고급 설정의 분할 방식 등을 기본값으로 되돌리고 캐릭터 말투(LoRA)를 '없음'으로 둔 뒤 "
                  "다시 켜 보세요"),
          ui_text("llama.cpp 내부 단정 실패(GGML_ASSERT) — 근거 줄의 파일·조건을 확인하고 분할 방식·캐시 양자화·MTP·LoRA를 "
                  "기본값으로 되돌려 보세요"),
          tab_action("llm", "SPLIT_MODE")),
    # CUDA 실행 오류(ggml-cuda "CUDA error: %s") — 메모리 부족("CUDA error: out of memory")은 위 규칙이 먼저 잡는다.
    _Rule("cuda_error",
          _rx(r"\bCUDA error:"),
          ui_text("대화 엔진 (NVIDIA 전용)이 실행 중 오류로 멈췄습니다"),
          ui_text("그래픽카드 드라이버를 업데이트한 뒤 다시 켜 보세요. 계속되면 대화 모델 탭 고급 설정의 실행 백엔드를 "
                  "바꿔 보세요"),
          ui_text("CUDA 실행 오류 — 그래픽카드 메모리·드라이버 상태를 확인하고, 계속되면 분할 방식을 레이어로 바꾸거나 "
                  "실행 백엔드를 Vulkan으로 바꿔 보세요"),
          tab_action("llm", "BACKEND")),
    _Rule("model_load_failed",
          _rx(r"failed to load model", r"gguf_init_from_file", r"invalid magic",
              r"failed to open gguf"),
          ui_text("대화 모델 파일을 불러오지 못했습니다"),
          ui_text("대화 모델 탭에서 모델을 다시 고르세요. 파일이 망가졌다면 다운로드 탭에서 다시 받으세요"),
          ui_text("llama.cpp가 모델 GGUF를 열지 못했습니다 — 모델 경로(LOCATION·LOCATION_MODEL)를 확인하고, 받다 끊긴 "
                  "파일이면 다시 받으세요"),
          tab_action("llm")),
    _Rule("graphics_init_failed",
          _rx(r"vk::.*error", r"vulkan.*(failed|error|no device)", r"errorinitializationfailed"),
          ui_text("대화 엔진이 그래픽카드를 쓸 준비를 하지 못했습니다"),
          ui_text("그래픽카드 드라이버를 최신으로 업데이트한 뒤 서버를 다시 켜 보세요"),
          ui_text("Vulkan GPU 초기화 실패 — 드라이버를 업데이트하고 대화 모델 탭 고급 설정의 그래픽카드 선택"
                  "(GPU_INDEX)을 확인하세요"),
          tab_action("llm", "GPU_INDEX")),
    _Rule("file_missing",
          _rx(r"filenotfounderror", r"no such file or directory", r"cannot find the file",
              r"지정된 파일을 찾을 수 없습니다"),   # loc-ignore — 한국어 Windows 오류 문구 매칭 패턴
          ui_text("필요한 파일이 없습니다"),
          ui_text("다운로드 탭의 필수 파일에서 빠진 것을 다시 받으세요"),
          ui_text("근거 줄의 경로를 확인하세요 — 필수 파일이면 다운로드 탭 → 필수 파일에서 다시 받고, 대화 모델 파일이면 "
                  "대화 모델 탭에서 다시 고르세요"),
          tab_action("library")),
    _Rule("file_access_denied",
          _rx(r"permissionerror", r"access is denied",
              r"액세스가 거부"),   # loc-ignore — 한국어 Windows 오류 문구 매칭 패턴
          ui_text("파일을 읽거나 쓸 권한이 없습니다"),
          ui_text("그 파일을 쓰는 다른 프로그램(백신 포함)을 닫은 뒤 다시 켜 보세요. 계속되면 관리 패널을 관리자 권한으로 "
                  "실행해 보세요"),
          ui_text("파일 접근 권한 문제(PermissionError·Access is denied) — 근거 줄의 경로를 다른 프로그램이 쥐고 있는지 "
                  "확인하세요")),
    _MTP_RULE,
)

# Windows NTSTATUS 종료 코드 해석 (부호 정규화 후 비교) — 코드 번호는 detail에만 싣는다
_EXIT_CODES = {
    0xC0000135: _Rule(
        "dll_missing", (),
        ui_text("실행에 필요한 Windows 구성 요소가 없습니다"),
        ui_text("다운로드 탭에서 필수 파일을 다시 받으세요. 그래도 안 되면 Microsoft Visual C++ 재배포 패키지를 "
                "설치하세요"),
        ui_text("필요한 DLL을 찾지 못해 끝났습니다(종료 코드 0xC0000135) — VC++ 재배포 패키지를 설치하거나 필수 파일을 "
                "다시 받으세요(CUDA 백엔드면 llama.cpp (CUDA)를 다시 받으세요)"),
        tab_action("library")),
    0xC0000005: _Rule(
        "crashed", (),
        ui_text("프로그램이 갑자기 멈췄습니다"),
        ui_text("그래픽카드 드라이버를 업데이트하고 대화 모델 파일이 온전한지 확인한 뒤 다시 켜 보세요"),
        ui_text("메모리 접근 위반으로 끝났습니다(종료 코드 0xC0000005) — 그래픽 드라이버와 모델 파일 상태를 확인하세요")),
    0xC000013A: _Rule(
        "killed", (),
        ui_text("다른 프로그램이 서버를 강제로 껐습니다"),
        ui_text("작업 관리자나 백신 프로그램이 끄지 않았는지 확인한 뒤 다시 켜 보세요"),
        ui_text("외부에서 강제 종료됐습니다(종료 코드 0xC000013A — Ctrl+C·작업 끝내기)")),
    # Windows의 abort()/__fastfail — llama.cpp의 GGML_ASSERT·GGML_ABORT·CUDA 오류가 전부 이 코드로 끝난다
    # (실사례 2026-10-10: 텐서 병렬 + LoRA 단정). 원인 줄은 대화 모델 기록(LLM 로그)에만 남으므로 그쪽을 보라고 안내한다.
    0xC0000409: _Rule(
        "engine_aborted", (),
        ui_text("대화 엔진이 내부 오류로 강제 종료됐습니다"),
        ui_text("대화 모델 탭 고급 설정에서 분할 방식을 '레이어 분할'로 바꾸고 캐릭터 말투(LoRA)를 '없음'으로 둔 뒤 "
                "다시 켜 보세요"),
        ui_text("프로그램 내부 오류로 강제 종료됐습니다(abort — 단정 실패·CUDA 오류, 종료 코드 0xC0000409) — 기록·진단 "
                "탭의 대화 모델 기록에서 GGML_ASSERT·CUDA error 줄을 확인하세요. 텐서 병렬이면 분할 방식을 레이어로 바꿔 "
                "보세요"),
        tab_action("llm", "SPLIT_MODE")),
}

# 시그니처·종료 코드로 못 가른 경우 — 파이썬 예외(마지막 예외 줄)와 폴백
_ASK_FOR_HELP = ui_text("서버를 다시 켜 보세요. 계속되면 [진단 묶음 저장]으로 자료를 모아 문의하세요")
_EXCEPTION_SUMMARY = ui_text("서버 프로그램이 예상하지 못한 오류로 멈췄습니다")
_FALLBACK = _Rule(
    "unknown", (),
    ui_text("원인을 자동으로 찾지 못했습니다"),
    _ASK_FOR_HELP,
    ui_text("기록·진단 탭의 서버 기록에서 마지막 오류 줄을 확인하세요"),
    tab_action("logs"))

# classify_line용 오류/경고 시그니처 (보수적 — 오탐이 누락보다 나쁘다)
_LINE_ERROR_PATTERNS = _rx(
    r"Traceback \(most recent call last\)",
    r"^\s*[\w.]*(?:Error|Exception)\b\s*:",   # 예외 줄 (RuntimeError: ... 형태)
    r"\bCRITICAL\b", r"\bFATAL\b",
    r"failed to load", r"failed to allocate", r"failed to open",
    r"address already in use", r"modulenotfounderror",
    r"^\s*\d+(?:\.\d+){3}\s+E\s",  # llama-server(b10186) 자체 로그의 E 접두사 줄
    # ggml abort 계열 — 레벨 접두사 없이 한 줄만 남기고 프로세스가 죽는다(0xC0000409). INFO로 묻히면 시스템 로그·[진단] 근거에
    # 안 올라 원인을 볼 수 없었다(실사례 2026-10-10 텐서 병렬 + LoRA 단정).
    r"GGML_ASSERT\(", r"\bGGML_ABORT\b", r"\bggml_abort\b", r"\bCUDA error\b",
)
_LINE_WARNING_RE = re.compile(r"\bwarning\b|^\s*\d+(?:\.\d+){3}\s+W\s", re.IGNORECASE)


# ──────────────────────────────────────────────────────────────
# 공개 API
# ──────────────────────────────────────────────────────────────
def classify_line(line: str) -> Optional[int]:
    """실시간 출력 줄의 오류성 판정. logging.ERROR/WARNING 또는 None(평상)."""
    try:
        if any(p.search(line) for p in _LINE_ERROR_PATTERNS):
            return logging.ERROR
        if _LINE_WARNING_RE.search(line):
            return logging.WARNING
        return None
    except Exception:
        return None


def diagnose(server_name: str, exit_code: int, recent_lines: List[str]) -> Diagnosis:
    """비정상 종료의 원인을 최근 출력에서 진단한다. 항상 Diagnosis를 돌려준다."""
    try:
        return _diagnose(server_name, exit_code, list(recent_lines))
    except Exception:
        return _diagnosis(_FALLBACK, [])


# ──────────────────────────────────────────────────────────────
# 내부 구현
# ──────────────────────────────────────────────────────────────
def _package_missing(server_name: str, module: str, line: str) -> Diagnosis:
    """파이썬 패키지 누락 — 모듈 이름으로 pip install 하지 않고 그 프로세스의 꾸러미 목록 전체를 다시 설치하게 한다(모듈
    이름과 꾸러미 이름이 다른 경우가 많다: pyopenjtalk → pyopenjtalk-plus, PIL → Pillow). TTS 프로세스(GptSoVits)가 쓰는
    꾸러미는 공용(onnxruntime-webgpu·numpy·fastapi·uvicorn·pydantic)까지 전부 목소리 엔진 목록에 있다. LLM·ASR(llama-server)은
    파이썬이 아니다. 명령은 사용설명서(서버 설치 '목소리 엔진 꾸러미 설치'·문제 해결 '파이썬 패키지 누락')와 같다."""
    if server_name == "TTS":
        return Diagnosis(
            summary=ui_text("목소리 엔진에 필요한 구성 요소가 설치되지 않았습니다"),
            advice=ui_text("설치 안내의 '목소리 엔진 꾸러미 설치'를 따라 한 뒤 서버를 다시 켜세요"),
            evidence=[line],
            detail=ui_text("빠진 파이썬 패키지: {0} — 서버 폴더에서 python -m pip install -r "
                           "Lib/GptSoVits/requirements_onnx.txt 로 목소리 엔진 꾸러미를 설치하세요", module),
            action=doc_action(_INSTALL_PAGE), code="voice_package_missing")
    return Diagnosis(
        summary=ui_text("서버에 필요한 구성 요소가 설치되지 않았습니다"),
        advice=ui_text("설치 안내대로 서버 꾸러미를 다시 설치한 뒤 서버를 다시 켜세요"),
        evidence=[line],
        detail=ui_text("빠진 파이썬 패키지: {0} — 서버 폴더에서 python -m pip install -r requirements.txt 를 다시 "
                       "실행하세요", module),
        action=doc_action(_INSTALL_PAGE), code="server_package_missing")


def _diagnose(server_name: str, exit_code: int, lines: List[str]) -> Diagnosis:
    """diagnose()의 본체 — 우선순위대로 원인을 찾는다(예외는 diagnose가 폴백으로 감싼다).

    순서: ① ModuleNotFoundError(모듈명 추출) → ② 시그니처 규칙(llama-server면 인자 거부 규칙을 맨 앞에 둔 _RULES,
    규칙 순·최근 줄 우선) → ③ 일반 traceback의 마지막 예외 줄 → ④ Windows NTSTATUS 종료 코드 → ⑤ 폴백(오류성 줄 3개).
    server_name은 문구에 쓰지 않는다 — llama-server 전용 규칙(_LLAMA_ARG_RULE)을 걸지 말지와 패키지 누락의 안내(TTS면
    목소리 엔진 꾸러미 목록)만 가른다.
    """
    for line in reversed(lines):
        m = _MODULE_RE.search(line)
        if m:
            return _package_missing(server_name, m.group(1), line.strip())

    # 시그니처 규칙 매칭 (최근 줄 우선) — 인자 거부는 llama-server만(파싱에서 바로 끝나 다른 신호가 없다)
    rules = ((_LLAMA_ARG_RULE,) if server_name in _LLAMA_SERVERS else ()) + _RULES
    for rule in rules:
        for line in reversed(lines):
            if rule is _MTP_RULE and any(b.search(line) for b in _BENIGN_LINE_RE):
                continue
            if any(p.search(line) for p in rule.patterns):
                return _diagnosis(rule, [line.strip()])

    # 일반 traceback — 마지막 예외 줄을 기술 안내·근거로
    if any(_TRACEBACK_RE.search(line) for line in lines):
        exc_line = next(
            (line.strip() for line in reversed(lines) if _EXCEPTION_LINE_RE.match(line)),
            "",
        )
        if exc_line:
            return Diagnosis(
                summary=_EXCEPTION_SUMMARY, advice=_ASK_FOR_HELP, evidence=[exc_line],
                detail=ui_text("파이썬 예외: {0} — traceback 마지막 줄이 실제 원인입니다", exc_line),
                code="python_exception")

    # 종료 코드 해석
    code32 = exit_code & 0xFFFFFFFF if isinstance(exit_code, int) else 0
    if code32 in _EXIT_CODES:
        return _diagnosis(_EXIT_CODES[code32], [])

    # 폴백 — 마지막 오류성 줄 최대 3개를 근거로
    error_lines = [line.strip() for line in lines if classify_line(line) == logging.ERROR]
    return _diagnosis(_FALLBACK, error_lines[-3:])
```

- [ ] **Step 4: 번역 허용 목록에서 `failure_diagnosis.py` 지우기**

이제 이 파일의 화면 문구는 전부 `ui_text`이고 나머지 한국어는 `# loc-ignore`라 감싸기 위반이 없다 — `keep` 줄이 남아 있으면 번역 게이트 `test_allowlist_is_current`가 실패한다. `scripts/i18n/allowlist.txt`를 바꾼다(Edit 도구).

바꾸기 전:
```text
keep OpenMascotAI_Server/Core/runtime/essential_check.py   # 기동 필수 파일 점검 결과 — 로그 전용(startup_checks가 로그로만 남긴다)
keep OpenMascotAI_Server/Core/runtime/failure_diagnosis.py   # 비정상 종료 진단 — 서버 로그 전용(스펙 §2 로그 범위 밖)·OS 오류 문구 매칭 패턴
```
바꾼 뒤:
```text
keep OpenMascotAI_Server/Core/runtime/essential_check.py   # 기동 필수 파일 점검 결과 — 로그 전용(startup_checks가 로그로만 남긴다)
```

- [ ] **Step 5: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +70 −0 → …개`(새 진단 문구 70개 — 다른 진행 중 작업의 새 키가 있으면 +가 그만큼 크다).

스크래치 폴더에 `fill_3a_t1.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "CUDA 런타임 DLL(cudart64_*.dll·cublas64_*.dll)을 찾지 못했습니다 — llama.cpp (CUDA)를 다시 받으면 함께 설치됩니다": "The CUDA runtime DLLs (cudart64_*.dll, cublas64_*.dll) were not found - downloading llama.cpp (CUDA) again installs them",
  "CUDA 실행 오류 — 그래픽카드 메모리·드라이버 상태를 확인하고, 계속되면 분할 방식을 레이어로 바꾸거나 실행 백엔드를 Vulkan으로 바꿔 보세요": "CUDA runtime error - check graphics memory and the driver; if it keeps happening, switch the split mode to layer or set the backend to Vulkan",
  "CUDA에서 쓸 GPU를 찾지 못했습니다 — 대화 모델 탭 고급 설정의 그래픽카드 선택(GPU_INDEX)이 NVIDIA를 가리키는지 확인하거나 실행 백엔드를 Vulkan으로 바꾸세요": "CUDA found no usable GPU - check that the graphics card selection (GPU_INDEX) in the Chat model tab's advanced settings points to an NVIDIA card, or set the backend to Vulkan",
  "GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화(Q4_K_M 등) 모델을 쓰세요 — 대화 모델 탭 고급 설정의 '성능·메모리'에서 바꿉니다": "Lower the GPU layer count or the context length, or use a smaller quantization (e.g. Q4_K_M) - change these under 'Performance & memory' in the Chat model tab's advanced settings",
  "MTP/speculative decoding 초기화 실패 — 모델이 MTP를 지원하지 않거나 MTP GGUF가 잘못됐습니다. MTP 사용을 끄거나 올바른 MTP GGUF를 지정하세요": "MTP/speculative decoding failed to start - the model does not support MTP or the MTP GGUF is wrong. Turn off Use MTP or choose the right MTP GGUF",
  "NVIDIA 그래픽카드 드라이버가 대화 엔진이 요구하는 것보다 오래됐습니다": "The NVIDIA graphics driver is older than the chat engine needs",
  "PC를 다시 시작한 뒤 서버를 다시 켜 보세요": "Restart the PC, then start the server again",
  "Vulkan GPU 초기화 실패 — 드라이버를 업데이트하고 대화 모델 탭 고급 설정의 그래픽카드 선택(GPU_INDEX)을 확인하세요": "Vulkan GPU initialization failed - update the driver and check the graphics card selection (GPU_INDEX) in the Chat model tab's advanced settings",
  "Windows가 서버가 쓰는 통로(포트)를 다른 용도로 잡아 두었습니다": "Windows has reserved a channel (port) the server uses for something else",
  "llama.cpp 내부 단정 실패(GGML_ASSERT) — 근거 줄의 파일·조건을 확인하고 분할 방식·캐시 양자화·MTP·LoRA를 기본값으로 되돌려 보세요": "llama.cpp internal assertion failed (GGML_ASSERT) - check the file and condition in the evidence line and reset the split mode, cache quantization, MTP and LoRA to their defaults",
  "llama.cpp 메타 백엔드 단정 실패(ggml-backend-meta.cpp GGML_ASSERT) — 텐서 병렬은 런타임 LoRA(--lora-scaled)를 처리하지 못합니다. 합친 모델(대화 모델 탭 → [합친 모델 만들기])을 쓰거나 분할 방식을 레이어로 바꾸세요": "llama.cpp meta-backend assertion failed (ggml-backend-meta.cpp GGML_ASSERT) - tensor parallel cannot handle a runtime LoRA (--lora-scaled). Use a merged model (Chat model tab → [Build merged model]) or switch the split mode to layer",
  "llama.cpp 빌드가 서버가 넘긴 옵션을 모릅니다 — 받은 나이틀리 빌드에서 그 옵션이 없어졌거나 이름이 바뀌었을 수 있습니다. 근거 줄의 옵션 이름을 확인하세요": "The llama.cpp build does not know an option the server passed - the nightly build may have removed or renamed it. Check the option name in the evidence line",
  "llama.cpp가 모델 GGUF를 열지 못했습니다 — 모델 경로(LOCATION·LOCATION_MODEL)를 확인하고, 받다 끊긴 파일이면 다시 받으세요": "llama.cpp could not open the model GGUF - check the model path (LOCATION, LOCATION_MODEL) and download the file again if the download was interrupted",
  "netsh interface ipv4 show excludedportrange protocol=tcp 로 예약 범위를 확인하세요 — 서버 포트(3545/3546/3982/4595/3983)가 그 안에 있으면 PC를 다시 시작하면 대개 풀립니다(Hyper-V·WSL·Docker가 범위를 잡아 둡니다)": "Check the reserved ranges with netsh interface ipv4 show excludedportrange protocol=tcp - if a server port (3545/3546/3982/4595/3983) is inside one, restarting the PC usually frees it (Hyper-V, WSL and Docker reserve ranges)",
  "그 파일을 쓰는 다른 프로그램(백신 포함)을 닫은 뒤 다시 켜 보세요. 계속되면 관리 패널을 관리자 권한으로 실행해 보세요": "Close other programs using the file (including antivirus) and start again. If it keeps happening, run the control panel as administrator",
  "그 프로그램을 끈 뒤 서버를 다시 켜 보세요. 어떤 프로그램인지 모르면 PC를 다시 시작하세요": "Close that program, then start the server again. If you don't know which program it is, restart the PC",
  "그래픽카드 드라이버를 업데이트하고 대화 모델 파일이 온전한지 확인한 뒤 다시 켜 보세요": "Update the graphics driver and check that the chat model file is intact, then start again",
  "그래픽카드 드라이버를 업데이트한 뒤 다시 켜 보세요. 계속되면 대화 모델 탭 고급 설정의 실행 백엔드를 바꿔 보세요": "Update the graphics driver and start again. If it keeps happening, change the Backend in the Chat model tab's advanced settings",
  "그래픽카드 드라이버를 최신으로 업데이트한 뒤 서버를 다시 켜 보세요": "Update the graphics driver to the latest version, then start the server again",
  "그래픽카드 메모리가 모자랍니다": "Not enough graphics memory",
  "그래픽카드 여러 장에 나눠 싣는 방식(텐서 병렬)이 지금 대화 모델 조합을 처리하지 못했습니다": "Tensor parallel (splitting the model across graphics cards) could not handle the current chat model combination",
  "근거 줄의 경로를 확인하세요 — 필수 파일이면 다운로드 탭 → 필수 파일에서 다시 받고, 대화 모델 파일이면 대화 모델 탭에서 다시 고르세요": "Check the path in the evidence line - download required files again under Downloads tab → Required files, and choose chat model files again on the Chat model tab",
  "기록·진단 탭의 서버 기록에서 마지막 오류 줄을 확인하세요": "Check the last error lines in the server log on the Logs & diagnostics tab",
  "다른 프로그램이 서버가 쓰는 통로(포트)를 쓰고 있습니다": "Another program is using a channel (port) the server needs",
  "다른 프로그램이 서버를 강제로 껐습니다": "Another program forced the server to close",
  "다운로드 탭에서 대화 엔진 (NVIDIA 전용)을 다시 받으세요": "Download the chat engine (NVIDIA only) again in the Downloads tab",
  "다운로드 탭에서 대화 엔진을 다시 받거나 서버를 업데이트하세요": "Download the chat engine again in the Downloads tab, or update the server",
  "다운로드 탭에서 필수 파일을 다시 받으세요. 그래도 안 되면 Microsoft Visual C++ 재배포 패키지를 설치하세요": "Download the required files again in the Downloads tab. If that doesn't help, install the Microsoft Visual C++ Redistributable",
  "다운로드 탭의 필수 파일에서 빠진 것을 다시 받으세요": "Download the missing item again under Required files in the Downloads tab",
  "대화 모델 탭 고급 설정에서 분할 방식을 '레이어 분할'로 바꾸고 캐릭터 말투(LoRA)를 '없음'으로 둔 뒤 다시 켜 보세요": "Set the split mode to 'Layer split' in the Chat model tab's advanced settings, set the character style (LoRA) to 'None', then start again",
  "대화 모델 탭 고급 설정에서 분할 방식을 '레이어 분할'로 바꾸세요": "Set the split mode to 'Layer split' in the Chat model tab's advanced settings",
  "대화 모델 탭 고급 설정에서 빠른 생성 기능을 끈 뒤 다시 켜 보세요": "Turn off fast generation in the Chat model tab's advanced settings, then start again",
  "대화 모델 탭 고급 설정의 분할 방식 등을 기본값으로 되돌리고 캐릭터 말투(LoRA)를 '없음'으로 둔 뒤 다시 켜 보세요": "Reset the split mode and other advanced settings on the Chat model tab to their defaults, set the character style (LoRA) to 'None', then start again",
  "대화 모델 탭에서 고른 그래픽카드가 NVIDIA인지, 그래픽카드 드라이버가 정상인지 확인하세요": "Check that the graphics card chosen on the Chat model tab is an NVIDIA card and that its driver works",
  "대화 모델 탭에서 모델을 다시 고르세요. 파일이 망가졌다면 다운로드 탭에서 다시 받으세요": "Choose the model again on the Chat model tab. If the file is damaged, download it again in the Downloads tab",
  "대화 모델 파일을 불러오지 못했습니다": "The chat model file could not be loaded",
  "대화 모델의 빠른 생성 기능을 켜지 못했습니다": "The chat model's fast generation feature could not be turned on",
  "대화 엔진 (NVIDIA 전용)의 파일 일부가 없습니다": "Some files of the chat engine (NVIDIA only) are missing",
  "대화 엔진 (NVIDIA 전용)이 실행 중 오류로 멈췄습니다": "The chat engine (NVIDIA only) stopped with an error while running",
  "대화 엔진 (NVIDIA 전용)이 쓸 그래픽카드를 찾지 못했습니다": "The chat engine (NVIDIA only) could not find a graphics card to use",
  "대화 엔진이 그래픽카드를 쓸 준비를 하지 못했습니다": "The chat engine could not get the graphics card ready",
  "대화 엔진이 내부 오류로 강제 종료됐습니다": "The chat engine was shut down by an internal error",
  "대화 엔진이 내부 오류로 멈췄습니다": "The chat engine stopped because of an internal error",
  "대화 엔진이 서버가 넘긴 설정을 알아듣지 못했습니다": "The chat engine did not recognize a setting the server passed to it",
  "더 작은 대화 모델을 고르거나 외부 서비스(API)로 바꾸세요": "Choose a smaller chat model or switch to an external service (API)",
  "드라이버가 CUDA 빌드보다 오래됐습니다 — 드라이버를 업데이트하거나 대화 모델 탭 고급 설정의 실행 백엔드를 Vulkan으로 바꾸세요": "The driver is older than the CUDA build - update it, or set the backend to Vulkan in the Chat model tab's advanced settings",
  "메모리 접근 위반으로 끝났습니다(종료 코드 0xC0000005) — 그래픽 드라이버와 모델 파일 상태를 확인하세요": "Ended with a memory access violation (exit code 0xC0000005) - check the graphics driver and the model file",
  "목소리 엔진에 필요한 구성 요소가 설치되지 않았습니다": "A component the voice engine needs is not installed",
  "분할 방식을 '레이어 분할'로 바꾸세요. 캐릭터 말투(LoRA)를 쓴다면 합친 모델을 만들거나 캐릭터 말투를 '없음'으로 두세요": "Set the split mode to 'Layer split'. If you use a character style (LoRA), build a merged model or set the character style to 'None'",
  "빠진 파이썬 패키지: {0} — 서버 폴더에서 python -m pip install -r Lib/GptSoVits/requirements_onnx.txt 로 목소리 엔진 꾸러미를 설치하세요": "Missing Python package: {0} - install the voice engine packages with python -m pip install -r Lib/GptSoVits/requirements_onnx.txt in the server folder",
  "빠진 파이썬 패키지: {0} — 서버 폴더에서 python -m pip install -r requirements.txt 를 다시 실행하세요": "Missing Python package: {0} - run python -m pip install -r requirements.txt again in the server folder",
  "서버 프로그램이 예상하지 못한 오류로 멈췄습니다": "The server program stopped because of an unexpected error",
  "서버를 다시 켜 보세요. 계속되면 [진단 묶음 저장]으로 자료를 모아 문의하세요": "Start the server again. If it keeps happening, use [Save diagnostics bundle] and contact us",
  "서버에 필요한 구성 요소가 설치되지 않았습니다": "A component the server needs is not installed",
  "설치 안내대로 서버 꾸러미를 다시 설치한 뒤 서버를 다시 켜세요": "Reinstall the server packages as the installation guide describes, then start the server again",
  "설치 안내의 '목소리 엔진 꾸러미 설치'를 따라 한 뒤 서버를 다시 켜세요": "Follow 'Install the voice engine packages' in the installation guide, then start the server again",
  "실행에 필요한 Windows 구성 요소가 없습니다": "A Windows component needed to run is missing",
  "외부에서 강제 종료됐습니다(종료 코드 0xC000013A — Ctrl+C·작업 끝내기)": "Terminated from outside (exit code 0xC000013A - Ctrl+C or End task)",
  "원인을 자동으로 찾지 못했습니다": "The cause could not be found automatically",
  "작업 관리자나 백신 프로그램이 끄지 않았는지 확인한 뒤 다시 켜 보세요": "Check that Task Manager or antivirus software did not close it, then start again",
  "지금 설정으로는 대화 모델을 그래픽카드 여러 장에 이렇게 나눠 싣지 못합니다": "The current settings cannot split the chat model across graphics cards this way",
  "파이썬 예외: {0} — traceback 마지막 줄이 실제 원인입니다": "Python exception: {0} - the last line of the traceback is the actual cause",
  "파일 접근 권한 문제(PermissionError·Access is denied) — 근거 줄의 경로를 다른 프로그램이 쥐고 있는지 확인하세요": "File access permission problem (PermissionError, Access is denied) - check whether another program is holding the path in the evidence line",
  "파일을 읽거나 쓸 권한이 없습니다": "The server is not allowed to read or write a file",
  "포트(3545/3546/3982/4595/3983)를 쓰는 다른 프로그램을 종료하세요 — 쓰는 프로그램이 없으면 netsh interface ipv4 show excludedportrange protocol=tcp 로 Windows 예약 포트인지 확인하세요": "Close the other program using a server port (3545/3546/3982/4595/3983) - if nothing is using it, check whether Windows reserved it with netsh interface ipv4 show excludedportrange protocol=tcp",
  "프로그램 내부 오류로 강제 종료됐습니다(abort — 단정 실패·CUDA 오류, 종료 코드 0xC0000409) — 기록·진단 탭의 대화 모델 기록에서 GGML_ASSERT·CUDA error 줄을 확인하세요. 텐서 병렬이면 분할 방식을 레이어로 바꿔 보세요": "Aborted by an internal error (assertion failure or CUDA error, exit code 0xC0000409) - look for GGML_ASSERT or CUDA error lines in the chat model log on the Logs & diagnostics tab. With tensor parallel, switch the split mode to layer",
  "프로그램이 갑자기 멈췄습니다": "The program crashed",
  "필요한 DLL을 찾지 못해 끝났습니다(종료 코드 0xC0000135) — VC++ 재배포 패키지를 설치하거나 필수 파일을 다시 받으세요(CUDA 백엔드면 llama.cpp (CUDA)를 다시 받으세요)": "Ended because a required DLL was not found (exit code 0xC0000135) - install the VC++ Redistributable or download the required files again (for the CUDA backend, download llama.cpp (CUDA) again)",
  "필요한 파일이 없습니다": "A required file is missing",
  "현재 백엔드는 이 분할 방식(split buffer — 옛 row 분할)을 지원하지 않습니다 — 분할 방식을 레이어로 바꾸세요": "The current backend does not support this split mode (split buffer - the old row split) - switch the split mode to layer"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3a_t1.json 경로>`
Expected: `web: 70개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_failure_diagnosis.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `104 passed`

Run(`OpenMascotAI_Server` 폴더에서, 진단 줄 가리기 회귀 — 근거 줄에 경로가 남는지): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k real_diagnosis`
Expected: PASS — `1 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

정규식 바이트 확인(저장소 루트) — 제어 문자가 섞이지 않았고 대표 패턴이 글자 그대로인지:
Run: `$PY -c "s=open('OpenMascotAI_Server/Core/runtime/failure_diagnosis.py',encoding='utf-8').read(); b=chr(92); assert not any(c in s for c in (chr(8), chr(9), chr(12))); assert b+'berror:'+b+'s*invalid argument' in s and b+'[winerror 10013'+b+']' in s; print('ok')"`
Expected: `ok`

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/failure_diagnosis.py OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py scripts/i18n/allowlist.txt OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(server): 진단 구조(쉬운 원인·해결 + detail·action·code)와 규칙·종료 코드·패키지 누락·예외·폴백 문구를 쉬운 말로, 기본 화면 문구 금지어 게이트(스펙 2026-10-13 control-panel-ui §6-1)

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 2: 기동 진단 공장 함수(포트·엔진·모델 파일·기동 거부·실행 실패)

감독자가 출력 줄 없이 직접 아는 실패 여덟 가지의 진단을 `failure_diagnosis.py`에 모은다(문구 단일 출처·게이트 한곳). 감독자 배선은 Task 3·4.

**Files:**
- Modify: `OpenMascotAI_Server/Core/runtime/failure_diagnosis.py` (import·머리 주석·파일 끝)
- Modify: `OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py` (파일 끝)
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` (import·`_diagnoses`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py` 끝에 덧붙인다(Edit 도구).

바꾸기 전:
```python
    d = diagnose("ASR", 1, ["srv    init: couldn't bind HTTP server socket, hostname: 127.0.0.1, port: 3983"])
    assert d.code == "port_in_use"
    assert "3983" in d.detail
```
바꾼 뒤:
```python
    d = diagnose("ASR", 1, ["srv    init: couldn't bind HTTP server socket, hostname: 127.0.0.1, port: 3983"])
    assert d.code == "port_in_use"
    assert "3983" in d.detail


# ── 기동 진단(감독자가 직접 만든다) ──────────────────────────────────────

def _launch_diagnoses():
    from types import SimpleNamespace
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]
    return [fd.port_held(3545, holders), fd.port_stuck(3545), fd.port_stuck(None), fd.engine_unavailable("x"),
            fd.asr_engine_unavailable("y"), fd.model_files_invalid("z"), fd.asr_model_missing("C:/m.gguf"),
            fd.merged_model_needed("missing", "a.lora.gguf", "m.gguf"), fd.spawn_failed("LLM", "OSError: boom")]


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
    assert "foo.exe(PID 4321)" in d.detail and "3545" in d.detail
    assert "강제로 끄지 않습니다" in d.advice
    assert d.to_payload()["summary_i18n"]["args"] == [{"tpl": "{0}", "args": [{"tpl": "foo.exe", "args": []}]}]
    assert "?" in fd.port_stuck(None).detail


@pytest.mark.parametrize("status,needle", [("missing", "합친 모델이 없습니다"), ("stale", "다릅니다"),
                                           ("broken", "읽을 수 없습니다")])
def test_merged_model_needed_keeps_the_reason_in_detail(status, needle):
    d = fd.merged_model_needed(status, "a.lora.gguf", "merged.gguf")
    assert d.code == "merged_model_needed" and needle in d.detail
    assert "합친 모델 만들기" in d.advice and "없음" in d.advice and "레이어 분할" in d.advice
    assert d.action == {"kind": "tab", "target": "llm", "key": "SPLIT_MODE"}
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`의 import를 바꾼다(Edit 도구).

바꾸기 전:
```python
from pathlib import Path

from Core.runtime import failure_diagnosis as fd
```
바꾼 뒤:
```python
from pathlib import Path
from types import SimpleNamespace

from Core.runtime import failure_diagnosis as fd
```

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`의 진단 목록에 기동 진단을 더한다(Edit 도구).

바꾸기 전:
```python
        ("diagnosis/python_exception", fd.diagnose("Main", 1, ["Traceback (most recent call last):",
                                                                "RuntimeError: boom"])),
    ]
    return out
```
바꾼 뒤:
```python
        ("diagnosis/python_exception", fd.diagnose("Main", 1, ["Traceback (most recent call last):",
                                                                "RuntimeError: boom"])),
    ]
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]        # 표본 값 — 프로그램 이름은 사용자 데이터라 검사 밖
    out += [
        ("launch/port_held", fd.port_held(3545, holders)),
        ("launch/port_stuck", fd.port_stuck(3545)),
        ("launch/engine_unavailable", fd.engine_unavailable("x")),
        ("launch/asr_engine_unavailable", fd.asr_engine_unavailable("x")),
        ("launch/model_files_invalid", fd.model_files_invalid("x")),
        ("launch/asr_model_missing", fd.asr_model_missing("x")),
        ("launch/merged_model_needed", fd.merged_model_needed("missing", "x", "y")),
        ("launch/spawn_failed", fd.spawn_failed("LLM", "x")),
    ]
    return out
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_failure_diagnosis.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `6 failed, 103 passed` — 새 테스트 5개와 게이트가 `AttributeError: module 'Core.runtime.failure_diagnosis' has no attribute 'port_held'`(또는 `'merged_model_needed'`)

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/runtime/failure_diagnosis.py`의 import를 바꾼다(Edit 도구).

바꾸기 전:
```python
from Core.runtime.ui_text import ui_text, ui_value
```
바꾼 뒤:
```python
from Core.runtime.ui_text import UiText, ui_join, ui_text, ui_value
```

`OpenMascotAI_Server/Core/runtime/failure_diagnosis.py` 머리 주석의 부르는 곳 줄을 바꾼다(Edit 도구).

바꾸기 전:
```python
# Core/manager/supervisor.py(diagnose — 자식 프로세스가 비정상 종료했을 때).
```
바꾼 뒤:
```python
# Core/manager/supervisor.py(diagnose — 자식 프로세스가 비정상 종료했을 때)·supervisor_launch.py(아래 '기동 진단' — 포트·
# 엔진·모델 파일·기동 거부처럼 감독자가 직접 아는 실패).
```

`OpenMascotAI_Server/Core/runtime/failure_diagnosis.py` 끝에 기동 진단 절을 덧붙인다(Edit 도구).

바꾸기 전:
```python
    error_lines = [line.strip() for line in lines if classify_line(line) == logging.ERROR]
    return _diagnosis(_FALLBACK, error_lines[-3:])
```
바꾼 뒤:
```python
    error_lines = [line.strip() for line in lines if classify_line(line) == logging.ERROR]
    return _diagnosis(_FALLBACK, error_lines[-3:])


# ──────────────────────────────────────────────────────────────
# 기동 진단 — 출력 줄이 아니라 감독자가 직접 아는 실패(포트·엔진·모델 파일·기동 거부·프로세스 실행 실패)
# (Core/manager/supervisor.py·supervisor_launch.py가 부른다). 문구 규칙은 위 표와 같다 — 기술 내용은 detail에만.
# ──────────────────────────────────────────────────────────────
def port_held(port, holders) -> Diagnosis:
    """기동 전 포트 검사 — 남의 프로그램(holders: name·pid를 가진 항목들, process_utils.PortHolder)이 서버 포트를 쥐었다.
    관리 패널은 남의 프로그램을 끄지 않는다(보고서 D1). 이름은 중첩 문구로 실어 '알 수 없는 프로그램'만 웹이 번역한다."""
    names = ui_join(", ", [UiText(h.name) for h in holders])
    owners = ui_join(", ", [ui_text("{0}(PID {1})", UiText(h.name), h.pid) for h in holders])
    return Diagnosis(
        summary=ui_text("다른 프로그램({0})이 서버가 쓰는 통로(포트)를 쓰고 있습니다", names),
        advice=ui_text("그 프로그램을 끈 뒤 서버를 다시 켜세요 — 관리 패널은 다른 프로그램을 강제로 끄지 않습니다"),
        detail=ui_text("포트 {0}를 쓰는 프로그램: {1}", port, owners),
        action=doc_action("troubleshooting"), code="port_held")


def port_stuck(port) -> Diagnosis:
    """기동 전 포트 검사 — 누가 쥐었는지 모른 채 포트를 비우지 못했다(우리 고아를 끝내 못 끈 경우 등). port는 모르면 "?"."""
    return Diagnosis(
        summary=ui_text("서버가 쓰는 통로(포트)를 비우지 못했습니다"),
        advice=ui_text("PC를 다시 시작한 뒤 서버를 다시 켜 보세요"),
        detail=ui_text("포트 {0}를 비우지 못했습니다 — 그 포트를 쓰는 프로그램을 끄거나 PC를 다시 시작하세요",
                       "?" if port is None else port),
        action=doc_action("troubleshooting"), code="port_stuck")


def engine_unavailable(cause) -> Diagnosis:
    """대화 엔진(llama-server) 바이너리·백엔드 준비 실패 — cause는 원인 원문(backend_select 사유·예외 문구)."""
    return Diagnosis(
        summary=ui_text("대화 엔진을 준비하지 못했습니다"),
        advice=ui_text("다운로드 탭에서 대화 엔진을 다시 받으세요. 이미 받았다면 대화 모델 탭 고급 설정의 실행 백엔드를 "
                       "'자동'으로 두세요"),
        detail=ui_text("llama-server 바이너리 준비 실패 — {0}", cause),
        action=tab_action("library"), code="engine_unavailable")


def asr_engine_unavailable(cause) -> Diagnosis:
    """음성 인식용 llama-server 준비 실패(대화가 외부 서비스라 음성 인식이 백엔드를 따로 고를 때) — cause는 원인 원문."""
    return Diagnosis(
        summary=ui_text("음성 인식에 쓰는 엔진을 준비하지 못했습니다"),
        advice=ui_text("다운로드 탭에서 대화 엔진을 받으세요. 음성 인식을 쓰지 않는다면 목소리·듣기 탭에서 끄세요"),
        detail=ui_text("음성인식용 llama-server 준비 실패 — {0}", cause),
        action=tab_action("library"), code="asr_engine_unavailable")


def model_files_invalid(reason) -> Diagnosis:
    """대화 모델 파일 검증 실패(server_args.resolve_model_files — mmproj·LoRA·MTP 파일 없음) — reason은 그 사유 문구."""
    return Diagnosis(
        summary=ui_text("고른 대화 모델에 필요한 파일이 없습니다"),
        advice=ui_text("대화 모델 탭에서 대화 모델과 캐릭터 말투(LoRA)를 다시 고른 뒤 [설정 적용]을 누르세요"),
        detail=ui_text("모델 파일 검증 실패 — {0}", reason),
        action=tab_action("llm"), code="model_files_invalid")


def asr_model_missing(path) -> Diagnosis:
    """음성 인식 모델 파일(GGUF·mmproj)이 없다 — path는 찾던 모델 파일 경로."""
    return Diagnosis(
        summary=ui_text("음성 인식 모델 파일이 없습니다"),
        advice=ui_text("다운로드 탭의 필수 파일에서 음성 인식 모델을 받으세요. 고급 설정에서 정확한 모델을 골랐다면 "
                       "목소리·듣기 탭에서 그 모델을 받으세요"),
        detail=ui_text("음성인식 모델 파일 없음 — {0}", path),
        action=tab_action("library"), code="asr_model_missing")


def merged_model_needed(status: str, lora_name: str, merged_name: str) -> Diagnosis:
    """텐서 병렬 + 캐릭터 말투(LoRA)인데 합친 모델이 없거나(missing) 지금 모델·LoRA와 다르거나(stale) 못 읽을 때(broken) —
    기동 전에 거부한다(supervisor_launch.LlmLaunchRefused, 사용자 결정 2026-10-10: 자동 폴백 없음)."""
    if status == "stale":
        detail = ui_text("텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — 합친 모델이 지금 모델·LoRA({0})와 "
                         "다릅니다", lora_name)
    elif status == "broken":
        detail = ui_text("텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — 합친 모델 파일을 읽을 수 없습니다({0})",
                         merged_name)
    else:
        detail = ui_text("텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — LoRA({0})를 합친 모델이 없습니다",
                         lora_name)
    return Diagnosis(
        summary=ui_text("텐서 병렬로 켜려면 캐릭터 말투(LoRA)를 합친 모델이 있어야 합니다"),
        advice=ui_text("대화 모델 탭에서 [합친 모델 만들기]를 누르거나, 캐릭터 말투를 '없음'으로 두거나, 고급 설정의 "
                       "분할 방식을 '레이어 분할'로 바꾸세요"),
        detail=detail, action=tab_action("llm", "SPLIT_MODE"), code="merged_model_needed")


def spawn_failed(name: str, error) -> Diagnosis:
    """자식 프로세스를 띄우는 것 자체가 실패했다(실행 파일 없음·권한·백신 차단) — name은 Main·LLM·TTS·ASR, error는 예외 원문."""
    return Diagnosis(
        summary=ui_text("서버 프로그램 하나를 실행하지 못했습니다"),
        advice=ui_text("다운로드 탭에서 필수 파일을 다시 받은 뒤 서버를 다시 켜 보세요. 백신 프로그램이 막았을 수도 "
                       "있습니다"),
        detail=ui_text("{0} 프로세스를 띄우지 못했습니다: {1}", name, error),
        action=tab_action("library"), code="spawn_failed")
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +23 −0 → …개`(새 기동 진단 문구 23개. `llama-server 바이너리 준비 실패 — {0}`·`모델 파일 검증 실패 — {0}`·`{0}(PID {1})`는 이미 있거나 한글이 없어 더하지 않는다)

스크래치 폴더에 `fill_3a_t2.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "{0} 프로세스를 띄우지 못했습니다: {1}": "Could not launch the {0} process: {1}",
  "고른 대화 모델에 필요한 파일이 없습니다": "Files the chosen chat model needs are missing",
  "그 프로그램을 끈 뒤 서버를 다시 켜세요 — 관리 패널은 다른 프로그램을 강제로 끄지 않습니다": "Close that program, then start the server again - the control panel does not force other programs to close",
  "다른 프로그램({0})이 서버가 쓰는 통로(포트)를 쓰고 있습니다": "Another program ({0}) is using a channel (port) the server needs",
  "다운로드 탭에서 대화 엔진을 다시 받으세요. 이미 받았다면 대화 모델 탭 고급 설정의 실행 백엔드를 '자동'으로 두세요": "Download the chat engine again in the Downloads tab. If you already have it, set the Backend to 'Auto' in the Chat model tab's advanced settings",
  "다운로드 탭에서 대화 엔진을 받으세요. 음성 인식을 쓰지 않는다면 목소리·듣기 탭에서 끄세요": "Download the chat engine in the Downloads tab. If you don't use speech recognition, turn it off on the Voice & listening tab",
  "다운로드 탭에서 필수 파일을 다시 받은 뒤 서버를 다시 켜 보세요. 백신 프로그램이 막았을 수도 있습니다": "Download the required files again in the Downloads tab, then start the server again. Antivirus software may also have blocked it",
  "다운로드 탭의 필수 파일에서 음성 인식 모델을 받으세요. 고급 설정에서 정확한 모델을 골랐다면 목소리·듣기 탭에서 그 모델을 받으세요": "Download the speech recognition model under Required files in the Downloads tab. If you chose the accurate model in the advanced settings, download it on the Voice & listening tab",
  "대화 모델 탭에서 [합친 모델 만들기]를 누르거나, 캐릭터 말투를 '없음'으로 두거나, 고급 설정의 분할 방식을 '레이어 분할'로 바꾸세요": "Click [Build merged model] on the Chat model tab, set the character style to 'None', or change the split mode to 'Layer split' in the advanced settings",
  "대화 모델 탭에서 대화 모델과 캐릭터 말투(LoRA)를 다시 고른 뒤 [설정 적용]을 누르세요": "Choose the chat model and character style (LoRA) again on the Chat model tab, then click [Apply settings]",
  "대화 엔진을 준비하지 못했습니다": "The chat engine could not be prepared",
  "서버 프로그램 하나를 실행하지 못했습니다": "One of the server programs could not be started",
  "서버가 쓰는 통로(포트)를 비우지 못했습니다": "The server could not free a channel (port) it needs",
  "음성 인식 모델 파일이 없습니다": "The speech recognition model file is missing",
  "음성 인식에 쓰는 엔진을 준비하지 못했습니다": "The engine used for speech recognition could not be prepared",
  "음성인식 모델 파일 없음 — {0}": "Speech recognition model file missing - {0}",
  "음성인식용 llama-server 준비 실패 — {0}": "Failed to prepare llama-server for speech recognition - {0}",
  "텐서 병렬로 켜려면 캐릭터 말투(LoRA)를 합친 모델이 있어야 합니다": "Tensor parallel needs a model merged with the character style (LoRA)",
  "텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — LoRA({0})를 합친 모델이 없습니다": "Tensor parallel cannot use a runtime LoRA (llama.cpp limitation) - there is no model merged with LoRA ({0})",
  "텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — 합친 모델 파일을 읽을 수 없습니다({0})": "Tensor parallel cannot use a runtime LoRA (llama.cpp limitation) - the merged model file cannot be read ({0})",
  "텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — 합친 모델이 지금 모델·LoRA({0})와 다릅니다": "Tensor parallel cannot use a runtime LoRA (llama.cpp limitation) - the merged model does not match the current model and LoRA ({0})",
  "포트 {0}를 비우지 못했습니다 — 그 포트를 쓰는 프로그램을 끄거나 PC를 다시 시작하세요": "Could not free port {0} - close the program using it or restart the PC",
  "포트 {0}를 쓰는 프로그램: {1}": "Programs using port {0}: {1}"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3a_t2.json 경로>`
Expected: `web: 23개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트·게이트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_failure_diagnosis.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `109 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/runtime/failure_diagnosis.py OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(server): 기동 진단 공장 함수 8개(포트·대화 엔진·음성 인식 엔진·모델 파일·합친 모델·실행 실패) — 쉬운 원인·해결 + 기술 안내

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 3: 감독자 상태 스냅샷에 구조화된 진단 싣기

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/supervisor.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_supervisor.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 첫 스냅샷 테스트에 새 칸을 넣는다(Edit 도구).

바꾸기 전:
```python
                        "provider_mode": "local",
                        "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None}}
    asyncio.run(run())
```
바꾼 뒤:
```python
                        "provider_mode": "local",
                        "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None},
                        "diagnosis": None}
    asyncio.run(run())
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 LLM 비정상 종료 테스트를 바꾼다(Edit 도구) — 출력 없이 코드 3으로 끝났으니 원인을 못 찾은 진단이 남는다.

바꾸기 전:
```python
        await asyncio.wait_for(sup._on_finished("llm", 3, attempt=sup._llm_attempt), timeout=20)
        assert sup.snapshot() == {
```
바꾼 뒤:
```python
        await asyncio.wait_for(sup._on_finished("llm", 3, attempt=sup._llm_attempt), timeout=20)
        snap = sup.snapshot()
        assert snap.pop("diagnosis")["code"] == "unknown"     # 출력 없이 코드 3 — 원인을 못 찾은 진단이 남는다
        assert snap == {
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 실행 실패 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert ok is False
        assert not sup.procs["llm"].alive
        assert sup.snapshot() == {
```
바꾼 뒤:
```python
        assert ok is False
        assert not sup.procs["llm"].alive
        snap = sup.snapshot()
        assert snap.pop("diagnosis")["code"] == "spawn_failed"
        assert snap == {
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 [진단] 블록 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert any("[진단] 원인:" in m and "메모리 부족" in m for m in msgs)
        assert any("[진단] 해결:" in m for m in msgs)
        assert any("[진단] 근거:" in m and "failed to allocate" in m for m in msgs)
```
바꾼 뒤:
```python
        assert any("[진단] 원인:" in m and "그래픽카드 메모리" in m for m in msgs)
        assert any("[진단] 해결:" in m for m in msgs)
        assert any("[진단] 자세히:" in m and "Q4_K_M" in m for m in msgs)
        assert any("[진단] 근거:" in m and "failed to allocate" in m for m in msgs)
        assert sup.snapshot()["diagnosis"]["code"] == "out_of_memory"
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 포트 충돌 테스트(이름을 아는 경우)를 바꾼다(Edit 도구) — 이름은 쉬운 원인에, PID·포트는 자세히에.

바꾸기 전:
```python
    sup, records = asyncio.run(run())
    msgs = _messages(records)
    assert any("[진단] 원인:" in m and "foo.exe(PID 4321)" in m and str(sup.port) in m for m in msgs)
    assert any("[진단] 해결:" in m and "강제로 끄지 않" in m for m in msgs)
    assert sup.snapshot()["overall"] == "오류 발생"
```
바꾼 뒤:
```python
    sup, records = asyncio.run(run())
    msgs = _messages(records)
    assert any("[진단] 원인:" in m and "foo.exe" in m and "PID" not in m for m in msgs)
    assert any("[진단] 자세히:" in m and "foo.exe(PID 4321)" in m and str(sup.port) in m for m in msgs)
    assert any("[진단] 해결:" in m and "대신 끄지 않" in m for m in msgs)
    snap = sup.snapshot()
    assert snap["overall"] == "오류 발생" and snap["diagnosis"]["code"] == "port_held"
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 포트 충돌 테스트(이름을 모르는 경우)를 바꾸고, 그 뒤에 새 테스트 둘을 덧붙인다(Edit 도구).

바꾸기 전:
```python
    """누가 쥐었는지 모르면(우리 고아를 끝내 못 끈 경우 등) 예전 일반 [진단]을 그대로 남긴다."""
    _port_stubs(monkeypatch, free=False, can_free=False)
    monkeypatch.setattr("Core.manager.supervisor_launch.port_conflict", lambda port: [])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        with _capture_system_log() as records:
            await asyncio.wait_for(sup._start_locked(), timeout=30)
        return records

    msgs = _messages(asyncio.run(run()))
    assert any("[진단] 원인: 포트 충돌" in m for m in msgs)
```
바꾼 뒤:
```python
    """누가 쥐었는지 모르면(우리 고아를 끝내 못 끈 경우 등) '통로(포트)를 비우지 못했다'는 진단(port_stuck)을 남긴다."""
    _port_stubs(monkeypatch, free=False, can_free=False)
    monkeypatch.setattr("Core.manager.supervisor_launch.port_conflict", lambda port: [])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        with _capture_system_log() as records:
            await asyncio.wait_for(sup._start_locked(), timeout=30)
        return sup, records

    sup, records = asyncio.run(run())
    msgs = _messages(records)
    assert any("[진단] 원인:" in m and "비우지 못했습니다" in m for m in msgs)
    assert any("[진단] 자세히:" in m and str(sup.port) in m for m in msgs)
    assert sup.snapshot()["diagnosis"]["code"] == "port_stuck"


def test_diagnosis_rides_on_the_status_snapshot_and_clears_on_user_stop(monkeypatch):
    """진단은 상태 스냅샷(status 이벤트·/api/state.status)의 diagnosis로 나간다 — 웹 홈 '문제' 카드가 로그 줄 대신 이것을
    그린다(스펙 2026-10-13 control-panel-ui §6-1). 사용자가 [중지]하면 오류 표시와 함께 지운다."""
    async def run():
        _no_port_cleanup(monkeypatch)
        bus = _bus_with_loop()
        q = bus.subscribe()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        mp.pipeline.recent.extend(["ggml_vulkan: failed to allocate device memory"])
        sup._log_failure_diagnosis("LLM", mp, 1)
        diag = sup.snapshot()["diagnosis"]
        assert diag["code"] == "out_of_memory"
        assert diag["action"] == {"kind": "tab", "target": "llm", "key": ""}
        assert diag["summary_i18n"]["tpl"] == diag["summary"] and "Q4_K_M" in diag["detail"]
        assert diag["evidence"] == ["ggml_vulkan: failed to allocate device memory"]
        while True:                                    # 진단을 실은 status 이벤트가 나간다
            ev = await asyncio.wait_for(q.get(), timeout=1)
            if ev["type"] == "status":
                break
        assert ev["payload"]["diagnosis"]["code"] == "out_of_memory"
        await asyncio.wait_for(sup.stop(), timeout=30)
        assert sup.snapshot()["diagnosis"] is None
    asyncio.run(run())


def test_new_start_clears_the_previous_diagnosis(monkeypatch):
    """[시작]을 다시 누르면 지난 진단부터 지운다 — 이번 기동이 새 진단을 남기지 않으면 문제 카드가 사라진다."""
    from Core.runtime import failure_diagnosis as fd

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._report_diagnosis(fd.port_stuck(3545))
        assert sup.snapshot()["diagnosis"]["code"] == "port_stuck"
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_prepare_environment", lambda: {})

        async def no_llm(env, env_llm):
            return False
        monkeypatch.setattr(sup, "_start_llm", no_llm)
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        return sup

    assert asyncio.run(run()).snapshot()["diagnosis"] is None
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_supervisor.py -q -p no:cacheprovider`
Expected: FAIL — `9 failed, 77 passed` — 바꾼·새 테스트 9개(매개변수 포함)가 `KeyError: 'diagnosis'`·`AttributeError: 'Supervisor' object has no attribute '_report_diagnosis'`·옛 [진단] 문구 단언으로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/supervisor.py` 머리 주석의 넷째 줄을 바꾼다(Edit 도구).

바꾸기 전:
```python
# 상태 문자열·[진단] 문구·기동 인자 구성은 기존과 동일하게 유지한다.
```
바꾼 뒤:
```python
# 상태 문자열·기동 인자 구성은 기존과 동일하게 유지한다. 진단(Core/runtime/failure_diagnosis.Diagnosis)은 _report_diagnosis
# 하나로 [진단] 원인·해결·자세히·근거 줄을 남기고 상태 스냅샷의 diagnosis에 싣는다(스펙 2026-10-13 control-panel-ui §6-1 —
# 웹 홈 '문제' 카드). 새 기동과 사용자 정지가 지운다.
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 import를 바꾼다(Edit 도구) — 포트 충돌 문구는 failure_diagnosis가 만들므로 `describe_holders`는 더 쓰지 않는다.

바꾸기 전:
```python
from Core.runtime.failure_diagnosis import diagnose
from Core.manager.managed_process import ManagedProcess
from Core.manager.supervisor_health import SupervisorHealthMixin
from Core.manager.supervisor_launch import TTS_KEY_ENV, SupervisorLaunchMixin
from Core.runtime.process_utils import describe_holders, force_free_port
```
바꾼 뒤:
```python
from Core.runtime import failure_diagnosis as fd
from Core.runtime.failure_diagnosis import diagnose
from Core.manager.managed_process import ManagedProcess
from Core.manager.supervisor_health import SupervisorHealthMixin
from Core.manager.supervisor_launch import TTS_KEY_ENV, SupervisorLaunchMixin
from Core.runtime.process_utils import force_free_port
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 `__init__`에 진단 칸을 더한다(Edit 도구).

바꾸기 전:
```python
        # 기동 전 포트 검사가 남긴 충돌 — (포트, 그 포트를 쥔 남의 프로세스 목록) 또는 None. [진단]에 이름을 싣는다(D1).
        self._port_conflict: tuple | None = None
```
바꾼 뒤:
```python
        # 기동 전 포트 검사가 남긴 충돌 — (포트, 그 포트를 쥔 남의 프로세스 목록) 또는 None. [진단]에 이름을 싣는다(D1).
        self._port_conflict: tuple | None = None
        # 마지막 진단(failure_diagnosis.Diagnosis) — 상태 스냅샷의 diagnosis(웹 홈 '문제' 카드, 스펙 2026-10-13
        # control-panel-ui §6-1). _report_diagnosis가 채우고, 새 기동(_start_locked)과 사용자 정지(_stop_locked)가 지운다.
        self._diagnosis = None
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 `snapshot()`을 바꾼다(Edit 도구).

바꾸기 전:
```python
    def snapshot(self) -> dict:
        """status 이벤트 payload — overall·서비스별 램프·error_hint·running(메인 생존)·provider_mode·llm_backend."""
        return {"overall": self._overall, **self._service,
                "error_hint": self._error_hint, "running": self.procs["main"].alive,
                "provider_mode": server_config.LLM.PROVIDER_MODE,
                "llm_backend": self._llm_backend_payload()}
```
바꾼 뒤:
```python
    def snapshot(self) -> dict:
        """status 이벤트 payload — overall·서비스별 램프·error_hint·running(메인 생존)·provider_mode·llm_backend·
        diagnosis(마지막 진단의 구조 Diagnosis.to_payload — 없으면 None, 웹 홈 '문제' 카드가 그린다)."""
        return {"overall": self._overall, **self._service,
                "error_hint": self._error_hint, "running": self.procs["main"].alive,
                "provider_mode": server_config.LLM.PROVIDER_MODE,
                "llm_backend": self._llm_backend_payload(),
                "diagnosis": self._diagnosis.to_payload() if self._diagnosis is not None else None}
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 `_start_locked`에서 지난 진단도 지운다(Edit 도구).

바꾸기 전:
```python
        # 재기동이므로 지난 오류 흔적을 먼저 해제한다.
        self._intentional_stop = False
        self._error_hint = False
```
바꾼 뒤:
```python
        # 재기동이므로 지난 오류 흔적(오류 표시·진단)을 먼저 해제한다.
        self._intentional_stop = False
        self._error_hint = False
        self._diagnosis = None
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 `_spawn` 실패 처리에 진단을 더한다(Edit 도구).

바꾸기 전:
```python
        except Exception as e:
            logger.error(f"{prefix} 프로세스 오류 발생: {e}")
            self._mark_error_hint()
```
바꾼 뒤:
```python
        except Exception as e:
            logger.error(f"{prefix} 프로세스 오류 발생: {e}")
            self._report_diagnosis(fd.spawn_failed(mp.name, f"{type(e).__name__}: {e}"))
            self._mark_error_hint()
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 포트 충돌 진단을 공장 함수로 바꾼다(Edit 도구).

바꾸기 전:
```python
        관리 패널은 남의 프로그램을 강제로 끄지 않는다 — 해결은 사용자가 그 프로그램을 끄는 것이다. 누가 쥐었는지 모르면
        (우리 고아를 끝내 못 끈 경우 등) 예전 일반 문구를 남긴다.
        """
        port, holders = self._port_conflict or (None, [])
        if port is not None and holders:
            logger.error(f"[진단] 원인: 포트 충돌 — 포트 {port}를 다른 프로그램이 쓰고 있습니다: {describe_holders(holders)}")
            logger.error("[진단] 해결: 그 프로그램을 종료한 뒤 다시 시작하세요 (관리 패널은 다른 프로그램을 강제로 끄지 않습니다)")
            return
        logger.error("[진단] 원인: 포트 충돌 — 다른 프로그램이 서버 포트를 계속 점유하고 있습니다")
        logger.error("[진단] 해결: 해당 포트를 쓰는 프로그램을 종료하거나 PC를 재부팅한 뒤 다시 시작하세요")
```
바꾼 뒤:
```python
        관리 패널은 남의 프로그램을 강제로 끄지 않는다 — 해결은 사용자가 그 프로그램을 끄는 것이다. 누가 쥐었는지 모르면
        (우리 고아를 끝내 못 끈 경우 등) '포트를 비우지 못했다'는 진단(port_stuck)을 남긴다.
        """
        port, holders = self._port_conflict or (None, [])
        if port is not None and holders:
            self._report_diagnosis(fd.port_held(port, holders))
            return
        self._report_diagnosis(fd.port_stuck(port))
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 비정상 종료 진단을 `_report_diagnosis`로 모은다(Edit 도구).

바꾸기 전:
```python
    def _log_failure_diagnosis(self, name: str, mp: ManagedProcess, exit_code: int):
        """비정상 종료 원인을 진단해 [진단] 블록으로 남긴다. 실패해도 조용히 넘어간다."""
        try:
            # recent 스냅샷은 동기 컨텍스트에서 뜬다 (to_thread 안 순회 금지 계약)
            d = diagnose(name, exit_code, list(mp.pipeline.recent))
            logger.error(f"[진단] 원인: {d.summary}")
            logger.error(f"[진단] 해결: {d.advice}")
            for ev in d.evidence:
                logger.error(f"[진단] 근거: {ev}")
        except Exception:
            logger.exception("[진단] 원인 분석 실패")
```
바꾼 뒤:
```python
    def _log_failure_diagnosis(self, name: str, mp: ManagedProcess, exit_code: int):
        """비정상 종료 원인을 진단해 남긴다(_report_diagnosis). 실패해도 조용히 넘어간다."""
        try:
            # recent 스냅샷은 동기 컨텍스트에서 뜬다 (to_thread 안 순회 금지 계약)
            self._report_diagnosis(diagnose(name, exit_code, list(mp.pipeline.recent)))
        except Exception:
            logger.exception("[진단] 원인 분석 실패")

    def _report_diagnosis(self, d) -> None:
        """진단 하나를 [진단] 줄(원인·해결·자세히·근거)로 남기고 상태 스냅샷의 diagnosis로 발행한다(스펙 2026-10-13
        control-panel-ui §6-1). 원인·해결은 쉬운 말, 자세히는 기술 안내(명령·포트·파일 이름)다. 기동 실패(supervisor_launch
        믹스인)도 이 길로 남긴다. 다음 기동·사용자 정지가 지운다."""
        logger.error(f"[진단] 원인: {d.summary}")
        logger.error(f"[진단] 해결: {d.advice}")
        if d.detail:
            logger.error(f"[진단] 자세히: {d.detail}")
        for ev in d.evidence:
            logger.error(f"[진단] 근거: {ev}")
        self._diagnosis = d
        self._publish()
```

`OpenMascotAI_Server/Core/manager/supervisor.py`의 `_stop_locked`에서 사용자 정지 때 진단도 지운다(Edit 도구).

바꾸기 전:
```python
        if reset_status:
            self._error_hint = False
            for k in self._service:
```
바꾼 뒤:
```python
        if reset_status:
            self._error_hint = False
            self._diagnosis = None
            for k in self._service:
```

- [ ] **Step 4: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_supervisor.py tests/manager/test_supervisor_api_mode.py -q -p no:cacheprovider`
Expected: PASS — `101 passed`(`test_supervisor.py` 86 + `test_supervisor_api_mode.py` 15). 옛 [진단] 문구를 보는 기동 실패 테스트(Task 4가 고친다)는 `supervisor_launch.py`가 아직 그대로라 이 단계에서도 통과한다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/supervisor.py OpenMascotAI_Server/tests/manager/test_supervisor.py
git commit -m "feat(manager): 감독자 상태 스냅샷에 구조화된 진단(diagnosis) — [진단] 원인·해결·자세히·근거 줄, 새 기동·사용자 정지 때 지움, 포트 충돌·실행 실패 진단

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 4: 기동 실패 다섯 곳과 기동 거부를 같은 진단 길로

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/supervisor_launch.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_supervisor.py`
- Modify: `OpenMascotAI_Server/tests/manager/test_supervisor_launch_ctx.py`
- Modify: `OpenMascotAI_Server/tests/server/test_asr_launch.py`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (번역 도구가 고친다)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 바이너리 준비 실패 테스트를 바꾼다(Edit 도구) — 기술 사유는 자세히 줄로 옮겨 간다.

바꾸기 전:
```python
        assert any("[진단] 원인: llama-server 바이너리 준비 실패" in m for m in msgs)
        assert any("[진단] 해결:" in m and "다시 다운로드" in m for m in msgs)
        snap = sup.snapshot()
        assert snap["overall"] == "오류 발생"
        assert snap["llm"] == "error" and snap["error_hint"] is True
```
바꾼 뒤:
```python
        assert any("[진단] 자세히: llama-server 바이너리 준비 실패" in m for m in msgs)
        assert any("[진단] 해결:" in m and "다운로드 탭" in m for m in msgs)
        snap = sup.snapshot()
        assert snap["overall"] == "오류 발생"
        assert snap["llm"] == "error" and snap["error_hint"] is True
        assert snap["diagnosis"]["code"] == "engine_unavailable"
        assert snap["diagnosis"]["action"] == {"kind": "tab", "target": "library", "key": ""}
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 CUDA 강제·혼합 GPU 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
        assert any("[진단] 원인: llama-server 바이너리 준비 실패 — CUDA는 NVIDIA GPU만" in m for m in msgs)
```
바꾼 뒤:
```python
        assert any("[진단] 자세히: llama-server 바이너리 준비 실패 — CUDA는 NVIDIA GPU만" in m for m in msgs)
        assert sup.snapshot()["diagnosis"]["code"] == "engine_unavailable"
```

`OpenMascotAI_Server/tests/manager/test_supervisor.py`의 기동 거부 테스트(파일 맨 끝)를 바꾸고 새 테스트 둘을 덧붙인다(Edit 도구).

바꾸기 전:
```python
    async def run():
        from Core.manager.supervisor_launch import LlmLaunchRefused
        _stub_llm_resolvers(monkeypatch, lora_path="D:/m/l.lora.gguf")
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        def refuse(**kw):
            raise LlmLaunchRefused("원인X — 합친 모델이 없습니다", "해결Y")

        monkeypatch.setattr(sup, "_build_llm_invocation", refuse)
        with _capture_system_log() as records:
            assert await sup._start_llm({}, {}) is False
        msgs = _messages(records)
        assert "❌ LLM 서버 시작 실패" in msgs
        assert "[진단] 원인: 원인X — 합친 모델이 없습니다" in msgs and "[진단] 해결: 해결Y" in msgs
        assert calls == [], "거부되면 llama-server를 띄우지 않는다"
        snap = sup.snapshot()
        assert snap["error_hint"] is True and snap["overall"] == "오류 발생"
    asyncio.run(run())
```
바꾼 뒤:
```python
    async def run():
        from Core.manager.supervisor_launch import LlmLaunchRefused
        from Core.runtime.failure_diagnosis import Diagnosis
        _stub_llm_resolvers(monkeypatch, lora_path="D:/m/l.lora.gguf")
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        calls = _capture_spawn(sup, monkeypatch)

        def refuse(**kw):
            raise LlmLaunchRefused(Diagnosis(summary="원인X", advice="해결Y", detail="자세히Z", code="merged_model_needed"))

        monkeypatch.setattr(sup, "_build_llm_invocation", refuse)
        with _capture_system_log() as records:
            assert await sup._start_llm({}, {}) is False
        msgs = _messages(records)
        assert "❌ LLM 서버 시작 실패" in msgs
        assert "[진단] 원인: 원인X" in msgs and "[진단] 해결: 해결Y" in msgs and "[진단] 자세히: 자세히Z" in msgs
        assert calls == [], "거부되면 llama-server를 띄우지 않는다"
        snap = sup.snapshot()
        assert snap["error_hint"] is True and snap["overall"] == "오류 발생"
        assert snap["diagnosis"]["code"] == "merged_model_needed"
    asyncio.run(run())


def test_model_file_check_failure_reports_a_model_diagnosis(tmp_path, monkeypatch):
    """고른 모델 폴더에 필요한 파일(mmproj 등)이 없으면 대화 모델 탭으로 가는 진단(model_files_invalid) — 사유 원문은 자세히."""
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(tmp_path))
    monkeypatch.setattr(server_config.LLM, "MMPROJ_PATH", "", raising=False)
    monkeypatch.setattr(server_config.LLM, "LORA_PATH", "", raising=False)
    monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", False, raising=False)

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        with _capture_system_log() as records:
            assert sup._resolve_llm_models() is None
        return sup, _messages(records)

    sup, msgs = asyncio.run(run())
    diag = sup.snapshot()["diagnosis"]
    assert diag["code"] == "model_files_invalid"
    assert diag["action"] == {"kind": "tab", "target": "llm", "key": ""}
    assert diag["detail_i18n"]["tpl"] == "모델 파일 검증 실패 — {0}"
    assert any(m.startswith("[진단] 자세히: 모델 파일 검증 실패 — ") for m in msgs)


def test_asr_backend_failure_reports_a_speech_engine_diagnosis(monkeypatch):
    """대화가 외부 서비스라 음성 인식이 백엔드를 따로 고르다 실패하면 — 음성 인식 엔진 진단(예외 원문은 자세히)."""
    def boom(*a, **kw):
        raise FileNotFoundError("no llama")
    monkeypatch.setattr("Core.manager.supervisor_launch.backend_select.decide", boom)
    monkeypatch.setattr("Core.manager.supervisor_launch.gpu_info.get_all_vram_info", lambda: [])

    async def run():
        sup = Supervisor(_bus_with_loop(), workdir=".")
        assert await sup._decide_asr_backend() is None
        return sup

    diag = asyncio.run(run()).snapshot()["diagnosis"]
    assert diag["code"] == "asr_engine_unavailable" and "FileNotFoundError: no llama" in diag["detail"]
```

`OpenMascotAI_Server/tests/manager/test_supervisor_launch_ctx.py`의 기동 거부 테스트를 바꾼다(Edit 도구).

바꾸기 전:
```python
    """합친 모델이 없거나 다르면 기동 전에 LlmLaunchRefused — 원인에 LoRA·합친 모델, 해결에 만들기·(없음)·레이어 세 길."""
    kw = _tensor_lora_setup(monkeypatch)
    monkeypatch.setattr(lora_merge, "merge_state", lambda base, lora, scale: MergeState(status, MERGED))
    with pytest.raises(LlmLaunchRefused) as e:
        SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    assert "LoRA" in e.value.cause and "합친 모델" in e.value.cause
    assert "합친 모델 만들기" in e.value.advice and "(없음)" in e.value.advice and "레이어" in e.value.advice
    if status == "stale":
        assert "다릅니다" in e.value.cause
    if status == "broken":
        assert "읽을 수 없습니다" in e.value.cause
```
바꾼 뒤:
```python
    """합친 모델이 없거나 다르면 기동 전에 LlmLaunchRefused(진단 merged_model_needed) — 기술 안내에 LoRA·합친 모델,
    해결에 만들기·없음·레이어 세 길."""
    kw = _tensor_lora_setup(monkeypatch)
    monkeypatch.setattr(lora_merge, "merge_state", lambda base, lora, scale: MergeState(status, MERGED))
    with pytest.raises(LlmLaunchRefused) as e:
        SupervisorLaunchMixin._build_llm_invocation(SimpleNamespace(), backend_name="cuda", **kw)
    d = e.value.diagnosis
    assert d.code == "merged_model_needed"
    assert "LoRA" in d.detail and "합친 모델" in d.detail
    assert ("합친 모델 만들기" if status == "missing" else "[다시 만들기]") in d.advice and "없음" in d.advice and "레이어" in d.advice
    if status == "stale":
        assert "다릅니다" in d.detail
    if status == "broken":
        assert "읽을 수 없습니다" in d.detail
```

`OpenMascotAI_Server/tests/server/test_asr_launch.py`의 음성 인식 모델 없음 테스트를 바꾼다(Edit 도구) — 진단 줄은 감독자 코어(`_report_diagnosis`)의 로거 `system.server_control`로 남는다(기동 로거 `system.server_control.launch`의 부모라 둘 다 받는다).

바꾸기 전:
```python
        lg = logging.getLogger("system.server_control.launch")
        handler = _Catcher()
        lg.addHandler(handler)
        try:
            assert await sup._start_asr({}) is False
        finally:
            lg.removeHandler(handler)

        assert calls == [], "모델 없음인데 ASR 프로세스가 기동되었습니다"
        assert any("[진단] 원인: 음성인식 모델 파일 없음" in m for m in handler.msgs)
        assert any("[진단] 해결:" in m and "다운로드" in m for m in handler.msgs)
```
바꾼 뒤:
```python
        lg = logging.getLogger("system.server_control")     # 진단 줄은 감독자 코어 로거 — 기동 로거(.launch)의 부모
        handler = _Catcher()
        lg.addHandler(handler)
        try:
            assert await sup._start_asr({}) is False
        finally:
            lg.removeHandler(handler)

        assert calls == [], "모델 없음인데 ASR 프로세스가 기동되었습니다"
        assert any("[진단] 자세히: 음성인식 모델 파일 없음" in m for m in handler.msgs)
        assert any("[진단] 해결:" in m and "다운로드" in m for m in handler.msgs)
        assert sup.snapshot()["diagnosis"]["code"] == "asr_model_missing"
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_supervisor.py tests/manager/test_supervisor_launch_ctx.py tests/server/test_asr_launch.py -q -p no:cacheprovider`
Expected: FAIL — `9 failed, 101 passed` — 바꾼·새 테스트 9개(기동 거부 매개변수 3개 포함)가 옛 [진단] 문구·`diagnosis` 없음(`TypeError: 'NoneType' object is not subscriptable`)·`LlmLaunchRefused.__init__()` 인자 불일치로 실패

- [ ] **Step 3: 구현**

`OpenMascotAI_Server/Core/manager/supervisor_launch.py` 머리 주석의 전제 메서드 줄을 바꾼다(Edit 도구).

바꾸기 전:
```python
# 전제 메서드(Supervisor 코어 제공): _spawn / _mark_error_hint / _set_overall /
#   _set_service / _publish / _error_teardown_locked
```
바꾼 뒤:
```python
# 전제 메서드(Supervisor 코어 제공): _spawn / _mark_error_hint / _set_overall /
#   _set_service / _publish / _error_teardown_locked / _report_diagnosis(진단 — [진단] 줄·상태 스냅샷의 diagnosis)
# 기동 실패의 진단 문구는 Core/runtime/failure_diagnosis.py의 '기동 진단' 공장 함수가 만든다(스펙 2026-10-13 control-panel-ui §6-1).
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 import를 바꾼다(Edit 도구).

바꾸기 전:
```python
from Core.manager.managed_process import init_server_settings
from Core.runtime.ui_text import ui_str, ui_text
```
바꾼 뒤:
```python
from Core.manager.managed_process import init_server_settings
from Core.runtime import failure_diagnosis as fd
from Core.runtime.ui_text import exc_text, ui_str, ui_text
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 기동 거부 예외와 합친 모델 진단을 바꾼다(Edit 도구).

바꾸기 전:
```python
class LlmLaunchRefused(Exception):
    """기동 전에 설정 조합으로 거부 — cause/advice는 [진단] 두 줄(_start_llm이 남긴다). 자동 폴백 없이 오류로 멈춘다(사용자 결정 2026-10-10)."""

    def __init__(self, cause: str, advice: str):
        super().__init__(cause)
        self.cause = cause
        self.advice = advice


def _merge_refusal(state, lora_path: str) -> tuple[str, str]:
    """텐서 병렬 + LoRA인데 합친 모델이 없거나(missing) 다르거나(stale) 못 읽을 때(broken)의 [진단] 원인·해결."""
    lora = os.path.basename(lora_path)
    head = "텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약)"   # loc-ignore — 로그([진단] 원인)
    if state.status == "stale":
        cause = f"{head} — 합친 모델이 지금 모델·LoRA({lora})와 다릅니다"   # loc-ignore — 로그([진단] 원인)
    elif state.status == "broken":
        cause = f"{head} — 합친 모델 파일을 읽을 수 없습니다({os.path.basename(state.path)})"   # loc-ignore — 로그([진단] 원인)
    else:
        cause = f"{head} — LoRA({lora})를 합친 모델이 없습니다"   # loc-ignore — 로그([진단] 원인)
    advice = ("LLM 탭 → 모델 지정의 [합친 모델 만들기]로 만들거나, LoRA를 (없음)으로 두거나, "   # loc-ignore — 로그([진단] 해결)
              "고급 설정의 분할 방식을 레이어로 바꾸세요")   # loc-ignore — 로그([진단] 해결)
    return cause, advice
```
바꾼 뒤:
```python
class LlmLaunchRefused(Exception):
    """기동 전에 설정 조합으로 거부 — diagnosis(failure_diagnosis.Diagnosis)를 _start_llm이 [진단] 줄·상태로 남긴다.
    자동 폴백 없이 오류로 멈춘다(사용자 결정 2026-10-10)."""

    def __init__(self, diagnosis):
        super().__init__(str(diagnosis.summary))
        self.diagnosis = diagnosis


def _merge_refusal(state, lora_path: str):
    """텐서 병렬 + LoRA인데 합친 모델이 없거나(missing) 다르거나(stale) 못 읽을 때(broken)의 진단(merged_model_needed)."""
    return fd.merged_model_needed(state.status, os.path.basename(lora_path), os.path.basename(state.path))
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 음성 인식 백엔드 결정 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
        except Exception as e:
            logger.error(f"[진단] 원인: 음성인식용 llama-server 준비 실패 — {type(e).__name__}: {e}")
            return None
        if decision.error or decision.binary is None:
            logger.error(f"[진단] 원인: {decision.error or 'llama-server 바이너리 없음'}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 받으세요")
            return None
```
바꾼 뒤:
```python
        except Exception as e:
            self._report_diagnosis(fd.asr_engine_unavailable(f"{type(e).__name__}: {e}"))
            return None
        if decision.error or decision.binary is None:
            self._report_diagnosis(fd.asr_engine_unavailable(decision.error or ui_text("llama-server 바이너리 없음")))
            return None
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 기동 거부 처리를 바꾼다(Edit 도구).

바꾸기 전:
```python
                logger.error("❌ LLM 서버 시작 실패")
                logger.error(f"[진단] 원인: {e.cause}")
                logger.error(f"[진단] 해결: {e.advice}")
```
바꾼 뒤:
```python
                logger.error("❌ LLM 서버 시작 실패")
                self._report_diagnosis(e.diagnosis)
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 바이너리 준비 실패를 바꾼다(Edit 도구).

바꾸기 전:
```python
        logger.error("❌ LLM 서버 시작 실패")
        logger.error(f"[진단] 원인: llama-server 바이너리 준비 실패 — {cause}")
        logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 다시 다운로드하거나 "
                     "LLM 탭의 실행 백엔드를 확인하세요")
```
바꾼 뒤:
```python
        logger.error("❌ LLM 서버 시작 실패")
        self._report_diagnosis(fd.engine_unavailable(cause))
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 모델 파일 검증 실패를 바꾼다(Edit 도구) — 스펙 §6-2의 "모델 파일을 다시 지정하세요".

바꾸기 전:
```python
            logger.error("❌ LLM 서버 시작 실패")
            logger.error(f"[진단] 원인: 모델 파일 검증 실패 — {e}")
            logger.error("[진단] 해결: LLM 탭에서 모델 파일을 다시 지정하세요")
```
바꾼 뒤:
```python
            logger.error("❌ LLM 서버 시작 실패")
            self._report_diagnosis(fd.model_files_invalid(exc_text(e)))
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 기동 거부를 던지는 곳을 바꾼다(Edit 도구).

바꾸기 전:
```python
                raise LlmLaunchRefused(*_merge_refusal(state, lora_path))
```
바꾼 뒤:
```python
                raise LlmLaunchRefused(_merge_refusal(state, lora_path))
```

`OpenMascotAI_Server/Core/manager/supervisor_launch.py`의 음성 인식 모델 없음을 바꾼다(Edit 도구) — 스펙 §6-2의 "Asr을 다운로드하세요".

바꾸기 전:
```python
            logger.error("❌ ASR 서버 시작 실패")
            logger.error(f"[진단] 원인: 음성인식 모델 파일 없음 — {model_path}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 Asr을 다운로드하세요"
                         " (1.7B는 음성인식 탭)")
```
바꾼 뒤:
```python
            logger.error("❌ ASR 서버 시작 실패")
            self._report_diagnosis(fd.asr_model_missing(model_path))
```

- [ ] **Step 4: 번역 표 채우기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`
Expected: `web: +1 −0 → …개`(`llama-server 바이너리 없음`)

스크래치 폴더에 `fill_3a_t4.json`을 아래 내용으로 만든다(Write 도구).

```json
{
  "llama-server 바이너리 없음": "No llama-server binary"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <fill_3a_t4.json 경로>`
Expected: `web: 1개 채움`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 5: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_supervisor.py tests/manager/test_supervisor_launch_ctx.py tests/server/test_asr_launch.py tests/manager/test_supervisor_api_mode.py -q -p no:cacheprovider`
Expected: PASS — `125 passed`
Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

남은 옛 진단 문구가 없는지(저장소 루트):
Run: `git grep -n -e "\[진단\] 원인: " -e "\[진단\] 해결: " -- OpenMascotAI_Server/Core`
Expected: `OpenMascotAI_Server/Core/manager/supervisor.py`의 `_report_diagnosis` 두 줄만 나온다

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/supervisor_launch.py OpenMascotAI_Server/tests/manager/test_supervisor.py OpenMascotAI_Server/tests/manager/test_supervisor_launch_ctx.py OpenMascotAI_Server/tests/server/test_asr_launch.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(manager): 기동 실패(대화 엔진·음성 인식 엔진·모델 파일·음성 인식 모델·합친 모델 거부)를 같은 진단 길로 — 옛 화면 이름 안내(모델 파일을 다시 지정·Asr을 다운로드) 정리

Co-Authored-By: {구현 모델 이름} <noreply@anthropic.com>"
```

---

### Task 5: ① 계획 확인

**Files:** (코드 변경 없음)

- [ ] **Step 1: 고친 모듈의 테스트를 한 번에**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_failure_diagnosis.py tests/manager/test_basic_view_copy.py tests/manager/test_supervisor.py tests/manager/test_supervisor_launch_ctx.py tests/manager/test_supervisor_api_mode.py tests/server/test_asr_launch.py tests/manager/test_diag_bundle.py tests/manager/test_redact.py -q -p no:cacheprovider`
Expected: PASS — `317 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — 실패 0(웹 계약 테스트는 이 계획이 건드리지 않았다 — 진단 줄 가리기 테스트가 새 문구로도 통과하는지 본다)

- [ ] **Step 2: 스크립트 게이트**

Run(저장소 루트): `$PY -m pytest scripts/ui scripts/i18n -q -p no:cacheprovider`
Expected: PASS — 실패 0

- [ ] **Step 3: 작업 트리 확인**

Run: `git status --short`
Expected: `?? result.json`(과 커밋하지 않은 계획 문서) 말고는 없다 — 이 계획의 변경은 전부 커밋됐다

---

## 이 계획이 하지 않는 것

- 다른 서버 문구(다운로드·업데이트·컨셉 만들기·데이터·외부 서비스 연결 확인·처음 설정·그래픽카드 메모리 예상)와 새 읽기 전용 정보(이 PC의 네트워크 주소·설정 기본값) — ② 계획 `docs/superpowers/plans/2026-10-13-control-panel-3b-server-copy.md`.
- 웹이 `status.diagnosis`를 그리는 일(홈 '문제' 카드·'▸ 자세히'·바로 가기 버튼 이름) — 웹 3단계. 그때까지 웹의 '최근 진단' 카드는 지금처럼 `[진단] 원인`·`[진단] 해결` 로그 줄을 고정해 보인다(이제 쉬운 말). `[진단] 자세히` 줄은 진단 정보 복사·진단 묶음에만 들어간다.
- 설명서 `docs/manual/{ko,en}/troubleshooting.md`·`getting-started/install-server.md`의 "`[진단] 원인:` 줄에 보이는 것" 표는 옛 원인 문구(`파이썬 패키지 누락`·`포트 충돌`·`llama-server 바이너리 준비 실패` 등)를 쓴다 — 기술 문구는 이제 `[진단] 자세히:` 줄에 있다. 덩어리 3(설명서)에서 고친다.
