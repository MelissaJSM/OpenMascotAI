# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_speaker.py
# DatabaseManager의 화자 프로필(speakerProfile, id=1) 조회·저장 부분 (SpeakerProfileMixin).
# 주의: Core/db/sql.py의 DatabaseManager에 믹스인된다. self._cursor()·self.connection·
# self.close()를 전제로 하며 단독 사용 불가. sql.py를 import하지 않는다(순환).
# 호출자: Core/speech/speaker_store(프로세스 캐시를 사이에 두고 읽기·저장·삭제).
# EN: SpeakerProfileMixin — load/save/clear the single speaker-verification profile row (JSON dict).
#     Used only through Core/speech/speaker_store, which caches the profile in memory.
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3
from datetime import datetime


class SpeakerProfileMixin:
    """speakerProfile 단일 행의 JSON dict 읽기/쓰기. 실패는 예외 대신 {} / False."""

    def fetch_speaker_profile(self) -> dict:
        """등록된 화자 프로필 dict를 돌려준다. 미등록·JSON 손상·DB 실패는 모두 {}(호출자는 "등록 없음"으로 본다).
        DB를 읽지 못한 {}인지는 speaker_read_failed로 가린다(True = 연결·조회 실패) — speaker_store가 그 {}를 '등록 없음'으로
        캐시하지 않게(점검 2026-11-17 S-10)."""
        self.speaker_read_failed = True         # 아래에서 행을 읽어 내면 내린다
        cur = self._cursor()
        if cur is None:
            return {}
        try:
            cur.execute("SELECT profile FROM speakerProfile WHERE id = 1")
            row = cur.fetchone()
            cur.close()
            self.close()
            self.speaker_read_failed = False
            if row and row["profile"]:
                try:
                    data = json.loads(row["profile"])
                    return data if isinstance(data, dict) else {}
                except json.JSONDecodeError:
                    print("⚠️ speakerProfile JSON 손상 — 미등록으로 취급")
                    return {}
        except sqlite3.Error as e:
            print(f"❌ speakerProfile 조회 실패: {e}")
            self.close()
        return {}

    def save_speaker_profile(self, profile: dict) -> bool:
        """프로필 dict를 JSON으로 id=1 행에 upsert한다. dict가 아니면 {}로 저장(=삭제와 같음). 실패면 False."""
        if not isinstance(profile, dict):
            profile = {}
        cur = self._cursor()
        if cur is None:
            return False
        try:
            cur.execute(
                "INSERT INTO speakerProfile (id, profile, updated_at) VALUES (1, ?, ?) "
                "ON CONFLICT(id) DO UPDATE SET profile = excluded.profile, updated_at = excluded.updated_at",
                (json.dumps(profile or {}, ensure_ascii=False),
                 # sql._now_str과 같은 포맷(순환 import 회피로 복제)
                 datetime.now().strftime("%Y-%m-%d %H:%M:%S")),
            )
            self.connection.commit()
            cur.close()
            return True
        except sqlite3.Error as e:
            print(f"❌ speakerProfile 저장 실패: {e}")
            return False
        finally:
            self.close()

    def clear_speaker_profile(self) -> bool:
        """등록 삭제 — 행을 지우지 않고 '{}'로 덮어 "미등록" 상태로 만든다(시드 행 불변식 유지)."""
        return self.save_speaker_profile({})
