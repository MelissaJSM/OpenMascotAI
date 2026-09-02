# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_summary_worker.py
# 롤링 요약 워커(스펙 2026-09-02 §4-4) — 2초 유예 뒤 실행, chat 도착 시 양보(유예 중 취소·진행 중 cancel).
# ──────────────────────────────────────────────────────────────────────────────
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.summary_worker as sw


@pytest.fixture
def fast(monkeypatch):
    monkeypatch.setattr(sw, "SUMMARY_GRACE_SEC", 0.05)
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", True)
    monkeypatch.setattr(sw, "DatabaseManager", lambda: SimpleNamespace(close=lambda: None))
    calls = []
    done = threading.Event()

    def fake_run(db, tok, llm_call):
        calls.append(llm_call)
        done.set()
        return True

    monkeypatch.setattr(sw.memory, "run_pending_summary", fake_run)
    yield SimpleNamespace(calls=calls, done=done)
    sw.yield_to_chat()      # 잔여 타이머 정리


def test_runs_after_grace_with_cancel_bound(fast):
    sw.schedule()
    assert fast.done.wait(1.0)
    llm_call = fast.calls[0]
    assert llm_call.func is sw.llm_handler.run_summary_request
    assert llm_call.keywords["cancel"] is sw._yield


def test_yield_during_grace_skips_run(fast):
    sw.schedule()
    sw.yield_to_chat()
    assert not fast.done.wait(0.3)
    assert fast.calls == []


def test_yield_while_running_sets_cancel(fast, monkeypatch):
    seen = {}

    def fake_run(db, tok, llm_call):
        sw.yield_to_chat()                                  # 요약 LLM 도중 chat 도착
        seen["set"] = llm_call.keywords["cancel"].is_set()
        fast.done.set()

    monkeypatch.setattr(sw.memory, "run_pending_summary", fake_run)
    sw.schedule()
    assert fast.done.wait(1.0)
    assert seen["set"] is True


def test_reschedule_clears_previous_yield(fast):
    sw.yield_to_chat()          # 이전 턴에서 양보한 상태
    sw.schedule()               # 새 턴 종료 — 새 유예 창
    assert fast.done.wait(1.0)


def test_disabled_does_nothing(fast, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_SUMMARY_ENABLE", False)
    sw.schedule()
    assert not fast.done.wait(0.2)


def test_run_does_not_null_a_newer_timer(fast):
    """발화한 옛 타이머의 _run은 그 사이 schedule()이 건 새 타이머를 지우지 않는다(타이머 동일성 가드)."""
    sw._yield.clear()                               # 앞 테스트의 양보 표시(픽스처 teardown) 제거
    newer = threading.Timer(60, lambda: None)      # 시작하지 않은 자리표시자 — 현재 스레드가 아니다
    sw._timer = newer
    try:
        sw._run()                                   # 메인 스레드에서 직접 호출 = 옛 타이머의 발화
        assert sw._timer is newer                   # 새 예약은 그대로
        assert fast.done.is_set()                   # 요약 자체는 정상 실행
    finally:
        sw._timer = None
