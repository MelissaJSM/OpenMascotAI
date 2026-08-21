# ──────────────────────────────────────────────────────────────────────────────
# tests/test_tts_decoder_cpu.py
# GptSoVits ONNX 파이프라인의 t2s stage_decoder(AR 루프 본체) CPU 고정 테스트.
# 실측(2026-08-21, RTX A6000): WebGPU 27ms/스텝 vs CPU 8스레드 12ms/스텝 —
# 그래프가 1,800여 개의 작은 연산이라 GPU에서는 디스패치 오버헤드가 지배한다.
# 그래서 GPU 모드에서도 stage_decoder만 CPU EP로 두고 나머지는 WebGPU를 유지한다.
# onnxruntime 경계는 loader/pipeline 모듈 네임스페이스 monkeypatch로 대체한다.
# ──────────────────────────────────────────────────────────────────────────────
import sys
from types import SimpleNamespace

sys.path.insert(0, "Lib/GptSoVits")  # loader/pipeline의 자체 상대 import 경로
sys.path.insert(0, "Lib/GptSoVits/GPT_SoVITS")  # frontend의 `text` 패키지 경로
import GPT_SoVITS.onnx_infer.loader as loader


class _FakeSO:
    def __init__(self):
        self.intra_op_num_threads = 0


def test_decoder_session_options_caps_threads_at_eight(monkeypatch):
    monkeypatch.setattr(loader, "ort", SimpleNamespace(SessionOptions=_FakeSO))
    so = loader.decoder_session_options(cpu_count=24)
    assert so.intra_op_num_threads == 8


def test_decoder_session_options_uses_fewer_threads_on_small_cpu(monkeypatch):
    monkeypatch.setattr(loader, "ort", SimpleNamespace(SessionOptions=_FakeSO))
    assert loader.decoder_session_options(cpu_count=4).intra_op_num_threads == 4


def test_decoder_session_options_defaults_to_one_when_cpu_count_unknown(monkeypatch):
    """미지정 시 os.cpu_count()를 쓰고, 그것마저 None이면 1스레드."""
    monkeypatch.setattr(loader, "ort", SimpleNamespace(SessionOptions=_FakeSO))
    monkeypatch.setattr(loader.os, "cpu_count", lambda: None)
    assert loader.decoder_session_options().intra_op_num_threads == 1


def test_load_session_passes_sess_options_with_providers(monkeypatch, tmp_path):
    calls = []
    onnx_file = tmp_path / "m.onnx"
    onnx_file.write_bytes(b"x")

    class FakeSession:
        def __init__(self, path, sess_options=None, providers=None):
            calls.append({"sess_options": sess_options, "providers": providers})

    monkeypatch.setattr(loader, "ort", SimpleNamespace(
        InferenceSession=FakeSession, get_available_providers=lambda: []))

    loader.load_session(str(onnx_file), providers=["CPUExecutionProvider"],
                        sess_options="SO")

    assert calls[0]["sess_options"] == "SO"
    assert calls[0]["providers"] == ["CPUExecutionProvider"]


def _load_pipeline_with_fakes(monkeypatch, providers):
    """OnnxTTSPipeline을 가짜 load_session으로 만들고 세션별 호출 인자를 돌려준다."""
    import GPT_SoVITS.onnx_infer.pipeline as pl
    calls = {}

    def fake_load_session(onnx_path, fp16_bin_path=None, providers=None,
                          pinned_so=None, sess_options=None):
        import os
        name = os.path.basename(onnx_path)
        calls[name] = {"providers": providers, "pinned_so": pinned_so,
                       "sess_options": sess_options}
        return SimpleNamespace(get_inputs=lambda: [])

    monkeypatch.setattr(pl, "load_session", fake_load_session)
    monkeypatch.setattr(pl, "pick_providers",
                        lambda: ["WebGpuExecutionProvider", "CPUExecutionProvider"])
    monkeypatch.setattr(pl, "pinned_session_options_from_env", lambda: "PIN")
    monkeypatch.setattr(pl, "TextFrontend", lambda: None)
    pl.OnnxTTSPipeline("/nonexistent/onnx", providers=providers)
    return calls


def test_pipeline_gpu_mode_keeps_stage_decoder_on_cpu(monkeypatch):
    calls = _load_pipeline_with_fakes(monkeypatch, providers=None)
    dec = calls["t2s_stage_decoder_fp32.onnx"]
    assert dec["providers"] == ["CPUExecutionProvider"]
    assert dec["pinned_so"] is None
    assert dec["sess_options"] is not None
    # 나머지(보코더 등)는 GPU 모드 그대로 — WebGPU + 지정 GPU 고정
    vits = calls["vits_fp32.onnx"]
    assert vits["providers"][0] == "WebGpuExecutionProvider"
    assert vits["pinned_so"] == "PIN"


def test_pipeline_cpu_mode_stage_decoder_gets_thread_options(monkeypatch):
    calls = _load_pipeline_with_fakes(monkeypatch, providers=["CPUExecutionProvider"])
    dec = calls["t2s_stage_decoder_fp32.onnx"]
    assert dec["providers"] == ["CPUExecutionProvider"]
    assert dec["sess_options"] is not None
