# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/notification.py
# WebSocket op "notification" — 앱 알림 텍스트/이미지에 대한 캐릭터 반응 → notification_result.
# ws_loop.py의 op 테이블이 handle_notification을 부른다. STREAM_CHAT이면 문장 단위 스트리밍(chat_segment/chat_end,
# source=notification), 아니면 단발 생성 → TTS → notification_result 한 건. 사용자 chat이 오면 bg_sessions로 양보한다.
# EN: Handler for the "notification" WebSocket op — the character reacts to an app notification (text and/or
#     captured image). Streams sentence segments when STREAM_CHAT is on, otherwise one-shot LLM → TTS →
#     notification_result. Dispatched from server/ws_loop.py; yields to user chat via bg_sessions.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import threading

from fastapi import WebSocket

import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.emotion.analyzer import analyze_emotion
from Core.llm.handler import (generate_llm_response, stream_plain_response, InputTypeValue,
                                 LLMCancelled, SLOT_MISC)
from Core.llm.prompts import _build_notification_messages
from Core.speech.tts_client import text_to_speech
from Core.speech.tts_text import clean_for_tts
from Core.speech.audio_store import resolve_temp_image, store_wav
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded
from Core.server.handlers.segment_stream import stream_plain_turn, CANCELLED_LOG_MARKER
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

# 스트리밍 마감(스펙 2026-09-10 §3-7) — 첫 세그먼트까지 / 전체
_FIRST_DEADLINE_SEC = 15.0
_WALL_DEADLINE_SEC = 30.0


def _clean_notification(text: str) -> str:
    """앞뒤 따옴표 및 'Lucia:' 같은 이름 접두 제거 — 단발 경로와 같은 정리를 문장 단위로 적용한다."""
    return str(text or "").replace('"', '').replace("Lucia:", "").strip()


async def handle_notification(websocket: WebSocket, client_id: str, data: dict, conn_key: str = ""):
    """알림 한 건에 대한 캐릭터 반응을 만들어 보낸다.

    data: app_name·content(요약 텍스트)·image_id(temp_images의 캡처 파일명, 선택). 둘 다 없으면 아무것도 안 한다.
    image_id는 resolve_temp_image로만 경로가 된다 — 임시 폴더 안의 실제 파일 이름이 아니면 이미지 없는 알림으로 본다
    (그 값이 가리키는 파일은 읽지도 지우지도 않는다).
    conn_key: bg_sessions 등록 키 — 있으면 사용자 chat 도착 시 리더가 이 턴을 cancel_ev로 끊는다.
    스트리밍 경로는 stream_plain_turn이 결과 프레임까지 책임지고, 단발 경로는 여기서 notification_result를 보낸다.
    어느 경로든 finally에서 임시 이미지를 지운다. 예외는 경고 로그로 삼키고 클라에는 아무것도 보내지 않는다.
    """
    app_name = data.get("app_name", "System")
    content = data.get("content", "")

    # 이미지가 넘어왔을 경우 임시 폴더 안의 실제 파일인지 확인 — 아니면 이미지 없이 진행
    img_path = resolve_temp_image(data.get("image_id"))
    valid_paths = [img_path] if img_path else []

    if not content and not valid_paths:
        return

    # 1. 알림 상황 프롬프트 — 페르소나(컨셉)는 _build_notification_messages가 system에 이미 넣는다.
    #    user 쪽에 또 붙이면 알림마다 컨셉 길이만큼 재평가가 늘어 빼었다(보고서 P5, 스트리밍·단발 공용).
    prompt = (
        "--------------------------------------------------\n"
        "!!! 시스템 지침: 알림에 대한 응답!!!\n"
        f"App Name: {app_name}\n"
        f"Content Summary / Image Context: {content}\n"
        "--------------------------------------------------\n"
        "작업: 방금 화면에서 시스템 알림 또는 메시지를 받았습니다.\n"
        "캐릭터 컨셉을 반드시 맞춰서 행동하고 알림과 관련된 말을 하세요. 짧게 하세요\n"
        "JSON을 출력하지 말고 자연스럽게 말하세요."
    )

    bg_turn = None
    cancel_ev = threading.Event()
    if conn_key:
        bg_turn, cancel_ev = bg_sessions.begin(conn_key)

    def run_llm():
        """단발 경로의 LLM 호출(스레드에서 실행) — 취소되면 LLMCancelled가 전파된다."""
        llm_out = generate_llm_response(
            user_input=prompt,
            recent_conversation=[],
            inputType=InputTypeValue.NOTIFICATION,
            emotion="Neutral",
            image_paths=valid_paths,
            cancel=cancel_ev,
        )
        # 앞뒤 따옴표 및 Lucia: 같은 태그 제거
        return _clean_notification(llm_out)

    def process_tts(message):
        """단발 경로의 뒤처리(스레드에서 실행) — 감정 분석과, TTS가 켜져 있으면 합성. (감정, wav 바이트 또는 None).
        TTS 입력에서만 이모지와 TTS 언어가 못 읽는 일본어·한자를 뺀다(clean_for_tts, 보고서 D15) — 말할 글자가
        하나도 안 남으면 합성하지 않는다. 화면에 보낼 message는 그대로다."""
        tts_text = clean_for_tts(message)
        emo_out = analyze_emotion(message)

        wav_bytes = None
        if server_config.TTS.TTS_MODE != 0 and tts_text:
            wav_bytes = text_to_speech(tts_text, emo_out)

        return emo_out, wav_bytes

    try:
        if bool(getattr(server_config.LLM, "STREAM_CHAT", False)):
            # [알림 스트리밍] 평문 조각 → 문장별 정리·방출 → chat_end(source=notification).
            # notification_result는 방출 0건일 때만 보낸다(스펙 2026-09-10 §3-7).
            gen = stream_plain_response(
                _build_notification_messages(prompt, "Neutral"), id_slot=SLOT_MISC,
                max_response_tokens=server_config.LLM.NOTIFY_MAX_TOKENS, cancel=cancel_ev,
                image_paths=valid_paths, purpose="notification")
            outcome = await stream_plain_turn(
                websocket, conn_key, bg_sessions, (bg_turn, cancel_ev), gen, source="notification",
                postprocess=_clean_notification, first_deadline=_FIRST_DEADLINE_SEC,
                wall_deadline=_WALL_DEADLINE_SEC)
            bg_turn = None                # stream_plain_turn이 sessions.end를 이미 했다 — finally 중복 방지
            if not outcome.emitted:
                if outcome.cancelled:
                    logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — 방출 전 중단")
                    await send_bg_superseded(websocket, "notification_result")
                    return
                if outcome.timed_out or outcome.error is not None:
                    why = ("타임아웃" if outcome.timed_out
                           else f"오류 {type(outcome.error).__name__}: {outcome.error}")
                    logger.warning(f"⚠️ Notification: 스트림 {why} — 반응 생략")
                await websocket.send_json({
                    "op": "notification_result", "should_speak": False, "llm_response": None,
                    "reason": "empty", "emotion": "Neutral", "audio_filename": None, "audio_url": None,
                })
                return
            # 취소·타임아웃·중도 오류 모두 "끝까지 전달되지 않음" — 클라가 chat_end.error를 받는 것과 대칭으로
            # 로그에도 중단 표식을 붙인다(관찰 발화와 동일 규칙).
            cut = outcome.cancelled or outcome.timed_out or outcome.error is not None
            logger.info(f"🔔 Notification[{client_id}] App: {app_name} -> Msg: {outcome.full_text} "
                        f"({len(outcome.emitted)} seg{', cut' if cut else ''})")
            logged_text = f"{outcome.full_text}\n{CANCELLED_LOG_MARKER}" if cut else outcome.full_text
            await record_log(memory.BACKGROUND_EVENT_USER, logged_text, outcome.final_emo, ws=websocket)
            return

        try:
            message = await asyncio.to_thread(run_llm)
        except LLMCancelled:
            logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — LLM 중단")
            await send_bg_superseded(websocket, "notification_result")
            return
        if cancel_ev.is_set():
            logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — 결과 폐기")
            await send_bg_superseded(websocket, "notification_result")
            return
        emo_out, wav_bytes = await asyncio.to_thread(process_tts, message)

        audio_filename = None
        audio_url = None

        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)

        # 2. 클라이언트로 결과 전송 (observe_result와 동일한 포맷을 보장하기 위해 should_speak 등 포함)
        await websocket.send_json({
            "op": "notification_result",
            "should_speak": True if message else False,
            "llm_response": message,
            "reason": f"[{app_name}] 알림 감지 반응",
            "emotion": emo_out,
            "audio_filename": audio_filename,
            "audio_url": audio_url
        })
        logger.info(f"🔔 Notification[{client_id}] App: {app_name} -> Msg: {message}")

        # 발화(메시지 생성)한 경우에만 백그라운드 이벤트로 기록
        if message:
            await record_log(memory.BACKGROUND_EVENT_USER, message, emo_out, ws=websocket)

    except Exception as e:
        logger.warning(f"⚠️ Notification Handling Failed: {e}")
    finally:
        if bg_turn is not None:
            bg_sessions.end(conn_key, bg_turn)
        # 사용 완료된 임시 이미지 삭제
        cleanup_temp_images(valid_paths)
