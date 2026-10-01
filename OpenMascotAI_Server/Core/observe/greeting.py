# ──────────────────────────────────────────────────────────────────────────────
# Core/observe/greeting.py
# WebSocket op "greeting" — 하루 첫 인사(보고서 F22). 클라가 그날 첫 접속 때 보내면(끄기는 클라 설정) 알림과 같은 발화 경로
# (notification.speak_background, source="greeting")로 기억 블록 + 오늘 날짜·요일·시각 + "오늘 일정이 기억에 있으면 짚어 주라"는
# 지시로 한두 문장을 말한다. 말은 LLM이 페르소나대로 만든다 — 사람 이름·정해진 대사를 지시문에 넣지 않는다.
# 하루 1회는 서버도 확인한다: DB 폴더의 greeting_state.json(마지막 인사 날짜 하나 — 사용자 설정·대화 내용 없음)과 프로세스 메모리.
# 아무 말도 못 하고 끝나면(빈 응답·양보·오류) 그날 몫을 되돌려 다음 접속에 다시 인사할 수 있게 한다. 끝에는 항상
# {op:"greeting_result", spoken, reason, date} 한 건(구 클라는 모르는 op라 무시한다).
# ws_loop가 배선한다(채팅 활동으로 세어 기동 프리픽스 워밍업·기억 추출이 양보하고, 사용자 chat이 오면 선점된다).
# EN: Handler for the "greeting" WS op — the first greeting of the day. Reuses the notification utterance path with
#     source "greeting", the memory block, today's date/weekday/time and an instruction to mention today's plans if
#     memory has any. Once per day is enforced server-side via greeting_state.json beside the DB (last date only);
#     a greeting that said nothing gives the day back. Always ends with one greeting_result frame.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import os
import threading
from datetime import datetime

from fastapi import WebSocket

import Core.runtime.server_config as server_config
from Core.observe import notification, support
from Core.server.handlers.common import tts_requested

logger = logging.getLogger("server.handlers")

STATE_FILE_NAME = "greeting_state.json"     # DB 파일과 같은 폴더(data/) — 마지막 인사 날짜 하나만
_WEEKDAYS = ("월", "화", "수", "목", "금", "토", "일")   # loc-ignore — LLM 지시문의 요일(datetime.weekday: 월=0)

_lock = threading.Lock()
# 이 프로세스가 마지막으로 인사한 (상태 파일 경로, 날짜) — 파일 쓰기가 실패해도 같은 날 두 번 인사하지 않게.
_memory = (None, None)
_write_warned = False         # 상태 파일 쓰기 실패 경고는 한 번만


def state_path() -> str:
    """greeting_state.json 경로 — DB 파일과 같은 폴더. 매번 계산해 테스트·실측 사본의 DB_PATH 교체를 따라간다."""
    return os.path.join(os.path.dirname(os.path.abspath(server_config.DB_PATH)), STATE_FILE_NAME)


def reset_for_tests() -> None:
    """테스트용 — 메모리에 든 마지막 인사 날짜와 경고 표시를 지운다(파일은 그대로)."""
    global _memory, _write_warned
    with _lock:
        _memory = (None, None)
        _write_warned = False


def _now() -> datetime:
    """지금 시스템 현지 시각(시간대 포함) — 날짜·요일·시각 표기의 기준(보고서 D14와 같은 규칙). 테스트가 바꿔 낀다."""
    return datetime.now().astimezone()


def _memory_block() -> str:
    """인사 호출용 기억 블록 — 메모 + 전체 사실(관찰 발화와 같은 조회, 장기기억이 꺼져 있으면 ""). 동기 — 스레드에서 부른다."""
    return support._fetch_speak_memory_block()


def _read_state():
    """상태 파일의 마지막 인사 날짜(YYYY-MM-DD) — 없거나 깨졌으면 None."""
    try:
        with open(state_path(), encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return None
    value = data.get("last_greeting_date") if isinstance(data, dict) else None
    return value if isinstance(value, str) and value else None


def _write_state(date) -> None:
    """마지막 인사 날짜를 원자적으로 쓴다(임시 파일 → 교체). None이면 빈 값. 실패는 OSError로 올린다."""
    path = state_path()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump({"last_greeting_date": date or ""}, f)
    os.replace(tmp, path)


def _write_quietly(date) -> None:
    """(잠금 안에서) 상태 파일 쓰기 — 실패하면 경고 한 번만 남기고 메모리 기록에 기댄다(인사는 막지 않는다)."""
    global _write_warned
    try:
        _write_state(date)
    except OSError as e:
        if not _write_warned:
            _write_warned = True
            logger.warning(f"⚠️ 하루 첫 인사 기록을 저장하지 못했습니다(이 실행 동안은 메모리로 하루 1회를 지킵니다): {e}")


def claim_today(today: str) -> tuple:
    """오늘 인사할 차례를 잡는다 → (잡았는가, 이전 날짜). 이미 오늘 인사했으면(파일 또는 이 프로세스 기록) (False, None).
    여러 연결이 동시에 와도 한 번만 잡히게 확인과 기록을 한 잠금 안에서 한다. 동기 — 스레드에서 부른다."""
    global _memory
    with _lock:
        path = state_path()
        previous = _read_state()
        if previous == today or _memory == (path, today):
            return False, None
        _memory = (path, today)
        _write_quietly(today)
        return True, previous


def release_claim(today: str, previous) -> None:
    """아무 말도 못 한 인사 — 그날 몫을 되돌린다(이전 날짜로). 그사이 다른 날짜가 기록됐으면 건드리지 않는다."""
    global _memory
    with _lock:
        path = state_path()
        if _memory != (path, today):
            return
        _memory = (path, previous)
        if _read_state() in (today, None):
            _write_quietly(previous)


def greeting_prompt(now: datetime) -> str:
    """하루 첫 인사 지시문 — 오늘 날짜·요일·시각과 '오늘 일정이 기억에 있으면 짚어 주라'는 지시. 사람 이름·정해진 대사는
    넣지 않는다(말은 LLM이 페르소나대로 만든다). 날짜는 기억 항목과 같은 YYYY-MM-DD 형식이다(memory/extract 규칙 3)."""
    weekday = _WEEKDAYS[now.weekday()]
    ampm = "오전" if now.hour < 12 else "오후"   # loc-ignore — LLM 지시문
    hour = now.hour % 12 or 12
    return (
        "--------------------------------------------------\n"   # loc-ignore — LLM 지시문(여러 줄 문자열 전체)
        "!!! 시스템 지침: 하루 첫 인사 !!!\n"
        f"오늘 날짜: {now:%Y-%m-%d} ({weekday})\n"
        f"지금 시각: {ampm} {hour}시 {now.minute}분\n"
        "--------------------------------------------------\n"
        "작업: 사용자가 오늘 처음으로 당신을 켰습니다. 캐릭터 컨셉에 맞게 오늘 첫 인사를 한두 문장으로 짧게 건네세요.\n"
        "[기억하고 있는 사실]이나 [사용자가 직접 남긴 기억]에 오늘 날짜의 일정·약속이 있으면 자연스럽게 짚어 주세요. "
        "오늘 일정이 없으면 일정을 지어내지 마세요.\n"
        "JSON을 출력하지 말고 이름 표시('이름:') 없이 말만 하세요."
    )


async def _send_result(websocket: WebSocket, spoken: bool, reason: str, date: str) -> None:
    """greeting_result 한 건 — spoken(말했는가)·reason(spoken|already_greeted|superseded|empty|error)·date(서버 기준 오늘).
    클라는 spoken이거나 already_greeted면 그날 인사를 끝난 것으로 본다. 전송 실패는 삼킨다."""
    try:
        await websocket.send_json({"op": "greeting_result", "spoken": bool(spoken), "reason": reason, "date": date})
    except Exception as e:      # noqa: BLE001 — 연결이 끊겼어도 서버 쪽 기록은 이미 끝났다
        logger.debug(f"greeting_result 전송 실패(연결 종료 등): {e}")


async def send_superseded(websocket: WebSocket) -> None:
    """큐에서 기다리던 인사가 사용자 chat에 밀려 시작도 못 했다 — 그날 몫을 쓰지 않고 superseded만 알린다(ws_loop가 부른다)."""
    await _send_result(websocket, False, notification.SUPERSEDED, _now().strftime("%Y-%m-%d"))


async def handle_greeting(websocket: WebSocket, client_id: str, data: dict, conn_key: str = "") -> None:
    """greeting op — 오늘 처음이면 인사하고, 이미 했으면 LLM 없이 already_greeted로 끝난다. data의 tts(false면 목소리 없이)만 본다.
    끝에는 항상 greeting_result 한 건을 보낸다. 아무 말도 못 했으면(빈 응답·양보·오류) 그날 몫을 되돌린다."""
    now = _now()
    today = now.strftime("%Y-%m-%d")
    claimed, previous = await asyncio.to_thread(claim_today, today)
    if not claimed:
        logger.info(f"👋 Greeting[{client_id}]: already greeted today ({today}) — skipped")
        await _send_result(websocket, False, "already_greeted", today)
        return
    reason = notification.ERROR
    try:
        memory_block = await asyncio.to_thread(_memory_block)
        utt = notification.Utterance(prompt=greeting_prompt(now), source=notification.SOURCE_GREETING,
                                     memory_block=memory_block, tts=tts_requested(data), reason="greeting",
                                     label="Greeting")
        reason = await notification.speak_background(websocket, client_id, conn_key, utt)
    finally:
        if reason != notification.SPOKEN:
            await asyncio.to_thread(release_claim, today, previous)
        await _send_result(websocket, reason == notification.SPOKEN, reason, today)
