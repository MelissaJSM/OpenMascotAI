# 표시 모니터 선택 — 설계

날짜: 2026-08-27
브랜치: feature/jarvis-mode (구현 브랜치는 별도 분기 예정)

## 배경·문제

앱 창(캐릭터 + 오버레이 UI)은 화면 전체를 덮는 투명 전체화면 창인데, 기동 시
`TransparentApp.Start()`가 `Display.main`(주 모니터) 해상도로
`SetWindowPos(0,0,…)` + `Screen.SetResolution(…, FullScreenWindow)`를 적용한다.
Unity는 `FullScreenWindow` 모드 창을 자기가 속한 디스플레이에 다시 스냅시키므로,
OS 단축키(Win+Shift+화살표)로 옮겨도 주 모니터로 되돌아온다.

목표: 설정에서 표시 모니터를 선택할 수 있게 하고, 캐릭터가 보는 화면(실시간
화면 인식 캡처)도 선택한 모니터를 따라가게 한다(사용자 결정).

## 채택한 접근

**Unity 공식 API 경로.** `Screen.GetDisplayLayout()`으로 모니터를 열거하고
`Screen.MoveMainWindowTo()`로 전체화면 창을 지정 모니터로 이동한다. Unity 6에서
지원되는 정식 경로라 전체화면 스냅과 싸우지 않고, 재시작 없이 즉시 이동된다.

기각한 대안:
- Win32 `SetWindowPos` 강제 이동 — Unity의 전체화면 관리가 되돌린다(현상 재현 원인과 동일).
- `-monitor N` 실행 인자 — 재시작 필요, 즉시 전환 불가.

## 구성 요소

### ① 설정·데이터
- `DesktopSettings.targetMonitor : string` 추가. 기본 `""` = 주 모니터.
- 드롭다운 라벨(예: `"1: LG ULTRAGEAR (2560×1440, 주)"`)을 그대로 저장하는
  MicDevice 방식(`AddDropdownText`).
- 기동 시 저장 라벨을 현재 모니터 목록과 대조. 못 찾으면(모니터 분리·구성 변경)
  주 모니터로 폴백하고 경고 로그. 설정값은 지우지 않는다(다시 꽂으면 복귀).

### ② 창 이동 (TransparentApp)
- 모니터 적용 메서드 신설: `Screen.GetDisplayLayout()`에서 대상 `DisplayInfo`를
  찾아 `MoveMainWindowTo()`(비동기) → 완료 후 대상 모니터 해상도로
  `Screen.SetResolution(…, FullScreenWindow)`.
- 기동 시(`Start`)와 설정 확인(커밋) 시 모두 같은 경로를 탄다 — Draft 커밋 모델
  (`RunCommitSideEffects`)과 일치, RealtimePixel과 같은 방식. (구현 중 보정: "변경
  즉시 적용"은 취소 시 창을 되돌리는 복잡성이 있어 커밋 시 적용으로 확정.)
- 이동 완료 후 ③의 캡처 좌표와 ④의 작업 영역이 갱신되도록 후처리를 건다.

### ③ 캡처 추종 (DesktopCapture)
- 캡처는 백그라운드 스레드(DesktopObserver)에서 돌므로 Unity API를 못 쓴다.
  창 이동 완료 시 메인 스레드에서 `MonitorFromWindow(hWnd)` + `GetMonitorInfo`로
  실제 창이 올라간 모니터의 가상 데스크톱 좌표(`rcMonitor`)를 얻어
  `DesktopCapture`의 정적 필드(volatile)에 저장한다.
- `CaptureFullPrimaryDisplay` / `CaptureFullPrimaryDisplayBgrx`가
  `(0,0,SM_CXSCREEN,SM_CYSCREEN)` 대신 이 좌표를 쓴다. 미설정이면 기존처럼
  주 모니터(하위 호환·에디터 경로).
- `CaptureRegionBgrx` 코어는 이미 임의 가상 데스크톱 좌표를 받으므로 무변경.
- (구현 중 추가) 영역 지정 캡처(`SnippingOverlay`)의 좌표 매핑도 주 모니터
  하드코딩이라 대상 모니터 원점·크기 기준으로 보정 — Task 4b.

### ④ 작업 영역 (WorkAreaProvider)
- `SPI_GETWORKAREA`(주 모니터 전용) 대신 `MonitorFromWindow(hWnd)` +
  `GetMonitorInfo().rcWork`로 창이 속한 모니터의 작업 영역을 얻고, 모니터 원점
  기준 상대 좌표로 변환한다.
- 기존 방어("작업 영역이 화면의 50% 미만이면 의심하고 화면 전체 폴백")는 유지.

### ⑤ UI
- 설정 그래픽 탭에 "표시 모니터" 드롭다운 카드 1개 추가
  (처음엔 기타 탭에 넣었으나 화면 표시 설정이므로 그래픽 탭으로 이동 — 사용자 피드백)
  (`UISettingEnums.DropDownEnum` 신규 항목 + 씬 편집).
- 목록은 설정 창을 열 때마다 현재 모니터 목록으로 갱신.
- 바인딩은 기존 `SettingsBindingInstaller`의 `AddDropdownText` 패턴,
  확인 커밋 시(`RunCommitSideEffects`) 변경된 경우에만 ②를 호출해 적용.

## 오류 처리

- 저장된 모니터를 못 찾음 → 주 모니터 폴백 + 경고 로그, 설정값 보존.
- `MoveMainWindowTo` 실패/예외 → 주 모니터 경로로 폴백(현행 동작).
- `GetMonitorInfo` 실패 → 캡처·작업 영역 모두 기존 주 모니터 값 유지.
- 런타임 중 모니터가 뽑히면 Windows가 창을 자동으로 남은 모니터로 옮긴다 —
  다음 기동 시 폴백 규칙이 적용된다.

## 테스트

- 순수 로직(라벨 생성, 저장값↔목록 매칭, rcWork→Unity 좌표 변환)은 asmdef 쪽
  (Settings 폴더)의 정적 클래스로 분리해 EditMode 테스트를 붙인다.
- 창 이동·캡처 추종·작업표시줄 정렬은 빌드 후 PlayMode 수동 확인
  (모니터 2대 구성 필요).

## 알려진 리스크

- 모니터별 DPI 배율이 다르면 GDI 캡처 좌표가 어긋날 수 있다 — 실측 시 배율이
  다른 구성으로 1회 확인한다. 혼합 DPI에서는 이동 성공 판정(모니터 크기 일치)이
  어긋나 이미 있는 모니터로 재커밋 시 창모드 폴백 플리커가 한 번 보일 수 있다
  (동작은 정상, 코스메틱).
- 같은 모델 모니터 2대면 라벨이 같아질 수 있어 라벨에 순번을 포함한다
  (`"1: …"`, `"2: …"`).
