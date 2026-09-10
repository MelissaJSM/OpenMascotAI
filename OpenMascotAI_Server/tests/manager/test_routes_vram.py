"""POST /api/llm/vram-estimate(스펙 4차 §3-3) — 폼 config → GPU별 예상 VRAM. GPU 목록은 vram_routes._gpu_list를
바꿔 끼운다. 추정 실패는 500이 아니라 notes에 사유(UI가 줄을 지운다); 본문이 객체가 아니면 400."""
import pytest

from Core.manager.routes import vram as vram_routes
# tests/에 __init__.py가 없어 pytest가 tests/를 sys.path에 넣는다(.test_manager_app 상대 import와 같은 관례).
# `tests.hardware…`는 venv site-packages의 `tests` 패키지에 가려져 못 쓴다.
from hardware.gguf_fixture import _meta, write_gguf
from .test_manager_app import make_client, restore_server_config_globals, reset_manager_loggers  # noqa: F401

GPUS = [{"gpu_id": 0, "gpu_name": "A", "gpu_total": 12000}]


@pytest.fixture
def client(tmp_path, monkeypatch):
    return make_client(tmp_path, monkeypatch)


def test_vram_estimate_returns_per_gpu_shape(client, monkeypatch, tmp_path):
    write_gguf(tmp_path / "m.gguf", _meta(), pad_bytes=1024)
    monkeypatch.setattr(vram_routes, "_gpu_list", lambda: GPUS)
    body = {"LLM_PROVIDER_MODE": "local", "LOCATION": str(tmp_path), "LOCATION_MODEL": "m.gguf", "CONTEXT": 2048,
            "GPU_INDEX": "0", "TTS_MODE": 1, "TTS_GPU_INDEX": 0}
    r = client.post("/api/llm/vram-estimate", json=body)
    assert r.status_code == 200
    data = r.json()
    assert data["gpus"][0]["gpu_id"] == 0 and data["gpus"][0]["gpu_name"] == "A"
    assert data["gpus"][0]["items"]["tts"] == vram_routes.vram_estimate.TTS_GPU_MB
    assert data["llm"]["kv"] is not None and data["gpus"][0]["level"] in ("ok", "warn", "over")
    assert isinstance(data["notes"], list)


def test_vram_estimate_api_mode_has_no_llm(client, monkeypatch):
    monkeypatch.setattr(vram_routes, "_gpu_list", lambda: GPUS)
    r = client.post("/api/llm/vram-estimate", json={"LLM_PROVIDER_MODE": "api", "TTS_MODE": 2})
    assert r.status_code == 200
    assert r.json()["llm"] is None and r.json()["gpus"][0]["total_mb"] == 0


def test_vram_estimate_never_500(client, monkeypatch):
    def boom():
        raise RuntimeError("vulkan down")
    monkeypatch.setattr(vram_routes, "_gpu_list", boom)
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
