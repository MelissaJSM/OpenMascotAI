# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/openai_compat.py
# OpenAI 호환 API 프로바이더(스펙 §5) — OpenAI·Gemini(OpenAI 호환 엔드포인트)·OpenRouter·Groq·사용자 정의.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

from Core.ai.providers import presets
from Core.ai.providers.base import Capabilities, LlmProvider

CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False,
                    count_tokens=False, serialize=False, warmup=False, gate_on_health=False,
                    requires_done=False, local_tokenizer=False, http_retry=True)


class OpenAICompatProvider(LlmProvider):
    name = "openai_compat"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        self.preset = preset
        self.base_url = presets.base_url_for(preset, base_url)
        self.model = model
        self._context_tokens = int(context_tokens)

    def chat_url(self) -> str:
        return self.base_url + "/chat/completions"

    def models_url(self) -> str:
        return self.base_url + "/models"

    def headers(self) -> dict:
        from Core.runtime import secrets
        key = secrets.get_api_key(self.preset)
        return {"Authorization": f"Bearer {key}"} if key else {}

    def model_name(self) -> str:
        return self.model

    def context_tokens(self) -> int:
        return self._context_tokens

    def health(self) -> dict:      # Task 6에서 구현
        return {"status": "down", "detail": "미구현"}
