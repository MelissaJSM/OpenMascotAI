# Core/manager/update/feed.py — GitHub latest 릴리스 → 서버 zip/sha256 자산, 피드 오버라이드·스킴 규칙.
import io
import json

import pytest

from Core.manager.update import feed


class _Resp(io.BytesIO):
    def __enter__(self): return self
    def __exit__(self, *a): return False


def _payload(tag="v1.2.6", assets=None):
    if assets is None:
        assets = [
            {"name": "OpenMascotAI-v1.2.6-win64.zip", "size": 100,
             "browser_download_url": "https://e/client.zip"},
            {"name": "OpenMascotAI-server-v1.2.6.zip.sha256", "size": 96,
             "browser_download_url": "https://e/server.zip.sha256"},
            {"name": "OpenMascotAI-server-v1.2.6.zip", "size": 12345,
             "browser_download_url": "https://e/server.zip"},
        ]
    return {"tag_name": tag, "assets": assets}


def _patch(monkeypatch, payload):
    cap = {}
    def fake(req, timeout=None):
        cap["url"] = req.full_url; cap["ua"] = req.get_header("User-agent"); cap["timeout"] = timeout
        return _Resp(json.dumps(payload).encode("utf-8"))
    monkeypatch.setattr("urllib.request.urlopen", fake)
    return cap


def test_fetch_picks_server_assets_only(monkeypatch):
    cap = _patch(monkeypatch, _payload())
    info = feed.fetch_latest(feed.LATEST_API_URL)
    assert info.tag == "v1.2.6"
    assert info.zip_url == "https://e/server.zip" and info.zip_name == "OpenMascotAI-server-v1.2.6.zip"
    assert info.zip_size == 12345 and info.sha_url == "https://e/server.zip.sha256"
    assert cap["url"] == feed.LATEST_API_URL and cap["ua"] and cap["timeout"] == 5.0


def test_fetch_without_sidecar_has_empty_sha_url(monkeypatch):
    _patch(monkeypatch, _payload(assets=[{"name": "OpenMascotAI-server-v1.0.0.zip", "size": 1,
                                          "browser_download_url": "https://e/s.zip"}]))
    assert feed.fetch_latest(feed.LATEST_API_URL).sha_url == ""


def test_fetch_raises_when_server_zip_missing(monkeypatch):
    """최신 릴리스에 서버 zip이 없으면 IncompleteRelease(RuntimeError) — 업데이트 서비스가 no_release로 알린다(U11)."""
    _patch(monkeypatch, _payload(assets=[{"name": "OpenMascotAI-v1.2.6-win64.zip",
                                          "browser_download_url": "https://e/c.zip"}]))
    with pytest.raises(feed.IncompleteRelease):
        feed.fetch_latest(feed.LATEST_API_URL)
    assert issubclass(feed.IncompleteRelease, RuntimeError)


def test_fetch_propagates_network_error(monkeypatch):
    monkeypatch.setattr("urllib.request.urlopen", lambda req, timeout=None: (_ for _ in ()).throw(OSError("no net")))
    with pytest.raises(OSError):
        feed.fetch_latest(feed.LATEST_API_URL)


def test_fetch_raises_when_response_is_not_an_object(monkeypatch):
    _patch(monkeypatch, [])
    with pytest.raises(RuntimeError):
        feed.fetch_latest(feed.LATEST_API_URL)


def test_feed_url_default_and_override():
    assert feed.feed_url({}) == (feed.LATEST_API_URL, False)
    assert feed.feed_url({feed.FEED_ENV: " file:///C:/t/latest.json "}) == ("file:///C:/t/latest.json", True)
    assert feed.feed_url({feed.FEED_ENV: ""}) == (feed.LATEST_API_URL, False)


def test_url_allowed_https_only_unless_override():
    assert feed.url_allowed("https://github.com/x.zip", False)
    assert not feed.url_allowed("http://github.com/x.zip", False)
    assert not feed.url_allowed("file:///C:/x.zip", False)
    assert feed.url_allowed("file:///C:/x.zip", True)
    assert feed.url_allowed("http://127.0.0.1/x.zip", True)
    assert not feed.url_allowed("", True)


def test_fetch_carries_https_release_page_only(monkeypatch):
    """릴리스 페이지(html_url)를 싣는다 — 웹 "변경 내용 보기" 링크(조사 A8 #14). https가 아니면 버리고, 없으면 ""."""
    payload = _payload()
    payload["html_url"] = "https://github.com/MelissaJSM/OpenMascotAI/releases/tag/v1.2.6"
    _patch(monkeypatch, payload)
    assert feed.fetch_latest(feed.LATEST_API_URL).html_url == payload["html_url"]
    payload["html_url"] = "javascript:alert(1)"
    _patch(monkeypatch, payload)
    assert feed.fetch_latest(feed.LATEST_API_URL).html_url == ""
    _patch(monkeypatch, _payload())
    assert feed.fetch_latest(feed.LATEST_API_URL).html_url == ""
