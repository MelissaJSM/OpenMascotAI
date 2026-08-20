# 필수 파일 탭 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 라이브러리 탭의 TTS/Etc 탭을 "필수 파일" 탭으로 재구성하고, llama.cpp(OS 자동감지)·GptSoVits·감정분석·검색분류 4종을 `Lib/` 로드 경로와 정합하게 다운로드(+일괄 다운로드)할 수 있게 한다.

**Architecture:** 기존 패턴(레지스트리 → `DownloadController` → 태스크)을 유지한다. `Ui/model_registrys.py`에 `EssentialItem` 레지스트리를 추가하고, 직접 URL 아카이브용 `ArchiveDownloadTask`를 새 파일로 격리한다. HF 리포 항목(Emotion/Router)은 기존 `DownloadTask`를 재사용한다. `.ui`는 Etc 탭(tab_5)을 "필수 파일"로 개명해 첫 탭으로 옮기고 TTS 탭(tab_6)을 삭제한다.

**Tech Stack:** PyQt5(uic 로드 방식), requests 스트리밍, zipfile, pytest(+기존 QApplication 픽스처 관례)

**스펙:** `docs/superpowers/specs/2026-07-30-essential-files-tab-design.md`

**주의(리포 특성):** 이 리포는 홈 디렉터리가 루트라 git 명령이 느릴 수 있다(2분 타임아웃 주의 — 타임아웃이 떠도 커밋은 성공했을 수 있으니 `git log --oneline -1`로 확인). `git add`는 반드시 상대 경로 사용.

**테스트 실행:** 리포 루트(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `python -m pytest tests/<파일> -v`.

---

### Task 1: `binaries.py` BUILD를 b10186으로 갱신

**Files:**
- Modify: `Core/LlamaCpp/binaries.py:1-22`
- Test: `tests/test_llamacpp_binaries.py` (기존 테스트가 상수 파생이라 그대로 통과해야 함)

- [ ] **Step 1: BUILD 상수와 주석 갱신**

`Core/LlamaCpp/binaries.py`의 모듈 docstring과 상수를 수정한다:

```python
"""OS별 프리빌드 llama.cpp(Vulkan) 아카이브를 해제하고 llama-server 경로를 제공한다.

아카이브 2종은 라이브러리 탭 "필수 파일"에서 받거나 직접 받아 Lib/LlamaCpp/에 둔다
(수백 MB — gitignore 대상).
  - Windows: llama-b10186-bin-win-vulkan-x64.zip  (압축 루트에 exe/dll이 평평)
  - Ubuntu : llama-b10186-bin-ubuntu-vulkan-x64.tar.gz  (최상위 llama-b10186/ 폴더 포함)
해제 폴더명에 빌드 번호가 들어가므로, 아카이브를 새 빌드로 교체하면 새 폴더에
자동으로 다시 해제된다.
"""
```

```python
BUILD = "b10186"
```

(`WIN_ARCHIVE`/`LINUX_ARCHIVE`/`WIN_BIN_DIR`/`LINUX_BIN_DIR`는 `BUILD`에서 파생되므로 그대로 둔다.)

- [ ] **Step 2: 기존 binaries 테스트가 여전히 통과하는지 확인**

Run: `python -m pytest tests/test_llamacpp_binaries.py -v`
Expected: 전부 PASS (테스트는 `binaries.WIN_ARCHIVE` 등 상수를 참조하고, tar 최상위 폴더명은 이름 무관 스트립이므로 영향 없음)

- [ ] **Step 3: 커밋**

```bash
git add Core/LlamaCpp/binaries.py
git commit -m "chore: llama.cpp 프리빌드 BUILD b10173 → b10186 (다운로드 링크와 일치)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

(리포 루트가 홈 디렉터리이므로 `git add`는 반드시 cwd(`Lucia_backup`) 기준 상대 경로로. 이하 모든 커밋 동일.)

---

### Task 2: 필수 파일 레지스트리 (`EssentialItem` + `build_essential_registry`)

**Files:**
- Modify: `Ui/model_registrys.py`
- Test: `tests/test_model_registrys.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_model_registrys.py`에서 구식이 된 두 테스트 `test_router_download_entry_exists`, `test_unuploaded_models_have_empty_repo`를 **삭제**하고, 아래 테스트들을 추가한다:

```python
import os

from Core.LlamaCpp import binaries
import Core.server_config as server_config
from Ui.model_registrys import build_default_registry, build_essential_registry


def test_emotion_router_moved_out_of_model_registry():
    """Emotion/Router는 필수 파일 레지스트리로 이관 — LLM 레지스트리에서 제거됨
    (이중 바인딩 방지)."""
    registry = build_default_registry()
    assert "Emotion" not in registry.items
    assert "Router" not in registry.items


def test_essential_registry_has_four_items_in_order():
    items = build_essential_registry(system="Windows")
    assert [i.key for i in items] == ["LlamaCpp", "GptSoVits", "Emotion", "Router"]


def test_llamacpp_url_derived_from_binaries_constants():
    """llama.cpp URL을 하드코딩하면 BUILD 갱신 시 다운로드 파일명과 기동 코드가
    찾는 파일명이 어긋난다 — 반드시 binaries.py 상수에서 파생해야 한다."""
    win = next(i for i in build_essential_registry(system="Windows") if i.key == "LlamaCpp")
    linux = next(i for i in build_essential_registry(system="Linux") if i.key == "LlamaCpp")
    base = f"https://github.com/ggml-org/llama.cpp/releases/download/{binaries.BUILD}"
    assert win.source == f"{base}/{binaries.WIN_ARCHIVE}"
    assert linux.source == f"{base}/{binaries.LINUX_ARCHIVE}"
    assert win.kind == "direct_archive"
    assert win.save_dir == os.path.join(server_config.LIB_DIR, "LlamaCpp")
    assert win.extract_dir == ""  # 해제는 기동 시 binaries.py 담당


def test_gptsovits_item_downloads_zip_and_extracts_to_lib():
    item = next(i for i in build_essential_registry(system="Windows") if i.key == "GptSoVits")
    assert item.kind == "direct_archive"
    assert item.source == ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                           "/releases/download/gptsovits/GptSoVits.zip")
    assert item.save_dir == server_config.LIB_DIR          # zip은 Lib/GptSoVits.zip
    assert item.extract_dir == os.path.join(server_config.LIB_DIR, "GptSoVits")


def test_hf_items_use_server_load_paths():
    """Emotion/Router 저장 경로는 서버 로드 경로 상수와 항상 정합해야 한다."""
    items = {i.key: i for i in build_essential_registry(system="Windows")}
    assert items["Emotion"].kind == "hf_repo"
    assert items["Emotion"].source == "MelissaJ/koelectra-emotion-7-emotion-base-onnx"
    assert items["Emotion"].save_dir == server_config.EMOTION.LOCATION_EMOTION
    assert items["Router"].kind == "hf_repo"
    assert items["Router"].source == "MelissaJ/koelectra-search-7-base-onnx"
    assert items["Router"].save_dir == server_config.FILTER.LOCATION_ROUTER
```

기존 파일 상단 import(`from Ui.model_registrys import build_default_registry`)는 위 통합 import로 교체한다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_model_registrys.py -v`
Expected: FAIL — `ImportError: cannot import name 'build_essential_registry'`

- [ ] **Step 3: 구현**

`Ui/model_registrys.py`에서 `items += ["Emotion", "Router"]` 줄과 그 아래 미업로드 주석(42-43행)을 삭제하고, 파일 끝에 추가한다:

```python
import os
import platform
from typing import Optional

import Core.server_config as server_config
from Core.LlamaCpp import binaries

# 필수 파일 다운로드 소스 (라이브러리 탭 "필수 파일")
_LLAMA_RELEASE_BASE = "https://github.com/ggml-org/llama.cpp/releases/download"
GPTSOVITS_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                 "/releases/download/gptsovits/GptSoVits.zip")
EMOTION_REPO = "MelissaJ/koelectra-emotion-7-emotion-base-onnx"
ROUTER_REPO = "MelissaJ/koelectra-search-7-base-onnx"


@dataclass(frozen=True)
class EssentialItem:
    key: str            # 위젯 접두어 (<key>DownloadButton 등)
    kind: str           # "hf_repo" | "direct_archive"
    source: str         # HF 리포 ID 또는 직접 다운로드 URL
    save_dir: str       # direct_archive: 아카이브가 놓일 폴더 / hf_repo: 모델 폴더
    extract_dir: str = ""  # 지정 시 다운로드 후 이 폴더로 해제하고 아카이브 삭제


def build_essential_registry(system: Optional[str] = None) -> List[EssentialItem]:
    """현재 OS에 맞는 필수 파일 4종을 돌려준다.

    llama.cpp URL은 binaries.py의 BUILD/아카이브명 상수에서 조립해, 받은 파일명과
    기동 시 binaries.resolve_server_binary()가 찾는 파일명이 항상 일치한다.
    """
    system = system or platform.system()
    archive = binaries.WIN_ARCHIVE if system == "Windows" else binaries.LINUX_ARCHIVE
    lib = server_config.LIB_DIR
    return [
        EssentialItem(
            key="LlamaCpp", kind="direct_archive",
            source=f"{_LLAMA_RELEASE_BASE}/{binaries.BUILD}/{archive}",
            save_dir=os.path.join(lib, "LlamaCpp"),
        ),
        EssentialItem(
            key="GptSoVits", kind="direct_archive",
            source=GPTSOVITS_URL,
            save_dir=lib,
            extract_dir=os.path.join(lib, "GptSoVits"),
        ),
        EssentialItem(
            key="Emotion", kind="hf_repo", source=EMOTION_REPO,
            save_dir=server_config.EMOTION.LOCATION_EMOTION,
        ),
        EssentialItem(
            key="Router", kind="hf_repo", source=ROUTER_REPO,
            save_dir=server_config.FILTER.LOCATION_ROUTER,
        ),
    ]
```

(import 3줄은 파일 상단 기존 import 블록에 합친다. `dataclass`/`List`는 이미 import되어 있다.)

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_model_registrys.py tests/test_download_task.py -v`
Expected: 전부 PASS (`test_download_task`는 Emotion/Router 키의 경로 분기를 검증하는데, 분기 코드는 그대로이므로 영향 없음)

- [ ] **Step 5: 커밋**

```bash
git add Ui/model_registrys.py tests/test_model_registrys.py
git commit -m "feat: 필수 파일 레지스트리 추가 — llama.cpp URL은 binaries 상수 파생, Emotion/Router 이관

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: `ArchiveDownloadTask` — 직접 URL 다운로드 (해제 없이)

**Files:**
- Create: `Ui/archive_download_task.py`
- Create: `tests/test_archive_download_task.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_archive_download_task.py` 신규 작성:

```python
# Ui/archive_download_task.py 커버: 직접 URL 아카이브 다운로드/스킵/취소/해제.
# 실제 네트워크 대신 requests.get을 가짜 스트리밍 응답으로 대체해 검증한다.
import os
import sys

import pytest
from PyQt5.QtWidgets import QApplication, QLabel, QProgressBar, QPushButton

import Ui.archive_download_task as adt_module
from Ui.archive_download_task import ArchiveDownloadTask


@pytest.fixture(scope="module")
def qapp():
    return QApplication.instance() or QApplication(sys.argv[:1])


class _FakeResponse:
    """Content-Length 헤더와 청크 스트리밍을 흉내내는 가짜 requests 응답."""

    def __init__(self, data: bytes, on_first_chunk=None):
        self._data = data
        self._on_first_chunk = on_first_chunk
        self.headers = {"Content-Length": str(len(data))}
        self.closed = False

    def raise_for_status(self):
        pass

    def iter_content(self, chunk_size):
        for i in range(0, len(self._data), chunk_size):
            if i == 0 and self._on_first_chunk:
                self._on_first_chunk()
            yield self._data[i:i + chunk_size]

    def close(self):
        self.closed = True


def _make_task(qapp, url: str, save_dir: str, extract_dir: str = "") -> ArchiveDownloadTask:
    return ArchiveDownloadTask(
        parent=None, url=url, save_dir=save_dir, extract_dir=extract_dir,
        btn_start=QPushButton(), btn_cancel=QPushButton(), bar=QProgressBar(),
        lbl_percent=QLabel(), lbl_speed=QLabel(), lbl_eta=QLabel(), lbl_status=QLabel(),
    )


def test_paths_derived_from_url_basename(qapp, tmp_path):
    task = _make_task(qapp, "https://example.com/dl/some-archive.zip", str(tmp_path))
    assert task.filename == "some-archive.zip"
    assert task.archive_path == os.path.join(str(tmp_path), "some-archive.zip")


def test_downloads_archive_and_removes_part_file(qapp, tmp_path, monkeypatch):
    data = b"x" * 100_000
    monkeypatch.setattr(adt_module.requests, "get",
                        lambda url, stream: _FakeResponse(data))
    task = _make_task(qapp, "https://example.com/a.zip", str(tmp_path))

    task.start()

    assert open(task.archive_path, "rb").read() == data
    assert not os.path.exists(task.archive_path + ".part")
    assert "완료" in task.lbl_status.text()
    assert task.btn_start.isEnabled()


def test_skips_download_when_size_matches(qapp, tmp_path, monkeypatch):
    """이미 완전한 아카이브(크기 일치)가 있으면 본문을 다시 받지 않는다."""
    existing = b"y" * 500
    archive = tmp_path / "a.zip"
    archive.write_bytes(existing)
    # 같은 길이지만 다른 내용 — 스킵되면 기존 내용이 보존된다
    resp = _FakeResponse(b"z" * 500)
    monkeypatch.setattr(adt_module.requests, "get", lambda url, stream: resp)
    task = _make_task(qapp, "https://example.com/a.zip", str(tmp_path))

    task.start()

    assert archive.read_bytes() == existing
    assert resp.closed
    assert "이미" in task.lbl_status.text()


def test_cancel_mid_download_removes_partial_file(qapp, tmp_path, monkeypatch):
    data = b"x" * 100_000
    task_holder = {}
    resp = _FakeResponse(data, on_first_chunk=lambda: task_holder["t"].cancel())
    monkeypatch.setattr(adt_module.requests, "get", lambda url, stream: resp)
    task = _make_task(qapp, "https://example.com/a.zip", str(tmp_path))
    task_holder["t"] = task

    task.start()

    assert not os.path.exists(task.archive_path)
    assert not os.path.exists(task.archive_path + ".part")
    assert "취소" in task.lbl_status.text()
    assert task.btn_start.isEnabled()
    assert not task.btn_cancel.isEnabled()


def test_network_error_shows_error_and_restores_buttons(qapp, tmp_path, monkeypatch):
    def _boom(url, stream):
        raise ConnectionError("no network")
    monkeypatch.setattr(adt_module.requests, "get", _boom)
    task = _make_task(qapp, "https://example.com/a.zip", str(tmp_path))

    task.start()

    assert "에러" in task.lbl_status.text()
    assert task.btn_start.isEnabled()
    assert not task.btn_cancel.isEnabled()
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_archive_download_task.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Ui.archive_download_task'`

- [ ] **Step 3: 구현**

`Ui/archive_download_task.py` 신규 작성 (해제 로직은 Task 4에서 채운다 — 이번 단계에서는 `_extract_and_cleanup`을 호출하는 자리만 만들지 말고, extract_dir 관련 코드는 넣지 않는다):

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/archive_download_task.py
# 직접 URL 아카이브 다운로드 태스크 (필수 파일 탭의 llama.cpp / GptSoVits용).
# <save_dir>/<URL 파일명>으로 받으며, .part에 받은 뒤 완료 시 본 이름으로 바꾼다.
# DownloadTask(허깅페이스 리포용)와 같은 위젯 계약·동기 진행 방식을 따른다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import time

import requests
from PyQt5.QtCore import QCoreApplication, QObject, QTimer

from Ui.utils import human_bytes, human_time


class ArchiveDownloadTask(QObject):
    def __init__(self, parent, url: str, save_dir: str, extract_dir: str,
                 btn_start, btn_cancel, bar, lbl_percent, lbl_speed, lbl_eta, lbl_status):
        super().__init__(parent)

        self.url = url
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.filename = url.rsplit("/", 1)[-1]
        self.archive_path = os.path.join(save_dir, self.filename)

        # UI 위젯 참조
        self.btn_start = btn_start
        self.btn_cancel = btn_cancel
        self.bar = bar
        self.lbl_percent = lbl_percent
        self.lbl_speed = lbl_speed
        self.lbl_eta = lbl_eta
        self.lbl_status = lbl_status

        # 내부 상태 변수
        self.bytes_received = 0
        self.bytes_total = 0
        self.last_bytes = 0
        self.last_time = None
        self.start_time = None
        self._is_cancelled = False
        self._is_running = False

        # 타이머 (0.5초마다 UI 속도 및 ETA 갱신용)
        self.timer = QTimer(self)
        self.timer.setInterval(500)
        self.timer.timeout.connect(self._update_speed_eta)

        self._reset_ui()

        self.btn_start.clicked.connect(self.start)
        self.btn_cancel.clicked.connect(self.cancel)
        self.btn_cancel.setEnabled(False)

    def _reset_ui(self):
        self.bar.setRange(0, 100)
        self.bar.setValue(0)
        self.lbl_percent.setText("")
        self.lbl_speed.setText("")
        self.lbl_eta.setText("")
        self.lbl_status.setText("상태: 대기")

    def start(self):
        """다운로드(+지정 시 해제)를 시작한다. 완료까지 processEvents로 UI를 살린다."""
        if self._is_running:
            return
        self._is_running = True
        self._is_cancelled = False
        self._download()

    def cancel(self):
        self._is_cancelled = True
        self.lbl_status.setText("상태: 취소 중...")

    # ──────────────────────────────────────────────────────────────
    # 내부 구현
    # ──────────────────────────────────────────────────────────────
    def _download(self):
        self.btn_start.setEnabled(False)
        self.btn_cancel.setEnabled(True)
        self.lbl_status.setText("상태: 연결 중...")
        QCoreApplication.processEvents()

        part_path = self.archive_path + ".part"
        try:
            response = requests.get(self.url, stream=True)
            response.raise_for_status()
            self.bytes_total = int(response.headers.get("Content-Length", 0))

            # 이미 완전한 아카이브(크기 일치)가 있으면 본문 수신 생략
            if (os.path.isfile(self.archive_path) and self.bytes_total > 0
                    and os.path.getsize(self.archive_path) == self.bytes_total):
                response.close()
                self.bar.setValue(100)
                self.lbl_status.setText("상태: 이미 다운로드됨")
                return

            os.makedirs(self.save_dir, exist_ok=True)
            self.bytes_received = 0
            self.start_time = time.monotonic()
            self.last_time = self.start_time
            self.last_bytes = 0
            self.timer.start()

            with open(part_path, "wb") as f:
                for chunk in response.iter_content(chunk_size=32768):
                    if self._is_cancelled:
                        raise InterruptedError("사용자에 의해 취소됨")
                    if chunk:
                        f.write(chunk)
                        self.bytes_received += len(chunk)
                        self._on_progress(self.bytes_received, self.bytes_total)
                        QCoreApplication.processEvents()

            self.timer.stop()
            os.replace(part_path, self.archive_path)
            self.lbl_status.setText("상태: 다운로드 완료!")
            self.lbl_speed.setText("속도: -")
            self.lbl_eta.setText("")
            self.bar.setValue(100)

        except InterruptedError:
            self.timer.stop()
            for path in (part_path, self.archive_path):
                if os.path.exists(path):
                    os.remove(path)
            self._reset_ui()
            self.lbl_status.setText("상태: 취소됨")

        except Exception as e:
            self.timer.stop()
            self.lbl_status.setText(f"상태: 에러 ({type(e).__name__})")

        finally:
            self.btn_start.setEnabled(True)
            self.btn_cancel.setEnabled(False)
            self._is_running = False

    def _on_progress(self, recvd, total):
        if total > 0:
            pct = int((recvd / total) * 100)
            self.bar.setValue(pct)
            self.lbl_percent.setText(f"진행률: {pct:d}% ({human_bytes(recvd)} / {human_bytes(total)})")

    def _update_speed_eta(self):
        """타이머로 0.5초마다 속도/남은시간 갱신 (DownloadTask와 동일 방식)."""
        now = time.monotonic()
        if self.last_time is None or self.start_time is None:
            self.last_time = now
            self.last_bytes = self.bytes_received
            return

        dt = now - self.last_time
        if dt > 0.1:
            delta = self.bytes_received - self.last_bytes
            speed_bps = max(0, delta / dt)
            self.lbl_speed.setText(f"속도: {human_bytes(speed_bps)}/s")

            if self.bytes_total > 0 and speed_bps > 0:
                remain = self.bytes_total - self.bytes_received
                self.lbl_eta.setText(f"남은시간: {human_time(remain / speed_bps)}" if remain > 0 else "")
            else:
                self.lbl_eta.setText("")

            self.last_time = now
            self.last_bytes = self.bytes_received
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_archive_download_task.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/archive_download_task.py tests/test_archive_download_task.py
git commit -m "feat: 직접 URL 아카이브 다운로드 태스크 — 스트리밍/크기 일치 스킵/취소 정리

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: `ArchiveDownloadTask` — 원자적 해제 + zip 삭제 (GptSoVits)

**Files:**
- Modify: `Ui/archive_download_task.py`
- Test: `tests/test_archive_download_task.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_archive_download_task.py`에 추가:

```python
import io
import zipfile


def _zip_bytes(entries: dict) -> bytes:
    """{경로: 내용} 딕셔너리로 인메모리 zip을 만든다 (GptSoVits.zip처럼 루트 평평)."""
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        for name, content in entries.items():
            zf.writestr(name, content)
    return buf.getvalue()


def test_extracts_zip_atomically_and_deletes_archive(qapp, tmp_path, monkeypatch):
    data = _zip_bytes({"api_v2.py": "print('tts')", "GPT_SoVITS/model.onnx": "onnx"})
    monkeypatch.setattr(adt_module.requests, "get",
                        lambda url, stream: _FakeResponse(data))
    extract_dir = str(tmp_path / "GptSoVits")
    task = _make_task(qapp, "https://example.com/GptSoVits.zip", str(tmp_path),
                      extract_dir=extract_dir)

    task.start()

    assert os.path.isfile(os.path.join(extract_dir, "api_v2.py"))
    assert os.path.isfile(os.path.join(extract_dir, "GPT_SoVITS", "model.onnx"))
    assert not os.path.exists(task.archive_path)            # zip 삭제됨
    assert not os.path.exists(extract_dir + ".tmp")         # 임시 폴더 정리됨
    assert "완료" in task.lbl_status.text()


def test_installed_extract_dir_skips_network_entirely(qapp, tmp_path, monkeypatch):
    """해제 폴더에 내용이 있으면(=설치됨) 네트워크 접근 없이 완료 처리한다."""
    extract_dir = tmp_path / "GptSoVits"
    extract_dir.mkdir()
    (extract_dir / "api_v2.py").write_text("installed")

    def _fail(url, stream):
        raise AssertionError("설치된 상태에서는 네트워크에 접근하면 안 된다")
    monkeypatch.setattr(adt_module.requests, "get", _fail)
    task = _make_task(qapp, "https://example.com/GptSoVits.zip", str(tmp_path),
                      extract_dir=str(extract_dir))

    task.start()

    assert "이미 설치됨" in task.lbl_status.text()
    assert task.btn_start.isEnabled()


def test_corrupt_zip_keeps_no_partial_extract_dir(qapp, tmp_path, monkeypatch):
    """깨진 zip이면 에러를 표시하고, 해제 대상 폴더를 만들다 만 상태로 두지 않는다."""
    monkeypatch.setattr(adt_module.requests, "get",
                        lambda url, stream: _FakeResponse(b"not a zip at all"))
    extract_dir = str(tmp_path / "GptSoVits")
    task = _make_task(qapp, "https://example.com/GptSoVits.zip", str(tmp_path),
                      extract_dir=extract_dir)

    task.start()

    assert "에러" in task.lbl_status.text()
    assert not os.path.exists(extract_dir)   # 원자성: tmp에서만 실패
    assert task.btn_start.isEnabled()
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_archive_download_task.py -v`
Expected: 새 테스트 3개 FAIL (해제 로직 부재 — zip이 그대로 남고 extract_dir이 안 생김 / "이미 설치됨" 미구현)

- [ ] **Step 3: 구현**

`Ui/archive_download_task.py`를 수정한다.

(a) import에 `shutil`, `zipfile` 추가:

```python
import os
import shutil
import time
import zipfile
```

(b) `start()`에 설치 완료 스킵을 추가:

```python
    def start(self):
        """다운로드(+지정 시 해제)를 시작한다. 완료까지 processEvents로 UI를 살린다."""
        if self._is_running:
            return
        if self.extract_dir and os.path.isdir(self.extract_dir) and os.listdir(self.extract_dir):
            self.bar.setValue(100)
            self.lbl_status.setText("상태: 이미 설치됨")
            return
        self._is_running = True
        self._is_cancelled = False
        self._download()
```

(c) `_download()`의 정상 완료 분기에서, `os.replace(part_path, self.archive_path)` 다음·"다운로드 완료!" 라벨 설정 전에 해제를 끼워 넣는다 (크기 일치 스킵 분기는 `return`이므로 영향 없음 — 단, 해제형은 zip을 지우니 크기 일치 스킵과 겹칠 일이 없다):

```python
            self.timer.stop()
            os.replace(part_path, self.archive_path)

            if self.extract_dir:
                self._extract_and_cleanup()

            self.lbl_status.setText("상태: 다운로드 완료!")
```

(d) 클래스 끝에 해제 메서드 추가:

```python
    def _extract_and_cleanup(self):
        """binaries.py의 원자적 해제 패턴: tmp에 전부 푼 뒤에만 rename하고 zip을 지운다.

        해제 도중 실패하면 tmp만 남고 extract_dir은 생기지 않으므로,
        "extract_dir에 내용 있음 = 완전한 설치"가 보장된다.
        (zipfile.extract는 절대경로/..(상위 이동) 성분을 자체 정규화한다.)
        """
        tmp_dir = self.extract_dir + ".tmp"
        if os.path.isdir(tmp_dir):
            shutil.rmtree(tmp_dir)
        if os.path.isdir(self.extract_dir):
            shutil.rmtree(self.extract_dir)

        with zipfile.ZipFile(self.archive_path) as zf:
            members = zf.infolist()
            for i, member in enumerate(members):
                zf.extract(member, tmp_dir)
                if i % 20 == 0:
                    self.lbl_status.setText(f"상태: 해제 중... ({i + 1}/{len(members)})")
                    QCoreApplication.processEvents()

        os.rename(tmp_dir, self.extract_dir)
        os.remove(self.archive_path)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_archive_download_task.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/archive_download_task.py tests/test_archive_download_task.py
git commit -m "feat: GptSoVits용 원자적 zip 해제(tmp→rename) + 해제 후 아카이브 삭제

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 5: `.ui` 재구성 — TTS 탭 삭제, Etc → "필수 파일" 첫 탭 + 새 행/일괄 버튼

**Files:**
- Modify: `Ui/untitled.ui`
- Test: `tests/test_ui_layout.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_ui_layout.py`에 추가:

```python
_DL_WIDGET_SUFFIXES = ("DownloadButton", "CancelButton", "ProgressBar",
                       "PercentLabel", "SpeedLabel", "EtaLabel", "StatusLabel")


def test_essential_tab_is_first_in_model_tab_list(main_ui):
    """필수 파일 탭이 모델 다운로드의 첫 탭이어야 한다."""
    assert main_ui.ModelTabList.tabText(0) == "필수 파일"


def test_tts_and_etc_tabs_removed(main_ui):
    titles = [main_ui.ModelTabList.tabText(i) for i in range(main_ui.ModelTabList.count())]
    assert "TTS" not in titles
    assert "Etc" not in titles
    assert not hasattr(main_ui, "TTS1DownloadButton")


def test_essential_tab_has_all_download_rows(main_ui):
    """필수 파일 4종 각각에 다운로드 위젯 7종 세트가 있어야 바인딩 규약이 성립한다."""
    for key in ("LlamaCpp", "GptSoVits", "Emotion", "Router"):
        for suffix in _DL_WIDGET_SUFFIXES:
            assert hasattr(main_ui, key + suffix), f"{key}{suffix} 누락"


def test_essential_tab_has_batch_download_button(main_ui):
    assert hasattr(main_ui, "EssentialAllDownloadButton")
    assert hasattr(main_ui, "LlamaCppDownloadGroupBox")  # 바인딩 시 title에 아카이브명 표시
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_ui_layout.py -v -k "essential or tts_and_etc"`
Expected: 새 테스트 4개 FAIL (탭 제목 "필수 파일" 없음, TTS/Etc 존재, LlamaCpp* 위젯 없음)

- [ ] **Step 3: `.ui` XML 편집**

`Ui/untitled.ui`를 다음 순서로 편집한다 (행 번호는 편집 전 기준 — 각 편집 후 어긋나므로 반드시 문자열 앵커로 찾을 것):

**(3-1) TTS 탭 전체 삭제** — `<widget class="QWidget" name="tab_6">`(15021행 부근, `<string>TTS</string>` 제목 포함)부터 그 짝이 되는 `</widget>`(15289행 부근, 바로 뒤에 `<widget class="QWidget" name="tab_5">`가 오는 지점)까지 통째로 삭제한다. 이 블록에는 `Phi4StackedWidget_2`, `TTS1*` 위젯 7종, `groupBox_37/38/42`, `label_5`("TTS = 3.0Gb")가 들어 있다.

**(3-2) Etc 탭(tab_5)을 "필수 파일"로 개명** — `<string>Etc</string>`(ModelTabList 내부의 것)을 `<string>필수 파일</string>`로 바꾼다.

**(3-3) tab_5 블록을 첫 탭으로 이동** — `<widget class="QWidget" name="tab_5">`부터 짝 `</widget>`(그 뒤가 ModelTabList의 닫는 `</widget>`인 지점)까지 잘라서, `<widget class="QWidget" name="tab_7">`(제목 Gemma3_Hiyori) 바로 앞에 붙여 넣는다.

**(3-4) 일괄 다운로드 버튼 + 새 행 2개 삽입** — tab_5의 `<layout class="QVBoxLayout" name="etcTabLayout">` 여는 태그 바로 뒤(`<item><widget class="QGroupBox" name="groupBox_41">` 앞)에 아래 XML을 삽입한다:

```xml
<item>
<widget class="QPushButton" name="EssentialAllDownloadButton">
 <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
 <property name="toolTip">
  <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;필수 파일 4종을 위에서부터 순서대로 한 번에 다운로드합니다.&lt;/p&gt;&lt;p&gt;이미 받은 항목은 건너뜁니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
 </property>
 <property name="text">
  <string>일괄 다운로드 (필수 파일 전체)</string>
 </property>
</widget>
</item>

<item>
<widget class="QGroupBox" name="LlamaCppDownloadGroupBox">
 <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
 <property name="title">
  <string>llama.cpp (Vulkan)</string>
 </property>
 <layout class="QGridLayout" name="llamacppDownloadGridLayout"><item row="1" column="0" colspan="3">
<widget class="QProgressBar" name="LlamaCppProgressBar">
  <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;llama.cpp 다운로드의 진행상황을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="value">
   <number>0</number>
  </property>
  <property name="textVisible">
   <bool>false</bool>
  </property>
 </widget>
</item>

 <item row="1" column="4">
<widget class="QPushButton" name="LlamaCppCancelButton">
  <property name="sizePolicy">
<sizepolicy hsizetype="Fixed" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;llama.cpp 다운로드를 취소 합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>취소</string>
  </property>
 </widget>
</item>

 <item row="0" column="1">
<widget class="QLabel" name="LlamaCppSpeedLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;llama.cpp 다운로드의 속도를 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>속도: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="0" column="0">
<widget class="QLabel" name="LlamaCppPercentLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;llama.cpp 다운로드의 진행률을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>진행률: 0%</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="0" column="2">
<widget class="QLabel" name="LlamaCppEtaLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;llama.cpp 다운로드의 남은시간을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>남은시간: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="0" column="3" colspan="2">
<widget class="QLabel" name="LlamaCppStatusLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;llama.cpp 다운로드의 현재상황을 보여줍니다.&lt;/p&gt;&lt;p&gt;받은 아카이브는 서버 기동 시 자동으로 해제됩니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>대기중</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="1" column="3">
<widget class="QPushButton" name="LlamaCppDownloadButton">
  <property name="sizePolicy">
<sizepolicy hsizetype="Fixed" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;현재 OS에 맞는 llama.cpp(Vulkan) 프리빌드를 다운로드 합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>다운로드</string>
  </property>
 </widget>
</item>

 </layout>
</widget>
</item>

<item>
<widget class="QGroupBox" name="GptSoVitsDownloadGroupBox">
 <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
 <property name="title">
  <string>GptSoVits (TTS 구동/모델)</string>
 </property>
 <layout class="QGridLayout" name="gptsovitsDownloadGridLayout"><item row="1" column="0" colspan="3">
<widget class="QProgressBar" name="GptSoVitsProgressBar">
  <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 다운로드의 진행상황을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="value">
   <number>0</number>
  </property>
  <property name="textVisible">
   <bool>false</bool>
  </property>
 </widget>
</item>

 <item row="1" column="4">
<widget class="QPushButton" name="GptSoVitsCancelButton">
  <property name="sizePolicy">
<sizepolicy hsizetype="Fixed" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 다운로드를 취소 합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>취소</string>
  </property>
 </widget>
</item>

 <item row="0" column="1">
<widget class="QLabel" name="GptSoVitsSpeedLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 다운로드의 속도를 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>속도: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="0" column="0">
<widget class="QLabel" name="GptSoVitsPercentLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 다운로드의 진행률을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>진행률: 0%</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="0" column="2">
<widget class="QLabel" name="GptSoVitsEtaLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 다운로드의 남은시간을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>남은시간: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="0" column="3" colspan="2">
<widget class="QLabel" name="GptSoVitsStatusLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 다운로드의 현재상황을 보여줍니다.&lt;/p&gt;&lt;p&gt;다운로드 후 Lib/GptSoVits로 자동 해제되고 zip은 삭제됩니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>대기중</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>

 <item row="1" column="3">
<widget class="QPushButton" name="GptSoVitsDownloadButton">
  <property name="sizePolicy">
<sizepolicy hsizetype="Fixed" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GptSoVits 구동 파일과 모델(zip)을 다운로드 합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>다운로드</string>
  </property>
 </widget>
</item>

 </layout>
</widget>
</item>
```

**(3-5) 그룹박스 툴팁 갱신** — `groupBox_2`의 toolTip 문자열(현재 "…TTS: 음성 재생 모델…Etc: 감정분석 모델…")을 다음으로 교체:

```xml
<string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델을 다운로드합니다&lt;/p&gt;&lt;p&gt;필수 파일: llama.cpp·GptSoVits·감정분석·검색분류 (구동 필수)&lt;/p&gt;&lt;p&gt;Hiyori: 사전에 히요리 컨셉이 합쳐진 모델(강력한 컨셉)&lt;/p&gt;&lt;p&gt;Origin: 순수 모델(자유로운 컨셉 가능)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
```

- [ ] **Step 4: 통과 확인 (전체 UI 로드 회귀 포함)**

Run: `python -m pytest tests/test_ui_layout.py -v`
Expected: 전부 PASS (`main_ui` 픽스처가 uic.loadUi로 전체 파일을 파싱하므로 XML 구조가 깨졌으면 여기서 모듈 단위로 터진다)

- [ ] **Step 5: 커밋**

```bash
git add Ui/untitled.ui tests/test_ui_layout.py
git commit -m "feat: 모델 다운로드 탭 재구성 — TTS/Etc 제거, '필수 파일' 첫 탭 신설(4행+일괄 버튼)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 6: `DownloadController` 필수 항목 바인딩 + 일괄 다운로드 + 배선

**Files:**
- Modify: `Ui/download_controller.py`
- Modify: `Ui/system_controller.py:213-238`
- Create: `tests/test_download_controller_essentials.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_download_controller_essentials.py` 신규 작성:

```python
# Ui/download_controller.py 필수 파일 바인딩 커버:
# kind별 태스크 매핑, llama.cpp 그룹박스 title 갱신, 일괄 다운로드 순차 실행.
import sys

import pytest
from PyQt5.QtWidgets import (QApplication, QDialog, QGroupBox, QLabel,
                             QProgressBar, QPushButton)

from Ui.archive_download_task import ArchiveDownloadTask
from Ui.download_controller import DownloadController
from Ui.download_task import DownloadTask
from Ui.model_registrys import EssentialItem, ModelRegistry

_SUFFIXES = ("DownloadButton", "CancelButton", "ProgressBar",
             "PercentLabel", "SpeedLabel", "EtaLabel", "StatusLabel")


@pytest.fixture(scope="module")
def qapp():
    return QApplication.instance() or QApplication(sys.argv[:1])


def _make_root(qapp, keys) -> QDialog:
    """<key>별 다운로드 위젯 7종 + 일괄 버튼 + llama.cpp 그룹박스를 가진 가짜 루트."""
    root = QDialog()
    for key in keys:
        for suffix in _SUFFIXES:
            cls = {"DownloadButton": QPushButton, "CancelButton": QPushButton,
                   "ProgressBar": QProgressBar}.get(suffix, QLabel)
            setattr(root, key + suffix, cls(root))
    root.EssentialAllDownloadButton = QPushButton(root)
    root.LlamaCppDownloadGroupBox = QGroupBox(root)
    return root


def _essentials(tmp_path):
    return [
        EssentialItem(key="LlamaCpp", kind="direct_archive",
                      source="https://example.com/llama-b10186-bin-win-vulkan-x64.zip",
                      save_dir=str(tmp_path / "Lib" / "LlamaCpp")),
        EssentialItem(key="GptSoVits", kind="direct_archive",
                      source="https://example.com/GptSoVits.zip",
                      save_dir=str(tmp_path / "Lib"),
                      extract_dir=str(tmp_path / "Lib" / "GptSoVits")),
        EssentialItem(key="Emotion", kind="hf_repo", source="org/emotion",
                      save_dir=str(tmp_path / "Lib" / "Emotion")),
        EssentialItem(key="Router", kind="hf_repo", source="org/router",
                      save_dir=str(tmp_path / "Lib" / "Search")),
    ]


def _make_controller(qapp, tmp_path):
    root = _make_root(qapp, ["LlamaCpp", "GptSoVits", "Emotion", "Router"])
    empty = ModelRegistry(items=[], url_map={})
    ctrl = DownloadController(root=root, save_dir=str(tmp_path / "Models"),
                              registry=empty, essential_items=_essentials(tmp_path))
    return root, ctrl


def test_essential_kinds_map_to_task_classes(qapp, tmp_path):
    _, ctrl = _make_controller(qapp, tmp_path)
    assert isinstance(ctrl.essential_tasks["LlamaCpp"], ArchiveDownloadTask)
    assert isinstance(ctrl.essential_tasks["GptSoVits"], ArchiveDownloadTask)
    assert isinstance(ctrl.essential_tasks["Emotion"], DownloadTask)
    assert isinstance(ctrl.essential_tasks["Router"], DownloadTask)


def test_hf_essential_task_gets_repo_id(qapp, tmp_path):
    _, ctrl = _make_controller(qapp, tmp_path)
    assert ctrl.essential_tasks["Emotion"].repo_id == "org/emotion"
    assert ctrl.essential_tasks["Router"].repo_id == "org/router"


def test_llamacpp_groupbox_title_shows_archive_name(qapp, tmp_path):
    """어느 OS용을 받는지 UI에서 보여야 한다 — 그룹박스 title에 아카이브 파일명."""
    root, _ = _make_controller(qapp, tmp_path)
    assert "llama-b10186-bin-win-vulkan-x64.zip" in root.LlamaCppDownloadGroupBox.title()


def test_batch_button_starts_all_in_registry_order(qapp, tmp_path, monkeypatch):
    root, ctrl = _make_controller(qapp, tmp_path)
    started = []
    for key, task in ctrl.essential_tasks.items():
        monkeypatch.setattr(task, "start", lambda k=key: started.append(k))

    root.EssentialAllDownloadButton.click()

    assert started == ["LlamaCpp", "GptSoVits", "Emotion", "Router"]
    assert root.EssentialAllDownloadButton.isEnabled()  # 종료 후 복원
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_download_controller_essentials.py -v`
Expected: FAIL — `TypeError: __init__() got an unexpected keyword argument 'essential_items'`

- [ ] **Step 3: `DownloadController` 구현**

`Ui/download_controller.py`를 수정한다.

(a) import 추가:

```python
try:
    from Ui.download_task import DownloadTask
    from Ui.archive_download_task import ArchiveDownloadTask
    _HAS_DL = True
except ImportError:
    _HAS_DL = False
```

(b) `__init__` 시그니처와 본문 끝을 확장:

```python
    def __init__(self, root: QDialog, save_dir: str, registry, essential_items=None):
        ...(기존 코드 그대로)...
        self.tasks = {}
        self.essential_tasks = {}

        self._bind_download_tasks()
        self._bind_essential_tasks(essential_items or [])
        self._bind_batch_button()
```

(c) 클래스에 메서드 추가:

```python
    def _bind_essential_tasks(self, items):
        """필수 파일 항목을 kind에 따라 HF/아카이브 태스크로 바인딩합니다."""
        for item in items:
            widgets = self._get_download_widgets(item.key)
            if not widgets:
                logger.warning(f"[DownloadController] 필수 항목 '{item.key}' 위젯 누락 — 건너뜀")
                continue

            btn_start, btn_cancel, bar, lbl_pct, lbl_spd, lbl_eta, lbl_stat = widgets
            self._unbind_previous_task(item.key, btn_start, btn_cancel)

            try:
                if item.kind == "direct_archive":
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

                setattr(btn_start, "_dl_task", task)
                setattr(btn_cancel, "_dl_task", task)
                self.essential_tasks[item.key] = task

                # llama.cpp 행: 어떤 아카이브를 받는지 그룹박스 title로 노출
                box = getattr(self.w, f"{item.key}DownloadGroupBox", None)
                if box is not None and item.kind == "direct_archive" and item.key == "LlamaCpp":
                    box.setTitle(f"llama.cpp (Vulkan) — {item.source.rsplit('/', 1)[-1]}")

                logger.debug(f"[DownloadController] 필수 '{item.key}' 바인딩 완료")
            except Exception as e:
                logger.exception(f"[DownloadController] 필수 '{item.key}' 바인딩 실패: {e}")

    def _bind_batch_button(self):
        btn = getattr(self.w, "EssentialAllDownloadButton", None)
        if btn is None:
            return
        btn.clicked.connect(self._start_all_essentials)

    def _start_all_essentials(self):
        """필수 파일을 레지스트리 순서대로 내려받습니다.

        각 태스크의 start()는 동기 완료형이라 자연히 순차 진행되고,
        완료/실패는 행별 상태 라벨이 담당하므로 실패해도 다음 항목을 계속한다.
        """
        btn = self.w.EssentialAllDownloadButton
        btn.setEnabled(False)
        try:
            for key, task in self.essential_tasks.items():
                logger.info(f"[DownloadController] 일괄 다운로드: '{key}' 시작")
                task.start()
        finally:
            btn.setEnabled(True)
```

(참고: `essential_tasks`는 삽입 순서를 보존하는 dict이므로 레지스트리 순서 그대로 돈다.)

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_download_controller_essentials.py -v`
Expected: 전부 PASS

- [ ] **Step 5: `system_controller.py` 배선**

`Ui/system_controller.py`의 import를 수정하고:

```python
try:
    from Ui.model_registrys import build_default_registry, build_essential_registry
```

`_init_download_controller`에서 (223행 부근):

```python
                registry = build_default_registry()
                essential_items = build_essential_registry()
```

컨트롤러 생성부(234행 부근)를:

```python
                self._dl = DownloadController(root=self.w, save_dir=save_dir,
                                              registry=registry,
                                              essential_items=essential_items)
                logger.info(f"[DownloadController] 다운로더 초기화 완료 (LLM: {save_dir}, 필수: Lib)")
```

- [ ] **Step 6: 전체 테스트 실행**

Run: `python -m pytest tests/ -v --tb=short`
Expected: 전부 PASS (기존 258개 + 신규 ~20개). 실패 시 원인을 고치기 전에는 커밋하지 않는다.

- [ ] **Step 7: 커밋**

```bash
git add Ui/download_controller.py Ui/system_controller.py tests/test_download_controller_essentials.py
git commit -m "feat: 필수 파일 다운로드 바인딩 + 일괄 다운로드 — kind별 태스크 분기, 순차 실행

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 7: 마무리 검증

- [ ] **Step 1: 전체 테스트 최종 실행**

Run: `python -m pytest tests/ -q`
Expected: 전부 PASS

- [ ] **Step 2: UI 스모크 안내 (수동 — 자동화 대상 아님)**

구현 완료 보고 시 아래 수동 검증 미결 항목을 명시한다:
- 앱 실행 → 라이브러리 탭 → "필수 파일"이 첫 탭인지, llama.cpp 행 제목에 `llama-b10186-bin-win-vulkan-x64.zip`이 보이는지
- 소용량 항목(감정분석/검색분류)부터 실제 다운로드 1회
- GptSoVits 실제 다운로드(1.5GB) 후 `Lib/GptSoVits/api_v2.py` 존재 + zip 삭제 확인
- 일괄 다운로드 1회 (이미 받은 항목 스킵 확인)
- 기존 `Lib/LlamaCpp`의 b10173 아카이브/`bin/` 폴더 정리는 사용자 재량

---

### Task 8 (증보 2026-07-31): ffmpeg 필수 파일 추가 — 윈도우 전용

**Files:**
- Modify: `Ui/model_registrys.py`
- Modify: `Ui/download_controller.py`
- Modify: `Ui/untitled.ui`
- Modify: `README.md`
- Test: `tests/test_model_registrys.py`, `tests/test_download_controller_essentials.py`, `tests/test_ui_layout.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_model_registrys.py` — 순서 테스트를 5키로 갱신하고 ffmpeg 테스트 추가:

```python
def test_essential_registry_has_five_items_in_order():
    items = build_essential_registry(system="Windows")
    assert [i.key for i in items] == ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Router"]


def test_ffmpeg_item_is_windows_only():
    """ffmpeg은 윈도우에서만 다운로드 가능 — 다른 OS에서는 비활성(사유 표시)."""
    win = {i.key: i for i in build_essential_registry(system="Windows")}["Ffmpeg"]
    assert win.enabled
    assert win.kind == "direct_archive"
    assert win.source == ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
                          "/releases/download/ffmpeg/ffmpeg.zip")
    assert win.save_dir == server_config.LIB_DIR              # zip은 Lib/ffmpeg.zip
    assert win.extract_dir == os.path.join(server_config.LIB_DIR, "ffmpeg")

    linux = {i.key: i for i in build_essential_registry(system="Linux")}["Ffmpeg"]
    assert not linux.enabled
    assert "윈도우 전용" in linux.disabled_reason


def test_non_ffmpeg_items_are_always_enabled():
    for system in ("Windows", "Linux"):
        for item in build_essential_registry(system=system):
            if item.key != "Ffmpeg":
                assert item.enabled, f"{item.key} ({system})"
```

(기존 `test_essential_registry_has_four_items_in_order`는 삭제.)

`tests/test_download_controller_essentials.py` — `_make_root` 키에 "Ffmpeg" 추가, `_essentials`에 Ffmpeg 항목 추가(enabled 기본값 True), 일괄 순서 테스트 기대값을 `["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Router"]`로 갱신, 비활성 테스트 추가:

```python
def test_disabled_item_gets_no_task_and_widgets_disabled(qapp, tmp_path):
    """비활성 항목(리눅스의 ffmpeg)은 태스크 미생성 + 버튼 비활성 + 사유 표시."""
    root = _make_root(qapp, ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Router"])
    items = _essentials(tmp_path)
    items[2] = EssentialItem(key="Ffmpeg", kind="direct_archive",
                             source="https://example.com/ffmpeg.zip",
                             save_dir=str(tmp_path / "Lib"),
                             extract_dir=str(tmp_path / "Lib" / "ffmpeg"),
                             enabled=False,
                             disabled_reason="윈도우 전용 (리눅스는 시스템 ffmpeg 사용)")
    empty = ModelRegistry(items=[], url_map={})
    ctrl = DownloadController(root=root, save_dir=str(tmp_path / "Models"),
                              registry=empty, essential_items=items)

    assert "Ffmpeg" not in ctrl.essential_tasks               # 일괄 다운로드 자동 제외
    assert not root.FfmpegDownloadButton.isEnabled()
    assert not root.FfmpegCancelButton.isEnabled()
    assert "윈도우 전용" in root.FfmpegStatusLabel.text()
```

`_essentials`의 Ffmpeg 항목(인덱스 2, GptSoVits 다음):

```python
        EssentialItem(key="Ffmpeg", kind="direct_archive",
                      source="https://example.com/ffmpeg.zip",
                      save_dir=str(tmp_path / "Lib"),
                      extract_dir=str(tmp_path / "Lib" / "ffmpeg")),
```

`tests/test_ui_layout.py` — `test_essential_tab_has_all_download_rows`의 키 튜플에 `"Ffmpeg"` 추가.

- [ ] **Step 2: 실패 확인** — 레지스트리/컨트롤러/레이아웃의 신규·갱신 테스트 FAIL 확인

- [ ] **Step 3: 구현**

(a) `Ui/model_registrys.py`:

```python
FFMPEG_URL = ("https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server"
              "/releases/download/ffmpeg/ffmpeg.zip")
```

`EssentialItem`에 필드 추가:

```python
    enabled: bool = True       # False면 다운로드 불가 — UI는 버튼 비활성 + 사유 표시
    disabled_reason: str = ""  # 비활성 사유 (상태 라벨에 표시)
```

`build_essential_registry`의 GptSoVits 항목 뒤에 삽입 (docstring에 "ffmpeg은 윈도우 전용 — 다른 OS는 enabled=False로 내려가 UI에서 비활성 표시된다" 한 줄 추가):

```python
        EssentialItem(
            key="Ffmpeg", kind="direct_archive",
            source=FFMPEG_URL,
            save_dir=lib,
            extract_dir=os.path.join(lib, "ffmpeg"),
            enabled=(system == "Windows"),
            disabled_reason="" if system == "Windows"
                            else "윈도우 전용 (리눅스는 시스템 ffmpeg 사용)",
        ),
```

(b) `Ui/download_controller.py` `_bind_essential_tasks` — 위젯 언패킹 직후에:

```python
            # 비활성 항목(예: 리눅스의 ffmpeg): 태스크 없이 버튼 잠금 + 사유 표시
            if not item.enabled:
                btn_start.setEnabled(False)
                btn_cancel.setEnabled(False)
                lbl_stat.setText(f"상태: {item.disabled_reason}")
                continue
```

(c) `Ui/untitled.ui`: `GptSoVitsDownloadGroupBox`의 `</item>` 바로 뒤(감정분석 `groupBox_41` item 앞)에 `FfmpegDownloadGroupBox` 행 삽입 — GptSoVits 행과 동일 패턴(그리드 배치·sizePolicy·7위젯: `FfmpegProgressBar/FfmpegCancelButton/FfmpegSpeedLabel/FfmpegPercentLabel/FfmpegEtaLabel/FfmpegStatusLabel/FfmpegDownloadButton`, 레이아웃명 `ffmpegDownloadGridLayout`). 그룹박스 title: `FFmpeg (윈도우 전용 · 오디오 처리)`. 툴팁은 GptSoVits 행 문구를 ffmpeg에 맞게 조정하고, StatusLabel 툴팁에 "리눅스에서는 시스템 ffmpeg를 사용하므로 다운로드가 비활성화됩니다." 문구 포함. `groupBox_2` 툴팁의 필수 파일 나열을 `llama.cpp·GptSoVits·ffmpeg(윈도우)·감정분석·검색분류`로 갱신.

(d) `README.md`: 초기 설정 2번(필수 파일 탭 안내)에 ffmpeg(윈도우 전용) 추가, 프로젝트 구조의 `Lib/ffmpeg` 설명을 "필수 파일 탭에서 다운로드"로 정합화.

- [ ] **Step 4: 통과 확인** — 대상 3개 테스트 파일 + 전체 회귀(`python -m pytest tests/ -q`) 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/model_registrys.py Ui/download_controller.py Ui/untitled.ui README.md tests/test_model_registrys.py tests/test_download_controller_essentials.py tests/test_ui_layout.py
git commit -m "feat: 필수 파일에 ffmpeg 추가 — 윈도우 전용, 리눅스는 비활성 표시·일괄 제외

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
