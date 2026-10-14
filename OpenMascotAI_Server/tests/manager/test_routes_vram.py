"""POST /api/llm/vram-estimate(스펙 4차 §3-3) — 폼 config → GPU별 예상 VRAM.
GPU 목록은 관리 서버 GPU 루프 스냅샷(app.state.gpu_snapshot → ctx.latest_gpus)만 쓴다(gpu_info 단일 스레드
계약 — 라우트는 직접 열거하지 않는다). 추정 실패는 500이 아니라 notes에 쉬운 문장(UI가 줄을 지운다)·원문은 tech; 본문이 객체가
아니면 400. 스냅샷 갱신 규칙(app._update_gpu_snapshot: 조회 실패 틱은 이전 값 유지)도 여기서 본다."""
import pytest

import Core.hardware.gpu_info as gpu_info
import Core.manager.app as manager_app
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


def test_vram_estimate_empty_snapshot_means_no_gpu_without_enumeration(client, monkeypatch, tmp_path):
    """스냅샷이 비어도(GPU 0개) 직접 열거로 폴백하지 않는다 — gpu_info 단일 스레드 계약."""
    assert client.app.state.gpu_snapshot["list"] == []
    _no_enumerate(monkeypatch)
    r = client.post("/api/llm/vram-estimate", json=_local_body(tmp_path))
    assert r.status_code == 200 and r.json()["gpus"] == [] and r.json()["llm"] is not None


def test_update_gpu_snapshot_keeps_previous_on_failed_tick():
    """조회 실패 틱([] + 사유)은 이전 목록 유지, 사유 없는 []는 진짜 GPU 0개라 반영, 목록이 오면 교체."""
    snap = {"list": list(GPUS)}
    manager_app._update_gpu_snapshot(snap, [], "Vulkan 인스턴스 생성 실패")
    assert snap["list"] == GPUS
    manager_app._update_gpu_snapshot(snap, [], "")
    assert snap["list"] == []
    manager_app._update_gpu_snapshot(snap, [], None)
    assert snap["list"] == []
    new = [{"gpu_id": 1, "gpu_name": "B", "gpu_total": 8000}]
    manager_app._update_gpu_snapshot(snap, new, "")
    assert snap["list"] == new and snap["list"] is not new       # 복사본 보관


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
    assert any("대화 모델을 고르지 않았거나 그 파일이 없어" in n for n in data["notes"])
    assert not any("계산하지 못했습니다" in n for n in data["notes"]) and "tech" not in data       # 실패 note·원문 없음
    # notes_i18n은 notes와 같은 순서의 {tpl, args} — llm.js가 번역
    assert len(data["notes_i18n"]) == len(data["notes"])
    assert {"tpl": "대화 모델을 고르지 않았거나 그 파일이 없어 대화 모델 몫은 빼고 계산했습니다 — 대화 모델을 고르면 함께 계산합니다",
            "args": []} in data["notes_i18n"]


def test_vram_estimate_never_500(client, monkeypatch):
    """추정이 실패해도 500이 아니다 — 비고 줄(기본 화면)에는 쉬운 문장 하나, 예외 이름·메시지는 tech·tech_i18n('▸ 자세히' 자리)에만
    (스펙 2026-10-13 control-panel-ui §6-2)."""
    def boom(cfg, gpus):
        raise RuntimeError("vulkan down")
    monkeypatch.setattr(vram_estimate, "estimate_per_gpu", boom)     # 라우트 모듈이 참조하는 이름 기준
    r = client.post("/api/llm/vram-estimate", json={})
    assert r.status_code == 200
    data = r.json()
    assert data["gpus"] == [] and data["llm"] is None
    assert data["notes"] == ["그래픽카드 메모리 예상을 계산하지 못했습니다"]
    assert data["notes_i18n"] == [{"tpl": "그래픽카드 메모리 예상을 계산하지 못했습니다", "args": []}]
    assert not any("RuntimeError" in n or "vulkan down" in n for n in data["notes"])
    assert data["tech"] == "RuntimeError: vulkan down"
    assert data["tech_i18n"] == {"tpl": "{0}: {1}", "args": ["RuntimeError", "vulkan down"]}


@pytest.mark.parametrize("body", [[1, 2], "x", 3])
def test_vram_estimate_rejects_non_object_body(client, body):
    assert client.post("/api/llm/vram-estimate", json=body).status_code == 400


def test_vram_estimate_rejects_malformed_json(client):
    r = client.post("/api/llm/vram-estimate", content=b"{not json", headers={"content-type": "application/json"})
    assert r.status_code == 400
