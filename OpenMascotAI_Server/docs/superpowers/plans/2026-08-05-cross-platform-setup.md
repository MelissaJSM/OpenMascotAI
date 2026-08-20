# 크로스플랫폼 환경 세팅 스크립트 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 윈도우/우분투에서 스크립트 한 번 실행으로 venv 생성 → pip 의존성 설치 → 시스템 의존성 점검+안내까지 끝나는 환경 세팅을 만든다.

**Architecture:** 얇은 OS별 런처(setup.bat/setup.sh)가 Python 3.11~3.13을 찾아 venv를 만들고, 로직 전부는 표준 라이브러리만 쓰는 공통 본체 `scripts/setup_env.py` 한 벌에 둔다. 시스템 의존성은 감지+안내만 한다(설치 안 함). TTS 의존성 목록은 git에서 복원하고 한국어 mecab 백엔드를 `sys_platform` 마커로 분기한다.

**Tech Stack:** Python 표준 라이브러리(socket/ctypes/glob/subprocess), 배치 스크립트, bash, pytest

**스펙:** `docs/superpowers/specs/2026-08-05-cross-platform-setup-design.md`

---

## 리포 주의사항 (모든 태스크 공통)

- 이 프로젝트는 **홈 디렉터리가 git 리포 루트**다. 프로젝트 디렉터리(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `git add ./상대/경로` 형태(선두 `./` 포함)로만 add 한다.
- `git commit`/`git status`가 2~3분 걸릴 수 있다 — Bash 도구 타임아웃을 300000ms로 지정할 것.
- 테스트 실행: 프로젝트 디렉터리에서 `python -m pytest tests/<파일> -v` (pytest.ini가 `pythonpath = .` 설정).

## 파일 구조

| 파일 | 역할 |
|---|---|
| `setup.bat` (신규) | 윈도우 런처: Python 탐색 → venv 생성 → 본체 실행 |
| `setup.sh` (신규) | 우분투 런처: 동일 |
| `scripts/setup_env.py` (신규) | 공통 본체: pip 설치 단계 + 시스템 점검 + 요약. 표준 라이브러리만 |
| `Lib/GptSoVits/requirements_onnx.txt` (복원+수정) | TTS 의존성. mecab 백엔드 플랫폼 분기 |
| `Lib/GptSoVits/README.md` (복원) | git에서 그대로 복원 |
| `tests/test_requirements_onnx.py` (신규) | 플랫폼 마커 정합성 테스트 |
| `tests/test_setup_env.py` (신규) | 본체 점검/설치 함수 테스트 |
| `README.md` (수정) | 설치 방법을 스크립트 중심으로 갱신 |

---

### Task 1: TTS 의존성 목록 복원 + 플랫폼 분기

**Files:**
- Restore: `Lib/GptSoVits/README.md`, `Lib/GptSoVits/requirements_onnx.txt`
- Modify: `Lib/GptSoVits/requirements_onnx.txt` (mecab 분기)
- Test: `tests/test_requirements_onnx.py`

- [ ] **Step 1: 삭제된 두 파일을 git에서 복원**

프로젝트 디렉터리에서:
```bash
git checkout -- ./Lib/GptSoVits/README.md ./Lib/GptSoVits/requirements_onnx.txt
```

- [ ] **Step 2: 실패하는 테스트 작성**

`tests/test_requirements_onnx.py` 생성:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_requirements_onnx.py
# TTS 의존성 목록(Lib/GptSoVits/requirements_onnx.txt)의 플랫폼 분기 정합성.
# 한국어 g2p mecab 백엔드: 윈도우=eunjeon, 리눅스=python-mecab-ko (sys_platform 마커)
# ──────────────────────────────────────────────────────────────────────────────
import pathlib
import re

REQ = (pathlib.Path(__file__).resolve().parents[1]
       / "Lib" / "GptSoVits" / "requirements_onnx.txt")


def _requirement_lines():
    text = REQ.read_text(encoding="utf-8")
    return [ln.strip() for ln in text.splitlines()
            if ln.strip() and not ln.strip().startswith("#")]


def _names():
    return [re.split(r"[ ;<>=#]", ln)[0] for ln in _requirement_lines()]


def test_eunjeon_is_windows_only():
    line = next(ln for ln in _requirement_lines() if ln.startswith("eunjeon"))
    assert 'sys_platform == "win32"' in line


def test_mecab_ko_is_linux_only():
    line = next(ln for ln in _requirement_lines()
                if ln.startswith("python-mecab-ko"))
    assert 'sys_platform == "linux"' in line


def test_both_backends_present():
    names = _names()
    assert "eunjeon" in names
    assert "python-mecab-ko" in names
```

- [ ] **Step 3: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_requirements_onnx.py -v`
Expected: FAIL — `test_eunjeon_is_windows_only`(마커 없음), `test_mecab_ko_is_linux_only`(python-mecab-ko 줄 없음 → StopIteration)

- [ ] **Step 4: requirements_onnx.txt의 eunjeon 줄을 플랫폼 분기로 교체**

기존 줄:
```
eunjeon           # 한국어 g2p의 Windows용 mecab 백엔드
```
아래 두 줄로 교체:
```
eunjeon ; sys_platform == "win32"          # 한국어 g2p의 Windows용 mecab 백엔드
python-mecab-ko ; sys_platform == "linux"  # 한국어 g2p의 Linux용 mecab 백엔드 (mecab 바이너리·사전 동봉 휠)
```
나머지 내용(setuptools<81 포함)은 그대로 둔다.

- [ ] **Step 5: 테스트 통과 확인**

Run: `python -m pytest tests/test_requirements_onnx.py -v`
Expected: PASS 3건

- [ ] **Step 6: 커밋** (타임아웃 300000ms)

```bash
git add ./Lib/GptSoVits/README.md ./Lib/GptSoVits/requirements_onnx.txt ./tests/test_requirements_onnx.py
git commit -m "fix: TTS 의존성 목록 복원 + 한국어 mecab 백엔드 플랫폼 분기

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: setup_env.py 점검 함수 (TDD)

**Files:**
- Create: `scripts/setup_env.py`
- Test: `tests/test_setup_env.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_setup_env.py` 생성:
```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_setup_env.py
# 환경 세팅 본체(scripts/setup_env.py)의 점검/설치 로직 테스트.
# scripts/는 패키지가 아니므로 importlib로 직접 로드한다.
# ──────────────────────────────────────────────────────────────────────────────
import importlib.util
import pathlib
import socket

ROOT = pathlib.Path(__file__).resolve().parents[1]

_spec = importlib.util.spec_from_file_location(
    "setup_env", ROOT / "scripts" / "setup_env.py")
setup_env = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(setup_env)


# ── Python 버전 ──────────────────────────────────────────────
def test_check_python_in_range():
    assert setup_env.check_python((3, 13)).status == setup_env.OK


def test_check_python_out_of_range():
    item = setup_env.check_python((3, 10))
    assert item.status == setup_env.FAIL
    assert "3.11" in item.advice


# ── MySQL 포트 ───────────────────────────────────────────────
def test_check_mysql_open_port():
    srv = socket.socket()
    srv.bind(("127.0.0.1", 0))
    srv.listen(1)
    port = srv.getsockname()[1]
    try:
        assert setup_env.check_mysql(port=port).status == setup_env.OK
    finally:
        srv.close()


def test_check_mysql_closed_port():
    srv = socket.socket()
    srv.bind(("127.0.0.1", 0))
    port = srv.getsockname()[1]
    srv.close()  # 닫힌 포트 확보
    item = setup_env.check_mysql(port=port, timeout=0.2)
    assert item.status == setup_env.WARN
    assert "[필수]" in item.advice


# ── Vulkan ──────────────────────────────────────────────────
def test_check_vulkan_present():
    assert setup_env.check_vulkan(system="Linux", present=True).status == setup_env.OK


def test_check_vulkan_missing_linux():
    item = setup_env.check_vulkan(system="Linux", present=False)
    assert item.status == setup_env.WARN
    assert "libvulkan1" in item.advice


def test_check_vulkan_missing_windows():
    item = setup_env.check_vulkan(system="Windows", present=False)
    assert item.status == setup_env.WARN
    assert "드라이버" in item.advice


# ── ffmpeg / webkit (리눅스 전용) ────────────────────────────
def test_check_ffmpeg_found():
    item = setup_env.check_ffmpeg_linux(which=lambda _: "/usr/bin/ffmpeg")
    assert item.status == setup_env.OK


def test_check_ffmpeg_missing():
    item = setup_env.check_ffmpeg_linux(which=lambda _: None)
    assert item.status == setup_env.WARN
    assert "apt install ffmpeg" in item.advice


def test_check_webkit_missing():
    item = setup_env.check_webkit_linux(call=lambda cmd, **kw: 1)
    assert item.status == setup_env.WARN
    assert "[선택]" in item.advice


def test_check_webkit_ok():
    item = setup_env.check_webkit_linux(call=lambda cmd, **kw: 0)
    assert item.status == setup_env.OK


# ── 필수 파일(관리 UI 다운로드 대상) ─────────────────────────
def test_check_essentials_empty_tree(tmp_path):
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    assert len(items) == 5  # llama.cpp/TTS/ffmpeg/감정/검색
    assert all(it.status == setup_env.INFO for it in items)


def test_check_essentials_linux_has_no_ffmpeg_item(tmp_path):
    items = setup_env.check_essentials(str(tmp_path), system="Linux")
    assert len(items) == 4
    assert not any("FFmpeg" in it.name for it in items)


def test_check_essentials_full_tree(tmp_path):
    lib = tmp_path / "Lib"
    exe = lib / "LlamaCpp" / "bin" / "win-vulkan-b10250" / "llama-server.exe"
    exe.parent.mkdir(parents=True)
    exe.write_text("")
    (lib / "GptSoVits").mkdir()
    (lib / "GptSoVits" / "api_v2.py").write_text("")
    (lib / "ffmpeg").mkdir()
    (lib / "ffmpeg" / "ffmpeg.exe").write_text("")
    for key in ("Emotion", "Search"):
        d = lib / key
        d.mkdir()
        for f in ("model.onnx", "tokenizer.json", "config.json"):
            (d / f).write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    assert all(it.status == setup_env.OK for it in items)


def test_check_essentials_archive_counts_as_installed(tmp_path):
    """해제 전이라도 llama.cpp 아카이브가 있으면 OK (기동 시 자동 해제됨)."""
    d = tmp_path / "Lib" / "LlamaCpp"
    d.mkdir(parents=True)
    (d / "llama-b10250-bin-win-vulkan-x64.zip").write_text("")
    items = setup_env.check_essentials(str(tmp_path), system="Windows")
    llama = next(it for it in items if "llama.cpp" in it.name)
    assert llama.status == setup_env.OK
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_setup_env.py -v`
Expected: 수집 단계 에러 — `scripts/setup_env.py` 파일 없음 (FileNotFoundError)

- [ ] **Step 3: scripts/setup_env.py의 점검 부분 구현**

`scripts/setup_env.py` 생성 (설치 단계·main은 Task 3에서 추가):
```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/setup_env.py
# 크로스플랫폼(윈도우/우분투) 환경 세팅 본체.
# 런처(setup.bat/setup.sh)가 만든 venv의 python으로 실행된다.
# 표준 라이브러리만 사용한다 (pip 패키지 설치 전에 실행되므로).
# 시스템 의존성(MySQL/Vulkan/ffmpeg 등)은 점검+안내만 한다 — 설치하지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import ctypes.util
import glob
import os
import platform
import shutil
import socket
import subprocess
import sys
from dataclasses import dataclass

OK, WARN, INFO, FAIL = "ok", "warn", "info", "fail"

# 윈도우 콘솔(cp949) 호환을 위해 이모지 대신 ASCII 태그를 쓴다
_TAGS = {OK: "[OK]   ", WARN: "[주의] ", INFO: "[안내] ", FAIL: "[오류] "}

PY_MIN, PY_MAX = (3, 11), (3, 13)


@dataclass(frozen=True)
class CheckItem:
    name: str         # 항목 이름
    status: str       # OK/WARN/INFO/FAIL
    advice: str = ""  # 미비 시 해결 방법


# ──────────────────────────────────────────────────────────────
# 개별 점검 — 외부 상태는 파라미터로 주입 가능하게 (테스트용)
# ──────────────────────────────────────────────────────────────
def check_python(version_info=None) -> CheckItem:
    vi = tuple(version_info or sys.version_info[:2])
    if PY_MIN <= vi <= PY_MAX:
        return CheckItem("Python 버전", OK)
    return CheckItem(
        "Python 버전", FAIL,
        f"현재 {vi[0]}.{vi[1]} — 3.11~3.13이 필요합니다 (3.13 권장). "
        "venv/ 폴더를 지우고 지원 버전으로 setup을 다시 실행하세요.")


def check_mysql(host="127.0.0.1", port=3306, timeout=1.0) -> CheckItem:
    """포트 연결만 시도한다 (인증 없음 — MySQL 기동 여부만 확인)."""
    try:
        with socket.create_connection((host, port), timeout=timeout):
            return CheckItem("MySQL 서버", OK)
    except OSError:
        if platform.system() == "Windows":
            advice = ("MySQL이 실행 중이 아닙니다. "
                      "https://dev.mysql.com/downloads/installer/ 에서 설치 후 "
                      "서비스를 시작하세요. [필수]")
        else:
            advice = ("MySQL이 실행 중이 아닙니다. "
                      "sudo apt install mysql-server 로 설치하세요. [필수]")
        return CheckItem("MySQL 서버", WARN, advice)


def check_vulkan(system=None, present=None) -> CheckItem:
    system = system or platform.system()
    if present is None:
        if system == "Windows":
            dll = os.path.join(os.environ.get("SystemRoot", r"C:\Windows"),
                               "System32", "vulkan-1.dll")
            present = os.path.isfile(dll)
        else:
            present = ctypes.util.find_library("vulkan") is not None
    if present:
        return CheckItem("Vulkan 로더", OK)
    advice = ("GPU 공식 드라이버(Vulkan 포함)를 설치하세요 "
              "(인텔/AMD/엔비디아). [필수]"
              if system == "Windows"
              else "sudo apt install libvulkan1 을 설치하고 GPU 드라이버를 확인하세요. [필수]")
    return CheckItem("Vulkan 로더", WARN, advice)


def check_ffmpeg_linux(which=shutil.which) -> CheckItem:
    if which("ffmpeg"):
        return CheckItem("ffmpeg", OK)
    return CheckItem("ffmpeg", WARN, "sudo apt install ffmpeg 로 설치하세요. [필수]")


_WEBKIT_PKGS = ("python3-gi", "gir1.2-webkit2-4.1")


def check_webkit_linux(call=subprocess.call) -> CheckItem:
    """pywebview 네이티브 창용 GTK/WebKit 패키지 — 없어도 브라우저 폴백이라 [선택]."""
    missing = [p for p in _WEBKIT_PKGS
               if call(["dpkg", "-s", p], stdout=subprocess.DEVNULL,
                       stderr=subprocess.DEVNULL) != 0]
    if not missing:
        return CheckItem("pywebview 네이티브 창", OK)
    return CheckItem(
        "pywebview 네이티브 창", WARN,
        f"sudo apt install {' '.join(missing)} — 미설치여도 기본 브라우저로 "
        "폴백됩니다. [선택]")


_MODEL_FILES = ("model.onnx", "tokenizer.json", "config.json")
_ESSENTIAL_ADVICE = "관리 UI의 라이브러리 → 필수 파일 탭에서 일괄 다운로드하세요. [안내]"


def check_essentials(root, system=None):
    """관리 UI(필수 파일 탭) 다운로드 대상 — 키 파일 존재만 본다 (설치는 UI 담당)."""
    system = system or platform.system()
    lib = os.path.join(root, "Lib")
    items = []

    llama_ok = bool(
        glob.glob(os.path.join(lib, "LlamaCpp", "bin", "*", "llama-server*"))
        or glob.glob(os.path.join(lib, "LlamaCpp", "llama-b*-bin-*-vulkan-x64.*")))
    items.append(CheckItem("llama.cpp (Vulkan)", OK if llama_ok else INFO,
                           "" if llama_ok else _ESSENTIAL_ADVICE))

    tts_ok = os.path.isfile(os.path.join(lib, "GptSoVits", "api_v2.py"))
    items.append(CheckItem("GptSoVits (TTS)", OK if tts_ok else INFO,
                           "" if tts_ok else _ESSENTIAL_ADVICE))

    if system == "Windows":  # 리눅스는 시스템 ffmpeg 사용 (check_ffmpeg_linux)
        ff_ok = os.path.isfile(os.path.join(lib, "ffmpeg", "ffmpeg.exe"))
        items.append(CheckItem("FFmpeg (윈도우)", OK if ff_ok else INFO,
                               "" if ff_ok else _ESSENTIAL_ADVICE))

    for key, label in (("Emotion", "감정분석 모델"), ("Search", "검색분류 모델")):
        ok = all(os.path.isfile(os.path.join(lib, key, f)) for f in _MODEL_FILES)
        items.append(CheckItem(label, OK if ok else INFO,
                               "" if ok else _ESSENTIAL_ADVICE))
    return items


def run_checks(root, system=None):
    system = system or platform.system()
    items = [check_mysql(), check_vulkan(system)]
    if system != "Windows":
        items.append(check_ffmpeg_linux())
        items.append(check_webkit_linux())
    items.extend(check_essentials(root, system))
    return items
```

- [ ] **Step 4: 테스트 통과 확인**

Run: `python -m pytest tests/test_setup_env.py -v`
Expected: PASS 15건

- [ ] **Step 5: 커밋** (타임아웃 300000ms)

```bash
git add ./scripts/setup_env.py ./tests/test_setup_env.py
git commit -m "feat: 환경 세팅 본체 — 시스템 의존성 점검 함수 (MySQL/Vulkan/ffmpeg/webkit/필수 파일)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: setup_env.py 설치 단계 + 요약 + main (TDD)

**Files:**
- Modify: `scripts/setup_env.py` (끝에 추가)
- Test: `tests/test_setup_env.py` (끝에 추가)

- [ ] **Step 1: 실패하는 테스트 추가**

`tests/test_setup_env.py` 끝에 추가:
```python
# ── 설치 단계 ────────────────────────────────────────────────
def test_run_install_reports_failed_stage(tmp_path):
    def fake_call(cmd, **kw):
        return 1 if " ".join(cmd).endswith("requirements.txt") else 0
    failed = setup_env.run_install("py", str(tmp_path), call=fake_call)
    assert failed == "requirements.txt 설치"


def test_run_install_success():
    assert setup_env.run_install("py", ".", call=lambda cmd, **kw: 0) is None


def test_install_stages_order_and_paths(tmp_path):
    stages = setup_env.install_stages("py", str(tmp_path))
    names = [name for name, _ in stages]
    assert names == ["pip 업그레이드", "requirements.txt 설치",
                     "TTS 의존성(requirements_onnx.txt) 설치"]
    assert stages[2][1][-1].endswith("requirements_onnx.txt")


def test_prefetch_nltk_failure_is_nonfatal(capsys):
    setup_env.prefetch_nltk("py", call=lambda cmd, **kw: 1)
    out = capsys.readouterr().out
    assert "[주의]" in out  # 실패해도 예외 없이 경고만


# ── 요약 출력 ────────────────────────────────────────────────
def test_summary_mentions_rerun_on_warn():
    items = [setup_env.CheckItem("MySQL 서버", setup_env.WARN, "x [필수]")]
    text = "\n".join(setup_env.summary_lines(items))
    assert "다시 실행" in text
    assert "[주의]" in text


def test_summary_success_message():
    items = [setup_env.CheckItem("MySQL 서버", setup_env.OK)]
    text = "\n".join(setup_env.summary_lines(items))
    assert "lucia_manager.py" in text
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: `python -m pytest tests/test_setup_env.py -v`
Expected: 새 테스트 6건 FAIL (AttributeError: run_install 등 없음), 기존 15건 PASS

- [ ] **Step 3: 설치 단계·요약·main 구현**

`scripts/setup_env.py` 끝에 추가:
```python
# ──────────────────────────────────────────────────────────────
# pip 설치 단계
# ──────────────────────────────────────────────────────────────
def install_stages(python_exe, root):
    return [
        ("pip 업그레이드",
         [python_exe, "-m", "pip", "install", "--upgrade", "pip"]),
        ("requirements.txt 설치",
         [python_exe, "-m", "pip", "install", "-r",
          os.path.join(root, "requirements.txt")]),
        ("TTS 의존성(requirements_onnx.txt) 설치",
         [python_exe, "-m", "pip", "install", "-r",
          os.path.join(root, "Lib", "GptSoVits", "requirements_onnx.txt")]),
    ]


def run_install(python_exe, root, call=subprocess.call):
    """설치 단계를 순서대로 실행한다. 실패한 단계 이름을 돌려준다 (성공 시 None).

    pip 출력은 콘솔에 그대로 흐르게 둔다 — 실패 시 오류가 이미 화면에 보인다.
    """
    for name, cmd in install_stages(python_exe, root):
        print(f"\n=== {name} ===", flush=True)
        if call(cmd) != 0:
            return name
    return None


# 영어 g2p(g2p_en)가 첫 사용 시 받는 NLTK 데이터 — 미리 받아 첫 TTS 기동 지연 방지.
# (NLTK 3.9+는 _eng 접미사 이름을 쓰므로 둘 다 시도한다)
_NLTK_CODE = (
    "import nltk\n"
    "for pkg in ('averaged_perceptron_tagger',"
    " 'averaged_perceptron_tagger_eng', 'cmudict'):\n"
    "    try:\n"
    "        nltk.download(pkg, quiet=True)\n"
    "    except Exception:\n"
    "        pass\n"
)


def prefetch_nltk(python_exe, call=subprocess.call):
    """실패해도 경고만 — TTS 첫 기동 시 자동 다운로드로 복구된다."""
    print("\n=== NLTK 데이터 프리페치 (영어 g2p) ===", flush=True)
    try:
        if call([python_exe, "-c", _NLTK_CODE], timeout=300) != 0:
            raise RuntimeError("nltk download 실패")
    except Exception:
        print("[주의] NLTK 데이터 프리페치 실패 — TTS 첫 실행 시 자동 다운로드됩니다.")


# ──────────────────────────────────────────────────────────────
# 요약 출력
# ──────────────────────────────────────────────────────────────
def summary_lines(items):
    lines = ["", "── 환경 점검 요약 " + "─" * 40]
    for it in items:
        line = _TAGS[it.status] + it.name
        if it.advice:
            line += " — " + it.advice
        lines.append(line)
    lines.append("─" * 56)
    if any(it.status == WARN for it in items):
        lines.append("[주의] 항목을 해결한 뒤 setup을 다시 실행하면 재점검됩니다.")
    else:
        lines.append("환경 세팅 완료! venv의 python으로 lucia_manager.py 를 실행하세요.")
    return lines


def main() -> int:
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

    py_item = check_python()
    if py_item.status == FAIL:
        print(_TAGS[FAIL] + py_item.name + " — " + py_item.advice)
        return 1

    failed = run_install(sys.executable, root)
    if failed is not None:
        print(f"\n[오류] '{failed}' 단계에서 실패했습니다. "
              "위 pip 오류를 해결한 뒤 setup을 다시 실행하세요 "
              "(이미 끝난 단계는 빠르게 지나갑니다).")
        return 1

    prefetch_nltk(sys.executable)
    for line in summary_lines(run_checks(root)):
        print(line)
    return 0


if __name__ == "__main__":
    sys.exit(main())
```

- [ ] **Step 4: 전체 테스트 통과 확인**

Run: `python -m pytest tests/test_setup_env.py tests/test_requirements_onnx.py -v`
Expected: PASS 24건

- [ ] **Step 5: 커밋** (타임아웃 300000ms)

```bash
git add ./scripts/setup_env.py ./tests/test_setup_env.py
git commit -m "feat: 환경 세팅 본체 — pip 설치 단계·NLTK 프리페치·요약 출력·main

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: OS별 런처 (setup.bat / setup.sh)

> **주의(사후 기록):** 아래 코드 블록은 초안이다. 구현 중 품질 검토로
> 중단된 venv 복구·ensurepip 우선 탐색·콘솔 코드페이지 복원이 보강되어
> 최종본은 리포 루트의 `setup.bat`/`setup.sh`가 정본이다. 재실행 시
> 이 블록을 그대로 쓰지 말고 최종 파일을 참조할 것.

**Files:**
- Create: `setup.bat`
- Create: `setup.sh`

런처는 얇게: Python 3.11~3.13 탐색(3.13 우선) → venv 생성 → 본체 실행. 자동 테스트 없음(수동 스모크는 Task 5).

- [ ] **Step 1: setup.bat 작성**

`setup.bat` 생성 (CRLF 줄바꿈, 인코딩 UTF-8):
```bat
@echo off
rem ── ProjectLucia 환경 세팅 런처 (윈도우) ─────────────────────
rem Python 3.11~3.13 탐색 → venv 생성 → scripts\setup_env.py 실행
chcp 65001 >nul
setlocal
cd /d "%~dp0"

set "PY_CMD="
for %%V in (3.13 3.12 3.11) do (
    if not defined PY_CMD (
        py -%%V -c "" >nul 2>&1 && set "PY_CMD=py -%%V"
    )
)
if not defined PY_CMD (
    python -c "import sys; sys.exit(0 if (3,11)<=sys.version_info[:2]<=(3,13) else 1)" >nul 2>&1 && set "PY_CMD=python"
)
if not defined PY_CMD (
    echo [오류] Python 3.11~3.13을 찾지 못했습니다. https://www.python.org/downloads/ 에서
    echo        Python 3.13을 설치한 뒤 setup.bat 을 다시 실행하세요.
    pause
    exit /b 1
)

if not exist "venv\Scripts\python.exe" (
    echo === venv 생성 ===
    %PY_CMD% -m venv venv
    if errorlevel 1 (
        echo [오류] venv 생성에 실패했습니다.
        pause
        exit /b 1
    )
)

"venv\Scripts\python.exe" scripts\setup_env.py
set "RC=%ERRORLEVEL%"
pause
exit /b %RC%
```

- [ ] **Step 2: setup.sh 작성**

`setup.sh` 생성 (**LF 줄바꿈 필수** — CRLF면 bash가 `\r` 오류를 낸다):
```bash
#!/usr/bin/env bash
# ── ProjectLucia 환경 세팅 런처 (우분투) ─────────────────────
# Python 3.11~3.13 탐색 → venv 생성 → scripts/setup_env.py 실행
set -u
cd "$(dirname "$0")"

PY=""
for v in 3.13 3.12 3.11; do
    if command -v "python$v" >/dev/null 2>&1; then
        PY="python$v"
        break
    fi
done
if [ -z "$PY" ] && command -v python3 >/dev/null 2>&1; then
    if python3 -c 'import sys; sys.exit(0 if (3,11)<=sys.version_info[:2]<=(3,13) else 1)'; then
        PY="python3"
    fi
fi
if [ -z "$PY" ]; then
    echo "[오류] Python 3.11~3.13을 찾지 못했습니다."
    echo "       sudo apt install python3.13 python3.13-venv  (또는 3.12/3.11)"
    exit 1
fi

if [ ! -x "venv/bin/python" ]; then
    echo "=== venv 생성 ==="
    if ! "$PY" -m venv venv; then
        echo "[오류] venv 생성 실패 — sudo apt install ${PY}-venv 후 다시 실행하세요."
        exit 1
    fi
fi

exec venv/bin/python scripts/setup_env.py
```

- [ ] **Step 3: 문법 검사**

Run (Bash 도구): `bash -n setup.sh && file setup.sh`
Expected: 문법 오류 없음. `setup.sh`에 CRLF가 섞였다면 LF로 재저장.

- [ ] **Step 4: 커밋** (타임아웃 300000ms)

```bash
git add ./setup.bat ./setup.sh
git commit -m "feat: 윈도우/우분투 환경 세팅 런처 — Python 탐색·venv 생성·본체 실행

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 5: README 갱신 + 전체 검증

**Files:**
- Modify: `README.md` (설치 방법 섹션)

- [ ] **Step 1: README 설치 방법 섹션 교체**

`README.md`의 "### 2. 클론 및 패키지 설치" 섹션(코드 블록 + 하단 참고 문단 포함)을 아래로 교체:
````markdown
### 2. 클론 및 자동 세팅
```bash
git clone https://github.com/YourRepo/ProjectLucia_Server.git
cd ProjectLucia_Server
```
설치 스크립트를 실행합니다.

*   **윈도우**: `setup.bat` 더블클릭 (또는 터미널에서 `setup.bat`)
*   **우분투**: `bash setup.sh`

스크립트가 Python 3.11~3.13 탐색(3.13 권장) → `venv` 생성 → 의존성 설치(서버 +
TTS) → 시스템 의존성(MySQL/Vulkan/ffmpeg 등) 점검까지 수행하고 요약을 출력합니다.
`[주의]`로 표시된 항목은 안내된 명령으로 설치한 뒤 스크립트를 다시 실행하면
재점검됩니다. (LLM 백엔드 아카이브와 모델 파일은 관리 UI의 **필수 파일** 탭에서
다운로드합니다 — 아래 [LLM 백엔드 준비](#-llm-백엔드-준비-프리빌드-llamacpp-vulkan) 참고.)
````

"### 1. 필수 요구 사항"의 Python 언급이 없으므로 OS 항목 아래에 한 줄 추가:
```markdown
*   **Python**: 3.11~3.13 (3.13 권장) — 설치 스크립트가 자동 탐색
```

"## 🚀 사용 방법"의 관리 도구 실행 명령을 venv 명시로 교체:
````markdown
### 1. 관리 도구 실행
프로젝트 루트에서 다음 명령어로 관리 UI를 실행합니다.
```bash
# 윈도우
venv\Scripts\python lucia_manager.py
# 우분투
venv/bin/python lucia_manager.py
```
````

- [ ] **Step 2: 전체 테스트 실행**

Run: `python -m pytest -q` (타임아웃 300000ms)
Expected: 전체 PASS (기존 581건 + 신규 24건 = 605건 안팎; 기존 실패가 있다면 이 작업과 무관한지 확인)

- [ ] **Step 3: 윈도우 실측 스모크**

Run (PowerShell 도구): `.\setup.bat` 을 직접 실행하지 말고, 본체만 실측:
`venv` 없이 검증하기 어려우므로 현재 개발 환경 python으로 점검부만 실행:
```powershell
python -c "import importlib.util, pathlib; spec = importlib.util.spec_from_file_location('se', 'scripts/setup_env.py'); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m); [print(l) for l in m.summary_lines(m.run_checks('.'))]"
```
Expected: 요약표 출력 — MySQL/Vulkan/필수 파일 상태가 실제 환경과 일치 (예: Lib에 파일이 있으므로 [OK] 다수)

- [ ] **Step 4: 커밋** (타임아웃 300000ms)

```bash
git add ./README.md
git commit -m "docs: 설치 방법을 setup 스크립트 중심으로 갱신

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 5: 수동 스모크 항목 사용자 안내 (자동화 불가 — 완료 보고에 포함)**

- 윈도우: `setup.bat` 더블클릭 → pip 설치 진행 → 요약표 확인
- 우분투: `bash setup.sh` → 동일 확인 → `venv/bin/python lucia_manager.py` 기동
- 우분투에서 TTS 한국어 발화 1회 (python-mecab-ko 경로 검증)
