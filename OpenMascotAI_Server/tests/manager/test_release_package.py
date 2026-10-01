# ──────────────────────────────────────────────────────────────────────────────
# tests/manager/test_release_package.py
# 릴리스 패키징(저장소 루트 scripts/package-release.ps1)의 서버 zip 구성(묶음 S10) — 스크립트를 도트 소싱해 함수만 싣고 가짜 서버·
# 저장소 폴더로 zip을 만들어 목록을 본다.
#   · git 추적 파일 중 tests/·devtools/·docs/·CLAUDE.md는 빠진다(G8), 작업 트리에 없는 추적 파일은 건너뛴다
#   · 저장소 루트의 고지 파일(THIRD_PARTY_NOTICES.md — ffmpeg.zip의 GPL v3 고지 포함)이 클라이언트 zip처럼 zip 루트에 들어간다
#   · 서버 폴더의 LICENSE(같은 MIT 본문)가 있으면 그것 하나만 — 같은 이름 엔트리가 둘이 되지 않는다
#   · release-manifest.json이 고지 파일까지 싣고, 업데이트 적용기의 검증(manifest.verify_stage)을 통과한다
# Windows PowerShell이 없으면(리눅스 등) 건너뛴다.
# ──────────────────────────────────────────────────────────────────────────────
import hashlib
import json
import os
import shutil
import subprocess
import zipfile

import pytest

from Core.manager.update import manifest as mf

SCRIPT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "scripts", "package-release.ps1"))
POWERSHELL = shutil.which("powershell") or shutil.which("pwsh")

pytestmark = pytest.mark.skipif(os.name != "nt" or not POWERSHELL or not os.path.isfile(SCRIPT),
                                reason="Windows PowerShell과 저장소 루트 scripts/package-release.ps1이 있어야 한다")

SERVER_FILES = {
    "openmascotai.py": b"print(1)\n",
    "Core/__version__.py": b"__version__ = \"9.9.9\"\n",
    "LICENSE": b"MIT (server copy)\n",
    "README.md": b"readme\n",
    "tests/test_x.py": b"x\n",
    "devtools/tool.py": b"x\n",
    "docs/note.md": b"x\n",
    "CLAUDE.md": b"x\n",
}
NOTICES = "# 제3자 구성요소 고지\nFFmpeg (ffmpeg.zip) GPL v3\n".encode("utf-8")


def _quote(text) -> str:
    """PowerShell 작은따옴표 문자열 — 안의 작은따옴표는 두 번 쓴다."""
    return "'" + str(text).replace("'", "''") + "'"


def _powershell(command: str) -> str:
    """Windows PowerShell로 명령을 돌려 표준 출력을 돌려준다 — 출력(오류 포함)은 UTF-8로 받는다(한국어 Windows 기본은 cp949)."""
    command = "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " + command
    done = subprocess.run([POWERSHELL, "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", command],
                          capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=120)
    assert done.returncode == 0, done.stderr
    return done.stdout


def _write_tree(root, files):
    for rel, data in files.items():
        path = root.joinpath(*rel.split("/"))
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)


def _build(tmp_path, repo_files):
    """가짜 서버·저장소 폴더로 서버 zip을 만든다 — (zip 경로, 함수가 돌려준 매니페스트 파일 수)."""
    server, repo, out = tmp_path / "server", tmp_path / "repo", tmp_path / "out"
    _write_tree(server, SERVER_FILES)
    _write_tree(repo, repo_files)
    out.mkdir()
    tracked = sorted(SERVER_FILES) + ["Core/deleted_in_tree.py"]      # 추적되지만 작업 트리에 없는 파일
    zip_path = out / "OpenMascotAI-server-v9.9.9.zip"
    stdout = _powershell(
        f". {_quote(SCRIPT)}; "
        f"$entries = Get-ServerReleaseEntries -ServerRoot {_quote(server)} "
        f"-TrackedFiles @({', '.join(_quote(t) for t in tracked)}) -RepoRoot {_quote(repo)}; "
        f"New-ServerReleaseZip -Entries $entries -ZipPath {_quote(zip_path)} -Version '9.9.9'")
    return zip_path, int(stdout.strip().splitlines()[-1])


def test_server_zip_carries_the_root_notices_and_keeps_the_g8_exclusions(tmp_path):
    zip_path, count = _build(tmp_path, {"LICENSE": b"MIT (root copy)\n", "THIRD_PARTY_NOTICES.md": NOTICES})
    with zipfile.ZipFile(zip_path) as z:
        names = z.namelist()
        manifest = json.loads(z.read(mf.MANIFEST_NAME).decode("utf-8"))
        notices, license_text = z.read("THIRD_PARTY_NOTICES.md"), z.read("LICENSE")
    assert sorted(names) == sorted(["openmascotai.py", "Core/__version__.py", "LICENSE", "README.md",
                                    "THIRD_PARTY_NOTICES.md", mf.MANIFEST_NAME])
    assert names.count("LICENSE") == 1 and license_text == SERVER_FILES["LICENSE"], "서버 폴더의 LICENSE 하나만"
    assert notices == NOTICES
    assert manifest["version"] == "9.9.9" and count == len(manifest["files"]) == len(names) - 1
    entry = {f["path"]: f for f in manifest["files"]}["THIRD_PARTY_NOTICES.md"]
    assert entry["sha256"] == hashlib.sha256(NOTICES).hexdigest() and entry["size"] == len(NOTICES)


def test_server_zip_passes_the_update_stage_verification(tmp_path):
    """업데이트 적용기가 받는 그대로 — 풀어 둔 stage가 매니페스트 검증을 통과하고 고지 파일도 덮어쓰기 목록에 든다."""
    zip_path, _ = _build(tmp_path, {"LICENSE": b"MIT (root copy)\n", "THIRD_PARTY_NOTICES.md": NOTICES})
    stage = tmp_path / "stage"
    with zipfile.ZipFile(zip_path) as z:
        z.extractall(stage)
    manifest = mf.load(str(stage / mf.MANIFEST_NAME))
    assert mf.verify_stage(str(stage), manifest) == []
    assert "THIRD_PARTY_NOTICES.md" in mf.plan(None, manifest).overwrite


def test_server_zip_without_root_notices_still_builds(tmp_path):
    """저장소 루트에 고지 파일이 없으면(클라이언트 zip과 같이) 건너뛴다 — 서버 LICENSE는 그대로 들어간다."""
    zip_path, _ = _build(tmp_path, {})
    with zipfile.ZipFile(zip_path) as z:
        names = z.namelist()
    assert "THIRD_PARTY_NOTICES.md" not in names and names.count("LICENSE") == 1


def test_client_and_server_zips_take_the_same_notice_list():
    """두 zip이 같은 고지 목록($RepoNoticeFiles)을 쓴다 — 한쪽만 늘리면 어긋난다."""
    with open(SCRIPT, encoding="utf-8-sig") as f:
        script = f.read()
    assert "$RepoNoticeFiles = @('THIRD_PARTY_NOTICES.md', 'LICENSE')" in script
    server_fn = script[script.index("function Get-ServerReleaseEntries"):]
    server_fn = server_fn[:server_fn.index("\nfunction ")]
    assert "$RepoNoticeFiles" in server_fn
