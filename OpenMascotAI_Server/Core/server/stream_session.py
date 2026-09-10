# ──────────────────────────────────────────────────────────────────────────────
# Core/server/stream_session.py
# 연결(waiter_key)별 스트리밍 채팅 턴의 취소 토큰 레지스트리.
# 연결당 동시에 최대 1턴 — begin()이 이전 턴을 자동 취소한다.
# 취소 주체: 클라 chat_cancel, 새 chat 도착(선점), WS 종료 (ws_loop).
# ──────────────────────────────────────────────────────────────────────────────
import threading
import uuid


class _StreamSessions:
    def __init__(self):
        self._lock = threading.Lock()
        self._active = {}   # conn_key -> (turn_id, threading.Event)

    def begin(self, conn_key: str):
        """새 스트리밍 턴을 연다 → (turn_id, cancel_event). 이전 턴이 있으면 취소한다."""
        with self._lock:
            old = self._active.get(conn_key)
            if old:
                old[1].set()
            turn_id = uuid.uuid4().hex
            ev = threading.Event()
            self._active[conn_key] = (turn_id, ev)
            return turn_id, ev

    def cancel(self, conn_key: str) -> bool:
        """진행 중 턴을 취소한다. 취소한 턴이 있었으면 True."""
        with self._lock:
            cur = self._active.pop(conn_key, None)
        if cur:
            cur[1].set()
            return True
        return False

    def end(self, conn_key: str, turn_id: str) -> None:
        """턴 정상 종료 — 자기 턴일 때만 지운다(그 사이 begin된 새 턴 보호)."""
        with self._lock:
            cur = self._active.get(conn_key)
            if cur and cur[0] == turn_id:
                del self._active[conn_key]


stream_sessions = _StreamSessions()

# 관찰·알림(백그라운드 발화) 턴의 취소 레지스트리 — 연결당 최대 1개(클라 _isObservingBusy가 보장).
# 취소 주체: 새 chat 도착(ws_loop 리더 — 사용자 우선), WS 종료, chat_cancel(사용자 중단)도 끊는다(2026-09-10).
# 스펙 2026-09-02 §4-3 · 2026-09-10 §3-3.
bg_sessions = _StreamSessions()
