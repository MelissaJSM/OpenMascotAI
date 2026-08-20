import os

from Core.manager.browse import list_dir, list_roots


def test_list_dir_returns_dirs_and_filtered_files(tmp_path):
    (tmp_path / "sub").mkdir()
    (tmp_path / "model.gguf").write_bytes(b"x" * 10)
    (tmp_path / "readme.txt").write_text("x")
    out = list_dir(str(tmp_path), exts=[".gguf"])
    assert [d["name"] for d in out["dirs"]] == ["sub"]
    assert [f["name"] for f in out["files"]] == ["model.gguf"]
    assert out["files"][0]["size"] == 10
    assert os.path.normpath(out["path"]) == os.path.normpath(str(tmp_path))
    assert out["parent"]  # 루트가 아니면 부모가 있다


def test_list_dir_no_ext_filter_lists_all(tmp_path):
    (tmp_path / "a.bin").write_text("x")
    out = list_dir(str(tmp_path), exts=None)
    assert [f["name"] for f in out["files"]] == ["a.bin"]


def test_list_dir_nonexistent_raises():
    import pytest
    with pytest.raises(NotADirectoryError):
        list_dir(r"Z:\no\such\dir_12345", exts=None)


def test_list_roots_nonempty():
    roots = list_roots()
    assert roots and all(os.path.isdir(r) for r in roots)
