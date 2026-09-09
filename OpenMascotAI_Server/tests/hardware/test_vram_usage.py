# ──────────────────────────────────────────────────────────────────────────────
# tests/test_vram_usage.py
# Core.hardware.vram_usage — 플랫폼별 시스템 전체 VRAM 사용량 provider 테스트.
# OS API(PDH/NVML/sysfs) 경계 함수는 monkeypatch로 대체하고, 매칭·파싱 순수
# 로직을 검증한다. 실 OS 호출은 실 GPU 스모크로만 검증한다.
# ──────────────────────────────────────────────────────────────────────────────
from types import SimpleNamespace

import pytest

import Core.hardware.vram_usage as vram_usage

MB = 1024 ** 2


@pytest.fixture(autouse=True)
def _reset_provider_state(monkeypatch):
    """PDH/NVML 세션 전역 상태를 테스트마다 초기화한다 — 둘 다 최초 1회만 열고
    실패 시에만 재초기화하는 세션 패턴이라, 한 테스트에서 세션이 열리면
    monkeypatch가 자동으로 되돌리지 않는 모듈 전역 상태로 남는다."""
    monkeypatch.setattr(vram_usage, "_pdh", None, raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_QUERY", None, raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_COUNTER", None, raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_UNAVAILABLE", False, raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_COUNTER", None, raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_UNAVAILABLE", False, raising=False)
    monkeypatch.setattr(vram_usage, "_nvml", None, raising=False)
    monkeypatch.setattr(vram_usage, "_NVML_READY", False, raising=False)
    monkeypatch.setattr(vram_usage, "_NVML_UNAVAILABLE", False, raising=False)
    vram_usage._NVML_UUID_TO_HANDLE.clear()
    vram_usage._LAST_LOG.clear()


def test_luid_key_little_endian():
    """Vulkan deviceLUID는 리틀엔디안 8바이트(low DWORD 먼저). PDH 인스턴스명은
    luid_0x{High:08X}_0x{Low:08X} 순서다 (2026-07-31 실측으로 확인)."""
    assert vram_usage._luid_key(b"\x41\xf7\x00\x00\x00\x00\x00\x00") == (0, 0xF741)


def test_parse_pdh_instances_sums_phys_and_ignores_others():
    items = [
        ("luid_0x00000000_0x0000F741_phys_0", 100 * MB),
        ("luid_0x00000000_0x0000F741_phys_1", 50 * MB),
        ("luid_0x00000000_0x00010AEF_phys_0", 7 * MB),
        ("weird_instance_name", 999 * MB),
    ]

    by_luid = vram_usage._parse_pdh_instances(items)

    assert by_luid[(0, 0xF741)] == 150 * MB  # 같은 어댑터의 phys_N은 합산
    assert by_luid[(0, 0x10AEF)] == 7 * MB
    assert len(by_luid) == 2  # 형식이 다른 인스턴스는 무시


def test_valid_pdh_items_filters_by_cstatus():
    """PDH_CSTATUS_VALID_DATA(0)/NEW_DATA(1) 이외 상태(예: NO_INSTANCE)의 값은
    신뢰할 수 없으므로 걸러야 한다."""
    raw = [
        ("luid_0x00000000_0x0000F741_phys_0", 100 * MB, 0),          # VALID_DATA
        ("luid_0x00000000_0x0000F741_phys_1", 50 * MB, 1),           # NEW_DATA
        ("luid_0x00000000_0x00010AEF_phys_0", 999 * MB, 0x800007D5),  # NO_INSTANCE 등
    ]

    assert vram_usage._valid_pdh_items(raw) == [
        ("luid_0x00000000_0x0000F741_phys_0", 100 * MB),
        ("luid_0x00000000_0x0000F741_phys_1", 50 * MB),
    ]


def test_usage_windows_matches_by_luid(monkeypatch):
    monkeypatch.setattr(vram_usage, "_collect_pdh_values",
                        lambda: [("luid_0x00000000_0x0000F741_phys_0", 600 * MB)])
    devices = [
        {"luid": b"\x41\xf7\x00\x00\x00\x00\x00\x00", "uuid": None, "pci": None},
        {"luid": b"\xff\xff\x00\x00\x00\x00\x00\x00", "uuid": None, "pci": None},
        {"luid": None, "uuid": None, "pci": None},
    ]

    assert vram_usage._usage_windows(devices) == [600, None, None]


def test_usage_windows_collect_failure_returns_all_none(monkeypatch):
    monkeypatch.setattr(vram_usage, "_collect_pdh_values", lambda: None)

    assert vram_usage._usage_windows([{"luid": b"\x00" * 8, "uuid": None, "pci": None}]) == [None]


def test_ensure_pdh_caches_environment_failure_and_stops_retrying(monkeypatch):
    """PdhOpenQueryW가 rc!=0으로 실패하면(카운터셋 부재 등 환경 결함) 세션
    수명 동안 재시도하지 않아야 한다 — 안 그러면 1초 폴링마다 open/add/close를
    헛되이 반복한다(품질 검토 지적 사항)."""
    calls = SimpleNamespace(load=0, open=0)

    class FakePdhDll:
        def PdhOpenQueryW(self, *_a):
            calls.open += 1
            return 0x800007D2  # 임의의 실패 코드

        def PdhAddEnglishCounterW(self, *_a):
            raise AssertionError("PdhOpenQueryW가 실패하면 이후 호출되면 안 된다")

    def fake_load_pdh():
        calls.load += 1
        return FakePdhDll()

    monkeypatch.setattr(vram_usage, "_load_pdh", fake_load_pdh, raising=False)

    assert vram_usage._collect_pdh_values() is None
    assert vram_usage._collect_pdh_values() is None

    assert calls.load == 1  # 두 번째 호출은 _PDH_UNAVAILABLE 캐시로 즉시 포기해야 한다
    assert calls.open == 1


def test_parse_nvml_uuid():
    assert (vram_usage._parse_nvml_uuid("GPU-00010203-0405-0607-0809-0a0b0c0d0e0f")
            == bytes(range(16)))
    assert vram_usage._parse_nvml_uuid("MIG-00010203-0405-0607-0809-0a0b0c0d0e0f") is None
    assert vram_usage._parse_nvml_uuid("garbage") is None


def test_usage_linux_matches_nvml_then_sysfs(monkeypatch):
    monkeypatch.setattr(vram_usage, "_nvml_usage_by_uuid",
                        lambda: {bytes(range(16)): 2048 * MB})
    monkeypatch.setattr(vram_usage, "_amdgpu_usage_by_pci",
                        lambda: {"0000:0b:00.0": 512 * MB})
    devices = [
        {"uuid": bytes(range(16)), "luid": None, "pci": "0000:01:00.0"},  # NVIDIA: UUID 매칭
        {"uuid": b"\xaa" * 16, "luid": None, "pci": "0000:0b:00.0"},      # AMD: PCI 매칭
        {"uuid": None, "luid": None, "pci": "0000:02:00.0"},              # Intel 등: 미지원
    ]

    assert vram_usage._usage_linux(devices) == [2048, 512, None]


def _fake_nvml_module(calls, uuid_str, get_used):
    """nvmlInit/Shutdown 호출 횟수를 세는 가짜 pynvml 1-장치 모듈."""
    class FakeNVML:
        @staticmethod
        def nvmlInit():
            calls.init += 1

        @staticmethod
        def nvmlShutdown():
            calls.shutdown += 1

        @staticmethod
        def nvmlDeviceGetCount():
            return 1

        @staticmethod
        def nvmlDeviceGetHandleByIndex(i):
            return "handle0"

        @staticmethod
        def nvmlDeviceGetUUID(h):
            return uuid_str

        @staticmethod
        def nvmlDeviceGetMemoryInfo(h):
            return SimpleNamespace(used=get_used())

    return FakeNVML


def test_nvml_session_reused_across_calls(monkeypatch):
    """세션화 계약: UUID→핸들 매핑은 최초 1회만 구축되고, 이후 호출은
    nvmlInit을 다시 부르지 않는다 — 2026-07-18 재구조화에서 고친 "매 호출
    nvmlInit/nvmlShutdown 반복" 안티패턴이 재발하지 않아야 한다(품질 검토 지적)."""
    calls = SimpleNamespace(init=0, shutdown=0, memory_info=0)

    def get_used():
        calls.memory_info += 1
        return 1024 * MB

    fake = _fake_nvml_module(calls, "GPU-00010203-0405-0607-0809-0a0b0c0d0e0f", get_used)
    monkeypatch.setattr(vram_usage, "_import_pynvml", lambda: fake)

    vram_usage._nvml_usage_by_uuid()
    vram_usage._nvml_usage_by_uuid()

    assert calls.init == 1
    assert calls.shutdown == 0
    assert calls.memory_info == 2  # 매 폴링 메모리 조회 자체는 계속 일어난다


def test_nvml_reinit_after_query_failure(monkeypatch):
    """실패 → _reset_nvml()(shutdown) → 다음 호출에서 재초기화 사이클을 검증한다."""
    calls = SimpleNamespace(init=0, shutdown=0)
    state = SimpleNamespace(fail=True)

    def get_used():
        if state.fail:
            raise RuntimeError("GPU is lost")
        return 2048 * MB

    fake = _fake_nvml_module(calls, "GPU-00010203-0405-0607-0809-0a0b0c0d0e0f", get_used)
    monkeypatch.setattr(vram_usage, "_import_pynvml", lambda: fake)

    assert vram_usage._nvml_usage_by_uuid() == {}
    assert calls.init == 1
    assert calls.shutdown == 1  # 실패 시 세션을 닫아 재초기화를 예약

    state.fail = False
    out = vram_usage._nvml_usage_by_uuid()

    assert calls.init == 2
    assert out == {bytes(range(16)): 2048 * MB}


def test_nvml_import_failure_cached_and_not_retried(monkeypatch):
    """pynvml 미설치(ModuleNotFoundError 등)는 세션 수명 동안 캐시되어야 한다 —
    안 그러면 1초 폴링마다 무의미한 import를 반복한다(품질 재검토 지적)."""
    calls = SimpleNamespace(count=0)

    def boom():
        calls.count += 1
        raise ModuleNotFoundError("No module named 'pynvml'")

    monkeypatch.setattr(vram_usage, "_import_pynvml", boom)

    assert vram_usage._nvml_usage_by_uuid() == {}
    assert vram_usage._nvml_usage_by_uuid() == {}

    assert calls.count == 1  # 두 번째 호출은 _NVML_UNAVAILABLE로 즉시 포기해야 한다


def test_nvml_enumeration_failure_shuts_down_before_returning_false(monkeypatch):
    """nvmlInit 성공 후 장치 열거 중 예외가 나면 반드시 nvmlShutdown으로 짝을
    맞춰야 한다 — 안 그러면 init 성공 refcount가 누적된다(품질 재검토 지적)."""
    calls = SimpleNamespace(init=0, shutdown=0)

    class FakeNVML:
        @staticmethod
        def nvmlInit():
            calls.init += 1

        @staticmethod
        def nvmlShutdown():
            calls.shutdown += 1

        @staticmethod
        def nvmlDeviceGetCount():
            raise RuntimeError("enumeration failed")

    monkeypatch.setattr(vram_usage, "_import_pynvml", lambda: FakeNVML)

    assert vram_usage._nvml_usage_by_uuid() == {}

    assert calls.init == 1
    assert calls.shutdown == 1  # 실패해도 init과 짝을 맞춰 shutdown이 불려야 한다


def test_warn_once_relogs_after_clear():
    """_clear_log로 카테고리를 비우면 같은 메시지도 다시 로깅된다 — "실패→회복→
    재실패" 재발 시나리오에서 사용자가 재발을 알아채야 한다(품질 재검토 지적)."""
    logged = []

    class FakeLogger:
        def warning(self, msg):
            logged.append(msg)

    original_logger = vram_usage.logger
    vram_usage.logger = FakeLogger()
    try:
        vram_usage._warn_once("cat", "same message")
        vram_usage._warn_once("cat", "same message")  # dedup — 재로깅 안 됨
        vram_usage._clear_log("cat")
        vram_usage._warn_once("cat", "same message")  # clear 후 재발 → 재로깅
    finally:
        vram_usage.logger = original_logger

    assert logged == ["same message", "same message"]


def test_get_usage_mb_never_raises(monkeypatch):
    """provider가 어떤 예외를 내더라도 공용 API는 None 목록으로 강등해야 한다
    (1초 폴링 UI·서버 모니터링이 죽으면 안 된다)."""
    def boom(devices):
        raise RuntimeError("provider crashed")

    monkeypatch.setattr(vram_usage, "_usage_windows", boom)
    monkeypatch.setattr(vram_usage, "_usage_linux", boom)

    assert vram_usage.get_usage_mb([{}, {}]) == [None, None]


# ── 부하율(GPU Engine / NVML utilization / amdgpu gpu_busy_percent) ──────────
def test_parse_pdh_load_sums_per_engtype_then_takes_max_and_clamps():
    """GPU Engine 인스턴스: (luid, engtype)별로 pid·엔진을 합산한 뒤 engtype 중
    최댓값이 그 GPU의 부하다(작업 관리자 정의). 0~100으로 클램프."""
    items = [
        ("pid_100_luid_0x00000000_0x0000F741_phys_0_eng_0_engtype_3D", 30),
        ("pid_200_luid_0x00000000_0x0000F741_phys_0_eng_0_engtype_3D", 15),
        ("pid_100_luid_0x00000000_0x0000F741_phys_0_eng_3_engtype_Copy", 60),
        ("pid_100_luid_0x00000000_0x0000F741_phys_0_eng_5_engtype_Compute_0", 70),
        ("pid_100_luid_0x00000000_0x0000F741_phys_0_eng_6_engtype_Compute_0", 50),
        ("pid_300_luid_0x00000000_0x0000AAAA_phys_0_eng_0_engtype_3D", 999),
        ("not_a_gpu_engine_instance", 40),
    ]
    assert vram_usage._parse_pdh_load(items) == {
        (0x0, 0xF741): 100,   # Compute_0 합 120 → 클램프 100 (3D 45·Copy 60보다 큼)
        (0x0, 0xAAAA): 100,
    }


def test_parse_pdh_load_empty():
    assert vram_usage._parse_pdh_load([]) == {}


def test_ensure_pdh_adds_load_counter_and_survives_its_failure(monkeypatch):
    """부하 카운터(GPU Engine) 추가가 실패해도 메모리 카운터는 유효해야 하고,
    부하는 세션 동안 재시도하지 않는다."""
    added = []

    class FakePdhDll:
        def PdhOpenQueryW(self, _a, _b, query):
            query._obj.value = 1
            return 0

        def PdhAddEnglishCounterW(self, _q, path, _u, counter):
            added.append(path)
            if "GPU Engine" in path:
                return 0xC0000BB8  # PDH_CSTATUS_NO_OBJECT
            counter._obj.value = 2
            return 0

    monkeypatch.setattr(vram_usage, "_load_pdh", lambda: FakePdhDll(), raising=False)

    assert vram_usage._ensure_pdh() is True
    assert vram_usage._PDH_COUNTER is not None
    assert vram_usage._PDH_LOAD_COUNTER is None
    assert vram_usage._PDH_LOAD_UNAVAILABLE is True
    assert [p for p in added if "GPU Engine" in p] == [r"\GPU Engine(*)\Utilization Percentage"]
    # 두 번째 ensure는 이미 열린 쿼리를 재사용 — 카운터 추가를 반복하지 않는다
    assert vram_usage._ensure_pdh() is True
    assert len(added) == 2


def test_collect_pdh_load_values_reads_without_collecting(monkeypatch):
    """부하 배열은 같은 폴링의 PdhCollectQueryData 1회를 공유해야 한다 — 따로
    수집하면 비율 카운터 간격이 수 ms가 되어 값이 무의미하다."""
    monkeypatch.setattr(vram_usage, "_PDH_QUERY", object(), raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_COUNTER", object(), raising=False)
    monkeypatch.setattr(vram_usage, "_ensure_pdh", lambda: True)
    reads = []
    row = ("pid_1_luid_0x00000000_0x0000F741_phys_0_eng_0_engtype_3D", 42)
    monkeypatch.setattr(vram_usage, "_read_pdh_array",
                        lambda counter: reads.append(counter) or [row])
    assert vram_usage._collect_pdh_load_values() == [row]
    assert reads == [vram_usage._PDH_LOAD_COUNTER]


def test_collect_pdh_load_values_none_when_counter_missing(monkeypatch):
    monkeypatch.setattr(vram_usage, "_ensure_pdh", lambda: True)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_COUNTER", None, raising=False)
    assert vram_usage._collect_pdh_load_values() is None


@pytest.mark.parametrize("rc", [0xC0000BC6, 0xC0000BBA])
def test_read_pdh_array_no_data_yet_is_none_without_reset(monkeypatch, rc):
    """첫 수집 직후 비율 카운터는 PDH_INVALID_DATA 또는 PDH_CSTATUS_INVALID_DATA(실측) —
    장애가 아니므로 쿼리를 닫지 않는다(닫으면 매 폴링이 첫 수집이 되어 부하가 영원히 None)."""
    class FakePdhFirstCall:
        def PdhGetFormattedCounterArrayW(self, *_a):
            return rc

    class FakePdhSecondCall:
        """실측 형태: 크기 조회는 MORE_DATA로 통과하고 버퍼를 준 본 조회에서 코드가 난다."""
        def PdhGetFormattedCounterArrayW(self, _c, _f, size, _n, buf):
            if buf is None:
                size._obj.value = 64
                return vram_usage._PDH_MORE_DATA
            return rc

    resets = []
    monkeypatch.setattr(vram_usage, "_reset_pdh", lambda: resets.append(1))
    for fake in (FakePdhFirstCall(), FakePdhSecondCall()):
        monkeypatch.setattr(vram_usage, "_pdh", fake, raising=False)
        assert vram_usage._read_pdh_array(object()) is None
    assert resets == []


def test_load_windows_matches_by_luid(monkeypatch):
    monkeypatch.setattr(vram_usage, "_collect_pdh_load_values",
                        lambda: [("pid_1_luid_0x00000000_0x0000F741_phys_0_eng_0_engtype_3D", 37)])
    devices = [
        {"luid": b"\x41\xf7\x00\x00\x00\x00\x00\x00", "uuid": None, "pci": None},
        {"luid": None, "uuid": None, "pci": None},
    ]
    assert vram_usage._load_windows(devices) == [37, None]


def test_load_windows_none_when_no_data(monkeypatch):
    monkeypatch.setattr(vram_usage, "_collect_pdh_load_values", lambda: None)
    assert vram_usage._load_windows([{"luid": b"\x00" * 8, "uuid": None, "pci": None}]) == [None]


def test_load_linux_matches_nvml_then_sysfs(monkeypatch):
    monkeypatch.setattr(vram_usage, "_nvml_load_by_uuid", lambda: {b"\x01" * 16: 55})
    monkeypatch.setattr(vram_usage, "_amdgpu_load_by_pci", lambda: {"0000:0b:00.0": 12})
    devices = [
        {"uuid": b"\x01" * 16, "luid": None, "pci": None},
        {"uuid": None, "luid": None, "pci": "0000:0b:00.0"},
        {"uuid": None, "luid": None, "pci": None},
    ]
    assert vram_usage._load_linux(devices) == [55, 12, None]


def test_nvml_load_by_uuid_uses_utilization_rates(monkeypatch):
    h = object()
    monkeypatch.setattr(vram_usage, "_ensure_nvml", lambda: True)
    monkeypatch.setattr(vram_usage, "_NVML_UUID_TO_HANDLE", {b"\x02" * 16: h}, raising=False)
    monkeypatch.setattr(vram_usage, "_nvml",
                        SimpleNamespace(nvmlDeviceGetUtilizationRates=lambda hh: SimpleNamespace(gpu=73, memory=10)),
                        raising=False)
    assert vram_usage._nvml_load_by_uuid() == {b"\x02" * 16: 73}


def test_amdgpu_load_by_pci_reads_gpu_busy_percent(tmp_path, monkeypatch):
    card = tmp_path / "card0" / "device"
    card.mkdir(parents=True)
    (card / "gpu_busy_percent").write_text("41\n")
    monkeypatch.setattr(vram_usage.glob, "glob", lambda pattern: [str(card / "gpu_busy_percent")])
    monkeypatch.setattr(vram_usage.os.path, "realpath", lambda p: "/sys/devices/pci0000:00/0000:0b:00.0")
    assert vram_usage._amdgpu_load_by_pci() == {"0000:0b:00.0": 41}


def test_get_metrics_returns_usage_and_load(monkeypatch):
    monkeypatch.setattr(vram_usage, "_IS_WINDOWS", True, raising=False)
    monkeypatch.setattr(vram_usage, "_usage_windows", lambda d: [600, None])
    monkeypatch.setattr(vram_usage, "_load_windows", lambda d: [37, None])
    devices = [{"luid": b"\x00" * 8, "uuid": None, "pci": None}, {"luid": None, "uuid": None, "pci": None}]
    assert vram_usage.get_metrics(devices) == ([600, None], [37, None])
    assert vram_usage.get_usage_mb(devices) == [600, None]


def test_get_metrics_never_raises(monkeypatch):
    def boom(_d):
        raise RuntimeError("x")
    monkeypatch.setattr(vram_usage, "_usage_windows", boom)
    monkeypatch.setattr(vram_usage, "_usage_linux", boom)
    monkeypatch.setattr(vram_usage, "_load_windows", boom, raising=False)
    monkeypatch.setattr(vram_usage, "_load_linux", boom, raising=False)
    assert vram_usage.get_metrics([{"luid": None, "uuid": None, "pci": None}]) == ([None], [None])
