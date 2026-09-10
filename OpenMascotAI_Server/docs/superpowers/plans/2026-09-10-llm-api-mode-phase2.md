# LLM API 모드 2차 구현 계획 — Anthropic 어댑터 + OpenAI Responses 어댑터

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 프로바이더가 전송을 맡는 `own_transport` 방식을 인터페이스에 더하고, 그 위에 OpenAI Responses API 어댑터(gpt-6 계열 도구 호출, 별도 프리셋 + 자동 전환)와 Anthropic 네이티브 어댑터(Claude, effort low/medium, 구조화 출력, 프롬프트 캐싱)를 얹는다. 로컬 모드·1차 OpenAI 어댑터는 바이트 단위 불변.

**Architecture:** `llm_handler`는 `_call_llama_server`/`_stream_llm_sse_deltas` 입구에서 `capabilities.own_transport`면 `provider.complete/stream`으로 위임하고 OpenAI 모양 응답·델타를 그대로 소비한다. purpose는 `_prepare_llm_payload`가 own_transport 프로바이더의 `transform_payload`를 통해 `_purpose` 키로 싣는다. 두 어댑터는 assistant 왕복 표(`ReplayStore`)로 thinking/reasoning 블록을 되돌린다. 프리셋 표가 `kind`·`key_preset`을 얻고 `API_PRESETS`는 표에서 파생된다.

**Tech Stack:** Python 3.13, requests(Responses SSE), `anthropic` SDK(신규 의존성), pytest. 스펙: `docs/superpowers/specs/2026-09-10-llm-api-mode-phase2-design.md`.

**작업 규칙(전 태스크 공통)**
- 작업 디렉터리 `OpenMascotAI_Server/`, 테스트 `venv\Scripts\python.exe -m pytest <경로> -q`. 전체 스위트(현재 2215 passed, 1 skipped)는 매 태스크 끝에 녹색이어야 한다.
- 커밋 메시지 한국어 + 트레일러 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>` / `Claude-Session: https://claude.ai/code/session_01KmRqruZ8mgxhYRpoQarNxq`.
- 관리 프로세스(Core/manager)는 `anthropic` SDK·`Core.ai.llm_handler`를 import하지 않는다(헬스·모델 목록은 requests).
- 기존 테스트는 수정하지 않는다(명시된 예외만).

**파일 구조**
```
Core/ai/providers/base.py            (수정) own_transport·complete/stream·LLMSwitchTransport
Core/ai/providers/presets.py         (수정) kind·key_preset·순서·key_preset_for/kind_for
Core/runtime/server_config.py        (수정) API_PRESETS를 presets에서 파생
Core/ai/providers/registry.py        (수정) kind 분기
Core/ai/providers/openai_compat.py   (수정) 인스턴스 capabilities·key_preset·자동 전환 신호
Core/ai/providers/replay_store.py    (신규) assistant 왕복 표
Core/ai/providers/openai_responses.py(신규) Responses 어댑터
Core/ai/providers/anthropic_native.py(신규) Anthropic 어댑터
Core/ai/llm_handler.py               (수정) own_transport 분기·_purpose·전환 신호 재호출
Core/manager/routes/llm_api.py       (수정) key_preset 매핑·test는 registry kind 사용
Core/manager/routes/config.py        (수정) 힌트를 key_preset으로
Ui/web/js/tabs/llm/api_view.js       (수정) 프리셋별 안내 문구
requirements.txt                     (수정) anthropic
tests/ai/test_providers_presets.py, test_replay_store.py, test_openai_responses.py,
tests/ai/test_anthropic_native.py, test_llm_handler_own_transport.py, tests/manager/test_routes_llm_api.py(추가)
```

---

### Task 1: 인터페이스·프리셋 표·설정 파생·라우트 키 매핑

**Files:**
- Modify: `Core/ai/providers/base.py`, `Core/ai/providers/presets.py`, `Core/runtime/server_config.py:144-156`, `Core/ai/providers/registry.py:23-36`, `Core/ai/providers/openai_compat.py`(`capabilities = CAPS` → 인스턴스, `_key` → key_preset), `Core/manager/routes/llm_api.py`, `Core/manager/routes/config.py:21-28`
- Test: `tests/ai/test_providers_presets.py`(신규), `tests/manager/test_routes_llm_api.py`(추가)

- [ ] **Step 1: 실패하는 테스트**

```python
# tests/ai/test_providers_presets.py
"""2차 프리셋 표(스펙 §2-2) — kind·key_preset·순서·API_PRESETS 파생·registry kind 분기·own_transport 기본값."""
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


def test_order_and_new_entries():
    assert presets._ORDER == ("openai", "openai_responses", "anthropic", "gemini", "openrouter", "groq", "custom")
    assert presets.PRESETS["openai_responses"] == {"label": "OpenAI (Responses API)", "base_url": "https://api.openai.com/v1",
                                                   "kind": "responses", "key_preset": "openai"}
    assert presets.PRESETS["anthropic"] == {"label": "Anthropic (Claude)", "base_url": "https://api.anthropic.com",
                                            "kind": "anthropic", "key_preset": "anthropic"}
    for k in ("openai", "gemini", "openrouter", "groq", "custom"):
        assert presets.PRESETS[k]["kind"] == "chat" and presets.PRESETS[k]["key_preset"] == k


def test_helpers():
    assert presets.key_preset_for("openai_responses") == "openai"
    assert presets.key_preset_for("anthropic") == "anthropic"
    assert presets.key_preset_for("zzz") == "zzz"          # 모르는 값은 그대로(호출자가 검증)
    assert presets.kind_for("openai_responses") == "responses"
    assert presets.kind_for("zzz") == "chat"
    row = presets.listing()[1]
    assert row == {"key": "openai_responses", "label": "OpenAI (Responses API)",
                   "base_url": "https://api.openai.com/v1", "kind": "responses", "key_preset": "openai"}


def test_api_presets_derived_from_table():
    assert server_config.API_PRESETS == presets._ORDER
    assert server_config.normalize_api_preset("anthropic") == "anthropic"
    assert server_config.normalize_api_preset("openai_responses") == "openai_responses"


def test_base_capabilities_and_hooks():
    caps = base.Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False, count_tokens=False,
                             serialize=False, warmup=False, gate_on_health=False, requires_done=False,
                             local_tokenizer=False, http_retry=False)
    assert caps.own_transport is False                      # 기본값 False — 기존 두 프로바이더 불변
    with pytest.raises(NotImplementedError):
        base.LlmProvider().complete({}, "chat")
    with pytest.raises(NotImplementedError):
        next(base.LlmProvider().stream({}, "chat"))
    assert issubclass(base.LLMSwitchTransport, Exception)


def test_registry_dispatches_by_kind(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai_responses", "API_MODEL": "gpt-6-astra"})
    p = registry.active()
    assert p.name == "openai_responses" and p.capabilities.own_transport
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-haiku-4-5"})
    p = registry.active()
    assert p.name == "anthropic" and p.capabilities.own_transport
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "openai", "API_MODEL": "gpt-5.2"})
    p = registry.active()
    assert p.name == "openai_compat" and not p.capabilities.own_transport


def test_openai_compat_capabilities_are_per_instance(monkeypatch):
    from Core.ai.providers.openai_compat import OpenAICompatProvider, CAPS
    a = OpenAICompatProvider(preset="openai", base_url="", model="m", context_tokens=1)
    b = OpenAICompatProvider(preset="openai", base_url="", model="m", context_tokens=1)
    import dataclasses
    a.capabilities = dataclasses.replace(CAPS, own_transport=True)
    assert b.capabilities.own_transport is False and OpenAICompatProvider.capabilities.own_transport is False


def test_key_preset_is_shared_for_responses(monkeypatch):
    from Core.runtime import secrets
    seen = []
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: seen.append(preset) or "k")
    from Core.ai.providers.openai_compat import OpenAICompatProvider
    OpenAICompatProvider(preset="openai_responses", base_url="", model="m", context_tokens=1).headers()
    assert seen == ["openai"]
```

`tests/manager/test_routes_llm_api.py` 끝에 추가:
```python
def test_api_key_routes_map_to_key_preset(tmp_path, monkeypatch):
    """openai_responses 프리셋의 키는 openai 키와 같은 자리(스펙 §2-2)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai_responses", "key": "sk-shared1234"})
    assert r.status_code == 200 and r.json()["preset"] == "openai_responses"
    assert secrets.get_api_key("openai") == "sk-shared1234"
    server_config._apply({**server_config.snapshot(), "API_PRESET": "openai_responses"})
    cfg = c.get("/api/config").json()["config"]
    assert cfg["API_KEY_SET"] is True and cfg["API_KEY_HINT"] == "••••1234"
    assert c.delete("/api/llm/api-key?preset=openai_responses").status_code == 200
    assert secrets.get_api_key("openai") is None


def test_presets_listing_has_kind_and_key_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    rows = c.get("/api/llm/presets").json()["presets"]
    assert [r["key"] for r in rows] == ["openai", "openai_responses", "anthropic", "gemini", "openrouter", "groq", "custom"]
    assert rows[2]["kind"] == "anthropic" and rows[1]["key_preset"] == "openai"
```

- [ ] **Step 2: 실패 확인** — `venv\Scripts\python.exe -m pytest tests/ai/test_providers_presets.py tests/manager/test_routes_llm_api.py -q` → AttributeError/AssertionError

- [ ] **Step 3: base.py**

`Capabilities`에 마지막 필드 추가(기본값 있음 — 기존 호출부 불변):
```python
    own_transport: bool = False   # 프로바이더가 전송을 맡는다(complete/stream) — Anthropic·OpenAI Responses
```
`LLMUnsupportedModel` 아래에:
```python
class LLMSwitchTransport(Exception):
    """프로바이더가 같은 요청을 자기 전송(own_transport)으로 다시 보내 달라는 내부 신호 —
    OpenAI chat/completions가 "도구는 /v1/responses 전용"이라 거부했을 때(스펙 2차 §3). 사용자에게 보이지 않는다."""
```
`LlmProvider`에 메서드 2개(`health` 앞):
```python
    def complete(self, payload: dict, purpose: str, cancel=None) -> dict:
        """own_transport 전용 — 내부(OpenAI 모양) 페이로드를 자기 와이어로 보내고 OpenAI 모양 응답 dict를 돌려준다:
        {"choices":[{"message":{"role","content","tool_calls"?},"finish_reason"}],"usage"?}"""
        raise NotImplementedError

    def stream(self, payload: dict, purpose: str, cancel=None):
        """own_transport 전용 — OpenAI 모양 델타를 순서대로 yield한다: {"content": str} | {"tool_calls":[조각]} |
        마지막 {"finish_reason": str, "usage"?: dict}(델타 없음). cancel.is_set()이면 조용히 끝낸다."""
        raise NotImplementedError
        yield  # noqa: unreachable — 제너레이터 시그니처 유지
```

- [ ] **Step 4: presets.py** 전체 교체

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/presets.py
# 프리셋 표(1차 §3-1, 2차 §2-2) — 단일 출처. server_config.API_PRESETS·UI 드롭다운·registry 분기·키 저장 위치가
# 전부 이 표를 읽는다. kind: chat(OpenAI 호환 chat/completions) | responses(OpenAI Responses API) | anthropic.
# key_preset: 키를 저장·조회할 프리셋 이름 — openai_responses는 openai 키를 공유한다.
# ──────────────────────────────────────────────────────────────────────────────
PRESETS = {
    "openai":           {"label": "OpenAI",                 "base_url": "https://api.openai.com/v1",  "kind": "chat",      "key_preset": "openai"},
    "openai_responses": {"label": "OpenAI (Responses API)", "base_url": "https://api.openai.com/v1",  "kind": "responses", "key_preset": "openai"},
    "anthropic":        {"label": "Anthropic (Claude)",     "base_url": "https://api.anthropic.com",  "kind": "anthropic", "key_preset": "anthropic"},
    "gemini":           {"label": "Google Gemini",          "base_url": "https://generativelanguage.googleapis.com/v1beta/openai", "kind": "chat", "key_preset": "gemini"},
    "openrouter":       {"label": "OpenRouter",             "base_url": "https://openrouter.ai/api/v1", "kind": "chat",    "key_preset": "openrouter"},
    "groq":             {"label": "Groq",                   "base_url": "https://api.groq.com/openai/v1", "kind": "chat",  "key_preset": "groq"},
    "custom":           {"label": "사용자 정의",              "base_url": "",                           "kind": "chat",      "key_preset": "custom"},
}
_ORDER = ("openai", "openai_responses", "anthropic", "gemini", "openrouter", "groq", "custom")


def base_url_for(preset: str, user_value: str) -> str:
    """사용자 입력이 있으면 그것(끝 슬래시 제거), 없으면 프리셋 기본 URL."""
    v = str(user_value or "").strip().rstrip("/")
    if v:
        return v
    return PRESETS.get(preset, PRESETS["custom"])["base_url"]


def key_preset_for(preset: str) -> str:
    """키 저장 위치 — 표에 없는 값은 그대로(호출자가 API_PRESETS로 먼저 거른다)."""
    return PRESETS.get(preset, {}).get("key_preset", preset)


def kind_for(preset: str) -> str:
    return PRESETS.get(preset, {}).get("kind", "chat")


def listing() -> list:
    return [{"key": k, **PRESETS[k]} for k in _ORDER]
```

- [ ] **Step 5: server_config.py** — `API_PRESETS = ("openai", ...)` 줄을 다음으로:
```python
# 프리셋 목록은 providers/presets.py 표에서 파생(단일 출처). presets는 의존이 없어 순환이 생기지 않는다.
from Core.ai.providers.presets import _ORDER as API_PRESETS   # noqa: E402
```
(파일 상단 import 블록이 아니라 그 자리에 두어도 되지만, 가독성을 위해 상단 `from Core.LlamaCpp import gpu_config` 아래로 옮긴다. `PROVIDER_MODES` 정의 위치는 그대로.)

- [ ] **Step 6: registry.py** `active()`의 api 분기 교체:
```python
    if sig[0] == "api":
        from Core.ai.providers import presets
        kind = presets.kind_for(sig[1])
        if kind == "anthropic":
            from Core.ai.providers.anthropic_native import AnthropicProvider
            provider = AnthropicProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
        elif kind == "responses":
            from Core.ai.providers.openai_responses import OpenAIResponsesProvider
            provider = OpenAIResponsesProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
        else:
            from Core.ai.providers.openai_compat import OpenAICompatProvider
            provider = OpenAICompatProvider(preset=sig[1], base_url=sig[2], model=sig[3], context_tokens=sig[4])
```
(Task 3·4에서 모듈이 생기기 전까지 `test_registry_dispatches_by_kind`는 ImportError로 실패한다 — 이 태스크에서는 그 테스트를 `pytest.mark.skip(reason="Task 3·4")`로 표시하고 Task 4 끝에서 skip을 뗀다.)

- [ ] **Step 7: openai_compat.py**
  - `class OpenAICompatProvider` 본문의 `capabilities = CAPS`는 그대로 두되 `__init__` 첫 줄에 `self.capabilities = CAPS`(인스턴스 속성 — 자동 전환이 인스턴스만 바꾼다).
  - `_key()`: `return secrets.get_api_key(presets.key_preset_for(self.preset))`.
  - `retry_payload`의 `_unsupported_model` 두 곳(none 미지원·이미 none인데 거부)은 그대로(Task 3에서 전환 신호로 바꾼다).

- [ ] **Step 8: 라우트**
  - `llm_api.py` `put_api_key`/`delete_api_key`: 검증은 `preset`으로, 저장·삭제는 `presets.key_preset_for(preset)`으로. 응답의 `preset`은 요청 값 그대로.
  - `llm_api.py` `llm_test`: `OpenAICompatProvider(...)` 직접 생성 대신 `from Core.ai.providers import registry`는 쓰지 않고(설정을 안 바꾸므로) `presets.kind_for(preset)`로 분기: `anthropic` → `from Core.ai.providers.anthropic_native import AnthropicProvider`(Task 4 전까지는 ImportError → 그 전엔 chat과 같이 처리하도록 `try/except ImportError`로 폴백 — Task 4 끝에 제거), `responses`/`chat` → `OpenAICompatProvider`(모델 목록은 같은 `/models`). `has_api_key(presets.key_preset_for(preset))`.
  - `config.py` GET: `hint = secrets.key_hint(presets.key_preset_for(server_config.API.PRESET))` (`from Core.ai.providers import presets` 상단 import).

- [ ] **Step 9: 통과 확인** — `venv\Scripts\python.exe -m pytest tests/ai/test_providers_presets.py tests/manager tests/runtime -q` → 전부 PASS(skip 1). 전체 스위트 녹색.

- [ ] **Step 10: 커밋**
```bash
git add Core/ai/providers/base.py Core/ai/providers/presets.py Core/runtime/server_config.py Core/ai/providers/registry.py Core/ai/providers/openai_compat.py Core/manager/routes/llm_api.py Core/manager/routes/config.py tests/ai/test_providers_presets.py tests/manager/test_routes_llm_api.py
git commit -m "feat(providers): own_transport 인터페이스·프리셋 표 kind/key_preset(Responses·Anthropic 항목)·API_PRESETS 표 파생·키 공유 매핑"
```

---

### Task 2: assistant 왕복 표(`replay_store.py`)

**Files:**
- Create: `Core/ai/providers/replay_store.py`
- Test: `tests/ai/test_replay_store.py`

- [ ] **Step 1: 실패하는 테스트**
```python
# tests/ai/test_replay_store.py
from Core.ai.providers.replay_store import ReplayStore


def test_remember_and_lookup_by_any_id():
    s = ReplayStore(max_entries=3)
    s.remember(["call_a", "call_b"], ["blk1", "blk2"])
    assert s.lookup(["call_a"]) == ["blk1", "blk2"]
    assert s.lookup(["call_b", "call_a"]) == ["blk1", "blk2"]
    assert s.lookup(["nope"]) is None
    assert s.lookup([]) is None


def test_eviction_keeps_most_recent():
    s = ReplayStore(max_entries=2)
    s.remember(["1"], "a"); s.remember(["2"], "b"); s.remember(["3"], "c")
    assert s.lookup(["1"]) is None and s.lookup(["2"]) == "b" and s.lookup(["3"]) == "c"


def test_remember_without_ids_is_noop():
    s = ReplayStore()
    s.remember([], "x")
    assert len(s) == 0
```
- [ ] **Step 2: 실패 확인** → ModuleNotFoundError
- [ ] **Step 3: 구현**
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/replay_store.py
# assistant 왕복 표(스펙 2차 §2-1). 자비스 루프는 이전 assistant 턴을 content·tool_calls만으로 재구성하는데
# (chat.py _assistant_tool_calls_message), Claude는 thinking 블록을, OpenAI Responses는 reasoning 항목을 다음
# 요청에 그대로 되돌려야 한다(빠지면 400). 어댑터가 툴콜 id → 원본 출력(블록/항목 목록)을 여기 기억해 두고,
# 메시지를 변환할 때 id가 있으면 재구성 대신 원본을 쓴다. 프로세스 수명·인스턴스 귀속(프리셋·모델이 바뀌면
# registry가 새 인스턴스를 만들며 비워진다). chat.py는 손대지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
from collections import OrderedDict
from typing import Any, Iterable, Optional


class ReplayStore:
    def __init__(self, max_entries: int = 64):
        self._max = int(max_entries)
        self._by_id: "OrderedDict[str, Any]" = OrderedDict()

    def remember(self, tool_call_ids: Iterable[str], blocks: Any) -> None:
        ids = [str(i) for i in tool_call_ids if i]
        if not ids:
            return
        for i in ids:
            self._by_id.pop(i, None)
            self._by_id[i] = blocks
        while len(self._by_id) > self._max:
            self._by_id.popitem(last=False)

    def lookup(self, tool_call_ids: Iterable[str]) -> Optional[Any]:
        for i in tool_call_ids or []:
            hit = self._by_id.get(str(i))
            if hit is not None:
                return hit
        return None

    def __len__(self) -> int:
        return len(self._by_id)
```
- [ ] **Step 4: 통과 + 커밋**
```bash
git add Core/ai/providers/replay_store.py tests/ai/test_replay_store.py
git commit -m "feat(providers): assistant 왕복 표 ReplayStore(툴콜 id → 원본 블록, 최근 64건)"
```

---

### Task 3: llm_handler own_transport 분기 + 전환 신호 + OpenAI 자동 전환

**Files:**
- Modify: `Core/ai/llm_handler.py` (`_call_llama_server`, `_stream_llm_sse_deltas` 입구, `_prepare_llm_payload` 끝, `_execute_llm_request` 재시도 루프, `_stream_llm_sse_deltas_with_retry`), `Core/ai/providers/openai_compat.py`(`_unsupported_model` → 전환 신호, `_apply_profile` 유지)
- Test: `tests/ai/test_llm_handler_own_transport.py`(신규), `tests/ai/test_llm_handler_api_mode.py`(gpt-6 안내 테스트 2개를 전환 동작으로 수정)

- [ ] **Step 1: 실패하는 테스트**
```python
# tests/ai/test_llm_handler_own_transport.py
"""own_transport 분기(스펙 2차 §2) — complete/stream 위임·purpose 전달·finish 처리·전환 신호 재호출·로컬 불변."""
import dataclasses

import pytest

import Core.ai.llm_handler as llm_handler
import Core.runtime.server_config as server_config
from Core.ai.providers import base, registry
from Core.ai.providers.llama_local import CAPS as LOCAL_CAPS


@pytest.fixture(autouse=True)
def _restore(monkeypatch):
    snap = server_config.snapshot()
    registry.reset()
    monkeypatch.setattr(server_config.LLM, "LLM_CHAT_FORMAT", "페르소나")
    monkeypatch.setattr(server_config.LLM, "LLM_USER_NAME", "멜리사")
    monkeypatch.setattr(server_config.LLM, "LLM_CHARACTER_NAME", "루시아")
    yield
    server_config._apply(snap)
    registry.reset()


OWN = dataclasses.replace(LOCAL_CAPS, grammar=False, id_slot=False, lora_toggle=False, special_stop=False,
                          count_tokens=False, serialize=False, warmup=False, gate_on_health=False,
                          requires_done=False, local_tokenizer=False, http_retry=False, own_transport=True)


class Spy(base.LlmProvider):
    name = "spy"
    capabilities = OWN

    def __init__(self):
        self.completes, self.streams = [], []

    def chat_url(self): return "http://unused"
    def model_name(self): return "spy-model"
    def context_tokens(self): return 8000
    def transform_payload(self, payload, purpose):
        return {**payload, "_purpose": purpose}
    def health(self): return {"status": "ok"}

    def complete(self, payload, purpose, cancel=None):
        self.completes.append((payload, purpose))
        return {"choices": [{"message": {"role": "assistant", "content": "완료"}, "finish_reason": "stop"}],
                "usage": {"prompt_tokens": 3, "completion_tokens": 1}}

    def stream(self, payload, purpose, cancel=None):
        self.streams.append((payload, purpose))
        yield {"content": "안"}
        yield {"tool_calls": [{"index": 0, "id": "c1", "type": "function", "function": {"name": "set_volume", "arguments": ""}}]}
        yield {"tool_calls": [{"index": 0, "function": {"arguments": '{"level":30}'}}]}
        yield {"finish_reason": "tool_calls", "usage": {"prompt_tokens": 5, "completion_tokens": 2}}


def _use(monkeypatch, spy):
    monkeypatch.setattr(registry, "active", lambda: spy)


def test_complete_is_delegated_with_purpose(monkeypatch):
    spy = Spy(); _use(monkeypatch, spy)
    out = llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    assert out == "완료"
    payload, purpose = spy.completes[0]
    assert purpose == "notification" and "_purpose" not in payload     # 전송 직전에 뺀다
    assert payload["messages"] and "max_tokens" in payload


def test_stream_is_delegated_and_finish_recorded(monkeypatch):
    spy = Spy(); _use(monkeypatch, spy)
    events = list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "볼륨"}], tools=[{"type": "function", "function": {"name": "set_volume", "parameters": {}}}]))
    assert ("content", "안") in events
    msg = [e for e in events if e[0] == "message"][0][1]
    assert msg["tool_calls"][0]["function"] == {"name": "set_volume", "arguments": '{"level":30}'}
    assert spy.streams[0][1] == "jarvis"


def test_cancellable_path_uses_stream_and_finish(monkeypatch):
    import threading
    spy = Spy(); _use(monkeypatch, spy)
    out = llm_handler.generate_llm_response("화면", [], llm_handler.InputTypeValue.OBSERVE, "중립", cancel=threading.Event())
    assert out == "안"                           # 취소 가능 경로는 스트림을 모아 비스트리밍 모양으로


def test_switch_transport_signal_recalls_once(monkeypatch):
    class Switching(Spy):
        def __init__(self):
            super().__init__(); self.capabilities = dataclasses.replace(OWN, own_transport=False); self.switched = False
        def transform_payload(self, payload, purpose): return {**payload, "_purpose": purpose}
        def retry_payload(self, err, payload):
            self.capabilities = OWN; self.switched = True
            raise base.LLMSwitchTransport()
    sw = Switching(); _use(monkeypatch, sw)

    class R:
        status_code = 400; text = '{"error":{"message":"use /v1/responses"}}'; content = text.encode()
        def close(self): pass
        def raise_for_status(self): raise llm_handler.requests.HTTPError("400", response=self)
    monkeypatch.setattr(llm_handler.requests, "post", lambda url, **kw: R())
    out = llm_handler.generate_llm_response("x", [], llm_handler.InputTypeValue.NOTIFICATION, "중립")
    assert out == "완료" and sw.switched and len(sw.completes) == 1


def test_local_mode_untouched(monkeypatch):
    seen = {}
    def fake_call(payload): seen["p"] = payload; return {"choices": [{"message": {"content": "ok"}}]}
    monkeypatch.setattr(llm_handler, "_call_llama_server", fake_call)
    llm_handler.generate_llm_response("안녕", [], llm_handler.InputTypeValue.CHAT, "중립")
    assert "_purpose" not in seen["p"] and "id_slot" in seen["p"]
```

`tests/ai/test_llm_handler_api_mode.py`의 `test_tools_unsupported_model_raises_clear_message`를 다음으로 교체(gpt-6은 이제 전환):
```python
def test_tools_unsupported_switches_to_responses(monkeypatch):
    """gpt-6-astra: none마저 거부 → 인스턴스가 Responses 전송으로 전환하고 같은 요청을 own_transport로 재호출."""
    _api_mode(monkeypatch)
    calls = _patch_post(monkeypatch, [_Bad400(), _Bad400ToolsNeedResponses(), _Bad400EffortNoneRejected()])
    p = registry.active()
    done = []
    monkeypatch.setattr(type(p), "stream", lambda self, payload, purpose, cancel=None: (done.append(purpose) or iter([{"content": "hi"}, {"finish_reason": "stop"}])), raising=False)
    events = list(llm_handler.stream_jarvis_turn([{"role": "user", "content": "안녕"}], _TOOLS))
    assert ("content", "hi") in events and len(calls) == 3
    assert p.capabilities.own_transport is True and done == ["jarvis"]
    assert p._use_responses is True
```

- [ ] **Step 2: 실패 확인** → AttributeError/ImportError

- [ ] **Step 3: llm_handler.py**

`_call_llama_server` 교체:
```python
def _call_llama_server(payload: dict) -> dict:
    p = _provider()
    if p.capabilities.own_transport:
        body = dict(payload)
        purpose = body.pop("_purpose", "chat")
        data = p.complete(body, purpose, None)
        _log_usage(data)
        return data
    data = _post_checked(payload, stream=False).json()
    if not p.capabilities.count_tokens:
        _log_usage(data)                 # API 모드만 — 로컬은 매 응답에 usage가 실려 로그가 넘친다
    return data
```
`_stream_llm_sse_deltas` 본문 맨 앞(`saw_finish = False` 앞)에:
```python
    p = _provider()
    if p.capabilities.own_transport:
        body = dict(payload)
        purpose = body.pop("_purpose", "chat")
        for delta in p.stream(body, purpose, cancel):
            if cancel is not None and cancel.is_set():
                return
            if "finish_reason" in delta and not delta.get("content") and not delta.get("tool_calls"):
                if meta is not None:
                    meta["finish_reason"] = delta["finish_reason"]
                    meta["finished_normally"] = True
                if delta.get("usage"):
                    _log_usage({"usage": delta["usage"]})
                continue
            yield delta
        if meta is not None:
            meta.setdefault("finished_normally", True)
        return
```
`_execute_llm_request` 재시도 루프의 `except requests.HTTPError as e:` 블록 안에서 `retry = _provider().retry_payload(e, attempt)`를 다음으로:
```python
                    try:
                        retry = _provider().retry_payload(e, attempt)
                    except LLMSwitchTransport:
                        print("🔀 이 모델은 Responses API로 전환합니다(도구 호출) — 같은 요청을 다시 보냅니다")
                        attempt = payload            # 변환 전 내부 페이로드로 되돌린다(own_transport가 자기 와이어로 변환)
                        continue
                    if retry is None:
                        raise
                    attempt = retry
```
`_stream_llm_sse_deltas_with_retry`의 `except requests.HTTPError as e:` 블록도 같은 구조로(`attempt = payload; gen = _stream_llm_sse_deltas(attempt, cancel=cancel); continue`). 상단에 `from Core.ai.providers.base import LLMSwitchTransport`는 **함수 안 지연 import**로 둔다(모듈 톱레벨 providers import 금지 규칙).

**주의**: `payload`(변환 전)가 own_transport 경로에 들어가려면 `_purpose`가 있어야 한다. 전환 후 `_prepare_llm_payload`를 다시 부르지 않으므로, `_execute_llm_request`/스트림 함수들이 갖고 있는 `payload`는 이미 `transform_payload`를 거친 것이다 → OpenAI 어댑터의 transform은 `_purpose`를 넣지 않는다. 해결: `OpenAICompatProvider.transform_payload`가 항상 `out["_purpose"] = purpose`를 넣고 `_post_checked`가 전송 직전 `body = {k: v for k, v in payload.items() if k != "_purpose"}`로 뺀다(기존 테스트가 `set(p) == ...`로 키 집합을 검사하는 곳이 있으면 `_purpose`를 제외하고 비교하도록 그 테스트 1곳만 수정 — `test_api_mode_chat_payload_has_no_local_fields`는 특정 키 부재만 본다). `_post_checked`의 kwargs `json`에서 `_purpose`가 빠져야 한다 — `test_post_checked_*` kwargs 검사 테스트가 `json`을 비교하면 `_purpose` 제거 뒤 값과 비교되므로 그대로 통과한다.

- [ ] **Step 4: openai_compat.py — 자동 전환**
  - `__init__`에 `self._use_responses = False`, `self._responses = None`.
  - `_unsupported_model(...)`을 부르던 두 곳을 `self._switch_to_responses(info)`로 교체:
```python
    def _switch_to_responses(self, info: dict):
        """chat/completions가 도구 호출을 거부(none마저 unsupported_value) — 이 인스턴스는 Responses 전송으로 넘어간다."""
        import dataclasses
        from Core.ai.providers.base import LLMSwitchTransport
        from Core.ai.providers.openai_responses import OpenAIResponsesProvider
        self._use_responses = True
        self._responses = OpenAIResponsesProvider(preset=self.preset, base_url=self.base_url, model=self.model,
                                                  context_tokens=self._context_tokens)
        self.capabilities = dataclasses.replace(self.capabilities, own_transport=True)
        print(f"🔀 {self.model}: /v1/chat/completions가 도구 호출을 거부 — Responses API로 전환 (API 응답: {info.get('message','')[:120]})")
        raise LLMSwitchTransport()

    def complete(self, payload, purpose, cancel=None):
        return self._responses.complete(payload, purpose, cancel)

    def stream(self, payload, purpose, cancel=None):
        return self._responses.stream(payload, purpose, cancel)
```
  - `transform_payload` 끝에 `out["_purpose"] = purpose` 추가(own_transport 전환 뒤 `_call_llama_server`가 뺀다). `_post_checked`에서 제거(위 Step 3).
  - Task 4 전까지 `openai_responses` 모듈이 없으므로 이 태스크의 새 테스트 `test_tools_unsupported_switches_to_responses`는 `type(p).stream`을 패치하고 `_responses` 생성이 ImportError가 나지 않도록 **`_switch_to_responses`에서 import를 `try/except ImportError: self._responses = None`로 감싼다**(Task 4 끝에서 try 제거). `test_switch_transport_signal_recalls_once`는 Spy라 무관.

- [ ] **Step 5: 통과 확인** — `venv\Scripts\python.exe -m pytest tests/ai -q` 전부 PASS; 전체 스위트 녹색(로컬 골든 불변 확인).
- [ ] **Step 6: 커밋**
```bash
git add Core/ai/llm_handler.py Core/ai/providers/openai_compat.py tests/ai/test_llm_handler_own_transport.py tests/ai/test_llm_handler_api_mode.py
git commit -m "feat(llm): own_transport 위임(complete/stream·_purpose)·전환 신호 재호출 + OpenAI 어댑터의 Responses 자동 전환"
```

---

### Task 4: OpenAI Responses 어댑터

**Files:**
- Create: `Core/ai/providers/openai_responses.py`
- Modify: `Core/ai/providers/openai_compat.py`(Step 4의 try/except ImportError 제거), `tests/ai/test_providers_presets.py`(skip 제거 — anthropic 분기는 Task 5까지 ImportError이므로 그 assert만 Task 5로 미룸)
- Test: `tests/ai/test_openai_responses.py`

- [ ] **Step 1: 실패하는 테스트**
```python
# tests/ai/test_openai_responses.py
"""OpenAI Responses 어댑터(스펙 2차 §3) — 요청 변환·응답 변환·스트리밍·왕복 표·구조화 출력 사다리·401."""
import json

import pytest
import requests

import Core.runtime.server_config as server_config
from Core.ai.providers import base
from Core.ai.providers.openai_responses import OpenAIResponsesProvider, to_input_items, to_tools


@pytest.fixture(autouse=True)
def _key(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")


def _p():
    return OpenAIResponsesProvider(preset="openai_responses", base_url="", model="gpt-6-astra", context_tokens=32000)


TOOLS = [{"type": "function", "function": {"name": "set_volume", "description": "볼륨", "parameters": {"type": "object", "properties": {"level": {"type": "integer"}}}}}]


def test_to_input_items_basic_roles_and_images():
    msgs = [{"role": "system", "content": "S1"}, {"role": "system", "content": "S2"},
            {"role": "user", "content": [{"type": "image_url", "image_url": {"url": "data:image/jpeg;base64,AAA"}}, {"type": "text", "text": "뭐야"}]},
            {"role": "assistant", "content": "답"},
            {"role": "user", "content": "다음"}]
    instructions, items = to_input_items(msgs, replay=None)
    assert instructions == "S1\n\nS2"
    assert items[0] == {"role": "user", "content": [{"type": "input_image", "image_url": "data:image/jpeg;base64,AAA"}, {"type": "input_text", "text": "뭐야"}]}
    assert items[1] == {"role": "assistant", "content": [{"type": "output_text", "text": "답"}]}
    assert items[2] == {"role": "user", "content": [{"type": "input_text", "text": "다음"}]}


def test_to_input_items_tool_calls_and_results_and_replay():
    from Core.ai.providers.replay_store import ReplayStore
    replay = ReplayStore()
    msgs = [{"role": "user", "content": "볼륨"},
            {"role": "assistant", "content": "", "tool_calls": [{"id": "call_1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]},
            {"role": "tool", "tool_call_id": "call_1", "content": '{"ok":true}'}]
    _, items = to_input_items(msgs, replay=replay)
    assert items[1] == {"type": "function_call", "call_id": "call_1", "name": "set_volume", "arguments": '{"level":30}'}
    assert items[2] == {"type": "function_call_output", "call_id": "call_1", "output": '{"ok":true}'}
    original = [{"type": "reasoning", "id": "rs_1", "encrypted_content": "xyz", "summary": []},
                {"type": "function_call", "call_id": "call_1", "name": "set_volume", "arguments": '{"level":30}', "id": "fc_1"}]
    replay.remember(["call_1"], original)
    _, items = to_input_items(msgs, replay=replay)
    assert items[1:3] == original                          # 원본(reasoning 포함)이 재구성을 대체
    assert items[3]["type"] == "function_call_output"


def test_to_tools_flat_format():
    assert to_tools(TOOLS) == [{"type": "function", "name": "set_volume", "description": "볼륨",
                                "parameters": {"type": "object", "properties": {"level": {"type": "integer"}}}}]


def test_build_request_fields():
    p = _p()
    body = p._build_request({"messages": [{"role": "user", "content": "hi"}], "tools": TOOLS, "max_tokens": 5000,
                             "temperature": 0.8, "top_p": 0.9, "json_schema": None, "stream": True}, "jarvis")
    assert body["model"] == "gpt-6-astra" and body["max_output_tokens"] == 1024      # API_MAX_TOKENS[jarvis]
    assert body["store"] is False and body["include"] == ["reasoning.encrypted_content"]
    assert body["tools"][0]["name"] == "set_volume" and body["tool_choice"] == "auto"
    assert body["stream"] is True and "temperature" not in body and "top_p" not in body and "reasoning" not in body
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    body = p._build_request({"messages": [{"role": "user", "content": "hi"}], "json_schema": schema, "stream": False}, "observe")
    assert body["text"] == {"format": {"type": "json_schema", "name": "observe", "schema": schema, "strict": True}}
    assert body["max_output_tokens"] == 512


class _Resp:
    def __init__(self, code, payload=None, text=""):
        self.status_code = code; self._payload = payload; self.text = text or (json.dumps(payload) if payload is not None else "")
        self.content = self.text.encode()
    def json(self): return self._payload
    def close(self): pass
    def raise_for_status(self):
        if self.status_code >= 400: raise requests.HTTPError(str(self.status_code), response=self)


def test_complete_converts_output_and_remembers_reasoning(monkeypatch):
    p = _p()
    out = {"id": "resp_1", "status": "completed", "usage": {"input_tokens": 10, "output_tokens": 4},
           "output": [{"type": "reasoning", "id": "rs_1", "encrypted_content": "enc", "summary": []},
                      {"type": "message", "role": "assistant", "content": [{"type": "output_text", "text": "볼륨을 "}, {"type": "output_text", "text": "맞출게"}]},
                      {"type": "function_call", "id": "fc_1", "call_id": "call_9", "name": "set_volume", "arguments": '{"level":30}'}]}
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(200, out))
    r = p.complete({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 100}, "jarvis")
    msg = r["choices"][0]["message"]
    assert msg["content"] == "볼륨을 맞출게"
    assert msg["tool_calls"] == [{"id": "call_9", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]
    assert r["choices"][0]["finish_reason"] == "tool_calls" and r["usage"] == {"prompt_tokens": 10, "completion_tokens": 4}
    assert p._replay.lookup(["call_9"]) == out["output"]


def test_complete_incomplete_max_tokens_and_401(monkeypatch):
    p = _p()
    out = {"status": "incomplete", "incomplete_details": {"reason": "max_output_tokens"}, "output": [{"type": "message", "content": [{"type": "output_text", "text": "잘림"}]}], "usage": {}}
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(200, out))
    r = p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert r["choices"][0]["finish_reason"] == "length" and r["choices"][0]["message"]["content"] == "잘림"
    monkeypatch.setattr(requests, "post", lambda url, **kw: _Resp(401, {"error": {"message": "bad key"}}))
    with pytest.raises(base.LLMUnauthorized):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


def test_complete_schema_ladder_on_400(monkeypatch):
    p = _p()
    seq = [_Resp(400, {"error": {"param": "text.format", "message": "Invalid schema for response format"}}),
           _Resp(200, {"status": "completed", "output": [{"type": "message", "content": [{"type": "output_text", "text": '{"a":1}'}]}], "usage": {}})]
    bodies = []
    def post(url, **kw): bodies.append(kw["json"]); return seq.pop(0)
    monkeypatch.setattr(requests, "post", post)
    r = p.complete({"messages": [{"role": "system", "content": "s"}, {"role": "user", "content": "x"}], "json_schema": {"type": "object", "properties": {"a": {}}}, "max_tokens": 5}, "memory")
    assert r["choices"][0]["message"]["content"] == '{"a":1}'
    assert "text" not in bodies[1] and "JSON 객체만" in bodies[1]["instructions"]
    assert p._format_unsupported is True


def _sse(events):
    lines = []
    for name, data in events:
        lines.append(f"event: {name}\ndata: {json.dumps(data)}\n\n")
    return "".join(lines).encode()


class _StreamResp:
    status_code = 200
    def __init__(self, raw): self._raw = raw
    def __enter__(self): return self
    def __exit__(self, *a): return False
    def raise_for_status(self): pass
    def close(self): pass
    def iter_content(self, chunk_size=None):
        for i in range(0, len(self._raw), 40):
            yield self._raw[i:i + 40]


def test_stream_events_to_deltas(monkeypatch):
    p = _p()
    final = {"id": "resp_2", "status": "completed", "usage": {"input_tokens": 7, "output_tokens": 3},
             "output": [{"type": "reasoning", "id": "rs_2", "encrypted_content": "e", "summary": []},
                        {"type": "function_call", "id": "fc_2", "call_id": "call_2", "name": "set_volume", "arguments": '{"level":30}'}]}
    raw = _sse([("response.created", {"response": {"id": "resp_2"}}),
                ("response.output_text.delta", {"delta": "안"}),
                ("response.output_text.delta", {"delta": "녕"}),
                ("response.output_item.added", {"output_index": 1, "item": {"type": "function_call", "id": "fc_2", "call_id": "call_2", "name": "set_volume", "arguments": ""}}),
                ("response.function_call_arguments.delta", {"output_index": 1, "delta": '{"level"'}),
                ("response.function_call_arguments.delta", {"output_index": 1, "delta": ':30}'}),
                ("response.completed", {"response": final})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    deltas = list(p.stream({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 50, "stream": True}, "jarvis"))
    assert deltas[0] == {"content": "안"} and deltas[1] == {"content": "녕"}
    assert deltas[2] == {"tool_calls": [{"index": 0, "id": "call_2", "type": "function", "function": {"name": "set_volume", "arguments": ""}}]}
    assert deltas[3] == {"tool_calls": [{"index": 0, "function": {"arguments": '{"level"'}}]}
    assert deltas[-1] == {"finish_reason": "tool_calls", "usage": {"prompt_tokens": 7, "completion_tokens": 3}}
    assert p._replay.lookup(["call_2"]) == final["output"]


def test_stream_cancel_stops_quietly(monkeypatch):
    import threading
    p = _p()
    raw = _sse([("response.output_text.delta", {"delta": "a"}), ("response.output_text.delta", {"delta": "b"}),
                ("response.completed", {"response": {"status": "completed", "output": [], "usage": {}}})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    ev = threading.Event()
    got = []
    for d in p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat", cancel=ev):
        got.append(d); ev.set()
    assert got == [{"content": "a"}]


def test_stream_error_event_raises(monkeypatch):
    p = _p()
    raw = _sse([("response.failed", {"response": {"status": "failed", "error": {"message": "boom"}}})])
    monkeypatch.setattr(requests, "post", lambda url, **kw: _StreamResp(raw))
    with pytest.raises(RuntimeError, match="boom"):
        list(p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat"))
```

- [ ] **Step 2: 실패 확인** → ModuleNotFoundError

- [ ] **Step 3: 구현** — `Core/ai/providers/openai_responses.py`
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/openai_responses.py
# OpenAI Responses API 어댑터(스펙 2차 §3) — gpt-6 계열은 /v1/chat/completions에서 도구 호출을 받지 않는다
# (2026-09-10 실측). 인증·헬스·모델 목록·재시도 정책은 OpenAICompatProvider를 상속하고 전송(own_transport)만
# 여기서 맡는다. 내부(OpenAI chat 모양) 페이로드 → Responses 요청, Responses 응답/이벤트 → OpenAI 모양.
# reasoning 항목은 다음 요청에 되돌려야 하므로(store:false) ReplayStore에 툴콜 id로 기억한다.
# ──────────────────────────────────────────────────────────────────────────────
import dataclasses
import json
import time
from typing import Any, Iterator, List, Optional, Tuple

import requests

from Core.ai.providers.base import LLMUnauthorized
from Core.ai.providers.openai_compat import (API_MAX_TOKENS, CAPS as CHAT_CAPS, OpenAICompatProvider,
                                             _append_system_instruction, _parse_error, _schema_instruction,
                                             _SCHEMA_NAMES, PURPOSE_CHAT)
from Core.ai.providers.replay_store import ReplayStore

CAPS = dataclasses.replace(CHAT_CAPS, own_transport=True)
_TIMEOUT = (10, 60)
_RETRY_DELAYS = (1.0, 3.0)


def _data_url_from_part(part: dict) -> str:
    return str((part.get("image_url") or {}).get("url") or "")


def to_input_items(messages: list, replay: Optional[ReplayStore]) -> Tuple[str, list]:
    """내부 messages → (instructions, input 항목 배열). system은 합쳐 instructions로, assistant.tool_calls는
    왕복 표의 원본이 있으면 그것으로(reasoning 포함), role:tool은 function_call_output으로."""
    systems: List[str] = []
    items: list = []
    for m in messages:
        role = m.get("role")
        content = m.get("content")
        if role == "system":
            if isinstance(content, str) and content:
                systems.append(content)
            continue
        if role == "user":
            parts = []
            if isinstance(content, list):
                for part in content:
                    if part.get("type") == "image_url":
                        parts.append({"type": "input_image", "image_url": _data_url_from_part(part)})
                    elif part.get("type") == "text":
                        parts.append({"type": "input_text", "text": part.get("text", "")})
            else:
                parts.append({"type": "input_text", "text": content or ""})
            items.append({"role": "user", "content": parts})
            continue
        if role == "assistant":
            tool_calls = m.get("tool_calls") or []
            if isinstance(content, str) and content:
                items.append({"role": "assistant", "content": [{"type": "output_text", "text": content}]})
            if tool_calls:
                original = replay.lookup([tc.get("id") for tc in tool_calls]) if replay is not None else None
                if original:
                    items.extend(original)
                else:
                    for tc in tool_calls:
                        fn = tc.get("function") or {}
                        args = fn.get("arguments")
                        items.append({"type": "function_call", "call_id": str(tc.get("id") or ""),
                                      "name": fn.get("name", ""),
                                      "arguments": args if isinstance(args, str) else json.dumps(args or {}, ensure_ascii=False)})
            continue
        if role == "tool":
            items.append({"type": "function_call_output", "call_id": str(m.get("tool_call_id") or ""),
                          "output": content if isinstance(content, str) else json.dumps(content, ensure_ascii=False)})
    return "\n\n".join(systems), items


def to_tools(tools: Optional[list]) -> list:
    out = []
    for t in tools or []:
        fn = t.get("function") or {}
        out.append({"type": "function", "name": fn.get("name", ""), "description": fn.get("description", ""),
                    "parameters": fn.get("parameters") or {"type": "object", "properties": {}}})
    return out


def _output_to_message(output: list) -> Tuple[str, list]:
    texts, tool_calls = [], []
    for item in output or []:
        t = item.get("type")
        if t == "message":
            for part in item.get("content") or []:
                if part.get("type") == "output_text":
                    texts.append(part.get("text", ""))
        elif t == "function_call":
            tool_calls.append({"id": str(item.get("call_id") or ""), "type": "function",
                               "function": {"name": item.get("name", ""), "arguments": item.get("arguments") or "{}"}})
    return "".join(texts), tool_calls


def _finish_reason(resp: dict, has_tools: bool) -> str:
    if resp.get("status") == "incomplete":
        reason = (resp.get("incomplete_details") or {}).get("reason", "")
        return "length" if "max_output_tokens" in reason else "stop"
    return "tool_calls" if has_tools else "stop"


def _usage(resp: dict) -> Optional[dict]:
    u = resp.get("usage") or {}
    if not u:
        return None
    return {"prompt_tokens": u.get("input_tokens"), "completion_tokens": u.get("output_tokens")}


class OpenAIResponsesProvider(OpenAICompatProvider):
    name = "openai_responses"

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        super().__init__(preset=preset, base_url=base_url, model=model, context_tokens=context_tokens)
        self.capabilities = CAPS
        self._replay = ReplayStore()
        self._format_unsupported = False

    def responses_url(self) -> str:
        return self.base_url + "/responses"

    # ── 요청 ────────────────────────────────────────────────────────────────
    def _build_request(self, payload: dict, purpose: str) -> dict:
        instructions, items = to_input_items(payload.get("messages") or [], self._replay)
        schema = payload.get("json_schema")
        if schema and self._format_unsupported:
            instructions = (instructions + "\n\n" if instructions else "") + _schema_instruction(schema)
        cap = API_MAX_TOKENS.get(purpose, API_MAX_TOKENS[PURPOSE_CHAT])
        body = {"model": self.model, "instructions": instructions, "input": items,
                "max_output_tokens": min(int(payload.get("max_tokens") or cap), cap),
                "store": False, "include": ["reasoning.encrypted_content"]}
        if payload.get("tools"):
            body["tools"] = to_tools(payload["tools"])
            body["tool_choice"] = "auto"
        if schema and not self._format_unsupported:
            body["text"] = {"format": {"type": "json_schema", "name": _SCHEMA_NAMES.get(purpose, "output"),
                                       "schema": schema, "strict": True}}
        if payload.get("stream"):
            body["stream"] = True
        return body

    def _post(self, body: dict, stream: bool, cancel=None):
        if not self.headers():
            raise LLMUnauthorized("API 키 미설정 — LLM 탭에서 입력하세요")
        last = None
        for i in range(len(_RETRY_DELAYS) + 1):
            try:
                resp = requests.post(self.responses_url(), json=body, headers=self.headers(), timeout=_TIMEOUT, stream=stream)
            except (requests.ConnectionError, requests.Timeout) as e:
                last = e
                if i < len(_RETRY_DELAYS):
                    time.sleep(_RETRY_DELAYS[i]); continue
                raise
            code = getattr(resp, "status_code", 200)
            if code in (401, 403):
                resp.close()
                raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP {code}) — LLM 탭에서 API 키를 확인하세요")
            if (code == 429 or code >= 500) and i < len(_RETRY_DELAYS):
                resp.close(); time.sleep(_RETRY_DELAYS[i]); continue
            try:
                resp.raise_for_status()
            except requests.HTTPError:
                try:
                    resp.content
                except Exception:
                    pass
                resp.close()
                raise
            return resp
        raise last or RuntimeError("unreachable")

    def _send_with_format_fallback(self, payload: dict, purpose: str, stream: bool, cancel=None):
        body = self._build_request(payload, purpose)
        try:
            return self._post(body, stream, cancel)
        except requests.HTTPError as e:
            info = _parse_error(e)
            if "text" in body and getattr(e.response, "status_code", None) == 400 and (
                    info["param"].startswith("text") or "schema" in info["message"].lower() or "format" in info["message"].lower()):
                self._format_unsupported = True
                print("⚠️ Responses API가 text.format(json_schema)을 거부 — 프롬프트 지시로 재시도(이후 요청도 동일)")
                return self._post(self._build_request(payload, purpose), stream, cancel)
            raise

    # ── own_transport ────────────────────────────────────────────────────────
    def complete(self, payload: dict, purpose: str, cancel=None) -> dict:
        body_payload = dict(payload); body_payload["stream"] = False
        resp = self._send_with_format_fallback(body_payload, purpose, stream=False, cancel=cancel)
        data = resp.json()
        content, tool_calls = _output_to_message(data.get("output") or [])
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], data.get("output"))
        message = {"role": "assistant", "content": content}
        if tool_calls:
            message["tool_calls"] = tool_calls
        out = {"choices": [{"message": message, "finish_reason": _finish_reason(data, bool(tool_calls))}]}
        if _usage(data):
            out["usage"] = _usage(data)
        return out

    def stream(self, payload: dict, purpose: str, cancel=None) -> Iterator[dict]:
        body_payload = dict(payload); body_payload["stream"] = True
        resp = self._send_with_format_fallback(body_payload, purpose, stream=True, cancel=cancel)
        index_by_item: dict = {}      # output_index → tool_calls index
        final: Optional[dict] = None
        with resp:
            buf = b""
            event_name = ""
            for chunk in resp.iter_content(chunk_size=None):
                if cancel is not None and cancel.is_set():
                    return
                buf += chunk
                while b"\n" in buf:
                    raw, buf = buf.split(b"\n", 1)
                    line = raw.decode("utf-8", errors="replace").rstrip("\r")
                    if line.startswith("event:"):
                        event_name = line[6:].strip(); continue
                    if not line.startswith("data:"):
                        continue
                    try:
                        data = json.loads(line[5:].strip())
                    except json.JSONDecodeError:
                        continue
                    name = event_name or data.get("type", "")
                    if name == "response.output_text.delta":
                        yield {"content": data.get("delta", "")}
                    elif name == "response.output_item.added" and (data.get("item") or {}).get("type") == "function_call":
                        item = data["item"]
                        idx = len(index_by_item)
                        index_by_item[data.get("output_index")] = idx
                        yield {"tool_calls": [{"index": idx, "id": str(item.get("call_id") or ""), "type": "function",
                                               "function": {"name": item.get("name", ""), "arguments": item.get("arguments") or ""}}]}
                    elif name == "response.function_call_arguments.delta":
                        idx = index_by_item.get(data.get("output_index"), 0)
                        yield {"tool_calls": [{"index": idx, "function": {"arguments": data.get("delta", "")}}]}
                    elif name == "response.completed":
                        final = data.get("response") or {}
                    elif name in ("response.failed", "response.incomplete", "error"):
                        r = data.get("response") or data
                        if name == "response.incomplete":
                            final = r
                        else:
                            msg = ((r.get("error") or {}).get("message")) or "Responses 스트림 오류"
                            raise RuntimeError(f"Responses API 오류: {msg}")
                    if cancel is not None and cancel.is_set():
                        return
        if final is None:
            raise RuntimeError("Responses 스트림이 response.completed 없이 끊겼습니다")
        _, tool_calls = _output_to_message(final.get("output") or [])
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], final.get("output"))
        done = {"finish_reason": _finish_reason(final, bool(tool_calls))}
        if _usage(final):
            done["usage"] = _usage(final)
        yield done
```
(`_SCHEMA_NAMES`·`PURPOSE_CHAT`이 `openai_compat`에서 import 가능한지 확인 — 없으면 `from Core.ai.providers.base import PURPOSE_CHAT`로.)

- [ ] **Step 4: openai_compat.py**의 `_switch_to_responses` try/except ImportError 제거; `tests/ai/test_providers_presets.py`의 skip을 떼되 anthropic 분기 3줄은 `pytest.importorskip("anthropic")` 대신 **Task 5까지 주석 처리하지 말고** 별 테스트 `test_registry_dispatches_anthropic`로 분리해 `@pytest.mark.skip(reason="Task 5")` 표시.

- [ ] **Step 5: 실서버 이벤트 이름 1회 확인(개발자, 사용자 키·소액)** — 스크래치 스크립트로 gpt-6-astra에 `stream:true` 최소 요청을 보내 `event:` 이름이 위와 같은지 확인하고, 다르면 어댑터와 픽스처를 실측값으로 고친다. 결과를 커밋 메시지에 한 줄 기록.

- [ ] **Step 6: 통과 확인** — `venv\Scripts\python.exe -m pytest tests/ai -q` 전부 PASS; 전체 녹색.
- [ ] **Step 7: 커밋**
```bash
git add Core/ai/providers/openai_responses.py Core/ai/providers/openai_compat.py tests/ai/test_openai_responses.py tests/ai/test_providers_presets.py
git commit -m "feat(providers): OpenAI Responses API 어댑터 — input/function_call 변환·reasoning 왕복·SSE 이벤트→델타·text.format 사다리 + chat 어댑터 자동 전환 연결"
```

---

### Task 5: Anthropic 어댑터

**Files:**
- Create: `Core/ai/providers/anthropic_native.py`
- Modify: `requirements.txt`(`anthropic` 추가), `Core/manager/routes/llm_api.py`(Task 1의 ImportError 폴백 제거), `tests/ai/test_providers_presets.py`(skip 제거)
- Test: `tests/ai/test_anthropic_native.py`

- [ ] **Step 0: 의존성** — `venv\Scripts\python.exe -m pip install anthropic` 후 `pip show anthropic`의 버전을 `requirements.txt`에 `anthropic==<버전>`으로 추가(기존 핀 스타일). 메인 서버가 `.conda\envs\projectLucia`로 돌면 그쪽에도 같은 명령(`C:\Users\USERNAME\.conda\envs\projectLucia\python.exe -m pip install anthropic==<버전>`).

- [ ] **Step 1: 실패하는 테스트**
```python
# tests/ai/test_anthropic_native.py
"""Anthropic 어댑터(스펙 2차 §4) — 가짜 SDK 클라이언트로 변환·역변환·effort/format 사다리·refusal·스트리밍·취소·헬스."""
import json
from types import SimpleNamespace as NS

import pytest
import requests

import Core.runtime.server_config as server_config
from Core.ai.providers import base
from Core.ai.providers.anthropic_native import (AnthropicProvider, EFFORT_BY_PURPOSE, to_anthropic_messages,
                                                to_anthropic_tools)


@pytest.fixture(autouse=True)
def _key(monkeypatch):
    from Core.runtime import secrets
    monkeypatch.setattr(secrets, "get_api_key", lambda preset: "k")
    monkeypatch.setattr(server_config.LLM, "TEMPERATURE", "1.3")


def _p(client=None):
    p = AnthropicProvider(preset="anthropic", base_url="", model="claude-haiku-4-5", context_tokens=32000)
    if client is not None:
        p._client = lambda: client
    return p


TOOLS = [{"type": "function", "function": {"name": "set_volume", "description": "볼륨", "parameters": {"type": "object", "properties": {"level": {"type": "integer"}}, "required": ["level"]}}}]


def test_messages_conversion_system_images_and_tool_results():
    msgs = [{"role": "system", "content": "S1"}, {"role": "system", "content": "S2"},
            {"role": "user", "content": [{"type": "image_url", "image_url": {"url": "data:image/jpeg;base64,QUJD"}}, {"type": "text", "text": "뭐야"}]},
            {"role": "assistant", "content": "", "tool_calls": [{"id": "t1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}},
                                                                 {"id": "t2", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":40}'}}]},
            {"role": "tool", "tool_call_id": "t1", "content": '{"ok":true}'},
            {"role": "tool", "tool_call_id": "t2", "content": '{"ok":false}'},
            {"role": "user", "content": "고마워"}]
    system, out = to_anthropic_messages(msgs, replay=None)
    assert system == "S1\n\nS2"
    assert out[0] == {"role": "user", "content": [{"type": "image", "source": {"type": "base64", "media_type": "image/jpeg", "data": "QUJD"}}, {"type": "text", "text": "뭐야"}]}
    assert out[1] == {"role": "assistant", "content": [{"type": "tool_use", "id": "t1", "name": "set_volume", "input": {"level": 30}},
                                                       {"type": "tool_use", "id": "t2", "name": "set_volume", "input": {"level": 40}}]}
    assert out[2] == {"role": "user", "content": [{"type": "tool_result", "tool_use_id": "t1", "content": '{"ok":true}'},
                                                  {"type": "tool_result", "tool_use_id": "t2", "content": '{"ok":false}'},
                                                  {"type": "text", "text": "고마워"}]}


def test_messages_conversion_uses_replay_blocks():
    from Core.ai.providers.replay_store import ReplayStore
    replay = ReplayStore()
    original = [{"type": "thinking", "thinking": "", "signature": "sig"}, {"type": "text", "text": "볼륨 맞출게"},
                {"type": "tool_use", "id": "t1", "name": "set_volume", "input": {"level": 30}}]
    replay.remember(["t1"], original)
    msgs = [{"role": "user", "content": "볼륨"},
            {"role": "assistant", "content": "볼륨 맞출게", "tool_calls": [{"id": "t1", "type": "function", "function": {"name": "set_volume", "arguments": '{"level":30}'}}]},
            {"role": "tool", "tool_call_id": "t1", "content": "ok"}]
    _, out = to_anthropic_messages(msgs, replay=replay)
    assert out[1] == {"role": "assistant", "content": original}


def test_tools_conversion_and_cache_control():
    out = to_anthropic_tools(TOOLS)
    assert out[-1] == {"name": "set_volume", "description": "볼륨", "input_schema": TOOLS[0]["function"]["parameters"],
                       "cache_control": {"type": "ephemeral"}}


def test_build_kwargs_effort_format_temperature():
    p = _p()
    kw = p._build_kwargs({"messages": [{"role": "system", "content": "S"}, {"role": "user", "content": "hi"}], "tools": TOOLS,
                          "max_tokens": 9000, "stream": True}, "jarvis")
    assert kw["model"] == "claude-haiku-4-5" and kw["max_tokens"] == 1024
    assert kw["system"] == [{"type": "text", "text": "S", "cache_control": {"type": "ephemeral"}}]
    assert kw["tool_choice"] == {"type": "auto"} and kw["tools"][0]["name"] == "set_volume"
    assert kw["output_config"] == {"effort": "medium"} and kw["temperature"] == 1.0     # 1.3 → 1.0 클램프
    assert "thinking" not in kw and "top_p" not in kw
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    kw = p._build_kwargs({"messages": [{"role": "user", "content": "x"}], "json_schema": schema, "temperature": 0.3}, "observe")
    assert kw["output_config"] == {"effort": "low", "format": {"type": "json_schema", "schema": schema}}
    assert kw["temperature"] == 0.3 and kw["max_tokens"] == 512
    assert EFFORT_BY_PURPOSE == {"jarvis": "medium"} or EFFORT_BY_PURPOSE.get("chat") == "low"


def _msg(content_blocks, stop_reason="end_turn", usage=None):
    blocks = [NS(**b) for b in content_blocks]
    for b, src in zip(blocks, content_blocks):
        b.model_dump = (lambda s=src: dict(s))
    u = NS(input_tokens=10, output_tokens=4, cache_read_input_tokens=0, cache_creation_input_tokens=0)
    if usage: [setattr(u, k, v) for k, v in usage.items()]
    return NS(content=blocks, stop_reason=stop_reason, usage=u)


class _FakeMessages:
    def __init__(self, responses): self.responses = list(responses); self.calls = []
    def create(self, **kw):
        self.calls.append(kw); r = self.responses.pop(0)
        if isinstance(r, Exception): raise r
        return r


def test_complete_converts_blocks_usage_and_remembers(monkeypatch):
    msgs = _FakeMessages([_msg([{"type": "thinking", "thinking": "", "signature": "s"}, {"type": "text", "text": "볼륨 "},
                                {"type": "text", "text": "맞출게"}, {"type": "tool_use", "id": "t9", "name": "set_volume", "input": {"level": 30}}],
                               stop_reason="tool_use", usage={"cache_read_input_tokens": 500})])
    p = _p(NS(messages=msgs))
    r = p.complete({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 100}, "jarvis")
    m = r["choices"][0]["message"]
    assert m["content"] == "볼륨 맞출게"
    assert m["tool_calls"] == [{"id": "t9", "type": "function", "function": {"name": "set_volume", "arguments": '{"level": 30}'}}]
    assert r["choices"][0]["finish_reason"] == "tool_calls"
    assert r["usage"] == {"prompt_tokens": 10, "completion_tokens": 4, "cache_read_input_tokens": 500}
    assert [b["type"] for b in p._replay.lookup(["t9"])] == ["thinking", "text", "text", "tool_use"]


def test_complete_refusal_and_max_tokens():
    p = _p(NS(messages=_FakeMessages([_msg([], stop_reason="refusal"), _msg([{"type": "text", "text": "잘림"}], stop_reason="max_tokens")])))
    r = p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert r["choices"][0]["finish_reason"] == "refusal" and "답할 수 없어요" in r["choices"][0]["message"]["content"]
    r = p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")
    assert r["choices"][0]["finish_reason"] == "length"


def _bad_request(param, message):
    import anthropic
    resp = requests.Response(); resp.status_code = 400
    body = {"type": "error", "error": {"type": "invalid_request_error", "message": message, "param": param}}
    resp._content = json.dumps(body).encode()
    return anthropic.BadRequestError(message, response=resp, body=body)


def test_effort_ladder_drops_effort_for_models_that_reject_it():
    msgs = _FakeMessages([_bad_request("output_config.effort", "effort is not supported for this model"),
                          _msg([{"type": "text", "text": "ok"}])])
    p = _p(NS(messages=msgs))
    assert p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")["choices"][0]["message"]["content"] == "ok"
    assert "effort" not in msgs.calls[1].get("output_config", {}) and p._effort_unsupported is True


def test_format_ladder_drops_format_and_adds_instruction():
    msgs = _FakeMessages([_bad_request("output_config.format", "format is not supported"),
                          _msg([{"type": "text", "text": '{"a":"1"}'}])])
    p = _p(NS(messages=msgs))
    schema = {"type": "object", "properties": {"a": {"type": "string"}}, "required": ["a"], "additionalProperties": False}
    r = p.complete({"messages": [{"role": "system", "content": "S"}, {"role": "user", "content": "x"}], "json_schema": schema, "max_tokens": 5}, "memory")
    assert r["choices"][0]["message"]["content"] == '{"a":"1"}'
    assert "format" not in msgs.calls[1]["output_config"] and "JSON 객체만" in msgs.calls[1]["system"][0]["text"]


def test_auth_error_maps_to_unauthorized():
    import anthropic
    resp = requests.Response(); resp.status_code = 401; resp._content = b'{"error":{"message":"invalid x-api-key"}}'
    msgs = _FakeMessages([anthropic.AuthenticationError("bad", response=resp, body=None)])
    p = _p(NS(messages=msgs))
    with pytest.raises(base.LLMUnauthorized):
        p.complete({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5}, "chat")


class _FakeStream:
    def __init__(self, events, final): self._events = events; self._final = final
    def __enter__(self): return self
    def __exit__(self, *a): return False
    def __iter__(self): return iter(self._events)
    def get_final_message(self): return self._final


def test_stream_events_to_deltas():
    events = [NS(type="message_start"),
              NS(type="content_block_start", index=0, content_block=NS(type="text")),
              NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="안")),
              NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="녕")),
              NS(type="content_block_start", index=1, content_block=NS(type="tool_use", id="t3", name="set_volume")),
              NS(type="content_block_delta", index=1, delta=NS(type="input_json_delta", partial_json='{"level"')),
              NS(type="content_block_delta", index=1, delta=NS(type="input_json_delta", partial_json=':30}')),
              NS(type="message_delta", delta=NS(stop_reason="tool_use"), usage=NS(output_tokens=3)),
              NS(type="message_stop")]
    final = _msg([{"type": "text", "text": "안녕"}, {"type": "tool_use", "id": "t3", "name": "set_volume", "input": {"level": 30}}], "tool_use")
    fake = NS(messages=NS(stream=lambda **kw: _FakeStream(events, final)))
    p = _p(fake)
    deltas = list(p.stream({"messages": [{"role": "user", "content": "볼륨"}], "tools": TOOLS, "max_tokens": 50, "stream": True}, "jarvis"))
    assert deltas[0] == {"content": "안"} and deltas[1] == {"content": "녕"}
    assert deltas[2] == {"tool_calls": [{"index": 0, "id": "t3", "type": "function", "function": {"name": "set_volume", "arguments": ""}}]}
    assert deltas[3] == {"tool_calls": [{"index": 0, "function": {"arguments": '{"level"'}}]}
    assert deltas[-1]["finish_reason"] == "tool_calls" and deltas[-1]["usage"]["prompt_tokens"] == 10
    assert p._replay.lookup(["t3"]) is not None


def test_stream_cancel_closes_quietly():
    import threading
    events = [NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="a")),
              NS(type="content_block_delta", index=0, delta=NS(type="text_delta", text="b"))]
    fake = NS(messages=NS(stream=lambda **kw: _FakeStream(events, _msg([{"type": "text", "text": "ab"}]))))
    p = _p(fake); ev = threading.Event(); got = []
    for d in p.stream({"messages": [{"role": "user", "content": "x"}], "max_tokens": 5, "stream": True}, "chat", cancel=ev):
        got.append(d); ev.set()
    assert got == [{"content": "a"}]


class _R:
    def __init__(self, code, payload=None): self.status_code = code; self._payload = payload or {}
    def json(self): return self._payload


def test_health_and_list_models_use_requests_with_anthropic_headers(monkeypatch):
    p = _p()
    seen = {}
    def get(url, headers, timeout): seen.update(url=url, headers=headers); return _R(200, {"data": [{"id": "claude-sonnet-5"}, {"id": "claude-haiku-4-5"}]})
    from Core.ai.providers import anthropic_native
    monkeypatch.setattr(anthropic_native.requests, "get", get)
    assert p.health()["status"] == "ok" and p.list_models() == ["claude-haiku-4-5", "claude-sonnet-5"]
    assert seen["url"] == "https://api.anthropic.com/v1/models"
    assert seen["headers"]["x-api-key"] == "k" and seen["headers"]["anthropic-version"] == "2023-06-01"
    monkeypatch.setattr(anthropic_native.requests, "get", lambda url, headers, timeout: _R(401))
    assert p.health()["status"] == "unauthorized"


def test_manager_import_does_not_load_sdk():
    import subprocess, sys
    code = ("import sys; import Core.manager.app; from Core.ai.providers import registry; "
            "import Core.runtime.server_config as sc; sc._apply({**sc.snapshot(), 'LLM_PROVIDER_MODE':'api','API_PRESET':'anthropic','API_MODEL':'m'}); "
            "p = registry.active(); p.health(); assert 'anthropic' not in sys.modules, 'SDK loaded in manager path'; print('ok')")
    out = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True, cwd=".")
    assert out.returncode == 0 and "ok" in out.stdout, out.stderr[-500:]
```

- [ ] **Step 2: 실패 확인** → ModuleNotFoundError

- [ ] **Step 3: 구현** — `Core/ai/providers/anthropic_native.py`
```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/providers/anthropic_native.py
# Anthropic(Claude) 네이티브 어댑터(스펙 2차 §4). 공식 `anthropic` SDK는 complete/stream 안에서만 import한다 —
# 관리 프로세스는 헬스·모델 목록만 쓰므로 requests로 GET /v1/models를 친다. 내부(OpenAI chat 모양) 페이로드를
# Messages API로, 응답/스트림 이벤트를 OpenAI 모양으로 바꾼다. thinking 블록은 ReplayStore로 되돌린다.
# 깊이: 자비스 medium·나머지 low(사용자 결정 A안). 구조화 출력은 output_config.format(json_schema).
# 프롬프트 캐싱: system 끝·마지막 도구에 cache_control(자비스 카탈로그 89개가 매 요청 캐시 히트).
# ──────────────────────────────────────────────────────────────────────────────
import dataclasses
import json
import time
from typing import Any, Iterator, List, Optional, Tuple

import requests

from Core.ai.providers import presets
from Core.ai.providers.base import (Capabilities, LlmProvider, LLMUnauthorized, PURPOSE_CHAT, PURPOSE_JARVIS)
from Core.ai.providers.openai_compat import API_MAX_TOKENS, _SCHEMA_NAMES, _schema_instruction
from Core.ai.providers.replay_store import ReplayStore

CAPS = Capabilities(grammar=False, id_slot=False, lora_toggle=False, special_stop=False, count_tokens=False,
                    serialize=False, warmup=False, gate_on_health=False, requires_done=False,
                    local_tokenizer=False, http_retry=False, own_transport=True)
ANTHROPIC_VERSION = "2023-06-01"
HEALTH_TIMEOUT = 5.0
EFFORT_BY_PURPOSE = {PURPOSE_JARVIS: "medium"}     # 그 외 전부 low
DEFAULT_EFFORT = "low"
REFUSAL_TEXT = "(안전 정책으로 이 요청에는 답할 수 없어요)"
_CACHE = {"type": "ephemeral"}


def _data_url_to_image_block(url: str) -> Optional[dict]:
    if not url.startswith("data:"):
        return None
    head, _, data = url.partition(",")
    media = head[5:].split(";")[0] or "image/jpeg"
    return {"type": "image", "source": {"type": "base64", "media_type": media, "data": data}}


def to_anthropic_messages(messages: list, replay: Optional[ReplayStore]) -> Tuple[str, list]:
    """내부 messages → (system 문자열, Anthropic messages). system은 합치고, role:tool 연속은 다음 user와 한 메시지로."""
    systems: List[str] = []
    out: list = []
    pending_results: list = []      # tool_result 블록 — 다음 user 메시지에 앞세운다

    def flush_user(extra_blocks: list):
        blocks = pending_results + extra_blocks
        pending_results.clear()
        if blocks:
            out.append({"role": "user", "content": blocks})

    for m in messages:
        role, content = m.get("role"), m.get("content")
        if role == "system":
            if isinstance(content, str) and content:
                systems.append(content)
        elif role == "user":
            blocks = []
            if isinstance(content, list):
                for part in content:
                    if part.get("type") == "image_url":
                        b = _data_url_to_image_block(str((part.get("image_url") or {}).get("url") or ""))
                        if b: blocks.append(b)
                    elif part.get("type") == "text":
                        blocks.append({"type": "text", "text": part.get("text", "")})
            elif content:
                blocks.append({"type": "text", "text": content})
            flush_user(blocks)
        elif role == "assistant":
            tool_calls = m.get("tool_calls") or []
            original = replay.lookup([tc.get("id") for tc in tool_calls]) if (replay is not None and tool_calls) else None
            if original:
                out.append({"role": "assistant", "content": original})
                continue
            blocks = []
            if isinstance(content, str) and content:
                blocks.append({"type": "text", "text": content})
            for tc in tool_calls:
                fn = tc.get("function") or {}
                args = fn.get("arguments")
                try:
                    inp = json.loads(args) if isinstance(args, str) and args.strip() else (args or {})
                except json.JSONDecodeError:
                    inp = {}
                blocks.append({"type": "tool_use", "id": str(tc.get("id") or ""), "name": fn.get("name", ""), "input": inp})
            if blocks:
                out.append({"role": "assistant", "content": blocks})
        elif role == "tool":
            pending_results.append({"type": "tool_result", "tool_use_id": str(m.get("tool_call_id") or ""),
                                    "content": content if isinstance(content, str) else json.dumps(content, ensure_ascii=False)})
    if pending_results:
        flush_user([])
    return "\n\n".join(systems), out


def to_anthropic_tools(tools: Optional[list]) -> list:
    out = []
    for t in tools or []:
        fn = t.get("function") or {}
        out.append({"name": fn.get("name", ""), "description": fn.get("description", ""),
                    "input_schema": fn.get("parameters") or {"type": "object", "properties": {}}})
    if out:
        out[-1] = {**out[-1], "cache_control": dict(_CACHE)}
    return out


def _clamp_temperature(value, default: float = 1.0) -> float:
    try:
        t = float(value)
    except (TypeError, ValueError):
        t = default
    return max(0.0, min(1.0, t))


def _stop_to_finish(stop_reason: Optional[str], has_tools: bool) -> str:
    return {"end_turn": "tool_calls" if has_tools else "stop", "tool_use": "tool_calls", "max_tokens": "length",
            "stop_sequence": "stop", "refusal": "refusal"}.get(stop_reason or "", "stop")


def _blocks_to_message(content_blocks) -> Tuple[str, list, list]:
    """→ (텍스트, tool_calls(OpenAI 모양), 원본 블록 dict 목록)"""
    texts, tool_calls, raw = [], [], []
    for b in content_blocks or []:
        d = b.model_dump() if hasattr(b, "model_dump") else dict(b)
        raw.append(d)
        if d.get("type") == "text":
            texts.append(d.get("text", ""))
        elif d.get("type") == "tool_use":
            tool_calls.append({"id": str(d.get("id") or ""), "type": "function",
                               "function": {"name": d.get("name", ""), "arguments": json.dumps(d.get("input") or {}, ensure_ascii=False)}})
    return "".join(texts), tool_calls, raw


def _usage_dict(usage) -> Optional[dict]:
    if usage is None:
        return None
    out = {"prompt_tokens": getattr(usage, "input_tokens", None), "completion_tokens": getattr(usage, "output_tokens", None)}
    cache = getattr(usage, "cache_read_input_tokens", None)
    if cache:
        out["cache_read_input_tokens"] = cache
    return out


class AnthropicProvider(LlmProvider):
    name = "anthropic"
    capabilities = CAPS

    def __init__(self, preset: str, base_url: str, model: str, context_tokens: int):
        self.preset = preset
        self.base_url = presets.base_url_for(preset, base_url) or "https://api.anthropic.com"
        self.model = model
        self._context_tokens = int(context_tokens)
        self._replay = ReplayStore()
        self._effort_unsupported = False
        self._format_unsupported = False
        self._client_obj = None

    # ── 공통 ────────────────────────────────────────────────────────────────
    def _key(self) -> Optional[str]:
        from Core.runtime import secrets
        return secrets.get_api_key(presets.key_preset_for(self.preset))

    def requires_key(self) -> bool:
        return True

    def chat_url(self) -> str:
        return self.base_url + "/v1/messages"

    def headers(self) -> dict:
        key = self._key()
        return {"x-api-key": key, "anthropic-version": ANTHROPIC_VERSION} if key else {}

    def model_name(self) -> str:
        return self.model

    def context_tokens(self) -> int:
        return self._context_tokens

    def transform_payload(self, payload: dict, purpose: str) -> dict:
        out = {k: v for k, v in payload.items() if k not in ("chat_template_kwargs", "stop", "id_slot", "lora", "grammar")}
        out["_purpose"] = purpose
        return out

    def _client(self):
        if self._client_obj is None:
            import anthropic
            self._client_obj = anthropic.Anthropic(api_key=self._key() or "", base_url=self.base_url, timeout=60.0, max_retries=2)
        return self._client_obj

    # ── 요청 ────────────────────────────────────────────────────────────────
    def _build_kwargs(self, payload: dict, purpose: str) -> dict:
        system, messages = to_anthropic_messages(payload.get("messages") or [], self._replay)
        schema = payload.get("json_schema")
        if schema and self._format_unsupported:
            system = (system + "\n\n" if system else "") + _schema_instruction(schema)
        cap = API_MAX_TOKENS.get(purpose, API_MAX_TOKENS[PURPOSE_CHAT])
        kw: dict = {"model": self.model, "messages": messages,
                    "max_tokens": min(int(payload.get("max_tokens") or cap), cap)}
        if system:
            kw["system"] = [{"type": "text", "text": system, "cache_control": dict(_CACHE)}]
        if payload.get("tools"):
            kw["tools"] = to_anthropic_tools(payload["tools"])
            kw["tool_choice"] = {"type": "auto"}
        import Core.runtime.server_config as server_config
        kw["temperature"] = _clamp_temperature(payload.get("temperature", server_config.LLM.TEMPERATURE))
        output_config: dict = {}
        if not self._effort_unsupported:
            output_config["effort"] = EFFORT_BY_PURPOSE.get(purpose, DEFAULT_EFFORT)
        if schema and not self._format_unsupported:
            output_config["format"] = {"type": "json_schema", "schema": schema}
        if output_config:
            kw["output_config"] = output_config
        return kw

    def _call(self, fn, payload: dict, purpose: str):
        """SDK 호출 + 사다리(effort → format) — 400의 param으로 판단, 인스턴스에 기억, 최대 2회 재시도."""
        import anthropic
        schema_present = bool(payload.get("json_schema"))
        for _ in range(3):
            kw = self._build_kwargs(payload, purpose)
            try:
                return fn(**kw)
            except anthropic.AuthenticationError as e:
                raise LLMUnauthorized(f"API 키가 거부되었습니다(HTTP 401) — LLM 탭에서 API 키를 확인하세요") from e
            except anthropic.PermissionDeniedError as e:
                raise LLMUnauthorized(f"API 키 권한이 없습니다(HTTP 403) — LLM 탭에서 API 키를 확인하세요") from e
            except anthropic.BadRequestError as e:
                param, message = _bad_request_info(e)
                if "effort" in param or ("effort" in message.lower() and not self._effort_unsupported):
                    self._effort_unsupported = True
                    print(f"⚠️ {self.model}이(가) output_config.effort를 거부 — 빼고 재시도(이후 요청도 동일)")
                    continue
                lowered = message.lower()
                if schema_present and not self._format_unsupported and (
                        "format" in param or "schema" in lowered or "format" in lowered):
                    self._format_unsupported = True
                    print(f"⚠️ {self.model}이(가) output_config.format(json_schema)을 거부 — 프롬프트 지시로 재시도(이후 요청도 동일)")
                    continue
                raise RuntimeError(f"Anthropic 요청 거부(400): {message[:200]}") from e
        raise RuntimeError("Anthropic 요청이 재시도 뒤에도 거부됐습니다")

    # ── own_transport ────────────────────────────────────────────────────────
    def complete(self, payload: dict, purpose: str, cancel=None) -> dict:
        resp = self._call(self._client().messages.create, payload, purpose)
        content, tool_calls, raw = _blocks_to_message(resp.content)
        finish = _stop_to_finish(getattr(resp, "stop_reason", None), bool(tool_calls))
        if finish == "refusal":
            print("⚠️ Anthropic 안전 정책 거부(stop_reason=refusal)")
            content = content or REFUSAL_TEXT
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], raw)
        message = {"role": "assistant", "content": content}
        if tool_calls:
            message["tool_calls"] = tool_calls
        out = {"choices": [{"message": message, "finish_reason": finish}]}
        u = _usage_dict(getattr(resp, "usage", None))
        if u:
            out["usage"] = u
        return out

    def stream(self, payload: dict, purpose: str, cancel=None) -> Iterator[dict]:
        stream_cm = self._call(self._client().messages.stream, payload, purpose)
        index_map: dict = {}         # content_block index → tool_calls index
        stop_reason = None
        with stream_cm as stream:
            for event in stream:
                if cancel is not None and cancel.is_set():
                    return
                et = getattr(event, "type", "")
                if et == "content_block_start":
                    cb = event.content_block
                    if getattr(cb, "type", "") == "tool_use":
                        idx = len(index_map)
                        index_map[event.index] = idx
                        yield {"tool_calls": [{"index": idx, "id": str(cb.id), "type": "function",
                                               "function": {"name": cb.name, "arguments": ""}}]}
                elif et == "content_block_delta":
                    d = event.delta
                    dt = getattr(d, "type", "")
                    if dt == "text_delta":
                        yield {"content": d.text}
                    elif dt == "input_json_delta":
                        idx = index_map.get(event.index, 0)
                        yield {"tool_calls": [{"index": idx, "function": {"arguments": d.partial_json}}]}
                elif et == "message_delta":
                    stop_reason = getattr(event.delta, "stop_reason", None) or stop_reason
            final = stream.get_final_message()
        content, tool_calls, raw = _blocks_to_message(final.content)
        finish = _stop_to_finish(stop_reason or getattr(final, "stop_reason", None), bool(tool_calls))
        if finish == "refusal":
            print("⚠️ Anthropic 안전 정책 거부(stop_reason=refusal)")
            yield {"content": REFUSAL_TEXT}
        if tool_calls:
            self._replay.remember([tc["id"] for tc in tool_calls], raw)
        done = {"finish_reason": finish}
        u = _usage_dict(getattr(final, "usage", None))
        if u:
            done["usage"] = u
        yield done

    # ── 도달성·모델 목록(관리 프로세스 — SDK 없이) ───────────────────────────
    def models_url(self) -> str:
        return self.base_url + "/v1/models"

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
        r = requests.get(self.models_url(), headers=self.headers(), timeout=HEALTH_TIMEOUT)
        if r.status_code in (401, 403):
            raise PermissionError(f"API 키 거부(HTTP {r.status_code})")
        if r.status_code != 200:
            raise RuntimeError(f"HTTP {r.status_code}")
        try:
            body = r.json()
        except ValueError:
            raise RuntimeError("응답이 JSON이 아닙니다 — base_url을 확인하세요")
        data = body.get("data") if isinstance(body, dict) else []
        return sorted(str(m.get("id")) for m in data or [] if isinstance(m, dict) and m.get("id"))


def _bad_request_info(err) -> Tuple[str, str]:
    body = getattr(err, "body", None) or {}
    inner = body.get("error") if isinstance(body, dict) else None
    if isinstance(inner, dict):
        return str(inner.get("param") or ""), str(inner.get("message") or "")
    return "", str(getattr(err, "message", "") or err)
```

- [ ] **Step 4: 마무리 연결** — `routes/llm_api.py` `llm_test`의 anthropic 분기 ImportError 폴백 제거; `tests/ai/test_providers_presets.py`의 anthropic skip 제거; `api_view.js` `chatLikeModels`는 그대로(claude id는 걸리지 않음).

- [ ] **Step 5: 통과 확인** — `venv\Scripts\python.exe -m pytest tests/ai/test_anthropic_native.py tests/ai/test_providers_presets.py tests/manager -q` PASS; 전체 녹색.
- [ ] **Step 6: 커밋**
```bash
git add Core/ai/providers/anthropic_native.py requirements.txt Core/manager/routes/llm_api.py tests/ai/test_anthropic_native.py tests/ai/test_providers_presets.py
git commit -m "feat(providers): Anthropic(Claude) 네이티브 어댑터 — SDK 지연 import·메시지/도구/이미지/tool_result 변환·thinking 왕복·effort low/medium·구조화 출력·캐싱·스트리밍·requests 헬스"
```

---

### Task 6: UI 안내·문서·최종 검증

**Files:**
- Modify: `Ui/web/js/tabs/llm/api_view.js`(프리셋별 안내), `README.md`, 스펙 §8 구현 결과, `tests/test_web_ui_static.py`(필요 시)

- [ ] **Step 1: api_view.js** — `html()`의 모델 카드 안내 문단을 프리셋별로 바꾼다. `<div class="muted" id="api-preset-note"></div>`를 연결 카드 끝에 두고, `wire()`의 프리셋 `change`와 `applyPendingPreset()`에서 `renderPresetNote()`를 부른다:
```javascript
const PRESET_NOTES = {
  openai: "gpt-5.6 계열은 도구 호출에 reasoning_effort:none이 자동으로 붙고, gpt-6 계열은 자동으로 Responses API로 전환합니다.",
  openai_responses: "gpt-6 계열용 새 API. 키는 OpenAI와 공유합니다.",
  anthropic: "추천: Claude Haiku 4.5(빠름)·Sonnet 5(균형). 키는 platform.claude.com에서 발급합니다. 응답 깊이는 자비스 medium·나머지 low입니다.",
};
function renderPresetNote() {
  const el = document.getElementById("api-preset-note");
  const sel = document.getElementById("api-preset");
  if (el && sel) el.textContent = PRESET_NOTES[sel.value] || "";
}
```
기존 모델 카드의 "OpenAI gpt-6 계열은 …" 문장은 삭제(프리셋 안내로 이동).

- [ ] **Step 2: README** — API 모드 절에 "지원 서비스: OpenAI(chat/completions·Responses)·Anthropic(Claude)·Gemini·OpenRouter·Groq·사용자 정의" 한 줄 추가.
- [ ] **Step 3: 스펙 §8 구현 결과** — 커밋 목록·테스트 수·실측 이벤트 이름 확인 결과·남은 실측(§7) 기록.
- [ ] **Step 4: 전체 테스트** — `venv\Scripts\python.exe -m pytest -q` 전부 PASS; `tests/test_web_ui_static.py` PASS.
- [ ] **Step 5: 커밋**
```bash
git add Ui/web/js/tabs/llm/api_view.js README.md docs/superpowers/specs/2026-09-10-llm-api-mode-phase2-design.md
git commit -m "docs(api-mode): 2차 프리셋별 안내 문구·README·스펙 구현 결과"
```
- [ ] **Step 6: 사용자 실측 안내** — 스펙 §7 6항목(OpenAI 키로 Responses 프리셋 + 자동 전환, Anthropic 키로 Haiku/Sonnet, 캐시 히트 usage).

---

## 자체 점검
- **스펙 커버리지**: §2 인터페이스·왕복 표·프리셋(Task 1·2·3), §3 Responses(Task 4), §4 Anthropic(Task 5), §5 UI(Task 6), §6 테스트(각 태스크), §7 실측(Task 6).
- **이름 일관성**: `own_transport`, `complete(payload, purpose, cancel)`, `stream(payload, purpose, cancel)`, `LLMSwitchTransport`, `_purpose`, `ReplayStore.remember/lookup`, `presets.key_preset_for/kind_for/listing`, `OpenAIResponsesProvider._build_request/_replay/_format_unsupported`, `AnthropicProvider._build_kwargs/_client/_replay/_effort_unsupported/_format_unsupported`, `EFFORT_BY_PURPOSE`, `to_input_items/to_tools`, `to_anthropic_messages/to_anthropic_tools` — 태스크 간 동일.
- **순서 의존**: Task 1의 registry 분기는 Task 4·5 모듈을 지연 import하므로 그 전까지 해당 테스트는 skip 표시(명시). Task 3의 자동 전환은 Task 4 모듈을 try/except로 감싸고 Task 4에서 푼다(명시).
- **플레이스홀더**: 없음.
