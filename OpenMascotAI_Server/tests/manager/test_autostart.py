# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_autostart.py
# 서버 자동 시작·로그인 시 관리 패널 실행(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐).
#   · 설정: data/ui_prefs.json의 auto_start_server(관리 패널 설정 — 재시작 없음, DB_PATH 격리로 tmp에 생긴다)
#   · 로그인 시 실행: HKCU Run 값 하나(등록이 곧 상태) — 실 레지스트리를 건드리지 않게 winreg를 가짜로 바꿔 끼운다.
#     명령의 파이썬은 같은 폴더의 pythonw.exe(묶음 S11 사용자 결정 — 명령 창 없이), 예전 python.exe 등록은 stale
#   · 관리 앱: 기동 점검 뒤 자동 시작이 켜져 있으면 메인 서버 시작을 예약(이미 실행 중·준비 안 됨·컨셉 생성 중이면 생략)
#   · 진입 파일: 로그인 시 실행은 작업 폴더가 System32라 서버 폴더로 옮긴 뒤 띄운다
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
import threading
import time

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from Core.manager import autostart, concept_gen
from Core.manager.routes import maintenance
from Core.runtime import ui_prefs
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


class FakeWinreg:
    """winreg 대역 — HKCU Run 키 하나의 값들을 dict로 들고, 실패를 주입할 수 있다(실 레지스트리 불변)."""
    HKEY_CURRENT_USER = object()
    KEY_QUERY_VALUE = 1
    KEY_SET_VALUE = 2
    REG_SZ = 1

    def __init__(self, values=None, fail=None):
        self.values = dict(values or {})
        self.fail = fail             # 쓰기에서 던질 예외(없으면 성공)
        self.opened = []             # (경로, 접근 권한)

    class _Key:
        def __enter__(self):
            return self

        def __exit__(self, *exc):
            return False

    def OpenKey(self, root, path, reserved=0, access=1):
        assert root is self.HKEY_CURRENT_USER
        self.opened.append((path, access))
        return self._Key()

    def CreateKeyEx(self, root, path, reserved=0, access=2):
        return self.OpenKey(root, path, reserved, access)

    def QueryValueEx(self, key, name):
        if name not in self.values:
            raise FileNotFoundError(name)
        return self.values[name], self.REG_SZ

    def SetValueEx(self, key, name, reserved, kind, value):
        if self.fail:
            raise self.fail
        assert kind == self.REG_SZ
        self.values[name] = value

    def DeleteValue(self, key, name):
        if self.fail:
            raise self.fail
        if name not in self.values:
            raise FileNotFoundError(name)
        del self.values[name]


@pytest.fixture
def reg(monkeypatch):
    """가짜 레지스트리를 끼우고 Windows처럼 보이게 한다(실 HKCU 불변)."""
    fake = FakeWinreg()
    monkeypatch.setattr(autostart, "_winreg", lambda: fake)
    monkeypatch.setattr(autostart, "supported", lambda: True)
    return fake


# ── 설정(ui_prefs) ────────────────────────────────────────────────────────────
def test_auto_start_server_is_off_by_default_and_kept_in_ui_prefs():
    assert ui_prefs.auto_start_server() is False                       # 결정 G10: 기본 꺼짐
    ui_prefs.set_auto_start_server(True)
    assert ui_prefs.auto_start_server() is True
    ui_prefs.set_diag_log_enabled(True)                                # 다른 설정과 한 파일을 나눠 쓴다 — 서로 지우지 않는다
    assert ui_prefs.auto_start_server() is True and ui_prefs.diag_log_enabled() is True
    with pytest.raises(ValueError):
        ui_prefs.set_auto_start_server("yes")


# ── 로그인 시 실행(HKCU Run) ──────────────────────────────────────────────────
def test_launch_command_quotes_the_interpreter_and_the_entry_script():
    cmd = autostart.launch_command(executable=r"C:\Program Files\Py 3\python.exe", frozen=False)
    assert cmd == f'"C:\\Program Files\\Py 3\\python.exe" "{autostart.ENTRY_SCRIPT}"'
    assert os.path.basename(autostart.ENTRY_SCRIPT) == "openmascotai.py" and os.path.isfile(autostart.ENTRY_SCRIPT)
    # 얼린 실행 파일(배포용 exe)은 그 파일 하나가 진입점이다
    assert autostart.launch_command(executable=r"D:\OMA\OpenMascotAI_Server.exe", frozen=True) == \
        '"D:\\OMA\\OpenMascotAI_Server.exe"'


def test_launch_command_prefers_pythonw_from_the_same_folder(tmp_path):
    """로그인 시 실행은 같은 폴더의 pythonw.exe로 띄운다 — python.exe면 검은 명령 창이 같이 뜨고 그 창을 닫으면 패널도
    꺼졌다(묶음 S11 사용자 결정). pythonw.exe가 없으면 python.exe 그대로, 이미 pythonw.exe면 그대로."""
    folder = tmp_path / "Py 3"
    folder.mkdir()
    py, pyw = folder / "python.exe", folder / "pythonw.exe"
    py.write_bytes(b"")
    assert autostart.launch_command(executable=str(py), frozen=False) == f'"{py}" "{autostart.ENTRY_SCRIPT}"'
    pyw.write_bytes(b"")
    expected = f'"{pyw}" "{autostart.ENTRY_SCRIPT}"'
    assert autostart.launch_command(executable=str(py), frozen=False) == expected
    assert autostart.launch_command(executable=str(pyw), frozen=False) == expected


def test_login_is_off_until_registered_and_registers_the_current_command(reg):
    assert autostart.login_status() == {"supported": True, "registered": False, "stale": False}
    autostart.set_login(True)
    assert reg.values == {autostart.RUN_VALUE_NAME: autostart.launch_command()}
    assert autostart.login_status() == {"supported": True, "registered": True, "stale": False}
    assert all(path == autostart.RUN_KEY_PATH for path, _ in reg.opened)
    autostart.set_login(False)
    assert reg.values == {}
    autostart.set_login(False)                                         # 이미 꺼져 있어도 오류가 아니다
    assert autostart.login_status()["registered"] is False


def test_a_moved_install_is_reported_stale_and_registering_again_fixes_it(reg):
    """포터블 설치를 옮기면 등록된 명령이 옛 경로를 가리킨다 — 상태가 알리고, 다시 켜면 지금 경로로 고친다."""
    reg.values[autostart.RUN_VALUE_NAME] = '"C:\\old\\python.exe" "C:\\old\\openmascotai.py"'
    assert autostart.login_status() == {"supported": True, "registered": True, "stale": True}
    autostart.set_login(True)
    assert reg.values[autostart.RUN_VALUE_NAME] == autostart.launch_command()
    assert autostart.login_status()["stale"] is False


def test_an_old_python_exe_entry_reads_stale_and_registering_again_switches_to_pythonw(client, reg, tmp_path,
                                                                                       monkeypatch):
    """예전 등록(python.exe — 명령 창이 같이 뜨던 것)은 지금 명령(pythonw.exe)과 달라 stale — 화면이 [다시 등록]을 권하고,
    다시 켜면 pythonw.exe로 바뀐다. 그렇게 로그인으로 뜬 패널(sys.executable이 pythonw.exe)에서도 같은 명령이라 stale이
    아니다."""
    py, pyw = tmp_path / "python.exe", tmp_path / "pythonw.exe"
    py.write_bytes(b"")
    pyw.write_bytes(b"")
    monkeypatch.setattr(autostart.sys, "executable", str(py))
    reg.values[autostart.RUN_VALUE_NAME] = f'"{py}" "{autostart.ENTRY_SCRIPT}"'
    assert autostart.login_status() == {"supported": True, "registered": True, "stale": True}
    assert client.get("/api/autostart").json()["login_stale"] is True
    body = client.put("/api/autostart", json={"login": True}).json()              # [다시 등록]
    assert body["login"] is True and body["login_stale"] is False
    assert reg.values[autostart.RUN_VALUE_NAME] == f'"{pyw}" "{autostart.ENTRY_SCRIPT}"'
    monkeypatch.setattr(autostart.sys, "executable", str(pyw))                      # 로그인으로 뜬 패널
    assert autostart.login_status()["stale"] is False


def test_other_programs_run_entries_are_left_alone(reg):
    reg.values["SomethingElse"] = '"C:\\x.exe"'
    autostart.set_login(True)
    autostart.set_login(False)
    assert reg.values == {"SomethingElse": '"C:\\x.exe"'}


def test_registry_failure_is_raised_for_the_route_to_explain(reg):
    reg.fail = PermissionError("access denied")
    with pytest.raises(OSError):
        autostart.set_login(True)


def test_an_unreadable_run_key_reads_as_not_registered(reg, monkeypatch):
    """상태 읽기는 곁가지다 — Run 키를 읽지 못해도(권한 등) GET /api/autostart가 터지지 않고 '등록 안 됨'으로 본다."""
    def deny(*a, **kw):
        raise PermissionError("denied")
    monkeypatch.setattr(reg, "OpenKey", deny)
    assert autostart.registered_command() is None
    assert autostart.login_status() == {"supported": True, "registered": False, "stale": False}


@pytest.mark.skipif(os.name != "nt", reason="winreg는 Windows만")
def test_real_registry_writes_are_refused_even_without_the_fake(monkeypatch):
    """tests/manager/conftest의 자동 가드 — reg 픽스처를 빠뜨린 테스트도 실 HKCU에 쓰지 못한다(쓰기 함수가 바로 실패, 검토 W3 #6).
    읽기(registered_command)는 막지 않는다."""
    import winreg
    # 먼저 가드가 깔렸는지 본다 — 가드가 없을 때 이 호출은 진짜 winreg가 TypeError(None 핸들)로 거절할 뿐 레지스트리를 건드리지
    # 않는다. 가드가 확인된 뒤에만 아래 set_login을 부른다(가드 없이 부르면 실 HKCU에 써 버린다).
    for name in ("SetValueEx", "SetValue", "DeleteValue", "DeleteKey", "DeleteKeyEx", "CreateKey", "CreateKeyEx"):
        with pytest.raises(AssertionError, match="레지스트리"):
            getattr(winreg, name)(None, None)
    monkeypatch.setattr(autostart, "supported", lambda: True)
    with pytest.raises(AssertionError, match="레지스트리"):
        autostart.set_login(True)
    autostart.registered_command()          # 읽기는 그대로 된다(값이 없으면 None)


def test_login_is_unsupported_off_windows(monkeypatch):
    monkeypatch.setattr(autostart, "supported", lambda: False)
    monkeypatch.setattr(autostart, "_winreg", lambda: pytest.fail("winreg를 부르면 안 된다"))
    assert autostart.login_status() == {"supported": False, "registered": False, "stale": False}
    with pytest.raises(RuntimeError):
        autostart.set_login(True)


# ── 관리 API(GET/PUT /api/autostart) ──────────────────────────────────────────
@pytest.fixture
def client(reg):
    app = FastAPI()
    app.include_router(maintenance.build_router(None))
    return TestClient(app)


def test_autostart_route_reads_both_settings(client):
    assert client.get("/api/autostart").json() == {"server": False, "login": False, "login_supported": True,
                                                   "login_stale": False}


def test_autostart_route_saves_each_setting_without_touching_the_other(client, reg):
    body = client.put("/api/autostart", json={"server": True}).json()
    assert body["server"] is True and body["login"] is False and reg.values == {}
    assert ui_prefs.auto_start_server() is True
    body = client.put("/api/autostart", json={"login": True}).json()
    assert body["server"] is True and body["login"] is True
    assert reg.values == {autostart.RUN_VALUE_NAME: autostart.launch_command()}
    body = client.put("/api/autostart", json={"server": False, "login": False}).json()
    assert body == {"server": False, "login": False, "login_supported": True, "login_stale": False}
    assert reg.values == {} and ui_prefs.auto_start_server() is False


@pytest.mark.parametrize("bad", [{"server": "on"}, {"login": 1}, {"server": None, "login": "true"}])
def test_autostart_route_rejects_non_booleans_without_saving(client, reg, bad):
    r = client.put("/api/autostart", json=bad)
    assert r.status_code == 400 and r.json()["detail"] and r.json()["detail_i18n"]
    assert ui_prefs.auto_start_server() is False and reg.values == {}


def test_autostart_route_explains_a_registry_failure(client, reg):
    reg.fail = PermissionError("access denied")
    r = client.put("/api/autostart", json={"login": True})
    assert r.status_code == 500
    body = r.json()
    # 기본 화면 사유는 할 일까지 쉬운 한 줄, 레지스트리 원문은 tech에만(관리 패널 5d 후속 — 계획 8)
    assert body["detail_i18n"][0]["tpl"] == ("Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 "
                                            "프로그램이 막고 있는지 확인하세요")
    assert "access denied" not in body["detail"] and body["tech"] == "PermissionError: access denied"
    assert reg.values == {}


def test_autostart_route_refuses_login_off_windows(monkeypatch):
    monkeypatch.setattr(autostart, "supported", lambda: False)
    app = FastAPI()
    app.include_router(maintenance.build_router(None))
    c = TestClient(app)
    assert c.get("/api/autostart").json()["login_supported"] is False
    r = c.put("/api/autostart", json={"login": True})
    assert r.status_code == 400 and r.json()["detail_i18n"]


# ── 패널 기동 때 서버 자동 시작 ───────────────────────────────────────────────
class _Proc:
    def __init__(self, alive):
        self.alive = alive


class _Supervisor:
    def __init__(self, alive=False):
        self.procs = {"main": _Proc(alive)}

    async def start(self):
        """실제 기동 대신 아무것도 하지 않는다(코루틴만 만든다)."""


def _ready(ok=True):
    return lambda: {"ready": ok, "essentials": {"missing": [] if ok else ["Asr"]},
                    "model": {"ok": ok}, "character": {"ok": True}}


def test_auto_start_does_nothing_when_off():
    scheduled = []
    assert autostart.maybe_auto_start(_Supervisor(), None, scheduled.append, ready=_ready()) == "off"
    assert scheduled == []


def test_auto_start_schedules_the_main_server_after_the_checks():
    ui_prefs.set_auto_start_server(True)
    sup = _Supervisor()
    scheduled = []
    assert autostart.maybe_auto_start(sup, None, scheduled.append, ready=_ready()) == "started"
    assert scheduled == [sup.start]


@pytest.mark.parametrize("case, expected", [("running", "running"), ("not_ready", "not_ready"), ("busy", "busy")])
def test_auto_start_skips_when_running_unready_or_busy(monkeypatch, case, expected):
    ui_prefs.set_auto_start_server(True)
    monkeypatch.setattr(concept_gen, "is_running", lambda: case == "busy")
    scheduled = []
    result = autostart.maybe_auto_start(_Supervisor(alive=case == "running"), None, scheduled.append,
                                        ready=_ready(case != "not_ready"))
    assert result == expected and scheduled == []


def test_manager_runs_auto_start_after_the_essential_check(tmp_path, monkeypatch):
    """create_app의 기동 점검 스레드가 필수 파일 점검 → 자동 시작 → 업데이트 확인 순으로 돌고, 자동 시작은 메인 서버 시작을
    이벤트 루프에서 띄운다(실 프로세스·네트워크 없이 — 점검 함수와 Supervisor.start를 대역으로)."""
    from Core.db import auto_backup
    from Core.manager import db_backup, readiness, startup_checks
    from Core.manager.supervisor import Supervisor
    order = []
    started = threading.Event()
    monkeypatch.setattr(startup_checks, "log_essential_check", lambda gpus=None: order.append("essentials"))
    monkeypatch.setattr(startup_checks, "log_llamacpp_update_check", lambda: order.append("llamacpp"))
    monkeypatch.setattr(startup_checks, "log_server_update_check", lambda svc: order.append("server-update"))
    monkeypatch.setattr(auto_backup, "daily_snapshot", lambda: None)
    monkeypatch.setattr(db_backup, "cleanup_stale_temp_files", lambda: None)
    monkeypatch.setattr(readiness, "setup_check", lambda downloads: {"ready": True})

    async def fake_start(self):
        order.append("start")
        started.set()

    monkeypatch.setattr(Supervisor, "start", fake_start)
    ui_prefs.set_auto_start_server(True)
    real_auto = autostart.maybe_auto_start
    monkeypatch.setattr(autostart, "maybe_auto_start",
                        lambda *a, **kw: order.append("auto") or real_auto(*a, **kw))
    import Core.manager.app as app_mod
    from .test_manager_app import FakeDB
    import Core.hardware.gpu_info as gpu_info
    import Core.runtime.server_config as server_config
    monkeypatch.setattr(server_config, "reload", lambda path=None: None)
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", server_config.DOWNLOAD_DIR)
    monkeypatch.setattr(server_config, "LIB_DIR", str(tmp_path / "Lib"))
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: "")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeDB)
    app = app_mod.create_app(config_path=str(tmp_path / "config.json"), save_dir=str(tmp_path / "Models"),
                             run_startup_checks=True)
    with TestClient(app, base_url="http://127.0.0.1:3990") as c:
        deadline = time.time() + 5
        while not started.is_set() and time.time() < deadline:
            c.get("/api/autostart")                      # 루프가 돌 틈을 준다
            time.sleep(0.02)
    assert started.is_set(), order
    assert order.index("essentials") < order.index("auto") < order.index("start")
    assert order.index("auto") < order.index("llamacpp")


# ── 진입 파일: 로그인 시 실행은 작업 폴더가 System32 ─────────────────────────────
def test_entry_script_moves_to_the_server_folder_before_running(monkeypatch):
    """HKCU Run으로 뜨면 작업 폴더가 서버 폴더가 아니다 — os.getcwd()로 Lib/를 찾는 컨셉 생성 등이 깨지지 않게 옮긴다.
    옮기기 전에 실행한 스크립트 경로(sys.argv[0])를 절대 경로로 굳힌다 — 끊긴 업데이트 복원 뒤 다시 띄울 때(_reexec_command)
    상대 경로가 옮긴 작업 폴더 기준으로 틀어지지 않게."""
    import openmascotai
    before = os.getcwd()
    parent = os.path.dirname(openmascotai.BASE_DIR)
    try:
        os.chdir(parent)
        relative = os.path.join(os.path.basename(openmascotai.BASE_DIR), "openmascotai.py")
        monkeypatch.setattr("sys.argv", [relative, "--flag"])
        openmascotai.use_server_folder()
        assert os.path.normcase(os.getcwd()) == os.path.normcase(openmascotai.BASE_DIR)
        import sys as _sys
        assert os.path.isabs(_sys.argv[0]) and os.path.isfile(_sys.argv[0]) and _sys.argv[1:] == ["--flag"]
        assert os.path.normcase(_sys.argv[0]) == os.path.normcase(os.path.join(openmascotai.BASE_DIR, "openmascotai.py"))
    finally:
        os.chdir(before)
    src = open(openmascotai.__file__, encoding="utf-8").read()
    # 진입점은 main() 하나 — 그 안에서 작업 폴더를 먼저 옮기고 run()을 돌린다(기동 실패 기록을 감싸느라 함수로 뺐다, 점검 2026-11-17 S-13)
    assert src.rstrip().endswith('if __name__ == "__main__":\n    main()')
    main = src[src.index("def main()"):]
    assert main.index("use_server_folder()") < main.index("run()")
