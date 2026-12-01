# 런타임 코어파일 ./Lib 통합 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** llama.cpp 프리빌드·GptSoVits 엔진·감정/검색 ONNX를 `Lib/` 한곳으로 이동하고 모든 코드 참조를 갱신한다 (LLM GGUF는 `Models/` 유지).

**Architecture:** `Core/server_config.py`에 `LIB_DIR` 상수를 신설해 감정/검색 모델 경로의 기준으로 삼고, `Ui/server_control.py`의 llama-server/TTS 기동 경로와 `Ui/download_task.py`의 저장 경로를 Lib 기준으로 바꾼다. 파일 이동은 전부 미추적 파일이라 파일 시스템 이동이며, git 추적 파일은 GptSoVits의 2개(api_v2.py, README.md)뿐이다.

**Tech Stack:** Python 3.10+, PyQt5, pytest. 코드 변경 먼저(TDD, 테스트는 tmp_path/monkeypatch 기반이라 실파일 불필요) → 파일 이동 → 검증 순서.

**스펙:** `docs/superpowers/specs/2026-07-30-lib-consolidation-design.md`

**리포 주의사항:**
- git 리포 루트는 홈 디렉터리. `git add`는 작업 디렉터리(`Lucia_backup`) 기준 상대 경로로.
- `git commit`이 1~2분+ 걸리거나 타임아웃 가능 — 타임아웃 시 `git log --oneline -1`로 성공 확인. push 금지.
- 커밋 메시지 끝에: `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`
- 테스트: 작업 디렉터리에서 `python -m pytest tests/ -q` (현재 기준선: 257 passed)

---

### Task 1: `Core/server_config.py` — LIB_DIR 신설 + 감정/검색 경로 전환

**Files:**
- Modify: `Core/server_config.py`
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 테스트 갱신 (실패 확인용)**

`tests/test_server_config.py`의 `test_filter_settings_defaults`(68-75행)를 다음으로 교체:

```python
def test_filter_settings_defaults(restore_config_after):
    """필터 설정: 모델 경로는 Lib/ 하위 고정, GPU는 기본 CPU 모드."""
    server_config._apply({})
    assert server_config.FILTER.LOCATION_ROUTER == os.path.join(server_config.LIB_DIR, "Search")
    assert server_config.EMOTION.LOCATION_EMOTION == os.path.join(server_config.LIB_DIR, "Emotion")
    assert server_config.FILTER.FILTER_USE_GPU is False
```

같은 파일의 `test_filter_model_paths_are_fixed`(83행~)도 열어서, 내부의
`DOWNLOAD_DIR, "Search", "Search"` / `DOWNLOAD_DIR, "Emotion", "Emotion"` 형태 검증을
위와 동일하게 `LIB_DIR, "Search"` / `LIB_DIR, "Emotion"` 형태로 교체한다.

파일 끝에 신규 테스트 추가:

```python
def test_lib_dir_points_to_project_root_lib():
    """LIB_DIR은 프로젝트 루트의 Lib 폴더를 가리키는 절대경로 상수여야 한다."""
    expected = os.path.abspath(
        os.path.join(os.path.dirname(server_config.__file__), "..", "Lib"))
    assert server_config.LIB_DIR == expected
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 갱신·신규 테스트 FAIL (`AttributeError: ... has no attribute 'LIB_DIR'`)

- [ ] **Step 3: `Core/server_config.py` 수정**

`DOWNLOAD_DIR` 정의(15-17행) 바로 아래에 추가:

```python
# 런타임 코어파일 경로 (프로젝트 루트/Lib)
# llama.cpp 프리빌드, GptSoVits 엔진, 감정/검색 ONNX가 모여 있다. LLM GGUF는 Models/ 유지.
LIB_DIR = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "Lib")
)
```

`EMOTION` 클래스(84-86행)를 다음으로 교체:

```python
class EMOTION:
    """감정 분석 모델 설정 — ONNX 산출물 고정 경로 (Lib/Emotion)"""
    LOCATION_EMOTION: str = os.path.join(LIB_DIR, "Emotion")
```

`FILTER.LOCATION_ROUTER`(91행)를 다음으로 교체:

```python
    LOCATION_ROUTER: str = os.path.join(LIB_DIR, "Search")  # 고정 경로 (Lib/Search)
```

`TTS` 클래스 docstring(76행)의 `Core/GptSoVits` → `Lib/GptSoVits`로 수정.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_config.py tests/test_emotion_analyzer.py tests/test_intent_router.py -v`
Expected: 전체 PASS (emotion/intent 테스트는 monkeypatch 기반이라 경로 변경과 무관하게 통과해야 함)

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: LIB_DIR 신설 — 감정/검색 모델 경로를 Lib/ 기준으로 전환"
```

---

### Task 2: `Ui/download_task.py` — Emotion/Router 저장 경로를 Lib로 평탄화

**Files:**
- Modify: `Ui/download_task.py`
- Test: `tests/test_download_task.py`

- [ ] **Step 1: 테스트 갱신**

`tests/test_download_task.py`의 파일 머리 주석(1-3행)을 다음으로 교체:

```python
# Ui/download_task.py 커버: 키별 저장 경로 분류가 Core/server_config.py의 고정 로드
# 경로(LOCATION_ROUTER=Lib/Search, LOCATION_EMOTION=Lib/Emotion)와 정합하는지 검증한다.
```

`test_router_key_resolves_to_fixed_search_search_path`(35-42행)와
`test_emotion_key_resolves_to_emotion_emotion_path`(45-50행)를 다음 2개로 교체:

```python
def test_router_key_resolves_to_lib_search_path(qapp, tmp_path, monkeypatch):
    """'Router' 키는 서버가 로드하는 고정 경로(FILTER.LOCATION_ROUTER = Lib/Search)와
    동일한 곳에 평탄화 저장되어야 한다. 어긋나면 다운로드는 되는데 로드는 안 되는
    잠복 결함이 생긴다."""
    import Core.server_config as server_config
    monkeypatch.setattr(server_config, "LIB_DIR", str(tmp_path / "Lib"))
    task = _make_task(qapp, str(tmp_path / "Models"), "Router")

    assert task.save_dir == os.path.join(str(tmp_path / "Lib"), "Search")


def test_emotion_key_resolves_to_lib_emotion_path(qapp, tmp_path, monkeypatch):
    """'Emotion' 키도 서버 로드 경로(EMOTION.LOCATION_EMOTION = Lib/Emotion)와 일치."""
    import Core.server_config as server_config
    monkeypatch.setattr(server_config, "LIB_DIR", str(tmp_path / "Lib"))
    task = _make_task(qapp, str(tmp_path / "Models"), "Emotion")

    assert task.save_dir == os.path.join(str(tmp_path / "Lib"), "Emotion")
```

(`test_model_key_still_routes_to_llm_subfolder`와 `test_tts_branch_is_dead_code_removed`는
LLM/기타 키 동작이 불변임을 보증하므로 그대로 둔다.)

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_download_task.py -v`
Expected: 교체한 2개 FAIL (아직 `Models/Search/Search` 이중 경로 반환), 나머지 2개 PASS

- [ ] **Step 3: `Ui/download_task.py` 수정**

임포트(13행 부근)에 추가:

```python
import Core.server_config as server_config
```

`__init__`의 분류 블록(26-41행: `sub_folder = ""`부터 `self.save_dir = ...`까지)을 다음으로 교체:

```python
        # 모델 종류에 따라 저장 위치 분류
        # - Emotion/Router: 서버가 로드하는 고정 경로(Lib/Emotion, Lib/Search)에 평탄화 저장
        #   (server_config.EMOTION.LOCATION_EMOTION / FILTER.LOCATION_ROUTER와 정합)
        # - LLM 계열: 기존대로 DOWNLOAD_DIR(Models)/LLM/<key>
        if "Emotion" in key:
            self.save_dir = os.path.join(server_config.LIB_DIR, "Emotion")
        elif "Router" in key:
            self.save_dir = os.path.join(server_config.LIB_DIR, "Search")
        elif "Model" in key or "Phi4" in key:
            self.save_dir = os.path.join(save_dir, "LLM", key)
        else:
            self.save_dir = os.path.join(save_dir, key)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_download_task.py -v`
Expected: 4 passed

- [ ] **Step 5: 커밋**

```bash
git add Ui/download_task.py tests/test_download_task.py
git commit -m "feat: Emotion/Router 다운로드 저장 경로를 Lib/ 평탄화 경로로 전환"
```

---

### Task 3: 기동 경로·참조 경로·주석 일괄 전환

**Files:**
- Modify: `Core/LlamaCpp/binaries.py`, `Ui/server_control.py`, `Core/tts_client.py`
- Modify (주석만): `Core/emotion_analyzer.py`, `Core/intent_router.py`, `Core/onnx_classifier.py`, `Ui/config_binding.py`, `Ui/model_registrys.py`, `tests/test_model_registrys.py`
- Test: `tests/test_llamacpp_binaries.py`

- [ ] **Step 1: binaries 에러 메시지 테스트 갱신**

`tests/test_llamacpp_binaries.py`의 `test_missing_archive_raises_helpful_error`에서:

```python
    assert "Core/LlamaCpp" in msg
```

을 다음으로 교체:

```python
    assert "Lib/LlamaCpp" in msg
```

Run: `python -m pytest tests/test_llamacpp_binaries.py -v` → 해당 테스트 FAIL 확인.

- [ ] **Step 2: `Core/LlamaCpp/binaries.py` 문구 수정**

- 모듈 docstring의 `Core/LlamaCpp/에 둔다` → `Lib/LlamaCpp/에 둔다`
- `_require_archive`의 에러 메시지 `Core/LlamaCpp/ 에 두세요` → `Lib/LlamaCpp/ 에 두세요`

Run: `python -m pytest tests/test_llamacpp_binaries.py -v` → 9 passed

- [ ] **Step 3: `Ui/server_control.py` 기동 경로 전환**

LLM 섹션(218행 부근):

```python
            server_bin = resolve_server_binary(os.path.join(project_root, "Core", "LlamaCpp"))
```

→

```python
            server_bin = resolve_server_binary(os.path.join(project_root, "Lib", "LlamaCpp"))
```

TTS 섹션(313, 316행 부근):

```python
            tts_script = os.path.join(project_root, "Core", "GptSoVits", "api_v2.py")
```
→
```python
            tts_script = os.path.join(project_root, "Lib", "GptSoVits", "api_v2.py")
```

```python
            tts_cwd = os.path.join(project_root, "Core", "GptSoVits")
```
→
```python
            tts_cwd = os.path.join(project_root, "Lib", "GptSoVits")
```

- [ ] **Step 4: `Core/tts_client.py` 참조 음성 경로 전환**

25행 주석을 `# 경로는 프로젝트 루트 기준 상대 경로입니다 (전송 전에 절대 경로로 변환됨).`로
교체하고, `REF_AUDIO_MAP`의 5개 `"path"` 값에서 `Core/GptSoVits/Emotions/` →
`Lib/GptSoVits/Emotions/`로 교체 (neutral/happy/sad/angry/surprise 전부).

참고: 이 경로는 97-100행에서 프로젝트 루트 기준 절대 경로로 변환된 뒤 api_v2 서버로
전송되므로 cwd 무관 — 값만 바꾸면 된다.

- [ ] **Step 5: 주석·docstring 정리 (동작 무변경)**

- `Core/emotion_analyzer.py:5` 주석: `Models/Emotion/Emotion` → `Lib/Emotion`
- `Core/intent_router.py:6` 주석: `Models/Search/Search` → `Lib/Search`
- `Core/onnx_classifier.py:50` docstring 예시: `"Models/Emotion/Emotion"` → `"Lib/Emotion"`
- `Ui/config_binding.py:256` 주석: `Models/ 하위 고정` → `Lib/ 하위 고정`
- `Ui/model_registrys.py:42` 주석: `Core/GptSoVits ONNX` → `Lib/GptSoVits ONNX`
- `tests/test_model_registrys.py:46` docstring: `Core/GptSoVits ONNX` → `Lib/GptSoVits ONNX`

- [ ] **Step 6: 전체 테스트**

Run: `python -m pytest tests/ -q`
Expected: 258 passed (기준선 257 + Task 1의 신규 1)

- [ ] **Step 7: 커밋**

```bash
git add Core/LlamaCpp/binaries.py Ui/server_control.py Core/tts_client.py Core/emotion_analyzer.py Core/intent_router.py Core/onnx_classifier.py Ui/config_binding.py Ui/model_registrys.py tests/test_llamacpp_binaries.py tests/test_model_registrys.py
git commit -m "feat: llama-server/TTS 기동·참조 경로를 Lib/ 기준으로 전환"
```

---

### Task 4: 파일 이동 + .gitignore + README

**Files:**
- Move: 스펙의 이동 목록 전체
- Modify: `.gitignore`, `README.md`

- [ ] **Step 1: 파일 이동 (PowerShell, 작업 디렉터리에서)**

```powershell
New-Item -ItemType Directory -Force "Lib\LlamaCpp" | Out-Null
Move-Item "Core\LlamaCpp\llama-b10173-bin-win-vulkan-x64.zip" "Lib\LlamaCpp\"
Move-Item "Core\LlamaCpp\llama-b10173-bin-ubuntu-vulkan-x64.tar.gz" "Lib\LlamaCpp\"
Move-Item "Core\LlamaCpp\bin" "Lib\LlamaCpp\bin"
Move-Item "Core\GptSoVits" "Lib\GptSoVits"
New-Item -ItemType Directory -Force "Lib\Emotion" | Out-Null
Move-Item "Models\Emotion\Emotion\*" "Lib\Emotion\"
Remove-Item "Models\Emotion" -Recurse -Force
New-Item -ItemType Directory -Force "Lib\Search" | Out-Null
Move-Item "Models\Search\Search\*" "Lib\Search\"
Remove-Item "Models\Search" -Recurse -Force
Remove-Item "Models\TTS" -Recurse -Force
```

이동 후 확인:

```powershell
Test-Path "Lib\LlamaCpp\bin\win-vulkan-b10173\llama-server.exe"   # True
Test-Path "Lib\GptSoVits\api_v2.py"                               # True
Test-Path "Lib\Emotion\model.onnx"                                # True
Test-Path "Lib\Search\model.onnx"                                 # True
Get-ChildItem "Models" | Select-Object Name                        # LLM 만 남아야 함
```

- [ ] **Step 2: `.gitignore` 갱신**

기존 블록:

```gitignore
# llama.cpp 프리빌드 아카이브(수백 MB — 직접 다운로드)와 자동 해제된 바이너리
Core/LlamaCpp/llama-*-bin-*
Core/LlamaCpp/bin/
```

을 다음으로 교체:

```gitignore
# 런타임 코어파일(Lib) — llama.cpp 프리빌드/해제 바이너리, 감정·검색 ONNX,
# GptSoVits 모델 웨이트 (수백 MB — 직접 다운로드, 커밋 금지)
Lib/LlamaCpp/
Lib/Emotion/
Lib/Search/
Lib/GptSoVits/GPT_SoVITS/pretrained_models/
```

주의: `Lib/` 전체를 ignore하지 않는다 (Lib/GptSoVits의 api_v2.py 등 코드가 추적 대상).

- [ ] **Step 3: git 이동 반영 (추적 파일 2개)**

```bash
git add -u Core/GptSoVits
git add Lib/GptSoVits/api_v2.py Lib/GptSoVits/README.md
git status --porcelain -- Core/GptSoVits Lib | head -20
```

Expected: `Core/GptSoVits/api_v2.py`·`README.md`가 삭제(D) + `Lib/GptSoVits/...` 2개가
추가(A)로 스테이징 (커밋 시 rename으로 감지됨). 모델 파일·아카이브는 스테이징에 없어야
한다 — 있으면 즉시 `git restore --staged`로 내릴 것.

- [ ] **Step 4: `README.md` 갱신**

- 153-154행: `Core/LlamaCpp/` 폴더에 둡니다 → `Lib/LlamaCpp/` 폴더에 둡니다,
  `Core/LlamaCpp/bin/`에 자동으로 해제 → `Lib/LlamaCpp/bin/`에 자동으로 해제.
  (156행의 `Core/LlamaCpp/binaries.py`의 `BUILD` 상수 문구는 **그대로** — 파이썬 모듈은
  Core에 남는다.)
- 127행 부근 프로젝트 구조도: `Core/` 아래 `GptSoVits/` 항목을 제거하고, 구조도에
  `Lib/` 항목(LlamaCpp 프리빌드, GptSoVits TTS 백엔드, Emotion/Search ONNX)을 추가.
  주변 트리 서식에 맞출 것.

- [ ] **Step 5: 잔여 참조 검사 + 멱등 확인**

Run (Git Bash):

```bash
grep -rnE "Core/GptSoVits|Models/Emotion|Models/Search|Core/LlamaCpp/llama-|Core/LlamaCpp/bin" --include="*.py" Core Ui tests
```

Expected: 0건 (docs는 제외 — 역사 기록).

멱등 확인 (재해제 없이 기존 bin 인식):

```powershell
python -c "from Core.LlamaCpp.binaries import resolve_server_binary; import os; r = resolve_server_binary(os.path.abspath('Lib/LlamaCpp')); print(os.path.isfile(r.exe_path))"
```

Expected: `True` (아카이브 재해제 로그 없이 즉시 반환)

- [ ] **Step 6: 전체 테스트**

Run: `python -m pytest tests/ -q`
Expected: 258 passed

- [ ] **Step 7: 커밋**

```bash
git add .gitignore README.md
git commit -m "chore: 런타임 코어파일 Lib/ 이동 — GptSoVits·LlamaCpp 아카이브·감정/검색 ONNX"
```

커밋 후 `git status --porcelain Lib Models Core/GptSoVits | head`로 아카이브·모델이
untracked/staged로 새어 나오지 않았는지 확인.

---

### Task 5: 최종 검증

- [ ] **Step 1: 전체 테스트 + 잔여 참조 재확인**

Run: `python -m pytest tests/ -q` → 258 passed
Run: Task 4 Step 5의 grep 재실행 → 0건

- [ ] **Step 2: 수동 스모크 체크리스트 안내 (사용자 수행)**

1. UI에서 서버 시작 → llama-server가 **재해제 없이** 즉시 기동 (`Lib/LlamaCpp/bin` 인식)
2. TTS 발화 1회 → 참조 음성(`Lib/GptSoVits/Emotions/*.wav`) 정상 (감정별로 1~2개)
3. 채팅 1회 → 감정 분석·검색 분류(필터) 정상 (`Lib/Emotion`, `Lib/Search` 로드)
4. SQL/모델 탭에서 Emotion/Router 다운로드 버튼 → 저장 경로가 `Lib/Emotion`, `Lib/Search`인지 (이미 있으면 스킵 동작 확인)

**전체 완료 후:** superpowers:finishing-a-development-branch 스킬로 마무리한다.
