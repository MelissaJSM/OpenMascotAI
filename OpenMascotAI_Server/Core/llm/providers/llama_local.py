# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/llama_local.py
# 로컬 llama-server 프로바이더 — 기존 llm_handler 동작에 전부 위임한다(동작 불변). llm_handler는
# 메서드 안에서만 import한다(모듈 순환·관리 프로세스의 transformers 유입 방지).
# 진입점: registry.active()가 로컬 모드(server_config.is_api_mode()가 False)일 때 인스턴스를 만든다.
# EN: Local llama-server provider — the "identity" adapter that delegates URL/auth/model/health to Core.llm.handler
#     (imported lazily inside methods). Created by registry.active() when the server is in local mode.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

from Core.llm.providers.base import Capabilities, LlmProvider

# 로컬은 모든 llama-server 전용 기능을 켠다(grammar·슬롯·LoRA·토큰 실측·직렬화·워밍업). http_retry만 False —
# 로컬 서버의 429/5xx는 재시도해도 같은 결과라 llm 클라이언트가 바로 실패로 처리한다.
CAPS = Capabilities(grammar=True, id_slot=True, lora_toggle=True, special_stop=True,
                    count_tokens=True, serialize=True, warmup=True, gate_on_health=True,
                    requires_done=True, local_tokenizer=True, http_retry=False)


def _strip_tool_call_extras(payload: dict) -> dict:
    """assistant.tool_calls[*].extra_content(Gemini thought_signature 등)를 뺀 새 payload — 없으면 원본 그대로."""
    msgs = payload.get("messages")
    if not isinstance(msgs, list) or not any(
            isinstance(m, dict) and any(isinstance(tc, dict) and "extra_content" in tc for tc in (m.get("tool_calls") or []))
            for m in msgs):
        return payload
    out = dict(payload)
    out["messages"] = [
        {**m, "tool_calls": [{k: v for k, v in tc.items() if k != "extra_content"} if isinstance(tc, dict) else tc
                             for tc in m["tool_calls"]]}
        if isinstance(m, dict) and isinstance(m.get("tool_calls"), list) else m
        for m in msgs]
    return out


class LlamaLocalProvider(LlmProvider):
    """로컬 llama-server 프로바이더. 상태가 없으므로 인스턴스 하나를 registry가 계속 돌려준다."""
    name = "llama_local"
    capabilities = CAPS

    def chat_url(self) -> str:
        """llm_handler의 LLAMA_SERVER_URL + /v1/chat/completions(포트는 기동 시 확정)."""
        import Core.llm.handler as h
        return h.LLAMA_SERVER_URL.rstrip("/") + "/v1/chat/completions"

    def headers(self) -> dict:
        """llama-server 내부 API 키 헤더(llm_handler가 만든다) — 키가 없으면 빈 dict."""
        import Core.llm.handler as h
        return h._llm_auth_headers()

    def model_name(self) -> str:
        """llm_handler가 기동 때 정한 모델 이름(LLAMA_SERVER_MODEL)."""
        import Core.llm.handler as h
        return h.LLAMA_SERVER_MODEL

    def context_tokens(self) -> int:
        """server_config.LLM.CONTEXT(-c 값). 설정이 비정상이면 4096으로 본다."""
        import Core.runtime.server_config as server_config
        try:
            return int(server_config.LLM.CONTEXT)
        except (TypeError, ValueError):
            return 4096

    def transform_payload(self, payload: dict, purpose: str) -> dict:
        """로컬은 무변환 — 단, 툴콜의 프로바이더 확장(extra_content: Gemini thought_signature)은 뺀다."""
        return _strip_tool_call_extras(payload)

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        """llama-server가 grammar를 거부한 400이면 grammar를 뺀 페이로드로 1회 재시도. 그 외는 None."""
        import Core.llm.handler as h
        if h._grammar_rejected(err, payload):
            return h._payload_without_grammar(payload)
        return None

    def health(self) -> dict:
        """llama-server /health 판정(llm_handler 위임) — WS 접속 게이트(gate_on_health)가 ok를 기다린다."""
        import Core.llm.handler as h
        return h._local_health_status()
