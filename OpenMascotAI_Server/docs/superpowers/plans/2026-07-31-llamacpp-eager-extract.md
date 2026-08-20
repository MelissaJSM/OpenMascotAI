# llama.cpp 다운로드 직후 즉시 해제 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** llama.cpp 아카이브를 다운로드 완료·검증 직후 즉시 해제하고 원본 아카이브를 삭제한다 — 서버 첫 시작에서 해제 지연 제거.

**Architecture:** 해제·검증·아카이브 삭제·구버전 정리를 `binaries.install_from_archive()` 하나로 공용화한다. 다운로드 완료 훅(`on_complete`)과 기동 시 해제 폴백(`resolve_server_binary`, 수동 배치 지원)이 같은 함수를 쓴다. 실패(손상·llama-server 없음) 시 아카이브를 남겨 "유효 신버전 확보 후에만 삭제" 불변식을 유지한다.

**Tech Stack:** Python 3.10, PyQt5, pytest + monkeypatch (기존 스타일 — 실네트워크·실아카이브 없음, tmp_path에 가짜 zip/tar.gz).

**스펙:** `docs/superpowers/specs/2026-07-31-llamacpp-eager-extract-design.md`

**테스트 실행:** 프로젝트 폴더(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `python -m pytest tests\... -v`. git add는 반드시 상대 경로.

---

## 파일 구조

- Modify: `Core/LlamaCpp/binaries.py` — `install_from_archive` 신설, `resolve_server_binary` 해제 블록을 그 호출로 대체, `_remove_quietly`에 action 라벨 인자
- Modify: `tests/test_llamacpp_binaries.py` — install_from_archive 단위 테스트 + resolve 아카이브 삭제 테스트
- Modify: `Ui/download_controller.py` — `on_complete`에서 즉시 해제
- Modify: `tests/test_download_controller_essentials.py` — on_complete 통합 테스트 갱신

---

### Task 1: `binaries.install_from_archive` + resolve 폴백 리팩터

**Files:**
- Modify: `Core/LlamaCpp/binaries.py`
- Test: `tests/test_llamacpp_binaries.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_binaries.py` 끝에 추가 (파일 상단의 `_make_win_zip_for` 헬퍼 재사용 — 이 헬퍼는 `llama-server.exe`와 `ggml-vulkan.dll`이 든 정상 zip을 만든다):

```python
# ── install_from_archive: 다운로드 직후 즉시 해제 ────────────────────


def test_install_from_archive_extracts_deletes_archive_and_cleans(tmp_path):
    """정상 아카이브: 해제 + 원본 삭제 + 구버전 정리 + ServerBinary 반환."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    archive = _make_win_zip_for(base, "b10245")

    result = binaries.install_from_archive(base, archive, system="Windows")

    assert result.exe_path == os.path.join(base, "bin", "win-vulkan-b10245", "llama-server.exe")
    assert os.path.isfile(result.exe_path)
    assert not os.path.exists(archive)        # 원본 아카이브 삭제
    assert not os.path.exists(old)            # 구버전 정리
    assert result.env == {}


def test_install_from_archive_linux_sets_env_and_deletes_archive(tmp_path):
    base = str(tmp_path)
    _make_fake_linux_targz(base)              # LINUX_ARCHIVE(b10173) 생성 헬퍼
    archive = os.path.join(base, LINUX_ARCHIVE)

    result = binaries.install_from_archive(base, archive, system="Linux")

    assert os.path.isfile(result.exe_path)
    assert result.env == {"LD_LIBRARY_PATH": result.bin_dir}
    assert not os.path.exists(archive)


def test_install_from_archive_corrupt_keeps_archive_and_old(tmp_path):
    """손상 아카이브: 재다운로드 안내 예외, 아카이브·구버전 보존 (불변식)."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    corrupt = os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip")
    with open(corrupt, "wb") as f:
        f.write(b"not a zip")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.install_from_archive(base, corrupt, system="Windows")

    assert "다시 다운로드" in str(excinfo.value)
    assert os.path.exists(corrupt)
    assert os.path.exists(old)


def test_install_from_archive_without_server_keeps_archive_and_old(tmp_path):
    """열리지만 llama-server가 없는 아카이브: 예외 + 아카이브·구버전 보존."""
    base = str(tmp_path)
    old = _make_win_zip_for(base, "b10186")
    bad = os.path.join(base, "llama-b10245-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(bad, "w") as zf:
        zf.writestr("README.md", "no server here")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.install_from_archive(base, bad, system="Windows")

    assert "llama-server가 없습니다" in str(excinfo.value)
    assert os.path.exists(bad)
    assert os.path.exists(old)


def test_install_from_archive_rejects_foreign_filename(tmp_path):
    """빌드를 파싱할 수 없는 파일명은 거부한다 (어느 bin 폴더로 풀지 알 수 없음)."""
    base = str(tmp_path)
    weird = os.path.join(base, "renamed-b10245-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(weird, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    with pytest.raises(RuntimeError) as excinfo:
        binaries.install_from_archive(base, weird, system="Windows")
    assert "파일명 형식" in str(excinfo.value)


def test_install_from_archive_archive_delete_failure_is_nonfatal(tmp_path, monkeypatch):
    """아카이브 삭제 실패(잠김 등)는 경고만 — 설치 자체는 성공으로 반환한다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10245")

    def deny(path):
        raise PermissionError("in use")
    monkeypatch.setattr(os, "remove", deny)

    result = binaries.install_from_archive(base, archive, system="Windows")

    assert os.path.isfile(result.exe_path)    # 설치는 완료
    assert os.path.exists(archive)            # 삭제 실패로 잔존 — 다음 resolve가 재시도


def test_install_from_archive_unsupported_os_raises(tmp_path):
    with pytest.raises(RuntimeError):
        binaries.install_from_archive(str(tmp_path), "x.zip", system="Darwin")


def test_resolve_fallback_extraction_deletes_archive(tmp_path):
    """기동 시 해제 폴백(수동 배치)도 해제 성공 후 아카이브를 삭제한다."""
    base = str(tmp_path)
    archive = _make_win_zip_for(base, "b10245")

    result = binaries.resolve_server_binary(base, system="Windows")

    assert os.path.isfile(result.exe_path)
    assert not os.path.exists(archive)
```

주의: `_make_fake_linux_targz`는 파일 상단에 이미 있는 헬퍼(내부 최상위 폴더 `llama-b10173/`)다. `LINUX_ARCHIVE` 로컬 상수(b10173)와 함께 그대로 재사용한다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_llamacpp_binaries.py -v -k "install_from_archive or fallback_extraction"`
Expected: FAIL — `AttributeError: ... no attribute 'install_from_archive'`, 아카이브 잔존으로 fallback 테스트 FAIL

- [ ] **Step 3: 구현**

`Core/LlamaCpp/binaries.py`:

(1) `_remove_quietly`에 action 라벨 인자 추가 (로그 문구가 용도에 맞게):

```python
def _remove_quietly(path: str, action: str = "구버전 정리") -> None:
    try:
        if os.path.isdir(path):
            shutil.rmtree(path)
        else:
            os.remove(path)
        logger.info(f"[llama.cpp] {action}: {os.path.basename(path)} 삭제")
    except OSError as e:
        logger.warning(f"[llama.cpp] {action} 실패: {path} ({e})")
```

(2) `install_from_archive` 신설 (`resolve_server_binary` 위):

```python
def install_from_archive(base_dir: str, archive_path: str,
                         system: Optional[str] = None) -> ServerBinary:
    """아카이브를 해제·검증하고, 성공 시 원본 아카이브 삭제 + 구버전 정리한다.

    다운로드 완료 직후(즉시 설치)와 기동 시 해제 폴백(resolve_server_binary)이
    공유하는 단일 설치 경로. 실패(손상·llama-server 없음) 시 아카이브는 남긴다 —
    "유효한 신버전 확보 후에만 삭제" 불변식.
    """
    system = system or platform.system()
    if system not in _ARCHIVE_RES:
        raise RuntimeError(f"지원하지 않는 OS: {system} (Windows/Linux만 지원합니다)")
    _require_archive(archive_path)

    m = _ARCHIVE_RES[system].match(os.path.basename(archive_path))
    if not m:
        raise RuntimeError(
            f"llama.cpp 아카이브 파일명 형식이 아닙니다: {os.path.basename(archive_path)}\n"
            f"(예: {archive_name('b10245', system)} — b10245는 예시 빌드)")
    build = m.group(1)

    bin_dir = os.path.join(base_dir, "bin", bin_dir_name(build, system))
    exe = os.path.join(bin_dir, _EXE_NAMES[system])

    if not os.path.isfile(exe):
        try:
            if system == "Windows":
                _atomic_extract(bin_dir, lambda tmp_dir: _extract_zip(archive_path, tmp_dir))
            else:
                def _extract_and_chmod(tmp_dir: str) -> None:
                    _extract_tar_stripped(archive_path, tmp_dir)
                    _make_executable(tmp_dir)
                _atomic_extract(bin_dir, _extract_and_chmod)
        except (zipfile.BadZipFile, tarfile.TarError, EOFError,
                gzip.BadGzipFile, zlib.error) as e:
            # 손상 아카이브 — 재다운로드를 안내한다.
            # (경로탈출 RuntimeError는 이 튜플에 없으므로 그대로 전파된다.)
            raise RuntimeError(
                f"llama.cpp 아카이브({build})가 손상된 것 같습니다: {archive_path}\n"
                f"필수 파일 탭에서 다시 다운로드하세요. ({e})"
            ) from e

        if not os.path.isfile(exe):
            # 열리긴 했지만 llama-server가 없는 아카이브 — 여기서 멈춰야
            # 아래 삭제·정리가 정상 구버전을 건드리지 않는다.
            raise RuntimeError(
                f"llama.cpp 아카이브({build})에 llama-server가 없습니다: {archive_path}\n"
                f"필수 파일 탭에서 다시 다운로드하세요.")

    # 검증 통과 — 원본 아카이브는 더 필요 없다 (설치 판정·기동 모두 해제본 기준).
    _remove_quietly(archive_path, action="설치 완료 — 원본 아카이브")
    cleanup_old_builds(base_dir, build)

    env = {} if system == "Windows" else {"LD_LIBRARY_PATH": bin_dir}
    return ServerBinary(exe_path=exe, bin_dir=bin_dir, env=env)
```

(3) `resolve_server_binary`의 해제 블록을 폴백 호출로 대체 — `if not os.path.isfile(exe):` 블록 전체(손상 재포장·exe 검증 포함)를 다음으로 교체:

```python
    if not os.path.isfile(exe):
        # 해제본이 없으면 아카이브에서 설치한다 (수동 배치 지원 폴백 —
        # 정상 경로에서는 다운로드 완료 시 이미 해제되어 여기 오지 않는다).
        _require_archive(installed.archive_path)
        return install_from_archive(base_dir, installed.archive_path, system)
```

블록 아래의 기존 `cleanup_old_builds(base_dir, installed.build)` 호출과 주석, `env`/`return`은 exe-이미-존재 경로 전용으로 그대로 유지한다.

(4) 모듈 docstring의 마지막 두 문장을 갱신:

```
아카이브는 라이브러리 탭 "필수 파일"이 GitHub 최신 릴리즈에서 받아 즉시 해제하며
(해제 성공 시 원본 삭제), 수동으로 받아 Lib/LlamaCpp/에 두면 기동 시 해제된다.
resolve 성공 시마다 구버전 아카이브·해제 폴더를 자동 정리한다.
```

- [ ] **Step 4: 통과 확인 (기존 회귀 포함)**

Run: `python -m pytest tests\test_llamacpp_binaries.py tests\test_essential_check.py -v`
Expected: 전부 PASS. 기존 resolve 테스트들은 의미가 유지된다 — 손상/서버 없음/경로탈출/멱등성 모두 install_from_archive 경유로 같은 예외·같은 결과. (`test_resolve_cleans_up_older_builds` 등에서 최신 아카이브도 삭제되지만 해당 테스트는 최신 아카이브 잔존을 단언하지 않는다 — 실행으로 확인.)

- [ ] **Step 5: Commit**

```bash
git add Core/LlamaCpp/binaries.py tests/test_llamacpp_binaries.py
git commit -m "feat: install_from_archive — 해제·검증·아카이브 삭제·정리 단일 경로화"
```

---

### Task 2: 다운로드 완료 시 즉시 해제 — `on_complete`

**Files:**
- Modify: `Ui/download_controller.py`
- Test: `tests/test_download_controller_essentials.py`

- [ ] **Step 1: 테스트 갱신·추가**

`tests/test_download_controller_essentials.py`:

(1) import에 `import zipfile` 추가.

(2) 기존 `test_latest_release_on_complete_cleans_old_and_updates_title` 교체 (아카이브가 이제 삭제되고 해제본이 생기며 title이 빌드 표시로 바뀜):

```python
def test_latest_release_on_complete_installs_immediately(qapp, tmp_path, monkeypatch):
    """다운로드 완료 즉시 해제: bin 폴더 생성 + 원본 삭제 + 구버전 정리 + title 갱신."""
    root, ctrl = _make_controller(qapp, tmp_path)
    task = ctrl.essential_tasks["LlamaCpp"]
    save_dir = str(tmp_path / "Lib" / "LlamaCpp")
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(old, "w") as zf:
        zf.writestr("llama-server.exe", "old exe")
    new_archive = os.path.join(save_dir, "llama-b10300-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(new_archive, "w") as zf:
        zf.writestr("llama-server.exe", "new exe")
    monkeypatch.setattr(releases, "fetch_latest_release", lambda timeout=5.0: _fake_latest())
    monkeypatch.setattr(platform, "system", lambda: "Windows")

    task.url_provider()
    task.on_complete(new_archive)

    exe = os.path.join(save_dir, "bin", "win-vulkan-b10300", "llama-server.exe")
    assert os.path.isfile(exe)                        # 즉시 해제됨
    assert not os.path.exists(new_archive)            # 원본 삭제
    assert not os.path.exists(old)                    # 구버전 정리
    assert "b10300 설치됨" in root.LlamaCppDownloadGroupBox.title()
    assert "설치 완료" in task.lbl_status.text()


def test_on_complete_extract_failure_keeps_archive_for_boot_retry(qapp, tmp_path, monkeypatch):
    """가드는 통과했지만 해제가 실패하면(서버 없음 등) 아카이브를 남기고 라벨로 알린다 —
    기동 시 해제 폴백이 재시도한다."""
    root, ctrl = _make_controller(qapp, tmp_path)
    task = ctrl.essential_tasks["LlamaCpp"]
    save_dir = str(tmp_path / "Lib" / "LlamaCpp")
    os.makedirs(save_dir, exist_ok=True)
    old = os.path.join(save_dir, "llama-b10186-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(old, "w") as zf:
        zf.writestr("llama-server.exe", "old exe")
    bad = os.path.join(save_dir, "llama-b10300-bin-win-vulkan-x64.zip")
    with zipfile.ZipFile(bad, "w") as zf:
        zf.writestr("README.md", "no server")          # 열리지만 llama-server 없음
    monkeypatch.setattr(releases, "fetch_latest_release", lambda timeout=5.0: _fake_latest())
    monkeypatch.setattr(platform, "system", lambda: "Windows")

    task.url_provider()
    task.on_complete(bad)

    assert os.path.exists(bad)                        # 아카이브 보존
    assert os.path.exists(old)                        # 구버전 보존
    assert "해제 실패" in task.lbl_status.text()
    assert "b10300" not in root.LlamaCppDownloadGroupBox.title()
```

(3) 기존 가드-스킵 테스트 3건(`test_on_complete_without_resolved_build_skips_cleanup`, `test_on_complete_skips_cleanup_when_download_not_recognized`, `test_on_complete_skips_cleanup_when_archive_corrupt`)은 그대로 두되, 각각 끝에 해제 미수행 단언 1줄 추가:

```python
    assert not os.path.isdir(os.path.join(save_dir, "bin"))   # 해제도 하지 않는다
```
(`save_dir` 변수가 없는 테스트에는 동일 경로 표현식으로 맞춰 넣는다.)

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests\test_download_controller_essentials.py -v`
Expected: 신규·교체 테스트 FAIL (on_complete가 아직 해제하지 않음 — bin 폴더 없음, 아카이브 잔존, title 형식 불일치)

- [ ] **Step 3: 구현**

`Ui/download_controller.py`:

(1) import에 추가:

```python
from PyQt5.QtCore import QCoreApplication
```

(2) `_make_latest_release_task`의 docstring과 `on_complete`를 교체:

```python
    def _make_latest_release_task(self, item, btn_start, btn_cancel, bar,
                                  lbl_pct, lbl_spd, lbl_eta, lbl_stat):
        """클릭 시점에 GitHub 최신 릴리즈를 조회해 받고, 받은 즉시 해제하는 태스크
        (llama.cpp).

        해제 성공 시 원본 아카이브 삭제·구버전 정리·그룹박스 title 갱신까지
        install_from_archive가 일괄 수행한다. 해제 실패 시 아카이브를 남겨
        서버 시작 시 해제 폴백이 재시도한다.
        """
        resolved = {}

        def provider():
            rel = releases.fetch_latest_release()
            resolved["build"] = rel.build
            return rel.url_for(platform.system())

        def on_complete(archive_path):
            build = resolved.get("build")
            # 받은 파일이 실제로 그 빌드로 인식되고 열리는 경우에만 설치한다 —
            # 미검증 다운로드(접두어 변경·손상 등)를 근거로 동작하던 설치본을
            # 지우지 않는다 (binaries.py의 "유효 신버전 확보 후 삭제" 불변식).
            found = binaries.find_installed(item.save_dir, platform.system())
            if not (build and found is not None and found.build == build
                    and binaries.archive_readable(archive_path)):
                logger.warning(
                    f"[DownloadController] 즉시 해제 생략 — 받은 파일이 최신 빌드로 "
                    f"인식되지 않음 (기대 {build!r}, 인식 {found.build if found else None!r})")
                return

            lbl_stat.setText("상태: 해제 중...")
            QCoreApplication.processEvents()
            try:
                binaries.install_from_archive(item.save_dir, archive_path,
                                              platform.system())
            except Exception:
                # 아카이브는 install_from_archive 규약상 남아 있다 — 기동 폴백이 재시도.
                logger.exception("[DownloadController] llama.cpp 즉시 해제 실패")
                lbl_stat.setText("상태: 해제 실패 — 서버 시작 시 재시도됩니다")
                return
            lbl_stat.setText("상태: 다운로드·설치 완료!")
            box = getattr(self.w, f"{item.key}DownloadGroupBox", None)
            if box is not None:
                box.setTitle(f"llama.cpp (Vulkan) — {build} 설치됨")

        return ArchiveDownloadTask(
            parent=self.w, url="", url_provider=provider, on_complete=on_complete,
            save_dir=item.save_dir, extract_dir=item.extract_dir,
            btn_start=btn_start, btn_cancel=btn_cancel, bar=bar,
            lbl_percent=lbl_pct, lbl_speed=lbl_spd, lbl_eta=lbl_eta, lbl_status=lbl_stat,
        )
```

(주의: `cleanup_old_builds` 직접 호출은 제거된다 — install_from_archive 내부로 이동했다. `binaries.cleanup_old_builds`를 이 파일에서 더 이상 쓰지 않는지 확인.)

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests\test_download_controller_essentials.py tests\test_archive_download_task_latest.py tests\test_archive_download_task.py -v`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add Ui/download_controller.py tests/test_download_controller_essentials.py
git commit -m "feat: llama.cpp 다운로드 완료 즉시 해제 — 원본 삭제·기동 해제 폴백 유지"
```

---

### Task 3: 전체 검증

**Files:** 없음 (검증만)

- [ ] **Step 1: 전체 테스트**

Run: `python -m pytest tests -q`
Expected: 실패 0 (기존 432 + 신규 약 10 − 교체분). 실패가 있으면 원인을 고치고 재실행.

- [ ] **Step 2: 스펙 대조**

스펙(`2026-07-31-llamacpp-eager-extract-design.md`)의 각 항목이 코드에 있는지 확인:
즉시 해제 / 아카이브 삭제 / 기동 폴백 유지 / 실패 시 아카이브 보존 / essential_check 무변경.

- [ ] **Step 3: 수동 스모크 항목 안내 (실행은 사용자)**

완료 보고에 명시: ① 필수 파일 탭에서 llama.cpp 실다운로드 → 라벨이 "해제 중... → 다운로드·설치 완료!"로 진행되고 `Lib/LlamaCpp/bin/`에 해제본 생성 + 아카이브 삭제 확인, ② 서버 시작이 해제 없이 즉시 진행되는지, ③ (선택) 아카이브 수동 배치 후 기동 → 해제 폴백 동작.
