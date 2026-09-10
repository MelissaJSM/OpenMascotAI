# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/usage_ledger.py
# API 모드 사용량 원장(스펙 3차 §2-1). llm_handler._log_usage가 API 모드에서 record()를 부른다.
# 메모리에 (date, preset, model, purpose)별로 누적하고 FLUSH_INTERVAL_SEC마다(또는 종료 시) SQLite apiUsage에
# upsert한다 — 요청 경로에서 DB를 건드리지 않는다. today_total_tokens()는 관찰 가드의 하루 예산 판정용.
# 로컬 모드는 호출되지 않는다. 어떤 실패도 예외를 밖으로 내지 않는다(로그만).
# ──────────────────────────────────────────────────────────────────────────────
import logging
import sqlite3
import threading
from datetime import datetime
from typing import Dict, Optional, Tuple

import Core.runtime.server_config as server_config

logger = logging.getLogger("system.usage_ledger")
FLUSH_INTERVAL_SEC = 5.0

_lock = threading.Lock()
_pending: Dict[Tuple[str, str, str, str], Dict[str, int]] = {}
_db_today_cache: Optional[Tuple[str, int]] = None     # (date, tokens) — DB의 오늘 합계 캐시(flush 때 갱신)
_thread: Optional[threading.Thread] = None
_stop = threading.Event()


def _today() -> str:
    return datetime.now().strftime("%Y-%m-%d")


def _now_str() -> str:
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def _int0(v) -> int:
    try:
        return max(0, int(v))
    except (TypeError, ValueError):
        return 0


def record(preset: str, model: str, purpose: str, prompt_tokens, completion_tokens, cache_read_tokens) -> None:
    """한 응답의 usage를 오늘 날짜 키로 메모리에 누적한다. None·음수는 0으로 본다(호출 수는 항상 +1)."""
    key = (_today(), str(preset or ""), str(model or ""), str(purpose or "chat"))
    p, c, r = _int0(prompt_tokens), _int0(completion_tokens), _int0(cache_read_tokens)
    with _lock:
        row = _pending.setdefault(key, {"prompt": 0, "completion": 0, "cache": 0, "calls": 0})
        row["prompt"] += p; row["completion"] += c; row["cache"] += r; row["calls"] += 1


def _db_today_total(conn, date: str) -> int:
    row = conn.execute("SELECT COALESCE(SUM(prompt_tokens + completion_tokens + cache_read_tokens), 0) FROM apiUsage WHERE date = ?",
                       (date,)).fetchone()
    return int(row[0] or 0)


def today_total_tokens() -> int:
    """오늘 총 토큰(입력+출력+캐시) = DB 합계(캐시, flush 때 갱신) + 아직 flush 안 된 메모리 누적.
    날짜가 바뀌면 캐시가 어제 것이라 DB를 다시 읽고, 메모리의 어제 항목은 합계에서 빠진다."""
    global _db_today_cache
    today = _today()
    with _lock:
        mem = sum(v["prompt"] + v["completion"] + v["cache"] for k, v in _pending.items() if k[0] == today)
        cached = _db_today_cache
    if cached is None or cached[0] != today:
        try:
            conn = sqlite3.connect(server_config.DB_PATH)
            try:
                total = _db_today_total(conn, today)
            finally:
                conn.close()
        except Exception as e:      # noqa: BLE001
            logger.warning(f"사용량 DB 조회 실패 — 메모리 누적만 반영: {e}")
            total = 0
        cached = (today, total)
        with _lock:
            _db_today_cache = cached
    return cached[1] + mem


def flush() -> int:
    """메모리 누적을 DB에 upsert하고 비운다. 반환 = 쓴 행 수. 실패 시 누적을 되돌려 다음 flush에 재시도."""
    global _db_today_cache
    with _lock:
        if not _pending:
            return 0
        batch = dict(_pending)
        _pending.clear()
    try:
        conn = sqlite3.connect(server_config.DB_PATH)
        try:
            conn.execute("BEGIN IMMEDIATE")
            for (date, preset, model, purpose), v in batch.items():
                conn.execute(
                    "INSERT INTO apiUsage (date, preset, model, purpose, prompt_tokens, completion_tokens, cache_read_tokens, calls, updated_at) "
                    "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?) "
                    "ON CONFLICT(date, preset, model, purpose) DO UPDATE SET "
                    "prompt_tokens = prompt_tokens + excluded.prompt_tokens, "
                    "completion_tokens = completion_tokens + excluded.completion_tokens, "
                    "cache_read_tokens = cache_read_tokens + excluded.cache_read_tokens, "
                    "calls = calls + excluded.calls, updated_at = excluded.updated_at",
                    (date, preset, model, purpose, v["prompt"], v["completion"], v["cache"], v["calls"], _now_str()))
            conn.commit()
            today = _today()
            total = _db_today_total(conn, today)
        finally:
            conn.close()
    except Exception as e:      # noqa: BLE001
        logger.warning(f"사용량 flush 실패 — 다음에 재시도: {e}")
        with _lock:
            for k, v in batch.items():
                row = _pending.setdefault(k, {"prompt": 0, "completion": 0, "cache": 0, "calls": 0})
                for f in row:
                    row[f] += v[f]
        return 0
    with _lock:
        _db_today_cache = (today, total)
    return len(batch)


def _loop():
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
    global _pending, _db_today_cache
    stop_background_flush()
    with _lock:
        _pending = {}
        _db_today_cache = None
