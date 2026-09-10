# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/segment_stream.py
# 문장 단위 스트리밍 공용부 — 세그먼트 방출기(채팅·자비스·선톡 공유)와 평문 스트림 골격(선톡 전용).
# 스펙: docs/superpowers/specs/2026-09-10-background-utterance-streaming-design.md §3-1.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import re
import time

from fastapi import WebSocket

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import store_wav

logger = logging.getLogger("server.handlers")

# 중단된 턴의 로그 표식 줄 — 로그 창에서 "왜 짧게 끝났는지"가 보이게 한다. 프롬프트 히스토리에서는
# memory.strip_tool_summary가 걷어낸다([도구] 줄과 동일 취급).
CANCELLED_LOG_MARKER = memory.CANCELLED_MARKER_PREFIX + " 재생 중단 — 이후 내용은 전달되지 않았어요"


class SegmentEmitter:
    """한 턴(turn_id)의 문장 방출기 — 일반 채팅·자비스·선톡 스트리밍이 공유한다 (게이트 스펙 §3-2).

    감정 정책(§5): 첫 방출 문장에서 analyze_emotion 1회 → 턴 전체의 TTS 참조·세그먼트 표기 고정.
    취소·전송 실패 시 False를 돌려주고(전송 실패는 cancel_ev도 세운다) 이후 emit은 no-op이 된다.
    source(chat|observe|notification)는 클라 원장이 배경 턴 승격 규칙을 고르는 근거다(스펙 2026-09-10 §4-2).
    """

    def __init__(self, websocket: WebSocket, turn_id: str, cancel_ev, req_id: str = "",
                 source: str = "chat"):
        self._websocket = websocket
        self.turn_id = turn_id
        self.req_id = req_id     # 클라 대기 회계용 에코 (스펙 2026-09-02 §3) — 배경 턴은 빈 문자열
        self.source = source
        self._cancel_ev = cancel_ev
        self.emo = None          # 첫 방출 문장 감정 (None = 아직 없음)
        self.seq = 0
        self.emitted = []        # 실제로 나간 문장들 (로그·취소 범위)
        self.first_sent_at = None   # 첫 세그먼트 전송 시각(perf_counter) — 첫 소리 지연 지표

    async def emit(self, sentence: str) -> bool:
        if self._cancel_ev.is_set():
            return False
        # 비-think 모드 잔여 태그 방어. 한계: 사고 블록이 문장 경계에 걸쳐 갈라지면
        # 양쪽 다 패턴 불일치로 새어나갈 수 있다(enable_thinking=False 기본에선 발생 희박).
        sent_text = llm_handler._strip_reasoning_tags(sentence)
        if not sent_text:
            return False
        if self.emo is None:
            self.emo = await asyncio.to_thread(analyze_emotion, sent_text)
        wav_bytes = None
        if server_config.TTS.TTS_MODE != 0:
            tts_text = re.sub(r'[^\u0000-\uFFFF]', '', sent_text)
            wav_bytes = await asyncio.to_thread(text_to_speech, tts_text, self.emo)
        if self._cancel_ev.is_set():
            return False
        audio_filename, audio_url = "", ""
        if wav_bytes is not None:
            audio_filename, audio_url = store_wav(wav_bytes, self._websocket.url.hostname)
        try:
            await self._websocket.send_json({
                "op": "chat_segment", "turn_id": self.turn_id, "req_id": self.req_id,
                "source": self.source, "seq": self.seq,
                "text": sent_text, "emotion": self.emo,
                "audio_filename": audio_filename, "audio_url": audio_url,
                "tts_enabled": server_config.TTS.TTS_MODE != 0,
            })
        except Exception:
            self._cancel_ev.set()     # 소켓이 죽었다 — 남은 파이프라인 중단
            return False
        if self.first_sent_at is None:
            self.first_sent_at = time.perf_counter()
        self.emitted.append(sent_text)
        self.seq += 1
        return True
