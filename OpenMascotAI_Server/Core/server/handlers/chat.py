# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/chat.py
# WebSocket op "chat" — 대화 컨텍스트 조회 → LLM → 감정/TTS → chat_segment/chat_end, 로그 기록·사실 기억 추출.
# 자비스 ON이면 카탈로그 전체, OFF면(기본) 웹 도구 2개만 실어 같은 도구 왕복 루프를 탄다(2026-09-02).
# 진입점: ws_loop.HANDLERS["chat"] → handle_chat. 도구 경로는 Core/jarvis/turn으로, 순수 대화 경로는 이 파일의
# _handle_chat_streaming(문장 스트리밍) 또는 generate_llm_response + cs._finalize_chat(비스트리밍)으로 간다.
# EN: Handler for the "chat" WS op. Registers the cancel token, fetches conversation context, then either
#     delegates to the Jarvis/web-tool loop (Core/jarvis/turn) or runs the plain streaming/non-streaming
#     reply path here. Wired from ws_loop.HANDLERS.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import queue
import threading
from dataclasses import dataclass

from fastapi import WebSocket

import Core.llm.handler as llm_handler
import Core.llm.payload as llm_payload
import Core.memory.facts as memory
import Core.llm.web_tools as web_tools
import Core.runtime.server_config as server_config
from Core.emotion import analyzer
from Core.llm.handler import generate_llm_response, InputTypeValue
from Core.llm.sentence_splitter import SentenceSplitter
from Core.db.sql import DatabaseManager
from Core.server.handlers import chat_support as cs
from Core.server.handlers import common
from Core.jarvis import turn as jarvis_turn
from Core.observe.timeline import timeline_store
from Core.server import prefix_warmup
from Core.server.stream_session import stream_sessions
from Core.server.handlers.segment_stream import SegmentEmitter, CANCELLED_LOG_MARKER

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
    """chat op 진입점. 입력을 풀고 스트리밍이면 턴을 먼저 등록한 뒤 _handle_chat_body에 위임한다.

    conn_key: 연결별 대기표 키(ws_loop ConnInfo.waiter_key) — 취소 레지스트리와 자비스 도구 대기가 같은 키를 쓴다.
    client_id: 관찰 타임라인([최근 화면 활동] 블록) 조회용. 텍스트도 이미지도 없으면 아무 프레임 없이 끝난다.
    어떤 예외도 종결 프레임 1건(error)으로 바꿔 클라 대기 회계가 막히지 않게 한다. error 프레임의 message는 캐릭터 앱 말풍선에
    그대로 나오므로 예외 원문 대신 쉬운 사유(common.chat_failure_text — 사용 한도·연결 실패·시간 초과·키 거부·그 밖)를 싣고,
    원문은 서버 기록(경고 줄)에만 남긴다(점검 2026-11-17 S-1 — 이 파일의 error 프레임 전부).
    """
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
        await common.ws_error(websocket, common.chat_failure_text(e), req_id=req_id)
    finally:
        if turn is not None:
            stream_sessions.end(conn_key, turn[0])      # 정상 종료·예외 모두 — 자기 턴일 때만 지운다


async def _handle_chat_body(websocket: WebSocket, data: dict, conn_key: str, text: str,
                            is_emotion: bool, img_ids: list, use_think: bool,
                            streaming: bool, turn, req_id: str, activity_block: str = ""):
    """chat 본문. (1) 자비스 ON 또는 웹 도구 켜짐 → Core/jarvis/turn의 도구 루프로 위임하고 끝.
    (2) 순수 대화 → status 프레임 → 컨텍스트 조회(스레드) → 스트리밍이면 _handle_chat_streaming,
    아니면 generate_llm_response + _finalize_chat. 임시 이미지는 어느 길이든 finally에서 지운다."""
    # 도구 루프 분기 — 자비스 ON이면 카탈로그 전체, OFF여도(기본) 웹 도구 2개만 실어 같은 루프를 탄다
    # (스펙 2026-09-02 §2-1). '웹 검색 사용' 설정(DB chat_web_tools)이 꺼져 있으면 예전 순수 대화 경로.
    jarvis = data.get("jarvis")
    jarvis_on = isinstance(jarvis, dict) and bool(jarvis.get("enabled"))
    # 다음 기동의 프리픽스 워밍업 입력 — 이번 턴의 모드와 자비스 설정(바뀔 때만 파일에 쓴다, 보고서 P2)
    await asyncio.to_thread(prefix_warmup.remember_turn, jarvis if jarvis_on else None)
    if jarvis_on or web_tools.chat_web_tools_enabled():
        settings = jarvis if jarvis_on else {}
        web_only = not jarvis_on
        label = "Jarvis" if jarvis_on else "WebChat"
        if streaming:
            try:
                await jarvis_turn._run_jarvis_chat_streaming(websocket, data, conn_key, text,
                                                 is_emotion, img_ids, use_think, settings,
                                                 web_only=web_only, turn=turn, req_id=req_id,
                                                 activity_block=activity_block)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat(stream) Failed: {e}")
                await common.ws_error(websocket, common.chat_failure_text(e), req_id=req_id)
        else:
            try:
                await jarvis_turn._run_jarvis_chat(websocket, data, conn_key, text, is_emotion,
                                       img_ids, use_think, settings, web_only=web_only,
                                       activity_block=activity_block)
            except Exception as e:
                logger.warning(f"⚠️ {label} Chat Failed (준비 단계): {e}")
                await common.ws_error(websocket, common.chat_failure_text(e), req_id=req_id)
        return

    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    view_info = {}      # fetch_chat_context가 이번 턴의 세션 id를 적는다 — 기록까지 들고 간다(스펙 2026-10-08 §4-2)
    try:
        recent_logs, memory_block = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_payload.GLOBAL_TOKENIZER, cs._context_tokens(), view_info=view_info
        )
    except Exception as e:
        # 컨텍스트 조회 실패도 종결 프레임 1건으로 끝낸다 — 클라 대기 회계(req_id)가 TTL까지 막히지 않게
        logger.warning(f"⚠️ Chat 컨텍스트 조회 실패: {e}")
        await common.ws_error(websocket, common.chat_failure_text(e), req_id=req_id)
        return
    finally:
        db.close()
    session_id = view_info.get("session_id")

    valid_paths = cs._existing_image_paths(img_ids)

    if streaming:
        if turn[1].is_set():
            # 준비 단계 중 선점·취소됨 — LLM을 태우지 않는다 (스펙 §4-2)
            common.cleanup_temp_images(valid_paths)
            await common.send_chat_superseded(websocket, req_id)
            return
        await websocket.send_json({"op": "status", "stage": "processing"})
        try:
            await _handle_chat_streaming(websocket, data, text, conn_key,
                                         use_think, is_emotion, valid_paths,
                                         recent_logs, memory_block, turn=turn, req_id=req_id,
                                         activity_block=activity_block, session_id=session_id)
        except Exception as e:
            logger.warning(f"⚠️ Chat(stream) Failed: {e}")
            await common.ws_error(websocket, common.chat_failure_text(e), req_id=req_id)
        finally:
            common.cleanup_temp_images(valid_paths)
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
        await cs._finalize_chat(websocket, data, text, llm_res, session_id=session_id)
    except Exception as e:
        logger.warning(f"⚠️ Chat Failed: {e}")
        await common.ws_error(websocket, common.chat_failure_text(e), req_id=req_id)
    finally:
        common.cleanup_temp_images(valid_paths)


@dataclass
class _ChatStreamInput:
    """producer가 읽기만 하는 스트리밍 입력 — `_handle_chat_streaming`의 인자 그대로."""
    text: str
    recent_logs: object
    is_emotion: bool
    valid_paths: list
    use_think: bool
    memory_block: str
    activity_block: str


def _produce_chat_segments(inp: _ChatStreamInput, q: queue.Queue, cancel_ev) -> None:
    """LLM 델타를 문장으로 잘라 큐에 담는 producer — 별도 스레드에서 돈다(model_lock 보유).
    `_handle_chat_streaming`의 producer를 그대로 옮긴 것."""
    splitter = SentenceSplitter()
    raw_parts = []
    err = None
    gen = llm_handler.generate_chat_response_stream(
        user_input=inp.text, recent_conversation=inp.recent_logs,
        emotion="Neutral" if inp.is_emotion else "", image_paths=inp.valid_paths,
        use_think=inp.use_think, memory_block=inp.memory_block, cancel=cancel_ev,
        activity_block=inp.activity_block)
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


@dataclass
class _ChatStreamResult:
    """소비 루프가 끝난 뒤 마무리 단계로 넘기는 값 — `_finish_chat_stream`은 이것 하나만 받는다."""
    websocket: WebSocket
    data: dict
    text: str
    turn_id: object
    req_id: str
    cancel_ev: object
    stream_err: object
    raw_text: str
    emitter: object
    session_id: object = None   # 턴 시작 때 읽은 세션(스펙 2026-10-08 §4-2)


async def _finish_chat_stream(result: _ChatStreamResult) -> None:
    """소비 루프 뒤 — 최종 텍스트 로그 한 줄, 전문 감정 재분석, chat_end 전송, 대화 로그·기억 추출."""
    was_cancelled = result.cancel_ev.is_set()

    if was_cancelled or result.stream_err is not None:
        full_text = " ".join(result.emitter.emitted)       # 클라가 실제로 받은 데까지만 (스펙 §7)
    else:
        full_text = (llm_handler._strip_reasoning_tags(result.raw_text or "")
                     or " ".join(result.emitter.emitted))
    cs._log_llm_reply(full_text, cancelled=was_cancelled)

    if result.stream_err is not None and not result.emitter.emitted:
        raise result.stream_err              # 한 문장도 못 나감 — 기존 경로처럼 ws_error

    final_emo = result.emitter.emo or "neutral"
    if full_text:
        try:
            final_emo = await asyncio.to_thread(analyzer.analyze_emotion, full_text)
        except Exception as e:
            logger.warning(f"⚠️ [STREAM] 전문 감정 재분석 실패 — 첫 문장 감정 유지: {e}")

    try:
        await result.websocket.send_json({
            "op": "chat_end", "turn_id": result.turn_id, "source": "chat", "llm_response": full_text,
            "emotion": final_emo, "segments": result.emitter.seq,
            "error": "cancelled" if was_cancelled else
                     ("" if result.stream_err is None else str(result.stream_err)),
            "req_id": result.req_id,
        })
    except Exception:
        pass

    if full_text:
        # 중단된 턴은 표식 줄을 붙여 로그 창에서 "왜 짧게 끝났는지"가 보이게 한다
        # (2026-09-01 제보: 부분 로그가 잘림 버그로 보임). 프롬프트 히스토리에서는
        # memory.strip_tool_summary가 걷어낸다 — [도구] 줄과 동일 취급.
        logged_text = f"{full_text}\n{CANCELLED_LOG_MARKER}" if was_cancelled else full_text
        await common.record_log(result.text, logged_text, final_emo,
                         user_time=result.data.get("user_time"), ws=result.websocket, session_id=result.session_id)
        cs._start_memory_worker()


async def _handle_chat_streaming(websocket: WebSocket, data: dict, text: str, conn_key: str,
                                 use_think: bool, is_emotion: bool, valid_paths: list,
                                 recent_logs, memory_block: str, turn=None, req_id: str = "",
                                 activity_block: str = "", session_id=None):
    """채팅 스트리밍 종착점(스펙 2026-08-31 §3-1) — LLM 델타를 문장으로 잘라
    문장별 TTS→chat_segment, 종료 시 전문 재분석 감정과 함께 chat_end→로그·기억 추출.

    감정 정책(§5): 목소리 톤(TTS 참조)은 첫 문장 감정으로 턴 전체 고정,
    chat_end.emotion은 전문 재분석 결과(클라가 표정만 갱신), DB 로그도 최종 감정.
    취소(§3-2): stream_sessions 이벤트 — LLM 중단·잔여 큐 폐기·방출분까지만 로그.
    조용한 모드(보고서 F10): 페이로드 tts:false면 방출기가 합성만 건너뛴다.
    session_id: 턴 시작 때 읽은 세션 — 로그는 그 세션에 남긴다(스펙 2026-10-08 §4-2, None이면 기록 시점의 현재 세션).
    """
    turn_id, cancel_ev = turn if turn is not None else stream_sessions.begin(conn_key)
    q: queue.Queue = queue.Queue()

    inp = _ChatStreamInput(text=text, recent_logs=recent_logs, is_emotion=is_emotion,
                           valid_paths=valid_paths, use_think=use_think,
                           memory_block=memory_block, activity_block=activity_block)
    threading.Thread(target=_produce_chat_segments, args=(inp, q, cancel_ev), daemon=True).start()

    emitter = SegmentEmitter(websocket, turn_id, cancel_ev, req_id, tts=common.tts_requested(data))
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

    await _finish_chat_stream(_ChatStreamResult(
        websocket=websocket, data=data, text=text, turn_id=turn_id, req_id=req_id,
        cancel_ev=cancel_ev, stream_err=stream_err, raw_text=raw_text, emitter=emitter, session_id=session_id))


