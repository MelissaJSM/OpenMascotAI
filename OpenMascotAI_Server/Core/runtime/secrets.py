# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/secrets.py
# 외부 LLM API 키 저장(스펙 2026-09-10 llm-api-mode §3-2).
#   · 위치 data/secrets.json — DB·설정 스냅샷·로그 어디에도 키를 넣지 않는다(3경로 평문 노출 차단).
#   · Windows: DPAPI(CryptProtectData, 현재 사용자 범위)로 암호화. 리눅스: 평문 + 파일 권한 600.
#   · 프리셋별로 따로 기억한다 — 프리셋을 오가도 재입력이 없다.
#   · 메인 서버와 관리 서버가 같은 파일을 본다: mtime이 바뀌면 다시 읽는다(요청마다 stat 1회).
#   · 어떤 실패(손상·복호화 불가)도 예외를 내지 않고 None — 램프/힌트가 사용자에게 알린다.
# ──────────────────────────────────────────────────────────────────────────────
import base64
import json
import logging
import os
import sys
import threading
from typing import Optional

from Core.runtime.ui_text import ui_text

logger = logging.getLogger("system.secrets")

SECRETS_PATH = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "data", "secrets.json"))
_IS_WINDOWS = sys.platform == "win32"
_lock = threading.Lock()
_cache: Optional[dict] = None
_cache_mtime: Optional[float] = None
_warned: set = set()


def reset_cache() -> None:
    """테스트·경로 교체용."""
    global _cache, _cache_mtime, _warned
    _cache = None
    _cache_mtime = None
    _warned = set()


def mask(key) -> str:
    """UI 힌트용 — 뒤 4자만 남긴다(짧으면 전부 가린다)."""
    if not key:
        return ""
    s = str(key)
    return "••••" + s[-4:] if len(s) > 4 else "••••"


# ── DPAPI ────────────────────────────────────────────────────────────────────
def _dpapi(data: bytes, protect: bool) -> bytes:
    import ctypes
    import ctypes.wintypes as wt

    crypt32 = ctypes.WinDLL("crypt32", use_last_error=True)
    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    crypt32.CryptProtectData.restype = wt.BOOL
    crypt32.CryptUnprotectData.restype = wt.BOOL

    class DATA_BLOB(ctypes.Structure):
        _fields_ = [("cbData", wt.DWORD), ("pbData", ctypes.POINTER(ctypes.c_char))]

    buf = ctypes.create_string_buffer(data, len(data))
    inp = DATA_BLOB(len(data), ctypes.cast(buf, ctypes.POINTER(ctypes.c_char)))
    out = DATA_BLOB()
    fn = crypt32.CryptProtectData if protect else crypt32.CryptUnprotectData
    ok = fn(ctypes.byref(inp), None, None, None, None, 0, ctypes.byref(out))
    if not ok:
        raise OSError(f"DPAPI {'protect' if protect else 'unprotect'} 실패 (WinError {ctypes.get_last_error()})")   # loc-ignore — OS 오류(로그)
    try:
        return ctypes.string_at(out.pbData, out.cbData)
    finally:
        kernel32.LocalFree(out.pbData)


def _encode(key: str) -> dict:
    raw = key.encode("utf-8")
    if _IS_WINDOWS:
        return {"scheme": "dpapi", "data": base64.b64encode(_dpapi(raw, True)).decode("ascii")}
    return {"scheme": "plain", "data": base64.b64encode(raw).decode("ascii")}


def _decode(entry: dict) -> Optional[str]:
    try:
        blob = base64.b64decode(str(entry.get("data", "")))
        scheme = entry.get("scheme")
        if scheme == "dpapi":
            if not _IS_WINDOWS:
                return None
            return _dpapi(blob, False).decode("utf-8")
        if scheme == "plain":
            return blob.decode("utf-8")
    except Exception as e:      # noqa: BLE001 — 손상·다른 계정 암호문: None으로 강등
        _warn_once(f"API 키 복호화 실패: {e}")   # loc-ignore — 로그
    return None


def _warn_once(msg: str) -> None:
    if msg not in _warned:
        _warned.add(msg)
        logger.warning(msg)


# ── 파일 ─────────────────────────────────────────────────────────────────────
def _load() -> dict:
    """캐시된 파일 내용. mtime이 바뀌었으면 다시 읽는다. 없거나 손상이면 빈 구조."""
    global _cache, _cache_mtime
    try:
        mtime = os.path.getmtime(SECRETS_PATH)
    except OSError:
        _cache, _cache_mtime = {"version": 1, "api_keys": {}}, None
        return _cache
    if _cache is not None and _cache_mtime == mtime:
        return _cache
    try:
        with open(SECRETS_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
        if not isinstance(data, dict) or not isinstance(data.get("api_keys"), dict):
            raise ValueError("구조 불일치")   # loc-ignore — 로그로만 간다
    except Exception as e:      # noqa: BLE001
        _warn_once(f"secrets.json 읽기 실패 — 빈 것으로 취급: {e}")   # loc-ignore — 로그
        data = {"version": 1, "api_keys": {}}
    _cache, _cache_mtime = data, mtime
    return data


def _save(data: dict) -> None:
    """디스크에 쓴다. os.replace가 실패하면(다른 프로세스 점유·백신 등) .tmp를 지우고
    그대로 예외를 올린다 — 이때 _cache는 절대 건드리지 않는다(호출자가 만든 복사본만 손상됨)."""
    global _cache, _cache_mtime
    os.makedirs(os.path.dirname(SECRETS_PATH), exist_ok=True)
    tmp = SECRETS_PATH + ".tmp"
    old_umask = os.umask(0o077)
    try:
        try:
            with open(tmp, "w", encoding="utf-8") as f:
                json.dump(data, f, ensure_ascii=False, indent=2)
            os.replace(tmp, SECRETS_PATH)
        except Exception:
            try:
                os.remove(tmp)
            except OSError:
                pass
            raise
    finally:
        os.umask(old_umask)
    if not _IS_WINDOWS:
        os.chmod(SECRETS_PATH, 0o600)
    # os.replace가 성공한 뒤에만 캐시를 새 내용으로 갱신한다.
    _cache, _cache_mtime = data, os.path.getmtime(SECRETS_PATH)


# ── 공개 API ─────────────────────────────────────────────────────────────────
def get_api_key(preset: str) -> Optional[str]:
    with _lock:
        entry = _load()["api_keys"].get(str(preset))
    if not isinstance(entry, dict):
        return None
    return _decode(entry) or None


def set_api_key(preset: str, key: str) -> None:
    key = str(key or "").strip()
    if not key:
        raise ValueError("빈 키는 저장하지 않는다 — delete_api_key를 쓴다")   # loc-ignore — 호출 계약 위반(라우트가 빈 키를 먼저 거른다)
    # 개행·제어문자가 든 키는 requests가 InvalidHeader로 거부하면서 헤더 값(=키)을 오류 메시지에
    # 되비춘다 — 그 문자열이 /api/llm/test 응답으로 새나가지 않게 저장 단계에서 막는다.
    if any(ch.isspace() or ord(ch) < 32 or ch == "\x7f" for ch in key):
        raise ValueError(ui_text("키에 공백·개행·제어문자가 있습니다"))
    with _lock:
        cur = _load()
        data = {**cur, "api_keys": dict(cur["api_keys"])}   # 저장 실패 시 공유 캐시가 오염되지 않도록 복사본에서 작업
        data["api_keys"][str(preset)] = _encode(key)
        _save(data)


def delete_api_key(preset: str) -> None:
    with _lock:
        cur = _load()
        data = {**cur, "api_keys": dict(cur["api_keys"])}   # 저장 실패 시 공유 캐시가 오염되지 않도록 복사본에서 작업
        data["api_keys"].pop(str(preset), None)
        _save(data)


def has_api_key(preset: str) -> bool:
    return get_api_key(preset) is not None


def key_hint(preset: str) -> str:
    return mask(get_api_key(preset))
