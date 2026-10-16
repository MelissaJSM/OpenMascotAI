# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/anthropic_native.py
# Anthropic(Claude) 네이티브 어댑터(스펙 2차 §4). 공식 `anthropic` SDK는 _client/_call 안에서만 import한다 —
# 관리 프로세스는 헬스·모델 목록만 쓰므로 requests로 GET /v1/models를 친다. 내부(OpenAI chat 모양) 페이로드를
# Messages API로, 응답/스트림 이벤트를 OpenAI 모양으로 바꾼다. thinking 블록은 ReplayStore로 되돌린다.
# 깊이: 자비스 medium·나머지 low(사용자 결정 A안). 구조화 출력은 output_config.format(json_schema).
# 프롬프트 캐싱: system 끝·마지막 도구에 cache_control(자비스 카탈로그 89개가 매 요청 캐시 히트). 마지막 히스토리 블록에도 —
#   같은 용도의 직전 호출이 5분 안이거나 같은 턴의 도구 루프 안일 때만(쓰기 1.25배, 보고서 P7).
#   · temperature/top_p/top_k는 보내지 않는다 — Opus 4.7+·Sonnet 5는 400(SDK 1.x도 키워드에서 뺐다). 관찰 환각 억제는
#     effort low + json_schema + 프롬프트로.
#   · 사다리(effort → format)는 400의 오류 message 텍스트로 판단한다(Anthropic 본문엔 param이 없다 — "output_config:
#     Extra inputs are not permitted"처럼 부모 필드명만 온다). 인스턴스에 기억 — registry가 프리셋/모델 변경 때 새
#     인스턴스를 주므로 자연히 초기화. effort를 거부하는 것으로 아는 모델(Haiku 4.5·Sonnet 4.5)은 처음부터 빼 둔다.
#   · messages.stream()은 컨텍스트 진입(__enter__) 때 HTTP 요청을 보낸다 — 사다리가 그 400도 잡도록 _call 안에서 진입한다.
#   · 자비스 허위 완료 가드의 재시도(내부 tool_choice "required", 묶음 S13)는 {"type": "any"}로 보낸다. 강제를 400으로 거부하는
#     모델(Fable 5.1·Mythos 5.1·Opus 5.5·Sonnet 5.5)은 처음부터 auto로 보내고 로그를 남긴다 — 모르는 모델의 거부는 사다리 한 칸.
#     auto로 보내는 재시도는 첫 요청과 입력이 같아지므로 대화 끝에 system 메시지(FORCED_TOOL_NOTE — 대화 중간 system 메시지, 그 네
#     모델이 받는다)로 이번 턴은 도구를 꼭 부르라고 덧붙인다(리뷰 S13). 그것도 400이면 빼고 다시 보낸다(사다리 한 칸). 그 재시도의
#     응답(생각 블록 포함)은 지시까지의 접두에 묶이므로, 다음 요청들(도구 결과·뒤 턴의 히스토리)에도 그 응답 바로 앞에 같은 지시를
#     둔다(_noted — 툴콜 id로 기억, 리뷰 재확인 — 접두가 달라지면 "bound to a different conversation" 400).
# 진입점: registry.active()가 프리셋 kind=anthropic일 때 인스턴스를 만들고, Core/llm/client.py가 own_transport로
# complete/stream을, 관리 서버가 health/list_models를 부른다.
# EN: Native Anthropic (Claude) adapter with own transport — converts internal OpenAI-shaped payloads to the
#     Messages API (and back), keeps thinking blocks via ReplayStore, applies prompt caching, and absorbs 400s
#     for effort/format with a per-instance "ladder". SDK is imported lazily; health/list_models use requests only.
# ──────────────────────────────────────────────────────────────────────────────
import json
import time
from typing import Iterator, List, Optional, Tuple

import requests

from Core.llm.providers import presets
from Core.llm.providers.base import (Capabilities, LlmProvider, LLMUnauthorized, PURPOSE_CHAT, PURPOSE_JARVIS, key_refused)
from Core.llm.providers.openai_compat import API_MAX_TOKENS, _schema_instruction
from Core.llm.providers.replay_store import ReplayStore
from Core.runtime.ui_text import ui_fields, ui_text

CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False, count_tokens=False,
                    serialize=False, warmup=False, gate_on_health=False, requires_done=False,
                    local_tokenizer=False, http_retry=False, own_transport=True)
ANTHROPIC_VERSION = "2023-06-01"     # anthropic-version 헤더(requests 경로) — SDK는 자체 값을 붙인다
HEALTH_TIMEOUT = 5.0                 # health/list_models의 GET /v1/models 타임아웃(초) — 관리 서버 폴링이 오래 막히지 않게
REQUEST_TIMEOUT = 60.0               # SDK 클라이언트 기본 요청 타임아웃(초); oneshot은 complete(timeout=)로 덮어쓴다
EFFORT_BY_PURPOSE = {PURPOSE_JARVIS: "medium"}     # 그 외 전부 low
DEFAULT_EFFORT = "low"
REFUSAL_TEXT = "(안전 정책으로 이 요청에는 답할 수 없어요)"   # loc-ignore — 캐릭터 대답 본문으로 대화에 들어간다(스펙 §2 대화 범위 밖)
_CACHE = {"type": "ephemeral"}       # cache_control 값 — system 끝·마지막 도구·마지막 히스토리 블록에 복사해 붙인다
# 히스토리 중단점(보고서 P7) — 쓰기가 1.25배라 같은 용도의 직전 호출이 이 시간(5분 TTL) 안이었거나 같은 턴의 도구 루프
# 안일 때만 붙인다. 대상은 히스토리가 있는 채팅·자비스 턴뿐이다.
HISTORY_CACHE_WINDOW_S = 300.0
_HISTORY_CACHE_PURPOSES = (PURPOSE_CHAT, PURPOSE_JARVIS)
_MAX_BREAKPOINTS = 4                 # 요청당 cache_control 상한(API 규칙)
_UNCACHEABLE_BLOCKS = ("thinking", "redacted_thinking")   # 중단점을 둘 수 없는 블록 — 그 앞 블록에 둔다
_LOCAL_ONLY_KEYS = ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar")   # llama-server 전용 키 — 와이어에서 뺀다
_LADDER_RUNGS = 4          # effort · format · tool_choice · 끝 system 지시 — 최대 4번 빼고 재시도
# 도구 강제(tool_choice any·tool)를 400으로 거부하는 것으로 알려진 모델 — 'tool_choice: type "tool" and "any" are not supported for
# this model.'(2026-09 기준). 가드 재시도를 auto로 보낸다(첫 요청 낭비 방지 — effort 거부 모델 목록과 같은 방식).
_FORCED_TOOL_UNSUPPORTED_PREFIXES = ("claude-fable-5-1", "claude-mythos-5-1", "claude-opus-5-5", "claude-sonnet-5-5")
_EFFORT_UNSUPPORTED_PREFIXES = ("claude-haiku-4-5", "claude-sonnet-4-5")     # output_config.effort 거부(첫 요청 낭비 방지)
# 도구 강제를 auto로 바꿔 보내는 가드 재시도의 끝 지시 — 대화 끝(마지막 user 뒤)의 system 메시지로 붙인다(리뷰 S13).
FORCED_TOOL_NOTE = "이번 턴은 요청한 작업을 위해 반드시 도구를 호출해야 합니다. 도구를 부르지 않고 답하지 마세요."  # loc-ignore — 모델에게만 보내는 지시
_FORMAT_REJECT_WORDS = ("output_config.format", "json_schema")   # 맨몸 "format"은 안 본다 — "unsupported image format" 오탐


def _data_url_to_image_block(url: str) -> Optional[dict]:
    """OpenAI 모양 image_url의 data: URL → Anthropic base64 image 블록. data: URL이 아니면(원격 URL 등) None으로 버린다."""
    if not url.startswith("data:"):
        return None
    head, _, data = url.partition(",")
    media = head[5:].split(";")[0] or "image/jpeg"
    return {"type": "image", "source": {"type": "base64", "media_type": media, "data": data}}


def to_anthropic_messages(messages: list, replay: Optional[ReplayStore]) -> Tuple[str, list]:
    """내부 messages → (system 문자열, Anthropic messages). system은 합치고, role:tool 연속은 다음 user와 한 메시지로
    (다음이 내용 있는 assistant면 그 앞에 결과만 담은 user로 — 되살린 자비스 히스토리). 빈 text 블록은 API가 거부하므로 버린다."""
    systems: List[str] = []
    out: list = []
    pending_results: list = []      # tool_result 블록 — 다음 user 메시지에 앞세운다

    def flush_user(extra_blocks: list):
        """쌓인 tool_result 블록 뒤에 extra_blocks를 이어 user 메시지 하나로 내보낸다(둘 다 비면 아무것도 안 함)."""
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
                flush_user([])                                                 # 앞 도구 결과는 이 assistant 앞 user로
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
                # 되살린 자비스 히스토리(assistant tool_calls → tool → assistant 본문)는 결과가 tool_use 바로 다음 user에
                # 와야 한다 — 다음 사용자 발화까지 미루면 assistant가 두 번 이어져 API가 거부한다. 빈 assistant(본문 없음)는
                # 변환에서 빠지므로 결과는 다음 user와 합친다.
                flush_user([])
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


def _current_user_index(messages: list) -> Optional[int]:
    """내부 messages에서 이번 턴 사용자 메시지의 번호 — system이나 assistant 바로 뒤에 오는 마지막 user.
    도구 루프의 캡처 안내 user는 tool 바로 뒤라 빠진다. 되살린 히스토리의 도구 왕복은 언제나 assistant(본문, 빈 문자열이어도)로
    끝나므로(memory/tool_turn.replay_messages) 이번 턴 user 앞은 assistant다. 못 찾으면 None."""
    for i in range(len(messages) - 1, -1, -1):
        if messages[i].get("role") == "user" and (i == 0 or messages[i - 1].get("role") in ("system", "assistant")):
            return i
    return None


def _mark_history_end(internal: list, out: list, replay: Optional[ReplayStore], used: int) -> bool:
    """out(변환된 Anthropic messages)의 마지막 히스토리 블록에 cache_control을 붙인다 — 붙였으면 True(보고서 P7).

    히스토리 = 이번 턴 사용자 메시지 앞(system 제외). 그 앞부분만 따로 변환해 개수를 맞추고, 마지막 히스토리 메시지의 블록
    가운데 thinking이 아닌 마지막 블록에 둔다 — 히스토리가 도구 결과로 끝나면 그 결과는 이번 발화와 한 user 메시지로 합쳐지므로
    결과 블록에만 붙인다(이번 발화는 매 턴 시각이 달라 중단점 뒤에 있어야 한다). 왕복 표 원본 블록은 참조 공유라 목록과 블록을
    복사해 표시한다. 이미 쓴 중단점(used)이 상한이면 붙이지 않는다.
    """
    if used >= _MAX_BREAKPOINTS:
        return False
    cur = _current_user_index(internal)
    if cur is None:
        return False
    _, head = to_anthropic_messages(internal[:cur], replay)
    if not head or len(head) > len(out):
        return False
    target = out[len(head) - 1]
    blocks = list(target["content"])
    for j in range(min(len(head[-1]["content"]), len(blocks)) - 1, -1, -1):
        if blocks[j].get("type") not in _UNCACHEABLE_BLOCKS:
            blocks[j] = {**blocks[j], "cache_control": dict(_CACHE)}
            out[len(head) - 1] = {**target, "content": blocks}
            return True
    return False


def _stop_to_finish(stop_reason: Optional[str], has_tools: bool) -> str:
    """Anthropic stop_reason → OpenAI finish_reason. end_turn이라도 tool_use 블록이 있으면 tool_calls로 본다
    (자비스 루프가 finish_reason으로 도구 왕복 여부를 가른다). 모르는 값은 stop."""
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
    """SDK usage 객체 → OpenAI 모양 {"prompt_tokens","completion_tokens"(,"cache_read_input_tokens","cache_write_tokens")}.
    사용량 원장이 읽는다. Anthropic의 input_tokens는 캐시 안 된 나머지뿐이라, 캐시 쓰기(cache_creation_input_tokens —
    캐시 미스 요청에서 system·도구 정의가 통째로 1.25배 과금)도 따로 옮긴다(보고서 D9). 0인 캐시 값은 싣지 않는다."""
    if usage is None:
        return None
    out = {"prompt_tokens": getattr(usage, "input_tokens", None), "completion_tokens": getattr(usage, "output_tokens", None)}
    cache = getattr(usage, "cache_read_input_tokens", None)
    if cache:
        out["cache_read_input_tokens"] = cache
    write = getattr(usage, "cache_creation_input_tokens", None)
    if write:
        out["cache_write_tokens"] = write
    return out


def _error_message(err) -> str:
    """SDK APIStatusError → 본문 {"error":{"message"}}의 message(없으면 예외 메시지). Anthropic 본문엔 param이 없다."""
    body = getattr(err, "body", None) or {}
    inner = body.get("error") if isinstance(body, dict) else None
    if isinstance(inner, dict) and inner.get("message"):
        return str(inner["message"])
    return str(getattr(err, "message", "") or err)


class AnthropicProvider(LlmProvider):
    """Anthropic Messages API 어댑터(own_transport). 사다리 상태(_effort_unsupported·_format_unsupported)와
    ReplayStore는 인스턴스 수명 — registry가 프리셋/모델 변경 때 새 인스턴스를 만들어 초기화한다."""
    name = "anthropic"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        """registry.active()가 server_config.API 값으로 만든다. base_url이 비면 프리셋 기본 주소."""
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
        self._forced_tool_unsupported = str(model or "").startswith(_FORCED_TOOL_UNSUPPORTED_PREFIXES)
        self._system_note_unsupported = False       # 대화 끝 system 메시지(FORCED_TOOL_NOTE)를 거부한 모델(리뷰 S13 — 사다리 한 칸)
        self._noted = ReplayStore()                 # 끝 지시 뒤에 나온 응답의 툴콜 id → True(그 응답 앞에 지시를 계속 둔다)
        self._client_obj = None
        self._client_key: Optional[str] = None      # 클라이언트를 만들 때 쓴 키 — 바뀌면 재생성(재시작 없이 키 교정 반영)
        self._clock = time.monotonic                # 히스토리 중단점의 "직전 호출" 판정 시계(테스트 대역)
        self._last_call_at: dict = {}               # 용도별 마지막 요청 시각(_history_cache_due)

    # ── 공통 ────────────────────────────────────────────────────────────────
    def _key(self) -> Optional[str]:
        """저장된 API 키(secrets) — 매 호출 조회하므로 재시작 없이 키 교정이 반영된다."""
        from Core.runtime import secrets
        return secrets.get_api_key(presets.key_preset_for(self.preset))

    def requires_key(self) -> bool:
        """외부 API — 키 없는 요청은 HTTP 없이 LLMUnauthorized로 막는다."""
        return True

    def chat_url(self) -> str:
        """기본 계약(LlmProvider) 충족용 — own_transport라 llm_handler가 이 URL로 POST하지 않는다(SDK가 보낸다)."""
        return self.base_url + "/v1/messages"

    def headers(self) -> dict:
        """requests 경로(health/list_models)용 헤더. 키가 없으면 빈 dict."""
        key = self._key()
        return {"x-api-key": key, "anthropic-version": ANTHROPIC_VERSION} if key else {}

    def model_name(self) -> str:
        """설정된 Claude 모델 id."""
        return self.model

    def context_tokens(self) -> int:
        """설정값(server_config.API.CONTEXT_TOKENS) 그대로."""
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

    def preload_sdk(self) -> None:
        """메인 서버 기동 워밍업용 — anthropic SDK를 미리 import한다(첫 import 실측 1.3~2.1초가 첫 채팅에 얹히지 않게,
        보고서 A1 #14). 클라이언트는 만들지 않는다 — 키는 첫 요청 때 읽는다(_client). 관리 프로세스는 부르지 않는다."""
        import anthropic  # noqa: F401 — 적재만 한다

    # ── 요청 ────────────────────────────────────────────────────────────────
    def _history_cache_due(self, payload: dict, purpose: str) -> bool:
        """이번 요청에 히스토리 중단점을 둘까(보고서 P7) — 채팅·자비스 용도이고, 같은 용도의 직전 호출이
        HISTORY_CACHE_WINDOW_S 안이었거나 같은 턴의 도구 루프 안(이번 발화 뒤에 도구 왕복이 붙었다)일 때. 쓰기는 1.25배라
        오래 쉬었다 온 첫 호출에는 붙이지 않는다. 요청 시각은 여기서 기록한다(요청마다 한 번 — 사다리 재시도와 무관)."""
        if purpose not in _HISTORY_CACHE_PURPOSES:
            return False
        now = self._clock()
        last = self._last_call_at.get(purpose)
        self._last_call_at[purpose] = now
        messages = payload.get("messages") or []
        cur = _current_user_index(messages)
        if cur is None:
            return False
        return cur < len(messages) - 1 or (last is not None and now - last < HISTORY_CACHE_WINDOW_S)

    def _build_kwargs(self, payload: dict, purpose: str, cache_history: bool = False) -> dict:
        """내부 페이로드 → messages.create/stream 키워드 인자. 사다리 상태를 반영해 effort/format을 넣거나 뺀다
        (format을 뺀 상태면 스키마 지시를 system 끝에 붙인다). 매 시도마다 다시 만든다.
        cache_history면 마지막 히스토리 블록에도 중단점을 둔다(_mark_history_end, 보고서 P7)."""
        internal = payload.get("messages") or []
        system, messages = to_anthropic_messages(internal, self._replay)
        if cache_history:
            _mark_history_end(internal, messages, self._replay,
                              used=(1 if system else 0) + (1 if payload.get("tools") else 0))
        messages = self._keep_notes_in_place(messages)      # 중단점 표시 뒤에 — _mark_history_end는 지시 없는 변환과 자리를 맞춘다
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
            forced = self._forced(payload) and not self._forced_tool_unsupported    # 허위 완료 가드 재시도(묶음 S13)
            kw["tool_choice"] = {"type": "any"} if forced else {"type": "auto"}
            if self._noted_request(payload) and messages and messages[-1].get("role") == "user":
                # 강제를 auto로 바꿔 보낸다 — 첫 요청과 입력이 같지 않게 대화 끝에 도구를 꼭 부르라는 system 메시지(리뷰 S13)
                messages.append({"role": "system", "content": FORCED_TOOL_NOTE})
        output_config: dict = {}
        if not self._effort_unsupported:
            output_config["effort"] = EFFORT_BY_PURPOSE.get(purpose, DEFAULT_EFFORT)
        if schema and not self._format_unsupported:
            output_config["format"] = {"type": "json_schema", "schema": schema}
        if output_config:
            kw["output_config"] = output_config
        return kw

    def _noted_request(self, payload: dict) -> bool:
        """이 요청에 끝 지시를 붙이는가 — 도구 강제를 auto로 바꿔 보내는 가드 재시도이고(지시를 거부한 모델이 아니고) 마지막이 user."""
        internal = payload.get("messages") or []
        return (self._forced(payload) and self._forced_tool_unsupported and not self._system_note_unsupported
                and bool(internal) and internal[-1].get("role") == "user")

    def _keep_notes_in_place(self, messages: list) -> list:
        """끝 지시를 넣은 재시도의 응답(_noted가 툴콜 id를 기억) 바로 앞에 같은 지시를 다시 둔다 — 그 응답의 생각 블록은 지시까지의
        접두에 묶여 있어 다음 요청들도 접두가 같아야 한다(리뷰 재확인). 이미 그 자리에 있으면 두지 않는다."""
        if not len(self._noted):
            return messages
        out: list = []
        for m in messages:
            if m.get("role") == "assistant":
                ids = [b.get("id") for b in (m.get("content") or []) if isinstance(b, dict) and b.get("type") == "tool_use"]
                if ids and self._noted.lookup(ids) and not (out and out[-1].get("role") == "system"):
                    out.append({"role": "system", "content": FORCED_TOOL_NOTE})
            out.append(m)
        return out

    @staticmethod
    def _forced(payload: dict) -> bool:
        """이번 요청이 도구 강제(허위 완료 가드 재시도의 tool_choice "required")인가 — 도구가 실려 있을 때만."""
        return payload.get("tool_choice") == "required" and bool(payload.get("tools"))

    def _climb_ladder(self, message: str, schema_present: bool, forced: bool = False) -> bool:
        """400 message를 사다리 한 칸으로 흡수할 수 있으면 상태를 바꾸고 True. 지금 보내고 있는 항목만 후보로 본다.
        tool_choice: 도구 강제를 보내는 중에 "tool_choice"를 문제 삼으면 auto로(묶음 S13).
        effort: "effort" 또는 부모 필드 "output_config"(Extra inputs …). format: output_config.format/json_schema, 또는
        effort를 이미 뺀 뒤의 "output_config"(남은 게 format뿐). 맨몸 "format"은 이미지 400과 겹쳐 안 본다."""
        lowered = message.lower()
        if (forced and self._forced_tool_unsupported and not self._system_note_unsupported
                and "system" in lowered and "role" in lowered):
            self._system_note_unsupported = True
            print(f"⚠️ {self.model}이(가) 대화 끝 system 메시지를 거부 — 빼고 재시도(이후 요청도 동일, 허위 완료 가드 재시도)")
            return True
        if forced and not self._forced_tool_unsupported and "tool_choice" in lowered:
            self._forced_tool_unsupported = True
            print(f"⚠️ {self.model}이(가) 도구 강제(tool_choice any)를 거부 — auto로 재시도(이후 요청도 동일, 허위 완료 가드 재시도)")
            return True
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
        """사다리 format 칸을 내린다 — 이후 요청은 json_schema 대신 프롬프트 지시. 항상 True(재시도 신호)."""
        self._format_unsupported = True
        print(f"⚠️ {self.model}이(가) output_config.format(json_schema)을 거부 — 프롬프트 지시로 재시도(이후 요청도 동일)")
        return True

    def _call(self, fn, payload: dict, purpose: str, cache_history: bool = False):
        """SDK 호출 + 사다리(effort → format). 401/403은 LLMUnauthorized, 시간 초과는 builtin TimeoutError(HTTP 경로의
        requests.Timeout과 같은 문구로 매핑되도록 — concept_gen), 흡수 못 한 400·그 외 상태 오류·연결 실패는
        RuntimeError(429/5xx 재시도는 SDK max_retries=2가 먼저 한다). cache_history는 _build_kwargs로 넘긴다."""
        if not self._key():
            raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
        import anthropic
        schema_present = bool(payload.get("json_schema"))
        forced = self._forced(payload)
        if forced and self._forced_tool_unsupported:
            print(f"⚠️ {self.model}은(는) 도구 강제(tool_choice any)를 받지 않음 — auto로 보냄(허위 완료 가드 재시도)")
        for _ in range(_LADDER_RUNGS + 1):
            kw = self._build_kwargs(payload, purpose, cache_history)
            try:
                return fn(**kw)
            # 키 거부(401)·모델 권한 없음(403) — 문구는 상태 번호로 가르고 번호는 기록에 남긴다(base.key_refused — SDK 오류의 status_code)
            except anthropic.AuthenticationError as e:
                raise key_refused(getattr(e, "status_code", 401)) from e
            except anthropic.PermissionDeniedError as e:
                raise key_refused(getattr(e, "status_code", 403)) from e
            except anthropic.BadRequestError as e:
                message = _error_message(e)
                if self._climb_ladder(message, schema_present, forced):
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
        """비스트리밍 1회 — messages.create를 사다리 안에서 부르고 OpenAI 모양 응답 dict로 바꾼다. 도구 호출이 있으면
        원본 블록(thinking 포함)을 ReplayStore에 기억한다. cancel은 이 경로에서 쓰지 않는다(SDK 동기 호출)."""
        client = self._client()
        if timeout is not None:
            # 명시 타임아웃 = 1회성 긴 생성(oneshot): SDK 기본 60s·max_retries=2면 60s 초과 시 최대 3회 재전송돼
            # 서버측은 이미 생성·과금된 요청이 중복될 수 있다 → 그 값으로 재시도 없이 1회만.
            client = client.with_options(timeout=float(timeout), max_retries=0)
        resp = self._call(client.messages.create, payload, purpose, self._history_cache_due(payload, purpose))
        content, tool_calls, raw = _blocks_to_message(resp.content)
        finish = _stop_to_finish(getattr(resp, "stop_reason", None), bool(tool_calls))
        if finish == "refusal":
            print("⚠️ Anthropic 안전 정책 거부(stop_reason=refusal)")
            content = content or REFUSAL_TEXT
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], raw)
            if self._noted_request(payload):
                self._noted.remember([tc["id"] for tc in tool_calls], True)
        message = {"role": "assistant", "content": content}
        if tool_calls:
            message["tool_calls"] = tool_calls
        out = {"choices": [{"message": message, "finish_reason": finish}]}
        u = _usage_dict(getattr(resp, "usage", None))
        if u:
            out["usage"] = u
        return out

    def stream(self, payload: dict, purpose: str, cancel=None) -> Iterator[dict]:
        """스트리밍 — SDK 이벤트를 OpenAI 모양 델타로 바꿔 yield한다(base.stream 계약). 스트림 진입은 _call의 사다리
        안에서 일어나고, 컨텍스트 매니저는 finally에서 닫는다. cancel.is_set()이면 델타 없이 조용히 끝낸다."""
        cm, stream = self._call(self._open_stream, payload, purpose, self._history_cache_due(payload, purpose))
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
            if self._noted_request(payload):
                self._noted.remember([tc["id"] for tc in tool_calls], True)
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
        """GET /v1/models 절대 URL — health와 list_models가 도달성 확인에 쓴다."""
        return self.base_url + "/v1/models"

    def health(self) -> dict:
        """도달성 판정(base.health 계약) — 키 없음은 unauthorized, 연결 실패는 down, 그 외 비200은 error.
        SDK 없이 requests로만 GET하므로 관리 프로세스에서 안전하다."""
        if not self._key():
            return {"status": "unauthorized", **ui_fields("detail", "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요")}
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
        """GET /v1/models → 모델 id 정렬 목록(LLM 탭 드롭다운). 401/403은 PermissionError, 그 외 실패는 RuntimeError로
        전파해 연결 테스트 라우트가 사유를 보여준다."""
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
