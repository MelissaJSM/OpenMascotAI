# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/base.py
# 프로바이더 인터페이스(스펙 2026-09-10 llm-api-mode §4-1). llm_handler는 전송·SSE 리더를 갖고,
# 프로바이더는 "어디로·어떤 헤더로·어떤 모델명으로·페이로드를 어떻게 바꿔·실패하면 어떻게 재시도하고·
# 살아 있는지"만 답한다. 기본 구현은 전부 무변환(로컬이 이 기본을 그대로 쓴다).
# 구현: llama_local·openai_compat·openai_responses·anthropic_native. 인스턴스는 registry.active()가 만든다.
# EN: Provider interface and shared purpose/exception/Capabilities types. Core/llm/client.py owns transport and
#     SSE parsing; a provider only answers URL/headers/model/payload transform/retry/health. Implemented by
#     llama_local, openai_compat, openai_responses and anthropic_native; instantiated by registry.active().
# ──────────────────────────────────────────────────────────────────────────────
import logging
from dataclasses import dataclass
from typing import Optional

from Core.runtime.ui_text import ui_text

# 키 거부 기록 — 'system' 아래 이름이라 두 프로세스 모두 기록에 남는다: 메인 서버는 표준 출력(감독자가 받아 서버 기록으로), 관리 프로세스
# (컨셉 만들기 — oneshot)는 웹 서버 기록(log_bus의 system 채널)
logger = logging.getLogger("system.llm_api")

# 요청 용도(purpose) 식별자 — transform_payload가 용도별 max_tokens 상한·스키마 이름·effort를 고르고,
# 사용량 원장(usage)이 용도별로 집계한다. payload.py의 _prepare_llm_payload가 호출 문맥에 맞춰 넘긴다.
PURPOSE_CHAT = "chat"
PURPOSE_JARVIS = "jarvis"
PURPOSE_OBSERVE = "observe"
PURPOSE_OBSERVE_SPEAK = "observe_speak"
PURPOSE_OBSERVE_LOOKUP = "observe_lookup"
PURPOSE_NOTIFICATION = "notification"
PURPOSE_MEMORY = "memory"
PURPOSE_CONCEPT = "concept"      # 컨셉 자동 생성(관리 서버 oneshot, 스펙 4차 §4-1)


class LLMUnauthorized(RuntimeError):
    """API 키 거부(401/403) — 재시도하지 않는다. 사용자에게 키 확인을 안내한다."""


# 외부 서비스의 키 거부(401)·권한 없음(403) 문구 — 캐릭터 앱 말풍선까지 가는 글이라 상태 번호 없이 할 일을 말한다(계획 8). 403은 키는 맞지만
# 그 모델을 쓸 권한이 없다는 뜻이라 키를 다시 넣으라고 하지 않는다. 상태 번호는 key_refused가 기록에 남긴다
KEY_REJECTED_TEXT = ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요")
KEY_FORBIDDEN_TEXT = ui_text("API 키에 이 모델을 쓸 권한이 없습니다 — 관리 패널의 대화 모델 탭에서 키와 모델을 확인하세요")


def key_refused(status) -> LLMUnauthorized:
    """외부 서비스가 키를 거부한 응답(401·403)의 상태 번호 → 던질 LLMUnauthorized(403은 권한 문구, 그 밖은 키 거부 문구). 화면 글에서 뺀
    상태 번호는 여기서 기록에 남긴다 — 번호만 싣는다(키·요청 머리는 싣지 않는다). 부르는 곳: Core/llm/client.py(OpenAI 호환 대화)·
    providers/oneshot.py(컨셉 만들기)·providers/openai_responses.py·providers/anthropic_native.py(SDK 오류의 status_code)."""
    logger.warning(f"외부 서비스가 API 키를 거부했습니다 (HTTP {status})")
    return LLMUnauthorized(KEY_FORBIDDEN_TEXT if status == 403 else KEY_REJECTED_TEXT)


class LLMUnsupportedModel(RuntimeError):
    """이 모델로는 이 요청을 처리할 수 없다(예: OpenAI gpt-6 계열은 /v1/chat/completions에서 도구 호출 불가 —
    /v1/responses 전용). 재시도로 고칠 수 없으므로 사용자에게 모델 변경을 안내한다(2026-09-10 실측)."""


class LLMSwitchTransport(Exception):
    """프로바이더가 같은 요청을 자기 전송(own_transport)으로 다시 보내 달라는 내부 신호 —
    OpenAI chat/completions가 "도구는 /v1/responses 전용"이라 거부했을 때(스펙 2차 §3). 사용자에게 보이지 않는다."""


@dataclass(frozen=True)
class Capabilities:
    """프로바이더가 지원하는 기능 표(불변). llm 클라이언트·WS 게이트·context_guard가 이 플래그로 로컬 전용 경로
    (grammar·슬롯·LoRA·토큰 실측·직렬화·워밍업)를 켜고 끈다. 각 어댑터 모듈이 CAPS 상수로 하나씩 정의한다."""
    grammar: bool          # GBNF grammar 필드
    id_slot: bool          # KV 슬롯 고정
    lora_toggle: bool      # 요청 단위 lora 스케일 + /lora-adapters
    special_stop: bool     # 모델 스페셜 stop 토큰 전송
    count_tokens: bool     # /apply-template + /tokenize 실측
    serialize: bool        # model_lock 전역 직렬화
    warmup: bool           # 기동 워밍업
    gate_on_health: bool   # WS 접속 게이트가 health()를 기다림
    requires_done: bool    # SSE 정상 종료에 data: [DONE] 필수
    local_tokenizer: bool  # transformers GGUF 토크나이저 로드 시도
    http_retry: bool       # 429/5xx/타임아웃 재시도
    own_transport: bool = False   # 프로바이더가 전송을 맡는다(complete/stream) — Anthropic·OpenAI Responses


class LlmProvider:
    """프로바이더 기본 클래스. 하위 클래스는 chat_url/model_name/context_tokens/health를 반드시 구현하고,
    own_transport=True인 어댑터는 complete/stream까지 구현한다. 인스턴스는 registry가 캐시해 여러 스레드
    (채팅·관찰·기억 워커)가 공유하므로 요청 단위 상태를 인스턴스에 두면 안 된다(사다리 플래그처럼 "이후 요청도
    동일"한 상태만 허용)."""
    name: str = "base"
    capabilities: Capabilities

    def chat_url(self) -> str:
        """HTTP 경로(own_transport가 아닐 때)에서 llm 클라이언트가 POST할 chat/completions 절대 URL."""
        raise NotImplementedError

    def headers(self) -> dict:
        """요청에 붙일 HTTP 헤더(인증 포함). 키가 없으면 빈 dict — requires_key()와 짝을 이룬다."""
        return {}

    def requires_key(self) -> bool:
        """True면 headers()에 Authorization이 없을 때 llm_handler가 HTTP 없이 LLMUnauthorized로 막는다
        (외부 API — 키 없는 요청은 401만 낳는다). 로컬은 False(내부 키는 llama-server 몫)."""
        return False

    def model_name(self) -> str:
        """와이어에 실을 모델 이름(payload["model"]·사용량 원장 표기)."""
        raise NotImplementedError

    def context_tokens(self) -> int:
        """이 모델의 컨텍스트 창 크기(토큰) — 히스토리 예산 계산(context_guard·payload)의 기준값."""
        raise NotImplementedError

    def transform_payload(self, payload: dict, purpose: str) -> dict:
        """와이어 형식으로 변환한 새 dict(원본 불변). 기본은 무변환."""
        return payload

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        """HTTP 오류 뒤 1회 재시도할 페이로드. None이면 재시도 없음."""
        return None

    def complete(self, payload: dict, purpose: str, cancel=None, timeout=None) -> dict:
        """own_transport 전용 — 내부(OpenAI 모양) 페이로드를 자기 와이어로 보내고 OpenAI 모양 응답 dict를 돌려준다:
        {"choices":[{"message":{"role","content","tool_calls"?},"finish_reason"}],"usage"?}
        timeout(초)이 주어지면 어댑터 기본 대신 그 값으로 1회만 보낸다(자동 재전송 없음 — 긴 1회성 생성이 서버측에서
        이미 끝난 요청을 재전송해 중복 과금되지 않게, oneshot). None이면 어댑터 기본(타임아웃·재시도)."""
        raise NotImplementedError

    def stream(self, payload: dict, purpose: str, cancel=None):
        """own_transport 전용 — OpenAI 모양 델타를 순서대로 yield한다: {"content": str} | {"tool_calls":[조각]} |
        마지막 {"finish_reason": str, "usage"?: dict}(델타 없음). cancel.is_set()이면 조용히 끝낸다."""
        raise NotImplementedError
        yield  # noqa: unreachable — 제너레이터 시그니처 유지

    def health(self) -> dict:
        """{"status": "ok"|"loading"|"down"|"error"|"unauthorized", "detail": str, "latency_ms": int}"""
        raise NotImplementedError

    def preload_sdk(self) -> None:
        """메인 서버 기동 워밍업이 부른다 — 첫 요청에서 지연 import하는 SDK를 미리 불러 첫 채팅에 import 비용이
        얹히지 않게 한다(보고서 A1 #14). 기본은 할 일 없음(로컬·OpenAI 호환은 requests만 쓴다)."""
        return None
