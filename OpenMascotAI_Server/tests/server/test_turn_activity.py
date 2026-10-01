# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_turn_activity.py
# 채팅 활동 카운터(보고서 D8) — 큐에 들어갔거나 처리 중인 chat 턴 수. 0 아래로 내려가지 않고 여러 스레드에서 안전하다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import threading

from Core.server import turn_activity


def test_begin_end_and_active():
    assert turn_activity.count() == 0 and not turn_activity.active()
    turn_activity.begin()
    turn_activity.begin()
    assert turn_activity.count() == 2 and turn_activity.active()
    turn_activity.end()
    assert turn_activity.active()
    turn_activity.end()
    assert turn_activity.count() == 0 and not turn_activity.active()


def test_end_never_goes_below_zero(caplog):
    """짝이 안 맞는 end(정리 경로 중복 등)가 다음 턴의 활동 표시를 지우지 않게 0에서 멈춘다 — 조용히 넘기지 않고
    debug 한 줄을 남겨 짝 어긋남이 보이게 한다."""
    with caplog.at_level(logging.DEBUG, logger="server.turn_activity"):
        turn_activity.end()
    assert any("짝" in r.getMessage() for r in caplog.records if r.name == "server.turn_activity")
    turn_activity.begin()
    assert turn_activity.count() == 1


def test_matched_end_logs_nothing(caplog):
    turn_activity.begin()
    with caplog.at_level(logging.DEBUG, logger="server.turn_activity"):
        turn_activity.end()
    assert [r for r in caplog.records if r.name == "server.turn_activity"] == []


def test_concurrent_begin_end_balances():
    def work():
        for _ in range(1000):
            turn_activity.begin()
            turn_activity.end()

    threads = [threading.Thread(target=work) for _ in range(8)]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    assert turn_activity.count() == 0
