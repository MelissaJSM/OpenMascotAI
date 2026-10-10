# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/failure_diagnosis.py
# 서버(Main/LLM/TTS) 출력에서 오류를 사람이 이해할 수 있는 진단으로 바꾼다.
#  - classify_line: 실시간 출력 줄의 오류성 판정 (로그창 색상 강조용)
#  - diagnose: 비정상 종료 시 최근 출력 → 원인/해결/근거 (시그니처 테이블 기반). llama-server(LLM·ASR)에만 거는 규칙
#    (인자 거부 — 나이틀리 llama.cpp가 서버가 넘긴 옵션을 모를 때)은 서버 이름으로 가른다. 파이썬 패키지 누락의 해결 안내도
#    서버 이름으로 가른다 — TTS는 목소리 엔진 꾸러미 목록(Lib/GptSoVits/requirements_onnx.txt), 메인은 서버 목록(requirements.txt).
# Qt 무관 순수 모듈. 어떤 입력에도 예외를 던지지 않는 것이 계약이다.
# 부르는 곳: Core/manager/output_pipeline.py(classify_line — 출력 줄마다)·
# Core/manager/supervisor.py(diagnose — 자식 프로세스가 비정상 종료했을 때).
# EN: Turns child-process (main/LLM/TTS server) output into human-readable diagnoses.
#     classify_line() tags live lines as error/warning for the log view (output_pipeline.py);
#     diagnose() maps recent lines + exit code to cause/advice via a signature table (supervisor.py).
#     Pure module; never raises.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re
from dataclasses import dataclass, field
from typing import List, Optional, Tuple


@dataclass(frozen=True)
class Diagnosis:
    """비정상 종료 진단 결과 — supervisor가 로그창·상태 이벤트에 그대로 싣는다."""
    summary: str                              # 원인 한 줄 요약
    advice: str                               # 해결 안내 한 줄
    evidence: List[str] = field(default_factory=list)  # 근거 원시 줄 (최대 3개)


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
# 패키지 누락 해결 — 모듈 이름으로 pip install 하지 않고 그 프로세스의 꾸러미 목록 전체를 다시 설치하게 한다(모듈 이름과 꾸러미
# 이름이 다른 경우가 많다: pyopenjtalk → pyopenjtalk-plus, PIL → Pillow). TTS 프로세스(GptSoVits)가 쓰는 꾸러미는 공용
# (onnxruntime-webgpu·numpy·fastapi·uvicorn·pydantic)까지 전부 목소리 엔진 목록에 있다. LLM·ASR(llama-server)은 파이썬이 아니다.
# 명령은 사용설명서(서버 설치 '목소리 엔진 꾸러미 설치'·문제 해결 '파이썬 패키지 누락')와 같다 — 서버 폴더 기준 경로.
_TTS_REQUIREMENTS = "Lib/GptSoVits/requirements_onnx.txt"
_MODULE_ADVICE_TTS = (f"서버 폴더에서 python -m pip install -r {_TTS_REQUIREMENTS} 로 목소리 엔진 꾸러미를 설치한 뒤 "
                      "다시 시작하세요")
_MODULE_ADVICE_SERVER = "서버 폴더에서 python -m pip install -r requirements.txt 를 다시 실행한 뒤 다시 시작하세요"
_TRACEBACK_RE = re.compile(r"Traceback \(most recent call last\)")
_EXCEPTION_LINE_RE = re.compile(r"^\s*[\w.]*(?:Error|Exception)\b.*:.*|^\s*[\w.]*(?:Error|Exception)\s*$")

# MTP 규칙 — 무해 피팅 줄(_BENIGN_LINE_RE)은 이 규칙에서만 제외한다
# (무관한 크래시가 MTP 실패로 오진되는 것 방지. 다른 규칙은 같은 줄의
#  진짜 신호(OOM 등)를 계속 잡아야 한다)
_MTP_RULE = (
    _rx(r"(?:fail\w*|error|not\s*compatible).*(?:\bmtp\b|specul\w*|draft[- ]?model|draft vocab)",
        r"\bmtp\b.*(?:not\s*found|unsupported|not\s*supported|missing|mismatch|invalid|fail)",
        r"(?:unsupported|not\s*supported|invalid|missing).*\bmtp\b",
        r"spec(?:ulative)?\b.*(?:unsupported|not\s*supported|incompatib\w*|mismatch|fail\w*)",
        r"draft[- ]?model.*(?:incompatib\w*|mismatch|vocab|must\s*match)"),
    "MTP/speculative decoding 초기화 실패",
    "모델이 MTP를 지원하지 않거나 MTP GGUF가 잘못됐습니다 — LLM 탭에서 MTP 사용을 끄거나 올바른 MTP GGUF를 지정하세요",
)

# llama.cpp 인자 거부(조사 A8 #13) — 받는 날의 나이틀리 빌드가 서버가 넘긴 옵션을 없애거나 바꾸면 llama-server가
# 인자 파싱에서 바로 끝난다. b10903 llama-common.dll 실측 문자열: "error: invalid argument: %s",
# 'error while handling argument "%s": %s', "expected value for argument". llama-server(LLM·ASR)에만 건다 —
# 파이썬 프로세스의 "[Errno 22] Invalid argument"·argparse "unrecognized arguments"는 다른 뜻이다(_LLAMA_SERVERS).
# 패턴은 인자 파서 출력 모양으로 좁힌다: 같은 llama-server의 GPU 실행 오류 "CUDA error: invalid argument"(ggml-cuda.dll
# "CUDA error: %s" + cudaGetErrorString(cudaErrorInvalidValue), HIP 빌드는 "ROCm error: …")는 옵션 문제가 아니다 —
# 인자 거부는 콜론 뒤에 넘긴 인자가 온다. "unknown argument"·"unrecognized option"도 뒤에 옵션(-·--)이 올 때만
# (채팅 템플릿의 "Unknown argument 'foo'"·환경 변수 경고 등은 아니다).
_LLAMA_ARG_RULE = (
    _rx(r"\berror:\s*invalid argument:\s*\S", r"error while handling argument", r"expected value for argument",
        r"unknown argument:?\s*\W?-{1,2}\w", r"unrecognized (?:option|argument)s?:?\s*\W?-{1,2}\w"),
    "llama.cpp 빌드가 서버가 넘긴 옵션을 모릅니다",
    "라이브러리 탭에서 llama.cpp를 다시 받거나 서버를 업데이트하세요",
)
_LLAMA_SERVERS = frozenset({"LLM", "ASR"})

# (패턴들, 원인 요약, 해결 안내) — 시그니처 규칙들
# (MySQL 접속 실패 규칙은 SQLite 전환(2026-08-06)으로 소멸 — 서버가 더 이상
#  MySQL에 접속하지 않아 해당 오류가 나올 수 없다)
_RULES = (
    # Windows 예약 포트(WinError 10013 — Hyper-V·WSL·Docker가 잡아 둔 포트 범위). 반드시 아래 포트 충돌 규칙보다 먼저:
    # uvicorn은 "[Errno 10013] error while attempting to bind ..."처럼 두 규칙에 모두 걸리는 한 줄을 남기는데, 이 경우
    # 끌 "다른 프로그램"이 없다. 한국어 Windows의 10013 문구도 함께 본다(FormatMessage 실측).
    (_rx(r"\[winerror 10013\]", r"\[errno 10013\]", r"access a socket in a way forbidden by its access permissions",
         r"액세스 권한에 의해 숨겨진 소켓"),
     "포트 예약 충돌 (Windows가 이 포트를 예약해 두었습니다)",
     "netsh interface ipv4 show excludedportrange protocol=tcp 로 예약 범위를 확인하세요 — "
     "서버 포트(3545/3546/3982/4595/3983)가 그 안에 있으면 PC를 다시 시작한 뒤 다시 시도하세요"),
    # llama-server는 바인드 실패를 errno 없이 "couldn't bind HTTP server socket"으로만 남긴다(b10903 실측 문자열) —
    # 예약 포트인지 알 수 없어 안내에 netsh 확인을 함께 둔다.
    (_rx(r"address already in use", r"error while attempting to bind", r"bind on address",
         r"\[winerror 10048\]", r"errno 10048", r"couldn't bind http server socket"),
     "포트 충돌 (다른 프로그램이 포트를 점유 중)",
     "포트(3545/3546/3982/4595/3983)를 쓰는 다른 프로그램을 종료한 뒤 다시 시작하세요 — 쓰는 프로그램이 없으면 "
     "netsh interface ipv4 show excludedportrange protocol=tcp 로 Windows 예약 포트인지 확인하세요"),
    (_rx(r"out of memory", r"failed to allocate", r"erroroutofdevicememory", r"memoryerror"),
     "GPU/메모리 부족",
     "GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화(Q4_K_M 등) 모델을 사용하세요"),
    # CUDA 백엔드(Task 9) 진단 규칙 — 스펙 2026-09-07 §5-4.
    # 반드시 위 GPU/메모리 부족 규칙 뒤에 둔다: "CUDA out of memory" 같은 줄은
    # CUDA DLL/드라이버 규칙이 아니라 메모리 부족 규칙으로 먼저 잡혀야 한다.
    (_rx(r"cudart64_\d+\.dll", r"cublas(?:lt)?64_\d+\.dll", r"failed to load.*ggml-cuda"),
     "CUDA 런타임 DLL 누락",
     "CUDA 런타임 DLL을 찾지 못했습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 다시 받으세요"),
    (_rx(r"cuda driver version is insufficient", r"cudaErrorInsufficientDriver",
         r"unsupported display driver"),
     "NVIDIA 드라이버가 CUDA 빌드보다 오래됨",
     "드라이버를 업데이트하거나 LLM 탭에서 실행 백엔드를 Vulkan으로 바꾸세요"),
    (_rx(r"no cuda-capable device is detected", r"cudaErrorNoDevice"),
     "CUDA에서 사용할 GPU를 찾지 못함",
     "LLM 탭의 GPU 선택이 NVIDIA인지, 드라이버가 정상인지 확인하거나 실행 백엔드를 Vulkan으로 바꾸세요"),
    # 옛 row 분할의 split buffer — 서버는 2026-10-10부터 row를 넘기지 않지만(tensor로 대체) 옛 서버·수동 인자 대비로 남긴다.
    (_rx(r"does not support split buffers"),
     "현재 백엔드는 이 분할 방식(split buffer)을 지원하지 않음",
     "LLM 탭에서 분할 방식을 레이어로 바꾸세요"),
    # 텐서 병렬(메타 백엔드) 단정 — 실사례(2026-10-10 윈도우 서버 RTX 3090×2): 런타임 LoRA(--lora-scaled)와 함께 쓰면
    # "ggml-backend-meta.cpp:537: GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN) failed" 한 줄만 남기고 abort(0xC0000409).
    # 서버는 LoRA를 합친 모델(lora_merge)로 피하므로, 그래도 여기 오면 모델·옵션 조합이 메타 백엔드 밖이다. 아래 일반 단정 규칙보다 먼저.
    (_rx(r"ggml-backend-meta\.cpp.*GGML_ASSERT", r"GGML_BACKEND_SPLIT_AXIS"),
     "텐서 병렬이 이 조합을 처리하지 못함 (llama.cpp 메타 백엔드 단정 실패)",
     "LLM 탭에서 분할 방식을 레이어로 바꾸거나, LoRA를 쓴다면 합친 모델을 만들어 쓰거나 LoRA를 (없음)으로 두세요"),
    # llama.cpp 내부 단정(GGML_ASSERT) — 레벨 접두사가 없는 한 줄이라 classify_line도 따로 잡는다(_LINE_ERROR_PATTERNS).
    (_rx(r"GGML_ASSERT\(.*\) failed"),
     "llama.cpp 내부 단정 실패 (GGML_ASSERT)",
     "근거의 파일·조건을 확인하고 LLM 탭의 분할 방식·캐시 양자화·MTP·LoRA를 기본값으로 되돌려 보세요"),
    # CUDA 실행 오류(ggml-cuda "CUDA error: %s") — 메모리 부족("CUDA error: out of memory")은 위 규칙이 먼저 잡는다.
    (_rx(r"\bCUDA error:"),
     "CUDA 실행 오류",
     "GPU 메모리·드라이버 상태를 확인하고, 계속되면 LLM 탭에서 분할 방식을 레이어로 바꾸거나 실행 백엔드를 Vulkan으로 바꿔 보세요"),
    (_rx(r"failed to load model", r"gguf_init_from_file", r"invalid magic",
         r"failed to open gguf"),
     "LLM 모델 로드 실패",
     "LLM 탭의 모델 경로를 확인하고, 파일이 손상됐다면 다시 다운로드하세요"),
    (_rx(r"vk::.*error", r"vulkan.*(failed|error|no device)", r"errorinitializationfailed"),
     "Vulkan GPU 초기화 실패",
     "그래픽 드라이버를 최신으로 업데이트하고 GPU 인덱스 설정을 확인하세요"),
    (_rx(r"filenotfounderror", r"no such file or directory", r"cannot find the file",
         r"지정된 파일을 찾을 수 없습니다"),
     "필요한 파일 누락",
     "근거의 경로를 확인하세요. 필수 파일이면 라이브러리 탭 → 필수 파일에서 다시 다운로드하세요"),
    (_rx(r"permissionerror", r"access is denied", r"액세스가 거부"),
     "파일 접근 권한 문제",
     "해당 파일을 쓰는 다른 프로그램(백신 포함)을 확인하거나 관리자 권한으로 실행해 보세요"),
    _MTP_RULE,
)

# Windows NTSTATUS 종료 코드 해석 (부호 정규화 후 비교)
_EXIT_CODES = {
    0xC0000135: ("필요한 DLL 누락",
                 "VC++ 재배포 패키지를 설치하거나 필수 파일을 다시 다운로드하세요"
                 " (CUDA 백엔드면 라이브러리 탭에서 llama.cpp (CUDA) 재다운로드)"),
    0xC0000005: ("메모리 접근 위반 (프로그램 크래시)",
                 "그래픽 드라이버와 모델 파일 상태를 확인하세요"),
    0xC000013A: ("외부에서 강제 종료됨",
                 "작업 관리자나 백신이 프로세스를 종료했는지 확인하세요"),
    # Windows의 abort()/__fastfail — llama.cpp의 GGML_ASSERT·GGML_ABORT·CUDA 오류가 전부 이 코드로 끝난다
    # (실사례 2026-10-10: 텐서 병렬 + LoRA 단정). 원인 줄은 LLM 로그에만 남으므로 그쪽을 보라고 안내한다.
    0xC0000409: ("프로그램 내부 오류로 강제 종료 (abort — 단정 실패·CUDA 오류)",
                 "LLM 로그에서 GGML_ASSERT·CUDA error 줄을 확인하세요. 텐서 병렬이면 분할 방식을 레이어로 바꿔 보세요"),
}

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
        return Diagnosis(
            summary="원인을 자동 특정하지 못했습니다",
            advice="위쪽 원시 로그의 마지막 오류 부분을 확인하세요",
        )


# ──────────────────────────────────────────────────────────────
# 내부 구현
# ──────────────────────────────────────────────────────────────
def _diagnose(server_name: str, exit_code: int, lines: List[str]) -> Diagnosis:
    """diagnose()의 본체 — 우선순위대로 원인을 찾는다(예외는 diagnose가 폴백으로 감싼다).

    순서: ① ModuleNotFoundError(모듈명 추출) → ② 시그니처 규칙(llama-server면 인자 거부 규칙을 맨 앞에 둔 _RULES,
    규칙 순·최근 줄 우선) → ③ 일반 traceback의 마지막 예외 줄 → ④ Windows NTSTATUS 종료 코드 → ⑤ 폴백(오류성 줄 3개).
    server_name은 요약에 쓰지 않는다 — llama-server 전용 규칙(_LLAMA_ARG_RULE)을 걸지 말지와 패키지 누락의 해결 안내(TTS면
    목소리 엔진 꾸러미 목록)만 가른다.
    """
    # 패키지 누락 — 모듈명 추출이 필요해 별도 처리. 해결은 그 프로세스의 꾸러미 목록 전체(_MODULE_ADVICE_*)
    for line in reversed(lines):
        m = _MODULE_RE.search(line)
        if m:
            module = m.group(1)
            return Diagnosis(
                summary=f"파이썬 패키지 누락: {module}",
                advice=_MODULE_ADVICE_TTS if server_name == "TTS" else _MODULE_ADVICE_SERVER,
                evidence=[line.strip()],
            )

    # 시그니처 규칙 매칭 (최근 줄 우선) — 인자 거부는 llama-server만(파싱에서 바로 끝나 다른 신호가 없다)
    rules = ((_LLAMA_ARG_RULE,) if server_name in _LLAMA_SERVERS else ()) + _RULES
    for patterns, summary, advice in rules:
        for line in reversed(lines):
            if (patterns is _MTP_RULE[0]
                    and any(b.search(line) for b in _BENIGN_LINE_RE)):
                continue
            if any(p.search(line) for p in patterns):
                return Diagnosis(summary=summary, advice=advice, evidence=[line.strip()])

    # 일반 traceback — 마지막 예외 줄을 요약으로
    if any(_TRACEBACK_RE.search(line) for line in lines):
        exc_line = next(
            (line.strip() for line in reversed(lines) if _EXCEPTION_LINE_RE.match(line)),
            "",
        )
        if exc_line:
            return Diagnosis(
                summary=f"파이썬 예외 발생: {exc_line}",
                advice="근거의 예외 메시지를 확인하세요 (traceback 마지막 줄이 실제 원인입니다)",
                evidence=[exc_line],
            )

    # 종료 코드 해석
    code32 = exit_code & 0xFFFFFFFF if isinstance(exit_code, int) else 0
    if code32 in _EXIT_CODES:
        summary, advice = _EXIT_CODES[code32]
        return Diagnosis(summary=f"{summary} (exit code=0x{code32:08X})", advice=advice)

    # 폴백 — 마지막 오류성 줄 최대 3개를 근거로
    error_lines = [line.strip() for line in lines if classify_line(line) == logging.ERROR]
    return Diagnosis(
        summary="원인을 자동 특정하지 못했습니다",
        advice="위쪽 원시 로그의 마지막 오류 부분을 확인하세요",
        evidence=error_lines[-3:],
    )
