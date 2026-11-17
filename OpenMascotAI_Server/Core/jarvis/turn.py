# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/turn.py
# 자비스 모드 — 도구 왕복 루프(도구 배치 처리·클라 왕복·서버 실행 도구·비스트리밍/스트리밍 턴).
# 일반 채팅(자비스 OFF)도 web_only 턴으로 같은 루프를 탄다(스펙 2026-09-02 §2-1).
# chat.py의 handle_chat → _handle_chat_body가 _run_jarvis_chat[_streaming]을 부른다.
# 짝 파일: jarvis/tool_waiter.py(클라 왕복 대기)·llm/handler.py(run/stream_jarvis_turn)·
# server/handlers/segment_stream.py(SegmentEmitter)·llm/web_tools.py(서버 실행 도구 본체)·
# memory/tool_turn.py(턴의 도구 왕복을 로그 행 toolTurn으로 저장 — 다음 자비스 턴 히스토리 복원, 스펙 2026-09-24).
# tool_request는 턴을 연 클라 req_id(있을 때만)와 턴 안 순번 seq를, status(tool_running)는 같은 req_id를 싣는다(보안 S14,
# _TurnTag) — 클라 ChatTurnLedger가 대기·재생 중인 chat 턴과 대조한다. 조용한 모드(tts:false)는 방출기가 합성만 건너뛴다.
# 서버 실행: 웹 도구·기억 도구(memory/fact_tools, 보고서 F19)·문서 보기(view_file PDF·DOCX — jarvis/file_view, F21, 같은 PC
# 접속만). view_file 이미지는 클라에 첨부를 요청해 capture_screen처럼 다음 호출에 붙이고, 구 클라는 사람 말로 안내한다.
# 알람·리마인더의 routine 인자는 내보내기 전에 jarvis/routine_schedule이 판정한다(F20 — 확인 단계·판정 불가면 거부).
# 묶음 S12: 자비스 턴의 첫 답이 도구 없이 완료·약속·거절로 끝나면 허위 완료 가드(jarvis/done_guard)가 그 답을 버리고 도구를
# 강제해 한 번 다시 부른다. 자비스 턴 온도는 server_config.LLM.JARVIS_TEMPERATURE(일반 채팅 web_only 턴은 기동 온도 그대로).
# 묶음 S13: 강제 재시도 결과는 요청 대상 도구만 받고(받지 않으면 첫 답 + 꼬리), 클라 supported_tools에 대상 도구가 하나도 없으면
# 강제하지 않고 기기 거절 답으로 마무리하며, 도구가 돈 뒤 마무리 답이 행동 없이 완료를 말하면 꼬리를 붙인다(재시도 없음).
# 비스트리밍 경로도 글자로 남은 툴콜은 말한 부분만 내보낸다(스트리밍이 센티널부터 내보내지 않는 것과 같게).
# 본문 폴백으로 읽은 툴콜(JSON·Qwen XML 꼴)은 문자열 인자를 되돌리고 로그에 "fallback-parsed"로 남긴다.
# EN: Jarvis-mode tool loop — batches tool calls, round-trips client-executed tools, runs server tools,
#     and drives both streaming and non-streaming turns. Entered from handlers/chat.py; plain chat
#     (Jarvis OFF) reuses the same loop in web_only mode with only web_search/read_webpage. Each turn's
#     tool round-trip is persisted (memory/tool_turn) so later Jarvis prompts replay it in training shape.
#     tool_request frames carry the client's req_id (when present) and a per-turn seq for the client's turn check.
#     Memory tools and view_file documents run on the server; view_file images are attached by the client; routine
#     arguments on alarms/reminders pass the routine_schedule gate before reaching the client.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import functools
import json
import logging
import queue
import threading
from dataclasses import dataclass, field
from types import SimpleNamespace

from fastapi import WebSocket

import Core.jarvis as jarvis_tools
import Core.llm.context_guard as context_guard
import Core.llm.handler as llm_handler
import Core.llm.payload as llm_payload
import Core.llm.prompts as llm_prompts
import Core.memory.facts as memory
import Core.memory.fact_tools as fact_tools
import Core.memory.tool_turn as tool_turn_codec
import Core.llm.web_tools as web_tools
from Core.emotion import analyzer
from Core.jarvis import calc, file_view, repeat_guard, routine_schedule
from Core.llm.sentence_splitter import SentenceSplitter
from Core.db.sql import DatabaseManager
from Core.runtime import access_guard
import Core.speech.audio_store as audio_store
import Core.runtime.server_config as server_config
from Core.jarvis import claims, done_guard
from Core.server.handlers import chat_support as cs
from Core.server.handlers import common
from Core.server.stream_session import stream_sessions
from Core.server.handlers.segment_stream import SegmentEmitter, CANCELLED_LOG_MARKER
from Core.jarvis.tool_waiter import ToolTurnPreempted, tool_waiter

logger = logging.getLogger("server.handlers")

# 실행 예산(max_calls)을 넘겨 클라 왕복 없이 되돌리는 호출의 오류 코드.
_BUDGET_ERROR = "call_budget_exceeded"

# 도구는 돌았는데 모델이 마무리 문장을 비워 보냈을 때 대신 말할 문장 — 성공한 행동 도구가 있을 때. 조회만 성공했거나 아무것도
# 성공하지 않았으면 조회 결과 요약·실패 보고로 바꾼다(_empty_final_text — 묶음 S13 후속, 문구는 say.py).
_EMPTY_FINAL_FALLBACK = jarvis_tools.EMPTY_FINAL_DONE

# 일반 채팅(web_only)판 — 한 일이 '검색'뿐이라 "작업을 처리했어요"는 어색하다.
_EMPTY_FINAL_FALLBACK_WEB = "찾아본 내용을 정리하지 못했어요. 다시 한번 물어봐 주세요."

# web_only 턴에서 프롬프트에 없는 클라 실행 도구를 모델이 지어냈을 때 되돌리는 오류 코드 —
# tool_request를 내보내지 않으므로 환각 호출이 말풍선(한마디)이나 클라 실행으로 새지 않는다.
_TOOL_NOT_AVAILABLE = "tool_not_available"

# 클라이언트가 보낸 대기 시간의 허용 범위(초) — 0에 가까운 값은 도구가 시작도 못 하고,
# 너무 큰 값은 연결을 무한정 붙잡는다.
_TOOL_TIMEOUT_RANGE = (1.0, 300.0)
_CONFIRM_WAIT_RANGE = (0.0, 300.0)

# 클라 UI/왕복 지연 — 클라가 자기 예산을 다 쓰고 보낸 결과가 버려지지 않게, 서버는
# 클라보다 이 만큼 더 기다린 뒤에 타임아웃 처리한다.
_ROUNDTRIP_SLACK_SEC = 3.0

# 도구 대기 중 클라 스트리밍 타이머(SegmentWaitTimeoutSec 30s)가 조기 발화하지 않도록
# 재송신하는 tool_running 하트비트 주기 — 클라는 수신 시각으로 대기 기준을 미룬다(게이트 §4).
_TOOL_RUNNING_HEARTBEAT_SEC = 10.0

# 서버 실행 도구(web_search·read_webpage)가 도는 동안 cancel_ev를 살피는 폴링 주기 — 선점·취소 시
# 워커 스레드는 그대로 두고(HTTP 자체 타임아웃으로 소멸) 턴만 즉시 돌아온다(스펙 2026-09-02 S5).
_SERVER_TOOL_POLL_SEC = 0.25

# 일반 채팅(자비스 OFF) 도구 루프의 실행 예산 — 검색 → 페이지 읽기 → 추가 검색이면 충분(스펙 §2-1).
_WEB_CHAT_MAX_CALLS = 3


class _TurnTag:
    """한 턴의 도구 신호 표식(보안 S14) — 턴을 연 클라 요청 ID(chat의 req_id, 서버 turn_id가 아니다)와 tool_request 순번
    (seq, 0부터 턴 전체에서 이어진다). 클라 ChatTurnLedger.AcceptsToolSignal이 req_id를 대기·재생 중인 턴과 대조한다.
    req_id가 비면(구 클라·선톡 턴) 프레임에 싣지 않는다 — 클라는 구 서버처럼 대기 턴 유무만 본다.
    external_read는 이 턴에 바깥 글·그림을 읽었는가(웹·문서·화면·파일 본문 — _EXTERNAL_READ_TOOLS)다. 세워지면 같은 턴의
    remember_fact를 거부한다(읽은 글이 기억을 심지 못하게, 클라 K5 부록 S13 읽기 표식과 같은 취지). 턴마다 새 표식이라 다음 턴은 맑다.
    user_text는 이 턴의 사용자 발화 원문이다(턴 루프가 싣는다 — 없으면 빈 글). 도구 관문(_precheck)이 인자를 사용자가 한 말과 견줄 때 쓴다
    (repeat_guard — 말한 요일과 다른 요일 반복, 점검 2026-11-17 T3)."""
    __slots__ = ("req_id", "_next_seq", "external_read", "user_text")

    def __init__(self, req_id=""):
        """req_id: 클라가 chat에 실어 보낸 요청 ID(없으면 빈 문자열)."""
        self.req_id = str(req_id or "")
        self._next_seq = 0
        self.external_read = False
        self.user_text = ""

    def take_seq(self) -> int:
        """이번 tool_request의 순번을 받고 다음 순번으로 넘긴다."""
        seq = self._next_seq
        self._next_seq += 1
        return seq

    def stamp(self, frame: dict) -> dict:
        """req_id가 있으면 프레임에 싣고 그 프레임을 돌려준다(추가 필드 — 구 클라는 무시한다)."""
        if self.req_id:
            frame["req_id"] = self.req_id
        return frame


def _tool_message(call_id: str, payload: dict) -> dict:
    """도구 결과 1건을 OpenAI tool 메시지로. 내용은 항상 JSON 문자열."""
    return {"role": "tool", "tool_call_id": call_id,
            "content": json.dumps(payload, ensure_ascii=False)}


def _tool_payloads(msgs) -> list:
    """도구 왕복 메시지에서 tool 결과 내용(dict)만 순서대로 — executed와 1:1이다(_dispatch_one_call은 호출마다 둘을 하나씩 남긴다).
    읽지 못한 내용은 빈 dict."""
    out = []
    for m in msgs or ():
        if not isinstance(m, dict) or m.get("role") != "tool":
            continue
        try:
            payload = json.loads(m.get("content") or "")
        except (TypeError, ValueError):
            payload = {}
        out.append(payload if isinstance(payload, dict) else {})
    return out


def _recent_requests(pairs) -> list:
    """앞 사용자 발화(최근 것부터)와 그 왕복에 성공한 행동 도구가 있었는지 — [(발화, 성공)]. 관찰·알림이 먼저 건넨 말은 뺀다.
    허위 완료 가드가 대상 없는 재시도 말("다시 해 줘")의 대상을 잇고(G41), 성공한 일의 반복이면 되풀이 말을 완료 주장으로 보지 않는다(G43).
    pairs는 뷰가 아니라 기록 위생 전의 DB 창 쌍(fetch_chat_context의 view_info["window_pairs"])이다(G47 — 뷰는 메시지 꼴이라 발화 칸이
    없어 늘 비었고, 위생이 지금 쓸 수 있는 도구의 평문 거절 쌍을 빼면 앞 요청도 사라졌다. 실서버 F 재측정)."""
    out = []
    for pair in reversed(list(pairs or [])):
        user = pair.get("user")
        if not user or user == memory.BACKGROUND_EVENT_USER:
            continue
        data = tool_turn_codec.deserialize_tool_turn(pair.get("toolTurn"))
        results = tool_turn_codec.call_results(data) if data else []
        out.append((user, any(ok and not claims.is_query_tool(name) for name, ok in results)))
    return out


def _offered_minus_refused(ctx, guard, calls):
    """이번 배치의 offered — 기기 막힘 턴에서 트리거 낱말이 없는 클라 도구 호출(guard.blocked_calls)은 목록 밖으로 돌려
    tool_not_available로 되돌린다(G41 — 같은 배치의 트리거 있는 호출·서버 실행 호출은 그대로 돈다)."""
    refused = {call.name for call in guard.blocked_calls(calls, _runs_on_server)}
    if not refused:
        return ctx.replay_names
    logger.info(f"[JARVIS] 이 기기에 요청 대상 도구가 없어 트리거 낱말이 없는 클라 도구 호출을 되돌립니다: {sorted(refused)}")
    base = ctx.replay_names if ctx.replay_names is not None else {t["function"]["name"] for t in ctx.tools or []}
    return set(base) - refused


def _empty_final_text(ctx, executed, msgs) -> str:
    """도구는 돌았는데 마무리 문장이 비었을 때 대신 할 말 — 일반 채팅(web_only)은 검색 문구, 자비스는 이번 턴 결과로 고른다(묶음 S13
    후속): 성공한 행동 도구가 있으면 종전 문구, 조회만 성공했으면 조회 결과 요약, 아무것도 성공하지 않았으면 실패 보고 + 첫 실패 사유.
    전에는 전부 실패해도 "요청하신 작업을 처리했어요."였다. 바깥 글을 들여오는 읽기(_EXTERNAL_READ_TOOLS)의 결과는 소리 내어 읽지 않는다."""
    if ctx.web_only:
        return _EMPTY_FINAL_FALLBACK_WEB
    return jarvis_tools.empty_final_reply(executed, _tool_payloads(msgs), unspoken=_EXTERNAL_READ_TOOLS)


# 본문에 글자로 새어 든 툴콜의 시작 표지(handler._TOOL_CALL_SENTINELS와 같은 값) — 한마디·되먹임 본문은 그 앞까지만 쓴다.
_TEXT_CALL_TAGS = ("<tool_call", "<function=")


# tool_request 한마디(say)의 글자 상한 — 아직 말로 나가지 않은 한마디를 클라가 실행 전에 말한다
_SAY_LIMIT = 60


# 사용자 메시지 래퍼(llm.prompts._build_chat_messages와 같은 꼴) — 강제 재시도의 직전 요청 안내를 [참고 정보]에 넣는다(G49)
_REFERENCE_HEAD = "[참고 정보]\n"  # loc-ignore — LLM 프롬프트 래퍼
_USER_HEAD = "[사용자 메시지]\n"  # loc-ignore — LLM 프롬프트 래퍼


def _with_request_hint(content: str, hint: str) -> str:
    """사용자 메시지 본문의 [참고 정보] 첫 줄 뒤에 hint를 한 줄로 넣는다 — 래퍼가 없으면 [참고 정보]·[사용자 메시지]로 감싼다."""
    if content.startswith(_REFERENCE_HEAD):
        head, sep, rest = content.partition("\n\n")
        if sep:
            return f"{head}\n{hint}{sep}{rest}"
    return f"{_REFERENCE_HEAD}{hint}\n\n{_USER_HEAD}{content}"


def _add_request_hint(ctx, guard) -> None:
    """강제 재시도 직전(G49) — 재시도 말이 이은 앞 요청이 프롬프트에 없으면(평문 거절 쌍을 기록 위생이 뺐거나 뷰 밖) 이번 사용자
    메시지의 [참고 정보]에 그 요청을 알린다(done_guard.RETRY_REQUEST_HINT). 로컬 Qwen 템플릿은 맨 앞이 아닌 system 메시지를 받지 않아
    (raise_exception) system 메시지로 끼우지 않는다. ctx.messages에만 넣어 이 턴의 남은 호출이 보고, 기록(toolTurn·로그)에는 남지 않는다."""
    request = guard.inherited_request
    users = [i for i, m in enumerate(ctx.messages) if m.get("role") == "user"]
    if not request or not users or not guard.armed or guard.device_blocked:
        return          # 가드가 꺼진 턴(web_only)·이 기기가 못 하는 요청에는 "도구를 호출해야" 한다고 알리지 않는다
    if any(str(ctx.messages[i].get("content") or "").strip() == request.strip() for i in users[:-1]):
        return          # 앞 요청이 뷰에 있다 — 모델이 이미 본다
    last = ctx.messages[users[-1]]
    hint = done_guard.RETRY_REQUEST_HINT.format(request=request)
    if not isinstance(last.get("content"), str) or hint in last["content"]:
        return          # 첫 호출에 이미 넣었다(G50) — 강제 재시도에 또 넣지 않는다
    ctx.messages[users[-1]] = {**last, "content": _with_request_hint(last["content"], hint)}
    logger.info("[JARVIS] 이은 앞 요청이 프롬프트에 없어 직전 요청을 알립니다")


def _previous_answer(pairs) -> str:
    """직전 주고받음의 답(말로 나간 글) — 로그 꼬리 줄([도구] 요약·허위 완료 표시·재생 중단 표식)은 뺀다. 말 되풀이 요청이 도구 없이
    답 글을 내지 않으면 이 글을 그대로 되풀이한다(G50). 관찰·알림이 먼저 건넨 말도 직전 답이다."""
    for pair in reversed(list(pairs or [])):
        lines = memory.strip_tool_summary(pair.get("assistant") or "").splitlines()
        kept = [x.strip() for x in lines if x.strip() and x.strip() != done_guard.NOT_EXECUTED_NOTE
                and not x.strip().startswith(memory.CANCELLED_MARKER_PREFIX)]
        if kept:
            return " ".join(kept)
    return ""


def _drop_repeat_actions(calls, repeat_turn: bool) -> list:
    """말 되풀이 요청 턴(G50)이면 클라 행동 도구 호출을 뺀다 — 서버 실행 호출·조회 도구는 부작용이 없어 남긴다."""
    if not repeat_turn:
        return calls
    return [c for c in calls if _runs_on_server(c) or claims.is_query_tool(c.name)]


def _restored_first(guard, first_reply, misfired: bool):
    """강제 재시도 결과를 쓰지 않을 때의 비스트리밍 마무리 — (말할 글, 꼬리를 붙일까). 첫 답이 완료·약속·글자 툴콜이면 꼬리. 이은 요청의
    대상 밖 도구를 막고 다시 부른 턴(G49)은 요청한 일이 안 된 것이라 늘 꼬리, 말할 글이 없으면 실패 보고(EMPTY_FINAL_FAILED)."""
    text = _spoken_part(first_reply)
    if misfired and not text:
        return jarvis_tools.EMPTY_FINAL_FAILED, False
    return text, misfired or guard.note_on_restore(first_reply)


def _spoken_part(content) -> str:
    """모델 본문에서 말로 낼 부분 — 글자로 쓴 툴콜(본문 폴백으로 읽은 JSON·XML 꼴)은 그 앞까지만(묶음 S12)."""
    text = content if isinstance(content, str) else ""
    for tag in _TEXT_CALL_TAGS:
        text = text.split(tag, 1)[0]
    return text.strip()


def _parse_calls(msg: dict, use_tools) -> list:
    """이번 LLM 호출의 툴콜. 본문 폴백(json·xml 꼴)으로 읽은 호출은 인자를 도구 스키마에 맞추고(schema.restore_text_args — XML 꼴은
    원문 글자에서 숫자·불리언 필드만 변환, null은 뺀다, 묶음 S13) 출처를 로그에 남긴다 — 빈도를 재려고(묶음 S12, "fallback-parsed").
    tools 없이 부른 마무리 호출이면 []."""
    if not use_tools:
        return []
    calls = jarvis_tools.parse_tool_calls(msg)
    for call in calls:
        if call.source != "native":
            call.args = jarvis_tools.restore_text_args(call.name, call.args, raw=call.source == "xml")
            logger.info(f"[JARVIS] fallback-parsed tool call ({call.source}): {call.name}")
    return calls


def _llm_options(ctx, force_tools: bool = False, use_think: bool = False, streaming: bool = True) -> dict:
    """이번 LLM 호출에만 얹는 선택 인자 — 자비스 턴 온도(server_config.LLM.JARVIS_TEMPERATURE, 기본 0.7·web_only 턴 제외, 묶음 S13)와
    허위 완료 가드 재시도의 도구 강제(tool_choice=required)·생성 상한(G44 — 생각 모드면 생각 예산만큼 더하거나 풀기, G45 —
    반복 감지가 없는 비스트리밍(streaming=False) 생각 모드는 기본 생각 예산으로 고정 상한, G46).
    온도가 None이고 강제가 아니면 키를 넣지 않는다(기동값·auto)."""
    opts = {}
    temperature = getattr(server_config.LLM, "JARVIS_TEMPERATURE", None)
    if temperature is not None and not ctx.web_only:
        opts["temperature"] = float(temperature)
    if force_tools:
        opts["tool_choice"] = "required"
        # 생성 상한은 로컬 llama-server만 — required에서 도구를 안 부르면 끝나지 않는다(G44 실서버 실측). API 모드는 어댑터가 도구 강제를
        # 자체로 처리하고(any·auto+끝 지시), 생각 블록이 응답 한도를 함께 쓰는 모델이 많아 작은 상한은 툴콜을 막는다.
        cap = getattr(server_config.LLM, "JARVIS_FORCED_RETRY_MAX_TOKENS", None)
        if use_think and cap:
            # 생각 토큰이 같은 한도를 쓴다(G45) — 생각 예산이 있으면 그만큼 더하고, 없으면 스트리밍은 상한을 풀고 반복 감지·RetryBuffer에
            # 맡기며, 비스트리밍(반복 감지가 없다)은 기본 생각 예산으로 넉넉한 고정 상한(G46)
            budget = getattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_BUDGET", None)
            if not budget and not streaming:
                budget = getattr(server_config.LLM, "JARVIS_FORCED_RETRY_THINK_FALLBACK", None)
            cap = int(cap) + int(budget) if budget else None
        if cap and not server_config.is_api_mode():
            opts["max_response_tokens"] = int(cap)
    return opts


def _assistant_tool_calls_message(msg: dict, calls: list, content=None) -> dict:
    """모델이 낸 툴콜을 되먹일 assistant 메시지. 원본 message dict는 재사용하지 않는다 —
    reasoning_content 등 llama-server 확장 필드를 다시 올려보내면 템플릿이 깨질 수 있다.
    본문은 말한 부분만 — 글자로 쓴 툴콜이 tool_calls와 겹쳐 두 번 렌더되지 않게(_spoken_part). content를 주면 그 글(수용된 강제
    재시도의 정화한 한마디, G47 — 실행 전 완료 주장·태그 조각이 다음 호출과 기록에 남지 않게)."""
    content = _spoken_part((msg or {}).get("content")) if content is None else content
    out = []
    for c in calls:
        item = {"id": c.id, "type": "function",
                "function": {"name": c.name, "arguments": json.dumps(c.args, ensure_ascii=False)}}
        if c.extra:
            # Gemini 3의 thought_signature 등 — 프로바이더가 Google 엔드포인트가 아니면 transform_payload에서 뺀다
            item["extra_content"] = c.extra
        out.append(item)
    return {"role": "assistant", "content": content, "tool_calls": out}


# 예약형 도구 — 결과가 '앞으로 일어날 약속'이라 모델이 완료로 각색하기 쉽다.
# 실측(2026-08-26): set_timer가 "10초 뒤에 알려드릴게요"를 돌려줬는데 만료 5초 전에
# "[알람] 띠링! 10초 끝났어요!"라고 응답했다. 시스템 프롬프트 지시(JARVIS_SYSTEM_ADDENDUM)만으로도
# 깨끗한 히스토리에서는 잡히지만, 한 번 지어내면 그 응답이 로그→히스토리로 돌아 재발을 부른다.
# 그래서 생성 지점 바로 옆인 도구 결과에도 못을 박는다.
_SCHEDULED_TOOLS = frozenset({"set_timer", "set_alarm", "add_reminder"})
_PENDING_NOTE = "예약만 됐다. 아직 실행되지 않았으니 완료·알림을 지어내지 말 것. 결과는 때가 되면 따로 온다."


def _is_scheduled(name: str, args: dict) -> bool:
    """결과가 '앞으로 일어날 약속'인 호출인가.

    power는 이름만으로는 알 수 없다 — delay_sec>0이면 예약 종료(shutdown /t)라 아직 아무 일도
    일어나지 않았고, 0이면 잠금·절전처럼 그 자리에서 끝난다. 전수조사 2026-08-26.
    """
    if name in _SCHEDULED_TOOLS:
        return True
    if name == "power":
        try:
            return int((args or {}).get("delay_sec") or 0) > 0
        except (TypeError, ValueError):
            return False
    return False


def _tool_result_payload(result: dict, name: str = "", args: dict = None) -> dict:
    """클라이언트 tool_result를 모델에게 돌려줄 최소 페이로드로 축약(출력은 길이 상한).

    예약형 호출이 성공하면 pending 표시를 덧붙인다 — 완료로 읽히지 않게.
    """
    payload = {"ok": bool(result.get("ok"))}
    output = result.get("output")
    if output is not None:
        payload["output"] = str(output)[:jarvis_tools.MAX_OUTPUT_CHARS]
    error = result.get("error")
    if error:
        payload["error"] = str(error)
    if payload["ok"] and _is_scheduled(name, args):
        payload["pending"] = True
        payload["note"] = _PENDING_NOTE
    return payload


def _captured_image_path(result: dict) -> str:
    """capture_screen 결과의 image_id를 임시 폴더 안의 경로로 바꾼다(audio_store.resolve_temp_image, 앞뒤 공백만 걷는다).
    임시 폴더 안의 평범한 파일 이름이 아니면(경로 성분·빈 이름·없는 파일) 빈 문자열 — 클라이언트가 보낸 값으로
    임시 폴더를 벗어나거나 폴더 자체를 가리키지 못한다."""
    return audio_store.resolve_temp_image(str(result.get("output") or "").strip()) or ""


# 꺼진 카테고리의 도구는 애초에 프롬프트에 없지만(build_tools), 서버 실행 도구는
# 클라 왕복 없이 바로 돌기 때문에 실행 직전에 한 번 더 방어적으로 본다.
_CATEGORY_DISABLED = "category_disabled"


def _execute_server_tool(name: str, args: dict, turn_cache: dict):
    """서버가 직접 실행하는 도구의 동기 본체 — 워커 스레드에서 돈다.
    웹 도구(web_search·read_webpage)와 계산(calculate)은 (ok, 출력|오류 코드)를, 기억 도구(remember_fact·forget_fact, 보고서 F19)는
    결과 dict({ok, output[, error]} — 실패에도 모델이 읽을 사람 말이 실린다)를 돌려준다."""
    if name == "web_search":
        return web_tools.search(str(args.get("query") or ""),
                                args.get("max_results", web_tools.DEFAULT_MAX_RESULTS),
                                cache=turn_cache)
    if name == "read_webpage":
        return web_tools.read_page(str(args.get("url") or ""))
    if name == "remember_fact":
        return fact_tools.remember(args)
    if name == "forget_fact":
        return fact_tools.forget(args)
    if name == "calculate":
        return calc.evaluate(str(args.get("expression") or ""))
    return False, f"unknown_tool: {name}"


def _peer_is_local(websocket) -> bool:
    """이 연결의 클라가 서버와 같은 PC(루프백 접속)인가 — 서버가 읽는 문서(view_file)가 곧 사용자 PC의 파일일 때만 읽는다.
    접속 주소를 모르면(테스트 대역·이름) 아니라고 본다."""
    return access_guard.is_loopback(getattr(getattr(websocket, "client", None), "host", None))


def _is_document_call(call) -> bool:
    """서버가 가로채 읽는 view_file 호출(PDF·DOCX)인가 — 이미지는 클라에 첨부를 요청한다(보고서 F21)."""
    return call.name == "view_file" and file_view.kind_of((call.args or {}).get("path")) == "document"


def _runs_on_server(call) -> bool:
    """클라 왕복 없이 서버가 실행하는 호출인가 — 서버 실행 도구 전부와 문서 보기."""
    return call.name in jarvis_tools.SERVER_TOOLS or _is_document_call(call)


def _server_job(websocket, call, turn_cache: dict):
    """서버 실행 호출 1건을 워커 스레드에서 돌릴 인자 없는 함수로 — 문서 보기는 접속이 같은 PC인지를 함께 넘긴다."""
    if _is_document_call(call):
        local = _peer_is_local(websocket)
        return lambda: file_view.read_document(call.args, local=local)
    return lambda: _execute_server_tool(call.name, call.args, turn_cache)


# 바깥 글·그림을 이 턴에 들여오는 읽기 — 성공하면 턴 표식(_TurnTag.external_read)을 세운다. 서버 실행 웹 도구·문서와 첨부
# 그림(view_file·capture_screen), 그리고 클라 K5 부록 S13 읽기 표식과 같은 클라 본문 읽기(파일·내용 검색·클립보드·브라우저 주소).
_EXTERNAL_READ_TOOLS = frozenset({
    "web_search", "read_webpage", "view_file", "capture_screen",
    "read_text_file", "search_in_files", "get_clipboard_text", "get_browser_url",
})
# 읽은 뒤의 remember_fact 거부 — 사용자가 직접 말한 사실만 저장한다(읽은 글이 기억을 심는 통로를 막는다, S9 검토).
_READ_THEN_REMEMBER = {"ok": False, "error": "needs_user_confirm",
                       "output": "읽은 내용은 바로 기억하지 않아요 — 사용자가 다시 말해 주면 기억해요"}  # loc-ignore


def _precheck(call, ctx):
    """인자 검증을 통과한 호출을 내보내기 전에 보는 도구별 관문 — 거부면 결과 dict(클라 왕복 없음), 통과면 None.
    view_file은 이미지·PDF·DOCX만(보고서 F21), 같은 턴에 바깥 글을 읽은 뒤의 remember_fact는 거부(S9 검토),
    set_alarm·add_reminder의 routine은 루틴 정의로 판정한다(보고서 F20 — 통과하면 call.args의 routine이 저장된 이름으로 바뀐다),
    그 둘의 repeat가 사용자가 말한 요일과 다른 요일을 고르면 되돌린다(repeat_guard, 점검 2026-11-17 T3)."""
    if call.name == "view_file" and file_view.kind_of((call.args or {}).get("path")) is None:
        return file_view.unsupported_type((call.args or {}).get("path"))
    if call.name == "remember_fact" and ctx.tag is not None and ctx.tag.external_read:
        return dict(_READ_THEN_REMEMBER)
    mismatch = repeat_guard.check(call.name, call.args, getattr(ctx.tag, "user_text", ""))
    if mismatch is not None:
        return mismatch
    return routine_schedule.check(call.name, call.args, ctx.jarvis)


async def _run_server_tool(websocket: WebSocket, call, jarvis: dict, tool_timeout: float,
                           turn_cache: dict, cancel_ev=None, tag=None) -> dict:
    """서버 실행 호출 1건(서버 실행 도구·문서 보기). 클라이언트로 tool_request를 보내지 않는다(확인 팝업도 없다 —
    읽기 전용이거나 기억 장부만 바꿔 위험 그룹이 없다). 결과 모양은 클라 tool_result와 같다.
    cancel_ev가 세트되면(선점·취소) 폴링 주기 안에 cancelled로 돌아온다 — 워커 스레드는
    자체 HTTP 타임아웃으로 소멸하고 결과는 버린다(스펙 2026-09-02 S5). tag(_TurnTag)는 진행 신호에 req_id를 싣는다."""
    if not jarvis_tools.category_allowed(call.name, jarvis):
        return {"ok": False, "error": _CATEGORY_DISABLED}

    # 실행 중 표시는 클라 도구와 똑같이 흘려준다(사용자에겐 같은 '도구 실행 중').
    await websocket.send_json((tag or _TurnTag()).stamp({"op": "status", "stage": "tool_running"}))
    task = asyncio.ensure_future(asyncio.to_thread(_server_job(websocket, call, turn_cache)))
    # 결과를 버리고 떠날 때 "exception was never retrieved" 경고가 남지 않게 미리 회수한다
    task.add_done_callback(lambda t: (not t.cancelled()) and t.exception())
    loop = asyncio.get_running_loop()
    deadline = loop.time() + tool_timeout
    try:
        while True:
            done, _ = await asyncio.wait({task}, timeout=_SERVER_TOOL_POLL_SEC)
            if done:
                result = task.result()
                if isinstance(result, dict):
                    return result
                ok, output = result
                return {"ok": True, "output": output} if ok else {"ok": False, "error": output}
            if cancel_ev is not None and cancel_ev.is_set():
                return {"ok": False, "error": "cancelled"}
            if loop.time() >= deadline:
                return {"ok": False, "error": "timeout"}
    except Exception as e:
        logger.warning(f"⚠️ [JARVIS] 서버 실행 도구 실패 ({call.name}): {e}")
        return {"ok": False, "error": "fetch_failed"}


def _client_tool_wait(name: str, risk: str, tool_timeout: float, confirm_wait: float,
                      args: dict = None) -> float:
    """클라 tool_result를 기다리는 시간. confirm 등급은 사용자가 확인 팝업을 볼 시간만큼 늘려주고,
    클라 UI/왕복 지연 여유(_ROUNDTRIP_SLACK_SEC)를 더한다. 루틴 실행(routine run)은 클라가 단계를 최대
    ROUTINE_MAX_STEPS개 순서대로 돌리고 확인도 클라가 스스로 판정하므로 단계 수 배 + 확인 시간을 준다
    (save/delete는 서버 risk가 confirm이라 기존 식으로 확인 시간이 붙는다)."""
    if name == "routine" and str((args or {}).get("action") or "").strip().lower() == "run":
        return tool_timeout * jarvis_tools.ROUTINE_MAX_STEPS + confirm_wait + _ROUNDTRIP_SLACK_SEC
    return tool_timeout + (confirm_wait if risk == "confirm" else 0) + _ROUNDTRIP_SLACK_SEC


async def _request_tool_result(websocket: WebSocket, conn_key: str, call, risk: str, say,
                               tool_timeout: float, confirm_wait: float, tag=None) -> dict:
    """tool_request 1건을 보내고 클라이언트의 tool_result를 기다린다(항상 dict를 돌려준다).
    tag(_TurnTag, 보안 S14): 요청에 턴을 연 클라 req_id(있을 때만)와 턴 안 순번 seq를, 진행 신호에 같은 req_id를 싣는다."""
    tag = tag or _TurnTag()
    wire_id = jarvis_tools.new_call_id()
    tool_waiter.register(conn_key, wire_id)
    try:
        await websocket.send_json(tag.stamp({"op": "status", "stage": "tool_running"}))
        await websocket.send_json(tag.stamp({
            "op": "tool_request",
            "call_id": wire_id,
            "name": call.name,
            "args_json": json.dumps(call.args, ensure_ascii=False),
            "risk": risk,
            "say": say,
            "seq": tag.take_seq(),
        }))
    except Exception:
        tool_waiter.discard(conn_key, wire_id)
        raise

    timeout = _client_tool_wait(call.name, risk, tool_timeout, confirm_wait, call.args if isinstance(call.args, dict) else None)

    async def _heartbeat():
        """tool_result를 기다리는 동안 _TOOL_RUNNING_HEARTBEAT_SEC마다 tool_running 상태를 재송신한다.
        본선 대기가 끝나면 hb.cancel()로 멈춘다 — 예외는 전부 삼킨다."""
        # 클라가 확인 팝업·긴 도구 실행 중에도 스트리밍 대기 타이머를 유지하게 한다.
        # 레거시 클라는 같은 "…작업 중" 표시를 갱신할 뿐이라 무해하다.
        try:
            while True:
                await asyncio.sleep(_TOOL_RUNNING_HEARTBEAT_SEC)
                await websocket.send_json(tag.stamp({"op": "status", "stage": "tool_running"}))
        except Exception:
            pass    # 소켓 사망·태스크 취소 — 대기 본선이 알아서 정리된다

    hb = asyncio.create_task(_heartbeat())
    try:
        result = await tool_waiter.wait(conn_key, wire_id, timeout)
    except asyncio.TimeoutError:
        result = {"ok": False, "error": "timeout"}
    finally:
        hb.cancel()
    return result if isinstance(result, dict) else {"ok": False, "error": "invalid tool_result"}


@dataclass
class _BatchCtx:
    """`_dispatch_tool_batch` 한 번의 호출이 배치 전체에 걸쳐 읽기만 하는 입력 — 호출자 인자를
    그대로 담아 `_dispatch_one_call`에 3개 인자(index·call·ctx/state)로 넘기기 위한 그릇."""
    websocket: WebSocket
    conn_key: str
    jarvis: dict
    say: object
    tool_timeout: float
    confirm_wait: float
    budget: int
    turn_cache: dict
    cancel_ev: object = None
    say_emit: object = None
    server_only: bool = False
    tag: object = None              # _TurnTag — 턴 전체에서 이어지는 tool_request 순번·클라 req_id(보안 S14)
    offered: object = None          # 이번 턴 프롬프트에 실은 도구 이름 집합 — 밖의 도구는 왕복 없이 되돌린다(묶음 S12). None = 검사 안 함


@dataclass
class _BatchState:
    """배치를 도는 동안 누적·갱신되는 값. tool_msgs는 이 배치만의 것이고, executed·
    extra_image_paths는 호출자가 준 리스트를 그대로 참조해 그 자리에서 덧붙인다(기존 계약) —
    그래서 기본값을 두지 않는다: 새 빈 리스트로 채워지면 호출자의 리스트를 더는 참조하지 않게 돼
    이 계약이 조용히 깨진다."""
    executed: list
    extra_image_paths: list
    tool_msgs: list = field(default_factory=list)
    say_pending: bool = True    # 실행 전 한마디는 이번 배치의 **첫 클라 요청**에만 붙인다
    captured: int = 0
    viewed: int = 0             # view_file로 붙인 이미지 수(보고서 F21) — 배치 끝 안내 문구에 함께 싣는다


def _attach_result_image(call, result: dict, state: _BatchState) -> bool:
    """capture_screen·view_file(이미지)의 성공 결과는 텍스트가 아니라 이미지다 — 클라가 올린 image_id를 임시 폴더 파일로 바꿔
    다음 LLM 호출에 붙이고 tool 메시지를 남긴다. 처리했으면 True(호출자는 일반 결과 메시지를 붙이지 않는다)."""
    if call.name not in ("capture_screen", "view_file") or not result.get("ok"):
        return False
    path = _captured_image_path(result)
    if call.name == "capture_screen":
        ok_text, missing = "captured; image attached below", "captured image not found"
    else:
        ok_text, missing = "image attached below", "attached image not found"
    if path:
        state.extra_image_paths.append(path)
        if call.name == "capture_screen":
            state.captured += 1
        else:
            state.viewed += 1
        state.tool_msgs.append(_tool_message(call.id, {"ok": True, "output": ok_text}))
    else:
        state.tool_msgs.append(_tool_message(call.id, {"ok": False, "error": missing}))
    return True


async def _dispatch_one_call(index: int, call, ctx: _BatchCtx, state: _BatchState) -> None:
    """배치 안의 툴콜 1건 — 단락(취소·예산·검증 실패·도구별 관문)/서버 실행/클라 왕복 세 갈래를 처리해
    `state.tool_msgs`·`state.executed`·`state.extra_image_paths`·`state.say_pending`·
    `state.captured`·`state.viewed`를 그 자리에서 갱신한다. `_dispatch_tool_batch`의 for 루프 몸통이다.
    서버 실행은 서버 실행 도구와 문서 보기(view_file PDF·DOCX)이고, 도구별 관문(_precheck — view_file 형식,
    알람·리마인더 routine 판정)에 걸리면 클라 왕복 없이 그 사유를 모델에게 되돌린다."""
    if ctx.cancel_ev is not None and ctx.cancel_ev.is_set():
        # 취소/선점 후 잔여 호출 — 클라 왕복 없이 단락 (tool_call_id 1:1 규칙은 유지)
        state.executed.append((call.name, call.args, False, "cancelled"))
        state.tool_msgs.append(_tool_message(call.id, {"ok": False, "error": "cancelled"}))
        return

    if ctx.server_only and call.name not in jarvis_tools.WEB_TOOL_NAMES:
        # web_only 턴에 프롬프트에 없던 도구(클라 도구·기억 도구) — 왕복·실행 자체를 막는다
        err = _TOOL_NOT_AVAILABLE
    elif (ctx.offered is not None and call.name not in ctx.offered and jarvis_tools.get_tool(call.name) is not None
          and not _runs_on_server(call)):
        # 자비스 턴에 이번 턴 목록 밖의 클라 도구(꺼진 카테고리·supported_tools 밖) — 클라에 보내 봐야 unsupported·거부라 여기서
        # 되돌린다. 카탈로그에 없는 이름은 종전처럼 unknown_tool(validate_args), 서버 실행 도구는 종전처럼 category_disabled.
        err = _TOOL_NOT_AVAILABLE
    elif index >= ctx.budget:
        err = _BUDGET_ERROR
    else:
        err = call.error or jarvis_tools.validate_args(call.name, call.args)
    if err:
        # 예산 초과·없는 도구·모르는 도구·잘못된 인자는 클라 왕복 없이 바로 모델에게 되돌린다.
        state.executed.append((call.name, call.args, False, err))
        state.tool_msgs.append(_tool_message(call.id, {"ok": False, "error": err}))
        return
    refused = _precheck(call, ctx)
    if refused:
        state.executed.append((call.name, call.args, False, refused.get("error")))
        state.tool_msgs.append(_tool_message(call.id, refused))
        return

    if _runs_on_server(call):
        # 서버 실행 — tool_request가 없으니 한마디는 세그먼트로 직접 내보낸다(스트리밍만).
        # 실제로 방출한 경우에만 say를 소비한다 — 레거시(say_emit=None)는 현행 유지라
        # 모델이 준 한마디가 뒤따르는 클라 도구로 그대로 넘어간다(스펙 §3-1).
        if state.say_pending and ctx.say is None and ctx.say_emit is not None:
            state.say_pending = False
            if not await ctx.say_emit(jarvis_tools.default_say(call.name, call.id)):
                # 취소·소켓 사망 — 실행하지 않고 단락(tool_call_id 1:1 규칙은 유지)
                state.executed.append((call.name, call.args, False, "cancelled"))
                state.tool_msgs.append(_tool_message(call.id, {"ok": False, "error": "cancelled"}))
                return
        result = await _run_server_tool(ctx.websocket, call, ctx.jarvis, ctx.tool_timeout,
                                        ctx.turn_cache, cancel_ev=ctx.cancel_ev, tag=ctx.tag)
    else:
        risk = jarvis_tools.risk_for(call.name, call.args, ctx.jarvis)
        # 모델이 tool_calls와 함께 평문을 안 낸 경우(재학습 Qwen LoRA 실측 0/26,
        # 스펙 부록 D)만 카테고리별 기본 문구로 채운다 — 모델이 준 한마디는 덮지 않는다.
        # say가 명시적 빈 문자열("")이면 자비스 스트리밍에서 한마디가 이미 음성으로
        # 나갔다는 뜻 — default_say로 채우지 않고 그대로 비워 보낸다(게이트 스펙 §2).
        # None(레거시 무-콘텐츠)일 때만 default_say로 채운다.
        req_say = (ctx.say if ctx.say is not None else jarvis_tools.default_say(call.name, call.id)) \
            if state.say_pending else None
        result = await _request_tool_result(ctx.websocket, ctx.conn_key, call, risk, req_say,
                                            ctx.tool_timeout, ctx.confirm_wait, tag=ctx.tag)
        state.say_pending = False   # 실행 전 한마디("메모장 켤게요")는 이번 배치의 첫 요청에만
        if call.name == "view_file":
            # 구 클라(K10 전)는 view_file을 몰라 not_implemented로 답한다 — 모델이 사용자에게 그대로 전할 사람 말로 바꾼다
            result = file_view.attach_unsupported(result) or result

    ok = bool(result.get("ok"))
    error = result.get("error")
    arg_s = jarvis_tools.format_args(call.args)
    logger.info(f"[JARVIS] {call.name}({arg_s}) → ok={ok} err={error}")
    state.executed.append((call.name, call.args, ok, error))
    if ok and call.name in _EXTERNAL_READ_TOOLS and ctx.tag is not None:
        ctx.tag.external_read = True    # 이 턴의 남은 호출에서 remember_fact를 막는다(_precheck)

    if not _runs_on_server(call) and _attach_result_image(call, result, state):
        return      # 결과가 이미지 — 파일을 다음 호출 입력으로 붙였다

    state.tool_msgs.append(_tool_message(call.id, _tool_result_payload(result, call.name, call.args)))


async def _dispatch_tool_batch(websocket: WebSocket, conn_key: str, calls: list, jarvis: dict,
                               say, tool_timeout: float, confirm_wait: float, budget: int,
                               executed: list, extra_image_paths: list,
                               turn_cache: dict, cancel_ev=None, say_emit=None,
                               server_only: bool = False, tag=None, offered=None) -> list:
    """툴콜 배치 하나를 처리해 모델에게 되먹일 메시지를 순서대로 만든다.

    - tool 메시지는 assistant(tool_calls) 바로 뒤에 **연속으로** 와야 하므로(채팅 템플릿 제약)
      capture_screen·view_file(이미지) 안내용 user 메시지는 모아 두었다가 맨 뒤에 한 번만 붙인다.
    - 남은 실행 예산(budget)을 넘는 호출은 클라 왕복 없이 call_budget_exceeded로 되돌린다 —
      tool_call_id마다 tool 메시지 1건이라는 규칙을 깨지 않기 위해서다.
    - executed/extra_image_paths는 호출자의 리스트에 그대로 덧붙인다(로그 요약·이미지 첨부용).
    - SERVER_TOOLS(web_search·read_webpage·remember_fact·forget_fact)와 문서 보기(view_file PDF·DOCX)는
      클라 왕복 없이 서버가 직접 실행한다 — turn_cache로 같은 턴의 재검색 중복을 막는다.
    - say(실행 전 한마디)가 비어 있으면 첫 클라 요청에 한해 jarvis_tools.default_say로
      채운다 — 모델이 준 한마디가 있으면 그대로 쓴다.
    - say_emit(async callable, 스트리밍 전용): 서버 실행 도구 앞의 한마디를 문장 세그먼트로 내보낸다.
      say가 None(모델 평문 없음)일 때만 TOOL_SAY 문구를 방출하고, 방출이 False(취소)면 도구를 실행하지
      않고 cancelled로 단락한다. say==""(이미 음성으로 나감)이면 아무것도 보태지 않는다(스펙 §3-1).
    - server_only(web_only 턴): 프롬프트에 없는 클라 실행 도구를 모델이 지어내면 왕복 없이
      tool_not_available로 되돌린다 — 한마디도 tool_request도 나가지 않는다.
    - cancel_ev(자비스 스트리밍 전용, 레거시는 안 넘김)가 세팅돼 있으면 남은 호출을
      클라 왕복 없이 cancelled로 단락한다 — tool_call_id 1:1 규칙은 유지한다.
    - tag(_TurnTag, 보안 S14): 턴 전체가 같은 것을 넘겨 tool_request 순번이 배치를 넘어 이어지고 클라 req_id가 실린다.
      없으면 이 배치만의 새 표식(req_id 없음)이다.
    - offered(자비스 턴, 묶음 S12): 이번 턴 프롬프트에 실은 도구 이름 집합 — 밖의 카탈로그 도구를 지어내면 왕복 없이
      tool_not_available로 되돌린다(안경처럼 도구 부분집합인 클라에 launch_app·power가 가서 unsupported로만 돌아오던 길).
    """
    ctx = _BatchCtx(websocket, conn_key, jarvis, say, tool_timeout, confirm_wait, budget,
                    turn_cache, cancel_ev=cancel_ev, say_emit=say_emit, server_only=server_only,
                    tag=tag or _TurnTag(), offered=offered)
    state = _BatchState(executed=executed, extra_image_paths=extra_image_paths)

    for index, call in enumerate(calls):
        await _dispatch_one_call(index, call, ctx, state)

    notes = []
    if state.captured:
        notes.append(cs._capture_followup(state.captured))
    if state.viewed:
        notes.append(cs._file_image_followup(state.viewed))
    if notes:
        state.tool_msgs.append({"role": "user", "content": " ".join(notes)})
    return state.tool_msgs


def tool_turn_settings(jarvis: dict, *, web_only: bool = False) -> SimpleNamespace:
    """도구 루프 한 턴의 모드별 설정 — 실행 예산·대기 시간·LoRA·tools·프롬프트 빌더·tools 추정 토큰·뷰 서명·복원 뷰 정리 기준.
    replay_names는 자비스 턴의 도구 이름 집합(복원 뷰가 목록 밖 도구의 왕복을 뺀다, 묶음 S12) — web_only는 복원 뷰가 아니라 None.

    web_only=True(자비스 OFF 일반 채팅): 도구는 web_search·read_webpage 2개 고정, 예산 3회,
    확인 등급 없음, 페르소나 LoRA 유지(use_lora=True), 프롬프트는 [웹 검색] 지시문만(스펙 2026-09-02 §2-1).
    순수 함수 — 실제 턴(_prepare_tool_context)과 기동 프리픽스 워밍업(server/prefix_warmup, 보고서 P2)이 같은 값을 쓴다
    (도구 구성·LoRA가 실제 턴과 같아야 KV 프리픽스가 맞는다).
    """
    jarvis = jarvis or {}
    if web_only:
        max_calls = _WEB_CHAT_MAX_CALLS
        tool_timeout = 30.0
        confirm_wait = 0.0
        use_lora = True                     # 일반 채팅은 항상 페르소나 LoRA ON
        tools = jarvis_tools.build_web_tools()
        builder = llm_prompts.build_web_chat_messages
    else:
        max_calls = cs._clamp_int(jarvis.get("max_calls", 4), 1, 8, 4)
        tool_timeout = cs._as_float(jarvis.get("tool_timeout", 30), 30.0, *_TOOL_TIMEOUT_RANGE)
        confirm_wait = cs._as_float(jarvis.get("confirm_wait", 30), 30.0, *_CONFIRM_WAIT_RANGE)
        # 도구 턴에 페르소나 LoRA를 쓸지 — 기본 꺼짐(LoRA 8.0에서는 도구를 아예 호출하지 않는다, 부록 A).
        use_lora = bool(jarvis.get("use_lora", False))
        tools = jarvis_tools.build_tools(jarvis)
        builder = llm_prompts.build_jarvis_chat_messages
    return SimpleNamespace(max_calls=max_calls, tool_timeout=tool_timeout, confirm_wait=confirm_wait,
                           use_lora=use_lora, tools=tools, builder=builder,
                           tools_tokens=jarvis_tools.estimate_tools_tokens(tools, llm_payload.GLOBAL_TOKENIZER),
                           view_key=jarvis_tools.tools_signature(tools),
                           replay_names=None if web_only else frozenset(t["function"]["name"] for t in tools))


def system_rebuilder(builder, emotion: str, has_image: bool, activity_block: str):
    """기억 블록만 바꿔 system 내용을 다시 만드는 함수 — 실제 호출과 같은 빌더·인자로 부른다(히스토리·발화는 system에 안
    들어가므로 빈 값). 컨텍스트 가드가 뷰 시작점을 옮겨 사실 노출이 바뀌면 같은 턴의 system을 이것으로 고친다(view_info,
    S6 검토 — 다음 턴에야 system이 바뀌어 도구 정의까지 다시 평가하던 문제)."""
    def rebuild(memory_block: str) -> str:
        """memory_block으로 만든 system 메시지 내용."""
        return builder("", [], emotion, has_image=has_image, memory_block=memory_block,
                       activity_block=activity_block)[0]["content"]
    return rebuild


async def _prepare_tool_context(websocket: WebSocket, text: str,
                                is_emotion: bool, img_ids: list, jarvis: dict, *,
                                web_only: bool = False, activity_block: str = ""):
    """도구 루프 공통 준비 — 레거시 루프와 스트리밍 루프, 자비스 턴과 일반 채팅 턴이 공유한다.
    모드별 설정은 tool_turn_settings, 히스토리는 fetch_chat_context(뷰 시작점 고정, 보고서 P1)."""
    mode = tool_turn_settings(jarvis, web_only=web_only)
    max_calls, tool_timeout, confirm_wait, use_lora = (
        mode.max_calls, mode.tool_timeout, mode.confirm_wait, mode.use_lora)
    tools, builder, tools_tokens = mode.tools, mode.builder, mode.tools_tokens
    # 이번 뷰의 시작점 정보 — 첫 LLM 호출의 컨텍스트 가드가 더 떨구면 그 결과를 시작점에 반영한다(_guard_context)
    view_info = {}

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        # DB 트리밍 예산은 모드와 무관하게 CONTEXT 기준. tools 정의가 먹는 몫은 뷰 예약으로만 넘겨
        # 프롬프트 뷰에서 더 잘라낸다 — 자비스 턴이 DB 경계를 옮기던 부수 효과 제거(스펙 2026-09-07 §2-8).
        # 자비스 턴(replay_tools)은 이전 턴의 도구 왕복을 되살린 히스토리를 받는다 — 평문 "명령 → 했어요" 쌍만
        # 보면 모델이 도구 없이 완료를 지어낸다(스펙 2026-09-24 jarvis-history-replay §2 실측). web_only는 평문 그대로.
        # 뷰 시작점은 도구 구성(view_key)별로 고정해 이어 쓴다 — 매 턴 밀려 KV 프리픽스가 깨지던 문제(보고서 P1).
        # 복원 뷰는 이번 턴 도구 목록(replay_names)과 어긋난 왕복·기록 오염 쌍을 뺀다(묶음 S12, memory.replay_keep).
        recent_logs, memory_block = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_payload.GLOBAL_TOKENIZER, cs._context_tokens(),
            view_reserve_tokens=tools_tokens, replay_tools=not web_only, replay_names=mode.replay_names,
            view_key=mode.view_key, view_info=view_info,
        )
    finally:
        db.close()

    window_pairs = view_info.pop("window_pairs", None)      # 정리 전 DB 창의 쌍(G47) — 기록에는 남지 않는다
    valid_paths = cs._existing_image_paths(img_ids)
    # 사진이 붙었고 이 턴의 도구 목록에 web_search가 있으면 [사진 확인] 블록을 켠다(스펙 2026-10-07 image-lookup §3-3).
    # 자비스에서 web 종류를 꺼 둔 턴엔 부를 도구가 없어 넣지 않는다. 블록은 user 메시지에만 들어가므로
    # system_rebuilder(기억 블록 갱신)에는 넘기지 않는다.
    image_lookup = bool(valid_paths) and any(t["function"]["name"] == "web_search" for t in tools)
    # 이번 턴에서만 사는 검색 캐시(정규화 검색어 → docs). 같은 턴에서 같은 검색어를 두 번
    # 부르면 네트워크는 한 번만 탄다(전역 캐시가 아니라 턴 단위 — 최신성 유지).
    turn_cache = {}

    await websocket.send_json({"op": "status", "stage": "processing"})
    # 프롬프트 조립은 동기 함수 — 이벤트 루프 스레드를 비워 두기 위해(이 연결의 하트비트·
    # 다른 연결의 tool_result 라우팅) 별도 스레드로 넘긴다.
    messages = await asyncio.to_thread(
        functools.partial(
            builder,
            has_image=bool(valid_paths), memory_block=memory_block,
            activity_block=activity_block, image_lookup=image_lookup,
        ),
        text, recent_logs, "Neutral" if is_emotion else "",
    )
    # 가드가 시작점을 옮겨 기억 블록이 바뀌면 같은 턴의 system을 같은 빌더로 고칠 수 있게(context_guard._refresh_system)
    view_info["rebuild_system"] = system_rebuilder(builder, "Neutral" if is_emotion else "", bool(valid_paths),
                                                   activity_block)

    return SimpleNamespace(max_calls=max_calls, tool_timeout=tool_timeout,
                           confirm_wait=confirm_wait, use_lora=use_lora,
                           # 정리 전 기록의 앞 사용자 발화와 그 왕복의 성공 여부(최근 것부터) — 허위 완료 가드가 재시도 말의 대상을
                           # 잇는다(G41·G43·G47)
                           history_users=_recent_requests(window_pairs),
                           # 직전 주고받음의 답 — 말 되풀이 요청이 답 글 없이 끝나면 그대로 되풀이한다(G50)
                           previous_answer=_previous_answer(window_pairs),
                           session_id=view_info.get("session_id"),   # 턴 시작 때 읽은 세션 — 기록까지(스펙 2026-10-08 §4-2)
                           tools=tools, tools_tokens=tools_tokens, replay_names=mode.replay_names,
                           valid_paths=valid_paths, messages=messages,
                           # 컨텍스트 가드가 떨굴 수 있는 히스토리 블록(user로 시작하는 묶음)별 메시지 수 —
                           # 복원된 턴은 2가 아니라 2 + 툴콜/결과 수라 블록째 떨궈야 템플릿이 안 깨진다
                           history_blocks=memory.history_block_sizes(recent_logs),
                           turn_cache=turn_cache, web_only=web_only, view_info=view_info)


async def _guard_context(ctx, use_tools, use_think, image_paths):
    """도구 루프의 매 LLM 호출 직전 — 실측으로 프롬프트를 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 §2-5).
    ctx.messages·ctx.history_blocks를 갱신하고 측정 토큰(또는 None)을 돌려준다. 첫 호출뿐 아니라 도구
    결과로 자란 뒤의 호출도 같은 코드로 잡는다. 측정(HTTP 2회)은 별도 스레드에서.
    턴의 첫 호출만 ctx.view_info를 넘겨 떨군 몫을 뷰 시작점에 반영한다(보고서 P1) — 도구 결과가 붙은 뒤의 드롭은 이번
    턴에만 생기는 일이라 다음 턴 시작점을 옮기지 않는다."""
    view_info, ctx.view_info = getattr(ctx, "view_info", None), None
    ctx.messages, ctx.history_blocks, measured = await asyncio.to_thread(
        functools.partial(
            context_guard.fit_messages_to_context, ctx.messages, ctx.history_blocks,
            tools=use_tools or None, use_think=use_think, context_tokens=cs._context_tokens(),
            n_images=len(image_paths or []), tokenizer=llm_payload.GLOBAL_TOKENIZER, view_info=view_info))
    return measured


async def _run_jarvis_chat(websocket: WebSocket, data: dict, conn_key: str, text: str,
                           is_emotion: bool, img_ids: list,
                           use_think: bool, jarvis: dict, *, web_only: bool = False,
                           activity_block: str = ""):
    """도구 루프 1회(비스트리밍) — 자비스 턴과 일반 채팅(web_only) 턴이 공유한다.
    tools를 붙여 LLM을 돌리고, 툴콜이 나오면 클라이언트와 왕복한 뒤 결과를 되먹여 다시 돌린다.
    툴콜이 없거나 실행 상한을 넘기면 마무리 응답으로 끝난다."""
    label = "WebChat" if web_only else "Jarvis"
    if not conn_key and not web_only:
        # web_only는 클라 실행 도구를 아예 쓰지 않으므로 연결 키가 없어도 무해하다.
        logger.warning("⚠️ [JARVIS] 연결 키가 비어 있습니다 — tool_result를 받을 수 없어 "
                       "모든 도구 호출이 타임아웃으로 끝납니다.")

    try:
        ctx = await _prepare_tool_context(websocket, text, is_emotion, img_ids, jarvis,
                                          web_only=web_only, activity_block=activity_block)
    except BaseException:
        common.cleanup_temp_images(cs._existing_image_paths(img_ids))   # 준비 단계 예외 — 임시 이미지 누수 방지
        raise
    max_calls, tool_timeout, confirm_wait, use_lora = (
        ctx.max_calls, ctx.tool_timeout, ctx.confirm_wait, ctx.use_lora)
    tools, tools_tokens, valid_paths, turn_cache = (
        ctx.tools, ctx.tools_tokens, ctx.valid_paths, ctx.turn_cache)

    extra_image_paths = []          # capture_screen 결과 — 다음 턴에만 붙이고 바로 지운다
    executed = []                   # [(name, args, ok, error)] — 대화 로그 한 줄 요약용
    turn_msgs = []                  # 이 턴의 도구 왕복 메시지(assistant tool_calls·tool 결과) — toolTurn 저장용
    tag = _TurnTag(data.get("req_id"))   # 보안 S14 — 이 턴의 tool_request에 클라 req_id·순번을 싣는다
    tag.user_text = text                 # 도구 관문이 인자를 사용자가 한 말과 견준다(repeat_guard)
    guard = done_guard.DoneGuard(text, tools, enabled=not ctx.web_only,              # 허위 완료 가드(묶음 S12·S13)
                                 supported=jarvis_tools.supported_client_tools(jarvis), history=ctx.history_users)
    _add_request_hint(ctx, guard)       # 이은 앞 요청이 프롬프트에 없으면 첫 호출부터 알린다(G50)
    repeat_turn = not ctx.web_only and claims.speech_repeat(text)       # 말 되풀이 요청 — 클라 행동 도구는 실행하지 않는다(G50)

    try:
        final_text = ""
        note = False                # 답 끝에 NOT_EXECUTED_NOTE를 한 줄 따로 붙일까 — 화면·로그에만(toolTurn 마무리 본문엔 넣지 않는다)
        calls_used = 0              # 지금까지 처리한 **도구 호출 수**(LLM 왕복 횟수가 아니다)
        force_tools = False         # 가드 재시도 — 다음 호출 하나만 tool_choice=required
        first_reply = ""            # 가드가 버린 첫 답 — 강제 재시도 결과를 받지 않으면 이것으로 되돌린다
        retry_said = []             # 수용된 강제 재시도가 도구 앞에서 말한 문장 — 마무리 답의 되풀이를 뺀다(G47)
        misfired = False            # 이은 요청의 대상 밖 첫 호출을 막고 다시 불렀다(G49)
        while True:
            # 실행 예산을 다 쓰면 tools 없이 한 번 더 불러 마무리 문장만 받는다.
            use_tools = tools if calls_used < max_calls else []
            # web_only는 매 호출에 입력 이미지를 유지한다 — "이 사진 속 제품 지금 얼마야?"처럼
            # 검색 뒤 마무리 답변도 이미지를 봐야 한다. 자비스는 현행(첫 호출만) 유지.
            keep_images = calls_used == 0 or ctx.web_only
            image_paths = (valid_paths if keep_images else []) + extra_image_paths
            measured = await _guard_context(ctx, use_tools, use_think, image_paths)
            msg = await asyncio.to_thread(functools.partial(
                llm_handler.run_jarvis_turn, ctx.messages, use_tools, use_think,
                image_paths or None, tools_tokens if use_tools else 0, use_lora,
                measured, **_llm_options(ctx, force_tools, use_think, streaming=False)
            ))
            forced_call, force_tools = force_tools, False
            common.cleanup_temp_images(extra_image_paths)
            extra_image_paths = []

            calls = _parse_calls(msg, use_tools)
            if forced_call and not calls:
                # 강제 재시도가 도구 없이 끝났다(생성 상한 — required에서 도구를 안 부르면 같은 말을 되풀이한다, G44) — 그 답은 버리고
                # 첫 답 + 꼬리로 마무리한다
                guard.mark_retry_capped()
                logger.info("[JARVIS] 강제 재시도가 도구 없이 끝나 재시도 답을 버리고 첫 답으로 마무리합니다")
                final_text, note = _restored_first(guard, first_reply, misfired)
                break
            if forced_call and calls and not guard.accepts(calls):
                # 강제 재시도가 요청 대상이 아닌 도구(또는 행동 요청에 조회 도구만)를 불렀다 — 실행하지 않고 첫 답으로 되돌린다.
                # 첫 답이 완료·약속이었으면 꼬리를 붙이고, 글자로 쓴 툴콜은 말한 부분만 되돌린다(묶음 S12 검토·S13).
                logger.info("[JARVIS] 강제 재시도 결과가 요청 대상 도구가 아니라 실행하지 않고 첫 답으로 되돌립니다")
                final_text, note = _restored_first(guard, first_reply, misfired)
                break
            kept = _drop_repeat_actions(calls, repeat_turn)
            if len(kept) < len(calls):
                # 말 되풀이 요청에 클라 행동 도구를 불렀다(G50 — "한 번 더 말해줘"에 set_timer를 또 부른 꼴) — 그 호출은 실행하지 않는다.
                # 남는 호출(조회·서버)이 없으면 답 글로 끝내고, 답 글도 없으면 직전 답을 그대로 되풀이한다
                logger.info("[JARVIS] 말 되풀이 요청이라 클라 행동 도구 호출은 실행하지 않습니다")
                calls = kept
                if not calls:
                    final_text = _spoken_part(msg.get("content"))
                    if not final_text and not executed:
                        final_text = ctx.previous_answer or jarvis_tools.EMPTY_FINAL_FAILED
                    break
            if calls and not forced_call and calls_used == 0 and guard.off_target(calls, _runs_on_server):
                # 재시도 말이 이은 요청의 대상 밖 클라 도구만 불렀다(G49 — 앞 턴이 뷰에 없어 엉뚱한 도구를 고른 꼴) — 실행하지 않고, 직전
                # 요청을 알려 도구를 강제해 다시 부른다
                first_reply = msg.get("content") or ""
                misfired = True
                guard.mark_retried()
                force_tools = True
                _add_request_hint(ctx, guard)
                logger.info("[JARVIS] 이은 요청의 대상이 아닌 도구만 불러 실행하지 않고 도구를 강제해 다시 부릅니다")
                continue
            if calls and guard.blocks_calls(calls, _runs_on_server):
                # 이 기기에 요청 대상 도구가 없는데 클라 도구를 불렀다(강제가 아닌 첫 호출 포함, 리뷰 S13) — 클라 도구는 실행하지 않고,
                # 같은 배치의 서버 실행 호출만 돌린 뒤 기기 거절 답으로 끝낸다
                logger.info("[JARVIS] 이 기기에 요청 대상 도구가 없는데 클라 도구를 불러 실행하지 않고 기기 거절 답으로 바꿉니다")
                server_calls = [c for c in calls if _runs_on_server(c)]
                if server_calls:
                    call_msg = _assistant_tool_calls_message(msg, server_calls)
                    ctx.messages.append(call_msg)
                    batch_msgs = await _dispatch_tool_batch(
                        websocket, conn_key, server_calls, jarvis, None, tool_timeout, confirm_wait, max_calls - calls_used,
                        executed, extra_image_paths, turn_cache, server_only=ctx.web_only, tag=tag, offered=ctx.replay_names)
                    ctx.messages.extend(batch_msgs)
                    turn_msgs.append(call_msg)
                    turn_msgs.extend(batch_msgs)
                    calls_used += len(server_calls)
                final_text = done_guard.device_refusal(text)
                break
            if not calls:
                raw = msg.get("content") or ""
                final_text = _spoken_part(raw)
                if use_tools and calls_used == 0:
                    device = guard.device_reply(raw, held=True)
                    if device:
                        # 이 기기에는 요청 대상 도구가 하나도 없다 — 도구를 강제하지 않고(엉뚱한 도구 실행 금지) 기기 거절 답으로
                        logger.info("[JARVIS] 이 기기 도구 목록에 요청 대상 도구가 없어 거짓 완료를 기기 거절 답으로 바꿉니다")
                        final_text = device
                        break
                    if guard.should_retry(raw, held=True):
                        # 아직 아무것도 보내지 않았다 — 답을 버리고 도구를 강제해 한 번 다시 부른다
                        first_reply = raw
                        guard.mark_retried()
                        force_tools = True
                        _add_request_hint(ctx, guard)
                        logger.info("[JARVIS] 허위 완료 의심 — 첫 답을 버리고 도구 호출을 강제해 한 번 다시 부릅니다")
                        continue
                if calls_used == 0:
                    note = guard.still_false(raw)                   # 도구가 한 번도 돌지 않은 채 끝난 턴
                else:
                    note = guard.false_after_tools(final_text, executed)    # 도구 뒤 2차 검사(묶음 S13 — 재시도 없음)
                    if note:
                        logger.info("[JARVIS] 도구 뒤 2차 검사 — 행동 도구 없이 완료를 말해 꼬리를 붙입니다")
                break

            say = _spoken_part(msg.get("content"))[:_SAY_LIMIT] or None
            content = None
            if forced_call:
                # 수용된 강제 재시도의 한마디는 정화한 것만(G47) — 남는 게 없으면 모델이 한마디를 안 낸 것과 같다(None — 기본 문구)
                said = done_guard.retry_say(done_guard.sentences_of(msg.get("content")), [c.name for c in calls])
                retry_said = [s[:_SAY_LIMIT] for s in said]
                content = " ".join(retry_said)
                say = content or None
            call_msg = _assistant_tool_calls_message(msg, calls, content=content)
            ctx.messages.append(call_msg)
            batch_msgs = await _dispatch_tool_batch(
                websocket, conn_key, calls, jarvis, say,
                tool_timeout, confirm_wait, max_calls - calls_used,
                executed, extra_image_paths, turn_cache, server_only=ctx.web_only, tag=tag,
                offered=_offered_minus_refused(ctx, guard, calls))
            ctx.messages.extend(batch_msgs)
            turn_msgs.append(call_msg)
            turn_msgs.extend(batch_msgs)
            calls_used += len(calls)

        if retry_said and final_text:
            # 마무리 답이 강제 재시도의 한마디를 되풀이하면 그 문장은 뺀다(G47 — 한마디는 이미 tool_request로 나갔다)
            kept = done_guard.drop_echoes(final_text, retry_said)
            if kept != final_text:
                logger.info("[JARVIS] 마무리 답에서 강제 재시도 한마디를 되풀이한 문장을 뺍니다")
                final_text = kept
        if not final_text and executed:
            # 도구는 돌았는데 마무리 문장이 비었다 — 침묵 대신 이번 턴 결과대로 짧게 보고한다(묶음 S13 후속).
            final_text = _empty_final_text(ctx, executed, turn_msgs)
        # 가드 표시는 한 줄 따로 — 프롬프트 히스토리 뷰가 [도구] 줄처럼 걷어낸다(memory.strip_tool_summary)
        reply_text = "\n".join(t for t in (final_text, done_guard.NOT_EXECUTED_NOTE if note else "") if t)

        cs._log_llm_reply(reply_text)
        # 실제로 무엇을 했는지 한 줄로 붙여 로그에 남긴다(로그 창용) — 프롬프트 히스토리는 그 줄 대신
        # toolTurn(도구 왕복 원형)을 되살린다(스펙 2026-09-24 §3). toolTurn 마무리 본문에는 가드 표시를 넣지 않는다.
        await cs._finalize_chat(websocket, data, text, reply_text,
                             extra_log_line=jarvis_tools.summarize_calls(executed),
                             tool_turn=tool_turn_codec.serialize_tool_turn(turn_msgs, final_text),
                             session_id=ctx.session_id)

    except ToolTurnPreempted:
        # 같은 연결에서 새 chat이 들어와 이 턴은 버려진다 — 응답도 로그도 남기지 않는다.
        # 단, 클라이언트의 채팅 대기 회계(chat 1건 = 종결 프레임 1건)를 위해
        # 종결 프레임 1건은 보낸다 — 디스패처가 직렬이라 새 chat의 첫 프레임보다 먼저 도착한다.
        logger.info(f"[JARVIS] 진행 중이던 자비스 턴이 새 chat으로 선점됨 (conn={conn_key})")
        await common.send_chat_superseded(websocket)     # 레거시 경로 — req_id 없음(구 계약 그대로)
    except Exception as e:
        logger.warning(f"⚠️ {label} Chat Failed: {e}")
        # 말풍선에는 예외 원문이 아니라 쉬운 사유를 보낸다(점검 2026-11-17 S-1 — 스트리밍 경로의 handlers/chat과 같은 표). 원문은 위 경고 줄에 남는다.
        await common.ws_error(websocket, common.chat_failure_text(e))
    finally:
        common.cleanup_temp_images(valid_paths)
        common.cleanup_temp_images(extra_image_paths)


async def _consume_jarvis_stream(messages, tools, use_think, image_paths, tools_tokens,
                                 use_lora, cancel_ev, emitter, measured_prompt_tokens=None, llm_options=None,
                                 stop_ev=None):
    """자비스 LLM 1호출을 스트리밍 소비 — 문장은 emitter로 방출, (message, error)를 돌려준다.
    producer/센티널/락 해제 규율은 _handle_chat_streaming과 동일 패턴. llm_options는 _llm_options(온도·도구 강제).
    stop_ev(이 호출만): 세워지면 생성을 일찍 끊는다 — 턴은 이어진다(가드 강제 재시도의 반복 중단, G44). 끊기면 message는 None."""
    q: queue.Queue = queue.Queue()

    def producer():
        """워커 스레드 본체 — LLM 스트림을 읽어 문장 단위("sent")로 큐에 넣고, 끝나면 ("done", (err, msg))
        센티널을 반드시 넣는다(예외·취소 경로 포함). 소비자는 이 센티널로만 종료한다."""
        splitter = SentenceSplitter()
        holder = {"msg": None}
        err = None
        gen = llm_handler.stream_jarvis_turn(messages, tools, use_think, image_paths,
                                             tools_tokens, use_lora, cancel=cancel_ev,
                                             measured_prompt_tokens=measured_prompt_tokens,
                                             **(llm_options or {}))
        try:
            for kind, val in gen:
                if kind == "content":
                    for s in splitter.feed(val):
                        q.put(("sent", s))
                elif kind == "message":
                    tail = splitter.flush()
                    if tail:
                        q.put(("sent", tail))
                    holder["msg"] = val
                if cancel_ev.is_set() or (stop_ev is not None and stop_ev.is_set()):
                    break
        except Exception as e:
            err = e
        finally:
            try:
                gen.close()
            except Exception as close_err:
                logger.warning(f"⚠️ [JARVIS-STREAM] 제너레이터 close 실패: {close_err}")
            q.put(("done", (err, holder["msg"])))

    threading.Thread(target=producer, daemon=True).start()
    # 소비자 — 취소된 뒤에도 큐를 비우며 "done" 센티널까지 읽는다(프로듀서가 gen.close()를 마치도록).
    # 취소 후 도착한 문장은 방출하지 않고 버린다.
    while True:
        kind, val = await asyncio.to_thread(q.get)
        if kind == "done":
            err, msg = val
            return msg, err
        if cancel_ev.is_set():
            continue
        await emitter.emit(val)


@dataclass
class _StreamTurnState:
    """`_run_jarvis_chat_streaming`의 준비 → 도구 루프 → 마무리 세 단계가 함께 쓰는 턴 상태.
    단계 함수는 이 객체 하나(+use_think 등 필요한 값 최대 1개)만 받는다."""
    websocket: WebSocket
    data: dict
    conn_key: str
    text: str
    jarvis: dict
    req_id: str
    ctx: object
    turn_id: object
    cancel_ev: object
    emitter: object
    extra_image_paths: list = field(default_factory=list)
    executed: list = field(default_factory=list)
    turn_msgs: list = field(default_factory=list)   # 도구 왕복 메시지(assistant tool_calls·tool 결과) — toolTurn 저장용
    tag: object = None                # _TurnTag — 이 턴의 tool_request에 클라 req_id·순번(보안 S14). None이면 req_id로 만든다
    stream_err: object = None
    preempted: bool = False
    final_emitted: bool = False       # 루프를 끝낸 '마지막' LLM 호출이 문장을 하나라도 냈는가
    final_seq_start: int = 0          # 마지막 LLM 호출이 시작될 때의 emitter.seq — 그 뒤 세그먼트가 마무리 본문
    note_emitted: bool = False        # 가드가 마지막 세그먼트로 NOT_EXECUTED_NOTE를 붙였는가(로그에는 한 줄 따로, 묶음 S12)

    def __post_init__(self):
        """tag를 주지 않았으면 이 턴의 클라 req_id로 만든다 — 순번은 턴 전체(도구 배치 여러 번)에서 이어진다."""
        if self.tag is None:
            self.tag = _TurnTag(self.req_id)
        if not self.tag.user_text:
            self.tag.user_text = str(getattr(self, "text", "") or "")   # 도구 관문이 인자를 사용자가 한 말과 견준다(repeat_guard)


async def _stream_tool_loop(state: _StreamTurnState, use_think: bool) -> None:
    """도구 왕복 while 루프 — LLM 스트리밍 소비 → 도구콜 파싱 → 배치 실행을 반복한다.
    `_run_jarvis_chat_streaming`의 try/finally를 그대로 옮긴 것 — 여기서 재발생(raise)한
    예외는 호출자의 `await`를 그대로 빠져나가 마무리 단계를 건너뛴다(원본과 동일한 흐름)."""
    ctx, emitter, cancel_ev = state.ctx, state.emitter, state.cancel_ev
    guard = done_guard.DoneGuard(state.text, ctx.tools, enabled=not ctx.web_only,    # 허위 완료 가드(묶음 S12·S13)
                                 supported=jarvis_tools.supported_client_tools(state.jarvis), history=ctx.history_users)
    _add_request_hint(ctx, guard)       # 이은 앞 요청이 프롬프트에 없으면 첫 호출부터 알린다(G50)
    repeat_turn = not ctx.web_only and claims.speech_repeat(state.text)     # 말 되풀이 요청 — 클라 행동 도구는 실행하지 않는다(G50)

    try:
        try:
            calls_used = 0
            force_tools = False     # 가드 재시도 — 다음 호출 하나만 tool_choice=required
            first_held = []         # 가드가 버린 첫 답 문장 — 강제 재시도 결과를 받지 않으면 되돌려 내보낸다
            first_reply = ""        # 가드가 버린 첫 답 원문 — 되돌릴 때 꼬리를 붙일지 본다
            echo = None             # 수용된 강제 재시도 뒤 호출의 방출기 — 한마디를 되풀이한 문장은 내보내지 않는다(G47)
            misfired = False        # 이은 요청의 대상 밖 첫 호출을 막고 다시 불렀다(G49)

            async def restore_first():
                """강제 재시도 결과를 쓰지 않을 때 — 버렸던 첫 답을 내보내고, 완료·약속·글자 툴콜이었으면 꼬리를 붙인다. 이은 요청의 대상 밖
                도구를 막고 다시 부른 턴(G49)은 요청한 일이 안 된 것이라 늘 꼬리를, 낸 말이 하나도 없으면 실패 보고를 낸다."""
                for sentence in first_held:
                    await emitter.emit(sentence)
                if misfired and not emitter.emitted:
                    await emitter.emit(jarvis_tools.EMPTY_FINAL_FAILED)
                elif misfired or guard.note_on_restore(first_reply):
                    state.note_emitted = await emitter.emit(done_guard.NOT_EXECUTED_NOTE)
            while True:
                use_tools = ctx.tools if calls_used < ctx.max_calls else []
                # web_only는 매 호출에 입력 이미지를 유지한다(검색 뒤 마무리 답변도 사진을 본다).
                keep_images = calls_used == 0 or ctx.web_only
                image_paths = (ctx.valid_paths if keep_images else []) + state.extra_image_paths
                seq_before = emitter.seq
                state.final_seq_start = seq_before      # 이 호출이 마지막이면 여기부터가 마무리 본문
                echo_mark = len(echo.dropped) if echo is not None else 0     # 이 호출이 건너뛴 되풀이 문장의 시작(G48)
                measured = await _guard_context(ctx, use_tools, use_think, image_paths)
                # 가드가 무장한 턴의 첫 호출은 첫 문장을 붙잡아 판정한다 — 완료·약속·거절이면 답 끝까지 붙잡아 말로 내보내기 전에 버리고,
                # 아니면 그 자리에서 내보낸다(묶음 S13 후속 — done_guard.HOLD_MIN_CHARS·HOLD_MAX_CHARS)
                hold = guard.armed and calls_used == 0 and not guard.retried and bool(use_tools)
                stop_ev = threading.Event() if force_tools else None
                if force_tools:
                    # 강제 재시도는 툴콜이 나올 때까지 내보내지 않는다 — required에서 도구를 안 부르면 같은 말을 되풀이한다(G44)
                    sink = done_guard.RetryBuffer(stop_ev)
                else:
                    out = echo or emitter
                    sink = done_guard.HoldingEmitter(out, judge=guard.suspicious) if hold else out
                msg, turn_err = await _consume_jarvis_stream(
                    ctx.messages, use_tools, use_think, image_paths or None,
                    ctx.tools_tokens if use_tools else 0, ctx.use_lora, cancel_ev, sink,
                    measured, llm_options=_llm_options(ctx, force_tools, use_think), stop_ev=stop_ev)
                forced_call, force_tools = force_tools, False
                msg = msg or {"role": "assistant", "content": ""}      # 반복으로 일찍 끊긴 강제 재시도는 message가 없다
                common.cleanup_temp_images(state.extra_image_paths)
                state.extra_image_paths = []
                if cancel_ev.is_set():
                    break
                if turn_err is not None:
                    if forced_call:
                        await restore_first()           # 강제 재시도가 실패했다 — 재시도 답은 버리고 첫 답 + 꼬리(G44)
                    elif hold:
                        await sink.release()
                    state.stream_err = turn_err
                    break
                calls = _parse_calls(msg, use_tools)
                if forced_call and not calls:
                    # 강제 재시도가 도구 없이 끝났다(생성 상한·같은 문장 반복으로 끊김, G44) — 모은 말은 버리고 첫 답 + 꼬리로 마무리한다
                    guard.mark_retry_capped()
                    logger.info("[JARVIS] 강제 재시도가 도구 없이 끝나 재시도 답을 버리고 첫 답으로 마무리합니다"
                                + (" (같은 문장 반복으로 끊음)" if sink.repeated else ""))
                    await restore_first()
                    state.final_emitted = emitter.seq > seq_before
                    break
                if forced_call and calls and not guard.accepts(calls):
                    # 강제 재시도가 요청 대상이 아닌 도구(또는 행동 요청에 조회 도구만)를 불렀다 — 실행하지 않고 첫 답으로 되돌린다.
                    # 첫 답이 완료·약속이었으면 꼬리를 붙인다(묶음 S12 검토·S13).
                    logger.info("[JARVIS] 강제 재시도 결과가 요청 대상 도구가 아니라 실행하지 않고 첫 답으로 되돌립니다")
                    await restore_first()
                    state.final_emitted = emitter.seq > seq_before
                    break
                if forced_call:
                    # 툴콜이 나왔다 — 모아 둔 한마디를 정화해(태그 조각을 걷고 동작과 이어지는 첫 문장 하나만) 이제 내보낸다(G44·G47·G49)
                    await sink.release(emitter, [c.name for c in calls])
                    if sink.dropped:
                        logger.info(f"[JARVIS] 강제 재시도 한마디에서 {sink.dropped}문장을 뺐습니다(태그 조각·실행 전 완료 주장·물음 등)")
                    echo = done_guard.EchoFilter(emitter, sink.said) if sink.said else None
                kept = _drop_repeat_actions(calls, repeat_turn)
                if len(kept) < len(calls):
                    # 말 되풀이 요청에 클라 행동 도구를 불렀다(G50 — "한 번 더 말해줘"에 set_timer를 또 부른 꼴) — 그 호출은 실행하지 않는다.
                    # 남는 호출(조회·서버)이 없으면 이미 낸 답 글로 끝내고, 턴에 낸 말이 없으면 직전 답을 그대로 되풀이한다
                    logger.info("[JARVIS] 말 되풀이 요청이라 클라 행동 도구 호출은 실행하지 않습니다")
                    calls = kept
                    if not calls:
                        if hold:
                            await sink.release()
                        if not emitter.emitted:
                            for sentence in done_guard.sentences_of(ctx.previous_answer or jarvis_tools.EMPTY_FINAL_FAILED):
                                await emitter.emit(sentence)
                        state.final_emitted = emitter.seq > seq_before
                        break
                if calls and not forced_call and calls_used == 0 and guard.off_target(calls, _runs_on_server):
                    # 재시도 말이 이은 요청의 대상 밖 클라 도구만 불렀다(G49 — 앞 턴이 뷰에 없어 엉뚱한 도구를 고른 꼴) — 실행하지 않고, 붙잡은
                    # 한마디는 버리고, 직전 요청을 알려 도구를 강제해 다시 부른다
                    if hold:
                        first_held = sink.discard()
                    first_reply = msg.get("content") or ""
                    misfired = True
                    guard.mark_retried()
                    force_tools = True
                    _add_request_hint(ctx, guard)
                    logger.info("[JARVIS] 이은 요청의 대상이 아닌 도구만 불러 실행하지 않고 도구를 강제해 다시 부릅니다")
                    continue
                if calls and guard.blocks_calls(calls, _runs_on_server):
                    # 이 기기에 요청 대상 도구가 없는데 클라 도구를 불렀다(강제가 아닌 첫 호출 포함, 리뷰 S13) — 붙잡은 한마디는 버리고, 클라
                    # 도구는 실행하지 않고, 같은 배치의 서버 실행 호출만 돌린 뒤 기기 거절 답으로 끝낸다
                    if hold:
                        sink.discard()
                    logger.info("[JARVIS] 이 기기에 요청 대상 도구가 없는데 클라 도구를 불러 실행하지 않고 기기 거절 답으로 바꿉니다")
                    server_calls = [c for c in calls if _runs_on_server(c)]
                    if server_calls:
                        call_msg = _assistant_tool_calls_message(msg, server_calls)
                        ctx.messages.append(call_msg)
                        batch_msgs = await _dispatch_tool_batch(
                            state.websocket, state.conn_key, server_calls, state.jarvis, "",
                            ctx.tool_timeout, ctx.confirm_wait, ctx.max_calls - calls_used,
                            state.executed, state.extra_image_paths, ctx.turn_cache, cancel_ev=cancel_ev,
                            say_emit=emitter.emit, server_only=ctx.web_only, tag=state.tag, offered=ctx.replay_names)
                        ctx.messages.extend(batch_msgs)
                        state.turn_msgs.append(call_msg)
                        state.turn_msgs.extend(batch_msgs)
                        calls_used += len(server_calls)
                        if cancel_ev.is_set():
                            break
                    state.final_seq_start = emitter.seq       # 마무리 본문은 기기 거절 답
                    await emitter.emit(done_guard.device_refusal(state.text))
                    state.final_emitted = emitter.seq > state.final_seq_start
                    break
                if not calls:
                    reply = msg.get("content") or ""
                    held = hold and sink.holding
                    if use_tools and calls_used == 0:
                        device = guard.device_reply(reply, held=held)
                        if device:
                            # 이 기기에는 요청 대상 도구가 하나도 없다 — 도구를 강제하지 않고 붙잡은 거짓 완료를 기기 거절 답으로 바꾼다
                            sink.discard()
                            logger.info("[JARVIS] 이 기기 도구 목록에 요청 대상 도구가 없어 거짓 완료를 기기 거절 답으로 바꿉니다")
                            await emitter.emit(device)
                            state.final_emitted = emitter.seq > seq_before
                            break
                        if guard.should_retry(reply, held=held):
                            if hold:
                                first_held = sink.discard()
                            first_reply = reply
                            guard.mark_retried()
                            force_tools = True
                            _add_request_hint(ctx, guard)
                            logger.info("[JARVIS] 허위 완료 의심 — 첫 답을 버리고 도구 호출을 강제해 한 번 다시 부릅니다")
                            continue
                    if hold:
                        await sink.release()
                    if echo is not None and emitter.seq == seq_before:
                        # 마무리 답이 전부 한마디의 되풀이였다 — 비우면 서버가 대신 말하게 되니 건너뛴 문장을 그대로 낸다(G48)
                        await echo.restore(echo_mark)
                    if calls_used == 0:
                        mark = guard.still_false(reply)                 # 도구가 한 번도 돌지 않은 채 끝난 턴
                        if not mark and hold and guard.spoken_false(reply, held=held):
                            # 첫 문장이 멀쩡해 내보낸 긴 답이 뒤에서 도구 없이 완료를 말했다 — 이미 말로 나가 다시 부르지 않고 꼬리만
                            logger.info("[JARVIS] 첫 문장을 내보낸 답이 뒤에서 도구 없이 완료를 말해 꼬리를 붙입니다")
                            mark = True
                    else:
                        mark = guard.false_after_tools(reply, state.executed)   # 도구 뒤 2차 검사(묶음 S13 — 재시도 없음)
                        if mark:
                            logger.info("[JARVIS] 도구 뒤 2차 검사 — 행동 도구 없이 완료를 말해 꼬리를 붙입니다")
                    if mark:
                        state.note_emitted = await emitter.emit(done_guard.NOT_EXECUTED_NOTE)
                    # 도구 없이 끝난 호출 = 마무리 호출(예산 소진으로 tools를 뺀 호출도 포함).
                    # 서버가 대신 낸 TOOL_SAY는 세지 않는다 — 이 호출이 낸 세그먼트만 본다.
                    state.final_emitted = emitter.seq > seq_before
                    break
                if hold:
                    await sink.release()        # 툴콜 앞의 한마디 — 붙잡아 둔 문장을 이제 내보낸다
                # 한마디가 이미 음성으로 나간 배치는 say를 명시적으로 비운다(빈 문자열 —
                # None과 구분해 _dispatch_tool_batch의 default_say 보충을 막는다. 게이트 스펙 §2).
                # 수용된 강제 재시도는 모델 원문을 쓰지 않는다 — 정화한 한마디를 냈으면 위처럼 "", 남는 게 없으면 None(기본 문구, G47)
                if emitter.seq > seq_before:
                    say = ""
                elif forced_call:
                    say = None
                else:
                    say = _spoken_part(msg.get("content"))[:_SAY_LIMIT] or None
                call_msg = _assistant_tool_calls_message(msg, calls, content=" ".join(sink.said) if forced_call else None)
                ctx.messages.append(call_msg)
                batch_msgs = await _dispatch_tool_batch(
                    state.websocket, state.conn_key, calls, state.jarvis, say,
                    ctx.tool_timeout, ctx.confirm_wait, ctx.max_calls - calls_used,
                    state.executed, state.extra_image_paths, ctx.turn_cache, cancel_ev=cancel_ev,
                    say_emit=emitter.emit, server_only=ctx.web_only, tag=state.tag,
                    offered=_offered_minus_refused(ctx, guard, calls))
                ctx.messages.extend(batch_msgs)
                state.turn_msgs.append(call_msg)
                state.turn_msgs.extend(batch_msgs)
                calls_used += len(calls)
                if cancel_ev.is_set():
                    break       # 도구 배치 중 취소/선점 — 다음 LLM 호출(model_lock)을 태우지 않는다
        except ToolTurnPreempted:
            logger.info(f"[JARVIS] 진행 중이던 자비스 스트리밍 턴이 새 chat으로 선점됨 (conn={state.conn_key})")
            state.preempted = True
            cancel_ev.set()
        except BaseException:
            cancel_ev.set()     # 오류·태스크 취소 — 프로듀서와 LLM 스트림도 같이 세운다
            raise
    finally:
        stream_sessions.end(state.conn_key, state.turn_id)
        common.cleanup_temp_images(ctx.valid_paths)
        common.cleanup_temp_images(state.extra_image_paths)


async def _stream_finalize(state: _StreamTurnState) -> None:
    """도구 루프가 끝난 뒤 — 무발화 폴백, 무방출 종결, 전문 감정 재분석, chat_end 전송, 로그."""
    ctx, emitter = state.ctx, state.emitter
    was_cancelled = state.cancel_ev.is_set()

    if not was_cancelled and state.stream_err is None and not state.final_emitted and state.executed:
        # 도구는 돌았는데 마지막 LLM 호출이 아무 문장도 내지 않았다 — 서버 한마디만 들려주고
        # 침묵하는 대신 이번 턴 결과대로 짧게 보고한다 (기존 폴백 최종 리뷰 I-1, 결과별 문구는 묶음 S13 후속)
        await emitter.emit(_empty_final_text(ctx, state.executed, state.turn_msgs))

    if not emitter.emitted:
        if state.stream_err is not None:
            raise state.stream_err           # 무방출 오류 — 기존 경로처럼 ws_error (호출자 except)
        # 무방출 종결(선점 포함) — 기존 superseded 계약 (클라 대기 회계 1건)
        await common.send_chat_superseded(state.websocket, state.req_id,
                                   error="superseded" if state.preempted else
                                         ("cancelled" if was_cancelled else ""))
        return

    full_text = " ".join(emitter.emitted)
    cs._log_llm_reply(full_text, cancelled=was_cancelled)
    final_emo = emitter.emo or "neutral"
    try:
        final_emo = await asyncio.to_thread(analyzer.analyze_emotion, full_text)
    except Exception as e:
        logger.warning(f"⚠️ [JARVIS-STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")

    try:
        await state.websocket.send_json({
            "op": "chat_end", "turn_id": state.turn_id, "source": "chat", "llm_response": full_text,
            "emotion": final_emo, "segments": emitter.seq,
            "error": "cancelled" if was_cancelled else
                     ("" if state.stream_err is None else str(state.stream_err)),
            "req_id": state.req_id,
        })
    except Exception:
        pass

    # 선점된 턴은 로그를 남기지 않는다(기존 계약 — 새 chat이 이어서 기록된다).
    if not state.preempted:
        summary_line = jarvis_tools.summarize_calls(state.executed)
        logged_text = full_text
        if state.note_emitted and emitter.emitted and emitter.emitted[-1] == done_guard.NOT_EXECUTED_NOTE:
            # 가드 표시 문장은 로그에 한 줄 따로 — 프롬프트 히스토리 뷰가 [도구] 줄처럼 걷어낸다(memory.strip_tool_summary)
            logged_text = f"{' '.join(emitter.emitted[:-1])}\n{done_guard.NOT_EXECUTED_NOTE}"
        logged_text = f"{logged_text}\n{summary_line}" if summary_line else logged_text
        if was_cancelled:
            logged_text = f"{logged_text}\n{CANCELLED_LOG_MARKER}"   # 일반 경로와 동일한 중단 표식
        # toolTurn의 마무리 본문은 마지막 LLM 호출이 낸 세그먼트만 — 로그 원문(full_text)에는 서버가 대신 낸
        # 한마디(TOOL_SAY·default_say)가 섞여 있어 그대로 되살리면 모델이 그 형식을 흉내 낸다(스펙 2026-09-24 §3).
        # 가드 표시(NOT_EXECUTED_NOTE)도 뺀다 — 학습 데이터에 없는 꼴이다(묶음 S13, 도구 뒤 2차 검사).
        final_segments = emitter.emitted[state.final_seq_start:]
        if state.note_emitted and final_segments and final_segments[-1] == done_guard.NOT_EXECUTED_NOTE:
            final_segments = final_segments[:-1]
        final_text = " ".join(final_segments)
        await common.record_log(state.text, logged_text, final_emo,
                         user_time=state.data.get("user_time"), ws=state.websocket,
                         tool_turn=tool_turn_codec.serialize_tool_turn(state.turn_msgs, final_text),
                         session_id=state.ctx.session_id)
        cs._start_memory_worker()


async def _run_jarvis_chat_streaming(websocket: WebSocket, data: dict, conn_key: str,
                                     text: str, is_emotion: bool, img_ids: list,
                                     use_think: bool, jarvis: dict, *, web_only: bool = False,
                                     turn=None, req_id: str = "", activity_block: str = ""):
    """도구 루프 스트리밍판 (게이트 스펙 §3-3) — 자비스 턴과 일반 채팅(web_only) 턴이 공유한다.
    content는 즉시 문장 방출, 도구 호출은 수집해 기존 왕복 로직 재사용. 도구 전후 문장이
    하나의 turn_id에 이어 붙는다."""
    if not conn_key and not web_only:
        # web_only는 클라 실행 도구를 아예 쓰지 않으므로 연결 키가 없어도 무해하다.
        logger.warning("⚠️ [JARVIS] 연결 키가 비어 있습니다 — tool_result를 받을 수 없어 "
                       "모든 도구 호출이 타임아웃으로 끝납니다.")

    try:
        ctx = await _prepare_tool_context(websocket, text, is_emotion, img_ids, jarvis,
                                          web_only=web_only, activity_block=activity_block)
    except BaseException:
        common.cleanup_temp_images(cs._existing_image_paths(img_ids))   # 준비 단계 예외 — 임시 이미지 누수 방지
        raise
    turn_id, cancel_ev = turn if turn is not None else stream_sessions.begin(conn_key)
    if cancel_ev.is_set():
        # 준비 단계(DB·RAG) 중 선점·취소됨 — LLM·도구를 태우지 않고 무방출 종결 (스펙 §4-2)
        common.cleanup_temp_images(ctx.valid_paths)
        stream_sessions.end(conn_key, turn_id)
        await common.send_chat_superseded(websocket, req_id)
        return
    # 조용한 모드(보고서 F10) — 페이로드 tts:false면 방출기가 합성만 건너뛴다(도구 앞 한마디 세그먼트 포함)
    emitter = SegmentEmitter(websocket, turn_id, cancel_ev, req_id, tts=common.tts_requested(data))
    state = _StreamTurnState(websocket=websocket, data=data, conn_key=conn_key, text=text,
                             jarvis=jarvis, req_id=req_id, ctx=ctx, turn_id=turn_id,
                             cancel_ev=cancel_ev, emitter=emitter)

    await _stream_tool_loop(state, use_think)
    await _stream_finalize(state)
