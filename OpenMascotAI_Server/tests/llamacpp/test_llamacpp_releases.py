# Core/LlamaCpp/releases.py 커버: GitHub 릴리즈 목록 파싱, 최신 빌드 선택, 자산 매칭, 빌드 번호 비교.
# 실제 네트워크 없이 urllib.request.urlopen을 가짜 응답으로 대체한다.
import io
import json

import pytest

from Core.LlamaCpp import releases
from Core.LlamaCpp.backends import VULKAN, cuda


class _FakeResponse(io.BytesIO):
    """urlopen 컨텍스트 매니저 대역."""

    def __enter__(self):
        return self

    def __exit__(self, *args):
        return False


def _vulkan_assets(tag):
    return [
        {"name": f"llama-{tag}-bin-win-vulkan-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/win.zip"},
        {"name": f"llama-{tag}-bin-ubuntu-vulkan-x64.tar.gz",
         "browser_download_url": f"https://example.com/{tag}/linux.tar.gz"},
        {"name": f"llama-{tag}-bin-win-cuda-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/cuda.zip"},
        {"name": f"llama-{tag}-bin-win-cuda-12.4-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/cuda124.zip"},
        {"name": f"llama-{tag}-bin-win-cuda-13.3-x64.zip",
         "browser_download_url": f"https://example.com/{tag}/cuda133.zip"},
        {"name": "cudart-llama-bin-win-cuda-12.4-x64.zip",
         "browser_download_url": "https://example.com/cudart124.zip"},
        {"name": "cudart-llama-bin-win-cuda-13.3-x64.zip",
         "browser_download_url": "https://example.com/cudart133.zip"},
        {"name": f"llama-{tag}-bin-win-cuda-13.4-arm64.zip",
         "browser_download_url": f"https://example.com/{tag}/arm.zip"},
    ]


def _release(tag, assets=None, prerelease=True, draft=False):
    return {
        "tag_name": tag,
        "prerelease": prerelease,
        "draft": draft,
        "assets": _vulkan_assets(tag) if assets is None else assets,
    }


def _patch_urlopen(monkeypatch, payload):
    captured = {}

    def fake_urlopen(req, timeout=None):
        captured["url"] = req.full_url
        captured["timeout"] = timeout
        captured["ua"] = req.get_header("User-agent")
        return _FakeResponse(json.dumps(payload).encode("utf-8"))

    monkeypatch.setattr("urllib.request.urlopen", fake_urlopen)
    return captured


def test_fetch_parses_tag_and_vulkan_asset_urls(monkeypatch):
    captured = _patch_urlopen(monkeypatch, [_release("b10245")])

    rel = releases.fetch_latest_release()

    assert rel.build == "b10245"
    assert rel.win_url == "https://example.com/b10245/win.zip"
    assert rel.linux_url == "https://example.com/b10245/linux.tar.gz"
    assert captured["url"] == releases.RELEASES_API_URL
    assert captured["timeout"] == 5.0
    assert captured["ua"]  # GitHub API는 User-Agent 없으면 403


def test_fetch_skips_semver_release_and_takes_newest_build(monkeypatch):
    """2026-08-25 업스트림 변경 회귀: 정식판 vN.N.N이 목록 맨 앞에 오고
    바이너리는 prerelease인 bNNNNN에만 있다. 빌드 태그만 후보로 삼아야 한다."""
    _patch_urlopen(monkeypatch, [
        _release("v0.3.0", prerelease=False, assets=[
            {"name": "nightly-tag.txt",
             "browser_download_url": "https://example.com/v0.3.0/nightly-tag.txt"},
        ]),
        _release("b10630"),
        _release("b10629"),
    ])

    rel = releases.fetch_latest_release()

    assert rel.build == "b10630"
    assert rel.win_url == "https://example.com/b10630/win.zip"


def test_fetch_selects_by_build_number_not_list_order(monkeypatch):
    """목록 정렬을 믿지 않는다 — 빌드 번호가 가장 큰 릴리즈를 고른다."""
    _patch_urlopen(monkeypatch,
                   [_release("b9999"), _release("b10630"), _release("b10001")])

    assert releases.fetch_latest_release().build == "b10630"


def test_fetch_falls_back_when_newest_build_has_no_vulkan_asset(monkeypatch):
    """나이틀리는 자산이 순차 업로드된다 — 아직 Vulkan 자산이 없는 최신 빌드는
    건너뛰고 그다음 빌드를 쓴다 (업로드 진행 중 확인이 실패하지 않도록)."""
    _patch_urlopen(monkeypatch, [
        _release("b10631", assets=[
            {"name": "llama-b10631-bin-win-cuda-x64.zip",
             "browser_download_url": "https://example.com/b10631/cuda.zip"},
        ]),
        _release("b10630"),
    ])

    rel = releases.fetch_latest_release()

    assert rel.build == "b10630"


def test_fetch_ignores_drafts(monkeypatch):
    _patch_urlopen(monkeypatch,
                   [_release("b10631", draft=True), _release("b10630")])

    assert releases.fetch_latest_release().build == "b10630"


def test_fetch_matches_by_suffix_even_if_prefix_changes(monkeypatch):
    """자산 접두어가 바뀌어도(파일명 조립 아님) 뒷부분 패턴으로 찾아야 한다."""
    _patch_urlopen(monkeypatch, [_release("b10245", assets=[
        {"name": "renamed-bin-win-vulkan-x64.zip",
         "browser_download_url": "https://example.com/w.zip"},
        {"name": "renamed-bin-ubuntu-vulkan-x64.tar.gz",
         "browser_download_url": "https://example.com/l.tar.gz"},
    ])])

    rel = releases.fetch_latest_release()

    assert rel.win_url == "https://example.com/w.zip"
    assert rel.linux_url == "https://example.com/l.tar.gz"


def test_fetch_raises_when_vulkan_asset_missing(monkeypatch):
    _patch_urlopen(monkeypatch, [_release("b10245", assets=[
        {"name": "llama-b10245-bin-win-cuda-x64.zip",
         "browser_download_url": "https://example.com/cuda.zip"},
    ])])

    with pytest.raises(RuntimeError):
        releases.fetch_latest_release()


def test_fetch_raises_when_no_build_release_present(monkeypatch):
    _patch_urlopen(monkeypatch, [_release("v0.3.0", prerelease=False, assets=[])])

    with pytest.raises(RuntimeError):
        releases.fetch_latest_release()


def test_fetch_raises_when_response_is_not_a_list(monkeypatch):
    """목록 API가 단건 객체(예전 /releases/latest 형태)를 주면 즉시 예외."""
    _patch_urlopen(monkeypatch, _release("b10245"))

    with pytest.raises(RuntimeError):
        releases.fetch_latest_release()


def test_fetch_succeeds_with_only_one_os_asset(monkeypatch):
    """한쪽 OS 자산만 있어도 fetch는 성공 — 부재 OS 판정은 url_for가 한다."""
    _patch_urlopen(monkeypatch, [_release("b10245", assets=[
        {"name": "llama-b10245-bin-win-vulkan-x64.zip",
         "browser_download_url": "https://example.com/w.zip"},
    ])])

    rel = releases.fetch_latest_release()

    assert rel.win_url == "https://example.com/w.zip"
    assert rel.linux_url == ""


def test_fetch_propagates_network_error(monkeypatch):
    def boom(req, timeout=None):
        raise OSError("no network")

    monkeypatch.setattr("urllib.request.urlopen", boom)

    with pytest.raises(OSError):
        releases.fetch_latest_release()


def test_url_for_selects_by_os():
    rel = releases.LatestRelease(build="b1", win_url="W", linux_url="L")
    assert rel.url_for("Windows") == "W"
    assert rel.url_for("Linux") == "L"
    with pytest.raises(RuntimeError):
        rel.url_for("Darwin")


def test_url_for_raises_when_asset_absent_for_os():
    rel = releases.LatestRelease(build="b1", win_url="W", linux_url="")
    with pytest.raises(RuntimeError):
        rel.url_for("Linux")


def test_build_number_parses_tag_or_returns_none():
    assert releases.build_number("b10245") == 10245
    assert releases.build_number("v1.2.3") is None
    assert releases.build_number("") is None


def test_fetch_parses_cuda_and_cudart_urls(monkeypatch):
    _patch_urlopen(monkeypatch, [_release("b10830")])
    rel = releases.fetch_latest_release()
    assert rel.cuda_urls == {"12.4": "https://example.com/b10830/cuda124.zip",
                             "13.3": "https://example.com/b10830/cuda133.zip"}
    assert rel.cudart_urls == {"12.4": "https://example.com/cudart124.zip",
                               "13.3": "https://example.com/cudart133.zip"}


def test_url_for_backend_selects_cuda_variant():
    rel = releases.LatestRelease(build="b1", win_url="w", linux_url="l",
                                 cuda_urls={"12.4": "c124"}, cudart_urls={"12.4": "r124"})
    assert rel.url_for("Windows") == "w"                       # 기본 = Vulkan (기존 호환)
    assert rel.url_for("Windows", VULKAN) == "w"
    assert rel.url_for("Windows", cuda("12.4")) == "c124"
    assert rel.cudart_url_for("12.4") == "r124"


def test_url_for_cuda_raises_when_missing_or_linux():
    rel = releases.LatestRelease(build="b1", win_url="w", linux_url="l")
    with pytest.raises(RuntimeError, match="CUDA 13.3"):
        rel.url_for("Windows", cuda("13.3"))
    with pytest.raises(RuntimeError, match="Linux"):
        rel.url_for("Linux", cuda("12.4"))
    with pytest.raises(RuntimeError, match="cudart"):
        rel.cudart_url_for("12.4")


def test_fetch_release_without_cuda_still_serves_vulkan(monkeypatch):
    """같은 릴리즈에 CUDA 자산이 없으면 Vulkan은 정상, CUDA url_for만 실패한다."""
    vulkan_only = _vulkan_assets("b2")[:2]
    _patch_urlopen(monkeypatch, [_release("b2", assets=vulkan_only)])
    rel = releases.fetch_latest_release()
    assert rel.url_for("Windows") == "https://example.com/b2/win.zip"
    with pytest.raises(RuntimeError):
        rel.url_for("Windows", cuda("12.4"))
