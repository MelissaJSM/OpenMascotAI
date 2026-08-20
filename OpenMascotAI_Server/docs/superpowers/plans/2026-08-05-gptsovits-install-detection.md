# GptSoVits 설치 판정 수리 + zip 재패키징 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** GptSoVits "설치됨" 오판(리포 추적 파일에 속음)을 단일 판정 함수로 수리하고, 추적 파일 최신본을 포함한 자기완결 zip을 만들어 검증까지 마친다 (업로드는 사용자 직접).

**Architecture:** 판정의 단일 출처는 `Core/essential_check.py`의 `gptsovits_installed()` — zip에서만 오는 `GPT_SoVITS/text/` 디렉터리까지 요구한다. `downloads.py`는 기존 `already_installed` 훅(llama.cpp 패턴)에 이 판정을 연결하고, 오판의 원인이던 "폴더 비어있지 않음" 일반 판정을 제거한다. 재패키징은 재사용 가능한 스크립트로 만들어 현재 릴리즈와의 파일 목록 비교·해제 검증을 통과해야만 zip을 내놓는다.

**Tech Stack:** Python (zipfile/urllib 표준 라이브러리), pytest

**스펙:** `docs/superpowers/specs/2026-08-05-gptsovits-install-detection-design.md`

---

## 리포 주의사항 (모든 태스크 공통)

- **홈 디렉터리가 git 리포 루트**다. 프로젝트 디렉터리(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `git add ./상대/경로`(선두 `./`)로만 add. 절대 `git add -A`/`git add .` 금지.
- `git commit`이 2~3분 걸릴 수 있다 — Bash timeout 300000. 타임아웃돼도 `git log --oneline -1`로 성사 확인.
- 테스트: 프로젝트 디렉터리에서 `python -m pytest <경로> -v`. 현재 전체 620 passed.

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/essential_check.py` (수정) | `gptsovits_installed()` 공개 함수 + GptSoVits 전용 판정(`_check_gptsovits`) |
| `Core/manager/downloads.py` (수정) | direct_archive 잡에 `already_installed` 훅 연결, 일반 판정(줄 311) 제거 |
| `scripts/repackage_gptsovits.py` (신규) | zip 생성·릴리즈 목록 비교·해제 검증 |
| `tests/test_essential_check.py` (수정) | GptSoVits 판정 테스트 갱신 + `gptsovits_installed` 테스트 |
| `tests/manager/test_downloads.py` (수정) | 훅 연결·일반 판정 제거 반영 |
| `tests/test_setup_env.py` (수정) | 드리프트 가드 1건 추가 |
| `tests/test_repackage_gptsovits.py` (신규) | 재패키징 순수 로직 테스트 |

---

### Task 1: essential_check — gptsovits_installed() + 전용 판정 (TDD)

**Files:**
- Modify: `Core/essential_check.py`
- Test: `tests/test_essential_check.py`

- [ ] **Step 1: 기존 GptSoVits 테스트를 새 계약으로 갱신 + 신규 테스트 추가**

`tests/test_essential_check.py`에서 아래 4개 테스트를 교체/추가한다.

`test_gptsovits_ok_with_key_file`을 다음으로 교체:
```python
def test_gptsovits_ok_with_key_file_and_zip_artifacts(tmp_path):
    extract = tmp_path / "GptSoVits"
    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    (extract / "api_v2.py").write_text("tts")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    assert _one([item]).status == "ok"
```

`test_gptsovits_damaged_when_key_file_absent`를 다음으로 교체 (damaged의 의미가
"text/는 있는데 api_v2.py 없음"으로 좁아짐):
```python
def test_gptsovits_damaged_when_api_v2_absent_despite_zip_artifacts(tmp_path):
    extract = tmp_path / "GptSoVits"
    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "damaged"
    assert "api_v2.py" in result.detail
```

신규 2건 추가 (해제형 섹션에):
```python
def test_gptsovits_missing_when_only_tracked_files(tmp_path):
    """신규 클론 상태: 리포 추적 파일만 있으면 미설치 — 다운로드 안내를 담는다."""
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    (extract / "api_v2.py").write_text("tts")
    (extract / "requirements_onnx.txt").write_text("x")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "missing"
    assert "리포 기본 파일" in result.detail


def test_gptsovits_installed_predicate(tmp_path):
    """downloads.py가 재사용하는 공개 판정 함수의 3케이스."""
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    assert ec.gptsovits_installed(str(extract)) is False       # 빈 폴더

    (extract / "api_v2.py").write_text("tts")
    assert ec.gptsovits_installed(str(extract)) is False       # 추적 파일만

    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
    assert ec.gptsovits_installed(str(extract)) is True        # 완전

    os.remove(extract / "api_v2.py")
    assert ec.gptsovits_installed(str(extract)) is False       # text만
```

`test_residue_reported_in_detail_when_ok`에도 zip 산출물 추가 — `extract.mkdir()` 다음 줄을:
```python
    (extract / "GPT_SoVITS" / "text").mkdir(parents=True)
```
로 바꾸고 기존 `(extract / "api_v2.py").write_text("tts")`는 유지한다 (mkdir()는 parents 생성과 겹치므로 `extract.mkdir()` 줄 자체를 위 줄로 교체).

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_essential_check.py -v`
Expected: 갱신·신규 4건 FAIL (`gptsovits_installed` 없음 AttributeError, ok→missing 판정 불일치 등), 나머지 PASS

- [ ] **Step 3: essential_check.py 구현**

`Core/essential_check.py` 수정:

`_KEY_FILES`를 Ffmpeg 전용으로 축소:
```python
# 해제형 항목의 설치 판정 키 파일 (GptSoVits는 _check_gptsovits 전용 판정)
_KEY_FILES = {
    "Ffmpeg": "ffmpeg.exe",
}
```

공개 함수 추가 (`_KEY_FILES` 아래):
```python
def gptsovits_installed(extract_dir: str) -> bool:
    """GptSoVits 설치 완료 판정 — downloads.py가 재사용한다.

    api_v2.py 등 일부 파일은 리포에 추적되어 신규 클론에도 존재하므로,
    다운로드 zip에서만 오는 산출물(GPT_SoVITS/text/)까지 있어야 설치로 본다.
    """
    return (os.path.isfile(os.path.join(extract_dir, "api_v2.py"))
            and os.path.isdir(os.path.join(extract_dir, "GPT_SoVITS", "text")))
```

`_check_item`의 라우팅에 GptSoVits 분기 추가 (`if item.key == "LlamaCpp":` 다음):
```python
    if item.key == "GptSoVits":
        return _check_gptsovits(item, label)
```

`_check_extracted_dir` 아래에 전용 판정 추가:
```python
def _check_gptsovits(item, label: str) -> CheckResult:
    """GptSoVits: 추적 파일만으로는 설치로 보지 않는다 (gptsovits_installed 참고)."""
    part = os.path.join(item.save_dir, item.source.rsplit("/", 1)[-1] + ".part")
    residue = _residue_note(part_path=part, tmp_dir=item.extract_dir + ".tmp")

    if not os.path.isdir(item.extract_dir) or not os.listdir(item.extract_dir):
        return CheckResult(item.key, label, "missing", residue)
    if not os.path.isdir(os.path.join(item.extract_dir, "GPT_SoVITS", "text")):
        note = "다운로드 산출물 없음 (리포 기본 파일만 있음) — 필수 파일 탭에서 받으세요"
        return CheckResult(item.key, label, "missing",
                           " ".join(x for x in (note, residue) if x))
    if not os.path.isfile(os.path.join(item.extract_dir, "api_v2.py")):
        return CheckResult(item.key, label, "damaged", "api_v2.py 없음")
    return CheckResult(item.key, label, "ok", residue)
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_essential_check.py -v`
Expected: 전체 PASS (기존 건수 + 신규 2건)

- [ ] **Step 5: 커밋** (timeout 300000)

```bash
git add ./Core/essential_check.py ./tests/test_essential_check.py
git commit -m "fix: GptSoVits 설치 판정 강화 — 리포 추적 파일만으로는 미설치 (gptsovits_installed 단일 출처)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: downloads.py — 훅 연결 + 일반 판정 제거 (TDD)

**Files:**
- Modify: `Core/manager/downloads.py`
- Test: `tests/manager/test_downloads.py`
- Test: `tests/test_setup_env.py` (드리프트 가드)

- [ ] **Step 1: 테스트 갱신·추가**

`tests/manager/test_downloads.py`의 `test_archive_job_skips_when_extract_dir_populated`를 아래 3개로 교체:

```python
def test_archive_job_skips_when_already_installed(tmp_path):
    """설치 판정 훅이 True면 다운로드 없이 '이미 설치됨' 처리."""
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"),
                     already_installed=lambda: True)
    job.run()
    assert "이미 설치" in bus.events[-1][1]["status_text"]


def test_archive_job_populated_dir_without_marker_redownloads(tmp_path, monkeypatch):
    """폴더에 파일이 있어도 판정 훅이 False면 다시 받는다 (리포 추적 파일 오판 방지)."""
    import io, zipfile
    (tmp_path / "out").mkdir()
    (tmp_path / "out" / "api_v2.py").write_text("tracked")  # 추적 파일 잔존 시나리오

    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("GPT_SoVITS/text/korean.py", "g2p")
    payload = buf.getvalue()

    class FakeResp:
        headers = {"Content-Length": str(len(payload))}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield payload
        def close(self): pass
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"),
                     already_installed=lambda: False)
    job.run()
    assert (tmp_path / "out" / "GPT_SoVITS" / "text" / "korean.py").exists()
    assert bus.events[-1][1]["done"] is True


def test_archive_installed_check_factory(tmp_path):
    """direct_archive 항목별 설치 판정: GptSoVits/Ffmpeg만 훅이 생기고 판정이 맞다."""
    class _It:
        def __init__(self, key, extract_dir):
            self.key = key
            self.extract_dir = extract_dir

    gpt_dir = tmp_path / "GptSoVits"
    check = dl._archive_installed_check(_It("GptSoVits", str(gpt_dir)))
    assert check is not None and check() is False
    (gpt_dir / "GPT_SoVITS" / "text").mkdir(parents=True)
    (gpt_dir / "api_v2.py").write_text("tts")
    assert check() is True

    ff_dir = tmp_path / "ffmpeg"
    check = dl._archive_installed_check(_It("Ffmpeg", str(ff_dir)))
    assert check is not None and check() is False
    ff_dir.mkdir()
    (ff_dir / "ffmpeg.exe").write_text("exe")
    assert check() is True

    assert dl._archive_installed_check(_It("Unknown", str(tmp_path))) is None
```

`tests/test_setup_env.py` 끝에 드리프트 가드 추가:
```python
def test_tts_marker_matches_essential_check(tmp_path):
    """setup_env의 TTS 판정과 Core/essential_check.gptsovits_installed가 어긋나면 안 된다."""
    from Core.essential_check import gptsovits_installed
    lib = tmp_path / "Lib" / "GptSoVits"

    for build_tree in (
        lambda: None,                                                  # 빈 트리
        lambda: (lib.mkdir(parents=True), (lib / "api_v2.py").write_text("")),  # 추적 파일만
        lambda: (lib / "GPT_SoVITS" / "text").mkdir(parents=True),     # 완전
    ):
        build_tree()
        items = setup_env.check_essentials(str(tmp_path), system="Windows")
        tts = next(it for it in items if "GptSoVits" in it.name)
        assert (tts.status == setup_env.OK) == gptsovits_installed(str(lib))
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/manager/test_downloads.py tests/test_setup_env.py -v`
Expected: 신규 3건 FAIL (`_archive_installed_check` 없음 등), `test_archive_job_populated_dir_without_marker_redownloads`는 현재 일반 판정(줄 311) 때문에 "이미 설치됨"으로 끝나 extraction assert FAIL. 드리프트 가드는 PASS(이미 정합). 나머지 PASS.

- [ ] **Step 3: downloads.py 구현**

`Core/manager/downloads.py` 수정.

임포트 추가 (파일 상단 기존 임포트 블록에):
```python
from Core import essential_check
```

`ArchiveJob._run`에서 일반 판정 제거 — 아래 3줄을 삭제:
```python
        # 해제형은 이 경로에서 on_complete를 부르지 않는다
        # (현재 훅 사용자는 llama.cpp뿐 — extract_dir 없음)
        if self.extract_dir and os.path.isdir(self.extract_dir) and os.listdir(self.extract_dir):
            self.report(done=True, pct=100, status_text="상태: 이미 설치됨")
            return
```
(주석 2줄 포함 — `already_installed` 훅 호출 줄은 유지한다.)

모듈 수준 팩토리 추가 (`DownloadManager` 클래스 정의 위):
```python
def _archive_installed_check(item):
    """해제형(direct_archive) 항목의 설치 완료 판정을 돌려준다 (없으면 None).

    폴더가 비어있지 않다는 것만으로는 설치로 보지 않는다 — GptSoVits는 리포
    추적 파일(api_v2.py 등) 때문에 신규 클론에서도 폴더가 차 있다.
    """
    if item.key == "GptSoVits":
        return lambda: essential_check.gptsovits_installed(item.extract_dir)
    if item.key == "Ffmpeg":
        return lambda: os.path.isfile(os.path.join(item.extract_dir, "ffmpeg.exe"))
    return None
```

`DownloadManager.__init__`의 direct_archive 분기를 교체:
```python
            elif item.kind == "direct_archive":
                self.jobs[item.key] = ArchiveJob(
                    bus, item.key, item.save_dir, item.extract_dir,
                    url=item.source,
                    already_installed=_archive_installed_check(item))
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/manager/test_downloads.py tests/test_setup_env.py tests/test_essential_check.py -v`
Expected: 전체 PASS

- [ ] **Step 5: 전체 스위트 확인** (timeout 300000)

Run: `python -m pytest -q`
Expected: 기존 620 + Task 1 신규 2 + Task 2 신규 3(교체 1 제외 순증 2) + 드리프트 가드 1 = 625 passed
(계산이 어긋나면 실제 수를 보고하되, 실패 0이어야 한다)

- [ ] **Step 6: 커밋** (timeout 300000)

```bash
git add ./Core/manager/downloads.py ./tests/manager/test_downloads.py ./tests/test_setup_env.py
git commit -m "fix: 해제형 다운로드 '이미 설치됨' 판정을 키 산출물 기반으로 교체

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: 재패키징 스크립트 (순수 로직 TDD)

**Files:**
- Create: `scripts/repackage_gptsovits.py`
- Test: `tests/test_repackage_gptsovits.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_repackage_gptsovits.py` 생성:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_repackage_gptsovits.py
# GptSoVits 재패키징 스크립트의 순수 로직(파일 수집·목록 비교·zip 생성·검증).
# 네트워크 단계(릴리즈 zip 다운로드)는 테스트하지 않는다.
# scripts/는 패키지가 아니므로 importlib로 직접 로드한다.
# ──────────────────────────────────────────────────────────────────────────────
import importlib.util
import pathlib
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[1]

_spec = importlib.util.spec_from_file_location(
    "repackage_gptsovits", ROOT / "scripts" / "repackage_gptsovits.py")
repack = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(repack)


def _fake_tree(tmp_path):
    src = tmp_path / "GptSoVits"
    (src / "GPT_SoVITS" / "text").mkdir(parents=True)
    (src / "tools").mkdir()
    (src / "api_v2.py").write_text("tts")
    (src / "GPT_SoVITS" / "text" / "korean.py").write_text("g2p")
    (src / "tools" / "a.py").write_text("t")
    # 제외 대상들
    (src / "__pycache__").mkdir()
    (src / "__pycache__" / "x.pyc").write_text("c")
    (src / "GPT_SoVITS" / "text" / "y.pyc").write_text("c")
    (src / "TEMP").mkdir()
    (src / "TEMP" / "junk").write_text("j")
    (src / "GptSoVits.zip.part").write_text("p")
    return src


def test_iter_package_files_excludes_junk(tmp_path):
    src = _fake_tree(tmp_path)
    arcnames = {arc for _, arc in repack.iter_package_files(str(src))}
    assert arcnames == {"api_v2.py", "GPT_SoVITS/text/korean.py", "tools/a.py"}


def test_missing_from_new():
    missing = repack.missing_from_new(
        old_names=["a.py", "b/c.py", "gone.py"],
        new_names=["a.py", "b/c.py", "added.py"])
    assert missing == ["gone.py"]


def test_build_zip_roundtrip_passes_install_check(tmp_path):
    """만든 zip을 해제하면 설치 판정(gptsovits_installed)을 통과해야 한다."""
    src = _fake_tree(tmp_path)
    out = tmp_path / "out.zip"
    repack.build_zip(str(src), str(out))

    with zipfile.ZipFile(out) as zf:
        names = set(zf.namelist())
    assert "api_v2.py" in names and "GPT_SoVITS/text/korean.py" in names
    assert not any("__pycache__" in n or n.endswith(".pyc") for n in names)

    extracted = tmp_path / "extracted"
    with zipfile.ZipFile(out) as zf:
        zf.extractall(extracted)
    assert repack.verify_extracted_dir(str(extracted)) is True
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_repackage_gptsovits.py -v`
Expected: 수집 에러 (scripts/repackage_gptsovits.py 없음)

- [ ] **Step 3: 스크립트 구현**

`scripts/repackage_gptsovits.py` 생성:
```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/repackage_gptsovits.py
# Lib/GptSoVits(완전한 로컬 상태)에서 배포용 GptSoVits.zip을 만든다.
#
# 목적: 배포 zip에 리포 추적 파일(api_v2.py, requirements_onnx.txt 등)의
# 최신본까지 포함해 자기완결로 만든다 — 다운로드 해제가 폴더를 통째로
# 교체해도 내용이 같아 손실이 없다 (스펙: 2026-08-05-gptsovits-install-detection).
#
# 업로드 전 검증 2단계를 통과해야만 성공 종료한다:
#  1) 현재 릴리즈 zip과 파일 목록 비교 — 빠지는 파일이 있으면 중단
#  2) 새 zip을 임시 해제해 설치 판정(gptsovits_installed) 통과 확인
#
# 사용: 프로젝트 루트에서  python scripts/repackage_gptsovits.py [--out 경로]
# 업로드는 사용자가 직접 수행한다 (GitHub Release 자산 교체).
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import os
import shutil
import sys
import tempfile
import urllib.request
import zipfile

_PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, _PROJECT_ROOT)

from Core.essential_check import gptsovits_installed          # noqa: E402
from Core.manager.registry import GPTSOVITS_URL               # noqa: E402

SRC_DIR = os.path.join(_PROJECT_ROOT, "Lib", "GptSoVits")

# 런타임 잡파일 — 배포 zip에서 제외
_EXCLUDE_DIRS = {"__pycache__", "TEMP"}
_EXCLUDE_SUFFIXES = (".pyc", ".part")


def iter_package_files(src_dir):
    """(절대경로, zip 내 경로) 목록 — 잡파일 제외, zip 루트 = src_dir 내용."""
    out = []
    for base, dirs, files in os.walk(src_dir):
        dirs[:] = [d for d in dirs if d not in _EXCLUDE_DIRS]
        for name in files:
            if name.endswith(_EXCLUDE_SUFFIXES):
                continue
            abs_path = os.path.join(base, name)
            arcname = os.path.relpath(abs_path, src_dir).replace(os.sep, "/")
            out.append((abs_path, arcname))
    return out


def missing_from_new(old_names, new_names):
    """현재 릴리즈에는 있는데 새 zip에는 없는 파일 목록 (있으면 업로드 금지)."""
    return sorted(set(old_names) - set(new_names))


def build_zip(src_dir, out_path):
    files = iter_package_files(src_dir)
    with zipfile.ZipFile(out_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for i, (abs_path, arcname) in enumerate(files):
            zf.write(abs_path, arcname)
            if i % 50 == 0:
                print(f"  압축 중... ({i + 1}/{len(files)})", flush=True)
    return len(files)


def verify_extracted_dir(extracted_dir):
    """해제 결과가 설치 판정을 통과하는지 (업로드 전 최종 확인)."""
    return gptsovits_installed(extracted_dir)


def fetch_release_namelist(url, tmp_dir):
    """현재 릴리즈 zip을 임시로 받아 파일 목록을 돌려준다. 실패 시 예외 전파."""
    tmp_zip = os.path.join(tmp_dir, "release_current.zip")
    print(f"현재 릴리즈 zip 다운로드 중 (목록 비교용): {url}", flush=True)

    def _hook(blocks, block_size, total):
        received = blocks * block_size
        if total > 0 and blocks % 2000 == 0:
            print(f"  {received / 1e6:.0f}/{total / 1e6:.0f} MB", flush=True)

    urllib.request.urlretrieve(url, tmp_zip, reporthook=_hook)
    with zipfile.ZipFile(tmp_zip) as zf:
        return [n for n in zf.namelist() if not n.endswith("/")]


def main():
    parser = argparse.ArgumentParser(description="GptSoVits 배포 zip 재패키징")
    parser.add_argument(
        "--out", default=os.path.join(tempfile.gettempdir(), "GptSoVits.zip"),
        help="출력 zip 경로 (기본: 시스템 임시 폴더)")
    args = parser.parse_args()

    if not gptsovits_installed(SRC_DIR):
        print(f"[오류] {SRC_DIR} 가 완전한 상태가 아닙니다 — "
              "관리 UI에서 GptSoVits를 먼저 설치하세요.")
        return 1

    print(f"zip 생성: {args.out}", flush=True)
    count = build_zip(SRC_DIR, args.out)
    print(f"파일 {count}개 압축 완료", flush=True)

    tmp_dir = tempfile.mkdtemp(prefix="gptsovits_repack_")
    try:
        try:
            old_names = fetch_release_namelist(GPTSOVITS_URL, tmp_dir)
        except Exception as e:
            print(f"[오류] 현재 릴리즈 zip을 받지 못했습니다 ({e}) — "
                  "검증 없이 업로드하지 않습니다. 네트워크 확인 후 재실행하세요.")
            return 1

        with zipfile.ZipFile(args.out) as zf:
            new_names = [n for n in zf.namelist() if not n.endswith("/")]
        missing = missing_from_new(old_names, new_names)
        if missing:
            print(f"[오류] 새 zip에서 빠진 파일 {len(missing)}개 — 업로드 금지:")
            for n in missing[:50]:
                print(f"  - {n}")
            return 1
        added = sorted(set(new_names) - set(old_names))
        print(f"목록 비교 통과 — 빠진 파일 0, 추가된 파일 {len(added)}개:")
        for n in added[:50]:
            print(f"  + {n}")

        extract_dir = os.path.join(tmp_dir, "extracted")
        with zipfile.ZipFile(args.out) as zf:
            zf.extractall(extract_dir)
        if not verify_extracted_dir(extract_dir):
            print("[오류] 해제 검증 실패 — 새 zip이 설치 판정을 통과하지 못합니다.")
            return 1
        print("해제 검증 통과 (gptsovits_installed = True)")
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)

    print(f"\n완료! 업로드할 파일: {args.out}")
    print("GitHub Release(gptsovits 태그)의 GptSoVits.zip 자산을 이 파일로 교체하세요.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_repackage_gptsovits.py -v`
Expected: PASS 3건

- [ ] **Step 5: 전체 스위트** (timeout 300000)

Run: `python -m pytest -q`
Expected: Task 2 종료 시점 수 + 3 = 628 passed 안팎 (실패 0)

- [ ] **Step 6: 커밋** (timeout 300000)

```bash
git add ./scripts/repackage_gptsovits.py ./tests/test_repackage_gptsovits.py
git commit -m "feat: GptSoVits 배포 zip 재패키징 스크립트 — 목록 비교·해제 검증 포함

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: 실제 zip 생성·검증 (실측 — 네트워크 사용)

**Files:** 없음 (스크립트 실행만)

- [ ] **Step 1: 로컬 GptSoVits 상태 확인**

Run: `python -c "import sys; sys.path.insert(0, '.'); from Core.essential_check import gptsovits_installed; print(gptsovits_installed('Lib/GptSoVits'))"`
Expected: `True` (아니면 중단하고 보고)

- [ ] **Step 2: 재패키징 실행** (릴리즈 zip ~1.5GB 다운로드 포함 — 오래 걸림.
  Bash `run_in_background: true`로 실행하고 완료 통지를 기다릴 것)

Run: `python scripts/repackage_gptsovits.py --out "C:\Users\RPIO_D~1\AppData\Local\Temp\claude\GptSoVits.zip"`
Expected: "목록 비교 통과", "해제 검증 통과", "완료! 업로드할 파일: ..." 출력. 종료 코드 0.

- [ ] **Step 3: 결과 보고**

추가된 파일 목록(추적 파일 5종 포함 여부), 새 zip 크기, 최종 경로를 사용자에게 보고.
**업로드는 사용자가 직접** — 업로드 후 최종 다운로드 주소를 받으면:
- 기존 `GPTSOVITS_URL`(`Core/manager/registry.py:48-49`)과 같으면 변경 없음
- 다르면 상수를 새 주소로 갱신하고 아래로 커밋:
```bash
git add ./Core/manager/registry.py
git commit -m "chore: GptSoVits 배포 zip 주소 갱신

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 4: 수동 스모크 안내 (완료 보고에 포함)**

- 업로드 후: `Lib/GptSoVits` 폴더를 통째로 백업·삭제 → 관리 UI 필수 파일 탭에서 다운로드 → 추적 파일 5종(api_v2.py, README.md, requirements_onnx.txt, onnx_infer/loader.py·pipeline.py) 존재 확인 → `git status`가 해당 파일들에 대해 clean인지 확인 → TTS 기동 1회
