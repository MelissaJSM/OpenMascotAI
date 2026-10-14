# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/lan_addresses.py
# 이 PC의 사설 IPv4 주소 목록 — 관리 패널 '기기 연결'의 "캐릭터 앱에 넣을 주소"(스펙 2026-10-13 control-panel-ui §4-4·§8).
# 사설 범위(10/8·172.16/12·192.168/16)만 고르고, 꺼진 어댑터와 이름으로 알 수 있는 가상 어댑터(Hyper-V·WSL 스위치,
# VMware·VirtualBox 호스트 전용망, Docker·libvirt 브리지)는 뺀다 — 다른 기기가 닿지 못하는 주소다. 이 PC가 밖으로 나갈 때
# 쓰는 주소(기본 경로)를 맨 앞에 primary로 둔다 — UDP 소켓을 connect만 해서 운영체제 경로표에 묻는다(패킷은 나가지 않는다).
# psutil이 없거나 조회가 실패하면 빈 목록이다(예외 없음 — 설정 조회를 깨지 않는다). 새 의존성 없음(psutil은 이미 requirements).
# 부르는 곳: Core/manager/routes/config.py(GET /api/config의 config.LAN_ADDRESSES).
# EN: Private IPv4 addresses of this PC for the control panel's "address to enter in the character app" — RFC 1918
#     only, skipping down adapters and virtual ones recognisable by name, with the default-route address first
#     (primary). Never raises; an empty list when psutil is missing or the lookup fails.
# ──────────────────────────────────────────────────────────────────────────────
import ipaddress
import socket

try:
    import psutil
except Exception:      # 없음·반쯤 깔린 패키지 — process_utils와 같은 규칙으로 "못 찾음"으로 낮춘다
    psutil = None

# 가상 어댑터 이름 조각(소문자 비교) — Hyper-V·WSL 가상 스위치(vEthernet …), VMware·VirtualBox 호스트 전용망, Docker·libvirt
# 브리지(br-…·virbr…·veth…), 루프백 장치.
VIRTUAL_NAME_PARTS = ("vethernet", "hyper-v", "wsl", "vmware", "vmnet", "virtualbox", "vbox", "docker", "loopback",
                      "virbr", "veth", "br-")
_PRIVATE_NETS = tuple(ipaddress.ip_network(n) for n in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16"))
# 기본 경로 조회용 목적지 — 문서용 주소(RFC 5737). UDP connect는 경로만 고르고 아무것도 보내지 않는다.
_PROBE_TARGET = ("192.0.2.1", 9)


def is_virtual(name: str) -> bool:
    """어댑터 이름이 가상 어댑터 모양인가(VIRTUAL_NAME_PARTS 중 하나가 들어 있다)."""
    low = str(name or "").lower()
    return any(part in low for part in VIRTUAL_NAME_PARTS)


def is_private_ipv4(address: str) -> bool:
    """사설 IPv4(10/8·172.16/12·192.168/16)인가 — 루프백·링크 로컬(169.254)·공인·IPv6·주소가 아닌 글은 아니다."""
    try:
        ip = ipaddress.IPv4Address(str(address))
    except ValueError:
        return False
    return any(ip in net for net in _PRIVATE_NETS)


def primary_address():
    """이 PC가 밖으로 나갈 때 쓰는 IPv4(기본 경로) — 경로가 없으면(오프라인) None."""
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
            sock.connect(_PROBE_TARGET)
            return sock.getsockname()[0]
    except OSError:
        return None


def private_ipv4_addresses() -> list:
    """[{"address", "interface", "primary"}] — 켜진 실제 어댑터의 사설 IPv4. primary(기본 경로 주소)가 맨 앞, 나머지는
    운영체제가 준 어댑터 순서. 같은 주소는 한 번만."""
    if psutil is None:
        return []
    try:
        addrs = psutil.net_if_addrs()
        stats = psutil.net_if_stats()
    except Exception:       # psutil.Error·OSError 등 — 목록이 없을 뿐 설정 조회는 계속된다
        return []
    primary = primary_address()
    found, seen = [], set()
    for name, entries in addrs.items():
        stat = stats.get(name)
        if (stat is not None and not stat.isup) or is_virtual(name):
            continue
        for entry in entries:
            address = getattr(entry, "address", "")
            if entry.family != socket.AF_INET or address in seen or not is_private_ipv4(address):
                continue
            seen.add(address)
            found.append({"address": address, "interface": str(name), "primary": address == primary})
    found.sort(key=lambda item: not item["primary"])     # 안정 정렬 — primary만 앞으로
    return found
