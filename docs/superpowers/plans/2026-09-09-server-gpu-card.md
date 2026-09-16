# 서버 그래픽카드 카드 구현 계획 (2026-09-09)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 설정 → 서버 탭의 GPU 표시를 "서버 그래픽카드" 카드로 옮겨 배치·색을 고치고, 서버가 GPU 부하율과 용도 태그(LLM·TTS·감정분석·ASR)를 함께 보내 클라가 두 줄 행으로 보여 준다. 스펙: `docs/superpowers/specs/2026-09-09-server-gpu-card-design.md`.

**Architecture:** 서버는 기존 `vram_usage`(PDH/NVML/sysfs) 제공자에 부하 조회를 더해 `get_metrics`로 사용량·부하를 한 번에 내고, 순수 모듈 `gpu_roles`가 설정에서 용도 태그를 계산하며, `gpu_report`가 둘을 합쳐 `monitoring`·`/hb/state` 응답에 싣는다. 클라는 `GpuCardFormat`(순수 포맷)·`GpuVramItemUI`(행)·`SaveController`(풀링)로 그리고, `ServerGpuCardBaker`가 카드·행 프리팹·배선을 씬에 굽는다.

**Tech Stack:** Python 3(FastAPI, ctypes PDH, pynvml), pytest / Unity 6000.3(uGUI, TextMeshPro, JsonUtility), NUnit EditMode.

**검증 명령(공통):**
- 서버 테스트: `cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests -q`
- 클라 EditMode(새 .cs 파일은 Unity가 컴파일해야 하므로 dotnet build로는 부족): 
  `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -runTests -testPlatform EditMode -testResults "$TEMP/omai_editmode.xml" -logFile "$TEMP/omai_editmode.log"` → 기준선 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`)만 허용. **에디터가 프로젝트를 열고 있으면 안 된다.**
- 클라 베이크: 같은 Unity.exe에 `-batchmode -quit -executeMethod OpenMascotAI.EditorTools.ServerGpuCardBaker.Bake -logFile "$TEMP/omai_bake.log"`.

**커밋 규약:** 메시지 끝에 항상 다음 두 줄.
```
Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_016MzURqv9VzLjMCV3t84JiV
```

---

## 파일 구조

서버(`OpenMascotAI_Server/`):
- Modify `Core/hardware/vram_usage.py` — PDH 부하 카운터·`_parse_pdh_load`·`_read_pdh_array`·`_load_windows`·`_load_linux`·`get_metrics`.
- Modify `Core/hardware/gpu_info.py` — `gpu_load` 필드.
- Create `Core/hardware/gpu_roles.py` — 용도 태그 순수 계산.
- Create `Core/server/gpu_report.py` — `build_report`·`gpu_report`.
- Modify `Core/server/ws_loop.py`, `Core/server/app.py` — 응답 조립.
- Tests: `tests/hardware/test_vram_usage.py`, `tests/hardware/test_vram_info.py`(픽스처), `tests/hardware/test_gpu_roles.py`(신규), `tests/server/test_gpu_report.py`(신규), `tests/server/test_ws_loop.py`.

클라(`OpenMascotAI_Client/Assets/`):
- Create `Scripts/OpenMascotAI/Layout/GpuCardFormat.cs` — 순수 포맷.
- Modify `Scripts/OpenMascotAI/Server/ServerStatus.cs` — `gpu_load`·`gpu_roles`·`auto_roles`.
- Modify `Scripts/OpenMascotAI/GUI/GpuVramItemUI.cs` — 세 TMP 채우기.
- Modify `Scripts/OpenMascotAI/Server/SettingController.cs` — `gpuAutoNote` 필드.
- Modify `Scripts/OpenMascotAI/Server/SaveController.cs` — 풀링·안내 줄.
- Modify `Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs` — 호출부.
- Create `Scripts/OpenMascotAI/Editor/ServerGpuCardBaker.cs` — 카드·프리팹·배선·SelfCheck.
- Tests: `Tests/EditMode/Layout/GpuCardFormatTests.cs`(신규).
- 재베이크 산출물: `Scenes/MainScene.unity`, `Prefabs/Vram.prefab`.

---

### Task 1: PDH 부하 파싱·읽기 (Windows)

**Files:**
- Modify: `OpenMascotAI_Server/Core/hardware/vram_usage.py`
- Test: `OpenMascotAI_Server/tests/hardware/test_vram_usage.py`

- [ ] **Step 1: 실패 테스트 — `_parse_pdh_load`**

`tests/hardware/test_vram_usage.py` 끝에 추가:

```python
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
```

- [ ] **Step 2: 실패 확인**

Run: `cd OpenMascotAI_Server && /c/Users/USERNAME/.conda/envs/projectLucia/python.exe -m pytest tests/hardware/test_vram_usage.py -q -k parse_pdh_load`
Expected: FAIL — `AttributeError: module ... has no attribute '_parse_pdh_load'`

- [ ] **Step 3: 구현 — 파서·상수·전역**

`Core/hardware/vram_usage.py`의 `_LUID_RE` 정의 바로 아래에 추가:

```python
# GPU Engine 인스턴스명: pid_{N}_luid_0x{High}_0x{Low}_phys_{N}_eng_{N}_engtype_{종류}
_ENGTYPE_RE = re.compile(r"engtype_(\w+)$")
# 비율 카운터는 두 번째 수집부터 값이 있다 — 첫 수집 직후 배열 조회는 이 코드로 실패한다.
_PDH_INVALID_DATA = 0xC0000BC6


def _parse_pdh_load(items: List[Tuple[str, int]]) -> Dict[Tuple[int, int], int]:
    """PDH "GPU Engine / Utilization Percentage" 인스턴스 (이름, %) 목록 →
    {(High, Low): 부하 %}. (luid, engtype)별로 pid·엔진을 합산한 뒤 engtype 중
    최댓값을 취한다 — 작업 관리자의 GPU 전체 값과 같은 정의(엔진 전부를 더하면
    100을 넘는다). 결과는 0~100 정수. luid/engtype 형식이 아닌 이름은 무시."""
    by_key: Dict[Tuple[Tuple[int, int], str], int] = {}
    for name, value in items:
        m = _LUID_RE.search(name or "")
        e = _ENGTYPE_RE.search(name or "")
        if not m or not e:
            continue
        key = ((int(m.group(1), 16), int(m.group(2), 16)), e.group(1))
        by_key[key] = by_key.get(key, 0) + int(value)
    out: Dict[Tuple[int, int], int] = {}
    for (luid, _engtype), total in by_key.items():
        out[luid] = max(out.get(luid, 0), min(100, max(0, int(round(total)))))
    return out
```

`_PDH_COUNTER = None` 아래에 전역 추가:

```python
_PDH_LOAD_COUNTER = None
# 부하 카운터(GPU Engine)만 못 다는 환경이면 부하만 포기하고 메모리는 계속 쓴다.
_PDH_LOAD_UNAVAILABLE = False
```

- [ ] **Step 4: 통과 확인**

Run: 같은 명령. Expected: 2 passed.

- [ ] **Step 5: 실패 테스트 — `_ensure_pdh`가 부하 카운터도 달고, 실패해도 메모리는 산다**

```python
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
```

`_reset_provider_state` 픽스처(파일 상단)에 두 줄 추가:

```python
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_COUNTER", None, raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_UNAVAILABLE", False, raising=False)
```

- [ ] **Step 6: 실패 확인**

Run: `... -k adds_load_counter` → FAIL (`_PDH_LOAD_COUNTER`가 설정되지 않거나 AttributeError).

- [ ] **Step 7: 구현 — `_ensure_pdh` 확장·`_reset_pdh`**

`_ensure_pdh`에서 `_pdh, _PDH_QUERY, _PDH_COUNTER = pdh, query, counter` 직전에 추가하고 `global` 선언에 `_PDH_LOAD_COUNTER, _PDH_LOAD_UNAVAILABLE`를 넣는다:

```python
        load_counter = None
        if not _PDH_LOAD_UNAVAILABLE:
            lc = ctypes.c_void_p()
            rc = pdh.PdhAddEnglishCounterW(query, r"\GPU Engine(*)\Utilization Percentage",
                                           0, ctypes.byref(lc))
            if rc == 0:
                load_counter = lc
            else:
                # 부하만 포기 — 메모리 카운터는 유효하므로 쿼리를 닫지 않는다
                _warn_once("pdh_load", f"GPU Engine 카운터 추가 실패 (0x{rc:08X}) — 부하율 미표시")
                _PDH_LOAD_UNAVAILABLE = True
        _PDH_LOAD_COUNTER = load_counter
```

`_reset_pdh`의 `global`에 `_PDH_LOAD_COUNTER`를 추가하고 마지막에 `_PDH_LOAD_COUNTER = None`.

- [ ] **Step 8: 통과 확인**

Run: `... -k adds_load_counter` → PASS. 전체 파일도: `pytest tests/hardware/test_vram_usage.py -q` → 전부 PASS.

- [ ] **Step 9: 실패 테스트 — `_read_pdh_array`·`_collect_pdh_load_values`**

```python
def test_collect_pdh_load_values_reads_without_collecting(monkeypatch):
    """부하 배열은 같은 폴링의 PdhCollectQueryData 1회를 공유해야 한다 — 따로
    수집하면 비율 카운터 간격이 수 ms가 되어 값이 무의미하다."""
    monkeypatch.setattr(vram_usage, "_PDH_QUERY", object(), raising=False)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_COUNTER", object(), raising=False)
    monkeypatch.setattr(vram_usage, "_ensure_pdh", lambda: True)
    reads = []
    monkeypatch.setattr(vram_usage, "_read_pdh_array",
                        lambda counter: reads.append(counter) or [("pid_1_luid_0x00000000_0x0000F741_phys_0_eng_0_engtype_3D", 42)])
    assert vram_usage._collect_pdh_load_values() == [("pid_1_luid_0x00000000_0x0000F741_phys_0_eng_0_engtype_3D", 42)]
    assert reads == [vram_usage._PDH_LOAD_COUNTER]


def test_collect_pdh_load_values_none_when_counter_missing(monkeypatch):
    monkeypatch.setattr(vram_usage, "_ensure_pdh", lambda: True)
    monkeypatch.setattr(vram_usage, "_PDH_LOAD_COUNTER", None, raising=False)
    assert vram_usage._collect_pdh_load_values() is None


def test_read_pdh_array_invalid_data_is_none_without_reset(monkeypatch):
    """첫 수집 직후 비율 카운터는 PDH_INVALID_DATA — 장애가 아니므로 쿼리를 닫지 않는다."""
    class FakePdh:
        def PdhGetFormattedCounterArrayW(self, *_a):
            return vram_usage._PDH_INVALID_DATA
    monkeypatch.setattr(vram_usage, "_pdh", FakePdh(), raising=False)
    resets = []
    monkeypatch.setattr(vram_usage, "_reset_pdh", lambda: resets.append(1))
    assert vram_usage._read_pdh_array(object()) is None
    assert resets == []
```

- [ ] **Step 10: 실패 확인**

Run: `... -k "collect_pdh_load or read_pdh_array"` → FAIL (AttributeError).

- [ ] **Step 11: 구현 — 배열 읽기 분리**

`_collect_pdh_values`를 다음 셋으로 바꾼다(기존 본문의 배열 읽기 부분을 `_read_pdh_array`로 옮김):

```python
def _read_pdh_array(counter) -> Optional[List[Tuple[str, int]]]:
    """직전 PdhCollectQueryData 결과에서 한 카운터의 인스턴스 배열을 읽는다
    (수집은 하지 않는다). PDH_INVALID_DATA(비율 카운터의 첫 수집)는 None이되
    장애가 아니므로 쿼리를 닫지 않는다. 그 외 실패는 None + 재초기화."""
    try:
        buf_size = ctypes.c_ulong(0)
        item_count = ctypes.c_ulong(0)
        rc = _pdh.PdhGetFormattedCounterArrayW(
            counter, _PDH_FMT_LARGE, ctypes.byref(buf_size),
            ctypes.byref(item_count), None)
        if rc == _PDH_INVALID_DATA:
            return None
        if rc != _PDH_MORE_DATA:
            raise RuntimeError(f"PdhGetFormattedCounterArrayW 크기 조회 실패 (0x{rc:08X})")
        buf = (ctypes.c_byte * buf_size.value)()
        rc = _pdh.PdhGetFormattedCounterArrayW(
            counter, _PDH_FMT_LARGE, ctypes.byref(buf_size),
            ctypes.byref(item_count), buf)
        if rc != 0:
            raise RuntimeError(f"PdhGetFormattedCounterArrayW 실패 (0x{rc:08X})")
        items = ctypes.cast(buf, ctypes.POINTER(_PDH_FMT_COUNTERVALUE_ITEM_W))
        raw = [(items[i].szName, int(items[i].FmtValue.largeValue),
                int(items[i].FmtValue.CStatus))
               for i in range(item_count.value)]
        result = _valid_pdh_items(raw)
        _clear_log("pdh_collect")
        return result
    except Exception as e:
        _warn_once("pdh_collect", f"PDH 수집 실패: {e}")
        _reset_pdh()
        return None


def _collect_pdh_values() -> Optional[List[Tuple[str, int]]]:
    """카운터를 1회 수집해 메모리 카운터의 (인스턴스명, 바이트값) 목록을 돌려준다.
    실패는 None. 한 폴링의 수집은 여기 한 번뿐이다 — 부하 배열은
    _collect_pdh_load_values가 이 수집 결과를 그대로 읽는다."""
    if not _ensure_pdh():
        return None
    try:
        if _pdh.PdhCollectQueryData(_PDH_QUERY) != 0:
            raise RuntimeError("PdhCollectQueryData 실패")
    except Exception as e:
        _warn_once("pdh_collect", f"PDH 수집 실패: {e}")
        _reset_pdh()
        return None
    return _read_pdh_array(_PDH_COUNTER)


def _collect_pdh_load_values() -> Optional[List[Tuple[str, int]]]:
    """직전 수집의 GPU Engine 부하 배열(인스턴스명, %). 카운터가 없으면 None."""
    if not _ensure_pdh() or _PDH_LOAD_COUNTER is None:
        return None
    return _read_pdh_array(_PDH_LOAD_COUNTER)
```

- [ ] **Step 12: 통과 확인**

Run: `pytest tests/hardware/test_vram_usage.py -q` → 전부 PASS (기존 `test_ensure_pdh_caches_environment_failure_and_stops_retrying` 포함).

- [ ] **Step 13: 실패 테스트 — `_load_windows`**

```python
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
```

- [ ] **Step 14: 실패 확인 → 구현**

`_usage_windows` 바로 아래에:

```python
def _load_windows(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    values = _collect_pdh_load_values()
    if values is None:
        return [None] * len(devices)
    by_luid = _parse_pdh_load(values)
    out: List[Optional[int]] = []
    for d in devices:
        luid = d.get("luid")
        key = _luid_key(luid) if luid else None
        out.append(by_luid.get(key) if key is not None else None)
    return out
```

Run: `... -k load_windows` → PASS.

- [ ] **Step 15: 커밋**

```bash
cd OpenMascotAI_Server && git add Core/hardware/vram_usage.py tests/hardware/test_vram_usage.py
git commit -m "feat(hardware): PDH GPU Engine 부하 카운터 — 수집 1회 공유·engtype 최댓값·INVALID_DATA 무해 처리 (서버 그래픽카드 §3-1)"
```

---

### Task 2: Linux 부하 제공자 + `get_metrics`

**Files:**
- Modify: `OpenMascotAI_Server/Core/hardware/vram_usage.py`
- Test: `OpenMascotAI_Server/tests/hardware/test_vram_usage.py`

- [ ] **Step 1: 실패 테스트**

```python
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
    class Handle: pass
    h = Handle()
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
```

`from types import SimpleNamespace`가 파일 상단에 이미 있다(확인: `grep -n SimpleNamespace tests/hardware/test_vram_usage.py`). 없으면 추가.

- [ ] **Step 2: 실패 확인**

Run: `pytest tests/hardware/test_vram_usage.py -q -k "load_linux or nvml_load or amdgpu_load or get_metrics"` → FAIL (AttributeError).

- [ ] **Step 3: 구현**

`_amdgpu_usage_by_pci` 아래에 추가:

```python
def _nvml_load_by_uuid() -> Dict[bytes, int]:
    """NVIDIA: NVML 부하율 {deviceUUID: %}. 세션은 _nvml_usage_by_uuid와 공유."""
    if not _ensure_nvml():
        return {}
    try:
        result = {uuid: int(_nvml.nvmlDeviceGetUtilizationRates(h).gpu)
                  for uuid, h in _NVML_UUID_TO_HANDLE.items()}
        _clear_log("nvml_load")
        return result
    except Exception as e:
        _warn_once("nvml_load", f"NVML 부하율 조회 실패: {e}")
        return {}


def _amdgpu_load_by_pci() -> Dict[str, int]:
    """AMD(amdgpu): sysfs gpu_busy_percent → {PCI 주소: %}."""
    out: Dict[str, int] = {}
    for busy_path in glob.glob("/sys/class/drm/card*/device/gpu_busy_percent"):
        try:
            dev_dir = os.path.dirname(busy_path)
            pci = os.path.basename(os.path.realpath(dev_dir)).lower()
            with open(busy_path) as f:
                out[pci] = min(100, max(0, int(f.read().strip())))
        except Exception:
            continue
    return out


def _load_linux(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    nvml_by_uuid = _nvml_load_by_uuid()
    amd_by_pci = _amdgpu_load_by_pci()
    out: List[Optional[int]] = []
    for d in devices:
        uuid, pci = d.get("uuid"), d.get("pci")
        if uuid and uuid in nvml_by_uuid:
            out.append(nvml_by_uuid[uuid])
        elif pci and pci in amd_by_pci:
            out.append(amd_by_pci[pci])
        else:
            out.append(None)
    return out
```

`get_usage_mb`를 다음으로 교체(파일 상단 위치 그대로):

```python
def get_metrics(devices: List[Dict[str, Any]]) -> Tuple[List[Optional[int]], List[Optional[int]]]:
    """장치 매칭 키 목록 → (장치별 VRAM 사용량 MB 목록, 장치별 부하 % 목록).
    조회 불가 항목은 None. 예외는 밖으로 내지 않는다. Windows는 사용량 조회가
    PDH 수집 1회를 수행하고 부하는 그 수집을 그대로 읽으므로 **사용량 → 부하
    순서**를 지켜야 한다."""
    n = len(devices)
    try:
        if _IS_WINDOWS:
            usage = _usage_windows(devices)
        else:
            usage = _usage_linux(devices)
    except Exception as e:
        _warn_once("usage", f"VRAM 사용량 조회 실패: {e}")
        usage = [None] * n
    try:
        load = _load_windows(devices) if _IS_WINDOWS else _load_linux(devices)
    except Exception as e:
        _warn_once("load", f"GPU 부하 조회 실패: {e}")
        load = [None] * n
    return usage, load


def get_usage_mb(devices: List[Dict[str, Any]]) -> List[Optional[int]]:
    """호환용 — get_metrics의 사용량 부분."""
    return get_metrics(devices)[0]
```

파일 머리말 주석의 소스 목록에 한 줄 추가: `#  - 부하율: Windows PDH "\GPU Engine(*)\Utilization Percentage"(engtype 최댓값) / Linux NVML utilization / AMD sysfs gpu_busy_percent`.

- [ ] **Step 4: 통과 확인**

Run: `pytest tests/hardware -q` → 전부 PASS(기존 `test_get_usage_mb_never_raises` 포함).

- [ ] **Step 5: 커밋**

```bash
git add Core/hardware/vram_usage.py tests/hardware/test_vram_usage.py
git commit -m "feat(hardware): GPU 부하율 제공자 — Linux NVML/amdgpu sysfs, get_metrics(사용량·부하 동시) (서버 그래픽카드 §3-1)"
```

---

### Task 3: `gpu_info`에 `gpu_load`

**Files:**
- Modify: `OpenMascotAI_Server/Core/hardware/gpu_info.py:355-420`
- Test: `OpenMascotAI_Server/tests/hardware/test_vram_info.py`

- [ ] **Step 1: 픽스처 갱신 + 실패 테스트**

`tests/hardware/test_vram_info.py`의 가짜 provider(75~86행 부근)를 `get_metrics`도 제공하도록 바꾼다:

```python
    def get_usage_mb(keys):
        state.usage_keys.append(keys)
        if state.usages is None:
            return [None] * len(keys)
        return list(state.usages)

    def get_metrics(keys):
        loads = getattr(state, "loads", None)
        usage = get_usage_mb(keys)
        return usage, (list(loads) if loads is not None else [None] * len(keys))

    monkeypatch.setattr(gpu_info, "vram_usage",
                        SimpleNamespace(get_usage_mb=get_usage_mb, get_metrics=get_metrics), raising=False)
```

테스트 추가:

```python
def test_get_all_vram_info_fills_gpu_load(fake_env):
    fake_env.usages = [1024]
    fake_env.loads = [37]
    infos = gpu_info.get_all_vram_info()
    assert infos[0]["gpu_load"] == 37


def test_get_all_vram_info_gpu_load_none_when_unavailable(fake_env):
    fake_env.usages = [1024]
    infos = gpu_info.get_all_vram_info()
    assert infos[0]["gpu_load"] is None
```

(픽스처 이름은 파일의 실제 이름을 따른다 — `grep -n "def .*fixture\|@pytest.fixture" -A2 tests/hardware/test_vram_info.py`로 확인해 `fake_env` 자리에 그 이름을 쓴다. 기존 테스트가 `state.usages = [...]` 식으로 쓰는 객체가 그것이다.)

- [ ] **Step 2: 실패 확인**

Run: `pytest tests/hardware/test_vram_info.py -q -k gpu_load` → FAIL (`KeyError: 'gpu_load'`).

- [ ] **Step 3: 구현**

`_build_info` 반환 dict의 `"gpu_used": None,` 다음 줄에 `"gpu_load": None,` 추가(docstring에 "gpu_load는 부하 %(0~100), 측정 불가 None — vram_usage.get_metrics가 채운다" 한 줄).

`get_all_vram_info`의 사용량 채우기를 교체:

```python
        if infos:
            keys = [{"uuid": r.get("uuid"), "luid": r.get("luid"), "pci": r.get("pci")}
                    for r in raws]
            usage, load = vram_usage.get_metrics(keys)
            for info, used, pct in zip(infos, usage, load):
                info["gpu_used"] = used
                info["gpu_load"] = pct
```

- [ ] **Step 4: 통과 확인**

Run: `pytest tests/hardware -q` → 전부 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Core/hardware/gpu_info.py tests/hardware/test_vram_info.py
git commit -m "feat(hardware): gpu_info 항목에 gpu_load(부하 %) 추가"
```

---

### Task 4: 용도 태그 순수 모듈 `gpu_roles`

**Files:**
- Create: `OpenMascotAI_Server/Core/hardware/gpu_roles.py`
- Test: `OpenMascotAI_Server/tests/hardware/test_gpu_roles.py`

- [ ] **Step 1: 실패 테스트**

```python
# tests/hardware/test_gpu_roles.py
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


def test_requests_from_config_reads_server_config_sections():
    cfg = SimpleNamespace(
        LLM=SimpleNamespace(GPU_INDEX="0,1"),
        TTS=SimpleNamespace(TTS_MODE=1, TTS_GPU_INDEX=1),
        FILTER=SimpleNamespace(FILTER_USE_GPU=False, FILTER_GPU_INDEX=-1),
        ASR=SimpleNamespace(ASR_ENABLED=True, ASR_GPU_INDEX=-1))
    assert gr.requests_from_config(cfg) == [(gr.ROLE_LLM, 0), (gr.ROLE_LLM, 1), (gr.ROLE_TTS, 1), (gr.ROLE_ASR, None)]
```

- [ ] **Step 2: 실패 확인**

Run: `pytest tests/hardware/test_gpu_roles.py -q` → FAIL (ModuleNotFoundError).

- [ ] **Step 3: 구현**

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/hardware/gpu_roles.py
# 어느 GPU를 어떤 기능(LLM·TTS·감정분석·ASR)이 쓰는지 — 설정값만으로 계산하는
# 순수 모듈(스펙 2026-09-09 서버 그래픽카드 §3-2). 실제 자식 프로세스가 잡은
# 장치를 묻지 않는다: 지정 인덱스(0 이상)는 그 GPU, 자동(-1)은 GPU가 1장일 때만
# 그 GPU에 확정하고 2장 이상이면 auto 목록으로 따로 낸다(틀린 GPU에 붙이지 않는다).
# 태그 문자열은 클라이언트가 가공 없이 그대로 잇는다.
# ──────────────────────────────────────────────────────────────────────────────
from typing import Any, Dict, List, Optional, Tuple

ROLE_LLM = "LLM"
ROLE_TTS = "TTS"
ROLE_EMOTION = "감정분석"
ROLE_ASR = "ASR"
ROLE_ORDER = (ROLE_LLM, ROLE_TTS, ROLE_EMOTION, ROLE_ASR)

Request = Tuple[str, Optional[int]]   # (역할, 지정 gpu_id / None=자동)


def _parse_csv(csv: str) -> List[int]:
    """LLM.GPU_INDEX CSV → 순서 보존·중복 제거·비정수 무시 (backend_select._resolve_csv와 같은 규칙)."""
    seen: List[int] = []
    for token in str(csv or "").split(","):
        token = token.strip()
        if not token.lstrip("-").isdigit():
            continue
        idx = int(token)
        if idx < 0 or idx in seen:
            continue
        seen.append(idx)
    return seen


def _auto(idx: Any) -> Optional[int]:
    try:
        i = int(idx)
    except (TypeError, ValueError):
        return None
    return i if i >= 0 else None


def role_requests(llm_csv: str, tts_mode: int, tts_idx: int, filter_gpu: bool, filter_idx: int,
                  asr_on: bool, asr_idx: int) -> List[Request]:
    """설정값 → (역할, 지정 인덱스) 목록. 꺼진 기능(TTS_MODE≠1, FILTER_USE_GPU False,
    ASR_ENABLED False)은 GPU를 안 쓰므로 빠진다."""
    out: List[Request] = [(ROLE_LLM, i) for i in _parse_csv(llm_csv)]
    if int(tts_mode) == 1:
        out.append((ROLE_TTS, _auto(tts_idx)))
    if bool(filter_gpu):
        out.append((ROLE_EMOTION, _auto(filter_idx)))
    if bool(asr_on):
        out.append((ROLE_ASR, _auto(asr_idx)))
    return out


def requests_from_config(cfg) -> List[Request]:
    """server_config 모듈(또는 같은 모양의 객체)에서 role_requests 인자를 뽑는다."""
    return role_requests(
        llm_csv=getattr(cfg.LLM, "GPU_INDEX", ""),
        tts_mode=getattr(cfg.TTS, "TTS_MODE", 0),
        tts_idx=getattr(cfg.TTS, "TTS_GPU_INDEX", -1),
        filter_gpu=getattr(cfg.FILTER, "FILTER_USE_GPU", False),
        filter_idx=getattr(cfg.FILTER, "FILTER_GPU_INDEX", -1),
        asr_on=getattr(cfg.ASR, "ASR_ENABLED", False),
        asr_idx=getattr(cfg.ASR, "ASR_GPU_INDEX", -1))


def assign_roles(requests: List[Request], gpu_ids: List[int]) -> Tuple[Dict[int, List[str]], List[str]]:
    """→ ({gpu_id: [태그...]} (모든 gpu_id 키 존재), 자동인데 확정 못 한 태그 목록).
    태그 순서는 ROLE_ORDER 고정, 같은 GPU에 같은 역할은 한 번만. 목록에 없는
    지정 인덱스는 버린다(기동 쪽이 이미 경고했다)."""
    by_gpu: Dict[int, set] = {g: set() for g in gpu_ids}
    auto: set = set()
    for role, idx in requests:
        if idx is None:
            if len(gpu_ids) == 1:
                by_gpu[gpu_ids[0]].add(role)
            else:
                auto.add(role)
        elif idx in by_gpu:
            by_gpu[idx].add(role)
    ordered = {g: [r for r in ROLE_ORDER if r in roles] for g, roles in by_gpu.items()}
    return ordered, [r for r in ROLE_ORDER if r in auto]
```

- [ ] **Step 4: 통과 확인**

Run: `pytest tests/hardware/test_gpu_roles.py -q` → 8 passed.

- [ ] **Step 5: 커밋**

```bash
git add Core/hardware/gpu_roles.py tests/hardware/test_gpu_roles.py
git commit -m "feat(hardware): gpu_roles — 설정값으로 GPU별 용도 태그(LLM·TTS·감정분석·ASR) 계산, 자동은 1장일 때만 확정 (§3-2)"
```

---

### Task 5: `gpu_report` + `monitoring`·`/hb/state` 응답

**Files:**
- Create: `OpenMascotAI_Server/Core/server/gpu_report.py`
- Modify: `OpenMascotAI_Server/Core/server/ws_loop.py:21,97`
- Modify: `OpenMascotAI_Server/Core/server/app.py:38,216`
- Test: `OpenMascotAI_Server/tests/server/test_gpu_report.py`, `tests/server/test_ws_loop.py`

- [ ] **Step 1: 실패 테스트**

```python
# tests/server/test_gpu_report.py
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
    assert rep["gpus"][0]["gpu_load"] == 5 and rep["gpus"][1]["gpu_load"] is None
    assert gpus[0].get("gpu_roles") is None   # 입력 dict를 변형하지 않는다


def test_build_report_empty():
    assert gpu_report.build_report([], [(gr.ROLE_LLM, 0)]) == {"gpus": [], "auto_roles": []}


def test_gpu_report_uses_gpu_info_and_config(monkeypatch):
    monkeypatch.setattr(gpu_report, "get_all_vram_info", lambda: [{"gpu_id": 0, "gpu_name": "A", "gpu_used": 1, "gpu_total": 2, "gpu_load": None}])
    monkeypatch.setattr(gpu_report, "server_config", SimpleNamespace(
        LLM=SimpleNamespace(GPU_INDEX="0"), TTS=SimpleNamespace(TTS_MODE=1, TTS_GPU_INDEX=-1),
        FILTER=SimpleNamespace(FILTER_USE_GPU=False, FILTER_GPU_INDEX=-1),
        ASR=SimpleNamespace(ASR_ENABLED=False, ASR_GPU_INDEX=-1)))
    rep = gpu_report.gpu_report()
    assert rep["gpus"][0]["gpu_roles"] == ["LLM", "TTS"]   # 1장 → 자동 TTS 확정
    assert rep["auto_roles"] == []
```

`tests/server/test_ws_loop.py`의 `loop_env`에서 `get_all_vram_info` 패치 줄을 다음으로 바꾼다:

```python
    monkeypatch.setattr(ws_loop, "gpu_report", lambda: {"gpus": [{"gpu": 0}], "auto_roles": []})
```

그리고 `test_ping_monitoring_and_client_pong_answered_by_reader`에 단언 추가:

```python
    mon = next(m for m in ws.sent if m["op"] == "monitoring")
    assert mon["gpus"] == [{"gpu": 0}] and mon["auto_roles"] == []
```

- [ ] **Step 2: 실패 확인**

Run: `pytest tests/server/test_gpu_report.py tests/server/test_ws_loop.py -q` → FAIL (ModuleNotFoundError / AttributeError `gpu_report`).

- [ ] **Step 3: 구현**

```python
# Core/server/gpu_report.py
# monitoring op·/hb/state가 함께 쓰는 GPU 보고 조립(스펙 2026-09-09 서버 그래픽카드 §3-3):
# gpu_info(이름·VRAM·부하) + gpu_roles(용도 태그). 기존 필드는 그대로 두고
# gpu_roles/auto_roles만 덧붙이므로 구 클라이언트와 호환된다.
from typing import Any, Dict, List

import Core.runtime.server_config as server_config
from Core.hardware import gpu_roles
from Core.hardware.gpu_info import get_all_vram_info


def build_report(gpus: List[Dict[str, Any]], requests: List[gpu_roles.Request]) -> Dict[str, Any]:
    by_gpu, auto = gpu_roles.assign_roles(requests, [int(g["gpu_id"]) for g in gpus])
    out = [dict(g, gpu_roles=by_gpu.get(int(g["gpu_id"]), [])) for g in gpus]
    return {"gpus": out, "auto_roles": auto}


def gpu_report() -> Dict[str, Any]:
    return build_report(get_all_vram_info(), gpu_roles.requests_from_config(server_config))
```

`ws_loop.py`: `from Core.hardware.gpu_info import get_all_vram_info` → `from Core.server.gpu_report import gpu_report`; 97행을
`await websocket.send_json({"op": "monitoring", **gpu_report()})`.

`app.py`: import 줄을 `from Core.server.gpu_report import gpu_report`로 바꾸고(다른 곳에서 `get_all_vram_info`를 쓰는지 `grep -n get_all_vram_info Core/server/app.py`로 확인 — 216행뿐이어야 한다) `hb_state`를
`return JSONResponse({"ok": True, "active_count": len(manager.active), **gpu_report()})`.

- [ ] **Step 4: 통과 확인**

Run: `pytest tests -q` → 기존 기준선과 동일하게 통과(실패가 있으면 이 변경 전 main에서도 실패하는지 `git stash`로 대조).

- [ ] **Step 5: 커밋**

```bash
git add Core/server/gpu_report.py Core/server/ws_loop.py Core/server/app.py tests/server/test_gpu_report.py tests/server/test_ws_loop.py
git commit -m "feat(server): monitoring·/hb/state에 gpu_load·gpu_roles·auto_roles — gpu_report 공용 조립 (§3-3)"
```

---

### Task 6: 클라 순수 포맷 `GpuCardFormat`

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/GpuCardFormat.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/GpuCardFormatTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class GpuCardFormatTests
    {
        [Test] public void Title_JoinsIdAndName() => Assert.AreEqual("GPU 0 · NVIDIA RTX A6000", GpuCardFormat.Title(0, "NVIDIA RTX A6000"));
        [Test] public void Title_EmptyName() => Assert.AreEqual("GPU 1", GpuCardFormat.Title(1, ""));

        [Test] public void Usage_GbOneDecimalWithLoad() => Assert.AreEqual("44.8 / 47.4 GB · 부하 37%", GpuCardFormat.Usage(45830, 48565, 37));
        [Test] public void Usage_OmitsLoadWhenNegative() => Assert.AreEqual("44.8 / 47.4 GB", GpuCardFormat.Usage(45830, 48565, -1));
        [Test] public void Usage_UnknownUsed() => Assert.AreEqual("? / 24.0 GB · 부하 4%", GpuCardFormat.Usage(-1, 24576, 4));
        [Test] public void Usage_ZeroTotal() => Assert.AreEqual("? / ? GB", GpuCardFormat.Usage(-1, 0, -1));

        [Test] public void Roles_Joined() => Assert.AreEqual("LLM · TTS · 감정분석", GpuCardFormat.Roles(new[] { "LLM", "TTS", "감정분석" }));
        [Test] public void Roles_EmptyOrNull()
        {
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(new string[0]));
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(null));
        }

        [Test] public void AutoNote_Joined() => Assert.AreEqual("자동 선택(기본 GPU): TTS · ASR", GpuCardFormat.AutoNote(new[] { "TTS", "ASR" }));
        [Test] public void AutoNote_EmptyOrNull()
        {
            Assert.AreEqual("", GpuCardFormat.AutoNote(new string[0]));
            Assert.AreEqual("", GpuCardFormat.AutoNote(null));
        }

        [Test] public void JsonUtility_NullOrMissingInt_KeepsDefault()
        {
            // 서버가 gpu_load: null을 보내거나(측정 불가) 구 서버가 필드를 안 보내면 기본값 -1이 남아야 한다 — 이 계약 위에 Usage(load<0 생략)가 서 있다.
            var a = UnityEngine.JsonUtility.FromJson<Probe>("{\"gpu_load\":null,\"gpu_roles\":null}");
            var b = UnityEngine.JsonUtility.FromJson<Probe>("{}");
            var c = UnityEngine.JsonUtility.FromJson<Probe>("{\"gpu_load\":37,\"gpu_roles\":[\"LLM\"]}");
            Assert.AreEqual(-1, a.gpu_load); Assert.IsNull(a.gpu_roles);
            Assert.AreEqual(-1, b.gpu_load); Assert.IsNull(b.gpu_roles);
            Assert.AreEqual(37, c.gpu_load); Assert.AreEqual("LLM", c.gpu_roles[0]);
        }

        [System.Serializable] class Probe { public int gpu_load = -1; public string[] gpu_roles; }
    }
}
```

(`45830/1024 = 44.756 → "44.8"`, `48565/1024 = 47.43 → "47.4"`. 스펙 예시의 45.8/48.6은 10진 GB였다 — 여기서는 1024 기준으로 확정한다. 스펙 §2 단위 행에 "1024 기준" 문구를 덧붙인다.)

- [ ] **Step 2: 구현**

```csharp
using System.Globalization;

namespace OpenMascotAI.Layout
{
    /// <summary>서버 그래픽카드 카드 문자열 포맷(스펙 2026-09-09 §4-2) — 순수 함수, EditMode 테스트 대상.
    /// 서버가 못 준 값은 음수(-1)로 온다(JsonUtility가 null/누락을 기본값으로 남김).</summary>
    public static class GpuCardFormat
    {
        public const string NoRoles = "사용 중인 기능 없음";
        public const string WaitingForServer = "서버 연결 후 표시됩니다";
        const string Sep = " · ";

        public static string Title(int id, string name)
            => string.IsNullOrEmpty(name) ? "GPU " + id : "GPU " + id + Sep + name;

        /// <summary>"44.8 / 47.4 GB · 부하 37%". used&lt;0 → "?", total&lt;=0 → "?", load&lt;0 → 부하 생략. GB는 1024 기준 소수 1자리.</summary>
        public static string Usage(int usedMb, int totalMb, int loadPct)
        {
            string used = usedMb < 0 ? "?" : Gb(usedMb);
            string total = totalMb <= 0 ? "?" : Gb(totalMb);
            string s = used + " / " + total + " GB";
            return loadPct < 0 ? s : s + Sep + "부하 " + loadPct + "%";
        }

        public static string Roles(string[] roles)
            => roles == null || roles.Length == 0 ? NoRoles : string.Join(Sep, roles);

        public static string AutoNote(string[] autoRoles)
            => autoRoles == null || autoRoles.Length == 0 ? "" : "자동 선택(기본 GPU): " + string.Join(Sep, autoRoles);

        static string Gb(int mb) => (mb / 1024f).ToString("F1", CultureInfo.InvariantCulture);
    }
}
```

- [ ] **Step 3: EditMode 테스트 실행**

Run: 공통 EditMode 명령. 결과 XML에서 `grep -o '<test-case [^>]*GpuCardFormat[^>]*result="[A-Za-z]*"' "$TEMP/omai_editmode.xml"` → 전부 `Passed`. 기준선 실패 1건 외 없음.

- [ ] **Step 4: 스펙 단위 문구 보강 + 커밋**

스펙 §2 "단위" 행을 `GB 소수 1자리, 1024 기준 ("44.8 / 47.4 GB")`로 고친다.

```bash
cd OpenMascotAI_Client && git add Assets/Scripts/OpenMascotAI/Layout/GpuCardFormat.cs Assets/Scripts/OpenMascotAI/Layout/GpuCardFormat.cs.meta Assets/Tests/EditMode/Layout/GpuCardFormatTests.cs Assets/Tests/EditMode/Layout/GpuCardFormatTests.cs.meta ../docs/superpowers/specs/2026-09-09-server-gpu-card-design.md
git commit -m "feat(layout): GpuCardFormat — GPU 행 제목/사용량·부하/용도/자동 안내 포맷 + JsonUtility null 계약 테스트 (§4-2)"
```

(.meta는 Unity 배치 실행이 생성한다. 없으면 EditMode 실행 후 다시 `git add`.)

---

### Task 7: 프로토콜 모델·행 UI·풀링·호출부 (런타임)

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs:73-88,225`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GpuVramItemUI.cs` (전면)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SettingController.cs:31-36`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SaveController.cs:143-179`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs:145-150`

- [ ] **Step 1: `ServerStatus.cs` — 필드 추가**

`GpuInfo`에:

```csharp
        [Tooltip("부하 %(0~100). 서버가 못 재면 null → JsonUtility가 기본값 -1을 남긴다(GpuCardFormat 계약)")]
        public int gpu_load = -1;

        [Tooltip("이 GPU를 쓰는 기능 태그(LLM·TTS·감정분석·ASR). 구 서버는 null")]
        public string[] gpu_roles;
```

`MonitoringPacket`:

```csharp
    [Serializable] public class MonitoringPacket { public string op; public string status; public GpuInfo[] gpus; public string[] auto_roles; }
```

- [ ] **Step 2: `GpuVramItemUI.cs` 전면 교체**

```csharp
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>서버 그래픽카드 카드의 GPU 한 행(Vram.prefab, ServerGpuCardBaker가 굽는다 — 스펙 2026-09-09 §4-3).
    /// 1줄: "GPU 0 · 이름" / "44.8 / 47.4 GB · 부하 37%", 2줄: 용도 태그. 색은 프리팹 토큰 고정 —
    /// 옛 80% 경고색 규칙은 LLM 서버가 모델을 올려 두는 정상 상태를 늘 붉게 만들어 삭제했다.</summary>
    public class GpuVramItemUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI usageText;
        [SerializeField] private TextMeshProUGUI rolesText;

        public void UpdateView(GpuInfo info)
        {
            if (titleText != null) titleText.text = GpuCardFormat.Title(info.gpu_id, info.gpu_name);
            if (usageText != null) usageText.text = GpuCardFormat.Usage(info.gpu_used, info.gpu_total, info.gpu_load);
            if (rolesText != null) rolesText.text = GpuCardFormat.Roles(info.gpu_roles);
        }
    }
}
```

(`ApplyDarkSkin`·`IsPlainBackdrop` 삭제 — 새 프리팹엔 배경 Image가 없다. 다른 호출부는 SaveController뿐이며 Step 4에서 함께 지운다. `grep -rn "ApplyDarkSkin" Assets/Scripts`로 0건 확인.)

- [ ] **Step 3: `SettingController.cs` — 안내 줄 필드**

`gpuInfoParent` 아래에:

```csharp
        [Tooltip("서버 그래픽카드 카드의 안내 줄(자동 선택 역할 / 서버 연결 대기) — ServerGpuCardBaker가 배선")]
        [SerializeField] private TMPro.TMP_Text gpuAutoNote;
        public TMPro.TMP_Text GpuAutoNote => gpuAutoNote;
```

- [ ] **Step 4: `SaveController.cs` — `OnMonitoringGuiServer` 교체**

```csharp
        /// <summary>서버 그래픽카드 카드 갱신(스펙 2026-09-09 §4-4). 행은 풀링(생성 순서 = 표시 순서, GpuList가 부모),
        /// 안내 줄은 자동 선택 역할이 있을 때·GPU가 0개일 때만 보인다.</summary>
        public void OnMonitoringGuiServer(GpuInfo[] gpus, string[] autoRoles)
        {
            gpus ??= System.Array.Empty<GpuInfo>();
            for (int i = _gpuPool.Count; i < gpus.Length; i++)
            {
                var go = Instantiate(_settingController.VramStatus, _settingController.GpuInfoParent);
                _gpuPool.Add(go.GetComponent<GpuVramItemUI>() ?? go.AddComponent<GpuVramItemUI>());
            }
            for (int i = 0; i < _gpuPool.Count; i++)
            {
                var item = _gpuPool[i]; if (item == null) continue;
                bool active = i < gpus.Length;
                if (item.gameObject.activeSelf != active) item.gameObject.SetActive(active);
                if (active) item.UpdateView(gpus[i]);
            }
            var note = _settingController.GpuAutoNote;
            if (note != null)
            {
                string text = gpus.Length == 0 ? OpenMascotAI.Layout.GpuCardFormat.WaitingForServer
                                               : OpenMascotAI.Layout.GpuCardFormat.AutoNote(autoRoles);
                note.text = text;
                note.gameObject.SetActive(text.Length > 0);
            }
        }
```

기존 메서드의 주석(ServerStatusText 소유권)은 위 XML 주석 아래 한 줄로 남긴다: `// 서버 상태 라벨은 ServerClient.SetConnectedStatus가 단독 소유한다(2026-08-21 리뷰) — 여기서 건드리지 않는다.`

- [ ] **Step 5: `ServerClient.Protocol.cs` — 호출부**

```csharp
            if (res != null) _saveController.OnMonitoringGuiServer(res.gpus, res.auto_roles);
```

(`gpus.Length > 0` 조건을 없앤다 — 0개도 "서버 연결 후 표시됩니다"를 그려야 한다.)

- [ ] **Step 6: 컴파일 확인**

Run: `cd OpenMascotAI_Client && dotnet build Assembly-CSharp.csproj -p:OutputPath="$TEMP/omai_build/" -nologo -v q 2>&1 | grep -E "error CS|오류 [0-9]+개"; rm -rf "$TEMP/omai_build"` → `오류 0개`. (`GpuCardFormat.cs`는 Task 6의 EditMode 실행으로 이미 Unity가 csproj에 넣었다. `error CS0103: GpuCardFormat`가 나오면 Unity 배치를 한 번 돌려 csproj를 재생성한 뒤 다시 빌드.)

- [ ] **Step 7: 커밋**

```bash
git add Assets/Scripts/OpenMascotAI/Server/ServerStatus.cs Assets/Scripts/OpenMascotAI/GUI/GpuVramItemUI.cs Assets/Scripts/OpenMascotAI/Server/SettingController.cs Assets/Scripts/OpenMascotAI/Server/SaveController.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs
git commit -m "feat(server-tab): GPU 행 런타임 — gpu_load/gpu_roles/auto_roles 수신, 두 줄 행 포맷, 80% 경고색·형제 인덱스 강제 삽입 제거 (§4-1·§4-4)"
```

---

### Task 8: `ServerGpuCardBaker` — 카드·행 프리팹·배선·SelfCheck

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/ServerGpuCardBaker.cs`
- 산출물: `Assets/Scenes/MainScene.unity`, `Assets/Prefabs/Vram.prefab`

- [ ] **Step 1: 베이커 작성**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정 → 서버 탭 "서버 그래픽카드" 카드 베이커(스펙 2026-09-09 서버 그래픽카드 §4-3). 멱등.
    ///  - "서버 상태 확인" 카드 바로 아래에 GpuCard(높이 제어형: 카드 VLG childControlHeight=true, CSF 없음 — 매핑 창 카드와 같은 규약).
    ///    안에 GpuList(VLG, 런타임이 Vram.prefab 행을 채움)와 AutoNote(TMP, 기본 "서버 연결 후 표시됩니다").
    ///  - Vram.prefab을 두 줄 높이 제어형 행으로 다시 굽고 GpuVramItemUI 필드 3개를 배선.
    ///  - SettingController.vramStatus/gpuInfoParent/gpuAutoNote 배선.
    /// 왜 카드가 필요한가: 옛 구조는 프리팹 루트에 LayoutElement가 없어 높이 제어형 Content 안에서 0으로 접혀
    /// 두 줄이 카드 밖 "서버 설정 적용" 행 위로 겹쳤다(2026-09-09 실측).
    /// </summary>
    public static class ServerGpuCardBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string VramPrefabPath = "Assets/Prefabs/Vram.prefab";
        public const string CardName = "GpuCard", ListName = "GpuList", NoteName = "AutoNote";
        const string HeaderText = "서버 그래픽카드";
        const string StatusCardHeader = "서버 상태 확인";
        const float RowH = 60f, Line1H = 26f, Line2H = 20f;

        [MenuItem("Tools/OpenMascotAI/Bake Server GPU Card")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene("GUI/TotalCanvas/SettingPanel") ?? throw new Exception("SettingPanel 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var statusCard = FindCardByHeader(contentArea, StatusCardHeader) ?? throw new Exception("'" + StatusCardHeader + "' 카드 없음");
            var content = statusCard.parent;
            var font = statusCard.Find("CardHeader").GetComponent<TMP_Text>().font ?? throw new Exception("폰트 캡처 실패");
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");

            // 멱등
            var old = content.Find(CardName); if (old != null) Object.DestroyImmediate(old.gameObject);

            // 1) 카드 — 서버 상태 확인 카드를 복제해 헤더만 남기고, 높이 제어형으로
            var card = Object.Instantiate(statusCard.gameObject, content).transform;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(card.gameObject)) PrefabUtility.UnpackPrefabInstance(card.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            card.name = CardName;
            foreach (var c in Children(card).ToList()) if (c.name != "CardHeader") Object.DestroyImmediate(c.gameObject);
            card.Find("CardHeader").GetComponent<TMP_Text>().text = HeaderText;
            var cardVlg = card.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("카드에 VerticalLayoutGroup 없음");
            cardVlg.childControlHeight = true; cardVlg.childForceExpandHeight = false;
            var csf = card.GetComponent<ContentSizeFitter>(); if (csf != null) Object.DestroyImmediate(csf);
            card.SetSiblingIndex(statusCard.GetSiblingIndex() + 1);
            card.gameObject.SetActive(true);

            // 2) 목록 컨테이너 + 안내 줄
            var list = NewUi(ListName, card); list.sizeDelta = new Vector2(398f, 0f);
            var lvlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            lvlg.spacing = 4f; lvlg.childControlWidth = true; lvlg.childForceExpandWidth = true; lvlg.childControlHeight = true; lvlg.childForceExpandHeight = false;
            var note = NewText(NoteName, card, GpuCardFormat.WaitingForServer, font, UiTheme.FontSmall, UiTheme.TextSecondary);
            note.textWrappingMode = TextWrappingModes.Normal; note.alignment = TextAlignmentOptions.MidlineLeft; note.margin = new Vector4(16f, 4f, 16f, 4f);
            note.gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            // 3) 행 프리팹
            BakeRowPrefab(font);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VramPrefabPath) ?? throw new Exception("Vram.prefab 로드 실패");

            // 4) 배선
            WireSerialized(sc, new Dictionary<string, Object> { { "vramStatus", prefab }, { "gpuInfoParent", list }, { "gpuAutoNote", note } });

            ControlSkinBaker.NormalizeTree(settingPanel.parent);
            SelfCheck(content, statusCard, card, sc, prefab);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[ServerGpuCardBaker] 완료 — GpuCard/GpuList/AutoNote · Vram.prefab · SettingController 배선");
        }

        /// <summary>Vram.prefab: 루트(LayoutElement 60, VLG) → Line1(HLG: Title 신축 / Usage 우측) → Line2(Roles). 배경 없음.</summary>
        static void BakeRowPrefab(TMP_FontAsset font)
        {
            var root = NewUi("Vram", null); root.sizeDelta = new Vector2(398f, RowH);
            var rle = root.gameObject.AddComponent<LayoutElement>(); rle.preferredHeight = RowH; rle.minHeight = RowH;
            var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(16, 16, 4, 4); vlg.spacing = 2f;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;

            var line1 = NewUi("Line1", root); line1.gameObject.AddComponent<LayoutElement>().preferredHeight = Line1H;
            var hlg = line1.gameObject.AddComponent<HorizontalLayoutGroup>(); hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = true;
            var title = NewText("Title", line1, "GPU 0", font, UiTheme.FontBody, UiTheme.TextPrimary);
            title.alignment = TextAlignmentOptions.MidlineLeft; title.overflowMode = TextOverflowModes.Ellipsis;
            var tle = title.gameObject.AddComponent<LayoutElement>(); tle.flexibleWidth = 1f; tle.minWidth = 80f;
            var usage = NewText("Usage", line1, "? / ? GB", font, UiTheme.FontSmall, UiTheme.TextPrimary);
            usage.alignment = TextAlignmentOptions.MidlineRight;
            var ule = usage.gameObject.AddComponent<LayoutElement>(); ule.flexibleWidth = 0f;   // 폭 = 글자(TMP preferred)

            var line2 = NewUi("Line2", root); line2.gameObject.AddComponent<LayoutElement>().preferredHeight = Line2H;
            var roles = NewText("Roles", line2, GpuCardFormat.NoRoles, font, UiTheme.FontSmall, UiTheme.TextSecondary);
            roles.alignment = TextAlignmentOptions.MidlineLeft; roles.overflowMode = TextOverflowModes.Ellipsis;
            Stretch((RectTransform)roles.transform, Vector2.zero, Vector2.zero);

            var ui = root.gameObject.AddComponent<GpuVramItemUI>();
            WireSerialized(ui, new Dictionary<string, Object> { { "titleText", title }, { "usageText", usage }, { "rolesText", roles } });

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(VramPrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, VramPrefabPath, out bool ok);
            Object.DestroyImmediate(root.gameObject);
            if (!ok) throw new Exception("프리팹 저장 실패: " + VramPrefabPath);
        }

        static void SelfCheck(Transform content, Transform statusCard, Transform card, SettingController sc, GameObject prefab)
        {
            if (card.GetSiblingIndex() != statusCard.GetSiblingIndex() + 1) throw new Exception("SelfCheck: GpuCard가 서버 상태 확인 카드 바로 아래가 아님");
            var vlg = card.GetComponent<VerticalLayoutGroup>();
            if (!vlg.childControlHeight || card.GetComponent<ContentSizeFitter>() != null) throw new Exception("SelfCheck: GpuCard가 높이 제어형이 아님");
            var list = card.Find(ListName) ?? throw new Exception("SelfCheck: GpuList 없음");
            var note = card.Find(NoteName)?.GetComponent<TMP_Text>() ?? throw new Exception("SelfCheck: AutoNote 없음");
            if (!list.GetComponent<VerticalLayoutGroup>().childControlHeight) throw new Exception("SelfCheck: GpuList VLG가 자식 높이를 제어하지 않음");
            var so = new SerializedObject(sc);
            if (so.FindProperty("gpuInfoParent").objectReferenceValue != list) throw new Exception("SelfCheck: gpuInfoParent != GpuList");
            if (so.FindProperty("gpuAutoNote").objectReferenceValue != note) throw new Exception("SelfCheck: gpuAutoNote != AutoNote");
            if (so.FindProperty("vramStatus").objectReferenceValue != prefab) throw new Exception("SelfCheck: vramStatus != Vram.prefab");
            var ple = prefab.GetComponent<LayoutElement>() ?? throw new Exception("SelfCheck: Vram.prefab 루트에 LayoutElement 없음 → 높이 제어형 목록에서 0으로 접힌다");
            if (Math.Abs(ple.preferredHeight - RowH) > 0.01f) throw new Exception("SelfCheck: Vram.prefab preferredHeight != " + RowH);
            var pso = new SerializedObject(prefab.GetComponent<GpuVramItemUI>() ?? throw new Exception("SelfCheck: GpuVramItemUI 없음"));
            foreach (var f in new[] { "titleText", "usageText", "rolesText" })
                if (pso.FindProperty(f)?.objectReferenceValue == null) throw new Exception("SelfCheck: GpuVramItemUI." + f + " 미배선");
            if (prefab.GetComponentsInChildren<Image>(true).Length != 0) throw new Exception("SelfCheck: Vram.prefab에 배경 Image 잔존(카드 배경 위 글자만이어야 함)");
            // 옛 Content 직속 Vram 잔재가 있으면 안 된다
            foreach (var c in Children(content)) if (c.name.StartsWith("Vram")) throw new Exception("SelfCheck: Content 직속 Vram 잔재: " + c.name);
        }

        // ── 헬퍼 ──
        static Transform FindInScene(string path)
        {
            var slash = path.IndexOf('/');
            var rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == rootName) return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            return null;
        }
        static IEnumerable<Transform> Children(Transform t) { for (int i = 0; i < t.childCount; i++) yield return t.GetChild(i); }
        /// <summary>ContentArea/*/Viewport/Content/* 중 CardHeader 텍스트가 일치하는 첫 카드.</summary>
        static Transform FindCardByHeader(Transform contentArea, string header)
        {
            foreach (var tab in Children(contentArea))
            {
                var content = tab.Find("Viewport/Content"); if (content == null) continue;
                foreach (var card in Children(content))
                    if (card.Find("CardHeader")?.GetComponent<TMP_Text>()?.text == header) return card;
            }
            return null;
        }
        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            go.layer = parent != null ? parent.gameObject.layer : 5;
            return rt;
        }
        static TMP_Text NewText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color)
        {
            var t = NewUi(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }
        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = offsetMin; rt.offsetMax = offsetMax; }
        static void WireSerialized(Component target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var p = so.FindProperty(kv.Key) ?? throw new Exception(target.GetType().Name + "." + kv.Key + " 없음");
                p.objectReferenceValue = kv.Value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
```

`ControlSkinBaker.NormalizeTree`의 시그니처와 접근성을 확인한다(`grep -n "static .*NormalizeTree" Assets/Scripts/OpenMascotAI/Editor/ControlSkinBaker.cs`). `internal`/`public static void NormalizeTree(Transform root)`가 아니면 그 줄을 지운다(새 카드엔 Selectable이 없어 스킨 정규화가 필요 없다).

- [ ] **Step 2: 베이크 실행**

Run: 공통 베이크 명령(`-executeMethod OpenMascotAI.EditorTools.ServerGpuCardBaker.Bake`). `grep -n "ServerGpuCardBaker\] 완료\|SelfCheck\|Exception\|error CS" "$TEMP/omai_bake.log" | grep -v "at \|Filename"` → 완료 로그만.

- [ ] **Step 3: 씬 배선·잔재 확인**

Run(클라 루트): `grep -n "gpuAutoNote:\|gpuInfoParent:\|vramStatus:" Assets/Scenes/MainScene.unity` → 세 참조 모두 fileID가 0이 아님. `python <scratchpad>/dump_panel.py Assets/Prefabs/Vram.prefab Vram 3` → Vram/Line1/Title·Usage, Line2/Roles 구조.

- [ ] **Step 4: 레이아웃 실측 프로브(임시)**

`Assets/Scripts/OpenMascotAI/Editor/TmpGpuProbe.cs`를 만들어 배치 실행 후 삭제한다:

```csharp
using TMPro; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.UI;
namespace OpenMascotAI.EditorTools
{
    public static class TmpGpuProbe
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);
            var sc = Object.FindFirstObjectByType<OpenMascotAI.Server.SettingController>(FindObjectsInactive.Include);
            var list = sc.GpuInfoParent; var card = list.parent;
            // 탭 페이지·카드가 비활성이면 레이아웃이 안 돈다 — 조상 전부 켠다
            for (var t = card; t != null; t = t.parent) t.gameObject.SetActive(true);
            for (int i = 0; i < 2; i++)
            {
                var go = Object.Instantiate(sc.VramStatus, list);
                go.GetComponent<OpenMascotAI.GUI.GpuVramItemUI>().UpdateView(new OpenMascotAI.Server.GpuInfo { gpu_id = i, gpu_name = "NVIDIA RTX A6000", gpu_used = 45830, gpu_total = 48565, gpu_load = 37, gpu_roles = new[] { "LLM", "TTS", "감정분석" } });
            }
            var content = (RectTransform)card.parent;
            for (int i = 0; i < 2; i++) { Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(content); }
            var sb = new System.Text.StringBuilder("[TmpGpuProbe]\n");
            foreach (var c in new[] { card, list, list.GetChild(0), list.GetChild(1), card.Find("AutoNote") })
            { var r = (RectTransform)c; sb.Append($"{c.name}: h={r.rect.height:F0} w={r.rect.width:F0} y={r.localPosition.y:F0}\n"); }
            var prev = (RectTransform)content.GetChild(card.GetSiblingIndex() - 1); var next = (RectTransform)content.GetChild(card.GetSiblingIndex() + 1);
            sb.Append($"prevBottom={prev.localPosition.y + prev.rect.yMin:F0} cardTop={((RectTransform)card).localPosition.y + ((RectTransform)card).rect.yMax:F0} cardBottom={((RectTransform)card).localPosition.y + ((RectTransform)card).rect.yMin:F0} nextTop={next.localPosition.y + next.rect.yMax:F0}\n");
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "omai_gpu_probe.txt"), sb.ToString());
        }
    }
}
```

Run: 베이크 명령에서 `-executeMethod OpenMascotAI.EditorTools.TmpGpuProbe.Run`. `cat "$TEMP/omai_gpu_probe.txt"`.
Expected: 행 h=60 두 개, list h=124(60+4+60), card h = 헤더+124+안내 ≥ 200, `prevBottom > cardTop`, `cardBottom > nextTop`(겹침 없음). 어긋나면 카드 VLG padding/spacing 값을 프로브로 확인해 Step 1을 고친다. 확인 후 `rm Assets/Scripts/OpenMascotAI/Editor/TmpGpuProbe.cs*`.

- [ ] **Step 5: EditMode 전체 + 커밋**

Run: 공통 EditMode 명령 → 기준선 1건만 실패.

```bash
git add Assets/Scripts/OpenMascotAI/Editor/ServerGpuCardBaker.cs Assets/Scripts/OpenMascotAI/Editor/ServerGpuCardBaker.cs.meta Assets/Scenes/MainScene.unity Assets/Prefabs/Vram.prefab
git commit -m "feat(server-tab): 서버 그래픽카드 카드 베이커 — GpuCard/GpuList/AutoNote, Vram.prefab 두 줄 높이 제어형 재베이크, SettingController 배선·SelfCheck (§4-3)"
```

---

### Task 9: 통합 확인·문서·메모리

**Files:**
- Modify: `docs/superpowers/specs/2026-09-09-server-gpu-card-design.md` (완료 기록 §7)
- Modify: 메모리 `MEMORY.md` + 신규 메모

- [ ] **Step 1: 서버 전체 테스트·클라 빌드**

Run: `pytest tests -q`(서버) → 기준선 통과. 클라 플레이어 빌드(선택, 시간 여유 시): `Unity.exe -batchmode -quit -projectPath <클라> -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$TEMP/omai_build_win64" -logFile "$TEMP/omai_player.log"` → `grep -c "error CS" log` = 0.

- [ ] **Step 2: 실서버 스모크**

서버가 떠 있으면 `curl -s 'http://localhost:3545/hb/state?gpu=1'` → JSON에 `gpu_load`(첫 호출은 null일 수 있음, 두 번째부터 정수)·`gpu_roles`·`auto_roles`. 포트는 클라 설정 화면의 값(스크린샷 3545).

- [ ] **Step 3: 스펙에 §7 완료 기록**

```markdown
## 7. 구현 기록 (2026-09-09)

- 서버: vram_usage.get_metrics(PDH GPU Engine·NVML·amdgpu), gpu_roles, gpu_report — 커밋 <해시>.
- 클라: GpuCardFormat·GpuVramItemUI·SaveController·ServerGpuCardBaker(GpuCard·Vram.prefab 재베이크) — 커밋 <해시>.
- 프로브 실측: 행 60·목록 124·카드 겹침 없음. EditMode <n>/<n+1>(기준선 1건). 
- 남은 것: 사용자 실측(서버 탭 열기 → 카드 위치·GB 단위·부하 % 갱신·붉은색 없음·창 폭 최소).
```

- [ ] **Step 4: 메모리 + 커밋**

메모리 파일 `server-gpu-card-2026-09-09.md`(type: project)에 상태·남은 실측·교훈("PDH 비율 카운터는 수집 1회 공유·첫 수집 INVALID_DATA", "설정 탭 카드는 childControlHeight=false라 새 카드는 MakeHeightDriven 규약")을 적고 `MEMORY.md`에 한 줄.

```bash
git add docs/superpowers/specs/2026-09-09-server-gpu-card-design.md
git commit -m "docs(spec): 서버 그래픽카드 구현 기록·남은 실측"
```

---

## 자체 검토

- 스펙 커버리지: §3-1 → Task 1·2·3, §3-2 → Task 4, §3-3 → Task 5, §4-1·§4-4 → Task 7, §4-2 → Task 6, §4-3 → Task 8, §5 테스트 → 각 Task, 실측 → Task 9.
- 타입 일관성: `get_metrics` → `(usage, load)` 튜플(Task 2·3), `gpu_roles.Request = (str, Optional[int])`(Task 4·5), `GpuCardFormat.Usage(usedMb, totalMb, loadPct)`(Task 6·7), `GpuVramItemUI` 필드 `titleText/usageText/rolesText`(Task 7·8), `SettingController.GpuAutoNote`(Task 7·8), `OnMonitoringGuiServer(GpuInfo[], string[])`(Task 7).
- 단위: 스펙 예시(45.8/48.6, 10진 GB)와 구현(1024 기준 44.8/47.4)이 다르므로 Task 6 Step 4에서 스펙을 1024 기준으로 고친다.
