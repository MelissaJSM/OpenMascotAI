# ──────────────────────────────────────────────────────────────────────────────
# scripts/release/test_release_scripts.py
# 릴리스 스크립트(release-common.ps1·set-version.ps1·publish-release.ps1)의 판정 함수 시험 — Windows PowerShell 5.1에
# 스크립트를 도트 소싱해 함수만 부르고(gh·네트워크는 부르지 않는다) 결과를 JSON으로 받아 대조한다.
# set-version.ps1은 임시 폴더를 -Root로 줘 통째로도 돌린다.
# EN: Tests for the release scripts' pure functions, dot-sourced into Windows PowerShell 5.1 (no gh/network).
# ──────────────────────────────────────────────────────────────────────────────
import hashlib
import json
import pathlib
import subprocess

import pytest

ROOT = pathlib.Path(__file__).resolve().parents[2]
COMMON = ROOT / "scripts" / "release" / "release-common.ps1"
SET_VERSION = ROOT / "scripts" / "set-version.ps1"
PUBLISH = ROOT / "scripts" / "publish-release.ps1"
POWERSHELL = ["powershell", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass"]


def q(s) -> str:
    """파이썬 값 → PowerShell 작은따옴표 문자열."""
    return "'" + str(s).replace("'", "''") + "'"


def ps(script: pathlib.Path, body: str):
    """script를 도트 소싱한 뒤 body를 계산해 JSON으로 돌려받는다. 예외면 {'error': 메시지}."""
    cmd = (
        "$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; "
        f". {q(script)}; "
        f"try {{ $r = & {{ {body} }}; ConvertTo-Json -InputObject $r -Compress -Depth 6 }} "
        "catch { ConvertTo-Json -InputObject @{ error = $_.Exception.Message } -Compress }"
    )
    out = subprocess.run(POWERSHELL + ["-Command", cmd], capture_output=True, timeout=120)
    assert out.returncode == 0, out.stderr.decode("utf-8", "replace")
    lines = [ln for ln in out.stdout.decode("utf-8", "replace").splitlines() if ln.strip()]
    return json.loads(lines[-1])


# ── release-common.ps1 ──────────────────────────────────────────────────────

@pytest.mark.parametrize("text, expected", [
    ("1.0.1", "1.0.1"), ("v2.3.4", "2.3.4"), ("V10.0.0", "10.0.0"), (" 1.2.3 ", "1.2.3"), ("0.9.9", "0.9.9"),
])
def test_normalized_version_accepts(text, expected):
    assert ps(COMMON, f"Get-NormalizedVersion {q(text)}") == expected


@pytest.mark.parametrize("text", ["", "v", "1.0", "1.0.0.1", "1.0.0-beta", "01.0.0", "a.b.c"])
def test_normalized_version_rejects(text):
    assert "x.y.z" in ps(COMMON, f"Get-NormalizedVersion {q(text)}")["error"]


def test_release_asset_names():
    assert ps(COMMON, "Get-ReleaseAssetNames -Version 'v1.2.3'") == [
        "OpenMascotAI-v1.2.3-win64.zip", "OpenMascotAI-v1.2.3-win64.zip.sha256",
        "OpenMascotAI-server-v1.2.3.zip", "OpenMascotAI-server-v1.2.3.zip.sha256"]


def test_asset_names_match_package_release_script():
    src = (ROOT / "scripts" / "package-release.ps1").read_text(encoding="utf-8-sig")
    assert '$zipName = "OpenMascotAI-v$Version-win64.zip"' in src
    assert '$serverZipName = "OpenMascotAI-server-v$Version.zip"' in src


# ── set-version.ps1: 함수 ───────────────────────────────────────────────────

def _set_in(tmp_path, content: bytes, pattern_var: str, version: str):
    f = tmp_path / "in.txt"
    f.write_bytes(content)
    return ps(SET_VERSION, f"Set-VersionInText -Text ([IO.File]::ReadAllText({q(f)})) -Pattern ${pattern_var} -Version {q(version)}")


def test_set_version_in_text_client_keeps_crlf(tmp_path):
    got = _set_in(tmp_path, b"a: 1\r\n  bundleVersion: 1.0.0\r\n  b: 2\r\n", "ClientVersionPattern", "1.0.1")
    assert got == "a: 1\r\n  bundleVersion: 1.0.1\r\n  b: 2\r\n"


def test_set_version_in_text_client_lf(tmp_path):
    got = _set_in(tmp_path, b"PlayerSettings:\n  bundleVersion: 1.0.0\n  x: 1\n", "ClientVersionPattern", "2.0.0")
    assert got == "PlayerSettings:\n  bundleVersion: 2.0.0\n  x: 1\n"


def test_set_version_in_text_server(tmp_path):
    got = _set_in(tmp_path, b'"""doc"""\n# c\n__version__ = "1.0.0"\n', "ServerVersionPattern", "1.0.1")
    assert got == '"""doc"""\n# c\n__version__ = "1.0.1"\n'


@pytest.mark.parametrize("content", [b"no version here\n", b"  bundleVersion: 1.0.0\n  bundleVersion: 1.0.0\n"])
def test_set_version_in_text_needs_exactly_one_line(tmp_path, content):
    assert "정확히 하나" in _set_in(tmp_path, content, "ClientVersionPattern", "1.0.1")["error"]


def test_write_atomic_keeps_bom_and_leaves_no_tmp(tmp_path):
    f = tmp_path / "v.py"
    f.write_bytes(b"\xef\xbb\xbf" + b'__version__ = "1.0.0"\r\n')
    got = ps(SET_VERSION, f"$r = Read-TextFile {q(f)}; "
                          f"Write-TextFileAtomic -Path {q(f)} -Text ($r.Text -replace '1\\.0\\.0','1.0.1') -Bom $r.Bom; $r.Bom")
    assert got is True
    assert f.read_bytes() == b"\xef\xbb\xbf" + b'__version__ = "1.0.1"\r\n'
    assert not (tmp_path / "v.py.tmp").exists()


# ── set-version.ps1: 통째로 ─────────────────────────────────────────────────

def _fake_repo(tmp_path, server_line=b'__version__ = "1.0.0"\n'):
    c = tmp_path / "OpenMascotAI_Client" / "ProjectSettings"
    s = tmp_path / "OpenMascotAI_Server" / "Core"
    c.mkdir(parents=True)
    s.mkdir(parents=True)
    (c / "ProjectSettings.asset").write_bytes(b"PlayerSettings:\n  bundleVersion: 1.0.0\n  other: 1\n")
    (s / "__version__.py").write_bytes(b'"""doc"""\n' + server_line)
    return c / "ProjectSettings.asset", s / "__version__.py"


def _run_set_version(root, version):
    return subprocess.run(POWERSHELL + ["-File", str(SET_VERSION), "-Version", version, "-Root", str(root)],
                          capture_output=True, timeout=120)


def test_set_version_updates_both_files(tmp_path):
    cf, sf = _fake_repo(tmp_path)
    r = _run_set_version(tmp_path, "v1.0.1")
    assert r.returncode == 0, r.stderr.decode("utf-8", "replace")
    assert cf.read_bytes() == b"PlayerSettings:\n  bundleVersion: 1.0.1\n  other: 1\n"
    assert sf.read_bytes() == b'"""doc"""\n__version__ = "1.0.1"\n'


def test_set_version_writes_nothing_when_one_file_is_wrong(tmp_path):
    cf, _ = _fake_repo(tmp_path, server_line=b"VERSION = 1\n")
    before = cf.read_bytes()
    assert _run_set_version(tmp_path, "1.0.1").returncode != 0
    assert cf.read_bytes() == before


def test_set_version_rejects_bad_version(tmp_path):
    cf, _ = _fake_repo(tmp_path)
    before = cf.read_bytes()
    assert _run_set_version(tmp_path, "1.0").returncode != 0
    assert cf.read_bytes() == before
