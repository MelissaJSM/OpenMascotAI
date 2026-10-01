# ──────────────────────────────────────────────────────────────────────────────
# Core/db/sql_profiles.py
# DatabaseManager의 캐릭터 프로필(characterProfiles, 보고서 F16 1단계) 목록·조회·저장·삭제 부분 (CharacterProfilesMixin).
# 프로필 = 캐릭터 탭에서 "현재 설정을 이름으로 저장"한 묶음(캐릭터 이름·컨셉·컨셉 생성 재료·사용자 호칭·참조 음성·LoRA).
# 값 칸은 serverSettings와 같은 이름·같은 저장 형태(JSON 문자열)라 설정 키와의 대응은 PROFILE_FIELDS 한 곳에 둔다.
# 주의: Core/db/sql.py의 DatabaseManager에 믹스인된다. self._cursor()·self.connection·self.close()를 전제로 하며 단독 사용 불가.
# sql.py를 import하지 않는다(순환). 실패는 예외 대신 None·(False, None) — 호출부(Core/manager/profile_service)가 사람 말로 바꾼다.
# EN: CharacterProfilesMixin — list/get/save/delete named character profiles (persona, concept material, user
#     nickname, reference-audio settings, LoRA path). PROFILE_FIELDS maps the table columns to settings keys.
#     Failures return None/(False, None) instead of raising; used by Core/manager/profile_service.
# ──────────────────────────────────────────────────────────────────────────────
import sqlite3
from datetime import datetime

# 프로필 값 칸(characterProfiles·serverSettings 공통 컬럼 이름) → 설정 키(server_config.snapshot). JSON 칸은 문자열로 저장한다.
PROFILE_FIELDS = {
    "character_name": "CHARACTER_NAME",
    "character_concept": "CHARACTER_CONCEPT",
    "character_profile": "CHARACTER_PROFILE",       # 컨셉 생성 재료(JSON 객체)
    "user_name": "USER_NAME",                        # 캐릭터가 부르는 사용자 호칭
    "tts_ref_audio": "TTS_REF_AUDIO_OVERRIDES",      # 감정별 참조 음성 경로·대사·언어(JSON 객체) — 파일은 복사하지 않는다
    "llm_lora_path": "LORA_PATH",
}
JSON_FIELDS = frozenset({"character_profile", "tts_ref_audio"})
PROFILES_MAX = 50          # 저장할 수 있는 프로필 수 상한 — 넘으면 새 이름 저장을 거절한다(덮어쓰기는 된다)
_COLUMNS = ("name", *PROFILE_FIELDS, "saved_at")


def _now_str() -> str:
    """로컬 시간 문자열(YYYY-MM-DD HH:MM:SS) — sql._now_str과 같은 포맷(순환 import 회피로 복제)."""
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


class CharacterProfilesMixin:
    """characterProfiles 행 목록·조회·저장·삭제. 이름이 열쇠다(유일 인덱스)."""

    def list_character_profiles(self):
        """프로필 전부(이름 순) — 행마다 name·값 칸·saved_at. DB를 열 수 없거나 조회가 실패하면 None(빈 목록과 구분)."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute(f"SELECT {', '.join(_COLUMNS)} FROM characterProfiles ORDER BY name ASC")
            rows = [dict(r) for r in cur.fetchall()]
            cur.close()
            return rows
        except sqlite3.Error as e:
            print(f"❌ 캐릭터 프로필 목록 조회 실패: {e}")
            return None
        finally:
            self.close()

    def get_character_profile(self, name: str):
        """이름으로 프로필 한 행 → (조회 성공 여부, 행 dict 또는 None). 없는 이름은 (True, None), DB 실패는 (False, None)."""
        cur = self._cursor()
        if cur is None:
            return False, None
        try:
            cur.execute(f"SELECT {', '.join(_COLUMNS)} FROM characterProfiles WHERE name = ?", (name,))
            row = cur.fetchone()
            cur.close()
            return True, (dict(row) if row is not None else None)
        except sqlite3.Error as e:
            print(f"❌ 캐릭터 프로필 조회 실패: {e}")
            return False, None
        finally:
            self.close()

    def save_character_profile(self, name: str, fields: dict, overwrite: bool):
        """프로필을 저장한다 → "created"·"updated"·"exists"(같은 이름이 있는데 overwrite가 아님)·"full"(상한) 또는 None(실패).

        fields는 PROFILE_FIELDS 칸 → 저장할 값(JSON 칸은 문자열). 없는 칸은 빈 값으로 둔다. 한 트랜잭션이다."""
        cur = self._cursor()
        if cur is None:
            return None
        values = [fields.get(col, "{}" if col in JSON_FIELDS else "") for col in PROFILE_FIELDS]
        try:
            exists = cur.execute("SELECT 1 FROM characterProfiles WHERE name = ?", (name,)).fetchone() is not None
            if exists and not overwrite:
                return "exists"
            if exists:
                assigns = ", ".join(f"{col} = ?" for col in PROFILE_FIELDS)
                cur.execute(f"UPDATE characterProfiles SET {assigns}, saved_at = ? WHERE name = ?",
                            (*values, _now_str(), name))
                result = "updated"
            else:
                if cur.execute("SELECT COUNT(*) FROM characterProfiles").fetchone()[0] >= PROFILES_MAX:
                    return "full"
                cur.execute(f"INSERT INTO characterProfiles ({', '.join(_COLUMNS)}) "
                            f"VALUES ({', '.join('?' for _ in _COLUMNS)})", (name, *values, _now_str()))
                result = "created"
            self.connection.commit()
            cur.close()
            return result
        except sqlite3.Error as e:
            print(f"❌ 캐릭터 프로필 저장 실패: {e}")
            try:
                self.connection.rollback()
            except sqlite3.Error:
                pass
            return None
        finally:
            self.close()

    def delete_character_profile(self, name: str):
        """이름으로 프로필을 지운다 → 지웠으면 True, 없는 이름이면 False, DB 실패면 None."""
        cur = self._cursor()
        if cur is None:
            return None
        try:
            cur.execute("DELETE FROM characterProfiles WHERE name = ?", (name,))
            deleted = cur.rowcount > 0
            self.connection.commit()
            cur.close()
            return deleted
        except sqlite3.Error as e:
            print(f"❌ 캐릭터 프로필 삭제 실패: {e}")
            return None
        finally:
            self.close()
