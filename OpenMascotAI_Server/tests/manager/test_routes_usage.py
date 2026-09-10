"""GET /api/usage(스펙 3차 §2-2) — today/month 집계·금액·단가 미설정 null·observe_guard 전달·서버 꺼짐 null."""
import sqlite3
from datetime import date

import pytest

import Core.runtime.server_config as server_config
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


def _seed(path, rows):
    from Core.db.sql_schema import ensure_schema
    c = sqlite3.connect(path)
    ensure_schema(c)
    c.executemany("INSERT INTO apiUsage(date,preset,model,purpose,prompt_tokens,completion_tokens,"
                  "cache_read_tokens,calls,updated_at) VALUES(?,?,?,?,?,?,?,?,'')", rows)
    c.commit()
    c.close()


def test_usage_today_and_month(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    today = date.today().isoformat()
    first = today[:8] + "01"
    _seed(path, [(today, "anthropic", "claude-sonnet-5", "chat", 100, 20, 0, 2),
                 (today, "anthropic", "claude-sonnet-5", "observe", 1000, 50, 900, 5),
                 (first, "openai", "gpt-5.2", "chat", 10, 5, 0, 1),
                 ("2000-01-01", "openai", "gpt-5.2", "chat", 999, 999, 0, 9)])
    r = c.get("/api/usage?range=today").json()
    assert r["range"] == "today"
    assert r["totals"] == {"prompt_tokens": 1100, "completion_tokens": 70, "cache_read_tokens": 900, "calls": 7}
    assert {(x["model"], x["purpose"]) for x in r["rows"]} == {("claude-sonnet-5", "chat"), ("claude-sonnet-5", "observe")}
    assert r["cost"]["estimated_usd"] is None
    r = c.get("/api/usage?range=month").json()
    assert r["totals"]["calls"] == 8 and r["observe_guard"] is None     # 메인 서버 꺼짐


def test_usage_cost_when_prices_set(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    _seed(path, [(date.today().isoformat(), "anthropic", "claude-sonnet-5", "chat", 1_000_000, 100_000, 500_000, 1)])
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 3, "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": 0.3})
    r = c.get("/api/usage?range=today").json()
    assert r["cost"] == {"input_per_m": 3.0, "output_per_m": 15.0, "cache_per_m": 0.3,
                         "estimated_usd": pytest.approx(3 + 1.5 + 0.15)}
    assert r["rows"][0]["estimated_usd"] == pytest.approx(4.65)


def test_usage_cache_price_missing_makes_cost_null(tmp_path, monkeypatch):
    """캐시 토큰이 있는데 캐시 단가가 0이면 금액을 추정하지 않는다(null) — 입력·출력 단가만으로 과소 추정하지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    _seed(path, [(date.today().isoformat(), "anthropic", "claude-sonnet-5", "chat", 1_000_000, 100_000, 500_000, 1),
                 (date.today().isoformat(), "anthropic", "claude-sonnet-5", "observe", 1_000_000, 0, 0, 1)])
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 3, "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": 0})
    r = c.get("/api/usage?range=today").json()
    assert r["cost"]["estimated_usd"] is None
    by_purpose = {x["purpose"]: x["estimated_usd"] for x in r["rows"]}
    assert by_purpose["chat"] is None and by_purpose["observe"] == pytest.approx(3.0)


def test_usage_empty_db(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    _seed(path, [])
    r = c.get("/api/usage").json()
    assert r["rows"] == [] and r["totals"]["calls"] == 0 and r["cost"]["estimated_usd"] is None


def test_usage_bad_range_400(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.get("/api/usage?range=year").status_code == 400


def test_usage_observe_guard_from_main_server(tmp_path, monkeypatch):
    """메인 서버가 살아 있으면 /hb/state의 observe_guard를 그대로 전달한다."""
    import Core.manager.routes.usage as usage_routes
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db")
    monkeypatch.setattr(server_config, "DB_PATH", path)
    _seed(path, [])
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
