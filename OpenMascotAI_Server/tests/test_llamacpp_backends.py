# Core/LlamaCpp/backends.py 커버: 백엔드별 아카이브명·폴더명·정규식·OS 지원.
import pytest

from Core.LlamaCpp import backends
from Core.LlamaCpp.backends import VULKAN, CUDA_VERSIONS, cuda


def test_vulkan_names_match_existing_rules():
    assert VULKAN.name == "vulkan" and VULKAN.label == "Vulkan" and VULKAN.cuda_version == ""
    assert VULKAN.archive_name("b10830", "Windows") == "llama-b10830-bin-win-vulkan-x64.zip"
    assert VULKAN.archive_name("b10830", "Linux") == "llama-b10830-bin-ubuntu-vulkan-x64.tar.gz"
    assert VULKAN.bin_dir_name("b10830", "Windows") == "win-vulkan-b10830"
    assert VULKAN.bin_dir_name("b10830", "Linux") == "ubuntu-vulkan-b10830"
    assert VULKAN.supported("Windows") and VULKAN.supported("Linux")
    assert not VULKAN.supported("Darwin")
    assert VULKAN.companion_re is None and VULKAN.companion_marker_glob == ""


@pytest.mark.parametrize("version", CUDA_VERSIONS)
def test_cuda_names_include_version(version):
    b = cuda(version)
    assert b.name == "cuda" and b.label == f"CUDA {version}" and b.cuda_version == version
    assert b.archive_name("b10830", "Windows") == f"llama-b10830-bin-win-cuda-{version}-x64.zip"
    assert b.bin_dir_name("b10830", "Windows") == f"win-cuda-{version}-b10830"
    assert b.supported("Windows") and not b.supported("Linux")
    assert b.companion_re.match(f"cudart-llama-bin-win-cuda-{version}-x64.zip")
    assert b.companion_marker_glob == "cudart64_*.dll"


def test_cuda_rejects_unknown_version():
    with pytest.raises(ValueError):
        cuda("11.8")


def test_archive_regex_extracts_build_and_is_anchored():
    m = VULKAN.archive_res["Windows"].match("llama-b10830-bin-win-vulkan-x64.zip")
    assert m and m.group(1) == "b10830"
    assert VULKAN.archive_res["Windows"].match("llama-b10830-bin-win-vulkan-x64.zip\n") is None
    m = cuda("13.3").archive_res["Windows"].match("llama-b10830-bin-win-cuda-13.3-x64.zip")
    assert m and m.group(1) == "b10830"
    # 12.4 백엔드는 13.3 아카이브를 잡지 않는다 (버전 분리)
    assert cuda("12.4").archive_res["Windows"].match("llama-b10830-bin-win-cuda-13.3-x64.zip") is None


def test_bin_dir_regex_separates_backends():
    assert VULKAN.bin_dir_res["Windows"].match("win-vulkan-b10830").group(1) == "b10830"
    assert VULKAN.bin_dir_res["Windows"].match("win-cuda-13.3-b10830") is None
    assert cuda("13.3").bin_dir_res["Windows"].match("win-cuda-13.3-b10830").group(1) == "b10830"
    assert cuda("13.3").bin_dir_res["Windows"].match("win-cuda-12.4-b10830") is None


def test_any_regexes_cover_residue_of_own_backend_only():
    assert VULKAN.any_archive_re.match("llama-b1-bin-win-vulkan-x64.zip.part")
    assert VULKAN.any_archive_re.match("llama-b1-bin-ubuntu-vulkan-x64.tar.gz")
    assert VULKAN.any_archive_re.match("llama-b1-bin-win-cuda-12.4-x64.zip") is None
    assert VULKAN.any_bin_dir_re.match("win-vulkan-b1.tmp")
    assert VULKAN.any_bin_dir_re.match("win-cuda-12.4-b1") is None
    c = cuda("12.4")
    assert c.any_archive_re.match("llama-b1-bin-win-cuda-12.4-x64.zip.part")
    assert c.any_archive_re.match("cudart-llama-bin-win-cuda-12.4-x64.zip") is None   # cudart는 정리 대상 아님
    assert c.any_bin_dir_re.match("win-cuda-12.4-b1.tmp")


def test_part_residue_regex_covers_all_llama_archives():
    for name in ("llama-b1-bin-win-vulkan-x64.zip.part",
                 "llama-b1-bin-ubuntu-vulkan-x64.tar.gz.part",
                 "llama-b1-bin-win-cuda-13.3-x64.zip.part",
                 "cudart-llama-bin-win-cuda-12.4-x64.zip.part"):
        assert backends.LLAMA_PART_RE.match(name), name
    assert backends.LLAMA_PART_RE.match("llama-b1-bin-win-vulkan-x64.zip") is None


def test_from_name_roundtrip():
    assert backends.from_name("vulkan") is VULKAN
    assert backends.from_name("cuda", "12.4").cuda_version == "12.4"
    with pytest.raises(ValueError):
        backends.from_name("rocm")


@pytest.mark.parametrize("backend,system", [(VULKAN, "Windows"), (VULKAN, "Linux"),
                                            *[(cuda(v), "Windows") for v in CUDA_VERSIONS]])
def test_name_builders_round_trip_through_regexes(backend, system):
    assert backend.archive_res[system].match(backend.archive_name("b10830", system)).group(1) == "b10830"
    assert backend.bin_dir_res[system].match(backend.bin_dir_name("b10830", system)).group(1) == "b10830"


def test_cuda_backends_orders_newest_first():
    assert tuple(b.cuda_version for b in backends.cuda_backends("Windows")) == ("13.3", "12.4")
    assert backends.cuda_backends("Linux") == ()


def test_newest_cuda_is_highest_version():
    assert backends.newest_cuda().cuda_version == "13.3"


def test_cuda_versions_ascending():
    assert list(CUDA_VERSIONS) == sorted(CUDA_VERSIONS, key=lambda v: tuple(map(int, v.split("."))))


def test_name_builders_reject_unsupported_os():
    """미지원 OS는 KeyError가 아니라 원인이 읽히는 ValueError로 거부한다."""
    with pytest.raises(ValueError, match="Linux"):
        cuda("13.3").archive_name("b1", "Linux")
    with pytest.raises(ValueError, match="Linux"):
        cuda("13.3").bin_dir_name("b1", "Linux")
    with pytest.raises(ValueError, match="Darwin"):
        VULKAN.archive_name("b1", "Darwin")
