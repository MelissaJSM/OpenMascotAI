# Core/manager/update/semver.py — 릴리스 태그/앱 버전 파싱·비교 (클라이언트 SemVer.cs와 같은 규칙).
import pytest

from Core.manager.update.semver import SemVer, display


@pytest.mark.parametrize("text,expected", [
    ("v1.2.6", (1, 2, 6)), ("1.2.6", (1, 2, 6)), ("V1.2.6", (1, 2, 6)),
    ("1.2", (1, 2, 0)), ("v2", (2, 0, 0)), ("1.2.6-beta.1", (1, 2, 6)),
    ("1.2.6+build7", (1, 2, 6)), (" v1.2.6 ", (1, 2, 6)),
])
def test_parse_accepts(text, expected):
    v = SemVer.parse(text)
    assert v is not None and (v.major, v.minor, v.patch) == expected


@pytest.mark.parametrize("text", ["", None, "abc", "1.2.3.4", "1..2", "-1.0", "v", "1.x", "nightly"])
def test_parse_rejects(text):
    assert SemVer.parse(text) is None


def test_parse_rejects_non_ascii_digits():
    assert SemVer.parse("١.٢.٣") is None


def test_lt_against_non_semver_raises_typeerror():
    with pytest.raises(TypeError):
        SemVer(1, 0, 0) < "1.0.0"


def test_compare_numeric_not_lexical():
    assert SemVer(1, 2, 10) > SemVer(1, 2, 9)
    assert SemVer(1, 10, 0) > SemVer(1, 9, 9)
    assert SemVer(2, 0, 0) > SemVer(1, 99, 99)
    assert SemVer(1, 2, 5) < SemVer(1, 2, 6)
    assert SemVer.parse("v1.2.6") == SemVer.parse("1.2.6")


def test_str_and_display():
    assert str(SemVer(1, 2, 6)) == "1.2.6"
    assert display("1.2.6") == "v1.2.6"
    assert display("v1.2.6") == "v1.2.6"
    assert display("nightly") == "nightly"
    assert display("") == ""
    assert display(None) == ""
