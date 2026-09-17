# ──────────────────────────────────────────────────────────────────────────────
# Core/server/stream_session.py
# 연결(waiter_key)별 스트리밍 채팅 턴의 취소 토큰 레지스트리.
# 연결당 동시에 최대 1턴 — begin()이 이전 턴을 자동 취소한다.
# 취소 주체: 클라 chat_cancel, 새 chat 도착(선점), WS 종료 (ws_loop).
# 사용처: handlers/chat.py(begin/end)·ws_loop(cancel)·observe/notification(bg_sessions)·segment_stream(end).
# EN: Per-connection cancel-token registry for streaming turns (one active turn per connection;
#     begin() preempts the previous one). stream_sessions = user chat, bg_sessions = observe/notification.
# ──────────────────────────────────────────────────────────────────────────────
import threading
import uuid


class _StreamSessions:
    """conn_key → (turn_id, cancel_event) 레지스트리. 이벤트 루프와 producer 스레드가 함께 만지므로
    threading.Lock으로 보호한다. cancel_event는 threading.Event — LLM 스트림 스레드가 직접 검사한다."""

    def __init__(self):
        """빈 레지스트리."""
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
