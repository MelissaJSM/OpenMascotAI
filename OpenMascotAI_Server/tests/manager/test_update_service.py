# Core/manager/update/service.py — 확인(check)·적용 오케스트레이션(다운로드→sha256→stage 검증→on_staged)·잔재 정리.
import glob
import io
import json
import os
import threading
import zipfile

import pytest

import Core.manager.download_jobs as jobs
from Core.manager.update import feed, manifest as mf
from Core.manager.update.service import UpdateService, KEY


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, t, p): self.events.append((t, p))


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


def test_start_apply_refuses_while_busy_or_not_newer(tmp_path, monkeypatch):
    svc, bus, dl, _ = _service(tmp_path, monkeypatch, current="1.2.6")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 1, ""))
    svc.check()
    ok, reason = svc.start_apply()
    assert not ok and "최신" in reason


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
    assert not ok and "적용기" in reason
    # pid가 죽었으면(또는 파일 손상) 잔재로 취급해 기존대로 지운다
    from Core.manager.update import applier
    monkeypatch.setattr(applier, "pid_alive", lambda pid: False)
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)
    os.makedirs(upd)
    with open(lock, "w", encoding="utf-8") as f: f.write("garbage")
    monkeypatch.undo()
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)
