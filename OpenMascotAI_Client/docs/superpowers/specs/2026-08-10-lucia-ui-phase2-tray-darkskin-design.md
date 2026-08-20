# Lucia UI 2차 공사 설계 — 시스템 트레이 전환 + 다크 커스텀 리스킨

날짜: 2026-08-10
상태: 사용자 승인 완료
전제: 1차 공사(2026-08-09 Live2D UI 재구축 — 오버레이+위성 슬롯+실루엣 히트) 완료 커밋 위에서 진행

## 1. 배경

1차 공사 실빌드 확인에서 사용자 피드백:
- 설정창 포함 UI 비주얼이 구식 (1차에서 "비주얼 유지"로 결정했던 것을 번복 — 전면 리스킨 요청)
- 액션 아이콘(설정/로그 등)을 캐릭터 곁에 두는 것보다 시스템 트레이로 옮기는 게 낫다
- 상태등은 화면 가장자리에 상시 표시 원함
- 창 등장/퇴장 애니메이션 원함

## 2. 확정된 요구사항 (사용자 결정)

1. **비주얼 스타일: 루시아 다크 커스텀 (C안)** — 반투명 다크(#1C1E26, 96% 불투명) + 보라 액센트(#7C5CFF), OS 관례(우측 ✕)를 따르는 창 크롬, 라운드 코너 + 그림자
2. **상태등(VAD/WS/Real/Think 4개): 화면 우측 하단 도킹, 상시 표시** + 좌/우 전환 설정 옵션 (기본 우측)
3. **액션 아이콘(설정/로그/마이크/RealTalk/Think 5개): 캐릭터 곁에서 퇴역 → 시스템 트레이로 이동**
4. **시스템 트레이 아이콘 + Windows 네이티브 우클릭 메뉴** — 항목: 설정 / 로그 / 마이크(체크) / 리얼톡(체크) / 생각 모드(체크) / 가이드 / About me / 비밀번호 관리 / 재시작 / 종료
5. **작업표시줄에서 앱 숨김** (트레이가 유일한 진입점)
6. **창 등장/퇴장: 페이드 + 스케일 팝** (등장 0.15초 인+96%→100%, 퇴장 0.12초 역방향)
7. **설정창 정리**: 트레이로 이동한 항목(종료/비밀번호 변경/가이드/About me) 제거·재배치
8. 씬 무수정 원칙 유지 (1차와 동일 — 전부 런타임 적용), 스프라이트는 코드 절차 생성(그림 파일 불필요)

## 3. 아키텍처

### 3-1. 신규 컴포넌트

```
UiTheme (신규, 순수 C# 정적 클래스 — ProjectLucia.Layout 어셈블리)
  디자인 토큰 단일 출처: 색상(배경/표면/테두리/텍스트 2단계/액센트/위험),
  코너 반경(창 12, 컨트롤 6), 간격, 폰트 크기, 애니메이션 시간 상수.
  액센트 교체 = 상수 1개 수정.

UiSprites (신규, ProjectLucia.GUI — Unity 의존)
  절차 생성 스프라이트 캐시: RoundedRect(반경, 9-slice border), 그림자(가우시안 근사),
  스위치 노브(원). 부팅 시 1회 생성, Sprite.Create + border로 9-slice.

WindowChrome (신규, MonoBehaviour)
  DraggableWindow가 있는 패널에 런타임 장착: 배경 이미지 교체(라운드 다크),
  그림자(뒤에 확장 이미지), 타이틀바(제목 TMP_Text + 우측 ✕ 버튼 — 런타임 생성),
  DraggableWindow.TitleStripHeight와 타이틀바 높이 동기화.
  ✕ 클릭 → WindowAnimator 퇴장 → 기존 닫기 경로 호출.

WindowAnimator (신규, MonoBehaviour)
  등장: CanvasGroup 페이드 인(0.15s, SmoothStep) + localScale 0.96→1.0.
  퇴장: 역방향 0.12s 후 SetActive(false)/콜백. 열기·닫기 훅은 설치기가 배선.
  말풍선·우클릭 메뉴에도 동일 적용(짧은 프리셋).

RuntimeReskinner (신규, 정적 유틸)
  대상 패널 계층을 순회하며 컨트롤 비주얼 교체(씬 무수정):
  - Image 배경 → UiSprites 라운드 + UiTheme 색
  - Toggle → 스위치 형태(트랙+노브, 체크 시 액센트)
  - TMP_Dropdown/Slider/Scrollbar/Button/InputField → 다크 팔레트 + 라운드
  - 텍스트 색 통일. 원본 스프라이트/색은 건드리지 않고 런타임 인스턴스만 변경.
  적용 대상: 설정창, 로그창, 말풍선(TalkingPanel), 입력창, 이모지 패널,
  우클릭 메뉴, 잠금/비밀번호 다이얼로그.

TrayIconService (신규, MonoBehaviour — ProjectLucia.Windows)
  Shell_NotifyIcon(NIM_ADD/NIM_DELETE) P/Invoke + 창 WndProc 후킹(SetWindowLongPtr
  GWLP_WNDPROC, 원 프록 체인 유지)으로 트레이 콜백 수신.
  우클릭 → 네이티브 팝업 메뉴(CreatePopupMenu/TrackPopupMenu, 체크 상태 반영).
  메뉴 모델은 C# 테이블(enum + 라벨 + 체크상태 델리게이트 + 실행 델리게이트)로 정의
  — EditMode 테스트 가능하게 메뉴 구성 로직과 Win32 호출 분리.
  아이콘: 실행 파일 아이콘(ExtractIcon) 사용, 실패 시 시스템 기본 아이콘.
  종료/씬 전환 시 NIM_DELETE 보장(OnApplicationQuit + OnDestroy).

StatusDock (신규, MonoBehaviour)
  상태등 4개를 화면 우측 하단(트레이 위쪽, 여백 12px)에 세로 스택 고정.
  SettingData.StatusDockLeft(신규 bool, 기본 false=우측) 반영, 변경 즉시 재배치.
  좌/우 전환은 트레이 메뉴 항목("상태등 왼쪽에 표시" 체크)으로 제공.
  상시 표시 — IconVisibility의 근접 페이드 대상에서 제외.
```

### 3-2. 기존 컴포넌트 변경

- **SatelliteLayoutEngine**: Icons/Status 슬롯 소비 중단(액션 아이콘 퇴역, 상태등은 StatusDock으로). SPEECH 클러스터(이모지/말풍선/입력창)만 관리. 솔버의 PlaceIcons는 유지하되 IconCount 0으로 호출(코드 삭제 없음 — 솔버는 범용 유지).
- **IconVisibilityController**: IconGroup(액션 아이콘) 관리 대상 소멸 — TextInput 특례(포커스/텍스트 유지 + 근접 표시)만 남긴다. IsIconFade 설정의 의미를 "입력창 표시 정책"으로 축소 재정의(0=항상, 1·2=근접).
- **ClickThroughController**: 퇴역 아이콘 등록 해제, StatusDock rect·타이틀바 영역은 기존 Register 경로 재사용.
- **TransparentApp**: WS_EX_TOOLWINDOW 추가(작업표시줄 숨김). 기존 EXSTYLE 토글 로직에 상수만 합류.
- **UiRebuildInstaller**: OptionPanel 아이콘 배선 제거, 신규 컴포넌트 설치 블록 추가(테마 초기화 → 크롬/리스킨 → 트레이 → 도킹 → 애니메이터 훅).
- **SettingController/설정창**: 트레이로 이동한 버튼(종료/비밀번호/가이드/About) 런타임 숨김 + 남은 항목 재배치. 해당 기능 진입점은 트레이 메뉴 델리게이트가 기존 public 메서드를 직접 호출.

### 3-3. 트레이 메뉴 사양

| 항목 | 동작 | 체크 |
|---|---|---|
| 설정 | 설정창 열기(기존 경로) | - |
| 로그 | 로그창 열기 | - |
| ─ 구분선 | | |
| 마이크 | 마이크 토글(기존 Mics 버튼 경로) | 켜짐 시 ✓ |
| 리얼톡 | RealTalk 토글 | 켜짐 시 ✓ |
| 생각 모드 | Think 토글 | 켜짐 시 ✓ |
| 상태등 왼쪽에 표시 | StatusDockLeft 토글 | 켜짐 시 ✓ |
| ─ 구분선 | | |
| 가이드 | 기존 가이드(Instruction) 열기 | - |
| About me | 기존 About 열기 | - |
| 비밀번호 관리 | 기존 비밀번호 변경 다이얼로그 | - |
| ─ 구분선 | | |
| 재시작 | 현재 실행 파일 재기동 + 종료 | - |
| 종료 | 기존 종료 경로(PowerController) | - |

## 4. 오류 처리

- 트레이 등록 실패(Shell_NotifyIcon false): 작업표시줄 숨김을 적용하지 않고(진입점 상실 방지) LogError — 앱은 1차 상태로 동작.
- WndProc 후킹은 원 프록을 반드시 체인, 앱 종료 시 원복. 예외는 후킹 함수 안에서 삼켜 크래시 방지.
- 에디터에서는 트레이/작업표시줄 숨김 미동작(#if !UNITY_EDITOR — TransparentApp과 동일 패턴), 나머지(크롬/리스킨/도킹/애니메이션)는 에디터에서도 동작.
- 절차 스프라이트 생성 실패 시 원본 비주얼 유지(리스킨 스킵 + 경고).

## 5. 테스트 전략

- **EditMode**: UiTheme 토큰 무결성(대비비 최소치 등 단순 검증), UiSprites 생성 결정론(크기/border), 트레이 메뉴 모델 구성(항목 순서·체크 상태 델리게이트 — Win32 분리 덕에 순수 테스트 가능), StatusDock 좌표 계산(순수 함수로 분리).
- **실빌드 스모크(신규 체크리스트)**: 트레이 아이콘 표시/우클릭 메뉴 전 항목 동작/체크 반영, 작업표시줄 부재, 상태등 우측 하단 상시+좌측 전환, 창 크롬(드래그/닫기)·애니메이션, 리스킨 후 전 컨트롤 조작 가능, 재시작 동작.

## 6. 구현 순서(개요)

1. UiTheme + UiSprites (+테스트)
2. WindowAnimator + WindowChrome
3. RuntimeReskinner (설정/로그 → 말풍선/입력창/메뉴/잠금 순)
4. TrayIconService(메뉴 모델 분리 +테스트) + 작업표시줄 숨김
5. 아이콘 재편(액션 퇴역 + StatusDock) + IconVisibility 축소
6. 설정창 정리 + 마무리 통합
7. 전체 테스트 + 실빌드 스모크

## 7. 미결·연계

- 1차 공사 잔여: 실빌드 재확인(잠금 중앙 수리 374bc86e 반영분), 사용자 폰 사진으로 잔여 배치 이상 확인 — 발견 시 본 공사에 편입.
- 캐릭터 교체 전방 호환: 본 공사는 캐릭터 비의존(트레이/도킹/스킨) — 충돌 없음.
