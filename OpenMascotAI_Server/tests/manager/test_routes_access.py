# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_routes_access.py
# 관리 API의 접속 설정 두 가지(보안 S2 2단계) — '다른 기기에서 접속 허용'(GET/PUT /api/config의 ALLOW_REMOTE → 메인·음성
# 파일 서버 바인드 0.0.0.0/127.0.0.1)과 선택형 접속 토큰(PUT/DELETE /api/access-token, GET은 설정 여부와 끝 4자만).
# 웹 화면은 W3 몫이라 API만 본다. secrets.json은 tests/manager/conftest.py가 tmp로 돌린다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.runtime import secrets
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

TOKEN = "Tok_abcdefghijklmnop1234"


@pytest.fixture
def local_bind(monkeypatch):
    """새 설치처럼 두 서버가 이 컴퓨터에만 묶인 상태에서 시작한다(개발 PC의 실 설정과 무관하게)."""
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "127.0.0.1")
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_HOST", "127.0.0.1")


def test_config_reports_remote_access_and_token_state_without_the_token(tmp_path, monkeypatch, local_bind):
    c = make_client(tmp_path, monkeypatch)
    cfg = c.get("/api/config").json()["config"]
    assert cfg["ALLOW_REMOTE"] is False
    assert cfg["SERVER_ACCESS_TOKEN_SET"] is False and cfg["SERVER_ACCESS_TOKEN_HINT"] == ""
    r = c.put("/api/access-token", json={"token": TOKEN})
    assert r.status_code == 200 and r.json() == {"ok": True, "hint": "••••1234"}
    body = c.get("/api/config")
    cfg = body.json()["config"]
    assert cfg["SERVER_ACCESS_TOKEN_SET"] is True and cfg["SERVER_ACCESS_TOKEN_HINT"] == "••••1234"
    assert TOKEN not in body.text
    assert secrets.get_access_token() == TOKEN


@pytest.mark.parametrize("bad", ["short", "x" * 129, "has space inside 1234", "한글토큰은안됩니다요요요요요요", "a/b" * 8, 12345, None])
def test_access_token_put_rejects_bad_values_without_saving(tmp_path, monkeypatch, bad):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/access-token", json={"token": bad})
    assert r.status_code == 400 and r.json()["detail"] and r.json()["detail_i18n"]
    # 화면 문구는 관리 패널의 이름 '접속 코드'(용어 사전) — 예전 '접속 토큰'이 사이드바 알림에 나오지 않게(5b 마무리)
    assert r.json()["detail"].startswith("접속 코드는 16~128자") and "토큰" not in r.json()["detail"]
    assert secrets.access_token_status() == (False, None)


def test_access_token_delete_turns_it_off(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    c.put("/api/access-token", json={"token": TOKEN})
    r = c.delete("/api/access-token")
    assert r.status_code == 200 and r.json() == {"ok": True}
    cfg = c.get("/api/config").json()["config"]
    assert cfg["SERVER_ACCESS_TOKEN_SET"] is False and secrets.get_access_token() is None


def test_access_token_change_does_not_restart_the_main_server(tmp_path, monkeypatch):
    """토큰은 메인 서버가 요청마다 secrets.json에서 읽는다 — 저장·삭제에 재시작이 필요 없다."""
    from Core.manager.supervisor import ManagedProcess
    calls = []
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def rec(*a, **kw):
            calls.append("restart")

        sup.restart = rec
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        assert c.put("/api/access-token", json={"token": TOKEN}).status_code == 200
        assert c.delete("/api/access-token").status_code == 200
        c.get("/api/state")
    assert calls == []


def test_allow_remote_true_binds_both_servers_to_all_interfaces(tmp_path, monkeypatch, local_bind):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"ALLOW_REMOTE": True})
    assert r.status_code == 200 and r.json()["db_saved"] is True
    assert server_config.PORTS.MAIN_SERVER_HOST == "0.0.0.0"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "0.0.0.0"
    assert c.get("/api/config").json()["config"]["ALLOW_REMOTE"] is True
    c.put("/api/config", json={"ALLOW_REMOTE": False})
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"


@pytest.mark.parametrize("main,audio", [("127.0.0.1", "0.0.0.0"), ("0.0.0.0", "127.0.0.1")])
def test_allow_remote_looks_at_both_binds_and_turning_off_closes_both(tmp_path, monkeypatch, main, audio):
    """메인·음성 파일 서버 중 하나라도 다른 기기를 받으면 허용으로 보이고, 끄면 둘 다 이 컴퓨터로 닫는다."""
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", main)
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_HOST", audio)
    c = make_client(tmp_path, monkeypatch)
    assert c.get("/api/config").json()["config"]["ALLOW_REMOTE"] is True
    assert c.put("/api/config", json={"ALLOW_REMOTE": False}).status_code == 200
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"
    assert c.get("/api/config").json()["config"]["ALLOW_REMOTE"] is False


def test_allow_remote_unchanged_keeps_a_custom_lan_bind(tmp_path, monkeypatch):
    """화면이 지금 상태(true)를 그대로 다시 보내면 직접 정한 LAN 주소를 0.0.0.0으로 덮지 않는다(저장값 불변)."""
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "192.168.0.10")
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_HOST", "192.168.0.10")
    c = make_client(tmp_path, monkeypatch)
    assert c.get("/api/config").json()["config"]["ALLOW_REMOTE"] is True
    assert c.put("/api/config", json={"ALLOW_REMOTE": True, "LOCATION": "C:/m"}).status_code == 200
    assert server_config.PORTS.MAIN_SERVER_HOST == "192.168.0.10"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "192.168.0.10"


def test_allow_remote_wins_over_addresses_sent_back_unchanged(tmp_path, monkeypatch):
    """화면이 읽은 바인드 주소를 그대로 되돌려 보내며 ALLOW_REMOTE를 꺼도 둘 다 이 컴퓨터로 닫힌다 — 지금 값과 같은 주소 키는
    직접 정한 값으로 보지 않는다(폼이 주소 칸과 토글을 함께 보내는 화면 대비)."""
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "0.0.0.0")
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_HOST", "0.0.0.0")
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"ALLOW_REMOTE": False, "MAIN_SERVER_HOST": "0.0.0.0",
                                   "AUDIO_SERVER_HOST": "0.0.0.0"})
    assert r.status_code == 200
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"


def test_an_address_changed_in_the_same_request_wins(tmp_path, monkeypatch, local_bind):
    """같은 요청에서 주소를 직접 바꿨으면(지금 값과 다르면) 그 값이 이기고, 다른 바인드만 토글을 따른다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"ALLOW_REMOTE": True, "MAIN_SERVER_HOST": "192.168.0.10"})
    assert r.status_code == 200
    assert server_config.PORTS.MAIN_SERVER_HOST == "192.168.0.10"
    assert server_config.PORTS.AUDIO_SERVER_HOST == "0.0.0.0"


@pytest.mark.parametrize("bad", ["true", 1, None, "yes"])
def test_allow_remote_must_be_a_bool(tmp_path, monkeypatch, local_bind, bad):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"ALLOW_REMOTE": bad, "LOCATION": "C:/should-not-save"})
    assert r.status_code == 400 and r.json()["detail_i18n"]
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1"
    assert server_config.LLM.LOCATION != "C:/should-not-save"


# ── 받을 주소 모양(7단계 최종 검토) — 웹 '받을 주소' 칸과 같은 규칙으로 서버도 바꾼 값을 거부한다(웹 검사를 비켜 간 값이 저장되면 다음 기동에서
# 서버가 뜨지 못했다). 거부면 다른 설정도 저장하지 않는다 ──────────────────────────────────────────────────────────────────────
@pytest.mark.parametrize("body", [
    {"MAIN_SERVER_HOST": "bad host!"},
    {"AUDIO_SERVER_HOST": "1.2.3"},
    {"MAIN_SERVER_HOST": ""},
    {"ALLOW_REMOTE": True, "MAIN_SERVER_HOST": "bad host!"},      # 같은 요청에서 바꾼 주소가 토글보다 이긴다 — 그 값도 본다
    {"MAIN_SERVER_HOST": 3545},
])
def test_config_put_rejects_a_malformed_bind_address_and_saves_nothing(tmp_path, monkeypatch, local_bind, body):
    from Core.manager import db_service
    saves = []
    monkeypatch.setattr(db_service, "save_command", lambda: saves.append(1) or True)
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={**body, "LOCATION": "C:/should-not-save"})
    assert r.status_code == 400
    detail = r.json()
    assert detail["detail_i18n"] and "받을 주소" in detail["detail"] and "기기 연결 탭의 '받을 주소' 카드" in detail["detail"]
    assert "메인 서버" not in detail["detail"] and "MAIN_SERVER_HOST" not in detail["detail"]
    assert server_config.PORTS.MAIN_SERVER_HOST == "127.0.0.1" and server_config.PORTS.AUDIO_SERVER_HOST == "127.0.0.1"
    assert server_config.LLM.LOCATION != "C:/should-not-save" and saves == []


def test_config_put_keeps_an_unchanged_stored_bind_address_and_trims_a_new_one(tmp_path, monkeypatch):
    """저장돼 있던 값을 그대로 다시 보낸 주소는 막지 않는다(웹 규칙과 같다 — 무관한 설정 저장까지 막지 않게). 바꾼 주소는 앞뒤 빈칸을 떼고 저장한다."""
    monkeypatch.setattr(server_config.PORTS, "MAIN_SERVER_HOST", "bad stored!")
    monkeypatch.setattr(server_config.PORTS, "AUDIO_SERVER_HOST", "0.0.0.0")
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"MAIN_SERVER_HOST": "bad stored!", "AUDIO_SERVER_HOST": " 192.168.0.10 ", "LOCATION": "C:/m"})
    assert r.status_code == 200
    assert server_config.PORTS.MAIN_SERVER_HOST == "bad stored!" and server_config.PORTS.AUDIO_SERVER_HOST == "192.168.0.10"
    assert server_config.LLM.LOCATION == "C:/m"


# ── 관리 패널 자신의 메인 서버 조회 — 바인드가 LAN 주소면 루프백이 아니라서 토큰을 실어야 401에 막히지 않는다 ──────

class _Resp:
    status_code = 200

    def json(self):
        return {"ok": True, "active_count": 1}


class _RecordingClient:
    """httpx.AsyncClient 대역 — get()의 키워드 인자를 기록한다."""

    def __init__(self, *a, **kw):
        self.calls = []

    async def __aenter__(self):
        return self

    async def __aexit__(self, *a):
        return False

    async def get(self, url, **kw):
        self.calls.append(kw)
        _RecordingClient.last = kw
        return _Resp()


def test_panel_reads_of_the_main_server_carry_the_token(monkeypatch):
    import asyncio

    import httpx

    from Core.manager.routes import system as system_routes, usage as usage_routes
    monkeypatch.setattr(httpx, "AsyncClient", _RecordingClient)
    secrets.set_access_token(TOKEN)
    assert asyncio.run(system_routes._get_json("http://192.168.0.10:3545/hb/state"))["ok"] is True
    assert _RecordingClient.last["headers"] == {"Authorization": f"Bearer {TOKEN}"}
    assert asyncio.run(usage_routes._fetch_json("http://192.168.0.10:3545/hb/state"))["ok"] is True
    assert _RecordingClient.last["headers"] == {"Authorization": f"Bearer {TOKEN}"}


def test_supervisor_probes_carry_the_token_only_when_it_is_on():
    import asyncio

    from Core.manager.event_bus import EventBus
    from Core.manager.supervisor import Supervisor
    from types import SimpleNamespace

    async def run(expected):
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        sup = Supervisor(bus, workdir=".")
        sup._generation = 1
        sup.procs["main"] = SimpleNamespace(alive=True)
        client = _RecordingClient()
        await sup._probe_main(client, "http://192.168.0.10:3545/health", 1)
        await sup._probe_hb(client, "http://192.168.0.10:3545/hb/state", 1)
        assert client.calls == [expected, expected]
        assert sup.snapshot()["in"] == "running(ready)"

    asyncio.run(run({}))                                     # 토큰 꺼짐 — 예전과 같은 요청
    secrets.set_access_token(TOKEN)
    asyncio.run(run({"headers": {"Authorization": f"Bearer {TOKEN}"}}))


def test_config_put_ignores_the_masked_token_fields(tmp_path, monkeypatch):
    """GET이 실은 마스킹 필드가 PUT으로 돌아와도 저장 배관에 섞이지 않는다(API 키 마스킹 필드와 같은 규칙)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"SERVER_ACCESS_TOKEN_SET": True, "SERVER_ACCESS_TOKEN_HINT": "••••1234",
                                   "API_MODEL": "m"})
    assert r.status_code == 200
    assert secrets.access_token_status() == (False, None)
    assert server_config.API.MODEL == "m"


def test_config_put_refuses_a_token_value(tmp_path, monkeypatch):
    """토큰 값을 /api/config로 보내면 조용히 버리지 않고 400으로 알린다 — 토큰은 /api/access-token으로만 쓴다(화면 실수 방지).
    거부면 다른 설정도 저장하지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    before = server_config.API.MODEL
    r = c.put("/api/config", json={"SERVER_ACCESS_TOKEN": TOKEN, "API_MODEL": "should-not-save"})
    assert r.status_code == 400
    body = r.json()
    assert "/api/access-token" in body["detail"] and body["detail_i18n"]
    assert TOKEN not in r.text
    assert secrets.access_token_status() == (False, None)
    assert server_config.API.MODEL == before


def test_config_lists_this_pcs_private_addresses_read_only(tmp_path, monkeypatch):
    """GET /api/config의 config.LAN_ADDRESSES — 이 PC의 사설 IPv4('기기 연결'의 넣을 주소, 스펙 2026-10-13 control-panel-ui §8).
    GET 응답을 그대로 PUT에 돌려보내도 설정으로 저장하지 않고 버린다."""
    from Core.runtime import lan_addresses
    rows = [{"address": "192.168.0.10", "interface": "Wi-Fi", "primary": True}]
    monkeypatch.setattr(lan_addresses, "private_ipv4_addresses", lambda: [dict(r) for r in rows])
    c = make_client(tmp_path, monkeypatch)
    full = c.get("/api/config").json()["config"]
    assert full["LAN_ADDRESSES"] == rows
    r = c.put("/api/config", json=full)
    assert r.status_code == 200 and "LAN_ADDRESSES" not in r.json()["changed_keys"]
    assert "LAN_ADDRESSES" not in server_config.snapshot()


# ── 키 파일에 쓰지 못할 때(점검 2026-11-17 S-11) ───────────────────────────────────────────
def test_access_token_write_failure_answers_with_a_plain_reason_and_no_token(tmp_path, monkeypatch):
    """접속 코드를 키 파일(data/secrets.json)에 쓰지 못하면(다른 프로그램이 잡고 있음·저장 공간) 사유 없는 500 대신 쉬운 사유와
    할 일(detail — 웹이 "접속 코드를 만들지 못했습니다: …" 뒤에 붙인다), 원문은 tech에만. 토큰은 응답 어디에도 없고 저장도 안 됐다."""
    c = make_client(tmp_path, monkeypatch)

    def locked(*args, **kwargs):
        raise PermissionError(13, "Access is denied", str(tmp_path / "data" / "secrets.json.tmp"))

    monkeypatch.setattr(secrets.os, "replace", locked)
    r = c.put("/api/access-token", json={"token": TOKEN})
    body = r.json()
    assert r.status_code == 500
    assert body["detail"] == "파일에 쓰지 못했습니다 — 잠시 뒤 다시 눌러 보세요. 계속되면 저장 공간이 남아 있는지 확인하세요"
    assert body["detail_i18n"][0]["tpl"] == body["detail"]
    assert body["tech"].startswith("PermissionError") and TOKEN not in r.text
    assert secrets.access_token_status() == (False, None)


def test_access_token_turn_off_write_failure_keeps_the_token_and_says_why(tmp_path, monkeypatch):
    """[끄기]가 파일에 쓰지 못해도 같은 모양의 500 — 접속 코드는 켜진 그대로다."""
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/access-token", json={"token": TOKEN}).status_code == 200

    def locked(*args, **kwargs):
        raise PermissionError(13, "Access is denied", "secrets.json.tmp")

    monkeypatch.setattr(secrets.os, "replace", locked)
    r = c.delete("/api/access-token")
    body = r.json()
    assert r.status_code == 500 and body["detail"].startswith("파일에 쓰지 못했습니다 — ")
    assert body["tech"].startswith("PermissionError") and TOKEN not in r.text
    assert secrets.get_access_token() == TOKEN
