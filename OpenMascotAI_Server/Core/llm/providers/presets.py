# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/presets.py
# 프리셋 표(1차 §3-1, 2차 §2-2) — 단일 출처. server_config.API_PRESETS·UI 드롭다운·registry 분기·키 저장 위치가
# 전부 이 표를 읽는다. kind: chat(OpenAI 호환 chat/completions) | responses(OpenAI Responses API) | anthropic.
# key_preset: 키를 저장·조회할 프리셋 이름 — openai_responses는 openai 키를 공유한다.
# default_host: 사용자 정의가 아닌 프리셋의 키를 묶을 호스트 — 저장 검증(config_service)이 base_url 호스트와 대조한다.
# 소비자: server_config(ORDER→API_PRESETS)·registry(kind_for)·각 어댑터(base_url_for·key_preset_for)·
# 관리 라우트 config/llm_api·config_service(default_host)·supervisor_launch(listing).
# EN: Single source of truth for API presets (label, default base_url, wire kind, key storage preset).
#     Read by server_config, registry, every adapter and the manager routes/UI dropdown.
# ──────────────────────────────────────────────────────────────────────────────
from urllib.parse import urlsplit

from Core.runtime.ui_text import ui_str

# 프리셋 표 — 키가 server_config.API.PRESET 값. label은 UI 표시용(번역 대상은 ui_str), base_url은 사용자가 비웠을 때 기본값.
PRESETS = {
    "openai":           {"label": "OpenAI",                 "base_url": "https://api.openai.com/v1",  "kind": "chat",      "key_preset": "openai"},
    "openai_responses": {"label": ui_str("OpenAI (gpt-6 이상)"), "base_url": "https://api.openai.com/v1",  "kind": "responses", "key_preset": "openai"},
    "anthropic":        {"label": "Anthropic (Claude)",     "base_url": "https://api.anthropic.com",  "kind": "anthropic", "key_preset": "anthropic"},
    "gemini":           {"label": "Google Gemini",          "base_url": "https://generativelanguage.googleapis.com/v1beta/openai", "kind": "chat", "key_preset": "gemini"},
    "xai":              {"label": "xAI (Grok)",             "base_url": "https://api.x.ai/v1",        "kind": "chat",      "key_preset": "xai"},
    "openrouter":       {"label": "OpenRouter",             "base_url": "https://openrouter.ai/api/v1", "kind": "chat",    "key_preset": "openrouter"},
    "custom":           {"label": ui_str("사용자 정의"),              "base_url": "",                           "kind": "chat",      "key_preset": "custom"},
}
# UI 드롭다운·설정 검증에 쓰는 표시 순서(PRESETS 키 전부)
_ORDER = ("openai", "openai_responses", "anthropic", "gemini", "xai", "openrouter", "custom")
ORDER = _ORDER   # 공개 별칭(server_config 등 외부 소비자용) — _ORDER는 기존 테스트 호환을 위해 유지


def base_url_for(preset: str, user_value: str) -> str:
    """사용자 입력이 있으면 그것(끝 슬래시 제거), 없으면 프리셋 기본 URL."""
    v = str(user_value or "").strip().rstrip("/")
    if v:
        return v
    return PRESETS.get(preset, PRESETS["custom"])["base_url"]


def default_host(preset: str) -> str:
    """프리셋 기본 base_url의 호스트(소문자) — 그 프리셋의 키를 보내도 되는 곳. 사용자 정의·모르는 프리셋은 빈 문자열(묶지 않음)."""
    url = PRESETS.get(preset, {}).get("base_url") or ""
    return (urlsplit(url).hostname or "") if url else ""


def key_preset_for(preset: str) -> str:
    """키 저장 위치 — 표에 없는 값은 그대로(호출자가 API_PRESETS로 먼저 거른다)."""
    return PRESETS.get(preset, {}).get("key_preset", preset)


def kind_for(preset: str) -> str:
    """와이어 종류(chat|responses|anthropic) — registry가 어댑터 클래스를 고르는 기준. 모르는 프리셋은 chat."""
    return PRESETS.get(preset, {}).get("kind", "chat")


def listing() -> list:
    """UI 드롭다운용 목록 — 표시 순서대로 {"key", label, base_url, kind, key_preset} dict."""
    return [{"key": k, **PRESETS[k]} for k in _ORDER]
