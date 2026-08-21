# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers.py
# WebSocket op 핸들러(observe / notification / chat / feedback / log_*).
# 무거운 LLM/TTS 호출과 DB 호출은 asyncio.to_thread로 이벤트 루프 밖에서 실행한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import os
import re
import threading
from collections import deque
from datetime import datetime

from fastapi import WebSocket

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.server.frame_gate import compute_dhash, hamming_distance
from Core.ai.llm_handler import generate_llm_response, InputTypeValue
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.connection import client_states
from Core.db.sql import DatabaseManager
from Core.ai.tts_client import text_to_speech

logger = logging.getLogger("server.handlers")


async def ws_error(ws: WebSocket, message: str, code: int = 500):
    try:
        await ws.send_json({"op": "error", "code": code, "message": message})
    except Exception:
        pass


async def _record_log(user: str, assistant: str, emotion: str,
                      user_time=None, assistant_time=None):
    """대화 로그 1행을 DB에 기록한다 (기존 Unity 클라이언트의 INSERT 이관).

    기록 실패는 응답 전송을 막지 않아야 하므로 예외를 여기서 전부 삼키고
    경고만 남긴다. DB 호출은 스레드로 — 이벤트 루프를 블로킹하지 않는다.
    """
    try:
        await asyncio.to_thread(
            DatabaseManager().insert_log, user, assistant, emotion,
            user_time, assistant_time,
        )
    except Exception as e:
        logger.warning(f"⚠️ 대화 로그 기록 실패 (응답 전송에는 영향 없음): {e}")


def _cleanup_temp_images(paths: list):
    if not paths: return
    for path in paths:
        if path and os.path.exists(path):
            try:
                os.remove(path)
            except Exception:
                pass


async def handle_observe(websocket: WebSocket, client_id: str, data: dict):
    user_name = data.get("user_name")
    if user_name:
        server_config.LLM.LLM_USER_NAME = user_name

    current_image_id = data.get("image_id")
    if not current_image_id:
        return
    current_image_path = os.path.join(TEMP_IMAGE_PATH, current_image_id)
    if not os.path.exists(current_image_path):
        return

    if client_id not in client_states:
        client_states[client_id] = {
            "memo": "",                           # 롤링 관찰 메모 (모델이 매 호출 갱신)
            "last_hash": None,                    # 직전 '처리된' 프레임의 dHash
            "recent_utterances": deque(maxlen=5), # 최근 발화 (assistant 턴으로 주입)
            "is_processing": False,
        }
    state = client_states[client_id]

    # [Gate 0] 처리 중이면 이번 프레임은 조용히 폐기.
    # 단일 연결에서는 수신 루프가 핸들러를 await하므로 이 분기는 사실상 도달 불가.
    # 같은 client_id로 중복 연결(재접속 레이스)이 생기는 경우를 방어한다.
    if state.get("is_processing"):
        _cleanup_temp_images([current_image_path])
        return

    # [Gate 1] dHash: 직전에 '처리된' 프레임과 비교한다. 폐기된 프레임으로 기준을
    # 갱신하지 않으므로, 느리게 변하는 화면도 드리프트가 누적되면 결국 게이트를 넘는다.
    try:
        # PIL 디코드+리사이즈는 블로킹이므로 이벤트 루프 밖(스레드)에서 계산한다
        current_hash = await asyncio.to_thread(compute_dhash, current_image_path)
    except Exception as e:
        logger.warning(f"⚠️ Observe: dHash 계산 실패 ({e})")
        _cleanup_temp_images([current_image_path])
        return

    threshold = int(getattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10))
    last_hash = state.get("last_hash")
    if last_hash is not None and hamming_distance(current_hash, last_hash) < threshold:
        _cleanup_temp_images([current_image_path])
        return

    state["is_processing"] = True
    try:
        memo = state["memo"] or "아직 관찰 기록이 없습니다. 이번이 첫 관찰입니다."
        history = [{"role": "assistant", "content": u} for u in state["recent_utterances"]]
        now_str = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        user_content = (
            f"[지금까지의 관찰 메모]\n{memo}\n\n"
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
            )

        try:
            raw = await asyncio.wait_for(asyncio.to_thread(run_observe), timeout=30.0)
        except asyncio.TimeoutError:
            logger.warning("⚠️ Observe: LLM 타임아웃 (30초). 틱 무시, 상태 변경 없음.")
            return

        try:
            res = json.loads(raw)
        except (json.JSONDecodeError, TypeError):
            logger.warning(f"⚠️ Observe: JSON 파싱 실패. 틱 무시. Raw: {str(raw)[:80]}")
            return
        if not isinstance(res, dict):
            logger.warning(f"⚠️ Observe: 예상 밖 JSON 타입({type(res).__name__}). 틱 무시.")
            return

        observation = (res.get("observation") or "").strip()
        speak = bool(res.get("speak"))
        utterance = (res.get("utterance") or "").strip()

        # LLM 호출이 성공했으므로 이 프레임을 '처리된 프레임' 기준으로 확정
        state["last_hash"] = current_hash
        if observation:
            # 모델이 장황한 observation을 내도 메모/프롬프트가 무한 성장하지 않도록 상한
            state["memo"] = observation[:500]

        reason = "Model decision"
        if speak and not utterance:
            speak = False
            reason = "Empty utterance"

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
        logger.info(f"👀 Observe[{client_id}]: speak={speak} ({reason}) / memo: {state['memo'][:60]}")

        # 발화한 경우에만 백그라운드 이벤트로 기록 (현행 클라이언트 동작 재현)
        if speak and utterance:
            await _record_log("System:BackgroundEvent", utterance, emotion_res)

    except Exception as e:
        logger.exception(f"⚠️ Observe Error: {e}")
    finally:
        # 프레임 파일은 어떤 경로로든 이 틱이 끝나면 즉시 삭제한다 (과거 이미지 보관 없음)
        _cleanup_temp_images([current_image_path])
        if client_id in client_states:
            client_states[client_id]["is_processing"] = False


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
            await _record_log("System:BackgroundEvent", message, emo_out)

    except Exception as e:
        logger.warning(f"⚠️ Notification Handling Failed: {e}")
    finally:
        # 사용 완료된 임시 이미지 삭제
        _cleanup_temp_images(valid_paths)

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
        await _record_log(text, llm_res, emo_res, user_time=data.get("user_time"))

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
        _cleanup_temp_images(valid_paths)


# ─────────────────────────────────────────────────────────────────
# 클라이언트용 로그 op 3종 (log_query / log_delete / log_delete_all)
# 2단계 Unity 클라이언트가 이 계약에 맞춰 구현된다 — 응답 형태를 바꾸지 말 것:
#   log_query      → {op:"log_query_result", request_id, logs:[...]}
#   log_delete     → {op:"log_delete_result", request_id, ok}
#   log_delete_all → {op:"log_delete_all_result", request_id, ok}
# request_id는 요청-응답 짝짓기용 문자열 에코(없으면 빈 문자열), 최상위 필드.
# DB 실패 시에도 반드시 응답을 보낸다 (클라이언트 대기 방지) — query는 logs:[],
# delete류는 ok:false + 경고 로그.
# ─────────────────────────────────────────────────────────────────

def _echo_request_id(data: dict) -> str:
    """request_id를 문자열로 에코한다. 없으면(None 포함) 빈 문자열."""
    rid = data.get("request_id")
    if isinstance(rid, str):
        return rid
    return "" if rid is None else str(rid)


def _to_page_int(value) -> int:
    """limit/offset용 int 강제 변환 — 음수·비정상 값은 0 취급 (0 = 전체/처음부터)."""
    try:
        n = int(value)
    except (TypeError, ValueError):
        return 0
    return n if n > 0 else 0


async def handle_log_query(websocket: WebSocket, data: dict):
    request_id = _echo_request_id(data)
    limit = _to_page_int(data.get("limit", 0))
    offset = _to_page_int(data.get("offset", 0))
    try:
        logs = await asyncio.to_thread(DatabaseManager().query_logs, limit, offset)
    except Exception as e:
        logger.warning(f"⚠️ 로그 조회 실패 (빈 목록으로 응답): {e}")
        logs = []
    await websocket.send_json(
        {"op": "log_query_result", "request_id": request_id, "logs": logs})


async def handle_log_delete(websocket: WebSocket, data: dict):
    request_id = _echo_request_id(data)
    try:
        ok = bool(await asyncio.to_thread(
            DatabaseManager().delete_log, data.get("log_id")))
    except Exception as e:
        logger.warning(f"⚠️ 로그 삭제 실패 (ok=false로 응답): {e}")
        ok = False
    await websocket.send_json(
        {"op": "log_delete_result", "request_id": request_id, "ok": ok})


async def handle_log_delete_all(websocket: WebSocket, data: dict):
    request_id = _echo_request_id(data)
    try:
        ok = bool(await asyncio.to_thread(DatabaseManager().delete_all_logs))
    except Exception as e:
        logger.warning(f"⚠️ 로그 전체 삭제 실패 (ok=false로 응답): {e}")
        ok = False
    await websocket.send_json(
        {"op": "log_delete_all_result", "request_id": request_id, "ok": ok})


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
