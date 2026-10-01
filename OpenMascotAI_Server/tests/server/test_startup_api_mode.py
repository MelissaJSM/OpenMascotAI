"""API 모드 기동(스펙 §6) — WS 게이트는 health를 기다리지 않고, 워밍업·토크나이저 로드를 생략한다."""
import asyncio

import pytest
from fastapi.testclient import TestClient

import Core.runtime.server_config as server_config
import Core.server.app as app_mod
from Core.llm.providers import registry


@pytest.fixture(autouse=True)
def _restore():
    snap = server_config.snapshot()
    registry.reset()
    yield
    server_config._apply(snap)
    registry.reset()


def test_check_llm_ready_true_in_api_mode_even_when_unauthorized(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    registry.reset()
    monkeypatch.setattr(app_mod, "check_llm_backend_status", lambda: {"status": "unauthorized"})
    assert asyncio.run(app_mod.check_llm_ready()) is True


def test_check_llm_ready_still_gates_local_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "local"})
    registry.reset()
    monkeypatch.setattr(app_mod, "check_llm_backend_status", lambda: {"status": "loading"})
    assert asyncio.run(app_mod.check_llm_ready()) is False


def test_warmup_core_skips_tokenizer_and_llm_in_api_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: calls.append("tok"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: calls.append("emo"))
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: calls.append("llm"))
    app_mod._warmup_core()
    assert calls == ["emo"]


def test_warmup_core_full_in_local_mode(monkeypatch):
    server_config._apply({"LLM_PROVIDER_MODE": "local"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_tokenizer", lambda: calls.append("tok"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: calls.append("emo"))
    monkeypatch.setattr(app_mod, "warmup_llm", lambda: calls.append("llm"))
    app_mod._warmup_core()
    assert calls == ["tok", "emo", "llm"]


# ── /hb/state — 실제 HTTP 경로(TestClient)로 gpu=1 유무에 따른 필드 노출 확인 ──────
# TestClient(app)를 `with` 없이 쓰면 lifespan이 실행되지 않는다(test_asr_endpoint.py와 동일 근거) —
# SERVER_IS_READY는 monkeypatch로 직접 세운다.

def test_hb_state_http_gpu_param_controls_extra_fields(monkeypatch):
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local"})
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", True)
    monkeypatch.setattr(app_mod, "gpu_report", lambda: {"gpus": [{"gpu_id": 0}], "auto_roles": []})
    client = TestClient(app_mod.app)

    body = client.get("/hb/state").json()
    assert "gpus" not in body and "auto_roles" not in body

    body_gpu = client.get("/hb/state?gpu=1").json()
    assert body_gpu["gpus"] == [{"gpu_id": 0}] and body_gpu["auto_roles"] == []


# ── 3차: /hb/state 관찰 가드 상태 + lifespan 원장 flush 스레드 ──────────────────

@pytest.mark.parametrize("mode", ["api", "local"])
def test_hb_state_carries_observe_guard_snapshot_only_in_api_mode(monkeypatch, mode):
    """/hb/state는 API 모드에서만 관찰 가드 snapshot()을 observe_guard로 싣는다(관리 서버 /api/usage가 전달, 스펙 3차 §2-2).
    로컬 모드는 null — 원장(DB)도 읽지 않는다."""
    import json
    from Core.observe.guard import ObserveApiGuard
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": mode, "API_MODEL": "m",
                          "OBSERVE_API_CALLS_PER_HOUR": 7, "API_DAILY_TOKEN_BUDGET": 100})
    reads = []
    guard = ObserveApiGuard(today_tokens=lambda: reads.append(1) or 42)
    guard.note_call()
    monkeypatch.setattr(app_mod.observe_handler, "API_GUARD", guard)
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", True)
    monkeypatch.setattr(app_mod, "gpu_report", lambda: {})
    body = json.loads(asyncio.run(app_mod.hb_state()).body)
    assert body["ok"] is True
    if mode == "api":
        assert body["observe_guard"] == {"paused": False, "reason": "", "calls_last_hour": 1, "limit_per_hour": 7,
                                         "budget": 100, "used_today": 42}
    else:
        assert body["observe_guard"] is None and reads == []


def test_hb_state_reads_guard_snapshot_off_the_event_loop(monkeypatch):
    """관찰 가드 snapshot()은 캐시 미스 때 원장 DB(sqlite, 타임아웃 5초)를 연다 — 이벤트 루프가 아니라 스레드에서(보고서 A1 #14)."""
    import json
    import threading
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "api", "API_MODEL": "m"})
    on_loop_thread = []

    class Guard:
        def snapshot(self):
            on_loop_thread.append(threading.current_thread() is threading.main_thread())
            return {"paused": False}

    monkeypatch.setattr(app_mod.observe_handler, "API_GUARD", Guard())
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", True)
    body = json.loads(asyncio.run(app_mod.hb_state()).body)
    assert body["observe_guard"] == {"paused": False}
    assert on_loop_thread == [False]


def test_warmup_core_preloads_the_provider_sdk_in_api_mode(monkeypatch):
    """API 모드 기동 워밍업은 활성 프로바이더의 SDK를 미리 import한다 — 첫 채팅에 1.3~2.1초가 얹히지 않게(보고서 A1 #14)."""
    from Core.llm.providers.anthropic_native import AnthropicProvider
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-sonnet-5"})
    registry.reset()
    calls = []
    monkeypatch.setattr(AnthropicProvider, "preload_sdk", lambda self: calls.append("sdk"))
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: None)
    app_mod._warmup_core()
    assert calls == ["sdk"]


def test_warmup_core_survives_sdk_preload_failure(monkeypatch):
    from Core.llm.providers.anthropic_native import AnthropicProvider
    server_config._apply({"LLM_PROVIDER_MODE": "api", "API_PRESET": "anthropic", "API_MODEL": "claude-sonnet-5"})
    registry.reset()

    def boom(self):
        raise ImportError("no anthropic")

    monkeypatch.setattr(AnthropicProvider, "preload_sdk", boom)
    monkeypatch.setattr(app_mod, "analyze_emotion", lambda t: None)
    app_mod._warmup_core()          # 예외가 밖으로 새지 않는다(첫 채팅에서 지연 import로 다시 시도된다)


def test_hb_state_gpu_report_only_when_requested(monkeypatch):
    """/hb/state는 아무도 안 읽는 GPU 필드를 매초 계산하지 않는다 — ?gpu=1일 때만, 스레드에서.
    (소비자: 관리 서버 /api/usage는 observe_guard만 읽고, GPU 카드는 monitoring op을 따로 쓴다)"""
    import json
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local"})
    monkeypatch.setattr(app_mod, "SERVER_IS_READY", True)
    calls = []

    def fake_gpu_report():
        calls.append(1)
        return {"gpus": [{"gpu_id": 0}], "auto_roles": []}

    monkeypatch.setattr(app_mod, "gpu_report", fake_gpu_report)

    body_default = json.loads(asyncio.run(app_mod.hb_state()).body)
    assert "gpus" not in body_default and "auto_roles" not in body_default
    assert calls == []

    body_gpu = json.loads(asyncio.run(app_mod.hb_state(gpu=1)).body)
    assert body_gpu["gpus"] == [{"gpu_id": 0}] and body_gpu["auto_roles"] == []
    assert calls == [1]


@pytest.mark.parametrize("mode, expect_start", [("api", True), ("local", False)])
def test_lifespan_starts_ledger_flush_only_in_api_mode(monkeypatch, mode, expect_start):
    """기동 시 원장 flush 스레드는 API 모드에서만 띄우고, 종료 시엔 항상 stop(마지막 flush)을 부른다."""
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": mode, "API_MODEL": "m"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod.usage_ledger, "start_background_flush", lambda: calls.append("start"))
    monkeypatch.setattr(app_mod.usage_ledger, "stop_background_flush", lambda: calls.append("stop"))
    monkeypatch.setattr(app_mod, "init_server_settings", lambda: None)
    monkeypatch.setattr(app_mod, "cleanup_audio_files", lambda *_: None)
    monkeypatch.setattr(app_mod, "start_file_server", lambda: None)

    async def idle():
        await asyncio.sleep(3600)
    monkeypatch.setattr(app_mod, "run_startup_warmup", idle)
    monkeypatch.setattr(app_mod, "heartbeat_loop", idle)
    monkeypatch.setattr(app_mod, "audio_cleanup_loop", idle)

    async def run():
        async with app_mod.lifespan(app_mod.app):
            pass
    asyncio.run(run())
    assert calls == (["start", "stop"] if expect_start else ["stop"])


def test_lifespan_cleans_up_temp_images_at_startup(monkeypatch):
    """기동 시 지난 세션에서 남은 temp_images를 cleanup_audio_files(0)과 나란히 전체 정리한다."""
    server_config._apply({**server_config.snapshot(), "LLM_PROVIDER_MODE": "local"})
    registry.reset()
    calls = []
    monkeypatch.setattr(app_mod, "init_server_settings", lambda: None)
    monkeypatch.setattr(app_mod, "cleanup_audio_files", lambda age: calls.append(("audio", age)))
    monkeypatch.setattr(app_mod, "cleanup_temp_images_dir", lambda age: calls.append(("temp_images", age)))
    monkeypatch.setattr(app_mod, "start_file_server", lambda: None)

    async def idle():
        await asyncio.sleep(3600)
    monkeypatch.setattr(app_mod, "run_startup_warmup", idle)
    monkeypatch.setattr(app_mod, "heartbeat_loop", idle)
    monkeypatch.setattr(app_mod, "audio_cleanup_loop", idle)

    async def run():
        async with app_mod.lifespan(app_mod.app):
            pass
    asyncio.run(run())
    assert calls == [("audio", 0), ("temp_images", 0)]
