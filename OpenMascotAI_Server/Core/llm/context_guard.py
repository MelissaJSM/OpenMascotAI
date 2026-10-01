# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/context_guard.py
# 컨텍스트 가드 — 조립된 프롬프트를 llama-server로 실측해 n_ctx에 맞추고, 넘치면 오래된 히스토리 쌍부터 떨군다.
# Core/jarvis/turn.py의 자비스 턴과 기동 프리픽스 워밍업(Core/server/prefix_warmup)이 fit_messages_to_context를 부른다
# (로컬 모드 전용 — API 모드는 측정이 None이라 무변경).
# EN: Context guard — measures the rendered prompt via llama-server /apply-template + /tokenize and drops the
#     oldest history pairs until prompt + reserve fits n_ctx. Called from Core/jarvis/turn.py and the startup prefix
#     warm-up (Core/server/prefix_warmup), local mode only.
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
# 초과분(실측)보다 조금만 더 뺀다 — 블록 경계·메시지 템플릿 몫 오차로 재측정이 한 번 더 도는 일을 줄이는 여유(보고서 P3).
OVERFLOW_DROP_FACTOR = 1.1
# 토크나이저가 없을 때 블록 크기 보정 — 휴리스틱(2.5자≈1토큰)은 실제 토큰을 덜 센다(한국어 실측 1.27~1.6, 스펙 2026-09-07).
# 초과분은 실측인데 블록을 휴리스틱으로 세면 의도의 2배 가까이 떨궜다(초과 1,194에 2,700 제거 — 보고서 P3).
HEURISTIC_UNDERCOUNT = 1.3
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
    """블록 1개를 실측 토큰에 가깝게 센다 — 평문 content에 assistant tool_calls의 이름·인자까지 더한다(_message_text).
    토크나이저가 있으면 그 수, 없으면 휴리스틱 × HEURISTIC_UNDERCOUNT(초과분이 실측이라 같은 기준으로 맞춘다)."""
    raw = sum(memory.estimate_tokens(llm_handler._message_text(m), tokenizer) for m in block_msgs)
    return raw if tokenizer is not None else int(raw * HEURISTIC_UNDERCOUNT)


def _blocks_to_drop(overflow_tokens, history_msgs, blocks, tokenizer) -> int:
    """초과분×계수를 오래된 블록부터 실측 기준 크기(_block_tokens)로 누적해 몇 블록을 뺄지 정한다(최소 1블록)."""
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
                            n_images=0, tokenizer=None, measure=None, view_info=None):
    """(맞춘 messages, 남은 history, 측정 토큰 또는 None).

    자비스 턴 직전에 프롬프트가 슬롯 컨텍스트에 들어가는지 실측하고, 넘치면 히스토리를 줄여 돌려준다.
    measure는 테스트 주입용(기본 measure_prompt_tokens), tokenizer는 드롭 블록 수 추정에 쓰는 선택 토크나이저.
    messages = [system, *history, 현재 user, *도구 왕복…]. 원본은 바꾸지 않는다.

    history는 남은 히스토리의 모양 — int(쌍 수, 쌍당 user/assistant 2메시지)이거나 **블록별 메시지 수 리스트**
    (도구 왕복 복원 뷰: user → assistant(tool_calls) → tool → … → assistant, memory.history_block_sizes.
    스펙 2026-09-24 jarvis-history-replay §4). 떨굴 때는 언제나 블록째 뺀다 — 2메시지 단위로 자르면
    assistant(tool_calls) 없이 tool 메시지가 남아 채팅 템플릿이 깨진다. 반환값의 두 번째 항목은 받은 형태 그대로.

    prompt + RESPONSE_RESERVE + IMAGE_MARGIN·n_images ≤ context_tokens가 될 때까지 오래된 블록부터
    떨구고 재측정한다(최대 MAX_FIT_ROUNDS). 떨굴 양은 초과분 × OVERFLOW_DROP_FACTOR를 실측 기준 블록 크기로 채운다(보고서 P3).
    측정 실패(None)면 무변경·None. 히스토리가 0블록인데도 초과면 경고만 남기고 그대로 돌려준다(llama-server 오류가
    오늘처럼 표면화된다).

    view_info(턴의 첫 LLM 호출만, memory.fetch_chat_context가 채운 것): 블록을 떨궜으면 memory.note_guard_drop으로 뷰
    시작점을 그 뒤로 옮기고, 그 함수가 돌려준 만큼(남은 뷰의 VIEW_CHUNK_RATIO까지) 지금도 더 빼고 다시 잰다(보고서 P1) —
    다음 턴이 이번 프롬프트와 같은 자리에서 시작해 KV 프리픽스가 이어진다. 옮긴 시작점에서 기억 블록(사실 노출)이 달라졌으면
    같은 턴의 system도 view_info["rebuild_system"](실제 턴과 같은 빌더)으로 고친다(_refresh_system) — 바뀌는 턴이 한 번뿐이게.
    고친 system이 커져 다시 넘쳐 더 떨군 몫도 시작점에 반영한다(note_guard_drop chunk=False — 추가 축소 없이 그 블록 수만큼).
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

    def drop_until_fit() -> bool:
        """한도 안이 될 때까지 오래된 블록부터 떨구고 다시 잰다(최대 MAX_FIT_ROUNDS) — 측정이 실패하면 False."""
        nonlocal measured, blocks, rounds
        while measured > limit and blocks and rounds < MAX_FIT_ROUNDS:
            history_msgs = msgs[1:1 + sum(blocks)]
            n = min(len(blocks), _blocks_to_drop(measured - limit, history_msgs, blocks, tokenizer))
            del msgs[1:1 + sum(blocks[:n])]
            blocks = blocks[n:]
            rounds += 1
            measured = measure(msgs, tools, use_think)
            if measured is None:
                return False
        return True

    if not drop_until_fit():
        return msgs, remaining(), None
    extra, refreshed = 0, False
    if rounds and view_info is not None:
        # 떨군 결과를 뷰 시작점에 반영 — 남은 뷰를 한 번 더 줄일 몫(extra)만큼 지금 프롬프트에서도 빼고, 옮긴 시작점 기준
        # 기억 블록이 달라졌으면 system도 이번 턴에 고친 뒤 다시 잰다(다음 턴과 같은 프롬프트 — 재평가 한 번)
        extra = min(len(blocks), memory.note_guard_drop(view_info, total_blocks - len(blocks)))
        if extra:
            del msgs[1:1 + sum(blocks[:extra])]
            blocks = blocks[extra:]
        refreshed = _refresh_system(msgs, view_info)
        if extra or refreshed:
            measured = measure(msgs, tools, use_think)
            if measured is None:
                return msgs, remaining(), None
        # 새로 드러난 사실로 system이 커져 다시 넘치면 더 뺀다(한도를 넘긴 채 보내지 않는다). 더 뺀 몫도 시작점에 반영하되
        # VIEW_CHUNK_RATIO 추가 축소 없이 그 블록 수만큼만 — 다음 턴이 이번에 보낸 히스토리와 같은 자리에서 시작하게(S6 재검토).
        # 옮긴 자리에서 기억 블록이 또 달라지면 system도 다시 고치고 다시 잰다(드롭 상한 MAX_FIT_ROUNDS 안에서 끝난다).
        while measured > limit and blocks and rounds < MAX_FIT_ROUNDS:
            before = len(blocks)
            if not drop_until_fit():
                return msgs, remaining(), None
            memory.note_guard_drop(view_info, before - len(blocks), chunk=False)
            if _refresh_system(msgs, view_info):
                refreshed = True
                measured = measure(msgs, tools, use_think)
                if measured is None:
                    return msgs, remaining(), None
    if measured > limit:
        logger.warning(
            f"⚠️ [컨텍스트 가드] 히스토리를 {'모두 ' if not blocks else ''}제외해도 초과 "
            f"(측정 {measured} + 예약 {reserve} > n_ctx {context_tokens}) — "
            f"CONTEXT를 늘리거나 도구 카테고리를 줄이세요")
    elif rounds:
        pinned = f", 시작점 고정 몫 {extra}블록 포함" if extra else ""   # loc-ignore — 로그
        system_note = ", 기억 블록 갱신" if refreshed else ""   # loc-ignore — 로그
        logger.info(f"[컨텍스트 가드] 히스토리 {total_blocks - len(blocks)}블록 제외{pinned}{system_note} "
                    f"(측정 {initial} → {measured} / n_ctx {context_tokens}, 예약 {reserve})")
    return msgs, remaining(), measured


def _refresh_system(msgs: list, view_info: dict) -> bool:
    """시작점을 옮겨 기억 블록이 달라졌으면(view_info["memory_block"]) 실제 턴과 같은 빌더(view_info["rebuild_system"])로
    system을 다시 만들어 msgs[0]을 바꾼다 — 바꿨으면 True. 예전엔 다음 턴에야 사실 노출이 바뀌어 system부터(자비스는 도구
    정의까지) 다시 평가했다(S6 검토). 훅이 없거나(스텁 경로) 실패하면 그대로 둔다 — 다음 턴에 한 번 더 평가할 뿐이다."""
    rebuild, block = view_info.get("rebuild_system"), view_info.get("memory_block")
    if not callable(rebuild) or block is None or not msgs or msgs[0].get("role") != "system":
        return False
    try:
        content = rebuild(block)
    except Exception as e:      # noqa: BLE001 — system을 못 고쳐도 이번 호출은 그대로 간다
        logger.warning(f"⚠️ [컨텍스트 가드] 기억 블록으로 system을 다시 만들지 못했습니다(다음 턴에 고쳐집니다): {e}")
        return False
    if not isinstance(content, str) or content == msgs[0].get("content"):
        return False
    msgs[0] = {**msgs[0], "content": content}
    return True
