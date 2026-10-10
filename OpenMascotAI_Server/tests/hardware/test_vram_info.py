# ──────────────────────────────────────────────────────────────────────────────
# tests/test_vram_info.py
# Core.hardware.gpu_info.get_all_vram_info / get_gpu_status 회귀 테스트 (Vulkan 기반).
#
# 배경(버그 리포트): "내 그래픽카드가 리스트에 안 나타나요."
#  - 초기화 실패든 개별 GPU 조회 실패든 전부 조용히 삼켜져 빈 리스트가 되고,
#  - GPU 하나의 에러가 나머지 멀쩡한 GPU까지 목록에서 지워버리는 구조였다.
#
# vulkan 런타임이 없는 CI/개발 환경에서도 돌도록, Vulkan 경계 함수들
# (_create_instance/_destroy_instance/_enumerate_devices/_query_device)과
# 사용량 provider(vram_usage)를 monkeypatch로 대체한다. ctypes 실호출부는
# 실 GPU 스모크로만 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
import hashlib
from types import SimpleNamespace

import pytest

import Core.hardware.gpu_info as gpu_info

MB = 1024 ** 2


@pytest.fixture(autouse=True)
def _reset_vulkan_state(monkeypatch):
    monkeypatch.setattr(gpu_info, "_INSTANCE", None, raising=False)
    monkeypatch.setattr(gpu_info, "_LAST_GPU_ERROR", None, raising=False)
    gpu_info._DEVICE_ERRORS.clear()
    gpu_info._PCI_EXT_CACHE.clear()
    gpu_info._DUP_WARNED.clear()


def _discrete(name="NVIDIA GeForce RTX 4090", total_mb=24576):
    """discrete GPU의 _query_device 원시 dict를 만든다.
    두 번째 힙(공유 메모리)은 DEVICE_LOCAL이 아니므로 총량 후보에서 빠져야 한다.
    deviceUUID는 이름에서 만든다 — 같은 이름으로 두 번 부르면 '같은 카드가 두 번 열거된' 상황이고,
    다른 이름은 다른 카드다(중복 제거가 UUID로만 판정하므로)."""
    return {"name": name, "device_type": 2,
            "heaps": [(total_mb * MB, True), (16384 * MB, False)],
            "uuid": hashlib.md5(name.encode("utf-8")).digest(),
            "luid": b"\x41\xf7\x00\x00\x00\x00\x00\x00",
            "pci": "0000:01:00.0",
            "vendor_id": 0x10DE, "device_id": 0x2684,
            "driver_version": (580 << 22) | (88 << 14)}


@pytest.fixture
def fake_vulkan(monkeypatch):
    """gpu_info의 Vulkan 경계 함수·사용량 provider를 가짜로 심고 상태를 돌려준다.

    state.devices 원소: _query_device 원시 dict 또는 Exception(해당 GPU 조회 실패).
    state.usages: get_usage_mb가 돌려줄 목록 (None이면 전부 None 반환).
    state.usage_keys: get_usage_mb가 받은 매칭 키 목록 (호출 검증용).
    """
    state = SimpleNamespace(devices=[], init_error=None, destroy_calls=0,
                            init_calls=0, enumerate_error=None,
                            usages=None, usage_keys=None)

    def _create_instance():
        state.init_calls += 1
        if state.init_error is not None:
            raise state.init_error
        return object()  # 핸들 노릇만 하는 센티널

    def _destroy_instance():
        state.destroy_calls += 1

    def _enumerate_devices():
        if state.enumerate_error is not None:
            raise state.enumerate_error
        return list(range(len(state.devices)))

    def _query_device(dev, index):
        d = state.devices[index]
        if isinstance(d, Exception):
            raise d
        return d

    def get_usage_mb(keys):
        state.usage_keys = keys
        if state.usages is not None:
            return state.usages
        return [None] * len(keys)

    monkeypatch.setattr(gpu_info, "_HAS_VULKAN", True)
    # 실 vulkan 런타임이 있는 개발 PC에서, 가짜 센티널 인스턴스가 실 Vulkan 호출
    # (_load_props2_fn → vkGetInstanceProcAddr)로 흘러들면 크래시하므로 차단한다.
    monkeypatch.setattr(gpu_info, "_load_props2_fn", lambda inst: None, raising=False)
    def get_metrics(keys):
        usage = get_usage_mb(keys)
        loads = getattr(state, "loads", None)
        return usage, (list(loads) if loads is not None else [None] * len(keys))

    monkeypatch.setattr(gpu_info, "vram_usage",
                        SimpleNamespace(get_usage_mb=get_usage_mb, get_metrics=get_metrics), raising=False)
    for fn in (_create_instance, _destroy_instance, _enumerate_devices, _query_device):
        monkeypatch.setattr(gpu_info, fn.__name__, fn, raising=False)
    return state


def test_get_all_vram_info_fills_gpu_load(fake_vulkan):
    fake_vulkan.devices = [_discrete("NVIDIA GeForce RTX 4090", total_mb=24576)]
    fake_vulkan.usages = [1024]
    fake_vulkan.loads = [37]
    assert gpu_info.get_all_vram_info()[0]["gpu_load"] == 37


def test_get_all_vram_info_gpu_load_none_when_unavailable(fake_vulkan):
    fake_vulkan.devices = [_discrete("NVIDIA GeForce RTX 4090", total_mb=24576)]
    fake_vulkan.usages = [1024]
    assert gpu_info.get_all_vram_info()[0]["gpu_load"] is None


def test_all_devices_listed_on_success(fake_vulkan):
    fake_vulkan.devices = [
        _discrete("NVIDIA GeForce RTX 4090", total_mb=24576),
        _discrete("AMD Radeon RX 7900 XTX", total_mb=24560),
    ]
    fake_vulkan.usages = [1024, 512]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [0, 1]
    assert infos[0]["gpu_name"] == "NVIDIA GeForce RTX 4090"
    assert infos[1]["gpu_name"] == "AMD Radeon RX 7900 XTX"
    assert infos[0]["gpu_total"] == 24576  # 최대 DEVICE_LOCAL 힙 (공유 힙 16GB 제외)
    assert infos[0]["gpu_used"] == 1024
    assert infos[1]["gpu_used"] == 512
    # 사용량 provider에는 장치별 매칭 키(uuid/luid/pci)가 전달되어야 한다
    assert fake_vulkan.usage_keys[0]["luid"] == b"\x41\xf7\x00\x00\x00\x00\x00\x00"
    assert fake_vulkan.usage_keys[0]["pci"] == "0000:01:00.0"
    assert gpu_info.get_gpu_status() is None


def test_total_uses_largest_device_local_heap(fake_vulkan):
    """실측 회귀: ReBAR 환경은 DEVICE_LOCAL 힙이 2개(실 VRAM + ReBAR성 풀) 잡혀
    합산하면 총량이 ~19% 과대 계상됐다. 최대 힙 하나가 실제 VRAM이다."""
    dev = _discrete()
    dev["heaps"] = [(48565 * MB, True), (32656 * MB, False), (9713 * MB, True)]
    fake_vulkan.devices = [dev]

    infos = gpu_info.get_all_vram_info()

    assert infos[0]["gpu_total"] == 48565  # 58278(합산)이 아니라 최대 힙


def test_integrated_gpu_listed(fake_vulkan):
    """iGPU(INTEGRATED_GPU=1)도 목록에 포함되어야 한다."""
    igpu = _discrete("Intel(R) Arc(TM) Graphics", total_mb=8192)
    igpu["device_type"] = 1
    fake_vulkan.devices = [igpu]

    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert infos[0]["gpu_name"] == "Intel(R) Arc(TM) Graphics"


def test_entries_mark_integrated_graphics(fake_vulkan):
    """Vulkan 장치 종류로 내장 그래픽(INTEGRATED_GPU=1)을 표시한다(조사 A8 #9) — 웹이 첫 설치 기본 체크를 정한다.
    외장(2)·가상(3)·기타(0)는 내장이 아니다."""
    igpu = _discrete("AMD Radeon(TM) Graphics", total_mb=512)
    igpu["device_type"] = 1
    virtual = _discrete("Virtual GPU", total_mb=4096)
    virtual["device_type"] = 3
    fake_vulkan.devices = [_discrete(), igpu, virtual]

    infos = gpu_info.get_all_vram_info()

    assert [g["integrated"] for g in infos] == [False, True, False]
    assert all(type(g["integrated"]) is bool for g in infos)


def test_build_info_integrated_flag():
    raw = {"name": "iGPU", "device_type": gpu_info.VK_PHYSICAL_DEVICE_TYPE_INTEGRATED_GPU,
           "heaps": [(1 << 30, True)], "uuid": None, "luid": None, "pci": None, "vendor_id": 0x8086, "device_id": 1}
    assert gpu_info._build_info(0, raw)["integrated"] is True
    raw["device_type"] = 2
    assert gpu_info._build_info(0, raw)["integrated"] is False


def test_cpu_software_device_filtered_but_index_kept(fake_vulkan):
    """소프트웨어 래스터라이저(CPU 타입=4)는 목록에서 빠지되, 뒤 장치의 gpu_id는
    Vulkan 열거 인덱스를 유지해야 한다(GGML_VK_VISIBLE_DEVICES 계약).
    리눅스에서는 llvmpipe가 흔히 잡히므로 실사용 경로다."""
    sw = _discrete("llvmpipe (LLVM 15.0.7, 256 bits)", total_mb=32768)
    sw["device_type"] = 4
    fake_vulkan.devices = [sw, _discrete()]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [1]
    assert len(fake_vulkan.usage_keys) == 1  # 걸러진 장치는 사용량 조회 대상도 아니다
    assert gpu_info.get_gpu_status() is None  # 필터링은 실패가 아니다


def test_same_physical_gpu_enumerated_twice_is_listed_once(fake_vulkan, caplog):
    """실측 회귀(2026-10-10, 윈도우 서버 새 설치): 그래픽 드라이버의 Vulkan ICD가 두 경로로 등록돼 같은 카드가
    두 번 열거되자 모든 GPU 선택 칸에 같은 카드가 2개씩 보였다. deviceUUID가 같은 뒤 장치는 빼고 먼저 열거된
    인덱스만 남긴다 — llama.cpp(ggml-vulkan)도 가시성 env 없이 뜰 때 같은 규칙으로 하나만 쓴다."""
    first = _discrete("NVIDIA GeForce RTX 4090")
    again = _discrete("NVIDIA GeForce RTX 4090")
    again["driver_version"] = (581 << 22) | (10 << 14)   # 다른 드라이버 빌드의 ICD가 같은 카드를 또 열거
    other = _discrete("AMD Radeon RX 7900 XTX", total_mb=24560)
    fake_vulkan.devices = [first, again, other]
    fake_vulkan.usages = [1024, 512]

    with caplog.at_level("WARNING", logger="system.gpu_info"):
        infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [0, 2]       # 뒤 중복은 빠지고 gpu_id는 열거 인덱스 그대로(GGML_VK_VISIBLE_DEVICES 계약)
    assert [g["gpu_used"] for g in infos] == [1024, 512]
    assert len(fake_vulkan.usage_keys) == 2              # 사용량 조회도 남은 장치만
    assert gpu_info.get_gpu_status() is None             # 중복 제거는 실패가 아니다
    dup_logs = [r.message for r in caplog.records if "같은 장치" in r.message]
    assert len(dup_logs) == 1
    assert "GPU 1(" in dup_logs[0] and "GPU 0(" in dup_logs[0]
    assert "581.10" in dup_logs[0] and "580.88" in dup_logs[0]   # 어느 드라이버 등록이 남았는지 알 수 있게 둘 다 적는다


def test_duplicate_gpu_warning_logged_once_per_pair(fake_vulkan, caplog):
    """1초 폴링이 같은 경고를 매 틱 남기지 않는다 — (남긴, 뺀) 인덱스 쌍마다 한 번."""
    fake_vulkan.devices = [_discrete(), _discrete()]

    with caplog.at_level("WARNING", logger="system.gpu_info"):
        gpu_info.get_all_vram_info()
        gpu_info.get_all_vram_info()

    assert sum("같은 장치" in r.message for r in caplog.records) == 1
    assert [g["gpu_id"] for g in gpu_info.get_all_vram_info()] == [0]


def test_two_cards_of_the_same_model_are_both_listed(fake_vulkan):
    """같은 모델 두 장(이름 같음, UUID 다름)은 중복이 아니다 — 이름으로 합치면 안 된다."""
    a = _discrete("NVIDIA GeForce RTX 4090")
    b = _discrete("NVIDIA GeForce RTX 4090")
    b["uuid"] = bytes(range(16, 32))
    b["luid"] = b"\x42\xf7\x00\x00\x00\x00\x00\x00"
    fake_vulkan.devices = [a, b]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [0, 1]
    assert gpu_info._DUP_WARNED == set()


def test_devices_without_valid_uuid_are_never_merged(fake_vulkan):
    """UUID가 없거나(1.0 로더) 전부 0인 드라이버는 같은 장치인지 알 수 없다 — 이름이 같아도 전부 나열한다(실제 두 장일 수 있다)."""
    devices = [_discrete("NVIDIA GeForce RTX 3090") for _ in range(4)]
    devices[0]["uuid"] = devices[1]["uuid"] = None
    devices[2]["uuid"] = devices[3]["uuid"] = bytes(16)
    fake_vulkan.devices = devices

    assert [g["gpu_id"] for g in gpu_info.get_all_vram_info()] == [0, 1, 2, 3]


def test_usage_provider_missing_reports_none(fake_vulkan):
    """사용량 provider가 값을 못 주는 플랫폼/장치 조합: gpu_used=None, 총량은 정상."""
    fake_vulkan.devices = [_discrete()]

    infos = gpu_info.get_all_vram_info()

    assert infos[0]["gpu_used"] is None
    assert infos[0]["gpu_total"] == 24576


def test_device_failure_skips_only_that_device(fake_vulkan):
    """회귀 재현: GPU 0 조회가 실패하면 멀쩡한 GPU 1까지 목록에서 사라졌다.
    이상 상태 GPU만 건너뛰고 나머지는 계속 나열해야 한다."""
    fake_vulkan.devices = [RuntimeError("GPU is lost"), _discrete()]

    infos = gpu_info.get_all_vram_info()

    assert [g["gpu_id"] for g in infos] == [1]
    # 부분 실패(다른 GPU는 정상 나열)는 "조회 실패"가 아니다 — 상태는 정상 유지
    assert gpu_info.get_gpu_status() is None


def test_device_with_no_device_local_heap_listed_with_zero_total(fake_vulkan):
    """DEVICE_LOCAL 힙이 하나도 없는 장치(드문 구성)도 목록에서 빠지지 않고
    gpu_total=0으로 나열되어야 한다(현재 설계: max(default=0))."""
    dev = _discrete()
    dev["heaps"] = [(16384 * MB, False)]  # DEVICE_LOCAL 힙 없음
    fake_vulkan.devices = [dev]

    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert infos[0]["gpu_total"] == 0


def test_init_failure_returns_empty_and_records_reason(fake_vulkan):
    """회귀 재현: 초기화 실패가 조용히 삼켜져 '조용한 빈 리스트'가 됐다.
    실패 사유를 get_gpu_status()로 조회할 수 있어야 한다."""
    fake_vulkan.init_error = RuntimeError("vkCreateInstance 실패 (VkResult=-9)")

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    status = gpu_info.get_gpu_status()
    assert status is not None
    assert "VkResult=-9" in status


def test_status_cleared_after_recovery(fake_vulkan):
    """드라이버 로딩 지연 등 일시 실패 후 정상화되면 상태도 정상(None)으로 돌아와야 한다."""
    fake_vulkan.init_error = RuntimeError("Driver Not Loaded")
    gpu_info.get_all_vram_info()
    assert gpu_info.get_gpu_status() is not None

    fake_vulkan.init_error = None
    fake_vulkan.devices = [_discrete()]
    infos = gpu_info.get_all_vram_info()

    assert len(infos) == 1
    assert gpu_info.get_gpu_status() is None


def test_all_devices_failing_still_reports_reason(fake_vulkan):
    """GPU가 감지는 됐는데 전부 조회 실패면 '정상적으로 GPU 없음'과 구분돼야 한다."""
    fake_vulkan.devices = [RuntimeError("Unknown Error")]

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    assert gpu_info.get_gpu_status() is not None


def test_destroy_not_called_on_normal_path(fake_vulkan):
    """정상 조회 경로에서는 인스턴스를 파괴하지 않는다(생성은 최초 1회, 세션 유지)."""
    fake_vulkan.devices = [_discrete()]
    gpu_info.get_all_vram_info()
    gpu_info.get_all_vram_info()

    assert fake_vulkan.destroy_calls == 0
    # persistent-init 계약의 핵심: 2회 호출해도 인스턴스 생성은 최초 1회만.
    # (이 단언이 없으면 _ensure_instance의 "이미 준비됐으면 재호출 안 함" 가드를
    # 지워도 통과해버린다.)
    assert fake_vulkan.init_calls == 1


def test_reinit_after_query_failure(fake_vulkan):
    """실패 → _reset_instance()(destroy) → 다음 호출에서 재초기화 사이클을 검증한다."""
    fake_vulkan.devices = [_discrete()]
    fake_vulkan.enumerate_error = RuntimeError("device lost")

    infos = gpu_info.get_all_vram_info()

    assert infos == []
    assert fake_vulkan.init_calls == 1
    assert fake_vulkan.destroy_calls == 1  # 실패 시 인스턴스를 닫아 재초기화를 예약

    # 정상 동작으로 되돌린 뒤 다시 호출하면 재초기화되어 정상 목록을 반환해야 한다
    fake_vulkan.enumerate_error = None
    infos = gpu_info.get_all_vram_info()

    assert fake_vulkan.init_calls == 2
    assert len(infos) == 1
    assert infos[0]["gpu_name"] == "NVIDIA GeForce RTX 4090"


def test_import_failure_reports_reason(monkeypatch):
    """Vulkan 런타임 로드 실패 시에도 사용자에게 보여줄 사유가 있어야 한다."""
    monkeypatch.setattr(gpu_info, "_HAS_VULKAN", False)
    monkeypatch.setattr(gpu_info, "_VULKAN_IMPORT_ERROR",
                        "FileNotFoundError: Could not find module 'vulkan-1'",
                        raising=False)

    assert gpu_info.get_all_vram_info() == []
    status = gpu_info.get_gpu_status()
    assert status is not None
    assert "Could not find module" in status


def test_concurrent_calls_do_not_overlap(fake_vulkan, monkeypatch):
    """메인 서버는 이벤트 루프(monitoring·/hb/state)와 워밍업 스레드(onnx_device)가, 관리 서버는
    asyncio.to_thread 워커 여럿이 동시에 부른다 — 전역 세션 상태(Vulkan 인스턴스·PDH 쿼리)를 공유하므로
    한 번에 한 호출만 조회 구간에 들어가야 한다(2026-09-14 조사)."""
    import threading
    import time

    fake_vulkan.devices = [_discrete()]
    inside = 0
    overlap = []
    lock = threading.Lock()
    real_enumerate = gpu_info._enumerate_devices

    def slow_enumerate():
        nonlocal inside
        with lock:
            inside += 1
            overlap.append(inside)
        time.sleep(0.02)
        with lock:
            inside -= 1
        return real_enumerate()

    monkeypatch.setattr(gpu_info, "_enumerate_devices", slow_enumerate)
    results = []
    threads = [threading.Thread(target=lambda: results.append(gpu_info.get_all_vram_info()))
               for _ in range(4)]
    for t in threads:
        t.start()
    for t in threads:
        t.join()

    assert max(overlap) == 1
    assert fake_vulkan.init_calls == 1          # 인스턴스도 한 번만 만든다(경합 시 중복 생성·누수 없음)
    assert all(len(r) == 1 for r in results)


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


def test_build_info_exposes_uuid_and_driver_raw():
    """CUDA 가시성(GPU-<uuid>)·드라이버 판정 재료 — Vulkan deviceUUID와 driverVersion을 그대로 내보낸다."""
    import Core.hardware.gpu_info as gi
    raw = {"name": "RTX", "device_type": 2, "heaps": [(8 << 30, True)],
           "uuid": bytes(range(16)), "luid": None, "pci": None,
           "vendor_id": 0x10DE, "device_id": 0x2684, "driver_version": (580 << 22) | (88 << 14)}
    info = gi._build_info(0, raw)
    assert info["gpu_uuid"] == "00010203-0405-0607-0809-0a0b0c0d0e0f"
    assert info["gpu_driver_raw"] == (580 << 22) | (88 << 14)


def test_build_info_uuid_none_when_absent():
    import Core.hardware.gpu_info as gi
    raw = {"name": "X", "device_type": 2, "heaps": [(1 << 30, True)],
           "uuid": None, "luid": None, "pci": None, "vendor_id": 0, "device_id": 0}
    info = gi._build_info(0, raw)
    assert info["gpu_uuid"] is None and info["gpu_driver_raw"] == 0


def test_build_info_zero_uuid_is_none():
    """전부 0인 deviceUUID(매칭 키 없는 드라이버 등)는 유효한 UUID가 아니라
    '없음'으로 취급해야 한다 — 그대로 노출하면 CUDA_VISIBLE_DEVICES=GPU-00000000-...
    처럼 무의미한 값이 새 나갈 수 있다."""
    import Core.hardware.gpu_info as gi
    raw = {"name": "X", "device_type": 2, "heaps": [(1 << 30, True)],
           "uuid": bytes(16), "luid": None, "pci": None, "vendor_id": 0, "device_id": 0}
    info = gi._build_info(0, raw)
    assert info["gpu_uuid"] is None
