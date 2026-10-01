# Core/LlamaCpp/backends.py 커버: 백엔드별 아카이브명·폴더명·정규식·OS 지원, CUDA 줄(major) 단위 탐색과 정확한 버전의 이름.
import pytest

from Core.LlamaCpp import backends
from Core.LlamaCpp.backends import CUDA_LINES, VULKAN, cuda, match_variant

# 실제 릴리스의 Windows x64 CUDA 소수 버전 — 12.4는 계속, 13 줄은 b10976까지 13.3·b10977(2026-09-15)부터 13.4.
REAL_VERSIONS = ("12.4", "13.3", "13.4")


def test_vulkan_names_match_existing_rules():
    assert VULKAN.name == "vulkan" and VULKAN.label == "Vulkan" and VULKAN.cuda_version == ""
    assert VULKAN.cuda_line == ""
    assert VULKAN.archive_name("b10830", "Windows") == "llama-b10830-bin-win-vulkan-x64.zip"
    assert VULKAN.archive_name("b10830", "Linux") == "llama-b10830-bin-ubuntu-vulkan-x64.tar.gz"
    assert VULKAN.bin_dir_name("b10830", "Windows") == "win-vulkan-b10830"
    assert VULKAN.bin_dir_name("b10830", "Linux") == "ubuntu-vulkan-b10830"
    assert VULKAN.supported("Windows") and VULKAN.supported("Linux")
    assert not VULKAN.supported("Darwin")
    assert VULKAN.companion_re is None and VULKAN.companion_marker_glob == ""


@pytest.mark.parametrize("version", REAL_VERSIONS)
def test_cuda_names_include_exact_version(version):
    b = cuda(version)
    assert b.name == "cuda" and b.label == f"CUDA {version}" and b.cuda_version == version
    assert b.cuda_line == version.split(".")[0]
    assert b.archive_name("b10830", "Windows") == f"llama-b10830-bin-win-cuda-{version}-x64.zip"
    assert b.bin_dir_name("b10830", "Windows") == f"win-cuda-{version}-b10830"
    assert b.supported("Windows") and not b.supported("Linux")
    assert b.companion_re.match(f"cudart-llama-bin-win-cuda-{version}-x64.zip")
    assert b.companion_marker_glob == "cudart64_*.dll"


def test_cuda_line_backend_has_line_label_and_no_folder_name():
    """줄 대표("13")는 소수 버전이 정해지지 않았다 — 라벨은 "CUDA 13.x", 해제 폴더명은 정확한 버전으로만 만든다."""
    line = cuda("13")
    assert line.name == "cuda" and line.cuda_line == "13" and line.cuda_version == ""
    assert line.label == "CUDA 13.x"
    assert line.archive_name("b10245", "Windows") == "llama-b10245-bin-win-cuda-13.x-x64.zip"   # 안내 문구용 예시
    with pytest.raises(ValueError):
        line.bin_dir_name("b10245", "Windows")


@pytest.mark.parametrize("bad", ["11.8", "14.0", "", "13.x", "cuda-13.3", "13.4.1"])
def test_cuda_rejects_unknown_line_or_format(bad):
    with pytest.raises(ValueError):
        cuda(bad)


def test_cuda_line_of_reads_versions_and_lines():
    """저장·전달된 값이 소수 버전("13.3")이든 줄("13")이든 같은 줄로 읽는다."""
    assert backends.cuda_line_of("13.4") == "13"
    assert backends.cuda_line_of("13.3") == "13"
    assert backends.cuda_line_of("13") == "13"
    assert backends.cuda_line_of("12.4") == "12"
    assert backends.cuda_line_text("13.3") == backends.cuda_line_text("13") == "13.x"
    with pytest.raises(ValueError):
        backends.cuda_line_of("11.8")


def test_cuda_version_key_orders_numerically():
    assert backends.cuda_version_key("13.10") > backends.cuda_version_key("13.4") > backends.cuda_version_key("13.3")
    assert backends.cuda_version_key("13.4") > backends.cuda_version_key("12.4")
    assert backends.cuda_version_key("") == ()


@pytest.mark.parametrize("backend", [cuda("13"), cuda("13.3"), cuda("13.4")])
def test_scanning_regexes_cover_whole_line_and_report_version(backend):
    """설치본·아카이브 탐색은 소수 버전과 무관하게 같은 줄을 본다 — 13.3 설치본은 13.4 백엔드로도 보인다."""
    bin_re, archive_re = backend.bin_dir_res["Windows"], backend.archive_res["Windows"]
    assert match_variant(bin_re, "win-cuda-13.3-b10903") == ("b10903", "13.3")
    assert match_variant(bin_re, "win-cuda-13.4-b11312") == ("b11312", "13.4")
    assert match_variant(archive_re, "llama-b11312-bin-win-cuda-13.4-x64.zip") == ("b11312", "13.4")
    assert match_variant(archive_re, "llama-b10903-bin-win-cuda-13.3-x64.zip") == ("b10903", "13.3")
    # 다른 줄(12.4)·arm64·우분투 CUDA 자산은 잡지 않는다 (b11312 실제 자산 이름)
    assert match_variant(bin_re, "win-cuda-12.4-b10903") is None
    assert match_variant(archive_re, "llama-b11312-bin-win-cuda-12.4-x64.zip") is None
    assert match_variant(archive_re, "llama-b11312-bin-win-cuda-13.4-arm64.zip") is None
    assert match_variant(archive_re, "llama-b11312-bin-ubuntu-cuda-13.4-x64.tar.gz") is None


def test_archive_regex_extracts_build_and_is_anchored():
    assert match_variant(VULKAN.archive_res["Windows"], "llama-b10830-bin-win-vulkan-x64.zip") == ("b10830", "")
    assert VULKAN.archive_res["Windows"].match("llama-b10830-bin-win-vulkan-x64.zip\n") is None
    assert cuda("13.4").archive_res["Windows"].match("llama-b10830-bin-win-cuda-13.4-x64.zip\n") is None
    # 12 줄 백엔드는 13 줄 아카이브를 잡지 않는다 (줄 분리)
    assert cuda("12.4").archive_res["Windows"].match("llama-b10830-bin-win-cuda-13.3-x64.zip") is None


def test_bin_dir_regex_separates_backends():
    assert match_variant(VULKAN.bin_dir_res["Windows"], "win-vulkan-b10830") == ("b10830", "")
    assert VULKAN.bin_dir_res["Windows"].match("win-cuda-13.3-b10830") is None
    assert cuda("13.3").bin_dir_res["Windows"].match("win-cuda-12.4-b10830") is None
    assert cuda("12").bin_dir_res["Windows"].match("win-vulkan-b10830") is None


def test_companion_regex_covers_line_and_reports_version():
    """cudart 규칙은 줄 단위로 버전을 잡는다 — 설치는 정확한 버전만 고르고(binaries), 잔재 판정·정리는 줄 전체를 본다."""
    rt = cuda("13.4").companion_re
    assert match_variant(rt, "cudart-llama-bin-win-cuda-13.4-x64.zip") == ("", "13.4")
    assert match_variant(rt, "cudart-llama-bin-win-cuda-13.3-x64.zip") == ("", "13.3")
    assert rt.match("cudart-llama-bin-win-cuda-12.4-x64.zip") is None
    assert rt.match("cudart-llama-bin-win-cuda-13.4-arm64.zip") is None
    assert rt.match("cudart-llama-b11312-bin-ubuntu-cuda-13.4-x64.tar.gz") is None


def test_any_regexes_cover_residue_of_own_line_only():
    assert VULKAN.any_archive_re.match("llama-b1-bin-win-vulkan-x64.zip.part")
    assert VULKAN.any_archive_re.match("llama-b1-bin-ubuntu-vulkan-x64.tar.gz")
    assert VULKAN.any_archive_re.match("llama-b1-bin-win-cuda-12.4-x64.zip") is None
    assert VULKAN.any_bin_dir_re.match("win-vulkan-b1.tmp")
    assert VULKAN.any_bin_dir_re.match("win-cuda-12.4-b1") is None
    c = cuda("12.4")
    assert c.any_archive_re.match("llama-b1-bin-win-cuda-12.4-x64.zip.part")
    assert c.any_archive_re.match("cudart-llama-bin-win-cuda-12.4-x64.zip") is None   # cudart는 본체 정리 규칙 밖
    assert c.any_bin_dir_re.match("win-cuda-12.4-b1.tmp")
    assert c.any_bin_dir_re.match("win-cuda-13.3-b1") is None
    t = cuda("13.4")
    assert match_variant(t.any_archive_re, "llama-b1-bin-win-cuda-13.3-x64.zip.part") == ("b1", "13.3")
    assert match_variant(t.any_bin_dir_re, "win-cuda-13.3-b1.tmp") == ("b1", "13.3")


def test_part_residue_regex_covers_all_llama_archives():
    for name in ("llama-b1-bin-win-vulkan-x64.zip.part",
                 "llama-b1-bin-ubuntu-vulkan-x64.tar.gz.part",
                 "llama-b1-bin-win-cuda-13.3-x64.zip.part",
                 "llama-b1-bin-win-cuda-13.4-x64.zip.part",
                 "cudart-llama-bin-win-cuda-12.4-x64.zip.part"):
        assert backends.LLAMA_PART_RE.match(name), name
    assert backends.LLAMA_PART_RE.match("llama-b1-bin-win-vulkan-x64.zip") is None


def test_with_version_gives_exact_backend_in_same_line():
    """탐색이 찾은 소수 버전으로 정확한 백엔드를 만든다 — 다른 줄로 바꾸거나 버전을 비우지는 못한다."""
    assert cuda("13").with_version("13.4").label == "CUDA 13.4"
    assert cuda("13.3").with_version("13.4").cuda_version == "13.4"
    assert VULKAN.with_version("") is VULKAN
    with pytest.raises(ValueError):
        cuda("13").with_version("12.4")
    with pytest.raises(ValueError):
        cuda("13").with_version("")
    with pytest.raises(ValueError):
        VULKAN.with_version("13.4")


def test_from_name_roundtrip():
    assert backends.from_name("vulkan") is VULKAN
    assert backends.from_name("cuda", "12.4").cuda_version == "12.4"
    assert backends.from_name("cuda", "13").label == "CUDA 13.x"
    with pytest.raises(ValueError):
        backends.from_name("rocm")


@pytest.mark.parametrize("backend,system", [(VULKAN, "Windows"), (VULKAN, "Linux"),
                                            *[(cuda(v), "Windows") for v in REAL_VERSIONS]])
def test_name_builders_round_trip_through_regexes(backend, system):
    expected = ("b10830", backend.cuda_version)
    assert match_variant(backend.archive_res[system], backend.archive_name("b10830", system)) == expected
    assert match_variant(backend.bin_dir_res[system], backend.bin_dir_name("b10830", system)) == expected


def test_cuda_backends_are_lines_newest_first():
    """기동·표시는 높은 줄부터 본다(13 → 12). 줄 대표라 소수 버전은 설치본·릴리스 자산이 정한다."""
    lines = backends.cuda_backends("Windows")
    assert tuple(b.cuda_line for b in lines) == ("13", "12")
    assert all(b.cuda_version == "" for b in lines)
    assert backends.cuda_backends("Linux") == ()


def test_newest_cuda_is_highest_line():
    newest = backends.newest_cuda()
    assert newest.cuda_line == "13" and newest.label == "CUDA 13.x"


def test_cuda_lines_ascending():
    assert list(CUDA_LINES) == sorted(CUDA_LINES, key=int)


def test_name_builders_reject_unsupported_os():
    """미지원 OS는 KeyError가 아니라 원인이 읽히는 ValueError로 거부한다."""
    with pytest.raises(ValueError, match="Linux"):
        cuda("13.4").archive_name("b1", "Linux")
    with pytest.raises(ValueError, match="Linux"):
        cuda("13.4").bin_dir_name("b1", "Linux")
    with pytest.raises(ValueError, match="Darwin"):
        VULKAN.archive_name("b1", "Darwin")
