# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_lan_addresses.py
# 이 PC의 사설 IPv4 목록(스펙 2026-10-13 control-panel-ui §4-4·§8) — psutil 응답을 대역으로 바꿔 거르기·순서·실패를 본다.
# 실제 어댑터·네트워크는 만지지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import socket
from types import SimpleNamespace

import pytest

from Core.runtime import lan_addresses as la


def _addr(address, family=socket.AF_INET):
    return SimpleNamespace(family=family, address=address, netmask=None, broadcast=None, ptp=None)


def _up(isup=True):
    return SimpleNamespace(isup=isup)


class _FakePsutil:
    def __init__(self, addrs, stats):
        self._addrs, self._stats = addrs, stats

    def net_if_addrs(self):
        return self._addrs

    def net_if_stats(self):
        return self._stats


@pytest.fixture
def fake(monkeypatch):
    """psutil·기본 경로를 대역으로 — install(어댑터 → 주소 목록, 상태, 기본 경로 주소)."""
    def install(addrs, stats=None, primary=None):
        stats = stats if stats is not None else {name: _up() for name in addrs}
        monkeypatch.setattr(la, "psutil", _FakePsutil(addrs, stats))
        monkeypatch.setattr(la, "primary_address", lambda: primary)
    return install


def test_keeps_private_ipv4_of_real_adapters_and_puts_the_primary_first(fake):
    fake({
        "Wi-Fi": [_addr("192.168.0.10"), _addr("fe80::1", socket.AF_INET6)],
        "Ethernet": [_addr("10.0.0.5")],
        "vEthernet (WSL)": [_addr("172.20.0.1")],
        "VMware Network Adapter VMnet8": [_addr("192.168.80.1")],
        "Loopback Pseudo-Interface 1": [_addr("127.0.0.1")],
        "Bluetooth Network Connection": [_addr("169.254.3.4")],
        "Public": [_addr("8.8.8.8")],
    }, primary="10.0.0.5")
    assert la.private_ipv4_addresses() == [
        {"address": "10.0.0.5", "interface": "Ethernet", "primary": True},
        {"address": "192.168.0.10", "interface": "Wi-Fi", "primary": False},
    ]


def test_skips_adapters_that_are_down_and_duplicate_addresses(fake):
    fake({"Wi-Fi": [_addr("192.168.0.10")], "Ethernet 2": [_addr("192.168.0.11")], "Other": [_addr("192.168.0.10")]},
         stats={"Wi-Fi": _up(), "Ethernet 2": _up(False), "Other": _up()})
    assert la.private_ipv4_addresses() == [{"address": "192.168.0.10", "interface": "Wi-Fi", "primary": False}]


def test_empty_when_psutil_is_missing_or_fails(monkeypatch):
    monkeypatch.setattr(la, "psutil", None)
    assert la.private_ipv4_addresses() == []

    class Broken:
        def net_if_addrs(self):
            raise OSError("boom")
    monkeypatch.setattr(la, "psutil", Broken())
    assert la.private_ipv4_addresses() == []


@pytest.mark.parametrize("address,private", [
    ("10.1.2.3", True), ("172.16.0.1", True), ("172.31.255.255", True), ("172.32.0.1", False), ("192.168.1.1", True),
    ("169.254.1.1", False), ("127.0.0.1", False), ("100.64.0.1", False), ("8.8.8.8", False), ("fe80::1", False),
    ("not-an-ip", False),
])
def test_private_range_check(address, private):
    assert la.is_private_ipv4(address) is private


@pytest.mark.parametrize("name,virtual", [
    ("vEthernet (Default Switch)", True), ("VirtualBox Host-Only Network", True), ("docker0", True), ("br-1a2b", True),
    ("Wi-Fi", False), ("이더넷", False), ("eth0", False),
])
def test_virtual_adapter_names(name, virtual):
    assert la.is_virtual(name) is virtual


def test_primary_address_is_none_without_a_route(monkeypatch):
    class NoRoute:
        def __init__(self, *args):
            pass

        def __enter__(self):
            return self

        def __exit__(self, *args):
            return False

        def connect(self, target):
            raise OSError("Network is unreachable")
    monkeypatch.setattr(la.socket, "socket", NoRoute)
    assert la.primary_address() is None
