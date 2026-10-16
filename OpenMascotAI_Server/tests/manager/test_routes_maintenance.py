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


def test_backup_open_folder_opens_only_the_backup_folder(client, monkeypatch):
    """'자동 백업' 카드 [폴더 열기](탭별 기본 화면 5d) — 서버가 정한 자동 백업 폴더만 연다(없으면 만든다). 본문의 경로는 읽지 않는다."""
    opened = []
    monkeypatch.setattr(maintenance.browse, "open_folder", opened.append)
    body = client.post("/api/backup/open-folder", json={"folder": "C:/Windows"}).json()
    assert body == {"ok": True, "folder": auto_backup.backups_dir()}
    assert opened == [auto_backup.backups_dir()] and os.path.isdir(auto_backup.backups_dir())


def test_backup_open_folder_failure_is_a_plain_500_with_details(client, monkeypatch):
    """열지 못하면 500 — 기본 화면에는 쉬운 사유(detail_i18n), 원문은 tech('▸ 자세히')."""
    def boom(_folder):
        raise OSError("no file manager")

    monkeypatch.setattr(maintenance.browse, "open_folder", boom)
    r = client.post("/api/backup/open-folder")
    assert r.status_code == 500
    body = r.json()
    assert [m["tpl"] for m in body["detail_i18n"]] == ["백업 폴더를 열지 못했습니다 — 서버 폴더의 data/backups를 직접 열어 보세요"]
    assert body["tech"] == "OSError: no file manager"


def test_backup_open_folder_makes_the_folder_before_opening_it(client, monkeypatch):
    """자동 백업이 아직 하나도 없어 data/backups가 없을 때도 [폴더 열기]는 빈 폴더를 연다 — 폴더를 먼저 만들고 그다음에 파일 관리자를
    부른다(가짜 opener가 부를 때의 폴더 있음을 기록한다)."""
    seen = []
    monkeypatch.setattr(maintenance.browse, "open_folder", lambda folder: seen.append((folder, os.path.isdir(folder))))
    assert not os.path.exists(auto_backup.backups_dir())
    assert client.post("/api/backup/open-folder").status_code == 200
    assert seen == [(auto_backup.backups_dir(), True)]


def test_backup_open_folder_refuses_when_a_file_is_in_the_way(client, monkeypatch):
    """data/backups 자리에 같은 이름의 파일이 있으면 폴더를 만들 수 없다 — 500(쉬운 사유 + 원문 tech), 파일 관리자는 부르지 않고 그 파일도
    그대로 둔다."""
    opened = []
    monkeypatch.setattr(maintenance.browse, "open_folder", opened.append)
    folder = auto_backup.backups_dir()
    os.makedirs(os.path.dirname(folder), exist_ok=True)
    with open(folder, "wb") as f:
        f.write(b"x")
    r = client.post("/api/backup/open-folder")
    assert r.status_code == 500 and opened == []
    body = r.json()
    assert [m["tpl"] for m in body["detail_i18n"]] == ["백업 폴더를 열지 못했습니다 — 서버 폴더의 data/backups를 직접 열어 보세요"]
    assert body["tech"].startswith("FileExistsError") and os.path.isfile(folder)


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



def test_autostart_registration_failure_is_plain_with_details(client, monkeypatch):
    """Windows 시작 프로그램 등록이 실패하면 500 — 홈 결과 알림에는 할 일까지 쉬운 사유(detail_i18n), 원문은 tech(예전에는 예외 글이 사유에
    그대로 들어가 "[WinError 5] …"가 기본 화면에 보였다 — 관리 패널 5d 후속)."""
    monkeypatch.setattr(maintenance.autostart, "supported", lambda: True)

    def boom(_on):
        raise OSError("[WinError 5] denied")

    monkeypatch.setattr(maintenance.autostart, "set_login", boom)
    r = client.put("/api/autostart", json={"login": True})
    assert r.status_code == 500
    body = r.json()
    assert [m["tpl"] for m in body["detail_i18n"]] == [
        "Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 프로그램이 막고 있는지 확인하세요"]
    assert "WinError" not in body["detail"] and body["tech"] == "OSError: [WinError 5] denied"
    r = client.put("/api/autostart", json={"login": False})
    assert r.status_code == 500 and r.json()["detail_i18n"][0]["tpl"].startswith("Windows 시작 프로그램에서 빼지 못했습니다 — ")
