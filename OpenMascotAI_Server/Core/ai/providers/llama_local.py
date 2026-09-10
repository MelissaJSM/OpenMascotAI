# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/llama_local.py
# 로컬 llama-server 프로바이더 — 기존 llm_handler 동작에 전부 위임한다(동작 불변). llm_handler는
# 메서드 안에서만 import한다(모듈 순환·관리 프로세스의 transformers 유입 방지).
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

from Core.ai.providers.base import Capabilities, LlmProvider

CAPS = Capabilities(grammar=True, id_slot=True, lora_toggle=True, special_stop=True,
                    count_tokens=True, serialize=True, warmup=True, gate_on_health=True,
                    requires_done=True, local_tokenizer=True, http_retry=False)


class LlamaLocalProvider(LlmProvider):
    name = "llama_local"
    capabilities = CAPS

    def chat_url(self) -> str:
        import Core.ai.llm_handler as h
        return h.LLAMA_SERVER_URL.rstrip("/") + "/v1/chat/completions"

    def headers(self) -> dict:
        import Core.ai.llm_handler as h
        return h._llm_auth_headers()

    def model_name(self) -> str:
        import Core.ai.llm_handler as h
        return h.LLAMA_SERVER_MODEL

    def context_tokens(self) -> int:
        import Core.runtime.server_config as server_config
        try:
            return int(server_config.LLM.CONTEXT)
        except (TypeError, ValueError):
            return 4096

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        import Core.ai.llm_handler as h
        if h._grammar_rejected(err, payload):
            return h._payload_without_grammar(payload)
        return None

    def health(self) -> dict:
        import Core.ai.llm_handler as h
        return h._local_health_status()
