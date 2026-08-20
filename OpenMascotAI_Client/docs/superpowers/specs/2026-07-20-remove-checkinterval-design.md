# checkInterval(화면 캡처 주기) 제거 설계

날짜: 2026-07-20
브랜치: feature/voice-pipeline-redesign

## 배경

[2026-07-11 클라이언트 화면 변화 감지 제거](2026-07-11-remove-client-change-detection-design.md)로
`DesktopObserver`는 더 이상 픽셀 차이를 계산하지 않고 "주기적 무조건 전송"만 수행한다. 그 결과
`checkInterval`(캡처 검사 주기)과 `minSendInterval`(최소 전송 간격)이 **둘 다 전송 주기를 조절하는
중복 게이트**가 되었다. 실효 전송 주기는 `max(checkInterval, minSendInterval)`에 지배되어 두 값이
서로를 마스킹한다.

노브를 하나로 통일한다. **`minSendInterval`을 남기고 `checkInterval`을 흔적 없이 제거**한다.
(`minSendInterval`은 마지막 실제 전송 시각 `Time.time - _lastSentTime` 기준이라 의미가 더 명확하다.)

## 결정 사항

- **전송 로직**: `DesktopObserver.Update()`에서 `_checkTimer`/`checkInterval` 게이트를 제거하고,
  `!_isProcessing && Time.time - _lastSentTime >= minSendInterval`만으로 전송을 판단한다.
- **enum 압축**: 지난 제거와 동일하게 뒤 항목을 당긴다.
  - `ScrollbarEnum`: `CheckIntervalScrollbar(10)` 제거 → `MinSendInterval 11→10`, `Similarity 12→11`.
  - `TextsEnum`: `CheckIntervalText(22)` 제거 → `MinSendIntervalText 23→22`, `Similarity 24→23`.
- **씬 처리**: MainScene.unity YAML을 직접 수정. CheckInterval 슬라이더 프리팹 인스턴스 제거,
  `scrollbars[10]`·`texts[22]` 배열 항목 제거(enum 당김과 일치), 부모 `m_AddedGameObjects` 항목 제거,
  minSendInterval 행을 위로 당김(y -475 → -425). ProgramMonitor의 `checkInterval`은 별개이므로 유지.

## 변경 내역

### 코드

- `DesktopObserver.cs`: `checkInterval` 필드, `_checkTimer` 필드 제거. `Update()`의 검사 주기 타이머
  로직 제거 후 `minSendInterval` 단일 게이트로 단순화.
- `SideBarManager.cs`: `SetCheckInterval()`, 상수 `CheckIntervalMin`·`CheckIntervalMax` 제거.
- `UISettingEnums.cs`: 위 enum 압축.
- `SettingData.cs`: `CheckIntervalValue` 제거.
- `SettingController.cs`: `CheckIntervalValue` 저장 라인 제거.
- `SaveController.cs`: PlayerPrefs `"CheckInterval"` 저장/로드 및 `SetCheckInterval(false)` 호출 제거.
  사용자 PC에 남은 `"CheckInterval"` 키는 저장 시 `DeleteKey`로 정리(기존 ChangeThreshold/StabilityDuration 옆).

### 씬

- `MainScene.unity`: CheckInterval 프리팹 인스턴스(&953179850)와 stripped 오브젝트(853/852/851) 제거,
  SideBarManager `scrollbars` 배열의 `{fileID: 953179851}` 제거, TextManager `texts` 배열의
  `{fileID: 953179853}` 제거, 부모 프리팹 `m_AddedGameObjects`의 `{fileID: 953179852}` 항목 제거,
  DesktopObserver 컴포넌트의 `checkInterval: 1` 직렬화 라인 제거, minSendInterval 행 y -475 → -425.
- `IntroScene.unity`: DesktopObserver의 `checkInterval: 0.5` 직렬화 라인 제거.

## 검증

- 코드 전체에서 DesktopObserver 관련 `checkInterval`/`CheckInterval` 식별자 잔존 없음(grep).
  ProgramMonitor의 `checkInterval`(별개 컴포넌트)만 존재.
- 씬 배열 크기(scrollbars 13→12, texts 25→24)와 당겨진 enum 값 정합 확인.
- Unity 에디터에서 확인 필요: 컴파일 에러 없음, MainScene 설정 사이드바 레이아웃(빈칸 없음),
  실시간 대화 모드 주기 전송 동작.
