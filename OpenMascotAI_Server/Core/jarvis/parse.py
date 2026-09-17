# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/parse.py
# 자비스 도구 카탈로그 — 모델 출력(llama-server 응답 message)에서 도구 호출을 파싱한다.
# 진입점: jarvis/turn.py의 도구 루프가 매 LLM 호출 뒤 parse_tool_calls를 부른다. Core.jarvis 안에서 유일하게
# 다른 모듈을 import하지 않는 독립 모듈(카탈로그를 모르므로 이름 검증은 schema.validate_args 몫).
# EN: Extracts ToolCall objects from an LLM response message — native OpenAI tool_calls first, then a
#     one-shot fallback for <tool_call>{...}</tool_call> tags or a bare JSON object in content.
#     Called by the Jarvis tool loop in jarvis/turn.py.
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


def new_call_id() -> str:
    """모델이 id를 안 준 호출·클라 왕복(wire_id)에 쓸 짧은 무작위 id(8 hex). 턴 안에서만 유일하면 된다."""
    return uuid.uuid4().hex[:8]


# content 폴백용 — Qwen/Hermes 계열이 네이티브 파싱 없이 낼 때의 <tool_call>{json}</tool_call> 태그.
_TOOL_CALL_TAG = re.compile(r"<tool_call>\s*(\{.*?\})\s*</tool_call>", re.DOTALL)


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
    """{"name":..., "arguments"|"parameters": {...}} 형태의 dict 하나를 ToolCall로."""
    name = obj.get("name")
    if not isinstance(name, str) or not name:
        return None
    raw_args = obj.get("arguments", obj.get("parameters"))
    args, err = _coerce_args(raw_args)
    return ToolCall(id=call_id or new_call_id(), name=name, args=args, error=err)


def parse_tool_calls(message: Optional[dict]) -> List[ToolCall]:
    """llama-server 응답 message에서 도구 호출을 뽑는다.
    1) message.tool_calls(OpenAI 포맷, --jinja 네이티브 파싱) 우선
    2) 없으면 content의 <tool_call>{...}</tool_call> 또는 content 전체가 {"name":..,"arguments"|"parameters":..}인 경우 1회 폴백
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
