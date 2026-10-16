# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/key_safety.py
# 외부 서비스(API 모드) 실패의 원문(tech — 웹 '▸ 자세히')에 API 키나 그 조각을 싣지 않는 규칙(스펙 2026-10-13 control-panel-ui
# §6-2). 예외 메시지에 키 흔적이 보이면 메시지를 버리고 예외 이름만 남긴다: 저장된 키(공백이 섞인 옛 키는 6자 이상 조각마다)·
# 헤더 값을 되비추는 오류(requests InvalidHeader "… header value: 'Bearer …'"·x-api-key)·주소 쿼리에 넣은 키(?key=…)·
# 흔한 키 모양(sk-…·xai-…·AIza…)·서비스가 가린 키를 되비추는 문구(xAI "Incorrect API key provided: xa***Ab").
# 부르는 곳: Core/manager/routes/llm_api.py(연결 확인)·Core/manager/concept_gen.py(API 모드 컨셉 만들기)·Core/manager/routes/config.py([설정 적용]이
# API 키를 키 파일에 쓰지 못했을 때의 원문).
# EN: Keeps API keys out of the raw "Details" text (tech) of external-service failures. key_safe_tech() returns
#     exc_tech(exc) unless the message shows a key trace (the saved key or a 6+ character piece of it, an echoed auth
#     header, a key in a URL query, a common key shape, or a masked-key echo such as "xa***Ab"); then it returns only
#     the exception class name. Used by the connection test (routes/llm_api.py), API-mode concept generation and the
#     API-key write failure of PUT /api/config (routes/config.py).
# ──────────────────────────────────────────────────────────────────────────────
import re

from Core.runtime.ui_text import UiText, exc_tech

# 키 흔적 — 헤더 값을 되비추는 오류(requests InvalidHeader "… header value: 'Bearer …'"), 주소 쿼리에 넣은 키(?key=…),
# 흔한 키 모양(sk-…·xai-…·AIza…), 가린 키의 되비춤(영숫자 2자 이상 + *** + 영숫자 2자 이상 — xAI "xa***Ab").
# 연결 오류 메시지는 요청 경로·쿼리를 그대로 싣는다.
_KEY_TRACE = re.compile(r"header value|bearer\s|x-api-key|[?&][\w.-]*(?:key|token|secret)[\w.-]*=|\b(?:sk|xai)-\w|\bAIza\w"
                        r"|(?<![A-Za-z0-9])[A-Za-z0-9]{2,}\*{3,}[A-Za-z0-9]{2,}",   # 앞을 막아 긴 영숫자 줄에서도 선형
                        re.IGNORECASE)


def key_safe_tech(exc: BaseException, key=None) -> str | UiText:
    """예외 → tech 원문(exc_tech — HTTP 오류는 상태 번호만, 우리 문장은 템플릿째). 메시지에 키 흔적(저장된 키나 6자 이상
    조각·_KEY_TRACE)이 보이면 메시지를 버리고 예외 이름만 돌려준다 — 키는 '▸ 자세히'에도, 템플릿 인자로도 싣지 않는다.
    key는 저장된 키(모르면 None — 그래도 _KEY_TRACE의 헤더·쿼리·키 모양·가린 키 규칙은 그대로 건다)."""
    tech = exc_tech(exc)
    seen = f"{tech} {getattr(tech, 'i18n', '')}"     # 템플릿까지 — 자리표시자에 안 쓰인 인자도 tech_i18n으로 나간다
    if _KEY_TRACE.search(seen) or any(len(p) >= 6 and p in seen for p in str(key or "").split()):
        return type(exc).__name__
    return tech
