import os

from Core.LlamaCpp.autoselect import (
    describe_model_folder, is_under, list_lora_files, list_model_folders,
    resolve_model_folder,
)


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


# ── 드롭다운용 폴더 스캔 (스펙 2026-09-02 llm-model-dropdown §2-1) ──────────

def test_list_lora_files_returns_all_sorted_and_excludes_mtp(tmp_path):
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")
    _touch(folder / "zeta.lora.gguf")
    _touch(folder / "alpha.lora.gguf")
    _touch(folder / "model.lora.mtp.gguf")     # mtp가 가져간다
    names = [os.path.basename(p) for p in list_lora_files(str(folder))]
    assert names == ["alpha.lora.gguf", "zeta.lora.gguf"]
    assert list_lora_files(str(tmp_path / "none")) == []
    assert list_lora_files("") == []


def test_describe_model_folder_ok(tmp_path):
    folder = tmp_path / "Gemma4_31b"
    folder.mkdir()
    _touch(folder / "gemma-4-31b-it-qat-q4_0.gguf")
    _touch(folder / "mmproj-F16.gguf")
    _touch(folder / "lucia-gemma4_31b.lora.gguf")
    _touch(folder / "gemma-4-31b-mtp-F16.gguf")
    d = describe_model_folder(str(folder))
    assert d["id"] == "Gemma4_31b" and d["folder"] == str(folder)
    assert d["model_file"] == "gemma-4-31b-it-qat-q4_0.gguf"      # 파일명만
    assert os.path.basename(d["mmproj"]) == "mmproj-F16.gguf"    # 절대경로
    assert os.path.isabs(d["mtp"])
    assert os.path.basename(d["mtp"]) == "gemma-4-31b-mtp-F16.gguf"
    assert d["loras"] == [{"name": "lucia-gemma4_31b.lora.gguf",
                           "path": str(folder / "lucia-gemma4_31b.lora.gguf")}]
    assert d["status"] == "ok" and d["problem"] == ""


def test_describe_model_folder_reports_missing_core_then_mmproj(tmp_path):
    empty = tmp_path / "Empty"
    empty.mkdir()
    d = describe_model_folder(str(empty))
    assert d["status"] == "invalid" and d["problem"] == "코어 GGUF 없음"
    assert d["model_file"] is None and d["loras"] == []

    no_mmproj = tmp_path / "NoMmproj"
    no_mmproj.mkdir()
    _touch(no_mmproj / "core.gguf")
    d = describe_model_folder(str(no_mmproj))
    assert d["status"] == "invalid" and d["problem"] == "mmproj GGUF 없음"
    assert d["model_file"] == "core.gguf"


def test_folder_name_with_glob_metachars_is_scanned(tmp_path):
    """glob 메타문자([, ], ?, *)가 폴더명에 있어도 glob.escape로 정상 스캔한다."""
    folder = tmp_path / "Gemma[4]_31b"
    folder.mkdir()
    _touch(folder / "core.gguf")
    _touch(folder / "mmproj.gguf")
    _touch(folder / "x.lora.gguf")
    _touch(folder / "m-mtp.gguf")
    d = describe_model_folder(str(folder))
    assert d["status"] == "ok"
    assert d["model_file"] == "core.gguf"
    assert len(d["loras"]) == 1
    assert d["mtp"] is not None


def test_list_model_folders_lists_dirs_only_sorted_and_skips_hidden(tmp_path):
    root = tmp_path / "LLM"
    (root / "Zeta").mkdir(parents=True)
    (root / "Alpha").mkdir()
    (root / "beta").mkdir()
    (root / ".hidden").mkdir()
    _touch(root / "stray.gguf")                 # 루트 바로 아래 파일은 무시
    _touch(root / "Alpha" / "core.gguf")
    _touch(root / "Alpha" / "mmproj.gguf")
    out = list_model_folders(str(root))
    assert [d["id"] for d in out] == ["Alpha", "beta", "Zeta"]
    assert out[0]["status"] == "ok" and out[2]["status"] == "invalid"
    assert list_model_folders(str(tmp_path / "missing")) == []
    assert list_model_folders("") == []


def test_list_model_folders_returns_empty_on_listdir_permission_error(tmp_path, monkeypatch):
    """os.listdir이 권한 오류로 실패해도 예외를 전파하지 않고 빈 목록을 돌려준다."""
    root = tmp_path / "LLM"
    root.mkdir()
    root_str = str(root)
    real_listdir = os.listdir

    def _raise(path):
        if str(path) == root_str:
            raise PermissionError("denied")
        return real_listdir(path)

    monkeypatch.setattr(os, "listdir", _raise)
    assert list_model_folders(root_str) == []


def test_is_under_normalizes_case_and_separators(tmp_path):
    root = tmp_path / "Models" / "LLM"
    (root / "A").mkdir(parents=True)
    assert is_under(str(root / "A"), str(root)) is True
    if os.name == "nt":
        # ntpath.normcase만 대소문자·구분자를 정규화한다
        assert is_under(str(root / "A").replace("\\", "/").upper(), str(root)) is True
    assert is_under(str(root), str(root)) is False                # 루트 자신은 하위가 아니다
    assert is_under(str(tmp_path / "Models" / "LLM2" / "A"), str(root)) is False   # 접두 문자열 함정
    assert is_under("", str(root)) is False
