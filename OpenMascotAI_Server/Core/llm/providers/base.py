# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/base.py
# 프로바이더 인터페이스(스펙 2026-09-10 llm-api-mode §4-1). llm_handler는 전송·SSE 리더를 갖고,
# 프로바이더는 "어디로·어떤 헤더로·어떤 모델명으로·페이로드를 어떻게 바꿔·실패하면 어떻게 재시도하고·
# 살아 있는지"만 답한다. 기본 구현은 전부 무변환(로컬이 이 기본을 그대로 쓴다).
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from typing import Optional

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


class LLMUnsupportedModel(RuntimeError):
    """이 모델로는 이 요청을 처리할 수 없다(예: OpenAI gpt-6 계열은 /v1/chat/completions에서 도구 호출 불가 —
    /v1/responses 전용). 재시도로 고칠 수 없으므로 사용자에게 모델 변경을 안내한다(2026-09-10 실측)."""


class LLMSwitchTransport(Exception):
    """프로바이더가 같은 요청을 자기 전송(own_transport)으로 다시 보내 달라는 내부 신호 —
    OpenAI chat/completions가 "도구는 /v1/responses 전용"이라 거부했을 때(스펙 2차 §3). 사용자에게 보이지 않는다."""


@dataclass(frozen=True)
class Capabilities:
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
    name: str = "base"
    capabilities: Capabilities

    def chat_url(self) -> str:
        raise NotImplementedError

    def headers(self) -> dict:
        return {}

    def requires_key(self) -> bool:
        """True면 headers()에 Authorization이 없을 때 llm_handler가 HTTP 없이 LLMUnauthorized로 막는다
        (외부 API — 키 없는 요청은 401만 낳는다). 로컬은 False(내부 키는 llama-server 몫)."""
        return False

    def model_name(self) -> str:
        raise NotImplementedError

    def context_tokens(self) -> int:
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
