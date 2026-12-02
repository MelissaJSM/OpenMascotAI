# ──────────────────────────────────────────────────────────────────────────────
# scripts/release/test_release_scripts.py
# 릴리스 스크립트(release-common.ps1·set-version.ps1·publish-release.ps1)의 판정 함수 시험 — Windows PowerShell 5.1에
# 스크립트를 도트 소싱해 함수만 부르고(gh·네트워크는 부르지 않는다) 결과를 JSON으로 받아 대조한다.
# set-version.ps1은 임시 폴더를 -Root로 줘 통째로도 돌린다.
# publish-release.ps1의 본 흐름은 진짜 gh 대신 가짜 gh(인수를 적고 정해 둔 답을 내는 .cmd)와, 임시 git 저장소·
# 로컬 bare 원격(url.insteadOf로 https://github.com/<저장소>.git 을 가로챔)으로 오프라인에서 돌린다 — 네트워크 없음.
# EN: Tests for the release scripts' pure functions, dot-sourced into Windows PowerShell 5.1 (no gh/network); the
#     publish main flow runs offline against a fake gh and a local bare remote.
# ──────────────────────────────────────────────────────────────────────────────
import hashlib
import json
import os
import pathlib
import shutil
import stat
import subprocess
import sys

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


def text(b: bytes) -> str:
    """PowerShell 출력 바이트 → 글자. UTF-8 줄과 콘솔 코드 페이지(이 PC는 CP949) 줄이 섞일 수 있어 줄마다 고른다."""
    out = []
    for ln in b.split(b"\n"):
        try:
            out.append(ln.decode("utf-8"))
        except UnicodeDecodeError:
            out.append(ln.decode("cp949", "replace"))
    return "\n".join(out)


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


def test_set_version_restores_first_file_when_second_write_fails(tmp_path):
    # 서버 파일(두 번째로 쓰는 파일)을 읽기 전용으로 두면 File.Replace 가 UnauthorizedAccessException 으로 실패한다.
    cf, sf = _fake_repo(tmp_path)
    c_before, s_before = cf.read_bytes(), sf.read_bytes()
    probe = str(sf) + ".probe"
    os.chmod(sf, stat.S_IREAD)
    try:
        # 이 PC에서 정말 그 이유로 실패하는지 먼저 확인한다(실패 원인이 다른 데 있으면 시험이 무의미).
        why = ps(SET_VERSION, f"[IO.File]::WriteAllText({q(probe)}, 'x'); "
                              f"try {{ [IO.File]::Replace({q(probe)}, {q(sf)}, [NullString]::Value); 'replaced' }} "
                              "catch { $_.Exception.InnerException.GetType().FullName } "
                              f"finally {{ Remove-Item -LiteralPath {q(probe)} -Force -ErrorAction SilentlyContinue }}")
        assert why == "System.UnauthorizedAccessException"
        r = _run_set_version(tmp_path, "1.0.1")
    finally:
        os.chmod(sf, stat.S_IREAD | stat.S_IWRITE)
    err = text(r.stderr)
    assert r.returncode != 0
    assert "Replace" in err, err                   # 바꿔치기(두 번째 파일)에서 실패했다
    assert cf.read_bytes() == c_before             # 먼저 쓴 클라이언트 파일은 되돌려졌다
    assert sf.read_bytes() == s_before
    assert not list(tmp_path.rglob("*.tmp"))       # 남은 임시 파일 없음


# ── publish-release.ps1 ─────────────────────────────────────────────────────

def _zip_with_sidecar(tmp_path, name="OpenMascotAI-v1.0.0-win64.zip", content=b"zip-bytes", sidecar=None):
    z = tmp_path / name
    z.write_bytes(content)
    h = hashlib.sha256(content).hexdigest()
    (tmp_path / (name + ".sha256")).write_text(sidecar if sidecar is not None else f"{h}  {name}\n", encoding="utf-8")
    return z, h


def _sidecar(z):
    return ps(PUBLISH, f"Test-Sidecar -ZipPath {q(z)} -ShaPath {q(str(z) + '.sha256')}")


def test_sidecar_ok(tmp_path):
    z, h = _zip_with_sidecar(tmp_path)
    r = _sidecar(z)
    assert r["Ok"] is True and r["Hash"] == h


def test_sidecar_accepts_binary_marker_and_uppercase(tmp_path):
    h = hashlib.sha256(b"zip-bytes").hexdigest()
    z, _ = _zip_with_sidecar(tmp_path, sidecar=f"{h.upper()} *OpenMascotAI-v1.0.0-win64.zip\n")
    assert _sidecar(z)["Ok"] is True


@pytest.mark.parametrize("sidecar, reason", [
    ("0" * 64 + "  OpenMascotAI-v1.0.0-win64.zip\n", "해시가 다름"),
    ("{h}  other.zip\n", "이름이 다름"),
    ("not-a-hash\n", "형식"),
])
def test_sidecar_mismatch(tmp_path, sidecar, reason):
    h = hashlib.sha256(b"zip-bytes").hexdigest()
    z, _ = _zip_with_sidecar(tmp_path, sidecar=sidecar.replace("{h}", h))
    r = _sidecar(z)
    assert r["Ok"] is False and reason in r["Reason"]


def test_sidecar_missing(tmp_path):
    z = tmp_path / "a-win64.zip"
    z.write_bytes(b"x")
    r = _sidecar(z)
    assert r["Ok"] is False and "사이드카 없음" in r["Reason"]


def _dist(tmp_path, version="1.0.0"):
    for name in (f"OpenMascotAI-v{version}-win64.zip", f"OpenMascotAI-server-v{version}.zip"):
        _zip_with_sidecar(tmp_path, name=name, content=name.encode())
    return tmp_path


def test_local_assets_lists_four_with_hashes(tmp_path):
    got = ps(PUBLISH, f"Get-LocalAssets -DistDir {q(_dist(tmp_path))} -Version '1.0.0'")
    assert [a["Name"] for a in got] == ["OpenMascotAI-v1.0.0-win64.zip", "OpenMascotAI-v1.0.0-win64.zip.sha256",
                                       "OpenMascotAI-server-v1.0.0.zip", "OpenMascotAI-server-v1.0.0.zip.sha256"]
    assert got[0]["Sha256"] == hashlib.sha256(b"OpenMascotAI-v1.0.0-win64.zip").hexdigest()
    assert got[0]["Size"] == len(b"OpenMascotAI-v1.0.0-win64.zip")


def test_local_assets_reports_missing_and_bad_sidecar(tmp_path):
    d = _dist(tmp_path)
    (d / "OpenMascotAI-server-v1.0.0.zip.sha256").unlink()
    (d / "OpenMascotAI-v1.0.0-win64.zip").write_bytes(b"changed")
    err = ps(PUBLISH, f"Get-LocalAssets -DistDir {q(d)} -Version '1.0.0'")["error"]
    assert "파일 없음" in err and "해시가 다름" in err


LOCAL = ("@([pscustomobject]@{ Name='a.zip'; Size=3; Sha256='ab' }, "
         "[pscustomobject]@{ Name='a.zip.sha256'; Size=5; Sha256='cd' })")


def _remote(*items):
    return "@(" + ", ".join(items) + ")"


def _r(name, size, digest="$null"):
    return f"[pscustomobject]@{{ name={q(name)}; size={size}; digest={digest} }}"


def test_compare_ok_with_and_without_digest():
    got = ps(PUBLISH, f"Compare-ReleaseAssets -Local {LOCAL} -Remote {_remote(_r('a.zip', 3, q('sha256:ab')), _r('a.zip.sha256', 5))}")
    assert got == []


def test_compare_reports_missing_size_digest_and_extra():
    got = ps(PUBLISH, f"Compare-ReleaseAssets -Local {LOCAL} -Remote {_remote(_r('a.zip', 4, q('sha256:ff')), _r('b.zip', 1))}")
    text = " / ".join(got)
    assert "원격에 없음: a.zip.sha256" in text
    assert "크기가 다름: a.zip" in text
    assert "digest 가 다름: a.zip" in text
    assert "예상 밖 원격 자산: b.zip" in text


def test_notes_file_must_exist_and_not_be_blank(tmp_path):
    blank = tmp_path / "n.md"
    blank.write_text("  \n", encoding="utf-8")
    good = tmp_path / "g.md"
    good.write_text("# v1\n", encoding="utf-8")
    assert "없습니다" in ps(PUBLISH, f"Test-NotesFile {q(tmp_path / 'none.md')}")["error"]
    assert "비어 있습니다" in ps(PUBLISH, f"Test-NotesFile {q(blank)}")["error"]
    assert ps(PUBLISH, f"Test-NotesFile {q(good)}").lower().endswith("g.md")


def _at_location(where, call: str):
    """PowerShell 위치만 where로 옮기고(프로세스 현재 폴더 [Environment]::CurrentDirectory 는 그대로) call을 계산한다."""
    return ps(PUBLISH, f"Set-Location -LiteralPath {q(where)}; "
                       "if ([Environment]::CurrentDirectory -eq (Get-Location).ProviderPath) { throw 'cwd 가 같아 시험이 무의미' }; "
                       f"{call}")


def test_notes_file_relative_to_powershell_location(tmp_path):
    (tmp_path / "g.md").write_text("# v1\n", encoding="utf-8")
    got = _at_location(tmp_path, "Test-NotesFile 'g.md'")
    assert isinstance(got, str), got
    assert pathlib.Path(got).resolve() == (tmp_path / "g.md").resolve()


def test_sidecar_relative_to_powershell_location(tmp_path):
    _, h = _zip_with_sidecar(tmp_path, name="a-win64.zip")
    got = _at_location(tmp_path, "Test-Sidecar -ZipPath 'a-win64.zip' -ShaPath 'a-win64.zip.sha256'")
    assert got.get("Ok") is True and got.get("Hash") == h, got


@pytest.mark.parametrize("pre, latest, expected", [
    (True, "", "edit"),               # 프리릴리스 → 정식으로 바꾼다
    (False, "v1.0.0", "verify"),      # 이미 정식·최신 → 바꾸지 않고 확인만
    (False, "v0.9.0", "edit"),        # 정식이지만 최신이 아님 → 최신으로
])
def test_promote_action(pre, latest, expected):
    got = ps(PUBLISH, f"Get-PromoteAction -Tag 'v1.0.0' -IsDraft $false -IsPrerelease ${str(pre).lower()} -LatestTag {q(latest)}")
    assert got == expected


def test_promote_action_refuses_draft():
    assert "초안" in ps(PUBLISH, "Get-PromoteAction -Tag 'v1.0.0' -IsDraft $true -IsPrerelease $true")["error"]


# ── publish-release.ps1: 본 흐름(가짜 gh·로컬 원격, 오프라인) ──────────────────

FAKE_REPO = "example/omai-test"
ASSETS = ["OpenMascotAI-v1.0.0-win64.zip", "OpenMascotAI-v1.0.0-win64.zip.sha256",
          "OpenMascotAI-server-v1.0.0.zip", "OpenMascotAI-server-v1.0.0.zip.sha256"]
RELEASE_JQ = "{html_url, prerelease, draft, assets: [.assets[] | {name, size, digest, browser_download_url}]}"

# 가짜 gh — 받은 인수를 calls.jsonl 에 적고, responses.json 에서 고른 답(표준 출력·표준 오류·종료 코드)을 UTF-8 바이트로 낸다.
FAKE_GH_PY = r'''
import json, os, sys
here = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[1:]
with open(os.path.join(here, "calls.jsonl"), "a", encoding="utf-8") as f:
    f.write(json.dumps(args, ensure_ascii=False) + "\n")
with open(os.path.join(here, "responses.json"), encoding="utf-8") as f:
    responses = json.load(f)
if args[:2] == ["release", "view"]:
    key = "release view --json" if "--json" in args else "release view"
elif args[:1] == ["api"] and "/releases/tags/" in args[1]:
    key = "api tag"
elif args[:1] == ["api"] and args[1].endswith("/releases/latest"):
    key = "api latest"
elif args[:1] == ["api"]:
    key = "api repo"
else:
    key = " ".join(args[:2])
r = responses.get(key)
if r is None:
    sys.stderr.write("fake gh: no canned response for " + key + "\n")
    sys.exit(99)
sys.stdout.buffer.write(r.get("out", "").encode("utf-8"))
sys.stdout.buffer.flush()
sys.stderr.buffer.write(r.get("err", "").encode("utf-8"))
sys.stderr.buffer.flush()
sys.exit(r.get("code", 0))
'''


def _git(cwd, *args) -> str:
    r = subprocess.run(["git", "-C", str(cwd), "-c", "user.name=test", "-c", "user.email=test@example.invalid",
                        "-c", "commit.gpgsign=false", *args], capture_output=True, timeout=60)
    assert r.returncode == 0, r.stderr.decode("utf-8", "replace")
    return r.stdout.decode("utf-8").strip()


class Pub:
    """본 흐름 시험 환경 — 스크립트 사본이 든 임시 저장소, 로컬 bare 원격, dist, 설명 파일, 가짜 gh."""


@pytest.fixture
def pub(tmp_path):
    p = Pub()
    repo = tmp_path / "repo"
    (repo / "scripts" / "release").mkdir(parents=True)
    shutil.copyfile(PUBLISH, repo / "scripts" / "publish-release.ps1")          # $repoRoot = 이 임시 저장소
    shutil.copyfile(COMMON, repo / "scripts" / "release" / "release-common.ps1")
    _git(tmp_path, "init", "-q", "-b", "main", str(repo))
    _git(repo, "add", "-A")
    _git(repo, "commit", "-q", "-m", "init")
    remote = tmp_path / "remote.git"
    _git(tmp_path, "init", "-q", "--bare", str(remote))
    _git(repo, "push", "-q", str(remote), "HEAD:refs/heads/main")
    # 스크립트가 쓰는 https://github.com/<저장소>.git 을 로컬 bare 로 돌린다(네트워크 없음).
    _git(repo, "config", f"url.{remote.as_posix()}.insteadOf", f"https://github.com/{FAKE_REPO}.git")
    p.sha = _git(repo, "rev-parse", "HEAD")
    p.script = repo / "scripts" / "publish-release.ps1"
    p.dist = tmp_path / "dist"
    p.dist.mkdir()
    _dist(p.dist)
    p.notes = tmp_path / "notes.md"
    p.notes.write_text("# OpenMascotAI v1.0.0\n\n히요리 — 설명서\n", encoding="utf-8")
    ghd = tmp_path / "gh"
    ghd.mkdir()
    (ghd / "fake_gh.py").write_text(FAKE_GH_PY, encoding="utf-8")
    (ghd / "gh.cmd").write_text(f'@echo off\r\n"{sys.executable}" -X utf8 "%~dp0fake_gh.py" %*\r\nexit /b %ERRORLEVEL%\r\n',
                                encoding="ascii")
    p.gh, p.ghd = ghd / "gh.cmd", ghd
    p.env = dict(os.environ, GIT_TERMINAL_PROMPT="0", GCM_INTERACTIVE="never")
    return p


def _release_json(dist, **extra):
    assets = []
    for name in ASSETS:
        b = (dist / name).read_bytes()
        assets.append({"name": name, "size": len(b), "digest": "sha256:" + hashlib.sha256(b).hexdigest(),
                       "browser_download_url": f"https://github.com/{FAKE_REPO}/releases/download/v1.0.0/{name}"})
    return json.dumps({**extra, "html_url": f"https://github.com/{FAKE_REPO}/releases/tag/v1.0.0",
                       "prerelease": True, "draft": False, "assets": assets}, ensure_ascii=False)


def _publish(p, *args, responses=None):
    """가짜 gh 로 스크립트 사본을 돌린다 → (종료 코드, 출력 글자, gh 가 받은 인수 목록들). 던진 예외 문장은 UTF-8 로 'ERROR: ' 줄에 낸다.
    콘솔 코드 페이지는 공유 콘솔에 남는다(다른 시험의 [Console]::OutputEncoding = UTF8 이 뒤 시험으로 샌다) — 그래서 숨은 새 콘솔
    (CREATE_NO_WINDOW)에서 돌리고, 시작 코드 페이지를 한국어 Windows 기본인 CP949 로 못박는다(릴리스 PC 와 같은 조건)."""
    resp = {"auth status": {}, "release view": {"err": "release not found\n", "code": 1},
            "release create": {"out": f"https://github.com/{FAKE_REPO}/releases/tag/v1.0.0\n"},
            "api tag": {"out": _release_json(p.dist)}, "api repo": {"out": "true\n"}}
    resp.update(responses or {})
    (p.ghd / "responses.json").write_text(json.dumps(resp, ensure_ascii=False), encoding="utf-8")
    calls_file = p.ghd / "calls.jsonl"
    if calls_file.exists():
        calls_file.unlink()
    full = ["-Version", "1.0.0", "-DistDir", p.dist, "-Repo", FAKE_REPO, "-Gh", p.gh, *args]
    ps_args = " ".join(a if isinstance(a, str) and a.startswith("-") else q(a) for a in full)
    cmd = ("$ErrorActionPreference = 'Stop'; $msg = ''; "
           "[Console]::OutputEncoding = [System.Text.Encoding]::GetEncoding(949); "
           f"try {{ & {q(p.script)} {ps_args} }} catch {{ $msg = $_.Exception.Message }}; "
           "$cpAfter = [Console]::OutputEncoding.CodePage; "
           "[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false); "
           "'CP-AFTER: ' + $cpAfter; "
           "if ($msg) { 'ERROR: ' + $msg; exit 1 } else { exit 0 }")
    r = subprocess.run(POWERSHELL + ["-Command", cmd], capture_output=True, timeout=180, env=p.env,
                       creationflags=subprocess.CREATE_NO_WINDOW)
    calls = ([json.loads(ln) for ln in calls_file.read_text(encoding="utf-8").splitlines()]
             if calls_file.exists() else [])
    return r.returncode, text(r.stdout) + text(r.stderr), calls


def _same_file(a, b) -> bool:
    return pathlib.Path(a).resolve() == pathlib.Path(b).resolve()


@pytest.mark.parametrize("short_target", [False, True])
def test_publish_creates_prerelease_with_full_target_sha(pub, short_target):
    extra = ["-Target", pub.sha[:10]] if short_target else []
    code, out, calls = _publish(pub, "-NotesFile", pub.notes, "-Prerelease", *extra)
    assert code == 0, out
    assert [c[:2] for c in calls] == [["auth", "status"], ["release", "view"], ["release", "create"],
                                      ["api", f"repos/{FAKE_REPO}/releases/tags/v1.0.0"], ["api", f"repos/{FAKE_REPO}"]]
    assert calls[1] == ["release", "view", "v1.0.0", "--repo", FAKE_REPO]
    create = calls[2]
    assert create[2] == "v1.0.0"
    assert [pathlib.Path(f).name for f in create[3:7]] == ASSETS
    assert all(_same_file(f, pub.dist / n) for f, n in zip(create[3:7], ASSETS))
    assert create[7:13] == ["--repo", FAKE_REPO, "--target", pub.sha, "--title", "OpenMascotAI v1.0.0"]
    assert create[13] == "--notes-file" and _same_file(create[14], pub.notes)
    assert create[15:] == ["--prerelease"]
    assert calls[3] == ["api", f"repos/{FAKE_REPO}/releases/tags/v1.0.0", "--jq", RELEASE_JQ]   # ASCII 필드만
    assert f"OK  https://github.com/{FAKE_REPO}/releases/tag/v1.0.0" in out


def test_publish_reads_release_json_with_korean_as_utf8(pub):
    # gh 는 UTF-8 로 낸다 — 콘솔 코드 페이지(CP949)로 풀면 이 JSON 이 깨진다.
    korean = {"api tag": {"out": _release_json(pub.dist, body="히요리 — 설명서")}}
    code, out, calls = _publish(pub, "-NotesFile", pub.notes, "-Prerelease", responses=korean)
    assert code == 0, out
    assert "OK  https://" in out
    assert "CP-AFTER: 949" in out                          # 끝나면 콘솔 인코딩을 원래 값으로 되돌린다


@pytest.mark.parametrize("view, expected", [
    ({"err": "HTTP 401: Bad credentials (https://api.github.com/graphql)\n", "code": 1}, "확인하지 못함"),
    ({"err": "error connecting to api.github.com\n", "code": 1}, "확인하지 못함"),
    ({"out": "title: OpenMascotAI v1.0.0\n", "code": 0}, "이미 있음"),
])
def test_publish_stops_unless_release_view_says_not_found(pub, view, expected):
    code, out, calls = _publish(pub, "-NotesFile", pub.notes, "-Prerelease", responses={"release view": view})
    assert code == 1 and expected in out, out
    assert "CP-AFTER: 949" in out                          # 던져도 콘솔 인코딩은 되돌린다(finally)
    if view["code"] != 0:
        assert view["err"].strip() in out                  # gh 가 낸 글을 그대로 보여 준다
    assert not [c for c in calls if c[:2] == ["release", "create"]]


def test_publish_rejects_unknown_target(pub):
    code, out, calls = _publish(pub, "-NotesFile", pub.notes, "-Prerelease", "-Target", "no-such-ref")
    assert code == 1 and "대상 커밋을 찾지 못함" in out and "no-such-ref" in out, out
    assert not [c for c in calls if c[:2] == ["release", "create"]]


def test_publish_verify_only_checks_existing_release(pub):
    code, out, calls = _publish(pub, "-VerifyOnly")           # 설명 파일 없이도 된다
    assert code == 0, out
    assert calls == [["auth", "status"], ["api", f"repos/{FAKE_REPO}/releases/tags/v1.0.0", "--jq", RELEASE_JQ],
                     ["api", f"repos/{FAKE_REPO}", "--jq", ".private"]]


def test_publish_verify_only_reports_mismatch(pub):
    bad = json.loads(_release_json(pub.dist))
    bad["assets"][0]["size"] += 1
    code, out, calls = _publish(pub, "-VerifyOnly", responses={"api tag": {"out": json.dumps(bad)}})
    assert code == 1 and "크기가 다름" in out, out
    assert not [c for c in calls if c[:1] == ["release"]]


@pytest.mark.parametrize("flag", ["-Promote", "-Prerelease"])
def test_publish_verify_only_is_exclusive(pub, flag):
    code, out, calls = _publish(pub, "-VerifyOnly", flag)
    assert code == 1 and "-VerifyOnly" in out, out
    assert calls == []


def test_promote_refuses_draft(pub):
    draft = {"release view --json": {"out": '{"draft":true,"prerelease":true}\n'}}
    code, out, calls = _publish(pub, "-Promote", responses=draft)
    assert code == 1 and "초안" in out, out
    assert calls == [["release", "view", "v1.0.0", "--repo", FAKE_REPO, "--json", "isDraft,isPrerelease",
                      "--jq", "{draft: .isDraft, prerelease: .isPrerelease}"]]
