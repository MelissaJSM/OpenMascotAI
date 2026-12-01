# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/app.py (관리 FastAPI 앱) + Core/manager/startup_checks.py 커버.
# 실제 서버 프로세스·MySQL·GPU 없이 도는 것이 전제 — 각 외부 의존은 make_client가
# 일괄 monkeypatch 한다. (force_free_port는 반드시 막는다 — 안 막으면 개발 PC에서
# 해당 포트를 쓰는 무관한 프로세스를 죽인다.)
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os
import sqlite3
import time
import wave

import pytest
from fastapi.testclient import TestClient

import Core.hardware.gpu_info as gpu_info
import Core.runtime.server_config as server_config
from Core.__version__ import __version__
from Core.manager.app import create_app
from Core.db.sql_schema import ensure_schema

_MANAGER_LOGGER_NAMES = ("system", "llm")
# 관리 서버는 Host가 루프백 이름인 요청만 받는다(보안 부록 S8) — TestClient 기본 Host(testserver) 대신 패널 주소로 보낸다.
PANEL_BASE_URL = "http://127.0.0.1:3990"


@pytest.fixture(autouse=True)
def restore_server_config_globals():
    """PUT /api/config·이관 훅은 server_config 전역을 실제로 바꾼다(_apply).
    테스트 간 오염을 막기 위해 스냅샷을 떠 뒀다가 원복한다."""
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


@pytest.fixture(autouse=True)
def reset_manager_loggers():
    """create_app()이 부착하는 전역 system/llm 로거 핸들러를 테스트마다 원복한다.
    (죽은 EventBus에 묶인 핸들러가 남으면 다른 테스트의 caplog를 삼킨다)"""
    snapshot = {}
    for name in _MANAGER_LOGGER_NAMES:
        lg = logging.getLogger(name)
        snapshot[name] = (list(lg.handlers), lg.propagate, lg.level)
    yield
    for name in _MANAGER_LOGGER_NAMES:
        lg = logging.getLogger(name)
        handlers, propagate, level = snapshot[name]
        lg.handlers = handlers
        lg.propagate = propagate
        lg.setLevel(level)


class FakeDB:
    """DatabaseManager 대역 — 라우트가 부르는 메서드만 갖는다. last_backup은 되돌릴 수 없는 작업 직전 자동 백업 경로(대역은 늘 없음)."""
    saved = 0
    cleared = 0
    last_backup = None

    def connect(self):
        return True

    def delete_all_logs(self):
        FakeDB.cleared += 1
        return True

    def save_command(self):
        FakeDB.saved += 1
        return True

    def close(self):
        pass


def make_client(tmp_path, monkeypatch):
    monkeypatch.setattr(server_config, "reload", lambda path=None: None)
    # create_app이 전역을 덮어쓰므로 원복 대상으로 등록해 둔다
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", server_config.DOWNLOAD_DIR)
    # 실 Lib/LlamaCpp에 설치된 빌드가 있으면 /api/state의 llama_installed_builds가
    # 개발 PC 상태에 오염된다 — tmp로 돌려 항상 "미설치"에서 시작하게 한다.
    monkeypatch.setattr(server_config, "LIB_DIR", str(tmp_path / "Lib"))
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: True)
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: "")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeDB)
    app = create_app(config_path=str(tmp_path / "config.json"),
                     save_dir=str(tmp_path / "Models"),
                     run_startup_checks=False)
    return TestClient(app, base_url=PANEL_BASE_URL)


def _pump(client, predicate, tries=50):
    """fire-and-forget 태스크가 돌 틈을 주며 조건 성립을 기다린다.
    요청 1건마다 이벤트 루프가 한 번씩 돌아가므로 폴링 겸 펌프로 쓴다."""
    for _ in range(tries):
        if predicate():
            return True
        client.get("/api/state")
        time.sleep(0.02)
    return predicate()


def _scan_ws(ws, predicate, limit=80):
    """조건에 맞는 이벤트가 나올 때까지 WS를 읽는다 (없으면 None).
    GPU 이벤트가 주기적으로 흐르므로 무한 블로킹은 나지 않는다."""
    for _ in range(limit):
        ev = ws.receive_json()
        if predicate(ev):
            return ev
    return None


def _fast_gpu_poll(monkeypatch):
    """WS 이벤트 스캔 테스트가 GPU 주기(기본 1초)에 묶이지 않게 한다."""
    import Core.manager.app as app_mod
    monkeypatch.setattr(app_mod, "GPU_POLL_INTERVAL", 0.05)


# ── 상태/서버 제어 ────────────────────────────────────────────────────────────
def test_state_endpoint(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        r = c.get("/api/state")
        assert r.status_code == 200
        body = r.json()
        assert body["status"]["overall"] == "stopped"
        assert "Qwen38_27b_q8" in body["downloads"]
        assert body["cpu_count"] >= 1
        assert body["platform"]
        assert body["version"]            # Core/__version__
        assert body["version"] == __version__
        assert "llama_installed_build" in body
        assert body["gpu"]["list"] == []
        assert body["cuda_supported"] == (body["platform"] == "Windows")
        assert body["cuda_availability"] == {"version": None, "reason": "NVIDIA GPU 없음",
                                             "reason_i18n": {"tpl": "NVIDIA GPU 없음", "args": []}}
        # cuda_item은 기동 시 확정한 필수 항목 그대로 — 라이브러리 탭 CUDA 행이 이걸 본다
        assert body["cuda_item"] == {"enabled": False, "reason": "NVIDIA GPU 없음",
                                     "reason_i18n": {"tpl": "NVIDIA GPU 없음", "args": []}, "version": ""}
        assert body["llama_installed_builds"] == {"vulkan": None, "cuda": None, "cuda_version": ""}
        assert body["status"]["llm_backend"] == {"active": None, "label": "", "reason": "", "reason_i18n": None}


def test_state_reports_db_error_field(tmp_path, monkeypatch):
    """DB 열기·설정 읽기 실패를 상태에 싣는다(조사 A2 #16) — 문제 없으면 null, 있으면 쉬운 말(db_error, 웹 W2 카드)과
    원문(db_error_tech·db_error_tech_i18n — 웹 '▸ 자세히')."""
    from Core.manager import db_service
    from Core.runtime.ui_text import ui_str
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "db_problem", lambda: None)
        body = c.get("/api/state").json()
        assert body["db_error"] is None and body["db_error_i18n"] is None and body["db_error_tech"] is None
        assert body["db_error_tech_i18n"] is None
        monkeypatch.setattr(db_service, "db_problem",
                            lambda: db_service.DbProblem(ui_str("데이터 파일을 열지 못했습니다"),
                                                         "DatabaseError: file is not a database"))
        body = c.get("/api/state").json()
        assert body["db_error"] == "데이터 파일을 열지 못했습니다" and body["db_error_i18n"] is None
        assert body["db_error_tech"] == "DatabaseError: file is not a database"
        assert body["db_error_tech_i18n"] is None                 # 평문 원문 — 다른 tech 칸처럼 _i18n 짝은 늘 싣는다


def test_state_rows_carry_install_fields(tmp_path, monkeypatch):
    """라이브러리 행마다 available·installed·size_bytes를 싣는다(R3·웹 W2 U5) — 리포 ID가 빈 항목은 available=false."""
    with make_client(tmp_path, monkeypatch) as c:
        rows = c.get("/api/state").json()["downloads"]
        assert rows["Qwen38_27b_q8"]["available"] is True and rows["Qwen38_27b_q8"]["installed"] is False
        assert rows["GptSoVits"]["available"] is True and rows["GptSoVits"]["size_bytes"] == 722334988
        assert rows["Lora_hiyori_Qwen38_27b_q8"]["available"] is True


def _startup_app(tmp_path, monkeypatch):
    """run_startup_checks=True 앱 — 실제 기동(openmascotai.py)과 같은 경로. 점검 본체(네트워크)는 무해화한다."""
    from Core.manager import startup_checks
    monkeypatch.setattr(startup_checks, "log_essential_check", lambda gpus=None: None)
    monkeypatch.setattr(startup_checks, "log_llamacpp_update_check", lambda: None)
    monkeypatch.setattr(startup_checks, "log_server_update_check", lambda service: None)
    monkeypatch.setattr(server_config, "reload", lambda path=None: None)
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", server_config.DOWNLOAD_DIR)
    monkeypatch.setattr(server_config, "LIB_DIR", str(tmp_path / "Lib"))
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: True)
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: "")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeDB)
    return create_app(config_path=str(tmp_path / "config.json"), save_dir=str(tmp_path / "Models"),
                      run_startup_checks=True)


def _join_maintenance():
    """DB 유지 스레드가 테스트 안에서 끝나게 기다린다 — 패치가 풀린 뒤 실제 data/에 닿지 않게."""
    import threading
    for t in threading.enumerate():
        if t.name == "manager-db-maintenance":
            t.join(timeout=5)


def test_lifespan_runs_daily_backup_and_temp_cleanup_in_background(tmp_path, monkeypatch):
    """관리 패널 기동 때(실제 기동 경로) 하루 1회 DB 자동 백업과 지난 실행의 DB 임시 파일 정리를 스레드에서 돌린다(D19/F4·A2 #16)."""
    import Core.manager.app as app_mod
    calls = []
    monkeypatch.setattr(app_mod.auto_backup, "daily_snapshot", lambda: calls.append("backup"))
    monkeypatch.setattr(app_mod.db_backup, "cleanup_stale_temp_files", lambda: calls.append("tmp") or [])
    with TestClient(_startup_app(tmp_path, monkeypatch), base_url=PANEL_BASE_URL):
        pass
    _join_maintenance()
    assert sorted(calls) == ["backup", "tmp"]


def test_maintenance_stays_off_when_startup_checks_are_off(tmp_path, monkeypatch):
    """기동 점검을 끈 앱(테스트용 make_client)은 DB 유지 스레드도 띄우지 않는다 — 패치가 풀린 뒤 실제 ui_prefs.json·
    data/backups에 닿는 일이 없게(실제 기동은 run_startup_checks=True라 그대로 돈다)."""
    import Core.manager.app as app_mod
    calls = []
    monkeypatch.setattr(app_mod.auto_backup, "daily_snapshot", lambda: calls.append("backup"))
    monkeypatch.setattr(app_mod.db_backup, "cleanup_stale_temp_files", lambda: calls.append("tmp") or [])
    with make_client(tmp_path, monkeypatch) as c:
        _pump(c, lambda: False, tries=5)
    _join_maintenance()
    assert calls == []


def test_create_app_applies_saved_diag_log_choice(tmp_path, monkeypatch):
    """진단 로그 파일 켜기는 ui_prefs.json에 남아 다음 기동에도 적용된다(기본 꺼짐)."""
    from Core.manager import diag_log
    from Core.runtime import ui_prefs
    try:
        with make_client(tmp_path, monkeypatch):
            assert diag_log.current_handler() is None
        ui_prefs.set_diag_log_enabled(True)
        with make_client(tmp_path, monkeypatch):
            assert diag_log.current_handler() is not None
    finally:
        diag_log.apply(False)


def test_state_reports_cuda_availability_from_gpu_list(tmp_path, monkeypatch):
    """CUDA 가용성은 GPU 목록의 NVIDIA 드라이버 버전에서 산출된다 (스펙 2026-09-07 §5-2).
    version은 받을 줄("13")이다 — 소수 버전(13.4 등)은 다운로드 때 릴리스 자산이 정한다(계획 S5)."""
    gpus = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_total": 1, "gpu_used": 0,
             "gpu_vendor_id": 0x10DE, "gpu_driver_raw": 581 << 22, "gpu_uuid": "u"}]
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: gpus)
        body = c.get("/api/state").json()
    assert body["cuda_availability"] == {"version": "13", "reason": "", "reason_i18n": None}
    assert body["gpu"]["list"][0]["gpu_name"] == "RTX"


def test_state_carries_lora_items_for_library_tab(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/state").json()
    items = body["lora_items"]
    assert len(items) == 8 and items[0]["key"] == "Lora_hiyori_Qwen38_27b_q1"
    assert items[0]["title"] == "히요리 LoRA — Qwen3.8 27B 1비트"
    assert all(k in body["downloads"] for k in (i["key"] for i in items))   # 잡 스냅샷과 1:1


def test_server_control_endpoints(tmp_path, monkeypatch):
    calls = []
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def rec(name, *a, **kw):
            calls.append(name)

        sup.start = lambda: rec("start")
        sup.stop = lambda *a, **kw: rec("stop")
        sup.restart = lambda *a, **kw: rec("restart")

        assert c.post("/api/server/start").json() == {"ok": True}
        assert c.post("/api/server/stop").json() == {"ok": True}
        assert c.post("/api/server/restart").json() == {"ok": True}
        assert "stop" in calls                       # stop은 await 경로
        assert _pump(c, lambda: {"start", "restart"} <= set(calls))


# ── 설정 ─────────────────────────────────────────────────────────────────────
# GET/PUT /api/config의 단일 출처는 server_config 전역(=DB와 동기)이다.
# config.json 파일 접근은 0 — 파일 미생성을 함께 검증한다.
def test_config_roundtrip(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        first = c.get("/api/config").json()["config"]
        assert "CPU_THREADS" in first          # 항상 전체 스냅샷을 돌려준다
        r = c.put("/api/config", json={"LOCATION": "C:/m", "CONTEXT": 8192})
        assert r.status_code == 200 and r.json()["restarted"] is False  # 서버 정지 상태
        cfg = c.get("/api/config").json()["config"]
        assert cfg["LOCATION"] == "C:/m" and cfg["CONTEXT"] == 8192
        assert not (tmp_path / "config.json").exists()   # 파일 저장 소멸


def test_config_put_saves_db_command(tmp_path, monkeypatch):
    before = FakeDB.saved
    with make_client(tmp_path, monkeypatch) as c:
        c.put("/api/config", json={"LOCATION": "C:/m"})
    assert FakeDB.saved == before + 1


def test_config_put_merges_partial_payload(tmp_path, monkeypatch):
    """부분 payload가 와도 기존 키가 소실되지 않는다 (현 스냅샷 위 얕은 머지)."""
    with make_client(tmp_path, monkeypatch) as c:
        c.put("/api/config", json={"TTS_LANGUAGE": "en", "LOCATION": "C:/a"})
        r = c.put("/api/config", json={"LOCATION": "C:/b"})
        assert r.json()["db_saved"] is True
        cfg = c.get("/api/config").json()["config"]
        assert cfg["TTS_LANGUAGE"] == "en" and cfg["LOCATION"] == "C:/b"


def test_config_put_reports_db_failure(tmp_path, monkeypatch):
    class Boom:
        def save_command(self): raise RuntimeError("no db")
        def close(self): pass

    """데이터 파일 저장 실패는 실패로 답한다(점검 2026-11-17 S-8) — 예전에는 200(ok, db_saved=false)이라 웹이 "설정을
    저장했습니다"라고 했다. 500과 쉬운 사유, 전역은 저장 전 값으로 되돌리고(화면·DB와 같은 값), 서버를 다시 시작하지 않는다."""
    with make_client(tmp_path, monkeypatch) as c:
        c.put("/api/config", json={"LOCATION": "C:/old"})
        restarts = []

        async def fake_restart():
            restarts.append(1)
        monkeypatch.setattr(c.app.state.supervisor, "restart", fake_restart)
        monkeypatch.setattr(type(c.app.state.supervisor.procs["main"]), "alive", property(lambda self: True))
        monkeypatch.setattr("Core.db.sql.DatabaseManager", Boom)

        r = c.put("/api/config", json={"LOCATION": "C:/m"})

        assert r.status_code == 500
        body = r.json()
        assert body["detail"].startswith("데이터 파일에 쓰지 못했습니다") and body["detail_i18n"][0]["tpl"] == body["detail"]
        assert "ok" not in body
        assert c.get("/api/config").json()["config"]["LOCATION"] == "C:/old"     # 전역은 저장 전 값
        assert restarts == []                                                    # 옛 설정으로 다시 뜨게 하지 않는다


def test_config_put_restarts_when_server_running(tmp_path, monkeypatch):
    from Core.manager.supervisor import ManagedProcess

    calls = []
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def rec(*a, **kw):
            calls.append("restart")

        sup.restart = rec
        sup.stop = lambda *a, **kw: rec_stop()

        async def rec_stop():
            calls.append("stop")

        # 실행 중으로 위장 — 실제 프로세스는 없으므로 stop도 함께 대역으로 바꾼다
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        assert c.put("/api/config", json={"LOCATION": "C:/m"}).json()["restarted"] is True
        assert _pump(c, lambda: "restart" in calls)


def _wav(path, seconds, rate=16000):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes(bytes(2 * int(rate * seconds)))
    return str(path)


def test_config_put_rejects_bad_ref_audio_without_saving(tmp_path, monkeypatch):
    before = FakeDB.saved
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {
            "happy": {"path": str(tmp_path / "none.wav"), "text": "x", "lang": "ko"}}})
        assert r.status_code == 400
        assert "'기쁨' 목소리 파일: 파일을 찾지 못했습니다(none.wav)" in r.json()["detail"]
        # 조각별 템플릿(웹 api.js detailI18n → tErr·ref_audio.js 행 표시 — 감정 키는 args[2], 계획 7)
        assert r.json()["detail_i18n"][0]["tpl"] == "'{0}' 목소리 파일: {1}"
        assert r.json()["detail_i18n"][0]["args"][2] == "happy"
        assert c.get("/api/config").json()["config"]["TTS_REF_AUDIO_OVERRIDES"] == {}
    assert FakeDB.saved == before          # 거부 시 DB 저장 0


def test_config_put_saves_ref_audio_and_returns_warnings(tmp_path, monkeypatch):
    short = _wav(tmp_path / "short.wav", 2.0)
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {
            "sad": {"path": short, "text": "", "lang": "ko"}}})
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is True and body["db_saved"] is True
        assert len(body["warnings"]) == 2 and all(w.startswith("'슬픔' 목소리 파일: ") for w in body["warnings"])
        # warnings는 문자열 목록 그대로, warnings_i18n은 같은 순서의 {tpl, args}(감정 키는 args[2])
        assert [m["tpl"] for m in body["warnings_i18n"]] == ["'{0}' 목소리 파일: {1}"] * 2
        assert all(m["args"][2] == "sad" for m in body["warnings_i18n"])
        cfg = c.get("/api/config").json()["config"]
        assert cfg["TTS_REF_AUDIO_OVERRIDES"] == {"sad": {"path": short, "text": "", "lang": "ko"}}


def test_config_put_without_ref_audio_key_has_empty_warnings(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.put("/api/config", json={"LOCATION": "C:/m"}).json()
        assert body["warnings"] == [] and body["warnings_i18n"] == []


def test_config_put_empty_ref_audio_clears_overrides(tmp_path, monkeypatch):
    ok = _wav(tmp_path / "ok.wav", 5.0)
    with make_client(tmp_path, monkeypatch) as c:
        c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {"angry": {"path": ok, "text": "t", "lang": "ko"}}})
        c.put("/api/config", json={"TTS_REF_AUDIO_OVERRIDES": {}})
        assert c.get("/api/config").json()["config"]["TTS_REF_AUDIO_OVERRIDES"] == {}


def test_tts_ref_audio_defaults_endpoint(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/tts/ref-audio/defaults").json()
    keys = [e["key"] for e in body["emotions"]]
    assert keys == ["neutral", "happy", "sad", "angry", "surprise"]
    first = body["emotions"][0]
    assert first["label"] == "보통" and os.path.isabs(first["path"]) and first["path"].endswith("neutral.wav")
    assert first["text"] and first["lang"] == "ja"
    assert body["langs"] == ["ko", "ja", "en", "zh"]


def test_config_gpu_valid_flag(tmp_path, monkeypatch):
    gpus = [{"gpu_id": 0, "gpu_name": "TestGPU", "gpu_total": 8192}]
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: gpus)
        c.put("/api/config", json={"GPU_DEVICES": [{"index": 0, "name": "TestGPU",
                                                    "total_mb": 8192}]})
        assert c.get("/api/config").json()["gpu_valid"] is True
        c.put("/api/config", json={"GPU_DEVICES": [{"index": 0, "name": "OtherGPU",
                                                    "total_mb": 8192}]})
        assert c.get("/api/config").json()["gpu_valid"] is False


# ── 설정: 실 전역 + 실 SQLite 엔드투엔드 (S1 리뷰 Critical 가드) ─────────────
def make_db_client(tmp_path, monkeypatch):
    """FakeDB·reload 대역 없이 실 server_config 전역 + 실 SQLite(tmp)로 도는
    클라이언트. DB_PATH를 tmp로 돌리므로 실제 사용자 DB는 건드리지 않는다."""
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", server_config.DOWNLOAD_DIR)
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: True)
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: "")
    app = create_app(config_path=str(tmp_path / "config.json"),
                     save_dir=str(tmp_path / "Models"),
                     run_startup_checks=False)
    return TestClient(app, base_url=PANEL_BASE_URL)


def _db_value(tmp_path, column):
    conn = sqlite3.connect(str(tmp_path / "lucia.db"))
    try:
        return conn.execute(
            f"SELECT {column} FROM serverSettings WHERE id = 1").fetchone()[0]
    finally:
        conn.close()


def test_config_put_roundtrips_through_real_db(tmp_path, monkeypatch):
    """(S1 리뷰 Critical 해소) PUT이 실 전역과 실 SQLite에 반영돼야 한다.

    구 흐름(save_config 파일 저장→reload(path))은 S1 이후 reload가 path를
    무시하면서 사용자 설정이 DB에 닿지 않았다 — 대역 없이 값 왕복을 실측한다."""
    with make_db_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"CPU_THREADS": 99})
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is True and body["db_saved"] is True
        assert server_config.LLM.CPU_THREADS == 99            # 전역 반영
        assert _db_value(tmp_path, "cpu_threads") == 99       # DB 반영
        assert c.get("/api/config").json()["config"]["CPU_THREADS"] == 99
        assert not (tmp_path / "config.json").exists()        # config.json 접근 0


def test_config_get_reflects_db_seeded_values(tmp_path, monkeypatch):
    """DB에 심은 값이 reload를 거쳐 GET으로 나온다 (DB→전역→GET 경로)."""
    db_path = tmp_path / "lucia.db"
    conn = sqlite3.connect(str(db_path))
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET cpu_threads = 42, "
                 "llm_location = 'C:/seed' WHERE id = 1")
    conn.commit()
    conn.close()
    with make_db_client(tmp_path, monkeypatch) as c:
        assert server_config.reload() is True
        cfg = c.get("/api/config").json()["config"]
        assert cfg["CPU_THREADS"] == 42 and cfg["LOCATION"] == "C:/seed"


# ── 설정: config.json 1회 이관 훅 ────────────────────────────────────────────
def test_migration_hook_absorbs_config_json(tmp_path, monkeypatch):
    """config.json이 있으면 create_app이 값을 전역+DB로 흡수하고 .migrated로 개명."""
    cfg = tmp_path / "config.json"
    cfg.write_text(json.dumps({"CPU_THREADS": 7, "LOCATION": "C:/legacy"}),
                   encoding="utf-8")
    with make_db_client(tmp_path, monkeypatch):
        assert not cfg.exists()
        assert (tmp_path / "config.json.migrated").exists()
        assert server_config.LLM.CPU_THREADS == 7
        assert server_config.LLM.LOCATION == "C:/legacy"
        assert _db_value(tmp_path, "cpu_threads") == 7
        assert _db_value(tmp_path, "llm_location") == "C:/legacy"


def test_migration_hook_runs_once(tmp_path, monkeypatch):
    """재기동(두 번째 create_app)에서는 무동작 — .migrated는 그대로."""
    cfg = tmp_path / "config.json"
    cfg.write_text(json.dumps({"CPU_THREADS": 7}), encoding="utf-8")
    with make_db_client(tmp_path, monkeypatch):
        pass
    migrated = tmp_path / "config.json.migrated"
    before = migrated.read_text(encoding="utf-8")
    with make_db_client(tmp_path, monkeypatch):
        pass
    assert not cfg.exists()
    assert migrated.read_text(encoding="utf-8") == before


def test_migration_hook_noop_without_file(tmp_path, monkeypatch):
    with make_db_client(tmp_path, monkeypatch):
        pass
    assert not (tmp_path / "config.json.migrated").exists()


def test_migration_hook_broken_json_boots_anyway(tmp_path, monkeypatch):
    """깨진 json은 경고만 — 앱은 정상 기동하고 파일은 수동 복구용으로 남긴다."""
    cfg = tmp_path / "config.json"
    cfg.write_text("{broken json", encoding="utf-8")
    with make_db_client(tmp_path, monkeypatch) as c:
        assert c.get("/api/state").status_code == 200
    assert cfg.exists()
    assert not (tmp_path / "config.json.migrated").exists()


# ── DB fetch (설정 단일화 S3로 소멸) ─────────────────────────────────────────
def test_settings_fetch_routes_are_removed(tmp_path, monkeypatch):
    """설정 단일화(S3): DB가 유일 출처가 되면서 '불러오기' 라우트는 소멸했다.
    설정 조회는 GET /api/config 하나다. 미등록 GET 경로는 루트 StaticFiles
    마운트로 떨어져 404가 된다."""
    with make_client(tmp_path, monkeypatch) as c:
        for path in ("/api/db/character", "/api/db/llm", "/api/db/tts-filter"):
            assert c.get(path).status_code == 404, f"{path} 라우트가 아직 살아 있다"


# ── DB 상태·로그 초기화 (SQL 탭) ─────────────────────────────────────────────
def test_db_status_endpoint(tmp_path, monkeypatch):
    """상태 확인은 접속 파라미터 없이 DB 파일 열기 성공 여부 + 경로를 준다."""
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/db/status").json()
        assert body["ok"] is True and body["error"] is None
        assert body["path"] == server_config.DB_PATH

        class Boom:
            def connect(self): raise RuntimeError("refused")
            def close(self): pass

        monkeypatch.setattr("Core.db.sql.DatabaseManager", Boom)
        body = c.get("/api/db/status").json()
        assert body["ok"] is False and "refused" in body["error"]


def test_db_clear_logs_endpoint(tmp_path, monkeypatch):
    """로그 초기화는 DatabaseManager.delete_all_logs(한 트랜잭션)로 배선된다."""
    FakeDB.cleared = 0
    with make_client(tmp_path, monkeypatch) as c:
        body = c.post("/api/db/clear-logs").json()
        assert body["ok"] is True
        assert body["backup"] is None          # 지우기 전 자동 백업 파일 이름(대역은 백업하지 않는다 — tests/db/test_auto_backup.py)
        assert FakeDB.cleared == 1


def test_rag_test_endpoint_success(tmp_path, monkeypatch):
    """RAG 테스트 라우트 — ddgs 검색 1회를 실제로 배선 (지연 import라 rag_search를 패치)."""
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(
            "Core.llm.rag_search.run_ddgs_search",
            lambda query, category, max_results: [
                {"title": "테스트 결과", "url": "https://x", "content": "본문"}])
        body = c.post("/api/rag/test").json()
        assert body["ok"] is True
        assert body["count"] == 1
        assert body["first_title"] == "테스트 결과"
        assert isinstance(body["elapsed_ms"], int)


def test_rag_test_endpoint_failure_is_reported(tmp_path, monkeypatch):
    """검색 실패(예외·0건)도 500이 아니라 ok=False 리포트로."""
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(
            "Core.llm.rag_search.run_ddgs_search",
            lambda *a, **kw: (_ for _ in ()).throw(RuntimeError("network down")))
        body = c.post("/api/rag/test").json()
        assert body["ok"] is False and "network down" in body["error"]

        # 검색 엔진에 닿지 못함(rag_search.SearchUnavailable — 점검 2026-11-17 S-6)은 "결과 0건"이 아니라 그 안내로 보인다
        from Core.llm.rag_search import SearchUnavailable
        from Core.runtime.ui_text import ui_text
        offline = SearchUnavailable(ui_text("검색 엔진에 연결하지 못했습니다 — 인터넷 연결이나 방화벽을 확인하세요"))
        monkeypatch.setattr("Core.llm.rag_search.run_ddgs_search", lambda *a, **kw: (_ for _ in ()).throw(offline))
        body = c.post("/api/rag/test").json()
        assert body["ok"] is False and body["error"].startswith("검색 엔진에 연결하지 못했습니다")
        assert body["error_i18n"]["tpl"] == body["error"]          # 화면에서 번역되는 안내

        monkeypatch.setattr("Core.llm.rag_search.run_ddgs_search", lambda *a, **kw: [])
        body = c.post("/api/rag/test").json()
        assert body["ok"] is False and body["count"] == 0


def test_db_reset_settings_restarts_when_running(tmp_path, monkeypatch):
    """설정 초기화 성공 + 메인 서버 실행 중 → 재시작 트리거 (put_config와 동일 패턴).
    실패 시에는 실행 중이어도 재시작하지 않는다 (ok 가드)."""
    from Core.manager.supervisor import ManagedProcess

    calls = []
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def rec(*a, **kw):
            calls.append("restart")

        sup.restart = rec
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))

        monkeypatch.setattr(
            "Core.manager.db_service.reset_settings",
            lambda: {"ok": True, "error": None})
        assert c.post("/api/db/reset-settings").json()["restarted"] is True
        assert _pump(c, lambda: "restart" in calls)

        calls.clear()
        monkeypatch.setattr(
            "Core.manager.db_service.reset_settings",
            lambda: {"ok": False, "error": "실패"})
        assert c.post("/api/db/reset-settings").json()["restarted"] is False
        assert calls == []   # 실패 시 재시작 미발화


def test_db_reset_settings_endpoint(tmp_path, monkeypatch):
    """설정 초기화 라우트 — db_service.reset_settings 배선 + 응답 계약(ok/restarted, 되돌리기 전 자동 백업 이름 backup은 그대로 싣는다)."""
    calls = []
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(
            "Core.manager.db_service.reset_settings",
            lambda: calls.append(1) or {"ok": True, "error": None, "backup": "lucia-auto-20261016-101500-reset-settings.db"})
        body = c.post("/api/db/reset-settings").json()
        assert body["ok"] is True
        assert body["restarted"] is False   # 메인 서버 미기동 상태
        assert body["backup"] == "lucia-auto-20261016-101500-reset-settings.db"
        assert calls == [1]


def test_db_reset_settings_failure_is_reported(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(
            "Core.manager.db_service.reset_settings",
            lambda: {"ok": False, "error": "실패"})
        body = c.post("/api/db/reset-settings").json()
        assert body["ok"] is False and body["error"]
        assert body["restarted"] is False


def test_db_clear_logs_failure_is_reported(tmp_path, monkeypatch):
    """삭제 실패도 500이 아니라 ok=False 리포트로 내려간다."""

    class Boom:
        def delete_all_logs(self): raise RuntimeError("locked")

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr("Core.db.sql.DatabaseManager", Boom)
        r = c.post("/api/db/clear-logs")
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is False and body["error"] == "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요"
        assert body["tech"] == "RuntimeError: locked"


# ── DB 브라우저 라우트 (SQL 탭) ──────────────────────────────────────────────
def test_db_browse_tables_route(tmp_path, monkeypatch):
    """테이블 목록 라우트 — db_service.browse_tables 배선."""
    from Core.manager import db_service

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "browse_tables",
                            lambda: {"ok": True, "error": None,
                                     "tables": [{"name": "logs", "rows": 3}]})
        body = c.get("/api/db/browse/tables").json()
        assert body["ok"] is True
        assert body["tables"] == [{"name": "logs", "rows": 3}]


def test_db_browse_rows_route_forwards_query_params(tmp_path, monkeypatch):
    """행 조회 라우트 — table/limit/offset 쿼리 파라미터 전달 + 기본값 50/0."""
    from Core.manager import db_service

    calls = []

    def fake(table, limit, offset):
        calls.append((table, limit, offset))
        return {"ok": True, "columns": [], "rows": [], "total": 0, "error": None}

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "browse_rows", fake)
        body = c.get("/api/db/browse/rows?table=logs&limit=10&offset=20").json()
        assert body["ok"] is True
        assert calls == [("logs", 10, 20)]
        c.get("/api/db/browse/rows?table=logs")
        assert calls[-1] == ("logs", 50, 0)


def test_db_browse_update_route_forwards_body(tmp_path, monkeypatch):
    """셀 편집 라우트 — 본문 4필드 전달 + hint 통과 (한글 값 왕복 포함)."""
    from Core.manager import db_service

    calls = []

    def fake(table, pk, column, value):
        calls.append((table, pk, column, value))
        return {"ok": True, "error": None, "hint": "메인 서버는 재시작 시 반영됩니다"}

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "browse_update", fake)
        body = c.post("/api/db/browse/update",
                      json={"table": "serverSettings", "pk": 1,
                            "column": "character_name", "value": '루시아 "베타"'}).json()
        assert body["ok"] is True and "재시작" in body["hint"]
        assert calls == [("serverSettings", 1, "character_name", '루시아 "베타"')]


def test_db_browse_delete_row_route_reports_failure_as_json(tmp_path, monkeypatch):
    """행 삭제 라우트 — 거부도 500이 아니라 {ok:false, error} 200 (기존 관례)."""
    from Core.manager import db_service

    calls = []

    def fake(table, pk):
        calls.append((table, pk))
        return {"ok": False, "error": "행 삭제는 logs 테이블만 지원합니다"}

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "browse_delete_row", fake)
        r = c.post("/api/db/browse/delete-row",
                   json={"table": "serverSettings", "pk": 1})
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is False and "logs" in body["error"]
        assert calls == [("serverSettings", 1)]


# ── DB 백업(내보내기)·복원(가져오기) 라우트 ──────────────────────────────────
def test_db_export_route_downloads_file(tmp_path, monkeypatch):
    """ok면 FileResponse — 파일명 지정 + 전송 후 임시 파일 삭제(BackgroundTask).
    TestClient는 응답을 다 읽은 시점에 background를 실행하므로 바로 검증 가능."""
    from Core.manager import db_service

    snap = tmp_path / "snap.tmp"
    snap.write_bytes(b"SQLite format 3\x00fake")

    def fake_export():
        return {"ok": True, "path": str(snap),
                "filename": "lucia-backup-20260807-120000.db", "error": None}

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "export_snapshot", fake_export)
        r = c.get("/api/db/export")
        assert r.status_code == 200
        assert "lucia-backup-20260807-120000.db" in r.headers["content-disposition"]
        assert r.headers["content-type"].startswith("application/octet-stream")
        assert r.content == b"SQLite format 3\x00fake"
        assert not snap.exists()                 # 전송 후 임시 파일 정리


def test_db_export_route_error_is_json(tmp_path, monkeypatch):
    """스냅샷 실패는 500이 아니라 {ok:false, error} JSON — 기존 /api/db/* 관례."""
    from Core.manager import db_service

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "export_snapshot",
                            lambda: {"ok": False, "path": None, "filename": None,
                                     "error": "DB 파일이 아직 없습니다"})
        r = c.get("/api/db/export")
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is False and "아직 없습니다" in body["error"]
        assert body["tech"] == "" and body["tech_i18n"] is None      # 원문이 없는 실패(대역)도 tech 칸은 싣는다


def test_db_import_route_rejects_when_running(tmp_path, monkeypatch):
    """자식 프로세스가 하나라도 떠 있으면 서비스까지 내려가지 않고 즉시 거부 — 확인은 수명 잠금 안(supervisor.run_while_idle)."""
    from Core.manager import db_service

    class _Alive:                          # 떠 있는 메인 서버 프로세스 대역(returncode 없음 = 실행 중)
        returncode = None

    called = []
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "import_db",
                            lambda data: called.append(data) or {"ok": True})
        main = c.app.state.supervisor.procs["main"]
        main.proc = _Alive()
        try:
            body = c.post("/api/db/import",
                          files={"file": ("b.db", b"x", "application/octet-stream")}).json()
        finally:
            main.proc = None               # 앱 종료 정리가 대역을 끄려 하지 않게
        assert body["ok"] is False and "서버를 멈춘 뒤" in body["error"]
        assert body["code"] == "server_running"     # 웹 데이터 탭이 [서버 잠시 멈추기]를 붙인다(탭별 기본 화면 5d)
        assert called == []


def test_db_import_route_allows_restore_after_an_error_shutdown(tmp_path, monkeypatch):
    """오류로 멈춘 뒤(overall "오류 발생", 자식은 모두 내려감)에도 되돌릴 수 있다 — 손상된 데이터 파일로 기동이 실패했을 때가
    되돌리기가 가장 필요한 때다(예전엔 overall == "stopped"만 받아 막혔다)."""
    from Core.manager import db_service

    received = []
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "import_db",
                            lambda data: received.append(data) or {"ok": True, "error": None, "backup": None})
        c.app.state.supervisor._overall = "오류 발생"
        body = c.post("/api/db/import",
                      files={"file": ("b.db", b"SQLite format 3\x00data", "application/octet-stream")}).json()
        assert body["ok"] is True
        assert received == [b"SQLite format 3\x00data"]


def test_db_import_route_replaces_db(tmp_path, monkeypatch):
    """stopped 상태 업로드 → 파일 바이트가 그대로 import_db에 전달되고 결과 통과."""
    from Core.manager import db_service

    received = []

    def fake_import(data):
        received.append(data)
        return {"ok": True, "error": None, "warning": None,
                "backup": "lucia-pre-restore-20260807-120000.db"}

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "import_db", fake_import)
        body = c.post("/api/db/import",
                      files={"file": ("b.db", b"SQLite format 3\x00data",
                                      "application/octet-stream")}).json()
        assert body["ok"] is True
        assert body["backup"] == "lucia-pre-restore-20260807-120000.db"
        assert received == [b"SQLite format 3\x00data"]


def test_db_import_route_passes_warning_through(tmp_path, monkeypatch):
    """교체 후 실패(ok:true + warning)는 가공 없이 그대로 프런트로 내려간다."""
    from Core.manager import db_service

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(db_service, "import_db",
                            lambda data: {"ok": True, "error": None,
                                          "warning": "WAL 잔재 정리 실패(무시 가능): lucia.db-wal",
                                          "backup": None})
        body = c.post("/api/db/import",
                      files={"file": ("b.db", b"x", "application/octet-stream")}).json()
        assert body["ok"] is True and "WAL 잔재" in body["warning"]


def test_mysql_era_sql_routes_are_removed(tmp_path, monkeypatch):
    """접속 테스트·테이블 등록 라우트는 SQLite 전환으로 소멸했다 (웹 UI 전용 API).
    미등록 경로는 루트 StaticFiles 마운트로 떨어진다 — GET만 받으므로 POST는 405."""
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/sql/test", json={}).status_code in (404, 405)
        assert c.post("/api/sql/register", json={}).status_code in (404, 405)


# ── 다운로드 ─────────────────────────────────────────────────────────────────
def test_download_unknown_key_404(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/downloads/NoSuchKey/start").status_code == 404
        assert c.post("/api/downloads/NoSuchKey/cancel").status_code == 404


def test_download_cancel_known_key(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/downloads/Qwen38_27b_q8/cancel").json() == {"ok": True}


def test_download_start_runs_job(tmp_path, monkeypatch):
    ran = []
    with make_client(tmp_path, monkeypatch) as c:
        job = c.app.state.downloads.get("Qwen38_27b_q8")
        job.run = lambda: ran.append("run")
        assert c.post("/api/downloads/Qwen38_27b_q8/start").json() == {"ok": True}
        assert _pump(c, lambda: ran == ["run"])


def test_downloads_run_on_their_own_thread_pool(tmp_path, monkeypatch):
    """다운로드 잡은 공용 스레드 풀(asyncio.to_thread)이 아니라 전용 풀에서 돈다 — 줄마다 따로 여러 개를 받아도
    /api/state 같은 패널의 다른 스레드 작업이 줄을 서지 않게(점검 2026-11-17 S-22). 단건·일괄 모두."""
    import threading
    names = []
    with make_client(tmp_path, monkeypatch) as c:
        dm = c.app.state.downloads
        for key in dm.jobs:
            dm.get(key).run = lambda: names.append(threading.current_thread().name)
        assert c.post("/api/downloads/Qwen38_27b_q8/start").json() == {"ok": True}
        assert _pump(c, lambda: len(names) == 1)
        assert c.post("/api/downloads/essentials").json() == {"ok": True}
        assert _pump(c, lambda: len(names) == 1 + len(dm.essential_keys()))
    assert names and all(name.startswith("download") for name in names)


def test_many_separate_downloads_do_not_starve_the_shared_pool(tmp_path, monkeypatch):
    """모든 줄을 따로 눌러 전부 받는 중이어도(잡마다 스레드를 쥔 채) /api/state가 바로 답한다(점검 2026-11-17 S-22)."""
    import threading
    release = threading.Event()
    started = []
    try:
        with make_client(tmp_path, monkeypatch) as c:
            dm = c.app.state.downloads
            for key in dm.jobs:
                dm.get(key).run = (lambda k: lambda: (started.append(k), release.wait(10)))(key)
            for key in dm.jobs:
                assert c.post(f"/api/downloads/{key}/start").json() == {"ok": True}
            assert _pump(c, lambda: len(started) == len(dm.jobs))      # 기다리는 잡 없이 모두 돌고 있다
            assert c.get("/api/state").status_code == 200              # 공용 풀은 비어 있다
            release.set()
    finally:
        release.set()


def test_download_essentials_runs_all_enabled(tmp_path, monkeypatch):
    ran = []
    with make_client(tmp_path, monkeypatch) as c:
        dm = c.app.state.downloads
        keys = dm.essential_keys()
        for key in keys:
            dm.get(key).run = (lambda k: lambda: ran.append(k))(key)
        assert c.post("/api/downloads/essentials").json() == {"ok": True}
        assert _pump(c, lambda: ran == keys)


def _capture_system_log():
    """system 로거(웹 로그창)로 가는 메시지를 모은다 — reset_manager_loggers가 테스트 뒤 핸들러를 원복한다."""
    seen = []

    class _H(logging.Handler):
        def emit(self, record):
            seen.append(record.getMessage())

    logging.getLogger("system").addHandler(_H())
    return seen


def _capture_system_records():
    """_capture_system_log와 같되 LogRecord 그대로(수준까지 보는 테스트용)."""
    seen = []

    class _H(logging.Handler):
        def emit(self, record):
            seen.append(record)

    logging.getLogger("system").addHandler(_H())
    return seen


def test_download_essentials_logs_failure_summary(tmp_path, monkeypatch):
    """일괄 다운로드가 끝나면 실패한 항목과 사유를 한 줄로 요약한다(보고서 D17 ⑤). 오류 없이 끝나지 않은 항목(취소·
    "최신 버전 확인 실패")도 완료로 세지 않는다 — done까지 본다."""
    with make_client(tmp_path, monkeypatch) as c:
        dm = c.app.state.downloads
        keys = dm.essential_keys()

        def fake_run(job, code):
            def run():
                if code == "cancelled":                  # 취소·확인 실패 — 오류도 완료도 아니다
                    job.last.update(error=None, error_code=None, done=False)
                else:
                    job.last.update(error="OSError" if code else None, error_code=code, done=not code)
            return run

        for i, key in enumerate(keys):
            dm.get(key).run = fake_run(dm.get(key), {0: "disk_full", 1: "cancelled", 2: "network"}.get(i))
        seen = _capture_system_log()
        assert c.post("/api/downloads/essentials").json() == {"ok": True}
        assert _pump(c, lambda: any("일괄 다운로드 끝" in m for m in seen))
        summary = next(m for m in seen if "일괄 다운로드 끝" in m)
        assert f"실패 3/{len(keys)}" in summary
        assert f"{keys[0]}(저장 공간 부족)" in summary and f"{keys[2]}(연결 실패)" in summary
        assert f"{keys[1]}(끝나지 않음" in summary


def test_download_essentials_logs_all_done(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        dm = c.app.state.downloads
        for key in dm.essential_keys():
            dm.get(key).run = (lambda job: lambda: job.last.update(done=True, error=None))(dm.get(key))
        seen = _capture_system_log()
        c.post("/api/downloads/essentials")
        assert _pump(c, lambda: any("일괄 다운로드 끝" in m for m in seen))
        assert any("모두 완료" in m for m in seen if "일괄 다운로드 끝" in m)


# ── 파일 선택기 / 자동 선택 ───────────────────────────────────────────────────
def test_browse_endpoint(tmp_path, monkeypatch):
    (tmp_path / "m.gguf").write_bytes(b"x")
    with make_client(tmp_path, monkeypatch) as c:
        r = c.get("/api/browse", params={"dir": str(tmp_path), "exts": ".gguf"})
        assert r.status_code == 200
        assert [f["name"] for f in r.json()["files"]] == ["m.gguf"]
        assert r.json()["roots"]
        r2 = c.get("/api/browse")            # dir 없음 → 루트 목록
        assert r2.status_code == 200 and r2.json()["roots"]
        r3 = c.get("/api/browse", params={"dir": r"Z:\no\such\dir"})
        assert r3.status_code == 404


def test_browse_oserror_becomes_404(tmp_path, monkeypatch):
    """끊긴 네트워크 드라이브 등 OSError도 500이 아니라 404로 내려간다 — 본문은 쉬운 사유와 할 일(detail·detail_i18n — 파일 고르기 창이
    그대로 보인다)이고 원문(OS 오류 글)은 tech에만 있다(예전 "not a directory"가 창에 그대로 보였다)."""
    from Core.manager import browse

    with make_client(tmp_path, monkeypatch) as c:
        def boom(path, exts):
            raise OSError(64, "네트워크 이름을 더 이상 사용할 수 없습니다")
        monkeypatch.setattr(browse, "list_dir", boom)
        r = c.get("/api/browse", params={"dir": r"\\dead\share"})
        assert r.status_code == 404
        body = r.json()
        assert body["detail"] == "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요"
        assert body["detail_i18n"] == [{"tpl": "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요", "args": []}]
        assert "네트워크 이름" in body["tech"] and body["tech"].startswith("OSError")
        assert "not a directory" not in r.text
        r2 = c.get("/api/browse", params={"dir": str(tmp_path / "no" / "such")})      # 진짜 없는 폴더도 같은 쉬운 사유
        assert r2.status_code == 404 and r2.json()["detail"] == body["detail"] and r2.json()["tech"]


def test_models_llm_lists_download_root_folders(tmp_path, monkeypatch):
    """GET /api/models/llm — DOWNLOAD_DIR/LLM 하위 폴더를 나열하고, 설정 경로가 그 안이면 external=null."""
    root = tmp_path / "Models" / "LLM"
    good = root / "My_model_31b"
    good.mkdir(parents=True)
    (good / "model-Q4_0.gguf").write_bytes(b"x")
    (good / "mmproj-model.gguf").write_bytes(b"x")
    (good / "hiyori-my_model_31b.lora.gguf").write_bytes(b"x")
    (root / "Broken").mkdir()
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(good))
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/models/llm").json()
    assert body["root"] == str(root)
    assert [m["id"] for m in body["models"]] == ["Broken", "My_model_31b"]
    model = body["models"][1]
    assert model["status"] == "ok" and model["model_file"] == "model-Q4_0.gguf"
    assert model["loras"][0]["name"] == "hiyori-my_model_31b.lora.gguf"
    assert body["models"][0]["status"] == "invalid"
    assert body["external"] is None


def test_models_llm_reports_external_location(tmp_path, monkeypatch):
    """설정 LOCATION이 Models/LLM 밖이면 '(외부) 폴더명' 항목으로 덧붙인다 — 기존 사용자의 경로가 계속 보이게."""
    ext = tmp_path / "elsewhere" / "qwen"
    ext.mkdir(parents=True)
    (ext / "core.gguf").write_bytes(b"x")
    (ext / "mmproj.gguf").write_bytes(b"x")
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(ext))
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/models/llm").json()
    assert body["models"] == []                       # Models/LLM 이 아직 없음 → 빈 목록(오류 아님)
    assert body["external"]["id"] == "(외부) qwen"
    assert body["external"]["folder"] == str(ext) and body["external"]["status"] == "ok"


def test_models_llm_external_none_when_location_unset(tmp_path, monkeypatch):
    """LOCATION 미설정(신규 설치) — '(외부)' 항목 없이 빈 목록."""
    monkeypatch.setattr(server_config.LLM, "LOCATION", "")
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/models/llm").json()
    assert body["models"] == [] and body["external"] is None


def test_models_open_folder_opens_selected_model_folder_or_root(tmp_path, monkeypatch):
    """POST /api/models/open-folder — 선택한 모델 폴더(루트 하위)나 현재 설정 LOCATION만 탐색기로 연다.
    folder가 비면 Models/LLM 루트를 만들어 연다(신규 설치에서 폴더를 넣을 곳을 바로 보여주기)."""
    from Core.manager import browse
    opened = []
    monkeypatch.setattr(browse, "open_folder", lambda p: opened.append(p))
    root = tmp_path / "Models" / "LLM"
    good = root / "My_model_31b"
    good.mkdir(parents=True)
    ext = tmp_path / "elsewhere" / "qwen"
    ext.mkdir(parents=True)
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(ext))
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/models/open-folder", json={"folder": str(good)}).json() == {"ok": True, "folder": str(good)}
        assert c.post("/api/models/open-folder", json={"folder": str(ext)}).status_code == 200   # 현재 설정 경로
        assert c.post("/api/models/open-folder", json={"folder": ""}).json()["folder"] == str(root)
        assert c.post("/api/models/open-folder", json={"folder": str(tmp_path)}).status_code == 400   # 루트 밖
        assert c.post("/api/models/open-folder", json={"folder": str(root / "Nope")}).status_code == 404
    assert opened == [str(good), str(ext), str(root)]


def test_models_open_folder_creates_root_when_missing(tmp_path, monkeypatch):
    from Core.manager import browse
    monkeypatch.setattr(browse, "open_folder", lambda p: None)
    monkeypatch.setattr(server_config.LLM, "LOCATION", "")
    root = tmp_path / "Models" / "LLM"
    assert not root.exists()
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/models/open-folder", json={}).status_code == 200
    assert root.is_dir()


def test_models_autoselect_route_is_gone(tmp_path, monkeypatch):
    """미등록 경로는 루트 StaticFiles 마운트로 떨어진다 — GET만 받으므로 POST는 405
    (test_mysql_era_sql_routes_are_removed과 같은 관례)."""
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/models/autoselect", json={"folder": "x"}).status_code in (404, 405)


# ── WebSocket / 종료 ─────────────────────────────────────────────────────────
def test_ws_sends_status_snapshot_and_log_replay(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        logging.getLogger("system").info("hello-ws")   # 접속 전 로그 → 재생 확인
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
            first = ws.receive_json()
            assert first["type"] == "status"
            assert first["payload"]["overall"] == "stopped"
            # 재생 버퍼에는 기동 로그도 들어 있으므로 hello-ws가 나올 때까지 읽는다
            seen = []
            for _ in range(20):
                ev = ws.receive_json()
                seen.append(ev)
                if ev["type"] == "log" and "hello-ws" in ev["payload"]["message"]:
                    break
            else:
                pytest.fail(f"재생 로그에 hello-ws 없음: {seen}")


def test_ws_streams_live_events(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
            assert ws.receive_json()["type"] == "status"
            logging.getLogger("system").warning("live-event")
            for _ in range(30):
                ev = ws.receive_json()
                if ev["type"] == "log" and "live-event" in ev["payload"]["message"]:
                    assert ev["payload"]["css"] == "log-warning"
                    break
            else:
                pytest.fail("라이브 로그 이벤트가 오지 않았다")


def test_gpu_loop_publishes_and_survives_errors(tmp_path, monkeypatch):
    """GPU 폴링은 gpu 이벤트를 발행하고, 조회 실패 한 번으로 죽지 않는다."""
    _fast_gpu_poll(monkeypatch)
    state = {"n": 0}

    def flaky():
        state["n"] += 1
        if state["n"] == 1:
            raise RuntimeError("vulkan boom")
        return [{"gpu_id": 0, "gpu_name": "G", "gpu_total": 1024}]

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(gpu_info, "get_all_vram_info", flaky)
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
            warned = _scan_ws(ws, lambda e: e["type"] == "log"
                              and "GPU 모니터링 오류" in e["payload"]["message"])
            assert warned is not None                     # 예외는 경고로만 남고
            live = _scan_ws(ws, lambda e: e["type"] == "gpu" and e["payload"]["list"])
            assert live["payload"]["list"][0]["gpu_name"] == "G"   # 루프는 계속 돈다
            # 목록을 받은 틱은 오류가 아니다 — 프런트가 이 필드로 실패 틱을 구분한다
            assert live["payload"]["error"] == ""


def test_gpu_loop_event_carries_error_when_list_empty(tmp_path, monkeypatch):
    """목록이 비면 조회 실패 사유를 gpu 이벤트에 실어 보낸다.

    GET /api/state와 같은 계약 — 프런트는 이 필드로 'GPU 없음'과 'Vulkan 조회
    실패'를 구분하고, 실패 틱에서는 사용자의 GPU 선택을 덮어쓰지 않는다.
    """
    _fast_gpu_poll(monkeypatch)
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
        monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: "Vulkan 런타임 로드 실패")
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
            ev = _scan_ws(ws, lambda e: e["type"] == "gpu" and e["payload"]["error"])
            assert ev is not None, "실패 사유가 실린 gpu 이벤트가 오지 않았다"
            assert ev["payload"]["list"] == []
            assert ev["payload"]["error"] == "Vulkan 런타임 로드 실패"


def test_gpu_loop_event_error_is_empty_string_when_status_none(tmp_path, monkeypatch):
    """get_gpu_status()가 None을 돌려줘도 error는 빈 문자열로 정규화한다
    (프런트가 null과 ''를 따로 다루지 않아도 되게)."""
    _fast_gpu_poll(monkeypatch)
    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
        monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: None)
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
            ev = _scan_ws(ws, lambda e: e["type"] == "gpu")
            assert ev["payload"]["error"] == ""


def test_gpu_loop_idles_without_subscribers(tmp_path, monkeypatch):
    """WS 접속자(구독자)가 없으면 GPU를 열거하지 않고 쉰다 — 패널을 닫아 둔 브라우저 폴백에서도 1초마다
    Vulkan·NVML을 부르지 않게(보고서 U16). 접속하면 다음 틱부터 다시 열거해 gpu 이벤트를 보낸다.
    열거는 여전히 루프 한 곳에서만 한다(gpu_info 단일 스레드 계약)."""
    _fast_gpu_poll(monkeypatch)
    calls = []

    def counting():
        calls.append(1)
        return [{"gpu_id": 0, "gpu_name": "G", "gpu_total": 1024}]

    with make_client(tmp_path, monkeypatch) as c:
        monkeypatch.setattr(gpu_info, "get_all_vram_info", counting)
        time.sleep(0.4)                          # 주기 0.05초 × 여러 틱 — 구독자 없음(/api/state도 부르지 않는다)
        assert calls == [], "구독자가 없는데 GPU를 열거했다"
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:
            ev = _scan_ws(ws, lambda e: e["type"] == "gpu" and e["payload"]["list"])
            assert ev is not None and calls, "접속 뒤에는 다시 열거해 gpu 이벤트를 보내야 한다"


def test_ui_dirty_route_tracks_unapplied_changes(tmp_path, monkeypatch):
    """웹 패널이 미적용 변경 여부를 알려 둔다 — 네이티브 창 X 확인(openmascotai.py)이 이 값을 읽는다(보고서 U2).
    값은 관리 프로세스 메모리에만 있고, 쓰기 메서드라 기존 Origin 검사를 그대로 탄다."""
    with make_client(tmp_path, monkeypatch) as c:
        flag = c.app.state.panel_dirty
        assert not flag.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": True}).json() == {"ok": True}
        assert flag.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": False}).json() == {"ok": True}
        assert not flag.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": "yes"}).json() == {"ok": True}
        assert not flag.is_set(), "불리언 true만 미적용으로 본다"
        evil = {"Origin": "http://evil.example"}
        assert c.post("/api/ui/dirty", json={"dirty": True}, headers=evil).status_code == 403
        assert not flag.is_set()


def test_shutdown_sets_event(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        r = c.post("/api/shutdown")
        assert r.status_code == 200
        assert c.app.state.shutdown_event.is_set()


def test_shutdown_cancels_downloads_and_stops_server(tmp_path, monkeypatch):
    called = []
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def fake_stop(*a, **kw):
            called.append("stop")

        sup.stop = fake_stop
        job = c.app.state.downloads.get("Qwen38_27b_q8")
        job.running = True

        assert c.post("/api/shutdown").json() == {"ok": True}
        assert called == ["stop"] and job.cancelled()
        assert c.app.state.shutdown_event.is_set()


def test_shutdown_sets_event_even_when_stop_fails(tmp_path, monkeypatch):
    """정지 실패가 종료를 막으면 앱이 영영 안 닫힌다 — 이벤트는 finally에서 세운다."""
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def boom(*a, **kw):
            raise RuntimeError("stop-failed")

        sup.stop = boom
        assert c.post("/api/shutdown").status_code == 200
        assert c.app.state.shutdown_event.is_set()

        async def noop(*a, **kw):
            pass

        sup.stop = noop            # lifespan 종료가 같은 예외로 넘어지지 않게 원복


# ── 백그라운드 태스크 / Origin 검사 ───────────────────────────────────────────
def test_background_task_failure_is_logged(tmp_path, monkeypatch):
    """fire-and-forget 태스크의 예외가 조용히 사라지지 않고 로그창까지 간다."""
    _fast_gpu_poll(monkeypatch)
    with make_client(tmp_path, monkeypatch) as c:
        sup = c.app.state.supervisor

        async def boom(*a, **kw):
            raise RuntimeError("start-failed")

        sup.start = boom
        assert c.post("/api/server/start").json() == {"ok": True}
        _pump(c, lambda: False, tries=5)          # 태스크가 돌 틈
        with c.websocket_connect("ws://127.0.0.1:3990/ws") as ws:    # log는 재생 버퍼에 남아 있다
            hit = _scan_ws(ws, lambda e: e["type"] == "log"
                           and "start-failed" in e["payload"]["message"])
            assert hit is not None and hit["payload"]["css"] == "log-error"


def test_cross_origin_write_is_rejected(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        evil = {"Origin": "http://evil.example"}
        assert c.post("/api/shutdown", headers=evil).status_code == 403
        assert c.put("/api/config", json={}, headers=evil).status_code == 403
        assert not c.app.state.shutdown_event.is_set()


def test_same_origin_and_headerless_writes_allowed(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.put("/api/config", json={}).status_code == 200       # Origin 없음(curl 등)
        assert c.put("/api/config", json={},
                     headers={"Origin": "http://127.0.0.1:8765"}).status_code == 200


@pytest.mark.parametrize("path", ["/api/state", "/api/config", "/api/db/export", "/api/db/browse/rows",
                                  "/api/browse", "/api/memory/facts", "/api/usage", "/api/update/last-log", "/"])
def test_reads_with_foreign_host_are_rejected(tmp_path, monkeypatch, path):
    """Host가 루프백 이름이 아니면 읽기(GET)도 403이다(보안 부록 S8)."""
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get(path, headers={"host": "evil.example:3990"}).status_code == 403


def test_writes_with_foreign_host_are_rejected_even_without_origin(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/shutdown", headers={"host": "evil.example:3990"}).status_code == 403
        assert not c.app.state.shutdown_event.is_set()


@pytest.mark.parametrize("host", ["127.0.0.1:3990", "localhost:4009", "[::1]:3995", "localhost"])
def test_reads_with_loopback_host_are_allowed(tmp_path, monkeypatch, host):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get("/api/state", headers={"host": host}).status_code == 200


def test_ws_rejects_cross_origin(tmp_path, monkeypatch):
    from starlette.websockets import WebSocketDisconnect

    with make_client(tmp_path, monkeypatch) as c:
        with pytest.raises(WebSocketDisconnect):
            with c.websocket_connect("ws://127.0.0.1:3990/ws", headers={"Origin": "http://evil.example"}):
                pass


def test_ws_rejects_foreign_host(tmp_path, monkeypatch):
    """관리 패널 WS도 Host를 본다(보안 부록 S8) — Host가 루프백 이름이 아니면 Origin이 없어도 닫는다."""
    from starlette.websockets import WebSocketDisconnect

    with make_client(tmp_path, monkeypatch) as c:
        with pytest.raises(WebSocketDisconnect):
            with c.websocket_connect("ws://evil.example:3990/ws"):
                pass


def test_lifespan_cleans_up(tmp_path, monkeypatch):
    """lifespan 종료 시 gpu 태스크 취소·다운로드 취소·서버 정지가 모두 일어난다."""
    stopped = []
    client = make_client(tmp_path, monkeypatch)
    with client:
        sup = client.app.state.supervisor

        async def fake_stop(*a, **kw):
            stopped.append("stop")

        sup.stop = fake_stop
        job = client.app.state.downloads.get("Qwen38_27b_q8")
        job.running = True
    assert stopped == ["stop"]
    assert job.cancelled()          # cancel_all이 취소 플래그를 세웠다


def test_lifespan_cleanup_is_best_effort(tmp_path, monkeypatch):
    """정리 한 단계가 터져도 ASGI 종료를 깨뜨리지 않고 나머지 단계를 계속한다
    (여기서 예외가 새면 자식 프로세스가 남은 채 앱이 죽는다)."""
    called = []
    client = make_client(tmp_path, monkeypatch)
    with client:
        dm = client.app.state.downloads
        sup = client.app.state.supervisor

        def boom_cancel():
            called.append("cancel_all")
            raise RuntimeError("cancel-failed")

        async def boom_stop(*a, **kw):
            called.append("stop")
            raise RuntimeError("stop-failed")

        dm.cancel_all = boom_cancel
        sup.stop = boom_stop
    # with 블록 탈출(=lifespan shutdown)이 예외 없이 끝났고, 앞 단계 실패가
    # 뒤 단계를 막지 않았다
    assert called == ["cancel_all", "stop"]


def test_static_index_served(tmp_path, monkeypatch):
    # Ui/web가 이 시점에 존재하지 않으면 이 테스트는 Task 12 이후 활성화한다
    from Core.manager.app import WEB_DIR

    if not os.path.isdir(WEB_DIR):
        pytest.skip("Ui/web not yet created")
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get("/").status_code == 200


# ── 기동 점검 (startup_checks) ────────────────────────────────────────────────
def test_startup_check_logs_success_summary(monkeypatch, caplog):
    from Core.runtime.essential_check import CheckResult
    from Core.manager import startup_checks
    from Core.manager.log_bus import SUCCESS_LEVEL

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files", lambda items: [
        CheckResult("Emotion", "감정분석 모델", "ok"),
        CheckResult("Speaker", "화자 인식 모델", "ok"),
    ])
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()

    lines = [r for r in caplog.records if "[필수 파일]" in r.message]
    assert len(lines) == 1
    assert lines[0].levelno == SUCCESS_LEVEL and "2/2 정상" in lines[0].message


def test_startup_check_reports_problems(monkeypatch, caplog):
    from Core.runtime.essential_check import CheckResult
    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files", lambda items: [
        CheckResult("Emotion", "감정분석 모델", "ok"),
        CheckResult("GptSoVits", "GptSoVits (TTS)", "missing"),
        CheckResult("LlamaCpp", "llama.cpp", "damaged", "아카이브가 열리지 않습니다"),
        CheckResult("Ffmpeg", "ffmpeg", "skipped", "윈도우 전용"),
    ])
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()

    msgs = {r.message: r.levelno for r in caplog.records}
    assert any("문제 2건" in m and lv == logging.WARNING for m, lv in msgs.items())
    assert any("누락" in m for m in msgs)
    assert any("손상 의심" in m and lv == logging.ERROR for m, lv in msgs.items())
    assert any("윈도우 전용" in m for m in msgs)


def test_startup_check_missing_detail_is_appended(monkeypatch, caplog):
    """missing의 detail(일부 파일만 남아 있음/잔재 안내 등)이 로그에 병기된다."""
    from Core.runtime.essential_check import CheckResult
    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files", lambda items: [
        CheckResult("GptSoVits", "GptSoVits (TTS)", "missing",
                    "다운로드 산출물 없음 (일부 파일만 남아 있음) — 필수 파일 탭에서 받으세요"),
    ])
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()

    missing_line = next(r.message for r in caplog.records if "누락" in r.message)
    assert "일부 파일만 남아 있음" in missing_line


def test_startup_check_swallows_exception(monkeypatch, caplog):
    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files",
                        lambda items: (_ for _ in ()).throw(RuntimeError("boom")))
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()          # 예외가 밖으로 새지 않는다
    assert any("기동 점검 실패" in r.message for r in caplog.records)


def test_llamacpp_update_check_warns_on_newer(monkeypatch, caplog):
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: SimpleNamespace(build="b1000", exe_path="x"))
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    assert any("새 버전 b9999" in r.message and r.levelno == logging.WARNING
               for r in caplog.records)


def test_llamacpp_update_check_offline_is_quiet(monkeypatch, caplog):
    from Core.manager import startup_checks

    def boom():
        raise OSError("offline")

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release", boom)
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    assert any("업데이트 확인 실패" in r.message and r.levelno == logging.INFO
               for r in caplog.records)


# ── 기동 점검 이식분 (Ui/system_controller 폐기에 따른 tests/test_startup_check_logging.py,
#    tests/test_llamacpp_update_logging.py의 고유 검증 이관) ─────────────────────
def test_startup_check_skipped_is_excluded_from_total_and_warns(monkeypatch, caplog):
    """skipped 항목은 요약 분모에서 빠지고, detail이 있으면 WARNING으로 안내한다
    (리눅스 시스템 ffmpeg 부재 안내 경로)."""
    from Core.runtime.essential_check import CheckResult
    from Core.manager import startup_checks
    from Core.manager.log_bus import SUCCESS_LEVEL

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files", lambda items: [
        CheckResult("Emotion", "감정분석 모델", "ok"),
        CheckResult("Ffmpeg", "FFmpeg", "skipped",
                    "시스템 ffmpeg 없음 — sudo apt install ffmpeg 로 설치하세요"),
    ])
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()

    msgs = {r.message: r.levelno for r in caplog.records}
    summary = next(m for m in msgs if "점검:" in m)
    assert "1/1 정상" in summary and msgs[summary] == SUCCESS_LEVEL   # skipped 제외 분모
    hint = next(m for m in msgs if "apt install ffmpeg" in m)
    assert msgs[hint] == logging.WARNING


def test_startup_check_ok_with_residue_detail_logs_info(monkeypatch, caplog):
    """정상이지만 잔재(.part/.tmp)가 있으면 경고가 아니라 INFO 안내다."""
    from Core.runtime.essential_check import CheckResult
    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files", lambda items: [
        CheckResult("GptSoVits", "GptSoVits (TTS)", "ok",
                    "이전 다운로드/해제가 중단된 흔적(.part/.tmp)이 있습니다."),
    ])
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()

    residue = next(r for r in caplog.records
                   if "중단된 흔적" in r.message and "[필수 파일]" in r.message)
    assert residue.levelno == logging.INFO


@pytest.mark.parametrize("installed,latest", [("b1000", "b1000"), ("b2000", "b1000")])
def test_llamacpp_update_check_up_to_date_logs_success(monkeypatch, caplog,
                                                       installed, latest):
    """설치본이 최신 이상이면 SUCCESS 레벨(초록) 한 줄 — 경고로 오염되면 안 된다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks
    from Core.manager.log_bus import SUCCESS_LEVEL

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build=latest))
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: SimpleNamespace(build=installed, exe_path="x"))
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    line = next(r for r in caplog.records if "[업데이트]" in r.message)
    assert line.levelno == SUCCESS_LEVEL and "최신 버전입니다" in line.message


def test_llamacpp_update_check_not_installed_is_silent(monkeypatch, caplog):
    """미설치는 필수 파일 점검이 이미 안내했으므로 중복 안내하지 않는다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: None)
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    assert not [r for r in caplog.records if "[업데이트]" in r.message]


def test_llamacpp_update_check_unparseable_build_logs_debug_only(monkeypatch, caplog):
    """빌드 번호를 못 읽으면 사용자에게 겁주지 않고 DEBUG로만 남긴다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="master-abc"))
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: SimpleNamespace(build="weird", exe_path="x"))
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    lines = [r for r in caplog.records if "[업데이트]" in r.message]
    assert lines and all(r.levelno == logging.DEBUG for r in lines)


def test_llamacpp_update_check_swallows_worker_exception(monkeypatch, caplog):
    """워커 스레드에서 도는 함수라 어떤 예외도 밖으로 새면 안 된다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))

    def boom(d, s, backend):
        raise RuntimeError("scan exploded")
    monkeypatch.setattr(startup_checks.binaries, "find_installed", boom)
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()          # 예외 없이 반환해야 한다

    assert any("업데이트 확인 중 오류" in r.message for r in caplog.records)


def test_llamacpp_update_check_normalizes_non_windows_os(monkeypatch):
    """Windows가 아니면 전부 Linux 규칙으로 스캔한다 (essential_check와 동일 규칙)."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    seen = {}
    monkeypatch.setattr(startup_checks.platform, "system", lambda: "Darwin")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))

    def spy(save_dir, system, backend):
        seen.setdefault("system", system)
        seen.setdefault("backends", []).append(backend.name)
        return None
    monkeypatch.setattr(startup_checks.binaries, "find_installed", spy)
    startup_checks.log_llamacpp_update_check()

    assert seen["system"] == "Linux"
    assert seen["backends"] == ["vulkan"]   # 이 프로그램은 리눅스에서 CUDA 빌드를 쓰지 않는다


def test_llamacpp_update_check_reports_each_backend_once(monkeypatch, caplog):
    """설치된 백엔드마다 한 줄씩 — CUDA는 여러 줄이 깔려 있어도 가장 높은 줄 하나만 보고하고, 라벨은 그 설치본의
    실제 소수 버전이다 (스펙 2026-09-07 §3-5, 계획 S5)."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.platform, "system", lambda: "Windows")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: SimpleNamespace(
                            build="b1000", exe_path="x",
                            cuda_version={"13": "13.4", "12": "12.4"}.get(backend.cuda_line, "")))
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    lines = [r.message for r in caplog.records if "[업데이트]" in r.message]
    assert len(lines) == 2
    assert "(Vulkan)" in lines[0] and "(CUDA 13.4)" in lines[1]   # CUDA는 높은 줄 하나만


def test_llamacpp_update_check_reports_cuda_even_if_vulkan_absent(monkeypatch, caplog):
    """Vulkan 미설치라고 조기 반환하지 않는다 — CUDA만 깔린 PC도 안내를 받는다. 13.4가 나온 뒤에도
    13.3 설치본은 실제 버전("CUDA 13.3")으로 보고한다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.platform, "system", lambda: "Windows")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))
    monkeypatch.setattr(
        startup_checks.binaries, "find_installed",
        lambda d, s, backend: (None if backend.name == "vulkan"
                               else SimpleNamespace(build="b1000", exe_path="x", cuda_version="13.3")))
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    lines = [r.message for r in caplog.records if "[업데이트]" in r.message]
    assert len(lines) == 1 and "(CUDA 13.3)" in lines[0]


def test_llamacpp_update_check_reports_lower_cuda_when_it_is_the_only_one(monkeypatch, caplog):
    """13 줄이 없고 12 줄(12.4)만 깔렸으면 12.4를 보고한다 (높은 줄만 고집하지 않는다)."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.platform, "system", lambda: "Windows")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b9999"))
    monkeypatch.setattr(
        startup_checks.binaries, "find_installed",
        lambda d, s, backend: (SimpleNamespace(build="b1000", exe_path="x", cuda_version="12.4")
                               if backend.cuda_line == "12" else None))
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    lines = [r.message for r in caplog.records if "[업데이트]" in r.message]
    assert len(lines) == 1 and "(CUDA 12.4)" in lines[0]


def test_llamacpp_update_check_reports_running_install_while_cudart_pending(tmp_path, monkeypatch, caplog):
    """13.4 본체만 받고 cudart가 없으면(cudart 단계에서 취소·패널 종료) 기동처럼 13.3 b10903을 보고하고 cudart 대기를
    덧붙인다 — 아카이브를 설치로 치면 "llama.cpp (CUDA 13.4) 최신 버전입니다 (b11312)"로 잘못 알린다(계획 S5 검토)."""
    import zipfile
    from types import SimpleNamespace

    from Core.manager import startup_checks

    lib = tmp_path / "Lib"
    old = lib / "LlamaCpp" / "bin" / "win-cuda-13.3-b10903"
    old.mkdir(parents=True)
    (old / "llama-server.exe").write_text("exe")
    (old / "cudart64_13.dll").write_text("rt")
    for name, member in (("cudart-llama-bin-win-cuda-13.3-x64.zip", "cudart64_13.dll"),
                         ("llama-b11312-bin-win-cuda-13.4-x64.zip", "llama-server.exe")):
        with zipfile.ZipFile(lib / "LlamaCpp" / name, "w") as zf:
            zf.writestr(member, "x")
    monkeypatch.setattr(startup_checks.server_config, "LIB_DIR", str(lib))
    monkeypatch.setattr(startup_checks.platform, "system", lambda: "Windows")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release",
                        lambda: SimpleNamespace(build="b11312"))
    caplog.set_level(logging.DEBUG, logger=startup_checks.logger.name)
    startup_checks.log_llamacpp_update_check()

    lines = [r.message for r in caplog.records if "[업데이트]" in r.message]
    assert len(lines) == 1                                   # Vulkan은 미설치 — CUDA 한 줄
    assert lines[0].startswith("[업데이트] llama.cpp (CUDA 13.3) 새 버전 b11312 출시 (현재 b10903)")
    assert "cudart 대기" in lines[0] and "최신 버전입니다" not in lines[0]


def test_startup_check_cuda_skip_reason_is_info_not_warning(monkeypatch, caplog):
    """CUDA를 건너뛴 사유는 정상 상태다 — 경고로 로그창을 오염시키지 않는다
    (리눅스 ffmpeg 부재는 여전히 경고)."""
    from Core.runtime.essential_check import CheckResult
    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks, "build_essential_registry", lambda **kw: [])
    monkeypatch.setattr(startup_checks, "check_essential_files", lambda items: [
        CheckResult("LlamaCppCuda", "llama.cpp (CUDA)", "skipped", "NVIDIA GPU 없음"),
        CheckResult("Ffmpeg", "FFmpeg", "skipped",
                    "시스템 ffmpeg 없음 — sudo apt install ffmpeg 로 설치하세요"),
    ])
    caplog.set_level(logging.INFO, logger=startup_checks.logger.name)
    startup_checks.log_essential_check()

    levels = {r.message: r.levelno for r in caplog.records}
    assert levels[next(m for m in levels if "NVIDIA GPU 없음" in m)] == logging.INFO
    assert levels[next(m for m in levels if "apt install ffmpeg" in m)] == logging.WARNING


def test_startup_checks_run_in_background_daemon_thread(tmp_path, monkeypatch):
    """점검은 데몬 스레드에서 돈다 — 느린 릴리즈 조회가 기동/종료를 막으면 안 된다."""
    import threading

    import Core.manager.app as app_mod
    from Core.manager import startup_checks

    spawned = []
    real_thread = threading.Thread

    class SpyThread(real_thread):
        def __init__(self, *a, **kw):
            super().__init__(*a, **kw)
            spawned.append(self)

    # 점검 본체는 네트워크를 타므로 무해화하고, 스레드 속성만 본다
    seen_gpus = []
    monkeypatch.setattr(startup_checks, "log_essential_check",
                        lambda gpus=None: seen_gpus.append(gpus))
    monkeypatch.setattr(startup_checks, "log_llamacpp_update_check", lambda: None)
    monkeypatch.setattr(startup_checks, "log_server_update_check", lambda service: None)
    # 같은 게이트로 뜨는 DB 유지 스레드도 무해화한다 — 실제 data/에 닿지 않게(아래에서 끝까지 기다린다)
    monkeypatch.setattr(app_mod.auto_backup, "daily_snapshot", lambda: None)
    monkeypatch.setattr(app_mod.db_backup, "cleanup_stale_temp_files", lambda: [])
    monkeypatch.setattr(app_mod.threading, "Thread", SpyThread)

    monkeypatch.setattr(server_config, "reload", lambda path=None: None)
    monkeypatch.setattr(server_config, "DOWNLOAD_DIR", server_config.DOWNLOAD_DIR)
    for mod in ("Core.manager.supervisor", "Core.manager.managed_process",
                "Core.manager.supervisor_launch"):
        monkeypatch.setattr(f"{mod}.force_free_port", lambda port, retries=2: True)
    marker = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_vendor_id": 0x10DE}]
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: marker)
    monkeypatch.setattr(gpu_info, "get_gpu_status", lambda: "")
    monkeypatch.setattr("Core.db.sql.DatabaseManager", FakeDB)
    app = create_app(config_path=str(tmp_path / "config.json"),
                     save_dir=str(tmp_path / "Models"),
                     run_startup_checks=True)
    with TestClient(app):
        pass

    started = [t for t in spawned if t.name == "manager-startup-checks"]
    assert started, "기동 점검 스레드가 뜨지 않았다"
    assert all(t.daemon for t in started)
    for t in started + [t for t in spawned if t.name == "manager-db-maintenance"]:
        t.join(timeout=5)
    # gpu_info는 단일 스레드 계약 — 점검 스레드가 다시 열거하지 않고,
    # 앱 구성 시점(루프 기동 전)에 한 번 뽑아둔 목록을 그대로 받는다.
    assert seen_gpus == [marker]


# ── 서버 자체 업데이트 (/api/update/*, /api/state.update, 기동 점검) ─────────
def test_state_has_update_section_and_update_check_route(tmp_path, monkeypatch):
    from Core.manager.update import feed
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v9.9.9", "https://e/s.zip", "s.zip", 1, ""))
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/state").json()
        assert body["update"]["current"] and body["update"]["available"] is False
        r = c.post("/api/update/check")
        assert r.status_code == 200 and r.json()["available"] is True and r.json()["latest"] == "v9.9.9"
        assert c.get("/api/state").json()["update"]["available"] is True
        r = c.get("/api/update/last-log")
        assert r.status_code == 200 and "text" in r.json()


def test_startup_check_logs_server_update(tmp_path, monkeypatch, caplog):
    import logging
    from Core.manager import startup_checks
    from Core.manager.update import feed
    from Core.manager.update.service import UpdateService
    svc = UpdateService(bus=type("B", (), {"publish": lambda self, t, p: None})(), root=str(tmp_path),
                        downloads=type("D", (), {"jobs": {}})(), current_version="1.0.0", env={})
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.1.0", "https://e/s.zip", "s.zip", 1, ""))
    with caplog.at_level(logging.INFO, logger="system.manager.startup"):
        startup_checks.log_server_update_check(svc)
    assert any("새 버전 v1.1.0" in r.message and r.levelno == logging.WARNING for r in caplog.records)


# ── 서버 자체 업데이트: 잡 스레드 → 루프 스레드 핸드오프 ─────────────────────
def _stage_zip(files: dict, version="9.9.9") -> bytes:
    import io, zipfile
    from Core.manager.update import manifest as mf
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        for rel, text in files.items():
            zf.writestr(rel, text)
        entries = [{"path": rel, "sha256": mf.sha256_bytes(files[rel].encode()), "size": len(files[rel].encode())}
                   for rel in sorted(files)]
        zf.writestr(mf.MANIFEST_NAME, json.dumps({"version": version, "files": entries}))
    return buf.getvalue()


class _StreamResp:
    def __init__(self, data): self._d = data; self.headers = {"Content-Length": str(len(data))}
    def raise_for_status(self): pass
    def iter_content(self, chunk_size):
        for i in range(0, len(self._d), chunk_size): yield self._d[i:i + chunk_size]
    def close(self): pass


def _arm_update(c, monkeypatch, tmp_path):
    """최신 릴리즈가 있고 zip이 정상 stage로 풀리도록 꾸민다. 작업 폴더는 tmp로 돌린다."""
    import Core.manager.download_jobs as jobs
    from Core.manager.update import feed
    svc = c.app.state.update_service
    svc.root = str(tmp_path / "root")
    os.makedirs(svc.root, exist_ok=True)
    svc.job.save_dir = svc.update_dir
    data = _stage_zip({"openmascotai.py": "new", "scripts/apply_update.py": "X"})
    monkeypatch.setattr(feed, "fetch_latest",
                        lambda url, timeout=5.0: feed.ReleaseInfo("v9.9.9", "https://e/s.zip", "s.zip", len(data), ""))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _StreamResp(data))
    return svc


def test_update_apply_hands_staging_off_to_loop(tmp_path, monkeypatch):
    """잡 스레드의 on_staged가 루프 스레드에서 Supervisor.stop → 적용기 기동 → shutdown까지 간다."""
    import Core.manager.update.service as service_mod
    with make_client(tmp_path, monkeypatch) as c:
        svc = _arm_update(c, monkeypatch, tmp_path)
        launched = []
        monkeypatch.setattr(service_mod.subprocess, "Popen", lambda cmd, **kw: launched.append(cmd))
        stopped = []
        async def stop(*a, **kw): stopped.append(1)
        c.app.state.supervisor.stop = stop
        assert c.post("/api/update/apply").status_code == 200
        assert _pump(c, lambda: c.app.state.shutdown_event.is_set(), tries=200)
        assert stopped and launched and launched[0][1].endswith("apply_update.py")
        assert svc.snapshot()["phase"] == "applying"
        c.app.state.shutdown_event.clear()     # lifespan 종료가 정상 경로로 돌게 둔다


def test_update_apply_restarts_server_when_applier_fails(tmp_path, monkeypatch):
    """적용기 기동 실패면 멈춘 서버를 다시 띄우고 관리 패널은 살아 있어야 한다."""
    with make_client(tmp_path, monkeypatch) as c:
        svc = _arm_update(c, monkeypatch, tmp_path)
        svc.launch_applier = lambda: False
        sup = c.app.state.supervisor
        calls = []
        async def stop(*a, **kw): calls.append("stop")
        async def start(*a, **kw): calls.append("start")
        sup.stop, sup.start = stop, start
        assert c.post("/api/update/apply").status_code == 200
        assert _pump(c, lambda: "start" in calls, tries=200)
        assert calls == ["stop", "start"] and not c.app.state.shutdown_event.is_set()


def test_update_apply_marks_failed_when_stop_raises(tmp_path, monkeypatch):
    """Supervisor.stop이 예외를 던지면(적용 준비 중 오류) phase가 failed로 남아 재시도가 보인다."""
    with make_client(tmp_path, monkeypatch) as c:
        svc = _arm_update(c, monkeypatch, tmp_path)
        sup = c.app.state.supervisor
        async def stop(*a, **kw): raise RuntimeError("boom")
        sup.stop = stop
        assert c.post("/api/update/apply").status_code == 200
        assert _pump(c, lambda: svc.snapshot()["phase"] == "failed", tries=200)
        assert not c.app.state.shutdown_event.is_set()


def test_update_apply_job_error_frees_phase(tmp_path, monkeypatch):
    """다운로드 자체가 실패하면 phase가 downloading에 갇히지 않고 재시도가 허용된다."""
    import Core.manager.download_jobs as jobs
    with make_client(tmp_path, monkeypatch) as c:
        svc = _arm_update(c, monkeypatch, tmp_path)
        monkeypatch.setattr(jobs, "http_get_stream", lambda url: (_ for _ in ()).throw(OSError("conn reset")))
        assert c.post("/api/update/apply").status_code == 200
        assert _pump(c, lambda: svc.snapshot()["phase"] == "failed", tries=200)
        assert c.post("/api/update/apply").status_code == 200


# ── DB 값 마이그레이션 훅 (슬롯당 컨텍스트 상향) ──────────────────────────────
def test_db_migration_hook_bumps_legacy_slot_context(tmp_path, monkeypatch):
    """기존 설치(슬롯당 10,240 저장됨)가 손대지 않아도 새 기본값으로 뜬다.

    server_config는 import 시점에 DB를 읽으므로 마이그레이션보다 전역이 앞설 수 있다 —
    create_app이 마이그레이션 뒤 reload까지 해야 이번 기동의 -c와 컨텍스트 예산이 맞는다."""
    import Core.db.sql_schema as sql_schema
    db_path = tmp_path / "lucia.db"
    conn = sqlite3.connect(str(db_path))
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET context_length = ? WHERE id = 1",
                 (sql_schema.LEGACY_SLOT_CONTEXT,))
    conn.execute("PRAGMA user_version = 0")
    conn.commit()
    conn.close()
    server_config.LLM.CONTEXT = sql_schema.LEGACY_SLOT_CONTEXT   # import 시점 전역 재현

    with make_db_client(tmp_path, monkeypatch):
        assert _db_value(tmp_path, "context_length") == sql_schema.DEFAULT_SLOT_CONTEXT
        assert server_config.LLM.CONTEXT == sql_schema.DEFAULT_SLOT_CONTEXT


def test_db_migration_hook_keeps_a_deliberate_custom_context(tmp_path, monkeypatch):
    db_path = tmp_path / "lucia.db"
    conn = sqlite3.connect(str(db_path))
    ensure_schema(conn)
    conn.execute("UPDATE serverSettings SET context_length = 6144 WHERE id = 1")
    conn.commit()
    conn.close()

    with make_db_client(tmp_path, monkeypatch):
        assert _db_value(tmp_path, "context_length") == 6144
        assert server_config.LLM.CONTEXT == 6144


def test_previous_default_config_json_is_lifted_to_13312(tmp_path, monkeypatch):
    """2026-08-27~09-11 사이 기본값(12,288)이 남은 config.json도 새 기본값(13,312)으로 이관한다."""
    import Core.db.sql_schema as sql_schema
    (tmp_path / "config.json").write_text(
        json.dumps({"CONTEXT": sql_schema.PREV_SLOT_CONTEXT, "CPU_THREADS": 5}), encoding="utf-8")
    with make_db_client(tmp_path, monkeypatch):
        assert _db_value(tmp_path, "context_length") == sql_schema.DEFAULT_SLOT_CONTEXT == 13312
        assert _db_value(tmp_path, "cpu_threads") == 5


def test_legacy_config_json_no_longer_pins_the_old_slot_context(tmp_path, monkeypatch):
    """구버전 config.json의 CONTEXT(10,240)가 새 기본값을 다시 덮어쓰면 안 된다
    (파일 값이 DB 값을 이기는 이관 훅의 성질 때문에 별도 처리가 필요하다)."""
    import Core.db.sql_schema as sql_schema
    (tmp_path / "config.json").write_text(
        json.dumps({"CONTEXT": sql_schema.LEGACY_SLOT_CONTEXT, "CPU_THREADS": 7}),
        encoding="utf-8")

    with make_db_client(tmp_path, monkeypatch):
        assert _db_value(tmp_path, "context_length") == sql_schema.DEFAULT_SLOT_CONTEXT
        assert _db_value(tmp_path, "cpu_threads") == 7      # 나머지 값은 그대로 이관


def test_legacy_config_json_custom_context_is_preserved(tmp_path, monkeypatch):
    (tmp_path / "config.json").write_text(json.dumps({"CONTEXT": 8192}), encoding="utf-8")
    with make_db_client(tmp_path, monkeypatch):
        assert _db_value(tmp_path, "context_length") == 8192


# ── 기억 탭 API 배선 (memory_service는 대역) ─────────────────────────────────
def test_memory_routes_are_wired_to_memory_service(tmp_path, monkeypatch):
    from Core.memory import service as memory_service
    calls = []
    monkeypatch.setattr(memory_service, "list_facts", lambda: calls.append("list") or {"ok": True, "facts": []})
    monkeypatch.setattr(memory_service, "add_fact",
                        lambda content, category: calls.append(("add", content, category)) or {"ok": True, "id": 1})
    monkeypatch.setattr(memory_service, "update_fact",
                        lambda fid, content=None, category=None: calls.append(("update", fid, content, category)) or {"ok": True})
    monkeypatch.setattr(memory_service, "delete_fact", lambda fid: calls.append(("delete", fid)) or {"ok": True})
    monkeypatch.setattr(memory_service, "clear_facts",
                        lambda scope: calls.append(("clear", scope)) or {"ok": True, "deleted": 0, "scope": scope})
    monkeypatch.setattr(memory_service, "get_user_note",
                        lambda: calls.append("note_get") or {"ok": True, "note": "n", "max_chars": 2000})
    monkeypatch.setattr(memory_service, "save_user_note",
                        lambda note: calls.append(("note_save", note)) or {"ok": True, "length": 1})
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get("/api/memory/facts").json() == {"ok": True, "facts": []}
        assert c.post("/api/memory/facts", json={"content": "사실", "category": "plan"}).json()["id"] == 1
        c.post("/api/memory/facts", json={"content": 5})          # 원값 그대로(str() 변환 없이) 서비스로
        assert c.put("/api/memory/facts/7", json={"content": "고침"}).json()["ok"] is True
        assert c.delete("/api/memory/facts/7").json()["ok"] is True
        assert c.post("/api/memory/clear", json={"scope": "extracted"}).json()["ok"] is True
        assert c.get("/api/memory/note").json()["note"] == "n"
        assert c.put("/api/memory/note", json={"note": "새 메모"}).json()["ok"] is True
    assert calls == ["list", ("add", "사실", "plan"), ("add", 5, None),
                     ("update", 7, "고침", None), ("delete", 7), ("clear", "extracted"),
                     "note_get", ("note_save", "새 메모")]


def test_new_conversation_route_is_wired_to_memory_service(tmp_path, monkeypatch):
    """새 대화 시작(보고서 F3) — 기억 탭 버튼(웹 W3)이 부를 관리 API. 메인 서버 WS op new_conversation과 같은 서비스 함수다."""
    from Core.memory import service as memory_service
    monkeypatch.setattr(memory_service, "start_new_conversation",
                        lambda: {"ok": True, "error": None, "boundary_log_id": 12})
    with make_client(tmp_path, monkeypatch) as c:
        r = c.post("/api/memory/new-conversation")
        assert r.status_code == 200 and r.json() == {"ok": True, "error": None, "boundary_log_id": 12}


# ── 웹 W2: 숫자 설정 거부·실행 정보·준비 점검·포트 충돌 (보고서 U7·U8·U19·U20) ─────
def test_config_put_rejects_a_value_that_is_not_a_number(tmp_path, monkeypatch):
    """숫자 키가 숫자로 읽히지 않으면 400(사유·번역 템플릿) — 전역은 그대로(기본값 대체는 마지막 방어선, S1 검토 후속)."""
    with make_client(tmp_path, monkeypatch) as c:
        before = server_config.LLM.CONTEXT
        r = c.put("/api/config", json={"CONTEXT": "abc", "LOCATION": "C:/x"})
        assert r.status_code == 400
        body = r.json()
        assert "컨텍스트" in body["detail"] and body["detail_i18n"][0]["tpl"]
        assert server_config.LLM.CONTEXT == before and server_config.LLM.LOCATION != "C:/x"


def test_config_put_rejects_a_changed_value_out_of_range(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"LLM_TOP_P": 9})
        assert r.status_code == 400 and "Top P" in r.json()["detail"]


def test_config_put_keeps_an_unchanged_stored_value_out_of_range_with_a_warning(tmp_path, monkeypatch):
    """저장돼 있던 범위 밖 값(예: 예전에 넣은 컨텍스트 0)을 그대로 보내면 경고만 — 다른 칸 저장은 막지 않는다."""
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap["CONTEXT"] = 0
        server_config._apply(snap)
        r = c.put("/api/config", json={"CONTEXT": 0, "LOCATION": "C:/kept"})
        assert r.status_code == 200
        body = r.json()
        assert body["ok"] is True and any("컨텍스트" in w for w in body["warnings"])
        assert body["warnings_i18n"][0]["tpl"]
        assert server_config.LLM.LOCATION == "C:/kept"


def test_state_carries_port_conflicts_and_jarvis_context(tmp_path, monkeypatch):
    """포트 충돌(남의 프로그램 이름·PID)을 상태에 싣는다(S4a 후속, 웹 [진단] 줄·진단 정보) — 문구는 ui_fields.
    자비스 컨텍스트 하한(도구 목록 + 3,000)도 싣는다(웹 LLM 탭 경고)."""
    from Core.runtime import process_utils
    process_utils.clear_port_conflicts()
    monkeypatch.setitem(process_utils._port_conflicts, 3545, [process_utils.PortHolder(1234, "nginx.exe", False)])
    try:
        with make_client(tmp_path, monkeypatch) as c:
            body = c.get("/api/state").json()
    finally:
        process_utils.clear_port_conflicts()
    item = body["port_conflicts"][0]
    assert item["port"] == 3545 and item["holders"] == [{"name": "nginx.exe", "pid": 1234}]
    assert item["text"] == "포트 3545를 다른 프로그램이 쓰고 있습니다 — nginx.exe(PID 1234)"
    assert item["text_i18n"]["tpl"] == "포트 {0}를 다른 프로그램이 쓰고 있습니다 — {1}"
    hint = body["jarvis_context"]
    assert hint["history"] == 3000 and hint["min"] == hint["tools"] + 3000


def _model_folder(root, name="MyModel"):
    """코어·mmproj GGUF가 든 모델 폴더(빈 파일)를 만든다 — describe_model_folder가 ok로 본다."""
    folder = root / name
    folder.mkdir(parents=True)
    (folder / "core.gguf").write_bytes(b"x")
    (folder / "mmproj-core.gguf").write_bytes(b"x")
    return str(folder)


def test_setup_check_reports_steps_without_enumerating_gpus(tmp_path, monkeypatch):
    """첫 실행 카드·[시작] 확인창의 점검(웹 U8) — 필수 파일 수·대화 모델·캐릭터. GPU를 다시 열거하지 않는다
    (기동 때 한 번 열거해 만든 필수 항목을 쓴다)."""
    with make_client(tmp_path, monkeypatch) as c:
        def boom():
            raise AssertionError("GPU를 다시 열거하면 안 된다")
        monkeypatch.setattr(gpu_info, "get_all_vram_info", boom)
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "local", "LOCATION": "", "CHARACTER_NAME": "", "CHARACTER_CONCEPT": ""})
        server_config._apply(snap)
        body = c.get("/api/setup-check").json()
        ess = body["essentials"]
        assert ess["total"] >= 1 and ess["ok"] + len(ess["missing"]) == ess["total"]
        assert "GptSoVits" in ess["missing"]
        assert body["model"]["ok"] is False and body["model"]["mode"] == "local"
        assert body["character"] == {"ok": False, "name": False, "concept": False}
        assert body["ready"] is False

        snap.update({"LOCATION": _model_folder(tmp_path / "Models" / "LLM"),
                     "CHARACTER_NAME": "루시아", "CHARACTER_CONCEPT": "다정한 비서"})
        server_config._apply(snap)
        body = c.get("/api/setup-check").json()
        assert body["model"]["ok"] is True and body["model"]["name"] == "MyModel"
        assert body["character"]["ok"] is True


def test_setup_check_api_mode_needs_model_id_and_key(tmp_path, monkeypatch):
    from Core.runtime import secrets
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": ""})
        server_config._apply(snap)
        model = c.get("/api/setup-check").json()["model"]
        assert model["ok"] is False and model["mode"] == "api" and model["problem"]
        snap["API_MODEL"] = "gpt-x"
        server_config._apply(snap)
        assert c.get("/api/setup-check").json()["model"]["ok"] is False      # 키가 없다
        secrets.set_api_key("openai", "sk-test-123456")
        model = c.get("/api/setup-check").json()["model"]
        assert model["ok"] is True and model["name"] == "gpt-x"


def test_server_runtime_reports_clients_model_and_context(tmp_path, monkeypatch):
    """모니터링 실행 정보(웹 U20) — 꺼져 있으면 프로브 없이 꺼짐, 켜져 있으면 클라이언트 수·올라간 모델·컨텍스트."""
    from Core.manager.routes import system as system_routes
    from Core.manager.supervisor import ManagedProcess
    urls = []

    async def fake_get_json(url):
        urls.append(url)
        if url.endswith("/hb/state"):
            return {"ok": True, "active_count": 2}
        return {"status": "ok", "model_name": "core.gguf"}

    monkeypatch.setattr(system_routes, "_get_json", fake_get_json)
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "local", "CONTEXT": 13312})
        server_config._apply(snap)
        body = c.get("/api/server/runtime").json()
        assert body["running"] is False and body["clients"] is None and urls == []
        assert body["port_conflicts"] == []
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        body = c.get("/api/server/runtime").json()
        assert body["running"] is True and body["clients"] == 2
        assert body["model"] == "core.gguf" and body["context"] == 13312 and body["mode"] == "local"


def test_server_runtime_forwards_the_connected_client_list(tmp_path, monkeypatch):
    """스펙 2026-10-13 §6 — /hb/state clients를 client_list로 그대로(dict 항목만), 없으면 []. 정수 clients는 그대로."""
    from Core.manager.routes import system as system_routes
    from Core.manager.supervisor import ManagedProcess
    hb = {"ok": True, "active_count": 2, "clients": [
        {"client_id": "a", "name": "DESKTOP-ABC", "kind": "pc", "host": "127.0.0.1", "local": True, "connected_at": 1.0, "age_sec": 5},
        {"client_id": "g", "name": "", "kind": "glass", "host": "192.168.0.20", "local": False, "connected_at": 2.0, "age_sec": 1},
        "garbage"]}

    async def fake_get_json(url):
        return hb if url.endswith("/hb/state") else {"status": "ok", "model_name": "core.gguf"}

    monkeypatch.setattr(system_routes, "_get_json", fake_get_json)
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "local", "CONTEXT": 13312})
        server_config._apply(snap)
        assert c.get("/api/server/runtime").json()["client_list"] == []           # 꺼져 있으면 빈 목록
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        body = c.get("/api/server/runtime").json()
        assert body["clients"] == 2
        assert [x["name"] for x in body["client_list"]] == ["DESKTOP-ABC", ""]      # dict 항목만, 순서 그대로
        assert body["client_list"][1]["kind"] == "glass" and body["client_list"][0]["local"] is True
        hb.pop("clients")                                                         # 옛 메인 서버(목록 없음)
        assert c.get("/api/server/runtime").json()["client_list"] == []
        hb["clients"] = 5                                                         # 리스트가 아니면 빈 목록
        assert c.get("/api/server/runtime").json()["client_list"] == []


def test_update_check_route_logs_a_failure_in_plain_words(tmp_path, monkeypatch):
    """[최신 버전 확인] 실패를 System 로그에 사람 말 한 줄로 남긴다 — 웹 '알 수 없는 오류 — System 로그를 확인하세요'가
    가리킬 줄이 있어야 한다(W1 후속). 404는 원문 대신 '아직 받을 수 있는 서버 릴리스가 없습니다'."""
    import urllib.error
    from Core.manager.update import feed

    def not_found(url, timeout=5.0):
        raise urllib.error.HTTPError(url, 404, "Not Found", {}, None)

    monkeypatch.setattr(feed, "fetch_latest", not_found)
    with make_client(tmp_path, monkeypatch) as c:
        records = _capture_system_records()
        body = c.post("/api/update/check").json()
    assert body["error_code"] == "no_release"
    hits = [r for r in records if "서버 업데이트 확인 실패" in r.getMessage()]
    assert hits and "아직 받을 수 있는 서버 릴리스가 없습니다" in hits[0].getMessage()
    assert "HTTP Error" not in hits[0].getMessage()
    # 기동 점검과 같은 INFO — 오프라인 PC에서 확인을 누를 때마다 노란 경고 줄이 쌓이지 않게(W2 검토 후속)
    assert hits[0].levelno == logging.INFO


def test_startup_update_check_failure_speaks_plainly(tmp_path, monkeypatch, caplog):
    """기동 점검의 업데이트 확인 실패 — 'HTTPError: HTTP Error 404'·'오프라인이면 무시하세요' 원문 대신 오류 코드별 사람 말."""
    import urllib.error
    from Core.manager import startup_checks
    from Core.manager.update import feed
    from Core.manager.update.service import UpdateService
    svc = UpdateService(bus=type("B", (), {"publish": lambda self, t, p: None})(), root=str(tmp_path),
                        downloads=type("D", (), {"jobs": {}})(), current_version="1.0.0", env={})

    def not_found(url, timeout=5.0):
        raise urllib.error.HTTPError(url, 404, "Not Found", {}, None)

    monkeypatch.setattr(feed, "fetch_latest", not_found)
    with caplog.at_level(logging.INFO, logger="system.manager.startup"):
        startup_checks.log_server_update_check(svc)
    msgs = [r.message for r in caplog.records if "서버 업데이트 확인 실패" in r.message]
    assert msgs and "아직 받을 수 있는 서버 릴리스가 없습니다" in msgs[0]
    assert "HTTP Error" not in msgs[0] and "오프라인이면 무시하세요" not in msgs[0]


# ── 웹 W2 검토 후속: 큰 정수·숫자 문자열 저장·실행 정보 조회 실패·API 모드 ─────────────
def test_config_put_rejects_a_huge_integer_with_a_reason(tmp_path, monkeypatch):
    """float로 못 바꾸는 큰 정수(OverflowError)도 500이 아니라 400 사유 — 전역은 그대로."""
    with make_client(tmp_path, monkeypatch) as c:
        before = server_config.LLM.CONTEXT
        r = c.put("/api/config", json={"CONTEXT": 10 ** 400})
        assert r.status_code == 400 and "컨텍스트" in r.json()["detail"]
        assert server_config.LLM.CONTEXT == before


def test_config_put_stores_numeric_strings_as_numbers(tmp_path, monkeypatch):
    """"4096.0" 같은 숫자 문자열은 검증을 통과하면 숫자로 바꿔 저장한다 — int() 변환 실패로 기본값이 되지 않게."""
    with make_client(tmp_path, monkeypatch) as c:
        r = c.put("/api/config", json={"CONTEXT": "4096.0", "LLM_TEMPERATURE": "0.5"})
        assert r.status_code == 200, r.text
        assert server_config.LLM.CONTEXT == 4096
        got = c.get("/api/config").json()["config"]
        assert got["CONTEXT"] == 4096 and got["LLM_TEMPERATURE"] == 0.5


def test_server_runtime_falls_back_to_saved_settings_when_probes_fail(tmp_path, monkeypatch):
    """메인 서버는 살아 있는데 /hb/state·/health 조회가 실패하면(워밍업·1초 초과) 연결 수는 모름(None), 모델·컨텍스트는
    저장된 설정으로 — 응답은 깨지지 않는다."""
    from Core.manager.routes import system as system_routes
    from Core.manager.supervisor import ManagedProcess

    async def failing_get_json(url):
        return None

    monkeypatch.setattr(system_routes, "_get_json", failing_get_json)
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "local", "CONTEXT": 8192, "LOCATION_MODEL": "core-q4.gguf"})
        server_config._apply(snap)
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        body = c.get("/api/server/runtime").json()
    assert body["running"] is True and body["clients"] is None
    assert body["client_list"] == []                                          # 조회 실패면 접속 기기 목록도 빈 목록(스펙 2026-10-13 §6)
    assert body["model"] == "core-q4.gguf" and body["context"] == 8192 and body["mode"] == "local"


def test_server_runtime_in_api_mode_skips_the_health_probe(tmp_path, monkeypatch):
    """API 모드는 llama-server가 없어 /health를 부르지 않는다 — 모델·컨텍스트는 API 설정, 연결 수·접속 기기 목록만 /hb/state."""
    from Core.manager.routes import system as system_routes
    from Core.manager.supervisor import ManagedProcess
    urls = []

    async def fake_get_json(url):
        urls.append(url)
        if url.endswith("/hb/state"):
            return {"ok": True, "active_count": 1, "clients": [
                {"client_id": "a", "name": "SER8", "kind": "pc", "host": "192.168.0.12", "local": False, "connected_at": 1.0, "age_sec": 3}]}
        return {"model_name": "local.gguf"}

    monkeypatch.setattr(system_routes, "_get_json", fake_get_json)
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "api", "API_MODEL": "gpt-x", "API_CONTEXT_TOKENS": 64000})
        server_config._apply(snap)
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        body = c.get("/api/server/runtime").json()
    assert body["mode"] == "api" and body["clients"] == 1
    assert [x["name"] for x in body["client_list"]] == ["SER8"]               # API 모드도 /hb/state를 읽으므로 목록이 전달된다
    assert body["model"] == "gpt-x" and body["context"] == 64000
    assert any(u.endswith("/hb/state") for u in urls)
    assert not any(u.endswith("/health") for u in urls)


# ── 다운로드 탭 대화 엔진 '새 버전 있음'(스펙 2026-10-13 control-panel-ui §4-3) ─────────────────────────────────
def test_llamacpp_update_check_returns_the_latest_build(monkeypatch):
    """기동 점검은 찾은 최신 릴리스(빌드 태그·자산 — 다운로드 탭 '새 버전 있음'의 재료)를 돌려준다 — 조회에 실패하면 None, 설치본 비교가
    터져도 조회한 릴리스는 준다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    latest = SimpleNamespace(build="b9999")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release", lambda: latest)
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: SimpleNamespace(build="b1000", exe_path="x"))
    assert startup_checks.log_llamacpp_update_check() is latest

    def boom(d, s, backend):
        raise RuntimeError("scan exploded")
    monkeypatch.setattr(startup_checks.binaries, "find_installed", boom)
    assert startup_checks.log_llamacpp_update_check() is latest

    def offline():
        raise OSError("offline")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release", offline)
    assert startup_checks.log_llamacpp_update_check() is None


def test_state_reports_llama_update_for_engine_rows(tmp_path, monkeypatch):
    """/api/state.llama_update — 기동 점검 전에는 checked False(기동 점검을 끈 실행은 내내 False), 기억한 최신 릴리스보다 설치 빌드가 낮은
    줄만 True(설치 안 됨·번호를 읽지 못함은 False). NVIDIA 줄은 그 릴리스에 이 PC가 받을 NVIDIA 파일이 있을 때만(파일 판정은
    tests/manager/test_downloads.py). 설치본은 요청 때마다 다시 보므로 [업데이트]로 새로 받으면 꺼진다."""
    from types import SimpleNamespace

    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/state").json()
        assert body["llama_update"] == {"checked": False, "latest": None, "vulkan": False, "cuda": False}
        downloads = c.app.state.downloads
        downloads.remember_llama_latest(SimpleNamespace(build="b9999"))   # 그래픽카드 없음(make_client) — NVIDIA 줄은 받지 않는다
        monkeypatch.setattr(downloads, "llama_installed_builds",
                            lambda: {"vulkan": "b1000", "cuda": "b1000", "cuda_version": "13.3"})
        body = c.get("/api/state").json()
        assert body["llama_update"] == {"checked": True, "latest": "b9999", "vulkan": True, "cuda": False}
        monkeypatch.setattr(downloads, "_release_has_cuda", lambda release: True)   # 그 릴리스에 이 PC가 받을 NVIDIA 파일이 있다
        downloads.remember_llama_latest(SimpleNamespace(build="b9999"))
        body = c.get("/api/state").json()
        assert body["llama_update"] == {"checked": True, "latest": "b9999", "vulkan": True, "cuda": True}
        monkeypatch.setattr(downloads, "llama_installed_builds",
                            lambda: {"vulkan": "b1000", "cuda": "weird", "cuda_version": "13.3"})
        assert c.get("/api/state").json()["llama_update"]["cuda"] is False      # 빌드 번호를 읽지 못함
        monkeypatch.setattr(downloads, "llama_installed_builds",
                            lambda: {"vulkan": "b9999", "cuda": None, "cuda_version": ""})
        assert c.get("/api/state").json()["llama_update"] == {"checked": True, "latest": "b9999", "vulkan": False, "cuda": False}
        downloads.remember_llama_latest(None)               # 조회 실패 — 점검은 끝났지만 비교할 빌드가 없다
        assert c.get("/api/state").json()["llama_update"] == {"checked": True, "latest": None, "vulkan": False, "cuda": False}


def test_startup_checks_hand_the_latest_llama_build_to_the_download_rows(tmp_path, monkeypatch):
    """실제 기동 경로(app.py 기동 점검 스레드) — llama.cpp 확인이 돌려준 최신 릴리스를 다운로드 매니저가 기억한다(/api/state.llama_update)."""
    import threading
    from types import SimpleNamespace

    from Core.manager import autostart, startup_checks
    app = _startup_app(tmp_path, monkeypatch)
    monkeypatch.setattr(startup_checks, "log_llamacpp_update_check", lambda: SimpleNamespace(build="b1234"))
    monkeypatch.setattr(autostart, "maybe_auto_start", lambda *a, **kw: None)
    with TestClient(app, base_url=PANEL_BASE_URL) as c:
        for t in threading.enumerate():
            if t.name == "manager-startup-checks":
                t.join(timeout=5)
        assert c.get("/api/state").json()["llama_update"]["latest"] == "b1234"
    _join_maintenance()


def test_ui_dirty_route_tracks_unsaved_input(tmp_path, monkeypatch):
    """계획 7 — 웹 패널은 저장하지 않은 입력(기억 메모·고치던 기억·적던 프로필 이름) 여부도 알려 둔다(body unsaved) — 네이티브 창 X 확인이 읽는다.
    둘은 따로 켜지고 꺼지며 불리언 true만 켠다. 보내지 않은 쪽은 끈다(한쪽만 보내는 옛 페이지)."""
    with make_client(tmp_path, monkeypatch) as c:
        dirty, unsaved = c.app.state.panel_dirty, c.app.state.panel_unsaved
        assert not unsaved.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": False, "unsaved": True}).json() == {"ok": True}
        assert unsaved.is_set() and not dirty.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": True, "unsaved": 1}).json() == {"ok": True}
        assert dirty.is_set() and not unsaved.is_set(), "불리언 true만 켠다"
        c.post("/api/ui/dirty", json={"unsaved": True})
        assert unsaved.is_set() and not dirty.is_set(), "보내지 않은 쪽은 끈다"
        evil = {"Origin": "http://evil.example"}
        assert c.post("/api/ui/dirty", json={"unsaved": False}, headers=evil).status_code == 403
        assert unsaved.is_set()
