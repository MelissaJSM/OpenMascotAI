# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/anthropic_native.py
# Anthropic(Claude) 네이티브 어댑터(스펙 2차 §4). 공식 `anthropic` SDK는 _client/_call 안에서만 import한다 —
# 관리 프로세스는 헬스·모델 목록만 쓰므로 requests로 GET /v1/models를 친다. 내부(OpenAI chat 모양) 페이로드를
# Messages API로, 응답/스트림 이벤트를 OpenAI 모양으로 바꾼다. thinking 블록은 ReplayStore로 되돌린다.
# 깊이: 자비스 medium·나머지 low(사용자 결정 A안). 구조화 출력은 output_config.format(json_schema).
# 프롬프트 캐싱: system 끝·마지막 도구에 cache_control(자비스 카탈로그 89개가 매 요청 캐시 히트).
#   · temperature/top_p/top_k는 보내지 않는다 — Opus 4.7+·Sonnet 5는 400(SDK 1.x도 키워드에서 뺐다). 관찰 환각 억제는
#     effort low + json_schema + 프롬프트로.
#   · 사다리(effort → format)는 400의 오류 message 텍스트로 판단한다(Anthropic 본문엔 param이 없다 — "output_config:
#     Extra inputs are not permitted"처럼 부모 필드명만 온다). 인스턴스에 기억 — registry가 프리셋/모델 변경 때 새
#     인스턴스를 주므로 자연히 초기화. effort를 거부하는 것으로 아는 모델(Haiku 4.5·Sonnet 4.5)은 처음부터 빼 둔다.
#   · messages.stream()은 컨텍스트 진입(__enter__) 때 HTTP 요청을 보낸다 — 사다리가 그 400도 잡도록 _call 안에서 진입한다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import time
from typing import Iterator, List, Optional, Tuple

import requests

from Core.llm.providers import presets
from Core.llm.providers.base import (Capabilities, LlmProvider, LLMUnauthorized, PURPOSE_CHAT, PURPOSE_JARVIS)
from Core.llm.providers.openai_compat import API_MAX_TOKENS, _schema_instruction
from Core.llm.providers.replay_store import ReplayStore
from Core.runtime.ui_text import ui_fields, ui_text

CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False, count_tokens=False,
                    serialize=False, warmup=False, gate_on_health=False, requires_done=False,
                    local_tokenizer=False, http_retry=False, own_transport=True)
ANTHROPIC_VERSION = "2023-06-01"
HEALTH_TIMEOUT = 5.0
REQUEST_TIMEOUT = 60.0
EFFORT_BY_PURPOSE = {PURPOSE_JARVIS: "medium"}     # 그 외 전부 low
DEFAULT_EFFORT = "low"
REFUSAL_TEXT = "(안전 정책으로 이 요청에는 답할 수 없어요)"   # loc-ignore — 캐릭터 대답 본문으로 대화에 들어간다(스펙 §2 대화 범위 밖)
_CACHE = {"type": "ephemeral"}
_LOCAL_ONLY_KEYS = ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar")
_LADDER_RUNGS = 2          # effort · format — 최대 2번 빼고 재시도
_EFFORT_UNSUPPORTED_PREFIXES = ("claude-haiku-4-5", "claude-sonnet-4-5")     # output_config.effort 거부(첫 요청 낭비 방지)
_FORMAT_REJECT_WORDS = ("output_config.format", "json_schema")   # 맨몸 "format"은 안 본다 — "unsupported image format" 오탐


def _data_url_to_image_block(url: str) -> Optional[dict]:
    if not url.startswith("data:"):
        return None
    head, _, data = url.partition(",")
    media = head[5:].split(";")[0] or "image/jpeg"
    return {"type": "image", "source": {"type": "base64", "media_type": media, "data": data}}


def to_anthropic_messages(messages: list, replay: Optional[ReplayStore]) -> Tuple[str, list]:
    """내부 messages → (system 문자열, Anthropic messages). system은 합치고, role:tool 연속은 다음 user와 한 메시지로.
    빈 text 블록은 API가 거부하므로 버린다."""
    systems: List[str] = []
    out: list = []
    pending_results: list = []      # tool_result 블록 — 다음 user 메시지에 앞세운다

    def flush_user(extra_blocks: list):
        blocks = pending_results + extra_blocks
        pending_results.clear()
        if blocks:
            out.append({"role": "user", "content": blocks})

    for m in messages:
        role, content = m.get("role"), m.get("content")
        if role == "system":
            if isinstance(content, str) and content:
                systems.append(content)
        elif role == "user":
            blocks = []
            if isinstance(content, list):
                for part in content:
                    if part.get("type") == "image_url":
                        b = _data_url_to_image_block(str((part.get("image_url") or {}).get("url") or ""))
                        if b:
                            blocks.append(b)
                    elif part.get("type") == "text" and part.get("text"):
                        blocks.append({"type": "text", "text": part["text"]})
            elif content:
                blocks.append({"type": "text", "text": content})
            flush_user(blocks)
        elif role == "assistant":
            tool_calls = m.get("tool_calls") or []
            original = replay.lookup([tc.get("id") for tc in tool_calls]) if (replay is not None and tool_calls) else None
            if original:
                out.append({"role": "assistant", "content": original})     # 왕복 표 원본은 참조 공유 — 수정하지 않는다
                continue
            blocks = []
            if isinstance(content, str) and content:
                blocks.append({"type": "text", "text": content})
            for tc in tool_calls:
                fn = tc.get("function") or {}
                args = fn.get("arguments")
                try:
                    inp = json.loads(args) if isinstance(args, str) and args.strip() else (args or {})
                except json.JSONDecodeError:
                    inp = {}
                blocks.append({"type": "tool_use", "id": str(tc.get("id") or ""), "name": fn.get("name", ""), "input": inp})
            if blocks:
                out.append({"role": "assistant", "content": blocks})
        elif role == "tool":
            pending_results.append({"type": "tool_result", "tool_use_id": str(m.get("tool_call_id") or ""),
                                    "content": content if isinstance(content, str) else json.dumps(content, ensure_ascii=False)})
    if pending_results:
        flush_user([])
    return "\n\n".join(systems), out


def to_anthropic_tools(tools: Optional[list]) -> list:
    """OpenAI chat 모양 tools → Anthropic {name, description, input_schema}. 마지막 도구에 cache_control(캐시 경계)."""
    out = []
    for t in tools or []:
        fn = t.get("function") or {}
        out.append({"name": fn.get("name", ""), "description": fn.get("description", ""),
                    "input_schema": fn.get("parameters") or {"type": "object", "properties": {}}})
    if out:
        out[-1] = {**out[-1], "cache_control": dict(_CACHE)}
    return out


def _stop_to_finish(stop_reason: Optional[str], has_tools: bool) -> str:
    return {"end_turn": "tool_calls" if has_tools else "stop", "tool_use": "tool_calls", "max_tokens": "length",
            "stop_sequence": "stop", "refusal": "refusal"}.get(stop_reason or "", "stop")


def _block_dict(block) -> dict:
    """SDK 블록 → 다음 요청에 그대로 되돌릴 수 있는 dict. None 필드(citations·caller·toolset_name)와 SDK 전용
    parsed_output은 요청 스키마에 없거나 불필요하므로 뺀다(남기면 400 "extra inputs" 위험)."""
    d = block.model_dump(exclude_none=True) if hasattr(block, "model_dump") else dict(block)
    d.pop("parsed_output", None)
    return d


def _blocks_to_message(content_blocks) -> Tuple[str, list, list]:
    """→ (텍스트, tool_calls(OpenAI 모양), 원본 블록 dict 목록 — thinking 포함, 왕복 표용)"""
    texts, tool_calls, raw = [], [], []
    for b in content_blocks or []:
        d = _block_dict(b)
        raw.append(d)
        if d.get("type") == "text":
            texts.append(d.get("text", ""))
        elif d.get("type") == "tool_use":
            tool_calls.append({"id": str(d.get("id") or ""), "type": "function",
                               "function": {"name": d.get("name", ""), "arguments": json.dumps(d.get("input") or {}, ensure_ascii=False)}})
    return "".join(texts), tool_calls, raw


def _usage_dict(usage) -> Optional[dict]:
    if usage is None:
        return None
    out = {"prompt_tokens": getattr(usage, "input_tokens", None), "completion_tokens": getattr(usage, "output_tokens", None)}
    cache = getattr(usage, "cache_read_input_tokens", None)
    if cache:
        out["cache_read_input_tokens"] = cache
    return out


def _error_message(err) -> str:
    """SDK APIStatusError → 본문 {"error":{"message"}}의 message(없으면 예외 메시지). Anthropic 본문엔 param이 없다."""
    body = getattr(err, "body", None) or {}
    inner = body.get("error") if isinstance(body, dict) else None
    if isinstance(inner, dict) and inner.get("message"):
        return str(inner["message"])
    return str(getattr(err, "message", "") or err)


class AnthropicProvider(LlmProvider):
    name = "anthropic"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        self.preset = preset
        base = presets.base_url_for(preset, base_url) or "https://api.anthropic.com"
        # 사용자가 ".../v1"까지 적어도 "/v1/v1/…"이 되지 않게 끝의 /v1은 떼어 낸다(경로는 이 어댑터가 붙인다)
        self.base_url = base[:-3] if base.endswith("/v1") else base
        self.model = model
        self._context_tokens = int(context_tokens)
        self._replay = ReplayStore()
        # 사다리 상태(인스턴스 수명) — 한 번 거부된 항목은 이후 요청에서도 보내지 않는다
        self._effort_unsupported = str(model or "").startswith(_EFFORT_UNSUPPORTED_PREFIXES)
        self._format_unsupported = False
        self._client_obj = None
        self._client_key: Optional[str] = None      # 클라이언트를 만들 때 쓴 키 — 바뀌면 재생성(재시작 없이 키 교정 반영)

    # ── 공통 ────────────────────────────────────────────────────────────────
    def _key(self) -> Optional[str]:
        from Core.runtime import secrets
        return secrets.get_api_key(presets.key_preset_for(self.preset))

    def requires_key(self) -> bool:
        return True

    def chat_url(self) -> str:
        """기본 계약(LlmProvider) 충족용 — own_transport라 llm_handler가 이 URL로 POST하지 않는다(SDK가 보낸다)."""
        return self.base_url + "/v1/messages"

    def headers(self) -> dict:
        key = self._key()
        return {"x-api-key": key, "anthropic-version": ANTHROPIC_VERSION} if key else {}

    def model_name(self) -> str:
        return self.model

    def context_tokens(self) -> int:
        return self._context_tokens

    def transform_payload(self, payload: dict, purpose: str) -> dict:
        """own_transport라 와이어 변환은 _build_kwargs가 한다 — 여기선 로컬 전용 키만 걷어내고 _purpose를 표시
        (_prepare_llm_payload도 own_transport면 _purpose를 넣지만 이중 안전)."""
        out = {k: v for k, v in payload.items() if k not in _LOCAL_ONLY_KEYS}
        out["_purpose"] = purpose
        return out

    def _client(self):
        """SDK 클라이언트(지연 생성·지연 import) — import 시점엔 미적재; 관리 프로세스는 health/list_models엔 requests만 쓰고
        컨셉 자동 생성(oneshot) 호출 시에만 지연 적재한다."""
        key = self._key() or ""
        if self._client_obj is None or key != self._client_key:
            import anthropic
            self._client_obj = anthropic.Anthropic(api_key=key, base_url=self.base_url,
                                                   timeout=REQUEST_TIMEOUT, max_retries=2)
            self._client_key = key
        return self._client_obj

    # ── 요청 ────────────────────────────────────────────────────────────────
    def _build_kwargs(self, payload: dict, purpose: str) -> dict:
        system, messages = to_anthropic_messages(payload.get("messages") or [], self._replay)
        schema = payload.get("json_schema")
        if schema and self._format_unsupported:
            system = (system + "\n\n" if system else "") + _schema_instruction(schema)
        cap = API_MAX_TOKENS.get(purpose, API_MAX_TOKENS[PURPOSE_CHAT])
        kw: dict = {"model": self.model, "messages": messages,
                    "max_tokens": min(int(payload.get("max_tokens") or cap), cap)}
        if system:
            kw["system"] = [{"type": "text", "text": system, "cache_control": dict(_CACHE)}]
        if payload.get("tools"):
            kw["tools"] = to_anthropic_tools(payload["tools"])
            kw["tool_choice"] = {"type": "auto"}
        output_config: dict = {}
        if not self._effort_unsupported:
            output_config["effort"] = EFFORT_BY_PURPOSE.get(purpose, DEFAULT_EFFORT)
        if schema and not self._format_unsupported:
            output_config["format"] = {"type": "json_schema", "schema": schema}
        if output_config:
            kw["output_config"] = output_config
        return kw

    def _climb_ladder(self, message: str, schema_present: bool) -> bool:
        """400 message를 사다리 한 칸으로 흡수할 수 있으면 상태를 바꾸고 True. 지금 보내고 있는 항목만 후보로 본다.
        effort: "effort" 또는 부모 필드 "output_config"(Extra inputs …). format: output_config.format/json_schema, 또는
        effort를 이미 뺀 뒤의 "output_config"(남은 게 format뿐). 맨몸 "format"은 이미지 400과 겹쳐 안 본다."""
        lowered = message.lower()
        format_open = schema_present and not self._format_unsupported
        # 구체 낱말(output_config.format·json_schema)이 부모 필드 매칭보다 먼저 — "output_config.format: …"는 format 칸
        if format_open and any(w in lowered for w in _FORMAT_REJECT_WORDS):
            return self._drop_format()
        if not self._effort_unsupported and ("effort" in lowered or "output_config" in lowered):
            self._effort_unsupported = True
            print(f"⚠️ {self.model}이(가) output_config.effort를 거부 — 빼고 재시도(이후 요청도 동일)")
            return True
        if format_open and "output_config" in lowered:        # effort는 이미 뺐으니 남은 건 format뿐
            return self._drop_format()
        return False

    def _drop_format(self) -> bool:
        self._format_unsupported = True
        print(f"⚠️ {self.model}이(가) output_config.format(json_schema)을 거부 — 프롬프트 지시로 재시도(이후 요청도 동일)")
        return True

    def _call(self, fn, payload: dict, purpose: str):
        """SDK 호출 + 사다리(effort → format). 401/403은 LLMUnauthorized, 시간 초과는 builtin TimeoutError(HTTP 경로의
        requests.Timeout과 같은 문구로 매핑되도록 — concept_gen), 흡수 못 한 400·그 외 상태 오류·연결 실패는
        RuntimeError(429/5xx 재시도는 SDK max_retries=2가 먼저 한다)."""
        if not self._key():
            raise LLMUnauthorized(ui_text("API 키 미설정 — LLM 탭에서 입력하세요"))
        import anthropic
        schema_present = bool(payload.get("json_schema"))
        for _ in range(_LADDER_RUNGS + 1):
            kw = self._build_kwargs(payload, purpose)
            try:
                return fn(**kw)
            except anthropic.AuthenticationError as e:
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — LLM 탭에서 API 키를 확인하세요", 401)) from e
            except anthropic.PermissionDeniedError as e:
                raise LLMUnauthorized(ui_text("API 키 권한이 없습니다(HTTP {0}) — LLM 탭에서 API 키를 확인하세요", 403)) from e
            except anthropic.BadRequestError as e:
                message = _error_message(e)
                if self._climb_ladder(message, schema_present):
                    continue
                raise RuntimeError(ui_text("Anthropic 요청 거부(400): {0}", message[:200])) from e
            except anthropic.APIStatusError as e:
                raise RuntimeError(ui_text("Anthropic 오류(HTTP {0}): {1}", e.status_code, _error_message(e)[:200])) from e
            except anthropic.APITimeoutError as e:      # APIConnectionError의 하위 — 먼저 잡는다
                raise TimeoutError(ui_text("Anthropic 요청 시간 초과")) from e
            except anthropic.APIConnectionError as e:
                raise RuntimeError(ui_text("Anthropic 연결 실패: {0}", e)) from e
        raise RuntimeError(ui_text("Anthropic 요청이 재시도 뒤에도 거부됐습니다"))

    def _open_stream(self, **kw):
        """messages.stream(**kw)를 만들고 바로 진입한다 — HTTP 요청(과 400)은 진입 때 일어나므로 _call의 사다리 안에 둔다.
        → (컨텍스트 매니저, MessageStream). 호출자가 매니저의 __exit__로 닫는다."""
        cm = self._client().messages.stream(**kw)
        return cm, cm.__enter__()

    # ── own_transport ────────────────────────────────────────────────────────
    def complete(self, payload: dict, purpose: str, cancel=None, timeout=None) -> dict:
        client = self._client()
        if timeout is not None:
            # 명시 타임아웃 = 1회성 긴 생성(oneshot): SDK 기본 60s·max_retries=2면 60s 초과 시 최대 3회 재전송돼
            # 서버측은 이미 생성·과금된 요청이 중복될 수 있다 → 그 값으로 재시도 없이 1회만.
            client = client.with_options(timeout=float(timeout), max_retries=0)
        resp = self._call(client.messages.create, payload, purpose)
        content, tool_calls, raw = _blocks_to_message(resp.content)
        finish = _stop_to_finish(getattr(resp, "stop_reason", None), bool(tool_calls))
        if finish == "refusal":
            print("⚠️ Anthropic 안전 정책 거부(stop_reason=refusal)")
            content = content or REFUSAL_TEXT
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], raw)
        message = {"role": "assistant", "content": content}
        if tool_calls:
            message["tool_calls"] = tool_calls
        out = {"choices": [{"message": message, "finish_reason": finish}]}
        u = _usage_dict(getattr(resp, "usage", None))
        if u:
            out["usage"] = u
        return out

    def stream(self, payload: dict, purpose: str, cancel=None) -> Iterator[dict]:
        cm, stream = self._call(self._open_stream, payload, purpose)
        import anthropic
        index_map: dict = {}         # content_block index → tool_calls index
        stop_reason = None
        final = None
        try:
            for event in self._guarded(stream, anthropic.APIError):
                if cancel is not None and cancel.is_set():
                    return
                et = getattr(event, "type", "")
                if et == "content_block_start":
                    cb = event.content_block
                    if getattr(cb, "type", "") == "tool_use":
                        idx = len(index_map)
                        index_map[event.index] = idx
                        yield {"tool_calls": [{"index": idx, "id": str(cb.id), "type": "function",
                                               "function": {"name": cb.name, "arguments": ""}}]}
                elif et == "content_block_delta":
                    d = event.delta
                    dt = getattr(d, "type", "")
                    if dt == "text_delta":
                        yield {"content": d.text}
                    elif dt == "input_json_delta":
                        idx = index_map.get(event.index, 0)
                        yield {"tool_calls": [{"index": idx, "function": {"arguments": d.partial_json}}]}
                elif et == "message_delta":
                    stop_reason = getattr(event.delta, "stop_reason", None) or stop_reason
            try:
                final = stream.get_final_message()
            except anthropic.APIError as e:
                raise RuntimeError(ui_text("Anthropic 스트림 오류: {0}", e)) from e
        finally:
            cm.__exit__(None, None, None)
        content, tool_calls, raw = _blocks_to_message(final.content)
        finish = _stop_to_finish(stop_reason or getattr(final, "stop_reason", None), bool(tool_calls))
        if finish == "refusal":
            print("⚠️ Anthropic 안전 정책 거부(stop_reason=refusal)")
            yield {"content": REFUSAL_TEXT}
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], raw)
        done = {"finish_reason": finish}
        u = _usage_dict(getattr(final, "usage", None))
        if u:
            done["usage"] = u
        yield done

    @staticmethod
    def _guarded(stream, api_error):
        """이벤트 반복 중 SDK 오류(연결 끊김·중간 error 이벤트)를 RuntimeError로 — 호출자가 다른 프로바이더와 같게 다룬다."""
        it = iter(stream)
        while True:
            try:
                event = next(it)
            except StopIteration:
                return
            except api_error as e:
                raise RuntimeError(ui_text("Anthropic 스트림 오류: {0}", e)) from e
            yield event

    # ── 도달성·모델 목록(관리 프로세스 — SDK 없이) ───────────────────────────
    def models_url(self) -> str:
        return self.base_url + "/v1/models"

    def health(self) -> dict:
        if not self._key():
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — LLM 탭에서 입력하세요")}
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
        r = requests.get(self.models_url(), headers=self.headers(), timeout=HEALTH_TIMEOUT)
        if r.status_code in (401, 403):
            raise PermissionError(ui_text("API 키 거부(HTTP {0})", r.status_code))
        if r.status_code != 200:
            raise RuntimeError(f"HTTP {r.status_code}")
        try:
            body = r.json()
        except ValueError:
            raise RuntimeError(ui_text("응답이 JSON이 아닙니다 — base_url을 확인하세요"))
        data = body.get("data") if isinstance(body, dict) else []
        return sorted(str(m.get("id")) for m in data or [] if isinstance(m, dict) and m.get("id"))
