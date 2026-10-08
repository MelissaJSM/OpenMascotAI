# ──────────────────────────────────────────────────────────────────────────────
# Core/db/
# SQLite 접근 계층 — 연결·쿼리(sql), 스키마 명세·자동 등록(sql_schema), 설정 저장(sql_settings), 자동 백업(auto_backup).
# 화자 프로필(sql_speaker)·항목별 사실 기억(sql_memory)·캐릭터 프로필(sql_profiles)·대화 세션(sql_sessions)은
# sql.DatabaseManager에 믹스인으로 합쳐진다.
# 메인 서버(핸들러·기억 워커)와 관리 서버(설정·백업)가 각자 DatabaseManager()를 만들어 쓴다.
# EN: SQLite access layer. DatabaseManager (sql.py) mixes in settings, speaker-profile, memory-fact, character-profile
#     and conversation-session helpers; both the main WS server and the admin server instantiate it per operation.
#     auto_backup keeps daily and pre-destructive snapshots in data/backups.
# ──────────────────────────────────────────────────────────────────────────────
