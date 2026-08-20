# TTS·감정분석/검색분류 GPU 지정 부활 설계

날짜: 2026-08-01
상태: 승인됨

## 배경

TTS(GPT-SoVITS ONNX)와 필터(감정분석+검색분류 ONNX)는 현재 GPU on/off만
있고(`TTS_MODE`, `FILTER_USE_GPU`), 항상 기본 어댑터(보통 메인 GPU)를 쓴다.
LLM이 메인 GPU를 점유하는 동안 보조 작업을 다른 GPU로 돌릴 수 있도록,
LLM 탭과 같은 GPU 목록에서 **각각 1개의 GPU를 지정**할 수 있게 한다.

요구: LLM과 동일하게 **Windows/Ubuntu × NVIDIA/AMD/Intel** 전부 지원.

## 실측으로 확정된 기술 기반 (2026-08-01, onnxruntime 1.27.0)

- 기존 WebGPU EP provider option(`deviceId`)은 어댑터 선택이 아니라 컨텍스트
  캐시 키다(소스 확인). `powerPreference`만으로는 임의 GPU 지정 불가.
- **EP Devices API가 정공법**: `ort.get_ep_devices()`가 GPU 어댑터별
  WebGpuExecutionProvider 항목을 나열하며 metadata에 `LUID`(십진 문자열),
  `Description`, `DxgiAdapterNumber` 등이 있다.
  실측: A6000의 metadata LUID `63297` == Vulkan deviceLUID `0xF741`.
- `SessionOptions.add_provider_for_devices([ep_device], {})`로 특정 장치에
  세션을 고정할 수 있고, 이 경로로 실추론까지 검증 완료.
- 같은 물리 GPU가 여러 항목으로 나올 수 있다(백엔드/어댑터 중복). LUID가
  일치하는 항목은 정확히 1개였다 — LUID 매칭이 중복 문제도 해결한다.
- WebGPU EP는 벤더 중립(Dawn — Windows: D3D12 전 벤더 / 리눅스: Vulkan).

## 구성 요소

### 1. `Core/onnx_device.py` (신규) — 장치 매칭 공용 헬퍼

```python
def make_pinned_session_options(gpu_luid, gpu_name, gpu_vendor_id, gpu_device_id) -> SessionOptions | None
```

- `ort.get_ep_devices()`의 WebGpuExecutionProvider 항목에서 대상 선택:
  1. **LUID 일치** (Windows — metadata["LUID"] == str(gpu_luid))
  2. **PCI ID + 이름 일치** (리눅스 폴백 — hw.vendor_id/device_id와
     Description). 동일 모델 다중 GPU는 리눅스에서 베스트에포트
     (첫 후보 선택, 로그로 알림).
  3. 실패 → None (호출부가 기존 기본 어댑터 방식으로 동작)
- 반환 SessionOptions에는 `add_provider_for_devices` 적용 완료 상태.
- `get_ep_devices` 미지원 구버전 ORT면 None (하위 호환).
- 실패는 `_warn_once`류 dedup 로깅, 예외는 밖으로 내지 않는다.

### 2. `Core/gpu_info.py` — 매칭 키 노출

공개 dict에 3필드 추가(이미 내부 조회 중이거나 props에 있음):
- `gpu_luid`: int|None (Windows), `gpu_vendor_id`: int, `gpu_device_id`: int
  (Vulkan props.vendorID/deviceID — PCI ID)
- 서버 `/hb/state`·웹소켓에 추가 필드가 실려 나가는 것은 무해(클라이언트는
  모르는 필드 무시).

### 3. 세션 생성부 확장

- `Core/onnx_classifier.py` `create_session(model_path, use_gpu, pinned_so=None)`:
  pinned SessionOptions가 있으면 그것으로 세션 생성 시도 → 실패 시 기존
  WebGPU 기본 → CPU 폴백 체인 유지.
- `Core/emotion_analyzer.py`/`Core/intent_router.py`: 모델 로드 시
  `server_config.FILTER.FILTER_GPU_INDEX`를 `gpu_info` 목록에서 찾아 매칭
  키를 뽑아 `onnx_device`로 SessionOptions 생성 후 전달.
- `Lib/GptSoVits/GPT_SoVITS/onnx_infer/loader.py` `load_session`: 동일
  확장. TTS는 별도 프로세스이므로 매칭 키를 환경변수로 받는다:
  `TTS_GPU_LUID`, `TTS_GPU_NAME`, `TTS_GPU_VENDOR_ID`, `TTS_GPU_DEVICE_ID`
  (없으면 현행 동작). `api_v2.py`가 env를 읽어 loader에 전달.
- `Ui/server_control.py`: TTS 기동 시(`TTS_MODE==1`) 선택 gpu_id를
  `gpu_info` 목록에서 찾아 위 env 4종을 `env_tts`에 주입.

### 4. 설정·DB

- config.json: `TTS_GPU_INDEX`, `FILTER_GPU_INDEX` (int, Vulkan gpu_id).
  기본값 -1 = "자동(기본 어댑터)" — 미지정/매칭 실패와 동일 경로.
- `Core/server_config.py`: `TTS.TTS_GPU_INDEX`, `FILTER.FILTER_GPU_INDEX`.
- DB `server_settings`: `tts_gpu_index INT DEFAULT -1`,
  `filter_gpu_index INT DEFAULT -1` 컬럼 추가(`Core/sql_schema.py`,
  `Core/sql.py` 저장/조회) + `docs/sql/` 업그레이드 ALTER 문서.
  기존 DB는 수동 ALTER 1회 필요(기존 패턴과 동일).

### 5. UI — LLM식 슬롯 (라디오 단일 선택)

- `Ui/untitled.ui`: TTS 탭에 `TtsGpuImage{0..4}`/`TtsGpuLabel{0..4}`/
  `TtsGpuRadio{0..4}`, 필터 탭에 `FilterGpuImage{0..4}`/... 5슬롯씩 추가
  (LLM 탭과 동일한 시각 구성, 체크박스 대신 QRadioButton).
- `Ui/gpu_panel.py`: 슬롯 채우기 로직을 접두사 기반으로 일반화해 재사용
  (`GpuLabel{i}` ↔ `TtsGpuLabel{i}` ↔ `FilterGpuLabel{i}`). 슬롯↔gpu_id
  원칙은 LLM과 동일(위젯=슬롯 위치, 저장값=gpu_id).
- 활성화 조건: TTS 슬롯은 TTS_MODE==GPU일 때만, 필터 슬롯은
  FILTER_USE_GPU==예일 때만. 비활성 시 회색 처리.
- 라디오 기본값: 저장값이 유효하면 해당 슬롯, 아니면 슬롯 0.
- `Ui/config_binding.py`: 로드/저장 반영. 저장된 gpu_id가 현재 목록에
  없으면 -1(자동)로 강등.

## 오류 처리 (전 경로 공통 원칙)

지정 실패의 어떤 단계에서도 앱/서버는 멈추지 않는다:
매칭 실패 → 기본 어댑터 WebGPU → CPU 순 폴백, 각 강등은 dedup 로그 1회.

## 검증

- 단위 테스트: onnx_device 매칭(LUID/PCI+이름/실패/구버전 ORT),
  create_session·loader의 pinned 경로와 폴백 체인, server_control env 주입,
  UI 수집/복원(슬롯↔gpu_id, 자동 폴백), server_config/sql 저장.
- 실기기 스모크(단일 GPU): A6000 지정 시 add_provider_for_devices 경로로
  감정분석 실추론 + TTS 서버 기동 확인. 다중 GPU 분리 배치 실측은 장비
  확보 시.
