-- ※ [2026-08-06] SQLite 전환으로 이 파일은 MySQL 시절 유산이다. 현재 스키마의
--    소스 오브 트루스는 Core/sql_schema.py (SQLite, 연결 시 자동 등록).
--    구 MySQL DB를 이관(scripts/migrate_mysql_to_sqlite.py) 전에 손볼 때만 참고.
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/server_settings_schema.sql
-- serverSettings 컬럼 보강용 SQL (구버전 DB 업그레이드).
-- 신규 DB는 UI의 'SQL 테이블 등록' 버튼(Core/sql_schema.py::register_schema)으로
-- 전체 스키마가 생성되므로 이 파일이 필요 없다.
-- 보안 결정(2026-07-17): 서버 코드는 런타임에 DDL(ALTER TABLE)을 실행하지 않으므로,
-- 사용 중인 MySQL에서 이 파일을 한 번 직접 실행해야 한다.
-- 이미 컬럼이 있으면 해당 문장만 "Duplicate column name" 오류가 나며, 무시해도 된다.
-- ONNX 전환(2026-07-23) 이후 구컬럼 정리는 2026-07-23-onnx-migration-drop-columns.sql 참고.
-- ──────────────────────────────────────────────────────────────────────────────

-- 필터 공용 디바이스 설정: GPU 사용 여부 (0=CPU 모드, 1=WebGPU 시도 후 CPU 폴백)
ALTER TABLE serverSettings ADD COLUMN filter_use_gpu TINYINT(1) DEFAULT 0;

-- MTP(speculative decoding draft) 설정 (2026-08-03). llm_lora_path/llm_stock_mode와 동일 패턴.
ALTER TABLE serverSettings ADD COLUMN llm_mtp_path VARCHAR(500) DEFAULT '';
ALTER TABLE serverSettings ADD COLUMN llm_mtp_enabled TINYINT(1) DEFAULT 0;
