# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_access_guard.py
# 선택형 접속 토큰(보안 S2 2단계) — 루프백 판정, 토큰 꺼냄(헤더·쿼리)과 쿼리에서 지우기, 주소별 실패 횟수 제한,
# 상수 시간 비교, 거부 로그(주소·횟수만), ASGI 미들웨어(HTTP 401·429, WebSocket 거부, 루프백 면제).
# 토큰은 tests/conftest.py가 tmp로 돌린 secrets.json에만 저장한다.
# ──────────────────────────────────────────────────────────────────────────────
import logging

import pytest
from fastapi import FastAPI, Request, WebSocket
from fastapi.testclient import TestClient
from starlette.testclient import WebSocketDenialResponse
from starlette.websockets import WebSocketDisconnect

from Core.runtime import access_guard as guard
from Core.runtime import secrets

TOKEN = "Tok_abcdefghijklmnop1234"
REMOTE = ("192.168.0.9", 50000)
LOCAL = ("127.0.0.1", 50000)


class FakeClock:
    """FailureLimiter에 넣는 가짜 시계 — 창(초)이 지나는 것을 기다리지 않고 흉내 낸다."""

    def __init__(self):
        self.now = 1000.0

    def __call__(self):
        return self.now


# ── 루프백·바인드 판정 ──────────────────────────────────────────────────────

@pytest.mark.parametrize("host", ["127.0.0.1", "127.8.9.10", "::1", "::ffff:127.0.0.1"])
def test_loopback_addresses(host):
    assert guard.is_loopback(host) is True


@pytest.mark.parametrize("host", ["192.168.0.9", "10.0.0.1", "0.0.0.0", "::", "testclient", "", None, "localhost"])
def test_non_loopback_or_unknown_addresses_are_not_exempt(host):
    """접속 주소는 IP여야 면제된다 — 이름·빈 값·와일드카드는 엄격하게 루프백이 아닌 쪽으로 본다."""
    assert guard.is_loopback(host) is False


@pytest.mark.parametrize("host,remote", [("127.0.0.1", False), ("localhost", False), ("::1", False),
                                         ("0.0.0.0", True), ("::", True), ("192.168.0.10", True)])
def test_bind_allows_remote(host, remote):
    """바인드 주소가 다른 기기의 접속을 받는가 — 관리 패널 '다른 기기에서 접속 허용' 표시의 근거."""
    assert guard.bind_allows_remote(host) is remote


# ── 토큰 꺼내기 ──────────────────────────────────────────────────────────────

def test_strip_query_token_removes_every_token_param_and_keeps_the_rest_verbatim():
    token, rest = guard.strip_query_token(b"client_id=a%20b&token=XYZ&x=1&token=second")
    assert token == "XYZ"
    assert rest == b"client_id=a%20b&x=1"


def test_strip_query_token_handles_encoded_key_and_absent_token():
    token, rest = guard.strip_query_token(b"to%6Ben=Q&client_id=c1")
    assert token == "Q" and rest == b"client_id=c1"
    assert guard.strip_query_token(b"client_id=c1") == (None, b"client_id=c1")
    assert guard.strip_query_token(b"") == (None, b"")


def test_parse_bearer():
    assert guard.parse_bearer(f"Bearer {TOKEN}") == TOKEN
    assert guard.parse_bearer(f"bearer   {TOKEN}  ") == TOKEN
    assert guard.parse_bearer("Basic abc") is None
    assert guard.parse_bearer("") is None and guard.parse_bearer(None) is None


def test_query_token_from_request_target():
    """음성 파일 서버는 요청 대상(경로?쿼리)에서 token=을 읽는다."""
    assert guard.query_token(f"/abc.wav?token={TOKEN}") == TOKEN
    assert guard.query_token("/abc.wav") is None


# ── 실패 횟수 제한 ──────────────────────────────────────────────────────────

def test_limiter_blocks_after_limit_until_the_window_slides():
    clock = FakeClock()
    lim = guard.FailureLimiter(limit=3, window=60.0, clock=clock)
    for n in (1, 2):
        assert lim.record_failure("10.0.0.5") == n
        assert lim.blocked("10.0.0.5") == 0
    assert lim.record_failure("10.0.0.5") == 3
    assert lim.blocked("10.0.0.5") > 0
    assert lim.blocked("10.0.0.6") == 0              # 주소별 창
    clock.now += 61
    assert lim.blocked("10.0.0.5") == 0


def test_limiter_reset_and_memory_cap():
    clock = FakeClock()
    lim = guard.FailureLimiter(limit=2, window=60.0, clock=clock, max_tracked=3)
    lim.record_failure("a")
    lim.reset("a")
    assert lim.record_failure("a") == 1
    for host in ("b", "c", "d"):
        lim.record_failure(host)
    assert lim.tracked() <= 3                         # 가장 오래된 주소부터 잊는다


# ── 판정 ────────────────────────────────────────────────────────────────────

def test_token_off_lets_everyone_through():
    assert guard.check(REMOTE[0], []) == (guard.OK, 0)


def test_loopback_needs_no_token_even_when_on():
    secrets.set_access_token(TOKEN)
    assert guard.check(LOCAL[0], []) == (guard.OK, 0)


def test_remote_needs_matching_token_and_uses_constant_time_compare(monkeypatch):
    secrets.set_access_token(TOKEN)
    seen = []
    real = guard.hmac.compare_digest
    monkeypatch.setattr(guard.hmac, "compare_digest", lambda a, b: seen.append(1) or real(a, b))
    assert guard.check(REMOTE[0], [None])[0] == guard.UNAUTHORIZED
    assert guard.check(REMOTE[0], ["wrong-token-value-000"])[0] == guard.UNAUTHORIZED
    assert guard.check(REMOTE[0], [None, TOKEN]) == (guard.OK, 0)
    assert seen, "토큰 비교는 hmac.compare_digest로"


def test_failures_are_limited_per_address_and_logged_without_the_token(caplog):
    secrets.set_access_token(TOKEN)
    caplog.set_level(logging.WARNING, logger="server.access")
    for _ in range(guard.FAILURE_LIMIT):
        assert guard.check(REMOTE[0], ["bad-attempt-value-1"])[0] == guard.UNAUTHORIZED
    verdict, retry = guard.check(REMOTE[0], [TOKEN])     # 맞는 토큰도 창이 지날 때까지는 거부
    assert verdict == guard.RATE_LIMITED and retry > 0
    assert guard.check("192.168.0.77", [TOKEN]) == (guard.OK, 0)
    text = caplog.text
    assert REMOTE[0] in text
    assert "bad-attempt-value-1" not in text and TOKEN not in text


def test_unreadable_token_fails_closed_for_remote():
    """토큰 항목이 있는데 풀 수 없으면(다른 계정에서 만든 파일 등) 꺼짐으로 열지 않는다 — 다른 기기는 거부, 루프백은 그대로."""
    import json
    with open(secrets.SECRETS_PATH, "w", encoding="utf-8") as f:
        json.dump({"version": 1, "api_keys": {}, "access_token": {"scheme": "zzz", "data": "x"}}, f)
    secrets.reset_cache()
    assert guard.check(REMOTE[0], ["anything-at-all-123"])[0] == guard.UNAUTHORIZED
    assert guard.check(LOCAL[0], []) == (guard.OK, 0)


def test_auth_headers_for_this_pcs_own_calls():
    """관리 패널이 메인 서버를 부를 때 실을 헤더 — 토큰이 켜져 있으면 Bearer, 꺼져 있으면 빈 dict."""
    assert guard.auth_headers() == {}
    secrets.set_access_token(TOKEN)
    assert guard.auth_headers() == {"Authorization": f"Bearer {TOKEN}"}


def test_success_clears_the_failure_count():
    secrets.set_access_token(TOKEN)
    for _ in range(guard.FAILURE_LIMIT - 1):
        guard.check(REMOTE[0], ["nope-nope-nope-nope"])
    assert guard.check(REMOTE[0], [TOKEN]) == (guard.OK, 0)
    assert guard.check(REMOTE[0], ["nope-nope-nope-nope"])[0] == guard.UNAUTHORIZED   # 다시 1회째


# ── ASGI 미들웨어 ───────────────────────────────────────────────────────────

def _app():
    app = FastAPI()

    @app.get("/echo")
    async def echo(request: Request):
        return {"query": request.url.query}

    @app.websocket("/ws")
    async def ws_echo(websocket: WebSocket):
        await websocket.accept()
        await websocket.send_json({"query": websocket.scope.get("query_string", b"").decode(),
                                   "client_id": websocket.query_params.get("client_id")})
        await websocket.close()

    app.add_middleware(guard.AccessTokenMiddleware)
    return app


def test_http_remote_without_token_is_401_and_bearer_passes():
    secrets.set_access_token(TOKEN)
    c = TestClient(_app(), client=REMOTE)
    r = c.get("/echo")
    assert r.status_code == 401 and r.headers.get("www-authenticate") == "Bearer"
    assert TOKEN not in r.text
    assert c.get("/echo", headers={"Authorization": f"Bearer {TOKEN}"}).status_code == 200


def test_http_query_token_is_not_accepted_but_is_stripped_from_the_request():
    """HTTP는 Authorization 헤더만 받는다 — 쿼리에 실려 와도 그 값은 다음 단계(접근 로그 포함)에 남지 않는다."""
    secrets.set_access_token(TOKEN)
    c = TestClient(_app(), client=REMOTE)
    assert c.get(f"/echo?token={TOKEN}").status_code == 401
    r = c.get(f"/echo?a=1&token={TOKEN}", headers={"Authorization": f"Bearer {TOKEN}"})
    assert r.status_code == 200 and r.json() == {"query": "a=1"}


def test_http_from_loopback_passes_without_token():
    secrets.set_access_token(TOKEN)
    assert TestClient(_app(), client=LOCAL).get("/echo").status_code == 200


def test_http_rate_limited_is_429_with_retry_after():
    secrets.set_access_token(TOKEN)
    c = TestClient(_app(), client=REMOTE)
    for _ in range(guard.FAILURE_LIMIT):
        assert c.get("/echo").status_code == 401
    r = c.get("/echo", headers={"Authorization": f"Bearer {TOKEN}"})
    assert r.status_code == 429 and int(r.headers["retry-after"]) >= 1


def test_ws_query_token_is_accepted_and_hidden_from_the_app():
    secrets.set_access_token(TOKEN)
    c = TestClient(_app(), client=REMOTE)
    with c.websocket_connect(f"/ws?client_id=c1&token={TOKEN}") as ws:
        assert ws.receive_json() == {"query": "client_id=c1", "client_id": "c1"}


def test_ws_without_or_with_wrong_token_is_refused_before_accept():
    secrets.set_access_token(TOKEN)
    c = TestClient(_app(), client=REMOTE)
    with pytest.raises((WebSocketDenialResponse, WebSocketDisconnect)) as exc:
        with c.websocket_connect("/ws?client_id=c1&token=wrong-wrong-wrong-1"):
            pass
    if isinstance(exc.value, WebSocketDenialResponse):
        assert exc.value.status_code == 401


def test_ws_bearer_header_is_accepted_too():
    secrets.set_access_token(TOKEN)
    c = TestClient(_app(), client=REMOTE)
    with c.websocket_connect("/ws?client_id=c2", headers={"Authorization": f"Bearer {TOKEN}"}) as ws:
        assert ws.receive_json()["client_id"] == "c2"


def test_token_off_strips_query_token_but_lets_remote_in():
    """토큰을 끈 서버(기존 동작)도 쿼리의 token=은 지운다 — 접근 로그에 남지 않게."""
    c = TestClient(_app(), client=REMOTE)
    r = c.get("/echo?token=leftover-value&b=2")
    assert r.status_code == 200 and r.json() == {"query": "b=2"}
