# DB 백업·복원 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 UI SQL 탭에 DB 내보내기(다운로드)·가져오기(업로드 복원) 추가. 스펙: `docs/superpowers/specs/2026-08-07-db-backup-restore-design.md`

**Architecture:** `Core/sql.py`에 스냅샷·캐시 무효화 유틸 → `db_service`에 export/import 로직 → `manager/app.py` 라우트 2개 → `sql.js` UI. 전 단계 pytest.

**Tech Stack:** Python sqlite3 backup API, FastAPI FileResponse/UploadFile, 순수 JS

**공통 규칙:** git add 상대 경로만·commit timeout 300000ms, pytest timeout 600000ms (기준 693 passed + 신규분), 기존 관례(박스 주석·`{ok, error}` 반환·한국어) 준수. `Lib/`·씬 등 무관 영역 불변.

---

### Task B0: 기준

- [ ] `python -m pytest -q` (693 예상) + `git log --oneline -1` 기록.

---

### Task B1: Core 유틸 — 스냅샷·캐시 무효화 (`Core/sql.py`)

- [ ] **Step 1: 실패 테스트** (`tests/test_sql_filter.py`에 추가):

```python
def test_snapshot_to_includes_wal_content(db, tmp_path):
    """WAL에만 있는 최신 커밋도 스냅샷에 포함돼야 한다 (backup API 사용 근거)."""
    db.insert_log("u", "a", "neutral")
    dest = tmp_path / "snap.db"
    assert db.snapshot_to(str(dest)) is True
    rows = sqlite3.connect(dest).execute("SELECT user FROM logs").fetchall()
    assert rows == [("u",)]

def test_invalidate_schema_cache_forces_reensure(tmp_path, monkeypatch):
    # 같은 DB_PATH로 connect 2회 → ensure 1회 (기존 캐시 동작) →
    # invalidate_schema_cache(path) 후 connect → ensure 다시 1회 (계수 래퍼로 검증)
```

- [ ] **Step 2: 구현**
  - `DatabaseManager.snapshot_to(dest_path) -> bool`: `connect()` 후 `sqlite3.connect(dest)`에 `self.connection.backup(dst_conn)` 실행, 양쪽 정리. 실패 시 False + 경고.
  - 모듈 함수 `invalidate_schema_cache(db_path=None)`: 경로 지정 시 해당 abspath만, None이면 전체 clear. `_SCHEMA_ENSURED` 옆의 "파일 교체 시 한계" 주석을 이 함수 안내로 갱신.
- [ ] **Step 3:** 관련 테스트 → 전체 통과 → 커밋 `feat: DB 스냅샷·스키마 캐시 무효화 유틸`

---

### Task B2: db_service — export/import 로직

- [ ] **Step 1: 실패 테스트** (`tests/manager/test_db_service.py`에 추가) — 스펙의 테스트 목록대로:

```python
def test_export_snapshot_creates_file(tmp_path, monkeypatch): ...      # 스냅샷 파일 생성+행 포함
def test_export_without_db_returns_error(tmp_path, monkeypatch): ...   # DB 부재 → ok False
def test_import_rejects_non_sqlite(tmp_path): ...                      # 매직 헤더 불일치
def test_import_rejects_missing_tables(tmp_path): ...                  # 빈 SQLite
def test_import_creates_pre_restore_backup(tmp_path): ...              # data/lucia-pre-restore-*.db
def test_import_replaces_atomically_and_cleans_wal(tmp_path): ...      # 교체 후 새 내용 조회, -wal/-shm 소멸
def test_import_upgrades_old_schema(tmp_path): ...                     # 컬럼 빠진 백업 → ensure_schema 보강
def test_import_invalidates_cache(tmp_path, monkeypatch): ...          # import 후 connect 시 ensure 재실행
```

- [ ] **Step 2: 구현** (`Core/manager/db_service.py`):
  - `export_snapshot() -> dict`: 임시 파일(같은 볼륨의 `data/` 안 `.tmp`)에 `DatabaseManager().snapshot_to()` → `{ok, path(임시), filename("lucia-backup-%Y%m%d-%H%M%S.db")}` 반환. 라우트가 전송 후 삭제(BackgroundTasks).
  - `import_db(upload_bytes: bytes) -> dict`: 스펙 5단계 중 2~5 (실행 중 거부는 라우트에서 supervisor 접근) — 매직 헤더 검증 → 임시 파일로 쓰고 sqlite3로 열어 3테이블 존재 확인 → pre-restore 백업(`snapshot_to`) → `os.replace` + `-wal`/`-shm` 삭제 → 교체본에 `ensure_schema` → `invalidate_schema_cache(DB_PATH)`. 각 실패 지점에서 `{ok:false, error}` + 원본 무손상.
- [ ] **Step 3:** 테스트 → 전체 통과 → 커밋 `feat: DB export/import 서비스 — 검증·자동 백업·원자 교체`

---

### Task B3: 라우트 + UI

- [ ] **Step 1: 라우트 실패 테스트** (`tests/manager/test_manager_app.py`):

```python
def test_db_export_route_downloads_file(...):     # 200, Content-Disposition에 lucia-backup-
def test_db_import_route_rejects_when_running(...):  # supervisor overall != stopped → ok False
def test_db_import_route_replaces_db(...):        # stopped 상태에서 업로드 → ok True
```

- [ ] **Step 2: 라우트 구현** (`Core/manager/app.py`): `GET /api/db/export` = FileResponse(BackgroundTasks로 임시 삭제, filename 지정) / `POST /api/db/import` = `UploadFile` 수신, `supervisor.snapshot()["overall"] != "stopped"`이면 거부 후 `asyncio.to_thread(db_service.import_db, data)`.
- [ ] **Step 3: UI** (`Ui/web/js/tabs/sql.js`): 기존 카드에 버튼 2개 — 내보내기(`location.href = "/api/db/export"` 방식), 가져오기(`input type=file accept=".db"` + confirm → fetch POST FormData → 결과 로그). esprima 구문 검증.
- [ ] **Step 4:** 전체 pytest → 커밋 `feat: SQL 탭 DB 백업·복원 — 다운로드/업로드`

---

### Task B4: 최종 — README 한 줄·보고

- [ ] README 사용 방법의 SQL 탭 설명에 백업/복원 한 줄 추가. 전체 pytest 최종. 커밋 `docs: DB 백업·복원 반영`.
- [ ] 수동 스모크 안내: 내보내기 다운로드 → 로그 추가 → 가져오기 복원 → 시점 회귀 + pre-restore 파일 확인.
