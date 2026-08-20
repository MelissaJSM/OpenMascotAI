# TTS 3모드 (GPU/CPU/끄기) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** TTS 활성화를 GPU/CPU/끄기 3모드로 확장하고 CPU 모드에서 ONNX 서버를 CPU EP 단독으로 기동한다.

**Architecture:** `TTS.TTS_ENABLE`(bool)을 `TTS.TTS_MODE`(int 0/1/2)로 교체하고, api_v2에 `-d {auto,cpu}` 인자를 추가해 server_control이 모드별 인자로 기동. SQL은 기존 `tts_enable TINYINT(1)` 컬럼에 0/1/2 저장(스키마 무변경). UI는 라디오 3개로 교체.

**Tech Stack:** 기존 스택 그대로 (PyQt5, onnxruntime-webgpu, MySQL).

**스펙:** `docs/superpowers/specs/2026-07-24-tts-tri-mode-design.md`

**공통 주의:** git add는 상대 경로만(`git add .`/`-A` 금지), 커밋 exit 143 시 `git log`로 확인, 브랜치 ui-layout-rebuild, 커밋 트레일러 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. 시작 시점 테스트 베이스라인: 230 passed.

---

### Task 1: 코어 레이어 — TTS_MODE 도입 (server_config + sql + server_control + api_v2)

**Files:**
- Modify: `Core/server_config.py` (TTS 클래스, _apply)
- Modify: `Core/sql.py` (save_command/insert_default values 각 1줄)
- Modify: `Core/sql_schema.py` (tts_enable 주석 1줄)
- Modify: `Ui/server_control.py` (start()의 TTS 분기, _check_and_free_startup_ports)
- Modify: `Core/GptSoVits/api_v2.py` (-d 인자 + 파이프라인 생성), `Core/GptSoVits/README.md` (실행 섹션 한 줄)
- Test: `tests/test_server_config.py`, `tests/test_server_control.py` (TTS_ENABLE 참조 전수 갱신)

- [ ] **Step 1: 테스트 갱신 (실패 상태)**

`tests/test_server_config.py`의 `test_tts_settings_reduced_to_three_fields`와 `test_tts_settings_loaded_from_config`를 다음으로 교체:

```python
def test_tts_settings_fields(restore_config_after):
    """TTS 설정은 모드/언어/문장분할 3개. 모드 기본 0(끄기), 언어 기본 ko."""
    server_config._apply({})
    assert server_config.TTS.TTS_MODE == 0
    assert server_config.TTS.TTS_LANGUAGE == "ko"
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut5"
    assert not hasattr(server_config.TTS, "TTS_ENABLE"), "TTS_ENABLE은 TTS_MODE로 대체됨"


def test_tts_mode_loaded_from_config(restore_config_after):
    for mode in (0, 1, 2):
        server_config._apply({"TTS_MODE": mode})
        assert server_config.TTS.TTS_MODE == mode


def test_tts_mode_legacy_enable_fallback(restore_config_after):
    """구버전 config.json의 TTS_ENABLE(bool)을 1/0으로 해석한다."""
    server_config._apply({"TTS_ENABLE": True})
    assert server_config.TTS.TTS_MODE == 1
    server_config._apply({"TTS_ENABLE": False})
    assert server_config.TTS.TTS_MODE == 0


def test_tts_mode_takes_precedence_over_legacy(restore_config_after):
    server_config._apply({"TTS_MODE": 2, "TTS_ENABLE": False})
    assert server_config.TTS.TTS_MODE == 2


def test_tts_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "TTS_MODE": 1, "TTS_LANGUAGE": "ja", "TEXT_SPLIT_METHOD": "cut3",
    })
    assert server_config.TTS.TTS_MODE == 1
    assert server_config.TTS.TTS_LANGUAGE == "ja"
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut3"
```

`tests/test_server_control.py`: `monkeypatch.setattr(server_config.TTS, "TTS_ENABLE", True/False)`를 전수 검색해 `TTS_MODE`, 1/0으로 교체 (raising=False 불필요 — 속성 존재). 그리고 다음 2개 테스트 추가:

```python
def test_start_passes_device_auto_when_gpu_mode(control, monkeypatch):
    """GPU 모드(1)면 TTS 기동 인자에 '-d auto'가 명시된다."""
    started = _capture_started(control, monkeypatch)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    control.start()
    tts_args = started["tts"][0][1]
    d_idx = tts_args.index("-d")
    assert tts_args[d_idx + 1] == "auto"


def test_start_passes_device_cpu_when_cpu_mode(control, monkeypatch):
    """CPU 모드(2)면 TTS 기동 인자에 '-d cpu'가 전달된다."""
    started = _capture_started(control, monkeypatch)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 2)
    control.start()
    tts_args = started["tts"][0][1]
    d_idx = tts_args.index("-d")
    assert tts_args[d_idx + 1] == "cpu"
```

주의: 기존 파일의 started 캡처 픽스처(74-80행 부근, `monkeypatch.setattr(control.proc_tts, "start", lambda *a, **k: started["tts"].append(a))`)를 확인하고 그 형태에 맞춰라 — `started["tts"][0]`이 `(program, args)` 튜플이면 위 코드처럼 `[0][1]`, args만 저장하면 맞게 조정. 헬퍼 `_capture_started`가 없으면 기존 픽스처 패턴을 그대로 재사용해 인라인으로 작성.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_config.py tests/test_server_control.py -v`
Expected: 새/갱신 테스트 FAIL

- [ ] **Step 3: Core/server_config.py**

`class TTS`:

```python
class TTS:
    """TTS (Text-to-Speech) 관련 설정.

    모델(Lucia e20)은 Core/GptSoVits의 ONNX 파일에 내장되어 있어 경로 설정이 없다.
    샘플링 파라미터도 변환 시 그래프에 고정되어 서버가 무시하므로 두지 않는다.
    """
    TTS_MODE: int = 0               # 0=끄기, 1=GPU 모드(WebGPU→CPU 폴백), 2=CPU 강제
    TTS_LANGUAGE: str = "ko"        # auto는 한자 구간 zh 감지 시 품질 저하 가능 → ko 권장
    TEXT_SPLIT_METHOD: str = "cut5" # 문장 분할 방식 (ONNX 서버도 존중)
```

`_apply()`의 TTS 블록:

```python
    # TTS — TTS_MODE(0=끄기/1=GPU/2=CPU). 구버전 TTS_ENABLE(bool)은 1/0으로 해석.
    TTS.TEXT_SPLIT_METHOD = data.get("TEXT_SPLIT_METHOD", "cut5")
    TTS.TTS_LANGUAGE = data.get("TTS_LANGUAGE", "ko")
    if "TTS_MODE" in data:
        TTS.TTS_MODE = int(data.get("TTS_MODE", 0))
    else:
        TTS.TTS_MODE = 1 if data.get("TTS_ENABLE", False) else 0
```

- [ ] **Step 4: Core/sql.py + Core/sql_schema.py**

- `save_command` values의 `1 if server_config.TTS.TTS_ENABLE else 0` → `int(server_config.TTS.TTS_MODE)`
- `insert_default_server_settings` values의 동일 항목 → `int(server_config.TTS.TTS_MODE)`
- `Core/sql_schema.py` EXPECTED_SCHEMA의 `"tts_enable": "TINYINT(1) DEFAULT 0",` 줄에 주석 추가: `# 0=끄기, 1=GPU 모드, 2=CPU 모드 (TINYINT(1)은 표시폭일 뿐 저장범위 충분)`

- [ ] **Step 5: Ui/server_control.py**

- `start()`의 TTS 기동 분기(293행 부근 `if server_config.TTS.TTS_ENABLE:`)를:

```python
        tts_mode = int(getattr(server_config.TTS, "TTS_MODE", 0))
        if tts_mode != 0:
            tts_script = os.path.join(project_root, "Core", "GptSoVits", "api_v2.py")
            tts_device = "cpu" if tts_mode == 2 else "auto"
            tts_args = [tts_script, "-a", TTS_HOST, "-p", str(TTS_PORT), "-d", tts_device]
            tts_cwd = os.path.join(project_root, "Core", "GptSoVits")

            self.proc_tts.setWorkingDirectory(tts_cwd)
            self.proc_tts.setProcessEnvironment(env_tts)
            logger.info(f"TTS 시작 (device={tts_device}): {' '.join(tts_args)}")
            self.view.update_status_tts("booting")
            self.proc_tts.start(pyexe, tts_args)
        else:
            logger.info("TTS 끄기 설정: TTS 서버 기동을 건너뜁니다.")
            self.view.update_status_tts("disabled")
```

- `_check_and_free_startup_ports()`의 `if server_config.TTS.TTS_ENABLE:` → `if int(getattr(server_config.TTS, "TTS_MODE", 0)) != 0:` (주석의 "TTS 비활성화 시" 문구는 유지 가능)

- [ ] **Step 6: Core/GptSoVits/api_v2.py + README**

argparse 부분(147-150행)에 인자 추가 및 파이프라인 생성(155-157행) 수정:

```python
parser = argparse.ArgumentParser(description="GPT-SoVITS api")
parser.add_argument("-a", "--bind_addr", type=str, default="127.0.0.1", help="default: 127.0.0.1")
parser.add_argument("-p", "--port", type=int, default="9880", help="default: 9880")
parser.add_argument("-d", "--device", type=str, default="auto", choices=["auto", "cpu"],
                    help="auto: WebGPU→DML→CPU 자동 선택 / cpu: CPU 강제 (default: auto)")
args = parser.parse_args()
port = args.port
host = args.bind_addr
argv = sys.argv

onnx_dir = os.path.join("GPT_SoVITS", "pretrained_models", "onnx")
_providers = ["CPUExecutionProvider"] if args.device == "cpu" else None
tts_pipeline = OnnxTTSPipeline(onnx_dir, providers=_providers)
print(f"✅ ONNX 백엔드로 기동 (device={args.device})")
```

`Core/GptSoVits/README.md` 3장(실행) 코드블록에 한 줄 추가: `python api_v2.py -d cpu       # CPU 강제 (GPU 미사용 환경/VRAM 절약)`

- [ ] **Step 7: 통과 확인**

Run: `python -m pytest tests/ -q`
Expected: 전부 PASS (UI 테스트에 TTSEnableButtonYes 참조가 있으면 실패할 수 있음 — 있으면 Task 2 범위이므로 실패 목록만 기록. 단 config_binding은 아직 TTS_ENABLE 키를 저장하므로 config_binding 관련 실패가 나면 해당 키 이름만 임시로 두는 게 아니라 **Task 2에서 처리됨을 확인**)

주의: `Ui/config_binding.py`의 `save_config`가 `"TTS_ENABLE": get_radio(...)` 키를 쓰고 `_apply`가 레거시 해석하므로 Task 1 시점에도 라운드트립은 동작한다(GPU/끄기 2단으로만). 깨지지 않음을 확인만 하라.

- [ ] **Step 8: 커밋**

```bash
git add Core/server_config.py Core/sql.py Core/sql_schema.py Ui/server_control.py Core/GptSoVits/api_v2.py Core/GptSoVits/README.md tests/test_server_config.py tests/test_server_control.py
git commit -m "feat: TTS 3모드(끄기/GPU/CPU) 코어 — TTS_MODE 도입 + api_v2 -d 인자"
```

---

### Task 2: UI 레이어 — 라디오 3개 + 바인딩

**Files:**
- Modify: `Ui/untitled.ui` (TTSEnableGroup 내 라디오 2→3)
- Modify: `Ui/config_binding.py` (_apply_llm_tts_ui의 TTS 모드 반영, save_config)
- Modify: `Ui/system_controller.py` (토글 연결, sync_tts_ui 람다)
- Test: `tests/test_ui_controllers.py`

- [ ] **Step 1: .ui 수정**

`CommuLogTimeGroup_2`(2876행 부근, TTSEnableGroup 내부) 안의 `TTSEnableButtonYes`(text "예")를 `TTSModeGpuButton`(text "GPU 모드")으로, `TTSEnableNo`(text "아니오")를 `TTSModeOffButton`(text "아니오")으로 rename하고, 둘 사이에 `TTSModeCpuButton`(text "CPU 모드") 라디오 `<item>`을 추가한다 (기존 라디오 XML 블록 복제 후 name/text 변경). 기본 체크(`checked=true`)는 `TTSModeOffButton`에 유지 (기존 TTSEnableNo가 기본 체크였는지 확인하고 동일하게).

로드 검증:
```powershell
python -c "import sys; from PyQt5.QtWidgets import QApplication; from PyQt5 import uic; app=QApplication(sys.argv); w=uic.loadUi('Ui/untitled.ui'); assert hasattr(w,'TTSModeGpuButton') and hasattr(w,'TTSModeCpuButton') and hasattr(w,'TTSModeOffButton'); assert not hasattr(w,'TTSEnableButtonYes') and not hasattr(w,'TTSEnableNo'); print('UI OK')"
```

- [ ] **Step 2: 테스트 갱신 (실패 상태)**

`tests/test_ui_controllers.py`에서 `TTSEnableButtonYes`/`TTSEnableNo` 참조를 전수 검색해 새 위젯명으로 갱신하고, 다음 라운드트립 테스트 추가 (파일의 기존 픽스처 스타일 — QRadioButton 3개를 같은 QWidget 부모에 두고 SimpleNamespace로 fake self 구성 — 을 따라 작성):

```python
def _fake_controller_with_tts_mode_widgets(qapp):
    parent = QWidget()
    gpu = QRadioButton(parent)
    cpu = QRadioButton(parent)
    off = QRadioButton(parent)
    off.setChecked(True)  # .ui 기본값 재현
    w = SimpleNamespace(TTSModeGpuButton=gpu, TTSModeCpuButton=cpu, TTSModeOffButton=off)
    fake_self = SimpleNamespace(w=w, _sync_tts_ui=lambda: None)
    return fake_self, parent


def test_apply_tts_mode_from_db_int(qapp, monkeypatch):
    """DB 컬럼 tts_enable(0/1/2)이 해당 라디오에 반영된다."""
    monkeypatch.setattr(config_binding, "set_widget_text", lambda *a: None)
    for value, attr in ((1, "TTSModeGpuButton"), (2, "TTSModeCpuButton"), (0, "TTSModeOffButton")):
        fake_self, _keep = _fake_controller_with_tts_mode_widgets(qapp)
        ConfigBinder._apply_llm_tts_ui(fake_self, {"tts_enable": value})
        assert getattr(fake_self.w, attr).isChecked(), f"tts_enable={value} → {attr}"


def test_apply_tts_mode_from_json_key(qapp, monkeypatch):
    monkeypatch.setattr(config_binding, "set_widget_text", lambda *a: None)
    fake_self, _keep = _fake_controller_with_tts_mode_widgets(qapp)
    ConfigBinder._apply_llm_tts_ui(fake_self, {"TTS_MODE": 2})
    assert fake_self.w.TTSModeCpuButton.isChecked()


def test_apply_tts_mode_legacy_enable_key(qapp, monkeypatch):
    """구버전 TTS_ENABLE(bool) 키도 GPU/끄기로 해석된다."""
    monkeypatch.setattr(config_binding, "set_widget_text", lambda *a: None)
    fake_self, _keep = _fake_controller_with_tts_mode_widgets(qapp)
    ConfigBinder._apply_llm_tts_ui(fake_self, {"TTS_ENABLE": True})
    assert fake_self.w.TTSModeGpuButton.isChecked()


def test_apply_tts_mode_keeps_state_when_key_missing(qapp, monkeypatch):
    monkeypatch.setattr(config_binding, "set_widget_text", lambda *a: None)
    fake_self, _keep = _fake_controller_with_tts_mode_widgets(qapp)
    ConfigBinder._apply_llm_tts_ui(fake_self, {})
    assert fake_self.w.TTSModeOffButton.isChecked()
```

주의: `_apply_llm_tts_ui`는 set_combo/set_radio 등 헬퍼가 다른 위젯(존재하지 않는)도 건드리므로, fake self가 `getattr(self.w, name, None)` → None 경로로 안전히 지나가는지 확인 (기존 테스트들이 같은 패턴이면 그대로).

- [ ] **Step 3: Ui/config_binding.py**

`_apply_llm_tts_ui`의 `set_radio(("TTSEnableButtonYes", "TTSEnableNo"), ...)` 줄을 다음으로 교체:

```python
        # TTS 모드 (0=끄기/1=GPU/2=CPU). DB는 tts_enable(int), config는 TTS_MODE,
        # 구버전 config의 TTS_ENABLE(bool)은 1/0으로 해석. 키 없으면 상태 보존.
        mode = data.get("TTS_MODE", data.get("tts_enable"))
        if mode is None and "TTS_ENABLE" in data:
            mode = 1 if data.get("TTS_ENABLE") else 0
        if mode is not None:
            mode_widget = {
                0: getattr(self.w, "TTSModeOffButton", None),
                1: getattr(self.w, "TTSModeGpuButton", None),
                2: getattr(self.w, "TTSModeCpuButton", None),
            }.get(int(mode))
            if mode_widget:
                mode_widget.setChecked(True)
```

`save_config`의 `"TTS_ENABLE": get_radio("TTSEnableButtonYes", "TTSEnableNo"),` 를 다음으로 교체:

```python
            "TTS_MODE": (1 if get_check("TTSModeGpuButton")
                         else 2 if get_check("TTSModeCpuButton") else 0),
```

(`get_check`는 파일에 이미 존재하는 헬퍼 — isChecked 반환.)

- [ ] **Step 4: Ui/system_controller.py**

- `__init__`의 `sync_tts_ui` 람다: `self.w.TTSEnableButtonYes.isChecked()` 기반 →

```python
            sync_tts_ui=lambda: self._update_tts_ui_state(
                (self.w.TTSModeGpuButton.isChecked() or self.w.TTSModeCpuButton.isChecked())
                if hasattr(self.w, "TTSModeGpuButton") else False),
```

- `_connect_buttons()`의 TTS 토글 연결을 3개 라디오로:

```python
        # TTS 모드 토글 (GPU/CPU/끄기 — 어느 것이 눌려도 종속 위젯 상태 재계산)
        for name in ("TTSModeGpuButton", "TTSModeCpuButton", "TTSModeOffButton"):
            rb = getattr(self.w, name, None)
            if rb:
                rb.toggled.connect(self.on_tts_mode_toggled)
```

- `on_tts_enable_toggled`를 `on_tts_mode_toggled`로 교체:

```python
    def on_tts_mode_toggled(self):
        """TTS 모드(GPU/CPU/끄기)에 따라 관련 UI를 활성화/비활성화합니다."""
        enabled = (getattr(self.w, "TTSModeGpuButton", None) and self.w.TTSModeGpuButton.isChecked()) or \
                  (getattr(self.w, "TTSModeCpuButton", None) and self.w.TTSModeCpuButton.isChecked())
        self._update_tts_ui_state(bool(enabled))
```

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/ -q` → 전부 PASS (개수 보고)
UI 로드 검증 스크립트 재실행 → `UI OK`

- [ ] **Step 6: 커밋**

```bash
git add Ui/untitled.ui Ui/config_binding.py Ui/system_controller.py tests/test_ui_controllers.py
git commit -m "feat: TTS 모드 라디오 3개(GPU/CPU/끄기)로 교체 + 설정 라운드트립"
```

---

### Task 3: 검증 (CPU 모드 실기동 스모크)

**Files:** 없음

- [ ] **Step 1: CPU 모드 서버 실기동**

```powershell
# Core/GptSoVits에서 -d cpu로 기동해 providers 로그 확인 후 즉시 종료
Set-Location Core\GptSoVits
$p = Start-Process -FilePath python -ArgumentList "api_v2.py","-a","127.0.0.1","-p","9881","-d","cpu" -PassThru -NoNewWindow -RedirectStandardOutput "$env:TEMP\tts_cpu_smoke.log"
Start-Sleep -Seconds 25
Stop-Process -Id $p.Id -Force
Get-Content "$env:TEMP\tts_cpu_smoke.log" | Select-Object -First 10
Set-Location ..\..
```

Expected: 로그에 `providers: ['CPUExecutionProvider']` (WebGPU 미포함) + `✅ ONNX 백엔드로 기동 (device=cpu)`.

- [ ] **Step 2: 자동 모드 회귀**

같은 방식으로 `-d auto` (또는 인자 생략) 기동 → `providers: ['WebGpuExecutionProvider', 'CPUExecutionProvider']` 확인.

- [ ] **Step 3: 전체 테스트 최종**

Run: `python -m pytest tests/ -q` → 전부 PASS

---

## 자체 검토

- 스펙 2장(데이터 표현)→Task 1 Step 3-4, 3장(기동)→Task 1 Step 5-6, 4장(UI)→Task 2, 7장(테스트)→각 태스크 Step + Task 3. 커버리지 완전.
- 순서 안전성: Task 1 시점에 config_binding은 여전히 TTS_ENABLE 키를 쓰지만 _apply의 레거시 해석 덕에 라운드트립이 2단으로 동작 — 중간 커밋도 그린. Task 2에서 3단 완성.
- 타입 일관성: TTS_MODE는 전 구간 int(0/1/2), DB 컬럼도 int.
