# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/chat_support.py
# chat.py와 Core/jarvis/turn.py가 함께 쓰는 공용 헬퍼 — 로그 한 줄 기록, 컨텍스트 토큰 예산,
# 업로드 이미지 존재 확인, 사실 기억 추출 예약, 응답 한 문장 마무리(감정·TTS·전송·로그).
# 이름이 _로 시작해도 패키지 밖(Core/jarvis/turn.py)에서 `cs._foo`로 쓴다 — 모듈 내부 전용이 아니다.
# EN: Helpers shared by handlers/chat.py and Core/jarvis/turn.py — reply logging, context token budget,
#     upload-image validation, memory-extraction scheduling, non-streaming reply finalization and
#     clamping of client-supplied Jarvis settings.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import WebSocket

import Core.memory.worker as memory_worker
import Core.runtime.server_config as server_config
import Core.speech.audio_store as audio_store
from Core.emotion import analyzer
from Core.speech.tts_client import text_to_speech
from Core.speech.tts_text import clean_for_tts
from Core.speech.audio_store import store_wav
from Core.server.handlers import common

logger = logging.getLogger("server.handlers")


def _log_llm_reply(text: str, *, cancelled: bool = False) -> None:
    """캐릭터의 최종 답변을 LLM 로그 창에 한 줄로 남긴다.

    비스트리밍 경로는 llm_handler._execute_llm_request가 "🔹 LLM 응답:"을 찍지만, 스트리밍 경로는
    문장 조각만 흘러가고 자비스 루프의 raw 로그는 80자에서 잘린다. 🔹 마커는 output_pipeline이
    llm 채널로 분류하는 기준이라 같은 마커를 쓴다. 중단된 턴은 클라가 실제로 받은 데까지만 남긴다."""
    if not text:
        return
    tag = "[중단됨]" if cancelled else ""
    print(f"🔹 LLM 응답{tag}: {text}")


def _context_tokens() -> int:
    """현재 모드(로컬 슬롯 컨텍스트 / API context_tokens)의 프롬프트 토큰 예산 — 컨텍스트 조회·히스토리 축소의 기준."""
    return server_config.llm_context_tokens()


def _existing_image_paths(img_ids: list) -> list:
    """클라이언트가 올린 image_id 중 임시 폴더에 실제로 있는 파일만 고른다(audio_store.resolve_temp_image).
    경로 성분이 섞인 id는 같은 이름의 임시 파일이 있어도 버린다 — 임시 폴더 밖으로 빠져나가지 못한다.
    목록이 아니면 첨부 없음."""
    if not isinstance(img_ids, (list, tuple)):
        return []
    paths = [audio_store.resolve_temp_image(i) for i in img_ids]
    return [p for p in paths if p]


def _start_memory_worker():
    """턴 종료 — 사실 기억 추출을 예약한다(2초 유예·chat 도착 시 양보, memory_worker 참조)."""
    memory_worker.schedule()


async def _finalize_chat(websocket: WebSocket, data: dict, text: str, reply_text: str,
                         extra_log_line: str = "", tool_turn: str = None, session_id=None):
    """응답 한 문장을 마무리한다 — 감정 분석·TTS(스레드) → chat_result 전송 → 대화 로그 기록
    → 기억 추출 워커. 일반 경로와 자비스 경로가 같은 순서·같은 포맷을 쓰도록 한곳에 모았다.
    extra_log_line은 로그에만 덧붙는다(TTS·화면 표시용 llm_response에는 넣지 않는다).
    tool_turn(자비스 턴의 도구 왕복 JSON)은 로그 행 toolTurn 컬럼으로만 간다(스펙 2026-09-24 §3).
    session_id는 턴 시작 때 읽은 세션(스펙 2026-10-08 §4-2) — record_log로 그대로 넘긴다.
    조용한 모드(보고서 F10): data의 tts가 false면 합성만 건너뛴다(감정·글은 그대로)."""
    voice = common.tts_requested(data)

    def synthesize():
        """스레드에서 감정 분석 + (TTS 켜짐이면) 합성 — (감정, wav_bytes|None). TTS 입력에서만 이모지와 TTS 언어가
        못 읽는 일본어·한자를 빼고(clean_for_tts, 보고서 D15), 말할 글자가 하나도 안 남으면 합성하지 않는다."""
        tts_text = clean_for_tts(reply_text)
        emo_out = analyzer.analyze_emotion(reply_text)

        if voice and server_config.TTS.TTS_MODE != 0 and tts_text:
            wav_bytes = text_to_speech(tts_text, emo_out)
        else:
            wav_bytes = None

        return emo_out, wav_bytes

    emo_res, wav_bytes = await asyncio.to_thread(synthesize)

    audio_filename = None
    audio_url = None

    if wav_bytes is not None:
        audio_filename, audio_url = store_wav(wav_bytes, websocket.url.hostname)

    try:
        await websocket.send_json({
            "op": "chat_result",
            "llm_response": reply_text,
            "emotion": emo_res,
            "audio_filename": audio_filename,
            "audio_url": audio_url
        })
    except RuntimeError as e:
        if "once a close message has been sent" in str(e):
            logger.warning("⚠️ Client disconnected before receiving the chat result.")
        else:
            raise e

    # 응답 시점에 대화 로그 기록 — 기억 추출 워커보다 먼저 넣어야 이번 턴이
    # 추출 대상 범위(워터마크 이후)에 포함된다. userTime은 클라이언트가 보낸
    # 시각이 있으면 그대로, 없으면 수신(기록) 시각.
    logged_text = f"{reply_text}\n{extra_log_line}" if extra_log_line else reply_text
    await common.record_log(text, logged_text, emo_res, user_time=data.get("user_time"), ws=websocket,
                            tool_turn=tool_turn, session_id=session_id)

    # 워터마크 이후 새 대화가 쌓였으면 백그라운드에서 사실 기억 추출
    _start_memory_worker()


def _capture_followup(count: int) -> str:
    """capture_screen 결과 이미지를 다음 턴에 붙일 때 모델에게 주는 안내 문구."""
    return (f"(자동 첨부) 방금 capture_screen으로 캡처한 화면 이미지 {count}장입니다. "
            "이 이미지를 보고 이어서 답하세요.")


def _file_image_followup(count: int) -> str:
    """view_file로 연 이미지 파일을 다음 호출에 붙일 때 모델에게 주는 안내 문구(보고서 F21)."""
    return (f"(자동 첨부) 방금 view_file로 연 이미지 파일 {count}장입니다. "
            "이 이미지를 보고 이어서 답하세요.")


def _clamp_int(value, low: int, high: int, default: int) -> int:
    """클라이언트가 보낸 정수 설정(자비스 max_calls 등)을 int로 읽고 [low, high]로 클램프한다. 변환 실패면 default."""
    try:
        n = int(value)
    except (TypeError, ValueError):
        n = default
    return max(low, min(high, n))


def _as_float(value, default: float, low: float, high: float) -> float:
    """클라이언트가 보낸 초 단위 설정을 float으로 읽고 허용 범위로 클램프한다."""
    try:
        n = float(value)
    except (TypeError, ValueError):
        n = default
    if n != n:      # NaN — 비교가 모두 False라 클램프를 통과해 버린다
        n = default
    return max(low, min(high, n))
