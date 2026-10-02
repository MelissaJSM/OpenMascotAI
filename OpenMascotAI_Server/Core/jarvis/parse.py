# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/parse.py
# 자비스 도구 카탈로그 — 모델 출력(llama-server 응답 message)에서 도구 호출을 파싱한다.
# 진입점: jarvis/turn.py의 도구 루프가 매 LLM 호출 뒤 parse_tool_calls를 부른다. Core.jarvis 안에서 유일하게
# 다른 모듈을 import하지 않는 독립 모듈(카탈로그를 모르므로 이름 검증은 schema.validate_args 몫).
# 폴백은 JSON 꼴(<tool_call>{...}</tool_call>·본문 전체 JSON)과 Qwen XML 꼴(<tool_call><function=…><parameter=…>, 묶음 S12 —
# 네이티브 파싱이 실패하면 호출이 통째로 사라지고 한마디만 나가던 경로)을 읽는다. 출처는 ToolCall.source(native·json·xml).
# XML 꼴의 값은 원문 글자 그대로 둔다(묶음 S13) — 형 변환·null 빼기는 도구 스키마를 아는 schema.restore_text_args(raw=True) 몫.
# EN: Extracts ToolCall objects from an LLM response message — native OpenAI tool_calls first, then a
#     one-shot fallback for <tool_call>{...}</tool_call> tags, Qwen XML <function=...> calls or a bare JSON object
#     in content. Called by the Jarvis tool loop in jarvis/turn.py.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import json
import re
import uuid
from dataclasses import dataclass
from typing import Any, List, Optional, Tuple


@dataclass
class ToolCall:
    """모델이 낸 도구 호출 1건. id는 tool 메시지의 tool_call_id로 되먹여야 하므로 1:1로 보존한다.

    error가 채워진 호출은 실행하지 않고 그 오류를 tool 메시지로 모델에게 되돌린다(turn._dispatch_one_call).
    """
    id: str
    name: str
    args: dict
    error: Optional[str] = None   # 인자 JSON 오류 등 — 클라 왕복 없이 tool 메시지로 되돌린다
    extra: Optional[dict] = None  # 프로바이더 확장(Gemini extra_content.google.thought_signature) — 되먹임에 그대로 싣는다
    source: str = "native"        # native(네이티브 tool_calls) · json · xml(본문 폴백 — 로그에 빈도를 남긴다, 묶음 S12)


def new_call_id() -> str:
    """모델이 id를 안 준 호출·클라 왕복(wire_id)에 쓸 짧은 무작위 id(8 hex). 턴 안에서만 유일하면 된다."""
    return uuid.uuid4().hex[:8]


# content 폴백용 — Qwen/Hermes 계열이 네이티브 파싱 없이 낼 때의 <tool_call>{json}</tool_call> 태그.
_TOOL_CALL_TAG = re.compile(r"<tool_call>\s*(\{.*?\})\s*</tool_call>", re.DOTALL)
# Qwen3.5+/3.8 XML 꼴 — 채팅 템플릿이 툴콜을 이렇게 렌더한다(문자열 인자는 원문, 그 밖은 tojson).
_XML_CALL = re.compile(r"<tool_call>\s*<function=([^>\s]+)>\s*(.*?)\s*</function>\s*</tool_call>", re.DOTALL)
_XML_PARAM = re.compile(r"<parameter=([^>\s]+)>\n?(.*?)\n?</parameter>", re.DOTALL)


def _xml_value(raw: str) -> str:
    """템플릿 역변환의 값 — 원문 글자 그대로 돌려준다(묶음 S13). 템플릿은 문자열 인자를 원문으로, 그 밖(숫자·불리언·배열·객체)을
    tojson으로 싣지만 어느 쪽인지는 도구 스키마만 안다 — 여기서 JSON으로 다시 읽으면 문자열 인자의 공백·따옴표·지수 표기("1e5")가
    망가진다. 형 변환(숫자·불리언·배열 필드만)과 null 빼기는 schema.restore_text_args(raw=True)가 한다. 앞뒤 한 줄바꿈은
    _XML_PARAM이 이미 걷었다(템플릿이 넣는 것)."""
    return raw


def _xml_calls(content: str) -> List[ToolCall]:
    """본문의 XML 꼴 툴콜들 → ToolCall(source="xml")."""
    calls = []
    for m in _XML_CALL.finditer(content):
        args = {k: _xml_value(v) for k, v in _XML_PARAM.findall(m.group(2))}
        calls.append(ToolCall(id=new_call_id(), name=m.group(1), args=args, source="xml"))
    return calls


def _coerce_args(raw: Any) -> Tuple[dict, Optional[str]]:
    """arguments 필드를 dict로 정규화한다. OpenAI 포맷은 JSON 문자열, 폴백 포맷은 이미 dict일 수 있다.

    반환: (args, error). 파싱 실패·객체가 아닌 값은 빈 dict와 오류 문자열 — 호출 자체는 버리지 않고
    오류를 모델에게 되돌린다(ToolCall.error). None·빈 문자열은 인자 없음으로 본다.
    """
    if raw is None or raw == "":
        return {}, None
    if isinstance(raw, dict):
        return raw, None
    if isinstance(raw, str):
        try:
            parsed = json.loads(raw)
        except json.JSONDecodeError as e:
            return {}, f"invalid JSON arguments: {e.msg}"
        if isinstance(parsed, dict):
            return parsed, None
        return {}, "arguments must be a JSON object"
    return {}, "arguments must be a JSON object"


def _from_obj(obj: dict, call_id: Optional[str] = None) -> Optional[ToolCall]:
    """{"name":..., "arguments"|"parameters": {...}} 형태의 dict 하나를 ToolCall로(본문 JSON 폴백 — source="json")."""
    name = obj.get("name")
    if not isinstance(name, str) or not name:
        return None
    raw_args = obj.get("arguments", obj.get("parameters"))
    args, err = _coerce_args(raw_args)
    return ToolCall(id=call_id or new_call_id(), name=name, args=args, error=err, source="json")


def parse_tool_calls(message: Optional[dict]) -> List[ToolCall]:
    """llama-server 응답 message에서 도구 호출을 뽑는다.
    1) message.tool_calls(OpenAI 포맷, --jinja 네이티브 파싱) 우선
    2) 없으면 content의 <tool_call>{...}</tool_call>, Qwen XML 꼴(<tool_call><function=…>), 또는 content 전체가
       {"name":..,"arguments"|"parameters":..}인 경우 1회 폴백
    평문이면 []."""
    if not message:
        return []
    calls: List[ToolCall] = []
    native = message.get("tool_calls")
    if isinstance(native, list) and native:
        for item in native:
            if not isinstance(item, dict):
                continue
            fn = item.get("function") or {}
            if not isinstance(fn, dict):
                continue
            name = fn.get("name")
            if not isinstance(name, str) or not name:
                continue
            args, err = _coerce_args(fn.get("arguments"))
            extra = item.get("extra_content")
            calls.append(ToolCall(id=str(item.get("id") or new_call_id()), name=name, args=args, error=err,
                                  extra=extra if isinstance(extra, dict) else None))
        return calls

    content = message.get("content")
    if not isinstance(content, str) or not content.strip():
        return []
    for m in _TOOL_CALL_TAG.finditer(content):
        try:
            obj = json.loads(m.group(1))
        except json.JSONDecodeError:
            continue
        if isinstance(obj, dict):
            tc = _from_obj(obj)
            if tc: calls.append(tc)
    if calls:
        return calls
    calls = _xml_calls(content)
    if calls:
        return calls
    stripped = content.strip()
    if stripped.startswith("{") and stripped.endswith("}"):
        try:
            obj = json.loads(stripped)
        except json.JSONDecodeError:
            return []
        if isinstance(obj, dict) and isinstance(obj.get("name"), str) and ("arguments" in obj or "parameters" in obj):
            tc = _from_obj(obj)
            if tc: return [tc]
    return []
