# TTS·감정분석/검색분류 GPU 지정 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** TTS와 필터(감정분석+검색분류)가 LLM 탭과 같은 GPU 목록에서 각각 1개의 GPU를 지정해 사용할 수 있게 한다 (Windows/Ubuntu × NVIDIA/AMD/Intel).

**Architecture:** onnxruntime 1.27 EP Devices API(`get_ep_devices` + `add_provider_for_devices`)로 특정 어댑터에 세션을 고정한다. 매칭 키는 Vulkan 쪽(gpu_info)에서 노출하는 LUID(Windows)/PCI ID+이름(리눅스 폴백)이며, 어떤 실패도 기본 어댑터 → CPU 폴백으로 강등된다. UI는 TTS/필터 탭에 LLM식 5슬롯(이미지+라벨+라디오)을 추가하고, 저장값은 LLM과 동일하게 Vulkan gpu_id다.

**Tech Stack:** Python ctypes(Vulkan), onnxruntime 1.27 EP Devices API, PyQt5(.ui XML), MySQL

**스펙:** `docs/superpowers/specs/2026-08-01-aux-gpu-selection-design.md`

**리포 주의(필수 숙지):** 홈 디렉터리가 git 리포 루트다. `git status`/`git add .` 금지, 반드시 `git add <작업디렉터리 기준 상대경로>` (예: `git add Core/onnx_device.py` — `Documents/...` 프리픽스 붙이면 실패). 커밋이 타임아웃돼도 `git log --oneline -1`로 완료 확인. 테스트는 `python -m pytest`.

**실측 기준값(이 PC, RTX A6000):** Vulkan deviceLUID=63297(0xF741), `get_ep_devices()`의 WebGPU 항목 metadata `{"LUID": "63297", "Description": "NVIDIA RTX A6000", ...}`, hw.vendor_id=0x10de, hw.device_id=0x2230. `add_provider_for_devices` 경로 실추론 검증 완료.

---

### Task 1: `Core/onnx_device.py` 신규 + 테스트

**Files:**
- Create: `Core/onnx_device.py`
- Test: Create `tests/test_onnx_device.py`

- [ ] **Step 1: 테스트 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_onnx_device.py
# Core.onnx_device — EP Devices API 기반 GPU 지정 헬퍼 테스트.
# onnxruntime 경계(_get_ep_devices, _make_session_options)는 monkeypatch로 대체.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest

import Core.onnx_device as onnx_device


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
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_onnx_device.py -v` → ModuleNotFoundError로 전부 FAIL

- [ ] **Step 3: `Core/onnx_device.py` 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/onnx_device.py
# ONNX Runtime 세션을 특정 GPU에 고정하는 공용 헬퍼 (TTS·감정분석·검색분류).
#
# onnxruntime 1.27+의 EP Devices API(get_ep_devices/add_provider_for_devices)를
# 쓴다. 매칭 키 우선순위: LUID(Windows — Vulkan deviceLUID와 동일 값임을 실측
# 확인) → PCI vendor/device ID + 이름(리눅스 폴백) → 이름. 어떤 실패도 None을
# 돌려주며(기본 어댑터 폴백), 예외를 밖으로 내지 않는다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
from typing import Any, Dict, List, Optional

logger = logging.getLogger("system.onnx_device")

_LAST_LOG: Dict[str, str] = {}


def _warn_once(key: str, msg: str):
    if _LAST_LOG.get(key) != msg:
        logger.warning(msg)
    _LAST_LOG[key] = msg


def _clear_log(key: str):
    _LAST_LOG.pop(key, None)


def _get_ep_devices():
    """ort.get_ep_devices() 결과. 미지원(구버전 ORT)이면 None."""
    import onnxruntime as ort  # 지연 임포트 — 테스트 대역 주입 용이
    if not hasattr(ort, "get_ep_devices"):
        return None
    return ort.get_ep_devices()


def _make_session_options(matched: Dict[str, Any]):
    """매칭된 EP 장치에 고정된 SessionOptions를 만든다."""
    import onnxruntime as ort
    so = ort.SessionOptions()
    so.add_provider_for_devices([matched["raw"]], {})
    return so


def _device_entries(ep_devices) -> List[Dict[str, Any]]:
    """EP 장치 목록에서 WebGPU 항목만 {luid,name,vendor_id,device_id,raw}로 정규화."""
    out: List[Dict[str, Any]] = []
    for d in ep_devices:
        if getattr(d, "ep_name", "") != "WebGpuExecutionProvider":
            continue
        try:
            meta = dict(d.device.metadata)
        except Exception:
            meta = {}
        luid_str = str(meta.get("LUID", ""))
        out.append({
            "luid": int(luid_str) if luid_str.lstrip("-").isdigit() else None,
            "name": meta.get("Description", ""),
            "vendor_id": int(getattr(d.device, "vendor_id", 0) or 0),
            "device_id": int(getattr(d.device, "device_id", 0) or 0),
            "raw": d,
        })
    return out


def _match_entry(entries: List[Dict[str, Any]], gpu_luid, gpu_name,
                 gpu_vendor_id, gpu_device_id) -> Optional[Dict[str, Any]]:
    """매칭 우선순위: LUID → PCI ID(+이름 일치 시 우선) → 이름. 실패는 None."""
    if gpu_luid is not None:
        for e in entries:
            if e["luid"] == int(gpu_luid):
                return e
    if gpu_vendor_id and gpu_device_id:
        candidates = [e for e in entries
                      if e["vendor_id"] == int(gpu_vendor_id)
                      and e["device_id"] == int(gpu_device_id)]
        if candidates:
            for e in candidates:
                if gpu_name and e["name"] == gpu_name:
                    return e
            # 동일 모델 다중 GPU는 리눅스(LUID 부재)에서 구분 불가 — 첫 후보(베스트에포트)
            return candidates[0]
    if gpu_name:
        for e in entries:
            if e["name"] == gpu_name:
                return e
    return None


def make_pinned_session_options(gpu_luid=None, gpu_name=None,
                                gpu_vendor_id=None, gpu_device_id=None):
    """지정 GPU에 고정된 SessionOptions를 돌려준다. 실패/미지정/미지원은 None
    (호출부는 기본 어댑터 → CPU 폴백 체인으로 동작)."""
    if gpu_luid is None and not gpu_name and not (gpu_vendor_id and gpu_device_id):
        return None
    try:
        ep_devices = _get_ep_devices()
        if ep_devices is None:
            _warn_once("epdev", "이 onnxruntime 버전은 GPU 지정(get_ep_devices)을 "
                                "지원하지 않아 기본 GPU로 동작합니다")
            return None
        matched = _match_entry(_device_entries(ep_devices),
                               gpu_luid, gpu_name, gpu_vendor_id, gpu_device_id)
        if matched is None:
            _warn_once("match", f"지정한 GPU를 찾지 못해 기본 GPU로 동작합니다 "
                                f"(luid={gpu_luid}, name={gpu_name})")
            return None
        so = _make_session_options(matched)
        _clear_log("epdev")
        _clear_log("match")
        logger.info(f"ONNX 세션 GPU 지정: {matched['name']} (LUID={matched['luid']})")
        return so
    except Exception as e:
        _warn_once("pin", f"GPU 지정 실패 — 기본 GPU로 동작합니다: {e}")
        return None


def _current_gpus():
    """현재 GPU 목록(gpu_info). 테스트 대역 주입용 seam."""
    from Core import gpu_info
    return gpu_info.get_all_vram_info()


def pinned_options_for_gpu_index(gpu_index):
    """Vulkan gpu_id로 장치 고정 SessionOptions를 만든다.
    -1(자동)/목록에 없음/비정수는 None(기본 어댑터)."""
    try:
        idx = int(gpu_index)
    except (TypeError, ValueError):
        return None
    if idx < 0:
        return None
    try:
        for info in _current_gpus():
            if info.get("gpu_id") == idx:
                _clear_log("gpuidx")
                return make_pinned_session_options(
                    gpu_luid=info.get("gpu_luid"),
                    gpu_name=info.get("gpu_name"),
                    gpu_vendor_id=info.get("gpu_vendor_id"),
                    gpu_device_id=info.get("gpu_device_id"),
                )
    except Exception as e:
        _warn_once("gpuidx", f"GPU 목록 조회 실패 — 기본 GPU로 동작합니다: {e}")
        return None
    _warn_once("gpuidx", f"지정한 GPU 인덱스 {idx}가 현재 목록에 없어 기본 GPU로 동작합니다")
    return None
```

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_onnx_device.py -v` → 10건 전부 PASS

- [ ] **Step 5: 커밋** — `git add Core/onnx_device.py tests/test_onnx_device.py` / 메시지: "feat: ONNX 세션 GPU 고정 헬퍼(onnx_device) — EP Devices API LUID/PCI 매칭"

---

### Task 2: `Core/gpu_info.py` 매칭 키 노출 (gpu_luid/vendor/device)

**Files:**
- Modify: `Core/gpu_info.py` (`_query_device`, `_build_info`)
- Test: `tests/test_vram_info.py`

- [ ] **Step 1: 테스트 갱신**

`_discrete()` 헬퍼에 vendor/device 키를 추가하고 노출 단언 테스트 1건 추가:

```python
def _discrete(name="NVIDIA GeForce RTX 4090", total_mb=24576):
    """discrete GPU의 _query_device 원시 dict를 만든다.
    두 번째 힙(공유 메모리)은 DEVICE_LOCAL이 아니므로 총량 후보에서 빠져야 한다."""
    return {"name": name, "device_type": 2,
            "heaps": [(total_mb * MB, True), (16384 * MB, False)],
            "uuid": bytes(range(16)),
            "luid": b"\x41\xf7\x00\x00\x00\x00\x00\x00",
            "pci": "0000:01:00.0",
            "vendor_id": 0x10DE, "device_id": 0x2684}
```

신규 테스트 (기존 테스트 뒤에 추가):

```python
def test_matching_keys_exposed_for_onnx_pinning(fake_vulkan):
    """TTS·필터 GPU 지정(onnx_device)이 쓰는 매칭 키가 공개 dict에 노출돼야 한다:
    gpu_luid(64비트 정수, 리틀엔디안 — EP Devices metadata LUID와 동일 값),
    gpu_vendor_id/gpu_device_id(PCI ID)."""
    fake_vulkan.devices = [_discrete()]

    info = gpu_info.get_all_vram_info()[0]

    assert info["gpu_luid"] == 0xF741  # 63297 — int.from_bytes(luid, "little")
    assert info["gpu_vendor_id"] == 0x10DE
    assert info["gpu_device_id"] == 0x2684


def test_luid_none_when_missing(fake_vulkan):
    """리눅스(LUID 없음): gpu_luid는 None, PCI ID는 그대로 노출."""
    dev = _discrete()
    dev["luid"] = None
    fake_vulkan.devices = [dev]

    info = gpu_info.get_all_vram_info()[0]

    assert info["gpu_luid"] is None
    assert info["gpu_vendor_id"] == 0x10DE
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_vram_info.py -v` → 신규 2건 KeyError/AssertionError FAIL (기존은 PASS 유지)

- [ ] **Step 3: 구현**

`_query_device` 반환 dict에 vendor/device 추가 — `props` 조회 직후 name과 같은 방식으로:

```python
    return {"name": props.deviceName.decode("utf-8", errors="replace"),
            "device_type": int(props.deviceType), "heaps": heaps,
            "uuid": uuid, "luid": luid, "pci": pci,
            "vendor_id": int(props.vendorID), "device_id": int(props.deviceID)}
```

`_build_info` 반환 dict에 3필드 추가 (docstring에 "onnx_device 매칭 키" 한 줄 추가):

```python
    luid = raw.get("luid")
    return {
        "gpu_id": index,
        "gpu_name": raw["name"],
        "gpu_used": None,
        "gpu_total": total // 1024 ** 2,
        "gpu_luid": int.from_bytes(luid, "little") if luid else None,
        "gpu_vendor_id": int(raw.get("vendor_id") or 0),
        "gpu_device_id": int(raw.get("device_id") or 0),
    }
```

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_vram_info.py tests/test_ui_controllers.py -q` → 전부 PASS (UI 테스트가 dict 추가 필드에 영향받지 않는지 확인)

- [ ] **Step 5: 실기기 확인** — Run: `python -c "import Core.gpu_info as g; print(g.get_all_vram_info())"`
Expected: `gpu_luid: 63297`, `gpu_vendor_id: 4318(0x10DE)` 포함

- [ ] **Step 6: 커밋** — `git add Core/gpu_info.py tests/test_vram_info.py` / "feat: gpu_info에 onnx_device 매칭 키 노출 — gpu_luid·PCI ID"

---

### Task 3: 분류기 pinned 경로 (`onnx_classifier`/`emotion_analyzer`/`intent_router`)

**Files:**
- Modify: `Core/onnx_classifier.py`, `Core/emotion_analyzer.py`, `Core/intent_router.py`
- Test: `tests/test_onnx_classifier.py`, `tests/test_emotion_analyzer.py`, `tests/test_intent_router.py`

- [ ] **Step 1: 테스트 추가/갱신**

`tests/test_onnx_classifier.py`에 추가 (기존 픽스처/대역 패턴 재사용 — 파일의 기존 `create_session` 대역 테스트 구조를 그대로 따른다):

```python
def test_create_session_uses_pinned_session_options(monkeypatch):
    """pinned_so가 있으면 sess_options 경로로 세션을 만든다 (providers 미지정)."""
    calls = []

    class FakeOrt:
        class InferenceSession:
            def __new__(cls, path, sess_options=None, providers=None):
                calls.append({"sess_options": sess_options, "providers": providers})
                return "pinned-session"
    monkeypatch.setitem(sys.modules, "onnxruntime", FakeOrt)

    session = oc.create_session("model.onnx", use_gpu=True, pinned_so="SO")

    assert session == "pinned-session"
    assert calls[0]["sess_options"] == "SO"
    assert calls[0]["providers"] is None


def test_create_session_pinned_failure_falls_back_to_default_gpu(monkeypatch):
    """지정 GPU 세션 실패 → 기본 WebGPU → (실패 시) CPU 폴백 체인 유지."""
    calls = []

    class FakeOrt:
        class InferenceSession:
            def __new__(cls, path, sess_options=None, providers=None):
                calls.append({"sess_options": sess_options, "providers": providers})
                if sess_options is not None:
                    raise RuntimeError("pinned device lost")
                return "fallback-session"
    monkeypatch.setitem(sys.modules, "onnxruntime", FakeOrt)

    session = oc.create_session("model.onnx", use_gpu=True, pinned_so="SO")

    assert session == "fallback-session"
    assert calls[1]["providers"] == ["WebGpuExecutionProvider", "CPUExecutionProvider"]
```

(주의: 이 테스트 파일 상단에 `import sys`가 없으면 추가. 기존 대역 주입 방식이 `monkeypatch.setitem(sys.modules, ...)`가 아니라 다른 패턴이면 **기존 파일의 패턴을 따르고** 위 코드는 그 패턴으로 옮겨 적을 것 — 단언 내용은 유지.)

`tests/test_emotion_analyzer.py`의 로드 테스트(현재 `use_gpu` 전달 검증)에 pinned 전달 검증을 추가:

```python
def test_load_uses_filter_gpu_index_for_pinning(monkeypatch):
    """FILTER_USE_GPU=True면 FILTER_GPU_INDEX로 pinned SessionOptions를 만들어
    분류기에 넘겨야 한다."""
    captured = {}

    class FakeClf:
        def __init__(self, model_dir, use_gpu=False, max_length=128, pinned_so=None):
            captured.update(use_gpu=use_gpu, pinned_so=pinned_so)

    monkeypatch.setattr(ea, "OnnxTextClassifier", FakeClf)
    monkeypatch.setattr(ea, "_classifier", None)
    monkeypatch.setattr(ea, "_load_failed", False)
    monkeypatch.setattr(server_config.FILTER, "FILTER_USE_GPU", True)
    monkeypatch.setattr(server_config.FILTER, "FILTER_GPU_INDEX", 2, raising=False)
    monkeypatch.setattr(ea.onnx_device, "pinned_options_for_gpu_index",
                        lambda idx: f"SO-{idx}")
    monkeypatch.setattr(os.path, "isdir", lambda p: True)

    ea.load_emotion_model()

    assert captured["use_gpu"] is True
    assert captured["pinned_so"] == "SO-2"
```

(모듈 별칭 `ea`/`server_config`/`os` import는 기존 파일 상단의 것을 따른다. `tests/test_intent_router.py`에도 동일 구조의 테스트 1건을 `get_router` 기준으로 추가 — 기존 `captured` 패턴 재사용, `pinned_so` 전달 단언.)

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_onnx_classifier.py tests/test_emotion_analyzer.py tests/test_intent_router.py -v` → 신규만 FAIL

- [ ] **Step 3: 구현**

`Core/onnx_classifier.py` — `create_session` 교체 및 `OnnxTextClassifier.__init__`에 `pinned_so=None` 인자 추가(그대로 create_session에 전달). 헤더 주석에 "GPU 지정은 onnx_device의 SessionOptions로 받는다" 한 줄 추가:

```python
def create_session(model_path: str, use_gpu: bool, pinned_so=None):
    """ONNX Runtime 세션을 만든다.

    use_gpu=True이고 pinned_so(onnx_device가 만든 장치 고정 SessionOptions)가
    있으면 그 장치로 먼저 시도한다. 실패 시 기본 WebGPU EP → CPU 순으로
    폴백한다 (앱은 중단되지 않는다).
    """
    import onnxruntime as ort  # 지연 임포트 — 테스트에서 대역 주입이 쉽도록

    if use_gpu:
        if pinned_so is not None:
            try:
                return ort.InferenceSession(model_path, sess_options=pinned_so)
            except Exception as e:
                logger.warning(f"⚠️ 지정 GPU 세션 생성 실패 — 기본 GPU로 폴백합니다: {e}")
        try:
            return ort.InferenceSession(
                model_path,
                providers=["WebGpuExecutionProvider", "CPUExecutionProvider"],
            )
        except Exception as e:
            logger.warning(f"⚠️ WebGPU EP 세션 생성 실패 — CPU로 폴백합니다: {e}")
    return ort.InferenceSession(model_path, providers=["CPUExecutionProvider"])
```

`Core/emotion_analyzer.py` — import에 `from Core import onnx_device` 추가, 로드부 교체:

```python
        use_gpu = bool(server_config.FILTER.FILTER_USE_GPU)
        pinned = onnx_device.pinned_options_for_gpu_index(
            getattr(server_config.FILTER, "FILTER_GPU_INDEX", -1)) if use_gpu else None
        logger.info(f"🔹 감정 분석 모델 로드 시작 (경로: {model_dir}, GPU: {use_gpu})")
        try:
            _classifier = OnnxTextClassifier(model_dir, use_gpu=use_gpu,
                                             max_length=128, pinned_so=pinned)
```

`Core/intent_router.py` — 동일 패턴: `IntentRouter.__init__(self, model_dir, use_gpu=False, pinned_so=None)`이 분류기에 전달, `get_router()`가 `pinned = onnx_device.pinned_options_for_gpu_index(getattr(server_config.FILTER, "FILTER_GPU_INDEX", -1)) if use_gpu else None`을 만들어 넘긴다. 헤더 주석의 "GPU 사용 여부는 …" 문장에 "지정 GPU는 FILTER_GPU_INDEX" 추가.

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_onnx_classifier.py tests/test_emotion_analyzer.py tests/test_intent_router.py -v` → 전부 PASS

- [ ] **Step 5: 커밋** — `git add Core/onnx_classifier.py Core/emotion_analyzer.py Core/intent_router.py tests/test_onnx_classifier.py tests/test_emotion_analyzer.py tests/test_intent_router.py` / "feat: 감정분석·검색분류 GPU 지정 — FILTER_GPU_INDEX pinned 세션"

---

### Task 4: TTS 경로 (`loader.py`/`pipeline.py`/`api_v2.py`) — env 기반 GPU 지정

Lib/GptSoVits는 Core를 import하지 않는 독립 트리이므로, 매칭 로직을 loader에 자체 내장한다 (환경변수 `TTS_GPU_LUID`/`TTS_GPU_NAME`/`TTS_GPU_VENDOR_ID`/`TTS_GPU_DEVICE_ID`).

(스펙 §3의 "api_v2.py가 env를 읽어 loader에 전달"은 pipeline/loader가 env를 직접 읽는 방식으로 구현한다 — api_v2.py 수정 불필요, 동작은 동일하며 결합이 더 낮다.)

**Files:**
- Modify: `Lib/GptSoVits/GPT_SoVITS/onnx_infer/loader.py`, `.../pipeline.py`
- Test: Create `tests/test_tts_gpu_pin.py`

- [ ] **Step 1: 테스트 작성**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/test_tts_gpu_pin.py
# GptSoVits loader의 TTS_GPU_* 환경변수 기반 GPU 지정 테스트.
# onnxruntime 경계는 loader 모듈 네임스페이스 monkeypatch로 대체한다.
# ──────────────────────────────────────────────────────────────────────────────
import importlib
import sys
from types import SimpleNamespace

import pytest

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
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_tts_gpu_pin.py -v` → AttributeError 등으로 전부 FAIL

- [ ] **Step 3: `loader.py` 확장**

파일 끝에 추가 + `load_session` 시그니처 확장:

```python
def pinned_session_options_from_env():
    """TTS_GPU_* 환경변수로 지정된 GPU에 고정된 SessionOptions를 만든다.

    서버 UI(Ui/server_control)가 TTS 기동 시 주입한다. 매칭 우선순위는
    LUID(Windows) → PCI vendor/device ID → 이름(리눅스 폴백)이며,
    미지정/미지원/매칭 실패/예외는 전부 None(기본 어댑터 폴백)이다.
    """
    luid = os.environ.get("TTS_GPU_LUID", "")
    name = os.environ.get("TTS_GPU_NAME", "")
    vendor = os.environ.get("TTS_GPU_VENDOR_ID", "")
    device = os.environ.get("TTS_GPU_DEVICE_ID", "")
    if not luid and not name:
        return None
    try:
        if not hasattr(ort, "get_ep_devices"):
            return None
        entries = []
        for d in ort.get_ep_devices():
            if getattr(d, "ep_name", "") != "WebGpuExecutionProvider":
                continue
            try:
                meta = dict(d.device.metadata)
            except Exception:
                meta = {}
            entries.append((str(meta.get("LUID", "")), meta.get("Description", ""),
                            str(getattr(d.device, "vendor_id", "") or ""),
                            str(getattr(d.device, "device_id", "") or ""), d))
        matched = None
        if luid:
            matched = next((e for e in entries if e[0] == luid), None)
        if matched is None and vendor and device and vendor != "0":
            matched = next((e for e in entries
                            if e[2] == vendor and e[3] == device
                            and (not name or e[1] == name)), None)
        if matched is None and name:
            matched = next((e for e in entries if e[1] == name), None)
        if matched is None:
            print(f"[onnx_infer] 지정 GPU 매칭 실패(luid={luid}, name={name}) — 기본 GPU 사용")
            return None
        so = ort.SessionOptions()
        so.add_provider_for_devices([matched[4]], {})
        print(f"[onnx_infer] GPU 지정: {matched[1]} (LUID={matched[0]})")
        return so
    except Exception as e:
        print(f"[onnx_infer] GPU 지정 실패 — 기본 GPU 사용: {e}")
        return None
```

`load_session`은 `pinned_so=None` 인자를 받아, 있으면 `ort.InferenceSession(경로 또는 proto, sess_options=pinned_so)` (providers 미지정)로 생성한다. fp16 주입 경로도 동일하게 `sess_options=pinned_so` 분기. pinned 세션 생성 예외 시 기존 providers 방식으로 재시도(try/except).

주의: vendor/device 비교는 문자열이므로 `Ui/server_control.py`가 넣는 10진수 문자열과 `d.device.vendor_id`(int)의 str() 표현이 일치해야 한다 — entries에서 `str(int(...))`로 정규화할 것.

- [ ] **Step 4: `pipeline.py` 연결**

`OnnxTTSPipeline.__init__`에서 provs 결정 직후:

```python
        # GPU 지정(TTS_GPU_* env) — CPU 강제 모드가 아니면 시도, 실패는 기본 어댑터
        pinned = pinned_session_options_from_env() if providers is None else None
```

이후 각 `load_session(...)` 호출에 `pinned_so=pinned` 전달. import 줄에 `pinned_session_options_from_env` 추가. (SessionOptions 객체를 7개 세션에 재사용한다 — ORT에서 SessionOptions는 읽기 전용 설정이라 공유 안전. 이 근거를 주석 한 줄로 남길 것.)

- [ ] **Step 5: 통과 확인** — Run: `python -m pytest tests/test_tts_gpu_pin.py -v` 전부 PASS, `python -m pytest tests/ -q` 회귀 없음

- [ ] **Step 6: 커밋** — `git add Lib/GptSoVits/GPT_SoVITS/onnx_infer/loader.py Lib/GptSoVits/GPT_SoVITS/onnx_infer/pipeline.py tests/test_tts_gpu_pin.py` / "feat: TTS GPU 지정 — TTS_GPU_* env 기반 pinned 세션(loader/pipeline)"

---

### Task 5: 설정·DB (`server_config`/`sql_schema`/`sql`/업그레이드 SQL)

**Files:**
- Modify: `Core/server_config.py`, `Core/sql_schema.py`, `Core/sql.py`
- Create: `docs/sql/2026-08-01-aux-gpu-columns.sql`
- Test: `tests/test_server_config.py` (+ 기존 sql 테스트 회귀)

- [ ] **Step 1: 테스트 추가** — `tests/test_server_config.py`에 (기존 _apply 테스트 패턴을 따라):

```python
def test_aux_gpu_index_loaded_from_config():
    server_config._apply({"TTS_GPU_INDEX": 2, "FILTER_GPU_INDEX": 1})
    assert server_config.TTS.TTS_GPU_INDEX == 2
    assert server_config.FILTER.FILTER_GPU_INDEX == 1


def test_aux_gpu_index_defaults_to_auto():
    server_config._apply({})
    assert server_config.TTS.TTS_GPU_INDEX == -1
    assert server_config.FILTER.FILTER_GPU_INDEX == -1
```

- [ ] **Step 2: 실패 확인** — Run: `python -m pytest tests/test_server_config.py -v` → 신규 2건 FAIL

- [ ] **Step 3: 구현**

`Core/server_config.py`:
- `TTS` 클래스에 `TTS_GPU_INDEX: int = -1  # 사용할 GPU(Vulkan gpu_id). -1=자동(기본 어댑터)`
- `FILTER` 클래스에 `FILTER_GPU_INDEX: int = -1  # 동일 — 감정분석·검색분류 공통`
- `_apply()`의 FILTER 블록에 `FILTER.FILTER_GPU_INDEX = int(data.get("FILTER_GPU_INDEX", -1))`, TTS 블록에 `TTS.TTS_GPU_INDEX = int(data.get("TTS_GPU_INDEX", -1))`

`Core/sql_schema.py`:
- 컬럼 dict에 `"tts_gpu_index": "INT DEFAULT -1"`, `"filter_gpu_index": "INT DEFAULT -1"` 추가
- `INSERT_DEFAULT_SERVER_SETTINGS_SQL`: 컬럼 나열 끝(`filter_use_gpu`) 뒤에 `, tts_gpu_index, filter_gpu_index` 추가, VALUES 플레이스홀더 2개 추가

`Core/sql.py`:
- `insert_default_server_settings` values 튜플 끝에 `int(getattr(server_config.TTS, "TTS_GPU_INDEX", -1)), int(getattr(server_config.FILTER, "FILTER_GPU_INDEX", -1))` 추가 (컬럼 순서 주석 준수)
- 저장 upsert SQL: 컬럼 나열·VALUES·`ON DUPLICATE KEY UPDATE`에 두 컬럼 추가, values 튜플 끝에 동일 2개 추가
- `fetch_tts_settings`: SELECT에 `tts_gpu_index` 추가
- `fetch_filter_settings`: SELECT에 `filter_gpu_index` 추가

`docs/sql/2026-08-01-aux-gpu-columns.sql` (신규):

```sql
-- TTS·필터 GPU 지정 컬럼 (2026-08-01). 신규 DB는 SQL 탭 '테이블 등록'으로 충분.
-- 기존 DB는 아래를 1회 실행:
ALTER TABLE serverSettings
    ADD COLUMN tts_gpu_index INT DEFAULT -1,
    ADD COLUMN filter_gpu_index INT DEFAULT -1;
```

- [ ] **Step 4: 통과 확인** — Run: `python -m pytest tests/test_server_config.py tests/test_sql_register.py tests/test_sql_filter.py -q` → 전부 PASS

- [ ] **Step 5: 커밋** — `git add Core/server_config.py Core/sql_schema.py Core/sql.py docs/sql/2026-08-01-aux-gpu-columns.sql tests/test_server_config.py` / "feat: TTS_GPU_INDEX·FILTER_GPU_INDEX 설정/DB 컬럼 추가"

---

### Task 6: UI 슬롯 (.ui XML + `gpu_panel` 일반화)

**Files:**
- Modify: `Ui/untitled.ui`, `Ui/gpu_panel.py`
- Test: `tests/test_ui_controllers.py`

- [ ] **Step 1: `.ui`에 슬롯 XML 추가**

**(a) TTS GPU 선택 그룹** — `ttsSettingGroupBoxLayout` 안, `TTSEnableGroup` `</item>`(원본 2754행 부근의 `</widget></item>`)과 `groupBox_60`(언어 설정) `<item>` 사이에 삽입:

```xml
<item>
<widget class="QGroupBox" name="TtsGpuSelectGroup">
 <property name="sizePolicy">
  <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
   <horstretch>0</horstretch><verstretch>0</verstretch>
  </sizepolicy>
 </property>
 <property name="toolTip">
  <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;TTS가 사용할 그래픽카드를 1개 선택합니다.&lt;/p&gt;&lt;p&gt;GPU 모드일 때만 선택할 수 있습니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
 </property>
 <property name="title">
  <string>TTS GPU 선택</string>
 </property>
 <layout class="QGridLayout" name="ttsGpuGridLayout">
 <!-- 슬롯 0~4: 아래 3개 item 블록을 i=0..4로 5회 반복(column="{i}", 위젯명 접미사 {i}) -->
 <item row="0" column="0" alignment="Qt::AlignHCenter">
  <widget class="QLabel" name="TtsGpuImage0">
   <property name="minimumSize"><size><width>61</width><height>61</height></size></property>
   <property name="maximumSize"><size><width>61</width><height>61</height></size></property>
   <property name="text"><string/></property>
   <property name="scaledContents"><bool>true</bool></property>
   <property name="alignment"><set>Qt::AlignCenter</set></property>
  </widget>
 </item>
 <item row="1" column="0" alignment="Qt::AlignHCenter">
  <widget class="QLabel" name="TtsGpuLabel0">
   <property name="text"><string>No GPU</string></property>
   <property name="alignment"><set>Qt::AlignCenter</set></property>
  </widget>
 </item>
 <item row="2" column="0" alignment="Qt::AlignHCenter">
  <widget class="QRadioButton" name="TtsGpuRadio0">
   <property name="styleSheet"><string notr="true">
    QRadioButton::indicator {
        subcontrol-position: center center;
        subcontrol-origin: padding;
    }</string></property>
   <property name="text"><string/></property>
  </widget>
 </item>
 <!-- … TtsGpuImage1~4 / TtsGpuLabel1~4 / TtsGpuRadio1~4 동일 패턴 … -->
 </layout>
</widget>
</item>
```

**(b) 필터 GPU 선택 그룹** — `FilterGpuEnableGroup`의 `</widget>\n         </item>` 직후(원본 2888행 부근), `LoadCommandButtonTTS` `<item>` 앞에 같은 구조로 삽입. 이름: `FilterGpuSelectGroup`/`filterGpuGridLayout`/`FilterGpuImage{i}`/`FilterGpuLabel{i}`/`FilterGpuRadio{i}`, 타이틀 `GPU 선택 (감정분석·검색분류 공통)`, 툴팁 "감정분석·검색분류가 사용할 그래픽카드를 1개 선택합니다."

주의: 라디오버튼은 같은 QGroupBox 안에서 자동 배타 그룹이 된다 — TtsGpuRadio*끼리, FilterGpuRadio*끼리만 배타이고 FilterGpuEnableYes/No(다른 그룹박스)와는 간섭 없다. XML 삽입 후 반드시 로드 검증:
`python -c "from PyQt5 import uic; w = uic.loadUi('Ui/untitled.ui'); print(w.TtsGpuRadio4.objectName(), w.FilterGpuRadio4.objectName())"` (QApplication 필요 시 테스트로 대체).

- [ ] **Step 2: 테스트 추가** — `tests/test_ui_controllers.py`:

```python
def _aux_slot_widgets(prefix, count=2):
    """prefix(TtsGpu/FilterGpu) 슬롯 위젯 세트를 가진 가짜 root를 만든다."""
    w = SimpleNamespace()
    for i in range(count):
        setattr(w, f"{prefix}Image{i}", QLabel())
        setattr(w, f"{prefix}Label{i}", QLabel())
        rb = QRadioButton()
        setattr(w, f"{prefix}Radio{i}", rb)
    return w


def test_aux_gpu_slots_populated_from_gpu_list(qapp, monkeypatch):
    """TTS/필터 슬롯도 LLM과 같은 GPU 목록으로 채워져야 한다 (이름·활성화)."""
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [
        {"gpu_id": 0, "gpu_name": "RTX 4090", "gpu_used": 0, "gpu_total": 24576},
    ])
    w = _aux_slot_widgets("TtsGpu")
    fake_self = SimpleNamespace(w=w)

    GpuPanel.setup_aux_gpu_slots(fake_self, "TtsGpu")

    assert "RTX 4090" in w.TtsGpuLabel0.text()
    assert w.TtsGpuRadio0.isEnabled()
    assert w.TtsGpuRadio0.isChecked()  # 선택이 없으면 첫 GPU 기본 선택
    assert not w.TtsGpuRadio1.isEnabled()  # 없는 슬롯은 비활성
    assert w.TtsGpuLabel1.text() == "No GPU"


def test_collect_aux_gpu_selection_returns_gpu_id(qapp, monkeypatch):
    """선택 슬롯의 Vulkan gpu_id를 돌려준다 (필터로 어긋난 케이스 포함)."""
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [
        {"gpu_id": 1, "gpu_name": "RTX 4090", "gpu_used": 0, "gpu_total": 24576},
        {"gpu_id": 2, "gpu_name": "RX 7900", "gpu_used": 0, "gpu_total": 24560},
    ])
    w = _aux_slot_widgets("FilterGpu")
    w.FilterGpuRadio1.setChecked(True)
    fake_self = SimpleNamespace(w=w)

    assert GpuPanel.collect_aux_gpu_selection(fake_self, "FilterGpu") == 2


def test_collect_aux_gpu_selection_auto_when_none(qapp, monkeypatch):
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [])
    w = _aux_slot_widgets("FilterGpu")
    fake_self = SimpleNamespace(w=w)

    assert GpuPanel.collect_aux_gpu_selection(fake_self, "FilterGpu") == -1


def test_apply_aux_gpu_selection_maps_gpu_id_to_slot(qapp, monkeypatch):
    monkeypatch.setattr(gpu_info, "get_all_vram_info", lambda: [
        {"gpu_id": 1, "gpu_name": "RTX 4090", "gpu_used": 0, "gpu_total": 24576},
        {"gpu_id": 2, "gpu_name": "RX 7900", "gpu_used": 0, "gpu_total": 24560},
    ])
    w = _aux_slot_widgets("TtsGpu")
    fake_self = SimpleNamespace(w=w)

    GpuPanel.apply_aux_gpu_selection(fake_self, "TtsGpu", 2)
    assert w.TtsGpuRadio1.isChecked()

    # 목록에 없는 gpu_id → 슬롯 0 폴백
    GpuPanel.apply_aux_gpu_selection(fake_self, "TtsGpu", 9)
    assert w.TtsGpuRadio0.isChecked()
```

(`QRadioButton` import를 파일 상단에서 확인 — 이미 있다.)

- [ ] **Step 3: 실패 확인** — Run: `python -m pytest tests/test_ui_controllers.py -v -k aux` → AttributeError FAIL

- [ ] **Step 4: `Ui/gpu_panel.py` 구현**

`GpuPanel`에 메서드 3개 추가 (파일 머리 주석에 "TTS/필터 GPU 지정 슬롯(접두사 TtsGpu/FilterGpu)도 이 클래스가 채운다" 한 줄 추가):

```python
    # TTS/필터 GPU 지정 슬롯 — LLM 슬롯과 같은 목록·슬롯 규칙, 라디오 단일 선택
    AUX_GPU_PREFIXES = ("TtsGpu", "FilterGpu")

    def setup_aux_gpu_slots(self, prefix: str):
        """prefix(TtsGpu/FilterGpu) 슬롯을 현재 GPU 목록으로 채운다.
        선택이 하나도 없으면 첫 GPU 슬롯을 기본 선택한다."""
        gpu_infos = gpu_info.get_all_vram_info()
        gpu_img_path = os.path.join(os.path.dirname(__file__), "gpu.png")
        pixmap = QPixmap(gpu_img_path) if os.path.exists(gpu_img_path) else None

        any_checked = False
        for i in range(5):
            exists = i < len(gpu_infos)
            info = gpu_infos[i] if exists else None

            img = getattr(self.w, f"{prefix}Image{i}", None)
            if img:
                if pixmap:
                    img.setPixmap(pixmap)
                    img.setScaledContents(True)
                if not exists:
                    effect = QGraphicsColorizeEffect()
                    effect.setColor(Qt.black)
                    effect.setStrength(1.0)
                    img.setGraphicsEffect(effect)
                else:
                    img.setGraphicsEffect(None)

            lbl = getattr(self.w, f"{prefix}Label{i}", None)
            if lbl:
                if exists and info:
                    lbl.setText(f"{info['gpu_name']} ({info['gpu_total']}MB)")
                    lbl.setEnabled(True)
                else:
                    lbl.setText("No GPU")
                    lbl.setEnabled(False)

            rb = getattr(self.w, f"{prefix}Radio{i}", None)
            if rb:
                rb.setEnabled(exists)
                if not exists:
                    rb.setChecked(False)
                elif rb.isChecked():
                    any_checked = True

        first = getattr(self.w, f"{prefix}Radio0", None)
        if not any_checked and first and first.isEnabled():
            first.setChecked(True)

    def collect_aux_gpu_selection(self, prefix: str) -> int:
        """선택된 슬롯의 Vulkan gpu_id. 선택/GPU 없음은 -1(자동)."""
        current_gpus = gpu_info.get_all_vram_info()
        for slot, gpu in enumerate(current_gpus):
            rb = getattr(self.w, f"{prefix}Radio{slot}", None)
            if rb and rb.isEnabled() and rb.isChecked():
                return int(gpu["gpu_id"])
        return -1

    def apply_aux_gpu_selection(self, prefix: str, gpu_index) -> None:
        """저장된 gpu_id를 슬롯 라디오에 반영. 목록에 없으면 슬롯 0 폴백."""
        current_gpus = gpu_info.get_all_vram_info()
        target_slot = 0
        for slot, gpu in enumerate(current_gpus):
            if gpu["gpu_id"] == gpu_index:
                target_slot = slot
                break
        rb = getattr(self.w, f"{prefix}Radio{target_slot}", None)
        if rb and rb.isEnabled():
            rb.setChecked(True)
```

그리고 `update_gpu_info()` 끝(실패 안내 블록 앞)에 aux 슬롯 갱신 추가:

```python
        for prefix in self.AUX_GPU_PREFIXES:
            self.setup_aux_gpu_slots(prefix)
```

- [ ] **Step 5: 통과 확인** — Run: `python -m pytest tests/test_ui_controllers.py -v` → 전부 PASS (기존 포함)

- [ ] **Step 6: 커밋** — `git add Ui/untitled.ui Ui/gpu_panel.py tests/test_ui_controllers.py` / "feat: TTS/필터 탭 GPU 선택 슬롯(LLM식, 라디오 단일 선택)"

---

### Task 7: 저장/복원·활성화·기동 배선 (`config_binding`/`system_controller`/`server_control`)

**Files:**
- Modify: `Ui/config_binding.py`, `Ui/system_controller.py`, `Ui/server_control.py`
- Test: `tests/test_ui_controllers.py`, `tests/test_server_control.py`

- [ ] **Step 1: 테스트 추가**

`tests/test_ui_controllers.py` — save/apply 경로:

```python
def test_save_config_includes_aux_gpu_indices(qapp, monkeypatch):
    """save_config 데이터에 TTS_GPU_INDEX/FILTER_GPU_INDEX가 슬롯 선택값으로 실린다."""
    # 기존 save_config 테스트의 가짜 self 구성 패턴을 그대로 따르고,
    # gpu=SimpleNamespace(collect_gpu_settings=..., collect_aux_gpu_selection=...)에
    # lambda prefix: {"TtsGpu": 2, "FilterGpu": 1}[prefix] 를 추가한 뒤
    # 수집된 dict에서 두 키를 단언한다.
```

(위 테스트는 기존 `save_config` 테스트(177행 부근 가짜 self 패턴)를 복제해 작성한다 — 반환 dict 접근 방식도 기존 테스트와 동일하게. 단언: `data["TTS_GPU_INDEX"] == 2`, `data["FILTER_GPU_INDEX"] == 1`.)

`tests/test_server_control.py` — env 주입 (기존 TTS 기동 테스트의 monkeypatch 패턴을 따라):

```python
def test_tts_start_injects_gpu_pin_env(monkeypatch, ...):
    """TTS_MODE=1 + TTS_GPU_INDEX가 목록에 있으면 TTS_GPU_LUID/NAME/VENDOR_ID/DEVICE_ID를
    env_tts에 넣는다."""
    # server_config.TTS.TTS_MODE=1, TTS_GPU_INDEX=1 로 설정하고
    # Ui.server_control이 참조하는 gpu_info.get_all_vram_info를
    # [{"gpu_id":1,"gpu_name":"RX 7900","gpu_luid":777,"gpu_vendor_id":0x1002,
    #   "gpu_device_id":0x744C,...}] 로 monkeypatch.
    # 기동 후 proc_tts에 설정된 QProcessEnvironment에서
    # env.value("TTS_GPU_LUID")=="777", env.value("TTS_GPU_NAME")=="RX 7900" 단언.


def test_tts_start_no_gpu_env_when_auto(monkeypatch, ...):
    """TTS_GPU_INDEX=-1(자동)이면 TTS_GPU_* env를 넣지 않는다."""
```

(정확한 픽스처 구성은 기존 `test_server_control.py`의 TTS 기동 테스트(30·119행 부근)를 열어 그 방식대로 작성한다 — start()를 어디까지 실행시키는지, QProcess 대역이 무엇인지 기존 패턴 준수. 단언 내용은 위 docstring대로.)

- [ ] **Step 2: 실패 확인** — 해당 테스트만 FAIL 확인

- [ ] **Step 3: `Ui/config_binding.py`**

- `save_config`의 수집 dict에 추가 (TTS/FILTER 구역):

```python
            "TTS_GPU_INDEX": self.gpu.collect_aux_gpu_selection("TtsGpu"),
            ...
            "FILTER_GPU_INDEX": self.gpu.collect_aux_gpu_selection("FilterGpu"),
```

- `_apply_llm_tts_ui` 끝(TTS 모드 반영 뒤, `self._sync_tts_ui()` 앞)에:

```python
        # TTS GPU 지정 (config: TTS_GPU_INDEX / DB: tts_gpu_index). 키 없으면 보존.
        tts_gpu = data.get("TTS_GPU_INDEX", data.get("tts_gpu_index"))
        if tts_gpu is not None:
            self.gpu.apply_aux_gpu_selection("TtsGpu", int(tts_gpu))
```

- `_apply_filter_ui` 끝에 동일 패턴으로 `FILTER_GPU_INDEX`/`filter_gpu_index` → `apply_aux_gpu_selection("FilterGpu", ...)`.

- [ ] **Step 4: `Ui/system_controller.py` 활성화 배선**

- `_update_tts_ui_state(self, enabled)`에 TTS GPU 슬롯 전용 상태 추가 — 슬롯은 **GPU 모드일 때만** 활성:

```python
        gpu_mode = bool(getattr(self.w, "TTSModeGpuButton", None)
                        and self.w.TTSModeGpuButton.isChecked())
        grp = getattr(self.w, "TtsGpuSelectGroup", None)
        if grp:
            grp.setEnabled(gpu_mode)
```

- 필터 라디오 배선 — `_connect_buttons()`에 추가:

```python
        # 필터 GPU on/off 토글 → GPU 선택 슬롯 활성화 동기화
        for name in ("FilterGpuEnableYes", "FilterGpuEnableNo"):
            rb = getattr(self.w, name, None)
            if rb:
                rb.toggled.connect(self._sync_filter_gpu_slots)
```

새 메서드:

```python
    def _sync_filter_gpu_slots(self):
        """필터 GPU 사용 여부에 따라 GPU 선택 슬롯 그룹을 활성화/비활성화한다."""
        use_gpu = bool(getattr(self.w, "FilterGpuEnableYes", None)
                       and self.w.FilterGpuEnableYes.isChecked())
        grp = getattr(self.w, "FilterGpuSelectGroup", None)
        if grp:
            grp.setEnabled(use_gpu)
```

초기 동기화: `ConfigBinder` 생성 후 초기화 시점(기존 `_update_tts_ui_state` 초기 호출과 같은 곳)에 `self._sync_filter_gpu_slots()` 1회 호출 추가.

- [ ] **Step 5: `Ui/server_control.py` env 주입**

파일 상단 import에 `import Core.gpu_info as gpu_info` 추가. TTS 기동 블록(`if tts_mode != 0:`) 안, `self.proc_tts.setProcessEnvironment(env_tts)` 앞에:

```python
            # GPU 지정 (GPU 모드 전용): 선택된 Vulkan gpu_id의 매칭 키를 env로 전달
            if tts_mode == 1:
                sel = int(getattr(server_config.TTS, "TTS_GPU_INDEX", -1))
                info = None
                if sel >= 0:
                    info = next((g for g in gpu_info.get_all_vram_info()
                                 if g.get("gpu_id") == sel), None)
                if info:
                    if info.get("gpu_luid") is not None:
                        env_tts.insert("TTS_GPU_LUID", str(info["gpu_luid"]))
                    env_tts.insert("TTS_GPU_NAME", str(info["gpu_name"]))
                    env_tts.insert("TTS_GPU_VENDOR_ID", str(info.get("gpu_vendor_id") or 0))
                    env_tts.insert("TTS_GPU_DEVICE_ID", str(info.get("gpu_device_id") or 0))
                elif sel >= 0:
                    logger.warning(f"TTS 지정 GPU(gpu_id={sel})가 목록에 없어 기본 GPU로 기동합니다")
```

- [ ] **Step 6: 통과 확인** — Run: `python -m pytest tests/test_ui_controllers.py tests/test_server_control.py -q` → 전부 PASS

- [ ] **Step 7: 커밋** — `git add Ui/config_binding.py Ui/system_controller.py Ui/server_control.py tests/test_ui_controllers.py tests/test_server_control.py` / "feat: TTS/필터 GPU 지정 저장·복원·기동 배선"

---

### Task 8: 전체 검증 + 실기기 스모크

- [ ] **Step 1:** `python -m pytest tests/ -q` → 전부 PASS (기존 482 + 신규)
- [ ] **Step 2: 필터 실기기 스모크** — 임시 스크립트(스크래치)로: `server_config.FILTER.FILTER_USE_GPU=True; FILTER_GPU_INDEX=0` 설정 후 `Core.emotion_analyzer.load_emotion_model()` + `analyze_emotion("기분 좋아!")` 실행. Expected: 로그에 "ONNX 세션 GPU 지정: NVIDIA RTX A6000 (LUID=63297)" + 감정 결과 출력.
- [ ] **Step 3: TTS env 경로 스모크** — 스크래치에서 `TTS_GPU_LUID=63297` env 설정 후 `Lib/GptSoVits` cwd로 `loader.pinned_session_options_from_env()` 실행 → SessionOptions 반환 + "[onnx_infer] GPU 지정: NVIDIA RTX A6000" 출력 확인.
- [ ] **Step 4: .ui 로드 스모크** — qapp 픽스처 기반 간이 테스트나 스크립트로 `uic.loadUi("Ui/untitled.ui")` 성공 + `TtsGpuRadio0`/`FilterGpuRadio0` 존재 확인 (Task 6 Step 1의 검증을 최종 반복).
- [ ] **Step 5:** 수동 항목 안내로 남김: 실앱에서 TTS GPU 모드 → 슬롯 선택 → 저장 → 서버 기동 → TTS 로그에 GPU 지정 문구 확인, SQL 탭 테이블 등록(또는 ALTER 1회).
- [ ] **Step 6: 잔여 변경 커밋** (있으면)
