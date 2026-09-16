# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_memory_worker.py
# 사실 기억 추출 워커(스펙 2026-09-03 §5) — 2초 유예 뒤 실행, chat 도착 시 양보(유예 중 취소·진행 중 cancel),
# LLMCancelled → None 변환. 본체는 옛 롤링 요약 워커(2026-09-02 S4)와 같다.
# ──────────────────────────────────────────────────────────────────────────────
import threading
from types import SimpleNamespace

import pytest
import requests

import Core.runtime.server_config as server_config
import Core.memory.worker as mw


@pytest.fixture
def fast(monkeypatch):
    # 앞 테스트 잔류 상태(양보 표시·진행 플래그·타이머) 의존 제거
    mw._yield.clear()
    monkeypatch.setattr(mw, "_running", False)
    monkeypatch.setattr(mw, "_timer", None)
    monkeypatch.setattr(mw, "_pending_clear", False)
    monkeypatch.setattr(mw, "MEMORY_GRACE_SEC", 0.05)
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(mw, "DatabaseManager", lambda: SimpleNamespace(close=lambda: None))
    calls = []
    done = threading.Event()

    def fake_run(db, llm_call):
        calls.append(llm_call)
        done.set()
        return True

    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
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


@pytest.mark.parametrize("exc", [
    requests.exceptions.ConnectionError("refused"),
    requests.exceptions.HTTPError("503 Service Unavailable"),   # raise_for_status — 재기동 중 503
    requests.exceptions.ReadTimeout("read timed out"),
])
def test_llm_call_maps_request_exceptions_to_none(monkeypatch, exc):
    """llama-server 재기동 중 등 환경 실패(연결·HTTP·타임아웃)는 모델 결함이 아니다 — None(실패 카운터 미반영)."""
    def down(messages, cancel=None):
        raise exc

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", down)
    assert mw._llm_call([{"role": "user", "content": "u"}]) is None


def test_llm_call_maps_unauthorized_to_none(monkeypatch):
    """API 키 거부/미설정(LLMUnauthorized — RuntimeError 계열)은 환경 실패다 — None(실패 카운터 미반영).
    아니면 3턴 뒤 그 배치가 영영 건너뛰어진다(키를 고쳐도 복구 불가)."""
    from Core.llm.providers.base import LLMUnauthorized

    def denied(messages, cancel=None):
        raise LLMUnauthorized("API 키가 거부되었습니다(HTTP 401)")

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", denied)
    assert mw._llm_call([{"role": "user", "content": "u"}]) is None


def test_unauthorized_keeps_watermark_and_no_batch_failure(tmp_path, monkeypatch):
    """실SQLite 왕복 — 워커의 _llm_call이 LLMUnauthorized를 None으로 바꿔 extract가 워터마크·실패 회계를 건드리지 않는다."""
    import Core.memory.extract as extract
    from Core.llm.providers.base import LLMUnauthorized
    from Core.db.sql import DatabaseManager

    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    extract._batch_failures.clear()
    db = DatabaseManager()
    db.insert_log("u", "a", "neutral")

    def denied(messages, cancel=None):
        raise LLMUnauthorized("API 키 미설정")

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", denied)
    for _ in range(4):
        assert extract.run_pending_extraction(db, mw._llm_call) is False
    assert db.fetch_memory_state()["last_fact_log_id"] == 0
    assert extract._batch_failures == {}
    db.close()


def test_llm_call_propagates_non_request_exceptions(monkeypatch):
    """requests 계열이 아닌 예외는 그대로 올라가 extract의 실패 회계를 탄다."""
    def broken(messages, cancel=None):
        raise RuntimeError("model went sideways")

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", broken)
    with pytest.raises(RuntimeError):
        mw._llm_call([{"role": "user", "content": "u"}])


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

    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
    mw.schedule()
    assert fast.done.wait(1.0)
    assert seen["set"] is True


def test_schedule_while_running_after_yield_fires_next_run(fast, monkeypatch):
    """진행 중(락 대기 포함) 양보 → 그 chat 턴 종료 schedule() 순이면, 진행이 끝난 뒤 양보 표시가 지워져
    새 타이머의 _run이 무효 발화하지 않고 실제로 추출을 한 번 더 부른다(_pending_clear)."""
    calls = []

    def fake_run(db, llm_call):
        calls.append(llm_call)
        if len(calls) == 1:
            mw.yield_to_chat()              # 추출 진행 중 chat 도착
            mw.schedule()                   # 그 chat 턴 종료 — _running이라 _yield는 아직 못 지운다
        else:
            fast.done.set()

    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
    mw.schedule()
    assert fast.done.wait(1.0)
    assert len(calls) == 2
    assert mw._pending_clear is False


def test_db_close_failure_does_not_escape(fast, monkeypatch):
    """DB close 예외는 Timer 스레드의 unhandled exception으로 새지 않는다."""
    def boom():
        raise RuntimeError("close 실패")

    monkeypatch.setattr(mw, "DatabaseManager", lambda: SimpleNamespace(close=boom))
    mw._run()                               # 예외가 밖으로 나오면 여기서 실패
    assert fast.done.is_set()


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
