# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/access_guard.py
# 메인 서버(3545)·음성 파일 서버(3546)의 선택형 접속 토큰(보안 S2 2단계, 계획 G4). 토큰은 Core/runtime/secrets.py의
# access_token 항목(관리 패널에서 켜고 끈다) — 없으면 꺼짐이고 지금처럼 동작한다.
#   · 켜져 있으면 루프백이 아닌 요청은 토큰이 맞아야 한다: HTTP는 Authorization: Bearer, WebSocket은 그 헤더나 쿼리 token=,
#     음성 파일 서버는 쿼리 token=(헤더도 받는다). 루프백 요청은 토큰 없이 통과한다(같은 컴퓨터의 클라이언트·관리 패널).
#   · 비교는 hmac.compare_digest(상수 시간). 주소별로 FAILURE_WINDOW_SEC 안에 FAILURE_LIMIT번 틀리면 창이 지날 때까지 거부한다.
#   · 거부 로그에는 주소와 횟수만 남긴다. 쿼리의 token=은 판정 전에 scope에서 지운다 — uvicorn 접근 로그가 같은 scope로
#     주소를 찍으므로 토큰 값이 로그에 남지 않는다(토큰을 꺼 둔 서버도 지운다). 같은 지우기 함수(strip_query_key)를 /ws 진입점도
#     쓴다 — 기기 이름(name=)을 accept 전에 scope 쿼리에서 지워 수락/거절 로그에 남기지 않는다(스펙 2026-10-13 §5-4).
#   · 항목은 있는데 풀 수 없는 토큰(다른 계정의 파일 등)은 꺼짐으로 보지 않는다 — 다른 기기를 모두 거부한다.
# Origin 가드(Core/runtime/origin_guard)를 대신하지 않고 그 바깥에 하나 더 둔다. 부르는 곳: Core/server/app.py(미들웨어),
# Core/speech/audio_store.py(음성 파일 요청), Core/server/notify_trigger.py(외부 트리거의 루프백 판정),
# Core/manager/routes/config.py(바인드 주소가 다른 기기를 받는가).
# EN: Optional access token for the main server and the audio file server. When set (secrets.json access_token),
#     non-loopback requests must present it (HTTP Bearer; WebSocket Bearer or ?token=; audio ?token=). Loopback stays
#     exempt. Constant-time compare, per-address failure window, logs carry only address and count, and ?token= is
#     stripped from the ASGI scope before anything (including uvicorn's access log) sees it. The same helper
#     (strip_query_key) scrubs the device name (?name=) at the /ws entry point before accept.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import hmac
import ipaddress
import logging
import math
import threading
import time
from collections import OrderedDict, deque
from typing import Optional
from urllib.parse import unquote_plus, urlsplit

from starlette.responses import JSONResponse

from Core.runtime import secrets

logger = logging.getLogger("server.access")

TOKEN_QUERY_KEY = "token"          # WebSocket·음성 파일 URL의 쿼리 이름
FAILURE_LIMIT = 10                 # 창 안에서 이만큼 틀리면 거부
FAILURE_WINDOW_SEC = 60.0          # 주소별 실패 기록 창(초)
TRACKED_ADDRESSES_MAX = 256        # 실패 기록을 들고 있을 주소 수 — 넘치면 가장 오래 안 본 주소부터 잊는다

# 판정 결과
OK, UNAUTHORIZED, RATE_LIMITED = "ok", "unauthorized", "rate_limited"

_LOOPBACK_NAMES = frozenset({"localhost"})


def is_loopback(host) -> bool:
    """접속한 쪽 주소가 루프백 IP인가 — 이름·빈 값·와일드카드·해석할 수 없는 값은 False(면제하지 않는다)."""
    if not isinstance(host, str) or not host:
        return False
    try:
        return ipaddress.ip_address(host.split("%", 1)[0]).is_loopback
    except ValueError:
        return False


def bind_allows_remote(host) -> bool:
    """바인드 주소가 다른 기기의 접속을 받는가 — 루프백 주소·localhost만 아니면 받는다(0.0.0.0·::·LAN 주소·이름·빈 값)."""
    value = str(host or "").strip().lower()
    if value.startswith("[") and value.endswith("]"):
        value = value[1:-1]
    if value in _LOOPBACK_NAMES:
        return False
    try:
        return not ipaddress.ip_address(value).is_loopback
    except ValueError:
        return True


def parse_bearer(value) -> Optional[str]:
    """Authorization 헤더 값에서 Bearer 토큰을 꺼낸다(방식 이름은 대소문자 무시). 없거나 다른 방식이면 None."""
    if not isinstance(value, str):
        return None
    scheme, _, rest = value.strip().partition(" ")
    if scheme.lower() != "bearer":
        return None
    return rest.strip() or None


def strip_query_key(query: bytes, key: str) -> tuple:
    """쿼리 문자열(바이트)에서 key= 항목을 모두 뺀다 → (첫 값(unquote) 또는 None, 나머지 쿼리). 다른 항목은 원래 바이트 그대로
    둔다(인코딩을 다시 하지 않는다). 항목이 없으면 입력 객체를 그대로 돌려준다. 접속 토큰(token=)과 기기 이름(name=)처럼
    uvicorn 접근 로그에 찍히면 안 되는 값을 accept 전에 scope에서 지울 때 쓴다(스펙 2026-10-13 §5-4)."""
    if not query:
        return None, query or b""
    parts = query.split(b"&")
    first, kept = None, []
    for part in parts:
        item_key, sep, item_value = part.partition(b"=")
        if unquote_plus(item_key.decode("latin-1")) == key:
            if first is None:
                first = unquote_plus(item_value.decode("latin-1")) if sep else ""
            continue
        kept.append(part)
    if len(kept) == len(parts):
        return None, query
    return first, b"&".join(kept)


def strip_query_token(query: bytes) -> tuple:
    """쿼리 문자열(바이트)에서 token= 항목을 모두 뺀다 → (첫 token 값 또는 None, 나머지 쿼리) — strip_query_key(TOKEN_QUERY_KEY)."""
    return strip_query_key(query, TOKEN_QUERY_KEY)


def query_token(target) -> Optional[str]:
    """요청 대상 문자열(경로?쿼리)의 token= 값 — 음성 파일 서버(http.server의 self.path)용. 없으면 None."""
    try:
        query = urlsplit(str(target or "")).query
    except ValueError:
        return None
    return strip_query_token(query.encode("latin-1", "ignore"))[0]


class FailureLimiter:
    """주소별 실패 시각 창 — window초 안에 limit번 실패하면 가장 오래된 실패가 창을 벗어날 때까지 거부한다.
    거부된 시도는 다시 세지 않으므로, 몰아친 뒤에는 창마다 많아야 limit번만 시도할 수 있다. 스레드 안전(음성 파일 서버
    스레드와 메인 이벤트 루프가 같이 쓴다)."""

    def __init__(self, limit: int = FAILURE_LIMIT, window: float = FAILURE_WINDOW_SEC,
                 clock=time.monotonic, max_tracked: int = TRACKED_ADDRESSES_MAX):
        """limit·window: 위 규칙. clock: 단조 시계(테스트가 바꾼다). max_tracked: 기록을 들고 있을 주소 수 상한."""
        self.limit = limit
        self.window = window
        self._clock = clock
        self._max = max_tracked
        self._fails: OrderedDict = OrderedDict()      # 주소 → 실패 시각 deque(오래된 순)
        self._lock = threading.Lock()

    def _recent(self, host: str, now: float):
        """(잠금 안에서) 창 밖으로 나간 실패를 버린 주소의 실패 목록 — 남은 것이 없으면 기록을 지우고 None."""
        fails = self._fails.get(host)
        if fails is None:
            return None
        while fails and now - fails[0] >= self.window:
            fails.popleft()
        if not fails:
            del self._fails[host]
            return None
        return fails

    def blocked(self, host: str) -> float:
        """막혀 있으면 풀릴 때까지 남은 초(0보다 큼), 아니면 0."""
        with self._lock:
            now = self._clock()
            fails = self._recent(host, now)
            if fails is None or len(fails) < self.limit:
                return 0
            return max(0.001, self.window - (now - fails[0]))

    def record_failure(self, host: str) -> int:
        """실패 한 번을 적고, 창 안의 실패 횟수를 돌려준다."""
        with self._lock:
            now = self._clock()
            fails = self._recent(host, now)
            if fails is None:
                fails = deque()
                self._fails[host] = fails
            fails.append(now)
            self._fails.move_to_end(host)
            while len(self._fails) > self._max:
                self._fails.popitem(last=False)
            return len(fails)

    def reset(self, host: str) -> None:
        """맞는 토큰을 낸 주소의 실패 기록을 지운다."""
        with self._lock:
            self._fails.pop(host, None)

    def tracked(self) -> int:
        """지금 기록을 들고 있는 주소 수(테스트·진단용)."""
        with self._lock:
            return len(self._fails)

    def clear(self) -> None:
        """모든 기록을 지운다(테스트용)."""
        with self._lock:
            self._fails.clear()


limiter = FailureLimiter()
_unreadable_warned = False        # '토큰을 풀 수 없다' 경고는 프로세스당 한 번


def reset_for_tests() -> None:
    """테스트용 — 주소별 실패 기록과 한 번만 찍는 경고 표시를 비운다."""
    global _unreadable_warned
    limiter.clear()
    _unreadable_warned = False


def token_enabled() -> bool:
    """접속 토큰이 켜져 있는가(항목이 있으면 켜짐 — 풀 수 없는 항목도 켜짐)."""
    return bool(secrets.access_token_status()[0])


def auth_headers() -> dict:
    """이 PC의 관리 패널이 메인 서버를 부를 때 실을 헤더 — 토큰이 켜져 있고 읽을 수 있으면 Bearer, 아니면 {}.
    바인드가 LAN 주소면 패널의 상태 조회도 루프백이 아닌 주소에서 오므로 토큰이 없으면 401로 '준비 중'에 갇힌다."""
    token = secrets.get_access_token()
    return {"Authorization": f"Bearer {token}"} if token else {}


def _matches(given, token: str) -> bool:
    """제시된 값이 토큰과 같은가 — 상수 시간 비교(hmac.compare_digest). 비었거나 문자열이 아니면 False."""
    if not isinstance(given, str) or not given:
        return False
    return hmac.compare_digest(given.encode("utf-8"), token.encode("utf-8"))


def check(host, presented) -> tuple:
    """접속 하나를 판정한다 → (OK | UNAUTHORIZED | RATE_LIMITED, 다시 시도까지 초).

    host: 접속한 쪽 주소(루프백이면 면제). presented: 요청이 낸 토큰 후보들(None 포함 가능 — 헤더·쿼리).
    토큰이 꺼져 있으면 누구나 통과. 막힌 주소는 맞는 토큰을 내도 창이 지날 때까지 거부한다. 거부 로그는 주소·횟수만."""
    global _unreadable_warned
    if is_loopback(host):
        return OK, 0
    enabled, token = secrets.access_token_status()
    if not enabled:
        return OK, 0
    addr = host if isinstance(host, str) and host else "?"
    wait = limiter.blocked(addr)
    if wait > 0:
        return RATE_LIMITED, wait
    if token and any(_matches(p, token) for p in presented or ()):
        limiter.reset(addr)
        return OK, 0
    if not token and not _unreadable_warned:
        _unreadable_warned = True
        logger.warning("⚠️ 저장된 접속 토큰을 읽을 수 없어 다른 기기의 접속을 모두 거부합니다 — 관리 패널에서 토큰을 다시 만드세요")
    count = limiter.record_failure(addr)
    logger.warning(f"⚠️ 접속 토큰 거부 — 주소 {addr}, {int(limiter.window)}초 안 {count}회")
    if count == limiter.limit:
        logger.warning(f"⚠️ 접속 토큰 실패가 많아 잠시 거부합니다 — 주소 {addr}")
    return UNAUTHORIZED, 0


def _header(scope, name: bytes) -> Optional[str]:
    """ASGI scope의 헤더 하나(첫 값, latin-1 해석). 없으면 None."""
    for key, value in scope.get("headers") or ():
        if key == name:
            return value.decode("latin-1")
    return None


def deny_response(verdict: str, retry: float) -> JSONResponse:
    """거부 응답 — 401(토큰 없음·틀림, WWW-Authenticate: Bearer) 또는 429(실패가 많음, Retry-After). 본문에 토큰은 없다."""
    if verdict == RATE_LIMITED:
        return JSONResponse({"detail": "too many failed attempts"}, status_code=429,
                            headers={"Retry-After": str(max(1, math.ceil(retry)))})
    return JSONResponse({"detail": "access token required"}, status_code=401,
                        headers={"WWW-Authenticate": "Bearer"})


class AccessTokenMiddleware:
    """HTTP 요청과 WebSocket 핸드셰이크에 접속 토큰 규칙을 적용하는 ASGI 미들웨어(가장 바깥에 단다).

    쿼리의 token=은 판정 전에 scope에서 지운다(앱·접근 로그가 보지 않게). HTTP는 Authorization: Bearer만, WebSocket은 그
    헤더나 쿼리 token=을 받는다. 거부: HTTP는 401·429 JSON, WebSocket은 수락 전에 닫는다(1008 — uvicorn은 HTTP 403으로
    거절한다, Origin 가드와 같다). lifespan 등 다른 scope는 그대로 통과한다."""

    def __init__(self, app):
        """app: 감쌀 ASGI 앱."""
        self.app = app

    async def __call__(self, scope, receive, send):
        """규칙에 걸리면 거부 응답을 보내고 앱을 부르지 않는다."""
        kind = scope.get("type")
        if kind not in ("http", "websocket"):
            await self.app(scope, receive, send)
            return
        raw_query = scope.get("query_string") or b""
        query_tok, rest = strip_query_token(raw_query)
        if rest is not raw_query:
            scope["query_string"] = rest       # 같은 scope 객체 — uvicorn 접근 로그도 지운 쿼리를 찍는다
        presented = [parse_bearer(_header(scope, b"authorization"))]
        if kind == "websocket":
            presented.append(query_tok)
        client = scope.get("client") or (None, None)
        verdict, retry = check(client[0], presented)
        if verdict == OK:
            await self.app(scope, receive, send)
            return
        if kind == "http":
            await deny_response(verdict, retry)(scope, receive, send)
            return
        # WebSocket은 수락하지 않고 닫는다 — uvicorn이 HTTP 403으로 거절하고 핸드셰이크를 끝난 것으로 본다. 401·429를
        # websocket.http.response.*로 보내면 uvicorn 0.52.4(websockets-sansio)가 핸드셰이크 완료를 세우지 않아 다른 기기의
        # 시도마다 "ASGI callable returned without completing handshake." ERROR 줄이 관리 패널 로그에 남았다. 수락한 뒤
        # 1008로 닫아도 그 줄은 없지만, 토큰 없는 소켓이 한 번 열리고(접근 로그 "[accepted]") 클라이언트는 잠깐 붙었다
        # 끊긴 것으로 본다. 클라이언트는 접속 실패 뒤 /health(401·429)로 거부 이유를 가른다.
        await receive()                                    # websocket.connect
        await send({"type": "websocket.close", "code": 1008})
