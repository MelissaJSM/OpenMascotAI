# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/chat.py
# WebSocket op "chat"/"feedback" — 대화 컨텍스트 조회 → LLM → 감정/TTS → chat_result, 로그 기록·롤링 요약; 피드백 반영.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import os
import re
import threading

from fastapi import WebSocket

import Core.ai.jarvis_tools as jarvis_tools
import Core.ai.llm_handler as llm_handler
import Core.ai.llm_prompts as llm_prompts
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue
from Core.ai.tts_client import text_to_speech
from Core.db.sql import DatabaseManager
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.handlers.common import cleanup_temp_images, record_log, ws_error
from Core.server.tool_waiter import ToolTurnPreempted, tool_waiter

logger = logging.getLogger("server.handlers")


async def handle_chat(websocket: WebSocket, data: dict, conn_key: str = None):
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

    # 자비스 모드가 켜져 있으면 도구 왕복 루프로 분기 — 꺼져 있으면 아래 기존 경로 그대로.
    jarvis = data.get("jarvis")
    if isinstance(jarvis, dict) and jarvis.get("enabled"):
        await _run_jarvis_chat(websocket, data, conn_key or "", text, is_emotion, img_ids,
                               user_info, use_think, jarvis)
        return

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


# ──────────────────────────────────────────────────────────────────────────────
# 자비스 모드 — 도구 왕복 루프 (스펙 §3 프로토콜, §6.1 루프, §6.3 오류)
# ──────────────────────────────────────────────────────────────────────────────

# capture_screen 결과 이미지를 다음 턴에 붙일 때 모델에게 주는 안내 문구.
_CAPTURE_FOLLOWUP = ("(자동 첨부) 방금 capture_screen으로 캡처한 화면 이미지입니다. "
                     "이 이미지를 보고 이어서 답하세요.")


def _clamp_int(value, low: int, high: int, default: int) -> int:
    try:
        n = int(value)
    except (TypeError, ValueError):
        n = default
    return max(low, min(high, n))


def _as_float(value, default: float) -> float:
    try:
        return float(value)
    except (TypeError, ValueError):
        return default


def _tool_message(call_id: str, payload: dict) -> dict:
    """도구 결과 1건을 OpenAI tool 메시지로. 내용은 항상 JSON 문자열."""
    return {"role": "tool", "tool_call_id": call_id,
            "content": json.dumps(payload, ensure_ascii=False)}


def _assistant_tool_calls_message(msg: dict, calls: list) -> dict:
    """모델이 낸 툴콜을 되먹일 assistant 메시지. 원본 message dict는 재사용하지 않는다 —
    reasoning_content 등 llama-server 확장 필드를 다시 올려보내면 템플릿이 깨질 수 있다."""
    content = (msg or {}).get("content") or ""
    return {
        "role": "assistant",
        "content": content,
        "tool_calls": [{"id": c.id, "type": "function",
                        "function": {"name": c.name,
                                     "arguments": json.dumps(c.args, ensure_ascii=False)}}
                       for c in calls],
    }


def _tool_result_payload(result: dict) -> dict:
    """클라이언트 tool_result를 모델에게 돌려줄 최소 페이로드로 축약(출력은 길이 상한)."""
    payload = {"ok": bool(result.get("ok"))}
    output = result.get("output")
    if output is not None:
        payload["output"] = str(output)[:jarvis_tools.MAX_OUTPUT_CHARS]
    error = result.get("error")
    if error:
        payload["error"] = str(error)
    return payload


async def _run_jarvis_chat(websocket: WebSocket, data: dict, conn_key: str, text: str,
                           is_emotion: bool, img_ids: list, user_info: dict,
                           use_think: bool, jarvis: dict):
    """자비스 턴 1회 — tools를 붙여 LLM을 돌리고, 툴콜이 나오면 클라이언트와 왕복한 뒤
    결과를 되먹여 다시 돌린다. 툴콜이 없거나 호출 상한을 넘기면 마무리 응답으로 끝난다."""
    max_calls = _clamp_int(jarvis.get("max_calls", 4) or 4, 1, 8, 4)
    tool_timeout = _as_float(jarvis.get("tool_timeout", 30) or 30, 30.0)
    confirm_wait = _as_float(jarvis.get("confirm_wait", 30) or 30, 30.0)

    tools = jarvis_tools.build_tools(jarvis)
    tools_tokens = jarvis_tools.estimate_tools_tokens(tools, llm_handler.GLOBAL_TOKENIZER)

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        try:
            context_tokens = int(getattr(server_config.LLM, "CONTEXT", 4096))
        except (ValueError, TypeError):
            context_tokens = 4096
        # tools 정의가 프롬프트를 먹는 만큼 대화 컨텍스트 예산에서 미리 뺀다.
        recent_logs, past_summary = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER,
            max(512, context_tokens - tools_tokens)
        )
    finally:
        db.close()

    valid_paths = [os.path.join(TEMP_IMAGE_PATH, i) for i in img_ids if
                   os.path.exists(os.path.join(TEMP_IMAGE_PATH, i))]
    extra_image_paths = []          # capture_screen 결과 — 다음 턴에만 붙이고 바로 지운다
    executed = []                   # [(name, args, ok, error)] — 대화 로그 한 줄 요약용

    await websocket.send_json({"op": "status", "stage": "processing"})
    messages = llm_prompts.build_jarvis_chat_messages(
        text, recent_logs, "Neutral" if is_emotion else "",
        user_info=user_info, has_image=bool(valid_paths), summary=past_summary
    )

    try:
        final_text = ""
        calls_used = 0
        while True:
            # 상한을 넘기면 tools 없이 한 번 더 불러 마무리 문장만 받는다.
            use_tools = tools if calls_used < max_calls else []
            image_paths = (valid_paths if calls_used == 0 else []) + extra_image_paths
            msg = await asyncio.to_thread(
                llm_handler.run_jarvis_turn, messages, use_tools, use_think,
                image_paths or None, tools_tokens if use_tools else 0
            )
            cleanup_temp_images(extra_image_paths)
            extra_image_paths = []

            calls = jarvis_tools.parse_tool_calls(msg) if use_tools else []
            if not calls:
                final_text = (msg.get("content") or "").strip()
                break

            calls_used += 1
            messages.append(_assistant_tool_calls_message(msg, calls))
            # 도구 실행 전 한마디("메모장 켤게요")는 이번 배치의 첫 요청에만 실어 보낸다.
            say = (msg.get("content") or "").strip()[:60] or None

            for call in calls:
                err = call.error or jarvis_tools.validate_args(call.name, call.args)
                if err:
                    # 모르는 도구·잘못된 인자는 클라 왕복 없이 바로 모델에게 되돌린다.
                    executed.append((call.name, call.args, False, err))
                    messages.append(_tool_message(call.id, {"ok": False, "error": err}))
                    continue

                risk = jarvis_tools.risk_for(call.name, call.args, jarvis)
                wire_id = jarvis_tools.new_call_id()
                tool_waiter.register(conn_key, wire_id)
                try:
                    await websocket.send_json({"op": "status", "stage": "tool_running"})
                    await websocket.send_json({
                        "op": "tool_request",
                        "call_id": wire_id,
                        "name": call.name,
                        "args_json": json.dumps(call.args, ensure_ascii=False),
                        "risk": risk,
                        "say": say,
                    })
                except Exception:
                    tool_waiter.discard(conn_key, wire_id)
                    raise
                say = None

                # confirm 등급은 사용자가 확인 팝업을 볼 시간만큼 마감을 늘려준다.
                timeout = tool_timeout + (confirm_wait if risk == "confirm" else 0)
                try:
                    result = await tool_waiter.wait(conn_key, wire_id, timeout)
                except asyncio.TimeoutError:
                    result = {"ok": False, "error": "timeout"}
                if not isinstance(result, dict):
                    result = {"ok": False, "error": "invalid tool_result"}

                ok = bool(result.get("ok"))
                error = result.get("error")
                arg_s = ", ".join(f"{k}={v}" for k, v in (call.args or {}).items())
                logger.info(f"[JARVIS] {call.name}({arg_s}) → ok={ok} err={error}")
                executed.append((call.name, call.args, ok, error))

                if call.name == "capture_screen" and ok:
                    # 결과는 텍스트가 아니라 이미지다 — 파일을 다음 턴 입력으로 붙인다.
                    path = os.path.join(TEMP_IMAGE_PATH, str(result.get("output") or ""))
                    if os.path.exists(path):
                        extra_image_paths.append(path)
                        messages.append(_tool_message(call.id, {"ok": True,
                                                               "output": "captured; image attached below"}))
                        messages.append({"role": "user", "content": _CAPTURE_FOLLOWUP})
                    else:
                        messages.append(_tool_message(call.id, {"ok": False,
                                                               "error": "captured image not found"}))
                    continue

                messages.append(_tool_message(call.id, _tool_result_payload(result)))

        def finish():
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', final_text)
            emo_out = analyze_emotion(final_text)
            if server_config.TTS.TTS_MODE != 0:
                wav = text_to_speech(tts_text, emo_out)
            else:
                wav = None
            return emo_out, wav

        emo_res, wav_bytes = await asyncio.to_thread(finish)

        audio_filename = None
        audio_url = None

        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)

        try:
            await websocket.send_json({
                "op": "chat_result",
                "llm_response": final_text,
                "emotion": emo_res,
                "audio_filename": audio_filename,
                "audio_url": audio_url
            })
        except RuntimeError as e:
            if "once a close message has been sent" in str(e):
                logger.warning(f"⚠️ Client disconnected before receiving the chat result.")
            else:
                raise e

        # 실제로 무엇을 했는지 한 줄로 붙여 로그에 남긴다 — 다음 턴 컨텍스트에서도 보인다.
        summary_line = jarvis_tools.summarize_calls(executed)
        logged_text = f"{final_text}\n{summary_line}" if summary_line else final_text
        await record_log(text, logged_text, emo_res, user_time=data.get("user_time"))

        if server_config.LLM.MEMORY_SUMMARY_ENABLE:
            def _summary_worker():
                db = DatabaseManager()
                try:
                    memory.run_pending_summary(db, llm_handler.GLOBAL_TOKENIZER, llm_handler.run_summary_request)
                finally:
                    db.close()
            threading.Thread(target=_summary_worker, daemon=True).start()

    except ToolTurnPreempted:
        # 같은 연결에서 새 chat이 들어와 이 턴은 버려진다 — 응답도 로그도 남기지 않는다.
        logger.info(f"[JARVIS] 진행 중이던 자비스 턴이 새 chat으로 선점됨 (conn={conn_key})")
    except Exception as e:
        logger.warning(f"⚠️ Jarvis Chat Failed: {e}")
        await ws_error(websocket, str(e))
    finally:
        cleanup_temp_images(valid_paths)
        cleanup_temp_images(extra_image_paths)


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
