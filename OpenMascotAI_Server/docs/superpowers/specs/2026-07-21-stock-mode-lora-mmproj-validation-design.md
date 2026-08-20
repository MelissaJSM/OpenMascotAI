# 순정모드(LoRA on/off) + LoRA/mmproj 기동 검증 설계

작성일: 2026-07-21
상태: 설계 확정 (사용자 승인)

## 목표

서버 LLM 탭의 모델 선택 기능을 보완한다.

1. **순정모드 라디오 버튼**: LoRA를 제외하고 베이스 GGUF만으로 구동하는 토글.
   - ON(예) = LoRA 제외(순정 구동), OFF(아니오) = LoRA 포함 구동. 기본값 OFF.
   - 저장된 LoRA 경로를 지우지 않고도 일시적으로 순정 구동을 전환하는 스위치다.
2. **기동 시 파일 검증**: 서버(`Core/LlamaCpp/server.py`)가 기동 중 아래 조건에서
   명확한 에러 메시지를 남기고 종료(exit 1)한다. 기존 UI의 LLM 프로세스 비정상 종료
   처리(`_handle_unexpected_exit`)가 이를 받아 전체를 "오류 발생"으로 정지시킨다.

## 검증 규칙 (진실 공급원 = server.py)

| 상황 | 동작 |
| --- | --- |
| mmproj 미지정 + 자동 탐색 실패 | **에러 종료** (기존 "텍스트 전용 폴백" 제거) |
| mmproj 지정됐으나 파일 없음 | **에러 종료** |
| vision chat handler 로드 실패 | **에러 종료** (기존 폴백 제거) |
| `--lora_path` 지정됐으나 파일 없음 | **에러 종료** |
| `--lora_path` 미지정 | LoRA 없이 베이스만 로드 (정상, 기존 동작) |

- mmproj는 **필수**로 취급한다(비전 항상 요구). `vision_enabled`는 사실상 항상 True.
- 검증은 `Llama()` 로드 전에 `os.path.isfile()`로 수행해 불친절한 네이티브 크래시 대신
  원인을 바로 알 수 있는 메시지를 남긴다.

## UI 흐름 (Ui/server_control.py)

- 순정모드 ON → `--lora_path`를 아예 전달하지 않음 (경로가 저장돼 있어도 무시, 검증도 생략).
- 순정모드 OFF + LoRA 경로 있음 → `--lora_path` 전달. 파일 없으면 서버가 에러 종료.
- 순정모드 OFF + LoRA 미선택 → `--lora_path` 미전달, LoRA 없이 구동 (에러 아님).
- 순정모드 ON + LoRA 미선택과 OFF + 미선택은 결과가 같다(둘 다 순정 구동). 의도된 중복.

## 컴포넌트별 변경

### 1. Ui/untitled.ui
- LLM 탭 LoRA 선택 영역에 "순정모드" 라벨 + 예/아니오 라디오 쌍 추가
  (`StockModeButtonYes` / `StockModeButtonNo`, 전용 buttonGroup, 기본 체크 = 아니오).
- 기존 `MemorySummaryButtonYes/No`, `TTSEnableButtonYes/No` 패턴을 따른다.

### 2. Core/server_config.py
- `LLM.STOCK_MODE: bool = False` 추가.
- `_apply()`에서 `LLM.STOCK_MODE = bool(data.get("STOCK_MODE", False))`.

### 3. Ui/config_binding.py
- 저장: `"STOCK_MODE": get_radio("StockModeButtonYes", "StockModeButtonNo", False)`.
- 로드(`_apply_llm_tts_ui`): `set_radio(("StockModeButtonYes", "StockModeButtonNo"),
  data.get("STOCK_MODE", data.get("llm_stock_mode")))` — config.json/DB 공용.

### 4. Ui/server_control.py
- `--lora_path` 전달 조건에 `not server_config.LLM.STOCK_MODE` 추가.
- 순정모드일 때 로그로 "순정모드: LoRA 제외 구동" 남김.

### 5. Core/LlamaCpp/server.py
- mmproj 확정 경로가 없거나 `os.path.isfile()` 실패 → `❌` 메시지 + `sys.exit(1)`.
- `_build_chat_handler`: 폴백(None 반환) 경로 제거, 실패 시 에러 종료.
- `args.lora_path`가 truthy인데 파일 없음 → `❌` 메시지 + `sys.exit(1)`.

### 6. Core/sql.py + Core/sql_schema.py (DB)
- `EXPECTED_SCHEMA["serverSettings"]["columns"]`에 `"llm_stock_mode": "TINYINT(1) DEFAULT 0"` 추가.
  → SQL 탭 **"SQL 테이블 등록" 버튼**이 멱등 프로비저닝하므로 수동 ALTER 불필요.
  (기존 미결이던 `llm_mmproj_path`/`llm_lora_path` 컬럼도 같은 버튼으로 추가된다.)
- `fetch_llm_settings` SELECT에 `llm_stock_mode` 추가.
- `save_command` UPSERT의 컬럼/VALUES/UPDATE 절 + values 튜플에 `llm_stock_mode`
  (`int(server_config.LLM.STOCK_MODE)`) 추가.
- `insert_default_server_settings`(sql.py values 튜플)와
  `INSERT_DEFAULT_SERVER_SETTINGS_SQL`(sql_schema.py) 플레이스홀더 순서를 맞춰 추가.

## 에러 처리

- 서버 측 검증 실패는 stdout `❌` 메시지 + exit 1. `server_control._on_finished`가
  비정상 종료를 감지해 `_handle_unexpected_exit()` → 전체 정지 + "오류 발생" 표시 (기존 경로 재사용).
- UI 측 사전 검증은 추가하지 않는다 (검증 로직 중복 방지, 서버가 단일 진실 공급원).

## 테스트

- `tests/test_llamacpp_server.py`: mmproj 미확보/파일 없음/handler 실패 → exit,
  lora_path 파일 없음 → exit, lora_path 미지정 → 정상 통과.
- `tests/test_ui_controllers.py`: 순정모드 라디오 저장/로드 왕복,
  순정모드 ON일 때 `--lora_path` 미전달 / OFF+경로 있음일 때 전달.
- `tests/test_server_config.py`: `STOCK_MODE` 로드 기본값(False)/명시값 반영.

## 롤백

순정모드 OFF(기본값)이면 기존 동작과 동일하게 LoRA 포함 구동이므로, UI 변경만으로는
동작 변화가 없다. 검증 강화로 인해 기존에 "조용히 텍스트 전용"으로 뜨던 구성은 이제
에러로 멈추는데, 이는 의도된 변경이다(잘못된 구성을 조기에 드러냄).
