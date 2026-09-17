# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/registry.py
# 설정값 → 활성 프로바이더 1개(스펙 §4-2). (모드, 프리셋, base_url, 모델, 컨텍스트)가 같으면 같은
# 인스턴스를 돌려준다 — 프로세스 안에서 설정이 바뀌면(관리 서버 PUT) 다음 호출부터 새 인스턴스.
# 호출처: Core/llm/client.py _provider()·context_guard·server/app.py(WS 게이트·capabilities)·oneshot·
# manager/supervisor_health(health 폴링). 어댑터 모듈은 분기 안에서 지연 import한다(관리 프로세스에 SDK 미적재).
# EN: Maps the current server_config to exactly one cached provider instance keyed by (mode, preset, base_url,
#     model, context). Adapters are imported lazily per branch. Called from Core/llm/client.py, the WS gate,
#     context_guard, oneshot and the manager health poller.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

import Core.runtime.server_config as server_config
from Core.llm.providers.base import LlmProvider

# (signature, provider) 한 튜플로 묶어 한 번에 대입한다 — 두 전역을 따로 갱신하면 스레드 사이에서
# 서명과 인스턴스가 어긋난 순간을 볼 수 있다.
_cached: Optional[tuple] = None


def _current_signature() -> tuple:
    """캐시 키 — API 모드면 (모드, 프리셋, base_url, 모델, 컨텍스트), 로컬이면 ("local",)뿐(로컬 설정 변경은 재시작을 동반)."""
    if server_config.is_api_mode():
        return ("api", server_config.API.PRESET, server_config.API.BASE_URL,
                server_config.API.MODEL, int(server_config.API.CONTEXT_TOKENS))
    return ("local",)


def active() -> LlmProvider:
    """현재 설정의 활성 프로바이더. 서명이 같으면 캐시 인스턴스(사다리 상태·ReplayStore 유지), 다르면 새로 만든다.
    스레드: 어디서든 호출 가능 — 경합해도 인스턴스가 두 번 만들어질 뿐 어긋난 상태는 보이지 않는다(튜플 한 번에 대입)."""
    global _cached
    sig = _current_signature()
    cached = _cached
    if cached is not None and cached[0] == sig:
        return cached[1]
    if sig[0] == "api":
        from Core.llm.providers import presets
        kind = presets.kind_for(sig[1])
        if kind == "anthropic":
            from Core.llm.providers.anthropic_native import AnthropicProvider
            provider = AnthropicProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
        elif kind == "responses":
            from Core.llm.providers.openai_responses import OpenAIResponsesProvider
            provider = OpenAIResponsesProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
        else:
            from Core.llm.providers.openai_compat import OpenAICompatProvider
            provider = OpenAICompatProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
    else:
        from Core.llm.providers.llama_local import LlamaLocalProvider
        provider = LlamaLocalProvider()
    _cached = (sig, provider)
    return provider


def reset() -> None:
    """테스트용 — 캐시를 비운다."""
    global _cached
    _cached = None
