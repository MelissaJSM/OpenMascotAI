# 서버 DB 소유권 이전 + MySQL→SQLite 전환 설계 (2026-08-06)

## 배경

일반 사용자용 배포(포터블 런타임)의 최대 장벽이 MySQL 설치다. 조사 결과:

- 서버는 `logs`를 읽기만 하고(`serverSettings`/`memoryState`만 씀), **대화 로그를
  쓰는 쪽은 Unity 클라이언트**다. MySQL이 클라이언트·서버의 공유 데이터 통로.
- 클라이언트의 DB 접근은 파사드 1개(`MySQLManager.cs`) + 호출부 8곳뿐이며,
  INSERT/UPDATE는 **WS로 이미 받은 데이터를 되돌려 쓰는 것**이라 서버로 옮기면
  왕복 자체가 사라진다. 남는 것은 SELECT/DELETE 3종.
- 부수 결함도 함께 해소: 클라이언트 PlayerPrefs 평문 비밀번호 + SslMode=None,
  1초 주기 MySQL 커넥션 폴링, 피드백 UPDATE 이중 실행, 트랜잭션 없는 2테이블 삭제.

3단계 중 **1단계(서버)** 스펙이다. 2단계(클라이언트 WS 전환), 3단계(포터블
런타임 패키징)는 별도 스펙으로 진행한다.

## 결정 사항

- 방식: **직접 교체** (MySQL/SQLite 겸용 추상화는 YAGNI로 기각 — 서버·클라이언트
  모두 사용자가 통제하므로 겸용 기간 불필요)
- SQL 탭: **간소화 유지** (접속정보 입력·테이블 등록 제거, DB 경로 표시 + 로그 초기화)
- 기존 데이터: **1회용 이관 스크립트** (UI 내장 안 함)

## 설계

### 1. DB 파일과 스키마

- 경로: `data/lucia.db` (프로젝트 루트, 폴더 자동 생성, `.gitignore` 등록).
- **WAL 모드** — 관리 서버(설정 조회)와 메인 서버(로그·메모리)가 별도 프로세스로
  동시 접근하므로 필수. 연결마다 `PRAGMA journal_mode=WAL`, `busy_timeout` 설정.
- 스키마: 기존 3테이블(`logs`, `memoryState`, `serverSettings`)을 SQLite DDL로 번역.
  `llm_tensor_parallel`은 제외(기능 자체가 제거됨).
- **타임스탬프**: SQLite `CURRENT_TIMESTAMP`는 UTC라 기존 데이터(로컬 시간)와
  어긋난다. DB 기본값에 의존하지 않고 파이썬에서 로컬 시간 문자열
  (`YYYY-MM-DD HH:MM:SS`)을 명시적으로 기록한다.

### 2. sql 계층 교체

- `Core/sql.py`: `MySQLManager` → `DatabaseManager`로 개명·재작성 (sqlite3 표준
  라이브러리). `SettingsMixin`(`Core/sql_settings.py`) 구조 유지, 내부 플레이스홀더
  `%s` → `?`.
- `ON DUPLICATE KEY UPDATE` → `INSERT ... ON CONFLICT(id) DO UPDATE`.
- `Core/sql_schema.py`: `information_schema` → `PRAGMA table_info`. 스키마 등록
  (테이블 생성 + 빠진 컬럼 ADD + 기본행 시드)은 **첫 연결 시 자동 실행**으로 승격
  — "관리자가 버튼으로 등록" 개념 소멸. 멱등이어야 한다.
- `Core/server_config.py`: `SQL` 클래스(접속정보) → DB 파일 경로 상수. config.json
  `MYSQL_*` 키 제거 (기존 파일에 남아 있으면 무시).
- `requirements.txt`: `mysql-connector-python` 제거.
- 소비처(서버 app/handlers/llm_handler/manager db_service·supervisor, 테스트)의
  import·사용부 갱신.

### 3. 서버가 로그를 직접 기록

- `handle_chat`: `chat_result` 전송 시점에 `logs` INSERT (user 입력, LLM 응답,
  감정, userTime=클라이언트 전달 시각 또는 수신 시각, assistantTime=응답 시각).
- `observe`/`notification`: 발화(speak) 시 `user="System:BackgroundEvent"`로 INSERT
  (현행 클라이언트 동작 재현).
- `handle_feedback`: `feedback_result` 시점에 해당 로그 UPDATE
  (`feedbackData`, `feedbackHint`, `isFeedback=1`) — 이중 UPDATE 구조를 서버 단일
  지점으로 통합.
- 로그 기록 실패는 응답 전송을 막지 않는다 (경고 로그만).

### 4. 클라이언트용 WS op 3종 (2단계 계약 확정)

| op | 요청 | 응답 |
|---|---|---|
| `log_query` | `{op, request_id, limit, offset}` (limit=0 → 전체) | `{op:"log_query_result", request_id, logs:[{id,user,assistant,emotion,userTime,assistantTime,isFeedback,isLearning,feedbackData}]}` — 정렬 `userTime DESC` (현행 클라이언트 SELECT와 동일) |
| `log_delete` | `{op, request_id, log_id}` | `{op:"log_delete_result", request_id, ok}` |
| `log_delete_all` | `{op, request_id}` | `{op:"log_delete_all_result", request_id, ok}` — logs 전체 삭제 + memoryState 리셋(0,'',0)을 **한 트랜잭션**으로 |

- `request_id`: 클라이언트가 요청-응답 짝짓기용으로 보내는 문자열, 서버는 에코만.
- 등록 위치: `Core/server/app.py`의 기존 op 디스패처에 분기 추가, 구현은
  `Core/server/handlers.py`.

### 5. 관리 UI (SQL 탭 간소화)

- 제거: 접속정보 입력 5종(IP/DB명/계정/비밀번호/포트), 연결 테스트, 테이블 등록 버튼.
- 유지·신설: DB 파일 경로 표시(읽기 전용), "대화 로그 초기화" 버튼(확인 다이얼로그,
  `log_delete_all`과 동일 로직의 관리 API 경유).
- `Core/manager/db_service.py`: 접속 확인 → DB 파일 존재·열기 확인으로 대체.
  `FETCHERS`(설정 조회)는 `DatabaseManager`로 그대로 동작.

### 6. 이관 스크립트

- `scripts/migrate_mysql_to_sqlite.py`: 기존 MySQL에 접속해 `logs`·`memoryState`를
  SQLite로 복사. 접속정보는 인자 또는 기존 config.json의 MYSQL_* 잔존 키에서.
- `mysql.connector`는 스크립트 내부에서 지연 import — 미설치면
  `pip install mysql-connector-python` 안내 후 종료 (requirements에는 없음).
- `serverSettings`는 복사하지 않는다 (현 config.json이 이미 최신 — 첫 저장 시 반영).
- 멱등성: 대상 SQLite에 이미 로그가 있으면 경고 후 중단 (`--force`로 덮어쓰기).

### 7. 과도기

- 이 단계 머지 후 2단계(클라이언트) 완료 전까지: 구버전 클라이언트의 로그 패널
  (조회/삭제)은 동작하지 않는다. 로그 데이터는 서버가 쓰므로 끊기지 않고, 구
  클라이언트의 MySQL INSERT는 다른 DB로 가므로 중복 없음.
- 인트로의 "SQL 서버 상태 확인"은 구클라이언트에서 실패로 뜰 수 있음 — 2단계에서
  `/health` 기반으로 대체 예정.

## 테스트

- sql 계층: 임시 파일 SQLite로 실DB 테스트 (mock 제거 — 검증력 상승).
- 신규: 서버 로그 기록 3경로(chat/observe/feedback), WS op 3종(request_id 에코·
  트랜잭션 원자성 포함), 스키마 자동 등록 멱등성, WAL 동시 접근(2연결 동시 쓰기),
  이관 스크립트(가짜 MySQL 커서 주입).
- 기존 스위트의 mysql mock 테스트들은 SQLite 기반으로 전환. 전체 통과 유지.

## 완료 기준

- `python -m pytest -q` 전체 통과 (전환된 테스트 포함).
- 실앱 스모크: 관리 UI 기동 → 채팅 1회 → `data/lucia.db`에 로그 행 생성 확인 →
  로그 초기화 버튼 동작 → 재시작 후에도 정상.
- 이관 스크립트로 기존 4,500여 건 로그가 SQLite로 복사되고 대화 컨텍스트·요약이
  이어짐.
- 리포에서 `mysql.connector` import가 이관 스크립트 외에 0건.
