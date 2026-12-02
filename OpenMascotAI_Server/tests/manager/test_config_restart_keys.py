# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_config_restart_keys.py
# 재시작이 필요 없는 설정(보고서 F17) — config_service의 분류표(관리 패널 전용 / 재시작 필요)와 PUT /api/config 응답의
# restart_required·restart_keys·changed_keys. 표 완전성(모든 설정 키가 분류됨), 관리 전용만 바뀐 경우(재시작 없음),
# 재시작 키가 섞인 경우(재시작), 바뀐 키가 없는 경우(예전처럼 재시작 — 기본 동작 불변)를 본다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

import Core.runtime.server_config as server_config
from Core.manager import config_service
from .test_manager_app import (_capture_system_records, _pump, make_client, restore_server_config_globals,  # noqa: F401
                               reset_manager_loggers)


# ── 분류표 ────────────────────────────────────────────────────────────────────
def test_every_setting_key_is_classified_exactly_once():
    """snapshot()의 모든 키(= DB 컬럼으로 저장되는 설정 전부)가 표에 한 번씩 — 새 설정을 넣으면 여기서 분류를 강제한다."""
    table = config_service.SETTING_APPLY
    snap_keys = set(server_config.snapshot())
    assert set(table) == snap_keys, (f"표에 없는 키: {sorted(snap_keys - set(table))} / "
                                     f"설정에 없는 표 항목: {sorted(set(table) - snap_keys)}")
    assert set(server_config.DB_TO_APPLY.values()) <= set(table)
    assert set(table.values()) <= {config_service.APPLY_PANEL, config_service.APPLY_RESTART}


def test_panel_only_keys_are_the_ones_only_the_panel_reads():
    """관리 패널 전용 = 메인 서버·자식 프로세스가 읽지 않는 값(단가·컨셉 생성 재료·GPU 구성 기록)."""
    assert config_service.PANEL_ONLY_KEYS == frozenset(
        {"API_PRICE_INPUT", "API_PRICE_OUTPUT", "API_PRICE_CACHE", "CHARACTER_PROFILE", "GPU_DEVICES"})
    for key in ("CHARACTER_CONCEPT", "CHARACTER_NAME", "USER_NAME", "TTS_REF_AUDIO_OVERRIDES", "LORA_PATH",
                "TTS_SPEED", "API_DAILY_TOKEN_BUDGET", "MAIN_SERVER_HOST"):
        assert config_service.needs_restart(key), key


def test_unclassified_keys_safely_need_a_restart():
    assert config_service.needs_restart("SOMETHING_NEW_NOBODY_CLASSIFIED") is True
    assert config_service.needs_restart("API_PRICE_INPUT") is False


# ── 바뀐 키 판정·재시작 계획 ──────────────────────────────────────────────────
def test_changed_settings_ignores_type_only_differences():
    before = {"LLM_TEMPERATURE": 0.8, "LLM_TOP_K": 40, "GPU_INDEX": "0", "CHARACTER_PROFILE": {"a": "1"}}
    after = {"LLM_TEMPERATURE": "0.8", "LLM_TOP_K": 40.0, "GPU_INDEX": "0", "CHARACTER_PROFILE": {"a": "1"}}
    assert config_service.changed_settings(before, after) == []
    after["CHARACTER_PROFILE"] = {"a": "2"}
    after["LLM_TOP_K"] = 41
    assert config_service.changed_settings(before, after) == ["CHARACTER_PROFILE", "LLM_TOP_K"]


def test_changed_settings_does_not_treat_booleans_as_numbers():
    assert config_service.changed_settings({"SWA_FULL": False}, {"SWA_FULL": 0}) == ["SWA_FULL"]


def test_restart_plan_panel_only_change_needs_no_restart():
    before = server_config.snapshot()
    after = {**before, "API_PRICE_INPUT": 9.5, "CHARACTER_PROFILE": {"traits": "새 특성"}}
    plan = config_service.restart_plan(before, after)
    assert plan == {"restart_required": False, "restart_keys": [],
                    "changed_keys": ["API_PRICE_INPUT", "CHARACTER_PROFILE"]}


def test_restart_plan_mixed_change_lists_only_restart_keys():
    before = server_config.snapshot()
    after = {**before, "API_PRICE_INPUT": 9.5, "CHARACTER_CONCEPT": before["CHARACTER_CONCEPT"] + " 추가"}
    plan = config_service.restart_plan(before, after)
    assert plan["restart_required"] is True and plan["restart_keys"] == ["CHARACTER_CONCEPT"]
    assert plan["changed_keys"] == ["API_PRICE_INPUT", "CHARACTER_CONCEPT"]


def test_restart_plan_without_changes_follows_the_caller_default():
    snap = server_config.snapshot()
    # [설정 적용]은 바뀐 게 없어도 예전처럼 재시작한다(웹 확인창이 이미 재시작을 물었다) — 기본 동작 불변
    assert config_service.restart_plan(snap, dict(snap), restart_if_unchanged=True)["restart_required"] is True
    # 프로필 불러오기처럼 덮어쓸 것이 없으면 재시작할 이유가 없다
    assert config_service.restart_plan(snap, dict(snap))["restart_required"] is False


def test_restart_plan_compares_restart_keys_with_the_running_server():
    """실행 중이면 재시작 키는 '지금 떠 있는 서버의 기동 설정'과 비교한다 — 저장만 하고 재시작을 미룬 변경도 잡는다(검토 S8 #5)."""
    launched = server_config.snapshot()
    before = {**launched, "CHARACTER_CONCEPT": launched["CHARACTER_CONCEPT"] + " (불러옴)"}
    after = {**before, "API_PRICE_INPUT": 7.0}
    plan = config_service.restart_plan(before, after, running=launched)
    assert plan == {"restart_required": True, "restart_keys": ["CHARACTER_CONCEPT"], "changed_keys": ["API_PRICE_INPUT"]}
    # 실행 중 서버와 같은 값으로 되돌리면 다시 띄울 것이 없다
    back = {**before, "CHARACTER_CONCEPT": launched["CHARACTER_CONCEPT"]}
    plan = config_service.restart_plan(before, back, running=launched)
    assert plan["restart_required"] is False and plan["restart_keys"] == [] and plan["changed_keys"] == ["CHARACTER_CONCEPT"]
    # 바뀐 것이 없을 때의 호환(예전처럼 재시작)은 그대로
    assert config_service.restart_plan(launched, dict(launched), running=launched,
                                       restart_if_unchanged=True)["restart_required"] is True


# ── PUT /api/config 응답 ─────────────────────────────────────────────────────
@pytest.fixture
def running(monkeypatch):
    """메인 서버가 실행 중인 것처럼 보이게 하고 재시작 호출을 기록한다(실제 프로세스 없음)."""
    from Core.manager.supervisor import ManagedProcess
    monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
    return []


def _spy_restart(client, calls):
    sup = client.app.state.supervisor

    async def rec(*a, **kw):
        calls.append("restart")

    sup.restart = rec


def test_put_with_only_panel_keys_saves_without_restarting(tmp_path, monkeypatch, running):
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        body = c.put("/api/config", json={"API_PRICE_INPUT": 2.5, "CHARACTER_PROFILE": {"traits": "차분함"}}).json()
        assert body["ok"] is True and body["db_saved"] is True
        assert body["restarted"] is False and body["restart_required"] is False
        assert body["restart_keys"] == [] and body["changed_keys"] == ["API_PRICE_INPUT", "CHARACTER_PROFILE"]
        c.get("/api/state")
        cfg = c.get("/api/config").json()["config"]
        assert cfg["API_PRICE_INPUT"] == 2.5 and cfg["CHARACTER_PROFILE"] == {"traits": "차분함"}
    assert running == []
    assert server_config.API.PRICE_INPUT == 2.5        # 관리 패널은 저장 즉시 새 값을 쓴다


def test_put_with_a_restart_key_restarts_and_names_it(tmp_path, monkeypatch, running):
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        body = c.put("/api/config", json={"API_PRICE_INPUT": 2.5, "CHARACTER_CONCEPT": "새 컨셉 글"}).json()
        assert body["restarted"] is True and body["restart_required"] is True
        assert body["restart_keys"] == ["CHARACTER_CONCEPT"]
        assert body["changed_keys"] == ["API_PRICE_INPUT", "CHARACTER_CONCEPT"]
        assert _pump(c, lambda: "restart" in running)


def test_put_without_changes_still_restarts_like_before(tmp_path, monkeypatch, running):
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        full = c.get("/api/config").json()["config"]
        body = c.put("/api/config", json=full).json()
        assert body["changed_keys"] == [] and body["restart_keys"] == []
        assert body["restart_required"] is True and body["restarted"] is True
        assert _pump(c, lambda: "restart" in running)


def test_put_while_stopped_reports_restart_required_without_restarting(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.put("/api/config", json={"CHARACTER_NAME": "시험용 캐릭터"}).json()   # 기본값(히요리)·개발 PC 저장값과 다른 이름
        assert body["restarted"] is False                     # 서버가 꺼져 있다 — 다음 시작 때 반영
        assert body["restart_required"] is True and body["restart_keys"] == ["CHARACTER_NAME"]


def test_put_after_a_deferred_restart_still_restarts_the_running_server(tmp_path, monkeypatch, running):
    """프로필을 불러오고 재시작을 미뤘다(실행 중 서버는 옛 컨셉) — 그 뒤 관리 전용 키만 바꿔 [설정 적용]해도, 실행 중 서버와
    다른 재시작 키가 남아 있으므로 재시작한다(검토 S8 #5)."""
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        c.app.state.supervisor._remember_launch_settings()                  # 지금 설정으로 떠 있다
        server_config._apply({**server_config.snapshot(), "CHARACTER_CONCEPT": "불러온 프로필의 컨셉"})   # 재시작 없이 저장
        body = c.put("/api/config", json={"API_PRICE_INPUT": 3.0}).json()
        assert body["changed_keys"] == ["API_PRICE_INPUT"]
        assert body["restart_required"] is True and body["restart_keys"] == ["CHARACTER_CONCEPT"]
        assert body["restarted"] is True
        assert _pump(c, lambda: "restart" in running)


def test_put_with_nothing_pending_for_the_running_server_skips_the_restart(tmp_path, monkeypatch, running):
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        c.app.state.supervisor._remember_launch_settings()
        body = c.put("/api/config", json={"API_PRICE_INPUT": 3.0}).json()
        assert body["restart_required"] is False and body["restart_keys"] == [] and body["restarted"] is False
        c.get("/api/state")
    assert running == []


def test_get_config_lists_the_panel_only_keys_for_the_web(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/config").json()
    # API 키 칸도 함께 — 바꿔도 재시작이 필요 없다(메인 서버가 요청마다 secrets.json을 읽는다, 스펙 2026-10-13 control-panel-ui §5-2 — 계획 7)
    assert body["panel_only_keys"] == sorted(config_service.PANEL_ONLY_KEYS | {config_service.API_KEY_FIELD})
    assert "API_KEY" in body["panel_only_keys"] and "API_KEY" not in config_service.SETTING_APPLY
    assert "panel_only_keys" not in body["config"]


def test_get_config_carries_setting_defaults_and_the_keys_to_ignore(tmp_path, monkeypatch):
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §7)용 읽기 전용 표 — config 밖 최상위의 defaults·defaults_ignore."""
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/config").json()
    assert body["defaults"] == config_service.setting_defaults()
    assert body["defaults_ignore"] == list(config_service.DEFAULTS_IGNORE)
    assert "defaults" not in body["config"] and "defaults_ignore" not in body["config"]


def test_get_config_still_answers_when_the_defaults_table_fails(tmp_path, monkeypatch):
    """기본값 표(스키마 DDL을 읽는다)가 스키마 실수로 실패해도 GET /api/config는 깨지지 않는다 — 로그를 남기고 defaults는 {}
    (숨긴 값 알림만 빠지고 설정 화면은 그대로 뜬다)."""
    import sqlite3

    def broken():
        raise sqlite3.OperationalError('near "DEFAULT": syntax error')

    monkeypatch.setattr(config_service, "setting_defaults", broken)
    with make_client(tmp_path, monkeypatch) as c:
        records = _capture_system_records()
        r = c.get("/api/config")
    assert r.status_code == 200
    body = r.json()
    assert body["defaults"] == {} and body["defaults_ignore"] == list(config_service.DEFAULTS_IGNORE)
    assert body["config"]["CONTEXT"] == server_config.snapshot()["CONTEXT"]          # 설정은 그대로 온다
    assert [rec for rec in records if "서버 설정 기본값을 만들지 못했습니다" in rec.getMessage() and rec.exc_info]


def test_put_config_ignores_the_read_only_defaults_tables(tmp_path, monkeypatch):
    """GET이 config 밖에 싣는 읽기 전용 표(defaults·defaults_ignore)가 PUT에 섞여 와도 설정으로 다루지 않는다 — 표 안의 값은
    아무 설정도 바꾸지 않고 같이 온 보통 키만 저장된다(200)."""
    before = server_config.snapshot()
    price = before["API_PRICE_INPUT"] + 1.5
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"API_PRICE_INPUT": price,
                                       "defaults": {"CONTEXT": before["CONTEXT"] + 1024, "API_PRICE_INPUT": price + 1},
                                       "defaults_ignore": ["GPU_INDEX", "CONTEXT"]})
    assert r.status_code == 200
    assert r.json()["changed_keys"] == ["API_PRICE_INPUT"]
    after = server_config.snapshot()
    assert after["API_PRICE_INPUT"] == price and after["CONTEXT"] == before["CONTEXT"]
    assert "defaults" not in after and "defaults_ignore" not in after


# ── 웹이 재시작을 묻지 않은 저장(W3) — ?defer_restart=1이면 저장만 하고 재시작은 웹이 물은 뒤로 미룬다 ────────────
def test_deferred_put_saves_but_leaves_the_restart_to_the_panel(tmp_path, monkeypatch, running):
    """웹은 관리 전용 값만 바뀐 것 같으면 확인 없이 저장한다 — 그래도 서버 판정(기동 시점 설정·정규화)이 재시작을 요구하면
    멋대로 재시작하지 않고 restart_deferred로 알려, 웹이 물은 뒤 POST /api/server/restart로 재시작한다."""
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        c.app.state.supervisor._remember_launch_settings()
        server_config._apply({**server_config.snapshot(), "CHARACTER_CONCEPT": "불러온 프로필의 컨셉"})   # 미뤄 둔 재시작
        body = c.put("/api/config?defer_restart=1", json={"API_PRICE_INPUT": 4.0}).json()
        assert body["ok"] is True and body["db_saved"] is True
        assert body["restart_required"] is True and body["restart_keys"] == ["CHARACTER_CONCEPT"]
        assert body["restarted"] is False and body["restart_deferred"] is True
        assert server_config.API.PRICE_INPUT == 4.0                         # 저장은 됐다
        c.get("/api/state")
    assert running == []


def test_deferred_put_with_only_panel_keys_neither_restarts_nor_defers(tmp_path, monkeypatch, running):
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        c.app.state.supervisor._remember_launch_settings()
        body = c.put("/api/config?defer_restart=1", json={"API_PRICE_INPUT": 4.0}).json()
        assert body["restart_required"] is False and body["restarted"] is False and body["restart_deferred"] is False
        c.get("/api/state")
    assert running == []


def test_deferred_put_with_nothing_changed_does_not_ask_for_a_restart(tmp_path, monkeypatch, running):
    """묻지 않은 저장에서 바뀐 키가 하나도 없으면(웹은 관리 전용 값이 바뀐 줄 알았지만 정규화하면 같다) 재시작을 맡기지 않는다 —
    '바뀐 것이 없어도 예전처럼 재시작'은 웹이 미리 재시작을 물은 저장에만 해당한다(검토 W3 #2)."""
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        c.app.state.supervisor._remember_launch_settings()
        full = c.get("/api/config").json()["config"]
        body = c.put("/api/config?defer_restart=1", json=full).json()
        assert body["changed_keys"] == [] and body["restart_keys"] == []
        assert body["restart_required"] is False and body["restart_deferred"] is False and body["restarted"] is False
        c.get("/api/state")
    assert running == []


def test_deferred_put_while_stopped_has_nothing_to_defer(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.put("/api/config?defer_restart=1", json={"CHARACTER_NAME": "시험용 캐릭터"}).json()   # 기본값과 다른 이름
        assert body["restart_required"] is True and body["restarted"] is False
        assert body["restart_deferred"] is False                            # 꺼져 있으면 다음 시작 때 반영 — 물을 재시작이 없다


def test_put_with_only_a_key_while_stopped_needs_no_restart(tmp_path, monkeypatch):
    """꺼진 서버에 API 키만 저장(웹은 꺼져 있으면 defer_restart 없이 보낸다)해도 "다음에 켤 때 반영"이 아니다 — 키는 재시작 없이 반영되므로
    (메인 서버가 요청마다 secrets.json을 읽는다) 바뀐 설정이 없으면 재시작으로 보지 않는다(웹 버튼은 "(재시작 없음)"이었다 — 계획 7 검토 수정)."""
    with make_client(tmp_path, monkeypatch) as c:
        body = c.put("/api/config", json={"API_PRESET": server_config.API.PRESET, "API_KEY": "sk-only-a-key-1234"}).json()
        assert body["ok"] is True and body["api_key_saved"] is True and body["changed_keys"] == []
        assert body["restart_required"] is False and body["restarted"] is False and body["restart_deferred"] is False


def test_put_with_only_a_key_while_running_does_not_restart(tmp_path, monkeypatch, running):
    """떠 있는 서버에 키만 보낸 저장도 다시 시작하지 않는다(재시작을 묻지 않은 저장이든 아니든) — 키와 함께 재시작 키가 바뀌었으면 그대로 재시작."""
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        c.app.state.supervisor._remember_launch_settings()
        body = c.put("/api/config", json={"API_KEY": "sk-only-a-key-5678"}).json()
        assert body["restart_required"] is False and body["restarted"] is False
        body = c.put("/api/config", json={"API_KEY": "sk-key-and-concept-9012", "CHARACTER_CONCEPT": "새 컨셉 글"}).json()
        assert body["restart_required"] is True and body["restart_keys"] == ["CHARACTER_CONCEPT"] and body["restarted"] is True
        assert _pump(c, lambda: "restart" in running)


def test_plain_put_still_restarts_and_never_defers(tmp_path, monkeypatch, running):
    with make_client(tmp_path, monkeypatch) as c:
        _spy_restart(c, running)
        body = c.put("/api/config", json={"CHARACTER_CONCEPT": "새 컨셉 글"}).json()
        assert body["restarted"] is True and body["restart_deferred"] is False
        assert _pump(c, lambda: "restart" in running)
