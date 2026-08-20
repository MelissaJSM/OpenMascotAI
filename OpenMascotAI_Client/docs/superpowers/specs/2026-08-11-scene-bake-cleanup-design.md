# 씬 완전 베이크 + 구식 잔재 정리 (5차 공사) — 설계

날짜: 2026-08-11
브랜치: `ui-layout-rebuild`
상태: 사용자 승인 (접근 A "일회성 졸업", 폴백 제거 확정)

## 1. 배경과 문제

1~4차 UI 공사는 "씬 무수정" 원칙으로 진행됐다. `UiRebuildInstaller`가 **실행 시점에**
구 오브젝트를 숨기고(SetActive(false)), 재부모화하고, 신 창 셸을 코드로 지어 올린다.
그 결과 에디터에서 보는 MainScene은 공사 전 모습 그대로다 — 설정창 오브젝트를
클릭하면 구 레이아웃(Subject/Tab/구 버튼)이 나오고, 퇴역 아이콘·스텁 컴포넌트·
숨겨진 버튼이 하이어라키에 가득하다.

사용자 결정: **씬을 진실의 원천으로 승격**한다("완전 베이크"). 에디터에서 보는 씬 =
실제 앱. 런타임 변형이라는 우회로는 졸업시킨다.

## 2. 확정된 결정

| 결정 | 내용 |
|---|---|
| 도달점 | 완전 베이크 — 에디터 씬이 실물과 일치, 직접 보고 편집 가능한 수준 |
| 접근 | A. 일회성 졸업 — 베이크 1회 실행 후 씬이 원천, 변형 로직·도구 삭제 |
| 트레이 폴백 | 제거 — 구 액션 아이콘 5개 복원 + NavFooter 잠금/전원 폴백 전부 삭제 |
| 원천 분리 | **구조·비주얼은 씬, 동작은 코드** — 델리게이트·트레이·동적 UI는 직렬화 불가 |

## 3. 최종 상태

### 3.1 씬으로 굽는 것 (베이크 후 에디터 = 실물)

- TotalCanvas: Screen Space Overlay + ConstantPixelSize(scaleFactor 1) 저장,
  자식 localScale=1, 위성 rect(TalkingPanel/TextInput/ThinkPanel/StatusPanel)
  pivot/anchor (0,0) 정규화 저장
- 신 창 셸 직렬화: 설정창 920×580(NavRail+카드+BottomBar), 로그창 820×560(툴바형),
  창 크롬(타이틀바·✕·그림자·라운드), 리사이즈 그립
- 다크 다이얼로그 11종(Dimmers 9 + 로그 팝업 중 AllDeleteAlert·FeedbackAlert) +
  잠금 리뉴얼 카드(딤 70% 중앙 카드) — 씬 오브젝트로 저장.
  RightClickAlert는 리스타일 대상이 아니라 삭제 대상(§3.2, ContextMenu가 대체)
- Dimmers: TotalCanvas 직계 재부모화 + 풀스트레치 상태로 저장. LockPanel 중앙 고정 +
  최후단 sibling 저장 (팝업 < 잠금 순서 불변식 유지)
- 절차 생성 스프라이트(UiTheme/UiSprites 산출) → `Assets/UI/Baked/`에 PNG 에셋으로
  저장, Image가 에셋 참조 (인스펙터에서 교체 가능해짐)
- IconFade 드롭다운 2옵션("입력창 항상 표시"/"입력창 근접 시 표시") + 행 라벨
  "입력창 표시", 이모티콘 사각 배경 제거, Alert 버튼 컴팩트 슬롯 재배치
- CanvasGroup 선부착(입력창·상태등·설정/로그 패널) — 씬 컴포넌트로 저장

### 3.2 씬에서 삭제하는 것 (숨김 → 진짜 삭제)

- 퇴역 액션 아이콘 5개(Settings/Logs/Mics/RealTalkButton/ThinkButton) + OptionPanel
  (폴백 제거 확정에 따름)
- 구 설정창 셸 잔재: Subject/Tab/구 Ok·Cancel/구 스크롤바 등 3차 공사가 비활성으로
  버려둔 껍데기
- 트레이로 이관돼 숨겨진 버튼: Dimmers/LockDimmer/Alert/Password,
  InstructionDimmer/Alert/AboutMe, PowerController/Alert/Shutdown
- RightClickAlert (ContextMenu가 대체, 비활성 잔존 중이던 것)
- 스텁 3종 처리:
  - `CanvasBoundsChecker` — 소비자 0, 컴포넌트·파일 삭제
  - `CubismHitTest` — UiClick() 씬 UnityEvent 배선 확인 후 배선 제거 + 컴포넌트·파일 삭제
  - `Live2DButtonPosition` — **살아있는 유틸 이관 필요**: originalLocalScale
    (GameManager.Start 캡처 → 스케일 baseScale), CalculateBounds/CalculateBoundsCenter
    (SaveController.LoadLive2DLocation 화면 밖 복구). 신 시스템(예:
    CharacterScreenBoundsProvider 또는 정적 유틸)으로 옮긴 뒤 컴포넌트·파일 삭제
- 프로젝트 파일: 신 시스템·씬 어디서도 참조하지 않는 .cs·프리팹(구 LogData 등)·에셋
  일괄 삭제. 정확한 목록은 계획 단계에서 참조 분석으로 확정 — 기준: "코드 참조 0 +
  씬/프리팹 참조 0". PowerController 등 일부는 트레이 델리게이트 경로
  (AlertDisplayReset 등)가 살아있으므로 참조 분석 없이 이름만으로 지우지 않는다.

### 3.3 코드에 남는 것 — 얇은 부트스트랩 (`UiRuntimeBootstrap`로 개명)

- 트레이 설치 + 메뉴 델리게이트 배선(설정/로그/마이크/리얼톡/생각/도킹/잠금/가이드/
  About/비밀번호/초기화/재시작/종료), 잠금 중 차단 가드, 작업표시줄 숨김
- 신 컨트롤러 설치·배선(AddComponent): CharacterScreenBoundsProvider,
  SatelliteLayoutEngine, CharacterHitService, ClickThroughController(Register 목록 포함),
  CharacterDragController(+터치 프로필 구독), CharacterScaleController(+SideBar 연동),
  StatusDock, IconVisibilityController, DraggableWindow/WindowAnimator/WindowChrome의
  **동작 파트**(크롬 구조는 씬에 있으므로 Build()는 더 이상 호출 안 함), 창 ✕ 닫기
  델리게이트, GuideViewer 버튼 onClick 교체, ResetPlacementAction, DraggableWindow.TopBoundary
- 동적 UI 런타임 생성 유지: ChatRowBuilder(채팅 행), ContextMenu(우클릭 메뉴),
  GuideViewer(뷰어 본문) — 이들이 쓰는 UiTheme/UiSprites 코드 유지
- **에디터 플레이 모드 진입 수단**: 트레이는 `#if !UNITY_EDITOR`라 에디터에서 안 뜨고
  아이콘 폴백도 사라지므로, `#if UNITY_EDITOR` 전용 단축키(F9=설정 토글, F10=로그
  토글)를 부트스트랩에 추가. 빌드 미포함.

### 3.4 삭제되는 코드

- `UiRebuildInstaller`의 변형 로직 전부(캔버스 전환·정규화·숨김·재부모화·셸 개조 호출·
  리스킨 호출·드롭다운 재정의·폴백 블록·NavFooter 복원)
- `WideWindowBuilder`, `DarkDialog.Restyle/RestyleLock`(정적 리스타일 경로),
  `RuntimeReskinner` — 베이크 도구로 잠깐 이동했다가 베이크 완료 후 도구째 삭제.
  단, 동적 UI(ContextMenu/GuideViewer/ChatRowBuilder)가 공유하는 헬퍼는 유지
- 스텁 3종 파일, 참조 분석으로 확정된 죽은 파일들

## 4. 베이크 도구

`Assets/Editor/UiBakeTool.cs` (Editor 전용 asmdef — 폴더당 asmdef 1개 규칙 준수):

1. MainScene을 열고 기존 설치기/빌더의 변형 로직을 **에디터 모드에서 호출**해 동일
   결과 생성 — 로직 재작성 금지, 4차까지 검증된 좌표·순서 계약(HideTraySupersededButtons
   → BuildSettings → Dimmers 재부모화 순서, pivot(1,1) 리사이즈 보정 등)을 그대로 재사용.
   필요 시 기존 메서드를 internal로 노출(임시 — 베이크 후 삭제)
2. 절차 스프라이트 EncodeToPNG → `Assets/UI/Baked/` 저장, Image 참조를 에셋으로 교체
   (Border/pixelsPerUnit 등 9-slice 메타 보존)
3. 숨김 대상을 삭제로 승격, 스텁 컴포넌트 제거, EditorSceneManager로 씬 저장
4. 실행: Unity 배치 모드 `-batchmode -executeMethod` — Claude가 직접 실행·로그 검증.
   에디터가 열려 있으면 프로젝트 잠금 충돌하므로 실행 전 닫기 필요.
   PowerShell에서 Unity.exe는 비대기 — `Start-Process -Wait` 필수 (기존 함정 메모 승계)

베이크 후 정리 커밋에서: 부트스트랩 슬림화·개명, 베이크 도구·임시 노출 삭제,
죽은 파일 일괄 삭제.

## 5. 검증·테스트

- **씬 감사 스크립트** (배치 모드, 베이크 합격 기준):
  - 구식 오브젝트 0건 (삭제 대상 목록 전수 부재 확인)
  - Missing Script / 깨진 참조(None이 된 직렬화 필드) 0건
  - 필수 배선 전수 존재 (PanelManager.Panels, 매니저 오브젝트 참조, Dimmers 직계 위치,
    LockPanel 최후단 sibling, 크롬 구조 등)
- **테스트 재편**: 현행 EditMode 119건 중 설치기 변형 로직 대상 테스트는 대상 소멸로
  삭제. 부트스트랩(트레이 배선·컨트롤러 설치)·솔버·동적 UI 테스트는 유지. 분류는
  계획 단계에서 확정. 낡은 배치 테스트 XML은 실행 전 삭제(오독 함정)
- **실빌드 스모크**: 최종 확인은 실빌드 + 폰 사진 (빌드 스크린샷은
  WDA_EXCLUDEFROMCAPTURE로 검게 나옴). 1~4차 누적 스모크 항목 + 5차 신규
  (에디터 단축키, 폴백 부재 확인) 포함

## 6. 리스크와 방어

| 리스크 | 방어 |
|---|---|
| 베이크가 씬을 망가뜨림 | 베이크 전/후 별도 커밋 — 씬만 원상복구 가능 |
| 좌표·순서 계약 미묘한 차이 | 로직 재작성 금지, 기존 코드 호출로 베이크 |
| 살아있는 걸 죽은 걸로 오판 | 삭제는 참조 분석(코드+씬 YAML) 근거로만, 감사 스크립트로 이중 확인 |
| 트레이 실패 시 진입점 상실 | 사용자 승인된 트레이드오프 — 재시도 경로(TaskbarCreated 재등록)는 유지 |
| git 홈 리포 함정 | 상대 경로 add만, `git add .` 금지, commit 타임아웃 300초+ |

## 7. 스코프 밖

- 신규 비주얼 변경(색·배치 개선 등) — 이번 공사는 정리·베이크만. 이후 "하나씩
  고치기" 단계에서 에디터 직접 수정 또는 별도 요청으로
- 트레이 실패 시 비상 진입 UI 신설 (폴백 제거 결정에 따름)
- IntroScene 재설계 — 감사 스크립트 대상에는 포함하되 구조 변경 없음
