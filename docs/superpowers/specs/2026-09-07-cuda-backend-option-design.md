# llama.cpp CUDA 백엔드 선택 옵션 설계 (2026-09-07)

## 1. 배경과 목표

서버는 llama.cpp 공식 릴리즈의 프리빌드 Vulkan 아카이브만 받아 `llama-server`를
띄운다(`Core/LlamaCpp/releases.py`·`binaries.py`). LLM 본체, ASR(Qwen3-ASR) 상시
인스턴스, 컨셉 자동 생성용 임시 인스턴스가 모두 같은 바이너리를 쓰고, GPU 지정은
`GGML_VK_VISIBLE_DEVICES`에 Vulkan 열거 인덱스(`Core/hardware/gpu_info.py`의
`gpu_id`)를 넣는 방식이다.

2026-09-07 조사에서 다음이 확인됐다.

- 최신 릴리즈(b10830)는 Windows용 CUDA 아카이브를 두 버전 배포한다.
  `llama-b10830-bin-win-cuda-12.4-x64.zip`(254MB)과
  `llama-b10830-bin-win-cuda-13.3-x64.zip`(150MB). 런타임 DLL은 빌드 번호 없는
  별도 아카이브 `cudart-llama-bin-win-cuda-<버전>-x64.zip`(약 391MB)로 나온다.
  CUDA 툴킷 설치는 필요 없고 NVIDIA 그래픽 드라이버만 있으면 된다.
- Ubuntu용 CUDA 프리빌드는 없다(Vulkan·ROCm·SYCL·OpenVINO만).
- Vulkan 백엔드는 row 분할(`--split-mode row`, 텐서 병렬)을 구현하지 않아 켜면
  즉사한다(RTX 3090 x2 실사례). 이 제약 때문에 텐서 병렬 옵션이 UI·설정에서
  제거됐고 `supervisor_launch.py`는 `split_mode = "layer"` 고정이다.
- `gpu_info`는 이미 Vulkan `VkPhysicalDeviceIDProperties`의 `deviceUUID`와
  `VkPhysicalDeviceProperties.driverVersion`을 읽고 있으나 외부로 내보내지 않는다.

이 스펙의 목표는 다음 셋이다.

- **A. CUDA 백엔드 선택**: Windows에서 llama.cpp CUDA 프리빌드를 Vulkan과 나란히
  설치하고, 설정(`자동/Vulkan/CUDA`)으로 어느 쪽을 띄울지 고른다. Ubuntu는 Vulkan
  고정이다.
- **B. 텐서 병렬 부활**: 백엔드가 CUDA이고 선택 GPU가 2장 이상이면 `row` 분할을
  옵션으로 허용한다.
- **C. 안전한 실패**: CUDA 기동 실패 시 자동 모드에서만 Vulkan으로 한 번 폴백하고,
  사유를 상태에 남긴다.

성공 기준: NVIDIA 단일·다중 GPU Windows PC에서 "전부 다운로드" 한 번과 재시작만으로
LLM·ASR·컨셉 생성이 CUDA로 뜨고, 상태에 "CUDA 13.3 (자동)"이 표시되며, Vulkan 강제로
되돌리면 기존과 동일하게 동작한다. Ubuntu·AMD·Intel 환경은 이 변경으로 아무 차이가
없어야 한다.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| CUDA 버전 | 드라이버 버전으로 자동 선택(`580.88` 이상 13.3, `528.33` 이상 12.4, 미만 불가) | 사용자가 버전을 몰라도 되고 Pascal 등 구형 카드도 살림. RTX 50은 13.3에서 네이티브 커널. NVIDIA 최소 드라이버는 major만이 아니라 minor까지 고정돼 있어(528.02·528.24 등 major만 528대인 구버전이 실재) `(major, minor)` 튜플로 비교한다 |
| 백엔드 결정 | 설정 `자동/Vulkan/CUDA`, 기본 자동 | 자동으로 대부분 NVIDIA 사용자가 이득을 보고, 문제 시 Vulkan으로 되돌릴 수 있음 |
| 혼합 GPU | 자동은 선택 GPU가 전부 NVIDIA일 때만 CUDA. CUDA 강제 + 비NVIDIA 혼합은 기동 전 오류 | CUDA는 NVIDIA만 보이므로 혼합 시 AMD·Intel 카드가 조용히 빠지는 일을 막음 |
| CUDA 다운로드 대상 | Windows + NVIDIA 감지 + 드라이버 528.33 이상일 때만 활성 | 비NVIDIA PC에 약 650MB 낭비 방지. 나중에 카드를 바꾸면 라이브러리 탭에서 받으면 됨 |
| 텐서 병렬 | 설정 `layer/row`, 기본 `layer`. CUDA + GPU 2장 이상일 때만 활성 | PCIe 환경에서 row는 프롬프트 처리는 빠르나 토큰 생성이 느려지는 경우가 흔해 무조건 켜면 위험 |
| main GPU | 선택 목록 첫 GPU(`--main-gpu 0`) 고정 | main GPU 선택 UI는 범위 밖 |
| 폴백 | 자동 모드에서만 Vulkan으로 1회 재시도. 강제 CUDA는 진단 메시지와 함께 실패 | 첫 실행부터 막히는 경험을 피하되, 사용자가 명시한 선택은 존중 |
| ASR·컨셉 생성 백엔드 | LLM 결정을 그대로 따름 | 별도 설정은 조합만 늘고 이득 없음 |
| 구조 | 백엔드 매개변수화 + 백엔드별 설치 폴더 분리 | DLL 병합 폴더(`--device` 선택)는 같은 카드 이중 열거·공용 DLL 빌드 충돌 위험, 모듈 복제는 정리 로직 이중화 |
| 필수 파일 점검 | Vulkan은 필수 유지, CUDA는 선택 항목 | Vulkan이 없으면 폴백 자체가 불가능 |

## 3. 백엔드 정의·다운로드·설치

### 3-1. 백엔드 정의 (`Core/LlamaCpp/backends.py`, 신규)

frozen dataclass `Backend`:

| 필드 | 뜻 |
|---|---|
| `name` | `"vulkan"` 또는 `"cuda"` |
| `label` | 표시 라벨. `"Vulkan"`, `"CUDA 12.4"`, `"CUDA 13.3"` |
| `cuda_version` | `""`(vulkan) 또는 `"12.4"`/`"13.3"` |
| `archive_re` | OS별 아카이브 파일명 정규식 dict. Ubuntu에 CUDA는 항목 없음 |
| `dir_prefix` | 해제 폴더 접두어. `win-vulkan`, `ubuntu-vulkan`, `win-cuda-12.4`, `win-cuda-13.3` |
| `companion_re` | 동반 아카이브 정규식. cuda만 `^cudart-llama-bin-win-cuda-<버전>-x64\.zip\Z` |

헬퍼: `vulkan()`, `cuda(version)`, `archive_name(backend, build, system)`,
`bin_dir_name(backend, build, system)`, `supported(backend, system) -> bool`.
Ubuntu에서 `cuda(...)`는 `supported=False`이며 어떤 경로에서도 설치·선택되지 않는다.

기존 `binaries.py`의 Vulkan 고정 정규식(`_ARCHIVE_RE`, `_BIN_DIR_RE`,
`_ANY_ARCHIVE_RE`, `_ANY_BIN_DIR_RE`)은 이 모듈로 옮기고, "어떤 백엔드든" 매칭하는
정규식은 두 백엔드 접두어를 모두 포함하도록 확장한다. 스캔은 접두어가 정확히
일치하는 폴더만 인식하므로 `win-cuda-12.4-b10830`과 `win-cuda-13.3-b10830`은 서로
다른 백엔드로 취급된다.

### 3-2. 릴리즈 조회 (`releases.py`)

`fetch_latest_release()`는 지금처럼 빌드 번호 내림차순으로 훑되, 자산 URL을
`{(system, backend_key): url}` dict로 돌려준다. 채택 규칙은 "Vulkan 자산이 붙은 첫
릴리즈" 그대로다. 같은 릴리즈에 특정 CUDA 자산이 없으면 그 백엔드의
`url_for(...)`만 `RuntimeError`로 실패하고 Vulkan 다운로드는 영향받지 않는다.
cudart 아카이브 URL은 같은 릴리즈의 자산 목록에서 함께 뽑는다(`cudart_url_for(version)`).

### 3-3. CUDA 버전 판정 (`Core/hardware/nvidia_driver.py`, 신규)

Vulkan `driverVersion`은 벤더별 인코딩이다. NVIDIA(벤더 ID `0x10DE`)는 상위 10비트가
major, 다음 8비트가 minor로 `580.88` 형태로 풀린다.

```
major = (v >> 22) & 0x3FF
minor = (v >> 14) & 0xFF
```

순수 함수:

- `decode_nvidia_driver(raw: int) -> tuple[int, int]`
- `pick_cuda_version(major: int, minor: int = 0) -> str | None`: `(major, minor)`가
  `CUDA_13_MIN_DRIVER = (580, 88)` 이상이면 `"13.3"`, `CUDA_12_MIN_DRIVER = (528, 33)`
  이상이면 `"12.4"`, 미만은 `None`. major 단독 비교는 minor까지 고정된 NVIDIA 최소
  드라이버 표에서 오탐(528.02를 가능으로 오판)을 내므로 튜플로 비교한다.
- `cuda_availability(gpus) -> CudaAvailability(version, reason, driver_major, driver_minor)`:
  NVIDIA GPU가 하나도 없으면 `(None, "NVIDIA GPU 없음", 0, 0)`, 있으나 기준 미달이면
  `(None, "NVIDIA 드라이버 528.33 이상 필요 (현재 500.00)", major, minor)`, 충족하면
  `(version, "", major, minor)`. NVIDIA가 여러 장이면 가장 낮은 `(major, minor)`
  기준(보통 동일). `driver_major`/`driver_minor`는 UI·로그가 판정 근거를 그대로
  보여줄 수 있도록 함께 싣는다.

`gpu_info._build_info`가 내보내는 dict에 `gpu_uuid`(하이픈 포함 표준 문자열
`xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`)와 `gpu_driver_raw`(원시 `driverVersion`)를
추가한다. `deviceUUID`를 못 읽었거나 전부 0바이트면 `gpu_uuid`는 `None`이다 —
드라이버가 `VK_KHR_external_memory_capabilities`를 안 채우는 경우가 있고,
0으로 채워진 UUID를 `GPU-00000000-...`로 넘기면 CUDA가 조용히 엉뚱한 장치를
잡는 것이 아니라 기동 실패로 끝나므로 "없음"으로 명시해 상위에서 걸러낸다.
두 값은 웹 GPU 목록 API에도 그대로 실린다.

### 3-4. 설치 (`binaries.py`)

`find_installed`, `install_from_archive`, `resolve_server_binary`,
`cleanup_old_builds`는 `backend: Backend` 인자를 받는다. 기본 인자는 두지 않는다
(호출부가 결정을 명시하도록 강제).

- 해제 폴더: `Lib/LlamaCpp/<dir_prefix>-bNNNN`. Vulkan은 지금 경로와 동일하다.
- CUDA 설치 순서: 본체 zip을 임시 폴더에 풀고, 같은 임시 폴더에 cudart zip을 덮어
  푼 뒤 원자적으로 목적 폴더로 옮긴다(`_atomic_extract` 재사용). 두 zip 모두 루트가
  평평하다.
- CUDA 설치 완료 판정: `llama-server.exe`와 `cudart64_*.dll`이 모두 있을 때.
  cudart가 없으면 `find_installed`는 그 폴더를 "미완성"으로 보고 무시한다.
- 이미 완전한 해제본이 있으면 `install_from_archive`는 해제를 건너뛰므로
  `companion_path` 없이 다시 불러도 성공한다(멱등). 동반 아카이브 요구는 실제로
  풀어야 할 때만 건다.
- 두 zip 중 어느 쪽이 손상됐는지 오류 문구가 지목한다 — cudart가 깨졌으면
  cudart 파일명을 담아 "런타임 아카이브(cudart)가 손상된 것 같습니다"로 보고하고
  본체·cudart 아카이브와 구버전 설치본을 모두 남긴다.
- 표시용 조회는 `find_installed_exe`가 따로 맡는다 — `find_installed`는 설치·정리
  판정용이라 아카이브만 있는(아직 안 푼) 신버전을 최고 빌드로 보므로, 라이브러리
  탭 제목·상태 표시가 그것을 쓰면 멀쩡한 구버전 설치본이 "미설치"로 사라진다.
- cudart 보관: 빌드 번호가 없으므로 릴리즈 파일명 그대로
  `Lib/LlamaCpp/cudart-llama-bin-win-cuda-<버전>-x64.zip`으로 한 번 받아 두고 이후
  빌드 설치 때 재사용한다(파일명에 버전이 있어 12.4·13.3 cudart가 공존해도
  `find_companion_archive`가 자기 버전만 고른다). 다운로드 잡은 이 파일이 존재하고
  `archive_readable`이면 cudart 다운로드를 건너뛴다. 사용자가 다른 CUDA 버전으로
  넘어가면(드라이버 업데이트로 12.4 → 13.3) 새 버전의 cudart를 받고, 구버전 cudart
  zip과 구버전 접두어 폴더는 `cleanup_old_builds`가 "현재 백엔드와 접두어가 같은
  구빌드"만 지우므로 그대로 남는다. 이 잔재 정리는 범위 밖이다.
- 구버전 정리는 백엔드별로 독립한다. Vulkan 신버전 설치가 CUDA 폴더를 건드리지
  않고 그 반대도 같다.
- `.part` 잔재 정규식(`essential_check._LLAMA_PART_RE`)은 두 백엔드 파일명과 cudart
  파일명을 모두 포함한다.

### 3-5. 라이브러리 탭 항목 (`registry.py`·`downloads.py`)

- `LlamaCpp`(Vulkan) 항목은 그대로.
- `LlamaCppCuda` 항목을 추가한다. `kind="latest_release"`, `save_dir`은 같은
  `Lib/LlamaCpp`, `cuda_version` 필드로 받을 버전을 들고 있다(잡 종류는 이 값이
  비었는지로 갈린다 — `cuda_version`이 있으면 `CudaReleaseJob`). `enabled`는
  `system == "Windows"`이고 `cuda_availability(gpus).version`이 있을 때만 `True`.
  비활성 사유는 `cuda_availability`의 `reason`을 그대로 쓴다. 라벨은 판정된 버전을
  포함해 `"llama.cpp (CUDA 13.3)"`.
- `build_essential_registry(system=None, gpus=None)`는 GPU 목록을 인자로 받는다
  (테스트 주입 용이). `gpus=None`은 "NVIDIA 없음"으로 취급해 CUDA 항목을 비활성한다 —
  호출부가 목록을 명시적으로 넘기지 않으면 조용히 활성되는 일이 없다.
- GPU 열거는 기동 시 한 번만 한다. `Core/manager/app.py`가 `startup_gpus =
  gpu_info.get_all_vram_info()`로 한 번 뽑아 `DownloadManager(bus, save_dir,
  gpus=startup_gpus)`와 `startup_checks.log_essential_check(gpus=startup_gpus)`에
  같은 목록을 넘긴다 — `gpu_info`는 단일 스레드 계약이라 백엔드 판정을 위해 열거를
  더 늘리면 안 된다.
- CUDA 잡(`CudaReleaseJob`)은 본체 → cudart 순서로 두 파일을 받은 뒤
  `install_from_archive(backend=cuda, companion_path=cudart)`를 호출한다. 진행률은
  파일별이다 — 본체 0~100%가 흐른 뒤 경계에서 `total`·속도·ETA를 리셋하고 cudart가
  다시 0~100%로 흐른다(합산 바이트가 아니다. cudart는 Content-Length가 따로 오고
  건너뛸 수도 있어 합산 총량을 미리 알 수 없다). cudart URL은 본체 URL과 같은
  릴리즈 조회에서 **먼저 함께 확정한다** — 자산 업로드가 진행 중인 나이틀리처럼
  cudart가 아직 없는 릴리즈를 본체 250MB를 받은 뒤가 아니라 조회 단계에서 걸러
  "최신 버전 확인 실패" 안내로 끝낸다. `already_installed`는 같은 빌드의 CUDA 폴더가
  완성돼 있을 때만 참이다.
- 기존 "전부 다운로드" 버튼이 두 항목을 함께 받는다. 별도 버튼은 두지 않는다.
- `llama_installed_build()`는 백엔드별로 확장한다:
  `llama_installed_builds() -> {"vulkan": ... , "cuda": ..., "cuda_version": "13.3"|""}`.
  둘 다 `find_installed_exe`(완전 해제본만) 기준이며, CUDA는 높은 버전부터 훑어
  처음 찾은 설치본을 쓴다. 라이브러리 탭 제목은 각 항목이 자기 백엔드 값을 쓴다.
- `essential_check`: `LlamaCpp`는 지금처럼 필수. `LlamaCppCuda`는 점검 목록에
  "선택" 등급으로 넣어 설치 여부만 보고하고, 없어도 기동을 막지 않는다. 건너뛴
  사유(NVIDIA 없음·구 드라이버·미설치)는 CUDA에서는 정상 상태이므로 WARNING이
  아니라 INFO로 남긴다.
- `.part` 잔재 판정은 백엔드별이다. 두 백엔드가 같은 폴더를 쓰므로 Vulkan
  다운로드가 남긴 `.part`가 CUDA 항목을 "손상"으로 몰면 안 된다 — 해당 백엔드의
  본체 정규식과 그 백엔드의 cudart 파일명만 센다.

## 4. 백엔드 선택·기동·GPU 매핑·분할·폴백

### 4-1. 백엔드 선택 (`Core/LlamaCpp/backend_select.py`, 신규, 순수 함수)

```
select_backend(setting, gpus, installed, system) -> BackendDecision
```

- `setting`: `"auto"` / `"vulkan"` / `"cuda"`.
- `gpus`: 설정 `LLM.GPU_INDEX`에 해당하는 gpu_info dict 목록(선택 GPU만).
- `installed`: `{"vulkan": ServerBinary | None, "cuda": ServerBinary | None}`.
- 반환 `BackendDecision(backend, binary, reason, fallback_allowed, error,
  vulkan_binary, gpus)`. `error`가 비어 있지 않으면 기동 불가다.
  `vulkan_binary`는 설치돼 있으면 항상 담긴다 — 폴백이 `resolve`를 다시 부르지 않고
  (다시 부르면 아카이브 해제·구버전 정리가 재실행된다) 이 바이너리로 바로 재시도한다.
  `gpus`는 해석된 선택 GPU 튜플로, 분할 모드 판정 등이 CSV를 재파싱하지 않게 한다.

규칙(위에서 아래로 첫 일치):

1. `system != "Windows"` 또는 `setting == "vulkan"` → vulkan. 사유 `"설정"` 또는
   `"이 OS는 Vulkan만 지원"`.
2. `setting == "cuda"`:
   - CUDA 미설치 → `error="CUDA 바이너리가 설치되지 않았습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 받으세요"`
     (준비 중 예외가 있었으면 첫 줄 120자를 괄호로 덧붙인다).
   - 선택 GPU에 비NVIDIA 포함 → `error="CUDA는 NVIDIA GPU만 사용할 수 있습니다. 선택 GPU: <이름들>"`.
   - 선택 GPU 중 UUID가 없는 것이 있음 → `error="CUDA는 GPU UUID가 있어야 지정할 수 있습니다. UUID 없는 GPU: <이름들>"`.
   - 통과 → cuda, `fallback_allowed=False`, 사유 `"설정"`.
3. `setting == "auto"`:
   - CUDA 설치됨 + 선택 GPU가 1장 이상이며 전부 NVIDIA이고 전부 UUID가 있음 → cuda,
     `fallback_allowed=True`, 사유 `"자동"`.
   - 그 외 → vulkan, 사유 `"CUDA 미설치"`(준비 실패 사유를 괄호로 덧붙임) /
     `"선택 GPU 없음"` / `"비NVIDIA GPU 포함"` / `"GPU UUID 없음"`.
4. 어느 경로든 최종 백엔드가 vulkan인데 Vulkan 미설치면 `error`(기존 미설치 문구).

**UUID 없는 GPU를 CUDA 자격에서 뺀 이유**: `CUDA_VISIBLE_DEVICES`는 UUID로만
지정하므로, 자격 판정에서 통과시키면 기동 직전 `visibility_env`가 `ValueError`로
터진다. "CUDA를 쓸 수 있다"와 "CUDA env를 만들 수 있다"를 같은 조건으로 묶는다.

기록된 CUDA 준비 실패 사유(`errors["cuda"]`)는 **자동 모드의 `"CUDA 미설치"` 사유와
강제 CUDA의 미설치 `error`에만** 덧붙인다. 그 외 경로(비NVIDIA·UUID 없음 등)에서는
사유가 어지러워지므로 붙이지 않는다.

`decide(base_dir, system, setting, gpu_index_csv, all_gpus, resolve)`는 바이너리
준비까지 맡는 래퍼다. `setting == "vulkan"`이면 CUDA는 `resolve`조차 하지 않는다 —
사용자가 끈 백엔드의 아카이브를 해제·정리하지 않기 위해서다. `resolve`는 해제·정리를
동반하므로 `decide`는 순수 조회가 아니라 **기동 경로 전용**이다(상태 표시에 쓰지 말 것).
지원하지 않는 OS(Windows/Linux 외)는 vulkan 사유 대신 `error="지원하지 않는 OS: ..."`로
끝난다.

알 수 없는 `setting` 값은 `"auto"`로 취급한다.

### 4-2. GPU 가시성 env

```
visibility_env(decision, gpu_index_csv, all_gpus) -> dict[str, str]
```

- vulkan: `{"GGML_VK_VISIBLE_DEVICES": gpu_index_csv}` (기존과 동일. 빈 CSV면 빈 dict).
- cuda: `{"CUDA_VISIBLE_DEVICES": "GPU-<uuid>,GPU-<uuid>"}`. CSV의 인덱스 순서대로
  `all_gpus`에서 `gpu_uuid`를 찾아 나열한다. UUID가 없는 항목(비NVIDIA 등)은 4-1에서
  이미 걸러졌으므로 여기서는 `ValueError`로 방어만 한다.
- CSV 해석은 `_resolve_csv` 하나로 모은다 — 순서 보존, 중복 제거(첫 등장만),
  존재하지 않는 인덱스 무시. `select_backend`가 보는 선택 목록(`selected_gpus`)과
  env가 만드는 목록이 같아야 "CUDA 자격 있음"과 "CUDA env 생성 가능"이 어긋나지 않는다.
  해석 결과가 비면(CSV가 비었거나 인덱스가 하나도 안 맞으면) 빈 dict를 준다 — 빈
  `CUDA_VISIBLE_DEVICES`는 "장치 없음"이라 기동이 실패하므로 키 자체를 두지 않는다.

기동 env 조립은 `apply_backend_env(base_env, decision, gpu_index_csv, all_gpus,
server_bin)` 하나가 맡는다: 사본 → `VISIBILITY_KEYS`(`GGML_VK_VISIBLE_DEVICES`,
`CUDA_VISIBLE_DEVICES`) 모두 제거 → `visibility_env` 적용 → 바이너리 env
(`LD_LIBRARY_PATH` 등)를 기존 값 앞에 이어붙임. 두 키를 먼저 지우므로 폴백 재시도에
이전 백엔드의 값이 남지 않는다. `base_env`는 변형하지 않고, `ValueError`는 그대로
전파해 호출자가 정책(경고 후 계속 / 실패)을 정한다.

UUID로 넘기면 CUDA 장치 순서가 나열 순서를 따르므로 `--tensor-split` 비율 위치와
`--main-gpu 0`이 선택 목록 순서와 일치한다. Vulkan `deviceUUID`와 CUDA UUID의
동일성은 NVIDIA 문서상 보장이지만 §7 실측 1번으로 확인한다.

지금은 LLM(`supervisor_launch._start_llm`), ASR(`_start_asr`), 컨셉 생성
(`concept_gen`) 세 곳이 각자 `GGML_VK_VISIBLE_DEVICES`를 쓴다. 셋 다
`apply_backend_env`를 부르도록 바꾸고, ASR과 컨셉 생성은 supervisor가 보관한 LLM
결정(`self.llm_backend_decision`)을 재사용한다. ASR의 GPU 인덱스는 지금처럼
`ASR.ASR_GPU_INDEX`를 쓰되, CUDA 결정 아래에서는 그 GPU가 **NVIDIA인지까지** 본다 —
목록에 없거나, 비NVIDIA거나, UUID가 없어 `ValueError`가 나면 가시성 제한 없이
기본 GPU로 띄우고 경고 로그만 남긴다(ASR 때문에 전체 기동을 막지 않는다).

### 4-3. 분할 방식

설정 `LLM.SPLIT_MODE`(`"layer"`/`"row"`, 기본 `"layer"`)를 추가한다.
`gpu_config.effective_split_mode(setting, backend_name, active_gpu_count) -> str`:

- `backend_name == "cuda"` 이고 `active_gpu_count >= 2` 이고 `setting == "row"` → `"row"`.
- 그 외 → `"layer"`. 강등이 일어났으면 호출부가 경고 로그를 남긴다
  (`"row 분할은 CUDA + GPU 2장 이상에서만 지원 — layer로 실행"`).

`_build_llm_invocation`은 `split_mode`가 `"row"`일 때 `--split-mode row --main-gpu 0`을
붙인다. `build_server_args`에 `split_mode`·`main_gpu` 인자를 추가한다. 기존
`select_active_tensor_split` 결과(`--tensor-split`)는 두 모드 모두 그대로 넘긴다.

### 4-4. 기동과 폴백 (`supervisor_launch._start_llm`)

1. `_resolve_llm_binary`는 두 백엔드 모두 `resolve_server_binary`를 시도해
   `installed` dict를 만들고(미설치는 `None`), `select_backend`를 호출한다.
   `error`가 있으면 기존 실패 경로(서비스 `error`, 진단 메시지)로 간다.
2. 결정을 `self.llm_backend_decision`에 보관하고 `visibility_env`로 `env_llm`을
   채운다.
3. 기동 후 유예 창(`CUDA_FALLBACK_GRACE_S = 10.0`초) 안에 프로세스가 죽고
   `decision.fallback_allowed`가 참이면, 결정을
   `fallback_to_vulkan(decision, cause)`(사유 `"CUDA 실패로 폴백: <stderr 마지막 줄
   또는 종료 코드>"`)로 바꿔 2번부터 한 번만 다시 수행한다. 폴백 결정은
   `decision.vulkan_binary`를 그대로 쓰므로 `resolve`를 다시 부르지 않는다.
   재시도 env는 `apply_backend_env`가 두 가시성 키를 먼저 지우므로 CUDA 키가 남지
   않는다. 재시도 직전 LLM 출력 링버퍼(`procs["llm"].pipeline.reset()`)를 비워
   즉사한 CUDA의 출력이 Vulkan 시도의 진단을 오염시키지 않게 한다.
4. 재시도도 실패하면 기존 실패 경로다. `fallback_allowed`가 거짓이면 재시도 없이
   바로 실패 경로다. 폴백 대상 Vulkan이 없으면 폴백 결정이 `error`를 들고 나오므로
   그대로 실패 경로다.

**즉사 감지의 경쟁 조건**: 판정 창 플래그(`_llm_fallback_pending`) 하나로는 부족하다.
CUDA 자식이 DLL 로더 단계에서 즉사하면 `_llm_exited_early`가 첫 검사에서 이미 죽은
것을 보고 양보 없이 돌아오는데, 종료 감시 태스크는 그 뒤 — 즉 판정 창이 닫히고
Vulkan 재시도가 이미 뜬 뒤 — 처음 실행돼 방금 뜬 Vulkan을 오종료로 무너뜨린다.
그래서 보호를 두 겹으로 둔다:

- **시도 토큰** `_llm_attempt`: 기동 직전에 올리고 감시 태스크에 넘긴다. 자기 토큰이
  현재 값과 다른 감시자의 종료 이벤트는 `_on_finished`가 버린다(지난 시도의 유령).
- **판정 창 플래그** `_llm_fallback_pending`: 같은 시도의 감시자가 정상적으로 도는
  경로(기동 몇 초 뒤 사망)를 덮는다 — 폴백 절차가 원인을 읽어 재시도한다.
  `finally`로 반드시 닫아, 취소·예외로 빠져나가도 창이 열린 채 남지 않게 한다.

`ManagedProcess._drain_reader`는 락으로 직렬화한다. 폴백이 한 프로세스 슬롯을 짧은
간격으로 두 번 띄우면 드레인이 겹칠 수 있고, 겹치면 이전 리더의 뒤늦은 `flush`가 새
세션 링버퍼를 오염시키거나 서로의 태스크를 중복 취소한다. 먼저 락을 든 쪽이 리더를
회수하고 `_reader`를 비우므로 뒤이은 호출은 곧바로 돌아온다.

폴백 재시도는 프로세스 기동 단계에만 적용한다. 기동 성공 후 런타임 중 죽는 경우는
기존 재시작 정책을 따르며 백엔드를 바꾸지 않는다.

**판정 창 조기 종료**: `_llm_exited_early`는 마감까지 기다리지 않는다. 매 폴에서 LLM
포트(`PORTS.LLAMA_HOST/LLAMA_PORT`)에 TCP 접속이 되는지 보고, 열려 있으면 곧바로
`None`(= 폴백 없음)을 돌려준다. llama-server는 ggml 백엔드 초기화(cudart DLL 로드·
드라이버 확인·장치 열거)에 성공한 뒤에야 HTTP 포트를 열고, 이 창이 막으려는 실패는
모두 그 전에 프로세스를 죽이므로 포트 개방은 "초기화 통과"의 충분한 신호다. 덕분에
정상적인 자동 CUDA 기동은 유예 창 때문에 늦어지지 않는다(추가 지연 0) — 10초를 다
쓰는 경우는 포트도 안 열리고 죽지도 않은 비정상 기동뿐이다. 프로브는 헬스
믹스인의 `_can_connect`(0.2초 타임아웃)를 그대로 쓴다.

### 4-5. 컨셉 생성 (`concept_gen.py`)

임시 llama-server는 백엔드 결정을 **그 자리에서 다시 한다**(`backend_select.decide`
직접 호출). 컨셉 생성은 서버가 정지한 상태에서만 돌 수 있으므로 수퍼바이저의
`llm_backend_decision`은 지난 세션의 값이라 이미 낡았고, 그것을 물려받으면 그 사이
바뀐 설정·GPU 구성을 무시하게 된다. 폴백은 하지 않는다(임시 구성이라 실패 시
사용자에게 바로 알린다).

그 결과 **지난 세션의 CUDA→Vulkan 폴백은 컨셉 생성에 상속되지 않는다**. 자동 모드로
두면 컨셉 생성은 다시 CUDA를 고르고 같은 이유로 실패한다 — CUDA 기동이 폴백된 PC
에서는 LLM 탭의 실행 백엔드를 `Vulkan`으로 바꿔 저장해야 컨셉 생성도 CUDA를 피한다.

## 5. 설정·DB·UI·상태 표시

### 5-1. 설정·DB

- `server_config.LLM.BACKEND: str = "auto"`, `LLM.SPLIT_MODE: str = "layer"`.
- DB 컬럼 `llm_backend TEXT NOT NULL DEFAULT 'auto'`,
  `llm_split_mode TEXT NOT NULL DEFAULT 'layer'`를 `sql_schema`의 기존 추가 컬럼
  방식으로 등록한다.
- 키 매핑 표에 `"llm_backend": "BACKEND"`, `"llm_split_mode": "SPLIT_MODE"` 추가.
- 로드 시 정규화: `normalize_backend(value) -> "auto"|"vulkan"|"cuda"`(알 수 없으면
  `"auto"`), `normalize_split_mode(value) -> "layer"|"row"`(알 수 없으면 `"layer"`).
  `gpu_config.normalize_cache_type`와 같은 자리에 둔다.

### 5-2. LLM 탭 (`Ui/web/js/tabs/llm.js`·`llm/gpu.js`)

GPU 카드 영역에 드롭다운 둘을 추가한다.

- **실행 백엔드**: `자동 / Vulkan / CUDA`. 서버가 내려주는 `cuda_supported`
  (Windows면 true)가 false면 CUDA 항목을 비활성하고 툴팁 "이 OS는 Vulkan만
  지원"을 단다. Windows에서 CUDA 미설치(`llama_installed_builds.cuda`가 null)면
  항목은 선택 가능하되 선택 시 안내문 "라이브러리 탭에서 llama.cpp (CUDA)를
  받으세요. 재시작 후 반영됩니다"를 카드 안에 표시한다. 저장은 허용한다.
- **다중 GPU 분할 방식**: `레이어 분할 / 행 분할(텐서 병렬)`. 활성 조건은
  프런트에서 계산한다. 백엔드 드롭다운이 `CUDA`이거나 `자동`이면서 체크된 GPU가
  전부 NVIDIA(`gpu_vendor_id === 0x10DE`)이고, 체크된 GPU가 2장 이상일 때만 활성.
  그 외에는 잠그고 사유를 표시한다("Vulkan은 미지원", "GPU 2장 이상 필요").
  잠긴 상태의 저장값은 서버 쪽 `effective_split_mode` 강등이 안전망이다.

두 드롭다운은 GPU 체크박스 변경 이벤트에 반응해 활성 상태를 다시 계산한다.

### 5-3. 상태 표시

- 서비스 상태 페이로드에 중첩 객체 `llm_backend: {active, label, reason}`을 추가한다
  (`active`는 `"vulkan"`/`"cuda"`/`null`, `label`은 `"CUDA 13.3"` 등). 값은
  `self.llm_backend_decision`에서 오고, 아직 결정 전이면 `{active: null, label: "",
  reason: ""}`이다. 세 키를 평평하게 늘어놓는 대신 한 객체로 묶어 "결정 전"을
  객체 하나로 판별하게 한다.
- LLM 탭 GPU 카드 상단과 모니터링 탭 서비스 행에 "실행 중: CUDA 13.3 (자동)" 또는
  "실행 중: Vulkan (CUDA 실패로 폴백: <원인>)"으로 노출한다. LLM이 내려가 있으면
  표시하지 않는다.
- **사유 억제**: 비NVIDIA PC·리눅스에서 정상인 사유는 라벨에 붙이지 않는다 —
  괄호로 달리면 "CUDA를 설치하라"는 재촉으로 읽히는데 사용자가 할 일은 없다.
  모니터링 탭은 사유가 `"CUDA 실패로 폴백"`으로 시작할 때만 `· <사유>`를 붙이고
  (라벨 자체는 항상 표시), LLM 탭은 `"CUDA 미설치"`·`"이 OS는 Vulkan만 지원"`·
  `"선택 GPU 없음"`으로 시작하는 사유일 때 괄호를 생략한다. 두 탭은 서로 import
  하지 않으므로 목록은 파일마다 두고 상대를 가리키는 주석을 단다.
- 라이브러리 탭 CUDA 항목 제목은 Vulkan과 같은 방식으로 설치 빌드 번호를 붙인다.
- 관리 UI 초기 상태(`/api/state`)에 `cuda_supported`(bool),
  `cuda_availability: {version, reason}`,
  `llama_installed_builds: {vulkan, cuda, cuda_version}`,
  `cuda_item: {enabled, reason, version}`을 싣는다.
- `cuda_item`은 `DownloadManager.essential_items`의 `LlamaCppCuda` 항목
  (`enabled`/`disabled_reason`/`cuda_version`)을 그대로 옮긴 것이며
  (`DownloadManager.cuda_item_payload()`), **라이브러리 탭 CUDA 행 제목은 이것을
  본다**. `cuda_availability`는 요청마다 GPU를 다시 열거한 값이라, 기동 시 열거가
  일시적으로 실패했으면 행의 활성 여부(잡 구성은 기동 시 확정)와 어긋난 제목이
  나온다 — 버튼이 비활성인데 제목만 "선택 · …"인 상태. 제목과 버튼은 같은 근거를
  봐야 한다. `cuda_availability`는 LLM 탭 등 다른 소비자를 위해 그대로 둔다.

### 5-4. 기동 실패 진단 (`failure_diagnosis.py`)

다음 패턴에 진단 문구를 추가한다.

| 패턴 | 문구 |
|---|---|
| `select_backend` 오류(CUDA 미설치) | 그 `error` 문구 그대로 |
| `select_backend` 오류(혼합 GPU) | 그 `error` 문구 그대로 |
| stderr에 `cudart64`·`cublas64`·`cublasLt64` 로드 실패 | "CUDA 런타임 DLL을 찾지 못했습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 다시 받으세요" |
| stderr에 `CUDA driver version is insufficient`·`cudaErrorInsufficientDriver`·`unsupported display driver` | "NVIDIA 드라이버가 오래되어 CUDA 빌드를 실행할 수 없습니다. 드라이버를 업데이트하거나 백엔드를 Vulkan으로 바꾸세요" |
| stderr에 `no CUDA-capable device is detected`·`cudaErrorNoDevice` | "CUDA에서 사용할 GPU를 찾지 못함 — LLM 탭의 GPU 선택이 NVIDIA인지, 드라이버가 정상인지 확인하거나 실행 백엔드를 Vulkan으로 바꾸세요" |
| stderr에 `does not support split buffers` | "현재 백엔드는 행 분할을 지원하지 않습니다. 분할 방식을 레이어로 바꾸세요" |

CUDA 규칙은 기존 GPU·메모리 부족 규칙 **뒤에** 둔다 — `CUDA out of memory` 같은 줄이
DLL·드라이버 규칙이 아니라 메모리 부족 규칙으로 먼저 잡혀야 안내가 맞는다.

## 6. 범위 밖

- Ubuntu CUDA(프리빌드 없음). Ubuntu는 Vulkan 고정이며 UI에서 CUDA가 비활성이다.
- TTS·감정분석·화자 검증(ONNX WebGPU, sherpa-onnx)은 변경하지 않는다.
- main GPU 선택 UI, ROCm·SYCL 백엔드.
- 컨텍스트·KV 캐시·swa-full 등 튜닝값의 CUDA 재측정. 이 기능이 붙은 뒤 별도
  트랙으로 다룬다. 현재 인자 세트를 두 백엔드가 그대로 공유한다.
- CUDA 전용 옵션(플래시 어텐션 강제 등).
- 드라이버 업데이트로 CUDA 버전이 바뀐 뒤 남는 구버전 접두어 폴더·cudart zip 정리.

## 7. 테스트

### 7-1. 단위 테스트 (서버, pytest)

- `backends.py`: OS·백엔드·CUDA 버전 조합별 아카이브명·폴더명·정규식 왕복.
  Ubuntu에서 `cuda` `supported=False`.
- `nvidia_driver.py`: `driverVersion` 비트 해석(실제 값 픽스처 1개 이상),
  `pick_cuda_version` 경계값 527/528/579/580, `cuda_availability`의 세 사유.
- `releases.py`: b10830 실제 자산명 픽스처로 백엔드별 URL 추출, cudart URL 추출,
  CUDA 자산 없는 릴리즈에서 Vulkan만 성공하고 CUDA `url_for`는 `RuntimeError`.
- `binaries.py`: 두 백엔드 폴더 공존 스캔, cudart 병합 해제, cudart DLL 누락 시
  미설치 판정, 백엔드별 구버전 정리가 서로를 지우지 않음, `.part` 잔재 정규식이 세
  파일명을 모두 잡음.
- `backend_select.py`: 강제·자동 × 설치·미설치 × NVIDIA 전용·혼합·없음 × OS 표
  테스트. `visibility_env`의 UUID CSV 형식과 순서. `effective_split_mode` 강등 규칙.
- `registry.py`·`essential_check.py`: NVIDIA 유무·드라이버 기준·OS별 `enabled`와
  사유 문구, CUDA는 필수 점검을 막지 않음.
- `downloads.py`: CUDA 잡이 본체 → cudart 순서로 받고 cudart 재사용 조건을 지킴.
- supervisor: 가짜 프로세스로 CUDA 즉사 → Vulkan 재시도 1회 → 사유 기록.
  `fallback_allowed=False`면 재시도 없음. 재시도 시 `env_llm`에 CUDA 키 부재.
- 설정 왕복·DB 컬럼 존재·알 수 없는 값 정규화, 상태 페이로드 필드.
- ASR·컨셉 생성이 LLM 결정과 같은 백엔드·env를 쓰는지.

### 7-2. 실측 체크리스트 (사용자 협조)

1. Vulkan `deviceUUID`와 `CUDA_VISIBLE_DEVICES=GPU-<uuid>`가 같은 카드를 잡는지.
   단일 GPU와 다중 GPU에서 각각 `llama-server` 로그의 장치명·VRAM으로 확인.
2. 라이브러리 탭 "전부 다운로드"로 Vulkan+CUDA+cudart가 받아지고 재시작 후 상태에
   "CUDA 13.3 (자동)"(또는 12.4)이 뜨는지.
3. 강제 Vulkan ↔ CUDA 전환 후 재시작, 혼합 GPU 오류 문구, 드라이버 기준 미달 PC의
   비활성 표시.
4. RTX 3090 x2에서 `layer`와 `row`의 프롬프트 처리·토큰 생성 속도 비교. 수치는
   부록 A에 기록한다.
5. cudart DLL을 일부러 지운 뒤 자동 모드 폴백과 상태 라벨 확인. 강제 CUDA에서는
   진단 문구 확인.
6. ASR 인스턴스와 컨셉 생성이 LLM과 같은 백엔드로 뜨는지 로그 확인.
7. Vulkan 강제 상태에서 채팅·자비스·관찰 흐름이 기존과 동일한지(회귀).

## 8. 작업 순서 감

백엔드 정의·드라이버 판정 → 릴리즈·설치 → 레지스트리·다운로드 잡 → 선택 로직·env
→ 기동·폴백 → 설정·UI·상태 → 진단 문구. 각 단계는 앞 단계의 테스트 위에 쌓인다.
세부는 구현 플랜에서 확정한다.

## 부록 A. 실측 기록

- **2026-09-07 코드 리뷰 중 실측(RTX A6000, 드라이버 596.72)**: Vulkan `deviceUUID`가
  `nvidia-smi -L`의 UUID(`95de8513-cbba-5dce-fe20-c4a709f94d14`)와 동일함을 확인.
  `driverVersion`의 10/8/8비트 해석 결과도 596.72와 일치 → §7-2 체크리스트 1번의
  UUID 동일성·드라이버 해석 부분 해소. 나머지 항목은 미실측.
