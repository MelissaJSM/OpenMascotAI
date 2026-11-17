# ──────────────────────────────────────────────────────────────────────────────
# tests/memory/test_memory_worker.py
# 사실 기억 추출 워커(스펙 2026-09-03 §5) — 2초 유예 뒤 실행, chat 도착 시 양보(유예 중 취소·진행 중 cancel),
# LLMCancelled → None 변환. 본체는 옛 롤링 요약 워커(2026-09-02 S4)와 같다.
# ──────────────────────────────────────────────────────────────────────────────
import threading
import time
from types import SimpleNamespace

import pytest
import requests

import Core.runtime.server_config as server_config
import Core.memory.worker as mw
from Core.server import turn_activity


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

    def fake_run(db, llm_call, **kw):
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

    def fake_run(db, llm_call, **kw):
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

    def fake_run(db, llm_call, **kw):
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


# ── 진행 중인 채팅 턴이 있으면 추출을 미룬다(보고서 D8) ─────────────────────────────

def test_run_waits_while_a_chat_turn_is_active_then_runs(fast):
    """대기·진행 중인 chat 턴이 있으면 추출을 시작하지 않고 다시 예약한다 — 그 턴의 LLM 호출 사이에 모델 락을 잡지
    않게. 턴이 끝나면(새 schedule 없이도) 다시 예약된 타이머가 추출한다."""
    turn_activity.begin()
    mw.schedule()
    assert not fast.done.wait(0.3)          # 유예(0.05초)가 여러 번 지나도 시작하지 않는다
    assert fast.calls == []
    turn_activity.end()
    assert fast.done.wait(1.0)


def test_interrupted_turn_finalize_cannot_slip_extraction_into_the_new_turn(fast):
    """보고서 D8 순서 — 말하는 중 새 chat B 도착(리더: 활동 +1, 양보) → 끊긴 턴 A의 마무리가 schedule()로 양보 표시를
    지운다. 예전엔 2초 뒤 추출이 B의 1·2차 LLM 호출 사이에 끼어들었다 — 이제 B가 끝날 때까지 기다린다."""
    turn_activity.begin()                   # B가 큐에 들어감
    mw.yield_to_chat()
    mw.schedule()                           # A의 마무리
    assert not mw._yield.is_set()           # 양보 표시는 지워졌지만
    assert not fast.done.wait(0.3)          # B가 도는 동안 추출은 시작하지 않는다
    turn_activity.end()                     # B 끝
    assert fast.done.wait(1.0)


# ── API 모드 묶음 추출(보고서 P4) — 로컬은 지금대로 턴마다 ───────────────────────────

def _api_mode(monkeypatch):
    monkeypatch.setattr(server_config.LLM, "PROVIDER_MODE", "api", raising=False)


def _recording_run(fast, defer_above_one: bool):
    """run_pending_extraction 대역 — 받은 min_pairs를 남긴다. defer_above_one이면 min_pairs>1일 때 '쌍 부족'으로 미룬다."""
    seen = []

    def fake_run(db, llm_call, min_pairs=1, meta=None):
        seen.append(min_pairs)
        if defer_above_one and min_pairs > 1:
            meta["deferred"] = True
            return False
        fast.done.set()
        return True
    return seen, fake_run


def test_local_mode_extracts_every_turn(fast, monkeypatch):
    seen, fake_run = _recording_run(fast, defer_above_one=True)
    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
    mw.schedule()
    assert fast.done.wait(1.0)
    assert seen == [1]


def test_api_mode_with_three_pairs_runs_at_once(fast, monkeypatch):
    _api_mode(monkeypatch)
    seen, fake_run = _recording_run(fast, defer_above_one=False)     # 쌍이 3개 이상 쌓여 있다
    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
    mw.schedule()
    assert fast.done.wait(1.0)
    assert seen == [mw.API_BATCH_MIN_PAIRS] and mw.API_BATCH_MIN_PAIRS == 3
    assert mw._timer is None                # 추출했으면 조용한 시간 타이머를 다시 걸지 않는다


def test_api_mode_with_one_pair_waits_for_the_quiet_window(fast, monkeypatch):
    """쌍이 3개 미만이면 마지막 턴 뒤 조용한 시간(API_BATCH_QUIET_SEC, 기본 90초)까지 미루고, 그 뒤엔 1쌍이라도 추출한다."""
    _api_mode(monkeypatch)
    assert mw.API_BATCH_QUIET_SEC == 90.0
    monkeypatch.setattr(mw, "API_BATCH_QUIET_SEC", 0.4)
    seen, fake_run = _recording_run(fast, defer_above_one=True)
    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
    started = time.monotonic()
    mw.schedule()
    assert fast.done.wait(2.0)
    assert seen == [mw.API_BATCH_MIN_PAIRS, 1]
    assert time.monotonic() - started >= 0.35      # 조용한 시간이 지난 뒤에야 1쌍으로 추출


def test_api_mode_deferral_rearms_for_the_rest_of_the_quiet_window(fast, monkeypatch):
    _api_mode(monkeypatch)
    monkeypatch.setattr(mw, "API_BATCH_QUIET_SEC", 30.0)
    seen, fake_run = _recording_run(fast, defer_above_one=True)
    monkeypatch.setattr(mw.extract, "run_pending_extraction", fake_run)
    mw.schedule()
    deadline = time.monotonic() + 2.0
    while (mw._timer is None or mw._timer.interval == mw.MEMORY_GRACE_SEC) and time.monotonic() < deadline:
        time.sleep(0.01)
    assert seen == [mw.API_BATCH_MIN_PAIRS]
    assert 29.0 < mw._timer.interval <= 30.0       # 남은 조용한 시간만큼 — 새 턴이 오면 schedule()이 다시 잰다


# ── 자기 전송 어댑터(Anthropic·OpenAI Responses)의 일시 장애(점검 2026-11-17 S-9) ────────────
def _fake_anthropic(monkeypatch):
    """SDK 없이 예외 계층만 흉내 낸 anthropic 모듈을 sys.modules에 올린다(어댑터가 __cause__로 다는 예외들)."""
    import sys
    import types

    class APIError(Exception):
        pass

    class APIConnectionError(APIError):
        pass

    class APIStatusError(APIError):
        def __init__(self, status_code):
            super().__init__(f"status {status_code}")
            self.status_code = status_code

    mod = types.SimpleNamespace(APIError=APIError, APIConnectionError=APIConnectionError, APIStatusError=APIStatusError)
    monkeypatch.setitem(sys.modules, "anthropic", mod)
    return mod


def _wrapped(message, cause):
    """어댑터처럼 `raise RuntimeError(...) from cause`로 감싼 예외."""
    try:
        raise RuntimeError(message) from cause
    except RuntimeError as e:
        return e


def _raising(monkeypatch, exc):
    def boom(messages, cancel=None):
        raise exc

    monkeypatch.setattr(mw.llm_handler, "run_memory_request", boom)


@pytest.mark.parametrize("status", [429, 500, 503, 529, 408, 200])
def test_llm_call_maps_anthropic_transient_status_errors_to_none(monkeypatch, status):
    """Anthropic 어댑터는 429·5xx·529(과부하)·스트림 도중 오류 이벤트(상태 200)를 RuntimeError로 감싸 올린다 — 모델 결함이 아니라
    일시 장애다. None으로 바꿔 실패로 세지 않는다(예전에는 세 번 겹치면 그 구간의 기억 추출이 건너뛰어졌다)."""
    sdk = _fake_anthropic(monkeypatch)
    _raising(monkeypatch, _wrapped(f"Anthropic 오류(HTTP {status}): overloaded", sdk.APIStatusError(status)))   # loc-ignore
    assert mw._llm_call([{"role": "user", "content": "u"}]) is None


def test_llm_call_maps_anthropic_connection_and_timeout_failures_to_none(monkeypatch):
    sdk = _fake_anthropic(monkeypatch)
    _raising(monkeypatch, _wrapped("Anthropic 연결 실패: reset", sdk.APIConnectionError("reset")))   # loc-ignore
    assert mw._llm_call([]) is None
    _raising(monkeypatch, TimeoutError("Anthropic 요청 시간 초과"))   # loc-ignore — 어댑터가 APITimeoutError를 내장 TimeoutError로 올린다
    assert mw._llm_call([]) is None


@pytest.mark.parametrize("status", [400, 404, 413, 422])
def test_llm_call_still_counts_anthropic_request_defects(monkeypatch, status):
    """요청을 고쳐도 소용없는 4xx는 같은 배치를 다시 보내도 같다 — 지금처럼 실패로 센다(세 번 뒤 건너뛴다. 아니면 그 배치에서
    추출이 영영 멈춘다)."""
    sdk = _fake_anthropic(monkeypatch)
    _raising(monkeypatch, _wrapped(f"Anthropic 요청 거부({status})", sdk.APIStatusError(status)))   # loc-ignore
    with pytest.raises(RuntimeError):
        mw._llm_call([])


def test_llm_call_maps_a_cut_responses_stream_to_none(monkeypatch):
    """OpenAI Responses의 HTTP 단계 실패(429·5xx·연결)는 requests 예외라 이미 걸러진다 — 스트림이 중간에 끊긴 경우만 RuntimeError라
    문구로 알아본다. 그 문구는 어댑터 소스와 글자까지 같아야 한다."""
    import inspect

    import Core.llm.providers.openai_responses as responses
    source = inspect.getsource(responses)
    for message in mw._STREAM_CUT_MESSAGES:
        assert f'ui_text("{message}")' in source
        _raising(monkeypatch, RuntimeError(message))
        assert mw._llm_call([]) is None


def test_transient_provider_failures_keep_the_watermark_and_no_batch_failure(tmp_path, monkeypatch):
    """실SQLite 왕복 — 일시 장애가 네 번 이어져도 워터마크가 그대로라 그 구간은 다음 기회에 다시 추출된다."""
    import Core.memory.extract as extract
    from Core.db.sql import DatabaseManager

    sdk = _fake_anthropic(monkeypatch)
    monkeypatch.setattr(server_config, "DB_PATH", str(tmp_path / "lucia.db"))
    monkeypatch.setattr(server_config.LLM, "MEMORY_ENABLE", True)
    monkeypatch.setattr(server_config.LLM, "MEMORY_BATCH_MAX_FAILURES", 3)
    extract._batch_failures.clear()
    db = DatabaseManager()
    db.insert_log("u", "a", "neutral")
    _raising(monkeypatch, _wrapped("Anthropic 오류(HTTP 529): overloaded", sdk.APIStatusError(529)))   # loc-ignore
    for _ in range(4):
        assert extract.run_pending_extraction(db, mw._llm_call) is False
    assert db.fetch_memory_state()["last_fact_log_id"] == 0
    assert extract._batch_failures == {}
    db.close()
