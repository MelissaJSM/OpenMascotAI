# LLM 탭 MTP(Multi-Token Prediction) 지원 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** LLM 탭에 MTP 행(자동 탐색 + 수동 지정/해제 + 사용 라디오)을 추가하고, llama-server 기동 시 `--spec-type draft-mtp`(+분리형이면 `--spec-draft-model`)를 전달한다.

**Architecture:** 기존 mmproj/LoRA 패턴을 그대로 미러링한다. MTP 경로의 유무가 분리형(Gemma4류)/통합형(Qwen류)을 결정하며 별도 판별 로직은 없다. 설정은 config.json + MySQL serverSettings 양쪽에 저장된다.

**Tech Stack:** Python 3, PyQt5(.ui는 uic 로드), llama-server(프리빌드 b10217+, `--spec-type draft-mtp` 실측 확인됨), pytest.

**스펙:** `docs/superpowers/specs/2026-08-03-mtp-support-design.md`

**중요 — 이 리포의 git 특성:** 리포 루트는 홈 디렉터리다. `git add`는 반드시 상대 경로(예: `git add Core/server_config.py`)로 실행한다. cwd는 `C:\Users\USERNAME\Documents\GitHub\Lucia_backup`. git 명령이 2분 타임아웃에 걸려도 커밋 자체는 완료됐을 수 있다 — `git log -1 --oneline`로 확인할 것.

**테스트 실행:** `python -m pytest tests/<파일> -v` (전체는 `python -m pytest tests -q`).

**동작 규칙 요약 (스펙과 동일):**

| 상태 | 기동 인자 |
|---|---|
| 라디오 끔 | (없음) |
| 라디오 켬 + 경로 있음 | `--spec-type draft-mtp` + `--spec-draft-model <파일>` |
| 라디오 켬 + 경로 없음 | `--spec-type draft-mtp` |

---

### Task 1: server_config — LLM.MTP_PATH / MTP_ENABLED

**Files:**
- Modify: `Core/server_config.py` (LLM 클래스 ~43-44행 근처, `_apply` ~131-132행 근처)
- Test: `tests/test_server_config.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_config.py`의 `test_stock_mode_loaded_from_config`(148행 근처) 뒤에 추가:

```python
def test_mtp_defaults(restore_config_after):
    """MTP 키가 없으면 기본 꺼짐 + 경로 없음(통합형 간주)이어야 한다."""
    server_config._apply({})
    assert server_config.LLM.MTP_PATH == ""
    assert server_config.LLM.MTP_ENABLED is False


def test_mtp_loaded_from_config(restore_config_after):
    server_config._apply({"MTP_PATH": "D:/m/model.mtp.gguf", "MTP_ENABLED": True})
    assert server_config.LLM.MTP_PATH == "D:/m/model.mtp.gguf"
    assert server_config.LLM.MTP_ENABLED is True
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_config.py -v -k mtp`
Expected: FAIL — `AttributeError: ... has no attribute 'MTP_PATH'`

- [ ] **Step 3: 구현**

`Core/server_config.py`의 `LORA_PATH`/`STOCK_MODE` 필드(43-44행) 아래에 추가:

```python
    MTP_PATH: str = ""          # MTP draft GGUF 경로 (비어있으면 베이스 통합형으로 간주)
    MTP_ENABLED: bool = False   # MTP(--spec-type draft-mtp) 사용 여부
```

`_apply`의 `LLM.STOCK_MODE = ...`(132행) 아래에 추가:

```python
    LLM.MTP_PATH = data.get("MTP_PATH", "")
    LLM.MTP_ENABLED = bool(data.get("MTP_ENABLED", False))
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_config.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py tests/test_server_config.py
git commit -m "feat: server_config에 MTP_PATH/MTP_ENABLED 설정 추가"
```

---

### Task 2: autoselect — 폴더에서 MTP GGUF 자동 탐색

**Files:**
- Modify: `Core/LlamaCpp/autoselect.py`
- Test: `tests/test_model_autoselect.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_model_autoselect.py`에 추가하고, 기존 테스트 3곳을 갱신:

새 테스트 (파일 끝에 추가):

```python
def test_resolve_mtp_gguf_in_folder(tmp_path):
    """mtp GGUF는 파일명에 'mtp'가 있는 같은 폴더의 gguf로 찾고, 코어와 구분한다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "qwen-core-Q4_0.gguf")
    _touch(folder / "qwen-mtp-F16.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "qwen-core-Q4_0.gguf"
    assert os.path.basename(result["mtp"]) == "qwen-mtp-F16.gguf"


def test_resolve_mmproj_wins_over_mtp_name(tmp_path):
    """분류 우선순위 mmproj → mtp: 'mmproj'가 포함된 파일은 mtp로 재분류하지 않는다."""
    folder = tmp_path / "m"
    folder.mkdir()
    _touch(folder / "core.gguf")
    _touch(folder / "mmproj-mtp-F16.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["mmproj"]) == "mmproj-mtp-F16.gguf"
    assert result["mtp"] is None
```

기존 테스트 갱신 3곳:

`test_resolve_reference_layout` — mtp 파일을 추가하고 assert 한 줄 추가:

```python
def test_resolve_reference_layout(tmp_path):
    """실제 배포 구조(코어·mmproj·lora·mtp GGUF가 모두 같은 폴더)를 모두 찾는다."""
    folder = tmp_path / "lucia-GGUF"
    folder.mkdir()
    _touch(folder / "gemma-4-31B-it-qat-UD-Q4_K_XL.gguf")
    _touch(folder / "mmproj-F16.gguf")
    _touch(folder / "lucia_gemma4_31B_qat_gguf.lora.gguf")
    _touch(folder / "gemma-4-31B-mtp-F16.gguf")

    result = resolve_model_folder(str(folder))

    assert os.path.basename(result["model_file"]) == "gemma-4-31B-it-qat-UD-Q4_K_XL.gguf"
    assert os.path.basename(result["mmproj"]) == "mmproj-F16.gguf"
    assert os.path.basename(result["lora"]) == "lucia_gemma4_31B_qat_gguf.lora.gguf"
    assert os.path.basename(result["mtp"]) == "gemma-4-31B-mtp-F16.gguf"
```

`test_resolve_nonexistent_dir_all_none`과 `test_resolve_empty_string_all_none` — 각각 마지막에 assert 추가:

```python
    assert result["mtp"] is None
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_model_autoselect.py -v`
Expected: 새/갱신 테스트가 `KeyError: 'mtp'`로 FAIL

- [ ] **Step 3: 구현**

`Core/LlamaCpp/autoselect.py` 전체를 다음으로 교체:

```python
"""'자동 선택'용: 선택한 폴더에서 코어 모델/mmproj/LoRA/MTP GGUF를 규칙 기반으로 찾는다.

네 파일은 모두 같은 폴더에 두고, 파일명으로 구분한다 (우선순위 mmproj → mtp → lora).
  - mmproj: 파일명에 'mmproj'가 포함된 *.gguf (비전 프로젝터)
  - mtp   : 파일명에 'mtp'가 포함된 *.gguf (MTP draft 모델 — Gemma4류 분리형)
  - lora  : 파일명에 'lora'가 포함된 *.gguf (예: *.lora.gguf)
  - core  : 위 셋으로 분류되지 않은 나머지 *.gguf (언어 모델 본체)

llama.cpp(llama-server)는 LoRA를 GGUF로만 적용하므로, lora GGUF가 없으면 lora는 미탐지(None).
Qwen류는 MTP가 베이스에 통합되어 별도 파일이 없다 — mtp 미탐지(None)가 정상이다.
"""
import glob
import os
from typing import Dict, Optional

from Core.LlamaCpp.mmproj import find_mmproj_file


def _is_lora_name(name: str) -> bool:
    return "lora" in name.lower()


def _is_mtp_name(name: str) -> bool:
    return "mtp" in name.lower()


def _is_mmproj_name(name: str) -> bool:
    return "mmproj" in name.lower()


def _find_mtp_gguf(folder: str) -> Optional[str]:
    """같은 폴더에서 파일명에 'mtp'가 포함된 *.gguf를 찾는다 (mmproj 우선 — 제외)."""
    candidates = sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if _is_mtp_name(os.path.basename(f)) and not _is_mmproj_name(os.path.basename(f))
    )
    return candidates[0] if candidates else None


def _find_lora_gguf(folder: str) -> Optional[str]:
    """같은 폴더에서 파일명에 'lora'가 포함된 *.gguf를 찾는다 (mtp 우선 — 제외)."""
    candidates = sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if _is_lora_name(os.path.basename(f)) and not _is_mtp_name(os.path.basename(f))
    )
    return candidates[0] if candidates else None


def resolve_model_folder(folder: str) -> Dict[str, Optional[str]]:
    """폴더에서 코어/mmproj/lora/mtp GGUF 경로를 배정해 dict로 반환한다.

    Returns:
        {"model_dir", "model_file", "mmproj", "lora", "mtp"} — 각 값은 절대경로 또는 None.
    """
    result: Dict[str, Optional[str]] = {
        "model_dir": folder or None,
        "model_file": None,
        "mmproj": None,
        "lora": None,
        "mtp": None,
    }
    if not folder or not os.path.isdir(folder):
        return result

    mmproj = find_mmproj_file(folder)
    mtp = _find_mtp_gguf(folder)
    lora = _find_lora_gguf(folder)

    # 코어 모델: mmproj/mtp/lora로 이미 분류된 GGUF를 제외한 나머지 중 첫 번째
    claimed = {p for p in (mmproj, mtp, lora) if p}
    core_candidates = sorted(
        f for f in glob.glob(os.path.join(folder, "*.gguf"))
        if f not in claimed
        and not _is_lora_name(os.path.basename(f))
        and not _is_mtp_name(os.path.basename(f))
    )

    result["mmproj"] = mmproj
    result["mtp"] = mtp
    result["lora"] = lora
    result["model_file"] = core_candidates[0] if core_candidates else None
    return result
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_model_autoselect.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/autoselect.py tests/test_model_autoselect.py
git commit -m "feat: autoselect에 MTP GGUF 자동 탐색 추가 (우선순위 mmproj→mtp→lora)"
```

---

### Task 3: build_server_args — MTP 플래그 조립

**Files:**
- Modify: `Core/LlamaCpp/server_args.py` (`build_server_args`)
- Test: `tests/test_server_args.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_server_args.py`의 `test_api_key_included_only_when_set` 뒤에 추가:

```python
def test_mtp_enabled_with_separate_file():
    """분리형(Gemma4류): --spec-type draft-mtp + --spec-draft-model <경로>.
    --spec-draft-model은 일반 단일 인자라 LoRA의 FNAME:SCALE 콜론 문제가 없다 —
    절대경로를 그대로 넘긴다."""
    args = build_server_args(**_base_kwargs(mtp_enabled=True, mtp_path="D:/m/model.mtp.gguf"))
    got = _pairs(args)
    assert got["--spec-type"] == "draft-mtp"
    assert got["--spec-draft-model"] == "D:/m/model.mtp.gguf"


def test_mtp_enabled_integrated_no_file():
    """통합형(Qwen류): 경로 없이 라디오만 켜면 --spec-type draft-mtp만 전달한다."""
    args = build_server_args(**_base_kwargs(mtp_enabled=True))
    assert _pairs(args)["--spec-type"] == "draft-mtp"
    assert "--spec-draft-model" not in args


def test_mtp_disabled_omits_flags_even_with_path():
    """라디오 끔이면 경로가 지정돼 있어도 MTP 인자를 전혀 넣지 않는다."""
    args = build_server_args(**_base_kwargs(mtp_path="D:/m/model.mtp.gguf"))
    assert "--spec-type" not in args
    assert "--spec-draft-model" not in args
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_server_args.py -v -k mtp`
Expected: FAIL — `TypeError: build_server_args() got an unexpected keyword argument 'mtp_enabled'`

- [ ] **Step 3: 구현**

`Core/LlamaCpp/server_args.py`의 `build_server_args` 시그니처에 파라미터 추가 (`lora_scale: float = 8.0,` 아래):

```python
    mtp_enabled: bool = False,
    mtp_path: str = "",
```

독스트링에 한 줄 추가 (lora_filename 설명 문단 뒤):

```python
    mtp_enabled=True면 --spec-type draft-mtp를 전달한다. mtp_path가 있으면(분리형,
    Gemma4류) --spec-draft-model로 함께 전달하고, 없으면(통합형, Qwen류) 타입만 켠다.
    --spec-draft-model은 일반 단일 인자라 --lora-scaled의 콜론 결합 문제가 없다.
```

본문의 `if lora_filename:` 블록 아래에 추가:

```python
    if mtp_enabled:
        args.extend(["--spec-type", "draft-mtp"])
        if mtp_path:
            args.extend(["--spec-draft-model", mtp_path])
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_server_args.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/LlamaCpp/server_args.py tests/test_server_args.py
git commit -m "feat: build_server_args에 MTP(--spec-type draft-mtp) 인자 조립 추가"
```

---

### Task 4: resolve_model_files MTP 검증 + server_control 기동 배선

`resolve_model_files`의 반환이 2-튜플 → 3-튜플로 바뀌므로, 이 태스크 안에서 호출부(`Ui/server_control.py`)와 기존 테스트 스텁을 함께 갱신해 커밋 단위를 green으로 유지한다.

**Files:**
- Modify: `Core/LlamaCpp/server_args.py` (`resolve_model_files`)
- Modify: `Ui/server_control.py` (~242-308행)
- Test: `tests/test_server_args.py` (기존 resolve 테스트 언패킹 갱신 + 신규)
- Test: `tests/test_server_control.py` (스텁 시그니처 갱신 + 신규)

- [ ] **Step 1: 실패하는 테스트 작성 — test_server_args.py**

기존 테스트의 언패킹을 3-튜플로 갱신 (4곳):

```python
# test_resolve_uses_explicit_mmproj:
    got_mmproj, got_lora, _ = resolve_model_files(str(tmp_path), mmproj, "", stock_mode=False)

# test_resolve_autodiscovers_mmproj_from_model_dir:
    got_mmproj, _, _ = resolve_model_files(str(tmp_path), "", "", stock_mode=False)

# test_resolve_stock_mode_drops_lora:
    _, got_lora, _ = resolve_model_files(str(tmp_path), "", lora, stock_mode=True)

# test_resolve_passes_existing_lora:
    _, got_lora, _ = resolve_model_files(str(tmp_path), "", lora, stock_mode=False)
```

(`pytest.raises`만 쓰는 3개 테스트는 언패킹이 없어 갱신 불필요.)

파일 끝에 신규 테스트 추가:

```python
def test_resolve_raises_when_mtp_missing(tmp_path):
    """MTP가 지정됐는데 파일이 없으면 에러 (조용한 무시 금지 — LoRA와 동일)."""
    _touch(tmp_path / "mmproj.gguf")
    with pytest.raises(ValueError):
        resolve_model_files(str(tmp_path), "", "", stock_mode=False,
                            mtp_path=str(tmp_path / "no-such.mtp.gguf"))


def test_resolve_passes_existing_mtp(tmp_path):
    _touch(tmp_path / "mmproj.gguf")
    mtp = _touch(tmp_path / "model.mtp.gguf")
    _, _, got_mtp = resolve_model_files(str(tmp_path), "", "", stock_mode=False, mtp_path=mtp)
    assert got_mtp == mtp


def test_resolve_stock_mode_keeps_mtp(tmp_path):
    """순정모드는 LoRA만 제외한다 — MTP는 서로 무관하므로 그대로 유지 (스펙 결정)."""
    _touch(tmp_path / "mmproj.gguf")
    mtp = _touch(tmp_path / "model.mtp.gguf")
    _, _, got_mtp = resolve_model_files(str(tmp_path), "", "", stock_mode=True, mtp_path=mtp)
    assert got_mtp == mtp
```

- [ ] **Step 2: 실패하는 테스트 작성 — test_server_control.py**

`_stub_process_launches`(81-93행 근처)의 `resolve_model_files` 스텁을 새 시그니처로 갱신:

```python
    monkeypatch.setattr(
        server_control_module, "resolve_model_files",
        lambda model_dir, mmproj_override, lora_path, stock_mode, mtp_path="": (
            "mmproj.gguf", "", "",
        ),
    )
```

같은 파일의 나머지 `resolve_model_files` monkeypatch 2곳(228-232행, 251-253행 근처)도 동일하게 5-파라미터/3-튜플로 갱신 (LoRA 케이스는 `("mmproj.gguf", "X:/models/persona/x.lora.gguf", "")`).

파일 끝에 신규 테스트 추가:

```python
def test_start_passes_mtp_args_when_enabled(control, monkeypatch):
    """MTP_ENABLED=True면 llama-server 인자에 --spec-type draft-mtp가 실려야 하고,
    resolve가 돌려준 MTP 경로가 --spec-draft-model로 전달돼야 한다."""
    started = _stub_process_launches(control, monkeypatch)
    monkeypatch.setattr(
        server_control_module, "resolve_model_files",
        lambda model_dir, mmproj_override, lora_path, stock_mode, mtp_path="": (
            "mmproj.gguf", "", "X:/models/gemma/gemma-mtp-F16.gguf",
        ),
    )
    monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", True, raising=False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)

    control.start()

    exe, args = started["llm"][0]
    idx = args.index("--spec-type")
    assert args[idx + 1] == "draft-mtp"
    idx = args.index("--spec-draft-model")
    assert args[idx + 1] == "X:/models/gemma/gemma-mtp-F16.gguf"


def test_start_omits_mtp_args_when_disabled(control, monkeypatch):
    started = _stub_process_launches(control, monkeypatch)
    monkeypatch.setattr(server_config.LLM, "MTP_ENABLED", False, raising=False)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)

    control.start()

    exe, args = started["llm"][0]
    assert "--spec-type" not in args
    assert "--spec-draft-model" not in args
```

- [ ] **Step 3: 실패 확인**

Run: `python -m pytest tests/test_server_args.py tests/test_server_control.py -v`
Expected: 신규/갱신 테스트 FAIL (`TypeError: resolve_model_files() got an unexpected keyword argument 'mtp_path'` 등)

- [ ] **Step 4: 구현 — resolve_model_files**

`Core/LlamaCpp/server_args.py`의 `resolve_model_files`를 다음으로 교체:

```python
def resolve_model_files(
    model_dir: str, mmproj_override: str, lora_path: str, stock_mode: bool,
    mtp_path: str = "",
) -> Tuple[str, str, str]:
    """mmproj(필수)와 LoRA/MTP(선택) 경로를 기동 전에 확정·검증한다.

    - mmproj: UI 지정값 우선, 없으면 모델 폴더에서 자동 탐색. 최종 미확보면 ValueError.
    - LoRA: 순정모드면 무시(빈 문자열). 지정됐는데 파일이 없으면 ValueError.
    - MTP: 지정됐는데 파일이 없으면 ValueError. 순정모드와 무관하게 유지된다
      (순정모드는 LoRA만 제외한다 — 스펙 2026-08-03).

    Returns:
        (mmproj_path, lora_path, mtp_path) — lora/mtp는 미사용 시 빈 문자열.
    """
    mmproj = str(mmproj_override or "").strip() or (find_mmproj_file(model_dir) or "")
    if not mmproj or not os.path.isfile(mmproj):
        raise ValueError(
            f"mmproj GGUF를 찾을 수 없습니다 (필수): "
            f"{mmproj or model_dir} — 모델 폴더에 mmproj GGUF를 두거나 경로를 지정하세요."
        )
    mtp = str(mtp_path or "").strip()
    if mtp and not os.path.isfile(mtp):
        raise ValueError(f"MTP GGUF 파일이 존재하지 않습니다: {mtp}")
    if stock_mode:
        return mmproj, "", mtp
    lora = str(lora_path or "").strip()
    if lora and not os.path.isfile(lora):
        raise ValueError(f"LoRA 파일이 존재하지 않습니다: {lora}")
    return mmproj, lora, mtp
```

모듈 독스트링(1행)도 갱신: `"""llama-server 기동 인자 조립과 모델 파일(mmproj/LoRA/MTP) 확정·검증 — 순수 함수."""`

- [ ] **Step 5: 구현 — server_control 배선**

`Ui/server_control.py`의 `resolve_model_files` 호출(242-248행 근처)을 다음으로 교체:

```python
        mtp_enabled = bool(getattr(server_config.LLM, "MTP_ENABLED", False))
        try:
            mmproj_path, lora_path, mtp_path = resolve_model_files(
                server_config.LLM.LOCATION,
                getattr(server_config.LLM, "MMPROJ_PATH", ""),
                getattr(server_config.LLM, "LORA_PATH", ""),
                stock_mode,
                getattr(server_config.LLM, "MTP_PATH", ""),
            )
```

같은 함수의 `build_server_args(...)` 호출(286-308행 근처)에 인자 2개 추가 (`lora_filename=lora_filename,` 아래):

```python
            mtp_enabled=mtp_enabled,
            mtp_path=mtp_path,
```

MTP 사용 시 기동 로그 한 줄 추가 — `if stock_mode:` 블록(240-241행 근처) 뒤에:

```python
        if bool(getattr(server_config.LLM, "MTP_ENABLED", False)):
            logger.info("MTP 사용: draft-mtp"
                        + (" (별도 MTP GGUF)" if getattr(server_config.LLM, "MTP_PATH", "")
                           else " (베이스 통합형)"))
```

- [ ] **Step 6: 통과 확인**

Run: `python -m pytest tests/test_server_args.py tests/test_server_control.py -v`
Expected: 전부 PASS

- [ ] **Step 7: 커밋**

```bash
git add Core/LlamaCpp/server_args.py Ui/server_control.py tests/test_server_args.py tests/test_server_control.py
git commit -m "feat: MTP 경로 검증(resolve_model_files 3-튜플화) + llama-server 기동 배선"
```

---

### Task 5: untitled.ui — MTP 행 추가

**Files:**
- Modify: `Ui/untitled.ui` (loraRowLayout 아이템 뒤 = 557행 `</item>` 다음, LLMFindGroupBox minimumSize 223-228행 근처)
- Test: `tests/test_ui_layout.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_ui_layout.py`의 `test_llm_tab_has_mmproj_lora_clear_buttons` 뒤에 추가:

```python
def test_llm_tab_has_mtp_row(main_ui):
    """MTP 행 — 경로 표시·사용 라디오·수동 지정·해제 (2026-08-03 추가)."""
    for name in ("MtpStatusLabel", "MtpPathTextBrowser", "MtpEnableButtonYes",
                 "MtpEnableButtonNo", "MtpFindButton", "MtpClearButton"):
        assert hasattr(main_ui, name), f"{name} 없음"


def test_mtp_enable_defaults_off(main_ui):
    """MTP 사용 라디오는 '아니오'가 기본 체크 상태다 (자동 탐색·로드가 덮어쓴다)."""
    assert main_ui.MtpEnableButtonNo.isChecked()
    assert not main_ui.MtpEnableButtonYes.isChecked()
```

`test_clear_buttons_have_identical_fixed_width`를 3버튼 비교로 교체:

```python
def test_clear_buttons_have_identical_fixed_width(main_ui):
    """mmproj/LoRA/MTP 해제 버튼은 폭이 고정이고 서로 같아야 한다.

    회귀 재현: 최소 폭만 지정돼 있으면 행마다 위젯 구성이 달라(LoRA 행에는
    순정모드 그룹, MTP 행에는 사용 라디오가 있음) 창 크기에 따라 버튼 폭이
    서로 다르게 늘어나 틀어져 보인다."""
    buttons = [main_ui.MmprojClearButton, main_ui.LoraClearButton, main_ui.MtpClearButton]
    for b in buttons:
        assert b.minimumWidth() == b.maximumWidth(), f"{b.objectName()} 폭이 고정이 아님"
    widths = {b.minimumWidth() for b in buttons}
    assert len(widths) == 1, "해제 버튼들의 폭이 서로 다름"
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_ui_layout.py -v -k mtp`
Expected: FAIL — `MtpStatusLabel 없음`

- [ ] **Step 3: 구현 — .ui에 MTP 행 삽입**

`Ui/untitled.ui`에서 loraRowLayout을 감싸는 `</item>`(557행, `</layout>` 두 줄 위) **바로 뒤**에 다음 블록 삽입:

```xml
          <item>
           <layout class="QHBoxLayout" name="mtpRowLayout">
            <item>
             <widget class="QLabel" name="MtpStatusLabel">
              <property name="minimumSize">
               <size>
                <width>121</width>
                <height>31</height>
               </size>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;MTP(다중 토큰 예측) draft GGUF입니다. Gemma4류는 별도 파일을 지정하고, Qwen류(베이스 통합형)는 파일 없이 사용 라디오만 켭니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="text">
               <string>MTP</string>
              </property>
             </widget>
            </item>
            <item>
             <widget class="QTextBrowser" name="MtpPathTextBrowser">
              <property name="maximumSize">
               <size>
                <width>16777215</width>
                <height>31</height>
               </size>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;자동 탐색되었거나 수동으로 지정한 MTP GGUF 경로입니다. 비어있는 채로 사용을 켜면 베이스 통합형(Qwen류)으로 간주합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="styleSheet">
               <string notr="true">QTextBrowser {
    border: none;
    background-color: transparent;
}
</string>
              </property>
              <property name="html">
               <string>&lt;!DOCTYPE HTML PUBLIC &quot;-//W3C//DTD HTML 4.0//EN&quot; &quot;http://www.w3.org/TR/REC-html40/strict.dtd&quot;&gt;
&lt;html&gt;&lt;head&gt;&lt;meta name=&quot;qrichtext&quot; content=&quot;1&quot; /&gt;&lt;style type=&quot;text/css&quot;&gt;
p, li { white-space: pre-wrap; }
&lt;/style&gt;&lt;/head&gt;&lt;body style=&quot; font-family:'Gulim'; font-size:9pt; font-weight:400; font-style:normal;&quot;&gt;
&lt;p style=&quot; margin-top:0px; margin-bottom:0px; margin-left:0px; margin-right:0px; -qt-block-indent:0; text-indent:0px;&quot;&gt;(미지정)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
             </widget>
            </item>
            <item>
             <widget class="QLabel" name="MtpEnableLabel">
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;MTP 사용: 켜면 --spec-type draft-mtp로 구동합니다. 경로가 있으면 분리형, 없으면 베이스 통합형으로 간주합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="text">
               <string>MTP 사용</string>
              </property>
             </widget>
            </item>
            <item>
             <widget class="QWidget" name="MtpEnableGroup" native="true">
              <layout class="QHBoxLayout" name="mtpEnableYesNoLayout">
               <item>
                <widget class="QRadioButton" name="MtpEnableButtonYes">
                 <property name="toolTip">
                  <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;MTP를 켭니다. 미지원 모델에서 켜면 기동에 실패할 수 있습니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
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
                <widget class="QRadioButton" name="MtpEnableButtonNo">
                 <property name="toolTip">
                  <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;MTP를 끕니다 (기본).&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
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
            <item>
             <widget class="QPushButton" name="MtpFindButton">
              <property name="minimumSize">
               <size>
                <width>141</width>
                <height>31</height>
               </size>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;MTP GGUF 파일을 수동으로 지정합니다. 지정하면 MTP 사용이 자동으로 켜집니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="text">
               <string>수동 지정</string>
              </property>
             </widget>
            </item>
            <item>
             <widget class="QPushButton" name="MtpClearButton">
              <property name="minimumSize">
               <size>
                <width>75</width>
                <height>31</height>
               </size>
              </property>
              <property name="maximumSize">
               <size>
                <width>75</width>
                <height>31</height>
               </size>
              </property>
              <property name="toolTip">
               <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;지정된 MTP를 해제하고 사용도 끕니다. 베이스 통합형(Qwen류)으로 쓰려면 해제 후 사용 라디오만 다시 켜세요.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
              </property>
              <property name="text">
               <string>해제</string>
              </property>
             </widget>
            </item>
           </layout>
          </item>
```

그리고 `LLMFindGroupBox`의 `minimumSize`(223-228행 근처) height를 행 하나만큼 늘린다:

```xml
         <property name="minimumSize">
          <size>
           <width>791</width>
           <height>205</height>
          </size>
         </property>
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_ui_layout.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/untitled.ui tests/test_ui_layout.py
git commit -m "feat: LLM 탭에 MTP 행 추가 (경로·사용 라디오·수동 지정·해제)"
```

---

### Task 6: config_binding — 로드/저장/자동 선택 + set_mtp_enabled

**Files:**
- Modify: `Ui/config_binding.py` (`_apply_llm_tts_ui`, `save_config`, `apply_auto_select`, 신규 `set_mtp_enabled`)
- Test: `tests/test_ui_controllers.py` (신규 + 기존 4곳 갱신)

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_ui_controllers.py`에 헬퍼와 테스트 추가 (`_fake_controller_with_stock_radios` 근처에 배치):

```python
def _fake_controller_with_mtp_radios(qapp, monkeypatch):
    from PyQt5.QtWidgets import QRadioButton, QWidget
    parent = QWidget()
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    no.setChecked(True)

    w = SimpleNamespace(MtpEnableButtonYes=yes, MtpEnableButtonNo=no)
    monkeypatch.setattr(config_binding, "set_widget_text", lambda root, name, text: None)
    fake_self = SimpleNamespace(w=w, _sync_tts_ui=lambda: None)
    import types
    fake_self.set_model_path = types.MethodType(ConfigBinder.set_model_path, fake_self)
    fake_self.get_model_path = types.MethodType(ConfigBinder.get_model_path, fake_self)
    fake_self._sync_stock_mode_controls = types.MethodType(
        ConfigBinder._sync_stock_mode_controls, fake_self)
    fake_self.set_mtp_enabled = types.MethodType(ConfigBinder.set_mtp_enabled, fake_self)
    return fake_self, yes, no, parent


def test_apply_llm_tts_ui_sets_mtp_radio_from_json_key(qapp, monkeypatch):
    fake_self, yes, no, _keep = _fake_controller_with_mtp_radios(qapp, monkeypatch)

    ConfigBinder._apply_llm_tts_ui(fake_self, {"MTP_ENABLED": True})

    assert yes.isChecked()


def test_apply_llm_tts_ui_sets_mtp_radio_from_db_key(qapp, monkeypatch):
    """DB(serverSettings)는 llm_mtp_enabled를 0/1 정수로 준다."""
    fake_self, yes, no, _keep = _fake_controller_with_mtp_radios(qapp, monkeypatch)

    ConfigBinder._apply_llm_tts_ui(fake_self, {"llm_mtp_enabled": 1})
    assert yes.isChecked()

    ConfigBinder._apply_llm_tts_ui(fake_self, {"llm_mtp_enabled": 0})
    assert no.isChecked()


def test_apply_llm_tts_ui_preserves_mtp_radio_without_key(qapp, monkeypatch):
    """구버전 config/DB 응답에 키가 없으면 기존 라디오 상태를 건드리지 않는다."""
    fake_self, yes, no, _keep = _fake_controller_with_mtp_radios(qapp, monkeypatch)
    yes.setChecked(True)

    ConfigBinder._apply_llm_tts_ui(fake_self, {})

    assert yes.isChecked()


def test_apply_llm_tts_ui_applies_mtp_path(qapp, monkeypatch):
    """저장된 MTP 경로가 표시 위젯에 파일명만으로 반영된다 (JSON/DB 키 공용)."""
    fake_self, set_text_calls, _keep = _fake_controller_capturing_paths(qapp, monkeypatch)

    ConfigBinder._apply_llm_tts_ui(fake_self, {"MTP_PATH": "D:/m/model.mtp.gguf"})
    assert ("MtpPathTextBrowser", "model.mtp.gguf") in set_text_calls

    ConfigBinder._apply_llm_tts_ui(fake_self, {"llm_mtp_path": ""})
    assert ("MtpPathTextBrowser", "(미지정)") in set_text_calls


def test_save_config_writes_mtp_keys(qapp, monkeypatch, tmp_path):
    """저장/로드 왕복: MTP 사용 '네' 체크 상태로 저장하면 config.json에 MTP_ENABLED=true."""
    import json as json_mod
    from PyQt5.QtWidgets import QRadioButton, QWidget
    parent = QWidget()
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    yes.setChecked(True)

    w = SimpleNamespace(MtpEnableButtonYes=yes, MtpEnableButtonNo=no)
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
        gpu=SimpleNamespace(collect_gpu_settings=lambda: ("0", "", []),
                            collect_aux_gpu_selection=lambda prefix: -1),
        ctrl=SimpleNamespace(proc=SimpleNamespace(state=lambda: 0)),
        load_config=lambda: None,
    )
    import types
    fake_self.get_model_path = types.MethodType(ConfigBinder.get_model_path, fake_self)

    ConfigBinder.save_config(fake_self)

    data = json_mod.loads(cfg_path.read_text(encoding="utf-8"))
    assert data["MTP_ENABLED"] is True
    assert data["MTP_PATH"] == ""


def test_apply_auto_select_assigns_mtp_and_turns_radio_on(qapp, monkeypatch, tmp_path):
    """자동 선택 폴더에 mtp GGUF가 있으면 배정하고 MTP 사용 라디오를 자동으로 켠다."""
    from PyQt5.QtWidgets import QRadioButton, QWidget
    folder = tmp_path / "m"
    folder.mkdir()
    (folder / "core.gguf").write_bytes(b"")
    (folder / "model-mtp-F16.gguf").write_bytes(b"")

    parent = QWidget()
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    no.setChecked(True)

    set_text_calls = []
    monkeypatch.setattr(
        config_binding, "set_widget_text",
        lambda root, name, text: set_text_calls.append((name, text)),
    )
    import types
    fake_self = SimpleNamespace(w=SimpleNamespace(MtpEnableButtonYes=yes, MtpEnableButtonNo=no))
    fake_self.set_model_path = types.MethodType(ConfigBinder.set_model_path, fake_self)
    fake_self._sync_stock_mode_controls = types.MethodType(
        ConfigBinder._sync_stock_mode_controls, fake_self)
    fake_self.set_mtp_enabled = types.MethodType(ConfigBinder.set_mtp_enabled, fake_self)

    ConfigBinder.apply_auto_select(fake_self, str(folder))

    assert dict(set_text_calls)["MtpPathTextBrowser"] == "model-mtp-F16.gguf"
    assert yes.isChecked()


def test_apply_auto_select_without_mtp_turns_radio_off(qapp, monkeypatch, tmp_path):
    """자동 선택 폴더에 mtp GGUF가 없으면 라디오를 끈다 (통합형은 사용자가 수동으로 켠다)."""
    from PyQt5.QtWidgets import QRadioButton, QWidget
    folder = tmp_path / "m"
    folder.mkdir()
    (folder / "core.gguf").write_bytes(b"")

    parent = QWidget()
    yes = QRadioButton(parent)
    no = QRadioButton(parent)
    yes.setChecked(True)

    monkeypatch.setattr(config_binding, "set_widget_text", lambda root, name, text: None)
    import types
    fake_self = SimpleNamespace(w=SimpleNamespace(MtpEnableButtonYes=yes, MtpEnableButtonNo=no))
    fake_self.set_model_path = types.MethodType(ConfigBinder.set_model_path, fake_self)
    fake_self._sync_stock_mode_controls = types.MethodType(
        ConfigBinder._sync_stock_mode_controls, fake_self)
    fake_self.set_mtp_enabled = types.MethodType(ConfigBinder.set_mtp_enabled, fake_self)

    ConfigBinder.apply_auto_select(fake_self, str(folder))

    assert no.isChecked()
```

기존 테스트 갱신 4곳:

1. `test_apply_llm_tts_ui_db_row_preserves_existing_model_path` — 끝에 assert 추가:

```python
    assert "MtpPathTextBrowser" not in touched
```

2. `test_apply_llm_tts_ui_applies_db_model_path_keys` — 끝에 assert 추가:

```python
    assert "MtpPathTextBrowser" not in touched
```

3. `test_apply_auto_select_populates_all_paths` — `fake_self._sync_stock_mode_controls = ...` 다음 줄에 추가 (apply_auto_select가 이제 set_mtp_enabled를 호출하므로):

```python
    fake_self.set_mtp_enabled = types.MethodType(ConfigBinder.set_mtp_enabled, fake_self)
```

4. `test_apply_auto_select_clears_core_when_folder_has_no_gguf` — 같은 줄 추가:

```python
    fake_self.set_mtp_enabled = types.MethodType(ConfigBinder.set_mtp_enabled, fake_self)
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v -k mtp`
Expected: FAIL — `AttributeError: type object 'ConfigBinder' has no attribute 'set_mtp_enabled'`

- [ ] **Step 3: 구현**

`Ui/config_binding.py` — `_sync_stock_mode_controls` 메서드 아래에 신규 메서드 추가:

```python
    def set_mtp_enabled(self, on: bool):
        """MTP 사용 라디오를 코드에서 설정한다 (자동 선택·수동 지정·해제 흐름 공용).

        위젯이 없는 축소 환경(테스트 등)에서는 조용히 무시한다."""
        name = "MtpEnableButtonYes" if on else "MtpEnableButtonNo"
        w = getattr(self.w, name, None)
        if w is not None:
            w.setChecked(True)
```

`_apply_llm_tts_ui` — `lora_path` 블록(239-241행 근처) 뒤, 순정모드 `set_radio` 앞에 추가:

```python
        # MTP: 경로 유무가 분리형(파일)·통합형(베이스 내장)을 결정한다. 키 없으면 보존.
        mtp_path = data.get("MTP_PATH", data.get("llm_mtp_path"))
        if mtp_path is not None:
            self.set_model_path("MtpPathTextBrowser", mtp_path, "(미지정)")
        set_radio(("MtpEnableButtonYes", "MtpEnableButtonNo"),
                  data.get("MTP_ENABLED", data.get("llm_mtp_enabled")))
```

`save_config`의 data dict — `"STOCK_MODE": ...` 줄 아래에 추가:

```python
            "MTP_PATH": self.get_model_path("MtpPathTextBrowser"),
            "MTP_ENABLED": get_radio("MtpEnableButtonYes", "MtpEnableButtonNo", False),
```

`apply_auto_select` — `self.set_model_path("LoraPathTextBrowser", ...)` 줄 아래에 추가:

```python
        # MTP: 발견 시 자동 켜짐 / 미발견 시 끔 (통합형은 사용자가 수동으로 켠다)
        mtp = picked.get("mtp")
        self.set_model_path("MtpPathTextBrowser", mtp, "(미지정)")
        self.set_mtp_enabled(bool(mtp))
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/config_binding.py tests/test_ui_controllers.py
git commit -m "feat: config_binding에 MTP 저장·복원·자동 선택 배선 (MTP_PATH/MTP_ENABLED)"
```

---

### Task 7: system_controller — MTP 버튼 배선

**Files:**
- Modify: `Ui/system_controller.py` (버튼 connect ~161-168행 근처, 핸들러 ~395-415행 근처)
- Test: `tests/test_ui_controllers.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_ui_controllers.py` 끝에 추가 (`test_on_auto_select_button_delegates_to_cfg`와 같은 스타일 — 해당 테스트가 import하는 `system_controller_module`/`SystemController` 지역 import 패턴을 그대로 쓴다):

```python
def test_on_mtp_find_button_sets_path_and_enables_radio(qapp, monkeypatch):
    """MTP 수동 지정: 파일을 고르면 경로 반영 + MTP 사용 라디오 자동 켬."""
    import Ui.system_controller as system_controller_module
    from Ui.system_controller import SystemController

    calls = []
    fake_cfg = SimpleNamespace(
        set_model_path=lambda name, path, ph: calls.append(("path", name, path)),
        set_mtp_enabled=lambda on: calls.append(("radio", on)),
    )
    fake = SimpleNamespace(w=SimpleNamespace(), cfg=fake_cfg)
    monkeypatch.setattr(
        system_controller_module.QFileDialog, "getOpenFileName",
        staticmethod(lambda *a, **k: ("D:/m/model.mtp.gguf", "")),
    )

    SystemController.on_mtp_find_button(fake)

    assert ("path", "MtpPathTextBrowser", "D:/m/model.mtp.gguf") in calls
    assert ("radio", True) in calls


def test_on_mtp_find_button_cancel_changes_nothing(qapp, monkeypatch):
    """파일 선택을 취소하면 경로도 라디오도 건드리지 않는다."""
    import Ui.system_controller as system_controller_module
    from Ui.system_controller import SystemController

    calls = []
    fake_cfg = SimpleNamespace(
        set_model_path=lambda name, path, ph: calls.append(("path", name, path)),
        set_mtp_enabled=lambda on: calls.append(("radio", on)),
    )
    fake = SimpleNamespace(w=SimpleNamespace(), cfg=fake_cfg)
    monkeypatch.setattr(
        system_controller_module.QFileDialog, "getOpenFileName",
        staticmethod(lambda *a, **k: ("", "")),
    )

    SystemController.on_mtp_find_button(fake)

    assert calls == []


def test_on_mtp_clear_button_clears_path_and_disables_radio(qapp):
    """MTP 해제: 경로를 지우고 라디오도 끈다 (미지원 베이스에서 켜진 채 남는 함정 방지)."""
    from Ui.system_controller import SystemController

    calls = []
    fake_cfg = SimpleNamespace(
        set_model_path=lambda name, path, ph: calls.append(("path", name, path)),
        set_mtp_enabled=lambda on: calls.append(("radio", on)),
    )
    fake = SimpleNamespace(w=SimpleNamespace(), cfg=fake_cfg)

    SystemController.on_mtp_clear_button(fake)

    assert ("path", "MtpPathTextBrowser", "") in calls
    assert ("radio", False) in calls
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v -k on_mtp`
Expected: FAIL — `AttributeError: ... has no attribute 'on_mtp_find_button'`

- [ ] **Step 3: 구현**

`Ui/system_controller.py` — 버튼 connect 구간(`LoraClearButton` connect, 167-168행 근처) 뒤에 추가:

```python
        if hasattr(self.w, "MtpFindButton"):
            self.w.MtpFindButton.clicked.connect(self.on_mtp_find_button)
        if hasattr(self.w, "MtpClearButton"):
            self.w.MtpClearButton.clicked.connect(self.on_mtp_clear_button)
```

핸들러 — `on_lora_clear_button`(412-415행 근처) 뒤에 추가:

```python
    def on_mtp_find_button(self, *_, **__):
        """MTP draft GGUF 파일을 수동으로 지정합니다. 지정하면 MTP 사용도 자동으로 켭니다."""
        path, _ = QFileDialog.getOpenFileName(self.w, "MTP 파일 선택", "", "GGUF Files (*.gguf)")
        if path:
            self.cfg.set_model_path("MtpPathTextBrowser", path, "(미지정)")
            self.cfg.set_mtp_enabled(True)

    def on_mtp_clear_button(self, *_, **__):
        """지정된 MTP를 해제하고 사용도 끕니다 — 분리형 파일만 지우고 켜진 채 남으면
        미지원 베이스에서 기동 실패하는 함정이 생긴다. 통합형(Qwen류)으로 쓰려면
        해제 후 사용 라디오만 다시 켠다."""
        self.cfg.set_model_path("MtpPathTextBrowser", "", "(미지정)")
        self.cfg.set_mtp_enabled(False)
        logger.info("MTP 해제됨 — MTP 사용이 꺼졌습니다")
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_ui_controllers.py -v`
Expected: 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/system_controller.py tests/test_ui_controllers.py
git commit -m "feat: MTP 수동 지정/해제 버튼 배선 (지정 시 켬, 해제 시 끔)"
```

---

### Task 8: SQL — 스키마/조회/저장에 MTP 컬럼 추가

**Files:**
- Modify: `Core/sql_schema.py` (EXPECTED_SCHEMA ~68행, INSERT_DEFAULT_SERVER_SETTINGS_SQL ~83-96행)
- Modify: `Core/sql.py` (fetch_llm_settings ~294-316행, insert_default_server_settings ~388-415행, save_command ~449-523행)
- Test: `tests/test_sql_register.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_sql_register.py` 끝에 추가:

```python
def test_expected_schema_has_mtp_columns():
    """MTP 설정 영속화 컬럼 — LoRA 컬럼(llm_lora_path/llm_stock_mode)과 동일 패턴."""
    cols = EXPECTED_SCHEMA["serverSettings"]["columns"]
    assert cols["llm_mtp_path"] == "VARCHAR(500) DEFAULT ''"
    assert cols["llm_mtp_enabled"] == "TINYINT(1) DEFAULT 0"


def test_insert_default_sql_includes_mtp_and_placeholder_count_matches():
    """기본값 INSERT SQL에 MTP 컬럼이 있고, %s 개수가 컬럼 수와 일치해야 한다
    (id는 리터럴 1이므로 %s 개수 = 컬럼 목록의 콤마 수)."""
    from Core.sql_schema import INSERT_DEFAULT_SERVER_SETTINGS_SQL as s
    assert "llm_mtp_path" in s
    assert "llm_mtp_enabled" in s
    cols_part = s.split("VALUES")[0]
    assert s.count("%s") == cols_part.count(",")
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_sql_register.py -v -k mtp`
Expected: FAIL — `KeyError: 'llm_mtp_path'`

- [ ] **Step 3: 구현 — sql_schema.py**

EXPECTED_SCHEMA의 serverSettings columns에서 `"llm_stock_mode": "TINYINT(1) DEFAULT 0",` 아래에 추가:

```python
            "llm_mtp_path": "VARCHAR(500) DEFAULT ''",
            "llm_mtp_enabled": "TINYINT(1) DEFAULT 0",
```

`INSERT_DEFAULT_SERVER_SETTINGS_SQL`을 다음으로 교체 (컬럼 2개 + `%s` 2개 추가):

```python
INSERT_DEFAULT_SERVER_SETTINGS_SQL = """ \
      INSERT INTO serverSettings \
      (id, memory_summary_enable, character_concept, command_feedback, command_search, character_name, \
       llm_location, llm_model_file, llm_mmproj_path, llm_lora_path, llm_stock_mode, \
       llm_mtp_path, llm_mtp_enabled, \
       context_length, tts_enable, cpu_threads, \
       llm_cache_quant, llm_tensor_parallel, llm_gpu_index, llm_gpu_split, llm_gpu_layers, \
       llm_temperature, llm_top_k, llm_top_p, llm_min_p, llm_repetition_penalty, llm_presence_penalty, \
       llm_frequency_penalty, \
       tts_language, filter_use_gpu, tts_gpu_index, filter_gpu_index) \
      VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
              %s, %s, %s, %s, %s, \
              %s, %s, %s, %s, %s, %s, %s, \
              %s, %s, %s, %s); \
"""
```

- [ ] **Step 4: 구현 — sql.py**

`fetch_llm_settings`의 SELECT 목록에서 `llm_stock_mode, \` 아래에 추가:

```python
                           llm_mtp_path, \
                           llm_mtp_enabled, \
```

`insert_default_server_settings`의 values 튜플에서 `1 if server_config.LLM.STOCK_MODE else 0,` 아래에 추가 (컬럼 순서와 일치):

```python
                    server_config.LLM.MTP_PATH,
                    1 if server_config.LLM.MTP_ENABLED else 0,
```

`save_command`의 SQL — 컬럼 목록 `llm_location, ... llm_stock_mode, \` 줄을 다음 두 줄로 교체:

```python
               llm_location, llm_model_file, llm_mmproj_path, llm_lora_path, llm_stock_mode, \
               llm_mtp_path, llm_mtp_enabled, \
```

VALUES 첫 줄을 `%s` 2개 늘려 교체:

```python
              VALUES (1, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, \
```

UPDATE 절 `llm_stock_mode = VALUES(llm_stock_mode), \` 아래에 추가:

```python
                  llm_mtp_path = VALUES(llm_mtp_path), \
                  llm_mtp_enabled = VALUES(llm_mtp_enabled), \
```

values 튜플 `1 if server_config.LLM.STOCK_MODE else 0,` 아래에 추가:

```python
            server_config.LLM.MTP_PATH,
            1 if server_config.LLM.MTP_ENABLED else 0,
```

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/test_sql_register.py tests/test_sql_filter.py -v`
Expected: 전부 PASS

- [ ] **Step 6: 커밋**

```bash
git add Core/sql_schema.py Core/sql.py tests/test_sql_register.py
git commit -m "feat: serverSettings에 llm_mtp_path/llm_mtp_enabled 컬럼·조회·저장 추가"
```

---

### Task 9: failure_diagnosis — MTP 기동 실패 진단 규칙

**Files:**
- Modify: `Core/failure_diagnosis.py` (`_RULES` 마지막 항목 뒤)
- Test: `tests/test_failure_diagnosis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_failure_diagnosis.py`의 `test_diagnose_matches_signatures` parametrize 목록 끝에 2개 추가:

```python
    ("common_speculative: speculative decoding failed: draft vocab mismatch",
     "MTP", "MTP 사용"),
    ("srv  load_model: MTP head tensors not found in model",
     "MTP", "MTP 사용"),
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_failure_diagnosis.py -v`
Expected: 새 케이스 2개 FAIL (summary에 "MTP" 없음)

- [ ] **Step 3: 구현**

`Core/failure_diagnosis.py`의 `_RULES` 마지막 항목(파일 접근 권한) 뒤에 추가:

```python
    (_rx(r"mtp.*(?:not\s*found|unsupported|not\s*supported|missing|mismatch|fail)",
         r"(?:unsupported|not\s*supported|invalid|missing).*\bmtp\b",
         r"spec(?:ulative)?\b.*(?:unsupported|not\s*supported|incompatib\w*|mismatch|fail\w*)",
         r"draft[- ]?model.*(?:incompatib\w*|mismatch|vocab)"),
     "MTP/speculative decoding 초기화 실패",
     "모델이 MTP를 지원하지 않거나 MTP GGUF가 잘못됐습니다 — LLM 탭에서 MTP 사용을 끄거나 올바른 MTP GGUF를 지정하세요"),
```

주의: 표는 위에서부터 첫 매칭 승리다. "failed to load model" 류는 기존 4번 규칙이 먼저 잡는데, 그 안내(모델 경로 확인/재다운로드)도 유효하므로 의도된 동작이다. 이 규칙은 마지막에 둔다.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_failure_diagnosis.py -v`
Expected: 전부 PASS (기존 케이스가 새 규칙에 잘못 걸리지 않는지 포함 확인)

- [ ] **Step 5: 커밋**

```bash
git add Core/failure_diagnosis.py tests/test_failure_diagnosis.py
git commit -m "feat: MTP/speculative 기동 실패 진단 규칙 추가"
```

---

### Task 10: 전체 검증 + 수동 확인 항목 정리

- [ ] **Step 1: 전체 테스트 실행**

Run: `python -m pytest tests -q`
Expected: 전부 PASS (0 failed). 실패가 있으면 해당 태스크로 돌아가 수정 후 재실행.

- [ ] **Step 2: 앱 임포트 스모크**

Run: `python -c "import Ui.system_controller, Ui.config_binding, Ui.server_control, Core.LlamaCpp.server_args, Core.LlamaCpp.autoselect, Core.sql, Core.failure_diagnosis; print('OK')"`
Expected: `OK`

- [ ] **Step 3: 잔여 변경 커밋 (있다면)**

```bash
git status --short
```

MTP 관련 파일이 남아 있으면 add 후 커밋: `git commit -m "chore: MTP 지원 마무리"`

- [ ] **Step 4: 수동 확인 항목을 사용자에게 보고**

구현으로 검증 불가능한 항목 (사용자 실행 필요):
1. **실앱 스모크**: 앱 실행 → LLM 탭에 MTP 행 표시 확인 → Gemma4 MTP GGUF 지정 후 서버 시작 → llama-server 인자에 `--spec-type draft-mtp --spec-draft-model ...` 확인, 응답 속도 변화 확인.
2. **SQL 탭 테이블 등록 버튼 1회**: 기존 DB에 `llm_mtp_path`/`llm_mtp_enabled` 컬럼 반영.
3. **통합형 확인** (Qwen류 모델 보유 시): 경로 없이 라디오만 켜고 기동 → `--spec-type draft-mtp`만 전달되는지 확인.
