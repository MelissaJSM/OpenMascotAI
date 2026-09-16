# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/parse.py
# 자비스 도구 카탈로그 — 모델 출력(llama-server 응답 message)에서 도구 호출을 파싱한다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import json
import re
import uuid
from dataclasses import dataclass
from typing import Any, List, Optional, Tuple


@dataclass
class ToolCall:
    id: str
    name: str
    args: dict
    error: Optional[str] = None   # 인자 JSON 오류 등 — 클라 왕복 없이 tool 메시지로 되돌린다
    extra: Optional[dict] = None  # 프로바이더 확장(Gemini extra_content.google.thought_signature) — 되먹임에 그대로 싣는다


def new_call_id() -> str:
    return uuid.uuid4().hex[:8]


_TOOL_CALL_TAG = re.compile(r"<tool_call>\s*(\{.*?\})\s*</tool_call>", re.DOTALL)


def _coerce_args(raw: Any) -> Tuple[dict, Optional[str]]:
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
