-- ※ [2026-08-06] SQLite 전환으로 이 파일은 MySQL 시절 유산이다. 현재 스키마의
--    소스 오브 트루스는 Core/sql_schema.py (SQLite, 연결 시 자동 등록).
-- TTS·필터 GPU 지정 컬럼 (2026-08-01). 신규 DB는 SQL 탭 '테이블 등록'으로 충분.
-- 기존 DB는 아래를 1회 실행:
ALTER TABLE serverSettings
    ADD COLUMN tts_gpu_index INT DEFAULT -1,
    ADD COLUMN filter_gpu_index INT DEFAULT -1;
