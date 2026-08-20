# 알림 감지 유니티 내재화 설계 (Notification Unity Integration)

날짜: 2026-07-09
상태: 사용자 승인됨

## 목표

외부 프로그램 `ProjectLucia_Toast.exe`(윈도우 토스트 + 카카오톡 팝업 감지, UDP로 유니티에 전달)를 완전히 제거하고, 두 감지 기능을 유니티 프로세스 내부에서 구현한다.

## 배경 / 문제

- 설정 메뉴에서 알림 기능을 켜고 끌 때마다 외부 exe를 taskkill로 죽이고 1초 대기 후 재실행 → 눈에 띄는 멈춤(1초+).
- exe가 안 죽어서 중복 실행되는 문제, 좀비 프로세스 문제.
- 외부 프로세스 + UDP IPC 자체가 관리 부담.

## 환경 (확인 완료)

- Unity 6000.3.5f2, Windows Standalone, **Mono 백엔드**, API 호환성 레벨 .NET Framework.
- 빌드 머신에 VS 2022 Build Tools(C++ 툴체인) + Windows SDK 10.0.26100 설치됨 → C++/WinRT 네이티브 플러그인 빌드 가능.
- 프로젝트는 이미 P/Invoke를 광범위하게 사용 중(`SnippingOverlay`, `TransparentApp` 등) — 검증된 패턴.

## 채택한 접근

### 토스트 감지: C++/WinRT 네이티브 플러그인 (대안 비교)

- **A. C++/WinRT 네이티브 DLL (채택)** — `UserNotificationListener`를 감싼 작은 DLL을 만들고 유니티가 P/Invoke로 폴링. 확실하게 동작.
- B. 관리형 WinRT 프로젝션 DLL을 Assets/Plugins에 투입 — 유니티 Mono에서 로드 보장이 없어 기각.

본격 구현 전 **스파이크**: 최소 DLL을 먼저 빌드해 유니티 에디터에서 알림 수신이 되는지 검증하고 시작한다.

### 카카오톡 팝업 감지: 순수 C# Win32 P/Invoke

기존 exe는 `System.Windows.Automation`을 썼지만 실제로는 최상위 창 열거 + 클래스명/좌표 필터만 사용 → `EnumWindows`/`GetClassNameW`/`GetWindowTextW`/`GetWindowRect` P/Invoke로 동일하게 구현. UI Automation 불필요.

## 컴포넌트

### 1. `KakaoPopupWatcher.cs` (신규, Assets/Scripts/ProjectLucia/Windows/)

- 백그라운드 스레드에서 1초 간격 스캔.
- 필터 (기존 exe와 동일):
  - 클래스명이 `EVA_Window`로 시작, 창 이름 ≠ "카카오톡"
  - 크기: 0 < width < 600, 0 < height < 400
  - 위치: 주 모니터 기준 X > 화면폭×0.65, Y > 화면높이×0.65 (우측 하단)
- 중복 방지: 창 핸들별 마지막 캡처 시각 기록, 10초 이내 재캡처 금지, 60초 지난 기록은 정리.
- 안착 감지 (기존과 동일): 50ms 간격으로 Y좌표 검사, 2회 연속 정지 시 캡처, 최대 1.5초(30회) 대기.
- 캡처: `GetDC(0)` + `BitBlt`로 화면 영역을 DIB 섹션에 복사(백그라운드 스레드) → BGRA 픽셀 버퍼를 `ConcurrentQueue`로 메인 스레드에 전달.
- 메인 스레드: `Texture2D` 생성 → `EncodeToPNG` → `Application.persistentDataPath/Captures/Kakao_yyyyMMdd_HHmmss.png` 저장 → 콜백으로 `NotificationManager`에 전달.
- DPI: 유니티 플레이어는 DPI aware이므로 실좌표 사용 가능. 방어적으로 문제가 생기면 `GetDpiForWindow` 보정 검토.

### 2. `LuciaToastListener.dll` (신규, C++/WinRT 네이티브 플러그인)

- 소스는 `NativePlugins/LuciaToastListener/`에 커밋, 빌드된 x64 DLL은 `Assets/Plugins/x86_64/`에 배치.
- C API:
  - `LTL_RequestAccess()` → 접근 권한 요청, 결과 코드 반환 (허용/거부/미지원)
  - `LTL_Start()` → 현재 존재하는 토스트 ID들을 기준선으로 기록하고 감지 시작
  - `LTL_Poll(char* buf, int bufSize)` → 마지막 폴링 이후 새 토스트를 `앱이름\x1F제목 - 본문\x1E...` 형태로 UTF-8 직렬화해 반환 (없으면 0)
  - `LTL_Stop()`
- DLL 내부는 폴링 시점에 `GetNotificationsAsync(Toast)`를 동기 대기로 호출해 새 ID만 추출 (기존 exe와 동일한 증분 감지 로직).

### 3. `WindowsToastWatcher.cs` (신규)

- `LuciaToastListener.dll`을 P/Invoke로 호출. `Update()`에서 타이머로 1초 간격 폴링.
- 새 토스트 파싱 → 콜백으로 `NotificationManager`에 전달.
- 권한 거부/DLL 로드 실패 시: 경고 로그 1회 남기고 토스트 감지만 비활성화 (카카오톡 감지는 계속 동작).

### 4. `NotificationManager.cs` (재작성)

- UDP 수신, ShellExecute, taskkill, 1초 대기 전부 삭제.
- `StartWatchers()` / `StopWatchers()`: 두 워처를 즉시 시작/정지. 멈춤 없음.
- 워처 콜백을 받아 기존 인터페이스 그대로 호출:
  - 토스트: `serverClient.SendNotificationAlert(appName, content, null)`
  - 카카오톡: `serverClient.SendNotificationAlert("카카오톡", "이미지 알림", imagePath)`
- `OnDestroy`/`OnApplicationQuit`에서 `StopWatchers()`.

## 삭제 대상 (기존 exe 기반 코드)

- `NotificationManager.cs`의 UDP/프로세스 제어 코드 (재작성으로 대체)
- `Assets/Scripts/ProjectLucia/Server/AlertModelDownloader.cs` (exe 다운로드용)
- `SettingData.cs` / `SettingController.cs` / `GameManager.cs` / `IntroController.cs` / `DropdownManager.cs`의 exe·다운로드 관련 참조 (`IsExistedAlert` 등 — 구현 계획 단계에서 전수 조사)
- `StreamingAssets/Alert/` 배포 exe

호출부 변경: `DropdownManager.SetAlertNotification`의 `StartToastProcess()`/`StopToastProcess()` → `StartWatchers()`/`StopWatchers()`.

## 에러 처리

- 두 워처 모두 루프 본문을 try/catch로 감싸 유니티 본체에 예외 전파 금지. 반복 실패 시 로그 남기고 계속 (기존 exe와 동일한 관용 정책).
- 종료: volatile 플래그 + 소켓/스레드 없이 즉시 정지 가능한 구조. `Join()` 미사용 (메인 스레드 블로킹 방지).
- 창이 캡처 도중 닫히면 해당 캡처만 취소.
- 캡처 이미지는 서버 전송 후 `ServerClient`가 삭제하므로 (기존 동작) 용량 누적 없음.

## 알려진 리스크

1. **토스트 접근 권한**: `UserNotificationListener`는 Windows 설정 > 알림 접근 허용 필요. 기존 무패키지 콘솔 exe가 동작했으므로 유니티 앱도 동작할 가능성이 높으나 스파이크에서 최우선 검증. 만약 패키지 신원(package identity)이 필수로 판명되면 sparse MSIX 등록을 2단계 대안으로 검토.
2. **에디터 vs 빌드**: 에디터에서는 "Unity Editor"가 권한 주체가 됨. 스파이크는 에디터에서 1차, 스탠드얼론 빌드에서 2차 확인.

## 검증 방법

1. 에디터 플레이 모드: PowerShell(BurntToast 등)로 테스트 토스트 발사 → 감지 로그 확인.
2. 휴대폰으로 카톡 메시지 전송 → 팝업 캡처 PNG 생성 + `SendNotificationAlert` 호출 확인.
3. 설정 메뉴에서 알림 토글 반복 → 멈춤 없음, 중복 감지 없음 확인.
4. 스탠드얼론 빌드에서 1~3 반복.

## 구현 순서

- Phase 0: 스파이크 — 최소 `LuciaToastListener.dll` 빌드 + 유니티 에디터에서 토스트 수신 검증
- Phase 1: `KakaoPopupWatcher` (리스크 없음, 독립 구현 가능)
- Phase 2: `WindowsToastWatcher` + DLL 완성
- Phase 3: `NotificationManager` 재작성, 기존 exe 관련 코드 전체 삭제, 호출부 갱신
