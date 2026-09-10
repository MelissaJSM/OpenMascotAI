"""POST /api/llm/vram-estimate(스펙 4차 §3-3) — 폼 config → GPU별 예상 VRAM.
GPU 목록은 관리 서버 GPU 루프 스냅샷(app.state.gpu_snapshot → ctx.latest_gpus)을 쓰고, 비어 있을 때만
gpu_info.get_all_vram_info()로 폴백한다(gpu_info 단일 스레드 계약). 추정 실패는 500이 아니라 notes에 사유
(UI가 줄을 지운다); 본문이 객체가 아니면 400."""
import pytest

import Core.hardware.gpu_info as gpu_info
from Core.hardware import vram_estimate
# tests/에 __init__.py가 없어 pytest가 tests/를 sys.path에 넣는다(.test_manager_app 상대 import와 같은 관례).
# `tests.hardware…`는 venv site-packages의 `tests` 패키지에 가려져 못 쓴다.
from hardware.gguf_fixture import _meta, write_gguf
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

GPUS = [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 12000}]


@pytest.fixture
def client(tmp_path, monkeypatch):
    return make_client(tmp_path, monkeypatch)       # make_client가 get_all_vram_info를 lambda: []로 막는다


def _no_enumerate(monkeypatch):
    def boom():
        raise AssertionError("스냅샷이 있으면 직접 열거하지 않는다")
    monkeypatch.setattr(gpu_info, "get_all_vram_info", boom)


def _local_body(tmp_path):
    write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=1024)
    return {"LLM_PROVIDER_MODE": "local", "LOCATION": str(tmp_path), "LOCATION_MODEL": "m.gguf", "CONTEXT": 2048,
            "GPU_INDEX": "0", "TTS_MODE": 1, "TTS_GPU_INDEX": 0}


def test_vram_estimate_returns_per_gpu_shape_from_snapshot(client, monkeypatch, tmp_path):
    client.app.state.gpu_snapshot["list"] = list(GPUS)
    _no_enumerate(monkeypatch)
    r = client.post("/api/llm/vram-estimate", json=_local_body(tmp_path))
    assert r.status_code == 200
    data = r.json()
    assert data["gpus"][0]["gpu_id"] == 0 and data["gpus"][0]["gpu_name"] == "A"
    assert data["gpus"][0]["items"]["tts"] == vram_estimate.TTS_GPU_MB
    assert data["llm"]["kv"] is not None and data["gpus"][0]["level"] in ("ok", "warn", "over")
    assert isinstance(data["notes"], list)


def test_vram_estimate_falls_back_to_enumeration_when_snapshot_empty(client, monkeypatch, tmp_path):
    assert client.app.state.gpu_snapshot["list"] == []
    calls = []
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: calls.append(1) or list(GPUS))
    r = client.post("/api/llm/vram-estimate", json=_local_body(tmp_path))
    assert r.status_code == 200 and len(calls) == 1
    assert r.json()["gpus"][0]["gpu_id"] == 0 and r.json()["gpus"][0]["items"]["tts"] == vram_estimate.TTS_GPU_MB


def test_vram_estimate_api_mode_has_no_llm(client, monkeypatch):
    client.app.state.gpu_snapshot["list"] = list(GPUS)
    _no_enumerate(monkeypatch)
    r = client.post("/api/llm/vram-estimate", json={"LLM_PROVIDER_MODE": "api", "TTS_MODE": 2})
    assert r.status_code == 200
    assert r.json()["llm"] is None and r.json()["gpus"][0]["total_mb"] == 0


def test_vram_estimate_empty_body_is_ok_with_model_note(client, monkeypatch):
    """{}는 정상 경로 — 로컬 모드 기본값에 모델 미지정 note, 실패 note 없음."""
    client.app.state.gpu_snapshot["list"] = list(GPUS)
    _no_enumerate(monkeypatch)
    r = client.post("/api/llm/vram-estimate", json={})
    assert r.status_code == 200
    data = r.json()
    assert data["llm"] is None and data["gpus"][0]["gpu_id"] == 0
    assert any("LLM 모델 미지정" in n for n in data["notes"]) and not any("추정 실패" in n for n in data["notes"])


def test_vram_estimate_never_500(client, monkeypatch):
    def boom():
        raise RuntimeError("vulkan down")
    monkeypatch.setattr(gpu_info, "get_all_vram_info", boom)        # 스냅샷 비어 폴백 → 예외
    r = client.post("/api/llm/vram-estimate", json={})
    assert r.status_code == 200
    data = r.json()
    assert data["gpus"] == [] and data["llm"] is None
    assert any("추정 실패" in n and "vulkan down" in n for n in data["notes"])


@pytest.mark.parametrize("body", [[1, 2], "x", 3])
def test_vram_estimate_rejects_non_object_body(client, body):
    assert client.post("/api/llm/vram-estimate", json=body).status_code == 400


def test_vram_estimate_rejects_malformed_json(client):
    r = client.post("/api/llm/vram-estimate", content=b"{not json", headers={"content-type": "application/json"})
    assert r.status_code == 400
