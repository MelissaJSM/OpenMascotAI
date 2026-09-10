"""gpu_roles — 설정값으로 GPU별 용도 태그를 계산하는 순수 모듈(스펙 2026-09-09 서버 그래픽카드 §3-2)."""
from types import SimpleNamespace

from Core.hardware import gpu_roles as gr


def _cfg(**over):
    base = dict(llm_csv="0", tts_mode=1, tts_idx=-1, filter_gpu=True, filter_idx=-1,
                asr_on=True, asr_idx=-1)
    base.update(over)
    return base


def test_role_requests_all_enabled_auto():
    reqs = gr.role_requests(**_cfg())
    assert reqs == [(gr.ROLE_LLM, 0), (gr.ROLE_TTS, None), (gr.ROLE_EMOTION, None), (gr.ROLE_ASR, None)]


def test_role_requests_skips_disabled_features():
    reqs = gr.role_requests(**_cfg(tts_mode=0, filter_gpu=False, asr_on=False))
    assert reqs == [(gr.ROLE_LLM, 0)]
    assert gr.role_requests(**_cfg(tts_mode=2))[1:] == [(gr.ROLE_EMOTION, None), (gr.ROLE_ASR, None)]


def test_role_requests_llm_csv_order_dedup_and_garbage():
    reqs = gr.role_requests(**_cfg(llm_csv="1, 0,1,x,,3", tts_mode=0, filter_gpu=False, asr_on=False))
    assert reqs == [(gr.ROLE_LLM, 1), (gr.ROLE_LLM, 0), (gr.ROLE_LLM, 3)]


def test_role_requests_explicit_indices():
    reqs = gr.role_requests(**_cfg(tts_idx=1, filter_idx=0, asr_idx=2))
    assert reqs == [(gr.ROLE_LLM, 0), (gr.ROLE_TTS, 1), (gr.ROLE_EMOTION, 0), (gr.ROLE_ASR, 2)]


def test_assign_roles_single_gpu_resolves_auto():
    by_gpu, auto = gr.assign_roles(
        [(gr.ROLE_LLM, 0), (gr.ROLE_TTS, None), (gr.ROLE_ASR, None)], [0])
    assert by_gpu == {0: ["LLM", "TTS", "ASR"]}
    assert auto == []


def test_assign_roles_multi_gpu_keeps_auto_separate_and_drops_missing():
    by_gpu, auto = gr.assign_roles(
        [(gr.ROLE_LLM, 0), (gr.ROLE_LLM, 1), (gr.ROLE_TTS, None), (gr.ROLE_EMOTION, 7), (gr.ROLE_ASR, None)],
        [0, 1])
    assert by_gpu == {0: ["LLM"], 1: ["LLM"]}
    assert auto == ["TTS", "ASR"]


def test_assign_roles_order_fixed_and_unique():
    by_gpu, _ = gr.assign_roles(
        [(gr.ROLE_ASR, 0), (gr.ROLE_LLM, 0), (gr.ROLE_LLM, 0), (gr.ROLE_TTS, 0)], [0, 1])
    assert by_gpu == {0: ["LLM", "TTS", "ASR"], 1: []}


def test_assign_roles_no_gpus():
    by_gpu, auto = gr.assign_roles([(gr.ROLE_LLM, 0), (gr.ROLE_TTS, None)], [])
    assert by_gpu == {}
    assert auto == ["TTS"]


def test_requests_from_config_reads_server_config_sections():
    cfg = SimpleNamespace(
        LLM=SimpleNamespace(GPU_INDEX="0,1"),
        TTS=SimpleNamespace(TTS_MODE=1, TTS_GPU_INDEX=1),
        FILTER=SimpleNamespace(FILTER_USE_GPU=False, FILTER_GPU_INDEX=-1),
        ASR=SimpleNamespace(ASR_ENABLED=True, ASR_GPU_INDEX=-1))
    assert gr.requests_from_config(cfg) == [(gr.ROLE_LLM, 0), (gr.ROLE_LLM, 1), (gr.ROLE_TTS, 1), (gr.ROLE_ASR, None)]


def test_role_requests_api_mode_drops_llm():
    reqs = gr.role_requests(**_cfg(), provider_mode="api")
    assert reqs == [(gr.ROLE_TTS, None), (gr.ROLE_EMOTION, None), (gr.ROLE_ASR, None)]


def test_requests_from_config_reads_provider_mode():
    cfg = SimpleNamespace(
        LLM=SimpleNamespace(GPU_INDEX="0", PROVIDER_MODE="api"),
        TTS=SimpleNamespace(TTS_MODE=1, TTS_GPU_INDEX=-1),
        FILTER=SimpleNamespace(FILTER_USE_GPU=False, FILTER_GPU_INDEX=-1),
        ASR=SimpleNamespace(ASR_ENABLED=False, ASR_GPU_INDEX=-1))
    assert gr.requests_from_config(cfg) == [(gr.ROLE_TTS, None)]
