# TTS/필터 탭 통합 설계

날짜: 2026-07-24
브랜치: ui-layout-rebuild
선행: TTS 3모드 (완료, a15f4779)

## 1. 목표

- TTS 탭과 필터 탭을 하나의 **"TTS/필터"** 탭으로 통합
- TTS 고급 설정 메뉴(페이지+이동 버튼) 제거
- 음절 커팅(text_split_method)을 **cut5 고정** (설정 항목에서 제외)
- SQL 불러오기 버튼 1개로 통합 (TTS+필터 설정 동시 로드)

## 2. UI (Ui/untitled.ui)

- `tab_27` 타이틀 "TTS" → **"TTS/필터"**.
- 최종 구성(위→아래): TTS 모드 3라디오(TTSEnableGroup) → 언어(groupBox_60) →
  **필터 GPU 사용 예/아니오(FilterGpuEnableGroup, 필터 탭에서 이동)** →
  SQL 불러오기 버튼(LoadCommandButtonTTS) 1개.
- 삭제: `page_4`(고급: 처리 방식/TextSplitMethodComboBox 포함) 전체,
  `TTSAdvancedButton`, `TTSGeneralButton`, `FilterTab` 페이지 전체,
  `LoadCommandButtonFilter`.
- `TTSstackedWidget`은 page_3 단일 페이지 컨테이너로 유지 (구조 단순화 목적의
  래퍼 제거는 위험 대비 이득 없음 — 1페이지 스택은 일반 컨테이너와 동일 동작).
- `FilterGpuEnableGroup`은 tab_27 레이아웃에서 TTSstackedWidget 다음,
  LoadCommandButtonTTS 이전 항목으로 배치.

## 3. cut5 고정

- `server_config.TTS.TEXT_SPLIT_METHOD = "cut5"` — 코드 상수. `_apply()`에서
  config 키 읽기 제거 (구버전 config에 키가 남아 있어도 무시).
- `Core/tts_client.py` 무변경 (상수를 그대로 페이로드에 전송 — 서버는 존중).
- UI 바인딩(`TextSplitMethodComboBox` set_combo/save 키) 제거.
- SQL: `tts_text_split_method` 컬럼 제거 — EXPECTED_SCHEMA/fetch_tts_settings/
  save_command/insert_default에서 삭제(28→27컬럼). 수동 마이그레이션
  `docs/sql/2026-07-24-drop-tts-text-split-method.sql` 신규 (미실행이어도 무해).

## 4. SQL 불러오기 버튼 통합

- `LoadCommandButtonTTS` 1개가 `fetch_tts_settings`→`_apply_llm_tts_ui`와
  `fetch_filter_settings`→`_apply_filter_ui`를 **순차 실행**
  (`ConfigBinder.on_command_fetch_tts_filter`로 개명).
- `on_command_fetch_filter` 삭제, `LoadCommandButtonFilter` 연결 삭제.
- 이 버튼은 필터 설정도 불러오므로 **TTS 끄기 상태에서도 활성 유지** —
  `_update_tts_ui_state`의 비활성 목록에서 제외 (남는 항목: groupBox_60만).

## 5. nav_controller

- `TTSAdvancedButton`/`TTSGeneralButton` 연결 2줄 + `on_tts_advanced`/
  `on_tts_general` 슬롯 삭제 (버튼 삭제 시 무조건 connect가 AttributeError로
  GUI 기동을 깨뜨리므로 필수).

## 6. 무변경

- DB의 `tts_enable`/`tts_language`/`filter_use_gpu` 컬럼과 값 의미,
  `fetch_filter_settings`, TTS 3모드 동작, tts_client.

## 7. 테스트

- server_config: TEXT_SPLIT_METHOD가 config 키와 무관하게 항상 "cut5".
- sql: fetch_tts_settings SELECT에서 tts_text_split_method 부재,
  save_command/EXPECTED_SCHEMA에서 제거 확인 (기존 제거 검증 패턴에 추가).
- config_binding: 통합 fetch가 두 fetch를 모두 호출·적용하는지.
- UI 로드: 삭제 위젯 부재 + FilterGpuEnableYes/No가 여전히 존재 +
  탭 타이틀 "TTS/필터" 확인.
- 수동: GUI 기동 → 통합 탭 육안 + SQL 불러오기 1회.
