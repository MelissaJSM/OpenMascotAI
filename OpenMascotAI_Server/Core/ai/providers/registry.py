# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/registry.py
# 설정값 → 활성 프로바이더 1개(스펙 §4-2). (모드, 프리셋, base_url, 모델, 컨텍스트)가 같으면 같은
# 인스턴스를 돌려준다 — 프로세스 안에서 설정이 바뀌면(관리 서버 PUT) 다음 호출부터 새 인스턴스.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

import Core.runtime.server_config as server_config
from Core.ai.providers.base import LlmProvider

_active: Optional[LlmProvider] = None
_signature: Optional[tuple] = None


def _current_signature() -> tuple:
    if server_config.is_api_mode():
        return ("api", server_config.API.PRESET, server_config.API.BASE_URL,
                server_config.API.MODEL, int(server_config.API.CONTEXT_TOKENS))
    return ("local",)


def active() -> LlmProvider:
    global _active, _signature
    sig = _current_signature()
    if _active is not None and sig == _signature:
        return _active
    if sig[0] == "api":
        from Core.ai.providers.openai_compat import OpenAICompatProvider
        _active = OpenAICompatProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
    else:
        from Core.ai.providers.llama_local import LlamaLocalProvider
        _active = LlamaLocalProvider()
    _signature = sig
    return _active


def reset() -> None:
    """테스트용 — 캐시를 비운다."""
    global _active, _signature
    _active = None
    _signature = None
