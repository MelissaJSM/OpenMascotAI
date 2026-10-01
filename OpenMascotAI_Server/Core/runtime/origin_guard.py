# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/origin_guard.py
# 브라우저 경유 요청 방어 규칙(보안 부록 S2 1단계·S8) — 관리 패널(Core/manager/app.py)과 메인 서버(Core/server/app.py)가
# 같은 함수·미들웨어를 쓴다. 브라우저는 교차 출처 요청에 Origin을, 모든 요청에 Host를 반드시 붙인다 — Origin이 없으면
# 브라우저가 아닌 프로그램(Unity 클라이언트·글래스 앱·curl)이라 언제나 통과한다.
#   · origin_allowed: Origin 없음 → 허용, 있으면 루프백 오리진만(ports를 주면 http 스킴과 그 포트까지).
#   · host_allowed: Host가 127.0.0.1·localhost·[::1] (+ 선택적 포트)인지 — 아니면 읽기 요청도 거부한다.
#   · OriginGuardMiddleware: 쓰기 HTTP 요청과 WebSocket 핸드셰이크의 Origin을 보고, check_host면 모든 HTTP 요청과
#     WebSocket 핸드셰이크의 Host도 본다.
# EN: Shared browser-request guards for the manager panel and the main server — Origin allowlist (absent Origin =
#     non-browser client, always allowed), loopback Host allowlist, and an ASGI middleware applying both to HTTP
#     writes and WebSocket handshakes (403 / close 1008 before accept).
# ──────────────────────────────────────────────────────────────────────────────
from urllib.parse import urlsplit

from starlette.responses import JSONResponse

# 상태를 바꾸는 HTTP 메서드 — Origin 검사 대상
WRITE_METHODS = frozenset({"POST", "PUT", "PATCH", "DELETE"})
# 루프백 이름(urlsplit().hostname은 IPv6 괄호를 벗겨서 준다)
LOOPBACK_HOSTS = frozenset({"127.0.0.1", "localhost", "::1"})
# 관리 패널 포트 대역 — openmascotai.py의 MANAGER_PORT_START(3990)부터 20개와 같아야 한다(테스트가 대조한다).
PANEL_PORTS = range(3990, 4010)

_LOG_VALUE_MAX = 120     # 거부 로그에 남길 헤더 값 길이 상한


def origin_allowed(origin, ports=None) -> bool:
    """Origin이 없으면(브라우저가 아님) 허용, 있으면 루프백 오리진만 허용한다.

    ports를 주면 스킴이 http이고 포트가 그 안에 있어야 한다 — 메인 서버는 관리 패널 오리진만 받는다.
    "null"(샌드박스 iframe·파일 페이지)과 해석할 수 없는 값은 거부한다.
    """
    if not origin:
        return True
    try:
        parts = urlsplit(origin)
        host, port = parts.hostname, parts.port
    except ValueError:
        return False
    if host not in LOOPBACK_HOSTS:
        return False
    if ports is None:
        return True
    return parts.scheme == "http" and port in ports


def host_allowed(host) -> bool:
    """Host 헤더가 루프백 이름(127.0.0.1·localhost·[::1]) + 선택적 숫자 포트인지. 없으면 허용(브라우저는 항상 붙인다)."""
    if not host:
        return True
    value = host.strip().lower()
    if value.startswith("["):
        end = value.find("]")
        if end < 0:
            return False
        name, rest = value[1:end], value[end + 1:]
    elif value.count(":") > 1:
        return False                      # 괄호 없는 IPv6·포트가 여러 개인 값
    else:
        name, sep, port = value.partition(":")
        rest = sep + port
    if rest and not (rest.startswith(":") and rest[1:].isdigit()):
        return False
    return name in LOOPBACK_HOSTS


def _header(scope, name: bytes):
    """ASGI scope의 헤더 하나(첫 값, latin-1 해석). 없으면 None."""
    for key, value in scope.get("headers") or ():
        if key == name:
            return value.decode("latin-1")
    return None


def _short(value) -> str:
    """로그용 — 헤더 값을 길이 상한까지만."""
    return str(value)[:_LOG_VALUE_MAX]


class OriginGuardMiddleware:
    """쓰기 HTTP 요청과 WebSocket 핸드셰이크에서 Origin을 보고(origin_allowed), check_host면 HTTP·WebSocket의 Host도 본다.

    거부: HTTP는 403 JSON, WebSocket은 수락 전에 닫는다(1008). 거부할 때마다 logger에 경고 한 줄(헤더 값은 잘라서).
    ports: origin_allowed에 넘길 포트 대역(None = 루프백 어느 포트든). lifespan 등 다른 scope는 그대로 통과한다.
    """

    def __init__(self, app, *, logger, ports=None, check_host: bool = False):
        """app: 감쌀 ASGI 앱. logger: 거부 로그를 남길 로거. ports·check_host: 위 규칙."""
        self.app = app
        self.logger = logger
        self.ports = ports
        self.check_host = check_host

    async def __call__(self, scope, receive, send):
        """규칙에 걸리면 거부 응답을 보내고 앱을 부르지 않는다."""
        kind = scope["type"]
        if kind not in ("http", "websocket"):
            await self.app(scope, receive, send)
            return
        reason = self._rejection(scope, kind)
        if reason is None:
            await self.app(scope, receive, send)
            return
        self.logger.warning(f"교차 출처 요청 차단({reason}): {kind} {_short(scope.get('path', ''))}")
        if kind == "websocket":
            await receive()                                   # websocket.connect — 수락하지 않고 닫는다
            await send({"type": "websocket.close", "code": 1008})
            return
        await JSONResponse({"detail": "cross-origin request rejected"}, status_code=403)(scope, receive, send)

    def _rejection(self, scope, kind: str):
        """거부 사유 문자열(로그용) — 통과면 None."""
        if self.check_host:
            host = _header(scope, b"host")
            if not host_allowed(host):
                return f"host={_short(host)}"
        if kind == "websocket" or scope.get("method") in WRITE_METHODS:
            origin = _header(scope, b"origin")
            if not origin_allowed(origin, self.ports):
                return f"origin={_short(origin)}"
        return None
