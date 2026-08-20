# DB 백업(내보내기)·복원(가져오기) 설계 (2026-08-07)

## 배경

SQLite 전환으로 DB가 단일 파일(`data/lucia.db`)이 되어 백업/복원이 파일 수준에서
가능해졌다. 3단계(포터블 배포) 전에 관리 UI SQL 탭에 이 기능을 추가한다.
전달 방식은 **브라우저 다운로드/업로드** (pywebview·브라우저 폴백 모두 동작).

## 설계

### 내보내기 — `GET /api/db/export`

- `sqlite3.Connection.backup()`으로 임시 스냅샷 생성 후 FileResponse 다운로드,
  파일명 `lucia-backup-YYYYMMDD-HHMMSS.db`. 응답 후 임시 파일 정리.
- WAL 모드에서 파일 단순 복사는 `-wal` 미반영분을 유실할 수 있으므로 backup API
  필수. **메인 서버 실행 중에도 안전** — 언제든 사용 가능.
- DB 파일이 아직 없으면(첫 실행 전) 404 + 안내.

### 가져오기 — `POST /api/db/import` (multipart 업로드)

서버 측 5단계 (구현은 `Core/manager/db_service.py`, 라우트는 `manager/app.py`):

1. **실행 중 거부**: Supervisor 상태가 stopped가 아니면 `{ok:false, error:"서버를
   먼저 중지하세요"}` — 실행 중 프로세스가 열고 있는 DB 교체 금지.
2. **검증**: SQLite 매직 헤더(`SQLite format 3\x00`) + sqlite3로 열어
   `logs`/`memoryState`/`serverSettings` 테이블 존재 확인. 실패 시 거부(원본 무손상).
3. **자동 안전 백업**: 현재 `data/lucia.db`를 `data/lucia-pre-restore-타임스탬프.db`로
   복사 (backup API 사용 — 관리 서버 자신이 연 커넥션과의 정합 보장).
4. **원자 교체**: 업로드 내용을 임시 파일에 완전히 쓴 뒤 `os.replace`,
   잔여 `lucia.db-wal`/`-shm` 삭제.
5. **스키마 보강 + 캐시 무효화**: 교체된 파일에 `ensure_schema` 직접 실행(구버전
   백업의 빠진 컬럼 보강). `Core/sql.py`에 `invalidate_schema_cache(db_path=None)`
   신설 — `_SCHEMA_ENSURED`에서 해당 경로 제거. import 성공 시 호출.
   (기존 기록된 "파일 교체 시 캐시 한계"의 정식 해결)

### UI (SQL 탭)

- "DB 내보내기(백업)" 버튼 → `/api/db/export`로 다운로드 (a[href] 또는 location).
- "DB 가져오기(복원)": `<input type="file" accept=".db">` + 확인 다이얼로그
  ("현재 DB를 교체합니다. 기존 DB는 data/ 안에 자동 백업됩니다") → fetch POST
  multipart → 결과를 탭 로그 영역에 표시. 실패 사유(실행 중/검증 실패)도 표시.
- 기존 "대화 로그 초기화" 버튼과 같은 카드에 배치, 기존 sql.js 관례 유지.

## 오류 처리 원칙

- 모든 실패는 `{ok:false, error:...}` (500 남발 금지 — 기존 /api/db/* 관례).
- 가져오기의 어떤 실패 단계에서도 **원본 DB는 무손상** (검증은 교체 전, 교체는 원자).
- pre-restore 백업 파일은 자동 삭제하지 않음 (사용자가 data/에서 직접 관리).

## 테스트 (pytest — 전부 자동화 가능)

- export: 커밋 직후 스냅샷에 해당 행 존재(WAL 반영), 파일명 형식, DB 부재 시 404.
- import: 비SQLite 파일 거부 / 테이블 누락 거부 / Supervisor 실행 중 거부(모킹) /
  자동 백업 생성 / 원자 교체(교체 후 조회로 새 내용 확인) / 잔여 -wal 정리 /
  구버전 스키마 백업 가져오기 시 컬럼 보강 / 캐시 무효화 후 재연결 정상.
- invalidate_schema_cache 단위 테스트 (경로 지정/전체).

## 완료 기준

- 전체 pytest 통과 (신규 포함), esprima로 sql.js 구문 검증.
- 수동 스모크: 실앱에서 내보내기 다운로드 1회 → 로그 추가 → 가져오기로 복원 →
  로그가 백업 시점으로 되돌아감 + pre-restore 백업 존재 확인.
