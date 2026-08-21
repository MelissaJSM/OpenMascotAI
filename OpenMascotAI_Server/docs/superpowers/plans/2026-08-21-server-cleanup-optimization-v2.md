# 서버 2차 정리·최적화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-08-21-server-cleanup-optimization-v2-design.md` 구현 — 죽은 코드·잔여물 제거, `Core/` 평면 모듈의 역할별 패키지화(db/ai/hardware/runtime), 대형 파일 분할, 성능 3항목(RAG 오탐·비용, 멀티모달 워밍업, `--swa-full` 토글).

**Architecture:** Phase 1(동작 불변: 삭제 → 재배치 → 분할 → 실기동 스모크) → Phase 2(성능 3항목, 항목별 독립 커밋). 재배치는 `git mv` + 스크립트 일괄 import 치환(재export 쉼 없음). 분할은 책임 단위로만, 모듈 전역 이름을 monkeypatch하는 테스트는 새 모듈로 패치 대상을 옮긴다.

**Tech Stack:** Python 3.13 / FastAPI / asyncio / sqlite3 / pytest, 순수 JS(ES modules), vulture(로컬 탐지 도구, requirements 미추가)

---

## 공통 규칙 (모든 태스크)

- 작업 디렉터리: `OpenMascotAI_Server/` (리포 루트 `OpenMascotAI/`의 하위). 아래 모든 경로·명령은 이 디렉터리 기준.
- 파이썬: `./venv/Scripts/python.exe` (리눅스면 `./venv/bin/python`). 아래에서 `PY`라고 쓰면 이 경로다.
- 전체 테스트: `PY -m pytest -q -p no:cacheprovider`. **Phase 1 기준선 960 passed.** 삭제 태스크(Task 1·2)에서 테스트가 줄면 커밋 메시지에 줄어든 수와 사유를 적고 새 기준선을 기록한다. 그 외 Phase 1 태스크는 기준선 고정. Phase 2는 증가만.
- 동작 변경 금지(Phase 1): 포트·WS 프로토콜·REST 경로·DB 스키마·파일명·응답 형태 불변.
- 건드리지 않는 것: `Lib/`, `Models/`, `data/`, `config_hiyori.json`, `mysqldata.sql`, `venv/`, `__pycache__/`, 캐릭터명 "Lucia/루시아"(페르소나).
- `git add`는 항상 명시 경로(또는 `git add -A OpenMascotAI_Server` 금지 — 클라이언트 미커밋 변경이 섞이지 않게).
- 커밋 메시지 관례: `chore(server):` / `refactor(server):` / `perf(server):` / `test(server):` / `docs(server):`. 말미에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- 새 파이썬 파일 헤더 관례:
  ```python
  # ──────────────────────────────────────────────────────────────────────────────
  # Core/<path>.py
  # <한 줄 역할>
  # ──────────────────────────────────────────────────────────────────────────────
  ```

---

## 파일 구조 (완료 후)

```
Core/
  __version__.py
  db/         __init__.py sql.py sql_schema.py sql_settings.py
  ai/         __init__.py llm_handler.py llm_prompts.py memory.py rag_search.py intent_router.py
              emotion_analyzer.py onnx_classifier.py onnx_device.py tts_client.py asr.py
  hardware/   __init__.py gpu_info.py vram_usage.py
  runtime/    __init__.py server_config.py process_utils.py runtime_control.py
              essential_check.py failure_diagnosis.py
  server/     __init__.py app.py audio_store.py connection.py frame_gate.py
              handlers/ __init__.py common.py observe.py notification.py chat.py logs.py
  manager/    app.py context.py routes/{__init__,system,config,db,downloads,update}.py
              db_service.py db_backup.py download_jobs.py download_http.py downloads.py ... (기존)
  LlamaCpp/   (유지)
Ui/web/js/tabs/ttsfilter.js + ttsfilter/{aux_gpu,ref_audio}.js
tests/
  conftest.py  db/  ai/  hardware/  runtime/  server/  manager/(기존)  (각 __init__.py)
```

---

# Phase 0 — 기준선

### Task 0: 기준선 커밋·측정

**Files:**
- Commit: `Ui/web/index.html` (미커밋 About 탭 개편)

- [ ] **Step 1: 미커밋 변경 확인**

Run: `git status --short -- .`
Expected: ` M Ui/web/index.html` 하나만 (다른 서버 파일이 있으면 중단하고 보고).

- [ ] **Step 2: 커밋**

```bash
git add Ui/web/index.html
git commit -m "docs(server): About 탭 — 프로젝트 소개·외부 모델/라이브러리 목록 갱신 (정리 작업 전 기준선)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 3: 기준선 실측**

Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -2`
Expected: `960 passed`. 다르면 중단 — 원인 파악 후 진행(systematic-debugging).

- [ ] **Step 4: vulture 로컬 설치 (requirements 미추가)**

Run: `PY -m pip install -q vulture`

---

# Phase 1-A — 삭제

### Task 1: MySQL 이관 스크립트·수동 SQL·구버전 문서 삭제

**Files:**
- Delete: `scripts/migrate_mysql_to_sqlite.py`, `tests/test_migrate_mysql.py`, `docs/sql/*.sql`(5개), `docs/lora-runtime-loading-change.md`
- Modify: `README.md:87-99`

- [ ] **Step 1: 삭제 대상이 다른 곳에서 참조되지 않는지 확인**

Run: `grep -rn "migrate_mysql\|docs/sql\|lora-runtime-loading" --include=*.py --include=*.md --include=*.bat --include=*.sh --include=*.txt --include=*.js . | grep -v "docs/superpowers\|venv/"`
Expected: `README.md`의 이관 절(87~99줄)과 삭제 대상 파일 자신만. 다른 참조가 있으면 보고.

- [ ] **Step 2: git rm**

```bash
git rm -q scripts/migrate_mysql_to_sqlite.py tests/test_migrate_mysql.py docs/lora-runtime-loading-change.md
git rm -q -r docs/sql
```

- [ ] **Step 3: README 이관 절 축약**

`README.md`의 `### 3. (기존 MySQL 사용자만) 대화 데이터 이관` 절(제목부터 `서버는 더 이상 MySQL을 사용하지 않습니다.`까지)을 아래로 교체:

```markdown
### 3. (참고) 구버전 MySQL 데이터
신규 설치라면 이 절은 건너뜁니다 — SQLite DB(`data/lucia.db`)와 테이블은 첫 실행 시
자동 생성됩니다. MySQL 시절(2026-08-06 이전) 대화 로그를 옮겨야 한다면 v1.2.x 이전 릴리스에
동봉된 `scripts/migrate_mysql_to_sqlite.py`를 사용하세요 (현재 버전에서는 제거됨).
```

- [ ] **Step 4: 테스트 → 새 기준선 기록**

Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -1`
Expected: `947 passed` (960 − test_migrate_mysql 13). 숫자가 다르면 이유를 확인해 기록.

- [ ] **Step 5: 커밋**

```bash
git add README.md
git commit -m "chore(server): MySQL 이관 스크립트·수동 마이그레이션 SQL·구 LoRA 지시문 삭제 (테스트 960→947: test_migrate_mysql 13개 동반 삭제)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: 파이썬 죽은 코드 제거 (vulture 검증 완료 목록)

정찰 결과(vulture --min-confidence 60 + Grep 참조 검증). **아래 목록만** 손댄다. FastAPI 라우트·WS 핸들러·`audio_store.log_message`(http.server 오버라이드)·`row_factory`·`ASR_REPOS`(registry 정합 가드의 원천)·`update/manifest.sha256_bytes/save`(테스트 유틸·load/save 대칭)는 오탐 또는 의도된 유지.

**Files:**
- Modify: `Core/sql_settings.py` (fetch_server_command_settings / fetch_llm_settings / fetch_tts_settings / fetch_filter_settings 삭제 — 운영 코드 참조 0, 테스트만 사용)
- Modify: `Core/sql.py:129` (`_cursor(self, dictionary=True)` → `_cursor(self)`)
- Modify: `Core/tts_client.py:11,27-29,69` (EMOTION_KEYS/PROMPT_LANGS/REF_AUDIO_MAP 별칭 삭제)
- Modify: `Core/manager/downloads.py:160` (`is_running` 삭제 — 테스트만 사용)
- Modify: `Core/manager/update/service.py:23` (미사용 `applier` 이름 import 제거)
- Modify: `Core/process_utils.py:62` (`gone, alive` → `_, alive`)
- Test: `tests/test_sql_filter.py`, `tests/test_ws_logs.py`, `tests/test_tts_client.py`, `tests/manager/test_downloads.py`

- [ ] **Step 1: sql_settings fetch_* 4개 삭제**

`Core/sql_settings.py`에서 `def fetch_server_command_settings` ~ `def fetch_filter_settings` 본문 끝(즉 `def save_command` 직전)까지 삭제. `fetch_server_settings`는 유지(managed_process·server/app이 사용).

- [ ] **Step 2: test_sql_filter.py를 raw sqlite 조회로 전환**

파일 상단 `db` 픽스처 아래에 헬퍼 추가:

```python
def _settings_row(db) -> dict:
    """serverSettings id=1 행 — 설정 조회 메서드(fetch_llm_settings 등)는 운영 코드에서
    쓰이지 않아 삭제됐으므로 테스트는 raw sqlite로 같은 행을 읽는다."""
    db.connect()
    db.close()
    conn = sqlite3.connect(server_config.DB_PATH)
    conn.row_factory = sqlite3.Row
    try:
        row = conn.execute("SELECT * FROM serverSettings WHERE id = 1").fetchone()
        return dict(row) if row else {}
    finally:
        conn.close()
```

그리고 다음 치환:
- `test_fetch_filter_settings_returns_filter_columns` → 이름 `test_settings_row_has_no_removed_filter_columns`, 본문:
  ```python
  row = _settings_row(db)
  assert set(FILTER_COLUMNS) <= set(row)
  for col in REMOVED_FILTER_COLUMNS:
      assert col not in row, f"제거된 컬럼 {col}이 여전히 존재합니다"
  ```
- `test_fetch_llm_settings_excludes_removed_columns` → 이름 `test_settings_row_excludes_removed_llm_columns`, 본문:
  ```python
  row = _settings_row(db)
  assert "llm_tensor_parallel" not in row
  assert "llm_model_type" not in row
  assert row["context_length"] == 1024  # 스키마 기본값
  ```
- `test_fetch_tts_settings_returns_three_fields` → **삭제**.
- `test_save_command_roundtrips_settings`: `llm = db.fetch_llm_settings()` 이후 네 번의 fetch 호출을 `row = _settings_row(db)` 한 번으로 바꾸고 `llm[...]`/`char[...]`/`flt == {...}`/`tts[...]`를 `row["llm_mtp_path"]`, `row["llm_mtp_enabled"]`, `row["llm_stock_mode"]`, `row["character_name"]`, `row["filter_use_gpu"] == 1 and row["filter_gpu_index"] == 1`, `row["tts_enable"] == 2`로.
- `test_reset_settings_*`의 `llm = db.fetch_llm_settings()` → `row = _settings_row(db)`; `llm["cpu_threads"]`→`row["cpu_threads"]`, `llm["context_length"]`→`row["context_length"]`; 마지막 `db.fetch_llm_settings()["cpu_threads"] == 7` → `_settings_row(db)["cpu_threads"] == 7`.
- `faulty_cursor(self, dictionary=True)` / `real_cursor(self, dictionary)` → `faulty_cursor(self)` / `real_cursor(self)`.

`tests/test_ws_logs.py:245-246`도 `faulty_cursor(self)` / `orig_cursor(self)`로.

- [ ] **Step 3: sql.py `_cursor` 시그니처 단순화**

`Core/sql.py`의 `def _cursor(self, dictionary=True):` → `def _cursor(self):`, 독스트링의 "dictionary 인자는 MySQL 시절…" 문단 삭제.

Run: `grep -rn "_cursor(.*dictionary\|dictionary=" Core tests | grep -v pycache` → Expected: 없음.

- [ ] **Step 4: tts_client 별칭 제거**

`Core/tts_client.py`: 27~29줄(`# 감정 키·한국어 라벨 …` 주석의 "키 순서는…" 부분은 `EMOTION_LABELS` 위 주석으로 유지, `EMOTION_KEYS = …`, `PROMPT_LANGS = …` 두 줄 삭제)과 `REF_AUDIO_MAP = DEFAULT_REF_AUDIO   # 하위 호환 별칭 (구 이름)` 삭제. 11줄 import에서 `TTS_EMOTION_KEYS, TTS_PROMPT_LANGS`가 더 이상 쓰이지 않으면 제거:
Run: `grep -n "TTS_EMOTION_KEYS\|TTS_PROMPT_LANGS" Core/tts_client.py` → import 줄만 남으면 `from Core.server_config import TTS`로 축약.
`tests/test_tts_client.py`의 `test_ref_audio_map_alias_still_exists` 삭제.

- [ ] **Step 5: downloads.is_running·service applier import·process_utils gone**

- `Core/manager/downloads.py` `def is_running(self, key: str) -> bool:` 메서드 삭제; `tests/manager/test_downloads.py:126` `assert mgr.is_running("Gemma4_31b") is False` 줄 삭제.
- `Core/manager/update/service.py:23` `from Core.manager.update import applier, feed, manifest as mf` → `from Core.manager.update import feed, manifest as mf`.
- `Core/process_utils.py:62` `gone, alive = psutil.wait_procs(...)` → `_, alive = psutil.wait_procs(...)`.

- [ ] **Step 6: vulture 재실행으로 새 후보가 없는지 확인**

Run: `PY -m vulture Core openmascotai.py scripts --min-confidence 60 --exclude "__pycache__" | grep -v "manager/app.py\|server/app.py\|unused attribute\|unused function 'health'\|log_message"`
Expected: `ASR_REPOS`, `sha256_bytes`, `save`(manifest), `reader`(server/app.py 72 — `reader, writer = await` 언패킹, 유지) 정도만 남음.

- [ ] **Step 7: 테스트 → 기준선 기록**

Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -1`
Expected: `945 passed` (947 − tts 별칭 1 − tts fetch 1).

- [ ] **Step 8: 커밋**

```bash
git add Core/sql_settings.py Core/sql.py Core/tts_client.py Core/manager/downloads.py Core/manager/update/service.py Core/process_utils.py tests/test_sql_filter.py tests/test_ws_logs.py tests/test_tts_client.py tests/manager/test_downloads.py
git commit -m "refactor(server): 죽은 코드 제거 — 설정 fetch_* 4종·MySQL 호환 _cursor 인자·tts 별칭·is_running·미사용 import (테스트 947→945)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: JS 과잉 export 정리

**Files:**
- Modify: `Ui/web/js/tabs/llm/gpu.js:92,99,145,212`, `Ui/web/js/tabs/llm/model_paths.js:17`

- [ ] **Step 1: 모듈 내부에서만 쓰는 함수의 export 제거**

`gpu.js`: `export function onGpuCheckboxChanged`, `export function checkedGpuCount`, `export function gpuConfigValid`, `export function ratioText` → 각각 `function …`으로. `model_paths.js`: `export function sepIndex` → `function sepIndex`.

- [ ] **Step 2: 외부 참조가 정말 없는지 확인**

Run: `grep -rn "onGpuCheckboxChanged\|checkedGpuCount\|gpuConfigValid\|ratioText\|sepIndex" Ui/web tests | grep -v "tabs/llm/gpu.js\|tabs/llm/model_paths.js"`
Expected: 없음.

- [ ] **Step 3: 정적 테스트·커밋**

Run: `PY -m pytest -q -p no:cacheprovider tests/test_web_ui_static.py` → Expected: 전부 통과.

```bash
git add Ui/web/js/tabs/llm/gpu.js Ui/web/js/tabs/llm/model_paths.js
git commit -m "refactor(server): LLM 탭 JS 내부 전용 함수 export 제거

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

# Phase 1-B — 재배치

### Task 4: import 치환 스크립트 준비

**Files:**
- Create: `<scratchpad>/move_core.py` (리포에 넣지 않는다)

- [ ] **Step 1: 스크립트 작성**

```python
"""Core 평면 모듈 → 하위 패키지 이동 + 전 리포 참조 치환.
사용: PY move_core.py <group>   (group ∈ db, runtime, hardware, ai, server)
cwd = OpenMascotAI_Server. git mv 후 *.py/*.md/*.txt/*.ps1 안의
  - `Core.<mod>` (import/문자열/주석)  → `Core.<pkg>.<mod>`
  - `from Core import <mod>`            → `from Core.<pkg> import <mod>`
  - `Core/<mod>.py` (경로 표기)          → `Core/<pkg>/<mod>.py`
  - 이동 파일 헤더 `# Core/<mod>.py`     → `# Core/<pkg>/<mod>.py`
"""
import os, re, subprocess, sys

GROUPS = {
    "db": ("db", ["sql", "sql_schema", "sql_settings"]),
    "runtime": ("runtime", ["server_config", "process_utils", "runtime_control",
                             "essential_check", "failure_diagnosis"]),
    "hardware": ("hardware", ["gpu_info", "vram_usage"]),
    "ai": ("ai", ["llm_handler", "memory", "rag_search", "intent_router", "emotion_analyzer",
                  "onnx_classifier", "onnx_device", "tts_client", "asr"]),
    "server": ("server", ["frame_gate"]),
}
SCAN_DIRS = ["Core", "tests", "scripts", "docs/superpowers/specs/2026-08-21-server-cleanup-optimization-v2-design.md"]
SCAN_FILES = ["openmascotai.py", "README.md", "CLAUDE.md", "requirements.txt", ".gitignore",
              "../scripts/package-release.ps1", "../README.md"]
EXTS = (".py", ".md", ".txt", ".ps1", ".gitignore")

def files():
    for d in SCAN_DIRS:
        if os.path.isfile(d):
            yield d; continue
        for root, dirs, names in os.walk(d):
            dirs[:] = [x for x in dirs if x != "__pycache__"]
            for n in names:
                if n.endswith(EXTS) or n == ".gitignore":
                    yield os.path.join(root, n)
    for f in SCAN_FILES:
        if os.path.isfile(f):
            yield f

def main(group):
    pkg, mods = GROUPS[group]
    pkg_dir = os.path.join("Core", pkg)
    os.makedirs(pkg_dir, exist_ok=True)
    init = os.path.join(pkg_dir, "__init__.py")
    if not os.path.exists(init):
        open(init, "w", encoding="utf-8").write("")
    for m in mods:
        src, dst = f"Core/{m}.py", f"Core/{pkg}/{m}.py"
        if os.path.exists(src):
            subprocess.check_call(["git", "mv", src, dst])
    pats = []
    for m in mods:
        pats.append((re.compile(rf"\bCore\.{m}\b"), f"Core.{pkg}.{m}"))
        pats.append((re.compile(rf"\bfrom Core import {m}\b"), f"from Core.{pkg} import {m}"))
        pats.append((re.compile(rf"\bCore/{m}\.py\b"), f"Core/{pkg}/{m}.py"))
    changed = []
    for path in files():
        try:
            text = open(path, encoding="utf-8").read()
        except UnicodeDecodeError:
            continue
        new = text
        for rx, rep in pats:
            new = rx.sub(rep, new)
        if new != text:
            open(path, "w", encoding="utf-8", newline="").write(new)
            changed.append(path)
    print("\n".join(changed))

if __name__ == "__main__":
    main(sys.argv[1])
```

주의: `\bCore\.sql\b`는 `Core.sql_schema`와 매칭되지 않는다(`_`는 단어 문자). `Core.server_config` 치환은 `Core.server.`(패키지)에 영향 없음. 파일 쓰기는 `newline=""`로 원본 줄바꿈 보존.

- [ ] **Step 2: 드라이런 검증 (치환 대상 수 확인)**

Run: `grep -rlE "\bCore\.(sql|sql_schema|sql_settings)\b|from Core import (sql|sql_schema|sql_settings)\b" Core tests scripts openmascotai.py README.md | grep -v pycache | wc -l`
Expected: 20 내외(정찰: sql 13 + sql_schema 7 + sql_settings 3 파일, 중복 포함).

---

### Task 5: `Core/db/` — sql · sql_schema · sql_settings

**Files:**
- Move: `Core/sql.py`→`Core/db/sql.py`, `Core/sql_schema.py`→`Core/db/sql_schema.py`, `Core/sql_settings.py`→`Core/db/sql_settings.py`
- Create: `Core/db/__init__.py`
- Modify: 참조 전부(스크립트)

- [ ] **Step 1: 이동+치환**

Run: `PY <scratchpad>/move_core.py db`
Expected: 변경 파일 목록 출력 (Core/server/*, Core/manager/*, Core/llm_handler.py, Core/memory.py, Core/server_config.py(지연 import 주석), tests/* 등).

- [ ] **Step 2: `Core/db/__init__.py` 헤더**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/db/
# SQLite 접근 계층 — 연결·쿼리(sql), 스키마 명세·자동 등록(sql_schema), 설정 저장(sql_settings).
# ──────────────────────────────────────────────────────────────────────────────
```

- [ ] **Step 3: 잔여 참조 0 확인**

Run: `grep -rnE "\bCore\.(sql|sql_schema|sql_settings)\b|from Core import (sql|sql_schema|sql_settings)\b|Core/(sql|sql_schema|sql_settings)\.py" Core tests scripts openmascotai.py README.md CLAUDE.md | grep -v "pycache\|Core\.db\.\|Core/db/"`
Expected: 없음.

- [ ] **Step 4: 테스트**

Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -1` → Expected: `945 passed`.

- [ ] **Step 5: 커밋**

```bash
git add -A Core/db Core tests scripts openmascotai.py README.md
git commit -m "refactor(server): Core/db/ — sql·sql_schema·sql_settings 패키지화 (import 직접 치환, 쉼 없음)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
(주의: `git add -A Core tests …`는 서버 디렉터리 내부 경로라 클라이언트 변경과 무관.)

---

### Task 6: `Core/runtime/` — server_config · process_utils · runtime_control · essential_check · failure_diagnosis

**Files:**
- Move: 5개 → `Core/runtime/`
- Create: `Core/runtime/__init__.py`

- [ ] **Step 1: 이동+치환**

Run: `PY <scratchpad>/move_core.py runtime`

- [ ] **Step 2: `__init__.py` 헤더**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/
# 프로세스 수명 공통 — 전역 설정(server_config), 포트/프로세스 유틸, 재시작 제어,
# 기동 시 필수 파일 점검(essential_check), 자식 프로세스 출력 진단(failure_diagnosis).
# ──────────────────────────────────────────────────────────────────────────────
```

- [ ] **Step 3: server_config 상대 경로 한 단계 보정 (정찰 확인: runtime 그룹 중 `__file__`을 쓰는 파일은 server_config.py뿐)**

`Core/runtime/server_config.py` 17·22·28·33줄의 `os.path.join(os.path.dirname(__file__), "..", …)` 4곳을 `os.path.join(os.path.dirname(__file__), "..", "..", …)`로. 같은 이유로 `tests/test_server_config.py:465`의 `os.path.join(os.path.dirname(server_config.__file__), "..", "Lib")` → `"..", "..", "Lib"`. 검증:
Run: `PY -c "import Core.runtime.server_config as c, os; print(c.DB_PATH); assert c.DB_PATH.endswith(os.path.join('OpenMascotAI_Server','data','lucia.db')), c.DB_PATH; print(c.LIB_DIR)"`
Expected: `…\OpenMascotAI_Server\data\lucia.db` / `…\OpenMascotAI_Server\Lib`.

- [ ] **Step 4: 잔여 참조 0 확인 + 테스트**

Run: `grep -rnE "\bCore\.(server_config|process_utils|runtime_control|essential_check|failure_diagnosis)\b|from Core import (essential_check|process_utils)\b" Core tests scripts openmascotai.py README.md | grep -v "pycache\|Core\.runtime\."` → Expected: 없음.
Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -1` → Expected: `945 passed`. (`tests/conftest.py`의 `import Core.server_config` 치환됐는지 확인.)

- [ ] **Step 5: 커밋**

```bash
git add -A Core tests scripts openmascotai.py README.md requirements.txt
git commit -m "refactor(server): Core/runtime/ — server_config·process_utils·runtime_control·essential_check·failure_diagnosis 패키지화

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 7: `Core/hardware/` — gpu_info · vram_usage

- [ ] **Step 1:** `PY <scratchpad>/move_core.py hardware`
- [ ] **Step 2:** `Core/hardware/__init__.py` 헤더: `# Core/hardware/` / `# GPU 열거·총 VRAM(Vulkan, gpu_info)과 사용량(PDH/NVML/sysfs, vram_usage).`
- [ ] **Step 3:** (정찰 확인: gpu_info/vram_usage는 `__file__` 상대 경로를 쓰지 않는다 — 보정 없음.)
- [ ] **Step 4:** 잔여 확인 `grep -rnE "\bCore\.(gpu_info|vram_usage)\b|from Core import (gpu_info|vram_usage)\b" Core tests … | grep -v "Core\.hardware\."` → 없음. `requirements.txt:41` 주석이 `Core/hardware/vram_usage.py`로 바뀌었는지 확인.
- [ ] **Step 5:** 테스트 945 → 커밋 `refactor(server): Core/hardware/ — gpu_info·vram_usage 패키지화`.

---

### Task 8: `Core/ai/` — llm_handler · memory · rag_search · intent_router · emotion_analyzer · onnx_classifier · onnx_device · tts_client · asr

- [ ] **Step 1:** `PY <scratchpad>/move_core.py ai`
- [ ] **Step 2:** `Core/ai/__init__.py` 헤더: `# Core/ai/` / `# 추론 어댑터 — LLM(llama-server)·대화 기억·RAG·검색분류·감정분석·ONNX 공용·TTS·ASR.`
- [ ] **Step 3:** 상대 경로 보정(정찰 확인: ai 그룹 중 `__file__`은 tts_client.py 25줄뿐): `PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))` → `os.path.join(os.path.dirname(__file__), "..", "..")`. 검증: `PY -c "import Core.ai.tts_client as t, os; assert os.path.basename(t.PROJECT_ROOT)=='OpenMascotAI_Server', t.PROJECT_ROOT"`.
- [ ] **Step 4:** 잔여 확인(9개 모듈명) + `tests/manual_summary_check.py`·`tests/manual_observe_schema_check.py` 주석까지 치환됐는지 확인.
- [ ] **Step 5:** 테스트 945 → 커밋 `refactor(server): Core/ai/ — LLM·RAG·감정·TTS·ASR 어댑터 패키지화`.

---

### Task 9: `frame_gate` → `Core/server/frame_gate.py`

- [ ] **Step 1:** `PY <scratchpad>/move_core.py server` (그룹 server = frame_gate만)
- [ ] **Step 2:** 잔여 확인 `grep -rn "Core\.frame_gate\|Core/frame_gate" Core tests | grep -v "Core\.server\.frame_gate\|Core/server/frame_gate"` → 없음.
- [ ] **Step 3:** 테스트 945 → 커밋 `refactor(server): frame_gate를 Core/server/로 (관찰 파이프라인 전용)`.

---

### Task 10: tests 하위 폴더 정리

**Files:**
- Move: 루트 `tests/test_*.py` → `tests/{db,ai,hardware,runtime,server,manager}/` (아래 매핑), 각 폴더 `__init__.py` 생성(`tests/manager/__init__.py` 관례 — 파일명 충돌 방지)
- Keep: `tests/conftest.py`, `tests/manual_*.py`, 스크립트·패키징·요구사항 테스트는 `tests/` 루트 유지

매핑:
| 대상 폴더 | 파일 |
|---|---|
| `tests/db/` | test_sql_filter, test_sql_register, test_db_isolation, test_memory |
| `tests/ai/` | test_llm_handler, test_rag_search, test_intent_router, test_emotion_analyzer, test_onnx_classifier, test_onnx_device, test_tts_client, test_tts_decoder_cpu, test_tts_gpu_pin, test_asr_core, test_asr_config, test_asr_registry, test_mmproj, test_model_autoselect, test_gpu_config, test_server_args |
| `tests/hardware/` | test_vram_info, test_vram_usage |
| `tests/runtime/` | test_server_config, test_process_utils, test_essential_check, test_failure_diagnosis, test_port_wiring, test_version |
| `tests/server/` | test_ws_observe, test_ws_logs, test_server_logging, test_audio_cleanup, test_frame_gate, test_asr_endpoint, test_asr_launch |
| `tests/` 루트 유지 | test_openmascotai, test_repackage_gptsovits, test_requirements_onnx, test_requirements_server, test_setup_env, test_llamacpp_binaries, test_llamacpp_releases, test_model_registrys, test_web_ui_static |

(`test_llamacpp_*`·`test_model_registrys`는 `Core/LlamaCpp`·`manager/registry` 대상이라 루트 유지; `test_asr_launch`는 supervisor 기동 테스트지만 `Core/server/app`의 asr 엔드포인트와 묶여 있어 server로.)

- [ ] **Step 1: 폴더·__init__ 생성 후 git mv**

```bash
for d in db ai hardware runtime server; do mkdir -p tests/$d; touch tests/$d/__init__.py; done
git mv tests/test_sql_filter.py tests/test_sql_register.py tests/test_db_isolation.py tests/test_memory.py tests/db/
git mv tests/test_llm_handler.py tests/test_rag_search.py tests/test_intent_router.py tests/test_emotion_analyzer.py tests/test_onnx_classifier.py tests/test_onnx_device.py tests/test_tts_client.py tests/test_tts_decoder_cpu.py tests/test_tts_gpu_pin.py tests/test_asr_core.py tests/test_asr_config.py tests/test_asr_registry.py tests/test_mmproj.py tests/test_model_autoselect.py tests/test_gpu_config.py tests/test_server_args.py tests/ai/
git mv tests/test_vram_info.py tests/test_vram_usage.py tests/hardware/
git mv tests/test_server_config.py tests/test_process_utils.py tests/test_essential_check.py tests/test_failure_diagnosis.py tests/test_port_wiring.py tests/test_version.py tests/runtime/
git mv tests/test_ws_observe.py tests/test_ws_logs.py tests/test_server_logging.py tests/test_audio_cleanup.py tests/test_frame_gate.py tests/test_asr_endpoint.py tests/test_asr_launch.py tests/server/
git add tests/*/__init__.py
```

- [ ] **Step 2: 파일 내부 상대 경로 보정 (정찰 확인: 이동 대상 중 `__file__`로 경로를 만드는 것은 `test_ws_observe.py:212` 하나)**

`tests/server/test_ws_observe.py:212` `project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))` → `os.path.join(os.path.dirname(__file__), "..", "..")`. (`test_server_config.py:465`는 Task 6에서 이미 보정.) 확인: `grep -rn "__file__" tests/db tests/ai tests/hardware tests/runtime tests/server` → 위 한 곳뿐.

- [ ] **Step 3: 테스트 (수집 수 동일)**

Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -1` → Expected: `945 passed`.

- [ ] **Step 4: 커밋**

```bash
git add -A tests
git commit -m "test(server): tests/를 Core 패키지 구조(db·ai·hardware·runtime·server)대로 하위 폴더 정리

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 11: README·CLAUDE.md 구조 절 갱신

**Files:**
- Modify: `README.md` `## 📂 프로젝트 구조` 절, `CLAUDE.md`

- [ ] **Step 1: README 구조 트리 교체**

`README.md`의 코드블록에서 `├── Core/` 하위를 다음으로 교체(나머지 Lib/Models/data/Ui/scripts/tests 줄은 유지, `scripts/` 줄의 예시는 `setup_env.py, repackage_gptsovits.py, apply_update.py`로):

```
├── Core/                  # 핵심 로직 (AI, DB, 통신)
│   ├── manager/             # 관리 서버 (FastAPI) — 프로세스 감독·다운로드·자체 업데이트·이벤트/로그 버스
│   │   ├── app.py / routes/     # 앱 조립·WS / 도메인별 REST 라우터 (system·config·db·downloads·update)
│   │   ├── supervisor.py        # 자식 프로세스 생명주기 (헬스: supervisor_health.py, 기동: supervisor_launch.py)
│   │   ├── downloads.py         # 다운로드 관리자 (잡: download_jobs.py, HTTP: download_http.py)
│   │   └── db_service.py        # 관리 앱 DB 작업 (백업·복원: db_backup.py)
│   ├── server/              # 메인 서버 (FastAPI WebSocket) — app·handlers/(op별)·audio_store·connection·frame_gate
│   ├── ai/                  # 추론 어댑터 — llm_handler(+llm_prompts)·memory·rag_search·intent_router·emotion_analyzer·tts_client·asr·onnx_*
│   ├── db/                  # SQLite — sql(연결/쿼리)·sql_schema(명세/자동 등록)·sql_settings(설정 저장)
│   ├── hardware/            # gpu_info(Vulkan 열거·총 VRAM)·vram_usage(PDH/NVML/sysfs)
│   ├── runtime/             # server_config(전역 설정)·process_utils·runtime_control·essential_check·failure_diagnosis
│   ├── LlamaCpp/            # llama.cpp 바이너리 스캔/자동 해제/서버 인자 (binaries.py 등)
│   └── __version__.py       # 서버 버전 원천
```

(routes/·handlers/·llm_prompts·download_http·db_backup는 Task 12~16에서 생긴다 — 이 태스크에서는 **현재 존재하는 항목만** 적고, 분할 태스크가 끝날 때 해당 줄을 추가한다. 즉 지금은 `app.py / routes/`→`app.py`, `download_jobs.py, HTTP: download_http.py`→`download_jobs.py`, `db_backup.py` 괄호 제거, `handlers/(op별)`→`handlers`, `(+llm_prompts)` 제거.)

- [ ] **Step 2: CLAUDE.md 갱신**

`CLAUDE.md` 2번 항목 뒤에 추가:
```
3. Core/ 하위는 역할별 패키지다 — db(SQLite), ai(추론 어댑터), hardware(GPU), runtime(설정·프로세스·기동 점검), server(메인 WS 서버), manager(관리 서버), LlamaCpp. 새 모듈은 해당 패키지에 두고, 최상위 Core/에는 __version__.py만 남긴다.
```

- [ ] **Step 3: 커밋**

```bash
git add README.md CLAUDE.md
git commit -m "docs(server): 프로젝트 구조 절·CLAUDE.md를 Core 패키지 구조로 갱신

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

# Phase 1-C — 대형 파일 분할

### Task 12: `Core/manager/app.py` → 도메인별 `routes/` + `context.py`

**Files:**
- Create: `Core/manager/context.py`, `Core/manager/routes/__init__.py`, `Core/manager/routes/system.py`, `Core/manager/routes/config.py`, `Core/manager/routes/db.py`, `Core/manager/routes/downloads.py`, `Core/manager/routes/update.py`
- Modify: `Core/manager/app.py` (라우트 블록 제거, include_router)
- Test: 기존 `tests/manager/test_manager_app.py` 그대로 통과해야 함 (TestClient가 create_app 사용)

- [ ] **Step 0: 분할 전 경로 목록 저장**

Run: `PY -c "from Core.manager.app import create_app; app=create_app(run_startup_checks=False); print(sorted((r.path, tuple(sorted(getattr(r,'methods',[]) or []))) for r in app.routes))" > <scratchpad>/routes_before.txt`

- [ ] **Step 1: `Core/manager/context.py`**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/context.py
# 관리 서버 라우터들이 공유하는 런타임 객체 묶음 — create_app이 만들어 각 routes 모듈의
# build_router(ctx)에 넘긴다. 라우터는 이 객체만 보고 FastAPI 앱에는 의존하지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
from dataclasses import dataclass
from typing import Awaitable, Callable

from Core.manager.downloads import DownloadManager
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor
from Core.manager.update.service import UpdateService


@dataclass
class ManagerContext:
    bus: EventBus
    supervisor: Supervisor
    downloads: DownloadManager
    update_service: UpdateService
    shutdown_event: threading.Event
    fire: Callable[[Awaitable, str], asyncio.Task]   # 응답을 붙잡지 않는 백그라운드 실행 (app._fire)
    gpu_payload: Callable[[list], dict]               # GPU 목록 + 실패 사유 (app._gpu_payload)
```

- [ ] **Step 2: `Core/manager/routes/__init__.py`**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/
# 관리 서버 REST 라우터 — 도메인별 모듈(system·config·db·downloads·update)이
# build_router(ctx) -> APIRouter 를 제공한다. 경로·응답 형태는 분할 전과 동일.
# ──────────────────────────────────────────────────────────────────────────────
from Core.manager.routes import config, db, downloads, system, update  # noqa: F401

ALL_BUILDERS = (system.build_router, config.build_router, db.build_router,
                downloads.build_router, update.build_router)
```

- [ ] **Step 3: `routes/system.py`** — `/api/state`, `/api/server/{start,stop,restart}`, `/api/browse`, `/api/models/autoselect`, `/api/shutdown`

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/system.py
# 상태 조회·서버 제어·파일 선택기·자동 선택·종료 (Core/manager/app.py에서 분리).
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform

from fastapi import APIRouter, HTTPException

import Core.hardware.gpu_info as gpu_info
from Core.__version__ import __version__
from Core.manager import browse
from Core.manager.context import ManagerContext

logger = logging.getLogger("system")


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()
    supervisor, downloads, update_service = ctx.supervisor, ctx.downloads, ctx.update_service

    # ── 상태 / 서버 제어 ─────────────────────────────────────────
    @router.get("/api/state")
    async def get_state():
        … (app.py의 get_state 본문 그대로, `_gpu_payload(infos)` → `ctx.gpu_payload(infos)`)

    @router.post("/api/server/start")
    async def server_start():
        ctx.fire(supervisor.start(), "서버 시작")
        return {"ok": True}
    … (stop/restart 동일, `_fire` → `ctx.fire`)

    # ── 파일 선택기 / 자동 선택 ──────────────────────────────────
    @router.get("/api/browse") … (본문 그대로)
    @router.post("/api/models/autoselect") … (본문 그대로)

    # ── 종료 ────────────────────────────────────────────────────
    @router.post("/api/shutdown")
    async def api_shutdown():
        … (본문 그대로, `shutdown_event` → `ctx.shutdown_event`)

    return router
```
(“…”는 app.py의 해당 라우트 본문을 **그대로 옮긴다**는 뜻 — 주석 포함. 함수 이름도 유지해 로그/문서 검색성 보존.)

- [ ] **Step 4: `routes/config.py`** — `/api/config` GET/PUT, `/api/tts/ref-audio/defaults`, `/api/rag/test`

imports: `asyncio, logging, fastapi.APIRouter/HTTPException, Core.hardware.gpu_info, Core.runtime.server_config, Core.manager.config_service/db_service, ManagerContext`. `put_config`의 `_fire(supervisor.restart(), …)` → `ctx.fire(...)`. `rag_test` 내부의 `from Core import rag_search` → `from Core.ai import rag_search`(지연 import 유지), `tts_ref_audio_defaults`의 `from Core import tts_client` → `from Core.ai import tts_client`.

- [ ] **Step 5: `routes/db.py`** — `/api/db/status`, `clear-logs`, `reset-settings`, `browse/*`, `export`, `import`

imports: `asyncio, os, APIRouter, UploadFile, FileResponse, starlette.background.BackgroundTask, db_service, ManagerContext`. `db_reset_settings`의 `_fire` → `ctx.fire`, `db_import`의 `supervisor.snapshot()` → `ctx.supervisor.snapshot()`.

- [ ] **Step 6: `routes/downloads.py`** — `/api/downloads/{key}/start|cancel`, `/api/downloads/essentials` + `_require_job`

imports: `asyncio, logging, APIRouter, HTTPException, ManagerContext`. `logger = logging.getLogger("system")` (기존 메시지 `[다운로드] 일괄: '{key}' 시작` 로거 이름 유지).

- [ ] **Step 7: `routes/update.py`** — `/api/update/check|apply|last-log`

imports: `asyncio, APIRouter, HTTPException, ManagerContext`.

- [ ] **Step 8: `app.py` 정리**

- `create_app` 내부에서 라우트 정의 블록(`# ── 상태 / 서버 제어` 부터 `# ── 종료` 블록 끝까지)을 삭제하고, `app.state.*` 설정 직후에:
  ```python
  ctx = ManagerContext(bus=bus, supervisor=supervisor, downloads=downloads,
                       update_service=update_service, shutdown_event=shutdown_event,
                       fire=_fire, gpu_payload=_gpu_payload)
  for build in routes.ALL_BUILDERS:
      app.include_router(build(ctx))
  ```
- import 추가: `from Core.manager import routes`, `from Core.manager.context import ManagerContext`; 더 이상 쓰지 않는 import(`platform`, `HTTPException`, `UploadFile`, `FileResponse`, `BackgroundTask`, `browse`, `config_service`, `db_service`, `__version__`, `gpu_info`?)는 `PY -m pyflakes Core/manager/app.py`(없으면 `PY -m pip install -q pyflakes`)로 확인 후 제거. `gpu_info`는 `_gpu_loop`/`_gpu_payload`가 쓰므로 유지.
- 미들웨어 `guard_origin`, `ws_endpoint`, 정적 마운트는 app.py에 남는다(라우터가 아님).

- [ ] **Step 9: 경로 목록 불변 확인**

Run: `PY -c "from Core.manager.app import create_app; app=create_app(run_startup_checks=False); print(sorted((r.path, tuple(sorted(getattr(r,'methods',[]) or []))) for r in app.routes))" > <scratchpad>/routes_after.txt`
Run: `diff <scratchpad>/routes_before.txt <scratchpad>/routes_after.txt` → Expected: 차이 없음.

- [ ] **Step 10: 테스트·커밋**

Run: `PY -m pytest -q -p no:cacheprovider 2>&1 | tail -1` → `945 passed`.
```bash
git add Core/manager/app.py Core/manager/context.py Core/manager/routes
git commit -m "refactor(server): 관리 서버 REST 라우트를 도메인별 routes/로 분할 (app.py는 조립·WS·정적 서빙만)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
README 구조 절의 manager 줄을 `app.py / routes/ …`로 갱신(같은 커밋).

---

### Task 13: `download_jobs.py` → HTTP 헬퍼 `download_http.py` 분리

**Files:**
- Create: `Core/manager/download_http.py` (REQUEST_TIMEOUT, HF_API_TIMEOUT, HfApi, hf_hub_url, http_get_stream, _close_quietly → `close_quietly`로 공개)
- Modify: `Core/manager/download_jobs.py` (위 항목을 import로 대체 — **모듈 전역 이름은 그대로 유지**: 테스트가 `jobs.http_get_stream`/`jobs.HfApi`/`jobs.hf_hub_url`/`jobs.HF_API_TIMEOUT`을 monkeypatch/참조한다)

- [ ] **Step 1: 새 파일 작성** — 헤더 + `download_jobs.py` 24~128줄(`logger`, 상수 4개 중 `REQUEST_TIMEOUT`·`HF_API_TIMEOUT`, `HfApi`, `hf_hub_url`, `http_get_stream`, `_close_quietly`)을 그대로 옮기고 `_close_quietly`를 `close_quietly`로 개명. `REPORT_INTERVAL`·`CHUNK_SIZE`는 잡 전용이므로 download_jobs에 남긴다. 로거 이름은 `"system.manager.download_http"`.

- [ ] **Step 2: download_jobs.py 상단을 import로 교체**

```python
from Core.manager.download_http import (  # noqa: F401 — 잡 클래스가 모듈 전역으로 참조하고,
    HF_API_TIMEOUT, REQUEST_TIMEOUT, HfApi, hf_hub_url, http_get_stream,  # 테스트가 이 이름을 패치한다
    close_quietly,
)
```
본문의 `_close_quietly(` → `close_quietly(` 전부 치환.

- [ ] **Step 3: 테스트·커밋**

Run: `PY -m pytest -q -p no:cacheprovider tests/manager 2>&1 | tail -1` 후 전체 → `945 passed`.
```bash
git add Core/manager/download_http.py Core/manager/download_jobs.py
git commit -m "refactor(server): 다운로드 HTTP 헬퍼(httpx 스트림·HF 지연 import)를 download_http.py로 분리

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 14: `db_service.py` → 백업·복원 `db_backup.py` 분리

**Files:**
- Create: `Core/manager/db_backup.py` — `_REQUIRED_TABLES`, `_remove_quiet`, `export_snapshot`, `_import_fail`, `_validate_upload`, `_pre_restore_backup`, `_replace_db`, `_cleanup_wal_leftovers`, `_reensure_schema`, `import_db` (db_service.py 60~289줄 그대로). imports: `logging, os, sqlite3, uuid, datetime.datetime, Core.runtime.server_config`. 로거 `"system.manager.db"`(기존 이름 유지 — 로그 문자열 계약).
- Modify: `Core/manager/db_service.py` — 해당 블록 삭제 후 `from Core.manager.db_backup import export_snapshot, import_db  # noqa: F401 — 라우트·테스트가 db_service 경유로 호출` 추가. (이 재export는 "관리 DB 작업의 퍼사드"라는 db_service의 역할이며, 이동 쉼이 아니다.)

- [ ] **Step 1: 이동**. `_reensure_schema`의 지연 import `from Core.db.sql_schema import ensure_schema`, `import_db`의 `from Core.db.sql import invalidate_schema_cache`도 함께 옮긴다.
- [ ] **Step 2:** `tests/manager/test_db_service.py`는 `db_service.import_db`/`export_snapshot`을 그대로 호출하므로 변경 없음. `monkeypatch.setattr(db_service.os, …)`류가 있으면 `os` 모듈 객체 패치라 그대로 동작.
- [ ] **Step 3:** 테스트 `945 passed` → 커밋 `refactor(server): DB 백업·복원(export/import)을 db_backup.py로 분리`.

---

### Task 15: `Core/server/handlers.py` → `handlers/` 패키지 (common·observe·notification·chat·logs)

**Files:**
- Create: `Core/server/handlers/__init__.py`, `common.py`, `observe.py`, `notification.py`, `chat.py`, `logs.py`
- Delete: `Core/server/handlers.py`
- Modify: `Core/server/app.py:43-46` import (경로 동일 `from Core.server.handlers import …` — 패키지가 같은 이름을 재export하므로 변경 불필요)
- Test: `tests/server/test_ws_observe.py`, `tests/server/test_server_logging.py`, `tests/server/test_ws_logs.py`, `tests/db/test_db_isolation.py` — 모듈 전역 패치 대상 변경

- [ ] **Step 1: `handlers/common.py`**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/common.py
# op 핸들러 공용 — 오류 응답, 대화 로그 기록, 임시 이미지 정리.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os

from fastapi import WebSocket

from Core.db.sql import DatabaseManager

logger = logging.getLogger("server.handlers")


async def ws_error(ws: WebSocket, message: str, code: int = 500):
    (기존 본문 그대로)


async def record_log(user: str, assistant: str, emotion: str,
                     user_time=None, assistant_time=None):
    (기존 _record_log 본문 그대로)


def cleanup_temp_images(paths: list):
    (기존 _cleanup_temp_images 본문 그대로)
```

- [ ] **Step 2: `handlers/observe.py`** — `handle_observe` 본문 그대로. imports:
```python
import asyncio, json, logging, os, re
from collections import deque
from datetime import datetime
from fastapi import WebSocket
import Core.runtime.server_config as server_config
from Core.ai.emotion_analyzer import analyze_emotion
from Core.ai.llm_handler import generate_llm_response, InputTypeValue
from Core.ai.tts_client import text_to_speech
from Core.server.audio_store import TEMP_IMAGE_PATH, store_wav
from Core.server.connection import client_states
from Core.server.frame_gate import compute_dhash, hamming_distance
from Core.server.handlers.common import cleanup_temp_images, record_log
logger = logging.getLogger("server.handlers")
```
본문 내 `_record_log(`→`record_log(`, `_cleanup_temp_images(`→`cleanup_temp_images(`.

- [ ] **Step 3: `handlers/notification.py`** — `handle_notification` 그대로. imports: asyncio, logging, os, re, datetime, WebSocket, server_config, analyze_emotion, generate_llm_response/InputTypeValue, text_to_speech, TEMP_IMAGE_PATH/store_wav, common(cleanup_temp_images, record_log).

- [ ] **Step 4: `handlers/chat.py`** — `handle_chat` + `handle_feedback` 그대로. imports: asyncio, logging, os, re, threading, WebSocket, `import Core.ai.llm_handler as llm_handler`, `import Core.ai.memory as memory`, server_config, analyze_emotion, generate_llm_response/InputTypeValue, text_to_speech, TEMP_IMAGE_PATH/store_wav, `from Core.db.sql import DatabaseManager`, common(ws_error, record_log, cleanup_temp_images).

- [ ] **Step 5: `handlers/logs.py`** — `_echo_request_id`, `_to_page_int`, `handle_log_query`, `handle_log_delete`, `handle_log_delete_all` + 블록 주석 그대로. imports: asyncio, logging, WebSocket, DatabaseManager.

- [ ] **Step 6: `handlers/__init__.py`**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/server/handlers/
# WebSocket op 핸들러 패키지 — op별 모듈(observe / notification / chat / logs)의 공개
# 함수를 한 이름공간으로 모은다. Core/server/app.py는 여기서만 import한다.
# 무거운 LLM/TTS/DB 호출은 각 모듈이 asyncio.to_thread로 이벤트 루프 밖에서 실행한다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.connection import client_states  # noqa: F401 — 관찰 상태 저장소 (테스트·진단 공용)
from Core.server.handlers.common import ws_error  # noqa: F401
from Core.server.handlers.observe import handle_observe  # noqa: F401
from Core.server.handlers.notification import handle_notification  # noqa: F401
from Core.server.handlers.chat import handle_chat, handle_feedback  # noqa: F401
from Core.server.handlers.logs import (  # noqa: F401
    handle_log_query, handle_log_delete, handle_log_delete_all,
)
```
`git rm Core/server/handlers.py`.

- [ ] **Step 7: 테스트 패치 대상 이동 (스크립트)**

`<scratchpad>/retarget_handler_tests.py`:
```python
import re
# (파일, 함수명→모듈) — 함수 밖(모듈 수준)은 default 사용
RULES = {
  "tests/server/test_ws_observe.py":   ({}, "observe"),
  "tests/db/test_db_isolation.py":     ({}, "observe"),
  "tests/server/test_ws_logs.py":      ({}, "logs"),
  "tests/server/test_server_logging.py": ({
      "chat_env": "chat", "observe_env": "observe",
      "test_observe_speak_writes_background_event": "observe",
      "test_observe_silent_writes_nothing": "observe",
      "test_notification_writes_background_event": "notification",
      "test_feedback_updates_log": "chat",
      "test_feedback_update_failure_does_not_block_reply": "chat",
  }, "chat"),
}
NAMES = r"(TEMP_IMAGE_PATH|analyze_emotion|generate_llm_response|text_to_speech)"
for path, (by_func, default) in RULES.items():
    out, cur = [], None
    for line in open(path, encoding="utf-8"):
        m = re.match(r"(?:async )?def (\w+)\(", line)
        if m: cur = m.group(1)
        mod = by_func.get(cur, default)
        line = re.sub(rf'setattr\(handlers, "{NAMES}"', rf'setattr(handlers.{mod}, "\1"', line)
        line = line.replace("handlers.DatabaseManager", f"handlers.{mod}.DatabaseManager")
        line = line.replace("handlers.memory", f"handlers.{mod}.memory")
        line = line.replace("handlers.asyncio", f"handlers.{mod}.asyncio")
        line = line.replace("handlers.InputTypeValue", f"handlers.{mod}.InputTypeValue")
        out.append(line)
    open(path, "w", encoding="utf-8", newline="").write("".join(out))
```
(`test_server_logging.py`의 observe 테스트 함수명은 실행 전 `grep -n "^def test_" tests/server/test_server_logging.py`로 실제 이름을 확인해 RULES에 맞춘다.) Run: `PY <scratchpad>/retarget_handler_tests.py`.

검증: `grep -rn 'setattr(handlers, "\|handlers\.DatabaseManager\|handlers\.memory\b\|handlers\.asyncio\|handlers\.InputTypeValue' tests` → 없음.

- [ ] **Step 8: 테스트·커밋**

Run: `PY -m pytest -q -p no:cacheprovider tests/server tests/db 2>&1 | tail -1` → 전부 통과; 전체 `945 passed`.
```bash
git add Core/server/handlers Core/server/app.py tests/server tests/db
git commit -m "refactor(server): WS 핸들러를 op별 패키지(observe·notification·chat·logs)로 분할, 테스트 패치 대상 이동

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 16: `llm_handler.py` → 프롬프트 빌더 `llm_prompts.py` 분리

**Files:**
- Create: `Core/ai/llm_prompts.py` — `db_manager = DatabaseManager()`, `_build_chat_messages`, `_build_feedback_messages`, `OBSERVE_JSON_SCHEMA`, `_build_observe_messages`, `_build_notification_messages` (99~260줄 그대로). imports: `from datetime import datetime`, `pytz`, `import Core.runtime.server_config as server_config`, `from Core.ai import intent_router`, `from Core.ai.rag_search import preprocess_webrag`, `from Core.db.sql import DatabaseManager`.
- Modify: `Core/ai/llm_handler.py` — 위 블록 삭제, `from Core.ai.llm_prompts import (OBSERVE_JSON_SCHEMA, _build_chat_messages, _build_feedback_messages, _build_notification_messages, _build_observe_messages)` 추가; 더 이상 안 쓰는 import(`pytz`, `datetime`, `intent_router`, `preprocess_webrag`, `DatabaseManager`) 제거(pyflakes로 확인).
- Test: `tests/ai/test_llm_handler.py`, `tests/manual_summary_check.py`(영향 없음)

- [ ] **Step 1: 이동 후 테스트 패치 대상 변경**

`tests/ai/test_llm_handler.py` 상단에 `import Core.ai.llm_prompts as llm_prompts` 추가 후:
```bash
sed -i 's/llm_handler\.intent_router/llm_prompts.intent_router/g; s/setattr(llm_handler, "preprocess_webrag"/setattr(llm_prompts, "preprocess_webrag"/g; s/llm_handler\._build_/llm_prompts._build_/g; s/llm_handler\.OBSERVE_JSON_SCHEMA/llm_prompts.OBSERVE_JSON_SCHEMA/g; s/llm_handler\.db_manager/llm_prompts.db_manager/g' tests/ai/test_llm_handler.py
```
- [ ] **Step 2:** 테스트 `945 passed` → 커밋 `refactor(server): 프롬프트 빌더(chat/observe/notification/feedback)를 llm_prompts.py로 분리`.

---

### Task 17: `ttsfilter.js` → `ttsfilter/aux_gpu.js` + `ttsfilter/ref_audio.js`

스펙의 "tts.js + filter.js"를 실제 코드 구조에 맞춰 조정: 탭 섹션은 하나(`#tab-ttsfilter`)이고 TTS·필터 카드가 **보조 GPU 슬롯 로직을 공유**하므로, LLM 탭의 `tabs/llm/gpu.js` 선례대로 공유 로직과 참조 음성 블록을 하위 모듈로 뺀다(UI 불변).

**Files:**
- Create: `Ui/web/js/tabs/ttsfilter/aux_gpu.js` — `GPU_SLOTS`, `AUX_TTS`, `AUX_FILTER`, 상태(`gpuList/gpuError/everHadGpu`), `initGpuState(state)`, `auxSlotsHtml`, `renderAuxSlots`, `applyGpuErrorLabel`, `auxRadio`, `collectAuxGpu`, `applyAuxGpu`, `onGpuTick` (ttsfilter.js 161~176, 369~475 그대로; `usageText` import)
- Create: `Ui/web/js/tabs/ttsfilter/ref_audio.js` — `PROMPT_LANGS`, `refDefaults`, `refKeys`, `refRowHtml`, `renderRefRows`, `refLabel`, `loadRefDefaults`, `refRow`, `setRefRow`, `markRefCustom`, `resetRefRow`, `onRefBrowse`, `collectRefOverrides`, `applyRefOverrides`, `showRefWarnings`, `resetAllRefRows()` (= `refKeys.forEach(resetRefRow)`), `optionsHtml`·`setSelect` 사본(또는 공용 util로) (217~368 그대로; `api`, `appendLog`, `pickFile`, `basename`, `dirOf` import)
- Modify: `Ui/web/js/tabs/ttsfilter.js` — `import * as auxGpu from "./ttsfilter/aux_gpu.js"; import * as refAudio from "./ttsfilter/ref_audio.js";` 후 init/applyConfig/collectConfig/onSaved에서 호출로 대체
- Test: `tests/test_web_ui_static.py` — `test_ttsfilter_has_ref_audio_ui_contract`의 needle 위치 조정, 괄호 균형 테스트 목록에 새 파일 2개 추가

- [ ] **Step 1:** 새 파일 2개 작성(헤더 주석은 gpu.js 관례), ttsfilter.js 축소. `export`할 것: aux_gpu — `GPU_SLOTS, AUX_TTS, AUX_FILTER, initGpuState, auxSlotsHtml, renderAuxSlots, collectAuxGpu, applyAuxGpu, onGpuTick`; ref_audio — `renderRefRows, loadRefDefaults, resetAllRefRows, collectRefOverrides, applyRefOverrides, showRefWarnings`.
- [ ] **Step 2:** 정적 테스트 갱신:
  - `test_ttsfilter_has_ref_audio_ui_contract`: `TTS_REF_AUDIO_OVERRIDES`·`tf-ref-group`·`tf-ref-reset-all`·`export function onSaved`는 `tabs/ttsfilter.js`에서, `/api/tts/ref-audio/defaults`·`pickFile({ exts: [".wav"]`는 `tabs/ttsfilter/ref_audio.js`에서 확인하도록 분리.
  - `test_js_modules_have_balanced_brackets` 목록에 `"tabs/ttsfilter/aux_gpu.js", "tabs/ttsfilter/ref_audio.js"` 추가.
- [ ] **Step 3:** `PY -m pytest -q tests/test_web_ui_static.py` 통과 + 브라우저 수동 확인(Task 18 스모크에서 TTS/필터/RAG 탭 렌더·저장 1회) → 커밋 `refactor(server): TTS/필터 탭 JS를 보조 GPU 슬롯·참조 음성 모듈로 분리`.

---

### Task 18: Phase 1 실기동 스모크

**Files:** 없음 (검증만). 결과는 커밋하지 않는다.

- [ ] **Step 1: import·컴파일 전수**

Run: `PY -m compileall -q Core scripts openmascotai.py && PY -c "import Core.server.app, Core.manager.app, openmascotai; print('ok')"`
Expected: `ok`.

- [ ] **Step 2: 관리 서버 헤드리스 기동**

```bash
PY -c "import uvicorn; from Core.manager.app import create_app; uvicorn.run(create_app(), host='127.0.0.1', port=3990, log_level='warning')" &
sleep 5; curl -s http://127.0.0.1:3990/api/state | head -c 300; echo; curl -s http://127.0.0.1:3990/api/config | head -c 200; echo
curl -s -o /dev/null -w "%{http_code}\n" http://127.0.0.1:3990/index.html     # 200
```

- [ ] **Step 3: 서버 기동 → 채팅 1회 → 정지**

```bash
curl -s -X POST -H "Origin: http://127.0.0.1:3990" http://127.0.0.1:3990/api/server/start
for i in $(seq 1 60); do s=$(curl -s http://127.0.0.1:3990/api/state | PY -c "import sys,json; print(json.load(sys.stdin)['status']['overall'])"); echo "$s"; [ "$s" = "running" ] && break; sleep 5; done
PY - <<'EOF'
import asyncio, json, websockets   # uvicorn[standard]에 포함. 없으면 PY -m pip install websockets
async def main():
    async with websockets.connect("ws://127.0.0.1:3545/ws?client_id=smoke", open_timeout=130) as ws:
        await ws.send(json.dumps({"op":"chat","data":{"text":"안녕, 간단히 인사해줘","user_name":"스모크"}}))
        while True:
            msg = json.loads(await asyncio.wait_for(ws.recv(), 120))
            print(msg.get("op"), str(msg)[:160])
            if msg.get("op") in ("chat_result","error"): break
asyncio.run(main())
EOF
curl -s -X POST -H "Origin: http://127.0.0.1:3990" http://127.0.0.1:3990/api/server/stop
curl -s -X POST -H "Origin: http://127.0.0.1:3990" http://127.0.0.1:3990/api/shutdown
```
Expected: `chat_result` 수신(llm_response 비어 있지 않음, TTS 켜져 있으면 audio_url 존재). 관리 UI는 브라우저로 `http://127.0.0.1:3990` 열어 LLM·TTS/필터·DB·업데이트 탭 렌더와 "설정 적용" 1회가 오류 없는지 눈으로 확인(콘솔 에러 0).

- [ ] **Step 4: 문제 없으면 다음 단계. 문제가 있으면 해당 분할/이동 커밋을 systematic-debugging으로 고친 뒤 재실행.**

---

# Phase 2 — 성능

### Task 19: RAG 라우터 신뢰도 임계값 (실측으로 값 확정)

**Files:**
- Modify: `Core/ai/intent_router.py` (`RAG_MIN_CONFIDENCE`, `route()` 폴백)
- Test: `tests/ai/test_intent_router.py`

- [ ] **Step 1: 임계값 실측 스크립트 (리포 밖, scratchpad)**

```python
# <scratchpad>/rag_threshold_probe.py
import Core.runtime.server_config as server_config
from Core.ai.intent_router import IntentRouter
SEARCH = ["오늘 서울 날씨 어때?", "비트코인 시세 알려줘", "최신 아이폰 출시일이 언제야", "지금 환율 얼마야",
          "손흥민 어제 경기 결과", "파이썬 3.13 새 기능 검색해줘", "이 글 요약해줘 https://example.com/a",
          "강아지 사진 보여줘", "BTS 뮤직비디오 찾아줘", "해리포터 책 추천해줘"]
CHAT = ["서버 테스트", "사람 중.", "심심해", "오늘 기분이 좋네", "안녕 루시아", "밥 먹었어?", "ㅋㅋㅋ 웃기다",
        "고마워", "졸려", "나 오늘 고양이 데려왔어! 이름은 모카야."]
r = IntentRouter(server_config.FILTER.LOCATION_ROUTER, use_gpu=False)
for name, rows in (("SEARCH", SEARCH), ("CHAT", CHAT)):
    print("==", name)
    for t in rows:
        print(f"{r.route(t)!s:60}  {t}")
```
Run: `PY <scratchpad>/rag_threshold_probe.py`
기록: CHAT 중 `chat`이 아닌 라벨로 나온 최고 점수(= 오탐 상한)와 SEARCH 중 올바른 검색 라벨의 최저 점수. **임계값 = 두 값 사이의 중간값을 소수 둘째 자리로 반올림, 범위 [0.60, 0.90]로 클램프.** 두 구간이 겹치면(오탐 점수 ≥ 정탐 최저) 정탐을 1개 이하로 잃는 가장 높은 값을 고르고, 잃는 발화를 커밋 메시지에 적는다. 판단이 안 서면 0.75.

- [ ] **Step 2: 실패하는 테스트 추가 (`tests/ai/test_intent_router.py`)**

```python
def test_route_low_confidence_search_falls_back_to_chat(monkeypatch):
    """검색 라벨이라도 신뢰도가 임계값 미만이면 chat — 오탐(0.50·0.68 실측)을 거른다."""
    monkeypatch.setattr(intent_router, "RAG_MIN_CONFIDENCE", 0.75)
    router = _bare_router([{"label": "books", "score": 0.50}, {"label": "chat", "score": 0.30}])
    result = router.route("사람 중.")
    assert result == {"label": "chat", "confidence": 0.5, "rule": "low_confidence"}


def test_route_high_confidence_search_passes(monkeypatch):
    monkeypatch.setattr(intent_router, "RAG_MIN_CONFIDENCE", 0.75)
    router = _bare_router([{"label": "news", "score": 0.91}])
    assert router.route("오늘 무슨 사건 터졌어?")["label"] == "news"


def test_route_chat_label_ignores_threshold(monkeypatch):
    """chat 라벨은 점수가 낮아도 그대로 chat (임계값은 검색 라벨에만 적용)."""
    monkeypatch.setattr(intent_router, "RAG_MIN_CONFIDENCE", 0.99)
    router = _bare_router([{"label": "chat", "score": 0.40}])
    assert router.route("심심해") == {"label": "chat", "confidence": 0.4, "rule": "model"}


def test_min_confidence_env_override(monkeypatch):
    import importlib
    monkeypatch.setenv("RAG_MIN_CONFIDENCE", "0.66")
    mod = importlib.reload(intent_router)
    try:
        assert mod.RAG_MIN_CONFIDENCE == 0.66
    finally:
        monkeypatch.delenv("RAG_MIN_CONFIDENCE")
        importlib.reload(intent_router)
```
Run: `PY -m pytest -q tests/ai/test_intent_router.py` → Expected: 새 4개 FAIL(`AttributeError: RAG_MIN_CONFIDENCE` 등).

- [ ] **Step 3: 구현**

`Core/ai/intent_router.py` `_CORE` 아래에:
```python
# 검색 라벨 채택 최소 신뢰도 — 미만이면 chat으로 폴백한다(검색 생략).
# 실측(2026-08-21): "서버 테스트"→images 0.68, "사람 중."→books 0.50 같은 오탐이 DDGS 2s +
# 프롬프트 +1.7k 토큰(pp +3.9s)을 유발했다. 값은 Lib/Search 모델로 샘플 20문장을 돌려 정했다
# (플랜 Task 19). 환경변수 RAG_MIN_CONFIDENCE로 덮어쓸 수 있다 (UI 미노출).
RAG_MIN_CONFIDENCE = float(os.environ.get("RAG_MIN_CONFIDENCE", "<Step 1 값>"))
```
`route()`의 `top = self.clf.predict(text)[0]` 뒤:
```python
        score = round(float(top["score"]), 4)
        if top["label"] != "chat" and score < RAG_MIN_CONFIDENCE:
            return {"label": "chat", "confidence": score, "rule": "low_confidence"}
        return {"label": top["label"], "confidence": score, "rule": "model"}
```
헤더 주석의 "라우팅은 모델 단독 판정 — 키워드 1차 필터는 존재하지 않는다." 뒤에 "검색 라벨은 신뢰도 임계값(RAG_MIN_CONFIDENCE)을 넘어야 채택된다." 추가.

- [ ] **Step 4:** `PY -m pytest -q tests/ai/test_intent_router.py` → 전부 PASS. 전체 → `949 passed`.
- [ ] **Step 5:** 커밋
```bash
git add Core/ai/intent_router.py tests/ai/test_intent_router.py
git commit -m "perf(server): RAG 라우터 신뢰도 임계값 도입 (RAG_MIN_CONFIDENCE=<값>, 실측 20문장: 오탐 최고 <x> / 정탐 최저 <y>)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 20: RAG 검색 비용 — 본문 추출 제거·길이 상한·타임아웃

**Files:**
- Modify: `Core/ai/rag_search.py`
- Test: `tests/ai/test_rag_search.py`

- [ ] **Step 1: 실패하는 테스트**

기존 `test_run_ddgs_search_extracts_full_content_only_for_text_and_news`를 다음으로 교체하고 새 테스트 3개 추가:

```python
def test_run_ddgs_search_never_fetches_full_content_for_search_results(monkeypatch):
    """검색 결과 본문 추가 fetch(DDGS.extract)는 제거됐다 — 스니펫만 쓴다 (왕복 1~2회 절감)."""
    _patch_ddgs(monkeypatch)
    monkeypatch.setattr(rag_search, "fetch_full_content",
                        lambda url: (_ for _ in ()).throw(AssertionError("extract 호출됨")))
    for category in ("text", "news", "images"):
        docs = rag_search.run_ddgs_search("쿼리", category, max_results=3)
        assert docs[0]["full_content"] == ""


def test_ddgs_client_is_created_with_timeout(monkeypatch):
    captured = {}
    class SpyDDGS(FakeDDGS):
        def __init__(self, **kwargs):
            captured.update(kwargs); super().__init__()
    monkeypatch.setattr(rag_search, "DDGS", SpyDDGS)
    rag_search.run_ddgs_search("쿼리", "text", max_results=3)
    assert captured.get("timeout") == rag_search.DDGS_TIMEOUT_SEC


def test_preprocess_webrag_caps_context_chars(monkeypatch):
    docs = [{"index": i, "title": f"t{i}", "snippet": "가" * 700, "url": f"http://{i}",
             "source": "DDGS Text", "full_content": ""} for i in range(1, 4)]
    monkeypatch.setattr(rag_search, "run_ddgs_search", lambda *a, **k: docs)
    monkeypatch.setattr(rag_search, "RAG_MAX_CONTEXT_CHARS", 1200)
    result = rag_search.preprocess_webrag(question="q", search_query="q", category="text")
    text = result["best_text"]
    assert len(text) <= 1200
    assert "[문서 1" in text and "[문서 3" not in text     # 문서 단위로 채우다 초과 시 중단
    assert result["debug_info"]["doc_count"] == 3          # 검색 결과 수 자체는 그대로 보고


def test_preprocess_webrag_times_out_to_no_results(monkeypatch):
    import time
    def slow(*a, **k):
        time.sleep(0.5); return [{"index": 1, "title": "늦음", "snippet": "s", "url": "u",
                                   "source": "DDGS Text", "full_content": ""}]
    monkeypatch.setattr(rag_search, "run_ddgs_search", slow)
    monkeypatch.setattr(rag_search, "RAG_SEARCH_TIMEOUT_SEC", 0.05)
    result = rag_search.preprocess_webrag(question="q", search_query="q", category="text")
    assert result["docs"] == []
    assert result["best_text"] == "검색 결과를 찾지 못했습니다."
    assert result["debug_info"]["engine_used"] == "None"
```
`FakeDDGS.__init__`이 `**kwargs`를 받도록 `def __init__(self, **kwargs):`로 수정(기존 테스트 호환).
Run: `PY -m pytest -q tests/ai/test_rag_search.py` → 새 테스트 FAIL.

- [ ] **Step 2: 구현 (`Core/ai/rag_search.py`)**

상수(모듈 상단, `_URL_RE` 근처):
```python
# 비용 상한 (실측 2026-08-21: DDGS 1.9~2.0s + 검색문 1,983자 주입 시 pp +3.9s)
DDGS_TIMEOUT_SEC = 5          # ddgs 개별 요청 타임아웃
RAG_SEARCH_TIMEOUT_SEC = 6.0  # 검색 전체 상한 — 초과 시 '결과 없음'으로 폴백, 채팅은 계속 진행
RAG_MAX_CONTEXT_CHARS = 1200  # 프롬프트에 주입하는 검색 컨텍스트 최대 길이(문서 단위로 채움)
```
- `run_ddgs_search`: `ddgs = DDGS()` → `ddgs = DDGS(timeout=DDGS_TIMEOUT_SEC)`; `if category in ("text", "news") and i <= 2 and url:` 블록(본문 추출) 삭제. `fetch_full_content`는 `extract` 카테고리에서 계속 사용(유지).
- `preprocess_webrag`: 
  ```python
  from concurrent.futures import ThreadPoolExecutor, TimeoutError as _FutTimeout
  …
  docs: List[Dict[str, Any]] = []
  with ThreadPoolExecutor(max_workers=1, thread_name_prefix="rag-search") as pool:
      fut = pool.submit(run_ddgs_search, q_for_search, category, max_results_search)
      try:
          docs = fut.result(timeout=RAG_SEARCH_TIMEOUT_SEC)
      except _FutTimeout:
          logger.warning(f"⏱️ [RAG] 검색 {RAG_SEARCH_TIMEOUT_SEC:.0f}s 초과 — 결과 없음으로 진행 ({q_for_search[:40]})")
          docs = []
          fut.cancel()
  ```
  주의: `with ThreadPoolExecutor` 블록은 종료 시 `shutdown(wait=True)`로 남은 작업을 기다린다 → 타임아웃 효과가 사라진다. **`pool = ThreadPoolExecutor(...)`로 만들고 `finally: pool.shutdown(wait=False)`** 로 쓴다(ddgs 자체 타임아웃 5s가 스레드를 곧 끝낸다).
  컨텍스트 조립:
  ```python
  formatted_texts, used = [], 0
  for d in docs:
      content = d['full_content'] if d['full_content'] else d['snippet']
      block = (f"### [문서 {d['index']} | {d['source']}]\n- 제목: {d['title']}\n"
               f"- 링크: {d['url']}\n- 내용: {content}\n")
      if used + len(block) > RAG_MAX_CONTEXT_CHARS and formatted_texts:
          break
      formatted_texts.append(block[:RAG_MAX_CONTEXT_CHARS])   # 첫 문서가 혼자 초과해도 상한 내로
      used += len(formatted_texts[-1])
  final_context = "\n".join(formatted_texts) if formatted_texts else "검색 결과를 찾지 못했습니다."
  ```
  `used_engine = "DDGS" if docs else "None"` 유지.

- [ ] **Step 3:** `PY -m pytest -q tests/ai/test_rag_search.py` 전부 PASS → 전체 `952 passed`(+3). 커밋:
```bash
git add Core/ai/rag_search.py tests/ai/test_rag_search.py
git commit -m "perf(server): RAG 검색 비용 절감 — 본문 추가 fetch 제거, 컨텍스트 1,200자 상한, ddgs 5s/전체 6s 타임아웃 폴백

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 21: 멀티모달 첫 요청 워밍업

**Files:**
- Modify: `Core/ai/llm_handler.py` (`build_warmup_payload`, `warmup_llm`)
- Modify: `Core/server/app.py` `do_warmup` 3번 블록 (직접 requests.post → `warmup_llm()`)
- Test: `tests/ai/test_llm_handler.py`

- [ ] **Step 1: 실패하는 테스트**

```python
def test_build_warmup_payload_text_pins_chat_slot():
    p = llm_handler.build_warmup_payload(with_image=False)
    assert p["id_slot"] == llm_handler.SLOT_CHAT and p["max_tokens"] == 1
    assert p["messages"][-1]["role"] == "user" and isinstance(p["messages"][-1]["content"], str)


def test_build_warmup_payload_image_pins_observe_slot_and_attaches_jpeg():
    p = llm_handler.build_warmup_payload(with_image=True)
    assert p["id_slot"] == llm_handler.SLOT_OBSERVE and p["max_tokens"] == 1
    parts = p["messages"][-1]["content"]
    assert parts[0]["type"] == "image_url"
    assert parts[0]["image_url"]["url"].startswith("data:image/jpeg;base64,")
    assert parts[-1]["type"] == "text"


def test_warmup_llm_posts_text_then_image_and_swallows_errors(monkeypatch):
    seen = []
    def fake_call(payload):
        seen.append(payload["id_slot"])
        if len(seen) == 2:
            raise RuntimeError("mmproj 없음")
        return {"choices": [{"message": {"content": "ok"}}]}
    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    llm_handler.warmup_llm()            # 예외가 밖으로 새면 안 된다
    assert seen == [llm_handler.SLOT_CHAT, llm_handler.SLOT_OBSERVE]
```
Run → FAIL(`AttributeError: build_warmup_payload`).

- [ ] **Step 2: 구현 (`Core/ai/llm_handler.py`, `_attach_images` 아래)**

```python
def _warmup_jpeg_bytes(size: int = 256) -> bytes:
    """워밍업용 회색 JPEG — 파일 없이 메모리에서 만든다(PIL은 frame_gate가 이미 의존)."""
    import io
    from PIL import Image
    buf = io.BytesIO()
    Image.new("RGB", (size, size), (128, 128, 128)).save(buf, format="JPEG", quality=80)
    return buf.getvalue()


def build_warmup_payload(with_image: bool) -> dict:
    """기동 직후 1회 보내는 최소 요청. 텍스트는 채팅 슬롯, 이미지는 관찰 슬롯을 데운다 —
    이미지 첫 요청의 CLIP 셰이더 컴파일(실측 19s)을 사용자 첫 관찰/채팅 이전에 끝낸다."""
    if with_image:
        b64 = base64.b64encode(_warmup_jpeg_bytes()).decode("utf-8")
        content = [{"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{b64}"}},
                   {"type": "text", "text": "warmup"}]
        slot = SLOT_OBSERVE
    else:
        content, slot = "ping", SLOT_CHAT
    return {"model": LLAMA_SERVER_MODEL, "messages": [{"role": "user", "content": content}],
            "stream": False, "max_tokens": 1, "id_slot": slot,
            "chat_template_kwargs": {"enable_thinking": False}}


def warmup_llm() -> None:
    """텍스트(슬롯 0) → 이미지(슬롯 1) 순서로 워밍업. 실패는 경고만 — 기동을 막지 않는다."""
    for with_image in (False, True):
        try:
            with model_lock:
                _call_llama_server(build_warmup_payload(with_image))
            print(f"🔥 LLM 워밍업 완료 ({'이미지' if with_image else '텍스트'})")
        except Exception as e:
            print(f"⚠️ LLM 워밍업 실패 ({'이미지' if with_image else '텍스트'}): {e}")
```
`_call_llama_server`의 timeout은 `server_config.LLM.TIMEOUT`(기본 120) — 19s 이미지 워밍업을 감당한다.

- [ ] **Step 3: `Core/server/app.py` do_warmup 교체**

`# 3. LLM 서버 워밍업 …` 블록(`try: import requests … except Exception as e: logger.warning(...)`)을 `warmup_llm()` 한 줄로. import: `from Core.ai.llm_handler import init_tokenizer, check_llm_backend_status, warmup_llm`. 주석: `# 3. LLM 워밍업 — 텍스트(채팅 슬롯)+이미지(관찰 슬롯). 이미지 첫 요청 19s를 여기서 흡수한다.`

- [ ] **Step 4:** 테스트 → `955 passed`(+3). 커밋 `perf(server): 기동 시 멀티모달(이미지) 워밍업 — 관찰 슬롯에 더미 JPEG 1회 요청, CLIP 첫 요청 19s 선흡수`.

---

### Task 22: `--swa-full` 토글 (설정·인자·UI)

**Files:**
- Modify: `Core/db/sql_schema.py` (`"llm_swa_full": "INTEGER DEFAULT 0"` — `llm_mtp_enabled` 다음)
- Modify: `Core/db/sql_settings.py` (`SAVE_COLUMNS`에 `"llm_swa_full"` — `"llm_mtp_enabled"` 다음; values 튜플 같은 위치에 `1 if server_config.LLM.SWA_FULL else 0`)
- Modify: `Core/runtime/server_config.py` (`LLM.SWA_FULL: bool = False`, `DB_TO_APPLY["llm_swa_full"] = "SWA_FULL"`, `_apply`: `LLM.SWA_FULL = bool(data.get("SWA_FULL", False))`, `snapshot`: `"SWA_FULL": LLM.SWA_FULL`)
- Modify: `Core/LlamaCpp/server_args.py` (`swa_full: bool = False` 인자, True면 `args.append("--swa-full")`)
- Modify: `Core/manager/supervisor_launch.py:189` 부근 (`swa_full=bool(getattr(server_config.LLM, "SWA_FULL", False))`)
- Modify: `Ui/web/js/tabs/llm.js` (라디오 fieldset + applyConfig/collectConfig)
- Test: `tests/ai/test_server_args.py`, `tests/runtime/test_server_config.py`(`_BOOL_SENTINELS`에 `"SWA_FULL": True`), `tests/db/test_sql_register.py`(required 집합·DDL), `tests/db/test_sql_filter.py`(라운드트립), `tests/manager/test_supervisor_launch_ctx.py`, `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트**

`tests/ai/test_server_args.py`:
```python
def test_swa_full_flag_off_by_default():
    assert "--swa-full" not in build_server_args(**_base_kwargs())

def test_swa_full_flag_when_enabled():
    assert "--swa-full" in build_server_args(**_base_kwargs(swa_full=True))
```
`tests/db/test_sql_register.py`: required 집합에 `"llm_swa_full"` 추가 + 
```python
def test_expected_schema_has_swa_full_column():
    assert EXPECTED_SCHEMA["serverSettings"]["columns"]["llm_swa_full"] == "INTEGER DEFAULT 0"
```
`tests/db/test_sql_filter.py` `test_save_command_roundtrips_settings`: `monkeypatch.setattr(server_config.LLM, "SWA_FULL", True, raising=False)` 추가, `assert row["llm_swa_full"] == 1`.
`tests/runtime/test_server_config.py`: `_BOOL_SENTINELS`에 `"SWA_FULL": True`; 
```python
def test_apply_parses_swa_full(restore_config_after):
    server_config._apply({"SWA_FULL": 1})
    assert server_config.LLM.SWA_FULL is True
    server_config._apply({})
    assert server_config.LLM.SWA_FULL is False
```
`tests/manager/test_supervisor_launch_ctx.py`:
```python
def test_llm_swa_full_flag_follows_config(monkeypatch, restore_config_after):
    _set_llm_config(monkeypatch, 4096)
    monkeypatch.setattr(server_config.LLM, "SWA_FULL", True, raising=False)
    args, _ = _invoke()
    assert "--swa-full" in args
    monkeypatch.setattr(server_config.LLM, "SWA_FULL", False, raising=False)
    args, _ = _invoke()
    assert "--swa-full" not in args
```
`tests/test_web_ui_static.py`:
```python
def test_llm_tab_has_swa_full_toggle():
    src = _read("tabs/llm.js")
    for needle in ("SWA_FULL", 'radioHtml("llm-swa"', "--swa-full", "VRAM"):
        assert needle in src, f"{needle} 누락"
```
Run: `PY -m pytest -q tests/ai/test_server_args.py tests/db tests/runtime/test_server_config.py tests/manager/test_supervisor_launch_ctx.py tests/test_web_ui_static.py` → 새 테스트 FAIL (그리고 `_BOOL_SENTINELS` 변경으로 라운드트립·SAVE_COLUMNS 정합 가드도 FAIL — 구현 후 함께 통과해야 한다).

- [ ] **Step 2: 백엔드 구현** — 위 Files 목록대로. `build_server_args` 독스트링에 한 줄 추가: `swa_full=True면 --swa-full(SWA 레이어 KV 전체 보존) — 요청당 고정비 -0.6s·콜드 pp -35%, VRAM은 컨텍스트에 비례해 크게 증가(실측 14k ctx +7.6GB). 기본 False.`

- [ ] **Step 3: UI (`Ui/web/js/tabs/llm.js`)**

init HTML의 `MTP 사용` fieldset 다음에:
```html
        <fieldset title="요청당 고정 지연 약 -0.6s, 콜드 프롬프트 처리 약 35% 단축. 단 VRAM을 컨텍스트 크기에 비례해 크게 더 씁니다(14k 컨텍스트 기준 약 +7.6GB). 기본 꺼짐.">
          <legend>SWA 전체 캐시 (--swa-full)</legend>
          ${radioHtml("llm-swa", "예", "yes", false)}
          ${radioHtml("llm-swa", "아니오", "no", true)}
        </fieldset>
```
`applyConfig`: `if (has("SWA_FULL")) setRadio("llm-swa", truthy(data.SWA_FULL));` / `collectConfig`: `SWA_FULL: getRadio("llm-swa"),` (MTP_ENABLED 다음). 저장 시 재시작은 기존 PUT /api/config 규칙이 처리.

- [ ] **Step 4:** 전체 테스트 → `961 passed`(+6). 기존 DB에서 컬럼 자동 추가 확인: `PY -c "from Core.db.sql import DatabaseManager; d=DatabaseManager(); d.connect(); print([r[1] for r in d.connection.execute('PRAGMA table_info(serverSettings)') if 'swa' in r[1]]); d.close()"` → `['llm_swa_full']` (실 DB에 컬럼이 붙는다 — 의도된 ensure_schema 동작).
- [ ] **Step 5:** 커밋 `feat(server): --swa-full 토글 (LLM 탭, 기본 꺼짐) — DB 컬럼 llm_swa_full·설정 라운드트립·llama-server 인자`.

---

### Task 23: 실측·문서·메모리 갱신

**Files:**
- Modify: `README.md`(주요 기능 또는 LLM 백엔드 절에 swa-full 토글 한 줄), `docs/superpowers/specs/2026-08-21-server-cleanup-optimization-v2-design.md`(결과 절 추가)
- 메모리: `server-perf-baseline-2026-08-21.md` 갱신

- [ ] **Step 1: 실측 (서버 기동 상태, Task 18 절차 재사용)**
  - (a) RAG: 메인 서버 로그에서 "서버 테스트" / "사람 중." 채팅 시 `[RAG Status]`가 찍히지 않고 `low_confidence` 폴백인지(`intent_router` 로그 또는 임시 print) 확인. 검색 요청("오늘 서울 날씨") 1회는 검색이 도는지 확인.
  - (b) 이미지: 기동 로그의 워밍업 완료 시각과 첫 관찰 프레임 처리 시간(`handle_observe` 로그 간격)이 ~1.2s 수준인지.
  - (c) swa-full on/off: 관리 UI에서 토글 → 저장 → 재시작 후 `nvidia-smi`(또는 GPU 탭) VRAM과 짧은 채팅 응답 시간 비교 기록.
- [ ] **Step 2: 스펙에 "구현 결과" 절 추가**(커밋 해시·테스트 수 945→961·실측 수치), README에 swa-full 한 줄.
- [ ] **Step 3: 메모리 갱신** — `server-perf-baseline-2026-08-21.md`의 RAG/swa-full/이미지 워밍업 항목을 "적용 완료(값·효과)"로.
- [ ] **Step 4:** 커밋 `docs(server): 2차 정리·최적화 결과 기록 (실측 전후·테스트 수)`.

---

## 자체 점검 결과 (작성자)

- 스펙 대비: Phase 1-A(Task 1~3), 1-B(4~11), 1-C(12~17 — `ttsfilter` 분할은 tts/filter 대신 aux_gpu/ref_audio로 조정, 이유 Task 17 서두), 스모크(18), Phase 2 5-1(19·20)·5-2(21)·5-3(22), 실측·메모리(23). 누락 없음.
- 테스트 수 추적: 960 → 947(Task 1) → 945(Task 2) → Phase 1 고정 → 949(19) → 952(20) → 955(21) → 961(22).
- 이름 일관성: `ManagerContext.fire/gpu_payload`, `routes.ALL_BUILDERS`, `handlers.{observe,notification,chat,logs,common}`, `record_log/cleanup_temp_images`, `llm_prompts._build_*`, `download_http.close_quietly`, `RAG_MIN_CONFIDENCE`, `DDGS_TIMEOUT_SEC/RAG_SEARCH_TIMEOUT_SEC/RAG_MAX_CONTEXT_CHARS`, `build_warmup_payload/warmup_llm`, `LLM.SWA_FULL`/`llm_swa_full`/`swa_full` — 태스크 간 동일.

---

## 실행 결과 메모 (2026-08-21, 서브에이전트 주도 실행 — 체크박스 대신 여기 기록)

전 태스크 완료, 최종 966 passed. 태스크별 커밋: T0 4fd044e · T1 3527b82/a2f9331 · T2 4f345ec/d595957 · T3 97254c4 · T5~9 fcc5f25/9fa1cde/4b8a882/770c148/854b6b5/f6e2369 · T10 d371aae · T11 8869d06 · T12 fb016eb/e632101 · T13 54f4ed2/2bb8e14/049906f · T14 786cebe/f749f2b · T15 ca2b264 · T16 6c16db7/dd7bdf5 · T17 7ba09a1/ceea764 · T18 (커밋 없음, PASS) · T19 7b21ddb/0661134 · T20 8fbc53c/46cb11f · T21 8211594/afe3366 · T22 6e1c3ed/bab2ee1 · T23 (이 커밋).

플랜 드리프트: T4 이동 스크립트의 ``가 한글 앞에서 경계가 아니라 주석 11+6곳을 손수 정정(T5~9/f6e2369) · T10 매핑 그대로 · T13 `REQUEST_TIMEOUT`은 download_jobs에 재바인딩하지 않고 테스트가 `download_http`를 직접 패치 · T14 `_SQLITE_MAGIC` 동반 이동, `db_service.os` 패치→`db_backup.os` · T17 util.js 추가 + JS 상대 import 해석 가드 테스트(ceea764) · T18 overall 준비 판정은 `running(process)`/`status.running` · T19 0.83→0.78(경계 정탐 실측) + env 방어 · T20 `DDGS(timeout=5)`는 라이브러리 기본값과 같음(명시·테스트 고정), `NO_RESULT_TEXT` 가드 버그 수정 · T21 `_jpeg_image_part` 헬퍼 통합·소요시간 로그 · T22 라디오 UI, 툴팁을 실측(+11.1GB, 포화 시 생성 붕괴)으로 정정.

