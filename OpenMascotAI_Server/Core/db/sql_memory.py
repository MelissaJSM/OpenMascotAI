# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_memory.py
# DatabaseManager의 항목별 사실 기억(memoryFacts·memoryFactSources) 부분 (MemoryFactsMixin).
# 스펙 2026-09-03 §7. 주의: Core/db/sql.py의 DatabaseManager에 믹스인된다. self._cursor()·
# self.connection·self.close()를 전제로 하며 단독 사용 불가. sql.py를 import하지 않는다(순환).
# 실패는 예외 대신 []/None/False/0 — 호출부(워커·관리 API)는 경고만 남기고 계속 간다.
# 호출자: Core/memory/extract(추출 입력·패치 적용·워터마크), Core/memory/facts(프롬프트 블록),
# 관리 서버 /api/memory/*(편집·메모·초기화).
# EN: MemoryFactsMixin — CRUD for per-item memory facts and their source-log links, the extraction
#     watermark (memoryState.last_fact_log_id) and the user's free-text note. Used by the memory
#     worker and the admin /api/memory routes.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3
from datetime import datetime


def _now_str() -> str:
    """로컬 시간 문자열(YYYY-MM-DD HH:MM:SS) — 이 믹스인이 기록하는 created_at/updated_at의 출처."""
    # sql._now_str과 같은 포맷 (순환 import 회피로 복제)
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


class MemoryFactsMixin:
    """memoryFacts 조회·편집. 출처(memoryFactSources)는 항상 사실과 함께 정리한다."""

    # ── 추출 입력 ────────────────────────────────────────────────

    def fetch_logs_for_extraction(self, after_id: int, limit: int):
        """id > after_id인 로그를 오래된 순으로 최대 limit개. 응답 없는 행은 제외.
        관찰·알림 행(user = memory.BACKGROUND_EVENT_USER)은 **포함**한다 — 호출자가 걸러내되 워터마크는
        그 행까지 전진해야 같은 행을 매 턴 다시 읽지 않는다. 세션과 무관하게 전역 id 순이다 — sessionId는 추출기가
        배치를 세션이 바뀌는 지점에서 자르는 데 쓴다(스펙 2026-10-08 chat-sessions §4-4)."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute(
                "SELECT id, user, assistant, userTime, sessionId FROM logs "
                "WHERE id > ? AND assistant IS NOT NULL AND assistant != '' "
                "ORDER BY id ASC LIMIT ?",
                (int(after_id), max(1, int(limit))),
            )
            rows = [dict(r) for r in cur.fetchall()]
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 추출 대상 로그 조회 실패: {e}")
            return []
        finally:
            self.close()

    def fetch_log_before(self, log_id: int, session_id=None):
        """id가 log_id보다 작은 가장 최근 로그 1행(id·user·assistant·userTime) 또는 None. session_id가 주어지면 그 세션 안에서만
        (lead-in은 같은 대화의 발화여야 한다, 스펙 2026-10-08 §4-4). 추출기가 배치 첫 사용자 쌍 앞의 관찰·알림 발화(lead-in)를
        찾을 때 쓴다 — 워터마크 이전 행이어도 된다(스펙 2026-09-11 observe-memory §3-4)."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            if session_id is None:
                cur.execute("SELECT id, user, assistant, userTime FROM logs WHERE id < ? ORDER BY id DESC LIMIT 1",
                            (int(log_id),))
            else:
                cur.execute("SELECT id, user, assistant, userTime FROM logs WHERE id < ? AND sessionId = ? "
                            "ORDER BY id DESC LIMIT 1", (int(log_id), int(session_id)))
            row = cur.fetchone()
            cur.close()
            return dict(row) if row else None
        except sqlite3.Error as e:
            print(f"❌ 직전 로그 조회 실패: {e}")
            return None
        finally:
            self.close()

    def fetch_facts(self):
        """전체 사실(id 오름차순) + 각 사실의 sources(log_id 오름차순 목록)."""
        cur = self._cursor()
        if cur is None:
            return []
        try:
            cur.execute("SELECT id, content, category, origin, created_at, updated_at "
                        "FROM memoryFacts ORDER BY id ASC")
            facts = [dict(r) for r in cur.fetchall()]
            by_id = {}
            for f in facts:
                f["sources"] = []
                by_id[f["id"]] = f
            cur.execute("SELECT fact_id, log_id FROM memoryFactSources ORDER BY log_id ASC")
            for row in cur.fetchall():
                fact = by_id.get(row["fact_id"])
                if fact is not None:
                    fact["sources"].append(row["log_id"])
            cur.close()
            return facts
        except sqlite3.Error as e:
            print(f"❌ memoryFacts 조회 실패: {e}")
            return []
        finally:
            self.close()

    # ── 추출 결과 반영 ───────────────────────────────────────────

    @staticmethod
    def _insert_sources(cur, fact_id, log_ids):
        """사실 fact_id의 출처 로그를 누적한다(중복 쌍은 유일 인덱스로 무시). 호출자의 트랜잭션 안에서 돈다."""
        for log_id in log_ids:
            cur.execute("INSERT OR IGNORE INTO memoryFactSources (fact_id, log_id) VALUES (?, ?)",
                        (int(fact_id), int(log_id)))

    @staticmethod
    def _purge_orphan_sources(cur):
        """사실이 사라진 출처 행을 정리한다 — 외래키를 쓰지 않으므로 삭제 경로마다 명시적으로 부른다."""
        cur.execute("DELETE FROM memoryFactSources "
                    "WHERE fact_id NOT IN (SELECT id FROM memoryFacts)")

    def apply_fact_patch(self, patch: dict, source_log_ids, watermark: int, expected_watermark=None) -> bool:
        """검증된 패치(add/update/delete)를 한 트랜잭션으로 적용하고 워터마크를 전진한다.

        add는 origin=extracted + 출처 source_log_ids. update는 extracted 사실만 content 갱신 + 출처 누적 —
        user 사실은 내용·origin·출처 모두 건드리지 않는다(검증기가 걸러도 DB 층에서 한 번 더, 스펙
        2026-09-03 user-note §3). delete는 extracted 사실만 지운다
        (추출 중 관리 UI가 user로 바꾼 사실을 오래된 스냅샷 기반 delete가 지우지 못하게) — 이후 고아 출처 정리.

        expected_watermark가 주어지면 워터마크 전진을 CAS로 한다: 현재 last_fact_log_id가 그 값일 때만
        갱신하고, 아니면(LLM 호출 중 delete_all_logs가 0으로 되돌렸거나 다른 프로세스가 전진시킨 경우 —
        패치가 지워진 로그를 근거로 삼는다) 전부 롤백하고 False. None이면 무조건 전진(종전 동작).

        expected_watermark가 주어진 CAS 모드에서는 출처 로그가 전부 아직 있는지 먼저 본다 — 하나라도 없으면(LLM 호출 중
        그 세션이 지워짐) 아무것도 쓰지 않고 False(스펙 2026-10-08 §4-4). None 모드(테스트·기억 도구의 빈 출처)는 검사하지 않는다.
        가드와 쓰기는 한 쓰기 잠금(BEGIN IMMEDIATE) 안에서 돈다 — 가드가 커밋 전 스냅샷을 읽고 통과한 뒤 세션 삭제가 먼저
        커밋되면 지워진 로그를 가리키는 출처가 남아 그 사실이 영원히 노출된다. 잠금을 먼저 잡으면 삭제는 이 패치 뒤에 돌아
        방금 넣은 사실까지 함께 지운다(sql.py start_new_conversation과 같은 꼴).
        """
        cur = self._cursor()
        if cur is None:
            return False
        now = _now_str()
        try:
            cur.execute("BEGIN IMMEDIATE")   # 출처 가드와 쓰기를 한 쓰기 잠금 안에 — 가드 뒤에 끼어드는 세션·로그 삭제가 없다(스펙 §4-4)
            if expected_watermark is not None and source_log_ids:
                ids = sorted({int(i) for i in source_log_ids})
                marks = ",".join("?" * len(ids))
                n = cur.execute(f"SELECT COUNT(*) FROM logs WHERE id IN ({marks})", ids).fetchone()[0]
                if int(n) != len(ids):
                    self.connection.rollback()
                    cur.close()
                    return False
            for fact_id in patch.get("delete") or ():
                cur.execute("DELETE FROM memoryFacts WHERE id = ? AND origin = 'extracted'", (int(fact_id),))
            for item in patch.get("update") or ():
                cur.execute("UPDATE memoryFacts SET content = ?, updated_at = ? "
                            "WHERE id = ? AND origin = 'extracted'",
                            (item["content"], now, int(item["id"])))
                cur.execute("SELECT origin FROM memoryFacts WHERE id = ?", (int(item["id"]),))
                row = cur.fetchone()
                if row is not None and row["origin"] == "extracted":
                    self._insert_sources(cur, item["id"], source_log_ids)
            for item in patch.get("add") or ():
                cur.execute("INSERT INTO memoryFacts (content, category, origin, created_at, updated_at) "
                            "VALUES (?, ?, 'extracted', ?, ?)",
                            (item["content"], item["category"], now, now))
                self._insert_sources(cur, cur.lastrowid, source_log_ids)
            self._purge_orphan_sources(cur)
            if expected_watermark is None:
                cur.execute("UPDATE memoryState SET last_fact_log_id = ?, updated_at = ? WHERE id = 1",
                            (int(watermark), now))
            else:
                cur.execute("UPDATE memoryState SET last_fact_log_id = ?, updated_at = ? "
                            "WHERE id = 1 AND last_fact_log_id = ?",
                            (int(watermark), now, int(expected_watermark)))
                if cur.rowcount == 0:
                    # 배치를 가져온 뒤 워터마크가 움직였다 — 패치의 근거 로그가 사라졌으니 통째로 버린다
                    self.connection.rollback()
                    cur.close()
                    return False
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 기억 패치 적용 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return False
        finally:
            self.close()

    def advance_fact_watermark(self, log_id: int) -> bool:
        """LLM 호출 없이 워터마크만 전진(관찰 행만인 배치·실패 상한 도달 배치 건너뜀)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("UPDATE memoryState SET last_fact_log_id = ?, updated_at = ? WHERE id = 1",
                        (int(log_id), _now_str()))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 기억 워터마크 갱신 실패: {e}")
            return False
        finally:
            self.close()

    # ── 사용자 메모 ──────────────────────────────────────────────

    def fetch_user_note(self) -> str:
        """memoryState.user_note — 없거나 실패면 빈 문자열."""
        cur = self._cursor()
        if cur is None:
            return ""
        try:
            cur.execute("SELECT user_note FROM memoryState WHERE id = 1")
            row = cur.fetchone()
            cur.close()
            return (row["user_note"] if row else "") or ""
        except sqlite3.Error as e:
            print(f"❌ 사용자 메모 조회 실패: {e}")
            return ""
        finally:
            self.close()

    def save_user_note(self, text: str) -> bool:
        """사용자 메모 저장(원문 그대로 — 정규화·상한 검사는 관리 API 몫)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("UPDATE memoryState SET user_note = ?, updated_at = ? WHERE id = 1",
                        (text or "", _now_str()))
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ 사용자 메모 저장 실패: {e}")
            return False
        finally:
            self.close()

    # ── 관리 UI 편집 ─────────────────────────────────────────────

    def insert_fact(self, content: str, category: str):
        """직접 작성 사실(origin=user, 출처 없음). 새 id 또는 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            now = _now_str()
            cur.execute("INSERT INTO memoryFacts (content, category, origin, created_at, updated_at) "
                        "VALUES (?, ?, 'user', ?, ?)", (content, category, now, now))
            self.connection.commit()
            fact_id = cur.lastrowid
            cur.close()
            return fact_id
        except sqlite3.Error as e:
            print(f"❌ 기억 추가 실패: {e}")
            return None
        finally:
            self.close()

    def update_fact(self, fact_id: int, content=None, category=None) -> bool:
        """내용/분류 갱신 + origin을 user로 전환 + 출처 제거(사용자가 손댄 사실은 로그 삭제와 무관)."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            sets, params = ["origin = 'user'", "updated_at = ?"], [_now_str()]
            if content is not None:
                sets.append("content = ?")
                params.append(content)
            if category is not None:
                sets.append("category = ?")
                params.append(category)
            params.append(int(fact_id))
            cur.execute(f"UPDATE memoryFacts SET {', '.join(sets)} WHERE id = ?", params)
            changed = cur.rowcount > 0
            if changed:
                cur.execute("DELETE FROM memoryFactSources WHERE fact_id = ?", (int(fact_id),))
            self.connection.commit()
            cur.close()
            return changed
        except sqlite3.Error as e:
            print(f"❌ 기억 수정 실패: {e}")
            return False
        finally:
            self.close()

    def delete_fact(self, fact_id: int) -> bool:
        """사실 1건과 그 출처를 origin과 무관하게 지운다(관리 UI 삭제 버튼). 없는 id면 False."""
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute("DELETE FROM memoryFacts WHERE id = ?", (int(fact_id),))
            deleted = cur.rowcount > 0
            cur.execute("DELETE FROM memoryFactSources WHERE fact_id = ?", (int(fact_id),))
            self.connection.commit()
            cur.close()
            return deleted
        except sqlite3.Error as e:
            print(f"❌ 기억 삭제 실패: {e}")
            return False
        finally:
            self.close()

    # clear_facts가 받는 origin 범위 — 관리 API가 그대로 노출하는 값(전체 삭제는 일부러 없다).
    CLEAR_SCOPES = ("extracted", "user")

    def clear_facts(self, scope: str) -> int:
        """scope('extracted' | 'user')의 origin만 지운다. 지운 사실 수(실패·범위 밖 -1).
        전체 삭제 경로는 두지 않는다 — 범위 밖 값이면 DB를 열지 않고 -1."""
        if not isinstance(scope, str) or scope not in self.CLEAR_SCOPES:
            return -1
        cur = self._cursor()
        if cur is None:
            return -1
        try:
            cur.execute("DELETE FROM memoryFacts WHERE origin = ?", (scope,))
            n = cur.rowcount
            self._purge_orphan_sources(cur)
            self.connection.commit()
            cur.close()
            return n
        except sqlite3.Error as e:
            print(f"❌ 기억 초기화 실패: {e}")
            return -1
        finally:
            self.close()
