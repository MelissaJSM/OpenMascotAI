# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/chat.py
# WebSocket op "chat"/"feedback" — 대화 컨텍스트 조회 → LLM → 감정/TTS → chat_result, 로그 기록·롤링 요약; 피드백 반영.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import re
import threading

from fastapi import WebSocket

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue
from Core.ai.tts_client import text_to_speech
from Core.db.sql import DatabaseManager
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.handlers.common import cleanup_temp_images, record_log, ws_error

logger = logging.getLogger("server.handlers")


async def handle_chat(websocket: WebSocket, data: dict):
    text = data.get("text", "")
    is_emotion = bool(data.get("emotion"))
    img_ids = data.get("image_ids") or []
    if data.get("image_id"): img_ids.append(data.get("image_id"))

    # 🟢 [추가] 클라이언트에서 'think' 값을 받아옵니다. (안 보내면 기본값 False로 초고속 모드)
    use_think = bool(data.get("think", False))

    user_info = {
        "name": data.get("user_name"),
        "gender": data.get("user_gender"),
        "birth_date": data.get("user_birth_date")
    }

    server_config.LLM.LLM_USER_NAME = user_info["name"]

    if not text and not img_ids: return

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        try:
            context_tokens = int(getattr(server_config.LLM, "CONTEXT", 4096))
        except (ValueError, TypeError):
            context_tokens = 4096
        recent_logs, past_summary = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, context_tokens
        )
    finally:
        db.close()

    valid_paths = [os.path.join(TEMP_IMAGE_PATH, i) for i in img_ids if
                   os.path.exists(os.path.join(TEMP_IMAGE_PATH, i))]

    await websocket.send_json({"op": "status", "stage": "processing"})

    def process_chat():
        llm_out = generate_llm_response(
            user_input=text,
            recent_conversation=recent_logs,
            inputType=InputTypeValue.CHAT,
            emotion="Neutral" if is_emotion else "",
            image_paths=valid_paths,
            user_info=user_info,
            use_think=use_think,  # 🟢 [추가] 추출한 값을 핸들러로 넘김
            summary=past_summary
        )
        tts_text = re.sub(r'[^\u0000-\uFFFF]', '', llm_out)
        emo_out = analyze_emotion(llm_out)

        if server_config.TTS.TTS_MODE != 0:
            wav_bytes = text_to_speech(tts_text, emo_out)
        else:
            wav_bytes = None

        return llm_out, emo_out, wav_bytes

    try:
        llm_res, emo_res, wav_bytes = await asyncio.to_thread(process_chat)

        audio_filename = None
        audio_url = None

        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)

        try:
            await websocket.send_json({
                "op": "chat_result",
                "llm_response": llm_res,
                "emotion": emo_res,
                "audio_filename": audio_filename,
                "audio_url": audio_url
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning(f"⚠️ Client disconnected before receiving the chat result.")
            else:
                raise e

        # 응답 시점에 대화 로그 기록 — 요약 워커보다 먼저 넣어야 이번 턴이
        # 롤링 요약의 대상 범위에 포함된다. userTime은 클라이언트가 보낸
        # 시각이 있으면 그대로, 없으면 수신(기록) 시각.
        await record_log(text, llm_res, emo_res, user_time=data.get("user_time"))

        # 윈도우에서 밀려난 대화가 있으면 백그라운드에서 롤링 요약 갱신
        if server_config.LLM.MEMORY_SUMMARY_ENABLE:
            def _summary_worker():
                db = DatabaseManager()
                try:
                    memory.run_pending_summary(db, llm_handler.GLOBAL_TOKENIZER, llm_handler.run_summary_request)
                finally:
                    db.close()
            threading.Thread(target=_summary_worker, daemon=True).start()

    except Exception as e:
        logger.warning(f"⚠️ Chat Failed: {e}")
        await ws_error(websocket, str(e))
    finally:
        cleanup_temp_images(valid_paths)


async def handle_feedback(websocket: WebSocket, data: dict):
    # number = 대상 로그 id (클라이언트 _lastFeedbackId), feedback = 피드백 원문
    fb_text = data.get("feedback", "")
    num = data.get("number")
    if fb_text and num is not None:
        res = await asyncio.to_thread(generate_llm_response, fb_text, num, InputTypeValue.FEEDBACK, "")
        await websocket.send_json({"op": "feedback_result", "result": res})

        # 응답 시점에 해당 로그 갱신 (feedbackData=결과, feedbackHint=피드백 원문,
        # isFeedback=1). 실패해도 응답은 이미 전송됨 — 경고만 남긴다.
        try:
            await asyncio.to_thread(DatabaseManager().update_feedback, num, res, fb_text)
        except Exception as e:
            logger.warning(f"⚠️ 피드백 로그 갱신 실패 (응답 전송에는 영향 없음): {e}")
