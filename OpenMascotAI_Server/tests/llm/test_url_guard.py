# ──────────────────────────────────────────────────────────────────────────────
# tests/llm/test_url_guard.py
# 바깥으로 나가는 요청의 대상 주소 규칙(Core/llm/url_guard.py, 보안 부록 S7·S10).
# 웹 페이지 읽기는 공개 인터넷 주소만, API base_url의 http://는 이 PC·내부망 주소만. 판정한 호스트와 접속 호스트가
# 어긋나지 않게 해석 결과로 URL을 다시 조립한다. 이름 풀이는 대역으로 바꾼다. 경로는 중립값(/private-path 등)으로 둔다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest

from Core.llm import url_guard


@pytest.fixture
def names(monkeypatch):
    """이름 → 주소 표. 표에 없는 이름은 풀이 실패(OSError). IP 표기는 풀이를 거치지 않는다."""
    table = {}

    def fake_resolve(host, port):
        if host not in table:
            raise OSError("name not found")
        return list(table[host])

    monkeypatch.setattr(url_guard, "resolve_host", fake_resolve)
    return table


@pytest.mark.parametrize("ip", ["93.184.216.34", "8.8.8.8", "2606:4700:4700::1111"])
def test_public_addresses(ip):
    assert url_guard.is_public_ip(ip) is True


@pytest.mark.parametrize("ip", ["127.0.0.1", "127.8.9.1", "::1", "10.0.0.8", "172.16.3.4", "192.168.0.1",
                                "169.254.1.1", "fe80::1", "fe80::1%3", "fc00::5", "0.0.0.0", "::",
                                "224.0.0.1", "ff02::1", "100.64.0.1", "240.0.0.1", "255.255.255.255",
                                "::ffff:127.0.0.1", "::ffff:192.168.0.1", "198.18.0.1", "not-an-ip", ""])
def test_non_public_addresses(ip):
    assert url_guard.is_public_ip(ip) is False


def test_public_url_needs_http_scheme_and_public_addresses(names):
    names["news.example"] = ["93.184.216.34"]
    assert url_guard.is_public_url("https://news.example/a?b=1") is True
    assert url_guard.is_public_url("http://93.184.216.34:8080/") is True
    for bad in ("file:///etc/host-file", "ftp://news.example/x", "javascript:alert(1)", "news.example/a",
                "https://", "http://[::1", "http://news.example:99999/"):
        assert url_guard.is_public_url(bad) is False, bad


@pytest.mark.parametrize("url", ["http://127.0.0.1:3990/private-path", "http://[::1]:3545/private-path",
                                 "http://192.168.0.1/", "http://169.254.1.1/private-path", "http://0.0.0.0:3545/",
                                 "http://[::ffff:127.0.0.1]/"])
def test_public_url_rejects_local_and_private_literals(names, url):
    assert url_guard.is_public_url(url) is False


def test_public_url_rejects_names_with_any_private_address(names):
    names["intranet.example"] = ["10.1.2.3"]
    names["mixed.example"] = ["93.184.216.34", "127.0.0.1"]
    names["localhost"] = ["127.0.0.1", "::1"]
    for host in ("intranet.example", "mixed.example", "localhost", "unknown.example"):
        assert url_guard.is_public_url(f"https://{host}/private-path") is False, host


# ── 해석 결과로 다시 조립해서 판정·요청한다(보안 부록 S7 검토 1) ─────────────────

def test_normalize_url_rebuilds_a_clean_url(names):
    names["news.example"] = ["93.184.216.34"]
    scheme, host, normalized = url_guard.normalize_url("HTTPS://News.Example:8443/A/b?q=1#frag")
    assert scheme == "https" and host == "news.example"
    assert normalized == "https://news.example:8443/A/b?q=1"     # 조각(#) 제거, 포트·경로·쿼리 보존, 호스트 소문자


def test_normalize_url_rejects_backslash_or_userinfo_authority():
    for bad in ("http://news.example\\@127.0.0.1/p", "http://user@news.example/p",
                "http://user:pw@news.example/p", "https://news.example\\x/p"):
        assert url_guard.normalize_url(bad) is None, bad


def test_normalize_url_rejects_scheme_and_missing_host():
    for bad in ("ftp://news.example/p", "file:///etc/host-file", "news.example/p", "https:///p", "http://[::1"):
        assert url_guard.normalize_url(bad) is None, bad


def test_normalize_url_rejects_when_parsers_disagree_on_host(monkeypatch):
    """urlsplit과 urllib3(requests가 쓰는 해석기)이 호스트를 다르게 보면 거부한다 — 둘이 다른 곳에 접속할 수 있다."""
    monkeypatch.setattr(url_guard, "_urllib3_host", lambda u: "other.example")
    assert url_guard.normalize_url("https://news.example/p") is None


def test_normalize_url_accepts_unicode_idn_host_as_ascii():
    """유니코드 IDN 호스트는 IDNA ASCII로 바꾼 뒤 두 해석기를 비교한다 — 거부하지 않고 같은 ASCII 형태로 조립한다."""
    assert url_guard.normalize_url("https://한국.kr/p?q=1") == ("https", "xn--3e0b707e.kr", "https://xn--3e0b707e.kr/p?q=1")
    assert url_guard.normalize_url("https://Bücher.example/p")[2] == "https://xn--bcher-kva.example/p"


def test_safe_fetch_url_rebuilds_unicode_idn_host(names):
    names["xn--3e0b707e.kr"] = ["93.184.216.34"]
    assert url_guard.safe_fetch_url("https://한국.kr/p") == "https://xn--3e0b707e.kr/p"


def test_module_head_does_not_import_urllib3():
    """urllib3은 쓰는 함수 안에서 늦게 불러온다 — 관리 패널 기동(config_service가 이 모듈을 불러온다)을 늦추지 않게."""
    import ast
    import sys
    with open(url_guard.__file__, encoding="utf-8") as f:
        tree = ast.parse(f.read())
    heads = set()
    for node in tree.body:
        if isinstance(node, ast.Import):
            heads.update(a.name.split(".")[0] for a in node.names)
        elif isinstance(node, ast.ImportFrom):
            heads.add((node.module or "").split(".")[0])
    assert "urllib3" not in heads
    assert heads <= set(sys.stdlib_module_names)


def test_safe_fetch_url_returns_the_rebuilt_url_for_public_targets(names):
    names["news.example"] = ["93.184.216.34"]
    assert url_guard.safe_fetch_url("https://NEWS.example/a?b=1#x") == "https://news.example/a?b=1"
    assert url_guard.safe_fetch_url("http://news.example\\@127.0.0.1/a") is None
    names["intranet.example"] = ["10.0.0.9"]
    assert url_guard.safe_fetch_url("https://intranet.example/a") is None


def test_internal_host_accepts_loopback_private_and_link_local(names):
    names["localhost"] = ["127.0.0.1", "::1"]
    names["gpu-box"] = ["192.168.0.20"]
    names["tail.example"] = ["100.101.102.103"]
    for host in ("127.0.0.1", "::1", "10.0.0.5", "192.168.0.20", "localhost", "gpu-box", "tail.example"):
        assert url_guard.is_internal_host(host) is True, host


def test_internal_host_rejects_public_and_unknown(names):
    names["api.example"] = ["93.184.216.34"]
    names["mixed.example"] = ["192.168.0.20", "93.184.216.34"]
    for host in ("api.example", "mixed.example", "8.8.8.8", "unknown.example", "", None):
        assert url_guard.is_internal_host(host) is False, host
