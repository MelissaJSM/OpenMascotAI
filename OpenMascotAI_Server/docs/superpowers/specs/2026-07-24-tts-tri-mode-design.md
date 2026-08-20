# TTS 3모드 (GPU/CPU/끄기) 설계

날짜: 2026-07-24
브랜치: ui-layout-rebuild
선행: 2026-07-23 ONNX 전환 정합화 (완료)

## 1. 목표

TTS 활성화 설정을 예/아니오 2단에서 **GPU 모드 / CPU 모드 / 아니오** 3단으로 확장한다.
CPU 모드는 ONNX TTS 서버를 `CPUExecutionProvider` 단독으로 강제 기동한다
(GPU가 약하거나 LLM에 VRAM을 몰아주고 싶은 환경용).

## 2. 데이터 표현 (결정)

- **SQL**: 기존 `serverSettings.tts_enable TINYINT(1)` 컬럼 재사용.
  값 의미: **0=끄기, 1=GPU 모드, 2=CPU 모드**.
  TINYINT(1)의 (1)은 표시 폭일 뿐 저장 범위는 -128~127이므로 2 저장에 문제 없음.
  스키마 변경·마이그레이션 불필요. 기존 데이터(0/1)는 의미 그대로 호환.
- **config.json**: 새 키 `TTS_MODE` (int 0/1/2). 구버전 키 `TTS_ENABLE`(bool)이
  남아 있으면 true→1, false→0으로 해석 (TTS_MODE가 있으면 우선).
- **server_config**: `TTS.TTS_ENABLE: bool` → `TTS.TTS_MODE: int` (기본 0).
  파생 bool은 두지 않는다 — 호출부에서 `TTS_MODE != 0`으로 판단.

## 3. 서버 기동 (Ui/server_control.py + Core/GptSoVits/api_v2.py)

- `api_v2.py`에 CLI 인자 추가: `-d/--device {auto,cpu}` (기본 auto).
  `cpu`면 `OnnxTTSPipeline(onnx_dir, providers=["CPUExecutionProvider"])`,
  `auto`면 기존과 동일(pick_providers: WebGPU→DML→CPU). GptSoVits 수정은 이 1곳
  (+README 실행 섹션 한 줄).
- `server_control.start()`:
  - TTS_MODE == 0: 기동 생략 + 포트 검사 제외 (기존 '아니오' 동작)
  - TTS_MODE == 1: `-d auto` 명시 전달
  - TTS_MODE == 2: `-d cpu` 전달

## 4. UI (Ui/untitled.ui + config_binding + system_controller)

- 라디오 3개로 교체: `TTSModeGpuButton`("GPU 모드"), `TTSModeCpuButton`("CPU 모드"),
  `TTSModeOffButton`("아니오"). 기존 `TTSEnableButtonYes`/`TTSEnableNo`는 삭제.
  기본 체크는 '아니오'(기존 .ui 관례 유지).
- 종속 위젯 활성화(`_update_tts_ui_state`): GPU 또는 CPU 체크 시 활성.
  세 라디오 모두 toggled를 핸들러에 연결.
- config_binding:
  - 로드: `data.get("TTS_MODE", data.get("tts_enable", 레거시 TTS_ENABLE 해석))` →
    해당 라디오 체크. 키 없으면 상태 보존.
  - 저장: 라디오 상태 → `"TTS_MODE": 0|1|2`.
- SQL 라운드트립: fetch_tts_settings의 `tts_enable`(0/1/2)이 그대로 라디오에 반영.

## 5. SQL 코드 (Core/sql.py, Core/sql_schema.py)

- `save_command`/`insert_default_server_settings`의
  `1 if TTS.TTS_ENABLE else 0` → `int(TTS.TTS_MODE)`.
- EXPECTED_SCHEMA의 tts_enable 항목에 주석으로 값 의미(0=off/1=gpu/2=cpu) 명시
  (DDL은 무변경).

## 6. 무변경

- `Core/tts_client.py` (EP는 서버 쪽 결정), DB 스키마/마이그레이션, tts_language 등.

## 7. 테스트

- server_config: TTS_MODE 기본 0, 0/1/2 로드, 레거시 TTS_ENABLE true/false 해석,
  TTS_MODE 우선순위.
- server_control: 모드 0 → TTS 프로세스 미기동+포트검사 제외 / 모드 1 → 기동 인자에
  `-d auto` / 모드 2 → `-d cpu` (기존 TTS_ENABLE 기반 테스트 4개 갱신).
- config_binding/UI: 3라디오 라운드트립(로드 0/1/2, 저장 0/1/2), 키 없으면 보존,
  DB 소문자 키(tts_enable) 반영, 종속 위젯 활성화 조건.
- sql: values의 tts_enable 자리에 TTS_MODE int가 들어가는지.
- 수동: GPU 모드/CPU 모드 각각 서버 기동 후 발화 1회 (CPU 모드에서
  `[onnx_infer] providers: ['CPUExecutionProvider']` 로그 확인).
