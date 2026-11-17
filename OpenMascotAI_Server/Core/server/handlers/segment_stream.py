# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/segment_stream.py
# 문장 단위 스트리밍 공용부 — 세그먼트 방출기(채팅·자비스·선톡 공유)와 평문 스트림 골격(선톡 전용).
# 스펙: docs/superpowers/specs/2026-09-10-background-utterance-streaming-design.md §3-1.
# SegmentEmitter는 handlers/chat·Core/jarvis/turn이, stream_plain_turn은 Core/observe/handler·notification이 쓴다.
# 조용한 모드(보고서 F10): 방출기·평문 골격 모두 tts=False면 합성만 건너뛴다(세그먼트 tts_enabled=false).
# EN: Sentence-level streaming primitives. SegmentEmitter turns one sentence into emotion + TTS +
#     a chat_segment frame; stream_plain_turn runs a plain-text LLM generator through a producer thread,
#     sentinel hold-back and deadlines, ending with chat_end. Used by chat, Jarvis and background utterances.
#     tts=False (quiet mode) skips synthesis only.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import queue
import threading
import time
import uuid
from dataclasses import dataclass, field
from typing import Optional

from fastapi import WebSocket

import Core.llm.handler as llm_handler
import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.emotion.analyzer import analyze_emotion
from Core.llm.prompts import PASS_LSTRIP_CHARS
from Core.llm.sentence_splitter import SentenceSplitter
from Core.speech.tts_client import text_to_speech
from Core.speech.tts_text import clean_for_tts
from Core.speech.audio_store import store_wav

logger = logging.getLogger("server.handlers")

# 중단된 턴의 로그 표식 줄 — 로그 창에서 "왜 짧게 끝났는지"가 보이게 한다. 프롬프트 히스토리에서는
# memory.strip_tool_summary가 걷어낸다([도구] 줄과 동일 취급).
CANCELLED_LOG_MARKER = memory.CANCELLED_MARKER_PREFIX + " 재생 중단 — 이후 내용은 전달되지 않았어요"


class SegmentEmitter:
    """한 턴(turn_id)의 문장 방출기 — 일반 채팅·자비스·선톡 스트리밍이 공유한다 (2026-08-31 게이트 스펙 §3-2).

    감정 정책(2026-08-31 채팅 스트리밍 스펙 §5): 첫 방출 문장에서 analyze_emotion 1회 → 턴 전체의 TTS 참조·세그먼트 표기 고정.
    취소·전송 실패 시 False를 돌려주고(전송 실패는 cancel_ev도 세운다) 이후 emit은 no-op이 된다.
    source(chat|observe|notification|greeting|notify)는 클라 원장이 배경 턴 승격 규칙을 고르는 근거다(스펙 2026-09-10 §4-2).
    tts=False(조용한 모드, 보고서 F10)면 합성만 건너뛴다 — 세그먼트의 tts_enabled도 false라 클라는 TTS 꺼짐과 같은
    재생 규칙(자막만 바로 붙임)을 쓴다. 글·감정 프레임은 그대로다.
    """

    def __init__(self, websocket: WebSocket, turn_id: str, cancel_ev, req_id: str = "",
                 source: str = "chat", tts: bool = True):
        """cancel_ev는 stream_session의 threading.Event — 세워지면 이후 emit이 즉시 False를 돌려준다.
        tts: 이 턴에 음성을 합성할지(페이로드 tts, 기본 켬) — 서버 TTS가 꺼져 있으면 어느 쪽이든 합성하지 않는다."""
        self._websocket = websocket
        self.turn_id = turn_id
        self.req_id = req_id     # 클라 대기 회계용 에코 (스펙 2026-09-02 §3) — 배경 턴은 빈 문자열
        self.source = source
        self._tts = bool(tts)
        self._cancel_ev = cancel_ev
        self.emo = None          # 첫 방출 문장 감정 (None = 아직 없음)
        self.seq = 0
        self.emitted = []        # 실제로 나간 문장들 (로그·취소 범위)
        self.first_sent_at = None   # 첫 세그먼트 전송 시각(perf_counter) — 첫 소리 지연 지표

    async def emit(self, sentence: str) -> bool:
        """문장 하나를 방출한다: 잔여 사고 태그 제거 → (첫 문장이면) 감정 분석 → TTS(스레드) → chat_segment 전송.
        취소·빈 문장·전송 실패면 False. 이벤트 루프에서만 부른다(감정·TTS는 to_thread)."""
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
        synth_on = self._tts and server_config.TTS.TTS_MODE != 0
        if synth_on:
            # TTS 입력만 정리한다(이모지·TTS 언어가 못 읽는 일본어·한자, 보고서 D15) — 화면 문장(text)은 그대로.
            # 말할 글자가 하나도 안 남으면 합성하지 않고 소리 없이 문장만 보낸다.
            tts_text = clean_for_tts(sent_text)
            if tts_text:
                wav_bytes = await asyncio.to_thread(text_to_speech, tts_text, self.emo)
        if self._cancel_ev.is_set():
            return False
        audio_filename, audio_url = "", ""
        if wav_bytes is not None:
            # 음성 파일을 쓰지 못해도(저장 공간·권한) 턴을 깨지 않는다 — 이 문장만 소리 없이 보낸다(말할 글자가 없을 때와 같은
            # 프레임). 예외를 올리면 채팅·자비스 턴은 앞 문장을 이미 내보낸 채 chat_end 없이 끝난다(점검 2026-11-17 S-15).
            try:
                audio_filename, audio_url = store_wav(wav_bytes, self._websocket.url.hostname)
            except Exception as e:
                logger.warning(f"⚠️ [STREAM] 음성 파일 저장 실패 — 이 문장은 소리 없이 보냅니다: {type(e).__name__}: {e}")
        try:
            await self._websocket.send_json({
                "op": "chat_segment", "turn_id": self.turn_id, "req_id": self.req_id,
                "source": self.source, "seq": self.seq,
                "text": sent_text, "emotion": self.emo,
                "audio_filename": audio_filename, "audio_url": audio_url,
                "tts_enabled": synth_on,
            })
        except Exception:
            self._cancel_ev.set()     # 소켓이 죽었다 — 남은 파이프라인 중단
            return False
        if self.first_sent_at is None:
            self.first_sent_at = time.perf_counter()
        self.emitted.append(sent_text)
        self.seq += 1
        return True


@dataclass
class StreamOutcome:
    """stream_plain_turn의 결과 — 호출자(관찰·알림)가 기록·통계·no-op 프레임을 결정하는 재료."""
    emitted: list = field(default_factory=list)   # 실제로 나간 문장
    full_text: str = ""        # 방출 문장 이어붙임(방출 0건이면 "")
    final_emo: str = "neutral"  # 전문 재분석 감정(전문 없으면 첫 문장 감정, 그것도 없으면 neutral)
    cancelled: bool = False    # 외부 취소(새 chat·chat_cancel·WS 종료)
    declined: bool = False     # 센티널로 끝남(프레임 0건)
    timed_out: bool = False    # first/wall 마감 초과
    error: Optional[Exception] = None
    first_ms: Optional[float] = None   # 시작 → 첫 세그먼트 전송(ms). 방출 0건이면 None
    total_ms: float = 0.0


# 소비자가 큐를 살피는 주기 — 마감 판정과 취소 전파가 이 간격 안에서 이루어진다.
_POLL_SEC = 0.1


def _get(q: "queue.Queue", timeout: float):
    """timeout까지 큐를 기다리고, 비어 있으면 None — 소비 루프가 to_thread로 돌려 마감 판정 기회를 얻는다."""
    try:
        return q.get(timeout=timeout)
    except queue.Empty:
        return None


async def stream_plain_turn(websocket: WebSocket, conn_key: str, sessions, turn, gen, *, source: str,
                            holdback_sentinel: Optional[str] = None,
                            first_deadline: float = 15.0, wall_deadline: float = 30.0,
                            postprocess=None, tts: bool = True) -> StreamOutcome:
    """평문 조각 제너레이터 → 문장 분리 → SegmentEmitter → chat_end (스펙 2026-09-10 §3-1).
    tts=False(조용한 모드, 보고서 F10)는 방출기에 그대로 넘긴다 — 합성만 건너뛴다.

    - turn=(turn_id, cancel_ev)는 호출자가 sessions.begin으로 연 것. 종료 시 sessions.end.
    - holdback_sentinel: 누적 앞 len(sentinel)자가 센티널이면 declined — 프레임을 하나도 보내지 않는다.
      스트림이 그 길이 전에 끝나면 그대로 방출한다.
    - first_deadline: 센티널 판정 또는 첫 세그먼트 전송까지. wall_deadline: 스트림 전체.
      초과 시 cancel_ev를 세워 생성을 끊고, 방출분까지로 종결(timed_out=True).
    - chat_end는 방출 1건 이상일 때만 보낸다. 방출 0건(declined·취소·타임아웃·오류·빈 전문)은 프레임을
      보내지 않고 호출자가 should_speak=False 프레임으로 클라 잠금을 푼다.
    - postprocess(sentence)->str: 문장별 정리 훅. 빈 문자열이 되면 그 문장은 방출하지 않는다.
    """
    turn_id, cancel_ev = turn
    if not turn_id:
        # conn_key가 비어 sessions.begin을 거치지 않은 호출 등 — 클라 원장은 turn_id로 세그먼트를 묶으므로
        # 프레임에 null이 나가면 안 된다. sessions.end는 자기 턴 매칭이라 새 id여도 무해하다.
        turn_id = uuid.uuid4().hex
    q: queue.Queue = queue.Queue()
    started = time.perf_counter()

    def producer():
        """별도 스레드: gen의 조각을 센티널 홀드백 → 문장 분리 → ("sent", 문장)으로 큐에 넣고, 끝나면
        ("done", (err, declined))를 반드시 넣는다. cancel_ev가 서면 조각 루프를 끊는다."""
        splitter = SentenceSplitter()
        held = ""
        deciding = bool(holdback_sentinel)   # 빈 센티널은 홀드백 없음(첫 조각 무조건 declined 방지)
        declined = False
        err = None
        try:
            for piece in gen:
                if cancel_ev.is_set():      # 조각마다 확인 — 홀드백 continue가 검사를 건너뛰지 않게 맨 앞에
                    break
                if deciding:
                    held += piece
                    # 비교용 문자열: 앞 공백·따옴표·백틱 제거 — 모델이 "<pass>"·`<pass>`로 감싸도 센티널로 본다
                    probe = held.lstrip(PASS_LSTRIP_CHARS)
                    if len(probe) < len(holdback_sentinel):
                        continue
                    deciding = False
                    if probe.startswith(holdback_sentinel):
                        declined = True
                        break
                    piece = held            # 센티널이 아니면 원문 그대로 분리기로
                for s in splitter.feed(piece):
                    q.put(("sent", s))
            if deciding and held.strip():
                # 센티널 길이 전에 끝난 짧은 한마디 — 그대로 방출
                for s in splitter.feed(held):
                    q.put(("sent", s))
            if not declined:
                tail = splitter.flush()
                if tail:
                    q.put(("sent", tail))
        except Exception as e:
            err = e
        finally:
            try:
                gen.close()     # model_lock 해제 보장 (제너레이터 미소진 케이스)
            except Exception as close_err:
                logger.warning(f"⚠️ [BG-STREAM] 제너레이터 close 실패: {close_err}")
            # done 센티널은 어떤 경우에도 반드시 들어가야 한다 — 소비자 영구 블록 방지
            q.put(("done", (err, declined)))

    threading.Thread(target=producer, daemon=True).start()

    emitter = SegmentEmitter(websocket, turn_id, cancel_ev, source=source, tts=tts)
    stream_err = None
    declined = False
    timed_out = False
    consumer_failed = False
    try:
        while True:
            item = await asyncio.to_thread(_get, q, _POLL_SEC)
            # 마감 판정은 큐가 비었을 때만이 아니라 매 반복 방출 전에 한다 — 프로듀서가 소비자(문장당 TTS)보다
            # 빠르면 큐가 비는 일이 없어 wall 상한이 사라지기 때문
            if not timed_out and not cancel_ev.is_set():
                elapsed = time.perf_counter() - started
                limit = first_deadline if emitter.seq == 0 else wall_deadline
                if elapsed >= limit:
                    timed_out = True
                    cancel_ev.set()       # 생성 중단 — done 센티널은 그래도 온다
            if item is None:
                continue
            kind, val = item
            if kind == "done":
                producer_err, declined = val
                if stream_err is None:      # 소비자 오류가 먼저면 그것이 원인 — 프로듀서 쪽(대개 None)으로 덮지 않는다
                    stream_err = producer_err
                break
            if cancel_ev.is_set():
                continue    # 취소·타임아웃 — done 센티널까지 큐만 비운다
            try:
                sentence = postprocess(val) if postprocess is not None else val
                if not sentence or not sentence.strip():
                    continue
                await emitter.emit(sentence)
            except Exception as e:
                # 소비자 측 오류(TTS 저장·감정 분석·후처리) — 프로듀서 오류와 같이 stream_err로 흡수하고
                # 생성을 끊은 뒤 done 센티널까지 비운다. 방출 ≥1이면 아래에서 chat_end(error)로 종결해
                # 클라 배경 턴이 열린 채 남지 않게 한다.
                if stream_err is None:
                    stream_err = e
                consumer_failed = True
                cancel_ev.set()
    except BaseException:
        cancel_ev.set()     # 태스크 취소 등 — 프로듀서와 LLM 스트림도 같이 세운다
        raise
    finally:
        sessions.end(conn_key, turn_id)

    # 소비자 오류로 세운 cancel_ev는 외부 취소가 아니다 — error 문자열에 예외 메시지가 남게 한다
    cancelled = cancel_ev.is_set() and not timed_out and not consumer_failed
    full_text = " ".join(emitter.emitted)
    final_emo = emitter.emo or "neutral"
    if full_text:
        try:
            final_emo = await asyncio.to_thread(analyze_emotion, full_text)
        except Exception as e:
            logger.warning(f"⚠️ [BG-STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")
        error = ("cancelled" if cancelled else "timeout" if timed_out
                 else "" if stream_err is None else str(stream_err))
        try:
            await websocket.send_json({
                "op": "chat_end", "turn_id": turn_id, "req_id": "", "source": source,
                "llm_response": full_text, "emotion": final_emo,
                "segments": emitter.seq, "error": error,
            })
        except Exception:
            pass

    total_ms = (time.perf_counter() - started) * 1000.0
    first_ms = None if emitter.first_sent_at is None else (emitter.first_sent_at - started) * 1000.0
    return StreamOutcome(emitted=list(emitter.emitted), full_text=full_text, final_emo=final_emo,
                         cancelled=cancelled, declined=declined, timed_out=timed_out,
                         error=stream_err, first_ms=first_ms, total_ms=total_ms)
