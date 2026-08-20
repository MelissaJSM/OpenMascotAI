# 라이브러리 다운로드 탭 재구성 — Gemma4_QAT 단일화 설계

날짜: 2026-08-03
상태: 승인됨

## 목적

라이브러리 탭의 모델 다운로드 영역을 실제로 쓰는 것만 남긴다.
현재 내부 탭 5개(필수 파일, Gemma3_Hiyori, Gemma3_Origin, Gemma4_Hiyori,
Gemma4_Origin)를 2개(필수 파일, Gemma4_QAT)로 줄이고, Gemma4_QAT 탭에는
E2B / E4B / 12B / 26B(A4B) / 31B 다섯 사이즈의 QAT 단일 다운로드만 둔다.

## 결정 사항 (사용자 확인 완료)

- 사이즈당 **단일 다운로드 행 1개** — 양자화 4단계(2.0/4.0/6.0/8.0) 선택과
  Hiyori/Origin 구분을 모두 제거한다 (QAT는 Q4_0 단일본 전제).
- Hugging Face 리포 ID(url_map)는 **빈 값 유지** — 기존 패턴대로
  "미업로드 → 버튼 클릭 시 안내"로 동작하고, 나중에 ID만 채우면 즉시 활성화.
- 키/위젯 접두어(소문자 표기)와 탭 이름은 아래로 확정:
  `Gemma4_e2b`, `Gemma4_e4b`, `Gemma4_12b`, `Gemma4_26b_a4b`, `Gemma4_31b`,
  탭 이름 `Gemma4_QAT`.

## 변경 내용

### 1. Ui/untitled.ui

- 내부 탭 4개 삭제: `Gemma3_Hiyori`, `Gemma3_Origin`, `Gemma4_Hiyori`,
  `Gemma4_Origin` (스택 위젯·이전/다음 버튼 포함 약 12,000줄).
- 새 탭 `Gemma4_QAT` 추가: QStackedWidget 없이 세로(QVBoxLayout)로 5행.
  각 행은 사이즈별 QGroupBox 하나에 기존 규약과 동일한 7종 위젯:
  - `{key}DownloadButton`, `{key}CancelButton`, `{key}ProgressBar`,
    `{key}PercentLabel`, `{key}SpeedLabel`, `{key}EtaLabel`, `{key}StatusLabel`
  - key는 위 5개 접두어.
- `필수 파일` 탭은 변경 없음.

### 2. Ui/model_registrys.py

- `_QUANT_LEVELS`, `_SIZE_TIERS`, `_GEMMA4_TIERS`, `_build_size_items` 기반의
  조합 생성 로직 삭제.
- `build_default_registry()`는 위 5개 키만 담은 items와 전부 빈 문자열인
  url_map을 반환한다.
- 필수 파일 레지스트리(`build_essential_registry`)는 변경 없음.

### 3. Ui/nav_controller.py

- Gemma 스택 페이지 이동(이전/다음) 로직 전부 삭제.
- LLM 탭의 일반/고급 전환(`LLMAdvancedButton`/`LLMGeneralButton`) 연결은
  유지한다 — 현재 이 클래스의 required_widgets 검사가 Gemma 위젯 부재 시
  LLM 버튼 연결까지 건너뛰므로, 검사 대상을 LLM 위젯만으로 바꾼다.

### 4. 테스트

- 옛 키(양자화 조합·Origin)를 참조하는 테스트를 새 5키 체계로 갱신:
  `tests/test_model_registrys.py`, `tests/test_ui_layout.py` 및 옛 키를
  참조하는 기타 테스트.
- Gemma4_QAT 탭 위젯 7종 존재와 탭 구성(필수 파일 + Gemma4_QAT 2개)을
  검증하는 테스트를 둔다.

## 영향 없음 (확인 사항)

- 저장 경로: `DownloadTask`가 키에 "Gemma"가 포함되면
  `Models/LLM/<key>`에 저장 — 새 키에도 그대로 적용.
- `Core/llm_handler.py`, `Core/LlamaCpp/autoselect.py`의 gemma4 언급은
  파일명 기반 로직이라 레지스트리 키와 무관.
- 다운로드 컨트롤러(`Ui/download_controller.py`)는 레지스트리 items를
  순회하며 위젯 이름 규약으로 바인딩하므로 코드 변경 불필요.

## 에러 처리

- 기존 동작 유지: url_map이 빈 값이면 다운로드 클릭 시
  "상태: 미업로드 (아직 다운로드할 수 없습니다)" 표시.
- 위젯 누락 시 해당 키는 바인딩을 건너뛰고 debug 로그만 남긴다(기존 동작).
