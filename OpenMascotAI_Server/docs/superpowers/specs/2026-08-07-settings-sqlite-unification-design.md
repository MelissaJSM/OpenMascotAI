# 설정 저장소 SQLite 단일화 설계 (2026-08-07)

## 배경

config.json은 "DB보다 먼저 알아야 하는 MySQL 접속정보" 때문에 존재했다. SQLite
전환으로 그 이유가 사라졌고, 현재는 설정이 config.json과 serverSettings 테이블에
**이중 보관**된다 (UI 적용 시 이중 쓰기 — 어긋날 여지만 있음). serverSettings를
단일 출처로 만들고 config.json을 소멸시킨다. 부수 효과: DB 백업 파일 하나가
대화+설정 완전 백업이 된다.

config.json 내용물 분류 (전수 확인):
- serverSettings와 중복: LLM/TTS/필터/캐릭터/메모리 설정 대부분
- DB에 없던 것: `GPU_DEVICES`(검증용 목록), 포트 8종(LLAMA_HOST/PORT,
  TTS_HOST/PORT, AUDIO_SERVER_HOST/PORT, MAIN_SERVER_HOST/PORT),
  `OBSERVE_HASH_THRESHOLD`/`OBSERVE_TEMPERATURE`

## 결정

- **완전 단일화** — UI 없는 고급 설정(포트·관찰 파라미터)도 DB 컬럼으로
  (변경 필요 시 DB 도구로 수정; 기본값이 거의 항상 유효).
- "DB에서 불러오기" 버튼 제거 (DB가 유일 출처라 무의미).

## 설계

### 1. 스키마 확장 (serverSettings — ensure_schema ADD COLUMN 자동 보강)

| 컬럼 | 타입/DEFAULT |
|---|---|
| gpu_devices | TEXT DEFAULT '' (JSON 배열 문자열) |
| llama_host | TEXT DEFAULT '127.0.0.1' |
| llama_port | INTEGER DEFAULT 3982 |
| tts_host | TEXT DEFAULT '127.0.0.1' |
| tts_port | INTEGER DEFAULT 4595 |
| audio_server_host | TEXT DEFAULT '0.0.0.0' |
| audio_server_port | INTEGER DEFAULT 3546 |
| main_server_host | TEXT DEFAULT '0.0.0.0' |
| main_server_port | INTEGER DEFAULT 3545 |
| observe_hash_threshold | INTEGER DEFAULT 10 |
| observe_temperature | REAL DEFAULT 0.3 |

### 2. 로드 경로: server_config가 DB에서 읽는다

- `server_config`에 **경량 raw sqlite3 리더** 내장 (DatabaseManager를 쓰면
  sql.py↔server_config 순환 — 금지). DB 파일/테이블/컬럼 부재 시 코드 기본값
  (신규 설치 첫 import는 기본값 → DatabaseManager 첫 연결이 스키마 생성).
- import 시 1회 로드, `reload()`는 DB 재독 (시그니처 유지, path 인자는 무시·
  deprecated 주석). 메인 서버는 지금처럼 재시작 시점에 최신 설정 반영.

### 3. 저장 경로: save_command 하나로

- `save_command`(sql_settings)가 신규 컬럼(gpu_devices·포트·관찰)까지 upsert
  하도록 확장. GPU_DEVICES는 json.dumps 문자열.
- `/api/config` PUT: config.json 저장 제거 → server_config 반영(reload 상당) +
  save_command만. GET: DB에서 읽어 기존 키 체계(UI 계약)로 반환.
- `config_service`: load_config/save_config/CONFIG_KEYS/CONFIG_PATH 소멸.
  normalize_db_row(DB행→UI 키 정규화)와 GPU 검증 로직은 존치 (GET이 사용).

### 4. UI

- `llm.js`의 "DB에서 불러오기" 버튼·`loadFromDb` 제거. 소비처가 사라지는
  `/api/db/llm`·`/api/db/character`·`/api/db/tts-filter` 불러오기 라우트와
  `db_service.fetch`/FETCHERS는 잔존 소비처 전수 확인 후 함께 제거
  (남는 소비처가 있으면 유지하고 사유 보고).

### 5. 기존 사용자 1회 이관

- 관리 서버 기동 시(create_app 초기화 경로) `config.json` 존재하면:
  값을 읽어 server_config에 적용 → save_command로 DB upsert →
  `config.json.migrated`로 개명 (재이관 방지 + 수동 복구 보존). 로그로 고지.
- `scripts/migrate_mysql_to_sqlite.py`의 MYSQL_* 폴백은 config.json이 없으면
  `config.json.migrated`도 시도.

### 6. 문서·잔재

- README: config.json 언급 제거(구조 트리 포함), 설정은 관리 UI에서 하고 DB에
  저장된다고 안내. `.gitignore`: config.json 유지 + `config.json.migrated` 추가.
- `create_app(config_path=...)` 파라미터는 테스트 주입용으로만 남기지 말고
  이관 훅 경로 지정용으로 의미 재정의 (또는 제거 — 구현 시 테스트 영향 최소
  방향으로 판단해 보고).

## 영향 없음 확인

- Unity 클라이언트: DB·config.json 접근 없음 — 무영향.
- TTS/LLM 자식 프로세스: 인자/환경으로 받으므로 무영향 (기동 인자를 만드는
  supervisor_launch가 server_config를 읽는 구조 그대로).

## 테스트 (pytest)

- server_config DB 로더: DB 부재→기본값 / 부분 컬럼 / 전체 로드 / reload 재독.
- 이관 훅: config.json 있으면 1회 흡수+개명, 재기동 시 무이관, 없으면 무동작.
- ensure_schema 신규 컬럼 보강 (기존 DB 업그레이드).
- save_command 확장 왕복 (gpu_devices JSON, 포트, 관찰 파라미터).
- /api/config GET/PUT의 DB 왕복, "DB에서 불러오기" 라우트 제거 확인.
- 기준 716 → 전환·추가 반영한 전체 통과.

## 완료 기준

- 리포에서 config.json 읽기/쓰기 코드 0건 (이관 훅·이관 스크립트 폴백 제외).
- 수동 스모크: 기존 config.json이 .migrated로 개명되고 설정이 유지됨 →
  UI에서 설정 변경·적용 → 앱 재시작 후에도 유지 → DB 내보내기/가져오기로
  설정까지 복원됨.
