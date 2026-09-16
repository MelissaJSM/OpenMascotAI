# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_indexes.py
# query_logs가 쓰는 ORDER BY(userTime DESC, id DESC)에 맞는 인덱스가 스키마에 있고,
# 쿼리 플래너가 실제로 그 인덱스를 타는지(정렬을 위한 임시 B-TREE를 만들지 않는지) 확인한다.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    d = DatabaseManager()
    assert d.connect() is True
    d.close()
    return d


def test_idx_logs_userTime_exists(db):
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        names = {r[0] for r in conn.execute(
            "SELECT name FROM sqlite_master WHERE type='index'")}
        assert "idx_logs_userTime" in names
    finally:
        conn.close()


def test_query_logs_order_by_uses_index(db):
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        plan = conn.execute(
            "EXPLAIN QUERY PLAN SELECT id, user, assistant, emotion, userTime, assistantTime "
            "FROM logs ORDER BY userTime DESC, id DESC LIMIT ? OFFSET ?",
            (10, 0),
        ).fetchall()
        detail = " | ".join(row[-1] for row in plan)
        assert "idx_logs_userTime" in detail
        assert "TEMP B-TREE" not in detail.upper()
    finally:
        conn.close()
