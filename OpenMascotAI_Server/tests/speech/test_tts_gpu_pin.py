# ──────────────────────────────────────────────────────────────────────────────
# tests/test_tts_gpu_pin.py
# GptSoVits loader의 TTS_GPU_* 환경변수 기반 GPU 지정 테스트.
# onnxruntime 경계는 loader 모듈 네임스페이스 monkeypatch로 대체한다.
# ──────────────────────────────────────────────────────────────────────────────
import sys
from types import SimpleNamespace

sys.path.insert(0, "Lib/GptSoVits")  # loader의 자체 상대 import 경로
import GPT_SoVITS.onnx_infer.loader as loader


def _fake_ep_device(luid="63297", name="NVIDIA RTX A6000"):
    return SimpleNamespace(
        ep_name="WebGpuExecutionProvider",
        device=SimpleNamespace(metadata={"LUID": luid, "Description": name},
                               vendor_id=0x10DE, device_id=0x2230))


def test_env_pinned_options_matches_luid(monkeypatch):
    made = {}

    class FakeSO:
        def add_provider_for_devices(self, devs, opts):
            made["devs"] = devs

    fake_ort = SimpleNamespace(
        get_ep_devices=lambda: [_fake_ep_device()],
        SessionOptions=FakeSO,
    )
    monkeypatch.setattr(loader, "ort", fake_ort)
    monkeypatch.setenv("TTS_GPU_LUID", "63297")

    so = loader.pinned_session_options_from_env()

    assert isinstance(so, FakeSO)
    assert len(made["devs"]) == 1


def test_env_pinned_options_none_without_env(monkeypatch):
    monkeypatch.delenv("TTS_GPU_LUID", raising=False)
    monkeypatch.delenv("TTS_GPU_NAME", raising=False)
    assert loader.pinned_session_options_from_env() is None


def test_env_pinned_options_none_on_mismatch(monkeypatch):
    fake_ort = SimpleNamespace(
        get_ep_devices=lambda: [_fake_ep_device(luid="111")],
        SessionOptions=object,
    )
    monkeypatch.setattr(loader, "ort", fake_ort)
    monkeypatch.setenv("TTS_GPU_LUID", "63297")
    monkeypatch.setenv("TTS_GPU_NAME", "다른카드")
    assert loader.pinned_session_options_from_env() is None


def test_env_pinned_options_name_fallback(monkeypatch):
    """LUID 불일치(또는 부재)여도 이름이 맞으면 매칭 — 리눅스 경로."""
    class FakeSO:
        def add_provider_for_devices(self, devs, opts):
            pass
    fake_ort = SimpleNamespace(
        get_ep_devices=lambda: [_fake_ep_device(luid="", name="AMD RX 7900")],
        SessionOptions=FakeSO,
    )
    monkeypatch.setattr(loader, "ort", fake_ort)
    monkeypatch.delenv("TTS_GPU_LUID", raising=False)
    monkeypatch.setenv("TTS_GPU_NAME", "AMD RX 7900")
    assert loader.pinned_session_options_from_env() is not None


def test_env_pinned_options_never_raises(monkeypatch):
    def boom():
        raise RuntimeError("dawn crashed")
    monkeypatch.setattr(loader, "ort",
                        SimpleNamespace(get_ep_devices=boom, SessionOptions=object))
    monkeypatch.setenv("TTS_GPU_LUID", "63297")
    assert loader.pinned_session_options_from_env() is None


def test_load_session_prefers_pinned_options(monkeypatch, tmp_path):
    calls = []
    onnx_file = tmp_path / "m.onnx"
    onnx_file.write_bytes(b"x")

    class FakeSession:
        def __init__(self, path, sess_options=None, providers=None):
            calls.append({"sess_options": sess_options, "providers": providers})

    monkeypatch.setattr(loader, "ort", SimpleNamespace(
        InferenceSession=FakeSession, get_available_providers=lambda: []))

    loader.load_session(str(onnx_file), providers=["CPUExecutionProvider"],
                        pinned_so="SO")

    assert calls[0]["sess_options"] == "SO"
    assert calls[0]["providers"] is None
