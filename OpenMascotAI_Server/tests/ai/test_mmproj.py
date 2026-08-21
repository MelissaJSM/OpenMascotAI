import os
from Core.LlamaCpp.mmproj import find_mmproj_file


def test_find_mmproj_file_returns_none_when_missing(tmp_path):
    model_dir = tmp_path / "model"
    model_dir.mkdir()
    (model_dir / "model.gguf").write_bytes(b"")
    assert find_mmproj_file(str(model_dir)) is None


def test_find_mmproj_file_finds_match(tmp_path):
    model_dir = tmp_path / "model"
    model_dir.mkdir()
    (model_dir / "model.gguf").write_bytes(b"")
    (model_dir / "mmproj-model-f16.gguf").write_bytes(b"")
    result = find_mmproj_file(str(model_dir))
    assert result is not None
    assert os.path.basename(result) == "mmproj-model-f16.gguf"


def test_find_mmproj_file_nonexistent_dir_returns_none():
    assert find_mmproj_file("/path/does/not/exist") is None


def test_find_mmproj_file_empty_dir_returns_none():
    assert find_mmproj_file("") is None
