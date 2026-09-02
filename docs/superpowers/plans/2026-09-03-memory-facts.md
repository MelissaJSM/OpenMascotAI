# 대화 기억 개편 — 항목별 사실 기억(memoryFacts) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 롤링 요약(600토큰 한 덩어리)을 항목별 사실 테이블(`memoryFacts`) + 증분 패치 추출로 대체하고, 관리 UI 기억 탭과 클라이언트 로그 삭제 연결 규칙을 구현한다. 스펙: `docs/superpowers/specs/2026-09-03-memory-facts-design.md`.

**Architecture:** 서버(파이썬)만 바뀐다. `Core/db`에 사실 테이블·믹스인, `Core/ai/memory.py`에 가시성 선택·블록 조립·추출 프롬프트·패치 검증, `Core/server/memory_worker.py`가 기존 요약 워커 자리를 대체, 관리 서버에 `/api/memory/*`와 웹 기억 탭이 추가된다. 클라이언트(Unity)는 변경 없음 — WS op 계약과 `System:BackgroundEvent` 문자열은 불변.

**Tech Stack:** Python 3.13, SQLite(sqlite3), FastAPI, pytest, llama-server(JSON 스키마 강제), 바닐라 ES 모듈 JS.

**작업 환경 규칙**

- 작업 디렉터리: `OpenMascotAI_Server/` (모든 `python`·`pytest` 명령은 여기서 실행).
- 파이썬: `C:\Users\USERNAME\.conda\envs\projectLucia\python.exe` (아래에서 `$PY`로 표기. Git Bash면
  `PY=/c/Users/USERNAME/.conda/envs/projectLucia/python.exe`). `venv/Scripts/python.exe`도 pytest가 있다.
- 브랜치: `feat/memory-facts` (main에서 분기). 커밋 메시지 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>` 줄을 붙인다.
- 서버 `CLAUDE.md` 규칙: 새 모듈은 역할 패키지(`Core/db`, `Core/ai`, `Core/server`, `Core/manager`)에 둔다.
- 각 Task 끝의 전체 테스트: `$PY -m pytest -q` (현재 기준 1535 passed).

**파일 구조 (생성/수정)**

| 파일 | 책임 |
|---|---|
| `Core/db/sql_schema.py` (수정) | 새 테이블 2개·`last_fact_log_id`·`memory_enable`, 값 복사·요약 불릿 이관 |
| `Core/db/sql_memory.py` (생성) | `MemoryFactsMixin` — 사실 CRUD·패치 적용·워터마크·추출 대상 로그 조회 |
| `Core/db/sql.py` (수정) | 믹스인 결합, `fetch_memory_state`, `delete_log`/`delete_all_logs` cascade, 요약 메서드 삭제 |
| `Core/db/sql_settings.py` (수정) | `memory_enable` 컬럼 |
| `Core/runtime/server_config.py` (수정) | `MEMORY_ENABLE`, 기억 상수 6종 |
| `Core/ai/memory.py` (수정) | BackgroundEvent 치환, 가시성·블록·추출 프롬프트·패치 검증·`run_pending_extraction`, 요약 심볼 삭제 |
| `Core/ai/llm_handler.py` (수정) | `SLOT_MEMORY`, `run_memory_request`, `memory_block` 인자 |
| `Core/ai/llm_prompts.py` (수정) | `memory_block` 주입 |
| `Core/server/memory_worker.py` (생성) / `summary_worker.py` (삭제) | 2초 유예·양보 워커 |
| `Core/server/handlers/chat.py`·`ws_loop.py`·`observe.py`·`notification.py`·`app.py` (수정) | 배선·상수 |
| `Core/manager/managed_process.py`·`db_service.py` (수정) | 설정 읽기·브라우저 안내 |
| `Core/manager/memory_service.py` (생성), `Core/manager/routes/memory.py` (생성), `routes/__init__.py` (수정) | 관리 API |
| `Ui/web/js/tabs/memory.js` (생성), `index.html`·`main.js`·`api.js`·`tabs/ttsfilter.js` (수정) | 기억 탭 |
| `tests/db/test_memory.py`·`test_sql_memory.py`(생성)·`test_sql_filter.py`·`test_sql_register.py`, `tests/server/test_memory_worker.py`(생성), `tests/manager/test_memory_service.py`(생성)·`test_manager_app.py`, `tests/ai/*`, `tests/runtime/test_server_config.py`, `tests/test_web_ui_static.py`, `tests/manual_memory_check.py`(생성) | 테스트 |

---

### Task 1: 설정 이름 변경 — `memory_summary_enable` → `memory_enable`

**Files:**
- Modify: `Core/runtime/server_config.py:98,217,332,405`
- Modify: `Core/db/sql_schema.py:508,571-574,667-673`
- Modify: `Core/db/sql_settings.py:3,17,52,81`
- Modify: `Core/server/app.py:112`, `Core/manager/managed_process.py:30-35`
- Modify: `Core/ai/memory.py:204,220`, `Core/server/summary_worker.py:30`
- Modify: `Ui/web/js/tabs/ttsfilter.js:186,203`
- Modify: 테스트 전반(`MEMORY_SUMMARY_ENABLE` 참조 12개 파일)
- Test: `tests/db/test_sql_register.py`

- [ ] **Step 1: 코드·테스트 전반의 이름을 일괄 치환**

Git Bash에서 (서버 디렉터리):

```bash
grep -rl "MEMORY_SUMMARY_ENABLE\|memory_summary_enable" Core Ui tests --include=*.py --include=*.js \
  | xargs sed -i 's/MEMORY_SUMMARY_ENABLE/MEMORY_ENABLE/g; s/memory_summary_enable/memory_enable/g'
grep -rn "MEMORY_SUMMARY_ENABLE\|memory_summary_enable" Core Ui tests --include=*.py --include=*.js
```

Expected: 두 번째 grep 출력 없음. `Core/db/sql_schema.py:508`의 컬럼 정의는 이제 `"memory_enable": "INTEGER DEFAULT 1",`이다.

- [ ] **Step 2: 치환만으로 전체 테스트가 통과하는지 확인**

Run: `$PY -m pytest -q`
Expected: 전부 PASS (이름만 바뀌었으므로)

- [ ] **Step 3: 값 복사 마이그레이션의 실패 테스트 작성**

`tests/db/test_sql_register.py` 끝에 추가(구버전 컬럼명 `memory_summary_enable`은 이 테스트 안에서만 리터럴로 쓴다):

```python
def test_memory_summary_enable_is_copied_to_memory_enable_before_drop(tmp_path):
    """구버전 컬럼 memory_summary_enable의 값(0)은 새 컬럼 memory_enable로 옮겨진 뒤 떨어져야 한다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE serverSettings ADD COLUMN memory_summary_enable INTEGER DEFAULT 1")
    conn.execute("UPDATE serverSettings SET memory_summary_enable = 0, memory_enable = 1 WHERE id = 1")
    report = ensure_schema(conn)
    row = conn.execute("SELECT memory_enable FROM serverSettings WHERE id = 1").fetchone()
    assert row[0] == 0
    assert "memory_summary_enable" not in _cols(conn, "serverSettings")
    assert "memory_summary_enable → memory_enable" in report["migrated"]
```

- [ ] **Step 4: 실패 확인**

Run: `$PY -m pytest tests/db/test_sql_register.py::test_memory_summary_enable_is_copied_to_memory_enable_before_drop -q`
Expected: FAIL (`AssertionError` — 값이 복사되지 않아 `row[0] == 1`, 또는 구 컬럼이 떨어지지 않음)

- [ ] **Step 5: 마이그레이션 코드**

`Core/db/sql_schema.py`:

```python
# (REMOVED_COLUMNS — 기존 튜플에 추가)
REMOVED_COLUMNS = {
    "logs": ("isFeedback", "isLearning", "feedbackData", "feedbackHint"),
    # 기억 개편(2026-09-03): 롤링 요약 → 사실 기억. memory_summary_enable은 memory_enable로 값 복사 후 DROP.
    "serverSettings": ("command_feedback", "command_search", "llm_stock_mode", "memory_summary_enable"),
}
```

`ensure_schema`의 `if table == "serverSettings" and "llm_stock_mode" in existing:` 블록 바로 뒤에:

```python
            # 기억 개편(2026-09-03): 롤링 요약 토글의 값을 새 이름(memory_enable)으로 옮긴 뒤 떨어뜨린다.
            if table == "serverSettings" and "memory_summary_enable" in existing:
                conn.execute("UPDATE serverSettings SET memory_enable = memory_summary_enable WHERE id = 1")
                report["migrated"].append("memory_summary_enable → memory_enable")
```

`Core/db/sql_schema.py:508`의 컬럼 정의는 sed로 이미 `"memory_enable": "INTEGER DEFAULT 1",`이 되어 있다.
주석 `# 장기기억(롤링 요약) 사용 여부`(server_config.py:98)를 `# 장기기억(사실 기억) 사용 여부`로,
`managed_process.py`의 `# 장기기억(롤링 요약) 사용 여부 반영`도 같은 문구로 고친다.

- [ ] **Step 6: 전체 테스트**

Run: `$PY -m pytest -q`
Expected: 전부 PASS (1536 passed)

- [ ] **Step 7: 커밋**

```bash
git add -A Core Ui tests
git commit -m "refactor(server): 장기기억 토글 memory_summary_enable → memory_enable (값 복사 마이그레이션)"
```

---

### Task 2: 히스토리 뷰의 `System:BackgroundEvent` 치환

**Files:**
- Modify: `Core/ai/memory.py:95-144`
- Modify: `Core/server/handlers/observe.py:239`, `Core/server/handlers/notification.py:115`
- Test: `tests/db/test_memory.py`

- [ ] **Step 1: 실패 테스트 작성**

`tests/db/test_memory.py`의 `# ── 오케스트레이션` 섹션 앞에 추가:

```python
# ── 관찰·알림 발화(BackgroundEvent) 치환 ─────────────────────────


def test_background_event_user_constant_matches_client_contract():
    """클라 ChatLogFilter.BackgroundEventUser와 글자 단위로 같아야 한다 — 바꾸지 말 것."""
    assert memory.BACKGROUND_EVENT_USER == "System:BackgroundEvent"


def test_pairs_to_messages_replaces_background_event_user_with_note():
    pairs = [{"id": 1, "user": memory.BACKGROUND_EVENT_USER, "assistant": "새벽 2시예요, 주무세요!"}]
    out = memory.pairs_to_messages(pairs)
    assert out == [{"role": "user", "content": memory.BACKGROUND_EVENT_NOTE},
                   {"role": "assistant", "content": "새벽 2시예요, 주무세요!"}]
    assert "System:BackgroundEvent" not in out[0]["content"]


def test_pairs_to_messages_only_exact_match_is_replaced():
    pairs = [{"id": 1, "user": "System:BackgroundEvent 라고 뜨던데?", "assistant": "아, 그건 관찰 표식이에요."}]
    assert memory.pairs_to_messages(pairs)[0]["content"] == "System:BackgroundEvent 라고 뜨던데?"


def test_pair_tokens_counts_the_note_not_the_raw_marker():
    tok = FakeTokenizer()
    pair = {"id": 1, "user": memory.BACKGROUND_EVENT_USER, "assistant": "a"}
    assert memory._pair_tokens(pair, tok) == len(memory.BACKGROUND_EVENT_NOTE) + 1
```

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/db/test_memory.py -q -k background_event`
Expected: FAIL (`AttributeError: BACKGROUND_EVENT_USER`)

- [ ] **Step 3: 구현**

`Core/ai/memory.py`의 `CANCELLED_MARKER_PREFIX` 정의 아래에 추가:

```python
# 관찰·알림이 먼저 건넨 말은 user 칸에 이 문자열로 기록된다(handlers/observe.py·notification.py).
# 클라 ChatLogFilter.BackgroundEventUser와 글자 단위로 같아야 한다 — 로그 창 필터의 계약.
BACKGROUND_EVENT_USER = "System:BackgroundEvent"
# 프롬프트 히스토리에서 그 user 칸을 대신하는 고정 문구 — 모델이 "사용자가 System:BackgroundEvent라고
# 말했다"는 가짜 대화를 보지 않게 하되, 캐릭터의 선제 발화와 그 뒤 사용자 응답의 흐름은 살린다.
BACKGROUND_EVENT_NOTE = "(사용자 발화 없음 — 화면을 보고 먼저 건넨 말)"
```

`_pair_tokens`·`pairs_to_messages`를 다음으로 교체:

```python
def _user_view(text):
    """프롬프트로 나가는 user 칸 — 관찰·알림 표식은 고정 문구로 바꾼다(정확 일치만)."""
    return BACKGROUND_EVENT_NOTE if text == BACKGROUND_EVENT_USER else (text or "")


def _pair_tokens(pair, tokenizer=None) -> int:
    # 프롬프트에 실제로 들어가는 형태(user 치환·assistant 도구 요약 줄 제거 후)로 센다 —
    # 예산 계산과 전송 내용이 어긋나지 않게.
    return (estimate_tokens(_user_view(pair.get("user")), tokenizer)
            + estimate_tokens(strip_tool_summary(pair.get("assistant") or ""), tokenizer))
```

```python
def pairs_to_messages(pairs):
    """로그 쌍 목록을 role이 분리된 메시지 배열로 변환한다.

    user가 BACKGROUND_EVENT_USER면 BACKGROUND_EVENT_NOTE로 바꾸고, assistant에서는 도구 요약 줄을
    걷어낸다(strip_tool_summary 참고). DB 원문은 그대로 두고 **프롬프트로 나가는 뷰만** 거른다.
    요약 줄이 내용의 전부였던 턴도 빈 content로 메시지를 남겨 user/assistant 교대를 깨지 않는다.
    """
    messages = []
    for p in pairs:
        messages.append({"role": "user", "content": _user_view(p["user"])})
        messages.append({"role": "assistant", "content": strip_tool_summary(p["assistant"])})
    return messages
```

`Core/server/handlers/observe.py:239`와 `notification.py:115`의 `record_log("System:BackgroundEvent", ...)`를
`record_log(memory.BACKGROUND_EVENT_USER, ...)`로 바꾸고, 두 파일 상단 import에 `import Core.ai.memory as memory`를
추가한다(관찰 핸들러의 기존 import 블록 순서에 맞춰 `Core.ai.*` 줄 옆에).

- [ ] **Step 4: 통과 확인**

Run: `$PY -m pytest tests/db/test_memory.py tests/server -q`
Expected: PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/memory.py Core/server/handlers/observe.py Core/server/handlers/notification.py tests/db/test_memory.py
git commit -m "fix(server): 관찰·알림 발화의 System:BackgroundEvent가 프롬프트 히스토리에 유저 발화로 들어가던 오염 제거"
```

---

### Task 3: 스키마 — `memoryFacts`·`memoryFactSources`·`last_fact_log_id` + `MemoryFactsMixin`

**Files:**
- Modify: `Core/db/sql_schema.py` (EXPECTED_SCHEMA·_SEED_SQL·ensure_schema)
- Create: `Core/db/sql_memory.py`
- Modify: `Core/db/sql.py:16-19,142-164`
- Test: `tests/db/test_sql_memory.py` (생성), `tests/db/test_sql_filter.py:220-228,360-362`, `tests/db/test_sql_register.py:25-32`

- [ ] **Step 1: 실패 테스트 작성**

`tests/db/test_sql_memory.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/db/test_sql_memory.py
# memoryFacts·memoryFactSources 스키마 + MemoryFactsMixin(실SQLite 왕복) + 로그 삭제 cascade.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.db.sql_schema import ensure_schema


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    return DatabaseManager()


def _raw(db):
    db.connect(); db.close()
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn


# ── 스키마 ───────────────────────────────────────────────────────────────────

def test_schema_has_fact_tables_and_unique_source_index(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    tables = {r[0] for r in conn.execute("SELECT name FROM sqlite_master WHERE type='table'")}
    assert {"memoryFacts", "memoryFactSources"} <= tables
    cols = {r[1] for r in conn.execute("PRAGMA table_info(memoryState)")}
    assert "last_fact_log_id" in cols
    conn.execute("INSERT INTO memoryFactSources (fact_id, log_id) VALUES (1, 1)")
    with pytest.raises(sqlite3.IntegrityError):
        conn.execute("INSERT INTO memoryFactSources (fact_id, log_id) VALUES (1, 1)")
    assert ensure_schema(conn)["created"] == []          # 멱등


def test_memory_state_seed_has_fact_watermark(db):
    assert db.fetch_memory_state()["last_fact_log_id"] == 0


# ── MemoryFactsMixin ─────────────────────────────────────────────────────────

def test_fetch_logs_for_extraction_includes_background_rows_and_respects_limit(db):
    db.insert_log("u1", "a1", "neutral")
    db.insert_log("System:BackgroundEvent", "선제 발화", "neutral")
    db.insert_log("u3", "", "neutral")                    # 응답 없는 행은 제외
    db.insert_log("u4", "a4", "neutral")
    rows = db.fetch_logs_for_extraction(0, 2)
    assert [r["id"] for r in rows] == [1, 2]
    assert set(rows[0]) == {"id", "user", "assistant", "userTime"}
    assert [r["id"] for r in db.fetch_logs_for_extraction(2, 10)] == [4]


def test_apply_fact_patch_adds_updates_deletes_and_advances_watermark(db):
    ok = db.apply_fact_patch({"add": [{"content": "사용자는 서울에 산다", "category": "profile"},
                                     {"content": "고양이 모카를 키운다", "category": "relationship"}],
                              "update": [], "delete": []}, source_log_ids=[3, 4], watermark=4)
    assert ok is True
    facts = db.fetch_facts()
    assert [(f["content"], f["category"], f["origin"], f["sources"]) for f in facts] == [
        ("사용자는 서울에 산다", "profile", "extracted", [3, 4]),
        ("고양이 모카를 키운다", "relationship", "extracted", [3, 4])]
    assert db.fetch_memory_state()["last_fact_log_id"] == 4

    ok = db.apply_fact_patch({"add": [], "update": [{"id": facts[0]["id"], "content": "사용자는 부산에 산다"}],
                              "delete": [facts[1]["id"]]}, source_log_ids=[7], watermark=7)
    assert ok is True
    facts = db.fetch_facts()
    assert len(facts) == 1
    assert facts[0]["content"] == "사용자는 부산에 산다"
    assert facts[0]["sources"] == [3, 4, 7]                # 갱신은 출처를 누적한다
    raw = _raw(db)
    assert raw.execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 3   # 고아 출처 정리
    assert db.fetch_memory_state()["last_fact_log_id"] == 7


def test_apply_fact_patch_update_on_user_fact_keeps_origin_and_adds_no_sources(db):
    fid = db.insert_fact("직접 적은 사실", "other")
    assert db.apply_fact_patch({"add": [], "update": [{"id": fid, "content": "모델이 고친 사실"}],
                                "delete": []}, source_log_ids=[9], watermark=9) is True
    fact = db.fetch_facts()[0]
    assert (fact["content"], fact["origin"], fact["sources"]) == ("모델이 고친 사실", "user", [])


def test_advance_fact_watermark(db):
    assert db.advance_fact_watermark(12) is True
    assert db.fetch_memory_state()["last_fact_log_id"] == 12


def test_insert_update_delete_fact(db):
    fid = db.insert_fact("사용자는 커피를 좋아한다", "preference")
    assert isinstance(fid, int)
    f = db.fetch_facts()[0]
    assert (f["id"], f["origin"], f["sources"], f["category"]) == (fid, "user", [], "preference")
    assert f["created_at"] and f["updated_at"]

    assert db.update_fact(fid, content="사용자는 홍차를 좋아한다") is True
    assert db.update_fact(fid, category="other") is True
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"]) == ("사용자는 홍차를 좋아한다", "other")
    assert db.update_fact(999, content="x") is False

    assert db.delete_fact(fid) is True
    assert db.delete_fact(fid) is False
    assert db.fetch_facts() == []


def test_update_fact_turns_extracted_into_user_and_drops_sources(db):
    db.apply_fact_patch({"add": [{"content": "추출된 사실", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[5], watermark=5)
    fid = db.fetch_facts()[0]["id"]
    assert db.update_fact(fid, content="사용자가 고친 사실") is True
    f = db.fetch_facts()[0]
    assert (f["origin"], f["sources"]) == ("user", [])


def test_clear_facts_extracted_only_keeps_user_facts(db):
    db.apply_fact_patch({"add": [{"content": "추출 1", "category": "other"},
                                 {"content": "추출 2", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    db.insert_fact("직접 작성", "other")
    assert db.clear_facts(extracted_only=True) == 2
    facts = db.fetch_facts()
    assert [f["content"] for f in facts] == ["직접 작성"]
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 0
    assert db.clear_facts(extracted_only=False) == 1
    assert db.fetch_facts() == []
```

`tests/db/test_sql_filter.py`의 두 곳을 고친다 — `test_memory_state_roundtrip`의 기대 dict 두 개와
`test_delete_all_logs_resets_memory_state`의 기대 dict에 `"last_fact_log_id": 0`을 추가한다:

```python
    assert db.fetch_memory_state() == {
        "window_start_log_id": 0, "summary": "", "last_summary_log_id": 0, "last_fact_log_id": 0}
```
```python
    assert state == {"window_start_log_id": 7,
                     "summary": "- 사용자는 고양이를 키운다",
                     "last_summary_log_id": 5, "last_fact_log_id": 0}
```
(`test_delete_all_logs_resets_memory_state`도 첫 번째와 같은 dict.)

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/db/test_sql_memory.py tests/db/test_sql_filter.py -q`
Expected: 새 테스트 전부 FAIL, `test_memory_state_roundtrip` FAIL

- [ ] **Step 3: 스키마 구현**

`Core/db/sql_schema.py`의 `EXPECTED_SCHEMA["memoryState"]["columns"]`에 `"last_summary_log_id"` 다음 줄로:

```python
            "last_fact_log_id": "INTEGER DEFAULT 0",   # 사실 추출 워터마크 — 이 id까지 추출 검토 완료(2026-09-03)
```

`"speakerProfile"` 항목 뒤(딕셔너리 끝)에:

```python
    # 항목별 사실 기억(2026-09-03 스펙 §3). content 한 줄·category 6종·origin extracted|user.
    "memoryFacts": {
        "columns": {
            "id": "INTEGER PRIMARY KEY AUTOINCREMENT",
            "content": "TEXT NOT NULL",
            "category": "TEXT NOT NULL DEFAULT 'other'",
            "origin": "TEXT NOT NULL DEFAULT 'extracted'",
            "created_at": "TEXT",
            "updated_at": "TEXT",
        },
    },
    # 사실 ↔ 출처 로그. (fact_id, log_id) 유일 — 복합 PK는 컬럼 딕셔너리로 못 만들어 _INDEX_SQL이 보장한다.
    # 외래키는 쓰지 않는다(연결마다 PRAGMA 필요) — 정리는 삭제 메서드가 명시적으로 한다.
    "memoryFactSources": {
        "columns": {
            "fact_id": "INTEGER NOT NULL",
            "log_id": "INTEGER NOT NULL",
        },
    },
```

`_SEED_SQL`의 memoryState 항목을 다음으로 바꾸고, 인덱스 튜플을 추가한다:

```python
_SEED_SQL = (
    "INSERT OR IGNORE INTO serverSettings (id) VALUES (1)",
    "INSERT OR IGNORE INTO memoryState "
    "(id, window_start_log_id, summary, last_summary_log_id, last_fact_log_id) VALUES (1, 0, '', 0, 0)",
    "INSERT OR IGNORE INTO speakerProfile (id, profile) VALUES (1, '{}')",
)

# 컬럼 딕셔너리로 표현할 수 없는 제약 — 테이블 생성 뒤 멱등으로 보장한다.
_INDEX_SQL = (
    "CREATE UNIQUE INDEX IF NOT EXISTS idx_memoryFactSources ON memoryFactSources(fact_id, log_id)",
)
```

`ensure_schema`의 `for seed in _SEED_SQL:` 루프 바로 앞에:

```python
    for ddl in _INDEX_SQL:
        conn.execute(ddl)
```

- [ ] **Step 4: 믹스인 구현**

`Core/db/sql_memory.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_memory.py
# DatabaseManager의 항목별 사실 기억(memoryFacts·memoryFactSources) 부분 (MemoryFactsMixin).
# 스펙 2026-09-03 §7. 주의: Core/db/sql.py의 DatabaseManager에 믹스인된다. self._cursor()·
# self.connection·self.close()를 전제로 하며 단독 사용 불가. sql.py를 import하지 않는다(순환).
# 실패는 예외 대신 []/None/False/0 — 호출부(워커·관리 API)는 경고만 남기고 계속 간다.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3
from datetime import datetime


def _now_str() -> str:
    # sql._now_str과 같은 포맷 (순환 import 회피로 복제)
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


class MemoryFactsMixin:
    """memoryFacts 조회·편집. 출처(memoryFactSources)는 항상 사실과 함께 정리한다."""

    # ── 추출 입력 ────────────────────────────────────────────────

    def fetch_logs_for_extraction(self, after_id: int, limit: int):
        """id > after_id인 로그를 오래된 순으로 최대 limit개. 응답 없는 행은 제외.
        관찰·알림 행(user = System:BackgroundEvent)은 **포함**한다 — 호출자가 걸러내되 워터마크는
        그 행까지 전진해야 같은 행을 매 턴 다시 읽지 않는다."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute(
                "SELECT id, user, assistant, userTime FROM logs "
                "WHERE id > ? AND assistant IS NOT NULL AND assistant != '' "
                "ORDER BY id ASC LIMIT ?",
                (int(after_id), max(1, int(limit))),
            )
            rows = [dict(r) for r in cur.fetchall()]
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 추출 대상 로그 조회 실패: {e}")
            return []
        finally:
            self.close()

    def fetch_facts(self):
        """전체 사실(id 오름차순) + 각 사실의 sources(log_id 오름차순 목록)."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute("SELECT id, content, category, origin, created_at, updated_at "
                        "FROM memoryFacts ORDER BY id ASC")
            facts = [dict(r) for r in cur.fetchall()]
            by_id = {}
            for f in facts:
                f["sources"] = []
                by_id[f["id"]] = f
            cur.execute("SELECT fact_id, log_id FROM memoryFactSources ORDER BY log_id ASC")
            for row in cur.fetchall():
                fact = by_id.get(row["fact_id"])
                if fact is not None:
                    fact["sources"].append(row["log_id"])
            cur.close()
            return facts
        except sqlite3.Error as e:
            print(f"❌ memoryFacts 조회 실패: {e}")
            return []
        finally:
            self.close()

    # ── 추출 결과 반영 ───────────────────────────────────────────

    @staticmethod
    def _insert_sources(cur, fact_id, log_ids):
        for log_id in log_ids:
            cur.execute("INSERT OR IGNORE INTO memoryFactSources (fact_id, log_id) VALUES (?, ?)",
                        (int(fact_id), int(log_id)))

    @staticmethod
    def _purge_orphan_sources(cur):
        cur.execute("DELETE FROM memoryFactSources "
                    "WHERE fact_id NOT IN (SELECT id FROM memoryFacts)")

    def apply_fact_patch(self, patch: dict, source_log_ids, watermark: int) -> bool:
        """검증된 패치(add/update/delete)를 한 트랜잭션으로 적용하고 워터마크를 전진한다.

        add는 origin=extracted + 출처 source_log_ids. update는 content 갱신 + (extracted면) 출처 누적 —
        user 사실은 origin·출처를 건드리지 않는다(로그 삭제 면역 유지). delete는 사실 삭제 후 고아 출처 정리.
        """
        cur = self._cursor()
        if cur is None:
            return False
        now = _now_str()
        try:
            for fact_id in patch.get("delete") or ():
                cur.execute("DELETE FROM memoryFacts WHERE id = ?", (int(fact_id),))
            for item in patch.get("update") or ():
                cur.execute("UPDATE memoryFacts SET content = ?, updated_at = ? WHERE id = ?",
                            (item["content"], now, int(item["id"])))
                cur.execute("SELECT origin FROM memoryFacts WHERE id = ?", (int(item["id"]),))
                row = cur.fetchone()
                if row is not None and row["origin"] == "extracted":
                    self._insert_sources(cur, item["id"], source_log_ids)
            for item in patch.get("add") or ():
                cur.execute("INSERT INTO memoryFacts (content, category, origin, created_at, updated_at) "
                            "VALUES (?, ?, 'extracted', ?, ?)",
                            (item["content"], item["category"], now, now))
                self._insert_sources(cur, cur.lastrowid, source_log_ids)
            self._purge_orphan_sources(cur)
            cur.execute("UPDATE memoryState SET last_fact_log_id = ?, updated_at = ? WHERE id = 1",
                        (int(watermark), now))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 기억 패치 적용 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()

    def advance_fact_watermark(self, log_id: int) -> bool:
        """LLM 호출 없이 워터마크만 전진(관찰 행만인 배치·실패 상한 도달 배치 건너뜀)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("UPDATE memoryState SET last_fact_log_id = ?, updated_at = ? WHERE id = 1",
                        (int(log_id), _now_str()))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 기억 워터마크 갱신 실패: {e}")
            return False
        finally:
            self.close()

    # ── 관리 UI 편집 ─────────────────────────────────────────────

    def insert_fact(self, content: str, category: str):
        """직접 작성 사실(origin=user, 출처 없음). 새 id 또는 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            now = _now_str()
            cur.execute("INSERT INTO memoryFacts (content, category, origin, created_at, updated_at) "
                        "VALUES (?, ?, 'user', ?, ?)", (content, category, now, now))
            self.connection.commit()
            fact_id = cur.lastrowid
            cur.close()
            return fact_id
        except sqlite3.Error as e:
            print(f"❌ 기억 추가 실패: {e}")
            return None
        finally:
            self.close()

    def update_fact(self, fact_id: int, content=None, category=None) -> bool:
        """내용/분류 갱신 + origin을 user로 전환 + 출처 제거(사용자가 손댄 사실은 로그 삭제와 무관)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            sets, params = ["origin = 'user'", "updated_at = ?"], [_now_str()]
            if content is not None:
                sets.append("content = ?")
                params.append(content)
            if category is not None:
                sets.append("category = ?")
                params.append(category)
            params.append(int(fact_id))
            cur.execute(f"UPDATE memoryFacts SET {', '.join(sets)} WHERE id = ?", params)
            changed = cur.rowcount > 0
            if changed:
                cur.execute("DELETE FROM memoryFactSources WHERE fact_id = ?", (int(fact_id),))
            self.connection.commit()
            cur.close()
            return changed
        except sqlite3.Error as e:
            print(f"❌ 기억 수정 실패: {e}")
            return False
        finally:
            self.close()

    def delete_fact(self, fact_id: int) -> bool:
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM memoryFacts WHERE id = ?", (int(fact_id),))
            deleted = cur.rowcount > 0
            cur.execute("DELETE FROM memoryFactSources WHERE fact_id = ?", (int(fact_id),))
            self.connection.commit()
            cur.close()
            return deleted
        except sqlite3.Error as e:
            print(f"❌ 기억 삭제 실패: {e}")
            return False
        finally:
            self.close()

    def clear_facts(self, extracted_only: bool) -> int:
        """extracted_only=True면 로그에서 나온 사실만, False면 전부. 지운 사실 수(실패 -1)."""
        cur = self._cursor()
        if cur is None:
            return -1
        try:
            if extracted_only:
                cur.execute("DELETE FROM memoryFacts WHERE origin = 'extracted'")
            else:
                cur.execute("DELETE FROM memoryFacts")
            n = cur.rowcount
            self._purge_orphan_sources(cur)
            self.connection.commit()
            cur.close()
            return n
        except sqlite3.Error as e:
            print(f"❌ 기억 초기화 실패: {e}")
            return -1
        finally:
            self.close()
```

`Core/db/sql.py`:

```python
from Core.db.sql_memory import MemoryFactsMixin
from Core.db.sql_settings import SettingsMixin
from Core.db.sql_speaker import SpeakerProfileMixin
```
```python
class DatabaseManager(SettingsMixin, SpeakerProfileMixin, MemoryFactsMixin):
```
```python
    _MEMORY_STATE_DEFAULT = {"window_start_log_id": 0, "summary": "", "last_summary_log_id": 0,
                             "last_fact_log_id": 0}
```
`fetch_memory_state`의 SELECT를 `"SELECT window_start_log_id, summary, last_summary_log_id, last_fact_log_id "`로.

- [ ] **Step 5: 통과 확인 + 전체**

Run: `$PY -m pytest tests/db -q` → PASS. Run: `$PY -m pytest -q` → 전부 PASS.

- [ ] **Step 6: 커밋**

```bash
git add Core/db tests/db
git commit -m "feat(db): memoryFacts·memoryFactSources 테이블과 MemoryFactsMixin(사실 CRUD·패치 적용·워터마크)"
```

---

### Task 4: `Core/ai/memory.py` — 가시성·프롬프트 블록·추출 프롬프트·패치 검증·`run_pending_extraction`

**Files:**
- Modify: `Core/runtime/server_config.py:97-101`
- Modify: `Core/ai/memory.py`
- Test: `tests/db/test_memory.py`

- [ ] **Step 1: 설정 상수 추가**

`Core/runtime/server_config.py`의 `SUMMARY_MAX_TOKENS` 줄 아래에(요약 상수 삭제는 Task 7):

```python
    # 항목별 사실 기억(2026-09-03 스펙 §4-1) — 코드 상수, UI 미노출
    MEMORY_EXTRACT_MAX_PAIRS = 10     # 추출 1회당 검토할 최대 대화 쌍
    MEMORY_FACT_MAX_CHARS = 120       # 사실 한 줄 최대 글자
    MEMORY_FACTS_MAX_COUNT = 80       # 사실 총 건수 상한 (넘는 add는 버린다)
    MEMORY_PROMPT_MAX_TOKENS = 1500   # 프롬프트 [기억하고 있는 사실] 블록 토큰 상한
    MEMORY_EXTRACT_MAX_TOKENS = 1024  # 추출 응답(JSON 패치) 토큰 상한
    MEMORY_BATCH_MAX_FAILURES = 3     # 같은 배치 연속 실패 상한 — 도달하면 건너뛴다
```

`tests/runtime/test_server_config.py::test_memory_constants_exist`에 다음 단언을 추가:

```python
    assert server_config.LLM.MEMORY_EXTRACT_MAX_PAIRS == 10
    assert server_config.LLM.MEMORY_FACT_MAX_CHARS == 120
    assert server_config.LLM.MEMORY_FACTS_MAX_COUNT == 80
    assert server_config.LLM.MEMORY_PROMPT_MAX_TOKENS == 1500
    assert server_config.LLM.MEMORY_EXTRACT_MAX_TOKENS == 1024
    assert server_config.LLM.MEMORY_BATCH_MAX_FAILURES == 3
```

- [ ] **Step 2: 실패 테스트 작성**

`tests/db/test_memory.py` 끝에 추가:

```python
# ── 사실 기억: 가시성·프롬프트 블록 ───────────────────────────────────────────


def _fact(fid, content, category="other", origin="extracted", sources=(), updated_at="2026-09-01 00:00:00"):
    return {"id": fid, "content": content, "category": category, "origin": origin,
            "sources": list(sources), "created_at": updated_at, "updated_at": updated_at}


def test_select_visible_facts_three_conditions_and_order():
    facts = [
        _fact(1, "윈도우 안", sources=[10, 12]),                  # 출처 12 > 경계 11 → 숨김
        _fact(2, "밀려남", category="plan", sources=[5, 11]),      # 전부 ≤ 11 → 보임
        _fact(3, "출처 없음", category="event"),                    # 이관된 요약 등 → 보임
        _fact(4, "직접 작성", category="profile", origin="user", sources=[99]),  # user → 항상
    ]
    out = memory.select_visible_facts(facts, window_start_log_id=11)
    assert [f["id"] for f in out] == [4, 2, 3]                  # profile → plan → event 순


def test_select_visible_facts_unknown_category_sorts_last():
    facts = [_fact(1, "a", category="weird"), _fact(2, "b", category="other")]
    assert [f["id"] for f in memory.select_visible_facts(facts, 0)] == [2, 1]


def test_format_memory_block_shape():
    facts = [_fact(1, "사용자는 서울에 산다", category="profile"),
             _fact(2, "2026-09-09 병원 예약", category="plan")]
    block = memory.format_memory_block(facts, FakeTokenizer(), max_tokens=10_000)
    assert block.startswith("[기억하고 있는 사실]\n")
    assert "- (인적사항) 사용자는 서울에 산다\n- (약속·일정) 2026-09-09 병원 예약" in block
    assert memory.format_memory_block([], FakeTokenizer(), 100) == ""


def test_format_memory_block_drops_oldest_updated_first_when_over_budget():
    facts = [_fact(1, "새것" * 10, updated_at="2026-09-03 00:00:00"),
             _fact(2, "옛것" * 10, updated_at="2026-09-01 00:00:00"),
             _fact(3, "중간" * 10, updated_at="2026-09-02 00:00:00")]
    header = len(memory.MEMORY_BLOCK_HEADER)
    line = len("- (기타) " + "새것" * 10) + 1
    block = memory.format_memory_block(facts, FakeTokenizer(), max_tokens=header + line * 2)
    assert "옛것" not in block and "새것" in block and "중간" in block
    assert block.index("새것") < block.index("중간")            # 남은 항목은 원래 순서(id) 유지


# ── 사실 기억: 추출 프롬프트·패치 검증 ────────────────────────────────────────


def test_build_extract_messages_lists_facts_with_ids_and_dates_dialog(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    facts = [_fact(12, "사용자는 서울에 산다", category="profile"),
             _fact(15, "2026-09-09 병원 예약", category="plan", origin="user")]
    pairs = [{"id": 3, "user": "안녕", "assistant": "안녕하세요\n" + MARKER, "userTime": "2026-09-02 15:31:39"},
             {"id": 4, "user": "고양이 데려왔어", "assistant": "우와!", "userTime": "2026-09-03 02:00:00"}]
    messages = memory.build_extract_messages(facts, pairs)
    assert messages[0] == {"role": "system", "content": memory.EXTRACT_SYSTEM_PROMPT}
    body = messages[1]["content"]
    assert "[현재 기억 목록] (2/80건)" in body
    assert "#12 (인적사항) 사용자는 서울에 산다" in body
    assert "#15 (약속·일정) [직접 작성] 2026-09-09 병원 예약" in body
    assert "--- 2026-09-02 ---\nuser: 안녕\nassistant: 안녕하세요\n--- 2026-09-03 ---\nuser: 고양이 데려왔어" in body
    assert MARKER not in body


def test_build_extract_messages_without_facts_says_none():
    body = memory.build_extract_messages([], [{"id": 1, "user": "u", "assistant": "a", "userTime": ""}])[1]["content"]
    assert "(없음)" in body and "--- 날짜 미상 ---" in body


def test_sanitize_fact_content_rules():
    assert memory.sanitize_fact_content("  사용자는\n 서울에   산다 ", 120) == "사용자는 서울에 산다"
    assert memory.sanitize_fact_content("가" * 130, 120) == "가" * 120
    assert memory.sanitize_fact_content("   ", 120) is None
    assert memory.sanitize_fact_content(None, 120) is None
    assert memory.sanitize_fact_content("user: 대화체", 120) is None
    assert memory.sanitize_fact_content(MARKER, 120) is None


def test_validate_patch_filters_everything_the_model_may_get_wrong():
    facts = [_fact(1, "기존 사실"), _fact(2, "직접 작성", origin="user"), _fact(3, "삭제될 사실")]
    raw = {
        "add": [{"content": "기존 사실", "category": "profile"},          # 완전 중복 → 무시
                {"content": "새 사실", "category": "이상한값"},            # 분류 폴백 other
                {"content": "새 사실", "category": "event"},               # 같은 패치 안 중복 → 무시
                {"content": "  ", "category": "event"}],                   # 빈 내용 → 무시
        "update": [{"id": 2, "content": "직접 작성 갱신"},                 # user도 갱신 가능
                   {"id": 999, "content": "없는 id"},                       # 무시
                   {"id": 3, "content": "삭제와 겹침"},                    # delete 우선 → 무시
                   {"id": 1, "content": "기존 사실"}],                      # 내용 동일 → 무시
        "delete": [3, 2, 999],                                             # user(2)·없는 id 무시
    }
    patch = memory.validate_patch(raw, facts, max_count=80, max_chars=120)
    assert patch == {"add": [{"content": "새 사실", "category": "other"}],
                     "update": [{"id": 2, "content": "직접 작성 갱신"}],
                     "delete": [3]}


def test_validate_patch_enforces_total_cap_after_deletes():
    facts = [_fact(i, f"사실 {i}") for i in range(1, 4)]
    raw = {"add": [{"content": "a", "category": "other"}, {"content": "b", "category": "other"}],
           "update": [], "delete": [1]}
    patch = memory.validate_patch(raw, facts, max_count=3, max_chars=120)
    assert [a["content"] for a in patch["add"]] == ["a"]        # 3-1=2건 → 1건만 더 들어간다


def test_validate_patch_non_dict_is_empty():
    assert memory.validate_patch("garbage", [], 80, 120) == {"add": [], "update": [], "delete": []}


# ── 사실 기억: run_pending_extraction (실SQLite 왕복) ─────────────────────────


@pytest.fixture
def extract_env(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_PAIRS", 10)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    memory._batch_failures.clear()
    return db


def _patch_json(add=(), update=(), delete=()):
    import json
    return json.dumps({"add": list(add), "update": list(update), "delete": list(delete)}, ensure_ascii=False)


def test_run_pending_extraction_disabled_or_nothing_pending(extract_env, monkeypatch):
    called = []
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    extract_env.insert_log("u", "a", "neutral")
    assert memory.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    extract_env.advance_fact_watermark(1)
    assert memory.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    assert called == []


def test_run_pending_extraction_applies_patch_with_sources_and_watermark(extract_env):
    extract_env.insert_log("고양이 데려왔어, 이름은 모카", "귀여워요!", "neutral")
    extract_env.insert_log("다음주 화요일 병원", "기억할게요", "neutral")
    seen = {}

    def fake_llm(messages):
        seen["messages"] = messages
        return _patch_json(add=[{"content": "사용자는 고양이 모카를 키운다", "category": "relationship"}])

    assert memory.run_pending_extraction(extract_env, fake_llm) is True
    facts = extract_env.fetch_facts()
    assert [(f["content"], f["sources"]) for f in facts] == [("사용자는 고양이 모카를 키운다", [1, 2])]
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 2
    assert "고양이 데려왔어" in seen["messages"][1]["content"]


def test_run_pending_extraction_skips_background_rows_but_advances_watermark(extract_env):
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제 발화", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "또 선제 발화", "neutral")
    called = []
    assert memory.run_pending_extraction(extract_env, lambda m: called.append(m)) is False
    assert called == []
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 2

    extract_env.insert_log("진짜 대화", "응답", "neutral")
    extract_env.insert_log(memory.BACKGROUND_EVENT_USER, "선제", "neutral")
    memory.run_pending_extraction(extract_env, lambda m: called.append(m) or _patch_json())
    body = called[0][1]["content"]
    assert "진짜 대화" in body and "선제" not in body
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 4


def test_run_pending_extraction_cancelled_none_keeps_state_and_no_failure_count(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    assert memory.run_pending_extraction(extract_env, lambda m: None) is False
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
    assert memory._batch_failures == {}


def test_run_pending_extraction_skips_batch_after_max_failures(extract_env):
    extract_env.insert_log("u", "a", "neutral")

    def boom(messages):
        raise RuntimeError("LLM down")

    for n in (1, 2):
        assert memory.run_pending_extraction(extract_env, boom) is False
        assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
        assert memory._batch_failures == {1: n}
    assert memory.run_pending_extraction(extract_env, boom) is False       # 3회째 — 건너뜀
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 1
    assert memory._batch_failures == {}


def test_run_pending_extraction_invalid_json_counts_as_failure(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    assert memory.run_pending_extraction(extract_env, lambda m: "not json") is False
    assert memory._batch_failures == {1: 1}


def test_run_pending_extraction_success_clears_failure_count(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    memory._batch_failures[1] = 2
    assert memory.run_pending_extraction(extract_env, lambda m: _patch_json()) is True
    assert memory._batch_failures == {}


def test_run_pending_extraction_skips_when_already_running(extract_env):
    extract_env.insert_log("u", "a", "neutral")
    memory._extract_lock.acquire()
    try:
        assert memory.run_pending_extraction(extract_env, lambda m: _patch_json()) is False
    finally:
        memory._extract_lock.release()
    assert extract_env.fetch_memory_state()["last_fact_log_id"] == 0
```

- [ ] **Step 3: 실패 확인**

Run: `$PY -m pytest tests/db/test_memory.py -q`
Expected: 새 테스트 FAIL (`AttributeError`)

- [ ] **Step 4: 구현**

`Core/ai/memory.py` 상단 import에 `import json`을 추가하고, `_DIALOG_REMNANT_PATTERN` 정의 아래에 추가:

```python
# ──────────────────────────────────────────────────────────────────────────────
# 항목별 사실 기억 (스펙 2026-09-03)
# ──────────────────────────────────────────────────────────────────────────────
FACT_CATEGORIES = ("profile", "preference", "relationship", "plan", "event", "other")
FACT_CATEGORY_LABELS = {
    "profile": "인적사항", "preference": "취향", "relationship": "관계",
    "plan": "약속·일정", "event": "사건", "other": "기타",
}

MEMORY_BLOCK_HEADER = (
    "[기억하고 있는 사실]\n"
    "이전 대화에서 알게 된 사실입니다. 자연스럽게 참고하되, 목록을 읽어주듯 나열하지 마십시오."
)

# 추출은 프로세스 내에서 동시에 하나만 실행한다 (중복 실행 시 lost-update 방지)
_extract_lock = threading.Lock()
# 배치 시작 log id → 연속 실패 횟수. 프로세스 메모리 — 재시작이면 0부터(무해).
_batch_failures = {}

# llama-server json_schema 파라미터로 전달 — 출력이 문법 수준에서 강제된다(관찰 모드와 같은 경로).
EXTRACT_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "add": {"type": "array", "items": {
            "type": "object",
            "properties": {"content": {"type": "string"},
                           "category": {"type": "string", "enum": list(FACT_CATEGORIES)}},
            "required": ["content", "category"], "additionalProperties": False}},
        "update": {"type": "array", "items": {
            "type": "object",
            "properties": {"id": {"type": "integer"}, "content": {"type": "string"}},
            "required": ["id", "content"], "additionalProperties": False}},
        "delete": {"type": "array", "items": {"type": "integer"}},
    },
    "required": ["add", "update", "delete"],
    "additionalProperties": False,
}

EXTRACT_SYSTEM_PROMPT = (
    "[시스템: 대화 기억 추출 엔진]\n"
    "당신은 캐릭터 자아를 버리고 대화에서 오래 기억할 사실만 골라내는 엔진입니다.\n\n"
    "[규칙]\n"
    "1. 사용자의 인적 사항(profile), 취향(preference), 관계·가족·친구·반려동물(relationship), "
    "약속·일정(plan), 중요한 사건(event)만 기억합니다. 인사·잡담·일회성 감상·캐릭터의 말은 기억하지 않습니다.\n"
    "2. 각 사실은 3인칭 한 문장(120자 이하)으로 씁니다. \"사용자는 …\" 형태.\n"
    "3. 시점이 중요한 사실(약속·일정·사건)은 그 대화의 날짜를 기준으로 절대 날짜(YYYY-MM-DD)를 내용에 "
    "포함합니다. \"내일\"·\"다음주\" 같은 상대 표현은 절대 날짜로 바꿉니다.\n"
    "4. [현재 기억 목록]과 겹치면 add하지 말고, 바뀐 내용이면 그 id로 update합니다. 더는 사실이 아니게 된 "
    "항목은 delete합니다. 단, 표시가 [직접 작성]인 항목은 delete하지 마십시오.\n"
    "5. 기억 목록이 상한에 가까우면 비슷한 항목을 update로 합치고 사소한 항목을 delete하십시오.\n"
    "6. 새로 기억할 것이 없으면 세 배열을 모두 비워 둡니다.\n"
    "7. JSON 외에는 어떠한 텍스트도 출력하지 마십시오.\n"
)

_WS_RUN = re.compile(r"\s+")


def _category_rank(category) -> int:
    return FACT_CATEGORIES.index(category) if category in FACT_CATEGORIES else len(FACT_CATEGORIES)


def _category_label(category) -> str:
    return FACT_CATEGORY_LABELS.get(category, FACT_CATEGORY_LABELS["other"])


def select_visible_facts(facts, window_start_log_id):
    """프롬프트에 노출할 사실 — 직접 작성(user)이거나, 출처가 없거나, 출처 로그가 전부 윈도우 밖.

    아직 윈도우 안에 원문이 있는 사실은 숨긴다: 원문과 중복이고, 매 턴 system이 바뀌면
    llama.cpp KV 캐시 프리픽스가 깨진다. 트리밍(경계 전진) 시점에만 노출 집합이 바뀐다.
    정렬은 분류 순서(FACT_CATEGORIES) → id 오름차순.
    """
    visible = []
    for f in facts:
        sources = f.get("sources") or []
        if f.get("origin") == "user" or not sources or max(sources) <= window_start_log_id:
            visible.append(f)
    return sorted(visible, key=lambda f: (_category_rank(f.get("category")), f["id"]))


def _fact_line(fact) -> str:
    return f"- ({_category_label(fact.get('category'))}) {fact['content']}"


def format_memory_block(facts, tokenizer, max_tokens) -> str:
    """[기억하고 있는 사실] 블록. 상한을 넘으면 updated_at이 오래된 것부터 뺀다(남은 순서는 유지)."""
    if not facts:
        return ""
    kept = list(facts)

    def render(items):
        return MEMORY_BLOCK_HEADER + "\n" + "\n".join(_fact_line(f) for f in items)

    if estimate_tokens(render(kept), tokenizer) > max_tokens:
        by_age = sorted(kept, key=lambda f: (f.get("updated_at") or "", f["id"]))
        while len(kept) > 1 and estimate_tokens(render(kept), tokenizer) > max_tokens:
            dropped = by_age.pop(0)
            kept = [f for f in kept if f["id"] != dropped["id"]]
        print(f"⚠️ [기억] 프롬프트 상한 {max_tokens}토큰 초과 — 오래된 {len(facts) - len(kept)}건 제외")
    return render(kept)


def build_extract_messages(facts, pairs):
    """현재 기억 목록(id 포함) + 새 대화(날짜 구분선)로 추출 요청 메시지를 만든다."""
    if facts:
        lines = []
        for f in facts:
            mark = " [직접 작성]" if f.get("origin") == "user" else ""
            lines.append(f"#{f['id']} ({_category_label(f.get('category'))}){mark} {f['content']}")
        fact_text = "\n".join(lines)
    else:
        fact_text = "(없음)"

    dialog, last_date = [], None
    for p in pairs:
        date = (p.get("userTime") or "")[:10] or "날짜 미상"
        if date != last_date:
            dialog.append(f"--- {date} ---")
            last_date = date
        dialog.append(f"user: {p['user']}")
        dialog.append(f"assistant: {strip_tool_summary(p['assistant'])}")

    max_count = server_config.LLM.MEMORY_FACTS_MAX_COUNT
    user_content = (
        f"[현재 기억 목록] ({len(facts)}/{max_count}건)\n{fact_text}\n\n"
        f"[새 대화]\n" + "\n".join(dialog)
    )
    return [
        {"role": "system", "content": EXTRACT_SYSTEM_PROMPT},
        {"role": "user", "content": user_content},
    ]


def sanitize_fact_content(text, max_chars):
    """사실 한 줄 정제 — 공백 접기·strip·길이 자르기. 빈 값·대화체 잔재·서버 표식은 None."""
    if not isinstance(text, str):
        return None
    s = _WS_RUN.sub(" ", text).strip()
    if not s or _DIALOG_REMNANT_PATTERN.search(s):
        return None
    if s.startswith(TOOL_SUMMARY_PREFIX) or s.startswith(CANCELLED_MARKER_PREFIX):
        return None
    return s[:max_chars].rstrip()


def validate_patch(raw, facts, max_count, max_chars) -> dict:
    """모델 패치를 정제한다 — 없는 id·직접 작성 삭제·중복·빈 내용·상한 초과를 걸러낸 add/update/delete."""
    patch = {"add": [], "update": [], "delete": []}
    if not isinstance(raw, dict):
        return patch
    by_id = {f["id"]: f for f in facts}
    existing = {f["content"] for f in facts}

    for fid in raw.get("delete") or []:
        if not isinstance(fid, int) or fid not in by_id:
            continue
        if by_id[fid].get("origin") == "user":
            print(f"⚠️ [기억] 직접 작성 항목 #{fid} 삭제 요청 무시")
            continue
        patch["delete"].append(fid)
    deleted = set(patch["delete"])

    for item in raw.get("update") or []:
        if not isinstance(item, dict):
            continue
        fid = item.get("id")
        if not isinstance(fid, int) or fid not in by_id or fid in deleted:
            continue
        content = sanitize_fact_content(item.get("content"), max_chars)
        if content is None or content == by_id[fid]["content"]:
            continue
        patch["update"].append({"id": fid, "content": content})
        existing.add(content)

    count = len(facts) - len(deleted)
    for item in raw.get("add") or []:
        if not isinstance(item, dict):
            continue
        content = sanitize_fact_content(item.get("content"), max_chars)
        if content is None or content in existing:
            continue
        if count >= max_count:
            print(f"⚠️ [기억] 상한 {max_count}건 도달 — 추가 무시: {content[:40]}")
            continue
        category = item.get("category")
        if category not in FACT_CATEGORIES:
            category = "other"
        patch["add"].append({"content": content, "category": category})
        existing.add(content)
        count += 1
    return patch


def run_pending_extraction(db, llm_call) -> bool:
    """워터마크 이후의 새 대화 쌍에서 사실 패치를 추출해 반영한다.

    채팅 응답 전송 후 백그라운드(memory_worker)에서 호출된다.

    Args:
        db: DatabaseManager (fetch_memory_state/fetch_logs_for_extraction/fetch_facts/
            apply_fact_patch/advance_fact_watermark 제공)
        llm_call: callable(messages) -> str(JSON) | None — None은 양보(취소)로, 상태를 바꾸지 않고
            실패로도 세지 않는다.
    Returns:
        bool: 패치가 반영되었는지
    """
    cfg = server_config.LLM
    if not cfg.MEMORY_ENABLE:
        return False
    if not _extract_lock.acquire(blocking=False):
        return False  # 이미 다른 추출이 진행 중 — 다음 기회에 처리
    try:
        state = db.fetch_memory_state()
        rows = db.fetch_logs_for_extraction(state["last_fact_log_id"], cfg.MEMORY_EXTRACT_MAX_PAIRS)
        if not rows:
            return False
        watermark = rows[-1]["id"]
        pairs = [r for r in rows if r["user"] != BACKGROUND_EVENT_USER]
        if not pairs:
            # 관찰·알림 발화만 있는 구간 — LLM 없이 워터마크만 전진해 같은 행을 다시 읽지 않는다
            db.advance_fact_watermark(watermark)
            return False

        facts = db.fetch_facts()
        messages = build_extract_messages(facts, pairs)
        batch_key = rows[0]["id"]
        try:
            raw = llm_call(messages)
            if raw is None:
                return False
            parsed = json.loads(raw)
        except Exception as e:
            n = _batch_failures.get(batch_key, 0) + 1
            if n >= cfg.MEMORY_BATCH_MAX_FAILURES:
                print(f"⚠️ [기억] 배치(log {batch_key}~{watermark}) {n}회 연속 실패 — 건너뜀: {e}")
                _batch_failures.pop(batch_key, None)
                db.advance_fact_watermark(watermark)
            else:
                _batch_failures[batch_key] = n
                print(f"⚠️ [기억] 추출 실패 {n}/{cfg.MEMORY_BATCH_MAX_FAILURES} (다음 턴 재시도): {e}")
            return False
        _batch_failures.pop(batch_key, None)

        patch = validate_patch(parsed, facts, cfg.MEMORY_FACTS_MAX_COUNT, cfg.MEMORY_FACT_MAX_CHARS)
        ok = db.apply_fact_patch(patch, [p["id"] for p in pairs], watermark)
        if ok:
            print(f"🧠 [기억 갱신] +{len(patch['add'])} ~{len(patch['update'])} -{len(patch['delete'])} "
                  f"(log id {watermark}까지)")
        return ok
    finally:
        _extract_lock.release()
```

- [ ] **Step 5: 통과 확인 + 전체**

Run: `$PY -m pytest tests/db/test_memory.py tests/runtime -q` → PASS. `$PY -m pytest -q` → PASS.

- [ ] **Step 6: 커밋**

```bash
git add Core/ai/memory.py Core/runtime/server_config.py tests/db/test_memory.py tests/runtime/test_server_config.py
git commit -m "feat(server/memory): 사실 가시성 선택·프롬프트 블록·추출 프롬프트(JSON 스키마)·패치 검증·run_pending_extraction"
```

---

### Task 5: `llm_handler`·`llm_prompts` — `memory_block` 인자, `run_memory_request`, `SLOT_MEMORY`

**Files:**
- Modify: `Core/ai/llm_handler.py:56,580-601,609-626,645-662`
- Modify: `Core/ai/llm_prompts.py:31-66,200-214`
- Modify: `Core/server/handlers/chat.py:98-139,278-298,738-756`
- Test: `tests/ai/test_llm_handler.py:91-130,423,454-457`, `tests/ai/test_llm_handler_cancel.py:125-129`, `tests/ai/test_llm_prompts_jarvis.py:18`

주의: 인자 이름은 `memory_block`이다(스펙 §6의 `memory`는 `Core.ai.memory` 모듈명과 겹쳐 함수 안에서 모듈을 가린다).

- [ ] **Step 1: 테스트 교체**

`tests/ai/test_llm_handler.py`의 `test_build_chat_messages_injects_summary_into_system`·
`test_build_chat_messages_no_summary_block_when_empty`·`test_run_summary_request_uses_no_think_and_low_temperature`
세 함수를 다음으로 교체:

```python
def test_build_chat_messages_injects_memory_block_into_system(monkeypatch):
    """사실 기억 블록은 시스템 메시지 끝에 그대로 붙는다.
    (노출 집합은 트리밍 턴에만 바뀌므로 system에 넣어도 평상시 KV 캐시가 유지된다)"""
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    block = "[기억하고 있는 사실]\n- (관계) 사용자는 고양이를 키운다"
    messages = llm_prompts._build_chat_messages("안녕", [], "", has_image=True, memory_block=block)
    system = messages[0]
    assert system["role"] == "system"
    assert system["content"].rstrip().endswith(block)
    assert "[과거 대화 요약]" not in system["content"]


def test_build_chat_messages_no_memory_block_when_empty(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    messages = llm_prompts._build_chat_messages("안녕", [], "", has_image=True, memory_block="")
    assert "[기억하고 있는 사실]" not in messages[0]["content"]


def test_run_memory_request_forces_json_schema_no_think_low_temperature(monkeypatch):
    """추출 요청은 JSON 스키마 강제 + think 끔 + temperature 0.2 + 응답 상한 + 기억 슬롯으로 나가야 한다."""
    captured = {}

    def fake_call(payload):
        captured.update(payload)
        return {"choices": [{"message": {"content": '{"add":[],"update":[],"delete":[]}'}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    monkeypatch.setattr(server_config.LLM, "MEMORY_EXTRACT_MAX_TOKENS", 1024)
    result = llm_handler.run_memory_request(
        [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}])
    assert result == '{"add":[],"update":[],"delete":[]}'
    assert captured["chat_template_kwargs"] == {"enable_thinking": False}
    assert captured["temperature"] == 0.2
    assert captured["json_schema"] is llm_handler.memory.EXTRACT_JSON_SCHEMA
    assert captured["max_tokens"] <= 1024
    assert captured["id_slot"] == llm_handler.SLOT_MEMORY
```

같은 파일 423행의 `llm_handler.SLOT_SUMMARY` → `llm_handler.SLOT_MEMORY`. 454-457행의
`test_summary_request_pins_summary_slot`을 교체:

```python
def test_memory_request_pins_memory_slot(monkeypatch):
    captured = _capture_payload(monkeypatch, "{}")
    llm_handler.run_memory_request([{"role": "user", "content": "u"}])
    assert captured["req"]["id_slot"] == llm_handler.SLOT_MEMORY
```

`tests/ai/test_llm_handler_cancel.py`의 `test_summary_request_passes_cancel`을 교체:

```python
def test_memory_request_passes_cancel(monkeypatch):
    monkeypatch.setattr(llm_handler, "_call_llama_server_cancellable",
                        lambda p, c: {"choices": [{"message": {"content": " {} "}}]})
    out = llm_handler.run_memory_request([{"role": "user", "content": "x"}], cancel=threading.Event())
    assert out == "{}"
```

`tests/ai/test_llm_prompts_jarvis.py:18`의 `summary=""` → `memory_block=""`.

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/ai -q` → 교체한 테스트 FAIL.

- [ ] **Step 3: 구현**

`Core/ai/llm_handler.py`: 상단 import에 `import Core.ai.memory as memory` 추가(`import Core.runtime.server_config as server_config` 옆). 56행:

```python
SLOT_MEMORY = 1    # 사실 기억 추출(백그라운드, 턴당 1회) — 관찰과 공유
```

`generate_llm_response`의 시그니처·본문에서 `summary: str = ""` → `memory_block: str = ""`,
`summary=summary` → `memory_block=memory_block`. `generate_chat_response_stream`도 동일.
`run_summary_request` 전체를 교체:

```python
def run_memory_request(messages, cancel=None) -> str:
    """사실 기억 추출 전용 호출 — think 끔, temperature 0.2, JSON 스키마 강제(memory.EXTRACT_JSON_SCHEMA),
    응답 상한 MEMORY_EXTRACT_MAX_TOKENS, 기억 슬롯. cancel(워커의 양보 이벤트)이 세트되면 LLMCancelled."""
    return _execute_llm_request(messages, use_think=False, json_schema=memory.EXTRACT_JSON_SCHEMA,
                                temperature=0.2, id_slot=SLOT_MEMORY,
                                max_response_tokens=server_config.LLM.MEMORY_EXTRACT_MAX_TOKENS,
                                cancel=cancel)
```

`Core/ai/llm_prompts.py`: `_build_chat_messages(user_input, history_log, emotion, has_image=False, memory_block="")`,
docstring의 "기억 요약" → "사실 기억 블록". 요약 주입 부분을 교체:

```python
    # 사실 기억 주입(스펙 2026-09-03 §4-3): 노출 집합은 트리밍 턴·편집 시에만 바뀌므로 system에 넣어도
    # 평상시 턴에는 KV 캐시 프리픽스가 유지된다. 블록은 memory.format_memory_block이 조립해 온다.
    if memory_block:
        final_system_content += f"\n\n{memory_block}"
```

`build_web_chat_messages`·`build_jarvis_chat_messages`의 인자·전달도 `memory_block`으로.

`Core/server/handlers/chat.py`: `recent_logs, past_summary` 두 곳 → `recent_logs, memory_block`;
`summary=past_summary` 세 곳(139, 298, 756) → `memory_block=memory_block`; `_handle_chat_streaming`의 인자
`past_summary: str` → `memory_block: str`; 121행 전달도 `memory_block`.

- [ ] **Step 4: 통과 확인 + 전체**

Run: `$PY -m pytest tests/ai tests/server -q` → PASS. `$PY -m pytest -q` → PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/ai Core/server/handlers/chat.py tests/ai
git commit -m "refactor(server/llm): 프롬프트 인자 summary → memory_block, run_memory_request(JSON 스키마·SLOT_MEMORY)"
```

---

### Task 6: `memory_worker` — 요약 워커 대체와 배선

**Files:**
- Create: `Core/server/memory_worker.py`
- Delete: `Core/server/summary_worker.py`, `tests/server/test_summary_worker.py`
- Modify: `Core/server/handlers/chat.py:31,167-169,218,379,1011`, `Core/server/ws_loop.py:28,128`
- Modify: `tests/server/test_ws_loop_cancel.py:116`
- Test: `tests/server/test_memory_worker.py` (생성)

- [ ] **Step 1: 테스트 작성**

`tests/server/test_memory_worker.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_memory_worker.py
# 사실 기억 추출 워커(스펙 2026-09-03 §5) — 2초 유예 뒤 실행, chat 도착 시 양보(유예 중 취소·진행 중 cancel),
# LLMCancelled → None 변환. 본체는 옛 롤링 요약 워커(2026-09-02 S4)와 같다.
# ──────────────────────────────────────────────────────────────────────────────
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.memory_worker as mw


@pytest.fixture
def fast(monkeypatch):
    monkeypatch.setattr(mw, "MEMORY_GRACE_SEC", 0.05)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(mw, "DatabaseManager", lambda: SimpleNamespace(close=lambda: None))
    calls = []
    done = threading.Event()

    def fake_run(db, llm_call):
        calls.append(llm_call)
        done.set()
        return True

    monkeypatch.setattr(mw.memory, "run_pending_extraction", fake_run)
    yield SimpleNamespace(calls=calls, done=done)
    mw.yield_to_chat()      # 잔여 타이머 정리


def test_runs_after_grace_with_worker_llm_call(fast):
    mw.schedule()
    assert fast.done.wait(1.0)
    assert fast.calls[0] is mw._llm_call


def test_llm_call_binds_yield_event_and_maps_cancel_to_none(monkeypatch):
    seen = {}

    def fake_request(messages, cancel=None):
        seen["cancel"] = cancel
        return "{}"

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", fake_request)
    assert mw._llm_call([{"role": "user", "content": "u"}]) == "{}"
    assert seen["cancel"] is mw._yield

    def cancelled(messages, cancel=None):
        raise mw.llm_handler.LLMCancelled()

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", cancelled)
    assert mw._llm_call([]) is None


def test_yield_during_grace_skips_run(fast):
    mw.schedule()
    mw.yield_to_chat()
    assert not fast.done.wait(0.3)
    assert fast.calls == []


def test_yield_while_running_sets_cancel(fast, monkeypatch):
    seen = {}

    def fake_run(db, llm_call):
        mw.yield_to_chat()                                  # 추출 LLM 도중 chat 도착
        seen["set"] = mw._yield.is_set()
        fast.done.set()

    monkeypatch.setattr(mw.memory, "run_pending_extraction", fake_run)
    mw.schedule()
    assert fast.done.wait(1.0)
    assert seen["set"] is True


def test_reschedule_clears_previous_yield(fast):
    mw.yield_to_chat()          # 이전 턴에서 양보한 상태
    mw.schedule()               # 새 턴 종료 — 새 유예 창
    assert fast.done.wait(1.0)


def test_disabled_does_nothing(fast, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    mw.schedule()
    assert not fast.done.wait(0.2)


def test_run_does_not_null_a_newer_timer(fast):
    """발화한 옛 타이머의 _run은 그 사이 schedule()이 건 새 타이머를 지우지 않는다(타이머 동일성 가드)."""
    mw._yield.clear()
    newer = threading.Timer(60, lambda: None)
    mw._timer = newer
    try:
        mw._run()
        assert mw._timer is newer
        assert fast.done.is_set()
    finally:
        mw._timer = None
```

`tests/server/test_ws_loop_cancel.py:116`의 `ws_loop.summary_worker` → `ws_loop.memory_worker`.

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/server/test_memory_worker.py -q` → FAIL (`ModuleNotFoundError`).

- [ ] **Step 3: 구현**

`Core/server/memory_worker.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/memory_worker.py
# 사실 기억 추출 백그라운드 워커(스펙 2026-09-03 §5) — 턴 종료 후 짧은 유예를 두고 시작하고, 어느 연결에서든
# 새 chat이 도착하면 양보한다(유예 중이면 시작 취소, 진행 중이면 LLM 스트림 취소). 추출은 워터마크가 갱신되지
# 않으면 다음 턴 종료에 자연 재시도되므로(memory.run_pending_extraction) 건너뛰어도 잃는 것이 없다.
# 배경: 옛 롤링 요약 워커(2026-09-02 S4)의 유예·양보 구조를 그대로 물려받았다 — 요약 스레드가 model_lock을
# 잡은 채 돌면 다음 턴 첫 소리가 그만큼 늦었다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import threading

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager

logger = logging.getLogger("server.memory")

MEMORY_GRACE_SEC = 2.0      # 턴 종료 → 추출 시작까지 유예. 연속 전송(다음 메시지)이 이 안에 오면 시작하지 않는다.

_yield = threading.Event()  # 세트 = 사용자 chat이 우선 — 진행 중 추출 LLM은 조각 경계에서 중단된다
_lock = threading.Lock()
_timer = None               # threading.Timer (유예 중) — None이면 예약 없음
_running = False            # 추출 LLM 진행 중 — 이때 schedule()은 양보 표시를 지우지 않는다(취소 무효화 방지)


def schedule() -> None:
    """턴 종료 시 호출 — MEMORY_GRACE_SEC 뒤 추출을 시작하는 데몬 타이머를 (재)예약한다."""
    global _timer
    if not server_config.LLM.MEMORY_ENABLE:
        return
    with _lock:
        if _timer is not None:
            _timer.cancel()
        if not _running:
            _yield.clear()                  # 새 유예 창 — 이전 턴의 양보 표시는 소멸(진행 중 추출의 취소는 유지)
        _timer = threading.Timer(MEMORY_GRACE_SEC, _run)
        _timer.daemon = True
        _timer.start()


def yield_to_chat() -> None:
    """리더의 chat 분기에서 호출 — 유예 중이면 시작을 취소하고, 진행 중이면 LLM에 취소를 전한다."""
    global _timer
    with _lock:
        if _timer is not None:
            _timer.cancel()
            _timer = None
        _yield.set()


def _llm_call(messages):
    """추출 LLM 호출 — 양보(LLMCancelled)는 None으로 바꿔 memory가 실패로 세지 않게 한다."""
    try:
        return llm_handler.run_memory_request(messages, cancel=_yield)
    except llm_handler.LLMCancelled:
        return None


def _run() -> None:
    global _timer, _running
    with _lock:
        # Timer는 Thread라 current_thread()가 곧 방금 발화한 타이머다 — 발화 직후 schedule()이
        # 더 새 타이머를 걸었으면 그것을 지우지 않는다(옛 발화가 새 예약을 고아로 만드는 레이스).
        if _timer is threading.current_thread():
            _timer = None
    if _yield.is_set():
        return
    db = None
    try:
        with _lock:
            _running = True
        db = DatabaseManager()
        memory.run_pending_extraction(db, _llm_call)
    except Exception as e:
        logger.warning(f"⚠️ 기억 추출 워커 실패(다음 턴에 재시도): {e}")
    finally:
        with _lock:
            _running = False
        if db is not None:
            db.close()
```

`Core/server/handlers/chat.py`: 31행 `import Core.server.memory_worker as memory_worker`; 167-169행:

```python
def _start_memory_worker():
    """턴 종료 — 사실 기억 추출을 예약한다(2초 유예·chat 도착 시 양보, memory_worker 참조)."""
    memory_worker.schedule()
```

218·379·1011행의 `_start_summary_worker()` → `_start_memory_worker()`. 3행 헤더 주석 "로그 기록·롤링 요약" →
"로그 기록·사실 기억 추출".

`Core/server/ws_loop.py`: 28행 `import Core.server.memory_worker as memory_worker`; 128행
`memory_worker.yield_to_chat()`; 117행 주석 "롤링 요약(양보)" → "사실 기억 추출(양보)".

삭제:

```bash
git rm Core/server/summary_worker.py tests/server/test_summary_worker.py
grep -rn "summary_worker" Core tests Ui   # 출력 없어야 한다
```

- [ ] **Step 4: 통과 확인 + 전체**

Run: `$PY -m pytest tests/server -q` → PASS. `$PY -m pytest -q` → PASS.

- [ ] **Step 5: 커밋**

```bash
git add -A Core/server tests/server
git commit -m "feat(server): 사실 기억 추출 워커(memory_worker)로 롤링 요약 워커 대체 — 유예·양보 구조 유지"
```

---

### Task 7: `fetch_chat_context` 전환 + 롤링 요약 코드·컬럼 제거(불릿 이관)

**Files:**
- Modify: `Core/ai/memory.py` (요약 심볼 삭제, `fetch_chat_context`)
- Modify: `Core/db/sql.py` (`_MEMORY_STATE_DEFAULT`, `fetch_memory_state`, `update_memory_summary`·`fetch_logs_between` 삭제, `delete_all_logs`)
- Modify: `Core/db/sql_schema.py` (REMOVED_COLUMNS memoryState, 시드, 불릿 이관)
- Modify: `Core/runtime/server_config.py:100` (`SUMMARY_MAX_TOKENS` 삭제)
- Modify: `Core/manager/db_service.py:71`
- Test: `tests/db/test_memory.py`, `tests/db/test_sql_filter.py`, `tests/db/test_sql_register.py`, `tests/runtime/test_server_config.py:318-322`

- [ ] **Step 1: 테스트 정리·작성**

`tests/db/test_memory.py`:
- 삭제: `test_build_summary_messages_*` 2개, `test_validate_summary_*` 7개, `test_build_summary_messages_strips_tool_summary`,
  `test_run_pending_summary_*` 8개, 그리고 `_seed`의 `summary`/`last_summary` 인자와 `update_memory_summary` 호출.
- `_seed`를 교체:

```python
def _seed(db, n_logs=0, window_start=0, text="aaaa"):
    """로그 n쌍(id 1..n) + memoryState를 원하는 상태로 만든다."""
    for _ in range(n_logs):
        db.insert_log(text, text, "neutral")
    if window_start:
        db.update_memory_window_start(window_start)
    return db
```

- `test_fetch_chat_context_under_budget_keeps_boundary`·`test_fetch_chat_context_over_budget_advances_boundary`·
  `test_fetch_chat_context_summary_disabled_returns_empty_summary`·`test_fetch_chat_context_filters_marker_but_db_keeps_it`
  를 다음으로 교체(마지막 것은 `_, _` 반환만 맞추면 되므로 기존 본문 유지, `MEMORY_ENABLE` 세팅 유지):

```python
def test_fetch_chat_context_under_budget_keeps_boundary(db, monkeypatch):
    """예산 이내면 경계 갱신이 없어야 한다 (매 턴 캐시 유지의 핵심)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=3)  # 24토큰 < 예산 100
    db.insert_fact("사용자는 고양이를 키운다", "relationship")
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert db.fetch_memory_state()["window_start_log_id"] == 0
    assert len(messages) == 6  # 3쌍 × user/assistant
    assert messages[0] == {"role": "user", "content": "aaaa"}
    assert block == memory.MEMORY_BLOCK_HEADER + "\n- (관계) 사용자는 고양이를 키운다"


def test_fetch_chat_context_over_budget_advances_boundary_and_reveals_trimmed_facts(db, monkeypatch):
    """트리밍으로 경계가 8로 전진하면, 출처가 ≤8인 사실은 **같은 턴에** 노출된다(새 경계 기준)."""
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    _seed(db, n_logs=10)  # 80토큰 > 예산 40 → target 20 → 2쌍 유지
    db.apply_fact_patch({"add": [{"content": "밀려난 사실", "category": "event"},
                                 {"content": "아직 창 안", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[8], watermark=8)
    fid_inside = db.fetch_facts()[1]["id"]
    db.apply_fact_patch({"add": [], "update": [{"id": fid_inside, "content": "아직 창 안"}], "delete": []},
                        source_log_ids=[9], watermark=9)
    messages, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=80)
    assert db.fetch_memory_state()["window_start_log_id"] == 8
    assert len(messages) == 4
    assert "밀려난 사실" in block and "아직 창 안" not in block


def test_fetch_chat_context_disabled_returns_empty_block(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _seed(db, n_logs=2)
    db.insert_fact("직접 작성", "other")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == ""


def test_summary_symbols_are_gone():
    for name in ("SUMMARY_SYSTEM_PROMPT", "SUMMARY_MAX_PAIRS", "build_summary_messages",
                 "validate_summary", "run_pending_summary", "_summary_lock"):
        assert not hasattr(memory, name), f"{name} 잔존"
```

`tests/db/test_sql_filter.py`:
- `test_memory_state_roundtrip` 교체:

```python
def test_memory_state_roundtrip(db):
    assert db.fetch_memory_state() == {"window_start_log_id": 0, "last_fact_log_id": 0}
    db.update_memory_window_start(7)
    db.advance_fact_watermark(5)
    assert db.fetch_memory_state() == {"window_start_log_id": 7, "last_fact_log_id": 5}
    for name in ("update_memory_summary", "fetch_logs_between"):
        assert not hasattr(db, name), f"{name} 잔존"
```
- `test_memory_updates_write_local_updated_at`(296행 부근)의 `db.update_memory_summary("- 기억", 1)` →
  `db.advance_fact_watermark(1)`, 304행 `assert db.fetch_memory_state()["summary"] == "- 기억"` →
  `assert db.fetch_memory_state()["last_fact_log_id"] == 1  # memoryState 무손상`.
- `test_delete_all_logs_resets_memory_state`(356-362행): `db.update_memory_summary("- 기억", 2)` →
  `db.advance_fact_watermark(2)`; 기대 dict → `{"window_start_log_id": 0, "last_fact_log_id": 0}`.

`tests/db/test_sql_register.py`:
- 109-118행 `test_ensure_schema_seed_does_not_duplicate_or_overwrite`의 `summary='- 기억'` →
  `window_start_log_id=3`, 마지막 단언 → `assert conn.execute("SELECT window_start_log_id FROM memoryState WHERE id=1").fetchone()[0] == 3`.
- 추가:

```python
def test_legacy_summary_bullets_are_moved_to_facts_before_column_drop(tmp_path):
    """구버전 memoryState.summary의 불릿은 사실(출처 없음·extracted)로 옮긴 뒤 컬럼을 떨어뜨린다."""
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    conn.execute("ALTER TABLE memoryState ADD COLUMN last_summary_log_id INTEGER DEFAULT 0")
    conn.execute("UPDATE memoryState SET summary = '- 사용자는 서울에 산다\n잡담 줄\n- 생일은 6월\n-  ' WHERE id = 1")
    report = ensure_schema(conn)
    rows = conn.execute("SELECT content, category, origin FROM memoryFacts ORDER BY id").fetchall()
    assert rows == [("사용자는 서울에 산다", "other", "extracted"), ("생일은 6월", "other", "extracted")]
    assert conn.execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 0
    cols = _cols(conn, "memoryState")
    assert "summary" not in cols and "last_summary_log_id" not in cols
    assert "롤링 요약 2건 → 기억 항목" in report["migrated"]
    assert ensure_schema(conn)["migrated"] == []       # 1회만


def test_empty_legacy_summary_migrates_nothing(tmp_path):
    conn = sqlite3.connect(tmp_path / "t.db")
    ensure_schema(conn)
    conn.execute("ALTER TABLE memoryState ADD COLUMN summary TEXT")
    report = ensure_schema(conn)
    assert conn.execute("SELECT COUNT(*) FROM memoryFacts").fetchone()[0] == 0
    assert report["migrated"] == []
```

`tests/runtime/test_server_config.py::test_memory_constants_exist`의 `SUMMARY_MAX_TOKENS == 600` 단언을
`assert not hasattr(server_config.LLM, "SUMMARY_MAX_TOKENS")`로 바꾸고 docstring을 "히스토리 예산 비율과 사실 기억
상수는 코드 상수로 존재해야 한다 (UI 미노출)"로.

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/db tests/runtime -q` → 교체·추가 테스트 FAIL.

- [ ] **Step 3: 구현**

`Core/ai/memory.py`:
- 삭제: `SUMMARY_MAX_PAIRS`, `_summary_lock`, `SUMMARY_SYSTEM_PROMPT`, `build_summary_messages`, `validate_summary`,
  `run_pending_summary`. (`_DIALOG_REMNANT_PATTERN`은 `sanitize_fact_content`가 쓰므로 유지.)
- 헤더 주석 3행 "토큰 예산 기반 대화 윈도우 관리 + 롤링 요약(장기기억)" → "토큰 예산 기반 대화 윈도우 관리 + 항목별 사실 기억(스펙 2026-09-03)".
- `fetch_chat_context` 교체:

```python
def fetch_chat_context(db, tokenizer, context_tokens):
    """채팅에 넣을 (히스토리 메시지, 기억 블록)을 반환한다.

    예산 초과 시 청크 트리밍하고 새 경계를 DB에 저장한다. 기억 블록은 **그 턴의 새 경계** 기준으로
    노출 사실을 골라 조립한다(select_visible_facts). 장기기억이 꺼져 있으면 빈 문자열이다.

    Args:
        db: DatabaseManager (fetch_memory_state/fetch_logs_after/update_memory_window_start/fetch_facts 제공)
        tokenizer: transformers 토크나이저 또는 None
        context_tokens: 모델 컨텍스트 길이
    """
    state = db.fetch_memory_state()
    pairs = db.fetch_logs_after(state["window_start_log_id"])
    budget = int(context_tokens * server_config.LLM.HISTORY_BUDGET_RATIO)

    kept, new_start = trim_window(pairs, budget, tokenizer)
    window_start = state["window_start_log_id"]
    if new_start is not None:
        db.update_memory_window_start(new_start)
        window_start = new_start
        print(f"✂️ [기억 트리밍] 윈도우 경계 → log id {new_start} (남은 {len(kept)}쌍)")

    memory_block = ""
    if server_config.LLM.MEMORY_ENABLE:
        visible = select_visible_facts(db.fetch_facts(), window_start)
        memory_block = format_memory_block(visible, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS)
    return pairs_to_messages(kept), memory_block
```

`Core/db/sql.py`:
- `_MEMORY_STATE_DEFAULT = {"window_start_log_id": 0, "last_fact_log_id": 0}`; `fetch_memory_state`의 SELECT →
  `"SELECT window_start_log_id, last_fact_log_id FROM memoryState WHERE id = 1"`.
- `update_memory_summary`·`fetch_logs_between` 메서드 삭제.
- `delete_all_logs`의 UPDATE → `"UPDATE memoryState SET window_start_log_id = 0, last_fact_log_id = 0, updated_at = ? WHERE id = 1"`,
  docstring "memoryState 리셋(0,'',0)" → "memoryState 리셋(경계·워터마크 0)".

`Core/db/sql_schema.py`:
- `memoryState` 컬럼에서 `summary`·`last_summary_log_id` 제거; `REMOVED_COLUMNS["memoryState"] = ("summary", "last_summary_log_id")`
  (주석: `# 기억 개편(2026-09-03): 롤링 요약 소멸 — 불릿은 memoryFacts로 이관 후 DROP`).
- 시드: `"INSERT OR IGNORE INTO memoryState (id, window_start_log_id, last_fact_log_id) VALUES (1, 0, 0)"`.
- 상단 `from datetime import datetime` 추가. `ensure_schema`에 이관(테이블 루프 안에서 읽고, 루프 뒤에 넣는다 —
  memoryFacts가 memoryState보다 뒤에 만들어지므로):

```python
    legacy_summary = ""          # 구버전 memoryState.summary — DROP 전에 읽어 두고 루프 뒤에 이관
    for table, spec in EXPECTED_SCHEMA.items():
        ...
        else:
            existing = ...
            ...
            # 기억 개편(2026-09-03): 롤링 요약 텍스트는 컬럼을 떨어뜨리기 전에 읽어 둔다(이관은 루프 뒤).
            if table == "memoryState" and "summary" in existing:
                row = conn.execute("SELECT summary FROM memoryState WHERE id = 1").fetchone()
                legacy_summary = (row[0] if row and row[0] else "") or ""

            stale = ...
```

루프 뒤, `_INDEX_SQL` 실행 다음에:

```python
    moved = _migrate_summary_bullets(conn, legacy_summary)
    if moved:
        report["migrated"].append(f"롤링 요약 {moved}건 → 기억 항목")
```

모듈 함수 추가(`apply_value_migrations` 위):

```python
def _migrate_summary_bullets(conn, summary: str) -> int:
    """구버전 롤링 요약의 '- ' 불릿을 memoryFacts(other·extracted·출처 없음)로 옮긴다. 옮긴 건수 반환."""
    now = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    moved = 0
    for line in (summary or "").splitlines():
        body = line.strip()
        if not body.startswith("- "):
            continue
        content = body[2:].strip()
        if not content:
            continue
        conn.execute("INSERT INTO memoryFacts (content, category, origin, created_at, updated_at) "
                     "VALUES (?, 'other', 'extracted', ?, ?)", (content, now, now))
        moved += 1
    return moved
```

`Core/runtime/server_config.py:100`의 `SUMMARY_MAX_TOKENS` 줄 삭제.
`Core/manager/db_service.py:71` 안내문은 유지(memoryState는 여전히 로그 초기화가 리셋한다).
`Ui/web/js/tabs/sql/browser.js:56` 안내 "로그 초기화는 기억(요약)까지 리셋" → "로그 초기화는 로그에서 추출된 기억까지 지웁니다(직접 작성한 기억은 유지)".

- [ ] **Step 4: 잔존 참조 확인 + 전체 테스트**

```bash
grep -rn "update_memory_summary\|fetch_logs_between\|SUMMARY_MAX_TOKENS\|run_pending_summary\|validate_summary\|last_summary_log_id" Core Ui tests --include=*.py --include=*.js
```
Expected: `sql_schema.py`의 REMOVED_COLUMNS·테스트의 구버전 흉내 줄만. (`tests/manual_summary_check.py`는 Task 11에서 교체.)

Run: `$PY -m pytest -q` → PASS.

- [ ] **Step 5: 커밋**

```bash
git add -A Core Ui tests
git commit -m "feat(server/memory): 채팅 컨텍스트에 사실 블록 주입, 롤링 요약 코드·컬럼 제거(불릿은 기억 항목으로 이관)"
```

---

### Task 8: 로그 삭제 cascade — 행 삭제·전체 삭제와 사실의 연결

**Files:**
- Modify: `Core/db/sql.py` (`delete_log`, `delete_all_logs`)
- Test: `tests/db/test_sql_memory.py`

- [ ] **Step 1: 실패 테스트 작성**

`tests/db/test_sql_memory.py` 끝에 추가:

```python
# ── 로그 삭제 cascade (스펙 §8) ──────────────────────────────────────────────

def _seed_cascade(db):
    """logs 1..3, extracted 사실 A(출처 1,2)·B(출처 3), user 사실 C(출처 2)."""
    for i in range(1, 4):
        db.insert_log(f"u{i}", f"a{i}", "neutral")
    db.apply_fact_patch({"add": [{"content": "A", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1, 2], watermark=2)
    db.apply_fact_patch({"add": [{"content": "B", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[3], watermark=3)
    c = db.insert_fact("C", "other")
    raw = _raw(db)
    raw.execute("INSERT INTO memoryFactSources (fact_id, log_id) VALUES (?, 2)", (c,))
    raw.commit(); raw.close()


def test_delete_log_removes_extracted_facts_sourced_from_it_but_keeps_user_facts(db):
    _seed_cascade(db)
    assert db.delete_log(2) is True
    contents = {f["content"]: f for f in db.fetch_facts()}
    assert set(contents) == {"B", "C"}                       # A(출처 1,2) 삭제 — 합쳐진 사실도 지운다
    assert contents["C"]["sources"] == []                     # user 사실은 출처 항목만 빠진다
    assert contents["B"]["sources"] == [3]
    assert _raw(db).execute("SELECT COUNT(*) FROM memoryFactSources").fetchone()[0] == 1
    assert [r["id"] for r in db.query_logs()] == [3, 1]


def test_delete_log_missing_id_is_false_and_touches_nothing(db):
    _seed_cascade(db)
    assert db.delete_log(999) is False
    assert len(db.fetch_facts()) == 3


def test_delete_all_logs_clears_extracted_facts_and_keeps_user_facts(db):
    _seed_cascade(db)
    db.update_memory_window_start(2)
    assert db.delete_all_logs() is True
    assert db.query_logs() == []
    facts = db.fetch_facts()
    assert [(f["content"], f["origin"], f["sources"]) for f in facts] == [("C", "user", [])]
    assert db.fetch_memory_state() == {"window_start_log_id": 0, "last_fact_log_id": 0}
```

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/db/test_sql_memory.py -q -k cascade or delete_log or delete_all` → FAIL.

- [ ] **Step 3: 구현**

`Core/db/sql.py`의 `delete_log`·`delete_all_logs` 교체:

```python
    def delete_log(self, log_id) -> bool:
        """로그 1행 삭제 + 그 로그를 출처로 가진 extracted 사실 삭제(스펙 2026-09-03 §8) — 한 트랜잭션.

        여러 로그가 합쳐진 사실도 지운다(사용자가 잊게 하려고 지운 것이니 더 지우는 쪽이 안전).
        user(직접 작성·편집) 사실은 출처 항목만 빠지고 남는다. 없는 id면 False(아무것도 바꾸지 않는다).
        """
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM logs WHERE id = ?", (int(log_id),))
            deleted = cur.rowcount > 0
            if deleted:
                cur.execute(
                    "DELETE FROM memoryFacts WHERE origin = 'extracted' AND id IN "
                    "(SELECT fact_id FROM memoryFactSources WHERE log_id = ?)", (int(log_id),))
                cur.execute("DELETE FROM memoryFactSources WHERE log_id = ?", (int(log_id),))
                self._purge_orphan_sources(cur)
            self.connection.commit()
            cur.close()
            return deleted
        except sqlite3.Error as e:
            print(f"❌ 로그 삭제 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()
```

```python
    def delete_all_logs(self) -> bool:
        """로그 전체 삭제 + 로그에서 추출된 사실 전부 삭제 + memoryState 리셋(경계·워터마크 0) — 한 트랜잭션.
        직접 작성·편집한(user) 사실은 남는다(스펙 2026-09-03 §8) — 그것은 기억 탭 [기억 전체 초기화]로만 지운다."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM logs")
            cur.execute("DELETE FROM memoryFacts WHERE origin = 'extracted'")
            cur.execute("DELETE FROM memoryFactSources")
            cur.execute(
                "UPDATE memoryState SET window_start_log_id = 0, last_fact_log_id = 0, updated_at = ? "
                "WHERE id = 1",
                (_now_str(),),
            )
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 로그 전체 삭제 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()
```

(`_purge_orphan_sources`는 Task 3의 믹스인 staticmethod — DatabaseManager가 상속하므로 그대로 쓴다.)

- [ ] **Step 4: 통과 확인 + 전체**

Run: `$PY -m pytest tests/db tests/server tests/manager -q` → PASS. `$PY -m pytest -q` → PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/db/sql.py tests/db/test_sql_memory.py
git commit -m "feat(db): 로그 행 삭제·전체 삭제가 로그에서 추출된 사실을 함께 지운다(직접 작성 사실은 유지)"
```

---

### Task 9: 관리 서버 — `memory_service`·`/api/memory/*` 라우트·`api.js` DELETE

**Files:**
- Create: `Core/manager/memory_service.py`, `Core/manager/routes/memory.py`
- Modify: `Core/manager/routes/__init__.py`, `Core/manager/db_service.py:69-72`, `Ui/web/js/api.js`
- Test: `tests/manager/test_memory_service.py` (생성), `tests/manager/test_manager_app.py` (라우트 배선), `tests/manager/test_db_service.py:432-441`

- [ ] **Step 1: 실패 테스트 작성**

`tests/manager/test_memory_service.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/memory_service.py 단위 테스트 — HTTP 계층 없이 함수만 직접 부른다(실 tmp SQLite).
# (라우트 배선은 tests/manager/test_manager_app.py가 덮는다)
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.db.sql import DatabaseManager
from Core.manager import memory_service


@pytest.fixture
def db(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACT_MAX_CHARS", 120)
    return DatabaseManager()


def test_list_facts_reports_state_and_visibility(db):
    db.insert_log("u", "a", "neutral")
    db.insert_log("u", "a", "neutral")
    db.apply_fact_patch({"add": [{"content": "창 안", "category": "event"}], "update": [], "delete": []},
                        source_log_ids=[2], watermark=2)
    db.update_memory_window_start(1)
    fid = db.insert_fact("직접", "profile")
    out = memory_service.list_facts()
    assert out["ok"] is True and out["enabled"] is True
    assert (out["count"], out["max"], out["window_start_log_id"], out["last_fact_log_id"]) == (2, 80, 1, 2)
    by_content = {f["content"]: f for f in out["facts"]}
    assert by_content["창 안"]["visible"] is False and by_content["창 안"]["sources"] == [2]
    assert by_content["직접"]["visible"] is True and by_content["직접"]["id"] == fid


def test_add_fact_sanitizes_and_rejects_bad_input(db):
    out = memory_service.add_fact("  사용자는\n 커피를  좋아한다 ", "preference")
    assert out["ok"] is True and isinstance(out["id"], int)
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"], f["origin"]) == ("사용자는 커피를 좋아한다", "preference", "user")
    assert memory_service.add_fact("   ", "other")["ok"] is False
    assert memory_service.add_fact("분류 폴백", "이상한값")["ok"] is True
    assert db.fetch_facts()[1]["category"] == "other"


def test_add_fact_rejects_when_cap_reached(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 1)
    assert memory_service.add_fact("하나", "other")["ok"] is True
    out = memory_service.add_fact("둘", "other")
    assert out["ok"] is False and "상한" in out["error"]


def test_update_and_delete_fact(db):
    fid = memory_service.add_fact("원래", "other")["id"]
    assert memory_service.update_fact(fid, content="고침", category="event")["ok"] is True
    f = db.fetch_facts()[0]
    assert (f["content"], f["category"]) == ("고침", "event")
    assert memory_service.update_fact(fid, content="   ")["ok"] is False
    assert memory_service.update_fact(999, content="x")["ok"] is False
    assert memory_service.delete_fact(fid)["ok"] is True
    assert memory_service.delete_fact(fid)["ok"] is False


def test_clear_facts_removes_everything_including_user(db):
    memory_service.add_fact("직접", "other")
    db.apply_fact_patch({"add": [{"content": "추출", "category": "other"}], "update": [], "delete": []},
                        source_log_ids=[1], watermark=1)
    out = memory_service.clear_facts()
    assert out == {"ok": True, "deleted": 2, "error": None}
    assert db.fetch_facts() == []


def test_failures_are_reported_not_raised(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert memory_service.list_facts()["ok"] is False
    assert memory_service.add_fact("x", "other")["ok"] is False
    assert memory_service.clear_facts()["ok"] is False
```

`tests/manager/test_manager_app.py` 끝에 추가(라우트 배선만 — 서비스는 대역):

```python
# ── 기억 탭 API 배선 (memory_service는 대역) ─────────────────────────────────
def test_memory_routes_are_wired_to_memory_service(tmp_path, monkeypatch):
    from Core.manager import memory_service
    calls = []
    monkeypatch.setattr(memory_service, "list_facts", lambda: calls.append("list") or {"ok": True, "facts": []})
    monkeypatch.setattr(memory_service, "add_fact",
                        lambda content, category: calls.append(("add", content, category)) or {"ok": True, "id": 1})
    monkeypatch.setattr(memory_service, "update_fact",
                        lambda fid, content=None, category=None: calls.append(("update", fid, content, category)) or {"ok": True})
    monkeypatch.setattr(memory_service, "delete_fact", lambda fid: calls.append(("delete", fid)) or {"ok": True})
    monkeypatch.setattr(memory_service, "clear_facts", lambda: calls.append("clear") or {"ok": True, "deleted": 0})
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get("/api/memory/facts").json() == {"ok": True, "facts": []}
        assert c.post("/api/memory/facts", json={"content": "사실", "category": "plan"}).json()["id"] == 1
        assert c.put("/api/memory/facts/7", json={"content": "고침"}).json()["ok"] is True
        assert c.delete("/api/memory/facts/7").json()["ok"] is True
        assert c.post("/api/memory/clear").json()["ok"] is True
    assert calls == ["list", ("add", "사실", "plan"), ("update", 7, "고침", None), ("delete", 7), "clear"]
```

`tests/manager/test_db_service.py::test_browse_delete_row_whitelists_logs_only`에 두 줄 추가(기존 memoryState 단언 뒤):

```python
    out = db_service.browse_delete_row("memoryFacts", 1)
    assert out["ok"] is False and "[기억] 탭" in out["error"]
```

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/manager -q` → 새 테스트 FAIL (`ImportError`/404).

- [ ] **Step 3: 구현**

`Core/manager/memory_service.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/memory_service.py
# 관리 앱의 사실 기억(memoryFacts) 동기 작업 — 목록(노출 여부 포함)·추가·수정·삭제·전체 초기화.
# 스펙 2026-09-03 §9. 전부 워커 스레드(asyncio.to_thread)에서 불린다. 라우트(routes/memory.py)는 배선만.
# DatabaseManager는 함수 안에서 임포트한다 — DB 없는 환경에서도 앱이 뜨게(db_service와 같은 관례).
# 메인 서버는 매 턴 DB를 다시 읽으므로 여기서의 편집은 재시작 없이 다음 턴부터 반영된다.
# 실패는 500이 아니라 {ok:false, error}.
# ──────────────────────────────────────────────────────────────────────────────
import logging

import Core.ai.memory as memory
import Core.runtime.server_config as server_config

logger = logging.getLogger("system.manager.memory")


def _fail(error: str, **extra) -> dict:
    return {"ok": False, "error": error, **extra}


def list_facts() -> dict:
    from Core.db.sql import DatabaseManager
    cfg = server_config.LLM
    try:
        db = DatabaseManager()
        state = db.fetch_memory_state()
        facts = db.fetch_facts()
        visible = {f["id"] for f in memory.select_visible_facts(facts, state["window_start_log_id"])}
        for f in facts:
            f["visible"] = f["id"] in visible
        return {"ok": True, "error": None, "enabled": bool(cfg.MEMORY_ENABLE),
                "count": len(facts), "max": cfg.MEMORY_FACTS_MAX_COUNT,
                "window_start_log_id": state["window_start_log_id"],
                "last_fact_log_id": state["last_fact_log_id"], "facts": facts}
    except Exception as e:
        logger.exception("기억 목록 조회 중 오류")
        return _fail(str(e), enabled=bool(cfg.MEMORY_ENABLE), count=0,
                     max=cfg.MEMORY_FACTS_MAX_COUNT, facts=[])


def _clean(content, category):
    """추출기와 같은 정제 규칙(memory.sanitize_fact_content·분류 폴백). content가 None이면 (None, category)."""
    cleaned = None
    if content is not None:
        cleaned = memory.sanitize_fact_content(content, server_config.LLM.MEMORY_FACT_MAX_CHARS)
    if category is not None and category not in memory.FACT_CATEGORIES:
        category = "other"
    return cleaned, category


def add_fact(content: str, category: str) -> dict:
    from Core.db.sql import DatabaseManager
    try:
        cleaned, category = _clean(content, category or "other")
        if cleaned is None:
            return _fail("내용이 비어 있거나 기억으로 쓸 수 없는 형식입니다")
        db = DatabaseManager()
        if len(db.fetch_facts()) >= server_config.LLM.MEMORY_FACTS_MAX_COUNT:
            return _fail(f"기억 상한({server_config.LLM.MEMORY_FACTS_MAX_COUNT}건)에 도달했습니다 — 먼저 정리하세요")
        fact_id = db.insert_fact(cleaned, category)
        if fact_id is None:
            return _fail("기억 추가 실패")
        logger.info(f"기억 추가: #{fact_id} ({category}) {cleaned[:40]}")
        return {"ok": True, "error": None, "id": fact_id}
    except Exception as e:
        logger.exception("기억 추가 중 오류")
        return _fail(str(e))


def update_fact(fact_id: int, content=None, category=None) -> dict:
    from Core.db.sql import DatabaseManager
    try:
        cleaned, category = _clean(content, category)
        if content is not None and cleaned is None:
            return _fail("내용이 비어 있거나 기억으로 쓸 수 없는 형식입니다")
        if cleaned is None and category is None:
            return _fail("바꿀 내용이 없습니다")
        ok = DatabaseManager().update_fact(int(fact_id), content=cleaned, category=category)
        if not ok:
            return _fail(f"해당 기억이 없습니다 (id={fact_id})")
        logger.info(f"기억 수정: #{fact_id}")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("기억 수정 중 오류")
        return _fail(str(e))


def delete_fact(fact_id: int) -> dict:
    from Core.db.sql import DatabaseManager
    try:
        if not DatabaseManager().delete_fact(int(fact_id)):
            return _fail(f"해당 기억이 없습니다 (id={fact_id})")
        logger.info(f"기억 삭제: #{fact_id}")
        return {"ok": True, "error": None}
    except Exception as e:
        logger.exception("기억 삭제 중 오류")
        return _fail(str(e))


def clear_facts() -> dict:
    """전부 삭제 — 직접 작성 포함(로그 초기화와 달리 이 버튼만 user 사실을 지운다)."""
    from Core.db.sql import DatabaseManager
    try:
        n = DatabaseManager().clear_facts(extracted_only=False)
        if n < 0:
            return _fail("기억 초기화 실패", deleted=0)
        logger.info(f"기억 전체 초기화: {n}건")
        return {"ok": True, "error": None, "deleted": n}
    except Exception as e:
        logger.exception("기억 초기화 중 오류")
        return _fail(str(e), deleted=0)
```

`Core/manager/routes/memory.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/memory.py
# 사실 기억 API(기억 탭) — 목록·추가·수정·삭제·전체 초기화. 규칙은 memory_service, 라우트는 배선만.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter

from Core.manager import memory_service
from Core.manager.context import ManagerContext


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/memory/facts")
    async def memory_list():
        return await asyncio.to_thread(memory_service.list_facts)

    @router.post("/api/memory/facts")
    async def memory_add(body: dict):
        return await asyncio.to_thread(
            memory_service.add_fact, str(body.get("content") or ""), str(body.get("category") or "other"))

    @router.put("/api/memory/facts/{fact_id}")
    async def memory_update(fact_id: int, body: dict):
        return await asyncio.to_thread(
            memory_service.update_fact, fact_id, body.get("content"), body.get("category"))

    @router.delete("/api/memory/facts/{fact_id}")
    async def memory_delete(fact_id: int):
        return await asyncio.to_thread(memory_service.delete_fact, fact_id)

    @router.post("/api/memory/clear")
    async def memory_clear():
        return await asyncio.to_thread(memory_service.clear_facts)

    return router
```

`Core/manager/routes/__init__.py`:

```python
from Core.manager.routes import character, config, db, downloads, memory, system, update

ALL_BUILDERS = (system.build_router, config.build_router, db.build_router,
                downloads.build_router, update.build_router, character.build_router,
                memory.build_router)
```
(헤더 주석의 모듈 목록에 `memory` 추가.)

`Core/manager/db_service.py`의 `_BROWSE_DELETE_GUIDE`:

```python
_BROWSE_DELETE_GUIDE = {
    "serverSettings": "[서버 설정 초기화]를 사용하세요",
    "memoryState": "[대화 로그 초기화]를 사용하세요",
    "memoryFacts": "[기억] 탭을 사용하세요",
    "memoryFactSources": "[기억] 탭을 사용하세요",
}
```

`Ui/web/js/api.js`의 `api` 객체에 `del: (p) => req("DELETE", p),` 추가.

- [ ] **Step 4: 통과 확인 + 전체**

Run: `$PY -m pytest tests/manager -q` → PASS. `$PY -m pytest -q` → PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/manager Ui/web/js/api.js tests/manager
git commit -m "feat(manager): 사실 기억 API(/api/memory/*) — 목록·추가·수정·삭제·초기화, DB 브라우저 안내"
```

---

### Task 10: 웹 UI 기억 탭

**Files:**
- Create: `Ui/web/js/tabs/memory.js`
- Modify: `Ui/web/index.html:24-26,38-40`, `Ui/web/js/main.js:1-12`, `Ui/web/js/tabs/ttsfilter.js:2,47-50,186,203`
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 정적 계약 테스트 작성**

`tests/test_web_ui_static.py`에 추가하고, `test_js_modules_have_balanced_brackets`의 튜플에 `"tabs/memory.js"`를 넣는다:

```python
def test_memory_tab_contract():
    """기억 탭(스펙 2026-09-03 §10) — nav 등록, 설정 키, API 5종, 편집 위젯 id."""
    src = _read("tabs/memory.js")
    for needle in ("export function init", "export function applyConfig", "export function collectConfig",
                   "MEMORY_ENABLE: getRadio(\"mem-enable\")", 'setRadio("mem-enable"',
                   '"/api/memory/facts"', "`/api/memory/facts/${", '"/api/memory/clear"', "api.del(",
                   "mem-add-content", "mem-add-category", "mem-clear", "mem-refresh", "mem-grid",
                   "직접 작성", "노출 중", "윈도우 안(숨김)", "textContent"):
        assert needle in src, f"{needle} 누락"
    assert "innerHTML = f.content" not in src            # 서버 문자열은 textContent로만
    main = _read("main.js")
    assert "tabs/memory.js" in main and "memory" in main
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    for needle in ('data-tab="memory"', 'id="tab-memory"'):
        assert needle in html, f"{needle} 누락"
    assert html.index('data-tab="memory"') > html.index('data-tab="character"')
    assert html.index('data-tab="memory"') < html.index('data-tab="sql"')
    api = _read("api.js")
    assert 'del: (p) => req("DELETE", p)' in api


def test_ttsfilter_no_longer_owns_the_memory_toggle():
    src = _read("tabs/ttsfilter.js")
    for needle in ("MEMORY_ENABLE", "MEMORY_SUMMARY_ENABLE", "tf-memory"):
        assert needle not in src, f"{needle} 잔존 — 기억 탭으로 이동했다"
```

- [ ] **Step 2: 실패 확인**

Run: `$PY -m pytest tests/test_web_ui_static.py -q` → 두 테스트 FAIL.

- [ ] **Step 3: 구현**

`Ui/web/index.html`: 24행 `캐릭터` 버튼 뒤에 `<button class="nav-btn" data-tab="memory">기억</button>`, 38행
`tab-character` 섹션 뒤에 `<section id="tab-memory" class="tab"></section>`.

`Ui/web/js/main.js`: `import * as memory from "./tabs/memory.js";`를 character 다음 줄에, `tabs` 객체에 `memory` 추가:
`const tabs = { monitoring, llm, ttsfilter, asr, library, character, memory, sql, update };`

`Ui/web/js/tabs/ttsfilter.js`: 2행 헤더 "TTS 모드·언어·장기기억·웹 검색 사용" → "TTS 모드·언어·웹 검색 사용(장기기억 토글은
기억 탭으로 이동 2026-09-03)"; 47-50행의 `<fieldset><legend>장기기억(요약)</legend> … </fieldset>` 블록 삭제; 186행
`if (has("MEMORY_ENABLE")) setRadio("tf-memory", ...)` 삭제; 203행 `MEMORY_ENABLE: getRadio("tf-memory"),` 삭제.

`Ui/web/js/tabs/memory.js` 생성:

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/memory.js
// 기억 탭 — 항목별 사실 기억(스펙 2026-09-03 §10).
//   · 카드 1: 장기기억 사용 토글(설정 적용 시 MEMORY_ENABLE로 저장 — TTS/필터 탭에서 이사) + 현황 + 로그 영역
//   · 카드 2: 목록 표(분류·내용·상태·출처·갱신) — 행별 [수정](인라인)·[삭제], 추가 폼, [기억 전체 초기화](confirm 2중)
//   · 상태: 직접 작성(user) / 노출 중(프롬프트에 들어감) / 윈도우 안(숨김 — 출처 대화 원문이 아직 히스토리에 있음)
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다 (XSS 차단, sql/browser.js 관례)
//   · 편집은 메인 서버 재시작 없이 다음 턴부터 반영된다(메인 서버가 매 턴 DB를 읽는다)
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { appendLog } from "./monitoring.js";
import { radioHtml, getRadio, setRadio, truthy } from "./ttsfilter/util.js";

// 서버 memory.FACT_CATEGORIES·FACT_CATEGORY_LABELS와 같은 순서·라벨
const CATEGORIES = [
  ["profile", "인적사항"], ["preference", "취향"], ["relationship", "관계"],
  ["plan", "약속·일정"], ["event", "사건"], ["other", "기타"],
];
const LABEL = Object.fromEntries(CATEGORIES);

let facts = [];          // GET /api/memory/facts 응답의 facts
let editingId = null;    // 인라인 편집 중인 사실 id (없으면 null)

function tabLog(message, css) {
  const pane = document.getElementById("mem-log");
  if (!pane) return;
  const line = document.createElement("div");
  line.className = css;
  line.textContent = `[${new Date().toLocaleTimeString()}] ${message}`;
  pane.appendChild(line);
  pane.scrollTop = pane.scrollHeight;
}

function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  tabLog(message, css);
}

function categoryOptions(selected) {
  return CATEGORIES.map(([v, l]) => `<option value="${v}"${v === selected ? " selected" : ""}>${l}</option>`).join("");
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
export function init(_state) {
  document.getElementById("tab-memory").innerHTML = `
    <div class="card">
      <h3>장기기억 (사실 기억)</h3>
      <div class="row">
        <fieldset><legend>장기기억 사용</legend>
          ${radioHtml("mem-enable", "네", "yes", true)}
          ${radioHtml("mem-enable", "아니오", "no", false)}
        </fieldset>
        <span id="mem-stats" class="muted">기억 0 / 0건</span>
        <span class="spacer"></span>
        <button id="mem-refresh">새로고침</button>
        <button id="mem-clear" class="danger">기억 전체 초기화</button>
      </div>
      <div class="row"><span class="muted">
        대화가 끝날 때마다 사용자의 인적사항·취향·관계·약속·사건을 항목으로 뽑아 저장합니다.
        출처 대화가 아직 히스토리 창 안에 있으면 "윈도우 안(숨김)", 밀려나면 "노출 중"으로 프롬프트에 들어갑니다.
        직접 작성·편집한 항목은 로그 삭제와 무관하게 남습니다. 사용 여부는 [설정 적용]으로 저장됩니다.
      </span></div>
      <div class="row"><div id="mem-log" class="log-pane grow" style="height:72px"></div></div>
    </div>

    <div class="card">
      <h3>기억 목록</h3>
      <div class="row">
        <div class="field"><label>분류</label>
          <select id="mem-add-category">${categoryOptions("other")}</select></div>
        <input type="text" id="mem-add-content" class="grow" maxlength="120"
               placeholder="예: 사용자는 고양이 모카를 키운다">
        <button id="mem-add" class="accent">추가</button>
      </div>
      <div class="row"><div id="mem-grid" class="sqlb-grid grow"></div></div>
    </div>`;

  document.getElementById("mem-refresh").addEventListener("click", refresh);
  document.getElementById("mem-clear").addEventListener("click", onClear);
  document.getElementById("mem-add").addEventListener("click", onAdd);
  document.getElementById("mem-add-content").addEventListener("keydown", (ev) => {
    if (ev.key === "Enter") onAdd();
  });
  refresh();
}

// ── 모듈 계약 (main.js) — 키가 있을 때만 반영 ────────────────────────────────
export function applyConfig(data) {
  if (!data) return;
  if (data.MEMORY_ENABLE !== undefined && data.MEMORY_ENABLE !== null) {
    setRadio("mem-enable", truthy(data.MEMORY_ENABLE));
  }
}

export function collectConfig() {
  return { MEMORY_ENABLE: getRadio("mem-enable") };
}

// ── 조회·렌더 ────────────────────────────────────────────────────────────────
async function refresh() {
  try {
    const out = await api.get("/api/memory/facts");
    if (!out.ok) {
      log(`기억 조회 실패: ${out.error || "알 수 없는 오류"}`, "log-error");
      return;
    }
    facts = out.facts || [];
    document.getElementById("mem-stats").textContent =
      `기억 ${out.count} / ${out.max}건 · 윈도우 경계 log ${out.window_start_log_id} · 추출 log ${out.last_fact_log_id}까지`;
    renderGrid();
  } catch (err) {
    log(`기억 조회 요청 실패: ${err.message}`, "log-error");
  }
}

function statusOf(f) {
  if (f.origin === "user") return "직접 작성";
  return f.visible ? "노출 중" : "윈도우 안(숨김)";
}

function cell(tr, text, title) {
  const td = tr.insertCell();
  td.textContent = text;
  if (title) td.title = title;
  return td;
}

function renderGrid() {
  const grid = document.getElementById("mem-grid");
  grid.textContent = "";
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const h of ["#", "분류", "내용", "상태", "출처", "갱신", "작업"]) {
    const th = document.createElement("th");
    th.textContent = h;
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (facts.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 7;
    td.className = "muted";
    td.textContent = "저장된 기억이 없습니다.";
  }
  for (const f of facts) tbody.appendChild(f.id === editingId ? editRow(f) : viewRow(f));
  grid.appendChild(table);
}

function viewRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  cell(tr, LABEL[f.category] || f.category);
  cell(tr, f.content, f.content);
  cell(tr, statusOf(f));
  const sources = f.sources || [];
  cell(tr, sources.length ? `log ${sources.join(", ")}` : "—");
  cell(tr, f.updated_at || "");
  const td = tr.insertCell();
  const edit = document.createElement("button");
  edit.textContent = "수정";
  edit.addEventListener("click", () => { editingId = f.id; renderGrid(); });
  const del = document.createElement("button");
  del.textContent = "삭제";
  del.className = "danger";
  del.addEventListener("click", () => onDelete(f));
  td.append(edit, " ", del);
  return tr;
}

function editRow(f) {
  const tr = document.createElement("tr");
  cell(tr, String(f.id));
  const sel = document.createElement("select");
  sel.innerHTML = categoryOptions(f.category);     // 고정 목록(CATEGORIES)만 — 서버 문자열 아님
  tr.insertCell().appendChild(sel);
  const input = document.createElement("input");
  input.type = "text";
  input.maxLength = 120;
  input.value = f.content;
  input.style.width = "100%";
  const tdContent = tr.insertCell();
  tdContent.colSpan = 4;
  tdContent.appendChild(input);
  const td = tr.insertCell();
  const save = document.createElement("button");
  save.textContent = "저장";
  save.className = "accent";
  save.addEventListener("click", () => onSave(f.id, input.value, sel.value));
  const cancel = document.createElement("button");
  cancel.textContent = "취소";
  cancel.addEventListener("click", () => { editingId = null; renderGrid(); });
  td.append(save, " ", cancel);
  input.addEventListener("keydown", (ev) => {
    if (ev.key === "Enter") onSave(f.id, input.value, sel.value);
    if (ev.key === "Escape") { editingId = null; renderGrid(); }
  });
  return tr;
}

// ── 편집 동작 ────────────────────────────────────────────────────────────────
async function onAdd() {
  const input = document.getElementById("mem-add-content");
  const content = input.value.trim();
  const category = document.getElementById("mem-add-category").value;
  if (!content) return;
  try {
    const out = await api.post("/api/memory/facts", { content, category });
    if (!out.ok) { log(`기억 추가 실패: ${out.error}`, "log-error"); return; }
    input.value = "";
    log(`기억 추가: #${out.id} (${LABEL[category]}) ${content}`, "log-success");
    await refresh();
  } catch (err) {
    log(`기억 추가 요청 실패: ${err.message}`, "log-error");
  }
}

async function onSave(id, content, category) {
  try {
    const out = await api.put(`/api/memory/facts/${id}`, { content: content.trim(), category });
    if (!out.ok) { log(`기억 수정 실패: ${out.error}`, "log-error"); return; }
    editingId = null;
    log(`기억 수정: #${id} → 직접 작성으로 전환`, "log-success");
    await refresh();
  } catch (err) {
    log(`기억 수정 요청 실패: ${err.message}`, "log-error");
  }
}

async function onDelete(f) {
  if (!confirm(`기억 #${f.id}을(를) 삭제할까요?\n${f.content}`)) return;
  try {
    const out = await api.del(`/api/memory/facts/${f.id}`);
    if (!out.ok) { log(`기억 삭제 실패: ${out.error}`, "log-error"); return; }
    log(`기억 삭제: #${f.id}`, "log-warning");
    await refresh();
  } catch (err) {
    log(`기억 삭제 요청 실패: ${err.message}`, "log-error");
  }
}

async function onClear() {
  if (!confirm("기억을 전부 지울까요? 직접 작성한 항목도 함께 사라집니다.")) return;
  if (!confirm("정말로 초기화합니다. 되돌릴 수 없습니다.")) return;
  try {
    const out = await api.post("/api/memory/clear");
    if (!out.ok) { log(`기억 초기화 실패: ${out.error}`, "log-error"); return; }
    log(`기억 전체 초기화: ${out.deleted}건 삭제`, "log-warning");
    await refresh();
  } catch (err) {
    log(`기억 초기화 요청 실패: ${err.message}`, "log-error");
  }
}
```

- [ ] **Step 4: 통과 확인 + 브라우저 확인**

Run: `$PY -m pytest tests/test_web_ui_static.py -q` → PASS. `$PY -m pytest -q` → PASS.

관리 UI 기동(`$PY openmascotai.py`) 후 기억 탭: 토글·목록·추가·수정·삭제·초기화가 동작하고 System 로그에 결과가
남는지 눈으로 확인한다(메인 서버 없이도 관리 서버 API만으로 동작한다).

- [ ] **Step 5: 커밋**

```bash
git add Ui tests/test_web_ui_static.py
git commit -m "feat(ui): 기억 탭 — 장기기억 토글 이동, 사실 목록·추가·수정·삭제·전체 초기화"
```

---

### Task 11: 수동 점검 스크립트·주석 정리·최종 검증

**Files:**
- Delete: `tests/manual_summary_check.py`
- Create: `tests/manual_memory_check.py`
- Modify: 주석 잔재(`Core/db/sql_schema.py`, `Core/db/sql.py`, `Core/manager/db_service.py`, `Core/server/handlers/chat.py`)

- [ ] **Step 1: 수동 스크립트 교체**

```bash
git rm tests/manual_summary_check.py
```

`tests/manual_memory_check.py` 생성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/manual_memory_check.py
# 실제 llama 서버로 사실 추출 품질을 눈으로 확인하는 수동 스크립트 (pytest 수집 대상 아님).
# 사용법: llama 서버 기동 후  python tests/manual_memory_check.py
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import sys

sys.path.append(os.path.abspath(os.path.join(os.path.dirname(__file__), "..")))

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config

SAMPLE_PAIRS = [
    {"id": 1, "user": "나 오늘 고양이 데려왔어! 이름은 모카야.",
     "assistant": "우와, 모카라니 너무 귀여운 이름이에요! 무슨 종이에요?", "userTime": "2026-09-02 15:30:00"},
    {"id": 2, "user": "코숏이야. 회색 줄무늬. 아 그리고 다음주 화요일에 병원 예약했어.",
     "assistant": "코리안숏헤어 줄무늬라니 최고네요. 화요일 예약 잊지 않게 제가 기억해둘게요!", "userTime": "2026-09-02 15:31:00"},
    {"id": 3, "user": "고마워. 참, 요즘 회사에서 파이썬 프로젝트 하고 있는데 스트레스야.",
     "assistant": "헉, 무리하지 마세요. 파이썬 어떤 부분이 힘든지 얘기해줄래요?", "userTime": "2026-09-03 02:00:00"},
]

EXISTING = [
    {"id": 10, "content": "사용자는 서울에 산다", "category": "profile", "origin": "extracted", "sources": [1]},
    {"id": 11, "content": "사용자의 생일은 6월이다", "category": "profile", "origin": "user", "sources": []},
]


def main():
    messages = memory.build_extract_messages(EXISTING, SAMPLE_PAIRS)
    print("=== 추출 요청 프롬프트 ===")
    print(messages[1]["content"])
    print("\n=== 모델 응답 ===")
    raw = llm_handler.run_memory_request(messages)
    print(raw)
    print("\n=== 검증된 패치 ===")
    patch = memory.validate_patch(json.loads(raw), EXISTING,
                                  server_config.LLM.MEMORY_FACTS_MAX_COUNT,
                                  server_config.LLM.MEMORY_FACT_MAX_CHARS)
    print(json.dumps(patch, ensure_ascii=False, indent=2))
    print("PASS ✅" if (patch["add"] or patch["update"]) else "빈 패치 — 프롬프트를 점검하세요")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 주석 잔재 정리**

```bash
grep -rn "롤링 요약\|요약 워커\|summary" Core Ui/web/js --include=*.py --include=*.js | grep -v "summarize_calls\|strip_tool_summary\|TOOL_SUMMARY\|summary_line\|_summary\b"
```
출력된 각 줄의 "롤링 요약/요약 워커" 문구를 "사실 기억 추출"로 고친다(`sql_schema.py` REMOVED_COLUMNS 주석과 `memory.py`
`strip_tool_summary` docstring의 도구 요약 줄 언급은 그대로). `Core/manager/db_service.py:71`은 유지.

- [ ] **Step 3: 전체 검증**

```bash
$PY -m pytest -q
grep -rn "System:BackgroundEvent" Core --include=*.py    # memory.py 상수 정의 1곳만
grep -rn "MEMORY_SUMMARY_ENABLE\|memory_summary_enable" Core Ui tests --include=*.py --include=*.js | grep -v "sql_schema.py\|test_sql_register.py"   # 출력 없음
```
Expected: 전부 PASS(약 1580+), grep 조건 충족.

- [ ] **Step 4: 실측 (사용자 협조 — 스펙 §14)**

메인 서버·클라이언트 기동 후 스펙 §14의 7항목을 순서대로 확인하고 결과를 스펙 §14 아래 "실측 기록" 절로 커밋한다.
서버 로그의 `🧠 [기억 갱신]`·`⚠️ [기억]` 줄과 기억 탭 상태를 근거로 남긴다.

- [ ] **Step 5: 커밋 + 통합**

```bash
git add -A
git commit -m "chore(server): 기억 수동 점검 스크립트 교체·롤링 요약 주석 잔재 정리"
```
이후 superpowers:finishing-a-development-branch 로 main 병합(기존 관례: ff 병합).

---

## 자체 검토

- **스펙 커버리지**: §3 데이터 모델·마이그레이션 → Task 1·3·7. §4 기억 모듈 → Task 2·4·7. §5 워커 → Task 6. §6 LLM·프롬프트 → Task 5.
  §7 DB 메서드 → Task 3·7·8. §8 삭제 연결 → Task 8(+ Task 9의 `clear_facts`). §9 API → Task 9. §10 UI → Task 10. §11 설정 →
  Task 1·4·7. §12 정리 → Task 6·7·11. §13 테스트 → 각 Task. §14 실측 → Task 11.
- **스펙과의 의도적 차이**: `run_pending_extraction(db, llm_call)` — 토크나이저 인자를 받지 않는다(쓰지 않음). 프롬프트 인자 이름은
  `memory_block`(모듈명 충돌 회피). `apply_fact_patch`는 delete 뒤 고아 출처를 일괄 정리한다.
- **타입 일관성**: `fetch_facts()` 항목 키(`id, content, category, origin, created_at, updated_at, sources`)는 Task 3·4·9·10이 동일하게 쓴다.
  `validate_patch` 반환 형태 `{"add":[{content,category}], "update":[{id,content}], "delete":[int]}`는 `apply_fact_patch` 입력과 일치한다.
  `fetch_memory_state()`는 Task 7 이후 `{"window_start_log_id", "last_fact_log_id"}` 두 키다.
