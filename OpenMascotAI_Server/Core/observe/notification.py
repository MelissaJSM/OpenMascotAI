# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/notification.py
# WebSocket op "notification" — 앱 알림 텍스트/이미지에 대한 캐릭터 반응 → notification_result. 같은 발화 경로(speak_background)를
# 외부 트리거(POST /notify → op notify, source="notify", 보고서 F23)와 하루 첫 인사(greeting.py, source="greeting", F22)가 쓴다.
# ws_loop.py의 op 테이블이 handle_notification을 부른다. STREAM_CHAT이면 문장 단위 스트리밍(chat_segment/chat_end, source=…),
# 아니면 단발 생성 → TTS → notification_result 한 건. 사용자 chat이 오면 bg_sessions로 양보한다.
# 클라 관찰 잠금 회계: 알림(notification)은 클라가 잠금을 걸고 보낸 요청이라 아무 말도 안 했어도 결과 프레임 한 건으로 알린다.
# 외부 트리거·하루 첫 인사는 클라가 잠금을 걸지 않은 턴이라 말했을 때만 프레임을 보낸다(무방출 결과 프레임이 클라의 다른 잠금을
# 풀어 버리지 않게). 조용한 모드(페이로드 tts:false)는 합성만 건너뛴다.
# EN: Handler for the "notification" WebSocket op — the character reacts to an app notification (text and/or
#     captured image). Streams sentence segments when STREAM_CHAT is on, otherwise one-shot LLM → TTS →
#     notification_result. speak_background() is shared with the external trigger (source "notify") and the
#     first greeting of the day (source "greeting"); those send frames only when something was said.
#     Dispatched from server/ws_loop.py; yields to user chat via bg_sessions.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import threading
from dataclasses import dataclass, field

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
from Core.server.handlers.common import cleanup_temp_images, record_log, send_bg_superseded, tts_requested
from Core.server.handlers.segment_stream import stream_plain_turn, CANCELLED_LOG_MARKER
from Core.server.stream_session import bg_sessions

logger = logging.getLogger("server.handlers")

# 스트리밍 마감(스펙 2026-09-10 §3-7) — 첫 세그먼트까지 / 전체
_FIRST_DEADLINE_SEC = 15.0
_WALL_DEADLINE_SEC = 30.0

# 선톡 출처(세그먼트·종결 프레임의 source) — 클라 원장이 배경 턴으로 다룬다(ChatTurnLedger.IsBackground)
SOURCE_NOTIFICATION = "notification"
SOURCE_NOTIFY = "notify"            # 외부 트리거(POST /notify, 보고서 F23)
SOURCE_GREETING = "greeting"        # 하루 첫 인사(보고서 F22)

# speak_background 결과 — 호출자(하루 첫 인사)가 클라에 알릴 사유로 쓴다
SPOKEN, SUPERSEDED, EMPTY, ERROR = "spoken", "superseded", "empty", "error"


def _clean_notification(text: str) -> str:
    """앞뒤 따옴표 및 'Lucia:' 같은 이름 접두 제거 — 단발 경로와 같은 정리를 문장 단위로 적용한다."""
    return str(text or "").replace('"', '').replace("Lucia:", "").strip()


@dataclass
class Utterance:
    """선톡 한 건의 입력 — 알림·외부 트리거·하루 첫 인사가 같은 발화 경로(speak_background)를 탄다."""
    prompt: str                                     # 마지막 user 메시지(상황 지시)
    source: str = SOURCE_NOTIFICATION               # 세그먼트·종결 프레임의 source
    memory_block: str = ""                          # 있으면 페르소나 뒤 system에(하루 첫 인사)
    image_paths: list = field(default_factory=list)  # 첨부 이미지(알림 캡처) — 지우는 것은 호출자
    tts: bool = True                                # False면 합성만 건너뛴다(조용한 모드, 보고서 F10)
    reason: str = ""                                # 단발 경로 결과 프레임의 reason
    label: str = ""                                 # 로그 한 줄에 붙일 꼬리(예: "App: KakaoTalk")


# 타이머·알람·리마인더 만료 알림의 app_name — PC 클라(JarvisHost.PumpAnnounce)와 안경(AnnounceQueue.TIMER_APP)이 같은 값을 보낸다.
TIMER_APP_NAME = "타이머"
# 만료 알림에만 덧붙이는 줄(묶음 S12) — 본문 괄호 속 길이·시각("(40초 타이머)")을 "40초 남았어요"로 읽은 실측이 있었다.
# 만료 = 이미 지났다는 것을 못 박는다. 다른 앱 알림의 프롬프트는 예전과 같다.
_TIMER_EXPIRED_LINE = ("이 알림은 예약해 둔 타이머·알람·리마인더가 방금 끝났다는 뜻입니다. 괄호 속 길이·시각은 예약했던 값이고, "
                       "남은 시간이 아니라 이미 다 된 것입니다. 끝났다고 알려 주세요.\n")


def notification_prompt(app_name, content) -> str:
    """알림 상황 프롬프트 — 페르소나(컨셉)는 _build_notification_messages가 system에 이미 넣는다. user 쪽에 또 붙이면
    알림마다 컨셉 길이만큼 재평가가 늘어 빼었다(보고서 P5, 스트리밍·단발 공용). 타이머 만료 알림(TIMER_APP_NAME)에만
    "이미 끝났다"는 줄을 더한다(묶음 S12)."""
    expired = _TIMER_EXPIRED_LINE if app_name == TIMER_APP_NAME else ""
    return (
        "--------------------------------------------------\n"
        "!!! 시스템 지침: 알림에 대한 응답!!!\n"
        f"App Name: {app_name}\n"
        f"Content Summary / Image Context: {content}\n"
        "--------------------------------------------------\n"
        "작업: 방금 화면에서 시스템 알림 또는 메시지를 받았습니다.\n"
        f"{expired}"
        "캐릭터 컨셉을 반드시 맞춰서 행동하고 알림과 관련된 말을 하세요. 짧게 하세요\n"
        "JSON을 출력하지 말고 자연스럽게 말하세요."
    )


async def handle_notification(websocket: WebSocket, client_id: str, data: dict, conn_key: str = "",
                              source: str = SOURCE_NOTIFICATION):
    """알림 한 건에 대한 캐릭터 반응을 만들어 보낸다.

    data: app_name·content(요약 텍스트)·image_id(temp_images의 캡처 파일명, 선택)·tts(false면 합성 생략). 둘 다 없으면
    아무것도 안 한다. image_id는 resolve_temp_image로만 경로가 된다 — 임시 폴더 안의 실제 파일 이름이 아니면 이미지 없는
    알림으로 본다(그 값이 가리키는 파일은 읽지도 지우지도 않는다).
    conn_key: bg_sessions 등록 키 — 있으면 사용자 chat 도착 시 리더가 이 턴을 cancel_ev로 끊는다.
    source: notification(클라 알림 op) 또는 notify(외부 트리거 — 서버가 넣은 op). 프레임 규칙은 speak_background.
    어느 경로든 끝나면 임시 이미지를 지운다. 예외는 경고 로그로 삼키고 클라에는 아무것도 보내지 않는다.
    """
    app_name = data.get("app_name", "System")
    content = data.get("content", "")

    # 이미지가 넘어왔을 경우 임시 폴더 안의 실제 파일인지 확인 — 아니면 이미지 없이 진행
    img_path = resolve_temp_image(data.get("image_id"))
    valid_paths = [img_path] if img_path else []

    if not content and not valid_paths:
        return

    utt = Utterance(prompt=notification_prompt(app_name, content), source=source, image_paths=valid_paths,
                    tts=tts_requested(data), reason=f"[{app_name}] 알림 감지 반응", label=f"App: {app_name}")
    try:
        await speak_background(websocket, client_id, conn_key, utt)
    finally:
        # 사용 완료된 임시 이미지 삭제
        cleanup_temp_images(valid_paths)


async def speak_background(websocket: WebSocket, client_id: str, conn_key: str, utt: Utterance) -> str:
    """선톡 한 건을 말한다 → SPOKEN | SUPERSEDED | EMPTY | ERROR.

    STREAM_CHAT이면 문장 스트리밍(chat_segment·chat_end, source=utt.source), 아니면 단발 생성 → TTS → notification_result.
    utt.source가 notification(클라가 관찰 잠금을 걸고 보낸 요청)이면 아무 말도 못 했을 때도 notification_result 한 건(양보는
    superseded, 그 밖은 empty·단발 빈 응답)으로 잠금을 풀어 준다. 그 밖의 출처(notify·greeting)는 말한 경우에만 프레임을
    보낸다 — 클라가 잠금을 걸지 않은 턴의 무방출 결과가 다른 요청의 잠금을 풀지 않게. 단발 결과 프레임에는 source를 덧붙인다.
    말한 발화는 BackgroundEvent로 기록한다. 예외는 경고 로그로 삼키고 ERROR(프레임 없음)."""
    ack_noop = utt.source == SOURCE_NOTIFICATION
    bg_turn = None
    cancel_ev = threading.Event()
    if conn_key:
        bg_turn, cancel_ev = bg_sessions.begin(conn_key)
    try:
        if bool(getattr(server_config.LLM, "STREAM_CHAT", False)):
            result = await _speak_streaming(websocket, client_id, conn_key, utt, (bg_turn, cancel_ev), ack_noop)
            bg_turn = None                # stream_plain_turn이 sessions.end를 이미 했다 — finally 중복 방지
            return result
        return await _speak_single(websocket, client_id, utt, cancel_ev, ack_noop)
    except Exception as e:
        logger.warning(f"⚠️ Notification Handling Failed: {e}")
        return ERROR
    finally:
        if bg_turn is not None:
            bg_sessions.end(conn_key, bg_turn)


async def _speak_streaming(websocket: WebSocket, client_id: str, conn_key: str, utt: Utterance, turn,
                           ack_noop: bool) -> str:
    """[스트리밍] 평문 조각 → 문장별 정리·방출 → chat_end(source). 결과 프레임은 방출 0건이고 ack_noop일 때만
    (스펙 2026-09-10 §3-7)."""
    gen = stream_plain_response(
        _build_notification_messages(utt.prompt, "Neutral", memory_block=utt.memory_block), id_slot=SLOT_MISC,
        max_response_tokens=server_config.LLM.NOTIFY_MAX_TOKENS, cancel=turn[1],
        image_paths=utt.image_paths, purpose="notification")
    outcome = await stream_plain_turn(
        websocket, conn_key, bg_sessions, turn, gen, source=utt.source,
        postprocess=_clean_notification, first_deadline=_FIRST_DEADLINE_SEC,
        wall_deadline=_WALL_DEADLINE_SEC, tts=utt.tts)
    if not outcome.emitted:
        if outcome.cancelled:
            logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — 방출 전 중단 ({utt.source})")
            if ack_noop:
                await send_bg_superseded(websocket, "notification_result")
            return SUPERSEDED
        if outcome.timed_out or outcome.error is not None:
            why = ("타임아웃" if outcome.timed_out
                   else f"오류 {type(outcome.error).__name__}: {outcome.error}")
            logger.warning(f"⚠️ Notification: 스트림 {why} — 반응 생략 ({utt.source})")
        if ack_noop:
            await websocket.send_json({
                "op": "notification_result", "should_speak": False, "llm_response": None,
                "reason": "empty", "emotion": "Neutral", "audio_filename": None, "audio_url": None,
            })
        return EMPTY
    # 취소·타임아웃·중도 오류 모두 "끝까지 전달되지 않음" — 클라가 chat_end.error를 받는 것과 대칭으로
    # 로그에도 중단 표식을 붙인다(관찰 발화와 동일 규칙).
    cut = outcome.cancelled or outcome.timed_out or outcome.error is not None
    logger.info(f"🔔 Notification[{client_id}] {utt.label} -> Msg: {outcome.full_text} "
                f"({len(outcome.emitted)} seg{', cut' if cut else ''}, {utt.source})")
    logged_text = f"{outcome.full_text}\n{CANCELLED_LOG_MARKER}" if cut else outcome.full_text
    await record_log(memory.BACKGROUND_EVENT_USER, logged_text, outcome.final_emo, ws=websocket)
    return SPOKEN


async def _speak_single(websocket: WebSocket, client_id: str, utt: Utterance, cancel_ev, ack_noop: bool) -> str:
    """[단발] 생성 → 감정·TTS → notification_result. ack_noop가 아니면(외부 트리거·하루 첫 인사) 말한 경우에만 프레임을
    보내고 그 프레임에 source를 붙인다. 양보(LLMCancelled·결과 뒤 취소)는 ack_noop일 때만 superseded 프레임."""

    def run_llm():
        """단발 경로의 LLM 호출(스레드에서 실행) — 취소되면 LLMCancelled가 전파된다."""
        llm_out = generate_llm_response(
            user_input=utt.prompt,
            recent_conversation=[],
            inputType=InputTypeValue.NOTIFICATION,
            emotion="Neutral",
            image_paths=utt.image_paths,
            cancel=cancel_ev,
            memory_block=utt.memory_block,
        )
        # 앞뒤 따옴표 및 Lucia: 같은 태그 제거
        return _clean_notification(llm_out)

    def process_tts(message):
        """단발 경로의 뒤처리(스레드에서 실행) — 감정 분석과, TTS가 켜져 있으면 합성. (감정, wav 바이트 또는 None).
        TTS 입력에서만 이모지와 TTS 언어가 못 읽는 일본어·한자를 뺀다(clean_for_tts, 보고서 D15) — 말할 글자가
        하나도 안 남으면 합성하지 않는다. 화면에 보낼 message는 그대로다. 조용한 모드면 합성하지 않는다(보고서 F10)."""
        tts_text = clean_for_tts(message)
        emo_out = analyze_emotion(message)

        wav_bytes = None
        if utt.tts and server_config.TTS.TTS_MODE != 0 and tts_text:
            wav_bytes = text_to_speech(tts_text, emo_out)

        return emo_out, wav_bytes

    try:
        message = await asyncio.to_thread(run_llm)
    except LLMCancelled:
        logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — LLM 중단 ({utt.source})")
        if ack_noop:
            await send_bg_superseded(websocket, "notification_result")
        return SUPERSEDED
    if cancel_ev.is_set():
        logger.info(f"🔔 Notification[{client_id}]: 사용자 chat에 양보 — 결과 폐기 ({utt.source})")
        if ack_noop:
            await send_bg_superseded(websocket, "notification_result")
        return SUPERSEDED
    if not message and not ack_noop:
        return EMPTY
    emo_out, wav_bytes = await asyncio.to_thread(process_tts, message)

    audio_filename = None
    audio_url = None

    if wav_bytes is not None:
        audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)

    # 2. 클라이언트로 결과 전송 (observe_result와 동일한 포맷을 보장하기 위해 should_speak 등 포함)
    frame = {
        "op": "notification_result",
        "should_speak": True if message else False,
        "llm_response": message,
        "reason": utt.reason,
        "emotion": emo_out,
        "audio_filename": audio_filename,
        "audio_url": audio_url
    }
    if utt.source != SOURCE_NOTIFICATION:
        frame["source"] = utt.source              # 외부 트리거·하루 첫 인사 — 클라가 알림과 구분한다(추가 필드)
    await websocket.send_json(frame)
    logger.info(f"🔔 Notification[{client_id}] {utt.label} -> Msg: {message} ({utt.source})")

    # 발화(메시지 생성)한 경우에만 백그라운드 이벤트로 기록
    if message:
        await record_log(memory.BACKGROUND_EVENT_USER, message, emo_out, ws=websocket)
        return SPOKEN
    return EMPTY
