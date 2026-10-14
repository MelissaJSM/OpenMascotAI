# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_key_safety.py
# 외부 서비스 실패 원문(tech — 웹 '▸ 자세히')에 API 키나 그 조각이 실리지 않는다(Core/llm/key_safety.py, 스펙 2026-10-13
# control-panel-ui §6-2). 연결 확인(routes/llm_api)과 API 모드 컨셉 만들기(concept_gen)가 같이 쓰는 규칙만 본다 — 라우트
# 배선은 tests/manager/test_routes_llm_api.py·tests/manager/test_concept_gen.py.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

from Core.llm.key_safety import key_safe_tech
from Core.runtime.ui_text import UiText, ui_text

KEY = "zzPLAINsecret42"         # 흔한 키 모양(sk-·xai-·AIza)이 아닌 저장된 키


@pytest.mark.parametrize("message", [
    "Incorrect API key provided: xa***Ab. You can obtain an API key from https://console.x.ai.",
    'HTTP 400 — {"code":"Client specified an invalid argument","error":"Incorrect API key provided: zz***42."}',
    "invalid credentials (AB*****************yz)",
], ids=["xai_message", "oneshot_http_body", "long_mask"])
def test_masked_key_echoes_are_hidden_even_without_the_saved_key(message):
    """서비스가 가린 키를 되비추는 문구(영숫자 2자 이상 + *** + 영숫자 2자 이상)도 키 흔적이다 — 저장된 키를 몰라도 가린다."""
    assert key_safe_tech(RuntimeError(message)) == "RuntimeError"
    assert key_safe_tech(RuntimeError(message), KEY) == "RuntimeError"


@pytest.mark.parametrize("message", [
    "Invalid leading whitespace in header value: 'Bearer abc'",
    "authorization: Bearer abcdef",
    "invalid x-api-key",
    "Max retries exceeded with url: /v1/models?key=whatever",
    "Max retries exceeded with url: /v1/models?access_token=whatever",
    "Incorrect API key provided: sk-proj-abc",
    "Incorrect API key provided: xai-abc",
    "API key not valid: AIzaSyExample",
], ids=["header_value", "bearer", "x_api_key", "query_key", "query_token", "sk_prefix", "xai_prefix", "aiza_prefix"])
def test_header_query_and_key_shapes_are_hidden_without_the_saved_key(message):
    """키를 모르는 호출(key=None)에도 헤더 되비춤·주소 쿼리의 키·흔한 키 모양 규칙은 그대로 건다."""
    assert key_safe_tech(RuntimeError(message)) == "RuntimeError"


def test_the_saved_key_or_its_long_pieces_are_hidden():
    """모양을 모르는 키라도 저장된 키가 글자 그대로 보이면 가린다 — 공백이 섞인 옛 키는 6자 이상 조각마다(짧은 조각은 흔한 낱말과
    겹치므로 보지 않는다)."""
    assert key_safe_tech(ConnectionError(f"refused /v1?k={KEY}"), KEY) == "ConnectionError"
    assert key_safe_tech(RuntimeError("bad token defghij"), "abc defghij") == "RuntimeError"
    assert key_safe_tech(RuntimeError("abc is a word"), "abc defghij") == "RuntimeError: abc is a word"


def test_the_template_args_are_checked_too():
    """우리 문장(ui_text)의 인자에 든 키 흔적도 본다 — 인자는 tech_i18n으로 따로 나간다."""
    assert key_safe_tech(RuntimeError(ui_text("서비스가 거부했습니다: {0}", "xa***Ab"))) == "RuntimeError"


@pytest.mark.parametrize("message", [
    "HTTP 500 — boom",
    "rate limited *** try again later",     # 별표 앞뒤가 영숫자 2자 이상이 아니다
    "ab**cd",                               # 별표 두 개는 가린 키가 아니다
    "x***y",                                # 앞뒤 한 글자뿐
])
def test_messages_without_a_key_trace_keep_the_raw_text(message):
    """키 흔적이 없으면 exc_tech 그대로 — 원문 템플릿("{0}: {1}")까지 남아 웹이 '▸ 자세히'를 번역한다."""
    tech = key_safe_tech(RuntimeError(message), KEY)
    assert tech == f"RuntimeError: {message}"
    assert isinstance(tech, UiText) and tech.i18n == {"tpl": "{0}: {1}", "args": ["RuntimeError", message]}
