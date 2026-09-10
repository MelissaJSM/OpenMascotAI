# LLM API 모드 3차 구현 계획 — 사용량 집계·추정 비용·관찰 비용 가드

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** API 모드 사용량(토큰·호출)을 날짜·프리셋·모델·용도별로 DB에 집계하고, 관리 UI에 오늘/이달 표와 사용자 단가 기반 추정 금액을 보여주며, 관찰(리얼톡) LLM 호출에 시간당 상한·하루 토큰 예산을 건다. 로컬 모드는 무영향.

**Architecture:** 메인 서버의 `llm_handler._log_usage`가 API 모드에서 `Core/ai/usage_ledger`에 기록(메모리 누적 → 5초 flush → SQLite `apiUsage`). 관리 서버 `GET /api/usage`가 DB를 읽어 집계·금액을 계산하고 메인 서버 `/hb/state`의 관찰 가드 상태를 함께 싣는다. 관찰 가드는 `Core/server/observe_guard.py`가 프레임 게이트 직후에 집행. UI는 LLM 탭 API 화면(단가·가드 설정)과 모니터링 탭(사용량 카드).

**Tech Stack:** Python 3.13/FastAPI/SQLite/httpx(관리 서버 프로브), 바닐라 JS. 스펙: `docs/superpowers/specs/2026-09-10-llm-api-mode-phase3-design.md`.

**작업 규칙(공통)**: 작업 디렉터리 `OpenMascotAI_Server/`, 테스트 `venv\Scripts\python.exe -m pytest <경로> -q`(전체 현재 2290 passed, 1 skipped — 매 태스크 녹색). 커밋 한국어 + 트레일러 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>` / `Claude-Session: https://claude.ai/code/session_01KmRqruZ8mgxhYRpoQarNxq`. 관리 프로세스는 `Core.ai.llm_handler`·SDK를 import하지 않는다. 기존 테스트는 명시된 것만 수정.

**파일 구조**
```
Core/db/sql_schema.py                (수정) apiUsage 테이블·인덱스·serverSettings 컬럼 5개
Core/db/sql_settings.py              (수정) SAVE_COLUMNS·values
Core/runtime/server_config.py        (수정) API.PRICE_*·DAILY_TOKEN_BUDGET, LLM.OBSERVE_API_CALLS_PER_HOUR, 매핑
Core/ai/usage_ledger.py              (신규) 원장
Core/ai/llm_handler.py               (수정) _log_usage(obj, purpose) → ledger
Core/server/observe_guard.py         (신규) ObserveApiGuard
Core/server/handlers/observe.py      (수정) 게이트 직후 집행
Core/server/app.py                   (수정) /hb/state observe_guard·lifespan flush·ledger 스레드 시작
Core/manager/routes/usage.py         (신규) GET /api/usage
Core/manager/routes/__init__.py      (수정) 등록
Ui/web/js/tabs/llm/api_view.js       (수정) 단가·가드 카드
Ui/web/js/tabs/monitoring.js         (수정) API 사용량 카드
Ui/web/css/style.css                 (수정) 표 스타일 소량
tests/ai/test_usage_ledger.py, tests/server/test_observe_guard.py, tests/manager/test_routes_usage.py,
tests/runtime/test_server_config_api_mode.py(추가), tests/db/test_sql_filter.py(추가), tests/test_web_ui_static.py(추가)
```

---

### Task 1: 스키마·설정·원장·기록 훅

**Files:**
- Modify: `Core/db/sql_schema.py`(serverSettings 컬럼 5개, `apiUsage` 테이블, `_INDEX_SQL`), `Core/db/sql_settings.py`, `Core/runtime/server_config.py`, `Core/ai/llm_handler.py`(`_log_usage`와 호출 4곳)
- Create: `Core/ai/usage_ledger.py`
- Test: `tests/ai/test_usage_ledger.py`(신규), `tests/runtime/test_server_config_api_mode.py`(추가), `tests/db/test_sql_filter.py`(추가), `tests/ai/test_llm_handler_own_transport.py`(추가)

- [ ] **Step 1: 실패하는 테스트**

`tests/runtime/test_server_config_api_mode.py` 끝에:
```python
def test_phase3_keys_defaults_and_roundtrip():
    server_config._apply({})
    assert server_config.API.PRICE_INPUT == 0.0 and server_config.API.PRICE_OUTPUT == 0.0 and server_config.API.PRICE_CACHE == 0.0
    assert server_config.API.DAILY_TOKEN_BUDGET == 0 and server_config.LLM.OBSERVE_API_CALLS_PER_HOUR == 20
    server_config._apply({"API_PRICE_INPUT": "3", "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": "0.3",
                          "API_DAILY_TOKEN_BUDGET": "200000", "OBSERVE_API_CALLS_PER_HOUR": "0"})
    snap = server_config.snapshot()
    assert snap["API_PRICE_INPUT"] == 3.0 and snap["API_PRICE_OUTPUT"] == 15.0 and snap["API_PRICE_CACHE"] == 0.3
    assert snap["API_DAILY_TOKEN_BUDGET"] == 200000 and snap["OBSERVE_API_CALLS_PER_HOUR"] == 0
    server_config._apply(snap); assert server_config.snapshot() == snap
    server_config._apply({"API_PRICE_INPUT": "-1", "API_DAILY_TOKEN_BUDGET": "abc", "OBSERVE_API_CALLS_PER_HOUR": -5})
    assert server_config.API.PRICE_INPUT == 0.0 and server_config.API.DAILY_TOKEN_BUDGET == 0 and server_config.LLM.OBSERVE_API_CALLS_PER_HOUR == 0
```
(`tests/runtime/test_server_config.py`의 sentinel 표에는 `API_PRICE_*`를 `_FLOAT_KEYS`(있으면) 또는 `_TYPED_SENTINELS`에, `API_DAILY_TOKEN_BUDGET`·`OBSERVE_API_CALLS_PER_HOUR`를 `_INT_KEYS`에 추가 — 1차와 같은 패턴. 음수/비정수는 0으로 정규화되므로 sentinel은 양수 값을 쓴다.)

`tests/db/test_sql_filter.py` 끝에:
```python
def test_api_usage_table_and_unique_index(db):
    cur = db._cursor()
    cols = {r[1] for r in cur.execute("PRAGMA table_info(apiUsage)")}
    assert cols == {"date", "preset", "model", "purpose", "prompt_tokens", "completion_tokens", "cache_read_tokens", "calls", "updated_at"}
    idx = [r[1] for r in cur.execute("PRAGMA index_list(apiUsage)")]
    assert "idx_apiUsage_key" in idx
    cur.close(); db.close()


def test_settings_row_phase3_defaults(db):
    row = _settings_row(db)
    assert row["api_price_input"] == 0 and row["api_price_output"] == 0 and row["api_price_cache"] == 0
    assert row["api_daily_token_budget"] == 0 and row["observe_api_calls_per_hour"] == 20
```

`tests/ai/test_usage_ledger.py`(신규):
```python
"""사용량 원장(스펙 3차 §2-1) — 누적·flush upsert·오늘 합계·날짜 경계·리셋."""
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.ai import usage_ledger as ul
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
    assert ledger.today_total_tokens() == 11       # 날짜가 바뀌면 어제 DB 합계는 빠진다(메모리 항목은 자기 날짜로 기록됨)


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
    import time; time.sleep(0.3)
    assert _rows(server_config.DB_PATH)[0]["calls"] == 1
    ledger.stop_background_flush(); assert not t1.is_alive()
```

`tests/ai/test_llm_handler_own_transport.py` 끝에:
```python
def test_log_usage_records_to_ledger_in_api_mode(monkeypatch):
    from Core.ai import usage_ledger
    seen = []
    monkeypatch.setattr(usage_ledger, "record", lambda *a: seen.append(a))
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-sonnet-5"}); registry.reset()
    llm_handler._log_usage({"usage": {"prompt_tokens": 7, "completion_tokens": 3, "cache_read_input_tokens": 500}}, purpose="observe")
    assert seen == [("anthropic", "claude-sonnet-5", "observe", 7, 3, 500)]


def test_log_usage_does_not_record_in_local_mode(monkeypatch):
    from Core.ai import usage_ledger
    seen = []
    monkeypatch.setattr(usage_ledger, "record", lambda *a: seen.append(a))
    server_config._apply({"LLM_PROVIDER_MODE": "local"}); registry.reset()
    llm_handler._log_usage({"usage": {"prompt_tokens": 7, "completion_tokens": 3}}, purpose="chat")
    assert seen == []
```

- [ ] **Step 2: 실패 확인** — 위 4개 파일 실행 → ModuleNotFoundError/AttributeError/KeyError

- [ ] **Step 3: server_config** — `class API`에 `PRICE_INPUT: float = 0.0`, `PRICE_OUTPUT: float = 0.0`, `PRICE_CACHE: float = 0.0`(1M 토큰당 USD, 0=미설정), `DAILY_TOKEN_BUDGET: int = 0`(0=무제한); `class LLM`에 `OBSERVE_API_CALLS_PER_HOUR: int = 20`(0=무제한, API 모드 전용). 헬퍼 `_non_negative_float(value, default)`, `_non_negative_int(value, default)`(비수치·음수 → default). `DB_TO_APPLY` 5개: `api_price_input→API_PRICE_INPUT`, `api_price_output→API_PRICE_OUTPUT`, `api_price_cache→API_PRICE_CACHE`, `api_daily_token_budget→API_DAILY_TOKEN_BUDGET`, `observe_api_calls_per_hour→OBSERVE_API_CALLS_PER_HOUR`; `_apply`·`snapshot` 갱신. `tests/runtime/test_server_config.py` sentinel 표 갱신(Step 1 주석대로).

- [ ] **Step 4: 스키마·저장** — `sql_schema.py` serverSettings에 `api_price_input REAL NOT NULL DEFAULT 0`, `api_price_output REAL NOT NULL DEFAULT 0`, `api_price_cache REAL NOT NULL DEFAULT 0`, `api_daily_token_budget INTEGER NOT NULL DEFAULT 0`, `observe_api_calls_per_hour INTEGER NOT NULL DEFAULT 20`; 새 테이블:
```python
    # API 모드 사용량 원장(3차 스펙 §2-1) — (date, preset, model, purpose)별 누적. 재생성 가능하므로 백업 필수 아님.
    "apiUsage": {
        "columns": {
            "date": "TEXT NOT NULL",
            "preset": "TEXT NOT NULL",
            "model": "TEXT NOT NULL",
            "purpose": "TEXT NOT NULL",
            "prompt_tokens": "INTEGER NOT NULL DEFAULT 0",
            "completion_tokens": "INTEGER NOT NULL DEFAULT 0",
            "cache_read_tokens": "INTEGER NOT NULL DEFAULT 0",
            "calls": "INTEGER NOT NULL DEFAULT 0",
            "updated_at": "TEXT",
        },
    },
```
`_INDEX_SQL`에 `"CREATE UNIQUE INDEX IF NOT EXISTS idx_apiUsage_key ON apiUsage(date, preset, model, purpose)"`. `sql_settings.py` SAVE_COLUMNS·values에 5개 추가(`float(...)`, `int(...)`).

- [ ] **Step 5: 원장** — `Core/ai/usage_ledger.py`:
```python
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
import time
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
    """오늘 총 토큰(입력+출력+캐시) = DB 합계(캐시, flush 때 갱신) + 아직 flush 안 된 메모리 누적."""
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
        batch, _pending_snapshot = dict(_pending), None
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
                for f in row: row[f] += v[f]
        return 0
    with _lock:
        _db_today_cache = (today, total)
    return len(batch)


def _loop():
    while not _stop.wait(FLUSH_INTERVAL_SEC):
        flush()
    flush()


def start_background_flush() -> threading.Thread:
    global _thread
    if _thread is not None and _thread.is_alive():
        return _thread
    _stop.clear()
    _thread = threading.Thread(target=_loop, name="usage-ledger-flush", daemon=True)
    _thread.start()
    return _thread


def stop_background_flush(timeout: float = 2.0) -> None:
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
```

- [ ] **Step 6: llm_handler** — `_log_usage(obj, purpose="chat")`로 시그니처 변경; 로그 뒤에:
```python
        if not _provider().capabilities.count_tokens:       # API 모드만 원장에 기록(스펙 3차 §2-1)
            try:
                from Core.ai import usage_ledger
                usage_ledger.record(server_config.API.PRESET, _provider().model_name(), purpose,
                                    u.get("prompt_tokens"), u.get("completion_tokens"), cache)
            except Exception as e:      # noqa: BLE001 — 집계 실패가 응답을 막으면 안 된다
                print(f"⚠️ 사용량 기록 실패: {e}")
```
호출 4곳에 purpose 전달: `_call_llama_server` own_transport 분기 `purpose` 변수; chat 분기 `payload.get("_purpose", "chat")`; `_stream_llm_sse_deltas` own_transport 분기 `purpose`; SSE 분기 `payload.get("_purpose", "chat")`.

- [ ] **Step 7: 통과 확인** — 4개 테스트 파일 + `tests/db tests/runtime tests/ai -q` 전부 PASS; 전체 녹색.
- [ ] **Step 8: 커밋** — `feat(usage): 사용량 원장(apiUsage·5초 flush·오늘 합계) + 단가/예산/관찰 상한 설정 컬럼 + _log_usage 기록 훅`

---

### Task 2: 관찰 가드 + /hb/state + /api/usage 라우트

**Files:**
- Create: `Core/server/observe_guard.py`, `Core/manager/routes/usage.py`
- Modify: `Core/server/handlers/observe.py`(게이트 직후), `Core/server/app.py`(`/hb/state`, lifespan에서 ledger 스레드 시작/종료 flush), `Core/manager/routes/__init__.py`
- Test: `tests/server/test_observe_guard.py`, `tests/manager/test_routes_usage.py`, `tests/server/test_ws_observe.py`(통합 1건 추가 — 기존 픽스처 활용)

- [ ] **Step 1: 실패하는 테스트**

`tests/server/test_observe_guard.py`:
```python
"""관찰 비용 가드(스펙 3차 §3) — 시간당 슬라이딩 상한·하루 예산·0=무제한·로컬 무검사·로그 1회."""
import pytest

import Core.runtime.server_config as server_config
from Core.server.observe_guard import ObserveApiGuard


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot(); yield; server_config._apply(snap)


def _api(limit=20, budget=0):
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_MODEL": "m",
                          "OBSERVE_API_CALLS_PER_HOUR": limit, "API_DAILY_TOKEN_BUDGET": budget})


def test_local_mode_never_blocks():
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local", "OBSERVE_API_CALLS_PER_HOUR": 1})
    g = ObserveApiGuard(today_tokens=lambda: 10**9)
    for t in range(5):
        assert g.allow(now=float(t)) == (True, ""); g.note_call(now=float(t))


def test_hourly_sliding_limit():
    _api(limit=2)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    assert g.allow(0.0)[0]; g.note_call(0.0)
    assert g.allow(1.0)[0]; g.note_call(1.0)
    ok, reason = g.allow(2.0); assert not ok and reason == "hourly_limit"
    ok, _ = g.allow(3601.0); assert ok                      # 첫 호출이 창 밖으로 나감


def test_daily_budget():
    _api(limit=0, budget=1000)
    g = ObserveApiGuard(today_tokens=lambda: 999); assert g.allow(0.0)[0]
    g = ObserveApiGuard(today_tokens=lambda: 1000); assert g.allow(0.0) == (False, "daily_budget")


def test_zero_means_unlimited():
    _api(limit=0, budget=0)
    g = ObserveApiGuard(today_tokens=lambda: 10**9)
    for t in range(50):
        assert g.allow(float(t))[0]; g.note_call(float(t))


def test_log_once_per_reason_per_hour(capsys):
    _api(limit=1)
    g = ObserveApiGuard(today_tokens=lambda: 0)
    g.allow(0.0); g.note_call(0.0)
    for t in (1.0, 2.0, 3.0): g.allow(t)
    out = capsys.readouterr().out
    assert out.count("⏸️ 관찰 정지") == 1
    g.allow(3700.0)                                          # 창이 비어 재개
    assert "▶️ 관찰 재개" in capsys.readouterr().out


def test_snapshot_shape():
    _api(limit=20, budget=5000)
    g = ObserveApiGuard(today_tokens=lambda: 1234); g.note_call(0.0)
    s = g.snapshot(now=10.0)
    assert s == {"paused": False, "reason": "", "calls_last_hour": 1, "limit_per_hour": 20, "budget": 5000, "used_today": 1234}
```

`tests/manager/test_routes_usage.py`:
```python
"""GET /api/usage(스펙 3차 §2-2) — today/month 집계·금액·단가 미설정 null·observe_guard 전달·서버 꺼짐 null."""
import sqlite3
from datetime import date

import pytest

import Core.runtime.server_config as server_config
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


def _seed(path, rows):
    from Core.db.sql_schema import ensure_schema
    c = sqlite3.connect(path); ensure_schema(c)
    c.executemany("INSERT INTO apiUsage(date,preset,model,purpose,prompt_tokens,completion_tokens,cache_read_tokens,calls,updated_at) VALUES(?,?,?,?,?,?,?,?,'')", rows)
    c.commit(); c.close()


def test_usage_today_and_month(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db"); monkeypatch.setattr(server_config, "DB_PATH", path)
    today = date.today().isoformat(); first = today[:8] + "01"
    _seed(path, [(today, "anthropic", "claude-sonnet-5", "chat", 100, 20, 0, 2),
                 (today, "anthropic", "claude-sonnet-5", "observe", 1000, 50, 900, 5),
                 (first, "openai", "gpt-5.2", "chat", 10, 5, 0, 1),
                 ("2000-01-01", "openai", "gpt-5.2", "chat", 999, 999, 0, 9)])
    r = c.get("/api/usage?range=today").json()
    assert r["totals"] == {"prompt_tokens": 1100, "completion_tokens": 70, "cache_read_tokens": 900, "calls": 7}
    assert {(x["model"], x["purpose"]) for x in r["rows"]} == {("claude-sonnet-5", "chat"), ("claude-sonnet-5", "observe")}
    assert r["cost"]["estimated_usd"] is None
    r = c.get("/api/usage?range=month").json()
    assert r["totals"]["calls"] == 8 and r["observe_guard"] is None     # 메인 서버 꺼짐


def test_usage_cost_when_prices_set(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    path = str(tmp_path / "usage.db"); monkeypatch.setattr(server_config, "DB_PATH", path)
    _seed(path, [(date.today().isoformat(), "anthropic", "claude-sonnet-5", "chat", 1_000_000, 100_000, 500_000, 1)])
    server_config._apply({**server_config.snapshot(), "API_PRICE_INPUT": 3, "API_PRICE_OUTPUT": 15, "API_PRICE_CACHE": 0.3})
    r = c.get("/api/usage?range=today").json()
    assert r["cost"] == {"input_per_m": 3.0, "output_per_m": 15.0, "cache_per_m": 0.3, "estimated_usd": pytest.approx(3 + 1.5 + 0.15)}
    assert r["rows"][0]["estimated_usd"] == pytest.approx(4.65)


def test_usage_bad_range_400(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.get("/api/usage?range=year").status_code == 400
```

`tests/server/test_ws_observe.py` 끝에(기존 픽스처·헬퍼 이름은 파일을 읽고 맞춘다 — 관찰 1틱을 보내 `gated:` 응답을 받는 기존 테스트를 복제해 API 모드 + 상한 0회로 바꾼다):
```python
def test_observe_tick_blocked_by_api_guard(...existing fixtures...):
    """API 모드에서 가드가 막으면 LLM을 부르지 않고 gated:api_guard:hourly_limit로 끝난다."""
    # server_config._apply(api mode, OBSERVE_API_CALLS_PER_HOUR=1); 가드에 note_call 1회 선반영(observe 모듈의 가드 인스턴스 접근)
    # generate_llm_response를 monkeypatch해 호출되면 AssertionError
    # 틱 1회 → 응답 reason == "gated:api_guard:hourly_limit"
```

- [ ] **Step 2: 실패 확인** → ModuleNotFoundError/404

- [ ] **Step 3: 가드** — `Core/server/observe_guard.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/observe_guard.py
# 관찰 비용 가드(스펙 3차 §3) — API 모드에서만 관찰 LLM 호출을 시간당 상한·하루 토큰 예산으로 막는다.
# 프레임 게이트를 통과한 뒤, LLM 호출 직전에 allow()를 묻고 호출하면 note_call(). 막힌 틱은 조용히 버린다.
# 채팅·자비스·알림·기억 추출은 영향이 없다. 로그는 사유 전환 시 1회 + 같은 사유 시간당 1회.
# ──────────────────────────────────────────────────────────────────────────────
import time
from collections import deque
from typing import Callable, Optional, Tuple

import Core.runtime.server_config as server_config

WINDOW_SEC = 3600.0
LOG_REPEAT_SEC = 3600.0
REASON_TEXT = {"hourly_limit": "시간당 관찰 호출 상한 도달", "daily_budget": "오늘 토큰 예산 소진"}


class ObserveApiGuard:
    def __init__(self, today_tokens: Callable[[], int]):
        self._today_tokens = today_tokens
        self._calls: deque = deque()
        self._paused_reason = ""
        self._last_log_at: Optional[float] = None

    def _limits(self) -> Tuple[int, int]:
        return (int(getattr(server_config.LLM, "OBSERVE_API_CALLS_PER_HOUR", 20) or 0),
                int(getattr(server_config.API, "DAILY_TOKEN_BUDGET", 0) or 0))

    def _trim(self, now: float) -> None:
        while self._calls and now - self._calls[0] >= WINDOW_SEC:
            self._calls.popleft()

    def allow(self, now: Optional[float] = None) -> Tuple[bool, str]:
        if not server_config.is_api_mode():
            return True, ""
        now = time.monotonic() if now is None else now
        self._trim(now)
        limit, budget = self._limits()
        reason = ""
        if limit and len(self._calls) >= limit:
            reason = "hourly_limit"
        elif budget and self._today_tokens() >= budget:
            reason = "daily_budget"
        self._log_transition(reason, now)
        return (reason == ""), reason

    def note_call(self, now: Optional[float] = None) -> None:
        self._calls.append(time.monotonic() if now is None else now)

    def _log_transition(self, reason: str, now: float) -> None:
        if reason:
            if reason != self._paused_reason or self._last_log_at is None or now - self._last_log_at >= LOG_REPEAT_SEC:
                limit, budget = self._limits()
                detail = f"{limit}회" if reason == "hourly_limit" else f"{self._today_tokens():,} / {budget:,} 토큰"
                print(f"⏸️ 관찰 정지: {REASON_TEXT[reason]} ({detail}) — 채팅·자비스는 계속 됩니다")
                self._last_log_at = now
            self._paused_reason = reason
        elif self._paused_reason:
            print("▶️ 관찰 재개")
            self._paused_reason = ""
            self._last_log_at = None

    def snapshot(self, now: Optional[float] = None) -> dict:
        now = time.monotonic() if now is None else now
        self._trim(now)
        limit, budget = self._limits()
        return {"paused": bool(self._paused_reason), "reason": self._paused_reason,
                "calls_last_hour": len(self._calls), "limit_per_hour": limit,
                "budget": budget, "used_today": int(self._today_tokens())}
```

- [ ] **Step 4: 관찰 핸들러** — `Core/server/handlers/observe.py` 모듈 상단에 `from Core.server.observe_guard import ObserveApiGuard`, `from Core.ai import usage_ledger`, 모듈 전역 `API_GUARD = ObserveApiGuard(usage_ledger.today_total_tokens)`. `if not decision.passed: … return` 바로 뒤에:
```python
        # [API 모드 비용 가드] 시간당 호출 상한·하루 토큰 예산(스펙 3차 §3-2) — 막힌 틱은 조용히 버린다
        ok, guard_reason = API_GUARD.allow()
        if not ok:
            await reply_noop(f"gated:api_guard:{guard_reason}")
            return
        API_GUARD.note_call()
```

- [ ] **Step 5: app.py** — `/hb/state` 응답에 `"observe_guard": observe_handler.API_GUARD.snapshot()`(핸들러 모듈 import 이름은 파일에서 확인). lifespan: 기동 시 `usage_ledger.start_background_flush()`(API 모드일 때만), 종료 시 `usage_ledger.stop_background_flush()`(내부에서 마지막 flush).

- [ ] **Step 6: 라우트** — `Core/manager/routes/usage.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/usage.py
# GET /api/usage?range=today|month — apiUsage 집계 + 단가 기반 추정 금액 + 메인 서버 관찰 가드 상태(스펙 3차 §2-2).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sqlite3
from datetime import date

from fastapi import APIRouter, HTTPException

import Core.runtime.server_config as server_config
from Core.manager.context import ManagerContext
from Core.runtime.process_utils import probe_host


def _cost_for(prompt: int, completion: int, cache: int, prices) -> float | None:
    pi, po, pc = prices
    if pi <= 0 or po <= 0 or (cache > 0 and pc <= 0):
        return None
    return (prompt * pi + completion * po + cache * pc) / 1_000_000


def aggregate(db_path: str, since: str, prices) -> dict:
    conn = sqlite3.connect(db_path); conn.row_factory = sqlite3.Row
    try:
        rows = [dict(r) for r in conn.execute(
            "SELECT preset, model, purpose, SUM(prompt_tokens) AS prompt_tokens, SUM(completion_tokens) AS completion_tokens, "
            "SUM(cache_read_tokens) AS cache_read_tokens, SUM(calls) AS calls FROM apiUsage WHERE date >= ? "
            "GROUP BY preset, model, purpose ORDER BY preset, model, purpose", (since,))]
    finally:
        conn.close()
    totals = {k: sum(int(r[k] or 0) for r in rows) for k in ("prompt_tokens", "completion_tokens", "cache_read_tokens", "calls")}
    for r in rows:
        r["estimated_usd"] = _cost_for(int(r["prompt_tokens"] or 0), int(r["completion_tokens"] or 0), int(r["cache_read_tokens"] or 0), prices)
    total_cost = _cost_for(totals["prompt_tokens"], totals["completion_tokens"], totals["cache_read_tokens"], prices) if rows else None
    return {"rows": rows, "totals": totals,
            "cost": {"input_per_m": prices[0], "output_per_m": prices[1], "cache_per_m": prices[2], "estimated_usd": total_cost}}


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/usage")
    async def get_usage(range: str = "today"):
        if range not in ("today", "month"):
            raise HTTPException(400, "range는 today 또는 month")
        today = date.today().isoformat()
        since = today if range == "today" else today[:8] + "01"
        prices = (float(server_config.API.PRICE_INPUT or 0), float(server_config.API.PRICE_OUTPUT or 0), float(server_config.API.PRICE_CACHE or 0))
        try:
            data = await asyncio.to_thread(aggregate, server_config.DB_PATH, since, prices)
        except sqlite3.Error as e:
            raise HTTPException(500, f"사용량 조회 실패: {e}")
        guard = None
        if ctx.supervisor.procs["main"].alive:
            import httpx
            url = f"http://{probe_host(server_config.PORTS.MAIN_SERVER_HOST)}:{server_config.PORTS.MAIN_SERVER_PORT}/hb/state"
            try:
                async with httpx.AsyncClient(timeout=1.0) as client:
                    r = await client.get(url)
                    if r.status_code == 200:
                        guard = r.json().get("observe_guard")
            except Exception:
                guard = None
        return {"range": range, **data, "observe_guard": guard}

    return router
```
`routes/__init__.py`에 `usage` 등록.

- [ ] **Step 7: 통과 확인** — 3개 테스트 파일 + `tests/server tests/manager -q` PASS; 전체 녹색.
- [ ] **Step 8: 커밋** — `feat(api-mode): 관찰 비용 가드(시간당 상한·하루 예산, 게이트 직후 집행) + /hb/state 상태 + GET /api/usage 집계·추정 금액`

---

### Task 3: UI — 단가·가드 설정 카드, 모니터링 사용량 카드

**Files:**
- Modify: `Ui/web/js/tabs/llm/api_view.js`, `Ui/web/js/tabs/monitoring.js`, `Ui/web/css/style.css`, `tests/test_web_ui_static.py`

- [ ] **Step 1: 정적 계약 테스트 추가** — `tests/test_web_ui_static.py`에 api_view.js가 `api-price-input`·`api-price-output`·`api-price-cache`·`api-observe-calls`·`api-daily-budget`·`API_PRICE_INPUT`·`OBSERVE_API_CALLS_PER_HOUR`·`API_DAILY_TOKEN_BUDGET`를, monitoring.js가 `mon-usage`·`/api/usage`·`usage_range`를 포함한다는 assert.

- [ ] **Step 2: api_view.js**
  - 모델 카드 아래 새 카드 "단가(선택)": 숫자 입력 3개(`api-price-input`·`api-price-output`·`api-price-cache`, step 0.01, min 0), 안내 "현재 모델의 1M 토큰당 USD. 모델을 바꾸면 다시 입력하세요. 비어 있으면 사용량 카드에 토큰만 표시됩니다."
  - 새 카드 "관찰 비용 가드": `api-observe-calls`(정수, 기본 20, 0=무제한), `api-daily-budget`(정수, 기본 0=무제한), 안내 "관찰(리얼톡) LLM 호출만 제한합니다. 넘으면 관찰만 멈추고 채팅·자비스는 계속됩니다. 설정 적용 후 반영."
  - `apply(data)`: `API_PRICE_*`·`OBSERVE_API_CALLS_PER_HOUR`·`API_DAILY_TOKEN_BUDGET` 반영; `collect()`: 5개 키 반환(빈 칸 → 0).
- [ ] **Step 3: monitoring.js** — GPU 카드 뒤에 `<div class="card" id="mon-usage" hidden>` 카드: 머리 "API 사용량" + 토글 버튼 2개(오늘/이달, `data-range`), 표 `<table id="mon-usage-table">`(열: 모델 · 입력 · 출력 · 캐시 · 호출 · 추정), 총합 행, 하단 `<div id="mon-usage-guard" class="muted">`. 동작: `applyStatus`에서 `s.provider_mode === "api"`면 카드 표시 + 즉시 `refreshUsage()`; 30초 setInterval(카드 보일 때만 호출); 토글 클릭 시 재조회. `refreshUsage()`는 `api.get("/api/usage?range=…")` → 행을 `createElement`로 그린다(문자열 삽입 금지, 모델명은 서버 값). 금액은 `estimated_usd == null`이면 "단가 미설정". 가드 줄: `observe_guard`가 null이면 "서버 꺼짐", paused면 `⏸️ 관찰 정지 — {사유 한글}`, 아니면 `관찰 정상 · 최근 1시간 {calls}/{limit||'∞'}회 · 오늘 {used:,}/{budget||'∞'} 토큰`. 용도별 펼침: 모델 행 클릭 시 그 모델의 purpose 행들을 접었다 펼친다(단순 `hidden` 토글).
- [ ] **Step 4: style.css** — `#mon-usage table { width:100%; border-collapse: collapse } #mon-usage td, th { padding: 2px 6px; text-align: right } #mon-usage td:first-child, th:first-child { text-align: left }`.
- [ ] **Step 5: 확인** — `tests/test_web_ui_static.py` PASS; 헤드리스 점검 스크립트(`scratchpad/e2e_mode.py`)가 있으면 사용량 카드 표시·토글 시나리오 3개 추가해 실행(가짜 apiUsage 행 시드).
- [ ] **Step 6: 커밋** — `feat(ui): API 단가·관찰 가드 설정 카드 + 모니터링 API 사용량 카드(오늘/이달·모델별·추정 금액·가드 상태)`

---

### Task 4: 문서·최종 검증

- [ ] 스펙 §6 구현 결과(커밋·테스트 수·헤드리스 결과) 추가; README API 모드 절에 "사용량·비용" 두 문장; 전체 스위트 녹색; 커밋 `docs(api-mode): 3차 구현 결과·README`. 사용자 실측 체크리스트(스펙 §5) 안내.

## 자체 점검
- 스펙 커버리지: §2-1 원장(Task 1), §2-2 라우트(Task 2), §2-3 단가(Task 1·3), §2-4 카드(Task 3), §3 가드·상태(Task 2·3), §4 테스트(각 태스크), §5 실측(Task 4).
- 이름 일관성: `usage_ledger.record/today_total_tokens/flush/start_background_flush/stop_background_flush/reset_for_tests/_today`, `ObserveApiGuard.allow/note_call/snapshot`, `API_GUARD`, `/api/usage` 응답 키 `rows/totals/cost/observe_guard`, 설정 키 5개 — 태스크 간 동일.
- 플레이스홀더: Task 2 Step 1의 통합 테스트는 기존 픽스처 이름을 파일에서 맞추라고 명시(코드 골격 제공).
