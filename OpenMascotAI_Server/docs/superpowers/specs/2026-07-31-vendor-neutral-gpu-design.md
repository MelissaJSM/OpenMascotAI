# GPU 목록 벤더 중립화 (Vulkan 기반) 설계

날짜: 2026-07-31
상태: 승인됨 (v2 개정 — 실측 반영·Ubuntu 지원 추가)

## v2 개정 요약 (원안과 달라진 점)

Task 1 구현 후 실 GPU(RTX A6000, 드라이버 596.72) 실측에서 원안의 두 가지 결함이
확인되어 다음과 같이 개정한다. Ubuntu(리눅스) 지원 요구도 추가되었다.

1. **총량 산식 변경: DEVICE_LOCAL 힙 "합산" → "최대 힙"**
   실측: ReBAR 활성 환경에서 DEVICE_LOCAL 힙이 2개(47.4GiB 실제 VRAM +
   9.5GiB ReBAR성 풀) 잡혀 합산 시 58,278MB로 실제 49,140MiB 대비 ~19%
   과대 계상. 최대 DEVICE_LOCAL 힙 하나가 실제 VRAM에 대응한다.

2. **사용량 소스 변경: VK_EXT_memory_budget 폐기 → 플랫폼별 provider**
   실측: 타 프로세스가 4GB를 실점유(nvidia-smi 578→4683MiB 확인)해도
   heapBudget/heapUsage가 바이트 단위로 동일(사실상 상수). Vulkan budget
   확장은 시스템 전체 VRAM 사용량을 제공하지 못한다. 사용량은 별도 모듈
   `Core/vram_usage.py`의 플랫폼별 provider가 담당한다:

   | 플랫폼 | 열거·총량 | 실시간 사용량(시스템 전체) |
   |---|---|---|
   | Windows | Vulkan | PDH `GPU Adapter Memory\Dedicated Usage` (전 벤더, LUID 매칭) |
   | Ubuntu | Vulkan (libvulkan.so.1) | NVIDIA→NVML(UUID 매칭) / AMD→sysfs `mem_info_vram_used`(PCI 매칭) / Intel→미지원(None) |

   provider가 없거나 실패한 장치는 `gpu_used: None` → UI "사용량 미지원"
   폴백(원안 그대로).

3. **Vulkan 로드의 플랫폼 분기**: Windows `WinDLL("vulkan-1")` /
   리눅스 `CDLL("libvulkan.so.1")`(폴백 `libvulkan.so`). 함수 포인터
   프로토타입도 WINFUNCTYPE/CFUNCTYPE 분기.

4. **매칭 키 조회**: `_query_device`가 `vkGetPhysicalDeviceProperties2`에
   `VkPhysicalDeviceIDProperties`(deviceUUID/deviceLUID/deviceLUIDValid)와
   `VkPhysicalDevicePCIBusInfoPropertiesEXT`(장치 확장 지원 시)를 체인해
   uuid/luid/pci를 함께 반환한다. memory_budget 관련 코드(캐시·구조체)는
   제거한다.

5. **`nvidia-ml-py` 의존성 유지**: 원안의 "제거"를 취소. 리눅스 NVIDIA
   사용량 조회에 필요하다(Windows에서는 미사용, 미설치여도 동작).

아래 원안 본문 중 위 항목과 충돌하는 서술(합산 총량, budget 사용량,
pynvml 제거)은 v2가 우선한다.

## 배경

llama.cpp를 Vulkan 프리빌드로 전환하면서 LLM 추론 자체는 AMD/Intel/NVIDIA
모든 GPU에서 동작하게 되었다. 그러나 GPU 목록 조회(`Core/gpu_info.py`)는
여전히 NVML(pynvml) 기반이라 NVIDIA GPU만 열거된다. 이 목록을 LLM 탭의
GPU 선택 UI, 서버의 `/hb/state`, 모니터링 웹소켓(클라이언트 전송)이 모두
공용으로 쓰므로, 이 모듈만 벤더 중립으로 바꾸면 표시·선택·전송이 한 번에
해결된다.

또한 선택된 GPU 인덱스는 `GGML_VK_VISIBLE_DEVICES`로 llama-server에
전달되는데, NVML 열거 순서와 Vulkan 장치 열거 순서는 혼합 벤더 환경에서
서로 다를 수 있다. 열거 자체를 Vulkan 기준으로 바꾸면 인덱스 정합성
문제도 함께 해소된다.

## 결정 사항

- 구현 방식: **ctypes로 vulkan-1.dll 직접 호출** (추가 의존성 0,
  드라이버가 DLL 제공, 인덱스가 llama.cpp와 일치)
  - 대안 기각: pip `vulkan` 패키지(유지보수 뜸·의존성 추가),
    `llama-server --list-devices` 파싱(1초 폴링 불가, 자동 업데이트로
    최신 빌드를 받는 구조상 출력 포맷 변경 위험)
- iGPU 포함: **discrete/integrated 모두 표시·선택 가능**.
  소프트웨어 장치(`VK_PHYSICAL_DEVICE_TYPE_CPU`, llvmpipe 등)만 제외.

## 구성 요소

### 1. `Core/gpu_info.py` — NVML → Vulkan ctypes 재작성

공개 API 형태 유지, 내부 구현만 교체.

- `get_all_vram_info() -> List[Dict]`: 반환 형식 동일
  `[{gpu_id, gpu_name, gpu_used, gpu_total}]` (MB 단위).
  - `vkCreateInstance` → `vkEnumeratePhysicalDevices` → 장치별
    `vkGetPhysicalDeviceProperties2`(이름·종류) +
    `vkGetPhysicalDeviceMemoryProperties2`에
    `VkPhysicalDeviceMemoryBudgetPropertiesEXT` 체인(총량·사용량).
  - 총량 = `DEVICE_LOCAL` 힙 크기 합. 사용량 = 해당 힙 `heapUsage` 합.
  - 장치가 `VK_EXT_memory_budget` 확장을 지원하지 않으면
    `gpu_used: None` (UI는 총량만 표시).
  - `VK_PHYSICAL_DEVICE_TYPE_CPU` 장치는 목록에서 제외.
  - 열거 순서를 그대로 `gpu_id`로 사용 → `GGML_VK_VISIBLE_DEVICES`와
    일치.
- `get_nvml_status()` → `get_gpu_status()`로 개명. 실패 사유 문구는
  Vulkan 런타임/드라이버 중심으로 교체
  (예: "vulkan-1.dll 로드 실패(그래픽 드라이버 확인 필요)").
- 세션 관리는 기존 NVML 패턴 유지: 인스턴스 최초 1회 생성, 조회 실패
  시 파괴 후 다음 호출에서 재생성. 장치 하나가 실패해도 나머지는 계속
  나열(장치별 오류는 중복 로그 억제).
- 테스트 가능성: ctypes 구조체 정의·호출부와 "원시 조회 결과 → info
  dict 변환" 로직을 분리해 후자를 순수 함수로 둔다.

### 2. `Ui/server_control.py` — CUDA 환경변수 정리

- LLM 기동 시 `CUDA_VISIBLE_DEVICES` 주입 제거,
  `GGML_VK_VISIBLE_DEVICES`만 유지. (Vulkan 프리빌드는 CUDA 변수를
  무시하며, 인덱스 의미가 Vulkan 기준으로 바뀌므로 CUDA 인덱스로
  넘기면 오히려 틀린다.)
- `_prepare_environment()`의 `CUDA_DEVICE_ORDER=PCI_BUS_ID` 제거
  (같은 이유로 무의미).

### 3. `Ui/gpu_panel.py` — 문구·표시 보정

- 로직 변경 없음(같은 API). NVIDIA 전제 주석/문구를 벤더 중립으로
  수정하고 `get_gpu_status()` 호출로 교체.
- `gpu_used`가 `None`인 장치는 사용량 라벨을
  `--% (사용량 미지원 / {total}MB)` 형태로 표시.
- 5슬롯 상한은 유지(의도된 설계).

### 4. 서버 → 클라이언트 전송

`Core/server/app.py`의 `/hb/state`·모니터링 웹소켓은
`get_all_vram_info()` 결과를 그대로 내보내므로 코드 수정 없이 전
벤더 목록이 전송된다. (`gpu_used`가 `None`일 수 있다는 점만 클라이언트
표시 계약에 추가된다.)

### 5. 의존성·테스트

- `requirements.txt`에서 `nvidia-ml-py` 제거.
- `tests/test_vram_info.py` 재작성: Vulkan 함수들을 monkeypatch로 심어
  기존 시나리오 커버 — 정상 열거, 일부 장치 실패 시 나머지 나열,
  초기화 실패 시 빈 목록+사유, 실패 후 재초기화, CPU 장치 필터링,
  memory_budget 미지원 폴백(`gpu_used: None`).
- `tests/test_ui_controllers.py`의 `get_nvml_status` 참조 갱신.

## 오류 처리

- `vulkan-1.dll` 로드 실패(구형 드라이버/런타임 없음): 빈 목록 +
  `get_gpu_status()`에 사유. UI는 기존과 동일하게 "GPU 감지 실패"
  라벨 + 툴팁 사유 표시.
- 조회 도중 예외: 사유 기록 후 인스턴스 파괴, 다음 호출에서 재생성
  (기존 NVML 재초기화 패턴과 동일).

## 검증

- 단위 테스트: 위 시나리오 전체 (pytest).
- 수동 스모크: 실 GPU 환경에서 LLM 탭 목록/사용량 표시 1회 확인
  (개발 PC는 NVIDIA 환경이므로 NVIDIA 경로 실측, AMD/Intel은 구조상
  동일 경로).
