# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_routes_maintenance.py
# Core/manager/routes/maintenance.py — DB 자동 백업 설정(보고서 D19/F4)·진단 로그 파일(D18) 읽기·쓰기 API.
# 화면은 웹 W3 몫 — 여기서는 API 계약만 본다. ui_prefs.json·백업·로그 폴더는 tmp(DB_PATH 격리)에 생긴다.
# ──────────────────────────────────────────────────────────────────────────────
import os

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from Core.db import auto_backup
from Core.manager import diag_log
from Core.manager.routes import maintenance
from Core.runtime import ui_prefs


@pytest.fixture
def client():
    app = FastAPI()
    app.include_router(maintenance.build_router(None))
    yield TestClient(app)
    diag_log.apply(False)


def test_backup_settings_read_defaults(client):
    body = client.get("/api/backup/settings").json()
    assert body["enabled"] is True and body["keep"] == 7
    assert body["keep_min"] == 1 and body["keep_max"] == ui_prefs.AUTO_BACKUP_KEEP_MAX
    assert body["folder"] == auto_backup.backups_dir() and body["backups"] == []


def test_backup_settings_write_and_validate(client):
    body = client.put("/api/backup/settings", json={"enabled": False, "keep": 3}).json()
    assert body["enabled"] is False and body["keep"] == 3
    assert ui_prefs.auto_backup_settings() == {"enabled": False, "keep": 3}
    for bad in ({"keep": 0}, {"keep": "3"}, {"enabled": "off"}, {"keep": 10 ** 6}):
        assert client.put("/api/backup/settings", json=bad).status_code == 400
    assert ui_prefs.auto_backup_settings() == {"enabled": False, "keep": 3}
    # 거부 사유는 사람 말 + 번역 템플릿(웹 api.js가 detail_i18n을 tErr로 번역한다)
    body = client.put("/api/backup/settings", json={"keep": 0, "enabled": "off"}).json()
    tpls = [m["tpl"] for m in body["detail_i18n"]]
    assert tpls == ["자동 백업 켜기 값은 켬·끔(true·false)이어야 합니다", "보관 개수는 {0}~{1} 사이의 정수여야 합니다"]
    assert "60" in body["detail"]


def test_backup_list_is_newest_first(client):
    folder = auto_backup.backups_dir()
    os.makedirs(folder)
    for name in ("lucia-auto-20261001-080000.db", "lucia-auto-20261002-080000-clear-logs.db", "other.db"):
        with open(os.path.join(folder, name), "wb") as f:
            f.write(b"x")
    assert client.get("/api/backup/settings").json()["backups"] == [
        "lucia-auto-20261002-080000-clear-logs.db", "lucia-auto-20261001-080000.db"]


def test_diag_log_toggle_takes_effect_without_restart(client):
    body = client.get("/api/diagnostics/log-file").json()
    assert body == {"enabled": False, "active": False, "path": diag_log.log_path()}
    body = client.put("/api/diagnostics/log-file", json={"enabled": True}).json()
    assert body["enabled"] is True and body["active"] is True
    assert ui_prefs.diag_log_enabled() is True and diag_log.current_handler() is not None
    body = client.put("/api/diagnostics/log-file", json={"enabled": False}).json()
    assert body["enabled"] is False and body["active"] is False and diag_log.current_handler() is None
    r = client.put("/api/diagnostics/log-file", json={"enabled": "yes"})
    assert r.status_code == 400
    assert r.json()["detail_i18n"][0]["tpl"] == "진단 로그 파일 켜기 값은 켬·끔(true·false)이어야 합니다"
