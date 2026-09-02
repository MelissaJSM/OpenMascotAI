# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_speaker.py
# DatabaseManager의 화자 프로필(speakerProfile, id=1) 조회·저장 부분 (SpeakerProfileMixin).
# 주의: Core/db/sql.py의 DatabaseManager에 믹스인된다. self._cursor()·self.connection·
# self.close()를 전제로 하며 단독 사용 불가. sql.py를 import하지 않는다(순환).
# ──────────────────────────────────────────────────────────────────────────────
import json
import sqlite3
from datetime import datetime


class SpeakerProfileMixin:
    """speakerProfile 단일 행의 JSON dict 읽기/쓰기. 실패는 예외 대신 {} / False."""

    def fetch_speaker_profile(self) -> dict:
        cur = self._cursor()
        if cur is None:
            return {}
        try:
            cur.execute("SELECT profile FROM speakerProfile WHERE id = 1")
            row = cur.fetchone()
            cur.close()
            self.close()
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
        return self.save_speaker_profile({})
