# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/presets.py
# 프리셋 표(1차 §3-1, 2차 §2-2) — 단일 출처. server_config.API_PRESETS·UI 드롭다운·registry 분기·키 저장 위치가
# 전부 이 표를 읽는다. kind: chat(OpenAI 호환 chat/completions) | responses(OpenAI Responses API) | anthropic.
# key_preset: 키를 저장·조회할 프리셋 이름 — openai_responses는 openai 키를 공유한다.
# ──────────────────────────────────────────────────────────────────────────────
PRESETS = {
    "openai":           {"label": "OpenAI",                 "base_url": "https://api.openai.com/v1",  "kind": "chat",      "key_preset": "openai"},
    "openai_responses": {"label": "OpenAI (gpt-6 이상)", "base_url": "https://api.openai.com/v1",  "kind": "responses", "key_preset": "openai"},
    "anthropic":        {"label": "Anthropic (Claude)",     "base_url": "https://api.anthropic.com",  "kind": "anthropic", "key_preset": "anthropic"},
    "gemini":           {"label": "Google Gemini",          "base_url": "https://generativelanguage.googleapis.com/v1beta/openai", "kind": "chat", "key_preset": "gemini"},
    "xai":              {"label": "xAI (Grok)",             "base_url": "https://api.x.ai/v1",        "kind": "chat",      "key_preset": "xai"},
    "openrouter":       {"label": "OpenRouter",             "base_url": "https://openrouter.ai/api/v1", "kind": "chat",    "key_preset": "openrouter"},
    "groq":             {"label": "Groq",                   "base_url": "https://api.groq.com/openai/v1", "kind": "chat",  "key_preset": "groq"},
    "custom":           {"label": "사용자 정의",              "base_url": "",                           "kind": "chat",      "key_preset": "custom"},
}
_ORDER = ("openai", "openai_responses", "anthropic", "gemini", "xai", "openrouter", "groq", "custom")
ORDER = _ORDER   # 공개 별칭(server_config 등 외부 소비자용) — _ORDER는 기존 테스트 호환을 위해 유지


def base_url_for(preset: str, user_value: str) -> str:
    """사용자 입력이 있으면 그것(끝 슬래시 제거), 없으면 프리셋 기본 URL."""
    v = str(user_value or "").strip().rstrip("/")
    if v:
        return v
    return PRESETS.get(preset, PRESETS["custom"])["base_url"]


def key_preset_for(preset: str) -> str:
    """키 저장 위치 — 표에 없는 값은 그대로(호출자가 API_PRESETS로 먼저 거른다)."""
    return PRESETS.get(preset, {}).get("key_preset", preset)


def kind_for(preset: str) -> str:
    return PRESETS.get(preset, {}).get("kind", "chat")


def listing() -> list:
    return [{"key": k, **PRESETS[k]} for k in _ORDER]
