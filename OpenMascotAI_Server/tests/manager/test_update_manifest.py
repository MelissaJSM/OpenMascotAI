# Core/manager/update/manifest.py — release-manifest.json 생성·검증·적용 계획(덮어쓰기/삭제/불가침).
import json
import os

import pytest

from Core.manager.update import manifest as mf


def _w(root, rel, text):
    p = os.path.join(root, *rel.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f:
        f.write(text)


def test_build_lists_files_with_sha_and_size(tmp_path):
    _w(str(tmp_path), "Core/a.py", "A"); _w(str(tmp_path), "openmascotai.py", "M")
    m = mf.build(str(tmp_path), ["Core/a.py", "openmascotai.py"], "1.2.6")
    assert m["version"] == "1.2.6"
    paths = [f["path"] for f in m["files"]]
    assert paths == ["Core/a.py", "openmascotai.py"]          # 정렬·'/' 구분
    a = m["files"][0]
    assert a["size"] == 1 and a["sha256"] == mf.sha256_bytes(b"A")


def test_save_and_load_roundtrip(tmp_path):
    m = mf.build(str(tmp_path), [], "1.0.0")
    path = os.path.join(str(tmp_path), mf.MANIFEST_NAME)
    mf.save(path, m)
    assert mf.load(path) == m
    assert mf.load(os.path.join(str(tmp_path), "none.json")) is None


@pytest.mark.parametrize("rel,forbidden", [
    ("Core/a.py", False), ("Ui/web/js/main.js", False), ("scripts/apply_update.py", False),
    ("Lib/LlamaCpp/x", True), ("Models/LLM/x.gguf", True), ("data/lucia.db", True), ("venv/Scripts/python.exe", True),
    (".venv/x", True), ("audio_files/a.wav", True), ("temp_images/i.png", True), ("_update/stage/x", True),
    ("config.json", True), ("config_hiyori.json", True), ("config.json.migrated", True), ("mysqldata.sql", True),
    ("Core/__pycache__/a.pyc", True),
    ("LIB/x", True), ("lib/LlamaCpp/x", True), ("Lib", True),
    ("Core/config_schema.json", False), ("Core/sample.migrated", False),
    ("CONFIG.JSON", True), ("Data/x", True),
])
def test_is_forbidden(rel, forbidden):
    assert mf.is_forbidden(rel) is forbidden


@pytest.mark.parametrize("rel,ok", [
    ("Core/a.py", True), ("a/b/c.txt", True), ("../x", False), ("a/../../x", False), ("/abs", False),
    ("C:/x", False), ("", False), ("..", False), ("a\\..\\b", False),
])
def test_is_safe_rel(rel, ok):
    assert mf.is_safe_rel(rel) is ok


def test_verify_stage_reports_missing_mismatch_unsafe_forbidden(tmp_path):
    stage = str(tmp_path / "stage")
    _w(stage, "Core/a.py", "A"); _w(stage, "Core/b.py", "B-changed")
    m = {"version": "1.2.6", "files": [
        {"path": "Core/a.py", "sha256": mf.sha256_bytes(b"A"), "size": 1},
        {"path": "Core/b.py", "sha256": mf.sha256_bytes(b"B"), "size": 1},          # 내용 불일치
        {"path": "Core/c.py", "sha256": mf.sha256_bytes(b"C"), "size": 1},          # 없음
        {"path": "../evil.py", "sha256": "0" * 64, "size": 1},                       # 경로 탈출
        {"path": "data/lucia.db", "sha256": "0" * 64, "size": 1},                   # 불가침
    ]}
    errs = mf.verify_stage(stage, m)
    joined = "\n".join(errs)
    assert "Core/b.py" in joined and "Core/c.py" in joined and "../evil.py" in joined and "data/lucia.db" in joined
    assert not any("Core/a.py" in e for e in errs)


def test_verify_stage_ok(tmp_path):
    stage = str(tmp_path / "stage"); _w(stage, "Core/a.py", "A")
    m = mf.build(stage, ["Core/a.py"], "1.2.6")
    assert mf.verify_stage(stage, m) == []


def test_plan_overwrites_new_and_deletes_old_only_files():
    old = {"version": "1.2.5", "files": [{"path": "Core/a.py"}, {"path": "Core/gone.py"}, {"path": "data/x"}]}
    new = {"version": "1.2.6", "files": [{"path": "Core/a.py"}, {"path": "Core/new.py"}]}
    p = mf.plan(old, new)
    assert p.overwrite == ["Core/a.py", "Core/new.py"]
    assert p.delete == ["Core/gone.py"]          # 불가침(data/x)은 삭제 후보에서 제외


def test_plan_without_old_manifest_deletes_nothing():
    new = {"version": "1.2.6", "files": [{"path": "Core/a.py"}]}
    p = mf.plan(None, new)
    assert p.overwrite == ["Core/a.py"] and p.delete == []


def test_plan_deduplicates_overwrite_preserving_order():
    new = {"version": "1.2.6", "files": [
        {"path": "Core/a.py"}, {"path": "Core/b.py"}, {"path": "Core/a.py"},
    ]}
    p = mf.plan(None, new)
    assert p.overwrite == ["Core/a.py", "Core/b.py"]
