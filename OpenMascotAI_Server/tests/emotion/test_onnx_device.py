# ──────────────────────────────────────────────────────────────────────────────
# tests/test_onnx_device.py
# Core.emotion.onnx_device — EP Devices API 기반 GPU 지정 헬퍼 테스트.
# onnxruntime 경계(_get_ep_devices, _make_session_options)는 monkeypatch로 대체.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest

import Core.emotion.onnx_device as onnx_device


@pytest.fixture(autouse=True)
def _reset_state():
    onnx_device._LAST_LOG.clear()


def _entry(luid=None, name="NVIDIA RTX A6000", vendor_id=0x10DE, device_id=0x2230):
    return {"luid": luid, "name": name, "vendor_id": vendor_id,
            "device_id": device_id, "raw": object()}


def test_match_priority_luid_first():
    entries = [_entry(luid=111, name="A"), _entry(luid=63297, name="B")]
    m = onnx_device._match_entry(entries, gpu_luid=63297, gpu_name="A",
                                 gpu_vendor_id=0, gpu_device_id=0)
    assert m["name"] == "B"  # 이름보다 LUID가 우선


def test_match_pci_id_fallback_when_no_luid():
    """리눅스: LUID가 없으면 PCI vendor/device ID + 이름으로 매칭한다."""
    entries = [_entry(luid=None, name="AMD Radeon RX 7900 XTX",
                      vendor_id=0x1002, device_id=0x744C),
               _entry(luid=None, name="NVIDIA RTX A6000")]
    m = onnx_device._match_entry(entries, gpu_luid=None,
                                 gpu_name="AMD Radeon RX 7900 XTX",
                                 gpu_vendor_id=0x1002, gpu_device_id=0x744C)
    assert m["vendor_id"] == 0x1002


def test_match_name_only_fallback():
    entries = [_entry(luid=None, name="Intel(R) Arc(TM) Graphics",
                      vendor_id=0, device_id=0)]
    m = onnx_device._match_entry(entries, gpu_luid=None,
                                 gpu_name="Intel(R) Arc(TM) Graphics",
                                 gpu_vendor_id=None, gpu_device_id=None)
    assert m is not None


def test_match_failure_returns_none():
    entries = [_entry(luid=1, name="X")]
    assert onnx_device._match_entry(entries, gpu_luid=2, gpu_name="Y",
                                    gpu_vendor_id=3, gpu_device_id=4) is None


def test_device_entries_normalizes_webgpu_only():
    """WebGPU EP 항목만 골라 {luid,name,vendor_id,device_id,raw}로 정규화한다."""
    def dev(ep, meta, vendor_id=0x10DE, device_id=0x2230):
        return SimpleNamespace(
            ep_name=ep,
            device=SimpleNamespace(metadata=meta, vendor_id=vendor_id,
                                   device_id=device_id))
    eps = [
        dev("CPUExecutionProvider", {}),
        dev("WebGpuExecutionProvider",
            {"LUID": "63297", "Description": "NVIDIA RTX A6000"}),
        dev("WebGpuExecutionProvider", {"Description": "no-luid-adapter"}),
    ]
    entries = onnx_device._device_entries(eps)
    assert len(entries) == 2
    assert entries[0]["luid"] == 63297
    assert entries[1]["luid"] is None
    assert entries[0]["name"] == "NVIDIA RTX A6000"


def test_make_pinned_none_when_no_keys():
    assert onnx_device.make_pinned_session_options() is None


def test_make_pinned_none_when_api_unsupported(monkeypatch):
    monkeypatch.setattr(onnx_device, "_get_ep_devices", lambda: None)
    assert onnx_device.make_pinned_session_options(gpu_luid=63297) is None


def test_make_pinned_uses_matched_device(monkeypatch):
    captured = {}
    raw = object()

    def fake_get():
        return [SimpleNamespace(
            ep_name="WebGpuExecutionProvider",
            device=SimpleNamespace(metadata={"LUID": "63297",
                                             "Description": "NVIDIA RTX A6000"},
                                   vendor_id=0x10DE, device_id=0x2230))]

    def fake_make(matched):
        captured["matched"] = matched
        return "SESSION-OPTIONS"

    monkeypatch.setattr(onnx_device, "_get_ep_devices", fake_get)
    monkeypatch.setattr(onnx_device, "_make_session_options", fake_make)

    so = onnx_device.make_pinned_session_options(gpu_luid=63297)

    assert so == "SESSION-OPTIONS"
    assert captured["matched"]["luid"] == 63297


def test_make_pinned_never_raises(monkeypatch):
    def boom():
        raise RuntimeError("ort broken")
    monkeypatch.setattr(onnx_device, "_get_ep_devices", boom)
    assert onnx_device.make_pinned_session_options(gpu_luid=1) is None


def test_pin_log_cleared_on_success_after_failure(monkeypatch):
    """예외로 실패해 'pin' 로그가 찍힌 뒤 같은 조건에서 성공하면 dedup 키가 지워져
    재발 시 다시 경고 로그가 찍힐 수 있어야 한다 (성공이 실패 이력을 지운다)."""
    def boom():
        raise RuntimeError("ort broken")
    monkeypatch.setattr(onnx_device, "_get_ep_devices", boom)
    assert onnx_device.make_pinned_session_options(gpu_luid=63297) is None
    assert "pin" in onnx_device._LAST_LOG

    def fake_get():
        return [SimpleNamespace(
            ep_name="WebGpuExecutionProvider",
            device=SimpleNamespace(metadata={"LUID": "63297",
                                             "Description": "NVIDIA RTX A6000"},
                                   vendor_id=0x10DE, device_id=0x2230))]
    monkeypatch.setattr(onnx_device, "_get_ep_devices", fake_get)
    monkeypatch.setattr(onnx_device, "_make_session_options", lambda matched: "SO")

    so = onnx_device.make_pinned_session_options(gpu_luid=63297)

    assert so == "SO"
    assert "pin" not in onnx_device._LAST_LOG


def test_pinned_options_for_gpu_index(monkeypatch):
    """gpu_id로 gpu_info 목록에서 매칭 키를 뽑아 make_pinned로 넘긴다."""
    calls = {}
    monkeypatch.setattr(onnx_device, "_current_gpus", lambda: [
        {"gpu_id": 1, "gpu_name": "RTX 4090", "gpu_luid": 555,
         "gpu_vendor_id": 0x10DE, "gpu_device_id": 0x2684},
    ])

    def fake_make(**kw):
        calls.update(kw)
        return "SO"
    monkeypatch.setattr(onnx_device, "make_pinned_session_options", fake_make)

    assert onnx_device.pinned_options_for_gpu_index(1) == "SO"
    assert calls == {"gpu_luid": 555, "gpu_name": "RTX 4090",
                     "gpu_vendor_id": 0x10DE, "gpu_device_id": 0x2684}
    # -1(자동)·목록에 없는 인덱스·비정수는 None
    assert onnx_device.pinned_options_for_gpu_index(-1) is None
    assert onnx_device.pinned_options_for_gpu_index(9) is None
    assert onnx_device.pinned_options_for_gpu_index("junk") is None
