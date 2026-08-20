# 서버 설정 초기화 기능 설계 (2026-08-07)

## 배경

설정 SQLite 단일화로 모든 설정이 serverSettings에 저장된다. 설정만 기본값으로
되돌리는 수단이 없으면 DB 파일 삭제(대화까지 유실) 외에 방법이 없다.
"대화 로그 초기화"(logs+memoryState, 설정 무손상)의 정확히 반대 범위를 추가한다.

## 설계

- `DatabaseManager.reset_settings() -> bool` (`Core/sql.py`): 한 트랜잭션으로
  `DELETE FROM serverSettings` → `INSERT INTO serverSettings (id) VALUES (1)`
  (기본값은 스키마 DDL DEFAULT가 공급 — ensure_schema의 시드와 동일 원리).
  logs·memoryState 무손상. 실패 시 rollback+False.
- `db_service.reset_settings() -> {ok, error}`: 위 호출 성공 시
  `server_config.reload()`로 관리 서버 전역 즉시 반영.
- 라우트 `POST /api/db/reset-settings`: `{ok, error, restarted}` — 성공했고
  메인 서버 실행 중이면 재시작 트리거 (PUT /api/config와 동일 패턴).
- UI (SQL 탭, 기존 카드): "서버 설정 초기화" 버튼 — 2중 confirm
  ("모든 설정이 기본값으로 돌아갑니다. 대화 로그는 유지됩니다. 필요하면 먼저
  DB 내보내기로 백업하세요"), 결과를 탭 로그에 표시.

## 테스트

reset 후 DDL 기본값 복원(사전 커스텀 값 심고 검증) / logs·memoryState 무손상 /
실패 시 rollback / db_service가 reload로 전역 반영 / 라우트(재시작 트리거 포함).

## 완료 기준

전체 pytest 통과 + esprima. 수동 스모크: UI에서 초기화 → 설정 기본값 확인 →
대화 로그 잔존 확인.
