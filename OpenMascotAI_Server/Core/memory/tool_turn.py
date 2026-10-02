# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/tool_turn.py
# 자비스 턴의 도구 왕복(assistant tool_calls → tool 결과 → 마무리 본문) 직렬화·복원 — 로그 행 toolTurn 컬럼의 단일 출처.
# 쓰기: Core/jarvis/turn.py(턴 종료 시 serialize_tool_turn → common.record_log(tool_turn=)).
# 읽기: Core/memory/facts.py(pairs_to_messages(replay_tools=True)·_pair_tokens). 스펙 2026-09-24 jarvis-history-replay §3.
#
# 왜 있는가(실측 2026-09-24): 자비스 턴이 로그에 "명령 → 완료 보고 평문"으로만 남고 다음 턴 히스토리에 그 모양으로
# 되돌아오면, 모델은 그것을 본보기로 삼아 도구를 부르지 않은 채 "했어요"라고 지어낸다(20쌍에서 42 %). 학습 데이터의
# 멀티턴 446행 중 437행은 이전 명령이 assistant(tool_calls) → tool → assistant 구조로 들어가 있으므로, 히스토리도
# 같은 구조로 되살려야 한다(구조화 뷰에서 새 명령 작화 0/12).
# EN: Serialize / restore a Jarvis turn's tool round-trip (assistant tool_calls → tool results → final reply) for the
#     logs.toolTurn column, so the next Jarvis prompt can replay prior commands in the same shape as the training data
#     instead of plain "command → done" pairs that teach the model to fake completions without calling tools.
# ──────────────────────────────────────────────────────────────────────────────
import json
from typing import List, Optional, Tuple

TOOL_TURN_VERSION = 1

# 복원 시 프롬프트에 실리는 크기 상한 — 도구 결과 output·인자 문자열 값은 여기서 자른다(히스토리는 여러 턴이 쌓인다).
REPLAY_OUTPUT_CHARS = 200
REPLAY_ARG_CHARS = 120
# 한 턴에 저장하는 메시지 수 상한(max_calls 8 × (호출+결과) + 여유) — 넘으면 저장하지 않는다(평문 뷰로 폴백).
REPLAY_MAX_MESSAGES = 40
# 되살릴 때 도구 결과에서 빼는 키 — 예약형 도구의 pending·note는 그 턴에 완료를 지어내지 않게 하는 표식이라 기록에는 필요 없고,
# 학습 데이터에 한 번도 없는 키다(파인튜닝 점검, 묶음 S12). DB에는 그대로 남는다.
REPLAY_DROP_RESULT_KEYS = ("pending", "note")

_ELLIPSIS = "…"
# 파서 폴백으로 content에 새어 든 툴콜 텍스트 — 한마디로 되살리지 않는다(handler._TOOL_CALL_SENTINELS와 같은 값 — XML 꼴 포함).
_TOOL_CALL_TAGS = ("<tool_call", "<function=")


def _cut(text: str, limit: int) -> str:
    """limit 글자를 넘으면 자르고 말줄임 1자를 붙인다."""
    return text if len(text) <= limit else text[:limit] + _ELLIPSIS


def _shrink_args(arguments) -> str:
    """tool_calls.function.arguments — JSON이면 긴 문자열 값만 잘라 JSON을 유지하고, 아니면 통째로 자른다."""
    if not isinstance(arguments, str):
        arguments = json.dumps(arguments if arguments is not None else {}, ensure_ascii=False)
    try:
        obj = json.loads(arguments)
    except (TypeError, ValueError):
        return _cut(arguments, REPLAY_ARG_CHARS * 3)
    if isinstance(obj, dict):
        obj = {k: (_cut(v, REPLAY_ARG_CHARS) if isinstance(v, str) else v) for k, v in obj.items()}
    return json.dumps(obj, ensure_ascii=False)


def _shrink_tool_content(content) -> str:
    """tool 메시지 content — {"ok", "output", …} JSON이면 output만 잘라 JSON을 유지하고, 아니면 통째로 자른다."""
    text = content if isinstance(content, str) else json.dumps(content, ensure_ascii=False)
    try:
        obj = json.loads(text)
    except (TypeError, ValueError):
        return _cut(text, REPLAY_OUTPUT_CHARS)
    if isinstance(obj, dict):
        if isinstance(obj.get("output"), str):
            obj["output"] = _cut(obj["output"], REPLAY_OUTPUT_CHARS)
        return json.dumps(obj, ensure_ascii=False)
    return _cut(text, REPLAY_OUTPUT_CHARS)


def _clean_call(tc: dict) -> Optional[dict]:
    """툴콜 1건을 id·type·function만으로 — extra_content(Gemini thought_signature 등)는 버린다."""
    fn = tc.get("function") or {}
    if not isinstance(fn, dict) or not isinstance(fn.get("name"), str) or not fn["name"]:
        return None
    return {"id": str(tc.get("id") or ""), "type": "function",
            "function": {"name": fn["name"], "arguments": _shrink_args(fn.get("arguments"))}}


def _clean_say(content) -> str:
    """assistant(tool_calls)의 한마디 — 모델이 낸 평문만. <tool_call 폴백 텍스트는 그 앞까지만 남긴다."""
    if not isinstance(content, str):
        return ""
    for tag in _TOOL_CALL_TAGS:
        content = content.split(tag, 1)[0]
    return content.strip()


def serialize_tool_turn(loop_messages: List[dict], final_text: str) -> Optional[str]:
    """도구 루프가 프롬프트에 덧붙인 메시지들(assistant tool_calls·tool 결과·캡처 안내 user)과 마무리 본문을
    toolTurn JSON 문자열로. 툴콜이 하나도 없거나 상한을 넘으면 None(저장하지 않는다).

    - user 메시지(capture_screen 안내문)는 이미지를 전제하므로 뺀다 — 이미지는 되살리지 않는다.
    - assistant content는 모델이 낸 한마디만(서버가 대신 낸 TOOL_SAY는 여기 없다 — 세그먼트로만 나갔다).
    - final_text는 마지막 LLM 호출이 낸 본문만 — 로그 원문(assistant 컬럼)에는 서버 한마디가 섞여 있어 그대로 쓰면
      다음 턴에 "한마디 + 완료 보고" 형식을 모델 발화로 되살리게 된다.
    """
    out = []
    n_calls = 0
    for m in loop_messages or []:
        if not isinstance(m, dict):
            continue
        role = m.get("role")
        if role == "assistant":
            calls = [c for c in (_clean_call(tc) for tc in (m.get("tool_calls") or []) if isinstance(tc, dict)) if c]
            if not calls:
                continue
            out.append({"role": "assistant", "content": _clean_say(m.get("content")), "tool_calls": calls})
            n_calls += len(calls)
        elif role == "tool":
            out.append({"role": "tool", "tool_call_id": str(m.get("tool_call_id") or ""),
                        "content": _shrink_tool_content(m.get("content"))})
    if n_calls == 0 or len(out) > REPLAY_MAX_MESSAGES:
        return None
    return json.dumps({"v": TOOL_TURN_VERSION, "messages": out, "final": (final_text or "").strip()},
                      ensure_ascii=False)


def deserialize_tool_turn(text) -> Optional[dict]:
    """toolTurn JSON → {"messages": [...], "final": str}. 모양이 어긋나면(버전·역할·필드·툴콜 0건) None —
    호출자는 평문 쌍으로 폴백한다. DB 원문은 신뢰하지 않는다(옛 버전·손상 대비)."""
    if not isinstance(text, str) or not text.strip():
        return None
    try:
        data = json.loads(text)
    except ValueError:
        return None
    if not isinstance(data, dict) or data.get("v") != TOOL_TURN_VERSION:
        return None
    msgs = data.get("messages")
    if not isinstance(msgs, list) or not msgs or len(msgs) > REPLAY_MAX_MESSAGES:
        return None
    n_calls = 0
    for m in msgs:
        if not isinstance(m, dict):
            return None
        role = m.get("role")
        if role == "assistant":
            calls = m.get("tool_calls")
            if not isinstance(calls, list) or not calls or not isinstance(m.get("content"), str):
                return None
            for tc in calls:
                fn = tc.get("function") if isinstance(tc, dict) else None
                if (not isinstance(fn, dict) or not isinstance(fn.get("name"), str)
                        or not isinstance(fn.get("arguments"), str)):
                    return None
            n_calls += len(calls)
        elif role == "tool":
            if not isinstance(m.get("tool_call_id"), str) or not isinstance(m.get("content"), str):
                return None
        else:
            return None
    if n_calls == 0:
        return None
    final = data.get("final")
    return {"messages": msgs, "final": final if isinstance(final, str) else ""}


def _replay_tool_content(content: str) -> str:
    """되살릴 도구 결과 — JSON이면 REPLAY_DROP_RESULT_KEYS를 뺀다(키 순서 유지), 아니면 그대로."""
    try:
        obj = json.loads(content)
    except (TypeError, ValueError):
        return content
    if not isinstance(obj, dict) or not any(k in obj for k in REPLAY_DROP_RESULT_KEYS):
        return content
    return json.dumps({k: v for k, v in obj.items() if k not in REPLAY_DROP_RESULT_KEYS}, ensure_ascii=False)


def _replay_view(data: dict) -> List[dict]:
    """deserialize_tool_turn 결과의 메시지들을 프롬프트에 실을 모양으로 — 도구 결과의 pending·note를 뺀다."""
    out = []
    for m in data["messages"]:
        if m.get("role") == "tool":
            m = {**m, "content": _replay_tool_content(m.get("content") or "")}
        out.append(m)
    return out


def replay_messages(text, fallback_final: str) -> Optional[List[dict]]:
    """프롬프트에 되살릴 메시지들 — [assistant(tool_calls), tool, …, assistant(final)]. 저장된 final이 비면
    fallback_final(로그 assistant 원문에서 요약 줄을 걷어낸 것)을 쓴다. 되살릴 수 없으면 None. 도구 결과의 pending·note는 뺀다."""
    data = deserialize_tool_turn(text)
    if data is None:
        return None
    final = data["final"] or (fallback_final or "")
    return [*_replay_view(data), {"role": "assistant", "content": final}]


def call_names(data: dict) -> List[str]:
    """deserialize_tool_turn 결과의 툴콜 이름(순서대로) — 자비스 뷰 정리(facts.replay_keep)가 이번 턴 도구 목록과 맞춰 본다."""
    return [tc["function"]["name"] for m in data["messages"] for tc in (m.get("tool_calls") or [])]


def call_results(data: dict) -> List[Tuple[str, bool]]:
    """deserialize_tool_turn 결과의 도구 결과를 [(도구 이름, 성공 여부)]로 — 결과의 tool_call_id로 호출 이름을 찾고, 못 찾으면 호출
    순서로 맞춘다. 결과를 JSON으로 읽지 못하면 실패로 센다. 자비스 뷰 정리(facts.replay_keep)의 도구 뒤 2차 검사가 쓴다(묶음 S13)."""
    by_id = {}
    order = []
    for m in data["messages"]:
        for tc in m.get("tool_calls") or []:
            name = tc["function"]["name"]
            order.append(name)
            by_id.setdefault(str(tc.get("id") or ""), name)
    out = []
    for i, m in enumerate(mm for mm in data["messages"] if mm.get("role") == "tool"):
        call_id = str(m.get("tool_call_id") or "")
        name = by_id.get(call_id) if call_id else None
        if name is None:
            name = order[i] if i < len(order) else ""
        try:
            obj = json.loads(m.get("content") or "")
        except (TypeError, ValueError):
            obj = None
        out.append((name, bool(isinstance(obj, dict) and obj.get("ok"))))
    return out


def failure_errors(data: dict) -> Optional[List[str]]:
    """도구 결과가 전부 실패면 그 오류 코드 목록, 하나라도 성공했거나 결과를 읽을 수 없으면 None."""
    errors = []
    for m in data["messages"]:
        if m.get("role") != "tool":
            continue
        try:
            obj = json.loads(m.get("content") or "")
        except (TypeError, ValueError):
            return None
        if not isinstance(obj, dict) or obj.get("ok"):
            return None
        errors.append(str(obj.get("error") or ""))
    return errors or None


def replay_tokens(text, tokenizer=None, fallback_final: str = "") -> int:
    """되살린 메시지들이 프롬프트에서 차지할 토큰 수(한마디·도구 이름·인자·결과·본문). 되살릴 수 없으면 0."""
    data = deserialize_tool_turn(text)
    if data is None:
        return 0
    from Core.memory.facts import estimate_tokens      # facts가 이 모듈을 import한다 — 순환 방지용 지연 import
    parts = []
    for m in _replay_view(data):
        parts.append(m.get("content") or "")
        for tc in m.get("tool_calls") or []:
            parts.append(tc["function"]["name"])
            parts.append(tc["function"]["arguments"])
    parts.append(data["final"] or fallback_final or "")
    return sum(estimate_tokens(p, tokenizer) for p in parts if p)
