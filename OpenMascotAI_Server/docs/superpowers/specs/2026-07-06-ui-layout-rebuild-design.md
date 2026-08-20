# UI 레이아웃 재구축: 절대좌표 → Qt 레이아웃 시스템

## 배경 및 목적

`Ui/untitled.ui`는 Qt Designer에서 절대좌표(x/y/width/height) 기반으로 급하게 제작되어, 다음 세 가지 문제를 안고 있다.

1. Windows에서는 정상적으로 보이지만 Linux 환경에서는 배치가 깨진다.
2. 고정 해상도 기준으로 만들어져 창 크기 조절(확대/축소)이 되지 않는다.
3. 위젯 사이 간격을 유지해줄 spring(spacer) 기능이 없어 위치가 파괴된다.

이 문제들을 근본적으로 해결하기 위해 `.ui` 파일의 배치 엔진을 Qt의 레이아웃 시스템(`QVBoxLayout`/`QHBoxLayout`/`QGridLayout` + `QSizePolicy` + `QSpacerItem`) 기반으로 재구축한다.

## 근본 원인 분석

`Ui/untitled.ui`(13,850줄, 위젯 771개)를 조사한 결과:

- `<layout>` 요소가 전체에서 **3개**뿐이고, 그중 2개는 "About Me" 탭에만 존재한다.
- `<spacer>`/`QSpacerItem`은 **0개**.
- `sizePolicy` 지정은 **6개**뿐.
- 즉 모니터링, LLM, TTS, 라이브러리(하위 6개 탭), 캐릭터, SQL 탭의 내부 위젯은 전부 레이아웃 없이 절대좌표로만 배치되어 있다.
- 최상위 `QDialog`(`ProjectLucia`) 자체에는 레이아웃이 전혀 없다. 대신 `verticalLayoutWidget`이라는 래퍼 위젯 하나가 `QDialog` 안에 고정 좌표(10,20,821,751)로 배치되어 있고, 그 래퍼 위젯만 `QVBoxLayout`을 갖고 있다. 창을 리사이즈해도 `QDialog`가 자식에게 전파할 레이아웃이 없으므로 내부 위젯은 전혀 반응하지 않는다 — 이것이 "확대축소 불가" 문제의 직접적인 원인이다.
- Linux 배치 붕괴는 절대좌표가 Windows 기본 폰트(굴림 등) 메트릭 기준 픽셀 값으로 잡혀 있기 때문이다. Linux에서는 대체 폰트(Noto/DejaVu 계열 등)로 렌더링되어 텍스트 폭이 달라지고, 레이아웃이 없으니 위젯이 그 변화에 맞춰 스스로 크기를 조정할 방법이 없다.

## 범위

**포함:**
- `Ui/untitled.ui`의 모든 탭 내부 배치를 절대좌표에서 Qt 레이아웃(+ sizePolicy + spacer)으로 교체.
- 최상위 `QDialog`에 실제 레이아웃 부여 (현재의 `verticalLayoutWidget` 래퍼 제거, 그 안의 `QVBoxLayout`을 `QDialog` 자신의 레이아웃으로 승격).
- `ui_main.py`에 Qt High-DPI 스케일링 활성화(`AA_EnableHighDpiScaling`, `AA_UseHighDpiPixmaps`, 필요 시 `HighDpiScaleFactorRoundingPolicy`).
- 모든 위젯의 `objectName` 보존 (아래 "제약사항" 참조).

**제외 (범위 밖):**
- 시각 디자인 변경 — 색상, 스타일시트, 탭 구성/순서, 위젯 종류는 변경하지 않는다. 순수하게 배치 엔진 교체만 수행한다.
- 위젯 트리 구조 리팩터링(예: 반복되는 하위탭을 공용 위젯으로 승격하는 등)은 하지 않는다. 각 탭은 독립적으로 레이아웃만 재구축한다.
- Linux 환경에서의 실제 시각 검증 — 사용자가 별도 머신/VM에서 직접 확인한다.

## 제약사항: objectName 보존

`Ui/controllers.py`는 `uic.loadUi`가 `objectName` 기준으로 자동 부여하는 속성에 직접 의존한다 (`self.w.Gemma3PrevButton`, `self.w.Gemma3StackedWidget` 등). `NavController.__init__`은 필수 위젯 이름이 없으면 예외 없이 조용히 네비게이션 연결을 건너뛴다 (`Ui/controllers.py:69-72`). 따라서 레이아웃 재구축 과정에서 **모든 objectName은 정확히 그대로 유지**해야 하며, 어쩔 수 없이 이름을 바꿔야 하는 경우(예: 제거되는 래퍼 위젯) `Ui/controllers.py`, `Ui/server_control.py`, `ui_main.py`의 참조도 함께 갱신한다.

## 작업 순서

탭별로 순차 진행하며, 완료된 탭은 이후 단계에서 건드리지 않는다.

1. **최상위 구조**: `QDialog` 레이아웃 승격(`verticalLayoutWidget` 래퍼 제거) + `ui_main.py` High-DPI 설정. 이후 모든 탭 작업의 전제조건이므로 최우선.
2. **모니터링** 탭
3. **LLM** 탭
4. **TTS** 탭
5. **라이브러리** 하위탭 6개 — `Gemma3_Hiyori` → `Gemma3_Origin`(구조 거의 동일, 각 ~3,000줄) → `Gemma4_Hiyori` → `Gemma4_Origin`(구조 거의 동일, 각 ~1,250줄) → `TTS` → `Etc` 순. 같은 계열 쌍은 먼저 만든 레이아웃 패턴을 재사용해 작업 리스크를 줄인다.
6. **캐릭터** 탭
7. **SQL** 탭
8. **About Me** 탭 — 이미 레이아웃 2개(`horizontalLayout`, `horizontalLayout_2`)가 존재하므로, 나머지 절대좌표 부분만 정리한다.

## 브랜치 전략

현재 `llama-cpp-python-migration` 브랜치의 미커밋 변경사항(LLM 백엔드 교체 작업)을 먼저 커밋하여 마무리한 뒤, 이 작업을 위한 새 브랜치 `ui-layout-rebuild`를 파서 진행한다. 두 작업이 서로 다른 목적이므로 히스토리를 섞지 않는다.

## 검증 방법

- 각 탭 작업 완료 시 `python ui_main.py`로 Windows에서 직접 실행하여 로드 에러(objectName 누락, 시그널 연결 실패 등) 및 시각적 회귀가 없는지 확인한다.
- 창 크기를 조절/최대화하여 레이아웃이 반응하는지 확인한다.
- Linux 환경 검증은 사용자가 별도 머신/VM에서 직접 수행하고 피드백을 준다.
- 앞 탭의 검증이 끝나야 다음 탭 작업으로 넘어간다.

## 리스크

- 대량의 `.ui` XML 수동/스크립트 편집이 필요하므로 objectName 오타나 시그널 연결 누락이 가장 큰 리스크다. 탭별 완료 직후 실행 테스트로 조기에 발견한다.
- 라이브러리 하위탭처럼 구조가 유사한 탭이라도 완전히 동일하지는 않으므로(Gemma3 쌍과 Gemma4 쌍의 줄 수 차이 등), 패턴을 기계적으로 복사하지 않고 각 탭의 실제 위젯 구성을 확인하며 적용한다.
