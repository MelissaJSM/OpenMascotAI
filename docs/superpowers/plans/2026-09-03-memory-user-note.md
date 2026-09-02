# 직접 남기는 기억(사용자 메모) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 사용자가 기억 탭에 자유 텍스트로 적은 "사용자에 관한 사실"이 항상 별도 프롬프트 블록으로 들어가고, 로그 삭제·추출·초기화에 영향받지 않게 한다. `직접 작성` 항목도 모델이 갱신하지 못하게 잠근다. 스펙: `docs/superpowers/specs/2026-09-03-memory-user-note-design.md`.

**Architecture:** `memoryState.user_note` 컬럼 + `MemoryFactsMixin.fetch_user_note/save_user_note`; `memory.format_user_note_block`이 블록을 만들고 `fetch_chat_context`가 사실 블록 앞에 합친다; 추출 프롬프트는 메모를 읽기 전용으로 제시하고 `validate_patch`·`apply_fact_patch`가 user 항목 update를 막는다; 관리 API `/api/memory/note` GET/PUT; 기억 탭 첫 카드에 textarea. 클라이언트 변경 없음.

**Tech Stack:** Python 3.13, SQLite, FastAPI, pytest, 바닐라 ES 모듈.

**작업 환경 규칙**
- 작업 디렉터리 `OpenMascotAI_Server/`, 파이썬 `C:\Users\USERNAME\.conda\envs\projectLucia\python.exe`(=`$PY`). 기준: `$PY -m pytest -q` → 1605 passed.
- 브랜치 `feat/memory-user-note`(main f01346f에서 분기). 커밋 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`.

---

### Task 1: DB 컬럼·메서드 + 기억 모듈(블록·추출·잠금)

**Files:**
- Modify: `Core/db/sql_schema.py` (memoryState 컬럼), `Core/db/sql_memory.py` (메서드 2개, update 문 조건), `Core/runtime/server_config.py` (상수), `Core/ai/memory.py`
- Test: `tests/db/test_sql_memory.py`, `tests/db/test_memory.py`, `tests/runtime/test_server_config.py`

- [x] **Step 1: 실패 테스트 작성**

`tests/db/test_sql_memory.py` 끝에 추가:

```python
# ── 사용자 메모(memoryState.user_note) ───────────────────────────────────────

def test_user_note_column_defaults_empty_and_roundtrips(db):
    assert db.fetch_user_note() == ""
    assert db.save_user_note("사용자의 고양이 이름은 복실이다\n생일은 6월") is True
    assert db.fetch_user_note() == "사용자의 고양이 이름은 복실이다\n생일은 6월"
    assert db.save_user_note("") is True
    assert db.fetch_user_note() == ""


def test_user_note_survives_log_clear_and_fact_clear(db):
    db.save_user_note("남아야 한다")
    db.insert_log("u", "a", "neutral")
    db.insert_fact("직접", "other")
    assert db.delete_all_logs() is True
    assert db.clear_facts(extracted_only=False) == 1
    assert db.fetch_user_note() == "남아야 한다"


def test_apply_fact_patch_update_does_not_touch_user_fact(db):
    """직접 작성 항목은 검증기가 걸러도 DB 층에서 한 번 더 막는다(origin='extracted' 조건)."""
    fid = db.insert_fact("직접 적은 사실", "other")
    assert db.apply_fact_patch({"add": [], "update": [{"id": fid, "content": "모델이 고친 사실"}],
                                "delete": []}, source_log_ids=[9], watermark=9) is True
    fact = db.fetch_facts()[0]
    assert (fact["content"], fact["origin"], fact["sources"]) == ("직접 적은 사실", "user", [])
```
기존 `test_apply_fact_patch_update_on_user_fact_keeps_origin_and_adds_no_sources`는 삭제한다(위 테스트가 대체).

`tests/db/test_memory.py`:
- `test_validate_patch_filters_everything_the_model_may_get_wrong`의 기대값을 바꾼다: `"update": [{"id": 2, ...}]` 줄 주석을 `# user는 갱신 불가 → 무시`로, 기대 `patch["update"]`를 `[]`로.
- 끝에 추가:

```python
# ── 사용자 메모 블록 ─────────────────────────────────────────────────────────


def test_format_user_note_block():
    assert memory.format_user_note_block("") == ""
    assert memory.format_user_note_block("  \n ") == ""
    block = memory.format_user_note_block("  고양이 이름은 복실이\n생일은 6월  ")
    assert block == memory.USER_NOTE_BLOCK_HEADER + "\n고양이 이름은 복실이\n생일은 6월"


def test_fetch_chat_context_puts_user_note_before_facts(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.save_user_note("고양이 이름은 복실이")
    db.insert_fact("사용자는 서울에 산다", "profile")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block.startswith(memory.USER_NOTE_BLOCK_HEADER + "\n고양이 이름은 복실이\n\n" + memory.MEMORY_BLOCK_HEADER)
    assert block.endswith("- (인적사항) 사용자는 서울에 산다")


def test_fetch_chat_context_user_note_alone_and_disabled(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "HISTORY_BUDGET_RATIO", 0.5)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    db.save_user_note("메모만")
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == memory.USER_NOTE_BLOCK_HEADER + "\n메모만"
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    _, block = memory.fetch_chat_context(db, FakeTokenizer(), context_tokens=200)
    assert block == ""


def test_build_extract_messages_includes_user_note_read_only(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_FACTS_MAX_COUNT", 80)
    pairs = [{"id": 1, "user": "u", "assistant": "a", "userTime": "2026-09-03 00:00:00"}]
    body = memory.build_extract_messages([], pairs, user_note="고양이 이름은 복실이")[1]["content"]
    assert body.index("[사용자가 직접 남긴 기억") < body.index("[현재 기억 목록]")
    assert "편집 불가" in body and "고양이 이름은 복실이" in body
    assert "[사용자가 직접 남긴 기억" not in memory.build_extract_messages([], pairs)[1]["content"]


def test_run_pending_extraction_passes_user_note_to_prompt(extract_env):
    extract_env.save_user_note("고양이 이름은 복실이")
    extract_env.insert_log("u", "a", "neutral")
    seen = {}
    memory.run_pending_extraction(extract_env, lambda m: seen.setdefault("m", m) or _patch_json())
    assert "고양이 이름은 복실이" in seen["m"][1]["content"]


def test_validate_patch_ignores_update_on_user_fact():
    facts = [_fact(2, "직접 작성", origin="user")]
    patch = memory.validate_patch({"add": [], "update": [{"id": 2, "content": "고침"}], "delete": []}, facts, 80, 120)
    assert patch["update"] == []
```

`tests/runtime/test_server_config.py::test_memory_constants_exist`에 `assert server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS == 2000` 추가.

- [x] **Step 2: 실패 확인** — `$PY -m pytest tests/db tests/runtime -q -k "user_note or user_fact or ignores_update"` → FAIL.

- [x] **Step 3: 구현**

`Core/db/sql_schema.py` memoryState 컬럼에 `"user_note": "TEXT DEFAULT ''",   # 사용자가 직접 남긴 기억(스펙 2026-09-03 user-note) — 로그·사실 삭제와 무관` 추가(`last_fact_log_id` 다음). 시드 SQL은 기본값에 맡긴다(변경 없음).

`Core/db/sql_memory.py`에 추가:

```python
    # ── 사용자 메모 ──────────────────────────────────────────────

    def fetch_user_note(self) -> str:
        """memoryState.user_note — 없거나 실패면 빈 문자열."""
        cur = self._cursor()
        if cur is None:
            return ""
        try:
            cur.execute("SELECT user_note FROM memoryState WHERE id = 1")
            row = cur.fetchone()
            cur.close()
            return (row["user_note"] if row and row["user_note"] else "") or ""
        except sqlite3.Error as e:
            print(f"❌ 사용자 메모 조회 실패: {e}")
            return ""
        finally:
            self.close()

    def save_user_note(self, text: str) -> bool:
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("UPDATE memoryState SET user_note = ?, updated_at = ? WHERE id = 1",
                        (text or "", _now_str()))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 사용자 메모 저장 실패: {e}")
            return False
        finally:
            self.close()
```
`apply_fact_patch`의 update 문을 `"UPDATE memoryFacts SET content = ?, updated_at = ? WHERE id = ? AND origin = 'extracted'"`로 바꾸고, 뒤따르는 `SELECT origin` 검사는 그대로(추가 출처는 extracted만). docstring "user 사실은 내용·origin·출처 모두 건드리지 않는다".

`Core/runtime/server_config.py`의 기억 상수 블록에 `MEMORY_USER_NOTE_MAX_CHARS = 2000   # 직접 남기는 기억 상한(글자) — 초과 시 저장 거부` 추가.

`Core/ai/memory.py`:
- `MEMORY_BLOCK_HEADER` 옆에:
```python
USER_NOTE_BLOCK_HEADER = (
    "[사용자가 직접 남긴 기억]\n"
    "아래는 사용자가 직접 적어 둔, 반드시 기억해야 할 사실입니다. 원문 그대로 신뢰하십시오."
)
```
- 함수 추가:
```python
def format_user_note_block(note) -> str:
    """직접 남긴 기억 블록 — 비어 있으면 빈 문자열. 원문을 그대로 싣는다(정제·절단 없음, 상한은 저장 시 검사)."""
    text = (note or "").strip()
    return f"{USER_NOTE_BLOCK_HEADER}\n{text}" if text else ""
```
- `fetch_chat_context`의 블록 조립을:
```python
    memory_block = ""
    if server_config.LLM.MEMORY_ENABLE:
        visible = select_visible_facts(db.fetch_facts(), window_start)
        blocks = (format_user_note_block(db.fetch_user_note()),
                  format_memory_block(visible, tokenizer, server_config.LLM.MEMORY_PROMPT_MAX_TOKENS))
        memory_block = "\n\n".join(b for b in blocks if b)
```
- `build_extract_messages(facts, pairs, user_note="")`: `user_content` 앞에 메모가 있으면
  `f"[사용자가 직접 남긴 기억 — 편집 불가, 같은 내용을 add하지 마십시오]\n{note}\n\n"`를 붙인다(`note = (user_note or "").strip()`).
- `EXTRACT_SYSTEM_PROMPT` 규칙 4의 마지막 문장을 `"단, 표시가 [직접 작성]인 항목은 update·delete 모두 하지 마십시오."`로.
- `validate_patch` update 루프: `fid`가 user 항목이면 `print(f"⚠️ [기억] 직접 작성 항목 #{fid} 갱신 요청 무시")` 후 `continue`(delete와 같은 자리, `seen_update_ids` 검사 뒤).
- `run_pending_extraction`: `facts = db.fetch_facts()` 다음에 `user_note = db.fetch_user_note()`, `build_extract_messages(facts, pairs, user_note=user_note)`.

- [x] **Step 4: 통과 + 전체** — `$PY -m pytest tests/db tests/runtime -q` → PASS; `$PY -m pytest -q` → PASS.
- [x] **Step 5: 커밋** — `git add Core/db/sql_schema.py Core/db/sql_memory.py Core/runtime/server_config.py Core/ai/memory.py tests/db/test_sql_memory.py tests/db/test_memory.py tests/runtime/test_server_config.py` / `feat(server/memory): 직접 남기는 기억(user_note) — 별도 프롬프트 블록·추출 읽기 전용·직접 작성 항목 갱신 잠금`

---

### Task 2: 관리 API `/api/memory/note`

**Files:**
- Modify: `Core/manager/memory_service.py`, `Core/manager/routes/memory.py`
- Test: `tests/manager/test_memory_service.py`, `tests/manager/test_manager_app.py`

- [x] **Step 1: 실패 테스트**

`tests/manager/test_memory_service.py` 끝에(기존 `db` 픽스처 사용):

```python
# ── 사용자 메모 ─────────────────────────────────────────────────────────────

def test_user_note_get_and_save_roundtrip(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_USER_NOTE_MAX_CHARS", 2000)
    out = memory_service.get_user_note()
    assert out == {"ok": True, "error": None, "note": "", "max_chars": 2000}
    out = memory_service.save_user_note("  고양이 이름은 복실이\r\n생일은 6월  ")
    assert out == {"ok": True, "error": None, "length": len("고양이 이름은 복실이\n생일은 6월")}
    assert db.fetch_user_note() == "고양이 이름은 복실이\n생일은 6월"
    assert memory_service.save_user_note("")["ok"] is True and db.fetch_user_note() == ""


def test_user_note_rejects_non_string_and_over_limit(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_USER_NOTE_MAX_CHARS", 10)
    assert memory_service.save_user_note(123)["ok"] is False
    assert memory_service.save_user_note(None)["ok"] is False
    out = memory_service.save_user_note("가" * 11)
    assert out["ok"] is False and "10" in out["error"]
    assert memory_service.save_user_note("가" * 10)["ok"] is True


def test_user_note_failures_are_reported(monkeypatch):
    def boom():
        raise RuntimeError("no db")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", boom)
    assert memory_service.get_user_note()["ok"] is False
    assert memory_service.save_user_note("x")["ok"] is False
```

`tests/manager/test_manager_app.py`의 `test_memory_routes_are_wired_to_memory_service`에 두 배선 추가: monkeypatch `get_user_note` → `calls.append("note_get") or {"ok": True, "note": "n", "max_chars": 2000}`, `save_user_note` → `lambda note: calls.append(("note_save", note)) or {"ok": True, "length": 1}`; 요청 `c.get("/api/memory/note").json()["note"] == "n"`, `c.put("/api/memory/note", json={"note": "새 메모"}).json()["ok"] is True`; `calls` 기대 목록 끝에 `"note_get", ("note_save", "새 메모")` 추가.

- [x] **Step 2: 실패 확인** — `$PY -m pytest tests/manager -q -k note` → FAIL.
- [x] **Step 3: 구현**

`memory_service.py`에 추가:

```python
# ── 사용자 메모 (스펙 2026-09-03 user-note §5) ────────────────────────────────

def get_user_note() -> dict:
    from Core.db.sql import DatabaseManager
    try:
        return {"ok": True, "error": None, "note": DatabaseManager().fetch_user_note(),
                "max_chars": server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS}
    except Exception as e:
        logger.exception("사용자 메모 조회 중 오류")
        return _fail(str(e), note="", max_chars=server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS)


def save_user_note(note) -> dict:
    """앞뒤 공백 strip·CRLF→LF 정규화 후 저장. 비문자열·상한 초과는 거부(절단하지 않는다 — 사용자가 알아야 한다)."""
    from Core.db.sql import DatabaseManager
    try:
        if not isinstance(note, str):
            return _fail("메모는 문자열이어야 합니다")
        text = note.replace("\r\n", "\n").replace("\r", "\n").strip()
        limit = server_config.LLM.MEMORY_USER_NOTE_MAX_CHARS
        if len(text) > limit:
            return _fail(f"메모 상한({limit}자)을 넘었습니다 — 현재 {len(text)}자")
        if not DatabaseManager().save_user_note(text):
            return _fail("메모 저장 실패")
        logger.info(f"사용자 메모 저장: {len(text)}자")
        return {"ok": True, "error": None, "length": len(text)}
    except Exception as e:
        logger.exception("사용자 메모 저장 중 오류")
        return _fail(str(e))
```

`routes/memory.py`에:

```python
    @router.get("/api/memory/note")
    async def memory_note_get():
        return await asyncio.to_thread(memory_service.get_user_note)

    @router.put("/api/memory/note")
    async def memory_note_put(body: dict):
        return await asyncio.to_thread(memory_service.save_user_note, body.get("note"))
```
헤더 주석에 메모 경로 추가.

- [x] **Step 4: 통과 + 전체** — `$PY -m pytest tests/manager -q` → PASS; `$PY -m pytest -q` → PASS.
- [x] **Step 5: 커밋** — `feat(manager): 사용자 메모 API(/api/memory/note GET·PUT) — 상한·정규화·거부`

---

### Task 3: 기억 탭 메모 상자

**Files:**
- Modify: `Ui/web/js/tabs/memory.js`, `tests/test_web_ui_static.py`

- [x] **Step 1: 정적 테스트** — `test_memory_tab_contract`의 needle 목록에 `"mem-note"`, `"mem-note-save"`, `"mem-note-count"`, `'"/api/memory/note"'`, `"api.put("` 추가. 새 테스트:

```python
def test_memory_tab_note_uses_textarea_value_only():
    src = _read("tabs/memory.js")
    assert 'id="mem-note"' in src and "<textarea" in src
    assert "note.value" in src or ".value = out.note" in src
    assert re.search(r"innerHTML\s*=.*note", src) is None
```

- [x] **Step 2: 실패 확인** — `$PY -m pytest tests/test_web_ui_static.py -q` → FAIL.
- [x] **Step 3: 구현** — 첫 카드의 안내문 `<div class="row"><span class="muted">…` 바로 위에:

```html
      <div class="row">
        <div class="field grow" style="flex-direction:column;align-items:stretch">
          <label for="mem-note">직접 남기는 기억</label>
          <textarea id="mem-note" rows="6" maxlength="2000" aria-label="직접 남기는 기억"
                    placeholder="예: 사용자의 고양이 이름은 복실이다. 다음달 3일에 이사한다."></textarea>
        </div>
      </div>
      <div class="row">
        <span id="mem-note-count" class="muted">0 / 2000</span>
        <span class="spacer"></span>
        <button id="mem-note-save" class="accent">메모 저장</button>
      </div>
      <div class="row"><span class="muted">
        사용자에 관한 사실만 적으세요(이름·가족·반려동물·일정 등). 캐릭터의 말투·행동 지시는 캐릭터 탭의 컨셉에 적습니다.
        이 메모는 로그 삭제·기억 초기화와 무관하게 항상 프롬프트에 원문 그대로 들어갑니다.
      </span></div>
```
JS:
- 모듈 변수 `let noteMax = 2000;`.
- `init`에서 `#mem-note` `input` 이벤트로 `#mem-note-count`를 `${len} / ${noteMax}`로 갱신, `#mem-note-save` click → `withBusy(button, saveNote)`.
- `async function loadNote()`: `api.get("/api/memory/note")` → `!out.ok`면 로그, 아니면 `noteMax = out.max_chars ?? noteMax`, `textarea.maxLength = noteMax`, `textarea.value = out.note || ""`, 카운트 갱신. `refresh()` 끝(성공·실패 무관)에서 `await loadNote()` 호출.
- `async function saveNote()`: `api.put("/api/memory/note", { note: textarea.value })` → `!out.ok`면 `log(\`메모 저장 실패: ${out.error}\`, "log-error")`, 성공이면 `log(\`메모 저장 (${out.length}자)\`, "log-success")` 후 `loadNote()`.
- 텍스트 값은 `textarea.value`로만 다룬다(innerHTML 금지).

- [x] **Step 4: 통과 + 전체 + 스모크** — `$PY -m pytest tests/test_web_ui_static.py -q` → PASS; `$PY -m pytest -q` → PASS. 이전 CDP 스모크 방식으로 메모 입력·저장·새로고침 후 값 유지·2,001자 거부 로그 확인(불가 환경이면 명시).
- [x] **Step 5: 커밋** — `feat(ui): 기억 탭에 '직접 남기는 기억' 메모 상자(저장·글자 수·안내)`

---

### Task 4: 문서·최종 검증

- [x] 스펙 §8 실측 체크리스트는 사용자 몫으로 유지. 계획 체크박스 `[x]`. 이전 스펙 `2026-09-03-memory-facts-design.md` §15에 "직접 남기는 기억(user_note) 도입됨 — 별도 스펙" 한 줄.
- [ ] `$PY -m pytest -q` 전량 통과, `git status` 깨끗(`error.png` 제외).
- [ ] 커밋 `docs: 사용자 메모 계획 체크·기억 스펙 §15 갱신` → main ff 병합 → 브랜치 삭제.
