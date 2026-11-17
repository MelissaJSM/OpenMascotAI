# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/secrets.py
# 외부 LLM API 키 저장(스펙 2026-09-10 llm-api-mode §3-2)과 메인·음성 파일 서버의 선택형 접속 토큰(보안 S2 2단계).
#   · 위치 data/secrets.json — DB·설정 스냅샷·로그 어디에도 키를 넣지 않는다(3경로 평문 노출 차단).
#   · Windows: DPAPI(CryptProtectData, 현재 사용자 범위)로 암호화. 리눅스: 평문 + 파일 권한 600.
#   · 프리셋별로 따로 기억한다 — 프리셋을 오가도 재입력이 없다. 접속 토큰은 최상위 access_token 항목 하나(없으면 꺼짐).
#   · 메인 서버와 관리 서버가 같은 파일을 본다: mtime이 바뀌면 다시 읽는다(요청마다 stat 1회). 접속 토큰은 요청마다
#     검사하므로 파일이 그대로인 동안 한 번 푼 값을 쓴다(_token_memo).
#   · 어떤 실패(손상·복호화 불가)도 예외를 내지 않고 None — 램프/힌트가 사용자에게 알린다.
#   · 파일은 있는데 읽지 못한 것은 캐시하지 않는다(다음 호출이 다시 읽는다) — 그동안 접속 토큰은 '꺼짐'이 아니라 '읽을 수 없음'
#     (다른 기기 거부)으로 본다(점검 2026-11-17 S-11).
# 부르는 곳: Core/manager/routes/llm_api.py·routes/config.py(키·토큰 저장·삭제·힌트), Core/llm/providers/*(요청 시
# get_api_key), Core/manager/supervisor_launch.py, Core/runtime/access_guard.py(접속 토큰 검사).
# 공개 API는 모두 _lock으로 직렬화되어 여러 스레드에서 불러도 된다.
# EN: Storage for external LLM API keys and the optional server access token in data/secrets.json —
#     DPAPI-encrypted per user on Windows, plain + mode 600 elsewhere; one entry per provider preset plus a single
#     access_token entry. Shared by the main and manager servers (mtime-based reload; the decrypted access token is
#     memoized per file version). Read failures degrade to None, never raise. Used by routes, providers, access_guard.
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
# 마지막 _load가 '파일은 있는데 읽지 못함'이었으면 그 예외(아니면 None) — 접속 토큰 검사가 이것을 '꺼짐'으로 열지 않게 보고
# (access_token_status), 저장하는 쪽은 열기 실패(OSError)면 덮어쓰지 않는다(_load_for_write).
_unreadable: Optional[BaseException] = None
_warned: set = set()
# 접속 토큰 항목 이름(secrets.json 최상위) — API 키 표(api_keys)와 섞이지 않는다.
_ACCESS_TOKEN_KEY = "access_token"
# 마지막으로 푼 접속 토큰 — (파일 판본 표시, 평문 또는 None). 판본은 (경로, mtime, 캐시 객체 id)라 파일이 바뀌면 다시 푼다.
_token_memo: tuple = (None, None)


def reset_cache() -> None:
    """테스트·경로 교체용."""
    global _cache, _cache_mtime, _unreadable, _warned, _token_memo
    _cache = None
    _cache_mtime = None
    _unreadable = None
    _warned = set()
    _token_memo = (None, None)


def mask(key) -> str:
    """UI 힌트용 — 뒤 4자만 남긴다(짧으면 전부 가린다)."""
    if not key:
        return ""
    s = str(key)
    return "••••" + s[-4:] if len(s) > 4 else "••••"


# ── DPAPI ────────────────────────────────────────────────────────────────────
def _dpapi(data: bytes, protect: bool) -> bytes:
    """Windows DPAPI로 바이트를 암호화(protect=True)/복호화(protect=False)한다.

    현재 사용자 범위(CRYPTPROTECT 기본)라 다른 계정·다른 PC에서는 복호화가 실패한다 — 그 경우
    OSError를 던지고 호출자(_decode)가 None으로 강등한다. 윈도우 전용(crypt32 로드).
    """
    import ctypes
    import ctypes.wintypes as wt

    crypt32 = ctypes.WinDLL("crypt32", use_last_error=True)
    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    crypt32.CryptProtectData.restype = wt.BOOL
    crypt32.CryptUnprotectData.restype = wt.BOOL

    class DATA_BLOB(ctypes.Structure):
        """Win32 DATA_BLOB(길이 + 바이트 포인터) — CryptProtectData/CryptUnprotectData 입출력 구조체."""
        _fields_ = [("cbData", wt.DWORD), ("pbData", ctypes.POINTER(ctypes.c_char))]

    # 출력 버퍼는 OS가 LocalAlloc으로 잡아 주므로 복사한 뒤 반드시 LocalFree로 돌려준다(finally).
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
    """평문 키 → 파일에 넣을 {"scheme", "data"} 항목. Windows는 dpapi, 그 외는 plain(base64만)."""
    raw = key.encode("utf-8")
    if _IS_WINDOWS:
        return {"scheme": "dpapi", "data": base64.b64encode(_dpapi(raw, True)).decode("ascii")}
    return {"scheme": "plain", "data": base64.b64encode(raw).decode("ascii")}


def _decode(entry: dict) -> Optional[str]:
    """파일 항목 → 평문 키. 알 수 없는 scheme·리눅스에서 만난 dpapi 항목·복호화 실패는 None(경고 1회)."""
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
        # 윈도우 재설치·다른 PC로 옮긴 data/secrets.json이 가장 흔한 원인(2026-10-10 서버 포맷 실사례) — 할 일을 같이 적는다.
        _warn_once(f"API 키 복호화 실패 — 다른 PC나 다른 Windows 계정에서 만든 data/secrets.json입니다. "   # loc-ignore — 로그
                   f"관리 패널에서 API 키·접속 토큰을 다시 입력하세요 ({e})")
    return None


def _warn_once(msg: str) -> None:
    """같은 경고를 프로세스당 한 번만 남긴다 — 요청마다 _load가 불리므로 로그 도배를 막는다."""
    if msg not in _warned:
        _warned.add(msg)
        logger.warning(msg)


# ── 파일 ─────────────────────────────────────────────────────────────────────
def _load() -> dict:
    """캐시된 파일 내용. mtime이 바뀌었으면 다시 읽는다. 없거나 손상이면 빈 구조.

    파일은 있는데 읽지 못했으면(다른 프로세스가 바꾸는 순간의 열기 실패·손상) 빈 구조를 돌려주되 캐시하지 않고 _unreadable을
    세운다 — 다음 호출이 다시 읽는다. 예전에는 그 빈 구조를 mtime과 함께 캐시해, 파일이 다시 바뀔 때까지 저장된 키가 없는
    것으로, 접속 토큰이 꺼진 것으로 굳었다(점검 2026-11-17 S-11)."""
    global _cache, _cache_mtime, _unreadable
    try:
        mtime = os.path.getmtime(SECRETS_PATH)
    except FileNotFoundError:
        _cache, _cache_mtime, _unreadable = {"version": 1, "api_keys": {}}, None, None
        return _cache
    except OSError as e:        # 파일이 없는 것이 아니라 지금 볼 수 없다(권한·잠김) — '없음'으로 굳히지 않는다
        _warn_once(f"secrets.json 읽기 실패 — 이번만 빈 것으로 취급하고 다음에 다시 읽습니다: {e}")   # loc-ignore — 로그
        _cache, _cache_mtime, _unreadable = None, None, e
        return {"version": 1, "api_keys": {}}
    if _cache is not None and _cache_mtime == mtime:
        return _cache
    try:
        with open(SECRETS_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
        if not isinstance(data, dict) or not isinstance(data.get("api_keys"), dict):
            raise ValueError("구조 불일치")   # loc-ignore — 로그로만 간다
    except Exception as e:      # noqa: BLE001
        _warn_once(f"secrets.json 읽기 실패 — 이번만 빈 것으로 취급하고 다음에 다시 읽습니다: {e}")   # loc-ignore — 로그
        _cache, _cache_mtime, _unreadable = None, None, e
        return {"version": 1, "api_keys": {}}
    _cache, _cache_mtime, _unreadable = data, mtime, None
    return data


def _load_for_write() -> dict:
    """저장하는 쪽이 고쳐 쓸 현재 내용. 파일은 있는데 지금 열 수 없으면(OSError — 다른 프로그램이 잡고 있음·권한) 그 예외를 올려
    저장을 멈춘다 — 빈 것으로 보고 새로 쓰면 읽지 못한 다른 항목(접속 토큰·다른 서비스의 키)이 지워져, 접속 토큰이 말없이 꺼진다
    (점검 2026-11-17 S-11). 내용이 깨진 파일(JSON이 아님·구조 불일치)은 지금처럼 빈 구조에서 새로 쓴다(고칠 길이 그것뿐이다)."""
    data = _load()
    if isinstance(_unreadable, OSError):
        raise _unreadable
    return data


def _save(data: dict) -> None:
    """디스크에 쓴다. os.replace가 실패하면(다른 프로세스 점유·백신 등) .tmp를 지우고
    그대로 예외를 올린다 — 이때 _cache는 절대 건드리지 않는다(호출자가 만든 복사본만 손상됨)."""
    global _cache, _cache_mtime, _unreadable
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
    # os.replace가 성공한 뒤에만 캐시를 새 내용으로 갱신한다(읽지 못하던 파일을 새로 썼으면 그 표시도 내린다).
    _cache, _cache_mtime, _unreadable = data, os.path.getmtime(SECRETS_PATH), None


# ── 공개 API ─────────────────────────────────────────────────────────────────
def get_api_key(preset: str) -> Optional[str]:
    """프리셋의 평문 API 키. 없거나 복호화 불가면 None. 로그·응답에 절대 그대로 싣지 않는다(힌트는 key_hint)."""
    with _lock:
        entry = _load()["api_keys"].get(str(preset))
    if not isinstance(entry, dict):
        return None
    return _decode(entry) or None


def set_api_key(preset: str, key: str) -> None:
    """프리셋의 키를 암호화해 저장한다.

    빈 키·공백/제어문자가 든 키는 ValueError(라우트가 400으로 바꾼다). 저장 실패(os.replace 예외)는
    그대로 올라가며 이때 캐시는 오염되지 않는다(_save 참고).
    """
    key = str(key or "").strip()
    if not key:
        raise ValueError("빈 키는 저장하지 않는다 — delete_api_key를 쓴다")   # loc-ignore — 호출 계약 위반(라우트가 빈 키를 먼저 거른다)
    # 개행·제어문자가 든 키는 requests가 InvalidHeader로 거부하면서 헤더 값(=키)을 오류 메시지에
    # 되비춘다 — 그 문자열이 /api/llm/test 응답으로 새나가지 않게 저장 단계에서 막는다.
    if any(ch.isspace() or ord(ch) < 32 or ch == "\x7f" for ch in key):
        raise ValueError(ui_text("키에 공백·개행·제어문자가 있습니다"))
    with _lock:
        cur = _load_for_write()
        data = {**cur, "api_keys": dict(cur["api_keys"])}   # 저장 실패 시 공유 캐시가 오염되지 않도록 복사본에서 작업
        data["api_keys"][str(preset)] = _encode(key)
        _save(data)


def delete_api_key(preset: str) -> None:
    """프리셋의 키 항목을 지우고 저장한다. 없는 프리셋이어도 예외 없이 파일을 다시 쓴다."""
    with _lock:
        cur = _load_for_write()
        data = {**cur, "api_keys": dict(cur["api_keys"])}   # 저장 실패 시 공유 캐시가 오염되지 않도록 복사본에서 작업
        data["api_keys"].pop(str(preset), None)
        _save(data)


def has_api_key(preset: str) -> bool:
    """프리셋에 복호화 가능한 키가 있으면 True(램프 표시용)."""
    return get_api_key(preset) is not None


def key_hint(preset: str) -> str:
    """UI 힌트용 마스킹 문자열(뒤 4자만). 키가 없으면 빈 문자열."""
    return mask(get_api_key(preset))


# ── 접속 토큰(보안 S2 2단계) ─────────────────────────────────────────────────
def access_token_status() -> tuple:
    """(켜짐, 평문) — 켜짐은 토큰 항목이 있는가, 평문은 푼 값(읽을 수 없으면 None). 다른 계정에서 만든 파일처럼 항목은 있는데
    풀 수 없으면 (True, None)이다 — 접속 검사는 이때 '꺼짐'으로 열지 않고 다른 기기를 모두 거부한다(access_guard.check).
    파일은 있는데 읽지 못했을 때도(잠김·손상 — 토큰이 있었는지 알 수 없다) 같은 (True, None)이고 기억해 두지 않는다 — 읽기
    실패 한 번에 접속 검사가 열리지 않게(점검 2026-11-17 S-11). 손상된 채 남은 파일은 관리 패널에서 접속 코드를 새로 만들거나
    끄면 새로 쓰인다.
    다른 기기의 요청마다 불리므로 파일 판본이 그대로면 한 번 푼 값을 다시 쓴다."""
    global _token_memo
    with _lock:
        data = _load()
        if _unreadable is not None:
            return (True, None)
        stamp = (SECRETS_PATH, _cache_mtime, id(data))
        if _cache_mtime is not None and _token_memo[0] == stamp:
            return _token_memo[1]
        entry = data.get(_ACCESS_TOKEN_KEY)
    status = (True, _decode(entry) or None) if isinstance(entry, dict) else (False, None)
    with _lock:
        _token_memo = (stamp, status)
    return status


def get_access_token() -> Optional[str]:
    """메인·음성 파일 서버의 접속 토큰 평문. 꺼져 있거나(항목 없음) 읽을 수 없으면 None — 로그·응답에 싣지 않는다(힌트는
    access_token_hint)."""
    return access_token_status()[1]


def set_access_token(token: str) -> None:
    """접속 토큰을 암호화해 저장한다(켜기·바꾸기). 빈 값·공백/제어문자는 ValueError — 길이·문자 집합은 저장 경로
    (관리 API config_service.access_token_problem)가 먼저 본다. 저장 실패는 그대로 올라가고 캐시는 오염되지 않는다."""
    token = str(token or "")
    if not token.strip() or any(ch.isspace() or ord(ch) < 32 or ch == "\x7f" for ch in token):
        raise ValueError("접속 토큰 형식이 아니다 — 저장 경로가 먼저 거른다")   # loc-ignore — 호출 계약 위반(라우트가 먼저 거른다)
    with _lock:
        cur = _load_for_write()
        data = {**cur, "api_keys": dict(cur["api_keys"]), _ACCESS_TOKEN_KEY: _encode(token)}
        _save(data)


def delete_access_token() -> None:
    """접속 토큰 항목을 지우고 저장한다(끄기) — API 키는 그대로. 토큰이 없어도 예외 없이 파일을 다시 쓴다."""
    with _lock:
        cur = _load_for_write()
        data = {k: v for k, v in cur.items() if k != _ACCESS_TOKEN_KEY}
        data["api_keys"] = dict(cur["api_keys"])
        _save(data)


def access_token_hint() -> str:
    """UI 힌트용 접속 토큰 마스킹(뒤 4자만). 꺼져 있으면 빈 문자열."""
    return mask(get_access_token())
