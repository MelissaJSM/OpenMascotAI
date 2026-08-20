# SQL 탭 내장 DB 브라우저 설계 (2026-08-07)

## 배경

SQLite 단일화로 DB 파일 하나에 대화+설정이 모두 있다. 외부 도구(DB Browser 등)
없이 관리 UI에서 직접 조회·수정할 수 있는 구조화 브라우저를 SQL 탭에 추가한다.
범위: **뷰어 + 셀 편집 + 행 삭제** (임의 SQL 콘솔은 배포 안전상 제외 — 결정).

## API (`Core/manager/app.py` 라우트 + `Core/manager/db_service.py` 로직)

- `GET /api/db/browse/tables` → `{ok, tables:[{name, rows}]}` — sqlite_master의
  사용자 테이블(`sqlite_%` 제외) + COUNT.
- `GET /api/db/browse/rows?table=&limit=50&offset=0` →
  `{ok, columns:[{name, pk}], rows:[[...]], total}` — PRAGMA table_info 기반
  컬럼 메타, LIMIT/OFFset, 정렬은 PK DESC(최신 우선).
- `POST /api/db/browse/update` `{table, pk, column, value}` → `{ok, error, hint}`
  — PK 기준 단일 컬럼 UPDATE. `table=serverSettings`면 성공 후
  `server_config.reload()` + hint="메인 서버는 재시작 시 반영됩니다".
- `POST /api/db/browse/delete-row` `{table, pk}` → `{ok, error}`.

### 안전 규칙 (필수)

- 식별자(테이블·컬럼)는 **요청 문자열을 SQL에 넣지 않는다** — sqlite_master/
  PRAGMA 실존 목록과 대조 후 그 목록의 문자열만 f-string에 사용. 값은 `?` 바인딩.
- PK 컬럼(`pk>0`) 편집 거부.
- 행 삭제는 **logs만 허용** (단일 행 테이블 보호 — serverSettings/memoryState는
  "[서버 설정 초기화]/[대화 로그 초기화]를 사용하세요" 안내로 거부).
- 실패는 `{ok:false, error}` 200 (기존 /api/db/* 관례).

## UI (`Ui/web/js/tabs/sql/browser.js` 신설 — sql.js에서 import)

- SQL 탭 하단 새 카드 "DB 브라우저": 테이블 드롭다운 + 새로고침 → 그리드.
- 렌더는 전부 `textContent` (XSS 차단). 긴 값 말줄임 + title 전체 표시.
- 페이지네이션: 50행, 이전/다음 + "시작~끝 / 전체".
- 셀 더블클릭 → textarea 인라인 편집 (Enter 저장·Shift+Enter 줄바꿈·Esc 취소).
  저장 성공 시 셀 갱신+hint 로그, 실패 시 원복+오류 로그.
- 행 클릭 선택(하이라이트) → "선택 행 삭제" 버튼 (logs 외 테이블에선 비활성),
  confirm 1회.

## 테스트

- 라우트: 목록/조회(페이지네이션 경계 포함)/미존재 테이블·컬럼 거부/PK 편집
  거부/삭제 화이트리스트(logs 허용·serverSettings 거부)/serverSettings 편집 후
  reload 반영/한글·따옴표 값 왕복.
- UI: esprima + import/export 대응. 수동 스모크: 그리드 조회·편집·삭제 1회씩.

## 완료 기준

전체 pytest 통과. 수동 스모크: logs 조회→셀 편집→행 삭제, serverSettings 값
편집→설정 탭 반영 확인.
