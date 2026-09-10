# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/oneshot.py
# 활성 프로바이더로 비스트리밍 completion 1회(스펙 4차 §4-1). 관리 서버(컨셉 자동 생성)가 쓴다 —
# Core.ai.llm_handler(무거운 의존)를 절대 import하지 않는다. 취소·스트리밍·원장 기록 없음(사용자가 버튼을 눌러
# 기다리는 1회 호출). 400이면 프로바이더의 retry_payload 사다리를 최대 RETRY_MAX회 잇고, LLMSwitchTransport면
# 원 페이로드로 own_transport(complete)로 넘어간다 — llm_handler의 비스트리밍 루프와 같은 규칙.
# ──────────────────────────────────────────────────────────────────────────────
import re
from typing import List

import requests

from Core.ai.providers import registry
from Core.ai.providers.base import LLMSwitchTransport, LLMUnauthorized, PURPOSE_CONCEPT

RETRY_MAX = 3
_THINK_RE = re.compile(r"<think>.*?</think>\s*", re.S)


def _content(data: dict) -> str:
    try:
        text = (data["choices"][0]["message"].get("content") or "")
    except (KeyError, IndexError, TypeError, AttributeError):
        text = ""
    return _THINK_RE.sub("", str(text)).strip()


def _post(p, payload: dict, timeout) -> dict:
    body = {k: v for k, v in payload.items() if k != "_purpose"}
    resp = requests.post(p.chat_url(), json=body, headers=p.headers(), timeout=timeout)
    code = getattr(resp, "status_code", 200)
    if code in (401, 403):
        raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — LLM 탭에서 API 키를 확인하세요")
    resp.raise_for_status()
    return resp.json()


def complete_once(messages: List[dict], *, max_tokens: int, purpose: str = PURPOSE_CONCEPT, timeout=60) -> str:
    """활성 프로바이더로 messages를 1회 보내고 assistant 본문(추론 태그 제거)을 돌려준다.
    키 없음·401/403 → LLMUnauthorized. 그 외 HTTP 오류는 requests.HTTPError → RuntimeError("HTTP nnn …")."""
    p = registry.active()
    if p.requires_key() and not p.headers().get("Authorization") and not p.headers().get("x-api-key"):
        raise LLMUnauthorized("API 키 미설정 — LLM 탭에서 입력하세요")
    base_payload = p.transform_payload(
        {"model": p.model_name(), "messages": messages, "max_tokens": int(max_tokens), "stream": False}, purpose)
    attempt = base_payload
    for _ in range(RETRY_MAX + 1):
        if p.capabilities.own_transport:
            body = {k: v for k, v in attempt.items() if k != "_purpose"}
            return _content(p.complete(body, purpose, None))
        try:
            return _content(_post(p, attempt, timeout))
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
    raise RuntimeError(f"LLM 요청이 {RETRY_MAX}회 재시도 뒤에도 거부됐습니다")
