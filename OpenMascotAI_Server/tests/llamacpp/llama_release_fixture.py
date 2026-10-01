# ──────────────────────────────────────────────────────────────────────────────
# tests/llamacpp/llama_release_fixture.py
# 실제 llama.cpp GitHub 릴리스 자산 이름 목록(2026-10-01 GitHub API로 확인) — 테스트 모듈이 아니라 공용 픽스처.
# tests/llamacpp/test_llamacpp_releases.py와 tests/manager/test_downloads.py가 함께 쓴다.
# EN: Real llama.cpp release asset names (checked via the GitHub API on 2026-10-01), shared by the releases
#     and download-job tests. release() builds one releases-list entry with only the fields the parser reads
#     (tag_name, prerelease, draft, asset name and browser_download_url) — size/digest/state are left out.
# ──────────────────────────────────────────────────────────────────────────────

DOWNLOAD_BASE = "https://github.com/ggml-org/llama.cpp/releases/download"

# b11243(2026-09-29, 점검 보고서가 본 릴리스)과 b11312(2026-10-01 최신)의 자산 — 태그만 다르고 이름 꼴이 같다.
# Windows x64 CUDA는 12.4·13.4뿐이고, 13.4 arm64와 우분투 CUDA(12.8·13.4, cudart에 빌드 번호가 붙는다)도 함께 있다.
ASSETS_13_4 = (
    "cudart-llama-{tag}-bin-ubuntu-cuda-12.8-x64.tar.gz",
    "cudart-llama-{tag}-bin-ubuntu-cuda-13.4-arm64.tar.gz",
    "cudart-llama-{tag}-bin-ubuntu-cuda-13.4-x64.tar.gz",
    "cudart-llama-bin-win-cuda-12.4-x64.zip",
    "cudart-llama-bin-win-cuda-13.4-arm64.zip",
    "cudart-llama-bin-win-cuda-13.4-x64.zip",
    "llama-{tag}-bin-android-arm64-snapdragon.tar.gz",
    "llama-{tag}-bin-android-arm64.tar.gz",
    "llama-{tag}-bin-linux-arm64-snapdragon.tar.gz",
    "llama-{tag}-bin-macos-arm64.tar.gz",
    "llama-{tag}-bin-macos-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-arm64.tar.gz",
    "llama-{tag}-bin-ubuntu-cuda-12.8-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-cuda-13.4-arm64.tar.gz",
    "llama-{tag}-bin-ubuntu-cuda-13.4-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-openvino-2026.4-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-rocm-10.0-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-s390x.tar.gz",
    "llama-{tag}-bin-ubuntu-sycl-fp16-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-sycl-fp32-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-vulkan-arm64.tar.gz",
    "llama-{tag}-bin-ubuntu-vulkan-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-x64.tar.gz",
    "llama-{tag}-bin-win-cpu-arm64.zip",
    "llama-{tag}-bin-win-cpu-x64.zip",
    "llama-{tag}-bin-win-cuda-12.4-x64.zip",
    "llama-{tag}-bin-win-cuda-13.4-arm64.zip",
    "llama-{tag}-bin-win-cuda-13.4-x64.zip",
    "llama-{tag}-bin-win-opencl-adreno-arm64.zip",
    "llama-{tag}-bin-win-openvino-2026.4-x64.zip",
    "llama-{tag}-bin-win-rocm-10.0-x64.zip",
    "llama-{tag}-bin-win-sycl-x64.zip",
    "llama-{tag}-bin-win-vulkan-x64.zip",
    "llama-{tag}-ui.tar.gz",
    "llama-{tag}-xcframework.zip",
)

# b10903(2026-09-11) — 개발 PC 설치본(win-cuda-13.3-b10903)의 빌드. Windows x64 CUDA는 12.4·13.3이고 13.4는 arm64뿐이다.
ASSETS_13_3 = (
    "cudart-llama-bin-win-cuda-12.4-x64.zip",
    "cudart-llama-bin-win-cuda-13.3-x64.zip",
    "cudart-llama-bin-win-cuda-13.4-arm64.zip",
    "llama-{tag}-bin-android-arm64.tar.gz",
    "llama-{tag}-bin-macos-arm64.tar.gz",
    "llama-{tag}-bin-macos-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-arm64.tar.gz",
    "llama-{tag}-bin-ubuntu-openvino-2026.3.1-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-rocm-10.0-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-s390x.tar.gz",
    "llama-{tag}-bin-ubuntu-sycl-fp16-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-sycl-fp32-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-vulkan-arm64.tar.gz",
    "llama-{tag}-bin-ubuntu-vulkan-x64.tar.gz",
    "llama-{tag}-bin-ubuntu-x64.tar.gz",
    "llama-{tag}-bin-win-cpu-arm64.zip",
    "llama-{tag}-bin-win-cpu-x64.zip",
    "llama-{tag}-bin-win-cuda-12.4-x64.zip",
    "llama-{tag}-bin-win-cuda-13.3-x64.zip",
    "llama-{tag}-bin-win-cuda-13.4-arm64.zip",
    "llama-{tag}-bin-win-opencl-adreno-arm64.zip",
    "llama-{tag}-bin-win-openvino-2026.3.1-x64.zip",
    "llama-{tag}-bin-win-rocm-10.0-x64.zip",
    "llama-{tag}-bin-win-sycl-x64.zip",
    "llama-{tag}-bin-win-vulkan-x64.zip",
    "llama-{tag}-ui.tar.gz",
    "llama-{tag}-xcframework.zip",
)


def asset_url(tag: str, name: str) -> str:
    """자산의 browser_download_url — GitHub가 주는 꼴(…/releases/download/<태그>/<파일명>)."""
    return f"{DOWNLOAD_BASE}/{tag}/{name}"


def release(tag: str, names, prerelease: bool = True, draft: bool = False) -> dict:
    """릴리스 목록 API(/repos/ggml-org/llama.cpp/releases) 항목 한 건 — 파서(releases.py)가 읽는 필드만 싣는다
    (tag_name·prerelease·draft와 자산의 이름·URL, size·digest·state 등은 뺐다). 이름의 {tag}를 태그로 채운다."""
    assets = [n.format(tag=tag) for n in names]
    return {"tag_name": tag, "prerelease": prerelease, "draft": draft,
            "assets": [{"name": n, "browser_download_url": asset_url(tag, n)} for n in assets]}
