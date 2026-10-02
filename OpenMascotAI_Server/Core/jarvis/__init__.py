# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/
# 자비스 모드 — 도구 카탈로그(단일 출처)·위험등급·스키마/검증·툴콜 파싱·안내 문구·왕복 대기표.
# 호출부는 `import Core.jarvis as jt` 또는 `from Core.jarvis import build_tools` 형태로 쓴다.
# 의존 방향: risk(아무것도 import 안 함) ← catalog(risk의 동적 위험 함수를 import) ←
# schema(catalog을 import) / say(catalog의 get_tool·claims를 import). parse·claims는 독립적이다.
# 도구별 서버 몫은 turn.py가 직접 부르는 하위 모듈로 둔다(이 파사드에서 다시 내보내지 않는다): file_view(view_file 문서
# 추출·첨부 안내, 보고서 F21)·routine_schedule(알람·리마인더 routine 판정, F20). 기억 도구 본체는 Core/memory/fact_tools.
# 진입점: handlers/chat.py·jarvis/turn.py(도구 루프)·llm/prompts.py(도구 정의)·memory/facts.py(TOOL_SUMMARY_PREFIX).
# EN: Package facade for Jarvis-mode tooling — re-exports the tool catalog, risk grading, schema/validation,
#     tool-call parsing, pre-execution "say" phrases and the round-trip waiter. Consumers import this
#     package (as jt / jarvis_tools) rather than the submodules.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

from Core.jarvis.catalog import (
    CATALOG,
    CATEGORIES,
    DEFAULT_ALLOW,
    LEVEL,
    MAX_OUTPUT_CHARS,
    RISK_GROUPS,
    ROUTINE_MAX_STEPS,
    SERVER_TOOLS,
    WEB_TOOL_NAMES,
    ToolSpec,
    get_tool,
)
from Core.jarvis.parse import ToolCall, new_call_id, parse_tool_calls
from Core.jarvis.say import (
    DEFAULT_SAY,
    EMPTY_FINAL_DONE,
    EMPTY_FINAL_FAILED,
    GENERIC_SAY,
    SAY_MAX_CHARS,
    TOOL_SAY,
    TOOL_SUMMARY_PREFIX,
    default_say,
    empty_final_reply,
    estimate_tools_tokens,
    format_args,
    summarize_calls,
)
from Core.jarvis.schema import (
    ROUTINE_NAMES_MAX,
    build_tools,
    build_web_tools,
    category_allowed,
    restore_text_args,
    risk_for,
    saved_routine_names,
    supported_client_tools,
    tools_signature,
    validate_args,
)

__all__ = [
    "CATALOG",
    "CATEGORIES",
    "DEFAULT_ALLOW",
    "DEFAULT_SAY",
    "EMPTY_FINAL_DONE",
    "EMPTY_FINAL_FAILED",
    "GENERIC_SAY",
    "LEVEL",
    "MAX_OUTPUT_CHARS",
    "RISK_GROUPS",
    "ROUTINE_MAX_STEPS",
    "ROUTINE_NAMES_MAX",
    "SAY_MAX_CHARS",
    "SERVER_TOOLS",
    "TOOL_SAY",
    "TOOL_SUMMARY_PREFIX",
    "ToolCall",
    "ToolSpec",
    "WEB_TOOL_NAMES",
    "build_tools",
    "build_web_tools",
    "category_allowed",
    "default_say",
    "empty_final_reply",
    "estimate_tools_tokens",
    "format_args",
    "get_tool",
    "new_call_id",
    "parse_tool_calls",
    "restore_text_args",
    "risk_for",
    "saved_routine_names",
    "summarize_calls",
    "supported_client_tools",
    "tools_signature",
    "validate_args",
]
