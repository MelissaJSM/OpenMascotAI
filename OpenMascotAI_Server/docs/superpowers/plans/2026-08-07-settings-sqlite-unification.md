# 설정 SQLite 단일화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** config.json 이중 보관 소멸 — serverSettings 테이블이 설정의 단일 출처. 스펙: `docs/superpowers/specs/2026-08-07-settings-sqlite-unification-design.md`

**Architecture:** 스키마 확장(신규 11컬럼) + save_command 확장 → server_config가 DB에서 로드(경량 raw sqlite3, 순환 회피) → /api/config 라우트 DB 전환 + 기동 시 1회 이관 훅 → UI 불러오기 버튼 3곳·/api/db/* fetch 라우트 제거 → 문서.

**공통 규칙:** git add 상대 경로·commit timeout 300000ms, pytest timeout 600000ms (기준 716), TDD, 기존 관례 준수. 순환 import 금지: server_config는 Core.sql을 import하지 않는다.

---

### Task S0: 기준

- [ ] `python -m pytest -q` (716 예상) + 시작 커밋 기록.

---

### Task S1: Core 계층 — 스키마·저장·로드

**Files:** `Core/sql_schema.py`, `Core/sql_settings.py`, `Core/server_config.py` / Tests: `tests/test_sql_register.py`, `tests/test_sql_filter.py`, `tests/test_server_config.py`

- [ ] **Step 1 (실패 테스트):** ① EXPECTED_SCHEMA에 스펙 표의 11컬럼(gpu_devices·포트 8·observe 2, DDL DEFAULT 포함) 가드 — test_sql_register의 required 집합 확장. ② save_command 왕복에 신규 필드(GPU_DEVICES json.dumps, 포트, observe) 검증 추가. ③ `tests/test_server_config.py`를 DB 기반으로 전환: DB 부재 시 코드 기본값 / serverSettings 행이 있으면 그 값 로드 / `reload()` 재독 / 부분 컬럼(NULL)은 기본값 유지. 기존 test_server_config의 검증 의도(TTS_MODE 해석 등)는 DB 값 입력으로 보존.
- [ ] **Step 2 (구현):**
  - `sql_schema.py`: 컬럼 11개 추가 (기존 DB는 ensure_schema ADD COLUMN 자동 보강 — 별도 작업 없음).
  - `sql_settings.py`: save_command columns 튜플·values에 신규 필드 추가 (`server_config.PORTS.*`, `LLM.OBSERVE_*`, `LLM.GPU_DEVICES`→json.dumps). `LLM.GPU_DEVICES` 전역이 없으면 server_config에 신설(기본 `[]`).
  - `server_config.py`: `DEFAULT_CFG`/파일 로드 제거 → `_load_from_db()` (raw sqlite3, DB_PATH 열어 serverSettings id=1 SELECT — 파일/테이블/컬럼 부재·오류 시 `{}`) → `_apply(row_normalized)`. DB 컬럼명→기존 _apply 키 매핑은 server_config 내 상수 표로 (config_service.DB_TO_CONFIG를 옮겨오되 그쪽은 S3까지 유지). `reload(path=None)`은 path 무시하고 DB 재독 (deprecated 주석). `_apply`는 유지하되 입력 키 체계는 기존 그대로 (매핑 후 호출).
- [ ] **Step 3:** 관련 테스트 → 전체 통과 → 커밋 `feat: 설정 단일화 1/3 — 스키마 확장·save_command·server_config DB 로드`

---

### Task S2: 라우트 전환 + 1회 이관 훅

**Files:** `Core/manager/app.py`, `Core/manager/config_service.py`, `scripts/migrate_mysql_to_sqlite.py` / Tests: `tests/manager/test_manager_app.py`, `tests/test_migrate_mysql.py`, 신규 이관 훅 테스트

- [ ] **Step 1 (실패 테스트):** ① GET /api/config가 DB 값을 반환 (사전 save_command로 심은 값) + gpu_valid 유지. ② PUT /api/config가 DB에 저장되고(config.json 미생성) 부분 키 요청이 기존 설정을 보존. ③ 이관 훅: tmp config.json 존재 상태로 create_app → DB에 값 반영 + `.migrated` 개명 + 재호출 시 무동작 / 파일 없으면 무동작. ④ migrate 스크립트가 config.json 부재 시 `.migrated`에서 MYSQL_* 폴백.
- [ ] **Step 2 (구현):**
  - GET: DB에서 읽어 UI 키 체계로 (db_service 경유 or config_service.normalize_db_row 활용 + gpu_devices JSON 파싱). PUT: 현재 스냅샷에 data 머지 → `server_config` 반영(_apply 경유) → `save_command` → 기존 재시작 로직 유지. `db_saved` 응답 키 호환 유지.
  - 이관 훅: create_app 초기화부에서 `config_path` 파일 존재 시 로드→_apply→save_command→`os.replace(path, path+".migrated")`+로그. (config_path 파라미터의 새 의미 — docstring 갱신)
  - config_service: load_config/save_config/CONFIG_KEYS 제거 (normalize_db_row·validate_gpu_config·DB_TO_CONFIG 존치), CONFIG_PATH 제거.
  - migrate 스크립트: 폴백 순서 인자 > config.json > config.json.migrated.
- [ ] **Step 3:** 전체 통과 → 커밋 `feat: 설정 단일화 2/3 — /api/config DB 전환·기동 시 1회 이관`

---

### Task S3: UI·불러오기 경로 제거

**Files:** `Ui/web/js/tabs/llm.js`, `character.js`, `ttsfilter.js`, `Core/manager/app.py`, `Core/manager/db_service.py` / Tests: `tests/manager/test_manager_app.py`, `tests/manager/test_db_service.py`

- [ ] **Step 1:** 3개 탭에서 "DB에서 불러오기" 버튼 배선·`loadFromDb`·버튼 HTML 제거 (각 탭의 init 렌더 문자열 안에 버튼이 있음 — HTML은 JS가 생성하므로 씬 이슈 없음). esprima 검증.
- [ ] **Step 2:** `/api/db/character`·`/api/db/llm`·`/api/db/tts-filter` 라우트와 `db_service.fetch`/`FETCHERS` 제거 — 사전에 소비처 전수 Grep (남는 소비처 발견 시 유지 + 보고). 관련 테스트를 제거 확인 가드로 전환.
- [ ] **Step 3:** 전체 통과 → 커밋 `feat: 설정 단일화 3/3 — 불러오기 버튼·DB fetch 라우트 제거`

---

### Task S4: 문서·최종 검증

- [ ] README: config.json 언급 제거(구조 트리·주의사항), 설정=관리 UI→DB 저장 안내, 기존 사용자 자동 이관 1줄. `.gitignore`에 `config.json.migrated` 추가.
- [ ] `grep -rn "config.json" Core Ui scripts lucia_manager.py --include="*.py" --include="*.js"` → 이관 훅·이관 스크립트 폴백·주석 외 0건.
- [ ] 전체 pytest 최종 → 커밋 `docs: 설정 SQLite 단일화 반영` → 수동 스모크 안내 (스펙 완료 기준).
