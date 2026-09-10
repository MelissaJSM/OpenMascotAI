# LLM API 모드 1차 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 로컬 llama-server 대신 OpenAI 호환 외부 LLM API(OpenAI·Gemini·OpenRouter·Groq·사용자 정의)로 채팅·자비스·관찰·선톡·알림·기억 추출을 돌리는 "API 모드"를 추가한다. 기본은 로컬이며 로컬 경로는 바이트 단위로 불변이다.

**Architecture:** `Core/ai/llm_handler.py`가 유일한 LLM HTTP 관문이므로, 거기서 "URL·헤더·모델명·페이로드 변환·재시도·헬스"만 `Core/ai/providers/` 인터페이스로 뽑는다(전송·SSE 리더는 두 프로바이더가 공유). 로컬 프로바이더는 기존 동작을 위임만 하고, OpenAI 호환 프로바이더가 로컬 전용 필드를 걷어내고 `response_format`·`max_tokens` 상한·샘플링을 매핑한다. Supervisor는 API 모드에서 llama-server를 띄우지 않고 60초마다 `GET /models`로 램프를 정하며, ASR은 LLM 결정에 의존하지 않고 자기 백엔드를 고른다. 관리 UI는 모니터링 상단 토글과 LLM 탭 API 화면을 얻고, API 키는 DPAPI 암호화 파일에만 둔다.

**Tech Stack:** Python 3.13 / FastAPI / requests / httpx(관리 서버) / ctypes(DPAPI) / SQLite / 바닐라 ES 모듈 JS. 테스트는 pytest(`venv\Scripts\python.exe -m pytest`). 스펙: `docs/superpowers/specs/2026-09-10-llm-api-mode-design.md`.

**작업 규칙(모든 태스크 공통)**
- 작업 디렉터리는 `OpenMascotAI_Server/`. 테스트 명령은 항상 `venv\Scripts\python.exe -m pytest ... -q`.
- 로컬 모드 회귀 0: 각 태스크 끝에 `-m pytest -q`로 전체(현재 2099개)가 통과해야 한다.
- 커밋 메시지는 한국어, 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>` 줄을 붙인다.
- 새 모듈은 `Core/<패키지>/`에 둔다(CLAUDE.md 규칙 3). 관리 프로세스(Core/manager)는 무거운 모듈(transformers 등)을 import하면 안 된다 — `Core.ai.llm_handler`는 관리 프로세스에서 절대 import하지 않는다.

**파일 구조(신규 / 수정)**
```
Core/runtime/server_config.py        (수정) LLM.PROVIDER_MODE·class API·DB_TO_APPLY·_apply·snapshot·is_api_mode·llm_context_tokens
Core/runtime/secrets.py              (신규) API 키 암호화 저장(DPAPI/파일 600)
Core/db/sql_schema.py                (수정) serverSettings 컬럼 5개
Core/db/sql_settings.py              (수정) SAVE_COLUMNS·values
Core/ai/providers/__init__.py        (신규)
Core/ai/providers/base.py            (신규) Capabilities·LlmProvider·PURPOSE_*·LLMUnauthorized
Core/ai/providers/presets.py         (신규) 프리셋 표
Core/ai/providers/llama_local.py     (신규) 로컬 프로바이더(llm_handler 위임)
Core/ai/providers/openai_compat.py   (신규) OpenAI 호환 프로바이더
Core/ai/providers/registry.py        (신규) active()/reset()
Core/ai/llm_handler.py               (수정) 프로바이더 시임(seam)·purpose·재시도·usage·[DONE] 관용
Core/ai/context_guard.py             (수정) count_tokens 미지원 프로바이더면 None
Core/server/handlers/chat.py         (수정) _context_tokens → server_config.llm_context_tokens
Core/server/handlers/notification.py (수정) stream_plain_response(purpose=)
Core/server/app.py                   (수정) API 모드 게이트·워밍업 생략
Core/hardware/gpu_roles.py           (수정) provider_mode 인자
Core/manager/supervisor.py           (수정) 스냅샷 provider_mode·llm_backend·_start_locked 분기
Core/manager/supervisor_launch.py    (수정) _start_llm_api·포트/env 생략·_decide_asr_backend
Core/manager/supervisor_health.py    (수정) API 도달성 프로브(60틱)
Core/manager/config_service.py       (수정) validate_api_settings
Core/manager/routes/config.py        (수정) PUT 검증 훅 연결
Core/manager/routes/llm_api.py       (신규) /api/llm/presets·api-key·test
Core/manager/routes/__init__.py      (수정) 라우터 등록
Core/manager/routes/character.py     (수정) API 모드 409
Ui/web/js/tabs/llm/api_view.js       (신규) API 화면 카드 3개
Ui/web/js/tabs/llm.js                (수정) 로컬/API 뷰 전환·수집
Ui/web/js/tabs/monitoring.js         (수정) 모드 토글
Ui/web/js/main.js                    (수정) 모드 전환 오케스트레이션
Ui/web/js/tabs/ttsfilter.js          (수정) API 모드 안내 한 줄
Ui/web/css/style.css                 (수정) 세그먼트 토글
tests/runtime/test_server_config_api_mode.py, tests/runtime/test_secrets.py,
tests/ai/test_providers_*.py, tests/ai/test_llm_handler_api_mode.py,
tests/manager/test_supervisor_api_mode.py, tests/manager/test_routes_llm_api.py,
tests/hardware/test_gpu_roles.py(추가), tests/server/test_startup_api_mode.py
```

---

### Task 1: server_config — 모드·API 설정 키

**Files:**
- Modify: `Core/runtime/server_config.py:57-137` (LLM 클래스), `:217-257` (DB_TO_APPLY), `:285-383` (_apply), `:385-443` (snapshot)
- Test: `tests/runtime/test_server_config_api_mode.py` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/runtime/test_server_config_api_mode.py
"""API 모드 설정 키(스펙 2026-09-10 §3-1) — 기본은 local, 정규화, 라운드트립, 컨텍스트 헬퍼."""
import pytest

import Core.runtime.server_config as server_config


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def test_defaults_are_local_mode():
    server_config._apply({})
    assert server_config.LLM.PROVIDER_MODE == "local"
    assert server_config.API.PRESET == "openai"
    assert server_config.API.BASE_URL == ""
    assert server_config.API.MODEL == ""
    assert server_config.API.CONTEXT_TOKENS == 128000
    assert server_config.is_api_mode() is False


def test_normalize_provider_mode_rejects_garbage():
    assert server_config.normalize_provider_mode("api") == "api"
    assert server_config.normalize_provider_mode(" API ") == "api"
    assert server_config.normalize_provider_mode("local") == "local"
    assert server_config.normalize_provider_mode("cloud") == "local"
    assert server_config.normalize_provider_mode(None) == "local"


def test_apply_and_snapshot_roundtrip_api_keys():
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "gemini",
                          "API_BASE_URL": "http://x/v1", "API_MODEL": "m1",
                          "API_CONTEXT_TOKENS": "32000"})
    assert server_config.is_api_mode() is True
    snap = server_config.snapshot()
    assert snap["LLM_PROVIDER_MODE"] == "api"
    assert snap["API_PRESET"] == "gemini"
    assert snap["API_BASE_URL"] == "http://x/v1"
    assert snap["API_MODEL"] == "m1"
    assert snap["API_CONTEXT_TOKENS"] == 32000
    server_config._apply(snap)
    assert server_config.snapshot() == snap


def test_unknown_preset_falls_back_to_openai_and_bad_context_to_default():
    server_config._apply({"API_PRESET": "nope", "API_CONTEXT_TOKENS": "-5"})
    assert server_config.API.PRESET == "openai"
    assert server_config.API.CONTEXT_TOKENS == 128000


def test_llm_context_tokens_follows_mode():
    server_config._apply({"CONTEXT": 12288, "API_CONTEXT_TOKENS": 200000, "LLM_PROVIDER_MODE": "local"})
    assert server_config.llm_context_tokens() == 12288
    server_config._apply({"CONTEXT": 12288, "API_CONTEXT_TOKENS": 200000, "LLM_PROVIDER_MODE": "api"})
    assert server_config.llm_context_tokens() == 200000


def test_db_to_apply_has_api_columns():
    for col, key in {"llm_provider_mode": "LLM_PROVIDER_MODE", "api_preset": "API_PRESET",
                     "api_base_url": "API_BASE_URL", "api_model": "API_MODEL",
                     "api_context_tokens": "API_CONTEXT_TOKENS"}.items():
        assert server_config.DB_TO_APPLY[col] == key
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/runtime/test_server_config_api_mode.py -q`
Expected: FAIL — `AttributeError: ... has no attribute 'PROVIDER_MODE'` / `normalize_provider_mode`

- [ ] **Step 3: server_config 구현**

`class LLM:`의 `CHAT_WEB_TOOLS` 정의 아래(137행 근처)에 추가:

```python
    # LLM 프로바이더 모드(스펙 2026-09-10 llm-api-mode §3-1): local=llama-server, api=외부 OpenAI 호환 API.
    # 기본은 언제나 local — API는 VRAM 부족 사용자용 보조 모드다(사용자 결정, 재논의 금지).
    PROVIDER_MODE: str = "local"


PROVIDER_MODES = ("local", "api")
API_PRESETS = ("openai", "gemini", "openrouter", "groq", "custom")


def normalize_provider_mode(value) -> str:
    """'api'만 api, 나머지(None·오타·구버전)는 전부 local."""
    return "api" if str(value or "").strip().lower() == "api" else "local"


def normalize_api_preset(value) -> str:
    v = str(value or "").strip().lower()
    return v if v in API_PRESETS else "openai"


class API:
    """외부 LLM API 설정(단일 프로바이더, 스펙 §3-1). 키는 DB가 아니라 Core/runtime/secrets.py에 있다."""
    PRESET: str = "openai"          # API_PRESETS 중 하나
    BASE_URL: str = ""              # 빈 값이면 프리셋 기본 URL(providers/presets.py)
    MODEL: str = ""                 # 모델 ID
    CONTEXT_TOKENS: int = 128000    # 히스토리 예산 계산용 컨텍스트 크기


def is_api_mode() -> bool:
    return LLM.PROVIDER_MODE == "api"


def llm_context_tokens() -> int:
    """모드에 맞는 컨텍스트 크기 — 히스토리 예산·응답 한도 계산의 단일 출처."""
    if is_api_mode():
        return int(API.CONTEXT_TOKENS)
    try:
        return int(LLM.CONTEXT)
    except (TypeError, ValueError):
        return 4096
```

`DB_TO_APPLY`의 `"chat_web_tools": "CHAT_WEB_TOOLS",` 다음 줄에 추가:

```python
    # LLM API 모드(2026-09-10)
    "llm_provider_mode": "LLM_PROVIDER_MODE", "api_preset": "API_PRESET",
    "api_base_url": "API_BASE_URL", "api_model": "API_MODEL",
    "api_context_tokens": "API_CONTEXT_TOKENS",
```

`_apply`의 `LLM.CHAT_WEB_TOOLS = ...` 줄 다음에 추가:

```python
    # LLM API 모드 — 기본 local. 프리셋·컨텍스트는 정규화한다(_positive_int는 0 이하를 기본값으로).
    LLM.PROVIDER_MODE = normalize_provider_mode(data.get("LLM_PROVIDER_MODE", "local"))
    API.PRESET = normalize_api_preset(data.get("API_PRESET", "openai"))
    API.BASE_URL = str(data.get("API_BASE_URL", "") or "").strip()
    API.MODEL = str(data.get("API_MODEL", "") or "").strip()
    API.CONTEXT_TOKENS = _positive_int(data.get("API_CONTEXT_TOKENS"), 128000)
```

`snapshot()`의 `"CHAT_WEB_TOOLS": LLM.CHAT_WEB_TOOLS,` 다음 줄에 추가:

```python
        # LLM API 모드
        "LLM_PROVIDER_MODE": LLM.PROVIDER_MODE, "API_PRESET": API.PRESET,
        "API_BASE_URL": API.BASE_URL, "API_MODEL": API.MODEL,
        "API_CONTEXT_TOKENS": API.CONTEXT_TOKENS,
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/runtime/test_server_config_api_mode.py tests/runtime/test_server_config.py -q`
Expected: 신규 6개 PASS. 기존 `test_save_command_columns_match_db_to_apply_keys`(tests/db)는 아직 SAVE_COLUMNS가 없어 실패한다 — Task 2에서 고친다.

- [ ] **Step 5: 커밋**

```bash
git add Core/runtime/server_config.py tests/runtime/test_server_config_api_mode.py
git commit -m "feat(config): LLM 프로바이더 모드(local/api)·API 설정 키 5종 + 컨텍스트 헬퍼(스펙 2026-09-10 §3-1)"
```

---

### Task 2: DB 컬럼·저장

**Files:**
- Modify: `Core/db/sql_schema.py:57-59` (serverSettings columns), `Core/db/sql_settings.py:16-39` (SAVE_COLUMNS), `:81-138` (values)
- Test: `tests/db/test_sql_filter.py` (추가)

- [ ] **Step 1: 실패하는 테스트 작성** — `tests/db/test_sql_filter.py` 끝에 추가

```python
def test_settings_row_defaults_provider_mode_local(db):
    """API 모드 컬럼 5종의 DDL DEFAULT = 코드 기본값(local/openai/''/''/128000)."""
    row = _settings_row(db)
    assert row["llm_provider_mode"] == "local"
    assert row["api_preset"] == "openai"
    assert row["api_base_url"] == ""
    assert row["api_model"] == ""
    assert row["api_context_tokens"] == 128000


def test_save_command_persists_api_mode_columns(db, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api", raising=False)
    monkeypatch.setattr(server_config.API, "PRESET", "groq", raising=False)
    monkeypatch.setattr(server_config.API, "BASE_URL", "http://g/v1", raising=False)
    monkeypatch.setattr(server_config.API, "MODEL", "llama-x", raising=False)
    monkeypatch.setattr(server_config.API, "CONTEXT_TOKENS", 8192, raising=False)
    assert db.save_command() is True
    row = _settings_row(db)
    assert row["llm_provider_mode"] == "api"
    assert row["api_preset"] == "groq"
    assert row["api_base_url"] == "http://g/v1"
    assert row["api_model"] == "llama-x"
    assert row["api_context_tokens"] == 8192
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/db/test_sql_filter.py -q`
Expected: FAIL — `IndexError: No item with that key`(컬럼 없음) + 3중 목록 가드 실패

- [ ] **Step 3: 스키마·저장 구현**

`sql_schema.py` serverSettings columns의 `"chat_web_tools": "INTEGER DEFAULT 1",` 다음에:

```python
            # LLM API 모드(2026-09-10 스펙 §3-1). 기본 local — API는 보조 모드. 키는 DB에 두지 않는다.
            "llm_provider_mode": "TEXT NOT NULL DEFAULT 'local'",
            "api_preset": "TEXT NOT NULL DEFAULT 'openai'",
            "api_base_url": "TEXT NOT NULL DEFAULT ''",
            "api_model": "TEXT NOT NULL DEFAULT ''",
            "api_context_tokens": "INTEGER NOT NULL DEFAULT 128000",
```

`sql_settings.py` `SAVE_COLUMNS`의 `"chat_web_tools",` 다음에:

```python
    "llm_provider_mode", "api_preset", "api_base_url", "api_model", "api_context_tokens",
```

`values` 튜플의 `1 if server_config.LLM.CHAT_WEB_TOOLS else 0,` 다음에(순서가 SAVE_COLUMNS와 같아야 한다):

```python
            server_config.LLM.PROVIDER_MODE,
            server_config.API.PRESET,
            server_config.API.BASE_URL,
            server_config.API.MODEL,
            int(server_config.API.CONTEXT_TOKENS),
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/db tests/runtime -q`
Expected: 전부 PASS (3중 목록 가드 포함)

- [ ] **Step 5: 커밋**

```bash
git add Core/db/sql_schema.py Core/db/sql_settings.py tests/db/test_sql_filter.py
git commit -m "feat(db): serverSettings에 llm_provider_mode·api_* 컬럼 5종(기본 local) + save_command"
```

---

### Task 3: API 키 암호화 저장(`Core/runtime/secrets.py`)

**Files:**
- Create: `Core/runtime/secrets.py`
- Test: `tests/runtime/test_secrets.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/runtime/test_secrets.py
"""API 키 저장(스펙 §3-2) — 프리셋별 저장·조회·삭제, 마스킹, 손상 파일, 리눅스 권한, 파일 캐시."""
import json
import os
import sys

import pytest

from Core.runtime import secrets as sec


@pytest.fixture
def store(tmp_path, monkeypatch):
    path = tmp_path / "secrets.json"
    monkeypatch.setattr(sec, "SECRETS_PATH", str(path))
    sec.reset_cache()
    return path


def test_roundtrip_per_preset(store):
    sec.set_api_key("openai", "sk-abc123")
    sec.set_api_key("gemini", "AIza-xyz")
    assert sec.get_api_key("openai") == "sk-abc123"
    assert sec.get_api_key("gemini") == "AIza-xyz"
    assert sec.get_api_key("groq") is None


def test_file_never_contains_plaintext_on_windows(store):
    if sys.platform != "win32":
        pytest.skip("DPAPI는 Windows 전용")
    sec.set_api_key("openai", "sk-plaintext-should-not-appear")
    raw = store.read_text(encoding="utf-8")
    assert "sk-plaintext-should-not-appear" not in raw
    assert json.loads(raw)["api_keys"]["openai"]["scheme"] == "dpapi"


def test_delete_and_missing_file(store):
    assert sec.get_api_key("openai") is None          # 파일 없음
    sec.set_api_key("openai", "k")
    sec.delete_api_key("openai")
    assert sec.get_api_key("openai") is None
    assert json.loads(store.read_text(encoding="utf-8"))["api_keys"] == {}


def test_corrupt_file_returns_none_and_does_not_raise(store):
    store.write_text("{not json", encoding="utf-8")
    sec.reset_cache()
    assert sec.get_api_key("openai") is None
    sec.set_api_key("openai", "k2")                   # 손상 파일은 덮어쓴다
    assert sec.get_api_key("openai") == "k2"


def test_mask():
    assert sec.mask("sk-abcdefgh") == "••••efgh"
    assert sec.mask("abc") == "••••"
    assert sec.mask("") == ""
    assert sec.mask(None) == ""


def test_reload_when_file_changes_on_disk(store):
    sec.set_api_key("openai", "first")
    assert sec.get_api_key("openai") == "first"
    # 다른 프로세스(관리 서버)가 파일을 바꾼 상황 — mtime이 달라지면 다시 읽는다
    data = json.loads(store.read_text(encoding="utf-8"))
    data["api_keys"]["openai"] = sec._encode("second")
    store.write_text(json.dumps(data), encoding="utf-8")
    os.utime(store, (os.path.getmtime(store) + 5, os.path.getmtime(store) + 5))
    assert sec.get_api_key("openai") == "second"


@pytest.mark.skipif(sys.platform == "win32", reason="POSIX 권한")
def test_posix_file_mode_600(store):
    sec.set_api_key("openai", "k")
    assert oct(os.stat(store).st_mode & 0o777) == "0o600"
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/runtime/test_secrets.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.runtime.secrets'`

- [ ] **Step 3: 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/runtime/secrets.py
# 외부 LLM API 키 저장(스펙 2026-09-10 llm-api-mode §3-2).
#   · 위치 data/secrets.json — DB·설정 스냅샷·로그 어디에도 키를 넣지 않는다(3경로 평문 노출 차단).
#   · Windows: DPAPI(CryptProtectData, 현재 사용자 범위)로 암호화. 리눅스: 평문 + 파일 권한 600.
#   · 프리셋별로 따로 기억한다 — 프리셋을 오가도 재입력이 없다.
#   · 메인 서버와 관리 서버가 같은 파일을 본다: mtime이 바뀌면 다시 읽는다(요청마다 stat 1회).
#   · 어떤 실패(손상·복호화 불가)도 예외를 내지 않고 None — 램프/힌트가 사용자에게 알린다.
# ──────────────────────────────────────────────────────────────────────────────
import base64
import json
import logging
import os
import sys
import threading
from typing import Dict, Optional

logger = logging.getLogger("system.secrets")

SECRETS_PATH = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "data", "secrets.json"))
_IS_WINDOWS = sys.platform == "win32"
_lock = threading.Lock()
_cache: Optional[dict] = None
_cache_mtime: Optional[float] = None
_warned = False


def reset_cache() -> None:
    """테스트·경로 교체용."""
    global _cache, _cache_mtime, _warned
    _cache = None
    _cache_mtime = None
    _warned = False


def mask(key) -> str:
    """UI 힌트용 — 뒤 4자만 남긴다(짧으면 전부 가린다)."""
    if not key:
        return ""
    s = str(key)
    return "••••" + s[-4:] if len(s) > 4 else "••••"


# ── DPAPI ────────────────────────────────────────────────────────────────────
def _dpapi(data: bytes, protect: bool) -> bytes:
    import ctypes
    import ctypes.wintypes as wt

    class DATA_BLOB(ctypes.Structure):
        _fields_ = [("cbData", wt.DWORD), ("pbData", ctypes.POINTER(ctypes.c_char))]

    buf = ctypes.create_string_buffer(data, len(data))
    inp = DATA_BLOB(len(data), ctypes.cast(buf, ctypes.POINTER(ctypes.c_char)))
    out = DATA_BLOB()
    fn = ctypes.windll.crypt32.CryptProtectData if protect else ctypes.windll.crypt32.CryptUnprotectData
    if protect:
        ok = fn(ctypes.byref(inp), None, None, None, None, 0, ctypes.byref(out))
    else:
        ok = fn(ctypes.byref(inp), None, None, None, None, 0, ctypes.byref(out))
    if not ok:
        raise OSError(f"DPAPI {'protect' if protect else 'unprotect'} 실패 (WinError {ctypes.GetLastError()})")
    try:
        return ctypes.string_at(out.pbData, out.cbData)
    finally:
        ctypes.windll.kernel32.LocalFree(out.pbData)


def _encode(key: str) -> dict:
    raw = key.encode("utf-8")
    if _IS_WINDOWS:
        return {"scheme": "dpapi", "data": base64.b64encode(_dpapi(raw, True)).decode("ascii")}
    return {"scheme": "plain", "data": base64.b64encode(raw).decode("ascii")}


def _decode(entry: dict) -> Optional[str]:
    try:
        blob = base64.b64decode(str(entry.get("data", "")))
        scheme = entry.get("scheme")
        if scheme == "dpapi":
            if not _IS_WINDOWS:
                return None
            return _dpapi(blob, False).decode("utf-8")
        if scheme == "plain":
            return blob.decode("utf-8")
    except Exception as e:      # noqa: BLE001 — 손상·다른 계정 암호문: None으로 강등
        _warn_once(f"API 키 복호화 실패: {e}")
    return None


def _warn_once(msg: str) -> None:
    global _warned
    if not _warned:
        _warned = True
        logger.warning(msg)


# ── 파일 ─────────────────────────────────────────────────────────────────────
def _load() -> dict:
    """캐시된 파일 내용. mtime이 바뀌었으면 다시 읽는다. 없거나 손상이면 빈 구조."""
    global _cache, _cache_mtime
    try:
        mtime = os.path.getmtime(SECRETS_PATH)
    except OSError:
        _cache, _cache_mtime = {"version": 1, "api_keys": {}}, None
        return _cache
    if _cache is not None and _cache_mtime == mtime:
        return _cache
    try:
        with open(SECRETS_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
        if not isinstance(data, dict) or not isinstance(data.get("api_keys"), dict):
            raise ValueError("구조 불일치")
    except Exception as e:      # noqa: BLE001
        _warn_once(f"secrets.json 읽기 실패 — 빈 것으로 취급: {e}")
        data = {"version": 1, "api_keys": {}}
    _cache, _cache_mtime = data, mtime
    return data


def _save(data: dict) -> None:
    global _cache, _cache_mtime
    os.makedirs(os.path.dirname(SECRETS_PATH), exist_ok=True)
    tmp = SECRETS_PATH + ".tmp"
    old_umask = os.umask(0o077)
    try:
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(data, f, ensure_ascii=False, indent=2)
        os.replace(tmp, SECRETS_PATH)
        if not _IS_WINDOWS:
            os.chmod(SECRETS_PATH, 0o600)
    finally:
        os.umask(old_umask)
    _cache, _cache_mtime = data, os.path.getmtime(SECRETS_PATH)


# ── 공개 API ─────────────────────────────────────────────────────────────────
def get_api_key(preset: str) -> Optional[str]:
    with _lock:
        entry = _load()["api_keys"].get(str(preset))
    if not isinstance(entry, dict):
        return None
    return _decode(entry) or None


def set_api_key(preset: str, key: str) -> None:
    key = str(key or "").strip()
    if not key:
        raise ValueError("빈 키는 저장하지 않는다 — delete_api_key를 쓴다")
    with _lock:
        data = _load()
        data["api_keys"][str(preset)] = _encode(key)
        _save(data)


def delete_api_key(preset: str) -> None:
    with _lock:
        data = _load()
        data["api_keys"].pop(str(preset), None)
        _save(data)


def has_api_key(preset: str) -> bool:
    return get_api_key(preset) is not None


def key_hint(preset: str) -> str:
    return mask(get_api_key(preset))
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/runtime/test_secrets.py -q`
Expected: 7 passed(POSIX 권한 테스트는 Windows에서 skip)

- [ ] **Step 5: `.gitignore` 확인** — `data/`가 이미 gitignore 대상인지 `git check-ignore OpenMascotAI_Server/data/secrets.json`로 확인. 무시되지 않으면 `OpenMascotAI_Server/.gitignore`에 `data/secrets.json` 한 줄 추가.

- [ ] **Step 6: 커밋**

```bash
git add Core/runtime/secrets.py tests/runtime/test_secrets.py
git commit -m "feat(runtime): API 키 암호화 저장소 secrets.py(DPAPI/600, 프리셋별, mtime 캐시)"
```

---

### Task 4: 프로바이더 패키지 뼈대 — base·presets·registry

**Files:**
- Create: `Core/ai/providers/__init__.py`, `Core/ai/providers/base.py`, `Core/ai/providers/presets.py`, `Core/ai/providers/registry.py`
- Test: `tests/ai/test_providers_base.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/ai/test_providers_base.py
"""프로바이더 뼈대 — 프리셋 표·기본 URL·registry 모드 분기·캐시 무효화."""
import pytest

import Core.runtime.server_config as server_config
from Core.ai.providers import base, presets, registry


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    registry.reset()
    yield
    server_config._apply(snap)
    registry.reset()


def test_presets_cover_config_list_and_have_urls():
    assert set(presets.PRESETS) == set(server_config.API_PRESETS)
    assert presets.base_url_for("openai", "") == "https://api.openai.com/v1"
    assert presets.base_url_for("gemini", "") == "https://generativelanguage.googleapis.com/v1beta/openai"
    assert presets.base_url_for("openrouter", "") == "https://openrouter.ai/api/v1"
    assert presets.base_url_for("groq", "") == "https://api.groq.com/openai/v1"
    assert presets.base_url_for("custom", "") == ""
    assert presets.base_url_for("openai", "http://my/v1/") == "http://my/v1"   # 사용자 값 우선·끝 슬래시 제거


def test_presets_listing_for_ui():
    rows = presets.listing()
    assert rows[0] == {"key": "openai", "label": "OpenAI", "base_url": "https://api.openai.com/v1"}
    assert [r["key"] for r in rows] == list(server_config.API_PRESETS)


def test_registry_returns_local_by_default():
    server_config._apply({})
    p = registry.active()
    assert p.name == "llama_local"
    assert p.capabilities.grammar and p.capabilities.id_slot and p.capabilities.serialize
    assert registry.active() is p          # 캐시


def test_registry_switches_to_openai_compat_and_invalidates_on_change():
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "groq", "API_MODEL": "m"})
    p = registry.active()
    assert p.name == "openai_compat"
    assert not p.capabilities.grammar and not p.capabilities.id_slot and not p.capabilities.serialize
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "groq", "API_MODEL": "m2"})
    assert registry.active() is not p      # 모델이 바뀌면 새 인스턴스


def test_purpose_constants_are_stable():
    assert base.PURPOSE_CHAT == "chat" and base.PURPOSE_JARVIS == "jarvis"
    assert base.PURPOSE_OBSERVE == "observe" and base.PURPOSE_OBSERVE_SPEAK == "observe_speak"
    assert base.PURPOSE_OBSERVE_LOOKUP == "observe_lookup" and base.PURPOSE_NOTIFICATION == "notification"
    assert base.PURPOSE_MEMORY == "memory"
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/ai/test_providers_base.py -q`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.ai.providers'`

- [ ] **Step 3: 구현**

`Core/ai/providers/__init__.py`:
```python
# Core/ai/providers — LLM 프로바이더(로컬 llama-server / OpenAI 호환 API) 인터페이스와 등록부.
# llm_handler가 유일한 소비자다. 이 패키지는 Core.ai.llm_handler를 모듈 톱레벨에서 import하지 않는다
# (관리 프로세스가 registry를 쓰므로 transformers가 딸려오면 안 된다).
```

`Core/ai/providers/base.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/base.py
# 프로바이더 인터페이스(스펙 2026-09-10 llm-api-mode §4-1). llm_handler는 전송·SSE 리더를 갖고,
# 프로바이더는 "어디로·어떤 헤더로·어떤 모델명으로·페이로드를 어떻게 바꿔·실패하면 어떻게 재시도하고·
# 살아 있는지"만 답한다. 기본 구현은 전부 무변환(로컬이 이 기본을 그대로 쓴다).
# ──────────────────────────────────────────────────────────────────────────────
from dataclasses import dataclass
from typing import Optional

PURPOSE_CHAT = "chat"
PURPOSE_JARVIS = "jarvis"
PURPOSE_OBSERVE = "observe"
PURPOSE_OBSERVE_SPEAK = "observe_speak"
PURPOSE_OBSERVE_LOOKUP = "observe_lookup"
PURPOSE_NOTIFICATION = "notification"
PURPOSE_MEMORY = "memory"


class LLMUnauthorized(RuntimeError):
    """API 키 거부(401/403) — 재시도하지 않는다. 사용자에게 키 확인을 안내한다."""


@dataclass(frozen=True)
class Capabilities:
    grammar: bool          # GBNF grammar 필드
    id_slot: bool          # KV 슬롯 고정
    lora_toggle: bool      # 요청 단위 lora 스케일 + /lora-adapters
    special_stop: bool     # 모델 스페셜 stop 토큰 전송
    count_tokens: bool     # /apply-template + /tokenize 실측
    serialize: bool        # model_lock 전역 직렬화
    warmup: bool           # 기동 워밍업
    gate_on_health: bool   # WS 접속 게이트가 health()를 기다림
    requires_done: bool    # SSE 정상 종료에 data: [DONE] 필수
    local_tokenizer: bool  # transformers GGUF 토크나이저 로드 시도
    http_retry: bool       # 429/5xx/타임아웃 재시도


class LlmProvider:
    name: str = "base"
    capabilities: Capabilities

    def chat_url(self) -> str:
        raise NotImplementedError

    def headers(self) -> dict:
        return {}

    def model_name(self) -> str:
        raise NotImplementedError

    def context_tokens(self) -> int:
        raise NotImplementedError

    def transform_payload(self, payload: dict, purpose: str) -> dict:
        """와이어 형식으로 변환한 새 dict(원본 불변). 기본은 무변환."""
        return payload

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        """HTTP 오류 뒤 1회 재시도할 페이로드. None이면 재시도 없음."""
        return None

    def health(self) -> dict:
        """{"status": "ok"|"loading"|"down"|"error"|"unauthorized", "detail": str, "latency_ms": int}"""
        raise NotImplementedError
```

`Core/ai/providers/presets.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/presets.py
# OpenAI 호환 프리셋 표(스펙 §3-1) — 단일 출처. UI는 /api/llm/presets로 이 표를 받는다.
# ──────────────────────────────────────────────────────────────────────────────
PRESETS = {
    "openai":     {"label": "OpenAI",        "base_url": "https://api.openai.com/v1"},
    "gemini":     {"label": "Google Gemini", "base_url": "https://generativelanguage.googleapis.com/v1beta/openai"},
    "openrouter": {"label": "OpenRouter",    "base_url": "https://openrouter.ai/api/v1"},
    "groq":       {"label": "Groq",          "base_url": "https://api.groq.com/openai/v1"},
    "custom":     {"label": "사용자 정의",     "base_url": ""},
}
_ORDER = ("openai", "gemini", "openrouter", "groq", "custom")


def base_url_for(preset: str, user_value: str) -> str:
    """사용자 입력이 있으면 그것(끝 슬래시 제거), 없으면 프리셋 기본 URL."""
    v = str(user_value or "").strip().rstrip("/")
    if v:
        return v
    return PRESETS.get(preset, PRESETS["custom"])["base_url"]


def listing() -> list:
    return [{"key": k, "label": PRESETS[k]["label"], "base_url": PRESETS[k]["base_url"]} for k in _ORDER]
```

`Core/ai/providers/registry.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/registry.py
# 설정값 → 활성 프로바이더 1개(스펙 §4-2). (모드, 프리셋, base_url, 모델, 컨텍스트)가 같으면 같은
# 인스턴스를 돌려준다 — 프로세스 안에서 설정이 바뀌면(관리 서버 PUT) 다음 호출부터 새 인스턴스.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

import Core.runtime.server_config as server_config
from Core.ai.providers.base import LlmProvider

_active: Optional[LlmProvider] = None
_signature: Optional[tuple] = None


def _current_signature() -> tuple:
    if server_config.is_api_mode():
        return ("api", server_config.API.PRESET, server_config.API.BASE_URL,
                server_config.API.MODEL, int(server_config.API.CONTEXT_TOKENS))
    return ("local",)


def active() -> LlmProvider:
    global _active, _signature
    sig = _current_signature()
    if _active is not None and sig == _signature:
        return _active
    if sig[0] == "api":
        from Core.ai.providers.openai_compat import OpenAICompatProvider
        _active = OpenAICompatProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
    else:
        from Core.ai.providers.llama_local import LlamaLocalProvider
        _active = LlamaLocalProvider()
    _signature = sig
    return _active


def reset() -> None:
    """테스트용 — 캐시를 비운다."""
    global _active, _signature
    _active = None
    _signature = None
```

Task 5·6 이전이라 `llama_local`·`openai_compat`이 아직 없다. 이 태스크의 테스트를 통과시키려면 두 모듈의 **최소 골격**을 여기서 함께 만든다(Task 5·6에서 본문을 채운다):

`Core/ai/providers/llama_local.py`(골격):
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/llama_local.py
# 로컬 llama-server 프로바이더 — 기존 llm_handler 동작에 전부 위임한다(동작 불변). llm_handler는
# 메서드 안에서만 import한다(모듈 순환·관리 프로세스의 transformers 유입 방지).
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

from Core.ai.providers.base import Capabilities, LlmProvider

CAPS = Capabilities(grammar=True, id_slot=True, lora_toggle=True, special_stop=True,
                    count_tokens=True, serialize=True, warmup=True, gate_on_health=True,
                    requires_done=True, local_tokenizer=True, http_retry=False)


class LlamaLocalProvider(LlmProvider):
    name = "llama_local"
    capabilities = CAPS

    def chat_url(self) -> str:
        import Core.ai.llm_handler as h
        return h.LLAMA_SERVER_URL.rstrip("/") + "/v1/chat/completions"

    def headers(self) -> dict:
        import Core.ai.llm_handler as h
        return h._llm_auth_headers()

    def model_name(self) -> str:
        import Core.ai.llm_handler as h
        return h.LLAMA_SERVER_MODEL

    def context_tokens(self) -> int:
        import Core.runtime.server_config as server_config
        try:
            return int(server_config.LLM.CONTEXT)
        except (TypeError, ValueError):
            return 4096

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        import Core.ai.llm_handler as h
        if h._grammar_rejected(err, payload):
            return h._payload_without_grammar(payload)
        return None

    def health(self) -> dict:
        import Core.ai.llm_handler as h
        return h._local_health_status()
```

`Core/ai/providers/openai_compat.py`(골격 — Task 6에서 transform·retry·health 본문 추가):
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/openai_compat.py
# OpenAI 호환 API 프로바이더(스펙 §5) — OpenAI·Gemini(OpenAI 호환 엔드포인트)·OpenRouter·Groq·사용자 정의.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Optional

from Core.ai.providers import presets
from Core.ai.providers.base import Capabilities, LlmProvider

CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False,
                    count_tokens=False, serialize=False, warmup=False, gate_on_health=False,
                    requires_done=False, local_tokenizer=False, http_retry=True)


class OpenAICompatProvider(LlmProvider):
    name = "openai_compat"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        self.preset = preset
        self.base_url = presets.base_url_for(preset, base_url)
        self.model = model
        self._context_tokens = int(context_tokens)

    def chat_url(self) -> str:
        return self.base_url + "/chat/completions"

    def models_url(self) -> str:
        return self.base_url + "/models"

    def headers(self) -> dict:
        from Core.runtime import secrets
        key = secrets.get_api_key(self.preset)
        return {"Authorization": f"Bearer {key}"} if key else {}

    def model_name(self) -> str:
        return self.model

    def context_tokens(self) -> int:
        return self._context_tokens

    def health(self) -> dict:      # Task 6에서 구현
        return {"status": "down", "detail": "미구현"}
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/ai/test_providers_base.py -q`
Expected: 5 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/ai/providers tests/ai/test_providers_base.py
git commit -m "feat(providers): LlmProvider 인터페이스·프리셋 표·registry + 로컬/OpenAI 호환 골격"
```

---

### Task 5: llm_handler 시임 — 로컬 동작 불변으로 프로바이더 경유

**Files:**
- Modify: `Core/ai/llm_handler.py` (여러 지점), `Core/ai/context_guard.py:43-50`, `Core/server/handlers/chat.py:192-196`, `Core/server/handlers/notification.py:99`
- Modify test: `tests/ai/test_llm_handler.py:575-598` (fake에 status_code 추가)
- Test: `tests/ai/test_llm_handler_api_mode.py` (신규, 이 태스크는 로컬 골든만)

- [ ] **Step 1: 로컬 골든 테스트 작성**

```python
# tests/ai/test_llm_handler_api_mode.py
"""프로바이더 시임(스펙 §4) — 로컬 모드 페이로드 골든·purpose 전달·락 분기·API 모드 변환은 Task 6+에서."""
import contextlib

import pytest

import Core.ai.llm_handler as llm_handler
import Core.ai.memory as memory
import Core.runtime.server_config as server_config
from Core.ai.providers import base, registry


@pytest.fixture(autouse=True)
def _restore(monkeypatch):
    snap = server_config.snapshot()
    registry.reset()
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    monkeypatch.setattr(llm_handler, "_lora_off_override", [{"id": 0, "scale": 0.0}])
    llm_handler.reset_grammar_support()
    yield
    server_config._apply(snap)
    registry.reset()
    llm_handler.reset_grammar_support()


def _capture(monkeypatch):
    seen = {}

    def fake_call(payload):
        seen["req"] = payload
        return {"choices": [{"message": {"content": "{}"}}]}

    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    return seen


LOCAL_KEYS = {"model", "messages", "stream", "max_tokens", "chat_template_kwargs", "stop", "id_slot"}


def test_local_chat_payload_golden(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    p = seen["req"]
    assert set(p) == LOCAL_KEYS
    assert p["model"] == llm_handler.LLAMA_SERVER_MODEL
    assert p["id_slot"] == llm_handler.SLOT_CHAT and p["stop"] == llm_handler.LLM_STOP_TOKENS
    assert p["chat_template_kwargs"] == {"enable_thinking": False}


def test_local_observe_payload_golden(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립")
    p = seen["req"]
    assert set(p) == LOCAL_KEYS | {"json_schema", "lora", "temperature"}
    assert p["id_slot"] == llm_handler.SLOT_OBSERVE and p["lora"] == [{"id": 0, "scale": 0.0}]


def test_local_memory_payload_golden(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.run_memory_request([{"role": "user", "content": "x"}])
    p = seen["req"]
    assert set(p) == LOCAL_KEYS | {"json_schema", "temperature"}
    assert p["json_schema"] == memory.EXTRACT_JSON_SCHEMA and p["temperature"] == 0.2


def test_local_speak_payload_keeps_grammar(monkeypatch):
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("구간", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "중립")
    assert "grammar" in seen["req"] and seen["req"]["stop"] == llm_handler.JARVIS_STOP_TOKENS


def test_execution_lock_is_model_lock_in_local_mode():
    assert llm_handler._execution_lock() is llm_handler.model_lock


def test_execution_lock_is_null_in_api_mode():
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    assert isinstance(llm_handler._execution_lock(), contextlib.nullcontext)


def test_purpose_reaches_transform(monkeypatch):
    seen = []

    class Spy(base.LlmProvider):
        name = "spy"
        capabilities = registry.active().capabilities
        def chat_url(self): return "http://x"
        def model_name(self): return "m"
        def context_tokens(self): return 4096
        def transform_payload(self, payload, purpose):
            seen.append(purpose)
            return payload
        def health(self): return {"status": "ok"}

    monkeypatch.setattr(registry, "active", lambda: Spy())
    _capture(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    llm_handler.run_memory_request([{"role": "user", "content": "x"}])
    llm_handler.run_jarvis_turn([{"role": "user", "content": "x"}], tools=[])
    assert seen == [base.PURPOSE_CHAT, base.PURPOSE_NOTIFICATION, base.PURPOSE_MEMORY, base.PURPOSE_JARVIS]
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/ai/test_llm_handler_api_mode.py -q`
Expected: FAIL — `AttributeError: module ... has no attribute '_execution_lock'` 등

- [ ] **Step 3: llm_handler 수정 (1) — 헬퍼·URL·헤더·헬스**

`import re` 아래에 `import contextlib` 추가. `_llm_auth_headers` 정의 **아래**에 추가:

```python
def _provider():
    """활성 프로바이더(로컬 llama-server 또는 OpenAI 호환 API). 지연 import — providers는 이 모듈을
    톱레벨에서 import하지 않고, 이 모듈도 providers를 톱레벨에서 부르지 않는다(순환 방지)."""
    from Core.ai.providers import registry
    return registry.active()


def _chat_url() -> str:
    return _provider().chat_url()


def _request_headers() -> dict:
    return _provider().headers()


def _execution_lock():
    """로컬은 단일 GPU라 전 호출을 model_lock으로 직렬화한다. API 모드는 동시 호출이 가능하므로 잠그지 않는다."""
    return model_lock if _provider().capabilities.serialize else contextlib.nullcontext()


def _log_usage(obj: dict) -> None:
    """응답의 usage(있을 때만)를 한 줄 남긴다 — API 모드 토큰 과금 확인용(집계는 3차)."""
    u = obj.get("usage") if isinstance(obj, dict) else None
    if isinstance(u, dict) and (u.get("prompt_tokens") is not None or u.get("completion_tokens") is not None):
        print(f"📈 [usage] prompt={u.get('prompt_tokens')} completion={u.get('completion_tokens')}")
```

`_call_llama_server`를 다음으로 교체:

```python
_RETRY_DELAYS = (1.0, 3.0)       # 429·5xx·연결 오류 재시도 간격(API 모드만)


def _post_checked(payload: dict, stream: bool):
    """POST /chat/completions — 프로바이더가 http_retry면 429/5xx/연결 오류를 최대 2회 재시도하고,
    401/403은 재시도 없이 LLMUnauthorized. 반환값은 raise_for_status를 통과한 Response."""
    from Core.ai.providers.base import LLMUnauthorized
    timeout = getattr(server_config.LLM, "TIMEOUT", 120)
    attempts = len(_RETRY_DELAYS) + 1 if _provider().capabilities.http_retry else 1
    kwargs = {"json": payload, "headers": _request_headers(), "timeout": timeout}
    if stream:
        kwargs["stream"] = True
    for i in range(attempts):
        try:
            resp = requests.post(_chat_url(), **kwargs)
        except (requests.ConnectionError, requests.Timeout):
            if i + 1 < attempts:
                time.sleep(_RETRY_DELAYS[i])
                continue
            raise
        code = getattr(resp, "status_code", 200)
        if code in (401, 403):
            resp.close()
            raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — LLM 탭에서 API 키를 확인하세요")
        if (code == 429 or code >= 500) and i + 1 < attempts:
            resp.close()
            print(f"⚠️ LLM HTTP {code} — {_RETRY_DELAYS[i]}s 뒤 재시도 ({i + 1}/{attempts - 1})")
            time.sleep(_RETRY_DELAYS[i])
            continue
        resp.raise_for_status()
        return resp
    raise RuntimeError("unreachable")


def _call_llama_server(payload: dict) -> dict:
    data = _post_checked(payload, stream=False).json()
    _log_usage(data)
    return data
```

`check_llm_backend_status`를 다음으로 교체(본문은 `_local_health_status`로 이름만 바꾼다):

```python
def _local_health_status() -> dict:
    """llama-server의 /health를 조회한다. 200=ok, 503=loading(모델 로딩 중), 연결 실패=down."""
    url = LLAMA_SERVER_URL.rstrip("/") + "/health"
    start = time.time()
    try:
        resp = requests.get(url, timeout=5)
        latency_ms = int((time.time() - start) * 1000)
        if resp.status_code == 200:
            return {"status": "ok", "latency_ms": latency_ms}
        if resp.status_code == 503:
            return {"status": "loading", "latency_ms": latency_ms}
        return {"status": "error", "detail": f"HTTP {resp.status_code}", "latency_ms": latency_ms}
    except Exception as e:
        return {"status": "down", "detail": str(e)}


def check_llm_backend_status() -> dict:
    """활성 프로바이더의 도달성 — 로컬은 /health, API는 GET /models."""
    return _provider().health()
```

- [ ] **Step 4: llm_handler 수정 (2) — SSE 리더**

`_stream_llm_sse_deltas` 안의 `with requests.post(url, json=payload, headers=_llm_auth_headers(), timeout=timeout, stream=True) as resp: resp.raise_for_status()` 두 줄을 다음으로 바꾸고, 그 위의 `url = ...`·`timeout = ...` 두 줄은 삭제한다:

```python
    saw_finish = False
    with _post_checked(payload, stream=True) as resp:
```

루프 안 `choice = (json.loads(body).get("choices") or [{}])[0]` 블록을 다음으로 교체:

```python
                    try:
                        obj = json.loads(body)
                        choice = (obj.get("choices") or [{}])[0]
                    except (json.JSONDecodeError, AttributeError, IndexError, TypeError):
                        continue     # 잘못된/예상 밖 페이로드(keep-alive 등)는 건너뛴다
                    if isinstance(obj, dict) and obj.get("usage"):
                        _log_usage(obj)
                    if meta is not None and choice.get("finish_reason"):
                        meta["finish_reason"] = choice["finish_reason"]
                    if choice.get("finish_reason"):
                        saw_finish = True
```
(기존 `if meta is not None and choice.get("finish_reason"): meta[...]` 줄은 위 블록에 흡수된다.)

함수 끝의 `raise RuntimeError("LLM SSE 스트림이 [DONE] 없이 끊겼습니다 ...")` 바로 앞에 추가:

```python
    if saw_finish and not _provider().capabilities.requires_done:
        # 일부 OpenAI 호환 서비스는 [DONE] 없이 연결을 닫는다 — finish_reason을 받았으면 정상 종료로 본다
        if meta is not None:
            meta["finished_normally"] = True
        return
```

- [ ] **Step 5: llm_handler 수정 (3) — 페이로드·실행·락·purpose**

`_lora_off_adapters` 위에 가드는 두지 않고, `_prepare_llm_payload` 시그니처 끝에 `purpose: str = "chat"`를 추가한다. 본문 변경:

- `base_context = int(getattr(server_config.LLM, "CONTEXT", 4096))` → `base_context = int(_provider().context_tokens())` (try/except 유지).
- `"model": LLAMA_SERVER_MODEL,` → `"model": _provider().model_name(),`
- `if (jarvis_turn and not use_lora) or lora_off:` → `if ((jarvis_turn and not use_lora) or lora_off) and _provider().capabilities.lora_toggle:`
- 마지막 `return payload` → `return _provider().transform_payload(payload, purpose)`

`_execute_llm_request` 시그니처 끝에 `purpose: str = "chat"` 추가, `_prepare_llm_payload(...)` 호출에 `purpose=purpose` 전달. 본문의 `with model_lock:` → `with _execution_lock():`. grammar 재시도 블록을 다음으로 교체:

```python
            try:
                response = _send(payload)
            except requests.HTTPError as e:
                # 프로바이더별 1회 재시도 — 로컬: grammar 400이면 문법 없이(스펙 2026-09-10 §3-5),
                # API: response_format 400이면 다음 단계(json_object → 프롬프트 지시)로.
                retry = _provider().retry_payload(e, payload)
                if retry is None:
                    raise
                response = _send(retry)
```

`_stream_llm_sse_deltas_grammar_fallback`의 `except requests.HTTPError as e:` 블록을 다음으로 교체(함수명은 테스트 호환을 위해 유지):

```python
        except requests.HTTPError as e:
            retry = _provider().retry_payload(e, payload)
            if retry is None:
                raise
            gen.close()
            gen = _stream_llm_sse_deltas(retry, cancel=cancel)
            yield from gen
            return
```

`generate_llm_response`의 각 분기에 purpose를 넘긴다: OBSERVE → `purpose="observe"`, OBSERVE_SPEAK → `purpose="observe_speak"`, OBSERVE_LOOKUP → `purpose="observe_lookup"`, CHAT → `purpose="chat"`, NOTIFICATION → `purpose="notification"`. `run_memory_request` → `purpose="memory"`. `run_jarvis_turn` → `purpose="jarvis"`.

`generate_chat_response_stream`: `_prepare_llm_payload(..., id_slot=SLOT_CHAT, purpose="chat")`, `with model_lock:` → `with _execution_lock():`.

`stream_plain_response` 시그니처에 `purpose: str = "observe_speak"` 추가, `_prepare_llm_payload(..., grammar=grammar, purpose=purpose)`, `with model_lock:` → `with _execution_lock():`.

`stream_jarvis_turn`: `_prepare_llm_payload(..., purpose="jarvis")`, `with model_lock:` → `with _execution_lock():`.

`warmup_llm` 첫 줄에 추가:
```python
    if not _provider().capabilities.warmup:
        print("🔥 LLM 워밍업 생략 (API 모드)")
        return
```
그리고 `with model_lock:` → `with _execution_lock():`.

`Core/server/handlers/notification.py:99`의 `stream_plain_response(` 호출에 `purpose="notification",` 키워드를 추가한다.

- [ ] **Step 6: context_guard·chat.py**

`context_guard.measure_prompt_tokens` 본문 첫 줄에 추가:
```python
    from Core.ai.providers import registry
    if not registry.active().capabilities.count_tokens:
        return None          # API 모드 — 실측 엔드포인트가 없다. 호출자는 휴리스틱으로 진행(스펙 §5)
```

`chat.py:192-196`의 `_context_tokens`를 다음으로 교체:
```python
def _context_tokens() -> int:
    return server_config.llm_context_tokens()
```

- [ ] **Step 7: 기존 테스트 fake 보강**

`tests/ai/test_llm_handler.py:575-598` `test_call_llama_server_sends_bearer_header_when_api_key_set`의 `_FakeResp`에 `status_code = 200`과 `def close(self): pass`를 추가한다(`_post_checked`가 상태 코드를 본다).

- [ ] **Step 8: 전체 테스트 실행**

Run: `venv\Scripts\python.exe -m pytest -q`
Expected: 기존 2099 + 신규 전부 PASS. 실패가 있으면 로컬 동작이 바뀐 것이다 — 시임을 고친다(테스트를 고치지 않는다). 흔한 원인: `_post_checked`가 `stream` kwarg를 비스트리밍에 넘김(넘기면 안 됨), `saw_finish` 미초기화.

- [ ] **Step 9: 커밋**

```bash
git add Core/ai/llm_handler.py Core/ai/context_guard.py Core/server/handlers/chat.py Core/server/handlers/notification.py tests/ai/test_llm_handler.py tests/ai/test_llm_handler_api_mode.py
git commit -m "refactor(llm): 프로바이더 시임 — URL·헤더·모델명·변환·재시도·헬스를 registry 경유(로컬 동작 불변, purpose 전달)"
```

---

### Task 6: OpenAI 호환 어댑터 — 변환·재시도 사다리·헬스

**Files:**
- Modify: `Core/ai/providers/openai_compat.py`
- Test: `tests/ai/test_providers_openai_compat.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/ai/test_providers_openai_compat.py
"""OpenAI 호환 어댑터(스펙 §5) — 빠지는 필드·response_format 사다리·max_tokens 상한·샘플링·헬스."""
import pytest
import requests

import Core.runtime.server_config as server_config
from Core.ai.providers import base, openai_compat
from Core.ai.providers.openai_compat import OpenAICompatProvider


@pytest.fixture(autouse=True)
def _reset(monkeypatch):
    openai_compat.reset_schema_rung()
    monkeypatch.setattr(server_config.LLM, "TEMPERATURE", "0.7")
    monkeypatch.setattr(server_config.LLM, "TOP_P", "0.9")
    monkeypatch.setattr(server_config.LLM, "PRESENCE_PENALTY", "0.1")
    monkeypatch.setattr(server_config.LLM, "FREQUENCY_PENALTY", "0.2")
    yield
    openai_compat.reset_schema_rung()


def _p():
    return OpenAICompatProvider(preset="openai", base_url="", model="gpt-x", context_tokens=100000)


def _local_payload(**over):
    p = {"model": "gguf", "messages": [{"role": "system", "content": "s"}, {"role": "user", "content": "u"}],
         "stream": False, "max_tokens": 6000,
         "chat_template_kwargs": {"enable_thinking": False},
         "stop": ["<eos>"], "id_slot": 0, "lora": [{"id": 0, "scale": 0.0}], "grammar": "root ::= x"}
    p.update(over)
    return p


def test_drops_local_only_fields_and_sets_model():
    out = _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)
    for k in ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar", "json_schema"):
        assert k not in out
    assert out["model"] == "gpt-x"
    assert out["messages"] == _local_payload()["messages"]


def test_original_payload_untouched():
    src = _local_payload()
    _p().transform_payload(src, base.PURPOSE_CHAT)
    assert "lora" in src and "grammar" in src


def test_max_tokens_clamped_per_purpose():
    p = _p()
    assert p.transform_payload(_local_payload(), base.PURPOSE_CHAT)["max_tokens"] == 1024
    assert p.transform_payload(_local_payload(), base.PURPOSE_OBSERVE)["max_tokens"] == 512
    assert p.transform_payload(_local_payload(), base.PURPOSE_OBSERVE_SPEAK)["max_tokens"] == 256
    assert p.transform_payload(_local_payload(), base.PURPOSE_OBSERVE_LOOKUP)["max_tokens"] == 128
    assert p.transform_payload(_local_payload(max_tokens=100), base.PURPOSE_CHAT)["max_tokens"] == 100


def test_sampling_is_always_explicit():
    out = _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)
    assert out["temperature"] == 0.7 and out["top_p"] == 0.9
    assert out["presence_penalty"] == 0.1 and out["frequency_penalty"] == 0.2
    out2 = _p().transform_payload(_local_payload(temperature=0.3), base.PURPOSE_OBSERVE)
    assert out2["temperature"] == 0.3            # 호출자가 준 값이 우선


def test_json_schema_moves_to_response_format_strict():
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"]}
    out = _p().transform_payload(_local_payload(json_schema=schema), base.PURPOSE_MEMORY)
    assert out["response_format"] == {"type": "json_schema",
                                      "json_schema": {"name": "memory", "schema": schema, "strict": True}}


def _http400(payload_had):
    r = requests.Response()
    r.status_code = 400
    return requests.HTTPError("400", response=r)


def test_retry_ladder_json_schema_to_json_object_to_prompt():
    p = _p()
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"]}
    first = p.transform_payload(_local_payload(json_schema=schema), base.PURPOSE_OBSERVE)
    second = p.retry_payload(_http400(first), first)
    assert second["response_format"] == {"type": "json_object"}
    assert second["messages"][0]["content"].endswith('JSON 객체만 출력한다. 키: a')
    assert openai_compat._schema_rung == 1
    third = p.retry_payload(_http400(second), second)
    assert "response_format" not in third
    assert third["messages"][0]["content"].endswith('JSON 객체만 출력한다. 키: a')
    assert openai_compat._schema_rung == 2
    assert p.retry_payload(_http400(third), third) is None     # 더 내려갈 단계 없음
    # 이후 요청은 처음부터 rung 2로 나간다
    later = p.transform_payload(_local_payload(json_schema=schema), base.PURPOSE_OBSERVE)
    assert "response_format" not in later and "JSON 객체만 출력한다" in later["messages"][0]["content"]


def test_retry_ignores_non_400_and_requests_without_schema():
    p = _p()
    plain = p.transform_payload(_local_payload(), base.PURPOSE_CHAT)
    assert p.retry_payload(_http400(plain), plain) is None
    r = requests.Response(); r.status_code = 500
    withfmt = p.transform_payload(_local_payload(json_schema={"type": "object"}), base.PURPOSE_MEMORY)
    assert p.retry_payload(requests.HTTPError("500", response=r), withfmt) is None


def test_stream_requests_usage():
    out = _p().transform_payload(_local_payload(stream=True), base.PURPOSE_CHAT)
    assert out["stream_options"] == {"include_usage": True}
    assert "stream_options" not in _p().transform_payload(_local_payload(), base.PURPOSE_CHAT)


class _Resp:
    def __init__(self, code, payload=None):
        self.status_code = code
        self._payload = payload or {}
    def json(self): return self._payload


def test_health_ok_unauthorized_down(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    monkeypatch.setattr(openai_compat.requests, "get", lambda url, headers, timeout: _Resp(200, {"data": [{"id": "a"}]}))
    assert _p().health()["status"] == "ok"
    monkeypatch.setattr(openai_compat.requests, "get", lambda url, headers, timeout: _Resp(401))
    assert _p().health()["status"] == "unauthorized"
    def boom(url, headers, timeout): raise requests.ConnectionError("x")
    monkeypatch.setattr(openai_compat.requests, "get", boom)
    assert _p().health()["status"] == "down"


def test_health_without_key_does_not_hit_network(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: None)
    def boom(*a, **k): raise AssertionError("HTTP 호출 금지")
    monkeypatch.setattr(openai_compat.requests, "get", boom)
    st = _p().health()
    assert st["status"] == "unauthorized" and "미설정" in st["detail"]


def test_list_models(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    monkeypatch.setattr(openai_compat.requests, "get",
                        lambda url, headers, timeout: _Resp(200, {"data": [{"id": "b"}, {"id": "a"}]}))
    assert _p().list_models() == ["a", "b"]
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/ai/test_providers_openai_compat.py -q`
Expected: FAIL — `AttributeError: module ... has no attribute 'reset_schema_rung'`

- [ ] **Step 3: 구현** — `openai_compat.py`를 다음 전체로 교체

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/openai_compat.py
# OpenAI 호환 API 프로바이더(스펙 2026-09-10 llm-api-mode §5) — OpenAI·Gemini(OpenAI 호환 엔드포인트)·
# OpenRouter·Groq·사용자 정의(Ollama·LM Studio 등).
#   · 로컬 전용 필드(id_slot·lora·grammar·chat_template_kwargs·stop)를 걷어낸다.
#   · json_schema(최상위) → response_format 사다리: json_schema(strict) → json_object+지시 → 지시만.
#     400을 받으면 한 단계 내리고 프로세스 수명 플래그(_schema_rung)를 세운다 — 스키마는 변환된
#     페이로드(response_format)에서 되찾으므로 재시도는 무상태다.
#   · max_tokens는 용도별 상한(API_MAX_TOKENS)으로 자른다 — 로컬의 동적 산정값(수천)은 과금 사고.
#   · 샘플링은 항상 명시(temperature·top_p·presence·frequency). top_k·min_p·repeat_penalty는 안 보낸다.
#   · 스트리밍이면 stream_options.include_usage로 usage를 받는다(llm_handler가 로그).
# ──────────────────────────────────────────────────────────────────────────────
import time
from typing import List, Optional

import requests

from Core.ai.providers import presets
from Core.ai.providers.base import (Capabilities, LlmProvider, PURPOSE_CHAT, PURPOSE_JARVIS,
                                    PURPOSE_MEMORY, PURPOSE_NOTIFICATION, PURPOSE_OBSERVE,
                                    PURPOSE_OBSERVE_LOOKUP, PURPOSE_OBSERVE_SPEAK)

CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False,
                    count_tokens=False, serialize=False, warmup=False, gate_on_health=False,
                    requires_done=False, local_tokenizer=False, http_retry=True)

API_MAX_TOKENS = {PURPOSE_CHAT: 1024, PURPOSE_JARVIS: 1024, PURPOSE_OBSERVE: 512,
                  PURPOSE_OBSERVE_SPEAK: 256, PURPOSE_OBSERVE_LOOKUP: 128,
                  PURPOSE_NOTIFICATION: 512, PURPOSE_MEMORY: 1024}
_LOCAL_ONLY_KEYS = ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar", "json_schema")
_SCHEMA_NAMES = {PURPOSE_OBSERVE: "observe", PURPOSE_OBSERVE_LOOKUP: "lookup", PURPOSE_MEMORY: "memory"}
HEALTH_TIMEOUT = 5.0

# 구조화 출력 사다리 단계(프로세스 수명): 0=json_schema strict, 1=json_object+지시, 2=지시만
_schema_rung = 0


def reset_schema_rung() -> None:
    global _schema_rung
    _schema_rung = 0


def _schema_instruction(schema: dict) -> str:
    keys = ", ".join((schema or {}).get("properties", {}).keys()) or "(스키마 참조)"
    return f"응답은 다른 말 없이 JSON 객체만 출력한다. 키: {keys}"


def _append_system_instruction(messages: list, text: str) -> list:
    """system 메시지 끝에 지시를 붙인 새 리스트(없으면 맨 앞에 system 추가). 이미 붙어 있으면 그대로."""
    msgs = [dict(m) for m in messages]
    for m in msgs:
        if m.get("role") == "system" and isinstance(m.get("content"), str):
            if text in m["content"]:
                return msgs
            m["content"] = m["content"].rstrip() + "\n\n" + text
            return msgs
    return [{"role": "system", "content": text}] + msgs


def _float_setting(value, default: float) -> float:
    try:
        return float(value)
    except (TypeError, ValueError):
        return default


class OpenAICompatProvider(LlmProvider):
    name = "openai_compat"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        self.preset = preset
        self.base_url = presets.base_url_for(preset, base_url)
        self.model = model
        self._context_tokens = int(context_tokens)

    # ── 주소·인증 ────────────────────────────────────────────────────────────
    def chat_url(self) -> str:
        return self.base_url + "/chat/completions"

    def models_url(self) -> str:
        return self.base_url + "/models"

    def _key(self) -> Optional[str]:
        from Core.runtime import secrets
        return secrets.get_api_key(self.preset)

    def headers(self) -> dict:
        key = self._key()
        return {"Authorization": f"Bearer {key}"} if key else {}

    def model_name(self) -> str:
        return self.model

    def context_tokens(self) -> int:
        return self._context_tokens

    # ── 페이로드 ─────────────────────────────────────────────────────────────
    def transform_payload(self, payload: dict, purpose: str) -> dict:
        import Core.runtime.server_config as server_config
        out = {k: v for k, v in payload.items() if k not in _LOCAL_ONLY_KEYS}
        out["model"] = self.model
        cap = API_MAX_TOKENS.get(purpose, API_MAX_TOKENS[PURPOSE_CHAT])
        out["max_tokens"] = min(int(payload.get("max_tokens") or cap), cap)
        out.setdefault("temperature", _float_setting(server_config.LLM.TEMPERATURE, 0.8))
        out.setdefault("top_p", _float_setting(server_config.LLM.TOP_P, 0.9))
        out.setdefault("presence_penalty", _float_setting(server_config.LLM.PRESENCE_PENALTY, 0.0))
        out.setdefault("frequency_penalty", _float_setting(server_config.LLM.FREQUENCY_PENALTY, 0.0))
        if out.get("stream"):
            out["stream_options"] = {"include_usage": True}
        schema = payload.get("json_schema")
        if schema:
            name = _SCHEMA_NAMES.get(purpose, "output")
            if _schema_rung == 0:
                out["response_format"] = {"type": "json_schema",
                                          "json_schema": {"name": name, "schema": schema, "strict": True}}
            else:
                out["messages"] = _append_system_instruction(out["messages"], _schema_instruction(schema))
                if _schema_rung == 1:
                    out["response_format"] = {"type": "json_object"}
        return out

    def retry_payload(self, err: Exception, payload: dict) -> Optional[dict]:
        """response_format을 실은 요청이 400이면 한 단계 내려 재시도(사다리, 프로세스 수명 플래그)."""
        global _schema_rung
        if not isinstance(err, requests.HTTPError):
            return None
        if getattr(getattr(err, "response", None), "status_code", None) != 400:
            return None
        fmt = payload.get("response_format")
        if not isinstance(fmt, dict):
            return None
        retry = dict(payload)
        if fmt.get("type") == "json_schema":
            schema = (fmt.get("json_schema") or {}).get("schema") or {}
            retry["messages"] = _append_system_instruction(retry["messages"], _schema_instruction(schema))
            retry["response_format"] = {"type": "json_object"}
            _schema_rung = max(_schema_rung, 1)
            print("⚠️ API가 json_schema를 거부 — json_object + 프롬프트 지시로 재시도(이후 요청도 같은 단계)")
            return retry
        if fmt.get("type") == "json_object":
            retry.pop("response_format", None)
            _schema_rung = max(_schema_rung, 2)
            print("⚠️ API가 json_object도 거부 — 프롬프트 지시만으로 재시도(이후 요청도 같은 단계)")
            return retry
        return None

    # ── 도달성·모델 목록 ─────────────────────────────────────────────────────
    def health(self) -> dict:
        if not self._key():
            return {"status": "unauthorized", "detail": "API 키 미설정 — LLM 탭에서 입력하세요"}
        start = time.time()
        try:
            r = requests.get(self.models_url(), headers=self.headers(), timeout=HEALTH_TIMEOUT)
        except Exception as e:
            return {"status": "down", "detail": f"{type(e).__name__}: {e}"[:200]}
        latency = int((time.time() - start) * 1000)
        if r.status_code in (401, 403):
            return {"status": "unauthorized", "detail": f"API 키 거부(HTTP {r.status_code})", "latency_ms": latency}
        if r.status_code != 200:
            return {"status": "error", "detail": f"HTTP {r.status_code}", "latency_ms": latency}
        return {"status": "ok", "latency_ms": latency}

    def list_models(self) -> List[str]:
        """GET /models → 모델 ID 정렬 목록. 실패는 예외 전파(연결 테스트 라우트가 사유를 보여준다)."""
        r = requests.get(self.models_url(), headers=self.headers(), timeout=HEALTH_TIMEOUT)
        if r.status_code in (401, 403):
            raise PermissionError(f"API 키 거부(HTTP {r.status_code})")
        if r.status_code != 200:
            raise RuntimeError(f"HTTP {r.status_code}")
        data = r.json().get("data") or []
        return sorted(str(m.get("id")) for m in data if isinstance(m, dict) and m.get("id"))
```

- [ ] **Step 4: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/ai/test_providers_openai_compat.py tests/ai/test_providers_base.py -q`
Expected: 전부 PASS

- [ ] **Step 5: API 모드 통합 테스트 추가** — `tests/ai/test_llm_handler_api_mode.py` 끝에 추가

```python
def _api_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x",
                          "API_CONTEXT_TOKENS": 100000})
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    registry.reset()


def test_api_mode_chat_payload_has_no_local_fields(monkeypatch):
    _api_mode(monkeypatch)
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    p = seen["req"]
    for k in ("id_slot", "lora", "grammar", "stop", "chat_template_kwargs", "json_schema"):
        assert k not in p
    assert p["model"] == "gpt-x" and p["max_tokens"] <= 1024 and "temperature" in p


def test_api_mode_observe_uses_response_format_and_no_lora_http(monkeypatch):
    _api_mode(monkeypatch)
    monkeypatch.setattr(llm_handler, "_lora_off_override", None)
    def no_http(*a, **k): raise AssertionError("/lora-adapters 호출 금지")
    monkeypatch.setattr(llm_handler.requests, "get", no_http)
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립")
    assert seen["req"]["response_format"]["type"] == "json_schema"
    assert seen["req"]["max_tokens"] <= 512


def test_api_mode_speak_has_no_grammar_but_pass_rule_stays(monkeypatch):
    _api_mode(monkeypatch)
    seen = _capture(monkeypatch)
    llm_handler.generate_llm_response("구간", [], llm_handler.InputTypeValue.OBSERVE_SPEAK, "중립")
    assert "grammar" not in seen["req"]
    assert any("<pass>" in (m.get("content") or "") for m in seen["req"]["messages"])


def test_api_mode_unauthorized_raises_without_retry(monkeypatch):
    _api_mode(monkeypatch)
    calls = []

    class R:
        status_code = 401
        def close(self): calls.append("closed")

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R())
    monkeypatch.setattr(llm_handler.time, "sleep", lambda s: None)
    with pytest.raises(base.LLMUnauthorized):
        llm_handler._call_llama_server({"messages": []})
    assert calls == ["closed"]


def test_api_mode_429_then_ok(monkeypatch):
    _api_mode(monkeypatch)
    seq = [429, 200]

    class R:
        def __init__(self, code): self.status_code = code
        def close(self): pass
        def raise_for_status(self): pass
        def json(self): return {"choices": [{"message": {"content": "ok"}}], "usage": {"prompt_tokens": 1, "completion_tokens": 1}}

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R(seq.pop(0)))
    slept = []
    monkeypatch.setattr(llm_handler.time, "sleep", lambda s: slept.append(s))
    assert llm_handler._call_llama_server({"messages": []})["choices"][0]["message"]["content"] == "ok"
    assert slept == [1.0]


def test_local_mode_never_retries_http(monkeypatch):
    seq = [500]

    class R:
        def __init__(self, code): self.status_code = code
        def close(self): pass
        def raise_for_status(self): raise llm_handler.requests.HTTPError("500")

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R(seq.pop(0)))
    with pytest.raises(llm_handler.requests.HTTPError):
        llm_handler._call_llama_server({"messages": []})


def test_measure_prompt_tokens_is_none_in_api_mode(monkeypatch):
    _api_mode(monkeypatch)
    import Core.ai.context_guard as guard
    def no_http(*a, **k): raise AssertionError("HTTP 금지")
    monkeypatch.setattr(guard.requests, "post", no_http)
    assert guard.measure_prompt_tokens([{"role": "user", "content": "x"}], None, False) is None


def test_sse_without_done_is_ok_in_api_mode_if_finish_seen(monkeypatch):
    _api_mode(monkeypatch)

    class R:
        status_code = 200
        def __enter__(self): return self
        def __exit__(self, *a): return False
        def raise_for_status(self): pass
        def close(self): pass
        def iter_content(self, chunk_size=None):
            yield b'data: {"choices":[{"delta":{"content":"hi"},"finish_reason":null}]}\n'
            yield b'data: {"choices":[{"delta":{},"finish_reason":"stop"}]}\n'

    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R())
    meta = {}
    assert [d.get("content") for d in llm_handler._stream_llm_sse_deltas({"stream": True}, meta=meta)] == ["hi"]
    assert meta["finished_normally"] is True and meta["finish_reason"] == "stop"
```

- [ ] **Step 6: 실행**

Run: `venv\Scripts\python.exe -m pytest tests/ai -q`
Expected: 전부 PASS. `test_sse_without_done...`이 실패하면 `_stream_llm_sse_deltas`가 `[DONE]` 없이 return 하는 경로에서 `saw_finish`를 못 봤다는 뜻 — Task 5 Step 4를 다시 확인.

- [ ] **Step 7: 전체 테스트 + 커밋**

Run: `venv\Scripts\python.exe -m pytest -q` → 전부 PASS

```bash
git add Core/ai/providers/openai_compat.py tests/ai/test_providers_openai_compat.py tests/ai/test_llm_handler_api_mode.py
git commit -m "feat(providers): OpenAI 호환 어댑터 — 로컬 필드 제거·response_format 사다리·max_tokens 상한·샘플링 명시·GET /models 헬스"
```

---

### Task 7: 메인 서버 기동 — API 모드 게이트·워밍업·토크나이저 생략

**Files:**
- Modify: `Core/server/app.py:81-85` (check_llm_ready), `:120-133` (_warmup_core)
- Test: `tests/server/test_startup_api_mode.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/server/test_startup_api_mode.py
"""API 모드 기동(스펙 §6) — WS 게이트는 health를 기다리지 않고, 워밍업·토크나이저 로드를 생략한다."""
import asyncio

import pytest

import Core.runtime.server_config as server_config
import Core.server.app as app_mod
from Core.ai.providers import registry


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    registry.reset()
    yield
    server_config._apply(snap)
    registry.reset()


def test_check_llm_ready_true_in_api_mode_even_when_unauthorized(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    registry.reset()
    monkeypatch.setattr(app_mod, "check_llm_backend_status", lambda: {"status": "unauthorized"})
    assert asyncio.run(app_mod.check_llm_ready()) is True


def test_check_llm_ready_still_gates_local_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "local"})
    registry.reset()
    monkeypatch.setattr(app_mod, "check_llm_backend_status", lambda: {"status": "loading"})
    assert asyncio.run(app_mod.check_llm_ready()) is False


def test_warmup_core_skips_tokenizer_and_llm_in_api_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: calls.append("tok"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: calls.append("emo"))
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: calls.append("llm"))
    app_mod._warmup_core()
    assert calls == ["emo"]


def test_warmup_core_full_in_local_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "local"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: calls.append("tok"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: calls.append("emo"))
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: calls.append("llm"))
    app_mod._warmup_core()
    assert calls == ["tok", "emo", "llm"]
```

- [ ] **Step 2: 실패 확인**

Run: `venv\Scripts\python.exe -m pytest tests/server/test_startup_api_mode.py -q`
Expected: 첫·셋째 테스트 FAIL

- [ ] **Step 3: 구현**

`check_llm_ready` 교체:
```python
async def check_llm_ready() -> bool:
    """로컬: llama-server는 모델 로딩 전에 포트부터 열므로 /health 200일 때만 준비. API 모드: 게이트 없음 —
    키가 틀려도 WS는 받고 채팅에서 "API 키를 확인하세요"로 알린다(스펙 2026-09-10 §6)."""
    from Core.ai.providers import registry
    if not registry.active().capabilities.gate_on_health:
        return True
    status = await asyncio.to_thread(check_llm_backend_status)
    return status.get("status") == "ok"
```

`_warmup_core` 교체:
```python
def _warmup_core() -> None:
    """준비 판정 전에 끝내야 하는 워밍업 — 토크나이저·감정분석기·LLM. API 모드는 감정분석기만."""
    from Core.ai.providers import registry
    caps = registry.active().capabilities
    # 1. 토크나이저 초기화 (llm_handler.py 쪽에 fix_mistral_regex=True 필요) — 로컬 GGUF 전용
    if caps.local_tokenizer:
        init_tokenizer()

    # 2. 감정 분석기 워밍업
    try:
        analyze_emotion("테스트")
    except Exception:
        pass

    # 3. LLM 워밍업 — 텍스트(채팅 슬롯 0) + 이미지(관찰 슬롯 1). 이미지 첫 요청의
    #    비전 경로 초기화(셰이더 캐시 없을 때 실측 최대 19s)를 여기서 흡수한다. API 모드엔 없다.
    if caps.warmup:
        warmup_llm()
```

- [ ] **Step 4: 통과 확인 + 커밋**

Run: `venv\Scripts\python.exe -m pytest tests/server/test_startup_api_mode.py tests/server/test_startup_warmup.py -q` → PASS

```bash
git add Core/server/app.py tests/server/test_startup_api_mode.py
git commit -m "feat(server): API 모드에서 WS 게이트·워밍업·토크나이저 로드 생략"
```

---

### Task 8: gpu_roles — API 모드에서 LLM 태그 제외

**Files:**
- Modify: `Core/hardware/gpu_roles.py:44-66`
- Test: `tests/hardware/test_gpu_roles.py` (추가)

- [ ] **Step 1: 실패하는 테스트 작성** — 파일 끝에 추가

```python
def test_role_requests_api_mode_drops_llm():
    reqs = gr.role_requests(**_cfg(), provider_mode="api")
    assert reqs == [(gr.ROLE_TTS, None), (gr.ROLE_EMOTION, None), (gr.ROLE_ASR, None)]


def test_requests_from_config_reads_provider_mode():
    cfg = SimpleNamespace(
        LLM=SimpleNamespace(GPU_INDEX="0", PROVIDER_MODE="api"),
        TTS=SimpleNamespace(TTS_MODE=1, TTS_GPU_INDEX=-1),
        FILTER=SimpleNamespace(FILTER_USE_GPU=False, FILTER_GPU_INDEX=-1),
        ASR=SimpleNamespace(ASR_ENABLED=False, ASR_GPU_INDEX=-1))
    assert gr.requests_from_config(cfg) == [(gr.ROLE_TTS, None)]
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/hardware/test_gpu_roles.py -q` → TypeError(unexpected kwarg)

- [ ] **Step 3: 구현**

`role_requests` 시그니처 끝에 `provider_mode: Any = "local"` 추가하고 첫 줄을:
```python
    out: List[Request] = [] if str(provider_mode) == "api" else [(ROLE_LLM, i) for i in _parse_csv(llm_csv)]
```
독스트링에 "API 모드(provider_mode='api')는 LLM이 GPU를 안 쓰므로 LLM 태그가 빠진다" 한 줄 추가.

`requests_from_config`의 `role_requests(` 호출에 `provider_mode=getattr(cfg.LLM, "PROVIDER_MODE", "local")` 추가.

- [ ] **Step 4: 통과 + 커밋**

Run: `venv\Scripts\python.exe -m pytest tests/hardware tests/server/test_gpu_report.py -q` → PASS

```bash
git add Core/hardware/gpu_roles.py tests/hardware/test_gpu_roles.py
git commit -m "feat(gpu): API 모드에서는 그래픽카드 카드에 LLM 용도 태그를 내지 않는다"
```

---

### Task 9: Supervisor — API 모드 기동·포트/env·ASR 독자 결정·스냅샷

**Files:**
- Modify: `Core/manager/supervisor.py:65-89` (필드·snapshot·_llm_backend_payload), `:177-179` (_start_locked 분기)
- Modify: `Core/manager/supervisor_launch.py:354-377` (_start_asr), `:449-469` (_prepare_environment), `:471-493` (포트)
- Test: `tests/manager/test_supervisor_api_mode.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_supervisor_api_mode.py
"""Supervisor API 모드(스펙 §6) — llm 프로세스 미생성, 포트·env 생략, 램프/라벨, ASR 독자 백엔드 결정."""
import asyncio
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
from Core.manager import supervisor_launch
from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def _api(monkeypatch, key="k"):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-x"})
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: key)


async def _sup():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return Supervisor(bus, workdir=".")


def test_snapshot_carries_provider_mode_and_api_label(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        snap = sup.snapshot()
        assert snap["provider_mode"] == "api"
        assert snap["llm_backend"] == {"active": "api", "label": "API · openai · gpt-x", "reason": ""}
    asyncio.run(go())


def test_snapshot_local_mode_unchanged(monkeypatch):
    async def go():
        server_config._apply({"LLM_PROVIDER_MODE": "local"})
        sup = await _sup()
        snap = sup.snapshot()
        assert snap["provider_mode"] == "local"
        assert snap["llm_backend"] == {"active": None, "label": "", "reason": ""}
    asyncio.run(go())


def test_start_llm_api_without_key_marks_error_but_continues(monkeypatch):
    async def go():
        _api(monkeypatch, key=None)
        sup = await _sup()
        env = {"LLAMA_API_KEY": "stale"}
        assert await sup._start_llm_api(env) is True
        assert "LLAMA_API_KEY" not in env
        assert sup.snapshot()["llm"] == "error"
        assert "미설정" in sup.snapshot()["llm_backend"]["reason"]
        assert sup.llm_backend_decision is None
    asyncio.run(go())


def test_start_llm_api_with_key_is_booting(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        assert await sup._start_llm_api({}) is True
        assert sup.snapshot()["llm"] == "booting"
    asyncio.run(go())


def test_start_locked_skips_llm_process_in_api_mode(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        called = []
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_pick_python_exe", lambda: "python")

        async def fake_llm(env, env_llm): called.append("llm"); return True
        async def fake_api(env): called.append("api"); return True
        async def fake_tts(env, py): called.append("tts"); return True
        async def fake_asr(env): called.append("asr"); return True
        async def fake_main(env, py): called.append("main"); return False   # 폴링 시작 전에 멈춘다
        monkeypatch.setattr(sup, "_start_llm", fake_llm)
        monkeypatch.setattr(sup, "_start_llm_api", fake_api)
        monkeypatch.setattr(sup, "_start_tts", fake_tts)
        monkeypatch.setattr(sup, "_start_asr", fake_asr)
        monkeypatch.setattr(sup, "_start_main", fake_main)
        await sup._start_locked()
        assert called == ["api", "tts", "asr", "main"]
    asyncio.run(go())


def test_startup_ports_skip_llama_port_in_api_mode(monkeypatch):
    async def go():
        _api(monkeypatch)
        server_config._apply({**server_config.snapshot(), "TTS_MODE": 0, "ASR_ENABLED": False})
        sup = await _sup()
        checked = []
        monkeypatch.setattr(supervisor_launch, "is_port_free", lambda h, p: checked.append(p) or True)
        assert sup._check_and_free_startup_ports() is True
        assert server_config.PORTS.LLAMA_PORT not in checked
        assert sup.port in checked
    asyncio.run(go())


def test_environment_has_no_llama_url_in_api_mode(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        env = sup._prepare_environment()
        assert "LLAMA_SERVER_URL" not in env and "LLAMA_SERVER_MODEL" not in env
        assert "TTS_SERVER_URL" in env
    asyncio.run(go())


def test_asr_decides_own_backend_when_llm_decision_missing(monkeypatch, tmp_path):
    async def go():
        _api(monkeypatch)
        server_config._apply({**server_config.snapshot(), "ASR_ENABLED": True, "ASR_GPU_INDEX": -1, "GPU_INDEX": "0"})
        sup = await _sup()
        sup.llm_backend_decision = None
        binary = SimpleNamespace(exe_path="llama-server.exe", bin_dir=".")
        decision = SimpleNamespace(binary=binary, backend=SimpleNamespace(name="vulkan", label="Vulkan"),
                                   reason="자동", error="", gpus=())
        seen = {}

        def fake_decide(base_dir, system, setting, gpu_csv, all_gpus, resolve):
            seen["csv"] = gpu_csv
            return decision
        monkeypatch.setattr(supervisor_launch.backend_select, "decide", fake_decide)
        monkeypatch.setattr(supervisor_launch.gpu_info, "get_all_vram_info", lambda: [])
        # 모델 파일 존재 검사는 실제 임시 파일로 통과시킨다(os.path.exists를 전역 패치하지 않는다)
        m = tmp_path / "m.gguf"; m.write_bytes(b"x")
        mm = tmp_path / "mm.gguf"; mm.write_bytes(b"x")
        monkeypatch.setattr("Core.ai.asr.model_paths", lambda model: (str(m), str(mm)))
        monkeypatch.setattr(supervisor_launch.backend_select, "apply_backend_env",
                            lambda env, d, csv, gpus, b: dict(env))
        spawned = {}

        async def fake_spawn(name, program, args, cwd, env):
            spawned["name"] = name; spawned["program"] = program; return True
        monkeypatch.setattr(sup, "_spawn", fake_spawn)
        assert await sup._start_asr({}) is True
        assert spawned["name"] == "asr" and spawned["program"] == "llama-server.exe"
        assert seen["csv"] == "0"          # ASR_GPU_INDEX=-1이면 LLM.GPU_INDEX를 선호 GPU로 쓴다
    asyncio.run(go())
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/manager/test_supervisor_api_mode.py -q` → FAIL(KeyError 'provider_mode' 등)

- [ ] **Step 3: supervisor.py 수정**

`__init__`의 `self._llm_attempt = 0` 다음에:
```python
        # API 모드(스펙 2026-09-10) — llama-server 없이 외부 API 도달성으로 llm 램프를 정한다.
        self._llm_api_hint = ""          # 램프가 error일 때의 사유(키 미설정·거부·연결 실패)
        self._api_probe_tick = 0         # 60틱마다 1회 GET /models
```

`snapshot`·`_llm_backend_payload` 교체:
```python
    def snapshot(self) -> dict:
        return {"overall": self._overall, **self._service,
                "error_hint": self._error_hint, "running": self.procs["main"].alive,
                "provider_mode": server_config.LLM.PROVIDER_MODE,
                "llm_backend": self._llm_backend_payload()}

    def _llm_backend_payload(self) -> dict:
        """상태 스냅샷의 llm_backend — 로컬은 백엔드 결정(전이면 active None), API 모드는 프리셋·모델."""
        if server_config.is_api_mode():
            model = server_config.API.MODEL or "(모델 미지정)"
            return {"active": "api", "label": f"API · {server_config.API.PRESET} · {model}",
                    "reason": self._llm_api_hint}
        d = self.llm_backend_decision
        if d is None:
            return {"active": None, "label": "", "reason": ""}
        return {"active": d.backend.name, "label": d.backend.label, "reason": d.reason}
```

`_start_locked`의 `if not await self._start_llm(env, env_llm): return` 을:
```python
        if server_config.is_api_mode():
            if not await self._start_llm_api(env):
                return
        elif not await self._start_llm(env, env_llm):
            return
```

- [ ] **Step 4: supervisor_launch.py 수정**

`_start_llm` 정의 **앞**에 추가:
```python
    async def _start_llm_api(self, env: dict) -> bool:
        """API 모드: llama-server를 띄우지 않는다(스펙 2026-09-10 §6). 키 유무로 램프를 정하고 도달성은
        폴러가 60초마다 GET /models로 갱신한다. 키가 없어도 기동은 계속된다 — 램프·힌트가 LLM 탭을 가리킨다."""
        from Core.runtime import secrets as api_secrets   # 이 모듈은 stdlib secrets(token_hex)도 쓴다 — 별칭으로 구분
        self.llm_backend_decision = None
        self._llm_api_hint = ""
        self._api_probe_tick = 0
        env.pop("LLAMA_API_KEY", None)
        if not api_secrets.get_api_key(server_config.API.PRESET):
            self._llm_api_hint = "API 키 미설정 — LLM 탭에서 입력하세요"
            logger.warning(f"[LLM] API 모드 — {self._llm_api_hint}")
            self._set_service("llm", "error")
        else:
            self._set_service("llm", "booting")
        logger.info(f"[LLM] API 모드 — {server_config.API.PRESET} · {server_config.API.MODEL or '(모델 미지정)'} "
                    "(llama-server 미기동)")
        return True

    async def _decide_asr_backend(self) -> BackendDecision | None:
        """ASR 단독 백엔드 결정 — LLM이 API 모드라 결정을 물려받을 수 없을 때. 선호 GPU는 ASR_GPU_INDEX(지정)
        아니면 LLM.GPU_INDEX. 실패는 [진단] 로그 후 None(호출자가 teardown)."""
        base_dir = os.path.join(self.workdir, "Lib", "LlamaCpp")
        idx = int(getattr(server_config.ASR, "ASR_GPU_INDEX", -1))
        gpu_csv = str(idx) if idx >= 0 else str(server_config.LLM.GPU_INDEX)
        try:
            self._llm_gpus = await asyncio.to_thread(gpu_info.get_all_vram_info)
            decision = await asyncio.to_thread(
                backend_select.decide, base_dir, platform.system(),
                str(getattr(server_config.LLM, "BACKEND", "auto")), gpu_csv, self._llm_gpus,
                resolve_server_binary)
        except Exception as e:
            logger.error(f"[진단] 원인: 음성인식용 llama-server 준비 실패 — {type(e).__name__}: {e}")
            return None
        if decision.error or decision.binary is None:
            logger.error(f"[진단] 원인: {decision.error or 'llama-server 바이너리 없음'}")
            logger.error("[진단] 해결: 라이브러리 탭 → 필수 파일에서 llama.cpp를 받으세요")
            return None
        return decision
```

`_start_asr`의 `decision = self.llm_backend_decision` ~ `return False`(367~376행) 블록을 다음으로 교체:
```python
        decision = self.llm_backend_decision
        if decision is None or decision.binary is None:
            # LLM이 API 모드면 결정이 없다 — ASR이 자기 백엔드를 고른다(스펙 2026-09-10 §6 ASR 의존 절단).
            decision = await self._decide_asr_backend()
        if decision is None:
            logger.error("❌ ASR 서버 시작 실패")
            self._mark_error_hint()
            self._set_overall("오류 발생")
            await self._error_teardown_locked()
            return False
```

`_prepare_environment`의 `env["LLAMA_SERVER_URL"] = ...`·`env["LLAMA_SERVER_MODEL"] = ...` 두 줄을:
```python
        # 내부 서버 URL 환경변수 — API 모드는 llama-server가 없으니 넣지 않는다(있어도 무해하지만 오해를 부른다)
        if not server_config.is_api_mode():
            env["LLAMA_SERVER_URL"] = f"http://{server_config.PORTS.LLAMA_HOST}:{server_config.PORTS.LLAMA_PORT}"
            env["LLAMA_SERVER_MODEL"] = server_config.LLM.LOCATION_MODEL
```

`_check_and_free_startup_ports`의 `ports_to_check` 초기 리스트에서 LLAMA 항목을 빼고, 그 아래에:
```python
        # LLM 포트는 로컬 모드에서만 — API 모드는 llama-server를 띄우지 않는다
        if not server_config.is_api_mode():
            ports_to_check.append((server_config.PORTS.LLAMA_HOST, server_config.PORTS.LLAMA_PORT))
```

`_mark_error_hint`(supervisor.py)는 그대로 둔다 — API 모드에서도 다른 서비스 실패 시 llm을 error로 칠하는 건 전체 오류 표시라 무방하다.

- [ ] **Step 5: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/manager -q`
Expected: 전부 PASS(기존 supervisor 테스트 포함)

- [ ] **Step 6: 커밋**

```bash
git add Core/manager/supervisor.py Core/manager/supervisor_launch.py tests/manager/test_supervisor_api_mode.py
git commit -m "feat(supervisor): API 모드 기동(llama-server 미기동·포트/env 생략·키 유무 램프) + ASR 독자 백엔드 결정"
```

---

### Task 10: Supervisor 헬스 — API 도달성 프로브(60틱)

**Files:**
- Modify: `Core/manager/supervisor_health.py:64-72` (gather), `:150-151` (_probe_llm)
- Test: `tests/manager/test_supervisor_api_mode.py` (추가)

- [ ] **Step 1: 실패하는 테스트 작성** — 파일 끝에 추가

```python
def test_api_probe_runs_on_first_tick_then_every_60(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        calls = []
        monkeypatch.setattr("Core.ai.providers.registry.active",
                            lambda: SimpleNamespace(health=lambda: (calls.append(1) or {"status": "ok"})))
        gen = sup._generation
        for _ in range(61):
            await sup._probe_llm_any(None, "http://unused", gen)
        assert len(calls) == 2
        assert sup.snapshot()["llm"] == "running" and sup.snapshot()["llm_backend"]["reason"] == ""
    asyncio.run(go())


def test_api_probe_unauthorized_sets_error_with_hint(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        monkeypatch.setattr("Core.ai.providers.registry.active",
                            lambda: SimpleNamespace(health=lambda: {"status": "unauthorized", "detail": "API 키 거부(HTTP 401)"}))
        await sup._probe_llm_any(None, "http://unused", sup._generation)
        assert sup.snapshot()["llm"] == "error"
        assert sup.snapshot()["llm_backend"]["reason"] == "API 키 거부(HTTP 401)"
    asyncio.run(go())


def test_api_probe_ignores_stale_generation(monkeypatch):
    async def go():
        _api(monkeypatch)
        sup = await _sup()
        monkeypatch.setattr("Core.ai.providers.registry.active",
                            lambda: SimpleNamespace(health=lambda: {"status": "ok"}))
        await sup._probe_llm_any(None, "http://unused", sup._generation - 1)
        assert sup.snapshot()["llm"] == "stopped"
    asyncio.run(go())


def test_local_probe_path_unchanged(monkeypatch):
    async def go():
        server_config._apply({"LLM_PROVIDER_MODE": "local"})
        sup = await _sup()
        hit = []
        async def fake(client, url, generation): hit.append(url)
        monkeypatch.setattr(sup, "_probe_llm", fake)
        await sup._probe_llm_any(None, "http://llm/health", sup._generation)
        assert hit == ["http://llm/health"]
    asyncio.run(go())
```

- [ ] **Step 2: 실패 확인** — `... -k "api_probe or local_probe" -q` → AttributeError `_probe_llm_any`

- [ ] **Step 3: 구현**

`supervisor_health.py` 상단 `logger = ...` 아래에:
```python
API_PROBE_EVERY_TICKS = 60      # API 모드 도달성 확인 주기(폴링 1초 기준 = 60초)
```

`_poll_forever`의 gather에서 `self._probe_llm(client, url_llm, generation),` → `self._probe_llm_any(client, url_llm, generation),`

`_probe_llm` 정의 위에 추가:
```python
    async def _probe_llm_any(self, client, url, generation: int):
        """로컬은 llama-server /health(매 틱), API 모드는 프로바이더 health()(60틱마다 1회)."""
        if server_config.is_api_mode():
            await self._probe_llm_api(generation)
        else:
            await self._probe_llm(client, url, generation)

    async def _probe_llm_api(self, generation: int):
        self._api_probe_tick += 1
        if (self._api_probe_tick - 1) % API_PROBE_EVERY_TICKS != 0:
            return
        from Core.ai.providers import registry
        try:
            status = await asyncio.to_thread(lambda: registry.active().health())
        except Exception as e:      # noqa: BLE001
            status = {"status": "down", "detail": f"{type(e).__name__}: {e}"[:200]}
        if not self._gen_ok(generation):
            return
        self._apply_api_health(status)

    def _apply_api_health(self, status: dict):
        if status.get("status") == "ok":
            self._llm_api_hint = ""
            self._set_service_quiet("llm", "running")
        else:
            self._llm_api_hint = str(status.get("detail") or status.get("status") or "연결 실패")
            self._set_service_quiet("llm", "error")
```

- [ ] **Step 4: 통과 + 커밋**

Run: `venv\Scripts\python.exe -m pytest tests/manager -q` → PASS

```bash
git add Core/manager/supervisor_health.py tests/manager/test_supervisor_api_mode.py
git commit -m "feat(supervisor): API 모드 llm 램프 — 60초마다 GET /models 도달성(ok/unauthorized/down)"
```

---

### Task 11: 관리 라우트 — 프리셋·키·연결 테스트 + 설정 검증 + 컨셉 생성 409

**Files:**
- Create: `Core/manager/routes/llm_api.py`
- Modify: `Core/manager/routes/__init__.py`, `Core/manager/routes/config.py:29-38`, `Core/manager/config_service.py`(끝), `Core/manager/routes/character.py:14-21`
- Test: `tests/manager/test_routes_llm_api.py`, `tests/manager/test_config_service.py`(추가)

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_routes_llm_api.py
"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 저장/삭제(스냅샷 마스킹), 연결 테스트, 컨셉 생성 409."""
import pytest

import Core.runtime.server_config as server_config
from Core.runtime import secrets
from tests.manager.test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401


@pytest.fixture(autouse=True)
def _secrets(tmp_path, monkeypatch):
    monkeypatch.setattr(secrets, "SECRETS_PATH", str(tmp_path / "secrets.json"))
    secrets.reset_cache()


def test_presets_listing(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert rows[0]["key"] == "openai" and rows[-1]["key"] == "custom"


def test_api_key_put_delete_and_masked_in_config(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-abcdefgh"})
    assert r.status_code == 200 and r.json() == {"ok": True, "preset": "openai", "hint": "••••efgh"}
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••efgh"
    assert "sk-abcdefgh" not in c.get("/api/config").text
    r = c.delete("/api/llm/api-key?preset=openai")
    assert r.status_code == 200
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is False and cfg["API_KEY_HINT"] == ""


def test_api_key_put_rejects_empty_and_bad_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/llm/api-key", json={"preset": "openai", "key": "  "}).status_code == 400
    assert c.put("/api/llm/api-key", json={"preset": "zzz", "key": "k"}).status_code == 400


def test_config_put_ignores_api_key_fields(tmp_path, monkeypatch):
    """스냅샷에 실린 마스킹 필드가 PUT으로 되돌아와도 저장 배관에 섞이지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_KEY_SET": True, "API_KEY_HINT": "••••x", "API_MODEL": "m"})
    assert r.status_code == 200
    assert server_config.API.MODEL == "m"


def test_connection_test_success(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "k")
    monkeypatch.setattr("Core.ai.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: ["gpt-a", "gpt-b"])
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json() == {"ok": True, "models": ["gpt-a", "gpt-b"], "error": None}


def test_connection_test_without_key(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json()["ok"] is False and "키" in r.json()["error"]


def test_connection_test_unauthorized(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "bad")
    def boom(self): raise PermissionError("API 키 거부(HTTP 401)")
    monkeypatch.setattr("Core.ai.providers.openai_compat.OpenAICompatProvider.list_models", boom)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": ""})
    assert r.json()["ok"] is False and "401" in r.json()["error"]


def test_config_put_rejects_custom_without_base_url(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": "", "API_MODEL": "m"})
    assert r.status_code == 400 and "base_url" in r.json()["detail"]
    assert server_config.LLM.PROVIDER_MODE == "local"      # 거부면 전역 불변


def test_config_put_rejects_api_mode_without_model(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": ""})
    assert r.status_code == 400 and "모델" in r.json()["detail"]


def test_config_put_local_mode_never_validates_api_fields(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"LLM_PROVIDER_MODE": "local", "API_PRESET": "custom", "API_BASE_URL": "", "API_MODEL": ""})
    assert r.status_code == 200


def test_character_generate_409_in_api_mode(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    r = c.post("/api/character/generate", json={"character_name": "a", "user_name": "b", "profile": {}})
    assert r.status_code == 409 and "로컬 모드" in r.json()["detail"]
```

`tests/manager/test_config_service.py` 끝에 추가:
```python
def test_validate_api_settings():
    from Core.manager import config_service as cs
    assert cs.validate_api_settings({"LLM_PROVIDER_MODE": "local"}) == []
    assert cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "m"}) == []
    errs = cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": " ", "API_MODEL": ""})
    assert any("base_url" in e for e in errs) and any("모델" in e for e in errs)
    errs = cs.validate_api_settings({"LLM_PROVIDER_MODE": "api", "API_PRESET": "custom", "API_BASE_URL": "ftp://x", "API_MODEL": "m"})
    assert any("http" in e for e in errs)
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/manager/test_routes_llm_api.py tests/manager/test_config_service.py -q` → 404/AttributeError

- [ ] **Step 3: config_service.validate_api_settings**

`config_service.py` 끝에 추가:
```python
def validate_api_settings(merged: dict) -> list[str]:
    """API 모드 설정 검증(스펙 §8) — 머지된 전체 스냅샷을 받는다. 로컬 모드면 검사하지 않는다.
    errors가 하나라도 있으면 호출부는 저장을 거부한다(400, 전역·DB 불변)."""
    if server_config.normalize_provider_mode(merged.get("LLM_PROVIDER_MODE")) != "api":
        return []
    errors: list[str] = []
    preset = server_config.normalize_api_preset(merged.get("API_PRESET"))
    base_url = str(merged.get("API_BASE_URL") or "").strip()
    if preset == "custom" and not base_url:
        errors.append("API 설정: 사용자 정의 프리셋은 base_url이 필요합니다")
    if base_url and not (base_url.startswith("http://") or base_url.startswith("https://")):
        errors.append("API 설정: base_url은 http:// 또는 https://로 시작해야 합니다")
    if not str(merged.get("API_MODEL") or "").strip():
        errors.append("API 설정: 모델 ID가 비어 있습니다 — 연결 테스트 뒤 모델을 고르세요")
    return errors
```

- [ ] **Step 4: routes/config.py**

`get_config`의 반환 dict 조립 전에 마스킹 필드를 붙인다:
```python
    @router.get("/api/config")
    async def get_config():
        from Core.runtime import secrets
        data = server_config.snapshot()
        # API 키는 스냅샷에 없다(secrets.py) — 유무·힌트만 얹는다(스펙 §3-2). PUT은 이 두 키를 무시한다.
        data["API_KEY_SET"] = secrets.has_api_key(server_config.API.PRESET)
        data["API_KEY_HINT"] = secrets.key_hint(server_config.API.PRESET)
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
        return {"config": data,
                "gpu_valid": config_service.validate_gpu_config(
                    data.get("GPU_DEVICES", []), current)}
```

`put_config`에서 `merged = server_config.snapshot(); merged.update(data)` 바로 뒤, `_apply` 앞에:
```python
        data.pop("API_KEY_SET", None)
        data.pop("API_KEY_HINT", None)
        merged = server_config.snapshot()
        merged.update(data)
        api_errors = config_service.validate_api_settings(merged)
        if api_errors:
            raise HTTPException(400, " / ".join(api_errors))
```
(기존 `merged = ...; merged.update(data)` 두 줄은 위 블록으로 대체한다.)

- [ ] **Step 5: routes/llm_api.py 신설**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/routes/llm_api.py
# LLM API 모드 보조 라우트(스펙 2026-09-10 §3-2·§7-2): 프리셋 목록, API 키 저장/삭제(재시작 없음),
# 연결 테스트(GET /models → 모델 목록). 키는 절대 응답에 싣지 않는다 — 힌트(뒤 4자)만.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio

from fastapi import APIRouter, HTTPException

import Core.runtime.server_config as server_config
from Core.ai.providers import presets
from Core.manager.context import ManagerContext
from Core.runtime import secrets


def build_router(ctx: ManagerContext) -> APIRouter:
    router = APIRouter()

    @router.get("/api/llm/presets")
    async def llm_presets():
        return {"presets": presets.listing()}

    @router.put("/api/llm/api-key")
    async def put_api_key(data: dict):
        preset = str((data or {}).get("preset") or "").strip().lower()
        key = str((data or {}).get("key") or "").strip()
        if preset not in server_config.API_PRESETS:
            raise HTTPException(400, f"알 수 없는 프리셋: {preset}")
        if not key:
            raise HTTPException(400, "API 키가 비어 있습니다")
        await asyncio.to_thread(secrets.set_api_key, preset, key)
        return {"ok": True, "preset": preset, "hint": secrets.mask(key)}

    @router.delete("/api/llm/api-key")
    async def delete_api_key(preset: str):
        preset = str(preset or "").strip().lower()
        if preset not in server_config.API_PRESETS:
            raise HTTPException(400, f"알 수 없는 프리셋: {preset}")
        await asyncio.to_thread(secrets.delete_api_key, preset)
        return {"ok": True, "preset": preset}

    @router.post("/api/llm/test")
    async def llm_test(data: dict):
        """폼의 프리셋·base_url(아직 저장 전일 수 있다)과 저장된 키로 GET /models. 실패는 500이 아니라 ok=False."""
        from Core.ai.providers.openai_compat import OpenAICompatProvider
        preset = server_config.normalize_api_preset((data or {}).get("preset"))
        base_url = str((data or {}).get("base_url") or "")
        if not secrets.has_api_key(preset):
            return {"ok": False, "models": [], "error": "이 프리셋의 API 키가 없습니다 — 먼저 저장하세요"}
        provider = OpenAICompatProvider(preset=preset, base_url=base_url, model="", context_tokens=1)
        try:
            models = await asyncio.wait_for(asyncio.to_thread(provider.list_models), timeout=15.0)
        except asyncio.TimeoutError:
            return {"ok": False, "models": [], "error": "15초 안에 응답이 없습니다 — base_url·네트워크를 확인하세요"}
        except Exception as e:      # noqa: BLE001 — 사유를 그대로 보여준다
            return {"ok": False, "models": [], "error": f"{e}"}
        return {"ok": True, "models": models, "error": None}

    return router
```

`routes/__init__.py`:
```python
from Core.manager.routes import character, config, db, downloads, llm_api, memory, system, update

ALL_BUILDERS = (system.build_router, config.build_router, db.build_router,
                downloads.build_router, update.build_router, character.build_router,
                memory.build_router, llm_api.build_router)
```

`routes/character.py`의 `try:` 앞에:
```python
        if server_config.is_api_mode():
            raise HTTPException(409, "컨셉 자동 생성은 로컬 모드에서만 지원합니다 (API 모드 지원은 후속 단계)")
```
그리고 파일 상단에 `import Core.runtime.server_config as server_config` 추가.

- [ ] **Step 6: 통과 확인**

Run: `venv\Scripts\python.exe -m pytest tests/manager -q` → PASS

- [ ] **Step 7: 커밋**

```bash
git add Core/manager/routes/llm_api.py Core/manager/routes/__init__.py Core/manager/routes/config.py Core/manager/routes/character.py Core/manager/config_service.py tests/manager/test_routes_llm_api.py tests/manager/test_config_service.py
git commit -m "feat(manager): /api/llm/{presets,api-key,test} + API 설정 검증 + 스냅샷 키 마스킹 + 컨셉 생성 API 모드 409"
```

---

### Task 12: 관리 UI — LLM 탭 API 화면

**Files:**
- Create: `Ui/web/js/tabs/llm/api_view.js`
- Modify: `Ui/web/js/tabs/llm.js` (init·applyConfig·collectConfig), `Ui/web/css/style.css`

- [ ] **Step 1: api_view.js 작성**

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/api_view.js
// LLM 탭의 API 모드 화면(스펙 2026-09-10 §7-2) — 연결·모델·생성 파라미터 카드 3개.
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key). 폼에는 키가 남지 않는다.
//   · 연결 테스트(POST /api/llm/test)는 폼의 프리셋·base_url + 저장된 키로 GET /models.
//   · collect()는 순수 함수(폴링이 매초 부른다) — 네트워크·DOM 변경 없음.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { appendLog } from "../monitoring.js";

let presets = [];          // /api/llm/presets
let pendingPreset = null;  // 프리셋 목록이 오기 전에 applyConfig가 준 값 — 목록이 오면 적용(model_select와 같은 보류 패턴)
let keySet = false;        // 현재 프리셋에 키가 저장돼 있는가(/api/config의 API_KEY_SET)
let keyHint = "";

const SAMPLING = [
  { key: "LLM_TEMPERATURE", id: "api-temperature", label: "Temperature", min: 0, max: 2, step: 0.1, def: 0.8 },
  { key: "LLM_TOP_P", id: "api-top-p", label: "Top P", min: 0, max: 1, step: 0.01, def: 0.9 },
  { key: "LLM_PRESENCE_PENALTY", id: "api-pre-penalty", label: "Presence Penalty", min: -2, max: 2, step: 0.01, def: 0 },
  { key: "LLM_FREQUENCY_PENALTY", id: "api-freq-penalty", label: "Frequency Penalty", min: -2, max: 2, step: 0.01, def: 0 },
];

function log(message, css = "log-info") { appendLog({ channel: "system", css, message }); }

function numField(f) {
  return `<div class="field"><label>${f.label}</label>` +
    `<input type="number" id="${f.id}" min="${f.min}" max="${f.max}" step="${f.step}" style="width:96px" value="${f.def}"></div>`;
}

export function html() {
  return `
    <div class="card">
      <div class="row"><h3>연결</h3><span class="muted">그래픽카드 메모리가 부족할 때 외부 LLM 서비스를 씁니다</span></div>
      <div class="row">
        <div class="field"><label>서비스</label><select id="api-preset"></select></div>
        <div class="field grow"><label>base_url</label><input type="text" id="api-base-url" placeholder="프리셋 기본값"></div>
      </div>
      <div class="row">
        <div class="field grow"><label>API 키</label>
          <input type="password" id="api-key" autocomplete="off" placeholder="키를 입력하고 저장"></div>
        <button id="api-key-save">저장</button>
        <button id="api-key-delete">삭제</button>
        <span id="api-key-hint" class="muted"></span>
      </div>
      <div class="row">
        <button id="api-test">연결 테스트</button>
        <span id="api-test-status" class="muted"></span>
      </div>
    </div>
    <div class="card">
      <h3>모델</h3>
      <div class="row">
        <div class="field grow"><label>모델 ID</label>
          <input type="text" id="api-model" list="api-model-list" placeholder="연결 테스트 뒤 목록에서 고르거나 직접 입력">
          <datalist id="api-model-list"></datalist></div>
        <div class="field"><label>컨텍스트 크기</label>
          <input type="number" id="api-context" min="1024" max="2000000" step="1024" style="width:110px" value="128000"></div>
      </div>
      <div class="muted">도구 호출 안정성을 위해 소형 모델보다 Claude Haiku 4.5·GPT-4.1 mini급 이상을 권장합니다.</div>
    </div>
    <div class="card">
      <h3>생성 파라미터</h3>
      <div class="row">${SAMPLING.map(numField).join("")}</div>
    </div>`;
}

export async function wire() {
  try {
    presets = (await api.get("/api/llm/presets")).presets;
  } catch (err) { log(`[API] 프리셋 목록 조회 실패: ${err.message}`, "log-error"); presets = []; }
  const sel = document.getElementById("api-preset");
  sel.innerHTML = presets.map((p) => `<option value="${p.key}">${p.label}</option>`).join("");
  // 목록이 늦게 왔다 — applyConfig가 보류해 둔 프리셋을 지금 적용하고, 사용자가 아직 아무것도
  // 안 건드렸으면 기준선을 다시 잡는다(목록 도착으로 collect() 값이 ""→"openai"로 바뀌어 dirty가 되면 안 된다)
  const wasClean = !dirty.isDirty();
  applyPendingPreset();
  if (wasClean) dirty.rebase();
  sel.addEventListener("change", () => {
    document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "http://host:port/v1";
    // 프리셋별로 키가 따로 저장된다 — 힌트는 다음 /api/config 로드 때 정확해진다. 우선 비운다.
    setKeyState(false, "");
    refreshKeyHint();
  });
  document.getElementById("api-key-save").addEventListener("click", saveKey);
  document.getElementById("api-key-delete").addEventListener("click", deleteKey);
  document.getElementById("api-test").addEventListener("click", testConnection);
  document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "";
}

function presetUrl(key) {
  const p = presets.find((x) => x.key === key);
  return p ? p.base_url : "";
}

// 보류된 프리셋을 드롭다운에 반영한다 — 해당 option이 있을 때만(목록 전이면 그대로 보류).
function applyPendingPreset() {
  if (pendingPreset === null) return;
  const sel = document.getElementById("api-preset");
  if (!sel || !Array.from(sel.options).some((o) => o.value === pendingPreset)) return;
  sel.value = pendingPreset;
  document.getElementById("api-base-url").placeholder = presetUrl(sel.value) || "";
  pendingPreset = null;
}

function setKeyState(set, hint) {
  keySet = Boolean(set);
  keyHint = hint || "";
  const el = document.getElementById("api-key-hint");
  if (el) el.textContent = keySet ? `저장됨 ${keyHint}` : "저장된 키 없음";
  const del = document.getElementById("api-key-delete");
  if (del) del.disabled = !keySet;
}

// 프리셋을 바꾼 직후 그 프리셋의 키 유무를 알기 위해 /api/config를 다시 읽는다 — 서버가 현재 저장된
// 프리셋 기준으로 힌트를 주므로, 폼 프리셋 ≠ 저장 프리셋이면 "저장 후 확인"으로 안내한다.
async function refreshKeyHint() {
  const sel = document.getElementById("api-preset");
  try {
    const cfg = (await api.get("/api/config")).config;
    if (cfg.API_PRESET === sel.value) setKeyState(cfg.API_KEY_SET, cfg.API_KEY_HINT);
    else document.getElementById("api-key-hint").textContent = "키를 저장하면 이 서비스에 기억됩니다";
  } catch (_) { /* 힌트는 덤이다 */ }
}

async function saveKey() {
  const preset = document.getElementById("api-preset").value;
  const input = document.getElementById("api-key");
  const key = input.value.trim();
  if (!key) { log("[API] 키가 비어 있습니다", "log-warning"); return; }
  try {
    const r = await api.put("/api/llm/api-key", { preset, key });
    input.value = "";
    setKeyState(true, r.hint);
    log(`[API] ${preset} 키 저장됨 (${r.hint}) — 재시작 없이 다음 호출부터 적용`, "log-success");
  } catch (err) { log(`[API] 키 저장 실패: ${err.detail || err.message}`, "log-error"); }
}

async function deleteKey() {
  const preset = document.getElementById("api-preset").value;
  if (!window.confirm(`${preset} 서비스의 저장된 API 키를 삭제할까요?`)) return;
  try {
    await api.del(`/api/llm/api-key?preset=${encodeURIComponent(preset)}`);
    setKeyState(false, "");
    log(`[API] ${preset} 키 삭제됨`, "log-success");
  } catch (err) { log(`[API] 키 삭제 실패: ${err.detail || err.message}`, "log-error"); }
}

async function testConnection() {
  const status = document.getElementById("api-test-status");
  const btn = document.getElementById("api-test");
  btn.disabled = true;
  status.textContent = "확인 중…";
  try {
    const r = await api.post("/api/llm/test", {
      preset: document.getElementById("api-preset").value,
      base_url: document.getElementById("api-base-url").value.trim(),
    });
    if (!r.ok) { status.textContent = `실패: ${r.error}`; return; }
    const list = document.getElementById("api-model-list");
    list.replaceChildren(...r.models.map((m) => { const o = document.createElement("option"); o.value = m; return o; }));
    status.textContent = `연결됨 · 모델 ${r.models.length}개`;
    const model = document.getElementById("api-model");
    if (!model.value && r.models.length) model.value = r.models[0];
  } catch (err) {
    status.textContent = `실패: ${err.detail || err.message}`;
  } finally {
    btn.disabled = false;
  }
}

// ── 모듈 계약(llm.js가 호출) ─────────────────────────────────────────────────
export function apply(data) {
  const has = (k) => data[k] !== undefined && data[k] !== null;
  if (has("API_PRESET")) {
    pendingPreset = String(data.API_PRESET);
    applyPendingPreset();          // 목록이 이미 있으면 즉시, 아니면 wire()가 목록을 받은 뒤 적용
  }
  if (has("API_BASE_URL")) document.getElementById("api-base-url").value = String(data.API_BASE_URL);
  if (has("API_MODEL")) document.getElementById("api-model").value = String(data.API_MODEL);
  if (has("API_CONTEXT_TOKENS")) document.getElementById("api-context").value = String(data.API_CONTEXT_TOKENS);
  for (const f of SAMPLING) {
    if (has(f.key)) document.getElementById(f.id).value = String(data[f.key]);
  }
  if (has("API_KEY_SET")) setKeyState(data.API_KEY_SET, data.API_KEY_HINT);
}

export function collect() {
  const out = {
    API_PRESET: document.getElementById("api-preset").value,
    API_BASE_URL: document.getElementById("api-base-url").value.trim(),
    API_MODEL: document.getElementById("api-model").value.trim(),
    API_CONTEXT_TOKENS: parseInt(document.getElementById("api-context").value, 10) || 128000,
  };
  return out;
}

// 샘플링 4종은 로컬 화면과 같은 DB 컬럼을 쓴다 — 어느 화면이 보이느냐로 어느 값을 보낼지 정한다(llm.js).
export function collectSampling() {
  const out = {};
  for (const f of SAMPLING) {
    const v = parseFloat(document.getElementById(f.id).value);
    out[f.key] = Number.isFinite(v) ? v : f.def;
  }
  return out;
}
```

- [ ] **Step 2: llm.js 수정**

import에 `import * as apiView from "./llm/api_view.js";` 추가. `init`의 `innerHTML` 전체를 두 컨테이너로 감싼다 — 기존 카드 4개(모델 지정·파라미터·샘플링·GPU)는 그대로 `<div id="llm-local-view">…</div>` 안에 넣고, 그 뒤에 `<div id="llm-api-view" hidden>${apiView.html()}</div>`와 숨은 모드 값 `<input type="hidden" id="llm-provider-mode" value="local">`을 둔다. 즉:

```javascript
  document.getElementById("tab-llm").innerHTML = `
    <input type="hidden" id="llm-provider-mode" value="local">
    <div id="llm-local-view">
      … (기존 innerHTML 내용 그대로) …
    </div>
    <div id="llm-api-view" hidden>${apiView.html()}</div>`;
```

`modelSelect.wire();` 다음 줄에 `apiView.wire();` 추가(비동기 — 기다리지 않는다).

`applyConfig`에 추가(맨 앞 `has` 정의 다음):
```javascript
  if (has("LLM_PROVIDER_MODE")) setProviderMode(data.LLM_PROVIDER_MODE);
  apiView.apply(data);
```

`collectConfig`의 반환 객체에서 샘플링 부분을 모드에 따라 고른다 — 반환문 앞에:
```javascript
  const mode = document.getElementById("llm-provider-mode").value;
  const sampling = mode === "api"
    ? { LLM_TOP_K: nums.LLM_TOP_K, LLM_MIN_P: nums.LLM_MIN_P, LLM_REPETITION_PENALTY: nums.LLM_REPETITION_PENALTY,
        ...apiView.collectSampling() }
    : { LLM_TEMPERATURE: nums.LLM_TEMPERATURE, LLM_TOP_K: nums.LLM_TOP_K, LLM_TOP_P: nums.LLM_TOP_P,
        LLM_MIN_P: nums.LLM_MIN_P, LLM_REPETITION_PENALTY: nums.LLM_REPETITION_PENALTY,
        LLM_PRESENCE_PENALTY: nums.LLM_PRESENCE_PENALTY, LLM_FREQUENCY_PENALTY: nums.LLM_FREQUENCY_PENALTY };
```
반환 객체에서 `LLM_TEMPERATURE: …` ~ `LLM_FREQUENCY_PENALTY: …` 7줄을 `...sampling,`로 바꾸고, `LLM_PROVIDER_MODE: mode,` 와 `...apiView.collect(),`를 추가한다.

파일 끝에 export 추가:
```javascript
// 모니터링 토글·설정 로드가 부른다 — 화면만 바꾼다(저장은 main.js의 적용 흐름).
export function setProviderMode(mode) {
  const m = mode === "api" ? "api" : "local";
  document.getElementById("llm-provider-mode").value = m;
  document.getElementById("llm-local-view").hidden = (m === "api");
  document.getElementById("llm-api-view").hidden = (m !== "api");
}

export function providerMode() {
  return document.getElementById("llm-provider-mode").value;
}
```

- [ ] **Step 3: 스타일** — `style.css` 끝에 추가
```css
/* LLM 프로바이더 모드 세그먼트 토글(모니터링 상단) */
.seg { display: inline-flex; margin-left: auto; border: 1px solid var(--border, #444); border-radius: 6px; overflow: hidden; }
.seg button { border: 0; border-radius: 0; padding: 4px 12px; opacity: .7; }
.seg button.active { opacity: 1; font-weight: 600; background: var(--accent, #3a6ea5); color: #fff; }
```

- [ ] **Step 4: 정적 UI 테스트 실행**

Run: `venv\Scripts\python.exe -m pytest tests/test_web_ui_static.py -q` → PASS(문법·참조 검사가 있으면 통과해야 한다)

- [ ] **Step 5: 커밋**

```bash
git add Ui/web/js/tabs/llm/api_view.js Ui/web/js/tabs/llm.js Ui/web/css/style.css
git commit -m "feat(ui): LLM 탭 API 화면(연결·모델·생성 파라미터) + 로컬/API 뷰 전환"
```

---

### Task 13: 관리 UI — 모니터링 토글·전환 흐름·안내 문구

**Files:**
- Modify: `Ui/web/js/tabs/monitoring.js:28-37, 51-55, 89-118`, `Ui/web/js/main.js`, `Ui/web/js/tabs/ttsfilter.js`

- [ ] **Step 1: monitoring.js**

버튼 줄 템플릿 `<span>오디오 …</span>` 다음에:
```html
      <div class="seg" id="mon-mode" title="로컬: 이 PC의 llama-server. API: 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)">
        <button id="mon-mode-local" class="active">로컬</button>
        <button id="mon-mode-api">API</button>
      </div>
```

핸들러 등록부(`mon-restart` 리스너 다음)에:
```javascript
  for (const mode of ["local", "api"]) {
    document.getElementById(`mon-mode-${mode}`).addEventListener("click", () => {
      if (currentMode === mode) return;
      window.dispatchEvent(new CustomEvent("oma:set-provider-mode", { detail: { mode } }));
    });
  }
```

모듈 상단 `let running = false;` 옆에 `let currentMode = "local";`. `applyStatus` 끝에 추가:
```javascript
  // 프로바이더 모드 토글 — 저장된 값(status.provider_mode)을 따른다(폼이 아니라)
  currentMode = s.provider_mode === "api" ? "api" : "local";
  document.getElementById("mon-mode-local").classList.toggle("active", currentMode === "local");
  document.getElementById("mon-mode-api").classList.toggle("active", currentMode === "api");
```

`st-llm-backend` 라벨 조건: API 모드에서는 error여도 라벨을 보인다(사유가 힌트다). 기존 `lb.textContent = …` 블록을:
```javascript
  const b = s.llm_backend;
  if (b && b.active === "api") {
    lb.textContent = b.label + (b.reason && s.llm === "error" ? ` · ${b.reason}` : "");
    return;
  }
  const showReason = Boolean(b && b.reason && b.reason.startsWith("CUDA 실패로 폴백"));
  lb.textContent = (b && b.active && s.llm !== "stopped" && s.llm !== "error")
    ? `${b.label}${showReason ? " · " + b.reason : ""}`
    : "";
```

- [ ] **Step 2: main.js — 전환 오케스트레이션**

`RESTART_CONFIRM` 아래에 추가:
```javascript
function modeConfirmText(mode) {
  const base = mode === "api"
    ? "API 모드는 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)를 쓰는 모드입니다.\n"
      + "TTS·감정분석·음성인식은 계속 이 PC에서 돌아갑니다.\n"
    : "로컬 모드로 돌아갑니다. 이전에 저장한 모델·GPU·LoRA 설정이 그대로 쓰입니다.\n";
  // 관찰 발화 상한(observe_speak_max_per_hour)은 웹 UI에 노출되지 않아 여기서 켜짐 여부를 알 수 없다 —
  // API 전환 시에는 비용 경고를 항상 넣는다(스펙 §7-1).
  const cost = mode === "api"
    ? "리얼톡(화면 관찰)이 켜져 있으면 이미지 비용이 계속 발생합니다. 클라이언트의 리얼톡 설정을 확인하세요.\n"
    : "";
  const dirtyNote = dirty.isDirty() ? "미적용 변경이 있으면 함께 저장됩니다.\n" : "";
  const restart = running ? "전환하면 서버가 재시작됩니다." : "다음 서버 시작부터 적용됩니다.";
  return `${base}${cost}${dirtyNote}${restart}\n계속할까요?`;
}

window.addEventListener("oma:set-provider-mode", async (e) => {
  if (applying) return;
  const mode = e.detail.mode;
  if (!window.confirm(modeConfirmText(mode))) return;
  llm.setProviderMode(mode);
  applying = true;
  updateApplyButton();
  try {
    await applyConfig();          // collectAll()에 새 모드가 실려 저장·재시작된다
  } finally {
    applying = false;
    updateApplyButton();
  }
});
```

`applyConfig` 성공 로그 문구는 모드에 따라: `"설정 저장됨 — 메인 서버를 재시작합니다"` → `` `설정 저장됨 — 메인 서버를 재시작합니다${llm.providerMode() === "api" ? " (API 모드는 모델 로딩이 없어 빠릅니다)" : ""}` ``. `RESTART_CONFIRM`도 함수로 바꿔 API 모드면 "수십 초" 문장을 "API 모드는 모델 로딩이 없어 수 초면 끝납니다."로 대체한다:
```javascript
function restartConfirmText() {
  const slow = llm.providerMode() === "api"
    ? "진행 중인 대화·음성은 끊깁니다. API 모드는 모델 로딩이 없어 수 초면 끝납니다.\n"
    : "진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.\n";
  return "설정을 저장하고 메인 서버를 재시작합니다.\n" + slow + "계속할까요?";
}
```
`if (running && !window.confirm(RESTART_CONFIRM)) return;` → `if (running && !window.confirm(restartConfirmText())) return;` 그리고 `RESTART_CONFIRM` 상수는 삭제.

- [ ] **Step 3: ttsfilter.js 안내 한 줄**

`init`의 innerHTML 맨 앞에 `<div id="tf-api-note" class="muted" hidden>LLM은 외부 API를 쓰지만 TTS·감정분석·음성인식은 이 PC에서 돌아갑니다. 그래픽카드 메모리가 부족하면 CPU 모드나 끄기를 선택하세요.</div>` 추가. `init` 끝에:
```javascript
  on("status", (s) => {
    const note = document.getElementById("tf-api-note");
    if (note) note.hidden = s.provider_mode !== "api";
  });
```
(`on`이 아직 import돼 있지 않으면 `import { on } from "../ws.js";` 추가.)

- [ ] **Step 4: 브라우저 수동 확인(개발자)** — `python openmascotai.py`로 관리 UI를 띄워 (a) 토글이 보이고 저장 모드를 따라 강조되는지, (b) LLM 탭에서 API 화면으로 바뀌고 키 저장·연결 테스트 버튼이 동작하는지(키 없으면 실패 문구), (c) 로컬로 되돌리면 기존 화면이 그대로인지 확인. 스크린샷을 남기지 않아도 되지만 실패하면 여기서 고친다.

- [ ] **Step 5: 정적 테스트 + 커밋**

Run: `venv\Scripts\python.exe -m pytest tests/test_web_ui_static.py -q` → PASS

```bash
git add Ui/web/js/tabs/monitoring.js Ui/web/js/main.js Ui/web/js/tabs/ttsfilter.js
git commit -m "feat(ui): 모니터링 로컬/API 토글·전환 확인창·API 모드 안내 문구·재시작 문구 분기"
```

---

### Task 14: 문서·최종 검증

**Files:**
- Modify: `docs/superpowers/specs/2026-09-10-llm-api-mode-design.md` (§5 취소·§6 401 문구 보정), `README.md` (API 모드 한 절)

- [ ] **Step 1: 스펙 보정** — 구현과 달라진 두 문장을 고친다.
  - §5 "취소" 행: "로컬의 소켓 fd 강제 절단은 API에도 그대로 쓴다(requests 응답이면 동일하게 동작) — 별도 분기 없음."
  - §6 램프: "메인 서버가 실제 호출에서 401을 받으면 이벤트 버스로 error를 올린다" → "메인 서버는 401을 LLMUnauthorized로 던져 로그·클라 오류 문구로 알리고, 램프는 관리 서버의 60초 프로브가 반영한다."
  - §7-1 확인창: "미적용 변경이 있으면 함께 저장됩니다" 문구로 통일.

- [ ] **Step 2: README** — "LLM 모델 선택" 항목 뒤에 한 절 추가:
  > **API 모드**: 그래픽카드 메모리가 부족하면 모니터링 탭 상단의 `로컬 / API` 토글로 외부 LLM 서비스를 쓸 수 있습니다(OpenAI·Gemini·OpenRouter·Groq·사용자 정의 OpenAI 호환 서버). LLM 탭에서 서비스를 고르고 API 키를 저장한 뒤 연결 테스트로 모델을 선택합니다. 키는 `data/secrets.json`에 암호화(Windows DPAPI)되어 저장되며 DB·설정 백업에는 들어가지 않습니다. TTS·감정분석·음성인식은 계속 이 PC에서 돌아가며, VRAM이 부족하면 각 탭에서 CPU 모드나 끄기를 고르세요. 기본은 로컬 모드입니다.

- [ ] **Step 3: 전체 테스트**

Run: `venv\Scripts\python.exe -m pytest -q`
Expected: 전부 PASS(2099 + 신규 약 60개)

- [ ] **Step 4: 커밋**

```bash
git add docs/superpowers/specs/2026-09-10-llm-api-mode-design.md README.md
git commit -m "docs: API 모드 README 절 + 스펙 문구 보정(취소·401 램프·확인창)"
```

- [ ] **Step 5: 사용자 실측 안내** — 스펙 §10 체크리스트 8항목을 사용자에게 전달한다(실제 키 필요). 실측 결과는 스펙 §10 아래에 기록한다.

---

## 자체 점검 결과

- **스펙 커버리지**: §3-1 컬럼(Task 1·2), §3-2 키 저장·마스킹·엔드포인트(Task 3·11), §4 인터페이스·registry·호출부 무수정(Task 4·5), §5 매핑 규칙 전부(Task 6; 취소는 공용 경로 유지로 스펙 보정), §6 Supervisor·ASR·램프·게이트·워밍업·컨셉 409·gpu_roles(Task 7·8·9·10·11), §7 UI(Task 12·13), §8 경계(검증 훅 Task 11, 키 손상 Task 3), §9 테스트(각 태스크), §10 실측(Task 14).
- **타입·이름 일관성**: `registry.active()`, `capabilities.<flag>`, `transform_payload(payload, purpose)`, `retry_payload(err, payload)`, `health()`, `list_models()`, `_execution_lock()`, `_post_checked(payload, stream)`, `_local_health_status()`, `server_config.is_api_mode()/llm_context_tokens()/normalize_provider_mode()/normalize_api_preset()/API_PRESETS`, `secrets.get_api_key/set_api_key/delete_api_key/has_api_key/key_hint/mask/reset_cache/SECRETS_PATH`, `_probe_llm_any/_probe_llm_api/_apply_api_health/_llm_api_hint/_api_probe_tick`, `_start_llm_api/_decide_asr_backend`, JS `llm.setProviderMode/providerMode`, `apiView.html/wire/apply/collect/collectSampling`, 이벤트 `oma:set-provider-mode`, 상태 `provider_mode` — 태스크 간 동일.
- **플레이스홀더**: 없음.
