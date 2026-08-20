# ──────────────────────────────────────────────────────────────────────────────
# Core/sql.py
# SQLite 데이터베이스 연결 및 쿼리 실행을 담당하는 모듈입니다.
# DB 파일 경로는 Core/server_config.py의 DB_PATH 상수 (data/lucia.db).
#
# - 연결 시 스키마 자동 보장(ensure_schema — 멱등) + WAL 모드 설정.
#   관리 서버(설정 조회)와 메인 서버(로그·메모리)가 별도 프로세스로 동시
#   접근하므로 WAL + busy_timeout이 필수다.
# - 타임스탬프는 DB 기본값(UTC)에 의존하지 않고 파이썬 로컬 시간 문자열로
#   명시 기록한다 (기존 MySQL 데이터와 같은 의미론).
# - 설정 조회/저장 메서드는 Core/sql_settings.py의 SettingsMixin에 있다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sqlite3
from datetime import datetime

import Core.server_config as server_config
from Core.sql_schema import EXPECTED_SCHEMA, ensure_schema
from Core.sql_settings import SettingsMixin

# EXPECTED_SCHEMA re-export는 기존 테스트 호환용 — 새 코드는 Core.sql_schema에서 직접 import할 것
__all__ = ["DatabaseManager", "EXPECTED_SCHEMA", "invalidate_schema_cache"]


def _now_str() -> str:
    """로컬 시간 문자열 (YYYY-MM-DD HH:MM:SS) — DB에 기록하는 모든 시각의 단일 출처."""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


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
    건너뛰므로, 교체 직후 이 함수를 호출해야 한다 (db_service.import_db가 호출).

    Args:
        db_path: 무효화할 DB 경로 (abspath로 정규화해 제거). None이면 전체 clear.
    """
    if db_path is None:
        _SCHEMA_ENSURED.clear()
    else:
        _SCHEMA_ENSURED.discard(os.path.abspath(db_path))


class DatabaseManager(SettingsMixin):
    """SQLite 연결 관리 + 메모리/로그 조회·기록 클래스.

    연결 시 스키마를 자동 보장한다. 각 메서드는 기존(MySQL 시절)과 동일하게
    작업 후 연결을 닫는다 — 별도 프로세스와의 동시 접근에서 파일 잠금을
    오래 쥐지 않기 위함이다.
    """

    def __init__(self):
        self.connection = None

    def connect(self) -> bool:
        """DB 파일에 연결하고 스키마를 보장합니다. (data/ 폴더 자동 생성)

        Returns:
            bool: 연결 성공 여부
        """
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
                ensure_schema(self.connection)
                _SCHEMA_ENSURED.add(db_path)
            return True
        except (sqlite3.Error, OSError) as e:
            print(f"❌ DB 연결 실패: {e}")
            self.connection = None
            return False

    def snapshot_to(self, dest_path: str) -> bool:
        """현재 DB를 dest_path로 스냅샷 복사한다 (sqlite3 backup API).

        WAL 모드에서 파일 단순 복사는 -wal 미반영분을 유실할 수 있으므로
        backup API를 쓴다 — 다른 연결이 열려 있어도 정합성이 보장된다.
        대상 파일이 이미 있으면 덮어쓴다.

        Returns:
            bool: 스냅샷 성공 여부 (실패 시 경고 출력 후 False)
        """
        dst_conn = None
        try:
            if not self.connect():
                return False
            dst_conn = sqlite3.connect(dest_path)
            self.connection.backup(dst_conn)
            return True
        except (sqlite3.Error, OSError) as e:
            print(f"⚠️ DB 스냅샷 실패: {e}")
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

    def _cursor(self, dictionary=True):
        """안전하게 커서를 생성하여 반환합니다. 연결이 없으면 새로 연결합니다.

        dictionary 인자는 MySQL 시절 시그니처 호환용이다 — row_factory가 Row라
        행은 인덱스/키 양쪽으로 접근 가능하고, dict가 필요한 곳은 dict(row)로 변환한다.
        """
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
    _MEMORY_STATE_DEFAULT = {"window_start_log_id": 0, "summary": "", "last_summary_log_id": 0}

    def fetch_memory_state(self):
        """윈도우 경계와 요약 상태를 조회한다. 실패 시 안전한 기본값을 돌려준다."""
        cur = self._cursor()
        if cur is None:
            return dict(self._MEMORY_STATE_DEFAULT)
        try:
            cur.execute(
                "SELECT window_start_log_id, summary, last_summary_log_id "
                "FROM memoryState WHERE id = 1"
            )
            row = cur.fetchone()
            cur.close()
            self.close()
            if row:
                return dict(row)
        except sqlite3.Error as e:
            print(f"❌ memoryState 조회 실패: {e}")
            self.close()
        return dict(self._MEMORY_STATE_DEFAULT)

    def update_memory_window_start(self, log_id: int):
        cur = self._cursor()
        if cur is None:
            return
        try:
            cur.execute(
                "UPDATE memoryState SET window_start_log_id = ?, updated_at = ? WHERE id = 1",
                (int(log_id), _now_str()),
            )
            self.connection.commit()
            cur.close()
        except sqlite3.Error as e:
            print(f"❌ memoryState 경계 갱신 실패: {e}")
        finally:
            self.close()

    def update_memory_summary(self, summary: str, last_log_id: int):
        cur = self._cursor()
        if cur is None:
            return
        try:
            cur.execute(
                "UPDATE memoryState SET summary = ?, last_summary_log_id = ?, updated_at = ? "
                "WHERE id = 1",
                (summary, int(last_log_id), _now_str()),
            )
            self.connection.commit()
            cur.close()
        except sqlite3.Error as e:
            print(f"❌ memoryState 요약 갱신 실패: {e}")
        finally:
            self.close()

    # ─────────────────────────────────────────────────────────────
    # 로그(logs) 조회 메서드
    # ─────────────────────────────────────────────────────────────
    def fetch_logs_after(self, log_id: int):
        """id > log_id 인 대화 쌍을 오래된 순으로 가져온다. 응답 없는 행은 제외."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute(
                "SELECT id, user, assistant FROM logs "
                "WHERE id > ? AND assistant IS NOT NULL AND assistant != '' "
                "ORDER BY id ASC",
                (int(log_id),),
            )
            rows = [dict(r) for r in cur.fetchall()]
            cur.close()
            self.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            self.close()
            return []

    def fetch_logs_between(self, start_exclusive: int, end_inclusive: int):
        """start < id <= end 범위의 대화 쌍(요약 대상)을 오래된 순으로 가져온다."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute(
                "SELECT id, user, assistant FROM logs "
                "WHERE id > ? AND id <= ? AND assistant IS NOT NULL AND assistant != '' "
                "ORDER BY id ASC",
                (int(start_exclusive), int(end_inclusive)),
            )
            rows = [dict(r) for r in cur.fetchall()]
            cur.close()
            self.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            self.close()
            return []

    def feedback_call(self, number):
        """특정 로그 ID에 대한 피드백 데이터를 조회합니다."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute(
                "SELECT user, userTime, assistant, assistantTime FROM logs WHERE id = ?",
                (number,),
            )
            row = cur.fetchone()
            cur.close()
            self.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"DB 에러 발생: {e}")
            self.close()
            return None

    # ─────────────────────────────────────────────────────────────
    # 로그(logs) 기록/삭제 메서드 — 서버 직접 기록 + 클라이언트 WS op용
    # ─────────────────────────────────────────────────────────────
    def insert_log(self, user, assistant, emotion,
                   user_time=None, assistant_time=None):
        """대화 로그 1행을 기록한다. 시각 미지정 시 현재 로컬 시간으로 채운다.

        Returns:
            int | None: 생성된 로그 id (실패 시 None)
        """
        cur = self._cursor()
        if cur is None:
            return None
        try:
            now = _now_str()
            cur.execute(
                "INSERT INTO logs (user, assistant, emotion, userTime, assistantTime, "
                "isFeedback, isLearning, feedbackData, feedbackHint) "
                "VALUES (?, ?, ?, ?, ?, 0, 0, '', '')",
                (user, assistant, emotion, user_time or now, assistant_time or now),
            )
            self.connection.commit()
            log_id = cur.lastrowid
            cur.close()
            return log_id
        except sqlite3.Error as e:
            print(f"❌ 로그 기록 실패: {e}")
            return None
        finally:
            self.close()

    def update_feedback(self, log_id, feedback_data, feedback_hint) -> bool:
        """해당 로그에 피드백 결과를 반영한다 (isFeedback=1)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute(
                "UPDATE logs SET isFeedback = 1, feedbackData = ?, feedbackHint = ? "
                "WHERE id = ?",
                (feedback_data, feedback_hint, int(log_id)),
            )
            self.connection.commit()
            updated = cur.rowcount > 0
            cur.close()
            return updated
        except sqlite3.Error as e:
            print(f"❌ 피드백 갱신 실패: {e}")
            return False
        finally:
            self.close()

    def query_logs(self, limit=0, offset=0):
        """클라이언트 로그 패널용 조회 — 최신순(userTime DESC, id DESC).

        limit 0(이하)이면 전체를 돌려준다 (SQLite는 LIMIT -1이 무제한).
        """
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute(
                "SELECT id, user, assistant, emotion, userTime, assistantTime, "
                "isFeedback, isLearning, feedbackData FROM logs "
                "ORDER BY userTime DESC, id DESC LIMIT ? OFFSET ?",
                (int(limit) if int(limit) > 0 else -1, int(offset)),
            )
            rows = [dict(r) for r in cur.fetchall()]
            # SQLite INTEGER(0/1)를 bool로 — JSON에 true/false로 나가야
            # Unity JsonUtility의 C# bool 필드(isFeedback/isLearning)가 안전하게 파싱한다.
            for row in rows:
                row["isFeedback"] = bool(row["isFeedback"])
                row["isLearning"] = bool(row["isLearning"])
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 로그 조회 실패: {e}")
            return []
        finally:
            self.close()

    def delete_log(self, log_id) -> bool:
        """로그 1행을 삭제한다. 없는 id면 False."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM logs WHERE id = ?", (int(log_id),))
            self.connection.commit()
            deleted = cur.rowcount > 0
            cur.close()
            return deleted
        except sqlite3.Error as e:
            print(f"❌ 로그 삭제 실패: {e}")
            return False
        finally:
            self.close()

    def reset_settings(self) -> bool:
        """serverSettings를 스키마 기본값으로 초기화한다 (행 삭제 후 재시드).

        기본값은 DDL의 컬럼 DEFAULT가 공급한다 — ensure_schema의 시드와 같은
        원리. logs·memoryState는 건드리지 않는다 ("대화 로그 초기화"의 반대 범위).
        한 트랜잭션: 재시드 실패 시 DELETE도 롤백되어 기존 설정이 보존된다.
        """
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
        """로그 전체 삭제 + memoryState 리셋(0,'',0)을 한 트랜잭션으로 수행한다."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM logs")
            cur.execute(
                "UPDATE memoryState SET window_start_log_id = 0, summary = '', "
                "last_summary_log_id = 0, updated_at = ? WHERE id = 1",
                (_now_str(),),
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
