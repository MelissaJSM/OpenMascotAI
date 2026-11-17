"""binaries.resolve_server_binary — OS별 프리빌드 아카이브 자동 해제 테스트.

실제 수백 MB 아카이브 대신, 실제와 같은 내부 구조(윈도우 zip은 루트가 평평,
우분투 tar.gz는 최상위 llama-b10173/ 폴더)를 가진 가짜 아카이브로 검증한다.
"""
import io
import os
import tarfile
import zipfile

import pytest

from Core.LlamaCpp import binaries
from Core.LlamaCpp.backends import VULKAN, cuda

# 가짜 아카이브가 흉내내는 빌드 (내부 최상위 폴더명 llama-b10173과 일치해야 함)
WIN_ARCHIVE = "llama-b10173-bin-win-vulkan-x64.zip"
LINUX_ARCHIVE = "llama-b10173-bin-ubuntu-vulkan-x64.tar.gz"
WIN_BIN_DIR = "win-vulkan-b10173"
LINUX_BIN_DIR = "ubuntu-vulkan-b10173"


def _make_fake_win_zip(base_dir):
    """실제 zip처럼 루트에 exe/dll이 평평하게 들어있는 가짜 아카이브를 만든다."""
    archive = os.path.join(base_dir, WIN_ARCHIVE)
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", "fake exe")
        zf.writestr("ggml-vulkan.dll", "fake dll")
    return archive


def _make_fake_linux_targz(base_dir):
    """실제 tar.gz처럼 최상위 llama-b10173/ 폴더 안에 파일이 들어있는 가짜 아카이브."""
    archive = os.path.join(base_dir, LINUX_ARCHIVE)
    src = os.path.join(base_dir, "_src", "llama-b10173")
    os.makedirs(src)
    for name in ("llama-server", "libggml-vulkan.so", "LICENSE"):
        with open(os.path.join(src, name), "w", encoding="utf-8") as f:
            f.write("fake bin")
    with tarfile.open(archive, "w:gz") as tf:
        tf.add(src, arcname="llama-b10173")
    return archive


def test_windows_extracts_flat_zip_and_returns_exe(tmp_path):
    base = str(tmp_path)
    _make_fake_win_zip(base)

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert result.exe_path == os.path.join(base, "bin", WIN_BIN_DIR, "llama-server.exe")
    assert os.path.isfile(result.exe_path)
    assert os.path.isfile(os.path.join(result.bin_dir, "ggml-vulkan.dll"))
    assert result.env == {}


def test_atomic_extract_retries_locked_rename(tmp_path, monkeypatch):
    """tmp → bin_dir 이름 바꾸기가 잠깐 잠겨도(WinError 5 — 방금 푼 exe를 백신이 검사 중) 재시도로 설치를 끝낸다(보고서 D3)."""
    from Core.runtime import fs_retry
    base = str(tmp_path)
    _make_fake_win_zip(base)
    real_rename = os.rename
    locked = []

    def rename_locked_once(src, dst):
        if not locked:
            locked.append(src)
            raise PermissionError(13, "액세스가 거부되었습니다", src)
        real_rename(src, dst)

    monkeypatch.setattr(os, "rename", rename_locked_once)
    monkeypatch.setattr(fs_retry.time, "sleep", lambda s: None)

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert locked, "교체 이름 바꾸기가 불리지 않았다"
    assert os.path.isfile(result.exe_path)
    assert not os.path.exists(result.bin_dir + ".tmp")


def test_linux_strips_top_folder_and_sets_ld_library_path(tmp_path):
    """tar.gz의 최상위 llama-b10173/ 폴더를 벗겨내고 bin_dir 바로 아래에 풀어야 하며,
    .so 로딩을 위해 LD_LIBRARY_PATH를 bin_dir로 지정해야 한다."""
    base = str(tmp_path)
    _make_fake_linux_targz(base)

    result = binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)

    assert result.exe_path == os.path.join(base, "bin", LINUX_BIN_DIR, "llama-server")
    assert os.path.isfile(result.exe_path)
    # 최상위 폴더가 벗겨지지 않았다면 이 경로가 존재한다
    assert not os.path.exists(os.path.join(result.bin_dir, "llama-b10173"))
    assert result.env == {"LD_LIBRARY_PATH": result.bin_dir}


def test_linux_marks_extracted_files_executable(tmp_path, monkeypatch):
    """리눅스에서는 해제된 파일에 실행 권한을 부여해야 한다 (tar 해제만으로는 부족할 수 있음)."""
    import stat
    base = str(tmp_path)
    _make_fake_linux_targz(base)
    chmod_calls = []
    real_chmod = os.chmod
    monkeypatch.setattr(os, "chmod", lambda p, m: chmod_calls.append((p, m)) or real_chmod(p, m))

    result = binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)

    exec_bits = stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH
    server_calls = [m for p, m in chmod_calls if os.path.basename(p) == "llama-server"]
    assert server_calls, "llama-server에 chmod가 호출되지 않았습니다"
    assert server_calls[0] & exec_bits == exec_bits


def test_resolve_is_idempotent_and_skips_extraction_when_exe_exists(tmp_path):
    """이미 해제돼 있으면(실행 파일 존재) 아카이브가 없어도 재해제 없이 성공해야 한다.

    install_from_archive의 "해제 성공 시 원본 삭제" 정책 때문에 첫 resolve만으로도
    이미 아카이브가 사라진다 — 즉, 두 번째 호출 시점엔 이미 "아카이브 없음" 상태다.
    """
    base = str(tmp_path)
    archive = _make_fake_win_zip(base)
    first = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)
    assert not os.path.exists(archive)  # 첫 resolve가 이미 원본을 지웠다

    second = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)  # 예외 없이

    assert second.exe_path == first.exe_path
    assert os.path.isfile(second.exe_path)


def test_missing_archive_raises_helpful_error(tmp_path):
    with pytest.raises(FileNotFoundError) as excinfo:
        binaries.resolve_server_binary(str(tmp_path), system="Windows", backend=VULKAN)
    msg = str(excinfo.value)
    assert "필수 파일" in msg          # 다운로드 탭 안내
    assert "Lib/LlamaCpp" in msg       # 수동 설치 경로 안내


def test_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError) as excinfo:
        binaries.resolve_server_binary(str(tmp_path), system="Darwin", backend=VULKAN)
    assert "Darwin" in str(excinfo.value)


def test_tar_member_with_path_traversal_raises(tmp_path):
    """strip 후 상대경로에 '..' 세그먼트가 있으면(경로 탈출 시도) 해제를 거부해야 한다."""
    base = str(tmp_path)
    archive = os.path.join(base, LINUX_ARCHIVE)
    with tarfile.open(archive, "w:gz") as tf:
        data = b"evil payload"
        info = tarfile.TarInfo(name="llama-b10173/../evil")
        info.size = len(data)
        tf.addfile(info, io.BytesIO(data))

    with pytest.raises(RuntimeError) as excinfo:
        binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)
    assert "evil" in str(excinfo.value)


def test_windows_partial_extraction_is_recovered(tmp_path):
    """bin_dir이 exe 없이 부분적으로만 존재하면(이전 해제가 중간에 죽은 상태를 흉내)
    정상적으로 처음부터 다시 해제해서 완전한 설치로 복구해야 한다."""
    base = str(tmp_path)
    _make_fake_win_zip(base)
    bin_dir = os.path.join(base, "bin", WIN_BIN_DIR)
    os.makedirs(bin_dir)
    with open(os.path.join(bin_dir, "ggml-vulkan.dll"), "w", encoding="utf-8") as f:
        f.write("stale partial dll")

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert os.path.isfile(result.exe_path)
    assert not os.path.isdir(bin_dir + ".tmp")


def _make_fake_linux_targz_with_symlink(base_dir):
    """llama-server 등 기본 파일에 더해 SONAME 스타일 심링크 1개를 포함한 가짜 tar.gz."""
    archive = os.path.join(base_dir, LINUX_ARCHIVE)
    real_target_name = "libllama.so.0.0.10173"
    files = {
        "llama-server": b"fake bin",
        "libggml-vulkan.so": b"fake dll",
        "LICENSE": b"fake bin",
        real_target_name: b"real shared object bytes",
    }
    with tarfile.open(archive, "w:gz") as tf:
        dir_info = tarfile.TarInfo(name="llama-b10173")
        dir_info.type = tarfile.DIRTYPE
        tf.addfile(dir_info)
        for name, data in files.items():
            info = tarfile.TarInfo(name=f"llama-b10173/{name}")
            info.size = len(data)
            tf.addfile(info, io.BytesIO(data))
        link_info = tarfile.TarInfo(name="llama-b10173/libllama.so")
        link_info.type = tarfile.SYMTYPE
        link_info.linkname = real_target_name
        tf.addfile(link_info)
    return archive


def test_linux_symlink_member_is_materialized_as_real_file(tmp_path):
    """심링크 멤버(SONAME 체인)는 스킵되지 않고 링크 대상 내용으로 물질화되어야 한다."""
    base = str(tmp_path)
    _make_fake_linux_targz_with_symlink(base)

    result = binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)

    so_path = os.path.join(result.bin_dir, "libllama.so")
    assert os.path.isfile(so_path)
    with open(so_path, "rb") as f:
        assert f.read() == b"real shared object bytes"


# ── find_installed: 설치 빌드 스캔 ───────────────────────────────────


def test_find_installed_returns_none_when_empty(tmp_path):
    assert binaries.find_installed(str(tmp_path), "Windows", VULKAN) is None
    assert binaries.find_installed(str(tmp_path / "no-such-dir"), "Windows", VULKAN) is None


def test_find_installed_picks_highest_build_from_archives(tmp_path):
    for build in ("b10186", "b10245", "b9999"):
        (tmp_path / f"llama-{build}-bin-win-vulkan-x64.zip").write_bytes(b"zip")

    found = binaries.find_installed(str(tmp_path), "Windows", VULKAN)

    assert found.build == "b10245"   # 문자열 정렬이 아니라 숫자 비교 (b9999 < b10245)
    assert found.archive_path == str(tmp_path / "llama-b10245-bin-win-vulkan-x64.zip")
    assert found.exe_path == ""


def test_find_installed_sees_extracted_bin_dir_without_archive(tmp_path):
    exe = tmp_path / "bin" / "win-vulkan-b10250" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    found = binaries.find_installed(str(tmp_path), "Windows", VULKAN)

    assert found.build == "b10250"
    assert found.archive_path == ""
    assert found.exe_path == str(exe)


def test_find_installed_bin_dir_without_exe_is_ignored(tmp_path):
    """실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다."""
    partial = tmp_path / "bin" / "win-vulkan-b10250"
    partial.mkdir(parents=True)
    (partial / "ggml-vulkan.dll").write_text("dll")

    assert binaries.find_installed(str(tmp_path), "Windows", VULKAN) is None


def test_find_installed_merges_archive_and_bin_dir_of_same_build(tmp_path):
    (tmp_path / "llama-b10245-bin-win-vulkan-x64.zip").write_bytes(b"zip")
    exe = tmp_path / "bin" / "win-vulkan-b10245" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    found = binaries.find_installed(str(tmp_path), "Windows", VULKAN)

    assert found.build == "b10245"
    assert found.archive_path
    assert found.exe_path


def test_find_installed_linux_uses_targz_and_no_ext_exe(tmp_path):
    (tmp_path / "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz").write_bytes(b"tgz")
    exe = tmp_path / "bin" / "ubuntu-vulkan-b10240" / "llama-server"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    found = binaries.find_installed(str(tmp_path), "Linux", VULKAN)

    assert found.build == "b10245"   # 아카이브 쪽이 더 최신


def test_find_installed_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError):
        binaries.find_installed(str(tmp_path), "Darwin", VULKAN)


def test_archive_and_bin_dir_name_helpers():
    assert binaries.archive_name("b10245", "Windows") == "llama-b10245-bin-win-vulkan-x64.zip"
    assert binaries.archive_name("b10245", "Linux") == "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz"
    assert binaries.bin_dir_name("b10245", "Windows") == "win-vulkan-b10245"
    assert binaries.bin_dir_name("b10245", "Linux") == "ubuntu-vulkan-b10245"


# ── resolve 동적 빌드 선택 + 구버전 정리 ─────────────────────────────


def _make_win_zip_for(base_dir, build):
    archive = os.path.join(base_dir, f"llama-{build}-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", f"fake exe {build}")
        zf.writestr("ggml-vulkan.dll", "fake dll")
    return archive


def test_resolve_uses_highest_build_archive(tmp_path):
    base = str(tmp_path)
    _make_win_zip_for(base, "b10186")
    _make_win_zip_for(base, "b10245")

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert result.exe_path == os.path.join(base, "bin", "win-vulkan-b10245", "llama-server.exe")
    assert os.path.isfile(result.exe_path)


def test_resolve_cleans_up_older_builds(tmp_path):
    """resolve 성공 시 구버전 아카이브·해제 폴더가 삭제된다."""
    base = str(tmp_path)
    old_archive = _make_win_zip_for(base, "b10186")
    _make_win_zip_for(base, "b10245")
    old_bin = os.path.join(base, "bin", "win-vulkan-b10186")
    os.makedirs(old_bin)
    with open(os.path.join(old_bin, "llama-server.exe"), "w", encoding="utf-8") as f:
        f.write("old exe")

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert os.path.isfile(result.exe_path)
    assert "win-vulkan-b10245" in result.exe_path             # 최고 빌드 선택
    assert not os.path.exists(old_archive)                    # 구버전 아카이브 삭제
    assert not os.path.exists(old_bin)                        # 구버전 해제 폴더 삭제


def test_cleanup_old_builds_removes_other_builds_and_residue(tmp_path):
    base = str(tmp_path)
    keep = _make_win_zip_for(base, "b10245")
    old = _make_win_zip_for(base, "b10186")
    part = os.path.join(base, "llama-b10100-bin-win-vulkan-x64.zip.part")
    with open(part, "w", encoding="utf-8") as f:
        f.write("partial")
    old_linux = os.path.join(base, "llama-b10186-bin-ubuntu-vulkan-x64.tar.gz")
    with open(old_linux, "w", encoding="utf-8") as f:
        f.write("tgz")                                        # 타 OS 구버전도 정리 대상
    unrelated = os.path.join(base, "notes.txt")
    with open(unrelated, "w", encoding="utf-8") as f:
        f.write("keep me")
    old_tmp = os.path.join(base, "bin", "win-vulkan-b10186.tmp")
    os.makedirs(old_tmp)

    binaries.cleanup_old_builds(base, "b10245", VULKAN)

    assert os.path.exists(keep)
    assert os.path.exists(unrelated)                          # 패턴 밖 파일은 안 건드림
    for path in (old, part, old_linux, old_tmp):
        assert not os.path.exists(path)


def test_cleanup_old_builds_removes_tmp_of_keep_build_too(tmp_path):
    """keep 빌드와 같은 빌드의 .tmp 해제 잔재도 정리된다 (영구 잔존 방지)."""
    base = str(tmp_path)
    keep_tmp = os.path.join(base, "bin", "win-vulkan-b10245.tmp")
    os.makedirs(keep_tmp)

    binaries.cleanup_old_builds(base, "b10245", VULKAN)

    assert not os.path.exists(keep_tmp)


def test_cleanup_old_builds_skips_locked_items(tmp_path, monkeypatch):
    """삭제 실패(사용 중 잠김 등)는 예외 없이 건너뛴다."""
    base = str(tmp_path)
    _make_win_zip_for(base, "b10186")

    def deny(path):
        raise PermissionError("in use")
    monkeypatch.setattr(os, "remove", deny)

    binaries.cleanup_old_builds(base, "b10245", VULKAN)   # 예외 없이 반환해야 함
    assert os.path.exists(os.path.join(base, "llama-b10186-bin-win-vulkan-x64.zip"))


def test_resolve_corrupt_archive_raises_with_recovery_hint(tmp_path):
    """최고 빌드 아카이브가 손상이면 재다운로드 안내가 담긴 예외를 던진다."""
    base = str(tmp_path)
    corrupt = os.path.join(base, "llama-b10300-bin-win-vulkan-x64.zip")
    with open(corrupt, "wb") as f:
        f.write(b"not a zip")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)
    msg = str(excinfo.value)
    assert "b10300" in msg
    assert "다시 받으세요" in msg and "다운로드 탭" in msg


def test_resolve_archive_without_server_keeps_old_build(tmp_path):
    """열리지만 llama-server가 없는 상위 빌드 → 예외 + 구버전 보존 (파괴 방지)."""
    base = str(tmp_path)
    good = _make_win_zip_for(base, "b10186")
    bad = os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(bad, "w") as zf:
        zf.writestr("README.md", "no server here")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert "llama-server가 없습니다" in str(excinfo.value)
    assert os.path.exists(good)                       # 구버전 아카이브 보존


def test_resolve_corrupt_archive_keeps_old_build(tmp_path):
    """손상 아카이브 실패 시에도 구버전은 보존된다 (cleanup 미도달)."""
    base = str(tmp_path)
    good = _make_win_zip_for(base, "b10186")
    with open(os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip"), "wb") as f:
        f.write(b"not a zip")

    with pytest.raises(RuntimeError):
        binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert os.path.exists(good)


def test_resolve_linux_truncated_targz_raises_recovery_hint(tmp_path):
    """잘린 tar.gz(EOFError 계열)도 재다운로드 안내 RuntimeError로 재포장된다."""
    import gzip as _gzip
    base = str(tmp_path)
    path = os.path.join(base, "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz")
    blob = _gzip.compress(b"\x00" * 4096)
    with open(path, "wb") as f:
        f.write(blob[: len(blob) // 2])               # 중간에서 절단

    with pytest.raises(RuntimeError) as excinfo:
        binaries.resolve_server_binary(base, system="Linux", backend=VULKAN)
    assert "다시 받으세요" in str(excinfo.value)


def test_cleanup_old_builds_rejects_malformed_keep_build(tmp_path):
    """비정규 keep_build는 전체 삭제 사고를 막기 위해 아무것도 지우지 않는다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10186")

    binaries.cleanup_old_builds(base, "", VULKAN)
    binaries.cleanup_old_builds(base, "v1.0-rc1", VULKAN)

    assert os.path.exists(archive)


def test_find_installed_ignores_other_os_artifacts(tmp_path):
    """Windows 스캔은 리눅스 아카이브·해제 폴더를 무시한다 (정규식 경계 고정)."""
    (tmp_path / "llama-b10999-bin-ubuntu-vulkan-x64.tar.gz").write_bytes(b"tgz")
    exe = tmp_path / "bin" / "ubuntu-vulkan-b10999" / "llama-server"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    assert binaries.find_installed(str(tmp_path), "Windows", VULKAN) is None


def test_find_installed_same_build_archive_with_partial_dir(tmp_path):
    """같은 빌드의 아카이브 + exe 없는 부분 해제 폴더 → 빌드는 잡히되 exe_path는 비어야
    한다 (resolve의 재해제 진입 조건)."""
    (tmp_path / "llama-b10245-bin-win-vulkan-x64.zip").write_bytes(b"zip")
    partial = tmp_path / "bin" / "win-vulkan-b10245"
    partial.mkdir(parents=True)
    (partial / "ggml-vulkan.dll").write_text("dll")

    found = binaries.find_installed(str(tmp_path), "Windows", VULKAN)

    assert found.build == "b10245"
    assert found.archive_path
    assert found.exe_path == ""


# ── install_from_archive: 다운로드 직후 즉시 해제 ────────────────────


def test_install_from_archive_extracts_deletes_archive_and_cleans(tmp_path):
    """정상 아카이브: 해제 + 원본 삭제 + 구버전 정리 + ServerBinary 반환."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    archive = _make_win_zip_for(base, "b10245")

    result = binaries.install_from_archive(base, archive, system="Windows", backend=VULKAN)

    assert result.exe_path == os.path.join(base, "bin", "win-vulkan-b10245", "llama-server.exe")
    assert os.path.isfile(result.exe_path)
    assert not os.path.exists(archive)        # 원본 아카이브 삭제
    assert not os.path.exists(old)            # 구버전 정리
    assert result.env == {}


def test_install_from_archive_linux_sets_env_and_deletes_archive(tmp_path):
    base = str(tmp_path)
    _make_fake_linux_targz(base)
    archive = os.path.join(base, LINUX_ARCHIVE)

    result = binaries.install_from_archive(base, archive, system="Linux", backend=VULKAN)

    assert os.path.isfile(result.exe_path)
    assert result.env == {"LD_LIBRARY_PATH": result.bin_dir}
    assert not os.path.exists(archive)


def test_install_from_archive_corrupt_removes_archive_and_keeps_old(tmp_path):
    """손상 아카이브: 재다운로드 안내 예외(CorruptArchiveError), 손상본은 지우고 구버전은 보존한다.
    남겨 두면 다시 받기가 크기만 보고 같은 파일을 다시 쓴다(점검 2026-11-17 S-4)."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    corrupt = os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip")
    with open(corrupt, "wb") as f:
        f.write(b"not a zip")

    with pytest.raises(binaries.CorruptArchiveError) as excinfo:
        binaries.install_from_archive(base, corrupt, system="Windows", backend=VULKAN)

    assert "다시 받으세요" in str(excinfo.value)
    assert excinfo.value.path == corrupt
    assert not os.path.exists(corrupt)
    assert os.path.exists(old)


def test_install_from_archive_bad_crc_removes_archive(tmp_path):
    """목록(central directory)은 열리지만 내용이 깨진 zip — archive_readable은 통과해도 풀 때 드러난다. 그 파일을 지워
    다시 받기가 새로 받게 한다(점검 2026-11-17 S-4)."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    corrupt = os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(corrupt, "w", zipfile.ZIP_STORED) as zf:
        zf.writestr("llama-server.exe", "server-binary-bytes")
    blob = open(corrupt, "rb").read()
    with open(corrupt, "wb") as f:
        f.write(blob.replace(b"server-binary-bytes", b"server-BROKEN-bytes", 1))   # 내용만 바뀜 — CRC 불일치
    assert binaries.archive_readable(corrupt)

    with pytest.raises(binaries.CorruptArchiveError):
        binaries.install_from_archive(base, corrupt, system="Windows", backend=VULKAN)

    assert not os.path.exists(corrupt)
    assert os.path.exists(old)
    assert not os.path.isdir(os.path.join(base, "bin", "win-vulkan-b10245"))


def test_install_from_archive_without_server_keeps_archive_and_old(tmp_path):
    """열리지만 llama-server가 없는 아카이브: 예외 + 아카이브·구버전 보존."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    bad = os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(bad, "w") as zf:
        zf.writestr("README.md", "no server here")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.install_from_archive(base, bad, system="Windows", backend=VULKAN)

    assert "llama-server가 없습니다" in str(excinfo.value)
    assert os.path.exists(bad)
    assert os.path.exists(old)


def test_install_from_archive_rejects_foreign_filename(tmp_path):
    """빌드를 파싱할 수 없는 파일명은 거부한다 (어느 bin 폴더로 풀지 알 수 없음)."""
    base = str(tmp_path)
    weird = os.path.join(base, "renamed-b10245-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(weird, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.install_from_archive(base, weird, system="Windows", backend=VULKAN)
    assert "파일명 형식" in str(excinfo.value)


def test_install_from_archive_archive_delete_failure_is_nonfatal(tmp_path, monkeypatch):
    """아카이브 삭제 실패(잠김 등)는 경고만 — 설치 자체는 성공으로 반환한다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10245")

    def deny(path):
        raise PermissionError("in use")
    monkeypatch.setattr(os, "remove", deny)

    result = binaries.install_from_archive(base, archive, system="Windows", backend=VULKAN)

    assert os.path.isfile(result.exe_path)    # 설치는 완료
    assert os.path.exists(archive)            # 삭제 실패로 잔존 — 다음 resolve가 재시도


def test_install_from_archive_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError):
        binaries.install_from_archive(str(tmp_path), "x.zip", system="Darwin", backend=VULKAN)


def test_resolve_fallback_extraction_deletes_archive(tmp_path):
    """기동 시 해제 폴백(수동 배치)도 해제 성공 후 아카이브를 삭제한다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10245")

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert os.path.isfile(result.exe_path)
    assert not os.path.exists(archive)


def test_install_from_archive_skips_cleanup_when_newer_build_exists(tmp_path):
    """구버전 아카이브로 호출돼도 더 새 설치본을 지우지 않는다 (호출자 실수 방어)."""
    base = str(tmp_path)
    newer_exe = os.path.join(base, "bin", "win-vulkan-b10300", "llama-server.exe")
    os.makedirs(os.path.dirname(newer_exe))
    with open(newer_exe, "w", encoding="utf-8") as f:
        f.write("newer exe")
    older = _make_win_zip_for(base, "b10245")

    result = binaries.install_from_archive(base, older, system="Windows", backend=VULKAN)

    assert os.path.isfile(newer_exe)                  # 최신 설치본 보존
    assert os.path.isfile(result.exe_path)            # 구버전 설치 자체는 수행
    assert not os.path.exists(older)                  # 원본 아카이브는 삭제


def test_install_from_archive_skips_extraction_when_exe_exists(tmp_path, monkeypatch):
    """해제본이 이미 있으면 재해제 없이 아카이브 삭제·정리로 직행한다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10245")
    exe = os.path.join(base, "bin", "win-vulkan-b10245", "llama-server.exe")
    os.makedirs(os.path.dirname(exe))
    with open(exe, "w", encoding="utf-8") as f:
        f.write("existing exe")

    def boom(*a, **k):
        raise AssertionError("재해제가 일어나면 안 됨")
    monkeypatch.setattr(binaries, "_atomic_extract", boom)

    result = binaries.install_from_archive(base, archive, system="Windows", backend=VULKAN)

    assert result.exe_path == exe
    assert not os.path.exists(archive)                # 아카이브는 치워짐
    with open(exe, encoding="utf-8") as f:
        assert f.read() == "existing exe"             # 기존 해제본 보존


def test_install_from_archive_delete_failure_still_cleans_old(tmp_path, monkeypatch):
    """아카이브 삭제가 실패해도 구버전 폴더 정리는 수행된다 (순서 보장)."""
    base = str(tmp_path)
    old_bin = os.path.join(base, "bin", "win-vulkan-b10186")
    os.makedirs(old_bin)
    with open(os.path.join(old_bin, "llama-server.exe"), "w", encoding="utf-8") as f:
        f.write("old exe")
    archive = _make_win_zip_for(base, "b10245")

    def deny(path):
        raise PermissionError("in use")
    monkeypatch.setattr(os, "remove", deny)           # 파일 삭제만 실패, rmtree는 정상

    result = binaries.install_from_archive(base, archive, system="Windows", backend=VULKAN)

    assert os.path.isfile(result.exe_path)
    assert not os.path.isdir(old_bin)                 # 구버전 폴더는 정리됨(rmtree)


def test_resolve_exe_exists_removes_leftover_archive(tmp_path):
    """설치 완료 상태에서 같은 빌드 아카이브가 남아 있으면(이전 삭제 실패) resolve가 회수한다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10245")
    exe = os.path.join(base, "bin", "win-vulkan-b10245", "llama-server.exe")
    os.makedirs(os.path.dirname(exe))
    with open(exe, "w", encoding="utf-8") as f:
        f.write("exe")

    result = binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)

    assert result.exe_path == exe
    assert not os.path.exists(archive)


# ── CUDA 백엔드 (스펙 2026-09-07 §3-4) ─────────────────────────────────────
CUDA = cuda("13.3")
CUDA_ARCHIVE = "llama-b10173-bin-win-cuda-13.3-x64.zip"
CUDART_ARCHIVE = "cudart-llama-bin-win-cuda-13.3-x64.zip"
CUDA_BIN_DIR = "win-cuda-13.3-b10173"


def _make_fake_cuda_zip(base_dir, build="b10173"):
    archive = os.path.join(base_dir, f"llama-{build}-bin-win-cuda-13.3-x64.zip")
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", "cuda exe")
        zf.writestr("ggml-cuda.dll", "fake dll")
    return archive


def _make_fake_cudart_zip(base_dir):
    archive = os.path.join(base_dir, CUDART_ARCHIVE)
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("cudart64_13.dll", "rt")
        zf.writestr("cublas64_13.dll", "blas")
    return archive


def test_cuda_install_merges_cudart_and_keeps_cudart_archive(tmp_path):
    base = str(tmp_path)
    body = _make_fake_cuda_zip(base)
    rt = _make_fake_cudart_zip(base)

    result = binaries.install_from_archive(base, body, system="Windows",
                                           backend=CUDA, companion_path=rt)

    assert result.exe_path == os.path.join(base, "bin", CUDA_BIN_DIR, "llama-server.exe")
    assert os.path.isfile(os.path.join(result.bin_dir, "cudart64_13.dll"))
    assert os.path.isfile(os.path.join(result.bin_dir, "ggml-cuda.dll"))
    assert result.backend is CUDA
    assert not os.path.exists(body)        # 본체 원본은 정리
    assert os.path.isfile(rt)              # cudart는 다음 빌드에 재사용하므로 보관


def test_cuda_install_without_companion_raises(tmp_path):
    base = str(tmp_path)
    body = _make_fake_cuda_zip(base)
    with pytest.raises(FileNotFoundError, match="cudart"):
        binaries.install_from_archive(base, body, system="Windows", backend=CUDA)
    assert os.path.isfile(body)            # 실패 시 아카이브 보존


def test_cuda_bin_dir_without_cudart_marker_is_not_installed(tmp_path):
    d = tmp_path / "bin" / CUDA_BIN_DIR
    d.mkdir(parents=True)
    (d / "llama-server.exe").write_text("exe")
    assert binaries.find_installed(str(tmp_path), "Windows", CUDA) is None
    (d / "cudart64_13.dll").write_text("rt")
    found = binaries.find_installed(str(tmp_path), "Windows", CUDA)
    assert found is not None and found.build == "b10173" and found.exe_path


def test_vulkan_and_cuda_installs_coexist_and_cleanup_is_per_backend(tmp_path):
    base = str(tmp_path)
    _make_fake_win_zip(base)                                   # vulkan b10173
    binaries.resolve_server_binary(base, system="Windows", backend=VULKAN)
    _make_fake_cuda_zip(base, "b10100")                        # cuda 구버전
    _make_fake_cudart_zip(base)
    binaries.resolve_server_binary(base, system="Windows", backend=CUDA)
    _make_fake_cuda_zip(base, "b10173")                        # cuda 신버전
    binaries.resolve_server_binary(base, system="Windows", backend=CUDA)

    bins = sorted(os.listdir(os.path.join(base, "bin")))
    assert bins == sorted([WIN_BIN_DIR, CUDA_BIN_DIR])         # vulkan 유지, cuda 구버전만 정리
    assert os.path.isfile(os.path.join(base, CUDART_ARCHIVE))  # cudart 보관


def test_resolve_cuda_uses_companion_archive_from_base_dir(tmp_path):
    """수동 배치 폴백: 본체+cudart zip만 두면 기동 시 해제된다."""
    base = str(tmp_path)
    _make_fake_cuda_zip(base)
    _make_fake_cudart_zip(base)
    result = binaries.resolve_server_binary(base, system="Windows", backend=CUDA)
    assert os.path.isfile(os.path.join(result.bin_dir, "cudart64_13.dll"))


def test_resolve_cuda_missing_reports_backend_label(tmp_path):
    with pytest.raises(FileNotFoundError, match="CUDA 13.3"):
        binaries.resolve_server_binary(str(tmp_path), system="Windows", backend=CUDA)


def test_cuda_not_supported_on_linux(tmp_path):
    with pytest.raises(RuntimeError, match="Linux"):
        binaries.find_installed(str(tmp_path), "Linux", CUDA)


def test_find_companion_archive(tmp_path):
    base = str(tmp_path)
    assert binaries.find_companion_archive(base, VULKAN) == ""
    assert binaries.find_companion_archive(base, CUDA) == ""
    rt = _make_fake_cudart_zip(base)
    assert binaries.find_companion_archive(base, CUDA) == rt


def _make_complete_cuda_install(base_dir, build, version="13.3"):
    """exe + cudart 마커까지 갖춘 완전한 CUDA 해제본을 만든다."""
    d = os.path.join(base_dir, "bin", f"win-cuda-{version}-{build}")
    os.makedirs(d)
    for name, text in (("llama-server.exe", f"exe {build}"), ("cudart64_13.dll", "rt")):
        with open(os.path.join(d, name), "w", encoding="utf-8") as f:
            f.write(text)
    return d


def test_cuda_corrupt_cudart_names_cudart_and_removes_only_cudart(tmp_path):
    """cudart zip이 손상이면 본체가 아니라 cudart를 지목하고, 손상된 cudart만 지운다 — 본체·구버전은 보존한다(점검 S-4)."""
    base = str(tmp_path)
    old_install = _make_complete_cuda_install(base, "b10100")
    body = _make_fake_cuda_zip(base)
    rt = os.path.join(base, CUDART_ARCHIVE)
    with open(rt, "wb") as f:
        f.write(b"not a zip")

    with pytest.raises(RuntimeError, match="cudart") as excinfo:
        binaries.install_from_archive(base, body, system="Windows",
                                      backend=CUDA, companion_path=rt)

    msg = str(excinfo.value)
    assert CUDART_ARCHIVE in msg
    assert os.path.basename(body) not in msg          # 본체를 잘못 지목하지 않는다
    assert os.path.isfile(body) and not os.path.exists(rt)                 # 손상된 쪽만 지운다
    assert os.path.isfile(os.path.join(old_install, "llama-server.exe"))   # 구버전 보존


def test_cuda_install_is_idempotent_without_companion_when_complete(tmp_path):
    """이미 완전한 해제본이 있으면 cudart 없이 다시 불러도 성공한다 (재해제 없음)."""
    base = str(tmp_path)
    installed = _make_complete_cuda_install(base, "b10173")
    body = _make_fake_cuda_zip(base)

    result = binaries.install_from_archive(base, body, system="Windows", backend=CUDA)

    assert result.exe_path == os.path.join(installed, "llama-server.exe")
    assert not os.path.exists(body)                   # 본체 아카이브는 회수
    with open(result.exe_path, encoding="utf-8") as f:
        assert f.read() == "exe b10173"               # 기존 해제본 그대로


def test_find_companion_archive_discriminates_versions(tmp_path):
    """CUDA 버전이 다른 cudart zip이 함께 있어도 각자 자기 버전만 고른다."""
    base = str(tmp_path)
    paths = {}
    for version in ("12.4", "13.3"):
        path = os.path.join(base, f"cudart-llama-bin-win-cuda-{version}-x64.zip")
        with zipfile.ZipFile(path, "w") as zf:
            zf.writestr("cudart64_13.dll", version)
        paths[version] = path

    assert binaries.find_companion_archive(base, cuda("12.4")) == paths["12.4"]
    assert binaries.find_companion_archive(base, cuda("13.3")) == paths["13.3"]


def test_cleanup_cuda_leaves_other_cuda_version_alone(tmp_path):
    """정리는 같은 CUDA 줄 안에서만 — 다른 줄(12.4) 설치본은 공존한다."""
    base = str(tmp_path)
    other = _make_complete_cuda_install(base, "b10100", version="12.4")

    binaries.cleanup_old_builds(base, "b10173", cuda("13.3"))

    assert os.path.isfile(os.path.join(other, "llama-server.exe"))


# ── CUDA 줄 단위 탐색·교체 (계획 S5 — 업스트림 13.3 → 13.4) ─────────────────────
LINE13 = cuda("13")


def _make_cuda_zip_for(base_dir, build, version):
    """소수 버전을 고를 수 있는 가짜 CUDA 본체 zip (루트가 평평한 실제 구조)."""
    archive = os.path.join(base_dir, f"llama-{build}-bin-win-cuda-{version}-x64.zip")
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", f"cuda exe {build} {version}")
        zf.writestr("ggml-cuda.dll", "fake dll")
    return archive


def _make_cudart_zip_for(base_dir, version):
    """소수 버전별 가짜 cudart zip — DLL 내용으로 어느 버전이 합쳐졌는지 가린다."""
    archive = os.path.join(base_dir, f"cudart-llama-bin-win-cuda-{version}-x64.zip")
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("cudart64_13.dll", f"rt {version}")
    return archive


def test_line_scan_finds_existing_13_3_install(tmp_path):
    """개발 PC 모양(bin/win-cuda-13.3-b10903 + cudart 13.3 zip) — 줄로 찾고 실제 소수 버전을 알려 준다."""
    base = str(tmp_path)
    d = _make_complete_cuda_install(base, "b10903", version="13.3")
    _make_cudart_zip_for(base, "13.3")
    for backend in (LINE13, cuda("13.4")):        # 13.4로 물어도 같은 줄의 13.3 설치본이 보인다
        found = binaries.find_installed(base, "Windows", backend)
        assert (found.build, found.cuda_version) == ("b10903", "13.3")
        assert found.exe_path == os.path.join(d, "llama-server.exe")
        shown = binaries.find_installed_exe(base, "Windows", backend)
        assert (shown.build, shown.cuda_version) == ("b10903", "13.3")
    assert binaries.find_installed(base, "Windows", cuda("12")) is None   # 다른 줄은 보지 않는다
    assert binaries.find_installed(base, "Windows", VULKAN) is None


def test_resolve_line_uses_existing_13_3_install_untouched(tmp_path):
    """기존 13.3 설치본은 그대로 쓰인다 — 라벨은 실제 버전, 같은 버전 cudart zip은 재사용 대상이라 보관."""
    base = str(tmp_path)
    d = _make_complete_cuda_install(base, "b10903", version="13.3")
    rt = _make_cudart_zip_for(base, "13.3")

    result = binaries.resolve_server_binary(base, system="Windows", backend=LINE13)

    assert result.exe_path == os.path.join(d, "llama-server.exe")
    assert result.bin_dir == d
    assert result.backend.label == "CUDA 13.3" and result.backend.cuda_version == "13.3"
    assert os.path.isfile(rt)


def test_line_scan_prefers_newer_build_then_higher_minor(tmp_path):
    base = str(tmp_path)
    _make_complete_cuda_install(base, "b10903", version="13.3")
    _make_complete_cuda_install(base, "b11312", version="13.4")
    assert binaries.find_installed_exe(base, "Windows", LINE13).cuda_version == "13.4"

    same = str(tmp_path / "same")
    os.makedirs(same)
    _make_complete_cuda_install(same, "b11312", version="13.3")
    _make_complete_cuda_install(same, "b11312", version="13.4")
    found = binaries.find_installed(same, "Windows", LINE13)
    assert (found.build, found.cuda_version) == ("b11312", "13.4")


def test_update_from_13_3_to_13_4_replaces_install_and_old_cudart(tmp_path):
    """다음 업데이트 때 13.4로 바뀐다 — 유효한 13.4 설치가 끝난 뒤에 13.3 폴더와 13.3 cudart zip을 지운다."""
    base = str(tmp_path)
    old = _make_complete_cuda_install(base, "b10903", version="13.3")
    old_rt = _make_cudart_zip_for(base, "13.3")
    body = _make_cuda_zip_for(base, "b11312", "13.4")
    new_rt = _make_cudart_zip_for(base, "13.4")

    result = binaries.install_from_archive(base, body, system="Windows",
                                           backend=LINE13, companion_path=new_rt)

    assert result.backend.label == "CUDA 13.4"
    assert result.exe_path == os.path.join(base, "bin", "win-cuda-13.4-b11312", "llama-server.exe")
    with open(os.path.join(result.bin_dir, "cudart64_13.dll"), encoding="utf-8") as f:
        assert f.read() == "rt 13.4"
    assert not os.path.exists(old) and not os.path.exists(old_rt)
    assert os.path.isfile(new_rt) and not os.path.exists(body)


def test_failed_13_4_install_keeps_13_3(tmp_path):
    """13.4 본체가 손상이면 그 손상된 본체만 지운다 — 유효한 새 버전을 확보한 뒤에만 옛 버전을 지운다."""
    base = str(tmp_path)
    old = _make_complete_cuda_install(base, "b10903", version="13.3")
    old_rt = _make_cudart_zip_for(base, "13.3")
    body = os.path.join(base, "llama-b11312-bin-win-cuda-13.4-x64.zip")
    with open(body, "wb") as f:
        f.write(b"not a zip")
    new_rt = _make_cudart_zip_for(base, "13.4")

    with pytest.raises(RuntimeError, match="손상"):
        binaries.install_from_archive(base, body, system="Windows",
                                      backend=LINE13, companion_path=new_rt)

    assert os.path.isfile(os.path.join(old, "llama-server.exe")) and os.path.isfile(old_rt)
    assert not os.path.exists(body) and os.path.isfile(new_rt)


def test_resolve_keeps_13_3_while_13_4_cudart_is_pending(tmp_path):
    """13.4 본체만 받았고 cudart는 아직(받는 중·실패)이면 멀쩡한 13.3 설치본으로 기동한다 — 아무것도 지우지 않는다.
    (소수 버전이 같은 줄로 묶이면서 생긴 경우 — 예전엔 같은 버전 cudart가 이미 있어 이 창이 없었다.)"""
    base = str(tmp_path)
    old = _make_complete_cuda_install(base, "b10903", version="13.3")
    old_rt = _make_cudart_zip_for(base, "13.3")
    body = _make_cuda_zip_for(base, "b11312", "13.4")
    part = os.path.join(base, "cudart-llama-bin-win-cuda-13.4-x64.zip.part")
    with open(part, "wb") as f:
        f.write(b"partial")

    result = binaries.resolve_server_binary(base, system="Windows", backend=LINE13)

    assert result.exe_path == os.path.join(old, "llama-server.exe")
    assert result.backend.label == "CUDA 13.3"
    assert os.path.isfile(body) and os.path.isfile(part) and os.path.isfile(old_rt)


def test_resolve_pending_13_4_without_install_reports_missing_cudart(tmp_path):
    """기댈 설치본이 없으면 예전처럼 cudart 누락을 알린다(FileNotFoundError — 결정은 미설치로 본다)."""
    base = str(tmp_path)
    body = _make_cuda_zip_for(base, "b11312", "13.4")
    with pytest.raises(FileNotFoundError, match="cudart"):
        binaries.resolve_server_binary(base, system="Windows", backend=LINE13)
    assert os.path.isfile(body)


def test_resolve_line_extracts_manual_13_4_pair_with_matching_cudart(tmp_path):
    """수동 배치 폴백도 줄 단위 — 13.4 본체에는 13.4 cudart만 합친다(남아 있는 13.3 cudart를 섞지 않는다)."""
    base = str(tmp_path)
    _make_cudart_zip_for(base, "13.3")
    _make_cuda_zip_for(base, "b11312", "13.4")
    _make_cudart_zip_for(base, "13.4")

    result = binaries.resolve_server_binary(base, system="Windows", backend=LINE13)

    assert result.backend.label == "CUDA 13.4"
    with open(os.path.join(result.bin_dir, "cudart64_13.dll"), encoding="utf-8") as f:
        assert f.read() == "rt 13.4"


def _pending_13_4_layout(base, with_old_install=True):
    """새 13.4 본체(b11312)만 받고 cudart 단계에서 취소·패널 종료한 모양 — 13.3 설치본·13.3 cudart는 그대로."""
    old = _make_complete_cuda_install(base, "b10903", version="13.3") if with_old_install else ""
    _make_cudart_zip_for(base, "13.3")
    body = _make_cuda_zip_for(base, "b11312", "13.4")
    return old, body


def test_effective_installed_reports_old_install_while_cudart_pending(tmp_path):
    """기동(resolve)과 같은 판단을 부작용 없이 — 13.3 설치본을 쓰고, cudart가 없는 13.4 본체는 대기(pending)로 알린다."""
    base = str(tmp_path)
    old, body = _pending_13_4_layout(base)
    before = (sorted(os.listdir(base)), sorted(os.listdir(os.path.join(base, "bin"))))

    state = binaries.effective_installed(base, "Windows", LINE13)

    assert (state.installed.build, state.installed.cuda_version) == ("b10903", "13.3")
    assert state.installed.exe_path == os.path.join(old, "llama-server.exe")
    assert (state.pending.build, state.pending.cuda_version, state.pending.archive_path) == ("b11312", "13.4", body)
    assert state.pending_note == "b11312(CUDA 13.4) 본체만 받음, cudart 대기 — 다운로드 탭에서 다시 받으세요"
    assert (sorted(os.listdir(base)), sorted(os.listdir(os.path.join(base, "bin")))) == before   # 해제·정리 없음
    result = binaries.resolve_server_binary(base, system="Windows", backend=LINE13)
    assert result.exe_path == state.installed.exe_path and result.backend.label == "CUDA 13.3"   # 기동도 같은 설치본


def test_effective_installed_without_old_install_has_only_pending(tmp_path):
    """기댈 설치본이 없으면 installed는 None — 기동도 cudart 누락으로 미설치 처리한다."""
    base = str(tmp_path)
    _pending_13_4_layout(base, with_old_install=False)
    state = binaries.effective_installed(base, "Windows", LINE13)
    assert state.installed is None and state.pending.build == "b11312"
    with pytest.raises(FileNotFoundError, match="cudart"):
        binaries.resolve_server_binary(base, system="Windows", backend=LINE13)


@pytest.mark.parametrize("layout", ["cudart_ready", "complete", "vulkan_archive", "empty"])
def test_effective_installed_matches_find_installed_when_nothing_pending(tmp_path, layout):
    """cudart까지 있거나(기동 때 풀린다) 완전한 설치본이면 find_installed 그대로다 — 대기 없음."""
    base = str(tmp_path)
    backend = LINE13
    if layout == "cudart_ready":
        _make_cuda_zip_for(base, "b11312", "13.4")
        _make_cudart_zip_for(base, "13.4")
    elif layout == "complete":
        _make_complete_cuda_install(base, "b11312", version="13.4")
    elif layout == "vulkan_archive":
        _make_win_zip_for(base, "b10245")
        backend = VULKAN

    state = binaries.effective_installed(base, "Windows", backend)

    assert state.installed == binaries.find_installed(base, "Windows", backend)
    assert state.pending is None and state.pending_note == ""


def test_cleanup_line_keeps_other_line_and_newer_cudart(tmp_path):
    """정리는 줄 안에서만 — 12 줄 설치본은 두고, 지금보다 높은 소수 버전 cudart(다음 설치용)도 남긴다."""
    base = str(tmp_path)
    other_line = _make_complete_cuda_install(base, "b10100", version="12.4")
    keep = _make_complete_cuda_install(base, "b10903", version="13.3")
    keep_rt = _make_cudart_zip_for(base, "13.3")
    newer_rt = _make_cudart_zip_for(base, "13.4")

    binaries.cleanup_old_builds(base, "b10903", cuda("13.3"))

    assert os.path.isdir(other_line) and os.path.isdir(keep)
    assert os.path.isfile(keep_rt) and os.path.isfile(newer_rt)


def _touch(path, text="partial"):
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)
    return path


def test_cleanup_keeps_partial_download_of_a_newer_build(tmp_path):
    """기동 때 정리가 남길 빌드 외의 .part를 모두 지우면 받다 만 새 빌드를 이어받지 못한다(S4 D17 무력화) — 남길 빌드보다
    새 빌드의 조각은 남기고, 옛 빌드 조각과 새 빌드의 완성 아카이브가 아닌 잔재만 지운다."""
    base = str(tmp_path)
    keep = _make_win_zip_for(base, "b10245")
    newer_part = _touch(os.path.join(base, "llama-b10300-bin-win-vulkan-x64.zip.part"))
    older_part = _touch(os.path.join(base, "llama-b10100-bin-win-vulkan-x64.zip.part"))
    binaries.cleanup_old_builds(base, "b10245", VULKAN)
    assert os.path.exists(keep) and os.path.exists(newer_part)
    assert not os.path.exists(older_part)


def test_cleanup_cuda_keeps_partial_of_a_newer_build_or_higher_minor(tmp_path):
    """S5에서 정리 범위가 같은 줄의 다른 소수 버전까지 넓어졌다 — 받는 중인 더 높은 소수 버전(같은 빌드)·새 빌드 조각은 남긴다."""
    base = str(tmp_path)
    _make_complete_cuda_install(base, "b10903", version="13.3")
    higher_minor = _touch(os.path.join(base, "llama-b10903-bin-win-cuda-13.4-x64.zip.part"))
    newer_build = _touch(os.path.join(base, "llama-b10950-bin-win-cuda-13.4-x64.zip.part"))
    lower_minor = _touch(os.path.join(base, "llama-b10903-bin-win-cuda-13.2-x64.zip.part"))
    older_build = _touch(os.path.join(base, "llama-b10800-bin-win-cuda-13.3-x64.zip.part"))
    binaries.cleanup_old_builds(base, "b10903", cuda("13.3"))
    assert os.path.exists(higher_minor) and os.path.exists(newer_build)
    assert not os.path.exists(lower_minor) and not os.path.exists(older_build)


def test_cleanup_cuda_drops_newer_build_partial_of_a_lower_minor(tmp_path):
    """다운로더는 줄 안에서 가장 높은 소수 버전만 받는다 — 목표(13.4)보다 낮은 소수 버전의 조각은 새 빌드라도 이어받을 일이
    없으니 지운다. 새 빌드의 같은·높은 소수 버전, 같은 빌드의 높은 소수 버전 조각만 남긴다."""
    base = str(tmp_path)
    _make_complete_cuda_install(base, "b10903", version="13.4")
    keep = [_touch(os.path.join(base, n)) for n in (
        "llama-b10950-bin-win-cuda-13.4-x64.zip.part",      # 새 빌드·같은 소수 버전
        "llama-b10950-bin-win-cuda-13.5-x64.zip.part",      # 새 빌드·높은 소수 버전
        "llama-b10903-bin-win-cuda-13.5-x64.zip.part")]     # 같은 빌드·높은 소수 버전
    drop = [_touch(os.path.join(base, n)) for n in (
        "llama-b10950-bin-win-cuda-13.3-x64.zip.part",      # 새 빌드지만 낮은 소수 버전
        "llama-b10903-bin-win-cuda-13.3-x64.zip.part",      # 같은 빌드·낮은 소수 버전
        "llama-b10800-bin-win-cuda-13.4-x64.zip.part")]     # 옛 빌드
    binaries.cleanup_old_builds(base, "b10903", cuda("13.4"))
    assert all(os.path.exists(p) for p in keep)
    assert not any(os.path.exists(p) for p in drop)


def test_install_rejects_archive_of_other_line(tmp_path):
    base = str(tmp_path)
    body = _make_cuda_zip_for(base, "b11312", "12.4")
    with pytest.raises(RuntimeError, match="형식"):
        binaries.install_from_archive(base, body, system="Windows", backend=LINE13)
    assert os.path.isfile(body)


# ── 표시용 조회: find_installed_exe (Task 13) ──────────────────────────────
def test_find_installed_exe_ignores_archive_only_newer_build(tmp_path):
    """새 아카이브만 받아둔 상태에서도 표시용 조회는 동작하는 구버전 해제본을 돌려준다.

    find_installed는 설치·정리 판정용이라 아카이브만 있는 신버전을 최고 빌드로 보므로
    exe_path가 비어 "미설치"로 보인다 — 표시용은 그 함정에 빠지면 안 된다.
    """
    base = str(tmp_path)
    old_bin = os.path.join(base, "bin", "win-vulkan-b10186")
    os.makedirs(old_bin)
    with open(os.path.join(old_bin, "llama-server.exe"), "w", encoding="utf-8") as f:
        f.write("old exe")
    _make_win_zip_for(base, "b10245")                  # 신버전은 아카이브만

    assert binaries.find_installed(base, "Windows", VULKAN).exe_path == ""   # 기존 동작
    found = binaries.find_installed_exe(base, "Windows", VULKAN)
    assert found is not None and found.build == "b10186"
    assert found.exe_path == os.path.join(old_bin, "llama-server.exe")
    assert found.archive_path == ""


def test_find_installed_exe_returns_none_without_complete_install(tmp_path):
    base = str(tmp_path)
    assert binaries.find_installed_exe(base, "Windows", VULKAN) is None
    _make_win_zip_for(base, "b10245")
    assert binaries.find_installed_exe(base, "Windows", VULKAN) is None      # 아카이브만


def test_find_installed_exe_picks_highest_complete_build(tmp_path):
    base = str(tmp_path)
    for build in ("b10186", "b10245"):
        d = os.path.join(base, "bin", f"win-vulkan-{build}")
        os.makedirs(d)
        with open(os.path.join(d, "llama-server.exe"), "w", encoding="utf-8") as f:
            f.write(build)

    assert binaries.find_installed_exe(base, "Windows", VULKAN).build == "b10245"


def test_find_installed_exe_cuda_requires_cudart_marker(tmp_path):
    """CUDA는 동반 마커(cudart DLL)까지 있어야 표시용 설치본이다."""
    base = str(tmp_path)
    d = os.path.join(base, "bin", CUDA_BIN_DIR)
    os.makedirs(d)
    with open(os.path.join(d, "llama-server.exe"), "w", encoding="utf-8") as f:
        f.write("exe")
    assert binaries.find_installed_exe(base, "Windows", CUDA) is None
    with open(os.path.join(d, "cudart64_13.dll"), "w", encoding="utf-8") as f:
        f.write("rt")
    assert binaries.find_installed_exe(base, "Windows", CUDA).build == "b10173"


def test_find_installed_exe_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError, match="Linux"):
        binaries.find_installed_exe(str(tmp_path), "Linux", CUDA)


def test_cuda_on_linux_is_refused_as_not_used_rather_than_missing(tmp_path):
    """이 프로그램은 리눅스에서 CUDA 빌드를 쓰지 않는다 — llama.cpp 릴리스에는 우분투 CUDA 빌드도 있으므로(묶음 S10) 사유는
    프리빌드가 없다가 아니라 쓰지 않는다이다."""
    with pytest.raises(RuntimeError) as refused:
        binaries.find_installed(str(tmp_path), "Linux", cuda("13"))
    assert "쓰지 않습니다" in str(refused.value) and "프리빌드가 없습니다" not in str(refused.value)
