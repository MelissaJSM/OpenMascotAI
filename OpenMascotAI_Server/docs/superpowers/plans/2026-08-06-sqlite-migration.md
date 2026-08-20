# MySQL→SQLite 전환 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버가 DB(SQLite)를 독점 소유하고 로그를 직접 기록하며, 클라이언트용 WS op 3종을 제공한다. MySQL 의존성 제거.

**Architecture:** `Core/sql*.py`를 sqlite3 기반 `DatabaseManager`로 재작성(스키마 자동 등록·WAL), 핸들러가 응답 시점에 로그 기록, WS 디스패처에 op 3종 추가, SQL 탭 간소화, 1회용 이관 스크립트. 스펙: `docs/superpowers/specs/2026-08-06-sqlite-migration-design.md`

**Tech Stack:** Python 3.13 sqlite3(표준 라이브러리), FastAPI WebSocket, pytest (임시 파일 DB로 실DB 테스트)

**공통 규칙:**

- 리포 루트는 홈 디렉터리 — `git add`는 상대 경로만, `git commit` timeout 300000ms (타임아웃 시 `git log --oneline -1`로 확인).
- 전체 테스트 `python -m pytest -q` (timeout 600000ms). Task 0에서 실측한 기준 수를 유지하되, **이 계획은 테스트 추가·전환이 목적에 포함**되므로 증감 사유를 각 커밋 메시지에 기록.
- DB 경로 상수 외에 포트·프로토콜 변경 금지. `Lib/`, `Models/`, `config.json` 원본 불변.
- SQLite 테스트는 `tmp_path` 파일 DB 사용 (`:memory:`는 프로세스·연결 공유 의미가 달라 WAL 검증 불가).

---

### Task 0: 기준점

- [ ] **Step 1:** `python -m pytest -q` 실행, 통과 수 기록 (직전 실측 649).
- [ ] **Step 2:** `git log --oneline -1`로 시작 커밋 기록.

---

### Task 1: SQLite 스키마 모듈 재작성 (`Core/sql_schema.py`)

**Files:** Modify: `Core/sql_schema.py` / Test: `tests/test_sql_register.py` (전환)

- [ ] **Step 1: 실패 테스트 작성** — `tests/test_sql_register.py`를 SQLite 기반으로 재작성:

```python
import sqlite3
from Core.sql_schema import EXPECTED_SCHEMA, ensure_schema

def _cols(conn, table):
    return {r[1] for r in conn.execute(f"PRAGMA table_info({table})")}

def test_ensure_schema_creates_all_tables(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    report = ensure_schema(conn)
    assert set(report["created"]) == {"logs", "memoryState", "serverSettings"}
    for table in EXPECTED_SCHEMA:
        assert _cols(conn, table) == set(EXPECTED_SCHEMA[table]["columns"])

def test_ensure_schema_idempotent(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    report = ensure_schema(conn)
    assert report["created"] == [] and report["added"] == {}

def test_ensure_schema_adds_missing_column(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE logs RENAME TO logs_old")
    conn.execute("CREATE TABLE logs (id INTEGER PRIMARY KEY AUTOINCREMENT, user TEXT NOT NULL, assistant TEXT NOT NULL)")
    report = ensure_schema(conn)
    assert "emotion" in report["added"]["logs"]

def test_ensure_schema_seeds_default_rows(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    assert conn.execute("SELECT COUNT(*) FROM serverSettings WHERE id=1").fetchone()[0] == 1
    assert conn.execute("SELECT COUNT(*) FROM memoryState WHERE id=1").fetchone()[0] == 1
```

기존 파일의 mysql mock 테스트·`INSERT_DEFAULT_SERVER_SETTINGS_SQL` 검증·`llm_tensor_parallel` 재생성 금지 가드는 SQLite 문맥으로 옮긴다 (`removed` 컬럼 집합 검증은 EXPECTED_SCHEMA 딕셔너리 직접 검사로 유지).

- [ ] **Step 2:** 실행 → `ensure_schema` 부재로 실패 확인.
- [ ] **Step 3: 구현** — `EXPECTED_SCHEMA`를 SQLite DDL로 전환:

```python
EXPECTED_SCHEMA = {
    "logs": {
        "create": """CREATE TABLE logs (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            user TEXT NOT NULL, assistant TEXT NOT NULL,
            emotion TEXT, userTime TEXT, assistantTime TEXT,
            isFeedback INTEGER NOT NULL DEFAULT 0,
            isLearning INTEGER NOT NULL DEFAULT 0,
            feedbackData TEXT, feedbackHint TEXT)""",
        "columns": {"id": "INTEGER", "user": "TEXT NOT NULL", "assistant": "TEXT NOT NULL",
                    "emotion": "TEXT", "userTime": "TEXT", "assistantTime": "TEXT",
                    "isFeedback": "INTEGER NOT NULL DEFAULT 0",
                    "isLearning": "INTEGER NOT NULL DEFAULT 0",
                    "feedbackData": "TEXT", "feedbackHint": "TEXT"},
    },
    # memoryState: id INTEGER PRIMARY KEY, window_start_log_id INTEGER DEFAULT 0,
    #              summary TEXT, last_summary_log_id INTEGER DEFAULT 0, updated_at TEXT
    # serverSettings: 기존 컬럼 전부(문자→TEXT, tinyint→INTEGER, float→REAL),
    #                 llm_tensor_parallel 제외
}
```

`ensure_schema(conn) -> dict`: 테이블 없으면 CREATE, 있으면 PRAGMA table_info로 빠진 컬럼 `ALTER TABLE ... ADD COLUMN` (타입은 columns 값에서 DEFAULT 절 포함 그대로), 마지막에 `INSERT OR IGNORE INTO serverSettings (id) VALUES (1)` / `INSERT OR IGNORE INTO memoryState (id, window_start_log_id, summary, last_summary_log_id) VALUES (1,0,'',0)` 시드 + commit. 반환 `{"created":[...], "added":{...}}`. `register_schema`(원격 접속형)와 `INSERT_DEFAULT_SERVER_SETTINGS_SQL`은 삭제.

- [ ] **Step 4:** `python -m pytest tests/test_sql_register.py -q` 통과. **주의: 이 시점에 sql.py가 아직 MySQL이라 전체 스위트는 깨질 수 있음 — Task 2와 같은 커밋으로 묶는다. 커밋은 Task 2 Step 6에서.**

---

### Task 2: `DatabaseManager` 재작성 (`Core/sql.py` + `Core/sql_settings.py`)

**Files:** Modify: `Core/sql.py`, `Core/sql_settings.py`, `Core/server_config.py` / Test: `tests/test_memory.py`, `tests/test_sql_filter.py` (전환)

- [ ] **Step 1: server_config에 DB 경로 추가** — `SQL` 클래스(MYSQL 접속정보)를 제거하고:

```python
# Core/server_config.py — DB 파일 경로 (data/ 폴더는 첫 연결 시 자동 생성)
DB_PATH = os.path.join(BASE_DIR, "data", "lucia.db")   # BASE_DIR 부재 시 기존 경로 상수 패턴을 따라 정의
```

`load_config`의 `MYSQL_*` 로드 제거. `config_service.py`의 `CONFIG_KEYS`에서 `MYSQL_HOST/DATABASE/USER/PASSWORD/PORT` 제거.

- [ ] **Step 2: 실패 테스트** — `tests/test_sql_filter.py`·`tests/test_memory.py`의 DB 픽스처를 SQLite로 전환. 공통 픽스처 패턴:

```python
import Core.server_config as server_config
from Core.sql import DatabaseManager

@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()
```

검증 내용(반환 dict의 키·값, 메모리 갱신 흐름)은 기존 테스트와 동일하게 유지 — mock cursor 대신 실DB로 왕복 확인.

- [ ] **Step 3: 구현** — `Core/sql.py`:

```python
__all__ = ["DatabaseManager", "EXPECTED_SCHEMA"]

class DatabaseManager(SettingsMixin):
    """SQLite 연결 관리 + 메모리/로그 조회 + 로그 기록. 연결 시 스키마 자동 보장."""
    def connect(self) -> bool:
        os.makedirs(os.path.dirname(server_config.DB_PATH), exist_ok=True)
        self.connection = sqlite3.connect(server_config.DB_PATH, timeout=5.0)
        self.connection.row_factory = sqlite3.Row
        self.connection.execute("PRAGMA journal_mode=WAL")
        self.connection.execute("PRAGMA busy_timeout=5000")
        ensure_schema(self.connection)
        return True
```

- `_cursor(dictionary=True)`: 시그니처 유지(호환), row_factory가 Row라 dict 접근은 `dict(row)` 변환 헬퍼로. 기존 메서드(fetch_memory_state, update_memory_*, fetch_logs_after/between, feedback_call) 본문을 `?` 플레이스홀더로 전환, `update_memory_*`는 `updated_at`을 파이썬 로컬 시간 문자열로 함께 갱신.
- 신규 메서드 (Task 4·5가 사용):

```python
def insert_log(self, user, assistant, emotion, user_time=None, assistant_time=None) -> int | None: ...
    # INSERT INTO logs (user, assistant, emotion, userTime, assistantTime, isFeedback, isLearning, feedbackData, feedbackHint)
    # VALUES (?,?,?,?,?,0,0,'',''), 시간 None이면 datetime.now().strftime("%Y-%m-%d %H:%M:%S"), 반환 lastrowid
def update_feedback(self, log_id, feedback_data, feedback_hint) -> bool: ...
def query_logs(self, limit=0, offset=0) -> list[dict]: ...   # ORDER BY userTime DESC, id DESC / limit 0=전체
def delete_log(self, log_id) -> bool: ...
def delete_all_logs(self) -> bool: ...
    # 한 트랜잭션: DELETE FROM logs; UPDATE memoryState SET window_start_log_id=0, summary='', last_summary_log_id=0, updated_at=? WHERE id=1
```

- `Core/sql_settings.py`(SettingsMixin): `%s`→`?`, `ON DUPLICATE KEY UPDATE`→`ON CONFLICT(id) DO UPDATE SET col=excluded.col, ...`, print 오류 문구의 "MySQL"→"DB". `mysql.connector` import 제거, `sqlite3.Error`로.
- `_load_mysql_config` 삭제.

- [ ] **Step 4:** 관련 테스트 통과: `python -m pytest tests/test_sql_register.py tests/test_sql_filter.py tests/test_memory.py -q`
- [ ] **Step 5: 소비처 일괄 rename** — `MySQLManager`→`DatabaseManager`: `Core/llm_handler.py`, `Core/server/app.py`, `Core/server/handlers.py`, `Core/manager/db_service.py`, `Core/manager/managed_process.py` + 이들을 참조하는 테스트의 monkeypatch 경로. `db_service.check_connection`은 접속 파라미터 검증 대신 `DatabaseManager().connect()` 성공 여부(+DB 경로 문자열 반환)로 재작성 — 시그니처는 라우트 호환 유지.
- [ ] **Step 6:** 전체 `python -m pytest -q` — mysql mock이 남은 테스트를 전부 이 시점에 전환/수정. 통과 후 커밋:

```bash
git add Core/ tests/ requirements.txt
git commit -m "feat: DB 계층 SQLite 전환 — DatabaseManager·스키마 자동 등록·WAL"
```

(`requirements.txt`의 `mysql-connector-python` 제거도 이 커밋에 포함. 주석의 MySQL 항목 정리.)

---

### Task 3: 서버가 로그 직접 기록

**Files:** Modify: `Core/server/handlers.py` / Test: `tests/test_ws_observe.py` 또는 신규 `tests/test_server_logging.py`

- [ ] **Step 1: 실패 테스트** — 신규 `tests/test_server_logging.py`: 기존 WS 테스트 패턴(test_ws_observe.py 참조 — FastAPI TestClient + monkeypatch로 LLM/TTS 대역)을 따라:

```python
def test_chat_result_writes_log(db_env, client, fake_llm):
    # chat op 전송 → chat_result 수신 후 logs에 (user입력, llm응답, 감정) 1행 존재
def test_observe_speak_writes_background_event(...):
    # observe 발화 시 user == "System:BackgroundEvent" 행 생성
def test_feedback_updates_log(...):
    # 사전 insert_log → feedback op → 해당 행 isFeedback=1, feedbackData 반영
def test_log_write_failure_does_not_block_reply(...):
    # insert_log가 예외 던지게 monkeypatch → chat_result는 정상 수신
```

- [ ] **Step 2:** 실행 → 실패 확인.
- [ ] **Step 3: 구현** — `handlers.py`:
  - `handle_chat`: `chat_result` send 직전(또는 직후)에 `asyncio.to_thread`로 `DatabaseManager().insert_log(text, llm_res, emo_res, user_time=data.get("user_time"))`. try/except로 격리 — 실패 시 `logger.warning`만.
  - `handle_observe`/`handle_notification`: `speak and utterance`일 때 `insert_log("System:BackgroundEvent", utterance, emotion_res)`.
  - `handle_feedback`: `feedback_result` 전송 시 `update_feedback(data.get("log_id"), 결과, data.get("hint",""))`. 기존 요청 payload에서 log_id 필드명을 Read로 확인 후 맞춘다 (클라이언트 `_lastFeedbackId` 대응 필드).
- [ ] **Step 4:** 테스트 통과 → 전체 통과 → 커밋 `feat: 서버 직접 로그 기록 — chat/observe/feedback 응답 시점 기록`

---

### Task 4: WS op 3종 (`log_query` / `log_delete` / `log_delete_all`)

**Files:** Modify: `Core/server/app.py`(디스패처), `Core/server/handlers.py` / Test: 신규 `tests/test_ws_logs.py`

- [ ] **Step 1: 실패 테스트** — `tests/test_ws_logs.py`:

```python
def test_log_query_returns_logs_with_request_id(...):
    # insert_log 2건 → {"op":"log_query","data":{"request_id":"r1","limit":0,"offset":0}}
    # → {"op":"log_query_result","request_id":"r1","logs":[...2건, userTime DESC...]}
def test_log_query_pagination(...):        # limit/offset 동작
def test_log_delete_removes_row(...):      # ok=True + 행 소멸
def test_log_delete_missing_id_ok_false(...)
def test_log_delete_all_resets_memory_state(...):
    # logs 0건 + memoryState (0,'',0) — 한 트랜잭션 (중간 실패 시 둘 다 원상: delete가 예외 던지게 해 검증)
```

- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현** — handlers에 `handle_log_query/handle_log_delete/handle_log_delete_all(websocket, data)` (DB 호출은 `asyncio.to_thread`, `request_id`는 그대로 에코), app.py 디스패처에 기존 스타일로 3분기 추가.
- [ ] **Step 4:** 통과 → 전체 통과 → 커밋 `feat: 클라이언트용 로그 WS op 3종 — request_id 에코·원자적 전체삭제`

---

### Task 5: 관리 UI SQL 탭 간소화

**Files:** Modify: `Ui/web/js/tabs/sql.js`, `Core/manager/app.py`(관련 라우트), `Core/manager/db_service.py` / Test: `tests/manager/test_manager_app.py` 해당 부분 전환

- [ ] **Step 1:** `Ui/web/js/tabs/sql.js`와 관리 라우트(`/api/db/*` 계열)를 Read로 확인해 현행 계약 파악.
- [ ] **Step 2: 실패 테스트** — test_manager_app의 DB 라우트 테스트를 새 계약으로 전환: 접속정보 저장/등록 라우트 제거 확인, `GET /api/db/status` → `{ok, path}` (파일 열기 성공 여부+경로), `POST /api/db/clear-logs` → `delete_all_logs` 호출 확인.
- [ ] **Step 3: 구현** — db_service: `check_connection(body)` → `status()` (인자 없음), `register_schema` 라우트·함수 제거, `clear_logs()` 신설. app.py 라우트 갱신. sql.js: 접속정보 입력 5종·테이블 등록 버튼 제거, DB 경로 표시(읽기 전용) + "대화 로그 초기화" 버튼(브라우저 confirm) + 결과 로그 표시로 재작성. esprima로 구문 검증 (`pip`에 설치돼 있음).
- [ ] **Step 4:** 통과 → 전체 통과 → 커밋 `feat: SQL 탭 간소화 — 접속정보 제거, DB 경로 표시·로그 초기화`

---

### Task 6: 이관 스크립트

**Files:** Create: `scripts/migrate_mysql_to_sqlite.py` / Test: 신규 `tests/test_migrate_mysql.py`

- [ ] **Step 1: 실패 테스트** — mysql 연결 함수를 주입 가능하게 설계해 가짜 커서로 검증:

```python
def test_migrate_copies_logs_and_memory(tmp_path):
    fake_rows = [ (4512, "u", "a", "neutral", "2026-08-05 22:43:42", "2026-08-05 22:43:55", 0, 0, "", "") ]
    # migrate(connect_fn=fake, db_path=tmp) → SQLite logs 1행(id 보존), memoryState 복사
def test_migrate_refuses_nonempty_target_without_force(tmp_path): ...
def test_migrate_force_overwrites(tmp_path): ...
def test_missing_connector_prints_guidance(monkeypatch, capsys): ...  # import 실패 시 pip 안내 + exit 1
```

- [ ] **Step 2:** 실패 확인.
- [ ] **Step 3: 구현** — `migrate(connect_fn, db_path, force=False)` 코어 + CLI(`--host/--db/--user/--password/--port/--force`, 미지정 시 config.json의 잔존 MYSQL_* 키 폴백). logs는 id 포함 복사(AUTOINCREMENT 시퀀스는 `sqlite_sequence` 자동 반영 확인), memoryState는 id=1 UPDATE. mysql.connector는 함수 내부 지연 import.
- [ ] **Step 4:** 통과 → 전체 통과 → 커밋 `feat: MySQL→SQLite 1회용 이관 스크립트`

---

### Task 7: 최종 검증·문서

- [ ] **Step 1:** `grep -rn "mysql" Core Ui scripts lucia_manager.py requirements.txt --include="*.py" --include="*.js" --include="*.txt"` → 이관 스크립트와 주석 외 0건 확인.
- [ ] **Step 2:** `.gitignore`에 `data/` 등록 확인 (홈 리포 .gitignore — Lucia_backup 상대 경로로).
- [ ] **Step 3:** README 갱신: 필수 요구 사항에서 MySQL 제거, 기술 스택 Database→SQLite(내장), 설치 방법의 DB 생성 절 삭제, 사용 방법의 SQL 설정 절 갱신, 기존 사용자용 이관 스크립트 안내 추가.
- [ ] **Step 4:** 전체 `python -m pytest -q` 최종 통과 → 커밋 `docs: SQLite 전환 반영 — README·gitignore`
- [ ] **Step 5:** 수동 스모크 목록 보고: ① 관리 UI 기동→채팅 1회→`data/lucia.db` 행 확인 ② SQL 탭 초기화 버튼 ③ 이관 스크립트 실행(실 MySQL) ④ 구클라이언트 과도기 제약 재고지.
