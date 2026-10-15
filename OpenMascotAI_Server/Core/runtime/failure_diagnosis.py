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
# 대화 모델 탭의 고급 칸(실행 백엔드·'사용' 체크·분할 방식·빠른 생성 등)을 가리키는 문구는 가는 길과 카드 이름으로 말한다 —
# "'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 …"(카드 제목 '성능·메모리'·'그래픽카드 세부'·'샘플링'은
# Ui/web/js/tabs/llm.js — 예전 '고급 설정' 접기 상자는 없어졌다). 칸 이름은 그 탭의 이름표를 쓰되 기본 화면 금지어는 빼고("다중
# GPU 분할 방식" → 분할 방식, "빠른 생성 (MTP)" → 빠른 생성) 바로 가기(action의 key)는 그 칸을 가리킨다.
# Qt 무관 순수 모듈. classify_line·diagnose는 어떤 입력에도 예외를 던지지 않는 것이 계약이다 — 아래 '기동 진단' 공장
# 함수는 감독자가 만든 온전한 입력(포트 번호·holders 목록·사유 문구)을 받는다고 보고 입력을 검사하지 않는다.
# 부르는 곳: Core/manager/output_pipeline.py(classify_line — 출력 줄마다)·
# Core/manager/supervisor.py(diagnose — 자식 프로세스가 비정상 종료했을 때)·supervisor_launch.py(아래 '기동 진단' — 포트·
# 엔진·모델 파일·기동 거부처럼 감독자가 직접 아는 실패).
# EN: Turns child-process (main/LLM/TTS/ASR server) output into human-readable diagnoses. A Diagnosis carries a
#     plain-language summary/advice for the basic view, technical detail and raw evidence for the "Details" fold,
#     a jump target (action) and a stable rule code; to_payload() is the structured form the supervisor publishes.
#     classify_line() tags live lines as error/warning for the log view (output_pipeline.py). Pure module: classify_line()
#     and diagnose() never raise; the launch-diagnosis factories expect well-formed inputs and do not validate them.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re
from dataclasses import dataclass, field
from typing import List, Optional, Tuple

from Core.runtime.process_utils import UNKNOWN_PROCESS_NAME
from Core.runtime.ui_text import UiText, ui_join, ui_text, ui_value

# 바로 가기 대상 탭 — 관리 패널 사이드바의 data-tab id(스펙 2026-10-13 control-panel-ui §2의 탭 구성). Ui/web/index.html의
# data-tab과 같은지 tests/runtime/test_failure_diagnosis.py가 대조한다. 'logs'(기록·진단)는 고급 전용 탭이다(tab_action).
ACTION_TABS = ("monitoring", "character", "memory", "llm", "ttsfilter", "library", "devices", "sql", "update", "about",
               "logs")


def tab_action(target: str, key: str = "") -> dict:
    """탭 바로 가기 {"kind": "tab", "target": 탭 id, "key": 설정 키 또는 ""}.

    key는 고급 칸으로 보낼 때만 채운다(Core/manager/config_service.SETTING_APPLY의 키) — 웹이 '고급 설정 보기'를 켜고 그
    칸으로 옮긴다(공통 설계 §4-4). target이 고급 전용 탭이면(지금은 'logs' 기록·진단 — 사이드바 버튼이
    data-level="advanced"라 '고급 설정 보기'가 꺼져 있으면 숨는다) key가 비어도 웹이 '고급 설정 보기'를 먼저 켠 뒤
    그 탭을 보여 줘야 한다. 버튼 이름은 웹이 탭 이름으로 붙인다."""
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
    """규칙 → 진단(근거 줄을 붙인다). action은 사본이다 — 받은 쪽이 고쳐도 규칙 표에 번지지 않는다."""
    return Diagnosis(summary=rule.summary, advice=rule.advice, evidence=list(evidence), detail=rule.detail,
                     action=dict(rule.action) if rule.action else None, code=rule.code)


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
    ui_text("'고급 설정 보기'를 켜고 대화 모델 탭의 '성능·메모리'에서 빠른 생성을 '아니오'로 바꾸고 [설정 적용]을 누른 뒤 "
            "서버를 다시 켜 보세요"),
    ui_text("MTP/speculative decoding 초기화 실패 — 모델이 MTP를 지원하지 않거나 MTP GGUF가 잘못됐습니다. '고급 설정 보기'를 켜고 "
            "대화 모델 탭 '성능·메모리'에서 빠른 생성(MTP)을 '아니오'로 두거나, 모델 폴더의 MTP GGUF를 그 모델에 맞는 것으로 "
            "바꾸세요"),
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
# 포트 충돌의 쉬운 원인·해결 — 출력 줄 규칙 port_in_use와, 쥔 프로그램의 이름을 하나도 못 읽은 기동 진단 port_held가 함께 쓴다
# (끌 프로그램을 짚지 못하니 모르면 PC를 다시 시작하라는 안내까지 같다).
_PORT_IN_USE_SUMMARY = ui_text("다른 프로그램이 서버가 쓰는 통로(포트)를 쓰고 있습니다")
_PORT_IN_USE_ADVICE = ui_text("그 프로그램을 끈 뒤 서버를 다시 켜 보세요. 어떤 프로그램인지 모르면 PC를 다시 시작하세요")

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
          _PORT_IN_USE_SUMMARY,
          _PORT_IN_USE_ADVICE,
          ui_text("포트(3545/3546/3982/4595/3983)를 쓰는 다른 프로그램을 종료하세요 — 쓰는 프로그램이 없으면 "
                  "netsh interface ipv4 show excludedportrange protocol=tcp 로 Windows 예약 포트인지 확인하세요"),
          doc_action("troubleshooting")),
    _Rule("out_of_memory",
          _rx(r"out of memory", r"failed to allocate", r"erroroutofdevicememory", r"memoryerror"),
          ui_text("그래픽카드 메모리가 모자랍니다"),
          ui_text("더 작은 대화 모델을 고르거나 외부 서비스(API)로 바꾸세요"),
          ui_text("GPU 레이어 수·컨텍스트 길이를 줄이거나 더 작은 양자화(Q4_K_M 등) 모델을 쓰세요 — "
                  "'고급 설정 보기'를 켜고 대화 모델 탭의 '성능·메모리'에서 바꿉니다. PC 메모리(RAM)가 모자랄 때도 같은 진단이 "
                  "나올 수 있습니다"),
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
          ui_text("그래픽카드 드라이버를 최신으로 업데이트한 뒤 서버를 다시 켜 보세요. 당장 업데이트할 수 없으면 "
                  "'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 실행 백엔드를 바꾸고 [설정 적용]을 누른 뒤 서버를 "
                  "다시 켜 보세요"),
          ui_text("드라이버가 CUDA 빌드보다 오래됐습니다 — 드라이버를 업데이트하거나 '고급 설정 보기'를 켜고 대화 모델 탭 "
                  "'그래픽카드 세부'의 실행 백엔드를 Vulkan으로 바꾸세요"),
          tab_action("llm", "BACKEND")),
    _Rule("cuda_no_device",
          _rx(r"no cuda-capable device is detected", r"cudaErrorNoDevice"),
          ui_text("대화 엔진 (NVIDIA 전용)이 쓸 그래픽카드를 찾지 못했습니다"),
          ui_text("'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 '사용'에 체크한 그래픽카드가 NVIDIA인지, "
                  "그래픽카드 드라이버가 정상인지 확인하세요 — 체크를 바꿨다면 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요"),
          ui_text("CUDA에서 쓸 GPU를 찾지 못했습니다 — '고급 설정 보기'를 켜고 대화 모델 탭 '그래픽카드 세부'의 그래픽카드 "
                  "선택(GPU_INDEX)이 NVIDIA를 가리키는지 확인하거나 실행 백엔드를 Vulkan으로 바꾸세요"),
          tab_action("llm", "GPU_INDEX")),
    # 옛 row 분할의 split buffer — 서버는 2026-10-10부터 row를 넘기지 않지만(tensor로 대체) 옛 서버·수동 인자 대비로 남긴다.
    _Rule("split_unsupported",
          _rx(r"does not support split buffers"),
          ui_text("지금 설정으로는 대화 모델을 그래픽카드 여러 장에 이렇게 나눠 싣지 못합니다"),
          ui_text("'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 분할 방식을 '레이어 분할'로 바꾸고 [설정 적용]을 누른 "
                  "뒤 서버를 다시 켜 보세요"),
          ui_text("현재 백엔드는 이 분할 방식(split buffer — 옛 row 분할)을 지원하지 않습니다 — 분할 방식을 레이어로 "
                  "바꾸세요"),
          tab_action("llm", "SPLIT_MODE")),
    # 텐서 병렬(메타 백엔드) 단정 — 실사례(2026-10-10 윈도우 서버 RTX 3090×2): 런타임 LoRA(--lora-scaled)와 함께 쓰면
    # "ggml-backend-meta.cpp:537: GGML_ASSERT(ret.axis != GGML_BACKEND_SPLIT_AXIS_UNKNOWN) failed" 한 줄만 남기고 abort(0xC0000409).
    # 서버는 LoRA를 합친 모델(lora_merge)로 피하므로, 그래도 여기 오면 모델·옵션 조합이 메타 백엔드 밖이다. 아래 일반 단정 규칙보다 먼저.
    _Rule("tensor_parallel_failed",
          _rx(r"ggml-backend-meta\.cpp.*GGML_ASSERT", r"GGML_BACKEND_SPLIT_AXIS"),
          ui_text("그래픽카드 여러 장에 나눠 싣는 방식(텐서 병렬)이 지금 대화 모델과 설정을 처리하지 못했습니다"),
          ui_text("'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 분할 방식을 '레이어 분할'로 바꾸세요. "
                  "캐릭터 말투(LoRA)를 쓴다면 그 카드에서 합친 모델을 만들거나 캐릭터 말투(LoRA)를 '없음'으로 두세요. 그다음 "
                  "[설정 적용]을 누른 뒤 서버를 다시 켜 보세요"),
          ui_text("llama.cpp 메타 백엔드 단정 실패(ggml-backend-meta.cpp GGML_ASSERT) — 텐서 병렬은 런타임 LoRA"
                  "(--lora-scaled)를 처리하지 못합니다. 합친 모델('고급 설정 보기' → 대화 모델 탭 '그래픽카드 세부'의 "
                  "[합친 모델 만들기])을 쓰거나 분할 방식을 레이어로 바꾸세요"),
          tab_action("llm", "SPLIT_MODE")),
    # llama.cpp 내부 단정(GGML_ASSERT) — 레벨 접두사가 없는 한 줄이라 classify_line도 따로 잡는다(_LINE_ERROR_PATTERNS).
    # 해결의 두 카드는 detail이 짚는 값(분할 방식·캐시 양자화·MTP)이 있는 곳이다 — '샘플링' 값은 엔진 단정과 무관하다.
    _Rule("engine_assert",
          _rx(r"GGML_ASSERT\(.*\) failed"),
          ui_text("대화 엔진이 내부 오류로 멈췄습니다"),
          ui_text("대화 모델 탭에서 캐릭터 말투(LoRA)를 '없음'으로 두고, '고급 설정 보기'를 켜고 '성능·메모리'·"
                  "'그래픽카드 세부'에서 바꾼 값을 기본값으로 되돌리고 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요"),
          ui_text("llama.cpp 내부 단정 실패(GGML_ASSERT) — 근거 줄의 파일·조건을 확인하고 분할 방식·캐시 양자화·MTP·LoRA를 "
                  "기본값으로 되돌려 보세요"),
          tab_action("llm", "SPLIT_MODE")),
    # CUDA 실행 오류(ggml-cuda "CUDA error: %s") — 메모리 부족("CUDA error: out of memory")은 위 규칙이 먼저 잡는다.
    _Rule("cuda_error",
          _rx(r"\bCUDA error:"),
          ui_text("대화 엔진 (NVIDIA 전용)이 실행 중 오류로 멈췄습니다"),
          ui_text("그래픽카드 드라이버를 업데이트한 뒤 서버를 다시 켜 보세요. 계속되면 '고급 설정 보기'를 켜고 대화 모델 "
                  "탭의 '그래픽카드 세부'에서 실행 백엔드를 바꾸고 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요"),
          ui_text("CUDA 실행 오류 — 그래픽카드 메모리·드라이버 상태를 확인하고, 계속되면 분할 방식을 레이어로 바꾸거나 "
                  "실행 백엔드를 Vulkan으로 바꿔 보세요"),
          tab_action("llm", "BACKEND")),
    _Rule("model_load_failed",
          _rx(r"failed to load model", r"gguf_init_from_file", r"invalid magic",
              r"failed to open gguf"),
          ui_text("대화 모델 파일을 불러오지 못했습니다"),
          ui_text("대화 모델 탭에서 모델을 다시 고르고 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요. 파일이 망가졌다면 다운로드 "
                  "탭에서 다시 받으세요"),
          ui_text("llama.cpp가 모델 GGUF를 열지 못했습니다 — 모델 경로(LOCATION·LOCATION_MODEL)를 확인하고, 받다 끊긴 "
                  "파일이면 다시 받으세요"),
          tab_action("llm")),
    _Rule("graphics_init_failed",
          _rx(r"vk::.*error", r"vulkan.*(failed|error|no device)", r"errorinitializationfailed"),
          ui_text("대화 엔진이 그래픽카드를 쓸 준비를 하지 못했습니다"),
          ui_text("그래픽카드 드라이버를 최신으로 업데이트한 뒤 서버를 다시 켜 보세요. 계속되면 '고급 설정 보기'를 켜고 "
                  "대화 모델 탭의 '그래픽카드 세부'에서 '사용'에 체크한 그래픽카드를 확인하세요 — 체크를 바꿨다면 [설정 적용]을 "
                  "누른 뒤 서버를 다시 켜 보세요"),
          ui_text("Vulkan GPU 초기화 실패 — 드라이버를 업데이트하고 '고급 설정 보기'를 켜고 대화 모델 탭 '그래픽카드 세부'의 "
                  "그래픽카드 선택(GPU_INDEX)을 확인하세요"),
          tab_action("llm", "GPU_INDEX")),
    _Rule("file_missing",
          _rx(r"filenotfounderror", r"no such file or directory", r"cannot find the file",
              r"지정된 파일을 찾을 수 없습니다"),   # loc-ignore — 한국어 Windows 오류 문구 매칭 패턴
          ui_text("필요한 파일이 없습니다"),
          ui_text("다운로드 탭의 필수 파일 중 빠진 것이 있으면 다시 받으세요. 다 있다면 '자세히'에서 어떤 파일인지 "
                  "확인하세요"),
          ui_text("근거 줄의 경로를 확인하세요 — 필수 파일이면 다운로드 탭 → 필수 파일에서 다시 받고, 대화 모델 파일이면 "
                  "대화 모델 탭에서 다시 고르세요"),
          tab_action("library")),
    _Rule("file_access_denied",
          _rx(r"permissionerror", r"access is denied",
              r"액세스가 거부"),   # loc-ignore — 한국어 Windows 오류 문구 매칭 패턴
          ui_text("파일을 읽거나 쓸 권한이 없습니다"),
          ui_text("'자세히'에 나온 파일을 쓰는 다른 프로그램(백신 포함)을 닫은 뒤 서버를 다시 켜 보세요. 계속되면 관리 패널을 "
                  "관리자 권한으로 실행해 보세요"),
          ui_text("파일 접근 권한 문제(PermissionError·Access is denied) — 근거 줄의 경로를 다른 프로그램이 쥐고 있는지 "
                  "확인하세요")),
    _MTP_RULE,
)

# Windows NTSTATUS 종료 코드 해석 (부호 정규화 후 비교) — 코드 번호는 detail에만 싣는다
_EXIT_CODES = {
    0xC0000135: _Rule(
        "dll_missing", (),
        ui_text("실행에 필요한 파일(DLL)이 없습니다"),
        ui_text("다운로드 탭에서 필수 파일을 다시 받으세요. 그래도 안 되면 Microsoft Visual C++ 재배포 패키지를 "
                "설치하세요"),
        ui_text("필요한 DLL을 찾지 못해 끝났습니다(종료 코드 0xC0000135) — VC++ 재배포 패키지를 설치하거나 필수 파일을 "
                "다시 받으세요(CUDA 백엔드면 llama.cpp (CUDA)를 다시 받으세요)"),
        tab_action("library")),
    0xC0000005: _Rule(
        "crashed", (),
        ui_text("프로그램이 갑자기 멈췄습니다"),
        ui_text("그래픽카드 드라이버를 업데이트하고 대화 모델 파일이 온전한지 확인한 뒤 서버를 다시 켜 보세요"),
        ui_text("메모리 접근 위반으로 끝났습니다(종료 코드 0xC0000005) — 그래픽 드라이버와 모델 파일 상태를 확인하세요")),
    0xC000013A: _Rule(
        "killed", (),
        ui_text("서버가 바깥에서 강제로 꺼졌습니다"),
        ui_text("작업 관리자나 백신 프로그램이 끄지 않았는지 확인한 뒤 서버를 다시 켜 보세요"),
        ui_text("외부에서 강제 종료됐습니다(종료 코드 0xC000013A — Ctrl+C·작업 끝내기)")),
    # Windows의 abort()/__fastfail — llama.cpp의 GGML_ASSERT·GGML_ABORT·CUDA 오류가 전부 이 코드로 끝난다
    # (실사례 2026-10-10: 텐서 병렬 + LoRA 단정). 원인 줄은 대화 모델 기록(LLM 로그)에만 남으므로 그쪽을 보라고 안내한다.
    0xC0000409: _Rule(
        "engine_aborted", (),
        ui_text("대화 엔진이 내부 오류로 강제 종료됐습니다"),
        ui_text("대화 모델 탭에서 캐릭터 말투(LoRA)를 '없음'으로 두세요. 그래픽카드 여러 장을 텐서 병렬로 쓰고 있다면 "
                "'고급 설정 보기'를 켜고 '그래픽카드 세부'에서 분할 방식도 '레이어 분할'로 바꾸세요. 그다음 [설정 적용]을 누른 뒤 "
                "서버를 다시 켜 보세요"),
        ui_text("프로그램 내부 오류로 강제 종료됐습니다(abort: 단정 실패·CUDA 오류, 종료 코드 0xC0000409). "
                "'고급 설정 보기'를 켜고 기록·진단 탭의 대화 모델 기록에서 GGML_ASSERT·CUDA error 줄을 확인하세요. 텐서 병렬이면 "
                "분할 방식을 레이어로 바꿔 보세요"),
        tab_action("llm", "SPLIT_MODE")),
}

# 시그니처·종료 코드로 못 가른 경우 — 파이썬 예외(마지막 예외 줄)와 폴백. 둘 다 앞뒤 기록이 서버 기록에 있다 — 기록·진단은
# 고급 전용 탭이라(tab_action) 그 탭을 가리키는 문구는 가는 길('고급 설정 보기'를 켜고)까지 말한다.
_ASK_FOR_HELP = ui_text("서버를 다시 켜 보세요. 계속되면 [진단 묶음 저장]으로 자료를 모아 문의하세요")
_EXCEPTION_SUMMARY = ui_text("서버 프로그램이 예상하지 못한 오류로 멈췄습니다")
_FALLBACK = _Rule(
    "unknown", (),
    ui_text("원인을 자동으로 찾지 못했습니다"),
    _ASK_FOR_HELP,
    ui_text("'고급 설정 보기'를 켜고 기록·진단 탭의 서버 기록에서 마지막 오류 줄을 확인하세요"),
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
                detail=ui_text("파이썬 예외: {0} — traceback 마지막 줄이 실제 원인입니다. 전체 traceback은 "
                               "'고급 설정 보기'를 켜고 기록·진단 탭의 서버 기록에서 볼 수 있습니다", exc_line),
                code="python_exception")

    # 종료 코드 해석
    code32 = exit_code & 0xFFFFFFFF if isinstance(exit_code, int) else 0
    if code32 in _EXIT_CODES:
        return _diagnosis(_EXIT_CODES[code32], [])

    # 폴백 — 마지막 오류성 줄 최대 3개를 근거로
    error_lines = [line.strip() for line in lines if classify_line(line) == logging.ERROR]
    return _diagnosis(_FALLBACK, error_lines[-3:])


# ──────────────────────────────────────────────────────────────
# 기동 진단 — 출력 줄이 아니라 감독자가 직접 아는 실패(포트·엔진·모델 파일·기동 거부·프로세스 실행 실패)
# (Core/manager/supervisor.py·supervisor_launch.py가 부른다). 문구 규칙은 위 표와 같다 — 기술 내용은 detail에만.
# ──────────────────────────────────────────────────────────────
def _is_known_name(name) -> bool:
    """프로세스 이름을 읽었는가 — PortHolder는 이름을 못 읽으면 자리표시 이름(process_utils.UNKNOWN_PROCESS_NAME)을 싣는다."""
    return bool(str(name or "").strip()) and name != UNKNOWN_PROCESS_NAME


def port_held(port, holders) -> Diagnosis:
    """기동 전 포트 검사 — 남의 프로그램(holders: name·pid를 가진 항목들, process_utils.PortHolder)이 서버 포트를 쥐었다.
    관리 패널은 남의 프로그램을 끄지 않는다(보고서 D1). 이름은 중첩 문구로 실어 '알 수 없는 프로그램'만 웹이 번역한다.
    이름을 하나도 읽지 못했으면(자리표시 이름뿐이면) 원인에서 괄호를 뺀다 — '다른 프로그램(알 수 없는 프로그램)'은 어색하다.
    그때 원인·해결은 출력 줄 규칙 port_in_use와 같은 문장이다 — 끌 프로그램을 짚지 못하니 모르면 PC를 다시 시작하라고 한다.
    holders는 아래에서 여러 번 돌므로 먼저 목록으로 만든다."""
    holders = list(holders)
    owners = ui_join(", ", [ui_text("{0}(PID {1})", UiText(h.name), h.pid) for h in holders])
    if any(_is_known_name(h.name) for h in holders):
        names = ui_join(", ", [UiText(h.name) for h in holders])
        summary = ui_text("다른 프로그램({0})이 서버가 쓰는 통로(포트)를 쓰고 있습니다", names)
        advice = ui_text("그 프로그램을 끈 뒤 서버를 다시 켜세요. 관리 패널은 다른 프로그램을 대신 끄지 않습니다")
    else:
        summary, advice = _PORT_IN_USE_SUMMARY, _PORT_IN_USE_ADVICE
    return Diagnosis(
        summary=summary, advice=advice,
        detail=ui_text("{0}번 포트를 쓰는 프로그램: {1}", port, owners),
        action=doc_action("troubleshooting"), code="port_held")


def port_stuck(port) -> Diagnosis:
    """기동 전 포트 검사 — 누가 쥐었는지 모른 채 포트를 비우지 못했다(우리 고아를 끝내 못 끈 경우 등). port는 모르면 "?"."""
    return Diagnosis(
        summary=ui_text("서버가 쓰는 통로(포트)를 비우지 못했습니다"),
        advice=ui_text("PC를 다시 시작한 뒤 서버를 다시 켜 보세요"),
        detail=ui_text("{0}번 포트를 비우지 못했습니다 — 그 포트를 쓰는 프로그램을 끄거나 PC를 다시 시작하세요",
                       "?" if port is None else port),
        action=doc_action("troubleshooting"), code="port_stuck")


def engine_unavailable(cause) -> Diagnosis:
    """대화 엔진(llama-server) 바이너리·백엔드 준비 실패 — cause는 원인 원문(backend_select 사유·예외 문구)."""
    return Diagnosis(
        summary=ui_text("대화 엔진을 준비하지 못했습니다"),
        advice=ui_text("다운로드 탭에서 대화 엔진을 다시 받으세요. 이미 받았다면 '고급 설정 보기'를 켜고 대화 모델 탭의 "
                       "'그래픽카드 세부'에서 실행 백엔드를 '자동'으로 두고 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요"),
        detail=ui_text("llama-server 바이너리 준비 실패 — {0}", cause),
        action=tab_action("library"), code="engine_unavailable")


def asr_engine_unavailable(cause) -> Diagnosis:
    """음성 인식용 llama-server 준비 실패(대화가 외부 서비스라 음성 인식이 백엔드를 따로 고를 때) — cause는 원인 원문."""
    return Diagnosis(
        summary=ui_text("음성 인식에 쓰는 엔진을 준비하지 못했습니다"),
        advice=ui_text("다운로드 탭에서 대화 엔진을 받으세요(음성 인식도 이 엔진을 씁니다). 음성 인식을 쓰지 않는다면 "
                       "목소리·듣기 탭에서 끄세요"),
        detail=ui_text("음성인식용 llama-server 준비 실패 — {0}", cause),
        action=tab_action("library"), code="asr_engine_unavailable")


def model_files_invalid(reason) -> Diagnosis:
    """대화 모델 파일 검증 실패(server_args.resolve_model_files — mmproj·LoRA·MTP 파일 없음) — reason은 그 사유 문구."""
    return Diagnosis(
        summary=ui_text("고른 대화 모델에 필요한 파일이 없습니다"),
        advice=ui_text("대화 모델 탭에서 대화 모델과 캐릭터 말투(LoRA)를 다시 고르고 [설정 적용]을 누른 뒤 서버를 다시 "
                       "켜세요. 같은 모델이면 '자세히'에서 빠진 파일을 확인하세요"),
        detail=ui_text("모델 파일 검증 실패 — {0}", reason),
        action=tab_action("llm"), code="model_files_invalid")


def asr_model_missing(path) -> Diagnosis:
    """음성 인식 모델 파일(GGUF·mmproj)이 없다 — path는 찾던 모델 파일 경로. 정확한 모델(1.7B)을 고르고 받는 곳은 목소리·듣기 탭의
    고급 카드 '음성 인식 세부'(Ui/web/js/tabs/asr.js — [정확한 모델 받기])라 가는 길('고급 설정 보기'를 켜고)과 그 카드 이름을 말한다
    (듣기 카드의 미설치 경고와 같은 말)."""
    return Diagnosis(
        summary=ui_text("음성 인식 모델 파일이 없습니다"),
        advice=ui_text("다운로드 탭의 필수 파일에서 음성 인식 모델을 받으세요. 정확한 모델을 골랐다면 "
                       "'고급 설정 보기'를 켜고 목소리·듣기 탭의 '음성 인식 세부'에서 그 모델을 받으세요. 음성 인식을 쓰지 않는다면 "
                       "목소리·듣기 탭에서 끄세요"),
        detail=ui_text("음성인식 모델 파일 없음 — {0}", path),
        action=tab_action("library"), code="asr_model_missing")


def merged_model_needed(status: str, lora_name: str, merged_name: str) -> Diagnosis:
    """텐서 병렬 + 캐릭터 말투(LoRA)인데 합친 모델이 없거나(missing) 지금 모델·LoRA와 다르거나(stale) 못 읽을 때(broken) —
    기동 전에 거부한다(supervisor_launch.LlmLaunchRefused, 사용자 결정 2026-10-10: 자동 폴백 없음).
    원인(summary)은 세 경우 모두 같고 쉬운 말이다(텐서 병렬은 '그래픽카드 여러 장이 함께 계산하는 방식' 뒤 괄호 속 이름으로만).
    해결(advice)은 가는 길('고급 설정 보기'를 켜고 — 분할 방식 칸과 합친 모델 줄은 대화 모델 탭 고급 카드 '그래픽카드 세부'에 있다)부터
    말하고, 버튼 이름은 웹을 따른다 — 합친 모델이 없으면 [합친 모델 만들기], 이미 있으면 [다시 만들기](Ui/web/js/tabs/llm/model_select.js의
    start 버튼). 없음·다름·손상 중 무엇인지와 기술 이름(런타임 LoRA·llama.cpp)은 기술 안내(detail — '▸ 자세히')에만 있다."""
    if status == "stale":
        detail = ui_text("텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — 합친 모델이 지금 모델·LoRA({0})와 "
                         "다릅니다", lora_name)
    elif status == "broken":
        detail = ui_text("텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — 합친 모델 파일을 읽을 수 없습니다({0})",
                         merged_name)
    else:
        detail = ui_text("텐서 병렬은 런타임 LoRA를 못 씁니다(llama.cpp 제약) — LoRA({0})를 합친 모델이 없습니다",
                         lora_name)
    # 합친 모델을 (다시) 만드는 길은 다 만들어지면 그대로 서버를 켜면 된다 — 설정을 바꾸는 길(분할 방식·말투)만 [설정 적용]을
    # 거친다([시작]은 저장된 설정으로 켠다 — 5a Task 1 품질 검토)
    if status in ("stale", "broken"):
        advice = ui_text("'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 합친 모델의 [다시 만들기]를 누르고, 다 "
                         "만들어지면 서버를 다시 켜세요. 분할 방식을 '레이어 분할'로 바꾸거나 캐릭터 말투(LoRA)를 '없음'으로 두어도 "
                         "됩니다 — 그때는 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요")
    else:
        advice = ui_text("'고급 설정 보기'를 켜고 대화 모델 탭의 '그래픽카드 세부'에서 [합친 모델 만들기]를 누르고, 다 "
                         "만들어지면 서버를 다시 켜세요. 분할 방식을 '레이어 분할'로 바꾸거나 캐릭터 말투(LoRA)를 '없음'으로 두어도 "
                         "됩니다 — 그때는 [설정 적용]을 누른 뒤 서버를 다시 켜 보세요")
    return Diagnosis(
        summary=ui_text("그래픽카드 여러 장이 함께 계산하는 방식(텐서 병렬)에서 캐릭터 말투(LoRA)를 쓰려면 합친 모델이 "
                        "필요합니다"),
        advice=advice, detail=detail, action=tab_action("llm", "SPLIT_MODE"), code="merged_model_needed")


def spawn_failed(name: str, error) -> Diagnosis:
    """자식 프로세스를 띄우는 것 자체가 실패했다(실행 파일 없음·권한·백신 차단) — name은 Main·LLM·TTS·ASR, error는 예외 원문."""
    return Diagnosis(
        summary=ui_text("서버 프로그램 하나를 실행하지 못했습니다"),
        advice=ui_text("다운로드 탭에서 필수 파일을 다시 받은 뒤 서버를 다시 켜 보세요. 백신 프로그램이 막았을 수도 "
                       "있습니다"),
        detail=ui_text("{0} 프로세스를 띄우지 못했습니다: {1}", name, error),
        action=tab_action("library"), code="spawn_failed")
