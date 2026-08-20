# 순정모드(LoRA on/off) + LoRA/mmproj 기동 검증 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** LLM 탭에 "순정모드"(LoRA 제외 구동) 라디오 버튼을 추가하고, 서버 기동 시 mmproj(필수)/LoRA(선택) 파일 검증을 도입한다.

**Architecture:** 검증의 단일 진실 공급원은 `Core/LlamaCpp/server.py`(실패 시 exit 1 → 기존 `_handle_unexpected_exit`가 UI를 "오류 발생"으로 정지). 순정모드는 UI 라디오 → config.json `STOCK_MODE` / DB `llm_stock_mode` → `server_control`이 `--lora_path` 전달을 생략하는 흐름. DB 컬럼은 `sql_schema.EXPECTED_SCHEMA`에 추가하면 SQL 탭 "SQL 테이블 등록" 버튼이 멱등 프로비저닝한다.

**Tech Stack:** Python, PyQt5 (uic.loadUi + untitled.ui), FastAPI(llama-cpp-python 서버), MySQL, pytest.

**Spec:** `docs/superpowers/specs/2026-07-21-stock-mode-lora-mmproj-validation-design.md`

**실행 환경 주의:**
- 이 리포는 홈 디렉터리가 git 루트다. `git add`는 반드시 **상대 경로**로. `git status`/`commit`이 느릴 수 있으니 타임아웃을 넉넉히(5분+) 잡고, 타임아웃이 나도 실제로는 커밋이 완료됐을 수 있으므로 재시도 전에 `git log --oneline -1`로 먼저 확인한다.
- 테스트 실행: 프로젝트 루트(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `python -m pytest tests/<파일> -v`.

---

## File Structure

| 파일 | 역할 | 변경 |
| --- | --- | --- |
| `Core/server_config.py` | config.json → 전역 설정 매핑 | `LLM.STOCK_MODE` 추가 |
| `Core/LlamaCpp/server.py` | LLM 서버 | `_validate_startup_files()` 신설, `_build_chat_handler` 폴백 제거(에러 종료) |
| `Ui/server_control.py` | 서버 프로세스 런처 | `collect_model_path_args()` 신설(순정모드 게이팅), start()에서 사용 |
| `Ui/untitled.ui` | UI 레이아웃 | LoRA 행에 순정모드 라벨+라디오 쌍 추가 |
| `Ui/config_binding.py` | 설정 ↔ 위젯 매핑 | STOCK_MODE 저장/로드 |
| `Core/sql_schema.py` | DB 스키마 명세/프로비저닝 | `llm_stock_mode` 컬럼 + 기본값 INSERT |
| `Core/sql.py` | DB 저장/조회 | fetch/UPSERT/기본값 INSERT에 `llm_stock_mode` |
| 테스트 | `tests/test_server_config.py`, `tests/test_llamacpp_server.py`, `tests/test_server_control.py`, `tests/test_ui_controllers.py`, `tests/test_ui_layout.py`, `tests/test_sql_register.py`, `tests/test_sql_filter.py` | 각 태스크 참조 |

---

### Task 1: server_config에 STOCK_MODE 추가

**Files:**
- Modify: `Core/server_config.py:34` (LLM 클래스), `Core/server_config.py:133` (_apply)
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_config.py` 끝에 추가 (기존 `restore_config_after` 픽스처 재사용):

```python
def test_stock_mode_defaults_to_false(restore_config_after):
    """순정모드 키가 없으면 기본 꺼짐(LoRA 포함 구동)이어야 한다."""
    server_config._apply({})
    assert server_config.LLM.STOCK_MODE is False


def test_stock_mode_loaded_from_config(restore_config_after):
    server_config._apply({"STOCK_MODE": True})
    assert server_config.LLM.STOCK_MODE is True
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_config.py -v -k stock_mode`
Expected: FAIL — `AttributeError: type object 'LLM' has no attribute 'STOCK_MODE'`

- [ ] **Step 3: 최소 구현**

`Core/server_config.py`의 LLM 클래스, `LORA_PATH` 줄 바로 아래에:

```python
    STOCK_MODE = False          # 순정모드: True면 LoRA 제외(베이스만)로 구동
```

`_apply()`의 `LLM.LORA_PATH = ...` 줄 바로 아래에:

```python
    LLM.STOCK_MODE = bool(data.get("STOCK_MODE", False))
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: add LLM.STOCK_MODE config flag for LoRA-off stock mode"
```

---

### Task 2: server.py 기동 파일 검증 함수

**Files:**
- Modify: `Core/LlamaCpp/server.py` (함수 신설 + 메인 블록 line 318 부근)
- Test: `tests/test_llamacpp_server.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_server.py` 끝에 추가 (기존 `server_module` 픽스처 재사용):

```python
def test_validate_startup_files_exits_when_mmproj_unresolved(server_module):
    """mmproj는 필수: 자동 탐색까지 실패해 경로가 None이면 기동을 중단해야 한다.
    (기존의 '텍스트 전용 폴백' 제거)"""
    with pytest.raises(SystemExit) as excinfo:
        server_module._validate_startup_files(None, None)
    assert excinfo.value.code == 1


def test_validate_startup_files_exits_when_mmproj_file_missing(server_module, tmp_path):
    with pytest.raises(SystemExit) as excinfo:
        server_module._validate_startup_files(str(tmp_path / "no-such-mmproj.gguf"), None)
    assert excinfo.value.code == 1


def test_validate_startup_files_exits_when_lora_file_missing(server_module, tmp_path):
    """LoRA가 '지정'됐는데 파일이 없으면 에러 종료해야 한다."""
    mmproj = tmp_path / "mmproj.gguf"
    mmproj.write_bytes(b"x")
    with pytest.raises(SystemExit) as excinfo:
        server_module._validate_startup_files(str(mmproj), str(tmp_path / "no-such.lora.gguf"))
    assert excinfo.value.code == 1


def test_validate_startup_files_passes_without_lora(server_module, tmp_path):
    """LoRA 미지정(None/빈값)이면 베이스만 로드하는 정상 경로다."""
    mmproj = tmp_path / "mmproj.gguf"
    mmproj.write_bytes(b"x")
    server_module._validate_startup_files(str(mmproj), None)  # 예외 없어야 함
    server_module._validate_startup_files(str(mmproj), "")


def test_validate_startup_files_passes_with_existing_lora(server_module, tmp_path):
    mmproj = tmp_path / "mmproj.gguf"
    mmproj.write_bytes(b"x")
    lora = tmp_path / "x.lora.gguf"
    lora.write_bytes(b"x")
    server_module._validate_startup_files(str(mmproj), str(lora))  # 예외 없어야 함
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_llamacpp_server.py -v -k validate_startup`
Expected: FAIL — `AttributeError: ... has no attribute '_validate_startup_files'`

- [ ] **Step 3: 최소 구현**

`Core/LlamaCpp/server.py`의 `_build_chat_handler` 정의 **위**에 함수 추가:

```python
def _validate_startup_files(mmproj_path: Optional[str], lora_path: Optional[str]) -> None:
    """기동 전 필수 파일 검증. 실패 시 명확한 메시지를 남기고 종료한다(exit 1).

    - mmproj는 필수: 미확보(자동 탐색 실패 포함)거나 파일이 없으면 에러.
    - LoRA는 선택: 경로가 지정된 경우에만 실존을 검증한다(미지정 = 베이스만 로드).
    """
    if not mmproj_path:
        print("❌ mmproj 파일을 찾을 수 없습니다. --mmproj_path를 지정하거나 모델 폴더에 mmproj GGUF를 두세요.")
        sys.exit(1)
    if not os.path.isfile(mmproj_path):
        print(f"❌ mmproj 파일이 존재하지 않습니다: {mmproj_path}")
        sys.exit(1)
    if lora_path and not os.path.isfile(lora_path):
        print(f"❌ LoRA 파일이 존재하지 않습니다: {lora_path}")
        sys.exit(1)
```

메인 블록(line 318 부근)에서 검증 호출을 끼워 넣는다:

```python
    mmproj_path = args.mmproj_path or find_mmproj_file(os.path.dirname(args.model_path))
    _validate_startup_files(mmproj_path, args.lora_path)
    chat_handler = _build_chat_handler(mmproj_path, args.chat_handler)
    vision_enabled = chat_handler is not None
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_llamacpp_server.py -v`
Expected: 전부 PASS (기존 테스트 포함)

- [ ] **Step 5: Commit**

```bash
git add Core/LlamaCpp/server.py tests/test_llamacpp_server.py
git commit -m "feat: validate mmproj (required) and LoRA (if set) files at LLM server startup"
```

---

### Task 3: `_build_chat_handler` 폴백 제거 (실패 = 에러 종료)

**Files:**
- Modify: `Core/LlamaCpp/server.py:81-95`
- Test: `tests/test_llamacpp_server.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_llamacpp_server.py` 끝에 추가:

```python
def test_build_chat_handler_exits_on_unknown_handler_name(server_module, tmp_path):
    """알 수 없는 핸들러 이름이면 조용한 '텍스트 전용 폴백' 대신 에러 종료해야 한다."""
    mmproj = tmp_path / "mmproj.gguf"
    mmproj.write_bytes(b"x")
    with pytest.raises(SystemExit) as excinfo:
        server_module._build_chat_handler(str(mmproj), "no-such-handler")
    assert excinfo.value.code == 1


def test_build_chat_handler_exits_when_handler_load_fails(server_module, tmp_path, monkeypatch):
    """핸들러 생성 중 예외(mmproj 파일 손상 등)도 폴백 없이 에러 종료해야 한다."""
    mmproj = tmp_path / "mmproj.gguf"
    mmproj.write_bytes(b"x")

    class BoomHandler:
        def __init__(self, **kwargs):
            raise RuntimeError("clip load failed")

    monkeypatch.setattr(server_module.llama_chat_format, "MTMDChatHandler", BoomHandler)
    with pytest.raises(SystemExit) as excinfo:
        server_module._build_chat_handler(str(mmproj), "mtmd")
    assert excinfo.value.code == 1
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_llamacpp_server.py -v -k "unknown_handler or handler_load_fails"`
Expected: FAIL — SystemExit이 발생하지 않고 None이 반환됨 (`DID NOT RAISE`)

- [ ] **Step 3: 구현 — `_build_chat_handler` 교체**

`Core/LlamaCpp/server.py:81-95`의 기존 함수 전체를 다음으로 교체:

```python
def _build_chat_handler(mmproj_path: Optional[str], handler_name: str):
    """mmproj 기반 vision chat handler를 생성한다. mmproj는 필수이므로
    (사전에 _validate_startup_files가 보장) 실패 시 폴백 없이 에러 종료한다."""
    if not mmproj_path:
        print("❌ mmproj 경로가 없습니다. (_validate_startup_files 검증이 선행되어야 합니다)")
        sys.exit(1)
    cls_name = _CHAT_HANDLER_REGISTRY.get(handler_name)
    if not cls_name or not hasattr(llama_chat_format, cls_name):
        print(f"❌ chat handler '{handler_name}'를 찾을 수 없습니다. 사용 가능: {', '.join(_CHAT_HANDLER_REGISTRY)}")
        sys.exit(1)
    handler_cls = getattr(llama_chat_format, cls_name)
    try:
        print(f"👀 Vision chat handler 로드: {cls_name} (mmproj: {mmproj_path})")
        return handler_cls(clip_model_path=mmproj_path, verbose=False)
    except Exception as e:
        print(f"❌ Vision chat handler 로드 실패: {e}")
        sys.exit(1)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_llamacpp_server.py -v`
Expected: 전부 PASS (기존 `test_build_chat_handler_*` 2건은 실존 더미 파일을 쓰므로 그대로 통과)

- [ ] **Step 5: Commit**

```bash
git add Core/LlamaCpp/server.py tests/test_llamacpp_server.py
git commit -m "feat: fail fast instead of silent text-only fallback when vision handler cannot load"
```

---

### Task 4: server_control 순정모드 게이팅

**Files:**
- Modify: `Ui/server_control.py:254-261` (start() 내 mmproj/LoRA 인자 조립)
- Test: `tests/test_server_control.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_control.py` 끝에 추가:

```python
def test_collect_model_path_args_stock_mode_excludes_lora():
    """순정모드 ON이면 LoRA 경로가 저장돼 있어도 --lora_path를 전달하지 않는다."""
    from Ui.server_control import collect_model_path_args
    args = collect_model_path_args("D:/m/mmproj.gguf", "D:/m/x.lora.gguf", stock_mode=True)
    assert "--lora_path" not in args
    assert args == ["--mmproj_path", "D:/m/mmproj.gguf"]


def test_collect_model_path_args_passes_lora_when_stock_mode_off():
    from Ui.server_control import collect_model_path_args
    args = collect_model_path_args("D:/m/mmproj.gguf", "D:/m/x.lora.gguf", stock_mode=False)
    assert args == ["--mmproj_path", "D:/m/mmproj.gguf", "--lora_path", "D:/m/x.lora.gguf"]


def test_collect_model_path_args_omits_lora_when_unset():
    """순정모드 OFF + LoRA 미선택 = LoRA 없이 구동 (에러 아님, --lora_path 미전달)."""
    from Ui.server_control import collect_model_path_args
    args = collect_model_path_args("D:/m/mmproj.gguf", "", stock_mode=False)
    assert "--lora_path" not in args


def test_collect_model_path_args_omits_mmproj_when_unset():
    """빈 mmproj는 인자 미전달 → server.py 자동 탐색에 위임 (탐색 실패 시 server.py가 에러 종료)."""
    from Ui.server_control import collect_model_path_args
    assert collect_model_path_args("", "", stock_mode=False) == []
    assert collect_model_path_args(None, None, stock_mode=True) == []
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_control.py -v -k collect_model_path_args`
Expected: FAIL — `ImportError: cannot import name 'collect_model_path_args'`

- [ ] **Step 3: 구현**

`Ui/server_control.py`에 모듈 수준 함수 추가 (`init_server_settings` 함수 아래):

```python
def collect_model_path_args(mmproj_path, lora_path, stock_mode: bool) -> list:
    """LLM 서버 기동 인자 중 mmproj/LoRA 경로 부분을 조립한다.

    - mmproj: UI 지정값이 있을 때만 전달 (없으면 server.py가 모델 폴더에서 자동 탐색,
      탐색 실패 시 server.py가 에러 종료한다 — mmproj는 필수).
    - LoRA: 순정모드면 저장된 경로를 무시하고 전달하지 않는다(베이스만 로드).
      순정모드가 아니고 경로가 있으면 전달하며, 파일 실존 검증은 server.py가 한다.
    """
    args = []
    mmproj = str(mmproj_path or "").strip()
    if mmproj:
        args.extend(["--mmproj_path", mmproj])
    if stock_mode:
        return args
    lora = str(lora_path or "").strip()
    if lora:
        args.extend(["--lora_path", lora])
    return args
```

`start()`의 기존 mmproj/LoRA 블록(`Ui/server_control.py:254-261`)을 다음으로 교체:

```python
        # mmproj(비전)와 LoRA 경로 인자. 순정모드면 LoRA를 제외하고 베이스만 구동한다.
        stock_mode = bool(getattr(server_config.LLM, "STOCK_MODE", False))
        if stock_mode:
            logger.info("순정모드: LoRA를 제외하고 구동합니다.")
        llama_args.extend(collect_model_path_args(
            getattr(server_config.LLM, "MMPROJ_PATH", ""),
            getattr(server_config.LLM, "LORA_PATH", ""),
            stock_mode,
        ))
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_control.py -v`
Expected: 전부 PASS

- [ ] **Step 5: Commit**

```bash
git add Ui/server_control.py tests/test_server_control.py
git commit -m "feat: stock mode skips --lora_path when launching LLM server"
```

---

### Task 5: 순정모드 라디오 UI + config_binding 저장/로드

**Files:**
- Modify: `Ui/untitled.ui` (loraRowLayout, line 451-466 LoraFindButton item 뒤)
- Modify: `Ui/config_binding.py` (`_apply_llm_tts_ui` line 227-229 뒤, `save_config` data dict line 345 뒤)
- Test: `tests/test_ui_controllers.py`, `tests/test_ui_layout.py`

- [ ] **Step 1: 실패하는 테스트 작성 — 로드/저장**

`tests/test_ui_controllers.py`에 헬퍼와 테스트 추가:

```python
def _fake_controller_with_stock_radios(qapp, monkeypatch):
    """_apply_llm_tts_ui의 순정모드 라디오 반영을 검증하는 가짜 self.
    .ui 기본값 재현: StockModeButtonNo 체크(=LoRA 포함 구동)."""
    parent = QWidget()
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    no.setChecked(True)

    w = SimpleNamespace(StockModeButtonYes=yes, StockModeButtonNo=no)
    monkeypatch.setattr(config_binding, "set_widget_text", lambda root, name, text: None)
    fake_self = SimpleNamespace(w=w, _sync_tts_ui=lambda: None)
    import types
    fake_self.set_model_path = types.MethodType(ConfigBinder.set_model_path, fake_self)
    fake_self.get_model_path = types.MethodType(ConfigBinder.get_model_path, fake_self)
    return fake_self, yes, no, parent


def test_apply_llm_tts_ui_sets_stock_mode_from_json_key(qapp, monkeypatch):
    fake_self, yes, no, _keep = _fake_controller_with_stock_radios(qapp, monkeypatch)

    ConfigBinder._apply_llm_tts_ui(fake_self, {"STOCK_MODE": True})

    assert yes.isChecked()


def test_apply_llm_tts_ui_sets_stock_mode_from_db_key(qapp, monkeypatch):
    """DB(serverSettings)는 llm_stock_mode를 0/1 정수로 준다."""
    fake_self, yes, no, _keep = _fake_controller_with_stock_radios(qapp, monkeypatch)

    ConfigBinder._apply_llm_tts_ui(fake_self, {"llm_stock_mode": 1})
    assert yes.isChecked()

    ConfigBinder._apply_llm_tts_ui(fake_self, {"llm_stock_mode": 0})
    assert no.isChecked()


def test_apply_llm_tts_ui_preserves_stock_mode_without_key(qapp, monkeypatch):
    """구버전 config/DB 응답에 키가 없으면 기존 라디오 상태를 건드리지 않는다."""
    fake_self, yes, no, _keep = _fake_controller_with_stock_radios(qapp, monkeypatch)
    yes.setChecked(True)

    ConfigBinder._apply_llm_tts_ui(fake_self, {})

    assert yes.isChecked()


def test_save_config_writes_stock_mode_key(qapp, monkeypatch, tmp_path):
    """저장/로드 왕복: 순정모드 '네' 체크 상태로 저장하면 config.json에 STOCK_MODE=true."""
    import json as json_mod
    parent = QWidget()
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    yes.setChecked(True)

    w = SimpleNamespace(StockModeButtonYes=yes, StockModeButtonNo=no)
    cfg_path = tmp_path / "config.json"
    monkeypatch.setattr(config_binding, "CONFIG_PATH", str(cfg_path))

    class FakeDB:
        def save_command(self):
            return True
        def close(self):
            pass
    monkeypatch.setattr(config_binding, "MySQLManager", FakeDB)

    fake_self = SimpleNamespace(
        w=w,
        gpu=SimpleNamespace(collect_gpu_settings=lambda: ("0", "", [], 0, 0)),
        ctrl=SimpleNamespace(status=lambda: "stopped"),
        load_config=lambda: None,
    )
    import types
    fake_self.get_model_path = types.MethodType(ConfigBinder.get_model_path, fake_self)

    ConfigBinder.save_config(fake_self)

    data = json_mod.loads(cfg_path.read_text(encoding="utf-8"))
    assert data["STOCK_MODE"] is True
```

`tests/test_ui_layout.py` 끝에 추가:

```python
def test_stock_mode_radios_exist_with_no_as_default(main_ui):
    """순정모드 라디오 쌍이 LLM 탭에 존재하고, 기본값은 '아니오'(LoRA 포함)여야 한다."""
    assert main_ui.StockModeButtonYes is not None
    assert main_ui.StockModeButtonNo.isChecked()
    assert not main_ui.StockModeButtonYes.isChecked()
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_ui_controllers.py tests/test_ui_layout.py -v -k stock_mode`
Expected: FAIL — `_apply_llm_tts_ui`가 라디오를 바꾸지 않음 / `AttributeError: StockModeButtonYes`

- [ ] **Step 3: untitled.ui에 라디오 추가**

`Ui/untitled.ui`의 loraRowLayout 안, `LoraFindButton` widget을 감싼 `</item>`(line 466) **뒤·`</layout>` 앞**에 삽입:

```xml
            <item>
             <widget class="QLabel" name="StockModeLabel">
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;순정모드: LoRA를 제외하고 베이스 모델만으로 구동합니다. LoRA 경로는 지워지지 않고 보존됩니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="text">
               <string>순정모드</string>
              </property>
             </widget>
            </item>
            <item>
             <widget class="QWidget" name="StockModeGroup" native="true">
              <layout class="QHBoxLayout" name="stockModeYesNoLayout">
               <item>
                <widget class="QRadioButton" name="StockModeButtonYes">
                 <property name="toolTip">
                  <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;LoRA를 제외하고 순정(베이스)으로 구동합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
                 </property>
                 <property name="text">
                  <string>네</string>
                 </property>
                 <property name="checkable">
                  <bool>true</bool>
                 </property>
                </widget>
               </item>
               <item>
                <widget class="QRadioButton" name="StockModeButtonNo">
                 <property name="toolTip">
                  <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;LoRA를 포함해서 구동합니다 (기본).&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
                 </property>
                 <property name="text">
                  <string>아니오</string>
                 </property>
                 <property name="checkable">
                  <bool>true</bool>
                 </property>
                 <property name="checked">
                  <bool>true</bool>
                 </property>
                </widget>
               </item>
              </layout>
             </widget>
            </item>
```

(두 라디오는 같은 부모 `StockModeGroup` 안에 있어 autoExclusive로 상호 배타 — `MemorySummaryGroup`과 동일 패턴.)

- [ ] **Step 4: config_binding 저장/로드 배선**

`Ui/config_binding.py` `_apply_llm_tts_ui`의 LoRA 경로 블록(line 227-229) 바로 아래에:

```python
        # 순정모드(LoRA 제외 구동) 라디오. 키가 없으면 기존 UI 상태를 보존한다.
        set_radio(("StockModeButtonYes", "StockModeButtonNo"),
                  data.get("STOCK_MODE", data.get("llm_stock_mode")))
```

`save_config`의 data dict, `"LORA_PATH": ...` 줄(line 345) 바로 아래에:

```python
            "STOCK_MODE": get_radio("StockModeButtonYes", "StockModeButtonNo", False),
```

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/test_ui_controllers.py tests/test_ui_layout.py -v`
Expected: 전부 PASS

- [ ] **Step 6: Commit**

```bash
git add Ui/untitled.ui Ui/config_binding.py tests/test_ui_controllers.py tests/test_ui_layout.py
git commit -m "feat: add stock-mode (LoRA off) radio pair to LLM tab with config round-trip"
```

---

### Task 6: DB 스키마/저장/조회에 llm_stock_mode 추가

**Files:**
- Modify: `Core/sql_schema.py:78` (EXPECTED_SCHEMA), `Core/sql_schema.py:96-113` (INSERT_DEFAULT_SERVER_SETTINGS_SQL)
- Modify: `Core/sql.py:299` (fetch_llm_settings), `Core/sql.py:407` (insert_default values), `Core/sql.py:479-546` (save_command)
- Test: `tests/test_sql_register.py`, `tests/test_sql_filter.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_sql_register.py`의 `test_expected_schema_covers_all_code_columns`에서 `required` 집합에 세 컬럼 추가 (기존 누락 2개 포함):

```python
        "llm_mmproj_path", "llm_lora_path", "llm_stock_mode",
```

(`"llm_gpu_layers", ...` 줄 뒤 아무 곳에나 삽입.)

`tests/test_sql_filter.py` 끝에 추가 (기존 `FakeCursor`/`_make_db` 재사용):

```python
def test_save_command_includes_stock_mode_column(monkeypatch):
    """save_command UPSERT에 llm_stock_mode 컬럼·값·UPDATE 절이 포함되어야 한다."""
    captured = {}

    class CapturingCursor(FakeCursor):
        def execute(self, query, params=None):
            captured["query"] = query
            captured["params"] = params

    cursor = CapturingCursor()
    db = _make_db(monkeypatch, cursor)

    assert db.save_command() is True
    assert "llm_stock_mode" in captured["query"].split("VALUES")[0]  # 컬럼 목록
    assert "llm_stock_mode = VALUES(llm_stock_mode)" in captured["query"]  # UPDATE 절
    # 컬럼 수(id 제외)와 placeholder·값 개수 일치 (기존 정합성 검사와 동일 방식)
    n_cols = captured["query"].split("VALUES")[0].count(",")
    n_placeholders = captured["query"].split("VALUES")[1].split("ON DUPLICATE")[0].count("%s")
    assert n_cols == n_placeholders
    assert len(captured["params"]) == n_placeholders
```

`tests/test_sql_register.py` 끝에 추가 (기본값 INSERT의 컬럼/플레이스홀더 정합 가드 — 컬럼 추가 시 %s 누락을 잡는다):

```python
def test_insert_default_sql_placeholders_match_columns():
    """INSERT_DEFAULT_SERVER_SETTINGS_SQL의 컬럼 수(id 제외)와 %s 수가 일치해야 한다."""
    from Core.sql_schema import INSERT_DEFAULT_SERVER_SETTINGS_SQL
    n_cols = INSERT_DEFAULT_SERVER_SETTINGS_SQL.split("VALUES")[0].count(",")  # id 뒤 콤마 수
    n_placeholders = INSERT_DEFAULT_SERVER_SETTINGS_SQL.split("VALUES")[1].count("%s")
    assert n_cols == n_placeholders
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_sql_register.py tests/test_sql_filter.py -v`
Expected: `test_expected_schema_covers_all_code_columns` FAIL (누락: llm_stock_mode), `test_save_command_includes_stock_mode_column` FAIL (count 0)

- [ ] **Step 3: sql_schema.py 수정**

`EXPECTED_SCHEMA["serverSettings"]["columns"]`의 `"llm_lora_path"` 줄 아래에:

```python
            "llm_stock_mode": "TINYINT(1) DEFAULT 0",
```

`INSERT_DEFAULT_SERVER_SETTINGS_SQL`: 컬럼 목록의 `llm_mmproj_path, llm_lora_path,`를 `llm_mmproj_path, llm_lora_path, llm_stock_mode,`로 바꾸고, VALUES 첫 줄 `VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s,`에 `%s`를 하나 추가해 `VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s,`로 만든다.

- [ ] **Step 4: sql.py 수정 (3곳)**

① `fetch_llm_settings` SELECT: `llm_lora_path, \` 줄 아래에 `llm_stock_mode, \` 추가.

② `insert_default_server_settings` values 튜플: `server_config.LLM.LORA_PATH,` 줄 아래에

```python
                    1 if server_config.LLM.STOCK_MODE else 0,
```

③ `save_command`:
- 컬럼 목록: `llm_location, llm_model_file, llm_mmproj_path, llm_lora_path,` → `llm_location, llm_model_file, llm_mmproj_path, llm_lora_path, llm_stock_mode,`
- VALUES 첫 줄: `VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s,` → `%s` 하나 추가 (13→14개)
- UPDATE 절: `llm_lora_path = VALUES(llm_lora_path), \` 아래에 `llm_stock_mode = VALUES(llm_stock_mode), \` 추가
- values 튜플: `server_config.LLM.LORA_PATH,` 아래에 `1 if server_config.LLM.STOCK_MODE else 0,` 추가

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/test_sql_register.py tests/test_sql_filter.py -v`
Expected: 전부 PASS

- [ ] **Step 6: Commit**

```bash
git add Core/sql_schema.py Core/sql.py tests/test_sql_register.py tests/test_sql_filter.py
git commit -m "feat: persist llm_stock_mode in serverSettings (schema, fetch, upsert, defaults)"
```

---

### Task 7: 전체 검증

- [ ] **Step 1: 전체 테스트 실행**

Run: `python -m pytest tests/ -v`
Expected: 전부 PASS (기존 191 + 신규 ~17)

- [ ] **Step 2: 스펙 대조**

`docs/superpowers/specs/2026-07-21-stock-mode-lora-mmproj-validation-design.md`의 검증 규칙 표 5행이 각각 구현됐는지 확인:
1. mmproj 미지정+탐색 실패 → Task 2 (`_validate_startup_files` mmproj None)
2. mmproj 파일 없음 → Task 2
3. handler 로드 실패 → Task 3
4. lora 지정+파일 없음 → Task 2
5. lora 미지정 → Task 2 (통과 테스트) + Task 4 (미전달)

- [ ] **Step 3: 잔여 사항 사용자 안내**

구현 완료 보고 시 다음을 안내한다:
- MySQL 컬럼 추가는 SQL 탭 **"SQL 테이블 등록" 버튼** 한 번으로 완료 (llm_stock_mode + 기존 미결 llm_mmproj_path/llm_lora_path 포함).
- 수동 스모크: 순정모드 ON으로 서버 기동 → LoRA 미적용 확인(스펙의 린/후야 회상 질문이 회피성 답변이면 순정 확인), OFF → LoRA 적용 확인.
