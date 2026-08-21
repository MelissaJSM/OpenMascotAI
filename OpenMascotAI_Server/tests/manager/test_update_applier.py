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


def test_lock_pid_helper(world):
    root, stage = world
    assert lock_pid(root) is None
    lock_path = os.path.join(root, "_update", LOCK_NAME)
    os.makedirs(os.path.dirname(lock_path), exist_ok=True)
    with open(lock_path, "w", encoding="utf-8") as f:
        f.write("777")
    assert lock_pid(root) == 777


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
