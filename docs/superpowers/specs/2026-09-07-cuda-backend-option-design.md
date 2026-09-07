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
| CUDA 버전 | 드라이버 버전으로 자동 선택(580 이상 13.3, 528 이상 12.4, 미만 불가) | 사용자가 버전을 몰라도 되고 Pascal 등 구형 카드도 살림. RTX 50은 13.3에서 네이티브 커널 |
| 백엔드 결정 | 설정 `자동/Vulkan/CUDA`, 기본 자동 | 자동으로 대부분 NVIDIA 사용자가 이득을 보고, 문제 시 Vulkan으로 되돌릴 수 있음 |
| 혼합 GPU | 자동은 선택 GPU가 전부 NVIDIA일 때만 CUDA. CUDA 강제 + 비NVIDIA 혼합은 기동 전 오류 | CUDA는 NVIDIA만 보이므로 혼합 시 AMD·Intel 카드가 조용히 빠지는 일을 막음 |
| CUDA 다운로드 대상 | Windows + NVIDIA 감지 + 드라이버 528 이상일 때만 활성 | 비NVIDIA PC에 약 650MB 낭비 방지. 나중에 카드를 바꾸면 라이브러리 탭에서 받으면 됨 |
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
- `pick_cuda_version(major: int) -> str | None`: 580 이상 `"13.3"`, 528 이상 `"12.4"`,
  미만 `None`.
- `cuda_availability(gpus) -> CudaAvailability(version: str | None, reason: str)`:
  NVIDIA GPU가 하나도 없으면 `(None, "NVIDIA GPU 없음")`, 있으나 기준 미달이면
  `(None, "NVIDIA 드라이버 528 이상 필요 (현재 5xx)")`, 충족하면 `(version, "")`.
  NVIDIA가 여러 장이면 가장 낮은 드라이버 major 기준(보통 동일).

`gpu_info._build_info`가 내보내는 dict에 `gpu_uuid`(하이픈 포함 표준 문자열
`xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`)와 `gpu_driver_raw`(원시 `driverVersion`)를
추가한다. 두 값은 웹 GPU 목록 API에도 그대로 실린다.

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
- cudart 보관: 빌드 번호가 없으므로 `Lib/LlamaCpp/cudart-<버전>.zip`으로 한 번
  받아 두고 이후 빌드 설치 때 재사용한다. 다운로드 잡은 이 파일이 존재하고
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
  `Lib/LlamaCpp`. `enabled`는 `system == "Windows"`이고
  `cuda_availability(gpus).version`이 있을 때만 `True`. 비활성 사유는
  `cuda_availability`의 `reason`을 그대로 쓴다. 라벨은 판정된 버전을 포함해
  `"llama.cpp (CUDA 13.3)"`.
- `build_essential_registry`는 GPU 목록을 인자로 받는다(테스트 주입 용이). 호출부는
  `gpu_info.get_all_vram_info()` 결과를 넘긴다.
- `_make_latest_release_job`은 항목의 백엔드에 맞는 URL을 받고, CUDA면 본체 → cudart
  순서로 두 파일을 받은 뒤 `install_from_archive(backend=cuda)`를 호출한다. 진행률은
  두 파일 합산 바이트 기준이다. `already_installed`는 같은 빌드의 CUDA 폴더가
  완성돼 있을 때만 참이다.
- 기존 "전부 다운로드" 버튼이 두 항목을 함께 받는다. 별도 버튼은 두지 않는다.
- `llama_installed_build()`는 백엔드별로 확장한다:
  `llama_installed_builds() -> {"vulkan": "b10830" | None, "cuda": "b10830" | None}`.
  라이브러리 탭 제목은 각 항목이 자기 백엔드 값을 쓴다.
- `essential_check`: `LlamaCpp`는 지금처럼 필수. `LlamaCppCuda`는 점검 목록에
  "선택" 등급으로 넣어 설치 여부만 보고하고, 없어도 기동을 막지 않는다.

## 4. 백엔드 선택·기동·GPU 매핑·분할·폴백

### 4-1. 백엔드 선택 (`Core/LlamaCpp/backend_select.py`, 신규, 순수 함수)

```
select_backend(setting, gpus, installed, system) -> BackendDecision
```

- `setting`: `"auto"` / `"vulkan"` / `"cuda"`.
- `gpus`: 설정 `LLM.GPU_INDEX`에 해당하는 gpu_info dict 목록(선택 GPU만).
- `installed`: `{"vulkan": ServerBinary | None, "cuda": ServerBinary | None}`.
- 반환 `BackendDecision(backend: Backend, binary: ServerBinary | None, reason: str,
  fallback_allowed: bool, error: str)`. `error`가 비어 있지 않으면 기동 불가다.

규칙(위에서 아래로 첫 일치):

1. `system != "Windows"` 또는 `setting == "vulkan"` → vulkan. 사유 `"설정"` 또는
   `"이 OS는 Vulkan만 지원"`.
2. `setting == "cuda"`:
   - CUDA 미설치 → `error="CUDA 바이너리가 설치되지 않았습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 받으세요"`.
   - 선택 GPU에 비NVIDIA 포함 → `error="CUDA는 NVIDIA GPU만 사용할 수 있습니다. 선택 GPU: <이름들>"`.
   - 통과 → cuda, `fallback_allowed=False`, 사유 `"설정"`.
3. `setting == "auto"`:
   - CUDA 설치됨 + 선택 GPU가 1장 이상이며 전부 NVIDIA → cuda,
     `fallback_allowed=True`, 사유 `"자동"`.
   - 그 외 → vulkan, 사유 `"CUDA 미설치"` 또는 `"비NVIDIA GPU 포함"`.
4. 어느 경로든 최종 백엔드가 vulkan인데 Vulkan 미설치면 `error`(기존 미설치 문구).

알 수 없는 `setting` 값은 `"auto"`로 취급한다.

### 4-2. GPU 가시성 env

```
visibility_env(decision, gpu_index_csv, all_gpus) -> dict[str, str]
```

- vulkan: `{"GGML_VK_VISIBLE_DEVICES": gpu_index_csv}` (기존과 동일. 빈 CSV면 빈 dict).
- cuda: `{"CUDA_VISIBLE_DEVICES": "GPU-<uuid>,GPU-<uuid>"}`. CSV의 인덱스 순서대로
  `all_gpus`에서 `gpu_uuid`를 찾아 나열한다. UUID가 없는 항목(비NVIDIA 등)은 4-1에서
  이미 걸러졌으므로 여기서는 `ValueError`로 방어만 한다.

UUID로 넘기면 CUDA 장치 순서가 나열 순서를 따르므로 `--tensor-split` 비율 위치와
`--main-gpu 0`이 선택 목록 순서와 일치한다. Vulkan `deviceUUID`와 CUDA UUID의
동일성은 NVIDIA 문서상 보장이지만 §7 실측 1번으로 확인한다.

지금은 LLM(`supervisor_launch._start_llm`), ASR(`_start_asr`), 컨셉 생성
(`concept_gen`) 세 곳이 각자 `GGML_VK_VISIBLE_DEVICES`를 쓴다. 셋 다
`visibility_env`를 부르도록 바꾸고, ASR과 컨셉 생성은 supervisor가 보관한 LLM
결정(`self.llm_backend_decision`)을 재사용한다. ASR의 GPU 인덱스는 지금처럼
`ASR.ASR_GPU_INDEX`를 쓰되, 그 GPU가 결정된 백엔드로 보이지 않으면(CUDA인데
비NVIDIA) 기본 장치로 띄우고 경고 로그를 남긴다.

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
3. 기동 후 기존 준비 감시(포트 응답 대기·프로세스 조기 종료 감지)에서 실패가
   확인되고 `decision.fallback_allowed`가 참이면, 결정을
   `BackendDecision(vulkan, reason="CUDA 실패로 폴백: <stderr 마지막 줄 또는 종료 코드>")`로
   바꿔 2번부터 한 번만 다시 수행한다. 재시도 전 `env_llm`의 CUDA 키는 제거한다.
4. 재시도도 실패하면 기존 실패 경로다. `fallback_allowed`가 거짓이면 재시도 없이
   바로 실패 경로다.

폴백 재시도는 프로세스 기동 단계에만 적용한다. 기동 성공 후 런타임 중 죽는 경우는
기존 재시작 정책을 따르며 백엔드를 바꾸지 않는다.

### 4-5. 컨셉 생성 (`concept_gen.py`)

임시 llama-server는 `self.llm_backend_decision`의 바이너리와 `visibility_env`를
쓴다. LLM이 아직 기동되지 않아 결정이 없으면 그 자리에서 `select_backend`를 한 번
호출하되 폴백은 하지 않는다(임시 구성이라 실패 시 사용자에게 바로 알린다).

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

- 서비스 상태 페이로드에 `llm_backend_active`(`"vulkan"`/`"cuda"`/`null`),
  `llm_backend_label`(`"CUDA 13.3"` 등), `llm_backend_reason`(사유)을 추가한다.
  값은 `self.llm_backend_decision`에서 온다.
- LLM 탭 GPU 카드 상단과 모니터링 탭 서비스 행에 "실행 중: CUDA 13.3 (자동)" 또는
  "실행 중: Vulkan (CUDA 실패로 폴백: <원인>)"으로 노출한다. LLM이 내려가 있으면
  표시하지 않는다.
- 라이브러리 탭 CUDA 항목 제목은 Vulkan과 같은 방식으로 설치 빌드 번호를 붙인다.
- 관리 UI 초기 상태에 `cuda_supported`, `cuda_availability`(버전·사유),
  `llama_installed_builds`를 싣는다.

### 5-4. 기동 실패 진단 (`failure_diagnosis.py`)

다음 패턴에 진단 문구를 추가한다.

| 패턴 | 문구 |
|---|---|
| `select_backend` 오류(CUDA 미설치) | 그 `error` 문구 그대로 |
| `select_backend` 오류(혼합 GPU) | 그 `error` 문구 그대로 |
| stderr에 `cudart64`·`cublas64`·`cublasLt64` 로드 실패 | "CUDA 런타임 DLL을 찾지 못했습니다. 라이브러리 탭에서 llama.cpp (CUDA)를 다시 받으세요" |
| stderr에 `CUDA driver version is insufficient` | "NVIDIA 드라이버가 오래되어 CUDA 빌드를 실행할 수 없습니다. 드라이버를 업데이트하거나 백엔드를 Vulkan으로 바꾸세요" |
| stderr에 `does not support split buffers` | "현재 백엔드는 행 분할을 지원하지 않습니다. 분할 방식을 레이어로 바꾸세요" |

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

(실측 후 채운다.)
