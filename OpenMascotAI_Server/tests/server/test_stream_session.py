# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_stream_session.py
# 스트리밍 턴 취소 레지스트리 — begin이 이전 턴을 자동 취소, cancel/end 동작.
# ──────────────────────────────────────────────────────────────────────────────
from Core.server.stream_session import _StreamSessions


def test_begin_returns_turn_and_event():
    s = _StreamSessions()
    turn_id, ev = s.begin("c1")
    assert turn_id and not ev.is_set()


def test_begin_cancels_previous_turn():
    s = _StreamSessions()
    _, ev1 = s.begin("c1")
    turn2, ev2 = s.begin("c1")
    assert ev1.is_set() and not ev2.is_set()


def test_cancel_sets_event_and_clears():
    s = _StreamSessions()
    _, ev = s.begin("c1")
    assert s.cancel("c1") is True
    assert ev.is_set()
    assert s.cancel("c1") is False      # 이미 비었음


def test_end_only_clears_own_turn():
    s = _StreamSessions()
    turn1, _ = s.begin("c1")
    turn2, ev2 = s.begin("c1")
    s.end("c1", turn1)                  # 낡은 턴의 end는 무시
    assert s.cancel("c1") is True       # turn2가 아직 살아 있었다
    assert ev2.is_set()


def test_connections_are_isolated():
    s = _StreamSessions()
    _, ev_a = s.begin("a")
    s.begin("b")
    assert s.cancel("b") is True
    assert not ev_a.is_set()


def test_bg_sessions_is_separate_registry():
    """관찰·알림 턴 레지스트리는 채팅 턴 레지스트리와 독립이다 — chat 취소가 관찰을 건드리지 않고 그 역도 성립."""
    from Core.server.stream_session import bg_sessions, stream_sessions
    assert bg_sessions is not stream_sessions
    _, chat_ev = stream_sessions.begin("k1")
    _, bg_ev = bg_sessions.begin("k1")
    assert bg_sessions.cancel("k1") is True and bg_ev.is_set() and not chat_ev.is_set()
    stream_sessions.cancel("k1")
