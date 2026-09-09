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

    async def _ready(timeout=120):
        return True

    monkeypatch.setattr(app_mod, "wait_for_services", _ready)
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: None)
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda _t: "neutral")
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: None)
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)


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
        return None

    monkeypatch.setattr(app_mod, "text_to_speech", _slow_tts)

    asyncio.run(app_mod.run_startup_warmup())

    # TTS가 아직 끝나지 않았는데도 준비 완료여야 한다
    assert app_mod.SERVER_IS_READY is True
    assert app_mod.TTS_WARMUP_THREAD is not None and app_mod.TTS_WARMUP_THREAD.is_alive()
    release.set()
    _join_tts_thread()
    assert calls == [("아", "Neutral")]


def test_tts_warmup_skipped_when_tts_disabled(monkeypatch):
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    called = []
    monkeypatch.setattr(app_mod, "text_to_speech", lambda *a: called.append(a))

    asyncio.run(app_mod.run_startup_warmup())

    assert app_mod.SERVER_IS_READY is True
    assert app_mod.TTS_WARMUP_THREAD is None
    assert called == []


def test_tts_warmup_failure_is_swallowed(monkeypatch, caplog):
    def _boom(text, emotion):
        raise RuntimeError("tts down")

    monkeypatch.setattr(app_mod, "text_to_speech", _boom)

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
