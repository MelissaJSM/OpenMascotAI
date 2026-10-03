# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/handler.py
# LLM 호출 게이트웨이 — 프로바이더(로컬 llama-server/OpenAI 호환 API) 경유. 토크나이저·토큰 예산·이미지 첨부·KV 슬롯 고정·사실 기억 추출 호출. 프롬프트 조립은 llm_prompts.py.
# HTTP·SSE·재시도·취소는 client.py, payload 조립·이미지·LoRA·토크나이저·워밍업은 payload.py — 이 파일은
# 공개 API(호출부가 쓰는 이름)만 남긴다. 다른 모듈이 llm_handler.X로 읽는 이름은 아래에서 재수출한다.
# 호출처: Core/server/handlers/chat.py(채팅 비스트리밍·스트리밍)·Core/observe/*(관찰·발화·lookup·알림)·
#         Core/memory/worker.py(run_memory_request)·Core/jarvis/turn.py(run_jarvis_turn·stream_jarvis_turn)·
#         Core/server/app.py(기동 시 init_tokenizer·warmup_llm·check_llm_backend_status).
# EN: Public LLM gateway — generate_llm_response (non-streaming, dispatched by InputTypeValue), the chat / plain /
#     Jarvis streaming generators and memory extraction. Re-exports client.py and payload.py names so callers and
#     tests can keep using llm_handler.X.
# ──────────────────────────────────────────────────────────────────────────────
import requests
from typing import List, Optional

from Core.llm import client
from Core.llm import payload
from Core.llm.prompts import (
    OBSERVE_JSON_SCHEMA,
    SPEAK_GRAMMAR,
    LOOKUP_JSON_SCHEMA,
    _build_chat_messages,
    _build_notification_messages,
    _build_observe_messages,
    _build_observe_speak_messages,
    _build_observe_lookup_messages,
)
import Core.runtime.server_config as server_config
import Core.memory.extract as extract

# 재수출 — 다른 모듈이 llm_handler.X로 읽거나(llama_local 프로바이더의 h.LLAMA_SERVER_URL 등)
# 테스트가 llm_handler.X를 직접 부르는 이름들. 실제 정의는 client.py/payload.py에 있다. 이 파일 안에서
# 실제로 호출하는 곳은 client.xxx()·payload.xxx()처럼 모듈 속성으로 조회한다(monkeypatch가
# Core.llm.client/Core.llm.payload를 패치해도 이 파일의 내부 호출이 그대로 반영되도록) — 아래 bare
# import는 재수출(다른 모듈·테스트가 직접 호출하는 용도) 전용이다.
# LLAMA_SERVER_URL·LLAMA_SERVER_MODEL은 providers/llama_local.py가 llm_handler(h) 경유로 읽는다.
from Core.llm.client import (       # noqa: F401 — 재수출
    LLAMA_SERVER_URL,
    LLAMA_SERVER_MODEL,
    model_lock,
    LLMCancelled,
    _ToolCallAssembler,
    check_llm_backend_status,
    reset_grammar_support,
    _llm_auth_headers,
    _provider,
    _chat_url,
    _request_headers,
    _execution_lock,
    _log_usage,
    _close_response,
    _backoff,
    _post_checked,
    _call_llama_server,
    _call_llama_server_cancellable,
    _abort_response_socket,
    _stream_llm_sse_deltas,
    _stream_llm_sse,
    _local_health_status,
    _grammar_rejected,
    _payload_without_grammar,
    _stream_llm_sse_deltas_with_retry,
    _PROVIDER_RETRY_MAX,
)
from Core.llm.payload import (      # noqa: F401 — 재수출
    InputTypeValue,
    SLOT_CHAT,
    SLOT_OBSERVE,
    SLOT_MEMORY,
    SLOT_MISC,
    LLM_STOP_TOKENS,
    JARVIS_STOP_TOKENS,
    init_tokenizer,
    reset_lora_override_cache,
    _configured_lora_ids,
    _lora_off_adapters,
    build_warmup_payload,
    warmup_llm,
    _strip_reasoning_tags,
    _ThinkFilter,
    _jpeg_image_part,
    _encode_image_part,
    _message_text,
    _attach_images,
    _warmup_jpeg_bytes,
    _prepare_llm_payload,
)
# GLOBAL_TOKENIZER는 재수출하지 않는다 — payload.init_tokenizer()가 payload 모듈 자신의 전역을
# 갱신하므로, 여기서 from-import로 복사하면 기동 시점 값(None)에 영구히 고정된다(모듈 전역은 참조가
# 아니라 값이 복사되는 별도 바인딩이라서). 읽는 쪽은 반드시 Core.llm.payload.GLOBAL_TOKENIZER로 접근한다.
# _grammar_unsupported·_lora_off_override도 같은 이유로 재수출하지 않는다 — 각각
# Core.llm.client._grammar_unsupported·Core.llm.payload._lora_off_override로 읽는다.
# 그 밖의 사설 헬퍼·상수·stdlib import(예: client.py/payload.py 내부에서만 쓰는 이름, requests 등)도
# 외부에서 이 파일을 거쳐 읽는 곳이 없어 재수출하지 않는다(외부 참조 0 확인).

__all__ = [
    "LLAMA_SERVER_URL", "LLAMA_SERVER_MODEL", "model_lock", "LLMCancelled", "_ToolCallAssembler",
    "check_llm_backend_status", "reset_grammar_support",
    "_llm_auth_headers", "_provider", "_chat_url", "_request_headers", "_execution_lock", "_log_usage",
    "_close_response", "_backoff", "_post_checked", "_call_llama_server", "_call_llama_server_cancellable",
    "_abort_response_socket", "_stream_llm_sse_deltas", "_stream_llm_sse", "_local_health_status",
    "_grammar_rejected", "_payload_without_grammar", "_stream_llm_sse_deltas_with_retry", "_PROVIDER_RETRY_MAX",
    "InputTypeValue", "SLOT_CHAT", "SLOT_OBSERVE", "SLOT_MEMORY", "SLOT_MISC",
    "LLM_STOP_TOKENS", "JARVIS_STOP_TOKENS",
    "init_tokenizer", "reset_lora_override_cache", "_configured_lora_ids", "_lora_off_adapters",
    "build_warmup_payload", "warmup_llm", "_strip_reasoning_tags",
    "_ThinkFilter", "_jpeg_image_part", "_encode_image_part",
    "_message_text", "_attach_images", "_warmup_jpeg_bytes", "_prepare_llm_payload",
    "generate_llm_response", "generate_chat_response_stream", "stream_plain_response",
    "run_memory_request", "run_jarvis_turn", "stream_jarvis_turn",
]


def _execute_llm_request(messages, image_paths: Optional[List[str]] = None, use_think: bool = False, json_schema: Optional[dict] = None, temperature: Optional[float] = None, id_slot: int = SLOT_CHAT, tools: Optional[list] = None, raw_message: bool = False, extra_prompt_tokens: int = 0, jarvis_turn: bool = False, use_lora: bool = False, lora_off: bool = False, max_response_tokens: Optional[int] = None, cancel=None, measured_prompt_tokens: Optional[int] = None, grammar: Optional[str] = None, purpose: str = "chat", tool_choice: str = "auto"):
    """비스트리밍 LLM 호출 1회의 공통 경로 — payload 조립 → 실행 락 → (취소 가능) 호출 → 프로바이더 재시도 → 응답 정리.

    모든 비스트리밍 진입점(generate_llm_response·run_memory_request·run_jarvis_turn)이 이 함수로 모인다.
    raw_message=True면 content를 정리한 message dict(tool_calls 포함)를, 아니면 정리된 content 문자열을 돌려준다.
    cancel(threading.Event 호환)이 있으면 락 대기 중·스트림 중 취소 시 LLMCancelled — 결과 없이 조용히 끝내는 계약.
    reasoning 태그는 _strip_reasoning_tags로 벗긴다. 응답 모양이 예상과 다르면(KeyError 등) 로그 뒤 그대로 올린다.
    """
    req_payload = payload._prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   json_schema=json_schema, temperature=temperature,
                                   id_slot=id_slot, tools=tools,
                                   extra_prompt_tokens=extra_prompt_tokens,
                                   jarvis_turn=jarvis_turn, use_lora=use_lora, lora_off=lora_off,
                                   max_response_tokens=max_response_tokens,
                                   measured_prompt_tokens=measured_prompt_tokens,
                                   grammar=grammar, purpose=purpose, tool_choice=tool_choice)

    print(f"🚀 LLM 요청 시작 (Model: {req_payload.get('model')} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    try:
        with client._execution_lock():
            if cancel is not None and cancel.is_set():
                print("🛑 LLM 호출 취소 — 사용자 chat에 양보")
                raise LLMCancelled()          # 락 대기 중 취소됨 — 요청을 보내지 않는다

            def _send(p):
                """cancel이 있으면 취소 가능한 스트림 조립 경로, 없으면 단순 POST로 보낸다."""
                return (client._call_llama_server_cancellable(p, cancel) if cancel is not None
                        else client._call_llama_server(p))

            # 프로바이더 재시도 — 로컬: grammar 400이면 문법 없이(스펙 2026-09-10 §3-5). API: 400의 본문에
            # 따라 페이로드를 고쳐 다시 보낸다(추론 모델 프로필·stream_options·스키마 사다리). 한 요청에서
            # 문제가 여러 개 겹칠 수 있어(max_tokens → 다음 파라미터) 최대 _PROVIDER_RETRY_MAX회 이어 간다
            # (2026-09-10 실측: 1회로는 두 번째 400에서 그 턴이 통째로 실패했다).
            # 프로바이더가 LLMSwitchTransport를 던지면(자기 전송으로 전환, 스펙 2차 §3) 재시도 수정 전 페이로드로 다시 보낸다.
            from Core.llm.providers.base import LLMSwitchTransport
            attempt = req_payload
            for _ in range(client._PROVIDER_RETRY_MAX + 1):
                try:
                    response = _send(attempt)
                    break
                except requests.HTTPError as e:
                    try:
                        retry = client._provider().retry_payload(e, attempt)
                    except LLMSwitchTransport:
                        attempt = req_payload            # 재시도 수정 전 페이로드(_purpose 포함)로 되돌린다 — own_transport가 자기 와이어로 변환
                        continue
                    if retry is None:
                        raise
                    attempt = retry
            else:
                raise RuntimeError(f"LLM 요청이 {client._PROVIDER_RETRY_MAX}회 재시도 뒤에도 거부됐습니다")

        choice = response["choices"][0]
        message = choice["message"]
        result = (message.get("content") or "").strip()
        if not result and not message.get("tool_calls"):
            # Gemma4는 reasoning이 max_tokens를 먼저 소진해 content가 빌 수 있다
            print(f"⚠️ content가 비어 있습니다 (finish_reason={choice.get('finish_reason')}) "
                  f"— reasoning이 응답 토큰을 소진했을 수 있습니다.")
        result = payload._strip_reasoning_tags(result)

        if raw_message:
            out = dict(message)
            out["content"] = result
            print(f"🔹 LLM 응답(raw): content={result[:80]!r} tool_calls={len(message.get('tool_calls') or [])}")
            return out

        print(f"🔹 LLM 응답: {result}")
        return result

    except (KeyError, IndexError, TypeError) as e:
        print(f"❌ LLM 응답 파싱 오류: {e}")
        if 'response' in locals(): print(f"Raw Response: {response}")
        raise


def generate_llm_response(user_input, recent_conversation, inputType, emotion, image_paths: Optional[List[str]] = None, use_think: bool = False, memory_block: str = "", cancel=None, speak_level: str = "normal", activity_block: str = "", lookup_query: str = "", lookup_context: str = "", continued: bool = False):
    """inputType(InputTypeValue)별로 프롬프트를 조립해 비스트리밍 호출 1회를 수행하는 공개 진입점.

    OBSERVE/OBSERVE_LOOKUP은 JSON 문자열, OBSERVE_SPEAK/CHAT/NOTIFICATION은 평문을 돌려준다. 알 수 없는 inputType은 None.
    관찰·알림 계열은 cancel로 사용자 chat에 양보한다(LLMCancelled). 아래 주석의 인자별 전용 규칙을 따른다.
    """
    # speak_level(quiet|normal|active|silent)은 OBSERVE_SPEAK 전용이다 — 다른 inputType에서는 쓰이지 않는다.
    # continued(이어지는 구간 발화, 스펙 2026-09-12)도 OBSERVE_SPEAK 전용이다.
    # activity_block(quiet-observe §3-2)은 CHAT 전용이다 — 다른 inputType에서는 쓰이지 않는다.
    # lookup_query·lookup_context는 OBSERVE_LOOKUP 전용이다 — user_input에는 검색 결과 텍스트를 넘기는 관례를 따른다.

    # 🟢 [1] 관찰 호출: 페르소나·히스토리 없는 중립 분석기 + grammar 강제 JSON + LoRA 해제(스펙 2026-09-08 §4)
    # 응답 상한 OBSERVE_MAX_TOKENS(보고서 P6) — 동적 한도대로 두면 버려질 틱도 수천 토큰까지 생성할 수 있다.
    if inputType == InputTypeValue.OBSERVE:
        messages = _build_observe_messages(user_input)
        return _execute_llm_request(messages, image_paths, use_think=False,
                                    json_schema=OBSERVE_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE, lora_off=True,
                                    max_response_tokens=server_config.LLM.OBSERVE_MAX_TOKENS,
                                    cancel=cancel, purpose="observe")

    # 🟢 [1-b] 관찰 발화(단발 경로): 페르소나·LoRA 유지, 텍스트 전용, 평문+<pass> 문법(스펙 2026-09-10 §3-4)
    elif inputType == InputTypeValue.OBSERVE_SPEAK:
        messages = _build_observe_speak_messages(user_input, recent_conversation, level=speak_level,
                                                 memory_block=memory_block, continued=continued)
        return _execute_llm_request(messages, image_paths=None, use_think=False,
                                    grammar=SPEAK_GRAMMAR,
                                    id_slot=SLOT_OBSERVE,
                                    max_response_tokens=server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS,
                                    cancel=cancel, purpose="observe_speak")

    # 🟢 [1-c] 관찰 lookup 요약: 중립·LoRA 해제·텍스트 전용·128토큰(스펙 2026-09-08 observe-lookup §3-2)
    elif inputType == InputTypeValue.OBSERVE_LOOKUP:
        messages = _build_observe_lookup_messages(lookup_query, user_input, context=lookup_context)
        return _execute_llm_request(messages, image_paths=None, use_think=False,
                                    json_schema=LOOKUP_JSON_SCHEMA,
                                    temperature=server_config.LLM.OBSERVE_TEMPERATURE,
                                    id_slot=SLOT_OBSERVE, lora_off=True,
                                    max_response_tokens=server_config.LLM.OBSERVE_LOOKUP_MAX_TOKENS,
                                    cancel=cancel, purpose="observe_lookup")

    # 🟡 [2] 채팅 모드 (RAG 포함)
    elif inputType == InputTypeValue.CHAT:
        has_image = bool(image_paths)
        messages = _build_chat_messages(user_input, recent_conversation, emotion, has_image=has_image,
                                        memory_block=memory_block, activity_block=activity_block)
        print("💬 일반 대화 처리 (Legacy RAG 결합)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT,
                                    purpose="chat")

    # 🟠 [4] 알림 모드 (새로 추가)
    elif inputType == InputTypeValue.NOTIFICATION:
        # memory_block은 하루 첫 인사(보고서 F22)만 넘긴다 — 알림·외부 트리거는 빈 값이라 프롬프트가 예전과 같다
        messages = _build_notification_messages(user_input, emotion, memory_block=memory_block)
        print("🔔 알림 반응 처리 (웹 검색 스킵 적용됨)")
        return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_MISC,
                                    max_response_tokens=server_config.LLM.NOTIFY_MAX_TOKENS,
                                    cancel=cancel, purpose="notification")

    else:
        print(f"❌ 알 수 없는 inputType: {inputType}")
        return None


def generate_chat_response_stream(user_input, recent_conversation, emotion,
                                  image_paths: Optional[List[str]] = None,
                                  use_think: bool = False, memory_block: str = "",
                                  cancel=None, activity_block: str = ""):
    """채팅 전용 스트리밍 생성 — 텍스트 조각을 순서대로 yield한다.

    - 프롬프트 조립·RAG·토큰 예산은 비스트리밍 채팅 경로와 동일(_build_chat_messages
      + _prepare_llm_payload, 슬롯 0).
    - cancel(threading.Event)이 세트되면 다음 조각 경계에서 중단한다.
    - use_think=True면 사고 블록이 닫힐 때까지(<channel|>) 방출을 보류하고,
      끝내 닫히지 않으면 종료 시 _strip_reasoning_tags로 벗겨 방출한다.
    - model_lock은 제너레이터 소진(또는 close)까지 보유한다 — 호출자는 반드시
      끝까지 소비하거나 gen.close()를 불러야 한다.
    """
    has_image = bool(image_paths)
    messages = _build_chat_messages(user_input, recent_conversation, emotion,
                                    has_image=has_image, memory_block=memory_block,
                                    activity_block=activity_block)
    req_payload = payload._prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   id_slot=SLOT_CHAT, purpose="chat")
    req_payload["stream"] = True
    print(f"🚀 LLM 스트리밍 요청 시작 (Model: {req_payload.get('model')} | Think 모드: {'켜짐' if use_think else '꺼짐'})")

    think = payload._ThinkFilter(use_think)
    with client._execution_lock():
        for piece in client._stream_llm_sse(req_payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            out = think.feed(piece)
            if out:
                yield out
    tail = think.flush()
    if tail:
        yield tail


def stream_plain_response(messages, *, id_slot: int, max_response_tokens: int, cancel=None,
                          image_paths: Optional[List[str]] = None, grammar: Optional[str] = None,
                          lora_off: bool = False, purpose: str = "observe_speak"):
    """선톡(관찰 발화·알림) 전용 평문 스트리밍 — content 델타를 순서대로 yield한다(스펙 2026-09-10 §3-4).

    - think는 항상 끔(사고 필터 불필요), json_schema 없음. grammar가 있으면 GBNF로 출력 형태를 강제한다.
      llama-server가 grammar를 400으로 거부하면 문법 없이 1회 재시도하고 이후 요청은 싣지 않는다(§3-5).
    - cancel(threading.Event)은 델타 경계와 프롬프트 평가 대기(SSE 리더 워처) 양쪽에서 본다.
    - model_lock은 제너레이터 소진(또는 close)까지 보유 — 호출자는 반드시 끝까지 소비하거나 close.
    """
    req_payload = payload._prepare_llm_payload(messages, image_paths, use_think=False, id_slot=id_slot,
                                   lora_off=lora_off, max_response_tokens=max_response_tokens,
                                   grammar=grammar, purpose=purpose)
    req_payload["stream"] = True
    print(f"🚀 LLM 평문 스트리밍 요청 시작 (Model: {req_payload.get('model')} | slot={id_slot})")

    with client._execution_lock():
        if cancel is not None and cancel.is_set():
            return
        for delta in client._stream_llm_sse_deltas_with_retry(req_payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            piece = delta.get("content") or ""
            if piece:
                yield piece


def run_memory_request(messages, cancel=None) -> str:
    """사실 기억 추출 전용 호출 — think 끔, temperature 0.2, JSON 스키마 강제(extract.EXTRACT_JSON_SCHEMA),
    응답 상한 MEMORY_EXTRACT_MAX_TOKENS, 기억 슬롯. cancel(워커의 양보 이벤트)이 세트되면 LLMCancelled."""
    return _execute_llm_request(messages, use_think=False, json_schema=extract.EXTRACT_JSON_SCHEMA,
                                temperature=0.2, id_slot=SLOT_MEMORY,
                                max_response_tokens=server_config.LLM.MEMORY_EXTRACT_MAX_TOKENS,
                                cancel=cancel, purpose="memory")


def run_jarvis_turn(messages: list, tools: list, use_think: bool = False,
                    image_paths: Optional[List[str]] = None, extra_prompt_tokens: int = 0,
                    use_lora: bool = False, measured_prompt_tokens: Optional[int] = None,
                    temperature: Optional[float] = None, tool_choice: str = "auto",
                    max_response_tokens: Optional[int] = None) -> dict:
    """자비스 루프 1스텝 — tools를 포함해 채팅 슬롯으로 호출하고 message dict(content·tool_calls)를 돌려준다.
    tools가 비어 있으면(max_calls 초과 마무리 호출) 일반 채팅과 같은 stop/페이로드를 쓴다.
    use_lora=False(기본)면 로드된 페르소나 LoRA를 이 요청에만 scale 0으로 내린다 — 부록 A.
    measured_prompt_tokens는 컨텍스트 가드의 실측값(있으면 응답 한도 계산에 그대로 쓴다).
    temperature(자비스 턴 온도, None이면 기동값)·tool_choice(가드 재시도의 required)는 jarvis/turn이 정한다(묶음 S12).
    max_response_tokens: 응답 상한(가드 강제 재시도의 생성 상한, G44) — None이면 보통 한도."""
    return _execute_llm_request(messages, image_paths, use_think=use_think, id_slot=SLOT_CHAT,
                                tools=tools or None, raw_message=True,
                                extra_prompt_tokens=extra_prompt_tokens, jarvis_turn=True,
                                use_lora=use_lora, measured_prompt_tokens=measured_prompt_tokens,
                                temperature=temperature, tool_choice=tool_choice, purpose="jarvis",
                                max_response_tokens=max_response_tokens)


# content 폴백 방어용 감지 문자열 — 서버 파싱 실패 시 content로 새는 <tool_call> 텍스트. "<function="은 Qwen XML 꼴 툴콜이
# <tool_call 없이 글자로 새는 경우(묶음 S12 — 학습 데이터에 이 꼴을 글자로 쓴 행이 있다) — 말로 내보내지 않고 message.content에만
# 남긴다(jarvis/parse 폴백이 읽을 수 있으면 정상 호출로 실행하고, 못 읽으면 자비스 가드가 다시 부를 대상으로 본다).
_TOOL_CALL_SENTINEL = "<tool_call"
_TOOL_CALL_SENTINELS = (_TOOL_CALL_SENTINEL, "<function=")
_SENTINEL_HOLD = max(len(s) for s in _TOOL_CALL_SENTINELS) - 1     # 조각에 걸쳐 잘려 와도 새지 않게 붙잡는 글자 수


def _sentinel_at(text: str) -> int:
    """text에서 가장 먼저 나오는 툴콜 센티널의 위치(없으면 -1)."""
    hits = [i for i in (text.find(s) for s in _TOOL_CALL_SENTINELS) if i != -1]
    return min(hits) if hits else -1


def stream_jarvis_turn(messages: list, tools: list, use_think: bool = False,
                       image_paths: Optional[List[str]] = None, extra_prompt_tokens: int = 0,
                       use_lora: bool = False, cancel=None,
                       measured_prompt_tokens: Optional[int] = None,
                       temperature: Optional[float] = None, tool_choice: str = "auto",
                       max_response_tokens: Optional[int] = None):
    """자비스 턴 1스텝의 스트리밍판 — 이벤트 튜플을 순서대로 yield한다 (스펙 §3-1).

    ("content", piece): 즉시 방출 가능한 content 조각 (think 필터·<tool_call 방어 통과분)
    ("message", msg):   스트림 종료 — run_jarvis_turn과 동등한 message dict
                        (content=전체 누적 정리본 — 폴백 <tool_call> 포함, tool_calls=조립본[있으면])
    취소(cancel) 시 message 없이 조기 종료한다 — 호출자는 cancel 상태를 확인해야 한다.
    model_lock은 소진/close까지 보유(generate_chat_response_stream과 동일 계약).
    temperature·tool_choice·max_response_tokens는 run_jarvis_turn과 같다(묶음 S12·G44).
    """
    req_payload = payload._prepare_llm_payload(messages, image_paths, use_think=use_think,
                                   id_slot=SLOT_CHAT, tools=tools or None,
                                   extra_prompt_tokens=extra_prompt_tokens,
                                   jarvis_turn=True, use_lora=use_lora,
                                   measured_prompt_tokens=measured_prompt_tokens,
                                   temperature=temperature, tool_choice=tool_choice,
                                   purpose="jarvis", max_response_tokens=max_response_tokens)
    req_payload["stream"] = True
    print(f"🚀 자비스 스트리밍 턴 시작 (tools={len(tools or [])})")

    think = payload._ThinkFilter(use_think)
    assembler = client._ToolCallAssembler()
    content_parts = []      # 방어 이전의 전체 content — message.content 재료(폴백 파서용)
    hold = ""               # <tool_call 부분 걸침 방지 홀드백
    suppress = False        # content에 <tool_call 등장 — 이후 content 이벤트 금지

    with client._execution_lock():
        for delta in client._stream_llm_sse_deltas_with_retry(req_payload, cancel=cancel):
            if cancel is not None and cancel.is_set():
                return
            if delta.get("tool_calls"):
                assembler.feed(delta["tool_calls"])
            piece = delta.get("content") or ""
            if not piece:
                continue
            piece = think.feed(piece)
            if not piece:
                continue
            content_parts.append(piece)
            if suppress:
                continue
            hold += piece
            cut = _sentinel_at(hold)
            if cut != -1:
                suppress = True
                out, hold = hold[:cut], ""
            elif len(hold) > _SENTINEL_HOLD:
                out, hold = hold[:-_SENTINEL_HOLD], hold[-_SENTINEL_HOLD:]
            else:
                continue
            if out:
                yield ("content", out)

    tail = think.flush()
    if tail:
        content_parts.append(tail)
        if not suppress:
            hold += tail
            # flush 경로도 루프와 동일한 센티널 방어 — 미종결 사고 블록의 tail에
            # <tool_call> 텍스트가 통째로 실려 올 수 있다 (품질 리뷰 재현 2026-08-31).
            cut = _sentinel_at(hold)
            if cut != -1:
                suppress = True
                hold = hold[:cut]
    if not suppress and hold:
        yield ("content", hold)

    msg = {"role": "assistant",
           "content": payload._strip_reasoning_tags("".join(content_parts))}
    tool_calls = assembler.result()
    if tool_calls:
        msg["tool_calls"] = tool_calls
    yield ("message", msg)
