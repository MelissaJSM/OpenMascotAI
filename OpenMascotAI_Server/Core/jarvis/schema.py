# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/schema.py
# 자비스 도구 카탈로그 — 설정 반영(카테고리 허용)·OpenAI 스키마 변환·인자 검증·최종 위험 판정.
# 진입점: jarvis/turn.py(build_tools/build_web_tools로 프롬프트의 tools 배열, validate_args·risk_for·
# category_allowed로 실행 직전 판정). settings는 클라가 chat 페이로드의 jarvis 항목으로 보낸 평면 dict.
# EN: Turns the catalog into OpenAI tool JSON filtered by the per-category allow_* toggles, injects
#     user-named routines/aliases into descriptions, validates call arguments without jsonschema,
#     and computes the server-side confirm/safe grade. Used by the tool loop in jarvis/turn.py.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import copy
import hashlib
import json
from typing import Any, Dict, List, Optional

from Core.jarvis.catalog import CATALOG, CATEGORIES, DEFAULT_ALLOW, WEB_TOOL_NAMES, ToolSpec, _BY_NAME, get_tool


def _allowed_categories(settings: dict) -> set:
    """settings의 allow_<category> 토글이 켜진 카테고리 집합. 키가 없으면 DEFAULT_ALLOW(shell만 OFF)."""
    return {c for c in CATEGORIES if bool(settings.get(f"allow_{c}", DEFAULT_ALLOW[c]))}


def category_allowed(name: str, settings: Optional[dict]) -> bool:
    """도구의 카테고리가 이번 턴 설정에서 허용됐는지. 꺼진 카테고리의 도구는 애초에
    프롬프트에 없지만(build_tools), 서버 실행 도구는 왕복 없이 바로 돌기 때문에 방어적으로 한 번 더 본다."""
    spec = get_tool(name)
    if spec is None:
        return False
    return spec.category in _allowed_categories(settings or {})


def _to_openai(spec: ToolSpec) -> dict:
    """ToolSpec 하나를 OpenAI tools 항목({"type":"function","function":{...}})으로 바꾼다."""
    # LEVEL/PATH/TITLE 등은 여러 ToolSpec이 같은 dict 객체를 공유하므로 깊은 복사로 끊어준다.
    params: Dict[str, Any] = {"type": "object", "properties": copy.deepcopy(spec.parameters)}
    if spec.required:
        params["required"] = list(spec.required)
    return {"type": "function",
            "function": {"name": spec.name, "description": spec.description, "parameters": params}}


# 저장된 루틴 이름을 routine 도구 설명에 붙일 때의 상한 — 이름 10개·전체 200자(토큰 예산 보호).
ROUTINE_NAMES_MAX = 10
ROUTINE_NAMES_MAX_CHARS = 200


def saved_routine_names(settings: Optional[dict]) -> List[str]:
    """클라가 `jarvis.routines`로 실어 보낸 저장 루틴 이름(문자열만, 공백 제거, 중복 제거, 상한)."""
    return _names_from(settings, "routines")


# 설명 끝에 붙이는 (도구, 페이로드 키, 접두) — 루틴 이름·사용자 별칭(앱/사이트). 모델이 사용자가 지은 이름을
# 미리 알아야 "작업 세트 켜줘"·"그 별칭 열어줘"를 맞는 도구로 보낸다(2026-09-11 배터리·4차 스펙 §4).
_DESCRIPTION_INJECTIONS = (
    ("routine", "routines", "Saved"),
    ("launch_app", "app_aliases", "Known"),
    ("open_site", "site_aliases", "Known"),
)


def _names_from(settings: Optional[dict], key: str) -> List[str]:
    """settings[key]의 문자열 목록을 정제한다 — 공백 정리·줄바꿈 제거·중복 제거·개수/총 글자 상한.

    상한(ROUTINE_NAMES_MAX·ROUTINE_NAMES_MAX_CHARS)에 닿으면 그 뒤 항목은 버린다(설명이 토큰 예산을 먹지 않게).
    """
    raw = (settings or {}).get(key)
    if not isinstance(raw, list):
        return []
    out: List[str] = []
    total = 0
    for item in raw:
        if not isinstance(item, str):
            continue
        name = item.strip().replace("\n", " ")
        if not name or name in out:
            continue
        if len(out) >= ROUTINE_NAMES_MAX or total + len(name) > ROUTINE_NAMES_MAX_CHARS:
            break
        out.append(name)
        total += len(name)
    return out


def build_tools(settings: Optional[dict]) -> List[dict]:
    """jarvis 설정(평면 dict)의 allow_* 토글로 카탈로그를 걸러 OpenAI tools 배열을 만든다.
    저장된 루틴 이름(`routines`)이 오면 routine 도구 설명 끝에 "Saved: a, b"를 붙인다 — 모델이 이름을 모르면
    "작업 세트 켜줘"를 다른 도구로 오해한다(2026-09-11 배터리 실측, LoRA ON/OFF 모두)."""
    settings = settings or {}
    allowed = _allowed_categories(settings)
    injections = {tool: (label, _names_from(settings, key)) for tool, key, label in _DESCRIPTION_INJECTIONS}
    tools = []
    for s in CATALOG:
        if s.category not in allowed:
            continue
        t = _to_openai(s)
        label, names = injections.get(s.name, (None, []))
        if names:
            t["function"]["description"] = s.description + f". {label}: " + ", ".join(names)
        tools.append(t)
    return tools


def build_web_tools() -> List[dict]:
    """일반 채팅용 OpenAI tools 배열 — web_search·read_webpage만. 자비스 카테고리 토글과 무관하다.
    정의 JSON은 build_tools와 같은 _to_openai를 거치므로 데이터셋의 도구 정의와 바이트 단위로 같다."""
    return [_to_openai(_BY_NAME[name]) for name in WEB_TOOL_NAMES]


def tools_signature(tools: Optional[List[dict]]) -> str:
    """tools 배열의 짧은 서명(sha1 앞 16자) — 도구 구성이 같으면 같다. 프롬프트 뷰 시작점을 도구 구성별로 따로 기억하는
    키로 쓴다(memory.fetch_chat_context view_key, 보고서 P1). 빈 목록이면 빈 문자열."""
    if not tools:
        return ""
    text = json.dumps(tools, ensure_ascii=False, sort_keys=True)
    return hashlib.sha1(text.encode("utf-8")).hexdigest()[:16]


def risk_for(name: str, args: Optional[dict], settings: Optional[dict]) -> str:
    """서버 측 기본 위험등급. 클라이언트는 이 값과 자기 설정을 다시 대조해 최종 판정한다(스펙 §5).

    - 그룹이 없으면 safe.
    - powershell 그룹은 confirm_master와 무관하게 confirm_powershell(기본 True)만 본다.
    - 나머지 그룹은 confirm_master(기본 True)가 꺼져 있으면 safe, 켜져 있으면 confirm_<group>(기본 True).
    인자는 validate_args를 통과한 값이어야 한다(불리언은 실제 bool만 인정).
    """
    settings = settings or {}
    args = args if isinstance(args, dict) else {}
    spec = get_tool(name)
    if spec is None:
        return "safe"
    group = spec.risk_group
    if spec.dynamic_risk is not None:
        group = spec.dynamic_risk(args) or group
    if group is None:
        return "safe"
    # powershell(임의 코드 실행)·app_exit(앱 종료·재시작, 되돌릴 수 없음)은
    # confirm_master 를 꺼도 각자의 토글만 본다.
    if group in ("powershell", "app_exit"):
        return "confirm" if bool(settings.get(f"confirm_{group}", True)) else "safe"
    if not bool(settings.get("confirm_master", True)):
        return "safe"
    return "confirm" if bool(settings.get(f"confirm_{group}", True)) else "safe"


def _type_ok(value: Any, schema: dict) -> bool:
    """값이 스키마 type과 맞는지. bool은 int의 하위형이라 integer/number에서 명시적으로 배제하고,
    integer는 3.0 같은 정수값 float도 받는다(모델이 숫자를 float로 내는 경우). 모르는 type은 통과."""
    t = schema.get("type")
    if t == "string":
        return isinstance(value, str)
    if t == "boolean":
        return isinstance(value, bool)
    if t == "integer":
        if isinstance(value, bool):
            return False
        return isinstance(value, int) or (isinstance(value, float) and value.is_integer())
    if t == "number":
        return isinstance(value, (int, float)) and not isinstance(value, bool)
    if t == "array":
        if not isinstance(value, list):
            return False
        item_schema = schema.get("items") or {}
        return all(_type_ok(v, item_schema) for v in value) if item_schema else True
    return True


def validate_args(name: str, args: Any) -> Optional[str]:
    """카탈로그 스키마로 인자를 가볍게 검증한다. 문제 없으면 None, 있으면 에러 문자열.
    (jsonschema 의존 없이 type/required/enum/min/max만 본다 — 클라 왕복 전에 명백한 오류를 걸러낸다)"""
    spec = get_tool(name)
    if spec is None:
        return f"unknown_tool: {name}"
    if not isinstance(args, dict):
        return "args must be an object"
    for req in spec.required:
        if req not in args or args[req] is None:
            return f"missing required argument: {req}"
    for key, value in args.items():
        schema = spec.parameters.get(key)
        if schema is None or value is None:
            continue  # 모르는 인자는 무시(모델이 덧붙인 잡음), None은 미지정으로 취급
        if not _type_ok(value, schema):
            return f"argument '{key}' has wrong type (expected {schema.get('type')})"
        if "enum" in schema and value not in schema["enum"]:
            return f"argument '{key}' not in enum {schema['enum']}"
        if isinstance(value, (int, float)) and not isinstance(value, bool):
            if "minimum" in schema and value < schema["minimum"]:
                return f"argument '{key}' below minimum {schema['minimum']}"
            if "maximum" in schema and value > schema["maximum"]:
                return f"argument '{key}' above maximum {schema['maximum']}"
    return None
