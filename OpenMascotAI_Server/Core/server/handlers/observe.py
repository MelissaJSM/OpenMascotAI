# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/observe.py
# WebSocket op "observe" — ObserveGate(발화 예산 → 프로세스 변경 → 동적 창 → dHash) →
# 관찰 LLM 호출 → 발화/TTS → observe_result. 스펙 2026-09-02(observe-gate) §3-4.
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
from Core.server.observe_gate import Decision, FrameMeta, GateConfig, ObserveGate
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

_MAX_PROCESS_LEN = 100
_MAX_TITLE_LEN = 200


def _get_state(client_id: str) -> dict:
    """클라별 관찰 상태. gate 키가 없는 옛 dict(재접속 전 잔존·구 테스트)에는 게이트를 붙인다."""
    state = client_states.get(client_id)
    if state is None:
        state = {
            "memo": "",                           # 롤링 관찰 메모 (모델이 매 호출 갱신)
            "recent_utterances": deque(maxlen=5), # 최근 발화 (assistant 턴으로 주입)
            "is_processing": False,
            "gate": ObserveGate(),                # 발화 예산·동적 창·last_hash (같은 client_id 중복 접속에서만 유지 — 정상 종료 시 소실, 스펙 §8)
        }
        client_states[client_id] = state
    if "gate" not in state:
        state["gate"] = ObserveGate()
    return state


def _frame_meta(data: dict) -> FrameMeta:
    """클라가 붙인 활성 창 정보. 없거나 비면 '메타 없음' — 구 클라 호환(스펙 §4-2).
    창 제목에 줄바꿈이 들어가면 프롬프트 블록을 위조할 수 있으므로 공백을 한 칸으로 접는다."""
    process = re.sub(r"\s+", " ", str(data.get("process") or "")).strip()[:_MAX_PROCESS_LEN]
    title = re.sub(r"\s+", " ", str(data.get("title") or "")).strip()[:_MAX_TITLE_LEN]
    return FrameMeta(process=process, title=title)


def _log_gate(client_id: str, decision: Decision, meta: FrameMeta, gate: ObserveGate,
              cfg: GateConfig, llm_ms=None, speak=None, reason=None) -> None:
    """틱 로그 한 줄(스펙 §3-5) — 임계값·예산 튜닝 근거."""
    dist = "-" if decision.distance is None else decision.distance
    proc = meta.process or "-"
    llm = "-" if llm_ms is None else f"{llm_ms:.0f}ms"
    spk = "-" if speak is None else speak
    logger.info(f"👀 Observe gate[{client_id}]: {decision.action}/{decision.rule} dist={dist} "
                f"proc={proc} budget={gate.budget_remaining(cfg)}/{cfg.speak_max_per_hour} "
                f"llm={llm} speak={spk} reason={reason or '-'}")


async def _send_gated(websocket: WebSocket, reason: str) -> None:
    """게이트 폐기(gated:<rule>)·비치명적 실패(error:<kind>) 틱의 no-op 결과 —
    클라의 관찰 잠금(_isObservingBusy)을 즉시 풀어 5초 주기를 유지한다(리뷰 반영 2026-09-02)."""
    try:
        await websocket.send_json({
            "op": "observe_result", "should_speak": False, "llm_response": None,
            "reason": reason, "emotion": "Neutral",
            "audio_filename": None, "audio_url": None,
        })
    except Exception as e:
        logger.warning(f"⚠️ Observe: gated 결과 전송 실패 ({e})")


async def handle_observe(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
    current_image_id = data.get("image_id")
    if not current_image_id:
        return
    current_image_path = os.path.join(TEMP_IMAGE_PATH, current_image_id)
    if not os.path.exists(current_image_path):
        return

    state = _get_state(client_id)
    gate: ObserveGate = state["gate"]

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기.
    # 단일 연결에서는 수신 루프가 핸들러를 await하므로 이 분기는 사실상 도달 불가.
    # 같은 client_id로 중복 연결(재접속 레이스)이 생기는 경우를 방어한다.
    if state.get("is_processing"):
        cleanup_temp_images([current_image_path])
        return

    # 게이트 판정도 이 플래그 안에서 한다 — 중복 연결이 같은 게이트로 decide를 겹쳐 부르지 못하게.
    state["is_processing"] = True
    bg_turn = None
    cancel_ev = threading.Event()
    try:
        # [Gate 1~4] 발화 예산 → 프로세스 변경 → 동적 창 쿨다운 → dHash (Core/server/observe_gate).
        # PIL 디코드가 이벤트 루프를 막지 않도록 판정 전체를 스레드에서 돌린다.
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
            # 폐기해도 결과 프레임은 보낸다 — 클라는 observe_result로만 관찰 잠금을 푼다.
            _log_gate(client_id, decision, meta, gate, cfg)
            await _send_gated(websocket, f"gated:{decision.rule}")
            return

        # 사용자 chat이 도착하면 리더가 bg_sessions.cancel로 이 턴을 끊는다(스펙 §4-3).
        # 게이트에서 폐기된 틱은 여기 도달 전에 끝나므로 양보 레지스트리에 등록되지 않는다.
        # conn_key가 없으면(구 호출부·단위 테스트) 레지스트리 없이 로컬 이벤트만 쓴다.
        if conn_key:
            bg_turn, cancel_ev = bg_sessions.begin(conn_key)

        memo = state["memo"] or "아직 관찰 기록이 없습니다. 이번이 첫 관찰입니다."
        history = [{"role": "assistant", "content": u} for u in state["recent_utterances"]]
        now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        window_block = ""
        if meta.present:
            window_block = f"[활성 창]\n{meta.process or '?'} — {meta.title or '(제목 없음)'}\n\n"
        user_content = (
            f"[지금까지의 관찰 메모]\n{memo}\n\n"
            f"{window_block}"
            f"[현재 시간]\n{now_str}\n\n"
            "첨부된 현재 화면을 보고 지침에 따라 JSON으로 응답하십시오."
        )

        def run_observe():
            return generate_llm_response(
                user_input=user_content,
                recent_conversation=history,
                inputType=InputTypeValue.OBSERVE,
                emotion="",
                image_paths=[current_image_path],
                cancel=cancel_ev,
            )

        llm_started = time.perf_counter()
        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=30.0)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            await _send_gated(websocket, "error:timeout")
            return
        except LLMCancelled:
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — LLM 중단")
            await send_bg_superseded(websocket, "observe_result")
            return
        llm_ms = (time.perf_counter() - llm_started) * 1000.0
        if cancel_ev.is_set():
            # LLM은 끝났지만 그 사이 chat이 도착했다 — 결과를 쓰지 않는다(게이트·memo도 갱신하지 않음)
            logger.info(f"👀 Observe[{client_id}]: 사용자 chat에 양보 — 결과 폐기")
            await send_bg_superseded(websocket, "observe_result")
            return

        try:
            res = json.loads(raw)
        except (json.JSONDecodeError, TypeError):
            logger.warning(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
            await _send_gated(websocket, "error:json")
            return
        if not isinstance(res, dict):
            logger.warning(f"⚠️ Observe: 예상 밖 JSON 타입({type(res).__name__}). 틱 무시.")
            await _send_gated(websocket, "error:json")
            return

        observation = (res.get("observation") or "").strip()
        speak = bool(res.get("speak"))
        utterance = (res.get("utterance") or "").strip()

        reason = "Model decision"
        if speak and not utterance:
            speak = False
            reason = "Empty utterance"

        # LLM 호출이 성공했으므로 이 프레임을 '처리된 프레임'으로 확정 (last_hash·last_process·동적 창·발화 예산)
        gate.commit(cfg, meta, decision.current_hash, spoke=speak, rule=decision.rule)
        # 전송 실패로 틱 로그가 비지 않도록 commit 직후에 남긴다
        _log_gate(client_id, decision, meta, gate, cfg, llm_ms=llm_ms, speak=speak, reason=reason)
        if observation:
            # 모델이 장황한 observation을 내도 메모/프롬프트가 무한 성장하지 않도록 상한
            state["memo"] = observation[:500]

        emotion_res = "Neutral"
        audio_filename = None
        audio_url = None

        if speak:
            def process_tts(text):
                tts_text = re.sub(r'[^\u0000-\uFFFF]', '', text)
                emo = analyze_emotion(text)
                wav_bytes = text_to_speech(tts_text, emo) if server_config.TTS.TTS_MODE != 0 else None
                return emo, wav_bytes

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
                "should_speak": speak,
                "llm_response": utterance if speak else None,
                "reason": reason,
                "emotion": emotion_res,
                "audio_filename": audio_filename,
                "audio_url": audio_url,
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning("⚠️ Observe: 클라이언트가 결과 수신 전에 연결을 끊었습니다.")
            else:
                raise
        logger.info(f"👀 Observe[{client_id}]: memo: {state['memo'][:60]}")

        # 발화한 경우에만 백그라운드 이벤트로 기록 (현행 클라이언트 동작 재현)
        if speak and utterance:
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
