# ──────────────────────────────────────────────────────────────────────────────
# Core/llm/url_guard.py
# 바깥으로 나가는 요청의 대상 주소 규칙(보안 부록 S7·S10).
#   · normalize_url: 요청에 쓸 URL을 해석 결과로 다시 조립한다 — 판정한 호스트와 실제 접속 호스트가 어긋나지 않게.
#     http/https만, authority에 역슬래시·사용자 정보(@)가 있으면 거부, IDNA ASCII로 바꾼 urlsplit 호스트와 urllib3이
#     보는 호스트가 다르면 거부(urllib3은 쓰는 함수 안에서 늦게 불러온다),
#     호스트는 IDNA ASCII·소문자로, 포트·경로·쿼리는 보존, 조각(#)·사용자 정보는 버린다.
#   · safe_fetch_url: normalize_url에 더해 호스트가 풀리는 주소가 전부 공개 인터넷일 때만 그 조립한 URL을 돌려준다
#     (루프백·사설·링크로컬·예약·멀티캐스트·공유(CGNAT)·미지정 주소는 거부). 웹 페이지 읽기·리다이렉트 단계마다 쓴다.
#   · is_internal_host: API base_url의 http://는 이 PC·내부망(공개 인터넷이 아닌 주소)만 — 키가 평문으로 바깥에 나가지 않게.
# 호스트 이름은 resolve_host(getaddrinfo)로 풀어 실제 주소로 판정한다(축약 표기도 풀이 결과로 걸린다). IP 표기는 풀지 않는다.
# 호출처: Core/llm/rag_search.py(본문 추출)·Core/manager/config_service.py(API base_url 검증·정규화).
# EN: Destination-address rules for outbound requests. normalize_url rebuilds the request URL from the parsed
#     result so the host that is checked is the host that is dialed (http/https only; reject authorities with a
#     backslash or userinfo, or where urlsplit and urllib3 disagree on the host; IDNA/lowercase host; keep port,
#     path, query; drop fragment/userinfo). safe_fetch_url also requires the host to resolve to public internet
#     addresses only (used per redirect hop). is_internal_host keeps plain-http API base URLs on this PC / the LAN.
# ──────────────────────────────────────────────────────────────────────────────
import ipaddress
import socket
from urllib.parse import urlsplit, urlunsplit

FETCH_SCHEMES = ("http", "https")
_DEFAULT_PORT = {"http": 80, "https": 443}


def _ip(text):
    """IP 표기면 ipaddress 객체(IPv6 영역 표기 %n은 뗀다), 아니면 None."""
    try:
        return ipaddress.ip_address(str(text).split("%", 1)[0])
    except ValueError:
        return None


def resolve_host(host: str, port: int) -> list:
    """호스트 이름을 IP 문자열 목록으로 푼다(socket.getaddrinfo). 풀리지 않으면 OSError."""
    return sorted({info[4][0] for info in socket.getaddrinfo(host, port, type=socket.SOCK_STREAM)})


def _addresses(host: str, port: int) -> list:
    """IP 표기는 그대로, 이름은 resolve_host로 푼 주소 목록. 풀이 실패는 빈 목록."""
    if _ip(host) is not None:
        return [host]
    try:
        return resolve_host(host, port)
    except (OSError, UnicodeError, ValueError):
        return []


def is_public_ip(text) -> bool:
    """공개 인터넷 주소인지 — 루프백·사설·링크로컬·예약·멀티캐스트·미지정·공유(CGNAT) 대역과 그것을 담은 IPv4 매핑 주소는 False."""
    ip = _ip(text)
    if ip is None:
        return False
    mapped = getattr(ip, "ipv4_mapped", None)
    if mapped is not None:
        ip = mapped
    if (ip.is_loopback or ip.is_private or ip.is_link_local or ip.is_reserved
            or ip.is_multicast or ip.is_unspecified):
        return False
    return ip.is_global


def _idna_host(host: str):
    """호스트를 요청에 그대로 쓸 ASCII 형태로 — IP 표기는 그대로, 이름은 IDNA ASCII. 바꿀 수 없으면 None."""
    if _ip(host) is not None:
        return host
    try:
        return host.encode("idna").decode("ascii")
    except (UnicodeError, UnicodeDecodeError):
        return host if (host.isascii() and host == host.strip() and " " not in host) else None


def _urllib3_host(url: str):
    """urllib3(parse_url, requests가 쓰는 해석기)이 보는 호스트 — IDN은 IDNA ASCII로 준다.
    urllib3은 여기서 늦게 불러온다(이 모듈을 부르는 관리 패널 기동을 늦추지 않게)."""
    from urllib3.util import parse_url
    return parse_url(url).host


def _host_agrees(url: str, ascii_host: str) -> bool:
    """IDNA ASCII로 바꾼 urlsplit 호스트와 urllib3이 본 호스트가 같은지 — 다르면 거부한다.
    IPv6 괄호·대소문자 차이는 무시한다."""
    try:
        other = _urllib3_host(url)
    except Exception:          # noqa: BLE001 — LocationParseError 등 어떤 해석 실패도 '불일치'로 본다
        return False
    return (other or "").strip("[]").lower() == ascii_host.strip("[]").lower()


def normalize_url(url):
    """요청에 쓸 URL을 해석 결과로 다시 조립해 (scheme, host, 조립한_URL)로 돌려준다. 쓸 수 없으면 None.

    거부: http/https가 아님 / authority에 역슬래시·사용자 정보(@) / 호스트 없음 / 호스트를 ASCII로 못 바꿈 /
    IDNA ASCII로 바꾼 호스트를 두 해석기가 다르게 봄(유니코드 IDN은 ASCII로 바꾼 뒤 비교하므로 통과한다).
    host는 소문자 ASCII(IDNA), 괄호 없음. 조립한 URL은 사용자 정보·조각(#)을 버리고 IPv6는 괄호로 감싸며
    포트·경로·쿼리는 그대로 둔다.
    """
    try:
        parts = urlsplit(str(url or ""))
        port = parts.port
    except ValueError:
        return None
    scheme = parts.scheme.lower()
    if scheme not in FETCH_SCHEMES:
        return None
    if "\\" in parts.netloc or "@" in parts.netloc:
        return None
    host = parts.hostname
    if not host:
        return None
    ascii_host = _idna_host(host)
    if ascii_host is None or not _host_agrees(url, ascii_host):
        return None
    netloc = f"[{ascii_host}]" if ":" in ascii_host else ascii_host
    if port is not None:
        netloc += f":{port}"
    return scheme, ascii_host, urlunsplit((scheme, netloc, parts.path, parts.query, ""))


def safe_fetch_url(url):
    """웹 페이지를 읽어도 되는 주소면 요청에 쓸(조립한) URL, 아니면 None.
    normalize_url을 통과하고, 호스트가 풀리는 주소가 하나 이상이며 전부 공개 주소일 때만."""
    norm = normalize_url(url)
    if norm is None:
        return None
    scheme, host, normalized = norm
    addresses = _addresses(host, urlsplit(normalized).port or _DEFAULT_PORT[scheme])
    if not addresses or not all(is_public_ip(a) for a in addresses):
        return None
    return normalized


def is_public_url(url) -> bool:
    """웹 페이지를 읽어도 되는 주소인지 — safe_fetch_url이 URL을 돌려주면 True."""
    return safe_fetch_url(url) is not None


def is_internal_host(host) -> bool:
    """host가 이 PC나 내부망만 가리키는지(풀리는 주소가 하나 이상이고 공개 주소가 하나도 없을 때) — 풀리지 않으면 False."""
    if not host:
        return False
    addresses = _addresses(str(host), 0)
    return bool(addresses) and not any(is_public_ip(a) for a in addresses)
