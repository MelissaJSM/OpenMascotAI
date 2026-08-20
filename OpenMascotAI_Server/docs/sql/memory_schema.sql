-- ※ [2026-08-06] SQLite 전환으로 이 파일은 MySQL 시절 유산이다. 현재 스키마의
--    소스 오브 트루스는 Core/sql_schema.py (SQLite, 연결 시 자동 등록).
--    구 MySQL DB를 이관(scripts/migrate_mysql_to_sqlite.py) 전에 손볼 때만 참고.
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/memory_schema.sql
-- 토큰 기반 대화 기억(장기기억) 기능에 필요한 스키마.
-- 서버는 이 스키마를 자동 생성하지 않으므로, 사용 중인 MySQL에서 이 파일을
-- 한 번 직접 실행해야 한다. (예: mysql -u <user> -p <database> < memory_schema.sql)
-- 여러 번 실행해도 안전하다 (IF NOT EXISTS / INSERT IGNORE).
-- ──────────────────────────────────────────────────────────────────────────────

-- 1) serverSettings에 장기기억(롤링 요약) 토글 컬럼 추가
--    (이미 컬럼이 있으면 이 문장만 "Duplicate column name" 오류가 나며, 무시해도 된다)
ALTER TABLE serverSettings ADD COLUMN memory_summary_enable TINYINT(1) DEFAULT 1;

-- 2) (선택) 더 이상 코드가 쓰지 않는 구 컬럼에 기본값 보장
--    코드가 INSERT 시 이 컬럼을 생략하므로, NOT NULL + 무기본값이면 오류가 난다.
ALTER TABLE serverSettings MODIFY COLUMN commu_log_interval INT DEFAULT 10;

-- 3) 대화 기억 상태 테이블 (단일 행: 윈도우 경계 + 롤링 요약)
CREATE TABLE IF NOT EXISTS memoryState (
    id INT PRIMARY KEY,                -- 항상 1
    window_start_log_id INT DEFAULT 0, -- 이 id보다 큰 logs가 현재 대화 윈도우
    summary TEXT,                      -- 누적 롤링 요약문
    last_summary_log_id INT DEFAULT 0, -- 이 id까지 요약에 반영됨
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
);

-- 4) 기본 행 삽입 (이미 있으면 무시)
INSERT IGNORE INTO memoryState (id, window_start_log_id, summary, last_summary_log_id)
VALUES (1, 0, '', 0);
