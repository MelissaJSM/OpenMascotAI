-- ※ [2026-08-06] SQLite 전환으로 이 파일은 MySQL 시절 유산이다. 현재 스키마의
--    소스 오브 트루스는 Core/sql_schema.py (SQLite, 연결 시 자동 등록).
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/2026-07-23-onnx-migration-drop-columns.sql
-- ONNX 전환(2026-07-23)으로 쓰임이 없어진 serverSettings 컬럼 정리.
-- 서버 코드는 런타임 DDL을 실행하지 않으므로 관리자가 직접 실행한다:
--   mysql --force -u <user> -p <database> < 2026-07-23-onnx-migration-drop-columns.sql
-- 주의: 실행하지 않아도 서버 동작에는 무해하다 (코드가 해당 컬럼을 더 이상
-- 읽거나 쓰지 않음). 이미 지운 컬럼이 있으면 해당 문장만 오류가 난다 —
-- --force 옵션이 있으면 나머지 문장은 계속 실행된다.
-- ──────────────────────────────────────────────────────────────────────────────

-- TTS 샘플링/배치 옵션 (ONNX 그래프에 고정되어 서버가 무시)
ALTER TABLE serverSettings DROP COLUMN tts_batch_size;
ALTER TABLE serverSettings DROP COLUMN tts_parallel_infer;
ALTER TABLE serverSettings DROP COLUMN tts_split_bucket;
ALTER TABLE serverSettings DROP COLUMN tts_seed;
ALTER TABLE serverSettings DROP COLUMN tts_top_k;
ALTER TABLE serverSettings DROP COLUMN tts_top_p;
ALTER TABLE serverSettings DROP COLUMN tts_temperature;
ALTER TABLE serverSettings DROP COLUMN tts_repetition_penalty;
ALTER TABLE serverSettings DROP COLUMN tts_speed_factor;

-- GPU 인덱스 (ONNX Runtime EP 자동 선택으로 대체)
ALTER TABLE serverSettings DROP COLUMN gpu_tts;
ALTER TABLE serverSettings DROP COLUMN gpu_filter;

-- 감정/검색 모델 경로 (Models/Emotion/Emotion, Models/Search/Search 고정 경로로 대체)
ALTER TABLE serverSettings DROP COLUMN emotion_location;
ALTER TABLE serverSettings DROP COLUMN emotion_model_file;
ALTER TABLE serverSettings DROP COLUMN router_location;
ALTER TABLE serverSettings DROP COLUMN router_model_file;

-- TTS 언어 기본값 변경 (auto는 한자 구간이 zh로 감지되어 zero-BERT 품질 저하 가능)
ALTER TABLE serverSettings ALTER COLUMN tts_language SET DEFAULT 'ko';
-- (선택) 기존 auto 설정을 권장값으로 갱신하려면 아래 주석을 해제하고 실행:
-- UPDATE serverSettings SET tts_language = 'ko' WHERE tts_language = 'auto';
