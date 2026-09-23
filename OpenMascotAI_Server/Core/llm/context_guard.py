# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/context_guard.py
# 컨텍스트 가드 — 조립된 프롬프트를 llama-server로 실측해 n_ctx에 맞추고, 넘치면 오래된 히스토리 쌍부터 떨군다.
# Core/jarvis/turn.py의 자비스 턴이 fit_messages_to_context를 부른다(로컬 모드 전용 — API 모드는 측정이 None이라 무변경).
# EN: Context guard — measures the rendered prompt via llama-server /apply-template + /tokenize and drops the
#     oldest history pairs until prompt + reserve fits n_ctx. Called from Core/jarvis/turn.py (local mode only).
# ──────────────────────────────────────────────────────────────────────────────
"""컨텍스트 가드 — 조립된 프롬프트를 llama-server로 실측해 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 §2-2~7).

배경: 히스토리 예산은 글자 수 휴리스틱(2.5자≈1토큰)으로 잡히는데 Qwen 한국어 실측은 그보다 1.27배
많고, 자비스 턴은 tools 정의(≈6.6k)까지 실리므로 히스토리가 예산 상한 근처면 프롬프트가 n_ctx를 넘어
llama-server가 400으로 거부하거나 생성이 컨텍스트 끝에서 잘렸다. 여기서는 템플릿 렌더까지 포함한 실제
토큰 수를 재고, 넘치면 오래된 히스토리 쌍부터 떨군다.

fit_messages_to_context는 순수 함수(측정 함수 주입). measure_prompt_tokens가 운영 측정기다.
"""
import logging
from typing import Optional

import requests

import Core.llm.handler as llm_handler
import Core.memory.facts as memory

logger = logging.getLogger(__name__)

RESPONSE_RESERVE_TOKENS = 512      # 도구 호출(say + 호출 1~2건) 또는 마무리 답변 한 턴 분량
IMAGE_MARGIN_TOKENS = 2048         # llm_handler._prepare_llm_payload의 이미지 여유와 동일
MAX_FIT_ROUNDS = 4                 # 드롭→재측정 반복 상한
OVERFLOW_DROP_FACTOR = 1.3         # 휴리스틱 과소를 감안해 초과분보다 넉넉히 뺀다
# /apply-template·/tokenize 각각의 HTTP 타임아웃(초) — 측정은 채팅 턴 앞에 끼므로 오래 기다리지 않는다
MEASURE_TIMEOUT_SEC = 3.0

# 마지막으로 경고한 측정 실패 사유 — 같은 사유가 매 턴 반복되면 로그를 한 번만 남기기 위한 상태(_warn_once)
_last_warned_reason = None


def reset_measure_warning() -> None:
    """테스트용 — 사유별 1회 경고 상태 초기화."""
    global _last_warned_reason
    _last_warned_reason = None


def _warn_once(reason: str) -> None:
    """측정 실패를 사유별로 한 번만 경고한다 — 서버 미기동 같은 사유는 매 턴 반복되므로 로그 폭주를 막는다."""
    global _last_warned_reason
    if reason == _last_warned_reason:
        return
    _last_warned_reason = reason
    logger.warning(f"⚠️ [컨텍스트 가드] 측정 실패 — 휴리스틱으로 진행: {reason}")


def measure_prompt_tokens(messages, tools, use_think) -> Optional[int]:
    """llama-server /apply-template → /tokenize로 실제 프롬프트 토큰 수를 잰다.

    apply-template은 chat/completions와 같은 파서를 쓰므로 tools 렌더·think 프리필까지 포함된
    최종 프롬프트 문자열을 준다. tokenize는 add_special=false(템플릿이 이미 스페셜 토큰을 담고 있다)로
    센다. 미기동·타임아웃·4xx·JSON 이상이면 None — 호출자는 휴리스틱으로 진행한다(스펙 §2-7).
    """
    from Core.llm.providers import registry
    if not registry.active().capabilities.count_tokens:
        return None          # API 모드 — 실측 엔드포인트가 없다. 호출자는 휴리스틱으로 진행(스펙 §5)
    base = llm_handler.LLAMA_SERVER_URL.rstrip("/")
    headers = llm_handler._llm_auth_headers()
    body = {"messages": messages, "chat_template_kwargs": {"enable_thinking": bool(use_think)}}
    if tools:
        body["tools"] = tools
    try:
        r = requests.post(f"{base}/apply-template", json=body, headers=headers,
                          timeout=MEASURE_TIMEOUT_SEC)
        r.raise_for_status()
        prompt = r.json()["prompt"]
        r = requests.post(f"{base}/tokenize", json={"content": prompt, "add_special": False},
                          headers=headers, timeout=MEASURE_TIMEOUT_SEC)
        r.raise_for_status()
        n = len(r.json()["tokens"])
    except Exception as e:      # noqa: BLE001 — 어떤 실패든 가드만 끄고 채팅은 계속
        _warn_once(f"{type(e).__name__}: {e}"[:200])
        return None
    return n


def _block_tokens(block_msgs, tokenizer) -> int:
    """블록 1개의 휴리스틱 토큰 — 평문 content에 assistant tool_calls의 이름·인자까지 더한다(_message_text)."""
    return sum(memory.estimate_tokens(llm_handler._message_text(m), tokenizer) for m in block_msgs)


def _blocks_to_drop(overflow_tokens, history_msgs, blocks, tokenizer) -> int:
    """초과분×계수를 오래된 블록부터 휴리스틱으로 누적해 몇 블록을 뺄지 정한다(최소 1블록)."""
    need = overflow_tokens * OVERFLOW_DROP_FACTOR
    acc = 0
    n = 0
    start = 0
    for size in blocks:
        acc += _block_tokens(history_msgs[start:start + size], tokenizer)
        start += size
        n += 1
        if acc >= need:
            break
    return max(1, n)


def fit_messages_to_context(messages, history, *, tools, use_think, context_tokens,
                            n_images=0, tokenizer=None, measure=None):
    """(맞춘 messages, 남은 history, 측정 토큰 또는 None).

    자비스 턴 직전에 프롬프트가 슬롯 컨텍스트에 들어가는지 실측하고, 넘치면 히스토리를 줄여 돌려준다.
    measure는 테스트 주입용(기본 measure_prompt_tokens), tokenizer는 드롭 블록 수 추정에 쓰는 선택 토크나이저.
    messages = [system, *history, 현재 user, *도구 왕복…]. 원본은 바꾸지 않는다.

    history는 남은 히스토리의 모양 — int(쌍 수, 쌍당 user/assistant 2메시지)이거나 **블록별 메시지 수 리스트**
    (도구 왕복 복원 뷰: user → assistant(tool_calls) → tool → … → assistant, memory.history_block_sizes.
    스펙 2026-09-24 jarvis-history-replay §4). 떨굴 때는 언제나 블록째 뺀다 — 2메시지 단위로 자르면
    assistant(tool_calls) 없이 tool 메시지가 남아 채팅 템플릿이 깨진다. 반환값의 두 번째 항목은 받은 형태 그대로.

    prompt + RESPONSE_RESERVE + IMAGE_MARGIN·n_images ≤ context_tokens가 될 때까지 오래된 블록부터
    떨구고 재측정한다(최대 MAX_FIT_ROUNDS). 측정 실패(None)면 무변경·None. 히스토리가 0블록인데도
    초과면 경고만 남기고 그대로 돌려준다(llama-server 오류가 오늘처럼 표면화된다).
    """
    measure = measure or measure_prompt_tokens
    msgs = list(messages)
    as_pairs = not isinstance(history, list)
    blocks = [2] * int(history) if as_pairs else [int(b) for b in history]
    total_blocks = len(blocks)
    reserve = RESPONSE_RESERVE_TOKENS + IMAGE_MARGIN_TOKENS * int(n_images or 0)
    limit = int(context_tokens) - reserve

    def remaining():
        """호출자가 준 모양 그대로 — int면 남은 쌍 수, 리스트면 남은 블록 크기 목록."""
        return len(blocks) if as_pairs else list(blocks)

    measured = measure(msgs, tools, use_think)
    if measured is None:
        return msgs, remaining(), None
    initial = measured
    rounds = 0
    while measured > limit and blocks and rounds < MAX_FIT_ROUNDS:
        history_msgs = msgs[1:1 + sum(blocks)]
        n = min(len(blocks), _blocks_to_drop(measured - limit, history_msgs, blocks, tokenizer))
        del msgs[1:1 + sum(blocks[:n])]
        blocks = blocks[n:]
        rounds += 1
        measured = measure(msgs, tools, use_think)
        if measured is None:
            return msgs, remaining(), None
    if measured > limit:
        logger.warning(
            f"⚠️ [컨텍스트 가드] 히스토리를 {'모두 ' if not blocks else ''}제외해도 초과 "
            f"(측정 {measured} + 예약 {reserve} > n_ctx {context_tokens}) — "
            f"CONTEXT를 늘리거나 도구 카테고리를 줄이세요")
    elif rounds:
        logger.info(f"[컨텍스트 가드] 히스토리 {total_blocks - len(blocks)}블록 제외 "
                    f"(측정 {initial} → {measured} / n_ctx {context_tokens}, 예약 {reserve})")
    return msgs, remaining(), measured
