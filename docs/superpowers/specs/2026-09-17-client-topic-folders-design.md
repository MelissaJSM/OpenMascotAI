# 클라이언트 주제 폴더 재배치·중복 제거·큰 파일 분할 — 설계 (3차 정리 2단계)

- 작성: 2026-09-17
- 상태: 구현 완료(2026-09-17) — EditMode 2020/2021(허용 실패 1)·씬 스캔 0·Win64 빌드·i18n 44 OK. 사용자 수동 §6-4 대기.
- 배경: 클라이언트(`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI`, 59k줄)는 폴더·asmdef 구조가 잡혀 있고 규칙(CLAUDE.md 1~6)이 있다. 남은 문제는 (1) `GUI/`에 68파일이 평면으로 쌓여 있고, (2) `Server/`에 네트워크(ServerClient)와 설정 UI(SettingController·SaveController)가 섞여 있으며, (3) `Windows/` 20파일이 트레이·프로세스·디스플레이·감시로 섞여 있고, (4) Win32 interop이 `Windows/`와 `Jarvis/Tools/Native/`에 중복되고(`Win32Process`·`MonitorInfo`·`Rect32`), (5) MySQL 시절 잔재(`MySQLManager`·`ServerStatus.cs`의 미사용 DTO 5개)와 미사용 유틸이 남아 있고, (6) 400~700줄 파일과 100줄 넘는 메서드가 있다(`UiRuntimeBootstrap.Install` 433줄 등). 기준선: EditMode 2,054건 중 1건 실패(서드파티 `OrtUnityEnvTest`), Win64 빌드 OK.

## 1. 원칙

1. **동작 변경 0.** 이동·이름공간 변경·partial 분할·메서드 단계 분할·죽은 코드 삭제만.
2. **CLAUDE.md 규칙 준수**: 네임스페이스 = 폴더(하위 폴더는 `.Sub`), MonoBehaviour 분할은 `partial class`(클래스명·GUID·직렬화 필드는 원 파일), `.cs`와 `.meta`를 함께 `git mv`(GUID 보존 → 씬·프리팹 참조 유지), 순수 로직은 asmdef 쪽.
3. **asmdef 경계 존중**: Assembly-CSharp(GUI·Server·Windows·Capture·Live2D·AudioBridge·JarvisHost)은 모든 asmdef를 참조할 수 있지만 그 역은 불가. 공용 interop은 새 순수 asmdef `OpenMascotAI.Native`로 내려 양쪽이 참조한다.
4. **게이트**: 매 태스크 배치 컴파일 `error CS` 0 + EditMode 전체(기준선 유지) + `SceneMissingScriptScan`(씬·프리팹 깨진 스크립트 0). 단계 끝에 Win64 빌드 + 저장소 루트 `python -m pytest scripts/i18n`.
5. 예외 기록: `Intro/Model/`은 asmdef 루트라 네임스페이스가 `OpenMascotAI.Intro`다 — 규칙 1에 "asmdef 루트 폴더 아래는 rootNamespace를 따른다"를 명시하고 그대로 둔다.

## 2. 재배치

### 2.1 `GUI/` (68 → 루트 8 + 하위 폴더)

| 새 폴더(네임스페이스) | 파일 |
|---|---|
| `GUI/Bootstrap/` (`OpenMascotAI.GUI.Bootstrap`) | `UiRuntimeBootstrap.cs` + partial 6개(`.Jarvis/.Tabs/.Tray/.Utils/.Voice/.Windows`) |
| `GUI/Log/` | `LogController.cs` + partial 3개(`.Deletion/.Live/.Rows`), `LogID.cs`, `ChatRowBuilder.cs` |
| `GUI/Guide/` | `GuideDocument.cs`, `GuideViewer.cs`, `GuideViewer.Sections.cs` |
| `GUI/Window/` | `DraggableWindow`, `WindowAnimator`, `WindowChrome`, `WindowResizeGrip`, `FadeController`, `FadeControllerUser`, `ClickThroughController` |
| `GUI/Widgets/` | `ToggleManager`, `ToggleSwitchVisual`, `DropdownManager`, `TMPLinkManager`, `FontSizeTrigger`, `UiSprites`, `GpuVramItemUI`, `ContextMenu`, `NavRailSelection`, `StatusDock`, `StatusLights`, `IconVisibilityController`, `InstructionController` |
| `GUI/Satellite/` | `SatelliteLayoutEngine`, `ThinkBalloonView` |
| `GUI/Lock/` | `LockController.cs`, `LockController.Panels.cs`, `PowerController` |
| `GUI/` 루트(유지) | `GameManager`, `PanelManager`, `InputHandler`, `SideBarManager`, `TextManager`, `UISettingEnums`, `EditorPlayHotkeys` + 기존 `CharacterUi/`·`SettingsUi/`·`Localize/` |

### 2.2 `Server/` → 네트워크만 남긴다

| 이동 | 목적지 |
|---|---|
| `SettingController.cs` + partial 3개, `SaveController.cs` | `GUI/SettingsUi/` (`OpenMascotAI.GUI.SettingsUi`) — 설정 UI 컨트롤러 |
| `AudioModelDownloader.cs`, `FileDownloadService.cs`, `DownloadInfo.cs` | `Server/Downloads/` (`OpenMascotAI.Server.Downloads`) |
| `ServerStatus.cs`(398줄, DTO 모음) | 미사용 5개(`RequestData`·`ServerResponse`·`ServerStatus`·`MonitoringResponse`·`MysqlStatusInfo`) 삭제 후 같은 폴더에서 `Server/WirePayloads.cs`로 개명(`git mv`, GUID 유지). Protocol asmdef는 `noEngineReferences: true`라 `[Serializable]`·`JsonUtility` 의존 DTO를 받을 수 없어 Assembly-CSharp에 둔다. `System.Data` using은 삭제 대상 타입 전용이므로 함께 제거. |
| `LogData.cs` | 유지(`[Serializable]` DTO, WirePayloads와 같은 이유로 Assembly-CSharp) |
| `MySQLManager.cs`(71줄) | 실체는 ServerClient의 로그 RPC 프록시(주석에 "클래스명은 씬 GUID 보존용 잔재"). 파일·클래스를 `LogRpcClient`로 개명(`git mv`로 .meta GUID 유지 → 씬 컴포넌트 참조 보존), `GameManager`의 직렬화 필드는 `[FormerlySerializedAs("mySQLManager")] private LogRpcClient logRpcClient;` + 프로퍼티 `LogRpcClient`, `LogController`의 필드·호출부 갱신. |
| `ServerClient.*`, `ServerStatus`→`WirePayloads`, `SpeakerStatusCache`, `Protocol/` | 유지 |

### 2.3 `Windows/` (20 → 주제별)

| 새 폴더 | 파일 |
|---|---|
| `Windows/Tray/` | `TrayIconService` |
| `Windows/Process/` | `ProgramMonitor`, `ProgramRebooter`, `ProgramShutdown`, `AppRelauncher`, `UpdateApplyBootstrap`, `StartupRegistrar` |
| `Windows/Display/` | `MonitorInterop`, `DisplayConfigNames`, `ScreenMeta`, `WorkAreaProvider`, `TransparentApp` |
| `Windows/Watchers/` | `DesktopObserver`, `ForegroundProbe`, `KakaoPopupWatcher`, `WindowsToastWatcher`, `NotificationManager` |
| `Windows/Audio/` | `AppAudioEndpoint` |
| `Windows/Shell/` | `WindowsFileBrowser` |
| 삭제 | `Windows/Win32Process.cs` — §3 `Native`로 통합 |

### 2.4 새 asmdef `OpenMascotAI.Native` (`Scripts/OpenMascotAI/Native/`)

`Jarvis/Tools/Native/{Win32.cs, Win32Process.cs, CoreAudio.cs}`를 `Native/`로 옮기고(네임스페이스 `OpenMascotAI.Jarvis.Tools.Native` → `OpenMascotAI.Native`) 새 asmdef(참조 없음, `autoReferenced: true`)를 만든다. `OpenMascotAI.Jarvis` asmdef 참조에 `OpenMascotAI.Native`를 추가하고 Assembly-CSharp은 자동 참조한다. `Windows/Win32Process.cs`(9 P/Invoke)와 `Native/Win32Process.cs`(8)는 5개가 같고, Windows 쪽 고유 `GetExitCodeProcess`·`QueryFullProcessImageName`(A판, Native엔 W판)·`ExitProcess`·`GetCurrentProcessId`(uint, Native는 int)를 Native에 합친다(W판 하나로 통일, 반환형은 호출부에 맞춰 하나로). 그런 다음 `ForegroundProbe`·`UpdateApplyBootstrap`·`Intro/UpdateChecker`가 Native를 쓰게 하고 Windows 쪽 파일을 삭제한다. `MonitorInfo`는 이름만 같고 실체가 다르다(Win32.cs = 모니터 요약 class, MonitorInterop = 원시 MONITORINFO struct) — 혼동을 없애려고 MonitorInterop 쪽 struct를 `MONITORINFO`/`MONITORINFOEX`로 개명한다. `Rect32`(MonitorInterop vs WorkAreaProvider, 같은 Windows 폴더)는 하나만 남긴다.

주의: `Jarvis` asmdef가 `Native`를 참조하도록 추가할 때 순환이 없는지(`Native`는 아무것도 참조하지 않음) 확인. `MonoBehaviour`가 없는 순수 P/Invoke라 asmdef 가능.

### 2.5 테스트 폴더

`Tests/EditMode/` 루트에 흩어진 Audio 테스트 13개(`AudioResamplerTests`·`MicRingBlocksTests`·…·`WaveformStripTests`, asmdef `OpenMascotAI.Audio.Tests`)는 `Tests/EditMode/Audio/`로, `NotificationModeTests`·`PopupPresenceTrackerTests`·`SelfToastFilterTests`는 `Tests/EditMode/Notifications/`로(각 asmdef 확인 후 이동; asmdef가 폴더를 따르므로 asmdef 파일도 함께). `SmokeTests`·`FakeVadModel`은 루트 유지.

## 3. 죽은 코드·중복 제거

- `ServerStatus.cs`의 미사용 DTO 5개 삭제(§2.2).
- `MySQLManager` 처리(§2.2).
- `Audio/AudioResampler.cs`: 프로덕션 참조 0, 테스트만 있음 → **삭제**(테스트 `AudioResamplerTests.cs`도 함께). YAGNI.
- `Win32Process`·`MonitorInfo`·`Rect32` 중복 통합(§2.4).
- 그 외 파일명≠타입명 파일은 타입별로 참조를 확인했고 전부 사용 중(`WidgetAdapters`·`JarvisProtocol`·`LayoutTypes`·`DownloadInfo`·`JarvisConstants`).

## 4. 큰 파일·긴 메서드 분할

동작 동일, `partial`로 파일만 나누거나 메서드를 단계 헬퍼로 쪼갠다. 클래스명·GUID·직렬화 필드는 원 파일에 남긴다.

| 대상 | 방법 |
|---|---|
| `GUI/Bootstrap/UiRuntimeBootstrap.cs` `Install()` 433줄 | 이미 partial이 주제별(Tabs·Tray·Voice·Windows·Jarvis)로 있으므로 `Install()` 본문의 연속 구간을 각 partial의 `InstallXxx()`로 옮기고 본문은 호출 순서만 남긴다(순서 불변). 실제로는 지역변수 26개가 전 구간에 쓰여 인자 전달이 불가 → `InstallContext`(`.Core.cs`) 채택. |
| `JarvisHost/JarvisHost.cs` 708줄 | `JarvisHost.Confirm.cs`(확인 패널·대기)·`JarvisHost.Pump.cs`(`PumpPending` 131줄 단계 분할)·`JarvisHost.Tools.cs`(도구 실행·결과 전송)로 partial 분할 |
| `GUI/CharacterUi/CharacterMappingController.cs` 694줄 | `.Live2D.cs`·`.Vrm.cs`·`.Motions.cs`처럼 매핑 창의 탭/섹션 단위 partial |
| `Jarvis/Tools/FileIndex.cs` 678줄(순수) | `FileIndex.Scan.cs`(색인 구축)·`FileIndex.Query.cs`(검색)로 partial(asmdef 안이라 테스트 유지) |
| `Live2D/EmotialController.cs` 525줄 | `.Expression.cs`(표정·mood)·`.Card.cs`(감정 카드·Sync)·`.Loading.cs`(로딩 루프)로 partial |
| `GUI/SettingsUi/VoiceTabController.cs` 494줄 | 섹션별 partial 2~3개 |
| `AudioBridge/StreamingSampleMic.cs` 488줄 | `.Capture.cs`(마이크 캡처)·`.Pipeline.cs`(VAD·전송)로 partial |
| 긴 메서드 | `SettingsBindingInstaller.Install` 177·`DesktopObserver.ResolveCaptureRegion` 174·`CharacterManifest.Normalize` 166·`SatelliteLayoutSolver.PlaceSpeechCluster` 163·`CharacterLibrary.Load` 149·`InputHandler.LateUpdate` 148·`JarvisTabController.BuildRows` 142·`CharacterLoader.Wire` 134·`InputHandler.CheckConditions` 120 → 단계 헬퍼 3~6개(단계 간 값 3개 이하). `TimerStore.Insert` 238·`FileTools.Create` 197·`SystemTools.Create` 177·`JarvisJson.WriteString` 155·`Live2DMotionCatalog.*`·`DefaultMotionCatalog` 2,737은 **표 데이터**라 대상 아님(계획에서 본문을 열어 확인 후 판단). |

## 5. 문서·규칙

- `OpenMascotAI_Client/CLAUDE.md` 1번에 asmdef 루트 예외 명시, 2번의 asmdef 목록에 `Native` 추가, 폴더 개요 갱신. `README.md`(클라)의 폴더 트리 갱신.

## 6. 검증

1. 매 태스크: 배치 EditMode(`-runTests`, `-quit` 금지) → `error CS` 0, 기준선(실패는 `OrtUnityEnvTest` 1건만). 이동 태스크는 테스트 수집 수 불변.
2. `SceneMissingScriptScan`(Editor 메뉴/`-executeMethod`)으로 씬·프리팹 깨진 참조 0 — 진입점은 계획에서 `Editor/SceneMissingScriptScan.cs`를 읽어 확인.
3. 단계 끝: Win64 빌드 `[PlayerBuild] Succeeded`, 저장소 루트 `python -m pytest scripts/i18n`.
4. 사용자 수동(부재 중이라 목록만 남김): 앱 기동·설정창 전 탭 열기·로그창·트레이 메뉴·자비스 도구 1개·리얼톡 ON/OFF·캐릭터 매핑 창.

## 7. 범위 밖

- 성능(3단계). `Characters/`·`Jarvis/Tools/` 내부 재배치(이미 주제별). `DefaultMotionCatalog`·`Live2DMotionCatalog` 표 데이터 분할. 씬 구조 변경.
