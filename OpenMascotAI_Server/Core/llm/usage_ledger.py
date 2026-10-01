# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/usage_ledger.py
# API 모드 사용량 원장(스펙 3차 §2-1). llm_handler._log_usage가 API 모드에서 record()를 부른다.
# 메모리에 (date, preset, model, purpose)별로 누적하고 FLUSH_INTERVAL_SEC마다(또는 종료 시) SQLite apiUsage에
# upsert한다 — 요청 경로에서 DB를 건드리지 않는다. today_total_tokens()는 관찰 가드의 하루 예산 판정용.
# 로컬 모드는 호출되지 않는다. 어떤 실패도 예외를 밖으로 내지 않는다(로그만).
# 호출처: record ← client._log_usage, today_total_tokens ← Core/observe/handler.py의 API 가드·/api/usage 라우트,
#         start/stop_background_flush ← Core/server/app.py 수명 훅, reset_for_tests ← 테스트.
# EN: In-memory API usage ledger keyed by (date, preset, model, purpose), flushed to the SQLite apiUsage table by a
#     daemon thread every FLUSH_INTERVAL_SEC (and once at shutdown). today_total_tokens() feeds the observe daily
#     token budget guard. Never raises; local mode never calls it.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import sqlite3
import threading
import time
from datetime import datetime
from typing import Dict, Optional, Tuple

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.usage_ledger")
# 메모리 누적을 DB에 쓰는 주기(초) — 짧을수록 비정상 종료 때 잃는 양이 줄고, 길수록 DB 쓰기가 준다
FLUSH_INTERVAL_SEC = 5.0

_lock = threading.Lock()        # _pending·_db_today_cache 보호 — record(요청 스레드)·flush(데몬)·today_total_tokens가 경합
# (date, preset, model, purpose) → prompt/completion/cache(읽기)/cache_write(쓰기)/calls 누적
_pending: Dict[Tuple[str, str, str, str], Dict[str, int]] = {}
_db_today_cache: Optional[Tuple[str, int]] = None     # (date, tokens) — DB의 오늘 합계 캐시(flush 때 갱신)
_thread: Optional[threading.Thread] = None            # 주기 flush 데몬 스레드(start_background_flush가 만든다)
_stop = threading.Event()                             # 데몬 종료 신호 — set되면 _loop가 마지막 flush 뒤 끝난다
_last_read_warn = 0.0           # today_total_tokens() DB 읽기 실패 경고의 마지막 출력 시각 — 폴링마다 반복되지 않게
# DB 읽기 실패 경고의 최소 간격(초)
READ_WARN_INTERVAL_SEC = 60.0


def _today() -> str:
    """원장 키의 날짜 문자열(로컬 시간, YYYY-MM-DD)."""
    return datetime.now().strftime("%Y-%m-%d")


def _now_str() -> str:
    """apiUsage.updated_at에 쓰는 로컬 시각 문자열."""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def _int0(v) -> int:
    """usage 값을 0 이상 정수로 정규화한다 — None·문자열·음수·inf는 0."""
    try:
        return max(0, int(v))
    except (TypeError, ValueError, OverflowError):     # OverflowError: int(float('inf'))
        return 0


def _empty_row() -> Dict[str, int]:
    """메모리 누적 한 칸의 초기값 — record·flush 실패 되돌리기가 같은 모양을 쓴다."""
    return {"prompt": 0, "completion": 0, "cache": 0, "cache_write": 0, "calls": 0}


def record(preset: str, model: str, purpose: str, prompt_tokens, completion_tokens, cache_read_tokens,
           cache_write_tokens=None) -> None:
    """한 응답의 usage를 오늘 날짜 키로 메모리에 누적한다. None·음수는 0으로 본다(호출 수는 항상 +1).
    cache_write_tokens는 Anthropic 캐시 쓰기 토큰(보고서 D9) — prompt_tokens(캐시 안 된 나머지)와 따로 센다."""
    key = (_today(), str(preset or ""), str(model or ""), str(purpose or "chat"))
    p, c, r, w = _int0(prompt_tokens), _int0(completion_tokens), _int0(cache_read_tokens), _int0(cache_write_tokens)
    with _lock:
        row = _pending.setdefault(key, _empty_row())
        row["prompt"] += p; row["completion"] += c; row["cache"] += r; row["cache_write"] += w; row["calls"] += 1


def _row_total(v: Dict[str, int]) -> int:
    """메모리 누적 한 칸의 총 토큰 — 입력+출력+캐시 읽기+캐시 쓰기(_db_today_total의 SQL 합계와 같은 정의)."""
    return v["prompt"] + v["completion"] + v["cache"] + v["cache_write"]


def _db_today_total(conn, date: str) -> int:
    """apiUsage에서 date 하루의 총 토큰(입력+출력+캐시 읽기+캐시 쓰기)을 합산한다. 열린 conn을 받는다(트랜잭션은 호출자 몫)."""
    row = conn.execute("SELECT COALESCE(SUM(prompt_tokens + completion_tokens + cache_read_tokens + cache_write_tokens), 0) "
                       "FROM apiUsage WHERE date = ?", (date,)).fetchone()
    return int(row[0] or 0)


def today_total_tokens() -> int:
    """오늘 총 토큰(입력+출력+캐시 읽기·쓰기) = DB 합계(캐시, flush 때 갱신) + 아직 flush 안 된 메모리 누적.
    날짜가 바뀌면 캐시가 어제 것이라 DB를 다시 읽고, 메모리의 어제 항목은 합계에서 빠진다.
    DB 읽기에 실패하면 캐시를 갱신하지 않고(그날 내내 0으로 굳는 것을 막는다) 메모리 합계만 돌려준다."""
    global _db_today_cache, _last_read_warn
    today = _today()
    with _lock:
        mem = sum(_row_total(v) for k, v in _pending.items() if k[0] == today)
        cached = _db_today_cache
    if cached is not None and cached[0] == today:
        # 캐시 히트 — flush가 진행 중이면 ±1배치만큼 잠깐 어긋날 수 있지만 다음 호출에서 자가 교정된다.
        # 락을 잡고 DB를 읽어 '고치지' 말 것(요청 경로에서 DB를 건드리지 않는다는 원칙).
        return cached[1] + mem
    try:
        conn = sqlite3.connect(server_config.DB_PATH, timeout=5.0)
        try:
            total = _db_today_total(conn, today)
        finally:
            conn.close()
    except Exception as e:      # noqa: BLE001
        # 관찰 틱·/api/usage 폴링마다 불리므로 60초에 1회만 경고한다(최종 리뷰 3)
        now = time.time()
        if now - _last_read_warn >= READ_WARN_INTERVAL_SEC:
            _last_read_warn = now
            logger.warning(f"사용량 DB 조회 실패 — 메모리 누적만 반영: {e}")
        return mem
    with _lock:
        _db_today_cache = (today, total)
    return total + mem


def flush() -> int:
    """메모리 누적을 DB에 upsert하고 비운다. 반환 = 쓴 행 수. 커밋 전 실패면 누적을 되돌려 다음 flush에 재시도 —
    커밋 뒤(합계 읽기·close) 실패는 되돌리지 않는다(이미 쓴 batch를 다시 합치면 이중 기록)."""
    global _db_today_cache
    with _lock:
        if not _pending:
            return 0
        batch = dict(_pending)
        _pending.clear()
    committed = False
    try:
        conn = sqlite3.connect(server_config.DB_PATH, timeout=5.0)
        try:
            conn.execute("BEGIN IMMEDIATE")
            for (date, preset, model, purpose), v in batch.items():
                conn.execute(
                    "INSERT INTO apiUsage (date, preset, model, purpose, prompt_tokens, completion_tokens, cache_read_tokens, "
                    "cache_write_tokens, calls, updated_at) "
                    "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?) "
                    "ON CONFLICT(date, preset, model, purpose) DO UPDATE SET "
                    "prompt_tokens = prompt_tokens + excluded.prompt_tokens, "
                    "completion_tokens = completion_tokens + excluded.completion_tokens, "
                    "cache_read_tokens = cache_read_tokens + excluded.cache_read_tokens, "
                    "cache_write_tokens = cache_write_tokens + excluded.cache_write_tokens, "
                    "calls = calls + excluded.calls, updated_at = excluded.updated_at",
                    (date, preset, model, purpose, v["prompt"], v["completion"], v["cache"], v["cache_write"],
                     v["calls"], _now_str()))
            conn.commit()
            committed = True
            today = _today()
            total = _db_today_total(conn, today)
        finally:
            conn.close()
    except Exception as e:      # noqa: BLE001
        if committed:
            # 이미 커밋됐다 — 합계 갱신만 건너뛴다(캐시는 다음 flush·날짜 경계에서 따라잡는다).
            logger.warning(f"사용량 flush 뒤 합계 갱신 실패 — 캐시 유지: {e}")
            return len(batch)
        logger.warning(f"사용량 flush 실패 — 다음에 재시도: {e}")
        with _lock:
            for k, v in batch.items():
                row = _pending.setdefault(k, _empty_row())
                for f in row:
                    row[f] += v[f]
        return 0
    with _lock:
        _db_today_cache = (today, total)
    return len(batch)


def _loop():
    """데몬 스레드 본체 — FLUSH_INTERVAL_SEC마다 flush하고, _stop이 세트되면 마지막 1회 flush 뒤 끝난다."""
    while not _stop.wait(FLUSH_INTERVAL_SEC):
        flush()
    flush()                     # 종료 신호 뒤 마지막 1회 — 남은 누적을 잃지 않는다


def start_background_flush() -> threading.Thread:
    """주기 flush 스레드를 띄운다(이미 살아 있으면 그 스레드를 돌려준다). 데몬 — 프로세스 종료를 막지 않는다."""
    global _thread
    if _thread is not None and _thread.is_alive():
        return _thread
    _stop.clear()
    _thread = threading.Thread(target=_loop, name="usage-ledger-flush", daemon=True)
    _thread.start()
    return _thread


def stop_background_flush(timeout: float = 2.0) -> None:
    """스레드를 세운다(마지막 flush 포함). 앱 종료 훅에서 부른다."""
    global _thread
    _stop.set()
    if _thread is not None:
        _thread.join(timeout)
        _thread = None
    _stop.clear()


def reset_for_tests() -> None:
    """테스트용 — 데몬을 세우고 메모리 누적·DB 합계 캐시·경고 시각을 초기 상태로 되돌린다(DB는 건드리지 않는다)."""
    global _pending, _db_today_cache, _last_read_warn
    stop_background_flush()
    with _lock:
        _pending = {}
        _db_today_cache = None
        _last_read_warn = 0.0
