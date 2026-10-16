# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/openai_compat.py
# OpenAI 호환 API 프로바이더(스펙 2026-09-10 llm-api-mode §5) — OpenAI·Gemini(OpenAI 호환 엔드포인트)·
# xAI(Grok)·OpenRouter·사용자 정의(Ollama·LM Studio 등).
#   · 로컬 전용 필드(id_slot·lora·grammar·chat_template_kwargs·stop)를 걷어낸다.
#   · json_schema(최상위) → response_format 사다리: json_schema(strict) → json_object+지시 → 지시만.
#     response_format을 문제 삼는 400을 받으면 한 단계 내리고 인스턴스 플래그(_schema_rung)를 세운다 —
#     스키마는 변환된 페이로드(response_format)에서 되찾으므로 재시도는 무상태다. 다른 400(컨텍스트
#     초과·이미지 거부 등)은 사다리를 건드리지 않는다 — 오류 본문의 param/code/message로 분기한다.
#   · 추론 모델 프로필: max_tokens·샘플링을 unsupported_parameter로 거부하면 max_completion_tokens로
#     바꾸고 샘플링을 빼서 1회 재시도, 이후 요청도 같은 프로필. stream_options 거부도 같은 식.
#   · max_tokens는 용도별 상한(API_MAX_TOKENS)으로 자른다 — 로컬의 동적 산정값(수천)은 과금 사고.
#   · 샘플링은 항상 명시(temperature·top_p·presence·frequency). top_k·min_p·repeat_penalty는 안 보낸다.
#   · 스트리밍이면 stream_options.include_usage로 usage를 받는다(llm_handler가 로그).
#   · 사다리·프로필은 인스턴스 상태 — registry가 프리셋/모델 변경 때 새 인스턴스를 주므로 자연히 초기화.
#   · 자동 전송 전환(2차 §3): chat/completions가 도구 호출을 끝내 거부하면(reasoning_effort none마저 unsupported_value)
#     이 인스턴스는 own_transport로 바뀌어 complete/stream을 OpenAIResponsesProvider에 위임한다.
# 진입점: registry.active()가 kind=chat 프리셋에서 인스턴스를 만들고, Core/llm/client.py가 transform_payload/
# retry_payload/chat_url/headers를, 관리 서버가 health/list_models를 부른다. openai_responses가 이 클래스를 상속한다.
# EN: OpenAI-compatible chat/completions provider (OpenAI, Gemini, xAI, OpenRouter, custom). Strips local-only
#     keys, caps max_tokens per purpose, walks a response_format ladder and per-instance "profiles" (reasoning
#     models, no stream_options, unknown fields, Gemini thought_signature) on 400s, and can switch itself to the
#     Responses transport. Base class of OpenAIResponsesProvider; created by registry.active().
# ──────────────────────────────────────────────────────────────────────────────
import json
import re
import time
from typing import List, Optional

import requests

from Core.llm.providers import presets
from Core.runtime.ui_text import ui_fields, ui_text
from Core.llm.providers.base import (Capabilities, LlmProvider, PURPOSE_CHAT, PURPOSE_CONCEPT, PURPOSE_JARVIS,
                                    PURPOSE_MEMORY, PURPOSE_NOTIFICATION, PURPOSE_OBSERVE,
                                    PURPOSE_OBSERVE_LOOKUP, PURPOSE_OBSERVE_SPEAK)

# 외부 API는 로컬 전용 기능을 전부 끄고 http_retry만 켠다(429/5xx·타임아웃은 llm 클라이언트가 재시도).
CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False,
                    count_tokens=False, serialize=False, warmup=False, gate_on_health=False,
                    requires_done=False, local_tokenizer=False, http_retry=True)

# 용도별 max_tokens 상한(토큰) — 로컬의 동적 산정값(수천)을 그대로 보내면 과금 사고라 여기서 자른다.
# anthropic_native·openai_responses도 같은 표를 쓴다.
API_MAX_TOKENS = {PURPOSE_CHAT: 1024, PURPOSE_JARVIS: 1024, PURPOSE_OBSERVE: 512,
                  PURPOSE_OBSERVE_SPEAK: 256, PURPOSE_OBSERVE_LOOKUP: 128,
                  PURPOSE_NOTIFICATION: 512, PURPOSE_MEMORY: 1024,
                  # 컨셉 생성 2048: gpt-5.x는 reasoning 토큰이 max_completion_tokens 안에서 차감돼 1024면 본문이 비거나 잘린다
                  PURPOSE_CONCEPT: 2048}
_LOCAL_ONLY_KEYS = ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar", "json_schema")   # 와이어에서 빼는 내부 키(json_schema는 response_format으로 변환)
_SAMPLING_KEYS = ("temperature", "top_p", "presence_penalty", "frequency_penalty")   # 항상 명시하는 샘플링 키(추론 프로필이면 생략)
_REASONING_PARAMS = frozenset(("max_tokens",) + _SAMPLING_KEYS)   # unsupported_parameter로 거부되면 추론 프로필을 켜는 키
_SCHEMA_NAMES = {PURPOSE_OBSERVE: "observe", PURPOSE_OBSERVE_LOOKUP: "lookup", PURPOSE_MEMORY: "memory"}   # response_format.json_schema.name
_SCHEMA_ERROR_WORDS = ("response_format", "json_schema", "schema")   # param 없는 400 message에서 구조화 출력 거부를 알아보는 낱말
HEALTH_TIMEOUT = 5.0      # health/list_models의 GET /models 타임아웃(초)


def _schema_instruction(schema: dict) -> str:
    """구조화 출력을 서버 기능 없이 프롬프트로 강제하는 지시문(사다리 1·2단계). 스키마의 최상위 키 이름만 나열한다."""
    keys = ", ".join((schema or {}).get("properties", {}).keys()) or "(스키마 참조)"   # loc-ignore — LLM 지시
    return f"응답은 다른 말 없이 JSON 객체만 출력한다. 키: {keys}"   # loc-ignore — LLM 지시


def _append_system_instruction(messages: list, text: str) -> list:
    """system 메시지 끝에 지시를 붙인 새 리스트(없으면 맨 앞에 system 추가). 이미 붙어 있으면 그대로."""
    msgs = [dict(m) for m in messages]
    for m in msgs:
        if m.get("role") == "system" and isinstance(m.get("content"), str):
            if text in m["content"]:
                return msgs
            m["content"] = m["content"].rstrip() + "\n\n" + text
            return msgs
    return [{"role": "system", "content": text}] + msgs


def _float_setting(value, default: float) -> float:
    """server_config 샘플링 값(문자열일 수 있음)을 float로 — 비정상이면 default."""
    try:
        return float(value)
    except (TypeError, ValueError):
        return default


def _parse_error(err: Exception) -> dict:
    """OpenAI식 오류 본문 {"error": {"code","param","message"}} → 세 문자열(없거나 JSON이 아니면 빈 문자열).
    _post_checked가 닫기 전에 본문을 읽어 캐시하므로 err.response.text를 읽을 수 있다."""
    empty = {"code": "", "param": "", "message": ""}
    resp = getattr(err, "response", None)
    try:
        text = resp.text if resp is not None else ""
        body = json.loads(text) if text else None
    except Exception:
        return empty
    if isinstance(body, list):          # Google(Gemini OpenAI 호환)식 [{"error": {...}}] — 첫 원소를 본다
        body = body[0] if body and isinstance(body[0], dict) else None
    if not isinstance(body, dict):
        return empty
    inner = body.get("error")
    if isinstance(inner, str):          # LM Studio식 {"error": "<문자열>"} — 메시지만 있다
        return {**empty, "message": inner}
    if not isinstance(inner, dict):
        return empty
    return {k: str(inner.get(k) or "") for k in empty}


# 서버가 "모르는 필드"로 거부할 때 빼도 되는 선택 키(필수 키 model·messages·tools 등은 제외).
_DROPPABLE_KEYS = frozenset(_SAMPLING_KEYS + ("stream_options", "reasoning_effort", "max_completion_tokens",
                                             "parallel_tool_calls", "tool_choice", "response_format", "seed", "n"))
_UNKNOWN_FIELD_RE = re.compile(r"(?:unknown name|unrecognized request argument supplied|unknown parameter|"
                               r"unknown field|extra inputs are not permitted|does not support parameter|"
                               r"not supported on this model)[^\"'\w]*[\"']?([A-Za-z_][A-Za-z0-9_.]*)", re.I)
_CAMEL_RE = re.compile(r"(?<!^)(?=[A-Z])")   # camelCase 경계(대문자 앞) — _snake가 _를 끼워 넣는 자리


def _snake(name: str) -> str:
    """presencePenalty(xAI 오류 문구) → presence_penalty. 이미 snake면 그대로."""
    return _CAMEL_RE.sub("_", name).lower()


def _unknown_field(info: dict) -> str:
    """'Unknown name "frequency_penalty": Cannot find field.'(Gemini) · 'Unrecognized request argument supplied:
    presence_penalty'(OpenAI 호환 서버) · 'Model grok-4.6 does not support parameter presencePenalty.'(xAI, 2026-09-11 실측)
    같은 메시지에서 거부된 필드의 최상위 이름(snake_case). 빼도 되는 키가 아니면 빈 문자열."""
    m = _UNKNOWN_FIELD_RE.search(info.get("message", ""))
    name = _snake((m.group(1) if m else _param_root(info)).split(".")[0])
    return name if name in _DROPPABLE_KEYS else ""


DUMMY_THOUGHT_SIGNATURE = "context_engineering_is_the_way_to_go"   # Google 문서의 검증 생략용 더미 서명


def _fix_tool_call_extras(msgs, *, keep: bool, dummy: bool):
    """assistant.tool_calls[*].extra_content 처리 — keep=False면 제거(Google 아닌 서버는 모르는 필드),
    keep=True·dummy=True면 서명 없는 툴콜에 더미 서명을 붙인다. 바꿀 게 없으면 원본 그대로."""
    if not isinstance(msgs, list):
        return msgs
    out = None
    for i, m in enumerate(msgs):
        tcs = m.get("tool_calls") if isinstance(m, dict) else None
        if not isinstance(tcs, list):
            continue
        new_tcs = None
        for j, tc in enumerate(tcs):
            if not isinstance(tc, dict):
                continue
            has = isinstance(tc.get("extra_content"), dict)
            if not keep and has:
                fixed = {k: v for k, v in tc.items() if k != "extra_content"}
            elif keep and dummy and not (has and (tc["extra_content"].get("google") or {}).get("thought_signature")):
                fixed = {**tc, "extra_content": {**(tc.get("extra_content") or {}),
                                                 "google": {"thought_signature": DUMMY_THOUGHT_SIGNATURE}}}
            else:
                continue
            if new_tcs is None:
                new_tcs = list(tcs)
            new_tcs[j] = fixed
        if new_tcs is not None:
            if out is None:
                out = list(msgs)
            out[i] = {**m, "tool_calls": new_tcs}
    return out if out is not None else msgs


def _param_root(info: dict) -> str:
    """오류 param의 최상위 이름 — 'stream_options.include_usage' → 'stream_options',
    'response_format.json_schema.schema' → 'response_format'."""
    return info["param"].split(".")[0]


def _is_schema_error(info: dict) -> bool:
    """400이 response_format(구조화 출력)을 문제 삼는가 — param이 response_format이거나 message에 스키마 낱말이 있을 때.
    True면 retry_payload가 사다리를 한 단계 내린다."""
    if _param_root(info) == "response_format":
        return True
    msg = info["message"].lower()
    return any(w in msg for w in _SCHEMA_ERROR_WORDS)


def _tools_unsupported_on_chat_completions(info: dict, payload: dict) -> bool:
    """tools를 실은 요청이 "이 API에서는 도구 호출 불가(/v1/responses 전용)"로 거부됐는가."""
    if not payload.get("tools"):
        return False
    msg = str(info.get("message", "")).lower()
    return "/v1/responses" in msg and ("function tools" in msg or "tools" in msg)


def _unsupported_param(info: dict) -> str:
    """unsupported_parameter 오류가 가리키는 파라미터명(없으면 빈 문자열)."""
    param = _param_root(info)
    if info["code"] == "unsupported_parameter" and param:
        return param
    msg = info["message"].lower()
    if "unsupported" in msg:
        if param:
            return param
        for name in tuple(_REASONING_PARAMS) + ("stream_options",):
            if name in msg:
                return name
    return ""


class OpenAICompatProvider(LlmProvider):
    """OpenAI 호환 chat/completions 어댑터. 사다리·프로필 플래그는 인스턴스 수명("이후 요청도 동일")이며 여러
    스레드가 같은 인스턴스를 공유한다 — 플래그는 단조(한 번 켜지면 안 꺼짐)라 경합해도 결과가 같다."""
    name = "openai_compat"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        """registry.active()가 server_config.API 값으로 만든다. base_url이 비면 프리셋 기본 주소(custom은 빈 문자열)."""
        # 인스턴스 속성 — 자동 전송 전환(2차 §3)이 이 인스턴스의 capabilities만 바꾼다(클래스 속성은 불변).
        self.capabilities = CAPS
        self.preset = preset
        self.base_url = presets.base_url_for(preset, base_url)
        self.model = model
        self._context_tokens = int(context_tokens)
        # 구조화 출력 사다리 단계: 0=json_schema strict, 1=json_object+지시, 2=지시만
        self._schema_rung = 0
        # 추론 모델 프로필: max_completion_tokens 사용·샘플링 생략
        self._reasoning_profile = False
        # stream_options를 거부하는 서버(구형 호환 서버)
        self._no_stream_options = False
        # "모르는 필드"로 거부된 키(2026-09-11 실측 Gemini OpenAI 호환: frequency_penalty·presence_penalty) — 이후 요청에서 생략
        self._dropped_keys: set = set()
        # Gemini 3 thought_signature(2026-09-11 실측): 도구 호출을 되먹일 때 extra_content.google.thought_signature가
        # 없으면 400. Google 엔드포인트에만 extra_content를 보내고(다른 서버는 모르는 필드), 서명 없는 툴콜(옛 히스토리)로
        # 400이 나면 더미 서명(검증 생략)을 붙여 재시도 — 이후 요청도 같은 규칙.
        self._google = "generativelanguage.googleapis.com" in str(self.base_url).lower() or preset == "gemini"
        self._dummy_thought_signature = False
        # tools 요청에 reasoning_effort:"none"을 붙여야 하는 모델(2026-09-10 실측 gpt-5.6-sol: "Function tools with
        # reasoning_effort are not supported ... set reasoning_effort to 'none'" → none을 주면 200). gpt-6-astra는
        # none마저 unsupported_value라 그때는 Responses 전송으로 전환(_switch_to_responses).
        self._tools_effort_none = False
        # Responses 전송 전환 상태(2차 §3) — 전환되면 capabilities.own_transport=True, complete/stream이 _responses에 위임
        self._use_responses = False
        self._responses = None

    # ── 주소·인증 ────────────────────────────────────────────────────────────
    def chat_url(self) -> str:
        """base_url(…/v1) + /chat/completions — HTTP 경로에서 llm 클라이언트가 POST한다."""
        return self.base_url + "/chat/completions"

    def models_url(self) -> str:
        """base_url + /models — health와 list_models가 GET한다."""
        return self.base_url + "/models"

    def _key(self) -> Optional[str]:
        """저장된 API 키(secrets) — 매 호출 조회하므로 재시작 없이 키 교정이 반영된다."""
        from Core.runtime import secrets
        # 키 저장 위치는 표의 key_preset(openai_responses → openai 키 공유, 스펙 2차 §2-2)
        return secrets.get_api_key(presets.key_preset_for(self.preset))

    def headers(self) -> dict:
        """Bearer 인증 헤더. 키가 없으면 빈 dict(requires_key와 짝)."""
        key = self._key()
        return {"Authorization": f"Bearer {key}"} if key else {}

    def requires_key(self) -> bool:
        """외부 API — 키 없는 요청은 HTTP 없이 LLMUnauthorized로 막는다."""
        return True

    def model_name(self) -> str:
        """설정된 모델 id(payload["model"]로 실린다)."""
        return self.model

    def context_tokens(self) -> int:
        """설정값(server_config.API.CONTEXT_TOKENS) 그대로."""
        return self._context_tokens

    # ── 페이로드 ─────────────────────────────────────────────────────────────
    def _apply_profile(self, out: dict) -> dict:
        """프로필 플래그를 페이로드에 반영(제자리 수정 후 반환) — transform과 재시도가 같은 규칙을 쓴다."""
        if self._reasoning_profile:
            if "max_tokens" in out:
                out["max_completion_tokens"] = out.pop("max_tokens")
            for k in _SAMPLING_KEYS:
                out.pop(k, None)
        if self._no_stream_options:
            out.pop("stream_options", None)
        for k in self._dropped_keys:
            out.pop(k, None)
        out["messages"] = _fix_tool_call_extras(out.get("messages"), keep=self._google, dummy=self._dummy_thought_signature)
        if self._tools_effort_none and out.get("tools"):
            out["reasoning_effort"] = "none"
        return out

    def transform_payload(self, payload: dict, purpose: str) -> dict:
        """내부(로컬 모양) 페이로드 → chat/completions 와이어 페이로드(새 dict). 로컬 전용 키 제거·모델명 대입·
        용도별 max_tokens 상한·샘플링 명시·stream_options·json_schema→response_format 사다리·프로필 반영 순."""
        import Core.runtime.server_config as server_config
        out = {k: v for k, v in payload.items() if k not in _LOCAL_ONLY_KEYS}
        out["model"] = self.model
        cap = API_MAX_TOKENS.get(purpose, API_MAX_TOKENS[PURPOSE_CHAT])
        out["max_tokens"] = min(int(payload.get("max_tokens") or cap), cap)
        out.setdefault("temperature", _float_setting(server_config.LLM.TEMPERATURE, 0.8))
        out.setdefault("top_p", _float_setting(server_config.LLM.TOP_P, 0.9))
        out.setdefault("presence_penalty", _float_setting(server_config.LLM.PRESENCE_PENALTY, 0.0))
        out.setdefault("frequency_penalty", _float_setting(server_config.LLM.FREQUENCY_PENALTY, 0.0))
        if out.get("stream"):
            out["stream_options"] = {"include_usage": True}
        schema = payload.get("json_schema")
        if schema:
            name = _SCHEMA_NAMES.get(purpose, "output")
            if self._schema_rung == 0:
                out["response_format"] = {"type": "json_schema",
                                          "json_schema": {"name": name, "schema": schema, "strict": True}}
            else:
                out["messages"] = _append_system_instruction(out["messages"], _schema_instruction(schema))
                if self._schema_rung == 1:
                    out["response_format"] = {"type": "json_object"}
        # 내부 표식 — 전송 전환(own_transport) 뒤 llm_handler가 같은 페이로드를 재전송할 때 purpose를 되찾는다.
        # 와이어에는 안 나간다(_post_checked가 뺀다, own_transport 경로는 complete/stream 전에 pop).
        out["_purpose"] = purpose
        return self._apply_profile(out)

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        """400의 오류 본문(param/code/message)으로 분기해 1회 재시도할 페이로드를 만든다.
        · response_format을 문제 삼으면 사다리를 한 단계 내린다(인스턴스 플래그).
        · max_tokens/샘플링을 unsupported_parameter로 거부하면 추론 모델 프로필을 켠다.
        · stream_options 거부면 빼고 재시도. 그 외(컨텍스트 초과 등)는 None — 상태를 건드리지 않는다.
        · 이미 Responses 전송으로 전환된 뒤의 오류는 어댑터(openai_responses) 몫 — chat 휴리스틱·재전환을 돌리지 않는다."""
        if self._use_responses:
            return None
        if not isinstance(err, requests.HTTPError):
            return None
        if getattr(getattr(err, "response", None), "status_code", None) != 400:
            return None
        info = _parse_error(err)
        if _tools_unsupported_on_chat_completions(info, payload):
            # "Function tools with reasoning_effort are not supported ... use /v1/responses or set reasoning_effort
            # to 'none'" — 먼저 none을 붙여 본다(gpt-5.6 계열은 이걸로 200, 2026-09-10 실측).
            if not payload.get("reasoning_effort"):
                if not self._tools_effort_none:
                    self._tools_effort_none = True
                    print("⚠️ API가 도구 호출에 reasoning_effort:none을 요구 — 붙여서 재시도(이후 tools 요청도 동일)")
                return self._apply_profile(dict(payload))
            self._switch_to_responses(info)
        if (_param_root(info) == "reasoning_effort" and info.get("code") == "unsupported_value"
                and payload.get("reasoning_effort") == "none" and payload.get("tools")):
            # none마저 거부(gpt-6-astra: 지원 목록 low/medium/high/xhigh) → 이 API에서는 도구 호출 불가
            self._tools_effort_none = False
            self._switch_to_responses(info)
        param = _unsupported_param(info)
        if param in _REASONING_PARAMS:
            if not self._reasoning_profile:
                self._reasoning_profile = True
                print(f"⚠️ API가 {param}을(를) 지원하지 않음 — 추론 모델 프로필로 전환"
                      "(max_completion_tokens·샘플링 생략, 이후 요청도 같은 프로필)")
            return self._apply_profile(dict(payload))
        if param == "stream_options":
            if not self._no_stream_options:
                self._no_stream_options = True
                print("⚠️ API가 stream_options를 지원하지 않음 — 빼고 재시도(이후 요청도 생략)")
            return self._apply_profile(dict(payload))
        if self._google and "thought_signature" in info.get("message", "").lower() and not self._dummy_thought_signature:
            self._dummy_thought_signature = True
            print("⚠️ Gemini가 서명 없는 도구 호출을 거부 — 더미 thought_signature를 붙여 재시도(이후 요청도 동일)")
            return self._apply_profile(dict(payload))
        unknown = _unknown_field(info)
        if unknown and unknown in payload and unknown != "response_format":
            # 서버가 필드 자체를 모른다(Gemini OpenAI 호환은 frequency_penalty·presence_penalty를 거부) — 그 키만 빼고
            # 재시도, 이후 요청도 생략. 추론 프로필(샘플링 전부 생략·max_completion_tokens)은 켜지 않는다.
            if unknown not in self._dropped_keys:
                self._dropped_keys.add(unknown)
                print(f"⚠️ API가 {unknown} 필드를 모름 — 빼고 재시도(이후 요청도 생략)")
            return self._apply_profile(dict(payload))
        fmt = payload.get("response_format")
        if not isinstance(fmt, dict) or not _is_schema_error(info):
            if info.get("message"):
                print(f"⚠️ API 400 (재시도 규칙 없음): {info['message'][:200]}")
            return None
        retry = dict(payload)
        if fmt.get("type") == "json_schema":
            schema = (fmt.get("json_schema") or {}).get("schema") or {}
            retry["messages"] = _append_system_instruction(retry["messages"], _schema_instruction(schema))
            retry["response_format"] = {"type": "json_object"}
            self._schema_rung = max(self._schema_rung, 1)
            print("⚠️ API가 json_schema를 거부 — json_object + 프롬프트 지시로 재시도(이후 요청도 같은 단계)")
            return retry
        if fmt.get("type") == "json_object":
            retry.pop("response_format", None)
            self._schema_rung = max(self._schema_rung, 2)
            print("⚠️ API가 json_object도 거부 — 프롬프트 지시만으로 재시도(이후 요청도 같은 단계)")
            return retry
        return None

    # ── 자동 전송 전환(2차 §3) ───────────────────────────────────────────────
    def _switch_to_responses(self, info: dict):
        """chat/completions가 도구 호출을 거부(none마저 unsupported_value) — 이 인스턴스는 Responses 전송으로 넘어간다.
        LLMSwitchTransport를 던져 llm_handler가 같은 요청을 own_transport(complete/stream)로 다시 보내게 한다."""
        import dataclasses
        from Core.llm.providers.base import LLMSwitchTransport
        from Core.llm.providers.openai_responses import OpenAIResponsesProvider   # 순환 import 회피(지연)
        self._use_responses = True
        self._responses = OpenAIResponsesProvider(preset=self.preset, base_url=self.base_url, model=self.model,
                                                  context_tokens=self._context_tokens)
        self.capabilities = dataclasses.replace(self.capabilities, own_transport=True)
        print(f"🔀 {self.model}: /v1/chat/completions가 도구 호출을 거부 — gpt-6 이상용 API(Responses)로 전환 "
              f"(API 응답: {info.get('message', '')[:120]})")
        raise LLMSwitchTransport()

    def complete(self, payload, purpose, cancel=None, timeout=None):
        """own_transport 경로 — 전송 전환(_switch_to_responses) 뒤에만 불린다. Responses 어댑터에 그대로 위임."""
        return self._responses.complete(payload, purpose, cancel, timeout)

    def stream(self, payload, purpose, cancel=None):
        """own_transport 경로 — 전송 전환 뒤에만 불린다. Responses 어댑터의 스트림 제너레이터를 그대로 돌려준다."""
        return self._responses.stream(payload, purpose, cancel)

    # ── 도달성·모델 목록 ─────────────────────────────────────────────────────
    def health(self) -> dict:
        """도달성 판정(base.health 계약) — base_url 없음/비200은 error, 키 없음·401/403은 unauthorized, 연결 실패는 down.
        관리 서버(supervisor_health)가 주기적으로 부른다."""
        if not self.base_url:
            return {"status": "error", **ui_fields("detail", "base_url 없음 — 사용자 정의 프리셋은 주소가 필요합니다")}
        if not self._key():
            return {"status": "unauthorized", **ui_fields("detail", "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요")}
        start = time.time()
        try:
            r = requests.get(self.models_url(), headers=self.headers(), timeout=HEALTH_TIMEOUT)
        except Exception as e:
            return {"status": "down", "detail": f"{type(e).__name__}: {e}"[:200]}
        latency = int((time.time() - start) * 1000)
        if r.status_code in (401, 403):
            return {"status": "unauthorized", **ui_fields("detail", "API 키 거부(HTTP {0})", r.status_code), "latency_ms": latency}
        if r.status_code != 200:
            return {"status": "error", "detail": f"HTTP {r.status_code}", "latency_ms": latency}
        return {"status": "ok", "latency_ms": latency}

    def list_models(self) -> List[str]:
        """GET /models → 모델 ID 정렬 목록. 실패는 예외 전파(연결 테스트 라우트가 사유를 보여준다)."""
        if not self.base_url:
            raise RuntimeError(ui_text("base_url 없음"))
        r = requests.get(self.models_url(), headers=self.headers(), timeout=HEALTH_TIMEOUT)
        if r.status_code in (401, 403):
            raise PermissionError(ui_text("API 키 거부(HTTP {0})", r.status_code))
        if r.status_code != 200:
            raise RuntimeError(f"HTTP {r.status_code}")
        try:
            body = r.json()
        except Exception:
            raise RuntimeError(ui_text("응답이 JSON이 아닙니다 — base_url을 확인하세요"))
        data = (body.get("data") if isinstance(body, dict) else None) or []
        return sorted(str(m.get("id")) for m in data if isinstance(m, dict) and m.get("id"))
