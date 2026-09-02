# LLM 모델 선택 드롭다운화 + LoRA 다운로드 등록부 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** LLM 탭의 경로 찾기/자동 선택/해제 UI를 `Models/LLM/` 폴더 드롭다운 + LoRA 드롭다운으로 바꾸고, 라이브러리 탭에 LoRA 다운로드(캐릭터 × Gemma4 사이즈, 10항목) 하위 탭을 신설한다.

**Architecture:** 순수 스캔(`Core/LlamaCpp/autoselect.py`) → 관리 API(`GET /api/models/llm`, `/api/state.lora_items`) → 웹 UI(`tabs/llm/model_select.js`, `tabs/library.js`). 저장 키(`LOCATION`·`LOCATION_MODEL`·`MMPROJ_PATH`·`MTP_PATH`·`MTP_ENABLED`·`LORA_PATH`)와 기동 검증은 그대로 두고, 순정 모드(`STOCK_MODE`)만 "LoRA 없음"으로 흡수해 제거한다. LoRA 다운로드는 기존 `hf_files` 잡(`HfFilesJob`)에 미업로드 가드를 더해 재사용한다.

**Tech Stack:** Python 3.13 / FastAPI(관리 서버) / SQLite / 바닐라 ES 모듈 JS / pytest. 스펙: `docs/superpowers/specs/2026-09-02-llm-model-dropdown-design.md`.

**작업 규칙(이 저장소 공통):**
- 모든 명령은 `OpenMascotAI_Server/`에서 실행. 테스트는 `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider <경로>`.
- 커밋 메시지는 한국어, 본문 끝에 아래 두 줄을 붙인다.
  ```
  Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_016P2UPDUcp4VjfkacNptJGL
  ```
- 파일은 UTF-8·LF. 주석·문서는 한국어.
- 웹 UI는 pytest로 실행할 수 없다 — 계약 문자열을 `tests/test_web_ui_static.py`·`tests/manager/test_registry.py`로 고정한다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `Core/LlamaCpp/autoselect.py` (수정) | 폴더 스캔 순수 함수: `list_lora_files`·`describe_model_folder`·`list_model_folders`·`is_under` 추가 |
| `Core/manager/routes/system.py` (수정) | `GET /api/models/llm` 추가, `POST /api/models/autoselect` 삭제, `/api/state`에 `lora_items` |
| `Core/runtime/server_config.py`·`Core/db/sql_schema.py`·`Core/db/sql_settings.py` (수정) | `STOCK_MODE`/`llm_stock_mode` 제거(소멸 컬럼) |
| `Core/manager/supervisor_launch.py`·`Core/ai/llm_handler.py` (수정) | 순정 = `LORA_PATH == ""` |
| `Core/manager/registry.py` (수정) | LoRA 상수·`lora_filename`·`build_lora_items`·`lora_items_payload` |
| `Core/manager/download_jobs.py`·`Core/manager/downloads.py` (수정) | `HfFilesJob` 미업로드 가드, LoRA 잡 배선 |
| `Ui/web/js/tabs/llm/model_select.js` (신설) | 모델·LoRA 드롭다운 상태·렌더·수집 |
| `Ui/web/js/tabs/llm/model_paths.js` (축소) | 경로 문자열 유틸만 남김(참조 음성 탭이 씀) |
| `Ui/web/js/tabs/llm.js` (수정) | 모델 지정 카드 교체, 찾기/자동 선택/해제 제거 |
| `Ui/web/js/tabs/library.js` (수정) | LoRA 하위 탭(서버 `lora_items`로 렌더) |
| `README.md` (수정) | LLM 탭·LoRA 탭 설명 |
| 테스트 | `tests/ai/test_model_autoselect.py`, `tests/manager/test_manager_app.py`, `tests/manager/test_registry.py`, `tests/test_model_registrys.py`, `tests/manager/test_downloads.py`, `tests/ai/test_asr_registry.py`, `tests/runtime/test_server_config.py`, `tests/db/test_sql_register.py`, `tests/db/test_sql_filter.py`, `tests/manager/test_db_service.py`, `tests/manager/test_supervisor.py`, `tests/ai/test_llm_handler_jarvis.py`, `tests/test_web_ui_static.py` |

---

### Task 1: 폴더 스캔 순수 함수 (`autoselect.py`)

**Files:**
- Modify: `Core/LlamaCpp/autoselect.py`
- Test: `tests/ai/test_model_autoselect.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/ai/test_model_autoselect.py` 끝에 추가

```python
from Core.LlamaCpp.autoselect import (
    describe_model_folder, is_under, list_lora_files, list_model_folders,
)


# ── 드롭다운용 폴더 스캔 (스펙 2026-09-02 llm-model-dropdown §2-1) ──────────

def test_list_lora_files_returns_all_sorted_and_excludes_mtp(tmp_path):
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")
    _touch(folder / "zeta.lora.gguf")
    _touch(folder / "alpha.lora.gguf")
    _touch(folder / "model.lora.mtp.gguf")     # mtp가 가져간다
    names = [os.path.basename(p) for p in list_lora_files(str(folder))]
    assert names == ["alpha.lora.gguf", "zeta.lora.gguf"]
    assert list_lora_files(str(tmp_path / "none")) == []
    assert list_lora_files("") == []


def test_describe_model_folder_ok(tmp_path):
    folder = tmp_path / "Gemma4_31b"
    folder.mkdir()
    _touch(folder / "gemma-4-31b-it-qat-q4_0.gguf")
    _touch(folder / "mmproj-F16.gguf")
    _touch(folder / "lucia-gemma4_31b.lora.gguf")
    d = describe_model_folder(str(folder))
    assert d["id"] == "Gemma4_31b" and d["folder"] == str(folder)
    assert d["model_file"] == "gemma-4-31b-it-qat-q4_0.gguf"      # 파일명만
    assert os.path.basename(d["mmproj"]) == "mmproj-F16.gguf"    # 절대경로
    assert d["mtp"] is None
    assert d["loras"] == [{"name": "lucia-gemma4_31b.lora.gguf",
                           "path": str(folder / "lucia-gemma4_31b.lora.gguf")}]
    assert d["status"] == "ok" and d["problem"] == ""


def test_describe_model_folder_reports_missing_core_then_mmproj(tmp_path):
    empty = tmp_path / "Empty"
    empty.mkdir()
    d = describe_model_folder(str(empty))
    assert d["status"] == "invalid" and d["problem"] == "코어 GGUF 없음"
    assert d["model_file"] is None and d["loras"] == []

    no_mmproj = tmp_path / "NoMmproj"
    no_mmproj.mkdir()
    _touch(no_mmproj / "core.gguf")
    d = describe_model_folder(str(no_mmproj))
    assert d["status"] == "invalid" and d["problem"] == "mmproj GGUF 없음"
    assert d["model_file"] == "core.gguf"


def test_list_model_folders_lists_dirs_only_sorted_and_skips_hidden(tmp_path):
    root = tmp_path / "LLM"
    (root / "Zeta").mkdir(parents=True)
    (root / "Alpha").mkdir()
    (root / ".hidden").mkdir()
    _touch(root / "stray.gguf")                 # 루트 바로 아래 파일은 무시
    _touch(root / "Alpha" / "core.gguf")
    _touch(root / "Alpha" / "mmproj.gguf")
    out = list_model_folders(str(root))
    assert [d["id"] for d in out] == ["Alpha", "Zeta"]
    assert out[0]["status"] == "ok" and out[1]["status"] == "invalid"
    assert list_model_folders(str(tmp_path / "missing")) == []
    assert list_model_folders("") == []


def test_is_under_normalizes_case_and_separators(tmp_path):
    root = tmp_path / "Models" / "LLM"
    (root / "A").mkdir(parents=True)
    assert is_under(str(root / "A"), str(root)) is True
    assert is_under(str(root / "A").replace("\\", "/").upper(), str(root)) is True
    assert is_under(str(root), str(root)) is False                # 루트 자신은 하위가 아니다
    assert is_under(str(tmp_path / "Models" / "LLM2" / "A"), str(root)) is False   # 접두 문자열 함정
    assert is_under("", str(root)) is False
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/ai/test_model_autoselect.py`
Expected: `ImportError: cannot import name 'describe_model_folder'`

- [ ] **Step 3: 구현** — `Core/LlamaCpp/autoselect.py` 끝에 추가(`resolve_model_folder` 아래). 모듈 docstring 첫 줄 뒤에 한 줄도 덧붙인다.

모듈 docstring 수정(맨 위):
```python
"""'자동 선택'용: 선택한 폴더에서 코어 모델/mmproj/LoRA/MTP GGUF를 규칙 기반으로 찾는다.
2026-09-02부터는 관리 UI의 모델 드롭다운(GET /api/models/llm)이 이 규칙으로 Models/LLM/ 하위 폴더를 나열한다.
```

끝에 추가:
```python
def list_lora_files(folder: str) -> list:
    """폴더 안의 LoRA GGUF 전부(파일명 정렬) — 'lora'가 있고 'mtp'는 없는 *.gguf.
    _find_lora_gguf가 돌려주는 첫 번째와 같은 규칙이며, 드롭다운은 전부를 보여준다."""
    if not folder or not os.path.isdir(folder):
        return []
    return sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if _is_lora_name(os.path.basename(f)) and not _is_mtp_name(os.path.basename(f))
    )


def describe_model_folder(folder: str) -> dict:
    """모델 드롭다운 한 항목 — 코어/mmproj/MTP 배정 + LoRA 목록 + 선택 가능 여부.

    model_file은 파일명만(저장 키 LOCATION_MODEL 형식), mmproj/mtp/loras[].path는 절대경로
    (MMPROJ_PATH·MTP_PATH·LORA_PATH 형식). 코어가 없으면 "코어 GGUF 없음", mmproj가 없으면
    "mmproj GGUF 없음"으로 invalid — 기동 검증(resolve_model_files)이 mmproj를 필수로 보기 때문.
    """
    picked = resolve_model_folder(folder)
    loras = [{"name": os.path.basename(p), "path": p} for p in list_lora_files(folder)]
    if not picked["model_file"]:
        status, problem = "invalid", "코어 GGUF 없음"
    elif not picked["mmproj"]:
        status, problem = "invalid", "mmproj GGUF 없음"
    else:
        status, problem = "ok", ""
    return {
        "id": os.path.basename(os.path.normpath(folder)) if folder else "",
        "folder": folder,
        "model_file": os.path.basename(picked["model_file"]) if picked["model_file"] else None,
        "mmproj": picked["mmproj"],
        "mtp": picked["mtp"],
        "loras": loras,
        "status": status,
        "problem": problem,
    }


def list_model_folders(root: str) -> list:
    """root(Models/LLM) 바로 아래 디렉터리를 이름순으로 describe한다. 숨김(.) 폴더·파일은 제외.
    루트가 없으면 빈 목록(오류 아님 — 아직 아무 모델도 받지 않은 신규 설치)."""
    if not root or not os.path.isdir(root):
        return []
    out = []
    for name in sorted(os.listdir(root)):
        if name.startswith("."):
            continue
        folder = os.path.join(root, name)
        if os.path.isdir(folder):
            out.append(describe_model_folder(folder))
    return out


def is_under(path: str, root: str) -> bool:
    """path가 root의 하위 경로인지 — 대소문자·구분자·정션(realpath) 차이를 무시한다.
    root 자신은 하위가 아니며, 'LLM2'처럼 접두 문자열만 같은 형제 폴더도 하위가 아니다."""
    if not path or not root:
        return False
    p = os.path.normcase(os.path.realpath(path))
    r = os.path.normcase(os.path.realpath(root))
    return p != r and p.startswith(r.rstrip(os.sep) + os.sep)
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/ai/test_model_autoselect.py`
Expected: 전부 PASS(기존 10 + 신규 5).

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/autoselect.py tests/ai/test_model_autoselect.py
git commit -m "feat(llamacpp): 모델 드롭다운용 폴더 스캔 — describe_model_folder·list_model_folders·list_lora_files·is_under"
```

---

### Task 2: `GET /api/models/llm` 라우트 + `autoselect` 라우트 삭제

**Files:**
- Modify: `Core/manager/routes/system.py`
- Test: `tests/manager/test_manager_app.py` (`test_models_autoselect` 교체, 737행 부근)

- [ ] **Step 1: 실패하는 테스트 작성** — `test_models_autoselect` 함수를 통째로 아래로 교체

```python
def test_models_llm_lists_download_root_folders(tmp_path, monkeypatch):
    """GET /api/models/llm — DOWNLOAD_DIR/LLM 하위 폴더를 나열하고, 설정 경로가 그 안이면 external=null."""
    root = tmp_path / "Models" / "LLM"
    good = root / "Gemma4_31b"
    good.mkdir(parents=True)
    (good / "model-Q4_0.gguf").write_bytes(b"x")
    (good / "mmproj-model.gguf").write_bytes(b"x")
    (good / "lucia-gemma4_31b.lora.gguf").write_bytes(b"x")
    (root / "Broken").mkdir()
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(good))
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/models/llm").json()
    assert body["root"] == str(root)
    assert [m["id"] for m in body["models"]] == ["Broken", "Gemma4_31b"]
    gemma = body["models"][1]
    assert gemma["status"] == "ok" and gemma["model_file"] == "model-Q4_0.gguf"
    assert gemma["loras"][0]["name"] == "lucia-gemma4_31b.lora.gguf"
    assert body["models"][0]["status"] == "invalid"
    assert body["external"] is None


def test_models_llm_reports_external_location(tmp_path, monkeypatch):
    """설정 LOCATION이 Models/LLM 밖이면 '(외부) 폴더명' 항목으로 덧붙인다 — 기존 사용자의 경로가 계속 보이게."""
    ext = tmp_path / "elsewhere" / "qwen"
    ext.mkdir(parents=True)
    (ext / "core.gguf").write_bytes(b"x")
    (ext / "mmproj.gguf").write_bytes(b"x")
    monkeypatch.setattr(server_config.LLM, "LOCATION", str(ext))
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/models/llm").json()
    assert body["models"] == []                       # Models/LLM 이 아직 없음 → 빈 목록(오류 아님)
    assert body["external"]["id"] == "(외부) qwen"
    assert body["external"]["folder"] == str(ext) and body["external"]["status"] == "ok"


def test_models_autoselect_route_is_gone(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/models/autoselect", json={"folder": "x"}).status_code == 404
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/manager/test_manager_app.py -k "models_llm or autoselect_route"`
Expected: 3 FAILED (404 / 200).

- [ ] **Step 3: 구현** — `Core/manager/routes/system.py`

import 블록에 추가:
```python
import Core.runtime.server_config as server_config
```

헤더 주석 3행을 다음으로:
```python
# 상태 조회·서버 제어·파일 선택기·LLM 모델 목록·종료 (Core/manager/app.py에서 분리).
```

`@router.post("/api/models/autoselect")` 핸들러(3줄)를 삭제하고 그 자리에:
```python
    # ── LLM 모델 목록 (LLM 탭 드롭다운, 스펙 2026-09-02 llm-model-dropdown §2-1) ──
    @router.get("/api/models/llm")
    async def models_llm():
        """Models/LLM/ 하위 폴더 나열 + 현재 설정이 그 밖이면 '(외부)' 항목.
        스캔은 순수 함수(autoselect)에 두고 여기서는 외부 판정만 한다."""
        from Core.LlamaCpp.autoselect import describe_model_folder, is_under, list_model_folders
        root = os.path.join(server_config.DOWNLOAD_DIR, "LLM")
        models = await asyncio.to_thread(list_model_folders, root)
        external = None
        location = str(server_config.LLM.LOCATION or "").strip()
        if location and not is_under(location, root):
            external = await asyncio.to_thread(describe_model_folder, location)
            external["id"] = f"(외부) {external['id']}"
        return {"root": root, "models": models, "external": external}
```

섹션 주석 `# ── 파일 선택기 / 자동 선택 ──…`을 `# ── 파일 선택기(참조 음성 탭) ──…`으로.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/manager/test_manager_app.py`
Expected: 전부 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/routes/system.py tests/manager/test_manager_app.py
git commit -m "feat(manager): GET /api/models/llm — Models/LLM 폴더 목록·외부 경로 항목, autoselect 라우트 삭제"
```

---

### Task 3: 순정 모드(`STOCK_MODE`) 제거 — 순정 = LoRA 없음

**Files:**
- Modify: `Core/runtime/server_config.py:59,199,269,367`, `Core/db/sql_schema.py`(컬럼·REMOVED_COLUMNS), `Core/db/sql_settings.py:20,87`, `Core/manager/supervisor_launch.py:107-116`, `Core/ai/llm_handler.py:275-280`
- Test: `tests/runtime/test_server_config.py`, `tests/db/test_sql_register.py`, `tests/db/test_sql_filter.py`, `tests/manager/test_db_service.py`, `tests/manager/test_supervisor.py`, `tests/ai/test_llm_handler_jarvis.py`

- [ ] **Step 1: 테스트 수정(실패하게)**

`tests/runtime/test_server_config.py`:
- 97행 `character_name="루시아", llm_stock_mode=1,` → `character_name="루시아",`
- 106행 `assert server_config.LLM.STOCK_MODE is True` → `assert not hasattr(server_config.LLM, "STOCK_MODE")   # 순정 모드는 LoRA 없음으로 흡수(2026-09-02)`
- 204행 `"CHARACTER_NAME": "루시아", "STOCK_MODE": True})` → `"CHARACTER_NAME": "루시아", "STOCK_MODE": True})   # 구버전 키는 무시된다`
- 212행 `assert snap["STOCK_MODE"] is True` → `assert "STOCK_MODE" not in snap`
- `_BOOL_SENTINELS`(223행)에서 `"STOCK_MODE": True, ` 제거.

`tests/db/test_sql_register.py`:
- 101행 필수 컬럼 목록에서 `"llm_stock_mode", ` 제거.
- 제거 대상 집합(126행 부근, `"command_search",` 아래)에 추가:
  ```python
        # 순정 모드 제거(2026-09-02) — LoRA 드롭다운 "(없음)"으로 흡수
        "llm_stock_mode",
  ```
- 소멸 컬럼 DROP 테스트(61행 부근): `conn.execute("ALTER TABLE serverSettings ADD COLUMN command_search TEXT")` 아래에
  `conn.execute("ALTER TABLE serverSettings ADD COLUMN llm_stock_mode INTEGER DEFAULT 0")`을 추가하고,
  `assert set(report["dropped"]["serverSettings"]) == {"command_feedback", "command_search"}` →
  `== {"command_feedback", "command_search", "llm_stock_mode"}`.
- 154행 docstring `LoRA 컬럼(llm_lora_path/llm_stock_mode)과 동일 패턴` → `LoRA 컬럼(llm_lora_path)과 동일 패턴`.

`tests/db/test_sql_filter.py` 131행 `monkeypatch.setattr(server_config.LLM, "STOCK_MODE", True)` 삭제, 143행 `assert row["llm_stock_mode"] == 1` → `assert "llm_stock_mode" not in row.keys()`.

`tests/manager/test_db_service.py` 235행 `assert "llm_stock_mode" in settings_cols` → `assert "llm_stock_mode" not in settings_cols   # 소멸 컬럼은 가져오기 후 ensure_schema가 DROP`.

`tests/manager/test_supervisor.py` 615~628행 테스트를 아래로 교체:
```python
@pytest.mark.parametrize("lora_path", ["X:/lora/a.gguf", ""])
def test_start_llm_resolves_with_stock_mode_off(monkeypatch, lora_path):
    """순정 모드 플래그는 사라졌다 — LoRA 제외 여부는 LORA_PATH가 비었는지로만 정해지므로
    resolve_model_files에는 항상 stock_mode=False와 설정 LORA_PATH가 그대로 간다."""
    async def run():
        resolved = _stub_llm_resolvers(monkeypatch, lora_path=lora_path)
        monkeypatch.setattr(server_config.LLM, "LORA_PATH", lora_path, raising=False)
        monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", False, raising=False)
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        _capture_spawn(sup, monkeypatch)

        assert await sup._start_llm({}, {}) is True
        assert resolved[0]["stock_mode"] is False
        assert resolved[0]["lora_override"] == lora_path
    asyncio.run(run())
```

`tests/ai/test_llm_handler_jarvis.py` 229~250행 테스트를 아래로 교체:
```python
def test_lora_override_falls_back_to_configured_lora(monkeypatch):
    """조회가 실패하면 기동 설정(LORA_PATH)으로 폴백한다 — 비었으면 어댑터 없음(순정)."""
    import Core.runtime.server_config as server_config

    def boom(url, headers=None, timeout=None):
        raise OSError("connection refused")

    monkeypatch.setattr(llm_handler.requests, "get", boom)
    monkeypatch.setattr(server_config.LLM, "LORA_PATH", "C:/models/persona.lora.gguf")
    llm_handler.reset_lora_override_cache()
    assert llm_handler._jarvis_lora_override() == [{"id": 0, "scale": 0.0}]

    monkeypatch.setattr(server_config.LLM, "LORA_PATH", "")
    llm_handler.reset_lora_override_cache()
    assert llm_handler._jarvis_lora_override() == []
    llm_handler.reset_lora_override_cache()
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/runtime/test_server_config.py tests/db tests/manager/test_db_service.py tests/manager/test_supervisor.py tests/ai/test_llm_handler_jarvis.py`
Expected: `hasattr`·`not in` 단언들이 FAIL.

- [ ] **Step 3: 구현**

`Core/runtime/server_config.py`:
- 59행 `STOCK_MODE = False …` 삭제. 그 자리에 주석: `# 순정 모드(STOCK_MODE)는 2026-09-02 제거 — LoRA 제외는 LORA_PATH가 빈 것으로 표현한다.`
- 199행 `"llm_stock_mode": "STOCK_MODE",` 삭제.
- 269행 `LLM.STOCK_MODE = bool(data.get("STOCK_MODE", False))` 삭제(구버전 스냅샷의 `STOCK_MODE` 키는 무시된다).
- 367행 `"STOCK_MODE": LLM.STOCK_MODE,` 삭제.

`Core/db/sql_schema.py`:
- `"llm_stock_mode": "INTEGER DEFAULT 0",` 삭제.
- `REMOVED_COLUMNS["serverSettings"]`를 `("command_feedback", "command_search", "llm_stock_mode")`로, 주석에 `# 순정 모드 제거(2026-09-02): LoRA 드롭다운 "(없음)"으로 흡수 — llm_stock_mode.` 추가.

`Core/db/sql_settings.py`: `SAVE_COLUMNS`에서 `"llm_stock_mode", ` 삭제(20행), 값 튜플에서 `1 if server_config.LLM.STOCK_MODE else 0,`(87행) 삭제. **순서 정합 주의** — 컬럼과 값이 같은 위치에서 빠져야 한다.

`Core/manager/supervisor_launch.py` `_resolve_llm_models` 앞부분(107~116행)을:
```python
        # 순정 모드 플래그는 없다(2026-09-02) — LoRA 제외는 LORA_PATH가 빈 것으로 표현한다.
        lora_path_cfg = str(getattr(server_config.LLM, "LORA_PATH", "") or "").strip()
        if not lora_path_cfg:
            logger.info("LoRA 없이(순정) 구동합니다.")
        mtp_enabled = bool(getattr(server_config.LLM, "MTP_ENABLED", False))
        try:
            mmproj_path, lora_path, mtp_path = resolve_model_files(
                server_config.LLM.LOCATION,
                getattr(server_config.LLM, "MMPROJ_PATH", ""),
                lora_path_cfg,
                False,
```
(이하 `# MTP 끔이면 …` 주석과 인자는 그대로.)

`Core/ai/llm_handler.py` `_configured_lora_ids`:
```python
def _configured_lora_ids() -> list:
    """llama-server 조회가 실패했을 때의 폴백 — 기동 설정으로 어댑터 수를 추정한다.
    build_server_args는 LoRA를 최대 1개(--lora-scaled)만 붙이므로 id는 0 하나뿐이다.
    LORA_PATH가 비었으면 순정(어댑터 없음)."""
    return [0] if str(getattr(server_config.LLM, "LORA_PATH", "") or "").strip() else []
```

- [ ] **Step 4: 통과 확인 + 전체**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider`
Expected: 전부 PASS. (`grep -rn "STOCK_MODE\|stock_mode" Core --include=*.py`는 `server_args.py`·`concept_gen.py`·`supervisor_launch.py`의 `False` 인자만 남아야 한다.)

- [ ] **Step 5: 커밋**

```bash
git add Core/runtime/server_config.py Core/db/sql_schema.py Core/db/sql_settings.py Core/manager/supervisor_launch.py Core/ai/llm_handler.py tests
git commit -m "refactor(server): 순정 모드(STOCK_MODE·llm_stock_mode) 제거 — LoRA 제외는 LORA_PATH 빈 값으로, 기존 DB 컬럼은 DROP"
```

---

### Task 4: LoRA 등록부 (`registry.py`)

**Files:**
- Modify: `Core/manager/registry.py`
- Test: `tests/test_model_registrys.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/test_model_registrys.py` 끝에 추가

```python
# ── LoRA 등록부 (스펙 2026-09-02 llm-model-dropdown §5) ────────────────────

def test_lora_items_cover_characters_times_sizes_in_order():
    from Core.manager.registry import (
        LORA_CHARACTERS, build_lora_items, build_default_registry, lora_filename,
    )
    items = build_lora_items()
    sizes = build_default_registry().items
    assert [c for c, _ in LORA_CHARACTERS] == ["lucia", "hiyori"]
    assert len(items) == 10
    assert [i.key for i in items][:5] == [f"Lora_lucia_{s}" for s in sizes]
    assert [i.key for i in items][5:] == [f"Lora_hiyori_{s}" for s in sizes]
    for item in items:
        _, character, size_key = item.key.split("_", 2)
        assert item.kind == "hf_files"
        assert item.files == (lora_filename(character, size_key),)
        # 저장 위치 = 해당 모델 폴더 — LLM 탭 LoRA 드롭다운이 그 폴더만 보기 때문
        assert item.save_dir == os.path.join(server_config.DOWNLOAD_DIR, "LLM", size_key)


def test_lora_filename_rule_is_character_dash_lowercase_size():
    from Core.manager.registry import LORA_FILENAME_RULE, lora_filename
    assert lora_filename("lucia", "Gemma4_31b") == "lucia-gemma4_31b.lora.gguf"
    assert lora_filename("hiyori", "Gemma4_26b_a4b") == "hiyori-gemma4_26b_a4b.lora.gguf"
    assert LORA_FILENAME_RULE == "{캐릭터}-{모델키 소문자}.lora.gguf"


def test_lora_items_are_not_in_essential_registry():
    """필수 파일 일괄 다운로드에 딸려가면 안 된다 — 선택 항목(Asr17과 같은 부류)."""
    keys = {i.key for i in build_essential_registry(system="Windows")}
    assert not any(k.startswith("Lora_") for k in keys)


def test_lora_items_payload_has_title_and_tooltip_from_rule():
    from Core.manager.registry import lora_items_payload
    payload = lora_items_payload()
    assert [p["key"] for p in payload][0] == "Lora_lucia_Gemma4_e2b"
    last = payload[-1]
    assert last["key"] == "Lora_hiyori_Gemma4_31b"
    assert last["title"] == "히요리 LoRA — Gemma4 31B"
    assert "Models/LLM/Gemma4_31b/" in last["tooltip"]
    assert "hiyori-gemma4_31b.lora.gguf" in last["tooltip"]
    assert "(미업로드)" in last["tooltip"]            # LORA_REPOS가 비어 있는 동안
    assert set(payload[0]) == {"key", "title", "tooltip"}
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/test_model_registrys.py -k lora`
Expected: `ImportError` 4건.

- [ ] **Step 3: 구현** — `Core/manager/registry.py`

`_QAT_SIZE_KEYS` 정의 바로 아래에 추가:
```python
# 사이즈 키 → 표시 라벨 (library.js ROW_TITLES의 "(QAT)" 접미 제외 부분과 같다)
_QAT_SIZE_LABELS = {
    "Gemma4_e2b": "Gemma4 E2B",
    "Gemma4_e4b": "Gemma4 E4B",
    "Gemma4_12b": "Gemma4 12B",
    "Gemma4_26b_a4b": "Gemma4 26B-A4B",
    "Gemma4_31b": "Gemma4 31B",
}
```

`build_asr_optional_item` 아래(파일 끝)에 추가:
```python
# ──────────────────────────────────────────────────────────────────────────────
# LoRA 등록부 (라이브러리 탭 "LoRA" 하위 탭) — 스펙 2026-09-02 llm-model-dropdown §5
# 캐릭터당 HF 리포 1개, 그 안에 Gemma4 사이즈별 파일 1개. 저장 위치는 해당 모델 폴더
# (Models/LLM/<사이즈 키>/)라 LLM 탭의 LoRA 드롭다운(폴더 안 *lora*.gguf)에 바로 뜬다.
# 리포 ID가 빈 문자열이면 미업로드 — 잡은 안내만 보고한다(HfFilesJob 가드).
# ──────────────────────────────────────────────────────────────────────────────
LORA_CHARACTERS = (("lucia", "루시아"), ("hiyori", "히요리"))
LORA_REPOS = {"lucia": "", "hiyori": ""}   # 업로드 후 "MelissaJ/lucia-gemma4-lora-gguf" 형태로 채운다
LORA_FILENAME_RULE = "{캐릭터}-{모델키 소문자}.lora.gguf"


def lora_filename(character: str, size_key: str) -> str:
    """LoRA GGUF 파일명 규칙 — LORA_FILENAME_RULE의 단일 구현. UI 툴팁이 이 규칙을 안내한다."""
    return f"{character}-{size_key.lower()}.lora.gguf"


def build_lora_items() -> List[EssentialItem]:
    """캐릭터 × 사이즈 순(루시아 5 → 히요리 5)의 선택 다운로드 항목 10개."""
    items: List[EssentialItem] = []
    for character, _label in LORA_CHARACTERS:
        for size_key in _QAT_SIZE_KEYS:
            items.append(EssentialItem(
                key=f"Lora_{character}_{size_key}", kind="hf_files",
                source=LORA_REPOS[character],
                save_dir=os.path.join(server_config.DOWNLOAD_DIR, "LLM", size_key),
                files=(lora_filename(character, size_key),),
            ))
    return items


def lora_items_payload() -> list:
    """관리 UI(/api/state.lora_items)가 행을 그릴 재료 — 키·제목·툴팁을 서버가 만든다
    (JS에 파일명 규칙을 중복 기재하지 않는다). 순서는 build_lora_items와 같다."""
    labels = dict(LORA_CHARACTERS)
    out = []
    for item in build_lora_items():
        _, character, size_key = item.key.split("_", 2)
        repo = item.source or "(미업로드)"
        out.append({
            "key": item.key,
            "title": f"{labels[character]} LoRA — {_QAT_SIZE_LABELS[size_key]}",
            "tooltip": (f"저장 위치: Models/LLM/{size_key}/ · 파일명: {item.files[0]} · 리포: {repo}"
                        f" · 규칙: {LORA_FILENAME_RULE}"),
        })
    return out
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/test_model_registrys.py tests/manager/test_registry.py`
Expected: PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/registry.py tests/test_model_registrys.py
git commit -m "feat(registry): LoRA 다운로드 항목 10개(루시아·히요리 × Gemma4 5사이즈) — 파일명 규칙·모델 폴더 저장·UI 페이로드"
```

---

### Task 5: LoRA 잡 배선 + `HfFilesJob` 미업로드 가드 + `/api/state.lora_items`

**Files:**
- Modify: `Core/manager/download_jobs.py:242-246`, `Core/manager/downloads.py:20-24,86-90`, `Core/manager/routes/system.py`(`/api/state`)
- Test: `tests/manager/test_downloads.py:118-124`, `tests/ai/test_asr_registry.py`, `tests/manager/test_manager_app.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/manager/test_downloads.py` `test_manager_builds_jobs_and_snapshot`를 아래로 교체:
```python
def test_manager_builds_jobs_and_snapshot(tmp_path):
    bus = FakeBus()
    mgr = DownloadManager(bus=bus, save_dir=str(tmp_path))
    snap = mgr.snapshot()
    # QAT 5 + 필수 6 + 선택(Asr17) 1 + LoRA 10 = 22키가 스냅샷에 존재
    assert len(snap) == 22 and "Gemma4_31b" in snap and "LlamaCpp" in snap
    assert "Asr" in snap and "Asr17" in snap
    assert "Lora_lucia_Gemma4_31b" in snap and "Lora_hiyori_Gemma4_e2b" in snap


def test_manager_wires_lora_items_as_hf_files_jobs_into_model_folders(tmp_path):
    """LoRA 잡은 hf_files이고 저장 위치가 해당 모델 폴더 — LLM 탭 LoRA 드롭다운이 그 폴더만 보기 때문."""
    from Core.manager.downloads import HfFilesJob
    mgr = DownloadManager(bus=FakeBus(), save_dir=str(tmp_path))
    job = mgr.get("Lora_lucia_Gemma4_31b")
    assert isinstance(job, HfFilesJob)
    assert job.save_dir == os.path.join(str(tmp_path), "LLM", "Gemma4_31b")
    assert job.files == ("lucia-gemma4_31b.lora.gguf",)
```
(`test_manager_builds_jobs_and_snapshot` 바로 아래에 두 번째 함수를 넣는다. `DownloadManager(save_dir=...)`가 `server_config.DOWNLOAD_DIR`를 바꾸지 않으므로 `save_dir` 비교는 아래 Step 3에서 `build_lora_items`에 `download_dir` 인자를 주는 방식으로 맞춘다 — 테스트가 tmp를 넘긴다.)

`tests/ai/test_asr_registry.py` 끝에 추가:
```python
def test_hf_files_job_reports_not_uploaded_when_repo_empty(tmp_path, monkeypatch):
    """리포 ID가 비어 있으면(미업로드 LoRA) 네트워크를 타지 않고 안내만 보고한다 — HfRepoJob과 같은 문구."""
    import Core.manager.download_jobs as jobs

    bus = _FakeBus()
    monkeypatch.setattr(jobs, "HfApi",
                        lambda: (_ for _ in ()).throw(AssertionError("네트워크 금지")))
    job = jobs.HfFilesJob(bus, "Lora_lucia_Gemma4_31b", "", str(tmp_path / "LLM" / "Gemma4_31b"),
                          ("lucia-gemma4_31b.lora.gguf",))
    job.run()
    statuses = [p["status_text"] for t, p in bus.events if t == "download_progress"]
    assert "상태: 미업로드 (아직 다운로드할 수 없습니다)" in statuses
    assert not (tmp_path / "LLM" / "Gemma4_31b").exists()      # 안내만 — 폴더도 만들지 않는다
```

`tests/manager/test_manager_app.py` — `/api/state`를 검사하는 기존 테스트(118행 `r = c.get("/api/state")` 부근) 뒤에 추가:
```python
def test_state_carries_lora_items_for_library_tab(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/state").json()
    items = body["lora_items"]
    assert len(items) == 10 and items[0]["key"] == "Lora_lucia_Gemma4_e2b"
    assert items[0]["title"] == "루시아 LoRA — Gemma4 E2B"
    assert all(k in body["downloads"] for k in (i["key"] for i in items))   # 잡 스냅샷과 1:1
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/manager/test_downloads.py tests/ai/test_asr_registry.py tests/manager/test_manager_app.py -k "lora or snapshot or not_uploaded"`
Expected: FAIL(22 != 12, AssertionError 네트워크 금지, KeyError lora_items).

- [ ] **Step 3: 구현**

`Core/manager/registry.py` — `build_lora_items`가 저장 루트를 인자로 받게 바꾼다(기본값 = 전역):
```python
def build_lora_items(download_dir: Optional[str] = None) -> List[EssentialItem]:
    """캐릭터 × 사이즈 순(루시아 5 → 히요리 5)의 선택 다운로드 항목 10개.
    download_dir: 저장 루트(기본 server_config.DOWNLOAD_DIR) — DownloadManager가 자기 save_dir을 넘긴다."""
    base = download_dir or server_config.DOWNLOAD_DIR
    items: List[EssentialItem] = []
    for character, _label in LORA_CHARACTERS:
        for size_key in _QAT_SIZE_KEYS:
            items.append(EssentialItem(
                key=f"Lora_{character}_{size_key}", kind="hf_files",
                source=LORA_REPOS[character],
                save_dir=os.path.join(base, "LLM", size_key),
                files=(lora_filename(character, size_key),),
            ))
    return items
```

`Core/manager/download_jobs.py` `HfFilesJob._run` 첫 부분:
```python
    def _run(self):
        if self.installed():
            self.report(done=True, pct=100, status_text="상태: 이미 설치됨")
            return
        if not self.repo_id:
            # 미업로드 항목(예: 아직 HF에 올리지 않은 LoRA) — HfRepoJob과 같은 안내, 네트워크·폴더 생성 없음
            self.report(status_text="상태: 미업로드 (아직 다운로드할 수 없습니다)")
            return
        self.report(status_text="상태: 파일 목록 조회 중...")
```

`Core/manager/downloads.py`:
- import에 `build_lora_items` 추가:
  ```python
  from Core.manager.registry import (
      build_asr_optional_item,
      build_default_registry,
      build_essential_registry,
      build_lora_items,
  )
  ```
- `opt = build_asr_optional_item()` 두 줄 아래에:
  ```python
        # 선택 다운로드: 캐릭터 LoRA 10종 — 라이브러리 탭 "LoRA" 하위 탭이 단건 기동.
        # 저장 위치가 모델 폴더(LLM/<사이즈 키>)라 LLM 탭 LoRA 드롭다운에 바로 나타난다.
        for item in build_lora_items(save_dir):
            self.jobs[item.key] = self._make_hf_files_job(item)
  ```

`Core/manager/routes/system.py` `/api/state` 응답에 추가(`"update": update_service.snapshot(),` 아래):
```python
            "lora_items": lora_items_payload(),
```
import: `from Core.manager.registry import lora_items_payload`.

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/manager tests/ai/test_asr_registry.py tests/test_model_registrys.py`
Expected: PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/registry.py Core/manager/download_jobs.py Core/manager/downloads.py Core/manager/routes/system.py tests
git commit -m "feat(downloads): LoRA 잡 10개 배선(모델 폴더 저장)·HfFilesJob 미업로드 가드·/api/state.lora_items"
```

---

### Task 6: 라이브러리 탭 "LoRA" 하위 탭 (`library.js`)

**Files:**
- Modify: `Ui/web/js/tabs/library.js`
- Test: `tests/manager/test_registry.py`, `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/manager/test_registry.py` 끝에 추가:
```python
def test_lora_rows_come_from_state_not_hardcoded_keys():
    """LoRA 행은 /api/state.lora_items(서버 등록부)로 그린다 — JS에 Lora_ 키·파일명 규칙을 박지 않는다."""
    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()
    assert "Lora_" not in source
    assert "lora_items" in source
    for needle in ('id="lib-subtab-lora"', 'id="lib-view-lora"', 'switchSubtab("lora")'):
        assert needle in source, f"{needle} 누락"
```

`tests/test_web_ui_static.py` 끝에 추가:
```python
def test_library_tab_lora_rows_use_server_title_and_tooltip():
    """LoRA 행 제목·툴팁은 서버 페이로드(title/tooltip)를 textContent/title 속성으로만 싣는다 — innerHTML 금지."""
    js = _read("tabs/library.js")
    assert "item.tooltip" in js and "item.title" in js
    assert ".title = item.tooltip" in js
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/manager/test_registry.py tests/test_web_ui_static.py -k lora`
Expected: FAIL 2건.

- [ ] **Step 3: 구현** — `Ui/web/js/tabs/library.js`

헤더 3행을:
```js
// 라이브러리 탭 — 필수 파일 6행 + Gemma4_QAT 5행 + LoRA 10행(서버 lora_items) 다운로드 UI.
```

`init(state)`의 innerHTML을 아래로 교체:
```js
  document.getElementById("tab-library").innerHTML = `
    <div class="row">
      <button id="lib-subtab-essential" class="accent">필수 파일</button>
      <button id="lib-subtab-qat">Gemma4_QAT</button>
      <button id="lib-subtab-lora">LoRA</button>
    </div>
    <div id="lib-view-essential">
      <div class="card">
        <div class="row"><h3>필수 파일</h3><span class="spacer"></span>
          <button id="lib-download-all">전부 다운로드</button></div>
      </div>
      ${ESSENTIAL_KEYS.map(rowHtml).join("")}
    </div>
    <div id="lib-view-qat" style="display:none">
      ${QAT_KEYS.map(rowHtml).join("")}
    </div>
    <div id="lib-view-lora" style="display:none">
      <div class="card">
        <div class="row"><h3>캐릭터 LoRA</h3></div>
        <div class="row"><span class="muted">모델 폴더(Models/LLM/&lt;모델&gt;/) 안에 저장됩니다. 받은 뒤 LLM 탭의 LoRA 드롭다운에서 고르세요. 각 행에 마우스를 올리면 파일명 규칙이 보입니다.</span></div>
      </div>
      ${loraItems(state).map((item) => rowHtml(item.key)).join("")}
    </div>`;
```

제목 세팅 루프 뒤(`setLlamaTitle(...)` 아래)에:
```js
  // LoRA 행 제목·툴팁은 서버 페이로드 그대로 — textContent/title 속성으로만 싣는다(innerHTML 금지).
  for (const item of loraItems(state)) {
    setTitle(item.key, item.title);
    document.getElementById(`lib-row-${item.key}`).title = item.tooltip;
  }
```

초기 상태 복원 루프의 대상 키를 LoRA까지 넓힌다:
```js
  const downloads = (state && state.downloads) || {};
  for (const key of allRowKeys(state)) {
    applyRowState(key, downloads[key]);
    wireRow(key);
  }
```

서브탭 버튼 배선에 추가:
```js
  document.getElementById("lib-subtab-lora").addEventListener("click", () => switchSubtab("lora"));
```

`rowHtml` 위에 헬퍼 2개 추가:
```js
// /api/state.lora_items — {key, title, tooltip} 목록(서버 등록부 build_lora_items 순서). 없으면 빈 목록.
function loraItems(state) {
  return (state && Array.isArray(state.lora_items)) ? state.lora_items : [];
}

function allRowKeys(state) {
  return ESSENTIAL_KEYS.concat(QAT_KEYS, loraItems(state).map((item) => item.key));
}
```

`applyRowState`의 주석 `// 알 수 없는 키 — 이 탭이 다루는 11개 밖` → `// 알 수 없는 키 — 이 탭이 그리지 않는 행(예: Asr17)`.

`switchSubtab`를 3분기로 교체:
```js
function switchSubtab(which) {
  for (const name of ["essential", "qat", "lora"]) {
    const active = name === which;
    document.getElementById(`lib-view-${name}`).style.display = active ? "" : "none";
    document.getElementById(`lib-subtab-${name}`).classList.toggle("accent", active);
  }
}
```

- [ ] **Step 4: 통과 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/manager/test_registry.py tests/test_web_ui_static.py`
Expected: PASS(괄호 균형 가드 포함).

- [ ] **Step 5: 커밋**

```bash
git add Ui/web/js/tabs/library.js tests/manager/test_registry.py tests/test_web_ui_static.py
git commit -m "feat(ui): 라이브러리 탭 LoRA 하위 탭 — 서버 lora_items로 10행 렌더, 툴팁에 저장 위치·파일명 규칙"
```

---

### Task 7: LLM 탭 — 모델·LoRA 드롭다운 (`model_select.js` 신설, `llm.js` 교체, `model_paths.js` 축소)

**Files:**
- Create: `Ui/web/js/tabs/llm/model_select.js`
- Modify: `Ui/web/js/tabs/llm.js`, `Ui/web/js/tabs/llm/model_paths.js`
- Test: `tests/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/test_web_ui_static.py` 끝에 추가

```python
def test_llm_tab_uses_model_dropdowns_and_has_no_path_pickers():
    """모델 지정 = 드롭다운 2개(모델·LoRA) + 새로고침. 찾기/자동 선택/해제·경로 입력·순정 모드 라디오 잔재 금지."""
    js = _read("tabs/llm.js")
    sel = _read("tabs/llm/model_select.js")
    for needle in ("llm-find", "llm-auto", "-clear", "llm-location", "llm-stock",
                   "filepicker", "PATH_ROWS", "STOCK_MODE", "applyAutoSelect"):
        assert needle not in js, f"{needle} 잔재"
    for needle in ('id="llm-model-select"', 'id="llm-lora-select"', 'id="llm-model-refresh"',
                   'id="llm-model-summary"', "/api/models/llm", "MODEL_TITLE", "LORA_TITLE"):
        assert needle in sel, f"{needle} 누락"
    # 툴팁 문구 — 파일명 규칙·저장 안내(사용자 실수 방지, 사용자 요청 2026-09-02)
    assert "{캐릭터}-{모델키 소문자}.lora.gguf" in sel and "lucia-gemma4_31b.lora.gguf" in sel
    assert "Models/LLM/" in sel
    # 저장 키 배선 — 수집 결과가 서버 저장 키 6개를 그대로 낸다
    for key in ("LOCATION", "LOCATION_MODEL", "MMPROJ_PATH", "LORA_PATH", "MTP_PATH", "MTP_ENABLED"):
        assert f"{key}:" in sel, f"{key} 수집 누락"
    # 다운로드 완료 시 목록 재조회
    assert 'on("download_progress"' in js


def test_model_paths_module_keeps_only_path_utils():
    """model_paths.js는 참조 음성 탭이 쓰는 경로 유틸만 남긴다 — 라디오·자동 선택 헬퍼 잔재 금지."""
    src = _read("tabs/llm/model_paths.js")
    for needle in ("export function basename", "export function dirOf", "export function splitPath"):
        assert needle in src
    for needle in ("setModelPath", "applyAutoSelect", "syncStockModeControls", "setMtpEnabled", "appendLog"):
        assert needle not in src, f"{needle} 잔재"
```

- [ ] **Step 2: 실패 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/test_web_ui_static.py -k "dropdown or path_utils"`
Expected: FAIL(`model_select.js` 없음 → FileNotFoundError).

- [ ] **Step 3: `model_paths.js` 축소** — 파일 전체를 아래로 교체

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/model_paths.js
// 경로 문자열 유틸 — 참조 음성 탭(ttsfilter/ref_audio.js)이 쓴다.
// LLM 탭의 모델 경로 위젯·자동 선택 헬퍼는 2026-09-02 드롭다운화로 사라졌다(llm/model_select.js).
// ──────────────────────────────────────────────────────────────────────────────

function sepIndex(p) {
  return Math.max(p.lastIndexOf("/"), p.lastIndexOf("\\"));
}

export function basename(p) {
  const i = sepIndex(p);
  return i < 0 ? p : p.slice(i + 1);
}

export function dirOf(p) {
  const i = sepIndex(p);
  return i < 0 ? "" : p.slice(0, i);
}

export function splitPath(p) {
  return [dirOf(p), basename(p)];
}
```

- [ ] **Step 4: `model_select.js` 신설**

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/model_select.js
// LLM 탭 — 모델·LoRA 드롭다운 (GET /api/models/llm, 스펙 2026-09-02 llm-model-dropdown §4).
//   · 모델 드롭다운: Models/LLM/ 바로 아래 폴더(+ 설정이 그 밖이면 "(외부)" 항목). invalid는 비활성.
//   · LoRA 드롭다운: 선택한 폴더 안의 *lora*.gguf + "(없음)"(= 순정, LORA_PATH 빈 값).
//   · MTP 라디오: 폴더에 MTP GGUF가 없으면 비활성 + 아니오.
//   · applyConfig가 목록보다 먼저 오면 보류했다가 목록 도착 후 적용한다(boot 순서: init → applyConfig).
//   · collect()는 선택이 없거나 invalid면 마지막 applyConfig 값을 그대로 돌려준다 —
//     LLM 탭 문제로 다른 탭 설정 저장까지 막지 않는다.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { appendLog } from "../monitoring.js";

export const MODEL_TITLE =
  "Models/LLM/ 바로 아래 폴더를 나열합니다. 직접 넣은 모델도 폴더째 두면 보입니다" +
  "(코어 GGUF + mmproj GGUF 필수, MTP·LoRA 선택).";
export const LORA_TITLE =
  "모델 폴더 안의 LoRA GGUF만 보입니다. 파일명 규칙: {캐릭터}-{모델키 소문자}.lora.gguf" +
  " (예: lucia-gemma4_31b.lora.gguf). 라이브러리 → LoRA 탭에서 받으면 자동으로 이 폴더에 저장됩니다.";
const EMPTY_TEXT = "(Models/LLM 에 모델 폴더가 없습니다 — 라이브러리 탭에서 다운로드)";
const NONE_TEXT = "(없음)";

let entries = [];        // 목록 응답 항목(외부 항목이 있으면 맨 앞). option value = entry.folder
let loaded = false;      // 첫 목록 도착 여부
let pending = null;      // 목록 도착 전에 온 applyConfig 값
// 마지막으로 적용된 설정 — collect()의 폴백. 키는 서버 저장 키 그대로.
let last = { LOCATION: "", LOCATION_MODEL: "", MMPROJ_PATH: "", LORA_PATH: "",
             MTP_PATH: "", MTP_ENABLED: false };

function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

export function html(radioHtml) {
  return `
      <div class="row">
        <div class="field grow"><label>모델</label>
          <select id="llm-model-select" class="grow" title="${MODEL_TITLE}"></select></div>
        <button id="llm-model-refresh" title="Models/LLM 폴더를 다시 읽습니다">새로고침</button>
      </div>
      <div class="row"><span id="llm-model-summary" class="muted"></span></div>
      <div class="row">
        <div class="field grow"><label>LoRA</label>
          <select id="llm-lora-select" class="grow" title="${LORA_TITLE}"></select></div>
      </div>
      <div class="row">
        <fieldset id="llm-mtp-group" title="분리형 MTP GGUF(파일명에 mtp)가 모델 폴더에 있을 때만 켤 수 있습니다.">
          <legend>MTP 사용</legend>
          ${radioHtml("llm-mtp", "예", "yes", false)}
          ${radioHtml("llm-mtp", "아니오", "no", true)}
        </fieldset>`;
  // SWA 필드셋과 </div> 닫힘은 llm.js가 이어 붙인다 (같은 row 안에 나란히 두기 위해)
}

export function wire() {
  document.getElementById("llm-model-select").addEventListener("change", onModelChange);
  document.getElementById("llm-model-refresh").addEventListener("click", () => refresh(true));
}

// ── 목록 로드 ────────────────────────────────────────────────────────────────
export async function refresh(byUser = false) {
  let res;
  try {
    res = await api.get("/api/models/llm");
  } catch (err) {
    log(`[모델 목록] 조회 실패: ${err.message}`, "log-error");
    return;
  }
  entries = (res.external ? [res.external] : []).concat(res.models || []);
  loaded = true;
  renderModelOptions();
  if (pending) {
    const cfg = pending;
    pending = null;
    applySelection(cfg);
  } else {
    // 새로고침: 현재 선택(폴더)을 유지하되 항목이 사라졌으면 마지막 설정으로 되돌린다
    selectFolder(currentFolder() || last.LOCATION);
    onModelChange();
    if (byUser) log(`[모델 목록] ${entries.length}개 폴더`);
  }
}

function renderModelOptions() {
  const sel = document.getElementById("llm-model-select");
  sel.textContent = "";
  if (!entries.length) {
    const opt = new Option(EMPTY_TEXT, "");
    opt.disabled = true;
    sel.add(opt);
    sel.disabled = true;
    return;
  }
  sel.disabled = false;
  for (const e of entries) {
    const label = e.status === "ok" ? e.id : `${e.id} (${e.problem})`;
    const opt = new Option(label, e.folder);     // Option은 textContent로 넣는다 — 서버 문자열 innerHTML 금지
    opt.disabled = e.status !== "ok";
    sel.add(opt);
  }
}

function currentFolder() {
  return document.getElementById("llm-model-select").value || "";
}

function currentEntry() {
  const folder = currentFolder();
  return entries.find((e) => e.folder === folder) || null;
}

function selectFolder(folder) {
  const sel = document.getElementById("llm-model-select");
  const hit = Array.from(sel.options).find((o) => o.value === folder && !o.disabled);
  if (hit) sel.value = folder;
  else if (!sel.disabled) sel.selectedIndex = -1;   // 아무것도 고르지 않은 상태(폴백은 collect가 처리)
}

// ── 선택 변경 → LoRA 목록·MTP 라디오·요약 줄 ───────────────────────────────────
function onModelChange(keepLora) {
  const e = currentEntry();
  renderLoraOptions(e, keepLora);
  syncMtp(e);
  renderSummary(e);
}

function renderLoraOptions(entry, keepLora) {
  const sel = document.getElementById("llm-lora-select");
  const wanted = keepLora !== undefined ? keepLora : sel.value;
  sel.textContent = "";
  sel.add(new Option(NONE_TEXT, ""));
  for (const l of (entry && entry.loras) || []) sel.add(new Option(l.name, l.path));
  // 이전 선택(또는 저장값)이 새 목록에 있으면 유지, 없으면 "(없음)"
  sel.value = Array.from(sel.options).some((o) => o.value === wanted) ? wanted : "";
}

function syncMtp(entry) {
  const hasMtp = Boolean(entry && entry.mtp);
  document.getElementById("llm-mtp-group").disabled = !hasMtp;
  if (!hasMtp) setRadio("llm-mtp", false);
}

function renderSummary(entry) {
  const el = document.getElementById("llm-model-summary");
  if (!entry) { el.textContent = ""; return; }
  if (entry.status !== "ok") { el.textContent = `문제: ${entry.problem}`; return; }
  el.textContent = `코어: ${entry.model_file} · mmproj ${entry.mmproj ? "✓" : "없음"} · MTP ${entry.mtp ? "✓" : "없음"}`;
}

// ── 라디오 유틸 (llm.js와 같은 규칙) ─────────────────────────────────────────
function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}
function getRadio(name) {
  const hit = radios(name).find((r) => r.checked);
  return hit ? hit.value === "yes" : false;
}
function setRadio(name, value) {
  const target = radios(name).find((r) => r.value === (value ? "yes" : "no"));
  if (target) target.checked = true;
}

// ── 모듈 계약 ────────────────────────────────────────────────────────────────
// 키가 있을 때만 반영한다(다른 탭과 같은 None 보존 규칙).
export function applySelection(data) {
  const has = (k) => data[k] !== undefined && data[k] !== null;
  for (const k of Object.keys(last)) if (has(k)) last[k] = data[k];
  if (!loaded) { pending = { ...last }; return; }
  selectFolder(last.LOCATION);
  setRadio("llm-mtp", Boolean(last.MTP_ENABLED));
  onModelChange(last.LORA_PATH);
}

export function collect() {
  const e = currentEntry();
  if (!e || e.status !== "ok") return { ...last };
  const mtpOn = getRadio("llm-mtp") && Boolean(e.mtp);
  return {
    LOCATION: e.folder,
    LOCATION_MODEL: e.model_file,
    MMPROJ_PATH: e.mmproj || "",
    LORA_PATH: document.getElementById("llm-lora-select").value || "",
    MTP_PATH: e.mtp || "",
    MTP_ENABLED: mtpOn,
  };
}
```

- [ ] **Step 5: `llm.js` 교체** — 헤더·import·모델 카드·배선·계약 부분을 아래로. 파라미터/샘플링/GPU 부분과 `numFieldHtml`·`radioHtml`·`optionsHtml`·`threadOptions`·`setSelect`·`truthy`는 그대로 둔다.

헤더 주석(1~10행):
```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm.js
// LLM 탭 — 모델 지정(모델·LoRA 드롭다운, MTP·SWA 라디오), 파라미터, 샘플링, GPU 슬롯 5개.
//   · 모델 지정은 Models/LLM/ 폴더 드롭다운(llm/model_select.js) — 찾기/자동 선택/해제 없음(2026-09-02)
//   · 순정 모드 라디오는 LoRA "(없음)"으로 흡수됐다
//   · GPU 슬롯: 최소 1개 체크 유지 / 2개 이상일 때만 병렬 체크박스 활성
//   · applyConfig는 "키가 있을 때만" 반영 — 없는 키는 기존 화면 값을 보존한다
// GPU 슬롯 로직은 llm/gpu.js에 있다.
// ──────────────────────────────────────────────────────────────────────────────
```

import 블록:
```js
import { on } from "../ws.js";
import * as gpu from "./llm/gpu.js";
import * as modelSelect from "./llm/model_select.js";
```
(`api`·`appendLog`·`pickFile`/`pickDir`·`model_paths` import와 `GGUF`·`PATH_ROWS` 상수·`log` 함수 삭제.)

`init(state)`의 모델 카드 부분(`<div class="card">` ~ 첫 카드 닫힘)을:
```js
    <div class="card">
      <div class="row"><h3>모델 지정</h3></div>
      ${modelSelect.html(radioHtml)}
        <fieldset title="요청당 프리필 고정비 약 -0.8s(1.3s→0.5s), RAG↔일반 턴 전환 시 SWA 되감기 재계산(실측 7.5s) 제거. 단 VRAM을 컨텍스트에 비례해 크게 더 씁니다 — 실측 20480 ctx(-c=2×CONTEXT) +11.1GB. VRAM이 포화되면 생성 속도가 1/4로 떨어져 순손해이므로 여유가 충분할 때만 켜세요. 기본 꺼짐.">
          <legend>SWA 전체 캐시 (--swa-full)</legend>
          ${radioHtml("llm-swa", "예", "yes", false)}
          ${radioHtml("llm-swa", "아니오", "no", true)}
        </fieldset>
      </div>
    </div>
```

`init` 끝부분(`wireModelButtons(); wirePathRows(); gpu.renderGpuSlots(); syncStockModeControls(...)` 및 `on("gpu", ...)`)을:
```js
  modelSelect.wire();
  gpu.renderGpuSlots();
  modelSelect.refresh();                 // 비동기 — applyConfig가 먼저 오면 model_select가 보류했다 적용한다

  on("gpu", gpu.onGpuTick);
  // 어떤 다운로드든 끝나면 폴더 내용이 바뀌었을 수 있다(모델·LoRA) — 목록 재조회
  on("download_progress", (p) => { if (p && p.done) modelSelect.refresh(); });
```

`pathRowHtml`·`wireModelButtons`·`wirePathRows` 함수와 `// ── 라디오 유틸` 절의 `getRadio`/`setRadio`는 유지하되, `radios`는 model_paths에서 오지 않으므로 llm.js 안에 정의한다:
```js
function radios(name) {
  return Array.from(document.querySelectorAll(`input[name="${name}"]`));
}
```

`applyConfig`의 모델 관련 5줄(`LOCATION`~`MTP_ENABLED`)을:
```js
  modelSelect.applySelection(data);
```
(`SWA_FULL` 줄은 그대로.)

`collectConfig`의 반환 객체에서 `LOCATION`·`LOCATION_MODEL`·`MMPROJ_PATH`·`LORA_PATH`·`STOCK_MODE`·`MTP_PATH`·`MTP_ENABLED` 7줄을 지우고 객체 맨 앞에:
```js
    ...modelSelect.collect(),
```

- [ ] **Step 6: 통과 확인**

Run: `venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider tests/test_web_ui_static.py tests/manager/test_registry.py`
Expected: PASS(괄호 균형 가드 포함). 이어서 브라우저 확인: `venv/Scripts/python openmascotai.py`(관리 UI)를 띄워 LLM 탭에서 (1) 드롭다운에 `Models/LLM/` 폴더가 뜨고 invalid는 회색, (2) 모델을 바꾸면 LoRA 목록·MTP 라디오·요약 줄이 갱신되고, (3) 설정 적용 후 새로고침해도 선택이 유지되는지 본다. 개발 환경의 외부 경로 모델은 "(외부) qwen_jarvis3"로 보여야 한다.

- [ ] **Step 7: 커밋**

```bash
git add Ui/web/js/tabs/llm.js Ui/web/js/tabs/llm/model_select.js Ui/web/js/tabs/llm/model_paths.js tests/test_web_ui_static.py
git commit -m "feat(ui): LLM 탭 모델·LoRA 드롭다운 — Models/LLM 폴더 나열, 찾기/자동 선택/해제·순정 모드 라디오 제거, 다운로드 완료 시 재조회"
```

---

### Task 8: 문서·최종 검증

**Files:**
- Modify: `README.md:31,107`, `docs/superpowers/specs/2026-09-02-llm-model-dropdown-design.md`(맨 위 상태 줄)

- [ ] **Step 1: README 수정**

31행의 `런타임 LoRA·MTP 지정, 순정모드,` → `모델 폴더 드롭다운(코어·mmproj·MTP 자동 배정)·LoRA 드롭다운,`.

107행 뒤에 항목 추가(번호 밀기):
```markdown
2.  **LLM 모델 선택**: LLM 탭의 **모델** 드롭다운에서 `Models/LLM/` 아래 폴더를 고릅니다(코어·mmproj·MTP GGUF는 폴더 안에서 자동 배정). 직접 받은 모델도 폴더째 `Models/LLM/`에 넣으면 목록에 뜹니다. 캐릭터 LoRA는 라이브러리 탭 **LoRA** 하위 탭에서 받고(저장 위치 = 해당 모델 폴더, 파일명 규칙 `{캐릭터}-{모델키 소문자}.lora.gguf`), LLM 탭 **LoRA** 드롭다운에서 고릅니다. "(없음)"이면 LoRA 없이(순정) 구동합니다.
```
(기존 `2. 하드웨어 설정`은 `3.`으로.)

스펙 파일 `## 0. 요약` 위에 한 줄: `> 구현 완료 2026-09-02 — 계획 docs/superpowers/plans/2026-09-02-llm-model-dropdown.md`(구현 커밋 뒤에 적는다).

- [ ] **Step 2: 전체 테스트·잔재 검색**

Run:
```bash
venv/Scripts/python -m pytest -q --no-header -p no:cacheprovider
grep -rn "STOCK_MODE\|llm_stock_mode\|models/autoselect\|applyAutoSelect\|llm-find" Core Ui README.md tests --include=*.py --include=*.js --include=*.md | grep -v pycache
```
Expected: 전부 PASS. grep은 `server_args.py`(시그니처)·`concept_gen.py`·`supervisor_launch.py`의 `stock_mode` 인자와 테스트의 "제거됨" 가드만 남는다.

- [ ] **Step 3: 커밋**

```bash
git add README.md docs/superpowers/specs/2026-09-02-llm-model-dropdown-design.md
git commit -m "docs: LLM 모델 드롭다운·LoRA 탭 사용법, 스펙 구현 완료 표시"
```
