# 접속한 기기 목록 표시 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널 모니터링 탭의 "클라이언트 연결 (N)" 아래에 "접속: DESKTOP-ABC (이 컴퓨터) · SER8 · 글래스" 한 줄을 그려, 메인 서버에 누가 붙어 있는지(기기 이름·종류·접속 IP·접속 시간) 보이게 한다.

**Architecture:** PC 클라이언트가 접속 URL에 `kind=pc&name=<컴퓨터 이름>`을 실어 보내고, 메인 서버 `ConnectionManager`가 접속별 이름·종류·접속 IP·접속 시각을 기록해 `/hb/state`의 `clients` 목록으로 내놓는다. 관리 서버 `/api/server/runtime`이 그 목록을 `client_list`로 전달하고, 웹 `monitoring.js`가 실행 정보 줄 아래 한 줄로 그린다(풍선에 종류·주소·접속 시간). 옛 클라·글래스는 서버가 IP와 `glass-` 접두사로 메운다.

**Tech Stack:** Python 3.13(FastAPI·Starlette WebSocket, pytest), 바닐라 JS 웹 UI(`t()` i18n), Unity C#(EditMode NUnit), 깃북 마크다운 설명서.

**Spec:** `docs/superpowers/specs/2026-10-13-connected-clients-list-design.md`

---

## 공통 준비

- 저장소 루트 `C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI`(아래 `ROOT`), 서버 `ROOT/OpenMascotAI_Server`(아래 `SERVER`), 클라 `ROOT/OpenMascotAI_Client`.
- **파이썬은 반드시 절대경로** `C:/Users/RPIO_DEV_EX/.conda/envs/projectLucia/python.exe`(아래 `PY`). 셸의 `python`은 시스템 파이썬이라 서버 의존성이 없다.
- 서버 pytest는 `SERVER`에서: `cd SERVER && PY -m pytest <파일> -q`. i18n 게이트·설명서 검사기는 `ROOT`에서.
- 커밋 메시지는 한국어라 heredoc 대신 **Write 도구로 UTF-8 파일에 쓰고 `git commit -F <파일>`**(인코딩 깨짐 방지). 메시지 끝에 빈 줄 뒤 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`.
- 작업 브랜치 `feat/connected-clients-list`에서 커밋하고 Task 7에서 main에 병합한다(저장소 관례). `result.json`(루트의 추적 안 된 파일)은 절대 add 하지 않는다.
- Unity 배치 실행은 에디터가 프로젝트를 열고 있으면 실패한다 — Task 5 전에 에디터를 닫아야 한다.

## 파일 구조

| 파일 | 책임 |
|---|---|
| `SERVER/Core/server/connection.py` (수정) | 접속별 정보 `info`·정리 함수(`clean_name`·`resolve_kind`·`is_loopback`)·`snapshot()` |
| `SERVER/Core/server/app.py` (수정) | `/ws`가 쿼리 `name`·`kind`를 등록부에 넘김, `/hb/state`에 `clients` |
| `SERVER/Core/manager/routes/system.py` (수정) | `/api/server/runtime`에 `client_list` |
| `SERVER/Ui/web/js/tabs/monitoring.js` (수정) | "접속:" 행 마크업·`renderClients`·시간/종류/이름 포맷 |
| `SERVER/Ui/web/i18n/en.json` (수정, 도구로) | 새 문구 영어 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ServerUrls.cs` (수정) | `Build(..., kind, name)` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` (수정) | `kind="pc"`, `name=SystemInfo.deviceName` |
| `docs/manual/{ko,en}/server/monitoring.md`, `docs/manual/{ko,en}/privacy.md` (수정) | 설명서 |
| 테스트: `SERVER/tests/server/test_connection.py`, `SERVER/tests/server/test_ws_client_info.py`(새 파일), `SERVER/tests/server/test_hb_state_activity.py`, `SERVER/tests/manager/test_manager_app.py`, `SERVER/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Client/Assets/Tests/EditMode/Server/ServerUrlsTests.cs` | |

---

### Task 1: 서버 등록부 — 접속별 이름·종류·IP·접속 시각 + `snapshot()`

**Files:**
- Modify: `SERVER/Core/server/connection.py`
- Test: `SERVER/tests/server/test_connection.py`

- [ ] **Step 1: 실패하는 테스트 추가**

`SERVER/tests/server/test_connection.py` 맨 위 import를 아래로 바꾸고(`types` 추가, 새 함수 3개 import), 파일 끝에 테스트 6개를 덧붙인다.

```python
import asyncio
import types

from Core.server.connection import ConnectionManager, client_states, clean_name, is_loopback, resolve_kind
```

```python


# ── 접속별 정보·snapshot(스펙 2026-10-13 §5) ──────────────────────────────────
class FakeWSWithClient(FakeWS):
    """Starlette WebSocket.client(Address) 흉내 — 등록부는 host만 본다."""

    def __init__(self, host):
        super().__init__()
        self.client = types.SimpleNamespace(host=host, port=50000)


def test_connect_records_name_kind_host_and_snapshot_lists_them_in_order():
    m = ConnectionManager()
    asyncio.run(m.connect(FakeWSWithClient("192.168.0.12"), "c-pc", name="SER8", kind="pc"))
    asyncio.run(m.connect(FakeWSWithClient("127.0.0.1"), "c-here", name="DESKTOP-ABC", kind="pc"))
    snap = m.snapshot()
    assert [s["client_id"] for s in snap] == ["c-pc", "c-here"]                    # 접속 순
    first, second = snap
    assert first["name"] == "SER8" and first["kind"] == "pc" and first["host"] == "192.168.0.12" and first["local"] is False
    assert second["name"] == "DESKTOP-ABC" and second["local"] is True
    assert all(isinstance(s["age_sec"], int) and s["age_sec"] >= 0 for s in snap)
    assert all(isinstance(s["connected_at"], float) for s in snap)


def test_name_is_cleaned_and_capped():
    assert clean_name("  My\tPC\x00  name ") == "My PC name"      # 제어문자 제거·연속 공백 한 칸·앞뒤 공백 제거
    assert clean_name("가" * 50) == "가" * 40                      # 40자 제한
    assert clean_name(None) == "" and clean_name("\x01\x7f") == ""


def test_kind_falls_back_to_client_id_prefix():
    assert resolve_kind("pc", "x") == "pc" and resolve_kind(" GLASS ", "x") == "glass"
    assert resolve_kind("", "glass-abc") == "glass"                 # 글래스는 아직 kind를 안 보낸다 — 접두사로
    assert resolve_kind(None, "0123abcd") == "pc"                   # 옛 PC 클라(deviceUniqueIdentifier)
    assert resolve_kind("toaster", "glass-1") == "glass" and resolve_kind("toaster", "c1") == "pc"


def test_loopback_detection():
    assert is_loopback("127.0.0.1") and is_loopback("127.5.5.5") and is_loopback("::1") and is_loopback("localhost")
    assert is_loopback("::ffff:127.0.0.1")
    assert not is_loopback("192.168.0.12") and not is_loopback("") and not is_loopback(None)


def test_socket_without_client_address_has_empty_host_and_pc_fallback():
    m = ConnectionManager()
    asyncio.run(m.connect(FakeWS(), "c1"))                          # 기존 2인자 호출 그대로 동작
    (s,) = m.snapshot()
    assert s["host"] == "" and s["local"] is False and s["name"] == "" and s["kind"] == "pc"


def test_reconnect_replaces_info_and_disconnect_clears_it():
    m = ConnectionManager()
    old, new = FakeWSWithClient("192.168.0.12"), FakeWSWithClient("192.168.0.30")
    asyncio.run(m.connect(old, "c1", name="A", kind="pc"))
    asyncio.run(m.connect(new, "c1", name="B", kind="pc"))
    assert m.info["c1"]["name"] == "B" and m.info["c1"]["host"] == "192.168.0.30"
    m.disconnect("c1", old)                      # 뒤늦은 옛 disconnect — 새 정보를 지우지 않는다
    assert "c1" in m.info
    m.disconnect("c1", new)
    assert "c1" not in m.info and m.snapshot() == []
```

- [ ] **Step 2: 실패 확인**

Run: `cd SERVER && PY -m pytest tests/server/test_connection.py -q`
Expected: 수집 단계에서 `ImportError: cannot import name 'clean_name'` 로 FAIL.

- [ ] **Step 3: 구현**

`SERVER/Core/server/connection.py`를 아래처럼 고친다.

(a) 머리 주석 3번째 줄 뒤에 한 줄을 더하고, import에 `re`를 넣는다:

```python
# WebSocket 연결 수명 관리(등록/해제/하트비트)와 클라이언트별 관찰 상태 저장소.
# 접속별 정보(기기 이름·종류·접속 IP·접속 시각)도 여기 둔다 — /hb/state clients → 관리 패널 "접속:" 줄(스펙 2026-10-13 §5).
```

```python
import asyncio
import logging
import re
import time
from typing import Any, Dict
```

(b) `client_states` 선언 아래, `class ConnectionManager` 앞에 정리 함수 블록을 넣는다:

```python
# [CLIENT INFO] 접속별 정보 정리 규칙(스펙 2026-10-13 §5-2) — 이름은 기기가 보낸 값이라 여기서 다듬고, 종류는 폴백까지 정한다.
NAME_MAX_LEN = 40
KNOWN_KINDS = ("pc", "glass")
_WS_RUN = re.compile(r"\s+")


def clean_name(name) -> str:
    """기기가 보낸 이름 정리 — 제어문자(코드 32 미만·127) 제거 → 연속 공백 한 칸 → 앞뒤 공백 제거 → 40자 제한. 비면 ""."""
    s = "".join(ch for ch in str(name or "") if ord(ch) >= 32 and ord(ch) != 127)
    return _WS_RUN.sub(" ", s).strip()[:NAME_MAX_LEN]


def resolve_kind(kind, client_id: str) -> str:
    """종류 판정 — "pc"·"glass"만 받고, 그 밖(없음 포함)은 client_id가 glass-로 시작하면 glass, 아니면 pc(옛 클라·글래스 폴백)."""
    k = str(kind or "").strip().lower()
    if k in KNOWN_KINDS:
        return k
    return "glass" if str(client_id or "").startswith("glass-") else "pc"


def is_loopback(host) -> bool:
    """접속 IP가 이 컴퓨터인지 — 127.x·::1·localhost·IPv4 사상 ::ffff:127.x."""
    h = str(host or "").strip().lower()
    return h.startswith("127.") or h in ("::1", "localhost") or h.startswith("::ffff:127.")


def _remote_host(websocket) -> str:
    """Starlette WebSocket.client(Address)의 host — 속성이 없거나(테스트 FakeWS) None이면 ""."""
    client = getattr(websocket, "client", None)
    return str(getattr(client, "host", "") or "") if client is not None else ""
```

(c) `ConnectionManager`의 `__init__`·`connect`·`disconnect`를 아래로 바꾸고, `mark_seen` 앞에 `snapshot`을 추가한다(클래스 docstring·`heartbeat_tick`은 그대로):

```python
    def __init__(self):
        """활성 소켓·마지막 수신 시각·접속별 정보를 client_id별로 비워 둔다."""
        self.active: Dict[str, WebSocket] = {}
        self.last_seen: Dict[str, float] = {}
        self.info: Dict[str, Dict[str, Any]] = {}     # client_id → {"name", "kind", "host", "connected_at"}

    async def connect(self, websocket: WebSocket, client_id: str, *, name: str = "", kind: str = ""):
        """accept → 등록 → {op:"hello"} 전송. 같은 client_id가 이미 있으면 옛 소켓을 먼저 닫는다.
        name·kind는 클라가 접속 URL에 실은 기기 이름·종류(없으면 "") — 정리·폴백은 clean_name·resolve_kind."""
        await websocket.accept()
        old = self.active.get(client_id)
        if old is not None and old is not websocket:
            # 같은 client_id 재접속(순단·앱 재시작) — 옛 소켓을 먼저 닫아 두 연결이 겹치지 않게 한다.
            # client_states(관찰 메모)는 같은 클라의 것이므로 지우지 않고 잇는다. 스펙 2026-09-02 §4-5.
            try:
                await old.close()
            except Exception:
                pass
            logger.info(f"[WS] duplicate client_id — old socket closed: {client_id}")
        now = time.time()
        self.active[client_id] = websocket
        self.last_seen[client_id] = now
        # 재접속은 새 정보로 교체(접속 시각도 새로). 로그에는 이름·주소를 찍지 않는다 — 진단 묶음에 System 로그가 들어간다.
        self.info[client_id] = {"name": clean_name(name), "kind": resolve_kind(kind, client_id),
                                "host": _remote_host(websocket), "connected_at": now}
        logger.info(f"[WS] connected: {client_id}")
        try:
            await websocket.send_json({"op": "hello", "client_id": client_id})
        except Exception:
            pass

    def disconnect(self, client_id: str, websocket: WebSocket = None):
        """등록 해제. websocket을 넘기면 **그 소켓이 현재 등록분일 때만** 지운다 — 재접속으로
        새 소켓이 이미 등록된 뒤 옛 run_connection의 finally가 새 등록을 지우는 레이스 방어."""
        cur = self.active.get(client_id)
        if cur is None:
            return
        if websocket is not None and cur is not websocket:
            logger.info(f"[WS] stale disconnect ignored: {client_id}")
            return
        del self.active[client_id]
        self.last_seen.pop(client_id, None)
        self.info.pop(client_id, None)
        logger.info(f"[WS] disconnected: {client_id}")
        client_states.pop(client_id, None)

    def snapshot(self) -> list:
        """접속 순 목록 [{client_id, name, kind, host, local, connected_at, age_sec}] — /hb/state clients.
        순수 딕셔너리 순회라 이벤트 루프에서 바로 부른다(스레드 불필요)."""
        now = time.time()
        items = []
        for cid in self.active:
            i = self.info.get(cid) or {}
            at = float(i.get("connected_at") or now)
            items.append({"client_id": cid, "name": i.get("name", ""), "kind": i.get("kind") or resolve_kind("", cid),
                          "host": i.get("host", ""), "local": is_loopback(i.get("host", "")),
                          "connected_at": at, "age_sec": max(0, int(now - at))})
        items.sort(key=lambda x: x["connected_at"])
        return items
```

- [ ] **Step 4: 통과 확인**

Run: `cd SERVER && PY -m pytest tests/server/test_connection.py -q`
Expected: `9 passed`(기존 3 + 새 6).

- [ ] **Step 5: 커밋**

```bash
cd ROOT && git add OpenMascotAI_Server/Core/server/connection.py OpenMascotAI_Server/tests/server/test_connection.py
git commit -F <메시지 파일>
```
메시지: `feat(server): 접속별 기기 정보 등록부 — ConnectionManager.info(이름·종류·접속 IP·접속 시각)·clean_name/resolve_kind/is_loopback·snapshot() (스펙 2026-10-13 §5)`

---

### Task 2: `/ws` 진입점이 `name`·`kind`를 넘기고 `/hb/state`가 `clients`를 내놓는다

**Files:**
- Modify: `SERVER/Core/server/app.py` (hb_state 약 347~363줄, websocket_endpoint 약 630~645줄)
- Test: `SERVER/tests/server/test_ws_client_info.py` (새 파일), `SERVER/tests/server/test_hb_state_activity.py`

- [ ] **Step 1: 실패하는 테스트 — 진입점**

새 파일 `SERVER/tests/server/test_ws_client_info.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_ws_client_info.py
# /ws 진입점이 쿼리의 name·kind를 등록부에 넘기는지(스펙 2026-10-13 §5-4). 접속 토큰 가드는 token 키만 지우므로 두 값은 남는다.
# TestClient를 with 없이 써서 lifespan을 건너뛴다. run_connection은 등록 결과만 기록하고 바로 끝낸다.
# ──────────────────────────────────────────────────────────────────────────────
import pytest
from fastapi.testclient import TestClient

import Core.server.app as app_mod


@pytest.fixture()
def seen(monkeypatch):
    """/ws 수락 직후의 등록부 스냅샷을 기록한다(서비스 대기 없음)."""
    out = []

    async def ready(timeout=120):
        return True

    async def fake_run(websocket, client_id):
        out.extend(app_mod.manager.snapshot())
        app_mod.manager.disconnect(client_id, websocket)

    monkeypatch.setattr(app_mod, "wait_for_services", ready)
    monkeypatch.setattr(app_mod, "run_connection", fake_run)
    return out


def test_ws_query_name_and_kind_reach_the_registry(seen):
    c = TestClient(app_mod.app, client=("192.168.0.9", 50000))
    with c.websocket_connect("/ws?client_id=t1&kind=pc&name=My%20PC") as ws:
        assert ws.receive_json() == {"op": "hello", "client_id": "t1"}
    (s,) = [x for x in seen if x["client_id"] == "t1"]
    assert s["name"] == "My PC" and s["kind"] == "pc" and s["host"] == "192.168.0.9" and s["local"] is False


def test_ws_without_name_or_kind_falls_back(seen):
    c = TestClient(app_mod.app, client=("127.0.0.1", 50000))
    with c.websocket_connect("/ws?client_id=glass-abc") as ws:
        ws.receive_json()
    (s,) = [x for x in seen if x["client_id"] == "glass-abc"]
    assert s["name"] == "" and s["kind"] == "glass" and s["local"] is True
```

- [ ] **Step 2: 실패하는 테스트 — `/hb/state`**

`SERVER/tests/server/test_hb_state_activity.py` 끝에 덧붙인다:

```python


class _WS:
    """등록부 테스트용 가짜 소켓 — client.host만 본다."""

    def __init__(self, host):
        import types
        self.client = types.SimpleNamespace(host=host, port=1)

    async def accept(self):
        pass

    async def send_json(self, obj):
        pass

    async def close(self, code=1000):
        pass


def test_connected_clients_are_listed(monkeypatch):
    """스펙 2026-10-13 §6 — clients 목록(이름·종류·주소·접속 시간)이 active_count 옆에 덧붙는다. 기존 필드는 그대로."""
    m = app_mod.manager
    asyncio.run(m.connect(_WS("192.168.0.12"), "hb-c1", name="SER8", kind="pc"))
    try:
        body = _hb(monkeypatch)
        (c,) = [x for x in body["clients"] if x["client_id"] == "hb-c1"]
        assert c["name"] == "SER8" and c["kind"] == "pc" and c["host"] == "192.168.0.12" and c["local"] is False
        assert isinstance(c["age_sec"], int) and body["active_count"] >= 1
    finally:
        m.disconnect("hb-c1")
    assert not any(x["client_id"] == "hb-c1" for x in _hb(monkeypatch)["clients"])
```

- [ ] **Step 3: 실패 확인**

Run: `cd SERVER && PY -m pytest tests/server/test_ws_client_info.py tests/server/test_hb_state_activity.py -q`
Expected: 새 테스트 3개 FAIL — 진입점 쪽은 `s["name"] == "My PC"`가 `""`라서, hb 쪽은 `KeyError: 'clients'`.

- [ ] **Step 4: 구현**

`SERVER/Core/server/app.py`에서

(a) `hb_state`의 docstring 첫 줄과 `body = ...` 줄:

```python
    """기본 응답: ok/active_count/clients/observe_guard/turn_active/tts_busy. ?gpu=1일 때만 gpus·auto_roles를 스레드에서 계산해 추가한다.
```

```python
    # clients: 접속별 기기 정보(이름·종류·접속 IP·접속 시간, 스펙 2026-10-13 §6) — 관리 서버 /api/server/runtime이 client_list로 전달.
    body = {"ok": True, "active_count": len(manager.active), "clients": manager.snapshot(), "observe_guard": guard,
            "turn_active": turn_activity.active(), "tts_busy": tts_client.tts_lock.locked()}
```

(b) `websocket_endpoint`의 docstring 두 번째 줄과 `manager.connect` 호출:

```python
    client_id는 쿼리스트링(재접속에도 같은 값), 없으면 임의 생성. name·kind(기기 이름·종류)도 쿼리에서 꺼내 등록부에 넘긴다 — 정리는
    connection.clean_name·resolve_kind(스펙 2026-10-13 §5-4). 이후 수명은 ws_loop.run_connection이 맡는다.
```

```python
    client_id = websocket.query_params.get("client_id") or f"client-{uuid.uuid4().hex[:8]}"
    await manager.connect(websocket, client_id,
                          name=websocket.query_params.get("name") or "",
                          kind=websocket.query_params.get("kind") or "")
    await run_connection(websocket, client_id)
```

- [ ] **Step 5: 통과 확인**

Run: `cd SERVER && PY -m pytest tests/server/test_ws_client_info.py tests/server/test_hb_state_activity.py tests/server/test_access_token_app.py -q`
Expected: 모두 PASS(토큰 테스트는 기존 동작 회귀 확인).

- [ ] **Step 6: 커밋**

```bash
cd ROOT && git add OpenMascotAI_Server/Core/server/app.py OpenMascotAI_Server/tests/server/test_ws_client_info.py OpenMascotAI_Server/tests/server/test_hb_state_activity.py
git commit -F <메시지 파일>
```
메시지: `feat(server): /ws 쿼리 name·kind를 등록부에 넘기고 /hb/state에 clients 목록 추가(active_count는 그대로)`

---

### Task 3: 관리 서버 `/api/server/runtime`에 `client_list`

**Files:**
- Modify: `SERVER/Core/manager/routes/system.py` (server_runtime, 약 112~146줄)
- Test: `SERVER/tests/manager/test_manager_app.py`

- [ ] **Step 1: 실패하는 테스트**

`SERVER/tests/manager/test_manager_app.py`의 `test_server_runtime_reports_clients_model_and_context` 바로 뒤에 추가:

```python


def test_server_runtime_forwards_the_connected_client_list(tmp_path, monkeypatch):
    """스펙 2026-10-13 §6 — /hb/state clients를 client_list로 그대로(dict 항목만), 없으면 []. 정수 clients는 그대로."""
    from Core.manager.routes import system as system_routes
    from Core.manager.supervisor import ManagedProcess
    hb = {"ok": True, "active_count": 2, "clients": [
        {"client_id": "a", "name": "DESKTOP-ABC", "kind": "pc", "host": "127.0.0.1", "local": True, "connected_at": 1.0, "age_sec": 5},
        {"client_id": "g", "name": "", "kind": "glass", "host": "192.168.0.20", "local": False, "connected_at": 2.0, "age_sec": 1},
        "garbage"]}

    async def fake_get_json(url):
        return hb if url.endswith("/hb/state") else {"status": "ok", "model_name": "core.gguf"}

    monkeypatch.setattr(system_routes, "_get_json", fake_get_json)
    with make_client(tmp_path, monkeypatch) as c:
        snap = server_config.snapshot()
        snap.update({"LLM_PROVIDER_MODE": "local", "CONTEXT": 13312})
        server_config._apply(snap)
        assert c.get("/api/server/runtime").json()["client_list"] == []           # 꺼져 있으면 빈 목록
        monkeypatch.setattr(ManagedProcess, "alive", property(lambda self: True))
        body = c.get("/api/server/runtime").json()
        assert body["clients"] == 2
        assert [x["name"] for x in body["client_list"]] == ["DESKTOP-ABC", ""]      # dict 항목만, 순서 그대로
        assert body["client_list"][1]["kind"] == "glass" and body["client_list"][0]["local"] is True
        hb.pop("clients")                                                         # 옛 메인 서버(목록 없음)
        assert c.get("/api/server/runtime").json()["client_list"] == []
```

- [ ] **Step 2: 실패 확인**

Run: `cd SERVER && PY -m pytest tests/manager/test_manager_app.py -k client_list -q`
Expected: FAIL — `KeyError: 'client_list'`.

- [ ] **Step 3: 구현**

`SERVER/Core/manager/routes/system.py`의 `server_runtime`에서 docstring 첫 줄, `out` 초기값, 그리고 `clients` 정수 처리 블록 뒤를 아래처럼 고친다:

```python
        """모니터링 실행 정보(웹 U20) — {"running", "clients", "client_list", "model", "context", "mode", "port_conflicts"}.
```

```python
        out = {"running": False, "clients": None, "client_list": [], "model": None, "context": None,
               "mode": "api" if api_mode else "local", "port_conflicts": _port_conflict_items()}
```

```python
        if isinstance(hb, dict) and hb.get("active_count") is not None:
            try:
                out["clients"] = int(hb["active_count"])
            except (TypeError, ValueError):
                pass
        # 접속 기기 목록(스펙 2026-10-13 §6) — 메인 서버 등록부 스냅샷을 그대로(dict 항목만). 없거나 형식이 다르면 [].
        if isinstance(hb, dict) and isinstance(hb.get("clients"), list):
            out["client_list"] = [c for c in hb["clients"] if isinstance(c, dict)]
```

- [ ] **Step 4: 통과 확인**

Run: `cd SERVER && PY -m pytest tests/manager/test_manager_app.py -k "server_runtime" -q`
Expected: 기존 runtime 테스트 3개 + 새 1개 PASS.

- [ ] **Step 5: 커밋**

```bash
cd ROOT && git add OpenMascotAI_Server/Core/manager/routes/system.py OpenMascotAI_Server/tests/manager/test_manager_app.py
git commit -F <메시지 파일>
```
메시지: `feat(manager): /api/server/runtime에 client_list — 메인 서버 /hb/state clients 전달(dict 항목만, 없으면 [])`

---

### Task 4: 웹 UI — "접속:" 행 + 풍선 + i18n

**Files:**
- Modify: `SERVER/Ui/web/js/tabs/monitoring.js` (템플릿 약 206~208줄, `renderRuntime` 약 586~600줄)
- Modify(도구로): `SERVER/Ui/web/i18n/en.json`
- Test: `SERVER/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 정적 계약 테스트**

`SERVER/tests/manager/test_web_ui_static.py`의 `test_monitoring_shows_gpu_load_clients_model_and_pinned_diagnosis` 바로 뒤에 추가:

```python


def test_monitoring_lists_connected_clients_under_the_lamps():
    """스펙 2026-10-13 §7: 실행 정보 줄 아래 "접속:" 행 — client_list를 그리고, 기기 이름은 textContent·title로만(innerHTML 금지),
    비면 행을 숨긴다. 시간 문구는 방금/N분/N시간/N일."""
    mon = _read("tabs/monitoring.js")
    assert 'id="mon-clients-row" hidden' in mon and 'id="mon-clients"' in mon
    assert "d.client_list" in _fn_body(mon, "function renderRuntime(")
    rc = _fn_body(mon, "function renderClients(")
    assert "textContent" in rc and 'setAttribute("title"' in rc and "innerHTML" not in rc
    assert "row.hidden = true" in rc and "row.hidden = false" in rc and 't("접속:")' in rc
    assert 't("이 컴퓨터")' in _fn_body(mon, "function clientDisplayName(")
    assert 't("글래스")' in _fn_body(mon, "function clientKindLabel(")
    ago = _fn_body(mon, "function connectedAgoText(")
    assert 't("방금 접속")' in ago and 't("{0}분 전 접속"' in ago and 't("{0}시간 전 접속"' in ago and 't("{0}일 전 접속"' in ago
```

- [ ] **Step 2: 실패 확인**

Run: `cd SERVER && PY -m pytest tests/manager/test_web_ui_static.py -k connected_clients -q`
Expected: FAIL — 첫 assert(`mon-clients-row`)에서.

- [ ] **Step 3: 마크업**

`SERVER/Ui/web/js/tabs/monitoring.js` `init`의 템플릿에서 실행 정보 행(아래 "기존")과 `${panelPrefs.autostartRowHtml()}` 사이에 새 행을 넣는다.

기존:
```js
      <div class="row"><span id="mon-runtime" class="muted mon-runtime"></span><span class="spacer"></span>
        <button id="mon-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·OS·GPU·서비스 상태·최근 진단·포트 충돌·DB 상태)을 클립보드에 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="mon-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button></div>
      ${panelPrefs.autostartRowHtml()}
```

바꾼 뒤:
```js
      <div class="row"><span id="mon-runtime" class="muted mon-runtime"></span><span class="spacer"></span>
        <button id="mon-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·OS·GPU·서비스 상태·최근 진단·포트 충돌·DB 상태)을 클립보드에 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="mon-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button></div>
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="muted mon-runtime"
        title="${t("메인 서버에 붙어 있는 기기 — 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>
      ${panelPrefs.autostartRowHtml()}
```

(`[hidden] { display: none !important; }`가 style.css에 있어 `.row`의 flex를 이긴다 — 별도 CSS 불필요.)

- [ ] **Step 4: 그리기 함수**

같은 파일의 `renderRuntime`을 아래로 바꾸고(마지막 두 줄 사이에 `renderClients` 호출 추가, 설명 주석 갱신), 그 바로 뒤에 새 함수 4개를 넣는다. 파일 머리 주석의 "실행 정보(클라이언트 연결 수·올라간 모델·컨텍스트, …)" 뒤에 "그 아래 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 스펙 2026-10-13)"를 덧붙인다.

```js
/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")·클라이언트 연결 수·"접속:" 기기 줄·포트 충돌을 그린다. 서버가 꺼져 있으면 줄을 비운다. */
function renderRuntime(d) {
  const line = document.getElementById("mon-runtime");
  const count = document.getElementById("st-out-count");
  const up = Boolean(d && d.running);
  if (line) {
    const parts = [];
    if (up && d.model) parts.push(t("모델: {0}", d.model));
    if (up && d.context) parts.push(t("컨텍스트 {0} 토큰", fmtInt(d.context)));
    line.textContent = parts.join(" · ");
  }
  if (count) count.textContent = up && d.clients !== null && d.clients !== undefined ? `(${d.clients})` : "";
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
  portConflicts = (d && Array.isArray(d.port_conflicts)) ? d.port_conflicts : [];
  renderDiagnosis();
}

// ── 접속 기기 줄(스펙 2026-10-13 §7) — /api/server/runtime client_list: [{name, kind, host, local, age_sec}] ──────────
/** 접속 시간 문구 — age_sec(초)를 방금/N분 전/N시간 전/N일 전으로. */
function connectedAgoText(sec) {
  const s = Math.max(0, Number(sec) || 0);
  if (s < 60) return t("방금 접속");
  if (s < 3600) return t("{0}분 전 접속", Math.floor(s / 60));
  if (s < 86400) return t("{0}시간 전 접속", Math.floor(s / 3600));
  return t("{0}일 전 접속", Math.floor(s / 86400));
}

/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 글래스, 그 밖은 알 수 없는 기기. */
function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("글래스");
  return t("알 수 없는 기기");
}

/** 표시 이름 — 기기가 보낸 이름, 없으면 글래스는 "글래스"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. */
function clientDisplayName(c) {
  let name = (c && typeof c.name === "string" && c.name) ? c.name
    : (c && c.kind === "glass") ? t("글래스") : ((c && c.host) || t("알 수 없는 기기"));
  if (c && c.local) name += ` (${t("이 컴퓨터")})`;
  return name;
}

/** "접속: 이름 · 이름 …" 줄 — 기기가 보낸 이름은 textContent·title로만 넣는다(LAN 기기 이름이 HTML로 해석되지 않게). 비면 행을 숨긴다. */
function renderClients(list) {
  const row = document.getElementById("mon-clients-row");
  const el = document.getElementById("mon-clients");
  if (!row || !el) return;
  el.replaceChildren();
  if (!list.length) { row.hidden = true; return; }
  el.append(document.createTextNode(t("접속:") + " "));
  list.forEach((c, i) => {
    if (i > 0) el.append(document.createTextNode(" · "));
    const item = document.createElement("span");
    item.className = "mon-client";
    item.textContent = clientDisplayName(c);
    item.setAttribute("title", `${clientKindLabel(c.kind)} · ${c.host || "-"} · ${connectedAgoText(c.age_sec)}`);
    el.append(item);
  });
  row.hidden = false;
}
```

- [ ] **Step 5: 정적 테스트 통과 확인**

Run: `cd SERVER && PY -m pytest tests/manager/test_web_ui_static.py -q`
Expected: 전부 PASS(새 테스트 포함).

- [ ] **Step 6: 번역 보충**

(a) 빠진 키 확인 — Run: `cd ROOT && PY scripts/i18n/i18n_scan.py missing web`
Expected: 출력 JSON 배열에 아래 9개 원문이 들어 있다(다른 키가 섞여 있으면 그건 기존 미번역이라 건드리지 않는다).

(b) 스크래치패드(저장소 밖)에 `i18n-clients.json`을 Write 도구로 만든다:

```json
{
  "접속:": "Connected:",
  "글래스": "Glasses",
  "이 컴퓨터": "this computer",
  "알 수 없는 기기": "unknown device",
  "방금 접속": "connected just now",
  "{0}분 전 접속": "connected {0} min ago",
  "{0}시간 전 접속": "connected {0} h ago",
  "{0}일 전 접속": "connected {0} d ago",
  "메인 서버에 붙어 있는 기기 — 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.": "Devices attached to the main server — the name is the computer name the device sent, or its address if none. Hover a name for the kind, address and connection time."
}
```

(c) Run: `cd ROOT && PY scripts/i18n/i18n_scan.py fill web <스크래치패드>/i18n-clients.json`
Expected: en.json에 9항목이 들어간다(`git diff --stat OpenMascotAI_Server/Ui/web/i18n/en.json`로 확인).

(d) Run: `cd ROOT && PY -m pytest scripts/i18n -q`
Expected: 전부 PASS(감싸기 위반 0, 누락 0).

- [ ] **Step 7: 커밋**

```bash
cd ROOT && git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -F <메시지 파일>
```
메시지: `feat(web): 모니터링 탭 실행 정보 아래 "접속:" 기기 줄 — 이름(이 컴퓨터)·풍선에 종류·주소·접속 시간, textContent로만 그림 + 영어 9문구`

---

### Task 5: PC 클라(Unity) — 접속 URL에 `kind=pc&name=<컴퓨터 이름>`

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ServerUrls.cs` (Build, 약 98~126줄)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs` (BuildUrlsFromSettings, 약 349~356줄)
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Server/ServerUrlsTests.cs`

- [ ] **Step 1: 실패하는 EditMode 테스트**

`ServerUrlsTests.cs`의 `Build_EscapesClientId_AndTreatsNullAsEmpty` 테스트 바로 뒤에 추가:

```csharp
        // 스펙 2026-10-13 §4-1 — 관리 패널 모니터링 탭 "접속:" 줄에 보일 기기 종류·컴퓨터 이름. client_id 뒤에 kind, name 순.
        [Test]
        public void Build_WithKindAndName_AppendsEscapedQuery()
        {
            Assert.That(ServerUrls.Build("h", "1", "cid", "pc", "My PC").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc&name=My%20PC"));
            Assert.That(ServerUrls.Build("h", "1", "cid", " pc ", " DESKTOP-A&B ").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc&name=DESKTOP-A%26B"));
        }

        [Test]
        public void Build_BlankKindOrName_IsOmitted()
        {
            Assert.That(ServerUrls.Build("h", "1", "cid", null, null).Ws, Is.EqualTo("ws://h:1/ws?client_id=cid"));
            Assert.That(ServerUrls.Build("h", "1", "cid", "", "  ").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid"));
            Assert.That(ServerUrls.Build("h", "1", "cid", "pc", null).Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc"));
            Assert.That(ServerUrls.Build("h", "1", "cid", null, "N").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&name=N"));
        }

        [Test]
        public void WithToken_AppendsAfterKindAndName()
        {
            Assert.That(ServerUrls.WithToken("ws://h:1/ws?client_id=c&kind=pc&name=N", "Tok_abcdefghijklmnop"),
                Is.EqualTo("ws://h:1/ws?client_id=c&kind=pc&name=N&token=Tok_abcdefghijklmnop"));
        }
```

- [ ] **Step 2: 구현 — `ServerUrls.Build`**

`ServerUrls.cs`에서 `Build`의 summary와 시그니처, `ws:` 인자를 아래처럼 바꾼다(나머지 본문은 그대로):

```csharp
        /// <summary>ip/port/clientId(+기기 종류·이름)로 URL 묶음을 만든다. 빈 ip/port는 기본값으로, 앞뒤 공백은 잘라낸다. 예외를 던지지 않는다.
        /// kind·name이 공백이 아니면 ws 쿼리에 &amp;kind=·&amp;name=으로 덧붙인다 — 관리 패널 모니터링 탭 "접속:" 줄(스펙 2026-10-13 §4-1).</summary>
        public static ServerUrls Build(string ip, string port, string clientId, string kind = null, string name = null)
        {
            // 신규 설치(빈 settings)에서 인트로 HealthUrl과 같은 규칙으로 로컬 서버에 폴백 — 빈 값이면 "ws://:/ws"가 되어
            // Uri 예외 → ConnectLoop가 조용히 재시도만 반복(메인 씬 영구 미연결)하던 불일치 방지.
            if (string.IsNullOrWhiteSpace(ip)) ip = DefaultIp; else ip = ip.Trim();
            if (string.IsNullOrWhiteSpace(port)) port = DefaultPort; else port = port.Trim();
            string audioBase;
            try
            {
                audioBase = $"http://{ip}:{(int.Parse(port) + 1).ToString()}/audio/";
            }
            catch
            {
                audioBase = "";
            }
            var ws = $"ws://{ip}:{port}/ws?client_id={Uri.EscapeDataString(clientId ?? "")}";
            if (!string.IsNullOrWhiteSpace(kind)) ws += "&kind=" + Uri.EscapeDataString(kind.Trim());
            if (!string.IsNullOrWhiteSpace(name)) ws += "&name=" + Uri.EscapeDataString(name.Trim());
            return new ServerUrls(
                ws: ws,
                audioBase: audioBase,
                restart: $"http://{ip}:{port}/restart",
                health: $"http://{ip}:{port}/health",
                uploadImage: $"http://{ip}:{port}/upload/image",
                asr: $"http://{ip}:{port}/asr",
                asrStatus: $"http://{ip}:{port}/asr/status",
                speakerEnroll: $"http://{ip}:{port}/asr/speaker/enroll",
                speakerCalibrate: $"http://{ip}:{port}/asr/speaker/calibrate",
                speakerDelete: $"http://{ip}:{port}/asr/speaker");
        }
```

`Ws` 프로퍼티 summary도 `ws://ip:port/ws?client_id=…(&kind=…&name=…) — WebSocket 접속 주소.`로 고친다.

- [ ] **Step 3: 구현 — `ServerClient.BuildUrlsFromSettings`**

`ServerClient.cs`에서 `var u = ServerUrls.Build(S.Current.server.ip, S.Current.server.port, _clientId);` 줄을 아래로 바꾼다:

```csharp
            // 관리 패널 모니터링 탭 "접속:" 줄에 보일 기기 종류·이름(스펙 2026-10-13 §4-2). 컴퓨터 이름은 비밀값이 아니라
            // 접속 토큰과 달리 URL 묶음에 실어도 된다. 빈 값·unsupportedIdentifier면 생략(서버가 접속 주소로 메운다).
            var deviceName = SystemInfo.deviceName;
            if (string.IsNullOrWhiteSpace(deviceName) || deviceName == SystemInfo.unsupportedIdentifier) deviceName = null;
            var u = ServerUrls.Build(S.Current.server.ip, S.Current.server.port, _clientId, "pc", deviceName);
```

`_clientId` 필드 주석 줄(약 169줄) 뒤쪽에 ` 접속 URL에는 kind=pc·name=컴퓨터 이름도 싣는다(스펙 2026-10-13).`를 덧붙인다.

- [ ] **Step 4: 배치 EditMode 테스트(에디터를 닫은 상태에서)**

PowerShell:
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Server.Protocol.Tests.ServerUrlsTests" -testResults "<스크래치패드>\serverurls.xml" -logFile "<스크래치패드>\unity-serverurls.log" -quit
Select-String -Path "<스크래치패드>\serverurls.xml" -Pattern '<test-run ' | Select-Object -First 1
```
Expected: `result="Passed"`, `failed="0"`, `total`은 기존 ServerUrlsTests 수 + 3. 결과 XML이 없으면 로그에서 `error CS`를 찾는다(컴파일 오류 0이어야 한다). 3~5분 걸린다(timeout 600000).

- [ ] **Step 5: 커밋**

```bash
cd ROOT && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/ServerUrls.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.cs OpenMascotAI_Client/Assets/Tests/EditMode/Server/ServerUrlsTests.cs
git commit -F <메시지 파일>
```
메시지: `feat(client): 접속 URL에 kind=pc·name=컴퓨터 이름(SystemInfo.deviceName) — 관리 패널 접속 기기 줄용, 빈 값은 생략 + EditMode 3건`

---

### Task 6: 설명서(한·영) — 모니터링 괄호 숫자 설명 보강, 개인정보 페이지 한 문단

**Files:**
- Modify: `docs/manual/ko/server/monitoring.md` (79줄), `docs/manual/en/server/monitoring.md` (79줄)
- Modify: `docs/manual/ko/privacy.md` ("컴퓨터 안에서의 통신" 절, 52줄 "**새로 설치하면 3545와 3546도 …**" 문단 뒤), `docs/manual/en/privacy.md` ("Traffic inside the computer" 절, 52줄 "**On a fresh install, …**" 문단 뒤)

- [ ] **Step 1: 모니터링 페이지(한)**

`docs/manual/ko/server/monitoring.md` 79줄

기존:
```
서버가 켜져 있으면 **클라이언트 연결** 옆 괄호에 지금 붙어 있는 캐릭터 앱 수가 나오고, 표시등 아래 줄에 올라간 모델 파일 이름과 컨텍스트 크기가 나옵니다.
```
바꾼 뒤:
```
서버가 켜져 있으면 **클라이언트 연결** 옆 괄호에 지금 붙어 있는 캐릭터 앱 수가 나오고, 표시등 아래 줄에 올라간 모델 파일 이름과 컨텍스트 크기가 나옵니다. 그 아래 **접속:** 줄에는 붙어 있는 기기가 컴퓨터 이름으로 나열됩니다. 이 컴퓨터에서 붙은 것은 뒤에 `(이 컴퓨터)` 가 붙고, 이름을 보내지 않는 기기는 접속 주소로, 안경은 `글래스` 로 나옵니다. 이름에 마우스를 올리면 종류·주소·접속한 지 얼마나 됐는지가 보입니다.
```

- [ ] **Step 2: 모니터링 페이지(영)**

`docs/manual/en/server/monitoring.md` 79줄

기존:
```
While the server is on, the number of attached character apps appears in brackets next to **Client connection**, and the line under the lights shows the loaded model file and the context size.
```
바꾼 뒤:
```
While the server is on, the number of attached character apps appears in brackets next to **Client connection**, and the line under the lights shows the loaded model file and the context size. Below it, a **Connected:** line lists the attached devices by computer name. A device on this computer gets `(this computer)` after its name, a device that sends no name shows its address, and the glasses show as `Glasses`. Hover a name to see the kind, the address and how long ago it connected.
```

- [ ] **Step 3: 개인정보 페이지(한)**

`docs/manual/ko/privacy.md`에서 "**새로 설치하면 3545와 3546도 이 컴퓨터에서만 받습니다.** … 관리 패널은 항상 이 컴퓨터에서만 열립니다." 문단 바로 뒤(빈 줄 한 줄 띄워)에 추가:

```
클라이언트는 접속할 때 기기를 구분하는 고유 식별자와 함께 **컴퓨터 이름** 을 서버에 보냅니다. 컴퓨터 이름은 관리 패널 모니터링 탭의 **접속:** 줄에 어느 기기가 붙어 있는지 보이기 위한 것이고, 서버는 연결이 살아 있는 동안만 기억합니다.
```

- [ ] **Step 4: 개인정보 페이지(영)**

`docs/manual/en/privacy.md` 52줄 — "**On a fresh install, 3545 and 3546 also accept only this computer.** …"로 시작해 "The control panel only ever opens on this computer."로 끝나는 문단 — 바로 뒤(빈 줄 한 줄 띄워)에 추가:

```
When it connects, the client sends the server a device identifier together with the **computer name**. The computer name exists so the **Connected:** line on the control panel's Monitoring tab can show which device is attached; the server keeps it only while the connection is alive.
```

- [ ] **Step 5: 검사기**

Run: `cd ROOT && PY scripts/docs/check_manual.py docs/manual/ko && PY scripts/docs/check_manual.py docs/manual/en`
Expected: 두 번 모두 문제 없음(종료 코드 0). 설명서 검사기 자체 테스트도: `PY -m pytest scripts/docs -q` PASS.

- [ ] **Step 6: 커밋**

```bash
cd ROOT && git add docs/manual/ko/server/monitoring.md docs/manual/en/server/monitoring.md docs/manual/ko/privacy.md docs/manual/en/privacy.md
git commit -F <메시지 파일>
```
메시지: `docs(manual): 모니터링 "접속:" 기기 줄 설명(한·영) + 개인정보 페이지에 컴퓨터 이름 전송 한 문단`

---

### Task 7: 전체 검증·병합

- [ ] **Step 1: 서버 전체 테스트**

Run: `cd SERVER && PY -m pytest -q -x` (pytest-timeout은 설치돼 있지 않다 — 옵션 없이; 몇 분 걸리므로 timeout 600000)
Expected: 전부 PASS. 실패가 있으면 이 작업이 건드린 파일과 관련 있는지 먼저 본다(관련 없으면 기존 결함 — 보고만).

- [ ] **Step 2: i18n·설명서 게이트 재확인**

Run: `cd ROOT && PY -m pytest scripts/i18n scripts/docs -q`
Expected: PASS.

- [ ] **Step 3: main 병합**

```bash
cd ROOT && git checkout main && git merge --no-ff feat/connected-clients-list -F <메시지 파일>
git branch -d feat/connected-clients-list
git log --oneline -8
```
병합 메시지: `merge: 접속한 기기 목록 표시 — 모니터링 탭 "접속:" 줄(스펙 2026-10-13)`. 푸시는 사용자가 정한다(묻지 말고 보고에 "미푸시"로 적는다).

- [ ] **Step 4: 사용자 보고에 넣을 실측 점검표(스펙 §10)**

1. 서버 PC 혼자: "접속: <컴퓨터 이름> (이 컴퓨터)".
2. 다른 PC/홀로그램 미니 PC: 그 컴퓨터 이름, 풍선 "PC · 192.168.x.x · N분 전 접속".
3. 글래스: "글래스", 풍선에 주소.
4. 클라를 끄면 5초 안에 사라지고 모두 끊기면 줄 숨김.
5. 영어 패널: "Connected: … (this computer)".

---

## 자체 점검

- 스펙 §4 → Task 5, §5 → Task 1·2, §6 → Task 2·3, §7 → Task 4, §8 → Task 6, §9 → 각 Task의 테스트 단계, §10 → Task 7 Step 4. 누락 없음.
- 이름 일관성: `clean_name`·`resolve_kind`·`is_loopback`·`snapshot`(Task 1) ↔ Task 2 테스트·구현; `client_list`(Task 3) ↔ Task 4 `d.client_list`; `renderClients`·`connectedAgoText`·`clientKindLabel`·`clientDisplayName`(Task 4 구현) ↔ 정적 테스트의 `_fn_body` 머리; `Build(ip, port, clientId, kind, name)`(Task 5).
- 자리표시자 없음. 모든 코드 단계에 코드가 있고, 모든 실행 단계에 명령과 기대 결과가 있다.
