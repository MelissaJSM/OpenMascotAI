# 대화 세션 1부(서버) 구현 계획 (2026-10-08)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-10-08-chat-sessions-design.md`의 서버 쪽(§3 데이터 모델, §4 서버 동작, §5 프로토콜, §7의 서버 몫·§9 호환·§10 서버 테스트)을 구현한다. 클라이언트·웹 UI·설명서는 2부 계획에서 한다.

**Architecture:** `logs.sessionId` + `sessions` 표 + `memoryState.current_session_id`. DB 메서드는 세션 id를 키워드 인자로 받되 `None`이면 "현재 세션"(`_ensure_current_session`)이다. 히스토리 읽기(`fetch_chat_context`)가 쓴 세션 id를 `view_info["session_id"]`로 턴에 돌려주고, 턴은 그 id로 `record_log`한다. 세션 op는 WS 핸들러(`handlers/sessions.py`)와 관리 라우트(`routes/sessions.py`)가 같은 서비스(`memory/session_service.py`)를 부른다.

**Tech Stack:** Python 3.13(conda `projectLucia`), SQLite(WAL), FastAPI, pytest. 테스트 실행은 `OpenMascotAI_Server/`에서 `python -m pytest <path> -q`.

---

## 0. 공통 규칙

- 작업 디렉터리: 서버 코드는 `OpenMascotAI_Server/`, 저장소 루트는 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`. pytest는 `OpenMascotAI_Server/`에서 돌린다(`tests/conftest.py`가 DB_PATH를 tmp로 격리한다).
- 새 모듈 머리글은 저장소 관례(한국어 설명 + `EN:` 요약 줄)를 따른다. 새 공개 함수·메서드는 docstring을 단다.
- 화면에 보이는 한국어 문구는 `Core/runtime/ui_text.py`의 `ui_str`(고정)·`ui_text`(값이 끼는 문구)로 만든다(서버 CLAUDE.md 4항). **새 모듈**에서 화면에 안 보이는 한국어 리터럴(`print`·`logger.*`·`f"..."`)이 있는 줄은 전부 같은 줄 끝에 `# loc-ignore`를 단다(허용 목록에 없는 새 파일은 스캐너가 그대로 본다). 기존 파일에 새로 넣는 `print`/`logger` 줄도 같다. Task 9의 `violations` 검사로 확인한다.
- DB 메서드 실패는 예외 대신 `None`/`False`/`[]`(기존 관례). 서비스 실패는 `{ok: False, error[, error_i18n]}`.
- 커밋 메시지는 `feat(server): …`/`test(server): …`/`docs(spec): …` 꼴 + 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`.
- 글래스·홀로그램 폴더, `data/`, `Lib/`는 건드리지 않는다.

**스펙과 다르게 가는 네 가지(확인된 코드 사실 때문. Task 0이 스펙에 적는다)**

1. 세션 op는 "즉시 처리"가 아니라 로그 op처럼 `ws_loop.HANDLERS`(연결 큐)로 배선한다. 리더(`_reader`)가 즉답하는 op는 `ping`·`monitoring`·`tool_result`·`chat_cancel`뿐이고 `log_query`도 큐를 거친다. 턴이 돌 때 잠깐 기다리는 것은 로그 창 조회와 같다.
2. `Core/manager/db_backup._REQUIRED_TABLES`에 `sessions`를 넣지 않는다. 그 목록은 **가져오기(복원) 때 존재를 요구**하는 표라, 넣으면 세션 이전의 백업을 복원할 수 없다. 복원 뒤 `ensure_schema`가 표를 만들고 이관한다.
3. `apply_fact_patch`의 출처 로그 존재 가드는 CAS 모드(`expected_watermark`가 주어진 추출기 경로)에서만 돈다. 테스트·기억 도구(`fact_tools`)는 로그 없이 `source_log_ids`를 넣거나 빈 목록을 넘긴다.
4. 로그 세션 인덱스는 `idx_logs_session ON logs(sessionId, userTime DESC, id DESC)`로 만든다 — `query_logs`가 세션 조건과 최신순 정렬을 한 인덱스로 받는다(임시 B-TREE 없음).

## 1. 파일 구조

| 파일 | 책임 |
|---|---|
| `Core/db/sql_schema.py` (수정) | `sessions` 표·`logs.sessionId`·`memoryState.current_session_id`·인덱스·시드·`window_start_log_id` DROP·`_migrate_sessions` |
| `Core/db/sql_sessions.py` (신규) | `SessionsMixin` — `_ensure_current_session`·`session_exists`·`logs_exist`·`list_sessions`·`switch_session`·`rename_session`·`delete_session` |
| `Core/db/sql.py` (수정) | `fetch_memory_state`·`update_memory_window_start`·`start_new_conversation`·`fetch_logs_after`·`insert_log`·`get_log`·`query_logs`·`fetch_logs_for_export`·`delete_all_logs`의 세션화 |
| `Core/db/sql_memory.py` (수정) | `fetch_logs_for_extraction`에 `sessionId`, `fetch_log_before(log_id, session_id)`, `apply_fact_patch` 출처 가드 |
| `Core/memory/facts.py` (수정) | `select_visible_facts(window_log_ids)`, `fetch_chat_context` 세션 고정·뷰 키·`view_info["session_id"]` |
| `Core/memory/extract.py` (수정) | 배치를 세션이 바뀌는 지점에서 자름, lead-in 세션 한정, 근거 로그 삭제 시 패치 폐기 |
| `Core/memory/session_service.py` (신규) | 제목 규칙(`auto_title`·`clean_title`)과 세션 서비스 5종 |
| `Core/memory/service.py` (수정) | `list_facts` 세션 창 기준 visible·`current_session_id`, `start_new_conversation` → `session_service.new_session` |
| `Core/server/handlers/common.py` (수정) | `record_log(..., session_id=None)` + 자동 제목 힌트 |
| `Core/server/handlers/chat.py`·`chat_support.py`·`Core/jarvis/turn.py` (수정) | 턴 시작 세션을 `record_log`까지 전달 |
| `Core/server/handlers/sessions.py` (신규) | WS op `session_list/switch/rename/delete` |
| `Core/server/handlers/logs.py`·`conversation.py`·`ws_loop.py` (수정) | `log_query_result.session_id`, `new_conversation_result.session_id/created`, 배선 |
| `Core/manager/routes/sessions.py` (신규), `routes/__init__.py`·`routes/export.py`·`chat_export.py`·`db_service.py` (수정) | HTTP 라우트·내보내기 세션 필터·DB 브라우저 안내 |
| `Ui/web/i18n/en.json` (수정) | 새 `ui_str`/`ui_text` 문구의 영어 |
| 테스트 | `tests/db/test_sql_sessions.py`(신규), `tests/memory/test_sessions_memory.py`(신규), `tests/memory/test_session_service.py`(신규), `tests/server/test_ws_sessions.py`(신규), `tests/manager/test_routes_sessions.py`(신규) + 기존 테스트 갱신(각 Task에 명시) |

---

### Task 0: 스펙 보정(코드 사실 반영)

**Files:**
- Modify: `docs/superpowers/specs/2026-10-08-chat-sessions-design.md`

- [ ] **Step 1: §2 결정표의 "세션 전환 처리" 행을 바꾼다**

찾을 글:
```
| 세션 전환 처리 | 즉시(연결 큐를 거치지 않음). 진행 중 턴은 시작 때 세션에 기록 | 턴은 시작 때 세션을 들고 끝까지 간다(§4-2) |
```
바꿀 글:
```
| 세션 전환 처리 | 로그 op와 같은 배선(`ws_loop.HANDLERS`, 연결 큐). 진행 중 턴은 시작 때 세션에 기록 | 리더가 즉답하는 op는 ping·monitoring·tool_result·chat_cancel뿐이고 `log_query`도 큐를 거친다(2026-10-08 코드 확인). 턴은 시작 때 세션을 들고 끝까지 간다(§4-2) |
```

- [ ] **Step 2: §4-2 마지막 글머리를 바꾼다**

찾을 글:
```
- 세션 전환·이름·삭제·목록 op는 로그 op처럼 **즉시** 처리한다(연결 큐를 거치지 않는다). `new_conversation`은 지금처럼
  큐를 거쳐 진행 중 턴 뒤에 처리한다(기존 테스트·클라 대기 로직 유지).
```
바꿀 글:
```
- 세션 전환·이름·삭제·목록 op는 로그 op와 같은 배선이다(`ws_loop.HANDLERS` — 연결 큐를 거치므로 진행 중 턴 뒤에 처리된다.
  리더가 즉답하는 op는 ping·monitoring·tool_result·chat_cancel뿐이다). `new_conversation`도 지금처럼 큐를 거친다.
```

- [ ] **Step 3: §3-2 표의 백업 행과 §4-4 가드 문단을 바꾼다**

찾을 글:
```
| 백업 | `Core/manager/db_backup.py`의 `_REQUIRED_TABLES`에 `sessions` 추가 |
```
바꿀 글:
```
| 백업 | `Core/manager/db_backup.py`의 `_REQUIRED_TABLES`에는 넣지 **않는다** — 그 목록은 복원 때 존재를 요구하는 표라 넣으면 세션 이전 백업을 복원할 수 없다. 복원 뒤 `ensure_schema`가 표를 만들고 이관한다 |
```
찾을 글:
```
**추출 중 세션 삭제 가드.** `apply_fact_patch`는 출처를 넣기 전에 `source_log_ids`가 전부 `logs`에 아직 있는지 확인하고
(`SELECT COUNT(*) FROM logs WHERE id IN (...)`), 하나라도 없으면 롤백·False.
```
바꿀 글:
```
**추출 중 세션 삭제 가드.** `apply_fact_patch`는 CAS 모드(`expected_watermark`가 주어진 추출기 경로)에서 출처를 넣기 전에
`source_log_ids`가 전부 `logs`에 아직 있는지 확인하고(`SELECT COUNT(*) FROM logs WHERE id IN (...)`), 하나라도 없으면 롤백·False.
`expected_watermark=None`(테스트·기억 도구 — 빈 출처)이면 검사하지 않는다.
```

- [ ] **Step 4: §3-2 표의 logs 행 인덱스 이름을 바꾼다**

찾을 글: `인덱스 \`idx_logs_session ON logs(sessionId, id)\` 추가(\`_INDEX_SQL\`)`
바꿀 글: `인덱스 \`idx_logs_session ON logs(sessionId, userTime DESC, id DESC)\` 추가(\`_INDEX_SQL\`) — \`query_logs\`의 세션 조건과 최신순 정렬을 한 인덱스로 받는다`

- [ ] **Step 5: 커밋**

```bash
git add docs/superpowers/specs/2026-10-08-chat-sessions-design.md
git commit -m "docs(spec): 대화 세션 — 세션 op 큐 배선·백업 필수 표 제외·출처 가드 CAS 한정·세션 인덱스 열 (코드 확인 반영)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---

### Task 1: 스키마 — `sessions` 표·`logs.sessionId`·현재 세션 포인터·이관

**Files:**
- Modify: `OpenMascotAI_Server/Core/db/sql_schema.py`
- Modify: `OpenMascotAI_Server/tests/db/test_sql_register.py`
- Test: `OpenMascotAI_Server/tests/db/test_sql_sessions.py` (신규)

- [ ] **Step 1: 실패 테스트 — 스키마·이관**

`OpenMascotAI_Server/tests/db/test_sql_sessions.py`를 새로 만든다:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_sessions.py
# 대화 세션(스펙 2026-10-08 chat-sessions §3·§4-1) — sessions 표·logs.sessionId·현재 세션 포인터·이관·SessionsMixin·
# 세션화된 로그 메서드(실SQLite 왕복).
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db import sql_schema
from Core.db.sql import DatabaseManager
from Core.db.sql_schema import ensure_schema


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _raw():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn


def _legacy_db(path, logs=3, window_start=2):
    """세션 이전(2026-10-07까지) 모양의 DB — memoryState.window_start_log_id가 있고 sessions·sessionId가 없다."""
    conn = sqlite3.connect(path)
    conn.execute("CREATE TABLE logs (id INTEGER PRIMARY KEY AUTOINCREMENT, user TEXT NOT NULL, assistant TEXT NOT NULL, "
                 "emotion TEXT, userTime TEXT, assistantTime TEXT, toolTurn TEXT)")
    conn.execute("CREATE TABLE memoryState (id INTEGER PRIMARY KEY, window_start_log_id INTEGER DEFAULT 0, "
                 "last_fact_log_id INTEGER DEFAULT 0, user_note TEXT DEFAULT '', updated_at TEXT)")
    conn.execute("INSERT INTO memoryState (id, window_start_log_id, last_fact_log_id) VALUES (1, ?, 1)", (window_start,))
    for i in range(1, logs + 1):
        conn.execute("INSERT INTO logs (user, assistant, emotion, userTime, assistantTime) VALUES (?, ?, 'neutral', ?, ?)",
                     (f"u{i}", f"a{i}", f"2026-10-0{i} 10:00:00", f"2026-10-0{i} 10:00:05"))
    conn.commit()
    return conn


# ── 스키마 ───────────────────────────────────────────────────────────────────

def test_schema_has_sessions_table_session_column_and_pointer(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    report = ensure_schema(conn)
    assert "sessions" in report["created"]
    assert {r[1] for r in conn.execute("PRAGMA table_info(sessions)")} == {
        "id", "title", "created_at", "updated_at", "window_start_log_id"}
    assert "sessionId" in {r[1] for r in conn.execute("PRAGMA table_info(logs)")}
    cols = {r[1] for r in conn.execute("PRAGMA table_info(memoryState)")}
    assert "current_session_id" in cols and "window_start_log_id" not in cols
    names = {r[0] for r in conn.execute("SELECT name FROM sqlite_master WHERE type='index'")}
    assert "idx_logs_session" in names
    assert ensure_schema(conn)["created"] == []          # 멱등


def test_new_db_starts_with_one_empty_current_session(tmp_path):
    """새 DB에도 현재 세션은 항상 있다 — 세션 1, 로그 0건, 경계 0."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    assert conn.execute("SELECT id, title, window_start_log_id FROM sessions").fetchall() == [(1, "", 0)]
    assert conn.execute("SELECT current_session_id FROM memoryState WHERE id = 1").fetchone()[0] == 1


def test_legacy_db_is_migrated_into_one_session_keeping_the_boundary(tmp_path):
    """세션 이전 DB: 로그 전부 → 세션 1, 전역 경계(2) → 세션 1의 경계, 옛 컬럼 DROP, 현재 세션 = 1, 워터마크 그대로."""
    conn = _legacy_db(tmp_path / "old.db", logs=3, window_start=2)
    report = ensure_schema(conn)
    assert report["dropped"]["memoryState"] == ["window_start_log_id"]
    assert any("대화 세션 이관" in m and "3건" in m for m in report["migrated"])
    assert conn.execute("SELECT id, window_start_log_id, created_at, updated_at FROM sessions").fetchall() == [
        (1, 2, "2026-10-01 10:00:00", "2026-10-03 10:00:05")]
    assert conn.execute("SELECT COUNT(*) FROM logs WHERE sessionId = 1").fetchone()[0] == 3
    assert conn.execute("SELECT current_session_id, last_fact_log_id FROM memoryState WHERE id = 1").fetchone() == (1, 1)
    # 다시 돌려도 아무것도 바뀌지 않는다
    again = ensure_schema(conn)
    assert again["migrated"] == [] and again["dropped"] == {}
    assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1


def test_migration_fills_only_null_session_rows(tmp_path):
    """세션이 이미 있는 DB에 sessionId가 NULL인 행이 생겼어도(수동 편집 등) 가장 최근 세션으로 채운다. 세션을 더 만들지 않는다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("INSERT INTO logs (user, assistant, emotion) VALUES ('u', 'a', 'neutral')")   # sessionId NULL
    conn.commit()
    ensure_schema(conn)
    assert conn.execute("SELECT sessionId FROM logs").fetchall() == [(1,)]
    assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1
```

- [ ] **Step 2: 실패 확인**

Run: `cd OpenMascotAI_Server && python -m pytest tests/db/test_sql_sessions.py -q`
Expected: 4 failed (`sessions` 없음 / `current_session_id` 없음 / KeyError 등).

- [ ] **Step 3: 스키마 구현**

`Core/db/sql_schema.py`:

(a) `EXPECTED_SCHEMA["logs"]["columns"]`의 `"toolTurn": "TEXT",` 다음에 추가:
```python
            # 대화 세션(스펙 2026-10-08 chat-sessions §3) — 모든 행이 세션 하나에 속한다(이관 뒤 NULL 없음). 기록 시점의 현재
            # 세션 또는 턴이 시작 때 받은 세션(record_log session_id).
            "sessionId": "INTEGER",
```

(b) `memoryState` 표를 아래로 바꾼다(`window_start_log_id` 삭제, `current_session_id` 추가):
```python
    "memoryState": {
        "columns": {
            "id": "INTEGER PRIMARY KEY",
            "last_fact_log_id": "INTEGER DEFAULT 0",   # 사실 추출 워터마크 — 이 id까지 추출 검토 완료(2026-09-03)
            "user_note": "TEXT DEFAULT ''",   # 사용자가 직접 남긴 기억(스펙 2026-09-03 user-note) — 로그·사실 삭제와 무관
            "updated_at": "TEXT",
            # 지금 열려 있는 대화 세션(스펙 2026-10-08 chat-sessions §3-2) — 서버 전역 하나(기기 한 번에 하나 전제).
            # 대화 맥락 경계(window_start_log_id)는 세션마다 하나씩 sessions 표로 옮겼다.
            "current_session_id": "INTEGER DEFAULT 0",
        },
    },
    # 대화 세션(스펙 2026-10-08 chat-sessions §3-1) — 로그 창 왼쪽 목록의 한 줄. title은 비어 있으면 첫 사용자 말로 자동
    # (insert_log title_hint), updated_at은 마지막 로그 기록 때(목록 정렬 기준), window_start_log_id는 그 세션의 대화 맥락 경계.
    "sessions": {
        "columns": {
            "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
            "title": "TEXT NOT NULL DEFAULT ''",
            "created_at": "TEXT",
            "updated_at": "TEXT",
            "window_start_log_id": "INTEGER NOT NULL DEFAULT 0",
        },
    },
```

(c) `REMOVED_COLUMNS["memoryState"]`를 `("summary", "last_summary_log_id", "window_start_log_id")`로 바꾸고 주석 한 줄 추가:
```python
    # 대화 세션(2026-10-08): 전역 경계 window_start_log_id는 sessions.window_start_log_id로 옮긴 뒤 DROP(_migrate_sessions)
```

(d) `_SEED_SQL`의 memoryState 줄을 바꾼다:
```python
    "INSERT OR IGNORE INTO memoryState (id, last_fact_log_id, current_session_id) VALUES (1, 0, 0)",
```

(e) `_INDEX_SQL`에 추가:
```python
    # 세션 안 최신순 조회(query_logs: WHERE sessionId = ? ORDER BY userTime DESC, id DESC)를 한 인덱스로 — 세션 필터와 정렬을
    # 같이 받아 임시 B-TREE가 없다(스펙 2026-10-08 §3-2).
    "CREATE INDEX IF NOT EXISTS idx_logs_session ON logs(sessionId, userTime DESC, id DESC)",
```

(f) `_migrate_summary_bullets` 뒤에 함수 추가:
```python
def _migrate_sessions(conn, legacy_window_start) -> tuple:
    """대화 세션 이관(스펙 2026-10-08 chat-sessions §3-3) — 멱등.

    sessions가 비어 있으면 세션 하나를 만든다(제목 없음, created_at = 가장 오래된 로그 시각, updated_at = 가장 최근 답 시각,
    경계 = 옛 전역 경계 legacy_window_start). 그다음 sessionId가 NULL인 로그를 전부 가장 최근 세션에 넣고, 현재 세션 포인터가
    비어 있으면(0/NULL) 그 세션으로 둔다. 새 DB에서도 돈다 — 현재 세션은 항상 존재한다.
    반환 (세션을 만들었는가, 옮긴 로그 수).
    """
    now = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    row = conn.execute("SELECT id FROM sessions ORDER BY updated_at DESC, id DESC LIMIT 1").fetchone()
    created = row is None
    if created:
        first, last = conn.execute("SELECT MIN(userTime), MAX(assistantTime) FROM logs").fetchone()
        cur = conn.execute(
            "INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) VALUES ('', ?, ?, ?)",
            (first or now, last or now, int(legacy_window_start or 0)))
        session_id = int(cur.lastrowid)
    else:
        session_id = int(row[0])
    moved = conn.execute("UPDATE logs SET sessionId = ? WHERE sessionId IS NULL", (session_id,)).rowcount
    conn.execute("UPDATE memoryState SET current_session_id = ? WHERE id = 1 AND COALESCE(current_session_id, 0) = 0",
                 (session_id,))
    return created, moved
```

(g) `ensure_schema` 안: `legacy_summary = ""` 줄 다음에 `legacy_window_start = 0          # 구버전 memoryState.window_start_log_id — DROP 전에 읽어 세션 1의 경계로 옮긴다` 추가. `if table == "memoryState" and "summary" in existing:` 블록 다음(소멸 컬럼 정리 전)에 추가:
```python
            # 대화 세션(2026-10-08): 전역 경계는 컬럼을 떨어뜨리기 전에 읽어 둔다(이관은 루프 뒤 — sessions가 이 시점엔 없을 수 있다).
            if table == "memoryState" and "window_start_log_id" in existing:
                row = conn.execute("SELECT window_start_log_id FROM memoryState WHERE id = 1").fetchone()
                legacy_window_start = int(row[0] or 0) if row else 0
```
그리고 `moved = _migrate_summary_bullets(...)` 블록 다음, `report["migrated"] += apply_value_migrations(conn)` 앞에:
```python
    created, moved_logs = _migrate_sessions(conn, legacy_window_start)
    if created and moved_logs:
        report["migrated"].append(f"대화 세션 이관: 로그 {moved_logs}건 → 세션 1")
```
`ensure_schema` docstring의 글머리에 `- 대화 세션 이관(_migrate_sessions) — 세션이 없으면 하나 만들고 sessionId가 NULL인 로그를 넣는다` 한 줄을 더한다.

- [ ] **Step 4: 기존 스키마 테스트 갱신** (`tests/db/test_sql_register.py`)

- `test_ensure_schema_creates_all_tables`의 집합에 `"sessions"` 추가.
- `test_ensure_schema_seed_does_not_duplicate_or_overwrite`: `window_start_log_id=3` → `last_fact_log_id=3`, SELECT도 `last_fact_log_id`로.
- `test_expected_schema_covers_all_code_columns`: logs 집합에 `"sessionId"` 추가; memoryState 집합을 `{"id", "last_fact_log_id", "user_note", "updated_at", "current_session_id"}`로.
- `test_ensure_schema_waits_for_other_writer_instead_of_failing`: `UPDATE memoryState SET window_start_log_id = 42` → `SET last_fact_log_id = 42`, 마지막 SELECT도 `last_fact_log_id`.

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/db/test_sql_sessions.py tests/db/test_sql_register.py -q`
Expected: 모두 PASS.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/db/sql_schema.py OpenMascotAI_Server/tests/db/test_sql_sessions.py OpenMascotAI_Server/tests/db/test_sql_register.py
git commit -m "feat(server): 대화 세션 스키마 — sessions 표·logs.sessionId·memoryState.current_session_id·이관 (스펙 2026-10-08 §3)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

(이 시점에는 `fetch_memory_state` 등이 옛 컬럼을 읽어 다른 테스트가 깨진다 — Task 2가 바로 잇는다. 전체 스위트는 Task 3 끝에 돌린다.)

---
### Task 2: `SessionsMixin` 뼈대 + 상태·로그 메서드의 세션화

**Files:**
- Create: `OpenMascotAI_Server/Core/db/sql_sessions.py`
- Modify: `OpenMascotAI_Server/Core/db/sql.py`
- Modify: `OpenMascotAI_Server/tests/db/test_sql_filter.py:230-236`, `tests/db/test_sql_memory.py:216`, `tests/server/test_ws_log_added.py:52-82`, `tests/server/test_ws_logs.py:88-91`
- Test: `OpenMascotAI_Server/tests/db/test_sql_sessions.py` (이어서)

- [ ] **Step 1: 실패 테스트 — 현재 세션·상태·로그 메서드**

`tests/db/test_sql_sessions.py` 끝에 추가:

```python
def _make_session(db):
    """세션 하나를 더 만들어 현재로 둔다(SessionsMixin을 거치지 않는 원시 SQL — 로그 메서드만 시험한다). 새 세션 id 반환.
    updated_at은 먼 미래로 둬 '가장 최근 세션' 판정에서 항상 이긴다(복구 시험)."""
    db.connect(); db.close()
    raw = _raw()
    now = "2099-01-01 00:00:00"
    cur = raw.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) VALUES ('', ?, ?, 0)",
                      (now, now))
    raw.execute("UPDATE memoryState SET current_session_id = ? WHERE id = 1", (cur.lastrowid,))
    raw.commit()
    raw.close()
    return cur.lastrowid


# ── 현재 세션·상태(스펙 §3-4·§4-1) ───────────────────────────────────────────

def test_memory_state_reports_the_current_session_and_its_boundary(db):
    assert db.fetch_memory_state() == {"current_session_id": 1, "window_start_log_id": 0, "last_fact_log_id": 0}
    db.update_memory_window_start(7)                 # 세션 미지정 = 현재 세션
    db.advance_fact_watermark(5)
    assert db.fetch_memory_state() == {"current_session_id": 1, "window_start_log_id": 7, "last_fact_log_id": 5}
    assert _raw().execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 7


def test_window_start_moves_only_forward_and_follows_the_given_session(db):
    second = _make_session(db)
    db.update_memory_window_start(7, session_id=1)
    db.update_memory_window_start(5, session_id=1)
    raw = _raw()
    assert raw.execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 7
    assert raw.execute("SELECT window_start_log_id FROM sessions WHERE id = ?", (second,)).fetchone()[0] == 0
    db.update_memory_window_start(9, session_id=999)          # 없는 세션 — 현재 세션(second)으로 해석한다
    assert db.fetch_memory_state() == {"current_session_id": second, "window_start_log_id": 9, "last_fact_log_id": 0}


def test_broken_current_pointer_is_repaired(db):
    """DB 브라우저로 세션 행이 지워진 경우 — 포인터가 가리키는 세션이 없으면 가장 최근 세션으로, 하나도 없으면 빈 세션을 만든다."""
    db.insert_log("u", "a", "neutral")
    raw = _raw()
    raw.execute("DELETE FROM sessions")
    raw.commit()
    raw.close()
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert _raw().execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1
    _make_session(db)                                          # 세션 3이 현재
    raw = _raw()
    raw.execute("UPDATE memoryState SET current_session_id = 777 WHERE id = 1")
    raw.commit()
    raw.close()
    assert db.fetch_memory_state()["current_session_id"] == 3    # 가장 최근 세션으로


def test_session_exists_and_logs_exist(db):
    assert db.session_exists(1) is True and db.session_exists(2) is False and db.session_exists("x") is False
    a = db.insert_log("u", "a", "neutral")
    b = db.insert_log("u", "a", "neutral")
    assert db.logs_exist([a, b]) is True and db.logs_exist([]) is True
    assert db.delete_log(b) is True
    assert db.logs_exist([a, b]) is False


# ── 로그 기록·조회의 세션화(스펙 §4-1) ──────────────────────────────────────

def test_insert_log_binds_the_current_session_and_bumps_updated_at(db):
    log_id = db.insert_log("안녕", "반가워", "neutral", user_time="2026-10-08 10:00:00",
                           assistant_time="2026-10-08 10:00:05")
    row = db.get_log(log_id)
    assert row["session_id"] == 1
    assert set(row) == {"id", "user", "assistant", "emotion", "userTime", "assistantTime", "session_id"}
    raw = _raw()
    assert raw.execute("SELECT sessionId FROM logs WHERE id = ?", (log_id,)).fetchone()[0] == 1
    updated = raw.execute("SELECT updated_at FROM sessions WHERE id = 1").fetchone()[0]
    assert updated and len(updated) == 19 and updated != "2026-10-08 10:00:05"    # 기록 시각(지금)이지 클라 시각이 아니다


def test_insert_log_with_explicit_session_and_fallback_for_a_missing_one(db):
    db.insert_log("u", "a", "neutral")                       # 세션 1
    second = _make_session(db)                               # 현재 = 2
    old = db.insert_log("옛 대화 이어서", "응", "neutral", session_id=1)
    assert db.get_log(old)["session_id"] == 1
    orphan = db.insert_log("없는 세션", "응", "neutral", session_id=999)
    assert db.get_log(orphan)["session_id"] == second         # 없는 세션은 현재 세션으로(고아 행 방지)


def test_title_hint_fills_only_an_empty_title(db):
    db.insert_log("u", "a", "neutral", title_hint="")
    assert _raw().execute("SELECT title FROM sessions WHERE id = 1").fetchone()[0] == ""
    db.insert_log("u", "a", "neutral", title_hint="첫 말")
    db.insert_log("u", "a", "neutral", title_hint="둘째 말")
    assert _raw().execute("SELECT title FROM sessions WHERE id = 1").fetchone()[0] == "첫 말"


def test_fetch_logs_after_and_query_logs_are_scoped_to_a_session(db):
    db.insert_log("u1", "a1", "neutral", user_time="2026-10-08 10:00:00")
    db.insert_log("u2", "a2", "neutral", user_time="2026-10-08 10:01:00")
    second = _make_session(db)
    db.insert_log("u3", "a3", "neutral", user_time="2026-10-08 10:02:00")
    assert [p["user"] for p in db.fetch_logs_after(0)] == ["u3"]                     # 현재(세션 2)
    assert [p["user"] for p in db.fetch_logs_after(0, session_id=1)] == ["u1", "u2"]
    assert set(db.fetch_logs_after(0)[0]) == {"id", "user", "assistant", "toolTurn"}
    assert [r["user"] for r in db.query_logs()] == ["u3"]
    assert [r["user"] for r in db.query_logs(session_id=1)] == ["u2", "u1"]          # 최신순
    assert all(r["session_id"] == 1 for r in db.query_logs(session_id=1))
    assert db.query_logs(q="u1", session_id=second) == []                             # 검색도 세션 안에서만
    assert db.query_logs(q="u1", session_id=1)[0]["user"] == "u1"
    assert db.fetch_logs_after(0, session_id=999) == [] and db.query_logs(session_id=999) == []


def test_export_rows_can_be_filtered_by_session(db):
    db.insert_log("u1", "a1", "neutral")
    _make_session(db)
    db.insert_log("u2", "a2", "neutral")
    assert [r["user"] for r in db.fetch_logs_for_export(0, 10)] == ["u1", "u2"]            # None = 전체(내보내기만)
    assert [r["user"] for r in db.fetch_logs_for_export(0, 10, session_id=2)] == ["u2"]
    assert db.fetch_logs_for_export(0, 10)[0]["session_id"] == 1


def test_query_logs_session_filter_uses_the_session_index(db):
    db.insert_log("u", "a", "neutral")
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        plan = conn.execute(
            "EXPLAIN QUERY PLAN SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id "
            "FROM logs WHERE sessionId = ? ORDER BY userTime DESC, id DESC LIMIT ? OFFSET ?", (1, 10, 0)).fetchall()
    finally:
        conn.close()
    detail = " | ".join(row[-1] for row in plan)
    assert "idx_logs_session" in detail and "TEMP B-TREE" not in detail.upper()
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/db/test_sql_sessions.py -q`
Expected: 새 테스트 전부 FAIL(`AttributeError: session_exists` / `TypeError: session_id` / 옛 컬럼 조회 `OperationalError`).

- [ ] **Step 3: `Core/db/sql_sessions.py` 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_sessions.py
# DatabaseManager의 대화 세션(sessions) 부분(SessionsMixin) — 스펙 2026-10-08 chat-sessions §3-4·§4-1.
# 현재 세션 보장(_ensure_current_session — 포인터가 유효하면 그대로, 아니면 가장 최근 세션, 그것도 없으면 빈 세션 생성)·목록·전환·
# 이름·삭제(그 세션 로그에서 추출된 기억까지 한 트랜잭션, 시작 전 자동 백업)·존재 확인. 주의: Core/db/sql.py의 DatabaseManager에
# 믹스인된다. self._cursor()·self.connection·self.close()·self._purge_orphan_sources(MemoryFactsMixin)를 전제로 하며 단독 사용
# 불가. sql.py를 import하지 않는다(순환). 실패는 예외 대신 None/False — 호출부(session_service·핸들러)는 경고만 남기고 계속 간다.
# 호출자: Core/memory/session_service(목록·전환·이름·삭제), sql.py의 로그·상태 메서드(현재 세션 보장), routes/export(존재 확인),
# memory/extract(근거 로그 존재 확인).
# EN: SessionsMixin — conversation sessions: a self-healing "current session" pointer, list/switch/rename/delete
#     (delete also removes facts extracted from that session's logs in one transaction after an auto-backup snapshot),
#     plus existence checks used by the export route and the extraction guard.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3
from datetime import datetime

from Core.db import auto_backup


def _now_str() -> str:
    """로컬 시간 문자열(YYYY-MM-DD HH:MM:SS) — sql._now_str과 같은 포맷(순환 import 회피로 복제)."""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


class SessionsMixin:
    """sessions 표와 memoryState.current_session_id. 세션 id 인자가 None이면 "현재 세션"이다."""

    # ── 현재 세션 ────────────────────────────────────────────────

    def _ensure_current_session(self, cur) -> int:
        """현재 세션 id(스펙 §3-4) — 포인터가 실제 세션을 가리키면 그대로, 아니면 가장 최근 세션(updated_at DESC, id DESC)으로,
        그것도 없으면 빈 세션을 만들어 현재로 둔다. 호출자의 커서·트랜잭션 안에서 돈다(commit은 호출자)."""
        row = cur.execute("SELECT s.id FROM memoryState m JOIN sessions s ON s.id = m.current_session_id "
                          "WHERE m.id = 1").fetchone()
        if row is not None:
            return int(row[0])
        row = cur.execute("SELECT id FROM sessions ORDER BY updated_at DESC, id DESC LIMIT 1").fetchone()
        if row is None:
            now = _now_str()
            cur.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) "
                        "VALUES ('', ?, ?, 0)", (now, now))
            session_id = int(cur.lastrowid)
        else:
            session_id = int(row[0])
        cur.execute("INSERT OR IGNORE INTO memoryState (id) VALUES (1)")
        cur.execute("UPDATE memoryState SET current_session_id = ?, updated_at = ? WHERE id = 1",
                    (session_id, _now_str()))
        return session_id

    def _resolve_session(self, cur, session_id) -> int:
        """쓰기 메서드의 세션 인자 해석 — None이거나 없는 id면 현재 세션(복구 포함), 있으면 그 id. 고아 행을 만들지 않는다."""
        if session_id:
            row = cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone()
            if row is not None:
                return int(session_id)
        return self._ensure_current_session(cur)

    # ── 존재 확인 ────────────────────────────────────────────────

    def session_exists(self, session_id) -> bool:
        """세션 id가 실제로 있는가 — 숫자가 아니거나 없으면 False(내보내기 라우트의 400 판정)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            return cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone() is not None
        except (sqlite3.Error, TypeError, ValueError) as e:
            print(f"❌ 세션 확인 실패: {e}")
            return False
        finally:
            self.close()

    def logs_exist(self, log_ids) -> bool:
        """log_ids가 전부 logs에 있는가(빈 목록은 True) — 추출 패치의 근거 로그가 그사이 지워졌는지(세션 삭제) 본다(스펙 §4-4)."""
        ids = sorted({int(i) for i in (log_ids or ())})
        if not ids:
            return True
        cur = self._cursor()
        if cur is None:
            return False
        try:
            marks = ",".join("?" * len(ids))
            n = cur.execute(f"SELECT COUNT(*) FROM logs WHERE id IN ({marks})", ids).fetchone()[0]
            return int(n) == len(ids)
        except sqlite3.Error as e:
            print(f"❌ 로그 존재 확인 실패: {e}")
            return False
        finally:
            self.close()

    # ── 목록·전환·이름·삭제 ─────────────────────────────────────

    def list_sessions(self):
        """{current_session_id, sessions:[{id, title, created_at, updated_at, count}]} — updated_at DESC, id DESC.
        count는 그 세션 로그 행 수(관찰 행 포함). 실패 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            current = self._ensure_current_session(cur)
            cur.execute("SELECT s.id, s.title, s.created_at, s.updated_at, "
                        "(SELECT COUNT(*) FROM logs l WHERE l.sessionId = s.id) AS count "
                        "FROM sessions s ORDER BY s.updated_at DESC, s.id DESC")
            rows = [dict(r) for r in cur.fetchall()]
            self.connection.commit()
            cur.close()
            return {"current_session_id": current, "sessions": rows}
        except sqlite3.Error as e:
            print(f"❌ 세션 목록 조회 실패: {e}")
            return None
        finally:
            self.close()

    def switch_session(self, session_id) -> bool:
        """현재 세션 포인터를 session_id로 — 없는 세션이면 False(아무것도 바꾸지 않는다)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            if cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone() is None:
                return False
            cur.execute("UPDATE memoryState SET current_session_id = ?, updated_at = ? WHERE id = 1",
                        (int(session_id), _now_str()))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 세션 전환 실패: {e}")
            return False
        finally:
            self.close()

    def rename_session(self, session_id, title) -> bool:
        """제목 저장(정제는 session_service.clean_title이 먼저 한다). updated_at은 건드리지 않는다. 없는 세션이면 False."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("UPDATE sessions SET title = ? WHERE id = ?", (title, int(session_id)))
            ok = cur.rowcount > 0
            self.connection.commit()
            cur.close()
            return ok
        except sqlite3.Error as e:
            print(f"❌ 세션 이름 변경 실패: {e}")
            return False
        finally:
            self.close()

    def delete_session(self, session_id):
        """세션 삭제(스펙 §4-1) — 한 트랜잭션: 그 세션 로그를 출처로 가진 extracted 사실 → 출처 → 고아 출처 → 로그 → 세션 행.
        현재 세션이었으면 _ensure_current_session이 가장 최근 세션(없으면 새 빈 세션)으로 옮긴다. 시작 전 자동 백업 스냅샷
        1회(auto_backup "delete-session"). 없는 id면 아무것도 바꾸지 않고(백업도 없이) ok False. DB 실패는 None.
        반환 {ok, current_session_id, deleted_logs, deleted_facts}."""
        try:
            sid = int(session_id)
        except (TypeError, ValueError):
            return {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
        if not self.session_exists(sid):
            return {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
        auto_backup.before_destructive("delete-session")
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute("DELETE FROM memoryFacts WHERE origin = 'extracted' AND id IN "
                        "(SELECT fact_id FROM memoryFactSources WHERE log_id IN "
                        "(SELECT id FROM logs WHERE sessionId = ?))", (sid,))
            deleted_facts = cur.rowcount
            cur.execute("DELETE FROM memoryFactSources WHERE log_id IN (SELECT id FROM logs WHERE sessionId = ?)", (sid,))
            self._purge_orphan_sources(cur)
            cur.execute("DELETE FROM logs WHERE sessionId = ?", (sid,))
            deleted_logs = cur.rowcount
            cur.execute("DELETE FROM sessions WHERE id = ?", (sid,))
            current = self._ensure_current_session(cur)
            self.connection.commit()
            cur.close()
            return {"ok": True, "current_session_id": current, "deleted_logs": deleted_logs,
                    "deleted_facts": deleted_facts}
        except sqlite3.Error as e:
            print(f"❌ 세션 삭제 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return None
        finally:
            self.close()
```

- [ ] **Step 4: `Core/db/sql.py` 수정**

(a) import와 클래스 베이스:
```python
from Core.db.sql_sessions import SessionsMixin
...
class DatabaseManager(SettingsMixin, SpeakerProfileMixin, MemoryFactsMixin, CharacterProfilesMixin, SessionsMixin):
```
머리글 주석 19~20줄(경계 설명)을 다음으로 바꾼다:
```python
# - 대화 맥락 경계는 세션마다 하나(sessions.window_start_log_id, 스펙 2026-10-08 chat-sessions)이고 앞으로만 움직인다
#   (update_memory_window_start) — 되돌리는 곳은 delete_all_logs(세션 전부 삭제 후 빈 세션)뿐이다. 세션 id 인자가 None인 메서드는
#   "현재 세션"(memoryState.current_session_id, Core/db/sql_sessions)을 쓴다. 로그창 조회(query_logs)는 현재 세션 안에서 선택 검색어 q로
#   부분 일치 검색을 한다.
```
클래스 docstring 아래 믹스인 안내 줄(11~14줄)에 `대화 세션(sessions)은 Core/db/sql_sessions.py의 SessionsMixin에 있다`를 덧붙인다.

(b) 상태 메서드:
```python
    # DB 연결·조회 실패 시 돌려주는 memoryState 기본값 — 세션 0·경계·워터마크 0 = "처음부터".
    _MEMORY_STATE_DEFAULT = {"current_session_id": 0, "window_start_log_id": 0, "last_fact_log_id": 0}

    def fetch_memory_state(self):
        """현재 세션 id·그 세션의 대화 맥락 경계·사실 추출 워터마크를 조회한다(스펙 2026-10-08 §4-1). 실패 시 안전한 기본값.
        포인터가 깨져 있으면 _ensure_current_session이 복구한다(그때만 쓰기가 생긴다)."""
        cur = self._cursor()
        if cur is None:
            return dict(self._MEMORY_STATE_DEFAULT)
        try:
            session_id = self._ensure_current_session(cur)
            cur.execute("SELECT s.window_start_log_id, m.last_fact_log_id FROM memoryState m "
                        "JOIN sessions s ON s.id = ? WHERE m.id = 1", (session_id,))
            row = cur.fetchone()
            self.connection.commit()
            cur.close()
            self.close()
            if row:
                return {"current_session_id": session_id, "window_start_log_id": int(row[0] or 0),
                        "last_fact_log_id": int(row[1] or 0)}
        except sqlite3.Error as e:
            print(f"❌ memoryState 조회 실패: {e}")
            self.close()
        return dict(self._MEMORY_STATE_DEFAULT)

    def update_memory_window_start(self, log_id: int, session_id=None):
        """세션의 대화 맥락 경계(sessions.window_start_log_id)를 log_id로 옮긴다 — 앞으로만(지금 경계보다 작으면 그대로).
        session_id가 None이거나 없는 세션이면 현재 세션. Core/memory/facts.fetch_chat_context가 토큰 예산을 넘긴 오래된 쌍을
        잘라낼 때 턴 시작 때의 세션 id로 부른다. 되돌리는 경로는 delete_all_logs뿐이다. memoryState.updated_at도 함께 찍는다. 실패는 경고만."""
        cur = self._cursor()
        if cur is None:
            return
        try:
            sid = self._resolve_session(cur, session_id)
            cur.execute("UPDATE sessions SET window_start_log_id = MAX(COALESCE(window_start_log_id, 0), ?) WHERE id = ?",
                        (int(log_id), sid))
            cur.execute("UPDATE memoryState SET updated_at = ? WHERE id = 1", (_now_str(),))
            self.connection.commit()
            cur.close()
        except sqlite3.Error as e:
            print(f"❌ 대화 맥락 경계 갱신 실패: {e}")
        finally:
            self.close()
```
(`start_new_conversation`은 Task 3에서 바꾼다 — 지금은 그대로 두되 `memoryState.window_start_log_id`를 읽는 옛 SQL이라 깨져 있다. Task 3 전까지 그 메서드를 부르는 테스트는 실패한다.)

(c) 로그 조회·기록:
```python
    def fetch_logs_after(self, log_id: int, session_id=None):
        """한 세션 안에서 id > log_id 인 대화 쌍(id·user·assistant·toolTurn)을 오래된 순으로. 응답 없는 행은 제외.
        session_id가 None이면 현재 세션, 없는 세션이면 []. toolTurn은 memory.pairs_to_messages(replay_tools=True)가 되살린다."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            sid = int(session_id) if session_id else self._ensure_current_session(cur)
            cur.execute(
                "SELECT id, user, assistant, toolTurn FROM logs "
                "WHERE sessionId = ? AND id > ? AND assistant IS NOT NULL AND assistant != '' "
                "ORDER BY id ASC",
                (sid, int(log_id)),
            )
            rows = [dict(r) for r in cur.fetchall()]
            self.connection.commit()
            cur.close()
            self.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            self.close()
            return []

    def insert_log(self, user, assistant, emotion,
                   user_time=None, assistant_time=None, tool_turn=None, session_id=None, title_hint=None):
        """대화 로그 1행을 기록한다. 시각 미지정 시 현재 로컬 시간. tool_turn은 자비스 턴의 도구 왕복 JSON(없으면 NULL).
        session_id(스펙 2026-10-08 §4-1): 턴이 시작 때 받은 세션 — None이거나 없는 세션이면 기록 시점의 현재 세션.
        같은 트랜잭션에서 그 세션의 updated_at을 지금으로 찍고, title_hint가 비어 있지 않고 세션 제목이 비어 있으면 제목으로 쓴다
        (호출자 record_log가 관찰 행이 아닐 때만 힌트를 만든다 — DB 층은 관찰 표식을 모른다).

        Returns:
            int | None: 생성된 로그 id (실패 시 None)
        """
        cur = self._cursor()
        if cur is None:
            return None
        try:
            now = _now_str()
            sid = self._resolve_session(cur, session_id)
            cur.execute(
                "INSERT INTO logs (user, assistant, emotion, userTime, assistantTime, toolTurn, sessionId) "
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                (user, assistant, emotion, user_time or now, assistant_time or now, tool_turn, sid),
            )
            log_id = cur.lastrowid
            cur.execute("UPDATE sessions SET updated_at = ? WHERE id = ?", (now, sid))
            if title_hint:
                cur.execute("UPDATE sessions SET title = ? WHERE id = ? AND title = ''", (title_hint, sid))
            self.connection.commit()
            cur.close()
            return log_id
        except sqlite3.Error as e:
            print(f"❌ 로그 기록 실패: {e}")
            return None
        finally:
            self.close()

    def get_log(self, log_id):
        """로그 1행을 클라이언트 LogData 모양(query_logs 원소와 동일, session_id 포함)으로. 없으면 None.
        record_log가 insert 직후 log_added 푸시 페이로드로 쓴다(2026-09-11)."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute(
                "SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id FROM logs "
                "WHERE id = ?",
                (int(log_id),),
            )
            row = cur.fetchone()
            cur.close()
            return dict(row) if row is not None else None
        except sqlite3.Error as e:
            print(f"❌ 로그 단건 조회 실패: {e}")
            return None
        finally:
            self.close()

    def query_logs(self, limit=0, offset=0, q=None, skip_user=None, session_id=None):
        """클라이언트 로그 패널용 조회 — 한 세션 안에서 최신순(userTime DESC, id DESC). session_id가 None이면 현재 세션.

        limit 0(이하)이면 전체(SQLite LIMIT -1). q(검색, K7 로그창): user·assistant 부분 일치(LIKE %·_·\\ 이스케이프, 대소문자
        무시). skip_user: 이 값과 같은 user 칸은 검색 대상에서 뺀다(관찰·알림 행 표식 — assistant는 그대로 찾는다).
        """
        cur = self._cursor()
        if cur is None:
            return []
        try:
            sid = int(session_id) if session_id else self._ensure_current_session(cur)
            clauses, params = ["sessionId = ?"], [sid]
            pattern = _like_pattern(q)
            if pattern is not None:
                if skip_user is not None:
                    clauses.append("((user LIKE ? ESCAPE '\\' AND user != ?) OR assistant LIKE ? ESCAPE '\\')")
                    params += [pattern, skip_user, pattern]
                else:
                    clauses.append("(user LIKE ? ESCAPE '\\' OR assistant LIKE ? ESCAPE '\\')")
                    params += [pattern, pattern]
            cur.execute(
                "SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id FROM logs "
                "WHERE " + " AND ".join(clauses) + " ORDER BY userTime DESC, id DESC LIMIT ? OFFSET ?",
                (*params, int(limit) if int(limit) > 0 else -1, int(offset)),
            )
            rows = [dict(r) for r in cur.fetchall()]
            self.connection.commit()
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            return []
        finally:
            self.close()
```
`fetch_logs_for_export`는 시그니처를 `(self, after_id=0, limit=500, *, id_from=None, id_to=None, time_from=None, time_to=None, session_id=None)`로 바꾸고, docstring에 `session_id: 주어지면 그 세션만(None = 전체 — 세션 메서드 중 유일하게 None이 "전체"인 곳, 내보내기 기본값)`를 더하며, 조건 목록을 `(("sessionId = ?", session_id), ("id >= ?", id_from), ...)`로 확장하고 SELECT에 `sessionId AS session_id`를 더한다.

(d) `delete_all_logs`의 `UPDATE memoryState SET window_start_log_id = 0, last_fact_log_id = 0, updated_at = ?`는 Task 3에서 세션 재생성으로 바꾼다. 지금은 `window_start_log_id = 0,`만 지워 `last_fact_log_id = 0, updated_at = ?`로 두어 실행은 되게 한다.

- [ ] **Step 5: 기존 테스트 갱신**

- `tests/db/test_sql_filter.py` `test_memory_state_roundtrip`: 두 등식에 `"current_session_id": 1` 추가.
- `tests/db/test_sql_memory.py:216` 등식에 `"current_session_id": 1` 추가.
- `tests/server/test_ws_log_added.py`: `test_get_log_returns_client_row_shape`의 기대 dict와 `test_record_log_pushes_saved_row_as_log_added`의 `"log"` dict에 `"session_id": 1` 추가. 머리글 주석의 `log:{id, user, …, assistantTime}`에 `session_id`를 더한다.
- `tests/server/test_ws_logs.py:89-91` 계약 키 집합에 `"session_id"` 추가(주석 "계약 키 7종").

- [ ] **Step 6: 통과 확인**

Run: `python -m pytest tests/db/test_sql_sessions.py tests/db/test_sql_filter.py tests/db/test_sql_memory.py tests/server/test_ws_log_added.py tests/server/test_ws_logs.py -q`
Expected: `test_sql_sessions.py` 전부 PASS. `test_sql_filter.py::test_delete_all_logs_resets_memory_state`, `test_ws_logs.py::test_log_delete_all_resets_memory_state`는 아직 FAIL(Task 3 범위) — 그 둘을 제외하고 전부 PASS.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/db/sql_sessions.py OpenMascotAI_Server/Core/db/sql.py OpenMascotAI_Server/tests/db/test_sql_sessions.py OpenMascotAI_Server/tests/db/test_sql_filter.py OpenMascotAI_Server/tests/db/test_sql_memory.py OpenMascotAI_Server/tests/server/test_ws_log_added.py OpenMascotAI_Server/tests/server/test_ws_logs.py
git commit -m "feat(server): SessionsMixin·현재 세션 보장과 로그·상태 메서드의 세션화 (스펙 2026-10-08 §3-4·§4-1)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---

### Task 3: 새 대화 시작·전체 삭제·세션 삭제의 DB 의미 + 서비스·핸들러 응답 필드

**Files:**
- Modify: `OpenMascotAI_Server/Core/db/sql.py` (`start_new_conversation`, `delete_all_logs`)
- Modify: `OpenMascotAI_Server/Core/memory/service.py:164-181`
- Modify: `OpenMascotAI_Server/Core/server/handlers/conversation.py`
- Modify: `tests/db/test_memory.py:1385-1443`, `tests/db/test_sql_filter.py:411-419`, `tests/server/test_ws_logs.py:60-67,300-315`, `tests/memory/test_memory_service.py:182-198`, `tests/server/test_ws_new_conversation.py`
- Test: `OpenMascotAI_Server/tests/db/test_sql_sessions.py` (이어서)

- [ ] **Step 1: 실패 테스트 — 세션 op·새 대화·전체 삭제**

`tests/db/test_sql_sessions.py` 끝에 추가:

```python
# ── 새 대화 시작·목록·전환·이름·삭제(스펙 §4-1) ─────────────────────────────

def _add_fact(db, content, sources):
    db.apply_fact_patch({"add": [{"content": content, "category": "event"}], "update": [], "delete": []},
                        source_log_ids=list(sources), watermark=db.fetch_memory_state()["last_fact_log_id"])


@pytest.fixture
def ticking_clock(monkeypatch):
    """insert_log·start_new_conversation의 기록 시각을 1초씩 올린다 — 같은 초에 묶이면 updated_at 정렬이 id 순으로 떨어져
    '마지막에 기록한 세션이 맨 위' 시험이 흔들린다."""
    from datetime import datetime, timedelta
    import Core.db.sql as sql_mod
    base = datetime(2026, 10, 8, 10, 0, 0)
    ticks = iter(range(1, 100_000))
    monkeypatch.setattr(sql_mod, "_now_str",
                        lambda: (base + timedelta(seconds=next(ticks))).strftime("%Y-%m-%d %H:%M:%S"))


def test_new_conversation_reuses_an_empty_session_and_otherwise_creates_one(db):
    assert db.start_new_conversation() == {"session_id": 1, "created": False, "boundary_log_id": 0}
    db.insert_log("u1", "a1", "neutral")
    db.insert_log("u2", "a2", "neutral")
    db.update_memory_window_start(1)
    out = db.start_new_conversation()
    assert out == {"session_id": 2, "created": True, "boundary_log_id": 2}
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert db.query_logs() == [] and len(db.query_logs(session_id=1)) == 2
    raw = _raw()
    assert raw.execute("SELECT window_start_log_id FROM sessions WHERE id = 1").fetchone()[0] == 1   # 옛 세션 경계 그대로
    assert db.start_new_conversation() == {"session_id": 2, "created": False, "boundary_log_id": 2}   # 빈 세션 재사용


def test_list_switch_rename(db, ticking_clock):
    db.insert_log("u1", "a1", "neutral", title_hint="첫 대화")
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral", title_hint="둘째 대화")
    db.insert_log("System:BackgroundEvent", "선톡", "neutral")
    out = db.list_sessions()
    assert out["current_session_id"] == 2
    assert [(s["id"], s["title"], s["count"]) for s in out["sessions"]] == [(2, "둘째 대화", 2), (1, "첫 대화", 1)]
    assert set(out["sessions"][0]) == {"id", "title", "created_at", "updated_at", "count"}
    assert db.switch_session(1) is True and db.fetch_memory_state()["current_session_id"] == 1
    assert db.switch_session(999) is False and db.fetch_memory_state()["current_session_id"] == 1
    assert db.rename_session(2, "바꾼 제목") is True and db.rename_session(999, "x") is False
    assert db.list_sessions()["sessions"][0]["title"] == "바꾼 제목"
    db.insert_log("u3", "a3", "neutral")                          # 현재(1)에 기록 → 1이 맨 위로
    assert [s["id"] for s in db.list_sessions()["sessions"]] == [1, 2]


def test_delete_session_removes_its_logs_and_extracted_facts_and_moves_the_pointer(db, monkeypatch):
    backups = []
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: backups.append(reason))
    db.insert_log("u1", "a1", "neutral")                          # 세션 1 — log 1
    _add_fact(db, "세션 1의 사실", [1])
    db.start_new_conversation()                                   # 세션 2
    db.insert_log("u2", "a2", "neutral")                          # log 2
    db.insert_log("u3", "a3", "neutral")                          # log 3
    _add_fact(db, "세션 2의 사실", [2])
    _add_fact(db, "두 세션에 걸친 사실", [1, 3])
    keep = db.insert_fact("직접 작성", "other")
    out = db.delete_session(2)
    assert out == {"ok": True, "current_session_id": 1, "deleted_logs": 2, "deleted_facts": 2}
    assert backups == ["delete-session"]
    assert [f["content"] for f in db.fetch_facts()] == ["세션 1의 사실", "직접 작성"]
    assert db.fetch_facts()[1]["id"] == keep
    assert db.query_logs(session_id=2) == [] and len(db.query_logs(session_id=1)) == 1
    assert _raw().execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 1
    assert db.delete_session(2) == {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
    assert db.delete_session("x")["ok"] is False
    assert backups == ["delete-session"]                          # 없는 id엔 백업도 없다


def test_deleting_the_last_session_leaves_an_empty_current_one(db):
    db.insert_log("u1", "a1", "neutral")
    out = db.delete_session(1)
    assert out["ok"] is True and out["current_session_id"] == 2
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert db.list_sessions()["sessions"][0]["count"] == 0


def test_delete_all_logs_wipes_every_session_and_leaves_one_empty(db):
    db.insert_log("u1", "a1", "neutral")
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral")
    _add_fact(db, "추출", [2])
    db.insert_fact("직접", "other")
    db.advance_fact_watermark(2)
    assert db.delete_all_logs() is True
    assert db.query_logs() == [] and db.fetch_logs_for_export(0, 10) == []
    assert [f["origin"] for f in db.fetch_facts()] == ["user"]
    assert db.fetch_memory_state() == {"current_session_id": 3, "window_start_log_id": 0, "last_fact_log_id": 0}
    assert _raw().execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/db/test_sql_sessions.py -q`
Expected: 새 테스트 5건 FAIL.

- [ ] **Step 3: `sql.py`의 `start_new_conversation`·`delete_all_logs` 교체**

```python
    def start_new_conversation(self):
        """새 대화 시작(스펙 2026-10-08 §4-1) — 현재 세션에 로그가 하나도 없으면 그대로 두고({created: False}), 아니면 빈 세션을
        만들어 현재로 둔다. boundary_log_id는 호환용(그 시점 MAX(logs.id) — 구 클라·웹 알림 문구). 기록·사실·추출 워터마크·
        옛 세션의 경계는 그대로다. 반환 {session_id, created, boundary_log_id}, 실패 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            sid = self._ensure_current_session(cur)
            count = cur.execute("SELECT COUNT(*) FROM logs WHERE sessionId = ?", (sid,)).fetchone()[0]
            boundary = int(cur.execute("SELECT COALESCE(MAX(id), 0) FROM logs").fetchone()[0])
            created = False
            if count:
                now = _now_str()
                cur.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) "
                            "VALUES ('', ?, ?, 0)", (now, now))
                sid = int(cur.lastrowid)
                cur.execute("UPDATE memoryState SET current_session_id = ?, updated_at = ? WHERE id = 1", (sid, now))
                created = True
            self.connection.commit()
            cur.close()
            return {"session_id": sid, "created": created, "boundary_log_id": boundary}
        except sqlite3.Error as e:
            print(f"❌ 새 대화 시작 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return None
        finally:
            self.close()
```

`delete_all_logs`의 try 블록을 다음으로(docstring의 "memoryState 리셋(경계·워터마크 0)"을 "세션 전부 삭제 후 빈 세션 하나를 현재로, 워터마크 0"으로 고친다):
```python
            cur.execute("DELETE FROM logs")
            cur.execute("DELETE FROM memoryFacts WHERE origin = 'extracted'")
            cur.execute("DELETE FROM memoryFactSources")
            cur.execute("DELETE FROM sessions")
            now = _now_str()
            cur.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) VALUES ('', ?, ?, 0)",
                        (now, now))
            cur.execute(
                "UPDATE memoryState SET last_fact_log_id = 0, current_session_id = ?, updated_at = ? WHERE id = 1",
                (int(cur.lastrowid), now),
            )
            self.connection.commit()
            cur.close()
            return True
```
(`test_log_delete_all_partial_failure_is_atomic`는 `UPDATE MEMORYSTATE`로 시작하는 SQL에 결함을 넣는다 — 마지막 UPDATE가 그 자리이므로 롤백 시험이 그대로 성립한다. `cur.execute`만 쓴다.)

- [ ] **Step 4: 서비스·핸들러 응답 필드**

`Core/memory/service.py` `start_new_conversation`의 본문을:
```python
        result = db.start_new_conversation()
        if result is None:
            return _fail(ui_str("새 대화를 시작하지 못했습니다"), boundary_log_id=None, session_id=None, created=False)
        logger.info(f"새 대화 시작 — 세션 {result['session_id']}({'새로 만듦' if result['created'] else '빈 세션 재사용'}), "
                    f"마지막 로그 id {result['boundary_log_id']}")
        return {"ok": True, "error": None, **result}
```
실패 분기 두 곳(`DB 파일을 열 수 없습니다`·예외)의 `_fail(...)`에도 `session_id=None, created=False`를 더한다. docstring을 "현재 세션이 비어 있으면 재사용, 아니면 새 세션(스펙 2026-10-08 §4-1) — {ok, error, session_id, created, boundary_log_id}"로.

`Core/server/handlers/conversation.py`의 응답을:
```python
        await websocket.send_json({"op": "new_conversation_result", "request_id": request_id, "ok": ok,
                                   "boundary_log_id": result.get("boundary_log_id") if ok else None,
                                   "session_id": result.get("session_id") if ok else None,
                                   "created": bool(result.get("created")) if ok else False})
```
실패 기본값 `result = {"ok": False, "boundary_log_id": None}`은 그대로(`.get`으로 읽는다). 머리글 주석의 응답 모양에 `session_id, created`를 더한다.

- [ ] **Step 5: 기존 테스트 갱신**

`tests/db/test_memory.py` 1385~1443줄(새 대화 시작 절)을 아래로 교체:
```python
# ── 새 대화 시작(스펙 2026-10-08 chat-sessions §4-1) — 기록·사실·추출 워터마크는 두고 새 세션을 현재로 ─────────────

def _add_fact(db, content, source):
    db.apply_fact_patch({"add": [{"content": content, "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[source], watermark=db.fetch_memory_state()["last_fact_log_id"])


def test_new_conversation_opens_a_new_session_and_keeps_records(db):
    _seed_numbered(db, 1, 6)
    _add_fact(db, "창 안 사실", 5)
    db.advance_fact_watermark(4)
    facts_before = db.fetch_facts()
    assert db.start_new_conversation() == {"session_id": 2, "created": True, "boundary_log_id": 6}
    assert db.fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 4}
    assert db.query_logs() == [] and len(db.query_logs(session_id=1)) == 6
    assert db.fetch_facts() == facts_before


def test_new_conversation_on_an_empty_session_is_a_noop(db):
    assert db.start_new_conversation() == {"session_id": 1, "created": False, "boundary_log_id": 0}
    _seed_numbered(db, 1, 3)
    assert db.start_new_conversation()["created"] is True
    assert db.start_new_conversation() == {"session_id": 2, "created": False, "boundary_log_id": 3}


def test_window_start_update_never_moves_backwards(db):
    """채팅 턴의 트리밍(메인 서버)과 다른 프로세스의 경계 이동이 겹쳐도 경계가 뒤로 밀려 옛 대화가 다시 맥락에 들어오지 않는다."""
    db.update_memory_window_start(7)
    db.update_memory_window_start(5)
    assert db.fetch_memory_state()["window_start_log_id"] == 7


def test_after_new_conversation_history_is_empty_and_facts_widen(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.7)
    _seed_numbered(db, 1, 4)
    _add_fact(db, "어제 병원 다녀옴", 4)
    history, block = memory.fetch_chat_context(db, FakeTokenizer(), 4096)
    assert history and "어제 병원 다녀옴" not in block      # 원문이 아직 맥락 안에 있어 사실은 숨긴다
    db.start_new_conversation()
    history, block = memory.fetch_chat_context(db, FakeTokenizer(), 4096)
    assert history == [] and "어제 병원 다녀옴" in block      # 새 세션에는 원문이 없어 사실로 보인다
    visible = memory.select_visible_facts(db.fetch_facts(), 0, window_log_ids=set())
    assert [f["content"] for f in visible] == ["어제 병원 다녀옴"]


def test_new_conversation_drops_a_pinned_view(view_env):
    """고정된 뷰 시작점(보고서 P1)은 세션별 키라 새 세션의 첫 턴은 비어 있고, 그다음 턴은 새 로그만 본다."""
    db = view_env
    _seed_numbered(db, 1, 10)
    assert _view(db)[0][0]["content"] == "u008"      # 시작점 7에 고정
    db.start_new_conversation()
    assert _view(db)[0] == []
    _seed_numbered(db, 11, 11)
    assert [m["content"] for m in _view(db)[0]] == ["u011", "a011"]
```
(이 중 `select_visible_facts(..., window_log_ids=...)`와 세션별 뷰 키는 Task 4가 구현한다 — Task 3 끝에는 `test_after_new_conversation_history_is_empty_and_facts_widen`·`test_new_conversation_drops_a_pinned_view` 둘만 실패한다. 먼저 쓰고 Task 4에서 통과시킨다.)

`tests/db/test_sql_filter.py` `test_delete_all_logs_resets_memory_state`의 마지막 등식을 `{"current_session_id": 2, "window_start_log_id": 0, "last_fact_log_id": 0}`로.

`tests/server/test_ws_logs.py`: `_fetch_memory_state()`를
```python
def _fetch_memory_state():
    """(현재 세션의 경계, 워터마크) — 경계는 sessions 표에 있다(스펙 2026-10-08 §3)."""
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        return conn.execute(
            "SELECT s.window_start_log_id, m.last_fact_log_id FROM memoryState m "
            "JOIN sessions s ON s.id = m.current_session_id WHERE m.id = 1").fetchone()
    finally:
        conn.close()
```
로 바꾸고, `test_log_delete_all_resets_memory_state`의 준비 SQL을
```python
    conn.execute("UPDATE sessions SET window_start_log_id = 7")
    conn.execute("UPDATE memoryState SET last_fact_log_id = 5 WHERE id = 1")
```
로, 마지막에 `assert _fetch_memory_state() == (0, 0)` 다음 줄로
```python
    assert conn_count_sessions() == 1
```
대신 간단히 다음을 추가한다:
```python
    conn = sqlite3.connect(server_config.DB_PATH)
    try:
        assert conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0] == 1      # 빈 세션 하나만 남는다
    finally:
        conn.close()
```

`tests/memory/test_memory_service.py` 184~189줄:
```python
def test_start_new_conversation_reports_the_new_session(db):
    db.insert_log("u", "a", "neutral")
    db.insert_log("u", "a", "neutral")
    out = memory_service.start_new_conversation()
    assert out == {"ok": True, "error": None, "session_id": 2, "created": True, "boundary_log_id": 2}
    assert memory_service.list_facts()["window_start_log_id"] == 0
    assert memory_service.start_new_conversation()["created"] is False            # 빈 세션은 재사용
```
`test_start_new_conversation_reports_failures`의 첫 단언에 `and out["session_id"] is None and out["created"] is False`를 더한다.

`tests/server/test_ws_new_conversation.py`:
- 머리글 주석의 응답 모양에 `session_id, created` 추가.
- `test_handler_moves_the_boundary_and_replies` →
```python
def test_handler_opens_a_new_session_and_replies(quiet_manager):
    _insert(2)
    ws = FakeWebSocket()
    asyncio.run(conversation.handle_new_conversation(ws, {"request_id": "n1"}))
    assert ws.sent == [{"op": "new_conversation_result", "request_id": "n1", "ok": True, "boundary_log_id": 2,
                        "session_id": 2, "created": True}]
    assert DatabaseManager().fetch_memory_state() == {"current_session_id": 2, "window_start_log_id": 0,
                                                      "last_fact_log_id": 0}
    assert DatabaseManager().query_logs() == [] and len(DatabaseManager().query_logs(session_id=1)) == 2
```
- `test_handler_reports_failure_without_request_id`의 기대 dict에 `"session_id": None, "created": False` 추가.
- `test_op_waits_for_the_running_turn_and_covers_its_log`의 기대 results를 `[{"op": "new_conversation_result", "request_id": "n2", "ok": True, "boundary_log_id": 1, "session_id": 2, "created": True}]`로.
- `test_log_query_carries_the_current_boundary` →
```python
def test_log_query_follows_the_current_session(quiet_manager):
    """로그 조회는 현재 세션만 — 새 대화를 시작하면 빈 목록·경계 0이고, 옛 세션의 기록은 그대로 남아 있다."""
    _insert(3)
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "q"}))
    assert ws.sent[0]["window_start_log_id"] == 0 and len(ws.sent[0]["logs"]) == 3
    asyncio.run(conversation.handle_new_conversation(FakeWebSocket(), {}))
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "q"}))
    res = ws.sent[0]
    assert res["window_start_log_id"] == 0 and res["logs"] == []
    assert len(DatabaseManager().query_logs(session_id=1)) == 3
```
(응답 키 집합 단언은 Task 7에서 `session_id`를 더하며 다시 쓴다.)

- [ ] **Step 6: 통과 확인**

Run: `python -m pytest tests/db tests/memory/test_memory_service.py tests/server/test_ws_logs.py tests/server/test_ws_new_conversation.py tests/server/test_ws_log_added.py -q`
Expected: `test_memory.py::test_after_new_conversation_history_is_empty_and_facts_widen`·`test_new_conversation_drops_a_pinned_view` 2건만 FAIL(Task 4), 나머지 PASS.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/db/sql.py OpenMascotAI_Server/Core/memory/service.py OpenMascotAI_Server/Core/server/handlers/conversation.py OpenMascotAI_Server/tests
git commit -m "feat(server): 새 대화 시작=새 세션(빈 세션 재사용)·세션 목록/전환/이름/삭제·전체 삭제의 세션 리셋 (스펙 2026-10-08 §4-1)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 4: 기억 — 노출 규칙·히스토리 세션 고정·뷰 키·추출 배치 절단·lead-in·패치 가드

**Files:**
- Modify: `OpenMascotAI_Server/Core/memory/facts.py` (`select_visible_facts`, `_assemble_memory_block`, `fetch_chat_context`)
- Modify: `OpenMascotAI_Server/Core/memory/extract.py` (`_attach_lead_ins`, `run_pending_extraction`)
- Modify: `OpenMascotAI_Server/Core/db/sql_memory.py` (`fetch_logs_for_extraction`, `fetch_log_before`, `apply_fact_patch`)
- Modify: `OpenMascotAI_Server/Core/memory/service.py` (`list_facts`, `_list_fail`)
- Modify: `tests/db/test_memory.py:335`, `tests/db/test_sql_memory.py:55`
- Test: `OpenMascotAI_Server/tests/memory/test_sessions_memory.py` (신규)

- [ ] **Step 1: 실패 테스트**

`tests/memory/test_sessions_memory.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_sessions_memory.py
# 대화 세션과 기억(스펙 2026-10-08 chat-sessions §4-4) — 노출 규칙(현재 세션 창 안 출처만 숨김)·히스토리는 현재 세션·
# 뷰 시작점은 세션별·추출 배치는 세션이 바뀌는 지점에서 절단·lead-in은 같은 세션·근거 로그가 지워진 패치는 폐기.
# ──────────────────────────────────────────────────────────────────────────────
import json

import pytest

import Core.memory.extract as extract
import Core.memory.facts as memory
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.memory import service as memory_service


class FakeTokenizer:
    def encode(self, text):
        return list(text)


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 10)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    extract._batch_failures.clear()
    memory.reset_view_anchors()
    yield DatabaseManager()
    memory.reset_view_anchors()


def _fact(fid, content, sources=(), origin="extracted"):
    return {"id": fid, "content": content, "category": "other", "origin": origin, "sources": list(sources),
            "created_at": "2026-10-08 00:00:00", "updated_at": "2026-10-08 00:00:00"}


def _add_fact(db, content, sources):
    db.apply_fact_patch({"add": [{"content": content, "category": "event"}], "update": [], "delete": []},
                        source_log_ids=list(sources), watermark=db.fetch_memory_state()["last_fact_log_id"])


def _patch_json(add=()):
    return json.dumps({"add": list(add), "update": [], "delete": []}, ensure_ascii=False)


# ── 노출 규칙 ────────────────────────────────────────────────────────────────

def test_visible_facts_hide_only_sources_inside_the_current_window():
    facts = [_fact(1, "현재 세션 창 안", sources=[12]), _fact(2, "다른 세션 원문", sources=[13]),
             _fact(3, "경계 앞", sources=[5]), _fact(4, "직접", sources=[12], origin="user")]
    out = memory.select_visible_facts(facts, 10, window_log_ids={11, 12})
    assert [f["id"] for f in out] == [4, 2, 3]
    assert [f["id"] for f in memory.select_visible_facts(facts, 10)] == [4, 3]        # 종전 규칙(한 줄기)


def test_facts_from_another_session_are_visible_and_own_session_facts_hidden(db):
    db.insert_log("나 고양이 모모 키워", "귀엽겠다", "neutral")                          # 세션 1, log 1
    _add_fact(db, "사용자는 고양이 모모를 키운다", [1])
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), 400)
    assert "모모" not in block                                                          # 원문이 창 안
    db.start_new_conversation()                                                         # 세션 2
    db.insert_log("안녕", "안녕!", "neutral")                                            # log 2
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), 400)
    assert "모모" in block                                                              # 다른 세션 원문 → 노출
    db.switch_session(1)
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), 400)
    assert "모모" not in block                                                          # 돌아오면 다시 숨김


def test_list_facts_visibility_follows_the_current_session(db):
    db.insert_log("u", "a", "neutral")
    _add_fact(db, "세션 1 사실", [1])
    assert memory_service.list_facts()["facts"][0]["visible"] is False
    db.start_new_conversation()
    out = memory_service.list_facts()
    assert out["facts"][0]["visible"] is True and out["current_session_id"] == 2


# ── 히스토리·뷰 ──────────────────────────────────────────────────────────────

def test_fetch_chat_context_reads_the_current_session_and_reports_it(db):
    db.insert_log("세션1", "a", "neutral")
    db.start_new_conversation()
    db.insert_log("세션2", "a", "neutral")
    info = {}
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), 400, view_info=info)
    assert [m["content"] for m in messages if m["role"] == "user"] == ["세션2"] and info["session_id"] == 2
    db.switch_session(1)
    info = {}
    messages, _ = memory.fetch_chat_context(db, FakeTokenizer(), 400, view_info=info)
    assert [m["content"] for m in messages if m["role"] == "user"] == ["세션1"] and info["session_id"] == 1


def test_trimming_moves_only_the_current_sessions_boundary(db):
    for _ in range(10):
        db.insert_log("aaaa", "aaaa", "neutral")       # 80토큰 > 예산 40 → 트리밍
    db.start_new_conversation()
    db.switch_session(1)
    memory.fetch_chat_context(db, FakeTokenizer(), 80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    db.switch_session(2)
    assert db.fetch_memory_state()["window_start_log_id"] == 0


def test_view_anchor_is_kept_per_session(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    for i in range(1, 11):
        db.insert_log(f"u{i:03d}", f"a{i:03d}", "neutral")
    view = lambda: memory.fetch_chat_context(db, FakeTokenizer(), 400, view_reserve_tokens=320)[0]
    assert view()[0]["content"] == "u008"                      # 뷰 예산 40 → VIEW_CHUNK_RATIO까지 줄여 3쌍
    db.start_new_conversation()
    assert view() == []                                        # 새 세션 — 다른 키
    for i in range(11, 21):
        db.insert_log(f"u{i:03d}", f"a{i:03d}", "neutral")
    assert view()[0]["content"] == "u018"
    db.switch_session(1)
    assert view()[0]["content"] == "u008"                      # 세션 1의 시작점은 그대로


# ── 추출 ─────────────────────────────────────────────────────────────────────

def test_extraction_rows_carry_the_session(db):
    db.insert_log("u", "a", "neutral")
    assert set(db.fetch_logs_for_extraction(0, 10)[0]) == {"id", "user", "assistant", "userTime", "sessionId"}


def test_extraction_batch_stops_where_the_session_changes(db):
    db.insert_log("세션1 말", "a", "neutral")
    db.start_new_conversation()
    db.insert_log("세션2 말", "a", "neutral")
    called = []
    assert extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json()) is True
    assert "세션1 말" in called[0][1]["content"] and "세션2 말" not in called[0][1]["content"]
    assert db.fetch_memory_state()["last_fact_log_id"] == 1
    assert extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json()) is True
    assert "세션2 말" in called[1][1]["content"] and db.fetch_memory_state()["last_fact_log_id"] == 2


def test_cut_batch_runs_even_below_min_pairs(db):
    """API 묶음 추출(min_pairs)이어도 세션이 바뀌어 잘린 배치는 더 커질 수 없으니 바로 돈다."""
    db.insert_log("세션1 말", "a", "neutral")
    db.start_new_conversation()
    db.insert_log("세션2 말", "a", "neutral")
    called, meta = [], {}
    assert extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json(),
                                          min_pairs=3, meta=meta) is True
    assert len(called) == 1 and not meta.get("deferred")


def test_lead_in_only_from_the_same_session(db):
    db.insert_log(memory.BACKGROUND_EVENT_USER, "카톡 보시네요?", "neutral",
                  "2026-10-08 10:00:00", "2026-10-08 10:00:00")
    db.advance_fact_watermark(1)
    db.start_new_conversation()
    db.insert_log("응 여친이랑", "오!", "neutral", "2026-10-08 10:01:00", "2026-10-08 10:01:00")
    called = []
    extract.run_pending_extraction(db, lambda m: called.append(m) or _patch_json())
    assert "먼저 건넨 말" not in called[0][1]["content"]


def test_patch_is_discarded_when_its_session_was_deleted_during_the_llm_call(db, monkeypatch):
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db.insert_log("u1", "a1", "neutral")                        # 세션 1, log 1
    db.start_new_conversation()
    db.insert_log("u2", "a2", "neutral")                        # 세션 2, log 2
    assert extract.run_pending_extraction(db, lambda m: _patch_json()) is True   # 세션 1 배치 → 워터마크 1

    def delete_then_patch(messages):
        assert db.delete_session(2)["ok"] is True
        return _patch_json(add=[{"content": "지워진 대화의 사실", "category": "other"}])

    assert extract.run_pending_extraction(db, delete_then_patch) is False
    assert db.fetch_facts() == [] and extract._batch_failures == {}
    assert db.fetch_memory_state()["last_fact_log_id"] == 1


def test_apply_fact_patch_checks_sources_only_in_cas_mode(db):
    ok = db.apply_fact_patch({"add": [{"content": "근거 없는 사실", "category": "other"}], "update": [], "delete": []},
                             source_log_ids=[42], watermark=0)
    assert ok is True                                                             # 종전 동작(테스트·기억 도구)
    ok = db.apply_fact_patch({"add": [{"content": "x", "category": "other"}], "update": [], "delete": []},
                             source_log_ids=[43], watermark=1, expected_watermark=0)
    assert ok is False
    assert [f["content"] for f in db.fetch_facts()] == ["근거 없는 사실"]
    assert db.fetch_memory_state()["last_fact_log_id"] == 0
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/memory/test_sessions_memory.py -q`
Expected: 전부 FAIL(`TypeError: window_log_ids`, 세션 섞임, `sessionId` 없음 등).

- [ ] **Step 3: `facts.py` 구현**

`select_visible_facts`를 교체:
```python
def select_visible_facts(facts, window_start_log_id, window_log_ids=None):
    """프롬프트에 노출할 사실 — 직접 작성(user)이거나, 출처가 없거나, 출처 로그가 전부 창 밖.

    아직 창 안에 원문이 있는 사실은 숨긴다: 원문과 중복이고, 매 턴 system이 바뀌면 llama.cpp KV 캐시 프리픽스가 깨진다.
    window_log_ids(스펙 2026-10-08 chat-sessions §4-4): 현재 세션 창 안 로그 id 집합 — 주어지면 출처가 경계 뒤이면서 이 집합에
    든 사실만 숨긴다(다른 세션의 원문은 창에 없으니 노출). None이면 종전 규칙(모든 로그를 한 줄기로 본다).
    정렬은 분류 순서(FACT_CATEGORIES) → id 오름차순.
    """
    visible = []
    for f in facts:
        sources = f.get("sources") or []
        if f.get("origin") == "user" or not sources:
            visible.append(f)
            continue
        if window_log_ids is None:
            hidden = max(sources) > window_start_log_id
        else:
            hidden = any(s > window_start_log_id and s in window_log_ids for s in sources)
        if not hidden:
            visible.append(f)
    return sorted(visible, key=lambda f: (_category_rank(f.get("category")), f["id"]))
```

`_assemble_memory_block`에 `window_log_ids=None`을 더한다:
```python
def _assemble_memory_block(note_block, facts, start, tokenizer, window_log_ids=None) -> str:
    """기억 블록 — 사용자 메모 블록이 앞, start 기준 노출 사실 블록이 뒤(빈 블록은 뺀다, 둘 다 비면 ""). window_log_ids는
    현재 세션 창 안 로그 id(select_visible_facts). fetch_chat_context와 note_guard_drop이 같은 함수로 만들어 바이트 단위로 같다."""
    if not server_config.LLM.MEMORY_ENABLE:
        return ""
    visible = select_visible_facts(facts, start, window_log_ids)
    ...
```

`fetch_chat_context` 본문에서 다음 줄들을 바꾼다(docstring에는 "히스토리는 현재 세션(state["current_session_id"])만 읽고, 그 id를 view_info["session_id"]로 돌려준다 — 턴은 그 id로 record_log한다(스펙 2026-10-08 §4-2). 뷰 시작점 키와 사실 노출 집합도 세션별이다" 문단을 더한다):
```python
    state = db.fetch_memory_state()
    session_id = int(state.get("current_session_id") or 0)
    pairs = db.fetch_logs_after(state["window_start_log_id"], session_id or None)
    window_ids = {p["id"] for p in pairs}        # 현재 세션 창 안 로그 — 사실 노출 판정(스펙 2026-10-08 §4-4), 추가 조회 없음
    ...
        facts_pre = format_memory_block(select_visible_facts(facts, state["window_start_log_id"], window_ids),
                                        tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS)
    ...
        if persist:
            db.update_memory_window_start(new_start, session_id or None)
    ...
    if view_info is not None:
        view_info["window_pairs"] = list(kept)
        view_info["session_id"] = session_id     # 턴이 기록까지 들고 가는 세션(스펙 2026-10-08 §4-2)
    ...
        key = f"{'replay' if replay_tools else 'plain'}:{int(view_reserve_tokens)}:{view_key}:s{session_id}"
    ...
    memory_block = _assemble_memory_block(note_block, facts, effective_start, tokenizer, window_ids)
    if view_info is not None and "key" in view_info:
        view_info["memory_block"] = memory_block
        view_info["memory_block_for"] = lambda start: _assemble_memory_block(note_block, facts, start, tokenizer, window_ids)
```
`_pinned_view` docstring에 "key에는 세션 id가 들어 있어(fetch_chat_context) 세션이 바뀌면 새 시작점을 잡는다"를 더한다.

- [ ] **Step 4: `sql_memory.py` 구현**

`fetch_logs_for_extraction`의 SELECT를 `"SELECT id, user, assistant, userTime, sessionId FROM logs "`로(docstring에 "sessionId는 추출기가 배치를 세션이 바뀌는 지점에서 자르는 데 쓴다" 추가).

`fetch_log_before`:
```python
    def fetch_log_before(self, log_id: int, session_id=None):
        """id가 log_id보다 작은 가장 최근 로그 1행(id·user·assistant·userTime) 또는 None. session_id가 주어지면 그 세션 안에서만
        (lead-in은 같은 대화의 발화여야 한다, 스펙 2026-10-08 §4-4). 워터마크 이전 행이어도 된다(스펙 2026-09-11 observe-memory §3-4)."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            if session_id is None:
                cur.execute("SELECT id, user, assistant, userTime FROM logs WHERE id < ? ORDER BY id DESC LIMIT 1",
                            (int(log_id),))
            else:
                cur.execute("SELECT id, user, assistant, userTime FROM logs WHERE id < ? AND sessionId = ? "
                            "ORDER BY id DESC LIMIT 1", (int(log_id), int(session_id)))
            row = cur.fetchone()
            cur.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 직전 로그 조회 실패: {e}")
            return None
        finally:
            self.close()
```

`apply_fact_patch`의 `try:` 바로 안, delete 루프 앞에 가드를 넣는다(docstring에 한 문단 추가: "expected_watermark가 주어진 CAS 모드에서는 출처 로그가 전부 아직 있는지 먼저 본다 — 하나라도 없으면(LLM 호출 중 그 세션이 지워짐) 아무것도 쓰지 않고 False(스펙 2026-10-08 §4-4). None 모드(테스트·기억 도구의 빈 출처)는 검사하지 않는다."):
```python
            if expected_watermark is not None and source_log_ids:
                ids = sorted({int(i) for i in source_log_ids})
                marks = ",".join("?" * len(ids))
                n = cur.execute(f"SELECT COUNT(*) FROM logs WHERE id IN ({marks})", ids).fetchone()[0]
                if int(n) != len(ids):
                    cur.close()
                    return False
```

- [ ] **Step 5: `extract.py` 구현**

`_attach_lead_ins`의 `prev = db.fetch_log_before(row["id"])`를 `prev = db.fetch_log_before(row["id"], row.get("sessionId"))`로.

함수 추가(`_attach_lead_ins` 위):
```python
def _same_session_prefix(rows):
    """배치를 첫 행의 세션이 바뀌는 지점에서 자른다(스펙 2026-10-08 chat-sessions §4-4) — 한 배치의 쌍은 한 대화여야 LLM이
    흐름을 한 흐름으로 읽는다. 나머지 세션의 행은 다음 배치가 이어서 본다."""
    if not rows:
        return rows
    first = rows[0].get("sessionId")
    for i, row in enumerate(rows):
        if row.get("sessionId") != first:
            return rows[:i]
    return rows
```

`run_pending_extraction`의 배치 루프를:
```python
        pairs = []
        batch_closed = False
        for _ in range(MEMORY_SKIP_BATCH_LIMIT):
            raw_rows = db.fetch_logs_for_extraction(after_id, cfg.MEMORY_EXTRACT_MAX_PAIRS)
            if not raw_rows:
                return False
            rows = _same_session_prefix(raw_rows)
            # 창이 꽉 찼거나 세션이 바뀌어 잘렸으면 이 배치는 더 커질 수 없다 — 묶음 추출(min_pairs)도 기다리지 않는다
            batch_closed = len(raw_rows) >= cfg.MEMORY_EXTRACT_MAX_PAIRS or len(rows) < len(raw_rows)
            watermark = rows[-1]["id"]
            pairs = [r for r in rows if r["user"] != memory.BACKGROUND_EVENT_USER]
            if pairs:
                break
            if not db.advance_fact_watermark(watermark):
                return False
            after_id = watermark
```
이어지는 `if len(pairs) < min_pairs and len(rows) < cfg.MEMORY_EXTRACT_MAX_PAIRS:`를 `if len(pairs) < min_pairs and not batch_closed:`로. 패치 적용 실패 분기를:
```python
        if not db.apply_fact_patch(patch, [p["id"] for p in pairs], watermark, expected_watermark=after_id):
            if (db.fetch_memory_state()["last_fact_log_id"] != after_id
                    or not db.logs_exist([p["id"] for p in pairs])):
                # CAS 미스(로그 전체 삭제 등)거나 근거 로그가 지워졌다(세션 삭제) — 모델 결함이 아니므로 실패로 세지 않는다
                print(f"⚠️ [기억] 워터마크가 바뀌었거나 근거 로그가 지워짐 — 이번 패치 폐기 (기준 log id {after_id})")
                return False
```
docstring의 Args `db:` 줄에 `logs_exist`를 더한다.

- [ ] **Step 6: `service.py` `list_facts`**

```python
        state = db.fetch_memory_state()
        facts = db.fetch_facts()
        # 노출 여부는 메인 서버가 프롬프트를 만들 때 쓰는 함수·같은 집합(현재 세션 창 안 로그)으로 판정한다
        window_ids = {r["id"] for r in db.fetch_logs_after(state["window_start_log_id"],
                                                             state["current_session_id"] or None)}
        visible = {f["id"] for f in memory.select_visible_facts(facts, state["window_start_log_id"], window_ids)}
        for f in facts:
            f["visible"] = f["id"] in visible
        return {"ok": True, "error": None, "enabled": bool(cfg.MEMORY_ENABLE),
                "count": len(facts), "max": cfg.MEMORY_FACTS_MAX_COUNT,
                "current_session_id": state["current_session_id"],
                "window_start_log_id": state["window_start_log_id"],
                "last_fact_log_id": state["last_fact_log_id"], "facts": facts}
```
`_list_fail`에 `current_session_id=0`을 더한다.

- [ ] **Step 7: 기존 테스트 갱신**

- `tests/db/test_memory.py:335`: `lambda v: calls.append(v) or real(v)` → `lambda v, s=None: calls.append(v) or real(v, s)`.
- `tests/db/test_sql_memory.py:55`: 집합에 `"sessionId"` 추가.

- [ ] **Step 8: 통과 확인**

Run: `python -m pytest tests/memory tests/db tests/llm/test_context_guard.py tests/server/test_prefix_warmup.py -q`
Expected: 전부 PASS(Task 3에서 남겨 둔 2건 포함).

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Core/memory/facts.py OpenMascotAI_Server/Core/memory/extract.py OpenMascotAI_Server/Core/db/sql_memory.py OpenMascotAI_Server/Core/memory/service.py OpenMascotAI_Server/tests/memory/test_sessions_memory.py OpenMascotAI_Server/tests/db/test_memory.py OpenMascotAI_Server/tests/db/test_sql_memory.py
git commit -m "feat(server): 기억을 세션에 맞춤 — 창 안 출처만 숨김·히스토리 세션 고정·뷰 키 세션별·추출 배치 절단·근거 로그 가드 (스펙 2026-10-08 §4-4)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---

### Task 5: `session_service` — 제목 규칙과 세션 서비스 5종

**Files:**
- Create: `OpenMascotAI_Server/Core/memory/session_service.py`
- Modify: `OpenMascotAI_Server/Core/memory/service.py` (`start_new_conversation` → 위임)
- Test: `OpenMascotAI_Server/tests/memory/test_session_service.py` (신규)

- [ ] **Step 1: 실패 테스트**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_session_service.py
# Core/memory/session_service — 제목 규칙(자동 24자·손 1~40자)과 세션 서비스(목록·새로·전환·이름·삭제). HTTP 계층 없이 함수만
# 실 tmp SQLite로 부른다(라우트는 tests/manager/test_routes_sessions.py, WS는 tests/server/test_ws_sessions.py).
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.memory import session_service


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    return DatabaseManager()


def test_auto_title_rules():
    assert session_service.auto_title("  오늘\n뭐 먹지?   라면  ") == "오늘 뭐 먹지? 라면"
    assert session_service.auto_title("가" * 40) == "가" * session_service.TITLE_AUTO_CHARS
    assert session_service.auto_title("   ") == "" and session_service.auto_title(None) == ""


def test_clean_title_rules():
    assert session_service.clean_title(" 제목\n둘째 줄 ") == "제목 둘째 줄"
    assert session_service.clean_title("") is None and session_service.clean_title("   ") is None
    assert session_service.clean_title("가" * 41) is None and session_service.clean_title("가" * 40) == "가" * 40
    assert session_service.clean_title(5) is None


def test_list_new_switch_rename_delete_roundtrip(db):
    out = session_service.list_sessions()
    assert out["ok"] is True and out["current_session_id"] == 1 and [s["id"] for s in out["sessions"]] == [1]
    assert session_service.new_session() == {"ok": True, "error": None, "session_id": 1, "created": False,
                                             "boundary_log_id": 0}
    db.insert_log("u", "a", "neutral", title_hint=session_service.auto_title("첫 말"))
    out = session_service.new_session()
    assert out["ok"] is True and out["session_id"] == 2 and out["created"] is True
    assert session_service.switch_session(1) == {"ok": True, "error": None, "session_id": 1}
    assert session_service.rename_session(2, " 새 이름 ") == {"ok": True, "error": None, "title": "새 이름"}
    assert [s["title"] for s in session_service.list_sessions()["sessions"]] == ["새 이름", "첫 말"]
    out = session_service.delete_session(2)
    assert out == {"ok": True, "error": None, "current_session_id": 1, "deleted_logs": 0, "deleted_facts": 0}
    assert [s["id"] for s in session_service.list_sessions()["sessions"]] == [1]


@pytest.mark.parametrize("bad", [None, "", "x", 0, -1, True, 2.5])
def test_bad_session_ids_are_rejected_without_touching_db(db, bad):
    assert session_service.switch_session(bad)["ok"] is False
    assert session_service.rename_session(bad, "t")["ok"] is False
    assert session_service.delete_session(bad)["ok"] is False
    assert db.fetch_memory_state()["current_session_id"] == 1


def test_missing_session_and_bad_title_are_reported(db):
    out = session_service.switch_session(999)
    assert out["ok"] is False and "999" in out["error"] and out["error_i18n"]["args"] == ["999"]
    assert session_service.rename_session(1, "   ")["ok"] is False
    assert session_service.rename_session(1, "가" * 41)["ok"] is False
    assert session_service.delete_session(999)["ok"] is False


def test_failures_are_reported_not_raised(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert session_service.list_sessions()["ok"] is False
    assert session_service.new_session()["ok"] is False
    assert session_service.switch_session(1)["ok"] is False
    assert session_service.rename_session(1, "t")["ok"] is False
    assert session_service.delete_session(1)["ok"] is False


def test_unopenable_db_is_reported(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path))        # 디렉터리 — 열 수 없다
    out = session_service.list_sessions()
    assert out["ok"] is False and "열 수 없" in out["error"] and out["sessions"] == []
    assert session_service.new_session()["ok"] is False
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/memory/test_session_service.py -q`
Expected: `ModuleNotFoundError: Core.memory.session_service`.

- [ ] **Step 3: `Core/memory/session_service.py` 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/memory/session_service.py
# 대화 세션 서비스(스펙 2026-10-08 chat-sessions §4-3·§4-5) — 제목 규칙(자동 제목 24자·손 제목 1~40자)과 목록·새로·전환·이름·
# 삭제. 메인 서버 WS 핸들러(server/handlers/sessions·conversation)와 관리 라우트(manager/routes/sessions·memory)가 같은 함수를
# 부른다. 전부 동기 함수(asyncio.to_thread로 부른다). memory/service와 같은 관례: 실패는 {ok: False, error[, error_i18n]},
# 예외를 내지 않는다, DatabaseManager는 함수 안에서 임포트한다(DB 없는 환경에서도 앱이 뜨게). 메인 서버는 턴마다 DB를 다시
# 읽으므로 어느 쪽에서 불러도 다음 턴부터 반영된다.
# EN: Conversation-session service shared by the WS handlers and the manager routes — title rules (auto title from the
#     first user line, hand-edited title limits) and list/new/switch/rename/delete. Returns {ok, error[, error_i18n]}
#     dicts, never raises.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import re

from Core.runtime.ui_text import UiText, ui_str, ui_text

logger = logging.getLogger("system.manager.sessions")

TITLE_AUTO_CHARS = 24      # 자동 제목 글자 수 — 첫 사용자 말의 앞부분(스펙 §4-3)
TITLE_MAX_CHARS = 40       # 손 제목 상한(초과는 거부 — 사용자가 알아야 한다)
_WS = re.compile(r"\s+")


def _fail(error, **extra) -> dict:
    """실패 응답 — memory/service._fail과 같은 규칙(값이 끼는 문구면 error_i18n 템플릿). service가 이 모듈을 임포트하므로 복제."""
    out = {"ok": False, "error": error, **extra}
    if isinstance(error, UiText):
        out["error"], out["error_i18n"] = str.__str__(error), dict(error.i18n)
    return out


def auto_title(user_text) -> str:
    """첫 사용자 말 → 자동 제목: 줄바꿈·연속 공백을 공백 하나로, 앞뒤 공백 제거, 앞 TITLE_AUTO_CHARS자. 비면 ""(제목을 채우지 않는다)."""
    if not isinstance(user_text, str):
        return ""
    return _WS.sub(" ", user_text).strip()[:TITLE_AUTO_CHARS]


def clean_title(title):
    """손 제목 → 정제된 문자열 또는 None(거부: 비문자열·빈 값·TITLE_MAX_CHARS 초과)."""
    if not isinstance(title, str):
        return None
    text = _WS.sub(" ", title).strip()
    if not text or len(text) > TITLE_MAX_CHARS:
        return None
    return text


def _as_id(value):
    """세션 id 인자 → 양의 int, 아니면 None(bool·실수·문자열 거부 — 라우트의 int 변환과 WS 페이로드 둘 다 여기서 거른다)."""
    if isinstance(value, bool) or not isinstance(value, int) or value <= 0:
        return None
    return value


def _open():
    """연결 가능한 DatabaseManager — DB 파일을 못 열면 None(각 메서드는 스스로 연결하므로 확인용 연결은 바로 닫는다)."""
    from Core.db.sql import DatabaseManager
    db = DatabaseManager()
    if not db.connect():
        return None
    db.close()
    return db


def list_sessions() -> dict:
    """{ok, error, current_session_id, sessions:[{id, title, created_at, updated_at, count}]} — updated_at 내림차순."""
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), current_session_id=0, sessions=[])
        out = db.list_sessions()
        if out is None:
            return _fail(ui_str("대화 목록을 읽지 못했습니다"), current_session_id=0, sessions=[])
        return {"ok": True, "error": None, **out}
    except Exception as e:
        logger.exception("대화 목록 조회 중 오류")
        return _fail(str(e), current_session_id=0, sessions=[])


def new_session() -> dict:
    """새 대화 시작 — 현재 세션이 비어 있으면 재사용(created False), 아니면 새 세션을 현재로. {ok, error, session_id, created,
    boundary_log_id(호환용 — 그 시점 마지막 로그 id)}."""
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), session_id=None, created=False, boundary_log_id=None)
        result = db.start_new_conversation()
        if result is None:
            return _fail(ui_str("새 대화를 시작하지 못했습니다"), session_id=None, created=False, boundary_log_id=None)
        logger.info(f"새 대화 시작 — 세션 {result['session_id']}({'새로 만듦' if result['created'] else '빈 세션 재사용'}), "
                    f"마지막 로그 id {result['boundary_log_id']}")
        return {"ok": True, "error": None, **result}
    except Exception as e:
        logger.exception("새 대화 시작 중 오류")
        return _fail(str(e), session_id=None, created=False, boundary_log_id=None)


def switch_session(session_id) -> dict:
    """현재 세션 전환 — {ok, error, session_id}. 없는 세션·이상한 id는 실패."""
    sid = _as_id(session_id)
    if sid is None:
        return _fail(ui_str("세션 번호가 올바르지 않습니다"), session_id=None)
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), session_id=None)
        if not db.switch_session(sid):
            return _fail(ui_text("없는 대화입니다 (id={0})", sid), session_id=None)
        logger.info(f"대화 세션 전환 → {sid}")
        return {"ok": True, "error": None, "session_id": sid}
    except Exception as e:
        logger.exception("대화 세션 전환 중 오류")
        return _fail(str(e), session_id=None)


def rename_session(session_id, title) -> dict:
    """제목 변경 — clean_title로 정제(1~TITLE_MAX_CHARS자). {ok, error, title(저장된 제목)}."""
    sid = _as_id(session_id)
    if sid is None:
        return _fail(ui_str("세션 번호가 올바르지 않습니다"), title=None)
    cleaned = clean_title(title)
    if cleaned is None:
        return _fail(ui_text("제목은 1~{0}자여야 합니다", TITLE_MAX_CHARS), title=None)
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), title=None)
        if not db.rename_session(sid, cleaned):
            return _fail(ui_text("없는 대화입니다 (id={0})", sid), title=None)
        logger.info(f"대화 세션 {sid} 이름 변경: {cleaned}")
        return {"ok": True, "error": None, "title": cleaned}
    except Exception as e:
        logger.exception("대화 세션 이름 변경 중 오류")
        return _fail(str(e), title=None)


def delete_session(session_id) -> dict:
    """세션 삭제(그 세션 로그와 거기서 추출된 기억) — {ok, error, current_session_id, deleted_logs, deleted_facts}."""
    empty = {"current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
    sid = _as_id(session_id)
    if sid is None:
        return _fail(ui_str("세션 번호가 올바르지 않습니다"), **empty)
    try:
        db = _open()
        if db is None:
            return _fail(ui_str("DB 파일을 열 수 없습니다"), **empty)
        out = db.delete_session(sid)
        if out is None:
            return _fail(ui_str("대화를 지우지 못했습니다"), **empty)
        if not out["ok"]:
            return _fail(ui_text("없는 대화입니다 (id={0})", sid), **empty)
        logger.info(f"대화 세션 {sid} 삭제: 로그 {out['deleted_logs']}건·추출 기억 {out['deleted_facts']}건 "
                    f"→ 현재 세션 {out['current_session_id']}")
        return {"ok": True, "error": None, "current_session_id": out["current_session_id"],
                "deleted_logs": out["deleted_logs"], "deleted_facts": out["deleted_facts"]}
    except Exception as e:
        logger.exception("대화 세션 삭제 중 오류")
        return _fail(str(e), **empty)
```

- [ ] **Step 4: `service.py`의 `start_new_conversation`을 위임으로**

```python
def start_new_conversation() -> dict:
    """새 대화 시작 — session_service.new_session과 같다(관리 API POST /api/memory/new-conversation과 메인 서버 WS op
    new_conversation이 이 이름으로 부른다). 현재 세션이 비어 있으면 재사용, 아니면 새 세션(스펙 2026-10-08 §4-1)."""
    return session_service.new_session()
```
파일 위 import에 `from Core.memory import session_service` 추가(머리글 주석의 "새 대화 시작" 설명도 "session_service.new_session 위임"으로).

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/memory -q`
Expected: 전부 PASS.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/memory/session_service.py OpenMascotAI_Server/Core/memory/service.py OpenMascotAI_Server/tests/memory/test_session_service.py
git commit -m "feat(server): session_service — 제목 규칙과 대화 세션 목록·새로·전환·이름·삭제 서비스 (스펙 2026-10-08 §4-3·§4-5)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 6: `record_log` 세션·제목 힌트 + 턴이 시작 때 세션을 기록까지 들고 가기

**Files:**
- Modify: `OpenMascotAI_Server/Core/server/handlers/common.py:70-105`
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat.py` (`_handle_chat_body` 129-182, `_ChatStreamResult`, `_finish_chat_stream`, `_handle_chat_streaming`)
- Modify: `OpenMascotAI_Server/Core/server/handlers/chat_support.py:59-111`
- Modify: `OpenMascotAI_Server/Core/jarvis/turn.py` (`_prepare_tool_context` 801-813, `_run_jarvis_chat` 1002-1004, `_stream_finalize` 1374-1376)
- Test: `OpenMascotAI_Server/tests/server/test_ws_sessions.py` (신규)

- [ ] **Step 1: 실패 테스트**

`tests/server/test_ws_sessions.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_sessions.py
# 대화 세션(스펙 2026-10-08 chat-sessions §4-2·§5-1) — record_log의 세션·자동 제목, 턴이 시작 때 읽은 세션으로 기록,
# WS op session_list/switch/rename/delete, log_query_result의 session_id.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import sqlite3
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.handlers.chat as chat_handler
from Core.db.sql import DatabaseManager
from Core.memory.facts import BACKGROUND_EVENT_USER
from Core.server.handlers.common import record_log


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


@pytest.fixture
def db_env(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    db = DatabaseManager()
    assert db.connect() is True
    db.close()
    return db


def _rows():
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        return [dict(r) for r in conn.execute("SELECT id, user, sessionId FROM logs ORDER BY id")]
    finally:
        conn.close()


def _titles(db):
    return {s["id"]: s["title"] for s in db.list_sessions()["sessions"]}


# ── record_log(스펙 §4-2·§4-3) ────────────────────────────────────────────────

def test_record_log_uses_the_given_session_and_fills_its_title(db_env):
    db = db_env
    db.insert_log("먼저", "응", "neutral")                       # 세션 1(제목 없음 — 힌트 없이 넣었다)
    db.start_new_conversation()                                  # 세션 2가 현재
    ws = FakeWebSocket()
    asyncio.run(record_log("옛 대화 이어서\n둘째  줄", "응", "Neutral", ws=ws, session_id=1))
    assert ws.sent[0]["log"]["session_id"] == 1
    assert _titles(db)[1] == "옛 대화 이어서 둘째 줄"              # 세션 1 제목 자동(24자 안)
    asyncio.run(record_log("새 세션 말", "응", "Neutral", ws=ws))    # 미지정 → 현재(2)
    assert ws.sent[1]["log"]["session_id"] == 2 and _titles(db)[2] == "새 세션 말"


def test_record_log_background_rows_do_not_title_the_session(db_env):
    asyncio.run(record_log(BACKGROUND_EVENT_USER, "먼저 말 걸기", "Neutral"))
    assert _titles(db_env) == {1: ""}
    asyncio.run(record_log("진짜 사용자 말", "응", "Neutral"))
    assert _titles(db_env) == {1: "진짜 사용자 말"}


# ── 턴은 시작 때 읽은 세션에 기록한다(스펙 §4-2) ──────────────────────────────

@pytest.fixture
def chat_env(db_env, monkeypatch):
    """순수 대화 경로 대역(tests/server/test_server_logging.chat_env와 같다) — fetch_chat_context 대역이 view_info에 세션 1을 적는다."""
    monkeypatch.setattr(server_config.LLM, "CHAT_WEB_TOOLS", False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False, raising=False)
    monkeypatch.setattr(server_config.LLM, "STREAM_CHAT", False, raising=False)
    monkeypatch.setattr(chat_handler.analyzer, "analyze_emotion", lambda text: "Joy")

    def fake_fetch(db, tokenizer, ctx, **kw):
        kw["view_info"]["session_id"] = 1          # 턴 시작 때 읽은 세션 = 1
        return [], ""

    monkeypatch.setattr(chat_handler.memory, "fetch_chat_context", fake_fetch)
    monkeypatch.setattr(chat_handler.jarvis_turn.context_guard, "measure_prompt_tokens", lambda *a, **k: None)
    monkeypatch.setattr(chat_handler, "generate_llm_response", lambda **kw: "답이에요")
    return db_env


def test_plain_chat_records_into_the_session_read_at_turn_start(chat_env):
    db = chat_env
    db.insert_log("먼저", "응", "neutral")
    db.start_new_conversation()                                  # 답하는 사이 세션이 2로 바뀌었다고 치자
    asyncio.run(chat_handler.handle_chat(FakeWebSocket(), {"text": "옛 대화 이어서"}))
    rows = _rows()
    assert rows[-1]["user"] == "옛 대화 이어서" and rows[-1]["sessionId"] == 1
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/server/test_ws_sessions.py -q`
Expected: 3 FAIL(`record_log() got an unexpected keyword 'session_id'`, 세션 2에 기록됨).

- [ ] **Step 3: `common.py`**

import에 추가:
```python
import Core.memory.facts as memory
from Core.memory import session_service
```
`_insert_and_fetch_log`·`record_log`를 교체:
```python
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
    바뀌어도 그 턴의 기록은 원래 세션에 남는다. None이면(관찰·알림·외부 트리거·첫 인사) 기록 시점의 현재 세션.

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
```

- [ ] **Step 4: `chat_support.py`**

`_finalize_chat` 시그니처를 `(websocket, data, text, reply_text, extra_log_line="", tool_turn=None, session_id=None)`로, docstring에 `session_id는 턴 시작 때 읽은 세션(스펙 2026-10-08 §4-2) — record_log로 그대로 넘긴다` 추가, `record_log(...)` 호출에 `session_id=session_id` 추가.

- [ ] **Step 5: `chat.py`**

`_handle_chat_body` 129~141줄:
```python
    await websocket.send_json({"op": "status", "stage": "fetch_context"})
    db = DatabaseManager()
    view_info = {}      # fetch_chat_context가 이번 턴의 세션 id를 적는다 — 기록까지 들고 간다(스펙 2026-10-08 §4-2)
    try:
        recent_logs, memory_block = await asyncio.to_thread(
            memory.fetch_chat_context, db, llm_payload.GLOBAL_TOKENIZER, cs._context_tokens(), view_info=view_info
        )
    ...
    session_id = view_info.get("session_id")
```
`_handle_chat_streaming(...)` 호출에 `session_id=session_id`, `cs._finalize_chat(websocket, data, text, llm_res, session_id=session_id)`.
`_ChatStreamResult`에 마지막 필드 `session_id: object = None   # 턴 시작 때 읽은 세션(스펙 2026-10-08 §4-2)` 추가.
`_finish_chat_stream`의 `record_log(...)`에 `session_id=result.session_id` 추가.
`_handle_chat_streaming` 시그니처 끝에 `session_id=None` 추가(docstring 한 줄), `_ChatStreamResult(..., emitter=emitter, session_id=session_id)`.

- [ ] **Step 6: `jarvis/turn.py`**

`_prepare_tool_context`의 반환 SimpleNamespace에 `session_id=view_info.get("session_id"),   # 턴 시작 때 읽은 세션 — 기록까지(스펙 2026-10-08 §4-2)` 추가.
`_run_jarvis_chat`의 `cs._finalize_chat(websocket, data, text, reply_text, extra_log_line=..., tool_turn=..., session_id=getattr(ctx, "session_id", None))`.
`_stream_finalize`의 `record_log(...)`에 `session_id=getattr(state.ctx, "session_id", None)` 추가.

- [ ] **Step 7: 통과 확인**

Run: `python -m pytest tests/server/test_ws_sessions.py tests/server/test_ws_log_added.py tests/server/test_server_logging.py tests/server/test_ws_chat_stream.py tests/server/test_ws_chat_jarvis.py tests/server/test_ws_chat_jarvis_stream.py tests/server/test_ws_chat_jarvis_new_tools.py tests/server/test_ws_chat_web_tools.py -q`
Expected: 전부 PASS.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/common.py OpenMascotAI_Server/Core/server/handlers/chat.py OpenMascotAI_Server/Core/server/handlers/chat_support.py OpenMascotAI_Server/Core/jarvis/turn.py OpenMascotAI_Server/tests/server/test_ws_sessions.py
git commit -m "feat(server): record_log 세션·자동 제목 힌트, 턴이 시작 때 읽은 세션으로 기록 (스펙 2026-10-08 §4-2·§4-3)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---

### Task 7: WS op `session_list/switch/rename/delete` + `log_query_result.session_id`

**Files:**
- Create: `OpenMascotAI_Server/Core/server/handlers/sessions.py`
- Modify: `OpenMascotAI_Server/Core/server/ws_loop.py:40-94`
- Modify: `OpenMascotAI_Server/Core/server/handlers/logs.py`
- Modify: `tests/server/test_ws_logs.py:202,243-244`, `tests/server/test_ws_new_conversation.py`
- Test: `OpenMascotAI_Server/tests/server/test_ws_sessions.py` (이어서)

- [ ] **Step 1: 실패 테스트** — `tests/server/test_ws_sessions.py` 끝에 추가:

```python
# ── WS op(스펙 §5-1) ──────────────────────────────────────────────────────────

import Core.server.ws_loop as ws_loop
from Core.server.handlers import logs as logs_handler, sessions as sessions_handler


def test_session_ops_are_wired_like_log_ops():
    assert {"session_list", "session_switch", "session_rename", "session_delete"} <= set(ws_loop.HANDLERS)


def test_session_list_switch_rename_delete_roundtrip(db_env):
    db = db_env
    db.insert_log("첫 말", "응", "neutral", title_hint="첫 말")
    db.start_new_conversation()
    ws = FakeWebSocket()
    asyncio.run(sessions_handler.handle_session_list(ws, {"request_id": "l1"}))
    res = ws.sent[0]
    assert res["op"] == "session_list_result" and res["request_id"] == "l1" and res["ok"] is True
    assert res["current_session_id"] == 2 and [s["id"] for s in res["sessions"]] == [2, 1]
    assert set(res["sessions"][0]) == {"id", "title", "created_at", "updated_at", "count"}

    asyncio.run(sessions_handler.handle_session_switch(ws, {"request_id": "s1", "session_id": 1}))
    assert ws.sent[1] == {"op": "session_switch_result", "request_id": "s1", "ok": True, "session_id": 1, "error": None}
    assert db.fetch_memory_state()["current_session_id"] == 1

    asyncio.run(sessions_handler.handle_session_rename(ws, {"request_id": "r1", "session_id": 2, "title": " 둘째 "}))
    assert ws.sent[2] == {"op": "session_rename_result", "request_id": "r1", "ok": True, "title": "둘째", "error": None}

    asyncio.run(sessions_handler.handle_session_delete(ws, {"request_id": "d1", "session_id": 2}))
    assert ws.sent[3] == {"op": "session_delete_result", "request_id": "d1", "ok": True, "current_session_id": 1,
                          "error": None}
    assert [s["id"] for s in db.list_sessions()["sessions"]] == [1]


def test_session_ops_report_bad_input_and_db_failure(db_env, monkeypatch):
    ws = FakeWebSocket()
    asyncio.run(sessions_handler.handle_session_switch(ws, {"session_id": 999}))
    assert ws.sent[0]["ok"] is False and ws.sent[0]["session_id"] is None and "999" in ws.sent[0]["error"]
    asyncio.run(sessions_handler.handle_session_rename(ws, {"request_id": 5, "session_id": 1, "title": ""}))
    assert ws.sent[1]["ok"] is False and ws.sent[1]["request_id"] == "5" and ws.sent[1]["title"] is None
    asyncio.run(sessions_handler.handle_session_delete(ws, {}))
    assert ws.sent[2]["ok"] is False and ws.sent[2]["current_session_id"] is None

    def boom(*a, **k):
        raise RuntimeError("DB 죽음")

    monkeypatch.setattr(sessions_handler.session_service, "list_sessions", boom)
    asyncio.run(sessions_handler.handle_session_list(ws, {"request_id": "l2"}))
    assert ws.sent[3] == {"op": "session_list_result", "request_id": "l2", "ok": False, "current_session_id": 0,
                          "sessions": [], "error": "DB 죽음"}


def test_log_query_result_carries_the_session(db_env):
    db = db_env
    db.insert_log("u1", "a1", "neutral")
    db.start_new_conversation()
    ws = FakeWebSocket()
    asyncio.run(logs_handler.handle_log_query(ws, {"request_id": "q"}))
    res = ws.sent[0]
    assert res["session_id"] == 2 and res["logs"] == [] and res["window_start_log_id"] == 0
    assert set(res) == {"op", "request_id", "logs", "truncated", "window_start_log_id", "session_id"}
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/server/test_ws_sessions.py -q`
Expected: `ImportError: sessions` 등 FAIL.

- [ ] **Step 3: `Core/server/handlers/sessions.py` 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/sessions.py
# WebSocket op "session_list"/"session_switch"/"session_rename"/"session_delete" — 클라 로그 창 왼쪽 목록(스펙 2026-10-08
# chat-sessions §5-1). 로그 op와 같은 규칙: request_id는 common.echo_request_id로 에코, DB 실패여도 반드시 응답(ok=false),
# 본체는 Core/memory/session_service(관리 패널 /api/sessions/*와 같은 함수). ws_loop.HANDLERS가 로그 op처럼 배선한다(연결 큐).
#   session_list   {request_id}                     → {op:"session_list_result", request_id, ok, current_session_id, sessions:[{id, title, created_at, updated_at, count}], error}
#   session_switch {request_id, session_id}         → {op:"session_switch_result", request_id, ok, session_id, error}
#   session_rename {request_id, session_id, title}  → {op:"session_rename_result", request_id, ok, title, error}
#   session_delete {request_id, session_id}         → {op:"session_delete_result", request_id, ok, current_session_id, error}
# error는 실패 사유(ok면 null) — 클라는 쓰지 않아도 되는 추가 필드.
# EN: WS handlers for the client's conversation-session list: list / switch / rename / delete. Thin wrappers over
#     Core/memory/session_service that always reply (ok=false on failure) with the request_id echoed.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging

from fastapi import WebSocket

from Core.memory import session_service
from Core.server.handlers.common import echo_request_id

logger = logging.getLogger("server.handlers")


def _field(data, name):
    """요청 페이로드의 필드(dict가 아니면 None)."""
    return data.get(name) if isinstance(data, dict) else None


async def _call(fn, *args, **fallback):
    """서비스를 스레드에서 부른다 — 예외는 ok=false 응답 재료로 바꾼다(클라 대기 방지)."""
    try:
        return await asyncio.to_thread(fn, *args)
    except Exception as e:      # noqa: BLE001 — 서비스는 예외를 내지 않지만 응답은 반드시 보낸다
        logger.warning(f"⚠️ 세션 op 실패 (ok=false로 응답): {e}")
        return {"ok": False, "error": str(e), **fallback}


async def _reply(websocket: WebSocket, op: str, request_id: str, body: dict):
    """결과 한 건 전송 — 소켓이 닫혔어도 조용히 넘긴다(DB 쪽 일은 이미 끝났다)."""
    try:
        await websocket.send_json({"op": op, "request_id": request_id, **body})
    except Exception as e:      # noqa: BLE001
        logger.debug(f"{op} 전송 실패(연결 종료 등): {e}")


async def handle_session_list(websocket: WebSocket, data: dict):
    """session_list — 현재 세션 id와 목록(updated_at 내림차순)."""
    out = await _call(session_service.list_sessions, current_session_id=0, sessions=[])
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_list_result", echo_request_id(data),
                 {"ok": ok, "current_session_id": int(out.get("current_session_id") or 0),
                  "sessions": list(out.get("sessions") or []), "error": None if ok else out.get("error")})


async def handle_session_switch(websocket: WebSocket, data: dict):
    """session_switch — 현재 세션을 session_id로. 다음 턴부터 그 세션의 히스토리를 읽는다."""
    out = await _call(session_service.switch_session, _field(data, "session_id"), session_id=None)
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_switch_result", echo_request_id(data),
                 {"ok": ok, "session_id": out.get("session_id") if ok else None, "error": None if ok else out.get("error")})


async def handle_session_rename(websocket: WebSocket, data: dict):
    """session_rename — 제목 변경(1~40자, 정제는 서비스가)."""
    out = await _call(session_service.rename_session, _field(data, "session_id"), _field(data, "title"), title=None)
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_rename_result", echo_request_id(data),
                 {"ok": ok, "title": out.get("title") if ok else None, "error": None if ok else out.get("error")})


async def handle_session_delete(websocket: WebSocket, data: dict):
    """session_delete — 세션과 그 로그·추출 기억 삭제. 현재였으면 응답의 current_session_id가 새 현재 세션."""
    out = await _call(session_service.delete_session, _field(data, "session_id"), current_session_id=None)
    ok = bool(out.get("ok"))
    await _reply(websocket, "session_delete_result", echo_request_id(data),
                 {"ok": ok, "current_session_id": out.get("current_session_id") if ok else None,
                  "error": None if ok else out.get("error")})
```

- [ ] **Step 4: `ws_loop.py` 배선**

import에 `from Core.server.handlers.sessions import (handle_session_delete, handle_session_list, handle_session_rename, handle_session_switch)` 추가. `HANDLERS`의 `"new_conversation"` 줄 뒤에:
```python
    # 대화 세션(스펙 2026-10-08 chat-sessions §5-1) — 로그 op와 같은 배선(연결 큐를 거쳐 진행 중 턴 뒤에 처리)
    "session_list": lambda ws, conn, data: handle_session_list(ws, data),
    "session_switch": lambda ws, conn, data: handle_session_switch(ws, data),
    "session_rename": lambda ws, conn, data: handle_session_rename(ws, data),
    "session_delete": lambda ws, conn, data: handle_session_delete(ws, data),
```

- [ ] **Step 5: `logs.py`**

`_window_start()`를 교체:
```python
def _session_state() -> tuple:
    """(현재 세션 id, 그 세션의 대화 맥락 경계) — 읽지 못하면 (0, 0)(전부 맥락 안·세션 모름)."""
    state = DatabaseManager().fetch_memory_state()
    return int(state.get("current_session_id") or 0), int(state.get("window_start_log_id") or 0)
```
`handle_log_query`에서:
```python
    try:
        session_id, window_start = await asyncio.to_thread(_session_state)
    except Exception as e:
        logger.warning(f"⚠️ 대화 세션·경계 조회 실패 (0으로 응답): {e}")
        session_id, window_start = 0, 0
    await websocket.send_json(
        {"op": "log_query_result", "request_id": request_id, "logs": logs, "truncated": truncated,
         "window_start_log_id": window_start, "session_id": session_id})
```
머리글 주석의 응답 모양에 `session_id`(현재 세션 — 조회는 항상 현재 세션만)를 더하고, docstring에 "조회는 현재 세션 안에서만(스펙 2026-10-08 §5-1), 응답의 session_id가 그 세션"을 더한다. `query_logs` 호출은 그대로(세션 미지정 = 현재).

- [ ] **Step 6: 기존 테스트 갱신**

- `tests/server/test_ws_logs.py:202` 집합에 `"session_id"` 추가; 243~244 기대 dict에 `"session_id": 1` 추가.
- `tests/server/test_ws_new_conversation.py` 머리글의 `log_query_result` 설명에 `session_id` 추가(코드 변경 없음).

- [ ] **Step 7: 통과 확인**

Run: `python -m pytest tests/server -q`
Expected: 전부 PASS.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Core/server/handlers/sessions.py OpenMascotAI_Server/Core/server/ws_loop.py OpenMascotAI_Server/Core/server/handlers/logs.py OpenMascotAI_Server/tests/server
git commit -m "feat(server): WS op session_list/switch/rename/delete와 log_query_result.session_id (스펙 2026-10-08 §5-1)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---

### Task 8: 관리 HTTP 라우트 `/api/sessions/*`·내보내기 세션 필터·DB 브라우저 안내

**Files:**
- Create: `OpenMascotAI_Server/Core/manager/routes/sessions.py`
- Modify: `OpenMascotAI_Server/Core/manager/routes/__init__.py`, `routes/export.py`, `Core/manager/chat_export.py`, `Core/manager/db_service.py:104-110`
- Modify: `tests/manager/test_chat_export.py:146-149`
- Test: `OpenMascotAI_Server/tests/manager/test_routes_sessions.py` (신규), `tests/manager/test_chat_export.py` (추가)

- [ ] **Step 1: 실패 테스트**

`tests/manager/test_routes_sessions.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_routes_sessions.py
# 관리 API /api/sessions/*(스펙 2026-10-08 chat-sessions §5-2) — 웹 기억 탭 "대화 세션" 카드가 부른다. 라우터만 붙인 앱 + 실 tmp DB.
# DB 브라우저는 sessions 행 삭제를 막고 기억 탭으로 안내한다.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.manager import db_service
from Core.manager.routes import ALL_BUILDERS
from Core.manager.routes import sessions as sessions_routes


@pytest.fixture
def client(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr("Core.db.sql_sessions.auto_backup.before_destructive", lambda reason: None)
    app = FastAPI()
    app.include_router(sessions_routes.build_router(SimpleNamespace()))
    return TestClient(app)


def test_router_is_registered():
    assert sessions_routes.build_router in ALL_BUILDERS


def test_session_routes_roundtrip(client):
    r = client.get("/api/sessions")
    assert r.status_code == 200 and r.json()["ok"] is True and r.json()["current_session_id"] == 1
    assert client.post("/api/sessions").json()["created"] is False
    DatabaseManager().insert_log("u", "a", "neutral", title_hint="첫 말")
    out = client.post("/api/sessions").json()
    assert out["ok"] is True and out["session_id"] == 2 and out["created"] is True and out["boundary_log_id"] == 1
    assert client.post("/api/sessions/1/switch").json() == {"ok": True, "error": None, "session_id": 1}
    assert client.put("/api/sessions/2", json={"title": " 이름 "}).json() == {"ok": True, "error": None, "title": "이름"}
    assert [s["title"] for s in client.get("/api/sessions").json()["sessions"]] == ["이름", "첫 말"]
    out = client.delete("/api/sessions/2").json()
    assert out["ok"] is True and out["current_session_id"] == 1 and out["deleted_logs"] == 0
    assert [s["id"] for s in client.get("/api/sessions").json()["sessions"]] == [1]


def test_session_routes_report_failures_as_json(client):
    assert client.post("/api/sessions/999/switch").json()["ok"] is False
    assert client.put("/api/sessions/1", json={"title": ""}).json()["ok"] is False
    assert client.put("/api/sessions/1", json={}).json()["ok"] is False
    assert client.delete("/api/sessions/999").json()["ok"] is False
    assert client.post("/api/sessions/abc/switch").status_code == 422        # 경로 int 검증은 FastAPI가


def test_db_browser_refuses_to_delete_session_rows(client):
    assert DatabaseManager().connect() is True
    out = db_service.browse_delete_row("sessions", 1)
    assert out["ok"] is False and "대화 세션" in out["error"]
    assert "sessions" in db_service._BROWSE_DELETE_GUIDE and "sessions" not in db_service._BROWSE_DELETABLE
```

`tests/manager/test_chat_export.py` 끝에 추가:
```python
def test_export_can_be_limited_to_one_session(client, logs):
    DatabaseManager().start_new_conversation()
    _log("새 세션 말", "응", "2026-09-04 10:00:00")
    data = json.loads(client.get("/api/logs/export", params={"format": "json", "lang": "ko", "session": "2"}).text)
    assert data["count"] == 1 and data["session_id"] == 2 and data["entries"][0]["user"] == "새 세션 말"
    assert data["entries"][0]["session_id"] == 2
    whole = json.loads(client.get("/api/logs/export", params={"format": "json", "lang": "ko"}).text)
    assert whole["count"] == 5 and whole["session_id"] is None
    assert client.get("/api/logs/export", params={"format": "md", "session": ""}).status_code == 200   # 빈 값 = 전체
    for bad in ("abc", "99", "-1"):
        r = client.get("/api/logs/export", params={"format": "json", "session": bad})
        assert r.status_code == 400 and r.json()["code"] == "bad_session", bad
```
`test_json_export_is_valid_and_structured`의 `first == {...}`에 `"session_id": 1`을 더한다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/manager/test_routes_sessions.py tests/manager/test_chat_export.py -q`
Expected: `ImportError`·`AssertionError` FAIL.

- [ ] **Step 3: `routes/sessions.py` 작성 + 등록**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/sessions.py
# 대화 세션 API(스펙 2026-10-08 chat-sessions §5-2) — 목록·새 대화·전환·이름·삭제. 웹 기억 탭 "대화 세션" 카드가 부른다.
# 규칙은 Core/memory/session_service(메인 서버 WS op session_*와 같은 함수), 라우트는 배선만. 기존 POST /api/memory/new-conversation은
# routes/memory.py에 별칭으로 남아 같은 new_session을 부른다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트.
# EN: /api/sessions — list, create, switch, rename and delete conversation sessions. Pure pass-through to
#     Core/memory/session_service, which owns validation and returns {ok, error, ...} dicts.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter

from Core.manager.context import ManagerContext
from Core.memory import session_service


def build_router(ctx: ManagerContext) -> APIRouter:
    """대화 세션 라우터를 만든다. ctx는 시그니처 통일용 — 이 모듈은 쓰지 않는다."""
    router = APIRouter()

    @router.get("/api/sessions")
    async def sessions_list():
        """세션 목록(updated_at 내림차순)과 현재 세션 id."""
        return await asyncio.to_thread(session_service.list_sessions)

    @router.post("/api/sessions")
    async def sessions_new():
        """새 대화 시작 — 현재 세션이 비어 있으면 재사용(created false). {ok, error, session_id, created, boundary_log_id}."""
        return await asyncio.to_thread(session_service.new_session)

    @router.post("/api/sessions/{session_id}/switch")
    async def sessions_switch(session_id: int):
        """현재 세션 전환 — 메인 서버는 다음 턴부터 그 세션을 읽는다."""
        return await asyncio.to_thread(session_service.switch_session, session_id)

    @router.put("/api/sessions/{session_id}")
    async def sessions_rename(session_id: int, body: dict):
        """제목 변경 — body {"title"}(1~40자, 정제는 서비스가)."""
        return await asyncio.to_thread(session_service.rename_session, session_id, body.get("title"))

    @router.delete("/api/sessions/{session_id}")
    async def sessions_delete(session_id: int):
        """세션과 그 로그·추출 기억 삭제(시작 전 자동 백업 1회)."""
        return await asyncio.to_thread(session_service.delete_session, session_id)

    return router
```
`routes/__init__.py`: import 목록에 `sessions`를 더하고 `ALL_BUILDERS` 끝에 `sessions.build_router`를 더한다(머리글의 도메인 목록에도 `sessions`).
`routes/memory.py`의 `memory_new_conversation` docstring에 "POST /api/sessions의 별칭(스펙 2026-10-08)" 한 줄.

- [ ] **Step 4: 내보내기 세션 필터**

`Core/manager/chat_export.py`:
- `ExportRange`에 필드 `session_id: int | None = None   # 주어지면 그 세션만(스펙 2026-10-08 §7) — None = 전체` 추가.
- `iter_rows`의 `fetch_logs_for_export(...)` 호출에 `session_id=rng.session_id` 추가.
- `make_entry` 반환 dict에 `"session_id": row.get("session_id"),` 추가(`"emotion"` 앞).
- `render_json`의 `head`에 `"range": {...}` 다음 `"session_id": meta["range"].session_id,` 추가.
- 머리글 주석에 "session_id가 주어지면 그 세션만, 없으면 전체(여러 대화가 시간순으로 섞인다)" 한 줄.

`Core/manager/routes/export.py`:
- import에 `from dataclasses import replace` 추가.
- 시그니처에 `session: str | None = None` 추가.
- `_db_opens` 확인 **뒤**(503 판정 뒤)에:
```python
        session_id = None
        session_text = str(session or "").strip()
        if session_text:
            if not session_text.isdigit() or not await asyncio.to_thread(_session_exists, int(session_text)):
                return _error(400, "bad_session", [ui_fields("msg", "없는 대화 세션입니다 — {0}", session_text[:20])])
            session_id = int(session_text)
        rng = replace(rng, session_id=session_id)
```
- 함수 추가:
```python
def _session_exists(session_id: int) -> bool:
    """세션이 실제로 있는가(스레드에서) — 없으면 400 bad_session."""
    from Core.db.sql import DatabaseManager
    return DatabaseManager().session_exists(session_id)
```
- docstring에 `session: 세션 id(선택) — 그 세션만. 비면 전체. 숫자가 아니거나 없는 세션이면 400 code bad_session` 추가.

- [ ] **Step 5: DB 브라우저 안내**

`Core/manager/db_service.py` `_BROWSE_DELETE_GUIDE`에 `"sessions": ui_text("[기억] 탭의 대화 세션 카드를 사용하세요"),   # 스펙 2026-10-08 chat-sessions §7` 추가.

- [ ] **Step 6: 통과 확인**

Run: `python -m pytest tests/manager -q`
Expected: 전부 PASS.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager OpenMascotAI_Server/tests/manager
git commit -m "feat(server): 관리 API /api/sessions/*·내보내기 session 인자·DB 브라우저 세션 행 삭제 안내 (스펙 2026-10-08 §5-2·§7)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 9: i18n 게이트·전체 스위트·실DB 사본 이관 확인·마무리

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구가 채운다)
- Modify: `OpenMascotAI_Server/Core/db/auto_backup.py:108` (docstring의 reason 목록)

- [ ] **Step 1: 번역 표 동기화**

저장소 루트에서:
```bash
python scripts/i18n/i18n_scan.py sync
python scripts/i18n/i18n_scan.py missing web
```
Expected: `missing web` 출력에 아래 한국어 키 7개가 보인다(다른 키가 더 보이면 그것도 Step 2의 JSON에 함께 넣는다).

- [ ] **Step 2: 영어 채우기**

스크래치 폴더에 `sessions-en.json`을 만든다:
```json
{
  "대화 목록을 읽지 못했습니다": "Could not read the conversation list",
  "세션 번호가 올바르지 않습니다": "Invalid session number",
  "없는 대화입니다 (id={0})": "No such conversation (id={0})",
  "제목은 1~{0}자여야 합니다": "The title must be 1 to {0} characters",
  "대화를 지우지 못했습니다": "Could not delete the conversation",
  "[기억] 탭의 대화 세션 카드를 사용하세요": "Use the Conversation sessions card on the Memory tab",
  "없는 대화 세션입니다 — {0}": "No such conversation session — {0}"
}
```
```bash
python scripts/i18n/i18n_scan.py fill web <스크래치>/sessions-en.json
python scripts/i18n/i18n_scan.py violations OpenMascotAI_Server/Core
python -m pytest scripts/i18n -q
```
Expected: `fill web`이 7건을 채우고, `violations`가 아무 줄도 내지 않으며(새 모듈의 `print`/`logger` 한국어 줄에 `# loc-ignore`가 빠졌으면 여기서 경로:줄이 찍힌다 — 그 줄 끝에 `# loc-ignore`를 단다), `pytest scripts/i18n`이 전부 PASS.

- [ ] **Step 3: 백업 사유 목록 docstring**

`Core/db/auto_backup.py` `before_destructive` docstring의 `reason: 이름 끝에 붙는 영문 소문자 이유(clear-logs·reset-settings).`를 `(clear-logs·reset-settings·delete-session)`으로.

- [ ] **Step 4: 전체 서버 스위트**

```bash
cd OpenMascotAI_Server && python -m pytest -q -x --timeout=600 -p no:cacheprovider
```
(`--timeout` 플러그인이 없으면 빼고 돈다.) Expected: 전부 PASS. 기준선은 2026-10-06의 4762건 + 이 계획의 신규 약 45건. 실패가 있으면 그 테스트의 전제(세션 1·`current_session_id`·`session_id` 필드)를 이 계획의 규칙대로 고치고, 제품 코드 결함이면 코드를 고친다.

- [ ] **Step 5: 실DB 사본으로 이관 확인(무인)**

스크래치 폴더에 `migrate_check.py`를 만든다(실 DB는 읽기만 — backup API로 사본을 뜬 뒤 사본에만 ensure_schema를 돌린다):
```python
import os
import sqlite3
import sys

ROOT = r"C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server"
sys.path.insert(0, ROOT)
import Core.runtime.server_config as server_config   # noqa: E402

src = os.path.join(ROOT, "data", "lucia.db")
dst = os.path.join(os.path.dirname(os.path.abspath(__file__)), "lucia-copy.db")
for stale in (dst, dst + "-wal", dst + "-shm"):
    if os.path.exists(stale):
        os.remove(stale)
with sqlite3.connect(src) as s, sqlite3.connect(dst) as d:
    s.backup(d)                                      # WAL 미반영분까지 포함(파일 복사가 아니라 backup API)
server_config.DB_PATH = dst
from Core.db.sql import DatabaseManager            # noqa: E402
from Core.db.sql_schema import ensure_schema      # noqa: E402

conn = sqlite3.connect(dst)
print("report:", ensure_schema(conn))
conn.close()
db = DatabaseManager()
print("state:", db.fetch_memory_state())
print("sessions:", db.list_sessions())
print("logs without session:", sqlite3.connect(dst).execute("SELECT COUNT(*) FROM logs WHERE sessionId IS NULL").fetchone()[0])
```
Run: `python <스크래치>/migrate_check.py`
Expected: `report`에 `dropped: {'memoryState': ['window_start_log_id']}`와 `대화 세션 이관: 로그 N건 → 세션 1`, `state`의 `window_start_log_id`가 이관 전 실DB의 `memoryState.window_start_log_id`와 같음(이관 전 값은 `sqlite3 data/lucia.db "SELECT window_start_log_id FROM memoryState"`로 먼저 적어 둔다), `sessions`에 세션 1 하나(count = 실DB 로그 수), `logs without session: 0`. 사본은 확인 뒤 지운다.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/Core/db/auto_backup.py
git commit -m "chore(server): 대화 세션 문구 영어 표·백업 사유 목록 (i18n 게이트)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

- [ ] **Step 7: 보고**

구현 보고에 다음을 적는다: 전체 pytest 건수(통과/실패), `scripts/i18n` 결과, 실DB 사본 이관 확인 출력(세션 1·로그 수·경계), 스펙과 다르게 간 네 가지(이 계획 §0)가 코드에 반영됐는지, 2부(클라이언트·웹·문서) 계획이 전제로 삼을 프로토콜 모양(§5-1·§5-2 그대로인지, `error` 필드 추가 여부).

---

## 2. 2부(클라이언트·웹 UI·설명서)로 넘기는 것

이 계획이 끝나면 서버는 스펙 §3~§5·§7(서버 몫)·§9를 만족한다. 아직 남는 것은 2부 계획이 맡는다.

| 스펙 절 | 2부 작업 |
|---|---|
| §6 클라이언트 | `LogSessionPaneBaker`·`SessionRowBuilder`·`LogController.Sessions`·`ServerClient.SessionRpc`·페이로드·`SessionListView`·`LogLiveView.ShouldAppend` 확장·`NewConversationRequest` 문구/`AlreadyNew`·트레이 카드 재베이크·i18n(client) |
| §7 웹 | `memory.js` 대화 세션 카드·`chat_export.js` 세션 드롭다운·`en.json`(web, `t()` 문구) |
| §8 문서 | ko/en 설명서 6곳·`log.png` 재촬영 |
| §10 클라 게이트·점검표 | 배치 컴파일·EditMode·베이커 Verify·빌드·PlayMode 점검표 12항목 |

2부가 기대는 서버 계약(이 계획이 보장): `session_list_result{ok, current_session_id, sessions[], error}`, `session_switch_result{ok, session_id, error}`, `session_rename_result{ok, title, error}`, `session_delete_result{ok, current_session_id, error}`, `new_conversation_result{ok, boundary_log_id, session_id, created}`, `log_query_result.session_id`, `log_added.log.session_id`, `GET/POST /api/sessions`, `POST /api/sessions/{id}/switch`, `PUT /api/sessions/{id}`, `DELETE /api/sessions/{id}`, `GET /api/logs/export?session=`.
