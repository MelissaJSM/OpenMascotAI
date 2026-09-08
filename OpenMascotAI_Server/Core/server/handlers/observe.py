# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/observe.py
# WebSocket op "observe" — 프레임 게이트(프로세스 변경 → 동적 창 → dHash) → 관찰 호출(중립·LoRA 0)
# → 검증·구간 타임라인 → 새 구간이면 발화 게이트 → 발화 호출(페르소나) → TTS → observe_result.
# 스펙 2026-09-02(observe-gate) §3-4, 2026-09-08(observe-pipeline-v2) §3·§6-6.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import os
import re
import threading
import time
from collections import deque
from datetime import datetime

from fastapi import WebSocket

import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue, LLMCancelled
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.connection import client_states
from Core.server.frame_gate import compute_dhash
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded
from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate, SpeakGate
from Core.server.observe_timeline import (
    UNKNOWN, Observation, Timeline, normalize_observation, verify_observation,
)
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

_MAX_PROCESS_LEN = 100
_MAX_TITLE_LEN = 200
_LLM_TIMEOUT_SEC = 30.0


def _get_state(client_id: str) -> dict:
    """클라별 관찰 상태. 키가 없는 옛 dict(재접속 전 잔존·구 테스트)에는 게이트·타임라인을 붙인다.
    memo(구 롤링 서술)는 더 쓰지 않는다 — 타임라인이 대신한다(스펙 2026-09-08 §3)."""
    state = client_states.get(client_id)
    if state is None:
        state = {
            "recent_utterances": deque(maxlen=5),  # 최근 발화 (발화 호출에 assistant 턴으로 주입)
            "is_processing": False,
        }
        client_states[client_id] = state
    state.setdefault("gate", ObserveGate())          # 프레임 게이트·last_hash (연결 수명, 스펙 §5-3)
    state.setdefault("speak_gate", SpeakGate())      # 발화 예산
    state.setdefault("timeline", Timeline())         # 구간 타임라인
    state.setdefault("recent_utterances", deque(maxlen=5))
    return state


def _frame_meta(data: dict) -> FrameMeta:
    """클라가 붙인 활성 창 정보. 없거나 비면 '메타 없음' — 구 클라 호환(스펙 §4-2).
    창 제목에 줄바꿈이 들어가면 프롬프트 블록을 위조할 수 있으므로 공백을 한 칸으로 접는다."""
    process = re.sub(r"\s+", " ", str(data.get("process") or "")).strip()[:_MAX_PROCESS_LEN]
    title = re.sub(r"\s+", " ", str(data.get("title") or "")).strip()[:_MAX_TITLE_LEN]
    return FrameMeta(process=process, title=title)


def _log_gate(client_id: str, decision: Decision, meta: FrameMeta, speak_gate: SpeakGate,
              cfg: GateConfig, llm_ms=None, speak=None, reason=None) -> None:
    """틱 로그 한 줄(스펙 2026-09-02 §3-5) — 임계값·예산 튜닝 근거."""
    dist = "-" if decision.distance is None else decision.distance
    proc = meta.process or "-"
    llm = "-" if llm_ms is None else f"{llm_ms:.0f}ms"
    spk = "-" if speak is None else speak
    logger.info(f"👀 Observe gate[{client_id}]: {decision.action}/{decision.rule} dist={dist} "
                f"proc={proc} budget={speak_gate.budget_remaining(cfg)}/{cfg.speak_max_per_hour} "
                f"llm={llm} speak={spk} reason={reason or '-'}")


def _log_segment(client_id: str, is_new: bool, raw: Observation, verified: Observation, llm_ms: float) -> None:
    """관찰 결과 한 줄(스펙 2026-09-08 §4-5) — 왜 이렇게 판단했나(evidence는 DEBUG)."""
    logger.info(f"👀 Observe seg[{client_id}]: {'new' if is_new else 'cont'} act={verified.activity} "
                f"app={raw.app}/{verified.app} subj={verified.subject} conf={verified.confidence} "
                f"same={raw.same_as_previous} llm={llm_ms:.0f}ms")
    logger.debug(f"👀 Observe seg[{client_id}] evidence: {verified.evidence}")


async def _send_gated(websocket: WebSocket, reason: str) -> None:
    """no-op 결과(게이트 폐기·실패·이어짐·예산 없음·거부) — 클라의 관찰 잠금(_isObservingBusy)을 즉시 풀어 주기를 유지한다."""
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


async def handle_observe(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
    current_image_id = data.get("image_id")
    if not current_image_id:
        return
    current_image_path = os.path.join(TEMP_IMAGE_PATH, current_image_id)
    if not os.path.exists(current_image_path):
        return

    state = _get_state(client_id)
    gate: ObserveGate = state["gate"]
    speak_gate: SpeakGate = state["speak_gate"]
    timeline: Timeline = state["timeline"]

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기(같은 client_id 중복 연결 방어).
    if state.get("is_processing"):
        cleanup_temp_images([current_image_path])
        return

    state["is_processing"] = True
    bg_turn = None
    cancel_ev = threading.Event()
    try:
        # [프레임 게이트] 프로세스 변경 → 동적 창 쿨다운 → dHash. PIL 디코드가 루프를 막지 않게 스레드에서.
        cfg = GateConfig.from_llm(server_config.LLM)
        meta = _frame_meta(data)
        try:
            decision = await asyncio.to_thread(
                gate.decide, cfg, meta, lambda: compute_dhash(current_image_path))
        except Exception as e:
            logger.warning(f"⚠️ Observe: 게이트 판정 실패 ({e})")
            await _send_gated(websocket, "error:gate")
            return
        if not decision.passed:
            _log_gate(client_id, decision, meta, speak_gate, cfg)
            await _send_gated(websocket, f"gated:{decision.rule}")
            return

        # 사용자 chat이 도착하면 리더가 bg_sessions.cancel로 이 턴을 끊는다(스펙 2026-09-02 §4-3).
        if conn_key:
            bg_turn, cancel_ev = bg_sessions.begin(conn_key)

        # [관찰 호출] 페르소나·히스토리 없음, LoRA 0(스펙 2026-09-08 §4)
        now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        window_block = ""
        if meta.present:
            window_block = f"[활성 창]\n{meta.process or '?'} — {meta.title or '(제목 없음)'}\n\n"
        observe_input = (
            f"{window_block}"
            f"[현재 시간]\n{now_str}\n\n"
            f"[직전 구간]\n{timeline.previous_line()}"
        )

        def run_observe():
            return generate_llm_response(
                user_input=observe_input, recent_conversation=[], inputType=InputTypeValue.OBSERVE,
                emotion="", image_paths=[current_image_path], cancel=cancel_ev)

        llm_started = time.perf_counter()
        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=_LLM_TIMEOUT_SEC)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: 관찰 LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            await _send_gated(websocket, "error:timeout")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 관찰 LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        llm_ms = (time.perf_counter() - llm_started) * 1000.0

        res = _parse_json_object(raw)
        if res is None:
            logger.warning(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
            await _send_gated(websocket, "error:json")
            return

        # [검증·타임라인] 관찰 호출이 성공했으므로 프레임 게이트와 타임라인을 확정한다(§5-2·§6-5).
        raw_obs = normalize_observation(res)
        verified = verify_observation(raw_obs, meta)
        gate.commit(cfg, meta, decision.current_hash, rule=decision.rule)
        is_new = timeline.apply(verified, meta)
        _log_segment(client_id, is_new, raw_obs, verified, llm_ms)

        if cancel_ev.is_set():
            # 관찰은 사실이라 반영했지만, 사용자가 이미 말을 건 상황이라 발화는 불필요(§6-5)
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 생략")
            await send_bg_superseded(websocket, "observe_result")
            return
        if not is_new:
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="continued")
            await _send_gated(websocket, "continued")
            return
        if verified.activity == UNKNOWN:
            # 판독 불가(전부 unknown)는 기록만 하고 말을 걸지 않는다 — 화면에 없는 것을 말하지 않는다(Task 3 리뷰 반영)
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="unknown")
            await _send_gated(websocket, "unknown")
            return
        if not speak_gate.allow(cfg):
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="gated:budget")
            await _send_gated(websocket, "gated:budget")
            return

        # [발화 호출] 페르소나·LoRA 유지, 텍스트 전용(§6-2·§6-3)
        prev_line, cur_line = timeline.speak_lines()
        speak_input = (
            f"[직전 활동]\n{prev_line}\n\n"
            f"[지금 활동]\n{cur_line}\n\n"
            f"[현재 시간]\n{now_str}"
        )
        history = [{"role": "assistant", "content": u} for u in state["recent_utterances"]]

        def run_speak():
            return generate_llm_response(
                user_input=speak_input, recent_conversation=history,
                inputType=InputTypeValue.OBSERVE_SPEAK, emotion="", image_paths=None, cancel=cancel_ev)

        speak_started = time.perf_counter()
        try:
            speak_raw = await asyncio.wait_for(asyncio.to_thread(run_speak), timeout=_LLM_TIMEOUT_SEC)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: 발화 LLM 타임아웃 (30초). 발화 생략, 예산 미차감.")
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="error:speak")
            await _send_gated(websocket, "error:speak")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        speak_ms = (time.perf_counter() - speak_started) * 1000.0
        if cancel_ev.is_set():
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 발화 결과 폐기")
            await send_bg_superseded(websocket, "observe_result")
            return

        speak_res = _parse_json_object(speak_raw)
        if speak_res is None:
            logger.warning(f"⚠️ Observe: 발화 JSON 파싱 실패. 발화 생략. Raw: {str(speak_raw)[:80]}")
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms, speak=False, reason="error:speak")
            await _send_gated(websocket, "error:speak")
            return
        utterance = str(speak_res.get("utterance") or "").strip()
        if not utterance:
            _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms + speak_ms, speak=False, reason="declined")
            await _send_gated(websocket, "declined")
            return

        # [뒤처리] 발화가 실제로 나간다 — 예산 차감 → 감정·TTS → 전송 → 최근 발화 → BackgroundEvent
        speak_gate.commit(cfg)
        _log_gate(client_id, decision, meta, speak_gate, cfg, llm_ms=llm_ms + speak_ms, speak=True, reason="spoken")

        def process_tts(text):
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', text)
            emo = analyze_emotion(text)
            wav_bytes = text_to_speech(tts_text, emo) if server_config.TTS.TTS_MODE != 0 else None
            return emo, wav_bytes

        emotion_res = "Neutral"
        audio_filename = None
        audio_url = None
        try:
            emo, wav_bytes = await asyncio.to_thread(process_tts, utterance)
            emotion_res = emo
            if wav_bytes is not None:
                audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)
        except Exception as e:
            logger.warning(f"⚠️ Observe TTS Error: {e}")

        state["recent_utterances"].append(utterance)

        try:
            await websocket.send_json({
                "op": "observe_result",
                "should_speak": True,
                "llm_response": utterance,
                "reason": "spoken",
                "emotion": emotion_res,
                "audio_filename": audio_filename,
                "audio_url": audio_url,
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning("⚠️ Observe: 클라이언트가 결과 수신 전에 연결을 끊었습니다.")
            else:
                raise

        # 발화한 경우에만 백그라운드 이벤트로 기록
        await record_log(memory.BACKGROUND_EVENT_USER, utterance, emotion_res)

    except Exception as e:
        logger.exception(f"⚠️ Observe Error: {e}")
    finally:
        if bg_turn is not None:
            bg_sessions.end(conn_key, bg_turn)
        # 프레임 파일은 어떤 경로로든 이 틱이 끝나면 즉시 삭제한다 (과거 이미지 보관 없음)
        cleanup_temp_images([current_image_path])
        if client_id in client_states:
            client_states[client_id]["is_processing"] = False
