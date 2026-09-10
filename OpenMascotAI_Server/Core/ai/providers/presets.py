# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/presets.py
# OpenAI 호환 프리셋 표(스펙 §3-1) — 단일 출처. UI는 /api/llm/presets로 이 표를 받는다.
# ──────────────────────────────────────────────────────────────────────────────
PRESETS = {
    "openai":     {"label": "OpenAI",        "base_url": "https://api.openai.com/v1"},
    "gemini":     {"label": "Google Gemini", "base_url": "https://generativelanguage.googleapis.com/v1beta/openai"},
    "openrouter": {"label": "OpenRouter",    "base_url": "https://openrouter.ai/api/v1"},
    "groq":       {"label": "Groq",          "base_url": "https://api.groq.com/openai/v1"},
    "custom":     {"label": "사용자 정의",     "base_url": ""},
}
_ORDER = ("openai", "gemini", "openrouter", "groq", "custom")


def base_url_for(preset: str, user_value: str) -> str:
    """사용자 입력이 있으면 그것(끝 슬래시 제거), 없으면 프리셋 기본 URL."""
    v = str(user_value or "").strip().rstrip("/")
    if v:
        return v
    return PRESETS.get(preset, PRESETS["custom"])["base_url"]


def listing() -> list:
    return [{"key": k, "label": PRESETS[k]["label"], "base_url": PRESETS[k]["base_url"]} for k in _ORDER]
