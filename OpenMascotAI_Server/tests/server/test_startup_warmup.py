# Core/server/app.py 기동 워밍업 순서 커버.
# TTS 워밍업(콜드 첫 합성 5~11s 실측, 2026-09-09)은 준비 판정(SERVER_IS_READY)을
# 붙잡지 않고 백그라운드 스레드에서 이어진다 — 기동 체감을 줄이면서 첫 소리
# 지연 흡수는 유지한다.
import asyncio
import threading

import pytest

import Core.runtime.server_config as server_config
import Core.server.app as app_mod


@pytest.fixture(autouse=True)
def _quiet_core_warmup(monkeypatch):
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", False)
    monkeypatch.setattr(app_mod, "TTS_WARMUP_THREAD", None)
    monkeypatch.setattr(app_mod, "PREFIX_WARMUP_THREAD", None)

    async def _ready(timeout=120):
        return True

    monkeypatch.setattr(app_mod, "wait_for_services", _ready)
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: None)
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda _t: "neutral")
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: None)
    monkeypatch.setattr(app_mod.prefix_warmup, "run", lambda stop=None: [])   # 실제 LLM에 붙지 않게
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)


def test_prefix_warmup_runs_in_background_after_ready(monkeypatch):
    """보고서 P2: 준비 완료 뒤 백그라운드에서 실제 첫 턴의 프롬프트 앞부분을 데운다 — 준비 판정은 기다리지 않는다."""
    release = threading.Event()
    calls = []

    def _slow_prefix(stop=None):
        calls.append(app_mod.SERVER_IS_READY)
        assert release.wait(timeout=5)
        return ["chat"]

    monkeypatch.setattr(app_mod.prefix_warmup, "run", _slow_prefix)
    monkeypatch.setattr(app_mod, "text_to_speech", lambda *a: b"WAV")
    asyncio.run(app_mod.run_startup_warmup())
    t = app_mod.PREFIX_WARMUP_THREAD
    assert app_mod.SERVER_IS_READY is True and t is not None and t.is_alive()
    release.set()
    t.join(timeout=5)
    _join_tts_thread()
    assert calls == [True]                    # 준비 완료로 올린 뒤에 시작했다


def test_prefix_warmup_not_started_when_core_warmup_fails(monkeypatch):
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: (_ for _ in ()).throw(RuntimeError("llm")))
    calls = []
    monkeypatch.setattr(app_mod.prefix_warmup, "run", lambda stop=None: calls.append(1) or [])
    monkeypatch.setattr(app_mod, "text_to_speech", lambda *a: b"WAV")
    asyncio.run(app_mod.run_startup_warmup())
    assert app_mod.PREFIX_WARMUP_THREAD is None and calls == []


def test_prefix_warmup_errors_never_escape_the_thread(monkeypatch, caplog):
    def _boom(stop=None):
        raise RuntimeError("registry broken")

    monkeypatch.setattr(app_mod.prefix_warmup, "run", _boom)
    monkeypatch.setattr(app_mod, "text_to_speech", lambda *a: b"WAV")
    with caplog.at_level("WARNING", logger="server.app"):
        asyncio.run(app_mod.run_startup_warmup())
        app_mod.PREFIX_WARMUP_THREAD.join(timeout=5)
        _join_tts_thread()
    assert any("프리픽스 워밍업" in r.getMessage() for r in caplog.records)


def _join_tts_thread():
    t = app_mod.TTS_WARMUP_THREAD
    if t is not None:
        t.join(timeout=5)
        assert not t.is_alive()


def test_ready_does_not_wait_for_tts_warmup(monkeypatch):
    release = threading.Event()
    calls = []

    def _slow_tts(text, emotion):
        calls.append((text, emotion))
        assert release.wait(timeout=5)
        return b"WAV"                       # 성공 — tts_client는 WAV 바이트를, 실패면 None을 돌려준다

    monkeypatch.setattr(app_mod, "text_to_speech", _slow_tts)

    asyncio.run(app_mod.run_startup_warmup())

    # TTS가 아직 끝나지 않았는데도 준비 완료여야 한다
    assert app_mod.SERVER_IS_READY is True
    assert app_mod.TTS_WARMUP_THREAD is not None and app_mod.TTS_WARMUP_THREAD.is_alive()
    release.set()
    _join_tts_thread()
    # neutral 뒤 나머지 감정 참조 음성도 한 번씩 데운다(보고서 P8) — TTS 서버가 참조를 경로별로 캐시한다
    assert calls == [("아", "Neutral"), ("아", "happy"), ("아", "sad"), ("아", "angry"), ("아", "surprise")]


def test_emotion_warmup_stops_when_a_chat_arrives(monkeypatch):
    """감정 워밍업은 합성 사이마다 채팅 활동을 본다 — 대화가 오면 남은 합성을 그만둔다(합성이 tts_lock을 쥐는 동안
    그 대화가 기다리므로)."""
    from Core.server import turn_activity
    calls = []

    def _tts(text, emotion):
        calls.append(emotion)
        if emotion == "happy":
            turn_activity.begin()           # happy를 합성하는 사이 사용자 chat이 큐에 들어왔다
        return b"WAV"

    monkeypatch.setattr(app_mod, "text_to_speech", _tts)
    asyncio.run(app_mod.run_startup_warmup())
    _join_tts_thread()
    assert calls == ["Neutral", "happy"]


@pytest.mark.parametrize("failure", ["none", "raise"])
def test_emotion_warmup_not_started_when_neutral_warmup_fails(monkeypatch, caplog, failure):
    """neutral부터 실패하면(TTS 서버 이상) 감정 워밍업을 시작하지 않는다 — 실패 경고만 남고 완료 로그는 없다.
    tts_client는 연결·HTTP 실패 때 예외 대신 None을 돌려준다(그게 실제 실패 모양), 예외도 같이 막는다."""
    calls = []

    def _down(text, emotion):
        calls.append(emotion)
        if failure == "raise":
            raise RuntimeError("tts down")
        return None

    monkeypatch.setattr(app_mod, "text_to_speech", _down)
    with caplog.at_level("INFO", logger="server.app"):
        asyncio.run(app_mod.run_startup_warmup())
        _join_tts_thread()
    msgs = [r.getMessage() for r in caplog.records]
    assert calls == ["Neutral"]
    assert any("TTS 워밍업 실패" in m for m in msgs)
    assert not any("완료" in m for m in msgs)


def test_emotion_warmup_stops_at_a_failed_emotion_without_completion_log(monkeypatch, caplog):
    """두 번째 감정(sad) 합성이 실패(None)하면 거기서 멈추고 '감정 워밍업 완료'를 찍지 않는다."""
    calls = []

    def _tts(text, emotion):
        calls.append(emotion)
        return None if emotion == "sad" else b"WAV"

    monkeypatch.setattr(app_mod, "text_to_speech", _tts)
    with caplog.at_level("INFO", logger="server.app"):
        asyncio.run(app_mod.run_startup_warmup())
        _join_tts_thread()
    msgs = [r.getMessage() for r in caplog.records]
    assert calls == ["Neutral", "happy", "sad"]
    assert any("TTS 감정 워밍업 실패(sad)" in m for m in msgs)
    assert not any("감정 워밍업 완료" in m for m in msgs)


def test_tts_warmup_skipped_when_tts_disabled(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    called = []
    monkeypatch.setattr(app_mod, "text_to_speech", lambda *a: called.append(a))

    asyncio.run(app_mod.run_startup_warmup())

    assert app_mod.SERVER_IS_READY is True
    assert app_mod.TTS_WARMUP_THREAD is None
    assert called == []


def test_tts_warmup_failure_is_swallowed(monkeypatch, caplog):
    def _down(text, emotion):
        return None                         # tts_client는 연결·HTTP 실패 때 예외 대신 None을 돌려준다

    monkeypatch.setattr(app_mod, "text_to_speech", _down)

    with caplog.at_level("WARNING", logger="server.app"):
        asyncio.run(app_mod.run_startup_warmup())
        _join_tts_thread()

    assert app_mod.SERVER_IS_READY is True
    assert any("TTS 워밍업" in r.getMessage() for r in caplog.records)


def test_ready_even_if_core_warmup_fails(monkeypatch):
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: (_ for _ in ()).throw(RuntimeError("llm")))
    called = []
    monkeypatch.setattr(app_mod, "text_to_speech", lambda *a: called.append(a))

    asyncio.run(app_mod.run_startup_warmup())
    _join_tts_thread()

    # 기존 동작 유지: 코어 워밍업 실패도 경고로 삼키고 준비 완료로 간다
    assert app_mod.SERVER_IS_READY is True
    # 코어가 깨졌으면 TTS 워밍업은 시도하지 않는다(서비스 미기동 가능성)
    assert called == []
