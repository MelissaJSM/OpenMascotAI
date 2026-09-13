# 리얼톡 캡처 디스플레이 선택 설계 (2026-09-13)

> **구현 상태:** 브랜치 `feature/realtalk-capture-monitor` 구현 완료(계획 `docs/superpowers/plans/2026-09-13-realtalk-capture-monitor.md`). 계획 단계 조정: §4-6 `CaptureMonitorBgrx` 신설 대신 기존 `CaptureRegionBgrx`를 public으로 열고 호출자가 없어진 `CaptureFullPrimaryDisplayBgrx` 삭제, §6 `MonitorInterop` 콜백 규약 EditMode 테스트는 테스트 asmdef가 Assembly-CSharp를 참조할 수 없어 생략(실빌드 실측으로 확인). 남은 것 = §6 사용자 실측 6항목.

## 1. 배경

리얼톡(`DesktopObserver`)은 캐릭터 창이 올라간 모니터 **한 대 전체**를 캡처한다.

- 캐릭터 창은 모니터 하나를 덮는 투명 전체화면 창이고, 어느 모니터인지는 그래픽 탭 **표시 모니터**(`desktop.targetMonitor`)가 정한다.
- 창 이동이 끝나면 `TransparentApp.UpdateCaptureRect()`가 그 모니터 rect를 `DesktopCapture.SetTargetMonitorRect()`로 넘기고, `DesktopObserver.CaptureAndSend()`가 `CaptureFullPrimaryDisplayBgrx`로 그 rect를 찍는다.
- 함께 보내는 창 정보(`ForegroundProbe.Query()`: 프로세스명·제목)는 모니터와 무관한 **전역 포커스 창**이다. 멀티 모니터에서는 모니터 1 화면에 모니터 2 창 정보가 붙어 LLM이 화면과 창 정보를 혼동할 수 있다.

사용자는 캐릭터를 둔 모니터와 실제로 보고 싶은 모니터가 다를 수 있다(예: 캐릭터는 보조 모니터, 작업은 주 모니터).

## 2. 목표

- 기타 탭 "실시간 대화 설정" 카드에 **캡처 디스플레이** 드롭다운을 추가한다(분석 해상도·최소 전송 간격 아래).
- 옵션 = `[캐릭터가 있는 화면, 1: 이름 (W×H, 주), 2: …]`. 기본은 "캐릭터가 있는 화면".
- 적용 범위는 **리얼톡 캡처만**. 스니핑 캡처(`SnippingOverlay`)·자비스 캡처(`JarvisHost.CaptureJpeg`)는 바꾸지 않는다.
- 창 정보는 **캡처한 모니터 위의 포커스 창일 때만** 보낸다. 아니면 비운다. 이 규칙은 기본값(캐릭터가 있는 화면)에도 똑같이 적용한다(모니터 1대면 동작 변화 없음).
- 서버 수정 없음(§5).

## 3. 결정

| 항목 | 결정 | 이유 |
|---|---|---|
| 모니터 목록 출처 | Win32 `EnumDisplayMonitors` + `QueryDisplayConfig`(친숙 이름) — **방식 A** | Unity `DisplayInfo`에는 가상 데스크톱 위치가 없다(`workArea`는 그 디스플레이 기준 상대 좌표, Unity 6000.3 문서 확인). 라벨과 캡처 좌표를 한 출처에서 얻어야 어긋나지 않는다. |
| Unity 목록과 순서 매칭(방식 B) | 채택 안 함 | `Screen.GetDisplayLayout` 순서 규약을 알 수 없어 같은 해상도 모니터 2대에서 오캡처 위험. |
| 저장 형식 | 드롭다운 라벨 문자열(표시 모니터·마이크와 같은 방식), 기본 `""` | 기존 관례. 구성이 바뀌면 매칭 실패 → 폴백이 오캡처보다 낫다. |
| 창 정보 필터 | 포커스 창의 모니터 rect == 캡처 rect일 때만 전송 | 화면·창 정보 일치(사용자 선택 2026-09-13). |
| 반영 시점 | 설정 확인 즉시(재시작 없음), 다음 캡처부터 | 캡처마다 설정값을 읽는다. |

## 4. 설계

### 4-1. 설정 (`Settings/AppSettings.cs`)

- `DesktopSettings.captureMonitor = ""` 추가 — `""` = 캐릭터가 있는 화면. 스키마 버전 올림 불필요(기존 JSON에 없으면 기본값).
- `AppSettingsTests`에 기본값 `""` 테스트 추가.

### 4-2. 순수 로직 (`Layout/MonitorSelectionModel.cs`, EditMode 테스트 대상)

- 기본 라벨을 매개변수로 받는 오버로드를 추가한다. 기존 표시 모니터 호출부(`DefaultLabel = "기본 (주 모니터)"`)는 그대로 둔다.
  - `BuildOptions(displays, defaultLabel)`, `ResolveIndex(saved, labels, defaultLabel)`, `SettingFromOption(option, defaultLabel)`.
- 상수 `CaptureDefaultLabel = "캐릭터가 있는 화면"`.
- `MonitorDesc`는 이름·폭·높이 그대로 쓴다(라벨 형식 `FormatLabel` 공유).
- 창 정보 필터 판정: `SameRect(l1,t1,r1,b1, l2,t2,r2,b2)` 수준의 순수 함수는 Layout에 둔다(판정 테스트용).

### 4-3. Win32 모니터 열거 (`Windows/MonitorInterop.cs`, Assembly-CSharp)

- `List<MonitorEntry> ListMonitors()` 추가 — `MonitorEntry { string Name; Rect32 Bounds; bool Primary; }`.
  - `EnumDisplayMonitors` 콜백은 IL2CPP 규약대로 **static + `[AOT.MonoPInvokeCallback]`**, 상태는 `GCHandle`로 넘긴다(`Win32.ListMonitors`와 같은 방식 — Windows 폴더는 Jarvis asmdef에 의존하지 않으므로 자체 P/Invoke).
  - 각 HMONITOR의 `MONITORINFOEX.szDevice`(`\\.\DISPLAY1`)를 `QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS)` 경로의 source 장치 이름과 맞춰 target `monitorFriendlyDeviceName`을 이름으로 쓴다. 조회 실패·빈 이름이면 `FormatLabel`의 "모니터"로 떨어진다.
  - 정렬: 주 모니터 먼저, 그다음 `Bounds.Left`, `Bounds.Top` 오름차순 — 번호가 화면 배치(왼쪽→오른쪽)와 일치.
- 모든 실패는 빈 목록으로 흡수(예외 없음).
- 참고: 이 목록의 번호는 표시 모니터 드롭다운(Unity 목록) 번호와 다를 수 있다. 라벨에 이름·해상도가 함께 들어가 구분 가능하다.

### 4-4. UI 행 (`Editor/CaptureMonitorRowBaker.cs`, 1회·멱등 베이크)

- 기타 탭 RealtimePixel 카드 안에서 RealtimePixel 드롭다운 행을 복제해 최소 전송 간격(SideBar) 행 아래에 배치한다.
  - 행 라벨 "캡처 디스플레이", 자식 이름 접두어 `RealtimePixel` → `CaptureMonitor`.
  - 카드 높이를 행 높이 + 간격만큼 늘리고, 같은 콘텐츠에서 카드 아래 형제 카드를 같은 양만큼 내린다. 콘텐츠 높이도 늘린다.
  - 영속 onValueChanged 제거(`TargetMonitorRowBaker.ClearPersistentCalls`), `SettingRowLayoutBaker.Normalize`, 자리표시 옵션 1개("캐릭터가 있는 화면").
  - 멱등: 기존 `CaptureMonitor` 행이 있으면 지우고 카드·형제 위치를 되감은 뒤 다시 만든다.
- `UISettingEnums.DropDownEnum.CaptureMonitor = 19`, `DropdownManager.dropdowns[19]` 등록.
- SelfCheck: dropdowns[19]가 새 드롭다운, dropdowns[11]·[17]·[18] 무결, 행 라벨, 카드가 자식을 담음, 형제 카드와 겹침 없음, 영속 이벤트 0.
- 폰트는 리터럴 대신 `UiTheme.Font*` 토큰 기준(재베이크 멱등 교훈) — 복제 원본 크기를 그대로 유지하고 새 리터럴을 넣지 않는다.

### 4-5. 바인딩 (`GUI/SettingsUi/SettingsBindingInstaller.cs`)

- `_captureMonitorDropdown = Pick(dd, (int)DropDownEnum.CaptureMonitor, "CaptureMonitor")`.
- `RefreshCaptureMonitorOptions()` — `MonitorInterop.ListMonitors()` → `BuildOptions(descs, CaptureDefaultLabel)`. `RefreshMonitorOptions()`와 같은 시점(Install·`LoadAll`)에 부른다 → 설정창을 열 때마다 모니터 연결/해제 반영.
- `AddDropdownText` get: `""` → `CaptureDefaultLabel`, set: `SettingFromOption(v, CaptureDefaultLabel)`. 저장 라벨이 목록에 없으면 위젯은 0번(기본)을 표시하고 저장값은 보존(표시 모니터와 같은 규칙).
- 미리보기 훅 없음 — 옵저버가 캡처마다 설정을 읽는다.

### 4-6. 캡처 (`Capture/DesktopCapture.cs`, `Windows/DesktopObserver.cs`)

- `DesktopCapture.CaptureMonitorBgrx(int left, int top, int width, int height, ref byte[] buffer, out bool reallocated)` 공개 — 내부는 기존 `CaptureRegionBgrx`. 기존 `CaptureFullPrimaryDisplayBgrx`는 유지.
- `DesktopObserver.CaptureAndSend()` 메인 스레드 구간(워커 시작 전)에서 캡처 rect를 정한다:
  1. `S.Current.desktop.captureMonitor`가 비어 있지 않으면 `MonitorInterop.ListMonitors()` 라벨과 매칭 → 찾으면 그 `Bounds`.
  2. 기본값이거나 미발견이면 `DesktopCapture.TryGetTargetMonitorRect`(캐릭터 모니터), 그것도 없으면(에디터 등) 주 모니터(`ListMonitors`의 Primary, 없으면 `PrimaryWidth/Height` @ 0,0).
  3. 미발견 폴백 경고는 저장값이 바뀔 때까지 1회만 로그.
- 워커는 정해진 rect로 `CaptureMonitorBgrx`를 부른다. 모니터가 바뀌어 크기가 달라지면 기존 재할당 경로(`bgrxRealloc`)가 처리한다.
- 비용: 설정값이 기본(`""`)이면 열거하지 않는다. 특정 모니터를 골랐을 때만 캡처마다(최소 1초 간격) 열거한다 — 캐시하면 캡처 도중 모니터 분리를 놓쳐 검은 화면을 보낼 수 있어 매번 확인한다. 디버그 탭 측정 모드 capture 분해로 기본값 대비 main-thread 수치를 남긴다(§6 실측 6).

### 4-7. 창 정보 필터 (`Windows/ForegroundProbe.cs`)

- `Query(Rect32 captureRect)` 오버로드: 포커스 창 hwnd의 `MonitorInterop.TryGetMonitorRects` rect가 `captureRect`와 같을 때만 기존대로 프로세스명·제목을 채우고, 다르거나 판정 실패면 `ScreenMeta.Empty`.
- `DesktopObserver`는 §4-6에서 정한 rect로 이 오버로드를 부른다(기본값에서도).
- 판정 실패는 빈 메타로 흡수(캡처를 막지 않는다 — 기존 원칙).

### 4-8. 가이드 (`GUI/GuideViewer.cs`)

- 분석 해상도 줄 다음에: "· 기타 > 실시간 대화 설정 > 캡처 디스플레이 — 리얼톡이 읽을 모니터입니다. 기본은 캐릭터가 있는 화면이며, 고른 모니터가 연결돼 있지 않으면 캐릭터가 있는 화면을 읽습니다. 다른 모니터에 있는 창의 이름은 보내지 않습니다."

## 5. 서버 영향 (수정 없음 — 확인 근거)

- `observe_gate.py` `_is_process_change`: 현재·직전 프로세스명 중 하나라도 비면 변경 아님. `commit`은 `meta.process`가 있을 때만 `last_process`를 갱신 → 빈 메타 프레임이 끼어도 직전 프로세스가 지워지지 않는다.
- `FrameMeta.key`: 메타가 없으면 `None` → 동적 창 쿨다운 표를 건드리지 않고 dHash 판정만.
- `observe_timeline.py` `_process_changed`: 둘 중 하나가 비면 변경 아님, 빈 제목은 기존 제목을 지우지 않음.
- 결과: 포커스가 다른 모니터로 가 창 정보가 비는 동안은 이미지 해시만으로 판정한다. 의도한 동작이다.

## 6. 테스트

- EditMode(Layout): 커스텀 기본 라벨 `BuildOptions`/`ResolveIndex`/`SettingFromOption`, 기존 표시 모니터 오버로드 회귀, `SameRect`.
- EditMode(Settings): `captureMonitor` 기본 `""`, 기존 JSON(키 없음) 로드 시 `""`.
- EditMode(규약): `MonitorInterop`의 `MonoPInvokeCallback` 콜백이 static(기존 `Win32LayoutTests.Callbacks_AreStaticMethods`와 같은 검사), `ListMonitors()`가 1개 이상·주 모니터가 0번.
- 배치: 컴파일 `error CS` 0, EditMode 기준선 유지, 베이커 실행 SelfCheck OK, `PlayerBuild.Win64` 성공.
- 사용자 실측(실빌드, 모니터 2대):
  1. 기본값: 캐릭터 모니터 내용으로 관찰·발화, 다른 모니터 창에 포커스를 두면 창 정보가 빈 채로 전송(디버그 로그 확인).
  2. 모니터 2 선택 → 확인: 재시작 없이 다음 캡처부터 모니터 2 내용 기준(디버그 탭 캡처 미리보기).
  3. 모니터 2 선택 상태에서 모니터 2 분리 → 캐릭터 모니터로 폴백, 경고 1회, 설정창 재열기 시 드롭다운은 기본 표시·저장값 보존, 재연결 시 다시 모니터 2.
  4. 표시 모니터를 바꿔도 캡처 디스플레이 선택(모니터 2)은 유지, 기본값이면 새 캐릭터 모니터를 따라감.
  5. 라벨 이름이 친숙 이름(예: LG ULTRAGEAR)으로 나오는지, 번호가 왼쪽→오른쪽 배치와 맞는지.
  6. 측정 모드로 기본값 vs 모니터 선택의 capture grab/main-thread 차이.

## 7. 범위 밖

- 여러 모니터 동시 캡처·합성, 창 단위 캡처.
- 스니핑·자비스 캡처 대상 변경.
- 표시 모니터 드롭다운을 Win32 목록으로 바꾸기(번호 통일).
- 서버 프로토콜·게이트 변경.
