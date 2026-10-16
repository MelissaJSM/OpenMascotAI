# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_sessions.py
# DatabaseManager의 대화 세션(sessions) 부분(SessionsMixin) — 스펙 2026-10-08 chat-sessions §3-4·§4-1.
# 현재 세션 보장(_ensure_current_session — 포인터가 유효하면 그대로, 아니면 가장 최근 세션, 그것도 없으면 빈 세션 생성)·목록·전환·
# 이름·삭제(그 세션 로그에서 추출된 기억까지 한 트랜잭션, 시작 전 자동 백업)·존재 확인. 주의: Core/db/sql.py의 DatabaseManager에
# 믹스인된다. self._cursor()·self.connection·self.close()·self._purge_orphan_sources(MemoryFactsMixin)를 전제로 하며 단독 사용
# 불가. sql.py를 import하지 않는다(순환). 실패는 예외 대신 None/False — 호출부(session_service·핸들러)는 경고만 남기고 계속 간다.
# 예외는 하나 — 삭제 전 자동 백업을 만들지 못하면(자동 백업이 켜져 있을 때) auto_backup.BackupFailed(아무것도 지우지 않았다).
# 호출자: Core/memory/session_service(목록·전환·이름·삭제), sql.py의 로그·상태 메서드(현재 세션 보장), routes/export(존재 확인),
# memory/extract(근거 로그 존재 확인).
# EN: SessionsMixin — conversation sessions: a self-healing "current session" pointer, list/switch/rename/delete
#     (delete also removes facts extracted from that session's logs in one transaction after an auto-backup snapshot),
#     plus existence checks used by the export route and the extraction guard.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3
from datetime import datetime

from Core.db import auto_backup


def _now_str() -> str:
    """로컬 시간 문자열(YYYY-MM-DD HH:MM:SS) — sql._now_str과 같은 포맷(순환 import 회피로 복제)."""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


class SessionsMixin:
    """sessions 표와 memoryState.current_session_id. 세션 id 인자가 None이면 "현재 세션"이다."""

    # ── 현재 세션 ────────────────────────────────────────────────

    def _ensure_current_session(self, cur) -> int:
        """현재 세션 id(스펙 §3-4) — 포인터가 실제 세션을 가리키면 그대로, 아니면 가장 최근 세션(updated_at DESC, id DESC)으로,
        그것도 없으면 빈 세션을 만들어 현재로 둔다. 호출자의 커서·트랜잭션 안에서 돈다(commit은 호출자)."""
        row = cur.execute("SELECT s.id FROM memoryState m JOIN sessions s ON s.id = m.current_session_id "
                          "WHERE m.id = 1").fetchone()
        if row is not None:
            return int(row[0])
        row = cur.execute("SELECT id FROM sessions ORDER BY updated_at DESC, id DESC LIMIT 1").fetchone()
        if row is None:
            now = _now_str()
            cur.execute("INSERT INTO sessions (title, created_at, updated_at, window_start_log_id) "
                        "VALUES ('', ?, ?, 0)", (now, now))
            session_id = int(cur.lastrowid)
        else:
            session_id = int(row[0])
        cur.execute("INSERT OR IGNORE INTO memoryState (id) VALUES (1)")
        cur.execute("UPDATE memoryState SET current_session_id = ?, updated_at = ? WHERE id = 1",
                    (session_id, _now_str()))
        return session_id

    def _resolve_session(self, cur, session_id) -> int:
        """쓰기 메서드의 세션 인자 해석 — None이거나 없는 id면 현재 세션(복구 포함), 있으면 그 id. 고아 행을 만들지 않는다."""
        if session_id:
            row = cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone()
            if row is not None:
                return int(session_id)
        return self._ensure_current_session(cur)

    # ── 존재 확인 ────────────────────────────────────────────────

    def session_exists(self, session_id) -> bool:
        """세션 id가 실제로 있는가 — 숫자가 아니거나 없으면 False(내보내기 라우트의 400 판정)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            return cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone() is not None
        except (sqlite3.Error, TypeError, ValueError) as e:
            print(f"❌ 세션 확인 실패: {e}")   # loc-ignore
            return False
        finally:
            self.close()

    def logs_exist(self, log_ids) -> bool:
        """log_ids가 전부 logs에 있는가(빈 목록은 True) — 추출 패치의 근거 로그가 그사이 지워졌는지(세션 삭제) 본다(스펙 §4-4)."""
        ids = sorted({int(i) for i in (log_ids or ())})
        if not ids:
            return True
        cur = self._cursor()
        if cur is None:
            return False
        try:
            marks = ",".join("?" * len(ids))
            n = cur.execute(f"SELECT COUNT(*) FROM logs WHERE id IN ({marks})", ids).fetchone()[0]
            return int(n) == len(ids)
        except sqlite3.Error as e:
            print(f"❌ 로그 존재 확인 실패: {e}")   # loc-ignore
            return False
        finally:
            self.close()

    # ── 목록·전환·이름·삭제 ─────────────────────────────────────

    def list_sessions(self):
        """{current_session_id, sessions:[{id, title, created_at, updated_at, count}]} — updated_at DESC, id DESC.
        count는 그 세션 로그 행 수(관찰 행 포함). 실패 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            current = self._ensure_current_session(cur)
            cur.execute("SELECT s.id, s.title, s.created_at, s.updated_at, "
                        "(SELECT COUNT(*) FROM logs l WHERE l.sessionId = s.id) AS count "
                        "FROM sessions s ORDER BY s.updated_at DESC, s.id DESC")
            rows = [dict(r) for r in cur.fetchall()]
            self.connection.commit()
            cur.close()
            return {"current_session_id": current, "sessions": rows}
        except sqlite3.Error as e:
            print(f"❌ 세션 목록 조회 실패: {e}")   # loc-ignore
            return None
        finally:
            self.close()

    def switch_session(self, session_id) -> bool:
        """현재 세션 포인터를 session_id로 — 없는 세션이면 False(아무것도 바꾸지 않는다)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            if cur.execute("SELECT 1 FROM sessions WHERE id = ?", (int(session_id),)).fetchone() is None:
                return False
            cur.execute("UPDATE memoryState SET current_session_id = ?, updated_at = ? WHERE id = 1",
                        (int(session_id), _now_str()))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 세션 전환 실패: {e}")   # loc-ignore
            return False
        finally:
            self.close()

    def rename_session(self, session_id, title) -> bool:
        """제목 저장(정제는 session_service.clean_title이 먼저 한다). updated_at은 건드리지 않는다. 없는 세션이면 False."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("UPDATE sessions SET title = ? WHERE id = ?", (title, int(session_id)))
            ok = cur.rowcount > 0
            self.connection.commit()
            cur.close()
            return ok
        except sqlite3.Error as e:
            print(f"❌ 세션 이름 변경 실패: {e}")   # loc-ignore
            return False
        finally:
            self.close()

    def delete_session(self, session_id):
        """세션 삭제(스펙 §4-1) — 한 트랜잭션: 그 세션 로그를 출처로 가진 extracted 사실 → 출처 → 고아 출처 → 로그 → 세션 행.
        현재 세션이었으면 _ensure_current_session이 가장 최근 세션(없으면 새 빈 세션)으로 옮긴다. 시작 전 자동 백업 스냅샷
        1회(auto_backup "delete-session" — 경로는 self.last_backup). 자동 백업이 켜져 있는데 만들지 못하면 auto_backup.BackupFailed를
        그대로 올린다 — 아무것도 지우지 않았다(session_service가 쉬운 거절로 바꾼다 — 이 믹스인에서 예외로 끝나는 유일한 길).
        없는 id면 아무것도 바꾸지 않고(백업도 없이) ok False — 확인과 트랜잭션 사이에 세션이
        사라졌으면(다른 연결이 먼저 지움) 롤백하고 ok False. DB를 열 수 없으면 session_exists가 False라 ok False로 끝난다(None이
        아니다). 삭제 도중의 DB 실패는 None. 반환 {ok, current_session_id, deleted_logs, deleted_facts}."""
        try:
            sid = int(session_id)
        except (TypeError, ValueError):
            return {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
        if not self.session_exists(sid):
            return {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
        self.last_backup = auto_backup.before_destructive("delete-session")
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute("DELETE FROM memoryFacts WHERE origin = 'extracted' AND id IN "
                        "(SELECT fact_id FROM memoryFactSources WHERE log_id IN "
                        "(SELECT id FROM logs WHERE sessionId = ?))", (sid,))
            deleted_facts = cur.rowcount
            cur.execute("DELETE FROM memoryFactSources WHERE log_id IN (SELECT id FROM logs WHERE sessionId = ?)", (sid,))
            self._purge_orphan_sources(cur)
            cur.execute("DELETE FROM logs WHERE sessionId = ?", (sid,))
            deleted_logs = cur.rowcount
            cur.execute("DELETE FROM sessions WHERE id = ?", (sid,))
            if cur.rowcount == 0:
                # 확인(session_exists)과 이 트랜잭션 사이에 세션 행이 사라졌다 — 이번 삭제는 없던 일로 한다
                self.connection.rollback()
                cur.close()
                return {"ok": False, "current_session_id": None, "deleted_logs": 0, "deleted_facts": 0}
            current = self._ensure_current_session(cur)
            self.connection.commit()
            cur.close()
            return {"ok": True, "current_session_id": current, "deleted_logs": deleted_logs,
                    "deleted_facts": deleted_facts}
        except sqlite3.Error as e:
            print(f"❌ 세션 삭제 실패: {e}")   # loc-ignore
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return None
        finally:
            self.close()
