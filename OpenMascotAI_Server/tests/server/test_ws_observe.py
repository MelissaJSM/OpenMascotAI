import asyncio
import json
import os
import subprocess
import sys
from collections import deque
from types import SimpleNamespace

import pytest
from PIL import Image

import Core.server.audio_store as audio_store
import Core.server.handlers as handlers
import Core.runtime.server_config as server_config
from Core.server.frame_gate import compute_dhash


class FakeWebSocket:
    def __init__(self):
        self.sent = []
        self.url = SimpleNamespace(hostname="localhost")

    async def send_json(self, obj):
        self.sent.append(obj)


def _fresh_state(**overrides):
    state = {
        "memo": "",
        "last_hash": None,
        "recent_utterances": deque(maxlen=5),
        "is_processing": False,
    }
    state.update(overrides)
    return state


@pytest.fixture
def observe_env(tmp_path, monkeypatch):
    monkeypatch.setattr(handlers.observe, "TEMP_IMAGE_PATH", str(tmp_path))
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 0)
    monkeypatch.setattr(handlers.observe, "analyze_emotion", lambda text: "Neutral")
    monkeypatch.setattr(server_config.LLM, "OBSERVE_HASH_THRESHOLD", 10, raising=False)
    handlers.client_states.clear()

    img_path = tmp_path / "frame.jpg"
    Image.new("RGB", (320, 200), (255, 255, 255)).save(img_path, "JPEG")
    yield SimpleNamespace(image_id="frame.jpg", image_path=str(img_path))
    handlers.client_states.clear()


def test_static_frame_dropped_without_llm_call(observe_env, monkeypatch):
    """직전 처리 프레임과 dHash가 같으면 LLM을 부르지 않고 조용히 폐기 + 파일 삭제."""
    called = []
    monkeypatch.setattr(handlers.observe, "generate_llm_response",
                        lambda **kw: called.append(kw) or "{}")
    handlers.client_states["c1"] = _fresh_state(
        memo="기존 메모",
        last_hash=compute_dhash(observe_env.image_path),
    )

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert called == []
    assert ws.sent == []
    assert not os.path.exists(observe_env.image_path)
    assert handlers.client_states["c1"]["memo"] == "기존 메모"


def test_speak_true_sends_result_and_updates_state(observe_env, monkeypatch):
    def fake_llm(**kwargs):
        return json.dumps({
            "observation": "유저가 에디터에서 코드를 보고 있음",
            "speak": True,
            "utterance": "오, 그 코드 재밌어 보여요!",
        })

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = handlers.client_states["c1"]
    assert state["memo"] == "유저가 에디터에서 코드를 보고 있음"
    assert list(state["recent_utterances"]) == ["오, 그 코드 재밌어 보여요!"]
    assert state["last_hash"] is not None
    assert state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)

    assert len(ws.sent) == 1
    res = ws.sent[0]
    assert res["op"] == "observe_result"
    assert res["should_speak"] is True
    assert res["llm_response"] == "오, 그 코드 재밌어 보여요!"
    assert res["emotion"] == "Neutral"


def test_speak_false_updates_memo_but_not_utterances(observe_env, monkeypatch):
    def fake_llm(**kwargs):
        return json.dumps({"observation": "같은 화면 계속", "speak": False, "utterance": ""})

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = handlers.client_states["c1"]
    assert state["memo"] == "같은 화면 계속"
    assert list(state["recent_utterances"]) == []
    assert ws.sent[0]["should_speak"] is False
    assert ws.sent[0]["llm_response"] is None


def test_recent_utterances_fed_back_as_assistant_history(observe_env, monkeypatch):
    """최근 발화가 assistant 턴으로 LLM 호출에 들어가야 한다 (반복 회피 맥락)."""
    captured = {}

    def fake_llm(**kwargs):
        captured.update(kwargs)
        return json.dumps({"observation": "x", "speak": False})

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)
    handlers.client_states["c1"] = _fresh_state(
        recent_utterances=deque(["예전에 한 말"], maxlen=5),
    )

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert captured["recent_conversation"] == [{"role": "assistant", "content": "예전에 한 말"}]
    assert captured["inputType"] == handlers.observe.InputTypeValue.OBSERVE
    assert captured["image_paths"] == [observe_env.image_path]


def test_invalid_json_ignores_tick_and_keeps_state(observe_env, monkeypatch):
    """grammar 강제로 사실상 발생 불가지만, 파싱 실패 시 상태 불변 + 무응답 + 파일 삭제."""
    monkeypatch.setattr(handlers.observe, "generate_llm_response", lambda **kw: "JSON 아님")

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = handlers.client_states["c1"]
    assert ws.sent == []
    assert state["memo"] == ""
    assert state["last_hash"] is None
    assert state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)


def test_busy_state_drops_frame_and_deletes_file(observe_env, monkeypatch):
    called = []
    monkeypatch.setattr(handlers.observe, "generate_llm_response",
                        lambda **kw: called.append(kw) or "{}")
    handlers.client_states["c1"] = _fresh_state(is_processing=True)

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    assert called == []
    assert ws.sent == []
    assert not os.path.exists(observe_env.image_path)
    # 진행 중 플래그는 원래 작업 소유이므로 건드리지 않는다
    assert handlers.client_states["c1"]["is_processing"] is True


def test_llm_timeout_leaves_state_untouched(observe_env, monkeypatch):
    """LLM 타임아웃 시 틱 무시: 상태 불변 + 무응답 + 파일 삭제."""
    async def fake_wait_for(awaitable, timeout):
        awaitable.close()  # 시작 전 코루틴 정리 (RuntimeWarning 방지)
        raise asyncio.TimeoutError()

    monkeypatch.setattr(handlers.observe.asyncio, "wait_for", fake_wait_for)

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    state = handlers.client_states["c1"]
    assert ws.sent == []
    assert state["memo"] == ""
    assert state["last_hash"] is None
    assert state["is_processing"] is False
    assert not os.path.exists(observe_env.image_path)


def test_tts_enabled_writes_audio_and_url(observe_env, monkeypatch, tmp_path):
    """TTS 활성 시 wav 저장 + audio_url 생성 경로 검증."""
    monkeypatch.setattr(server_config.TTS, "TTS_MODE", 1)
    monkeypatch.setattr(handlers.observe, "text_to_speech", lambda text, emo: b"RIFFfake")
    audio_dir = tmp_path / "audio"
    audio_dir.mkdir()
    monkeypatch.setattr(audio_store, "AUDIO_SAVE_PATH", str(audio_dir))

    def fake_llm(**kwargs):
        return json.dumps({"observation": "x", "speak": True, "utterance": "안녕!"})

    monkeypatch.setattr(handlers.observe, "generate_llm_response", fake_llm)

    ws = FakeWebSocket()
    asyncio.run(handlers.handle_observe(ws, "c1", {"image_id": observe_env.image_id}))

    res = ws.sent[0]
    assert res["should_speak"] is True
    assert res["audio_filename"] is not None
    assert res["audio_filename"] in res["audio_url"]
    saved = audio_dir / res["audio_filename"]
    assert saved.exists() and saved.read_bytes() == b"RIFFfake"


def test_server_app_imports_like_production():
    """운영 기동(uvicorn Core.server.app:app, cwd=프로젝트 루트)과 동일한 방식으로 import돼야 한다."""
    project_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    env = {k: v for k, v in os.environ.items() if k != "PYTHONPATH"}
    result = subprocess.run(
        [sys.executable, "-c", "import Core.server.app"],
        cwd=project_root,
        env=env,
        capture_output=True,
        text=True,
        timeout=180,
    )
    assert result.returncode == 0, f"운영 방식 import 실패:\n{result.stderr[-2000:]}"
