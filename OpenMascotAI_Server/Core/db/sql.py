# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql.py
# SQLite 데이터베이스 연결 및 쿼리 실행을 담당하는 모듈입니다.
# DB 파일 경로는 Core/runtime/server_config.py의 DB_PATH 상수 (data/lucia.db).
#
# - 연결 시 스키마 자동 보장(ensure_schema — 멱등) + WAL 모드 설정.
#   관리 서버(설정 조회)와 메인 서버(로그·메모리)가 별도 프로세스로 동시
#   접근하므로 WAL + busy_timeout이 필수다.
# - 타임스탬프는 DB 기본값(UTC)에 의존하지 않고 파이썬 로컬 시간 문자열로
#   명시 기록한다 (기존 MySQL 데이터와 같은 의미론).
# - 설정 조회/저장 메서드는 Core/db/sql_settings.py의 SettingsMixin, 화자 프로필은
#   Core/db/sql_speaker.py의 SpeakerProfileMixin, 항목별 사실 기억(memoryFacts)은
#   Core/db/sql_memory.py의 MemoryFactsMixin, 캐릭터 프로필(characterProfiles, 보고서 F16)은
#   Core/db/sql_profiles.py의 CharacterProfilesMixin에 있다. 대화 세션(sessions)은 Core/db/sql_sessions.py의
#   SessionsMixin에 있다.
# - 호출자: 메인 서버 핸들러(handlers/common·logs·chat), 기억 워커(Core/memory), 관리 서버
#   (Core/manager/db_service·db_backup). 모두 DatabaseManager()를 그때그때 만들어 쓴다.
# - 되돌릴 수 없는 작업(delete_all_logs·reset_settings·delete_session)은 맨 앞에서 자동 백업 스냅샷을 1회 남긴다(Core/db/auto_backup,
#   보고서 D19/F4) — 관리 패널 경로와 메인 서버 WS 경로가 같이 지나는 공용 지점이다. 만든 파일 경로는 last_backup(꺼져 있으면 None).
#   자동 백업이 켜져 있는데 만들지 못하면 auto_backup.BackupFailed를 올리고 아무것도 바꾸지 않는다(서비스가 쉬운 거절로 바꾼다).
# - 대화 맥락 경계는 세션마다 하나(sessions.window_start_log_id, 스펙 2026-10-08 chat-sessions)이고 앞으로만 움직인다
#   (update_memory_window_start) — 되돌리는 곳은 delete_all_logs(세션 전부 삭제 후 빈 세션)뿐이다. 세션 id 인자가 None인 메서드는
#   "현재 세션"(memoryState.current_session_id, Core/db/sql_sessions)을 쓴다. 로그창 조회(query_logs)는 현재 세션 안에서 선택 검색어 q로
#   부분 일치 검색을 한다.
# - 연결 실패 사유는 print만 하지 않고 last_connect_error()로 남긴다 — 관리 패널 상태(db_error)가 읽는다(조사 A2 #16).
#   스냅샷(snapshot_to) 도중 실패 사유는 last_snapshot_error()로 남긴다 — 내보내기(Core/manager/db_backup)가 손상(머리는 멀쩡해
#   연결은 되는데 깊은 쪽 페이지가 망가진 파일)을 저장 공간·권한 문제와 가른다.
# EN: SQLite connection + conversation-log/memory-state queries. Every public method opens the
#     connection on demand and closes it afterwards (short-lived locks across two processes).
#     Settings, speaker profile, memory facts, character profiles and conversation sessions live in the mixins imported
#     below. Irreversible operations take an automatic backup snapshot first (last_backup; BackupFailed stops them when
#     automatic backup is on but the snapshot fails); the last connection failure reason is
#     kept for the panel's db_error, and the last snapshot failure reason for the export's damage check.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sqlite3
from datetime import datetime

import Core.runtime.server_config as server_config
from Core.db import auto_backup
from Core.db.sql_memory import MemoryFactsMixin
from Core.db.sql_profiles import CharacterProfilesMixin
from Core.db.sql_schema import EXPECTED_SCHEMA, ensure_schema
from Core.db.sql_sessions import SessionsMixin
from Core.db.sql_settings import SettingsMixin
from Core.db.sql_speaker import SpeakerProfileMixin

# EXPECTED_SCHEMA re-export는 기존 테스트 호환용 — 새 코드는 Core.db.sql_schema에서 직접 import할 것
__all__ = ["DatabaseManager", "EXPECTED_SCHEMA", "invalidate_schema_cache", "last_connect_error", "last_snapshot_error"]

# 이 프로세스의 마지막 연결 실패 사유("예외 이름: 메시지") — 연결이 성공하면 None으로 돌아온다.
_LAST_CONNECT_ERROR: str | None = None
# 이 프로세스의 마지막 snapshot_to가 연결한 뒤 스냅샷 도중 만난 실패 사유("예외 이름: 메시지") — 스냅샷마다 처음에 지운다.
_LAST_SNAPSHOT_ERROR: str | None = None


def last_connect_error() -> str | None:
    """마지막 DB 연결 실패 사유 — 그 뒤로 연결이 성공했으면 None(관리 패널 db_error 재료)."""
    return _LAST_CONNECT_ERROR


def last_snapshot_error() -> str | None:
    """마지막 snapshot_to의 스냅샷 도중 실패 사유 — 그 스냅샷이 성공했거나 연결부터 실패했으면(그 사유는 last_connect_error)
    None. 파일 머리는 멀쩡해 연결은 되는데 backup API가 망가진 페이지를 만나면 여기에 "DatabaseError: …"가 남는다 —
    내보내기(Core/manager/db_backup)가 손상 안내를 고르는 재료."""
    return _LAST_SNAPSHOT_ERROR


def _now_str() -> str:
    """로컬 시간 문자열 (YYYY-MM-DD HH:MM:SS) — DB에 기록하는 모든 시각의 단일 출처."""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def _like_pattern(q):
    """로그 검색어 → LIKE 부분 일치 패턴(ESCAPE '\\'). 문자열이 아니거나 공백뿐이면 None(검색 안 함).
    \\·%·_는 글자 그대로 찾도록 이스케이프한다. 앞뒤 공백은 뗀다."""
    if not isinstance(q, str) or not q.strip():
        return None
    term = q.strip().replace("\\", "\\\\").replace("%", "\\%").replace("_", "\\_")
    return f"%{term}%"


# 프로세스 수명 동안 ensure_schema를 마친 DB 경로(abspath 정규화 키).
# 모든 공개 메서드가 connect→close 패턴이라 매 연결마다 스키마 검사를 돌리면
# 순수 SELECT조차 시드(INSERT OR IGNORE)의 쓰기 락+commit을 잡는다 — 경로별
# 1회만 실행한다. 전역 불리언이 아니라 경로 키인 이유: 테스트가 DB_PATH를
# tmp_path로 매번 바꾸므로 새 경로는 다시 보장돼야 한다. 관리 서버·메인
# 서버는 별도 프로세스라 각자 첫 연결 때 1회씩 돈다 (멱등이라 안전).
_SCHEMA_ENSURED: set[str] = set()


def invalidate_schema_cache(db_path: str | None = None):
    """스키마 보장 캐시를 무효화한다 — 다음 connect()가 ensure_schema를 다시 돈다.

    DB 파일이 통째로 교체되면(가져오기/복원) 캐시가 남아 스키마 보장을
    건너뛰므로, 교체 직후 이 함수를 호출해야 한다 (Core/manager/db_backup.py의 import_db가 호출).

    Args:
        db_path: 무효화할 DB 경로 (abspath로 정규화해 제거). None이면 전체 clear.
    """
    if db_path is None:
        _SCHEMA_ENSURED.clear()
    else:
        _SCHEMA_ENSURED.discard(os.path.abspath(db_path))


class DatabaseManager(SettingsMixin, SpeakerProfileMixin, MemoryFactsMixin, CharacterProfilesMixin, SessionsMixin):
    """SQLite 연결 관리 + 메모리/로그 조회·기록 클래스.

    연결 시 스키마를 자동 보장한다. 각 메서드는 기존(MySQL 시절)과 동일하게
    작업 후 연결을 닫는다 — 별도 프로세스와의 동시 접근에서 파일 잠금을
    오래 쥐지 않기 위함이다.
    """

    def __init__(self):
        """연결은 아직 열지 않는다 — 첫 _cursor()/connect() 호출 때 지연 연결한다. last_backup은 이 객체로 한 되돌릴 수 없는 작업
        (delete_all_logs·reset_settings·delete_session) 직전에 만든 자동 백업 파일 경로 — 꺼져 있었거나 아직 하지 않았으면 None
        (Core/manager/db_service가 웹 결과 줄 "지우기 전 백업: …"에 이름을 싣는다)."""
        self.connection = None
        self.last_backup = None

    def connect(self) -> bool:
        """DB 파일에 연결하고 스키마를 보장합니다. (data/ 폴더 자동 생성)

        실패 사유는 last_connect_error()로 남기고, 성공하면 지운다(관리 패널 상태 db_error).

        Returns:
            bool: 연결 성공 여부
        """
        global _LAST_CONNECT_ERROR
        try:
            db_path = os.path.abspath(server_config.DB_PATH)
            parent = os.path.dirname(db_path)
            if parent:
                os.makedirs(parent, exist_ok=True)
            self.connection = sqlite3.connect(db_path, timeout=5.0)
            self.connection.row_factory = sqlite3.Row
            self.connection.execute("PRAGMA journal_mode=WAL")
            self.connection.execute("PRAGMA busy_timeout=5000")
            # 주의: DB 파일을 지우거나 다른 파일로 교체한 뒤에는 캐시 때문에
            # ensure_schema를 건너뛴다 — 교체 주체가 invalidate_schema_cache()를
            # 호출해 캐시를 비워야 한다 (가져오기/복원 경로가 호출).
            if db_path not in _SCHEMA_ENSURED:
                report = ensure_schema(self.connection)
                _SCHEMA_ENSURED.add(db_path)
                if report["migrated"]:      # 값·구조 이관이 실제로 일어난 기동만 알린다(created/added/dropped는 조용히)
                    print(f"🗂️ [DB 이관] {', '.join(report['migrated'])}")
            _LAST_CONNECT_ERROR = None
            return True
        except (sqlite3.Error, OSError) as e:
            print(f"❌ DB 연결 실패: {e}")
            _LAST_CONNECT_ERROR = f"{type(e).__name__}: {e}"
            if self.connection is not None:
                try:
                    self.connection.close()
                except sqlite3.Error:
                    pass
            self.connection = None
            return False

    def snapshot_to(self, dest_path: str) -> bool:
        """현재 DB를 dest_path로 스냅샷 복사한다 (sqlite3 backup API).

        WAL 모드에서 파일 단순 복사는 -wal 미반영분을 유실할 수 있으므로
        backup API를 쓴다 — 다른 연결이 열려 있어도 정합성이 보장된다.
        대상 파일이 이미 있으면 덮어쓴다.
        연결한 뒤 스냅샷 도중의 실패 사유는 last_snapshot_error()로 남긴다(연결 실패는 last_connect_error()).

        Returns:
            bool: 스냅샷 성공 여부 (실패 시 경고 출력 후 False)
        """
        global _LAST_SNAPSHOT_ERROR
        _LAST_SNAPSHOT_ERROR = None
        dst_conn = None
        try:
            if not self.connect():
                return False
            dst_conn = sqlite3.connect(dest_path)
            self.connection.backup(dst_conn)
            return True
        except (sqlite3.Error, OSError) as e:
            print(f"⚠️ DB 스냅샷 실패: {e}")
            _LAST_SNAPSHOT_ERROR = f"{type(e).__name__}: {e}"
            return False
        finally:
            if dst_conn is not None:
                try:
                    dst_conn.close()
                except sqlite3.Error:
                    pass
            self.close()

    def close(self):
        """DB 연결을 종료합니다."""
        if self.connection is not None:
            try:
                self.connection.close()
            except sqlite3.Error:
                pass
        self.connection = None

    def _cursor(self):
        """안전하게 커서를 생성하여 반환합니다. 연결이 없으면 새로 연결합니다."""
        if self.connection is None:
            if not self.connect():
                return None
        try:
            return self.connection.cursor()
        except sqlite3.Error as e:
            print(f"❌ 커서 생성 실패: {e}")
            return None

    # ─────────────────────────────────────────────────────────────
    # 대화 기억(memoryState) 관련 메서드
    # ─────────────────────────────────────────────────────────────
    # DB 연결·조회 실패 시 돌려주는 memoryState 기본값 — 세션 0·경계·워터마크 0 = "처음부터".
    _MEMORY_STATE_DEFAULT = {"current_session_id": 0, "window_start_log_id": 0, "last_fact_log_id": 0}

    def fetch_memory_state(self):
        """현재 세션 id·그 세션의 대화 맥락 경계·사실 추출 워터마크를 조회한다(스펙 2026-10-08 §4-1). 실패 시 안전한 기본값.
        포인터가 깨져 있으면 _ensure_current_session이 복구한다(그때만 쓰기가 생긴다)."""
        cur = self._cursor()
        if cur is None:
            return dict(self._MEMORY_STATE_DEFAULT)
        try:
            session_id = self._ensure_current_session(cur)
            cur.execute("SELECT s.window_start_log_id, m.last_fact_log_id FROM memoryState m "
                        "JOIN sessions s ON s.id = ? WHERE m.id = 1", (session_id,))
            row = cur.fetchone()
            self.connection.commit()
            cur.close()
            self.close()
            if row:
                return {"current_session_id": session_id, "window_start_log_id": int(row[0] or 0),
                        "last_fact_log_id": int(row[1] or 0)}
        except sqlite3.Error as e:
            print(f"❌ memoryState 조회 실패: {e}")
            self.close()
        return dict(self._MEMORY_STATE_DEFAULT)

    def update_memory_window_start(self, log_id: int, session_id=None):
        """세션의 대화 맥락 경계(sessions.window_start_log_id)를 log_id로 옮긴다 — 앞으로만(지금 경계보다 작으면 그대로).
        session_id가 None이면 현재 세션, 없는 세션이면 아무것도 바꾸지 않는다. Core/memory/facts.fetch_chat_context가 토큰 예산을
        넘긴 오래된 쌍을 잘라낼 때 턴 시작 때의 세션 id로 부른다. 되돌리는 경로는 delete_all_logs뿐이다. memoryState.updated_at도
        함께 찍는다. 실패는 경고만."""
        cur = self._cursor()
        if cur is None:
            return
        try:
            if session_id:
                if cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone() is None:
                    return                      # 없는 세션의 경계는 옮기지 않는다 — 다른 세션의 맥락을 가리지 않게(스펙 §4-1)
                sid = int(session_id)
            else:
                sid = self._ensure_current_session(cur)
            cur.execute("UPDATE sessions SET window_start_log_id = MAX(COALESCE(window_start_log_id, 0), ?) WHERE id = ?",
                        (int(log_id), sid))
            cur.execute("UPDATE memoryState SET updated_at = ? WHERE id = 1", (_now_str(),))
            self.connection.commit()
            cur.close()
        except sqlite3.Error as e:
            print(f"❌ 대화 맥락 경계 갱신 실패: {e}")
        finally:
            self.close()

    def start_new_conversation(self):
        """새 대화 시작(스펙 2026-10-08 §4-1) — 현재 세션에 로그가 하나도 없으면 그대로 두고({created: False}), 아니면 빈 세션을
        만들어 현재로 둔다. 쓰기 잠금(BEGIN IMMEDIATE) 안에서 세어 겹친 요청이 빈 세션을 두 개 만들지 않는다. boundary_log_id는
        호환용(그 시점 MAX(logs.id) — 구 클라·웹 알림 문구). 기록·사실·추출 워터마크·옛 세션의 경계는 그대로다.
        반환 {session_id, created, boundary_log_id}, 실패 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute("BEGIN IMMEDIATE")   # COUNT→INSERT를 한 쓰기 잠금 안에 — 겹친 요청은 뒤에 와서 빈 세션을 재사용한다(스펙 §4-1)
            sid = self._ensure_current_session(cur)
            count = cur.execute("SELECT COUNT(*) FROM logs WHERE sessionId = ?", (sid,)).fetchone()[0]
            boundary = int(cur.execute("SELECT COALESCE(MAX(id), 0) FROM logs").fetchone()[0])
            created = False
            if count:
                now = _now_str()
                cur.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) "
                            "VALUES ('', ?, ?, 0)", (now, now))
                sid = int(cur.lastrowid)
                cur.execute("UPDATE memoryState SET current_session_id = ?, updated_at = ? WHERE id = 1", (sid, now))
                created = True
            self.connection.commit()
            cur.close()
            return {"session_id": sid, "created": created, "boundary_log_id": boundary}
        except sqlite3.Error as e:
            print(f"❌ 새 대화 시작 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return None
        finally:
            self.close()

    # ─────────────────────────────────────────────────────────────
    # 로그(logs) 조회 메서드
    # ─────────────────────────────────────────────────────────────
    def fetch_logs_after(self, log_id: int, session_id=None):
        """한 세션 안에서 id > log_id 인 대화 쌍(id·user·assistant·toolTurn)을 오래된 순으로. 응답 없는 행은 제외.
        session_id가 None이면 현재 세션, 없는 세션이면 []. toolTurn은 memory.pairs_to_messages(replay_tools=True)가 되살린다."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            sid = int(session_id) if session_id else self._ensure_current_session(cur)
            cur.execute(
                "SELECT id, user, assistant, toolTurn FROM logs "
                "WHERE sessionId = ? AND id > ? AND assistant IS NOT NULL AND assistant != '' "
                "ORDER BY id ASC",
                (sid, int(log_id)),
            )
            rows = [dict(r) for r in cur.fetchall()]
            self.connection.commit()
            cur.close()
            self.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            self.close()
            return []

    # ─────────────────────────────────────────────────────────────
    # 로그(logs) 기록/삭제 메서드 — 서버 직접 기록 + 클라이언트 WS op용
    # ─────────────────────────────────────────────────────────────
    def insert_log(self, user, assistant, emotion,
                   user_time=None, assistant_time=None, tool_turn=None, session_id=None, title_hint=None):
        """대화 로그 1행을 기록한다. 시각 미지정 시 현재 로컬 시간. tool_turn은 자비스 턴의 도구 왕복 JSON(없으면 NULL).
        session_id(스펙 2026-10-08 §4-1): 턴이 시작 때 받은 세션 — None이거나 없는 세션이면 기록 시점의 현재 세션.
        명시한 세션이 그사이 지워졌으면 현재 세션에 기록되고, 그 세션 제목이 비어 있으면 title_hint가 거기에 들어간다
        (고아 행 방지의 대가).
        같은 트랜잭션에서 그 세션의 updated_at을 지금으로 찍고, title_hint가 비어 있지 않고 세션 제목이 비어 있으면 제목으로 쓴다
        (호출자 record_log가 관찰 행이 아닐 때만 힌트를 만든다 — DB 층은 관찰 표식을 모른다).

        Returns:
            int | None: 생성된 로그 id (실패 시 None)
        """
        cur = self._cursor()
        if cur is None:
            return None
        try:
            now = _now_str()
            sid = self._resolve_session(cur, session_id)
            if session_id and sid != int(session_id):
                print(f"⚠️ 로그 기록: 세션 {session_id} 없음 → 현재 세션 {sid}에 기록")
            cur.execute(
                "INSERT INTO logs (user, assistant, emotion, userTime, assistantTime, toolTurn, sessionId) "
                "VALUES (?, ?, ?, ?, ?, ?, ?)",
                (user, assistant, emotion, user_time or now, assistant_time or now, tool_turn, sid),
            )
            log_id = cur.lastrowid
            cur.execute("UPDATE sessions SET updated_at = ? WHERE id = ?", (now, sid))
            if title_hint:
                cur.execute("UPDATE sessions SET title = ? WHERE id = ? AND title = ''", (title_hint, sid))
            self.connection.commit()
            cur.close()
            return log_id
        except sqlite3.Error as e:
            print(f"❌ 로그 기록 실패: {e}")
            return None
        finally:
            self.close()

    def get_log(self, log_id):
        """로그 1행을 클라이언트 LogData 모양(query_logs 원소와 동일, session_id 포함)으로. 없으면 None.
        record_log가 insert 직후 log_added 푸시 페이로드로 쓴다(2026-09-11)."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute(
                "SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id FROM logs "
                "WHERE id = ?",
                (int(log_id),),
            )
            row = cur.fetchone()
            cur.close()
            return dict(row) if row is not None else None
        except sqlite3.Error as e:
            print(f"❌ 로그 단건 조회 실패: {e}")
            return None
        finally:
            self.close()

    def query_logs(self, limit=0, offset=0, q=None, skip_user=None, session_id=None):
        """클라이언트 로그 패널용 조회 — 한 세션 안에서 최신순(userTime DESC, id DESC). session_id가 None이면 현재 세션.

        limit 0(이하)이면 전체(SQLite LIMIT -1). q(검색, K7 로그창): user·assistant 부분 일치(LIKE %·_·\\ 이스케이프, 대소문자
        무시). skip_user: 이 값과 같은 user 칸은 검색 대상에서 뺀다(관찰·알림 행 표식 — assistant는 그대로 찾는다).
        """
        cur = self._cursor()
        if cur is None:
            return []
        try:
            sid = int(session_id) if session_id else self._ensure_current_session(cur)
            clauses, params = ["sessionId = ?"], [sid]
            pattern = _like_pattern(q)
            if pattern is not None:
                if skip_user is not None:
                    clauses.append("((user LIKE ? ESCAPE '\\' AND user != ?) OR assistant LIKE ? ESCAPE '\\')")
                    params += [pattern, skip_user, pattern]
                else:
                    clauses.append("(user LIKE ? ESCAPE '\\' OR assistant LIKE ? ESCAPE '\\')")
                    params += [pattern, pattern]
            cur.execute(
                "SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id FROM logs "
                "WHERE " + " AND ".join(clauses) + " ORDER BY userTime DESC, id DESC LIMIT ? OFFSET ?",
                (*params, int(limit) if int(limit) > 0 else -1, int(offset)),
            )
            rows = [dict(r) for r in cur.fetchall()]
            self.connection.commit()
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            return []
        finally:
            self.close()

    def fetch_logs_for_export(self, after_id=0, limit=500, *, id_from=None, id_to=None, time_from=None, time_to=None,
                              session_id=None):
        """대화 내보내기(보고서 F9)의 한 쪽 — id > after_id인 행을 id 오름차순(기록된 순서)으로 최대 limit건.

        범위는 모두 선택: id_from~id_to(로그 번호, 양끝 포함), userTime이 time_from 이상·time_to 미만(문자열 비교 —
        'YYYY-MM-DD HH:MM:SS'). session_id: 주어지면 그 세션만(None = 전체 — 세션 메서드 중 유일하게 None이 "전체"인 곳,
        내보내기 기본값). 행마다 session_id와 그 대화의 제목 session_title(없는 세션이면 None — md·txt의 대화 구분 머리용,
        점검 2026-11-17 S-21)을 싣는다. 응답이 빈 행도 그대로 싣는다. DB를 열 수 없거나 조회가 실패하면 None(빈 쪽 []과 구분)."""
        cur = self._cursor()
        if cur is None:
            return None
        where, params = ["id > ?"], [int(after_id)]
        for clause, value in (("sessionId = ?", session_id), ("id >= ?", id_from), ("id <= ?", id_to),
                              ("userTime >= ?", time_from), ("userTime < ?", time_to)):
            if value is not None:
                where.append(clause)
                params.append(value)
        try:
            cur.execute(
                "SELECT id, user, assistant, emotion, userTime, assistantTime, sessionId AS session_id, "
                "(SELECT s.title FROM sessions s WHERE s.id = logs.sessionId) AS session_title FROM logs WHERE "
                + " AND ".join(where) + " ORDER BY id ASC LIMIT ?",
                (*params, max(1, int(limit))),
            )
            rows = [dict(r) for r in cur.fetchall()]
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 내보내기 로그 조회 실패: {e}")
            return None
        finally:
            self.close()

    def delete_log(self, log_id) -> bool:
        """로그 1행 삭제 + 그 로그를 출처로 가진 extracted 사실 삭제(스펙 2026-09-03 §8) — 한 트랜잭션.

        여러 로그가 합쳐진 사실도 지운다(사용자가 잊게 하려고 지운 것이니 더 지우는 쪽이 안전).
        user(직접 작성·편집) 사실은 출처 항목만 빠지고 남는다. 없는 id면 False(아무것도 바꾸지 않는다).
        """
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM logs WHERE id = ?", (int(log_id),))
            deleted = cur.rowcount > 0
            if deleted:
                cur.execute(
                    "DELETE FROM memoryFacts WHERE origin = 'extracted' AND id IN "
                    "(SELECT fact_id FROM memoryFactSources WHERE log_id = ?)", (int(log_id),))
                cur.execute("DELETE FROM memoryFactSources WHERE log_id = ?", (int(log_id),))
                self._purge_orphan_sources(cur)
            self.connection.commit()
            cur.close()
            return deleted
        except sqlite3.Error as e:
            print(f"❌ 로그 삭제 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()

    def reset_settings(self) -> bool:
        """serverSettings를 스키마 기본값으로 초기화한다 (행 삭제 후 재시드).

        기본값은 DDL의 컬럼 DEFAULT가 공급한다 — ensure_schema의 시드와 같은
        원리. logs·memoryState는 건드리지 않는다 ("대화 로그 초기화"의 반대 범위).
        한 트랜잭션: 재시드 실패 시 DELETE도 롤백되어 기존 설정이 보존된다.
        되돌릴 수 없는 작업이라 시작 전에 자동 백업 스냅샷을 1회 남긴다(auto_backup — 꺼져 있으면 생략, 경로는 self.last_backup).
        켜져 있는데 만들지 못하면 auto_backup.BackupFailed를 그대로 올린다 — 설정은 그대로다.
        """
        self.last_backup = auto_backup.before_destructive("reset-settings")
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM serverSettings")
            cur.execute("INSERT INTO serverSettings (id) VALUES (1)")
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 설정 초기화 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()

    def delete_all_logs(self) -> bool:
        """로그 전체 삭제 + 로그에서 추출된 사실 전부 삭제 + 세션 전부 삭제 후 빈 세션 하나를 현재로, 워터마크 0 — 한 트랜잭션.
        직접 작성·편집한(user) 사실은 남는다(스펙 2026-09-03 §8) — 그것은 기억 탭 [직접 작성 항목 초기화]로만 지운다.

        되돌릴 수 없는 작업이라 시작 전에 자동 백업 스냅샷을 1회 남긴다(보고서 D19/F4) — 관리 패널 [대화 기록 모두 지우기]와
        클라 로그창 [전체 삭제](메인 서버 WS log_delete_all)가 모두 여기를 지난다. 꺼져 있으면 생략, 경로는 self.last_backup.
        켜져 있는데 만들지 못하면 auto_backup.BackupFailed를 그대로 올린다 — 아무것도 지우지 않는다."""
        self.last_backup = auto_backup.before_destructive("clear-logs")
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM logs")
            cur.execute("DELETE FROM memoryFacts WHERE origin = 'extracted'")
            cur.execute("DELETE FROM memoryFactSources")
            cur.execute("DELETE FROM sessions")
            now = _now_str()
            cur.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) VALUES ('', ?, ?, 0)",
                        (now, now))
            cur.execute(
                "UPDATE memoryState SET last_fact_log_id = 0, current_session_id = ?, updated_at = ? WHERE id = 1",
                (int(cur.lastrowid), now),
            )
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 로그 전체 삭제 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()
