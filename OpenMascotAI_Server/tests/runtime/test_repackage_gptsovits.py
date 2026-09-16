# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_repackage_gptsovits.py
# GptSoVits 재패키징 스크립트의 순수 로직(파일 수집·목록 비교·zip 생성·검증).
# 네트워크 단계(릴리즈 zip 다운로드)는 테스트하지 않는다.
# scripts/는 패키지가 아니므로 importlib로 직접 로드한다.
# ──────────────────────────────────────────────────────────────────────────────
import importlib.util
import pathlib
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]

_spec = importlib.util.spec_from_file_location(
    "repackage_gptsovits", ROOT / "scripts" / "repackage_gptsovits.py")
repack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(repack)


def _fake_tree(tmp_path):
    src = tmp_path / "GptSoVits"
    (src / "GPT_SoVITS" / "text").mkdir(parents=True)
    (src / "tools").mkdir()
    (src / "api_v2.py").write_text("tts")
    (src / "GPT_SoVITS" / "text" / "korean.py").write_text("g2p")
    (src / "tools" / "a.py").write_text("t")
    # 제외 대상들
    (src / "__pycache__").mkdir()
    (src / "__pycache__" / "x.pyc").write_text("c")
    (src / "GPT_SoVITS" / "text" / "y.pyc").write_text("c")
    (src / "TEMP").mkdir()
    (src / "TEMP" / "junk").write_text("j")
    (src / "GptSoVits.zip.part").write_text("p")
    return src


def test_iter_package_files_excludes_junk(tmp_path):
    src = _fake_tree(tmp_path)
    arcnames = {arc for _, arc in repack.iter_package_files(str(src))}
    assert arcnames == {"api_v2.py", "GPT_SoVITS/text/korean.py", "tools/a.py"}


def test_missing_from_new():
    missing = repack.missing_from_new(
        old_names=["a.py", "b/c.py", "gone.py"],
        new_names=["a.py", "b/c.py", "added.py"])
    assert missing == ["gone.py"]


def test_build_zip_roundtrip_passes_install_check(tmp_path):
    """만든 zip을 해제하면 설치 판정(gptsovits_installed)을 통과해야 한다."""
    src = _fake_tree(tmp_path)
    out = tmp_path / "out.zip"
    repack.build_zip(str(src), str(out))

    with zipfile.ZipFile(out) as zf:
        names = set(zf.namelist())
    assert "api_v2.py" in names and "GPT_SoVITS/text/korean.py" in names
    assert not any("__pycache__" in n or n.endswith(".pyc") for n in names)

    extracted = tmp_path / "extracted"
    with zipfile.ZipFile(out) as zf:
        zf.extractall(extracted)
    assert repack.verify_extracted_dir(str(extracted)) is True


def test_main_passes_when_release_has_only_excluded_extras(tmp_path, monkeypatch):
    """릴리즈 zip에 든 __pycache__/*.pyc는 '빠진 파일'로 치지 않는다 (실배포 상태)."""
    src = _fake_tree(tmp_path)
    monkeypatch.setattr(repack, "SRC_DIR", str(src))
    monkeypatch.setattr(repack, "fetch_release_namelist", lambda url, tmp: [
        "api_v2.py", "GPT_SoVITS/text/korean.py", "tools/a.py",
        "__pycache__/api_v2.cpython-313.pyc",
        "GPT_SoVITS/text/__pycache__/korean.cpython-313.pyc",
    ])
    out = tmp_path / "out.zip"
    monkeypatch.setattr("sys.argv", ["repackage_gptsovits.py", "--out", str(out)])
    assert repack.main() == 0
    assert out.exists()


def test_main_aborts_when_real_file_missing(tmp_path, monkeypatch):
    """릴리즈에만 있는 진짜 파일이 있으면 업로드 금지 (종료 코드 1)."""
    src = _fake_tree(tmp_path)
    monkeypatch.setattr(repack, "SRC_DIR", str(src))
    monkeypatch.setattr(repack, "fetch_release_namelist",
                        lambda url, tmp: ["api_v2.py", "gone_model.bin"])
    out = tmp_path / "out.zip"
    monkeypatch.setattr("sys.argv", ["repackage_gptsovits.py", "--out", str(out)])
    assert repack.main() == 1


def test_iter_package_files_empty_or_missing_source(tmp_path):
    """비어있거나 없는 소스는 빈 목록 — main()의 완전성 가드가 업로드를 막는 근거."""
    assert repack.iter_package_files(str(tmp_path / "nope")) == []
    empty = tmp_path / "empty"
    empty.mkdir()
    assert repack.iter_package_files(str(empty)) == []
