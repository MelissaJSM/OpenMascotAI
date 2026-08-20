import os

from Core.LlamaCpp.autoselect import resolve_model_folder


def _touch(path):
    with open(path, "wb") as f:
        f.write(b"")


def test_resolve_reference_layout(tmp_path):
    """실제 배포 구조(코어·mmproj·lora·mtp GGUF가 모두 같은 폴더)를 모두 찾는다."""
    folder = tmp_path / "lucia-GGUF"
    folder.mkdir()
    _touch(folder / "gemma-4-31B-it-qat-UD-Q4_K_XL.gguf")
    _touch(folder / "mmproj-F16.gguf")
    _touch(folder / "lucia_gemma4_31B_qat_gguf.lora.gguf")
    _touch(folder / "gemma-4-31B-mtp-F16.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "gemma-4-31B-it-qat-UD-Q4_K_XL.gguf"
    assert os.path.basename(result["mmproj"]) == "mmproj-F16.gguf"
    assert os.path.basename(result["lora"]) == "lucia_gemma4_31B_qat_gguf.lora.gguf"
    assert os.path.basename(result["mtp"]) == "gemma-4-31B-mtp-F16.gguf"


def test_resolve_lora_gguf_directly_in_folder(tmp_path):
    """lora GGUF는 파일명에 'lora'가 있는 같은 폴더의 gguf로 찾고, 코어와 구분한다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core-Q4_0.gguf")
    _touch(folder / "model.lora.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "core-Q4_0.gguf"
    assert os.path.basename(result["lora"]) == "model.lora.gguf"
    assert result["mmproj"] is None
    assert result["mtp"] is None


def test_resolve_ignores_lora_subfolder(tmp_path):
    """lora는 같은 폴더의 gguf만 인정한다 — 하위 폴더(gguf가 있어도)는 무시한다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")
    lora_dir = folder / "adapter_lora"
    lora_dir.mkdir()
    _touch(lora_dir / "adapter.lora.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "core.gguf"
    assert result["lora"] is None


def test_resolve_no_mmproj_still_finds_core(tmp_path):
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "core.gguf"
    assert result["mmproj"] is None
    assert result["lora"] is None
    assert result["mtp"] is None


def test_resolve_nonexistent_dir_all_none():
    result = resolve_model_folder("/no/such/dir")
    assert result["model_file"] is None
    assert result["mmproj"] is None
    assert result["lora"] is None
    assert result["mtp"] is None


def test_resolve_empty_string_all_none():
    result = resolve_model_folder("")
    assert result["model_file"] is None
    assert result["mmproj"] is None
    assert result["lora"] is None
    assert result["mtp"] is None


def test_resolve_mtp_gguf_in_folder(tmp_path):
    """mtp GGUF는 파일명에 'mtp'가 있는 같은 폴더의 gguf로 찾고, 코어와 구분한다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "qwen-core-Q4_0.gguf")
    _touch(folder / "qwen-mtp-F16.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "qwen-core-Q4_0.gguf"
    assert os.path.basename(result["mtp"]) == "qwen-mtp-F16.gguf"


def test_resolve_mmproj_wins_over_mtp_name(tmp_path):
    """분류 우선순위 mmproj → mtp: 'mmproj'가 포함된 파일은 mtp로 재분류하지 않는다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")
    _touch(folder / "mmproj-mtp-F16.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["mmproj"]) == "mmproj-mtp-F16.gguf"
    assert result["mtp"] is None


def test_resolve_second_mmproj_not_claimed_as_core(tmp_path):
    """mmproj GGUF가 여러 개(F16+F32 배포 등)여도 코어 모델로 오분류되지 않는다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "mmproj-A.gguf")
    _touch(folder / "mmproj-B.gguf")
    _touch(folder / "zephyr-Q4.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "zephyr-Q4.gguf"
    assert os.path.basename(result["mmproj"]) == "mmproj-A.gguf"


def test_resolve_mtp_wins_over_lora_name(tmp_path):
    """분류 우선순위 mtp → lora: 두 이름을 모두 포함한 파일은 mtp가 가져간다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")
    _touch(folder / "model.lora.mtp.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["mtp"]) == "model.lora.mtp.gguf"
    assert result["lora"] is None
