# llama.cpp 최신 릴리즈 자동 확인·다운로드 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기동 시 llama.cpp 최신 릴리즈를 확인해 로그로 알리고, 필수 파일 탭의 llama.cpp 다운로드는 항상 최신(Vulkan, Win/Ubuntu)을 받으며, 런타임은 설치된 최고 빌드를 스캔으로 찾아 쓰고 구버전은 자동 삭제한다.

**Architecture:** `Core/LlamaCpp/releases.py`(신규)가 GitHub API에서 최신 태그·자산 URL을 얻는다. `binaries.py`는 고정 `BUILD` 상수를 버리고 `Lib/LlamaCpp/` 스캔(`find_installed`)으로 최고 빌드를 쓰며, resolve 성공 시마다 `cleanup_old_builds`로 구버전을 정리한다. 다운로드는 클릭 시점에 URL을 지연 해석(`url_provider`)하고 완료 시 `on_complete` 훅으로 정리·title 갱신. 기동 확인은 데몬 스레드에서 실행 — 로그는 QtLogHandler의 pyqtSignal을 타므로 스레드 안전.

**Tech Stack:** Python 3.10, PyQt5, urllib(표준 라이브러리, API 조회), requests(기존 다운로드), pytest + monkeypatch (실네트워크·실아카이브 없음).

**스펙:** `docs/superpowers/specs/2026-07-31-llamacpp-auto-update-design.md`

**테스트 실행:** 리포 루트는 홈 디렉터리지만 테스트는 프로젝트 폴더(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `python -m pytest tests\... -v`로 실행한다. git add는 반드시 상대 경로 사용.

---

## 파일 구조

- Create: `Core/LlamaCpp/releases.py` — GitHub 최신 릴리즈 조회 (네트워크는 이 파일만)
- Create: `tests/test_llamacpp_releases.py`
- Modify: `Core/LlamaCpp/binaries.py` — 상수 제거, 스캔·정리 함수 추가
- Modify: `tests/test_llamacpp_binaries.py` — 상수 참조 제거 + 스캔/정리 테스트 추가
- Modify: `Core/essential_check.py` — llama.cpp 판정을 스캔 기반으로
- Modify: `tests/test_essential_check.py` — 상수 참조 제거
- Modify: `Ui/model_registrys.py` — LlamaCpp 항목 `kind="latest_release"`
- Modify: `tests/test_model_registrys.py`
- Modify: `Ui/archive_download_task.py` — `url_provider`/`on_complete` 지원
- Create: `tests/test_archive_download_task_latest.py`
- Modify: `Ui/download_controller.py` — latest_release 바인딩
- Modify: `tests/test_download_controller_essentials.py`
- Modify: `Ui/system_controller.py` — 기동 시 업데이트 확인 스레드
- Create: `tests/test_llamacpp_update_logging.py`

---

### Task 1: `Core/LlamaCpp/releases.py` — 최신 릴리즈 조회

**Files:**
- Create: `Core/LlamaCpp/releases.py`
- Test: `tests/test_llamacpp_releases.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_releases.py`:

```python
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


def test_build_number_parses_tag_or_returns_none():
    assert releases.build_number("b10245") == 10245
    assert releases.build_number("v1.2.3") is None
    assert releases.build_number("") is None
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_llamacpp_releases.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.LlamaCpp.releases'`

- [ ] **Step 3: 구현**

`Core/LlamaCpp/releases.py`:

```python
"""GitHub llama.cpp 최신 릴리즈 조회 — tag_name(빌드)과 Vulkan 아카이브 자산 URL.

파일명을 직접 조립하지 않고 자산 목록에서 뒷부분 패턴으로 매칭한다
(llama.cpp가 파일명 접두어를 바꿔도 안전). 네트워크·파싱 실패는 예외로
올린다 — 호출자(기동 확인 스레드·다운로드 클릭)는 둘 다 실패 허용이다.
"""
import json
import re
import urllib.request
from dataclasses import dataclass
from typing import Optional

LATEST_API_URL = "https://api.github.com/repos/ggml-org/llama.cpp/releases/latest"

_WIN_ASSET_RE = re.compile(r"bin-win-vulkan-x64\.zip$")
_LINUX_ASSET_RE = re.compile(r"bin-ubuntu-vulkan-x64\.tar\.gz$")
_BUILD_RE = re.compile(r"^b(\d+)$")


@dataclass(frozen=True)
class LatestRelease:
    build: str      # 릴리즈 태그 (예: "b10245")
    win_url: str    # Windows Vulkan zip 다운로드 URL
    linux_url: str  # Ubuntu Vulkan tar.gz 다운로드 URL

    def url_for(self, system: str) -> str:
        if system == "Windows":
            return self.win_url
        if system == "Linux":
            return self.linux_url
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")


def build_number(build: str) -> Optional[int]:
    """"b10245" → 10245. 태그 형식이 다르면 None (버전 비교 불가로 취급)."""
    m = _BUILD_RE.match(build or "")
    return int(m.group(1)) if m else None


def fetch_latest_release(timeout: float = 5.0) -> LatestRelease:
    """최신 릴리즈의 빌드 태그와 OS별 Vulkan 아카이브 URL을 얻는다."""
    req = urllib.request.Request(LATEST_API_URL, headers={
        "Accept": "application/vnd.github+json",
        "User-Agent": "ProjectLucia",  # GitHub API는 User-Agent 없으면 403
    })
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.load(resp)

    build = data.get("tag_name") or ""
    win_url = linux_url = ""
    for asset in data.get("assets") or []:
        name = asset.get("name") or ""
        if _WIN_ASSET_RE.search(name):
            win_url = asset.get("browser_download_url") or ""
        elif _LINUX_ASSET_RE.search(name):
            linux_url = asset.get("browser_download_url") or ""

    if not build or not win_url or not linux_url:
        raise RuntimeError(
            f"릴리즈 정보가 불완전합니다 "
            f"(tag={build!r}, win={bool(win_url)}, linux={bool(linux_url)})")
    return LatestRelease(build=build, win_url=win_url, linux_url=linux_url)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests\test_llamacpp_releases.py -v`
Expected: 6 PASS

- [ ] **Step 5: Commit**

```bash
git add Core/LlamaCpp/releases.py tests/test_llamacpp_releases.py
git commit -m "feat: llama.cpp 최신 릴리즈 조회 모듈 — 자산 패턴 매칭으로 Vulkan URL 획득"
```

---

### Task 2: `binaries.py` 스캔 헬퍼 — `find_installed` (추가만, 기존 동작 불변)

**Files:**
- Modify: `Core/LlamaCpp/binaries.py`
- Test: `tests/test_llamacpp_binaries.py` (테스트 추가)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_binaries.py` 끝에 추가:

```python
# ── find_installed: 설치 빌드 스캔 ───────────────────────────────────


def test_find_installed_returns_none_when_empty(tmp_path):
    assert binaries.find_installed(str(tmp_path), "Windows") is None
    assert binaries.find_installed(str(tmp_path / "no-such-dir"), "Windows") is None


def test_find_installed_picks_highest_build_from_archives(tmp_path):
    for build in ("b10186", "b10245", "b9999"):
        (tmp_path / f"llama-{build}-bin-win-vulkan-x64.zip").write_bytes(b"zip")

    found = binaries.find_installed(str(tmp_path), "Windows")

    assert found.build == "b10245"   # 문자열 정렬이 아니라 숫자 비교 (b9999 < b10245)
    assert found.archive_path == str(tmp_path / "llama-b10245-bin-win-vulkan-x64.zip")
    assert found.exe_path == ""


def test_find_installed_sees_extracted_bin_dir_without_archive(tmp_path):
    exe = tmp_path / "bin" / "win-vulkan-b10250" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    found = binaries.find_installed(str(tmp_path), "Windows")

    assert found.build == "b10250"
    assert found.archive_path == ""
    assert found.exe_path == str(exe)


def test_find_installed_bin_dir_without_exe_is_ignored(tmp_path):
    """실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다."""
    partial = tmp_path / "bin" / "win-vulkan-b10250"
    partial.mkdir(parents=True)
    (partial / "ggml-vulkan.dll").write_text("dll")

    assert binaries.find_installed(str(tmp_path), "Windows") is None


def test_find_installed_merges_archive_and_bin_dir_of_same_build(tmp_path):
    (tmp_path / "llama-b10245-bin-win-vulkan-x64.zip").write_bytes(b"zip")
    exe = tmp_path / "bin" / "win-vulkan-b10245" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    found = binaries.find_installed(str(tmp_path), "Windows")

    assert found.build == "b10245"
    assert found.archive_path
    assert found.exe_path


def test_find_installed_linux_uses_targz_and_no_ext_exe(tmp_path):
    (tmp_path / "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz").write_bytes(b"tgz")
    exe = tmp_path / "bin" / "ubuntu-vulkan-b10240" / "llama-server"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    found = binaries.find_installed(str(tmp_path), "Linux")

    assert found.build == "b10245"   # 아카이브 쪽이 더 최신


def test_find_installed_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError):
        binaries.find_installed(str(tmp_path), "Darwin")


def test_archive_and_bin_dir_name_helpers():
    assert binaries.archive_name("b10245", "Windows") == "llama-b10245-bin-win-vulkan-x64.zip"
    assert binaries.archive_name("b10245", "Linux") == "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz"
    assert binaries.bin_dir_name("b10245", "Windows") == "win-vulkan-b10245"
    assert binaries.bin_dir_name("b10245", "Linux") == "ubuntu-vulkan-b10245"
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_llamacpp_binaries.py -v -k "find_installed or name_helpers"`
Expected: FAIL — `AttributeError: module ... has no attribute 'find_installed'`

- [ ] **Step 3: 구현 (추가만 — 기존 상수·함수는 아직 그대로)**

`Core/LlamaCpp/binaries.py` 상단 import에 `import re`, `from typing import Dict, Optional`(이미 있음) 확인 후, `BUILD = "b10186"` 상수 블록 아래에 추가:

```python
# ── 설치 빌드 스캔 (스캔 기반 동적 버전 관리) ─────────────────────────
_EXE_NAMES = {"Windows": "llama-server.exe", "Linux": "llama-server"}
_ARCHIVE_RES = {
    "Windows": re.compile(r"^llama-(b\d+)-bin-win-vulkan-x64\.zip$"),
    "Linux": re.compile(r"^llama-(b\d+)-bin-ubuntu-vulkan-x64\.tar\.gz$"),
}
_BIN_DIR_RES = {
    "Windows": re.compile(r"^win-vulkan-(b\d+)$"),
    "Linux": re.compile(r"^ubuntu-vulkan-(b\d+)$"),
}


def archive_name(build: str, system: str) -> str:
    return (f"llama-{build}-bin-win-vulkan-x64.zip" if system == "Windows"
            else f"llama-{build}-bin-ubuntu-vulkan-x64.tar.gz")


def bin_dir_name(build: str, system: str) -> str:
    return f"win-vulkan-{build}" if system == "Windows" else f"ubuntu-vulkan-{build}"


@dataclass(frozen=True)
class InstalledBuild:
    build: str         # 예: "b10245"
    archive_path: str  # 아카이브 절대경로 ("" = 없음)
    exe_path: str      # 해제된 실행 파일 절대경로 ("" = 미해제)


def find_installed(base_dir: str, system: str) -> Optional[InstalledBuild]:
    """base_dir을 스캔해 설치된(아카이브 또는 완전 해제본) 최고 빌드를 찾는다.

    실행 파일 없는 부분 해제 폴더는 설치본으로 치지 않는다 — 아카이브가 있으면
    resolve_server_binary()가 처음부터 다시 해제해 복구한다.
    """
    if system not in _ARCHIVE_RES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")

    builds: Dict[str, Dict[str, str]] = {}
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = _ARCHIVE_RES[system].match(name)
            if m and os.path.isfile(os.path.join(base_dir, name)):
                builds.setdefault(m.group(1), {})["archive"] = os.path.join(base_dir, name)

    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = _BIN_DIR_RES[system].match(name)
            exe = os.path.join(bin_root, name, _EXE_NAMES[system])
            if m and os.path.isfile(exe):
                builds.setdefault(m.group(1), {})["exe"] = exe

    if not builds:
        return None
    best = max(builds, key=lambda b: int(b[1:]))  # "b10245" → 10245 숫자 비교
    return InstalledBuild(build=best,
                          archive_path=builds[best].get("archive", ""),
                          exe_path=builds[best].get("exe", ""))
```

- [ ] **Step 4: 통과 확인 (기존 테스트 포함 전체)**

Run: `python -m pytest tests\test_llamacpp_binaries.py -v`
Expected: 전부 PASS (기존 10개 + 신규 8개)

- [ ] **Step 5: Commit**

```bash
git add Core/LlamaCpp/binaries.py tests/test_llamacpp_binaries.py
git commit -m "feat: llama.cpp 설치 빌드 스캔(find_installed) — 최고 빌드 동적 탐지"
```

---

### Task 3: `resolve_server_binary` 동적화 + `cleanup_old_builds`

**Files:**
- Modify: `Core/LlamaCpp/binaries.py`
- Test: `tests/test_llamacpp_binaries.py` (상수 참조 교체 + 정리 테스트)

- [ ] **Step 1: 기존 테스트에서 상수 참조 제거**

`tests/test_llamacpp_binaries.py` 상단(모듈 docstring 아래, import 다음)에 로컬 상수 추가하고, 파일 전체에서 `binaries.WIN_ARCHIVE`→`WIN_ARCHIVE`, `binaries.LINUX_ARCHIVE`→`LINUX_ARCHIVE`, `binaries.WIN_BIN_DIR`→`WIN_BIN_DIR`, `binaries.LINUX_BIN_DIR`→`LINUX_BIN_DIR`로 치환:

```python
# 가짜 아카이브가 흉내내는 빌드 (내부 최상위 폴더명 llama-b10173과 일치해야 함)
WIN_ARCHIVE = "llama-b10173-bin-win-vulkan-x64.zip"
LINUX_ARCHIVE = "llama-b10173-bin-ubuntu-vulkan-x64.tar.gz"
WIN_BIN_DIR = "win-vulkan-b10173"
LINUX_BIN_DIR = "ubuntu-vulkan-b10173"
```

`test_missing_archive_raises_helpful_error`는 메시지가 바뀌므로 교체:

```python
def test_missing_archive_raises_helpful_error(tmp_path):
    with pytest.raises(FileNotFoundError) as excinfo:
        binaries.resolve_server_binary(str(tmp_path), system="Windows")
    msg = str(excinfo.value)
    assert "필수 파일" in msg          # 다운로드 탭 안내
    assert "Lib/LlamaCpp" in msg       # 수동 설치 경로 안내
```

- [ ] **Step 2: 신규 동작 테스트 추가**

`tests/test_llamacpp_binaries.py` 끝에 추가:

```python
# ── resolve 동적 빌드 선택 + 구버전 정리 ─────────────────────────────


def _make_win_zip_for(base_dir, build):
    archive = os.path.join(base_dir, f"llama-{build}-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(archive, "w") as zf:
        zf.writestr("llama-server.exe", f"fake exe {build}")
        zf.writestr("ggml-vulkan.dll", "fake dll")
    return archive


def test_resolve_uses_highest_build_archive(tmp_path):
    base = str(tmp_path)
    _make_win_zip_for(base, "b10186")
    _make_win_zip_for(base, "b10245")

    result = binaries.resolve_server_binary(base, system="Windows")

    assert result.exe_path == os.path.join(base, "bin", "win-vulkan-b10245", "llama-server.exe")
    assert os.path.isfile(result.exe_path)


def test_resolve_cleans_up_older_builds(tmp_path):
    """resolve 성공 시 구버전 아카이브·해제 폴더가 삭제된다."""
    base = str(tmp_path)
    old_archive = _make_win_zip_for(base, "b10186")
    _make_win_zip_for(base, "b10245")
    old_bin = os.path.join(base, "bin", "win-vulkan-b10186")
    os.makedirs(old_bin)
    with open(os.path.join(old_bin, "llama-server.exe"), "w", encoding="utf-8") as f:
        f.write("old exe")

    result = binaries.resolve_server_binary(base, system="Windows")

    assert os.path.isfile(result.exe_path)
    assert "win-vulkan-b10245" in result.exe_path             # 최고 빌드 선택
    assert not os.path.exists(old_archive)                    # 구버전 아카이브 삭제
    assert not os.path.exists(old_bin)                        # 구버전 해제 폴더 삭제


def test_cleanup_old_builds_removes_other_builds_and_residue(tmp_path):
    base = str(tmp_path)
    keep = _make_win_zip_for(base, "b10245")
    old = _make_win_zip_for(base, "b10186")
    part = os.path.join(base, "llama-b10100-bin-win-vulkan-x64.zip.part")
    with open(part, "w", encoding="utf-8") as f:
        f.write("partial")
    old_linux = os.path.join(base, "llama-b10186-bin-ubuntu-vulkan-x64.tar.gz")
    with open(old_linux, "w", encoding="utf-8") as f:
        f.write("tgz")                                        # 타 OS 구버전도 정리 대상
    unrelated = os.path.join(base, "notes.txt")
    with open(unrelated, "w", encoding="utf-8") as f:
        f.write("keep me")
    old_tmp = os.path.join(base, "bin", "win-vulkan-b10186.tmp")
    os.makedirs(old_tmp)

    binaries.cleanup_old_builds(base, "b10245")

    assert os.path.exists(keep)
    assert os.path.exists(unrelated)                          # 패턴 밖 파일은 안 건드림
    for path in (old, part, old_linux, old_tmp):
        assert not os.path.exists(path)


def test_cleanup_old_builds_skips_locked_items(tmp_path, monkeypatch):
    """삭제 실패(사용 중 잠김 등)는 예외 없이 건너뛴다."""
    base = str(tmp_path)
    _make_win_zip_for(base, "b10186")

    def deny(path):
        raise PermissionError("in use")
    monkeypatch.setattr(os, "remove", deny)

    binaries.cleanup_old_builds(base, "b10245")   # 예외 없이 반환해야 함
```

- [ ] **Step 3: 실패 확인**

Run: `python -m pytest tests\test_llamacpp_binaries.py -v`
Expected: 신규 4개 FAIL (`cleanup_old_builds` 없음 / 동적 선택 안 됨), 기존은 PASS

- [ ] **Step 4: 구현**

`Core/LlamaCpp/binaries.py`:

(1) 모듈 docstring을 다음으로 교체:

```python
"""OS별 프리빌드 llama.cpp(Vulkan) 아카이브를 해제하고 llama-server 경로를 제공한다.

빌드 버전은 고정 핀이 아니라 Lib/LlamaCpp/ 스캔으로 정한다 — 아카이브
(llama-b<빌드>-bin-win-vulkan-x64.zip / llama-b<빌드>-bin-ubuntu-vulkan-x64.tar.gz)와
해제 폴더(bin/win-vulkan-b<빌드> 등) 중 가장 높은 빌드를 사용한다.
아카이브는 라이브러리 탭 "필수 파일"이 GitHub 최신 릴리즈에서 받아 두며(수백 MB —
gitignore 대상), 수동으로 받아 Lib/LlamaCpp/에 두어도 그대로 인식된다.
resolve 성공 시마다 구버전 아카이브·해제 폴더를 자동 정리한다.
"""
```

(2) import에 `import logging` 추가, import 블록 바로 아래(`_EXE_NAMES` 위)에 로거 정의:

```python
logger = logging.getLogger("system.controllers")
```

(3) 고정 상수 4줄(`BUILD`, `WIN_ARCHIVE`, `LINUX_ARCHIVE`, `WIN_BIN_DIR`, `LINUX_BIN_DIR`) 삭제.

(4) `resolve_server_binary`를 다음으로 교체:

```python
def resolve_server_binary(base_dir: str, system: Optional[str] = None) -> ServerBinary:
    """설치된 최고 빌드의 llama-server를 준비한다. 필요 시 아카이브를 해제한다(멱등).

    Args:
        base_dir: 아카이브가 놓인 폴더 (= Lib/LlamaCpp).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
    """
    system = system or platform.system()
    if system not in _ARCHIVE_RES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")

    installed = find_installed(base_dir, system)
    if installed is None:
        raise FileNotFoundError(
            f"llama.cpp 프리빌드가 없습니다: {base_dir}\n"
            f"라이브러리 탭 → 필수 파일에서 llama.cpp (Vulkan)을 다운로드하거나, "
            f"https://github.com/ggml-org/llama.cpp/releases 의 "
            f"{archive_name('b<빌드>', system)} 형식 아카이브를 Lib/LlamaCpp/ 에 두세요."
        )

    bin_dir = os.path.join(base_dir, "bin", bin_dir_name(installed.build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not os.path.isfile(exe):
        _require_archive(installed.archive_path)
        if system == "Windows":
            _atomic_extract(bin_dir, lambda tmp_dir: _extract_zip(installed.archive_path, tmp_dir))
        else:
            def _extract_and_chmod(tmp_dir: str) -> None:
                _extract_tar_stripped(installed.archive_path, tmp_dir)
                _make_executable(tmp_dir)
            _atomic_extract(bin_dir, _extract_and_chmod)

    # 해제 여부와 무관하게 매번 정리 — 이전에 잠김으로 건너뛴 잔재도 여기서 재시도된다
    cleanup_old_builds(base_dir, installed.build)

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env)
```

(5) `_require_archive` 메시지 수정 (파일명이 동적이므로 일반화):

```python
def _require_archive(archive: str) -> None:
    if not archive or not os.path.isfile(archive):
        raise FileNotFoundError(
            f"llama.cpp 프리빌드 아카이브가 없습니다: {archive or '(미발견)'}\n"
            f"라이브러리 탭 → 필수 파일에서 다시 다운로드하세요."
        )
```

(6) `cleanup_old_builds` 추가 (`find_installed` 아래):

```python
# 정리 대상 매칭 — OS 무관하게 양쪽 패턴 모두, .part/.tmp 잔재 포함
_ANY_ARCHIVE_RE = re.compile(
    r"^llama-(b\d+)-bin-(?:win|ubuntu)-vulkan-x64\.(?:zip|tar\.gz)(?:\.part)?$")
_ANY_BIN_DIR_RE = re.compile(r"^(?:win|ubuntu)-vulkan-(b\d+)(?:\.tmp)?$")


def cleanup_old_builds(base_dir: str, keep_build: str) -> None:
    """keep_build 외의 빌드 아카이브(.part 포함)와 해제 폴더(.tmp 포함)를 지운다.

    삭제 실패(구버전 llama-server가 아직 떠 있는 등)는 항목 단위로 건너뛰고
    경고만 남긴다 — 다음 resolve_server_binary()가 재시도한다.
    """
    if os.path.isdir(base_dir):
        for name in os.listdir(base_dir):
            m = _ANY_ARCHIVE_RE.match(name)
            if m and m.group(1) != keep_build:
                _remove_quietly(os.path.join(base_dir, name))
    bin_root = os.path.join(base_dir, "bin")
    if os.path.isdir(bin_root):
        for name in os.listdir(bin_root):
            m = _ANY_BIN_DIR_RE.match(name)
            if m and m.group(1) != keep_build:
                _remove_quietly(os.path.join(bin_root, name))


def _remove_quietly(path: str) -> None:
    try:
        if os.path.isdir(path):
            shutil.rmtree(path)
        else:
            os.remove(path)
        logger.info(f"[llama.cpp] 구버전 정리: {os.path.basename(path)} 삭제")
    except OSError as e:
        logger.warning(f"[llama.cpp] 구버전 정리 실패(사용 중?): {path} ({e})")
```

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests\test_llamacpp_binaries.py -v`
Expected: 전부 PASS

주의: 이 시점에서 `Core/essential_check.py`와 `Ui/model_registrys.py`가 삭제된 상수를 참조해 **다른 테스트가 깨진 상태**다 — Task 4·5에서 바로 이어서 고친다 (커밋은 태스크별로 하되, Task 3~5는 연달아 진행).

- [ ] **Step 6: Commit**

```bash
git add Core/LlamaCpp/binaries.py tests/test_llamacpp_binaries.py
git commit -m "feat: resolve_server_binary 스캔 기반 동적화 + 구버전 자동 정리(cleanup_old_builds)"
```

---

### Task 4: `essential_check.py` llama.cpp 판정 동적화

**Files:**
- Modify: `Core/essential_check.py:78-97` (`_check_llamacpp`)
- Test: `tests/test_essential_check.py`

- [ ] **Step 1: 테스트를 동적 파일명으로 교체**

`tests/test_essential_check.py`의 LlamaCpp 구획을 다음으로 교체 (`binaries` import는 유지 — 파일 하단 다른 구획에서 사용하지 않으면 제거):

```python
# ── LlamaCpp ─────────────────────────────────────────────────────────

WIN_ARCHIVE = "llama-b10245-bin-win-vulkan-x64.zip"
LINUX_ARCHIVE = "llama-b10245-bin-ubuntu-vulkan-x64.tar.gz"


def _llama_item(tmp_path):
    d = tmp_path / "LlamaCpp"
    d.mkdir(exist_ok=True)
    return _Item("LlamaCpp", str(d), source="")


def test_llamacpp_ok_when_extracted_exe_exists(tmp_path):
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / "win-vulkan-b10245" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    result = _one([item])
    assert result.status == "ok"
    assert "b10245" in result.detail          # 설치 빌드 표시


def test_llamacpp_ok_when_valid_archive_exists(tmp_path):
    item = _llama_item(tmp_path)
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    result = _one([item])
    assert result.status == "ok"
    assert "b10245" in result.detail


def test_llamacpp_uses_highest_build_for_verdict(tmp_path):
    """구버전 해제본 + 신버전 아카이브가 섞여 있으면 최고 빌드로 판정한다."""
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / "win-vulkan-b10186" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    result = _one([item])
    assert result.status == "ok"
    assert "b10245" in result.detail


def test_llamacpp_linux_valid_targz_ok(tmp_path):
    d = tmp_path / "LlamaCpp"
    d.mkdir()
    item = _Item("LlamaCpp", str(d), source="")
    with tarfile.open(d / LINUX_ARCHIVE, "w:gz") as tf:
        data = b"exe"
        info = tarfile.TarInfo(name="llama-server")
        info.size = len(data)
        tf.addfile(info, io.BytesIO(data))

    assert _one([item], system="Linux").status == "ok"


def test_llamacpp_damaged_when_archive_unreadable(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / WIN_ARCHIVE).write_bytes(b"not a zip")

    result = _one([item])
    assert result.status == "damaged"
    assert "열리지" in result.detail


def test_llamacpp_damaged_when_only_part_file(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / (WIN_ARCHIVE + ".part")).write_bytes(b"partial")

    result = _one([item])
    assert result.status == "damaged"
    assert ".part" in result.detail


def test_llamacpp_missing_when_nothing_exists(tmp_path):
    assert _one([_llama_item(tmp_path)]).status == "missing"


def test_llamacpp_archive_ok_still_reports_part_residue(tmp_path):
    """아카이브로 정상 판정될 때도 .part 잔재가 있으면 detail로 알린다."""
    item = _llama_item(tmp_path)
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")
    (tmp_path / "LlamaCpp" / (WIN_ARCHIVE + ".part")).write_bytes(b"p")

    result = _one([item])
    assert result.status == "ok"
    assert "중단된 흔적" in result.detail


def test_llamacpp_linux_unreadable_targz_damaged(tmp_path):
    """gzip 헤더부터 깨진 tar.gz는 damaged로 판정된다."""
    d = tmp_path / "LlamaCpp"
    d.mkdir()
    item = _Item("LlamaCpp", str(d), source="")
    (d / LINUX_ARCHIVE).write_bytes(b"not a tar.gz")

    result = _one([item], system="Linux")
    assert result.status == "damaged"
    assert "열리지" in result.detail
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_essential_check.py -v`
Expected: LlamaCpp 구획 FAIL (`binaries.WIN_ARCHIVE` AttributeError 또는 판정 불일치)

- [ ] **Step 3: 구현**

`Core/essential_check.py`의 `_check_llamacpp`를 다음으로 교체:

```python
_LLAMA_PART_RE = re.compile(
    r"^llama-b\d+-bin-(?:win|ubuntu)-vulkan-x64\.(?:zip|tar\.gz)\.part$")


def _check_llamacpp(item, label: str, system: str) -> CheckResult:
    """스캔으로 찾은 최고 빌드 기준: 해제된 llama-server 또는 열리는 아카이브면 정상.

    (해제는 기동 시 binaries.resolve_server_binary()가 자동 수행한다.)
    """
    check_system = system if system == "Windows" else "Linux"  # Windows 외는 Linux 규칙
    installed = binaries.find_installed(item.save_dir, check_system)
    residue = "이전 다운로드가 중단된 흔적(.part)이 있습니다." if _llama_part_exists(item.save_dir) else ""

    if installed is None:
        if residue:
            return CheckResult(item.key, label, "damaged", "받다 만 파일(.part)만 있습니다")
        return CheckResult(item.key, label, "missing")

    detail = " — ".join(x for x in (f"설치 빌드: {installed.build}", residue) if x)
    if installed.exe_path:
        return CheckResult(item.key, label, "ok", detail)
    if _archive_readable(installed.archive_path):
        return CheckResult(item.key, label, "ok", detail)
    return CheckResult(item.key, label, "damaged", "아카이브가 열리지 않습니다")


def _llama_part_exists(save_dir: str) -> bool:
    if not os.path.isdir(save_dir):
        return False
    return any(_LLAMA_PART_RE.match(name) for name in os.listdir(save_dir))
```

파일 상단 import에 `import re` 추가.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests\test_essential_check.py -v`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add Core/essential_check.py tests/test_essential_check.py
git commit -m "feat: 필수 파일 점검의 llama.cpp 판정을 스캔 기반으로 — 설치 빌드 표시"
```

---

### Task 5: `model_registrys.py` — LlamaCpp 항목을 `latest_release`로

**Files:**
- Modify: `Ui/model_registrys.py`
- Test: `tests/test_model_registrys.py`

- [ ] **Step 1: 테스트 교체**

`tests/test_model_registrys.py`에서 `from Core.LlamaCpp import binaries` import 삭제, `test_llamacpp_url_derived_from_binaries_constants`를 다음으로 교체:

```python
def test_llamacpp_item_is_latest_release_kind():
    """llama.cpp는 클릭 시점에 GitHub 최신 릴리즈를 조회해 받는다 — 고정 URL 없음."""
    for system in ("Windows", "Linux"):
        item = next(i for i in build_essential_registry(system=system) if i.key == "LlamaCpp")
        assert item.kind == "latest_release"
        assert item.source == ""
        assert item.save_dir == os.path.join(server_config.LIB_DIR, "LlamaCpp")
        assert item.extract_dir == ""  # 해제는 기동 시 binaries.py 담당
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_model_registrys.py -v`
Expected: 교체한 테스트 FAIL (`kind == "direct_archive"`)

- [ ] **Step 3: 구현**

`Ui/model_registrys.py`:
- `from Core.LlamaCpp import binaries` import 삭제, `_LLAMA_RELEASE_BASE` 상수 삭제.
- `EssentialItem`의 `kind` 주석을 `"hf_repo" | "direct_archive" | "latest_release"`로 갱신.
- `build_essential_registry`의 docstring과 LlamaCpp 항목 교체:

```python
def build_essential_registry(system: Optional[str] = None) -> List[EssentialItem]:
    """현재 OS에 맞는 필수 파일 5종을 돌려준다.

    llama.cpp는 kind="latest_release" — 다운로드 클릭 시점에 GitHub 최신 릴리즈를
    조회해 현재 OS의 Vulkan 아카이브를 받는다 (Core/LlamaCpp/releases.py).
    기동 시 binaries.resolve_server_binary()가 Lib/LlamaCpp/ 스캔으로 최고 빌드를
    찾으므로 받은 파일명과 항상 정합한다.
    ffmpeg은 윈도우 전용 — 다른 OS는 enabled=False로 내려가 UI에서 비활성 표시된다.
    """
    system = system or platform.system()
    lib = server_config.LIB_DIR
    return [
        EssentialItem(
            key="LlamaCpp", kind="latest_release", source="",
            save_dir=os.path.join(lib, "LlamaCpp"),
        ),
        # ... (GptSoVits 이하 기존 그대로)
    ]
```

- [ ] **Step 4: 통과 확인 + 상수 잔존 참조 검사**

Run: `python -m pytest tests\test_model_registrys.py -v`
Expected: 전부 PASS

Run: `grep -rn "WIN_ARCHIVE\|LINUX_ARCHIVE\|WIN_BIN_DIR\|LINUX_BIN_DIR\|binaries\.BUILD" Core Ui tests` (Git Bash) 또는 Grep 도구
Expected: 테스트 파일의 로컬 상수 정의만 남고, `binaries.` 접두 참조는 0건

- [ ] **Step 5: Commit**

```bash
git add Ui/model_registrys.py tests/test_model_registrys.py
git commit -m "feat: llama.cpp 필수 항목을 latest_release로 — 고정 빌드 URL 제거"
```

---

### Task 6: `ArchiveDownloadTask` — URL 지연 해석 + 완료 훅

**Files:**
- Modify: `Ui/archive_download_task.py`
- Test: `tests/test_archive_download_task_latest.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_archive_download_task_latest.py`:

```python
# Ui/archive_download_task.py의 url_provider(지연 URL 해석)/on_complete 훅 커버.
# 실제 네트워크 없이 _download를 대체해 start()의 해석 단계만 검증한다.
import sys

import pytest
from PyQt5.QtWidgets import QApplication, QLabel, QProgressBar, QPushButton, QWidget

from Ui.archive_download_task import ArchiveDownloadTask


@pytest.fixture(scope="module")
def qapp():
    return QApplication.instance() or QApplication(sys.argv[:1])


def _make_task(qapp, tmp_path, **kwargs):
    root = QWidget()
    widgets = dict(
        btn_start=QPushButton(root), btn_cancel=QPushButton(root),
        bar=QProgressBar(root), lbl_percent=QLabel(root), lbl_speed=QLabel(root),
        lbl_eta=QLabel(root), lbl_status=QLabel(root),
    )
    task = ArchiveDownloadTask(parent=root, save_dir=str(tmp_path), extract_dir="",
                               **widgets, **kwargs)
    return root, task


def test_requires_url_or_provider(qapp, tmp_path):
    with pytest.raises(ValueError):
        _make_task(qapp, tmp_path, url="")


def test_provider_resolves_url_and_paths_at_start(qapp, tmp_path, monkeypatch):
    _, task = _make_task(
        qapp, tmp_path,
        url_provider=lambda: "https://example.com/llama-b10300-bin-win-vulkan-x64.zip")
    called = []
    monkeypatch.setattr(task, "_download", lambda: called.append(True))

    task.start()

    assert called == [True]
    assert task.url.endswith("b10300-bin-win-vulkan-x64.zip")
    assert task.filename == "llama-b10300-bin-win-vulkan-x64.zip"
    assert task.archive_path.endswith("llama-b10300-bin-win-vulkan-x64.zip")


def test_provider_failure_shows_status_and_aborts(qapp, tmp_path, monkeypatch):
    def boom():
        raise OSError("no network")
    _, task = _make_task(qapp, tmp_path, url_provider=boom)
    monkeypatch.setattr(task, "_download", lambda: pytest.fail("다운로드가 시작되면 안 됨"))

    task.start()

    assert "최신 버전 확인 실패" in task.lbl_status.text()
    assert not task._is_running                      # 재클릭 가능 상태


def test_static_url_keeps_existing_behavior(qapp, tmp_path, monkeypatch):
    _, task = _make_task(qapp, tmp_path, url="https://example.com/GptSoVits.zip")
    called = []
    monkeypatch.setattr(task, "_download", lambda: called.append(True))

    task.start()

    assert called == [True]
    assert task.filename == "GptSoVits.zip"
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_archive_download_task_latest.py -v`
Expected: FAIL — `url_provider` 인자 없음(TypeError), `ValueError` 미발생

- [ ] **Step 3: 구현**

`Ui/archive_download_task.py`:

(1) 파일 헤더 주석의 용도 설명에 "llama.cpp는 url_provider로 클릭 시점에 최신 릴리즈 URL을 해석한다" 한 줄 추가. `import logging` 추가 후 로거 정의:

```python
logger = logging.getLogger("system.controllers")
```

(2) `__init__` 시그니처·초기화 수정:

```python
    def __init__(self, parent, save_dir: str, extract_dir: str,
                 btn_start, btn_cancel, bar, lbl_percent, lbl_speed, lbl_eta, lbl_status,
                 url: str = "", url_provider=None, on_complete=None):
        super().__init__(parent)

        if not url and url_provider is None:
            raise ValueError("url 또는 url_provider 중 하나는 필요합니다")

        self.url = url
        self.url_provider = url_provider    # start() 시점에 호출해 URL 확정 (최신 릴리즈용)
        self.on_complete = on_complete      # 다운로드 성공 시 (archive_path) 콜백
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.filename = url.rsplit("/", 1)[-1] if url else ""
        self.archive_path = os.path.join(save_dir, self.filename) if self.filename else ""
```

(나머지 위젯/상태/타이머 초기화는 기존 그대로)

주의: 기존 호출부(`download_controller.py`)는 `url=`을 키워드로 넘기므로 인자 순서 변경은 안전하다 — Step 4에서 전체 테스트로 확인.

(3) `start()` 수정:

```python
    def start(self):
        """다운로드(+지정 시 해제)를 시작한다. 완료까지 processEvents로 UI를 살린다."""
        if self._is_running:
            return
        if self.url_provider is not None:
            self.lbl_status.setText("상태: 최신 버전 확인 중...")
            QCoreApplication.processEvents()
            try:
                self.url = self.url_provider()
            except Exception as e:
                logger.warning(f"[다운로드] 최신 버전 확인 실패: {type(e).__name__}: {e}")
                self.lbl_status.setText("상태: 최신 버전 확인 실패 — 네트워크를 확인하세요")
                return
            self.filename = self.url.rsplit("/", 1)[-1]
            self.archive_path = os.path.join(self.save_dir, self.filename)
        if self.extract_dir and os.path.isdir(self.extract_dir) and os.listdir(self.extract_dir):
            self.bar.setValue(100)
            self.lbl_status.setText("상태: 이미 설치됨")
            return
        self._is_running = True
        self._is_cancelled = False
        self._download()
```

(4) `_download()`의 두 성공 지점에서 완료 훅 호출:

- "이미 다운로드됨" 조기 반환 직전 (`if not self.extract_dir:` 블록 안, `return` 앞):

```python
                if not self.extract_dir:
                    self.lbl_status.setText("상태: 이미 다운로드됨")
                    self._notify_complete()
                    return
```

- 정상 완료 블록 끝 (`self.bar.setValue(100)` 다음 줄):

```python
            self.bar.setValue(100)
            self._notify_complete()
```

(5) 헬퍼 추가 (`_on_progress` 위):

```python
    def _notify_complete(self):
        """성공 시 후처리 훅 — 훅 실패가 다운로드 성공 표시를 망치지 않게 격리한다."""
        if self.on_complete is None:
            return
        try:
            self.on_complete(self.archive_path)
        except Exception:
            logger.exception("[다운로드] 완료 후처리(on_complete) 실패")
```

- [ ] **Step 4: 통과 확인 (기존 회귀 포함)**

Run: `python -m pytest tests\test_archive_download_task_latest.py tests\test_download_controller_essentials.py -v`
Expected: 신규 4개 PASS. `test_download_controller_essentials.py`는 이 시점에 LlamaCpp 항목이 여전히 `direct_archive` 픽스처라 PASS 유지 (Task 7에서 갱신).

- [ ] **Step 5: Commit**

```bash
git add Ui/archive_download_task.py tests/test_archive_download_task_latest.py
git commit -m "feat: ArchiveDownloadTask에 url_provider(지연 해석)·on_complete 훅 추가"
```

---

### Task 7: `DownloadController` — latest_release 바인딩

**Files:**
- Modify: `Ui/download_controller.py`
- Test: `tests/test_download_controller_essentials.py`

- [ ] **Step 1: 테스트 갱신·추가**

`tests/test_download_controller_essentials.py`:

(1) import에 추가:

```python
import os
import platform

from Core.LlamaCpp import binaries, releases
```

(2) `_essentials`의 LlamaCpp 항목 교체:

```python
        EssentialItem(key="LlamaCpp", kind="latest_release", source="",
                      save_dir=str(tmp_path / "Lib" / "LlamaCpp")),
```

(3) `test_llamacpp_groupbox_title_shows_archive_name` 교체:

```python
def test_llamacpp_groupbox_title_says_always_latest(qapp, tmp_path):
    """다운로드 전에는 어떤 파일명이 될지 모른다 — '항상 최신' 안내를 보여준다."""
    root, _ = _make_controller(qapp, tmp_path)
    assert "최신" in root.LlamaCppDownloadGroupBox.title()
```

(4) 끝에 추가:

```python
# ── latest_release: 클릭 시점 최신 조회 + 완료 후 구버전 정리 ─────────


def _fake_latest(build="b10300"):
    return releases.LatestRelease(
        build=build,
        win_url=f"https://example.com/llama-{build}-bin-win-vulkan-x64.zip",
        linux_url=f"https://example.com/llama-{build}-bin-ubuntu-vulkan-x64.tar.gz")


def test_latest_release_task_resolves_url_for_current_os(qapp, tmp_path, monkeypatch):
    _, ctrl = _make_controller(qapp, tmp_path)
    task = ctrl.essential_tasks["LlamaCpp"]
    monkeypatch.setattr(releases, "fetch_latest_release", lambda timeout=5.0: _fake_latest())
    monkeypatch.setattr(platform, "system", lambda: "Windows")
    monkeypatch.setattr(task, "_download", lambda: None)

    task.start()

    assert task.url == "https://example.com/llama-b10300-bin-win-vulkan-x64.zip"


def test_latest_release_fetch_failure_shows_status(qapp, tmp_path, monkeypatch):
    _, ctrl = _make_controller(qapp, tmp_path)
    task = ctrl.essential_tasks["LlamaCpp"]

    def boom(timeout=5.0):
        raise OSError("offline")
    monkeypatch.setattr(releases, "fetch_latest_release", boom)

    task.start()

    assert "최신 버전 확인 실패" in task.lbl_status.text()


def test_latest_release_on_complete_cleans_old_and_updates_title(qapp, tmp_path, monkeypatch):
    root, ctrl = _make_controller(qapp, tmp_path)
    task = ctrl.essential_tasks["LlamaCpp"]
    save_dir = str(tmp_path / "Lib" / "LlamaCpp")
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with open(old, "w", encoding="utf-8") as f:
        f.write("old")
    new_archive = os.path.join(save_dir, "llama-b10300-bin-win-vulkan-x64.zip")
    with open(new_archive, "w", encoding="utf-8") as f:
        f.write("new")
    monkeypatch.setattr(releases, "fetch_latest_release", lambda timeout=5.0: _fake_latest())
    monkeypatch.setattr(platform, "system", lambda: "Windows")

    task.url_provider()                  # 클릭 해석 단계 — resolved 빌드 기록
    task.on_complete(new_archive)        # 다운로드 완료 훅

    assert not os.path.exists(old)                                  # 구버전 삭제
    assert os.path.exists(new_archive)                              # 최신 유지
    assert "llama-b10300-bin-win-vulkan-x64.zip" in root.LlamaCppDownloadGroupBox.title()
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_download_controller_essentials.py -v`
Expected: latest_release 관련 신규·갱신 테스트 FAIL (kind 미지원으로 hf_repo 분기로 빠짐)

- [ ] **Step 3: 구현**

`Ui/download_controller.py`:

(1) import 추가:

```python
import platform

from Core.LlamaCpp import binaries, releases
```

(2) `_bind_essential_tasks`의 태스크 생성 분기 교체:

```python
            try:
                if item.kind == "latest_release":
                    task = self._make_latest_release_task(
                        item, btn_start, btn_cancel, bar, lbl_pct, lbl_spd, lbl_eta, lbl_stat)
                elif item.kind == "direct_archive":
                    task = ArchiveDownloadTask(
                        parent=self.w, url=item.source,
                        save_dir=item.save_dir, extract_dir=item.extract_dir,
                        btn_start=btn_start, btn_cancel=btn_cancel, bar=bar,
                        lbl_percent=lbl_pct, lbl_speed=lbl_spd,
                        lbl_eta=lbl_eta, lbl_status=lbl_stat,
                    )
                else:
                    # hf_repo — 저장 경로는 DownloadTask가 키(Emotion/Router)로
                    # server_config 로드 경로 상수를 그대로 사용한다.
                    task = DownloadTask(
                        parent=self.w, save_dir=self._save_dir,
                        key=item.key, repo_id=item.source,
                        btn_start=btn_start, btn_cancel=btn_cancel, bar=bar,
                        lbl_percent=lbl_pct, lbl_speed=lbl_spd,
                        lbl_eta=lbl_eta, lbl_status=lbl_stat,
                    )
```

(3) 기존 그룹박스 title 블록(`if box is not None and item.kind == "direct_archive" and item.key == "LlamaCpp":`)을 교체:

```python
                # llama.cpp 행: 다운로드 전에는 파일명을 알 수 없다 — 최신 정책 안내
                box = getattr(self.w, f"{item.key}DownloadGroupBox", None)
                if box is not None and item.kind == "latest_release":
                    box.setTitle("llama.cpp (Vulkan) — 항상 최신 버전을 받습니다")
```

(4) 메서드 추가 (`_bind_essential_tasks` 아래):

```python
    def _make_latest_release_task(self, item, btn_start, btn_cancel, bar,
                                  lbl_pct, lbl_spd, lbl_eta, lbl_stat):
        """클릭 시점에 GitHub 최신 릴리즈를 조회해 받는 태스크 (llama.cpp).

        성공 시 구버전 아카이브·해제 폴더를 정리하고 그룹박스 title을 실제
        받은 파일명으로 갱신한다.
        """
        resolved = {}

        def provider():
            rel = releases.fetch_latest_release()
            resolved["build"] = rel.build
            return rel.url_for(platform.system())

        def on_complete(archive_path):
            build = resolved.get("build")
            if build:
                binaries.cleanup_old_builds(item.save_dir, build)
            box = getattr(self.w, f"{item.key}DownloadGroupBox", None)
            if box is not None:
                box.setTitle(f"llama.cpp (Vulkan) — {os.path.basename(archive_path)}")

        return ArchiveDownloadTask(
            parent=self.w, url="", url_provider=provider, on_complete=on_complete,
            save_dir=item.save_dir, extract_dir=item.extract_dir,
            btn_start=btn_start, btn_cancel=btn_cancel, bar=bar,
            lbl_percent=lbl_pct, lbl_speed=lbl_spd, lbl_eta=lbl_eta, lbl_status=lbl_stat,
        )
```

파일 헤더 주석에 latest_release 항목 설명 한 줄 추가.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests\test_download_controller_essentials.py tests\test_archive_download_task_latest.py -v`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add Ui/download_controller.py tests/test_download_controller_essentials.py
git commit -m "feat: llama.cpp 다운로드를 클릭 시점 최신 조회로 — 완료 시 구버전 자동 정리"
```

---

### Task 8: 기동 시 업데이트 확인 — `SystemController`

**Files:**
- Modify: `Ui/system_controller.py`
- Test: `tests/test_llamacpp_update_logging.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_update_logging.py`:

```python
# Ui/system_controller._log_llamacpp_update_check 커버: 최신/구버전/미설치/조회 실패
# 시나리오별 로그 레벨·문구. 네트워크·스레드 없이 워커 함수를 직접 호출한다.
import logging

import pytest

import Ui.system_controller as sc
from Core.LlamaCpp.binaries import InstalledBuild
from Core.LlamaCpp.releases import LatestRelease

LOGGER = "system.controllers"


def _run(monkeypatch, caplog, latest, installed):
    if isinstance(latest, Exception):
        def fetch(timeout=5.0):
            raise latest
    else:
        def fetch(timeout=5.0):
            return latest
    monkeypatch.setattr(sc.releases, "fetch_latest_release", fetch)
    monkeypatch.setattr(sc.binaries, "find_installed", lambda base_dir, system: installed)
    caplog.set_level(logging.DEBUG, logger=LOGGER)
    sc.SystemController._log_llamacpp_update_check()
    return [r for r in caplog.records if "[업데이트]" in r.message]


def _installed(build):
    return InstalledBuild(build=build, archive_path="", exe_path="x")


def test_newer_release_logs_warning_with_guidance(monkeypatch, caplog):
    records = _run(monkeypatch, caplog,
                   LatestRelease("b10300", "w", "l"), _installed("b10186"))

    assert len(records) == 1
    assert records[0].levelno == logging.WARNING
    assert "b10300" in records[0].message
    assert "b10186" in records[0].message
    assert "필수 파일" in records[0].message


def test_up_to_date_logs_info(monkeypatch, caplog):
    records = _run(monkeypatch, caplog,
                   LatestRelease("b10186", "w", "l"), _installed("b10186"))

    assert len(records) == 1
    assert records[0].levelno == logging.INFO
    assert "최신 버전" in records[0].message


def test_not_installed_stays_silent(monkeypatch, caplog):
    """미설치는 필수 파일 점검이 이미 안내한다 — 중복 로그 금지."""
    records = _run(monkeypatch, caplog, LatestRelease("b10300", "w", "l"), None)

    assert records == []


def test_fetch_failure_logs_single_info(monkeypatch, caplog):
    records = _run(monkeypatch, caplog, OSError("offline"), _installed("b10186"))

    assert len(records) == 1
    assert records[0].levelno == logging.INFO
    assert "확인 실패" in records[0].message


def test_unparseable_tag_logs_debug_only(monkeypatch, caplog):
    """태그 형식이 바뀌어 비교 불가면 사용자용 안내 없이 debug만 남긴다."""
    records = _run(monkeypatch, caplog,
                   LatestRelease("v1.0", "w", "l"), _installed("b10186"))

    assert all(r.levelno == logging.DEBUG for r in records)


def test_worker_exception_does_not_propagate(monkeypatch, caplog):
    """어떤 예외도 워커 밖(스레드 크래시 로그)으로 전파되지 않는다."""
    monkeypatch.setattr(sc.releases, "fetch_latest_release",
                        lambda timeout=5.0: LatestRelease("b10300", "w", "l"))

    def boom(base_dir, system):
        raise RuntimeError("scan exploded")
    monkeypatch.setattr(sc.binaries, "find_installed", boom)
    caplog.set_level(logging.DEBUG, logger=LOGGER)

    sc.SystemController._log_llamacpp_update_check()   # 예외 없이 반환해야 함
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_llamacpp_update_logging.py -v`
Expected: FAIL — `sc.releases` 없음(AttributeError)

- [ ] **Step 3: 구현**

`Ui/system_controller.py`:

(1) import 추가 (기존 import 블록에):

```python
import platform
import threading

from Core.LlamaCpp import binaries, releases
```

(2) `__init__`의 `self._log_essential_check()` 호출 다음 줄에 추가:

```python
        # 9. llama.cpp 최신 릴리즈 확인 (백그라운드 — 기동을 막지 않음)
        self._start_llamacpp_update_check()
```

(3) `_log_essential_check` 메서드 아래에 추가:

```python
    def _start_llamacpp_update_check(self):
        """백그라운드에서 llama.cpp 최신 릴리즈를 확인한다 (기동 블로킹 없음)."""
        threading.Thread(target=self._log_llamacpp_update_check,
                         name="llamacpp-update-check", daemon=True).start()

    @staticmethod
    def _log_llamacpp_update_check():
        """(워커 스레드) 최신 릴리즈 조회 → 설치본과 비교해 로그로 안내.

        logger 호출은 QtLogHandler가 pyqtSignal로 메인 스레드에 전달하므로
        워커 스레드에서 안전하다. 어떤 실패도 밖으로 전파하지 않는다.
        """
        try:
            latest = releases.fetch_latest_release()
        except Exception as e:
            logger.info(f"[업데이트] llama.cpp 업데이트 확인 실패 — "
                        f"오프라인이면 무시하세요 ({type(e).__name__})")
            return
        try:
            installed = binaries.find_installed(
                os.path.join(server_config.LIB_DIR, "LlamaCpp"), platform.system())
            if installed is None:
                return  # 미설치 — 필수 파일 점검이 이미 안내했다

            current = releases.build_number(installed.build)
            newest = releases.build_number(latest.build)
            if current is None or newest is None:
                logger.debug(f"[업데이트] 빌드 번호 비교 불가 "
                             f"(설치 {installed.build}, 최신 {latest.build})")
                return
            if newest > current:
                logger.warning(f"[업데이트] llama.cpp 새 버전 {latest.build} 출시 "
                               f"(현재 {installed.build}) — 라이브러리 탭 → 필수 파일에서 "
                               f"다운로드하세요")
            else:
                logger.info(f"[업데이트] llama.cpp 최신 버전입니다 ({installed.build})")
        except Exception:
            logger.exception("[업데이트] llama.cpp 업데이트 확인 중 오류")
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests\test_llamacpp_update_logging.py tests\test_startup_check_logging.py -v`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add Ui/system_controller.py tests/test_llamacpp_update_logging.py
git commit -m "feat: 기동 시 llama.cpp 최신 릴리즈 확인 — 새 버전이면 로그로 안내"
```

---

### Task 9: 전체 검증

**Files:** 없음 (검증만)

- [ ] **Step 1: 전체 테스트 실행**

Run: `python -m pytest tests -v`
Expected: 전부 PASS (기존 360개 + 신규 약 30개). 실패가 있으면 원인을 고치고 재실행 — 특히 삭제된 `binaries` 상수를 참조하는 곳이 남아 있지 않은지 확인.

- [ ] **Step 2: 상수 잔존 참조 최종 검사**

Grep: pattern `binaries\.(BUILD|WIN_ARCHIVE|LINUX_ARCHIVE|WIN_BIN_DIR|LINUX_BIN_DIR)` (프로젝트 전체 *.py)
Expected: 0건

- [ ] **Step 3: 수동 스모크 항목을 사용자에게 안내 (실행은 사용자)**

자동화 불가 — 완료 보고에 다음 미결 항목을 명시한다:
1. 실제 앱 기동 → 로그창에 `[업데이트]` 안내 확인 (온라인/오프라인 각 1회)
2. 필수 파일 탭에서 llama.cpp 다운로드 → 최신 아카이브 수신·구버전 삭제·그룹박스 title 갱신 확인
3. 서버 시작 → 새 빌드 자동 해제·기동 확인
