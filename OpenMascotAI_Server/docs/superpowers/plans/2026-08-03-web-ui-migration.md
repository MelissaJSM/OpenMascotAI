# Lucia 관리 UI 웹 전환 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** PyQt5 관리 UI를 pywebview + 로컬 FastAPI + 순수 HTML/CSS/JS로 전면 재작성하고 PyQt5 의존성을 제거한다.

**Architecture:** 새 진입점 `lucia_manager.py`가 관리용 FastAPI 서버(127.0.0.1 전용 포트)를 스레드로 띄우고 pywebview 창(실패 시 브라우저 폴백)으로 그 페이지를 연다. 관리 서버는 메인 Lucia 서버·llama-server·GptSoVits를 asyncio 자식 프로세스로 기동/감시하며, 명령은 REST, 실시간 이벤트(로그/상태/다운로드/GPU)는 WebSocket `/ws` 단일 채널로 흐른다. 기능은 기존 PyQt5 UI와 1:1 이전이 원칙이다.

**Tech Stack:** FastAPI(설치됨 0.136), uvicorn, httpx(0.28), asyncio.subprocess, pywebview(신규 설치), 순수 HTML/CSS/JS(ES 모듈, 빌드 도구 없음).

**전제 사항:**
- 스펙: `docs/superpowers/specs/2026-08-03-web-ui-migration-design.md`
- 이 리포는 홈 디렉터리가 git 루트다. `git add`는 반드시 cwd 기준 상대 경로만 사용한다. git 명령은 느릴 수 있으니 타임아웃을 3분 이상으로 준다.
- 테스트 실행은 프로젝트 루트(`C:\Users\USERNAME\Documents\GitHub\Lucia_backup`)에서 `python -m pytest`.
- 기존 578개 테스트는 마지막 정리 태스크(Task 17) 전까지 전부 통과 상태를 유지해야 한다(기존 PyQt5 UI 병행 동작 원칙).
- pytest-asyncio는 설치를 가정하지 않는다. async 코드 테스트는 `asyncio.run(...)` 헬퍼로 작성한다.

## 파일 구조 (완성 시점)

```
Core/manager/                     ← 관리 서버 백엔드 (전부 신규)
  __init__.py
  event_bus.py        WS 이벤트 허브 (스레드 안전 publish, log 재생 버퍼)
  log_bus.py          logging.Handler → 이벤트 버스 (SUCCESS_LEVEL 이관)
  output_pipeline.py  자식 프로세스 출력 정화·링버퍼·로그 라우팅 (순수 로직)
  registry.py         모델/필수 파일 레지스트리 (Ui/model_registrys.py 이동)
  downloads.py        HF 리포/아카이브 다운로드 잡 + DownloadManager
  config_service.py   config.json 입출력, DB 키 정규화, GPU 구성 검증
  browse.py           웹 파일 선택기용 디렉터리 목록 API 로직
  supervisor.py       자식 프로세스 기동/감시/헬스 폴링 (server_control.py 포팅)
  startup_checks.py   기동 시 필수 파일 점검 + llama.cpp 업데이트 확인
  app.py              관리용 FastAPI 앱 (REST + /ws + 정적 서빙)
Ui/web/                           ← 프런트 정적 파일 (전부 신규)
  index.html
  css/style.css
  js/api.js  js/ws.js  js/main.js  js/filepicker.js
  js/tabs/monitoring.js  llm.js  ttsfilter.js  character.js  library.js  sql.js
  img/sample.png  img/gpu.png     (Ui/에서 복사)
lucia_manager.py                  ← 새 진입점 (ui_main.py 대체)
tests/manager/                    ← 신규 테스트 (test_event_bus.py 등)
```

삭제 대상(Task 17): `ui_main.py`, `Ui/*.py` 전부, `Ui/untitled.ui`, 기존 Qt 결합 테스트 일부.

---

### Task 1: 이벤트 버스 (`Core/manager/event_bus.py`)

**Files:**
- Create: `Core/manager/__init__.py` (빈 파일)
- Create: `Core/manager/event_bus.py`
- Create: `tests/manager/__init__.py` (빈 파일)
- Test: `tests/manager/test_event_bus.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_event_bus.py
import asyncio
import threading

from Core.manager.event_bus import EventBus


def test_publish_reaches_subscriber():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        q = bus.subscribe()
        bus.publish("status", {"overall": "stopped"})
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev == {"type": "status", "payload": {"overall": "stopped"}}
    asyncio.run(run())


def test_log_events_replay_to_late_subscriber():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        bus.publish("log", {"message": "early"})
        await asyncio.sleep(0)  # call_soon_threadsafe 소화
        q = bus.subscribe()     # 늦게 구독해도 log는 재생된다
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev["payload"]["message"] == "early"
    asyncio.run(run())


def test_non_log_events_do_not_replay():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        bus.publish("gpu", {"list": []})
        await asyncio.sleep(0)
        q = bus.subscribe()
        assert q.empty()
    asyncio.run(run())


def test_publish_from_worker_thread():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        q = bus.subscribe()
        t = threading.Thread(target=bus.publish, args=("log", {"message": "from-thread"}))
        t.start(); t.join()
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev["payload"]["message"] == "from-thread"
    asyncio.run(run())


def test_publish_before_bind_does_not_crash():
    bus = EventBus()
    bus.publish("log", {"message": "no-loop"})  # 루프 없이도 예외 없어야 함


def test_unsubscribe_stops_delivery():
    async def run():
        bus = EventBus()
        bus.bind_loop(asyncio.get_running_loop())
        q = bus.subscribe()
        bus.unsubscribe(q)
        bus.publish("status", {})
        await asyncio.sleep(0)
        assert q.empty()
    asyncio.run(run())
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/manager/test_event_bus.py -v`
Expected: FAIL — `ModuleNotFoundError: No module named 'Core.manager'`

- [ ] **Step 3: 구현**

```python
# Core/manager/event_bus.py
# ──────────────────────────────────────────────────────────────────────────────
# 관리 서버의 실시간 이벤트 허브. WS 접속자마다 구독 큐를 하나씩 받고,
# publish()는 어느 스레드에서 불려도 안전하다 (call_soon_threadsafe).
# log 이벤트는 재생 버퍼에 보관해 접속 이전 로그도 새 구독자에게 전달한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
from collections import deque

REPLAY_TYPES = ("log",)
REPLAY_MAX = 500        # 재생 버퍼 보관 이벤트 수
QUEUE_MAX = 2000        # 구독자별 큐 상한 — 밀린 구독자는 이벤트 유실을 허용한다


class EventBus:
    def __init__(self):
        self._loop: asyncio.AbstractEventLoop | None = None
        self._subs: set[asyncio.Queue] = set()
        self._replay: deque = deque(maxlen=REPLAY_MAX)
        self._lock = threading.Lock()

    def bind_loop(self, loop: asyncio.AbstractEventLoop) -> None:
        """앱 기동 시 uvicorn 이벤트 루프를 연결한다. 연결 전 publish는 재생 버퍼에만 쌓인다."""
        self._loop = loop

    def subscribe(self) -> asyncio.Queue:
        """(이벤트 루프 안에서 호출) 새 구독 큐를 만들고 log 재생 버퍼를 먼저 채워 돌려준다."""
        q: asyncio.Queue = asyncio.Queue(maxsize=QUEUE_MAX)
        with self._lock:
            for ev in self._replay:
                q.put_nowait(ev)
            self._subs.add(q)
        return q

    def unsubscribe(self, q: asyncio.Queue) -> None:
        with self._lock:
            self._subs.discard(q)

    def publish(self, type_: str, payload: dict) -> None:
        """모든 구독자에게 이벤트를 전달한다. 어느 스레드에서든 호출 가능."""
        ev = {"type": type_, "payload": payload}
        with self._lock:
            if type_ in REPLAY_TYPES:
                self._replay.append(ev)
        loop = self._loop
        if loop is None or loop.is_closed():
            return
        loop.call_soon_threadsafe(self._fanout, ev)

    def _fanout(self, ev: dict) -> None:
        with self._lock:
            subs = list(self._subs)
        for q in subs:
            try:
                q.put_nowait(ev)
            except asyncio.QueueFull:
                pass  # 소비가 멎은 구독자 — 유실 허용 (WS 끊김 시 정리됨)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/manager/test_event_bus.py -v`
Expected: 6 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/__init__.py Core/manager/event_bus.py tests/manager/__init__.py tests/manager/test_event_bus.py
git commit -m "feat: 관리 서버 이벤트 버스 — 스레드 안전 publish + log 재생 버퍼"
```

---

### Task 2: 로그 브리지 (`Core/manager/log_bus.py`)

기존 `Ui/qt_log_handler.py`의 대체. SUCCESS_LEVEL(25)과 레벨→스타일 매핑을 CSS 클래스명으로 이관한다.

**Files:**
- Create: `Core/manager/log_bus.py`
- Test: `tests/manager/test_log_bus.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_log_bus.py
import logging

from Core.manager.log_bus import SUCCESS_LEVEL, BusLogHandler, level_class, setup_manager_loggers


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


def test_level_class_mapping():
    assert level_class(logging.CRITICAL) == "log-critical"
    assert level_class(logging.ERROR) == "log-error"
    assert level_class(logging.WARNING) == "log-warning"
    assert level_class(SUCCESS_LEVEL) == "log-success"
    assert level_class(logging.INFO) == "log-info"
    assert level_class(logging.DEBUG) == "log-debug"


def test_handler_publishes_formatted_record():
    bus = FakeBus()
    h = BusLogHandler(bus, channel="system")
    h.setFormatter(logging.Formatter("[%(name)s] %(message)s"))
    rec = logging.LogRecord("system", logging.ERROR, __file__, 1, "boom", None, None)
    h.emit(rec)
    assert bus.events == [("log", {
        "channel": "system", "level": logging.ERROR,
        "css": "log-error", "message": "[system] boom",
    })]


def test_setup_attaches_system_and_llm_loggers():
    bus = FakeBus()
    setup_manager_loggers(bus)
    logging.getLogger("system").info("hello-system")
    logging.getLogger("llm").warning("hello-llm")
    channels = [p["channel"] for _, p in bus.events]
    assert "system" in channels and "llm" in channels
    # 중복 부착 방지: 두 번 불러도 핸들러가 늘지 않는다
    n = len(logging.getLogger("system").handlers)
    setup_manager_loggers(bus)
    assert len(logging.getLogger("system").handlers) == n
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/manager/test_log_bus.py -v`
Expected: FAIL — ModuleNotFoundError

- [ ] **Step 3: 구현**

```python
# Core/manager/log_bus.py
# ──────────────────────────────────────────────────────────────────────────────
# logging → 이벤트 버스 브리지 (Ui/qt_log_handler.py 대체).
# 레벨별 색은 프런트 CSS 클래스(log-*)가 담당한다.
# ──────────────────────────────────────────────────────────────────────────────
import logging

# INFO(20)와 WARNING(30) 사이의 성공 레벨 — 로그창에서 초록 계열로 렌더링된다.
SUCCESS_LEVEL = 25
logging.addLevelName(SUCCESS_LEVEL, "SUCCESS")

_FMT = logging.Formatter("[%(asctime)s][%(name)s][%(levelname)s] %(message)s", "%H:%M:%S")


def level_class(levelno: int) -> str:
    """로그 레벨 → 프런트 CSS 클래스명."""
    if levelno >= logging.CRITICAL: return "log-critical"
    if levelno >= logging.ERROR: return "log-error"
    if levelno >= logging.WARNING: return "log-warning"
    if levelno == SUCCESS_LEVEL: return "log-success"
    if levelno == logging.DEBUG: return "log-debug"
    return "log-info"


class BusLogHandler(logging.Handler):
    """로그 레코드를 이벤트 버스 log 이벤트로 발행한다. 어떤 실패도 밖으로 전파하지 않는다."""

    def __init__(self, bus, channel: str, level=logging.NOTSET):
        super().__init__(level=level)
        self.bus = bus
        self.channel = channel

    def emit(self, record: logging.LogRecord):
        try:
            self.bus.publish("log", {
                "channel": self.channel,
                "level": record.levelno,
                "css": level_class(record.levelno),
                "message": self.format(record),
            })
        except Exception:
            self.handleError(record)


def setup_manager_loggers(bus) -> None:
    """system/llm 두 로거에 버스 핸들러를 부착한다 (ui_main._init_logging 대체).
    이미 부착돼 있으면 건너뛴다 (테스트 재호출 안전)."""
    for name in ("system", "llm"):
        lg = logging.getLogger(name)
        lg.setLevel(logging.INFO)
        lg.propagate = False
        if not any(isinstance(h, BusLogHandler) for h in lg.handlers):
            h = BusLogHandler(bus, channel=name)
            h.setFormatter(_FMT)
            lg.addHandler(h)
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/manager/test_log_bus.py -v` → 3 passed
주의: `setup_manager_loggers`는 전역 로거를 건드린다. 기존 테스트 전체(`python -m pytest tests/ -q`)도 한 번 돌려 로거 충돌이 없는지 확인한다(기존 `Ui/qt_log_handler.py`도 SUCCESS_LEVEL=25를 등록하므로 `addLevelName` 중복은 무해하다).

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/log_bus.py tests/manager/test_log_bus.py
git commit -m "feat: 로그 → 이벤트 버스 브리지 (SUCCESS_LEVEL·레벨 CSS 클래스 이관)"
```

---

### Task 3: 출력 파이프라인 (`Core/manager/output_pipeline.py`)

`Ui/server_control.py`의 `_ingest_output`/`_flush_pending_output`/`_emit_output_chunk`(줄 607~665)와 `NOISY_KEYWORDS`(줄 39~52)의 순수 로직 포팅. QProcess sender 대신 프로세스 이름별 인스턴스로 만든다.

**Files:**
- Create: `Core/manager/output_pipeline.py`
- Test: `tests/manager/test_output_pipeline.py`
- 참고: 기존 테스트 `tests/test_server_control.py`에 같은 로직의 케이스가 있다 — 기대 동작이 애매하면 그쪽을 참조한다.

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_output_pipeline.py
import logging

from Core.manager.output_pipeline import OutputPipeline


class ListHandler(logging.Handler):
    def __init__(self):
        super().__init__()
        self.records = []
    def emit(self, record): self.records.append(record)


def make_pipeline(name="llm"):
    sys_h, llm_h = ListHandler(), ListHandler()
    sys_lg = logging.getLogger(f"test.pipeline.sys.{name}")
    llm_lg = logging.getLogger(f"test.pipeline.llm.{name}")
    for lg, h in ((sys_lg, sys_h), (llm_lg, llm_h)):
        lg.handlers = [h]; lg.setLevel(logging.DEBUG); lg.propagate = False
    p = OutputPipeline(prefix=f"[{name}-proc]", logger=sys_lg, logger_llm=llm_lg)
    return p, sys_h, llm_h


def test_split_chunks_reassemble_lines():
    p, sys_h, _ = make_pipeline()
    p.feed("에러 발".encode("utf-8")[:7])           # 멀티바이트 문자 중간 절단
    p.feed("에러 발".encode("utf-8")[7:] + b"\n")
    assert len(sys_h.records) == 1
    assert "에러 발" in sys_h.records[0].getMessage()


def test_cr_only_is_line_boundary():
    p, sys_h, _ = make_pipeline()
    p.feed(b"progress 10%\rprogress 20%\r")
    assert len(sys_h.records) == 2


def test_noisy_lines_hidden_but_kept_in_ring():
    p, sys_h, _ = make_pipeline()
    p.feed(b"GET /health 200\nreal error line\n")
    assert len(sys_h.records) == 1                      # 표시는 1줄만
    assert len(p.recent) == 2                           # 링버퍼에는 둘 다


def test_flush_emits_tail_without_newline():
    p, sys_h, _ = make_pipeline()
    p.feed(b"crashed without newline")
    assert len(sys_h.records) == 0
    p.flush()
    assert len(sys_h.records) == 1


def test_llm_lines_route_to_llm_logger():
    p, sys_h, llm_h = make_pipeline()
    p.feed("🔸 생성 시작\n".encode("utf-8"))
    assert len(llm_h.records) == 1 and len(sys_h.records) == 0


def test_error_line_classified_as_error_level():
    p, sys_h, _ = make_pipeline()
    p.feed(b"error: something failed\n")
    assert sys_h.records[0].levelno >= logging.ERROR


def test_pathological_64kb_without_newline_flushes():
    p, sys_h, _ = make_pipeline()
    p.feed(b"x" * 70000)
    assert len(sys_h.records) >= 1                      # 통째로 밀어냄
    assert p.pending == b""
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/manager/test_output_pipeline.py -v`
Expected: FAIL — ModuleNotFoundError

- [ ] **Step 3: 구현**

`NOISY_KEYWORDS` 튜플은 `Ui/server_control.py` 줄 39~52에서 주석 포함 그대로 복사한다.

```python
# Core/manager/output_pipeline.py
# ──────────────────────────────────────────────────────────────────────────────
# 자식 프로세스 출력 바이트를 줄 단위로 재조립해 정화(NUL/ANSI)·분류·기록한다.
# Ui/server_control.py의 _ingest_output/_emit_output_chunk 로직 포팅 (순수 로직).
# 진단 링버퍼(recent)에는 표시 필터와 무관하게 정화된 전 줄이 보존된다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
from collections import deque
from datetime import datetime

import pytz

from Core.failure_diagnosis import classify_line
from Core.process_utils import sanitize_process_output

NOISY_KEYWORDS = (
    # …Ui/server_control.py 줄 39~52의 튜플 내용을 주석 포함 그대로 복사…
)

_TZ = pytz.timezone("Asia/Seoul")
PENDING_MAX = 65536  # 줄 경계 없이 이 크기를 넘으면 병리적 출력로 보고 통째로 밀어낸다


class OutputPipeline:
    def __init__(self, prefix: str, logger: logging.Logger,
                 logger_llm: logging.Logger, ring_maxlen: int = 200):
        self.prefix = prefix          # "[main]" / "[llm-proc]" / "[tts-proc]"
        self.logger = logger
        self.logger_llm = logger_llm
        self.pending = b""            # 개행으로 끝나지 않은 출력 꼬리
        self.recent: deque[str] = deque(maxlen=ring_maxlen)  # 진단용 링버퍼

    def reset(self):
        """새 기동 전 호출 — 이전 세션 출력이 새 진단을 오염시키지 않게 한다."""
        self.pending = b""
        self.recent.clear()

    def feed(self, raw: bytes) -> None:
        buf = self.pending + raw
        self.pending = b""
        nl = max(buf.rfind(b"\n"), buf.rfind(b"\r"))
        if nl < 0:
            if len(buf) > PENDING_MAX:
                self._emit(buf)
                return
            self.pending = buf
            return
        self.pending = buf[nl + 1:]
        self._emit(buf[:nl + 1])

    def flush(self) -> None:
        """종료 직전 개행 없이 남은 마지막 조각을 밀어낸다 — 크래시 메시지 보존."""
        tail, self.pending = self.pending, b""
        if tail.strip():
            self._emit(tail)

    def _emit(self, chunk: bytes) -> None:
        data = sanitize_process_output(chunk)
        if not data.strip():
            return
        for line in data.splitlines():
            if not line.strip():
                continue
            self.recent.append(line)
            if any(k in line for k in NOISY_KEYWORDS):
                continue
            now = datetime.now(_TZ).strftime("[%Y-%m-%d %H:%M:%S] ")
            level = classify_line(line) or logging.INFO
            if "🔸" in line or "🔹" in line or line.startswith(("[llm]", "[LLM]")):
                self.logger_llm.log(level, now + line)
            else:
                self.logger.log(level, f"{now}{self.prefix} {line}")
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/manager/test_output_pipeline.py -v` → 7 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/output_pipeline.py tests/manager/test_output_pipeline.py
git commit -m "feat: 프로세스 출력 파이프라인 — 청크 재조립·정화·링버퍼·로그 라우팅 포팅"
```

---

### Task 4: 레지스트리 이동 (`Core/manager/registry.py`)

`Ui/model_registrys.py`를 Core로 옮기고 기존 파일은 재수출 셔틀로 남긴다(기존 UI·테스트 무변경 동작).

**Files:**
- Create: `Core/manager/registry.py` — `Ui/model_registrys.py` 전체 내용을 그대로 복사 (모듈 주석의 경로 언급만 갱신)
- Modify: `Ui/model_registrys.py` — 전체 내용을 아래로 교체
- Test: 기존 `tests/test_model_registrys.py`가 그대로 통과하는지로 검증 (+ 신규 임포트 확인 테스트)

- [ ] **Step 1: Core/manager/registry.py 생성**

`Ui/model_registrys.py`의 전체 내용(107줄)을 그대로 복사해 만든다. 변경 사항 없음.

- [ ] **Step 2: Ui/model_registrys.py를 셔틀로 교체**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/model_registrys.py
# [이행 셔틀] 실제 구현은 Core/manager/registry.py로 이동했다.
# 웹 UI 전환 완료 시 이 파일은 삭제된다.
# ──────────────────────────────────────────────────────────────────────────────
from Core.manager.registry import (  # noqa: F401
    ModelRegistry, EssentialItem,
    build_default_registry, build_essential_registry,
    GPTSOVITS_URL, FFMPEG_URL, EMOTION_REPO, ROUTER_REPO,
)
```

- [ ] **Step 3: 검증 테스트 추가 및 실행**

```python
# tests/manager/test_registry.py
def test_registry_importable_from_core():
    from Core.manager.registry import build_default_registry, build_essential_registry
    reg = build_default_registry()
    assert len(reg.items) == 5 and all(k.startswith("Gemma4_") for k in reg.items)
    items = build_essential_registry(system="Windows")
    assert [i.key for i in items] == ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Router"]


def test_ui_shim_reexports_same_objects():
    import Ui.model_registrys as old
    import Core.manager.registry as new
    assert old.build_default_registry is new.build_default_registry
```

Run: `python -m pytest tests/manager/test_registry.py tests/test_model_registrys.py tests/test_download_controller_essentials.py -v`
Expected: 전부 PASS (기존 테스트 무변경 통과 = 셔틀 정상)

- [ ] **Step 4: 커밋**

```bash
git add Core/manager/registry.py Ui/model_registrys.py tests/manager/test_registry.py
git commit -m "refactor: 모델/필수 파일 레지스트리를 Core/manager/registry.py로 이동 (Ui는 셔틀)"
```

---

### Task 5: 다운로드 잡 (`Core/manager/downloads.py`)

`Ui/download_task.py` + `Ui/archive_download_task.py` + `Ui/download_controller.py`의 위젯 결합을 걷어내고 이벤트 버스 보고형으로 포팅. 동기 다운로드 루프는 유지하되(스레드에서 실행) `QCoreApplication.processEvents()` 호출만 제거한다.

**Files:**
- Create: `Core/manager/downloads.py`
- Test: `tests/manager/test_downloads.py`

**설계 계약:**
- `download_progress` 이벤트 payload: `{key, running, done, error, pct, received, total, speed_bps, eta_s, status_text}` (없는 값은 None/0)
- 취소는 `threading.Event` — 다운로드 루프가 청크마다 검사
- HF 잡의 저장 경로 규칙은 `Ui/download_task.py` 줄 27~38 그대로 (Emotion/Router → server_config 상수, Gemma → `<save_dir>/LLM/<key>`)
- 아카이브 잡의 .part → rename, 크기 일치 스킵, 손상본 삭제, tmp 원자 해제, BadZipFile 삭제 규칙은 `Ui/archive_download_task.py` 줄 137~292 그대로
- llama.cpp latest_release 배선(provider/already_installed/on_complete)은 `Ui/download_controller.py` 줄 186~248 그대로 — 라벨 갱신은 `report()` 호출로 치환

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_downloads.py
import threading

import Core.manager.downloads as dl
from Core.manager.downloads import ArchiveJob, DownloadManager, HfRepoJob


class FakeBus:
    def __init__(self): self.events = []
    def publish(self, type_, payload): self.events.append((type_, payload))


def test_hf_job_reports_missing_repo_id():
    bus = FakeBus()
    job = HfRepoJob(bus=bus, key="Gemma4_e2b", repo_id="", save_dir="X:/nope")
    job.run()
    last = bus.events[-1][1]
    assert last["running"] is False and "미업로드" in last["status_text"]


def test_hf_job_downloads_files(tmp_path, monkeypatch):
    bus = FakeBus()

    class FakeSibling:
        def __init__(self, name, size): self.rfilename, self.size = name, size
    class FakeInfo:
        siblings = [FakeSibling("a.bin", 3), FakeSibling("sub/b.bin", 3)]
    class FakeApi:
        def model_info(self, repo_id, files_metadata, timeout): return FakeInfo()

    monkeypatch.setattr(dl, "HfApi", lambda: FakeApi())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: f"http://x/{filename}")

    class FakeResp:
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield b"abc"
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    job = HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path))
    job.run()
    assert (tmp_path / "Custom" / "a.bin").read_bytes() == b"abc"
    assert (tmp_path / "Custom" / "sub" / "b.bin").read_bytes() == b"abc"
    last = bus.events[-1][1]
    assert last["done"] is True and last["pct"] == 100


def test_hf_job_cancel_removes_folder(tmp_path, monkeypatch):
    bus = FakeBus()

    class FakeSibling:
        def __init__(self): self.rfilename, self.size = "a.bin", 10
    class FakeInfo: siblings = [FakeSibling()]
    class FakeApi:
        def model_info(self, repo_id, files_metadata, timeout): return FakeInfo()
    monkeypatch.setattr(dl, "HfApi", lambda: FakeApi())
    monkeypatch.setattr(dl, "hf_hub_url", lambda repo_id, filename: "http://x/a.bin")

    job = HfRepoJob(bus=bus, key="Custom", repo_id="me/repo", save_dir=str(tmp_path))

    class FakeResp:
        def raise_for_status(self): pass
        def iter_content(self, chunk_size):
            job.cancel()          # 첫 청크 직후 취소
            yield b"ab"
            yield b"cd"
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    job.run()
    assert not (tmp_path / "Custom").exists()          # 잔여 폴더 삭제
    assert "취소" in bus.events[-1][1]["status_text"]


def test_archive_job_downloads_and_extracts(tmp_path, monkeypatch):
    import io, zipfile
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("inner/file.txt", "hello")
    payload = buf.getvalue()

    class FakeResp:
        headers = {"Content-Length": str(len(payload))}
        def raise_for_status(self): pass
        def iter_content(self, chunk_size): yield payload
        def close(self): pass
    monkeypatch.setattr(dl, "http_get_stream", lambda url: FakeResp())

    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"))
    job.run()
    assert (tmp_path / "out" / "inner" / "file.txt").read_text() == "hello"
    assert not (tmp_path / "pkg.zip").exists()         # 해제 후 아카이브 삭제
    assert bus.events[-1][1]["done"] is True


def test_archive_job_skips_when_extract_dir_populated(tmp_path):
    (tmp_path / "out").mkdir(); (tmp_path / "out" / "x").write_text("1")
    bus = FakeBus()
    job = ArchiveJob(bus=bus, key="GptSoVits", url="http://x/pkg.zip",
                     save_dir=str(tmp_path), extract_dir=str(tmp_path / "out"))
    job.run()
    assert "이미 설치" in bus.events[-1][1]["status_text"]


def test_manager_snapshot_and_single_run(tmp_path):
    bus = FakeBus()
    mgr = DownloadManager(bus=bus, save_dir=str(tmp_path))
    snap = mgr.snapshot()
    # QAT 5 + 필수 5 = 10키가 스냅샷에 존재
    assert len(snap) == 10 and "Gemma4_31b" in snap and "LlamaCpp" in snap
    assert mgr.is_running("Gemma4_31b") is False
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/manager/test_downloads.py -v` → FAIL (ModuleNotFoundError)

- [ ] **Step 3: 구현**

핵심 골격 (다운로드 루프 본문은 위 "설계 계약"에 적은 기존 파일 줄 범위를 그대로 이식하되, 위젯 호출→`self.report()`, `processEvents()` 삭제, `requests.get(...)`→`http_get_stream(...)`로 치환):

```python
# Core/manager/downloads.py
# ──────────────────────────────────────────────────────────────────────────────
# 모델/필수 파일 다운로드 잡 (Ui/download_task.py·archive_download_task.py 포팅).
# 잡은 워커 스레드에서 동기로 돌고, 진행 상황은 이벤트 버스로만 보고한다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import platform
import shutil
import threading
import time
import zipfile

import httpx
from huggingface_hub import HfApi, hf_hub_url

import Core.server_config as server_config
from Core.LlamaCpp import binaries, releases
from Core.manager.registry import build_default_registry, build_essential_registry

logger = logging.getLogger("system.manager.downloads")

REQUEST_TIMEOUT = httpx.Timeout(30.0, connect=10.0)   # Ui/utils.REQUEST_TIMEOUT과 동일 취지
REPORT_INTERVAL = 0.5                                  # 진행 보고 최소 간격 (초)


def http_get_stream(url: str):
    """스트리밍 GET — 테스트에서 monkeypatch하는 단일 지점.
    httpx 응답을 requests 유사 인터페이스(iter_content/raise_for_status)로 감싼다."""
    client = httpx.Client(timeout=REQUEST_TIMEOUT, follow_redirects=True)
    resp = client.send(client.build_request("GET", url), stream=True)

    class _Wrap:
        headers = resp.headers
        def raise_for_status(self): resp.raise_for_status()
        def iter_content(self, chunk_size): return resp.iter_bytes(chunk_size)
        def close(self):
            resp.close(); client.close()
    return _Wrap()


class BaseJob:
    def __init__(self, bus, key: str):
        self.bus = bus
        self.key = key
        self._cancel = threading.Event()
        self.running = False
        self.last: dict = {"key": key, "running": False, "done": False, "error": None,
                           "pct": 0, "received": 0, "total": 0,
                           "speed_bps": None, "eta_s": None, "status_text": "상태: 대기"}
        # 속도 계산용
        self._t0 = self._last_t = None
        self._last_bytes = 0

    def cancel(self): self._cancel.set()
    def cancelled(self) -> bool: return self._cancel.is_set()

    def report(self, **fields):
        self.last.update(fields)
        self.bus.publish("download_progress", dict(self.last))

    def progress(self, received: int, total: int, status_text: str | None = None):
        """청크마다 호출 — REPORT_INTERVAL보다 잦은 보고는 버린다(속도/ETA 계산 겸용)."""
        now = time.monotonic()
        if self._t0 is None:
            self._t0 = self._last_t = now
        if status_text is None and now - self._last_t < REPORT_INTERVAL:
            self.last.update(received=received, total=total)
            return
        speed = eta = None
        dt = now - self._last_t
        if dt > 0.1:
            speed = max(0, (received - self._last_bytes) / dt)
            if total > 0 and speed > 0 and total > received:
                eta = (total - received) / speed
            self._last_t, self._last_bytes = now, received
        pct = int(received / total * 100) if total > 0 else 0
        self.report(received=received, total=total, pct=pct,
                    speed_bps=speed, eta_s=eta,
                    **({"status_text": status_text} if status_text else {}))

    def run(self):
        """스레드 진입점 — 시작/종료 보고와 예외 격리."""
        if self.running:
            return
        self.running = True
        self._cancel.clear()
        self._t0 = self._last_t = None
        self._last_bytes = 0
        self.report(running=True, done=False, error=None, pct=0,
                    received=0, total=0, speed_bps=None, eta_s=None)
        try:
            self._run()
        except InterruptedError:
            self._on_cancelled()
        except Exception as e:
            logger.exception(f"[다운로드] '{self.key}' 실패")
            self.report(error=type(e).__name__, status_text=f"상태: 에러 ({type(e).__name__})")
        finally:
            self.running = False
            self.report(running=False)

    def _run(self):  # 서브클래스 구현
        raise NotImplementedError

    def _on_cancelled(self):  # 서브클래스에서 잔여 정리 후 보고
        self.report(status_text="상태: 취소됨", pct=0, received=0)


class HfRepoJob(BaseJob):
    """허깅페이스 리포 전체 다운로드 (Ui/download_task.py 포팅)."""

    def __init__(self, bus, key: str, repo_id: str, save_dir: str):
        super().__init__(bus, key)
        self.repo_id = repo_id
        # 저장 경로 규칙: Ui/download_task.py 줄 27~38 그대로
        if "Emotion" in key:
            self.save_dir = server_config.EMOTION.LOCATION_EMOTION
        elif "Router" in key:
            self.save_dir = server_config.FILTER.LOCATION_ROUTER
        elif "Gemma" in key or "Phi4" in key:
            self.save_dir = os.path.join(save_dir, "LLM", key)
        else:
            self.save_dir = os.path.join(save_dir, key)

    def _run(self):
        if not self.repo_id:
            self.report(status_text="상태: 미업로드 (아직 다운로드할 수 없습니다)")
            return
        self.report(status_text="상태: 파일 목록 조회 중...")
        # …이하 Ui/download_task.py download_huggingface_repo(줄 100~156)의 본문 이식:
        #   - api.model_info → siblings → bytes_total 합산
        #   - 파일별: 취소 검사(InterruptedError), 크기 일치 스킵, http_get_stream 청크 쓰기,
        #     self.progress(received, total, status_text=f"상태: [{i+1}/{n}] {파일명}")
        #   - 완료: self.report(done=True, pct=100, status_text="상태: 다운로드 완료!",
        #                        speed_bps=None, eta_s=None)

    def _on_cancelled(self):
        # 취소 시 폴더 삭제 (Ui/download_task.py 줄 158~176)
        try:
            if os.path.exists(self.save_dir):
                shutil.rmtree(self.save_dir)
            self.report(status_text="상태: 취소됨 및 잔여 파일 삭제 완료", pct=0, received=0)
        except Exception as e:
            self.report(status_text=f"상태: 취소됨 (삭제 실패: {e})", pct=0, received=0)


class ArchiveJob(BaseJob):
    """직접 URL 아카이브 다운로드 + 선택적 해제 (Ui/archive_download_task.py 포팅)."""

    def __init__(self, bus, key: str, save_dir: str, extract_dir: str = "",
                 url: str = "", url_provider=None, on_complete=None, already_installed=None):
        super().__init__(bus, key)
        if not url and url_provider is None:
            raise ValueError("url 또는 url_provider 중 하나는 필요합니다")
        self.url = url
        self.url_provider = url_provider
        self.on_complete = on_complete
        self.already_installed = already_installed
        self.save_dir = save_dir
        self.extract_dir = extract_dir
        self.filename = url.rsplit("/", 1)[-1] if url else ""
        self.archive_path = os.path.join(save_dir, self.filename) if self.filename else ""

    def _run(self):
        # …Ui/archive_download_task.py start()(줄 84~121)+_download()(줄 137~221)+
        #   _extract_and_cleanup()(줄 265~292)+_notify_complete()(줄 223~234) 본문 이식:
        #   - url_provider 확정(실패 시 report로 사유 노출), already_installed 스킵,
        #     extract_dir 채워짐 스킵, .part 수신→os.replace, 크기 일치+archive_readable 스킵,
        #     tmp 원자 해제, BadZipFile 시 아카이브 삭제, on_complete 예외 격리
        #   - 상태 문구는 기존과 동일하게 유지 ("상태: 최신 버전 확인 중..." 등)
        ...

    def _on_cancelled(self):
        # .part/아카이브 삭제 (Ui/archive_download_task.py 줄 198~208)
        ...


class DownloadManager:
    """키별 잡 보관·기동·취소. 잡 실행은 호출자(app.py)가 스레드로 돌린다."""

    def __init__(self, bus, save_dir: str):
        self.bus = bus
        self.save_dir = save_dir
        self.jobs: dict[str, BaseJob] = {}
        reg = build_default_registry()
        for key in reg.items:
            self.jobs[key] = HfRepoJob(bus, key, reg.url_map.get(key, ""), save_dir)
        for item in build_essential_registry():
            if not item.enabled:
                job = ArchiveJob(bus, item.key, item.save_dir, item.extract_dir, url="disabled://")
                job.last["status_text"] = f"상태: {item.disabled_reason}"
                job.last["disabled"] = True
                self.jobs[item.key] = job
                continue
            if item.kind == "latest_release":
                self.jobs[item.key] = self._make_latest_release_job(item)
            elif item.kind == "direct_archive":
                self.jobs[item.key] = ArchiveJob(bus, item.key, item.save_dir,
                                                 item.extract_dir, url=item.source)
            elif item.kind == "hf_repo":
                self.jobs[item.key] = HfRepoJob(bus, item.key, item.source, save_dir)

    def _make_latest_release_job(self, item):
        # Ui/download_controller.py _make_latest_release_task(줄 186~248) 이식 —
        # 라벨 갱신은 job.report(status_text=...)로, 그룹박스 title은
        # snapshot()의 "llama_installed_build" 필드로 대체한다.
        ...

    def llama_installed_build(self) -> str | None:
        found = binaries.find_installed(
            os.path.join(server_config.LIB_DIR, "LlamaCpp"), platform.system())
        return found.build if found is not None and found.exe_path else None

    def is_running(self, key: str) -> bool:
        job = self.jobs.get(key)
        return bool(job and job.running)

    def get(self, key: str) -> BaseJob | None:
        return self.jobs.get(key)

    def cancel(self, key: str) -> None:
        job = self.jobs.get(key)
        if job and job.running:
            job.report(status_text="상태: 취소 중...")
            job.cancel()

    def cancel_all(self) -> None:
        for key, job in self.jobs.items():
            if job.running:
                logger.info(f"[다운로드] 종료 — '{key}' 취소 요청")
                job.cancel()

    def essential_keys(self) -> list[str]:
        return [i.key for i in build_essential_registry() if i.enabled]

    def snapshot(self) -> dict:
        return {key: dict(job.last) for key, job in self.jobs.items()}
```

`...`로 표시한 두 군데는 반드시 위에 적은 기존 파일의 정확한 줄 범위 본문을 옮겨 채운다(로직 신규 작성 금지 — 위젯 호출을 `report()`로 바꾸는 것 외 동작 변화가 없어야 한다).

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/manager/test_downloads.py -v` → 6 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/downloads.py tests/manager/test_downloads.py
git commit -m "feat: 다운로드 잡/매니저 — HF·아카이브·latest_release 포팅 (버스 보고형)"
```

---

### Task 6: 설정 서비스 (`Core/manager/config_service.py`)

`Ui/config_binding.py`의 파일 입출력·GPU 검증·DB 키 정규화를 서버 측 순수 함수로 이관. 위젯 바인딩 부분은 프런트 JS가 대체하므로 이관하지 않는다.

**Files:**
- Create: `Core/manager/config_service.py`
- Test: `tests/manager/test_config_service.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_config_service.py
import json

from Core.manager.config_service import (
    load_config, normalize_db_row, save_config, validate_gpu_config,
)


def test_load_missing_file_returns_empty(tmp_path):
    assert load_config(str(tmp_path / "none.json")) == {}


def test_save_and_load_roundtrip(tmp_path, monkeypatch):
    import Core.server_config as server_config
    monkeypatch.setattr(server_config, "reload", lambda path=None: None)
    path = str(tmp_path / "config.json")
    save_config({"LOCATION": "C:/m", "CONTEXT": 4096}, path=path)
    data = load_config(path)
    assert data["LOCATION"] == "C:/m" and data["CONTEXT"] == 4096


def test_normalize_db_llm_row():
    row = {"llm_location": "C:/m", "llm_model_file": "a.gguf",
           "llm_temperature": 0.7, "llm_stock_mode": 1, "tts_enable": 2,
           "memory_summary_enable": 0, "filter_use_gpu": 1, "filter_gpu_index": 3}
    out = normalize_db_row(row)
    assert out["LOCATION"] == "C:/m"
    assert out["LOCATION_MODEL"] == "a.gguf"
    assert out["LLM_TEMPERATURE"] == 0.7
    assert out["STOCK_MODE"] == 1
    assert out["TTS_MODE"] == 2
    assert out["MEMORY_SUMMARY_ENABLE"] == 0
    assert out["FILTER_USE_GPU"] == 1 and out["FILTER_GPU_INDEX"] == 3


def test_normalize_passes_through_config_keys_and_skips_unknown():
    out = normalize_db_row({"LOCATION": "X", "character_name": "루시아", "unknown_col": 1})
    assert out["LOCATION"] == "X"
    assert out["CHARACTER_NAME"] == "루시아"
    assert "unknown_col" not in out


def test_validate_gpu_config_matches():
    saved = [{"index": 0, "name": "RTX", "total_mb": 8192}]
    current = [{"gpu_id": 0, "gpu_name": "RTX", "gpu_total": 8192}]
    assert validate_gpu_config(saved, current) is True
    assert validate_gpu_config(saved, []) is False
    assert validate_gpu_config([], current) is False
    changed = [{"gpu_id": 0, "gpu_name": "다른카드", "gpu_total": 8192}]
    assert validate_gpu_config(saved, changed) is False
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/manager/test_config_service.py -v` → FAIL

- [ ] **Step 3: 구현**

```python
# Core/manager/config_service.py
# ──────────────────────────────────────────────────────────────────────────────
# config.json 입출력 + DB 행 → config 키 정규화 + GPU 구성 검증.
# (Ui/config_binding.py의 비-위젯 로직 이관. 위젯 매핑은 프런트 JS가 담당.)
# ──────────────────────────────────────────────────────────────────────────────
import json
import logging
import os

import Core.server_config as server_config

CONFIG_PATH = "config.json"
logger = logging.getLogger("system.manager.config")

# DB 컬럼 → config.json 키 (Ui/config_binding.py _apply_llm_tts_ui/_apply_filter_ui의
# 이중 키 조회쌍을 그대로 표로 만든 것)
DB_TO_CONFIG = {
    "llm_location": "LOCATION", "llm_model_file": "LOCATION_MODEL",
    "llm_mmproj_path": "MMPROJ_PATH", "llm_lora_path": "LORA_PATH",
    "llm_stock_mode": "STOCK_MODE",
    "llm_mtp_path": "MTP_PATH", "llm_mtp_enabled": "MTP_ENABLED",
    "context_length": "CONTEXT", "cpu_threads": "CPU_THREADS",
    "llm_cache_quant": "CACHE_QUANT", "llm_gpu_layers": "GPU_LAYERS",
    "llm_tensor_parallel": "TENSOR_PARALLEL",
    "llm_temperature": "LLM_TEMPERATURE", "llm_top_k": "LLM_TOP_K",
    "llm_top_p": "LLM_TOP_P", "llm_min_p": "LLM_MIN_P",
    "llm_repetition_penalty": "LLM_REPETITION_PENALTY",
    "llm_presence_penalty": "LLM_PRESENCE_PENALTY",
    "llm_frequency_penalty": "LLM_FREQUENCY_PENALTY",
    "tts_language": "TTS_LANGUAGE", "tts_enable": "TTS_MODE",
    "tts_gpu_index": "TTS_GPU_INDEX",
    "memory_summary_enable": "MEMORY_SUMMARY_ENABLE",
    "filter_use_gpu": "FILTER_USE_GPU", "filter_gpu_index": "FILTER_GPU_INDEX",
    "character_name": "CHARACTER_NAME", "character_concept": "CHARACTER_CONCEPT",
    "command_feedback": "COMMAND_FEEDBACK", "command_search": "COMMAND_SEARCH",
}
# config.json 키는 그대로 통과시킨다 (save_config가 쓰는 전체 키 집합)
CONFIG_KEYS = frozenset(DB_TO_CONFIG.values()) | {
    "GPU_INDEX", "GPU_SPLIT", "GPU_DEVICES",
    "MYSQL_HOST", "MYSQL_DATABASE", "MYSQL_USER", "MYSQL_PASSWORD", "MYSQL_PORT",
}


def load_config(path: str = CONFIG_PATH) -> dict:
    if not os.path.exists(path):
        return {}
    try:
        with open(path, "r", encoding="utf-8") as f:
            return json.load(f)
    except Exception:
        logger.exception(f"{path} 로드 실패")
        return {}


def save_config(data: dict, path: str = CONFIG_PATH) -> None:
    """config.json 저장 + 전역 설정 리로드. (DB 저장·재시작은 app.py 라우트가 담당)"""
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=4, ensure_ascii=False)
    server_config.reload()
    logger.info(f"설정 저장 완료: {path}")


def normalize_db_row(row: dict) -> dict:
    """DB fetch 결과를 config.json 키 체계로 정규화한다. 모르는 키는 버린다.
    구버전 TTS_ENABLE(bool)은 _apply_llm_tts_ui 줄 290~292 규칙대로 1/0 처리."""
    out = {}
    for k, v in row.items():
        if k in CONFIG_KEYS:
            out[k] = v
        elif k in DB_TO_CONFIG:
            out[DB_TO_CONFIG[k]] = v
        elif k == "TTS_ENABLE":
            out.setdefault("TTS_MODE", 1 if v else 0)
    return out


def validate_gpu_config(saved_gpus: list, current_gpus: list) -> bool:
    """저장된 GPU 구성과 현재 시스템이 일치하는지 (Ui/config_binding.py 줄 79~91 이식)."""
    if not saved_gpus or len(saved_gpus) != len(current_gpus):
        return False
    for i, saved in enumerate(saved_gpus):
        current = current_gpus[i]
        if (saved.get("name") != current["gpu_name"]
                or saved.get("total_mb") != current["gpu_total"]
                or saved.get("index") != current["gpu_id"]):
            logger.warning(f"GPU 변경 감지: 저장됨={saved.get('name')}, 현재={current['gpu_name']}")
            return False
    return True
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/manager/test_config_service.py -v` → 5 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/config_service.py tests/manager/test_config_service.py
git commit -m "feat: 설정 서비스 — config.json 입출력·DB 키 정규화·GPU 구성 검증"
```

---

### Task 7: 파일 브라우저 (`Core/manager/browse.py`)

QFileDialog 대체용. pywebview/브라우저 폴백 모두 서버 측 목록 API + 웹 선택기로 통일한다(스펙 결정).

**Files:**
- Create: `Core/manager/browse.py`
- Test: `tests/manager/test_browse.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_browse.py
import os

from Core.manager.browse import list_dir, list_roots


def test_list_dir_returns_dirs_and_filtered_files(tmp_path):
    (tmp_path / "sub").mkdir()
    (tmp_path / "model.gguf").write_bytes(b"x" * 10)
    (tmp_path / "readme.txt").write_text("x")
    out = list_dir(str(tmp_path), exts=[".gguf"])
    assert [d["name"] for d in out["dirs"]] == ["sub"]
    assert [f["name"] for f in out["files"]] == ["model.gguf"]
    assert out["files"][0]["size"] == 10
    assert os.path.normpath(out["path"]) == os.path.normpath(str(tmp_path))
    assert out["parent"]  # 루트가 아니면 부모가 있다


def test_list_dir_no_ext_filter_lists_all(tmp_path):
    (tmp_path / "a.bin").write_text("x")
    out = list_dir(str(tmp_path), exts=None)
    assert [f["name"] for f in out["files"]] == ["a.bin"]


def test_list_dir_nonexistent_raises():
    import pytest
    with pytest.raises(NotADirectoryError):
        list_dir(r"Z:\no\such\dir_12345", exts=None)


def test_list_roots_nonempty():
    roots = list_roots()
    assert roots and all(os.path.isdir(r) for r in roots)
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/manager/test_browse.py -v` → FAIL

- [ ] **Step 3: 구현**

```python
# Core/manager/browse.py
# ──────────────────────────────────────────────────────────────────────────────
# 웹 파일 선택기 백엔드 — 디렉터리 목록 조회 (QFileDialog 대체).
# 관리 서버는 127.0.0.1 전용이므로 로컬 사용자 자신의 파일 탐색 용도다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import string


def list_roots() -> list[str]:
    """탐색 시작점 — Windows는 존재하는 드라이브, 그 외는 /."""
    if os.name == "nt":
        return [f"{d}:\\" for d in string.ascii_uppercase if os.path.isdir(f"{d}:\\")]
    return ["/"]


def list_dir(path: str, exts: list[str] | None) -> dict:
    """디렉터리 내용을 돌려준다. exts 지정 시 해당 확장자 파일만 (대소문자 무시).
    접근 불가 항목은 조용히 건너뛴다."""
    path = os.path.abspath(path)
    if not os.path.isdir(path):
        raise NotADirectoryError(path)
    lowered = tuple(e.lower() for e in exts) if exts else None
    dirs, files = [], []
    try:
        entries = sorted(os.scandir(path), key=lambda e: e.name.lower())
    except PermissionError:
        entries = []
    for e in entries:
        try:
            if e.is_dir():
                dirs.append({"name": e.name})
            elif lowered is None or e.name.lower().endswith(lowered):
                files.append({"name": e.name, "size": e.stat().st_size})
        except OSError:
            continue
    parent = os.path.dirname(path)
    return {
        "path": path,
        "parent": parent if parent != path else "",
        "sep": os.sep,
        "dirs": dirs,
        "files": files,
    }
```

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/manager/test_browse.py -v` → 4 passed

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/browse.py tests/manager/test_browse.py
git commit -m "feat: 웹 파일 선택기 백엔드 — 디렉터리 목록/루트 조회"
```

---

### Task 8: 슈퍼바이저 골격 (`Core/manager/supervisor.py`) — 기동/정지/상태

`Ui/server_control.py`의 `ServerControl`을 asyncio로 포팅. 이 태스크는 프로세스 수명 관리까지, 헬스 폴링은 Task 9.

**Files:**
- Create: `Core/manager/supervisor.py`
- Test: `tests/manager/test_supervisor.py`

**설계 계약:**
- 상태 문자열은 기존과 동일 유지: overall `stopped | running(process) | running(booting) | running(ready) | restarting | 오류 발생`, 서비스별(in/out/llm/tts/audio) `stopped | booting | running | error | disabled | running(...)` — 프런트 색 매핑이 `Ui/server_status_view.py`의 color_map을 그대로 쓰기 때문
- `status` 이벤트 payload = `snapshot()` = `{"overall": str, "in": str, "out": str, "llm": str, "tts": str, "audio": str, "error_hint": bool, "running": bool}` (`running`은 메인 프로세스 생존 여부 — 프런트 버튼 상태용)
- 기동 순서·인자 구성·환경 변수·[진단] 로그 문구는 `Ui/server_control.py` `start()`(줄 200~392), `_prepare_environment()`(줄 436~468), `_check_and_free_startup_ports()`(줄 798~817), `_pick_python_exe()`(줄 819~828), `_best_server_cmd_program_args()`(줄 830~834), `init_server_settings()`(줄 66~84)를 그대로 이식한다. `QProcessEnvironment` → `dict(os.environ)` 복사본, `env.insert(k, v)` → `env[k] = v`, `processEvents()` 호출 → 삭제(비동기라 불필요).
- 블로킹 호출(`resolve_server_binary`, `is_port_free`, `force_free_port`, `terminate_tree`, `init_server_settings`)은 전부 `await asyncio.to_thread(...)`로 감싼다.

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_supervisor.py
import asyncio
import sys

from Core.manager.event_bus import EventBus
from Core.manager.supervisor import ManagedProcess, Supervisor


def _bus_with_loop():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return bus


def test_managed_process_captures_output_and_exit():
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["main"]
        code = [sys.executable, "-c", "print('hello-out'); print('tail-no-nl', end='')"]
        await mp.spawn(code[0], code[1:], cwd=".", env=None)
        rc = await asyncio.wait_for(mp.wait(), timeout=15)
        assert rc == 0
        joined = "\n".join(mp.pipeline.recent)
        assert "hello-out" in joined and "tail-no-nl" in joined  # flush 동작 확인
    asyncio.run(run())


def test_managed_process_stop_terminates():
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        mp = sup.procs["llm"]
        await mp.spawn(sys.executable, ["-c", "import time; time.sleep(60)"], cwd=".", env=None)
        assert mp.alive
        await asyncio.wait_for(mp.stop(port=0), timeout=15)   # port=0 → 포트 정리 생략
        assert not mp.alive
    asyncio.run(run())


def test_snapshot_initial_state():
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        snap = sup.snapshot()
        assert snap == {"overall": "stopped", "in": "stopped", "out": "stopped",
                        "llm": "stopped", "tts": "stopped", "audio": "stopped",
                        "error_hint": False, "running": False}
    asyncio.run(run())


def test_status_change_publishes_event():
    async def run():
        bus = _bus_with_loop()
        q = bus.subscribe()
        sup = Supervisor(bus, workdir=".")
        sup._set_overall("running(process)")
        ev = await asyncio.wait_for(q.get(), timeout=1)
        assert ev["type"] == "status" and ev["payload"]["overall"] == "running(process)"
    asyncio.run(run())


def test_unexpected_llm_exit_sets_error(monkeypatch):
    async def run():
        bus = _bus_with_loop()
        sup = Supervisor(bus, workdir=".")
        stopped = []
        async def fake_stop(): stopped.append(True)
        monkeypatch.setattr(sup, "stop", fake_stop)
        mp = sup.procs["llm"]
        await mp.spawn(sys.executable, ["-c", "import sys; sys.exit(3)"], cwd=".", env=None)
        await asyncio.wait_for(mp.wait(), timeout=15)
        await sup._on_finished("llm", 3)
        assert sup.snapshot()["llm"] == "error"
        assert sup.snapshot()["overall"] == "오류 발생"
        assert stopped == [True]
    asyncio.run(run())
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/manager/test_supervisor.py -v` → FAIL

- [ ] **Step 3: 구현**

골격 (start()/_prepare_environment() 등의 본문은 위 설계 계약의 줄 범위를 그대로 이식):

```python
# Core/manager/supervisor.py
# ──────────────────────────────────────────────────────────────────────────────
# 메인/LLM/TTS 자식 프로세스 기동·감시 (Ui/server_control.py 포팅, asyncio).
# 상태 문자열·[진단] 문구·기동 인자 구성은 기존과 동일하게 유지한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import json
import logging
import os
import platform
import secrets
import socket
import sys

import Core.server_config as server_config
import Core.gpu_info as gpu_info
from Core.LlamaCpp import gpu_config
from Core.LlamaCpp.binaries import resolve_server_binary
from Core.LlamaCpp.server_args import build_server_args, resolve_model_files
from Core.failure_diagnosis import diagnose
from Core.manager.output_pipeline import OutputPipeline
from Core.process_utils import (
    force_free_port, is_port_free, probe_host, terminate_tree,
)

logger = logging.getLogger("system.server_control")
logger_llm = logging.getLogger("llm.server_control")

READ_CHUNK = 4096


def init_server_settings() -> None:
    # Ui/server_control.py 줄 66~84 그대로 이식 (지연 임포트 포함)
    ...


class ManagedProcess:
    """자식 프로세스 1개: spawn → 출력 리더 태스크 → wait/stop."""

    def __init__(self, name: str, prefix: str):
        self.name = name
        self.pipeline = OutputPipeline(prefix=prefix, logger=logger, logger_llm=logger_llm)
        self.proc: asyncio.subprocess.Process | None = None
        self._reader: asyncio.Task | None = None

    @property
    def alive(self) -> bool:
        return self.proc is not None and self.proc.returncode is None

    async def spawn(self, program: str, args: list[str], cwd: str, env: dict | None):
        self.proc = await asyncio.create_subprocess_exec(
            program, *args, cwd=cwd, env=env,
            stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.STDOUT)
        self._reader = asyncio.create_task(self._read_loop())

    async def _read_loop(self):
        try:
            while True:
                chunk = await self.proc.stdout.read(READ_CHUNK)
                if not chunk:
                    break
                self.pipeline.feed(chunk)
        finally:
            self.pipeline.flush()

    async def wait(self) -> int:
        rc = await self.proc.wait()
        if self._reader:
            await self._reader          # EOF flush까지 완료 보장
        return rc

    async def stop(self, port: int, timeout: float = 2.0):
        """트리 종료 → terminate → kill 순 (Ui/server_control._stop_process 줄 470~487)."""
        if self.alive:
            logger.info(f"{self.name} 서버 종료 중...")
            pid = self.proc.pid
            if pid and pid > 0:
                await asyncio.to_thread(terminate_tree, pid)
            try:
                self.proc.terminate()
            except ProcessLookupError:
                pass
            try:
                await asyncio.wait_for(self.proc.wait(), timeout)
            except asyncio.TimeoutError:
                logger.warning(f"{self.name} 서버 강제 종료 시도")
                try:
                    self.proc.kill()
                except ProcessLookupError:
                    pass
                await self.proc.wait()
            if self._reader:
                await self._reader
        if port:
            await asyncio.to_thread(force_free_port, port, 2)


class Supervisor:
    def __init__(self, bus, workdir: str, module_spec: str = "Core.server.app:app",
                 host: str | None = None, port: int | None = None):
        self.bus = bus
        self.workdir = os.path.abspath(workdir)
        self.module_spec = module_spec
        self.host = host if host is not None else server_config.PORTS.MAIN_SERVER_HOST
        self.port = port if port is not None else server_config.PORTS.MAIN_SERVER_PORT
        self.procs = {
            "main": ManagedProcess("Main", "[main]"),
            "llm": ManagedProcess("LLM", "[llm-proc]"),
            "tts": ManagedProcess("TTS", "[tts-proc]"),
        }
        self._overall = "stopped"
        self._service = {"in": "stopped", "out": "stopped", "llm": "stopped",
                         "tts": "stopped", "audio": "stopped"}
        self._error_hint = False
        self._intentional_stop = False
        self._pending_restart = False
        self._waiters: list[asyncio.Task] = []
        self._poll_task: asyncio.Task | None = None   # Task 9에서 사용

    # ── 상태 관리 ────────────────────────────────────────────────
    def snapshot(self) -> dict:
        return {"overall": self._overall, **self._service,
                "error_hint": self._error_hint, "running": self.procs["main"].alive}

    def _publish(self):
        self.bus.publish("status", self.snapshot())

    def _set_overall(self, s: str):
        if s != self._overall:
            logger.info(f"상태 변경: {self._overall} -> {s}")
            self._overall = s
        self._publish()

    def _set_service(self, name: str, s: str):
        if self._service.get(name) != s:
            self._service[name] = s
        self._publish()

    def _mark_error_hint(self):
        """Ui/server_status_view.mark_error_hint와 동일 의미."""
        self._error_hint = True
        self._service["llm"] = "error"
        self._service["tts"] = ("error" if int(getattr(server_config.TTS, "TTS_MODE", 0)) != 0
                                else "disabled")
        self._service["audio"] = "error"
        self._publish()

    # ── 수명 주기 ────────────────────────────────────────────────
    async def start(self):
        # Ui/server_control.start()(줄 200~392) 이식. 변경점:
        #  - QProcessEnvironment → env = dict(os.environ) 복사본 3벌(main/llm/tts)
        #  - self.view.update_status_* → self._set_service(...)
        #  - self._set_status(...) → self._set_overall(...)
        #  - resolve_server_binary/포트 확인 등 블로킹 호출은 asyncio.to_thread
        #  - proc.start(...) → await self.procs[...].spawn(...)
        #  - 기동 성공 시 각 프로세스 waiter 태스크 등록:
        #      self._waiters.append(asyncio.create_task(self._watch("llm")))  등
        #  - 메인 spawn 직후 init_server_settings()를 to_thread로 호출
        #  - 마지막 self._poll_health_ready() → Task 9에서 구현 (이 태스크에서는 pass)
        ...

    async def _watch(self, name: str):
        mp = self.procs[name]
        rc = await mp.wait()
        await self._on_finished(name, rc)

    async def _on_finished(self, name: str, code: int):
        # Ui/server_control._on_finished(줄 526~568) 이식 —
        # sender 비교 대신 name("main"/"llm"/"tts") 분기,
        # _log_failure_diagnosis는 아래 메서드 사용,
        # _handle_unexpected_exit → self._mark_error_hint(); self._set_overall("오류 발생"); await self.stop()
        # _pending_restart면 stop 후 1초 뒤 start (asyncio.sleep)
        ...

    def _log_failure_diagnosis(self, name: str, mp: ManagedProcess, exit_code: int):
        try:
            d = diagnose(name, exit_code, list(mp.pipeline.recent))
            logger.error(f"[진단] 원인: {d.summary}")
            logger.error(f"[진단] 해결: {d.advice}")
            for ev in d.evidence:
                logger.error(f"[진단] 근거: {ev}")
        except Exception:
            logger.exception("[진단] 원인 분석 실패")

    async def stop(self, timeout: float = 2.0):
        self._intentional_stop = True
        for t in self._waiters:
            t.cancel()
        self._waiters.clear()
        await self.procs["main"].stop(self.port, timeout)
        await self.procs["llm"].stop(server_config.PORTS.LLAMA_PORT, timeout)
        await self.procs["tts"].stop(server_config.PORTS.TTS_PORT, timeout)
        self._error_hint = False
        for k in self._service:
            self._service[k] = "stopped"
        self._set_overall("stopped")
        logger.info("모든 서버가 종료되었습니다.")

    async def restart(self, delay: float = 0.4):
        logger.info("서버 재시작 요청됨.")
        self._set_overall("restarting")
        await self.stop()
        await asyncio.sleep(delay)
        await self.start()

    # ── 환경/유틸 (Ui/server_control 줄 436~468, 798~834 이식) ──
    def _prepare_environment(self) -> dict: ...
    def _check_and_free_startup_ports(self) -> bool: ...
    def _pick_python_exe(self) -> str: ...
    def _best_server_cmd_program_args(self, pyexe): ...
```

`...` 표기 부분은 반드시 명시된 기존 줄 범위 본문을 이식해 채운다. LLM API 키 생성(`secrets.token_hex(32)`)·마스킹 로그·LoRA cwd 트릭·GGML_VK_VISIBLE_DEVICES·TTS GPU env 주입까지 전부 보존한다.

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/manager/test_supervisor.py -v` → 5 passed
Run: `python -m pytest tests/ -q` → 기존 테스트 여전히 전부 통과

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/supervisor.py tests/manager/test_supervisor.py
git commit -m "feat: 슈퍼바이저 — 자식 프로세스 기동/정지/감시 asyncio 포팅"
```

---

### Task 9: 슈퍼바이저 헬스 폴링

`Ui/server_control.py`의 `_poll_health_ready`~`_on_hb_done`(줄 670~789) 포팅. QNetworkAccessManager → httpx.AsyncClient.

**Files:**
- Modify: `Core/manager/supervisor.py`
- Test: `tests/manager/test_supervisor_health.py`

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_supervisor_health.py
import asyncio

from Core.manager.event_bus import EventBus
from Core.manager.supervisor import Supervisor


class FakeResp:
    def __init__(self, status_code=200, data=None):
        self.status_code = status_code
        self._data = data or {}
    def json(self): return self._data


def make_sup():
    bus = EventBus()
    bus.bind_loop(asyncio.get_running_loop())
    return Supervisor(bus, workdir=".")


def test_apply_health_ready():
    async def run():
        sup = make_sup()
        sup._overall = "running(booting)"
        sup._apply_main_health(ok=True)
        assert sup.snapshot()["in"] == "running(ready)"
        assert sup.snapshot()["overall"] == "running(process)"
    asyncio.run(run())


def test_apply_health_booting_keeps_restarting():
    async def run():
        sup = make_sup()
        sup._overall = "restarting"
        sup._apply_main_health(ok=False)
        assert sup.snapshot()["in"] == "running(booting)"
        assert sup.snapshot()["overall"] == "restarting"   # restarting은 booting으로 강등 금지
    asyncio.run(run())


def test_apply_hb_states():
    async def run():
        sup = make_sup()
        sup._apply_hb(reachable=True, active=True)
        assert sup.snapshot()["out"] == "running(ready)"
        sup._apply_hb(reachable=True, active=False)
        assert sup.snapshot()["out"] == "running(idle)"
        sup._apply_hb(reachable=False, active=False)
        assert sup.snapshot()["out"] == "running(booting)"
    asyncio.run(run())


def test_apply_llm_health():
    async def run():
        sup = make_sup()
        sup._apply_llm_health(ok=True)
        assert sup.snapshot()["llm"] == "running"
        sup._apply_llm_health(ok=False)
        assert sup.snapshot()["llm"] == "booting"          # 503=모델 로딩 중
    asyncio.run(run())
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/manager/test_supervisor_health.py -v` → FAIL (AttributeError)

- [ ] **Step 3: 구현** — supervisor.py에 추가:

```python
    # ── 헬스 폴링 (Ui/server_control 줄 670~789 이식) ─────────────
    def _poll_health_ready(self, interval: float = 1.0):
        if self._poll_task:
            self._poll_task.cancel()
        self._poll_task = asyncio.create_task(self._poll_loop(interval))

    async def _poll_loop(self, interval: float):
        import httpx
        main_host = probe_host(self.host)
        url_health = f"http://{main_host}:{self.port}/health"
        url_hb = f"http://{main_host}:{self.port}/hb/state"
        url_llm = (f"http://{probe_host(server_config.PORTS.LLAMA_HOST)}:"
                   f"{server_config.PORTS.LLAMA_PORT}/health")
        async with httpx.AsyncClient(timeout=1.0) as client:
            while True:
                if not self.procs["main"].alive:
                    for k in ("in", "out", "audio"):
                        self._service[k] = "stopped"
                    self._set_overall("stopped")
                    return
                await asyncio.gather(
                    self._probe_main(client, url_health),
                    self._probe_hb(client, url_hb),
                    self._probe_llm(client, url_llm),
                    self._probe_tts(),
                    self._probe_audio(),
                )
                await asyncio.sleep(interval)

    async def _probe_main(self, client, url):
        try:
            r = await client.get(url)
            self._apply_main_health(r.status_code == 200)
        except Exception:
            self._apply_main_health(False)

    def _apply_main_health(self, ok: bool):
        # _on_health_done(줄 740~756)의 상태 규칙 그대로
        if not self.procs["main"].alive and self._overall != "stopped":
            pass  # 폴 루프 선두에서 처리
        if ok:
            self._set_service("in", "running(ready)")
            if self._overall in ("running(process)", "running(booting)", "restarting"):
                self._set_overall("running(process)")
        else:
            self._set_service("in", "running(booting)")
            if self._overall != "restarting":
                self._set_overall("running(booting)")

    async def _probe_hb(self, client, url):
        reachable = active = False
        try:
            r = await client.get(url)
            if r.status_code == 200:
                reachable = True
                active = int(r.json().get("active_count", 0)) >= 1
        except Exception:
            pass
        self._apply_hb(reachable, active)

    def _apply_hb(self, reachable: bool, active: bool):
        # _on_hb_done(줄 774~789) 규칙 그대로
        if active:
            s = "running(ready)"
        elif reachable:
            s = "running(idle)"
        else:
            s = "running(booting)"
        self._set_service("out", s)
        if reachable and self._overall == "running(booting)":
            self._set_overall("running(process)")

    async def _probe_llm(self, client, url):
        if not self.procs["llm"].alive:
            return
        try:
            r = await client.get(url)
            self._apply_llm_health(r.status_code == 200)
        except Exception:
            self._apply_llm_health(False)

    def _apply_llm_health(self, ok: bool):
        self._set_service("llm", "running" if ok else "booting")

    async def _probe_tts(self):
        if not self.procs["tts"].alive:
            return
        ok = await self._can_connect(probe_host(server_config.PORTS.TTS_HOST),
                                     server_config.PORTS.TTS_PORT)
        self._set_service("tts", "running" if ok else "booting")

    async def _probe_audio(self):
        if not self.procs["main"].alive:
            self._set_service("audio", "stopped")
            return
        ok = await self._can_connect(probe_host(server_config.PORTS.AUDIO_SERVER_HOST),
                                     server_config.PORTS.AUDIO_SERVER_PORT)
        self._set_service("audio", "running" if ok else "booting")

    async def _can_connect(self, host: str, port: int) -> bool:
        try:
            _, w = await asyncio.wait_for(asyncio.open_connection(host, port), timeout=0.2)
            w.close()
            return True
        except (OSError, asyncio.TimeoutError):
            return False
```

그리고 `start()` 끝의 `# 마지막 self._poll_health_ready()` 자리에서 실제로 `self._poll_health_ready()`를 호출하고, `stop()` 선두에 `if self._poll_task: self._poll_task.cancel()`을 추가한다.

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/manager/test_supervisor_health.py tests/manager/test_supervisor.py -v` → 전부 PASS

- [ ] **Step 5: 커밋**

```bash
git add Core/manager/supervisor.py tests/manager/test_supervisor_health.py
git commit -m "feat: 슈퍼바이저 헬스 폴링 — main/hb/llm/tts/audio 상태 규칙 이식"
```

---

### Task 10: 관리 FastAPI 앱 (`Core/manager/app.py` + `startup_checks.py`)

**Files:**
- Create: `Core/manager/startup_checks.py` — `Ui/system_controller.py`의 `_log_essential_check`(줄 285~321)와 `_log_llamacpp_update_check`(줄 328~364)를 모듈 함수 `log_essential_check()`, `log_llamacpp_update_check()`로 이식 (self 참조 제거, `SUCCESS_LEVEL`은 `Core.manager.log_bus`에서 임포트)
- Create: `Core/manager/app.py`
- Test: `tests/manager/test_manager_app.py`

**REST 계약 (전체):**

| Method/Path | 동작 | 응답 |
|---|---|---|
| `GET /api/state` | 초기 일괄 상태 | `{status, downloads, gpu, llama_installed_build, cpu_count, platform}` |
| `POST /api/server/start` | 서버 기동 | `{ok}` |
| `POST /api/server/stop` | 서버 정지 | `{ok}` |
| `POST /api/server/restart` | 재시작 | `{ok}` |
| `GET /api/config` | config.json + `gpu_valid` | `{config, gpu_valid}` |
| `PUT /api/config` | 저장→reload→DB save_command→실행 중이면 restart | `{ok, restarted}` |
| `GET /api/db/character` | DB fetch (정규화) | `{data}` |
| `GET /api/db/llm` | 〃 | `{data}` |
| `GET /api/db/tts-filter` | TTS+필터 fetch 병합 (정규화) | `{data}` |
| `POST /api/sql/test` | body의 접속 정보로 연결 테스트 | `{ok, error}` |
| `POST /api/sql/register` | `register_schema(**body)` | `{ok, message, report}` |
| `POST /api/downloads/{key}/start` | 잡 스레드 기동 | `{ok}` |
| `POST /api/downloads/{key}/cancel` | 취소 | `{ok}` |
| `POST /api/downloads/essentials` | 필수 전체 순차 다운로드 | `{ok}` |
| `GET /api/browse?dir=&exts=` | 파일 선택기 목록 (`dir` 없으면 루트 목록) | browse.list_dir 결과 |
| `POST /api/models/autoselect` | `{folder}` → 자동 배정 결과 | `{model_file, mmproj, lora, mtp}` |
| `POST /api/shutdown` | 다운로드 취소→서버 정지→종료 이벤트 | `{ok}` |
| `WS /ws` | 이벤트 수신 (접속 직후 `status` 스냅샷 1회 전송) | — |

- [ ] **Step 1: 실패하는 테스트 작성**

```python
# tests/manager/test_manager_app.py
import json

from fastapi.testclient import TestClient

from Core.manager.app import create_app


def make_client(tmp_path, monkeypatch):
    import Core.server_config as server_config
    monkeypatch.setattr(server_config, "reload", lambda path=None: None)
    app = create_app(config_path=str(tmp_path / "config.json"),
                     save_dir=str(tmp_path / "Models"),
                     run_startup_checks=False)
    return TestClient(app)


def test_state_endpoint(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        r = c.get("/api/state")
        assert r.status_code == 200
        body = r.json()
        assert body["status"]["overall"] == "stopped"
        assert "Gemma4_31b" in body["downloads"]
        assert body["cpu_count"] >= 1


def test_config_roundtrip(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get("/api/config").json()["config"] == {}
        r = c.put("/api/config", json={"LOCATION": "C:/m", "CONTEXT": 8192})
        assert r.status_code == 200 and r.json()["restarted"] is False  # 서버 정지 상태
        assert c.get("/api/config").json()["config"]["LOCATION"] == "C:/m"


def test_browse_endpoint(tmp_path, monkeypatch):
    (tmp_path / "m.gguf").write_bytes(b"x")
    with make_client(tmp_path, monkeypatch) as c:
        r = c.get("/api/browse", params={"dir": str(tmp_path), "exts": ".gguf"})
        assert r.status_code == 200
        assert [f["name"] for f in r.json()["files"]] == ["m.gguf"]
        r2 = c.get("/api/browse")            # dir 없음 → 루트 목록
        assert r2.status_code == 200 and r2.json()["roots"]
        r3 = c.get("/api/browse", params={"dir": r"Z:\no\such\dir"})
        assert r3.status_code == 404


def test_download_unknown_key_404(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        assert c.post("/api/downloads/NoSuchKey/start").status_code == 404


def test_ws_sends_status_snapshot_and_log_replay(tmp_path, monkeypatch):
    import logging
    with make_client(tmp_path, monkeypatch) as c:
        logging.getLogger("system").info("hello-ws")   # 접속 전 로그 → 재생 확인
        with c.websocket_connect("/ws") as ws:
            first = ws.receive_json()
            assert first["type"] == "status"
            # 재생 로그가 이어서 온다
            nxt = ws.receive_json()
            assert nxt["type"] == "log"
            assert "hello-ws" in nxt["payload"]["message"]


def test_shutdown_sets_event(tmp_path, monkeypatch):
    with make_client(tmp_path, monkeypatch) as c:
        r = c.post("/api/shutdown")
        assert r.status_code == 200
        assert c.app.state.shutdown_event.is_set()


def test_static_index_served(tmp_path, monkeypatch):
    # Ui/web가 이 시점에 존재하지 않으면 이 테스트는 Task 12 이후 활성화한다
    import os
    if not os.path.isdir("Ui/web"):
        import pytest; pytest.skip("Ui/web not yet created")
    with make_client(tmp_path, monkeypatch) as c:
        assert c.get("/").status_code == 200
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/manager/test_manager_app.py -v` → FAIL

- [ ] **Step 3: startup_checks.py 구현**

`Ui/system_controller.py` 줄 285~321, 328~364를 옮긴다. 서명: `log_essential_check() -> None`, `log_llamacpp_update_check() -> None`. `_HAS_REG` 가드는 `Core.manager.registry` 직접 임포트로 대체(항상 존재).

- [ ] **Step 4: app.py 구현**

```python
# Core/manager/app.py
# ──────────────────────────────────────────────────────────────────────────────
# 관리용 FastAPI 앱 — 정적 UI 서빙 + REST + WebSocket 이벤트 채널.
# 메인 Lucia 서버(Core/server/app.py)와 별개로, UI와 수명을 같이한다.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import logging
import os
import platform
import threading
from contextlib import asynccontextmanager

from fastapi import FastAPI, HTTPException, WebSocket, WebSocketDisconnect
from fastapi.staticfiles import StaticFiles

import Core.gpu_info as gpu_info
import Core.server_config as server_config
from Core.manager import browse, config_service
from Core.manager.downloads import DownloadManager
from Core.manager.event_bus import EventBus
from Core.manager.log_bus import setup_manager_loggers
from Core.manager.supervisor import Supervisor
from Core.manager import startup_checks

logger = logging.getLogger("system")
PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WEB_DIR = os.path.join(PROJECT_ROOT, "Ui", "web")


def create_app(config_path: str = "config.json", save_dir: str | None = None,
               run_startup_checks: bool = True) -> FastAPI:
    bus = EventBus()
    setup_manager_loggers(bus)
    save_dir = save_dir or os.path.join(PROJECT_ROOT, "Models")
    os.makedirs(save_dir, exist_ok=True)
    server_config.DOWNLOAD_DIR = save_dir

    supervisor = Supervisor(bus, workdir=PROJECT_ROOT)
    downloads = DownloadManager(bus, save_dir=save_dir)
    shutdown_event = threading.Event()

    @asynccontextmanager
    async def lifespan(app: FastAPI):
        bus.bind_loop(asyncio.get_running_loop())
        gpu_task = asyncio.create_task(_gpu_loop(bus))
        if run_startup_checks:
            threading.Thread(target=_startup_checks, daemon=True,
                             name="manager-startup-checks").start()
        logger.info(f"관리 서버 초기화 완료 (DOWNLOAD_DIR={save_dir})")
        yield
        gpu_task.cancel()
        downloads.cancel_all()
        await supervisor.stop()

    def _startup_checks():
        startup_checks.log_essential_check()
        startup_checks.log_llamacpp_update_check()

    async def _gpu_loop(bus):
        while True:
            try:
                infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
                bus.publish("gpu", {"list": infos})
            except Exception as e:
                logger.warning(f"GPU 모니터링 오류: {e}")
            await asyncio.sleep(1.0)

    app = FastAPI(title="Lucia Manager", lifespan=lifespan)
    app.state.bus = bus
    app.state.supervisor = supervisor
    app.state.downloads = downloads
    app.state.shutdown_event = shutdown_event

    # ── 상태/서버 제어 ───────────────────────────────────────────
    @app.get("/api/state")
    async def get_state():
        infos = await asyncio.to_thread(gpu_info.get_all_vram_info)
        return {
            "status": supervisor.snapshot(),
            "downloads": downloads.snapshot(),
            "gpu": {"list": infos,
                    "error": gpu_info.get_gpu_status() if not infos else ""},
            "llama_installed_build": downloads.llama_installed_build(),
            "cpu_count": os.cpu_count(),
            "platform": platform.system(),
        }

    @app.post("/api/server/start")
    async def server_start():
        asyncio.create_task(supervisor.start())
        return {"ok": True}

    @app.post("/api/server/stop")
    async def server_stop():
        await supervisor.stop()
        return {"ok": True}

    @app.post("/api/server/restart")
    async def server_restart():
        asyncio.create_task(supervisor.restart())
        return {"ok": True}

    # ── 설정 ─────────────────────────────────────────────────────
    @app.get("/api/config")
    async def get_config():
        data = config_service.load_config(config_path)
        current = await asyncio.to_thread(gpu_info.get_all_vram_info)
        return {"config": data,
                "gpu_valid": config_service.validate_gpu_config(
                    data.get("GPU_DEVICES", []), current)}

    @app.put("/api/config")
    async def put_config(data: dict):
        await asyncio.to_thread(config_service.save_config, data, config_path)
        await asyncio.to_thread(_save_db_command)
        restarted = False
        if supervisor.procs["main"].alive:
            asyncio.create_task(supervisor.restart())
            restarted = True
        return {"ok": True, "restarted": restarted}

    def _save_db_command():
        # Ui/config_binding.save_config의 DB 저장부(줄 433~444) 이식
        from Core.sql import MySQLManager
        try:
            db = MySQLManager()
            try:
                if db.save_command():
                    logger.info("DB 설정 저장 완료")
                else:
                    logger.warning("DB 설정 저장 실패 또는 변경사항 없음")
            finally:
                db.close()
        except Exception:
            logger.exception("DB 저장 중 오류")

    # ── DB fetch ────────────────────────────────────────────────
    @app.get("/api/db/character")
    async def db_character():
        return {"data": await asyncio.to_thread(_fetch, "character")}

    @app.get("/api/db/llm")
    async def db_llm():
        return {"data": await asyncio.to_thread(_fetch, "llm")}

    @app.get("/api/db/tts-filter")
    async def db_tts_filter():
        merged = await asyncio.to_thread(_fetch, "tts")
        merged.update(await asyncio.to_thread(_fetch, "filter"))
        return {"data": merged}

    def _fetch(kind: str) -> dict:
        from Core.sql import MySQLManager
        fetchers = {"character": "fetch_server_command_settings",
                    "llm": "fetch_llm_settings",
                    "tts": "fetch_tts_settings",
                    "filter": "fetch_filter_settings"}
        try:
            row = getattr(MySQLManager(), fetchers[kind])()
            return config_service.normalize_db_row(row or {})
        except Exception:
            logger.exception(f"DB {kind} 조회 실패")
            return {}

    # ── SQL ─────────────────────────────────────────────────────
    @app.post("/api/sql/test")
    async def sql_test(body: dict):
        return await asyncio.to_thread(_sql_test, body)

    def _sql_test(body: dict) -> dict:
        import mysql.connector
        try:
            conn = mysql.connector.connect(
                host=body.get("host", ""), database=body.get("database", ""),
                user=body.get("user", ""), password=body.get("password", ""),
                port=int(body.get("port", 3306)))
            ok = conn.is_connected()
            conn.close()
            return {"ok": bool(ok), "error": None}
        except Exception as e:
            return {"ok": False, "error": str(e)}

    @app.post("/api/sql/register")
    async def sql_register(body: dict):
        from Core.sql import MySQLManager
        from Ui.system_controller import format_register_report  # Task 17에서 이 함수는 manager로 이동
        report = await asyncio.to_thread(
            lambda: MySQLManager().register_schema(
                host=body.get("host", ""), database=body.get("database", ""),
                user=body.get("user", ""), password=body.get("password", ""),
                port=int(body.get("port", 3306))))
        return {"ok": bool(report.get("ok")),
                "message": format_register_report(report), "report": report}

    # ── 다운로드 ────────────────────────────────────────────────
    @app.post("/api/downloads/{key}/start")
    async def download_start(key: str):
        job = downloads.get(key)
        if job is None:
            raise HTTPException(404, f"unknown download key: {key}")
        if not job.running:
            asyncio.create_task(asyncio.to_thread(job.run))
        return {"ok": True}

    @app.post("/api/downloads/{key}/cancel")
    async def download_cancel(key: str):
        if downloads.get(key) is None:
            raise HTTPException(404, f"unknown download key: {key}")
        downloads.cancel(key)
        return {"ok": True}

    @app.post("/api/downloads/essentials")
    async def download_essentials():
        async def run_all():
            for key in downloads.essential_keys():   # 순차 — 기존 일괄 버튼과 동일
                job = downloads.get(key)
                if job and not job.running:
                    logger.info(f"[다운로드] 일괄: '{key}' 시작")
                    await asyncio.to_thread(job.run)
        asyncio.create_task(run_all())
        return {"ok": True}

    # ── 파일 선택기 / 자동 선택 ──────────────────────────────────
    @app.get("/api/browse")
    async def api_browse(dir: str | None = None, exts: str | None = None):
        if not dir:
            return {"roots": browse.list_roots(), "path": "", "parent": "",
                    "dirs": [], "files": [], "sep": os.sep}
        try:
            out = browse.list_dir(dir, exts.split(",") if exts else None)
        except NotADirectoryError:
            raise HTTPException(404, "not a directory")
        out["roots"] = browse.list_roots()
        return out

    @app.post("/api/models/autoselect")
    async def models_autoselect(body: dict):
        from Core.LlamaCpp.autoselect import resolve_model_folder
        picked = await asyncio.to_thread(resolve_model_folder, body.get("folder", ""))
        return picked

    # ── 종료 ────────────────────────────────────────────────────
    @app.post("/api/shutdown")
    async def api_shutdown():
        logger.info("종료 요청 수신")
        downloads.cancel_all()
        await supervisor.stop()
        shutdown_event.set()
        return {"ok": True}

    # ── WebSocket ───────────────────────────────────────────────
    @app.websocket("/ws")
    async def ws_endpoint(ws: WebSocket):
        await ws.accept()
        q = bus.subscribe()
        try:
            await ws.send_json({"type": "status", "payload": supervisor.snapshot()})
            while True:
                ev = await q.get()
                await ws.send_json(ev)
        except WebSocketDisconnect:
            pass
        finally:
            bus.unsubscribe(q)

    # 정적 서빙은 맨 마지막 (API 경로 우선)
    if os.path.isdir(WEB_DIR):
        app.mount("/", StaticFiles(directory=WEB_DIR, html=True), name="web")

    return app
```

주의: `format_register_report`는 임시로 `Ui.system_controller`에서 가져온다 — Task 17에서 `Core/manager/app.py` 안으로 함수 본문(`Ui/system_controller.py` 줄 42~57)을 이동한다. (지금 옮기면 기존 UI가 깨진다 — 아니, 이동해도 기존 UI는 자기 사본을 갖고 있으니 무방하지만, 중복을 피하기 위해 전환 완료 시점에 옮긴다.)

- [ ] **Step 5: 통과 확인**

Run: `python -m pytest tests/manager/test_manager_app.py -v` → 6 passed, 1 skipped (static)
Run: `python -m pytest tests/ -q` → 기존 포함 전부 통과

- [ ] **Step 6: 커밋**

```bash
git add Core/manager/app.py Core/manager/startup_checks.py tests/manager/test_manager_app.py
git commit -m "feat: 관리 FastAPI 앱 — REST/WS/정적 서빙 + 기동 점검 이관"
```

---

### Task 11: 진입점 (`lucia_manager.py`)

**Files:**
- Create: `lucia_manager.py`
- Modify: `requirements.txt` (있다면) — `pywebview` 추가. 없으면 설치만: `pip install pywebview`

- [ ] **Step 1: pywebview 설치**

Run: `pip install pywebview`
Expected: 성공 (Windows에서는 pythonnet/WebView2 관련 의존성이 함께 설치됨)

- [ ] **Step 2: 구현**

```python
# lucia_manager.py
# ──────────────────────────────────────────────────────────────────────────────
# Lucia 관리 UI 진입점 (ui_main.py 대체).
# 관리용 FastAPI 서버를 스레드로 띄우고, pywebview 창(실패 시 기본 브라우저)으로 연다.
# ──────────────────────────────────────────────────────────────────────────────
import os
import sys

# [중요] FFmpeg DLL 경로 강제 인식 — 다른 import보다 먼저 (ui_main.py 줄 4~16 이식)
if os.name == "nt":
    base_dir = os.path.dirname(os.path.abspath(__file__))
    ffmpeg_bin_path = os.path.join(base_dir, "Lib", "ffmpeg")
    if os.path.exists(ffmpeg_bin_path):
        os.environ["PATH"] = ffmpeg_bin_path + os.pathsep + os.environ.get("PATH", "")
    else:
        print(f"[경고] 윈도우 환경: FFmpeg 내장 폴더를 찾을 수 없습니다: {ffmpeg_bin_path}")

import socket
import threading
import webbrowser

import uvicorn

from Core.manager.app import create_app
from Core.process_utils import is_port_free

MANAGER_HOST = "127.0.0.1"
MANAGER_PORT_START = 3990   # 메인(3545)/오디오(3546)/LLM(3982)/TTS(4595)와 겹치지 않는 대역
WINDOW_TITLE = "Project Lucia — 관리 패널"


def pick_port() -> int:
    for port in range(MANAGER_PORT_START, MANAGER_PORT_START + 20):
        if is_port_free(MANAGER_HOST, port):
            return port
    raise RuntimeError("관리 서버 포트를 확보할 수 없습니다 (3990~4009 모두 점유)")


def wait_ready(port: int, timeout: float = 15.0) -> bool:
    import time
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        try:
            with socket.create_connection((MANAGER_HOST, port), timeout=0.3):
                return True
        except OSError:
            time.sleep(0.15)
    return False


def run():
    port = pick_port()
    app = create_app()
    config = uvicorn.Config(app, host=MANAGER_HOST, port=port, log_level="warning")
    server = uvicorn.Server(config)
    threading.Thread(target=server.run, daemon=True, name="manager-uvicorn").start()

    if not wait_ready(port):
        print("관리 서버 기동 실패 — 로그를 확인하세요")
        server.should_exit = True
        sys.exit(1)

    url = f"http://{MANAGER_HOST}:{port}"
    shutdown_event = app.state.shutdown_event

    def finish():
        """창이 닫히거나 종료 버튼이 눌리면 자식 프로세스까지 정리하고 내린다."""
        try:
            import httpx
            httpx.post(f"{url}/api/shutdown", timeout=10)
        except Exception:
            pass
        server.should_exit = True

    try:
        import webview  # pywebview — 리눅스에서 WebKit2GTK 부재 시 여기서 실패한다
        window = webview.create_window(WINDOW_TITLE, url, width=1280, height=860)
        # 종료 버튼(POST /api/shutdown) → shutdown_event → 창 닫기
        def watch_shutdown():
            shutdown_event.wait()
            try:
                window.destroy()
            except Exception:
                pass
        threading.Thread(target=watch_shutdown, daemon=True).start()
        webview.start()          # 창이 닫힐 때까지 블로킹 (GUI는 메인 스레드 필수)
        finish()
    except Exception as e:
        print(f"pywebview 사용 불가({type(e).__name__}: {e}) — 기본 브라우저로 엽니다: {url}")
        webbrowser.open(url)
        # 브라우저 폴백: 종료 버튼(/api/shutdown)으로만 종료한다 (스펙 결정)
        shutdown_event.wait()
        finish()


if __name__ == "__main__":
    run()
```

- [ ] **Step 3: 수동 확인 (프런트가 아직 없으므로 API로)**

Run: `python -c "import lucia_manager"` → import 오류 없어야 함
Run(백그라운드): `python lucia_manager.py` 기동 후 별도 셸에서
`curl http://127.0.0.1:3990/api/state` → JSON 응답, `curl -X POST http://127.0.0.1:3990/api/shutdown` → 프로세스 종료 확인

- [ ] **Step 4: 커밋**

```bash
git add lucia_manager.py
git commit -m "feat: lucia_manager 진입점 — 관리 서버 + pywebview/브라우저 폴백"
```

---

### Task 12: 프런트 골격 (index.html / style.css / main.js / ws.js / api.js)

이후 프런트 태스크의 공통 기반. 탭 7개 네비게이션 + WS 연결 + 다크 테마.

**Files:**
- Create: `Ui/web/index.html`, `Ui/web/css/style.css`, `Ui/web/js/api.js`, `Ui/web/js/ws.js`, `Ui/web/js/main.js`
- Copy: `Ui/sample.png` → `Ui/web/img/sample.png`, `Ui/gpu.png` → `Ui/web/img/gpu.png`

- [ ] **Step 1: index.html**

```html
<!DOCTYPE html>
<html lang="ko">
<head>
<meta charset="utf-8">
<title>Project Lucia — 관리 패널</title>
<link rel="stylesheet" href="css/style.css">
<link rel="icon" href="img/sample.png">
</head>
<body>
<div id="app">
  <nav id="sidebar">
    <img id="logo" src="img/sample.png" alt="Lucia">
    <button class="nav-btn active" data-tab="monitoring">모니터링</button>
    <button class="nav-btn" data-tab="llm">LLM</button>
    <button class="nav-btn" data-tab="ttsfilter">TTS/필터</button>
    <button class="nav-btn" data-tab="library">라이브러리</button>
    <button class="nav-btn" data-tab="character">캐릭터</button>
    <button class="nav-btn" data-tab="sql">SQL</button>
    <button class="nav-btn" data-tab="about">About Me</button>
    <div class="nav-spacer"></div>
    <button id="apply-btn" class="accent">설정 적용</button>
    <button id="exit-btn" class="danger">프로그램 종료</button>
  </nav>
  <main id="content">
    <section id="tab-monitoring" class="tab active"></section>
    <section id="tab-llm" class="tab"></section>
    <section id="tab-ttsfilter" class="tab"></section>
    <section id="tab-library" class="tab"></section>
    <section id="tab-character" class="tab"></section>
    <section id="tab-sql" class="tab"></section>
    <section id="tab-about" class="tab"></section>
  </main>
</div>
<div id="modal-root"></div>
<script type="module" src="js/main.js"></script>
</body>
</html>
```

각 탭의 내부 마크업은 해당 탭 JS 모듈이 `innerHTML`로 렌더링한다(탭별 태스크에서 작성) — index.html은 골격만 갖는다.

- [ ] **Step 2: css/style.css**

다크 테마 CSS. 최소 포함 요소(전체 코드는 실행자가 아래 계약대로 작성):
- CSS 변수: `--bg:#16181d; --panel:#1e2128; --border:#2c313c; --text:#d7dae0; --muted:#8b93a1; --accent:#4f8cff; --ok:#5cb85c; --warn:#f0ad4e; --err:#d9534f; --idle:#6c757d; --info:#0275d8; --cyan:#5bc0de;`
- 레이아웃: `#app{display:flex;height:100vh}`, `#sidebar{width:180px;…}`, `.tab{display:none} .tab.active{display:block;…}`
- 로그 클래스(Task 2의 level_class와 1:1): `.log-critical{color:#ff5252;font-weight:bold;text-decoration:underline} .log-error{color:#ff6b6b;font-weight:bold} .log-warning{color:#ffb04f;font-weight:bold} .log-success{color:#69cc72;font-weight:bold} .log-debug{color:#6aa2ff} .log-info{color:var(--text)}`
- 상태 클래스(ServerStatusView color_map과 1:1): `.st-stopped{color:var(--err)} .st-running-ready{color:var(--ok)} .st-running-booting{color:var(--warn)} .st-running-process{color:var(--info)} .st-running-idle{color:var(--idle)} .st-restarting{color:var(--cyan)} .st-error{color:var(--err)} .st-disabled{color:var(--idle)}`
- 공용 컴포넌트: `.card`, `.row`, `.field`, `button`, `button.accent`, `button.danger`, `progress`, `.log-pane{font-family:monospace;overflow-y:auto;…}`, 모달(`#modal-root .modal`)

- [ ] **Step 3: js/api.js**

```javascript
// 관리 서버 REST 래퍼
async function req(method, path, body) {
  const opt = { method, headers: {} };
  if (body !== undefined) {
    opt.headers["Content-Type"] = "application/json";
    opt.body = JSON.stringify(body);
  }
  const r = await fetch(path, opt);
  if (!r.ok) throw new Error(`${method} ${path} → ${r.status}`);
  return r.json();
}
export const api = {
  get: (p) => req("GET", p),
  post: (p, b) => req("POST", p, b),
  put: (p, b) => req("PUT", p, b),
};
```

- [ ] **Step 4: js/ws.js**

```javascript
// WebSocket 이벤트 버스 구독 — type별 핸들러 등록, 자동 재연결
const handlers = new Map();   // type → Set<fn>

export function on(type, fn) {
  if (!handlers.has(type)) handlers.set(type, new Set());
  handlers.get(type).add(fn);
}

export function connect() {
  const ws = new WebSocket(`ws://${location.host}/ws`);
  ws.onmessage = (e) => {
    const ev = JSON.parse(e.data);
    (handlers.get(ev.type) || []).forEach((fn) => fn(ev.payload));
  };
  ws.onclose = () => setTimeout(connect, 1500);   // 관리 서버 재기동 대비
  ws.onerror = () => ws.close();
}
```

- [ ] **Step 5: js/main.js**

```javascript
import { api } from "./api.js";
import { connect } from "./ws.js";
import * as monitoring from "./tabs/monitoring.js";
import * as llm from "./tabs/llm.js";
import * as ttsfilter from "./tabs/ttsfilter.js";
import * as library from "./tabs/library.js";
import * as character from "./tabs/character.js";
import * as sql from "./tabs/sql.js";

const tabs = { monitoring, llm, ttsfilter, library, character, sql };

// 탭 전환
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".nav-btn").forEach((b) => b.classList.remove("active"));
    document.querySelectorAll(".tab").forEach((t) => t.classList.remove("active"));
    btn.classList.add("active");
    document.getElementById(`tab-${btn.dataset.tab}`).classList.add("active");
  });
});

// 설정 적용: 모든 탭의 폼 상태를 모아 PUT /api/config (기존 ApplyButton 동작)
document.getElementById("apply-btn").addEventListener("click", async () => {
  const data = {};
  for (const mod of Object.values(tabs)) {
    if (mod.collectConfig) Object.assign(data, mod.collectConfig());
  }
  await api.put("/api/config", data);
});

// 프로그램 종료 (기존 ExitButton 동작)
document.getElementById("exit-btn").addEventListener("click", async () => {
  try { await api.post("/api/shutdown"); } catch (_) {}
  document.body.innerHTML = "<p style='margin:2rem'>종료되었습니다. 이 창은 닫아도 됩니다.</p>";
  window.close();   // pywebview에서는 무시될 수 있음 — watch_shutdown이 창을 닫는다
});

async function boot() {
  const state = await api.get("/api/state");
  const config = (await api.get("/api/config")).config;
  for (const mod of Object.values(tabs)) {
    mod.init(state);                       // 탭 DOM 렌더 + WS 핸들러 등록
    if (mod.applyConfig) mod.applyConfig(config);
  }
  // about 탭은 정적 — index에서 직접 렌더
  connect();
}
boot();
```

각 탭 모듈의 계약: `init(state)` 필수, `applyConfig(data)`/`collectConfig()` 선택. 이후 태스크에서 이 계약대로 구현한다. Task 12 시점에서는 각 탭 파일을 `export function init(){}` 빈 구현으로 만들어 로드 오류가 없게 한다.

- [ ] **Step 6: 이미지 복사 + 수동 확인**

```bash
mkdir -p Ui/web/img && cp Ui/sample.png Ui/gpu.png Ui/web/img/
```

Run: `python lucia_manager.py` → 창(또는 브라우저)에 사이드바와 빈 탭이 뜨고 콘솔 오류가 없는지 확인. `tests/manager/test_manager_app.py::test_static_index_served`가 이제 skip 없이 통과하는지 확인.

- [ ] **Step 7: 커밋**

```bash
git add Ui/web
git commit -m "feat: 웹 UI 골격 — 탭 네비게이션·WS 구독·REST 래퍼·다크 테마"
```

---

### Task 13: 모니터링 탭 (`Ui/web/js/tabs/monitoring.js`)

기존: 시작/중지·재시작 버튼, 5개 상태 표시(수신/발신/LLM/TTS/오디오), System/LLM 로그창 + 삭제 버튼.

**Files:**
- Create: `Ui/web/js/tabs/monitoring.js` (Task 12의 빈 구현 교체)

- [ ] **Step 1: 구현**

```javascript
import { api } from "../api.js";
import { on } from "../ws.js";

// 상태 문자열 → CSS 클래스 (Ui/server_status_view.py color_map과 1:1)
const ST_CLASS = {
  "stopped": "st-stopped", "running(process)": "st-running-process",
  "running(booting)": "st-running-booting", "running(ready)": "st-running-ready",
  "running(idle)": "st-running-idle", "restarting": "st-restarting",
  "오류 발생": "st-error", "running": "st-running-ready", "booting": "st-running-booting",
  "error": "st-error", "disabled": "st-disabled",
};
// overall → 버튼 사양 (ServerStatusView.update_controls mapping 그대로)
const BTN_MAP = {
  "stopped":            { label: "시작",      startEnabled: true,  restartEnabled: false },
  "running(process)":   { label: "중지",      startEnabled: true,  restartEnabled: true },
  "running(booting)":   { label: "중지",      startEnabled: true,  restartEnabled: false },
  "running(ready)":     { label: "중지",      startEnabled: true,  restartEnabled: true },
  "restarting":         { label: "재시작중…", startEnabled: false, restartEnabled: false },
  "오류 발생":          { label: "시작",      startEnabled: true,  restartEnabled: false },
};

let running = false;
const MAX_LOG_LINES = 2000;

export function init(state) {
  const el = document.getElementById("tab-monitoring");
  el.innerHTML = `
    <div class="card row">
      <button id="mon-startstop">시작</button>
      <button id="mon-restart" disabled>재시작</button>
      <span>수신 <b id="st-in" class="st-stopped">■</b></span>
      <span>발신 <b id="st-out" class="st-stopped">■</b></span>
      <span>LLM <b id="st-llm" class="st-stopped">■</b></span>
      <span>TTS <b id="st-tts" class="st-stopped">■</b></span>
      <span>오디오 <b id="st-audio" class="st-stopped">■</b></span>
    </div>
    <div class="card">
      <div class="row"><h3>System 로그</h3><button id="mon-sys-clear">삭제</button></div>
      <div id="log-system" class="log-pane"></div>
    </div>
    <div class="card">
      <div class="row"><h3>LLM 로그</h3><button id="mon-llm-clear">삭제</button></div>
      <div id="log-llm" class="log-pane"></div>
    </div>`;

  document.getElementById("mon-startstop").addEventListener("click", () =>
    api.post(running ? "/api/server/stop" : "/api/server/start"));
  document.getElementById("mon-restart").addEventListener("click", () =>
    api.post("/api/server/restart"));
  document.getElementById("mon-sys-clear").addEventListener("click", () =>
    (document.getElementById("log-system").innerHTML = ""));
  document.getElementById("mon-llm-clear").addEventListener("click", () =>
    (document.getElementById("log-llm").innerHTML = ""));

  on("status", applyStatus);
  on("log", appendLog);
  applyStatus(state.status);
}

function applyStatus(s) {
  running = s.running;
  const spec = BTN_MAP[s.overall] || BTN_MAP["stopped"];
  const btn = document.getElementById("mon-startstop");
  btn.textContent = spec.label;
  btn.disabled = !spec.startEnabled;
  document.getElementById("mon-restart").disabled = !spec.restartEnabled;
  for (const [key, id] of [["in","st-in"],["out","st-out"],["llm","st-llm"],
                           ["tts","st-tts"],["audio","st-audio"]]) {
    const b = document.getElementById(id);
    // error_hint면 정지 전이라도 붉게 (mark_error_hint 재현)
    const cls = (s.error_hint && (key === "in" || key === "out"))
      ? "st-error" : (ST_CLASS[s[key]] || "st-stopped");
    b.className = cls;
  }
}

function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
  const atBottom = pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 8;
  const div = document.createElement("div");
  div.className = p.css;
  div.textContent = p.message;
  pane.appendChild(div);
  while (pane.childNodes.length > MAX_LOG_LINES) pane.removeChild(pane.firstChild);
  if (atBottom) pane.scrollTop = pane.scrollHeight;   // 기존 QTextBrowser 자동 스크롤 재현
}
```

- [ ] **Step 2: 수동 확인**

`python lucia_manager.py` → 모니터링 탭에서 [시작] 클릭 → 상태 칩이 booting→ready로 변하고 로그가 색상별로 흐르는지, [중지]로 전부 정리되는지 확인. (모델 미설정 환경이면 [진단] 로그가 붉게 뜨는 것까지가 정상 동작이다.)

- [ ] **Step 3: 커밋**

```bash
git add Ui/web/js/tabs/monitoring.js
git commit -m "feat: 모니터링 탭 — 서버 제어·상태 칩·실시간 로그 뷰어"
```

---

### Task 14: 파일 선택기 + LLM 탭

**Files:**
- Create: `Ui/web/js/filepicker.js`
- Create: `Ui/web/js/tabs/llm.js`

- [ ] **Step 1: filepicker.js 구현**

```javascript
import { api } from "./api.js";

// 서버 측 /api/browse 기반 모달 선택기.
// pickFile({exts:[".gguf"]}) → 전체 경로 or null / pickDir() → 폴더 경로 or null
export function pickFile(opt = {}) { return open({ mode: "file", ...opt }); }
export function pickDir(opt = {}) { return open({ mode: "dir", ...opt }); }

function open({ mode, exts = [], start = "" }) {
  return new Promise((resolve) => {
    const root = document.getElementById("modal-root");
    root.innerHTML = `
      <div class="modal-backdrop"><div class="modal">
        <div class="row"><input id="fp-path" readonly style="flex:1">
          <button id="fp-up">위로</button></div>
        <select id="fp-roots"></select>
        <ul id="fp-list" class="fp-list"></ul>
        <div class="row">
          <button id="fp-ok" class="accent" ${mode === "file" ? "disabled" : ""}>선택</button>
          <button id="fp-cancel">취소</button>
        </div>
      </div></div>`;
    let cur = "", selected = null, parent = "";

    const done = (v) => { root.innerHTML = ""; resolve(v); };
    root.querySelector("#fp-cancel").onclick = () => done(null);
    root.querySelector("#fp-ok").onclick = () =>
      done(mode === "dir" ? cur : selected);
    root.querySelector("#fp-up").onclick = () => parent && load(parent);
    root.querySelector("#fp-roots").onchange = (e) => load(e.target.value);

    async function load(dir) {
      const q = dir ? `?dir=${encodeURIComponent(dir)}${exts.length ? `&exts=${exts.join(",")}` : ""}` : "";
      const out = await api.get(`/api/browse${q}`);
      const rootsSel = root.querySelector("#fp-roots");
      rootsSel.innerHTML = out.roots.map((r) => `<option>${r}</option>`).join("");
      if (!dir) { load(out.roots[0]); return; }
      cur = out.path; parent = out.parent; selected = null;
      root.querySelector("#fp-path").value = cur;
      root.querySelector("#fp-ok").disabled = (mode === "file");
      const list = root.querySelector("#fp-list");
      list.innerHTML =
        out.dirs.map((d) => `<li class="fp-dir" data-n="${d.name}">📁 ${d.name}</li>`).join("") +
        (mode === "file"
          ? out.files.map((f) => `<li class="fp-file" data-n="${f.name}">📄 ${f.name}</li>`).join("")
          : "");
      list.querySelectorAll(".fp-dir").forEach((li) =>
        li.addEventListener("dblclick", () => load(cur + out.sep + li.dataset.n)));
      list.querySelectorAll(".fp-file").forEach((li) =>
        li.addEventListener("click", () => {
          list.querySelectorAll(".fp-file").forEach((x) => x.classList.remove("sel"));
          li.classList.add("sel");
          selected = cur + out.sep + li.dataset.n;
          root.querySelector("#fp-ok").disabled = false;
        }));
    }
    load(start);
  });
}
```

- [ ] **Step 2: llm.js 구현**

포함해야 하는 요소(기존 위젯 1:1 — 괄호는 기존 위젯명):
- 모델 폴더/파일 표시(LLMLocationTextBrowser/LLMModelTextBrowser) + [찾기](gguf 선택 → 폴더/파일명 분리 세팅), [자동 선택](pickDir → `POST /api/models/autoselect` → 결과 적용: 코어 없으면 전체 초기화 규칙 포함, Ui/config_binding.apply_auto_select 줄 182~208 규칙)
- mmproj/LoRA/MTP 경로(전체 경로는 dataset.fullPath에 보관, 표시는 파일명 — set_model_path 규칙) + 각 [찾기]/[해제], MTP 찾기는 사용 라디오 자동 ON, 해제는 OFF
- 순정모드 라디오(StockModeButtonYes/No — LoRA 없으면 disabled)
- MTP 사용 라디오(MtpEnableButtonYes/No)
- 컨텍스트(LLMOutputSpinBox), 스레드 select(1..cpu_count — state.cpu_count 사용), 캐시 양자화 select(LLMCacheQuantComboBox: F16/Q8_0/Q4_0), GPU 레이어(LLMGpuLayersSpinBox)
- 샘플링 7종 number input(LLM_TEMPERATURE, TOP_K, TOP_P, MIN_P, REPETITION/PRESENCE/FREQUENCY_PENALTY)
- GPU 슬롯 5개: 이미지(img/gpu.png), 이름 라벨, 체크박스(최소 1개 유지 규칙), 비율 스핀(0~100), 사용량 라벨(ws "gpu" 이벤트로 1초 갱신 — `--% (사용량 미지원 / NMB)` 폴백 포함, gpu_panel.update_gpu_usage 줄 128~161 규칙), 병렬 체크박스(2개 이상 선택 시만 활성)
- [DB에서 불러오기](LoadCommandButtonLLM → `GET /api/db/llm` → applyConfig(data))

모듈 계약 구현:
- `applyConfig(data)`: 키가 있을 때만 반영(없으면 보존 — config_binding의 None 보존 규칙)
- `collectConfig()`: `Ui/config_binding.save_config`(줄 367~415)의 LLM/GPU 부분과 같은 키로 수집. GPU 수집은 `collect_gpu_settings`(gpu_panel 줄 192~229) 규칙: 슬롯 위치→gpu_id 매핑, `GPU_INDEX`(콤마 문자열), `GPU_SPLIT`, `GPU_DEVICES` 목록

- [ ] **Step 3: 수동 확인**

`python lucia_manager.py` → LLM 탭: GPU 슬롯이 실제 GPU로 채워지고 사용량이 1초마다 갱신되는지, [찾기]로 .gguf 선택 시 폴더/파일명이 갈라져 들어가는지, [설정 적용] 후 `config.json`에 기존과 같은 키가 저장되는지 확인.

- [ ] **Step 4: 커밋**

```bash
git add Ui/web/js/filepicker.js Ui/web/js/tabs/llm.js
git commit -m "feat: LLM 탭 + 웹 파일 선택기 — 모델 지정·GPU 슬롯·샘플링 설정"
```

---

### Task 15: TTS/필터 + 캐릭터 + SQL 탭

**Files:**
- Create: `Ui/web/js/tabs/ttsfilter.js`
- Create: `Ui/web/js/tabs/character.js`
- Create: `Ui/web/js/tabs/sql.js`

- [ ] **Step 1: ttsfilter.js**

포함 요소(기존 1:1):
- TTS 모드 라디오 3개(끄기/GPU/CPU — TTS_MODE 0/1/2), 모드에 따라 언어 그룹 활성/비활성(_update_tts_ui_state 규칙), GPU 모드일 때만 TTS GPU 슬롯 그룹 활성
- 언어 select(LanguageComboBox), 장기기억 라디오(MEMORY_SUMMARY_ENABLE)
- TTS GPU 라디오 슬롯 5개 + 필터 GPU 사용 라디오(FILTER_USE_GPU) + 필터 GPU 라디오 슬롯 5개 (aux 슬롯 규칙: 선택 없으면 슬롯 0 기본, 저장은 gpu_id, 복원은 gpu_id→슬롯 — gpu_panel 줄 231~300)
- [DB에서 불러오기](`GET /api/db/tts-filter`)
- `applyConfig`/`collectConfig`: TTS_LANGUAGE, MEMORY_SUMMARY_ENABLE, TTS_MODE, TTS_GPU_INDEX, FILTER_USE_GPU, FILTER_GPU_INDEX

- [ ] **Step 2: character.js**

- 이름 input(CHARACTER_NAME), 콘셉트/피드백/검색 textarea(CHARACTER_CONCEPT/COMMAND_FEEDBACK/COMMAND_SEARCH), [DB에서 불러오기](`GET /api/db/character`)
- `collectConfig()`는 4키 반환

- [ ] **Step 3: sql.js**

- 접속 정보 5필드(MYSQL_HOST/DATABASE/USER/PASSWORD/PORT), [연결 테스트] → `POST /api/sql/test` → 결과 라벨("최종 결과 : OK"/"FAIL (사유)") + 성공 시에만 [테이블 등록] 버튼 활성(on_sql_test_button 규칙), [테이블 등록] → `POST /api/sql/register` → message 표시
- RAG 테스트 버튼 → 결과 라벨 "결과 : N/A (Google MCP 사용)" (기존 on_rag_test_button 그대로 — 서버 호출 없음)
- `collectConfig()`는 MYSQL_* 5키 반환

- [ ] **Step 4: About 탭**

`Ui/untitled.ui`의 About Me 탭(tab_10 근처)에서 표시 문자열을 추출해(`grep -B2 -A8 "About Me" Ui/untitled.ui`) `index.html`의 `#tab-about` 섹션에 정적 HTML로 옮긴다. 프로필 이미지는 `img/sample.png`.

- [ ] **Step 5: 수동 확인** — 각 탭 렌더·DB 불러오기(DB 없으면 빈 결과 로그)·설정 적용 왕복 확인

- [ ] **Step 6: 커밋**

```bash
git add Ui/web/js/tabs/ttsfilter.js Ui/web/js/tabs/character.js Ui/web/js/tabs/sql.js Ui/web/index.html
git commit -m "feat: TTS/필터·캐릭터·SQL·About 탭"
```

---

### Task 16: 라이브러리 탭 (`Ui/web/js/tabs/library.js`)

**Files:**
- Create: `Ui/web/js/tabs/library.js`

- [ ] **Step 1: 구현**

- 서브탭 2개: "필수 파일"(LlamaCpp/GptSoVits/Ffmpeg/Emotion/Router 5행 + [전부 다운로드] 버튼), "Gemma4_QAT"(Gemma4_e2b/e4b/12b/26b_a4b/31b 5행)
- 각 행: 제목, 진행 바(`<progress>`), 진행률/속도/남은시간 라벨, 상태 라벨, [다운로드]/[취소] 버튼
- llama.cpp 행 제목: `state.llama_installed_build`가 있으면 `llama.cpp (Vulkan) — {build} 설치됨`, 없으면 `llama.cpp (Vulkan) — 항상 최신 버전을 받습니다` (download_controller 줄 173~180 규칙)
- 초기 상태는 `state.downloads[key]`로 렌더(disabled 항목은 버튼 잠금 + 사유 표시), 이후 ws `download_progress` 이벤트로 갱신: `running`이면 [다운로드] 비활성/[취소] 활성, 속도는 `human_bytes(speed_bps)/s`, ETA는 `human_time(eta_s)` — 두 포맷 함수는 `Ui/utils.py` 줄 14~54의 JS 포팅으로 이 파일 안에 둔다
- [다운로드] → `POST /api/downloads/{key}/start`, [취소] → `/cancel`, [전부 다운로드] → `POST /api/downloads/essentials`

- [ ] **Step 2: 수동 확인** — Emotion(수백 MB)으로 실다운로드 1건: 진행률·속도·ETA 표시, 취소 시 폴더 삭제, 재다운로드 스킵("이미 다운로드됨") 확인

- [ ] **Step 3: 커밋**

```bash
git add Ui/web/js/tabs/library.js
git commit -m "feat: 라이브러리 탭 — 필수 파일·Gemma4_QAT 다운로드 행"
```

---

### Task 17: 구조 전환 마무리 — 구식 파일 삭제 + PyQt5 제거

**Files:**
- Modify: `Core/manager/app.py` — `format_register_report` 본문(Ui/system_controller.py 줄 42~57)을 모듈 함수로 이동, `from Ui.system_controller import ...` 제거
- Delete: `ui_main.py`, `Ui/untitled.ui`, `Ui/qt_log_handler.py`, `Ui/server_control.py`, `Ui/server_status_view.py`, `Ui/system_controller.py`, `Ui/nav_controller.py`, `Ui/config_binding.py`, `Ui/gpu_panel.py`, `Ui/download_controller.py`, `Ui/download_task.py`, `Ui/archive_download_task.py`, `Ui/model_registrys.py`(셔틀), `Ui/utils.py`, `Ui/sample.png`, `Ui/gpu.png`(web/img로 이미 복사됨), `Ui/__pycache__/`
- Delete/Modify tests: Qt 결합 테스트 정리

- [ ] **Step 1: 기존 테스트의 Qt 의존 분류**

Run: `grep -l "PyQt5\|Ui\." tests/*.py`
분류 기준:
- **삭제**: 위젯/QProcess 목킹으로 옛 Ui 모듈 자체를 검증하던 것 — `test_server_control.py`, `test_qt_log_handler.py`, `test_nav_controller.py`, `test_ui_controllers.py`, `test_ui_layout.py`, `test_download_task.py`, `test_archive_download_task.py`, `test_archive_download_task_latest.py`, `test_download_controller_essentials.py`, `test_startup_check_logging.py`, `test_llamacpp_update_logging.py` (대체: tests/manager/* 가 동일 로직을 이미 검증)
- **수정**: `Ui.model_registrys` 임포트만 바꾸면 되는 것 — `test_model_registrys.py` → `Core.manager.registry`로 임포트 변경
- **유지**: Core만 보는 나머지 전부
- 삭제 전 각 파일을 열어 위 분류가 맞는지 확인하고, 새 tests/manager/*에 대응 케이스가 없는 고유 검증(예: startup_check_logging의 특정 문구 검증)이 있으면 tests/manager/test_startup_checks.py로 이식한 뒤 삭제한다.

- [ ] **Step 2: format_register_report 이동 + 파일 삭제**

```bash
git rm ui_main.py Ui/untitled.ui Ui/qt_log_handler.py Ui/server_control.py Ui/server_status_view.py Ui/system_controller.py Ui/nav_controller.py Ui/config_binding.py Ui/gpu_panel.py Ui/download_controller.py Ui/download_task.py Ui/archive_download_task.py Ui/model_registrys.py Ui/utils.py Ui/sample.png Ui/gpu.png
```

- [ ] **Step 3: 잔존 참조 확인**

Run: `grep -rn "PyQt5\|ui_main\|Ui\.\(qt_log_handler\|server_control\|system_controller\|config_binding\|gpu_panel\|download\|model_registrys\|nav_controller\|utils\|server_status_view\)" Core/ tests/ *.py`
Expected: 0건 (README 등 문서 제외)

- [ ] **Step 4: 전체 테스트**

Run: `python -m pytest tests/ -q`
Expected: 전부 통과 (수량은 삭제·신설 반영치 — 실패 0이 기준)

- [ ] **Step 5: README 갱신**

`README.md`의 실행 방법을 `python ui_main.py` → `python lucia_manager.py`로, PyQt5 요구사항을 pywebview(+우분투는 `sudo apt install python3-gi gir1.2-webkit2-4.1` 또는 브라우저 폴백)로 갱신.

- [ ] **Step 6: 커밋**

```bash
git add -A Core/manager Ui tests README.md
git commit -m "refactor: PyQt5 UI 제거 — 웹 관리 UI로 전환 완료"
```

---

### Task 18: 수동 스모크 (Windows)

자동화 불가 항목의 최종 확인. 각 항목을 실제 앱(`python lucia_manager.py`)에서 수행한다.

- [ ] pywebview 창 기동 (창 제목/아이콘/크기)
- [ ] 서버 [시작] → 실모델 기동 → 상태 5종이 전부 초록(ready)까지 가는지
- [ ] 로그창: [진단] 블록 색상 강조, 노이즈 줄(GET /health 등) 미표시
- [ ] [설정 적용] → config.json 저장 + 실행 중 자동 재시작
- [ ] LLM 탭: 파일 선택기로 실제 .gguf 지정, 자동 선택 폴더 배정
- [ ] 라이브러리 탭: llama.cpp 최신 확인·다운로드·즉시 해제 → 그룹 제목 빌드 갱신
- [ ] SQL 탭: 연결 테스트 → 등록 버튼 활성 → 테이블 등록 1회
- [ ] 창 닫기 → 자식 프로세스(uvicorn/llama-server/GptSoVits) 전부 종료 확인 (`tasklist | findstr llama`)
- [ ] 종료 버튼 → 동일 확인
- [ ] (가능 시) Ubuntu: pywebview 미설치 상태에서 브라우저 폴백 기동 확인

문제 발견 시 각각 버그 수정 커밋. 전부 통과하면:

```bash
git add docs/superpowers/plans/2026-08-03-web-ui-migration.md
git commit -m "docs: 웹 UI 전환 계획 체크박스 갱신 — 스모크 완료"
```

---

## Self-Review 결과 (계획 작성 시 수행)

- **스펙 커버리지**: 아키텍처(T10·T11), 폴더 구조(T1~T12), REST/WS 규약(T10), 포팅 매핑 표의 9행(T3·T5·T4·T6·앱·T2·T10·T12~16·T11), 파일 선택기 통일(T7·T14), 프런트 7탭(T12~16), 종료 처리(T10·T11), 테스트 전략(각 태스크), 마이그레이션 순서(태스크 순서 = 백엔드→프런트→스모크→삭제... 순서 주의: 삭제(T17)가 스모크(T18)보다 앞이지만, T13~16의 태스크별 수동 확인이 선행 스모크 역할을 한다. 최종 스모크에서 문제가 나오면 수정 커밋으로 대응)
- **플레이스홀더**: 백엔드의 `...` 두 곳(T5)과 T8의 이식 지점은 전부 "기존 파일의 정확한 줄 범위"를 지정한 이식 지시다 — 신규 창작 여지 없음
- **타입 일관성**: 이벤트 payload 키(`channel/css/message`, `status` snapshot 키, `download_progress` 키)는 T2·T8·T13·T16이 동일 계약 사용. 상태 문자열·색상 클래스는 T8 계약과 T12 CSS·T13 매핑이 1:1
