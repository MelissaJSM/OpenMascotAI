# Lucia UI 3차 공사 설계 — 와이드 창 전면 재구축 (Win11 스타일)

날짜: 2026-08-10
상태: 사용자 승인 완료 (목업 A안 선택 + "기존 프리팹 디자인·이미지 전부 포기, 완전히 엎기" 지시 + 리사이즈 포함 확정)
전제: 1차(레이아웃 재구축)·2차(트레이+다크 리스킨) 완료 위에서 진행

## 1. 배경

2차 공사는 리스킨(색·크롬·컨트롤 모양)에 그쳐 창의 골격(450×650 세로 비율, 행 배치)이 유지됐다. 사용자 피드백: "비율부터 시작해서 완전히 바꿔라, 와이드 디자인, 기존 UI·이미지 신경 쓰지 마라."

## 2. 확정된 요구사항

1. **설정창: Win11 설정 스타일 와이드 (목업 A안)** — 기본 920×580, 좌측 카테고리 사이드바(Live2D/그래픽/서버/음성/기타), 우측 콘텐츠는 카드 그룹 + 세로 스크롤, 하단 우측 확인/취소
2. **리사이즈**: 우하단 그립 드래그, 최소 720×450 ~ 최대 화면-여백, 크기 PlayerPrefs 저장/복원, 설정·로그창 공통
3. **로그창: 같은 골격의 와이드 창** — 사이드바 대신 상단 툴바(전체 삭제 등) + 넓은 대화 리스트, 기본 820×560
4. **기존 프리팹 디자인·UI 이미지 전면 폐기** — 구 탭버튼/섹션헤더/구분선/상단바(Subject) 비주얼 폐기, 새 요소는 100% 코드 생성(UiTheme+UiSprites)
5. 씬 무수정 원칙 유지 — 전부 런타임 개조(UiRebuildInstaller 확장)
6. 다크 커스텀 팔레트(2차 확정) 그대로

## 3. 아키텍처 — "셸은 신규, 배선은 보존" (구조 조사 실측 근거)

조사 확정 사실: 모든 매니저 배선(DropdownManager 17·ToggleManager 12·SideBarManager 12·SettingController 등)과 씬 UnityEvent는 **오브젝트 참조(fileID)** 라 재부모화해도 깨지지 않는다. 행 = 자족적 프리팹 인스턴스(라벨+컨트롤). 배치는 VLG 런타임 계산이라 좌표 이식 불요.

### 3-1. 설정창 — SettingPanel "개조" (신규 오브젝트가 아니라 기존 패널 확장)

SettingPanel 자체를 920×580으로 리사이즈하고 내부를 재구성한다. 이유: PanelManager.Panels[1]·클릭스루 등록·DraggableWindow/WindowChrome/WindowAnimator 부착·Dimmers 경로가 전부 이 오브젝트 기준 — 새 오브젝트를 만들면 참조 이식 비용만 늘어난다.

```
SettingPanel (920×580, 크롬/드래그/애니메이터 기존 부착 유지)
 ├ ChromeShadow / ChromeBg / ChromeTitleBar   ← 2차 크롬 그대로 (타이틀 "설정")
 ├ NavRail (신규, 코드 생성)                   ← 좌측 176px 고정폭
 │   ├ 카테고리 버튼 5개 (신규 생성, SettingController.OnTabLive2D~OnTabEtc 코드 배선,
 │   │   SettingController.tabButtons 리스트를 새 버튼으로 갱신 — LockOfPanel 등이 이 리스트 사용)
 │   └ (하단) Subject의 잠금·전원 버튼 재부모화 슬롯
 ├ ContentArea (신규)                          ← 사이드바 오른쪽 stretch
 │   └ 기존 SettingContent 5개(Menu/Graphic/Monitoring/Voice/Etc)를 통째로 재부모화
 │       — ScrollRect/VLG/ContentSizeFitter 완비 상태 그대로, stretch 재앵커만.
 │       PanelManager.tabs 참조·TabUpdate(SetActive 토글)·OnTab* 5종 그대로 동작
 ├ BottomBar (신규)                            ← 하단 44px, 우측 정렬
 │   └ 기존 Ok/Cancel 버튼 재부모화 (배선 보존; SettingController.cs:499의
 │       Find("Ok")는 직접 참조로 교체 — 경로 의존 제거)
 └ Dimmers                                     ← 원위치 유지 (경로 의존 코드 6줄 무변)
```

### 3-2. 콘텐츠 카드화 — 섹션 그룹핑

각 SettingContent의 Content 안에서:
- **카드 경계 = 기존 SubTitleTitle(섹션 헤더) ~ 다음 split(구분선)** 구간. 카드 컨테이너(Surface 라운드 + VLG + 패딩)를 코드 생성하고 그 구간의 행들을 카드 안으로 재부모화. 카드 상단에 신규 섹션 헤더(기존 SubTitleTitle의 텍스트를 읽어 새 스타일로 생성).
- 구 SubTitleTitle/split/SubTitle은 **비활성**(폐기 — 씬 보존).
- **통째 이동 예외**(내부 절대 좌표): FXAA/TAA 컨테이너, DownLoad 블록 2개(VadToggle/WhisperToggle), CalendarController, VoiceList 2종, Status/ForceReset/ServerApply 일반 GO — 행처럼 카드 안으로 통째 재부모화만.
- 행 폭은 VLG ChildForceExpandWidth로 카드 폭에 자동 신축(조사 확정: ChildControlWidth=1). 행 높이는 원본 유지(ChildControlHeight=0).
- GPU 동적 리스트(gpuInfoParent)는 참조 오브젝트 통째 이동.

### 3-3. 로그창 — LOGPanel 개조

```
LOGPanel (820×560)
 ├ 크롬 (기존, 타이틀 "로그")
 ├ ToolBar (신규, 타이틀바 아래 40px) — "전체 삭제" 버튼 신규 생성(onClick → LogController.AlertDisplay(true) 코드 배선), 구 AllDelete(Subject)·Exit 버튼 비활성(✕가 닫기 담당)
 ├ ChatScroll (신규 ScrollRect+Viewport+Content(VLG+CSF)) — LogController의 chatContainer/scrollRect 재배선 (LogController에 public Rebind 메서드 추가)
 └ 팝업 3종(AllDeleteAlert/RightClickAlert/FeedbackAlert) — 원위치 유지 + CenterPanel 정렬
```
LogData 행 프리팹(대화 말풍선)은 유지 — 폭이 Content 폭에 맞게 늘어나는지 확인(VLG ChildControlWidth), 안 늘어나면 행 생성 후처리로 보정. 다크 리스킨은 기존 P4 경로 재사용.

### 3-4. 리사이즈 — WindowResizeGrip (신규, 설정·로그 공통)

- 우하단 24×24 그립(IDragHandler, 절차 생성 그립 아이콘), 드래그로 sizeDelta 변경
- 클램프: 최소 720×450(설정)/560×400(로그), 최대 Screen-40. 순수 계산은 `WindowResizeMath`(Layout 어셈블리, EditMode 테스트)
- 크기 저장: DraggableWindow의 PrefsKeyPrefix 재사용 — `{prefix}_W/_H` 추가, 복원 시 클램프 경유
- 내부 요소는 전부 stretch/고정폭 앵커라 자동 신축. 리사이즈 후 창 위치 화면 클램프 재적용
- WindowChrome 그림자/타이틀바는 stretch 앵커라 자동 추종

### 3-5. 폐기 대상 (비활성 처리 — 씬 보존)

구 탭버튼 5개(SettingTab)+Tab 컨테이너, Subject 상단바(잠금·전원 버튼만 NavRail로 이동 후 잔여 비활성), SubTitleTitle/SubTitle/split 전부, 로그창 구 LogPanel 스크롤뷰·Exit·AllDelete. 관련 이미지 자산은 참조만 잃고 파일은 남는다(자산 삭제는 스코프 밖).

### 3-6. 경로 의존 코드 정리 (조사 식별 6줄)

- `SettingController.cs:499` Find("Ok") → 직접 참조
- `UiRebuildInstaller.cs`의 Subject/Dimmers 경로 5곳 → Subject 이동에 맞춰 갱신 (Dimmers는 원위치라 무변)
- `DropdownManager.cs:318`(Scrollbar 부모 SetActive)·IconFade 라벨 Find → 행 통째 이동이라 무변 (확인만)

## 4. 오류 처리

- 재부모화 대상 미발견(이름 변경 등): 해당 항목 스킵 + LogWarning — 창은 뜨되 그 행만 구 위치(비활성 컨테이너 안이라 안 보임). 전체 설치 실패로 번지지 않게 항목별 try/catch.
- 리사이즈 저장값 손상(NaN/0 이하): 기본 크기로 복원.
- TabUpdate 재사용으로 카테고리 전환 로직 무변 — 전환 시 스크롤 위치는 탭별 유지(기존 동작).

## 5. 테스트 전략

- EditMode: WindowResizeMath(클램프·최소/최대), 카드 그룹핑 판정 로직(행 이름 시퀀스 → 섹션 경계 — 순수 함수로 분리)
- 실빌드 스모크: 설정창 와이드 표시·사이드바 전환·전 컨트롤 조작(52행)·확인/취소·리사이즈(그립·저장·복원·최소/최대)·로그창 리스트/팝업/전체삭제·잠금/전원 버튼 NavRail 동작·Dimmers 팝업 정상

## 6. 구현 순서(개요)

1. WindowResizeMath+Grip (TDD) + DraggableWindow 크기 저장 확장
2. 설정창 셸(SettingPanel 개조: 리사이즈·NavRail·ContentArea·BottomBar·SettingContent 재부모화·경로 6줄 정리)
3. 콘텐츠 카드화(섹션 그룹핑 + 구 장식 비활성)
4. 로그창 개조
5. 통합 검증 + 스모크

## 7. 리스크

- 행 내부 앵커가 폭 신축에 안 따라오는 개별 케이스(라벨/컨트롤 겹침) — 스모크에서 발견 시 행별 후처리(컨트롤 우측 재앵커)로 보정
- Voice 탭은 와이드에서도 스크롤 유지(콘텐츠 1625px — 조사 실측). DownLoad 블록 접기 등 추가 압축은 후속 과제
