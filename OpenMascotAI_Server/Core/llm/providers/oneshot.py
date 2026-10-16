# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/providers/oneshot.py
# 활성 프로바이더로 비스트리밍 completion 1회(스펙 4차 §4-1). 관리 서버(컨셉 자동 생성)가 쓴다 —
# Core.llm.handler(무거운 의존)를 절대 import하지 않는다. 취소·스트리밍·원장 기록 없음(사용자가 버튼을 눌러
# 기다리는 1회 호출). 400이면 프로바이더의 retry_payload 사다리를 최대 RETRY_MAX회 잇고, LLMSwitchTransport면
# 원 페이로드로 own_transport(complete)로 넘어간다 — llm_handler의 비스트리밍 루프와 같은 규칙.
# API 모드 전용(server_config.is_api_mode()): 로컬(LlamaLocalProvider)은 chat_url()/headers()가 llm_handler를 지연
# import하므로 registry.active()보다 먼저 막는다.
# 진입점: Core/manager/concept_gen.py가 complete_once()를 부른다(관리 프로세스).
# EN: One-shot, non-streaming completion through the active provider for the manager process (concept
#     auto-generation). Never imports Core.llm.handler; mirrors its retry/transport-switch rules in miniature.
#     API mode only — called from Core/manager/concept_gen.py.
# ──────────────────────────────────────────────────────────────────────────────
import re
from typing import List, Optional

import requests

import Core.runtime.server_config as server_config
from Core.llm.providers import registry
from Core.llm.providers.base import LLMSwitchTransport, LLMUnauthorized, PURPOSE_CONCEPT
from Core.runtime.ui_text import ui_text

RETRY_MAX = 3            # llm_handler._PROVIDER_RETRY_MAX와 같은 값(import 금지라 별도 상수)
# 닫히지 않은 <think> 블록(max_tokens에서 잘린 추론)도 끝까지 제거한다
_THINK_RE = re.compile(r"<think>.*?(</think>\s*|$)", re.S)


def _content(data: dict) -> str:
    """OpenAI 모양 응답 dict → assistant 본문(추론 <think> 블록 제거·양끝 공백 제거). 모양이 어긋나면 빈 문자열.
    finish_reason=length면 경고만 남긴다(잘린 본문도 그대로 돌려준다)."""
    try:
        choice = data["choices"][0]
        text = (choice["message"].get("content") or "")
    except (KeyError, IndexError, TypeError, AttributeError):
        return ""
    if isinstance(choice, dict) and choice.get("finish_reason") == "length":
        print("⚠️ oneshot: 응답이 max_tokens에서 잘렸습니다(finish_reason=length)")
    return _THINK_RE.sub("", str(text)).strip()


def _post(p, payload: dict, headers: dict, timeout) -> dict:
    """HTTP 경로(own_transport가 아닌 프로바이더)로 chat/completions 1회 POST. 내부 표식 _purpose는 와이어에서 뺀다.
    401/403 → LLMUnauthorized, 그 외 비2xx → requests.HTTPError(호출자가 retry_payload 사다리로 잇는다),
    JSON이 아닌 응답 → RuntimeError."""
    body = {k: v for k, v in payload.items() if k != "_purpose"}
    resp = requests.post(p.chat_url(), json=body, headers=headers, timeout=timeout)
    code = getattr(resp, "status_code", 200)
    if code in (401, 403):
        raise LLMUnauthorized(ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요"))
    resp.raise_for_status()
    try:
        return resp.json()
    except Exception as e:
        raise RuntimeError(ui_text("응답이 JSON이 아닙니다 — base_url을 확인하세요")) from e


def complete_once(messages: List[dict], *, max_tokens: int, purpose: str = PURPOSE_CONCEPT, timeout=60,
                  temperature: Optional[float] = None) -> str:
    """활성 프로바이더로 messages를 1회 보내고 assistant 본문(추론 태그 제거)을 돌려준다.
    키 없음·401/403 → LLMUnauthorized. 그 외 HTTP 오류는 requests.HTTPError → RuntimeError("HTTP nnn …").
    temperature가 주어지면 초기 페이로드에 넣는다(openai_compat의 setdefault가 존중, Anthropic은 temperature를 안 보냄).
    timeout은 HTTP 경로의 requests 타임아웃이자 own_transport의 complete(timeout=)로도 전달된다 — 어댑터는 그 값으로
    자동 재전송 없이 1회만 보낸다(Anthropic SDK 기본 60s·max_retries=2면 긴 생성이 중복 과금될 수 있어서)."""
    # 모드 기준으로 막는다 — capabilities.http_retry는 Anthropic도 False(own_transport)라 판정 기준이 못 된다.
    if not server_config.is_api_mode():
        raise RuntimeError("oneshot은 API 모드 전용입니다 — 로컬 모드에서는 쓸 수 없습니다")   # loc-ignore — 호출 계약 위반(concept_gen이 모드로 먼저 가른다)
    p = registry.active()
    headers = p.headers()
    if p.requires_key() and not headers:
        raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
    initial = {"model": p.model_name(), "messages": messages, "max_tokens": int(max_tokens), "stream": False}
    if temperature is not None:
        initial["temperature"] = float(temperature)
    base_payload = p.transform_payload(initial, purpose)
    attempt = base_payload
    for _ in range(RETRY_MAX + 1):
        if p.capabilities.own_transport:
            body = {k: v for k, v in attempt.items() if k != "_purpose"}
            return _content(p.complete(body, purpose, None, timeout=timeout))
        try:
            return _content(_post(p, attempt, headers, timeout))
        except requests.HTTPError as e:
            try:
                retry = p.retry_payload(e, attempt)
            except LLMSwitchTransport:
                attempt = base_payload           # 재시도 수정 전 페이로드로 own_transport(complete)에서 다시
                continue
            if retry is None:
                code = getattr(getattr(e, "response", None), "status_code", "?")
                text = str(getattr(getattr(e, "response", None), "text", ""))[:200]
                raise RuntimeError(f"HTTP {code} — {text}") from e
            attempt = retry
    raise RuntimeError(ui_text("LLM 요청이 {0}회 재시도 뒤에도 거부됐습니다", RETRY_MAX))
