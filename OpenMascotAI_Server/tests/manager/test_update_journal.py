# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_update_journal.py
# Core/manager/update/journal.py — 업데이트 적용 저널·결과 표식·중단 복구(보고서 D10).
# 적용기가 덮어쓰기 전에 저널을 쓰고, 다음 기동의 정리가 결과 표식 없는 저널을 보면 백업에서 되돌린다.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os

import pytest

from Core.manager.update import journal


def _w(root, rel, text):
    p = os.path.join(root, *rel.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f:
        f.write(text)


def _r(root, rel):
    p = os.path.join(root, *rel.split("/"))
    return open(p, encoding="utf-8").read() if os.path.isfile(p) else None


def _world(tmp_path):
    root = str(tmp_path / "server")
    upd = os.path.join(root, "_update")
    backup = os.path.join(upd, journal.BACKUP_DIR)
    os.makedirs(backup)
    return root, upd, backup


def test_journal_and_result_roundtrip(tmp_path):
    root, upd, _ = _world(tmp_path)
    targets = [{"path": "openmascotai.py", "op": "write", "existed": True},
               {"path": "Core/a.py", "op": "write", "existed": True}]
    journal.write_journal(upd, "1.2.6", targets, stage="files", bootstrap=["openmascotai.py"])
    assert journal.read_journal(upd) == {"version": "1.2.6", "stage": "files", "targets": targets,
                                         "bootstrap": ["openmascotai.py"]}
    journal.set_stage(upd, "pip")
    assert journal.read_journal(upd)["stage"] == "pip"
    assert journal.read_result(upd) is None and journal.pending(upd) is True
    journal.write_result(upd, journal.RESULT_OK)
    assert journal.read_result(upd)["result"] == "ok" and journal.pending(upd) is False
    assert not [n for n in os.listdir(upd) if n.endswith(".tmp")]       # 원자 쓰기 — 임시 파일이 남지 않는다


def test_broken_journal_reads_as_missing(tmp_path):
    root, upd, _ = _world(tmp_path)
    with open(os.path.join(upd, journal.JOURNAL_NAME), "w", encoding="utf-8") as f:
        f.write("{not json")
    assert journal.read_journal(upd) is None


def test_recover_restores_written_deleted_and_new_files(tmp_path):
    """저널 기준 복원 — 덮어쓴 파일·지운 파일은 백업에서 되돌리고, 새로 생긴 파일은 지우고, 아직 손대지 않은 파일은 그대로."""
    root, upd, backup = _world(tmp_path)
    _w(root, "Core/a.py", "new-a")            # 덮어쓴 파일(백업 있음)
    _w(backup, "Core/a.py", "old-a")
    _w(root, "Core/new.py", "new-n")          # 새 버전에서 생긴 파일
    _w(backup, "Core/gone.py", "gone")        # 지운 파일(백업 있음, 루트에 없음)
    _w(root, "Ui/main.js", "old-js")          # 아직 처리 전(백업 없음) — 그대로 둔다
    journal.write_journal(upd, "1.2.6", [
        {"path": "Core/a.py", "op": "write", "existed": True},
        {"path": "Core/new.py", "op": "write", "existed": False},
        {"path": "Core/gone.py", "op": "delete", "existed": True},
        {"path": "Ui/main.js", "op": "write", "existed": True},
    ], stage="files")

    rec = journal.recover(root, upd)

    assert rec is not None and rec.failed == [] and rec.restored == 2 and rec.removed == 1
    assert _r(root, "Core/a.py") == "old-a" and _r(root, "Core/gone.py") == "gone"
    assert _r(root, "Core/new.py") is None and _r(root, "Ui/main.js") == "old-js"
    assert journal.read_result(upd)["result"] == "restored"
    assert journal.recover(root, upd) is None             # 결과 표식이 있으면 다시 하지 않는다


def test_recover_does_nothing_when_apply_finished(tmp_path):
    root, upd, backup = _world(tmp_path)
    _w(root, "Core/a.py", "new-a")
    _w(backup, "Core/a.py", "old-a")
    journal.write_journal(upd, "1.2.6", [{"path": "Core/a.py", "op": "write", "existed": True}])
    journal.write_result(upd, journal.RESULT_OK)
    assert journal.recover(root, upd) is None
    assert _r(root, "Core/a.py") == "new-a"


def test_recover_without_journal_restores_backup_files(tmp_path):
    """저널이 없는데 백업만 남은 경우(저널 이전 적용기가 끊김)도 백업에 있는 원본은 되돌린다."""
    root, upd, backup = _world(tmp_path)
    _w(root, "Core/a.py", "new-a")
    _w(backup, "Core/a.py", "old-a")
    rec = journal.recover(root, upd)
    assert rec is not None and rec.restored == 1 and _r(root, "Core/a.py") == "old-a"


def test_recover_with_nothing_to_do_is_none(tmp_path):
    root, upd, _ = _world(tmp_path)
    assert journal.recover(root, upd) is None              # 백업이 비었고 저널도 없다 — 손댄 것이 없다
    assert journal.recover(root, os.path.join(root, "missing")) is None


def test_recover_skips_unsafe_or_forbidden_paths(tmp_path):
    """저널은 로컬 파일이지만 경로 규칙은 적용기와 같게 본다 — 루트 밖·사용자 데이터 경로는 건드리지 않는다."""
    root, upd, backup = _world(tmp_path)
    _w(root, "data/lucia.db", "USER")
    _w(backup, "data/lucia.db", "OLD")
    outside = tmp_path / "outside.txt"
    outside.write_text("keep")
    journal.write_journal(upd, "1.2.6", [
        {"path": "data/lucia.db", "op": "write", "existed": True},
        {"path": "../outside.txt", "op": "write", "existed": False},
    ])
    rec = journal.recover(root, upd)
    assert _r(root, "data/lucia.db") == "USER" and outside.read_text() == "keep"
    assert rec.restored == 0 and rec.removed == 0


def test_recover_reports_failures_and_leaves_result_unwritten(tmp_path):
    """되돌리지 못한 파일이 있으면 결과 표식을 남기지 않는다 — 백업이 지워지지 않고 다음 기동이 다시 시도한다."""
    root, upd, backup = _world(tmp_path)
    _w(backup, "Core/a.py", "old-a")
    os.makedirs(os.path.join(root, "Core", "a.py"))       # 같은 이름의 폴더 — 파일로 되돌릴 수 없다
    journal.write_journal(upd, "1.2.6", [{"path": "Core/a.py", "op": "write", "existed": True}])
    rec = journal.recover(root, upd)
    assert rec.failed and rec.failed[0].startswith("Core/a.py")
    assert journal.read_result(upd) is None and journal.pending(upd) is True
    assert os.path.isfile(os.path.join(backup, "Core", "a.py"))


def test_journal_file_is_plain_json(tmp_path):
    """적용기(표준 라이브러리만)와 다음 패널이 같은 형식을 읽는다 — 사람이 열어 봐도 읽힌다."""
    root, upd, _ = _world(tmp_path)
    journal.write_journal(upd, "1.2.6", [], stage="files")
    with open(os.path.join(upd, journal.JOURNAL_NAME), encoding="utf-8") as f:
        assert json.load(f)["version"] == "1.2.6"


def test_recover_takes_just_the_install_root(tmp_path):
    """진입점(openmascotai.py)이 import 전에 부를 단순한 형태 — recover(root)는 <root>/_update를 본다."""
    root, upd, backup = _world(tmp_path)
    _w(root, "Core/a.py", "new-a")
    _w(backup, "Core/a.py", "old-a")
    journal.write_journal(upd, "1.2.6", [{"path": "Core/a.py", "op": "write", "existed": True}])
    rec = journal.recover(root)
    assert rec.restored == 1 and _r(root, "Core/a.py") == "old-a"
    assert journal.recover(str(tmp_path / "no-install")) is None


def test_recover_clears_half_written_temp_copies(tmp_path):
    """끊긴 적용이 설치 폴더에 남긴 임시 복사본(.updtmp)과 끊긴 복원의 임시 파일(.restoretmp)도 복원이 치운다."""
    root, upd, backup = _world(tmp_path)
    _w(root, "Core/a.py", "old-a")
    _w(root, "Core/a.py.updtmp", "half-new")
    _w(root, "Ui/main.js", "new-js")
    _w(backup, "Ui/main.js", "old-js")
    _w(root, "Ui/main.js.restoretmp", "half")
    _w(root, "Core/keep.updtmp", "not a target")
    journal.write_journal(upd, "1.2.6", [{"path": "Core/a.py", "op": "write", "existed": True},
                                         {"path": "Ui/main.js", "op": "write", "existed": True}])
    rec = journal.recover(root)
    assert rec.failed == []
    assert _r(root, "Core/a.py.updtmp") is None and _r(root, "Ui/main.js.restoretmp") is None
    assert _r(root, "Ui/main.js") == "old-js" and _r(root, "Core/keep.updtmp") == "not a target"



def _interrupted_first_d10(tmp_path):
    """첫 D10 업데이트가 매니페스트 교체까지 마치고 결과 표식 직전에 끊긴 설치본 — 저널 대상은 쓴 순서(진입점 → 복원 모듈 →
    나머지 → 삭제 → 매니페스트)다. 옛 진입점에는 복원 훅이 없고, journal.py는 이번에 처음 생긴 파일이다."""
    root, upd, backup = _world(tmp_path)
    for rel, text in {"openmascotai.py": "old-main", "Core/manager/update/manifest.py": "old-manifest",
                      "Core/a.py": "old-a", "Core/gone.py": "gone", "release-manifest.json": "old-m"}.items():
        _w(backup, rel, text)
    for rel, text in {"openmascotai.py": "new-main", "Core/manager/update/manifest.py": "new-manifest",
                      "Core/manager/update/journal.py": "new-journal", "Core/a.py": "new-a",
                      "release-manifest.json": "new-m"}.items():
        _w(root, rel, text)
    targets = [{"path": "openmascotai.py", "op": "write", "existed": True},
               {"path": "Core/manager/update/manifest.py", "op": "write", "existed": True},
               {"path": "Core/manager/update/journal.py", "op": "write", "existed": False},
               {"path": "Core/a.py", "op": "write", "existed": True},
               {"path": "Core/gone.py", "op": "delete", "existed": True},
               {"path": "release-manifest.json", "op": "write", "existed": True}]
    journal.write_journal(upd, "1.2.6", targets, stage="files", bootstrap=[t["path"] for t in targets[:3]])
    return root, upd


def test_recover_restores_in_reverse_write_order_with_the_entry_point_last(tmp_path, monkeypatch):
    """복원은 쓴 순서의 역순(적용기 _rollback과 같게) — 매니페스트·삭제한 파일부터 되돌리고 진입점이 맨 마지막에 돌아온다."""
    root, upd = _interrupted_first_d10(tmp_path)
    steps = []
    real_copy_back = journal._copy_back

    def spy(src, dst):
        steps.append((os.path.relpath(dst, root).replace(os.sep, "/"),
                      os.path.isfile(os.path.join(root, "Core", "manager", "update", "journal.py"))))
        return real_copy_back(src, dst)

    monkeypatch.setattr(journal, "_copy_back", spy)
    rec = journal.recover(root)

    assert rec.failed == [] and rec.restored == 5 and rec.removed == 1
    assert steps == [("release-manifest.json", True), ("Core/gone.py", True), ("Core/a.py", True),
                     ("Core/manager/update/manifest.py", False), ("openmascotai.py", False)]   # 새 journal.py는 그 사이에 지운다


def test_interrupted_restore_keeps_the_new_entry_point_until_the_end(tmp_path, monkeypatch):
    """복원 자체가 도중에 끊겨도(창 닫힘·전원) 진입점은 아직 복원 훅이 있는 새 버전이라 다음 기동이 이어서 되돌린다 —
    쓴 순서대로 되돌리면 훅 없는 옛 진입점이 가장 먼저 돌아와, 끊긴 나머지를 이어 되돌릴 길이 없다."""
    root, upd = _interrupted_first_d10(tmp_path)
    real_copy_back = journal._copy_back
    calls = {"n": 0}

    def cut_on_third(src, dst):
        calls["n"] += 1
        if calls["n"] == 3:
            raise KeyboardInterrupt("power cut")     # OSError가 아니라 recover가 잡지 않는다 — 프로세스가 끊긴 것과 같다
        return real_copy_back(src, dst)

    monkeypatch.setattr(journal, "_copy_back", cut_on_third)
    with pytest.raises(KeyboardInterrupt):
        journal.recover(root)
    assert _r(root, "openmascotai.py") == "new-main"
    assert _r(root, "Core/manager/update/journal.py") == "new-journal"
    assert journal.read_result(upd) is None and journal.pending(upd)

    monkeypatch.setattr(journal, "_copy_back", real_copy_back)
    rec = journal.recover(root)                     # 다음 기동(새 진입점의 훅)이 이어서 되돌린다
    assert rec.failed == []
    assert _r(root, "openmascotai.py") == "old-main" and _r(root, "Core/a.py") == "old-a"
    assert _r(root, "Core/gone.py") == "gone" and _r(root, "release-manifest.json") == "old-m"
    assert _r(root, "Core/manager/update/journal.py") is None
    assert journal.read_result(upd)["result"] == "restored"

def test_journal_loads_standalone_from_a_stage_copy_with_stdlib_only(tmp_path):
    """설치본에 journal 모듈이 없을 때 진입점이 _update/stage의 journal.py를 파일로 직접 불러 쓴다 — 패키지 없이 옆의
    manifest.py만으로 돌고, 표준 라이브러리 밖을 import하지 않는다."""
    import shutil
    import subprocess
    import sys
    from Core.manager.update import manifest as real_mf
    stage_mod = tmp_path / "stage_copy"
    stage_mod.mkdir()
    shutil.copy(journal.__file__, stage_mod / "journal.py")
    shutil.copy(real_mf.__file__, stage_mod / "manifest.py")
    root, upd, backup = _world(tmp_path)
    _w(root, "Core/a.py", "new-a")
    _w(backup, "Core/a.py", "old-a")
    journal.write_journal(upd, "1.2.6", [{"path": "Core/a.py", "op": "write", "existed": True}])
    code = (
        "import importlib.util, sys\n"
        f"spec = importlib.util.spec_from_file_location('omai_boot_journal', {str(stage_mod / 'journal.py')!r})\n"
        "j = importlib.util.module_from_spec(spec); spec.loader.exec_module(j)\n"
        f"rec = j.recover({root!r})\n"
        "bad = [m for m in sys.modules if m.split('.')[0] in ('Core', 'fastapi', 'httpx', 'uvicorn', 'starlette')]\n"
        "print(rec.restored, bad)\n"
    )
    out = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, cwd=str(tmp_path))
    assert out.stdout.strip() == "1 []", out.stderr
    assert _r(root, "Core/a.py") == "old-a"
