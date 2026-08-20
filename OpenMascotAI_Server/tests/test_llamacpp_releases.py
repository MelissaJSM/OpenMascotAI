# Core/LlamaCpp/releases.py 커버: GitHub 최신 릴리즈 JSON 파싱, 자산 매칭, 빌드 번호 비교.
# 실제 네트워크 없이 urllib.request.urlopen을 가짜 응답으로 대체한다.
import io
import json

import pytest

from Core.LlamaCpp import releases


class _FakeResponse(io.BytesIO):
    """urlopen 컨텍스트 매니저 대역."""

    def __enter__(self):
        return self

    def __exit__(self, *args):
        return False


def _payload(tag="b10245", assets=None):
    if assets is None:
        assets = [
            {"name": f"llama-{tag}-bin-win-vulkan-x64.zip",
             "browser_download_url": f"https://example.com/{tag}/win.zip"},
            {"name": f"llama-{tag}-bin-ubuntu-vulkan-x64.tar.gz",
             "browser_download_url": f"https://example.com/{tag}/linux.tar.gz"},
            {"name": f"llama-{tag}-bin-win-cuda-x64.zip",
             "browser_download_url": f"https://example.com/{tag}/cuda.zip"},
        ]
    return {"tag_name": tag, "assets": assets}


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
    captured = _patch_urlopen(monkeypatch, _payload())

    rel = releases.fetch_latest_release()

    assert rel.build == "b10245"
    assert rel.win_url == "https://example.com/b10245/win.zip"
    assert rel.linux_url == "https://example.com/b10245/linux.tar.gz"
    assert captured["url"] == releases.LATEST_API_URL
    assert captured["timeout"] == 5.0
    assert captured["ua"]  # GitHub API는 User-Agent 없으면 403


def test_fetch_matches_by_suffix_even_if_prefix_changes(monkeypatch):
    """자산 접두어가 바뀌어도(파일명 조립 아님) 뒷부분 패턴으로 찾아야 한다."""
    _patch_urlopen(monkeypatch, _payload(assets=[
        {"name": "renamed-bin-win-vulkan-x64.zip",
         "browser_download_url": "https://example.com/w.zip"},
        {"name": "renamed-bin-ubuntu-vulkan-x64.tar.gz",
         "browser_download_url": "https://example.com/l.tar.gz"},
    ]))

    rel = releases.fetch_latest_release()

    assert rel.win_url == "https://example.com/w.zip"
    assert rel.linux_url == "https://example.com/l.tar.gz"


def test_fetch_raises_when_vulkan_asset_missing(monkeypatch):
    _patch_urlopen(monkeypatch, _payload(assets=[
        {"name": "llama-b10245-bin-win-cuda-x64.zip",
         "browser_download_url": "https://example.com/cuda.zip"},
    ]))

    with pytest.raises(RuntimeError):
        releases.fetch_latest_release()


def test_fetch_succeeds_with_only_one_os_asset(monkeypatch):
    """한쪽 OS 자산만 있어도 fetch는 성공 — 부재 OS 판정은 url_for가 한다."""
    _patch_urlopen(monkeypatch, _payload(assets=[
        {"name": "llama-b10245-bin-win-vulkan-x64.zip",
         "browser_download_url": "https://example.com/w.zip"},
    ]))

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
