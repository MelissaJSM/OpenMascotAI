# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/notification.py
# WebSocket op "notification" — 앱 알림 텍스트/이미지에 대한 캐릭터 반응 → notification_result.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import re
from datetime import datetime

from fastapi import WebSocket

import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.handlers.common import cleanup_temp_images, record_log

logger = logging.getLogger("server.handlers")


async def handle_notification(websocket: WebSocket, client_id: str, data: dict):
    user_name = data.get("user_name")
    if user_name:
        server_config.LLM.LLM_USER_NAME = user_name
        
    app_name = data.get("app_name", "System")
    content = data.get("content", "")
    image_id = data.get("image_id")

    if not content and not image_id: 
        return

    # 이미지가 넘어왔을 경우 경로 확인
    valid_paths = []
    if image_id:
        img_path = os.path.join(TEMP_IMAGE_PATH, image_id)
        if os.path.exists(img_path):
            valid_paths.append(img_path)

    # 1. 루시아 페르소나 및 알림 상황 프롬프트 설정
    now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    lucia_persona = server_config.LLM.LLM_CHAT_FORMAT.format(userName=server_config.LLM.LLM_USER_NAME, characterName=server_config.LLM.LLM_CHARACTER_NAME)

    prompt = (
        f"{lucia_persona}\n"
        "--------------------------------------------------\n"
        "!!! 시스템 지침: 알림에 대한 응답!!!\n"
        f"App Name: {app_name}\n"
        f"Content Summary / Image Context: {content}\n"
        "--------------------------------------------------\n"
        "작업: 방금 화면에서 시스템 알림 또는 메시지를 받았습니다.\n"
        "캐릭터 컨셉을 반드시 맞춰서 행동하고 알림과 관련된 말을 하세요. 짧게 하세요\n"
        "JSON을 출력하지 말고 자연스럽게 말하세요."
    )

    def process_notification():
        # LLM 호출
        llm_out = generate_llm_response(
            user_input=prompt,
            recent_conversation=[],
            inputType=InputTypeValue.NOTIFICATION, # 🔥 [여기!] CHAT 대신 NOTIFICATION 으로 수정
            emotion="Neutral",
            image_paths=valid_paths
        )
        
        # 앞뒤 따옴표 및 Lucia: 같은 태그 제거
        message = llm_out.replace('"', '').replace("Lucia:", "").strip()

        # TTS 변환 및 감정 추출
        tts_text = re.sub(r'[^\u0000-\uFFFF]', '', message)
        emo_out = analyze_emotion(message)

        wav_bytes = None
        if server_config.TTS.TTS_MODE != 0 and message:
            wav_bytes = text_to_speech(tts_text, emo_out)

        return message, emo_out, wav_bytes

    try:
        # 비동기 스레드에서 처리
        message, emo_out, wav_bytes = await asyncio.to_thread(process_notification)
        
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
            await record_log("System:BackgroundEvent", message, emo_out)

    except Exception as e:
        logger.warning(f"⚠️ Notification Handling Failed: {e}")
    finally:
        # 사용 완료된 임시 이미지 삭제
        cleanup_temp_images(valid_paths)
