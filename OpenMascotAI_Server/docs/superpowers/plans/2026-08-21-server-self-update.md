# 서버 자체 업데이트 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버 관리 패널이 GitHub Release의 최신 서버 빌드를 확인·안내하고, '업데이트' 탭에서 수동으로 내려받아 별도 적용기가 파일 교체(백업·롤백·사용자 데이터 불가침) → pip 재설치 → 관리 패널 재기동을 수행하게 한다. `/health`에 서버 버전을 노출하고 클라이언트가 버전 불일치를 안내한다.

**Architecture:** 순수 로직(`semver`·`feed`·`manifest`·`applier`)은 `Core/manager/update/`에 두고 pytest로 고정한다(적용기는 표준 라이브러리만). `UpdateService`가 기존 `ArchiveJob`(진행률·취소)과 `Supervisor`·`shutdown_event`를 엮고, `app.py`가 `/api/update/*`·`/api/state.update`를 노출하며, 웹 UI는 `js/tabs/update.js` + 사이드바 배너. 기동 시 `startup_checks`에 확인 한 줄. 적용은 `scripts/apply_update.py`가 stage 안에서 돌며 `root`를 교체한다(클라이언트 `UpdateApplier` 패턴).

**Tech Stack:** Python 3.11+ (FastAPI/uvicorn, urllib, zipfile, hashlib) · pytest · 바닐라 ESM JS · PowerShell 5.1(패키징) · Unity C#(클라 호환성)

**스펙:** `docs/superpowers/specs/2026-08-21-server-self-update-design.md`

---

## 실행 규칙 (공통)

- 서버 테스트: `cd C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Server; venv\Scripts\python -m pytest -q <경로>` (venv 있음). 전체: `venv\Scripts\python -m pytest -q`.
- 클라 테스트(Task 9): Unity 배치(에디터 닫기, `-quit` 금지) — `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Intro.Tests" -testResults "$env:TEMP\su-N.xml" -logFile "$env:TEMP\su-N.log"`.
- 커밋은 리포 루트에서, 메시지 끝 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. 경로 약어 `SRV = OpenMascotAI_Server`, `CLI = OpenMascotAI_Client`.
- 로거 이름은 `system.manager.update` (`system.` 접두가 있어야 웹 로그창에 뜬다). 새 `/api/...` 라우트는 `app.mount("/", StaticFiles…)` **앞**에.

## 파일 구조

| 파일 | 책임 |
|---|---|
| `SRV/Core/__version__.py` (신규) | 버전 원천 |
| `SRV/Core/server/app.py`, `SRV/Core/manager/app.py` (수정) | `/health.version`, `/api/state.version/update`, `/api/update/*`, 부팅 정리, 적용 마무리 |
| `SRV/Core/manager/update/__init__.py`, `semver.py`, `feed.py`, `manifest.py`, `applier.py`, `service.py` (신규) | 순수 로직 + 오케스트레이션 |
| `SRV/scripts/apply_update.py` (신규) | 적용기 진입점(stage에서 실행) |
| `SRV/Core/manager/startup_checks.py` (수정) | 기동 시 확인 로그 |
| `SRV/Ui/web/index.html`, `js/main.js`, `js/tabs/update.js`(신규), `css/style.css` (수정) | 탭·배너 |
| `scripts/package-release.ps1` (수정) | 서버 zip + 매니페스트 + sha256, 버전 일치 검사 |
| `CLI/.../Intro/Model/VersionCompat.cs`(신규), `Status/ServerStatus.cs`, `Server/ServerClient.cs`, `Settings/RuntimeState.cs` (수정) | 호환성 안내 |
| 테스트: `SRV/tests/test_version.py`, `tests/manager/test_update_{semver,feed,manifest,applier,service}.py`, `tests/manager/test_manager_app.py`(추가), `tests/test_web_ui_static.py`(추가), `CLI/.../Tests/EditMode/Intro/VersionCompatTests.cs` | |

---

### Task 1: 버전 원천 + `/health`·`/api/state` 노출

**Files:** Create `SRV/Core/__version__.py`; Modify `SRV/Core/server/app.py`, `SRV/Core/manager/app.py`; Test `SRV/tests/test_version.py`, `SRV/tests/manager/test_manager_app.py`

- [ ] **Step 1: 테스트**

`SRV/tests/test_version.py`(신규):
```python
# Core/__version__.py — 서버 버전 원천. 클라이언트 bundleVersion과 같은 번호(릴리스 태그 vX.Y.Z 하나).
import re
import asyncio

from Core.__version__ import __version__


def test_version_is_plain_semver():
    assert re.fullmatch(r"\d+\.\d+\.\d+", __version__), __version__


def test_main_server_health_exposes_version(monkeypatch):
    # Core/server/app.py의 /health — 클라이언트가 버전 불일치를 안내하는 근거.
    import Core.server.app as server_app
    monkeypatch.setattr(server_app, "SERVER_IS_READY", True)
    resp = asyncio.run(server_app.health())
    import json
    body = json.loads(resp.body)
    assert body["status"] == "ok"
    assert body["version"] == __version__
```
`SRV/tests/manager/test_manager_app.py` `test_state_endpoint`에 단언 추가:
```python
        assert body["version"]            # Core/__version__
```
(`import` 상단에 `from Core.__version__ import __version__` 추가 후 `assert body["version"] == __version__`.)

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python -m pytest -q tests/test_version.py tests/manager/test_manager_app.py::test_state_endpoint` → `ModuleNotFoundError: Core.__version__`.

- [ ] **Step 3: 구현**

`SRV/Core/__version__.py`:
```python
"""서버 버전 원천 — 클라이언트 `ProjectSettings.asset`의 bundleVersion과 같은 번호를 쓴다
(릴리스 태그 vX.Y.Z 하나로 클라 zip·서버 zip을 함께 묶는다). scripts/package-release.ps1이 둘의 일치를 검사한다."""
__version__ = "1.2.5"
```
`SRV/Core/server/app.py` — import 줄(`import Core.server_config as server_config` 근처)에 `from Core.__version__ import __version__` 추가; `/health` 성공 응답에 `"version": __version__,` 추가:
```python
    return JSONResponse(content={
        "status": "ok",
        "version": __version__,
        "model_name": server_config.LLM.LOCATION_MODEL,
        "character_name": server_config.LLM.LLM_CHARACTER_NAME
    })
```
`SRV/Core/manager/app.py` — import에 `from Core.__version__ import __version__`; `/api/state` 반환 dict에 `"version": __version__,` 추가(`"platform"` 줄 아래). (`"update"` 필드는 Task 6.)

- [ ] **Step 4: 통과** — 같은 명령 → passed. `/health` 테스트가 `Core.server.app` import 부작용으로 실패하면(무거운 import·환경), 테스트를 정적 검사로 대체: `assert '"version": __version__' in open("Core/server/app.py", encoding="utf-8").read()` — 보고에 명시.
- [ ] **Step 5: 커밋** — `feat(server): Core/__version__ + /health·/api/state에 버전 노출 (서버 업데이트 1/10)`

---

### Task 2: `semver.py`

**Files:** Create `SRV/Core/manager/update/__init__.py`(빈 파일, 주석 한 줄), `SRV/Core/manager/update/semver.py`; Test `SRV/tests/manager/test_update_semver.py`

- [ ] **Step 1: 테스트**
```python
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
```
- [ ] **Step 2: 실패 확인** — `venv\Scripts\python -m pytest -q tests/manager/test_update_semver.py` → `ModuleNotFoundError`.
- [ ] **Step 3: 구현**

`SRV/Core/manager/update/__init__.py`:
```python
# 서버 자체 업데이트 — 순수 로직(semver/feed/manifest/applier) + 오케스트레이션(service).
# applier는 표준 라이브러리만 쓴다(새 requirements가 설치되기 전에 stage에서 실행된다).
```
`SRV/Core/manager/update/semver.py`:
```python
"""릴리스 태그/앱 버전의 순수 비교 — "v1.2.6"·"1.2.6"·"1.2"(누락 자리 0). '-'/'+' 뒤는 무시.
클라이언트 `Intro/Model/SemVer.cs`와 같은 규칙이어야 한다(양쪽이 같은 태그를 해석한다)."""
import re
from dataclasses import dataclass
from functools import total_ordering
from typing import Optional

_RE = re.compile(r"^[vV]?(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:[-+].*)?$")


@total_ordering
@dataclass(frozen=True)
class SemVer:
    major: int
    minor: int
    patch: int

    @classmethod
    def parse(cls, text) -> Optional["SemVer"]:
        if not isinstance(text, str):
            return None
        m = _RE.match(text.strip())
        if not m:
            return None
        return cls(int(m.group(1)), int(m.group(2) or 0), int(m.group(3) or 0))

    def _key(self):
        return (self.major, self.minor, self.patch)

    def __lt__(self, other):
        return self._key() < other._key()

    def __eq__(self, other):
        return isinstance(other, SemVer) and self._key() == other._key()

    def __hash__(self):
        return hash(self._key())

    def __str__(self):
        return f"{self.major}.{self.minor}.{self.patch}"


def display(text) -> str:
    """표시용 — 파싱되면 항상 "v1.2.6" 꼴, 아니면 원문(없으면 "")."""
    v = SemVer.parse(text)
    return f"v{v}" if v else (text or "")
```
(`@dataclass(frozen=True)` + 명시 `__eq__`/`__hash__`: dataclass의 eq=True 기본과 충돌하지 않도록 `@dataclass(frozen=True, eq=False)`로 선언할 것 — 위 코드의 데코레이터를 `@dataclass(frozen=True, eq=False)`로 쓴다.)
- [ ] **Step 4: 통과** → 커밋 `feat(server): update.semver — 릴리스 태그 파싱·비교 (서버 업데이트 2/10)`

---

### Task 3: `feed.py` — latest 릴리스 조회

**Files:** Create `SRV/Core/manager/update/feed.py`; Test `SRV/tests/manager/test_update_feed.py`

- [ ] **Step 1: 테스트**
```python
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
    _patch(monkeypatch, _payload(assets=[{"name": "OpenMascotAI-v1.2.6-win64.zip",
                                          "browser_download_url": "https://e/c.zip"}]))
    with pytest.raises(RuntimeError):
        feed.fetch_latest(feed.LATEST_API_URL)


def test_fetch_propagates_network_error(monkeypatch):
    monkeypatch.setattr("urllib.request.urlopen", lambda req, timeout=None: (_ for _ in ()).throw(OSError("no net")))
    with pytest.raises(OSError):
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
```
- [ ] **Step 2: 실패 확인** → `ModuleNotFoundError`.
- [ ] **Step 3: 구현**
```python
"""GitHub latest 릴리스 조회 — 서버 자산(OpenMascotAI-server-vX.Y.Z.zip, .sha256)만 고른다.
Core/LlamaCpp/releases.py와 같은 방식(urllib, UA 필수, 5초). 피드 URL은 환경변수로 바꿀 수 있다(개발/E2E —
file:// 로컬 JSON). 오버라이드가 없을 때는 https만 허용한다(스펙 §1)."""
import json
import os
import re
import urllib.request
from dataclasses import dataclass

LATEST_API_URL = "https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/latest"
FEED_ENV = "OPENMASCOTAI_UPDATE_FEED"
_ZIP_RE = re.compile(r"^OpenMascotAI-server-v.*\.zip$", re.IGNORECASE)
_SHA_RE = re.compile(r"^OpenMascotAI-server-v.*\.zip\.sha256$", re.IGNORECASE)


@dataclass(frozen=True)
class ReleaseInfo:
    tag: str
    zip_url: str
    zip_name: str
    zip_size: int
    sha_url: str   # 사이드카 없으면 ""


def feed_url(env=None) -> tuple[str, bool]:
    """(사용할 latest URL, 오버라이드 활성 여부)."""
    env = os.environ if env is None else env
    override = (env.get(FEED_ENV) or "").strip()
    return (override, True) if override else (LATEST_API_URL, False)


def url_allowed(url: str, override_active: bool) -> bool:
    if not url:
        return False
    return True if override_active else url.lower().startswith("https://")


def fetch_latest(url: str, timeout: float = 5.0) -> ReleaseInfo:
    req = urllib.request.Request(url, headers={
        "Accept": "application/vnd.github+json",
        "User-Agent": "OpenMascotAI",
    })
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = json.load(resp)
    tag = data.get("tag_name") or ""
    zip_url = zip_name = sha_url = ""
    zip_size = 0
    for asset in data.get("assets") or []:
        name = asset.get("name") or ""
        dl = asset.get("browser_download_url") or ""
        if _SHA_RE.match(name):
            if not sha_url and dl:
                sha_url = dl
        elif _ZIP_RE.match(name) and not zip_url and dl:
            zip_url, zip_name = dl, name
            try:
                zip_size = int(asset.get("size") or 0)
            except (TypeError, ValueError):
                zip_size = 0
    if not tag or not zip_url:
        raise RuntimeError(f"릴리스 정보가 불완전합니다 (tag={tag!r}, 서버 zip 자산 없음)")
    return ReleaseInfo(tag=tag, zip_url=zip_url, zip_name=zip_name, zip_size=zip_size, sha_url=sha_url)
```
- [ ] **Step 4: 통과** → 커밋 `feat(server): update.feed — latest 릴리스의 서버 자산 선택·피드 오버라이드·스킴 규칙 (서버 업데이트 3/10)`

---

### Task 4: `manifest.py` — 매니페스트 생성/검증/적용 계획

**Files:** Create `SRV/Core/manager/update/manifest.py`; Test `SRV/tests/manager/test_update_manifest.py`

- [ ] **Step 1: 테스트**
```python
# Core/manager/update/manifest.py — release-manifest.json 생성·검증·적용 계획(덮어쓰기/삭제/불가침).
import json
import os

import pytest

from Core.manager.update import manifest as mf


def _w(root, rel, text):
    p = os.path.join(root, *rel.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f:
        f.write(text)


def test_build_lists_files_with_sha_and_size(tmp_path):
    _w(str(tmp_path), "Core/a.py", "A"); _w(str(tmp_path), "openmascotai.py", "M")
    m = mf.build(str(tmp_path), ["Core/a.py", "openmascotai.py"], "1.2.6")
    assert m["version"] == "1.2.6"
    paths = [f["path"] for f in m["files"]]
    assert paths == ["Core/a.py", "openmascotai.py"]          # 정렬·'/' 구분
    a = m["files"][0]
    assert a["size"] == 1 and a["sha256"] == mf.sha256_bytes(b"A")


def test_save_and_load_roundtrip(tmp_path):
    m = mf.build(str(tmp_path), [], "1.0.0")
    path = os.path.join(str(tmp_path), mf.MANIFEST_NAME)
    mf.save(path, m)
    assert mf.load(path) == m
    assert mf.load(os.path.join(str(tmp_path), "none.json")) is None


@pytest.mark.parametrize("rel,forbidden", [
    ("Core/a.py", False), ("Ui/web/js/main.js", False), ("scripts/apply_update.py", False),
    ("Lib/LlamaCpp/x", True), ("Models/LLM/x.gguf", True), ("data/lucia.db", True), ("venv/Scripts/python.exe", True),
    (".venv/x", True), ("audio_files/a.wav", True), ("temp_images/i.png", True), ("_update/stage/x", True),
    ("config.json", True), ("config_hiyori.json", True), ("config.json.migrated", True), ("mysqldata.sql", True),
    ("Core/__pycache__/a.pyc", True),
])
def test_is_forbidden(rel, forbidden):
    assert mf.is_forbidden(rel) is forbidden


@pytest.mark.parametrize("rel,ok", [
    ("Core/a.py", True), ("a/b/c.txt", True), ("../x", False), ("a/../../x", False), ("/abs", False),
    ("C:/x", False), ("", False), ("..", False), ("a\\..\\b", False),
])
def test_is_safe_rel(rel, ok):
    assert mf.is_safe_rel(rel) is ok


def test_verify_stage_reports_missing_mismatch_unsafe_forbidden(tmp_path):
    stage = str(tmp_path / "stage")
    _w(stage, "Core/a.py", "A"); _w(stage, "Core/b.py", "B-changed")
    m = {"version": "1.2.6", "files": [
        {"path": "Core/a.py", "sha256": mf.sha256_bytes(b"A"), "size": 1},
        {"path": "Core/b.py", "sha256": mf.sha256_bytes(b"B"), "size": 1},          # 내용 불일치
        {"path": "Core/c.py", "sha256": mf.sha256_bytes(b"C"), "size": 1},          # 없음
        {"path": "../evil.py", "sha256": "0" * 64, "size": 1},                       # 경로 탈출
        {"path": "data/lucia.db", "sha256": "0" * 64, "size": 1},                   # 불가침
    ]}
    errs = mf.verify_stage(stage, m)
    joined = "\n".join(errs)
    assert "Core/b.py" in joined and "Core/c.py" in joined and "../evil.py" in joined and "data/lucia.db" in joined
    assert not any("Core/a.py" in e for e in errs)


def test_verify_stage_ok(tmp_path):
    stage = str(tmp_path / "stage"); _w(stage, "Core/a.py", "A")
    m = mf.build(stage, ["Core/a.py"], "1.2.6")
    assert mf.verify_stage(stage, m) == []


def test_plan_overwrites_new_and_deletes_old_only_files():
    old = {"version": "1.2.5", "files": [{"path": "Core/a.py"}, {"path": "Core/gone.py"}, {"path": "data/x"}]}
    new = {"version": "1.2.6", "files": [{"path": "Core/a.py"}, {"path": "Core/new.py"}]}
    p = mf.plan(old, new)
    assert p.overwrite == ["Core/a.py", "Core/new.py"]
    assert p.delete == ["Core/gone.py"]          # 불가침(data/x)은 삭제 후보에서 제외


def test_plan_without_old_manifest_deletes_nothing():
    new = {"version": "1.2.6", "files": [{"path": "Core/a.py"}]}
    p = mf.plan(None, new)
    assert p.overwrite == ["Core/a.py"] and p.delete == []
```
- [ ] **Step 2: 실패 확인** → `ModuleNotFoundError`.
- [ ] **Step 3: 구현**
```python
"""release-manifest.json — 릴리스 zip에 동봉되는 파일 목록(경로·sha256·크기)과 적용 계획.

규칙(스펙 §1): 매니페스트의 파일만 덮어쓰고, 이전 매니페스트에만 있던 파일만 지운다. 사용자 데이터·런타임
자산(`FORBIDDEN_*`)은 zip에 들어 있어도 쓰지 않고, 삭제 후보에서도 뺀다. 표준 라이브러리만 사용(적용기에서도 쓴다)."""
import fnmatch
import hashlib
import json
import os
from dataclasses import dataclass, field

MANIFEST_NAME = "release-manifest.json"

FORBIDDEN_PREFIXES = ("Lib/", "Models/", "data/", "venv/", ".venv/", "audio_files/", "temp_images/", "_update/")
FORBIDDEN_FILES = ("mysqldata.sql",)
FORBIDDEN_GLOBS = ("config*.json", "*.migrated")


def normalize(rel: str) -> str:
    return (rel or "").replace("\\", "/").lstrip("/")


def is_safe_rel(rel: str) -> bool:
    """stage/root 밖으로 나갈 수 없는 상대경로인가 — '..' 세그먼트·절대경로·드라이브 거부."""
    if not rel:
        return False
    n = (rel or "").replace("\\", "/")
    if n.startswith("/") or ":" in n:
        return False
    return all(seg != ".." for seg in n.split("/"))


def is_forbidden(rel: str) -> bool:
    n = normalize(rel)
    if any(n.startswith(p) for p in FORBIDDEN_PREFIXES):
        return True
    if "__pycache__/" in n:
        return True
    base = n.rsplit("/", 1)[-1]
    if n in FORBIDDEN_FILES or base in FORBIDDEN_FILES:
        return True
    return any(fnmatch.fnmatch(base, g) for g in FORBIDDEN_GLOBS)


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def build(root: str, rel_files, version: str) -> dict:
    files = []
    for rel in sorted(normalize(r) for r in rel_files):
        p = os.path.join(root, *rel.split("/"))
        files.append({"path": rel, "sha256": sha256_file(p), "size": os.path.getsize(p)})
    return {"version": version, "files": files}


def save(path: str, manifest: dict) -> None:
    with open(path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)


def load(path: str):
    if not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def verify_stage(stage_dir: str, manifest: dict) -> list[str]:
    """stage의 실파일이 매니페스트와 맞는지 — 오류 문구 목록(비면 OK)."""
    errors = []
    for entry in manifest.get("files") or []:
        rel = normalize(entry.get("path", ""))
        if not is_safe_rel(rel):
            errors.append(f"안전하지 않은 경로: {rel}"); continue
        if is_forbidden(rel):
            errors.append(f"불가침 경로가 매니페스트에 있음: {rel}"); continue
        p = os.path.join(stage_dir, *rel.split("/"))
        if not os.path.isfile(p):
            errors.append(f"파일 없음: {rel}"); continue
        if sha256_file(p) != (entry.get("sha256") or "").lower():
            errors.append(f"sha256 불일치: {rel}")
    return errors


@dataclass
class Plan:
    overwrite: list = field(default_factory=list)
    delete: list = field(default_factory=list)


def plan(old_manifest, new_manifest) -> Plan:
    new_paths = [normalize(f["path"]) for f in (new_manifest.get("files") or [])]
    new_set = set(new_paths)
    p = Plan(overwrite=[r for r in new_paths if is_safe_rel(r) and not is_forbidden(r)])
    if old_manifest:
        for f in old_manifest.get("files") or []:
            rel = normalize(f.get("path", ""))
            if rel and rel not in new_set and is_safe_rel(rel) and not is_forbidden(rel):
                p.delete.append(rel)
    return p
```
- [ ] **Step 4: 통과** → 커밋 `feat(server): update.manifest — 릴리스 매니페스트 생성·검증·적용 계획·불가침 규칙 (서버 업데이트 4/10)`

---

### Task 5: `applier.py` + `scripts/apply_update.py`

**Files:** Create `SRV/Core/manager/update/applier.py`, `SRV/scripts/apply_update.py`; Test `SRV/tests/manager/test_update_applier.py`

- [ ] **Step 1: 테스트**
```python
# Core/manager/update/applier.py — 적용기: 대기·백업·적용·삭제·pip·재기동·롤백. 실제 파일, 주입된 프로세스 호출.
import json
import os

import pytest

from Core.manager.update import manifest as mf
from Core.manager.update.applier import Applier


def _w(root, rel, text):
    p = os.path.join(root, *rel.split("/")); os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f: f.write(text)


def _r(root, rel):
    p = os.path.join(root, *rel.split("/"))
    return open(p, encoding="utf-8").read() if os.path.isfile(p) else None


@pytest.fixture
def world(tmp_path):
    root = str(tmp_path / "server"); stage = str(tmp_path / "server" / "_update" / "stage")
    # 구 설치본(매니페스트 있음)
    for rel, t in {"openmascotai.py": "old-main", "Core/a.py": "old-a", "Core/gone.py": "gone",
                   "Ui/web/js/main.js": "old-js", "requirements.txt": "fastapi==1\n",
                   "data/lucia.db": "USER-DB", "config.json": "USER-CFG", "Lib/x.bin": "USER-LIB",
                   "Core/__pycache__/a.cpython-311.pyc": "pyc"}.items():
        _w(root, rel, t)
    old = mf.build(root, ["openmascotai.py", "Core/a.py", "Core/gone.py", "Ui/web/js/main.js", "requirements.txt"], "1.2.5")
    mf.save(os.path.join(root, mf.MANIFEST_NAME), old)
    # 새 버전(stage)
    for rel, t in {"openmascotai.py": "new-main", "Core/a.py": "new-a", "Core/new.py": "new-n",
                   "Ui/web/js/main.js": "new-js", "requirements.txt": "fastapi==1\n",
                   "scripts/apply_update.py": "applier", "data/lucia.db": "ZIP-SHOULD-NOT-WIN"}.items():
        _w(stage, rel, t)
    new = mf.build(stage, ["openmascotai.py", "Core/a.py", "Core/new.py", "Ui/web/js/main.js",
                           "requirements.txt", "scripts/apply_update.py"], "1.2.6")
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), new)
    return root, stage


def _applier(root, stage, **kw):
    log = []
    calls = {"run": [], "spawn": [], "waited": []}
    a = Applier(root, stage, log.append,
                run=kw.get("run", lambda cmd: calls["run"].append(cmd) or 0),
                spawn=kw.get("spawn", lambda cmd, cwd: calls["spawn"].append((cmd, cwd)) or True),
                pid_alive=kw.get("pid_alive", lambda pid: calls["waited"].append(pid) and False),
                sleep=lambda s: None, exit_timeout=1.0)
    return a, log, calls


def test_run_all_applies_deletes_keeps_user_data_and_relaunches(world):
    root, stage = world
    a, log, calls = _applier(root, stage)
    assert a.run_all(old_pid=4242, python_exe="PY") == 0
    assert _r(root, "openmascotai.py") == "new-main" and _r(root, "Core/a.py") == "new-a"
    assert _r(root, "Core/new.py") == "new-n" and _r(root, "Ui/web/js/main.js") == "new-js"
    assert _r(root, "Core/gone.py") is None, "이전 매니페스트에만 있던 파일은 삭제"
    assert _r(root, "data/lucia.db") == "USER-DB" and _r(root, "config.json") == "USER-CFG" and _r(root, "Lib/x.bin") == "USER-LIB"
    assert not os.path.isdir(os.path.join(root, "Core", "__pycache__")), "__pycache__ 정리"
    assert mf.load(os.path.join(root, mf.MANIFEST_NAME))["version"] == "1.2.6"
    assert calls["run"] == [], "requirements 동일 → pip 안 돎"
    assert calls["spawn"] and calls["spawn"][0][0][:2] == ["PY", os.path.join(root, "openmascotai.py")] and calls["spawn"][0][1] == root
    assert not os.path.isdir(os.path.join(root, "_update", "backup"))
    assert any("apply ok" in l for l in log)


def test_run_all_runs_pip_when_requirements_changed(world):
    root, stage = world
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            f["sha256"] = mf.sha256_bytes(b"fastapi==2\n"); f["size"] = len("fastapi==2\n")
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 0
    assert calls["run"] == [["PY", "-m", "pip", "install", "-r", os.path.join(root, "requirements.txt")]]


def test_run_all_rolls_back_when_pip_fails(world):
    root, stage = world
    _w(stage, "requirements.txt", "fastapi==2\n")
    m = mf.load(os.path.join(stage, mf.MANIFEST_NAME))
    for f in m["files"]:
        if f["path"] == "requirements.txt":
            f["sha256"] = mf.sha256_bytes(b"fastapi==2\n"); f["size"] = len("fastapi==2\n")
    mf.save(os.path.join(stage, mf.MANIFEST_NAME), m)
    a, log, calls = _applier(root, stage, run=lambda cmd: 1)
    assert a.run_all(4242, "PY") == 1
    assert _r(root, "openmascotai.py") == "old-main" and _r(root, "Core/a.py") == "old-a"
    assert _r(root, "Core/new.py") is None and _r(root, "Core/gone.py") == "gone"
    assert _r(root, "requirements.txt") == "fastapi==1\n"
    assert mf.load(os.path.join(root, mf.MANIFEST_NAME))["version"] == "1.2.5"
    assert calls["spawn"], "구 버전 재기동"
    assert any("rolled back" in l for l in log)


def test_run_all_aborts_when_old_process_never_exits(world):
    root, stage = world
    a, log, calls = _applier(root, stage, pid_alive=lambda pid: True)
    assert a.run_all(1, "PY") == 1
    assert _r(root, "openmascotai.py") == "old-main" and calls["spawn"] == []


def test_run_all_returns_2_when_relaunch_fails(world):
    root, stage = world
    a, log, calls = _applier(root, stage, spawn=lambda cmd, cwd: False)
    assert a.run_all(4242, "PY") == 2
    assert _r(root, "openmascotai.py") == "new-main"


def test_run_all_refuses_bad_stage(world):
    root, stage = world
    os.remove(os.path.join(stage, mf.MANIFEST_NAME))
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 1 and _r(root, "openmascotai.py") == "old-main"


def test_first_install_without_old_manifest_deletes_nothing(world):
    root, stage = world
    os.remove(os.path.join(root, mf.MANIFEST_NAME))
    a, log, calls = _applier(root, stage)
    assert a.run_all(4242, "PY") == 0
    assert _r(root, "Core/gone.py") == "gone"
```
- [ ] **Step 2: 실패 확인** → `ModuleNotFoundError`.
- [ ] **Step 3: 구현**

`SRV/Core/manager/update/applier.py`:
```python
"""적용기 — stage(새 버전)를 root(설치본)에 적용한다. 표준 라이브러리만.

클라이언트 UpdateApplier와 같은 원칙: 구 프로세스 종료 대기 → 백업 → 교체·삭제 → (pip) → 검증 → 재기동,
실패 시 백업에서 전부 복원하고 구 버전을 띄운다. 프로세스 관련 호출(run/spawn/pid_alive/sleep)은 주입해
테스트에서 대체한다. 모든 단계를 log 콜백으로 남긴다(적용기는 _update/apply.log + 콘솔에 기록)."""
import os
import shutil
import subprocess
import sys
import time

from Core.manager.update import manifest as mf

EXIT_OK, EXIT_FAILED, EXIT_RELAUNCH_FAILED = 0, 1, 2
BACKUP_DIR = "backup"


def pid_alive(pid: int) -> bool:
    """프로세스 존재 확인. Windows에선 os.kill(pid, 0)이 TerminateProcess를 부르므로 절대 쓰지 않는다."""
    if pid <= 0:
        return False
    if os.name == "nt":
        import ctypes
        k = ctypes.windll.kernel32
        PROCESS_QUERY_LIMITED_INFORMATION, STILL_ACTIVE, ERROR_ACCESS_DENIED = 0x1000, 259, 5
        h = k.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
        if not h:
            return ctypes.GetLastError() == ERROR_ACCESS_DENIED   # 접근 거부 = 살아 있음
        try:
            code = ctypes.c_ulong()
            if not k.GetExitCodeProcess(h, ctypes.byref(code)):
                return True
            return code.value == STILL_ACTIVE
        finally:
            k.CloseHandle(h)
    try:
        os.kill(pid, 0)
        return True
    except ProcessLookupError:
        return False
    except PermissionError:
        return True


def spawn_detached(cmd, cwd) -> bool:
    """재기동용 — 새 콘솔(Windows)/새 세션(POSIX)으로 띄우고 핸들을 끊는다."""
    try:
        if os.name == "nt":
            subprocess.Popen(cmd, cwd=cwd, close_fds=True,
                             creationflags=subprocess.CREATE_NEW_CONSOLE | subprocess.CREATE_NEW_PROCESS_GROUP)
        else:
            subprocess.Popen(cmd, cwd=cwd, close_fds=True, start_new_session=True,
                             stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        return True
    except Exception:
        return False


class Applier:
    def __init__(self, root: str, stage: str, log, *, run=subprocess.call, spawn=spawn_detached,
                 pid_alive=pid_alive, sleep=time.sleep, exit_timeout: float = 30.0):
        self.root, self.stage, self.log = root, stage, log
        self._run, self._spawn, self._alive, self._sleep = run, spawn, pid_alive, sleep
        self.exit_timeout = exit_timeout
        self._backup = os.path.join(root, "_update", BACKUP_DIR)
        self._written: list[tuple[str, bool]] = []    # (rel, had_backup)
        self._deleted: list[str] = []

    # ── 진입점 ──────────────────────────────────────────────────────────────
    def run_all(self, old_pid: int, python_exe: str) -> int:
        exe = os.path.join(self.root, "openmascotai.py")
        self.log(f"apply start root={self.root} stage={self.stage} pid={old_pid}")
        new_m = mf.load(os.path.join(self.stage, mf.MANIFEST_NAME))
        if not new_m or not os.path.isfile(os.path.join(self.stage, "openmascotai.py")):
            self.log("abort: stage에 release-manifest.json 또는 openmascotai.py 없음"); return EXIT_FAILED
        if not os.path.isfile(exe) or not os.path.isdir(os.path.join(self.root, "Core")):
            self.log("abort: root가 서버 폴더가 아님(openmascotai.py/Core 없음)"); return EXIT_FAILED
        if not self._wait_exit(old_pid):
            self.log(f"abort: pid {old_pid} 가 {self.exit_timeout}초 안에 종료되지 않음 — 손대지 않음"); return EXIT_FAILED
        try:
            self._apply(new_m, python_exe)
        except Exception as e:
            self.log(f"apply FAILED: {type(e).__name__}: {e}")
            self._rollback()
            self.log("rolled back" if not self._written and not self._deleted else "rolled back (best effort)")
            self.log("relaunch(old) " + ("ok" if self._spawn([python_exe, exe], self.root) else "FAILED"))
            return EXIT_FAILED
        self.log("apply ok")
        ok = self._spawn([python_exe, exe], self.root)
        self.log("relaunch " + ("ok" if ok else "FAILED"))
        return EXIT_OK if ok else EXIT_RELAUNCH_FAILED

    # ── 단계 ────────────────────────────────────────────────────────────────
    def _wait_exit(self, pid: int) -> bool:
        deadline = time.monotonic() + self.exit_timeout
        while self._alive(pid):
            if time.monotonic() >= deadline:
                return False
            self._sleep(0.2)
        return True

    def _apply(self, new_m: dict, python_exe: str):
        errors = mf.verify_stage(self.stage, new_m)
        if errors:
            raise RuntimeError("stage 검증 실패: " + "; ".join(errors[:5]))
        old_m = mf.load(os.path.join(self.root, mf.MANIFEST_NAME))
        p = mf.plan(old_m, new_m)
        shutil.rmtree(self._backup, ignore_errors=True)
        os.makedirs(self._backup, exist_ok=True)

        req_rel = "requirements.txt"
        req_before = self._sha_if_exists(os.path.join(self.root, req_rel))

        # 1) 덮어쓰기(임시 파일 → os.replace), 기존은 백업
        for rel in p.overwrite:
            self._write_file(rel, os.path.join(self.stage, *rel.split("/")))
        # 2) 이전 매니페스트에만 있던 파일 삭제(백업 후)
        for rel in p.delete:
            dst = self._abs(rel)
            if os.path.isfile(dst):
                self._backup_file(rel, dst); os.remove(dst); self._deleted.append(rel)
        # 3) 매니페스트 교체(백업 후)
        self._write_file(mf.MANIFEST_NAME, os.path.join(self.stage, mf.MANIFEST_NAME))
        # 4) __pycache__ 정리(코드 폴더만)
        for top in ("Core", "Ui", "scripts"):
            for dirpath, dirnames, _ in os.walk(os.path.join(self.root, top)):
                for d in list(dirnames):
                    if d == "__pycache__":
                        shutil.rmtree(os.path.join(dirpath, d), ignore_errors=True); dirnames.remove(d)
        self.log(f"overwrote {len(p.overwrite)} files, deleted {len(self._deleted)}")
        # 5) requirements 변경 시 pip
        req_after = self._sha_if_exists(os.path.join(self.root, req_rel))
        if req_after and req_after != req_before:
            cmd = [python_exe, "-m", "pip", "install", "-r", os.path.join(self.root, req_rel)]
            self.log("pip: " + " ".join(cmd))
            if self._run(cmd) != 0:
                raise RuntimeError("pip install 실패")
            self.log("pip ok")
        shutil.rmtree(self._backup, ignore_errors=True)

    def _rollback(self):
        for rel, had_backup in reversed(self._written):
            dst = self._abs(rel); b = os.path.join(self._backup, *rel.split("/"))
            try:
                if had_backup and os.path.isfile(b):
                    shutil.copy2(b, dst)
                elif not had_backup and os.path.isfile(dst):
                    os.remove(dst)
            except Exception as e:
                self.log(f"ROLLBACK {rel} FAILED: {e}")
        for rel in self._deleted:
            b = os.path.join(self._backup, *rel.split("/")); dst = self._abs(rel)
            try:
                os.makedirs(os.path.dirname(dst), exist_ok=True); shutil.copy2(b, dst)
            except Exception as e:
                self.log(f"ROLLBACK restore {rel} FAILED: {e}")
        shutil.rmtree(self._backup, ignore_errors=True)

    # ── 유틸 ────────────────────────────────────────────────────────────────
    def _abs(self, rel: str) -> str:
        return os.path.join(self.root, *rel.split("/"))

    def _backup_file(self, rel: str, src: str):
        b = os.path.join(self._backup, *rel.split("/"))
        os.makedirs(os.path.dirname(b), exist_ok=True)
        shutil.copy2(src, b)

    def _write_file(self, rel: str, src: str):
        dst = self._abs(rel)
        had = os.path.isfile(dst)
        if had:
            self._backup_file(rel, dst)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        self._written.append((rel, had))          # 복사 시도 전에 기록 — 반쯤 쓰인 파일도 롤백 대상
        tmp = dst + ".updtmp"
        shutil.copy2(src, tmp)
        os.replace(tmp, dst)

    @staticmethod
    def _sha_if_exists(path: str):
        return mf.sha256_file(path) if os.path.isfile(path) else None
```
`SRV/scripts/apply_update.py`:
```python
#!/usr/bin/env python
"""서버 자체 업데이트 적용기 — 관리 패널이 stage(새 버전) 안의 이 스크립트를 별도 프로세스로 띄운다.
    python _update/stage/scripts/apply_update.py --root <서버폴더> --stage <stage> --pid <관리 pid> --python <venv python>
stage의 Core.manager.update.applier(새 버전)를 import해 실행하고, 진행을 콘솔과 <root>/_update/apply.log에 남긴다.
표준 라이브러리만 쓴다(새 requirements가 설치되기 전)."""
import argparse
import datetime
import os
import sys


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True); ap.add_argument("--stage", required=True)
    ap.add_argument("--pid", type=int, required=True); ap.add_argument("--python", required=True)
    args = ap.parse_args(argv)
    root, stage = os.path.abspath(args.root), os.path.abspath(args.stage)
    sys.path.insert(0, stage)                                   # 새 버전의 applier를 쓴다
    from Core.manager.update.applier import Applier             # noqa: E402

    log_path = os.path.join(root, "_update", "apply.log")
    os.makedirs(os.path.dirname(log_path), exist_ok=True)

    def log(line: str):
        stamped = f"[{datetime.datetime.now():%H:%M:%S}] {line}"
        print(stamped, flush=True)
        try:
            with open(log_path, "a", encoding="utf-8") as f:
                f.write(stamped + "\n")
        except Exception:
            pass

    print("OpenMascotAI 서버 업데이트 적용 중… (이 창은 끝나면 자동으로 닫힙니다)", flush=True)
    code = Applier(root, stage, log).run_all(args.pid, args.python)
    log(f"exit code {code}")
    return code


if __name__ == "__main__":
    sys.exit(main())
```
- [ ] **Step 4: 통과** — `venv\Scripts\python -m pytest -q tests/manager/test_update_applier.py` → 7 passed.
- [ ] **Step 5: 커밋** — `feat(server): update.applier + scripts/apply_update.py — 대기·백업·적용·삭제·pip·재기동·롤백 (서버 업데이트 5/10)`

---

### Task 6: `service.py` + startup check + `/api/update/*` + `/api/state.update`

**Files:** Create `SRV/Core/manager/update/service.py`; Modify `SRV/Core/manager/startup_checks.py`, `SRV/Core/manager/app.py`; Test `SRV/tests/manager/test_update_service.py`, `SRV/tests/manager/test_manager_app.py`

- [ ] **Step 1: 테스트**

`SRV/tests/manager/test_update_service.py`(신규):
```python
# Core/manager/update/service.py — 확인(check)·적용 오케스트레이션(다운로드→sha256→stage 검증→on_staged)·잔재 정리.
import io
import json
import os
import threading
import zipfile

import pytest

import Core.manager.download_jobs as jobs
from Core.manager.update import feed, manifest as mf
from Core.manager.update.service import UpdateService, KEY


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, t, p): self.events.append((t, p))


class FakeDownloads:
    def __init__(self): self.jobs = {}


class _Resp:
    def __init__(self, data): self._d = data; self.headers = {"Content-Length": str(len(data))}
    def raise_for_status(self): pass
    def iter_content(self, n):
        for i in range(0, len(self._d), n): yield self._d[i:i + n]
    def close(self): pass


def _zip_of_stage(files: dict, version="1.2.6") -> bytes:
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        for rel, text in files.items(): zf.writestr(rel, text)
        entries = [{"path": rel, "sha256": mf.sha256_bytes(text.encode()), "size": len(text.encode())} for rel in sorted(files)]
        zf.writestr(mf.MANIFEST_NAME, json.dumps({"version": version, "files": entries}))
    return buf.getvalue()


def _service(tmp_path, monkeypatch, current="1.2.5"):
    bus, dl = FakeBus(), FakeDownloads()
    staged = threading.Event()
    svc = UpdateService(bus, str(tmp_path), dl, current_version=current, env={})
    svc.on_staged = staged.set
    return svc, bus, dl, staged


def test_check_reports_available_when_newer(tmp_path, monkeypatch):
    svc, bus, _, _ = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 10, ""))
    st = svc.check()
    assert st["available"] is True and st["latest"] == "v1.2.6" and st["current"] == "1.2.5" and st["error"] is None
    assert ("update_status", st) in bus.events


def test_check_not_available_when_same_or_error(tmp_path, monkeypatch):
    svc, _, _, _ = _service(tmp_path, monkeypatch)
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.5", "https://e/s.zip", "s.zip", 10, ""))
    assert svc.check()["available"] is False
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: (_ for _ in ()).throw(OSError("offline")))
    st = svc.check()
    assert st["available"] is False and "OSError" in st["error"]


def test_apply_downloads_verifies_stages_and_calls_on_staged(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new", "Core/a.py": "A", "scripts/apply_update.py": "X"})
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "OpenMascotAI-server-v1.2.6.zip", len(data), "https://e/s.zip.sha256"))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: mf.sha256_bytes(data) + "  OpenMascotAI-server-v1.2.6.zip\n")
    ok, reason = svc.start_apply()
    assert ok, reason
    dl.jobs[KEY].run()
    assert staged.is_set()
    assert os.path.isfile(os.path.join(str(tmp_path), "_update", "stage", "openmascotai.py"))
    assert svc.snapshot()["phase"] == "staged"


def test_apply_fails_on_sha_mismatch(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    data = _zip_of_stage({"openmascotai.py": "new"})
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", len(data), "https://e/s.zip.sha256"))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    monkeypatch.setattr(svc, "_fetch_text", lambda url: "0" * 64 + "  s.zip\n")
    assert svc.start_apply()[0]
    dl.jobs[KEY].run()
    assert not staged.is_set() and svc.snapshot()["phase"] == "failed" and "sha256" in (svc.snapshot()["error"] or "").lower()
    assert not os.path.exists(os.path.join(str(tmp_path), "_update", "server.zip"))


def test_apply_fails_on_manifest_mismatch(tmp_path, monkeypatch):
    svc, bus, dl, staged = _service(tmp_path, monkeypatch)
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("openmascotai.py", "new")
        zf.writestr(mf.MANIFEST_NAME, json.dumps({"version": "1.2.6", "files": [{"path": "openmascotai.py", "sha256": "0" * 64, "size": 3}]}))
    data = buf.getvalue()
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", len(data), ""))
    monkeypatch.setattr(jobs, "http_get_stream", lambda url: _Resp(data))
    assert svc.start_apply()[0]
    dl.jobs[KEY].run()
    assert not staged.is_set() and svc.snapshot()["phase"] == "failed"


def test_start_apply_refuses_while_busy_or_not_newer(tmp_path, monkeypatch):
    svc, bus, dl, _ = _service(tmp_path, monkeypatch, current="1.2.6")
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.2.6", "https://e/s.zip", "s.zip", 1, ""))
    svc.check()
    ok, reason = svc.start_apply()
    assert not ok and "최신" in reason


def test_cleanup_leftovers_moves_log_and_removes_dir(tmp_path):
    svc, _, _, _ = _service(tmp_path, None)
    upd = os.path.join(str(tmp_path), "_update"); os.makedirs(os.path.join(upd, "stage"))
    with open(os.path.join(upd, "apply.log"), "w", encoding="utf-8") as f: f.write("apply ok\n")
    svc.cleanup_leftovers()
    assert not os.path.isdir(upd)
    assert open(os.path.join(str(tmp_path), "update-last.log"), encoding="utf-8").read() == "apply ok\n"
    assert "apply ok" in svc.read_last_log()
```
`SRV/tests/manager/test_manager_app.py`에 추가:
```python
def test_state_has_update_section_and_update_check_route(tmp_path, monkeypatch):
    from Core.manager.update import feed
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v9.9.9", "https://e/s.zip", "s.zip", 1, ""))
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/state").json()
        assert body["update"]["current"] and body["update"]["available"] is False
        r = c.post("/api/update/check", headers={"origin": "http://127.0.0.1"})
        assert r.status_code == 200 and r.json()["available"] is True and r.json()["latest"] == "v9.9.9"
        assert c.get("/api/state").json()["update"]["available"] is True
        r = c.get("/api/update/last-log")
        assert r.status_code == 200 and "text" in r.json()


def test_startup_check_logs_server_update(tmp_path, monkeypatch, caplog):
    import logging
    from Core.manager import startup_checks
    from Core.manager.update import feed
    from Core.manager.update.service import UpdateService
    svc = UpdateService(bus=type("B", (), {"publish": lambda self, t, p: None})(), root=str(tmp_path),
                        downloads=type("D", (), {"jobs": {}})(), current_version="1.0.0", env={})
    monkeypatch.setattr(feed, "fetch_latest", lambda url, timeout=5.0: feed.ReleaseInfo("v1.1.0", "https://e/s.zip", "s.zip", 1, ""))
    with caplog.at_level(logging.INFO, logger="system.manager.startup"):
        startup_checks.log_server_update_check(svc)
    assert any("새 버전 v1.1.0" in r.message and r.levelno == logging.WARNING for r in caplog.records)
```
(테스트 make_client는 `run_startup_checks=False` — 라우트만 검사. POST는 `guard_origin` 때문에 루프백 origin 헤더 필요: 기존 테스트가 POST를 어떻게 보내는지 `test_manager_app.py`에서 확인해 동일하게(헤더가 필요 없으면 빼도 된다).)

- [ ] **Step 2: 실패 확인** → `ModuleNotFoundError`.
- [ ] **Step 3: 구현**

`SRV/Core/manager/update/service.py`:
```python
"""서버 자체 업데이트 오케스트레이션(스펙 §2·§3).

check(): latest 조회 → SemVer 비교 → status 갱신·update_status 발행.
start_apply(): 다운로드 잡(ArchiveJob, key=ServerUpdate — 기존 진행률/취소 UI 그대로) 준비; 잡 완료 훅에서
  sha256 사이드카 검증 → stage 해제(경로 탈출 거부) → 매니페스트 검증 → on_staged() 콜백(app.py가 Supervisor.stop →
  적용기 기동 → shutdown). 적용기 기동 자체도 여기(launch_applier)에 둔다.
cleanup_leftovers(): 정상 부팅 시 _update/ 정리(apply.log → update-last.log)."""
import logging
import os
import shutil
import subprocess
import sys
import threading
import time
import urllib.request
import zipfile

from Core.manager.download_jobs import ArchiveJob
from Core.manager.update import feed, manifest as mf
from Core.manager.update.semver import SemVer, display

logger = logging.getLogger("system.manager.update")
KEY = "ServerUpdate"
UPDATE_DIR, STAGE_DIR, ZIP_NAME, APPLY_LOG, LAST_LOG, LOCK_NAME = "_update", "stage", "server.zip", "apply.log", "update-last.log", "apply.lock"


class UpdateService:
    def __init__(self, bus, root: str, downloads, current_version: str, env=None, on_staged=None):
        self.bus, self.root, self.downloads = bus, root, downloads
        self.current = current_version
        self.env = os.environ if env is None else env
        self.on_staged = on_staged                    # 호출: stage 준비 완료(잡 스레드에서)
        self._info = None
        self._lock = threading.Lock()
        self.status = {"current": current_version, "latest": None, "available": False, "checked_at": None,
                       "error": None, "phase": "idle", "last_result": self._last_summary()}
        self.job = ArchiveJob(bus, KEY, self.update_dir, url="", url_provider=self._provider,
                              on_complete=self._on_downloaded)
        downloads.jobs[KEY] = self.job                # /api/state.downloads·download_progress·cancel 경로 공유

    # ── 경로 ────────────────────────────────────────────────────────────────
    @property
    def update_dir(self): return os.path.join(self.root, UPDATE_DIR)
    @property
    def stage_dir(self): return os.path.join(self.update_dir, STAGE_DIR)

    # ── 확인 ────────────────────────────────────────────────────────────────
    def check(self) -> dict:
        url, override = feed.feed_url(self.env)
        try:
            if not feed.url_allowed(url, override):
                raise RuntimeError("허용되지 않는 피드 URL 스킴")
            info = feed.fetch_latest(url)
            latest, cur = SemVer.parse(info.tag), SemVer.parse(self.current)
            available = bool(latest and cur and latest > cur)
            self._info = info if available else None
            self._set(latest=info.tag, available=available, error=None, checked_at=time.time())
        except Exception as e:
            self._info = None
            self._set(available=False, error=f"{type(e).__name__}: {e}", checked_at=time.time())
        return self.snapshot()

    # ── 적용 ────────────────────────────────────────────────────────────────
    def start_apply(self) -> tuple[bool, str]:
        with self._lock:
            if self.status["phase"] in ("downloading", "staged", "applying") or self.job.running:
                return False, "이미 진행 중"
            if self._info is None:
                self.check()
            if self._info is None:
                return False, self.status["error"] or "최신 버전입니다 — 적용할 업데이트가 없습니다"
            url, override = feed.feed_url(self.env)
            for u in (self._info.zip_url, self._info.sha_url):
                if u and not feed.url_allowed(u, override):
                    return False, "허용되지 않는 자산 URL 스킴: " + u
            shutil.rmtree(self.update_dir, ignore_errors=True)
            os.makedirs(self.update_dir, exist_ok=True)
            self._set(phase="downloading", error=None)
            return True, ""

    def _provider(self):
        if self._info is None:
            raise RuntimeError("적용할 업데이트 정보가 없습니다")
        self.job.filename = ZIP_NAME                     # 저장 이름 고정(_update/server.zip)
        self.job.archive_path = os.path.join(self.update_dir, ZIP_NAME)
        return self._info.zip_url

    def _on_downloaded(self, archive_path):
        """잡 스레드 — sha256 → 해제 → 매니페스트 검증 → on_staged."""
        job = self.job
        try:
            if self._info and self._info.sha_url:
                job.report(status_text="상태: 검증 중(sha256)...")
                expected = self._first_token(self._fetch_text(self._info.sha_url))
                if not expected or len(expected) != 64:
                    raise RuntimeError("sha256 사이드카 형식 오류")
                if mf.sha256_file(archive_path) != expected:
                    raise RuntimeError("sha256 불일치")
            job.report(status_text="상태: 압축 해제 중...")
            self._extract(archive_path, self.stage_dir)
            m = mf.load(os.path.join(self.stage_dir, mf.MANIFEST_NAME))
            if not m:
                raise RuntimeError("release-manifest.json 없음")
            errs = mf.verify_stage(self.stage_dir, m)
            if errs:
                raise RuntimeError("매니페스트 검증 실패: " + "; ".join(errs[:3]))
            if not os.path.isfile(os.path.join(self.stage_dir, "openmascotai.py")):
                raise RuntimeError("zip 루트에 openmascotai.py 없음")
            try:
                os.remove(archive_path)
            except OSError:
                pass
            self._set(phase="staged")
            job.report(status_text="상태: 준비 완료 — 서버를 멈추고 적용합니다")
            if self.on_staged:
                self.on_staged()
        except Exception as e:
            logger.exception("[업데이트] 스테이징 실패")
            try:
                if os.path.exists(archive_path): os.remove(archive_path)
            except OSError:
                pass
            shutil.rmtree(self.stage_dir, ignore_errors=True)
            self._set(phase="failed", error=f"{type(e).__name__}: {e}")
            job.report(status_text=f"상태: 실패 — {e}")

    def launch_applier(self) -> bool:
        """Supervisor.stop 뒤 호출(app.py). 적용기를 분리 프로세스로 띄운다. True면 호출부가 shutdown을 진행한다."""
        py = sys.executable
        script = os.path.join(self.stage_dir, "scripts", "apply_update.py")
        cmd = [py, script, "--root", self.root, "--stage", self.stage_dir, "--pid", str(os.getpid()), "--python", py]
        try:
            if os.name == "nt":
                subprocess.Popen(cmd, cwd=self.stage_dir, close_fds=True,
                                 creationflags=subprocess.CREATE_NEW_CONSOLE | subprocess.CREATE_NEW_PROCESS_GROUP)
            else:
                out = open(os.path.join(self.update_dir, "applier-console.log"), "ab")
                subprocess.Popen(cmd, cwd=self.stage_dir, close_fds=True, start_new_session=True,
                                 stdin=subprocess.DEVNULL, stdout=out, stderr=subprocess.STDOUT)
            self._set(phase="applying")
            logger.warning("[업데이트] 적용기를 띄웠습니다 — 관리 패널을 종료하고 새 버전으로 다시 시작합니다")
            return True
        except Exception as e:
            logger.exception("[업데이트] 적용기 기동 실패")
            self._set(phase="failed", error=f"적용기 기동 실패: {e}")
            return False

    # ── 잔재 정리 / 로그 ────────────────────────────────────────────────────
    def cleanup_leftovers(self):
        if not os.path.isdir(self.update_dir):
            return
        try:
            log = os.path.join(self.update_dir, APPLY_LOG)
            if os.path.isfile(log):
                shutil.copyfile(log, os.path.join(self.root, LAST_LOG))
            shutil.rmtree(self.update_dir)
            self.status["last_result"] = self._last_summary()
        except Exception as e:
            logger.info(f"[업데이트] 잔재 정리 보류(다음 부팅에 재시도): {e}")

    def read_last_log(self) -> str:
        p = os.path.join(self.root, LAST_LOG)
        try:
            with open(p, encoding="utf-8") as f:
                return f.read()[-20000:]
        except OSError:
            return ""

    def _last_summary(self):
        text = self.read_last_log()
        if not text:
            return None
        ok = "apply ok" in text
        return {"ok": ok, "line": (text.strip().splitlines() or [""])[-1]}

    # ── 유틸 ────────────────────────────────────────────────────────────────
    def snapshot(self) -> dict:
        return dict(self.status)

    def _set(self, **fields):
        self.status.update(fields)
        self.bus.publish("update_status", dict(self.status))

    @staticmethod
    def _first_token(text: str):
        t = (text or "").lstrip("\ufeff").split()
        return t[0].lower() if t else None

    @staticmethod
    def _fetch_text(url: str, timeout: float = 15.0) -> str:
        req = urllib.request.Request(url, headers={"User-Agent": "OpenMascotAI"})
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return resp.read().decode("utf-8", errors="replace")

    @staticmethod
    def _extract(zip_path: str, stage_dir: str):
        shutil.rmtree(stage_dir, ignore_errors=True)
        os.makedirs(stage_dir, exist_ok=True)
        root = os.path.abspath(stage_dir) + os.sep
        with zipfile.ZipFile(zip_path) as zf:
            for member in zf.infolist():
                name = member.filename.replace("\\", "/")
                if not mf.is_safe_rel(name):
                    raise RuntimeError("안전하지 않은 zip 경로: " + name)
                dst = os.path.abspath(os.path.join(stage_dir, *name.split("/")))
                if not dst.startswith(root):
                    raise RuntimeError("zip 경로 탈출: " + name)
                if name.endswith("/"):
                    os.makedirs(dst, exist_ok=True); continue
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                with zf.open(member) as src, open(dst, "wb") as out:
                    shutil.copyfileobj(src, out)
```
(`downloads`는 `DownloadManager` 또는 `.jobs` dict를 가진 객체면 된다. `self._fetch_text`는 인스턴스 속성으로 monkeypatch 가능해야 하므로 staticmethod라도 `monkeypatch.setattr(svc, "_fetch_text", ...)`는 인스턴스 속성 설정으로 동작한다.)

`SRV/Core/manager/startup_checks.py`에 추가:
```python
from Core.manager.update.semver import display as _ver


def log_server_update_check(service) -> None:
    """(워커 스레드) 서버 자체 새 버전 확인 — llama.cpp 확인과 같은 자리·같은 문구 톤. 실패는 INFO."""
    try:
        st = service.check()
    except Exception:
        logger.exception("[업데이트] 서버 업데이트 확인 중 오류")
        return
    if st.get("error"):
        logger.info(f"[업데이트] 서버 업데이트 확인 실패 — 오프라인이면 무시하세요 ({st['error']})")
    elif st.get("available"):
        logger.warning(f"[업데이트] OpenMascotAI 서버 새 버전 {_ver(st['latest'])} 출시 "
                       f"(현재 {_ver(st['current'])}) — 업데이트 탭에서 적용하세요")
    else:
        logger.log(SUCCESS_LEVEL, f"[업데이트] OpenMascotAI 서버 최신 버전입니다 ({_ver(st['current'])})")
```
`SRV/Core/manager/app.py`:
- import: `from Core.manager.update.service import UpdateService`
- `downloads = DownloadManager(...)` 다음, `_fire` 정의 **뒤**에:
```python
    update_service = UpdateService(bus, PROJECT_ROOT, downloads, current_version=__version__)
    update_service.cleanup_leftovers()     # 직전 업데이트의 _update/ → update-last.log

    async def _finish_update_apply():
        try:
            await supervisor.stop()
            if not update_service.launch_applier():
                return
        except Exception:
            logger.exception("[업데이트] 적용 준비 중 오류")
            return
        shutdown_event.set()
    update_service.on_staged = lambda: _fire(_finish_update_apply(), "서버 업데이트 적용")
```
- `_startup_checks`에 `startup_checks.log_server_update_check(update_service)` 추가.
- `/api/state` dict에 `"update": update_service.snapshot(),`.
- 라우트(다운로드 라우트 근처, StaticFiles mount 앞):
```python
    # ── 서버 자체 업데이트 ───────────────────────────────────────
    @app.post("/api/update/check")
    async def update_check():
        return await asyncio.to_thread(update_service.check)

    @app.post("/api/update/apply")
    async def update_apply():
        ok, reason = await asyncio.to_thread(update_service.start_apply)
        if not ok:
            raise HTTPException(409, reason)
        _fire(asyncio.to_thread(update_service.job.run), "서버 업데이트 다운로드")
        return {"ok": True}

    @app.get("/api/update/last-log")
    async def update_last_log():
        return {"text": update_service.read_last_log()}
```
- `app.state.update_service = update_service`.

- [ ] **Step 4: 통과** — `venv\Scripts\python -m pytest -q tests/manager/test_update_service.py tests/manager/test_manager_app.py` → passed. `test_state_endpoint`의 `"update"`·`"version"` 포함.
- [ ] **Step 5: 커밋** — `feat(server): UpdateService·/api/update/*·/api/state.update·기동 시 서버 업데이트 확인 (서버 업데이트 6/10)`

---

### Task 7: 웹 UI — '업데이트' 탭 + 배너

**Files:** Create `SRV/Ui/web/js/tabs/update.js`; Modify `SRV/Ui/web/index.html`, `SRV/Ui/web/js/main.js`, `SRV/Ui/web/css/style.css`; Test `SRV/tests/test_web_ui_static.py`

- [ ] **Step 1: 정적 테스트 추가**
```python
def test_update_tab_contract():
    src = _read("tabs/update.js")
    for needle in ("/api/update/check", "/api/update/apply", "/api/update/last-log", 'on("update_status"',
                   'on("download_progress"', "ServerUpdate", "update-banner", "export function init"):
        assert needle in src, f"{needle} 누락"
    main = _read("main.js")
    assert "tabs/update.js" in main and "update" in main
    html = open(os.path.join(WEB, "..", "index.html"), encoding="utf-8").read()
    for needle in ('data-tab="update"', 'id="tab-update"', 'id="update-banner"'):
        assert needle in html, f"{needle} 누락"
```
그리고 `test_js_modules_have_balanced_brackets`의 파일 목록에 `"tabs/update.js"` 추가.

- [ ] **Step 2: 실패 확인** → FileNotFoundError.
- [ ] **Step 3: 구현**

`index.html` — 사이드바 `<button class="nav-btn" data-tab="sql">DB</button>` 다음 줄에 `<button class="nav-btn" data-tab="update">업데이트</button>`; `<img id="logo" …>` 바로 다음에 배너:
```html
    <div id="update-banner" class="hidden">
      <span>새 버전 <b id="update-banner-ver"></b></span>
      <button id="update-banner-go" class="accent">업데이트 탭</button>
      <button id="update-banner-close" title="이번 세션 동안 숨김">✕</button>
    </div>
```
`<main>`에 `<section id="tab-sql" class="tab"></section>` 다음 `<section id="tab-update" class="tab"></section>`.

`css/style.css` 끝에:
```css
/* 업데이트 배너(사이드바) */
.hidden { display: none !important; }
#update-banner { margin: 6px 0 10px; padding: 8px; border: 1px solid var(--accent); border-radius: 6px;
  font-size: 12px; display: flex; flex-direction: column; gap: 6px; }
#update-banner > div, #update-banner > span { display: block; }
#update-banner #update-banner-close { align-self: flex-end; padding: 0 6px; }
```
`js/main.js` — `import * as sql from "./tabs/sql.js";` 다음 `import * as update from "./tabs/update.js";`, `const tabs = { monitoring, llm, ttsfilter, asr, library, character, sql, update };`.

`js/tabs/update.js`:
```javascript
// 업데이트 탭 — 현재/최신 버전, [최신 버전 확인], [지금 업데이트](다운로드→검증→적용기 기동→재시작), 마지막 적용 결과.
// 상태는 /api/state.update + ws update_status, 진행률은 download_progress(key=ServerUpdate)(라이브러리 탭과 같은 계약).
import { api } from "../api.js";
import { on } from "../ws.js";
import { appendLog } from "./monitoring.js";

const KEY = "ServerUpdate";
let bannerDismissed = false;
let lastStatus = null;

function log(message, css = "log-info") { appendLog({ channel: "system", css, message }); }
function disp(v) { if (!v) return "—"; return /^v/i.test(v) ? v : `v${v}`; }
function humanBytes(n) {
  if (n === null || n === undefined) return "-";
  const u = ["B", "KB", "MB", "GB"]; let i = 0; let x = Number(n);
  while (x >= 1024 && i < u.length - 1) { x /= 1024; i++; }
  return `${x.toFixed(i ? 1 : 0)} ${u[i]}`;
}

export function init(state) {
  document.getElementById("tab-update").innerHTML = `
    <div class="card">
      <div class="row card-head"><h3>서버 업데이트</h3></div>
      <div class="row"><span>현재 버전</span><span class="spacer"></span><b id="upd-current">—</b></div>
      <div class="row"><span>최신 버전</span><span class="spacer"></span><span id="upd-latest">—</span>
        <button id="upd-check">최신 버전 확인</button></div>
      <div class="row"><span class="muted" id="upd-hint">GitHub Release에서 서버 zip을 내려받아 적용하고 관리 패널을 다시 시작합니다. 적용 중에는 서버가 잠시 멈춥니다.</span></div>
      <div class="row"><span class="spacer"></span><button id="upd-apply" class="accent" disabled>지금 업데이트</button></div>
    </div>
    <div class="card" id="upd-progress-card">
      <div class="row"><progress id="upd-bar" max="100" value="0" class="grow"></progress></div>
      <div class="row"><span id="upd-pct" class="muted">진행률: 0%</span><span id="upd-speed" class="muted">속도: -</span></div>
      <div class="row"><span id="upd-status">상태: 대기</span><span class="spacer"></span><button id="upd-cancel" disabled>취소</button></div>
    </div>
    <div class="card">
      <div class="row card-head"><h3>마지막 적용</h3><button id="upd-log-btn">로그 보기</button></div>
      <div class="row"><span id="upd-last" class="muted">기록 없음</span></div>
      <pre id="upd-log" class="log-pane hidden" style="max-height:240px;overflow:auto"></pre>
    </div>`;
  document.getElementById("upd-check").addEventListener("click", onCheck);
  document.getElementById("upd-apply").addEventListener("click", onApply);
  document.getElementById("upd-cancel").addEventListener("click", () => api.post(`/api/downloads/${KEY}/cancel`).catch((e) => log(`[업데이트] 취소 실패: ${e.message}`, "log-error")));
  document.getElementById("upd-log-btn").addEventListener("click", toggleLog);
  document.getElementById("update-banner-go").addEventListener("click", () => document.querySelector('.nav-btn[data-tab="update"]').click());
  document.getElementById("update-banner-close").addEventListener("click", () => { bannerDismissed = true; renderBanner(); });

  applyStatus((state && state.update) || { current: state && state.version });
  applyProgress(((state && state.downloads) || {})[KEY]);
  on("update_status", applyStatus);
  on("download_progress", (p) => { if (p && p.key === KEY) applyProgress(p); });
}

function applyStatus(st) {
  lastStatus = st || {};
  document.getElementById("upd-current").textContent = disp(lastStatus.current);
  const latestEl = document.getElementById("upd-latest");
  if (lastStatus.error) latestEl.textContent = `확인 실패 — ${String(lastStatus.error).slice(0, 60)}`;
  else if (!lastStatus.latest) latestEl.textContent = "—";
  else latestEl.textContent = lastStatus.available ? `${disp(lastStatus.latest)} 사용 가능` : `최신 버전입니다 (${disp(lastStatus.latest)})`;
  const busy = ["downloading", "staged", "applying"].includes(lastStatus.phase);
  document.getElementById("upd-apply").disabled = !lastStatus.available || busy;
  document.getElementById("upd-check").disabled = busy;
  const last = lastStatus.last_result;
  document.getElementById("upd-last").textContent = last ? `${last.ok ? "성공" : "실패"} — ${last.line}` : "기록 없음";
  renderBanner();
}

function renderBanner() {
  const b = document.getElementById("update-banner");
  const show = Boolean(lastStatus && lastStatus.available) && !bannerDismissed && lastStatus.phase !== "applying";
  b.classList.toggle("hidden", !show);
  if (show) document.getElementById("update-banner-ver").textContent = disp(lastStatus.latest);
}

function applyProgress(p) {
  const payload = p || {};
  document.getElementById("upd-bar").value = payload.pct || 0;
  document.getElementById("upd-pct").textContent = `진행률: ${payload.pct || 0}% (${humanBytes(payload.received)} / ${humanBytes(payload.total)})`;
  document.getElementById("upd-speed").textContent = payload.speed_bps ? `속도: ${humanBytes(payload.speed_bps)}/s` : "속도: -";
  document.getElementById("upd-status").textContent = payload.status_text || "상태: 대기";
  document.getElementById("upd-cancel").disabled = !payload.running;
}

async function onCheck() {
  const btn = document.getElementById("upd-check"); btn.disabled = true;
  document.getElementById("upd-latest").textContent = "확인 중…";
  try { applyStatus(await api.post("/api/update/check")); }
  catch (e) { log(`[업데이트] 확인 실패: ${e.message}`, "log-error"); btn.disabled = false; }
}

async function onApply() {
  const btn = document.getElementById("upd-apply"); btn.disabled = true;
  try { await api.post("/api/update/apply"); log("[업데이트] 다운로드를 시작합니다 — 완료되면 서버를 멈추고 적용 후 관리 패널이 다시 시작됩니다", "log-warning"); }
  catch (e) { log(`[업데이트] 시작 실패: ${e.message}`, "log-error"); btn.disabled = false; }
}

async function toggleLog() {
  const pre = document.getElementById("upd-log");
  if (!pre.classList.contains("hidden")) { pre.classList.add("hidden"); return; }
  try { pre.textContent = (await api.get("/api/update/last-log")).text || "(기록 없음)"; pre.classList.remove("hidden"); }
  catch (e) { log(`[업데이트] 로그 조회 실패: ${e.message}`, "log-error"); }
}
```
- [ ] **Step 4: 통과** — `venv\Scripts\python -m pytest -q tests/test_web_ui_static.py`.
- [ ] **Step 5: 커밋** — `feat(server): 관리 패널 '업데이트' 탭·배너 (서버 업데이트 7/10)`

---

### Task 8: 패키징 — 서버 zip + 매니페스트 + sha256, 버전 일치 검사

**Files:** Modify `scripts/package-release.ps1`

- [ ] **Step 1: 구현** — 기존 클라 zip 블록 뒤(`$size = …` 앞)에 서버 블록을 추가하고, 맨 앞 버전 결정 직후에 일치 검사를 넣는다.

버전 일치 검사(`$Version = $Version.TrimStart('v','V')` 다음):
```powershell
# 서버 버전 원천(Core/__version__.py)과 일치해야 한다 — 릴리스 태그 하나로 클라·서버 zip을 묶는다(스펙 §1).
$verPy = Join-Path $PSScriptRoot "..\OpenMascotAI_Server\Core\__version__.py"
$mv = Select-String -Path $verPy -Pattern '__version__\s*=\s*"([^"]+)"' | Select-Object -First 1
if (-not $mv) { throw "서버 __version__ 을 찾지 못함: $verPy" }
$serverVersion = $mv.Matches[0].Groups[1].Value
if ($serverVersion -ne $Version) { throw "버전 불일치: 클라 bundleVersion=$Version, 서버 __version__=$serverVersion — 둘을 같게 맞추고 다시 실행" }
```
서버 블록(클라 zip의 `finally { Remove-Item $staging … }` 뒤):
```powershell
# ── 서버 zip: git이 추적하는 서버 파일 + release-manifest.json (스펙 §1) ─────────────────
$serverRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\OpenMascotAI_Server")).Path
$serverZipName = "OpenMascotAI-server-v$Version.zip"
$serverZipPath = Join-Path $OutDir $serverZipName
$files = & git -C $serverRoot ls-files
if ($LASTEXITCODE -ne 0 -or -not $files) { throw "git ls-files 실패 — 서버 파일 목록을 얻지 못함" }
$entries = @()
if (Test-Path $serverZipPath) { Remove-Item $serverZipPath -Force }
$szip = [System.IO.Compression.ZipFile]::Open($serverZipPath, [System.IO.Compression.ZipArchiveMode]::Create, [System.Text.Encoding]::UTF8)
try {
  foreach ($rel in ($files | Sort-Object)) {
    $full = Join-Path $serverRoot $rel
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }   # 추적되지만 작업 트리에 없는 파일은 건너뜀
    $h = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
    $entries += [ordered]@{ path = $rel; sha256 = $h; size = (Get-Item -LiteralPath $full).Length }
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($szip, $full, $rel, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
  }
  $manifest = [ordered]@{ version = $Version; files = $entries } | ConvertTo-Json -Depth 4 -Compress
  $entry = $szip.CreateEntry("release-manifest.json")
  $w = New-Object System.IO.StreamWriter($entry.Open(), (New-Object System.Text.UTF8Encoding($false)))
  try { $w.Write($manifest) } finally { $w.Dispose() }
}
finally { $szip.Dispose() }
$shash = (Get-FileHash $serverZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText("$serverZipPath.sha256", "$shash  $serverZipName`n", (New-Object System.Text.UTF8Encoding($false)))
Write-Host "OK  $serverZipPath  ($([math]::Round((Get-Item $serverZipPath).Length / 1MB, 1))MB, $($entries.Count) files)"
Write-Host "    $serverZipPath.sha256  $shash"
```
(`ConvertTo-Json`의 `path` 값은 `git ls-files` 출력 그대로 `/` 구분자. `Sort-Object`는 문자열 정렬 — 매니페스트 순서는 검증에 영향 없음.) 마지막 안내 문구를 "두 파일" → "네 파일(클라 zip/sha256 + 서버 zip/sha256)"로.

- [ ] **Step 2: 실행 검증** — `.\scripts\package-release.ps1 -Version 1.2.5`(현재 둘 다 1.2.5) → `dist\OpenMascotAI-server-v1.2.5.zip` 생성. 검증:
```powershell
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [System.IO.Compression.ZipFile]::OpenRead("dist\OpenMascotAI-server-v1.2.5.zip"); $names = $z.Entries | % FullName
$mf = (New-Object System.IO.StreamReader(($z.Entries | ? FullName -eq "release-manifest.json").Open())).ReadToEnd() | ConvertFrom-Json; $z.Dispose()
$names -contains "openmascotai.py"; $names -contains "Core/manager/update/applier.py"; $names -contains "scripts/apply_update.py"
($names | ? { $_ -like "Lib/*" -or $_ -like "Models/*" -or $_ -like "data/*" -or $_ -like "venv/*" }).Count   # 0
$mf.version; $mf.files.Count -eq ($names.Count - 1)
```
그리고 파이썬으로 매니페스트 검증: `venv\Scripts\python -c "import zipfile,json,tempfile,os; from Core.manager.update import manifest as mf; z=zipfile.ZipFile('../dist/OpenMascotAI-server-v1.2.5.zip'); d=tempfile.mkdtemp(); z.extractall(d); m=mf.load(os.path.join(d,'release-manifest.json')); print(mf.verify_stage(d,m))"` → `[]`. 끝나면 `dist/` 삭제.
- [ ] **Step 3: 커밋** — `chore: package-release.ps1 — 서버 zip(git 추적 파일 + release-manifest.json) + sha256, 클라·서버 버전 일치 검사 (서버 업데이트 8/10)`

---

### Task 9: 클라이언트 호환성 안내

**Files:** Create `CLI/Assets/Scripts/OpenMascotAI/Intro/Model/VersionCompat.cs`; Modify `CLI/.../Status/ServerStatus.cs`(`HealthResponse`), `CLI/.../Settings/RuntimeState.cs`, `CLI/.../Server/ServerClient.cs`; Test `CLI/Assets/Tests/EditMode/Intro/VersionCompatTests.cs`

- [ ] **Step 1: 테스트**
```csharp
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class VersionCompatTests
    {
        [Test] public void Judge_Match() => Assert.AreEqual(VersionCompatLevel.Match, VersionCompat.Judge("1.2.5", "1.2.5"));
        [Test] public void Judge_PatchDiff_IsCompatible() => Assert.AreEqual(VersionCompatLevel.PatchDiff, VersionCompat.Judge("1.2.6", "1.2.5"));
        [Test] public void Judge_MinorOrMajorDiff_IsMismatch()
        {
            Assert.AreEqual(VersionCompatLevel.Mismatch, VersionCompat.Judge("1.3.0", "1.2.9"));
            Assert.AreEqual(VersionCompatLevel.Mismatch, VersionCompat.Judge("2.0.0", "1.9.9"));
        }
        [Test] public void Judge_Unknown_WhenServerVersionMissing()
        {
            Assert.AreEqual(VersionCompatLevel.Unknown, VersionCompat.Judge("1.2.5", null));
            Assert.AreEqual(VersionCompatLevel.Unknown, VersionCompat.Judge("1.2.5", "dev"));
        }
        [Test] public void StatusSuffix_Texts()
        {
            Assert.AreEqual("", VersionCompat.StatusSuffix(VersionCompatLevel.Match, "1.2.5", "1.2.5"));
            Assert.AreEqual("", VersionCompat.StatusSuffix(VersionCompatLevel.PatchDiff, "1.2.6", "1.2.5"));
            Assert.AreEqual(" · 서버 v1.2.5 ≠ 클라 v1.3.0 — 서버 PC에서 업데이트하세요", VersionCompat.StatusSuffix(VersionCompatLevel.Mismatch, "1.3.0", "1.2.5"));
            Assert.AreEqual(" · 서버 버전 확인 불가(구버전 서버)", VersionCompat.StatusSuffix(VersionCompatLevel.Unknown, "1.3.0", ""));
        }
    }
}
```
- [ ] **Step 2: 실패 확인** — Unity 배치 `-testFilter "OpenMascotAI.Intro.Tests.VersionCompatTests"` → `error CS0246`.
- [ ] **Step 3: 구현**

`Intro/Model/VersionCompat.cs`(엔진 비의존 asmdef — `using UnityEngine` 금지):
```csharp
namespace OpenMascotAI.Intro
{
    public enum VersionCompatLevel { Unknown, Match, PatchDiff, Mismatch }

    /// <summary>클라이언트↔서버 버전 호환 판정(스펙 서버 업데이트 §4) — major.minor 불일치만 경고, patch 차이는 호환.</summary>
    public static class VersionCompat
    {
        public static VersionCompatLevel Judge(string clientVersion, string serverVersion)
        {
            if (!SemVer.TryParse(serverVersion, out var s) || !SemVer.TryParse(clientVersion, out var c)) return VersionCompatLevel.Unknown;
            if (s.Major != c.Major || s.Minor != c.Minor) return VersionCompatLevel.Mismatch;
            return s.Patch == c.Patch ? VersionCompatLevel.Match : VersionCompatLevel.PatchDiff;
        }

        /// <summary>설정창 서버 상태 줄("정상")에 덧붙일 꼬리 — 경고가 필요할 때만 비어 있지 않다.</summary>
        public static string StatusSuffix(VersionCompatLevel level, string clientVersion, string serverVersion) => level switch
        {
            VersionCompatLevel.Mismatch => $" · 서버 {UpdateFlowModel.Display(serverVersion)} ≠ 클라 {UpdateFlowModel.Display(clientVersion)} — 서버 PC에서 업데이트하세요",
            VersionCompatLevel.Unknown  => " · 서버 버전 확인 불가(구버전 서버)",
            _ => "",
        };
    }
}
```
`Status/ServerStatus.cs` `HealthResponse`에 `public string version;` 추가(JsonUtility — 없으면 null).
`Settings/RuntimeState.cs`에 `public static string ServerVersion = "";   // /health.version (없으면 "")` 추가.
`Server/ServerClient.cs`:
- `CheckHealthAndLog` try 블록, `_panelManager.SetTalkCharacterName();` 뒤에:
```csharp
                        // 서버 버전 호환 안내(스펙 서버 업데이트 §4) — 부팅을 막지 않고 상태 줄·로그로만
                        RuntimeState.ServerVersion = healthData.version ?? "";
                        var compat = OpenMascotAI.Intro.VersionCompat.Judge(Application.version, RuntimeState.ServerVersion);
                        if (compat == OpenMascotAI.Intro.VersionCompat.Level.Mismatch) { }   // (아래 SetConnectedStatus가 문구를 붙인다)
```
  위 한 줄 `if (...) {}`는 넣지 말고 대신: `_serverCompat = compat; if (compat == OpenMascotAI.Intro.VersionCompatLevel.Mismatch) Debug.LogWarning($"[Version] 서버 {RuntimeState.ServerVersion} ≠ 클라 {Application.version} — 서버 업데이트 권장");` 필드 `private OpenMascotAI.Intro.VersionCompatLevel _serverCompat = OpenMascotAI.Intro.VersionCompatLevel.Unknown;` 추가.
- 헬퍼 추가(`SetServerStatusText` 옆):
```csharp
        /// <summary>"정상" 상태 줄 — 서버 버전 불일치면 꼬리를 붙이고 노란색.</summary>
        private void SetConnectedStatus()
        {
            string suffix = OpenMascotAI.Intro.VersionCompat.StatusSuffix(_serverCompat, Application.version, RuntimeState.ServerVersion);
            bool warn = _serverCompat == OpenMascotAI.Intro.VersionCompatLevel.Mismatch;
            SetServerStatusText("정상" + suffix, warn ? Color.yellow : new Color32(50, 205, 50, 255));
        }
```
- 기존 `SetServerStatusText("정상", new Color32(50, 205, 50, 255));` 두 곳(ConnectOnce 성공 직후, `OnMonitoring`)을 `SetConnectedStatus();`로 교체. (헬스체크가 아직 안 끝난 직후 연결 시점엔 `_serverCompat`가 Unknown이라 "서버 버전 확인 불가" 꼬리가 잠깐 붙을 수 있다 — 방지: 연결 직후는 `Unknown`이면 꼬리 없이 "정상"만: `StatusSuffix`를 호출하기 전 `if (_serverCompat == Unknown && string.IsNullOrEmpty(RuntimeState.ServerVersion) && !_healthChecked) suffix = ""` — 간단히, `_healthChecked` bool을 `CheckHealthAndLog` 성공 시 true로 두고, false면 꼬리를 붙이지 않는다.)
- [ ] **Step 4: 통과** — `-testFilter "OpenMascotAI.Intro.Tests"` → failed=0, 0 `error CS`. (`Application.version`은 `UnityEngine` — ServerClient는 Assembly-CSharp이라 OK.)
- [ ] **Step 5: 커밋** — `feat(client): 서버 버전 호환 안내 — /health.version 파싱·VersionCompat·서버 상태 줄 꼬리 (서버 업데이트 9/10)`

---

### Task 10: 전체 테스트 + 문서 + 수동 E2E

- [ ] **Step 1** — 서버 `venv\Scripts\python -m pytest -q` 전체 통과; 클라 EditMode 전체(기존 실패 1건 OnnxRuntime만).
- [ ] **Step 2** — 스펙 `2026-08-21-server-self-update-design.md` 끝에 `## 구현 결과` 절(커밋·테스트 수·남은 수동 확인) 추가, 커밋 `docs(server): 서버 자체 업데이트 구현 결과 (서버 업데이트 10/10)`.
- [ ] **Step 3 (수동 E2E, Windows)** — 서버 폴더 복사본 2개:
  1. `C:\om-srv-e2e\old\` ← 현재 서버 폴더(venv 포함, `Lib/Models/data` 있어도 무방) — `Core/__version__.py`를 `1.2.5`로.
  2. 리포에서 `Core/__version__.py`를 `1.2.6`으로 잠시 바꾸고(커밋 X) `.\scripts\package-release.ps1 -Version 1.2.6 -SkipClient`(스위치가 없으면 클라 빌드 폴더가 있어야 하므로 기존 `Builds/`를 그대로 쓴다) → `dist\OpenMascotAI-server-v1.2.6.zip(.sha256)` → `C:\om-srv-e2e\dist\`; `__version__`은 되돌린다.
  3. `C:\om-srv-e2e\latest.json`: `{"tag_name":"v1.2.6","assets":[{"name":"OpenMascotAI-server-v1.2.6.zip","size":<bytes>,"browser_download_url":"file:///C:/om-srv-e2e/dist/OpenMascotAI-server-v1.2.6.zip"},{"name":"OpenMascotAI-server-v1.2.6.zip.sha256","size":90,"browser_download_url":"file:///C:/om-srv-e2e/dist/OpenMascotAI-server-v1.2.6.zip.sha256"}]}`
  4. `set OPENMASCOTAI_UPDATE_FEED=file:///C:/om-srv-e2e/latest.json` → `C:\om-srv-e2e\old\venv\Scripts\python openmascotai.py` — 기동 로그에 `[업데이트] OpenMascotAI 서버 새 버전 v1.2.6 출시 (현재 v1.2.5)`, 사이드바 배너.
  5. 업데이트 탭 → [최신 버전 확인] → `v1.2.6 사용 가능` → [지금 업데이트] → 진행률 → "준비 완료" → 서버 정지 → 콘솔 창(적용기) → 관리 패널 종료 → 새 관리 패널 자동 기동 → 업데이트 탭 현재 버전 `v1.2.6`, "마지막 적용: 성공", `C:\om-srv-e2e\old\update-last.log`에 `apply ok`·`relaunch ok`, `_update/` 없음, `data/`·`config*`·`Lib/` 보존.
  6. 롤백: `.sha256` 내용을 바꿔 [지금 업데이트] → 탭 상태 "실패 — sha256 불일치", 서버 그대로. 또는 zip 안 파일 하나를 손상(매니페스트 불일치) → 실패. (pip 롤백은 단위 테스트로 충분.)
  7. 클라이언트(빌드 또는 에디터): 서버 1.2.5 ↔ 클라 1.2.5 → 상태 "정상"; 서버를 1.3.0으로 바꿔 띄우면 "정상 · 서버 v1.3.0 ≠ 클라 v1.2.5 — 서버 PC에서 업데이트하세요"(노란색).

---

## 자체 점검
- 스펙 §1 → Task 1·3·4·8 / §2 → Task 6·7 / §3 → Task 5·6 / §4 → Task 1·9 / §5 → 파일 구조 / §6 → 각 Task 테스트 + Task 10.
- 이름 일관성: `feed.ReleaseInfo(tag, zip_url, zip_name, zip_size, sha_url)`·`feed_url`·`url_allowed`·`fetch_latest(url)`; `manifest.{MANIFEST_NAME,build,save,load,verify_stage,plan,is_safe_rel,is_forbidden,sha256_file,sha256_bytes}`; `Applier(root, stage, log, run=, spawn=, pid_alive=, sleep=, exit_timeout=).run_all(old_pid, python_exe)`; `UpdateService(bus, root, downloads, current_version, env=, on_staged=)`.{check, start_apply, job, launch_applier, cleanup_leftovers, read_last_log, snapshot}; `KEY="ServerUpdate"`; ws `update_status`; `/api/update/{check,apply,last-log}`; `/api/state.{version,update}`; 클라 `VersionCompat.{Judge,StatusSuffix}`, `VersionCompatLevel`.
