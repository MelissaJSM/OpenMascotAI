"""GET /api/usage(스펙 3차 §2-2) — today/month 집계·금액·단가 미설정 null·observe_guard 전달·서버 꺼짐 null.
날짜는 usage_routes._today를 고정해 매월 1일·자정 경계에 흔들리지 않게 한다."""
import os
import sqlite3

import pytest

import Core.manager.routes.usage as usage_routes
import Core.runtime.server_config as server_config
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

TODAY = "2026-09-15"
MONTH_FIRST = "2026-09-01"


@pytest.fixture(autouse=True)
def _fixed_today(monkeypatch):
    monkeypatch.setattr(usage_routes, "_today", lambda: TODAY)


def _seed(path, rows):
    from Core.db.sql_schema import ensure_schema
    c = sqlite3.connect(path)
    ensure_schema(c)
    c.executemany("INSERT INTO apiUsage(date,preset,model,purpose,prompt_tokens,completion_tokens,"
                  "cache_read_tokens,calls,updated_at) VALUES(?,?,?,?,?,?,?,?,'')", rows)
    c.commit()
    c.close()


def _client_with_db(tmp_path, monkeypatch, rows=None):
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    if rows is not None:
        _seed(path, rows)
    return c, path


def test_usage_today_and_month(tmp_path, monkeypatch):
    c, _ = _client_with_db(tmp_path, monkeypatch, [
        (TODAY, "anthropic", "claude-sonnet-5", "chat", 100, 20, 0, 2),
        (TODAY, "anthropic", "claude-sonnet-5", "observe", 1000, 50, 900, 5),
        (MONTH_FIRST, "openai", "gpt-5.2", "chat", 10, 5, 0, 1),
        ("2000-01-01", "openai", "gpt-5.2", "chat", 999, 999, 0, 9)])
    r = c.get("/api/usage?range=today").json()
    assert r["range"] == "today"
    assert r["totals"] == {"prompt_tokens": 1100, "completion_tokens": 70, "cache_read_tokens": 900,
                           "cache_write_tokens": 0, "calls": 7}
    assert {(x["model"], x["purpose"]) for x in r["rows"]} == {("claude-sonnet-5", "chat"), ("claude-sonnet-5", "observe")}
    assert r["cost"]["estimated_usd"] is None
    r = c.get("/api/usage?range=month").json()
    assert r["range"] == "month"
    assert r["totals"]["calls"] == 8 and r["observe_guard"] is None     # 메인 서버 꺼짐


def test_usage_cost_when_prices_set(tmp_path, monkeypatch):
    c, _ = _client_with_db(tmp_path, monkeypatch, [
        (TODAY, "anthropic", "claude-sonnet-5", "chat", 1_000_000, 100_000, 500_000, 1)])
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 3, "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": 0.3})
    r = c.get("/api/usage?range=today").json()
    assert r["cost"] == {"input_per_m": 3.0, "output_per_m": 15.0, "cache_per_m": 0.3,
                         "estimated_usd": pytest.approx(3 + 1.5 + 0.15)}
    assert r["rows"][0]["estimated_usd"] == pytest.approx(4.65)


def test_usage_cost_counts_cache_writes_at_125_percent_of_input_price(tmp_path, monkeypatch):
    """캐시 쓰기 토큰(보고서 D9)은 입력 단가 × 1.25로 더한다(Anthropic 5분 TTL 쓰기 과금)."""
    c, path = _client_with_db(tmp_path, monkeypatch, [])
    conn = sqlite3.connect(path)
    conn.execute("INSERT INTO apiUsage(date,preset,model,purpose,prompt_tokens,completion_tokens,cache_read_tokens,"
                 "cache_write_tokens,calls,updated_at) VALUES(?,?,?,?,?,?,?,?,?,'')",
                 (TODAY, "anthropic", "claude-sonnet-5", "jarvis", 1_000_000, 100_000, 0, 2_000_000, 1))
    conn.commit()
    conn.close()
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 3, "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": 0.3})
    r = c.get("/api/usage?range=today").json()
    assert r["totals"]["cache_write_tokens"] == 2_000_000
    assert r["rows"][0]["cache_write_tokens"] == 2_000_000
    assert r["cost"]["estimated_usd"] == pytest.approx(3 + 1.5 + 2 * 3 * 1.25)


def test_usage_old_table_without_cache_write_column_reads_as_zero(tmp_path, monkeypatch):
    """메인 서버가 아직 스키마를 보강하지 않은 구 apiUsage(쓰기 열 없음) — 읽기 전용이라 열을 만들지 않고 0으로 읽는다."""
    c, path = _client_with_db(tmp_path, monkeypatch)
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE apiUsage (date TEXT NOT NULL, preset TEXT NOT NULL, model TEXT NOT NULL, purpose TEXT NOT NULL, "
                 "prompt_tokens INTEGER NOT NULL DEFAULT 0, completion_tokens INTEGER NOT NULL DEFAULT 0, "
                 "cache_read_tokens INTEGER NOT NULL DEFAULT 0, calls INTEGER NOT NULL DEFAULT 0, updated_at TEXT)")
    conn.execute("INSERT INTO apiUsage VALUES (?,?,?,?,?,?,?,?,'')", (TODAY, "anthropic", "m", "chat", 10, 5, 0, 1))
    conn.commit()
    conn.close()
    r = c.get("/api/usage")
    assert r.status_code == 200
    assert r.json()["totals"] == {"prompt_tokens": 10, "completion_tokens": 5, "cache_read_tokens": 0,
                                  "cache_write_tokens": 0, "calls": 1}
    conn = sqlite3.connect(path)
    cols = {row[1] for row in conn.execute("PRAGMA table_info(apiUsage)")}
    conn.close()
    assert "cache_write_tokens" not in cols


def test_usage_cost_rounded_to_6_places(tmp_path, monkeypatch):
    c, _ = _client_with_db(tmp_path, monkeypatch, [(TODAY, "openai", "gpt-5.2", "chat", 1, 1, 0, 1)])
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 1.2345678, "API_PRICE_OUTPUT": 1, "API_PRICE_CACHE": 0})
    r = c.get("/api/usage").json()
    assert r["cost"]["estimated_usd"] == 0.000002        # (1.2345678 + 1) / 1e6 → 6자리 반올림


def test_usage_cache_price_missing_makes_cost_null(tmp_path, monkeypatch):
    """캐시 토큰이 있는데 캐시 단가가 0이면 금액을 추정하지 않는다(null) — 입력·출력 단가만으로 과소 추정하지 않는다.
    캐시 토큰이 0인 행은 캐시 단가 없이도 계산한다."""
    c, _ = _client_with_db(tmp_path, monkeypatch, [
        (TODAY, "anthropic", "claude-sonnet-5", "chat", 1_000_000, 100_000, 500_000, 1),
        (TODAY, "anthropic", "claude-sonnet-5", "observe", 1_000_000, 0, 0, 1)])
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 3, "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": 0})
    r = c.get("/api/usage?range=today").json()
    assert r["cost"]["estimated_usd"] is None
    by_purpose = {x["purpose"]: x["estimated_usd"] for x in r["rows"]}
    assert by_purpose["chat"] is None and by_purpose["observe"] == pytest.approx(3.0)


def test_usage_empty_db(tmp_path, monkeypatch):
    c, _ = _client_with_db(tmp_path, monkeypatch, [])
    r = c.get("/api/usage").json()
    assert r["rows"] == [] and r["totals"]["calls"] == 0 and r["cost"]["estimated_usd"] is None


def test_usage_missing_db_file_returns_empty_without_creating_it(tmp_path, monkeypatch):
    """첫 기동 전(DB 파일 없음) — 200 빈 결과, 파일을 만들지 않는다."""
    c, path = _client_with_db(tmp_path, monkeypatch)
    r = c.get("/api/usage")
    assert r.status_code == 200
    body = r.json()
    assert body["rows"] == [] and body["totals"] == {"prompt_tokens": 0, "completion_tokens": 0,
                                                     "cache_read_tokens": 0, "cache_write_tokens": 0, "calls": 0}
    assert body["cost"]["estimated_usd"] is None
    assert not os.path.exists(path)


def test_usage_old_db_without_table_returns_empty(tmp_path, monkeypatch):
    """구 DB(apiUsage 테이블 없음) — 500이 아니라 200 빈 결과. 읽기 전용이라 테이블도 만들지 않는다."""
    c, path = _client_with_db(tmp_path, monkeypatch)
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE other(x INTEGER)")
    conn.commit()
    conn.close()
    r = c.get("/api/usage?range=month")
    assert r.status_code == 200 and r.json()["rows"] == []
    conn = sqlite3.connect(path)
    tables = {row[0] for row in conn.execute("SELECT name FROM sqlite_master WHERE type='table'")}
    conn.close()
    assert tables == {"other"}


def test_usage_db_path_with_hash_and_percent(tmp_path, monkeypatch):
    """경로에 #·%가 있어도 읽기 전용 URI가 깨지지 않는다 — f"file:{path}"는 #에서 ?mode=ro가 잘리고 %가 디코딩돼
    엉뚱한 빈 DB를 만들거나 500이 났다. 집계가 정상이고 잔여 파일도 안 생겨야 한다."""
    c = make_client(tmp_path, monkeypatch)
    folder = tmp_path / "a#b%20c"
    folder.mkdir()
    path = str(folder / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    _seed(path, [(TODAY, "openai", "gpt-5.2", "chat", 10, 5, 0, 3)])
    r = c.get("/api/usage")
    assert r.status_code == 200 and r.json()["totals"]["calls"] == 3
    assert sorted(p.name for p in folder.iterdir()) == ["usage.db"]
    assert sorted(p.name for p in tmp_path.iterdir() if p.name.startswith("a")) == ["a#b%20c"]


def test_usage_db_error_500_detail_is_bare_reason(tmp_path, monkeypatch):
    """DB 오류 500 — detail은 사유만. "사용량 조회 실패: " 접두어는 웹 '기록·진단' 탭(tabs/logs/usage.js)이 붙인다(중복 방지)."""
    c = make_client(tmp_path, monkeypatch)

    def boom(*_a, **_k):
        raise sqlite3.OperationalError("disk I/O error")

    monkeypatch.setattr(usage_routes, "aggregate", boom)
    r = c.get("/api/usage")
    assert r.status_code == 500 and r.json() == {"detail": "disk I/O error"}


def test_usage_bad_range_400(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.get("/api/usage?range=year").status_code == 400


def test_usage_observe_guard_from_main_server(tmp_path, monkeypatch):
    """메인 서버가 살아 있으면 /hb/state의 observe_guard를 그대로 전달한다."""
    c, _ = _client_with_db(tmp_path, monkeypatch, [])
    snap = {"paused": True, "reason": "hourly_limit", "calls_last_hour": 20, "limit_per_hour": 20,
            "budget": 0, "used_today": 42}
    from Core.manager.managed_process import ManagedProcess
    monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))

    async def fake_fetch(url):
        assert url.endswith("/hb/state")
        return {"ok": True, "observe_guard": snap}
    monkeypatch.setattr(usage_routes, "_fetch_json", fake_fetch)
    r = c.get("/api/usage").json()
    assert r["observe_guard"] == snap
