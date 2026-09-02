# ──────────────────────────────────────────────────────────────────────────────
# tests/server/test_memory_worker.py
# 사실 기억 추출 워커(스펙 2026-09-03 §5) — 2초 유예 뒤 실행, chat 도착 시 양보(유예 중 취소·진행 중 cancel),
# LLMCancelled → None 변환. 본체는 옛 롤링 요약 워커(2026-09-02 S4)와 같다.
# ──────────────────────────────────────────────────────────────────────────────
import threading
from types import SimpleNamespace

import pytest

import Core.runtime.server_config as server_config
import Core.server.memory_worker as mw


@pytest.fixture
def fast(monkeypatch):
    monkeypatch.setattr(mw, "MEMORY_GRACE_SEC", 0.05)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(mw, "DatabaseManager", lambda: SimpleNamespace(close=lambda: None))
    calls = []
    done = threading.Event()

    def fake_run(db, llm_call):
        calls.append(llm_call)
        done.set()
        return True

    monkeypatch.setattr(mw.memory, "run_pending_extraction", fake_run)
    yield SimpleNamespace(calls=calls, done=done)
    mw.yield_to_chat()      # 잔여 타이머 정리


def test_runs_after_grace_with_worker_llm_call(fast):
    mw.schedule()
    assert fast.done.wait(1.0)
    assert fast.calls[0] is mw._llm_call


def test_llm_call_binds_yield_event_and_maps_cancel_to_none(monkeypatch):
    seen = {}

    def fake_request(messages, cancel=None):
        seen["cancel"] = cancel
        return "{}"

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", fake_request)
    assert mw._llm_call([{"role": "user", "content": "u"}]) == "{}"
    assert seen["cancel"] is mw._yield

    def cancelled(messages, cancel=None):
        raise mw.llm_handler.LLMCancelled()

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", cancelled)
    assert mw._llm_call([]) is None


def test_yield_during_grace_skips_run(fast):
    mw.schedule()
    mw.yield_to_chat()
    assert not fast.done.wait(0.3)
    assert fast.calls == []


def test_yield_while_running_sets_cancel(fast, monkeypatch):
    seen = {}

    def fake_run(db, llm_call):
        mw.yield_to_chat()                                  # 추출 LLM 도중 chat 도착
        seen["set"] = mw._yield.is_set()
        fast.done.set()

    monkeypatch.setattr(mw.memory, "run_pending_extraction", fake_run)
    mw.schedule()
    assert fast.done.wait(1.0)
    assert seen["set"] is True


def test_reschedule_clears_previous_yield(fast):
    mw.yield_to_chat()          # 이전 턴에서 양보한 상태
    mw.schedule()               # 새 턴 종료 — 새 유예 창
    assert fast.done.wait(1.0)


def test_disabled_does_nothing(fast, monkeypatch):
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", False)
    mw.schedule()
    assert not fast.done.wait(0.2)


def test_run_does_not_null_a_newer_timer(fast):
    """발화한 옛 타이머의 _run은 그 사이 schedule()이 건 새 타이머를 지우지 않는다(타이머 동일성 가드)."""
    mw._yield.clear()
    newer = threading.Timer(60, lambda: None)
    mw._timer = newer
    try:
        mw._run()
        assert mw._timer is newer
        assert fast.done.is_set()
    finally:
        mw._timer = None
