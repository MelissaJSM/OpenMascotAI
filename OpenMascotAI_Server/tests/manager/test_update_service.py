# Core/manager/update/service.py — 확인(check)·적용 오케스트레이션(다운로드→sha256→stage 검증→on_staged)·잔재 정리.
import glob
import io
import json
import os
import threading
import zipfile

import pytest

import Core.manager.download_jobs as jobs
import Core.manager.update.service as service_mod
from Core.manager.update import feed, manifest as mf
from Core.manager.update.service import UpdateService, KEY


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, t, p): self.events.append((t, p))


@pytest.fixture(autouse=True)
def _no_retry_wait(monkeypatch):
    """다운로드 잡의 네트워크 오류 재시도(보고서 D17) 백오프를 0으로 — 코드 판정만 본다."""
    monkeypatch.setattr(jobs, "RETRY_BACKOFF_S", 0)


class FakeDownloads:
    def __init__(self): self.jobs = {}


class _Resp:
    def __init__(self, data): self._d = data; self.headers = {"Content-Length": str(len(data))}
    def raise_for_status(self): pass
    def iter_content(self, chunk_size):
        for i in range(0, len(self._d), chunk_size): yield self._d[i:i + chunk_size]
    def close(self): pass


def _zip_of_stage(files: dict, version="1.2.6") -> bytes:
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        for rel, text in files.items(): zf.writestr(rel, text)
        # files[rel]로 읽는다 — 바깥 루프의 text를 쓰면 마지막 항목의 해시가 전 항목에 들어간다
        entries = [{"path": rel, "sha256": mf.sha256_bytes(files[rel].encode()), "size": len(files[rel].encode())}
                   for rel in sorted(files)]
        zf.writestr(mf.MANIFEST_NAME, json.dumps({"version": version, "files": entries}))
    return buf.getvalue()


def _service(tmp_path, monkeypatch, current="1.2.5"):
    bus, dl = FakeBus(), FakeDownloads()
    staged = threading.Event()
    svc = UpdateService(bus, str(tmp_path), dl, current_version=current, env={})
    svc.on_staged = staged.set
    return svc, bus, dl, staged


def test_check_reports_available_when_newer(tmp_path, monkeypatch):
    svc, bus, _, _ = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 10, ""))
    st = svc.check()
    assert st["available"] is True and st["latest"] == "v1.2.6" and st["current"] == "1.2.5" and st["error"] is None
    assert ("update_status", st) in bus.events


def test_check_not_available_when_same_or_error(tmp_path, monkeypatch):
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.5", "https://e/s.zip", "s.zip", 10, ""))
    assert svc.check()["available"] is False
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(OSError("offline")))
    st = svc.check()
    assert st["available"] is False and "OSError" in st["error"]


def test_apply_downloads_verifies_stages_and_calls_on_staged(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new", "Core/a.py": "A", "scripts/apply_update.py": "X"})
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "OpenMascotAI-server-v1.2.6.zip", len(data), "https://e/s.zip.sha256"))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: mf.sha256_bytes(data) + "  OpenMascotAI-server-v1.2.6.zip\n")
    ok, reason = svc.start_apply()
    assert ok, reason
    dl.jobs[KEY].run()
    assert staged.is_set()
    assert os.path.isfile(os.path.join(str(tmp_path), "_update", "stage", "openmascotai.py"))
    assert svc.snapshot()["phase"] == "staged"


def test_apply_fails_on_sha_mismatch(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", len(data), "https://e/s.zip.sha256"))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: "0" * 64 + "  s.zip\n")
    assert svc.start_apply()[0]
    dl.jobs[KEY].run()
    assert not staged.is_set() and svc.snapshot()["phase"] == "failed" and "sha256" in (svc.snapshot()["error"] or "").lower()
    # 상태 error는 평범한 문자열 + error_i18n("{0}: {1}" + 중첩 사유) — 웹 update.js tMsg
    assert svc.snapshot()["error_i18n"] == {"tpl": "{0}: {1}", "args": ["RuntimeError", {"tpl": "sha256 불일치", "args": []}]}
    assert type(svc.snapshot()["error"]) is str
    # 실패한 zip은 남기지 않는다 (저장 이름은 URL basename — ArchiveJob이 정한다)
    assert glob.glob(os.path.join(str(tmp_path), "_update", "*.zip")) == []


def test_apply_fails_on_manifest_mismatch(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("openmascotai.py", "new")
        zf.writestr(mf.MANIFEST_NAME, json.dumps({"version": "1.2.6", "files": [{"path": "openmascotai.py", "sha256": "0" * 64, "size": 3}]}))
    data = buf.getvalue()
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", len(data), ""))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    assert svc.start_apply()[0]
    dl.jobs[KEY].run()
    assert not staged.is_set() and svc.snapshot()["phase"] == "failed"


def test_apply_fails_when_manifest_version_differs_from_release_tag(tmp_path, monkeypatch):
    """스테이지 매니페스트의 version과 릴리스 태그가 다르면(자산 취합 실수 등) 적용을 막는다."""
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"}, version="9.9.9")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", len(data), ""))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    assert svc.start_apply()[0]
    dl.jobs[KEY].run()
    st = svc.snapshot()
    assert not staged.is_set() and st["phase"] == "failed"
    assert "버전" in (st["error"] or "")


def test_start_apply_refuses_while_busy_or_not_newer(tmp_path, monkeypatch):
    svc, bus, dl, _ = _service(tmp_path, monkeypatch, current="1.2.6")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 1, ""))
    svc.check()
    ok, reason = svc.start_apply()
    assert not ok and "최신" in reason


def test_start_apply_after_failed_check_keeps_error_template(tmp_path, monkeypatch):
    """확인 실패 뒤 적용 거부 사유는 예외 원문이 아니라 오류 코드의 쉬운 사유 한 문장(UiText — 웹이 "[업데이트] 시작 실패:"를
    앞에 붙인다)이라 409 detail_i18n으로 번역된다. 예외 원문은 status.error(웹 툴팁·'▸ 자세히')에 남는다(스펙 2026-10-13
    control-panel-ui §6-2)."""
    from Core.runtime.ui_text import UiText, ui_msgs, ui_text, ui_value

    svc, _, _, _ = _service(tmp_path, monkeypatch)
    err = ui_text("허용되지 않는 피드 URL 스킴")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(RuntimeError(err)))
    ok, reason = svc.start_apply()
    expected = {"tpl": "알 수 없는 문제가 생겼습니다 — 잠시 뒤 다시 시도하세요. 계속되면 '고급 설정 보기'를 켜고 "
                       "기록·진단 탭의 서버 기록을 확인하세요", "args": []}
    assert not ok and isinstance(reason, UiText) and reason.i18n == expected
    assert reason is service_mod.failure_text("unknown")
    assert svc.status["error"] == "RuntimeError: 허용되지 않는 피드 URL 스킴"
    body = ui_msgs([ui_value("msg", reason)])      # routes/update.py 409 본문
    assert body["detail_i18n"] == [expected]


def test_cleanup_leftovers_moves_log_and_removes_dir(tmp_path):
    svc, _, _, _ = _service(tmp_path, None)
    upd = os.path.join(str(tmp_path), "_update"); os.makedirs(os.path.join(upd, "stage"))
    with open(os.path.join(upd, "apply.log"), "w", encoding="utf-8") as f: f.write("apply ok\n")
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)
    assert open(os.path.join(str(tmp_path), "update-last.log"), encoding="utf-8").read() == "apply ok\n"
    assert "apply ok" in svc.read_last_log()


def test_cleanup_and_apply_respect_live_applier_lock(tmp_path, monkeypatch):
    # 적용기는 _update/apply.lock에 자기 pid를 쓴다 — 살아 있으면 잔재 정리·적용 시작 모두 보류
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    upd = os.path.join(str(tmp_path), "_update"); os.makedirs(os.path.join(upd, "stage"))
    lock = os.path.join(upd, "apply.lock")
    with open(lock, "w", encoding="utf-8") as f: f.write(f"{os.getpid()}\n")
    svc.cleanup_leftovers()
    assert os.path.isdir(upd)
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 1, ""))
    ok, reason = svc.start_apply()
    assert not ok and "아직 적용하고 있습니다" in reason
    # pid가 죽었으면(또는 파일 손상) 잔재로 취급해 기존대로 지운다
    # service.py가 applier.pid_alive를 직접 import해 쓰므로(재사용) service_mod 쪽을 패치한다.
    monkeypatch.setattr(service_mod, "pid_alive", lambda pid: False)
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)
    os.makedirs(upd)
    with open(lock, "w", encoding="utf-8") as f: f.write("garbage")
    monkeypatch.undo()
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)


def test_applier_running_ignores_a_pid_reused_after_reboot(tmp_path, monkeypatch):
    """재부팅 뒤 잠금 파일의 pid를 다른 프로세스가 받으면 '살아 있음'만으로는 적용기로 오판한다 — 그 프로세스가 잠금 파일보다
    늦게 시작했으면 주인이 아니다(시작 시각 vs 잠금 파일 수정 시각)."""
    import psutil
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    upd = os.path.join(str(tmp_path), "_update"); os.makedirs(os.path.join(upd, "stage"))
    lock = os.path.join(upd, "apply.lock")
    with open(lock, "w", encoding="utf-8") as f: f.write(f"{os.getpid()}\n")
    assert svc.applier_running() is True                       # 방금 쓴 잠금 — 이 프로세스가 먼저 떠 있었다
    started = psutil.Process().create_time()
    os.utime(lock, (started - 3600, started - 3600))           # 잠금이 이 프로세스보다 한 시간 먼저(재부팅 전) 쓰였다
    assert svc.applier_running() is False
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)


# ── 적용 중단 복구(보고서 D10): 결과 표식 없는 저널은 백업에서 되돌린 뒤 정리한다 ──────────
def _interrupted_world(tmp_path):
    """적용기가 Core/a.py를 새 버전으로 덮어쓰고 Core/new.py를 만든 뒤 끊긴 설치본."""
    from Core.manager.update import journal
    root = str(tmp_path)
    upd = os.path.join(root, "_update")
    for rel, text in {"Core/a.py": "new-a", "Core/new.py": "new-n", "openmascotai.py": "old-main"}.items():
        p = os.path.join(root, *rel.split("/")); os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "w", encoding="utf-8") as f: f.write(text)
    b = os.path.join(upd, "backup", "Core", "a.py"); os.makedirs(os.path.dirname(b))
    with open(b, "w", encoding="utf-8") as f: f.write("old-a")
    with open(os.path.join(upd, "apply.log"), "w", encoding="utf-8") as f: f.write("apply start\n")
    journal.write_journal(upd, "1.2.6", [
        {"path": "Core/a.py", "op": "write", "existed": True},
        {"path": "Core/new.py", "op": "write", "existed": False},
        {"path": "openmascotai.py", "op": "write", "existed": True},
    ], stage="files")
    return root, upd


def _capture(name="system.manager.update"):
    import logging
    seen = []

    class _H(logging.Handler):
        def emit(self, record): seen.append((record.levelno, record.getMessage()))

    h = _H()
    logging.getLogger(name).addHandler(h)
    return seen, lambda: logging.getLogger(name).removeHandler(h)


def _read(root, rel):
    p = os.path.join(root, *rel.split("/"))
    return open(p, encoding="utf-8").read() if os.path.isfile(p) else None


def test_cleanup_restores_an_interrupted_apply_and_tells_the_user(tmp_path):
    """적용기 창을 닫거나 전원이 끊겨 결과 표식 없이 남은 적용 — 다음 기동이 백업에서 되돌리고 사람 말로 알린 뒤 정리한다."""
    root, upd = _interrupted_world(tmp_path)
    svc, _, _, _ = _service(tmp_path, None)
    seen, done = _capture()
    try:
        svc.cleanup_leftovers()
    finally:
        done()
    assert _read(root, "Core/a.py") == "old-a" and _read(root, "Core/new.py") is None
    assert _read(root, "openmascotai.py") == "old-main"
    assert not os.path.isdir(upd)
    assert any(level >= 30 and "되돌렸습니다" in msg for level, msg in seen)
    last = svc.snapshot()["last_result"]
    assert last["ok"] is False and "restored" in last["line"]


def test_cleanup_keeps_backup_when_restore_fails(tmp_path):
    """되돌리지 못한 파일이 있으면 _update(백업)를 지우지 않는다 — 다음 기동이 다시 시도한다."""
    root, upd = _interrupted_world(tmp_path)
    os.remove(os.path.join(root, "Core", "a.py"))
    os.makedirs(os.path.join(root, "Core", "a.py"))         # 파일 자리에 폴더 — 되돌릴 수 없다
    svc, _, _, _ = _service(tmp_path, None)
    seen, done = _capture()
    try:
        svc.cleanup_leftovers()
    finally:
        done()
    assert os.path.isfile(os.path.join(upd, "backup", "Core", "a.py"))
    assert any(level >= 40 for level, msg in seen)


def test_cleanup_reports_a_restore_already_done_by_the_entry_point(tmp_path):
    """진입점(openmascotai.py)이 패널 import 전에 저널 복원을 먼저 끝냈어도(결과 표식 restored) 패널은 같은 사람 말 알림을
    남기고 정리한다 — 누가 되돌렸든 사용자는 같은 안내를 본다."""
    from Core.manager.update import journal
    root, upd = _interrupted_world(tmp_path)
    assert journal.recover(root).restored == 1                 # 진입점이 먼저 되돌렸다
    svc, _, _, _ = _service(tmp_path, None)
    seen, done = _capture()
    try:
        svc.cleanup_leftovers()
    finally:
        done()
    assert not os.path.isdir(upd) and _read(root, "Core/a.py") == "old-a"
    assert any(level >= 30 and "되돌렸습니다" in msg for level, msg in seen)
    assert "restored" in svc.snapshot()["last_result"]["line"]


def test_cleanup_with_finished_apply_just_removes(tmp_path):
    from Core.manager.update import journal
    root, upd = _interrupted_world(tmp_path)
    journal.write_result(upd, journal.RESULT_OK)
    svc, _, _, _ = _service(tmp_path, None)
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd) and _read(root, "Core/a.py") == "new-a"


def test_start_apply_retries_pending_restore_before_wiping_update_dir(tmp_path, monkeypatch):
    """복원이 안 끝난 백업이 있으면 새 적용이 _update를 지우기 전에 먼저 복원을 다시 해 본다 — 안 되면 시작하지 않는다."""
    root, upd = _interrupted_world(tmp_path)
    os.remove(os.path.join(root, "Core", "a.py"))
    os.makedirs(os.path.join(root, "Core", "a.py"))
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    _newer(monkeypatch, b"x")
    ok, reason = svc.start_apply()
    assert not ok and "되돌리지 못한 파일" in reason
    assert os.path.isfile(os.path.join(upd, "backup", "Core", "a.py"))
    os.rmdir(os.path.join(root, "Core", "a.py"))             # 막던 것이 풀리면
    ok, reason = svc.start_apply()
    assert ok, reason
    assert _read(root, "Core/a.py") == "old-a"


# ── run_job: 훅까지 못 간 실패·취소에서도 phase를 되돌린다 ────────────────────
def _newer(monkeypatch, data, sha_url=""):
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", len(data), sha_url))


def test_run_job_error_resets_phase_to_failed_and_allows_retry(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    _newer(monkeypatch, b"x")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: (_ for _ in ()).throw(OSError("conn reset")))
    assert svc.start_apply()[0]
    svc.run_job()
    st = svc.snapshot()
    assert st["phase"] == "failed" and st["error"] == "OSError" and not staged.is_set()
    # 실패 뒤에는 다시 적용을 시작할 수 있어야 한다 ("downloading"에 갇히지 않는다)
    ok, reason = svc.start_apply()
    assert ok, reason
    assert svc.snapshot()["phase"] == "downloading"


def test_run_job_provider_failure_resets_phase_to_idle(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    _newer(monkeypatch, b"x")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(b"x"))
    assert svc.start_apply()[0]
    svc._pending = None                      # 제공자가 URL을 못 준다 — 잡은 에러 없이 조용히 끝난다
    svc.run_job()
    assert svc.snapshot()["phase"] == "idle" and not staged.is_set()


def test_run_job_cancel_resets_phase_to_idle(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = b"x" * 4096
    _newer(monkeypatch, data)
    def stream(url):
        svc.job.cancel()                     # 수신 루프 첫 청크에서 InterruptedError
        return _Resp(data)
    monkeypatch.setattr(jobs, "http_get_stream", stream)
    assert svc.start_apply()[0]
    svc.run_job()
    assert svc.snapshot()["phase"] == "idle" and svc.snapshot()["error"] is None


def test_staged_phase_survives_run_job(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data)
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    assert svc.start_apply()[0]
    svc.run_job()
    assert staged.is_set() and svc.snapshot()["phase"] == "staged"


# ── 적용 정보 스냅샷: 진행 중 check()가 실패해도 잡은 영향받지 않는다 ────────────
def test_pending_snapshot_survives_later_check_error(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data)
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    assert svc.start_apply()[0]
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(OSError("offline")))
    svc.check()                              # _info는 지워지지만 _pending은 그대로
    assert svc._provider() == "https://e/s.zip"
    svc.run_job()
    assert staged.is_set() and svc.snapshot()["phase"] == "staged"


def test_mark_failed_sets_phase_and_error(tmp_path, monkeypatch):
    svc, bus, _, _ = _service(tmp_path, monkeypatch)
    svc.mark_failed("이벤트 루프 없음")
    st = svc.snapshot()
    assert st["phase"] == "failed" and st["error"] == "이벤트 루프 없음" and st["error_i18n"] is None
    assert ("update_status", st) in bus.events


# ── 스테이징 실패는 잡 상태에도 error로 남는다 ───────────────────────────────
def test_staging_failure_is_reported_on_job(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: "0" * 64 + "  s.zip\n")
    assert svc.start_apply()[0]
    svc.run_job()
    last = svc.job.last
    assert last["done"] is False and last["error"] == "RuntimeError"
    # 상태 줄은 쉬운 사유 한 문장(그 자체가 실패를 말한다) — "상태: 실패 — …"처럼 실패를 두 번 말하지 않는다
    assert last["status_text"] == "상태: 받은 파일이 올바르지 않습니다 — 다시 시도하세요"
    assert last["status_text_i18n"] == {"tpl": "상태: {0}",
                                        "args": [{"tpl": "받은 파일이 올바르지 않습니다 — 다시 시도하세요", "args": []}]}
    assert last["tech"] == "RuntimeError: sha256 불일치"            # 검증 사유 원문은 '▸ 자세히'로
    # 우리 검증 사유는 템플릿째(tech_i18n) 실려 받는 쪽이 번역한다(ui_text.tech_value — 다운로드 잡의 tech와 같은 모양)
    assert last["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["RuntimeError", {"tpl": "sha256 불일치", "args": []}]}


def test_fetch_text_reads_bounded(monkeypatch):
    import urllib.request
    calls = []
    class _R:
        def __enter__(self): return self
        def __exit__(self, *a): return False
        def read(self, n=-1): calls.append(n); return b"abc  s.zip\n" + b"x" * 10000
    monkeypatch.setattr(urllib.request, "urlopen", lambda req, timeout=15.0: _R())
    out = UpdateService._fetch_text("https://e/s.zip.sha256")
    assert calls == [4096] and out.startswith("abc")


# ── 오류 코드·단계(보고서 U11·N3): 웹이 예외 원문 대신 사람 말을 쓰고, 취소가 무시되는 단계에서 [취소]를 끈다 ──
def _raising(exc):
    return lambda url, timeout=5.0: (_ for _ in ()).throw(exc)


def test_check_error_codes_distinguish_no_release_rate_limit_network_and_unknown(tmp_path, monkeypatch):
    """연결 자체가 안 된 것만 network("인터넷 연결을 확인하세요")다. 403·429는 GitHub 호출 한도(rate_limited),
    그 밖의 HTTP 상태는 연결은 된 것이라 unknown(원문은 툴팁) — W1 검토 반영."""
    import urllib.error
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    cases = [
        (urllib.error.HTTPError("https://api", 404, "Not Found", {}, None), "no_release"),   # 릴리스가 아직 없다
        (feed.IncompleteRelease("서버 zip 자산 없음"), "no_release"),                        # 최신 릴리스에 서버 zip이 없다
        (urllib.error.HTTPError("https://api", 403, "rate limit exceeded", {}, None), "rate_limited"),
        (urllib.error.HTTPError("https://api", 429, "Too Many Requests", {}, None), "rate_limited"),
        (urllib.error.HTTPError("https://api", 503, "Service Unavailable", {}, None), "unknown"),
        (urllib.error.URLError("no route to host"), "network"),
        (TimeoutError("timed out"), "network"),
        (ConnectionResetError("reset"), "network"),
        (ValueError("bad json"), "unknown"),
    ]
    for exc, code in cases:
        monkeypatch.setattr(feed, "fetch_latest", _raising(exc))
        st = svc.check()
        assert st["error_code"] == code, f"{type(exc).__name__} → {st['error_code']} (기대 {code})"
        assert st["error"]                           # 원문은 그대로 남긴다(로그 보기·툴팁용)
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 10, ""))
    st = svc.check()
    assert st["error"] is None and st["error_code"] is None


def test_error_codes_are_one_list_shared_with_the_web():
    """서버가 싣는 코드는 ERROR_CODES 한 곳에 있고 코드마다 쉬운 사유(failure_text)가 있다 — 웹 업데이트 탭은 코드별 표 없이 그 사유
    (status.error_text)를 그대로 그린다(탭별 기본 화면 5d — 예전 웹 ERROR_TEXT 표는 지웠다)."""
    import urllib.error
    import httpx
    assert service_mod.ERROR_CODES == ("no_release", "rate_limited", "network", "disk_full", "permission",
                                       "verify_failed", "unknown")
    assert set(service_mod._FAILURE_TEXT) == set(service_mod.ERROR_CODES), "코드마다 쉬운 사유 한 문장"
    req = httpx.Request("GET", "https://e/s.zip")
    samples = [None, ValueError("x"), TimeoutError("t"), feed.IncompleteRelease("r"),
               urllib.error.HTTPError("https://api", 403, "x", {}, None),
               httpx.HTTPStatusError("x", request=req, response=httpx.Response(500, request=req))]
    assert {service_mod.error_code_of(e) for e in samples} <= set(service_mod.ERROR_CODES)


def test_check_reports_size_and_checking_stage(tmp_path, monkeypatch):
    """확인은 checking 단계를 한 번 알리고 원래 단계로 돌아온다. 새 버전이면 zip 용량을 싣는다(확인창 문구용)."""
    svc, bus, _, _ = _service(tmp_path, monkeypatch)
    assert svc.snapshot()["stage"] == "idle" and svc.snapshot()["error_code"] is None
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 4096, ""))
    st = svc.check()
    assert st["size_bytes"] == 4096 and st["stage"] == "idle"
    assert [p["stage"] for t, p in bus.events if t == "update_status"] == ["checking", "idle"]
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.5", "https://e/s.zip", "s.zip", 4096, ""))
    assert svc.check()["size_bytes"] is None            # 새 버전이 아니면 용량도 없다


def test_stage_follows_download_verify_and_staged(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: mf.sha256_bytes(data) + "  s.zip\n")
    assert svc.start_apply()[0]
    assert svc.snapshot()["stage"] == "downloading"
    svc.run_job()
    stages = [p["stage"] for t, p in bus.events if t == "update_status"]
    assert stages.index("downloading") < stages.index("verifying") < stages.index("staged")
    assert svc.snapshot()["stage"] == "staged" and staged.is_set()


def test_verify_failure_is_coded_verify_failed(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: "0" * 64 + "  s.zip\n")
    assert svc.start_apply()[0]
    svc.run_job()
    st = svc.snapshot()
    assert st["phase"] == "failed" and st["stage"] == "failed" and st["error_code"] == "verify_failed"


def test_sidecar_network_failure_is_coded_network(tmp_path, monkeypatch):
    """검증 단계라도 사이드카를 못 받은 것은 연결 문제다 — verify_failed로 뭉뚱그리지 않는다."""
    import urllib.error
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: (_ for _ in ()).throw(urllib.error.URLError("down")))
    assert svc.start_apply()[0]
    svc.run_job()
    assert svc.snapshot()["error_code"] == "network"


@pytest.mark.parametrize("status", [404, 403, 500])
def test_sidecar_http_error_after_download_is_verify_failed(tmp_path, monkeypatch, status):
    """받은 뒤 사이드카(.sha256)가 HTTP 오류로 안 오면 검증을 못 한 것이다 — 404를 no_release("릴리스가 없다")로,
    403을 rate_limited로 보이면 안 된다. 받은 뒤에는 연결 자체 실패(network)만 따로 둔다(W1 검토 반영)."""
    import urllib.error
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    err = urllib.error.HTTPError("https://e/s.zip.sha256", status, "x", {}, None)
    monkeypatch.setattr(svc, "_fetch_text", lambda url: (_ for _ in ()).throw(err))
    assert svc.start_apply()[0]
    svc.run_job()
    st = svc.snapshot()
    assert st["phase"] == "failed" and st["error_code"] == "verify_failed"


def test_download_http_status_is_coded_by_status(tmp_path, monkeypatch):
    """zip을 받는 중의 HTTP 상태 오류(httpx)는 상태로 가른다 — 404는 no_release, 403은 rate_limited(연결 문제가 아니다)."""
    import httpx
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    for status, code in ((404, "no_release"), (403, "rate_limited"), (502, "unknown")):
        _newer(monkeypatch, b"x")
        req = httpx.Request("GET", "https://e/s.zip")
        err = httpx.HTTPStatusError("x", request=req, response=httpx.Response(status, request=req))
        monkeypatch.setattr(jobs, "http_get_stream", lambda url, err=err: (_ for _ in ()).throw(err))
        assert svc.start_apply()[0]
        svc.run_job()
        assert svc.snapshot()["error_code"] == code, f"HTTP {status}"


def test_start_apply_refuses_in_every_busy_phase_from_one_list(tmp_path, monkeypatch):
    """진행 중 판정은 BUSY_PHASES 한 곳을 본다(W1 검토 반영 — start_apply가 같은 값을 따로 적어 두고 있었다)."""
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(feed, "fetch_latest", _raising(OSError("offline")))   # 거부되지 않으면 check()로 간다 — 네트워크 금지
    monkeypatch.setattr(service_mod, "BUSY_PHASES", service_mod.BUSY_PHASES + ("probe",))
    for phase in service_mod.BUSY_PHASES:
        svc.status["phase"] = phase
        ok, reason = svc.start_apply()
        assert not ok and "이미 업데이트를 진행하고 있습니다" in reason, phase


def test_download_failure_is_coded_from_the_exception(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    _newer(monkeypatch, b"x")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: (_ for _ in ()).throw(ConnectionResetError("reset")))
    assert svc.start_apply()[0]
    svc.run_job()
    st = svc.snapshot()
    assert st["phase"] == "failed" and st["stage"] == "failed" and st["error_code"] == "network"
    # 원인이 연결이 아닌 실패는 unknown(원문은 error에 남는다)
    _newer(monkeypatch, b"x")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: (_ for _ in ()).throw(ValueError("odd")))
    assert svc.start_apply()[0]
    svc.run_job()
    assert svc.snapshot()["error_code"] == "unknown"


def test_download_error_codes_map_onto_update_codes():
    """다운로드 잡의 사람 말 코드(DownloadError)는 업데이트 탭 코드 목록(ERROR_CODES) 안으로 옮긴다 — 공간 부족·권한은
    그 코드 그대로(웹 W2 — S4 후속: unknown으로 보이던 것을 제 문구로), 나머지 모르는 코드는 unknown."""
    from Core.manager.download_http import DownloadError, IncompleteDownload
    assert service_mod.error_code_of(IncompleteDownload("cut")) == "network"
    assert service_mod.error_code_of(DownloadError("timeout")) == "network"
    assert service_mod.error_code_of(DownloadError("verify_failed")) == "verify_failed"
    assert service_mod.error_code_of(DownloadError("not_found")) == "no_release"
    assert service_mod.error_code_of(DownloadError("disk_full")) == "disk_full"
    assert service_mod.error_code_of(DownloadError("permission")) == "permission"
    assert service_mod.error_code_of(DownloadError("unknown")) == "unknown"


def test_os_errors_while_unpacking_are_coded_disk_full_or_permission():
    """풀기·쓰기 중 OSError도 다운로드 잡과 같은 판정으로 공간 부족·권한을 가른다 — 그 밖의 OSError는 unknown."""
    import errno
    assert service_mod.error_code_of(OSError(errno.ENOSPC, "No space left on device")) == "disk_full"
    assert service_mod.error_code_of(PermissionError(errno.EACCES, "Access is denied")) == "permission"
    assert service_mod.error_code_of(OSError(errno.EIO, "I/O error")) == "unknown"


def test_unpack_out_of_space_after_download_is_coded_disk_full(tmp_path, monkeypatch):
    """받은 뒤 풀다가 공간이 모자라면 verify_failed가 아니라 disk_full — 웹이 "저장 공간 부족"으로 알린다."""
    import errno
    svc, _, _, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "x"})
    _newer(monkeypatch, data)
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))

    def full(*a, **kw):
        raise OSError(errno.ENOSPC, "No space left on device")

    monkeypatch.setattr(svc, "_extract", full)
    assert svc.start_apply()[0]
    svc.run_job()
    st = svc.snapshot()
    assert st["phase"] == "failed" and st["error_code"] == "disk_full" and not staged.is_set()


def test_check_failure_text_speaks_per_code():
    """확인 실패 로그 문장 — 코드별 사람 말, 모르는 코드는 원문을 괄호로(기동 점검·[최신 버전 확인] 라우트 공용)."""
    assert "아직 받을 수 있는 서버 릴리스가 없습니다" == service_mod.check_failure_text(
        {"error": "HTTPError: HTTP Error 404: Not Found", "error_code": "no_release"})
    assert "GitHub" in service_mod.check_failure_text({"error": "x", "error_code": "network"})
    assert "(ValueError: odd)" in service_mod.check_failure_text({"error": "ValueError: odd", "error_code": "unknown"})


def test_check_carries_release_notes_url_and_clears_it_on_failure(tmp_path, monkeypatch):
    """확인 결과에 릴리스 페이지(notes_url)를 싣는다 — 웹 "변경 내용 보기" 링크(조사 A8 #14). 실패하면 지운다."""
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    page = "https://github.com/MelissaJSM/OpenMascotAI/releases/tag/v1.2.6"
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo(
        "v1.2.6", "https://e/s.zip", "s.zip", 10, "", page))
    assert svc.check()["notes_url"] == page
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(OSError("offline")))
    assert svc.check()["notes_url"] is None


# ── 받은 뒤의 취소(보고서 D12): 검증 단계 사이마다 취소를 보고, 준비 완료(staged) 뒤에는 취소를 받지 않는다 ──
def _cancel_during(monkeypatch, svc, target, name):
    """target.name을 '원래 동작 전에 사용자 취소가 들어온다'로 바꾼다(검증 도중 [취소] 클릭 흉내)."""
    original = getattr(target, name)

    def wrapped(*a, **kw):
        svc.job.cancel()
        return original(*a, **kw)

    monkeypatch.setattr(target, name, wrapped)


@pytest.mark.parametrize("step", ["_fetch_text", "_extract", "verify_stage"])
def test_cancel_during_verification_stops_before_staged(tmp_path, monkeypatch, step):
    """검증(sha256 → 해제 → 매니페스트) 중 [취소]는 다음 단계 경계에서 멈춘다 — 서버를 멈추고 적용하는 데까지 가지 않는다."""
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: mf.sha256_bytes(data) + "  s.zip\n")
    target = {"_fetch_text": svc, "_extract": svc, "verify_stage": mf}[step]
    _cancel_during(monkeypatch, svc, target, step)
    assert svc.start_apply()[0]
    svc.run_job()

    st = svc.snapshot()
    assert not staged.is_set()
    assert st["phase"] == "idle" and st["stage"] == "idle" and st["error"] is None and st["error_code"] is None
    assert not os.path.exists(svc.stage_dir) and glob.glob(os.path.join(str(tmp_path), "_update", "*.zip")) == []
    assert "취소" in svc.job.last["status_text"] and svc.job.last["done"] is False
    # 취소 뒤에는 다시 시작할 수 있다
    assert svc.start_apply()[0]


def test_update_job_accepts_cancel_until_staged_only(tmp_path, monkeypatch):
    """받는 중·검증 중에는 취소를 받고, 준비 완료(staged)·적용 중에는 받지 않는다 — 웹 [취소]도 그 단계에서 꺼진다(N3)."""
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    for phase, ok in (("downloading", True), ("staged", False), ("applying", False)):
        svc.status["phase"] = phase
        assert svc.job.cancellable() is ok, phase


def test_launch_applier_sets_applying_stage_and_failure_is_unknown(tmp_path, monkeypatch):
    svc, bus, _, _ = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(service_mod.subprocess, "Popen", lambda *a, **kw: None)
    assert svc.launch_applier() is True
    assert svc.snapshot()["phase"] == "applying" and svc.snapshot()["stage"] == "applying"

    def boom(*a, **kw):
        raise OSError("cannot spawn")
    monkeypatch.setattr(service_mod.subprocess, "Popen", boom)
    assert svc.launch_applier() is False
    st = svc.snapshot()
    assert st["stage"] == "failed" and st["error_code"] == "unknown"
    svc.mark_failed("이벤트 루프 없음")
    assert svc.snapshot()["error_code"] == "unknown"


def test_failure_text_covers_every_error_code():
    """실패 코드마다 기본 화면용 쉬운 사유가 있다(스펙 2026-10-13 control-panel-ui §6-2) — 표에 없는 코드는 unknown."""
    for code in service_mod.ERROR_CODES:
        assert service_mod.failure_text(code) is service_mod._FAILURE_TEXT[code]
    assert service_mod.failure_text("zzz") is service_mod._FAILURE_TEXT["unknown"]
    assert service_mod.failure_text(None) is service_mod._FAILURE_TEXT["unknown"]


def test_failed_check_carries_the_plain_failure_text(tmp_path, monkeypatch):
    """확인 실패 상태에는 오류 코드의 쉬운 사유(error_text + error_text_i18n)도 싣는다 — 웹 업데이트 탭의 '최신 버전' 줄이 그리는
    글(스펙 2026-10-13 control-panel-ui §4-8 — 탭별 기본 화면 5d). 확인이 성공하면 지운다."""
    svc, bus, _, _ = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(feed, "fetch_latest", _raising(ConnectionResetError("reset")))
    st = svc.check()
    network = "인터넷에 연결하지 못했습니다 — 연결을 확인하세요"
    assert st["error_code"] == "network" and st["error_text"] == network and type(st["error_text"]) is str
    assert st["error_text_i18n"] == {"tpl": network, "args": []}
    assert ("update_status", st) in bus.events                     # 발행 페이로드(/api/state·WS update_status)에도
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.5", "https://e/s.zip", "s.zip", 10, ""))
    st = svc.check()
    assert st["error_code"] is None and st["error_text"] is None and st["error_text_i18n"] is None


def test_status_error_and_tech_keep_only_the_http_status(tmp_path, monkeypatch):
    """status.error(웹 툴팁)와 잡의 tech('▸ 자세히')는 예외 원문이되 HTTP 오류는 상태 번호만 — 메시지에 든 서명 붙은 다운로드
    주소가 화면에 새지 않게(ui_text.exc_tech). 확인 실패와 받은 뒤 검증 실패 둘 다 본다."""
    import httpx
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    url = "https://objects.githubusercontent.com/a.zip?X-Amz-Signature=secret"
    req = httpx.Request("GET", url)
    err = httpx.HTTPStatusError(f"Client error '404 Not Found' for url '{url}'", request=req,
                                response=httpx.Response(404, request=req))
    monkeypatch.setattr(feed, "fetch_latest", _raising(err))
    st = svc.check()
    assert st["error_code"] == "no_release" and st["error"] == "HTTP 404" and st["error_i18n"] is None

    data = _zip_of_stage({"openmascotai.py": "new"})
    _newer(monkeypatch, data, sha_url="https://e/s.zip.sha256")
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: (_ for _ in ()).throw(err))
    assert svc.start_apply()[0]
    svc.run_job()
    st = svc.snapshot()
    assert st["error_code"] == "verify_failed" and st["error"] == "HTTP 404"
    assert svc.job.last["tech"] == "HTTP 404" and svc.job.last["tech_i18n"] is None
