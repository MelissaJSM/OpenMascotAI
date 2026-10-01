"""사용량 원장(스펙 3차 §2-1) — 누적·flush upsert·오늘 합계·날짜 경계·리셋."""
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.llm import usage_ledger as ul
from Core.db.sql_schema import ensure_schema


@pytest.fixture
def ledger(tmp_path, monkeypatch):
    path = str(tmp_path / "u.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    conn = sqlite3.connect(path); ensure_schema(conn); conn.close()
    ul.reset_for_tests()
    yield ul
    ul.reset_for_tests()


def _rows(path):
    c = sqlite3.connect(path); c.row_factory = sqlite3.Row
    rows = [dict(r) for r in c.execute("select * from apiUsage order by date, model, purpose")]; c.close(); return rows


def test_record_accumulates_and_flush_upserts(ledger, monkeypatch):
    monkeypatch.setattr(ledger, "_today", lambda: "2026-09-10")
    ledger.record("anthropic", "claude-sonnet-5", "chat", 100, 20, 0)
    ledger.record("anthropic", "claude-sonnet-5", "chat", 50, 10, 900)
    ledger.record("anthropic", "claude-sonnet-5", "jarvis", 10, 5, 0)
    assert ledger.today_total_tokens() == 100 + 20 + 50 + 10 + 900 + 10 + 5
    assert ledger.flush() == 2
    rows = _rows(server_config.DB_PATH)
    assert [(r["purpose"], r["prompt_tokens"], r["completion_tokens"], r["cache_read_tokens"], r["calls"]) for r in rows] == \
           [("chat", 150, 30, 900, 2), ("jarvis", 10, 5, 0, 1)]
    ledger.record("anthropic", "claude-sonnet-5", "chat", 1, 1, 0)
    ledger.flush()
    assert _rows(server_config.DB_PATH)[0]["calls"] == 3 and _rows(server_config.DB_PATH)[0]["prompt_tokens"] == 151
    assert ledger.flush() == 0                     # 비어 있으면 DB를 건드리지 않는다


def test_today_total_includes_db_and_memory_and_resets_on_date_change(ledger, monkeypatch):
    monkeypatch.setattr(ledger, "_today", lambda: "2026-09-10")
    ledger.record("openai", "gpt-5.2", "observe", 1000, 100, 0); ledger.flush()
    ledger.reset_for_tests(); ul_today = ledger.today_total_tokens()
    assert ul_today == 1100                        # DB에서 읽는다
    ledger.record("openai", "gpt-5.2", "observe", 10, 1, 0)
    assert ledger.today_total_tokens() == 1111     # DB + 메모리
    monkeypatch.setattr(ledger, "_today", lambda: "2026-09-11")
    assert ledger.today_total_tokens() == 0        # 날짜가 바뀌면 어제 DB 합계도, 어제 날짜로 누적된 메모리 항목도 오늘 합계에서 빠진다


def test_cache_write_tokens_are_stored_and_counted_in_today_total(ledger, monkeypatch):
    """캐시 쓰기 토큰(Anthropic cache_creation_input_tokens)도 원장에 남고 하루 합계(관찰 예산 가드)에 든다(보고서 D9)."""
    monkeypatch.setattr(ledger, "_today", lambda: "2026-09-10")
    ledger.record("anthropic", "claude-sonnet-5", "jarvis", 40, 20, 0, 8600)
    ledger.record("anthropic", "claude-sonnet-5", "jarvis", 40, 20, 8600, None)     # 다음 턴은 캐시 읽기
    assert ledger.today_total_tokens() == 40 + 20 + 8600 + 40 + 20 + 8600
    assert ledger.flush() == 1
    row = _rows(server_config.DB_PATH)[0]
    assert (row["prompt_tokens"], row["cache_read_tokens"], row["cache_write_tokens"], row["calls"]) == (80, 8600, 8600, 2)
    ledger.reset_for_tests()
    assert ledger.today_total_tokens() == 80 + 40 + 8600 + 8600          # DB 합계도 쓰기 토큰을 더한다


def test_record_ignores_none_and_negative(ledger, monkeypatch):
    monkeypatch.setattr(ledger, "_today", lambda: "2026-09-10")
    ledger.record("openai", "m", "chat", None, None, None)
    ledger.record("openai", "m", "chat", -5, 3, None)
    assert ledger.today_total_tokens() == 3 and ledger.flush() == 1


def test_background_flush_thread_starts_once_and_stops(ledger, monkeypatch):
    monkeypatch.setattr(ledger, "FLUSH_INTERVAL_SEC", 0.05)
    t1 = ledger.start_background_flush(); t2 = ledger.start_background_flush()
    assert t1 is t2 and t1.daemon
    ledger.record("openai", "m", "chat", 1, 1, 0)
    import time
    deadline = time.monotonic() + 2.0                # 고정 sleep 대신 데드라인 폴링(플래키 방지)
    while time.monotonic() < deadline:
        rows = _rows(server_config.DB_PATH)
        if rows and rows[0]["calls"] == 1:
            break
        time.sleep(0.02)
    assert _rows(server_config.DB_PATH)[0]["calls"] == 1
    ledger.stop_background_flush(); assert not t1.is_alive()
