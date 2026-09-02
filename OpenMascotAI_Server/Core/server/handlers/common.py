# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/common.py
# op 핸들러 공용 — 오류 응답, 대화 로그 기록, 임시 이미지 정리.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

from fastapi import WebSocket

from Core.db.sql import DatabaseManager

logger = logging.getLogger("server.handlers")


async def ws_error(ws: WebSocket, message: str, code: int = 500):
    try:
        await ws.send_json({"op": "error", "code": code, "message": message})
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


async def record_log(user: str, assistant: str, emotion: str,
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


def cleanup_temp_images(paths: list):
    if not paths: return
    for path in paths:
        if path and os.path.exists(path):
            try:
                os.remove(path)
            except Exception:
                pass
