# Core/manager/update/applier.py — 적용기: 대기·백업·적용·삭제·pip·재기동·롤백. 실제 파일, 주입된 프로세스 호출.
import json
import os
import subprocess
import sys

import pytest

from Core.manager.update import manifest as mf
from Core.manager.update.applier import LOCK_NAME, Applier, lock_pid


def _w(root, rel, text):
    p = os.path.join(root, *rel.split("/")); os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f: f.write(text)


def _r(root, rel):
    p = os.path.join(root, *rel.split("/"))
    return open(p, encoding="utf-8").read() if os.path.isfile(p) else None


@pytest.fixture
def world(tmp_path):
    root = str(tmp_path / "server"); stage = str(tmp_path / "server" / "_update" / "stage")
    # 구 설치본(매니페스트 있음)
    for rel, t in {"openmascotai.py": "old-main", "Core/a.py": "old-a", "Core/gone.py": "gone",
                   "Ui/web/js/main.js": "old-js", "requirements.txt": "fastapi==1\n",
                   "data/lucia.db": "USER-DB", "config.json": "USER-CFG", "Lib/x.bin": "USER-LIB",
                   "Core/__pycache__/a.cpython-311.pyc": "pyc"}.items():
        _w(root, rel, t)
    old = mf.build(root, ["openmascotai.py", "Core/a.py", "Core/gone.py", "Ui/web/js/main.js", "requirements.txt"], "1.2.5")
    mf.save(os.path.join(root, mf.MANIFEST_NAME), old)
    # 새 버전(stage)
    for rel, t in {"openmascotai.py": "new-main", "Core/a.py": "new-a", "Core/new.py": "new-n",
                   "Ui/web/js/main.js": "new-js", "requirements.txt": "fastapi==1\n",
                   "scripts/apply_update.py": "applier", "data/lucia.db": "ZIP-SHOULD-NOT-WIN"}.items():
        _w(stage, rel, t)
    new = mf.build(stage, ["openmascotai.py", "Core/a.py", "Core/new.py", "Ui/web/js/main.js",
                           "requirements.txt", "scripts/apply_update.py"], "1.2.6")
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), new)
    return root, stage


def _applier(root, stage, **kw):
    log = []
    calls = {"run": [], "spawn": [], "waited": []}
    user_run = kw.get("run")

    def run(cmd, on_line):
        calls["run"].append(cmd)                  # 커스텀 run을 넘겨도 호출 횟수는 항상 기록
        return user_run(cmd, on_line) if user_run else 0

    a = Applier(root, stage, log.append,
                run=run,
                spawn=kw.get("spawn", lambda cmd, cwd: calls["spawn"].append((cmd, cwd)) or True),
                pid_alive=kw.get("pid_alive", lambda pid: calls["waited"].append(pid) and False),
                sleep=lambda s: None, exit_timeout=1.0)
    return a, log, calls


def test_run_all_applies_deletes_keeps_user_data_and_relaunches(world):
    root, stage = world
    a, log, calls = _applier(root, stage)
    assert a.run_all(old_pid=4242, python_exe="PY") == 0
    assert _r(root, "openmascotai.py") == "new-main" and _r(root, "Core/a.py") == "new-a"
    assert _r(root, "Core/new.py") == "new-n" and _r(root, "Ui/web/js/main.js") == "new-js"
    assert _r(root, "Core/gone.py") is None, "이전 매니페스트에만 있던 파일은 삭제"
    assert _r(root, "data/lucia.db") == "USER-DB" and _r(root, "config.json") == "USER-CFG" and _r(root, "Lib/x.bin") == "USER-LIB"
    assert not os.path.isdir(os.path.join(root, "Core", "__pycache__")), "__pycache__ 정리"
    assert mf.load(os.path.join(root, mf.MANIFEST_NAME))["version"] == "1.2.6"
    assert calls["run"] == [], "requirements 동일 → pip 안 돎"
    assert calls["spawn"] and calls["spawn"][0][0][:2] == ["PY", os.path.join(root, "openmascotai.py")] and calls["spawn"][0][1] == root
    assert not os.path.isdir(os.path.join(root, "_update", "backup"))
    assert any("apply ok" in l for l in log)


def test_run_all_runs_pip_when_requirements_changed(world):
    root, stage = world
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            rp = os.path.join(stage, "requirements.txt")   # 실파일 기준(Windows 텍스트 모드는 \r\n으로 쓴다)
            f["sha256"] = mf.sha256_file(rp); f["size"] = os.path.getsize(rp)
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 0
    assert calls["run"] == [["PY", "-m", "pip", "install", "-r", os.path.join(root, "requirements.txt")]]


def test_run_all_rolls_back_when_pip_fails(world):
    root, stage = world
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            rp = os.path.join(stage, "requirements.txt")   # 실파일 기준(Windows 텍스트 모드는 \r\n으로 쓴다)
            f["sha256"] = mf.sha256_file(rp); f["size"] = os.path.getsize(rp)
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    a, log, calls = _applier(root, stage, run=lambda cmd, on_line: 1)
    assert a.run_all(4242, "PY") == 1
    assert _r(root, "openmascotai.py") == "old-main" and _r(root, "Core/a.py") == "old-a"
    assert _r(root, "Core/new.py") is None and _r(root, "Core/gone.py") == "gone"
    assert _r(root, "requirements.txt") == "fastapi==1\n"
    assert mf.load(os.path.join(root, mf.MANIFEST_NAME))["version"] == "1.2.5"
    assert calls["spawn"], "구 버전 재기동"
    assert any("rolled back" in l for l in log)
    assert any("pip 실패" in l for l in log), "부분 업그레이드 힌트가 남아야 함"
    assert len(calls["run"]) == 2, "실패한 첫 시도 + 롤백 후 구 requirements로 최선의 재설치 1회"


def test_run_all_aborts_when_old_process_never_exits(world):
    root, stage = world
    a, log, calls = _applier(root, stage, pid_alive=lambda pid: True)
    assert a.run_all(1, "PY") == 1
    assert _r(root, "openmascotai.py") == "old-main" and calls["spawn"] == []


def test_run_all_returns_2_when_relaunch_fails(world):
    root, stage = world
    a, log, calls = _applier(root, stage, spawn=lambda cmd, cwd: False)
    assert a.run_all(4242, "PY") == 2
    assert _r(root, "openmascotai.py") == "new-main"


def test_run_all_refuses_bad_stage(world):
    root, stage = world
    os.remove(os.path.join(stage, mf.MANIFEST_NAME))
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 1 and _r(root, "openmascotai.py") == "old-main"


def test_first_install_without_old_manifest_deletes_nothing(world):
    root, stage = world
    os.remove(os.path.join(root, mf.MANIFEST_NAME))
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 0
    assert _r(root, "Core/gone.py") == "gone"


def test_run_all_writes_and_removes_lock(world):
    root, stage = world
    lock_path = os.path.join(root, "_update", LOCK_NAME)
    seen = {"checked": False}

    def pid_alive(pid):
        if not seen["checked"]:
            assert os.path.isfile(lock_path), "old_pid 대기가 시작되기 전에 잠금부터 써야 함"
            with open(lock_path, encoding="utf-8") as f:
                assert f.read().strip() == str(os.getpid())
            seen["checked"] = True
        return False

    a, log, calls = _applier(root, stage, pid_alive=pid_alive)
    assert a.run_all(old_pid=4242, python_exe="PY") == 0
    assert seen["checked"], "pid_alive가 최소 한 번은 불려야 잠금 확인이 성립"
    assert not os.path.isfile(lock_path), "끝나면 잠금 파일은 지워져야 함"


def test_run_all_aborts_when_other_applier_alive(world):
    root, stage = world
    lock_path = os.path.join(root, "_update", LOCK_NAME)
    os.makedirs(os.path.dirname(lock_path), exist_ok=True)
    with open(lock_path, "w", encoding="utf-8") as f:
        f.write("12345")
    a, log, calls = _applier(root, stage, pid_alive=lambda pid: pid == 12345)
    assert a.run_all(4242, "PY") == 1
    assert _r(root, "openmascotai.py") == "old-main", "아무것도 손대지 않아야 함"
    assert calls["spawn"] == []
    with open(lock_path, encoding="utf-8") as f:
        assert f.read().strip() == "12345", "다른 적용기의 잠금은 그대로 둔다"
    assert any("다른 적용기가 실행 중" in l for l in log)


def test_run_all_ignores_a_lock_whose_pid_was_reused(world, monkeypatch):
    """복구가 실패해 _update/apply.lock이 남은 채 재부팅되면 그 pid를 다른 프로그램이 받을 수 있다 — 살아 있어도 잠금
    파일보다 늦게 시작한 프로세스면 적용기가 아니다(서비스·진입점과 같은 공용 헬퍼 pid_started_after). 적용을 거부하지 않는다."""
    import Core.runtime.process_utils as process_utils
    root, stage = world
    lock_path = os.path.join(root, "_update", LOCK_NAME)
    os.makedirs(os.path.dirname(lock_path), exist_ok=True)
    with open(lock_path, "w", encoding="utf-8") as f:
        f.write("12345")
    os.utime(lock_path, (1_000_000, 1_000_000))
    asked = []
    monkeypatch.setattr(process_utils, "pid_started_after",
                        lambda pid, since: asked.append((pid, since)) or pid == 12345)
    a, log, calls = _applier(root, stage, pid_alive=lambda pid: pid == 12345)
    assert a.run_all(4242, "PY") == 0
    assert asked == [(12345, 1_000_000)]
    assert _r(root, "openmascotai.py") == "new-main"
    assert not any("다른 적용기가 실행 중" in l for l in log)


def test_lock_pid_helper(world):
    root, stage = world
    assert lock_pid(root) is None
    lock_path = os.path.join(root, "_update", LOCK_NAME)
    os.makedirs(os.path.dirname(lock_path), exist_ok=True)
    with open(lock_path, "w", encoding="utf-8") as f:
        f.write("777")
    assert lock_pid(root) == 777


# ── 적용 저널·결과 표식(보고서 D10) ─────────────────────────────────────────────
def _upd(root):
    return os.path.join(root, "_update")


def test_journal_is_written_before_the_first_overwrite(world):
    """덮어쓰기를 시작하기 전에 저널(버전·대상 목록·단계)이 디스크에 있어야 한다 — 그래야 중간에 끊겨도 되돌릴 수 있다."""
    from Core.manager.update import journal
    root, stage = world
    seen = {}
    real_write = Applier._write_file

    def spy(self, rel, src):
        if "journal" not in seen:
            seen["journal"] = journal.read_journal(_upd(root))
        return real_write(self, rel, src)

    a, log, calls = _applier(root, stage)
    a._write_file = spy.__get__(a)
    assert a.run_all(4242, "PY") == 0
    j = seen["journal"]
    assert j["version"] == "1.2.6" and j["stage"] == "files"
    by_path = {t["path"]: t for t in j["targets"]}
    assert by_path["openmascotai.py"] == {"path": "openmascotai.py", "op": "write", "existed": True}
    assert by_path["Core/new.py"]["existed"] is False
    assert by_path["Core/gone.py"] == {"path": "Core/gone.py", "op": "delete", "existed": True}
    assert by_path[mf.MANIFEST_NAME]["op"] == "write"
    assert "data/lucia.db" not in by_path            # 불가침 경로는 대상이 아니다


@pytest.fixture
def boot_world(tmp_path):
    """부트스트랩 순서용 설치본 — 진입점·복원 모듈과 패키지 __init__(진입점이 복원 전에 지나는 Core.runtime 포함)이 바뀌고,
    새 모듈을 가져오는 파일이 그 모듈보다 이름이 앞선다."""
    root = str(tmp_path / "server"); stage = str(tmp_path / "server" / "_update" / "stage")
    old = {"openmascotai.py": "old-main", "Core/a.py": "old-a", "Core/manager/__init__.py": "# old pkg",
           "Core/manager/app.py": "import old", "Core/manager/routes/__init__.py": "from . import db",
           "Core/manager/update/manifest.py": "old-manifest", "Core/runtime/__init__.py": "# old runtime",
           "Core/z/__init__.py": "# same"}
    for rel, text in old.items():
        _w(root, rel, text)
    mf.save(os.path.join(root, mf.MANIFEST_NAME), mf.build(root, list(old), "1.2.5"))
    new = {"openmascotai.py": "new-main", "Core/a.py": "new-a", "Core/manager/__init__.py": "# new pkg",
           "Core/manager/app.py": "import diag_log", "Core/manager/diag_log.py": "new-module",
           "Core/manager/routes/__init__.py": "from . import maintenance",
           "Core/manager/routes/maintenance.py": "new-route", "Core/manager/update/journal.py": "new-journal",
           "Core/manager/update/manifest.py": "new-manifest", "Core/runtime/__init__.py": "from . import fresh",
           "Core/runtime/fresh.py": "new-runtime-module", "Core/z/__init__.py": "# same",
           "scripts/apply_update.py": "applier"}
    for rel, text in new.items():
        _w(stage, rel, text)
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), mf.build(stage, list(new), "1.2.6"))
    return root, stage


def test_bootstrap_files_are_written_first_and_recorded(boot_world):
    """매니페스트(경로 이름) 순서로 쓰면 새 모듈을 가져오는 파일이 그 모듈보다 먼저 덮여, 그 사이에 끊긴 설치본은 import가 안 돼
    복원할 기회가 없다 — 진입점(openmascotai.py)·복원 모듈(manifest·journal)만 먼저 쓰고 순서를 저널에 남긴다.
    패키지 __init__.py는 내용이 바뀌어도 앞당기지 않는다 — 진입점이 복원 전에 지나는 Core.runtime의 __init__이 새 모듈을
    가져오게 바뀐 경우 앞당기면, 그 모듈을 쓸 때까지(업데이트 거의 내내) 진입점이 복원 전에 죽는다."""
    from Core.manager.update import journal
    root, stage = boot_world
    order, seen = [], {}
    real_write = Applier._write_file

    def spy(self, rel, src):
        if not seen:
            seen["journal"] = journal.read_journal(_upd(root))
        order.append(rel)
        return real_write(self, rel, src)

    a, log, calls = _applier(root, stage)
    a._write_file = spy.__get__(a)
    assert a.run_all(4242, "PY") == 0
    boot = ["openmascotai.py", "Core/manager/update/manifest.py", "Core/manager/update/journal.py"]
    assert order[:len(boot)] == boot
    assert order[len(boot):-1] == [r for r in sorted(order[:-1]) if r not in boot]   # 나머지(__init__.py 포함)는 매니페스트 순서
    assert order.index("Core/runtime/fresh.py") == order.index("Core/runtime/__init__.py") + 1   # 가져오는 모듈 바로 앞
    assert order[-1] == mf.MANIFEST_NAME
    j = seen["journal"]
    assert j["bootstrap"] == boot
    assert [t["path"] for t in j["targets"] if t["op"] == "write"] == order    # 저널 대상 = 쓰는 순서


def test_success_writes_ok_result_then_drops_backup(world):
    from Core.manager.update import journal
    root, stage = world
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 0
    assert journal.read_result(_upd(root))["result"] == "ok"
    assert not os.path.isdir(os.path.join(_upd(root), "backup"))


def test_rollback_writes_rolled_back_result(world):
    from Core.manager.update import journal
    root, stage = world
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            rp = os.path.join(stage, "requirements.txt")
            f["sha256"] = mf.sha256_file(rp); f["size"] = os.path.getsize(rp)
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    a, log, calls = _applier(root, stage, run=lambda cmd, on_line: 1)
    assert a.run_all(4242, "PY") == 1
    assert journal.read_result(_upd(root))["result"] == "rolled_back"
    assert not os.path.isdir(os.path.join(_upd(root), "backup"))


def test_incomplete_rollback_keeps_backup_and_leaves_no_result(world, monkeypatch):
    """같은 프로세스 롤백이 일부 실패하면 결과 표식을 남기지 않고 백업을 지킨다 — 다음 기동이 저널로 다시 되돌린다."""
    from Core.manager.update import journal
    import Core.manager.update.applier as applier_mod
    root, stage = world
    a, log, calls = _applier(root, stage, run=lambda cmd, on_line: 1)
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            rp = os.path.join(stage, "requirements.txt")
            f["sha256"] = mf.sha256_file(rp); f["size"] = os.path.getsize(rp)
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    real_copy2 = applier_mod.shutil.copy2

    def flaky_copy2(src, dst, *args, **kw):
        if os.path.normcase(dst) == os.path.normcase(os.path.join(root, "Core", "a.py")):
            raise PermissionError(13, "locked", dst)      # 롤백 중 이 파일만 잠겨 있다
        return real_copy2(src, dst, *args, **kw)

    monkeypatch.setattr(applier_mod.shutil, "copy2", flaky_copy2)
    assert a.run_all(4242, "PY") == 1
    assert journal.read_result(_upd(root)) is None
    assert os.path.isfile(os.path.join(_upd(root), "backup", "Core", "a.py"))
    assert any("backup kept" in l for l in log)


def test_interrupted_apply_is_restored_from_the_journal(world):
    """적용기 창을 닫거나 전원이 끊긴 것처럼 도중에 멈추면 신·구 파일이 섞이지만, 저널로 백업에서 되돌릴 수 있다."""
    from Core.manager.update import journal
    root, stage = world
    real_write = Applier._write_file
    count = {"n": 0}

    def killed_on_third(self, rel, src):
        count["n"] += 1
        if count["n"] == 3:
            raise KeyboardInterrupt("console closed")      # Exception이 아니라 run_all의 롤백을 타지 않는다
        return real_write(self, rel, src)

    a, log, calls = _applier(root, stage)
    a._write_file = killed_on_third.__get__(a)
    with pytest.raises(KeyboardInterrupt):
        a.run_all(4242, "PY")

    assert journal.read_result(_upd(root)) is None and journal.pending(_upd(root))
    rec = journal.recover(root, _upd(root))
    assert rec.failed == []
    assert _r(root, "openmascotai.py") == "old-main" and _r(root, "Core/a.py") == "old-a"
    assert _r(root, "Core/new.py") is None and _r(root, "Core/gone.py") == "gone"
    assert _r(root, "data/lucia.db") == "USER-DB"


def test_journal_marks_pip_stage(world):
    """pip 단계에서 끊긴 경우를 구분할 수 있게 저널 단계를 pip로 바꾼 뒤 pip를 돌린다."""
    from Core.manager.update import journal
    root, stage = world
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            rp = os.path.join(stage, "requirements.txt")
            f["sha256"] = mf.sha256_file(rp); f["size"] = os.path.getsize(rp)
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    seen = []
    a, log, calls = _applier(root, stage, run=lambda cmd, on_line: seen.append(journal.read_journal(_upd(root))["stage"]) or 0)
    assert a.run_all(4242, "PY") == 0
    assert seen == ["pip"]


def test_backup_copies_leave_no_partial_files(world):
    root, stage = world
    a, log, calls = _applier(root, stage, run=lambda cmd, on_line: 1)
    _w(stage, "requirements.txt", "fastapi==2\n")
    a._backup_file("Core/a.py", os.path.join(root, "Core", "a.py"))
    names = os.listdir(os.path.join(root, "_update", "backup", "Core"))
    assert names == ["a.py"]


def test_applier_is_stdlib_only():
    """적용기는 새 requirements가 설치되기 전에 돌아가므로 표준 라이브러리만 import해야 한다."""
    server_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    code = (
        "import sys, Core.manager.update.applier\n"
        "bad = [m for m in sys.modules if m.split('.')[0] in "
        "('fastapi', 'uvicorn', 'httpx', 'requests', 'starlette')]\n"
        "print(bad)\n"
    )
    result = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, cwd=server_root)
    assert result.stdout.strip() == "[]", f"stdout={result.stdout!r} stderr={result.stderr!r}"
