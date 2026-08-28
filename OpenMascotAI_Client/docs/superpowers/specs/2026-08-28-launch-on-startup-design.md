# 윈도우 시작 시 자동 실행 — 설계 (2026-08-28)

## 목적

윈도우 로그인 시 OpenMascotAI가 자동으로 실행되는 옵션을 설정창에 추가한다. 기본값 OFF.

## 방식 (사용자 확정)

- **HKCU Run 레지스트리**: `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`에
  값 이름 `OpenMascotAI`, 데이터 = 따옴표로 감싼 exe 경로. 관리자 권한 불필요,
  작업 관리자 "시작 앱" 탭에 표시된다.
- **P/Invoke(advapi32) 직접 호출**: IL2CPP BCL 제약 전례(BCL `Process` 금지,
  2026-08-28 교훈)를 따라 `Microsoft.Win32.Registry` 대신 `RegCreateKeyExW` /
  `RegSetValueExW` / `RegDeleteValueW` / `RegCloseKey`를 직접 부른다 —
  기존 `MonitorInterop`·`Win32Process` 스타일.
- **토글 위치**: 설정창 기타(Etc) 탭 (사용자 확정).

## 구성 요소

| 구성 | 위치 | 내용 |
|---|---|---|
| 설정 필드 | `Settings/AppSettings.cs` | `MiscSettings.launchOnStartup = false` (Draft 편집 → 커밋 시 적용) |
| 순수 로직 | `Settings/StartupCommand.cs` (asmdef) | 값 이름 상수 + `Format(exePath)` — 따옴표 감싸기. EditMode 테스트 대상 |
| 레지스트리 계층 | `Windows/StartupRegistrar.cs` (Assembly-CSharp) | `Sync(bool enabled)` — ON이면 현재 exe 경로 기록, OFF면 값 삭제. 에디터에서는 no-op(에디터 exe 등록 방지) |
| UI enum | `GUI/UISettingEnums.cs` | `TogglesEnum.IsLaunchOnStartup = 14` |
| 바인딩 | `GUI/SettingsUi/SettingsBindingInstaller.cs` | `AddToggle` 한 줄 (`S.misc.launchOnStartup`) |
| 커밋 적용 | `Server/SettingController.RunCommitSideEffects` | `StartupRegistrar.Sync(s.misc.launchOnStartup)` — 멱등이라 무조건 호출 |
| 부팅 갱신 | `Windows/TransparentApp.Start` (`#if !UNITY_EDITOR`) | 토글 ON이면 `Sync(true)` 재호출 — 업데이트·폴더 이동으로 exe 경로가 바뀌어도 자동 시작 유지 |
| 씬 베이크 | `Editor/StartupRowBaker.cs` | 기타 탭에 카드 1장(헤더 "윈도우 시작" + 토글 행) 베이크, `toggles[14]` 등록 — TargetMonitorRowBaker 지오메트리 + UpdateTabBaker 토글 행 복제 방식 |

exe 경로는 기존 `TrayIconService.ExecutablePath()`를 재사용한다.

## 동작 규칙

- 토글 OFF 상태의 커밋도 `Sync(false)`로 값 삭제를 시도한다(멱등 동기화 —
  값이 없으면 `ERROR_FILE_NOT_FOUND`, 무해). 우리 값 이름(`OpenMascotAI`)만 만진다.
- 부팅 시 토글 OFF면 레지스트리를 건드리지 않는다.
- 레지스트리 호출 실패는 경고 로그만 남기고 앱 동작에는 영향을 주지 않는다.

## 검증

- EditMode: `StartupCommandTests` (포맷·따옴표) + 기존 기준선 유지.
- 배치 컴파일 `error CS` 0, `StartupRowBaker` 실행(SelfCheck 통과), 배치 빌드.
- PlayMode 수동: 토글 ON 커밋 → `HKCU\...\Run`에 값 생성 확인 → OFF 커밋 → 값 삭제
  확인 → (선택) 로그아웃/로그인으로 실제 자동 실행 확인.
