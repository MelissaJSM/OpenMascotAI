# 클라이언트 화면 변화 감지 제거 설계

날짜: 2026-07-11
브랜치: feature/voice-pipeline-redesign

## 배경

기존 `DesktopObserver`는 주기적으로 화면을 캡처해 이전 프레임과 픽셀 차이를 계산하고, 차이가
`changeThreshold`(%) 이상이면 안정화 대기(`stabilityDuration`) 후 서버로 전송했다. 화면 변화
감지가 서버 측으로 이전되어 클라이언트의 변화 감지 기능을 흔적 없이 제거한다.

## 결정 사항

- **전송 방식**: 주기적 무조건 전송. `checkInterval` 경과 **그리고** 마지막 전송 후
  `minSendInterval` 경과 시에만 캡처 → 리사이즈 → JPG 인코딩 → 즉시 `OnScreenChanged` 발생.
  전송하지 않을 프레임은 캡처 자체를 하지 않는다. 변화 여부 판단은 전적으로 서버 몫.
- **StabilityDuration 동반 제거**: 안정화 대기는 변화 감지에 종속된 개념이므로 설정 UI까지 함께 제거.
- **씬 처리**: MainScene.unity YAML을 직접 수정하고, 아래쪽 설정 행(minSendInterval)을 위로 당김.

## 변경 내역

### 코드

- `DesktopObserver.cs`: `changeThreshold`, `stabilityDuration`, `_lastFrameLowRes`, `_stableTimer`,
  `_wasChanging`, `_pendingImageData`, `CalculateDifference()`, `ProcessStabilityLogic()` 제거.
  `CheckScreenChange()` → `CaptureAndSend()`로 단순화. 기존 전송 중단 조건(채팅 중, 실시간 대화
  꺼짐, UI 열림, 서버 응답 중, 잠금 패널)과 리사이즈/JPG 인코딩은 유지.
- `SideBarManager.cs`: `SetChangeThreshold()`, `SetStabilityDuration()`, 관련 상수 4개 제거.
- `UISettingEnums.cs`: `ScrollbarEnum`에서 11(ChangeThreshold)·12(StabilityDuration) 제거 후
  MinSendInterval=11, SimilarityThreshold=12로 당김. `TextsEnum`도 23·24 제거 후 동일하게 당김.
- `SettingData.cs`: `ChangeThresholdValue`, `StabilityDurationValue` 제거.
- `SettingController.cs`: 두 값의 저장 라인 제거.
- `SaveController.cs`: PlayerPrefs 저장/로드 및 `SetChangeThreshold(false)`·`SetStabilityDuration(false)`
  호출 제거. 사용자 PC에 남은 `"ChangeThreshold"`, `"StabilityDuration"` 키는 저장 시 `DeleteKey`로 정리.

### 씬

- `MainScene.unity`: ChangeThreshold(&2059180916)·StabilityDuration(&950946586) 프리팹 인스턴스와
  stripped 오브젝트 총 8개 문서 제거, `scrollbars[11·12]`·`texts[23·24]` 배열 항목 제거(enum 당김과
  일치), 부모 프리팹의 `m_AddedGameObjects` 항목 2개 제거, minSendInterval 행 y좌표 -575 → -475,
  DesktopObserver 컴포넌트의 `changeThreshold`·`stabilityDuration` 직렬화 라인 제거.
- `IntroScene.unity`: DesktopObserver의 `changeThreshold`·`stabilityDuration` 직렬화 라인 제거.

## 검증

- 코드/씬 전체에서 관련 식별자 잔존 없음(grep) — SaveController의 의도적 `DeleteKey` 두 줄만 존재.
- 씬 배열 크기(scrollbars 13, texts 25)와 당겨진 enum 값 정합 확인.
- Unity 에디터에서 확인 필요: 컴파일 에러 없음, MainScene 설정 사이드바 레이아웃, 실시간 대화 모드 주기 전송.
