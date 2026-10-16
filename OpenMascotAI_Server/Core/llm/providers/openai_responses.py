# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/openai_responses.py
# OpenAI Responses API 어댑터(스펙 2차 §3) — gpt-6 계열은 /v1/chat/completions에서 도구 호출을 받지 않는다
# (2026-09-10 실측). 인증·헬스·모델 목록·재시도 정책은 OpenAICompatProvider를 상속하고 전송(own_transport)만
# 여기서 맡는다. 내부(OpenAI chat 모양) 페이로드 → Responses 요청, Responses 응답/이벤트 → OpenAI 모양.
# reasoning 항목은 다음 요청에 되돌려야 하므로(store:false) ReplayStore에 툴콜 id로 기억한다.
#   · 요청: system → instructions(합침), user 텍스트/이미지 → input_text/input_image, assistant.tool_calls →
#     function_call(왕복 표에 원본이 있으면 reasoning 포함 원본), role:tool → function_call_output.
#     tools는 평평한 {type,name,description,parameters} 형식. 샘플링(temperature·top_p)은 보내지 않는다
#     (추론 모델이 거부). max_tokens는 용도별 상한(API_MAX_TOKENS)으로 잘라 max_output_tokens에.
#   · 구조화 출력: text.format(json_schema strict) → 400이면 프롬프트 지시로 1회 재시도, 이후 요청도 지시만
#     (_format_unsupported). 다른 400은 그대로 전파.
#   · 자비스 허위 완료 가드의 재시도(내부 tool_choice "required", 묶음 S13)는 tool_choice "required"로 보낸다. 모델이 400으로
#     거부하면 auto로 1회 다시 보내고 이후 요청도 auto(_forced_tool_unsupported) — 로그를 남긴다.
#   · 스트리밍 이벤트 이름(2026-09-10 gpt-6-astra 실측): response.created → response.in_progress →
#     response.output_item.added → response.output_text.delta / response.function_call_arguments.delta … →
#     response.function_call_arguments.done → response.output_item.done → response.completed. max_output_tokens에
#     걸리면 종료 이벤트가 response.incomplete(response.status=incomplete, 완성된 function_call이 실려 올 수 있다 →
#     finish_reason=length라도 tool_calls는 그대로 전달). 오류는 response.failed / error. event: 헤더가 없으면
#     data.type으로 판별(실측은 둘이 항상 같다). 짧은 도구 호출엔 reasoning 항목이 없을 수도 있다 — 왕복 표는
#     output 전체를 그대로 기억하므로 있고 없음에 무관하다.
# 진입점: registry.active()가 kind=responses 프리셋에서 만들거나, OpenAICompatProvider._switch_to_responses가 전환용으로
# 만든다. Core/llm/client.py가 own_transport로 complete/stream을 부른다.
# EN: OpenAI Responses API adapter with own transport (gpt-6 family refuses tools on chat/completions). Inherits
#     auth/health/model listing from OpenAICompatProvider, converts internal chat-shaped payloads to Responses
#     input items (replaying reasoning items via ReplayStore) and maps SSE events back to OpenAI-style deltas.
# ──────────────────────────────────────────────────────────────────────────────
import dataclasses
import json
import time
from typing import Iterator, List, Optional, Tuple

import requests

from Core.llm.providers.base import LLMUnauthorized, PURPOSE_CHAT
from Core.llm.providers.openai_compat import (API_MAX_TOKENS, CAPS as CHAT_CAPS, OpenAICompatProvider,
                                             _parse_error, _schema_instruction, _SCHEMA_NAMES)
from Core.llm.providers.replay_store import ReplayStore
from Core.runtime.ui_text import ui_text

CAPS = dataclasses.replace(CHAT_CAPS, own_transport=True)   # chat 어댑터와 같되 전송은 이 클래스가 맡는다
_TIMEOUT = (10, 60)          # requests (connect, read) 타임아웃(초) — oneshot은 complete(timeout=)로 덮어쓴다
_RETRY_DELAYS = (1.0, 3.0)   # 429/5xx·연결 오류 재시도 간격(초) — 길이가 곧 최대 재시도 횟수(2회)


def _backoff(delay: float, cancel) -> bool:
    """재시도 전 대기 — cancel(threading.Event 호환)이 있으면 wait로 기다려 취소 즉시 깨어난다. True면 취소됨."""
    wait = getattr(cancel, "wait", None) if cancel is not None else None
    if callable(wait):
        wait(delay)
    else:
        time.sleep(delay)
    return cancel is not None and cancel.is_set()


def _is_text_format_error(info: dict) -> bool:
    """400이 text.format(구조화 출력)을 문제 삼는가 — param이 text.*이거나, param 없이 스키마/형식 낱말이 있을 때만.
    param이 input 등 다른 곳을 가리키면(예: "unsupported image format") 사다리를 건드리지 않는다."""
    param = str(info.get("param") or "")
    if param:
        return param.startswith("text")
    msg = str(info.get("message") or "").lower()
    return any(w in msg for w in ("json_schema", "text.format", "schema"))


def _is_tool_choice_error(info: dict) -> bool:
    """400이 tool_choice(도구 강제)를 문제 삼는가 — param이 tool_choice로 시작하거나, 메시지에 tool_choice가 있을 때."""
    return (str(info.get("param") or "").startswith("tool_choice")
            or "tool_choice" in str(info.get("message") or "").lower())


def _data_url_from_part(part: dict) -> str:
    """OpenAI 모양 image_url 파트에서 URL 문자열(data: URL)만 꺼낸다. 없으면 빈 문자열."""
    return str((part.get("image_url") or {}).get("url") or "")


def to_input_items(messages: list, replay: Optional[ReplayStore]) -> Tuple[str, list]:
    """내부 messages → (instructions, input 항목 배열). system은 합쳐 instructions로, assistant.tool_calls는
    왕복 표의 원본이 있으면 그것으로(reasoning 포함), role:tool은 function_call_output으로."""
    systems: List[str] = []
    items: list = []
    for m in messages:
        role = m.get("role")
        content = m.get("content")
        if role == "system":
            if isinstance(content, str) and content:
                systems.append(content)
            continue
        if role == "user":
            parts = []
            if isinstance(content, list):
                for part in content:
                    if not isinstance(part, dict):
                        continue
                    if part.get("type") == "image_url":
                        parts.append({"type": "input_image", "image_url": _data_url_from_part(part)})
                    elif part.get("type") == "text":
                        parts.append({"type": "input_text", "text": part.get("text", "")})
            else:
                parts.append({"type": "input_text", "text": content or ""})
            items.append({"role": "user", "content": parts})
            continue
        if role == "assistant":
            tool_calls = m.get("tool_calls") or []
            original = replay.lookup([tc.get("id") for tc in tool_calls]) if (replay is not None and tool_calls) else None
            if original:
                # 왕복 표 원본(reasoning·message·function_call 전부)이 이 턴을 통째로 대체한다 — content를 따로 붙이면
                # 원본의 message 항목과 중복된다. 원본은 참조 공유 — 여기서 수정하지 않는다.
                items.extend(original)
                continue
            if isinstance(content, str) and content:
                items.append({"role": "assistant", "content": [{"type": "output_text", "text": content}]})
            for tc in tool_calls:
                fn = tc.get("function") or {}
                args = fn.get("arguments")
                items.append({"type": "function_call", "call_id": str(tc.get("id") or ""),
                              "name": fn.get("name", ""),
                              "arguments": args if isinstance(args, str) else json.dumps(args or {}, ensure_ascii=False)})
            continue
        if role == "tool":
            items.append({"type": "function_call_output", "call_id": str(m.get("tool_call_id") or ""),
                          "output": content if isinstance(content, str) else json.dumps(content, ensure_ascii=False)})
    return "\n\n".join(systems), items


def to_tools(tools: Optional[list]) -> list:
    """OpenAI chat 모양 tools({type,function:{…}}) → Responses 평평한 형식({type,name,description,parameters})."""
    out = []
    for t in tools or []:
        fn = t.get("function") or {}
        out.append({"type": "function", "name": fn.get("name", ""), "description": fn.get("description", ""),
                    "parameters": fn.get("parameters") or {"type": "object", "properties": {}}})
    return out


def _output_to_message(output: list) -> Tuple[str, list]:
    """Responses output 항목 배열 → (텍스트, OpenAI chat 모양 tool_calls)."""
    texts, tool_calls = [], []
    for item in output or []:
        t = item.get("type")
        if t == "message":
            for part in item.get("content") or []:
                if part.get("type") == "output_text":
                    texts.append(part.get("text", ""))
        elif t == "function_call":
            tool_calls.append({"id": str(item.get("call_id") or ""), "type": "function",
                               "function": {"name": item.get("name", ""), "arguments": item.get("arguments") or "{}"}})
    return "".join(texts), tool_calls


def _finish_reason(resp: dict, has_tools: bool) -> str:
    """Responses 응답 객체 → OpenAI finish_reason. status=incomplete면 incomplete_details.reason으로 length/content_filter를
    가르고, 완료면 도구 호출 유무로 tool_calls/stop."""
    if resp.get("status") == "incomplete":
        reason = str((resp.get("incomplete_details") or {}).get("reason") or "")
        if "max_output_tokens" in reason:
            return "length"
        if "content_filter" in reason:
            return "content_filter"
        return "stop"
    return "tool_calls" if has_tools else "stop"


def _usage(resp: dict) -> Optional[dict]:
    """Responses usage(input_tokens/output_tokens) → OpenAI 모양 {"prompt_tokens","completion_tokens"}. 없으면 None."""
    u = resp.get("usage") or {}
    if not u:
        return None
    return {"prompt_tokens": u.get("input_tokens"), "completion_tokens": u.get("output_tokens")}


# 자동 전송 전환(2차 §3) 뒤에는 llm_handler가 chat/completions용으로 변환된 페이로드를 그대로 넘긴다 — 아래 두 함수가
# 내부 페이로드와 변환된 페이로드를 모두 받는다. chat 전용 키(stream_options·temperature·top_p·presence_penalty·
# frequency_penalty·reasoning_effort·response_format·tool_choice 문자열·_purpose·model)는 읽지 않으므로 자연히 버려진다.
def _schema_of(payload: dict) -> Optional[dict]:
    """최상위 json_schema(내부 페이로드) 또는 변환된 response_format.json_schema.schema."""
    schema = payload.get("json_schema")
    if schema:
        return schema
    fmt = payload.get("response_format")
    if isinstance(fmt, dict) and fmt.get("type") == "json_schema":
        return (fmt.get("json_schema") or {}).get("schema") or None
    return None


def _requested_max_tokens(payload: dict) -> Optional[int]:
    """max_tokens(내부) 또는 max_completion_tokens(추론 프로필로 변환된 뒤) — 있는 쪽."""
    for k in ("max_tokens", "max_completion_tokens"):
        v = payload.get(k)
        if v:
            try:
                return int(v)
            except (TypeError, ValueError):
                continue
    return None


class OpenAIResponsesProvider(OpenAICompatProvider):
    """OpenAI Responses API 어댑터(own_transport). transform_payload는 부모 것을 그대로 쓰되(chat 모양으로 변환된
    페이로드도 _schema_of/_requested_max_tokens가 읽는다) 전송·응답 변환은 여기서 한다."""
    name = "openai_responses"

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        """registry.active() 또는 OpenAICompatProvider._switch_to_responses가 만든다. 부모 초기화 뒤 CAPS를 own_transport로 바꾼다."""
        super().__init__(preset=preset, base_url=base_url, model=model, context_tokens=context_tokens)
        self.capabilities = CAPS
        self._replay = ReplayStore()
        # text.format(json_schema)을 거부한 뒤 프롬프트 지시만 쓰는 상태(인스턴스 수명)
        self._format_unsupported = False
        # tool_choice "required"(도구 강제)를 거부한 뒤 auto만 쓰는 상태(인스턴스 수명, 묶음 S13)
        self._forced_tool_unsupported = False

    def responses_url(self) -> str:
        """base_url(…/v1) + /responses — _post가 POST한다."""
        return self.base_url + "/responses"

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        """chat/completions 휴리스틱(추론 프로필·stream_options·response_format 사다리·전환)은 이 와이어와 무관 —
        구조화 출력 폴백은 _send_with_format_fallback이 안에서 처리하므로 handler 쪽 재시도는 없다."""
        return None

    # ── 요청 ────────────────────────────────────────────────────────────────
    def _build_request(self, payload: dict, purpose: str) -> dict:
        """내부/변환된 페이로드 → POST /responses 본문. store:false + include reasoning.encrypted_content로 reasoning을
        받아 되돌릴 수 있게 하고, 구조화 출력은 _format_unsupported에 따라 text.format 또는 instructions 지시로."""
        instructions, items = to_input_items(payload.get("messages") or [], self._replay)
        schema = _schema_of(payload)
        if schema and self._format_unsupported:
            instructions = (instructions + "\n\n" if instructions else "") + _schema_instruction(schema)
        cap = API_MAX_TOKENS.get(purpose, API_MAX_TOKENS[PURPOSE_CHAT])
        body = {"model": self.model, "input": items,
                "max_output_tokens": min(_requested_max_tokens(payload) or cap, cap),
                "store": False, "include": ["reasoning.encrypted_content"]}
        if instructions:
            body["instructions"] = instructions
        if payload.get("tools"):
            body["tools"] = to_tools(payload["tools"])
            forced = payload.get("tool_choice") == "required" and not self._forced_tool_unsupported
            body["tool_choice"] = "required" if forced else "auto"
        if schema and not self._format_unsupported:
            body["text"] = {"format": {"type": "json_schema", "name": _SCHEMA_NAMES.get(purpose, "output"),
                                       "schema": schema, "strict": True}}
        if payload.get("stream"):
            body["stream"] = True
        return body

    def _post(self, body: dict, stream: bool, cancel=None, timeout=None):
        """POST /responses — 401/403은 LLMUnauthorized, 429/5xx·연결 오류는 _RETRY_DELAYS만큼 재시도(취소되면 중단),
        그 외 4xx는 본문을 캐시한 뒤 HTTPError 전파(_parse_error가 읽는다).
        timeout(초)이 주어지면 _TIMEOUT 대신 requests 타임아웃으로 쓰고, 읽기 시간 초과는 재시도하지 않는다
        (1회성 긴 생성 — 서버측에서 이미 끝난 요청의 재전송·중복 과금 방지)."""
        if not self.headers():
            raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
        last = None
        req_timeout = _TIMEOUT if timeout is None else timeout
        for i in range(len(_RETRY_DELAYS) + 1):
            try:
                resp = requests.post(self.responses_url(), json=body, headers=self.headers(), timeout=req_timeout, stream=stream)
            except (requests.ConnectionError, requests.Timeout) as e:
                last = e
                if isinstance(e, requests.Timeout) and timeout is not None:
                    raise
                if i < len(_RETRY_DELAYS) and not _backoff(_RETRY_DELAYS[i], cancel):
                    continue
                raise
            code = getattr(resp, "status_code", 200)
            if code in (401, 403):
                resp.close()
                raise LLMUnauthorized(ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요"))
            if (code == 429 or code >= 500) and i < len(_RETRY_DELAYS):
                try:
                    resp.content            # 오류 본문 캐시(취소 시 그대로 올린다)
                except Exception:
                    pass
                resp.close()
                if _backoff(_RETRY_DELAYS[i], cancel):
                    resp.raise_for_status()          # 취소됨 — 마지막 오류를 그대로 올린다(llm_handler._post_checked와 동일)
                    raise RuntimeError(f"Responses HTTP {code} — 취소로 재시도 중단")   # loc-ignore — 취소 경로(요청자가 이미 떠남 — 로그)
                continue
            try:
                resp.raise_for_status()
            except requests.HTTPError:
                try:
                    resp.content            # 오류 본문을 읽어 캐시(닫은 뒤에도 .text 가능)
                except Exception:
                    pass
                resp.close()
                raise
            return resp
        raise last or RuntimeError("unreachable")

    def _send_with_format_fallback(self, payload: dict, purpose: str, stream: bool, cancel=None, timeout=None):
        """_build_request → _post. text.format을 문제 삼는 400이면 _format_unsupported를 켜고 지시문 방식으로, 도구 강제
        (tool_choice "required")를 문제 삼는 400이면 _forced_tool_unsupported를 켜고 auto로 다시 보낸다(각 1회, 묶음 S13).
        다른 HTTPError는 그대로 전파. 반환은 requests.Response(stream=True면 아직 본문을 읽지 않은 상태)."""
        if payload.get("tools") and payload.get("tool_choice") == "required" and self._forced_tool_unsupported:
            print(f"⚠️ {self.model}은(는) 도구 강제(tool_choice required)를 받지 않음 — auto로 보냄(허위 완료 가드 재시도)")
        body = self._build_request(payload, purpose)
        for _ in range(2):
            try:
                return self._post(body, stream, cancel, timeout)
            except requests.HTTPError as e:
                if getattr(e.response, "status_code", None) != 400:
                    raise
                info = _parse_error(e)
                if "text" in body and not self._format_unsupported and _is_text_format_error(info):
                    self._format_unsupported = True
                    print("⚠️ Responses API가 text.format(json_schema)을 거부 — 프롬프트 지시로 재시도(이후 요청도 동일)")
                elif body.get("tool_choice") == "required" and _is_tool_choice_error(info):
                    self._forced_tool_unsupported = True
                    print(f"⚠️ {self.model}이(가) 도구 강제(tool_choice required)를 거부 — auto로 재시도(이후 요청도 동일)")
                else:
                    raise
                body = self._build_request(payload, purpose)
        return self._post(body, stream, cancel, timeout)

    # ── own_transport ────────────────────────────────────────────────────────
    def complete(self, payload: dict, purpose: str, cancel=None, timeout=None) -> dict:
        """비스트리밍 1회(base.complete 계약). status=failed/error는 RuntimeError. 도구 호출이 있으면 output 전체를
        ReplayStore에 기억한다."""
        body_payload = dict(payload); body_payload["stream"] = False
        resp = self._send_with_format_fallback(body_payload, purpose, stream=False, cancel=cancel, timeout=timeout)
        data = resp.json()
        if not isinstance(data, dict):
            raise RuntimeError(ui_text("Responses API 응답이 JSON 객체가 아닙니다"))
        if data.get("status") == "failed" or data.get("error"):
            err = data.get("error") or {}
            msg = (err.get("message") if isinstance(err, dict) else str(err)) or ui_text("Responses API 오류")
            raise RuntimeError(ui_text("Responses API 오류: {0}", msg))
        content, tool_calls = _output_to_message(data.get("output") or [])
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], data.get("output"))
        message = {"role": "assistant", "content": content}
        if tool_calls:
            message["tool_calls"] = tool_calls
        out = {"choices": [{"message": message, "finish_reason": _finish_reason(data, bool(tool_calls))}]}
        usage = _usage(data)
        if usage:
            out["usage"] = usage
        return out

    def stream(self, payload: dict, purpose: str, cancel=None) -> Iterator[dict]:
        """스트리밍(base.stream 계약) — SSE를 직접 파싱해 OpenAI 모양 델타를 yield한다. 이벤트 이름은 event: 줄 또는
        data.type. response.completed/incomplete의 response 객체로 마지막 finish_reason·usage를 만들고, 그 없이 끊기면
        RuntimeError. cancel.is_set()이면 조용히 끝낸다(with resp가 연결을 닫는다)."""
        body_payload = dict(payload); body_payload["stream"] = True
        resp = self._send_with_format_fallback(body_payload, purpose, stream=True, cancel=cancel)
        index_by_item: dict = {}      # output_index → tool_calls index
        final: Optional[dict] = None
        with resp:
            buf = b""
            event_name = ""
            for chunk in resp.iter_content(chunk_size=None):
                if cancel is not None and cancel.is_set():
                    return
                buf += chunk
                while b"\n" in buf:
                    raw, buf = buf.split(b"\n", 1)
                    line = raw.decode("utf-8", errors="replace").rstrip("\r")
                    if line.startswith("event:"):
                        event_name = line[6:].strip(); continue
                    if not line.startswith("data:"):
                        continue
                    try:
                        data = json.loads(line[5:].strip())
                    except json.JSONDecodeError:
                        continue
                    name = event_name or data.get("type", "")
                    event_name = ""               # 이벤트 이름은 바로 다음 data 한 건에만 붙는다
                    if name == "response.output_text.delta":
                        yield {"content": data.get("delta", "")}
                    elif name == "response.output_item.added" and (data.get("item") or {}).get("type") == "function_call":
                        item = data["item"]
                        idx = len(index_by_item)
                        index_by_item[data.get("output_index")] = idx
                        yield {"tool_calls": [{"index": idx, "id": str(item.get("call_id") or ""), "type": "function",
                                               "function": {"name": item.get("name", ""), "arguments": item.get("arguments") or ""}}]}
                    elif name == "response.function_call_arguments.delta":
                        idx = index_by_item.get(data.get("output_index"))
                        if idx is None:
                            continue            # output_item.added를 못 본 항목 — 엉뚱한 툴콜에 붙이지 않는다
                        yield {"tool_calls": [{"index": idx, "function": {"arguments": data.get("delta", "")}}]}
                    elif name == "response.completed":
                        final = data.get("response") or {}
                    elif name in ("response.failed", "response.incomplete", "error"):
                        r = data.get("response") or data
                        if name == "response.incomplete":
                            final = r
                        else:
                            # response.failed는 response.error.message, error 이벤트는 최상위 message
                            msg = ((r.get("error") or {}).get("message")) or r.get("message") or ui_text("Responses 스트림 오류")
                            raise RuntimeError(ui_text("Responses API 오류: {0}", msg))
                    if cancel is not None and cancel.is_set():
                        return
        if final is None:
            raise RuntimeError(ui_text("Responses 스트림이 response.completed 없이 끊겼습니다"))
        _, tool_calls = _output_to_message(final.get("output") or [])
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], final.get("output"))
        done = {"finish_reason": _finish_reason(final, bool(tool_calls))}
        usage = _usage(final)
        if usage:
            done["usage"] = usage
        yield done
