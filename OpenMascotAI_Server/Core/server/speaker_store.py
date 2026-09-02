# ──────────────────────────────────────────────────────────────────────────────
# Core/server/speaker_store.py
# 화자 등록 프로필의 프로세스 내 캐시 + DB 접근 + 상태 요약.
# 쓰는 주체는 이 서버 프로세스뿐이므로 첫 조회 후 캐시하고, 등록/삭제가 캐시를 갱신한다.
# ──────────────────────────────────────────────────────────────────────────────
import Core.runtime.server_config as server_config
from Core.ai import speaker
from Core.db.sql import DatabaseManager

_cache = {"loaded": False, "profile": {}}


def invalidate():
    _cache["loaded"] = False
    _cache["profile"] = {}


def get() -> dict:
    if not _cache["loaded"]:
        _cache["profile"] = DatabaseManager().fetch_speaker_profile() or {}
        _cache["loaded"] = True
    return _cache["profile"]


def save(profile: dict) -> bool:
    ok = DatabaseManager().save_speaker_profile(profile)
    if ok:
        _cache["profile"] = dict(profile)
        _cache["loaded"] = True
    return ok


def clear() -> bool:
    return save({})


def active_profile():
    """판정에 쓸 프로필 — 등록됐고 현재 모델로 만든 것일 때만. 아니면 None."""
    p = get()
    if speaker.is_enrolled(p) and not speaker.is_stale(p, server_config.SPEAKER.MODEL_FILE):
        return p
    return None


def status() -> dict:
    p = get()
    stale = speaker.is_stale(p, server_config.SPEAKER.MODEL_FILE)
    return {
        "speaker_enrolled": speaker.is_enrolled(p) and not stale,
        "speaker_stale": stale,
        "speaker_ready": speaker.is_ready(),
    }
