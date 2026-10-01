# ──────────────────────────────────────────────────────────────────────────────
# 관리 서버의 실시간 이벤트 허브. WS 접속자마다 구독 큐를 하나씩 받고,
# publish()는 어느 스레드에서 불려도 안전하다 (call_soon_threadsafe).
# log 이벤트는 재생 버퍼에 보관해 접속 이전 로그도 새 구독자에게 전달한다.
# app.create_app()이 인스턴스를 하나 만들어 ManagerContext.bus로 넘기고, 기동 시 bind_loop()로
# uvicorn 루프를 연결한다. 발행자는 log_bus.BusLogHandler·Supervisor·다운로드 잡·컨셉 생성 등,
# 구독자는 app.py의 /ws 웹소켓 핸들러 하나다.
# EN: Real-time event hub for the management server. One asyncio.Queue per WS subscriber;
#     publish() is thread-safe (call_soon_threadsafe) and "log" events are kept in a replay buffer so
#     late subscribers still see earlier logs. Created in app.create_app(), consumed by the /ws handler in app.py.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import threading
from collections import deque

REPLAY_TYPES = ("log",)
REPLAY_MAX = 500        # 재생 버퍼 보관 이벤트 수
QUEUE_MAX = 2000        # 구독자별 큐 상한 — 밀린 구독자는 이벤트 유실을 허용한다


class EventBus:
    """스레드 안전한 발행/구독 허브. 구독은 루프 스레드에서, 발행은 어느 스레드에서든 가능하다."""

    def __init__(self):
        """루프 미연결 상태로 시작한다 — bind_loop() 전의 publish는 재생 버퍼에만 남는다."""
        self._loop: asyncio.AbstractEventLoop | None = None
        self._subs: set[asyncio.Queue] = set()
        self._replay: deque = deque(maxlen=REPLAY_MAX)
        self._lock = threading.Lock()

    def bind_loop(self, loop: asyncio.AbstractEventLoop) -> None:
        """앱 기동 시 uvicorn 이벤트 루프를 연결한다. 연결 전 publish는 재생 버퍼에만 쌓인다."""
        self._loop = loop

    @property
    def loop(self) -> asyncio.AbstractEventLoop | None:
        """bind_loop로 연결된 루프(없으면 None) — 워커 스레드가 call_soon_threadsafe로 넘길 때 쓴다."""
        return self._loop

    def subscribe(self) -> asyncio.Queue:
        """(이벤트 루프 안에서 호출) 새 구독 큐를 만들고 log 재생 버퍼를 먼저 채워 돌려준다."""
        q: asyncio.Queue = asyncio.Queue(maxsize=QUEUE_MAX)
        with self._lock:
            for ev in self._replay:
                q.put_nowait(ev)
            self._subs.add(q)
        return q

    def unsubscribe(self, q: asyncio.Queue) -> None:
        """구독 큐를 제거한다 (WS 연결 종료 시). 이미 없는 큐를 넘겨도 조용히 넘어간다."""
        with self._lock:
            self._subs.discard(q)

    def replay_snapshot(self) -> list:
        """재생 버퍼(최근 log 이벤트, 오래된 것부터)의 복사본 — 진단 묶음(보고서 F12)이 로그 끝 줄을 읽는다. 어느 스레드에서든 안전."""
        with self._lock:
            return [{"type": ev["type"], "payload": dict(ev["payload"])} for ev in self._replay]

    def subscriber_count(self) -> int:
        """지금 구독 중인 큐(WS 접속자) 수 — app.py GPU 루프가 0이면 열거를 쉰다(보고서 U16)."""
        with self._lock:
            return len(self._subs)

    def publish(self, type_: str, payload: dict) -> None:
        """모든 구독자에게 이벤트를 전달한다. 어느 스레드에서든 호출 가능.

        재생 버퍼 append는 항상 루프 스레드(_fanout)에서 subscribe()와 같은 락으로
        직렬화된다 — 그래야 "재생분 + 라이브분" 중복 전달이 생기지 않는다.
        루프가 아직 bind 안 됐거나 닫힌 경우(또는 그 사이 닫혀 스케줄링이 실패한 경우)에는
        팬아웃이 불가능하므로 이 스레드에서 바로 재생 버퍼에 남긴다.
        """
        ev = {"type": type_, "payload": payload}
        loop = self._loop
        if loop is None or loop.is_closed():
            self._append_replay(ev)
            return
        try:
            loop.call_soon_threadsafe(self._fanout, ev)
        except RuntimeError:
            # is_closed() 체크와 스케줄링 사이에 루프가 닫힌 경우(TOCTOU) — 호출자에게
            # 예외를 전파하지 않고, 팬아웃이 못 일어났으니 재생 버퍼에만 남긴다.
            self._append_replay(ev)

    def _append_replay(self, ev: dict) -> None:
        """팬아웃이 불가능할 때(루프 미연결·닫힘) 재생 대상 이벤트만 버퍼에 남긴다. 어느 스레드에서든 안전."""
        with self._lock:
            if ev["type"] in REPLAY_TYPES:
                self._replay.append(ev)

    def _fanout(self, ev: dict) -> None:
        """루프 스레드에서만 실행된다. subscribe()와 같은 락을 쓰므로 재생 버퍼 append와
        구독자 목록 스냅샷이 subscribe() 호출과 직렬화되어 중복/누락 없이 정확히 1번 전달된다."""
        with self._lock:
            if ev["type"] in REPLAY_TYPES:
                self._replay.append(ev)
            subs = list(self._subs)
        for q in subs:
            try:
                q.put_nowait(ev)
            except asyncio.QueueFull:
                pass  # 소비가 멎은 구독자 — 유실 허용 (WS 끊김 시 정리됨)
