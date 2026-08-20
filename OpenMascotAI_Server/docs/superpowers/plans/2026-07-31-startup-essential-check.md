# 기동 시 필수 파일 점검 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 프로그램 시작 시 필수 파일(llama.cpp/GptSoVits/ffmpeg/감정분석/검색분류)의 누락·손상을 점검해 로그창에 표시한다 (기동 차단 없음).

**Architecture:** Qt 무관 순수 점검 모듈 `Core/essential_check.py`가 `EssentialItem` 목록을 덕 타이핑으로 받아 `CheckResult` 목록을 돌려주고, `SystemController.__init__` 끝에서 이를 호출해 `system.controllers` 로거로 출력한다(로그창 자동 표시). 키 파일 존재 검사만 수행(수십 ms, 네트워크 없음).

**Tech Stack:** Python 표준 라이브러리(os/shutil/zipfile/tarfile), 기존 상수 재사용(`Core/onnx_classifier.REQUIRED_FILES`, `Core/LlamaCpp/binaries` 아카이브·해제 폴더명), pytest(tmp_path/caplog/monkeypatch)

**스펙:** `docs/superpowers/specs/2026-07-31-startup-essential-check-design.md`

**주의(리포 특성):** 홈 디렉터리가 리포 루트라 git이 느릴 수 있다(타임아웃 시 `git log --oneline -1`로 커밋 성공 확인). `git add`는 cwd 기준 상대 경로만. 브랜치 `ui-layout-rebuild`. 테스트는 리포 루트에서 `python -m pytest tests/<파일> -v`.

---

### Task 1: `Core/essential_check.py` — 순수 점검 모듈

**Files:**
- Create: `Core/essential_check.py`
- Create: `tests/test_essential_check.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_essential_check.py` 신규 작성:

```python
# Core/essential_check.py 커버: 필수 파일 상태 판정(ok/missing/damaged/skipped).
# 실제 파일시스템(tmp_path)에 키 파일·가짜 아카이브를 배치해 검증한다.
import io
import os
import tarfile
import zipfile

import pytest

import Core.essential_check as ec
from Core.essential_check import CheckResult, check_essential_files
from Core.LlamaCpp import binaries
from Core.onnx_classifier import REQUIRED_FILES


class _Item:
    """EssentialItem 대역 (덕 타이핑 — key/save_dir/extract_dir/source/enabled만 사용)."""

    def __init__(self, key, save_dir, extract_dir="",
                 source="https://example.com/x.zip", enabled=True):
        self.key = key
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.source = source
        self.enabled = enabled


def _one(items, system="Windows"):
    results = check_essential_files(items, system=system)
    assert len(results) == 1
    return results[0]


# ── LlamaCpp ─────────────────────────────────────────────────────────


def _llama_item(tmp_path):
    d = tmp_path / "LlamaCpp"
    d.mkdir(exist_ok=True)
    return _Item("LlamaCpp", str(d), source=f"https://example.com/{binaries.WIN_ARCHIVE}")


def test_llamacpp_ok_when_extracted_exe_exists(tmp_path):
    item = _llama_item(tmp_path)
    exe = tmp_path / "LlamaCpp" / "bin" / binaries.WIN_BIN_DIR / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("exe")

    assert _one([item]).status == "ok"


def test_llamacpp_ok_when_valid_archive_exists(tmp_path):
    item = _llama_item(tmp_path)
    with zipfile.ZipFile(tmp_path / "LlamaCpp" / binaries.WIN_ARCHIVE, "w") as zf:
        zf.writestr("llama-server.exe", "exe")

    assert _one([item]).status == "ok"


def test_llamacpp_linux_valid_targz_ok(tmp_path):
    d = tmp_path / "LlamaCpp"
    d.mkdir()
    item = _Item("LlamaCpp", str(d), source=f"https://example.com/{binaries.LINUX_ARCHIVE}")
    with tarfile.open(d / binaries.LINUX_ARCHIVE, "w:gz") as tf:
        data = b"exe"
        info = tarfile.TarInfo(name="llama-server")
        info.size = len(data)
        tf.addfile(info, io.BytesIO(data))

    assert _one([item], system="Linux").status == "ok"


def test_llamacpp_damaged_when_archive_unreadable(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / binaries.WIN_ARCHIVE).write_bytes(b"not a zip")

    result = _one([item])
    assert result.status == "damaged"
    assert "열리지" in result.detail


def test_llamacpp_damaged_when_only_part_file(tmp_path):
    item = _llama_item(tmp_path)
    (tmp_path / "LlamaCpp" / (binaries.WIN_ARCHIVE + ".part")).write_bytes(b"partial")

    result = _one([item])
    assert result.status == "damaged"
    assert ".part" in result.detail


def test_llamacpp_missing_when_nothing_exists(tmp_path):
    assert _one([_llama_item(tmp_path)]).status == "missing"


# ── 해제형 (GptSoVits / Ffmpeg) ───────────────────────────────────────


def test_gptsovits_ok_with_key_file(tmp_path):
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    (extract / "api_v2.py").write_text("tts")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    assert _one([item]).status == "ok"


def test_gptsovits_missing_when_dir_absent_or_empty(tmp_path):
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(tmp_path / "GptSoVits"),
                 source="https://example.com/GptSoVits.zip")
    assert _one([item]).status == "missing"

    (tmp_path / "GptSoVits").mkdir()  # 빈 폴더도 미설치
    assert _one([item]).status == "missing"


def test_gptsovits_damaged_when_key_file_absent(tmp_path):
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    (extract / "other.txt").write_text("x")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "damaged"
    assert "api_v2.py" in result.detail


def test_residue_reported_in_detail_when_ok(tmp_path):
    """정상 설치인데 .tmp/.part 잔재가 남았으면 detail로만 알린다."""
    extract = tmp_path / "GptSoVits"
    extract.mkdir()
    (extract / "api_v2.py").write_text("tts")
    (tmp_path / "GptSoVits.tmp").mkdir()
    (tmp_path / "GptSoVits.zip.part").write_bytes(b"p")
    item = _Item("GptSoVits", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/GptSoVits.zip")

    result = _one([item])
    assert result.status == "ok"
    assert "중단된 흔적" in result.detail


def test_ffmpeg_enabled_checks_exe(tmp_path):
    extract = tmp_path / "ffmpeg"
    extract.mkdir()
    (extract / "ffmpeg.exe").write_text("exe")
    item = _Item("Ffmpeg", str(tmp_path), extract_dir=str(extract),
                 source="https://example.com/ffmpeg.zip")
    assert _one([item]).status == "ok"

    os.remove(extract / "ffmpeg.exe")
    (extract / "avcodec-62.dll").write_text("dll")
    result = _one([item])
    assert result.status == "damaged"
    assert "ffmpeg.exe" in result.detail


# ── 비활성 항목 (리눅스 ffmpeg) ───────────────────────────────────────


def test_disabled_ffmpeg_skipped_when_system_ffmpeg_exists(tmp_path, monkeypatch):
    monkeypatch.setattr(ec.shutil, "which", lambda name: "/usr/bin/ffmpeg")
    item = _Item("Ffmpeg", str(tmp_path), enabled=False)

    result = _one([item], system="Linux")
    assert result.status == "skipped"
    assert result.detail == ""


def test_disabled_ffmpeg_skipped_with_apt_hint_when_absent(tmp_path, monkeypatch):
    monkeypatch.setattr(ec.shutil, "which", lambda name: None)
    item = _Item("Ffmpeg", str(tmp_path), enabled=False)

    result = _one([item], system="Linux")
    assert result.status == "skipped"
    assert "apt install ffmpeg" in result.detail


# ── HF 모델 폴더 (Emotion / Router) ───────────────────────────────────


def test_model_dir_ok_with_all_required_files(tmp_path):
    d = tmp_path / "Emotion"
    d.mkdir()
    for name in REQUIRED_FILES:
        (d / name).write_text("x")

    assert _one([_Item("Emotion", str(d))]).status == "ok"


def test_model_dir_missing_when_absent_or_empty(tmp_path):
    item = _Item("Router", str(tmp_path / "Search"))
    assert _one([item]).status == "missing"

    (tmp_path / "Search").mkdir()
    assert _one([item]).status == "missing"


def test_model_dir_damaged_when_partial(tmp_path):
    d = tmp_path / "Search"
    d.mkdir()
    (d / "model.onnx").write_text("x")  # tokenizer.json/config.json 누락

    result = _one([_Item("Router", str(d))])
    assert result.status == "damaged"
    assert "tokenizer.json" in result.detail


# ── 견고성 ───────────────────────────────────────────────────────────


def test_oserror_reported_as_damaged(tmp_path, monkeypatch):
    d = tmp_path / "Emotion"
    d.mkdir()

    def _boom(path):
        raise OSError("permission denied")
    monkeypatch.setattr(ec.os, "listdir", _boom)

    result = _one([_Item("Emotion", str(d))])
    assert result.status == "damaged"
    assert "오류" in result.detail


def test_results_preserve_item_order(tmp_path):
    items = [_Item("Emotion", str(tmp_path / "a")), _Item("Router", str(tmp_path / "b"))]
    assert [r.key for r in check_essential_files(items, system="Windows")] \
        == ["Emotion", "Router"]
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_essential_check.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.essential_check'`

- [ ] **Step 3: 구현**

`Core/essential_check.py` 신규 작성:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/essential_check.py
# 기동 시 필수 파일(llama.cpp/GptSoVits/ffmpeg/감정분석/검색분류) 설치 상태 점검.
# 키 파일 존재만 검사한다 (네트워크·전체 CRC 없음 — 수십 ms).
# EssentialItem은 덕 타이핑으로 받는다 (Core→Ui 역방향 의존 금지).
# ──────────────────────────────────────────────────────────────────────────────
import os
import platform
import shutil
import tarfile
import zipfile
from dataclasses import dataclass
from typing import List, Optional

from Core.LlamaCpp import binaries
from Core.onnx_classifier import REQUIRED_FILES

# 로그 표시용 한국어 이름
_LABELS = {
    "LlamaCpp": "llama.cpp (Vulkan)",
    "GptSoVits": "GptSoVits (TTS)",
    "Ffmpeg": "FFmpeg",
    "Emotion": "감정분석 모델",
    "Router": "검색분류 모델",
}

# 해제형 항목의 설치 판정 키 파일
_KEY_FILES = {
    "GptSoVits": "api_v2.py",
    "Ffmpeg": "ffmpeg.exe",
}


@dataclass(frozen=True)
class CheckResult:
    key: str      # 항목 키
    label: str    # 로그 표시용 이름
    status: str   # "ok" | "missing" | "damaged" | "skipped"
    detail: str = ""  # 상세 사유/안내


def check_essential_files(items, system: Optional[str] = None) -> List[CheckResult]:
    """필수 파일 항목들의 설치 상태를 파일시스템만으로 판정한다.

    Args:
        items: EssentialItem 목록 (key/save_dir/extract_dir/source/enabled 사용).
        system: 테스트용 OS 오버라이드. 미지정 시 platform.system().
    """
    system = system or platform.system()
    results = []
    for item in items:
        label = _LABELS.get(item.key, item.key)
        try:
            results.append(_check_item(item, label, system))
        except OSError as e:
            results.append(CheckResult(item.key, label, "damaged", f"검사 중 오류: {e}"))
    return results


# ──────────────────────────────────────────────────────────────
# 항목별 판정
# ──────────────────────────────────────────────────────────────
def _check_item(item, label: str, system: str) -> CheckResult:
    if not getattr(item, "enabled", True):
        # 비활성 항목은 현재 ffmpeg뿐 — 시스템 ffmpeg 존재만 안내한다
        if item.key == "Ffmpeg" and shutil.which("ffmpeg") is None:
            return CheckResult(item.key, label, "skipped",
                               "시스템 ffmpeg 없음 — sudo apt install ffmpeg 로 설치하세요")
        return CheckResult(item.key, label, "skipped")

    if item.key == "LlamaCpp":
        return _check_llamacpp(item, label, system)
    if item.key in _KEY_FILES:
        return _check_extracted_dir(item, label, _KEY_FILES[item.key])
    return _check_model_dir(item, label)


def _check_llamacpp(item, label: str, system: str) -> CheckResult:
    """해제된 llama-server 또는 열리는 아카이브가 있으면 정상 (해제는 기동 시 자동)."""
    if system == "Windows":
        archive_name, bin_dir, exe_name = binaries.WIN_ARCHIVE, binaries.WIN_BIN_DIR, "llama-server.exe"
    else:
        archive_name, bin_dir, exe_name = binaries.LINUX_ARCHIVE, binaries.LINUX_BIN_DIR, "llama-server"

    exe = os.path.join(item.save_dir, "bin", bin_dir, exe_name)
    archive = os.path.join(item.save_dir, archive_name)
    part = archive + ".part"

    if os.path.isfile(exe):
        return CheckResult(item.key, label, "ok", _residue_note(part_path=part))
    if os.path.isfile(archive):
        if _archive_readable(archive):
            return CheckResult(item.key, label, "ok")
        return CheckResult(item.key, label, "damaged", "아카이브가 열리지 않습니다")
    if os.path.exists(part):
        return CheckResult(item.key, label, "damaged", "받다 만 파일(.part)만 있습니다")
    return CheckResult(item.key, label, "missing")


def _check_extracted_dir(item, label: str, key_file: str) -> CheckResult:
    """해제형(GptSoVits/ffmpeg): 해제 폴더의 키 파일 존재로 판정한다."""
    part = os.path.join(item.save_dir, item.source.rsplit("/", 1)[-1] + ".part")
    residue = _residue_note(part_path=part, tmp_dir=item.extract_dir + ".tmp")

    if not os.path.isdir(item.extract_dir) or not os.listdir(item.extract_dir):
        return CheckResult(item.key, label, "missing", residue)
    if not os.path.isfile(os.path.join(item.extract_dir, key_file)):
        return CheckResult(item.key, label, "damaged", f"{key_file} 없음")
    return CheckResult(item.key, label, "ok", residue)


def _check_model_dir(item, label: str) -> CheckResult:
    """HF 모델 폴더(감정분석/검색분류): 필요 파일 3종 전부 있어야 정상."""
    if not os.path.isdir(item.save_dir) or not os.listdir(item.save_dir):
        return CheckResult(item.key, label, "missing")
    missing = [f for f in REQUIRED_FILES
               if not os.path.isfile(os.path.join(item.save_dir, f))]
    if missing:
        return CheckResult(item.key, label, "damaged", f"필요 파일 누락: {', '.join(missing)}")
    return CheckResult(item.key, label, "ok")


# ──────────────────────────────────────────────────────────────
# 헬퍼
# ──────────────────────────────────────────────────────────────
def _archive_readable(path: str) -> bool:
    """아카이브 구조만 빠르게 검사한다 (전체 CRC 검증 아님)."""
    try:
        if path.endswith(".zip"):
            with zipfile.ZipFile(path) as zf:
                zf.namelist()
        else:
            with tarfile.open(path, "r:gz") as tf:
                tf.next()
        return True
    except Exception:
        return False


def _residue_note(part_path: str = "", tmp_dir: str = "") -> str:
    """받다 만 파일/해제 임시 폴더 잔재가 있으면 안내 문구를 만든다."""
    if (part_path and os.path.exists(part_path)) or (tmp_dir and os.path.isdir(tmp_dir)):
        return "이전 다운로드/해제가 중단된 흔적(.part/.tmp)이 있습니다."
    return ""
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_essential_check.py -v`
Expected: 전부 PASS (18개)

전체 회귀: `python -m pytest tests/ -q` → 전부 PASS (286 + 18 = 304개)

- [ ] **Step 5: 커밋**

```bash
git add Core/essential_check.py tests/test_essential_check.py
git commit -m "feat: 필수 파일 상태 점검 모듈 — 키 파일 존재 기반 ok/missing/damaged/skipped 판정

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: `SystemController` 배선 — 기동 시 점검 로그 출력

**Files:**
- Modify: `Ui/system_controller.py` (import 블록, `__init__` 끝, 메서드 추가)
- Create: `tests/test_startup_check_logging.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_startup_check_logging.py` 신규 작성:

```python
# Ui/system_controller._log_essential_check 커버: 점검 결과 → 로그 레벨/문구 매핑,
# 점검 예외가 기동을 막지 않는 것. SystemController 전체 초기화 없이 메서드만 호출한다.
import logging
from types import SimpleNamespace

import pytest

import Ui.system_controller as sc
from Core.essential_check import CheckResult

LOGGER = "system.controllers"


def _run(monkeypatch, caplog, results):
    monkeypatch.setattr(sc, "build_essential_registry", lambda: [])
    monkeypatch.setattr(sc, "check_essential_files", lambda items: results)
    caplog.set_level(logging.INFO, logger=LOGGER)
    # self를 쓰지 않는 메서드 — 더미 인스턴스로 직접 호출
    sc.SystemController._log_essential_check(SimpleNamespace())
    return caplog.records


def test_all_ok_logs_single_info_summary(monkeypatch, caplog):
    records = _run(monkeypatch, caplog, [
        CheckResult("Emotion", "감정분석 모델", "ok"),
        CheckResult("Router", "검색분류 모델", "ok"),
    ])

    check_logs = [r for r in records if "[필수 파일]" in r.message]
    assert len(check_logs) == 1
    assert check_logs[0].levelno == logging.INFO
    assert "2/2 정상" in check_logs[0].message


def test_problems_log_warning_summary_and_details(monkeypatch, caplog):
    records = _run(monkeypatch, caplog, [
        CheckResult("Emotion", "감정분석 모델", "ok"),
        CheckResult("GptSoVits", "GptSoVits (TTS)", "missing"),
        CheckResult("LlamaCpp", "llama.cpp (Vulkan)", "damaged", "아카이브가 열리지 않습니다"),
    ])

    msgs = {r.message: r.levelno for r in records if "[필수 파일]" in r.message}
    summary = next(m for m in msgs if "문제 2건" in m)
    assert "1/3 정상" in summary
    assert msgs[summary] == logging.WARNING

    missing_line = next(m for m in msgs if "GptSoVits" in m and "누락" in m)
    assert "다운로드하세요" in missing_line
    assert msgs[missing_line] == logging.WARNING

    damaged_line = next(m for m in msgs if "llama.cpp" in m and "손상 의심" in m)
    assert "아카이브가 열리지 않습니다" in damaged_line
    assert "다시 다운로드하면 복구" in damaged_line
    assert msgs[damaged_line] == logging.ERROR


def test_skipped_with_detail_logs_warning(monkeypatch, caplog):
    """리눅스에서 시스템 ffmpeg 부재 안내 — skipped는 요약 분모에서 제외."""
    records = _run(monkeypatch, caplog, [
        CheckResult("Emotion", "감정분석 모델", "ok"),
        CheckResult("Ffmpeg", "FFmpeg", "skipped",
                    "시스템 ffmpeg 없음 — sudo apt install ffmpeg 로 설치하세요"),
    ])

    msgs = {r.message: r.levelno for r in records if "[필수 파일]" in r.message}
    assert any("1/1 정상" in m for m in msgs)              # skipped 제외 분모
    hint = next(m for m in msgs if "apt install ffmpeg" in m)
    assert msgs[hint] == logging.WARNING


def test_ok_with_residue_detail_logs_info(monkeypatch, caplog):
    records = _run(monkeypatch, caplog, [
        CheckResult("GptSoVits", "GptSoVits (TTS)", "ok",
                    "이전 다운로드/해제가 중단된 흔적(.part/.tmp)이 있습니다."),
    ])

    residue = next(r for r in records
                   if "중단된 흔적" in r.message and "[필수 파일]" in r.message)
    assert residue.levelno == logging.INFO


def test_check_exception_does_not_propagate(monkeypatch, caplog):
    """점검이 어떤 예외를 던져도 기동(호출부)으로 전파되지 않는다."""
    monkeypatch.setattr(sc, "build_essential_registry", lambda: [])

    def _boom(items):
        raise RuntimeError("check exploded")
    monkeypatch.setattr(sc, "check_essential_files", _boom)
    caplog.set_level(logging.INFO, logger=LOGGER)

    sc.SystemController._log_essential_check(SimpleNamespace())  # 예외 없이 반환해야 함

    assert any("기동 점검 실패" in r.message for r in caplog.records)
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_startup_check_logging.py -v`
Expected: FAIL — `AttributeError: ... has no attribute 'check_essential_files'` (또는 `_log_essential_check` 부재)

- [ ] **Step 3: 구현**

`Ui/system_controller.py` 수정.

(a) import 블록에 추가 (`from Core.sql import MySQLManager` 아래):

```python
from Core.essential_check import check_essential_files
```

(b) `__init__`의 `self._init_download_controller()` 호출(97행 부근) 다음에:

```python
        # 8. 기동 시 필수 파일 점검 (누락/손상을 로그창에 안내)
        self._log_essential_check()
```

(c) `_init_download_controller` 메서드 뒤에 추가:

```python
    def _log_essential_check(self):
        """기동 시 필수 파일 상태를 점검해 로그창에 알린다. 실패해도 기동은 계속."""
        if not _HAS_REG:
            return
        try:
            results = check_essential_files(build_essential_registry())

            checked = [r for r in results if r.status != "skipped"]
            ok_count = sum(1 for r in checked if r.status == "ok")
            problems = [r for r in checked if r.status in ("missing", "damaged")]

            if not problems:
                logger.info(f"[필수 파일] 점검: {ok_count}/{len(checked)} 정상")
            else:
                logger.warning(
                    f"[필수 파일] 점검: {ok_count}/{len(checked)} 정상 — 문제 {len(problems)}건")
                for r in problems:
                    if r.status == "missing":
                        logger.warning(
                            f"[필수 파일] {r.label}: 누락 — "
                            f"라이브러리 탭 → 필수 파일에서 다운로드하세요.")
                    else:
                        logger.error(
                            f"[필수 파일] {r.label}: 손상 의심 ({r.detail}) — "
                            f"필수 파일 탭에서 다시 다운로드하면 복구됩니다.")

            # 부가 안내: 비활성 항목의 경고(리눅스 ffmpeg 부재), 정상 항목의 잔재 알림
            for r in results:
                if r.status == "skipped" and r.detail:
                    logger.warning(f"[필수 파일] {r.label}: {r.detail}")
                elif r.status == "ok" and r.detail:
                    logger.info(f"[필수 파일] {r.label}: {r.detail}")

        except Exception:
            logger.exception("[필수 파일] 기동 점검 실패 (기동은 계속합니다)")
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_startup_check_logging.py -v`
Expected: 전부 PASS (5개)

전체 회귀: `python -m pytest tests/ -q` → 전부 PASS (304 + 5 = 309개)

- [ ] **Step 5: 커밋**

```bash
git add Ui/system_controller.py tests/test_startup_check_logging.py
git commit -m "feat: 기동 시 필수 파일 점검을 로그창에 표시 — 요약 1줄 + 문제 상세, 기동 무차단

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: 마무리 검증

- [ ] **Step 1: 전체 테스트 최종 실행**

Run: `python -m pytest tests/ -q`
Expected: 309개 전부 PASS

- [ ] **Step 2: 수동 확인 안내 (자동화 대상 아님)**

구현 완료 보고 시 명시:
- 앱 실행 → 로그창(System)에 `[필수 파일] 점검: 5/5 정상` 표시 확인 (현재 머신은 전부 설치됨)
- `Lib/Search`의 `tokenizer.json`을 임시로 옮긴 뒤 재실행 → "손상 의심" ERROR(빨간색) 표시 확인 후 원복
- `Lib/GptSoVits` 폴더명을 임시 변경 후 재실행 → "누락" WARNING(주황색) 확인 후 원복
