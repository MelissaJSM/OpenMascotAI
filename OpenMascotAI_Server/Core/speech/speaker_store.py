# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/speaker_store.py
# 화자 등록 프로필의 프로세스 내 캐시 + DB 접근 + 상태 요약.
# 쓰는 주체는 이 서버 프로세스뿐이므로 첫 조회 후 캐시하고, 등록/삭제가 캐시를 갱신한다.
# asyncio.to_thread로 여러 스레드에서 불리므로 락으로 직렬화한다.
# app.py의 /speaker 라우트(상태·판정·등록·삭제)가 status/active_profile/save/clear를 to_thread로 부른다.
# EN: Process-local cache over the enrolled speaker profile stored in the DB — status(), active_profile(),
#     save(), clear(). Lock-serialized; used by the /speaker routes in server/app.py via asyncio.to_thread.
# ──────────────────────────────────────────────────────────────────────────────
import threading

import Core.runtime.server_config as server_config
from Core.speech import speaker
from Core.db.sql import DatabaseManager

_lock = threading.Lock()
_cache = {"loaded": False, "profile": {}}


def invalidate():
    """캐시를 비워 다음 get()이 DB를 다시 읽게 한다(테스트·외부 DB 변경 뒤)."""
    with _lock:
        _cache["loaded"] = False
        _cache["profile"] = {}


def get() -> dict:
    """등록 프로필 dict(미등록이면 {}). 첫 호출에만 DB를 읽고 이후는 캐시. 반환 dict는 캐시 객체 그대로라 수정하지 말 것.
    DB를 읽지 못했으면(잠김·연결 실패) 이번만 {}를 돌려주고 캐시하지 않는다 — 다음 호출이 다시 읽는다. 그 {}를 '등록 없음'으로
    캐시하면 등록해 둔 '내 목소리만 듣기'가 서버를 끌 때까지 풀린다(점검 2026-11-17 S-10)."""
    with _lock:
        if not _cache["loaded"]:
            db = DatabaseManager()
            profile = db.fetch_speaker_profile() or {}
            if getattr(db, "speaker_read_failed", False):
                return {}
            _cache["profile"] = profile
            _cache["loaded"] = True
        return _cache["profile"]


def save(profile: dict) -> bool:
    """프로필을 DB에 저장하고 성공하면 캐시도 갱신한다. 반환은 DB 저장 성공 여부."""
    with _lock:
        ok = DatabaseManager().save_speaker_profile(profile)
        if ok:
            _cache["profile"] = dict(profile)
            _cache["loaded"] = True
        return ok


def clear() -> bool:
    """등록 해제 — 빈 프로필을 저장한다."""
    return save({})


def active_profile():
    """판정에 쓸 프로필 — 등록됐고 현재 모델로 만든 것일 때만. 아니면 None."""
    p = get()
    if speaker.is_enrolled(p) and not speaker.is_stale(p, server_config.SPEAKER.MODEL_FILE):
        return p
    return None


def status() -> dict:
    """/hb/state·설정 UI용 상태 요약 — speaker_enrolled(현재 모델로 등록됨)·speaker_stale(다른 모델로 등록됨)·speaker_ready(모델 파일 있음)."""
    p = get()
    stale = speaker.is_stale(p, server_config.SPEAKER.MODEL_FILE)
    return {
        "speaker_enrolled": speaker.is_enrolled(p) and not stale,
        "speaker_stale": stale,
        "speaker_ready": speaker.is_ready(),
    }
