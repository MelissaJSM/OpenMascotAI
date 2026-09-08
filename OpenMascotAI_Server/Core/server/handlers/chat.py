# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/chat.py
# WebSocket op "chat" — 대화 컨텍스트 조회 → LLM → 감정/TTS → chat_segment/chat_end, 로그 기록·사실 기억 추출.
# 자비스 ON이면 카탈로그 전체, OFF면(기본) 웹 도구 2개만 실어 같은 도구 왕복 루프를 탄다(2026-09-02).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import functools
import json
import logging
import os
import queue
import re
import threading
from types import SimpleNamespace

from fastapi import WebSocket

import Core.ai.context_guard as context_guard
import Core.ai.jarvis_tools as jarvis_tools
import Core.ai.llm_handler as llm_handler
import Core.ai.llm_prompts as llm_prompts
import Core.ai.memory as memory
import Core.ai.web_tools as web_tools
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue
from Core.ai.sentence_splitter import SentenceSplitter
from Core.ai.tts_client import text_to_speech
from Core.db.sql import DatabaseManager
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.handlers.common import cleanup_temp_images, record_log, ws_error, send_chat_superseded
import Core.server.memory_worker as memory_worker
from Core.server.observe_timeline import timeline_store
from Core.server.stream_session import stream_sessions
from Core.server.tool_waiter import ToolTurnPreempted, tool_waiter

logger = logging.getLogger("server.handlers")


def _activity_block(client_id: str) -> str:
    """[최근 화면 활동] 블록(스펙 2026-09-08 quiet-observe §3-3).

    클라 식별이 없거나 저장소가 실패하면 빈 문자열 — 채팅이 관찰 때문에 실패하지 않는다.
    블록 본문만 돌려준다(제목 줄·프롬프트 배치는 llm_prompts._build_chat_messages의 몫).
    """
    if not client_id:
        return ""
    try:
        block = timeline_store.recent_block(client_id)
    except Exception as e:
        logger.warning(f"⚠️ Chat: 최근 활동 블록 생성 실패 — 블록 없이 진행 ({e})")
        return ""
    if block:
        logger.info(f"💬 Chat[{client_id}]: activity_block lines={block.count(chr(10)) + 1}")
    return block


async def handle_chat(websocket: WebSocket, data: dict, conn_key: str = None,
                      client_id: str = ""):
    text = data.get("text", "")
    is_emotion = bool(data.get("emotion"))
    img_ids = data.get("image_ids") or []
    if data.get("image_id"): img_ids.append(data.get("image_id"))

    # 🟢 [추가] 클라이언트에서 'think' 값을 받아옵니다. (안 보내면 기본값 False로 초고속 모드)
    use_think = bool(data.get("think", False))

    if not text and not img_ids: return

    conn_key = conn_key or ""
    req_id = str(data.get("req_id") or "")        # 클라 발급 — 모든 세그먼트·종결·오류 프레임에 에코(스펙 2026-09-02 §3)
    streaming = bool(getattr(server_config.LLM, "STREAM_CHAT", False))
    # 취소 창 제거(스펙 §4-2): 컨텍스트 준비(DB·RAG 최대 6초) **전에** 턴을 등록해 그 사이 도착한
    # chat_cancel·새 chat이 이 턴을 잡을 수 있게 한다. 스트리밍 함수는 turn을 받으면 스스로 begin하지 않는다.
    turn = stream_sessions.begin(conn_key) if streaming else None
    try:
        await _handle_chat_body(websocket, data, conn_key, text, is_emotion, img_ids, use_think,
                                streaming, turn, req_id,
                                activity_block=_activity_block(client_id))
    except Exception as e:
        # 본문 밖(상태 프레임·DB 핸들 생성 등)에서 새는 예외도 종결 프레임 1건으로 — 클라 대기 회계가 TTL까지 막히지 않게
        logger.warning(f"⚠️ Chat 처리 실패: {e}")
        await ws_error(websocket, str(e), req_id=req_id)
    finally:
        if turn is not None:
            stream_sessions.end(conn_key, turn[0])      # 정상 종료·예외 모두 — 자기 턴일 때만 지운다


async def _handle_chat_body(websocket: WebSocket, data: dict, conn_key: str, text: str,
                            is_emotion: bool, img_ids: list, use_think: bool,
                            streaming: bool, turn, req_id: str, activity_block: str = ""):
    # 도구 루프 분기 — 자비스 ON이면 카탈로그 전체, OFF여도(기본) 웹 도구 2개만 실어 같은 루프를 탄다
    # (스펙 2026-09-02 §2-1). '웹 검색 사용' 설정(DB chat_web_tools)이 꺼져 있으면 예전 순수 대화 경로.
    jarvis = data.get("jarvis")
    jarvis_on = isinstance(jarvis, dict) and bool(jarvis.get("enabled"))
    if jarvis_on or web_tools.chat_web_tools_enabled():
        settings = jarvis if jarvis_on else {}
        web_only = not jarvis_on
        label = "Jarvis" if jarvis_on else "WebChat"
        if streaming:
            try:
                await _run_jarvis_chat_streaming(websocket, data, conn_key, text,
                                                 is_emotion, img_ids, use_think, settings,
                                                 web_only=web_only, turn=turn, req_id=req_id,
                                                 activity_block=activity_block)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat(stream) Failed: {e}")
                await ws_error(websocket, str(e), req_id=req_id)
        else:
            try:
                await _run_jarvis_chat(websocket, data, conn_key, text, is_emotion,
                                       img_ids, use_think, settings, web_only=web_only,
                                       activity_block=activity_block)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat Failed (준비 단계): {e}")
                await ws_error(websocket, str(e), req_id=req_id)
        return

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        recent_logs, memory_block = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, _context_tokens()
        )
    except Exception as e:
        # 컨텍스트 조회 실패도 종결 프레임 1건으로 끝낸다 — 클라 대기 회계(req_id)가 TTL까지 막히지 않게
        logger.warning(f"⚠️ Chat 컨텍스트 조회 실패: {e}")
        await ws_error(websocket, str(e), req_id=req_id)
        return
    finally:
        db.close()

    valid_paths = _existing_image_paths(img_ids)

    if streaming:
        if turn[1].is_set():
            # 준비 단계 중 선점·취소됨 — LLM을 태우지 않는다 (스펙 §4-2)
            cleanup_temp_images(valid_paths)
            await send_chat_superseded(websocket, req_id)
            return
        await websocket.send_json({"op": "status", "stage": "processing"})
        try:
            await _handle_chat_streaming(websocket, data, text, conn_key,
                                         use_think, is_emotion, valid_paths,
                                         recent_logs, memory_block, turn=turn, req_id=req_id,
                                         activity_block=activity_block)
        except Exception as e:
            logger.warning(f"⚠️ Chat(stream) Failed: {e}")
            await ws_error(websocket, str(e), req_id=req_id)
        finally:
            cleanup_temp_images(valid_paths)
        return

    await websocket.send_json({"op": "status", "stage": "processing"})
    try:
        llm_res = await asyncio.to_thread(
            generate_llm_response,
            user_input=text,
            recent_conversation=recent_logs,
            inputType=InputTypeValue.CHAT,
            emotion="Neutral" if is_emotion else "",
            image_paths=valid_paths,
            use_think=use_think,  # 🟢 [추가] 추출한 값을 핸들러로 넘김
            memory_block=memory_block,
            activity_block=activity_block
        )
        await _finalize_chat(websocket, data, text, llm_res)
    except Exception as e:
        logger.warning(f"⚠️ Chat Failed: {e}")
        await ws_error(websocket, str(e), req_id=req_id)
    finally:
        cleanup_temp_images(valid_paths)


# ──────────────────────────────────────────────────────────────────────────────
# 공용 — 컨텍스트 예산, 입력 이미지, 마무리(감정·TTS·전송·로그·기억 추출)
# ──────────────────────────────────────────────────────────────────────────────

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
    try:
        return int(getattr(server_config.LLM, "CONTEXT", 4096))
    except (ValueError, TypeError):
        return 4096


def _existing_image_paths(img_ids: list) -> list:
    """클라이언트가 올린 image_id 중 임시 폴더에 실제로 있는 파일만 고른다.
    basename으로 걸러 "../" 등이 섞인 id가 임시 폴더 밖으로 빠져나가지 못하게 막는다."""
    paths = [os.path.join(TEMP_IMAGE_PATH, os.path.basename(i)) for i in img_ids]
    return [p for p in paths if os.path.exists(p)]


def _start_memory_worker():
    """턴 종료 — 사실 기억 추출을 예약한다(2초 유예·chat 도착 시 양보, memory_worker 참조)."""
    memory_worker.schedule()


async def _finalize_chat(websocket: WebSocket, data: dict, text: str, reply_text: str,
                         extra_log_line: str = ""):
    """응답 한 문장을 마무리한다 — 감정 분석·TTS(스레드) → chat_result 전송 → 대화 로그 기록
    → 기억 추출 워커. 일반 경로와 자비스 경로가 같은 순서·같은 포맷을 쓰도록 한곳에 모았다.
    extra_log_line은 로그에만 덧붙는다(TTS·화면 표시용 llm_response에는 넣지 않는다)."""

    def synthesize():
        tts_text = re.sub(r'[^\u0000-\uFFFF]', '', reply_text)
        emo_out = analyze_emotion(reply_text)

        if server_config.TTS.TTS_MODE != 0:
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
            logger.warning(f"⚠️ Client disconnected before receiving the chat result.")
        else:
            raise e

    # 응답 시점에 대화 로그 기록 — 기억 추출 워커보다 먼저 넣어야 이번 턴이
    # 추출 대상 범위(워터마크 이후)에 포함된다. userTime은 클라이언트가 보낸
    # 시각이 있으면 그대로, 없으면 수신(기록) 시각.
    logged_text = f"{reply_text}\n{extra_log_line}" if extra_log_line else reply_text
    await record_log(text, logged_text, emo_res, user_time=data.get("user_time"))

    # 워터마크 이후 새 대화가 쌓였으면 백그라운드에서 사실 기억 추출
    _start_memory_worker()


# 중단된 스트리밍 턴 로그의 표식 줄 — 스펙 §3-2의 "방출분까지 기록"이 로그 창에서
# 잘림 버그로 보이는 문제(2026-09-01 제보)를 해소한다. 히스토리에서는
# memory.strip_tool_summary가 접두(CANCELLED_MARKER_PREFIX) 기준으로 걷어낸다.
_CANCELLED_LOG_MARKER = memory.CANCELLED_MARKER_PREFIX + " 재생 중단 — 이후 내용은 전달되지 않았어요"


class _SegmentEmitter:
    """한 턴(turn_id)의 문장 방출기 — 일반 채팅과 자비스 스트리밍이 공유한다 (게이트 스펙 §3-2).

    감정 정책(§5): 첫 방출 문장에서 analyze_emotion 1회 → 턴 전체의 TTS 참조·세그먼트 표기 고정.
    취소·전송 실패 시 False를 돌려주고(전송 실패는 cancel_ev도 세운다) 이후 emit은 no-op이 된다.
    """

    def __init__(self, websocket: WebSocket, turn_id: str, cancel_ev, req_id: str = ""):
        self._websocket = websocket
        self.turn_id = turn_id
        self.req_id = req_id     # 클라 대기 회계용 에코 (스펙 2026-09-02 §3)
        self._cancel_ev = cancel_ev
        self.emo = None          # 첫 방출 문장 감정 (None = 아직 없음)
        self.seq = 0
        self.emitted = []        # 실제로 나간 문장들 (로그·취소 범위)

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
                "seq": self.seq,
                "text": sent_text, "emotion": self.emo,
                "audio_filename": audio_filename, "audio_url": audio_url,
                "tts_enabled": server_config.TTS.TTS_MODE != 0,
            })
        except Exception:
            self._cancel_ev.set()     # 소켓이 죽었다 — 남은 파이프라인 중단
            return False
        self.emitted.append(sent_text)
        self.seq += 1
        return True


async def _handle_chat_streaming(websocket: WebSocket, data: dict, text: str, conn_key: str,
                                 use_think: bool, is_emotion: bool, valid_paths: list,
                                 recent_logs, memory_block: str, turn=None, req_id: str = "",
                                 activity_block: str = ""):
    """채팅 스트리밍 종착점(스펙 2026-08-31 §3-1) — LLM 델타를 문장으로 잘라
    문장별 TTS→chat_segment, 종료 시 전문 재분석 감정과 함께 chat_end→로그·기억 추출.

    감정 정책(§5): 목소리 톤(TTS 참조)은 첫 문장 감정으로 턴 전체 고정,
    chat_end.emotion은 전문 재분석 결과(클라가 표정만 갱신), DB 로그도 최종 감정.
    취소(§3-2): stream_sessions 이벤트 — LLM 중단·잔여 큐 폐기·방출분까지만 로그.
    """
    turn_id, cancel_ev = turn if turn is not None else stream_sessions.begin(conn_key)
    q: queue.Queue = queue.Queue()

    def producer():
        splitter = SentenceSplitter()
        raw_parts = []
        err = None
        gen = llm_handler.generate_chat_response_stream(
            user_input=text, recent_conversation=recent_logs,
            emotion="Neutral" if is_emotion else "", image_paths=valid_paths,
            use_think=use_think, memory_block=memory_block, cancel=cancel_ev,
            activity_block=activity_block)
        try:
            for piece in gen:
                raw_parts.append(piece)
                for s in splitter.feed(piece):
                    q.put(("sent", s))
                if cancel_ev.is_set():
                    break
            tail = splitter.flush()
            if tail:
                q.put(("sent", tail))
        except Exception as e:
            err = e
        finally:
            try:
                gen.close()     # model_lock 해제 보장 (제너레이터 미소진 케이스)
            except Exception as close_err:
                logger.warning(f"⚠️ [STREAM] 제너레이터 close 실패: {close_err}")
            # done 센티널은 어떤 경우에도 반드시 들어가야 한다 — 소비자 영구 블록 방지
            q.put(("done", (err, "".join(raw_parts))))

    threading.Thread(target=producer, daemon=True).start()

    emitter = _SegmentEmitter(websocket, turn_id, cancel_ev, req_id)
    stream_err = None
    raw_text = ""

    try:
        while True:
            kind, val = await asyncio.to_thread(q.get)
            if kind == "done":
                stream_err, raw_text = val
                break
            if cancel_ev.is_set():
                continue    # 취소됨 — done 센티널까지 큐만 비운다
            await emitter.emit(val)
    except BaseException:
        # 오류·태스크 취소로 나가는 길 — 프로듀서와 LLM 스트림도 같이 세운다.
        # (안 세우면 producer가 model_lock을 쥔 채 생성을 끝까지 태우고,
        #  레지스트리 엔트리는 아래 end()가 지워버려 어떤 cancel도 못 닿는 고아가 된다)
        cancel_ev.set()
        raise
    finally:
        # 예외로 빠져나가도 레지스트리에 낡은 턴이 남지 않게 한다
        # (cancel로 이미 pop된 경우와 그 사이 begin된 새 턴은 end가 건드리지 않는다).
        stream_sessions.end(conn_key, turn_id)

    was_cancelled = cancel_ev.is_set()

    if was_cancelled or stream_err is not None:
        full_text = " ".join(emitter.emitted)       # 클라가 실제로 받은 데까지만 (스펙 §7)
    else:
        full_text = llm_handler._strip_reasoning_tags(raw_text or "") or " ".join(emitter.emitted)
    _log_llm_reply(full_text, cancelled=was_cancelled)

    if stream_err is not None and not emitter.emitted:
        raise stream_err                     # 한 문장도 못 나감 — 기존 경로처럼 ws_error

    final_emo = emitter.emo or "neutral"
    if full_text:
        try:
            final_emo = await asyncio.to_thread(analyze_emotion, full_text)
        except Exception as e:
            logger.warning(f"⚠️ [STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")

    try:
        await websocket.send_json({
            "op": "chat_end", "turn_id": turn_id, "llm_response": full_text,
            "emotion": final_emo, "segments": emitter.seq,
            "error": "cancelled" if was_cancelled else
                     ("" if stream_err is None else str(stream_err)),
            "req_id": req_id,
        })
    except Exception:
        pass

    if full_text:
        # 중단된 턴은 표식 줄을 붙여 로그 창에서 "왜 짧게 끝났는지"가 보이게 한다
        # (2026-09-01 제보: 부분 로그가 잘림 버그로 보임). 프롬프트 히스토리에서는
        # memory.strip_tool_summary가 걷어낸다 — [도구] 줄과 동일 취급.
        logged_text = f"{full_text}\n{_CANCELLED_LOG_MARKER}" if was_cancelled else full_text
        await record_log(text, logged_text, final_emo, user_time=data.get("user_time"))
        _start_memory_worker()


# ──────────────────────────────────────────────────────────────────────────────
# 자비스 모드 — 도구 왕복 루프 (스펙 §3 프로토콜, §6.1 루프, §6.3 오류)
# ──────────────────────────────────────────────────────────────────────────────

# 실행 예산(max_calls)을 넘겨 클라 왕복 없이 되돌리는 호출의 오류 코드.
_BUDGET_ERROR = "call_budget_exceeded"

# 도구는 돌았는데 모델이 마무리 문장을 비워 보냈을 때 대신 말할 문장.
_EMPTY_FINAL_FALLBACK = "요청하신 작업을 처리했어요."

# 일반 채팅(web_only)판 — 한 일이 '검색'뿐이라 "작업을 처리했어요"는 어색하다.
_EMPTY_FINAL_FALLBACK_WEB = "찾아본 내용을 정리하지 못했어요. 다시 한번 물어봐 주세요."

# web_only 턴에서 프롬프트에 없는 클라 실행 도구를 모델이 지어냈을 때 되돌리는 오류 코드 —
# tool_request를 내보내지 않으므로 환각 호출이 말풍선(한마디)이나 클라 실행으로 새지 않는다.
_TOOL_NOT_AVAILABLE = "tool_not_available"

# 클라이언트가 보낸 대기 시간의 허용 범위(초) — 0에 가까운 값은 도구가 시작도 못 하고,
# 너무 큰 값은 연결을 무한정 붙잡는다.
_TOOL_TIMEOUT_RANGE = (1.0, 300.0)
_CONFIRM_WAIT_RANGE = (0.0, 300.0)

# 클라 UI/왕복 지연 — 클라가 자기 예산을 다 쓰고 보낸 결과가 버려지지 않게, 서버는
# 클라보다 이 만큼 더 기다린 뒤에 타임아웃 처리한다.
_ROUNDTRIP_SLACK_SEC = 3.0

# 도구 대기 중 클라 스트리밍 타이머(SegmentWaitTimeoutSec 30s)가 조기 발화하지 않도록
# 재송신하는 tool_running 하트비트 주기 — 클라는 수신 시각으로 대기 기준을 미룬다(게이트 §4).
_TOOL_RUNNING_HEARTBEAT_SEC = 10.0

# 서버 실행 도구(web_search·read_webpage)가 도는 동안 cancel_ev를 살피는 폴링 주기 — 선점·취소 시
# 워커 스레드는 그대로 두고(HTTP 자체 타임아웃으로 소멸) 턴만 즉시 돌아온다(스펙 2026-09-02 S5).
_SERVER_TOOL_POLL_SEC = 0.25

# 일반 채팅(자비스 OFF) 도구 루프의 실행 예산 — 검색 → 페이지 읽기 → 추가 검색이면 충분(스펙 §2-1).
_WEB_CHAT_MAX_CALLS = 3


def _capture_followup(count: int) -> str:
    """capture_screen 결과 이미지를 다음 턴에 붙일 때 모델에게 주는 안내 문구."""
    return (f"(자동 첨부) 방금 capture_screen으로 캡처한 화면 이미지 {count}장입니다. "
            "이 이미지를 보고 이어서 답하세요.")


def _clamp_int(value, low: int, high: int, default: int) -> int:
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


# 예약형 도구 — 결과가 '앞으로 일어날 약속'이라 모델이 완료로 각색하기 쉽다.
# 실측(2026-08-26): set_timer가 "10초 뒤에 알려드릴게요"를 돌려줬는데 만료 5초 전에
# "[알람] 띠링! 10초 끝났어요!"라고 응답했다. 시스템 프롬프트 지시(JARVIS_SYSTEM_ADDENDUM)만으로도
# 깨끗한 히스토리에서는 잡히지만, 한 번 지어내면 그 응답이 로그→히스토리로 돌아 재발을 부른다.
# 그래서 생성 지점 바로 옆인 도구 결과에도 못을 박는다.
_SCHEDULED_TOOLS = frozenset({"set_timer", "set_alarm", "add_reminder"})
_PENDING_NOTE = "예약만 됐다. 아직 실행되지 않았으니 완료·알림을 지어내지 말 것. 결과는 때가 되면 따로 온다."


def _is_scheduled(name: str, args: dict) -> bool:
    """결과가 '앞으로 일어날 약속'인 호출인가.

    power는 이름만으로는 알 수 없다 — delay_sec>0이면 예약 종료(shutdown /t)라 아직 아무 일도
    일어나지 않았고, 0이면 잠금·절전처럼 그 자리에서 끝난다. 전수조사 2026-08-26.
    """
    if name in _SCHEDULED_TOOLS:
        return True
    if name == "power":
        try:
            return int((args or {}).get("delay_sec") or 0) > 0
        except (TypeError, ValueError):
            return False
    return False


def _tool_result_payload(result: dict, name: str = "", args: dict = None) -> dict:
    """클라이언트 tool_result를 모델에게 돌려줄 최소 페이로드로 축약(출력은 길이 상한).

    예약형 호출이 성공하면 pending 표시를 덧붙인다 — 완료로 읽히지 않게.
    """
    payload = {"ok": bool(result.get("ok"))}
    output = result.get("output")
    if output is not None:
        payload["output"] = str(output)[:jarvis_tools.MAX_OUTPUT_CHARS]
    error = result.get("error")
    if error:
        payload["error"] = str(error)
    if payload["ok"] and _is_scheduled(name, args):
        payload["pending"] = True
        payload["note"] = _PENDING_NOTE
    return payload


def _captured_image_path(result: dict) -> str:
    """capture_screen 결과의 image_id를 임시 폴더 안의 경로로 바꾼다.
    파일명만 신뢰한다 — 클라이언트가 보낸 경로 조각으로 임시 폴더를 벗어나지 못하게 하고,
    빈 이름이 디렉터리 자체를 가리키는 것도 막는다."""
    name = os.path.basename(str(result.get("output") or "").strip())
    if not name:
        return ""
    path = os.path.join(TEMP_IMAGE_PATH, name)
    return path if os.path.isfile(path) else ""


# 꺼진 카테고리의 도구는 애초에 프롬프트에 없지만(build_tools), 서버 실행 도구는
# 클라 왕복 없이 바로 돌기 때문에 실행 직전에 한 번 더 방어적으로 본다.
_CATEGORY_DISABLED = "category_disabled"


def _execute_server_tool(name: str, args: dict, turn_cache: dict) -> tuple:
    """서버가 직접 실행하는 도구(web_search·read_webpage)의 동기 본체 — 워커 스레드에서 돈다."""
    if name == "web_search":
        return web_tools.search(str(args.get("query") or ""),
                                args.get("max_results", web_tools.DEFAULT_MAX_RESULTS),
                                cache=turn_cache)
    if name == "read_webpage":
        return web_tools.read_page(str(args.get("url") or ""))
    return False, f"unknown_tool: {name}"


async def _run_server_tool(websocket: WebSocket, call, jarvis: dict, tool_timeout: float,
                           turn_cache: dict, cancel_ev=None) -> dict:
    """서버 실행 도구 1건. 클라이언트로 tool_request를 보내지 않는다(확인 팝업도 없다 —
    둘 다 읽기 전용이라 위험 그룹이 없다). 결과 모양은 클라 tool_result와 같다.
    cancel_ev가 세트되면(선점·취소) 폴링 주기 안에 cancelled로 돌아온다 — 워커 스레드는
    자체 HTTP 타임아웃으로 소멸하고 결과는 버린다(스펙 2026-09-02 S5)."""
    if not jarvis_tools.category_allowed(call.name, jarvis):
        return {"ok": False, "error": _CATEGORY_DISABLED}

    # 실행 중 표시는 클라 도구와 똑같이 흘려준다(사용자에겐 같은 '도구 실행 중').
    await websocket.send_json({"op": "status", "stage": "tool_running"})
    task = asyncio.ensure_future(
        asyncio.to_thread(_execute_server_tool, call.name, call.args, turn_cache))
    # 결과를 버리고 떠날 때 "exception was never retrieved" 경고가 남지 않게 미리 회수한다
    task.add_done_callback(lambda t: (not t.cancelled()) and t.exception())
    loop = asyncio.get_running_loop()
    deadline = loop.time() + tool_timeout
    try:
        while True:
            done, _ = await asyncio.wait({task}, timeout=_SERVER_TOOL_POLL_SEC)
            if done:
                ok, output = task.result()
                return {"ok": True, "output": output} if ok else {"ok": False, "error": output}
            if cancel_ev is not None and cancel_ev.is_set():
                return {"ok": False, "error": "cancelled"}
            if loop.time() >= deadline:
                return {"ok": False, "error": "timeout"}
    except Exception as e:
        logger.warning(f"⚠️ [JARVIS] 서버 실행 도구 실패 ({call.name}): {e}")
        return {"ok": False, "error": "fetch_failed"}


async def _request_tool_result(websocket: WebSocket, conn_key: str, call, risk: str, say,
                               tool_timeout: float, confirm_wait: float) -> dict:
    """tool_request 1건을 보내고 클라이언트의 tool_result를 기다린다(항상 dict를 돌려준다)."""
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

    # confirm 등급은 사용자가 확인 팝업을 볼 시간만큼 마감을 늘려주고,
    # 여기에 클라 UI/왕복 지연 여유(_ROUNDTRIP_SLACK_SEC)를 더한다.
    timeout = tool_timeout + (confirm_wait if risk == "confirm" else 0) + _ROUNDTRIP_SLACK_SEC

    async def _heartbeat():
        # 클라가 확인 팝업·긴 도구 실행 중에도 스트리밍 대기 타이머를 유지하게 한다.
        # 레거시 클라는 같은 "…작업 중" 표시를 갱신할 뿐이라 무해하다.
        try:
            while True:
                await asyncio.sleep(_TOOL_RUNNING_HEARTBEAT_SEC)
                await websocket.send_json({"op": "status", "stage": "tool_running"})
        except Exception:
            pass    # 소켓 사망·태스크 취소 — 대기 본선이 알아서 정리된다

    hb = asyncio.create_task(_heartbeat())
    try:
        result = await tool_waiter.wait(conn_key, wire_id, timeout)
    except asyncio.TimeoutError:
        result = {"ok": False, "error": "timeout"}
    finally:
        hb.cancel()
    return result if isinstance(result, dict) else {"ok": False, "error": "invalid tool_result"}


async def _dispatch_tool_batch(websocket: WebSocket, conn_key: str, calls: list, jarvis: dict,
                               say, tool_timeout: float, confirm_wait: float, budget: int,
                               executed: list, extra_image_paths: list,
                               turn_cache: dict, cancel_ev=None, say_emit=None,
                               server_only: bool = False) -> list:
    """툴콜 배치 하나를 처리해 모델에게 되먹일 메시지를 순서대로 만든다.

    - tool 메시지는 assistant(tool_calls) 바로 뒤에 **연속으로** 와야 하므로(채팅 템플릿 제약)
      capture_screen 안내용 user 메시지는 모아 두었다가 맨 뒤에 한 번만 붙인다.
    - 남은 실행 예산(budget)을 넘는 호출은 클라 왕복 없이 call_budget_exceeded로 되돌린다 —
      tool_call_id마다 tool 메시지 1건이라는 규칙을 깨지 않기 위해서다.
    - executed/extra_image_paths는 호출자의 리스트에 그대로 덧붙인다(로그 요약·이미지 첨부용).
    - SERVER_TOOLS(web_search·read_webpage)는 클라 왕복 없이 서버가 직접 실행한다 —
      turn_cache로 같은 턴의 재검색 중복을 막는다.
    - say(실행 전 한마디)가 비어 있으면 첫 클라 요청에 한해 jarvis_tools.default_say로
      채운다 — 모델이 준 한마디가 있으면 그대로 쓴다.
    - say_emit(async callable, 스트리밍 전용): 서버 실행 도구 앞의 한마디를 문장 세그먼트로 내보낸다.
      say가 None(모델 평문 없음)일 때만 TOOL_SAY 문구를 방출하고, 방출이 False(취소)면 도구를 실행하지
      않고 cancelled로 단락한다. say==""(이미 음성으로 나감)이면 아무것도 보태지 않는다(스펙 §3-1).
    - server_only(web_only 턴): 프롬프트에 없는 클라 실행 도구를 모델이 지어내면 왕복 없이
      tool_not_available로 되돌린다 — 한마디도 tool_request도 나가지 않는다.
    - cancel_ev(자비스 스트리밍 전용, 레거시는 안 넘김)가 세팅돼 있으면 남은 호출을
      클라 왕복 없이 cancelled로 단락한다 — tool_call_id 1:1 규칙은 유지한다.
    """
    tool_msgs = []
    captured = 0
    say_pending = True          # 실행 전 한마디는 이번 배치의 **첫 클라 요청**에만 붙인다

    for index, call in enumerate(calls):
        if cancel_ev is not None and cancel_ev.is_set():
            # 취소/선점 후 잔여 호출 — 클라 왕복 없이 단락 (tool_call_id 1:1 규칙은 유지)
            executed.append((call.name, call.args, False, "cancelled"))
            tool_msgs.append(_tool_message(call.id, {"ok": False, "error": "cancelled"}))
            continue

        if server_only and call.name not in jarvis_tools.SERVER_TOOLS:
            err = _TOOL_NOT_AVAILABLE       # web_only 턴이 지어낸 클라 도구 — 왕복 자체를 막는다
        elif index >= budget:
            err = _BUDGET_ERROR
        else:
            err = call.error or jarvis_tools.validate_args(call.name, call.args)
        if err:
            # 예산 초과·없는 도구·모르는 도구·잘못된 인자는 클라 왕복 없이 바로 모델에게 되돌린다.
            executed.append((call.name, call.args, False, err))
            tool_msgs.append(_tool_message(call.id, {"ok": False, "error": err}))
            continue

        if call.name in jarvis_tools.SERVER_TOOLS:
            # 서버 실행 — tool_request가 없으니 한마디는 세그먼트로 직접 내보낸다(스트리밍만).
            # 실제로 방출한 경우에만 say를 소비한다 — 레거시(say_emit=None)는 현행 유지라
            # 모델이 준 한마디가 뒤따르는 클라 도구로 그대로 넘어간다(스펙 §3-1).
            if say_pending and say is None and say_emit is not None:
                say_pending = False
                if not await say_emit(jarvis_tools.default_say(call.name, call.id)):
                    # 취소·소켓 사망 — 실행하지 않고 단락(tool_call_id 1:1 규칙은 유지)
                    executed.append((call.name, call.args, False, "cancelled"))
                    tool_msgs.append(_tool_message(call.id, {"ok": False, "error": "cancelled"}))
                    continue
            result = await _run_server_tool(websocket, call, jarvis, tool_timeout, turn_cache,
                                            cancel_ev=cancel_ev)
        else:
            risk = jarvis_tools.risk_for(call.name, call.args, jarvis)
            # 모델이 tool_calls와 함께 평문을 안 낸 경우(재학습 Qwen LoRA 실측 0/26,
            # 스펙 부록 D)만 카테고리별 기본 문구로 채운다 — 모델이 준 한마디는 덮지 않는다.
            # say가 명시적 빈 문자열("")이면 자비스 스트리밍에서 한마디가 이미 음성으로
            # 나갔다는 뜻 — default_say로 채우지 않고 그대로 비워 보낸다(게이트 스펙 §2).
            # None(레거시 무-콘텐츠)일 때만 default_say로 채운다.
            req_say = (say if say is not None else jarvis_tools.default_say(call.name, call.id)) \
                if say_pending else None
            result = await _request_tool_result(websocket, conn_key, call, risk, req_say,
                                                tool_timeout, confirm_wait)
            say_pending = False   # 실행 전 한마디("메모장 켤게요")는 이번 배치의 첫 요청에만

        ok = bool(result.get("ok"))
        error = result.get("error")
        arg_s = jarvis_tools.format_args(call.args)
        logger.info(f"[JARVIS] {call.name}({arg_s}) → ok={ok} err={error}")
        executed.append((call.name, call.args, ok, error))

        if call.name == "capture_screen" and ok:
            # 결과는 텍스트가 아니라 이미지다 — 파일을 다음 턴 입력으로 붙인다.
            path = _captured_image_path(result)
            if path:
                extra_image_paths.append(path)
                captured += 1
                tool_msgs.append(_tool_message(call.id, {"ok": True,
                                                         "output": "captured; image attached below"}))
            else:
                tool_msgs.append(_tool_message(call.id, {"ok": False,
                                                         "error": "captured image not found"}))
            continue

        tool_msgs.append(_tool_message(call.id, _tool_result_payload(result, call.name, call.args)))

    if captured:
        tool_msgs.append({"role": "user", "content": _capture_followup(captured)})
    return tool_msgs


async def _prepare_tool_context(websocket: WebSocket, text: str,
                                is_emotion: bool, img_ids: list, jarvis: dict, *,
                                web_only: bool = False, activity_block: str = ""):
    """도구 루프 공통 준비 — 레거시 루프와 스트리밍 루프, 자비스 턴과 일반 채팅 턴이 공유한다.

    web_only=True(자비스 OFF 일반 채팅): 도구는 web_search·read_webpage 2개 고정, 예산 3회,
    확인 등급 없음, 페르소나 LoRA 유지(use_lora=True), 프롬프트는 [웹 검색] 지시문만(스펙 2026-09-02 §2-1).
    """
    if web_only:
        max_calls = _WEB_CHAT_MAX_CALLS
        tool_timeout = 30.0
        confirm_wait = 0.0
        use_lora = True                     # 일반 채팅은 항상 페르소나 LoRA ON
        tools = jarvis_tools.build_web_tools()
        builder = llm_prompts.build_web_chat_messages
    else:
        max_calls = _clamp_int(jarvis.get("max_calls", 4), 1, 8, 4)
        tool_timeout = _as_float(jarvis.get("tool_timeout", 30), 30.0, *_TOOL_TIMEOUT_RANGE)
        confirm_wait = _as_float(jarvis.get("confirm_wait", 30), 30.0, *_CONFIRM_WAIT_RANGE)
        # 도구 턴에 페르소나 LoRA를 쓸지 — 기본 꺼짐(LoRA 8.0에서는 도구를 아예 호출하지 않는다, 부록 A).
        use_lora = bool(jarvis.get("use_lora", False))
        tools = jarvis_tools.build_tools(jarvis)
        builder = llm_prompts.build_jarvis_chat_messages
    tools_tokens = jarvis_tools.estimate_tools_tokens(tools, llm_handler.GLOBAL_TOKENIZER)

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    try:
        # DB 트리밍 예산은 모드와 무관하게 CONTEXT 기준. tools 정의가 먹는 몫은 뷰 예약으로만 넘겨
        # 프롬프트 뷰에서 더 잘라낸다 — 자비스 턴이 DB 경계를 옮기던 부수 효과 제거(스펙 2026-09-07 §2-8).
        recent_logs, memory_block = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_handler.GLOBAL_TOKENIZER, _context_tokens(),
            view_reserve_tokens=tools_tokens,
        )
    finally:
        db.close()

    valid_paths = _existing_image_paths(img_ids)
    # 이번 턴에서만 사는 검색 캐시(정규화 검색어 → docs). 같은 턴에서 같은 검색어를 두 번
    # 부르면 네트워크는 한 번만 탄다(전역 캐시가 아니라 턴 단위 — 최신성 유지).
    turn_cache = {}

    await websocket.send_json({"op": "status", "stage": "processing"})
    # 프롬프트 조립은 동기 함수 — 이벤트 루프 스레드를 비워 두기 위해(이 연결의 하트비트·
    # 다른 연결의 tool_result 라우팅) 별도 스레드로 넘긴다.
    messages = await asyncio.to_thread(
        functools.partial(
            builder,
            has_image=bool(valid_paths), memory_block=memory_block,
            activity_block=activity_block,
        ),
        text, recent_logs, "Neutral" if is_emotion else "",
    )

    return SimpleNamespace(max_calls=max_calls, tool_timeout=tool_timeout,
                           confirm_wait=confirm_wait, use_lora=use_lora,
                           tools=tools, tools_tokens=tools_tokens,
                           valid_paths=valid_paths, messages=messages,
                           history_pairs=len(recent_logs) // 2,   # 컨텍스트 가드가 떨굴 수 있는 쌍 수
                           turn_cache=turn_cache, web_only=web_only)


async def _guard_context(ctx, use_tools, use_think, image_paths):
    """도구 루프의 매 LLM 호출 직전 — 실측으로 프롬프트를 슬롯 컨텍스트에 맞춘다(스펙 2026-09-07 §2-5).
    ctx.messages·ctx.history_pairs를 갱신하고 측정 토큰(또는 None)을 돌려준다. 첫 호출뿐 아니라 도구
    결과로 자란 뒤의 호출도 같은 코드로 잡는다. 측정(HTTP 2회)은 별도 스레드에서."""
    ctx.messages, ctx.history_pairs, measured = await asyncio.to_thread(
        functools.partial(
            context_guard.fit_messages_to_context, ctx.messages, ctx.history_pairs,
            tools=use_tools or None, use_think=use_think, context_tokens=_context_tokens(),
            n_images=len(image_paths or []), tokenizer=llm_handler.GLOBAL_TOKENIZER))
    return measured


async def _run_jarvis_chat(websocket: WebSocket, data: dict, conn_key: str, text: str,
                           is_emotion: bool, img_ids: list,
                           use_think: bool, jarvis: dict, *, web_only: bool = False,
                           activity_block: str = ""):
    """도구 루프 1회(비스트리밍) — 자비스 턴과 일반 채팅(web_only) 턴이 공유한다.
    tools를 붙여 LLM을 돌리고, 툴콜이 나오면 클라이언트와 왕복한 뒤 결과를 되먹여 다시 돌린다.
    툴콜이 없거나 실행 상한을 넘기면 마무리 응답으로 끝난다."""
    label = "WebChat" if web_only else "Jarvis"
    if not conn_key and not web_only:
        # web_only는 클라 실행 도구를 아예 쓰지 않으므로 연결 키가 없어도 무해하다.
        logger.warning("⚠️ [JARVIS] 연결 키가 비어 있습니다 — tool_result를 받을 수 없어 "
                       "모든 도구 호출이 타임아웃으로 끝납니다.")

    try:
        ctx = await _prepare_tool_context(websocket, text, is_emotion, img_ids, jarvis,
                                          web_only=web_only, activity_block=activity_block)
    except BaseException:
        cleanup_temp_images(_existing_image_paths(img_ids))   # 준비 단계 예외 — 임시 이미지 누수 방지
        raise
    max_calls, tool_timeout, confirm_wait, use_lora = (
        ctx.max_calls, ctx.tool_timeout, ctx.confirm_wait, ctx.use_lora)
    tools, tools_tokens, valid_paths, turn_cache = (
        ctx.tools, ctx.tools_tokens, ctx.valid_paths, ctx.turn_cache)

    extra_image_paths = []          # capture_screen 결과 — 다음 턴에만 붙이고 바로 지운다
    executed = []                   # [(name, args, ok, error)] — 대화 로그 한 줄 요약용

    try:
        final_text = ""
        calls_used = 0              # 지금까지 처리한 **도구 호출 수**(LLM 왕복 횟수가 아니다)
        while True:
            # 실행 예산을 다 쓰면 tools 없이 한 번 더 불러 마무리 문장만 받는다.
            use_tools = tools if calls_used < max_calls else []
            # web_only는 매 호출에 입력 이미지를 유지한다 — "이 사진 속 제품 지금 얼마야?"처럼
            # 검색 뒤 마무리 답변도 이미지를 봐야 한다. 자비스는 현행(첫 호출만) 유지.
            keep_images = calls_used == 0 or ctx.web_only
            image_paths = (valid_paths if keep_images else []) + extra_image_paths
            measured = await _guard_context(ctx, use_tools, use_think, image_paths)
            msg = await asyncio.to_thread(
                llm_handler.run_jarvis_turn, ctx.messages, use_tools, use_think,
                image_paths or None, tools_tokens if use_tools else 0, use_lora,
                measured
            )
            cleanup_temp_images(extra_image_paths)
            extra_image_paths = []

            calls = jarvis_tools.parse_tool_calls(msg) if use_tools else []
            if not calls:
                final_text = (msg.get("content") or "").strip()
                break

            ctx.messages.append(_assistant_tool_calls_message(msg, calls))
            ctx.messages.extend(await _dispatch_tool_batch(
                websocket, conn_key, calls, jarvis,
                (msg.get("content") or "").strip()[:60] or None,
                tool_timeout, confirm_wait, max_calls - calls_used,
                executed, extra_image_paths, turn_cache, server_only=ctx.web_only))
            calls_used += len(calls)

        if not final_text and executed:
            # 도구는 돌았는데 마무리 문장이 비었다 — 침묵 대신 최소한의 보고를 한다.
            final_text = _EMPTY_FINAL_FALLBACK_WEB if ctx.web_only else _EMPTY_FINAL_FALLBACK

        _log_llm_reply(final_text)
        # 실제로 무엇을 했는지 한 줄로 붙여 로그에 남긴다 — 다음 턴 컨텍스트에서도 보인다.
        await _finalize_chat(websocket, data, text, final_text,
                             extra_log_line=jarvis_tools.summarize_calls(executed))

    except ToolTurnPreempted:
        # 같은 연결에서 새 chat이 들어와 이 턴은 버려진다 — 응답도 로그도 남기지 않는다.
        # 단, 클라이언트의 채팅 대기 회계(chat 1건 = 종결 프레임 1건)를 위해
        # 종결 프레임 1건은 보낸다 — 디스패처가 직렬이라 새 chat의 첫 프레임보다 먼저 도착한다.
        logger.info(f"[JARVIS] 진행 중이던 자비스 턴이 새 chat으로 선점됨 (conn={conn_key})")
        await send_chat_superseded(websocket)     # 레거시 경로 — req_id 없음(구 계약 그대로)
    except Exception as e:
        logger.warning(f"⚠️ {label} Chat Failed: {e}")
        await ws_error(websocket, str(e))
    finally:
        cleanup_temp_images(valid_paths)
        cleanup_temp_images(extra_image_paths)


async def _consume_jarvis_stream(messages, tools, use_think, image_paths, tools_tokens,
                                 use_lora, cancel_ev, emitter, measured_prompt_tokens=None):
    """자비스 LLM 1호출을 스트리밍 소비 — 문장은 emitter로 방출, (message, error)를 돌려준다.
    producer/센티널/락 해제 규율은 _handle_chat_streaming과 동일 패턴."""
    q: queue.Queue = queue.Queue()

    def producer():
        splitter = SentenceSplitter()
        holder = {"msg": None}
        err = None
        gen = llm_handler.stream_jarvis_turn(messages, tools, use_think, image_paths,
                                             tools_tokens, use_lora, cancel=cancel_ev,
                                             measured_prompt_tokens=measured_prompt_tokens)
        try:
            for kind, val in gen:
                if kind == "content":
                    for s in splitter.feed(val):
                        q.put(("sent", s))
                elif kind == "message":
                    tail = splitter.flush()
                    if tail:
                        q.put(("sent", tail))
                    holder["msg"] = val
                if cancel_ev.is_set():
                    break
        except Exception as e:
            err = e
        finally:
            try:
                gen.close()
            except Exception as close_err:
                logger.warning(f"⚠️ [JARVIS-STREAM] 제너레이터 close 실패: {close_err}")
            q.put(("done", (err, holder["msg"])))

    threading.Thread(target=producer, daemon=True).start()
    while True:
        kind, val = await asyncio.to_thread(q.get)
        if kind == "done":
            err, msg = val
            return msg, err
        if cancel_ev.is_set():
            continue
        await emitter.emit(val)


async def _run_jarvis_chat_streaming(websocket: WebSocket, data: dict, conn_key: str,
                                     text: str, is_emotion: bool, img_ids: list,
                                     use_think: bool, jarvis: dict, *, web_only: bool = False,
                                     turn=None, req_id: str = "", activity_block: str = ""):
    """도구 루프 스트리밍판 (게이트 스펙 §3-3) — 자비스 턴과 일반 채팅(web_only) 턴이 공유한다.
    content는 즉시 문장 방출, 도구 호출은 수집해 기존 왕복 로직 재사용. 도구 전후 문장이
    하나의 turn_id에 이어 붙는다."""
    if not conn_key and not web_only:
        # web_only는 클라 실행 도구를 아예 쓰지 않으므로 연결 키가 없어도 무해하다.
        logger.warning("⚠️ [JARVIS] 연결 키가 비어 있습니다 — tool_result를 받을 수 없어 "
                       "모든 도구 호출이 타임아웃으로 끝납니다.")

    try:
        ctx = await _prepare_tool_context(websocket, text, is_emotion, img_ids, jarvis,
                                          web_only=web_only, activity_block=activity_block)
    except BaseException:
        cleanup_temp_images(_existing_image_paths(img_ids))   # 준비 단계 예외 — 임시 이미지 누수 방지
        raise
    turn_id, cancel_ev = turn if turn is not None else stream_sessions.begin(conn_key)
    if cancel_ev.is_set():
        # 준비 단계(DB·RAG) 중 선점·취소됨 — LLM·도구를 태우지 않고 무방출 종결 (스펙 §4-2)
        cleanup_temp_images(ctx.valid_paths)
        stream_sessions.end(conn_key, turn_id)
        await send_chat_superseded(websocket, req_id)
        return
    emitter = _SegmentEmitter(websocket, turn_id, cancel_ev, req_id)
    extra_image_paths = []
    executed = []
    stream_err = None
    preempted = False
    final_emitted = False       # 루프를 끝낸 '마지막' LLM 호출이 문장을 하나라도 냈는가

    try:
        try:
            calls_used = 0
            while True:
                use_tools = ctx.tools if calls_used < ctx.max_calls else []
                # web_only는 매 호출에 입력 이미지를 유지한다(검색 뒤 마무리 답변도 사진을 본다).
                keep_images = calls_used == 0 or ctx.web_only
                image_paths = (ctx.valid_paths if keep_images else []) + extra_image_paths
                seq_before = emitter.seq
                measured = await _guard_context(ctx, use_tools, use_think, image_paths)
                msg, turn_err = await _consume_jarvis_stream(
                    ctx.messages, use_tools, use_think, image_paths or None,
                    ctx.tools_tokens if use_tools else 0, ctx.use_lora, cancel_ev, emitter,
                    measured)
                cleanup_temp_images(extra_image_paths)
                extra_image_paths = []
                if cancel_ev.is_set():
                    break
                if turn_err is not None:
                    stream_err = turn_err
                    break
                calls = jarvis_tools.parse_tool_calls(msg) if use_tools else []
                if not calls:
                    # 도구 없이 끝난 호출 = 마무리 호출(예산 소진으로 tools를 뺀 호출도 포함).
                    # 서버가 대신 낸 TOOL_SAY는 세지 않는다 — 이 호출이 낸 세그먼트만 본다.
                    final_emitted = emitter.seq > seq_before
                    break
                # 한마디가 이미 음성으로 나간 배치는 say를 명시적으로 비운다(빈 문자열 —
                # None과 구분해 _dispatch_tool_batch의 default_say 보충을 막는다. 게이트 스펙 §2).
                say = "" if emitter.seq > seq_before else ((msg.get("content") or "").strip()[:60] or None)
                ctx.messages.append(_assistant_tool_calls_message(msg, calls))
                ctx.messages.extend(await _dispatch_tool_batch(
                    websocket, conn_key, calls, jarvis, say,
                    ctx.tool_timeout, ctx.confirm_wait, ctx.max_calls - calls_used,
                    executed, extra_image_paths, ctx.turn_cache, cancel_ev=cancel_ev,
                    say_emit=emitter.emit, server_only=ctx.web_only))
                calls_used += len(calls)
                if cancel_ev.is_set():
                    break       # 도구 배치 중 취소/선점 — 다음 LLM 호출(model_lock)을 태우지 않는다
        except ToolTurnPreempted:
            logger.info(f"[JARVIS] 진행 중이던 자비스 스트리밍 턴이 새 chat으로 선점됨 (conn={conn_key})")
            preempted = True
            cancel_ev.set()
        except BaseException:
            cancel_ev.set()     # 오류·태스크 취소 — 프로듀서와 LLM 스트림도 같이 세운다
            raise
    finally:
        stream_sessions.end(conn_key, turn_id)
        cleanup_temp_images(ctx.valid_paths)
        cleanup_temp_images(extra_image_paths)

    was_cancelled = cancel_ev.is_set()

    if not was_cancelled and stream_err is None and not final_emitted and executed:
        # 도구는 돌았는데 마지막 LLM 호출이 아무 문장도 내지 않았다 — 서버 한마디만 들려주고
        # 침묵하는 대신 최소한의 보고를 덧붙인다 (기존 폴백, 최종 리뷰 I-1)
        await emitter.emit(_EMPTY_FINAL_FALLBACK_WEB if ctx.web_only else _EMPTY_FINAL_FALLBACK)

    if not emitter.emitted:
        if stream_err is not None:
            raise stream_err                 # 무방출 오류 — 기존 경로처럼 ws_error (호출자 except)
        # 무방출 종결(선점 포함) — 기존 superseded 계약 (클라 대기 회계 1건)
        await send_chat_superseded(websocket, req_id,
                                   error="superseded" if preempted else ("cancelled" if was_cancelled else ""))
        return

    full_text = " ".join(emitter.emitted)
    _log_llm_reply(full_text, cancelled=was_cancelled)
    final_emo = emitter.emo or "neutral"
    try:
        final_emo = await asyncio.to_thread(analyze_emotion, full_text)
    except Exception as e:
        logger.warning(f"⚠️ [JARVIS-STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")

    try:
        await websocket.send_json({
            "op": "chat_end", "turn_id": turn_id, "llm_response": full_text,
            "emotion": final_emo, "segments": emitter.seq,
            "error": "cancelled" if was_cancelled else
                     ("" if stream_err is None else str(stream_err)),
            "req_id": req_id,
        })
    except Exception:
        pass

    # 선점된 턴은 로그를 남기지 않는다(기존 계약 — 새 chat이 이어서 기록된다).
    if not preempted:
        summary_line = jarvis_tools.summarize_calls(executed)
        logged_text = f"{full_text}\n{summary_line}" if summary_line else full_text
        if was_cancelled:
            logged_text = f"{logged_text}\n{_CANCELLED_LOG_MARKER}"   # 일반 경로와 동일한 중단 표식
        await record_log(text, logged_text, final_emo, user_time=data.get("user_time"))
        _start_memory_worker()
