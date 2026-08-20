# LLM 탭 MTP(Multi-Token Prediction) 지원 설계

날짜: 2026-08-03
상태: 승인됨

## 배경

llama-server 전환(b10173→자동 업데이트, 현재 b10217)으로 speculative decoding 체계가
사용 가능해졌다. 실측 확인 결과 b10217은 `--spec-type`에 `draft-mtp`를 지원하며,
별도 draft/MTP GGUF는 `--spec-draft-model`(-md)로 지정한다.

모델별 MTP 제공 형태가 다르다:
- **분리형** (Gemma4류): MTP 가중치가 별도 GGUF로 배포됨 → `--spec-type draft-mtp` + `--spec-draft-model <mtp.gguf>`
- **통합형** (Qwen류): MTP 가중치가 베이스 GGUF에 내장됨 → `--spec-type draft-mtp`만

## 동작 규칙 (핵심)

MTP 경로의 유무가 분리형/통합형을 자연스럽게 결정한다. 별도 판별 로직은 없다.

| 상태 | 기동 인자 | 의미 |
|---|---|---|
| 라디오 끔 | (없음) | MTP 미사용 (기본) |
| 라디오 켬 + 경로 있음 | `--spec-type draft-mtp` + `--spec-draft-model <파일>` | 분리형 (Gemma4류) |
| 라디오 켬 + 경로 없음 | `--spec-type draft-mtp` | 통합형 (Qwen류) |

- **자동 선택 폴더** 버튼: 파일명에 `mtp`가 포함된 GGUF를 탐색해 배정하고,
  **발견 시 라디오 자동 켬 / 미발견 시 끔** (mmproj·LoRA 자동 배정과 같은 흐름).
  코어 GGUF가 없는 폴더(전부 초기화 경로, 2026-07-31 결정)면 MTP GGUF가 있어도
  배정하지 않고 끈다 — "코어 미선택 + MTP 켬" 혼합 상태 방지 (구현 중 결정).
- **수동 지정**: 항상 활성화. 지정하면 라디오도 자동으로 켠다. 통합형 사용자는 파일
  지정 없이 라디오만 켜면 된다. (파일 미발견이 곧 통합형이라는 보장이 없으므로 —
  파일을 다른 폴더에 둔 경우 — 버튼을 잠그지 않는다.)
- **해제**: 경로를 지우면서 **라디오도 끈다**. 분리형 파일을 해제한 뒤 라디오가 켜진
  채 남으면 MTP 미지원 베이스에서 기동 실패하는 함정이 생기기 때문. 통합형으로
  쓰려면 해제 후 라디오만 다시 켠다.
- 순정모드(LoRA 제외)와 MTP는 서로 무관 — 순정모드여도 MTP 설정은 그대로 적용된다.
- **MTP 끔이면 잔존 MTP_PATH를 검증하지 않는다** — 호출부(`server_control`)가 끔 상태에서는
  경로를 `resolve_model_files`에 아예 넘기지 않는다. 꺼진 기능의 잔존 경로(파일 삭제됨)가
  기동을 막으면 안 되기 때문 (LoRA를 순정모드에서 검증하지 않는 선례와 같은 취지 —
  다만 판단은 호출자 쪽. 구현 중 결정, 2026-08-03).

## UI (Ui/untitled.ui)

`loraRowLayout` 바로 아래에 같은 패턴의 행 하나 추가:

```
[MTP] [(미지정)                    ] [MTP 사용] (네)(아니오) [수동 지정] [해제]
```

위젯 이름 (LoRA 행 네이밍 관례 그대로):
- `MtpStatusLabel` — "MTP" 라벨
- `MtpPathTextBrowser` — 경로 표시, 플레이스홀더 "(미지정)"
- `MtpEnableLabel` — "MTP 사용" 라벨
- `MtpEnableGroup` — 라디오 컨테이너 (`MtpEnableButtonYes` / `MtpEnableButtonNo`, 기본 아니오)
- `MtpFindButton` — "수동 지정"
- `MtpClearButton` — "해제"

## Core 변경

### Core/LlamaCpp/autoselect.py
- `resolve_model_folder`에 `"mtp"` 키 추가: 파일명에 `mtp` 포함 `*.gguf`.
- 분류 우선순위: mmproj → mtp → lora. 셋 다 코어 모델 후보에서 제외.

### Core/LlamaCpp/server_args.py
- `build_server_args`에 `mtp_enabled: bool = False`, `mtp_path: str = ""` 파라미터 추가
  → 동작 규칙 표대로 인자 조립. `--spec-draft-model`은 일반 단일 인자라 LoRA의
  FNAME:SCALE 콜론 문제가 없으므로 절대경로를 그대로 넘긴다.
- `resolve_model_files`에 MTP 경로 검증 추가: 지정됐는데 파일이 없으면 ValueError
  (LoRA와 동일 패턴).

### Core/server_config.py
- `LLM.MTP_PATH: str = ""`, `LLM.MTP_ENABLED: bool = False` 필드 + `_apply` 반영.

### GPU 배치
draft 모델 GPU 배치(`-ngld`, `--spec-draft-device` 등)는 llama-server 기본값(auto)에
맡기고 UI에 노출하지 않는다 (YAGNI). `--spec-draft-n-max` 등 세부 파라미터도 동일.

## 저장·복원 배선

- `config.json`: `MTP_PATH`, `MTP_ENABLED` 키.
- DB: `llm_mtp_path VARCHAR(500) DEFAULT ''`, `llm_mtp_enabled TINYINT(1) DEFAULT 0` —
  `sql_schema.py`/`sql.py`의 LoRA 컬럼(fetch/save/upsert)과 동일 패턴.
  기존 DB는 SQL 탭 테이블 등록 버튼으로 반영 (기존 관례).
  관리자 수동 실행용 `docs/sql/server_settings_schema.sql`에도 ALTER 2줄 추가.
- `Ui/config_binding.py`: 3곳 추가 —
  - 로드 `_apply_llm_tts_ui`: `set_model_path("MtpPathTextBrowser", ...)` +
    `set_mtp_enabled(bool(...))` (라디오 설정은 자동 선택·수동 지정·해제·로드
    4개 흐름 모두 `set_mtp_enabled` 단일 진입점을 쓴다 — 구현 중 단일화),
    DB 폴백 키 `llm_mtp_path`/`llm_mtp_enabled`. 키가 없으면 기존 UI 상태 보존.
  - 저장 `save_config`: `MTP_PATH`, `MTP_ENABLED` 수집.
  - 자동 선택 `apply_auto_select`: `picked["mtp"]` 배정 + 발견 여부로 라디오 설정.
- `Ui/system_controller.py`: `MtpFindButton`/`MtpClearButton` 배선
  (mmproj 버튼 핸들러와 동일 패턴). 수동 지정 성공 시 라디오 켬, 해제 시 라디오 끔.
- `Ui/server_control.py`: 기동 시 `server_config.LLM.MTP_*`를 읽어
  `resolve_model_files` 검증과 `build_server_args` 호출에 전달.

## 오류 처리

미지원 모델에서 라디오를 켠 채 기동하면 llama-server가 stderr 에러로 죽는다 →
기존 `Core/failure_diagnosis.py`에 MTP/spec 관련 **규칙 1건**(내부 정규식 5개 —
b10217 실문자열의 실패어 선행 어순까지 커버) 추가:

- 원인: 모델이 MTP를 지원하지 않거나 MTP GGUF가 잘못됨
- 해결: MTP 사용을 끄거나 올바른 MTP GGUF를 지정하세요

## 테스트

기존 테스트 파일 관례를 따른다:
- `tests/test_server_args.py`: 인자 조립 3케이스 (끔/분리형/통합형) + 검증 실패.
- `tests/test_model_autoselect.py`: mtp 탐색, 코어 후보 제외, 우선순위.
- `tests/test_server_config.py`: MTP 키 로드/기본값.
- config_binding 관련 테스트: 저장·복원·자동 선택 시 라디오 동기화.
- `tests/test_sql_register.py`: 스키마 컬럼 존재.

실모델 스모크(Gemma4 MTP GGUF 실기동)는 구현 후 수동 확인 항목으로 남긴다.

## 결정 이력

- 판별 방식: 파일명/폴더 자동 탐색 (mmproj 패턴). GGUF 메타데이터 파싱은 유지보수
  부담으로 기각.
- 기본값: MTP 파일 발견 시 자동 켜짐, 미발견 시 꺼짐.
- 구현 범위: MTP 전용 행 하나. 범용 speculative 그룹(spec-type 콤보 등)은 YAGNI 기각.
- 원 구상("통합형은 수동지정·해제 비활성화")과 달리 수동 지정을 항상 열어둠 —
  파일 미발견이 통합형이라는 보장이 없기 때문. 사용자 승인됨 (2026-08-03).
