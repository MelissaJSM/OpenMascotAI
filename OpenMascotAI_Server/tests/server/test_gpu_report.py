"""gpu_report — monitoring op·/hb/state 공용 GPU 보고 조립(스펙 2026-09-09 서버 그래픽카드 §3-3)."""
from types import SimpleNamespace

from Core.hardware import gpu_roles as gr
from Core.server import gpu_report


def test_build_report_attaches_roles_and_auto():
    gpus = [{"gpu_id": 0, "gpu_name": "A", "gpu_used": 10, "gpu_total": 20, "gpu_load": 5},
            {"gpu_id": 1, "gpu_name": "B", "gpu_used": None, "gpu_total": 24, "gpu_load": None}]
    reqs = [(gr.ROLE_LLM, 0), (gr.ROLE_TTS, None)]
    rep = gpu_report.build_report(gpus, reqs)
    assert rep["auto_roles"] == ["TTS"]
    assert rep["gpus"][0]["gpu_roles"] == ["LLM"] and rep["gpus"][1]["gpu_roles"] == []
    assert rep["gpus"][0]["gpu_load"] == 5
    assert rep["gpus"][1]["gpu_load"] == -1 and rep["gpus"][1]["gpu_used"] == -1   # None → -1 (JsonUtility null=0 함정)
    assert gpus[1]["gpu_load"] is None                 # 입력은 그대로
    assert rep["gpus"][0]["gpu_name"] == "A"          # 기존 필드 유지(구 클라이언트 호환)
    assert gpus[0].get("gpu_roles") is None            # 입력 dict를 변형하지 않는다


def test_build_report_empty():
    assert gpu_report.build_report([], [(gr.ROLE_LLM, 0)]) == {"gpus": [], "auto_roles": []}


def test_gpu_report_uses_gpu_info_and_config(monkeypatch):
    monkeypatch.setattr(gpu_report, "get_all_vram_info",
                        lambda: [{"gpu_id": 0, "gpu_name": "A", "gpu_used": 1, "gpu_total": 2, "gpu_load": None}])
    monkeypatch.setattr(gpu_report, "server_config", SimpleNamespace(
        LLM=SimpleNamespace(GPU_INDEX="0"), TTS=SimpleNamespace(TTS_MODE=1, TTS_GPU_INDEX=-1),
        FILTER=SimpleNamespace(FILTER_USE_GPU=False, FILTER_GPU_INDEX=-1),
        ASR=SimpleNamespace(ASR_ENABLED=False, ASR_GPU_INDEX=-1)))
    rep = gpu_report.gpu_report()
    assert rep["gpus"][0]["gpu_roles"] == ["LLM", "TTS"]   # 1장 → 자동 TTS 확정
    assert rep["auto_roles"] == []
