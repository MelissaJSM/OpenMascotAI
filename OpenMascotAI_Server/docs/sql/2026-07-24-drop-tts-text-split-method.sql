-- ※ [2026-08-06] SQLite 전환으로 이 파일은 MySQL 시절 유산이다. 현재 스키마의
--    소스 오브 트루스는 Core/sql_schema.py (SQLite, 연결 시 자동 등록).
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/2026-07-24-drop-tts-text-split-method.sql
-- TTS/필터 탭 통합(2026-07-24)에서 음절 커팅이 cut5 코드 상수로 고정되어
-- tts_text_split_method 컬럼이 불필요해짐. 관리자가 직접 실행한다:
--   mysql --force -u <user> -p <database> < 2026-07-24-drop-tts-text-split-method.sql
-- 실행하지 않아도 서버 동작에는 무해하다 (코드가 더 이상 읽거나 쓰지 않음).
-- ──────────────────────────────────────────────────────────────────────────────
ALTER TABLE serverSettings DROP COLUMN tts_text_split_method;
