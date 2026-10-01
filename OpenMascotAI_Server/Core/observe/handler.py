# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/handler.py
# WebSocket op "observe" — 프레임 게이트(프로세스 변경 → 동적 창 → dHash) → 관찰 호출(중립·LoRA 0)
# → 검증·구간 타임라인 → 새 구간이면(또는 적극적 단계에서 화면이 크게 바뀐 이어지는 구간이면)
# 발화 호출(페르소나, 적극성 단계·마지막 발화 참고) → TTS → observe_result.
# 타임라인은 서버 프로세스 수명의 timeline_store에서 얻는다 — 연결이 끊겨도 다음 접속이 잇는다.
# 적극성 단계 "silent"(말 안 함)는 구간은 기록하되 발화 호출을 생략한다.
# 스펙 2026-09-02(observe-gate) §3-4, 2026-09-08(observe-pipeline-v2) §3·§6-6,
# 2026-09-08(observe-speak-level) §3, 2026-09-08(quiet-observe) §3-1·§3-4,
# 2026-09-08(observe-lookup) §3-4(낯선 대상 웹 검색 → 구간 메모),
# 2026-09-12(observe-continued-speak) §3-1 — 적극적 단계는 이어지는 구간도 화면이 크게 바뀌면 발화 후보.
# ws_loop.py의 op 테이블이 handle_observe를 부른다. 한 틱은 _Tick 객체를 공유하는 _stage_* 단계 함수의 연쇄이고,
# 각 단계가 False를 돌려주면 이미 결과 프레임(observe_result 또는 chat_end)이 나간 것이다.
# EN: Handler for the "observe" WebSocket op — one screenshot tick: frame gate → API cost guard → observe LLM
#     (neutral, JSON) → validation/timeline → optional web lookup → speak decision → speak LLM (persona,
#     streaming or one-shot) → TTS → observe_result. Dispatched from server/ws_loop.py; state per client
#     lives in connection.client_states, the timeline in the process-lifetime timeline_store.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import re
import threading
import time
from collections import deque
from dataclasses import dataclass, field
from datetime import datetime
from typing import Any, Optional

from fastapi import WebSocket

import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.llm import usage_ledger
from Core.emotion.analyzer import analyze_emotion
from Core.llm.handler import (generate_llm_response, stream_plain_response, InputTypeValue,
                                 LLMCancelled, SLOT_OBSERVE)
from Core.llm.prompts import (SPEAK_LEVELS, SPEAK_PASS, SPEAK_GRAMMAR, is_speak_pass,
                                 _build_observe_speak_messages)
from Core.speech.tts_client import text_to_speech
from Core.speech.tts_text import clean_for_tts
from Core.speech.audio_store import resolve_temp_image, store_wav
from Core.server.connection import client_states
from Core.observe import support
from Core.observe.frame_gate import compute_dhash
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded, tts_requested
from Core.server.handlers.segment_stream import stream_plain_turn, CANCELLED_LOG_MARKER
from Core.observe.gate import Decision, FrameMeta, GateConfig, ObserveGate
from Core.observe.guard import ObserveApiGuard
from Core.observe.lookup import accept_query, lookup as run_lookup, search_query
from Core.observe.timeline import (
    LOW, UNKNOWN, Observation, Segment, Timeline, timeline_store, normalize_observation, verify_observation,
)
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

_MAX_PROCESS_LEN = 100
_MAX_TITLE_LEN = 200
_LLM_TIMEOUT_SEC = 30.0
# 클라 관찰 워치독 90초 안에 관찰 30s + lookup 14s + 발화 15s + TTS가 들어가야 한다 — 발화는 텍스트 전용 256토큰이라 더 짧게 잡는다.
_SPEAK_TIMEOUT_SEC = 15.0
# 발화 스트리밍 전체 상한(스펙 2026-09-10 §3-6) — _SPEAK_TIMEOUT_SEC는 첫 결정(센티널 판정·첫 세그먼트)까지.
_SPEAK_WALL_SEC = 30.0
_DEFAULT_SPEAK_LEVEL = "normal"
# lookup(검색+요약)은 관찰·발화 사이에 끼어드는 곁가지라 예산을 따로 짧게 잡는다(스펙 observe-lookup §3-5).
_LOOKUP_TIMEOUT_SEC = 14.0
# 이 틱이 시작된 지 이만큼 지났으면 검색을 아예 시작하지 않는다 — 클라 관찰 워치독 90초를 지킨다.
_LOOKUP_TICK_BUDGET_SEC = 30.0
# API 모드 관찰 비용 가드(스펙 3차 §3) — 서버 수명 전역. 오늘 토큰은 사용량 원장에서 읽는다.
# /hb/state가 snapshot()으로 노출하고, 테스트는 이 전역을 바꿔 끼운다.
API_GUARD = ObserveApiGuard(usage_ledger.today_total_tokens)


def _speak_level(data: dict) -> str:
    """관찰 패킷의 speak_level(quiet|normal|active|silent). 없거나 목록 밖이면 normal — 구 클라 호환(스펙 speak-level §3-2)."""
    raw = data.get("speak_level")
    level = str(raw).strip().lower() if isinstance(raw, str) else ""
    return level if level in SPEAK_LEVELS else _DEFAULT_SPEAK_LEVEL


def _new_last_spoken() -> dict:
    """마지막으로 실제 발화한 시각(monotonic)과 내용 — 발화가 나갔을 때만 갱신한다(스펙 speak-level §3-1)."""
    return {"at": None, "text": ""}


def _new_last_ask() -> dict:
    """마지막으로 캐릭터에게 발화를 물어본 시각(monotonic). 캐릭터가 참아도(<pass>) 갱신된다 —
    이어지는 구간 경로의 바닥 간격이 '물어본' 기준이라야 참기 연타가 매 틱 발화 LLM을 부르지 않는다
    (스펙 2026-09-12 §3-2). 발화가 나갔을 때만 갱신하는 last_spoken과 구분한다."""
    return {"at": None}


def _new_speak_stats() -> dict:
    """연결 수명 동안의 발화 회계 — 단계별 수다 정도를 실측으로 보기 위한 누적 카운터(§3-4)."""
    return {"asked": 0, "declined": 0, "spoken": 0}


def _get_state(client_id: str) -> dict:
    """클라별 관찰 상태. 키가 없는 옛 dict(재접속 전 잔존·구 테스트)에는 게이트·타임라인·마지막 발화를 붙인다.
    memo(구 롤링 서술)는 더 쓰지 않는다 — 타임라인이 대신한다(스펙 2026-09-08 §3)."""
    state = client_states.get(client_id)
    if state is None:
        state = {
            "recent_utterances": deque(maxlen=5),  # 최근 발화 (발화 호출에 assistant 턴으로 주입)
            "is_processing": False,
        }
        client_states[client_id] = state
    # setdefault가 아니라 in 검사로 — 매 틱마다 버려질 객체를 새로 만들지 않는다.
    if "gate" not in state:
        state["gate"] = ObserveGate()                # 프레임 게이트·last_hash (연결 수명, 스펙 §5-3)
    if "last_spoken" not in state:
        state["last_spoken"] = _new_last_spoken()    # 마지막으로 실제 발화한 시각·내용
    if "last_ask" not in state:
        state["last_ask"] = _new_last_ask()          # 마지막으로 물어본 시각(이어지는 구간 바닥 간격)
    if "speak_stats" not in state:
        state["speak_stats"] = _new_speak_stats()    # asked/declined/spoken 카운터(실측용)
    # 매 틱 저장소에서 다시 얻는다(in 검사로 건너뛰지 않는다) — 저장소가 서버 수명·클라 재접속을
    # 잇고(스펙 2026-09-08 quiet-observe §3-1), LRU가 매 틱 최신화되어 축출 뒤 고아 참조를 막는다.
    # 저장소에 아직 없는데 state에는 있으면(테스트 등이 직접 심은 객체) 그 객체를 저장소에 등록한다.
    if timeline_store.peek(client_id) is None and state.get("timeline") is not None:
        timeline_store.put(client_id, state["timeline"])
    state["timeline"] = timeline_store.get(client_id)
    if "recent_utterances" not in state:
        state["recent_utterances"] = deque(maxlen=5)
    return state


def _frame_meta(data: dict) -> FrameMeta:
    """클라가 붙인 활성 창 정보. 없거나 비면 '메타 없음' — 구 클라 호환(스펙 §4-2).
    창 제목에 줄바꿈이 들어가면 프롬프트 블록을 위조할 수 있으므로 공백을 한 칸으로 접는다."""
    process = re.sub(r"\s+", " ", str(data.get("process") or "")).strip()[:_MAX_PROCESS_LEN]
    title = re.sub(r"\s+", " ", str(data.get("title") or "")).strip()[:_MAX_TITLE_LEN]
    return FrameMeta(process=process, title=title)


def _log_gate(client_id: str, decision: Decision, meta: FrameMeta, level: str, since_last,
              llm_ms=None, speak_ms=None, stream_ms=None, speak=None, lookup_q=None, note=None,
              reason=None) -> None:
    """틱 로그 한 줄(스펙 2026-09-02 §3-5, 2026-09-08 speak-level §3-4, observe-lookup §3-5) —
    임계값·수다 정도 튜닝 근거. 관찰 호출(llm)과 발화 호출(speak_llm)의 소요는 따로 찍는다 —
    두 호출의 비용을 나눠 봐야 한다. 스트리밍 발화는 speak_llm이 첫 세그먼트까지, stream이 전체
    소요(스펙 2026-09-10 §3-6; 단발 경로는 '-'). lookup은 검색어와 메모 결과(yes|no|cached)를 남긴다."""
    dist = "-" if decision.distance is None else decision.distance
    proc = meta.process or "-"
    llm = "-" if llm_ms is None else f"{llm_ms:.0f}ms"
    spk_llm = "-" if speak_ms is None else f"{speak_ms:.0f}ms"
    stream = "-" if stream_ms is None else f"{stream_ms:.0f}ms"
    spk = "-" if speak is None else speak
    since = "-" if since_last is None else f"{since_last:.0f}s"
    logger.info(f"👀 Observe gate[{client_id}]: {decision.action}/{decision.rule} dist={dist} "
                f"proc={proc} level={level} since_last={since} "
                f"llm={llm} speak_llm={spk_llm} stream={stream} speak={spk} "
                f"lookup={lookup_q or '-'} note={note or '-'} reason={reason or '-'}")


def _log_speak_stats(client_id: str, stats: dict) -> None:
    """발화 카운터 한 줄 — 단계별 수다 정도를 실측으로 본다(스펙 speak-level §3-4·§5)."""
    logger.info(f"👀 Observe speak[{client_id}]: asked={stats['asked']} "
                f"declined={stats['declined']} spoken={stats['spoken']}")


def _log_segment(client_id: str, is_new: bool, raw: Observation, verified: Observation, llm_ms: float) -> None:
    """관찰 결과 한 줄(스펙 2026-09-08 §4-5) — 왜 이렇게 판단했나(evidence는 DEBUG)."""
    logger.info(f"👀 Observe seg[{client_id}]: {'new' if is_new else 'cont'} act={verified.activity} "
                f"app={raw.app}/{verified.app} subj={verified.subject} conf={verified.confidence} "
                f"same={raw.same_as_previous} llm={llm_ms:.0f}ms")
    logger.debug(f"👀 Observe seg[{client_id}] evidence: {verified.evidence}")


def _continued_block_reason(level: str, verified: Observation, distance: Optional[int],
                            last_ask: dict, current_seg: Optional[Segment]) -> str:
    """이어지는 구간에서 발화를 묻지 못하는 첫 사유(스펙 2026-09-12 §3-1) — 로그에는 `continued:<사유>`로
    찍힌다. 빈 문자열이면 물어도 된다.

    싼 조건부터 순서대로 본다 — 이 순서 자체가 계약이다. 스펙 §7-3·§7-4가 특정 사유 문자열을 수동
    체크리스트의 합격 기준으로 쓰므로, 순서를 바꾸면 체크리스트가 거짓 실패·거짓 성공을 낸다.
    설정값은 틱마다 읽어 핫 리로드가 다음 틱부터 반영되게 한다."""
    if level != "active":
        return "level"
    if verified.confidence == LOW:
        return "lowconf"
    # distance가 None인 틱 — 재접속으로 게이트(last_hash)만 초기화되고 타임라인은 저장소에 남아
    # 이어지는 구간이 되는 경우가 실제로 있다(connection.py의 client_states.pop vs 서버 수명 timeline_store).
    # 첫 프레임·process_change 통과도 같은 모양이다. 변화량을 모르므로 막되,
    # 임계값 보정(스펙 §7-6) 때 hash 미달과 섞이지 않게 사유를 나눈다.
    if distance is None:
        return "nodist"
    if distance < server_config.LLM.OBSERVE_CONTINUED_HASH_MIN:
        return "hash"
    at = last_ask["at"]
    if at is not None and (time.monotonic() - at) < server_config.LLM.OBSERVE_CONTINUED_ASK_INTERVAL_SEC:
        return "interval"
    if current_seg is None or current_seg.evidence == UNKNOWN:
        return "noevidence"
    return ""


async def _send_gated(websocket: WebSocket, reason: str) -> None:
    """no-op 결과(게이트 폐기·실패·이어짐·거부) — 클라의 관찰 잠금(_isObservingBusy)을 즉시 풀어 주기를 유지한다."""
    try:
        await websocket.send_json({
            "op": "observe_result", "should_speak": False, "llm_response": None,
            "reason": reason, "emotion": "Neutral",
            "audio_filename": None, "audio_url": None,
        })
    except Exception as e:
        logger.warning(f"⚠️ Observe: no-op 결과 전송 실패 ({e})")


def _parse_json_object(raw):
    """LLM 응답을 dict로. 실패하면 None(호출자가 error:json 처리)."""
    try:
        res = json.loads(raw)
    except (json.JSONDecodeError, TypeError):
        return None
    return res if isinstance(res, dict) else None


@dataclass
class _Tick:
    """handle_observe 한 틱(요청 1건)의 공유 상태 — 단계 함수들이 nonlocal 대신 이 객체의 속성을
    읽고 쓴다(§4 단계 분할). 앞쪽 필드는 틱 시작 시 한 번 채워지고, 나머지는 그 값을 만드는 단계가
    지나가면서 채운다 — 기본값(None/빈 값)은 '아직 그 단계 전'이라는 뜻이다."""
    tick_started: float
    client_id: str
    image_path: str
    conn_key: str
    state: dict
    gate: ObserveGate
    timeline: Timeline
    last_spoken: dict
    last_ask: dict
    stats: dict
    level: str
    lookup_enabled: bool
    cancel_ev: threading.Event
    # 이 틱의 발화를 음성으로 합성할지 — 패킷 tts:false(조용한 모드, 보고서 F10)면 글·감정만 보낸다.
    tts: bool = True
    # 이 틱이 결과 프레임을 이미 보냈는가 — 클라는 observe_result 한 건으로만 관찰 잠금을 풀기 때문에
    # 예상 밖 예외로 빠져나가도 프레임 하나는 반드시 나가야 한다(catch-all에서 error:internal).
    frame_sent: bool = False
    bg_turn: Any = None
    # [프레임 게이트] 단계가 채운다.
    cfg: Optional[GateConfig] = None
    meta: Optional[FrameMeta] = None
    decision: Optional[Decision] = None
    since_last: Optional[float] = None
    # lookup 단계가 채우는 값 — 그 뒤 어느 갈래에서 _log_tick이 불려도 같은 검색어·메모 결과가
    # 찍히게, 값을 캡처하지 않고 호출 시점의 t 필드를 그대로 읽는다.
    lookup_q: str = ""
    note_state: Optional[str] = None
    # [관찰 호출] 단계가 채운다.
    now_str: str = ""
    llm_ms: Optional[float] = None
    verified: Optional[Observation] = None
    is_new: bool = False
    # [발화 가능 판단] 단계가 채운다.
    continued_speak: bool = False
    # [발화 호출 준비] 단계가 채운다.
    speak_input: str = ""
    history: list = field(default_factory=list)
    memory_block: str = ""
    # [발화 호출] 단계가 채운다 — 첫 세그먼트(스트리밍) 또는 발화 호출 종료(단발)까지.
    speak_ms: Optional[float] = None
    stream_ms: Optional[float] = None
    speak_tag: str = ""
    utterance: str = ""
    emotion_res: str = "Neutral"
    cut: bool = False


async def _reply_noop(t: _Tick, websocket: WebSocket, reason: str) -> None:
    """no-op 결과 프레임을 보내고 이 틱의 frame_sent를 세운다(catch-all이 중복 프레임을 보내지 않게)."""
    await _send_gated(websocket, reason)
    t.frame_sent = True


async def _reply_superseded(t: _Tick, websocket: WebSocket) -> None:
    """사용자 chat에 양보했음을 알리는 결과 프레임(bg_superseded)을 보내고 frame_sent를 세운다."""
    await send_bg_superseded(websocket, "observe_result")
    t.frame_sent = True


def _log_tick(t: _Tick, reason=None, **kw):
    """틱 로그 — 앞 다섯 인자(클라·판정·메타·적극성 단계·마지막 발화 경과)는 이 틱 내내 같다."""
    _log_gate(t.client_id, t.decision, t.meta, t.level, t.since_last,
              lookup_q=t.lookup_q, note=t.note_state, reason=reason, **kw)


async def _stage_gate(t: _Tick, websocket: WebSocket, data: dict) -> bool:
    """[프레임 게이트] 프로세스 변경 → 동적 창 쿨다운 → dHash. PIL 디코드가 루프를 막지 않게 스레드에서.
    통과한 틱만 [API 모드 비용 가드]·bg_sessions 등록까지 마친다. False면 이미 응답을 보냈다."""
    t.cfg = GateConfig.from_llm(server_config.LLM)
    t.meta = _frame_meta(data)
    try:
        t.decision = await asyncio.to_thread(
            t.gate.decide, t.cfg, t.meta, lambda: compute_dhash(t.image_path))
    except Exception as e:
        logger.warning(f"⚠️ Observe: 게이트 판정 실패 ({e})")
        await _reply_noop(t, websocket, "error:gate")
        return False

    t.since_last = None if t.last_spoken["at"] is None else max(0.0, time.monotonic() - t.last_spoken["at"])
    # lookup_q/note_state는 재초기화하지 않는다 — 이 틱의 _Tick은 방금 만든 새 인스턴스라 위 필드
    # 선언의 dataclass 기본값("" / None) 그대로다.

    if not t.decision.passed:
        _log_tick(t)
        await _reply_noop(t, websocket, f"gated:{t.decision.rule}")
        return False

    # [API 모드 비용 가드] 시간당 호출 상한·하루 토큰 예산(스펙 3차 §3-2) — 막힌 틱은 조용히 버린다
    # (프레임 게이트를 통과한 틱만 여기 온다. 로컬 모드는 allow()가 항상 True). 판정은 캐시 미스 때 원장 DB를
    # 읽으므로 스레드에서, 판정과 적립을 한 번에(admit) 한다(보고서 A1 #14).
    ok, guard_reason = await asyncio.to_thread(API_GUARD.admit)
    if not ok:
        _log_tick(t, reason=f"gated:api_guard:{guard_reason}")
        await _reply_noop(t, websocket, f"gated:api_guard:{guard_reason}")
        return False

    # 사용자 chat이 도착하면 리더가 bg_sessions.cancel로 이 턴을 끊는다(스펙 2026-09-02 §4-3).
    if t.conn_key:
        t.bg_turn, t.cancel_ev = bg_sessions.begin(t.conn_key)
    return True


async def _stage_observe(t: _Tick, websocket: WebSocket) -> bool:
    """[관찰 호출] 페르소나·히스토리 없음, LoRA 0(스펙 2026-09-08 §4) → [검증·타임라인] 확정.
    False면 이미 응답을 보냈다."""
    t.now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    window_block = ""
    if t.meta.present:
        window_block = f"[활성 창]\n{t.meta.process or '?'} — {t.meta.title or '(제목 없음)'}\n\n"
    observe_input = (
        f"{window_block}"
        f"[현재 시간]\n{t.now_str}\n\n"
        f"[직전 구간]\n{t.timeline.previous_line()}"
    )

    def run_observe():
        """관찰 LLM 호출(스레드에서 실행) — 프레임 이미지 1장을 넣고 JSON 문자열을 받는다. 취소되면 LLMCancelled."""
        return generate_llm_response(
            user_input=observe_input, recent_conversation=[], inputType=InputTypeValue.OBSERVE,
            emotion="", image_paths=[t.image_path], cancel=t.cancel_ev)

    llm_started = time.perf_counter()
    try:
        raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=_LLM_TIMEOUT_SEC)
    except asyncio.TimeoutError:
        # wait_for는 스레드를 멈추지 못한다 — 취소를 세워야 버려질 호출이 모델 락을 쥔 채 끝까지 돌며
        # 뒤이은 채팅을 막지 않는다(보고서 D7). 락 대기 중이면 잡자마자, 생성 중이면 소켓을 끊고 빠진다.
        t.cancel_ev.set()
        logger.warning(f"⚠️ Observe: 관찰 LLM 타임아웃 ({_LLM_TIMEOUT_SEC:.0f}초). 틱 무시, 상태 변경 없음.")
        await _reply_noop(t, websocket, "error:timeout")
        return False
    except LLMCancelled:
        logger.info(f"👀 Observe[{t.client_id}]: 사용자 chat에 양보 — 관찰 LLM 중단")
        await _reply_superseded(t, websocket)
        return False
    t.llm_ms = (time.perf_counter() - llm_started) * 1000.0

    res = _parse_json_object(raw)
    if res is None:
        logger.warning(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
        await _reply_noop(t, websocket, "error:json")
        return False

    # [검증·타임라인] 관찰 호출이 성공했으므로 프레임 게이트와 타임라인을 확정한다(§5-2·§6-5).
    raw_obs = normalize_observation(res)
    t.verified = verify_observation(raw_obs, t.meta)
    t.gate.commit(t.cfg, t.meta, t.decision.current_hash, rule=t.decision.rule)
    t.is_new = t.timeline.apply(t.verified, t.meta)
    _log_segment(t.client_id, t.is_new, raw_obs, t.verified, t.llm_ms)
    return True


async def _stage_lookup(t: _Tick) -> None:
    """[lookup] 낯선 대상 한 번 검색(스펙 observe-lookup §3-4): 구간당 1회(lookup_tried),
    틱 예산 안에서만, 패킷이 허용할 때만. 새 구간이 아니어도 그 구간에서 아직 안 해 봤으면 한다 —
    첫 프레임에서 못 읽은 이름을 두 번째 프레임에서 읽는 경우가 있다.
    건너뛴 갈래는 lookup=- 로만 찍히면 왜 안 했는지 알 수 없으므로 사유를 note 자리에 남긴다(§3-5)."""
    t.lookup_q = accept_query(t.verified.lookup)
    cur_seg = t.timeline.current()
    if not t.lookup_q:
        t.note_state = "filtered" if t.verified.lookup else None   # 아예 안 낸 경우는 '-'
    elif not t.lookup_enabled:
        t.lookup_q, t.note_state = "", "off"                      # 클라 토글 OFF
    elif t.verified.confidence == LOW:
        # 서버가 subject를 못 믿어 unknown으로 지운 판독이다 — 같은 눈으로 읽은 검색어도 오독일 가능성이
        # 높으니 외부로 내보내지 않는다. 시도로 치지 않아(lookup_tried 그대로) 다음 선명한 프레임이
        # 구간의 한 번뿐인 검색 기회를 쓸 수 있다(최종 리뷰 I-3, 사용자 결정 2026-09-09).
        t.lookup_q, t.note_state = "", "lowconf"
    elif cur_seg is None or cur_seg.lookup_tried:
        t.lookup_q, t.note_state = "", "tried"                    # 이 구간에서 이미 시도
    elif t.cancel_ev.is_set():
        # 이미 사용자 chat이 도착한 틱이다 — 어차피 발화를 생략하므로 검색을 시작하지 않는다.
        # 시도로도 치지 않는다(lookup_tried 그대로) — 다음 프레임에서 다시 기회를 준다.
        t.lookup_q, t.note_state = "", "cancelled"
    elif (time.perf_counter() - t.tick_started) >= _LOOKUP_TICK_BUDGET_SEC:
        t.lookup_q, t.note_state = "", "budget"                   # 관찰이 길어져 틱 예산 초과
    else:
        t.timeline.mark_lookup_tried()
        raw_q, t.lookup_q = t.lookup_q, search_query(t.lookup_q, t.verified.activity)   # 로그엔 실제 검색어
        cached = support._lookup_cached(t.lookup_q)        # 네트워크를 탔는지 로그로 구분하려고 미리 본다
        try:
            # 타임아웃으로 빠져나가도 to_thread 워커는 계속 돈다 — 요약 LLM이 model_lock을 잠깐
            # 더 잡을 수 있고, 늦게 끝난 결과는 lookup_cache에 남아 다음 구간이 캐시로 주워 간다.
            note = await asyncio.wait_for(
                asyncio.to_thread(run_lookup, raw_q, activity=t.verified.activity, cancel=t.cancel_ev),
                timeout=_LOOKUP_TIMEOUT_SEC)
        except asyncio.TimeoutError:
            logger.warning(f"⚠️ Observe lookup 타임아웃 ({_LOOKUP_TIMEOUT_SEC:.0f}초) — {t.lookup_q}")
            note = ""
        except Exception as e:
            logger.warning(f"⚠️ Observe lookup 실패 ({e}) — {t.lookup_q}")
            note = ""
        if note:
            t.timeline.attach_note(note)
        # 캐시된 빈 메모("결과 없음")는 알아낸 게 없으므로 no — cached는 값이 있을 때만 참으로 본다.
        t.note_state = "cached" if cached else ("yes" if note else "no")


async def _stage_judge(t: _Tick, websocket: WebSocket) -> bool:
    """[발화 가능 판단] 사용자 chat 양보 → continued 구간 판정 → unknown → silent 단계.
    False면 이미 응답을 보냈다(발화 호출로 넘어가지 않는다)."""
    if t.cancel_ev.is_set():
        # 관찰은 사실이라 반영했지만, 사용자가 이미 말을 건 상황이라 발화는 불필요(§6-5)
        logger.info(f"👀 Observe[{t.client_id}]: 사용자 chat에 양보 — 발화 생략")
        await _reply_superseded(t, websocket)
        return False
    # 이어지는 구간도 적극적 단계에서는 화면이 크게 달라졌으면 발화 후보다(스펙 2026-09-12 §3-1).
    # 클라에 보내는 reason은 종전대로 "continued" — 사유는 서버 로그에만 남긴다.
    t.continued_speak = False
    if not t.is_new:
        why = _continued_block_reason(t.level, t.verified, t.decision.distance, t.last_ask, t.timeline.current())
        if why:
            _log_tick(t, f"continued:{why}", llm_ms=t.llm_ms)
            await _reply_noop(t, websocket, "continued")
            return False
        t.continued_speak = True
    if t.verified.activity == UNKNOWN:
        # 판독 불가(전부 unknown)는 기록만 하고 말을 걸지 않는다 — 화면에 없는 것을 말하지 않는다(Task 3 리뷰 반영)
        _log_tick(t, "unknown", llm_ms=t.llm_ms)
        await _reply_noop(t, websocket, "unknown")
        return False
    if t.level == "silent":
        # 말 안 함 단계(스펙 2026-09-08 quiet-observe §3-4): 기록만 하고 캐릭터에게 묻지 않는다
        _log_tick(t, "silent", llm_ms=t.llm_ms, speak="silent")
        await _reply_noop(t, websocket, "silent")
        return False
    return True


async def _stage_speak_prepare(t: _Tick) -> None:
    """[발화 호출 준비] 페르소나·LoRA 유지, 텍스트 전용(§6-2·§6-3) — 프롬프트 조립·장기 기억 조회.
    말할지 말지는 캐릭터가 정한다 — 적극성 단계와 [마지막 발화]가 그 판단 재료다(스펙 speak-level §3-3)."""
    # 관찰 호출이 수 초 걸리므로 발화 직전에 경과를 다시 잰다 — 프롬프트·이후 로그가 실제 경과를 본다(최종 리뷰 반영)
    if t.last_spoken["at"] is not None:
        t.since_last = max(0.0, time.monotonic() - t.last_spoken["at"])
    prev_line, cur_line = t.timeline.speak_lines()
    # 경과/내용 두 줄로 나눈다 — 한 줄이면 발화 내용 속의 '분'이 보통 모드의 '경과' 앵커에 걸린다.
    # 내용의 개행·연속 공백은 _frame_meta와 같은 이유로 한 칸으로 접는다(프롬프트 블록 위조 방지).
    last_line = ("없음" if t.last_spoken["at"] is None
                 else f"경과: {support._since_text(t.since_last)}\n"
                      f"내용: {re.sub(r'\s+', ' ', t.last_spoken['text'])}")
    # 이어지는 구간은 [직전 활동]·[지금 활동] 두 줄이 직전 틱과 똑같아 새 정보가 없다 — 방금 화면에서 읽힌
    # evidence를 근거로 준다(스펙 2026-09-12 §3-3). 공백 접기·길이 제한은 normalize_observation이 이미 했고,
    # speak_seg가 None이 아님은 _continued_block_reason의 noevidence 조건이 보장한다.
    screen_block = ""
    if t.continued_speak:
        speak_seg = t.timeline.current()
        screen_block = f"[지금 화면]\n{speak_seg.evidence}\n\n"
    t.speak_input = (
        f"[직전 활동]\n{prev_line}\n\n"
        f"[지금 활동]\n{cur_line}\n\n"
        f"{screen_block}"
        f"[마지막 발화]\n{last_line}\n\n"
        f"[현재 시간]\n{t.now_str}"
    )
    t.history = [{"role": "assistant", "content": u} for u in t.state["recent_utterances"]]
    # 장기 기억(메모+사실) — 채팅에서 이미 답한 것을 되묻지 않게(스펙 2026-09-11 observe-memory §3-3).
    # 게이트를 통과한 발화 직전에만 조회한다(시간당 최대 8회).
    t.memory_block = await asyncio.to_thread(support._fetch_speak_memory_block)


async def _stage_speak_stream(t: _Tick, websocket: WebSocket) -> bool:
    """[발화 스트리밍] 평문 조각 → 문장 방출 → chat_end. 결과 프레임(observe_result)은 방출 0건일
    때만(§3-6). False면 이미 응답을 보냈다(공통 기록으로 넘어가지 않는다)."""
    gen = stream_plain_response(
        _build_observe_speak_messages(t.speak_input, t.history, level=t.level,
                                      memory_block=t.memory_block, continued=t.continued_speak),
        id_slot=SLOT_OBSERVE, max_response_tokens=server_config.LLM.OBSERVE_SPEAK_MAX_TOKENS,
        cancel=t.cancel_ev, grammar=SPEAK_GRAMMAR)
    outcome = await stream_plain_turn(
        websocket, t.conn_key, bg_sessions, (t.bg_turn, t.cancel_ev), gen, source="observe",
        holdback_sentinel=SPEAK_PASS, first_deadline=_SPEAK_TIMEOUT_SEC,
        wall_deadline=_SPEAK_WALL_SEC, postprocess=support._scrub_pass, tts=t.tts)
    t.bg_turn = None                # stream_plain_turn이 sessions.end를 이미 했다 — finally 중복 방지
    t.speak_ms = outcome.first_ms
    if not outcome.emitted:
        if outcome.cancelled:
            logger.info(f"👀 Observe[{t.client_id}]: 사용자 chat에 양보 — 발화 방출 전 중단")
            _log_tick(t, "superseded", llm_ms=t.llm_ms, speak="asked")
            _log_speak_stats(t.client_id, t.stats)
            await _reply_superseded(t, websocket)
            return False
        if outcome.timed_out or outcome.error is not None:
            why = ("타임아웃" if outcome.timed_out
                   else f"오류 {type(outcome.error).__name__}: {outcome.error}")
            logger.warning(f"⚠️ Observe: 발화 스트림 {why} — 발화 생략, 마지막 발화 미갱신.")
            _log_tick(t, "error:speak", llm_ms=t.llm_ms, speak="asked")
            _log_speak_stats(t.client_id, t.stats)
            await _reply_noop(t, websocket, "error:speak")
            return False
        # declined(<pass>) 또는 정리 뒤 빈 전문
        t.stats["declined"] += 1
        _log_tick(t, "declined", llm_ms=t.llm_ms, speak_ms=outcome.total_ms, speak="declined")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_noop(t, websocket, "declined")
        return False
    t.utterance = outcome.full_text
    t.emotion_res = outcome.final_emo
    # 취소·타임아웃·중도 오류 모두 "끝까지 전달되지 않음" — 클라가 chat_end.error를 받는 것과 대칭으로
    # 로그에도 중단 표식을 붙인다.
    t.cut = outcome.cancelled or outcome.timed_out or outcome.error is not None
    t.stream_ms = outcome.total_ms  # 전체 소요 — speak_ms(첫 세그먼트까지)와 따로 찍는다(§3-6)
    t.frame_sent = True             # chat_end가 클라 잠금을 푼다
    t.speak_tag = f"spoken({len(outcome.emitted)}{',cut' if t.cut else ''})"
    return True


async def _stage_speak_single(t: _Tick, websocket: WebSocket, speak_started: float) -> bool:
    """[발화 단발] 기존 경로 — 전문 생성 뒤 센티널 검사(TTS·전송·공통 기록은 이어지는 단계).
    False면 이미 응답을 보냈다."""
    def run_speak():
        """발화 LLM 호출(스레드에서 실행) — 평문 또는 <pass> 센티널을 돌려준다. 취소되면 LLMCancelled."""
        return generate_llm_response(
            user_input=t.speak_input, recent_conversation=t.history,
            inputType=InputTypeValue.OBSERVE_SPEAK, emotion="", image_paths=None, cancel=t.cancel_ev,
            speak_level=t.level, memory_block=t.memory_block, continued=t.continued_speak)

    try:
        speak_raw = await asyncio.wait_for(asyncio.to_thread(run_speak), timeout=_SPEAK_TIMEOUT_SEC)
    except asyncio.TimeoutError:
        t.cancel_ev.set()               # 관찰 호출 타임아웃과 같은 이유 — 버려질 발화 호출을 끊는다(보고서 D7)
        logger.warning(f"⚠️ Observe: 발화 LLM 타임아웃 ({_SPEAK_TIMEOUT_SEC:.0f}초). 발화 생략, 마지막 발화 미갱신.")
        _log_tick(t, "error:speak", llm_ms=t.llm_ms, speak_ms=t.speak_ms, speak="asked")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_noop(t, websocket, "error:speak")
        return False
    except LLMCancelled:
        logger.info(f"👀 Observe[{t.client_id}]: 사용자 chat에 양보 — 발화 LLM 중단")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_superseded(t, websocket)
        return False
    except Exception as e:
        # 발화 호출이 죽어도 틱은 error:speak로 끝나고 타임라인·마지막 발화는 유지된다.
        logger.warning(f"⚠️ Observe: 발화 LLM 실패 ({type(e).__name__}: {e}). 발화 생략, 마지막 발화 미갱신.")
        _log_tick(t, "error:speak", llm_ms=t.llm_ms, speak_ms=t.speak_ms, speak="asked")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_noop(t, websocket, "error:speak")
        return False
    t.speak_ms = (time.perf_counter() - speak_started) * 1000.0
    if t.cancel_ev.is_set():
        logger.info(f"👀 Observe[{t.client_id}]: 사용자 chat에 양보 — 발화 결과 폐기")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_superseded(t, websocket)
        return False

    # 발화 결과는 평문 또는 `<pass>` 센티널(grammar 강제, 스펙 2026-09-10 §3-6) — JSON 파싱 없음.
    if is_speak_pass(speak_raw):
        t.stats["declined"] += 1
        _log_tick(t, "declined", llm_ms=t.llm_ms, speak_ms=t.speak_ms, speak="declined")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_noop(t, websocket, "declined")
        return False
    t.utterance = str(speak_raw).strip()
    t.cut = False
    t.stream_ms = None              # 단발 경로엔 스트림 전체 소요가 없다(로그 '-')
    t.speak_tag = "spoken"
    return True


async def _stage_speak_tts(t: _Tick, websocket: WebSocket) -> bool:
    """[뒤처리] 감정 → TTS → 취소 재확인 → 전송. 마지막 발화 갱신·최근 발화·BackgroundEvent는
    공통 기록 단계(_stage_record)가 한다. 마지막 발화 갱신을 TTS 뒤로 미루는 이유: TTS가 도는
    동안 사용자가 말을 걸면 이 발화는 버려지므로 마지막 발화·최근 발화·BackgroundEvent 어느 것도
    남기면 안 된다. False면 이미 응답을 보냈다."""
    def synth_tts(text, emo):
        """TTS 합성(스레드에서 실행) — 이모지와 TTS 언어가 못 읽는 일본어·한자를 뺀 텍스트로 합성한다(clean_for_tts,
        보고서 D15). 말할 글자가 하나도 안 남으면 합성하지 않고 None. 실패는 None 또는 예외."""
        tts_text = clean_for_tts(text)
        if not tts_text:
            return None
        return text_to_speech(tts_text, emo)

    t.emotion_res = "Neutral"
    audio_filename = None
    audio_url = None
    # 감정 분석은 TTS 밖에서 — TTS만 실패해도 표정은 살아 있어야 한다
    try:
        t.emotion_res = await asyncio.to_thread(analyze_emotion, t.utterance)
    except Exception as e:
        logger.warning(f"⚠️ Observe 감정 분석 실패(Neutral로 진행): {e}")
    if t.tts and server_config.TTS.TTS_MODE != 0:
        try:
            wav_bytes = await asyncio.to_thread(synth_tts, t.utterance, t.emotion_res)
            if wav_bytes is not None:
                audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
        except Exception as e:
            logger.warning(f"⚠️ Observe TTS Error: {e}")

    if t.cancel_ev.is_set():
        # TTS가 도는 사이에 사용자가 말을 걸었다 — 마지막 발화·최근 발화·BackgroundEvent 어디에도 남기지 않는다
        logger.info(f"👀 Observe[{t.client_id}]: 사용자 chat에 양보 — 발화 결과 폐기(TTS 뒤)")
        _log_speak_stats(t.client_id, t.stats)
        await _reply_superseded(t, websocket)
        return False

    try:
        await websocket.send_json({
            "op": "observe_result",
            "should_speak": True,
            "llm_response": t.utterance,
            "reason": "spoken",
            "emotion": t.emotion_res,
            "audio_filename": audio_filename,
            "audio_url": audio_url,
        })
    except RuntimeError as e:
        if "once a close message has been sent" in str(e):
            logger.warning("⚠️ Observe: 클라이언트가 결과 수신 전에 연결을 끊었습니다.")
        else:
            raise
    t.frame_sent = True
    return True


async def _stage_record(t: _Tick, websocket: WebSocket) -> None:
    """[공통 기록] 방출·전송된 발화만 남긴다(결정 A) — 마지막 발화·통계·최근 발화·BackgroundEvent.
    스트리밍에서 중간에 끊긴 발화는 방출분까지만 남기고 로그에 중단 표식을 붙인다."""
    t.last_spoken["at"] = time.monotonic()
    t.last_spoken["text"] = t.utterance
    t.stats["spoken"] += 1
    _log_tick(t, "spoken", llm_ms=t.llm_ms, speak_ms=t.speak_ms, stream_ms=t.stream_ms, speak=t.speak_tag)
    _log_speak_stats(t.client_id, t.stats)
    t.state["recent_utterances"].append(t.utterance)
    logged_text = f"{t.utterance}\n{CANCELLED_LOG_MARKER}" if t.cut else t.utterance
    await record_log(memory.BACKGROUND_EVENT_USER, logged_text, t.emotion_res, ws=websocket)


async def handle_observe(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
    """관찰 틱 한 건(스크린샷 1장)의 진입점 — _stage_* 단계를 순서대로 돌린다.

    data: image_id(temp_images의 파일명, 필수 — 없으면 무응답)·process·title(활성 창 메타)·speak_level·lookup·
    tts(false면 발화를 합성하지 않는다 — 조용한 모드, 보고서 F10).
    image_id는 resolve_temp_image로만 경로가 된다 — 임시 폴더 안의 실제 파일 이름이 아니면(경로 성분·형식 오류·
    없는 파일) 판정·LLM 없이 observe_result 한 건(error:frame)으로 끝내고 어떤 파일도 건드리지 않는다.
    conn_key: bg_sessions 등록 키 — 사용자 chat이 오면 리더가 이 턴의 cancel_ev를 세운다.
    계약: 어떤 경로로 끝나든 결과 프레임(observe_result 또는 스트리밍 chat_end)을 정확히 한 건 보낸다 —
    클라는 그 한 건으로 관찰 잠금을 푼다. 같은 client_id의 틱이 처리 중이면 이번 프레임은 조용히 버린다.
    프레임 파일은 틱이 끝나면 항상 삭제한다.
    """
    # 이 틱이 시작된 시각 — lookup은 여기서부터 _LOOKUP_TICK_BUDGET_SEC 안에서만 시도한다(§3-4).
    tick_started = time.perf_counter()
    if not data.get("image_id"):
        return
    current_image_path = resolve_temp_image(data.get("image_id"))

    state = _get_state(client_id)
    gate: ObserveGate = state["gate"]
    timeline: Timeline = state["timeline"]
    last_spoken: dict = state["last_spoken"]
    level = _speak_level(data)
    # 패킷 lookup: bool False만 끔. 키가 없거나 다른 값이면 켬 — 구 클라 호환(스펙 observe-lookup §3-4).
    lookup_enabled = data.get("lookup") is not False

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기(같은 client_id 중복 연결 방어).
    if state.get("is_processing"):
        cleanup_temp_images([current_image_path])
        return
    if current_image_path is None:
        # 쓸 수 없는 프레임 — 결과 한 건으로 클라의 관찰 잠금만 풀어 준다(진행 중인 틱이 없을 때만, 위 Gate 0).
        await _send_gated(websocket, "error:frame")
        return

    state["is_processing"] = True
    t = _Tick(
        tick_started=tick_started, client_id=client_id,
        image_path=current_image_path, conn_key=conn_key, state=state,
        gate=gate, timeline=timeline, last_spoken=last_spoken,
        last_ask=state["last_ask"], stats=state["speak_stats"],
        level=level, lookup_enabled=lookup_enabled, cancel_ev=threading.Event(),
        tts=tts_requested(data),
    )

    try:
        # [단계 1~4] 프레임 게이트 → 관찰 LLM·타임라인 → lookup → 발화 가능 판단.
        if not await _stage_gate(t, websocket, data):
            return
        if not await _stage_observe(t, websocket):
            return
        await _stage_lookup(t)
        if not await _stage_judge(t, websocket):
            return

        # [단계 5~7] 발화 호출 준비 → 발화 LLM(스트리밍/단발 분기) → 공통 기록.
        await _stage_speak_prepare(t)
        t.stats["asked"] += 1
        t.last_ask["at"] = time.monotonic()   # 참아도·실패해도 갱신 — 즉시 재시도를 막는다(스펙 2026-09-12 §5)
        speak_started = time.perf_counter()
        streaming = bool(getattr(server_config.LLM, "STREAM_CHAT", False))
        if streaming:
            if not await _stage_speak_stream(t, websocket):
                return
        else:
            if not await _stage_speak_single(t, websocket, speak_started):
                return
            if not await _stage_speak_tts(t, websocket):
                return
        await _stage_record(t, websocket)

    except Exception as e:
        logger.exception(f"⚠️ Observe Error: {e}")
        if not t.frame_sent:
            # 예상 밖 예외로도 클라의 관찰 잠금을 방치하지 않는다 — 프레임 하나는 반드시 나간다
            await _send_gated(websocket, "error:internal")
    finally:
        if t.bg_turn is not None:
            bg_sessions.end(conn_key, t.bg_turn)
        # 프레임 파일은 어떤 경로로든 이 틱이 끝나면 즉시 삭제한다 (과거 이미지 보관 없음)
        cleanup_temp_images([current_image_path])
        if client_id in client_states:
            client_states[client_id]["is_processing"] = False
