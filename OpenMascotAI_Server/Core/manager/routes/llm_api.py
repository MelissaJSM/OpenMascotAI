# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/llm_api.py
# LLM API 모드 보조 라우트(스펙 2026-09-10 §3-2·§7-2): 프리셋 목록, API 키 저장/삭제(재시작 없음),
# 연결 테스트(GET /models → 모델 목록). 키는 절대 응답에 싣지 않는다 — 힌트(뒤 4자)만.
# 연결 테스트는 저장과 같은 base_url 검사(config_service.api_base_url_problem)를 먼저 통과해야 키를 실어 요청한다 — 키 칸에 넣고 아직
# 저장하지 않은 키(body key — 키는 [설정 적용] 때 저장된다, 스펙 2026-10-13 control-panel-ui §5-2)가 있으면 그 키로, 없으면 저장된 키로.
# 넣은 키는 저장과 같은 모양 규칙(config_service.api_key_issue)을 먼저 지나야 보내고, 저장하지 않는다.
# 실패는 쉬운 분류(error_code·error)로 답하고 서비스 예외 원문은 tech로 싣는다(스펙 2026-10-13 control-panel-ui §4-1·§6-2).
# error_code — 웹이 도움말·바로 가기를 고를 열쇠이고 외부 서비스 호출 실패에 두루 쓴다(코드를 더할 수는 있어도 있는 코드의
# 뜻은 바꾸지 않는다): address 주소(저장 검사에 걸림·형식 오류·404) · no_key 넣은 키도 저장된 키도 없음 · key_format 넣은 키에 빈칸·
# 줄바꿈(보내지 않는다) · key_chars 넣은 키에 한글·보이지 않는 글자처럼 키에 없는 글자(보내지 않는다) · key_rejected 키 거부(401·403·400·
# 헤더에 실을 수 없는 키) · quota 사용 한도·잔액(402·429) · timeout 제때 답 없음 · network 연결 실패 · bad_response 알아볼 수 없는 답 ·
# service_error 그 밖의 서비스 오류(5xx 등). tech에는 키나 그 조각을 싣지 않는다(Core/llm/key_safety.key_safe_tech — 넣은 키도 저장된 키처럼
# 거른다, API 모드 컨셉 만들기와 같은 규칙).
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 LLM 탭 API 모드 카드(tabs/llm/api_view.js).
# 키 저장소는 Core/runtime/secrets.py, 프리셋 표는 Core/llm/providers/presets.py.
# EN: /api/llm/presets, PUT/DELETE /api/llm/api-key, POST /api/llm/test — API-mode helpers for the web
#     LLM tab. Keys go through secrets.py and never appear in responses (masked hint only). The connection test uses the key typed
#     into the key field (not saved yet - Apply saves it) or else the saved key. A failed test answers with a plain reason (error) and
#     a stable error_code (address, no_key, key_format, key_chars, key_rejected, quota, timeout, network, bad_response,
#     service_error); the raw cause goes to tech, never with the key (typed or saved) in it.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import re

from fastapi import APIRouter, HTTPException
from fastapi.responses import JSONResponse

import Core.runtime.server_config as server_config
from Core.llm.key_safety import key_safe_tech
from Core.llm.providers import presets
from Core.manager import config_service
from Core.manager.context import ManagerContext
from Core.runtime import secrets
from Core.runtime.ui_text import UiText, exc_text, ui_fields, ui_msgs, ui_str, ui_value


def build_router(ctx: ManagerContext) -> APIRouter:
    """LLM API 모드 보조 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/llm/presets")
    async def llm_presets():
        """프리셋 표(이름·기본 base_url·kind 등)를 UI 드롭다운용으로 돌려준다."""
        return {"presets": presets.listing()}

    @router.put("/api/llm/api-key")
    async def put_api_key(data: dict):
        """프리셋의 API 키를 저장한다(재시작 없음). body {"preset", "key"}.

        모르는 프리셋·빈 키는 400. 응답 hint는 마스킹된 뒤 4자 — 키 원문은 싣지 않는다.
        """
        preset = str((data or {}).get("preset") or "").strip().lower()
        key = str((data or {}).get("key") or "").strip()
        if preset not in server_config.API_PRESETS:
            return _bad_preset(preset)
        if not key:
            raise HTTPException(400, ui_str("API 키가 비어 있습니다"))
        try:
            # 검증은 요청 프리셋, 저장은 표의 key_preset(openai_responses → openai 키 공유, 스펙 2차 §2-2)
            await asyncio.to_thread(secrets.set_api_key, presets.key_preset_for(preset), key)
        except ValueError as e:         # 공백·개행·제어문자
            return JSONResponse(status_code=400, content=ui_msgs([ui_value("msg", exc_text(e))]))
        return {"ok": True, "preset": preset, "hint": secrets.mask(key)}

    @router.delete("/api/llm/api-key")
    async def delete_api_key(preset: str):
        """프리셋의 저장된 API 키를 지운다(쿼리 ?preset=). 키를 공유하는 프리셋(key_preset)이 같이 영향받는다."""
        preset = str(preset or "").strip().lower()
        if preset not in server_config.API_PRESETS:
            return _bad_preset(preset)
        await asyncio.to_thread(secrets.delete_api_key, presets.key_preset_for(preset))
        return {"ok": True, "preset": preset}

    @router.post("/api/llm/test")
    async def llm_test(data: dict):
        """폼의 프리셋·base_url(아직 저장 전일 수 있다)과 키 칸에 넣은 키(body key — 없으면 저장된 키)로 모델 목록 조회. 실패는 500이 아니라
        ok=False. 넣은 키는 저장하지 않고 응답에도 싣지 않는다.
        base_url이 저장 검증(api_base_url_problem)에 걸리면 키를 보내지 않고 그 사유로 끝낸다(보안 부록 S10).
        프로바이더 모듈은 requests를 끌어오므로 지연 import (기동 지연 로딩 원칙). 설정을 바꾸지 않으므로
        registry를 거치지 않고 프리셋 표의 kind로 직접 분기한다 — anthropic은 전용 프로바이더,
        responses/chat은 같은 GET /models이라 OpenAICompatProvider."""
        preset = str((data or {}).get("preset") or "").strip().lower()
        if preset not in server_config.API_PRESETS:      # PUT/DELETE와 같은 거부 — 조용히 openai로 바꾸지 않는다
            return _bad_preset(preset)
        base_url = str((data or {}).get("base_url") or "")
        problem = await asyncio.to_thread(config_service.api_base_url_problem, preset, base_url, "error")
        if problem:      # 저장 검사와 같은 base_url 문구는 원문(tech·tech_i18n)으로, 기본 화면에는 쉬운 사유
            return {**_test_failure("address", ""), "tech": problem["error"], "tech_i18n": problem["error_i18n"]}
        # 키 칸에 넣고 아직 저장하지 않은 키(키는 [설정 적용] 때 저장된다 — 스펙 §5-2)가 있으면 그 키로 확인한다 — 저장과 같은 모양 규칙을
        # 먼저 지나야 보낸다(빈칸·줄바꿈 key_format, 키에 없는 글자 key_chars). 없으면 저장된 키로
        typed = str((data or {}).get("key") or "").strip()
        issue = config_service.api_key_issue(typed) if typed else None
        if issue:
            return _test_failure("key_format" if issue == "space" else "key_chars", "")
        if not typed and not secrets.has_api_key(presets.key_preset_for(preset)):
            return _test_failure("no_key", "")
        if presets.kind_for(preset) == "anthropic":
            from Core.llm.providers.anthropic_native import AnthropicProvider as provider_cls
        else:
            from Core.llm.providers.openai_compat import OpenAICompatProvider as provider_cls
        provider = provider_cls(preset=preset, base_url=base_url, model="", context_tokens=1)
        if typed:
            provider._key = lambda: typed      # 이 확인 한 번에만 넣은 키를 쓴다(이 인스턴스 — 저장된 키·다른 요청은 그대로)
        try:
            models = await asyncio.wait_for(asyncio.to_thread(provider.list_models), timeout=15.0)
        except asyncio.TimeoutError:
            return _test_failure("timeout", "no response within 15 s")
        except Exception as e:      # noqa: BLE001 — 쉬운 분류 + 원문(tech — 키 흔적이 보이면 예외 이름만)
            key = typed or secrets.get_api_key(presets.key_preset_for(preset))
            return _test_failure(_failure_code(e), key_safe_tech(e, key))
        return {"ok": True, "models": models, "error": None, "error_i18n": None}

    return router


def _bad_preset(preset: str) -> JSONResponse:
    """400 {"detail", "detail_i18n"} — HTTPException(400, 문구)와 같은 detail에 템플릿을 덧붙인다(웹 tErr)."""
    return JSONResponse(status_code=400, content=ui_msgs([ui_fields("msg", "알 수 없는 프리셋: {0}", preset)]))


# 연결 확인 실패 분류 → 기본 화면에 보일 쉬운 사유(웹 api_view.js "실패: {0}"). error_code는 웹이 도움말·바로 가기를 고를 열쇠다
# (코드 목록과 뜻은 머리 주석). 주소 칸(base_url)은 고급 전용이라 가는 길('고급 설정 보기'를 켜고)까지 말한다.
_TEST_FAILURES = {
    "address": ui_str("외부 서비스 주소가 올바르지 않습니다 — '고급 설정 보기'를 켜고 주소 칸을 확인하세요"),
    "no_key": ui_str("API 키가 없습니다 — API 키 칸에 키를 넣은 뒤 다시 확인하세요"),
    "key_format": ui_str("API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요"),
    "key_chars": ui_str("API 키에 한글이나 보이지 않는 글자처럼 키에 없는 글자가 들어 있습니다 — 서비스 화면에서 키를 다시 복사해 붙여 넣으세요"),
    "key_rejected": ui_str("서비스가 API 키를 받아들이지 않았습니다 — 키를 다시 확인하세요(앞뒤 빈칸 없이)"),
    "quota": ui_str("서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 시도하고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요"),
    "timeout": ui_str("서비스가 제때 답하지 않았습니다 — 인터넷 연결을 확인하고 잠시 뒤 다시 시도하세요"),
    "network": ui_str("서비스에 연결하지 못했습니다 — 인터넷 연결을 확인하세요. 계속되면 '고급 설정 보기'를 켜고 주소 칸을 확인하세요"),
    "bad_response": ui_str("서비스가 알아볼 수 없는 답을 보냈습니다 — 고른 서비스가 맞는지 확인하고, '고급 설정 보기'를 켜고 주소 칸도 확인하세요"),
    "service_error": ui_str("서비스에서 오류가 났습니다 — 잠시 뒤 다시 시도하세요"),
}


def _test_failure(code: str, tech) -> dict:
    """연결 확인 실패 응답 — {"ok": False, "models": [], "error_code", "error"(쉬운 사유)·error_i18n, "tech"(원문)·tech_i18n}."""
    return {"ok": False, "models": [], "error_code": code, **ui_value("error", _TEST_FAILURES[code]),
            **ui_value("tech", tech)}


def _failure_code(exc: BaseException) -> str:
    """list_models 예외 → 실패 분류. GET /models라 요청에 실리는 값은 주소와 키뿐이다.

    키 거부: 401·403(PermissionError), 틀린 키를 400으로 답하는 서비스(Gemini·xAI), 헤더에 실을 수 없는 키(예전에 저장된 공백
    섞인 키 → requests InvalidHeader, 한글 같은 글자 → UnicodeEncodeError). 주소 형식 오류(requests MissingSchema·InvalidURL·
    InvalidSchema)는 address. 그다음 시간 초과·연결 실패. 프로바이더가 올린 RuntimeError("HTTP nnn")의 404는 주소의 경로(예: 끝의
    /v1이 빠짐), 402·429는 사용 한도·잔액. 프로바이더의 'JSON이 아닌 응답' 예외(_is_not_json)는 bad_response, 나머지(HTTP 5xx
    등)는 서비스 오류."""
    import requests            # 프로바이더가 이미 불러온 뒤다(관리 서버 지연 import 원칙 — 모듈 머리에 두지 않는다)
    errors = requests.exceptions
    if isinstance(exc, (PermissionError, errors.InvalidHeader, UnicodeEncodeError)):
        return "key_rejected"
    if isinstance(exc, (errors.MissingSchema, errors.InvalidURL, errors.InvalidSchema)):
        return "address"
    if isinstance(exc, (errors.Timeout, TimeoutError)):
        return "timeout"
    if isinstance(exc, (errors.ConnectionError, ConnectionError)):
        return "network"
    status = _http_status(exc)
    if status in (400, 401, 403):
        return "key_rejected"
    if status == 404:
        return "address"
    if status in (402, 429):
        return "quota"
    if _is_not_json(exc):
        return "bad_response"
    return "service_error"


# 프로바이더 list_models(openai_compat·anthropic_native)가 JSON이 아닌 응답에 올리는 RuntimeError(ui_text(…))의 템플릿 —
# 화면 문구가 아니라 대조 열쇠다. 프로바이더 문구가 바뀌어 어긋나면 test_connection_test_recognizes_the_providers_non_json_error가
# 잡는다(부분 문자열 "JSON"은 다른 예외 메시지에도 들어갈 수 있어 쓰지 않는다).
_NOT_JSON_TPL = "응답이 JSON이 아닙니다 — base_url을 확인하세요"   # loc-ignore — 프로바이더 ui_text 템플릿과 대조하는 열쇠


def _is_not_json(exc: BaseException) -> bool:
    """프로바이더의 'JSON이 아닌 응답' 예외인지 — 메시지(args[0])가 _NOT_JSON_TPL 템플릿을 든 UiText일 때만."""
    arg = exc.args[0] if exc.args else None
    return isinstance(arg, UiText) and arg.i18n.get("tpl") == _NOT_JSON_TPL


_HTTP_STATUS = re.compile(r"HTTP (\d{3})")


def _http_status(exc: BaseException) -> int | None:
    """예외의 HTTP 상태 번호 — e.response.status_code(requests HTTPError 등), 아니면 프로바이더 list_models가 비200에 올리는
    RuntimeError("HTTP nnn") 문구 그대로일 때. 없으면 None."""
    status = getattr(getattr(exc, "response", None), "status_code", None)
    if isinstance(status, int):
        return status
    m = _HTTP_STATUS.fullmatch(str(exc))
    return int(m.group(1)) if m else None
