# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_notify_endpoint.py
# 외부 트리거 POST /notify(보고서 F23) — 본문 text(필수)·app(선택)을 연결된 클라이언트의 연결별 큐에 알림 발화(op notify)로
# 넣는다. 기본은 이 컴퓨터(루프백)만, 접속 토큰이 켜져 있으면 다른 기기도 토큰을 내면 된다(토큰 검사는 바깥 미들웨어).
# 본문 2,000자·16KB 상한, 분당 30건. 응답: 202 {ok, queued} / 400·403·409·413·429 {ok:false, error}.
# TestClient를 with 없이 써서 lifespan을 건너뛴다 — 큐 넣기는 대역으로 바꿔 실제 연결 없이 본다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest
from fastapi.testclient import TestClient

import Core.server.app as app_mod
from Core.runtime import secrets
from Core.server import notify_trigger

TOKEN = "Tok_abcdefghijklmnop1234"
REMOTE = ("192.168.0.9", 50000)
LOCAL = ("127.0.0.1", 50000)


@pytest.fixture
def queued(monkeypatch):
    """연결별 큐 넣기를 기록만 하는 대역 — 살아 있는 연결 1개로 본다. 분당 상한 창은 테스트마다 비운다."""
    calls = []
    monkeypatch.setattr(app_mod.ws_loop, "enqueue_server_op", lambda op, data: calls.append((op, data)) or 1)
    notify_trigger.reset_for_tests()
    yield calls
    notify_trigger.reset_for_tests()


def _local():
    return TestClient(app_mod.app, client=LOCAL)


def test_loopback_text_is_queued_for_connected_clients(queued):
    r = _local().post("/notify", json={"text": "  빌드가\n끝났어요  ", "app": " CI\t서버 "})
    assert r.status_code == 202 and r.json() == {"ok": True, "queued": 1}
    assert queued == [("notify", {"app_name": "CI 서버", "content": "빌드가 끝났어요"})]


def test_app_is_optional_and_capped(queued):
    _local().post("/notify", json={"text": "x"})
    _local().post("/notify", json={"text": "y", "app": "A" * 200})
    assert queued[0][1]["app_name"] == notify_trigger.DEFAULT_APP_NAME
    assert queued[1][1]["app_name"] == "A" * notify_trigger.NOTIFY_APP_MAX_CHARS


def test_no_connected_client_is_409(monkeypatch):
    monkeypatch.setattr(app_mod.ws_loop, "enqueue_server_op", lambda op, data: 0)
    notify_trigger.reset_for_tests()
    r = _local().post("/notify", json={"text": "x"})
    assert r.status_code == 409 and r.json() == {"ok": False, "error": "no_client"}


@pytest.mark.parametrize("body,code", [({"app": "x"}, "empty_text"), ({"text": "   "}, "empty_text"),
                                       ({"text": 5}, "empty_text"), (["text"], "bad_request")])
def test_bad_bodies_are_400(queued, body, code):
    r = _local().post("/notify", json=body)
    assert r.status_code == 400 and r.json() == {"ok": False, "error": code}
    assert queued == []


def test_unparsable_json_is_400(queued):
    r = _local().post("/notify", content=b"{not json", headers={"content-type": "application/json"})
    assert r.status_code == 400 and r.json() == {"ok": False, "error": "bad_request"}


def test_text_length_limit(queued):
    limit = notify_trigger.NOTIFY_TEXT_MAX_CHARS
    assert _local().post("/notify", json={"text": "가" * limit}).status_code == 202
    r = _local().post("/notify", json={"text": "가" * (limit + 1)})
    assert r.status_code == 400 and r.json()["error"] == "text_too_long"


def test_body_over_the_byte_limit_is_413_before_reading(queued):
    big = b'{"text": "' + b"a" * (notify_trigger.NOTIFY_BODY_MAX_BYTES + 10) + b'"}'
    r = _local().post("/notify", content=big, headers={"content-type": "application/json"})
    assert r.status_code == 413 and queued == []


def test_other_device_is_refused_when_the_access_token_is_off(queued):
    """토큰이 꺼져 있으면(기본) 외부 트리거는 이 컴퓨터에서만 — 바인드가 열려 있어도 다른 기기는 403."""
    r = TestClient(app_mod.app, client=REMOTE).post("/notify", json={"text": "x"})
    assert r.status_code == 403 and r.json() == {"ok": False, "error": "loopback_only"}
    assert queued == []


def test_other_device_needs_the_token_when_it_is_on(queued):
    secrets.set_access_token(TOKEN)
    c = TestClient(app_mod.app, client=REMOTE)
    assert c.post("/notify", json={"text": "x"}).status_code == 401
    r = c.post("/notify", json={"text": "x"}, headers={"Authorization": f"Bearer {TOKEN}"})
    assert r.status_code == 202 and len(queued) == 1


def test_this_computer_needs_no_token_even_when_it_is_on(queued):
    secrets.set_access_token(TOKEN)
    assert _local().post("/notify", json={"text": "x"}).status_code == 202


def test_rate_limit_per_minute(queued):
    c = _local()
    for _ in range(notify_trigger.NOTIFY_RATE_LIMIT):
        assert c.post("/notify", json={"text": "x"}).status_code == 202
    r = c.post("/notify", json={"text": "x"})
    assert r.status_code == 429 and r.json() == {"ok": False, "error": "rate_limited"}
    assert int(r.headers["retry-after"]) >= 1
    assert len(queued) == notify_trigger.NOTIFY_RATE_LIMIT


def test_cross_origin_browser_post_is_blocked(queued):
    """브라우저 페이지가 보내는 교차 출처 POST는 Origin 가드가 막는다(토큰과 별개)."""
    r = _local().post("/notify", json={"text": "x"}, headers={"Origin": "http://evil.example"})
    assert r.status_code == 403 and queued == []


def test_rate_window_unit():
    clock = {"t": 100.0}
    win = notify_trigger.RateWindow(limit=2, window=60.0, clock=lambda: clock["t"])
    assert win.admit() == 0 and win.admit() == 0
    assert win.admit() > 0
    clock["t"] += 61
    assert win.admit() == 0
