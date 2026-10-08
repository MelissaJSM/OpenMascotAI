# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/common.py
# op 핸들러 공용 — 오류 응답, 대화 로그 기록(세션 고정·자동 제목 힌트 — 턴이 시작 때 읽은 세션에 남기고, 관찰·알림 행이
# 아니면 첫 사용자 말로 빈 세션 제목을 채운다, 스펙 2026-10-08 chat-sessions §4-2·§4-3), 임시 이미지 정리(temp_images 안쪽
# 파일만), 조용한 모드 판정(tts_requested), request_id 에코(echo_request_id — 로그 op·새 대화 시작).
# 사용처: handlers/chat·chat_support, Core/jarvis/turn, Core/observe/handler·notification·greeting, ws_loop(superseded 프레임).
# EN: Helpers shared by every WS op handler — error/superseded frames, recording a conversation log row
#     (pinned to the session the turn read at its start, auto-titling an untitled session from the first user line,
#     with the log_added push), deleting temporary upload images (only files inside temp_images) and the
#     quiet-mode flag (payload tts:false skips synthesis only).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

from fastapi import WebSocket

import Core.memory.facts as memory
import Core.speech.audio_store as audio_store
from Core.db.sql import DatabaseManager
from Core.memory import session_service

logger = logging.getLogger("server.handlers")


def echo_request_id(data) -> str:
    """요청-응답 짝짓기용 request_id를 문자열로 에코한다 — 없거나(None 포함) data가 dict가 아니면 빈 문자열, 문자열이 아니면 str().
    로그 op 3종(handlers/logs)과 새 대화 시작(handlers/conversation)이 같은 규칙을 쓴다."""
    rid = data.get("request_id") if isinstance(data, dict) else None
    if isinstance(rid, str):
        return rid
    return "" if rid is None else str(rid)


def tts_requested(data) -> bool:
    """조용한 모드(보고서 F10) — 페이로드의 tts가 bool False일 때만 이 턴의 음성 합성을 건너뛴다(글·감정·표정 프레임은 그대로).
    필드가 없거나(구 클라) 다른 값이면 지금처럼 합성한다 — 관찰 패킷 lookup 플래그와 같은 규칙. chat·observe·notification·
    greeting 페이로드가 쓰고, 서버가 넣은 외부 트리거(notify)는 그 연결이 마지막으로 보낸 값을 따른다(ws_loop)."""
    return not (isinstance(data, dict) and data.get("tts") is False)


async def ws_error(ws: WebSocket, message: str, code: int = 500, req_id: str = ""):
    """무방출 오류 프레임. req_id(있으면)를 에코해 클라가 어느 chat의 실패인지 알게 한다(스펙 2026-09-02 §3)."""
    frame = {"op": "error", "code": code, "message": message}
    if req_id:
        frame["req_id"] = req_id
    try:
        await ws.send_json(frame)
    except Exception:
        pass


async def send_chat_superseded(ws: WebSocket, req_id: str = "", error: str = "superseded"):
    """무방출 종결 프레임 — chat 1건 = 종결 프레임 1건 회계(스트리밍 스펙 §4)를 지킨다.
    선점(superseded)·취소(cancelled)·정상 무방출("")에 공통."""
    try:
        await ws.send_json({"op": "chat_end", "turn_id": "", "req_id": req_id, "source": "chat",
                            "llm_response": "", "emotion": "", "segments": 0, "error": error})
    except Exception:
        pass


async def send_bg_superseded(ws: WebSocket, op: str):
    """관찰·알림 턴이 사용자 chat에 양보해 끝났음을 알린다(스펙 2026-09-02 §3) —
    클라는 이 프레임으로 _isObservingBusy를 풀고, should_speak=False라 아무것도 재생하지 않는다."""
    try:
        await ws.send_json({"op": op, "should_speak": False, "llm_response": None,
                            "reason": "superseded", "emotion": "Neutral",
                            "audio_filename": None, "audio_url": None})
    except Exception:
        pass


def _insert_and_fetch_log(user, assistant, emotion, user_time, assistant_time, tool_turn=None, session_id=None):
    """스레드에서 insert → 저장된 행 재조회(서버가 채운 시각·세션 포함). 실패 시 None.
    관찰·알림 행(BACKGROUND_EVENT_USER)이 아니면 첫 사용자 말로 세션 제목 힌트를 만든다(session_service.auto_title —
    DB 층은 표식을 모른다, 스펙 2026-10-08 §4-3)."""
    db = DatabaseManager()
    title_hint = session_service.auto_title(user) if user != memory.BACKGROUND_EVENT_USER else ""
    log_id = db.insert_log(user, assistant, emotion, user_time, assistant_time, tool_turn=tool_turn,
                           session_id=session_id, title_hint=title_hint or None)
    if log_id is None:
        return None
    return db.get_log(log_id)


async def record_log(user: str, assistant: str, emotion: str,
                     user_time=None, assistant_time=None, ws: WebSocket = None, tool_turn: str = None,
                     session_id=None):
    """대화 로그 1행을 DB에 기록한다 (기존 Unity 클라이언트의 INSERT 이관).

    session_id(스펙 2026-10-08 §4-2): 턴이 시작 때 읽은 세션(fetch_chat_context의 view_info["session_id"]) — 답하는 도중 세션이
    바뀌어도 그 턴의 기록은 원래 세션에 남는다. None·0이면(관찰·알림·외부 트리거·첫 인사; 0은 fetch_memory_state 실패
    기본값) 기록 시점의 현재 세션.

    ws가 있으면 저장된 행 그대로를 {op:"log_added", log:{...}}로 그 연결에 밀어 클라 로그창이 열려 있을 때 즉시 붙이게
    한다(2026-09-11). log는 log_query_result의 logs[] 원소와 같은 모양(LogData, session_id 포함).

    tool_turn은 자비스 턴의 도구 왕복 JSON(Core/memory/tool_turn.serialize_tool_turn) — 로그 창에는 보이지 않고
    다음 자비스 턴 히스토리 복원에만 쓰인다(스펙 2026-09-24 jarvis-history-replay §3). 없으면 NULL.

    기록·푸시 실패는 응답 전송을 막지 않아야 하므로 예외를 여기서 전부 삼키고 경고만 남긴다. DB 호출은 스레드로.
    """
    row = None
    try:
        row = await asyncio.to_thread(
            _insert_and_fetch_log, user, assistant, emotion, user_time, assistant_time, tool_turn, session_id)
    except Exception as e:
        logger.warning(f"⚠️ 대화 로그 기록 실패 (응답 전송에는 영향 없음): {e}")
    if ws is None or row is None:
        return
    try:
        await ws.send_json({"op": "log_added", "log": row})
    except Exception as e:
        logger.debug(f"log_added 푸시 실패(연결 종료 등) — 기록은 완료: {e}")


def cleanup_temp_images(paths: list):
    """/upload/image로 받은 임시 이미지를 지운다(턴 종료 finally에서 부른다).

    temp_images 바로 안의 실제 파일만 지운다(audio_store.is_temp_image_file) — 폴더 밖 경로가 섞여 와도 그 파일은
    남는다. 없는 경로·삭제 실패는 조용히 넘긴다."""
    if not paths: return
    for path in paths:
        if audio_store.is_temp_image_file(path):
            try:
                os.remove(path)
            except Exception:
                pass
